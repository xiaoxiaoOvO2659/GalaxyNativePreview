using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Klei.CustomSettings;
using ProcGen;
using UnityEngine;

namespace GalaxyCoop.Native
{
    // Vanilla coordinates encode quality, story and mixing. Never transmit the
    // local save destination, the other player's carousel cursor or account data.
    internal static class GuestOptions
    {
        internal static string Code(){
            var parts=CustomGameSettings.ParseSettingCoordinate(CustomGameSettings.Instance.GetSettingsCoordinate());
            if(parts.Length!=6)throw new InvalidDataException("开局设置码无效");
            var settings=CustomGameSettings.Instance;
            return string.Join(".",parts.Skip(3).ToArray())+"."+
                (settings.GetCurrentQualitySetting(CustomGameSettingConfigs.SandboxMode).id=="Enabled"?"1":"0")+
                (settings.GetCurrentQualitySetting(CustomGameSettingConfigs.FastWorkersMode).id=="Enabled"?"1":"0");
        }
        internal static void Change(string value){
            var settings=CustomGameSettings.Instance;
            var codes=value.Split('.');
            if(codes.Length!=4 || codes[3].Length!=2 || codes[3].Any(c=>c!='0' && c!='1') || codes.Any(c=>c.Length==0 || c.Length>48 ||
                c.Any(ch=>!(ch>='0' && ch<='9' || ch>='A' && ch<='Z'))))
                throw new InvalidDataException("游戏设置码格式错误");
            var current=Code().Split('.');
            if(current[3][0]!=codes[3][0])settings.SetQualitySetting(CustomGameSettingConfigs.SandboxMode,codes[3][0]=='1'?"Enabled":"Disabled");
            if(current[3][1]!=codes[3][1])settings.SetQualitySetting(CustomGameSettingConfigs.FastWorkersMode,codes[3][1]=='1'?"Enabled":"Disabled");
            if(current[0]!=codes[0])settings.ParseAndApplySettingsCode(codes[0]);
            if(current[1]!=codes[1])settings.ParseAndApplyStoryTraitSettingsCode(codes[1]);
            if(current[2]!=codes[2])settings.ParseAndApplyMixingSettingsCode(codes[2]);
        }
    }

    internal sealed partial class OpeningGuest
    {
        internal static OpeningGuest Active;
        private NewGameFlow flow;
        private ColonyDestinationSelectScreen map;
        private MinionSelectScreen crew;
        private int loadedFrame,seen=-1;
        private string localCode,localSeed,worldKeys,assignedKey;
        private bool starting,leaving,initializing;
        internal bool LobbyPreview {get;private set;}
        internal bool WaitingInLobby {get{return view!=null && view.Phase==OpeningPhase.Waiting;}}
        internal bool PreviewConfirmed {get{return view!=null && view.GuestReady;}}
        internal void SetLobbyPreview(bool show){
            if(!NativeMod.FourGuest || starting || view==null || view.Phase!=OpeningPhase.Map || leaving)return;
            if(show){
                CloseMap();
                SteamLobby.Instance.ShowRoomMode(false);
            }
            LobbyPreview=show;
        }
        private static MinionSelectScreen checkout;
        internal bool Leaving {get{return leaving;}}
        internal static void CancelCheckout(){
            if(checkout==null)return;
            checkout=null;
            if(Game.Instance!=null && !Game.Instance.GameStarted()){
                LoadScreen.ForceStopGame();
                App.LoadScene("frontend");
            }
        }
        private bool rosterBlocked,localCards;
        internal string CrewHome391 {get{
            if(!starting || view==null)return null;
            var home=view.Rows.FirstOrDefault(r=>r.Key=="@home");
            return home==null?confirmedKey??assignedKey:home.Label;
        }}
        private string submitted;
        private readonly GuestCards cards=new GuestCards();
        internal bool Busy {get{return firstFailure!=0 || queued!=null || pending!=null && !reading;}}
        internal bool Locked {get{return Busy || view==null || view.GuestReady;}}
        internal static byte MenuMask {get{return Active!=null && Active.view!=null ? Active.view.Common : (byte)0;}}
        private OpeningRow Origin {get{return view.Rows.FirstOrDefault(r=>r.Key=="@origin");}}
        private static object Field(object target,string name){return AccessTools.Field(target.GetType(),name).GetValue(target);}
        private static object Call(object target,string name,params object[] args){return AccessTools.Method(target.GetType(),name).Invoke(target,args);}
        internal static bool TrackMap(ColonyDestinationSelectScreen screen){
            if(Active==null)return false;
            Active.map=screen;
            Active.loadedFrame=Time.frameCount;
            return true;
        }

