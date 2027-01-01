using System;
using HarmonyLib;
using UnityEngine;
using Rain143=ClusterMapMeteorShower.Instance;
using Rock143=ClusterMapLargeImpactor.Instance;

namespace GalaxyCoop.Native {
    public sealed partial class NativeMod {
        // GetPath checks GetVisibleEntityOfLayerAtCell even with canNavigateFogOfWar.
        // Verify the actual asteroid independently. Change only the live event selector,
        // never the prefab, the player's rockets or the visibility of a chart cell.
        static ClusterGridEntity Target143(int world){
            var map=ClusterGrid.Instance;
            if(world<0 || map==null || ClusterManager.Instance==null)return null;
            var w=ClusterManager.Instance.GetWorld(world);
            var target=w==null || w.IsModuleInterior?null:w.GetComponent<ClusterGridEntity>();
            return target!=null && map.IsValidCell(target.Location) &&
                map.GetAsteroidAtCell(target.Location)==target?target:null;
        }
        static bool Ready143(GameObject obj,int world){
            var target=Target143(world);
            var grid=obj.GetComponent<ClusterGridEntity>();
            var selector=obj.GetComponent<ClusterDestinationSelector>();
            if(target==null || grid==null || selector==null || obj.GetComponent<ClusterTraveler>()==null ||
               !ClusterGrid.Instance.IsValidCell(grid.Location) || SaveGame.Instance==null ||
               SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>()==null)return false;
            if(selector.canNavigateFogOfWar)selector.requireAsteroidDestination=false;
            string reason;
            var path=ClusterGrid.Instance.GetPath(grid.Location,target.Location,selector,out reason,selector.dodgesHiddenAsteroids);
            if(path==null || path.Count==0)return false;
            // RevalidatePath compares against m_cachedPath.Count even if the prior
            // lookup failed. Warm the native cache at the real destination first.
            if(selector.GetDestination()!=target.Location)selector.SetDestination(target.Location);
            return obj.GetComponent<ClusterTraveler>().CurrentPath!=null;
        }
        static bool Prepare143(GameObject obj,int world,ref float due){
            var stamp=obj.AddOrGet<ShowerIdentity>();
            stamp.Target=world;
            bool ready=false;
            try{ready=Ready143(obj,world);}
            catch(Exception ex){if(!PairRoom.ViewFault(ex))throw;
                if(!stamp.Pending143)Debug.LogWarning("[Galaxy Sky] route check "+ex.Message);
            }
            if(!ready){
                if(!stamp.Pending143)Debug.LogWarning("[Galaxy Sky] 143 pending "+obj.name+" W"+world);
                stamp.Pending143=true;
                stamp.Retry143=Time.realtimeSinceStartup+2;
                stamp.Due=due;
                return false;
            }
            if(stamp.Pending143)Debug.Log("[Galaxy Sky] 143 resumed "+obj.name+" W"+world);
            stamp.Pending143=false;
            float now=GameUtil.GetCurrentTimeInCycles()*600f;
            if(!(due>now) || float.IsInfinity(due))due=now+1f;
            stamp.Due=due;
            return true;
        }
        [HarmonyPatch(typeof(Rock143),"Setup")]
        static class CheckImpact143 {
            static bool Prefix(Rock143 __instance,int __0,ref float __1){
                if(!SplitFlight() && __instance.GetComponent<ShowerIdentity>()==null)return true;
                return Prepare143(__instance.gameObject,__0,ref __1);
            }
        }
        // Saved instances with a destination skip Setup. Restore the instance selector
        // and retry incomplete old flights without resetting healthy serialized speed.
        static void Loaded143(GameObject obj,int world,float due,float speed){
            if(world<0)return;
            var stamp=obj.GetComponent<ShowerIdentity>();
            // During deserialization StartSM may run before the seat marker exists.
            if(!SplitFlight() && (stamp==null || stamp.Target!=world))return;
            if(stamp==null)stamp=obj.AddOrGet<ShowerIdentity>();
            if(stamp.Pending143 || stamp.Resolved)return;
            stamp.Target=world;
            var grid=obj.GetComponent<ClusterGridEntity>();
            var target=Target143(world);
            if(target!=null && grid!=null && target.Location==grid.Location)return;
            if(speed>0 && !float.IsInfinity(speed) && Ready143(obj,world))return;
            stamp.Pending143=true;stamp.Due=due;
        }
        [HarmonyPatch(typeof(Rain143),"StartSM")]
        static class ReloadShower143 {
            static void Prefix(Rain143 __instance){
                Loaded143(__instance.gameObject,__instance.DestinationWorldID,__instance.ArrivalTime,__instance.GetSpeed());
            }
        }
        [HarmonyPatch(typeof(Rock143),"StartSM")]
        static class ReloadImpact143 {
            static void Prefix(Rock143 __instance){
                Loaded143(__instance.gameObject,__instance.DestinationWorldID,__instance.ArrivalTime,__instance.GetSpeed());
            }
        }
        static void EnsureFlight143(ClusterTraveler t,ShowerIdentity stamp){
            if(stamp.Checked143 || stamp.Pending143 || stamp.Resolved || KMonoBehaviour.isLoadingScene || !SplitFlight())return;
            var rain=t.GetSMI<Rain143>();
            var rock=t.GetSMI<Rock143>();
            if(rain==null && rock==null)return;
            int world=rain!=null?rain.DestinationWorldID:rock.DestinationWorldID;
            if(world<0)return;
            stamp.Checked143=true;
            Loaded143(t.gameObject,world,rain!=null?rain.ArrivalTime:rock.ArrivalTime,rain!=null?rain.GetSpeed():rock.GetSpeed());
        }
        static void RetryFlight143(ClusterTraveler t,ShowerIdentity stamp){
            if(stamp.Resolved || Time.realtimeSinceStartup<stamp.Retry143 || KMonoBehaviour.isLoadingScene)return;
            stamp.Retry143=Time.realtimeSinceStartup+2;
            var rain=t.GetSMI<Rain143>();
            if(rain!=null)rain.Setup(stamp.Target,stamp.Due);
            else{
                var rock=t.GetSMI<Rock143>();
                if(rock!=null)rock.Setup(stamp.Target,stamp.Due);
            }
        }
    }
}
