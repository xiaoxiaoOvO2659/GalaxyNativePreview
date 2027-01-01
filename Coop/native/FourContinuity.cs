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
        if(four==null || !four.SafeReturn || !four.LosePrimary(steam))throw new IOException("等待保存完成及另一位好友建立直连后再试");
        if(steam)ui.DetachLobby();
    }
    internal static bool LeaveForInvite(){
        if(!PeerMode || !four.SafeReturn)return false;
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
        private readonly RouteCard[] cards=new RouteCard[OpeningProtocol.SeatCapacity];
        private byte[,][] secrets;
        internal bool peersOnly,switching,meshSteam;
        private float returnAfter;
        private ulong steamSelf;
        internal ulong steamScope;
        private Task<byte[]> primaryProbe;
        private float primaryProbeAt;
        private const int PeerMagic=0x31445047;
        private static int PeerPort(int lo,int hi){return hi<4?39778+lo*2+hi-1:(hi<220?40100:5000)+hi*(hi-1)/2+lo;}
        private bool SwitchReady {get{return !Frozen && !damaged && !InChange &&
            retiring<0 && committing==null && (!Applying || Codec.PreviewOnly121) && activeSave==null;}}
        internal bool SafeSwitch {get{return SwitchReady && !ownershipPending && clashes.Count==0 && Game.Instance.CanSave();}}
        // Claims require the coordinator. Restore the route before asking it to reconcile them.
        // Save barriers stay in SwitchReady for operations that mutate the world.
        internal bool SafeReturn {get{return !Frozen && !DeferConnection;}}
        internal string PeerSummary(){
            var seats=Enumerable.Range(1,Size-1).Where(i=>i!=me && Paired(i)).Select(i=>Player(i)).ToArray();
            return (seats.Length==0?"正在连接原房间好友":"已连接   "+string.Join("、",seats))+
                "\n公共资源记在本席，房主回来后结算。\n"+(meshSteam?"正在自动查找房主的 Steam 房间。":"房主上线后将自动恢复原连接。");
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
                InChange || damaged || retiring>=0 ||
                !cards.Any(c=>c!=null && (steam?c.Steam!=0:c.Address!=null)))return false;
            RememberFriends(true);
            for(int i=1;i<Size;i++)if(cards[i]!=null && !cards[i].Admitted)cards[i]=null;
            if(!cards.Any(c=>c!=null))return false;
            retryPrimaryAt=0;priorPrimary=instance;meshSteam=steam;switching=true;
            LastOwnerForMesh=steam?SteamLobby.Instance.CurrentHost:0;
            for(int i=0;i<Size;i++)links[i].Contact=-100;
            Show("正在切换至好友直连，等待本机保存完成");return true;
        }
        private void BeginPeers(){
            var saved=(RouteCard[])cards.Clone();
            bool steam=meshSteam;var prior=hub;
            ulong original=switching?LastOwnerForMesh:0,self=steamSelf,scope=steamScope;
            Connect();hub=prior;CancelAuto();linkSaved=true;
            if(steam){
                steamSelf=self;steamScope=scope;
                LastOwnerForMesh=original!=0?original:LastOwner;
            }
            Array.Copy(saved,cards,Size);meshSteam=steam;peersOnly=true;
            // Let peer handshakes settle even when the player requested the switch.
            // Only the explicit offline preference disables host discovery.
            returnAfter=Time.realtimeSinceStartup+3f;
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
            returnAfter=0;primaryProbe=null;primaryProbeAt=0;peersOnly=switching=meshSteam=false;
            LastOwnerForMesh=cachedHostRoom=steamSelf=steamScope=0;
            Array.Clear(cards,0,OpeningProtocol.SeatCapacity);Array.Clear(secrets,0,secrets.Length);
            hub=Guid.Empty;writtenRoutes=null;saveRoutesAt=0;
        }
        private static void ObservePeer(Task<byte[]> t){
            t.ContinueWith(x=>{var ignored=x.Exception;},TaskContinuationOptions.OnlyOnFaulted);
        }
        private byte[] ReturnProbe(){return BitConverter.GetBytes(PeerMagic).Concat(room.ToByteArray()).Concat(BitConverter.GetBytes(PairProtocol.TransportProfile)).ToArray();}
        internal static bool ProbeEnvelope(byte[] data){return data.Length==28 && BitConverter.ToInt32(data,0)==PeerMagic;}
        internal bool IsReturnProbe(byte[] data){return me==0 && instance!=Guid.Empty && !damaged && change==null && !Frozen && ProbeEnvelope(data) && data.Skip(4).Take(16).SequenceEqual(room.ToByteArray()) && PairProtocol.CompatibleProfile(BitConverter.ToUInt64(data,20));}
        private void CheckReturn(float now){
            bool returning=false;
            if(primaryProbe!=null && primaryProbe.IsCompleted){
                var t=primaryProbe;primaryProbe=null;
                if(t.Status==TaskStatus.RanToCompletion)returning=now-primaryProbeAt<=8 && t.Result!=null && t.Result.SequenceEqual(ReturnProbe());
                else {var ignored=t.Exception;}
                primaryProbeAt=now+(returning?1:2);
            }
            if(!returning && primaryProbe==null && now>=primaryProbeAt)try{primaryProbeAt=now;primaryProbe=fourExchange(ReturnProbe());}
            catch(Exception e){primaryProbeAt=now+2;Debug.LogWarning("[Galaxy return] "+e.Message);}
            if(returning && SafeReturn){
                Connect();coldTcp=true;fourIssue=null;
                Show("房主已返回，正在核对交割并合并公共数据");
                Debug.Log("[Galaxy Peers] returning to primary");
            }
        }
        // Higher seat polls lower seat. A fresh pipe authenticates the control
        // lane and checks the existing durable ledger independently of rendering.
        private void NewPipe(int i,Guid call){
            ResetTrade(i,call);cards[i].RemoteReady=false;
            links[i]=new Pipe{Instance=call};ready[i]=null;basisVersion[i]=0;baseline[i]=null;
            if(decodingSeat==i && !Applying){decode=null;decodingSeat=-1;}
        }
        private sealed partial class Pipe {
            internal bool ChatOnly117;
        }
        private byte[] PeerPacket(int i,int serial){
            var p=links[i];
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write(PeerMagic);w.Write(PairProtocol.TransportProfile);w.Write(packs);w.Write(room.ToByteArray());
                w.Write(Branch);w.Write(Epoch.ToByteArray());w.Write(me);w.Write(i);
                foreach(int id in Mark.FourHomes){w.Write(id);w.Write(SeatOf(Mark,id));}
                w.Write(Mark.FourOwners.Count);
                foreach(var row in Mark.FourOwners.OrderBy(x=>x.Key)){w.Write(row.Key);w.Write(row.Value);}
                w.Write(p.Instance.ToByteArray());w.Write(serial);
                WriteNickname(w);WritePlan(w,i);w.Write(PeerReady(confirmed[i] || p.ChatOnly117));
                WriteMail(w,p.ChatOnly117?(DirectChat(i,true)??new byte[]{0}):lanes[i].SendLane());
                WriteFrame(w,p);PeerOut+=s.Length;return s.ToArray();
            }
        }
        internal long PeerIn,PeerOut;
        private void ReadDirect(int i,byte[] data,bool request){
            PeerIn+=data.Length;
            using(var r=new BinaryReader(new MemoryStream(data,false))){
                bool limited=ReadPeerRoster117(r,i);
                var idCall=new Guid(r.ReadBytes(16));int serial=r.ReadInt32();
                var p=links[i];
                // A restarted listener may receive a tail fragment of the old
                // connection. Ask for a fresh hello without applying that fragment.
                if(request && p.Instance!=idCall && serial>1)throw new TimeoutException();
                if(request && p.Instance!=idCall && serial==1 && idCall!=Guid.Empty){
                    if(Online(i) || (Applying && !Codec.PreviewOnly121) || SceneMutation140)throw new TimeoutException();
                    NewPipe(i,idCall);p=links[i];
                }
                if(request && p.Sequence>0 && !Online(i))throw new TimeoutException();
                if(idCall==Guid.Empty || idCall!=p.Instance || serial<1 || serial!=p.Sequence+1)
                    throw new InvalidDataException("好友直连次序异常");
                if(limited!=p.ChatOnly117){
                    p.ChatOnly117=limited;confirmed[i]=false;
                    if(limited)Show(Player(i,8)+" · "+LocaleGT.T("好友归属版本不同，请等待房主核对"));
                    else QueueViews(-1);
                }
                ReadNickname(r,i);ReadPlan(r,i);byte readyFlags=r.ReadByte();
                var msg=ReadMail(r);
                if(msg==null)throw new InvalidDataException("缺少好友交割账本");
                p.Contact=Time.realtimeSinceStartup;p.Sequence=serial;
                bool remoteReady=ReadPeerReady(i,readyFlags);
                cards[i].RemoteReady=!limited && remoteReady;
                if(limited)ReadDirectChat(i,msg);
                else lanes[i].ReadLane(msg);
                ReadFrame(r,p,i);
                // Direct lanes carry group chat without a host community heartbeat.
                Group.Last=p.Contact;
                Group.DirectResponse(p.Contact);
                if(!request){
                    int ms=Math.Max(1,Math.Min(15000,(int)((p.Contact-cards[i].Started)*1000)));
                    Group.Sample(ms);ObserveDelay(i,ms);
                }
            }
        }
        // Saved peer routes are authenticated independently of the ownership snapshot.
        // Compare all rows before accepting mail. Never grant a world from a peer report.
        private bool ReadPeerRoster117(BinaryReader r,int seat){
            Guid branch;
            if(r.ReadInt32()!=PeerMagic || !PairProtocol.CompatibleProfile(r.ReadUInt64()) || r.ReadByte()!=packs ||
                new Guid(r.ReadBytes(16))!=room || !Guid.TryParseExact(r.ReadString(),"N",out branch))
                throw new InvalidDataException("好友直连身份、版本或存档分支不符");
            Guid epoch=new Guid(r.ReadBytes(16));
            if(r.ReadInt32()!=seat || r.ReadInt32()!=me)throw new InvalidDataException("好友直连身份、版本或存档分支不符");
            bool limited=branch.ToString("N")!=Branch || epoch!=Epoch;
            foreach(int id in Mark.FourHomes){
                if(r.ReadInt32()!=id)throw new InvalidDataException("好友初始星球归属不一致");
                int owner=r.ReadInt32();
                if(id==-1 && owner==-1)continue;
                if(id<0 || owner<0 || owner>=Size)throw new InvalidDataException("归属表异常");
                int local=SeatOf(Mark,id);
                if(owner!=local && (owner==me || owner==seat || local==me || local==seat))limited=true;
            }
            int count=r.ReadInt32(),previous=-1;
            if(count<0 || count>255)throw new InvalidDataException("归属表异常");
            int relevant=0;
            foreach(var row in Mark.FourOwners)if(row.Value==me || row.Value==seat)relevant++;
            for(int k=0;k<count;k++){
                int id=r.ReadInt32(),owner=r.ReadInt32(),local;
                if(id<=previous || id>=255 || owner<0 || owner>=Size || Mark.FourHomes.Contains(id))
                    throw new InvalidDataException("好友星球归属表不一致");
                bool known=Mark.FourOwners.TryGetValue(id,out local);
                bool personal=known && (local==me || local==seat);
                if(personal)relevant--;
                if((personal || owner==seat || owner==me) && (!known || local!=owner))limited=true;
                previous=id;
            }
            return limited || relevant!=0;
        }
        private void RetryPeerLater(int i,string reason){
            links[i].Contact=-100;confirmed[i]=false;
            var card=cards[i];card.RemoteReady=false;card.Call=Guid.Empty;
            card.Next=Time.realtimeSinceStartup+10;
            Show(Player(i)+" · "+LocaleGT.T("直连核对失败，10 秒后自动重试")+" · "+reason);
        }
        private byte[] PeerAnswer(int i,byte[] data){
            if(!peersOnly || i<=me || cards[i]==null || Time.realtimeSinceStartup<cards[i].Next)return new byte[]{0};
            if(data.Length>=4 && BitConverter.ToInt32(data,0)==HostedMagic)return new byte[]{0};
            try{ReadDirect(i,data,true);return PeerPacket(i,links[i].Sequence);}
            catch(TimeoutException){return new byte[]{0};}
            catch(Exception e){
                RetryPeerLater(i,e.GetBaseException().Message);
                Debug.LogWarning("[Galaxy Peers] "+e);
                return new byte[]{2};
            }
        }
        private ulong LastOwnerForMesh,cachedHostRoom;
        private void PeerTick(){
            float now=Time.realtimeSinceStartup;
            if(meshSteam){
                if(!SteamLobby.Instance.PeerAvailable){Later();EndFour();return;}
                if(SteamLobby.Instance.SelfId!=steamSelf)
                    throw new IOException("好友直连中断，请核对 Steam 登录状态");
                SteamLobby.Instance.ReceiveDirect();
                bool ready=!manualOffline && now>=returnAfter && SafeReturn;
                string scope=PairScope;
                if(SteamLobby.Instance.MaintainRetained(now,LastOwnerForMesh,scope,me,ready))return;
                if(ready && SteamLobby.Instance.ReturnToHost(now,LastOwnerForMesh,scope,cachedHostRoom))return;
            }else if(!manualOffline && now>=returnAfter)CheckReturn(now);
            if(!peersOnly)return;
            for(int i=1;i<Size;i++){
                var c=cards[i];if(i==me || c==null || float.IsPositiveInfinity(c.Next))continue;
                if(!Online(i))c.RemoteReady=false;
                if(i>me){
                    int seat=i;
                    if(c.Listener!=null && now>=c.Next)try{c.Listener.Tick(data=>PeerAnswer(seat,data));}
                    catch(Exception e){
                        if(!PairRoom.ViewFault(e) || SceneMutation140 && committing==lanes[i])throw;
                        RetryPeerLater(i,e.GetBaseException().Message);
                    }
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
                        if(!PairRoom.ViewFault(bad) || SceneMutation140 && committing==lanes[i])throw;
                        RetryPeerLater(i,bad.Message);continue;
                    }

                    c.Next=now+(links[i].Send==null && links[i].Receive==null?PortraitDelay(i,.32f):0);
                }
                if(now<c.Next || (Applying && !Codec.PreviewOnly121) || SceneMutation140 || (meshSteam && !SteamLobby.Instance.MeshReady(c.Steam,now)))continue;
                if(c.Call==Guid.Empty || (links[i].Sequence>0 && !Online(i))){
                    c.Call=Guid.NewGuid();NewPipe(i,c.Call);
                }
                c.Started=now;byte[] packet;
                try{packet=PeerPacket(i,checked(links[i].Sequence+1));}
                catch(Exception e){if(!PairRoom.ViewFault(e))throw;RetryPeerLater(i,e.GetBaseException().Message);continue;}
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
                try{ui.AnswerMesh(c.Steam,packet,data=>session.PeerAnswer(i,data));}
                catch(IOException ex){Debug.LogWarning("[Galaxy peer reply] "+ex.Message);}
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
    private readonly Dictionary<ulong,SteamPath> meshHealth=new Dictionary<ulong,SteamPath>();
    private readonly SteamReplies meshReplies=new SteamReplies();
    private int incomingPath;
    internal void DetachLobby(){
        waitingHost=0;
        keepNonce=null;keepNext=0;
        if(directScope==0 && HasLobby)meshRoom=lobby;
        ResetRoom("原房主离线，转入好友直连",true,true);
    }
    private void ReleaseMesh(){
        waitingHost=0;
        keepNonce=null;keepNext=0;
        watchReady=false;watchRoom=0;watchNext=watchUntil=0;
        foreach(var pipe in meshPipes.Values)pipe.Close();
        meshPipes.Clear();meshPaths.Clear();meshHealth.Clear();meshReplies.Clear();
        var old=meshRoom;meshRoom=CSteamID.Nil;
        if(old!=CSteamID.Nil && old!=lobby)SteamMatchmaking.LeaveLobby(old);
    }
    internal bool MeshReady(ulong to,float now){
        SteamPath state;RoomPipe pipe;
        return !meshHealth.TryGetValue(to,out state) || state.Active!=2 ||
            (meshPipes.TryGetValue(to,out pipe) && pipe.Ready && !pipe.Busy);
    }
    internal void RotatePeer(ulong to){
        meshHealth.Remove(to);meshPaths.Remove(to);
        RoomPipe pipe;
        if(meshPipes.TryGetValue(to,out pipe)){pipe.Close();meshPipes.Remove(to);}
    }
    private void TickMeshPath(ulong to,SteamPath state,float now){
        ProbePaths(state,now,PeerScope,(packet,k)=>MeshSend(to,packet,k));
        RoomPipe pipe;
        bool ready=meshPipes.TryGetValue(to,out pipe) && pipe.Ready && !pipe.Busy;
        if(state.Stalled(now) && pipe==null && meshRoom!=CSteamID.Nil)
            meshPipes[to]=new RoomPipe(meshRoom.m_SteamID,to,false);
        int target=state.Choose(now,ready);
        if(target==state.Active)return;
        if(state.Active==2 && pipe!=null)pipe.ConfirmByResponse();
        TraceNet("peer route "+state.Active+" -> "+target+" retry="+(state.Flight!=null));
        meshPaths[to]=target;state.Select(target,now);
        if(state.Flight!=null)MeshSend(to,state.Flight,target);
    }
    internal void AnswerMesh(ulong to,SteamPacket request,Func<byte[],byte[]> dispatch){
        var reply=meshReplies.Answer(to,request,dispatch);
        if(reply!=null)MeshSend(to,reply,incomingPath);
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
        if(path<2 && p.Kind==SteamPacketKind.Probe){
            MeshSend(from.m_SteamID,new SteamPacket(SteamPacketKind.ProbeReply,PeerScope,p.Sequence,Empty),path);return;
        }
        SteamPath state;
        if(p.Kind==SteamPacketKind.ProbeReply){
            if(meshHealth.TryGetValue(from.m_SteamID,out state))state.Echo(path,p.Sequence,Time.realtimeSinceStartup);
            return;
        }
        if(p.Kind==SteamPacketKind.Reply){
            if(!meshHealth.TryGetValue(from.m_SteamID,out state) || !state.Done(p,Time.realtimeSinceStartup))return;
            RoomPipe pipe;if(meshPipes.TryGetValue(from.m_SteamID,out pipe))pipe.ConfirmByResponse();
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
            if(n==37 && waitingHost!=0 && id==waitingHost && id==msg.m_ulSteamIDUser && kind==EChatEntryType.k_EChatEntryTypeChatMsg){
                Array.Resize(ref b,n);ReturnAck(Time.realtimeSinceStartup,id,b);return;
            }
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
        var packet=new SteamPacket(SteamPacketKind.Request,PeerScope,serial,data);
        if(!NativeMod.PeerMode){MeshSend(to,packet,0);return serial;}
        SteamPath state;float now=Time.realtimeSinceStartup;
        if(!meshHealth.TryGetValue(to,out state)){
            meshHealth[to]=state=new SteamPath(0,now);meshPaths[to]=0;
        }
        state.Begin(packet,now);
        try{MeshSend(to,packet,state.Active);}
        catch(IOException ex){state.Failed(now);TraceNet("peer send "+ex.Message);}
        return serial;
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
        foreach(var row in meshHealth)try{TickMeshPath(row.Key,row.Value,Time.realtimeSinceStartup);}
        catch(Exception ex){TraceNet("peer path "+ex.Message);}
        foreach(var pipe in meshPipes.Values)try{
            var b=pipe.Poll(Time.realtimeSinceStartup);
            if(b!=null)SteamMatchmaking.SendLobbyChatMsg(meshRoom,b,b.Length);
        }catch(Exception ex){TraceNet("peer Poll "+ex.GetType().Name);}
    }
 }
}
