using System;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static string AssistAction {get{
        return four==null || ClusterManager.Instance==null?null:four.AssistLabel(ClusterManager.Instance.activeWorldId);
    }}
    internal static bool AssistanceInput(RoomChat room,string text){
        return four!=null && ReferenceEquals(room,four.Group) && four.AssistCommand(text);
    }
    internal static bool Assisting(){
        return four!=null && ClusterManager.Instance!=null && four.CanAssist(ClusterManager.Instance.activeWorldId);
    }
    // Handle the actual tools before sandbox instant-build, replacement and uproot.
    [HarmonyPatch(typeof(DigTool),"OnDragTool")]
    private static class AssistDigDrag {
        private static bool Prefix(int cell){
            if(!ProtectedCell(cell))return true;
            if(four!=null && CanDig(cell))four.AskWork(cell,null);
            return false;
        }
    }
    [HarmonyPatch(typeof(BuildTool),"TryBuild")]
    private static class AssistBlueprint {
        private static bool Prefix(int cell,BuildingDef ___def,IList<Tag> ___selectedElements,Orientation ___buildingOrientation,
            ref int ___lastDragCell,ref Orientation ___lastDragOrientation){
            if(!ProtectedCell(cell))return true;
            if(cell==___lastDragCell && ___buildingOrientation==___lastDragOrientation)return false;
            if(four!=null && ___def!=null &&
                ___selectedElements!=null && ___selectedElements.Count>0 && Assisting()){
                ___lastDragCell=cell;___lastDragOrientation=___buildingOrientation;
                four.AskBlueprint(cell,___def,___selectedElements,___buildingOrientation,-1);
            }
            return false;
        }
    }
    private sealed partial class FourSession {
        // Private, targeted messages. Normal chat rejects control characters.
        private const string AssistPrefix="\u001fGT366|";
        private sealed class Permit {
            internal Guid Connection;
            internal int World, Number;
            internal string Token;
            internal bool Granted,Consented;
            internal float Until;
            internal int Seq,Tech;
            internal bool HasTech,Prompted,Full,Extended;
            internal HashSet<int> Unlocked;
            internal readonly Queue<Plan106> Pending=new Queue<Plan106>();
            internal readonly Queue<string> Incoming=new Queue<string>();
            internal float FlushAt;
            internal bool HasCancel,Visible;
            internal readonly Queue<Receipt106> Receipts=new Queue<Receipt106>();
            internal readonly List<Plan106> Marks=new List<Plan106>();
            internal float RefreshAt,StockUntil;
            internal Dictionary<Tag,float> Stock;
        }
        private readonly Permit[] helpers=new Permit[OpeningProtocol.SeatCapacity], hosts=new Permit[OpeningProtocol.SeatCapacity];
        private int requestNumber;
        private struct AssistMessage {internal int Seat;internal Guid Connection;internal string Text;}
        private readonly Queue<AssistMessage> assists=new Queue<AssistMessage>();
        private void ClearAssists(){
            if(prompt!=null)prompt.Deactivate();
            displayed=null;prompt=null;
            foreach(var p in hosts)Close107(p);
            visitors107.Clear();seen107.Clear();watchingSeat107=-1;
            assists.Clear();Array.Clear(helpers,0,helpers.Length);Array.Clear(hosts,0,hosts.Length);
        }
        private void Tip(string cn,string en){
            var s=LocaleGT.T("房主 IP")=="Host IP"?en:cn;
            Show(s);
            if(Group!=null)Group.Notify(s,-1,"协作");
        }
        private bool Eligible(int i,int world,bool local){
            if(i<0 || i>=Size || i==me || world<0 || world>=255 || !Online(i) || !Paired(i) ||
                lanes[i]==null || !lanes[i].ControlReady108 || Disputed(world) || SeatOf(Mark,world)!=(local?me:i))return false;
            var w=ClusterManager.Instance.GetWorld(world);
            return w!=null && !w.IsModuleInterior && w.IsDiscovered && (local?Codec.LocalPlanet(world):ReadOnlyWorld(world));
        }
        private bool Live(Permit p,int i,bool local){
            return p!=null && p.Until>Time.realtimeSinceStartup && p.Connection==epochs[i] && Eligible(i,p.World,local);
        }
        internal bool CanAssist(int world){
            int i=SeatOf(Mark,world);
            return i>=0 && i<Size && hosts[i]!=null && hosts[i].World==world && hosts[i].Granted && Live(hosts[i],i,false);
        }
        private bool Post(int i,string verb,Permit p,string extra=""){
            if(inbox[i].Count>=8){Tip("协作队列已满，请稍后重试","Assist queue full. Retry later.");return false;}
            inbox[i].Enqueue(AssistPrefix+verb+"|"+p.World+"|"+p.Token+extra);next=0;return true;
        }
        private Permit NewPermit(int i,int world,string token){
            return new Permit{World=world,Token=token,Connection=epochs[i],Number=++requestNumber,Until=Time.realtimeSinceStartup+120};
        }
        private bool OwnSurface(int id){
            if(id<0 || id>=255 || SeatOf(Mark,id)!=me || !Codec.LocalPlanet(id))return false;
            var w=ClusterManager.Instance.GetWorld(id);
            return w!=null && !w.IsModuleInterior && w.IsDiscovered;
        }
        internal string AssistLabel(int id){
            if(!OwnSurface(id))return CanAssist(id)?"退出协作":null;
            bool pending=false;
            foreach(var p in helpers)if(p!=null && p.World==id){
                if(p.Granted)return "结束协作";
                pending=true;
            }
            return pending?"取消协作请求":"请求协作";
        }
        // Remove only unsent messages for this exact invitation, never public chat.
        private void StopPermit(int i,Permit[] side){
            var p=side[i];side[i]=null;
            var queue=inbox[i];
            string match="|"+p.World+"|"+p.Token;
            for(int n=queue.Count;n>0;n--){
                string msg=queue.Dequeue();
                if(!msg.StartsWith(AssistPrefix,StringComparison.Ordinal) || !msg.Contains(match))queue.Enqueue(msg);
            }
            queue.Enqueue(AssistPrefix+"stop"+match);next=0;
            if(side==hosts)ReleaseTool(p);
        }
        private void ReleaseTool(Permit p){
            Close107(p);
            if(p.Granted && SafeSwitch && ClusterManager.Instance.activeWorldId==p.World && !CanAssist(p.World))
                CancelCarriedTool.Prefix(p.World);
        }
        internal bool AssistCommand(string text){
            if(text=="/assist"){
                int id=ClusterManager.Instance.activeWorldId;
                if(!OwnSurface(id)){Tip("请在自己的星球上请求协作","Request help on your own planet.");return true;}
                int sent=0;
                for(int j=0;j<Size;j++){
                    if(!Eligible(j,id,true) || Live(helpers[j],j,true))continue;
                    var p=NewPermit(j,id,Guid.NewGuid().ToString("N"));p.Extended=true;
                    if(Post(j,"offer",p,"|369")){helpers[j]=p;sent++;}
                }
                if(sent==0)Tip("暂无可邀请的在线队友，请检查连接或已有协作。","No teammates available. Check connections and active requests.");
                else Tip("已邀请 "+sent+" 位队友，等待接受（2 分钟）","Invited "+sent+" teammates. Waiting up to 2 min.");
                return true;
            }
            if(text=="/revoke" || text=="/endassist" || text=="/leaveassist"){
                var side=text=="/leaveassist"?hosts:helpers;
                for(int j=0;j<Size;j++)if(side[j]!=null && (text=="/revoke" || side[j].World==ClusterManager.Instance.activeWorldId))
                    StopPermit(j,side);
                Tip(text=="/revoke"?"已撤销全部协作授权":"已结束本星球协作",text=="/revoke"?"All assistance permissions revoked.":"Planet assistance ended.");return true;
            }
            if(!text.StartsWith("/allow ",StringComparison.Ordinal) && !text.StartsWith("/deny ",StringComparison.Ordinal))return false;
            bool yes=text.StartsWith("/allow ",StringComparison.Ordinal);
            for(int j=0;j<Size;j++){
                var p=hosts[j];
                if(!Live(p,j,false) || p.Consented || text.Substring(yes?7:6)!=p.Number.ToString())continue;
                if(!yes){StopPermit(j,hosts);Tip("已拒绝协作","Request declined.");}
                else if(Post(j,"accept",p)){
                    p.Consented=true;
                    Tip("已接受，等待星球所有者同步科技和材料","Accepted. Waiting for research and materials.");
                }
                return true;
            }
            Tip("请求已失效","Request expired.");return true;
        }
        internal void AskWork(int cell,BuildingDef def,Tag material=default(Tag)){
            WorldCell t;
            if(!TryTarget(cell,out t) || !CanAssist(t.World))return;
            int i=SeatOf(Mark,t.World);var p=hosts[i];
            WorkType work=WorkType.Dig;int hash=0;
            if(def!=null){
                var e=ElementLoader.GetElement(material);
                if(!WorkTypeOf(def,out work) || e==null){Tip("只支持基础建筑","Basic blueprints only.");return;}
                hash=(int)e.id;
            }
            EnqueueWork(p,t,(int)work,hash);
        }
        private void ReceiveAssist(int i,string text){
            if(text.Length<=8192 && assists.Count<32)assists.Enqueue(new AssistMessage{Seat=i,Connection=epochs[i],Text=text});
        }
        private void ServiceAssists(){
            for(int i=0;i<Size;i++){
                if(helpers[i]!=null && !Live(helpers[i],i,true))helpers[i]=null;
                if(hosts[i]!=null && !Live(hosts[i],i,false)){
                    var old=hosts[i];hosts[i]=null;ReleaseTool(old);
                }
            }
            if(!SafeSwitch)return;
            try{Watch107();}catch(Exception e){Debug.LogWarning("[GT visitor] "+e.Message);}
            // Process withdrawals before applying queued orders on the game thread.
            while(assists.Count>0){
                var item=assists.Dequeue();
                if(item.Connection!=epochs[item.Seat])continue;
                try{HandleAssist(item.Seat,item.Text);}
                catch(Exception e){Debug.LogWarning("[GT Assist] packet "+e.Message);}
            }
            for(int i=0;i<Size;i++){
                PumpOrders(i);
                var grant=helpers[i];
                if(grant!=null && grant.Granted && inbox[i].Count==0 && Time.realtimeSinceStartup>=grant.RefreshAt)
                    Post(i,"stock",grant,PackStock(grant));
            }
        }
        private void HandleAssist(int from,string text){
            var a=text.Split('|');int world;Guid token;
            if(a.Length==3 && a[1]=="watch" && int.TryParse(a[2],out world)){Visitor107(from,world);return;}
            if(a.Length<4 || !int.TryParse(a[2],out world) || !Guid.TryParseExact(a[3],"N",out token))return;
            if(a[1]=="offer"){
                if(a.Length!=5 || a[4]!="369" || !Eligible(from,world,false) || hosts[from]!=null)return;
                var req=hosts[from]=NewPermit(from,world,a[3]);req.Extended=true;
                var name=ClusterManager.Instance.GetWorld(world).GetProperName();
                Tip(Player(from)+" 邀请你协助建设 "+name,Player(from)+" requests help on "+name);return;
            }
            bool task=a[1]=="task" || a[1]=="batch";
            bool local=task || a[1]=="accept" || (a[1]=="stop" && helpers[from]!=null && helpers[from].Token==a[3]);
            var p=local?helpers[from]:hosts[from];
            if(!Live(p,from,local) || p.Token!=a[3] || p.World!=world)return;
            if(a[1]=="stop"){
                if(local)helpers[from]=null;
                else{hosts[from]=null;ReleaseTool(p);}
                Tip(Player(from)+(p.Granted?" 已结束协作":local?" 已拒绝协作":" 已取消协作请求"),
                    Player(from)+(p.Granted?" ended assistance.":local?" declined.":" withdrew the request."));return;
            }
            if(a[1]=="accept" && !p.Granted){
                p.Granted=true;p.Until=Time.realtimeSinceStartup+1800;
                if(!Post(from,"ok",p,PackStock(p)))p.RefreshAt=0;
                Tip(Player(from)+" 已接受协作（30 分钟）",Player(from)+" accepted (30 min).");return;
            }
            if((a[1]=="ok" || a[1]=="stock") && p.Consented && a.Length==6 && a[5]=="368"){
                ReadStock(p,a);
                if(!p.Granted && p.Unlocked!=null){
                    p.Granted=true;p.Until=Time.realtimeSinceStartup+1800;
                    string name=ClusterManager.Instance.GetWorld(world).GetProperName();
                    Tip("可前往 "+name+" 协作建设（30 分钟）","You can now help build on "+name+" (30 min).");
                }
                return;
            }
            if(!p.Granted)return;
            if(!task){
                if(a[1]=="result" && (a.Length==6 || a.Length==8)){
                    int okCount,miss;
                    if(int.TryParse(a[4],out okCount) && int.TryParse(a[5],out miss) && ReceiptResult106(p,from,a,miss) && miss>0)
                        Tip("已执行 "+okCount+" 项，跳过 "+miss+" 项"+(miss>0?"，请检查位置、科技和材料":""),okCount+" applied, "+miss+" skipped"+(miss>0?". Check location, research and materials.":""));
                    return;
                }
                if(a[1]=="done" || a[1]=="skip"){
                    bool ok=a[1]=="done";
                    Tip(ok?"工单已放置":"未能放置工单，请检查位置、科技或材料",ok?"Order placed.":"Check location, research or materials.");
                }
                return;
            }
            int seq;
            if((a[1]=="task"?a.Length!=9:a.Length!=6) || !int.TryParse(a[4],out seq) || seq<=p.Seq)return;
            p.Seq=seq;
            string[] entries=a[1]=="task"?new[]{string.Join(",",a,5,4)}:a[5].Split(';');
            if(entries.Length>64 || p.Incoming.Count+entries.Length>4096 || p.Receipts.Count>=4096){
                Post(from,"result",p,"|0|"+entries.Length+"|"+seq+"|0");return;
            }
            p.Receipts.Enqueue(new Receipt106{Seq=seq,Count=entries.Length});
            foreach(string entry in entries)p.Incoming.Enqueue(entry);
        }
    }
 }
}
