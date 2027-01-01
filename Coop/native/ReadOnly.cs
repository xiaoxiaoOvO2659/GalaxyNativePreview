using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Authority follows the saved owner, including while disconnected. Do
        // not infer it from crew count, camera position or the live connection.
        private static bool ReadOnlyWorld(int id)
        {
            if(id<0 || SaveGame.Instance==null || KMonoBehaviour.isLoadingScene)return false;
            return PeerPlanet(SaveGame.Instance.GetComponent<SubscribedPlanet>(),id);
        }
        // Filter before ONI groups same-title notices. Keep the original manager,
        // status icons and notification lifetime intact, even while inspecting a peer.
        private static readonly HashSet<Notification> hiddenNotices=new HashSet<Notification>();
        private static readonly List<Notification> reviewNotices=new List<Notification>();
        private static float nextNoticeCheck;
        // Death/destruction can remove the transform before the screen drains its queue.
        // Remember only the world number, never keep a dead notifier or notification alive.
        private sealed class NoticeOrigin { internal int World; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Notification,NoticeOrigin> noticeOrigins =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Notification,NoticeOrigin>();
        private static int NoticeWorld(Notification n){
            if(n==null || n is MessageNotification || Grid.WorldIdx==null || Grid.WidthInCells<=0)return -1;
            if(n.Type==NotificationType.Event || n.customNotificationID==LargeImpactorNotificationMonitor.NOTIFICATION_PREFAB_ID ||
               n.titleText==(string)STRINGS.MISC.NOTIFICATIONS.LARGE_IMPACTOR_GEYSER_ERUPTION.NAME ||
               n.titleText==(string)STRINGS.BUILDING.STATUSITEMS.TEMPORAL_TEAR_OPENER_READY.NOTIFICATION)return -1;
            var origin=n.Notifier!=null?n.Notifier.transform:n.clickFocus;
            // Tutorial positions its shared notifier at a printing pod, regardless of alert source.
            if(origin!=null && Tutorial.Instance!=null && origin==Tutorial.Instance.transform && n.clickFocus==origin)return -1;
            var scope=n.tooltipData as WorldContainer ?? n.customClickData as WorldContainer;
            if(scope!=null)return scope.id;
            if(origin==null)return -1;
            var obj=origin.gameObject;
            if((Game.Instance!=null && obj==Game.Instance.gameObject) || (SaveGame.Instance!=null && obj==SaveGame.Instance.gameObject) ||
               (ClusterManager.Instance!=null && obj==ClusterManager.Instance.gameObject)){
                if(n.clickFocus==null || n.clickFocus==origin)return -1;
                obj=n.clickFocus.gameObject;
            }
            var world=obj.GetComponent<WorldContainer>();
            if(world!=null)return world.id;
            int cell=Grid.PosToCell(obj);
            return Grid.IsValidCell(cell) && cell<Grid.WorldIdx.Length && Grid.WorldIdx[cell]!=255 ? (int)Grid.WorldIdx[cell] : -1;
        }
        private static bool ForeignNotice(Notification n,SubscribedPlanet m){
            if(n==null || m==null || !m.Crewless)return false;
            int id=NoticeWorld(n);
            NoticeOrigin saved;
            if(id<0 && noticeOrigins.TryGetValue(n,out saved))id=saved.World;
            return PeerPlanet(m,id);
        }
        [HarmonyPatch(typeof(NotificationManager),"AddNotification")]
        private static class ScopeNoticeAtSource {
            private static bool Prefix(Notification __0){
                if(__0==null || SaveGame.Instance==null)return true;
                var m=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(m==null || !m.Crewless)return true;
                noticeOrigins.Remove(__0);
                int id=NoticeWorld(__0);
                if(id<0)return true;
                // Transient peer events have no state to restore. Persistent alarms
                // still follow their source when ownership changes.
                if(__0.expires && !KMonoBehaviour.isLoadingScene && PeerPlanet(m,id))return false;
                noticeOrigins.Add(__0,new NoticeOrigin{World=id});
                return true;
            }
        }
        // LogicAlarm also pauses and moves the camera outside NotificationManager.
        [HarmonyPatch(typeof(LogicAlarm),"OnLogicValueChanged")]
        private static class LocalLogicAlarm {
            private static bool Prefix(LogicAlarm __instance){
                if(SaveGame.Instance==null || Grid.WorldIdx==null || Grid.WidthInCells<=0)return true;
                int cell=Grid.PosToCell(__instance.gameObject);
                return !Grid.IsValidCell(cell) || cell>=Grid.WorldIdx.Length || Grid.WorldIdx[cell]==255 ||
                    !PeerPlanet(SaveGame.Instance.GetComponent<SubscribedPlanet>(),Grid.WorldIdx[cell]);
            }
        }
        [HarmonyPatch(typeof(NotificationScreen),"AddNotification")]
        private static class LocalNotices {
            private static bool Prefix(Notification __0){
                if(SaveGame.Instance==null || KMonoBehaviour.isLoadingScene ||
                    !ForeignNotice(__0,SaveGame.Instance.GetComponent<SubscribedPlanet>()))return true;
                hiddenNotices.Add(__0);
                return false;
            }
        }
        [HarmonyPatch(typeof(NotificationScreen),"RemovePendingNotification")]
        private static class ForgetNotice {
            private static void Prefix(Notification __0){hiddenNotices.Remove(__0);}
        }
        [HarmonyPatch(typeof(NotificationScreen),"DestroyInstance")]
        private static class ClearNoticeScope {
            private static void Prefix(){hiddenNotices.Clear();reviewNotices.Clear();nextNoticeCheck=0;}
        }
        [HarmonyPatch(typeof(NotificationScreen),"Update")]
        private static class RefreshNoticeScope {
            private static void Postfix(NotificationScreen __instance,List<Notification> ___notifications){
                if(Time.realtimeSinceStartup<nextNoticeCheck || SaveGame.Instance==null || KMonoBehaviour.isLoadingScene)return;
                nextNoticeCheck=Time.realtimeSinceStartup+0.5f;
                var m=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(m==null || !m.Crewless)return;
                reviewNotices.Clear();
                reviewNotices.AddRange(hiddenNotices);
                foreach(var n in reviewNotices){
                    if(!hiddenNotices.Contains(n))continue;
                    if((n.Notifier==null && n.clickFocus==null) ||
                       (n.expires && KTime.Instance!=null && KTime.Instance.UnscaledGameTime-n.Time>__instance.lifetime)){
                        hiddenNotices.Remove(n);n.Clear();
                    }else if(!ForeignNotice(n,m)){
                        hiddenNotices.Remove(n);__instance.AddNotification(n);
                    }
                }
                reviewNotices.Clear();
                for(int i=___notifications.Count-1;i>=0;i--){
                    var n=___notifications[i];
                    if(!ForeignNotice(n,m))continue;
                    __instance.RemovePendingNotification(n);
                    hiddenNotices.Add(n);
                }
            }
        }
        private static bool InspectingSubscription()
        {
            return ClusterManager.Instance!=null && ReadOnlyWorld(ClusterManager.Instance.activeWorldId);
        }
        [ThreadStatic] private static bool restoringScene;
        private static bool ProtectedCell(int cell)
        {
            return !restoringScene && Grid.IsValidCell(cell) && Grid.WorldIdx!=null && ReadOnlyWorld(Grid.WorldIdx[cell]);
        }
        private static bool ProtectedTarget(GameObject obj)
        {
            return obj!=null && !restoringScene && !KMonoBehaviour.isLoadingScene &&
                SaveGame.Instance!=null && Grid.WidthInCells>0 && ProtectedCell(Grid.PosToCell(obj));
        }

        [HarmonyPatch(typeof(PlayerController),"ActivateTool")]
        private static class InspectOnly
        {
            private static bool Prefix(InterfaceTool __0)
            {
                return __0==null || __0 is SelectTool || (Assisting() && (__0 is DisconnectTool || __0 is DigTool || __0 is CancelTool || __0 is DeconstructTool || __0 is BaseUtilityBuildTool || __0 is PrebuildTool || __0 is BuildTool)) || (choosingDrop && __0 is PlaceTool) || !InspectingSubscription();
            }
        }

        [HarmonyPatch(typeof(ToolMenu),"ChooseTool")]
        private static class NoToolShortcut
        {
            private static bool Prefix(object __0){return __0==null || !InspectingSubscription() ||
                (Assisting() && __0 is ToolMenu.ToolInfo && AssistToolName(((ToolMenu.ToolInfo)__0).toolName));}
        }

        [HarmonyPatch(typeof(ClusterManager),"SetActiveWorld")]
        private static class CancelCarriedTool
        {
            internal static void Prefix(int __0)
            {
                var player=PlayerController.Instance;
                if(!ReadOnlyWorld(__0) || player==null || SelectTool.Instance==null)return;
                player.CancelDragging();
                if(ToolMenu.Instance!=null)ToolMenu.Instance.ClearSelection();
                if(player.ActiveTool!=SelectTool.Instance)player.ActivateTool(SelectTool.Instance);
            }
        }

        [HarmonyPatch(typeof(UserMenu),"AppendToScreen")]
        private static class NoRemoteActions
        {
            private static bool Prefix(GameObject __0){return !ProtectedTarget(__0);}
        }
        [HarmonyPatch(typeof(UserMenuScreen),"RefreshPrioritizable")]
        private static class NoRemotePriority
        {
            private static bool Prefix(GameObject ___selected){return !ProtectedTarget(___selected);}
        }
        [HarmonyPatch(typeof(UserMenuScreen),"OnKeyDown")]
        private static class NoRemoteActionShortcut
        {
            private static bool Prefix(GameObject ___selected){return !ProtectedTarget(___selected);}
        }
        [HarmonyPatch(typeof(TreeFilterable),"UpdateFilters")]
        private static class NoRemoteFilterEdit
        {
            private static bool Prefix(TreeFilterable __instance){return !ProtectedTarget(__instance.gameObject);}
        }
        [HarmonyPatch(typeof(DetailsScreen),"UpdateTitle")]
        private static class NoRemoteRename
        {
            private static void Postfix(DetailsScreen __instance,EditableTitleBar ___TabTitle)
            {
                if(___TabTitle!=null && ProtectedTarget(__instance.target))___TabTitle.SetUserEditable(false);
            }
        }

        // Keep the native info tabs and selection. Only freeze the building's
        // editable side panels, which the game reuses across selections.
        [HarmonyPatch(typeof(DetailsScreen),"Refresh")]
        private static class InspectDetails
        {
            private sealed class Lock
            {
                internal CanvasGroup Group;
                internal bool Interactive,Raycasts;
            }
            private static readonly List<Lock> locked=new List<Lock>();
            private static void Prefix()
            {
                foreach(var item in locked){
                    if(item.Group==null)continue;
                    item.Group.interactable=item.Interactive;
                    item.Group.blocksRaycasts=item.Raycasts;
                }
                locked.Clear();
            }
            private static void Postfix(DetailsScreen __instance)
            {
                if(!ProtectedTarget(__instance.target))return;
                for(int i=0;i<__instance.SideScreensCount;i++){
                    var panel=__instance.GetSideScreen(i).screenInstance;
                    if(panel==null || !panel.gameObject.activeSelf)continue;
                    var group=panel.gameObject.AddOrGet<CanvasGroup>();
                    locked.Add(new Lock{Group=group,Interactive=group.interactable,Raycasts=group.blocksRaycasts});
                    group.interactable=false;
                    group.blocksRaycasts=false;
                }
            }
        }
    }
}
