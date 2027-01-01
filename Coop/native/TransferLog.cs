using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Local diagnostics only. Never acknowledge, recreate or reconcile an object from this file.
    internal sealed class TransferLog {
        private readonly string file;
        private static readonly object disk=new object();
        private static Task tail=Task.FromResult(0);
        internal volatile string[] Rows=new string[0];
        internal volatile bool Failed;
        internal TransferLog(Guid room,int seat){
            try{file=Path.Combine(FreightRoot,"TransferLog",room.ToString("N")+"-"+seat+".txt");Queue(null);}
            catch(Exception ex){Failed=true;Debug.LogWarning("[GT log] "+ex.Message);}
        }
        internal void Note(Guid id,int from,int to,string type,string state,string reason=""){
            try{
                if(id==Guid.Empty || file==null || from<0 || from>=OpeningProtocol.SeatCapacity || to<0 || to>=OpeningProtocol.SeatCapacity)return;
                string why=(reason??"").Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');
                string detail=string.Join("\t",new[]{id.ToString("N"),from.ToString(),to.ToString(),type,state,why.Substring(0,Math.Min(240,why.Length))});
                Queue(System.DateTime.Now.ToString("MM-dd HH:mm:ss")+"\t"+detail,
                    (type=="火箭在轨交割" && state=="对方已签收" ||
                     type=="管道运输" && (state=="已输出" || state=="已手动释放"))?"\t"+detail:null);
            }catch(Exception){Failed=true;}
        }
        void Queue(string line,string acknowledged=null){
            lock(disk)tail=tail.ContinueWith(_=>{
                try{
                    var data=Rows.ToList();
                    if(line==null){
                        if(File.Exists(file) && new FileInfo(file).Length<=512*1024){
                            foreach(var row in File.ReadLines(file).Take(256)){
                                var v=row.Split('\t');Guid id;int x,y;
                                if(v.Length==7 && row.Length<512 && Guid.TryParseExact(v[1],"N",out id) &&
                                    int.TryParse(v[2],out x) && int.TryParse(v[3],out y) && x>=0 && x<OpeningProtocol.SeatCapacity && y>=0 && y<OpeningProtocol.SeatCapacity)data.Add(row);
                            }
                        }
                        Rows=data.ToArray();return;
                    }
                    // A reconnect can replay the same receipt. Coalesce only
                    // the diagnostic row, never the transport acknowledgement.
                    if(acknowledged!=null && !Failed && data.Any(row=>row.EndsWith(acknowledged,StringComparison.Ordinal)))return;
                    data.Insert(0,line);
                    Rows=data.Take(256).ToArray();
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    string tmp=file+".new";
                    File.WriteAllLines(tmp,Rows);
                    if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
                    Failed=false;
                }catch(Exception){Failed=true;}
            },TaskScheduler.Default);
        }
    }
    internal static TransferLog Transfers {get{return four==null?null:four.LogBook;}}
    private sealed partial class FourSession {
        internal readonly TransferLog LogBook;
        internal string Trouble(int i){return i>=0 && i<Size && lanes[i]!=null?lanes[i].PausedReason:null;}
        internal void SelectIssue(int i){if(Trouble(i)!=null)reviewFrom=i;}
    }
    internal static string LaneIssue(int i){return four==null?null:four.Trouble(i);}
    internal static void ReviewIssue(int i){if(four!=null)four.SelectIssue(i);}
    private sealed partial class PairRoom {
        private void TrackTransfer(Ledger entry,bool incoming,string state,string why=""){
            if(!fourLane || four==null || entry==null)return;
            try{
                byte[] b=entry.Cargo??new byte[0];
                bool inOrbit=IsOrbitRocket118(b) || (incoming && IsTicket(b) && laneCabin!=null && laneCabin.Length>=28 &&
                    laneCabin.Take(16).SequenceEqual(entry.Id.ToByteArray()) && BitConverter.ToInt32(laneCabin,24)==OrbitRocketCode118);
                string type=inOrbit?"火箭在轨交割":IsPipe(b)?"管道运输":IsPassage(b)?"人员传送":IsRocket(b)?"火箭运输":
                    IsTicket(b)||IsCabin(b)?"载具或人员":IsDock(b)?"对接货物":"运输货物";
                if(incoming && IsPipe(b) && state=="到站已保存")state="已到站";
                int local=replica.FourSeat;
                four.LogBook.Note(entry.Id,incoming?peerSeat:local,incoming?local:peerSeat,type,state,why);
            }catch(Exception ex){Debug.LogWarning("[GT log] "+ex.Message);}
        }
    }
 }
 public sealed partial class SteamLobby {
    private bool transferPage;
    private int transferIndex;
    private string transferDetail;
    private NativeMod.TransferLog shownLog;
    private void DrawTransfers(){
        var log=NativeMod.Transfers;
        if(log==null){transferPage=false;return;}
        if(shownLog!=log){shownLog=log;transferIndex=0;transferDetail=null;}
        var rows=log.Rows;
        int count=NativeMod.FourMarker.FourHomes.Length;
        int issue=Enumerable.Range(0,count).FirstOrDefault(i=>NativeMod.LaneIssue(i)!=null);
        string reason=NativeMod.LaneIssue(issue);
        if(Hit(new Rect(16,105,122,35),transferDetail==null?"返回存档":"返回记录",tile,light,14)){
            if(transferDetail==null)transferPage=false;else transferDetail=null;
            return;
        }
        if(reason!=null){
            if(Hit(new Rect(146,105,238,35),LocaleGT.T("处理异常")+" · "+NativeMod.Player(issue,9),plum,light,14)){
                NativeMod.ReviewIssue(issue);hiddenSafety=hiddenReview=confirmReview=confirmGoods=null;deferredReviews370.Clear();transferPage=false;return;
            }
        }else Text(new Rect(148,105,220,35),"交割记录",light,16,TextAnchor.MiddleCenter);
        if(Hit(new Rect(391,105,135,35),"已搁置货物",tile,light,14)){
            if(NativeMod.HeldGoods().Length>0)queuePanel=true;
            else SetStatus(LocaleGT.T("没有搁置的货物"));
        }
        if(transferDetail!=null){
            string[] v=transferDetail.Split('\t');
            Band(151,v[4],v[0]);
            Text(new Rect(24,197,490,32),"ID  "+v[1],mint,15);
            int a=int.Parse(v[2]),b=int.Parse(v[3]);
            if(a<count && b<count)Text(new Rect(24,230,490,35),NativeMod.Player(a,11)+"  →  "+NativeMod.Player(b,11)+"    "+LocaleGT.T(v[5]),light,16);
            string[] steps=rows.Where(r=>r.Contains("\t"+v[1]+"\t")).Take(4).Reverse()
                .Select(r=>LocaleGT.T(r.Split('\t')[5])).ToArray();
            Text(new Rect(24,266,490,43),string.Join(" → ",steps),mint,14);
            Text(new Rect(24,310,490,68),v[6].Length==0?"历史记录仅供查询，当前状态以本次存档为准。":v[6],v[6].Length==0?muted:amber,14);
            if(Hit(new Rect(16,382,510,39),CopyText("复制交割编号"),tile,mint,14))CopyValue(v[1],"复制交割编号");
        }else{
            int last=Math.Max(0,(rows.Length-1)/5);
            transferIndex=Mathf.Clamp(transferIndex,0,last);
            if(Hit(new Rect(16,151,70,31),"‹",tile,light))transferIndex=Math.Max(0,transferIndex-1);
            if(Hit(new Rect(456,151,70,31),"›",tile,light))transferIndex=Math.Min(last,transferIndex+1);
            Text(new Rect(90,151,360,31),LocaleGT.T("近期交割动态")+"   "+(transferIndex+1)+" / "+(last+1),light,14,TextAnchor.MiddleCenter);
            if(rows.Length==0)Caption(new Rect(24,233,490,73),"暂无交割动态。发生交割后，点击记录查看详情。");
            for(int j=0;j<5 && transferIndex*5+j<rows.Length;j++){
                var row=rows[transferIndex*5+j];var v=row.Split('\t');int y=188+47*j;
                int a=int.Parse(v[2]),b=int.Parse(v[3]);if(a>=count || b>=count)continue;
                Block(new Rect(16,y,510,44),well);
                Text(new Rect(23,y,351,22),NativeMod.Player(a,8)+" → "+NativeMod.Player(b,8)+"   "+LocaleGT.T(v[4]),light,14);
                Text(new Rect(23,y+20,350,21),v[0]+"    #"+v[1].Substring(0,8),muted,13);
                if(Hit(new Rect(376,y+4,143,36),v[5],tile,mint,13))transferDetail=row;
            }
        }
        Text(new Rect(21,427,323,60),log.Failed?"记录读写失败，交割照常运行。":reason??"待签收会自动续传。异常可重试、继续、搁置或删除。",reason!=null || log.Failed?amber:muted,14);
        if(KeyButton(new Rect(352,438,174,41),"重建交割关系"))OpenRebuild372(-1);
    }
 }
}
