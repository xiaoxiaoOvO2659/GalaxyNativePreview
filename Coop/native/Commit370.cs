using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        // Set only when a native mutation cannot be proven reversible. Do not tear
        // down transports or publish a receipt for that partially mutated world.
        internal bool LocalUnsafe370;
        private int parkCursor370;
        private void RetryParked370(){
            if(LocalUnsafe370 || ClosingRoom || retiring>=0)return;
            for(int k=0;k<Size;k++){
                int i=parkCursor370;
                parkCursor370=(i+1)%Size;
                if(lanes[i]!=null && lanes[i].RetryWrite370())return;
            }
        }
    }
    private sealed partial class PairRoom {
        internal bool Unsafe370,Parked370;
        private string persistDigest370,parkStamp370;
        private bool cleanupFailed370,automaticArrival370;
        private Guid failedArrival370;

        // Only a completed in-memory stage can yield the single native writer.
        // Other saves now contain both the applied scene AND the staged book.
        // The network still reads durable, never writing, until the head is flushed.
        private void ParkWrite370(Guid id){
            if(!fourLane || !pendingPersist || committing!=this || writing==null || four==null)return;
            if(!Parked370){
                parkStamp370=LaneStamp();
                if(string.IsNullOrEmpty(parkStamp370))return;
                if(replica.ParkedBooks370==null || replica.ParkedBooks370.Length!=Math.Max(4,replica.FourHomes.Length))
                    replica.ParkedBooks370=new string[Math.Max(4,replica.FourHomes.Length)];
                replica.ParkedBooks370[peerSeat]=parkStamp370;
                Parked370=true;
                Debug.LogWarning("[Galaxy 370] parked write P"+(peerSeat+1)+" "+id);
                Show(LocaleGT.T("此笔交割等待写入，其他路线可用")+" · "+id.ToString("N").Substring(0,8));
            }
            committing=null;
        }
        internal bool RetryWrite370(){
            if(!Parked370 || Unsafe370 || committing!=null || Time.realtimeSinceStartup<retryPersistAt)return false;
            if(!SameScene() || !pendingPersist || writing==null || LaneStamp()!=parkStamp370){
                ProtectScene370(new IOException(LocaleGT.T("暂存交割与当前档不符，请重读安全档")));
                return true;
            }
            try{
                if(CurrentHead()!=head)throw new InvalidDataException("交割记录不同");
            }catch(Exception e){
                if(!ViewFault(e))throw;
                retryPersistAt=Time.realtimeSinceStartup+10;
                ViewWarning("parked journal P"+(peerSeat+1),e);
                return true;
            }
            committing=this;
            CommitTick();
            return true;
        }
        private void FinishPark370(Guid id){
            ClearParkMarker370();
            if(!Parked370)return;
            Parked370=false;parkStamp370=null;
            Debug.Log("[Galaxy 370] resumed write P"+(peerSeat+1)+" "+id);
            TransferInfo(LocaleGT.T("交割保存已恢复")+" · "+id.ToString("N").Substring(0,8));
        }

        // No blanket release of the save barrier on a partly restored crew,
        // ship, or planet. Other clients can keep the room and their own trades.
        internal void ProtectScene370(Exception error){
            Unsafe370=broken=true;
            if(four!=null)four.LocalUnsafe370=true;
            if(committing==this)committing=null;
            string ticket=waiting!=null?waiting.Id.ToString("N"):writing!=null?writing.Id.ToString("N"):"";
            fault=LocaleGT.T("本地交割中断，请重读安全档")+" · "+Player(peerSeat)+" "+ticket;
            Debug.LogWarning("[Galaxy 370] unsafe local mutation "+ticket+" "+error);
            SafetyAlert(fault);
        }

        private void RemoveArrival370(GameObject pod){
            if(pod==null)return;
            try{
                DrainCargo(pod.GetComponent<Storage>());
                Util.KDestroyGameObject(pod);
            }catch{cleanupFailed370=true;throw;}
        }
        private bool LandGroup370(StackView[][] groups,RouteIds route,bool orbital){
            var made=new List<GameObject>();
            cleanupFailed370=false;
            try{
                foreach(var group in groups)made.Add(Land(group,route,orbital));
                arriving=made[0];
                if(orbital)orbitArrivals=made.ToArray();
                return true;
            }catch(Exception e){
                if(!ViewFault(e))throw;
                // Still on the same game tick. No code outside this attempt owns these pods.
                foreach(var pod in made)RemoveArrival370(pod);
                if(cleanupFailed370)throw;
                IsolateArrival370(e);
                return false;
            }
        }
        private RowErrors ArrivalRows370(){
            var errors=new RowErrors();
            errors.Add(1);errors.Raw.Add(waiting.Cargo);
            errors.Keys.Add("arrival:"+Stamp(waiting.Cargo));
            return errors;
        }
        private void IsolateArrival370(Exception error){
            if(!fourLane || waiting==null || committing!=this || writing!=null || !LooseGoods(waiting.Cargo))
                throw new IOException("Arrival state changed",error);
            orbitArrivals=null;arriving=null;reviewedPods=null;deferredRows=null;
            queueShipment=onlyDeferred=discarding=false;
            committing=null;
            ClearGoodsReview();
            failedArrival370=waiting.Id;
            Debug.LogWarning("[Galaxy 370] isolated arrival "+failedArrival370+" "+error);
            automaticArrival370=ApproveGoods(ArrivalRows370(),0);
            if(!automaticArrival370){
                pausedError=fault=LocaleGT.T("物资生成失败，原始货物已保留")+" · "+waiting.Id.ToString("N").Substring(0,8);
                Show(fault);
            }
        }
        private bool ConsumeArrivalChoice370(){
            if(failedArrival370==Guid.Empty)return false;
            bool same=failedArrival370==waiting.Id && reviewId==waiting.Id && reviewHash!=null &&
                LooseGoods(waiting.Cargo) && HashPlanet(waiting.Cargo).SequenceEqual(reviewHash);
            bool apply=same && (automaticArrival370 || choiceGoods!=0);
            failedArrival370=Guid.Empty;
            bool auto=automaticArrival370;automaticArrival370=false;
            if(!apply){
                ClearGoodsReview();deferredRows=null;queueShipment=onlyDeferred=discarding=false;
                return false;
            }
            ReadRoute(waiting.Cargo,true);
            if(!auto && !ApproveGoods(ArrivalRows370(),0))throw new InvalidDataException("货物内容已改变");
            committing=this;
            return true;
        }
    }
 }
}
