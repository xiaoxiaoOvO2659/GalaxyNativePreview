using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static int SeatDelay(int i){return four==null?0:four.RecentDelay(i);}
    internal static string RouteName(int i){return four==null?"离线":four.RouteLabel(i);}

    private sealed partial class FourSession {
        private const int HostedMagic=0x32314447;
        // One outstanding payload per direction, shared by both transports. The
        // transport ack frees only this buffer. Saved ledgers still settle freight.
        private sealed class HostedLink {
            internal float WarnAfter;
            internal RouteCard Card;
            internal RoomServer Listener;
            internal Task<byte[]> Flight;
            internal TaskCompletionSource<byte[]> SteamWait;
            internal uint Serial;
            internal float Next,Deadline,LastGood=-100,Since;
            internal int Sent,Received,Direct,Relay,Duplicates,DirectSlices,RelaySlices;
            internal byte[] Pending;
            internal bool Fast(float now){
                return now-LastGood<2 && (Pending==null || now-Since<2);
            }
            internal void Close(){
                if(Listener!=null)Listener.Dispose();
                if(SteamWait!=null)SteamWait.TrySetCanceled();
                if(Flight!=null)ObservePeer(Flight);
                Listener=null;Flight=null;SteamWait=null;
            }
        }
        private readonly HostedLink[] routes=new HostedLink[OpeningProtocol.SeatCapacity];
        internal bool SteamHosted {get{return FourGuest && me>0 && !peersOnly && !switching &&
            joiningCode==null && steamScope!=0 && hub!=Guid.Empty && instance!=Guid.Empty;}}
        private bool CanRoute(int i){
            return me>0 && i>0 && i!=me && i<Size && !peersOnly && !switching && change==null &&
                !recovering && !blocked && !damaged && !waitingMatch && epochs[i]!=Guid.Empty && Online(0) && Online(i);
        }
        internal string RouteLabel(int i){
            if(i==me)return "本机";
            if(!Online(i))return "离线";
            if(i==0)return "房主";
            if(me==0)return links[i].play128<0 || Time.realtimeSinceStartup-links[i].play128>Lease?"核对中":"已连接";
            if(peersOnly)return Paired(i)?"好友直连":"配对中";
            return !CanRoute(i)?"核对中":routes[i].Fast(Time.realtimeSinceStartup)?"好友直连":"房主中转";
        }
        private void DropHosted(int i){
            if(routes[i]!=null)routes[i].Close();
            routes[i]=null;
            if(me==0 || i==me || i==0 || peersOnly)return;
            routes[i]=new HostedLink();
            links[i]=new Pipe{Contact=links[i].Contact};
            ready[i]=null;baseline[i]=null;basisVersion[i]=0;
            if(decodingSeat==i && !Applying){decode=null;decodingSeat=-1;}
        }
        private byte[] RelayEnvelope(int i){
            if(!CanRoute(i) || routes[i].Fast(Time.realtimeSinceStartup))return null;
            return Envelope(i);
        }
        private byte[] Envelope(int i){
            var h=routes[i];var p=links[i];
            if(h.Pending==null){
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){

                    var lane=lanes[i].SendLane();
                    if(lane.Length>LaneLimit)throw new InvalidDataException("交割分片超限");
                    WriteMail(w,lane);
                    // A full cabin fragment gets priority over subscription data.
                    if(lane.Length+550<=LaneLimit)WritePlan(w,i);else w.Write(0);
                    bool roomForSlice=s.Length+Slice+64<=LaneLimit;
                    w.Write(roomForSlice);
                    if(roomForSlice){
                        WriteFrame(w,p);
                    }
                    h.Pending=s.ToArray();h.Sent=checked(h.Sent+1);h.Since=Time.realtimeSinceStartup;
                }
            }
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write(HostedMagic);w.Write(PairProtocol.TransportProfile);w.Write(room.ToByteArray());w.Write(hub.ToByteArray());
                w.Write((byte)me);w.Write((byte)i);w.Write(instance.ToByteArray());w.Write(epochs[i].ToByteArray());
                w.Write(Epoch.ToByteArray());w.Write(h.Sent);w.Write(h.Received);w.Write(h.Pending);
                return s.ToArray();
            }
        }
        private bool ReceiveEnvelope(int i,byte[] data,bool direct){
            try{return DecodeEnvelope(i,data,direct);}
            catch(Exception ex){
                if(!PairRoom.ViewFault(ex))throw;
                var route=routes[i];
                route.LastGood=-100;
                if(Time.realtimeSinceStartup>=route.WarnAfter){
                    route.WarnAfter=Time.realtimeSinceStartup+10;
                    Debug.LogWarning("[Galaxy Peers] envelope P"+(i+1)+" "+ex);
                    Show(Player(i)+" · "+LocaleGT.T("好友消息异常，仅重试该连接"));
                }
                return false;
            }
        }
        private bool DecodeEnvelope(int i,byte[] data,bool direct){
            var h=routes[i];var p=links[i];
            using(var r=new BinaryReader(new MemoryStream(data,false))){
                if(r.ReadInt32()!=HostedMagic || !PairProtocol.CompatibleProfile(r.ReadUInt64()) || new Guid(r.ReadBytes(16))!=room ||
                    new Guid(r.ReadBytes(16))!=hub || r.ReadByte()!=i || r.ReadByte()!=me ||
                    new Guid(r.ReadBytes(16))!=epochs[i] || new Guid(r.ReadBytes(16))!=instance){
                    if(direct)return false; // Old authenticated socket drained after a new primary session.
                    throw new InvalidDataException("中转消息的房间或席位不符");
                }
                if(new Guid(r.ReadBytes(16))!=Epoch){
                    // During an ownership change peers see the new epoch on different polls.
                    // Leave sequence and acknowledgements untouched until both agree.
                    if(Time.realtimeSinceStartup>=h.WarnAfter){
                        h.WarnAfter=Time.realtimeSinceStartup+10;
                        Show(Player(i)+" · "+LocaleGT.T("好友归属版本不同，请等待房主核对"));
                    }
                    return false;
                }
                int serial=r.ReadInt32(),ack=r.ReadInt32();
                if(serial<=0 || serial>h.Received+1 || ack<0 || ack>h.Sent)throw new InvalidDataException("好友传输次序异常");
                if(ack==h.Sent && h.Pending!=null){
                    ObserveDelay(i,(int)((Time.realtimeSinceStartup-h.Since)*1000));
                    h.Pending=null;
                }
                if(direct){h.LastGood=Time.realtimeSinceStartup;h.Direct++;}else h.Relay++;
                if(serial<=h.Received){h.Duplicates++;return true;}
                var lane=ReadMail(r);
                if(lane==null || lane.Length>LaneLimit)throw new InvalidDataException("缺少好友交割账本");
                lanes[i].ReadLane(lane);ReadPlan(r,i);
                if(r.ReadBoolean()){
                    if(r.BaseStream.Length-r.BaseStream.Position>1){
                        if(direct)h.DirectSlices++;else h.RelaySlices++;
                    }
                    ReadFrame(r,p,i);
                }
                if(r.BaseStream.Position!=data.Length)throw new InvalidDataException("好友消息尾部异常");
                h.Received=serial;
                if(direct)Group.DirectResponse(Time.realtimeSinceStartup);
                return true;
            }
        }
        private byte[] HostedAnswer(int i,byte[] data){
            if(!CanRoute(i) || !ReceiveEnvelope(i,data,true))return new byte[]{0};
            return Envelope(i);
        }
        internal void HostedSteam(int i,SteamPacket packet,SteamLobby ui){
            if(!CanRoute(i))return;
            var h=routes[i];
            if(i>me && packet.Kind==SteamPacketKind.Request){
                var reply=HostedAnswer(i,packet.Body);
                try{ui.PeerReply(cards[i].Steam,packet.Sequence,reply);}
                catch(IOException){h.LastGood=-100;}
            }
            if(i<me && packet.Kind==SteamPacketKind.Reply && h.SteamWait!=null && packet.Sequence==h.Serial)
                h.SteamWait.TrySetResult(packet.Body);
        }
        private void HostedTick(){
            float now=Time.realtimeSinceStartup;
            if(SteamHosted)SteamLobby.Instance.ReceiveDirect();
            for(int i=1;i<Size;i++){
                if(!CanRoute(i))continue;
                var h=routes[i];var c=cards[i];
                try{
                if(h.Card!=c){h.Close();h.Card=c;h.Next=0;h.LastGood=-100;}
                if(c==null)continue;
                if(i>me){
                    if(c.Address==null || now<h.Next)continue;
                    if(h.Listener==null){
                        try{h.Listener=new RoomServer(IPAddress.Any,c.Secret,PairProtocol.MaxPacket,PeerPort(me,i)){ReplyWaitMs=4000};}
                        catch(SocketException){h.Next=now+5;continue;}
                    }
                    int seat=i;h.Listener.Tick(data=>HostedAnswer(seat,data));continue;
                }
                if(h.Flight!=null){
                    if(h.SteamWait!=null && now>=h.Deadline)h.SteamWait.TrySetCanceled();
                    if(!h.Flight.IsCompleted)continue;
                    var t=h.Flight;h.Flight=null;h.SteamWait=null;
                    if(t.Status!=TaskStatus.RanToCompletion || t.Result.Length==1 || !ReceiveEnvelope(i,t.Result,true)){
                        var ignored=t.Exception;
                        h.LastGood=-100;h.Next=now+4;continue;
                    }
                    h.Next=now+(links[i].Send==null && links[i].Receive==null?PortraitDelay(i,.25f):0);
                }
                if(now<h.Next)continue;
                var packet=Envelope(i);
                if(c.Steam!=0){
                    h.SteamWait=new TaskCompletionSource<byte[]>();h.Flight=h.SteamWait.Task;h.Deadline=now+3;
                    try{h.Serial=SteamLobby.Instance.PeerRequest(c.Steam,packet);}
                    catch(IOException){h.SteamWait.TrySetCanceled();}
                }else{
                    int port=PeerPort(i,me);
                    h.Flight=Task.Run(()=>Wire.Exchange(c.Address,port,c.Secret,packet,4000));
                }
                }catch(Exception fault){
                    if(!PairRoom.ViewFault(fault) || (committing!=null && committing==lanes[i]))throw;
                    h.Close();h.LastGood=-100;h.Next=now+4;
                    PairRoom.ViewWarning("direct P"+(i+1),fault);
                }
            }
        }
    }
 }
}
