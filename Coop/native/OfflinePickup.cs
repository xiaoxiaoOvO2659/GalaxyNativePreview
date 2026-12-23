using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Item=StarmapHexCellInventory.SerializedItem;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // A reservation is only an intent in the guest .sav. No physical item is
        // created, usable or transferable until a durable host grant is received.
        private static LocalDig pickupPreview;
        private static readonly System.Reflection.MethodInfo removeHexMass=
            AccessTools.Method(typeof(StarmapHexCellInventory),"DeleteItemMass");
        internal static string HeldNotice(){
            var m=SkyMarker();
            if(m==null || !m.Crewless || !m.MapGuest)return null;
            if(m.HeldPickup==null)return Time.realtimeSinceStartup<m.PickupUntil?m.PickupNotice:null;
            return "待核算  ·  漂浮物 "+m.HeldKg.ToString("0.##")+" kg  ·  文物 "+m.HeldRelics+" 件  ·  重连后入舱";
        }
        private static bool CanHold(SubscribedPlanet m){
            return m!=null && m.MapGuest && m.Crewless && !m.PickupFrozen && m.PendingMine==null &&
                committing==null && !ClosingRoom && (m.Mining==null || m.Mining.Length==0 || m.Mining[0]!=1);
        }
        private static float WholeUnits(Item item,float amount){
            if(!item.IsEntity || !GameTags.DisplayAsUnits.Contains(item.ID))return amount;
            var prefab=Assets.GetPrefab(item.ID);
            var e=prefab==null?null:prefab.GetComponent<PrimaryElement>();
            if(e==null || !(e.MassPerUnit>0))return 0;
            return Mathf.FloorToInt(amount/e.MassPerUnit)*e.MassPerUnit;
        }

        private sealed partial class PairRoom
        {
            private bool confirmingPickup;
            private float approvedKg;
            private int approvedRelics;

            private static bool Relic(Line a){return a.Item.StartsWith(ArtifactPrefix,StringComparison.Ordinal);}
            private static float HeldMass(Batch b,Guid id,int index){
                return b.Rows.Where(x=>x.Flight==id && x.Module==index).Sum(x=>x.Mass);
            }
            private static void RememberPickups(SubscribedPlanet m,Batch b){
                m.HeldPickup=b==null?null:b.Pack();
                m.HeldRelics=b==null?0:b.Rows.Count(Relic);
                m.HeldKg=b==null?0:b.Rows.Where(x=>!Relic(x)).Sum(x=>x.Mass);
            }
            internal static void StageRelic(ArtifactHarvestModule.StatesInstance collector){
                var module=collector.GetComponent<RocketModuleCluster>();
                var craft=module.CraftInterface.GetComponent<Clustercraft>();
                StarmapHexCellInventory inv;
                if(craft==null || !StarmapHexCellInventory.AllInventories.TryGetValue(craft.Location,out inv))return;
                var entry=inv.Items.FirstOrDefault(IsRelic);
                if(entry!=null)StagePickup(module,inv,entry,1,true);
            }
            internal static float StagePickup(RocketModuleCluster module,StarmapHexCellInventory inv,Item entry,float amount,bool relic){
                var m=SkyMarker();
                if(!CanHold(m) || !(amount>0) || entry==null || entry.Mass<=0 || module==null || module.CraftInterface==null)return 0;
                var craft=module.CraftInterface.GetComponent<Clustercraft>();
                if(craft==null || craft.Status!=Clustercraft.CraftStatus.InFlight || craft.IsFlightInProgress() || LandingPending(craft))return 0;
                var identity=craft.GetComponent<FlightIdentity>();
                if(identity==null || identity.Owner!=SaveLoader.Instance.GameInfo.colonyGuid.ToString())return 0;
                int index=craft.ModuleInterface.ClusterModules.ToList().FindIndex(x=>x.Get()!=null && x.Get().gameObject==module.gameObject);
                if(index<0 || index>=128)return 0;
                Guid id;
                if(!Guid.TryParse(identity.HoldId,out id) || id==Guid.Empty){
                    id=Guid.NewGuid();identity.HoldId=id.ToString();
                }
                var b=m.HeldPickup==null?new Batch{State=Requested,Number=1,Id=Guid.NewGuid()}:Batch.Read(m.HeldPickup,false);
                float held=HeldMass(b,id,index);
                if(relic){
                    if(held!=0 || !IsRelic(entry))return 0;
                    amount=1;
                }else{
                    var bay=module.GetSMI<RocketModuleHexCellCollector.Instance>();
                    if(bay==null || IsRelic(entry))return 0;
                    amount=WholeUnits(entry,Math.Min(Math.Min(amount,entry.Mass),bay.storage.RemainingCapacity()-held));
                    if(!(amount>0))return 0;
                }
                var key=new Line{Flight=id,Module=index,Hex=craft.Location,
                    Item=relic?RelicKey(craft.Location,entry.ID):entry.ID.Name};
                var row=b.Rows.FirstOrDefault(x=>x.Matches(key));
                if(row==null){
                    if(b.Rows.Count>=128 || key.Item.Length>128){Show("离线暂存已满，请重连核算");return 0;}
                    b.Rows.Add(key);row=key;
                }
                amount=Math.Min(amount,100000f-row.Mass);
                if(!(amount>0))return 0;
                row.Mass+=amount;
                try{RememberPickups(m,b);}
                catch(InvalidDataException){Show("离线暂存已满，请重连核算");return 0;}
                // Remove only the guest's public mirror, never spawn a copy.
                removeHexMass.Invoke(inv,new object[]{entry,amount});
                if(relic || b.Rows.Count==1 && row.Mass==amount)Show(HeldNotice());
                return amount;
            }

            private static RocketModuleCluster Holder(Line a){
                var ship=Components.Clustercrafts.Items.SingleOrDefault(c=>c!=null &&
                    c.GetComponent<FlightIdentity>().HoldId==a.Flight.ToString());
                if(ship==null || ship.ModuleInterface==null || LandingPending(ship) ||
                    ship.GetComponent<FlightIdentity>().Owner!=SaveLoader.Instance.GameInfo.colonyGuid.ToString() ||
                    ship.ModuleInterface.ClusterModules.Count<=a.Module)return null;
                var module=ship.ModuleInterface.ClusterModules[a.Module].Get();
                return module==null?null:module.GetComponent<RocketModuleCluster>();
            }
            private static float Space(Line a,RocketModuleCluster module){
                if(module==null)return 0;
                if(Relic(a)){
                    var rack=module.GetComponent<ArtifactModule>();
                    return rack!=null && rack.Occupant==null && rack.GetComponent<Storage>().items.Count==0?1:0;
                }
                var bay=module.GetSMI<RocketModuleHexCellCollector.Instance>();
                return bay==null?0:bay.storage.RemainingCapacity();
            }
            // Recheck original holders before any public stock can be debited.
            private Batch PickupRequest(){
                var b=Batch.Read(replica.HeldPickup,false);
                var request=new Batch{Number=checked(mining.Number+1),State=Requested,Id=b.Id,Previous=mining.Id};
                foreach(var row in b.Rows){
                    float kg=Math.Min(row.Mass,Space(row,Holder(row))-HeldMass(request,row.Flight,row.Module));
                    if(kg>0)request.Rows.Add(row.With(kg));
                }
                if(request.Rows.Count!=0)return request;
                RememberPickups(replica,null);replica.PickupFrozen=false;
                Show("原货舱不可用，暂存已取消，未扣减公共库存");
                return null;
            }

            private void ReceivePickups(){
                // A late replay cannot reach this method after Settled. Validate
                // all modules first; the saved Requested batch remains retryable.
                var occupied=new Batch();
                foreach(var a in mineInbox.Rows.Where(x=>x.Mass>0)){
                    if(Space(a,Holder(a))+.0001f<a.Mass+HeldMass(occupied,a.Flight,a.Module))
                        throw new InvalidDataException("暂存货舱变动，请恢复采集请求档");
                    occupied.Rows.Add(a);
                }
                approvedKg=0;approvedRelics=0;
                foreach(var a in occupied.Rows){
                    DeliverStock(a,Holder(a));
                    if(Relic(a))approvedRelics++;else approvedKg+=a.Mass;
                }
                bool limited=approvedRelics<replica.HeldRelics || approvedKg+.001f<replica.HeldKg;
                replica.PickupNotice="核算入舱  ·  "+approvedKg.ToString("0.##")+" kg  ·  文物 "+approvedRelics+" 件"+
                    (limited?"  ·  仅接收可用余量":"");
                RememberPickups(replica,null);
                replica.PickupFrozen=false;confirmingPickup=true;
            }
            private void ConfirmPickups(){
                if(!confirmingPickup)return;
                confirmingPickup=false;replica.PickupUntil=Time.realtimeSinceStartup+20;
                Show(replica.PickupNotice);
                Debug.Log("[Galaxy Pickup] settled "+mining.Id+" kg="+approvedKg+" relics="+approvedRelics);
            }
        }
    }
}
