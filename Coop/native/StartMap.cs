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
            internal string Id, Extra, WarpA, WarpB;
            internal string[] More;
            internal int Min, Max, Count, Seed;
        }
        private static Plan plan;
        internal static void EndGeneration(){plan=null;solo=false;}
        private static ColonyDestinationSelectScreen screen;
        private static string extra, error;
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
            warpOne=0;warpTwo=1;extra = error = null;Array.Clear(picks,0,3);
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
                var hidden=___clusterKeys.Where(k=>!Allowed(SettingsCache.clusterLayouts.clusterCache[k]) || (NativeMod.FourHost?picks.Contains(___clusterStartWorlds[k]):extra!=null && ___clusterStartWorlds[k]==extra)).ToArray();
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
                if(id!=layout.GetStartWorld() && id.StartsWith("dlc",StringComparison.OrdinalIgnoreCase) && !enabled.Any(pack=>id.StartsWith(pack.Replace("_ID","")+"::",StringComparison.OrdinalIgnoreCase)))continue;
                if(!MapContent.PublicPath(id) || (taken.Contains(id) && id!=layout.GetStartWorld()))continue;
                var world=SettingsCache.worlds.GetWorldData(id);
                if(world==null || string.IsNullOrEmpty(world.startingBaseTemplate))continue;
                rows.Add(new OpeningRow{Key=id,Label=Strings.Get(world.name).ToString(),Detail="Starter",Slot=id==layout.GetStartWorld()?1:0});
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
            settings.SetQualitySetting(CustomGameSettingConfigs.Teleporters,"Disabled");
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
            low=Math.Min(low,Limit(layout));high=Math.Min(high,Limit(layout));
            var rows=Choices(layout);
            view.Seed=CustomGameSettings.Instance.GetCurrentWorldgenSeed().ToString();
            rows.Add(new OpeningRow{Key="@distance",Label=low.ToString(),Detail=high.ToString(),Slot=Limit(layout)});
            rows.Add(new OpeningRow{Key="@origin",Slot=-3,Label=layout.filePath,Detail=view.Seed,Summary=GuestOptions.Code()});
            view.Rows=rows.ToArray();
            return layout.filePath+"|"+view.Seed+"|"+GuestOptions.Code();
        }
        internal static void SetDistance(int a,int b){
            if(a<3 || b<a || b>Limit(Layout))throw new InvalidDataException("星球距离至少 3 格，最大值不能小于最小值");
            low=a;high=b;error=null;
        }
        internal static void RequirePair(OpeningSnapshot view){
            var a=view.Rows.FirstOrDefault(r=>r.Slot==1);
            var b=view.Rows.FirstOrDefault(r=>r.Slot==2);
            if(a==null || b==null || a.Key==b.Key)throw new InvalidDataException("双方需各自选择一颗不同的初始星");
        }
        internal static void EditMap(KScreen current,OpeningEdit edit,int guest=1){
            if(current!=screen || !Allowed(Layout))throw new InvalidDataException("当前星群不可用");
            int a,b;
            if(edit.Action==OpeningAction.Options){
                // Pasting a vanilla coordinate can change the seed and rules together.
                if(edit.Key!="" && (!int.TryParse(edit.Key,out a) || a<=0 || a>=int.MaxValue-100 || Layout.fixedCoordinate>=0))
                    throw new InvalidDataException("当前星群无法使用这个种子");
                GuestOptions.Change(edit.Value);
                if(edit.Key!="")CustomGameSettings.Instance.SetQualitySetting(CustomGameSettingConfigs.WorldgenSeed,edit.Key);
            }
            else if(edit.Action==OpeningAction.Seed && int.TryParse(edit.Value,out a) && a>0 && a<int.MaxValue-100 && Layout.fixedCoordinate<0)
                CustomGameSettings.Instance.SetQualitySetting(CustomGameSettingConfigs.WorldgenSeed,a.ToString());
            else if(edit.Action==OpeningAction.Distance && int.TryParse(edit.Key,out a) && int.TryParse(edit.Value,out b) &&
                a>=3 && b>=a && b<=Limit(Layout))SetDistance(a,b);
            else if(edit.Action==OpeningAction.ToggleWorld){
                if(edit.Key==Layout.GetStartWorld())throw new InvalidDataException("房主已选择这颗星，请另选一颗");
                if(!Choices(Layout).Any(r=>r.Key==edit.Key && r.Slot!=1))throw new InvalidDataException("此星球已被占用或不属于共有内容");
                if(NativeMod.FourHost){
                    if(picks.Where((s,i)=>i!=guest-1).Contains(edit.Key))throw new InvalidDataException("已由另一名玩家选择");
                    picks[guest-1]=edit.Key;extra=picks[0];
                }else extra=edit.Key;
                var panel=(DestinationSelectPanel)AccessTools.Field(screen.GetType(),"destinationMapPanel").GetValue(screen);
                panel.UpdateDisplayedClusters();
                screen.RefreshRowsAndDescriptions();
            }
            else throw new InvalidDataException("请选择可用的不同初始星、正整数种子或至少 3 格的有效距离");
            error=null;
        }
        internal static Rect Bounds,HeaderBounds;
        private static Vector2? headerPos,sidePos;
        private static Vector2 mouseStart;
        private static Rect FloatPanel(Rect rect,ref Vector2? saved,int key,float grip){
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
        internal static Rect SetupHeader(bool map,string title,string status,OpeningRow[] rows=null){
            bool show=rows!=null && rows.Length>=2 && rows.Length<=4;
            float w=Mathf.Min(Screen.width-24,810);
            var area=new Rect((Screen.width-w)*.5f,8,w,(map?84:48)+(show?50:0));
            area=FloatPanel(area,ref headerPos,724031,131);
            HeaderBounds=area;
            Backdrop(area);
            var old=GUI.color;
            GUI.color=new Color(.63f,.28f,.43f,1);GUI.DrawTexture(new Rect(area.x,area.y,131,area.height),Texture2D.whiteTexture);
            GUI.color=old;
            var font=new GUIStyle(GUI.skin.label){fontSize=17,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,richText=false};
            font.normal.textColor=Color.white;
            GUI.Label(new Rect(area.x,area.y,131,area.height-15-(show?50:0)),LocaleGT.T(title),font);
            font.fontSize=12;GUI.Label(new Rect(area.x,area.yMax-20-(show?50:0),131,18),LocaleGT.T("拖动调整位置"),font);
            font.fontSize=15;font.wordWrap=true;font.fontStyle=FontStyle.Normal;
            GUI.Label(new Rect(area.x+137,area.y+1,w-248-(!map && (show || OpeningGuest.Active!=null)?118:0),46),LocaleGT.T(status),font);
            if(show)DrawProgress(area,rows);
            return area;
        }
        internal static void HostHeader(bool map,string status){
            var rows=NativeMod.Opening.Progress();
            if(rows!=null)status=map?"星图、规则或间距更改后需要重新确认":"请选择自己的复制人";
            var area=SetupHeader(map,map?"01   选择星球":"02   选择复制人",status,rows);
            if(!map && rows!=null && GUI.Button(new Rect(area.xMax-220,area.y+8,108,31),LocaleGT.T(ReadyRow(rows[0])?"取消确认":"确认名单")))
                NativeMod.Opening.ToggleHostCrew();
            if(!map && NativeMod.Opening!=null && NativeMod.Opening.CanShowDepart &&
                GUI.Button(new Rect(area.xMax-106,area.y+8,102,31),LocaleGT.T("出发")))NativeMod.Opening.DepartFromHeader();
            if(map && screen!=null && Layout!=null && Allowed(Layout)){
                GUILayout.BeginArea(new Rect(area.x+151,area.y+47,area.width-175,32));
                DistanceControls(low,high,Limit(Layout),SetDistance);
                GUILayout.EndArea();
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
            if(screen==null || !screen.gameObject.activeInHierarchy || plan!=null)return;
            bool paired=NativeMod.Opening!=null;
            float left=Screen.width>=1920?22:Screen.width-400;
            float top=NativeMod.FourHost?150:124;
            float width=380;
            if(NativeMod.FourHost){
                width=Mathf.Clamp((Screen.width-Screen.height)/2-18,222,380);
                left=Screen.width-width-8;
            }
            float height=Math.Min(NativeMod.FourHost?410:paired?288:452,Screen.height-top-56);
            Bounds=new Rect(left,top,width,expanded?height+38:36);
            Bounds=FloatPanel(Bounds,ref sidePos,724032,48);
            left=Bounds.x;top=Bounds.y;
            Backdrop(Bounds);
            GUI.Label(new Rect(left+4,top+7,44,26),LocaleGT.T("拖动"));
            if(GUI.Button(new Rect(left+48,top,width-48,36),NativeMod.FourHost?(expanded?LocaleGT.T("多人开局 · 收起"):LocaleGT.T("多人开局 · 展开")):expanded?LocaleGT.T("双星开局    ·    收起设置"):LocaleGT.T("双星开局设置  ·  ")+(paired||solo?low+" – "+high+LocaleGT.T(" 格"):LocaleGT.T("单星"))))expanded=!expanded;
            if(!expanded)return;
            GUILayout.BeginArea(new Rect(left+10,top+38,width-20,height-8));
            if(!paired && GUILayout.Button(solo?LocaleGT.T("切换为原版单星"):LocaleGT.T("启用双星开局"))){solo=!solo;if(solo)Defaults();}
            if(paired || solo){
                if(!Allowed(Layout))GUILayout.Label(LocaleGT.T("请先选择双方共有的原版星群"));
                else if(paired && !NativeMod.Opening.EditingMap)GUILayout.Label(LocaleGT.T("等待好友加入并确认共有 DLC…"));
                else if(NativeMod.FourHost)DrawFour(NativeMod.Opening,width<355);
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
                        throw new InvalidDataException("请选择两颗不同且可用的初始星，检查共有 DLC");
                    if(NativeMod.Opening!=null && settings.GetCurrentDlcMixingIds().Any(id=>!MapContent.Shared(id)))
                        throw new InvalidDataException("请关闭未共有的混合内容");
                    var next=new Plan{Id=Layout.filePath,Seed=settings.GetCurrentWorldgenSeed(),Count=Layout.worldPlacements.Count,
                        Extra=extra,More=NativeMod.FourHost?picks.Take(NativeMod.RoomSize-1).ToArray():new[]{extra},Min=low,Max=high};
                    if(NativeMod.FourHost){
                        var keys=new[]{Layout.worldPlacements[Layout.startWorldIndex].world}.Concat(next.More).ToArray();
                        next.WarpA=keys[warpOne];next.WarpB=keys[warpTwo];
                    }
                    if(NativeMod.FourHost && !NativeMod.Opening.AllStars())throw new InvalidDataException("还有玩家尚未完成选星，请检查原版星群是否变更");
                    if(!CanFit(Layout,next))throw new InvalidDataException("当前种子没有符合间距的空位，请扩大范围或更换种子");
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
                if(layout.worldPlacements.Count!=p.Count || layout.worldPlacements.Any(w=>p.More.Contains(w.world)))
                    throw new InvalidDataException("混合后的星群已有该初始星，请改选其他附加星");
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
                if(ExtraWorld(__instance)==null)return;
                __state=__instance.worlds;
                __instance.worlds=__state.GetRange(0,plan.Count);
            }
            private static void Postfix(Cluster __instance,List<WorldGen> __state,ref bool __result){
                if(__state==null)return;
                var c=__instance;
                var original=c.worlds;
                c.worlds=__state;
                if(!__result)return;
                var p=plan;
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
