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
            return ExtraWorld(c)==null?Enumerable.Empty<WorldGen>():c.worlds.Skip(plan.Count).Take(plan.More.Length-plan.ReserveCount);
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
                if(row.Slot==2)row.Summary=(traitSeeds391[index-1]>0?traitSeeds391[index-1]:int.Parse(view.Seed)+Layout.worldPlacements.Count+index-1).ToString();
            }
            // Simultaneous first picks cannot invalidate another guest's pending
            // choice. Once all seats have chosen, approvals bind the entire lineup.
            string roster=Complete(view)?string.Join("|",picks.Take(NativeMod.RoomSize-1).ToArray()):"";
            return "|"+roster+"|"+string.Join(",",traitSeeds391.Take(NativeMod.RoomSize-1))+"|"+NativeMod.RoomSize+"|"+WarpMask()+(reserves.Count==0?"":"|R|"+string.Join("|",reserves.ToArray())+"|"+string.Join(",",ReserveOrder()));
        }
        internal static string Vote395(OpeningSnapshot view,int index){
            var mine=view.Rows.FirstOrDefault(r=>r.Slot==2);
            if(mine==null)return null;
            // Approve this seat and the shared rules. A different carousel position
            // elsewhere must not withdraw an already acknowledged personal choice.
            var origin=view.Rows.First(r=>r.Key=="@origin");
            return index+"|"+view.Common+"|"+mine.Key+"|"+mine.Summary+"|"+origin.Summary+
                "|"+low+"|"+high+"|"+NativeMod.RoomSize+"|"+WarpMask()+
                (reserves.Count==0?"":"|"+string.Join("|",reserves.ToArray())+"|"+string.Join(",",ReserveOrder()));
        }
        private static int[] edgeOrder;
        private static int edgePage;
        private static int[] ReserveOrder(){
            int n=NativeMod.RoomSize+reserves.Count;
            if(edgeOrder==null || edgeOrder.Length!=n){
                edgeOrder=Enumerable.Range(0,n).OrderByDescending(i=>i==warpOne || i==warpTwo).ToArray();
                edgePage=0;
            }
            return edgeOrder;
        }
        internal static int PreviewGroup(int i,int current){
            if(reserves.Count==0 || WarpMask()==0)return current;
            var order=ReserveOrder();
            int k=Array.IndexOf(order,i);
            return k<0 || (k^1)>=order.Length?0:k/2+1;
        }
        private static string MapLabel387(int slot){
            int n=NativeMod.RoomSize;
            int world=slot==0?Layout.startWorldIndex:Layout.worldPlacements.Count+slot-1;
            string key=slot==0?Layout.GetStartWorld():slot<n?picks[slot-1]:reserves[slot-n];
            var row=Choices(Layout).FirstOrDefault(t=>t.Key==key);
            return "W"+world+" "+(row==null?"…":row.Label);
        }
        private static int setupTab391;
        private static bool reserveMenu394;
        private static Vector2 reserveScroll394,choiceScroll394;
        private static void AddReserve394(string key){
            if(reserves.Count==0)edgeOrder=null;
            var order=ReserveOrder();
            edgeOrder=order.Concat(new[]{order.Length}).ToArray();
            reserves.Add(key);
            reserveScroll394.y=reserves.Count*31;
        }
        private static void RemoveReserve394(int index){
            int slot=NativeMod.RoomSize+index;
            var order=ReserveOrder().ToList();
            int pos=order.IndexOf(slot);
            int partner=pos^1;
            // Keep intact pairs adjacent. Pair the orphan with any previous odd slot.
            if(partner<order.Count){
                int orphan=order[partner];
                order.RemoveRange(pos&~1,2);
                order.Add(orphan);
            }else order.RemoveAt(pos);
            reserves.RemoveAt(index);
            edgeOrder=order.Select(k=>k>slot?k-1:k).ToArray();
            edgePage=Math.Min(edgePage,(order.Count-1)/2);
        }
        private static void DrawFour(OpeningHost host,Rect area){
            var view=host.Capture();
            var settings=CustomGameSettings.Instance;
            var config=Klei.CustomSettings.CustomGameSettingConfigs.Teleporters;
            bool on=settings.GetCurrentQualitySetting(config).id=="Enabled";
            float x=area.x,w=area.width,y=area.y+35;
            for(int i=0;i<3;i++){
                float col=w/3;
                if(GUI.Button(new Rect(x+i*col,area.y,col-2,29),LocaleGT.T(i==0?"间距":i==1?"传送器":"预留"))){setupTab391=i;reserveMenu394=false;}
                if(i==setupTab391)PanelFill(new Rect(x+i*col,area.y+26,col-2,3),new Color(.97f,.76f,.86f));
            }
            int count=NativeMod.RoomSize;
            if(setupTab391==0){
                SideRange(new Rect(x,y+7,w,70),low,high,Limit(Layout),SetDistance);
                GUI.Label(new Rect(x,y+76,w,28),LocaleGT.T(on?"传送器已开":"传送器已关")+"   ·   "+LocaleGT.T("预留")+" "+reserves.Count);
            }else if(setupTab391==1){
            if(GUI.Button(new Rect(x,y,w,27),LocaleGT.T(!on?"传送器已关":"传送器已开")))
                settings.SetQualitySetting(config,on?"Disabled":"Enabled");
            if(on && reserves.Count>0){
                var order=ReserveOrder();
                int pages=(order.Length+1)/2;
                int start=edgePage*2;
                if(GUI.Button(new Rect(x,y+29,w,25),"◀    "+(edgePage+1)+" / "+pages+"    ▶"))edgePage=(edgePage+1)%pages;
                for(int k=start;k<Math.Min(start+2,order.Length);k++){
                    if(GUI.Button(new Rect(x,y+56+(k-start)*26,w,25),MapLabel387(order[k])+" ›")){
                        int next=Array.IndexOf(order,(order[k]+1)%order.Length);
                        int previous=order[k];order[k]=order[next];order[next]=previous;
                    }
                }
            }else if(on){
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
            }else{
            var available=Choices(Layout).Where(r=>r.Slot==0 || r.Slot==2).ToArray();
            if(available.Length>0){
                reservePick%=available.Length;
                var option=available[reservePick];
                var button=new GUIStyle(GUI.skin.button){wordWrap=false,clipping=TextClipping.Clip,fontSize=13};
                if(GUI.Button(new Rect(x,y,w-44,29),option.Label+(reserveMenu394?"  ▲":"  ▼"),button))
                    reserveMenu394=!reserveMenu394;
                if(GUI.Button(new Rect(x+w-41,y,41,29),"+")){
                    AddReserve394(option.Key);
                    reserveMenu394=false;
                }
                bool menu=reserveMenu394;
                int size=menu?available.Length:reserves.Count;
                float top=y+32;
                if(!menu){
                    GUI.Label(new Rect(x,top,w,24),LocaleGT.T("预留")+"  "+size);
                    top+=24;
                }
                float h=area.yMax-39-top;
                float rowWidth=w-(size*31>h?20:0);
                var scroll=GUI.BeginScrollView(new Rect(x,top,w,h),menu?choiceScroll394:reserveScroll394,
                    new Rect(0,0,rowWidth,size*31));
                int remove=-1;
                for(int j=0;j<size;j++){
                    if(menu){
                        if(GUI.Button(new Rect(0,j*31,rowWidth,29),available[j].Label,button)){
                            reservePick=j;
                            reserveMenu394=false;
                        }
                        if(j==reservePick)PanelFill(new Rect(0,j*31,3,29),new Color(.97f,.76f,.86f));
                    }else{
                        var entry=available.FirstOrDefault(a=>a.Key==reserves[j]);
                        string name="W"+(Layout.worldPlacements.Count+count+j-1)+"  "+(entry==null?reserves[j]:entry.Label);
                        GUI.Label(new Rect(0,j*31,rowWidth-34,29),new GUIContent(name,name),
                            new GUIStyle(GUI.skin.label){fontSize=13,wordWrap=false,clipping=TextClipping.Clip,alignment=TextAnchor.MiddleLeft});
                        if(GUI.Button(new Rect(rowWidth-31,j*31,31,29),"×"))remove=j;
                    }
                }
                GUI.EndScrollView();
                if(menu)choiceScroll394=scroll;else reserveScroll394=scroll;
                if(remove>=0)RemoveReserve394(remove);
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
        internal int[] Capabilities132(){
            return new[]{(int)OpeningProtocol.Local}.Concat(group.Select(g=>(int)g.packs)).ToArray();
        }
        internal byte Preview132(){
            if(Common!=0)return Common;
            byte mask=OpeningProtocol.Local;
            if(group!=null)foreach(var page in group)if(page.HasGuest && page.packs!=0)mask&=page.packs;
            return mask;
        }
        internal void Four(){
            group=Enumerable.Range(0,NativeMod.RoomSize-1).Select(i=>i==0?this:new OpeningHost()).ToArray();
            for(int i=1;i<group.Length;i++){group[i].index=i+1;group[i].group=group;}
        }
        internal bool AllOnline(){return group.All(g=>g.HasGuest);}
        internal bool CanReturnToLobby {
            get{return group!=null && Common!=0 && !Continuing &&
                (phase==OpeningPhase.Waiting || phase==OpeningPhase.Map);}
        }
        internal void ReopenSeats(){
            // Keep every active seat and its draft ID. Discard votes and receipts
            // so delayed edits from the previous map cannot confirm the new one.
            var pages=new OpeningHost[OpeningProtocol.SeatCapacity-1];
            group.CopyTo(pages,0);
            for(int i=0;i<pages.Length;i++){
                var page=pages[i]??(pages[i]=new OpeningHost());
                page.index=i+1;page.group=pages;
                page.Common=0;page.phase=OpeningPhase.Waiting;page.mapWasOpened=false;
                page.map=null;page.origin=null;page.notice=null;
                page.board=null;page.refreshProgress=0;
                page.draft.Invalidate();
            }
        }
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
