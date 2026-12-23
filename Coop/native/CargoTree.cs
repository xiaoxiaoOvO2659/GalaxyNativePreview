using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // The vanilla payload walks only GetComponent<Storage>() on each item.
        // Mirror its off-grid flag on additional pockets of cross-owner payloads only.
        private static void TransitPockets(RailGunPayload.StatesInstance flight,bool landed)
        {
            var origin=flight.gameObject.GetComponent<TransitOrigin>();
            var marker=SaveGame.Instance==null?null:SaveGame.Instance.GetComponent<SubscribedPlanet>();
            if(origin==null || (!PeerPlanet(marker,origin.Source) &&
                !PeerPlanet(marker,flight.sm.destinationWorld.Get(flight))))return;
            var root=flight.gameObject.GetComponent<Storage>();
            if(root!=null)ProtectExtraSlots(root,landed,false);
        }
        private static void ProtectExtraSlots(Storage store,bool landed,bool extra)
        {
            foreach(var item in store.items){
                if(item==null)continue;
                if(extra){
                    var pickup=item.GetComponent<Pickupable>();
                    if(pickup!=null)pickup.deleteOffGrid=landed;
                }
                var bins=item.GetComponents<Storage>();
                for(int i=0;i<bins.Length;i++)ProtectExtraSlots(bins[i],landed,extra || i>0);
            }
        }
        [HarmonyPatch(typeof(RailGunPayload.StatesInstance),"Launch")]
        private static class LaunchPockets
        {
            private static void Postfix(RailGunPayload.StatesInstance __instance){TransitPockets(__instance,false);}
        }
        [HarmonyPatch(typeof(RailGunPayload.StatesInstance),"MoveToSpace")]
        private static class FlightPockets
        {
            private static void Prefix(RailGunPayload.StatesInstance __instance){TransitPockets(__instance,false);}
        }
        [HarmonyPatch(typeof(RailGunPayload.StatesInstance),"MoveToWorld")]
        private static class ArrivalPockets
        {
            private static void Postfix(RailGunPayload.StatesInstance __instance){TransitPockets(__instance,true);}
        }

        private sealed partial class PairRoom
        {
            private const int PocketDepth=6, PocketCount=16, PocketItems=512;
            private static bool BionicPart(GameObject obj)
            {
                var tag=obj.GetComponent<KPrefabID>().PrefabTag.Name;
                return obj.GetComponent<Electrobank>()!=null || obj.GetComponent<BionicUpgradeComponent>()!=null ||
                    tag==EmptyElectrobankConfig.ID || tag==GarbageElectrobankConfig.ID;
            }
            // Same data for installed and loose banks. The fourth field belongs only to self chargers.
            private static float[] ReadBank(Electrobank bank)
            {
                if(bank==null)return null;
                var self=bank as SelfChargingElectrobank;
                var state=new float[self==null?3:4];
                state[0]=bank.Charge;
                state[1]=(float)AccessTools.Field(typeof(Electrobank),"currentHealth").GetValue(bank);
                state[2]=(float)AccessTools.Field(typeof(Electrobank),"timeSincePowerDrawn").GetValue(bank);
                if(self!=null)state[3]=self.LifetimeRemaining;
                return state;
            }
            private static void CheckBank(GameObject prefab,float[] b)
            {
                var bank=prefab==null?null:prefab.GetComponent<Electrobank>();
                bool self=bank is SelfChargingElectrobank;
                if((bank!=null)!=(b!=null) || (b!=null && (b.Length!=(self?4:3) ||
                    !(b[0]>=0 && b[0]<=(float)AccessTools.Field(typeof(Electrobank),"capacity").GetValue(null) &&
                      b[1]>0 && b[1]<=10 && b[2]>=0 && b[2]<1e10f && (!self || (b[3]>0 && b[3]<=90000))))))
                    throw new InvalidDataException("仿生电池电量、健康值或寿命无效");
            }
            private static void WriteBank(GameObject obj,float[] b)
            {
                if(b==null)return;
                var bank=obj.GetComponent<Electrobank>();
                AccessTools.Field(typeof(Electrobank),"charge").SetValue(bank,b[0]);
                AccessTools.Field(typeof(Electrobank),"currentHealth").SetValue(bank,b[1]);
                AccessTools.Field(typeof(Electrobank),"timeSincePowerDrawn").SetValue(bank,b[2]);
                if(bank is SelfChargingElectrobank)
                    AccessTools.Field(typeof(SelfChargingElectrobank),"lifetimeRemaining").SetValue(bank,b[3]);
            }

            // A name may occur more than once. Match the nth occurrence, never a Unity object ID.
            private static string PocketKey(Storage s){return s.storageID.Name??"";}
            private static Storage[] MatchPockets(GameObject obj,Special s)
            {
                var slots=obj.GetComponents<Storage>().ToList();
                if(s.Keys==null || s.Bins==null || slots.Count!=s.Keys.Length || s.Bins.Length!=slots.Count ||
                    slots.Count>PocketCount || s.Contents!=null)throw new InvalidDataException("装备仓位数不符 "+s.Tag);
                return s.Keys.Select(key=>{
                    int index=slots.FindIndex(x=>PocketKey(x)==key);
                    if(index<0)throw new InvalidDataException("装备仓位缺失 "+s.Tag);
                    var slot=slots[index];
                    slots.RemoveAt(index);
                    return slot;
                }).ToArray();
            }
            private static void CapturePockets(GameObject obj,Special s,HashSet<int> seen,int depth)
            {
                var slots=obj.GetComponents<Storage>();
                if(slots.Length==0)return;
                if(slots.Length>PocketCount)throw new InvalidDataException("装备仓位过多");
                s.Keys=slots.Select(PocketKey).ToArray();
                s.Bins=slots.Select(bin=>{
                    var items=new List<StackView>();
                    foreach(var child in bin.items){
                        if(child==null)throw new InvalidDataException("装备仓内物品缺失");
                        var p=child.GetComponent<PrimaryElement>();
                        if(p!=null && p.Mass==0 && child.GetComponent<SubstanceChunk>()!=null)continue;
                        var v=CabinStack(child,false,seen,depth+1);
                        if(v==null || (v.Tag==null && child.GetComponent<SubstanceChunk>()==null))
                            throw new InvalidDataException("不支持的装备仓内物品 "+child.name);
                        items.Add(v);
                    }
                    return items.ToArray();
                }).ToArray();
            }
            private static void CheckPockets(Special s,GameObject prefab,int depth,ref int remaining)
            {
                if(s.Keys==null && s.Bins==null){
                    if(s.Contents==null && prefab.GetComponent<Storage>()!=null)
                        throw new InvalidDataException("缺少装备库存 "+s.Tag);
                    return;
                }
                MatchPockets(prefab,s);
                foreach(var bin in s.Bins){
                    if(bin==null || bin.Length>remaining || (depth>=PocketDepth && bin.Length!=0))
                        throw new InvalidDataException("装备库存层数或数量异常");
                    foreach(var v in bin){
                        if(--remaining<0 || v==null || v.Unit!=null)
                            throw new InvalidDataException("无效嵌套物品");
                        if(v.Extra!=null){
                            if(v.Tag!=v.Extra.Tag || ElementLoader.FindElementByHash(v.Element)==null)
                                throw new InvalidDataException("仓内物品类型错误");
                            CheckSpecialNode(v,depth+1,ref remaining);
                        }else{
                            ValidateStack(v);
                            if(v.Tag!=null && KnownSpecial(Prefab(v.Tag)))
                                throw new InvalidDataException("仓内物品缺少专有属性");
                        }
                    }
                }
            }
            private static void RestorePockets(GameObject obj,Special s,int cell)
            {
                if(s.Bins==null)return;
                var slots=MatchPockets(obj,s);
                for(int i=0;i<slots.Length;i++)FillCabinStore(slots[i],cell,s.Bins[i]);
            }
            // Storage.OnForcedCleanUp can drop children into the world if the parent is destroyed first.
            internal static void DrainCargo(Storage bin)
            {
                foreach(var child in bin.items.ToArray())if(child!=null){
                    if(IsSpecialUnit(child))RetirePerson(child);
                    foreach(var inner in child.GetComponents<Storage>())DrainCargo(inner);
                }
                if(bin.items.Count!=0)bin.ConsumeAllIgnoringDisease();
            }
        }
    }
}
