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
                return __0==null || __0 is SelectTool || (choosingDrop && __0 is PlaceTool) || !InspectingSubscription();
            }
        }

        [HarmonyPatch(typeof(ToolMenu),"ChooseTool")]
        private static class NoToolShortcut
        {
            private static bool Prefix(object __0){return __0==null || !InspectingSubscription();}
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
