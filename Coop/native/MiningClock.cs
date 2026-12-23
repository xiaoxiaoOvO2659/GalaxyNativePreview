using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Item = StarmapHexCellInventory.SerializedItem;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Persist UTC intervals, never an elapsed timer starting at the previous
        // save date. A newly loaded scene starts its own interval at zero.
        private static int MineKey(AxialI h){return (h.r<<16) | (h.q&65535);}
        private static float Value(Dictionary<int,float> map,AxialI h){
            float amount;
            return map.TryGetValue(MineKey(h),out amount)?amount:0;
        }
        private static void SetBalance(SubscribedPlanet m,AxialI hex,HarvestablePOIStates.Instance d,float amount){
            int k=MineKey(hex);
            if(amount<0)m.MineDebt[k]=-amount;else m.MineDebt.Remove(k);
            d.poiCapacity=Math.Min(Math.Max(0,amount),d.configuration.GetMaxCapacity());
        }
        private static float Rate(HarvestablePOIStates.Instance d){
            var t=d.configuration.GetRechargeTime();
            return t>0?d.configuration.GetMaxCapacity()/t:0;
        }
        [HarmonyPatch(typeof(HarvestablePOIStates.Instance),"RechargePOI")]
        private static class UseRealClock {
            private static bool Prefix(){return !SplitFlight();}
        }
        private static bool OfflineGuest(){
            return pair==null || pair.AwaitingMiningPeer();
        }
        private static void ClockTick(bool flush){
            var m=SkyMarker();
            if(m==null || !m.Crewless || ClusterGrid.Instance==null || Game.Instance==null ||
                !Game.Instance.GameStarted() || Game.Instance.IsLoading())return;
            long now=System.DateTime.UtcNow.Ticks;
            long last=m.MineTick;
            if(last==0 || now<=last){m.MineTick=now;return;}
            if(!flush && now-last<TimeSpan.TicksPerSecond)return;
            m.MineTick=now;
            if(m.MapGuest && (!OfflineStock() || m.PendingMine!=null))return;
            var spans=m.MineWindows;
            long added=MiningIntervals.Add(spans,last,now);
            if(added==0)return;
            float seconds=(float)(added/(double)TimeSpan.TicksPerSecond);
            foreach(var entry in ClusterGrid.Instance.cellContents){
                foreach(var e in entry.Value){
                    if(!(e is HarvestablePOIClusterGridEntity))continue;
                    var d=e.GetSMI<HarvestablePOIStates.Instance>();
                    if(d==null || d.configuration==null || d.configuration.typeId==HashedString.Invalid)continue;
                    float debt=Value(m.MineDebt,entry.Key);
                    if(debt==0 && d.poiCapacity>=d.configuration.GetMaxCapacity())continue;
                    SetBalance(m,entry.Key,d,d.poiCapacity-debt+Rate(d)*seconds);
                }
            }
        }
        // Time active on A but not B. Both lists are sorted, disjoint intervals.
        internal static double ExclusiveSeconds(List<long> a,List<long> b){
            long duration=0;
            for(int i=0,j=0;i<a.Count;i+=2){
                long start=a[i],end=a[i+1];
                duration+=end-start;
                while(j<b.Count && b[j+1]<=start)j+=2;
                for(int k=j;k<b.Count && b[k]<end;k+=2)
                    duration-=Math.Max(0,Math.Min(end,b[k+1])-Math.Max(start,b[k]));
            }
            return duration/(double)TimeSpan.TicksPerSecond;
        }
        private sealed class Ore
        {
            internal float Used;
            internal List<Item> Left=new List<Item>();
            internal double Mass {get{return Left.Sum(x=>(double)x.Mass);}}
        }
        private sealed class Consumption
        {
            internal readonly Dictionary<AxialI,Ore> Rows=new Dictionary<AxialI,Ore>();
            internal byte[] Encode(){
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(Rows.Count);
                    foreach(var entry in Rows){
                        var a=entry.Value;
                        w.Write(entry.Key.r);w.Write(entry.Key.q);w.Write(a.Used);w.Write(a.Left.Count);
                        foreach(var x in a.Left){
                            w.Write((int)ElementLoader.GetElement(x.ID).id);w.Write(x.Mass);
                        }
                    }
                    return s.ToArray();
                }
            }
            internal static Consumption Read(byte[] raw){
                var result=new Consumption();
                if(raw==null)return result;
                using(var r=new BinaryReader(new MemoryStream(raw,false))){
                    int n=r.ReadInt32();
                    if(n<0 || n>512)throw new InvalidDataException("离线采矿格数错误");
                    for(int i=0;i<n;i++){
                        var hex=new AxialI(r.ReadInt32(),r.ReadInt32());
                        var row=new Ore{Used=r.ReadSingle()};
                        int count=r.ReadInt32();
                        if(!(row.Used>0 && row.Used<float.MaxValue) || count<0 || count>64)
                            throw new InvalidDataException("离线采矿数据错误");
                        for(int k=0;k<count;k++){
                            var e=ElementLoader.FindElementByHash((SimHashes)r.ReadInt32());
                            float kg=r.ReadSingle();
                            if(e==null || !(kg>0 && kg<=row.Used+Tolerance(row.Used)) || row.Left.Any(x=>x.ID==e.tag))
                                throw new InvalidDataException("离线矿物清单错误");
                            row.Left.Add(new Item(e.tag,kg,e.state));
                        }
                        if(row.Mass>row.Used+Tolerance(row.Used))throw new InvalidDataException("剩余矿物超过开采量");
                        result.Rows.Add(hex,row);
                    }
                    if(r.BaseStream.Position!=raw.Length)throw new InvalidDataException("离线采矿记录长度错误");
                }
                return result;
            }
        }
        private static float Tolerance(float kg){return Math.Max(.002f,kg*.00002f);}
        // Only ore generated by this offline guest is collectible. The public
        // floating stock seen before disconnection still belongs to the host.
        private sealed class LocalDig
        {
            internal SubscribedPlanet Owner;
            internal Consumption Log;
            internal Ore Row;
            internal StarmapHexCellInventory Inventory;
            internal double Before;
            internal bool Drill;
            internal RocketModuleCluster Collector;
            internal Storage Bay;
            internal List<Item> Public;
            internal void BeforeDrill(){
                // Keep pre-existing debris out of the native drill-output counter.
                Public=new List<Item>();
                foreach(var item in Inventory.Items){
                    var local=Row.Left.FirstOrDefault(x=>x.ID==item.ID);
                    float mass=item.Mass-(local==null?0:local.Mass);
                    if(mass>0)Public.Add(new Item(item.ID,mass,item.StateMask));
                }
                Inventory.Items=Row.Left;
            }
            internal bool Extract(Tag tag,ref float mass,ref float result){
                var local=Row.Left.FirstOrDefault(x=>x.ID==tag);
                if(local!=null && local.Mass>0){
                    mass=Math.Min(mass,local.Mass);
                    return true;
                }
                result=PairRoom.StagePickup(Collector,Inventory,Inventory.Items.FirstOrDefault(x=>x.ID==tag),mass,false);
                return false;
            }
            internal void Extracted(Tag tag,float kg){
                if(!(kg>0))return;
                var local=Row.Left.FirstOrDefault(x=>x.ID==tag);
                if(local==null)return;
                local.Mass-=kg;
                if(local.Mass<=0)Row.Left.Remove(local);
            }
            internal void Finish(){
                if(Drill){
                    Row.Left=Inventory.Items;
                    Row.Used+=(float)Math.Max(0,Row.Mass-Before);
                }
                if(Row.Used>0)Owner.OfflineOre=Log.Encode();
                if(Drill && Public.Count!=0){
                    foreach(var other in Public){
                        var local=Inventory.Items.FirstOrDefault(x=>x.ID==other.ID);
                        if(local==null)Inventory.Items.Add(other);else local.Mass+=other.Mass;
                    }
                    Inventory.gameObject.Trigger((int)GameHashes.OnStorageChange);
                }
            }
        }
        private static LocalDig BeginDig(AxialI hex,bool drill){
            var mark=SkyMarker();
            if(!CanHold(mark))return null;
            var log=Consumption.Read(mark.OfflineOre);
            Ore row;
            if(!log.Rows.TryGetValue(hex,out row)){
                log.Rows.Add(hex,row=new Ore());
            }
            var inv=ClusterGrid.Instance.AddOrGetHexCellInventory(hex);
            var dig=new LocalDig{Owner=mark,Log=log,Row=row,Before=row.Mass,Inventory=inv,Drill=drill};
            if(drill)dig.BeforeDrill();
            return dig;
        }
        // Both native host extraction and guest offline extraction call this
        // stock method. Online guest grants go through DrillStock separately.
        [HarmonyPatch(typeof(HarvestablePOIStates.Instance),"DeltaPOICapacity")]
        private static class RecordHostDrill {
            private static void Prefix(HarvestablePOIStates.Instance __instance,float __0){
                var m=SkyMarker();
                if(!(__0<0) || m==null || !m.Crewless || m.MapGuest)return;
                var grid=__instance.GetComponent<HarvestablePOIClusterGridEntity>();
                if(grid!=null)m.HostDug[MineKey(grid.Location)]=Value(m.HostDug,grid.Location)-__0;
            }
        }

        private sealed partial class PairRoom
        {
            internal bool AwaitingMiningPeer(){return peerInstance==Guid.Empty && !sessionReady && fault==null;}
            // Freeze before applying the first public baseline. Keep the report
            // in the original save until a matching durable grant is accepted.
            private void FreezeMine(){
                if(binding.Host || replica.PendingMine!=null || (replica.OfflineOre==null && replica.MineWindows.Count==0 && replica.HeldPickup==null))return;
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(replica.MineSaved);w.Write(replica.MineAnchor);
                    MiningIntervals.Write(w,replica.MineWindows,fourLane);
                    var ore=replica.OfflineOre??new Consumption().Encode();
                    w.Write(ore.Length);w.Write(ore);
                    foreach(var hex in ClusterGrid.Instance.cellContents.Keys){
                        var cell=new Stock(hex);
                        var site=cell.Artifact;
                        // int.MinValue is outside the axial grid. Existing deposit-only reports stay readable.
                        if(site!=null && site.configuration!=null && !site.configuration.DestroyOnHarvest() &&
                            site.poiCharge>0 && !site.HasArtifactAvailableInHexCell()){
                            w.Write(int.MinValue);w.Write(hex.r);w.Write(hex.q);
                            w.Write((int)harvestCount.GetValue(site));w.Write(site.poiCharge);
                        }
                        var d=cell.Deposit;
                        if(d==null)continue;
                        w.Write(hex.r);w.Write(hex.q);w.Write(d.poiCapacity-Value(replica.MineDebt,hex));
                    }
                    if(s.Length>PairProtocol.MiningLimit-128)throw new InvalidDataException("离线采矿记录超出单批上限，保留原档");
                    replica.PendingMine=s.ToArray();
                }
            }
            private Batch ReconcileRequest(){
                return new Batch{State=Requested,Number=checked(mining.Number+1),Id=Guid.NewGuid(),
                    Previous=mining.Id,Balance=replica.PendingMine};
            }
            private void MergeMine(){
                List<long> spans;
                var remote=new Dictionary<AxialI,float>();
                var charging=new Dictionary<AxialI,float>();
                Consumption log;
                long saved,anchor;
                using(var r=new BinaryReader(new MemoryStream(mineInbox.Balance,false))){
                    saved=r.ReadInt64();anchor=r.ReadInt64();
                    spans=MiningIntervals.Read(r,fourLane);
                    int size=r.ReadInt32();
                    if(size<4 || size>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("采矿清单长度错误");
                    log=Consumption.Read(r.ReadBytes(size));
                    while(r.BaseStream.Position<r.BaseStream.Length){
                        if(r.ReadInt32()==int.MinValue){
                            var at=ReadHex(r);
                            int gen=r.ReadInt32();
                            float charge=r.ReadSingle();
                            if(gen<0 || !(charge>0 && charge<=1))throw new InvalidDataException("文物再生记录异常");
                            var site=new Stock(at).Artifact;
                            if(site!=null && (int)harvestCount.GetValue(site)==gen && site.configuration!=null &&
                                !site.configuration.DestroyOnHarvest() && !site.HasArtifactAvailableInHexCell())
                                charging.Add(at,charge);
                            continue;
                        }
                        r.BaseStream.Position-=4;
                        var hex=ReadHex(r);var d=new Stock(hex).Deposit;
                        float kg=r.ReadSingle();
                        if(d==null || float.IsNaN(kg) || float.IsInfinity(kg) || kg>d.configuration.GetMaxCapacity()+.01f)
                            throw new InvalidDataException("好友矿点与本局不匹配");
                        remote.Add(hex,kg);
                    }
                }
                foreach(var kv in log.Rows){
                    if(!remote.ContainsKey(kv.Key))throw new InvalidDataException("离线采矿记录缺少对应矿点");
                    var weights=new Stock(kv.Key).Deposit.configuration.GetElementsWithWeights();
                    float sum=weights.Values.Sum();
                    foreach(var x in kv.Value.Left){
                        float weight;
                        if(!weights.TryGetValue(ElementLoader.GetElement(x.ID).id,out weight) || !(sum>0) ||
                            x.Mass>kv.Value.Used*weight/sum+Tolerance(kv.Value.Used))
                            throw new InvalidDataException("未入舱矿物与矿点配比不符");
                    }
                }
                // The previous authoritative snapshot already includes host time
                // up to its anchor. Never credit those hours a second time.
                var windows=new List<long>();
                for(int i=0;i<replica.MineWindows.Count;i+=2){
                    long end=replica.MineWindows[i+1],start=Math.Max(anchor,replica.MineWindows[i]);
                    if(end>start){windows.Add(start);windows.Add(end);}
                }
                float guestSeconds=(float)ExclusiveSeconds(spans,fourLane?replica.MineWindows:windows);
                float hostSeconds=(float)ExclusiveSeconds(windows,spans);
                foreach(var kv in remote){
                    var hex=kv.Key;var d=new Stock(hex).Deposit;
                    float local=d.poiCapacity-Value(replica.MineDebt,hex);
                    float rate=Rate(d);
                    float hostUsed=Value(replica.HostDug,hex);
                    Ore row;
                    float guestUsed=log.Rows.TryGetValue(hex,out row)?row.Used:0;
                    // Credit only non-overlapping active time. On a contested
                    // deposit both withdrawals survive, including a negative balance.
                    float balance=local+rate*guestSeconds;
                    if(fourLane){
                        balance-=guestUsed;
                    }else if(guestUsed>0 && hostUsed>0){
                        balance-=guestUsed;
                    }else if(guestUsed>0 || (hostUsed==0 && saved>replica.MineSaved)){
                        balance=kv.Value+rate*hostSeconds;
                    }
                    SetBalance(replica,hex,d,balance);
                    if(row!=null){
                        foreach(var x in row.Left)
                            ClusterGrid.Instance.AddOrGetHexCellInventory(hex).AddItem(ElementLoader.GetElement(x.ID),x.Mass);
                        Debug.Log("[Galaxy Mining] merge "+hex+" guest="+guestUsed+" host="+hostUsed+
                            " uncollected="+row.Mass+" balance="+balance);
                    }
                }
                foreach(var kv in charging){
                    var site=new Stock(kv.Key).Artifact;
                    if(site.poiCharge>=kv.Value || site.HasArtifactAvailableInHexCell())continue;
                    // Setting the parameter may synchronously trigger the native spawn and reset.
                    site.poiCharge=kv.Value;
                    if(site.poiCharge>=1 && !site.HasArtifactAvailableInHexCell())
                        ArtifactPOIStates.SpawnArtifactOnHexCellIfFullyCharged(site);
                    Debug.Log("[Galaxy Pickup] merged recharge "+kv.Key+" fraction="+kv.Value);
                }
                replica.HostDug.Clear();if(fourLane)MergeWindows(spans);else replica.MineWindows.Clear();
                mineWrite.Balance=mineInbox.Id.ToByteArray();
                sentCells.Clear();
                Debug.Log("[Galaxy Mining] merge "+mineInbox.Id+" guest-only seconds="+guestSeconds+" host-only seconds="+hostSeconds);
            }
            private void AcceptMine(){
                if(mining.Balance==null || mineInbox.Balance.Length!=16 || new Guid(mineInbox.Balance)!=mining.Id ||
                    replica.PendingMine==null || !mining.Balance.SequenceEqual(replica.PendingMine))
                    throw new InvalidDataException("离线采矿回执与本地记录不符");
                replica.PendingMine=null;replica.OfflineOre=null;replica.MineWindows.Clear();
                Debug.Log("[Galaxy Mining] applied "+mining.Id);
            }
        }
    }
}
