using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Start-world ids remain the immutable identities of the two saves.
        private static bool IsOriginalPeer(SubscribedPlanet m,int id){
            return id==m.Planet || (m.Relinquished!=null && Array.IndexOf(m.Relinquished,id)>=0) || (m.PeerClaims!=null && Array.IndexOf(m.PeerClaims,id)>=0);
        }
        private static bool Reassigned(SubscribedPlanet m,int id){
            return m!=null && m.Flipped!=null && Array.IndexOf(m.Flipped,id)>=0;
        }
        // Large native saves and compression run synchronously on the game thread.
        // Only an active authenticated handoff gets a longer response window.
        internal const int OwnerWaitSeconds=90;
        internal static bool OwnerBusy{get{return pair!=null && pair.Moving;}}
        internal static void DrawAuthority(){if(pair!=null)pair.AuthorityPanel();}
        [HarmonyPatch(typeof(SpeedControlScreen),"Unpause")]
        private static class HoldOwnershipPause
        {
            private static bool Prefix(int ___pauseCount){
                return ___pauseCount>1 || (!Assigning && (pair==null || !pair.Moving) && (committing==null || !committing.Moving));
            }
        }
        private sealed partial class PairRoom
        {
            private const int MoveLimit=OwnerStream.PackedLimit;
            private sealed class Move
            {
                internal Guid Id,Before,Ship;
                internal int World,Offset;
                internal bool FromHost,Accepted,Importing,Written,Started,Confirmed,Reject,Resuming;
                internal byte[] Body,Hash;
                internal byte Block;
                internal string Key {get{return World+"|"+Ship+"|"+(FromHost?"H":"G");}}
            }
            private Move desired,move;
            private float desiredUntil,holdUntil;
            private bool peerReady;
            private string authorityNote;
            private Vector2 ownerScroll;
            private string armed;
            private float armUntil;
            internal bool Moving {get{return move!=null;}}
            private Guid AuthorityId {get{return string.IsNullOrEmpty(replica.Authority)?Guid.Empty:Guid.Parse(replica.Authority);}}
            private bool Sender {get{return fourLane?giving:binding.Host==move.FromHost;}}
            private bool PeerHasPlanet(){
                return !Reassigned(replica,RemoteWorld) || (replica.Flipped??new int[0]).Any(id=>!IsOriginalPeer(replica,id)) ||
                    (replica.PeerClaims??new int[0]).Any(id=>!Reassigned(replica,id));
            }
            private bool Movable(){
                return CanPoint() && pointStage==0 && encoding==null && outgoing==null && round.Count==0 &&
                    receivedBytes==0 && !receiverBusy && !ownershipDirty && !replica.ImpactPlaying && replica.StoryPlaying==0 &&
                    Time.realtimeSinceStartup-lastContact<5 && Game.Instance.CanSave();
            }
            private bool RequestOwner(int world,Guid ship,bool fromHost){
                if(!binding.Host || move!=null || desired!=null || durable==null || !OnlineDock())return false;
                var request=new Move{Id=Guid.NewGuid(),World=world,Ship=ship,FromHost=fromHost,Before=AuthorityId};
                if(!AllowedMove(request)){
                    authorityNote=request.Block!=0?BlockReason(request.Block):"归属或状态变化，请刷新后重试";
                    return false;
                }
                if(!SpeedControlScreen.Instance.IsPaused){authorityNote="请双方先暂停游戏";return false;}
                desired=request;desiredUntil=Time.realtimeSinceStartup+30;
                authorityNote="等待双方暂停并完成当前订阅或交割";
                return true;
            }
            private static string BlockReason(byte code){
                switch(code){
                    case 0:return "双方暂停，等待订阅和交割完成后再试";
                    case 1:return "接收方需要一座可用的空闲火箭平台";
                    case 2:return "该星球仍有在途载具，请先完成航程或移交在轨火箭";
                    case 3:return "小动物衍变器正在捕捉，请待动物入仓后再交接";
                    default:throw new InvalidDataException("未知归属拒绝原因");
                }
            }
            private bool AllowedMove(Move m){
                if(m.Id==Guid.Empty || m.Before!=AuthorityId)return false;
                bool local=fourLane?giving:m.FromHost==binding.Host;
                if(m.Ship!=Guid.Empty){
                    if(m.World!=-1)return false;
                    if(local)return PublishedShips().Any(c=>ObservationId(c)==m.Ship && ShipAvailable(c));
                    if(SparePad()==null){m.Block=1;return false;}
                    Contact other;
                    return fleet.TryGetValue(m.Ship,out other) && other.State==Clustercraft.CraftStatus.InFlight && other.Cabin && !other.Travel && !other.Drilling;
                }
                if(m.World<0 || m.World>=byte.MaxValue)return false;
                if(local && Components.Clustercrafts.Items.Any(c=>c!=null && c.Status!=Clustercraft.CraftStatus.Grounded &&
                    c.GetComponent<FlightIdentity>()!=null && c.GetComponent<FlightIdentity>().Source==m.World)){
                    m.Block=2;return false;
                }
                var world=ClusterManager.Instance.GetWorld(m.World);
                if(local && world!=null){
                    foreach(var machine in Components.BuildingCompletes.GetWorldItems(m.World)){
                        if(machine==null || machine.Def.PrefabID!="GravitasCreatureManipulator")continue;
                        var state=machine.gameObject.GetSMI<GravitasCreatureManipulator.Instance>();
                        if(state!=null && state.sm.creatureTarget.Get(state)!=null && !state.IsCritterStored){
                            m.Block=3;return false;
                        }
                    }
                }
                return world!=null && !world.IsModuleInterior && (local?LocalPlanet(m.World):PeerDestination(m.World)) &&
                    (local || Components.LiveMinionIdentities.GetWorldItems(m.World).Count==0);
            }
            private bool ShipAvailable(Clustercraft c){
                return c.ModuleInterface.GetInteriorWorld()!=null && !MiningLock(c) &&
                    c.Status==Clustercraft.CraftStatus.InFlight && !c.IsFlightInProgress();
            }
            private void OwnerRow(ref float y,string title,int world,Guid ship,bool hostOwner,bool enabled){
                var m=new Move{World=world,Ship=ship,FromHost=hostOwner};
                SteamLobby.Instance.Caption(new Rect(4,y,245,30),title);
                SteamLobby.Instance.Caption(new Rect(255,y,67,30),hostOwner?"房主":"好友");
                bool confirm=armed==m.Key && Time.realtimeSinceStartup<armUntil;
                if(binding.Host && enabled && move==null && desired==null){
                    if(SteamLobby.Instance.KeyButton(new Rect(326,y,150,29),confirm?"再次点击确认":hostOwner?"交给好友":"交给房主")){
                        if(confirm){
                            armed=null;
                            if(!RequestOwner(world,ship,hostOwner) && authorityNote==null)authorityNote="归属或状态变化，请刷新后重试";
                        }else{
                            armed=m.Key;armUntil=Time.realtimeSinceStartup+8;
                            authorityNote="移交实际模拟权、人员和物资。先暂停，8 秒内再次点击确认。";
                        }
                    }
                }else SteamLobby.Instance.Caption(new Rect(326,y,150,30),move!=null && move.World==world && move.Ship==ship?"正在移交":!binding.Host?"仅房主可改派":!enabled?"随星球或停轨交接":"请稍候");
                y+=35;
            }
            internal void AuthorityPanel(){
                SteamLobby.Instance.Caption(new Rect(18,100,508,40),binding.Host?"双方暂停后可改派。火箭连同舱室、乘员及库存一起移交。":"房主负责分配。交接时请暂停，完成后再继续游戏。");
                SteamLobby.Instance.Caption(new Rect(22,142,245,29),"星球 / 太空舱");
                SteamLobby.Instance.Caption(new Rect(273,142,78,29),"当前归属");
                SteamLobby.Instance.Caption(new Rect(344,142,150,29),"分配操作");
                var worlds=ClusterManager.Instance.WorldContainers.Where(w=>w!=null && !w.IsModuleInterior &&
                    (LocalPlanet(w.id)||PeerDestination(w.id))).OrderBy(w=>w.id).ToArray();
                var ships=PublishedShips().Where(c=>c.ModuleInterface.GetInteriorWorld()!=null).ToArray();
                var remote=fleet.Values.Where(c=>c.Cabin).ToArray();
                ownerScroll=GUI.BeginScrollView(new Rect(18,170,505,243),ownerScroll,new Rect(0,0,481,35*(worlds.Length+ships.Length+remote.Length)));
                float y=0;
                foreach(var w in worlds){
                    bool mine=LocalPlanet(w.id);
                    string title=mine || w.id==RemoteWorld || ChartVisible(w)?Plain(w.GetComponent<ClusterGridEntity>().Name):"未探索";
                    OwnerRow(ref y,"W"+w.id+"   "+title,w.id,Guid.Empty,mine==binding.Host,true);
                }
                foreach(var s in ships)OwnerRow(ref y,"舱室   "+Plain(s.Name),-1,ObservationId(s),binding.Host,ShipAvailable(s));
                foreach(var s in remote)OwnerRow(ref y,"舱室   "+(ClusterGrid.Instance.IsCellVisible(s.At)?Plain(s.Name):"未探索"),-1,s.Id,!binding.Host,s.State==Clustercraft.CraftStatus.InFlight && !s.Travel&&!s.Drilling);
                GUI.EndScrollView();
                SteamLobby.Instance.Caption(new Rect(18,423,508,67),move!=null?
                    (Sender?"交出方":"接收方")+"  ·  "+(move.Importing?"恢复人员和物资":move.Body!=null && move.Offset<move.Body.Length?
                    "传输 "+(100L*move.Offset/move.Body.Length)+"%   "+(move.Offset/1048576f).ToString("0.0")+" / "+(move.Body.Length/1048576f).ToString("0.0")+" MiB":
                    move.Written?"已保存，等待对方":"正在交接，请勿退出"):
                    authorityNote??"停靠的火箭随星球交接。在轨火箭可单独移交，接收方需有空闲平台。");
            }
            private void FinishMove(string message){
                authorityNote=message;Show(message);move=null;desired=null;
                if(server!=null)server.ReplyWaitMs=15000;
                forcePublication=true;Schedule();OwnerSort.Revision++;
            }
            private void RecordIntent(Move m){
                string file=journal+".owner";
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string tmp=file+"."+m.Id.ToString("N");
                File.WriteAllLines(tmp,new[]{binding.Binding.ToString(),CurrentBranch().ToString(),head,m.Before.ToString(),m.Id.ToString(),m.Key});
                using(var f=new FileStream(tmp,FileMode.Open,FileAccess.ReadWrite,FileShare.None))f.Flush(true);
                if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
            }
            private void RestoreMove(Guid other){
                // Only a locally recorded, precisely matching receiver intent may
                // adopt the immediate successor. A sender only replays saved bytes.
                string key;Guid id,prior;bool source;
                if(replica.Handoff!=null && replica.PreviousAuthority==other.ToString()){
                    id=AuthorityId;prior=other;source=true;key=replica.Assignment;
                }else{
                    if(!File.Exists(journal+".owner"))throw new InvalidDataException("缺少本机归属交接记录，请恢复交接确认档");
                    var lines=File.ReadAllLines(journal+".owner");
                    if(lines.Length!=6 || lines[0]!=binding.Binding.ToString() || lines[1]!=CurrentBranch().ToString() ||
                        lines[2]!=head || lines[3]!=AuthorityId.ToString() || lines[4]!=other.ToString())
                        throw new InvalidDataException("归属存档分叉，请恢复双方对应的交接档");
                    id=other;prior=AuthorityId;source=false;key=lines[5];
                }
                var parts=key.Split('|');
                var m=new Move{Id=id,Before=prior,World=int.Parse(parts[0]),Ship=Guid.Parse(parts[1]),FromHost=parts[2]=="H",
                    Accepted=true,Started=source,Written=source,Resuming=true};
                if(id==Guid.Empty || id==prior || m.Key!=key || source!=(m.FromHost==binding.Host) ||
                    (m.World>=0 && !PeerDestination(m.World)))
                    throw new InvalidDataException("归属恢复方向不匹配");
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                if(source){m.Body=replica.Handoff;m.Hash=HashPlanet(m.Body);}
                else SaveTransfer("ResumeOwner",m.Id);
                move=m;if(server!=null)server.ReplyWaitMs=OwnerWaitSeconds*1000;
                Debug.Log("[Galaxy Owner] resume "+id+" source="+source);
            }
            private void BeginMove(Move value){
                move=value;desired=null;
                if(server!=null)server.ReplyWaitMs=OwnerWaitSeconds*1000;
                SaveTransfer("BeforeOwner",move.Id);
                RecordIntent(move);
                Debug.Log("[Galaxy Owner] prepare "+move.Id+" "+move.Key);
            }
            // A dedicated frame takes the place of a normal poll. Subscription
            // cursors cannot advance while the old publication source retires.
            private bool WriteMove(PairPacket p){
                if(replica==null || durable==null)return false;
                p.Authority=AuthorityId;
                if(p.Turn==1){
                    if(localSafety==null)localSafety=LocalSafety();
                    p.Safety=LocalOffer().Write();
                    p.Handover=new byte[]{7};return true;
                }
                p.OwnerReady=binding.Host?desired!=null:move==null && Movable();
                if(desired!=null){
                    if(Time.realtimeSinceStartup>desiredUntil || !AllowedMove(desired)){
                        desired=null;authorityNote="未能交接，请双方暂停并检查载具状态";
                    }else if(peerReady && Movable())BeginMove(desired);
                }
                if(move==null)return false;
                p.Authority=move.Before;
                using(var buffer=new MemoryStream())
                using(var w=new BinaryWriter(buffer)){
                    int phase=move.Reject?6:!move.Accepted?(binding.Host?1:2):move.Written && !Sender?5:
                        Sender && move.Written && move.Offset<move.Body.Length?3:4;
                    w.Write((byte)phase);w.Write(move.Id.ToByteArray());w.Write(move.World);
                    w.Write(move.Ship.ToByteArray());w.Write(move.FromHost);
                    if(phase==6)w.Write(move.Block);
                    if(phase==3){
                        w.Write(move.Body.Length);w.Write(move.Offset);w.Write(move.Hash);
                        int count=Math.Min(PairProtocol.TransferSlice,move.Body.Length-move.Offset);
                        p.Publication=new byte[count];Buffer.BlockCopy(move.Body,move.Offset,p.Publication,0,count);
                        move.Offset+=count;
                    }
                    p.Handover=buffer.ToArray();
                    if(phase==2)move.Accepted=true;
                    if(phase==5)move.Confirmed=true;
                    if(phase==6)FinishMove(BlockReason(move.Block));
                    return true;
                }
            }
            private bool ReceiveMove(PairPacket p){
                if(replica==null || durable==null){
                    if(p.Handover!=null || p.Authority!=Guid.Empty)throw new InvalidDataException("非配对存档不可交接");
                    return false;
                }
                if(p.Turn==1){
                    if(p.Handover==null || p.Handover.Length!=1 || p.Handover[0]!=7 || p.Publication!=null)
                        throw new InvalidDataException("缺少归属握手");
                    if(p.Authority!=AuthorityId)RestoreMove(p.Authority);
                    return true;
                }
                if(p.Handover==null){
                    if(binding.Host)peerReady=p.OwnerReady;
                    else holdUntil=p.OwnerReady?Time.realtimeSinceStartup+3:0;
                    if(move!=null && move.Confirmed && p.Authority==move.Id)FinishMove("交接完成，已更新归属");
                    if(move!=null || p.Authority!=AuthorityId)throw new InvalidDataException("归属存档分叉，请恢复双方最近交接确认档");
                    return false;
                }
                using(var r=new BinaryReader(new MemoryStream(p.Handover,false))){
                    int phase=r.ReadByte();
                    var m=new Move{Id=new Guid(r.ReadBytes(16)),Before=p.Authority,World=r.ReadInt32(),Ship=new Guid(r.ReadBytes(16)),FromHost=r.ReadBoolean()};
                    if(phase==1 && !binding.Host && move==null && m.Before==AuthorityId){
                        if(!Movable() || !AllowedMove(m)){
                            Debug.Log("[Galaxy Owner] refusal movable="+Movable()+" allowed="+AllowedMove(m)+" paused="+SpeedControlScreen.Instance.IsPaused);
                            move=m;move.Reject=true;
                        }
                        else BeginMove(m);
                    }else{
                        if(move==null || move.Id!=m.Id || move.Before!=p.Authority || move.Key!=m.Key)
                            throw new InvalidDataException("归属请求不匹配");
                        if(phase==6 && binding.Host && !move.Accepted)FinishMove(BlockReason(r.ReadByte()));
                        else if(phase==2 && binding.Host && !move.Accepted)move.Accepted=true;
                        else if(!move.Accepted)throw new InvalidDataException("归属尚未确认");
                        else if(phase==3 && !Sender && !move.Started){
                            int n=r.ReadInt32(),offset=r.ReadInt32();
                            byte[] hash=r.ReadBytes(32);
                            if(n<=0 || n>MoveLimit || offset!=move.Offset || p.Publication==null ||
                                p.Publication.Length!=Math.Min(PairProtocol.TransferSlice,n-offset))throw new InvalidDataException("交接分片无效");
                            if(offset==0){move.Body=new byte[n];move.Hash=hash;}
                            if(move.Body.Length!=n || !hash.SequenceEqual(move.Hash))throw new InvalidDataException("交接内容已变化");
                            Buffer.BlockCopy(p.Publication,0,move.Body,offset,p.Publication.Length);move.Offset+=p.Publication.Length;
                        }else if(phase==5 && Sender && move.Written && move.Offset==move.Body.Length)
                            FinishMove("交接完成，已更新归属");
                        else if(phase!=4)throw new InvalidDataException("归属消息顺序异常");
                    }
                    if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("未知归属消息");
                }
                return true;
            }

            private void AdvanceMove(){
                try{
                    if(move.Reject || !move.Accepted || move.Written)return;
                    if(!SpeedControlScreen.Instance.IsPaused)throw new InvalidDataException("交接期间必须保持暂停");
                    if(writing!=null){
                        CommitTick();
                        if(writing==null){
                            move.Written=true;RefreshSubscriptions();
                            Debug.Log("[Galaxy Owner] committed "+move.Id+" "+move.Key+" source="+Sender);
                        }
                        return;
                    }
                    if(!move.Started){
                        if(!Sender && (move.Body==null || move.Offset!=move.Body.Length))return;
                        if((!move.Resuming && !AllowedMove(move)) || CurrentHead()!=head)throw new InvalidDataException("交接对象或存档已变化");
                        // A view from the previous owner must not survive a handoff
                        // or hide the renderer of a building about to become local.
                        if(move.World>=0){
                            if(showingWorld==move.World)ClearDisplay();
                            displays.Remove(move.World);siteViews.Remove(move.World);
                            parked.Remove(move.World);
                        }
                        move.Started=true;committing=this;
                        if(Sender){
                            move.Body=ExportOwner();
                            if(move.Body.Length>MoveLimit)throw new InvalidDataException("交接包超过容量");
                            move.Hash=HashPlanet(move.Body);
                            Debug.Log("[Galaxy Owner] packed "+move.Id+" bytes="+move.Body.Length);
                            SaveOwner();return;
                        }
                        if(!HashPlanet(move.Body).SequenceEqual(move.Hash))throw new InvalidDataException("交接校验失败");
                        move.Importing=true;ImportOwner();return;
                    }
                    if(Sender || staged!=null)return;
                    if(!FinishOwner())return;
                    SaveOwner();
                }catch{if(committing==this)broken=true;throw;}
            }
            private void SaveOwner(){
                if(move.World>=0){
                    int id=move.World;
                    var worlds=new HashSet<int>(replica.Flipped??new int[0]);
                    if(!worlds.Add(id))worlds.Remove(id);
                    replica.Flipped=worlds.OrderBy(x=>x).ToArray();
                    if(Sender){
                        replica.OwnerBuildings.Remove(id);
                        if(replica.LocalStories!=null)replica.LocalStories.Remove(id);
                        if(replica.OfferedStories!=null)replica.OfferedStories.Remove(id);
                    }
                    if(!Sender){
                        var world=ClusterManager.Instance.GetWorld(id);
                        world.SetDiscovered(true);
                        RefreshOwnerNetworks();
                    }
                    if(captureIndex!=null){captureIndex.Dispose();captureIndex=null;}
                    bases.Clear();cacheBytes=0;
                    RefreshSubscriptions();
                    if(!Sender)RebindHeat105(id);
                    if(PlayerController.Instance!=null && SelectTool.Instance!=null){
                        PlayerController.Instance.CancelDragging();
                        PlayerController.Instance.ActivateTool(SelectTool.Instance);
                    }
                }
                replica.Authority=move.Id.ToString();replica.PreviousAuthority=move.Before.ToString();
                if(durable.Sent>0)replica.ClosedTransfer=durable.Id.ToString();
                replica.Handoff=Sender?move.Body:null;replica.Assignment=move.Key;
                MarkOwnershipDirty();BeginWrite(Ledger.Read(durable.Encode(true)));
            }
            private MemoryStream ownerBuffer;
            private List<MinionStorage> ownerHolds;
            private static void FinishHolds(IEnumerable<MinionStorage> holds,bool packed){
                foreach(var box in holds){
                    foreach(var item in box.GetStoredMinionInfo().ToArray()){
                        if(packed)RetireStored(box,item);
                        else box.DeserializeMinion(item.id,box.transform.position);
                    }
                    Util.KDestroyGameObject(box.gameObject);
                }
            }
            private byte[] ExportOwner(){
                var retiring=new List<Clustercraft>();
                ownerHolds=new List<MinionStorage>();
                bool ready=false;
                byte[] result;
                try{
                    result=OwnerStream.Pack(w=>{
                        w.Write(move.Key);
                        if(move.World>=0){
                            var world=ClusterManager.Instance.GetWorld(move.World);
                            using(ownerBuffer=new MemoryStream()){
                                CapturePlanet(world,true);
                                w.Write(checked((int)ownerBuffer.Length));
                                w.Write(ownerBuffer.GetBuffer(),0,(int)ownerBuffer.Length);
                            }
                            ownerBuffer=null;
                            bool crewed;WritePassengers(w,world,out crewed);if(fourLane)assignCrew|=crewed;
                        }
                        ExportVessels(w,retiring);
                    });
                    ready=true;
                }finally{
                    var holds=ownerHolds;ownerHolds=null;ownerBuffer=null;
                    FinishHolds(holds,ready);
                }
                foreach(var craft in retiring){
                    craft.GetComponent<FlightIdentity>().Retiring=true;
                    foreach(var module in craft.ModuleInterface.ClusterModules)RetireStores(module.Get().gameObject);
                    craft.DestroyCraftAndModules();
                }
                return result;
            }
            private readonly List<MinionIdentity> migrating=new List<MinionIdentity>();
            private readonly List<Carry> packs=new List<Carry>();
            private void ImportOwner(){
                using(var r=new OwnerStream.Reader(move.Body)){
                    if(r.Key()!=move.Key)throw new InvalidDataException("交接目标或方向不符");
                    migrating.Clear();packs.Clear();
                    if(move.World>=0){
                        destination=ClusterManager.Instance.GetWorld(move.World);
                        ApplyPlanet(destination,r.Section(OwnerStream.RawLimit),true);
                        int count=r.ReadInt32();
                        if(count<0 || count>PairProtocol.GroundCrew)throw new InvalidDataException("星球人员数无效");
                        for(int i=0;i<count;i++){
                            int x=r.ReadInt32(),y=r.ReadInt32();
                            if(x<0 || y<0 || x>=destination.WorldSize.x || y>=destination.WorldSize.y)throw new InvalidDataException("人员坐标错误");
                            int cell=Grid.XYToCell(destination.WorldOffset.x+x,destination.WorldOffset.y+y);
                            if(!InWorld(destination,cell))throw new InvalidDataException("人员坐标越界");
                            packs.Add(ReadDetail<Carry>(r));
                            using(var b=new CrewReader(r.Section(CabinLimit))){
                                var stored=ReadPerson(b,true);
                                var obj=MinionStorage.DeserializeMinion(stored,Grid.CellToPosCBC(cell,Grid.SceneLayer.Move));
                                migrating.Add(obj.GetComponent<MinionIdentity>());
                            }
                        }
                    }
                    ImportVessels(r);
                    if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("未知归属数据");
                }
            }
            private bool FinishOwner(){
                FinishSites();
                if(packs.Count!=0){
                    if(migrating.Any(p=>p==null || p.gameObject.GetMyWorldId()!=move.World))throw new InvalidDataException("接收人员位置异常");
                    for(int i=0;i<packs.Count;i++)RestoreCarry(migrating[i],packs[i]);
                    packs.Clear();migrating.Clear();
                }
                return FinishVessels();
            }
            private sealed class MovedShip{
                internal byte[] Bytes;
                internal AxialI Location;
                internal Guid Identity;
            }
            private readonly Queue<MovedShip> movedShips=new Queue<MovedShip>();
            private MovedShip placing;
            private bool InOrbitMove {get{return placing!=null && move.World<0;}}
            private void ExportVessels(BinaryWriter w,List<Clustercraft> retiring){
                var list=PublishedShips().Where(c=>move.World<0?ObservationId(c)==move.Ship:
                    c.Status==Clustercraft.CraftStatus.Grounded && c.ModuleInterface.CurrentPad!=null &&
                    c.ModuleInterface.CurrentPad.GetMyWorldId()==move.World).ToList();
                if((move.World<0 && list.Count!=1) || list.Count>PairProtocol.FleetCount)throw new InvalidDataException("载具清单不符");
                w.Write(list.Count);
                foreach(var craft in list){
                    var pad=craft.ModuleInterface.CurrentPad;
                    int target=move.World<0?RemoteWorld:move.World;
                    int from=target==LocalWorld?RemoteWorld:LocalWorld;
                    var anchor=ClusterManager.Instance.GetWorld(target);
                    int cell=move.World<0?Grid.XYToCell(anchor.WorldOffset.x+anchor.WorldSize.x/2,anchor.WorldOffset.y+anchor.WorldSize.y/2):Grid.PosToCell(pad);
                    bool people;
                    var data=PackRocket(craft,new RouteIds(from,target),out people,cell);if(fourLane)assignCrew|=people;
                    w.Write(Guid.NewGuid().ToByteArray());
                    w.Write(craft.Location.r);w.Write(craft.Location.q);
                    w.Write(data.Length);w.Write(data);
                    retiring.Add(craft);
                }
            }
            private void ImportVessels(OwnerStream.Reader r){
                int count=r.ReadInt32();
                if(count<0 || count>PairProtocol.FleetCount || (move.World<0 && count!=1))throw new InvalidDataException("载具数量异常");
                for(int i=0;i<count;i++){
                    var id=new Guid(r.ReadBytes(16));
                    var hex=new AxialI(r.ReadInt32(),r.ReadInt32());
                    var data=r.Section(CabinLimit);
                    if(!IsRocket(data) || id==Guid.Empty || !ClusterGrid.Instance.IsValidCell(hex) ||
                        BitConverter.ToInt32(data,4)!=(move.World<0?LocalWorld:move.World))
                        throw new InvalidDataException("交接的火箭或目标异常");
                    movedShips.Enqueue(new MovedShip{Bytes=data,Identity=id,Location=hex});
                }
            }
            private bool FinishVessels(){
                if(placing!=null){
                    if(Time.realtimeSinceStartup<saveAfter || !FinishRocket())return false;
                    if(InOrbitMove){
                        var c=arriving.GetComponent<Clustercraft>();
                        // Drop RocketOnGround while the door still has a valid cell.
                        c.SetCraftStatus(Clustercraft.CraftStatus.InFlight);
                        foreach(var module in c.ModuleInterface.ClusterModules){
                            var part=module.Get();
                            part.GetComponent<KBatchedAnimController>().enabled=false;
                            part.MoveToSpace();
                        }
                    }
                    Debug.Log("[Galaxy Owner] restored rocket "+placing.Identity+" in orbit="+InOrbitMove);
                    arriving=null;placing=null;
                }
                if(movedShips.Count==0)return true;
                placing=movedShips.Dequeue();
                arriving=RestoreShip(placing.Bytes);
                saveAfter=Time.realtimeSinceStartup+.5f;
                return false;
            }
            private LaunchPad SparePad(){
                return Components.BuildingCompletes.Items.Where(b=>b!=null && LocalPlanet(b.GetMyWorldId()))
                    .Select(b=>b.GetComponent<LaunchPad>()).FirstOrDefault(p=>p!=null && !p.HasRocket() && p.GetComponent<Operational>().IsOperational);
            }
        }
    }
}
