using System;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static bool ClosingRoom;
        // ForceStopGame zeroes the grid and stops Sim. Unbind while scene objects
        // still exist, but never interrupt the separate checkpoint load path.
        internal static void CloseForExit(){
            if(ClosingRoom)return;
            ClosingRoom=true;
            if(!FourActive && pair==null && host==null && guest==null && openingGuest==null && Opening==null &&
               !HasRetry && (SteamLobby.Instance==null || !SteamLobby.Instance.HasLobby))return;
            Debug.Log("[Galaxy Exit] stopping room before scene shutdown");
            OpeningGuest.Active=null;
            try{
                if(SteamLobby.Instance!=null)SteamLobby.Instance.EndSession();
                if(openingGuest!=null)openingGuest.NotifyTcpLeave();
            }catch(Exception error){Debug.LogWarning("[Galaxy Exit] leave notification: "+error);}
            try{
                ReturnedToMenu();
                Debug.Log("[Galaxy Exit] room closed before scene shutdown");
            }catch(Exception error){Debug.LogWarning("[Galaxy Exit] "+error);}
        }
        [HarmonyPatch(typeof(PauseScreen),"TriggerQuitGame")]
        private static class ExitToMenu {private static void Prefix(){CloseForExit();}}
        [HarmonyPatch(typeof(App),"Quit",new Type[0])]
        private static class ExitToDesktop {private static void Prefix(){CloseForExit();}}
        [HarmonyPatch(typeof(Game),"OnApplicationQuit")]
        private static class WindowExit {private static void Prefix(){CloseForExit();}}
    }
    public sealed partial class SteamLobby
    {
        // SteamManager.Initialized uses a lazy Instance getter. During teardown it
        // can construct another manager after SteamAPI.Shutdown.
        private bool CanLeaveAtShutdown(){
            if(!started)return false;
            var live=AccessTools.Field(typeof(SteamManager),"s_instance").GetValue(null) as SteamManager;
            return live!=null && (bool)AccessTools.Field(typeof(SteamManager),"m_bInitialized").GetValue(live)
                && Steamworks.SteamUser.BLoggedOn();
        }
        private void OnApplicationQuit(){NativeMod.CloseForExit();}
        internal void EndSession(){
            if(HasLobby || working)ResetRoom("已退出联机",CanLeaveAtShutdown());
        }
    }
}
