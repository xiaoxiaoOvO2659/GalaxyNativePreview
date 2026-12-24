using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        [HarmonyPatch(typeof(ClusterManager), "SetActiveWorld")]
        private static class ProtectPairedWorld
        {
            private static bool Prefix(int __0) { return pair == null || pair.CanView(__0); }
        }

        [HarmonyPatch(typeof(WorldContainer), "SetDiscovered")]
        private static class ProtectPairedDiscovery
        {
            private static bool Prefix(WorldContainer __instance) { return pair == null || pair.Owns(__instance.id) || pair.Discovering==__instance.id ||
                (pair.CanView(__instance.id) && ChartVisible(__instance)); }
        }

        [HarmonyPatch]
        private static class ProtectPairedTransfers
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var targets = new[] { typeof(ClusterManager), typeof(WarpPortal), typeof(WarpReceiver),
                    typeof(Clustercraft), typeof(WarpConduitReceiver) };
                var methods = new[] { new[] { "MigrateMinion", "MigrateCritter" },
                    new[] { "StartWarpSequence", "Warp" }, new[] { "ReceiveWarpedDuplicant" },
                    new[] { "RequestLaunch", "Launch" }, new[] { "SetStorage" } };
                for (int i = 0; i < targets.Length; i++)
                    foreach (var method in AccessTools.GetDeclaredMethods(targets[i]))
                        if (Array.IndexOf(methods[i], method.Name) >= 0) yield return method;
            }

            private static bool Prefix(object __instance,object[] __args,System.Reflection.MethodBase __originalMethod)
            {
                if(pair==null && !SplitFlight())return true;
                if(__instance is Clustercraft){
                    if(SplitFlight() && OfflineGuest())return OfflineTrip((Clustercraft)__instance,true);
                    if(pair!=null)return pair.MayLaunch((Clustercraft)__instance);
                    Show("请先连接房间再发射");return false;
                }
                var conduit=__instance as WarpConduitReceiver;
                if(conduit!=null){
                    if(FourSave && __args.Cast<Storage>().All(s=>s!=null && s.gameObject==conduit.gameObject))return true;
                    if(!LocalScene(conduit.GetMyWorldId()))return false;
                    foreach(Storage store in __args)if(store==null || !LocalScene(store.GetMyWorldId()))return false;
                    return true;
                }
                var portal=__instance as WarpPortal;
                if(portal!=null && FourSave)return NativeWarp(portal,__originalMethod.Name=="StartWarpSequence",
                    portal.GetWorker());
                if(portal!=null && LocalScene(portal.GetMyWorldId())){
                    foreach(var receiver in UnityEngine.Object.FindObjectsByType<WarpReceiver>(FindObjectsSortMode.None)){
                        if(receiver.GetMyWorldId()==portal.GetMyWorldId())continue;
                        if(LocalScene(receiver.GetMyWorldId()))return true;
                        break;
                    }
                }
                if(__instance is WarpReceiver && LocalScene(((WarpReceiver)__instance).GetMyWorldId()) &&
                    LocalScene(((WorkerBase)__args[0]).GetMyWorldId()))return true;
                if(__instance is ClusterManager){
                    int from=__args.Length>2?(int)__args[2]:((__args[0] as GameObject)??((Component)__args[0]).gameObject).GetMyWorldId();
                    if(LocalScene(from) && LocalScene((int)__args[1]))return true;
                }
                Show("该路径仅支持本方世界，跨玩家运输请使用交割功能");
                return false;
            }
        }

        private static bool LocalScene(int id)
        {
            var world=ClusterManager.Instance.GetWorld(id);
            if(world==null)return false;
            if(world.IsModuleInterior)return true; // subscribed cabins have no live WorldContainer
            if(pair!=null)return pair.LocalPlanet(id);
            var mark=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            var home=ClusterManager.Instance.GetStartWorld();
            return home!=null && !PeerPlanet(mark,id) && ((mark.FourHomes!=null && SeatOf(mark,id)==mark.FourSeat) || home.id==id || Reassigned(mark,id) || PendingColony(mark,id) ||
                (mark.Claims!=null && Array.IndexOf(mark.Claims,id)>=0));
        }

        [HarmonyPatch(typeof(CraftModuleInterface),"CompleteSelfDestruct")]
        private static class GuardEvacuation
        {
            private static bool Prefix(CraftModuleInterface __instance)
            {
                if(SplitFlight()){
                    var tag=__instance.GetComponent<FlightIdentity>();
                    if(tag==null || tag.Source<0 || !LocalScene(tag.Source)){
                        Show("火箭发射星球未确认或已改派，暂停弃船");return false;
                    }
                }
                if(four!=null && four.RescueAllowed(__instance.GetComponent<Clustercraft>()))return true;
                if(!SplitFlight() || (pair!=null && committing==null && pair.CanUseShip(__instance.GetComponent<Clustercraft>())))return true;
                Show("连接或火箭交割未就绪，暂停弃船");return false;
            }
        }
        [ThreadStatic] private static bool choosingDrop;
        [HarmonyPatch(typeof(JettisonableCargoModule.StatesInstance),"ChooseLanderLocation")]
        private static class GuardPlacement
        {
            private static bool Prefix(JettisonableCargoModule.StatesInstance __instance,Storage ___landerContainer)
            {
                if(!SplitFlight())return true;
                var ship=__instance.gameObject.GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>();
                var body=ship.GetStableOrbitAsteroid();
                if(body!=null && (OfflineGuest()?CanDropOffline(ship,body.GetComponent<WorldContainer>().id):pair.CanUseShip(ship)) &&
                    (___landerContainer.FindFirst(PioneerLanderConfig.ID)!=null || ___landerContainer.FindFirst(ScoutLanderConfig.ID)!=null)){
                    int id=body.GetComponent<WorldContainer>().id;
                    if(OfflineGuest() && !LocalScene(id) && !FourCanSend(id) && !ConfirmColony(id,__instance))return false;
                    choosingDrop=true;return true;
                }
                Show("检查连接、飞船和着陆舱状态后再部署");return false;
            }
            private static void Finalizer(){choosingDrop=false;}
        }

        private sealed partial class PairRoom
        {
            internal bool CanView(int native) { return Owns(native) || (binding.IsCrewless(native) &&
                (native==RemoteWorld || ChartVisible(ClusterManager.Instance.GetWorld(native)))); }
            internal bool Owns(int native) { var w=ClusterManager.Instance.GetWorld(native);return (owned.id==native && !PeerPlanet(replica,native)) || binding.Additional(native) || (w!=null && w.IsModuleInterior && binding.PairedOrigin()); }
        }
    }
}
