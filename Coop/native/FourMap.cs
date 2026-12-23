using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using ProcGenGame;
using UnityEngine;
using Cluster=ProcGenGame.Cluster;
namespace GalaxyCoop.Native
{
    internal static partial class StartMap
    {
        private static int warpOne,warpTwo=1;
        private static readonly string[] picks=new string[3];
        internal static IEnumerable<WorldGen> Extras(Cluster c){
            return ExtraWorld(c)==null?Enumerable.Empty<WorldGen>():c.worlds.Skip(plan.Count);
        }
        private static AxialI[] PickCells(List<AxialI> cells,Plan p){
            if(cells.Count==0)return null;
            if(p.More.Length==2){
                for(int i=0;i<cells.Count;i++)for(int j=i+1;j<cells.Count;j++){
                    int d=AxialUtil.GetDistance(cells[i],cells[j]);
                    if(d>=p.Min && d<=p.Max)return new[]{cells[i],cells[j]};
                }
                return null;
            }
            if(p.More.Length==1)return new[]{cells[0]};
            Func<AxialI,AxialI,bool> ok=(a,b)=>{int n=AxialUtil.GetDistance(a,b);return n>=p.Min && n<=p.Max;};
            for(int i=0;i<cells.Count-2;i++)
                for(int j=i+1;j<cells.Count-1;j++){
                    if(!ok(cells[i],cells[j]))continue;
                    for(int k=j+1;k<cells.Count;k++)
                        if(ok(cells[i],cells[k]) && ok(cells[j],cells[k]))return new[]{cells[i],cells[j],cells[k]};
                }
            return null;
        }
        internal static string Assigned(int i){return picks[i-1];}
        internal static bool Complete(OpeningSnapshot view){
            var active=picks.Take(NativeMod.RoomSize-1).ToArray();return active.Distinct().Count()==active.Length && active.All(s=>!string.IsNullOrEmpty(s) && view.Rows.Any(r=>r.Key==s && r.Slot!=1));
        }
        internal static string ViewFor(OpeningSnapshot view,int index){
            foreach(var row in view.Rows.Where(r=>!r.Key.StartsWith("@") && r.Slot!=1)){
                row.Slot=row.Key==picks[index-1]?2:0;
            }
            view.Rows=view.Rows.Where(r=>r.Slot!=0 || !picks.Contains(r.Key)).ToArray();
            foreach(var r in view.Rows.Where(x=>x.Slot==1 || x.Slot==2)){
                if((r.Slot==1?0:index)==warpOne || (r.Slot==1?0:index)==warpTwo)
                    if(CustomGameSettings.Instance.GetCurrentQualitySetting(Klei.CustomSettings.CustomGameSettingConfigs.Teleporters).id=="Enabled")
                        r.Detail+="  ·  传送 "+NativeMod.Player(warpOne,6)+" ↔ "+NativeMod.Player(warpTwo,6);
            }
            return "|"+string.Join("|",picks)+"|"+warpOne+"|"+warpTwo;
        }
        private static void DrawFour(OpeningHost host,bool narrow){
            var view=host.Capture();
            var full=new OpeningSnapshot();ReadMap(screen,full);
            var primary=full.Rows.FirstOrDefault(r=>r.Slot==1);
            GUILayout.Label(NativeMod.Player(0,7)+"（房主）  "+(primary==null?"请先选择主星":primary.Label));
            for(int i=0;i<NativeMod.RoomSize-1;i++){
                var row=full.Rows.FirstOrDefault(r=>r.Key==picks[i] && r.Slot!=1);
                GUILayout.Label(NativeMod.Player(i+1,6)+"  "+host.SeatStatus(i)+"  "+(row==null?"待选星":row.Label));
            }
            GUILayout.BeginHorizontal();
            var settings=CustomGameSettings.Instance;
            var config=Klei.CustomSettings.CustomGameSettingConfigs.Teleporters;
            bool on=settings.GetCurrentQualitySetting(config).id=="Enabled";
            if(GUILayout.Button(on?"传送器已开":"传送器已关"))settings.SetQualitySetting(config,on?"Disabled":"Enabled");
            if(on){
                if(GUILayout.Button(NativeMod.Player(warpOne,4)) && NativeMod.RoomSize>2)do{warpOne=(warpOne+1)%NativeMod.RoomSize;}while(warpOne==warpTwo);
                if(GUILayout.Button(NativeMod.Player(warpTwo,4)) && NativeMod.RoomSize>2)do{warpTwo=(warpTwo+1)%NativeMod.RoomSize;}while(warpOne==warpTwo);
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("各初始星的任意两颗之间");
            if(!narrow)DistanceControls(low,high,Limit(Layout),SetDistance);
            else{
                for(int j=0;j<2;j++){
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(j==0?"至少 "+low+" 格":"至多 "+high+" 格");
                    if(GUILayout.Button("−",GUILayout.Width(32))){
                        if(j==0 && low>3)SetDistance(low-1,high);
                        if(j==1 && high>low)SetDistance(low,high-1);
                    }
                    if(GUILayout.Button("+",GUILayout.Width(32))){
                        if(j==0 && low<high)SetDistance(low+1,high);
                        if(j==1 && high<Limit(Layout))SetDistance(low,high+1);
                    }
                    GUILayout.EndHorizontal();
                }
            }
            bool prior=GUI.enabled;
            GUI.enabled=prior && Complete(full) && displayedRevision==view.Revision && host.AllOnline();
            if(GUILayout.Button(view.HostReady?"取消我的确认":"确认星图和距离",GUILayout.Height(32))){
                try{host.ConfirmMap(view.Revision,!view.HostReady);error=null;}
                catch(Exception ex){error=ex.Message;}
            }
            GUI.enabled=prior;
            if(Event.current.type==EventType.Repaint)displayedRevision=view.Revision;
            GUILayout.Label(view.HostReady && host.AllGuestsReady()?"全部已确认，请点击原版开始按钮":"星图、规则或间距更改后需要重新确认");
        }
    }
    internal sealed partial class OpeningHost
    {
        private OpeningHost[] group;
        private int index=1;
        private byte packs;
        internal void Four(){
            group=new[]{this,new OpeningHost(),new OpeningHost()}.Take(NativeMod.RoomSize-1).ToArray();
            for(int i=1;i<group.Length;i++){group[i].index=i+1;group[i].group=group;}
        }
        internal bool AllOnline(){return group.All(g=>g.HasGuest);}
        private void AgreeGroup(byte mask){
            OpeningProtocol.Shared(OpeningProtocol.Local,mask);
            if(Common!=0 && (mask&Common)!=Common)throw new InvalidDataException("缺少多人开局的共有 DLC");
            packs=mask;
        }
        internal int[] JoinedGuests(){
            return Enumerable.Range(0,group.Length).Where(i=>group[i].HasGuest && group[i].packs!=0).ToArray();
        }
        internal OpeningHost LockGuests(int[] joined){
            if(Common!=0 || phase!=OpeningPhase.Waiting || joined.Length==0 || !joined.SequenceEqual(JoinedGuests()))
                throw new InvalidDataException("玩家名单已变化，请核对后再开始");
            var selected=joined.Select(i=>group[i]).ToArray();
            byte shared=OpeningProtocol.Local;
            foreach(var g in selected)shared=OpeningProtocol.Shared(shared,g.packs);
            // Keep each live draft and its client identity even when the first port was unused.
            for(int i=0;i<selected.Length;i++){
                var g=selected[i];g.group=selected;g.index=i+1;g.Common=shared;
            }
            StartMap.RoomAgreed();
            return selected[0];
        }
        internal bool AllStars(){
            var v=new OpeningSnapshot();StartMap.ReadMap(map,v);
            return StartMap.Complete(v);
        }
        private OpeningHost Page(int i){
            var g=group[i];
            if(g!=this){
                g.phase=phase;g.map=map;g.crew=crew;g.Split=Split;g.Continuing=Continuing;g.origin=origin;
            }
            return g;
        }
        internal byte[] DispatchFour(int i,byte[] data){
            var g=Page(i);
            if(Common==0){
                // Wait in the menu until all seats have advertised their content.
                var real=g.phase;
                g.phase=OpeningPhase.Waiting;
                try{return g.Dispatch(data);}finally{g.phase=real;}
            }
            return g.Dispatch(data);
        }
        internal bool AllGuestsReady(){
            if(!AllOnline())return false;
            for(int i=0;i<group.Length;i++)if(!Page(i).Capture().GuestReady)return false;
            return true;
        }
        internal string SeatStatus(int i){
            if(!group[i].HasGuest)return "等待加入";
            if(!EditingMap && phase!=OpeningPhase.Crew)return "已连接";
            return Page(i).Capture().GuestReady?"已确认":"选择中";
        }
        internal void Lost(int index){if(index<group.Length)group[index].ForgetGuest();}
        internal string GroupStatus(){
            if(phase==OpeningPhase.Waiting)return  "多人房间   "+(1+group.Count(g=>g.HasGuest))+" / "+(group.Length+1)+"    "+(Common!=0 && AllOnline()?"已确定开局名单":"等待房主开始");
            if(phase==OpeningPhase.Map || phase==OpeningPhase.Crew)
                return (phase==OpeningPhase.Map?"共同选星":"独立选人")+"    "+string.Join("    ",Enumerable.Range(0,group.Length).Select(i=>NativeMod.Player(i+1,6)+" "+SeatStatus(i)).ToArray());
            return phase==OpeningPhase.Generating?"正在生成各初始星":"正在建立共同开局";
        }
    }
}
