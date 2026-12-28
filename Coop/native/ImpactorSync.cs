using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using UnityEngine;
using Impact=LargeImpactorEvent.StatesInstance;
using RouteSM=ClusterMapLargeImpactor.Instance;
using Rock=LargeImpactorStatus.Instance;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Vanilla has one Demolior objective and looks it up by event type.
        // Use the same singleton across both saves, including the initial checkpoint.
        private const int ImpactDestroyed=1,ImpactLanded=2;
        private const string DebrisPrefix="HarvestableSpacePOI_DLC4ImpactorDebrisField";
        private static bool installingImpact,applyingImpact;
        private static Impact CurrentImpact()
        {
            var manager=GameplayEventManager.Instance;
            var e=manager==null?null:manager.GetGameplayEventInstance(Db.Get().GameplayEvents.LargeImpactor.Id);
            return e==null?null:e.smi as Impact;
        }
        private static GameObject ImpactObject()
        {
            var smi=CurrentImpact();
            return smi==null?null:smi.impactorInstance;
        }
        private static void IdentifyImpact(SubscribedPlanet mark,Guid id,int world)
        {
            if(id==Guid.Empty || (!string.IsNullOrEmpty(mark.ImpactId) &&
                (mark.ImpactId!=id.ToString() || mark.ImpactWorld!=world)))
                throw new InvalidDataException("大型撞击体编号或目标星球分叉");
            mark.ImpactId=id.ToString();mark.ImpactWorld=world;
        }

        [HarmonyPatch(typeof(GameplaySeasonInstance),"ShouldGenerateEvents")]
        private static class ImpactSeason
        {
            private static bool Prefix(GameplaySeasonInstance __instance)
            {
                if(!SplitFlight() || __instance.Season!=Db.Get().GameplaySeasons.LargeImpactor)return true;
                return string.IsNullOrEmpty(SkyMarker().ImpactId) && LocalScene(__instance.worldId) &&
                    (!GuestChart() || (PublicRoom!=null && PublicRoom.SkyOnline()));
            }
        }

        [HarmonyPatch(typeof(GameplayEventManager),"StartNewEvent")]
        private static class ImpactAuthority
        {
            private static bool Prefix(GameplayEvent __0,int __1)
            {
                if(!(__0 is LargeImpactorEvent) || !SplitFlight() || installingImpact)return true;
                var mark=SkyMarker();
                if(!LocalScene(__1) || !string.IsNullOrEmpty(mark.ImpactId) || CurrentImpact()!=null)return false;
                if(!GuestChart()){
                    IdentifyImpact(mark,Guid.NewGuid(),__1);
                    return true;
                }
                QueueSky(Guid.NewGuid(),__1,"@impact/start");
                return false;
            }
        }

        // 766861 assigns W0 in the shared prefab definition, even for a season on W9.
        // Set it before OnSpawn computes the crash stamp. Restore it also on reload.
        [HarmonyPatch(typeof(LargeImpactorEvent),"CreateSpacedOutImpactorInstance")]
        private static class ImpactDestination
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Impact __0,GameObject __result)
            {
                if(__result==null)return;
                int world=__0.eventInstance.worldId;
                // A prehistoric starter can spawn Demolior during the welcome
                // sequence, before the two seat saves even have their markers.
                if(!SplitFlight() && !(FourHost && Opening!=null && !fourPlaying && Opening.Common!=0))return;
                Debug.Log("[Galaxy Seats] initial impact event W"+world+" before split="+!SplitFlight());
                __result.GetDef<ClusterMapLargeImpactor.Def>().destinationWorldID=world;
                __result.GetComponent<ClusterDestinationSelector>().SetDestination(
                    ClusterManager.Instance.GetWorld(world).GetComponent<ClusterGridEntity>().Location);
                __result.AddOrGet<ShowerIdentity>().Target=world;
            }
        }
        // A pre-0.3.22 initial save may already contain the original W0
        // placeholder in BOTH the serialized flight and the crash stamp.
        // Repair only that known state. Never replace a committed event.
        private static void BindStarterImpact(SubscribedPlanet mark){
            if(!Game.IsDlcActiveForCurrentSave("DLC4_ID") || mark.ImpactResult!=0)return;
            var smi=CurrentImpact();
            if(smi==null || smi.impactorInstance==null)return;
            var obj=smi.impactorInstance;
            var route=obj.GetSMI<RouteSM>();
            var stamp=obj.GetComponent<LargeImpactorCrashStamp>();
            int target=smi.eventInstance.worldId;
            if(route==null || stamp==null || route.DestinationWorldID<0)return;
            var landing=stamp.stampLocation;
            int cell=Grid.XYToCell(landing.x,landing.y);
            int site=Grid.IsValidCell(cell)?Grid.WorldIdx[cell]:-1;
            Debug.Log("[Galaxy Seats] impact event W"+target+" route W"+route.DestinationWorldID+" site W"+site);
            if(target<=0 || !mark.FourHomes.Contains(target) || !string.IsNullOrEmpty(mark.ImpactId) ||
                route.DestinationWorldID!=0 || site!=0 || route.ArrivalTime<=GameUtil.GetCurrentTimeInCycles()*600f)return;
            var world=ClusterManager.Instance.GetWorld(target);
            if(world==null || !world.GetSeasonIds().Contains(Db.Get().GameplaySeasons.LargeImpactor.Id))return;
            var selector=obj.GetComponent<ClusterDestinationSelector>();
            if(selector==null || selector.GetDestinationWorld()!=0)return;
            obj.GetDef<ClusterMapLargeImpactor.Def>().destinationWorldID=target;
            route.Setup(target,route.ArrivalTime);
            AccessTools.Field(typeof(LargeImpactorCrashStamp),"targetWorldId").SetValue(stamp,target);
            stamp.stampLocation=Vector2I.zero;
            stamp.TemplateBottomCellsOffsets.Clear();
            AccessTools.Method(typeof(LargeImpactorCrashStamp),"InitializeData").Invoke(stamp,null);
            var pos=stamp.stampLocation;
            int fixedCell=Grid.XYToCell(pos.x,pos.y);
            if(selector.GetDestinationWorld()!=target || !Grid.IsValidCell(fixedCell) || Grid.WorldIdx[fixedCell]!=target)
                throw new InvalidDataException("灾星航线或落点与事件星球不符，请核对初始档");
            Debug.Log("[Galaxy Seats] restored starter impact W"+target);
        }
        [HarmonyPatch(typeof(LargeImpactorCrashStamp),"OnSpawn")]
        private static class ImpactStamp
        {
            private static void Prefix(LargeImpactorCrashStamp __instance)
            {
                if(!SplitFlight())return;
                var smi=CurrentImpact();
                if(smi==null)return;
                var obj=__instance.gameObject;
                int target=smi.eventInstance.worldId;
                obj.GetDef<ClusterMapLargeImpactor.Def>().destinationWorldID=target;
                var tag=obj.AddOrGet<ShowerIdentity>();
                tag.Target=target;tag.Id=SkyMarker().ImpactId;
            }
        }
        [HarmonyPatch(typeof(LargeImpactorEvent),"CreateLargeImpactorInWorldFallingAsteroid")]
        private static class ImpactAltitude
        {
            private static void Postfix(WorldContainer __2,LargeComet __result)
            {
                if(!SplitFlight() || __2.WorldOffset.y==0)return;
                var p=__result.transform.position;
                p.y+=__2.WorldOffset.y;
                __result.transform.SetPosition(p);
            }
        }
        // If an owner is missing during reassignment, do not silently turn
        // the host into the clock source. Mirrors only advance from owner samples.
        private static bool LocalImpactClock393(int world){
            var mark=SkyMarker();
            if(mark==null || !mark.Crewless)return true;
            if(GuestChart() || world<0)return false;
            return mark.FourHomes==null?!PeerPlanet(mark,world):SeatOf(mark,world)==mark.FourSeat;
        }
        [HarmonyPatch(typeof(LargeImpactorStatus),"CheckArrivalUpdate")]
        private static class ImpactArrival
        {
            private static bool Prefix(Rock __0)
            {
                if(!SplitFlight())return true;
                var sm=__0.GetSMI<RouteSM>();
                return sm!=null && LocalImpactClock393(sm.DestinationWorldID);
            }
        }
        [HarmonyPatch(typeof(Rock),"DealDamage")]
        private static class ImpactDamage
        {
            private static bool Prefix(){return !GuestChart() || applyingImpact;}
        }

        // Both native terminal states first ask this question, before touching
        // terrain, achievements, cameras or rewards. Only the owner continues.
        [HarmonyPatch(typeof(LargeImpactorEvent),"WasWinAchievementAlreadyGranted")]
        private static class FinishImpact
        {
            private static bool Prefix(Impact __0,ref bool __result)
            {
                if(!SplitFlight())return true;
                var mark=SkyMarker();
                int world=__0.eventInstance.worldId;
                var obj=__0.impactorInstance;
                int outcome=obj.GetSMI<Rock>().Health<=0?ImpactDestroyed:ImpactLanded;
                var hex=obj.GetComponent<ClusterGridEntity>().Location;
                if(!GuestChart() && mark.ImpactResult==0){
                    if(string.IsNullOrEmpty(mark.ImpactId))IdentifyImpact(mark,Guid.NewGuid(),world);
                    mark.ImpactResult=outcome;mark.ImpactR=hex.r;mark.ImpactQ=hex.q;
                    QueueSky(new Guid(mark.ImpactId),world,"@impact/"+outcome+"/"+hex.r+"/"+hex.q);
                }
                if(mark.ImpactWorld!=world || mark.ImpactResult!=outcome)
                    throw new InvalidDataException("大型撞击体结局与房主不一致");
                if(LocalScene(world)){
                    mark.ImpactPlaying=true;
                    return true;
                }
                __result=true;
                return false;
            }
        }

        // The vanilla killedByPlayer exit action also fires when the peer skips
        // the sequence via an immediate transition. Do not start a second season.
        [HarmonyPatch(typeof(LargeImpactorEvent),"SpawnIridiumShowers")]
        private static class ImpactRain
        {
            private static bool Prefix(Impact __0){return !SplitFlight() || LocalScene(__0.eventInstance.worldId);}
        }
        [HarmonyPatch(typeof(LargeImpactorEvent),"DestroyEventInstance")]
        private static class ImpactFinished
        {
            private static void Prefix(Impact __0)
            {
                if(!SplitFlight() || !LocalScene(__0.eventInstance.worldId))return;
                var mark=SkyMarker();
                if(mark.ImpactResult==0 || mark.ImpactComplete)return;
                mark.ImpactPlaying=false;
                mark.ImpactComplete=true;
                if(GuestChart())QueueSky(new Guid(mark.ImpactId),mark.ImpactWorld,"@impact/done");
                Debug.Log("[Galaxy Impact] owner finished W"+mark.ImpactWorld+" outcome="+mark.ImpactResult);
            }
        }
        // A guest's original sequence still produces the local IridiumShower.
        // Its public debris is instead created by the host at the confirmed hex.
        [HarmonyPatch(typeof(LargeImpactorEvent),"SpawnPOI")]
        private static class PublicDebris
        {
            private static bool Prefix(){return !GuestChart();}
        }

        private sealed partial class PairRoom
        {
            private static readonly System.Reflection.FieldInfo impactSpeed=AccessTools.Field(typeof(RouteSM),"Speed");
            private static void SpawnDebris(int index,AxialI hex)
            {
                AccessTools.Method(typeof(LargeImpactorEvent),"SpawnPOI").Invoke(null,new object[]{DebrisPrefix+index,hex});
            }

            private GameObject EnsureImpact()
            {
                int world=replica.ImpactWorld;
                var smi=CurrentImpact();
                if(smi==null){
                    installingImpact=true;
                    try{
                        smi=(Impact)GameplayEventManager.Instance.StartNewEvent(Db.Get().GameplayEvents.LargeImpactor,world).smi;
                    }finally{installingImpact=false;}
                }
                if(smi.eventInstance.worldId!=world || smi.impactorInstance==null)
                    throw new InvalidDataException("撞击体目标与本地事件不一致");
                var obj=smi.impactorInstance;
                var tag=obj.AddOrGet<ShowerIdentity>();tag.Id=replica.ImpactId;tag.Target=world;
                return obj;
            }

            private void WriteImpact(BinaryWriter w)
            {
                var obj=ImpactObject();
                var route=obj==null?null:obj.GetSMI<RouteSM>();
                var rock=obj==null?null:obj.GetSMI<Rock>();
                if(replica.ImpactResult!=0 || rock==null || rock.Health<=0 || route==null ||
                    route.DestinationWorldID<0 || !(route.GetSpeed()>0)){w.Write(false);return;}
                int world=CurrentImpact().eventInstance.worldId;
                if(string.IsNullOrEmpty(replica.ImpactId))IdentifyImpact(replica,Guid.NewGuid(),world);
                if(world!=route.DestinationWorldID || world!=replica.ImpactWorld)
                    throw new InvalidDataException("大型撞击体目标不符，事件 W"+world+"，航线 W"+route.DestinationWorldID+"，记录 W"+replica.ImpactWorld);
                EnsureImpact();
                var hex=route.ClusterGridPosition();
                w.Write(true);w.Write(new Guid(replica.ImpactId).ToByteArray());w.Write(world);
                w.Write(hex.r);w.Write(hex.q);w.Write(route.GetSpeed());
                w.Write((float)moveEnergy.GetValue(obj.GetComponent<ClusterTraveler>()));
                w.Write(rock.Health);w.Write(rock.TimeRemainingBeforeCollision);
            }
            private void ReadImpact(BinaryReader r)
            {
                if(!r.ReadBoolean())return;
                var id=new Guid(r.ReadBytes(16));
                int world=r.ReadInt32();var hex=ReadHex(r);
                float speed=r.ReadSingle(),energy=r.ReadSingle();
                int hp=r.ReadInt32();float eta=r.ReadSingle();
                // Terminal outcomes live in the durable event stream. A delayed flight
                // for that exact rock cannot restart it or invalidate public stock.
                if(replica.ImpactResult!=0 && id!=Guid.Empty && replica.ImpactId==id.ToString() &&
                   replica.ImpactWorld==world)return;
                if(!Game.IsDlcActiveForCurrentSave("DLC4_ID") || (!PeerDestination(world) && !LocalPlanet(world) && !(fourLane && !binding.Host && PeerPlanet(replica,world))) ||
                    !(speed>0 && speed<float.PositiveInfinity && energy>=0 && energy<=600 && hp>0 &&
                      hp<=LargeImpactorConfig.HEALTH && eta>=0 && eta<float.PositiveInfinity) || replica.ImpactResult!=0)
                    throw new InvalidDataException("房主大型撞击体数据无效");
                IdentifyImpact(replica,id,world);
                var obj=EnsureImpact();
                var route=obj.GetSMI<RouteSM>();var rock=obj.GetSMI<Rock>();
                if(route==null || route.DestinationWorldID<0 || rock==null)return;
                if(route.DestinationWorldID!=world)throw new InvalidDataException("大型撞击体飞向错误的星球");
                var t=obj.GetComponent<ClusterTraveler>();
                var grid=obj.GetComponent<ClusterGridEntity>();
                if(grid.Location!=hex){
                    grid.Location=hex;refreshSkyPath.Invoke(t,null);t.RevalidatePath(false);
                    if(t.onTravelCB!=null)t.onTravelCB();
                }
                impactSpeed.SetValue(route,speed);moveEnergy.SetValue(t,energy);
                route.ArrivalTime=GameUtil.GetCurrentTimeInCycles()*600f+eta;
                if(hp!=rock.Health){
                    rock.sm.Health.Set(hp,rock);
                    if(rock.OnDamaged!=null)rock.OnDamaged(hp);
                }
            }

            private void ReceiveImpact(Guid id,int world,string item)
            {
                if(!Game.IsDlcActiveForCurrentSave("DLC4_ID") || (!LocalPlanet(world) && !PeerDestination(world) && !(fourLane && !binding.Host && PeerPlanet(replica,world))))
                    throw new InvalidDataException("大型撞击体目标或 DLC 错误");
                if(binding.Host){
                    if(!PeerDestination(world))throw new InvalidDataException("撞击体事件来源错误");
                    if(item=="@impact/start"){
                        if(!ClusterManager.Instance.GetWorld(world).GetSeasonIds().Contains(Db.Get().GameplaySeasons.LargeImpactor.Id))
                            throw new InvalidDataException("目标星球没有有效的大型撞击体季节");
                        // Two prehistoric starters can fire in the same season tick.
                        // The vanilla singleton makes IsAllowed() false once the first
                        // one starts. Acknowledge the other valid request through the
                        // normal durable sky receipt, without moving the live target.
                        if(!string.IsNullOrEmpty(replica.ImpactId) || CurrentImpact()!=null){
                            Debug.Log("[Galaxy Impact] concurrent start W"+world+" joined existing event");
                            return;
                        }
                        if(!Db.Get().GameplayEvents.LargeImpactor.IsAllowed())
                            throw new InvalidDataException("目标星球没有有效的大型撞击体季节");
                        IdentifyImpact(replica,id,world);EnsureImpact();return;
                    }
                    if(item!="@impact/done" || replica.ImpactId!=id.ToString() || replica.ImpactWorld!=world ||
                       replica.ImpactResult==0 || replica.ImpactComplete)
                        throw new InvalidDataException("未知撞击体完成回执");
                    if(replica.ImpactResult==ImpactDestroyed){
                        var hex=new AxialI(replica.ImpactR,replica.ImpactQ);
                        var free=(List<AxialI>)AccessTools.Method(typeof(LargeImpactorEvent),"FindAvailablePOISpawnLocations")
                            .Invoke(null,new object[]{hex});
                        for(int i=0;i<Math.Min(3,free.Count);i++)SpawnDebris(i+1,free[i]);
                    }
                    replica.ImpactComplete=true;
                }else{
                    var fields=item.Split('/');
                    int outcome,a,b;
                    if(fields.Length!=4 || !int.TryParse(fields[1],out outcome) ||
                       (outcome!=ImpactDestroyed && outcome!=ImpactLanded) || !int.TryParse(fields[2],out a) ||
                       !int.TryParse(fields[3],out b) || !ClusterGrid.Instance.IsValidCell(new AxialI(a,b)) ||
                       replica.ImpactResult!=0)throw new InvalidDataException("撞击体结局无效");
                    IdentifyImpact(replica,id,world);
                    replica.ImpactR=a;replica.ImpactQ=b;replica.ImpactResult=outcome;
                    if(!LocalPlanet(world)){
                        var smi=CurrentImpact();
                        if(smi!=null)smi.GoTo(smi.sm.finished);
                        replica.ImpactComplete=true;
                    }
                }
                Show("W"+world+" 大型撞击体"+(replica.ImpactResult==ImpactDestroyed?"已被摧毁":"已撞击地表"));
            }

            private void TickImpact()
            {
                if(binding.Host || replica==null || replica.ImpactResult==0 || replica.ImpactComplete ||
                   !LocalPlanet(replica.ImpactWorld) || skyWrite!=null || committing!=null ||
                   writing!=null || staged!=null || broken || fault!=null || SpeedControlScreen.Instance.IsPaused)return;
                // The terminal order is already in the owner's durable save. Do not
                // serialize a half-played vanilla cinematic as a completed result.
                var obj=EnsureImpact();
                var smi=CurrentImpact();
                var rock=obj.GetSMI<Rock>();
                if(rock==null || !smi.IsInsideState(smi.sm.clusterMap) || !rock.IsInsideState(rock.sm.alive))return;
                applyingImpact=true;
                try{
                    if(replica.ImpactResult==ImpactDestroyed)rock.DealDamage(rock.Health);
                    else rock.sm.HasArrived.Set(true,rock);
                }finally{applyingImpact=false;}
            }
        }
    }
}
