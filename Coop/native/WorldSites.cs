using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Popup=EventInfoDataHelper.PopupType;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // The first overload starts a camera sequence before the reward callback.
        // Do not let a subscription change the viewer's active world or pause state.
        [HarmonyPatch(typeof(StoryManager),"CompleteStoryEvent",new Type[]{typeof(Database.Story),typeof(MonoBehaviour),typeof(FocusTargetSequence.Data)})]
        private static class SiteFocusGuard
        {
            private static bool Prefix(StoryManager __instance,Database.Story __0,MonoBehaviour __1,ref FocusTargetSequence.Data __2){
                if(!SplitFlight())return true;
                var s=__instance.GetStoryInstance(__0);
                if(s==null || __1==null || !StoryOwner(s.worldId) || s.CurrentState==StoryInstance.State.COMPLETE)return false;
                if(!Grid.IsValidCellInWorld(Grid.PosToCell(__1.gameObject),s.worldId) ||
                    !Grid.IsValidCellInWorld(Grid.PosToCell(__2.Target),s.worldId))return false;
                __2.WorldId=s.worldId;
                return true;
            }
        }
        // Never replay a reward-producing completion on import or from a stale remote scene.
        [HarmonyPatch(typeof(StoryManager),"CompleteStoryEvent",new Type[]{typeof(Database.Story),typeof(Vector3)})]
        private static class SiteRewardGuard
        {
            private static bool Prefix(StoryManager __instance, Database.Story __0,Vector3 __1){
                if(!SplitFlight())return true;
                var s=__instance.GetStoryInstance(__0);
                return s!=null && StoryOwner(s.worldId) && s.CurrentState!=StoryInstance.State.COMPLETE &&
                    Grid.IsValidCellInWorld(Grid.PosToCell(__1),s.worldId);
            }
        }

        private sealed partial class PairRoom
        {
            private const int SiteMarker=-66001;
            private sealed class WorldSites {
                public int World,Flags;
                public List<SiteStory> Stories=new List<SiteStory>();
                public List<SiteQuest> Quests=new List<SiteQuest>();
                public List<SiteObject> Objects=new List<SiteObject>();
                public List<string> Fog=new List<string>();
            }
            private sealed class SiteStory {
                public string Id;
                public StoryInstance.State State;
                public Popup[] Seen;
                public float[] Times;
            }
            private sealed class SiteQuest {
                public int Index,Owner;
                public Quest.State State;
                public float Progress;
                public List<Criterion> Rows=new List<Criterion>();
            }
            private sealed class Criterion {
                public int Id,Count;
                public uint Mask;
                public string[] Items;
                public float[] Values;
            }
            private static T SiteField<T>(object o,string key){
                return (T)AccessTools.Field(o.GetType(),key).GetValue(o);
            }
            private static void SiteSet(object o,string key,object value){
                AccessTools.Field(o.GetType(),key).SetValue(o,value);
            }
            private static void RequireSite(bool ok,string name){
                if(!ok)throw new InvalidDataException("特殊设施交接数据不匹配 "+name);
            }
            private static bool Real(float x){return !float.IsInfinity(x) && !float.IsNaN(x);}
            private static Quest[] NativeQuests(){
                var q=Db.Get().Quests;
                return new[]{q.FossilHuntQuest,q.LonelyMinionGreetingQuest,q.LonelyMinionFoodQuest,
                    q.LonelyMinionDecorQuest,q.LonelyMinionPowerQuest};
            }
            private static void ReadQuests(WorldSites sites,int owner,bool fossil){
                var defs=NativeQuests();
                for(int i=fossil?0:1;i<(fossil?1:defs.Length);i++){
                    var q=QuestManager.GetInstance(new HashedString(owner),defs[i]);
                    if(q==null)continue;
                    var dto=new SiteQuest{Index=i,Owner=owner,State=q.CurrentState,Progress=q.CurrentProgress};
                    foreach(DictionaryEntry kv in SiteField<IDictionary>(q,"criteriaStates")){
                        var c=kv.Value;
                        var tags=SiteField<Tag[]>(c,"SatisfyingItems");
                        dto.Rows.Add(new Criterion{Id=(int)kv.Key,Count=SiteField<int>(c,"CurrentCount"),
                            Mask=SiteField<uint>(c,"SatisfactionState"),Values=SiteField<float[]>(c,"CurrentValues"),
                            Items=tags==null?null:tags.Select(t=>t.Name).ToArray()});
                    }
                    sites.Quests.Add(dto);
                }
            }
            private static void PutQuest(SiteQuest dto,WorldSites sites){
                var defs=NativeQuests();
                RequireSite(dto.Index>=0 && dto.Index<defs.Length && Enum.IsDefined(typeof(Quest.State),dto.State) &&
                    dto.Progress>=0 && dto.Progress<=1 && (dto.Index==0?dto.Owner==FossilDigSiteConfig.hashID.HashValue:
                    sites.Objects.Any(o=>o.Kind=="house" && new Tag(o.Tag).GetHash()==dto.Owner)),"任务");
                var key=new HashedString(dto.Owner);
                var q=QuestManager.GetInstance(key,defs[dto.Index])??QuestManager.InitializeQuest(key,defs[dto.Index]);
                var rows=SiteField<IDictionary>(q,"criteriaStates");
                RequireSite(rows.Count==dto.Rows.Count && dto.Rows.Select(x=>x.Id).Distinct().Count()==rows.Count,"任务数量");
                foreach(var row in dto.Rows){
                    var c=rows[row.Id];
                    RequireSite(c!=null && row.Count>=0,"任务条件");
                    var values=SiteField<float[]>(c,"CurrentValues");
                    var items=SiteField<Tag[]>(c,"SatisfyingItems");
                    RequireSite((values==null?row.Values==null:row.Values!=null && row.Values.Length==values.Length && row.Values.All(Real)) &&
                        (items==null?row.Items==null:row.Items!=null && row.Items.Length==items.Length),"任务明细");
                    SiteSet(c,"CurrentValues",row.Values);
                    if(items!=null)SiteSet(c,"SatisfyingItems",row.Items.Select(t=>String.IsNullOrEmpty(t)?Tag.Invalid:new Tag(t)).ToArray());
                    SiteSet(c,"CurrentCount",row.Count);SiteSet(c,"SatisfactionState",row.Mask);
                    rows[row.Id]=c;
                }
                SiteSet(q,"currentState",dto.State);
                AccessTools.Property(typeof(QuestInstance),"CurrentProgress").SetValue(q,dto.Progress,null);
            }
            private WorldSites CaptureSites(WorldContainer w){
                int id=w.id;
                departingWarpStores.Clear();
                var sites=new WorldSites{World=id,Flags=StoryAt(replica.LocalStories,id)|StoryAt(replica.PublicStories,id)};
                if(sites.Flags!=0)CheckStory(sites.Flags);
                foreach(var s in StoryManager.Instance.GetStoryInstances().Values.Where(s=>s.worldId==id)){
                    var t=s.Telemetry;
                    sites.Stories.Add(new SiteStory{Id=s.storyId,State=s.CurrentState,
                        Seen=Enum.GetValues(typeof(Popup)).Cast<Popup>().Where(s.HasDisplayedPopup).ToArray(),
                        Times=new[]{t.Retrofitted,t.Discovered,t.InProgress,t.Completed}});
                    if(s.GetStory()==Db.Get().Stories.FossilHunt)ReadQuests(sites,FossilDigSiteConfig.hashID.HashValue,true);
                }
                foreach(var a in PendingSites(w))sites.Fog.Add(SiteKey(a));
                foreach(var o in SiteRoots(w)){
                    var site=DescribeSite(o);
                    if(site==null)continue;
                    sites.Objects.Add(site);
                    if(site.Kind=="house")ReadQuests(sites,o.GetComponent<KPrefabID>().PrefabTag.GetHash(),false);
                }
                Debug.Log("[Galaxy Sites] export W"+id+" stories="+sites.Stories.Count+" quests="+sites.Quests.Count+
                    " objects="+sites.Objects.Count+" fog="+sites.Fog.Count);
                return sites;
            }
            private WorldSites arrivingSites;
            private void StartSites(WorldContainer w,WorldSites sites){
                int id=w.id;
                RequireSite(sites.World==id && sites.Stories.Count<=64 && sites.Objects.Count<=w.WorldSize.x*w.WorldSize.y &&
                    sites.Stories.Select(s=>s.Id).Distinct().Count()==sites.Stories.Count &&
                    sites.Quests.Select(q=>q.Index).Distinct().Count()==sites.Quests.Count,"星球");
                var stories=StoryManager.Instance.GetStoryInstances().Values.Where(s=>s.worldId==id).ToDictionary(s=>s.storyId);
                RequireSite(stories.Count==sites.Stories.Count,"故事列表");
                foreach(var r in sites.Stories){
                    RequireSite(stories.ContainsKey(r.Id) && Enum.IsDefined(typeof(StoryInstance.State),r.State) &&
                        r.Seen.All(p=>Enum.IsDefined(typeof(Popup),p)) && r.Times.Length==4 && r.Times.All(Real),"故事 "+r.Id);
                    var s=stories[r.Id];
                    // Setting CurrentState fires the local quest/achievement callbacks.
                    SiteSet(s,"state",r.State);
                    SiteSet(s,"popupDisplayedStates",new HashSet<Popup>(r.Seen));
                    var t=s.Telemetry;t.Retrofitted=r.Times[0];t.Discovered=r.Times[1];t.InProgress=r.Times[2];t.Completed=r.Times[3];
                }
                if(sites.Flags!=0){
                    CheckStory(sites.Flags);
                    SetStory(id,sites.Flags);
                    replica.LocalStories[id]=sites.Flags;
                    if(replica.OfferedStories==null)replica.OfferedStories=new Dictionary<int,int>();
                    replica.OfferedStories[id]=sites.Flags;
                }
                foreach(var q in sites.Quests)PutQuest(q,sites);
                PrepareSites(w,sites);
                arrivingSites=sites;
            }
        }
    }
}
