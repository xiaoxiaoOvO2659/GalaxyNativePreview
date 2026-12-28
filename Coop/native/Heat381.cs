using UnityEngine;

namespace GalaxyCoop.Native {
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