        internal static bool FilterGallery(List<string> keys,Dictionary<string,string> worlds,
            Dictionary<string,ColonyDestinationAsteroidBeltData> data){
            var g=Active;
            if(g==null || g.starting || g.view.Phase!=OpeningPhase.Map)return false;
            var possible=new HashSet<string>(g.view.Rows.Where(r=>r.Slot==0 || r.Slot==2).Select(r=>r.Key));
            var allowed=SettingsCache.clusterLayouts.clusterCache.Values.Where(c=>possible.Contains(c.GetStartWorld()) &&
                MapContent.PublicPath(c.filePath) && (c.requiredDlcIds==null || c.requiredDlcIds.All(DlcManager.IsContentSubscribed)) &&
                (c.forbiddenDlcIds==null || !c.forbiddenDlcIds.Any(DlcManager.IsContentSubscribed)))
                .OrderBy(c=>c.menuOrder).GroupBy(c=>c.GetStartWorld()).Select(group=>group.First()).ToArray();
            if(allowed.Length==0)throw new InvalidDataException("没有可用的附加星，请房主更换星群");
            keys.Clear();worlds.Clear();data.Clear();
            foreach(var c in allowed){
                string key=c.filePath,id=c.GetStartWorld();
                keys.Add(key);worlds.Add(key,id);
                data.Add(key,new ColonyDestinationAsteroidBeltData(id,0,key));
            }
            return true;
        }

        private void EnterMap(){
            var menu=UnityEngine.Object.FindFirstObjectByType<MainMenu>();
            if(menu==null || Origin==null)return;
            flow=menu.GetComponent<NewGameFlow>();
            var screens=(List<NewGameFlowScreen>)Field(flow,"newGameFlowScreens");
            int index=screens.FindIndex(s=>s is ColonyDestinationSelectScreen);
            if(index<0)throw new InvalidDataException("未找到原版选星界面");
            Active=this;
            initializing=true;
            CustomGameSettings.Instance.SetSurvivalDefaults();
            DestinationSelectPanel.ChosenClusterCategorySetting=(int)SettingsCache.clusterLayouts.clusterCache[Origin.Label].clusterCategory;
            AccessTools.Field(typeof(NewGameFlow),"currentScreenIndex").SetValue(flow,index);
            Call(flow,"ActivateCurrentScreen");
            Debug.Log("[Galaxy UI] Guest opened vanilla destination screen");
        }

