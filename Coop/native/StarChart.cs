using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static bool ChartVisible(WorldContainer world)
        {
            var entity=world==null?null:world.GetComponent<ClusterGridEntity>();
            return entity!=null && ClusterGrid.Instance!=null && ClusterGrid.Instance.IsCellVisible(entity.Location);
        }

        // A subscribed world may already have a terrain replica without a local observation.
        // Do not make it a discovered world on load just because it has a peer owner.
        [HarmonyPatch(typeof(WorldContainer),"SetDiscovered")]
        private static class LocalSight
        {
            private static bool Prefix(WorldContainer __instance)
            {
                if(SaveGame.Instance==null || __instance.IsModuleInterior)return true;
                var mark=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                return !PeerPlanet(mark,__instance.id) || mark.Planet==__instance.id || ChartVisible(__instance);
            }
        }

        // Host advances guest freight with a real vanilla traveler. Its launch world
        // stays on the pod through reload, so the host must not gain sight from that route.
        private static bool ForeignPayload(Component obj)
        {
            if(SaveGame.Instance==null)return false;
            var origin=obj.GetComponent<TransitOrigin>();
            return origin!=null && PeerPlanet(SaveGame.Instance.GetComponent<SubscribedPlanet>(),origin.Source);
        }
        [HarmonyPatch(typeof(ClusterTraveler),"ForceRevealLocation")]
        private static class BlockForeignSight
        {
            private static bool Prefix(ClusterTraveler __instance){return !ForeignPayload(__instance);}
        }
        [HarmonyPatch(typeof(ClusterMapScreen),"GetRevealLevel")]
        private static class HideForeignFreight
        {
            private static void Postfix(ClusterGridEntity __0,ref ClusterRevealLevel __result)
            {
                if(__0.Layer==EntityLayer.Payload && ForeignPayload(__0) && !ClusterGrid.Instance.IsCellVisible(__0.Location))
                    __result=ClusterRevealLevel.Hidden;
            }
        }
        private sealed partial class PairRoom
        {
            private AxialI[] chart;
            private static Dictionary<AxialI,float> RevealPoints()
            {
                var fog=SaveGame.Instance.GetSMI<ClusterFogOfWarManager.Instance>();
                return (Dictionary<AxialI,float>)AccessTools.Field(typeof(ClusterFogOfWarManager.Instance),
                    "m_revealPointsByCell").GetValue(fog);
            }

            // Never export the debug RevealFogOfWar override, a telescope target, or partial points.
            private void CaptureChart(byte[] data)
            {
                var points=RevealPoints();
                float value;
                for(int i=0;i<chart.Length;i++){
                    if(!points.TryGetValue(chart[i],out value) || value<TUNING.ROCKETRY.CLUSTER_FOW.POINTS_TO_REVEAL)continue;
                    int bit=catalog.Length+i;
                    data[80+bit/8]|=(byte)(1<<(bit%8));
                }
            }

            private void LearnCell(AxialI cell)
            {
                var points=RevealPoints();
                // RevealLocation and PeekLocation also change surrounding cells.
                points[cell]=TUNING.ROCKETRY.CLUSTER_FOW.POINTS_TO_REVEAL;
                learnedHex="("+cell.q+", "+cell.r+")";
                Game.Instance.BoxingTrigger((int)GameHashes.ClusterFogOfWarRevealed,cell);
            }
        }
    }
}
