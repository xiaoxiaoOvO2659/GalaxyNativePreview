using System;
using System.Reflection;
using HarmonyLib;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Navigation depends on the saved owner. The actual transfer still
        // requires a ready lane and a fresh route check before packing.
        internal static bool IsFriendlyOrbit118(int worldId)
        {
            if(worldId<0 || worldId>=255 || !FourSave || !ReadOnlyWorld(worldId) || ClusterManager.Instance==null)return false;
            var world=ClusterManager.Instance.GetWorld(worldId);
            return world!=null && !world.IsModuleInterior;
        }

        internal static bool LocalOrbitCraft118(Clustercraft ship)
        {
            if(ship==null || ship.ModuleInterface==null || !FourSave)return false;
            var tag=ship.GetComponent<FlightIdentity>();
            if(tag==null || tag.Retiring)return false;
            // The flight identity is initialized at launch, after route selection.
            if(ship.Status==Clustercraft.CraftStatus.Grounded){
                var pad=ship.ModuleInterface.CurrentPad;
                return pad!=null && LocalScene(pad.GetMyWorldId());
            }
            if(ship.Status!=Clustercraft.CraftStatus.InFlight && ship.Status!=Clustercraft.CraftStatus.Launching)return false;
            Guid owner;
            return SaveLoader.Instance!=null && Guid.TryParse(tag.Owner,out owner) && owner!=Guid.Empty &&
                owner==SaveLoader.Instance.GameInfo.colonyGuid;
        }

        internal static bool OrbitApproach118(Clustercraft ship,int worldId)
        {
            if(!IsFriendlyOrbit118(worldId) || !LocalOrbitCraft118(ship) || ClusterGrid.Instance==null)return false;
            var selector=ship.ModuleInterface.GetClusterDestinationSelector();
            return selector!=null && ClusterGrid.Instance.IsValidCell(selector.GetDestination()) &&
                selector.GetDestinationWorld()==worldId;
        }

        // A nearby asteroid, a chosen pad, or the end of a stale path does
        // not establish the current destination. Recheck this before writing.
        internal static bool OrbitTarget118(Clustercraft ship,int worldId)
        {
            if(ship==null || ship.Status!=Clustercraft.CraftStatus.InFlight || !OrbitApproach118(ship,worldId))return false;
            var selector=ship.ModuleInterface.GetClusterDestinationSelector();
            return ship.Location==selector.GetDestination() && selector.IsAtDestination() && !ship.IsFlightInProgress();
        }

        // ONI uses this overload both for the map picker and for path validation.
        // Relax only the launch pad requirement for the duration of this lookup.
        [HarmonyPatch]
        private static class OrbitPath118
        {
            private static MethodBase TargetMethod(){
                return AccessTools.Method(typeof(ClusterGrid),"GetPath",new[]{typeof(AxialI),typeof(AxialI),
                    typeof(ClusterDestinationSelector),typeof(string).MakeByRefType(),typeof(bool)});
            }
            private static bool Prepare(){return TargetMethod()!=null;}
            private static void Prefix(AxialI __1,ClusterDestinationSelector __2,out bool __state){
                __state=false;
                var selector=__2 as RocketClusterDestinationSelector;
                if(selector==null || !selector.requireLaunchPadOnAsteroidDestination || !FourSave ||
                   ClusterGrid.Instance==null || !ClusterGrid.Instance.IsValidCell(__1) ||
                   !IsFriendlyOrbit118(ClusterUtil.GetAsteroidWorldIdAtLocation(__1)) ||
                   !LocalOrbitCraft118(selector.GetComponent<Clustercraft>()))return;
                __state=true;
                selector.requireLaunchPadOnAsteroidDestination=false;
            }
            private static void Finalizer(ClusterDestinationSelector __2,bool __state){
                if(__state && __2!=null)__2.requireLaunchPadOnAsteroidDestination=true;
            }
        }

        // Immediately after raising ClusterDestinationReached ONI would switch
        // to the return leg, even while a transfer is waiting for a reconnect.
        // Suppress only that leg, without writing a destination or changing Repeat.
        [HarmonyPatch(typeof(RocketClusterDestinationSelector),"SetUpReturnTrip")]
        private static class OrbitReturn118
        {
            private static bool Prefix(RocketClusterDestinationSelector __instance){
                if(!FourSave || ClusterGrid.Instance==null || !ClusterGrid.Instance.IsValidCell(__instance.GetDestination()))return true;
                return !OrbitTarget118(__instance.GetComponent<Clustercraft>(),__instance.GetDestinationWorld());
            }
        }
    }
}