        [HarmonyPatch(typeof(ColonyDestinationAsteroidBeltData),"GetWorldTraits")]
        private static class Preview391 {
            private static bool Prefix(ColonyDestinationAsteroidBeltData __instance,ProcGen.World __0,ref List<WorldTrait> __result){
                var g=Active;
                if(g==null || g.starting || !NativeMod.FourGuest || g.view==null || g.view.Phase!=OpeningPhase.Map ||
                   __0==null || __instance.GetStartWorld!=__0)return true;
                var row=g.view.Rows.FirstOrDefault(r=>r.Slot==2 && r.Key==__0.filePath);
                int seed;
                if(row==null || !int.TryParse(row.Summary,out seed) || seed<=0)return true;
                __result=SettingsCache.GetRandomTraits(seed,__0).Select(id=>SettingsCache.GetCachedWorldTrait(id,true)).ToList();
                return false;
            }
        }
        [HarmonyPatch(typeof(ColonyDestinationSelectScreen),"ShuffleClicked")]
        private static class PersonalShuffle395 {
            private static bool Prefix(ColonyDestinationSelectScreen __instance){
                var g=Active;
                if(g==null || !NativeMod.FourGuest || g.map!=__instance || g.starting ||
                   g.view==null || g.view.Phase!=OpeningPhase.Map)return true;
                if(!g.initializing)g.Roll391();
                return false;
            }
        }
        private static string PreviewSeed395(){
            if(!NativeMod.FourGuest)return "";
            var settings=CustomGameSettings.Instance;
            var layout=settings.GetCurrentClusterLayout();
            int seed=settings.GetCurrentWorldgenSeed();
            if(seed<=0)return "";
            int pos=layout.worldPlacements.FindIndex(p=>p.world==layout.GetStartWorld());
            return "preview395/"+(seed+Math.Max(0,pos));
        }
        private void Roll391(){
            if(!Locked && map!=null && !starting && view.Phase==OpeningPhase.Map)
                Send(OpeningAction.ToggleWorld,CustomGameSettings.Instance.GetCurrentClusterLayout().GetStartWorld(),"roll391");
        }
        private void ApplyMap(bool generate){
            var o=Origin;
            if(o==null || map==null)return;
            var settings=CustomGameSettings.Instance;
            var panel=(DestinationSelectPanel)Field(map,"destinationMapPanel");
            string allowed=string.Join("|",view.Rows.Where(r=>r.Slot==0 || r.Slot==2).Select(r=>r.Key).ToArray());
            if(generate || worldKeys!=allowed){
                panel.UpdateDisplayedClusters();
                worldKeys=allowed;
            }
            var worlds=(Dictionary<string,string>)Field(panel,"clusterStartWorlds");
            string layout=settings.GetCurrentClusterLayout().filePath;
            var second=view.Rows.FirstOrDefault(r=>r.Slot==2);
            if(generate)layout=o.Label;
            else if((initializing || !worlds.ContainsKey(layout) || NativeMod.FourGuest && second!=null && second.Key!=assignedKey) && second!=null)
                layout=worlds.FirstOrDefault(e=>e.Value==second.Key).Key;
            if(!generate)assignedKey=second==null?null:second.Key;
            if(string.IsNullOrEmpty(layout) || !worlds.ContainsKey(layout))layout=panel.GetDefaultAsteroid();
            settings.SetQualitySetting(CustomGameSettingConfigs.ClusterLayout,layout,false);
            if(generate || initializing || !NativeMod.FourGuest)
                settings.SetQualitySetting(CustomGameSettingConfigs.WorldgenSeed,o.Detail);
            GuestOptions.Change(o.Summary);
            map.RefreshRowsAndDescriptions();
            ((NewGameSettingsPanel)Field(map,"newGameSettingsPanel")).Refresh();
            localCode=GuestOptions.Code();
            localSeed=settings.GetCurrentWorldgenSeed().ToString();
            initializing=false;
            seen=view.Revision;
        }
        internal void SyncFrontend(){
            if(view==null || leaving)return;
            if(LobbyPreview && view.Phase==OpeningPhase.Map)return;
            LobbyPreview=false;
            if(view.Phase==OpeningPhase.Waiting){CloseMap();return;}
            if(view.Phase==OpeningPhase.Playing)return;
            if(flow==null && !starting && Game.Instance==null){EnterMap();return;}
            if(!starting && map!=null && Time.frameCount>loadedFrame+1){
                if(view.Phase!=OpeningPhase.Map){
                    starting=true;
                    ApplyMap(true);
                    Debug.Log("[Galaxy UI] Preparing native guest character scene");
                    Call(map,"LaunchClicked");
                    return;
                }
                if(seen!=view.Revision || resetOptions){resetOptions=false;ApplyMap(false);}
                else if(!Busy){
                    var seed=CustomGameSettings.Instance.GetCurrentWorldgenSeed().ToString();
                    var code=GuestOptions.Code();
                    if(NativeMod.FourGuest && seed!=localSeed){
                        // Pasting a coordinate in the vanilla field must never rewrite the host cluster.
                        localSeed=seed;
                        if(!Locked)Send(OpeningAction.ToggleWorld,CustomGameSettings.Instance.GetCurrentClusterLayout().GetStartWorld(),PreviewSeed395());
                        else ApplyMap(false);
                    }else if(code!=localCode)Send(OpeningAction.Options,seed==localSeed?"":seed,code);
                    else if(seed!=localSeed)Send(OpeningAction.Seed,"",seed);
                }
                var launch=(KButton)Field(map,"launchButton");
                var mine=view.Rows.FirstOrDefault(r=>r.Slot==2);
                bool chosen=mine!=null && mine.Key==CustomGameSettings.Instance.GetCurrentClusterLayout().GetStartWorld();
                launch.GetComponentInChildren<LocText>().text=!chosen?"选为我的初始星":view.GuestReady?"取消确认":"确认星球和设置";
            }
            if(crew!=null && view.Phase==OpeningPhase.Crew && Time.frameCount>loadedFrame+3){
                var roster=OpeningCompatibility.Cards(crew);
                if(roster.Length!=StartingCrew.CrewSize || !cards.Matches(crew))localCards=true;
                if(view.GuestReady && !Busy && submitted!=null){
                    bool changed;
                    try{changed=submitted!=OpeningCompatibility.Pack(roster);}catch(Exception){changed=true;}
                    if(changed)Send(OpeningAction.Withdraw);
                }
                if(!OpeningCompatibility.Matches(crew,null)){
                    crew.SetProceedButtonActive(false,OpeningCompatibility.Mismatch);
                    if(view.GuestReady && !Busy)Send(OpeningAction.Withdraw);
                    rosterBlocked=true;
                    return;
                }
                if(localCards){
                    rosterBlocked=false;
                    crew.SetProceedButtonActive(roster.All(c=>c.Stats!=null));
                    ((KButton)Field(crew,"proceedButton")).GetComponentInChildren<LocText>().text=view.GuestReady?"取消确认":"确认 "+roster.Length+" 人";
                    return;
                }
                bool ready=cards.Ready && !rosterBlocked;
                rosterBlocked=false;
                cards.Apply(crew,view);
                if(ready!=cards.Ready)crew.SetProceedButtonActive(cards.Ready);
                ((KButton)Field(crew,"proceedButton")).GetComponentInChildren<LocText>().text=view.GuestReady?"取消确认":"确认我的名单";
            }
        }

