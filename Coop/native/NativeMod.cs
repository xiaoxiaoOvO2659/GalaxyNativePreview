using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod : KMod.UserMod2
    {
        private const string Waiting = "Waiting for the host to open a Spaced Out colony";
        private static HostWorld host;
        private static GuestWorld guest;
        private static SteamLobby closedSteamRoom;
        private static ulong closedSteamId;
        private static string configPath;
        private static string status;
        private static float messageUntil;
        internal static bool InColony {get{return GameReady(Game.Instance);}}
        internal static bool ViewingPeer {get{return InColony && InspectingSubscription();}}
        internal static string HudMessage {
            get{return InColony && (Time.realtimeSinceStartup<messageUntil || HasRetry || SaveLocked() ||
                (pair==null && four==null && !string.IsNullOrEmpty(status)))?status:null;}
        }
        private static bool applying;
        private static bool mirrorScene;
        private static bool loadingMirror;

        public override void OnLoad(Harmony harmony)
        {
            configPath = Path.Combine(Path.GetDirectoryName(typeof(NativeMod).Assembly.Location), "native-room.txt");
            pairPath = Path.Combine(Path.GetDirectoryName(configPath), "native-pair.txt");
            InstallHooks(harmony);
        }

        internal static bool CanJoinTcp
        {
            get
            {
                if (!File.Exists(configPath)) return false;
                if (PairConfigured)
                {
                    if (pair != null || !GameReady(Game.Instance)) return false;
                }
                else if (Game.Instance != null || guest != null || openingGuest != null) return false;
                using (var reader = File.OpenText(configPath)) return reader.ReadLine() == "guest";
            }
        }

        internal static void JoinTcp()
        {
            try
            {
                RequireSetup();
                if (PairConfigured) { TogglePairTcp(); return; }
                var config = ReadConfig("guest");
                openingGuest = new OpeningGuest(bytes => Task.Run(() => Wire.Exchange(config.Address, Session.Port, config.Key, bytes)), null);
                Show("Connecting to TCP host");
            }
            catch (Exception error) { Show(error.Message); }
        }

        private static void ToggleTcpHost()
        {
            if (host == null)
            {
                var config = ReadConfig("host");
                host = new HostWorld(null, new RoomServer(config.Address, config.Key));
                Show("TCP host ready");
            }
            else
            {
                host.Dispose();
                host = null;
                Show("TCP room closed");
            }
        }

        internal static void UpdateTransport(SteamLobby steam)
        {
            if(FourActive){
                try{TickFour(steam);}
                catch(Exception ex){
                    if(!FourGuest || openingGuest==null || !(ex is InvalidDataException) || !ex.Message.StartsWith(OpeningProtocol.DlcError,StringComparison.Ordinal)){
                        RetryNotice121("transport",ex);return;
                    }
                    // Only reject the joining client. No seat has been allocated yet.
                    fourIssue=ex.Message;
                    if(steam!=null && steam.HasLobby)steam.FourFailure(fourIssue);
                    else EndFour();
                    Show(fourIssue);
                }
                return;
            }
            if(FourSave)return;
            if (PairConfigured)
            {
                if (steam.IsHost && pair == null)
                    steam.ProcessGameRequests(bytes => PairProtocol.Error(reconnectBinding!=null || finishingScene!=null || committing!=null?LeaseBusy:"Paired host must load its bound colony first"));
                return;
            }
            if (localStart != null) return;
            try
            {
                TickOpening(steam);
                if (guest != null) guest.TickTransport();
            }
            catch (Exception error)
            {
                StopGuest(error.GetBaseException().Message);
                if(error is InvalidDataException || error is EndOfStreamException || error.Message.Contains("协议"))SafetyAlert(error.Message);
            }
        }

        private static void Show(string message)
        {
            status = message;
            messageUntil=Time.realtimeSinceStartup+8f;
            Debug.Log("[Galaxy Native] " + message);
            var lobby = SteamLobby.Instance;
            if (lobby != null) lobby.SetStatus(message);
        }

        private static void StopGuest(string message)
        {
            if (guest != null && guest.Steam != null)
            {
                closedSteamRoom = guest.Steam;
                closedSteamId = guest.LobbyId;
            }
            guest = null;
            if(!ClosingRoom)OpeningGuest.CancelCheckout();
            Show(message);
        }

        private static string WorldPending(Game game)
        {
            if(game==null || game.IsLoading())return "游戏还在载入殖民地";
            if(SaveLoader.Instance==null)return "存档管理器尚未就绪";
            if(ClusterManager.Instance==null)return "正在载入星球列表";
            if(ClusterGrid.Instance==null || ClusterGrid.Instance.cellContents==null || ClusterGrid.Instance.cellContents.Count==0)
                return "星图格子尚未载入";
            if(SpeedControlScreen.Instance==null)return "游戏时间控制尚未就绪";
            if(!Game.IsDlcActiveForCurrentSave("EXPANSION1_ID"))return "当前存档未启用「眼冒金星」";
            return null;
        }
        private static bool GameReady(Game game)
        {
            // Read-only multiplayer subscriptions do not depend on a selected tool.
            return WorldPending(game)==null && (DigTool.Instance!=null || FourSave);
        }

        [HarmonyPatch(typeof(Game), "Update")]
        private static class GameUpdate
        {
            private static void Prefix()
            {
                if ((mirrorScene || loadingMirror) && SpeedControlScreen.Instance != null &&
                    !SpeedControlScreen.Instance.IsPaused)
                    SpeedControlScreen.Instance.Pause(false);
            }

            private static void Postfix(Game __instance)
            {
                if (ClosingRoom) return;
                if (four==null && FourSave){
                    CheckLocalFour(__instance);
                    return;
                }
                if (!GameReady(__instance)) return;
                if(SaveGame.Instance!=null && (checkedSave129==null || !ReferenceEquals(checkedSave129.Target,SaveGame.Instance))){
                    var marker129=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                    if(marker129!=null)RestoreLocalView129(marker129);
                    if(marker129==null || !marker129.Crewless || (checkedView129!=null && ReferenceEquals(checkedView129.Target,marker129)))
                        checkedSave129=new WeakReference(SaveGame.Instance);
                }
                if (__instance.GetComponent<StatusBadge>() == null)
                    __instance.gameObject.AddComponent<StatusBadge>();

                try
                {
                    if(FourSave){
                        try{EnterFour();}
                        catch(Exception error){FourError(error);}
                        return;
                    }
                    if(FourActive){
                        if(FourHost && fourPlaying && delivered.Take(Seats-1).Any(x=>!x) && !SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                        return;
                    }
                    if(!FinishHistoryLoad(__instance) || !FinishVaultLoad(__instance))return;
                    ClockTick(false);
                    NextSave(__instance);
                    if(!ResumeTransport())return;
                    if(localStart!=null && localStart.Loaded && !SteamLobby.Editing && Input.GetKeyDown(KeyCode.F8) &&
                        (SteamLobby.Instance==null || !SteamLobby.Instance.HasLobby)){
                        TogglePairTcp();
                        return;
                    }
                    if (localStart != null)
                    {
                        localStart.Tick(__instance);
                        return;
                    }
                    var steam = SteamLobby.Instance;
                    if (PairConfigured || pair != null)
                    {
                        if (!SteamLobby.Editing && Input.GetKeyDown(KeyCode.F8) && (steam == null || !steam.HasLobby) && File.Exists(configPath))
                            TogglePairTcp();
                        TickPair(steam);
                        return;
                    }
                    if (Opening != null && !__instance.GameStarted()) return;
                    if (!mirrorScene && !loadingMirror && host == null &&
                        steam != null && steam.IsHost && steam.Connected)
                    {
                        host = new HostWorld(steam, null);
                        Show("Steam host ready | waiting for the guest checkpoint request");
                    }
                    if (!SteamLobby.Editing && Input.GetKeyDown(KeyCode.F8) && !openingTcp && !mirrorScene && !loadingMirror &&
                        (steam == null || !steam.HasLobby) && File.Exists(configPath))
                        ToggleTcpHost();
                    if (host != null) host.Tick(__instance);
                    if (guest != null) guest.TickGame();
                }
                catch(LinkLost error){RecoverLink(error);}
                catch (Exception error)
                {
                    CancelRetry();
                    if (localStart != null)
                    {
                        localStart.Failure = error.GetBaseException().Message;
                        if (localStart.Server != null) localStart.Server.Dispose();
                        localStart.Server = null;
                    }
                    StopPair(null);
                    if (host != null) host.Dispose();
                    host = null;
                    StopGuest(error.GetBaseException().Message);
                    if(error is InvalidDataException || error is EndOfStreamException || error.Message.Contains("协议"))SafetyAlert(error.Message);
                }
            }
        }

        [HarmonyPatch(typeof(Game), "OnCleanUp")]
        private static class GameCleanup
        {
            internal static void Prefix()
            {
                CleanupFour();activeDreams109.Clear();
                StopPair(null);
                ClearTrial();ResetVaultScreen();ResetHistoryView();
                safetyIssue=null;ForgetSession();PairRoom.ClearDefinitions();ResetSaveQueue();committing=null;finishingScene=null;CancelRetry();pairedSteamLobby=0;
                if (localStart != null && (localStart.Loaded || localStart.Failure != null))
                {
                    if (localStart.Server != null) localStart.Server.Dispose();
                    localStart = null;
                }
                if (!openingTcp || (Game.Instance != null && Game.Instance.GameStarted()))
                {
                    if (host != null) host.Dispose();
                    host = null;
                    ResetOpening();
                }
                if (mirrorScene && !loadingMirror) StopGuest("Guest left the colony");
                mirrorScene = false;
                applying = false;
            }
        }

        [HarmonyPatch(typeof(SpeedControlScreen), "Unpause", typeof(bool))]
        private static class PauseMirror
        {
            private static bool Prefix() { return !mirrorScene && !loadingMirror; }
        }

        [HarmonyPatch(typeof(SaveLoader), "Save", typeof(string), typeof(bool), typeof(bool))]
        private static class ProtectMirror
        {
            private static void Postfix(string __0,bool __1,bool __2,string __result){
                // A failed native save can return the previous active file.
                if(four!=null && !internalSave && !string.IsNullOrEmpty(__result) && string.Equals(__result,__0,StringComparison.OrdinalIgnoreCase))four.Remember(__result,__1?"自动":"手动");
                if((__1 || __2 || activeSave!=null) && !internalSave && !mirrorScene && !loadingMirror &&
                    !string.IsNullOrEmpty(__result) && string.Equals(__result,__0,StringComparison.OrdinalIgnoreCase))
                    RememberSave(__result,__1?"自动保存":"手动保存");
            }
            private static bool Prefix(ref string __result)
            {
                if(SaveLocked()){
                    __result=null;
                    Show("交割或订阅更新未完成，已阻止保存中间状态");
                    return false;
                }
                if (!mirrorScene && !loadingMirror) {
                    if(SplitFlight()){
                        ClockTick(true);
                        if(!internalSave)SkyMarker().MineSaved=System.DateTime.UtcNow.Ticks;
                    }
                    return true;
                }
                __result = SaveLoader.GetActiveSaveFilePath();
                Show("Only the host can save the colony");
                return false;
            }
        }

        [HarmonyPatch(typeof(DigTool), "PlaceDig")]
        private static class RouteDig
        {
            private static bool Prefix(int cell)
            {
                if (applying) return true;
                if (ProtectedCell(cell)) return false;
                if (!mirrorScene && (host == null || !host.Tracking)) return true;
                WorldCell target;
                if (!TryTarget(cell, out target) || !CanDig(cell)) return false;
                if (mirrorScene)
                {
                    byte priority = WirePriority(ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority());
                    if (guest != null) guest.Send(target, WorldRequestKind.Dig, WorkType.Dig, priority);
                    return false;
                }
                host.Watch(target);
                return true;
            }
        }

        public sealed partial class StatusBadge : MonoBehaviour
        {
            private void OnGUI()
            {
                if(ClosingRoom || openingGuest!=null || !GameReady(Game.Instance))return;
                if(FleetRoom!=null && InspectingSubscription())FleetRoom.DrawParked();
            }
        }

        private static bool CanDig(int cell)
        {
            return Grid.IsValidCell(cell) && Grid.Visible[cell] > 0 && Grid.Solid[cell] &&
                !Grid.Foundation[cell] && Grid.Objects[cell, 7] == null;
        }

        private static bool TryTarget(int cell, out WorldCell target)
        {
            target = default(WorldCell);
            if (!Grid.IsValidCell(cell)) return false;
            var world = ClusterManager.Instance.GetWorld(Grid.WorldIdx[cell]);
            if (world == null || !world.IsDiscovered || world.IsModuleInterior) return false;
            var position = Grid.CellToXY(cell);
            target = new WorldCell(world.id, position.x - world.WorldOffset.x, position.y - world.WorldOffset.y);
            return true;
        }

        private static int Cell(WorldCell target)
        {
            var world = ClusterManager.Instance.GetWorld(target.World);
            if (world == null || !world.IsDiscovered || world.IsModuleInterior || target.X < 0 || target.Y < 0 ||
                target.X >= world.WorldSize.x || target.Y >= world.WorldSize.y) return Grid.InvalidCell;
            int cell = Grid.XYToCell(world.WorldOffset.x + target.X, world.WorldOffset.y + target.Y);
            return Grid.WorldIdx[cell] == world.id ? cell : Grid.InvalidCell;
        }

        private static string CachePath(string prefix)
        {
            string directory = Path.Combine(Util.RootFolder(), "GalaxyJoinCache");
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, prefix + "-" + Guid.NewGuid().ToString("N") + ".sav");
        }

        internal sealed class TcpConfig
        {
            internal IPAddress Address;
            internal string Key;
        }

        private static TcpConfig ReadConfig(string role)
        {
            var settings = File.ReadAllLines(configPath);
            if (settings.Length != 3 || settings[0] != role || Convert.FromBase64String(settings[2]).Length != 32)
                throw new InvalidDataException("Expected " + role + ", private IPv4 and 32-byte key in native-room.txt");
            return new TcpConfig { Address = Wire.Address(settings[1]), Key = settings[2] };
        }

        private sealed class HostWorld : IDisposable
        {
            private Guid session = Guid.NewGuid();
            private readonly SteamLobby steam;
            private readonly ulong lobby;
            private readonly RoomServer server;
            // The room host currently owns every discovered asteroid.
            private readonly Dictionary<int, HostedAsteroid> planets = new Dictionary<int, HostedAsteroid>();
            private readonly OpeningHost existingColony = new OpeningHost();
            private float nextObservation;
            private byte[] checkpoint;
            private byte[] hash;

            internal bool InSteamRoom(ulong id) { return steam != null && lobby == id; }
            internal bool Tracking { get { return checkpoint != null; } }

            private sealed class HostedAsteroid
            {
                internal readonly Dictionary<int, ObservedCell> Cells = new Dictionary<int, ObservedCell>();
                internal readonly List<WorldChange> Changes = new List<WorldChange>();
            }

            internal HostWorld(SteamLobby steam, RoomServer server)
            {
                this.steam = steam;
                this.server = server;
                if(server!=null)server.JoinLabel=TcpLabel(null);
                lobby = steam != null ? steam.LobbyId : 0;
            }

            private LocalStart assigned;
            private bool sent;
            private void Capture()
            {
                if(Opening!=null && Opening.Continuing){
                    session=SoloRoom();
                    assigned=new LocalStart(true,session,steam,null);
                    assigned.StageSolo();
                    checkpoint=assigned.SplitExisting();
                    using(var sha=SHA256.Create())hash=sha.ComputeHash(checkpoint);
                    return;
                }
                if (!FourHost && Opening != null && Opening.Split)
                {
                    session = LocalStart.NewRoom(false);
                    assigned = new LocalStart(true, session, steam, null);
                    checkpoint = assigned.Split(false);
                    using (var digest = SHA256.Create()) hash = digest.ComputeHash(checkpoint);
                    return;
                }
                string path = CachePath("host");
                string saved = SaveLoader.Instance.Save(path, false, false);
                if (saved != path || !File.Exists(path)) throw new IOException("The host checkpoint could not be created");
                try
                {
                    long length = new FileInfo(path).Length;
                    if (length < 16 || length > WorldProtocol.MaxSave) throw new IOException("Host checkpoint size exceeds preview limits");
                    checkpoint = File.ReadAllBytes(path);
                    using (var algorithm = SHA256.Create()) hash = algorithm.ComputeHash(checkpoint);
                }
                finally { File.Delete(path); }

                foreach (var world in ClusterManager.Instance.WorldContainers)
                {
                    if (!world.IsDiscovered || world.IsModuleInterior) continue;
                    for (int y = 0; y < world.WorldSize.y; y++)
                    for (int x = 0; x < world.WorldSize.x; x++)
                    {
                        int cell = Grid.XYToCell(world.WorldOffset.x + x, world.WorldOffset.y + y);
                        if (Grid.WorldIdx[cell] != world.id) continue;
                        if (Grid.Objects[cell, 7] != null || PendingBuild(cell))
                            Watch(new WorldCell(world.id, x, y));
                    }
                }
                Show("Captured join checkpoint | " + checkpoint.Length + " bytes");
            }

            private byte[] Handle(Game game, byte[] bytes)
            {
                if (OpeningProtocol.Matches(bytes))
                {
                    if (Opening != null) return DispatchOpening(bytes);
                    existingColony.Started();
                    return existingColony.Dispatch(bytes);
                }
                if (Opening != null && Opening.BlocksJoin) return WorldProtocol.Failure(Waiting);
                try
                {
                    var request = WorldProtocol.Parse(bytes);
                    if (request.Kind == WorldRequestKind.Info)
                    {
                        if (request.Session != Guid.Empty || request.Index != 0)
                            throw new InvalidDataException("Malformed checkpoint request");
                        if (checkpoint == null)
                        {
                            if (!game.CanSave() || string.IsNullOrEmpty(SaveLoader.GetActiveSaveFilePath()))
                                return WorldProtocol.Failure(Waiting);
                            Capture();
                        }
                        return WorldProtocol.Info(session, checkpoint.Length, hash);
                    }

                    if (checkpoint == null || request.Session != session)
                        throw new InvalidDataException("Host checkpoint session changed");
                    if (request.Kind == WorldRequestKind.Chunk)
                    {
                        var chunk = WorldProtocol.Chunk(request.Index, checkpoint);
                        sent = assigned != null && request.Index == (checkpoint.Length - 1) / WorldProtocol.ChunkSize;
                        return chunk;
                    }
                    var world = ClusterManager.Instance.GetWorld(request.Target.World);
                    if (world == null || !world.IsDiscovered || world.IsModuleInterior)
                        throw new InvalidDataException("Target asteroid unavailable");
                    if (request.Kind == WorldRequestKind.View)
                    {
                        if (request.Index < 0 || request.Index >= WorldProtocol.MaterialSlices)
                            throw new InvalidDataException("Invalid asteroid view slice");
                        return WorldProtocol.View(world.id, request.Index, PlanetView.Capture(world, request.Index));
                    }
                    if (request.Kind == WorldRequestKind.Poll)
                    {
                        HostedAsteroid planet;
                        IList<WorldChange> history = planets.TryGetValue(world.id, out planet) ? (IList<WorldChange>)planet.Changes : NoChanges;
                        return WorldProtocol.Changes(world.id, history, request.Index);
                    }
                    if (request.Index != 0) throw new InvalidDataException("Malformed work order");
                    int cell = Cell(request.Target);
                    if (Grid.IsValidCell(cell)) Watch(request.Target);
                    bool accepted = ExecuteWork(request, cell);
                    if (accepted) Show("Host accepted " + request.Kind + " " + request.Work + " " + request.Target);
                    return WorldProtocol.Acknowledge(request, accepted);
                }
                catch (InvalidDataException error) { return WorldProtocol.Failure(error.Message); }
                catch (IOException error) { return WorldProtocol.Failure(error.Message); }
            }

            internal void Watch(WorldCell target)
            {
                int cell = Cell(target);
                if (!Grid.IsValidCell(cell)) return;
                HostedAsteroid planet;
                if (!planets.TryGetValue(target.World, out planet))
                {
                    planet = new HostedAsteroid();
                    planets.Add(target.World, planet);
                }
                if (!planet.Cells.ContainsKey(cell)) planet.Cells.Add(cell, new ObservedCell(cell, target));
            }

            private static bool PendingBuild(int cell)
            {
                for (int i = 0; i < BuildingIds.Length; i++)
                {
                    var entity = WorkAt(cell, (WorkType)(i + (int)WorkType.Ladder));
                    if (entity == null) continue;
                    if (entity.GetComponent<Constructable>() != null) return true;
                    var task = entity.GetComponent<Deconstructable>();
                    if (task != null && task.IsMarkedForDeconstruction()) return true;
                }
                return false;
            }

            private static void Push(HostedAsteroid planet, WorldChange change)
            {
                if (planet.Changes.Count >= WorldProtocol.MaxEvents)
                    throw new InvalidOperationException("World change limit reached | reopen the room");
                planet.Changes.Add(change);
                if (change.Kind == WorldChangeKind.Work)
                    Show("Host work " + change.Work + " " + change.State + " P" + change.Priority + " " + change.Target);
                else
                    Show("Host terrain " + change.Target);
            }

            internal void TickOpeningOnly()
            {
                server.Tick(bytes => OpeningProtocol.Matches(bytes) ? DispatchOpening(bytes) : WorldProtocol.Failure(Waiting));
            }

            internal void Tick(Game game)
            {
                if (steam != null && (!steam.Connected || steam.LobbyId != lobby))
                {
                    host = null;
                    return;
                }

                if (Time.realtimeSinceStartup >= nextObservation)
                {
                    nextObservation = Time.realtimeSinceStartup + 0.1f;
                    foreach (var planet in planets.Values)
                    {
                        Action<WorldChange> publish = change => Push(planet, change);
                        foreach (var observed in planet.Cells.Values) observed.Sample(publish);
                    }
                }
                if (server != null) server.Tick(bytes => Handle(game, bytes));
                else steam.ProcessGameRequests(bytes => Handle(game, bytes));
                if (sent)
                {
                    assigned.Server = server;
                    assigned.Load();
                }
            }

            public void Dispose()
            {
                if (server != null) server.Dispose();
            }
        }

        private sealed class GuestWorld
        {
            private readonly Func<byte[], Task<byte[]>> exchange;
            private readonly Queue<WorldRequest> orders = new Queue<WorldRequest>();
            private readonly Dictionary<int, WorldChange> pendingTerrain = new Dictionary<int, WorldChange>();
            private readonly List<int> rendered = new List<int>();
            private float initialSent126;
            private int initialLoss126;
            private Task<byte[]> request;
            private byte[] checkpoint;
            private byte[] hash;
            private Guid session;
            private int chunk;
            private readonly Dictionary<int, int> cursors = new Dictionary<int, int>();
            private readonly Dictionary<int, int> materialSlices = new Dictionary<int, int>();
            private string path;
            private float nextPoll;
            private WorldRequest pending;
            private bool viewNext;
            private bool stateNext;
            private readonly HashSet<int> observedMovement = new HashSet<int>();
            private float terrainDeadline;
            private bool waitingForGame;

            internal readonly SteamLobby Steam;
            internal readonly ulong LobbyId;

            private readonly bool separate;
            internal bool Continuing;
            private readonly byte common;
            internal GuestWorld(Func<byte[], Task<byte[]>> exchange, SteamLobby steam, bool separate,byte common)
            {
                this.separate = separate;
                this.common=common;
                this.exchange = exchange;
                Steam = steam;
                LobbyId = steam != null ? steam.LobbyId : 0;
            }

            internal void TickTransport()
            {
                if (Steam != null && (!Steam.Connected || Steam.LobbyId != LobbyId))
                    throw new IOException("Steam room disconnected");
                if (waitingForGame || mirrorScene || Time.realtimeSinceStartup < nextPoll) return;
                byte[] bytes;
                try{
                    if(request==null){
                        initialSent126=Time.realtimeSinceStartup;
                        request=exchange(WorldProtocol.Request(checkpoint==null?WorldRequestKind.Info:WorldRequestKind.Chunk,
                            session,checkpoint==null?0:chunk));
                        return;
                    }
                    if(!request.IsCompleted){
                        if(!FourGuest || Time.realtimeSinceStartup-initialSent126<135f)return;
                        request.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                        request=null;throw new TimeoutException();
                    }
                    var completed=request;request=null;
                    bytes=completed.GetAwaiter().GetResult();initialLoss126=0;
                }catch(Exception e){
                    if(!FourGuest || e is InvalidDataException || !(e is IOException || e is TimeoutException ||
                       e is OperationCanceledException || e is System.Net.Sockets.SocketException))throw;
                    initialLoss126=Math.Min(8,initialLoss126+1);nextPoll=Time.realtimeSinceStartup+initialLoss126;
                    if(initialLoss126==1)Show(LocaleGT.T("初始档下载中断，正在从当前分片重试。"));
                    return;
                }
                if (checkpoint == null)
                {
                    int size;
                    try { WorldProtocol.ReadInfo(bytes, out session, out size, out hash); }
                    catch (InvalidDataException error)
                    {
                        if (error.Message != Waiting) throw;
                        nextPoll = Time.realtimeSinceStartup + 1f;
                        return;
                    }
                    checkpoint = new byte[size];
                    return;
                }

                WorldProtocol.ReadChunk(bytes, chunk, checkpoint);chunk++;
                if (chunk <= (checkpoint.Length - 1) / WorldProtocol.ChunkSize) return;
                using (var algorithm = SHA256.Create())
                    if (!Match(hash, algorithm.ComputeHash(checkpoint)))
                        throw new InvalidDataException("Downloaded checkpoint checksum differs");
                if (checkpoint.Length<4 || BitConverter.ToInt32(checkpoint, 0)<=0)
                    throw new InvalidDataException("Invalid checkpoint header");
                if(FourGuest){
                    initialId=session;
                    path=FourPath(session,initialSeat);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    InstallInitial126(path,checkpoint,common);
                    checkpoint=null;waitingForGame=true;
                    LoadFour(path);return;
                }
                if (separate)
                {
                    var assigned = new LocalStart(false, session, Steam, exchange);
                    if(Continuing)assigned.StageSolo();
                    Directory.CreateDirectory(Path.GetDirectoryName(assigned.PathName));
                    using (var output = new FileStream(assigned.PathName, FileMode.CreateNew))
                    {
                        output.Write(checkpoint, 0, checkpoint.Length);
                        output.Flush(true);
                    }
                    MapContent.CheckHeader(assigned.PathName,common);
                    assigned.Load();
                    return;
                }
                path = CachePath("guest");
                using (var file = new FileStream(path, FileMode.CreateNew)) file.Write(checkpoint, 0, checkpoint.Length);
                MapContent.CheckHeader(path,common);
                Show("Verified checkpoint | " + checkpoint.Length + " bytes | entering colony");
                checkpoint = null;
                waitingForGame = loadingMirror = true;
                LoadingOverlay.Load(() => LoadScreen.DoLoad(path));
            }

            private static bool Match(byte[] left, byte[] right)
            {
                if (left.Length != right.Length) return false;
                for (int i = 0; i < left.Length; i++)
                    if (left[i] != right[i]) return false;
                return true;
            }

            internal void Send(WorldCell target, WorldRequestKind operation, WorkType work, byte priority, int material = 0)
            {
                if (!waitingForGame && orders.Count < 128)
                    orders.Enqueue(new WorldRequest { Target = target, Kind = operation, Work = work, Priority = priority, Material = material });
            }

            internal void TickGame()
            {
                if (waitingForGame)
                {
                    if (!SaveLoader.Instance.loadedFromSave ||
                        !string.Equals(SaveLoader.GetActiveSaveFilePath(), path, StringComparison.OrdinalIgnoreCase)) return;
                    SpeedControlScreen.Instance.Pause(false);
                    mirrorScene = true;
                    waitingForGame = loadingMirror = false;
                    Show("Guest joined | local camera | host simulation");
                }
                if (!mirrorScene) return;
                foreach (var entry in pendingTerrain)
                {
                    if ((int)Grid.Element[entry.Key].id != entry.Value.Element) continue;
                    rendered.Add(entry.Key);
                    Show("Guest applied terrain " + entry.Value.Target);
                }
                foreach (int cell in rendered) pendingTerrain.Remove(cell);
                rendered.Clear();
                if (pendingTerrain.Count > 0 && Time.realtimeSinceStartup > terrainDeadline)
                    throw new InvalidOperationException("Paused guest did not apply the host terrain change");

                if (request != null)
                {
                    if (!request.IsCompleted) return;
                    byte[] bytes = request.GetAwaiter().GetResult();
                    request = null;
                    int world = pending.Target.World;
                    if (pending.Kind == WorldRequestKind.View)
                    {
                        var samples = WorldProtocol.ReadView(bytes, world, pending.Index, true);
                        var viewed = ClusterManager.Instance.activeWorld;
                        if (viewed != null && viewed.id == world)
                        {
                            int moved = PlanetView.Apply(viewed, pending.Index, samples);
                            if (moved > 0 && observedMovement.Add(viewed.id))
                                Debug.Log("[Galaxy Native] Guest duplicated positions on W" + viewed.id + " moved=" + moved);
                            materialSlices[world] = (pending.Index + 1) % WorldProtocol.MaterialSlices;
                        }
                    }
                    else if (pending.Kind == WorldRequestKind.Poll)
                    {
                        WorldChange[] changes = WorldProtocol.ReadChanges(bytes, world, pending.Index);
                        var viewed = ClusterManager.Instance.activeWorld;
                        if (viewed != null && viewed.id == world)
                        {
                            foreach (var change in changes) Apply(change);
                            cursors[world] = pending.Index + changes.Length;
                        }
                    }
                    else
                        Show("Host " + (WorldProtocol.ReadAcknowledgement(bytes, pending) ? "accepted " : "rejected ") +
                            pending.Kind + " " + pending.Work + " " + pending.Target);
                    pending = null;
                }
                if (Time.realtimeSinceStartup < nextPoll) return;
                var active = ClusterManager.Instance.activeWorld;
                bool canView = active != null && active.IsDiscovered && !active.IsModuleInterior;
                if (orders.Count > 0 && (!stateNext || !canView))
                {
                    pending = orders.Dequeue();
                    stateNext = true;
                }
                else if (canView)
                {
                    int index;
                    (viewNext ? materialSlices : cursors).TryGetValue(active.id, out index);
                    pending = new WorldRequest { Kind = viewNext ? WorldRequestKind.View : WorldRequestKind.Poll, Index = index,
                        Target = new WorldCell(active.id, 0, 0), Work = WorkType.Dig, Priority = 5 };
                    viewNext = !viewNext;
                    stateNext = false;
                }
                if (pending == null) return;
                nextPoll = Time.realtimeSinceStartup + 0.15f;
                request = exchange(WorldProtocol.Request(pending.Kind, session, pending.Index, pending.Target,
                    pending.Work, pending.Material, pending.Priority));
            }

            private void Apply(WorldChange change)
            {
                int cell = Cell(change.Target);
                if (!Grid.IsValidCell(cell)) throw new InvalidDataException("Unknown target world or cell " + change.Target);
                if (change.Kind == WorldChangeKind.Work)
                {
                    ApplyWork(cell, change);
                    Show("Guest work " + change.Work + " " + change.State + " P" + change.Priority + " " + change.Target);
                    return;
                }
                var element = ElementLoader.FindElementByHash((SimHashes)change.Element);
                if (element == null) throw new InvalidDataException("Unknown terrain element");
                change.Temperature=Heat381.Matter(change.Temperature,element.id,change.Mass,Grid.Element[cell].id==element.id?Grid.Temperature[cell]:0f);
                SimMessages.ReplaceElement(cell, element.id, null, change.Mass, change.Temperature,
                    change.Disease, change.DiseaseCount);
                if (pendingTerrain.Count == 0) terrainDeadline = Time.realtimeSinceStartup + 5f;
                pendingTerrain[cell] = change;
            }
        }
    }
}
