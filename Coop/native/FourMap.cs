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
        private static readonly string[] picks=new string[OpeningProtocol.SeatCapacity-1];
        internal static void NormalizeWarp(int seats){
            if(seats<=2){warpOne=0;warpTwo=1;return;}
            if(warpOne<0 || warpOne>=seats)warpOne=warpTwo==0?1:0;
            if(warpTwo<0 || warpTwo>=seats || warpTwo==warpOne)warpTwo=warpOne==1?0:1;
        }
        // Keep the chosen pair first, then pair the remaining seats in locked order.
        internal static int WarpGroup(int seats,System.Numerics.BigInteger primary,int seat){
            if(primary==0 || seat<0 || seat>=seats)return 0;
            if((primary&(System.Numerics.BigInteger.One<<seat))!=0)return 1;
            int prior=Enumerable.Range(0,seat).Count(i=>(primary&(System.Numerics.BigInteger.One<<i))==0);
            return prior+2>=seats/2*2?0:2+prior/2;
        }
        private static string WarpPairName(int group){
            if(group>2)return "#"+group;
            return LocaleGT.T(group==1?"第一组":"第二组");
        }
        internal static IEnumerable<WorldGen> Extras(Cluster c){
            return ExtraWorld(c)==null?Enumerable.Empty<WorldGen>():c.worlds.Skip(plan.Count);
        }
        private static AxialI[] PickCells(List<AxialI> cells,Plan p){
            if(cells.Count==0)return null;
            if(p.More.Length>3){
                var result=new AxialI[p.More.Length];
                int budget=250000;
                if(FitHomes(cells,result,0,p,ref budget))return result;
                if(budget>=0)return null;
                // The first traversal can get stuck trying edge positions on large modded maps.
                budget=250000;
                return FitHomes(cells.OrderBy(x=>AxialUtil.GetDistance(x,default(AxialI))).ToList(),result,0,p,ref budget)?result:null;
            }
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
        // Search only mutually compatible candidates. Bound work on dense, impossible maps.
        private static bool FitHomes(List<AxialI> cells,AxialI[] result,int at,Plan p,ref int budget){
            int need=result.Length-at;
            for(int i=0;i<=cells.Count-need && --budget>=0;i++){
                result[at]=cells[i];
                if(need==1)return true;
                var next=new List<AxialI>();
                for(int j=i+1;j<cells.Count;j++){
                    int d=AxialUtil.GetDistance(cells[i],cells[j]);
                    if(d>=p.Min && d<=p.Max)next.Add(cells[j]);
                }
                if(FitHomes(next,result,at+1,p,ref budget))return true;
            }
            return false;
        }
        internal static string Assigned(int i){return picks[i-1];}
        internal static bool Complete(OpeningSnapshot view){
            return view.Rows.Any(r=>r.Slot==1) && picks.Take(NativeMod.RoomSize-1).All(s=>
                !string.IsNullOrEmpty(s) && view.Rows.Any(r=>r.Key==s && (r.Slot==0 || r.Slot==2)));
        }
        internal static string ViewFor(OpeningSnapshot view,int index){
            var primary=view.Rows.FirstOrDefault(r=>r.Key=="@primary" && r.Slot==1);
            if(primary!=null)primary.Summary=index.ToString();
            foreach(var row in view.Rows.Where(r=>!r.Key.StartsWith("@") && r.Slot!=1)){
                row.Slot=row.Key==picks[index-1]?2:0;
            }
            // Simultaneous first picks cannot invalidate another guest's pending
            // choice. Once all seats have chosen, approvals bind the entire lineup.
            string roster=Complete(view)?string.Join("|",picks.Take(NativeMod.RoomSize-1).ToArray()):"";
            return "|"+roster+"|"+NativeMod.RoomSize+"|"+WarpMask();
        }
        private static void DrawFour(OpeningHost host,Rect area){
            var view=host.Capture();
            var settings=CustomGameSettings.Instance;
            var config=Klei.CustomSettings.CustomGameSettingConfigs.Teleporters;
            bool on=settings.GetCurrentQualitySetting(config).id=="Enabled";
            float x=area.x,w=area.width,y=area.y+62;
            if(GUI.Button(new Rect(x,y,w,27),LocaleGT.T(!on?"传送器已关":NativeMod.RoomSize==4?"传送器已开 · 全员需 0.3.70+":"传送器已开")))
                settings.SetQualitySetting(config,on?"Disabled":"Enabled");
            int count=NativeMod.RoomSize;
            if(on){
                float bw=(w-66)*.5f;
                GUI.Label(new Rect(x,y+32,51,26),count>=4?WarpPairName(1):LocaleGT.T("搭档"));
                if(GUI.Button(new Rect(x+49,y+31,bw,26),NativeMod.Player(warpOne,5)) && count>2)
                    do{warpOne=(warpOne+1)%count;}while(warpOne==warpTwo);
                GUI.Label(new Rect(x+49+bw,y+32,21,26),"↔");
                if(GUI.Button(new Rect(area.xMax-bw,y+31,bw,26),NativeMod.Player(warpTwo,5)) && count>2)
                    do{warpTwo=(warpTwo+1)%count;}while(warpOne==warpTwo);
                if(count>4)GUI.Label(new Rect(x,y+60,w,26),LocaleGT.T("传送器")+" × "+(count/2));
                if(count==4){
                    int first=-1,last=-1;
                    for(int i=0;i<4;i++)if(i!=warpOne && i!=warpTwo){if(first<0)first=i;else last=i;}
                    GUI.Label(new Rect(x,y+60,w,26),WarpPairName(2)+"   "+NativeMod.Player(first,5)+"  ↔  "+NativeMod.Player(last,5));
                }
            }
            bool prior=GUI.enabled;
            GUI.enabled=prior && Complete(view) && displayedRevision==view.Revision && host.AllOnline();
            if(GUI.Button(new Rect(x,area.yMax-34,w,31),LocaleGT.T(view.HostReady?"取消我的确认":"确认星图和距离"))){
                try{host.ConfirmMap(view.Revision,!view.HostReady);error=null;}
                catch(Exception ex){error=ex.Message;}
            }
            GUI.enabled=prior;
            if(Event.current.type==EventType.Repaint)displayedRevision=view.Revision;
        }
    }
    internal sealed partial class OpeningHost
    {
        private OpeningHost[] group;
        private int index=1;
        private byte packs;
        internal void Four(){
            group=Enumerable.Range(0,NativeMod.RoomSize-1).Select(i=>i==0?this:new OpeningHost()).ToArray();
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
        internal bool HasSeat(int i){return group[i].HasGuest;}
        internal string SeatStatus(int i){
            if(!group[i].HasGuest)return "等待加入";
            if(!EditingMap && phase!=OpeningPhase.Crew)return "已连接";
            return Page(i).Capture().GuestReady?"已确认":"选择中";
        }
        internal void Lost(int index){if(index<group.Length)group[index].ForgetGuest();}
        internal string GroupStatus(){
            if(phase==OpeningPhase.Waiting)return  "多人房间   "+(1+group.Count(g=>g.HasGuest))+(Common==0?"":" / "+(group.Length+1))+"    "+(Common!=0 && AllOnline()?"已确定开局名单":"等待房主开始");
            if(phase==OpeningPhase.Map || phase==OpeningPhase.Crew)
                return (phase==OpeningPhase.Map?"共同选星":"独立选人")+"    "+string.Join("    ",Enumerable.Range(0,group.Length).Select(i=>NativeMod.Player(i+1,6)+" "+SeatStatus(i)).ToArray());
            return phase==OpeningPhase.Generating?"正在生成各初始星":"正在建立共同开局";
        }
    }
}
