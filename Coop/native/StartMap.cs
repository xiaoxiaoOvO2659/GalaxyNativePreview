using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using Klei.CustomSettings;
using ProcGen;
using ProcGenGame;
using UnityEngine;
using Cluster=ProcGenGame.Cluster;

namespace GalaxyCoop.Native
{
    internal static partial class StartMap
    {
        private sealed class Plan
        {
            internal string Id, Extra;
            internal string[] More;
            internal int ReserveCount;
            internal int[] TraitSeeds391;
            internal int[] Links;
            internal int Min, Max, Count, Seed; internal System.Numerics.BigInteger WarpSeats;
        }
        private static Plan plan;
        [HarmonyPatch(typeof(SaveLoader),"set_GameInfo")]
        private static class IncludeStarts130 {
            private static void Prefix(SaveGame.GameInfo __0){
                if(plan!=null && __0.clusterId==plan.Id && NativeMod.FourHost)
                    MapContent.IncludeWorlds130(__0.dlcIds,plan.More,null);
            }
        }
        private static readonly int[] traitSeeds391=new int[OpeningProtocol.SeatCapacity-1];
        [ThreadStatic] private static Plan generating391;
        [HarmonyPatch(typeof(Cluster),"InitializeWorlds")]
        private static class Scope391 {
            private static void Prefix(Cluster __instance,out Plan __state){
                __state=generating391;
                var p=plan;
                generating391=p!=null && p.Id==__instance.Id && p.TraitSeeds391!=null?p:null;
            }
            private static void Finalizer(Plan __state){generating391=__state;}
        }
        [HarmonyPatch(typeof(SettingsCache),"GetRandomTraits")]
        private static class PersonalRoll391 {
            private static void Prefix(ref int __0,ProcGen.World __1){
                var p=generating391;
                if(p==null || __1==null)return;
                int slot=__0-p.Seed-p.Count;
                if(slot>=0 && slot<p.TraitSeeds391.Length && p.TraitSeeds391[slot]>0 && p.More[slot]==__1.filePath){
                    __0=p.TraitSeeds391[slot];
                    Debug.Log("[Galaxy Map] trait roll P"+(slot+2)+" seed="+__0);
                }
            }
        }
        private static readonly List<string> reserves=new List<string>();
        private static int reservePick;
        internal static int[] ResolveLinks(int[] ids){return plan.Links.Select(i=>ids[i]).ToArray();}
        internal static IEnumerable<WorldGen> Reserves(Cluster c){
            if(ExtraWorld(c)==null || plan.ReserveCount==0)return Enumerable.Empty<WorldGen>();
            return c.worlds.Skip(c.worlds.Count-plan.ReserveCount);
        }
        internal static void EndGeneration(){plan=null;solo=false;}
        private static ColonyDestinationSelectScreen screen;
        private static string extra, error,checkedLayout,checkedOptions;
        private static int low, high;
        private static bool refreshRoom;

