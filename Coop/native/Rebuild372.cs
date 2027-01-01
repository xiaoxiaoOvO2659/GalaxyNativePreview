using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace GalaxyCoop.Native {
    public sealed partial class NativeMod {
        private static string RebuildText372(string cn,string en){
            return LocaleGT.T("房主 IP")=="Host IP"?en:cn;
        }
        internal static int ReviewSeat372 {get{return four==null?-1:four.ReviewPeer372;}}
        internal static int RebuildState372(int seat){
            var p=four==null?null:four.RebuildPair372(seat);
            return p==null?0:p.State372;
        }
        internal static Guid RebuildToken372(int seat){
            var p=four==null?null:four.RebuildPair372(seat);
            return p==null?Guid.Empty:p.Token372;
        }
        internal static string RebuildProblem372(int seat){
            var p=four==null?null:four.RebuildPair372(seat);
            return p==null?null:p.problem372;
        }
        internal static string RebuildBlock372(int seat){
            var p=four==null?null:four.RebuildPair372(seat);
            return p==null?RebuildText372("等待双方上线","Waiting for both players"):p.Block372;
        }
        internal static bool RequestRebuild372(int seat){
            var p=four==null?null:four.RebuildPair372(seat);
            return p!=null && p.Start372();
        }
        internal static bool ReplyRebuild372(int seat,bool accept){
            var p=four==null?null:four.RebuildPair372(seat);
            return p!=null && p.Reply372(accept);
        }
        private sealed partial class FourSession {
            internal PairRoom RebuildPair372(int seat){return seat<0 || seat>=Size || seat==me?null:lanes[seat];}
            internal int ReviewPeer372 {get{return Held==null?-1:Array.IndexOf(lanes,Held);}}
            internal Guid Link372(int seat){return seat==me?instance:epochs[seat];}
            // Only this save branch and the two seats take part. Other players
            // can still discover and claim new worlds while we are saving.
            internal string Scope372 {get{return Mark.FourId+"-"+me+"-"+Branch;}}
            internal void ClearRepair372(int i){repairAfter[i]=0;repairNotice[i]=null;}
        }
        private sealed partial class PairRoom {
            // Only extend a bilateral envelope after capability exchange. Public envelopes
            // keep their original length even for a third player relaying the packet.
            private const int CanRebuild372=1<<27,RebuildFrame372=1<<26,RebuildActive372=1<<25;
            private enum ResetPhase:byte {Idle,Offer,Prompt,Accepted,Commit,Saved,Declined}
            private ResetPhase state372;
            private Guid id372,last372;
            private bool capable372,intent372,finish372,refused372;
            private float expires372,retry372;
            private string scope372;
            internal string problem372;
            private byte[] checkedBook372;
            private bool publicValid372;
            private string IntentFile372 {get{return journal+".rebuild";}}
            internal bool Rebuilding372 {get{return state372!=ResetPhase.Idle && state372!=ResetPhase.Declined;}}
            internal int State372 {get{return !Rebuilding372?0:state372==ResetPhase.Offer?1:state372==ResetPhase.Prompt?2:3;}}
            internal Guid Token372 {get{return Rebuilding372?id372:Guid.Empty;}}
            private string RebuildStatus372 {get{
                if(problem372!=null)return problem372;
                return state372==ResetPhase.Offer?LocaleGT.T("等待对方确认"):
                    state372==ResetPhase.Prompt?LocaleGT.T("收到重建请求"):LocaleGT.T("正在重建交割关系");
            }}
            private bool Busy372 {get{
                return Parked370 || Unsafe370 || broken || pendingPersist || writing!=null || staged!=null ||
                    move!=null || stagedTicket!=Guid.Empty || skyWrite!=null || mineWrite!=null;
            }}
            internal string WriteStatus140 {get{
                if(Parked370)return RebuildText372("交割写入失败，保留原货物并自动重试","Write failed. Original cargo retained for automatic retry.")+
                    " · "+persistId.ToString("N").Substring(0,8);
                return RebuildText372("正在保存交割记录，完成后自动核对","Saving the transfer. Verification will resume automatically.");
            }}
            internal string Block372 {get{
                if(four==null || !four.SettlementOnline(peerSeat) || four.Link372(peerSeat)==Guid.Empty)
                    return RebuildText372("等待双方在线并完成配对","Waiting for both players to pair");
                if(!capable372)return RebuildText372("等待对方响应，双方需使用 0.3.72 或更新版本","Waiting for peer support (0.3.72 or later)");
                if(four.LocalUnsafe370)return LocaleGT.T("本地交割中断，请重读安全档");
                if(Parked370 || pendingPersist)return WriteStatus140;
                if(Busy372)return RebuildText372("请先完成当前交割存档或读取安全档","Finish the pending save or load a safe save first");
                if(publicConflict || awaitEcho)return RebuildText372("请先完成公共结算核对","Finish settlement checks first");
                if(!PublicValid372())return RebuildText372("公共记录也已损坏，请先读取匹配的安全档","Public records damaged. Load a matching safe save first");
                return null;
            }}
            private void Note372(string cn,string en){
                string message=Player(peerSeat)+" · "+RebuildText372(cn,en);
                Debug.Log("[GT Rebuild] P"+(peerSeat+1)+" "+state372+" "+id372+" "+cn);
                TransferInfo(message);
            }
            private void Begin372(Guid id,ResetPhase phase){
                id372=id;state372=phase;scope372=four.Scope372;
                expires372=Time.realtimeSinceStartup+180;retry372=0;problem372=null;
                refused372=finish372=intent372=false;
                freightReady=false;
            }
            internal bool Start372(){
                if(Rebuilding372 || Block372!=null)return false;
                Begin372(Guid.NewGuid(),ResetPhase.Offer);
                Note372("已请求重建交割关系","Transfer reset requested");
                return true;
            }
            internal bool Reply372(bool accept){
                if(state372!=ResetPhase.Prompt && (accept || state372!=ResetPhase.Offer))return false;
                if(!accept){Decline372();return true;}
                if(Block372!=null || scope372!=four.Scope372)return false;
                try{
                    Prepare372(ResetPhase.Accepted);
                    Note372("已同意重建，等待对方保存","Approved. Waiting for the other player to save");
                    return true;
                }catch(Exception ex){Problem372(ex);return false;}
            }
            private void Decline372(){
                last372=id372;state372=ResetPhase.Declined;
                expires372=Time.realtimeSinceStartup+12;problem372=null;
                Note372("重建请求已取消，原交割记录不变","Reset cancelled. Original records retained");
            }
            private void ResetRebuildLink372(){
                capable372=false;finish372=refused372=false;
                if(State372!=3){last372=id372;id372=Guid.Empty;state372=ResetPhase.Idle;problem372=null;}
            }
            private int RebuildFlags372(bool pub){
                int flags=CanRebuild372;
                if(state372==ResetPhase.Declined && Time.realtimeSinceStartup>=expires372)state372=ResetPhase.Idle;
                if(Rebuilding372)flags|=LedgerHoldFlag370|RebuildActive372;
                if(!pub && capable372 && state372!=ResetPhase.Idle)flags|=RebuildFrame372;
                return flags;
            }
            private void WriteRebuild372(BinaryWriter w,int flags){
                if((flags&RebuildFrame372)==0)return;
                // Commit is private until both the native save and its proof are durable.
                w.Write((byte)(state372==ResetPhase.Commit?ResetPhase.Accepted:state372));
                w.Write(id372.ToByteArray());
                w.Write(four.Link372(replica.FourSeat).ToByteArray());w.Write(four.Link372(peerSeat).ToByteArray());
            }
            private bool ReadRebuild372(BinaryReader r,int flags,Guid generation,bool pub){
                if((flags&CanRebuild372)!=0)capable372=true;
                if(pub)return Rebuilding372;
                bool control=(flags&RebuildFrame372)!=0;
                var phase=control?(ResetPhase)r.ReadByte():ResetPhase.Idle;
                Guid token=control?new Guid(r.ReadBytes(16)):Guid.Empty;
                if(control){
                    var from=new Guid(r.ReadBytes(16));var to=new Guid(r.ReadBytes(16));
                    if(!capable372 || token==Guid.Empty || from==Guid.Empty || to==Guid.Empty ||
                       from!=four.Link372(peerSeat) || to!=four.Link372(replica.FourSeat) ||
                       !four.Paired(peerSeat))return true;
                }
                if(state372==ResetPhase.Saved && generation==id372 &&
                   ((!control && (flags&RebuildActive372)==0) || (phase==ResetPhase.Saved && token==id372))){
                    finish372=true;return true;
                }
                bool recover=phase==ResetPhase.Saved && generation==token && token!=baselineId;
                if(recover && token==last372 && !Rebuilding372){
                    state372=ResetPhase.Declined;id372=token;expires372=Time.realtimeSinceStartup+12;
                }else if((phase==ResetPhase.Offer || recover) && token!=last372 && token!=baselineId &&
                   (!Rebuilding372 || (state372==ResetPhase.Offer && peerSeat<replica.FourSeat))){
                    Begin372(token,ResetPhase.Prompt);
                    Note372("收到重建交割关系请求","Transfer reset requested by peer");
                }else if(control && token==id372){
                    if(phase==ResetPhase.Declined && state372==ResetPhase.Saved){
                        refused372=finish372=true;
                    }else if(phase==ResetPhase.Declined && (State372==1 || State372==2 || state372==ResetPhase.Accepted)){
                        if(intent372)finish372=true;
                        else Decline372();
                    }else if(phase==ResetPhase.Accepted && state372==ResetPhase.Offer && !Busy372){
                        state372=ResetPhase.Commit;
                    }else if(phase==ResetPhase.Saved && generation==id372 && state372==ResetPhase.Accepted){
                        state372=ResetPhase.Commit;
                    }
                }else if(!control && state372==ResetPhase.Declined)state372=ResetPhase.Idle;
                else if(!control && state372==ResetPhase.Accepted && generation!=id372 &&
                        (flags&CanRebuild372)!=0 && (flags&RebuildActive372)==0){
                    // The requester restarted before persisting a decision.
                    finish372=true;
                }
                return control || Rebuilding372;
            }
            // The decision belongs to one save lineage and one pair. Loading any other
            // starting book never authorizes overwriting that book with a fresh ledger.
            private string Seal372(string line){return Stamp(Encoding.UTF8.GetBytes(line));}
            private void Prepare372(ResetPhase phase){
                ArchiveLedger370();
                string line=scope372+"|"+peerSeat+"|"+id372.ToString("N")+"|"+LaneStamp()+"|"+(int)phase;
                FourSession.Atomic(IntentFile372,line,Seal372(line));
                intent372=true;state372=phase;problem372=null;
            }
            private void ReadRebuildIntent372(FourSession session){
                if(!File.Exists(IntentFile372))return;
                try{
                    if(!PlainPath(IntentFile372) || new FileInfo(IntentFile372).Length>1024)
                        throw new IOException("Invalid pair decision path");
                    string[] lines=File.ReadAllLines(IntentFile372);
                    if(lines.Length!=2 || lines[1]!=Seal372(lines[0]))throw new InvalidDataException("Invalid pair decision");
                    var a=lines[0].Split('|');
                    Guid token;
                    if(a.Length!=5 || a[0]!=session.Scope372 || a[1]!=peerSeat.ToString() ||
                       !Guid.TryParseExact(a[2],"N",out token) || token==Guid.Empty ||
                       (a[4]!="3" && a[4]!="4"))throw new InvalidDataException("Different pair decision scope");
                    if(a[3]!=LaneStamp()){
                        byte[] raw;
                        if(!replica.FourBooks.TryGetValue(peerSeat,out raw) || raw==null || raw.Length<16)return;
                        byte[] tail=new byte[16];Buffer.BlockCopy(raw,raw.Length-16,tail,0,16);
                        if(new Guid(tail)!=token)return;
                    }
                    scope372=a[0];id372=token;intent372=true;
                    state372=a[4]=="3"?ResetPhase.Accepted:ResetPhase.Commit;
                    Debug.Log("[GT Rebuild] resume P"+(peerSeat+1)+" "+state372+" "+id372);
                }catch(Exception e){
                    if(!ViewFault(e))throw;
                    Debug.LogWarning("[GT Rebuild] ignored stale decision "+e.Message);
                    Show(RebuildText372("重建凭据无效，请双方重新确认","Reset proof invalid. Both players must confirm again"));
                }
            }
            private void ResumeSaved372(){
                if(!intent372 || baselineId!=id372)return;
                // Both sides may have advanced while the last reply was in flight.
                // Never zero a later shipment in the same generation.
                if(durable.Sent!=0 || durable.Received!=0){
                    state372=ResetPhase.Idle;intent372=false;id372=Guid.Empty;
                    return;
                }
                state372=needProof?ResetPhase.Commit:ResetPhase.Saved;
            }
            private void Problem372(Exception ex){
                if(!ViewFault(ex))throw ex;
                Debug.LogWarning("[GT Rebuild] P"+(peerSeat+1)+" "+ex);
                retry372=Time.realtimeSinceStartup+15;
                string message=RebuildText372("重建未完成，原记录保留。请检查存档或磁盘空间","Reset incomplete. Check your save and disk space");
                if(problem372!=message)Show(Player(peerSeat)+" · "+message);
                problem372=message;
            }
            internal bool StepRebuild372(){
                if(State372==1 || State372==2){
                    if(Time.realtimeSinceStartup>expires372)Decline372();
                    return false;
                }
                if(Time.realtimeSinceStartup<retry372 || !four.SafeSwitch || !four.SettlementOnline(peerSeat) ||
                   Busy372 || !capable372)return false;
                try{
                    if(scope372!=four.Scope372){
                        state372=ResetPhase.Idle;intent372=finish372=false;
                        Note372("读档分支已改变，请双方重新核对","Save branch changed. Review the new records together");
                        return false;
                    }
                    if(finish372){
                        if(intent372)File.Delete(IntentFile372);
                        intent372=finish372=false;
                        if(state372==ResetPhase.Accepted){Decline372();return false;}
                        last372=id372;state372=ResetPhase.Idle;problem372=null;
                        four.ClearRepair372(peerSeat);
                        if(refused372)Note372("对方未接受重建，本地已保存的记录不回退，请重新核对","Peer declined. Saved records kept. Check both saves");
                        else Note372("交割关系已重建，等待恢复运输","Transfer records rebuilt. Waiting for transport to resume");
                        id372=Guid.Empty;
                        return false;
                    }
                    if(state372!=ResetPhase.Commit)return false;
                    if(!intent372)Prepare372(ResetPhase.Commit);
                    SaveRebuild372();
                    state372=ResetPhase.Saved;problem372=null;
                    Note372("本地重建已保存，等待对方核对","Local reset saved. Waiting for the other player");
                    return true;
                }catch(Exception e){Problem372(e);return false;}
            }
            private bool PublicValid372(){
                byte[] original;
                if(!publicLane || validatedLedger370 || !replica.FourBooks.TryGetValue(peerSeat,out original))return true;
                if(original==null)return false;
                if(!ReferenceEquals(checkedBook372,original)){
                    checkedBook372=original;publicValid372=false;
                    try{RecoverPublic372(original,false);publicValid372=true;}
                    catch(Exception e){
                        if(!ViewFault(e))throw;
                        Debug.LogWarning("[GT Rebuild] public preflight P"+(peerSeat+1)+" "+e.Message);
                    }
                }
                return publicValid372;
            }
            private void RecoverPublic372(byte[] original,bool apply=true){
                if(!publicLane || validatedLedger370 || original==null)return;
                // A damaged shipment must not silently reset the adjacent mining or
                // public event stream. Check the pair header and both payloads.
                using(var r=new BinaryReader(new MemoryStream(original,false))){
                    if(r.ReadInt32()!=0x32425447 || new Guid(r.ReadBytes(16))!=binding.Local ||
                       new Guid(r.ReadBytes(16))!=binding.Peer)throw new InvalidDataException("交割双方身份不符");
                    GetBytes(r,CabinLimit+256);GetBytes(r,PairProtocol.KnowledgeLimit,true);GetBytes(r,PairProtocol.KnowledgeLimit,true);
                    var payload=GetBytes(r,PairProtocol.MiningLimit);
                    var recovered=Ledger.Read(GetBytes(r,PairProtocol.SkyLimit));
                    var batch=Batch.Read(payload,binding.Host);
                    long left=original.Length-r.BaseStream.Position;
                    if(left!=0 && left!=16)throw new InvalidDataException("未知交割存档格式");
                    if(apply){
                        savedMining=payload;sky=recovered;mining=batch;
                        if(!binding.Host)replica.Mining=payload;
                    }
                }
            }
            private void SaveRebuild372(){
                byte[] original;bool present=replica.FourBooks.TryGetValue(peerSeat,out original);
                string closed=replica.FourClosed[peerSeat];
                var previous=baselineId;var previousOffer=laneOffer;var previousReply=laneReply;
                var oldMine=mining;var oldSky=sky;var rawMine=savedMining;var localMine=replica.Mining;
                var fresh=new Ledger();
                try{
                    RecoverPublic372(original);
                    baselineId=id372;replica.FourClosed[peerSeat]=null;
                    laneOffer=laneReply=null;writing=fresh;
                    try{StageBook();}finally{writing=null;}
                    string path=SaveTransfer("Four-P"+(peerSeat+1),id372);
                    string digest=NativeMod.Digest(path);
                    four.CaptureTransfer(path,digest,peerSeat,id372,"核对");
                    string next=LaneStamp();
                    FourSession.Atomic(journal,next,path,id372.ToString(),digest);
                    head=next;
                }catch{
                    if(present)replica.FourBooks[peerSeat]=original;else replica.FourBooks.Remove(peerSeat);
                    replica.FourClosed[peerSeat]=closed;baselineId=previous;laneOffer=previousOffer;laneReply=previousReply;
                    mining=oldMine;sky=oldSky;savedMining=rawMine;replica.Mining=localMine;
                    throw;
                }
                // No Land, rollback, stock edits, refunds, or fabricated delivery receipt.
                if(waiting!=null)TrackTransfer(waiting,true,"已归档停发");
                if(durable.Sent>0 && !delivered && confirmedOutgoing370!=durable.Id && closed!=durable.Id.ToString())
                    TrackTransfer(durable,false,"已归档停发");
                durable=fresh;checkedBook372=null;validatedLedger370=true;unreadable370=reviewBranch370=archived370=false;
                savedOffer=savedReply=rejectedFrame=null;decisionId=fault=pausedError=ledgerError370=null;
                needProof=sendHeld=false;ClearGoodsReview();ClearParkMarker370();
                ClearLane();delivered=true;
            }
        }
    }
}
