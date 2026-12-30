using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static bool Reserved387(SubscribedPlanet m,int id){
        return m!=null && m.ReserveIds!=null && Array.IndexOf(m.ReserveIds,id)>=0;
    }
    private static int SeatOf(SubscribedPlanet m,int world){
        if(m==null || m.FourHomes==null || world<0)return -1;
        if(PendingColony(m,world) && WasReserve110(m,world))return m.FourSeat;
        int seat=Array.IndexOf(m.FourHomes,world);
        if(seat>=0)return m.FourRulers==null?seat:m.FourRulers[seat];
        if(PendingColony(m,world))return m.FourSeat;
        return m.FourOwners!=null && m.FourOwners.TryGetValue(world,out seat)?seat:-1;
    }
    internal static int[] Published(SubscribedPlanet m,int seat){
        return m.FourHomes.Where(id=>SeatOf(m,id)==seat).Concat(m.FourOwners.Where(x=>x.Value==seat).Select(x=>x.Key).OrderBy(x=>x)).ToArray();
    }
    private static PairRoom FleetRoom {get{return four==null?pair:four.Codec;}}
    private sealed partial class PairRoom {
        internal string FourCheckpoint(string name){return SaveTransfer("Four-"+name,Guid.NewGuid());}
        internal ColonyStatus FourLife(){return LocalStatus();}
        internal void FourStory(int id,int flags){
            CheckStory(flags);SetStory(id,flags);CommitStories();
        }
        internal byte[] FlightPositions(){return SendFleet();}
        internal void Traffic(byte[] records){ReceiveFleet(records);}
        internal void TouchTraffic(){lastContact=Time.realtimeSinceStartup;}
        internal void CombineFleet(IEnumerable<PairRoom> peers){
            var contacts=new Dictionary<Guid,Contact>();
            foreach(var lane in peers)foreach(var entry in lane.fleet)contacts[entry.Key]=entry.Value;
            fleet=contacts;sessionReady=true;lastContact=Time.realtimeSinceStartup;
        }
    }
    private sealed partial class FourSession {
        private readonly byte[][] decks=new byte[OpeningProtocol.SeatCapacity][];
        private readonly int[][] reports=new int[OpeningProtocol.SeatCapacity][];
        private readonly int[] life=new int[OpeningProtocol.SeatCapacity];
        private readonly int[] votes=new int[OpeningProtocol.SeatCapacity];
        private readonly Queue<string>[] inbox=new Queue<string>[OpeningProtocol.SeatCapacity];
        private readonly Queue<string>[] chatOut=new Queue<string>[OpeningProtocol.SeatCapacity];
        private readonly Guid[] chatHello=new Guid[OpeningProtocol.SeatCapacity],chatPeer=new Guid[OpeningProtocol.SeatCapacity];
        private readonly bool[] chatTurn=new bool[OpeningProtocol.SeatCapacity],packedChat=new bool[OpeningProtocol.SeatCapacity];
        private const string ChatHello=AssistPrefix+"chat369";
        // Reserved control character. Older peers skip this field via ValidMessage.
        private const string NoticePrefix="\u001fGTN370|";
        private readonly Queue<string>[] noticeOut=new Queue<string>[OpeningProtocol.SeatCapacity];
        private readonly Guid[] noticeEpoch=new Guid[OpeningProtocol.SeatCapacity];
        private readonly bool[] packedNotice=new bool[OpeningProtocol.SeatCapacity];
        private readonly Dictionary<int,int> proposals=new Dictionary<int,int>();
        private readonly Dictionary<int,System.Numerics.BigInteger> clashes=new Dictionary<int,System.Numerics.BigInteger>();
        private readonly Dictionary<int,int> decisions=new Dictionary<int,int>();
        private int pollRound,challenge,ending;
        private float pollTime,claimDeadline;
        private bool pendingClaim117;
        private readonly Dictionary<int,HashSet<int>> ownerReports117=new Dictionary<int,HashSet<int>>();
        private readonly HashSet<int> uncertain117=new HashSet<int>();
        internal bool ownershipPending {get{return pendingClaim117 || uncertain117.Count!=0;} set{pendingClaim117=value;}}
        internal bool Disputed(int world){return clashes.ContainsKey(world) || uncertain117.Contains(world);}
        private bool HostReportOnly117(int world){
            return me!=0 && !clashes.ContainsKey(world) && uncertain117.Contains(world) &&
                !ownerReports117.Any(row=>row.Key>1 && row.Value.Contains(world));
        }
        // A validated takeover from the host resolves its own earlier provisional
        // report. Never grant a world based on a peer's report or clear a live vote.
        private void ConfirmOwner117(int world){
            if(me==0 || clashes.ContainsKey(world) || !uncertain117.Contains(world))return;
            foreach(var row in ownerReports117)if(row.Key==0 || row.Key==1)row.Value.Remove(world);
            if(!ownerReports117.Values.Any(ids=>ids.Contains(world)))uncertain117.Remove(world);
        }
        // Only the reporting seat can clear its own report. A missing world must not
        // be inferred to be a transfer, an eviction or consent to drop the local copy.
        private void ReviewOwners117(int seat,bool homes,List<int> worlds){
            int key=seat*2+(homes?1:0);
            HashSet<int> prior;
            ownerReports117.TryGetValue(key,out prior);
            if(worlds==null || worlds.Count==0){
                if(prior==null)return;
                ownerReports117.Remove(key);
            }else{
                if(prior!=null && prior.SetEquals(worlds))return;
                ownerReports117[key]=new HashSet<int>(worlds);
                Show(Player(seat,8)+" · W"+string.Join(", W",worlds.Select(id=>id.ToString()).ToArray())+
                    " · "+LocaleGT.T("已连接，星球归属待核对，保留本地副本"));
            }
            uncertain117.Clear();
            foreach(var report in ownerReports117.Values)uncertain117.UnionWith(report);
            if(prior!=null)foreach(int id in prior)if(!Disputed(id))QueueViews(id,true);
        }
        internal RoomChat Group;
        private float lastTraffic;
        internal byte[] Positions(){return lanes.First(p=>p!=null).FlightPositions();}
        internal void Positions(int seat,byte[] data){lanes[seat].Traffic(data);Codec.CombineFleet(lanes.Where(p=>p!=null));}
        internal void Decks(int seat,byte[] cabins){
            decks[seat]=cabins;
            Mark.Flights=decks.Where(b=>b!=null).SelectMany(b=>b).ToArray();
        }
        internal void Radio(LogicBroadcaster b){
            foreach(var link in lanes)if(link!=null){
                if(b==null)link.ClockRadio();else link.RadioChanged(b);
            }
        }
        internal bool RescueAllowed(Clustercraft ship){
            var tag=ship==null?null:ship.GetComponent<FlightIdentity>();
            if(tag==null || tag.Owner!=SaveLoader.Instance.GameInfo.colonyGuid.ToString() ||
                committing!=null || LandingPending(ship) || Locked(ship))return false;
            var near=ClusterUtil.ClosestVisibleAsteroidToLocation(ship.Location);
            if(near==null)return false;
            int id=near.GetComponent<WorldContainer>().id;
            if(LocalScene(id))return true;
            if(FourCanSend(id))return true;
            return FreeColony(Mark,id) && TakeOfflineColony(id);
        }
        private void PrepareCommunity(){
            if(Mark.FourRulers==null)Mark.FourRulers=Enumerable.Range(0,Size).ToArray();
            if(Mark.FourClosed==null)Mark.FourClosed=new string[Math.Max(4,Size)];
            if(Mark.FourRulers.Length!=Size || Mark.FourRulers.Any(i=>i<0 || i>=Size) || Mark.FourClosed.Length!=Math.Max(4,Size))
                throw new IOException("改派记录损坏");
            Mark.MapGuest=me!=0;
            if(Mark.FourPending==null)Mark.FourPending=new Dictionary<int,byte[]>();
            if(Mark.FourOwners==null)Mark.FourOwners=new Dictionary<int,int>();
            RegisterReserves110();
            foreach(var row in Mark.FourOwners){
                ValidateClaim(row.Key);
                if(row.Value<0 || row.Value>=Size || (row.Value==me && !Yielded110(row.Key))!=PendingColony(Mark,row.Key) ||
                   (row.Value!=me && Components.LiveMinionIdentities.GetWorldItems(row.Key).Count>0))
                    throw new InvalidDataException("多人星球归属冲突 W"+row.Key);
            }
            for(int i=0;i<Size;i++){inbox[i]=new Queue<string>();chatOut[i]=new Queue<string>();}
        }
        private void ValidateClaim(int id){
            var body=id<0 || id>=255?null:ClusterManager.Instance.GetWorld(id);
            if(body==null || body.IsModuleInterior || Mark.FourHomes.Contains(id))
                throw new InvalidDataException("无效的新增星球 W"+id);
        }
        private void CloseCommunity(){
            ClearAssists();
            // This FourSession belongs to one loaded colony. Preserve its local transcript
            // and unsent draft across route changes, never the old link or its permissions.
            if(Group==null || manualOffline || ClosingRoom)Group=new RoomChat{Host=me==0,Link="多人",Broadcast=Broadcast};
            else Group.ResetRoute();
            foreach(var q in chatOut.Take(Size))q.Clear();
            Array.Clear(noticeOut,0,OpeningProtocol.SeatCapacity);Array.Clear(packedNotice,0,OpeningProtocol.SeatCapacity);
            Array.Clear(chatPeer,0,OpeningProtocol.SeatCapacity);Array.Clear(chatHello,0,OpeningProtocol.SeatCapacity);Array.Clear(chatTurn,0,OpeningProtocol.SeatCapacity);
            foreach(var q in inbox.Take(Size))q.Clear();
            Array.Clear(life,0,OpeningProtocol.SeatCapacity);Array.Clear(votes,0,OpeningProtocol.SeatCapacity);Array.Clear(reports,0,OpeningProtocol.SeatCapacity);
            challenge=ending=0;
            // Don't forget an unresolved dispute while switching to the peer mesh.
            // The host republishes its authoritative set on the next normal poll.
            proposals.Clear();decisions.Clear();
            rollback=surrender=armed=-1;claimDeadline=0;
            // A pending local release finishes independently of the connection.
            ownershipPending=clashes.Count!=0 || Mine().Any(id=>!Mark.FourOwners.ContainsKey(id));
            lastTraffic=0;
            Codec.CloseFleet();Codec.ClearMapRockets();
        }
        private bool Broadcast(string text){
            if(!PairProtocol.ValidMessage(text))return false;
            var others=Enumerable.Range(0,Size).Where(i=>i!=me && Online(i)).ToArray();
            int sent=0;
            foreach(int i in others)if(chatOut[i].Count<8){
                chatOut[i].Enqueue(text);sent++;
            }
            if(sent==0)return false;
            if(sent<others.Length)Tip("部分队友消息积压，仅发送给其余在线队友","Some queues are full. Sent to other online teammates.");
            if(me!=0)next=0;
            Group.Add(0,text,true);return true;
        }
        private Queue<string> Notices(int seat){
            if(noticeOut[seat]==null || noticeEpoch[seat]!=epochs[seat]){
                noticeEpoch[seat]=epochs[seat];noticeOut[seat]=new Queue<string>();
            }
            return noticeOut[seat];
        }
        private void BroadcastNotice(string message){
            if(string.IsNullOrWhiteSpace(message))return;
            int limit=PairProtocol.ChatLimit-NoticePrefix.Length;
            if(message.Length>limit){
                int cut=limit-1;
                if(char.IsHighSurrogate(message[cut-1]))cut--;
                message=message.Substring(0,cut)+"…";
            }
            if(!PairProtocol.ValidMessage(message))return;
            if(Group!=null)Group.Notify(message,me);
            string frame=NoticePrefix+message;
            for(int i=0;i<Size;i++)if(i!=me && Online(i)){
                var q=Notices(i);
                if(q.Count<8)q.Enqueue(frame);
            }
            if(me!=0)next=0;
        }
        internal string Checkpoint(string label){return Codec.FourCheckpoint(label);}
        private int LocalLife(){
            if(!CanRotate || ownershipPending)return 0;
            if(Components.LiveMinionIdentities.Count>0)return (int)ColonyStatus.Living;
            return lanes.All(p=>p==null || p.FourLife()==ColonyStatus.Empty)?(int)ColonyStatus.Empty:0;
        }
        internal bool CanEnd {get{return ending>0 && LocalLife()==(int)ColonyStatus.Empty;}}
        private void ObserveLife(){
            int local=LocalLife();
            if(me==0){
                bool empty=local==2 && Enumerable.Range(1,Size-1).All(i=>life[i]==2 &&
                    Time.realtimeSinceStartup-links[i].Contact<3);
                if(!empty){ending=challenge=0;return;}
                if(challenge==0)challenge=checked(++pollRound);
                if(Enumerable.Range(1,Size-1).All(i=>votes[i]==challenge))ending=challenge;
            }
            if(CanEnd && !GameFlowManager.Instance.IsGameOver())GameFlowManager.Instance.smi.CheckForGameOver();
        }
        private int surrender=-1,retiring=-1,armed=-1,rollback=-1;
        private int claimPage117,claimWorld117=-1,selected124=-1;
        private void DrawClaims117(SteamLobby ui,Rect area,int id,int[] seats,string[] names,bool[] enabled){
            if(claimWorld117!=id){claimWorld117=id;claimPage117=0;}
            int pages=Math.Max(1,(seats.Length+7)/8);
            claimPage117=Math.Min(claimPage117,pages-1);
            if(selected124<0)ui.Card(area);
            float x=area.x+20,y=area.y+12,w=area.width-40;
            ui.Caption(new Rect(x,y,w-(selected124<0?0:110),32),"多人占领冲突   ·   "+ColonyLabel(id),1,18);
            bool fixedOwner=Mark.FourOwners.ContainsKey(id) && !WasReserve110(Mark,id);
            ui.Caption(new Rect(x,y+33,w,56),fixedOwner?
                "该星已经登记并可能产生交割。只能保留登记所有者，避免其他交割记录失效。":
                "请选择保留哪位玩家的星球。其余玩家各自选择回档或放弃。",2,15);
            int first=claimPage117*8,count=Math.Min(seats.Length-first,8);
            int columns=Math.Max(1,Math.Min(4,count));
            float cell=(w+6)/columns;
            for(int j=0;j<count;j++){
                int n=first+j;
                if(ui.KeyButton(new Rect(x+j%columns*cell,y+92+j/columns*46,cell-6,40),
                    "保留 "+names[n],enabled[n],true))decisions[id]=seats[n];
            }
            if(pages<=1)return;
            if(ui.KeyButton(new Rect(x,y+185,82,32),"<",claimPage117>0))claimPage117--;
            if(ui.KeyButton(new Rect(x+w-82,y+185,82,32),">",claimPage117+1<pages))claimPage117++;
            ui.Caption(new Rect(x+w/2-28,y+185,68,32),(claimPage117+1)+" / "+pages);
        }
        internal bool ConflictDialog(SteamLobby ui,Rect area){
            if(instance==Guid.Empty || clashes.Count==0)return false;
            var visible=clashes.Keys.Where(k=>me==0 || (clashes[k]&(System.Numerics.BigInteger.One<<me))!=0)
                .OrderBy(k=>decisions.ContainsKey(k) && decisions[k]!=me && OwnCopy110(k)?0:
                    me==0 && !decisions.ContainsKey(k)?1:2).ThenBy(k=>k).ToArray();
            if(visible.Length==0)return false;
            if(visible.Length==1)selected124=-1;
            else if(!visible.Contains(selected124))selected124=visible[0];
            int id=visible[0],winner;var mask=clashes[id];
            if(visible.Length>1){
                ui.Card(area);
                int index=Array.IndexOf(visible,selected124);
                if(index>=0)id=visible[index];
                if(ui.KeyButton(new Rect(area.x+area.width-122,area.y+10,106,32),"W"+id+"  > ",true)){
                    selected124=visible[(Math.Max(index,0)+1)%visible.Length];armed=-1;return true;
                }
                mask=clashes[id];
            }
            if(me!=0 && (mask&(System.Numerics.BigInteger.One<<me))==0)return false;
            bool decided=decisions.TryGetValue(id,out winner);
            if(!decided && me==0){
                int old;
                bool fixedOwner=Mark.FourOwners.TryGetValue(id,out old) && !WasReserve110(Mark,id);
                var candidates=Enumerable.Range(0,Size).Where(i=>(mask&(System.Numerics.BigInteger.One<<i))!=0 &&
                    (!fixedOwner || i==old)).ToArray();
                DrawClaims117(ui,area,id,candidates,candidates.Select(i=>Player(i,6)).ToArray(),
                    candidates.Select(i=>fixedOwner || Online(i)).ToArray());
                return true;
            }
            if(visible.Length==1)ui.Card(area);
            float x=area.x+20,y=area.y+16,w=area.width-40;
            ui.Caption(new Rect(x,y,w-(visible.Length==1?0:110),34),"多人占领冲突   ·   "+ColonyLabel(id),1,18);
            if(!decided){
                ui.Caption(new Rect(x,y+39,w,75),"等待房主核对双方的存档和归属。",2,15);
            }else if(winner!=me && OwnCopy110(id)){
                ui.Caption(new Rect(x,y+37,w,90),"归属 "+Player(winner)+"。放弃将清退这里的人员、停靠火箭及库存，其他星球保留。回档将重读本机占领前进度。",2,15);
                if(ui.KeyButton(new Rect(x,y+146,220,42),"读取占领前档",Mark.ColonyBackups!=null && Mark.ColonyBackups.ContainsKey(id)))rollback=id;
                if(ui.KeyButton(new Rect(x+232,y+146,240,42),armed==id?"确认清退并订阅":"放弃此星球",true,true)){
                    if(armed==id)surrender=id;else armed=id;
                }
            }else ui.Caption(new Rect(x,y+55,w,76),"保留 "+Player(winner)+" 的进度。等待其他占领者完成选择。",0,16);
            return true;
        }
        private readonly Dictionary<int,float> claimRetry124=new Dictionary<int,float>();
        private void ConflictTick(){
            foreach(int world in clashes.Keys.OrderBy(k=>k).ToArray()){
                int choice;
                if(!decisions.TryGetValue(world,out choice))continue;
                bool requested=rollback==world || surrender==world;
                float retry;
                if(!requested && claimRetry124.TryGetValue(world,out retry) && Time.realtimeSinceStartup<retry)continue;
                try{Resolve124(world,choice);claimRetry124.Remove(world);}
                catch(Exception ex){
                    claimRetry124[world]=Time.realtimeSinceStartup+10;
                    RetryNotice121("claim W"+world,ex);
                }
                if(requested || retiring>=0 || damaged || instance==Guid.Empty)return;
            }
        }
        private void Resolve124(int id,int winner){
            if(rollback==id && winner!=me && OwnCopy110(id)){
                string path;rollback=-1;
                if(Mark.ColonyBackups==null || !Mark.ColonyBackups.TryGetValue(id,out path) || !File.Exists(path) ||
                    !Path.GetFileName(path).StartsWith("Galaxy-Four-Before-W"+id+"-",StringComparison.Ordinal)){
                    Show("占领前安全档不可用，请在原版读档页核对");return;
                }
                EndFour();LoadingOverlay.Load(()=>LoadScreen.DoLoad(path));return;
            }
            if(surrender==id && winner!=me && OwnCopy110(id)){
                if(Mark.FourOwners.ContainsKey(id) && !WasReserve110(Mark,id))throw new IOException("已登记的星球不能清退");
                surrender=armed=-1;
                StartRelease124(id,winner);
                return;
            }
            if(me!=0)return;
            for(int i=0;i<Size;i++){
                if((clashes[id]&(System.Numerics.BigInteger.One<<i))==0)continue;
                // A registered winner is already durable. Only the challenger must
                // be present to give up its local copy. Never evict an absent owner.
                if(WasReserve110(Mark,id) && i==Incumbent110(id)){
                    if(i!=winner && !Released110(i,id,winner))return;
                    continue;
                }
                int registered;
                if(i==winner && Mark.FourOwners.TryGetValue(id,out registered) && registered==i)continue;
                int[] ids=i==me?Mine():reports[i];
                if(ids==null || !Online(i) || ids.Contains(id)!=(i==winner))return;
            }
            if(WasReserve110(Mark,id) && Incumbent110(id)>=0){
                if(Incumbent110(id)!=winner)SettleReserve110(id,winner);
                proposals.Remove(id);
            }else if(!Mark.FourOwners.ContainsKey(id))proposals[id]=winner;
            clashes.Remove(id);decisions.Remove(id);
            ownershipPending=clashes.Count>0 || proposals.Count>0;
            if(!Disputed(id))QueueViews(id,true);
        }
        private int[] Mine(){return Mark.OfflineClaims??new int[0];}
        private void Plan(int seat,int[] ids){
            if(ids.Length>byte.MaxValue || ids.Distinct().Count()!=ids.Length)throw new InvalidDataException("星球数量或编号异常");
            foreach(int id in ids){
                if(id<0){
                    int w=~id&255;
                    if(!WasReserve110(Mark,w) || (~id>>8)>=Size)throw new InvalidDataException("Invalid reserve release");
                    continue;
                }
                if(ChallengedHome110(id)){
                    int incumbent=Incumbent110(id);
                    if(incumbent!=seat){
                        clashes[id]=(System.Numerics.BigInteger.One<<incumbent)|(System.Numerics.BigInteger.One<<seat)|(clashes.ContainsKey(id)?clashes[id]:0);
                        ownershipPending=true;
                    }
                    continue;
                }
                ValidateClaim(id);
                int owner;
                if(!Mark.FourOwners.TryGetValue(id,out owner) && !proposals.TryGetValue(id,out owner)){
                    if(proposals.Count==0)claimDeadline=Time.realtimeSinceStartup+Lease;
                    proposals[id]=seat;ownershipPending=true;continue;
                }
                if(owner!=seat){
                    clashes[id]=(System.Numerics.BigInteger.One<<owner)|(System.Numerics.BigInteger.One<<seat)|(clashes.ContainsKey(id)?clashes[id]:0);
                    ownershipPending=true;
                }
            }
            List<int> missing=null;
            foreach(var x in Mark.FourOwners)if(x.Value==seat && !ids.Contains(x.Key) &&
                !(WasReserve110(Mark,x.Key) && ids.Any(n=>n<0 && (~n&255)==x.Key))){
                if(missing==null)missing=new List<int>();
                missing.Add(x.Key);
            }
            ReviewOwners117(seat,false,missing);
            reports[seat]=ids;
        }
        // Metadata only. Never use this rollback for an actual transfer or a detached colony.
        private void CommitOwners122(string label,System.Action update){
            var owners=Mark.FourOwners;var rulers=Mark.FourRulers;
            var claims=Mark.OfflineClaims;var peers=Mark.PeerClaims;
            var reserves=Mark.ReserveIds;var history=Mark.ReserveHistory110;var pairs=Mark.FourWarpPairs;
            var yield=Mark.Yield110;var lineage=Mark.FourHistory;
            try{
                if(yield!=null)Mark.Yield110=new Dictionary<int,int>(yield);
                update();
                Checkpoint(label);
            }catch{
                Mark.FourOwners=owners;Mark.FourRulers=rulers;Mark.OfflineClaims=claims;Mark.PeerClaims=peers;
                Mark.ReserveIds=reserves;Mark.ReserveHistory110=history;Mark.FourWarpPairs=pairs;
                Mark.Yield110=yield;Mark.FourHistory=lineage;
                RefreshSubscriptions();throw;
            }
        }
        private void InstallOwners(Dictionary<int,int> owners,bool persist=false){
            foreach(var row in owners){
                int original124;if(clashes.ContainsKey(row.Key) && Mark.FourOwners.TryGetValue(row.Key,out original124) && original124==row.Value)continue;
                ValidateClaim(row.Key);
                int old;
                if(row.Value<0 || row.Value>=Size || (Mark.FourOwners.TryGetValue(row.Key,out old) && old!=row.Value && (me==0 || old==me || row.Value==me && !WasReserve110(Mark,row.Key))) ||
                   (row.Value==me)!=PendingColony(Mark,row.Key))
                    throw new InvalidDataException("W"+row.Key+" 归属不一致，停止订阅");
            }
            var added=owners.Where(x=>x.Value!=me && (!Mark.FourOwners.ContainsKey(x.Key) || Mark.FourOwners[x.Key]!=x.Value)).ToArray();
            System.Action update=()=>{
                Mark.FourOwners=owners;
                RegisterReserves110();EndChallenge110();
                Mark.PeerClaims=owners.Where(x=>x.Value!=me).Select(x=>x.Key).ToArray();
                RefreshSubscriptions();
            };
            if(persist)CommitOwners122("Ownership",update);else update();
            if(persist){foreach(int id in owners.Keys)proposals.Remove(id);ownershipPending=clashes.Count!=0 || proposals.Count!=0;}
            foreach(var claim in added)QueueViews(claim.Key,true);
        }
        private void CommunityTick(){
            if(instance==Guid.Empty)return;
            if(clashes.Count>0)ConflictTick();
            if(retiring>=0 || damaged || instance==Guid.Empty)return;
            if(Group.Online && Time.realtimeSinceStartup>=lastTraffic){
                lastTraffic=Time.realtimeSinceStartup+1;
                if(Time.realtimeSinceStartup>=resumeAux[3])try{Codec.TouchTraffic();}catch(Exception fault){DelayAux(3,"TouchTraffic",fault);}
            }
            Mark.FilmSent|=Mark.FilmLocal&3;
            if(Mark.LocalStories!=null)foreach(var row in Mark.LocalStories)
                if(SeatOf(Mark,row.Key)==me && !clashes.ContainsKey(row.Key) &&
                   (Mark.PublicStories==null || !Mark.PublicStories.ContainsKey(row.Key) || Mark.PublicStories[row.Key]!=row.Value))
                    Codec.FourStory(row.Key,row.Value);
            if(me==0){
                Plan(me,ReportClaims110());
                // A provisional report is not a grant. If its seat leaves before
                // registration, its next handshake will submit its claim again.
                if(proposals.Count>0 && Time.realtimeSinceStartup>=claimDeadline){
                    foreach(var row in proposals.ToArray()){
                        if(clashes.ContainsKey(row.Key) || row.Value==me)continue;
                        var ids=reports[row.Value];
                        if(!Online(row.Value) || ids==null || !ids.Contains(row.Key))proposals.Remove(row.Key);
                    }
                    ownershipPending=proposals.Count!=0 || clashes.Count!=0;
                }
                // Collect the other seats' offline reports before finalising an unclaimed
                // world. A prior durable grant may already have resulted in cargo.
                if(proposals.Count>0 &&
                   Enumerable.Range(1,Size-1).All(i=>reports[i]!=null || (!Online(i) && Time.realtimeSinceStartup>=claimDeadline))){
                    var next=new Dictionary<int,int>(Mark.FourOwners);
                    foreach(var row in proposals)if(!Disputed(row.Key) && (row.Value==me ||
                        Online(row.Value) && reports[row.Value]!=null && reports[row.Value].Contains(row.Key)))
                        next.Add(row.Key,row.Value);
                    if(next.Count>Mark.FourOwners.Count){InstallOwners(next,true);Refresh();}
                }
            }
            PublicTick();ObserveLife();
        }
        private void WriteCommunity(BinaryWriter w,int to){
            lanes[to].WritePublic(w);
            if(me==0){
                w.Write(challenge);w.Write(ending);
                w.Write(Mark.FourOwners.Count);
                foreach(var e in Mark.FourOwners){w.Write(e.Key);w.Write(e.Value);}
                w.Write(clashes.Count);
                foreach(var e in clashes){w.Write(e.Key);if(Size<=30)w.Write((int)e.Value);else w.Write(e.Value.ToString());w.Write(decisions.ContainsKey(e.Key)?decisions[e.Key]:-1);}
            }else{
                int local=LocalLife();w.Write(local);w.Write(local==2?challenge:0);
                w.Write(Group.Current);
                var mine=ReportClaims110();w.Write(mine.Length);foreach(int id in mine)w.Write(id);
            }
        }
        private void ReadCommunity(BinaryReader r,int from){
            Group.Last=Time.realtimeSinceStartup;lanes[from].ReadPublic(r);
            if(me==0){
                life[from]=r.ReadInt32();votes[from]=r.ReadInt32();
                int latency=r.ReadInt32();
                if(life[from]<0 || life[from]>2)throw new InvalidDataException("席位状态异常");
                if(latency<0 || latency>15000)RoomChat.WarnInvalid();
                else if(latency>0){Group.Sample(latency);ObserveDelay(from,latency);}
                int count=r.ReadInt32();if(count<0 || count>byte.MaxValue)throw new InvalidDataException("占领记录过多");
                var ids=new int[count];for(int i=0;i<count;i++)ids[i]=r.ReadInt32();
                if(links[from].offered114==Guid.Empty)Plan(from,ids);
            }else{
                int rtt=Math.Min(15000,Math.Max(1,(int)((Group.Last-pollTime)*1000)));Group.Sample(rtt);ObserveDelay(from,rtt);
                challenge=r.ReadInt32();ending=r.ReadInt32();
                if(ending!=0 && ending!=challenge)throw new InvalidDataException("失败确认次序异常");
                var next=new Dictionary<int,int>();
                int n=r.ReadInt32();if(n<0 || n>255)throw new InvalidDataException("归属表异常");
                for(int i=0;i<n;i++)next.Add(r.ReadInt32(),r.ReadInt32());
                n=r.ReadInt32();if(n<0 || n>255)throw new InvalidDataException("占领冲突记录异常");
                var previous=clashes.Count==0?null:clashes.Keys.ToArray();
                var incomingClaims=new Dictionary<int,System.Numerics.BigInteger>();
                var incomingChoices=new Dictionary<int,int>();
                for(int i=0;i<n;i++){
                    int id=r.ReadInt32();var mask=Size<=30?r.ReadInt32():System.Numerics.BigInteger.Parse(r.ReadString());int winner=r.ReadInt32();if(!ChallengedHome110(id))ValidateClaim(id);
                    if(mask<1 || mask>=(System.Numerics.BigInteger.One<<Size) || winner>=Size || winner< -1 || (winner>=0 && (mask&(System.Numerics.BigInteger.One<<winner))==0))throw new InvalidDataException("无效的占领裁决");
                    incomingClaims.Add(id,mask);if(winner>=0)incomingChoices.Add(id,winner);
                }
                foreach(int id in new[]{armed,surrender,rollback}){
                    if(id<0)continue;
                    int oldChoice,newChoice;
                    if(!incomingChoices.TryGetValue(id,out newChoice) || !decisions.TryGetValue(id,out oldChoice) ||
                       oldChoice!=newChoice || (incomingClaims[id]&(System.Numerics.BigInteger.One<<me))==0){
                        if(id==armed)armed=-1;
                        if(id==surrender)surrender=-1;
                        if(id==rollback)rollback=-1;
                    }
                }
                clashes.Clear();decisions.Clear();
                foreach(var entry in incomingClaims)clashes.Add(entry.Key,entry.Value);
                foreach(var entry in incomingChoices)decisions.Add(entry.Key,entry.Value);
                if(retiring>=0)return;
                ownershipPending=n>0 || Mine().Any(id=>!next.ContainsKey(id));
                {
                    foreach(int key in clashes.Keys){
                        int existing;
                        if(Mark.FourOwners.TryGetValue(key,out existing))next[key]=existing;else next.Remove(key);
                    }
                    List<int> unresolved=null;
                    foreach(var row in next.ToArray()){
                        if(clashes.ContainsKey(row.Key))continue;
                        if(current114!=null && !applied114 && row.Key==current114.World){int keep;if(Mark.FourOwners.TryGetValue(row.Key,out keep))next[row.Key]=keep;else next.Remove(row.Key);continue;}
                        ValidateClaim(row.Key);
                        if(row.Value<0 || row.Value>=Size)throw new InvalidDataException("归属表异常");
                        int old;
                        bool known=Mark.FourOwners.TryGetValue(row.Key,out old);
                        if((row.Value==me)==PendingColony(Mark,row.Key) && (!known || old==row.Value ||
                            old!=me && (row.Value!=me || WasReserve110(Mark,row.Key))))continue;
                        if(unresolved==null)unresolved=new List<int>();
                        unresolved.Add(row.Key);
                        if(known)next[row.Key]=old;else next.Remove(row.Key);
                    }
                    foreach(var row in Mark.FourOwners)if(!next.ContainsKey(row.Key)){
                        if(unresolved==null)unresolved=new List<int>();
                        unresolved.Add(row.Key);next.Add(row.Key,row.Value);
                    }
                    ReviewOwners117(0,false,unresolved);
                    if(next.Count!=Mark.FourOwners.Count || Mark.FourOwners.Any(x=>next[x.Key]!=x.Value)){InstallOwners(next);Refresh();}
                }
                if(previous!=null)foreach(int id in previous)if(!Disputed(id))QueueViews(id,true);
            }
        }
        // A negotiated text-only frame may occupy one peer poll, never two in a row.
        // The normal lane starts with a view section length <= 12288. This reserved
        // value cannot be a view, a receipt or a valid freight acknowledgement.
        private const int ChatMagic=0x5447ffff;
        private void ReadText(int from,string text){
            if(from<0 || from>=Size || from==me || text.Length>PairProtocol.ChatLimit){RoomChat.WarnInvalid();return;}
            bool notice=text.StartsWith(NoticePrefix,StringComparison.Ordinal);
            if(notice)text=text.Substring(NoticePrefix.Length);
            if(!PairProtocol.ValidMessage(text)){RoomChat.WarnInvalid();return;}
            // The sender is the authenticated lane, never a seat supplied in the text.
            if(notice){Group.Notify(text,from);return;}
            var line=Group.Add(0,text,false);line.Seat=Player(from);line.PlayerIndex=from;
        }
        // PeerPacket only. Legacy readers use ReadBoolean (any nonzero value
        // means ready). Never advertise a capability in an unconfirmed view.
        // This second path works even if neither side can encode a ledger.
        private const byte ReadyWithChat=3;
        private static byte PeerReady(bool ready){return ready?ReadyWithChat:(byte)0;}
        private bool ReadPeerReady(int from,byte flags){
            if(flags==ReadyWithChat && peersOnly && from>0)chatPeer[from]=epochs[from];
            return flags==1 || flags==ReadyWithChat;
        }
        internal byte[] DirectChat(int to,bool held){
            packedChat[to]=packedNotice[to]=false;
            if(chatTurn[to]){chatTurn[to]=false;return null;}
            if(!peersOnly || to==0 || chatPeer[to]==Guid.Empty || chatPeer[to]!=epochs[to])return null;
            // The other end can advertise first even when our encoder is held.
            // Return a text-channel acknowledgement with no freight payload.
            if(held && chatHello[to]!=epochs[to]){
                chatHello[to]=epochs[to];return BitConverter.GetBytes(ChatMagic);
            }
            var queue=chatOut[to].Count>0?chatOut[to]:Notices(to);
            if(queue.Count==0)return null;
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write(ChatMagic);w.Write(queue.Peek());
                var payload=s.ToArray();queue.Dequeue();
                chatTurn[to]=true;links[to].Priority=true;return payload;
            }
        }
        internal bool ReadDirectChat(int from,byte[] data){
            if(!peersOnly || from==0 || data==null || data.Length<4 || BitConverter.ToInt32(data,0)!=ChatMagic)return false;
            try{
                if(data.Length==4){chatPeer[from]=epochs[from];return true;}
                if(data.Length>PairProtocol.ChatLimit*3+9)throw new InvalidDataException();
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    r.ReadInt32();string text=r.ReadString();
                    if(r.BaseStream.Position!=data.Length)throw new InvalidDataException();
                    ReadText(from,text);
                }
            }catch(IOException){RoomChat.WarnInvalid();}
             catch(FormatException){RoomChat.WarnInvalid();}
             catch(InvalidDataException){RoomChat.WarnInvalid();}
            return true;
        }
        internal void CommitChat(int to){
            if(peersOnly)chatHello[to]=epochs[to];
            if(packedChat[to]){packedChat[to]=false;chatOut[to].Dequeue();}
            if(packedNotice[to]){packedNotice[to]=false;noticeOut[to].Dequeue();}
        }
        internal void AddGroup(BinaryWriter w,int to){
            var notices=Notices(to);
            bool viaGroup=!peersOnly || chatPeer[to]!=epochs[to];
            if(inbox[to].Count>0 || chatOut[to].Count>0 || notices.Count>0)links[to].Priority=true;
            if(peersOnly && chatHello[to]!=epochs[to]){
                w.Write(ChatHello);
            }else if(chatOut[to].Count>0 && viaGroup){
                w.Write(chatOut[to].Peek());packedChat[to]=true;
            }else if(inbox[to].Count>0)w.Write(inbox[to].Dequeue());
            else if(viaGroup && notices.Count>0){
                w.Write(notices.Peek());packedNotice[to]=true;
            }else w.Write(team[to].Send(Mark,epochs[to],2048));
            w.Write(Mark.FilmLocal&(StayMovie|ArtifactMovie));
            var rows=Mark.LocalStories;
            var ids=Published(Mark,me).Where(id=>rows!=null && rows.ContainsKey(id)).ToArray();
            w.Write(ids.Length);
            foreach(int id in ids){w.Write(id);w.Write(rows[id]);}
        }
        internal void ReadGroup(BinaryReader r,int from){
            string text=r.ReadString();
            if(text.Length>0){
                if(text==ChatHello && peersOnly)chatPeer[from]=epochs[from];
                else if(text.StartsWith(AssistPrefix,StringComparison.Ordinal))ReceiveAssist(from,text);
                else if(text.StartsWith(TeamPrefix,StringComparison.Ordinal))team[from].Read(Mark,text);
                else ReadText(from,text);
            }
            int films=r.ReadInt32();if((films&~3)!=0)throw new InvalidDataException("未知剧情");
            Mark.FilmReceived|=films;
            int n=r.ReadInt32();if(n<0 || n>255)throw new InvalidDataException("剧情表异常");
            for(int i=0;i<n;i++){
                int id=r.ReadInt32(),flags=r.ReadInt32();
                if(clashes.ContainsKey(id))continue;
                if(SeatOf(Mark,id)!=from)throw new InvalidDataException("剧情归属冲突");
                Codec.FourStory(id,flags);
            }
        }
    }
 }
}
