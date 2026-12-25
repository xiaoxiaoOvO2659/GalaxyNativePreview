using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        private sealed partial class Pipe {
            internal int Ask,Requested,Known;
            internal bool Dirty=true,RetryFirstPlan,ForceFull;
            internal int RequestedBasis;
            internal ViewRequest Awaiting,ToCapture;
            internal byte[] Previous;
            internal Task<SnapshotCodec.Frame> Packing;
        }
        internal long ViewRx,ViewTx,ViewPackets;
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
            if(p.RetryFirstPlan){
                p.RetryFirstPlan=false;
                WriteRequest(w,p.Ask,p.RequestedBasis,p.Awaiting);
                return;
            }
            if(p.Awaiting!=null || !p.Dirty){w.Write(0);return;}
            var plan=new ViewRequest();
            foreach(int id in Published(Mark,seat)){
                int mask=Due(id,p.Ask==0,true);
                if(mask!=0)plan.Layers.Add(id,mask);
            }
            p.Dirty=false;p.Awaiting=plan;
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
            if(serial!=checked(p.Requested+1) || (known!=0 && known!=p.Requested) ||
                p.Packing!=null || p.Send!=null || p.ToCapture!=null)
                throw new InvalidDataException("订阅请求或基准序号异常");
            var plan=new ViewRequest();
            for(int j=0;j<n;j++){
                int id=r.ReadByte(),mask=r.ReadByte();
                if(id==255 || mask==0 || mask>Everything || ((mask&Detail)!=0 && (mask&3)==0) || plan.Layers.ContainsKey(id))
                    throw new InvalidDataException("订阅图层无效");
                // Ownership may have changed while the request was in flight.
                // CaptureFour always intersects these ids with our current ownership.
                plan.Layers.Add(id,mask);
            }
            p.Requested=serial;p.Known=known;p.ToCapture=plan;
        }
        private void CaptureView(){
            for(int k=0;k<Size;k++){
                int i=captureCursor++%Size;var p=links[i];
                if(i==me || !Online(i) || p.ToCapture==null)continue;
                float start=Time.realtimeSinceStartup;
                p.Packing=Codec.CaptureFour(p.Known==0?null:p.Previous,p.Known,p.ToCapture);
                LastCost=(Time.realtimeSinceStartup-start)*1000;
                p.ToCapture=null;return;
            }
        }
        private void CompleteViews(){
            foreach(var p in links){
                if(p==null || p.Packing==null || !p.Packing.IsCompleted)continue;
                var f=p.Packing.GetAwaiter().GetResult();p.Packing=null;
                p.Send=new Frame{Seat=me,Version=p.Requested,Body=f.Bytes,Hash=f.Hash,Base=f.Delta?p.Known:0};
                p.Previous=f.Next.Length<=CacheLimit?f.Next:null;
            }
        }
        private void FinishView(){
            int i=decodingSeat;
            if(i<0 || instance==Guid.Empty || decodingPipe!=links[i])return;
            var p=links[i];LastView=Time.realtimeSinceStartup;
            foreach(var entry in p.Awaiting.Layers)if(!rejectedViews.Contains(entry.Key))Timer(entry.Key).Last=LastView;
            p.Delivered=p.Ask;
            confirmed[i]=true;ViewPackets++;p.Awaiting=null;
            if(Codec.RefreshedHistory){
                checkNote=Player(i,8)+" · 订阅历史不同，已按所有者进度更新只读副本。";
                Show(checkNote);
            }else if(checkNote!=null && checkNote.StartsWith("正在核对",StringComparison.Ordinal))
                checkNote=null;
            decodingSeat=-1;decodingPipe=null;
        }
    }
 }
}
