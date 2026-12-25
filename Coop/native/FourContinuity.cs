using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static ulong PeerScopeId {get{return four==null?0:PeerMode?four.steamScope:four.steamScope^0x8000000000000000UL;}}
    internal static bool PeerMode {get{return four!=null && (four.peersOnly || four.switching);}}
    internal static string PeerInfo {get{return four.PeerSummary();}}
    internal static bool ContinueSteam(){return four!=null && four.LosePrimary(true);}
    internal static bool MeshCaller(CSteamID user){return PeerMode && four.SteamSeat(user)>four.me;}
    internal static bool AllowSteamPeer(CSteamID user){return four!=null && four.SteamSeat(user)>0;}
    internal static void SwitchDirect(SteamLobby ui){
        bool steam=ui.HasLobby;
        if(four==null || !four.SafeSwitch || !four.LosePrimary(steam))throw new IOException("等待保存完成及另一位好友建立直连后再试");
        four.manualPeers=true;
        if(steam)ui.DetachLobby();
    }
    internal static bool LeaveForInvite(){
        if(!PeerMode || !four.SafeSwitch)return false;
        EndFour();return true;
    }

    private sealed partial class FourSession {
        // Peer addresses are learned only from authenticated, live primary links.
        // No room codes, branch credentials or direct routes are written to saves.
        private sealed class RouteCard {
            internal bool Admitted,RemoteReady;
            internal IPAddress Address;
            internal ulong Steam;
            internal string Secret;
            internal RoomServer Listener;
            internal Guid Call;
            internal Task<byte[]> Flight;
            internal TaskCompletionSource<byte[]> SteamWait;
            internal float Next,Deadline,Started;
            internal uint Serial;
        }
        private readonly RouteCard[] cards=new RouteCard[4];
        private readonly byte[,][] secrets=new byte[4,4][];
        internal bool peersOnly,switching,meshSteam,manualPeers;
        private ulong steamSelf;
        internal ulong steamScope;
        private Task<byte[]> primaryProbe;
        private float primaryProbeAt;
        private bool returning;
        private const int PeerMagic=0x31445047;
        private static int PeerPort(int lo,int hi){return 39778+lo*2+hi-1;}
        internal bool SafeSwitch {get{return !Frozen && !damaged && change==null && !ownershipPending &&
            retiring<0 && clashes.Count==0 && committing==null && !Applying && activeSave==null && Game.Instance.CanSave();}}
        internal string PeerSummary(){
            var seats=Enumerable.Range(1,Size-1).Where(i=>i!=me && lanes[i].TradeReady).Select(i=>Player(i)).ToArray();
            return (seats.Length==0?"正在连接原房间好友":"可交割   "+string.Join("、",seats))+
                "\n公共资源记在本席，房主回来后结算。\n"+(meshSteam?"房主重新开房后，请接受新邀请。":"等待房主一键重连，原地址和席位码可自动恢复。");
        }
        private void NoteEndpoint(int i,int channel,bool steam){
            if(!steam && fourServers==null)return;
            cards[i]=new RouteCard{Address=steam?null:fourServers[channel].RemoteAddress,
                Steam=steam?SteamLobby.Instance.MemberId(channel):0};
        }
        private void WritePeers(BinaryWriter w,int to){
            w.Write(instance.ToByteArray());
            for(int k=0;k<Size;k++)w.Write(Mark.FourNames[k]??"");
            for(int i=1;i<Size;i++)if(i!=to){
                var c=cards[i];
                if(!Online(i) || c==null || (c.Address==null && c.Steam==0)){w.Write((byte)0);continue;}
                if(c.Address!=null){
                    w.Write((byte)1);w.Write(c.Address.ToString());
                    if(secrets[i,to]==null)secrets[i,to]=secrets[to,i]=Wire.Nonce();
                    w.Write(secrets[i,to]);
                }else{w.Write((byte)2);w.Write(c.Steam);w.Write(BitConverter.ToUInt64(instance.ToByteArray(),0)|1UL);}
            }
        }
        private void ReadPeers(BinaryReader r){
            var origin=new Guid(r.ReadBytes(16));
            if(origin==Guid.Empty || (hub!=Guid.Empty && hub!=origin))throw new InvalidDataException("房主会话已变化，请重新连接");
            hub=origin;
            for(int k=0;k<Size;k++)ReadNickname(r,k);
            for(int i=1;i<Size;i++)if(i!=me){
                int kind=r.ReadByte();var old=cards[i];
                if(kind==0)continue;
                if(kind==1 && joiningCode!=null){
                    string ip=r.ReadString();byte[] key=r.ReadBytes(32);
                    if(key.Length!=32)throw new InvalidDataException("好友连接信息不完整");
                    try{
                        var address=Wire.Address(ip);var secret=Convert.ToBase64String(key);
                        if(old==null || !address.Equals(old.Address) || old.Secret!=secret)
                            cards[i]=new RouteCard{Address=address,Secret=secret};
                    }
                    catch(InvalidDataException){cards[i]=null;continue;} // Non-private routes are never dialled.
                }else if(kind==2 && joiningCode==null){
                    ulong id=r.ReadUInt64();steamScope=r.ReadUInt64();steamSelf=SteamLobby.Instance.SelfId;
                    if(!SteamLobby.ValidAccounts(steamSelf,id))throw new InvalidDataException("好友 Steam 身份不符");
                    if(old==null || old.Steam!=id)cards[i]=new RouteCard{Steam=id};
                }else throw new InvalidDataException("好友连接类型不符");
            }
        }
        internal int SteamSeat(CSteamID id){
            if((PeerMode?!meshSteam:!SteamHosted) || id==CSteamID.Nil)return -1;
            for(int i=1;i<Size;i++)if(cards[i]!=null && cards[i].Steam==id.m_SteamID && (PeerMode || CanRoute(i)))return i;
            return -1;
        }
        private bool TryContinue(Task<byte[]> done){
            if(done.Status==TaskStatus.RanToCompletion)return false;
            var ex=done.Exception==null?null:done.Exception.GetBaseException();
            if(ex is InvalidDataException || !(done.IsCanceled || ex is IOException || ex is SocketException || ex is TimeoutException))return false;
            if(!LosePrimary(joiningCode==null))return false;
            if(meshSteam)SteamLobby.Instance.DetachLobby();
            return true;
        }
        internal bool LosePrimary(bool steam){
            if(me==0 || !FourGuest || Size<3 || peersOnly || switching || !linkSaved || ClosingRoom || Frozen ||
                change!=null || ownershipPending || clashes.Count!=0 || damaged || retiring>=0 ||
                !cards.Any(c=>c!=null && (steam?c.Steam!=0:c.Address!=null)))return false;
            RememberFriends(true);
            for(int i=1;i<Size;i++)if(cards[i]!=null && !cards[i].Admitted)cards[i]=null;
            if(!cards.Any(c=>c!=null))return false;
            retryPrimaryAt=0;priorPrimary=instance;meshSteam=steam;switching=true;
            for(int i=0;i<Size;i++)links[i].Contact=-100;
            Show("正在切换至好友直连，等待本机保存完成");return true;
        }
        private void BeginPeers(){
            var saved=(RouteCard[])cards.Clone();
            bool steam=meshSteam,manual=manualPeers;var prior=hub;
            Connect();hub=prior;CancelAuto();linkSaved=true;
            Array.Copy(saved,cards,4);meshSteam=steam;peersOnly=true;manualPeers=manual;
            if(!steam)for(int i=me+1;i<Size;i++)if(cards[i]!=null){
                try{cards[i].Listener=new RoomServer(IPAddress.Any,cards[i].Secret,PairProtocol.MaxPacket,PeerPort(me,i),15000){ReplyWaitMs=45000};}
                catch(SocketException e){cards[i]=null;fourIssue="好友直连端口不可用 "+PeerPort(me,i)+" · "+e.SocketErrorCode;Show(fourIssue);}
            }
            Show("正在连接原房间好友。公共资源重连后结算");
            Debug.Log("[Galaxy Peers] activated P"+(me+1));
        }
        private void ClosePeers(){
            foreach(var c in cards)if(c!=null){
                if(c.Listener!=null)c.Listener.Dispose();
                if(c.SteamWait!=null)c.SteamWait.TrySetCanceled();
                if(c.Flight!=null)ObservePeer(c.Flight);
            }
            if(primaryProbe!=null)ObservePeer(primaryProbe);
            manualPeers=false;primaryProbe=null;primaryProbeAt=0;peersOnly=switching=meshSteam=returning=false;
            Array.Clear(cards,0,4);Array.Clear(secrets,0,16);
            hub=Guid.Empty;writtenRoutes=null;saveRoutesAt=0;
        }
        private static void ObservePeer(Task<byte[]> t){
            t.ContinueWith(x=>{var ignored=x.Exception;},TaskContinuationOptions.OnlyOnFaulted);
        }
        private byte[] ReturnProbe(){return BitConverter.GetBytes(PeerMagic).Concat(room.ToByteArray()).Concat(BitConverter.GetBytes(PairProtocol.Profile)).ToArray();}
        internal bool IsReturnProbe(byte[] data){return me==0 && instance!=Guid.Empty && data.Length==28 && data.SequenceEqual(ReturnProbe());}
        private void CheckReturn(float now){
            if(primaryProbe!=null && primaryProbe.IsCompleted){
                var t=primaryProbe;primaryProbe=null;primaryProbeAt=now+4;
                if(t.Status==TaskStatus.RanToCompletion)returning=t.Result.SequenceEqual(ReturnProbe());
                else {var ignored=t.Exception;}
            }
            if(!returning && primaryProbe==null && now>=primaryProbeAt)primaryProbe=fourExchange(ReturnProbe());
            if(returning && SafeSwitch){
                Connect();fourIssue=null;
                Show("房主已返回，正在核对交割并合并公共数据");
                Debug.Log("[Galaxy Peers] returning to primary");
            }
        }
        // Higher seat polls lower seat. A fresh pipe requires a new full subscription
        // before its existing durable pair ledger can authorize a departure.
        private void NewPipe(int i,Guid call){
            ResetTrade(i,call);cards[i].RemoteReady=false;
            links[i]=new Pipe{Instance=call};ready[i]=null;basisVersion[i]=0;baseline[i]=null;
            if(decodingSeat==i && !Applying){decode=null;decodingSeat=-1;}
        }
        private byte[] PeerPacket(int i,int serial){
            var p=links[i];
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write(PeerMagic);w.Write(PairProtocol.Profile);w.Write(packs);w.Write(room.ToByteArray());
                w.Write(Branch);w.Write(Epoch.ToByteArray());w.Write(me);w.Write(i);
                foreach(int id in Mark.FourHomes){w.Write(id);w.Write(SeatOf(Mark,id));}
                w.Write(Mark.FourOwners.Count);
                foreach(var row in Mark.FourOwners.OrderBy(x=>x.Key)){w.Write(row.Key);w.Write(row.Value);}
                w.Write(p.Instance.ToByteArray());w.Write(serial);
                WriteNickname(w);WritePlan(w,i);w.Write(confirmed[i]);
                WriteMail(w,lanes[i].SendLane());
                WriteFrame(w,p);PeerOut+=s.Length;return s.ToArray();
            }
        }
        internal long PeerIn,PeerOut;
        private void ReadDirect(int i,byte[] data,bool request){
            PeerIn+=data.Length;
            using(var r=new BinaryReader(new MemoryStream(data,false))){
                if(r.ReadInt32()!=PeerMagic || r.ReadUInt64()!=PairProtocol.Profile || r.ReadByte()!=packs ||
                    new Guid(r.ReadBytes(16))!=room || r.ReadString()!=Branch || new Guid(r.ReadBytes(16))!=Epoch ||
                    r.ReadInt32()!=i || r.ReadInt32()!=me)throw new InvalidDataException("好友直连身份、版本或存档分支不符");
                foreach(int id in Mark.FourHomes)if(r.ReadInt32()!=id || r.ReadInt32()!=SeatOf(Mark,id))
                    throw new InvalidDataException("好友初始星球归属不一致");
                if(r.ReadInt32()!=Mark.FourOwners.Count)throw new InvalidDataException("请等待房主核对星球归属");
                foreach(var row in Mark.FourOwners.OrderBy(x=>x.Key))
                    if(r.ReadInt32()!=row.Key || r.ReadInt32()!=row.Value)throw new InvalidDataException("好友星球归属表不一致");
                var idCall=new Guid(r.ReadBytes(16));int serial=r.ReadInt32();
                var p=links[i];
                // A restarted listener may receive a tail fragment of the old
                // connection. Ask for a fresh hello without applying that fragment.
                if(request && p.Instance!=idCall && serial>1)throw new TimeoutException();
                if(request && p.Instance!=idCall && serial==1 && idCall!=Guid.Empty){
                    if(Online(i) || Applying || committing!=null)throw new TimeoutException();
                    NewPipe(i,idCall);p=links[i];
                }
                if(request && p.Sequence>0 && !Online(i))throw new TimeoutException();
                if(idCall==Guid.Empty || idCall!=p.Instance || serial<1 || serial!=p.Sequence+1)
                    throw new InvalidDataException("好友直连次序异常");
                ReadNickname(r,i);ReadPlan(r,i);bool readyOnPeer=r.ReadBoolean();
                var msg=ReadMail(r);
                if(msg==null)throw new InvalidDataException("缺少好友交割账本");
                p.Contact=Time.realtimeSinceStartup;p.Sequence=serial;
                lanes[i].ReadLane(msg);ReadFrame(r,p,i);cards[i].RemoteReady=readyOnPeer;
            }
        }
        private void RetryPeerLater(int i,string reason){
            links[i].Contact=-100;confirmed[i]=false;
            var card=cards[i];card.RemoteReady=false;card.Call=Guid.Empty;
            card.Next=Time.realtimeSinceStartup+10;
            Show(Player(i)+" · "+LocaleGT.T("直连核对失败，10 秒后自动重试")+" · "+reason);
        }
        private byte[] PeerAnswer(int i,byte[] data){
            if(!peersOnly || i<=me || cards[i]==null || returning || Time.realtimeSinceStartup<cards[i].Next)return new byte[]{0};
            if(data.Length>=4 && BitConverter.ToInt32(data,0)==HostedMagic)return new byte[]{0};
            try{ReadDirect(i,data,true);return PeerPacket(i,links[i].Sequence);}
            catch(TimeoutException){return new byte[]{0};}
            catch(Exception e){
                RetryPeerLater(i,e.GetBaseException().Message);
                Debug.LogWarning("[Galaxy Peers] "+e);
                return new byte[]{2};
            }
        }
        private void PeerTick(){
            float now=Time.realtimeSinceStartup;
            if(meshSteam){
                if(!SteamLobby.Instance.PeerAvailable){Later();EndFour();return;}
                if(SteamLobby.Instance.SelfId!=steamSelf)
                    throw new IOException("好友直连中断，请核对 Steam 登录状态");
                SteamLobby.Instance.ReceiveDirect();
            }else if(!manualPeers)CheckReturn(now);
            if(!peersOnly || returning)return;
            for(int i=1;i<Size;i++){
                var c=cards[i];if(i==me || c==null || float.IsPositiveInfinity(c.Next))continue;
                if(!Online(i))c.RemoteReady=false;
                if(i>me){
                    int seat=i;
                    if(c.Listener!=null)c.Listener.Tick(data=>PeerAnswer(seat,data));
                    continue;
                }
                if(c.Flight!=null){
                    if(c.SteamWait!=null && now>=c.Deadline)c.SteamWait.TrySetCanceled();
                    if(!c.Flight.IsCompleted)continue;
                    var t=c.Flight;c.Flight=null;c.SteamWait=null;
                    if(t.Status!=TaskStatus.RanToCompletion || t.Result.Length==1){
                        if(meshSteam && t.Status!=TaskStatus.RanToCompletion)SteamLobby.Instance.RotatePeer(c.Steam);
                        var error=t.Exception;
                        if((error!=null && error.GetBaseException() is InvalidDataException) || (t.Status==TaskStatus.RanToCompletion && t.Result[0]!=0))
                            {RetryPeerLater(i,LocaleGT.T("拒绝直连，停止交割并核对版本和存档"));continue;}
                        links[i].Contact=-100;confirmed[i]=false;c.Call=Guid.Empty;c.Next=now+2;continue;
                    }
                    if(links[i].Sequence>0 && !Online(i)){c.Call=Guid.Empty;confirmed[i]=false;continue;}
                    try{ReadDirect(i,t.Result,false);}catch(Exception bad){
                        if(!PairRoom.ViewFault(bad) || committing==lanes[i] && committing!=null)throw;
                        RetryPeerLater(i,bad.Message);continue;
                    }
                    ObserveDelay(i,(int)((now-c.Started)*1000));
                    c.Next=now+(links[i].Send==null && links[i].Receive==null?PortraitDelay(i,.32f):0);
                }
                if(now<c.Next || Applying || committing!=null || (meshSteam && !SteamLobby.Instance.MeshReady(c.Steam,now)))continue;
                if(c.Call==Guid.Empty || (links[i].Sequence>0 && !Online(i))){
                    c.Call=Guid.NewGuid();NewPipe(i,c.Call);
                }
                c.Started=now;byte[] packet=PeerPacket(i,checked(links[i].Sequence+1));
                if(meshSteam){
                    c.SteamWait=new TaskCompletionSource<byte[]>();c.Flight=c.SteamWait.Task;c.Deadline=now+45;
                    try{c.Serial=SteamLobby.Instance.PeerRequest(c.Steam,packet);}
                    catch(IOException){c.SteamWait.TrySetCanceled();}
                }else{
                    int port=PeerPort(i,me);
                    c.Flight=Task.Run(()=>Wire.Exchange(c.Address,port,c.Secret,packet,45000));
                }
            }
        }
        internal static void SteamRoute(int i,SteamPacket packet,SteamLobby ui){
            var session=four;
            if(session==null || !session.peersOnly || !session.meshSteam || i<1)return;
            var c=session.cards[i];
            if(c==null || float.IsPositiveInfinity(c.Next))return;
            if(i>session.me && packet.Kind==SteamPacketKind.Request)
                try{ui.PeerReply(c.Steam,packet.Sequence,session.PeerAnswer(i,packet.Body));}
                catch(IOException){session.links[i].Contact=-100;session.confirmed[i]=false;}
            if(i<session.me && packet.Kind==SteamPacketKind.Reply && c.SteamWait!=null && packet.Sequence==c.Serial)
                c.SteamWait.TrySetResult(packet.Body);
        }
    }
    internal static void DirectPacket(CSteamID sender,SteamPacket p,SteamLobby ui){
        if(PeerMode)FourSession.SteamRoute(four.SteamSeat(sender),p,ui);
        else if(four!=null)four.HostedSteam(four.SteamSeat(sender),p,ui);
    }
 }
 public sealed partial class SteamLobby {
    internal ulong MemberId(int i){return fourPeers[i].m_SteamID;}
    internal bool PeerAvailable {get{return SteamReady();}}
    internal ulong SelfId {get{return SteamUser.GetSteamID().m_SteamID;}}
    private CSteamID meshRoom;
    private readonly Dictionary<ulong,int> meshPaths=new Dictionary<ulong,int>();
    private readonly Dictionary<ulong,RoomPipe> meshPipes=new Dictionary<ulong,RoomPipe>();
    private sealed class MeshHealth {
        internal uint Probe;
        internal float Next,Last,Until;
        internal int Wins;
    }
    private readonly Dictionary<ulong,MeshHealth> meshHealth=new Dictionary<ulong,MeshHealth>();
    private int incomingPath;
    internal void DetachLobby(){
        if(directScope==0 && HasLobby)meshRoom=lobby;
        ResetRoom("原房主离线，转入好友直连",true,true);
    }
    private void ReleaseMesh(){
        foreach(var pipe in meshPipes.Values)pipe.Close();
        meshPipes.Clear();meshPaths.Clear();meshHealth.Clear();
        var old=meshRoom;meshRoom=CSteamID.Nil;
        if(old!=CSteamID.Nil && old!=lobby)SteamMatchmaking.LeaveLobby(old);
    }
    internal bool MeshReady(ulong to,float now){
        int path;if(!meshPaths.TryGetValue(to,out path) || path!=2)return true;
        RoomPipe pipe;
        if(meshPipes.TryGetValue(to,out pipe) && pipe.Ready)return true;
        if(now>=meshHealth[to].Until)RotatePeer(to);
        return false;
    }
    internal void RotatePeer(ulong to){
        int path;meshPaths.TryGetValue(to,out path);
        int next=(path+1)%(meshRoom==CSteamID.Nil?2:3);
        meshPaths[to]=next;meshHealth[to]=new MeshHealth{Until=Time.realtimeSinceStartup+25};
        RoomPipe pipe;
        if(meshPipes.TryGetValue(to,out pipe)){pipe.Close();meshPipes.Remove(to);}
        if(next==2)meshPipes[to]=new RoomPipe(meshRoom.m_SteamID,to,false);
        TraceNet("peer retry path="+next);
    }
    private void MeshSend(ulong to,SteamPacket p,int path){
        if(path==2){
            RoomPipe pipe;
            if(!meshPipes.TryGetValue(to,out pipe) || !pipe.Ready)throw new IOException("Lobby peer not ready");
            if(p.Kind==SteamPacketKind.Reply)pipe.ConfirmByResponse();
            pipe.Queue(p.Encode(),Time.realtimeSinceStartup);
        }else if(path==1)SendClassic(new CSteamID(to),p,ClassicChannel+1);
        else SendTo(new CSteamID(to),p,Channel+1);
    }
    private void MeshInput(CSteamID from,byte[] bytes,int path){
        if(!NativeMod.PeerMode || !NativeMod.AllowSteamPeer(from) || from.m_SteamID==SelfId)return;
        var p=SteamPacket.Decode(bytes);
        if(p.Lobby!=PeerScope || PeerScope==0)return;
        if(path==0 && p.Kind==SteamPacketKind.Probe){
            MeshSend(from.m_SteamID,new SteamPacket(SteamPacketKind.ProbeReply,PeerScope,p.Sequence,Empty),0);return;
        }
        if(path==0 && p.Kind==SteamPacketKind.ProbeReply){
            MeshHealth h;
            if(meshHealth.TryGetValue(from.m_SteamID,out h) && p.Sequence==h.Probe){
                h.Probe=0;h.Wins++;h.Last=Time.realtimeSinceStartup;
            }
            return;
        }
        incomingPath=path;
        try{NativeMod.DirectPacket(from,p,this);}finally{incomingPath=0;}
    }
    private void MeshMessage(LobbyChatMsg_t msg){
        if(meshRoom==CSteamID.Nil || msg.m_ulSteamIDLobby!=meshRoom.m_SteamID || !NativeMod.PeerMode)return;
        try{
            CSteamID from;EChatEntryType kind;var b=new byte[4096];
            int n=SteamMatchmaking.GetLobbyChatEntry(meshRoom,(int)msg.m_iChatID,out from,b,b.Length,out kind);
            ulong id=from.m_SteamID;
            if(n<43 || n>b.Length || id!=msg.m_ulSteamIDUser || id==SelfId || !NativeMod.AllowSteamPeer(from) ||
               kind!=EChatEntryType.k_EChatEntryTypeChatMsg || BitConverter.ToInt32(b,0)!=RoomPipe.Magic ||
               BitConverter.ToUInt64(b,4)!=meshRoom.m_SteamID || BitConverter.ToUInt64(b,12)!=SelfId)return;
            Array.Resize(ref b,n);
            RoomPipe pipe;
            if(!meshPipes.TryGetValue(id,out pipe) || pipe.NewOffer(b)){
                if(n!=299 || b[36]!=1 || !NativeMod.MeshCaller(from))return;
                if(pipe!=null)pipe.Close();
                meshPipes[id]=pipe=new RoomPipe(meshRoom.m_SteamID,id,true);
            }
            var raw=pipe.Input(b,SelfId,Time.realtimeSinceStartup);
            if(raw!=null)MeshInput(from,raw,2);
        }catch(Exception ex){TraceNet("peer Lobby "+ex.GetType().Name);}
    }
    private static ulong PeerScope {get{return NativeMod.PeerScopeId;}}
    internal uint PeerRequest(ulong to,byte[] data){
        uint serial=NextSequence();
        int path=0;
        if(NativeMod.PeerMode && meshPaths.TryGetValue(to,out path) && path!=0){
            var h=meshHealth[to];float now=Time.realtimeSinceStartup;
            if(h.Wins>=3 && now-h.Last<6){meshPaths[to]=path=0;TraceNet("peer upgraded to P2P");}
            else if(now>=h.Next){
                if(h.Probe!=0)h.Wins=0;
                h.Probe=NextSequence();h.Next=now+5;
                try{MeshSend(to,new SteamPacket(SteamPacketKind.Probe,PeerScope,h.Probe,Empty),0);}
                catch(IOException){h.Wins=0;}
            }
        }
        MeshSend(to,new SteamPacket(SteamPacketKind.Request,PeerScope,serial,data),path);return serial;
    }
    internal void PeerReply(ulong to,uint serial,byte[] data){
        MeshSend(to,new SteamPacket(SteamPacketKind.Reply,PeerScope,serial,data),incomingPath);
    }
    internal void ReceiveDirect(){
        Receive(true);
        if(!NativeMod.PeerMode)return;
        try{
            uint size;CSteamID from;
            for(int i=0;i<16 && SteamNetworking.IsP2PPacketAvailable(out size,ClassicChannel+1);i++){
                if(classicBuffer==null)classicBuffer=new byte[1024*1024];
                if(!SteamNetworking.ReadP2PPacket(classicBuffer,(uint)classicBuffer.Length,out size,out from,ClassicChannel+1))break;
                if(size<SteamPacket.HeaderSize || size>SteamPacket.HeaderSize+SteamPacket.MaxBodySize)continue;
                var b=new byte[size];Buffer.BlockCopy(classicBuffer,0,b,0,b.Length);MeshInput(from,b,1);
            }
        }catch(Exception ex){TraceNet("peer legacy "+ex.GetType().Name);}
        foreach(var pipe in meshPipes.Values)try{
            var b=pipe.Poll(Time.realtimeSinceStartup);
            if(b!=null)SteamMatchmaking.SendLobbyChatMsg(meshRoom,b,b.Length);
        }catch(Exception ex){TraceNet("peer Poll "+ex.GetType().Name);}
    }
 }
}