        // Browsing another asteroid must not leave an already accepted
        // planet hidden behind a different vanilla selection.
        [HarmonyPatch(typeof(ColonyDestinationSelectScreen),"OnAsteroidClicked")]
        private static class ConfirmedSelection {
            private static bool Prefix(ColonyDestinationSelectScreen __instance){
                var g=Active;
                if(!NativeMod.FourGuest || g==null || g.map!=__instance || g.initializing || g.starting ||
                    g.view==null || g.view.Phase!=OpeningPhase.Map || !g.view.GuestReady)return true;
                g.error="已确认 "+g.confirmedLabel+"，请先取消确认再更换初始星。";
                return false;
            }
        }
        internal static bool MapProceed(ColonyDestinationSelectScreen screen){
            var g=Active;
            if(g==null || g.map!=screen || g.starting)return false;
            if(!g.Busy && !g.initializing && g.view.Phase==OpeningPhase.Map && !g.resetOptions && g.seen==g.view.Revision){
                if(g.localCode!=GuestOptions.Code() || g.localSeed!=CustomGameSettings.Instance.GetCurrentWorldgenSeed().ToString())return true;
                var id=CustomGameSettings.Instance.GetCurrentClusterLayout().GetStartWorld();
                if(g.view.GuestReady)g.Send(OpeningAction.Withdraw);
                else if(!g.view.Rows.Any(r=>r.Slot==2 && r.Key==id))g.Send(OpeningAction.ToggleWorld,id,PreviewSeed395());
                else g.Send(OpeningAction.Ready);
            }
            return true;
        }
        internal static bool GuestProceed(){
            var g=Active;
            if(checkout!=null)return true;
            if(g==null || !g.starting)return false;
            if(NativeMod.FourGuest && g.crew!=null && g.view.Phase==OpeningPhase.Crew){
                if(g.Busy)return true;
                if(g.view.GuestReady){g.Send(OpeningAction.Withdraw);return true;}
                if(!g.localCards && !g.cards.Ready)return true;
                try{
                    var list=OpeningCompatibility.Cards(g.crew);
                    foreach(var c in list)c.ForceStopEditingTitle();
                    g.submitted=OpeningCompatibility.Pack(list);
                    g.Send(OpeningAction.Ready,"roster",g.submitted);
                }catch(Exception e){g.error=e.GetBaseException().Message;}
                return true;
            }
            if(g.crew!=null && g.view.Phase==OpeningPhase.Crew && !g.Busy && g.cards.Ready && g.cards.Matches(g.crew)){
                g.cards.FinishEditing();
                if(!g.Busy)g.Send(g.view.GuestReady?OpeningAction.Withdraw:OpeningAction.Ready);
            }
            return true;
        }
        internal static void TrackCrew(MinionSelectScreen screen){
            if(Active==null || !Active.starting)return;
            Active.crew=screen;
            screen.SetProceedButtonActive(false,"正在同步房主的候选人");
            Active.loadedFrame=Time.frameCount;
            screen.backButton.ClearOnClick();
            screen.backButton.onClick+=()=>{if(Active!=null)Active.leaving=true;};
            Debug.Log("[Galaxy UI] Guest opened vanilla minion selection");
        }
        internal bool EditCard(CharacterContainer card,OpeningAction action,string value=""){
            if(localCards)return false;
            int index=cards.Index(card);
            if(index<0)return false;
            if(!Locked){
                Send(action,"1:"+index,value);
                // The stock dropdown updates its icon before calling Reshuffle.
                // The queued request blocks that second roll.
                if(action==OpeningAction.Focus || action==OpeningAction.Model)return false;
            }
            return true;
        }
        internal bool AllCards(){
            if(crew==null || localCards)return false;
            if(!Locked)Send(OpeningAction.RerollAll);
            return true;
        }

