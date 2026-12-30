using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static bool IsDropLander(GameObject obj)
        {
            var id=obj.GetComponent<KPrefabID>().PrefabTag.Name;
            return id==PioneerLanderConfig.ID || id==ScoutLanderConfig.ID;
        }

        [HarmonyPatch]
        private static class IdentifySpecial
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                foreach(var type in new[]{typeof(ScoutLanderConfig),typeof(EscapePodConfig),typeof(DebrisPayloadConfig)})
                    yield return AccessTools.Method(type,"CreatePrefab");
            }
            private static void Postfix(GameObject __result){__result.AddOrGet<TransitOrigin>();}
        }

        // Hull, crew and cabin debris are created by three calls, sometimes
        // on different frames. Each source is the original craft GameObject.
        [ThreadStatic] private static FlightIdentity evacuation;
        [HarmonyPatch]
        private static class RescueSource {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
                yield return AccessTools.Method(typeof(CraftModuleInterface),"CompleteSelfDestruct");
                yield return AccessTools.Method(typeof(WorldContainer),"SpacePodAllDupes");
                yield return AccessTools.Method(typeof(WorldContainer),"TransferResourcesToDebris");
            }
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Component __instance,out FlightIdentity __state){
                __state=evacuation;
                evacuation=__instance.GetComponent<FlightIdentity>();
            }
            private static void Finalizer(FlightIdentity __state){evacuation=__state;}
        }
        // The original game chooses the nearest visible asteroid, splits the wreck
        // and launches the pods. Only intercept the destination event for a peer.
        [HarmonyPatch]
        private static class LaunchRescue
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(TravellingCargoLander.StatesInstance),"Travel");
                yield return AccessTools.Method(typeof(RailGunPayload.StatesInstance),"Travel");
            }
            private static void Prefix(object __instance,AxialI __0,AxialI __1)
            {
                if(!SplitFlight())return;
                var life=__instance as TravellingCargoLander.StatesInstance;
                var obj=life!=null?life.gameObject:((RailGunPayload.StatesInstance)__instance).gameObject;
                if(!IsEscapeOrDebris(obj))return;
                int id=ClusterUtil.GetAsteroidWorldIdAtLocation(__1);
                var mark=obj.GetComponent<TransitOrigin>();
                if(mark.IntendedWorld<0)mark.IntendedWorld=id;
                if(id<0 || LocalScene(id))return;
                if(mark.RescueTarget<0){
                    int source=evacuation!=null?evacuation.Source:ClusterUtil.GetAsteroidWorldIdAtLocation(__0);
                    if(source<0 || !LocalScene(source)){
                        Show("逃生舱或残骸的发射星球无法确认，暂停跨星交割");
                        source=-1;
                    }
                    // Never misattribute a rescue to the local starting planet.
                    // A missing origin is rejected by CheckedRoute before any debit.
                    if(string.IsNullOrEmpty(mark.Transfer))mark.Stamp(source);
                    mark.RescueTarget=id;
                }
            }
            private static void Postfix(object __instance,AxialI __0,AxialI __1)
            {
                if(__0!=__1)return;
                var life=__instance as TravellingCargoLander.StatesInstance;
                var obj=life!=null?life.gameObject:((RailGunPayload.StatesInstance)__instance).gameObject;
                var mark=obj.GetComponent<TransitOrigin>();
                if(mark!=null && mark.RescueTarget>=0){
                    mark.Queued=true;
                    var lane=FreightFor(mark.RescueTarget);if(lane!=null)lane.RescueArrived(obj);
                }
            }
        }
        private static bool IsEscapeOrDebris(GameObject obj)
        {
            var id=obj.GetComponent<KPrefabID>().PrefabTag.Name;
            return id==EscapePodConfig.ID || id==DebrisPayloadConfig.ID;
        }
        private static bool InterceptRescue(ClusterDestinationSelector selector,ClusterLocationChangedEvent change)
        {
            var tag=selector.GetComponent<TransitOrigin>();
            if(tag==null || tag.RescueTarget<0 || change.newLocation!=selector.GetDestination())return false;
            tag.Queued=true;
            var lane=FreightFor(tag.RescueTarget);if(lane!=null)lane.RescueArrived(selector.gameObject);
            return true;
        }
        [HarmonyPatch(typeof(TravellingCargoLander.StatesInstance),"LandingUpdate")]
        private static class WaitForArrivalSave
        {
            private static bool Prefix(TravellingCargoLander.StatesInstance __instance)
            {
                return committing==null || committing.MayDescend(__instance.gameObject);
            }
        }

        private sealed partial class PairRoom
        {
            // Preserve the original closest-asteroid selection even for an unclaimed
            // destination. Resolve its owner once before releasing the native landing event.
            private readonly List<GameObject> awaitingRescueOwner=new List<GameObject>();
            internal void RescueArrived(GameObject obj)
            {
                var tag=obj.GetComponent<TransitOrigin>();
                tag.Queued=true;
                if(PeerDestination(tag.RescueTarget))AtBoundary(obj);
                else if(!awaitingRescueOwner.Contains(obj))awaitingRescueOwner.Add(obj);
            }
            private void ResolveRescue()
            {
                if(awaitingRescueOwner.Count==0 || !freightReady || committing!=null || staged!=null || fault!=null)return;
                var obj=awaitingRescueOwner[0];
                if(obj==null)throw new InvalidDataException("在途救生载具已失效");
                var tag=obj.GetComponent<TransitOrigin>();
                int target=tag.RescueTarget;
                if(PeerDestination(target))AtBoundary(obj);
                else if(LocalPlanet(target)){
                    tag.Queued=false;tag.RescueTarget=-1;
                    if(obj.GetComponent<KPrefabID>().PrefabTag.Name==EscapePodConfig.ID){
                        var sm=obj.GetSMI<TravellingCargoLander.StatesInstance>();
                        sm.GoTo(sm.sm.travel.transferWorlds);
                    }else{
                        var sm=obj.GetSMI<RailGunPayload.StatesInstance>();
                        sm.GoTo(sm.sm.travel.transferWorlds);
                    }
                }else{ClaimPioneer(obj,target);return;}
                awaitingRescueOwner.RemoveAt(0);
            }
            private const int RescueCode=-24501;
            private static bool IsRescue(byte[] frame){return frame.Length>=12 && BitConverter.ToInt32(frame,8)==RescueCode;}
            private static bool IsRescueObject(GameObject obj)
            {
                return IsEscapeOrDebris(obj) || obj.GetComponent<KPrefabID>().PrefabTag.Name==ScoutLanderConfig.ID;
            }
            private sealed class SpecialUnit
            {
                public byte[] Passenger;
                public float? Battery,Age;
                public StackView[][] Inventory;
                public float?[] Life;
                public Dictionary<string,float> Eggs;
                public string Name;
            }
            private sealed class Rescue
            {
                public string Tag;
                public StackView Hull;
                public byte[] Passenger;
                public StackView[][] Stores;
                internal bool People{get{return Passenger!=null || HasPassenger(Stores);}}
            }
            private Rescue pendingRescue;
            private static bool HasPassenger(StackView[][] stores)
            {
                return stores.Any(s=>s.Any(v=>v.Unit!=null && v.Unit.Passenger!=null));
            }
            private static bool IsSpecialUnit(GameObject o)
            {
                return IsDropLander(o) || o.GetComponent<KPrefabID>().PrefabTag.Name==ScoutRoverConfig.ID ||
                    o.GetComponent<CreatureBrain>()!=null;
            }
            private static StackView BodyOf(GameObject obj)
            {
                var p=obj.GetComponent<PrimaryElement>();
                return new StackView{Tag=obj.GetComponent<KPrefabID>().PrefabTag.Name,Temp=Heat381.Read(p),Mass=p.Mass,
                    Element=p.ElementID,Disease=p.DiseaseIdx,Count=p.DiseaseCount};
            }
            private static byte[] StoredPerson(GameObject obj)
            {
                var box=obj.GetComponent<MinionStorage>();
                if(box==null || box.GetStoredMinionInfo().Count==0)return null;
                var id=box.GetStoredMinionInfo().Single().serializedMinion.Get().GetComponent<StoredMinionIdentity>();
                if(id.equippedItems!=null && id.equippedItems.Count>0)throw new InvalidDataException("封存乘员含外部装备引用");
                return PersonBytes(id,true);
            }
            private static void PutPerson(GameObject obj,byte[] bytes)
            {
                if(bytes==null)return;
                var box=obj.GetComponent<MinionStorage>();
                if(box==null || box.GetStoredMinionInfo().Count!=0)throw new InvalidDataException("着陆舱座位异常");
                using(var r=new CrewReader(bytes)){
                    var stored=ReadPerson(r,true);
                    var name=stored.GetComponent<StoredMinionIdentity>().storedName;
                    box.SetStoredMinionInfo(new List<MinionStorage.Info>{
                        new MinionStorage.Info(name,new Ref<KPrefabID>(stored.GetComponent<KPrefabID>()))});
                }
            }
            private static StackView PackUnit(GameObject obj)
            {
                var v=BodyOf(obj);
                var u=v.Unit=new SpecialUnit{Passenger=StoredPerson(obj)};
                var bins=obj.GetComponents<Storage>();
                if(bins.Any(s=>s.items.Any(i=>i!=null))){
                    if(bins.Any(s=>s.items.Any(i=>i!=null && IsSpecialUnit(i) &&
                        !NestedUnit(v.Tag,i.GetComponent<KPrefabID>().PrefabTag.Name))))
                        throw new InvalidDataException("特殊载荷不支持此嵌套 "+v.Tag);
                    u.Inventory=CabinStores(obj);
                }
                var name=obj.GetComponent<UserNameable>();
                if(name!=null)u.Name=name.savedName;
                if(v.Tag==ScoutRoverConfig.ID){
                    var charge=Db.Get().Amounts.InternalChemicalBattery.Lookup(obj);
                    if(charge!=null)u.Battery=charge.value;
                }
                if(!IsDropLander(obj)){
                    u.Life=LifeValues(obj,null);
                    var age=Db.Get().Amounts.Age.Lookup(obj);
                    if(age!=null)u.Age=age.value;
                    var fertility=obj.GetSMI<FertilityMonitor.Instance>();
                    if(fertility!=null && fertility.breedingChances!=null){
                        u.Eggs=new Dictionary<string,float>();
                        foreach(var c in fertility.breedingChances)u.Eggs[c.egg.Name]=c.weight;
                    }
                }
                return v;
            }
            private static void CheckBody(StackView v)
            {
                NormalizeStack(v);
                if(v!=null)CleanGerms382(ref v.Disease,ref v.Count);
                if(v==null || v.Extra!=null || !(v.Mass>0 && v.Mass<=1e7f) ||
                    v.Count<0 || (v.Disease!=255 && v.Disease>=Db.Get().Diseases.resources.Count) ||
                    ElementLoader.FindElementByHash(v.Element)==null)throw new InvalidDataException("特殊载荷物质错误");
            }
            // Do not allow arbitrary recursion or passengers in non-crew containers.
            private static bool NestedUnit(string parent,string child)
            {
                return parent==ScoutLanderConfig.ID && child==ScoutRoverConfig.ID;
            }
            private static void CheckUnit(StackView v,Storage store)
            {
                CheckBody(v);
                var prefab=Prefab(v.Tag);
                var u=v.Unit;
                var bay=store.GetComponent<SpecialCargoBayClusterReceptacle>();
                var type=store.GetComponent<KPrefabID>().PrefabTag.Name;
                bool scout=v.Tag==ScoutLanderConfig.ID || v.Tag==ScoutRoverConfig.ID;
                bool pioneer=v.Tag==PioneerLanderConfig.ID;
                bool allowed=type==DebrisPayloadConfig.ID || (scout?(type==ScoutModuleConfig.ID ||
                    (type==ScoutLanderConfig.ID && v.Tag==ScoutRoverConfig.ID)):pioneer?type==PioneerModuleConfig.ID:
                    (bay!=null && store!=bay.sideProductStorage) ||
                    (type=="GravitasCreatureManipulator" && prefab!=null && prefab.GetComponent<CreatureBrain>()!=null));
                if(u.Inventory!=null && (prefab==null || u.Inventory.Length!=prefab.GetComponents<Storage>().Length ||
                    u.Inventory.Any(a=>a==null || a.Any(x=>x==null || (x.Unit!=null && !NestedUnit(v.Tag,x.Tag))))))
                    throw new InvalidDataException("特殊载荷内部仓位不符");
                if(!allowed || prefab==null || !IsSpecialUnit(prefab) || (u.Passenger!=null && !pioneer) ||
                    (u.Life!=null && (u.Life.Length!=12 || u.Life.Any(x=>x.HasValue && !(Math.Abs(x.Value)<1e10f)))) ||
                    (u.Eggs!=null && u.Eggs.Any(k=>!(k.Value>=0 && k.Value<=1))) ||
                    (u.Name!=null && u.Name.Length>256) || (u.Age.HasValue && !(u.Age>=0 && u.Age<1e8f)) ||
                    (u.Battery.HasValue && !(u.Battery>=0 && u.Battery<1e9f)))
                    throw new InvalidDataException("特殊载荷与仓位不符 "+type+" / "+v.Tag);
            }
            private static void SetBody(GameObject obj,StackView v)
            {
                CheckBody(v);
                var p=obj.GetComponent<PrimaryElement>();
                if(p.ElementID!=v.Element)p.SetElement(v.Element,false);
                p.Mass=v.Mass;
                RestoreStack(obj,v);
            }
            private static GameObject SpawnUnit125(int cell,StackView v)
            {
                var obj=Util.KInstantiate(Prefab(v.Tag),Grid.CellToPosCBC(cell,Grid.SceneLayer.Creatures));
                var u=v.Unit;
                SetBody(obj,v);
                PutPerson(obj,u.Passenger);
                obj.SetActive(true);
                if(u.Inventory!=null){
                    var bins=obj.GetComponents<Storage>();
                    if(bins.Length!=u.Inventory.Length)
                        throw new InvalidDataException("特殊载荷内部仓位不符");
                    for(int i=0;i<bins.Length;i++)FillCabinStore(bins[i],cell,u.Inventory[i]);
                }
                var name=obj.GetComponent<UserNameable>();
                if(!string.IsNullOrEmpty(u.Name) && name!=null)name.SetName(u.Name);
                if(u.Life!=null)RestoreLifeValues(new SceneEntry{Kind="animal",Life=u.Life,EggWeights=u.Eggs},obj);
                if(u.Age.HasValue)Db.Get().Amounts.Age.Lookup(obj).SetValue(u.Age.Value);
                if(u.Battery.HasValue)Db.Get().Amounts.InternalChemicalBattery.Lookup(obj).SetValue(u.Battery.Value);
                return obj;
            }
            private static void PutUnit(Storage store,int cell,StackView v)
            {
                var obj=SpawnUnit125(cell,v);
                var bay=store.GetComponent<SpecialCargoBayClusterReceptacle>();
                store.Store(obj);
                if(bay!=null){
                    if(bay.Occupant!=null && bay.Occupant!=obj)throw new InvalidDataException("小动物货舱已占用");
                    if(bay.Occupant==null)bay.ForceDeposit(obj);
                }
                if(!store.items.Contains(obj))throw new InvalidDataException("特殊载荷未入仓 "+v.Tag);
            }
            private static void RetirePerson(GameObject obj)
            {
                var box=obj.GetComponent<MinionStorage>();
                if(box!=null)foreach(var item in box.GetStoredMinionInfo().ToArray())RetireStored(box,item);
            }
            private static void RetireStores(GameObject obj)
            {
                RetirePerson(obj);
                foreach(var store in obj.GetComponents<Storage>())DrainCargo(store);
            }
            private static byte[] PackRescue(GameObject obj,RouteIds route,out bool occupied)
            {
                var payload=new Rescue{Hull=BodyOf(obj),Passenger=StoredPerson(obj),Stores=CabinStores(obj)};
                payload.Tag=payload.Hull.Tag;
                occupied=payload.People;
                int cell=Grid.PosToCell(obj);
                if(payload.Tag!=ScoutLanderConfig.ID){
                    var world=ClusterManager.Instance.GetWorld(route.To);
                    cell=Grid.XYToCell(world.WorldOffset.x+world.WorldSize.x/2,world.WorldOffset.y+world.WorldSize.y-4);
                }
                CheckRescue(payload);
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(route.From);w.Write(route.To);w.Write(RescueCode);w.Write(cell);
                    WriteDetail(w,payload);
                    var bytes=s.ToArray();
                    ValidateTransfer(bytes,route.From,route.To);
                    return bytes;
                }
            }
            private static void CheckRescue(Rescue v)
            {
                CheckBody(v.Hull);
                bool scout=v.Tag==ScoutLanderConfig.ID;
                bool escape=v.Tag==EscapePodConfig.ID;
                if((!scout && !escape && v.Tag!=DebrisPayloadConfig.ID) || v.Hull.Tag!=v.Tag ||
                    escape!=(v.Passenger!=null) || v.Stores==null || v.Stores.Length!=(escape?0:1) ||
                    (scout && v.Stores[0].Count(x=>x.Tag==ScoutRoverConfig.ID && x.Unit!=null)!=1))
                    throw new InvalidDataException("救生或侦察载荷结构异常");
            }
            private GameObject RestoreRescue(byte[] frame)
            {
                CheckManifest(frame,true);
                using(var r=new CrewReader(frame)){
                    r.SkipBytes(4);int target=r.ReadInt32();r.SkipBytes(4);int cell=r.ReadInt32();
                    var v=ReadDetail<Rescue>(r);
                    if(!r.IsFinished)throw new InvalidDataException("未知救生载荷");
                    CheckRescue(v);
                    var pod=Util.KInstantiate(Prefab(v.Tag),Grid.CellToPosCBC(cell,Grid.SceneLayer.Building));
                    pendingRescue=v;
                    SetBody(pod,v.Hull);
                    PutPerson(pod,v.Passenger);
                    var stores=pod.GetComponents<Storage>();
                    if(stores.Length!=v.Stores.Length)throw new InvalidDataException("救生仓位不符");
                    for(int i=0;i<stores.Length;i++)FillCabinStore(stores[i],cell,v.Stores[i]);
                    pod.SetActive(true);
                    if(v.Tag==ScoutLanderConfig.ID){
                        var sm=pod.GetSMI<CargoLander.StatesInstance>();
                        sm.StartSM();sm.OnJettisoned();sm.GoTo(sm.sm.landing);
                    }else if(v.Tag==EscapePodConfig.ID){
                        var sm=pod.GetSMI<TravellingCargoLander.StatesInstance>();
                        sm.StartSM();sm.sm.destinationWorld.Set(target,sm);sm.StartLand();sm.GoTo(sm.sm.landing.landing);
                    }else{
                        var sm=pod.GetSMI<RailGunPayload.StatesInstance>();
                        sm.StartSM();sm.sm.onSurface.Set(false,sm);sm.sm.destinationWorld.Set(target,sm);
                        sm.StartLand();sm.GoTo(sm.sm.landing.landing);
                    }
                    Debug.Log("[Galaxy Transit] native descent "+v.Tag+" W"+target+" "+waiting.Id);
                    return pod;
                }
            }
            private void VerifyRescue()
            {
                if(arriving==null || arriving.GetMyWorldId()!=ReadRoute(IncomingCabin.Skip(16).ToArray(),true).To ||
                   (pendingRescue.Passenger!=null && arriving.GetComponent<MinionStorage>().GetStoredMinionInfo().Count!=1))
                    throw new InvalidDataException("救生载荷未就绪");
                var stores=arriving.GetComponents<Storage>();
                for(int i=0;i<stores.Length;i++)
                    if(Math.Abs(stores[i].MassStored()-pendingRescue.Stores[i].Sum(v=>v.Mass))>0.05f)
                        throw new InvalidDataException("救生载荷质量变化");
            }
        }
    }
}
