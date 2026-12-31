using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ProcGen;
using ProcGenGame;
using Rule=ProcGen.World.TemplateSpawnRules;
using Filter=ProcGen.World.AllowedCellsFilter;
using UnityEngine;
using Cluster=ProcGenGame.Cluster;

namespace GalaxyCoop.Native
{
    internal static partial class StartMap
    {
        // Each generation runs on its own vanilla worldgen thread. Never change
        // SettingsCache, the game's random stream, or a previously generated map.
        [ThreadStatic] private static StoryDraw draw;

        private sealed class StoryDraw
        {
            internal Cluster Generating132;
            internal Plan Layout132;
            internal WorldGenSettings Primary, Secondary, FirstRendered;
            internal HashSet<string> OnPrimary;
            internal WorldGenSettings[] Starts,Facilities;
            internal System.Numerics.BigInteger WarpSeats;
            internal Dictionary<string,int> Target;
            internal readonly HashSet<int> Attempted=new HashSet<int>();
        }

        [HarmonyPatch(typeof(Cluster),"GenerateClusterWorlds")]
        private static class DrawStories
        {
            private static void Prefix(Cluster __instance,out StoryDraw __state){
                __state=draw;
                draw=null;
                var p=plan;
                var second=ExtraWorld(__instance);
                if(p==null || second==null)return;
                // Templates are shared by name. These instances belong to the
                // original seat order, even if vanilla renders worlds by distance.
                draw=new StoryDraw{
                    Generating132=__instance,Layout132=p,
                    Primary=__instance.currentWorld.Settings,
                    Secondary=second.Settings,
                    WarpSeats=p.WarpSeats
                };
                draw.Starts=new[]{draw.Primary}.Concat(Extras(__instance).Select(w=>w.Settings)).ToArray();
                draw.Facilities=draw.Starts.Concat(Reserves(__instance).Select(w=>w.Settings)).ToArray();
                var pool=__instance.unplacedStoryTraits;
                if(pool.Count==0)return; // Warp selection also applies with stories off.
                var seen=new HashSet<string>(StringComparer.Ordinal);
                pool.RemoveAll(t=>!seen.Add(t.filePath));
                draw.OnPrimary=StoryLottery.First(seen,p.Seed);
                if(p.More.Length>=1){
                    var random=new System.Random(p.Seed^0x53746f72);
                    var order=Enumerable.Range(0,draw.Starts.Length).OrderBy(x=>random.Next()).ToArray();
                    var ids=seen.OrderBy(s=>s,StringComparer.Ordinal).OrderBy(s=>random.Next()).ToArray();
                    draw.Target=new Dictionary<string,int>(StringComparer.Ordinal);
                    for(int i=0;i<ids.Length;i++)draw.Target.Add(ids[i],order[i%order.Length]);
                }
                Debug.Log("[Galaxy Story] seed="+p.Seed+" requested="+pool.Count+
                    " primary="+string.Join(",",draw.OnPrimary.OrderBy(x=>x,StringComparer.Ordinal)));
            }
            private static void Finalizer(StoryDraw __state){draw=__state;}
        }

        // Only the agreed starter worlds keep their native warp rules, including
        // the mini variants. Do not add a third route on a vanilla warp asteroid.
        [HarmonyPatch(typeof(TemplateSpawning),"ApplyTemplateRule")]
        private static class OnlyPairedWarpWorlds {
            private static bool Prefix(WorldGenSettings settings,Rule rule,ref bool __result,ref string errorMessage){
                var current=draw;
                if(current==null || current.WarpSeats==0 ||
                   rule.names==null || rule.names.Count==0 || !rule.names.All(n=>n.Contains("poi/warp/")))return true;
                int slot=Array.IndexOf(current.Facilities,settings);
                if(slot>=0 && (current.WarpSeats&(System.Numerics.BigInteger.One<<slot))!=0)return true;
                errorMessage=null;__result=true;return false;
            }
        }
        // Small starter worlds often have no free cell in the narrow ring
        // requested by a mandatory story template. Retry the vanilla search
        // on a private rule copy, preserving the starter exclusion and hazards.
        [HarmonyPatch(typeof(TemplateSpawning),"ApplyTemplateRule")]
        private static class PrivateStoryRule
        {
            private static void Prefix(WorldGenSettings settings,ref Rule rule){
                if(IsStoryRule(settings,rule))rule=(Rule)AccessTools.Method(typeof(object),"MemberwiseClone").Invoke(rule,null);
            }
        }
        private static bool IsStoryRule(WorldGenSettings settings,Rule rule){
            return draw!=null && draw.Target!=null && draw.Starts.Contains(settings) &&
                rule.names!=null && rule.names.Count>0 && rule.names.All(n=>n.StartsWith("storytraits/",StringComparison.Ordinal));
        }