        // Browsing the guest carousel must not reshuffle the shared seed.
        [HarmonyPatch(typeof(ColonyDestinationSelectScreen),"OnAsteroidClicked")]
        private static class GuestCarousel{
            private static bool Prefix(ColonyDestinationSelectScreen __instance,ColonyDestinationAsteroidBeltData __0){
                if(Active==null || Active.map!=__instance || Active.starting)return true;
                ((NewGameSettingsPanel)Field(__instance,"newGameSettingsPanel")).SetSetting(CustomGameSettingConfigs.ClusterLayout,__0.beltPath);
                return false;
            }
        }
        [HarmonyPatch(typeof(ColonyDestinationSelectScreen),"BackClicked")]
        private static class GuestBack{
            private static bool Prefix(ColonyDestinationSelectScreen __instance){
                if(NativeMod.FourHost && NativeMod.Opening!=null && NativeMod.Opening.EditingMap){
                    StartMap.ReturnToLobby();
                    return false;
                }
                if(Active==null || Active.map!=__instance)return true;
                if(NativeMod.FourGuest){Active.SetLobbyPreview(true);return false;}
                Active.leaving=true;return false;
            }
        }
        private void CloseMap(){
            if(map!=null && flow!=null)Call(flow,"ClearCurrentScreen");
            flow=null;map=null;
            initializing=false;seen=-1;
            if(Active==this)Active=null;
        }
        internal void Release(bool joining){
            if(Active!=this)return;
            if(joining && crew!=null){
                checkout=crew;
                crew.SetProceedButtonActive(false,"正在接收房主的开局存档");
                crew.backButton.ClearOnClick();
                ((KButton)Field(crew,"proceedButton")).GetComponentInChildren<LocText>().text="正在进入殖民地";
            }
            CloseMap();
            if(!joining && starting && Game.Instance!=null && !Game.Instance.GameStarted()){
                LoadScreen.ForceStopGame();
                App.LoadScene("frontend");
            }
        }
        internal void Draw(){
            StartMap.Bounds=default(Rect);
            var chosen=view==null?null:view.Rows.FirstOrDefault(r=>r.Slot==2);
            string state=view==null?"正在连接房主":view.Phase==OpeningPhase.Waiting?(NativeMod.FourGuest?"已加入房间，等待房主开始新游戏或读取存档":"等待房主选择星群"):
                view.Phase==OpeningPhase.Map?"房主："+(view.Rows.FirstOrDefault(r=>r.Slot==1)??new OpeningRow()).Label+
                    (view.HostReady?" 已确认":" 待确认")+"   ·   我："+(chosen==null?"请选择初始星":chosen.Label+(view.GuestReady?" 已确认":" 待确认")):
                crew==null?"正在准备原版选人界面":view.GuestReady?"已确认名单，等待房主出发":"请选择自己的复制人";
            if(view!=null && view.Phase==OpeningPhase.Crew && !string.IsNullOrEmpty(confirmedLabel))
                state="我的初始星  "+confirmedLabel+"   ·   "+state;
            if(view!=null && view.Rows.Count(r=>r.Key.StartsWith("@progress/"))>=2 &&
                ((view.Phase==OpeningPhase.Map && chosen!=null) || (view.Phase==OpeningPhase.Crew && crew!=null)))state=null;
            if(rosterBlocked && crew!=null)state=OpeningCompatibility.Mismatch;
            bool map=view!=null && view.Phase==OpeningPhase.Map;
            if(view!=null && view.Phase==OpeningPhase.Waiting)state+="    ·    "+NativeMod.GuestDelay;
            var area=StartMap.SetupHeader(map,map?"01   选择星球":view!=null && view.Phase==OpeningPhase.Crew?"02   选择复制人":"联机大厅",error??state,
                view==null?null:view.Rows.Where(r=>r.Key.StartsWith("@progress/")).ToArray());
            if(area.width<=0)return;
            if(view!=null && view.Phase==OpeningPhase.Map){
                var range=view.Rows.FirstOrDefault(r=>r.Key=="@distance");
                if(range!=null){
                    var enabled=GUI.enabled;GUI.enabled=enabled && !Busy;
                    StartMap.SideRange(area,int.Parse(range.Label),int.Parse(range.Detail),range.Slot,
                        (a,b)=>Send(OpeningAction.Distance,a.ToString(),b.ToString()));
                    GUI.enabled=enabled && !Locked;
                    if(NativeMod.FourGuest && GUI.Button(StartMap.SideButton(area,false),LocaleGT.T("随机特质")))Roll391();
                    GUI.enabled=enabled;
                }
            }
            if(crew!=null && view!=null && view.Phase==OpeningPhase.Crew &&
                GUI.Button(StartMap.SideButton(area,false),LocaleGT.T(view.GuestReady?"取消确认":"确认名单")))GuestProceed();
            if(map && NativeMod.FourGuest){
                if(GUI.Button(StartMap.SideButton(area,true),LocaleGT.T("返回房间")))SetLobbyPreview(true);
            }else if(GUI.Button(StartMap.SideButton(area,true),LocaleGT.T("离开房间")))leaving=true;
        }
    }
}
