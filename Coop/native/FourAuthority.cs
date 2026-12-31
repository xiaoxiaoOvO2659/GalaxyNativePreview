using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static bool ChangingOwner {get{return four!=null && four.InChange;}}
    internal static bool Assigning {get{return ChangingOwner || (four!=null && four.Frozen);}}
    internal static void FourAssignments(){if(four!=null)four.AssignPanel();}
    private sealed class Assignment {
        internal Guid Id,Before,Ship;
        internal bool OnlineReserve;
        internal int World,From,To,Phase,Local,Sent,Read;
        internal System.Numerics.BigInteger Members;
        internal readonly int[] Votes=new int[OpeningProtocol.SeatCapacity];
        internal byte[] Data,Hash;
        internal readonly Dictionary<string,byte[]> Stored=new Dictionary<string,byte[]>();
        internal bool Modified,Finished,Started,Cancel,Warned,AwaitOrder,WarpSites;
        internal float Last,CloseAfter,Retired;
        internal byte[] SourceOffer,TargetOffer;
        internal string File;
        internal void Header(BinaryWriter w){
            w.Write(Id.ToByteArray());w.Write(Before.ToByteArray());w.Write(Ship.ToByteArray());
            w.Write(World);w.Write(From);w.Write(To);
        }
        internal void Emit(BinaryWriter w){
            int n=Math.Min(64*1024,Data.Length-Sent);
            w.Write(Data.Length);w.Write(Hash);w.Write(Sent);w.Write(n);
            w.Write(Data,Sent,n);Sent+=n;
        }
        internal void Receive(BinaryReader r){
            int size=r.ReadInt32();var hash=r.ReadBytes(32);int offset=r.ReadInt32(),n=r.ReadInt32();
            if(size<1 || size>OwnerStream.PackedLimit || offset<0 || offset>Read || n<=0 || n!=Math.Min(64*1024,size-offset) ||
               r.BaseStream.Length-r.BaseStream.Position!=n)throw new IOException("改派分片次序异常");
            if(Data==null){Data=new byte[size];Hash=hash;}
            if(Data.Length!=size || !hash.SequenceEqual(Hash))
                throw new IOException("改派内容在传输中改变");
            if(offset<Read){
                // A new transport starts at zero. Accept an exact prefix only, never a second import.
                var copy=r.ReadBytes(n);
                if(offset+n>Read || copy.Length!=n)throw new IOException("改派分片次序异常");
                for(int i=0;i<n;i++)if(copy[i]!=Data[offset+i])throw new IOException("改派内容在传输中改变");
                return;
            }
            if(r.Read(Data,offset,n)!=n)throw new IOException("改派分片次序异常");
            Read+=n;
            if(Read==size && !PairRoom.OwnerHash(Data).SequenceEqual(Hash)){
                Read=0;Data=null;Hash=null;throw new IOException("改派校验不符");
            }
        }
    }
    private sealed partial class PairRoom {
        private bool giving,assignCrew;
        internal byte[] AssignmentOffer(Guid id){return WireKnowledge(TryCapture(id));}
        internal void AssignmentCredit(Guid id,byte[] data){
            var offer=PeerKnowledge(data,id);
            learnedTech=learnedHex=null;
            if(offer!=null)TryImport(offer);
            else KnowledgeWarning("assignment");
        }
        internal void ShowCredit(){NotifyKnowledge();}
        internal static byte[] OwnerHash(byte[] data){return HashPlanet(data);}
        internal bool NoLocalTransfer(){
            return !broken && fault==null && pendingReply==null && savedOffer==null && waiting==null && writing==null &&
                departures.Count==0 && !ownershipDirty && staged==null && mineInbox==null && skyInbox==null && move==null;
        }
        internal bool IdleLane(bool disk=true){
            return !CargoBlocked108 && !Rebuilding372 && freightReady && delivered && !broken && fault==null && pendingReply==null && savedOffer==null &&
                waiting==null && writing==null && departures.Count==0 && !ownershipDirty && staged==null &&
                (PublicHold108 || (mineInbox==null && skyInbox==null)) && move==null && (!disk || CurrentHead()==head);
        }
        internal void ListVessels(Dictionary<Guid,string> rows,bool local){
            if(local){
                foreach(var c in PublishedShips())if(ShipAvailable(c))rows[ObservationId(c)]=Plain(c.Name);
            }else foreach(var f in fleet.Values)if(f.Cabin && !f.Travel && !f.Drilling && f.State==Clustercraft.CraftStatus.InFlight)
                rows[f.Id]=Plain(f.Name);
        }
        internal void BeginAssignment(Assignment a,bool source,bool resuming=false){
            giving=source;assignCrew=false;
            var offer=new Move{Id=a.Id,Before=a.Before,World=a.World,Ship=a.Ship,FromHost=a.From==0,Accepted=true};
            // A restarted receiver no longer has the remote fleet preview. Its sealed
            // pre-save already passed that check. ImportVessels checks the sealed target.
            bool known=resuming && !source && a.World==-1 && a.Ship!=Guid.Empty;
            if(!known && !AllowedMove(offer))throw new IOException("改派条件不满足，检查载具和归属。"+BlockReason(offer.Block));
            if(source && a.World>=0 && !resuming){
                if(!peerWarpSites && HasWarpState(a.World))
                    throw new IOException("对方尚未确认传送器交接支持，请稍后重试或更新联机模组");
                a.WarpSites=peerWarpSites;
            }
            includeWarpSites=a.WarpSites;
            move=offer;
        }
        internal void ForgetVisual(int world){
            if(showingWorld==world)ClearDisplay();
            ForgetObjects136(world);ForgetLines135(world);
            displays.Remove(world);siteViews.Remove(world);parked.Remove(world);
            if(captureIndex!=null){captureIndex.Dispose();captureIndex=null;}
            bases.Clear();cacheBytes=0;
        }
        // Keep held rows outside the native scene. Route, transaction UUID and bytes
        // travel inside the same checked assignment as the destination world.
        private const int StoredMagic=0x39475444;
        private void CollectStored(Assignment a){
            if(a.World<0 || replica.DeferredGoods==null)return;
            foreach(var e in replica.DeferredGoods){
                if(e.Value==null || e.Value.Length<8 || BitConverter.ToInt32(e.Value,4)!=a.World)continue;
                ValidateStored(a,e.Key,e.Value);
                a.Stored.Add(e.Key,e.Value);
            }
        }
        private static void ValidateStored(Assignment a,string key,byte[] row){
            var f=key.Split('/');
            Guid ticket;int peer,index;
            if(f.Length!=5 || f[0]!=a.From.ToString() || !int.TryParse(f[1],out peer) || peer<0 || peer>=OpeningProtocol.SeatCapacity ||
               !Guid.TryParseExact(f[2],"N",out ticket) || ticket==Guid.Empty ||
               (f[3]!="hold" && (!int.TryParse(f[3],out index) || index<0)) ||
               row==null || row.Length<12 || BitConverter.ToInt32(row,4)!=a.World || Stamp(row)!=f[4])
                throw new InvalidDataException("Deferred assignment row mismatch");
        }
        private byte[] UnwrapStored(Assignment a){
            if(a.World<0 || a.Data.Length<4 || BitConverter.ToInt32(a.Data,0)!=StoredMagic)return a.Data;
            using(var r=new BinaryReader(new MemoryStream(a.Data,false))){
                r.ReadInt32();int n=r.ReadInt32();
                if(n<=0 || n>a.Data.Length/12)throw new InvalidDataException("Deferred assignment count");
                for(int i=0;i<n;i++){
                    string key=r.ReadString();var row=GetBytes(r,OwnerStream.PackedLimit);
                    ValidateStored(a,key,row);
                    string next=a.To+key.Substring(key.IndexOf('/'));
                    if(replica.DeferredGoods!=null && replica.DeferredGoods.ContainsKey(next))
                        throw new InvalidDataException("Deferred assignment conflict");
                    a.Stored.Add(next,row);
                }
                var body=GetBytes(r,OwnerStream.PackedLimit);
                if(body==null || r.BaseStream.Position!=a.Data.Length)throw new InvalidDataException("Deferred assignment payload");
                return body;
            }
        }
        internal byte[] TakeOwner(Assignment a){
            CollectStored(a);
            var frame=AssignmentOffer(a.Id);
            var result=ExportOwner();
            if(assignCrew)a.SourceOffer=frame;
            if(a.Stored.Count==0)return result;
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write(StoredMagic);w.Write(a.Stored.Count);
                foreach(var e in a.Stored){w.Write(e.Key);PutBytes(w,e.Value);}
                PutBytes(w,result);
                if(s.Length>OwnerStream.PackedLimit)throw new IOException("Assignment with stored goods too large");
                return s.ToArray();
            }
        }
        internal bool RestoreOwner(Assignment a){
            if(!move.Importing){move.Body=UnwrapStored(a);move.Importing=true;ImportOwner();return false;}
            if(staged!=null){TickScene();return false;}
            if(!FinishOwner())return false;
            return true;
        }
        internal void CloseAssignment(bool committed){
            if(committed){
                replica.FourClosed[peerSeat]=durable.Id.ToString();
                if(move!=null && !giving && move.World>=0)RefreshOwnerNetworks();
            }
            departingWarpStores.Clear();
            includeWarpSites=false;
            move=null;
        }
    }
    private sealed partial class FourSession {
        private Assignment change;
        private readonly HashSet<Guid> abandoned=new HashSet<Guid>();
        private Assignment retryAssignment;
        private const string Aborted="改派或共同保存已取消，原归属不变。请暂停后重试";
        internal bool RetryAssignment(string reason){
            var a=retryAssignment;
            if(reason!=Aborted || me!=0 || a==null || a.Before!=Epoch)return false;
            RequestAssignment(a.From,a.To,a.World,a.Ship);return true;
        }
        private void AbortPrepared(Assignment a){
            if(a!=change || a.Phase!=1 || a.Modified || a.Local>1 || a.Before!=Epoch)
                throw new IOException("改派未确认");
            if(a.Local==1 && a.World!=-2)Atomic(Guard,"A",Branch,Epoch.ToString("N"));
            var p=Participant(a);if(p!=null)p.CloseAssignment(false);
            if(me==0){abandoned.Add(a.Id);if(a.World>=-2)retryAssignment=a;}
            if(a.World>=-1)LogBook.Note(a.Id,a.From,a.To,a.World<0?"火箭改派":"星球改派","改派中止");
            change=null;askAt=0;next=0;
            Debug.LogWarning("[Galaxy Four] aborted preparation "+a.Id);
            SafetyAlert(Aborted);
        }
        private void PrepareGuest(Assignment a){
            try{StartAssignment(a);}
            catch(IOException e){
                if(a.Before!=Epoch || a.Id==Guid.Empty || me==0 || change!=null || a.From<0 || a.From>=Size || a.To<0 || a.To>=Size)throw;
                change=a;a.Cancel=true;SafetyAlert(e.Message);
            }
        }
        private Guid Epoch {get{return string.IsNullOrEmpty(Mark.Authority)?Guid.Empty:Guid.Parse(Mark.Authority);}}
        internal bool Frozen {get{return blocked || waitingMatch || recovering || restoring;}}
        internal bool InChange {get{return change!=null || TakeoverLocked117;}}
        private string assignInfo;
        private Vector2 assignOffset;
        private int chosen=-1;
        private string confirmKey;
        private float confirmUntil;
        private void Row(ref float y,int seat,string title,int id,Guid ship){
            var ui=SteamLobby.Instance;
            if(Reserved387(Mark,id))ui.Caption(new Rect(2,y+4,113,28),LocaleGT.T("预留"),0,14);
            else ui.SeatTag(seat,2,y+4,113);
            ui.Caption(new Rect(123,y,203,36),title,0,14);
            string key=seat+"/"+id+"/"+ship+"/"+chosen;
            bool armed=confirmKey==key && Time.realtimeSinceStartup<confirmUntil;
            bool add=chosen==Size;
            bool first=FirstWorld120(id,chosen);
            bool offline=!first && MissingParty114(seat,chosen,id,ship);
            bool eligible=(invited388==null || Reserved387(Mark,id)) && seat==0 && id>=0 && !Mark.FourHomes.Contains(id) && (Reserved387(Mark,id) || GroundCrew(ClusterManager.Instance.GetWorld(id))>0);
            if(ui.KeyButton(new Rect(333,y,146,35),chosen<0?"等待选择":add?(!eligible?"不可增员":armed?"确认增员":"分给新玩家"):chosen==seat?"当前所有者":offline?"离线改派…":armed?"确认移交":"移交给 "+Player(chosen,6),chosen!=seat && chosen>=0 && (!add || eligible),true)){
                if(offline)ReviewForce114(seat,chosen,id);
                else if(!armed){confirmKey=key;confirmUntil=Time.realtimeSinceStartup+6;}
                else{
                    confirmKey=null;
                    try{
                        if(first)ForceWorld114(id,chosen);
                        else if(add)RequestAssignment(0,1,-3-id,Guid.Empty);
                        else{onlineClick114=true;RequestAssignment(seat,chosen,id,ship);}
                    }
                    catch(Exception e){assignInfo=e.Message;}
                    finally{onlineClick114=false;}
                }
            }
            y+=39;
        }
        internal void AssignPanel(){
            var ui=SteamLobby.Instance;
            if(TakeoverLocked117){
                ui.Caption(new Rect(23,125,493,90),"正在保存离线改派，请保持暂停。",0,16);return;
            }
            if(change!=null){
                if(change.World< -2){ui.Caption(new Rect(23,125,493,90),"正在为新玩家生成 W"+(-3-change.World)+" 的独立存档，请保持暂停…",0,16);return;}
                if(change.World==-2){ui.Caption(new Rect(23,125,493,90),"正在写入在线玩家共同安全档，请保持暂停…",0,16);return;}
                ui.Caption(new Rect(21,124,493,118),Player(change.From,8)+" → "+Player(change.To,8)+"    "+(change.World>=0?"W"+change.World:"在轨太空舱")+
                    "\n"+new[]{"","正在核对参与者存档","离站存档与发送","正在恢复人员和库存","确认参与者归属","完成"}[change.Phase]+"\n请保持暂停，等待参与者完成。",0,16);return;
            }
            if(review114!=null){DrawForce114(ui);return;}
            if(released388!=Guid.Empty && Online(Size-1) && assignInfo==LocaleGT.T("增员完成，等待新玩家选人"))assignInfo=null;
            ui.Caption(new Rect(22,99,496,Size>4?46:69),assignInfo??"先选接收人。在线交接需双方暂停。有人离线时仅星球可按副本改派。",0,14);
            if(me!=0 || !FourActive){ui.Caption(new Rect(21,204,495,60),"由房主发起改派，完成后自动刷新订阅。",0,15);return;}
            if(Size>4){
                int next=ui.Receiver374(Size,chosen,ref receiverScroll);
                if(next!=chosen){invited388=null;chosen=next;confirmKey=null;assignInfo=chosen==Size?LocaleGT.T("可分配预留星球或房主有人的附属星球。将新席位档发给好友，全员读取增员档。"):null;}
            }else{
            ui.Caption(new Rect(22,178,95,33),"接收人",0,15);
            receiverScroll=GUI.BeginScrollView(new Rect(121,176,399,49),receiverScroll,new Rect(121,178,99*(Size+1),32));
            for(int i=0;i<Size;i++)if(ui.KeyButton(new Rect(121+i*99,178,96,33),Player(i,6),true,chosen==i)){invited388=null;chosen=i;confirmKey=null;}
            if(Size<OpeningProtocol.SeatCapacity && ui.KeyButton(new Rect(121+Size*99,178,96,33),"+ 新玩家",true,chosen==Size)){if(invited388==null){chosen=Size;confirmKey=null;assignInfo=LocaleGT.T("可分配预留星球或房主有人的附属星球。将新席位档发给好友，全员读取增员档。");}}
            GUI.EndScrollView();}
            var all=new Dictionary<Guid,string>[Size];int count=0;
            for(int i=0;i<Size;i++){
                all[i]=new Dictionary<Guid,string>();
                (i==0?Codec:lanes[i]).ListVessels(all[i],i==0);
                count+=Published(Mark,i).Length+all[i].Count;
            }
            var waiting=(chosen==Size || Observer120(chosen)) && Mark.ReserveIds!=null?Mark.ReserveIds.Where(id=>(chosen==Size || FirstWorld120(id,chosen)) && !PendingColony(Mark,id) && !Disputed(id)).ToArray():new int[0];
            count+=waiting.Length;
            assignOffset=GUI.BeginScrollView(new Rect(17,225,510,252),assignOffset,new Rect(0,0,480,40*count));
            float y=0;
            foreach(int id in waiting)Row(ref y,0,"W"+id+" "+ClusterManager.Instance.GetWorld(id).GetProperName(),id,Guid.Empty);
            for(int i=0;i<Size;i++){
                foreach(int id in Published(Mark,i))Row(ref y,i,"W"+id+"   "+ClusterManager.Instance.GetWorld(id).GetProperName(),id,Guid.Empty);
                foreach(var v in all[i])Row(ref y,i,v.Value,-1,v.Key);
            }
            GUI.EndScrollView();
        }
        private Vector2 receiverScroll;
        private readonly bool[] assignReady=new bool[OpeningProtocol.SeatCapacity];
        private bool QuietLanes(bool partial,bool disk){
            for(int i=0;i<Size;i++)if(i!=me && lanes[i]!=null){
                if(partial && !Online(i)){if(!lanes[i].NoLocalTransfer())return false;}
                else if(!lanes[i].IdleLane(disk))return false;
            }
            return true;
        }
        private bool AssignmentReady(Assignment a){
            if(instance==Guid.Empty || Applying || (a.World<0?ownershipPending || clashes.Count!=0:Disputed(a.World)) || committing!=null || damaged ||
               Mark.FourPending.ContainsKey(a.From) || Mark.FourPending.ContainsKey(a.To))return false;
            for(int i=0;i<Size;i++)if(i!=me){
                if((a.Members&(System.Numerics.BigInteger.One<<i))!=0){
                    if(!Online(i) || !confirmed[i] || (change==null && !lanes[i].IdleLane()))return false;
                }else if(lanes[i].BlocksUnrelated121)return false;
            }
            return true;
        }
        private bool ReadyForAssignment(){
            bool global=askAt>0;
            bool draining=Codec.FourStaged && !damaged && committing==null &&
                (!global || (!ownershipPending && clashes.Count==0 && Enumerable.Range(0,Size).All(i=>i==me || (Online(i) && confirmed[i]))));
            return SpeedControlScreen.Instance.IsPaused && (draining || (instance!=Guid.Empty && !Applying && !damaged && (!global || (!ownershipPending && clashes.Count==0)) && committing==null && Game.Instance.CanSave())) && activeSave==null &&
                !Mark.ImpactPlaying && Mark.StoryPlaying==0 && Mark.PendingMine==null && (!global || Mark.FourPending.Count==0) &&
                (askAt>0?QuietLanes(true,false) && SnapshotReady():!lanes.Any(l=>l!=null && l.BlocksUnrelated121));
        }
        private void RequestAssignment(int source,int dest,int world,Guid ship){
            if(me!=0 || change!=null || Frozen)throw new IOException("请房主先完成当前交接");
            if(world>=0 && ship==Guid.Empty){
                if(source<0 || source>=Size || dest<0 || dest>=Size || source==dest || world>=byte.MaxValue || SeatOf(Mark,world)!=source)
                    throw new IOException("归属不符或改派目标无效");
                if(MissingParty114(source,dest,world,ship)){
                    // Neither a stale online confirmation nor Retry on an aborted live
                    // transfer authorizes taking over a potentially incomplete replica.
                    if(onlineClick114 || (!confirmedForce114 && retryAssignment!=null && retryAssignment.World==world &&
                       retryAssignment.From==source && retryAssignment.To==dest)){
                        ReviewForce114(source,dest,world);
                        assignInfo="在线状态已变化，请在改派页重新确认。";return;
                    }
                    ForceWorld114(world,dest);retryAssignment=null;ClearNotice(Aborted);return;
                }
            }
            var a=new Assignment{Id=Guid.NewGuid(),Before=Epoch,World=world,Ship=ship,From=source,To=dest,Phase=1};
            if(world< -2 && invited388!=null){
                if(!Valid388() || !Reserved387(Mark,-3-world))throw new IOException("请重新选择在线好友和预留星球");
                QueueReserve389(a);
                return;
            }
            for(int i=1;i<Size;i++)if((world>=-1?i==source || i==dest:world!=-2 || Online(i)) && (!Online(i) || !assignReady[i] || Time.realtimeSinceStartup-links[i].Contact>5))
                throw new IOException("等待 "+Player(i)+" 暂停并完成订阅和交割，请稍后再试");
            StartAssignment(a);retryAssignment=null;ClearNotice(Aborted);
        }
        private PairRoom Participant(Assignment a){return a.World<=-2?null:me==a.From?lanes[a.To]:me==a.To?lanes[a.From]:null;}
        private void StartAssignment(Assignment a){
            if(me==0 && (current114!=null || a.World>=0 && PendingDecision114(a.World)))throw new IOException("请房主先完成当前交接");
            if(a.Id==Guid.Empty || a.Before!=Epoch || a.From==a.To || a.From<0 || a.From>=Size || a.To<0 || a.To>=Size ||
               (a.World< -2?!CanEnroll(a):a.World==-2?(a.Ship!=Guid.Empty || a.From!=0 || a.To!=1):a.Ship==Guid.Empty?SeatOf(Mark,a.World)!=a.From:a.World!=-1))
                throw new IOException("归属不符或改派目标无效");
            a.Members=a.World==-2?ConnectedSeats():a.World>=-1?1|(System.Numerics.BigInteger.One<<a.From)|(System.Numerics.BigInteger.One<<a.To):(System.Numerics.BigInteger.One<<Size)-1;
            if((a.Members&(System.Numerics.BigInteger.One<<me))==0 || (a.Members&ConnectedSeats())!=a.Members)throw new IOException("改派参与方尚未上线");
            bool finishing=me!=0 && Codec.FourStaged && !damaged && !ownershipPending && committing==null;
            if(!SpeedControlScreen.Instance.IsPaused || (!finishing && (!(a.World>=-1?AssignmentReady(a):a.World==-2?SnapshotReady():CanRotate) || !Game.Instance.CanSave())) || activeSave!=null ||
                Mark.ImpactPlaying || Mark.StoryPlaying>0 || Mark.PendingMine!=null || (a.World< -1 && Mark.FourPending.Count!=0) ||
                (a.World< -1 && !QuietLanes(a.World==-2,true)))throw new IOException(Player(me)+" 请先暂停，等待参与者订阅和交割完成");
            var p=Participant(a);
            if(p!=null && me==a.To)a.TargetOffer=p.AssignmentOffer(a.Id);
            if(p!=null)p.BeginAssignment(a,me==a.From);
            if(a.World==-2){askAt=0;NotifySave("正在共同存档，请保持暂停…",8);}
            if(a.World>=-1)LogBook.Note(a.Id,a.From,a.To,a.World<0?"火箭改派":"星球改派","准备改派");
            change=a;a.Last=Time.realtimeSinceStartup;Debug.Log("[Galaxy Four] prepared assignment "+a.Id);
        }
        private void WriteChange(BinaryWriter w){
            var a=change;w.Write(a.Id.ToByteArray());if(a.Cancel && a.Phase==1){w.Write(-1);return;}w.Write(a.Local);
            WriteOffer(w,me==a.From?a.SourceOffer:me==a.To?a.TargetOffer:null);
            bool sending=me==a.From && a.Local==2 && a.Phase==2 && !a.AwaitOrder && a.Sent<a.Data.Length;
            w.Write(sending);if(sending)a.Emit(w);
        }
        private static void WriteOffer(BinaryWriter w,byte[] frame){
            w.Write(frame==null?0:frame.Length);if(frame!=null)w.Write(frame);
        }
        private static void AddOffer(BinaryReader r,Assignment a,int seat){
            int n=r.ReadInt32();if(n==0)return;
            if(n<0 || n>r.BaseStream.Length-r.BaseStream.Position)throw new IOException("改派知识来源异常");
            if(n<80 || n>PairProtocol.KnowledgeLimit || (seat!=a.From && seat!=a.To)){
                r.BaseStream.Position+=n;Debug.LogWarning("[Galaxy Knowledge] skipped assignment metadata");return;
            }
            var data=r.ReadBytes(n);var old=seat==a.From?a.SourceOffer:a.TargetOffer;
            if(data.Length!=n || new Guid(data.Take(16).ToArray())!=a.Id || (old!=null && !data.SequenceEqual(old)))
                {Debug.LogWarning("[Galaxy Knowledge] ignored mismatched assignment offer");return;}
            if(seat==a.From)a.SourceOffer=data;else a.TargetOffer=data;
        }
        private void ReadVote(BinaryReader r,int seat){
            var a=change;int previous=a.Votes[seat];
            if(new Guid(r.ReadBytes(16))!=a.Id)throw new IOException("改派编号不匹配");
            int n=r.ReadInt32();
            // The last reply may be lost after the coordinator sent it. A sealed
            // participant can repeat vote 4 while it still awaits that reply.
            if(previous==5 && a.Phase==5 && n==4 && a.World>=-1)previous=4;
            if(n<previous || n>4 || n>a.Phase || n==2 && seat==a.To || n==3 && seat!=a.To)
                throw new IOException("改派保存次序不符");
            AddOffer(r,a,seat);
            if(r.ReadBoolean()){
                if(seat!=a.From || a.Phase!=2 || n!=2)throw new IOException("移交来源不符");
                a.Receive(r);a.Last=Time.realtimeSinceStartup;
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException("未知改派信息");
            a.Votes[seat]=n;
        }
        private void WriteOrder(BinaryWriter w,int seat){
            var a=change;a.Header(w);w.Write(a.Phase);
            WriteOffer(w,seat==a.To?a.SourceOffer:seat==a.From?a.TargetOffer:null);
            bool sending=seat==a.To && a.Phase==3 && a.Sent<a.Data.Length;
            w.Write(sending);if(sending){a.Emit(w);a.Last=Time.realtimeSinceStartup;}
            if(a.Phase==5)a.Votes[seat]=5;
        }
        private void ReadOrder(BinaryReader r){
            var a=new Assignment{Id=new Guid(r.ReadBytes(16)),Before=new Guid(r.ReadBytes(16)),Ship=new Guid(r.ReadBytes(16)),
                World=r.ReadInt32(),From=r.ReadInt32(),To=r.ReadInt32(),Phase=r.ReadInt32()};
            if(change==null && a.Phase==1)PrepareGuest(a);
            else if(change==null && a.World>=-1 && a.Phase>=2 && a.Phase<=5)ResumeAssignment(a);
            var current=change;
            if(current==null || current.Id!=a.Id || current.Before!=a.Before || current.Ship!=a.Ship || current.From!=a.From ||
                current.To!=a.To || current.World!=a.World || a.Phase<current.Phase || a.Phase>5)throw new IOException("改派指令不匹配");
            bool record=current.Phase==1 && a.World>=-1 && a.Phase>=2;
            if(current.Phase!=a.Phase)next=0;
            current.Phase=a.Phase;current.Last=Time.realtimeSinceStartup;current.AwaitOrder=false;
            AddOffer(r,current,me==a.To?a.From:me==a.From?a.To:-1);
            if(r.ReadBoolean()){
                if(me!=a.To || a.Phase!=3)throw new IOException("移交目标不符");
                current.Receive(r);
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException("未知改派回执");
            if(record)SealAssignment(current,2);
        }
        private void SaveAssignment(Assignment a){
            int id=a.World;
            if(me==0 && id>=0 && Mark.Takeovers114!=null && Mark.Takeovers114.ContainsKey(id))
                RecordDecision114(new Decision114{World=id,From=a.From,To=a.To,Id=a.Id});
            if(a.Stored.Count>0){
                if(Mark.DeferredGoods==null)Mark.DeferredGoods=new Dictionary<string,byte[]>();
                foreach(var e in a.Stored){
                    if(me==a.From)Mark.DeferredGoods.Remove(e.Key);
                    if(me==a.To)Mark.DeferredGoods.Add(e.Key,e.Value);
                }
                QueueStored();
                Debug.Log("[Galaxy Assignment] deferred rows="+a.Stored.Count+" W"+id+" "+a.Id);
            }
            if(id>=0){
                int k=Array.IndexOf(Mark.FourHomes,id);
                if(k>=0)Mark.FourRulers[k]=a.To;
                else Mark.FourOwners[id]=a.To;
                Mark.OfflineClaims=Mark.FourOwners.Where(e=>e.Value==me).Select(e=>e.Key).ToArray();
                Mark.PeerClaims=Mark.FourOwners.Where(e=>e.Value!=me).Select(e=>e.Key).ToArray();
                if(me==a.From){
                    Mark.OwnerBuildings.Remove(id);
                    if(Mark.LocalStories!=null)Mark.LocalStories.Remove(id);
                    if(Mark.OfferedStories!=null)Mark.OfferedStories.Remove(id);
                }
                if(me==a.To){
                    ClusterManager.Instance.GetWorld(id).SetDiscovered(true);
                    if(Mark.PublicStories!=null && Mark.PublicStories.ContainsKey(id)){
                        if(Mark.LocalStories==null)Mark.LocalStories=new Dictionary<int,int>();
                        int localFlags;Mark.LocalStories.TryGetValue(id,out localFlags);
                        Mark.LocalStories[id]=localFlags|Mark.PublicStories[id];
                    }
                }
                if(me==a.From && ClusterManager.Instance.activeWorldId==id){
                    int[] remaining=Published(Mark,me);
                    if(remaining.Length>0)ClusterManager.Instance.SetActiveWorld(remaining[0]);
                    else CancelCarriedTool.Prefix(id);
                }
                RefreshSubscriptions();
                if(me==a.To)RebindHeat105(id);
                probe=0; // Rebind local dispensers and peer routes on the next warp tick.
            }
            var participant=Participant(a);
            if(participant!=null && a.SourceOffer!=null)participant.AssignmentCredit(a.Id,me==a.From?a.TargetOffer:a.SourceOffer);
            if(participant!=null)participant.CloseAssignment(true);
            Mark.Authority=a.Id.ToString();
            a.File=Checkpoint("Assigned-"+a.Id.ToString("N").Substring(0,8));
            Archive(After(a.Id),a.World>=0?"星球改派后":"火箭改派后",a.File);
            Debug.Log("[Galaxy Four] assigned "+a.Id+" P"+(a.From+1)+" to P"+(a.To+1)+" W"+id+" "+a.File);
        }
        private static bool CanWriteGroup(){
            // The mod has already locked player saves. Query only the native barrier.
            bool previous=internalSave;
            try{internalSave=true;return Game.Instance.CanSave();}
            finally{internalSave=previous;}
        }
        private void TickChange(){
            var a=change;
            if(a.AwaitOrder)return;
            bool timeout=Time.realtimeSinceStartup-a.Last>100;
            // All group snapshots were already persisted before phase 5. A disconnected
            // recipient cannot hold the coordinator here just to collect its notification.
            if(me==0 && a.World==-2 && a.Phase==5 && timeout){
                change=null;TrimGroups();
                NotifySave(LocaleGT.T("共同存档已写入，部分玩家未收到完成通知。"),8);return;
            }
            if(a.Phase==1 && (a.Cancel || timeout || !SpeedControlScreen.Instance.IsPaused)){
                if(me==0)AbortPrepared(a);else a.Cancel=true;
                return;
            }
            if(a.Phase>1 && (timeout || !SpeedControlScreen.Instance.IsPaused)){
                if(!a.Warned){a.Warned=true;SafetyAlert("改派已进入写入阶段，请保持暂停，等待参与者完成保存");}
                if(!SpeedControlScreen.Instance.IsPaused)return;
                a.Last=Time.realtimeSinceStartup;
            }
            if(a.Local==0 && Codec.FourStaged)return;
            if(a.Local==0 && (!(a.World>=-1?AssignmentReady(a):a.World==-2?SnapshotReady():CanRotate) || !CanWriteGroup() || activeSave!=null ||
                (a.World==-2 && !QuietLanes(true,true)))){
                if(me==0)AbortPrepared(a);else a.Cancel=true;
                return;
            }
            if(a.Local==0){
                var pre=Checkpoint((a.World==-2?"Group-":"BeforeAssignment-")+a.Id.ToString("N").Substring(0,8));
                Archive(a.Id,a.World==-2?"共同存档":a.World< -2?"增员前":a.World>=0?"星球改派前":"火箭改派前",pre);
                if(a.World>=-1)SealAssignment(a,1);
                if(a.World!=-2)Atomic(Guard,"P",a.Id.ToString("N"),Branch);
                Debug.Log("[Galaxy Four] before assignment "+a.Id+" "+pre);
                a.Local=1;
            }
            // Persist passive ownership maps before the receiver may create people.
            // Every seat stays under the pending guard until all receipts exist.
            if(a.Phase==2 && a.World>=-1 && me!=a.From && me!=a.To && a.Local==1){
                a.Modified=true;Codec.ForgetVisual(a.World);SaveAssignment(a);a.Local=2;
            }
            if(a.Phase==2 && me==a.From && a.Local==1){
                if(!a.Modified){
                    a.Modified=true;Codec.ForgetVisual(a.World);
                    a.Data=Participant(a).TakeOwner(a);a.Hash=PairRoom.OwnerHash(a.Data);
                    SealAssignment(a,2);
                    if(a.World>=0)Participant(a).ReleaseWarpStores();
                    a.Retired=Time.realtimeSinceStartup+.5f;return;
                }
                if(Time.realtimeSinceStartup<a.Retired)return;
                if(a.World>=0)Participant(a).ConfirmEmptyWarpStores();
                SaveAssignment(a);a.Local=2;
            }
            if(a.Phase==3 && me==a.To && a.Local==1 && a.Data!=null && a.Read==a.Data.Length){
                if(!a.Started){if(me!=0)SealAssignment(a,3);a.Started=true;a.Modified=true;Codec.ForgetVisual(a.World);}
                if(Participant(a).RestoreOwner(a)){SaveAssignment(a);a.Local=3;}
            }
            if(a.Phase==4 && a.Local!=4){
                if(a.World< -2){a.Modified=true;a.File=StageEnroll(a);}
                else if(a.Local<2)throw new IOException("缺少改派预存档");
                if(a.File==null)throw new IOException("改派保存不完整");
                a.Local=4;
            }
            if(me==0){
                a.Votes[0]=a.Local;
                int next=a.Phase;
                if(a.Phase==1 && Enumerable.Range(0,Size).All(i=>(a.Members&(System.Numerics.BigInteger.One<<i))==0 || a.Votes[i]==1))next=a.World==-2?5:a.World< -2?4:2;
                if(a.Phase==2 && Enumerable.Range(0,Size).All(i=>(a.Members&(System.Numerics.BigInteger.One<<i))==0 || i==a.To || a.Votes[i]==2) && a.Data!=null && (a.From==0 || a.Read==a.Data.Length))next=3;
                if(a.Phase==3 && a.Votes[a.To]==3)next=4;
                if(a.Phase==4 && Enumerable.Range(0,Size).All(i=>(a.Members&(System.Numerics.BigInteger.One<<i))==0 || a.Votes[i]==4))next=5;
                if(next!=a.Phase){
                    if(a.World>=-1 && (next==2 || next==3))SealAssignment(a,next);
                    a.Phase=next;a.Last=Time.realtimeSinceStartup;
                }
                if(a.Phase==5){
                    if(Enumerable.Range(1,Size-1).Any(i=>(a.Members&(System.Numerics.BigInteger.One<<i))!=0 && a.Votes[i]!=5))return;
                    if(a.CloseAfter==0)a.CloseAfter=Time.realtimeSinceStartup+1;
                    if(Time.realtimeSinceStartup<a.CloseAfter)return;
                }
            }
            if(a.Phase!=5){next=0;return;}
            if(a.World==-2){
                change=null;TrimGroups();
                NotifySave("共同安全档已保存  "+a.Id.ToString("N").Substring(0,8),6);return;
            }
            if(a.World< -2){ReleaseEnroll(a);return;}
            Atomic(Guard,"A",Branch,Epoch.ToString("N"));ReleaseAssignmentBytes(a);TrimGroups();
            if(a.SourceOffer!=null && Participant(a)!=null)Participant(a).ShowCredit();
            LogBook.Note(a.Id,a.From,a.To,a.World<0?"火箭改派":"星球改派","改派已保存");
            a.Finished=true;
            change=null;linkSaved=false;Mark.FourSeen=new string[Math.Max(4,Size)];Refresh();next=0;
            string message=LocaleGT.T("改派已保存，正在刷新订阅")+" "+Path.GetFileName(a.File);
            assignInfo=message;Show(message);Remember(a.File);
        }
    }
 }
}
