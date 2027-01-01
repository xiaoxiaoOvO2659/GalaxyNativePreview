using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Klei.AI;
using Storm=Klei.AI.MeteorShowerEvent.StatesInstance;

namespace GalaxyCoop.Native
{
    [KSerialization.SerializationConfig(KSerialization.MemberSerialization.OptIn)]
    public sealed class ShowerIdentity:KMonoBehaviour,ISaveLoadable
    {
        [KSerialization.Serialize] public string Id;
        [KSerialization.Serialize] public int Target=-1;
        [KSerialization.Serialize] public float Due;
        // Unity defers object destruction. A second missile can still refer to
        // the same cloud until the end of this frame.
        internal bool Resolved;
        [KSerialization.Serialize] public bool Pending143;
        internal float Retry143;
        internal bool Checked143;
    }

    public sealed partial class NativeMod
    {
        [HarmonyPatch(typeof(ClusterMapMeteorShowerConfig),"CreatePrefabs")]
        private static class BindStormId
        {
            private static void Postfix(List<GameObject> __result)
            {
                foreach(var prefab in __result)prefab.AddOrGet<ShowerIdentity>();
            }
        }

        private static SubscribedPlanet SkyMarker()
        {
            return SaveGame.Instance==null?null:SaveGame.Instance.GetComponent<SubscribedPlanet>();
        }

