using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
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
                    if(i==me || !lanes[i].TradeReady)continue;
                    lanes[i].CommitTick();
                    if(committing!=null)return true;
                }
                return false;
            }
        }

        private sealed partial class PairRoom
        {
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
            internal bool TradeReady {get{
                return fourLane && four!=null && four.Paired(peerSeat) && freightReady && !broken && fault==null &&
                    Time.realtimeSinceStartup-lastContact<15f && !ClosingRoom;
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
            private void BindLane(int other,FourSession session){
                peerSeat=other;
                binding.Binding=Guid.Parse(replica.FourId);
                binding.NativePeer=StartAnchor(replica.FourHomes,other);
                binding.Peer=FourColony(binding.Binding,other);
                journal=Path.Combine(FreightRoot,"Four",binding.Local.ToString("N")+"-"+other+".head");
                byte[] bytes;
                if(replica.FourBooks.TryGetValue(other,out bytes)){
                    using(var r=new BinaryReader(new MemoryStream(bytes,false))){
                        if(r.ReadInt32()!=0x32425447 || new Guid(r.ReadBytes(16))!=binding.Local ||
                           new Guid(r.ReadBytes(16))!=binding.Peer)throw new InvalidDataException("交割双方身份不符");
                        durable=Ledger.Read(GetBytes(r,CabinLimit+256));
                        laneOffer=GetBytes(r,PairProtocol.KnowledgeLimit);laneReply=GetBytes(r,PairProtocol.KnowledgeLimit);
                        ReadSavedPublic(r);
                        if(r.BaseStream.Position!=bytes.Length)throw new InvalidDataException("未知交割存档格式");
                    }
                }else durable=new Ledger();
                InitPublic();savedOffer=laneOffer;savedReply=laneReply;
                CheckKnowledge(savedOffer,durable.Id,true);
                CheckKnowledge(savedReply,durable.Receipt,true);
                if(durable.Sent>0 && replica.FourClosed[other]!=durable.Id.ToString())CheckParcel(durable.Cargo,false);
                head=LaneStamp();
                string checkpoint;
                if(ReadHead(out checkpoint)!=head){session.BadLedger(other);return;}
                ResumeDepartures();
            }
            private void StageBook(){
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    w.Write(0x32425447);w.Write(binding.Local.ToByteArray());w.Write(binding.Peer.ToByteArray());
                    PutBytes(w,writing.Encode(true));PutBytes(w,laneOffer);PutBytes(w,laneReply);
                    StagePublic(w);replica.FourBooks[peerSeat]=s.ToArray();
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
            internal byte[] SendLane(){
                var packet=new PairPacket{Freight=SendFreight()};
                SendKnowledge(packet);SendPads(packet);
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    w.Write(LocalWorld);w.Write(RemoteWorld);WriteCatalogue(w);
                    four.AddGroup(w,peerSeat);w.Write(four.WarpFrom);w.Write((byte)four.PortStatus(peerSeat));
                    PutBytes(w,SendRadio());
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
                    ReadCatalogue(r);four.ReadGroup(r,peerSeat);ReadPorts(r);
                    ReceiveRadio(GetBytes(r,4096));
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
                    if(other.Sent>durable.Received && other.Cargo.Length>0 && !IsTicket(other.Cargo))CheckParcel(other.Cargo,true);
                    int size=r.ReadInt32();
                    if(IsTicket(other.Cargo)){
                        int offset=r.ReadInt32();
                        if(size<32 || size>CabinLimit-16 || offset<0 || offset>=size ||
                           data.Length-r.BaseStream.Position!=Math.Min(PartSize,size-offset))throw new InvalidDataException("太空舱分片无效");
                        if(other.Sent==durable.Received && durable.ReceiptHash!=null && !HashPlanet(other.Cargo).SequenceEqual(durable.ReceiptHash))
                            throw new InvalidDataException("已收载具内容发生变化");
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
