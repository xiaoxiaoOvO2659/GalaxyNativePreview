using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Set only on the game thread, from the save, independent of network liveness.
        // ConduitFlow jobs read the immutable rectangle, never Unity objects.
        private sealed class SilentRegion
        {
            internal SilentRegion Next;
            internal int Id, Width, X, Y, Right, Top;
            internal SubscribedPlanet Marker;
            internal bool Contains(int cell)
            {
                int x=cell%Width, y=cell/Width;
                for(var r=this;r!=null;r=r.Next)
                    if(x>=r.X && x<r.Right && y>=r.Y && y<r.Top)return true;
                return false;
            }
        }

        private static volatile SilentRegion quiet;
        private static int[] regionStamp;
        private static int lastRefresh=-1;
        private static void RefreshSubscriptions(){lastRefresh=-1;quiet=null;RefreshRegion();}
        private static void RefreshRegion()
        {
            int frame=Time.frameCount;
            if(frame==lastRefresh)return;
            lastRefresh=frame;
            var marker=SaveGame.Instance==null?null:SaveGame.Instance.GetComponent<SubscribedPlanet>();
            if(marker==null || !marker.Crewless || SaveLoader.Instance==null || ClusterManager.Instance==null ||
               Grid.WidthInCells<=0 || KMonoBehaviour.isLoadingScene){quiet=null;return;}
            var home=ClusterManager.Instance.GetStartWorld();
            Guid peer;
            if(home==null || (marker.FourHomes==null && home.id==marker.Planet) || !Guid.TryParse(marker.Peer,out peer)){quiet=null;return;}
            var colony=SaveLoader.Instance.GameInfo.colonyGuid;
            var pair=new PairBinding{Local=colony,Peer=peer,Host=colony.ToByteArray()[14]==home.id};
            SilentRegion head=null;
            var current=quiet;
            int count=0,found=0;
            for(var old=current;old!=null;old=old.Next)count++;
            foreach(var world in ClusterManager.Instance.WorldContainers){
                if(world==null || world.IsModuleInterior || !pair.IsCrewless(world.id) ||
                    Components.LiveMinionIdentities.GetWorldItems(world.id).Count!=0)continue;
                found++;
                var region=current;
                while(region!=null && (region.Id!=world.id || region.Marker!=marker))region=region.Next;
                // A new world can be encountered before an old one. A partial
                // walk must never count as the same set just because its size fits.
                if(region==null){found=-1;break;}
            }
            if(found==count && (current==null || current.Marker==marker) && (regionStamp==marker.Flipped))return;
            foreach(var world in ClusterManager.Instance.WorldContainers){
                if(world==null || world.IsModuleInterior || !pair.IsCrewless(world.id) ||
                    Components.LiveMinionIdentities.GetWorldItems(world.id).Count!=0)continue;
                var p=world.WorldOffset;
                head=new SilentRegion{Next=head,Id=world.id,Marker=marker,Width=Grid.WidthInCells,X=p.x,Y=p.y,
                    Right=p.x+world.WorldSize.x,Top=p.y+world.WorldSize.y};
            }
            regionStamp=marker.Flipped;quiet=head;
        }

        [HarmonyPatch(typeof(StateMachineUpdater),"AdvanceOneSimSubTick")]
        private static class StartSimTick
        {
            private static void Prefix(){RefreshRegion();}
        }

        [HarmonyPatch(typeof(SaveGame),"OnPrefabInit")]
        private static class ResetRegion
        {
            private static void Prefix(){quiet=null;lastRefresh=-1;}
        }

        private static bool Remote(object target)
        {
            var area=quiet;
            if(area==null || target==null)return false;
            var component=target as Component;
            GameObject obj;
            if(component!=null)obj=component.gameObject;
            else{
                var sm=target as StateMachine.Instance;
                var master=sm!=null?sm.GetMaster():target as IStateMachineTarget;
                if(master==null || master.isNull)return false;
                obj=master.gameObject;
            }
            if(obj==null)return false;
            int cell=Grid.PosToCell(obj);
            if(!area.Contains(cell) || !Grid.IsValidCell(cell))return false;
            // Camera, colony clock, UI and network hosts can have a transform in the
            // selected asteroid. Only physical prefab roots are simulation targets.
            if(obj.GetComponent<KPrefabID>()==null || obj.GetComponent<SaveGame>()!=null ||
                obj.GetComponent<WorldContainer>()!=null || obj.GetComponent<ClusterGridEntity>()!=null ||
                obj.GetComponent<GameClock>()!=null || obj.GetComponent<Game>()!=null)return false;
            return obj.GetComponent<Building>()!=null || obj.GetComponent<PrimaryElement>()!=null ||
                obj.GetComponent<CreatureBrain>()!=null || obj.GetComponent<Uprootable>()!=null ||
                obj.GetComponent<Pickupable>()!=null;
        }

        // Quiet buildings can have an unregistered temperature handle after
        // a scene update. Only replace a missing native reading during save.
        [HarmonyPatch(typeof(PrimaryElement),"OnSerializing")]
        private static class SaveQuietTemperature
        {
            private static float Read(PrimaryElement element)
            {
                float value=element.Temperature;
                if(Heat381.Valid(value) || !Remote(element) || element.GetComponent<BuildingComplete>()==null)return value;
                float cached=element.InternalTemperature;
                return Heat381.Resolve(value,element.Element,"remote save",cached);
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var original=AccessTools.PropertyGetter(typeof(PrimaryElement),"Temperature");
                var read=AccessTools.Method(typeof(SaveQuietTemperature),"Read");
                foreach(var op in instructions){
                    if(op.Calls(original)){op.opcode=OpCodes.Call;op.operand=read;}
                    yield return op;
                }
            }
        }

        // Leave all rendering buckets and all registration/removal handles intact.
        [HarmonyPatch]
        private static class StopComponentTicks
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach(var type in new[]{typeof(SimAndRenderScheduler.SimEveryTickUpdater),
                    typeof(SimAndRenderScheduler.Sim33msUpdater),typeof(SimAndRenderScheduler.Sim200msUpdater),
                    typeof(SimAndRenderScheduler.Sim1000msUpdater),typeof(SimAndRenderScheduler.Sim4000msUpdater)})
                    yield return AccessTools.DeclaredMethod(type,"Update");
            }
            private static bool Prefix(object __0){return !Remote(__0);}
        }

        // State machines use separate closed generic buckets. Install their typed
        // iterator through the original batch hook, without detouring shared generic IL.
        [HarmonyPatch(typeof(StateMachineUpdater),"AddBucket")]
        private static class FilterMachines
        {
            private static void Postfix(UpdateRate update_rate,StateMachineUpdater.BaseUpdateBucket bucket)
            {
                if(!update_rate.ToString().StartsWith("SIM_",StringComparison.Ordinal))return;
                var t=bucket.GetType();
                if(!t.IsGenericType || t.GetGenericTypeDefinition()!=typeof(UpdateBucketWithUpdater<>))return;
                var data=t.GetGenericArguments()[0];
                if(typeof(StateMachine.Instance).IsAssignableFrom(data))
                    typeof(FilterMachines).GetMethod("Attach",BindingFlags.Static|BindingFlags.NonPublic)
                        .MakeGenericMethod(data).Invoke(null,new object[]{bucket});
            }

            private static void Attach<T>(UpdateBucketWithUpdater<T> bucket) where T:StateMachine.Instance
            {
                var original=bucket.batch_update_delegate;
                if(original!=null){
                    bucket.batch_update_delegate=delegate(List<UpdateBucketWithUpdater<T>.Entry> rows,float dt){
                        if(quiet==null){original(rows,dt);return;}
                        var active=rows.FindAll(e=>!Remote(e.data));
                        if(active.Count!=0)original(active,dt);
                    };
                    return;
                }
                bucket.batch_update_delegate=delegate(List<UpdateBucketWithUpdater<T>.Entry> items,float dt){
                    int count=items.Count;
                    for(int i=0;i<count;i++){
                        var entry=items[i];
                        if(entry.updater==null || Remote(entry.data))continue;
                        entry.updater.Update(entry.data,dt-entry.lastUpdateTime);
                        entry.lastUpdateTime=0;
                        items[i]=entry;
                    }
                };
            }
        }

        // Filter before dispatch to the game's worker pool. Never remove entries
        // from the registration vector or pass a stale compacted-vector index.
        [HarmonyPatch(typeof(Klei.AI.AmountInstance),"BatchUpdate")]
        private static class StopBiology
        {
            private static bool Prefix(ref List<UpdateBucketWithUpdater<ISim200ms>.Entry> __0)
            {
                if(quiet==null)return true;
                __0=__0.FindAll(e=>!Remote(e.data));
                return __0.Count!=0;
            }
        }

        [HarmonyPatch(typeof(SolidTransferArm),"BatchUpdate")]
        private static class StopSweepers
        {
            private static bool Prefix(ref List<UpdateBucketWithUpdater<ISim1000ms>.Entry> __0)
            {
                if(quiet==null)return true;
                __0=__0.FindAll(e=>!Remote(e.data));
                return __0.Count!=0;
            }
        }

        [HarmonyPatch]
        private static class StopPower
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach(var type in new[]{typeof(Battery),typeof(EnergyConsumer),typeof(Generator),typeof(ManualGenerator)})
                {
                    var method=AccessTools.DeclaredMethod(type,"EnergySim200ms");
                    if(method!=null)yield return method;
                }
                yield return AccessTools.DeclaredMethod(typeof(Navigator),"SimEveryTick");
            }
            private static bool Prefix(Component __instance){return !Remote(__instance);}
        }

        [HarmonyPatch(typeof(ConduitFlow),"UpdateConduit")]
        private static class StopFluid
        {
            private static bool Prefix(ConduitFlow __instance,ConduitFlow.Conduit conduit,ref bool __result)
            {
                var area=quiet;
                if(area==null || !area.Contains(conduit.GetCell(__instance)))return true;
                __result=false;
                return false;
            }
        }

        [HarmonyPatch(typeof(SolidConduitFlow),"UpdateConduit")]
        private static class StopRail
        {
            private static bool Prefix(SolidConduitFlow __instance,SolidConduitFlow.Conduit conduit)
            {
                var area=quiet;
                return area==null || !area.Contains(conduit.GetCell(__instance));
            }
        }

        // Pumps and endpoints also receive callbacks outside the component scheduler.
        [HarmonyPatch]
        private static class StopEndpoints
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(ConduitFlow),"Sim200ms");
                yield return AccessTools.Method(typeof(SolidConduitFlow),"Sim200ms");
            }
            private static void Dispatch(Action<float> callback,float dt)
            {
                if(!Remote(callback.Target))callback(dt);
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var invoke=AccessTools.Method(typeof(Action<float>),"Invoke");
                var dispatch=AccessTools.Method(typeof(StopEndpoints),"Dispatch");
                foreach(var op in instructions){
                    if(op.Calls(invoke)){op.opcode=OpCodes.Call;op.operand=dispatch;}
                    yield return op;
                }
            }
        }
    }
}
