using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using MinnowTask=MinnowImperativePOIStates.Instance;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Milestones are per world. No remote flag is copied into an ONI
        // achievement tracker, a native quest state machine or live inventory.
        private const int Found=1,Repaired=2,Vented=4,Unblocked=8,GeoSouvenir=16,GeoReward=32;
        private const int QuestA=64,QuestB=128,QuestC=256,MinnowSouvenir=512,Merpip=1024,Recruited=2048;
        private const int GeoFlags=63,TaskFlags=QuestA|QuestB|QuestC,WaterFlags=TaskFlags|MinnowSouvenir|Merpip|Recruited;
        private static int StoryAt(Dictionary<int,int> rows,int world)
        {
            int flags;
            return rows!=null && rows.TryGetValue(world,out flags)?flags:0;
        }
        private static bool StoryOwner(int world){return !SplitFlight() || LocalScene(world);}
        private static bool FirstStory(int world,int bit)
        {
            return !SplitFlight() || (LocalScene(world) && (StoryAt(SkyMarker().LocalStories,world)&bit)==0);
        }
        private static void RecordStory(int world,int bit)
        {
            if(!SplitFlight() || !LocalScene(world))return;
            var mark=SkyMarker();
            if(mark.LocalStories==null)mark.LocalStories=new Dictionary<int,int>();
            mark.LocalStories[world]=StoryAt(mark.LocalStories,world)|bit;
        }
        private static int QuestBit(MinnowTask q){return QuestA<<(int)q.def.minnowPOIIdentity;}

        // The vanilla queries below walk cluster-wide lists. Filter a private
        // copy at the query site, keeping the original ordering and callbacks.
        [ThreadStatic] private static int? questWorld;
        private static List<WorldGenSpawner.Spawnable> SameSites(List<WorldGenSpawner.Spawnable> list){
            if(!questWorld.HasValue)return list;
            int id=questWorld.Value;
            return list.FindAll(x=>Grid.IsValidCellInWorld(x.cell,id));
        }
        private static List<MinnowTask> SameQuests(List<MinnowTask> list){
            if(!questWorld.HasValue)return list;
            int id=questWorld.Value;
            return list.FindAll(x=>x!=null && x.GetMyWorldId()==id);
        }
        [HarmonyPatch]
        private static class SiteQueries
        {
            private static IEnumerable<MethodBase> TargetMethods(){
                yield return AccessTools.Method(typeof(GeothermalPlantComponent),"RevealAllVentsAndController");
                yield return AccessTools.Method(typeof(MinnowTask),"FindNextUncompletedPOIPosition");
                yield return AccessTools.Method(typeof(MinnowImperativePOIStates),"GetPOIStartedCount");
                yield return AccessTools.Method(typeof(MinnowImperativePOIStates),"GetPOICompletedCount");
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code){
                foreach(var i in code){
                    yield return i;
                    var method=i.operand as MethodInfo;
                    if(method==null || (i.opcode!=OpCodes.Callvirt && i.opcode!=OpCodes.Call))continue;
                    if(method.Name=="GetSpawnablesWithTag" && method.DeclaringType==typeof(WorldGenSpawner) &&
                       method.ReturnType==typeof(List<WorldGenSpawner.Spawnable>))
                        yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(NativeMod),"SameSites"));
                    if(method.Name=="get_Items" && method.ReturnType==typeof(List<MinnowTask>))
                        yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(NativeMod),"SameQuests"));
                }
            }
        }
        [HarmonyPatch(typeof(GeothermalPlantComponent),"RevealAllVentsAndController")]
        private static class GeoReveal
        {
            private static bool Prefix(GeothermalPlantComponent __instance,out int? __state){
                __state=questWorld;
                if(!SplitFlight())return true;
                int id=__instance.GetMyWorldId();
                if(!StoryOwner(id))return false;
                questWorld=id;
                return true;
            }
            private static void Finalizer(int? __state){questWorld=__state;}
        }
        [HarmonyPatch]
        private static class QuestScope
        {
            private static IEnumerable<MethodBase> TargetMethods(){
                yield return AccessTools.Method(typeof(MinnowTask),"GetStartPopupTitle");
                yield return AccessTools.Method(typeof(MinnowTask),"ShowCompletedNotification");
                yield return AccessTools.Method(typeof(MinnowTask),"OnCompletionPopupAcknowledged");
                // Vanilla also queries AllPOIsCompleted in two animation callbacks.
                foreach(var t in typeof(MinnowImperativePOIStates).GetNestedTypes(BindingFlags.NonPublic))
                    if(t.Name.StartsWith("<>"))foreach(var f in AccessTools.GetDeclaredMethods(t)){
                        var p=f.GetParameters();
                        if(f.Name.StartsWith("<InitializeStates>") && p.Length==1 && p[0].ParameterType==typeof(MinnowTask) &&
                            PatchProcessor.GetOriginalInstructions(f).Any(i=>i.Calls(AccessTools.Method(typeof(MinnowTask),"AllPOIsCompleted"))))
                            yield return f;
                    }
            }
            [HarmonyPriority(Priority.First)]
            private static void Prefix(object __instance,object[] __args,out int? __state){
                __state=questWorld;
                if(!SplitFlight())return;
                var task=__instance as MinnowTask ?? (MinnowTask)__args[0];
                questWorld=task.GetMyWorldId();
            }
            private static void Finalizer(int? __state){questWorld=__state;}
        }

        // Keep native timers, storage, UI callbacks and reward creation on the owner.
        [HarmonyPatch(typeof(GeothermalPlantComponent),"OnObjectSelect")]
        private static class DiscoverPlant
        {
            private static bool Prefix(GeothermalPlantComponent __instance){return StoryOwner(__instance.GetMyWorldId());}
            private static void Postfix(GeothermalPlantComponent __instance)
            {
                if(SplitFlight() && SaveGame.Instance.ColonyAchievementTracker.GeothermalFacilityDiscovered)
                    RecordStory(__instance.GetMyWorldId(),Found);
            }
        }
        [HarmonyPatch(typeof(GeothermalController.States),"SetProgressionToRepaired")]
        private static class RepairPlant
        {
            private static bool Prefix(GeothermalController.StatesInstance __0){return StoryOwner(__0.GetMyWorldId());}
            private static void Postfix(GeothermalController.StatesInstance __0){RecordStory(__0.GetMyWorldId(),Repaired);}
        }
        [HarmonyPatch(typeof(GeothermalController.StatesInstance),"ISidescreenButtonControl.OnSidescreenButtonPressed")]
        private static class WorkPlant
        {
            private static bool Prefix(GeothermalController.StatesInstance __instance){return StoryOwner(__instance.GetMyWorldId());}
        }
        [HarmonyPatch(typeof(GeothermalController),"PushToVents",new Type[0])]
        private static class RunPlant
        {
            private static bool Prefix(GeothermalController __instance){return StoryOwner(__instance.GetMyWorldId());}
            private static void Postfix(GeothermalController __instance){RecordStory(__instance.GetMyWorldId(),Vented);}
        }
        [HarmonyPatch(typeof(GeothermalPlantComponent),"OnVentingHotMaterial")]
        private static class HeatPlant
        {
            private static bool Prefix(int __0){return StoryOwner(__0);}
        }
        [HarmonyPatch(typeof(GeothermalVent),"SetQuestComplete")]
        private static class ReleaseVent
        {
            private static bool Prefix(GeothermalVent __instance){return StoryOwner(__instance.GetMyWorldId());}
            private static void Postfix(GeothermalVent __instance){RecordStory(__instance.GetMyWorldId(),Unblocked);}
        }
        [HarmonyPatch(typeof(GeothermalVent),"SpawnKeepsake")]
        private static class VentKeepsake
        {
            private static bool Prefix(GeothermalVent __instance)
            {
                int world=__instance.GetMyWorldId();
                if(!FirstStory(world,GeoSouvenir))return false;
                RecordStory(world,GeoSouvenir);
                return true;
            }
        }
        // The keepsake is delayed by a scheduler, and the vent receives its bonus
        // materials later in the cinematic. Never checkpoint halfway through it.
        private static IEnumerator WatchStory(IEnumerator original,SubscribedPlanet mark,int id)
        {
            try{
                while(true){
                    int? previous=questWorld;
                    bool more;
                    try{questWorld=id;more=original.MoveNext();}
                    finally{questWorld=previous;}
                    if(!more)break;
                    yield return original.Current;
                }
            }finally{
                if(mark!=null)mark.StoryPlaying--;
            }
        }
        // Mono can inline both Start and the tiny iterator factory. Gate the
        // actual coroutine at MoveNext, including two starts on the same frame.
        [HarmonyPatch]
        private static class WatchVentVictory
        {
            private static System.Reflection.MethodBase TargetMethod()
            {
                var iter=typeof(GeothermalVictorySequence).GetNestedTypes(System.Reflection.BindingFlags.NonPublic)
                    .Single(t=>typeof(IEnumerator).IsAssignableFrom(t) && t.Name.StartsWith("<Sequence>"));
                return AccessTools.Method(iter,"MoveNext");
            }
            private static bool Prefix(object __instance)
            {
                if(!SplitFlight())return true;
                var mark=SkyMarker();
                if(mark.ActiveVentSequence!=null)return mark.ActiveVentSequence==__instance;
                var v=GeothermalVictorySequence.VictoryVent;
                if(v==null)return true;
                int world=v.GetMyWorldId();
                if(!FirstStory(world,GeoReward|GeoSouvenir))return false;
                mark.ActiveVentSequence=__instance;
                mark.ActiveVentWorld=world;
                mark.StoryPlaying++;
                return true;
            }
            private static void Postfix(object __instance,bool __result)
            {
                if(__result)return;
                var mark=SkyMarker();
                if(mark==null || mark.ActiveVentSequence!=__instance)return;
                mark.ActiveVentSequence=null;
                mark.StoryPlaying--;
                RecordStory(mark.ActiveVentWorld,GeoReward);
            }
        }
        [HarmonyPatch(typeof(MinnowTask),"OnObjectSelected")]
        private static class ViewQuest
        {
            private static bool Prefix(MinnowTask __instance){return StoryOwner(__instance.GetMyWorldId());}
        }
        [HarmonyPatch(typeof(MinnowTask),"OnSidescreenButtonPressed")]
        private static class WorkQuest
        {
            private static bool Prefix(MinnowTask __instance){return StoryOwner(__instance.GetMyWorldId());}
        }
        [HarmonyPatch(typeof(MinnowImperativePOIStates),"HasEnoughMass")]
        private static class FinishQuest
        {
            private static bool Prefix(MinnowTask __0){return StoryOwner(__0.GetMyWorldId());}
        }
        [HarmonyPatch(typeof(MinnowTask),"OnCompletionPopupAcknowledged")]
        private static class AcknowledgeQuest
        {
            private static bool Prefix(MinnowTask __instance)
            {
                if(!SplitFlight())return true;
                return __instance.sm.isCompleted.Get(__instance) && !__instance.WasCompletedAndAcknowledged &&
                    FirstStory(__instance.GetMyWorldId(),QuestBit(__instance));
            }
        }
        [HarmonyPatch(typeof(MinnowImperativePOIStates),"SpawnReward")]
        private static class RewardQuest
        {
            private static bool Prefix(MinnowTask __0)
            {
                int world=__0.GetMyWorldId(),bit=QuestBit(__0);
                if(!FirstStory(world,bit))return false;
                RecordStory(world,bit);
                return true;
            }
        }
        [HarmonyPatch(typeof(MinnowTask),"CompletionCameraSequence")]
        private static class WatchQuest
        {
            private static void Postfix(MinnowTask __instance,ref IEnumerator __result)
            {
                if(!SplitFlight())return;
                var mark=SkyMarker();mark.StoryPlaying++;
                __result=WatchStory(__result,mark,__instance.GetMyWorldId());
            }
        }
        [HarmonyPatch]
        private static class UniqueMinnowRewards
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                foreach(string name in new[]{"SpawnMinnow","SpawnKeepsake","SpawnMerpip"})
                    yield return AccessTools.Method(typeof(MinnowTask),name);
            }
            private static bool Prefix(MinnowTask __instance,System.Reflection.MethodBase __originalMethod)
            {
                if(!SplitFlight())return true;
                int world=__instance.GetMyWorldId();
                int bit=__originalMethod.Name=="SpawnMinnow"?Recruited:
                    __originalMethod.Name=="SpawnMerpip"?Merpip:MinnowSouvenir;
                if(!FirstStory(world,bit))return false;
                RecordStory(world,bit);
                return true;
            }
        }

        private static string StoryLabel(int world,int flags)
        {
            string text="W"+world+"  ";
            if((flags&GeoFlags)!=0){
                text+="地热设施 · "+((flags&GeoReward)!=0?"喷口奖励已发放":
                    (flags&Unblocked)!=0?"喷口已疏通":(flags&Vented)!=0?"已排放":
                    (flags&Repaired)!=0?"已修复":"已发现");
            }
            if((flags&WaterFlags)!=0){
                int n=0;for(int bit=QuestA;bit<=QuestC;bit<<=1)if((flags&bit)!=0)n++;
                text+=((flags&GeoFlags)!=0?"  /  ":"")+"Minnow · "+n+"/3"+((flags&Recruited)!=0?" 已招募":"");
            }
            return text;
        }
        internal static int StoryHeight()
        {
            return FleetRoom==null?0:FleetRoom.StoryRows()*23;
        }
        internal static void DrawStories(Rect panel)
        {
            if(FleetRoom!=null)FleetRoom.ShowStories(panel);
        }

        private sealed partial class PairRoom
        {
            private bool storyChanged;
            private string storyNotice;
            internal int StoryRows()
            {
                return replica==null || replica.PublicStories==null?0:replica.PublicStories.Count;
            }
            internal void ShowStories(Rect panel)
            {
                if(StoryRows()==0)return;
                float top=panel.y+184;
                foreach(var row in replica.PublicStories){
                    GUI.Label(new Rect(panel.x+12,top,461,24),LocaleGT.T(StoryLabel(row.Key,row.Value)+
                        (LocalPlanet(row.Key)?"  ·  本方":"  ·  好友")));
                    top+=23;
                }
            }

            private static void CheckStory(int flags)
            {
                if(flags<=0 || (flags&~(GeoFlags|WaterFlags))!=0 ||
                   ((flags&GeoFlags)!=0 && !Game.IsDlcActiveForCurrentSave("DLC2_ID")) ||
                   ((flags&WaterFlags)!=0 && !Game.IsDlcActiveForCurrentSave("DLC5_ID")) ||
                   ((flags&GeoReward)!=0 && (flags&(Unblocked|GeoSouvenir))!=(Unblocked|GeoSouvenir)) ||
                   ((flags&(Recruited|Merpip|MinnowSouvenir))!=0 && (flags&TaskFlags)==0))
                    throw new InvalidDataException("剧情事件类型、奖励或 DLC 不匹配");
            }

            // Each side sends only local advances. The host returns the accepted
            // guest milestone in the following durable batch, never the same tick.
            private void PublishStories()
            {
                if(replica.LocalStories==null || replica.StoryPlaying>0)return;
                if(replica.OfferedStories==null)replica.OfferedStories=new Dictionary<int,int>();
                foreach(var row in replica.LocalStories){
                    int last=StoryAt(replica.OfferedStories,row.Key);
                    if(last==row.Value)continue;
                    if(!LocalPlanet(row.Key) || (row.Value&last)!=last)
                        throw new InvalidDataException("本地剧情进度或归属分叉");
                    CheckStory(row.Value);
                    QueueSky(Guid.NewGuid(),row.Key,"@story/"+row.Value.ToString(CultureInfo.InvariantCulture));
                    replica.OfferedStories[row.Key]=row.Value;
                    if(binding.Host)SetStory(row.Key,row.Value);
                }
            }
            private void SetStory(int world,int flags)
            {
                if(replica.PublicStories==null)replica.PublicStories=new Dictionary<int,int>();
                int last=StoryAt(replica.PublicStories,world);
                if((last&flags)!=last)throw new InvalidDataException("公共剧情进度回退，请检查存档");
                if(flags==last)return;
                replica.PublicStories[world]=flags;
                storyChanged=true;storyNotice=StoryLabel(world,flags);
            }
            private void ReceiveStory(Guid id,int world,string item)
            {
                int flags;
                if(!int.TryParse(item.Substring(7),NumberStyles.None,CultureInfo.InvariantCulture,out flags))
                    throw new InvalidDataException("未知剧情消息");
                CheckStory(flags);
                if(!PeerDestination(world) && (binding.Host || !LocalPlanet(world) ||
                    (StoryAt(replica.OfferedStories,world)&flags)!=flags))
                    throw new InvalidDataException("剧情发布者或房主确认与存档归属不一致");
                if(StoryAt(replica.PublicStories,world)==flags)return;
                SetStory(world,flags);
                if(binding.Host)QueueSky(id,world,item);
            }
            private void CommitStories()
            {
                if(!storyChanged)return;
                storyChanged=false;
                Show(storyNotice);
                foreach(var row in replica.PublicStories)
                    Debug.Log("[Galaxy Story] W"+row.Key+" flags="+row.Value+" owner="+LocalPlanet(row.Key));
            }
        }
    }
}
