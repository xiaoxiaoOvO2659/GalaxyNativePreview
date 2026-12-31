using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static string pairPath;
        private static PairRoom pair;
        private static ulong pairedSteamLobby;
        internal static bool PairConfigured { get { return !FourSave && (File.Exists(pairPath) || (Game.Instance!=null && SplitFlight())); } }

        private sealed class PairBinding
        {
            internal bool Host;
            internal int NativeHome = -1, NativePeer = -1;
            internal Guid Binding, Local, Peer;
            internal string Checkpoint;

            internal static PairBinding Load()
            {
                if(!File.Exists(pairPath))return RecoverBinding();
                string[] lines = File.ReadAllLines(pairPath);
                Guid binding, local, peer;
                if (lines.Length != 5 || (lines[0] != "host" && lines[0] != "guest") ||
                    !Guid.TryParse(lines[1], out binding) || !Guid.TryParse(lines[2], out local) ||
                    !Guid.TryParse(lines[3], out peer) || binding == Guid.Empty || local == Guid.Empty ||
                    peer == Guid.Empty || peer == local || lines[4].Length != 64)
                    throw new InvalidDataException("Invalid native-pair.txt binding");
                return new PairBinding { Host = lines[0] == "host", Binding = binding, Local = local, Peer = peer,
                    Checkpoint = lines[4] };
            }

            internal bool IsCrewless(int world)
            {
                return PairedOrigin() && PeerPlanet(SaveGame.Instance.GetComponent<SubscribedPlanet>(),world);
            }

            internal bool PairedOrigin()
            {
                var marker = SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(marker!=null && marker.FourHomes!=null)return ValidFour(marker) && Local==SaveLoader.Instance.GameInfo.colonyGuid;
                if (marker == null || !marker.Crewless || marker.Peer != Peer.ToString() )
                    return false;
                byte[] a = Local.ToByteArray(), b = Peer.ToByteArray();
                if ((a[0] ^ b[0]) != 3 || a[Host ? 15 : 14] != marker.Planet || marker.Planet==ClusterManager.Instance.GetStartWorld().id ||
                    a[Host ? 14 : 15] != ClusterManager.Instance.GetStartWorld().id) return false;
                for (int i = 1; i < a.Length; i++) if (a[i] != b[i]) return false;
                return true;
            }

            internal bool Additional(int id)
            {
                var mark=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                return mark!=null && mark.Crewless && !PeerPlanet(mark,id) &&
                    ((mark.FourHomes!=null && SeatOf(mark,id)==mark.FourSeat) || Reassigned(mark,id) || PendingColony(mark,id) || (mark.Claims!=null && Array.IndexOf(mark.Claims,id)>=0));
            }

            internal WorldContainer Home(int accepting=-1)
            {
                var owned = ClusterManager.Instance.GetStartWorld();
                if (owned == null || !owned.IsDiscovered || owned.IsModuleInterior ||
                    SaveLoader.Instance.GameInfo.colonyGuid != Local)
                    throw new InvalidDataException("The loaded colony does not match the paired binding");
                foreach (var world in ClusterManager.Instance.WorldContainers)
                    if (world != owned && world.id!=accepting && !Additional(world.id) && !(world.IsModuleInterior && PairedOrigin()) && ((world.IsDiscovered && !IsCrewless(world.id)) || world.IsModuleInterior ||
                        Components.LiveMinionIdentities.GetWorldItems(world.id).Count != 0))
                        throw new InvalidDataException("The paired save contains another active asteroid");
                return owned;
            }

            internal WorldContainer ValidateCheckpoint()
            {
                var owned = Home();
                if(Checkpoint==null && NativeHome>=0)return owned; // Embedded binding, validated against the durable local journal.
                using (var sha = SHA256.Create())
                using (var input = File.OpenRead(SaveLoader.GetActiveSaveFilePath()))
                {
                    string fingerprint = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
                    if (!string.Equals(fingerprint, Checkpoint, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("The loaded save checkpoint differs from the paired binding");
                }
                return owned;
            }
        }

        private static void TogglePairTcp()
        {
            if(reconnectBinding!=null){CancelRetry();Show("已取消自动重连");return;}
            if (pair != null)
            {
                StopPair("TCP 已断开，可一键重连");
                return;
            }
            OpenPairTcp(PairBinding.Load());
        }

        private static void OpenPairTcp(PairBinding binding)
        {
            ConnectPairTcp(binding,LoadTcp(binding));
        }

        private static void ConnectPairTcp(PairBinding binding,TcpConfig config)
        {
            if (binding.Host)
                pair = new PairRoom(binding, null, config, null);
            else
                pair = new PairRoom(binding, null, null,
                    bytes => {
                        int wait=OwnerBusy?(OwnerWaitSeconds+5)*1000:20000;
                        return Task.Run(() => Wire.Exchange(config.Address, Session.Port, config.Key, bytes,wait));
                    });
            pair.Connection=config;
            Show(binding.Host ? "TCP 已开启，等待好友重连" : "正在连接原 TCP 房主");
        }

        private static void TickPair(SteamLobby steam)
        {
            if(pair==null && Arbitration()!=null)return;
            if(pair==null && reconnectBinding!=null){
                RetryPair(steam);
                if(pair==null && reconnectBinding!=null)return;
            }
            if (pair == null && steam != null && steam.Connected && steam.LobbyId != pairedSteamLobby)
            {
                pairedSteamLobby = steam.LobbyId;
                var binding = PairBinding.Load();
                if (binding.Host != steam.IsHost) throw new InvalidDataException("Steam room role differs from the paired binding");
                pair = new PairRoom(binding, steam, null, steam.IsHost ? null : (Func<byte[], Task<byte[]>>)steam.Request);
                Show("正在核对双方的联机存档");
            }
            if (pair != null) pair.Tick();
        }

        private static void StopPair(string message)
        {
            if (pair != null) pair.Dispose();
            if(committing!=null && message!=null)message="联机已断开，正在完成本地交割保存，请稍候";
            if (localStart!=null && localStart.Loaded) localStart=null;
            pair = null;
            if (message != null) Show(message);
        }

        private sealed partial class PairRoom : IDisposable
        {
            private readonly PairBinding binding;
            private readonly SteamLobby steam;
            private readonly ulong lobby;
            private readonly RoomServer server;
            private readonly Func<byte[], Task<byte[]>> exchange;
            private readonly WorldContainer owned;
            private readonly Guid instance = Guid.NewGuid();
            private Guid peerInstance;
            private Task<byte[]> incoming;
            private int turn;
            private float lastContact, nextExchange;
            private string fault;

            private int LocalWorld { get { return binding.NativeHome >= 0 ? binding.NativeHome : binding.Host ? PairProtocol.HostWorld : PairProtocol.GuestWorld; } }
            private int RemoteWorld { get { return binding.NativePeer >= 0 ? binding.NativePeer : binding.Host ? PairProtocol.GuestWorld : PairProtocol.HostWorld; } }

            internal PairRoom(PairBinding binding, SteamLobby steam, TcpConfig listener, Func<byte[], Task<byte[]>> exchange, RoomServer existing = null)
            {
                if(committing!=null || finishingScene!=null)throw new InvalidOperationException("交割尚未完成，请等待本地保存或重新读档");
                RequireSetup();
                RequireVaultReady();
                this.binding = binding;
                this.steam = steam;
                this.exchange = exchange;
                lobby = steam == null ? 0 : steam.LobbyId;
                owned = binding.ValidateCheckpoint();
                PairProtocol.SavePacks=MapContent.SaveMask();
                BindReplicas();
                LoadSubscription();
                historyProbe=historyRequested;requestedHistory=historyChoice;
                BindFreight();
                if(durable!=null && !binding.Host)localSafety=LocalSafety();
                if(durable!=null)replica.MapGuest=!binding.Host;
                server = existing;
                if (listener != null) server = new RoomServer(listener.Address, listener.Key, PairProtocol.MaxPacket);
                if(server!=null)server.JoinLabel=TcpLabel(binding);
                lastContact = Time.realtimeSinceStartup;
            }

            internal bool InSteamRoom(ulong id) { return steam != null && lobby == id; }

            internal void Tick()
            {
                if(retireLease)throw new LinkLost(LeaseReleased);
                if (binding.Home(move!=null && move.Importing?move.World:-1) != owned || !string.IsNullOrEmpty(fault))
                    throw new InvalidDataException(fault ?? "The owned asteroid changed");
                float now = Time.realtimeSinceStartup;
                if (steam != null && (!steam.Connected || steam.LobbyId != lobby))
                    throw new LinkLost("Steam 连接已断开");
                int wait=Moving?OwnerWaitSeconds:15;
                if ((peerInstance != Guid.Empty || !binding.Host) && now > lastContact + wait)
                    throw new LinkLost("星球连接超过 "+wait+" 秒未响应");
                FinishDecode();
                try{TickScene();}catch{broken=true;throw;}
                if(releasing)CommitRelease();
                else if(move!=null)AdvanceMove();
                else if(Dispute<0 && !Matching && (durable==null || peerSafety!=null)){CommitTick();TickSubscription();}
                if (binding.Host)
                {
                    if (server != null) server.Tick(Handle);
                    else{
                        try{steam.ProcessGameRequests(Handle);}
                        catch(IOException e){throw new LinkLost(e.Message);}
                    }
                }
                else
                {
                    if (incoming != null && incoming.IsCompleted)
                    {
                        var bytes=CompleteExchange();
                        PairPacket response;
                        try{response=PairProtocol.Read(bytes);}
                        catch(InvalidDataException e){if(e.Message==LeaseBusy || e.Message==LeaseReleased)throw new LinkLost(e.Message);throw;}
                        Receive(response,turn);
                        SampleLatency();
                    }
                    if (!historyReady && incoming == null && now >= nextExchange)
                    {
                        nextExchange = move==null?now+0.18f:now;
                        // Keep encoding and local save errors outside the
                        // transport catch. Steam may fail before returning a Task.
                        var request=Send(++turn);
                        requestTime=System.Diagnostics.Stopwatch.GetTimestamp();
                        try{incoming=exchange(request);}
                        catch(IOException e){throw new LinkLost(e.Message);}
                    }
                }
                if(move==null && (durable==null || sessionReady)){TickImpact();CheckColony();}
            }

            private byte[] Handle(byte[] bytes)
            {
                try
                {
                    var packet=PairProtocol.Read(bytes);
                    if(CanRetire(packet)){
                        retireLease=true;
                        Debug.Log("[Galaxy Reconnect] Verified both previous session IDs, releasing connection");
                        return PairProtocol.Error(LeaseReleased);
                    }
                    // A reconnect attempt cannot steal an active lease or advance its cursor.
                    // A TCP request can finish connecting after a new session has
                    // already paired. Never count a late turn against the live peer.
                    if(((peerInstance!=Guid.Empty && packet.Instance!=peerInstance) ||
                        (peerInstance==Guid.Empty && packet.Turn>1)) &&
                        packet.Binding==binding.Binding && packet.Colony==binding.Peer && packet.Instance!=Guid.Empty)
                        return PairProtocol.Error(LeaseBusy);
                    Receive(packet, checked(++turn));
                    return Send(turn);
                }
                catch (Exception error)
                {
                    fault = error.GetBaseException().Message;
                    return PairProtocol.Error(fault);
                }
            }

            private void Receive(PairPacket packet, int expectedTurn)
            {
                if (packet.Binding != binding.Binding || packet.Colony != binding.Peer || packet.Instance == Guid.Empty ||
                    (peerInstance != Guid.Empty && packet.Instance != peerInstance) || packet.Turn != expectedTurn)
                    throw new InvalidDataException("Paired binding, session or message order differs");
                CheckBranch(packet.Branch);
                if(packet.Turn==1 || !Matching)CheckSafety(packet);
                if(Matching){
                    ReceivePlan(packet);
                    peerInstance=packet.Instance;lastContact=Time.realtimeSinceStartup;CancelRetry();return;
                }
                if(Dispute>=0 && packet.Turn>1){ReceiveRuling(packet);return;}
                if(ReceiveMove(packet)){
                    if(packet.Turn==1)ReadLandings(packet.FlightMap);
                    if(peerInstance==Guid.Empty)CancelRetry();
                    peerInstance=packet.Instance;
                    lastContact=Time.realtimeSinceStartup;
                    return;
                }
                ReceiveSubscription(packet);
                receiverBusy=packet.Applying;
                ApplyMap(packet.FlightMap);
                try{ReceiveFleet(packet.Fleet);}catch(Exception ex){ViewWarning("legacy flight view",ex);}
                ReceiveDock(packet.Dock);
                ReceiveCells(packet.Cells);
                ReceiveMining(packet.Mining);
                ReceiveSky(packet.Sky);
                ReceiveRadio(packet.Radio);
                ReceiveFreight(packet);
                if(delivered && waiting==null && writing==null)pendingSafety=false;
                ReceivePads(packet);
                ReceivePublication(packet.Publication);
                lossVote.Observe(binding.Host,packet.ColonyState,LocalStatus()==ColonyStatus.Empty);
                peerInstance = packet.Instance;
                lastContact = Time.realtimeSinceStartup;
                ReceivePoint(packet);
                AcceptChat(packet);
                if(!binding.Host)ApplyPrintRule(replica,packet.StandardPrinting);
                if(!sessionReady){
                    sessionReady=true;
                    Show("已连接 · 本地 W"+LocalWorld+" ↔ 好友 W"+RemoteWorld);
                    RememberSession();
                }
            }

            private byte[] Send(int packetTurn)
            {
                var packet = new PairPacket { Binding = binding.Binding, Colony = binding.Local, Instance = instance,
                    Turn = packetTurn,Branch=CurrentBranch(),Point=point,PointStage=pointStage,UpgradeKey=upgradeKey,UpgradePlan=upgradePlan };
                packet.StandardPrinting=binding.Host && replica!=null && replica.StandardPrinting;
                AttachPrevious(packet);
                if(Matching && packetTurn>1){SendPlan(packet);return PairProtocol.Write(packet);}
                if(Dispute>=0 && packetTurn>1){
                    packet.Authority=AuthorityId;
                    packet.FlightMap=new byte[]{(byte)Dispute,ruling,(byte)(released?2:rulingConfirmed?1:0)};
                    var reply=PairProtocol.Write(packet);
                    if(binding.Host && released)FinishDispute();
                    return reply;
                }
                if(WriteMove(packet)){
                    if(packetTurn==1)packet.FlightMap=LandingIntro();
                    return PairProtocol.Write(packet);
                }
                packet.Publication = PublishSlice();
                packet.Subscribe=subscription;
                packet.Served=served;
                packet.Freight=SendFreight();
                SendPads(packet);
                SendKnowledge(packet);
                packet.FlightMap=MapUpdate();
                try{packet.Fleet=SendFleet();}
                catch(Exception ex){ViewWarning("legacy flight capture",ex);packet.Fleet=new byte[]{0};}
                packet.Dock=SendDock();
                packet.Cells=SendCells();
                packet.Mining=SendMining();
                packet.Sky=SendSky();
                packet.Radio=SendRadio();
                packet.Applying=SceneBusy;
                packet.ColonyState=lossVote.Reply(binding.Host,LocalStatus());
                if(!binding.Host && durable!=null)packet.OwnerReady=Movable();
                SendChat(packet);
                var encoded=PairProtocol.Write(packet);
                chat.Written(packet);
                return encoded;
            }

            public void Dispose()
            {
                ClearObjects136();objects136.Clear();DisposeLines135();ClearDisplay();
                displays.Clear();siteViews.Clear();
                if(staged!=null && committing!=this)finishingScene=this;
                ReleaseSnapshots();
                foreach(var obj in markers.Values)if(obj!=null)UnityEngine.Object.Destroy(obj);
                markers.Clear();
                ClearMapRockets();
                CloseParked();
                CloseFleet();
                CloseRadio();
                if (server != null) server.Dispose();
            }
        }
    }
}