        [HarmonyPatch(typeof(TemplateSpawning),"FindTargetForTemplate")]
        private static class WiderStorySearch
        {
            [ThreadStatic] private static bool searching;
            private static void Postfix(ref TerrainCell __result,Rule rule,bool guarantee,
                WorldGenSettings settings,System.Reflection.MethodBase __originalMethod,object[] __args){
                if(searching || __result!=null || !guarantee)return;
                if(draw!=null && draw.Facilities.Contains(settings) &&
                    settings.world.filePath=="expansion1::worlds/ForestMoonlet" &&
                    rule.names!=null && rule.names.Count>0 &&
                    rule.names.All(n=>n!=null && n.StartsWith("expansion1::poi/warp/",StringComparison.Ordinal)) &&
                    rule.allowedCellsFilter!=null){
                    var ring=rule.allowedCellsFilter.FirstOrDefault(f=>f.command==Filter.Command.Replace &&
                        f.tagcommand==Filter.TagCommand.DistanceFromTag && f.tag=="AtStart" && f.maxDistance==2);
                    if(ring==null)return;
                    var duplicate=AccessTools.Method(typeof(object),"MemberwiseClone");
                    var local=(Rule)duplicate.Invoke(rule,null);
                    var wider=(Filter)duplicate.Invoke(ring,null);
                    var list=new List<Filter>(rule.allowedCellsFilter);
                    list[list.IndexOf(ring)]=wider;
                    AccessTools.Property(typeof(Rule),"allowedCellsFilter").SetValue(local,list,null);
                    var retry=(object[])__args.Clone();
                    retry[1]=local;
                    searching=true;
                    try{
                        foreach(int radius in new[]{3,4,8,99}){
                            AccessTools.Property(typeof(Filter),"maxDistance").SetValue(wider,radius,null);
                            __result=(TerrainCell)__originalMethod.Invoke(null,retry);
                            if(__result==null)continue;
                            Debug.Log("[Galaxy Warp] Forest fallback radius="+radius+" seat="+(Array.IndexOf(draw.Facilities,settings)+1)+" template="+__args[0]);
                            break;
                        }
                    }finally{searching=false;}
                    return;
                }
                if(!IsStoryRule(settings,rule))return;
                var clone=AccessTools.Method(typeof(object),"MemberwiseClone");
                var copy=(Rule)clone.Invoke(rule,null);
                var args=(object[])__args.Clone();
                args[1]=copy;
                searching=true;
                try{
                    // IsSafeToSpawnPOIRelaxed independently protects StartLocation,
                    // AtStart, NearStartLocation and POI. Keep it enabled at every step.
                    for(int pass=1;pass<=3 && __result==null;pass++){
                        var filters=new List<Filter>();
                        foreach(var f in rule.allowedCellsFilter){
                            if(f.tagcommand==Filter.TagCommand.DistanceFromTag && f.command==Filter.Command.ExceptWith){
                                if(f.tag=="AtStart" && (f.minDistance>0 || pass>=2))continue;
                                if(pass==3 && f.tag=="AtSurface" && f.minDistance==0 && f.maxDistance>0){
                                    var surface=(Filter)clone.Invoke(f,null);
                                    AccessTools.Property(typeof(Filter),"maxDistance").SetValue(surface,0,null);
                                    filters.Add(surface);continue;
                                }
                            }
                            filters.Add(f);
                        }
                        AccessTools.Property(typeof(Rule),"allowedCellsFilter").SetValue(copy,filters,null);
                        __result=(TerrainCell)__originalMethod.Invoke(null,args);
                        if(__result!=null)Debug.Log("[Galaxy Story] extended search "+pass+" "+rule.names[0]);
                    }
                    // A large site can miss a free patch by a few tiles when
                    // centered. Keep every alternative inside the same terrain cell,
                    // passing the actual offset through vanilla bounds checks.
                    if(__result!=null || rule.overrideOffset!=Vector2I.zero)return;
                    for(int d=2;d<=6;d+=2)for(int dx=-d;dx<=d;dx+=d)for(int dy=-d;dy<=d;dy+=d){
                        if(dx==0 && dy==0)continue;
                        copy.overrideOffset=new Vector2I(dx,dy);
                        var cell=(TerrainCell)__originalMethod.Invoke(null,args);
                        if(cell==null)continue;
                        var center=cell.poly.Centroid();
                        if(!cell.poly.Contains(new Vector2I((int)center.x+dx,(int)center.y+dy)))continue;
                        rule.overrideOffset=copy.overrideOffset;
                        __result=cell;
                        Debug.Log("[Galaxy Story] within-cell offset "+dx+","+dy+" "+rule.names[0]);
                        return;
                    }
                }finally{searching=false;}
            }
        }

        [HarmonyPatch(typeof(TemplateSpawning),"SpawnStoryTraitTemplates")]
        private static class RouteStories
        {
            private static void Prefix(WorldGenSettings settings){
                var current=draw;
                if(current==null || current.Target==null)return;
                var pool=settings.GetStoryTraitCandiates();
                if(current.Starts!=null){
                    int slot=Array.IndexOf(current.Starts,settings);
                    if(slot<0){pool.Clear();return;}
                    // Previously failed templates may use a later starter. Vanilla
                    // removes successfully generated templates from its own pool.
                    pool.RemoveAll(t=>!current.Target.ContainsKey(t.filePath) ||
                        current.Target[t.filePath]!=slot && !current.Attempted.Contains(current.Target[t.filePath]));
                    current.Attempted.Add(slot);
                }else{
                bool primary=settings==current.Primary;
                if(!primary && settings!=current.Secondary){pool.Clear();return;}
                // Vanilla removes successful placements before the next world.
                // Whichever starter renders last may also take failed attempts.
                if(current.FirstRendered==null)current.FirstRendered=settings;
                if(current.FirstRendered==settings)
                    pool.RemoveAll(t=>primary!=current.OnPrimary.Contains(t.filePath));
                }
                // Reserve space for the largest (17 x 15) mandatory site first.
                int large=pool.FindIndex(t=>t.filePath=="storytraits/LonelyMinion");
                if(large>0){var item=pool[large];pool.RemoveAt(large);pool.Insert(0,item);}
                Debug.Log("[Galaxy Story] "+settings.world.filePath+" candidates="+string.Join(",",pool.Select(t=>t.filePath)));
            }
        }
    }
}
