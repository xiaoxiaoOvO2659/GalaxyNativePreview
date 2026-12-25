using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static string PublicPartner {get{return four.PendingPublic.Partner;}}
        internal static bool PublicApproval {get{return four!=null && FourHost && four.PendingPublic!=null;}}
        internal static void ApprovePublic(){if(PublicApproval)four.PendingPublic.Approve();}
        internal static string IdentityNotice {get{return four==null || four.choices.Count==0?null:four.choices.Peek().Key;}}
        internal static void DecideIdentity(bool accept){
            if(IdentityNotice==null)return;
            if(!four.SafeSwitch){Show("请等待保存完成再处理编号");return;}
            var choice=four.choices.Dequeue();
            four.NotifyAll(choice.Key+(accept?(choice.Value()?" · 已覆盖编号，旧实体换号保留":" · 对象已发生变化，保留现状"):" · 保留本地编号"));
        }
        private static PairRoom FreightFor(int world){
            if(pair!=null)return pair;
            return four==null?null:four.Lane(world);
        }
        private static bool FourCanSend(int world){
            var lane=four==null?null:four.Lane(world);
            return lane!=null && lane.TradeReady;
        }
        private sealed partial class FourSession
        {
            internal readonly Queue<KeyValuePair<string,Func<bool>>> choices=new Queue<KeyValuePair<string,Func<bool>>>();
            internal void AskIdentity(string label,Func<bool> swap){
                choices.Enqueue(new KeyValuePair<string,Func<bool>>(label,swap));
                NotifyAll(label+" · 编号冲突，由接收方在房间页确认");
            }
            internal void NotifyAll(string message){Show(message);Broadcast(message);}
            internal PairRoom PendingPublic {get{return lanes.FirstOrDefault(p=>p!=null && p.NeedsApproval);}}
            private readonly PairRoom[] lanes=new PairRoom[4];
            private int tradeCursor;
            private void BindTrade(){
                if(Mark.FourBooks==null)Mark.FourBooks=new Dictionary<int,byte[]>();
                if(Mark.FourBooks.Keys.Any(i=>i<0 || i>=Size || i==me))
                    throw new InvalidDataException("多人交割记录含无效席位");
                for(int i=0;i<Size;i++)if(i!=me)lanes[i]=new PairRoom(Mark,i,this);
            }
            internal PairRoom Lane(int world){
                int i=SeatOf(Mark,world);
                return i<0?null:lanes[i];
            }
            internal bool Paired(int i){return !switching && !returning && instance!=Guid.Empty && Online(i) && confirmed[i] &&
                    (!peersOnly || (cards[i]!=null && cards[i].RemoteReady)) && !ownershipPending && change==null && !recovering && !blocked;}
            // At most one writer owns a native save. Other links retain their
            // own acknowledgements and manifests while this save completes.
            private bool TradeTick(){
                if(committing!=null)return true;
                for(int n=0;n<Size;n++){
                    int i=tradeCursor++%Size;
                    if(i==me)continue;
                    if(lanes[i].RepairLane())return true;
                    if(!lanes[i].TradeReady)continue;
                    try{lanes[i].CommitTick();}
                    catch(InvalidDataException ex){
                        if(committing!=null)throw;
                        lanes[i].PauseInvalidTransfer(ex);continue;
                    }
                    if(committing!=null)return true;
                }
                return false;
            }
        }

        private sealed partial class PairRoom
        {
            internal void PauseInvalidTransfer(Exception error){
                fault="交割暂停 · "+error.GetBaseException().Message;
                Show(fault);Debug.LogWarning("[Galaxy Transit] P"+(peerSeat+1)+" "+error);
            }
            private int peerSeat=-1;
            private bool fourLane {get{return peerSeat>=0;}}
            private byte[] laneOffer,laneReply,laneCabin;
            private byte[] OutgoingOffer {
                get{return fourLane?laneOffer:replica.OutgoingTech;}
                set{if(fourLane)laneOffer=value;else replica.OutgoingTech=value;}
            }
            private byte[] ReturnOffer {
                get{return fourLane?laneReply:replica.ReturnTech;}
                set{if(fourLane)laneReply=value;else replica.ReturnTech=value;}
            }
            private byte[] IncomingCabin {get{return fourLane?laneCabin:replica.Cabin;}}
            internal bool Diverged;
            private bool publicConflict;
            private void FlagDifference(bool stock=false){
                publicConflict|=stock;
                Diverged=true;freightReady=false;
                four.WarnLane(peerSeat);
            }
            // A confirmed baseline is published only after a native save and its journal.
            private Guid baselineId,proposal,remoteSentId;
            private int remoteSent;
            private bool needProof,remoteKnown,awaitEcho;
            internal string Partner {get{return Player(peerSeat,10);}}
            internal bool NeedsApproval {get{return four.Online(peerSeat) && binding.Host && publicConflict && Diverged && remoteKnown && proposal==Guid.Empty && !awaitEcho;}}
            internal void Approve(){
                if(!NeedsApproval)return;
                proposal=Guid.NewGuid();
                four.NotifyAll("房主已确认与"+Partner+"按房主公共资源结算，各自殖民地和库存保留");
            }
            private bool ReadWarnings(BinaryReader r){
                bool mismatch=r.ReadBoolean(),stock=r.ReadBoolean();
                four.Announce(r.ReadInt32());
                var generation=new Guid(r.ReadBytes(16));
                var approval=new Guid(r.ReadBytes(16));
                int sent=r.ReadInt32();var id=new Guid(r.ReadBytes(16));
                if(sent<0 || (sent==0)!=(id==Guid.Empty))throw new InvalidDataException("交割编号异常");
                if(awaitEcho && generation!=baselineId)return false;
                remoteKnown=true;remoteSent=sent;remoteSentId=id;
                if(replica.FourSeat>peerSeat && approval!=Guid.Empty && approval!=baselineId && proposal==Guid.Empty){
                    FlagDifference(stock);proposal=approval;
                }
                if(generation==baselineId && awaitEcho){
                    if(publicConflict && binding.Host)sentCells.Clear();
                    awaitEcho=publicConflict=false;proposal=Guid.Empty;
                }
                if(generation!=baselineId || mismatch){
                    if(!awaitEcho && proposal==Guid.Empty)FlagDifference(stock || (generation!=baselineId && publicLane));
                    return false;
                }
                return !Diverged;
            }
            private void WriteWarnings(BinaryWriter w){
                w.Write(Diverged);w.Write(publicConflict);w.Write(four.Alerts);
                w.Write(baselineId.ToByteArray());
                w.Write((awaitEcho?proposal:Guid.Empty).ToByteArray());
                w.Write(durable.Sent);w.Write(durable.Id.ToByteArray());
            }
            internal bool RepairLane(){
                if(writing!=null || staged!=null || !four.Paired(peerSeat))return false;
                if(Diverged && remoteKnown && !publicConflict && replica.FourSeat<peerSeat && proposal==Guid.Empty)
                    proposal=Guid.NewGuid();
                bool settle=Diverged && proposal!=Guid.Empty && remoteKnown;
                if(!settle && (!needProof || Diverged))return false;
                if(settle){
                    if(!publicConflict){
                        // Do not materialize old payloads from a discarded branch.
                        durable.Received=remoteSent;durable.Receipt=remoteSentId;durable.ReceiptHash=null;
                        replica.FourClosed[peerSeat]=durable.Id.ToString();
                        laneOffer=laneReply=savedOffer=savedReply=null;
                        laneCabin=waitingOffer=pendingReply=null;waiting=null;laneBuffer=null;laneOffset=0;
                    }
                    if(publicLane && publicConflict){
                        ClearPublic();sky=new Ledger();savedMining=null;InitPublic();
                        if(!binding.Host){replica.PendingMine=null;replica.OfflineOre=null;replica.MineWindows.Clear();replica.MineDebt.Clear();}
                    }
                    baselineId=proposal;
                    writing=durable;
                    try{StageBook();}finally{writing=null;}
                }
                var ticket=Guid.NewGuid();
                var path=SaveTransfer("Four-P"+(peerSeat+1),ticket);
                var sha=NativeMod.Digest(path);
                head=LaneStamp();
                if(head!=""){
                    four.CaptureTransfer(path,sha,peerSeat,ticket,"核对");
                    FourSession.Atomic(journal,head,path,ticket.ToString(),sha);
                }
                else if(File.Exists(journal))File.Delete(journal);
                needProof=false;
                if(settle){
                    awaitEcho=replica.FourSeat<peerSeat;
                    if(!awaitEcho)proposal=Guid.Empty;
                    Diverged=false;if(!publicConflict)delivered=true;freightReady=false;
                    Show(publicConflict?"公共结算已按房主确认更新，正在刷新星图":"已保留各自本地进度，交割记录已更新");
                    if(!awaitEcho)publicConflict=false;
                }else Show("已按本地存档补建交割凭据");
                return true;
            }
            internal string CheckStage {
                get{
                    if(!string.IsNullOrEmpty(fault))return fault;
                    if(broken)return "交割核对失败，请检查本席存档";
                    if(Diverged && publicConflict)return "等待房主在房间页确认公共资源";
                    if(needProof)return "正在补建本地交割凭据";
                    if(!freightReady)return "核对交割记录";
                    if(mineInbox!=null || mineWrite!=null || (mining!=null && mining.State==Requested))return "核对公共资源结算";
                    if(skyInbox!=null || skyWrite!=null)return "核对公共事件";
                    if(writing!=null || waiting!=null || pendingReply!=null)return "核对交割存档与回执";
                    if(!TradeReady)return "等待连接确认";
                    return null;
                }
            }
            internal bool TradeReady {get{
                return !Diverged && !needProof && !awaitEcho && fourLane && four!=null && four.Paired(peerSeat) && freightReady && !broken && fault==null &&
                    Time.realtimeSinceStartup-lastContact<45f && !ClosingRoom;
            }}
            private static void PutBytes(BinaryWriter w,byte[] data){
                w.Write(data==null?0:data.Length);
                if(data!=null)w.Write(data);
            }
            private static byte[] GetBytes(BinaryReader r,int max){
                int count=r.ReadInt32();
                if(count<0 || count>max || count>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("交割数据长度无效");
                return count==0?null:r.ReadBytes(count);
            }
            private static byte[] PublicTail(byte[] book){
                using(var r=new BinaryReader(new MemoryStream(book,false))){
                    r.BaseStream.Position=36;
                    for(int i=0;i<3;i++){
                        int n=r.ReadInt32();
                        if(n<0 || n>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("交割记录不完整");
                        r.BaseStream.Position+=n;
                    }
                    return r.ReadBytes((int)(r.BaseStream.Length-r.BaseStream.Position));
                }
            }
            private void BindLane(int other,FourSession session){
                peerSeat=other;
                binding.Binding=Guid.Parse(replica.FourId);
                binding.NativePeer=StartAnchor(replica.FourHomes,other);
                binding.Peer=FourColony(binding.Binding,other);
                journal=Path.Combine(FreightRoot,"Four",binding.Local.ToString("N")+"-"+other+".head");
                byte[] bytes;
                string previousFile;
                string expected;
                try{expected=ReadHead(out previousFile);}
                catch(InvalidDataException){expected="";needProof=true;Show("本地凭据无法读取，按所选存档重新核对");}
                if(expected!="" && expected!=LaneStamp()){
                    var book=session.ConfirmedBook(other,expected);
                    byte[] old;
                    if(book!=null && (!publicLane || (replica.FourBooks.TryGetValue(other,out old) &&
                       PublicTail(old).SequenceEqual(PublicTail(book))))){
                        replica.FourBooks[other]=book;
                        Debug.Log("[Galaxy ledger] restored confirmed receipts only peer="+other);
                        Show("已沿用本席已确认交割记录，保留所选存档中的人员和物资");
                    }
                }
                if(replica.FourBooks.TryGetValue(other,out bytes)){
                    using(var r=new BinaryReader(new MemoryStream(bytes,false))){
                        if(r.ReadInt32()!=0x32425447 || new Guid(r.ReadBytes(16))!=binding.Local ||
                           new Guid(r.ReadBytes(16))!=binding.Peer)throw new InvalidDataException("交割双方身份不符");
                        durable=Ledger.Read(GetBytes(r,CabinLimit+256));
                        laneOffer=GetBytes(r,PairProtocol.KnowledgeLimit);laneReply=GetBytes(r,PairProtocol.KnowledgeLimit);
                        ReadSavedPublic(r);
                        if(r.BaseStream.Length-r.BaseStream.Position==16)baselineId=new Guid(r.ReadBytes(16));
                        if(r.BaseStream.Position!=bytes.Length)throw new InvalidDataException("未知交割存档格式");
                    }
                }else durable=new Ledger();
                InitPublic();savedOffer=laneOffer;savedReply=laneReply;
                CheckKnowledge(savedOffer,durable.Id,true);
                CheckKnowledge(savedReply,durable.Receipt,true);
                if(durable.Sent>0 && replica.FourClosed[other]!=durable.Id.ToString())CheckParcel(durable.Cargo,false);
                head=LaneStamp();
                if(expected!=head){needProof=true;Show("交割凭据缺失或回档，按本地进度核对");}
                ResumeDepartures();
            }
            private void StageBook(){
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    w.Write(0x32425447);w.Write(binding.Local.ToByteArray());w.Write(binding.Peer.ToByteArray());
                    PutBytes(w,writing.Encode(true));PutBytes(w,laneOffer);PutBytes(w,laneReply);
                    StagePublic(w);if(baselineId!=Guid.Empty)w.Write(baselineId.ToByteArray());replica.FourBooks[peerSeat]=s.ToArray();
                }
            }
            private string LaneStamp(){
                byte[] bytes;
                return replica.FourBooks.TryGetValue(peerSeat,out bytes)?Stamp(bytes):"";
            }
            private void CheckParcel(byte[] content,bool inbound){
                if(IsDock(content) || IsBoard(content))throw new InvalidDataException("多人档不接受该交割类型");
                CheckManifest(content,inbound);
            }
            internal void ClearLane(){
                remoteKnown=awaitEcho=false;proposal=Guid.Empty;Diverged=publicConflict=false;
                remoteItems.Clear();peerHasCatalog=false;catalogOffset=0;catalogReceived=0;catalogReady=false;
                ResetPortraits();peerPorts=0;peerWorld=-1;ClearPublic();CloseRadio();freightReady=false;lastContact=padSample=-100;remotePadStates.Clear();
                padProbe=padEcho=receivedEcho=requestedReply=Guid.Empty;
                laneBuffer=null;laneOffset=0;laneSending=Guid.Empty;
                if(writing==null){
                    waiting=null;waitingOffer=null;laneCabin=null;pendingReply=null;
                    delivered=false;
                }
            }
            private const int PartSize=17*1024;
            private int laneOffset;
            private Guid laneSending;
            private MemoryStream laneBuffer;
            private Guid laneIncoming;
            // Only the durable pair ledger is visible on the wire. While a
            // vehicle is being assembled, a repeated ticket is harmless.
            internal bool FreightPriority {get{return waiting!=null || writing!=null || pendingReply!=null || !delivered && durable!=null && durable.Cargo!=null;}}
            internal byte[] SendLane(){
                var packet=new PairPacket{Freight=SendFreight()};
                SendKnowledge(packet);SendPads(packet);
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    w.Write(LocalWorld);w.Write(RemoteWorld);WriteWarnings(w);WriteCatalogue(w);
                    four.AddGroup(w,peerSeat);w.Write(four.WarpFrom);w.Write((byte)four.PortStatus(peerSeat));
                    PutBytes(w,SendRadio());
                    if(Diverged)return four.AttachChanges(peerSeat,AddPortraits(s.ToArray()));
                    PutBytes(w,packet.Freight);PutBytes(w,packet.Offer);PutBytes(w,packet.Reply);
                    w.Write(packet.PadProbe.ToByteArray());w.Write(packet.PadEcho.ToByteArray());w.Write(packet.HeldPad);
                    if(packet.Pads.Length>512)throw new InvalidDataException("火箭平台列表过长");
                    w.Write(packet.Pads.Length);foreach(int pad in packet.Pads)w.Write(pad);
                    if(!delivered && IsCabin(durable.Cargo)){
                        if(laneSending!=durable.Id){laneOffset=0;laneSending=durable.Id;}
                        int count=Math.Min(PartSize,durable.Cargo.Length-laneOffset);
                        w.Write(durable.Cargo.Length);w.Write(laneOffset);
                        w.Write(durable.Cargo,laneOffset,count);
                        laneOffset=(laneOffset+count)%durable.Cargo.Length;
                    }else w.Write(0);
                    return four.AttachChanges(peerSeat,AddPortraits(s.ToArray()));
                }
            }
            internal void ReadLane(byte[] data){
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    four.ReceiveChanges(peerSeat,r);ReadPortraits(r);
                    if(r.ReadInt32()!=RemoteWorld || r.ReadInt32()!=LocalWorld)throw new InvalidDataException("交割路由不匹配");
                    bool consistent=ReadWarnings(r);ReadCatalogue(r);four.ReadGroup(r,peerSeat);ReadPorts(r);
                    ReceiveRadio(GetBytes(r,4096));
                    if(!consistent || Diverged){lastContact=Time.realtimeSinceStartup;return;}
                    var p=new PairPacket{Freight=GetBytes(r,PairProtocol.FreightLimit),Offer=GetBytes(r,PairProtocol.KnowledgeLimit),
                        Reply=GetBytes(r,PairProtocol.KnowledgeLimit),PadProbe=new Guid(r.ReadBytes(16)),
                        PadEcho=new Guid(r.ReadBytes(16)),HeldPad=r.ReadInt32()};
                    if(p.Freight==null)throw new InvalidDataException("缺少交割编号");
                    int pads=r.ReadInt32();
                    if(pads<0 || pads>512)throw new InvalidDataException("平台列表无效");
                    p.Pads=new int[pads];
                    for(int k=0;k<pads;k++){
                        int v=p.Pads[k]=r.ReadInt32();
                        if(!Grid.IsValidCell(v>>2) || (!PeerDestination(Grid.WorldIdx[v>>2]) && !four.Disputed(Grid.WorldIdx[v>>2])))
                            throw new InvalidDataException("平台不属于发布者");
                    }
                    var other=Ledger.Read(p.Freight);
                    bool acknowledged=other.Received==durable.Sent && other.Receipt==durable.Id;
                    bool previous=!delivered && other.Received==durable.Sent-1 && other.Receipt==durable.Previous;
                    bool same=other.Sent==durable.Received && other.Id==durable.Receipt;
                    bool next=other.Sent==durable.Received+1 && other.Previous==durable.Receipt && other.Cargo.Length!=0;
                    if((!acknowledged && !previous) || (!same && !next)){
                        FlagDifference();return;
                    }
                    if(other.Sent>durable.Received && other.Cargo.Length>0 && !IsTicket(other.Cargo))CheckParcel(other.Cargo,true);
                    int size=r.ReadInt32();
                    if(IsTicket(other.Cargo)){
                        int offset=r.ReadInt32();
                        if(size<32 || size>CabinLimit-16 || offset<0 || offset>=size ||
                           data.Length-r.BaseStream.Position!=Math.Min(PartSize,size-offset))throw new InvalidDataException("太空舱分片无效");
                        if(other.Sent==durable.Received && durable.ReceiptHash!=null && !HashPlanet(other.Cargo).SequenceEqual(durable.ReceiptHash))
                            {FlagDifference();return;}
                        if(other.Sent>durable.Received && laneCabin==null){
                            if(offset==0){laneBuffer=new MemoryStream(size);laneIncoming=other.Id;}
                            if(laneBuffer==null || laneBuffer.Length!=offset || laneIncoming!=other.Id || laneBuffer.Capacity!=size)
                                throw new InvalidDataException("太空舱数据顺序错误");
                            var part=r.ReadBytes(Math.Min(PartSize,size-offset));
                            laneBuffer.Write(part,0,part.Length);
                            if(laneBuffer.Length==size){
                                var cabin=laneBuffer.ToArray();
                                if(!Ticket(cabin).SequenceEqual(other.Cargo))throw new InvalidDataException("载具校验失败");
                                CheckParcel(cabin,true);
                                laneCabin=other.Id.ToByteArray().Concat(cabin).ToArray();laneBuffer=null;
                            }
                        }
                    }else if(size!=0 || r.BaseStream.Position!=data.Length)throw new InvalidDataException("交割尾部异常");
                    if(p.Reply!=null && durable.Previous!=Guid.Empty && p.Reply.Take(16).SequenceEqual(durable.Previous.ToByteArray()))
                        p.Reply=null;
                    ReceiveFreight(p);ReceivePads(p);
                    lastContact=Time.realtimeSinceStartup;
                }
            }
        }
    }
}
