using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static OpeningHost Opening { get; private set; }
        private static OpeningGuest openingGuest;
        private static ulong openingSteam;
        private static bool openingTcp;
        private static float openingStatusAt;
        private static string openingStatus;

        internal static bool WaitingForWorld { get { return openingGuest!=null && (FourGuest || openingGuest.Loading); } }
        internal static bool HasOpeningGuest {get{return openingGuest!=null;}}
        internal static OpeningGuest MapPreviewGuest {
            get{return FourGuest && openingGuest!=null && openingGuest.LobbyPreview?openingGuest:null;}
        }
        internal static bool HasOpeningTcp { get { return openingTcp; } }

        internal static bool CanHostOpeningTcp
        {
            get
            {
                if (PairConfigured || (Game.Instance != null && (Opening == null || !Opening.ResumeCrew)) ||
                    !File.Exists(configPath)) return false;
                using (var reader = File.OpenText(configPath)) return reader.ReadLine() == "host";
            }
        }

        internal static void ToggleOpeningTcp()
        {
            if (openingTcp)
            {
                if (host != null) host.Dispose();
                host = null;
                var retained = Opening == null ? null : Opening.ForNewRoom();
                ResetOpening();
                Opening = retained;
                Show("TCP room closed");
                return;
            }
            try
            {
                RequireSetup();
                StartTcpOpening(ReadConfig("host"));
            }
            catch (Exception error) { Show(error.GetBaseException().Message); }
        }

        internal static void ReturnedToMenu()
        {
            if(FourActive)EndFour();
            CleanupFour();
            Array.Clear(lobbyNames,0,lobbyNames.Length);
            soloChoice=null;soloPage=0;
            if (host != null) host.Dispose();
            host = null;
            guest = null;
            openingGuest = null;
            if (localStart != null && localStart.Server != null) localStart.Server.Dispose();
            localStart = null;
            StopPair(null);
            CancelRetry();
            pairedSteamLobby = closedSteamId = 0;
            closedSteamRoom = null;
            mirrorScene = loadingMirror = false;
            ResetOpening();
            StartMap.EndGeneration();
        }

        private static void StartOpeningRoom()
        {
            // A generated two-world map and its cards belong to this game scene.
            // A new lobby may adopt them, never the previous guest's approvals.
            if (Opening == null) Opening = new OpeningHost();
            if(HasSoloSelection){
                Opening.Continuing=Opening.Split=true;
                Opening.Started();
            }else StartMap.AttachRoom(Opening);
            openingStatusAt = 0;
            openingStatus = null;
        }

        internal static void SteamRoomClosed(ulong old)
        {
            if (old == 0) return;
            if (pairedSteamLobby == old) pairedSteamLobby = 0;
            if (reconnectLobby == old) CancelRetry();
            if (closedSteamId == old) { closedSteamRoom = null; closedSteamId = 0; }
            if (openingGuest != null && openingGuest.Steam != null && openingGuest.Lobby == old){
                if(!ClosingRoom)openingGuest.Release(false);
                openingGuest = null;
            }
            if (guest != null && guest.Steam != null && guest.LobbyId == old){guest=null;if(!ClosingRoom)OpeningGuest.CancelCheckout();}
            if (openingSteam == old && !openingTcp)
            {
                var retained = Opening == null ? null : Opening.ForNewRoom();
                ResetOpening();
                Opening = retained;
            }
            if (host != null && host.InSteamRoom(old)) { host.Dispose(); host = null; }
            if (pair != null && pair.InSteamRoom(old)) StopPair(null);
        }

        private static void ResetOpening()
        {
            openingConfig=null;
            if (Opening != null) StartMap.DetachRoom();
            Opening = null;
            openingTcp = false;
            openingSteam = 0;
            openingStatusAt = 0;
            openingStatus = null;
        }

        internal static void OpeningPeerChanged()
        {
            if (Opening != null && openingSteam != 0) Opening.ForgetGuest();
        }

        internal static bool AllowOpeningAdvance(OpeningPhase phase)
        {
            if (Opening == null) return true;
            try
            {
                bool connected = FourHost || openingTcp ||
                    SteamLobby.Instance != null && SteamLobby.Instance.Connected;
                return Opening.Advance(phase, connected);
            }
            catch (Exception error)
            {
                Show(error.GetBaseException().Message);
                return false;
            }
        }

        private static byte[] DispatchOpening(byte[] request)
        {
            return Opening.Dispatch(request);
        }

        private static void TickOpening(SteamLobby steam)
        {
            if (openingSteam != 0 && (!steam.IsHost || steam.LobbyId != openingSteam)) SteamRoomClosed(openingSteam);
            if (steam.IsHost && !openingTcp && openingSteam == 0)
            {
                openingSteam = steam.LobbyId;
                StartOpeningRoom();
            }

            StartMap.RefreshRoom();
            bool gameStarted = GameReady(Game.Instance) && Game.Instance.GameStarted();
            if (gameStarted && Opening != null) Opening.Started();
            if (openingTcp && host != null && !gameStarted) host.TickOpeningOnly();
            if (steam.IsHost && host == null)
                steam.ProcessGameRequests(bytes => OpeningProtocol.Matches(bytes) && Opening != null
                    ? DispatchOpening(bytes) : WorldProtocol.Failure(Waiting));

            if (openingGuest != null && openingGuest.Steam != null &&
                (!steam.Connected || openingGuest.Lobby != steam.LobbyId)){
                openingGuest.Release(false);
                openingGuest=null;
            }
            if (steam.Connected && !steam.IsHost && openingGuest == null && guest == null && !mirrorScene && Game.Instance == null &&
                (closedSteamRoom != steam || closedSteamId != steam.LobbyId))
                openingGuest = new OpeningGuest(steam.Request, steam);
            if (openingGuest == null) return;
            try
            {
                if(openingGuest.Leaving){openingGuest.NotifyTcpLeave();LeaveOpeningGuest();return;}
                if (!openingGuest.Tick()) { openingGuest.SyncFrontend(); return; }
                openingGuest.Release(true);
                guest = new GuestWorld(openingGuest.Exchange, openingGuest.Steam, openingGuest.Split,openingGuest.Common){Continuing=openingGuest.Continuing};
                openingGuest = null;
                Show("开局已确定，正在请求殖民地检查点。");
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Galaxy UI] "+error);
                LeaveOpeningGuest();
                Show(error.GetBaseException().Message);
            }
        }

        private static void LeaveOpeningGuest()
        {
            if (openingGuest == null) return;
            openingGuest.Release(false);
            if (openingGuest.Steam != null)
            {
                closedSteamRoom = openingGuest.Steam;
                closedSteamId = openingGuest.Lobby;
                openingGuest.Steam.LeaveOpeningRoom();
            }
            openingGuest = null;
            openingConfig=null;
        }

        internal static bool OpeningGui()
        {
            if(FourSave)return false;
            if(FourActive && openingGuest==null && (mirrorScene || fourPlaying || FourGuest))return false;
            if (openingGuest != null)
            {
                if(FourGuest && (openingGuest.LobbyPreview || openingGuest.WaitingInLobby))return false;
                openingGuest.Draw();
                return true;
            }
            if(FourHost && Opening!=null && Opening.Common==0)return false;
            StartMap.Draw();
            if (Opening != null && (Game.Instance == null || !Game.Instance.GameStarted()))
            {
                if (Time.realtimeSinceStartup >= openingStatusAt)
                {
                    openingStatus = Opening.Status();
                    openingStatusAt = Time.realtimeSinceStartup + 0.4f;
                }
                if(FourHost){
                    StartMap.HostHeader(Opening.EditingMap,openingStatus??"等待队友确认");
                    return true;
                }
                GUI.Box(new Rect(12, 12, 550, 32), openingStatus ?? "Galaxy Together");
                if (Opening.Common!=0 && (!FourHost || Game.Instance==null && !Opening.EditingMap))GUI.Box(new Rect(12,82,550,30),MapContent.Label(Opening.Common));
                if (openingTcp && GUI.Button(new Rect(568, 12, 122, 32), "关闭 TCP 房间")) ToggleOpeningTcp();
            }
            return false;
        }
    }
}
