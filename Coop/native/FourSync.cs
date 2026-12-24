using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static void FourError(Exception e){
            var why=e is IOException?e.Message:e.GetBaseException().Message;
            if(fourIssue!=why)Debug.LogWarning("[Galaxy Four] "+e);
            fourIssue=why;Show(why);
            if(FourActive){
                var s=SteamLobby.Instance;
                if(s!=null && s.HasLobby)s.FourFailure(why);
                else EndFour();
            }
        }

        // One scene codec per seat. Each peer has a separate transport ledger.
        private sealed partial class PairRoom
        {
            private readonly bool fourCodec;
            private string fourHead;
            internal PairRoom(SubscribedPlanet m,int peer=-1,FourSession session=null){
                fourCodec=true;replica=m;owned=ClusterManager.Instance.GetStartWorld();
                binding=new PairBinding{NativeHome=owned.id,NativePeer=m.Planet,Local=SaveLoader.Instance.GameInfo.colonyGuid,
                    Peer=Guid.Parse(m.Peer),Host=m.FourSeat==0};
                if(peer<0)LoadSubscription();else BindLane(peer,session);
            }
            internal int OldMode {get{return mode;}}
            internal int OldInterval {get{return interval;}}
            internal Task<SnapshotCodec.Frame> CaptureFour(byte[] prior,int priorVersion,ViewRequest plan){
                if(!ValidFour(replica) || StartAnchor(replica.FourHomes,replica.FourSeat)!=owned.id)
                    throw new InvalidDataException("本地星球发布权不符");
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(replica.FourHistory);
                    int prefix=(int)s.Length;
                    w.Write(0x36574556);
                    var worlds=Published(replica,replica.FourSeat).Where(id=>plan.For(id)!=0).ToArray();
                    w.Write(worlds.Length);
                    foreach(int id in worlds){
                        if(!LocalPlanet(id))throw new InvalidDataException("本地发布归属异常");
                        CapturePlanet(ClusterManager.Instance.GetWorld(id),false,plan.For(id));
                        w.Write(id);PutBytes(w,capture.ToArray());
                    }
                    PutBytes(w,CaptureFlights());PutBytes(w,four.Positions());
                    var raw=s.ToArray();return PlanetDelta.Pack(raw,raw.Length,prefix,prior,priorVersion);
                }
            }
            private readonly System.Collections.Generic.Queue<byte[]> fourQueue=new System.Collections.Generic.Queue<byte[]>();
            private int fourSource;
            internal void BeginFourScene(int seat,byte[] body,ViewRequest plan){
                if(seat==replica.FourSeat || SceneBusy || FourStaged)throw new InvalidDataException("拒绝覆盖本地或忙碌星球");
                using(var s=new MemoryStream(body,false))
                using(var r=new BinaryReader(s)){
                    string history=r.ReadString(),seen=replica.FourSeen[seat];
                    if(history.Length<32 || history.Length%32!=0 ||
                        !history.StartsWith(FourColony(Guid.Parse(replica.FourId),seat).ToString("N"),StringComparison.Ordinal) ||
                        (!string.IsNullOrEmpty(seen) && history.IndexOf(seen,StringComparison.Ordinal)%32!=0))
                        throw new InvalidDataException(Player(seat)+" 的存档已回退或分叉，请载入最新档");
                    fourHead=history.Substring(history.Length-32);fourSource=seat;
                    if(r.ReadInt32()!=0x36574556)throw new InvalidDataException("订阅格式错误");
                    int n=r.ReadInt32();
                    if(n<0 || n>255 || n!=plan.Layers.Count)throw new InvalidDataException("发布星球数量异常");
                    var ids=new System.Collections.Generic.HashSet<int>();
                    var incoming=new System.Collections.Generic.List<byte[]>();
                    for(int i=0;i<n;i++){
                        int id=r.ReadInt32();
                        var bytes=GetBytes(r,SnapshotCodec.Limit);
                        if(!ids.Add(id) || !binding.IsCrewless(id) ||
                           SeatOf(replica,id)!=seat || bytes==null || bytes.Length<17 || BitConverter.ToInt32(bytes,4)!=id || plan.For(id)==0 || bytes[16]!=plan.For(id))
                            throw new InvalidDataException(Player(seat)+" 无权覆盖 W"+id);
                        incoming.Add(bytes);
                    }
                    var cabins=GetBytes(r,SnapshotCodec.Limit/2);
                    four.Positions(seat,GetBytes(r,SnapshotCodec.Limit/2));
                    if(s.Position!=s.Length)throw new InvalidDataException("订阅数据未完整解析");
                    four.Decks(seat,cabins);
                    foreach(var bytes in incoming)fourQueue.Enqueue(bytes);
                }
                if(fourQueue.Count>0)NextWorld();
                else replica.FourSeen[seat]=fourHead;
            }
            private void NextWorld(){
                var data=fourQueue.Dequeue();int id=BitConverter.ToInt32(data,4);
                if(SeatOf(replica,id)!=fourSource || !PeerPlanet(replica,id))throw new InvalidDataException("归属已变化，停止覆盖");
                destination=ClusterManager.Instance.GetWorld(id);
                if(!destination.IsDiscovered && ChartVisible(destination))destination.SetDiscovered(true);
                stagedVersion=checked(VersionFor(replica.ReceivedByWorld,id)+1);
                stagedRoots=ApplyPlanet(destination,data,false,data[16]);
                if(staged==null)CommitScene();
            }
            internal bool FourStaged {get{return staged!=null || fourQueue.Count!=0;}}
            internal void FinishFour(){
                if(staged!=null)TickScene();else if(fourQueue.Count!=0)NextWorld();
            }
            internal void CloseFourCodec(){ClearDisplay();if(captureIndex!=null)captureIndex.Dispose();capture.Dispose();}
        }

        // The subscription request and its acknowledged baseline are private to a reader.
        private sealed partial class FourSession
        {
            private int Size {get{return Mark.FourHomes.Length;}}
            private const int Magic=0x37544746, Slice=8*1024;
            private const float Lease=30f;
            internal readonly SubscribedPlanet Mark;
            internal readonly PairRoom Codec;
            private readonly int me;
            private readonly Guid room;
            private readonly byte packs;
            private Guid instance;
            private int sequence;
            private Task<byte[]> pending,decode;
            private readonly byte[][] baseline=new byte[4][];
            private readonly int[] basisVersion=new int[4];
            internal int fullFrames,deltaFrames;
            internal long HostIn,HostOut;
            private int decodingVersion;
            private Pipe decodingPipe;
            private const int CacheLimit=16*1024*1024;
            private void Cache(int i,int version,byte[] body){
                baseline[i]=body.Length<=CacheLimit?body:null;
                basisVersion[i]=baseline[i]==null?0:version;
            }
            private static byte[] Payload(byte[] bytes){
                using(var s=new MemoryStream(bytes,false))
                using(var r=new BinaryReader(s)){
                    var h=r.ReadString();
                    if(h.Length<32 || h.Length%32!=0 || s.Length-s.Position<16)throw new IOException("订阅包头错误");
                    return r.ReadBytes((int)(s.Length-s.Position));
                }
            }
            private float next;
            private int decodingSeat=-1;
            private bool damaged;
            private sealed class Frame {
                internal int Seat,Version,Base;
                internal byte[] Body,Hash;
            }
            private sealed partial class Pipe {
                internal Guid Instance;
                internal float Contact=-100;
                internal int Sequence,Offset,Read;
                internal Frame Send,Receive;
            }
            private readonly Pipe[] links=new Pipe[4];
            private readonly Frame[] ready=new Frame[4];
            private int cursor;
            private readonly bool[] confirmed=new bool[4];
            internal bool CanRotate {
                get{
                    if(instance==Guid.Empty || Applying || ownershipPending || clashes.Count>0 || committing!=null)return false;
                    for(int i=0;i<Size;i++)if(i!=me && (!Online(i) || !confirmed[i]))return false;
                    return true;
                }
            }
            internal FourSession(SubscribedPlanet m){
                Mark=m;me=m.FourSeat;room=Guid.Parse(m.FourId);packs=MapContent.SaveMask();
                LoadNames();Codec=new PairRoom(m);Views=new ViewBook(m,Codec.OldMode,Codec.OldInterval);
                PrepareCommunity();ReadGuard();BindTrade();
                Disconnect();
            }
            internal bool Applying {get{return damaged || Codec.FourStaged;}}
            internal void Dispose(){ClearPortraits();Codec.CloseFleet();Codec.CloseParked();Codec.ClearMapRockets();Codec.CloseFourCodec();}
            internal static bool Matches(byte[] bytes){return bytes.Length>=4 && BitConverter.ToInt32(bytes,0)==Magic;}
            internal void Connect(){
                if(restoring)throw new IOException("恢复分支保存失败，请重新读取共同档");
                if(damaged)throw new IOException("订阅更新被中断，请重新读档");
                Disconnect();pendingCleanup=true;linkSaved=false;retryAt=0;instance=Guid.NewGuid();if(blocked){Match();return;}OpenTrade();
            }
            internal void Disconnect(){
                ClearPortraits();digs.Clear();
                ClosePeers();
                if(change!=null){
                    foreach(var lane in lanes)if(lane!=null)lane.CloseAssignment(false);
                    if(change.World!=-2 && change.Local>0 && !change.Finished)Block("改派未确认");
                    change=null;
                }
                ClearMatch();instance=Guid.Empty;sequence=0;pending=null;next=0;decode=null;decodingPipe=null;decodingSeat=-1;
                for(int i=0;i<Size;i++){baseline[i]=null;basisVersion[i]=0;links[i]=new Pipe();ready[i]=null;}
                CloseCommunity();CloseTrade();Array.Clear(confirmed,0,4);
            }
            internal bool Online(int i){
                return i>=0 && i<Size && (i==me || (instance!=Guid.Empty && Time.realtimeSinceStartup-links[i].Contact<Lease));
            }
            internal void Refresh(){QueueViews(-1);}
            private void WriteFrame(BinaryWriter w,Pipe p){
                var f=p.Send;
                if(f==null){w.Write((byte)0);return;}
                int n=Math.Min(Slice,f.Body.Length-p.Offset);
                w.Write((byte)(f.Seat+1));w.Write(f.Version);w.Write(f.Base);w.Write(f.Body.Length);w.Write(p.Offset);w.Write(f.Hash);
                w.Write(f.Body,p.Offset,n);ViewTx+=n;
                p.Offset+=n;
                if(p.Offset==f.Body.Length){p.Offset=0;p.Send=null;}
            }
            private void ReadFrame(BinaryReader r,Pipe p,int from){
                int seat=r.ReadByte()-1;
                var stream=r.BaseStream;
                if(seat==-1 && stream.Position==stream.Length && p.Receive==null)return;
                if(seat<0 || seat>=Size || seat==me || seat!=from)
                    throw new InvalidDataException("无权发布该星球");
                int version=r.ReadInt32(),prior=r.ReadInt32(),size=r.ReadInt32(),offset=r.ReadInt32();
                var hash=r.ReadBytes(32);
                if(version<=0 || p.Awaiting==null || version!=p.Ask || prior<0 || prior>=version || size<5 || size>SnapshotCodec.Limit+4 || offset!=p.Read || offset>=size ||
                    hash.Length!=32 || stream.Length-stream.Position!=Math.Min(Slice,size-offset))
                    throw new InvalidDataException("星球分片异常");
                if(offset==0)p.Receive=new Frame{Seat=seat,Version=version,Base=prior,Hash=hash,Body=new byte[size]};
                var f=p.Receive;
                if(f.Seat!=seat || f.Version!=version || f.Base!=prior || f.Body.Length!=size || !f.Hash.SequenceEqual(hash))
                    throw new InvalidDataException("星球分片已变化");
                int chunk=r.Read(f.Body,offset,Math.Min(Slice,size-offset));p.Read+=chunk;ViewRx+=chunk;
                if(p.Read==size){
                    p.Read=0;p.Receive=null;
                    if(f.Base>0)deltaFrames++;else fullFrames++;
                    if(ready[seat]!=null)throw new IOException("重复的订阅响应");ready[seat]=f;
                }
            }
            private byte[] Poll(){
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(Magic);w.Write(PairProtocol.Profile);w.Write(packs);w.Write(room.ToByteArray());
                    w.Write((byte)me);w.Write(Guid.Parse(Mark.FourKeys).ToByteArray());
                    foreach(int id in Mark.FourHomes)w.Write(id);
                    w.Write(instance.ToByteArray());w.Write(++sequence);WriteNickname(w);
                    w.Write(recovering);
                    if(recovering){SendMatch(w);return s.ToArray();}
                    w.Write(Branch);w.Write(change!=null);
                    if(change!=null){WriteChange(w);return s.ToArray();}
                    w.Write(Epoch.ToByteArray());w.Write(ReadyForAssignment());
                    WritePlan(w,0);
                    WriteCommunity(w,0);SendToHost(w);WriteFrame(w,links[0]);HostOut+=s.Length;return s.ToArray();
                }
            }
            internal byte[] Answer(int channel,byte[] bytes,bool steam){
                try{
                    using(var r=new BinaryReader(new MemoryStream(bytes,false)))
                    using(var s=new MemoryStream())
                    using(var w=new BinaryWriter(s)){
                        if(me!=0 || instance==Guid.Empty || r.ReadInt32()!=Magic || r.ReadUInt64()!=PairProtocol.Profile ||
                           r.ReadByte()!=packs || new Guid(r.ReadBytes(16))!=room)throw new IOException("多人档、版本或 DLC 不一致");
                        int i=r.ReadByte();
                        if(i<1 || i>=Size || (!steam && channel+1!=i) ||
                           new Guid(r.ReadBytes(16))!=Guid.Parse(Mark.FourKeys.Substring(32*i,32)))
                            throw new IOException("席位凭证不匹配");
                        foreach(int id in Mark.FourHomes)if(r.ReadInt32()!=id)throw new IOException("星球归属不一致");
                        var nonce=new Guid(r.ReadBytes(16));int serial=r.ReadInt32();
                        var p=links[i];
                        if(nonce==Guid.Empty)throw new IOException("缺少连接编号");
                        if(p.Instance!=nonce){
                            if(Online(i))return new byte[]{0};
                            if(serial!=1)throw new IOException("房间已变化，请重新连接");
                            links[i]=p=new Pipe{Instance=nonce};
                            ResetTrade(i,nonce);
                            stagedMove[i]=finishMove[i]=null;
                            catalogs[i]=null;recoveryVotes[i]=released[i]=observed[i]=false;
                            ready[i]=null;confirmed[i]=false;baseline[i]=null;basisVersion[i]=0;
                        }else if(!Online(i))throw new IOException("席位连接已过期，请重新连接");
                        if(serial!=p.Sequence+1)throw new IOException("连接请求次序异常");
                        p.Sequence=serial;p.Contact=Time.realtimeSinceStartup;
                        NoteEndpoint(i,channel,steam);ReadNickname(r,i);
                        bool rescue=r.ReadBoolean();
                        if(!rescue)finishMove[i]=null;
                        if(recovering || waitingMatch || rescue){AnswerMatch(i,r,w,rescue);return s.ToArray();}
                        if(r.ReadString()!=Branch){
                            if(change!=null)throw new IOException("改派中发现存档分支不同");
                            Block(Player(i)+" 存档分支不同");AnswerMatch(i,r,w,false);return s.ToArray();
                        }
                        bool moving=r.ReadBoolean();
                        if(moving){
                            if(change==null)throw new IOException("改派已结束，请核对全员存档");
                            ReadVote(r,i);
                        }else if(new Guid(r.ReadBytes(16))!=(change==null?Epoch:change.Before)){
                            if(change!=null)throw new IOException("改派过程中归属不一致");
                            Block(Player(i)+" 改派版本不同");AnswerMatch(i,r,w,false);return s.ToArray();
                        }
                        if(!moving)assignReady[i]=r.ReadBoolean();
                        // The poll preceding a snapshot may already have advanced fragment offsets
                        // and used relay credit. Consume it and return normal credit before freezing.
                        bool arm=change!=null && change.World==-2 && change.Phase==1 && !moving;
                        if(change!=null && !arm && !(change.World==-2 && change.Phase==5 && change.Votes[i]==5 && !moving)){
                            w.Write((byte)3);w.Write(serial);WriteOrder(w,i);
                            return s.ToArray();
                        }
                        HostIn+=bytes.Length;ReadPlan(r,i);ReadCommunity(r,i);ReadAtHost(i,r);ReadFrame(r,p,i);
                        w.Write((byte)1);w.Write(serial);WritePlan(w,i);w.Write(Mark.StandardPrinting);
                        w.Write((byte)(arm?1:askAt>0?2:0));if(arm)w.Write(change.Id.ToByteArray());
                        for(int k=0;k<Size;k++)w.Write(Online(k));
                        WritePeers(w,i);WriteCommunity(w,i);SendToGuest(i,w);WriteFrame(w,p);HostOut+=s.Length;
                        return s.ToArray();
                    }
                }catch(Exception e){
                    Debug.LogWarning("[Galaxy Four] host request "+e);
                    using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                        w.Write((byte)2);w.Write(e.GetBaseException().Message);return s.ToArray();
                    }
                }
            }
            private void Accept(byte[] data){
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    int status=r.ReadByte();
                    if(status==0 && data.Length==1 && sequence==1){
                        // The previous lease is still live. The host rejected this
                        // poll before ReadPlan, so replay its exact pull (including
                        // any manual layers) with serial 1. Never advance a ledger.
                        var first=links[0];
                        if(first.Ask==1 && first.Awaiting!=null){
                            first.RetryFirstPlan=true;
                            Debug.Log("[Galaxy Four] lease pending, retaining initial subscription");
                        }
                        sequence=0;next=Time.realtimeSinceStartup+1;return;
                    }
                    if(status==2){
                        string error=r.ReadString();
                        if(linkSaved && (error=="房间已变化，请重新连接" || error=="席位连接已过期，请重新连接"))Later();
                        throw new IOException(error);
                    }
                    if(status==5 && r.ReadInt32()==sequence && r.BaseStream.Position==r.BaseStream.Length){
                        links[0].Contact=Time.realtimeSinceStartup;next=Time.realtimeSinceStartup+.35f;
                        if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                        Match();return;
                    }
                    if(status==6 && r.ReadInt32()==sequence){
                        string ticket=r.ReadString();
                        if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException("改派确认包异常");
                        ApplyMove(ticket);links[0].Contact=Time.realtimeSinceStartup;next=0;return;
                    }
                    if(status==4 && r.ReadInt32()==sequence){AcceptMatch(r);return;}
                    if(status==3 && r.ReadInt32()==sequence){ReadOrder(r);return;}
                    if(change!=null || status!=1 || r.ReadInt32()!=sequence)throw new IOException("房主确认与请求不匹配");
                    HostIn+=data.Length;ReadPlan(r,0);bool standardPrinting=r.ReadBoolean();
                    byte order=r.ReadByte();
                    if(order>2)throw new IOException("未知共同存档请求");
                    var snapshot=order==1?new Guid(r.ReadBytes(16)):Guid.Empty;
                    for(int i=0;i<Size;i++){
                        bool online=r.ReadBoolean();links[i].Contact=online?Time.realtimeSinceStartup:-100;
                        if(!online)confirmed[i]=false;
                    }
                    ReadPeers(r);ReadCommunity(r,0);ReadAtGuest(r);ReadFrame(r,links[0],0);
                    ApplyPrintRule(Mark,standardPrinting);
                    if(order==2){
                        if(askAt==0)NotifySave("房主发起共同存档，请暂停游戏。全员就绪后自动保存。",60);
                        askAt=Time.realtimeSinceStartup;
                    }else if(askAt>0){
                        askAt=0;if(order==0)NotifySave("本轮共同存档已取消",4);
                    }
                    if(snapshot!=Guid.Empty)StartAssignment(new Assignment{World=-2,From=0,To=1,Before=Epoch,Id=snapshot,Phase=1});
                    next=Time.realtimeSinceStartup+(links[0].Receive==null && links[0].Send==null?PortraitDelay(0,.32f):0);
                }
            }
            internal void Tick(){
                SaveLink();RememberFriends(false);WarpTick();ServiceStorage();
                DrawPortraits();
                if(damaged)return;
                if(recovering || blocked && !waitingMatch){
                    if(instance!=Guid.Empty && me!=0){
                        if(pending!=null && pending.IsCompleted){var response=pending;pending=null;Accept(Response(response));}
                        if(pending==null && Time.realtimeSinceStartup>=next)pending=fourExchange(Poll());
                    }
                    return;
                }
                NextSave(Game.Instance);
                if(Codec.FourStaged){
                    try{
                        Codec.FinishFour();
                        if(!Codec.FourStaged && decode==null)FinishView();
                    }catch{damaged=true;throw;}
                }
                if(committing!=null){
                    try{committing.CommitTick();}catch{damaged=true;throw;}
                }
                if(waitingMatch){Match();return;}
                if(change==null && committing==null && !Applying && activeSave==null && Game.Instance.CanSave())CommunityTick();
                if(instance==Guid.Empty)return;
                CheckGroupSave();
                if(change==null)ViewTick();
                if(switching){if(SafeSwitch)BeginPeers();return;}
                if(peersOnly){PeerTick();if(!peersOnly)return;}
                else if(me!=0){
                    if(pending!=null && pending.IsCompleted){
                        var done=pending;pending=null;
                        if(TryContinue(done))return;
                        Accept(Response(done));
                    }
                    if(change!=null){TickChange();if(instance==Guid.Empty)return;}
                    if(pending==null && Time.realtimeSinceStartup>=next){pollTime=Time.realtimeSinceStartup;pending=fourExchange(Poll());}
                }
                if(recovering || waitingMatch)return;
                if(change!=null){if(me==0)TickChange();return;}
                if(me!=0 && !peersOnly)HostedTick();
                DigTick();CompleteViews();
                if(clashes.Count>0 || Codec.FourStaged || !Game.Instance.CanSave() || activeSave!=null)return;
                try{if(TradeTick())return;}catch{if(committing!=null)damaged=true;throw;}
                CaptureView();
                if(decode!=null){
                    if(!decode.IsCompleted)return;
                    var bytes=decode.GetAwaiter().GetResult();decode=null;
                    try{
                        if(decodingPipe!=links[decodingSeat])return;
                        Codec.BeginFourScene(decodingSeat,bytes,decodingPipe.Awaiting);
                        Cache(decodingSeat,decodingVersion,Payload(bytes));
                        if(!Codec.FourStaged)FinishView();
                    }
                    catch(InvalidDataException e){
                        if(Codec.FourStaged){damaged=true;throw;}
                        if(!e.Message.Contains("存档已回退或分叉"))throw;
                        Block(e.Message);Match();
                    }
                    catch{if(Codec.FourStaged)damaged=true;throw;}
                    return;
                }
                if(ApplyChanges())return;
                for(int n=0;n<Size;n++){
                    int i=cursor++%Size;
                    if(ready[i]==null)continue;
                    var f=ready[i];ready[i]=null;decodingSeat=i;
                    decodingVersion=f.Version;decodingPipe=links[i];
                    if(f.Base!=0 && f.Base!=basisVersion[i])throw new IOException("订阅差量缺少基准，请重新连接");
                    var prior=baseline[i];
                    decode=Task.Run(()=>SnapshotCodec.Decode(f.Body,f.Hash,prior,f.Base));break;
                }
            }
        }
    }
}
