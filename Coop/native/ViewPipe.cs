using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        private sealed partial class Pipe {
            internal int Ask,Requested,Known;
            internal int HistoryLength120,PackingLength120;
            internal string Head120,PackingHead120;
            internal string Header120(string history){
                if(Known==0)return history;
                var header=Compact120(history,Previous==null?0:HistoryLength120,Head120);
                if(header==null)Known=0;
                return header??history;
            }
            internal bool Audit;
            internal System.Collections.Generic.Dictionary<int,RegionView> Regions;
            internal readonly System.Collections.Generic.HashSet<int> ChangedSince=new System.Collections.Generic.HashSet<int>();
            internal readonly System.Collections.Generic.HashSet<int> MissingBaseline=new System.Collections.Generic.HashSet<int>();
            internal bool Dirty=true,RetryFirstPlan,ForceFull;
            internal int RequestedBasis;
            internal ViewRequest Awaiting,ToCapture,PackingPlan;
            internal float PackAfter,ViewProgress104;
            internal int Retries104;
            internal byte[] Previous,DecodedBasis;
            internal int BackgroundCursor,ActiveBurst;
            internal float Published115;
            internal Task<SnapshotCodec.Frame> Packing;
        }
        internal long ViewRx,ViewTx,ViewPackets,SharedCaptures,SharedPacks,RawPublished,PackedPublished;
        internal float Rate,LastCost,LastView=-1;
        private long rateStart;
        private float rateAt;
        private int captureCursor;
        private void UpdateRate(float now){
            if(now-rateAt<3)return;
            long count=ViewRx+ChangeRx;
            foreach(var lane in lanes)if(lane!=null)count+=lane.PortraitReceived;
            Rate=(count-rateStart)/(1024f*(now-rateAt));rateStart=count;rateAt=now;
        }
        // One outstanding pull per peer. A new request acknowledges a completed
        // view only. Freight receipts always travel on the original durable lane.
        private void WritePlan(BinaryWriter w,int seat){
            var p=links[seat];
            // Only a stalled wire request can expire. Never cancel decoding or a staged scene.
            float now=Time.realtimeSinceStartup;
            if(p.Awaiting!=null && ready[seat]==null && decodingPipe!=p &&
                now-p.ViewProgress104 >= (p.ForceFull?5f:LobbyRoute(seat)?90f:30f)){
                p.Retries104++;
                Debug.LogWarning("[GT view] stalled P"+(seat+1)+" seq="+p.Ask+" bytes="+p.Read+" requesting full view");
                foreach(int id in p.Awaiting.Layers.Keys)
                    if(SeatOf(Mark,id)==seat && !Disputed(id)){
                        // The timeout can itself exceed the retry window. Start
                        // a new cooldown from this failure, so another planet
                        // on this same link can get the next transfer slot.
                        if(p.MissingBaseline.Add(id))Timer(id).Manual=true;
                        else if(!Timer(id).Manual){
                            delayedViews[id]=seat;
                            retryWorldAt[id]=now+30;
                        }
                    }
                p.Awaiting=null;p.Receive=null;p.Read=0;p.RetryFirstPlan=false;p.Dirty=true;p.ForceFull=true;
            }
            if(p.RetryFirstPlan){
                p.RetryFirstPlan=false;
                WriteRequest(w,p.Ask,p.RequestedBasis,p.Awaiting);
                return;
            }
            if(p.Awaiting!=null || !p.Dirty){w.Write(0);return;}
            var plan=new ViewRequest();
            var ids=Published(Mark,seat).Where(id=>!Disputed(id)).ToArray();
            int focus=ClusterManager.Instance.activeWorldId;
            // A retry owns one pull. Other due or manually requested layers keep their timers.
            int repair=-1;
            foreach(int id in ids)if(p.MissingBaseline.Contains(id) && Timer(id).Manual && Views.Rule(id).Mask!=0){
                repair=id;p.ForceFull=true;break;
            }
            // Bootstrap and manual pulls retain all selected layers. Separate a busy
            // foreground world from overdue background work without starving it.
            bool batch=LocaleGT.Auto && ids.Length>1 && p.Ask>0 && !p.ForceFull && !ids.Any(id=>Timer(id).Manual);
            int chosen=-1;
            if(batch){
                if(p.ActiveBurst<2 && ids.Contains(focus) && Due(focus,false,false)!=0)chosen=focus;
                else for(int k=0;k<ids.Length;k++){
                    int pos=(p.BackgroundCursor+k)%ids.Length;
                    if(ids[pos]==focus || Due(ids[pos],false,false)==0)continue;
                    chosen=ids[pos];p.BackgroundCursor=(pos+1)%ids.Length;break;
                }
                if(chosen<0 && ids.Contains(focus) && Due(focus,false,false)!=0)chosen=focus;
                p.ActiveBurst=chosen==focus?Math.Min(2,p.ActiveBurst+1):0;
            }
            p.Audit=p.ForceFull || p.Ask%12==0;
            p.Dirty=false;
            foreach(int id in ids){
                if(repair>=0 && id!=repair){if(Due(id,false,false)!=0)p.Dirty=true;continue;}
                if(batch && id!=chosen){if(Due(id,false,false)!=0)p.Dirty=true;continue;}
                if(Timer(id).Manual)p.Audit=true;
                int mask=Due(id,p.Ask==0,true);
                if(mask!=0)plan.Layers.Add(id,WireLife(mask,lanes[seat]!=null && lanes[seat].SplitPlants));
            }
            p.Awaiting=plan;p.ViewProgress104=now;
            p.Ask=checked(p.Ask+1);
            // Never invalidate a delta while an earlier response is still in flight.
            p.RequestedBasis=p.ForceFull || p.Ask==1?0:basisVersion[seat];
            p.ForceFull=false;
            WriteRequest(w,p.Ask,p.RequestedBasis,plan);
        }
        private static void WriteRequest(BinaryWriter w,int serial,int basis,ViewRequest plan){
            w.Write(serial);w.Write(basis);w.Write(checked((byte)plan.Layers.Count));
            foreach(var entry in plan.Layers){w.Write(checked((byte)entry.Key));w.Write((byte)entry.Value);}
        }
        private void ReadPlan(BinaryReader r,int seat){
            int serial=r.ReadInt32();if(serial==0)return;
            var p=links[seat];
            int known=r.ReadInt32(),n=r.ReadByte();
            // Consume the bounded plan even when a layer is stale. Never skip the ledger after it.
            bool stale=serial<=p.Requested;
            bool full=!stale && serial-1!=p.Requested || (known!=0 && known!=p.Requested) ||
                p.Packing!=null || (p.Send!=null && known!=0) || p.ToCapture!=null;
            var plan=new ViewRequest();
            for(int j=0;j<n;j++){
                int id=r.ReadByte(),mask=r.ReadByte();
                if(id==255 || mask==0 || mask>Everything || ((mask&Detail)!=0 && (mask&3)==0) || plan.Layers.ContainsKey(id))
                {
                    PairRoom.ViewWarning("layer P"+(seat+1),new InvalidDataException("订阅图层无效"));
                    continue;
                }
                // Ownership may have changed while the request was in flight.
                // CaptureFour always intersects these ids with our current ownership.
                plan.Layers.Add(id,mask);
            }
            if(stale)return;
            if(full){
                PairRoom.ViewWarning("baseline P"+(seat+1),new InvalidDataException("订阅请求或基准序号异常"));
                known=0;
            }
            // A verified full refresh can supersede an incomplete read-only stream.
            if(p.Send!=null){p.Send=null;p.Offset=0;}
            p.Requested=serial;p.Known=known;p.ToCapture=plan;
            // This is the receiver's pull, independent of the sender's own
            // viewing preferences. Never put spendable goods in a replayable view.
            if(!p.ChatOnly117 && lanes[seat]!=null)
                foreach(var node in warpNodes)
                    if(!node.Local && plan.Layers.ContainsKey(node.From) &&
                       SeatOf(Mark,node.From)==me && SeatOf(Mark,node.To)==seat)
                        lanes[seat].PullBins(node);
        }
        internal static string Compact120(string history,int length,string head){
            // Only a matching acknowledged frame can anchor a shortened header.
            if(length<32 || length%32!=0 || history.Length<length || head==null || head.Length!=32 ||
               string.CompareOrdinal(history,length-32,head,0,32)!=0)return null;
            return length<=64?history:history.Substring(0,32)+history.Substring(length-32);
        }
        private void CaptureView(){
            for(int k=0;k<Size;k++){
                int i=captureCursor++%Size;var p=links[i];
                if(i==me || !Online(i) || p.ToCapture==null || p.Packing!=null || Time.realtimeSinceStartup<p.PackAfter)continue;
                float start=Time.realtimeSinceStartup;
                try{
                    int prefix;
                    string history=Mark.FourHistory;
                    string header=p.ToCapture.Header120=p.Header120(history);
                    // A manual/full request sharing this capture also requires a fresh object pass.
                    p.ToCapture.AuditObjects=links.Any(q=>q!=null && q.ToCapture!=null && q.Known==0 &&
                        q.ToCapture.Layers.Count==p.ToCapture.Layers.Count && p.ToCapture.Layers.All(x=>q.ToCapture.For(x.Key)==x.Value));
                    var raw=Codec.CaptureFour(p.ToCapture,out prefix);
                    p.ToCapture.Header120=null;
                    var plan=p.ToCapture;
                    // These tasks and their immutable output are shared only inside this capture.
                    // Each recipient still owns its own send offset, version and confirmation.
                    Pipe packed=null;
                    for(int j=0;j<Size;j++){
                        var q=links[j];
                        if(j==me || q.ToCapture==null || q.Packing!=null || !Online(j) || start<q.PackAfter ||
                            q.ToCapture.Layers.Count!=plan.Layers.Count || plan.Layers.Any(x=>q.ToCapture.For(x.Key)!=x.Value))continue;
                        if(q!=p && q.Header120(history)!=header)continue;
                        q.PackingLength120=history.Length;
                        q.PackingHead120=history.Substring(history.Length-32);
                        if(packed!=null && packed.Known==q.Known && (q.Known==0 || ReferenceEquals(packed.Previous,q.Previous))){
                            q.Packing=packed.Packing;SharedPacks++;
                        }else{
                            q.Packing=PlanetDelta.Pack(raw.Array,raw.Count,prefix,q.Known==0?null:q.Previous,q.Known);
                            if(packed==null)packed=q;
                        }
                        q.Published115=GameClock.Instance.GetTimeInCycles();
                        q.PackingPlan=q.ToCapture;q.ToCapture=null;
                        if(j!=i)SharedCaptures++;
                    }
                }
                catch(Exception ex){PairRoom.ViewWarning("capture P"+(i+1),ex);p.PackAfter=Time.realtimeSinceStartup+5;continue;}
                LastCost=(Time.realtimeSinceStartup-start)*1000;
                return;
            }
        }
        private void CompleteViews(){
            foreach(var p in links){
                if(p==null || p.Packing==null || !p.Packing.IsCompleted)continue;
                // A newer request can replace the plan while compression is still running.
                if(p.ToCapture!=null){
                    if(p.Packing.IsFaulted)GC.KeepAlive(p.Packing.Exception);
                    p.Packing=null;p.PackingPlan=null;continue;
                }
                SnapshotCodec.Frame f;
                try{f=p.Packing.GetAwaiter().GetResult();}
                catch(Exception ex){
                    PairRoom.ViewWarning("packing",ex);
                    p.Packing=null;p.ToCapture=p.PackingPlan;p.Known=0;
                    p.PackAfter=Time.realtimeSinceStartup+5;continue;
                }
                p.Packing=null;p.PackingPlan=null;
                p.Send=new Frame{Seat=me,Version=p.Requested,Body=f.Bytes,Hash=f.Hash,Base=f.Delta?p.Known:0,Source115=p.Published115};
                RawPublished+=f.Original;PackedPublished+=f.Bytes.Length;
                p.HistoryLength120=p.PackingLength120;p.Head120=p.PackingHead120;
                p.Previous=f.Next.Length<=CacheLimit?f.Next:null;
            }
        }
        private void FinishView(){
            int i=decodingSeat;
            if(i<0 || instance==Guid.Empty || decodingPipe!=links[i]){decodingPipe=null;decodingSeat=-1;return;}
            var p=links[i];bool applied=false;
            foreach(var entry in p.Awaiting.Layers)if(!rejectedViews.Contains(entry.Key)){
                LastView=Time.realtimeSinceStartup;applied=true;
                p.MissingBaseline.Remove(entry.Key);
                p.LiveBaseline117[entry.Key]=p.Ask;
                Timer(entry.Key).Last=LastView;delayedViews.Remove(entry.Key);
                Confirm106(i,entry.Key,p.Ask,entry.Value);
            }
            p.ChangedSince.Clear();
            foreach(var id in rejectedViews)p.ChangedSince.Add(id);
            p.Regions=null;
            p.Delivered=p.Ask;
            confirmed[i]=true;ViewPackets++;p.Awaiting=null;
            if(Codec.RefreshedHistory && applied){
                checkNote=Player(i,8)+" · 订阅历史不同，已按所有者进度更新只读副本。";
                Show(checkNote);
            }else if(checkNote!=null && checkNote.StartsWith("正在核对",StringComparison.Ordinal))
                checkNote=null;
            decodingSeat=-1;decodingPipe=null;
        }
    }
 }
}