        // Native seasons run on the owner. Mirrors are installed on the game thread.
        private static bool importingStorm;
        private static AxialI? mirrorStart;
        [HarmonyPatch(typeof(GameplaySeasonInstance),"ShouldGenerateEvents")]
        private static class StormVisit
        {
            private static bool Prefix(GameplaySeasonInstance __instance)
            {
                var season=__instance.Season as MeteorShowerSeason;
                if(season==null || season.clusterTravelDuration<=0 || !SplitFlight())return true;
                if(PeerPlanet(SkyMarker(),__instance.worldId))return false;
                return !GuestChart() || (PublicRoom!=null && PublicRoom.SkyOnline() && PublicRoom.LocalPlanet(__instance.worldId));
            }
        }
        [HarmonyPatch(typeof(GameplayEventManager),"StartNewEvent")]
        private static class StormAuthority
        {
            private static bool Prefix(GameplayEvent __0,int __1,Action<StateMachine.Instance> __2)
            {
                var e=__0 as MeteorShowerEvent;
                if(e==null || __1<0 || !SplitFlight() || importingStorm)return true;
                if(!e.canStarTravel)return !PeerPlanet(SkyMarker(),__1);
                var season=__2==null?null:__2.Target as MeteorShowerSeason;
                if(!GuestChart())return season==null || !PeerPlanet(SkyMarker(),__1);
                if(season!=null && season.clusterTravelDuration>0 && PublicRoom!=null &&
                   PublicRoom.SkyOnline() && PublicRoom.LocalPlanet(__1))
                    QueueSky(Guid.NewGuid(),__1,SeasonPrefix+season.Id+"/"+e.Id);
                return false;
            }
            private static void Postfix(GameplayEventInstance __result)
            {
                if(__result==null || importingStorm || GuestChart() || !PeerPlanet(SkyMarker(),__result.worldId))return;
                var smi=__result.smi as Storm;
                if(smi!=null && ((MeteorShowerEvent)__result.gameplayEvent).canStarTravel && smi.clusterTravelDuration<=0)
                    QueueSky(Guid.NewGuid(),__result.worldId,__result.gameplayEvent.Id);
            }
        }
        // Vanilla writes world and arrival into the prefab's shared Def. StartSM can
        // run later, after another instance of the same type has replaced both values.
        [HarmonyPatch(typeof(MeteorShowerEvent.States),"CreateClusterMapMeteorShower")]
        private static class PinTrajectory
        {
            private static void Postfix(Storm __0)
            {
                if(!SplitFlight())return;
                var obj=__0.sm.clusterMapMeteorShower.Get(__0);
                if(obj==null)return;
                var stamp=obj.AddOrGet<ShowerIdentity>();
                stamp.Target=__0.eventInstance.worldId;
                stamp.Due=__0.eventInstance.eventStartTime*600f+__0.clusterTravelDuration;
            }
        }
        [HarmonyPatch(typeof(ClusterMapMeteorShower.Instance),"Setup")]
        private static class UsePinnedDestination
        {
            private static bool Prefix(ClusterMapMeteorShower.Instance __instance,ref int __0,ref float __1)
            {
                var stamp=__instance.GetComponent<ShowerIdentity>();
                if(!SplitFlight())return true;
                if(stamp!=null && stamp.Target>=0){__0=stamp.Target;__1=stamp.Due;}
                return Prepare143(__instance.gameObject,__0,ref __1);
            }
        }
        [HarmonyPatch(typeof(ClusterMapMeteorShowerVisualizer),"SetInitialLocation")]
        private static class MirrorLocation
        {
            private static void Prefix(ref AxialI __0){if(mirrorStart.HasValue)__0=mirrorStart.Value;}
        }
        [HarmonyPatch(typeof(ClusterTraveler),"Sim200ms")]
        private static class FreezeMeteorMirror
        {
            private static bool Prefix(ClusterTraveler __instance)
            {
                var mark=__instance.GetComponent<ShowerIdentity>();
                if(mark!=null && !mark.Checked143)EnsureFlight143(__instance,mark);
                if(mark!=null && mark.Pending143){RetryFlight143(__instance,mark);return false;}
                if(drivingSky)return true;
                if(mark!=null){
                    if(__instance.GetComponent<LargeImpactorCrashStamp>()!=null)
                        return LocalImpactClock393(mark.Target);
                    return !GuestChart() && !PeerPlanet(SkyMarker(),mark.Target);
                }
                if(__instance.GetComponent<ClusterMapLongRangeMissileGridEntity>()==null)return true;
                return !PeerInterceptor(__instance.GetSMI<ClusterMapLongRangeMissile.StatesInstance>());
            }
        }
        [HarmonyPatch(typeof(Storm),"TimeUntilNextShower")]
        private static class MirrorCountdown
        {
            private static bool Prefix(Storm __instance,ref float __result)
            {
                if(!__instance.IsInsideState(__instance.sm.starMap) ||
                   (!GuestChart() && !PeerPlanet(SkyMarker(),__instance.eventInstance.worldId)))return true;
                var obj=__instance.sm.clusterMapMeteorShower.Get(__instance);
                if(obj==null)return true;
                __result=Math.Max(0f,obj.GetComponent<ClusterTraveler>().TravelETA());
                return false;
            }
        }
        [HarmonyPatch]
        private static class OwnerBombardment
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Storm),"Bombarding");
                yield return AccessTools.Method(typeof(Storm),"StartBackgroundEffects");
            }
            private static bool Prefix(Storm __instance,ref WorldContainer ___world)
            {
                int id=__instance.eventInstance.worldId;
                if(!SplitFlight() || id<0)return true;
                if(PeerPlanet(SkyMarker(),id))return false;
                // ONI 766861 caches GetWorld(m_worldId) before assigning m_worldId.
                // The comet uses the right id but the backdrop and interval use that cache.
                if(___world!=null && ___world.id==id)return true;
                var target=ClusterManager.Instance.GetWorld(id);
                if(target==null)return false;
                ___world=target;
                Debug.Log("[Galaxy Events] bound meteor background and interval to W"+id+" width="+target.Width);
                return true;
            }
        }
        [HarmonyPatch(typeof(MeteorShowerEvent.States),"TriggerMeteorGlobalEvent")]
        private static class OwnerWarnings
        {
            private static bool Prefix(Storm __0){return !PeerPlanet(SkyMarker(),__0.eventInstance.worldId);}
        }
        [HarmonyPatch(typeof(ClusterMapMeteorShower),"DestinationReached")]
        private static class HandOffShower
        {
            private static bool Prefix(ClusterMapMeteorShower.Instance __0)
            {
                if(!SplitFlight())return true;
                if(GuestChart())return false;
                var stamp=__0.GetComponent<ShowerIdentity>();
                if(stamp!=null){
                    if(stamp.Resolved)return false;
                    stamp.Resolved=true;
                }
                int world=stamp!=null && stamp.Target>=0?stamp.Target:__0.DestinationWorldID;
                if(PeerPlanet(SkyMarker(),world))QueueSky(StormId(__0.gameObject),world,__0.def.eventID);
                return true;
            }
        }
        [HarmonyPatch(typeof(ClusterMapMeteorShower),"HandleDestruction")]
        private static class ExactInterception
        {
            private static bool Prefix(ClusterMapMeteorShower.Instance __0)
            {
                if(!SplitFlight())return true;
                if(GuestChart())return false;
                var stamp=__0.GetComponent<ShowerIdentity>();
                if(stamp!=null && stamp.Resolved)return false;
                // Vanilla looks up the first event by type/world. Several identical showers
                // can overlap, so select by the actual object targeted by the projectile.
                foreach(var e in ActiveStorms()){
                    var smi=(Storm)e.smi;
                    if(smi.sm.clusterMapMeteorShower.Get(smi)!=__0.gameObject)continue;
                    if(stamp!=null)stamp.Resolved=true;
                    Debug.Log("[Galaxy Sky] intercepted "+StormId(__0.gameObject)+" W"+e.worldId);
                    smi.StopSM("ShotDown");
                    return false;
                }
                // Never fall back to a type lookup for a stale tracked target.
                return stamp==null;
            }
        }
        private static List<GameplayEventInstance> ActiveStorms()
        {
            var events=new List<GameplayEventInstance>();
            GameplayEventManager.Instance.GetActiveEventsOfType<MeteorShowerEvent>(ref events);
            return events.Where(e=>e.smi is Storm && ((Storm)e.smi).IsInsideState(((Storm)e.smi).sm.starMap)).ToList();
        }
        private static Guid StormId(GameObject obj)
        {
            var stamp=obj.AddOrGet<ShowerIdentity>();
            if(string.IsNullOrEmpty(stamp.Id) && !GuestChart())stamp.Id=Guid.NewGuid().ToString();
            Guid id;
            if(!Guid.TryParse(stamp.Id,out id) || id==Guid.Empty)throw new InvalidDataException("陨石事件缺少房主编号");
            return id;
        }

        // The owner's building controls ammo selection, cooldown, launch animation and ascent.
        // Hand off at the exact boundary at which vanilla would create a map missile.
        private static bool LocalDefense112(){
            var mark=SkyMarker();
            return mark!=null && mark.ImpactResult==0 && OwnerFlight112(mark,mark.ImpactWorld) &&
                (PublicRoom==null || !PublicRoom.SkyOnline());
        }
        [HarmonyPatch(typeof(MissileLauncher.Instance),"FindLongRangeTarget")]
        private static class AimSky
        {
            private static bool Prefix(MissileLauncher.Instance __instance)
            {
                if(!SplitFlight())return true;
                return !PeerPlanet(SkyMarker(),__instance.GetMyWorldId()) &&
                    (!GuestChart() || (PublicRoom!=null && PublicRoom.SkyOnline()) || LocalDefense112());
            }
        }
        [HarmonyPatch(typeof(MissileLauncher.Instance),"LaunchLongRangeMissile")]
        private static class FireSky
        {
            private static bool Prefix(MissileLauncher.Instance __instance)
            {
                if(!SplitFlight())return true;
                var target=__instance.sm.longRangeTarget.Get(__instance);
                if(target==null || PeerPlanet(SkyMarker(),__instance.GetMyWorldId()))return false;
                if(!GuestChart())return true;
                if(LocalDefense112() && target.gameObject==ImpactObject())return true;
                if(PublicRoom!=null && PublicRoom.SkyOnline() && target.GetComponent<ShowerIdentity>()!=null)return true;
                __instance.sm.longRangeTarget.Set(null,__instance);
                Show("远程导弹等待有效的房主陨石目标");
                return false;
            }
        }
        [HarmonyPatch(typeof(MissileLongRangeProjectile.StatesInstance),"ExitWorldEnterStarmap")]
        private static class SendInterceptor
        {
            private static bool Prefix(MissileLongRangeProjectile.StatesInstance __instance,int ___myWorldId)
            {
                if(!GuestChart())return true;
                var target=__instance.sm.asteroidTarget.Get(__instance);
                if(target!=null && LocalDefense112() && target.gameObject==ImpactObject())return true;
                if(target!=null)QueueSky(StormId(target),___myWorldId,__instance.GetComponent<KPrefabID>().PrefabTag.Name);
                Util.KDestroyGameObject(__instance.gameObject);
                return false;
            }
        }
        private static void QueueSky(Guid id,int world,string resource)
        {
            if(four!=null){four.Orders(id,world,resource);return;}
            var marker=SkyMarker();
            using(var s=new MemoryStream())
            using(var w=new BinaryWriter(s)){
                if(marker.SkyPending!=null)w.Write(marker.SkyPending);
                w.Write(id.ToByteArray());w.Write(world);w.Write(resource);
                marker.SkyPending=s.ToArray();
            }
            Debug.Log("[Galaxy Sky] queue "+id+" W"+world+" "+resource);
        }

        private sealed partial class PairRoom
        {
            private static readonly System.Reflection.MethodInfo refreshSkyPath=AccessTools.Method(typeof(ClusterTraveler),"MarkPathDirty");
            private static readonly System.Reflection.FieldInfo moveEnergy=AccessTools.Field(typeof(ClusterTraveler),"m_movePotential");
            private static readonly System.Reflection.FieldInfo showerSpeed=AccessTools.Field(typeof(ClusterMapMeteorShower.Instance),"Speed");
            internal bool SkyOnline()
            {
                return freightReady && skyReady && fault==null && Time.realtimeSinceStartup-lastContact<15;
            }
            private static GameObject Cloud(GameplayEventInstance e)
            {
                var smi=(Storm)e.smi;
                return smi.sm.clusterMapMeteorShower.Get(smi);
            }
            private static MeteorShowerEvent StormType(string id,int world)
            {
                var e=Db.Get().GameplayEvents.TryGet(id) as MeteorShowerEvent;
                var destination=ClusterManager.Instance.GetWorld(world);
                if(e==null || !e.canStarTravel || e.Id!=id || destination==null || destination.IsModuleInterior ||
                    Assets.TryGetPrefab(e.GetClusterMapMeteorShowerID())==null)
                    throw new InvalidDataException("未知陨石事件或目标星球");
                return e;
            }
            private static GameplayEventInstance InstallStorm(MeteorShowerEvent kind,int world,AxialI? location,float eta)
            {
                importingStorm=true;
                mirrorStart=location;
                try{
                    var e=GameplayEventManager.Instance.StartNewEvent(kind,world,
                        obj=>((Storm)obj).clusterTravelDuration=location.HasValue?Math.Max(eta,1f):-1f);
                    if(!location.HasValue){
                        var smi=(Storm)e.smi;
                        if(!smi.IsBombarding)smi.GoTo(smi.sm.running.bombarding);
                    }
                    return e;
                }finally{mirrorStart=null;importingStorm=false;}
            }

            // Keep the protocol 74 row layout. A zero-speed row retains just that ID
            // on receivers. Older clients already skip invalid motion per record.
            private void WriteStorms(BinaryWriter w)
            {
                var active=ActiveStorms().Where(e=>Cloud(e)!=null).ToList();
                w.Write(active.Count);
                foreach(var e in active){
                    var obj=Cloud(e);
                    Guid id=Guid.Empty;
                    AxialI hex=default(AxialI);
                    float speed=0,energy=0,eta=0;
                    try{
                        id=StormId(obj);
                        var stamp=obj.GetComponent<ShowerIdentity>();
                        var state=obj.GetSMI<ClusterMapMeteorShower.Instance>();
                        var t=obj.GetComponent<ClusterTraveler>();
                        var grid=obj.GetComponent<ClusterGridEntity>();
                        if(t!=null && !stamp.Checked143)EnsureFlight143(t,stamp);
                        if(!stamp.Pending143 && state!=null && t!=null && grid!=null && t.CurrentPath!=null){
                            float v=state.GetSpeed(),remaining=t.TravelETA(),progress=(float)moveEnergy.GetValue(t);
                            if(v>0 && !float.IsInfinity(v) && !float.IsInfinity(remaining) && !float.IsNaN(remaining) && progress>=0 && progress<=600){
                                hex=grid.Location;energy=progress;eta=Math.Max(0f,remaining);speed=v;
                            }
                        }
                    }catch(Exception ex){
                        if(!ViewFault(ex))throw;
                        WarnFlight392("storm publish W"+e.worldId,ex);
                    }
                    w.Write(id.ToByteArray());w.Write(e.worldId);w.Write(e.gameplayEvent.Id);
                    w.Write(hex.r);w.Write(hex.q);w.Write(speed);w.Write(energy);w.Write(eta);
                }
            }
            private void ReadStorms(BinaryReader r)
            {
                int n=r.ReadInt32();
                if(n==-1)return;
                if(n<0 || n>128)throw new InvalidDataException("陨石事件过多");
                var old=ActiveStorms().Where(e=>Cloud(e)!=null).ToList();
                var seen=new HashSet<Guid>();
                bool incomplete=false;
                for(int i=0;i<n;i++){
                    var id=new Guid(r.ReadBytes(16));
                    int world=r.ReadInt32();
                    // Consume the full record before looking up local DLC assets. A
                    // missing shower must not hide the following Demolior frame.
                    string name=r.ReadString();
                    var hex=new AxialI(r.ReadInt32(),r.ReadInt32());
                    float speed=r.ReadSingle(),energy=r.ReadSingle(),eta=r.ReadSingle();
                    try{
                        if(speed==0 && energy==0 && eta==0 && id!=Guid.Empty && seen.Add(id)){
                            old.RemoveAll(ev=>ev.worldId==world && ev.gameplayEvent.Id==name &&
                                Cloud(ev).GetComponent<ShowerIdentity>()!=null && Cloud(ev).GetComponent<ShowerIdentity>().Id==id.ToString());
                            continue;
                        }
                        ApplyStorm112(old,seen,id,world,name,hex,speed,energy,eta);
                    }catch(Exception ex){
                        if(!fourLane || !ViewFault(ex))throw;
                        incomplete=true;
                        WarnFlight392("storm apply W"+world,ex);
                    }
                }
                if(!incomplete)
                    foreach(var stale in old)GameplayEventManager.Instance.RemoveActiveEvent(stale,"Host resolved shower");
            }
            private static float nextStorm127;
            private static void ApplyStorm112(List<GameplayEventInstance> old,HashSet<Guid> seen,Guid id,
                int world,string name,AxialI hex,float speed,float energy,float eta){
                    var kind=StormType(name,world);
                    if(id==Guid.Empty || !seen.Add(id) || !ClusterGrid.Instance.IsValidCell(hex) || !(speed>0 && speed<float.PositiveInfinity &&
                        energy>=0 && energy<=600 && eta>=0 && eta<float.PositiveInfinity))
                        throw new InvalidDataException("陨石航迹无效 W"+world+" "+id+" v="+speed+" eta="+eta+" progress="+energy);
                    var e=old.SingleOrDefault(x=>Cloud(x).GetComponent<ShowerIdentity>()!=null && Cloud(x).GetComponent<ShowerIdentity>().Id==id.ToString());
                    if(e==null){
                        // A valid hex on the sender may have no route on this client's chart.
                        // Setup dereferences CurrentPath.Count in a later Unity spawn callback.
                        var target=Target143(world);
                        var source=Assets.TryGetPrefab(kind.GetClusterMapMeteorShowerID());
                        var selector=source==null?null:source.GetComponent<ClusterDestinationSelector>();
                        string reason="missing local target or traveler";
                        if(target==null || selector==null || source.GetComponent<ClusterTraveler>()==null ||
                           !ClusterGrid.Instance.IsValidCell(target.Location) ||
                           (!selector.canNavigateFogOfWar && ClusterGrid.Instance.GetPath(hex,target.Location,selector,out reason,selector.dodgesHiddenAsteroids)==null)){
                            if(Time.realtimeSinceStartup>=nextStorm127){
                                nextStorm127=Time.realtimeSinceStartup+30;
                                Debug.LogWarning("[Galaxy Sky] deferred mirror W"+world+" "+name+" no local route: "+reason);
                            }
                            return;
                        }
                        if(hex==target.Location || eta<=0)return;
                        e=InstallStorm(kind,world,hex,eta);
                    }
                    else old.Remove(e);
                    if(e.worldId!=world || e.gameplayEvent!=kind)throw new InvalidDataException("陨石事件分叉");
                    var obj=Cloud(e);
                    obj.GetComponent<ShowerIdentity>().Id=id.ToString();
                    var grid=obj.GetComponent<ClusterGridEntity>();
                    var traveler=obj.GetComponent<ClusterTraveler>();
                    if(grid.Location!=hex){
                        grid.Location=hex;
                        refreshSkyPath.Invoke(traveler,null);
                        traveler.RevalidatePath(false);
                        if(traveler.onTravelCB!=null)traveler.onTravelCB();
                    }
                    var smi=obj.GetSMI<ClusterMapMeteorShower.Instance>();
                    smi.ArrivalTime=GameUtil.GetCurrentTimeInCycles()*600f+eta;
                    showerSpeed.SetValue(smi,speed);
                    moveEnergy.SetValue(traveler,energy);
            }

            private void ExecuteSky(Guid id,int world,string item)
            {
                if(binding.Host){
                    if(!PeerPlanet(replica,world) || !PeerDestination(world))
                        throw new InvalidDataException("导弹发射星球归属无效");
                    if(item.StartsWith(SeasonPrefix,StringComparison.Ordinal)){
                        RegisterSeason(id,world,item);
                        return;
                    }
                    var ammo=Assets.TryGetPrefab(item);
                    if(ammo==null || !MissileLauncherConfig.CosmicBlastShotTypes.Contains(new Tag(item)) ||
                       ammo.GetDef<MissileLongRangeProjectile.Def>()==null || !Game.IsCorrectDlcActiveForCurrentSave(ammo.GetComponent<KPrefabID>()))
                        throw new InvalidDataException("未知远程导弹");
                    var target=ActiveStorms().Select(Cloud).SingleOrDefault(x=>x!=null && StormId(x)==id);
                    if(target==null && replica.ImpactId==id.ToString() && replica.ImpactResult==0)
                        target=ImpactObject();
                    if(target==null){
                        Debug.Log("[Galaxy Sky] target gone "+id);
                        return;
                    }
                    var source=ClusterManager.Instance.GetWorld(world).GetComponent<ClusterGridEntity>().Location;
                    var missile=GameUtil.KInstantiate(Assets.GetPrefab(ClusterMapLongRangeMissileConfig.ID),Grid.SceneLayer.NoLayer);
                    // The host may not have explored the launching player's sky.
                    missile.GetComponent<ClusterDestinationSelector>().canNavigateFogOfWar=true;
                    missile.GetComponent<ClusterTraveler>().revealsFogOfWarAsItTravels=false;
                    missile.SetActive(true);
                    missile.GetSMI<ClusterMapLongRangeMissile.StatesInstance>().Setup(source,
                        target.GetComponent<ClusterGridEntity>(),ammo.GetDef<MissileLongRangeProjectile.Def>());
                    Debug.Log("[Galaxy Sky] launched W"+world+" against "+id);
                }else{
                    if(!LocalPlanet(world))throw new InvalidDataException("陨石落点归属无效");
                    InstallStorm(StormType(item,world),world,null,0);
                    Debug.Log("[Galaxy Sky] surface W"+world+" "+item+" "+id);
                }
            }
        }
    }
}
