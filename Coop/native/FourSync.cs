using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static long LinkIn {get{return four==null?0:PeerMode?four.PeerIn:four.HostIn;}}
        internal static long LinkOut {get{return four==null?0:PeerMode?four.PeerOut:four.HostOut;}}
        internal static string PrimaryHealth {get{return four.Health();}}
        internal static bool RetryPreparation(string reason){return four!=null && four.RetryAssignment(reason);}
        private static readonly Dictionary<string,float> warnings121=new Dictionary<string,float>();
        private static void RetryNotice121(string scope,Exception e){
            if(!PairRoom.ViewFault(e) && !(e is OperationCanceledException))throw e;
            float t=Time.realtimeSinceStartup,until;
            if(warnings121.TryGetValue(scope,out until) && t<until)return;
            warnings121[scope]=t+30;
            Debug.LogWarning("[Galaxy retry] "+scope+" "+e);
            Show(LocaleGT.T("联机任务暂时异常，正在重试")+" · "+scope);
        }
        private static void FourError(Exception e){
            var why=e is IOException?e.Message:e.GetBaseException().Message;
            if(fourIssue!=why)Debug.LogWarning("[Galaxy Four] "+e);
            fourIssue=why;Show(why);
            if(e is InvalidDataException || e is IOException || e is FormatException || (four!=null && four.SafetyStop!=null))SafetyAlert(why);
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
            // A saved manifest is validated inside the FourSession constructor,
            // before NativeMod.four can point to the new scene.
            private readonly FourSession laneSession;
            private string fourHead;
            private string fourHistory115;
            internal float fourTime115;
            internal PairRoom(SubscribedPlanet m,int peer=-1,FourSession session=null){
                fourCodec=true;laneSession=session;replica=m;owned=ClusterManager.Instance.GetStartWorld();
                binding=new PairBinding{NativeHome=owned.id,NativePeer=m.Planet,Local=SaveLoader.Instance.GameInfo.colonyGuid,
                    Peer=Guid.Parse(m.Peer),Host=m.FourSeat==0};
                if(peer<0)LoadSubscription();else BindLane(peer,session);
            }
            internal int OldMode {get{return mode;}}
            internal int OldInterval {get{return interval;}}
            private bool auditPublication;
            internal ArraySegment<byte> CaptureFour(ViewRequest plan,out int prefix){
                if(!ValidFour(replica) || StartAnchor(replica.FourHomes,replica.FourSeat)!=owned.id)
                    throw new InvalidDataException("本地星球发布权不符");
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    auditPublication=plan.AuditObjects;
                    w.Write(plan.Header120??replica.FourHistory);
                    prefix=(int)s.Length;
                    w.Write(0x36574556);
                    var worlds=Published(replica,replica.FourSeat).Where(id=>plan.For(id)!=0 && !four.Disputed(id)).ToArray();
                    long countAt=s.Position;
                    int captured=0;w.Write(captured);
                    foreach(int id in worlds){
                        try{if(!LocalPlanet(id))throw new InvalidDataException("本地发布归属异常");
                            CapturePlanet(ClusterManager.Instance.GetWorld(id),false,plan.For(id));}
                        catch(Exception ex){ViewWarning("publish W"+id,ex);continue;}
                        if(s.Length+capture.Length+16>SnapshotCodec.Limit){
                            ViewWarning("budget W"+id,new InvalidDataException("星球快照大小异常"));continue;
                        }
                        w.Write(id);w.Write(checked((int)capture.Length));w.Write(capture.GetBuffer(),0,(int)capture.Length);captured++;
                    }
                    // Missing worlds are retried, never interpreted as an empty colony.
                    s.Position=countAt;w.Write(captured);s.Position=s.Length;
                    byte[] cabins=null,positions=null;
                    try{cabins=CaptureFlights();}catch(Exception ex){ViewWarning("cabins",ex);}
                    try{positions=four.Positions();}catch(Exception ex){ViewWarning("fleet",ex);}
                    if(positions!=null && (positions.Length>SnapshotCodec.Limit/2 || s.Length+8+positions.Length>SnapshotCodec.Limit)){
                        ViewWarning("fleet budget",new InvalidDataException("星球快照大小异常"));positions=null;
                    }
                    if(cabins!=null && s.Length+8+cabins.Length+(positions==null?0:positions.Length)>SnapshotCodec.Limit){
                        ViewWarning("cabin budget",new InvalidDataException("星球快照大小异常"));cabins=null;
                    }
                    PutBytes(w,cabins);PutBytes(w,positions);
                    return new ArraySegment<byte>(s.GetBuffer(),0,(int)s.Length);
                }
            }
            private readonly System.Collections.Generic.Queue<ArraySegment<byte>> fourQueue=new System.Collections.Generic.Queue<ArraySegment<byte>>();
            private int fourSource;
            private readonly System.Collections.Generic.Dictionary<int,string> tails120=new System.Collections.Generic.Dictionary<int,string>();
            internal bool RefreshedHistory;
            internal void BeginFourScene(int seat,byte[] body,ViewRequest plan,bool fresh){
                if(seat==replica.FourSeat || SceneBusy || FourStaged)throw new InvalidDataException("拒绝覆盖本地或忙碌星球");
                using(var s=new MemoryStream(body,false))
                using(var r=new BinaryReader(s)){
                    string history=r.ReadString(),seen=replica.FourSeen[seat];
                    RefreshedHistory=RefreshCursor117(history,seen,FourColony(Guid.Parse(replica.FourId),seat),fresh);
                    if(RefreshedHistory)
                        Debug.Log("[Galaxy rollback] refreshing read-only baseline seat="+seat);
                    fourHead=history.Substring(history.Length-32);fourSource=seat;
                    string tail;
                    if(history.Length>=64 && history.Length<2048 && tails120.TryGetValue(seat,out tail) &&
                       string.CompareOrdinal(tail,tail.Length-32,history,32,32)==0)
                        history=tail+history.Substring(64);
                    fourHistory115=history;
                    tails120[seat]=history.Substring(Math.Max(0,history.Length-2048));
                    if(r.ReadInt32()!=0x36574556)throw new InvalidDataException("订阅格式错误");
                    int n=r.ReadInt32();
                    if(n<0 || n>255 || n>plan.Layers.Count)throw new InvalidDataException("发布星球数量异常");
                    var ids=new System.Collections.Generic.HashSet<int>();
                    var incoming=new System.Collections.Generic.List<ArraySegment<byte>>(n);
                    for(int i=0;i<n;i++){
                        int id=r.ReadInt32();
                        // Immutable window over the decoded envelope, never a second planet-sized copy.
                        int length=r.ReadInt32(),offset=checked((int)s.Position);
                        if(length<0 || length>SnapshotCodec.Limit || length>s.Length-s.Position)
                            throw new InvalidDataException("Invalid planet preview length");
                        s.Position+=length;
                        if(four.Disputed(id)){four.rejectedViews.Add(id);continue;}
                        if(!ids.Add(id) || !binding.IsCrewless(id) ||
                           SeatOf(replica,id)!=seat || plan.For(id)==0)
                            {
                                if(plan.For(id)!=0)four.RetryWorld(id,seat,new InvalidDataException("订阅场景归属改变"));
                                else ViewWarning("W"+id,new InvalidDataException(Player(seat)+" 无权覆盖 W"+id));
                                continue;
                            }
                        if(length<17){
                            four.RetryWorld(id,seat,new EndOfStreamException("Short world preview"));continue;
                        }
                        if(BitConverter.ToInt32(body,offset+4)!=id || body[offset+16]!=plan.For(id))
                            {
                                four.RetryWorld(id,seat,new InvalidDataException("订阅图层与星球场景不符"));
                                continue;
                            }
                        incoming.Add(new ArraySegment<byte>(body,offset,length));
                    }
                    var cabins=GetBytes(r,SnapshotCodec.Limit/2);
                    var positions=GetBytes(r,SnapshotCodec.Limit/2);
                    if(s.Position!=s.Length)throw new InvalidDataException("订阅数据未完整解析");
                    foreach(int id in plan.Layers.Keys)if(!ids.Contains(id) && !four.Disputed(id))
                        four.RetryWorld(id,seat,new InvalidDataException("W"+id+" preview unavailable"));
                    if(positions!=null)try{four.Positions(seat,positions);}
                    catch(Exception ex){ViewWarning("fleet P"+(seat+1),ex);}
                    try{four.Decks(seat,cabins);}
                    catch(Exception ex){ViewWarning("decks P"+(seat+1),ex);}
                    foreach(var bytes in incoming)fourQueue.Enqueue(bytes);
                }
                if(fourQueue.Count>0)NextWorld();
                else if(four.rejectedViews.Count==0)replica.FourSeen[seat]=fourHead;
            }
            // FourSeen is a rendering cursor. An authenticated full view can
            // replace it even if the first request timed out or was rejected.
            internal static bool RefreshCursor117(string history,string seen,Guid colony,bool full){
                if(history.Length<32 || history.Length%32!=0 ||
                   !history.StartsWith(colony.ToString("N"),StringComparison.Ordinal) ||
                   history.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("订阅包头错误");
                if(string.IsNullOrEmpty(seen) || seen.Length==32 && history.IndexOf(seen,StringComparison.Ordinal)%32==0)return false;
                if(!full)throw new InvalidDataException("Missing view baseline");
                return true;
            }
            private void NextWorld(){
                var data=fourQueue.Dequeue();int id=BitConverter.ToInt32(data.Array,data.Offset+4);
                try{
                if(four.Disputed(id) || SeatOf(replica,id)!=fourSource || !PeerPlanet(replica,id)){
                    four.rejectedViews.Add(id);return;
                }
                    destination=ClusterManager.Instance.GetWorld(id);
                    if(destination==null || !PreviewOwned(id))throw new InvalidDataException("订阅场景归属改变");
                    if(!destination.IsDiscovered && ChartVisible(destination))destination.SetDiscovered(true);
                    stagedVersion=checked(VersionFor(replica.ReceivedByWorld,id)+1);
                    var work=new PreviewWork(id);
                    work.Steps=PlanetSteps(destination,data.Array,false,data.Array[data.Offset+16],four.RegionFor(id),work,data.Offset,data.Count).GetEnumerator();
                    previewWorld=id;previewWork=work;
                }catch(Exception ex){RejectPreview(id,ex);return;}
                AdvancePreview();
            }
            internal bool PreviewOnly121 {get{return !ReplicaActive115 && move==null && (staged==null || slicedPreview);}}
            internal bool DropReadOnly124(Exception error){
                if(!PreviewOnly121 || !ViewFault(error))return false;
                int id=previewWork!=null?previewWork.World:previewWorld;
                try{DiscardPreview();}catch(Exception cleanup){ViewWarning("dispose W"+id,cleanup);}
                staged=null;slicedPreview=createdPreview=false;stageCursor=0;
                fourQueue.Clear();
                ViewWarning("preview W"+id,error);
                return true;
            }
            internal bool FourStaged {get{return previewWork!=null || staged!=null || fourQueue.Count!=0;}}
            internal void FinishFour(){
                if(previewWork!=null)AdvancePreview();
                else if(staged!=null && slicedPreview){
                    try{
                        if(!PreviewOwned(previewWorld))throw new InvalidDataException("订阅场景归属改变");
                        TickScene();
                    }catch(Exception ex){RejectPreview(previewWorld,ex);}
                }else if(staged!=null){
                    try{TickLiveChange();}
                    catch(Exception ex){if(!TryRecoverLiveChange(ex))throw;}
                }
                else if(fourQueue.Count!=0)NextWorld();
            }
            internal void CloseFourCodec(){ClearObjects136();objects136.Clear();DisposeLines135();DiscardPreview();ClearDisplay();if(captureIndex!=null)captureIndex.Dispose();capture.Dispose();}
        }

        // The subscription request and its acknowledged baseline are private to a reader.
        private sealed partial class FourSession
        {
            internal readonly HashSet<int> rejectedViews=new HashSet<int>();
            private readonly Dictionary<int,float> retryWorldAt=new Dictionary<int,float>();
            private readonly Dictionary<int,int> delayedViews=new Dictionary<int,int>();
            internal void RetryWorld(int world,int owner,Exception failure){
                rejectedViews.Add(world);
                RetryViewWorld(owner,world,failure);
            }
            internal void RetryViewWorld(int owner,int world,Exception failure=null){
                if(world<0 || world>=255 || owner<0 || owner>=Size || owner==me || Disputed(world) || SeatOf(Mark,world)!=owner)return;
                var pipe=links[owner];
                bool first=pipe.MissingBaseline.Add(world);
                float when;
                if(!first && retryWorldAt.TryGetValue(world,out when) && Time.realtimeSinceStartup<when){
                    delayedViews[world]=owner;return;
                }
                delayedViews.Remove(world);
                retryWorldAt[world]=Time.realtimeSinceStartup+30;
                if(failure!=null)PairRoom.ViewWarning("retry W"+world,failure);
                QueueViews(world,true);
            }
            private int Size {get{return Mark.FourHomes.Length;}}
            private const int Magic=0x37544746, Slice=8*1024;
            internal string Health(){
                if(retryPrimaryAt>0)return "正在恢复房主连接 · "+Math.Max(0,(int)Math.Ceiling(retryPrimaryAt-Time.realtimeSinceStartup))+" 秒后重试，离房前持续恢复";
                float age=Time.realtimeSinceStartup-links[0].Contact;
                return links[0].Contact<0?"正在核对原房间和存档":age>6?"等待房主响应 · 已等 "+(int)age+" 秒。网络恢复后自动继续，本地游戏不受影响。":"好友间优先直连，连接失败时自动由房主转发。";
            }
            private const float Lease=45f;
            internal readonly SubscribedPlanet Mark;
            internal readonly PairRoom Codec;
            internal readonly int me;
            private readonly Guid room;
            private readonly byte packs;
            private Guid instance;
            private int sequence;
            private Task<byte[]> pending,decode;
            private readonly byte[][] baseline=new byte[OpeningProtocol.SeatCapacity][];
            private readonly int[] basisVersion=new int[OpeningProtocol.SeatCapacity];
            internal int fullFrames,deltaFrames;
            internal long regionTotal,regionSkipped;
            internal RegionView RegionFor(int id){
                RegionView map;
                var p=decodingPipe;
                if(p==null || p.Regions==null || p.ChangedSince.Contains(id) || p.MissingBaseline.Contains(id) || !p.Regions.TryGetValue(id,out map))return null;
                regionTotal+=map.Total;regionSkipped+=map.Skipped;return map;
            }
            internal long HostIn,HostOut;
            private int decodingVersion;
            private bool decodingFull117;
            private Pipe decodingPipe;
            private const int CacheLimit=16*1024*1024;
            private void Cache(int i,int version,byte[] body){
                baseline[i]=body!=null && body.Length<=CacheLimit?body:null;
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
            private Guid priorPrimary;
            private int decodingSeat=-1;
            private bool damaged;
            private sealed class Frame {
                internal float Source115=-1;
                internal int Seat,Version,Base;
                internal byte[] Body,Hash;
            }
            private sealed partial class Pipe {
                internal bool Priority;
                internal int Deferred;
                internal Guid Instance;
                internal float Contact=-100,play128=-100;
                internal int Sequence,Offset,Read;
                internal Frame Send,Receive;
            }
            private readonly Pipe[] links=new Pipe[OpeningProtocol.SeatCapacity];
            private readonly Frame[] ready=new Frame[OpeningProtocol.SeatCapacity];
            private int cursor;
            private readonly bool[] confirmed=new bool[OpeningProtocol.SeatCapacity];
            internal bool CanRotate {
                get{
                    if(instance==Guid.Empty || Applying || ownershipPending || clashes.Count>0 || committing!=null)return false;
                    for(int i=0;i<Size;i++)if(i!=me && (!Online(i) || !confirmed[i]))return false;
                    return true;
                }
            }
            internal FourSession(SubscribedPlanet m){
                Mark=m;
                // Preserve legacy seal width but allocate peer matrices only for this roster.
                lanes=new PairRoom[Math.Max(4,Size)];
                team=Enumerable.Range(0,Size).Select(i=>new TeamChannel()).ToArray();
                mail=new byte[Size,Size][];
                secrets=new byte[Size,Size][];
                me=m.FourSeat;room=Guid.Parse(m.FourId);packs=MapContent.SaveMask();
                LogBook=new TransferLog(room,me);LoadNames();Codec=new PairRoom(m);Views=new ViewBook(m,Codec.OldMode,Codec.OldInterval);
                PrepareCommunity();ReadGuard();BindTrade();
                Disconnect();
            }
            internal bool Applying {get{return damaged || Codec.FourStaged;}}
            internal void Dispose(){DreamTick109(true);ClearPortraits();Codec.CloseFleet();Codec.CloseParked();Codec.ClearMapRockets();Codec.CloseFourCodec();}
            internal static bool Matches(byte[] bytes){return bytes.Length>=4 && BitConverter.ToInt32(bytes,0)==Magic;}
            internal void Connect(){
                if(restoring)throw new IOException("恢复分支保存失败，请重新读取共同档");
                if(damaged)throw new IOException("订阅更新被中断，请重新读档");
                safetyIssue=null;Disconnect();pendingCleanup=true;linkSaved=false;retryAt=0;instance=Guid.NewGuid();if(blocked){Match();return;}
                checkNote="正在核对席位、星球归属、交割及公共结算。好友离线不影响本地经营。";
                Show(checkNote);ResetWarnings();OpenTrade();ResumeAssignment(null);
            }
            internal void Disconnect(){
                ResetDecision114();
                pending389=null;pendingVisitor389=null;invited388=null;
                if(me!=0 && instance!=Guid.Empty && !peersOnly && sequence>0 && Online(0))priorPrimary=instance;
                ClearPortraits();digs.Clear();
                ClosePeers();
                if(change!=null){
                    foreach(var lane in lanes)if(lane!=null)lane.CloseAssignment(false);
                    if(change.World!=-2 && change.Local>0 && !change.Finished && !SuspendAssignment(change))Block("改派未确认");
                    change=null;
                }
                Clear126();retryPrimaryAt=0;ClearMatch();instance=Guid.Empty;sequence=0;pending=null;next=0;decode=null;decodingPipe=null;decodingSeat=-1;
                for(int i=0;i<Size;i++){baseline[i]=null;basisVersion[i]=0;links[i]=new Pipe();ready[i]=null;}
                DreamTick109(true);CloseCommunity();CloseTrade();Array.Clear(confirmed,0,OpeningProtocol.SeatCapacity);
            }
            internal bool Online(int i){
                return i>=0 && i<Size && (i==me || (instance!=Guid.Empty && Time.realtimeSinceStartup-links[i].Contact<Lease));
            }
            internal void Refresh(){QueueViews(-1);}
            private bool LobbyRoute(int seat){
                var ui=SteamLobby.Instance;return ui!=null && ui.ViaLobby(seat);
            }
            private void WriteFrame(BinaryWriter w,Pipe p){
                int to=Array.IndexOf(links,p);
                if(WriteSurvey115(w,to))return;
                bool slow=to>=0 && LobbyRoute(to);
                bool priority=p.Priority || (to>=0 && lanes[to]!=null && lanes[to].FreightPriority) || committing!=null || change!=null || w.BaseStream.Position>4096;
                p.Priority=false;
                var f=p.Send;
                if(f==null){w.Write((byte)0);return;}
                int pressure=Pressure(to);
                // Leave the next two exchanges to control data. Bound deferral under sustained traffic.
                if((slow || pressure>0) && priority && p.Deferred<2){p.Deferred++;w.Write((byte)0);return;}
                p.Deferred=0;
                int budget=slow?(priority?2048:6144):Slice;
                if(pressure>0)budget=Math.Min(budget,priority || pressure==2?2048:6144);
                int n=Math.Min(budget,f.Body.Length-p.Offset);
                bool dated=p.Offset==0 && to>=0 && lanes[to]!=null && lanes[to].replicaPeer115;
                w.Write((byte)(f.Seat+1));w.Write(f.Version);w.Write(dated?~f.Base:f.Base);w.Write(f.Body.Length);w.Write(p.Offset);w.Write(f.Hash);
                if(dated)w.Write(f.Source115);
                w.Write(f.Body,p.Offset,n);ViewTx+=n;
                p.Offset+=n;
                if(p.Offset==f.Body.Length){p.Offset=0;p.Send=null;}
            }
            private static bool ValidChunk(long length,int remaining){
                return length==Math.Min(Slice,remaining) || length==Math.Min(6144,remaining) || length==Math.Min(2048,remaining);
            }
            // The view is always last in a verified outer message. Its failure cannot invalidate a receipt.
            private void ReadFrame(BinaryReader r,Pipe p,int from){
                try{ReadViewTail(r,p,from);}
                catch(Exception ex){
                    PairRoom.ViewWarning("slice P"+(from+1),ex);
                    r.BaseStream.Position=r.BaseStream.Length;
                    if(p.Awaiting==null || ready[from]!=null || decodingPipe==p && (decode!=null || Codec.FourStaged))return;
                    p.Read=0;p.Receive=null;
                    ResetViewRequest(p,from,ex);
                }
            }
            private void ReadViewTail(BinaryReader r,Pipe p,int from){
                int seat=r.ReadByte()-1;
                var stream=r.BaseStream;
                if(seat==-1 && stream.Position==stream.Length)return;
                if(seat==-1){ReadSurvey115(r,from);return;}
                if(seat<0 || seat>=Size || seat==me || seat!=from)
                    throw new InvalidDataException("无权发布该星球");
                int version=r.ReadInt32(),prior=r.ReadInt32(),size=r.ReadInt32(),offset=r.ReadInt32();
                var hash=r.ReadBytes(32);
                float sourceTime=-1;
                if(prior<0 && offset==0){
                    prior=~prior;sourceTime=r.ReadSingle();
                    if(!(sourceTime>=0 && sourceTime<1e8f))throw new InvalidDataException("订阅数据未完整解析");
                }
                if(version>0 && version<p.Ask){stream.Position=stream.Length;return;}
                if(version<=0 || p.Awaiting==null || version!=p.Ask || prior<0 || prior>=version || size<5 || size>SnapshotCodec.Limit+4 || offset!=p.Read || offset>=size ||
                    hash.Length!=32 || !ValidChunk(stream.Length-stream.Position,size-offset))
                    throw new InvalidDataException("星球分片异常");
                if(offset==0)p.Receive=new Frame{Seat=seat,Version=version,Base=prior,Hash=hash,Body=new byte[size],Source115=sourceTime};
                var f=p.Receive;
                if(f.Seat!=seat || f.Version!=version || f.Base!=prior || f.Body.Length!=size || !f.Hash.SequenceEqual(hash))
                    throw new InvalidDataException("星球分片已变化");
                int chunk=r.Read(f.Body,offset,(int)(stream.Length-stream.Position));p.Read+=chunk;ViewRx+=chunk;p.ViewProgress104=Time.realtimeSinceStartup;
                if(p.Read==size){
                    p.Read=0;p.Receive=null;
                    if(f.Base>0)deltaFrames++;else fullFrames++;
                    if(ready[seat]!=null)throw new IOException("重复的订阅响应");ready[seat]=f;
                }
            }

            // A lost acknowledgement must not advance a second chunk, save or vote.
            // Keep one authenticated request/reply per seat, never ordinary view frames.
            private sealed partial class Pipe {
                internal byte[] query126,answer126;
                internal byte[] Remember126(byte[] query,byte[] answer){
                    query126=(byte[])query.Clone();answer126=(byte[])answer.Clone();return answer;
                }
                internal byte[] Repeat126(byte[] query){
                    return query126!=null && query.SequenceEqual(query126)?(byte[])answer126.Clone():null;
                }
            }
            private byte[] control126;
            private int losses126;
            private float retry126;
            private bool Control126 {get{return change!=null || recovering || waitingMatch;}}
            private void Clear126(){control126=null;losses126=0;retry126=0;}
            private bool Delay126(Exception error){
                if(me==0 || ClosingRoom || manualOffline || damaged || !Control126 || control126==null ||
                   error is InvalidDataException || !(error is IOException || error is System.Net.Sockets.SocketException ||
                   error is TimeoutException || error is OperationCanceledException))return false;
                losses126=Math.Min(8,losses126+1);
                retry126=Time.realtimeSinceStartup+losses126;
                if(losses126==1)Show(LocaleGT.T("等待房主回复，已保留当前进度，将自动重试。请勿重复操作。"));
                return true;
            }
            private bool Receive126(){
                // Group saves only create immutable checkpoints. Never release ownership,
                // enrollment or freight this way, even if their peers are gone.
                if(me!=0 && change!=null && change.World==-2 && change.Phase==1 &&
                    Time.realtimeSinceStartup-change.Last>100f && (pending==null || !pending.IsCompleted)){
                    if(pending!=null)pending.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                    pending=null;change=null;Clear126();
                    NotifySave(LocaleGT.T("共同存档确认超时，已有本地存档保留，正在重连。"),8);
                    SoftLoss(new TimeoutException());return false;
                }
                if(pending==null)return true;
                if(!pending.IsCompleted){
                    if(Time.realtimeSinceStartup-pollTime<135f)return true;
                    var stale=pending;pending=null;
                    stale.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                    var timeout=new TimeoutException();
                    if(Delay126(timeout) || SoftLoss(timeout))return false;
                    throw timeout;
                }
                var done=pending;pending=null;
                if(done.Status!=TaskStatus.RanToCompletion){
                    var why=done.Exception==null?(Exception)new OperationCanceledException():done.Exception.GetBaseException();
                    if(Delay126(why))return false;
                    if(joiningCode!=null && TryContinue(done))return false;
                    if(SoftLoss(why))return false;
                }
                byte[] response=Response(done);
                Clear126();
                Accept(response);
                if(instance==Guid.Empty)return false;
                primaryFailures=0;return true;
            }
            private void Send126(){
                if(instance==Guid.Empty || pending!=null || Time.realtimeSinceStartup<next || Time.realtimeSinceStartup<retry126)return;
                pollTime=Time.realtimeSinceStartup;
                var request=control126??Poll();
                if(Control126)control126=request;
                try{pending=fourExchange(request);}
                catch(Exception ex){if(!Delay126(ex) && !SoftLoss(ex))throw;}
            }
            private void Rejoin126(){
                // The host restarted or the lease expired. Preserve the local prepare/commit
                // record, and ask for the current order before sending any more fragments.
                priorPrimary=instance;instance=Guid.NewGuid();sequence=0;
                links[0].Contact=-100;confirmed[0]=false;
                if(change!=null){
                    if(change.Phase>=2)change.AwaitOrder=true;
                    if(change.From==me)change.Sent=0;
                }
                Clear126();next=Time.realtimeSinceStartup+2;
                Show(LocaleGT.T("房间连接已变化，正在按原编号核对进度。"));
            }
            private byte[] Poll(){
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(Magic);w.Write(PairProtocol.TransportProfile);w.Write(packs);w.Write(room.ToByteArray());
                    w.Write((byte)me);w.Write(Guid.Parse(Mark.FourKeys).ToByteArray());
                    // A claim may consume the last reserve while another seat is offline.
                    // Never let the host interpret bytes from the connection nonce as home IDs.
                    w.Write(-389);w.Write((byte)Size);
                    foreach(int id in Mark.FourHomes)w.Write(id);
                    w.Write(instance.ToByteArray());w.Write(++sequence);
                    if(sequence==1)w.Write(priorPrimary.ToByteArray());
                    WriteNickname(w);
                    w.Write(recovering);
                    if(recovering){SendMatch(w);return s.ToArray();}
                    if(WriteDecisionReply114(w))return s.ToArray();
                    w.Write(Branch);foreach(int ruler in Mark.FourRulers)w.Write(ruler);w.Write(change!=null);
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
                        if(me!=0 || instance==Guid.Empty || r.ReadInt32()!=Magic)throw new IOException("多人档、版本或 DLC 不一致");
                        var profile132=r.ReadUInt64();
                        if(!PairProtocol.CompatibleProfile(profile132))throw new IOException("多人档、版本或 DLC 不一致");
                        byte save132=r.ReadByte();
                        if(new Guid(r.ReadBytes(16))!=room)throw new IOException("多人档、版本或 DLC 不一致");
                        int i=r.ReadByte();
                        if(i<1 || i>=Size || (!steam && channel+1!=i) ||
                           new Guid(r.ReadBytes(16))!=Guid.Parse(Mark.FourKeys.Substring(32*i,32)))
                            return new byte[]{7}; // visitor only, never parse a plan from an unauthenticated seat
                        int senderSize=Size;
                        if(BitConverter.ToInt32(bytes,(int)r.BaseStream.Position)==-389){r.ReadInt32();senderSize=r.ReadByte();}
                        if(senderSize<=i || senderSize>Size || (senderSize<Size && (Mark.RosterBase389<2 || senderSize<Mark.RosterBase389)))return new byte[]{8};
                        for(int h=0;h<senderSize;h++)if(r.ReadInt32()!=Mark.FourHomes[h])return new byte[]{8};
                        var nonce=new Guid(r.ReadBytes(16));int serial=r.ReadInt32();
                        if(save132!=packs){
                            // Mismatched saves cannot exchange simulation frames. Give the
                            // verified seat an upgrade hint without mutating its lease.
                            OpeningProtocol.Shared(packs,save132);
                            w.Write((byte)13);w.Write(nonce.ToByteArray());w.Write(serial);w.Write(packs);
                            return s.ToArray();
                        }
                        var replacing=serial==1?new Guid(r.ReadBytes(16)):Guid.Empty;
                        var p=links[i];
                        if(nonce==Guid.Empty)throw new IOException("缺少连接编号");
                        if(p.Instance==nonce && serial==p.Sequence){
                            var cached=p.Repeat126(bytes);
                            if(cached!=null){p.Contact=Time.realtimeSinceStartup;return cached;}
                        }
                        if(p.Instance!=nonce){
                            if(Online(i) && (replacing==Guid.Empty || replacing!=p.Instance || (committing!=null && committing==lanes[i] && !committing.ReconnectRocket128) || change!=null))return new byte[]{0};
                            if(serial!=1)throw new IOException("房间已变化，请重新连接");
                            links[i]=p=new Pipe{Instance=nonce};
                            if(change!=null && change.World>=-1 && (change.Members&(System.Numerics.BigInteger.One<<i))!=0){
                                change.Votes[i]=0;
                                if(i==change.To)change.Sent=0;
                            }
                            ResetTrade(i,nonce);
                            stagedMove[i]=finishMove[i]=null;
                            catalogs[i]=null;recoveryVotes[i]=released[i]=observed[i]=false;
                            ready[i]=null;confirmed[i]=false;baseline[i]=null;basisVersion[i]=0;
                        }else if(!Online(i))throw new IOException("席位连接已过期，请重新连接");
                        if(serial!=p.Sequence+1)throw new IOException("连接请求次序异常");
                        p.query126=p.answer126=null;p.Sequence=serial;p.Contact=Time.realtimeSinceStartup;
                        if(serial==1){
                            if(Mark.SeatPacks132==null || Mark.SeatPacks132.Length!=Size)Array.Resize(ref Mark.SeatPacks132,Size);
                            Mark.SeatPacks132[i]=(int)PairProtocol.Enabled132(profile132);
                        }
                        NoteEndpoint(i,channel,steam);ReadNickname(r,i);
                        bool rescue=r.ReadBoolean();
                        if(!rescue)finishMove[i]=null;
                        if(recovering || waitingMatch || rescue){AnswerMatch(i,r,w,rescue);return p.Remember126(bytes,s.ToArray());}
                        var reportedBranch=r.ReadString();
                        if(OfferDecision114(p,i,serial,senderSize,reportedBranch,r,w))return s.ToArray();
                        bool branchDiff=reportedBranch!=Branch;
                        List<int> mismatched=null;
                        for(int home=0;home<senderSize;home++){
                            int ruler=Mark.FourRulers[home],other=r.ReadInt32();
                            // The coordinator can save its ownership map before either endpoint.
                            if(change!=null && change.World>=0 && Mark.FourHomes[home]==change.World &&
                               (ruler==change.From || ruler==change.To) && (other==change.From || other==change.To))continue;
                            if(other==ruler)continue;
                            if(other<0 || other>=Size)throw new IOException("归属表异常");
                            if((other==i || ruler==i) && !ChallengedHome110(Mark.FourHomes[home])){
                                if(mismatched==null)mismatched=new List<int>();
                                mismatched.Add(Mark.FourHomes[home]);
                            }
                            branchDiff=true;
                        }
                        bool excluded=change!=null && (change.Members&(System.Numerics.BigInteger.One<<i))==0;
                        if(change!=null && !excluded && branchDiff)throw new IOException("改派中发现存档分支不同");
                        bool moving=r.ReadBoolean();
                        if(moving){
                            long start=r.BaseStream.Position;
                            Guid vote=new Guid(r.ReadBytes(16));int phase=r.ReadInt32();
                            if(change!=null && !excluded && change.Id==vote && phase==-1 && change.Phase==1)AbortPrepared(change);
                            if(abandoned.Contains(vote)){
                                w.Write((byte)9);w.Write(serial);w.Write(vote.ToByteArray());return p.Remember126(bytes,s.ToArray());
                            }
                            if(change==null && !branchDiff && ReplyFinished(vote,phase,i,serial,r,w))return p.Remember126(bytes,s.ToArray());
                            if(change==null || excluded || change.Id!=vote)throw new IOException("改派已结束，请核对参与者存档");
                            if(phase!=-1){r.BaseStream.Position=start;ReadVote(r,i);}
                        }else{
                            var otherEpoch=new Guid(r.ReadBytes(16));
                            if(otherEpoch!=(change==null || change.Phase==5 && change.Votes[i]==5?Epoch:change.Before)){
                                if(change!=null && !excluded){
                                    if(change.World< -1 || change.Phase<3 || otherEpoch!=change.Id)throw new IOException("改派过程中归属不一致");
                                }else branchDiff=true;
                            }
                        }
                        if(!moving){
                            assignReady[i]=r.ReadBoolean();
                            if(change==null && p.offered114==Guid.Empty)ReviewOwners117(i,true,mismatched);
                            if(branchDiff && !excluded && mismatched==null && p.offered114==Guid.Empty)NotifyAll(Player(i)+" 的归属版本或分支不同，正在同步房主记录，保留各自本地星球");
                        }
                        // The poll preceding a snapshot may already have advanced fragment offsets
                        // and used relay credit. Consume it and return normal credit before freezing.
                        if(excluded && change.World>=-1)branchDiff=false;
                        bool arm=!excluded && change!=null && change.World==-2 && change.Phase==1 && !moving;
                        if(!excluded && change!=null && !arm && !(change.Phase==5 && change.Votes[i]==5 && !moving)){
                            w.Write((byte)3);w.Write(serial);WriteOrder(w,i);
                            return p.Remember126(bytes,s.ToArray());
                        }
                        HostIn+=bytes.Length;ReadPlan(r,i);ReadCommunity(r,i);ReadAtHost(i,r,senderSize);ReadFrame(r,p,i);p.play128=Time.realtimeSinceStartup;
                        if(senderSize<Size){
                            w.Write((byte)12);w.Write(serial);w.Write(room.ToByteArray());
                            w.Write((byte)senderSize);w.Write((byte)Mark.RosterBase389);w.Write((byte)Size);
                            for(int k=senderSize;k<Size;k++){w.Write(Mark.FourHomes[k]);if(Mark.FourRulers[k]!=k)branchDiff=true;}
                        }
                        w.Write((byte)1);w.Write(serial);w.Write(branchDiff);if(branchDiff){w.Write(Branch);w.Write(Epoch.ToByteArray());foreach(int ruler in Mark.FourRulers)w.Write(ruler);}WritePlan(w,i);w.Write(Mark.StandardPrinting);
                        w.Write((byte)(arm?1:askAt>0?2:0));if(arm)w.Write(change.Id.ToByteArray());
                        for(int k=0;k<Size;k++)w.Write(arm?(change.Members&(System.Numerics.BigInteger.One<<k))!=0:Online(k));
                        WritePeers(w,i);WriteCommunity(w,i);SendToGuest(i,w);WriteFrame(w,p);HostOut+=s.Length;
                        return s.ToArray();
                    }
                }catch(Exception e){
                    Debug.LogWarning("[Galaxy Four] host request "+e);
                    if((e is IOException || e is InvalidDataException || e is FormatException) &&
                        e.Message!="房间已变化，请重新连接" && e.Message!="席位连接已过期，请重新连接" && safetyIssue==null)
                        SafetyAlert(e.Message);
                    using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                        w.Write((byte)2);w.Write(e.GetBaseException().Message);return s.ToArray();
                    }
                }
            }
            private void Accept(byte[] data){
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    int status=r.ReadByte();
                    if(status==13 && data.Length==22 && new Guid(r.ReadBytes(16))==instance && r.ReadInt32()==sequence){
                        NeedPacks132(r.ReadByte());return;
                    }
                    requested132=0;
                    if(status==12){ReadGrowth389(r);status=r.ReadByte();}
                    if(status==0 && data.Length==1 && sequence!=1 && Control126){
                        Rejoin126();return;
                    }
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
                    if((status==7 || status==8) && data.Length==1 && sequence==1 && committing==null && change==null){
                        Disconnect();StartVisit(room,Size,status==8);return;
                    }
                    if(status==2){
                        string error=r.ReadString();
                        if(r.BaseStream.Position<r.BaseStream.Length && ReadDecision114(r))return;
                        if(Control126 && (error=="房间已变化，请重新连接" || error=="席位连接已过期，请重新连接" || error=="连接请求次序异常")){
                            Rejoin126();return;
                        }
                        if(change!=null && change.World==-2 && error=="改派已结束，请核对参与者存档"){
                            change=null;askAt=0;next=Time.realtimeSinceStartup+1;
                            SafetyAlert(LocaleGT.T("房主已结束本次共同存档。已有本地存档保留，需要时请重新发起。"));return;
                        }
                        if(Control126){next=Time.realtimeSinceStartup+4;SafetyAlert(error);return;}
                        if(SoftLoss(new IOException(error))){SafetyAlert(error);return;}
                        throw new IOException(error);
                    }
                    if(status==9 && data.Length==21 && r.ReadInt32()==sequence && change!=null && new Guid(r.ReadBytes(16))==change.Id){
                        links[0].Contact=Time.realtimeSinceStartup;AbortPrepared(change);return;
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
                    if(status==3 && r.ReadInt32()==sequence){ReadOrder(r);links[0].Contact=Time.realtimeSinceStartup;return;}
                    if(change!=null || status!=1 || r.ReadInt32()!=sequence)throw new IOException("房主确认与请求不匹配");
                    if(r.ReadBoolean()){
                        var generation=Guid.ParseExact(r.ReadString(),"N").ToString("N");
                        var hostEpoch=new Guid(r.ReadBytes(16));
                        var rulers=new int[Size];
                        List<int> mismatched=null;
                        for(int j=0;j<Size;j++){
                            int owner=rulers[j]=r.ReadInt32();
                            if(owner<0 || owner>=Size)throw new IOException("归属表异常");
                            if(current114!=null && !applied114 && current114.World==Mark.FourHomes[j]){
                                rulers[j]=Mark.FourRulers[j];continue;
                            }
                            if((owner==me)!=(Mark.FourRulers[j]==me) && !AllowRuler110(j,owner)){
                                if(mismatched==null)mismatched=new List<int>();
                                mismatched.Add(Mark.FourHomes[j]);
                                rulers[j]=Mark.FourRulers[j];
                            }
                        }
                        ReviewOwners117(0,true,mismatched);
                        if((current114==null || applied114) && (mismatched==null || !Mark.FourRulers.SequenceEqual(rulers))){
                            if(mismatched==null){
                                Mark.FourGeneration=generation;
                                Mark.Authority=hostEpoch==Guid.Empty?null:hostEpoch.ToString();
                            }
                            Mark.FourRulers=rulers;EndChallenge110();
                            Mark.FourSeen=new string[Math.Max(4,Size)];linkSaved=false;Refresh();
                            if(mismatched==null)Show("已同步房主的归属与分支记录，本地星球与库存保留");
                        }
                    }else ReviewOwners117(0,true,null);
                    HostIn+=data.Length;ReadPlan(r,0);bool standardPrinting=r.ReadBoolean();
                    byte order=r.ReadByte();
                    if(order>2)throw new IOException("未知共同存档请求");
                    var snapshot=order==1?new Guid(r.ReadBytes(16)):Guid.Empty;
                    for(int i=0;i<Size;i++){
                        bool online=r.ReadBoolean();links[i].Contact=online?Time.realtimeSinceStartup:-100;
                        if(!online)confirmed[i]=false;
                    }
                    ReadPeers(r);ReadCommunity(r,0);ReadAtGuest(r);lanes[0].AfterPublicMail();ReadFrame(r,links[0],0);links[0].play128=Time.realtimeSinceStartup;
                    ApplyPrintRule(Mark,standardPrinting);
                    if(order==2){
                        if(askAt==0)NotifySave("房主发起共同存档，请暂停游戏。在线成员就绪后自动保存。",60);
                        askAt=Time.realtimeSinceStartup;
                    }else if(askAt>0){
                        askAt=0;if(order==0)NotifySave("本轮共同存档已取消",4);
                    }
                    if(snapshot!=Guid.Empty)PrepareGuest(new Assignment{World=-2,From=0,To=1,Before=Epoch,Id=snapshot,Phase=1});
                    bool idle=links[0].Receive==null && links[0].Send==null;
                    bool urgent=survey115!=null || lanes[0]!=null && lanes[0].FreightPriority || inbox[0].Count>0 || chatOut[0].Count>0 || change!=null || committing!=null;
                    next=Time.realtimeSinceStartup+(!idle || urgent?0:LobbyRoute(0) && links[0].Watch<0 && StreamWorld(0)<0?.75f:PortraitDelay(0,.32f));
                }
            }
            private void ResetViewRequest(Pipe pipe,int source,Exception error){
                foreach(int id in pipe.Awaiting.Layers.Keys)
                    RetryViewWorld(source,id,error);
                pipe.Awaiting=null;pipe.Regions=null;pipe.RetryFirstPlan=false;
            }
            private void RejectView(Exception error){
                if(!PairRoom.ViewFault(error))throw error;
                var failed=decodingPipe;
                if(failed!=null){failed.DecodedBasis=null;failed.ForceFull=true;failed.Dirty=true;}
                if(failed!=null && decodingSeat>=0 && decodingSeat<Size && failed==links[decodingSeat] && failed.Awaiting!=null){
                    ResetViewRequest(failed,decodingSeat,error);
                }
                decodingSeat=-1;decodingPipe=null;
            }
            // Only independent tasks can be deferred. Never skip a commit or a staged world write.
            private readonly float[] resumeAux=new float[17];
            private void DelayAux(int slot,string task,Exception error){
                resumeAux[slot]=Time.realtimeSinceStartup+3;
                RetryNotice121(task,error);
            }
            private float savePausedAt=-1;
            private bool warnedSavePause;
            private void UpdatePresence(){
                if(Group==null)return;
                bool connected=false;
                if(instance!=Guid.Empty)for(int i=0;i<Size;i++)
                    if(i!=me && Online(i)){connected=true;break;}
                Group.Online=connected;
                if(!connected || Game.Instance==null || Game.Instance.CanSave()){
                    if(connected && warnedSavePause)Group.Notify("游戏已允许保存，交割可继续核对。");
                    savePausedAt=-1;warnedSavePause=false;return;
                }
                float now=Time.realtimeSinceStartup;
                if(savePausedAt<0)savePausedAt=now;
                if(!warnedSavePause && now-savePausedAt>=15f){
                    warnedSavePause=true;
                    string reason=LocalUnsafe370 ? "本地交割中断，请重读安全档" :
                        committing!=null || Assigning || finishingScene!=null ? "正在处理交割或改派，暂时无法保存。" :
                        Mark.ImpactPlaying || Mark.StoryPlaying>0 ? "公共剧情尚未结束，暂时无法保存，交割等待写盘。" :
                        Applying ? "正在应用只读订阅，暂时无法保存。" :
                        "游戏暂时不允许保存，交割等待写盘。请检查火箭舱转换或其他模组。";
                    Debug.LogWarning("[GT] Save blocked for 15s. "+reason);
                    Group.Notify(LocaleGT.T(reason));
                }
            }
            private float resume390;
            internal void Tick(){
                try{TickCore121();}
                catch(Exception ex){
                    if(damaged || LocalUnsafe370 || TakeoverLocked117)throw;
                    RetryNotice121("session",ex);
                }
            }
            private void TickCore121(){
                // While native objects are detached or imported, only advance
                // this operation. A normal save must never capture its midpoint.
                if(Codec.finishRescue125!=null){Codec.finishRescue125();return;}
                if(Releasing124){TickRelease124();return;}
                if(TakeoverLocked117){
                    if(Time.realtimeSinceStartup-current114.LastProgress>100)
                        RollbackDecision117(new TimeoutException(LocaleGT.T("改派保存不完整")));
                    else if(Codec.ReplicaActive115)AdvanceImport115();
                    else TickDecision114();
                    return;
                }
                UpdatePresence();
                if(Time.realtimeSinceStartup>=resumeAux[11])try{DreamTick109();}catch(Exception e){DelayAux(11,"DreamTick109",e);}
                if(Time.realtimeSinceStartup>=resumeAux[12])try{ServiceAssists();}catch(Exception e){DelayAux(12,"ServiceAssists",e);}
                if(change==null){
                    if(Time.realtimeSinceStartup>=resumeAux[0])try{SaveLink();}catch(Exception fault){DelayAux(0,"SaveLink",fault);}
                    if(Time.realtimeSinceStartup>=resumeAux[1])try{RememberFriends(false);}catch(Exception fault){DelayAux(1,"RememberFriends",fault);}
                }
                if(Time.realtimeSinceStartup>=resumeAux[9])try{WarpTick();}
                catch(Exception ex){if(committing!=null)throw;DelayAux(9,"WarpTick",ex);SafetyAlert(ex.GetBaseException().Message);}
                ServiceStorage();
                if(Time.realtimeSinceStartup>=resumeAux[2])try{DrawPortraits();}catch(Exception fault){DelayAux(2,"DrawPortraits",fault);}
                if(damaged)return;
                if(recovering || blocked && !waitingMatch){
                    if(instance!=Guid.Empty && me!=0){
                        if(Receive126() && (recovering || blocked))Send126();
                    }
                    return;
                }
                NextSave(Game.Instance);
                if(Codec.ReplicaActive115)AdvanceImport115();
                else if(Codec.FourStaged){
                    try{
                        Codec.FinishFour();
                        if(!Codec.FourStaged && decode==null)FinishView();
                    }catch(Exception e){if(Codec.FourStaged && !Codec.DropReadOnly124(e)){damaged=true;throw;}RejectView(e);}
                }
                if(committing!=null){
                    try{committing.CommitTick();}catch{damaged=true;throw;}
                }
                if(committing==null && activeSave==null && change==null && !Applying && Game.Instance.CanSave())RetryParked370();
                if(waitingMatch){Match();return;}
                if(change==null && committing==null && !Applying && activeSave==null && Game.Instance.CanSave()){
                    TickDecision114();
                    if(TakeoverLocked117 || damaged)return;
                    if(Time.realtimeSinceStartup>=resumeAux[14])try{CommunityTick();}catch(Exception e){DelayAux(14,"CommunityTick",e);}
                    if(Releasing124 || damaged)return;
                }
                if(Time.realtimeSinceStartup>=resumeAux[4])try{RestoreStored();}catch(Exception fault){DelayAux(4,"RestoreStored",fault);}
                if(Codec.finishRescue125!=null)return;
                if(instance==Guid.Empty)return;
                if(Time.realtimeSinceStartup>=resumeAux[13])try{ServeSurvey115();}catch(Exception e){DelayAux(13,"ServeSurvey115",e);}
                if(me==0){if(pending389!=null)CommitReserve389();if(Time.realtimeSinceStartup>=resumeAux[16])try{Finalize390();}catch(Exception e){DelayAux(16,"Finalize390",e);}
                    if(Time.realtimeSinceStartup>=resume390){resume390=Time.realtimeSinceStartup+3;try{CloseOffers390();}catch(Exception e){Debug.LogWarning("[Galaxy Join] "+e.Message);}}
                }
                if(Time.realtimeSinceStartup>=resumeAux[15])try{CheckGroupSave();}catch(Exception e){DelayAux(15,"CheckGroupSave",e);}
                if(change==null && Time.realtimeSinceStartup>=resumeAux[5])try{ViewTick();}catch(Exception fault){DelayAux(5,"ViewTick",fault);}
                if(ResumePrimary())return;
                if(switching){if(SafeReturn)BeginPeers();return;}
                if(peersOnly){PeerTick();if(!peersOnly)return;}
                else if(me!=0){
                    if(!Receive126())return;
                    if(change!=null && control126==null){TickChange();if(instance==Guid.Empty)return;}
                    Send126();
                }
                if(recovering || waitingMatch)return;
                if(change!=null){if(me==0)TickChange();return;}
                if(me!=0 && !peersOnly && Time.realtimeSinceStartup>=resumeAux[10])try{HostedTick();}catch(Exception ex){if(committing!=null)throw;DelayAux(10,"HostedTick",ex);}
                if(Time.realtimeSinceStartup>=resumeAux[6])try{DigTick();}catch(Exception fault){DelayAux(6,"DigTick",fault);}
                if(Time.realtimeSinceStartup>=resumeAux[7])try{CompleteViews();}catch(Exception fault){DelayAux(7,"CompleteViews",fault);}
                if(retiring>=0 || Codec.FourStaged || activeSave!=null || Time.frameCount<readyFrame115)return;
                // A save blocker alone does not invalidate read-only snapshots. Never
                // sample a world while its grid is being freed, or advance a trade here.
                bool canCheckpoint=Game.Instance.CanSave();
                if(!canCheckpoint){
                    var cluster=ClusterManager.Instance;
                    if(cluster==null || !cluster.isSpawned || cluster.PendingRocketInteriorDestructionCount!=0 ||
                       committing!=null || LocalUnsafe370 || Assigning || finishingScene!=null || !Game.Instance.GameStarted())return;
                }
                try{if(canCheckpoint && TradeTick())return;}catch{if(committing!=null)damaged=true;throw;}
                if(Time.realtimeSinceStartup>=resumeAux[8])try{CaptureView();}catch(Exception fault){DelayAux(8,"CaptureView",fault);}
                if(decode!=null){
                    if(!decode.IsCompleted)return;
                    var completed=decode;decode=null;
                    rejectedViews.Clear();
                    byte[] bytes;
                    try{bytes=completed.GetAwaiter().GetResult();}
                    catch(Exception error){RejectView(error);return;}
                    try{
                        if(decodingPipe!=links[decodingSeat]){decodingPipe=null;decodingSeat=-1;return;}
                        Codec.BeginFourScene(decodingSeat,bytes,decodingPipe.Awaiting,decodingFull117);
                        Cache(decodingSeat,decodingVersion,decodingPipe.DecodedBasis);decodingPipe.DecodedBasis=null;
                        if(!Codec.FourStaged)FinishView();
                    }
                    catch(Exception ex){if(Codec.FourStaged){
                            if(!Codec.DropReadOnly124(ex)){damaged=true;throw;}
                        }
                        RejectView(ex);return;}
                    return;
                }
                // A continuous stream of small events must not starve a completed snapshot.
                bool pendingView104=false;
                for(int j=0;j<Size;j++)if(ready[j]!=null){pendingView104=true;break;}
                if(!pendingView104 && ApplyChanges())return;
                for(int n=0;n<Size;n++){
                    int i=cursor++%Size;
                    if(ready[i]==null)continue;
                    var f=ready[i];ready[i]=null;decodingSeat=i;
                    Codec.fourTime115=f.Source115;
                    decodingVersion=f.Version;decodingPipe=links[i];
                    decodingFull117=f.Base==0;
                    if(f.Base!=0 && (f.Base!=decodingPipe.RequestedBasis || f.Base!=basisVersion[i])){RejectView(new IOException("Missing view baseline"));return;}
                    var prior=f.Base==0?null:baseline[i];
                    // After a complete response no other frame can use this peer's old basis.
                    Cache(i,0,null);
                    int budget123=LowMemory123()?2*1024*1024:CacheLimit;
                    var pipe=decodingPipe;
                    decode=Task.Run(()=>{
                        var bytes=SnapshotCodec.Decode(f.Body,f.Hash,prior,f.Base);
                        pipe.DecodedBasis=bytes.Length>budget123+4096?null:Payload(bytes);
                        pipe.Regions=f.Base==0 || pipe.Audit?null:RegionView.Compare(prior,pipe.DecodedBasis);
                        return bytes;
                    });break;
                }
            }
        }
    }
}
