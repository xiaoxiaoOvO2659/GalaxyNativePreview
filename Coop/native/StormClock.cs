using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using Klei.AI;
using UnityEngine;
using Interceptor=ClusterMapLongRangeMissile.StatesInstance;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private const string SeasonPrefix="@season/";
        private static bool drivingSky;
        private static bool PeerInterceptor(Interceptor missile)
        {
            if(missile==null || missile.exploded)return false;
            var target=missile.sm.targetObject.Get(missile);
            var mark=target==null?null:target.GetComponent<ShowerIdentity>();
            return mark!=null && PeerPlanet(SkyMarker(),mark.Target);
        }

        // Idle missiles normally check once per host simulation second. Use the same
        // vanilla predicate on the destination clock, including while the host is paused.
        [HarmonyPatch(typeof(ClusterMapLongRangeMissile),"HitTarget")]
        private static class OwnerContact
        {
            private static bool Prefix(Interceptor __0){return drivingSky || !PeerInterceptor(__0);}
        }

        private sealed partial class PairRoom
        {
            private double lastStormTime=-1,stormRemainder;
            private int contactTicks;
            private float lastSample393=-1,nextClockWarning393;
            private void ResetOwnerClock393(){
                lastStormTime=-1;lastSample393=-1;
                stormRemainder=0;contactTicks=0;
            }
            private void ClockWarning393(string reason){
                float now=Time.realtimeSinceStartup;
                if(now<nextClockWarning393)return;
                nextClockWarning393=now+30;
                Debug.LogWarning("[Galaxy OwnerClock] P"+(peerSeat+1)+" "+reason+"; waiting for consecutive samples");
            }
            private void RegisterSeason(Guid id,int world,string order)
            {
                var parts=order.Substring(SeasonPrefix.Length).Split('/');
                if(parts.Length!=2)throw new InvalidDataException("未知陨石季请求");
                var season=Db.Get().GameplaySeasons.TryGet(parts[0]) as MeteorShowerSeason;
                var kind=StormType(parts[1],world);
                if(season==null || !(season.clusterTravelDuration>0) || !season.events.Contains(kind) ||
                    !Game.IsCorrectDlcActiveForCurrentSave(season) || !kind.IsAllowed() ||
                    !ClusterManager.Instance.GetWorld(world).GetSeasonIds().Contains(season.Id))
                    throw new InvalidDataException("陨石季与目标星球不一致");
                // No second season roll on the host. Its native trajectory is the public
                // object, keyed by the owner's durable request, not by the event type.
                importingStorm=true;
                try{
                    var e=GameplayEventManager.Instance.StartNewEvent(kind,world,season.AdditionalEventInstanceSetup);
                    var obj=Cloud(e);
                    if(obj==null)throw new InvalidDataException("未建立陨石航迹");
                    obj.GetComponent<ShowerIdentity>().Id=id.ToString();
                    Debug.Log("[Galaxy Sky] owner season W"+world+" "+kind.Id+" "+id);
                }finally{importingStorm=false;}
            }

            private void ReceiveStormTime(double time)
            {
                // This sample is not a resource receipt. A reload, long gap or
                // disconnected clock must never start a resource settlement.
                float now=Time.realtimeSinceStartup;
                if(!(time>=0 && time<double.PositiveInfinity)){
                    ResetOwnerClock393();ClockWarning393("invalid sample");return;
                }
                if(!freightReady || (fourLane && (four==null || !four.SettlementOnline(peerSeat)))){
                    ResetOwnerClock393();return;
                }
                double elapsed=time-lastStormTime;
                if(lastStormTime<0 || lastSample393<0 || now-lastSample393>10f || elapsed< -0.001 || elapsed>120){
                    if(lastStormTime>=0)ClockWarning393("resync delta="+elapsed);
                    ResetOwnerClock393();lastStormTime=time;lastSample393=now;return;
                }
                lastSample393=now;
                if(elapsed<=0)return;
                lastStormTime=time;
                stormRemainder+=elapsed;
                int ticks=(int)Math.Floor((stormRemainder+0.0001)/0.2);
                if(ticks==0)return;
                stormRemainder-=ticks*0.2;
                var storms=ActiveStorms().Where(e=>PeerDestination(e.worldId)).Select(Cloud)
                    .Where(o=>o!=null).Select(o=>o.GetComponent<ClusterTraveler>()).ToList();
                var impact=ImpactObject();
                if(impact!=null && replica.ImpactResult==0 && PeerDestination(replica.ImpactWorld)){
                    var route=impact.GetSMI<ClusterMapLargeImpactor.Instance>();
                    if(!impactPeer112 && route!=null && route.DestinationWorldID==replica.ImpactWorld)
                        storms.Add(impact.GetComponent<ClusterTraveler>());
                }
                // Missiles still fly on the owner's clock, even when the impactor
                // itself is published by that owner instead of replayed on P1.
                if(storms.Count==0 && (!impactPeer112 || impact==null || !PeerDestination(replica.ImpactWorld)))return;
                var missiles=ClusterGrid.Instance.cellContents.Values.SelectMany(c=>c)
                    .OfType<ClusterMapLongRangeMissileGridEntity>().Where(o=>o!=null)
                    .Select(o=>o.GetSMI<Interceptor>()).Where(PeerInterceptor)
                    .Where(m=>!fourLane || PeerDestination(m.sm.targetObject.Get(m).GetComponent<ShowerIdentity>().Target)).ToList();
                drivingSky=true;
                try{
                    for(int i=0;i<ticks;i++){
                        bool check=++contactTicks>=5;
                        if(check)contactTicks=0;
                        foreach(var t in storms)if(t!=null && t.IsTraveling())t.Sim200ms(0.2f);
                        foreach(var missile in missiles){
                            if(!PeerInterceptor(missile))continue;
                            missile.GetComponent<ClusterTraveler>().Sim200ms(0.2f);
                            if(check && missile.IsInsideState(missile.sm.travelling.idle) &&
                                ClusterMapLongRangeMissile.HitTarget(missile))
                                missile.GoTo(missile.sm.contact);
                        }
                    }
                }finally{drivingSky=false;}
            }
        }
    }
}
