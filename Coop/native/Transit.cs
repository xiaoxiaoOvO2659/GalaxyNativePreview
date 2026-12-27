using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    [KSerialization.SerializationConfig(KSerialization.MemberSerialization.OptIn)]
    public sealed class TransitOrigin:KMonoBehaviour,ISaveLoadable
    {
        [KSerialization.Serialize] public int Source=-1;
        [KSerialization.Serialize] public int IntendedWorld=-1;
        [KSerialization.Serialize] public string Transfer;
        [KSerialization.Serialize] public int RescueTarget=-1;
        [KSerialization.Serialize] public bool Queued,Descending;
        internal void Stamp(int world)
        {
            Source=world;
            Transfer=Guid.NewGuid().ToString();
            Queued=Descending=false;
        }
    }

    public sealed partial class NativeMod
    {
        [HarmonyPatch(typeof(RailGunPayloadConfig),"CreatePrefab")]
        private static class FreightOrigin
        {
            private static void Postfix(GameObject __result){__result.AddOrGet<TransitOrigin>();}
        }
        [HarmonyPatch(typeof(PioneerLanderConfig),"CreatePrefab")]
        private static class PioneerOrigin
        {
            private static void Postfix(GameObject __result){__result.AddOrGet<TransitOrigin>();}
        }
        [HarmonyPatch(typeof(RailGunPayload.StatesInstance),"Launch")]
        private static class StampFreight
        {
            private static void Prefix(RailGunPayload.StatesInstance __instance,AxialI __0,AxialI __1)
            {
                if(!SplitFlight())return;
                var origin=__instance.gameObject.GetComponent<TransitOrigin>();
                origin.Stamp(ClusterUtil.GetAsteroidWorldIdAtLocation(__0));
                origin.IntendedWorld=ClusterUtil.GetAsteroidWorldIdAtLocation(__1);
            }
        }
        [HarmonyPatch(typeof(JettisonableCargoModule.StatesInstance),"FinalDeploy")]
        private static class StampPioneer
        {
            private static bool Prefix(JettisonableCargoModule.StatesInstance __instance,Storage ___landerContainer,int ___landerPlacementCell,out GameObject __state)
            {
                __state=null;
                if(!SplitFlight())return true;
                var lander=___landerContainer.FindFirst(PioneerLanderConfig.ID) ?? ___landerContainer.FindFirst(ScoutLanderConfig.ID);
                if(lander==null || !Grid.IsValidCell(___landerPlacementCell)){
                    Show("着陆舱或落点无效，暂停部署");return false;
                }
                var craft=__instance.gameObject.GetComponent<RocketModuleCluster>().CraftInterface;
                int source=craft.GetComponent<FlightIdentity>().Source;
                var ship=craft.GetComponent<Clustercraft>();
                if(OfflineGuest()?!CanDropOffline(ship,Grid.WorldIdx[___landerPlacementCell]):!pair.CanUseShip(ship)){
                    Show("着陆舱出发星球未确认，暂停部署");return false;
                }
                lander.GetComponent<TransitOrigin>().Stamp(source);
                __state=lander;
                return true;
            }
            private static void Postfix(GameObject __state,int ___landerPlacementCell)
            {
                if(__state==null)return;
                var lane=FreightFor(Grid.WorldIdx[___landerPlacementCell]);
                if(lane==null || !lane.PeerDestination(Grid.WorldIdx[___landerPlacementCell]))return;
                // The original module transfers its rover after removing the lander from storage.
                // The stored->landing transition can occur before that transfer or on the next tick.
                var mark=__state.GetComponent<TransitOrigin>();
                mark.Descending=true;
                lane.AtBoundary(__state);
                Debug.Log("[Galaxy Transit] deployed "+__state.name+" cell="+Grid.PosToCell(__state)+" target="+___landerPlacementCell);
            }
        }
        private static bool PeerPlanet(SubscribedPlanet marker,int id)
        {
            if(marker==null || !marker.Crewless || id<0)return false;
            if(marker.FourHomes!=null){
                int seat=SeatOf(marker,id);
                return seat>=0 && seat!=marker.FourSeat;
            }
            return IsOriginalPeer(marker,id)^Reassigned(marker,id);
        }
        private sealed partial class PairRoom
        {
            internal bool LocalPlanet(int id)
            {
                var world=ClusterManager.Instance.GetWorld(id);
                return world!=null && !world.IsModuleInterior && !PeerPlanet(replica,id) &&
                    ((fourCodec && SeatOf(replica,id)==replica.FourSeat) || id==LocalWorld || Reassigned(replica,id) || PendingColony(replica,id) || (savedClaims!=null && Array.IndexOf(savedClaims,id)>=0));
            }
            internal bool PeerDestination(int id)
            {
                var world=ClusterManager.Instance.GetWorld(id);
                return world!=null && !world.IsModuleInterior && (!fourLane || SeatOf(replica,id)==peerSeat) && binding.IsCrewless(id) && !Owns(id);
            }
            private struct RouteIds
            {
                internal readonly int From,To;
                internal RouteIds(int from,int to){From=from;To=to;}
                public override string ToString(){return "W"+From+" -> W"+To;}
            }
            private RouteIds CheckedRoute(int from,int to,bool inbound)
            {
                var route=new RouteIds(from,to);
                if(fourLane && (laneSession==null || laneSession.Disputed(from) || laneSession.Disputed(to)))throw new InvalidDataException("跨星交割归属无效 "+route);
                if(from==to || !LocalPlanet(inbound?to:from) || !PeerDestination(inbound?from:to))
                    throw new InvalidDataException("跨星交割归属无效 "+route);
                return route;
            }
            private RouteIds ReadRoute(byte[] frame,bool inbound)
            {
                if(frame==null || frame.Length<12)throw new InvalidDataException("缺失跨星路线");
                return CheckedRoute(BitConverter.ToInt32(frame,0),BitConverter.ToInt32(frame,4),inbound);
            }
            private void CheckManifest(byte[] frame,bool inbound)
            {
                var route=ReadRoute(frame,inbound);
                if(IsPipe(frame)){CheckWarpRoute(route,inbound);UnpackPipe(frame,route);return;}
                if(IsPassage(frame)){
                    CheckWarpRoute(route,inbound);
                    if(frame.Length<20 || frame.Length>CabinLimit-16)throw new IOException("传送人员长度异常");
                    return;
                }
                if(IsOrbital(frame)){ReadOrbit(frame,route);return;}
                if(IsDock(frame)){ReadShipment(frame);return;}
                if(IsBoard(frame)){ReadBoard(frame);return;}
                ValidateTransfer(frame,route.From,route.To);
            }
            private RouteIds Departure(GameObject obj)
            {
                var ship=obj.GetComponent<Clustercraft>();
                if(ship!=null){
                    int pad=landingPads[obj];
                    return CheckedRoute(ship.GetComponent<FlightIdentity>().Source,Grid.WorldIdx[pad],false);
                }
                var origin=obj.GetComponent<TransitOrigin>();
                if(origin==null)throw new InvalidDataException("缺失发射记录");
                int target=origin.RescueTarget>=0?origin.RescueTarget:IsDropLander(obj)?
                    obj.GetMyWorldId():obj.GetComponent<ClusterDestinationSelector>().GetDestinationWorld();
                if(origin.IntendedWorld>=0 && origin.IntendedWorld!=target)
                    throw new InvalidDataException("发射记录与货舱目标不一致，已暂停交割");
                return CheckedRoute(origin.Source,target,false);
            }
            private GameObject ReceiveGoods(byte[] data)
            {
                var route=ReadRoute(data,true);
                if(IsOrbital(data))return ReceiveOrbit(data,route);
                return Land(DecodeCargo(data,route.From,route.To),route);
            }
        }
    }
}
