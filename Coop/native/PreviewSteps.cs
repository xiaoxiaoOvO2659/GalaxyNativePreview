using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Clock=System.Diagnostics.Stopwatch;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class PairRoom {
        // One bounded in-flight preview for the existing receiver. No Unity objects
        // or live codec state escape to the worker, and no receipt advances here.
        private sealed class PreviewWork {
            internal readonly int World;
            internal IEnumerator<int> Steps;
            internal long Deadline;
            private int probes;
            internal PreviewWork(int id){World=id;}
            internal bool Expired {get{return Clock.GetTimestamp()>=Deadline;}}
            internal bool Pause(){return (++probes&31)==0 && Expired;}
        }
        private PreviewWork previewWork;
        private int previewWorld;
        private bool slicedPreview,createdPreview;
        private static Task<List<SceneEntry>> UnpackPreview(byte[] data,int offset,int size,int limit){
            var task=Task.Run(()=>{
                using(var stream=new MemoryStream(data,offset,size,false))
                using(var packed=new BinaryReader(stream))return ReadRows(packed,limit);
            });
            // Closing the room can discard a queued read without waiting on the game thread.
            task.ContinueWith(t=>GC.KeepAlive(t.Exception),TaskContinuationOptions.OnlyOnFaulted);
            return task;
        }
        private void DiscardPreview(){
            var work=previewWork;previewWork=null;
            if(work!=null)work.Steps.Dispose();
        }
        private bool PreviewOwned(int id){
            return destination!=null && destination.id==id && destination==ClusterManager.Instance.GetWorld(id) &&
                !four.Disputed(id) && SeatOf(replica,id)==fourSource && PeerPlanet(replica,id) &&
                binding.IsCrewless(id) && Components.LiveMinionIdentities.GetWorldItems(id).Count==0;
        }
        // Do not amplify a long frame by scheduling more work on the next one.
        private long previewUntil;
        private long PreviewDeadline(){
            if(previewUntil!=0)return previewUntil;
            // A partially applied world cannot be saved. Finish the current
            // preview faster under freight pressure without lifting SaveBarrier.
            double seconds=UnityEngine.Application.isBatchMode || (four!=null && four.PipePressure) ? .014 : .0058;
            return Clock.GetTimestamp()+(long)(Clock.Frequency*seconds);
        }
        private void AdvancePreview(){
            var work=previewWork;
            try{
                if(!PreviewOwned(work.World))throw new InvalidDataException("订阅场景归属改变");
                work.Deadline=PreviewDeadline();
                if(work.Steps.MoveNext()){
                    if(work.Steps.Current==0)return;
                    stagedRoots=work.Steps.Current;
                }else stagedRoots=0;
                DiscardPreview();
                if(staged==null)CommitScene();
                else if(slicedPreview && !work.Expired && UnityEngine.Time.realtimeSinceStartup>=stageAt){
                    // Spend only the remainder of this slice. Never bypass a destruction fence.
                    previewUntil=work.Deadline;
                    try{TickScene();}finally{previewUntil=0;}
                }
            }catch(Exception ex){
                // A takeover must report failure to its caller, not queue an
                // ordinary retry against a publisher who may still be offline.
                if(ReplicaActive115)throw;
                RejectPreview(work.World,ex);
            }
        }
        private void RejectPreview(int id,Exception error){
            DiscardPreview();
            if(!ViewFault(error))throw error;
            // Leave other worlds queued and request a fresh base for just this one.
            staged=null;slicedPreview=false;
            four.RetryWorld(id,fourSource,error);
        }
    }
 }
}
