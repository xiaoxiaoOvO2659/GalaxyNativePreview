using System;
using System.IO;
using UnityEngine;

namespace GalaxyCoop.Native {
    public sealed partial class NativeMod {
        private sealed partial class FourSession {
            internal void RetryBook370(int seat,PairRoom old){
                if(seat<0 || seat>=Size || lanes[seat]!=old || !SafeSwitch || old.InWrite)return;
                var next=new PairRoom(Mark,seat,this);
                lanes[seat]=next;
                if(!next.LedgerHeld)Show("已重新读取交割记录，等待双方核对");
            }
        }
        private sealed partial class PairRoom {
            // The low 16 bits are seat pairs. A held header is still a valid room frame:
            // never interpret the empty standby ledger as a remote receipt.
            private const int LedgerHoldFlag370=1<<28;
            private bool peerLedgerHeld370,unreadable370,validatedLedger370,reviewBranch370,archived370;
            private Guid confirmedOutgoing370;
            private string ledgerError370;
            internal bool LedgerHeld {get{return (unreadable370 || reviewBranch370) && !archived370;}}
            private bool StoppedBranch370 {get{return durable!=null && durable.Sent>0 &&
                replica.FourClosed[peerSeat]==durable.Id.ToString();}}
            private int LedgerFlags370 {get{return LedgerHeld?LedgerHoldFlag370:0;}}
            private string LedgerWarning370 {get{return Player(peerSeat)+" · "+ledgerError370;}}
            private bool HoldWarnings370(int flags){
                peerLedgerHeld370=(flags & LedgerHoldFlag370)!=0;
                if(!peerLedgerHeld370 && !LedgerHeld)return false;
                freightReady=HasStock=false;
                return true;
            }
            private void ClearLink370(){
                peerLedgerHeld370=false;confirmedOutgoing370=Guid.Empty;
                if(unreadable370 || reviewBranch370){
                    archived370=false;
                    decisionId=Guid.NewGuid().ToString("N");
                }
            }
            private bool CanRestoreBook370(byte[] current){
                if(current==null)return true;
                // A matching history entry is not proof that a more recent shipment
                // in the selected save was received. Do not substitute its bytes.
                using(var r=new BinaryReader(new MemoryStream(current,false))){
                    if(r.ReadInt32()!=0x32425447 || new Guid(r.ReadBytes(16))!=binding.Local ||
                       new Guid(r.ReadBytes(16))!=binding.Peer)return false;
                    var l=Ledger.Read(GetBytes(r,CabinLimit+256));
                    return l.Sent==0 || l.Id.ToString()==replica.FourClosed[peerSeat];
                }
            }
            private void IsolateLedger370(Exception error){
                if(!validatedLedger370){
                    durable=new Ledger();baselineId=Guid.Empty;
                    savedOffer=savedReply=laneOffer=laneReply=null;
                    sky=new Ledger();mining=new Batch();savedMining=null;
                }
                head=LaneStamp();needProof=true;
                unreadable370=true;freightReady=HasStock=false;
                ledgerError370=LocaleGT.T("交割记录读取失败，本次只暂停与该玩家的交割")+" · "+LocaleGT.T(error.GetBaseException().Message);
                decisionId=Guid.NewGuid().ToString("N");
                Debug.LogWarning("[Galaxy ledger] isolated P"+(peerSeat+1)+" "+error);
                Show(ledgerError370);
            }
            private bool PendingBranch370 {get{
                return waiting!=null || laneCabin!=null || laneBuffer!=null || waitingOffer!=null ||
                    pendingReply!=null || savedOffer!=null || rejectedFrame!=null || stagedTicket!=Guid.Empty ||
                    (durable.Sent>0 && !delivered && confirmedOutgoing370!=durable.Id &&
                     replica.FourClosed[peerSeat]!=durable.Id.ToString());
            }}
            private void ReviewBranch370(){
                if(archived370 || LedgerHeld || !PendingBranch370)return;
                reviewBranch370=true;
                decisionId=Guid.NewGuid().ToString("N");
                ledgerError370=LocaleGT.T("回档分叉，存在尚未核实的在途交割")+
                    " · "+(waiting!=null?waiting.Id:durable.Id).ToString("N").Substring(0,8);
                Show(ledgerError370);
                Debug.LogWarning("[Galaxy ledger] pending branch P"+(peerSeat+1));
                // A later disconnect drops assembly buffers. Preserve them now as well
                // as at confirmation, even when the player defers this decision.
                try{ArchiveLedger370();}catch(Exception e){
                    if(!ViewFault(e))throw;
                    Debug.LogWarning("[Galaxy ledger] pending archive P"+(peerSeat+1)+" "+e);
                    Show("交割记录保存失败");
                }
            }
            private void RetryLedger370(){
                if(unreadable370){four.RetryBook370(peerSeat,this);return;}
                reviewBranch370=false;decisionId=pausedError==null?null:Guid.NewGuid().ToString("N");
                cargoFork108=remoteKnown=freightReady=Diverged=false;proposal=Guid.Empty;
                Show("已请求重试，等待原交割核对");
            }
            // Save exact bytes at a stable path. Failed writes cannot authorize a
            // checkpoint. A different/corrupt file is never replaced or trusted.
            private void KeepLedgerBytes370(string kind,byte[] bytes){
                if(bytes==null)return;
                var dir=Path.Combine(FreightRoot,"Four","Unparsed",binding.Binding.ToString("N"),
                    replica.FourSeat+"-"+peerSeat,"ledger");
                Directory.CreateDirectory(dir);
                if(!PlainPath(dir))throw new IOException("交割记录保存失败");
                string stamp=Stamp(bytes);
                string file=Path.Combine(dir,kind+"-"+stamp+".bin");
                // Mono can reject long file names even when Windows permits them.
                // The short name indexes one exact ticket and payload. Reuse still
                // requires the complete digest under this binding and seat pair.
                if(file.Length>=256){
                    string key=Stamp(System.Text.Encoding.UTF8.GetBytes(kind+"-"+stamp));
                    file=Path.Combine(dir,kind.Split('-')[0]+"-"+key.Substring(0,32)+".bin");
                }
                if(File.Exists(file)){
                    if(!PlainPath(file) || new FileInfo(file).Length!=bytes.Length || NativeMod.Digest(file)!=stamp)
                        throw new IOException("交割记录保存失败");
                    return;
                }
                string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
                try{
                    using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        output.Write(bytes,0,bytes.Length);output.Flush(true);
                    }
                    File.Move(tmp,file);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
            private void ArchiveLedger370(){
                byte[] raw;
                if(replica.FourBooks.TryGetValue(peerSeat,out raw))KeepLedgerBytes370("book",raw);
                if(waiting!=null)KeepLedgerBytes370("incoming-"+waiting.Id.ToString("N"),waiting.Encode(true));
                KeepLedgerBytes370("cabin",laneCabin);
                if(laneBuffer!=null)KeepLedgerBytes370("partial-"+laneIncoming.ToString("N"),laneBuffer.ToArray());
                KeepLedgerBytes370("offer",waitingOffer);
                KeepLedgerBytes370("reply",pendingReply);
                KeepLedgerBytes370("frame",rejectedFrame);
            }
            private bool ResolveLedger370(bool discard){
                if(discard){
                    // This is an unidentified book, not an identified loose shipment.
                    // Deleting the warning must not change or acknowledge any cargo.
                    Show("只清除本次提醒，交割记录和原始数据仍保留");
                    return true;
                }
                try{
                    ArchiveLedger370();
                    if(unreadable370 && validatedLedger370){RetryLedger370();return true;}
                    archived370=Diverged=true;
                    remoteKnown=freightReady=false;
                    if(unreadable370)proposal=Guid.Empty;
                    decisionId=null;
                    Show("原始交割数据已归档，等待双方重新核对");
                    return true;
                }catch(Exception e){
                    if(!ViewFault(e))throw;
                    Debug.LogWarning("[Galaxy ledger] archive P"+(peerSeat+1)+" "+e);
                    ledgerError370=LocaleGT.T("交割记录保存失败")+" · "+LocaleGT.T(e.GetBaseException().Message);
                    Show("交割记录保存失败");return false;
                }
            }
            private bool CommitBranch370(){
                ReviewBranch370();
                if(LedgerHeld)return false;
                // Do not expose the aligned cutoff, or lose a queued manifest,
                // if writing either the native checkpoint or its journal fails.
                byte[] prior;bool had=replica.FourBooks.TryGetValue(peerSeat,out prior);
                var oldId=baselineId;var oldHead=head;var closed=replica.FourClosed[peerSeat];
                var offer=laneOffer;var reply=laneReply;var old=durable;
                // Cargo may contain a large cabin. Only receipt fields change.
                durable=new Ledger{Id=old.Id,Sent=old.Sent,Previous=old.Previous,Cargo=old.Cargo,
                    Receipt=old.Receipt,Received=old.Received,ReceiptHash=old.ReceiptHash};
                try{return PersistRepair(true);}
                catch{
                    durable=old;baselineId=oldId;head=oldHead;replica.FourClosed[peerSeat]=closed;
                    laneOffer=offer;laneReply=reply;
                    if(had)replica.FourBooks[peerSeat]=prior;else replica.FourBooks.Remove(peerSeat);
                    throw;
                }
            }
            private void FinishBranch370(){
                if(archived370){
                    if(waiting!=null)TrackTransfer(waiting,true,"已归档停发");
                    if(durable.Sent>0 && confirmedOutgoing370!=durable.Id)
                        TrackTransfer(durable,false,"已归档停发");
                }
                savedOffer=savedReply=laneCabin=waitingOffer=pendingReply=rejectedFrame=null;
                waiting=null;laneBuffer=null;laneOffset=0;
                ClearGoodsReview();
                if(fault==pausedError)fault=pausedError=null;
                decisionId=null;
                if(archived370){
                    Debug.LogWarning("[Galaxy ledger] archived branch, not a delivery P"+(peerSeat+1));
                    Show("分叉交割已停发，原始数据已归档，未签收旧货");
                }else TransferInfo("已保留各自本地进度，交割记录已更新");
                ClearArchiveChoice370();
            }
            private void ClearArchiveChoice370(){
                archived370=unreadable370=reviewBranch370=false;
            }
        }
    }
}
