using UnityEngine;
using System.Linq;

namespace GalaxyCoop.Native {
    public sealed partial class NativeMod {
        // A legacy cabin organism can carry a zero element while the local species
        // prefab is intact. Resolve only that missing reference before either
        // vanilla spawn callback dereferences it. Never change mass or heat.
        [HarmonyLib.HarmonyPatch(typeof(PrimaryElement),"OnSpawn")]
        private static class CreatureElement137 {
            private static void Prefix(PrimaryElement __instance){
                if(__instance.ElementID!=0 || !FourSave || (__instance.GetComponent<CreatureBrain>()==null &&
                   __instance.GetComponent<Uprootable>()==null))return;
                var id=__instance.GetComponent<KPrefabID>();
                if(id==null)return;
                var prefab=Assets.TryGetPrefab(id.PrefabTag);
                var source=prefab==null?null:prefab.GetComponent<PrimaryElement>();
                Debug.LogWarning("[Galaxy Creature] "+id.PrefabTag+" unresolved material "+(int)__instance.ElementID+" prefab="+(source==null?"missing":source.ElementID.ToString()));
                if(source!=null && source!=__instance && ElementLoader.FindElementByHash(source.ElementID)!=null)
                    __instance.ElementID=source.ElementID;
            }
        }
        // Keep native handles for conduits. Change only outgoing thermal arguments,
        // never the saved primary element or shared BuildingDef.
        // Existing handles are reused across a change of authority. Re-submit the
        // last imported temperature through ONI after ownership has flipped.
        private static void RebindHeat105(int world){
            var manager=GameComps.StructureTemperatures;
            if(manager==null || world<0)return;
            int count=0,failed=0;
            foreach(var b in Components.BuildingCompletes.GetWorldItems(world).ToArray()){
                if(b==null)continue;
                try{
                    var h=manager.GetHandle(b.gameObject);
                    if(!manager.IsValid(h) || !manager.IsVersionValid(h))continue;
                    var p=manager.GetPayload(h).primaryElement;
                    if(p==null)continue;
                    p.Temperature=Heat381.Resolve(p.InternalTemperature,p.Element,"handoff");
                    count++;
                }catch(System.Exception ex){
                    if(++failed==1)Debug.LogWarning("[GT heat] rebind W"+world+" "+ex.Message);
                }
            }
            Debug.Log("[GT heat] rebind W"+world+" count="+count+" skipped="+failed);
        }
        private static bool Replica104(Extents rect){
            if(Grid.WorldIdx==null || !Grid.IsValidCell(Grid.XYToCell(rect.x,rect.y)) ||
                rect.x<0 || rect.y<0 || rect.x>=Grid.WidthInCells || rect.y>=Grid.HeightInCells)return false;
            int id=Grid.WorldIdx[Grid.XYToCell(rect.x,rect.y)];
            return id!=255 && ReadOnlyWorld(id);
        }
        // The disabled remote exchange can read back 0 K. LiveScene stores the owner's
        // temperature in InternalTemperature. Never feed an inactive simulation reading
        // back into the snapshot, UI or the next ownership transfer.
        [HarmonyLib.HarmonyPatch(typeof(StructureTemperatureComponents),"OnGetTemperature")]
        private static class ReplicaRead105 {
            private static bool Prefix(PrimaryElement __0,ref float __result){
                var area=quiet;
                if(area==null || __0==null || KMonoBehaviour.isLoadingScene)return true;
                int c=Grid.PosToCell(__0);
                if(!Grid.IsValidCell(c) || !area.Contains(c) || !ReadOnlyWorld(Grid.WorldIdx[c]))return true;
                float k=__0.InternalTemperature;
                if(!Heat381.Valid(k))return true;
                __result=k;return false;
            }
        }
        [HarmonyLib.HarmonyPatch(typeof(SimMessages),"AddBuildingHeatExchange")]
        private static class RemoteAdd104 {
            [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)]
            private static void Prefix(Extents __0,ref float __2,ref float __3,ref float __4){
                if(!Replica104(__0))return;
                __2=Heat381.Resolve(__2,null,"remote add");__3=0;__4=0;
            }
        }
        [HarmonyLib.HarmonyPatch(typeof(SimMessages),"ModifyBuildingHeatExchange")]
        private static class RemoteModify104 {
            [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)]
            private static void Prefix(Extents __1,ref float __2,ref float __3,ref float __4,ref float __6){
                if(!Replica104(__1))return;
                __3=Heat381.Resolve(__3,null,"remote update");__2=0;__4=0;__6=0;
            }
        }
    }
    // Only used by GT on the game thread. Never change the source simulation.
    internal static class Heat381 {
        internal static bool Valid(float k){return k>0f && k<=10000f;}
        private static float nextLog;
        private static int skipped;
        private static float Note(float raw,float value,string kind){
            float now=Time.realtimeSinceStartup;
            if(now>=nextLog){
                nextLog=now+15f;
                Debug.LogWarning("[GT heat] "+kind+" "+raw+" K -> "+value+" K, suppressed="+skipped);
                skipped=0;
            }else skipped++;
            return value;
        }
        internal static float Resolve(float k,Element material,string kind,float prior=0f,float fallback=293.15f){
            if(Valid(k))return k;
            float normal=material==null?0f:material.defaultValues.temperature;
            return Note(k,Valid(prior)?prior:Valid(normal)?normal:Valid(fallback)?fallback:293.15f,kind);
        }
        internal static float Read(PrimaryElement p){
            float k=p.Temperature;
            return Valid(k)?k:Resolve(k,p.Element,"capture "+p.name,p.InternalTemperature);
        }
        internal static float Restore(float k,PrimaryElement p,string kind){
            if(Valid(k))return k;
            float prior=p.Temperature;
            return Resolve(k,p.Element,kind,Valid(prior)?prior:p.InternalTemperature);
        }
        internal static float Building(float k,BuildingDef def,Tag material){
            if(Valid(k))return k;
            var prefab=Assets.TryGetPrefab(material);
            var p=prefab==null?null:prefab.GetComponent<PrimaryElement>();
            return Resolve(k,p==null?null:p.Element,"build "+def.PrefabID,0f,def.Temperature);
        }
        internal static float Matter(float k,SimHashes id,float mass,float prior=0f){
            if(Valid(k) || (k==0 && (mass==0 || id==SimHashes.Vacuum)))return k;
            if(id==SimHashes.Vacuum && mass==0)return 0;
            return Resolve(k,ElementLoader.FindElementByHash(id),"material "+id,prior);
        }
    }
}