        internal static void AttachRoom(OpeningHost room)
        {
            if (screen == null || plan != null) return;
            ResetPicker();
            expanded = true;
            room.ShowMap(screen);
        }
        internal static void DetachRoom()
        {
            if (screen != null && plan == null) ResetPicker();
        }
        private static void ResetPicker()
        {
            Array.Clear(traitSeeds391,0,traitSeeds391.Length);setupTab391=0;
            reserves.Clear();reserveMenu394=false;reserveScroll394=choiceScroll394=Vector2.zero;edgeOrder=null;edgePage=0;reservePick=0;pairs374=false;pairScroll374=progressScroll=Vector2.zero;warpOne=0;warpTwo=1;extra = error = checkedLayout = checkedOptions = null;Array.Clear(picks,0,picks.Length);
            displayedRevision = 0;
            low = 3; high = 6;
            solo = expanded = false;
            scroll = Vector2.zero;
            refreshRoom = true;
        }
        internal static void RoomAgreed() { refreshRoom = true; }
        internal static void RefreshRoom()
        {
            if (!refreshRoom || screen == null || plan != null || !screen.gameObject.activeInHierarchy) return;
            var panel=(DestinationSelectPanel)AccessTools.Field(screen.GetType(),"destinationMapPanel").GetValue(screen);
            if (panel == null) return;
            refreshRoom = false;
            if (NativeMod.Opening != null && NativeMod.Opening.EditingMap) Defaults();
            panel.UpdateDisplayedClusters();
            screen.RefreshRowsAndDescriptions();
        }
        private static bool expanded, solo;
        private static Vector2 scroll;
        private static ClusterLayout Layout { get {return CustomGameSettings.Instance.GetCurrentClusterLayout();} }
        private static int Limit(ClusterLayout layout){
            return layout.numRings-1+Math.Min(layout.numRings-1,layout.worldPlacements[layout.startWorldIndex].allowedRings.max);
        }
        private static bool Allowed(ClusterLayout layout)
        {
            return layout!=null && layout.worldPlacements!=null && layout.startWorldIndex>=0 &&
                layout.startWorldIndex<layout.worldPlacements.Count && layout.numRings>=4 &&
                (layout.requiredDlcIds==null || layout.requiredDlcIds.All(DlcManager.IsContentSubscribed)) &&
                (layout.forbiddenDlcIds==null || !layout.forbiddenDlcIds.Any(DlcManager.IsContentSubscribed)) &&
                MapContent.PublicPath(layout.filePath) && MapContent.PublicPath(layout.GetStartWorld());
        }
        // The vanilla carousel builds its own copies from the full installed cache.
        // Remove private DLC from these UI collections, never from SettingsCache.
        [HarmonyPatch(typeof(DestinationSelectPanel),"UpdateDisplayedClusters")]
        private static class SharedPrimary
        {
            private static void Postfix(List<string> ___clusterKeys,Dictionary<string,string> ___clusterStartWorlds,
                Dictionary<string,ColonyDestinationAsteroidBeltData> ___asteroidData){
                if(OpeningGuest.FilterGallery(___clusterKeys,___clusterStartWorlds,___asteroidData))return;
                if(NativeMod.Opening==null || !NativeMod.Opening.Selecting)return;
                var hidden=___clusterKeys.Where(k=>!Allowed(SettingsCache.clusterLayouts.clusterCache[k]) ||
                    (!NativeMod.FourHost && extra!=null && ___clusterStartWorlds[k]==extra)).ToArray();
                foreach(string k in hidden){
                    ___clusterKeys.Remove(k);___clusterStartWorlds.Remove(k);___asteroidData.Remove(k);
                }
            }
        }
        private static List<OpeningRow> Choices(ClusterLayout layout)
        {
            var taken=new HashSet<string>(layout.worldPlacements.Select(w=>w.world));
            var rows=new List<OpeningRow>();
            var enabled=CustomGameSettings.Instance.GetCurrentDlcMixingIds();
            foreach(var id in SettingsCache.clusterLayouts.clusterCache.Values.Where(Allowed)
                .Where(c=>c.clusterCategory==ClusterLayout.ClusterCategory.SpacedOutStyle ||
                    c.clusterCategory==ClusterLayout.ClusterCategory.SpacedOutVanillaStyle || c==layout)
                .Select(c=>c.GetStartWorld()).Distinct().OrderBy(k=>k,StringComparer.Ordinal)){
                if(!NativeMod.FourHost && id!=layout.GetStartWorld() && id.StartsWith("dlc",StringComparison.OrdinalIgnoreCase) && !enabled.Any(pack=>id.StartsWith(pack.Replace("_ID","")+"::",StringComparison.OrdinalIgnoreCase)))continue;
                if(!MapContent.PublicPath(id) || (!NativeMod.FourHost && taken.Contains(id) && id!=layout.GetStartWorld()))continue;
                var world=SettingsCache.worlds.GetWorldData(id);
                if(world==null || string.IsNullOrEmpty(world.startingBaseTemplate))continue;
                bool primary=id==layout.GetStartWorld();
                string label=Strings.Get(world.name).ToString();
                // The host's selection is a seat, not a reservation of this
                // template. Keep the real world key available to every guest.
                if(primary && NativeMod.FourHost)
                    rows.Add(new OpeningRow{Key="@primary",Label=label,Detail=id,Slot=1});
                rows.Add(new OpeningRow{Key=id,Label=label,Detail="Starter",Slot=primary && !NativeMod.FourHost?1:0});
            }
            if(NativeMod.Opening==null && !rows.Any(r=>r.Slot==0 && r.Key==extra)){
                var first=rows.FirstOrDefault(r=>r.Slot==0 && r.Key=="expansion1::worlds/ForestMoonlet")??rows.FirstOrDefault(r=>r.Slot==0);
                extra=first==null?null:first.Key;
            }
            foreach(var row in rows)if(row.Slot==0 && row.Key==extra)row.Slot=2;
            return rows;
        }
        [HarmonyPatch(typeof(ColonyDestinationSelectScreen),"OnSpawn")]
        private static class Begin
        {
            private static void Postfix(ColonyDestinationSelectScreen __instance){
                if(OpeningGuest.TrackMap(__instance))return;
                screen=__instance; plan=null;ResetPicker();refreshRoom=false;
                expanded=NativeMod.Opening!=null;solo=false;
                if(expanded){Defaults();NativeMod.Opening.ShowMap(screen);}
            }
        }
        private static void Defaults(){
            var settings=CustomGameSettings.Instance;
            foreach(var story in settings.StorySettings.Values.ToArray())settings.SetStorySetting(story,false);
            settings.SetQualitySetting(CustomGameSettingConfigs.Teleporters,NativeMod.FourHost && NativeMod.RoomSize>=4?"Enabled":"Disabled");
        }
        [HarmonyPatch(typeof(ColonyDestinationSelectScreen),"OnCleanUp")]
        private static class Close
        {
            private static void Prefix(ColonyDestinationSelectScreen __instance){
                if(screen!=__instance)return;
                if(NativeMod.Opening!=null)NativeMod.Opening.CloseMap(screen);
                screen=null;
                refreshRoom=false;
            }
        }
        internal static string ReadMap(KScreen current,OpeningSnapshot view){
            if(current!=screen || !Allowed(Layout))throw new InvalidDataException("请在原版列表选择双方共有的星群");
            var layout=Layout;
            // Vanilla strips the starting DLC from the mixing list on LaunchClicked.
            // Publish that same coordinate before votes, so launch cannot undo them.
            string options=GuestOptions.Code();
            if(NativeMod.FourHost && (checkedLayout!=layout.filePath || checkedOptions!=options)){
                CustomGameSettings.Instance.RemoveInvalidMixingSettings();
                options=GuestOptions.Code();
                checkedLayout=layout.filePath;checkedOptions=options;
            }
            low=Math.Min(low,Limit(layout));high=Math.Min(high,Limit(layout));
            var rows=Choices(layout);
            view.Seed=CustomGameSettings.Instance.GetCurrentWorldgenSeed().ToString();
            rows.Add(new OpeningRow{Key="@distance",Label=low.ToString(),Detail=high.ToString(),Slot=Limit(layout)});
            rows.Add(new OpeningRow{Key="@origin",Slot=-3,Label=layout.filePath,Detail=view.Seed,Summary=options});
            view.Rows=rows.ToArray();
            return layout.filePath+"|"+view.Seed+"|"+options;
        }
        internal static void SetDistance(int a,int b){
            if(a<3 || b<a || b>Limit(Layout))throw new InvalidDataException("星球距离至少 3 格，最大值不能小于最小值");
            low=a;high=b;error=null;
        }
        internal static void RequirePair(OpeningSnapshot view){
            var a=view.Rows.FirstOrDefault(r=>r.Slot==1);
            var b=view.Rows.FirstOrDefault(r=>r.Slot==2);
            if(a==null || b==null)throw new InvalidDataException("请选择初始星");
        }
        internal static void EditMap(KScreen current,OpeningEdit edit,int guest=1){
            if(current!=screen || !Allowed(Layout))throw new InvalidDataException("当前星群不可用");
            int a,b;
            if(edit.Action==OpeningAction.Options){
                // Pasting a vanilla coordinate can change the seed and rules together.
                if(edit.Key!="" && (!int.TryParse(edit.Key,out a) || a<=0 || a>=int.MaxValue-100 || Layout.fixedCoordinate>=0))
                    throw new InvalidDataException("当前星群无法使用这个种子");
                GuestOptions.Change(edit.Value);
                if(!NativeMod.FourHost && edit.Key!="")CustomGameSettings.Instance.SetQualitySetting(CustomGameSettingConfigs.WorldgenSeed,edit.Key);
            }
            else if(edit.Action==OpeningAction.Seed && NativeMod.FourHost){
                if(picks[guest-1]!=null && int.TryParse(edit.Value,out a) && a>0)traitSeeds391[guest-1]=a;
                return;
            }
            else if(edit.Action==OpeningAction.Seed && int.TryParse(edit.Value,out a) && a>0 && a<int.MaxValue-100 && Layout.fixedCoordinate<0)
                CustomGameSettings.Instance.SetQualitySetting(CustomGameSettingConfigs.WorldgenSeed,a.ToString());
            else if(edit.Action==OpeningAction.Distance && int.TryParse(edit.Key,out a) && int.TryParse(edit.Value,out b) &&
                a>=3 && b>=a && b<=Limit(Layout))SetDistance(a,b);
            else if(edit.Action==OpeningAction.ToggleWorld){
                if(!Choices(Layout).Any(r=>r.Key==edit.Key && (r.Slot==0 || r.Slot==2)))
                    throw new InvalidDataException("请在原版列表选择双方共有的星群");
                if(NativeMod.FourHost){
                    if(edit.Value=="roll391"){
                        var world=SettingsCache.worlds.GetWorldData(edit.Key);
                        if(world.disableWorldTraits || world.worldTraitRules==null)throw new InvalidDataException(LocaleGT.T("此星球不支持随机特质"));
                        int originalSeed=traitSeeds391[guest-1],rolled=0;
                        if(originalSeed==0 || picks[guest-1]!=edit.Key)originalSeed=CustomGameSettings.Instance.GetCurrentWorldgenSeed()+Layout.worldPlacements.Count+guest-1;
                        var before=SettingsCache.GetRandomTraits(originalSeed,world);
                        var rng=new System.Random();
                        for(int attempt=0;attempt<16;attempt++){
                            int seed=rng.Next(1,int.MaxValue-1000);
                            if(new System.Collections.Generic.HashSet<string>(before).SetEquals(SettingsCache.GetRandomTraits(seed,world)))continue;
                            rolled=seed;break;
                        }
                        if(rolled==0)throw new InvalidDataException(LocaleGT.T("本次没有不同的特质组合"));
                        traitSeeds391[guest-1]=rolled;
                    }else if(edit.Value.StartsWith("preview395/",StringComparison.Ordinal) &&
                        int.TryParse(edit.Value.Substring(11),out a) && a>0){
                        traitSeeds391[guest-1]=a;
                    }else if(picks[guest-1]!=edit.Key || traitSeeds391[guest-1]==0){
                        // Freeze the first selection too, including older guests without a preview seed.
                        traitSeeds391[guest-1]=CustomGameSettings.Instance.GetCurrentWorldgenSeed()+Layout.worldPlacements.Count+guest-1;
                    }
                    picks[guest-1]=edit.Key;extra=picks[0];
                    // The host carousel no longer depends on guest picks.
                    error=null;return;
                }
                extra=edit.Key;
                var panel=(DestinationSelectPanel)AccessTools.Field(screen.GetType(),"destinationMapPanel").GetValue(screen);
                panel.UpdateDisplayedClusters();
                screen.RefreshRowsAndDescriptions();
            }
            else throw new InvalidDataException(edit.Action==OpeningAction.Seed?"当前星群无法使用这个种子":
                edit.Action==OpeningAction.Distance?"星球距离至少 3 格，最大值不能小于最小值":"开局设置码无效");
            error=null;
        }
        internal static Rect Bounds,HeaderBounds;
        private static Vector2? headerPos,sidePos;
        private static Vector2 mouseStart;
        internal static Rect FloatPanel(Rect rect,ref Vector2? saved,int key,float grip){
            if(saved.HasValue)rect.position=saved.Value;
            int id=GUIUtility.GetControlID(key,FocusType.Passive);
            var ev=Event.current;
            var handle=new Rect(rect.x,rect.y,grip,Mathf.Min(48,rect.height));
            if(ev.type==EventType.MouseDown && handle.Contains(ev.mousePosition) && ev.button==0){
                GUIUtility.hotControl=id;
                mouseStart=ev.mousePosition-rect.position;
                ev.Use();
            }else if(GUIUtility.hotControl==id){
                if(ev.type==EventType.MouseDrag){
                    rect.position=ev.mousePosition-mouseStart;
                    saved=rect.position;ev.Use();
                }else if(ev.type==EventType.MouseUp){
                    GUIUtility.hotControl=0;ev.Use();
                }
            }
            rect.x=Mathf.Clamp(rect.x,4,Mathf.Max(4,Screen.width-rect.width-4));
            rect.y=Mathf.Clamp(rect.y,4,Mathf.Max(4,Screen.height-rect.height-4));
            return rect;
        }
        // Keep multiplayer controls in the margin. Narrow windows start
        // collapsed. Only the visible strip intercepts vanilla mouse input.
        private static bool? setupExpanded;
        internal static void ToggleSetup396(){setupExpanded=!(setupExpanded??true);}
        private static bool wasMap;
        private static Vector2? crewPos;
        internal static Rect SetupHeader(bool map,string title,string status,OpeningRow[] rows=null,bool backToRoom=false){
            bool show=rows!=null && rows.Length>=2 && rows.Length<=OpeningProtocol.SeatCapacity;
            float margin=(Screen.width-Screen.height*(map?1f:1.06f))*.5f;
            float width=Mathf.Clamp(margin-14,194,266);
            float list=show?26+46*Math.Min(4,rows.Length):0;
            float backHeight=backToRoom && map?35:0;
            float controls=map?(NativeMod.FourHost?188:103):36;
            if(map && NativeMod.FourHost && setupTab391==2)controls=Mathf.Clamp(Screen.height-list-114-backHeight,188,350);
            if(show && !map && status!=null && status.StartsWith("独立选人    ",StringComparison.Ordinal))status=null;
            float height=42+list+controls+backHeight+(string.IsNullOrEmpty(status)?4:55);
            if(!setupExpanded.HasValue || wasMap!=map){
                setupExpanded=margin>=width+8 && Screen.height>=height+8;
                wasMap=map;
            }
            bool open=setupExpanded.Value;
            var area=new Rect(Screen.width-(open?width:132)-7,Mathf.Clamp((Screen.height-height)*.45f,8,132),
                open?width:132,open?height:34);
            if(map)area=FloatPanel(area,ref headerPos,724031,area.width-38);
            else area=FloatPanel(area,ref crewPos,724033,area.width-38);
            HeaderBounds=area;
            Backdrop(area);
            PanelFill(new Rect(area.x,area.y,area.width,34),new Color(.54f,.25f,.38f));
            var font=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,fontSize=14,
                fontStyle=FontStyle.Bold,richText=false,clipping=TextClipping.Clip,wordWrap=false};
            font.normal.textColor=Color.white;
            string caption=open?(show && rows.Length>=5?LocaleGT.T("多人 · 实验性"):LocaleGT.T(title)):LocaleGT.T("联机")+(show?"  "+rows.Count(ReadyRow)+"/"+rows.Length:"");
            GUI.Label(new Rect(area.x+6,area.y,area.width-44,34),new GUIContent(caption,LocaleGT.T("拖动调整位置")),font);
            if(GUI.Button(new Rect(area.xMax-33,area.y+3,29,28),open?"−":"+"))setupExpanded=!open;
            if(!open)return default(Rect);
            if(show)DrawProgress(new Rect(area.x+8,area.y+34,width-16,list),rows);
            var body=new Rect(area.x+8,area.y+38+list,width-16,controls);
            font.fontStyle=FontStyle.Normal;font.fontSize=12;font.wordWrap=true;
            font.normal.textColor=new Color(.86f,.88f,.93f);
            if(!string.IsNullOrEmpty(status))GUI.Label(new Rect(body.x,body.yMax+backHeight,body.width,54),LocaleGT.T(status??""),font);
            return body;
        }
        internal static Rect SideButton(Rect area,bool second){
            float w=(area.width-4)*.5f;
            return new Rect(area.x+(second?w+4:0),area.yMax-34,w,31);
        }
        internal static void SideRange(Rect area,int min,int max,int cap,Action<int,int> set){
            for(int i=0;i<2;i++){
                float y=area.y+31*i;
                GUI.Label(new Rect(area.x,y,area.width-62,27),LocaleGT.T(i==0?"最小间距":"最大间距")+"  "+(i==0?min:max));
                if(GUI.Button(new Rect(area.xMax-60,y,28,26),"−")){
                    if(i==0 && min>3)set(min-1,max);
                    if(i==1 && max>min)set(min,max-1);
                }
                if(GUI.Button(new Rect(area.xMax-29,y,28,26),"+")){
                    if(i==0 && min<max)set(min+1,max);
                    if(i==1 && max<cap)set(min,max+1);
                }
            }
        }
        // Leave the existing MainMenu and lobby running. Reloading the frontend
        // would invoke MenuStart, which explicitly closes the previous room.
        internal static void ReturnToLobby(){
            var room=NativeMod.Opening;
            if(!NativeMod.FourHost || room==null || !room.CanReturnToLobby || plan!=null ||
               Game.Instance!=null || SteamLobby.Instance==null)return;
            try{
                var menu=UnityEngine.Object.FindFirstObjectByType<MainMenu>();
                var flow=menu.GetComponent<NewGameFlow>();
                if(screen!=null){
                    var panel=AccessTools.Field(typeof(ColonyDestinationSelectScreen),"newGameSettingsPanel").GetValue(screen) as NewGameSettingsPanel;
                    if(panel!=null)panel.Cancel();
                }
                AccessTools.DeclaredMethod(typeof(NewGameFlow),"ClearCurrentScreen").Invoke(flow,null);
                screen=null;ResetPicker();refreshRoom=false;
                NativeMod.ReopenInvitations();
            }catch(Exception e){
                error=LocaleGT.T("返回房间失败")+" · "+e.GetBaseException().Message;
                Debug.LogWarning("[Galaxy Setup] "+error);
            }
        }
        internal static void HostHeader(bool map,string status){
            var room=NativeMod.Opening;
            var rows=room.Progress();
            bool back=room.CanReturnToLobby && Game.Instance==null && plan==null;
            bool edit=map && screen!=null && screen.gameObject.activeInHierarchy && Layout!=null && plan==null;
            if(edit)status=error??(!Allowed(Layout)?"请先选择双方共有的原版星群":
                room.AllGuestsReady()?"队友已确认，点击原版开始游戏即可确认并生成星图":"等待队友确认，房主可直接点击原版开始游戏");
            var area=SetupHeader(map,map?"01   选择星球":back?"联机大厅":"02   选择复制人",status,rows,back);
            if(area.width<=0)return;
            if(back && GUI.Button(new Rect(area.x,area.yMax-(map?0:31),area.width,31),LocaleGT.T("返回房间"))){
                ReturnToLobby();
                return;
            }
            if(!map && !back && rows!=null && GUI.Button(SideButton(area,false),LocaleGT.T(ReadyRow(rows[0])?"取消确认":"确认名单")))
                room.ToggleHostCrew();
            if(!map && room.CanShowDepart && GUI.Button(SideButton(area,true),LocaleGT.T("出发")))room.DepartFromHeader();
            if(edit && Allowed(Layout)){
                DrawFour(room,area);
            }
        }
        internal static void Backdrop(Rect r){
            var old=GUI.color;
            GUI.color=new Color(.105f,.113f,.164f,.99f);
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=old;
        }
        internal static void Draw(){
            Bounds=HeaderBounds=default(Rect);
            if(NativeMod.FourHost || screen==null || !screen.gameObject.activeInHierarchy || plan!=null)return;
            bool paired=NativeMod.Opening!=null;
            float left=Screen.width>=1920?22:Screen.width-400;
            float top=124,width=380;
            float height=Math.Min(paired?288:452,Screen.height-top-56);
            Bounds=new Rect(left,top,width,expanded?height+38:36);
            Bounds=FloatPanel(Bounds,ref sidePos,724032,48);
            left=Bounds.x;top=Bounds.y;
            Backdrop(Bounds);
            GUI.Label(new Rect(left+4,top+7,44,26),LocaleGT.T("拖动"));
            if(GUI.Button(new Rect(left+48,top,width-48,36),expanded?LocaleGT.T("双星开局    ·    收起设置"):LocaleGT.T("双星开局设置  ·  ")+(paired||solo?low+" – "+high+LocaleGT.T(" 格"):LocaleGT.T("单星"))))expanded=!expanded;
            if(!expanded)return;
            GUILayout.BeginArea(new Rect(left+10,top+38,width-20,height-8));
            if(!paired && GUILayout.Button(solo?LocaleGT.T("切换为原版单星"):LocaleGT.T("启用双星开局"))){solo=!solo;if(solo)Defaults();}
            if(paired || solo){
                if(!Allowed(Layout))GUILayout.Label(LocaleGT.T("请先选择双方共有的原版星群"));
                else if(paired && !NativeMod.Opening.EditingMap)GUILayout.Label(LocaleGT.T("等待好友加入并确认共有 DLC…"));
                else if(paired)DrawShared(NativeMod.Opening);
                else{
                    var view=new OpeningSnapshot();
                    ReadMap(screen,view);
                    var main=view.Rows.FirstOrDefault(r=>r.Slot==1);
                    GUILayout.Label(LocaleGT.T("主星  ·  ")+(main==null?Layout.GetStartWorld():main.Label)+LocaleGT.T("    在原版列表切换"));
                    DistanceControls(low,high,Limit(Layout),SetDistance);
                    var selected=view.Rows.FirstOrDefault(r=>r.Slot==2);
                    GUILayout.Label(LocaleGT.T("附加星  ·  ")+(selected==null?LocaleGT.T("未选择"):selected.Label)+LocaleGT.T("   /   迷你打印舱"));
                    scroll=GUILayout.BeginScrollView(scroll);
                    foreach(var row in view.Rows.Where(r=>r.Key!="@distance" && r.Slot!=1)){
                        if(GUILayout.Button((row.Slot==2?"●  ":"")+row.Label,GUILayout.Height(27))){extra=row.Key;error=null;}
                    }
                    GUILayout.EndScrollView();
                }
            }
            if(error!=null)GUILayout.Label(error);
            GUILayout.EndArea();
        }
        private static int displayedRevision;
        private static void DrawShared(OpeningHost room){
            var view=room.Capture();
            var primary=view.Rows.FirstOrDefault(r=>r.Slot==1);
            var secondary=view.Rows.FirstOrDefault(r=>r.Slot==2);
            GUILayout.Label(LocaleGT.T("我的主星   ·   ")+(primary==null?LocaleGT.T("请在原版列表选择"):primary.Label),GUILayout.Height(27));
            GUILayout.Label(LocaleGT.T("好友星球   ·   ")+(secondary==null?LocaleGT.T("等待好友选择"):secondary.Label),GUILayout.Height(27));
            GUILayout.Space(5);
            GUILayout.Label(LocaleGT.T("两星距离   ·   ")+low+" – "+high+LocaleGT.T(" 格     第 ")+view.Revision+LocaleGT.T(" 版"));
            DistanceControls(low,high,Limit(Layout),SetDistance);
            GUILayout.Space(6);
            bool online=room.HasGuest;
            GUILayout.Label(!online?LocaleGT.T("好友已离线，等待重新连接"):view.GuestReady?LocaleGT.T("好友已确认"):LocaleGT.T("等待好友确认星球和距离"));
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && online && primary!=null && secondary!=null && displayedRevision==view.Revision;
            if(GUILayout.Button(view.HostReady?LocaleGT.T("取消我的确认"):LocaleGT.T("确认星球和距离"),GUILayout.Height(34))){
                try{room.ConfirmMap(displayedRevision,!view.HostReady);error=null;}
                catch(InvalidDataException e){error=e.Message;}
            }
            GUI.enabled=enabled;
            if(Event.current.type==EventType.Repaint)displayedRevision=view.Revision;
            if(view.HostReady && view.GuestReady && error=="请先在双星面板由双方确认同一版星球和距离")error=null;
            if(error==null)GUILayout.Label(view.HostReady && view.GuestReady?LocaleGT.T("请点击原版开始按钮"):LocaleGT.T("任一方更改选星或间距后，双方都需要重新确认。"));
        }
        internal static void DistanceControls(int min,int max,int cap,Action<int,int> set){
            GUILayout.BeginHorizontal();
            GUILayout.Label(LocaleGT.T("最少 ")+min+LocaleGT.T(" 格"));
            if(GUILayout.Button("−",GUILayout.Width(32)) && min>3)set(min-1,max);
            if(GUILayout.Button("+",GUILayout.Width(32)) && min<max)set(min+1,max);
            GUILayout.Label(LocaleGT.T("最多 ")+max+LocaleGT.T(" 格"));
            if(GUILayout.Button("−",GUILayout.Width(32)) && max>min)set(min,max-1);
            if(GUILayout.Button("+",GUILayout.Width(32)) && max<cap)set(min,max+1);
            GUILayout.EndHorizontal();
        }
        [HarmonyPatch(typeof(ColonyDestinationSelectScreen),"LaunchClicked")]
        private static class Launch
        {
            private static bool Prefix(ColonyDestinationSelectScreen __instance){
                if(OpeningGuest.MapProceed(__instance))return false;
                if(OpeningGuest.Active!=null || NativeMod.Opening==null && !solo){plan=null;return true;}
                try{
                    var settings=CustomGameSettings.Instance;
                    settings.RemoveInvalidMixingSettings();
                    var view=new OpeningSnapshot();
                    ReadMap(__instance,view);
                    if(extra==null || !view.Rows.Any(r=>r.Slot==1) || !view.Rows.Any(r=>r.Slot==2))
                        throw new InvalidDataException("请选择可用的初始星，检查共有 DLC");
                    if(NativeMod.Opening!=null && settings.GetCurrentDlcMixingIds().Any(id=>!MapContent.Shared(id)))
                        throw new InvalidDataException("请关闭未共有的混合内容");
                    var next=new Plan{Id=Layout.filePath,Seed=settings.GetCurrentWorldgenSeed(),Count=Layout.worldPlacements.Count,
                        Extra=extra,More=NativeMod.FourHost?picks.Take(NativeMod.RoomSize-1).ToArray():new[]{extra},Min=low,Max=high};
                    if(NativeMod.FourHost){
                        int seats=next.More.Length+1;
                        next.TraitSeeds391=traitSeeds391.Take(seats-1).ToArray();
                        NormalizeWarp(seats);
                        // A template key may occur on several seats. Freeze the slots.
                        // Only complete pairs receive facilities when teleporters are enabled.
                        // When disabled, keep the old ruin layout. GameSpawnData.AddTemplate
                        // strips the four teleporter prefabs using the vanilla setting.
                        var primary=WarpMask();
                        next.WarpSeats=(System.Numerics.BigInteger.One<<warpOne)|(System.Numerics.BigInteger.One<<warpTwo);
                        for(int i=0;i<seats;i++)if(WarpGroup(seats,primary,i)>0)next.WarpSeats|=System.Numerics.BigInteger.One<<i;
                    }
                    if(NativeMod.FourHost && reserves.Count>0){
                        var valid=Choices(Layout);
                        if(reserves.Any(k=>!valid.Any(r=>r.Key==k && r.Slot!=1)))throw new InvalidDataException("Check reserved planet DLC");
                        next.ReserveCount=reserves.Count;
                        next.More=next.More.Concat(reserves).ToArray();
                        next.Links=WarpMask()==0?new int[0]:ReserveOrder().Take((next.More.Length+1)/2*2).ToArray();
                        if(next.Links.Length!=0){
                            next.WarpSeats=0;
                            foreach(int slot in next.Links)next.WarpSeats|=System.Numerics.BigInteger.One<<slot;
                        }
                    }
                    if(NativeMod.FourHost && !NativeMod.Opening.AllStars())throw new InvalidDataException("还有玩家尚未完成选星，请检查原版星群是否变更");
                    if(!CanFit(Layout,next))throw new InvalidDataException("当前种子没有符合间距的空位，请扩大范围或更换种子");
                    var host396=NativeMod.Opening;
                    if(NativeMod.FourHost && host396!=null && host396.EditingMap && host396.AllGuestsReady()){
                        // Launch itself confirms the host's current setup. Do not
                        // manufacture any guest votes or bypass their receipts.
                        var latest=host396.Capture();
                        if(!latest.HostReady)host396.ConfirmMap(latest.Revision,true);
                    }
                    if(NativeMod.Opening!=null && (!NativeMod.Opening.EditingMap || !NativeMod.AllowOpeningAdvance(OpeningPhase.Map))){
                        error=NativeMod.FourHost?"请所有玩家确认同一版星球和距离":"请先在双星面板由双方确认同一版星球和距离";expanded=true;return false;
                    }
                    plan=next;return true;
                }catch(Exception ex){error=ex.GetBaseException().Message;expanded=true;Debug.LogWarning("[Galaxy Start] "+error);return false;}
            }
        }
        // Preview only planet positions. Keep vanilla RNG order, including the two-cell fallback.
        private static bool CanFit(ClusterLayout layout,Plan next){
            var rng=new SeededRandom(next.Seed);
            var positions=new List<AxialI>();
            var banned=new HashSet<AxialI>();
            foreach(var w in layout.worldPlacements){
                var all=AxialUtil.GetRings(AxialI.ZERO,w.allowedRings.min,Math.Min(w.allowedRings.max,layout.numRings-1));
                var candidates=all.Where(p=>!banned.Contains(p) && positions.All(q=>AxialUtil.GetDistance(q,p)>w.buffer)).ToList();
                if(candidates.Count==0)candidates=all.Where(p=>positions.All(q=>AxialUtil.GetDistance(q,p)>2)).ToList();
                if(candidates.Count==0)return false;
                var choice=candidates[rng.RandomRange(0,candidates.Count)];
                positions.Add(choice);banned.Add(choice);banned.UnionWith(AxialUtil.GetRings(choice,1,w.buffer));
            }
            var origin=positions[layout.startWorldIndex];
            return PickCells(AxialUtil.GetRings(origin,next.Min,next.Max).Where(p=>AxialUtil.GetDistance(p,AxialI.ZERO)<layout.numRings &&
                !banned.Contains(p) && positions.All(q=>AxialUtil.GetDistance(p,q)>2)).ToList(),next)!=null;
        }
        internal static WorldGen ExtraWorld(Cluster c){
            var p=plan;
            return p!=null && c!=null && c.Id==p.Id && c.worlds.Count==p.Count+p.More.Length &&
                c.worlds[p.Count].Settings.world.filePath==p.Extra ? c.worlds[p.Count] : null;
        }
        [HarmonyPatch(typeof(WorldgenMixing),"DoWorldMixing")]
        private static class Append
        {
            private static void Postfix(MutatedClusterLayout __result,int seed){
                var p=plan;
                if(p==null || __result==null || __result.layout.filePath!=p.Id || seed!=p.Seed)return;
                var layout=__result.layout;
                if(layout.worldPlacements.Count!=p.Count || p.WarpSeats==0 && layout.worldPlacements.Any(w=>p.More.Contains(w.world)))
                    throw new InvalidDataException("混合后的星群已有该初始星，请改选其他附加星");
                // Each placement gets its own WorldGen, settings and per-index seed
                // in Cluster.InitializeWorlds, even if all four use one template.
                foreach(string tag in p.More)layout.worldPlacements.Add(new WorldPlacement{world=tag,buffer=2,allowedRings=new MinMaxI(0,layout.numRings-1)});
            }
        }
        // The vanilla routine reads the unmodified cached placements by index. Give
        // it the original planets only, then look for open cells AFTER its POI draw.
        // Swap the generation-local list, never the cache or a running save.
        [HarmonyPatch(typeof(Cluster),"AssignClusterLocations")]
        private static class Position
        {
            private static void Prefix(Cluster __instance,out List<WorldGen> __state){
                __state=null;
                // Retain the worker plan if the menu closes before placement.
                var p=draw!=null && draw.Generating132==__instance?draw.Layout132:plan;
                if(p==null || __instance.Id!=p.Id || __instance.worlds.Count!=p.Count+p.More.Length ||
                   __instance.worlds[p.Count].Settings.world.filePath!=p.Extra)return;
                __state=__instance.worlds;
                __instance.worlds=__state.GetRange(0,p.Count);
            }
            private static void Postfix(Cluster __instance,List<WorldGen> __state,ref bool __result){
                if(__state==null)return;
                var c=__instance;
                var original=c.worlds;
                c.worlds=__state;
                if(!__result)return;
                var p=draw!=null && draw.Generating132==c?draw.Layout132:plan;
                if(p==null){__result=false;return;}
                var origin=c.currentWorld.GetClusterLocation();
                var prior=SettingsCache.clusterLayouts.clusterCache[c.Id].worldPlacements;
                var blocked=new HashSet<AxialI>();
                for(int i=0;i<original.Count;i++){
                    var cell=original[i].GetClusterLocation();
                    blocked.Add(cell);
                    blocked.UnionWith(AxialUtil.GetRings(cell,1,Math.Max(2,prior[i].buffer)));
                }
                var candidates=AxialUtil.GetRings(origin,p.Min,p.Max)
                    .Where(x=>AxialUtil.GetDistance(AxialI.ZERO,x)<c.numRings && !blocked.Contains(x) && !c.poiPlacements.ContainsKey(x))
                    .ToList();
                if(p.More.Length>1){
                    var cells=PickCells(candidates.OrderByDescending(x=>c.poiPlacements.Keys.All(y=>AxialUtil.GetDistance(x,y)>2)).ToList(),p);
                    if(cells!=null){
                        for(int i=0;i<cells.Length;i++)c.worlds[p.Count+i].SetClusterLocation(cells[i]);
                        Debug.Log("[Galaxy Four] "+origin+" + "+string.Join(" / ",cells.Select(cel=>cel.ToString()).ToArray()));
                        return;
                    }
                    candidates.Clear();
                }
                if(candidates.Count==0){
                    const string message="本星群在所选距离内没有空位，请扩大星球距离范围或更换种子";
                    __result=false;
                    c.currentWorld.ReportWorldGenError(new InvalidDataException(message),message);
                    return;
                }
                // Preserve vanilla two-hex POI clearance wherever possible. Never
                // overwrite a POI or relax the agreed range or planet buffers.
                var clear=candidates.Where(x=>c.poiPlacements.Keys.All(y=>AxialUtil.GetDistance(x,y)>2)).ToList();
                if(clear.Count==0)clear=candidates.Where(x=>c.poiPlacements.Keys.All(y=>AxialUtil.GetDistance(x,y)>1)).ToList();
                if(clear.Count==0)clear=candidates;
                var chosen=clear[new SeededRandom(p.Seed).RandomRange(0,clear.Count)];
                c.worlds[p.Count].SetClusterLocation(chosen);
                Debug.Log("[Galaxy Start] native="+original.Count+" POIs="+c.poiPlacements.Count+" origin="+origin+
                    " empty="+candidates.Count+" preferred="+clear.Count+" second="+chosen+" distance="+AxialUtil.GetDistance(origin,chosen));
            }
            private static void Finalizer(Cluster __instance,List<WorldGen> __state){
                if(__state!=null)__instance.worlds=__state;
            }
        }
    }
}
