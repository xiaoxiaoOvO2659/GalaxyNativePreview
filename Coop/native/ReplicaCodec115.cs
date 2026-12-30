using System;
using System.IO;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class PairRoom {
        // One planet, in the same format as a complete (non-delta) view. Keep
        // the requested layers local until the wire header is actually written.
        private int appliedLayers115;
        internal bool ReplicaActive115 {get;private set;}

        private static void CheckLayers115(int mask){
            if(mask<=0 || mask>Everything || ((mask&Detail)!=0 && (mask&(SolidLayer|Fluid))==0))
                throw new InvalidDataException("星球订阅图层不一致");
        }
        internal byte[] CaptureReplica115(int world,int mask){
            CheckLayers115(mask);
            if(!fourCodec || !ValidFour(replica) || SceneBusy || FourStaged || ownerBuffer!=null ||
               move!=null || world<0 || world>=byte.MaxValue || SeatOf(replica,world)<0)
                throw new InvalidDataException("星球归属与存档不匹配");
            var src=ClusterManager.Instance.GetWorld(world);
            if(src==null || src.IsModuleInterior || four.Disputed(world) ||
               (SeatOf(replica,world)!=replica.FourSeat && (!binding.IsCrewless(world) ||
                Components.LiveMinionIdentities.GetWorldItems(world).Count!=0)))
                throw new InvalidDataException("订阅场景归属改变");

            // A normal publication may still be compressing on another thread.
            // Never reuse its buffer or the incremental cache from another owner.
            var oldIndex=captureIndex;
            var previousAudit=auditPublication;
            int previousHeader=headerBytes;
            using(var packet=new MemoryStream())
            using(var index=new CaptureIndex(SaveLoader.Instance.saveManager)){
                try{
                    captureIndex=index;ownerBuffer=packet;auditPublication=true;
                    CapturePlanet(src,false,WireLife(mask,true));
                    if(packet.Length>SnapshotCodec.Limit)throw new InvalidDataException("星球快照大小异常");
                    return packet.ToArray();
                }finally{
                    ownerBuffer=null;captureIndex=oldIndex;
                    auditPublication=previousAudit;headerBytes=previousHeader;
                }
            }
        }

        // The source here is the planet's old owner in this save, not the
        // player that supplied a better copy. Rights change only after staging.
        internal void StartReplica115(int world,byte[] data,int source){
            if(!fourCodec || !ValidFour(replica) || !replica.Crewless || ReplicaActive115 ||
               SceneBusy || FourStaged || move!=null || world<0 || world>=byte.MaxValue ||
               source<0 || source>=replica.FourHomes.Length || source==replica.FourSeat ||
               SeatOf(replica,world)!=source || four.DisputedForImport117(world) || !binding.IsCrewless(world) ||
               Components.LiveMinionIdentities.GetWorldItems(world).Count!=0)
                throw new InvalidDataException("拒绝覆盖本地或忙碌星球");
            if(data==null || data.Length<17 || data.Length>SnapshotCodec.Limit ||
               BitConverter.ToInt32(data,0)!=0x38504E4F || BitConverter.ToInt32(data,4)!=world)
                throw new InvalidDataException("订阅星球不匹配");
            var target=ClusterManager.Instance.GetWorld(world);
            if(target==null || target.IsModuleInterior || target.WorldSize.x!=BitConverter.ToInt32(data,8) ||
               target.WorldSize.y!=BitConverter.ToInt32(data,12))
                throw new InvalidDataException("星球边界不一致");
            CheckLayers115(LocalLife(data[16]));
            var work=new PreviewWork(world);
            // A donor's regional baseline can never be used to skip local cells.
            work.Steps=PlanetSteps(target,data,false,data[16],null,work).GetEnumerator();
            destination=target;fourSource=source;previewWorld=world;previewWork=work;
            ReplicaActive115=true;
        }
        internal bool AdvanceReplica115(){
            if(!ReplicaActive115)throw new InvalidOperationException("订阅场景归属改变");
            try{
                if(!PreviewOwned(previewWorld))throw new InvalidDataException("订阅场景归属改变");
                if(previewWork!=null)AdvancePreview();
                else if(staged!=null)TickScene();
                if(previewWork!=null || staged!=null)return false;
                ReplicaActive115=false;
                return true;
            }catch{
                ReplicaActive115=false;
                staged=null;slicedPreview=false;createdPreview=false;
                DiscardPreview();
                throw;
            }
        }
    }
 }
}
