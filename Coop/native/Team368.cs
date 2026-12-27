using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Keep the team view separate from individual progress, victory callbacks,
    // and Steam stats. Nothing received here can award a prize or platform stat.
    internal const string TeamPrefix="\u001fGTA368|";
    internal static void ToggleAchievements368(SubscribedPlanet mark){
        if(mark==null)return;
        mark.IndividualAchievements=!mark.IndividualAchievements;
        mark.TeamRevision++;
    }
    internal sealed class TeamChannel {
        private int revision=-1;
        private float check,refresh;
        private Guid connection;
        private readonly HashSet<string> published=new HashSet<string>();
        private readonly Queue<string> queued=new Queue<string>();
        private void Reset(){
            published.Clear();queued.Clear();check=0;
        }
        private void Offer(string id){
            if(!string.IsNullOrEmpty(id) && id.Length<=100 && published.Add(id))
                queued.Enqueue(Convert.ToBase64String(Encoding.UTF8.GetBytes(id)));
        }
        internal string Send(SubscribedPlanet mark,Guid link,int limit){
            if(mark==null || mark.IndividualAchievements || link==Guid.Empty)return "";
            try{
                float now=Time.realtimeSinceStartup;
                if(revision!=mark.TeamRevision || connection!=link){
                    revision=mark.TeamRevision;connection=link;refresh=now+120;Reset();
                    return TeamPrefix+"?";
                }
                if(queued.Count==0 && now<check)return "";
                if(queued.Count==0){
                    if(now>=refresh){Reset();refresh=now+120;}
                    check=now+3;
                    var tracker=SaveGame.Instance.ColonyAchievementTracker;
                    if(tracker==null || tracker.achievements==null)return "";
                    foreach(var row in tracker.achievements)
                        if(row.Value!=null && row.Value.success && !row.Value.failed)Offer(row.Key);
                    if(mark.SharedAchievements!=null)foreach(var id in mark.SharedAchievements)Offer(id);
                }
                if(queued.Count==0)return "";
                var data=new StringBuilder(TeamPrefix);
                while(queued.Count>0){
                    if(queued.Peek().Length+TeamPrefix.Length+1>limit){queued.Dequeue();continue;}
                    if(data.Length+queued.Peek().Length+1>limit)break;
                    if(data.Length>TeamPrefix.Length)data.Append(',');
                    data.Append(queued.Dequeue());
                }
                return data.Length>TeamPrefix.Length?data.ToString():"";
            }catch(Exception e){Debug.LogWarning("[GT team] snapshot "+e.Message);return "";}
        }
        internal void Read(SubscribedPlanet mark,string text){
            if(mark==null || mark.IndividualAchievements || text.Length>2048)return;
            try{
                string payload=text.Substring(TeamPrefix.Length);
                if(payload=="?"){Reset();return;}
                var tracker=SaveGame.Instance.ColonyAchievementTracker;
                if(tracker==null || tracker.achievements==null)return;
                if(mark.SharedAchievements==null)mark.SharedAchievements=new List<string>();
                foreach(var token in payload.Split(',')){
                    if(token.Length==0 || token.Length>400)continue;
                    string id;
                    try{id=Encoding.UTF8.GetString(Convert.FromBase64String(token));}
                    catch(FormatException){continue;}
                    ColonyAchievementStatus state;
                    if(!tracker.achievements.TryGetValue(id,out state) || state==null ||
                        state.success && !state.failed || mark.SharedAchievements.Contains(id))continue;
                    var def=Db.Get().ColonyAchievements.TryGet(id);
                    if(def==null || def.Disabled || !Game.IsCorrectDlcActiveForCurrentSave(def))continue;
                    mark.SharedAchievements.Add(id);
                    var room=Chat;
                    if(room!=null)room.Add(0,def.Name,false).Seat=LocaleGT.T("团队成就");
                }
            }catch(Exception e){Debug.LogWarning("[GT team] display "+e.Message);}
        }
    }
    private sealed partial class FourSession {
        private readonly TeamChannel[] team={new TeamChannel(),new TeamChannel(),new TeamChannel(),new TeamChannel()};
    }
    [HarmonyPatch(typeof(RetiredColonyInfoScreen),"PopulateAchievementProgress")]
    private static class TeamWidgets {
        private static void Postfix(ColonyAchievementTracker tracker,Dictionary<string,GameObject> ___achievementEntries){
            if(SaveGame.Instance==null || tracker==null || tracker!=SaveGame.Instance.ColonyAchievementTracker)return;
            var mark=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            if(mark==null || mark.IndividualAchievements || mark.SharedAchievements==null || ___achievementEntries==null)return;
            foreach(string id in mark.SharedAchievements){
                try{
                    ColonyAchievementStatus state;GameObject item;
                    if(string.IsNullOrEmpty(id) || !tracker.achievements.TryGetValue(id,out state) ||
                        state==null || state.success && !state.failed ||
                        !___achievementEntries.TryGetValue(id,out item) || item==null)continue;
                    var widget=item.GetComponent<AchievementWidget>();
                    if(widget!=null)widget.SetAchievedNow();
                }catch(Exception e){Debug.LogWarning("[GT team] widget "+e.Message);}
            }
        }
    }
 }
 public sealed partial class SteamLobby {
    private void TeamRow368(SubscribedPlanet m){
        if(m==null)return;
        bool solo=m.IndividualAchievements;
        if(Hit(new Rect(16,199,174,36),solo?"成就 · 独立":"成就 · 互通",tile,light,15))NativeMod.ToggleAchievements368(m);
        Text(new Rect(195,197,330,40),solo?"不收发成就，保留已收到的记录。":"仅共享游戏内成就，Steam 成就仍独立。",muted,13,TextAnchor.MiddleCenter);
    }
 }
}
