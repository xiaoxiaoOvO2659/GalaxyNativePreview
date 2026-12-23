using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static bool acceptingTear,showingTearVictory;
        private static TemporalTear CurrentTear()
        {
            return ClusterManager.Instance.GetClusterPOIManager().GetTemporalTear();
        }
        private static string TearOrder(TemporalTear tear,string action)
        {
            return string.Format(CultureInfo.InvariantCulture,"@tear/{0}/{1}/{2}",action,tear.Location.r,tear.Location.q);
        }

        // The opener re-enters its final state on load. Do not replay its reveal
        // callback for a subscribed world or an already-open team tear.
        [HarmonyPatch(typeof(TemporalTearOpener.Instance),"OpenTemporalTear")]
        private static class LocalBeam
        {
            private static bool Prefix(TemporalTearOpener.Instance __instance)
            {
                if(!SplitFlight())return true;
                var world=__instance.GetMyWorldId();
                var tear=CurrentTear();
                if(tear==null || tear.IsOpen() || PeerPlanet(SkyMarker(),world) ||
                    !string.IsNullOrEmpty(SkyMarker().TearRequest))return false;
                if(PublicRoom!=null && PublicRoom.SkyOnline() && PublicRoom.LocalPlanet(world))return true;
                // Connection lost during the five-second animation. Keep the charge
                // and allow the owner to retry after reconnecting.
                __instance.GoTo((TemporalTearOpener.State)AccessTools.Field(typeof(TemporalTearOpener),"ready").GetValue(__instance.sm));
                Show("开启器已保留充能，请在联机恢复后重新发射");
                return false;
            }
        }
        [HarmonyPatch(typeof(TemporalTearOpener.Instance),"SidescreenButtonInteractable")]
        private static class BeamReady
        {
            private static void Postfix(TemporalTearOpener.Instance __instance,ref bool __result)
            {
                if(!__result || !SplitFlight())return;
                var tear=CurrentTear();
                __result=tear!=null && !tear.IsOpen() && string.IsNullOrEmpty(SkyMarker().TearRequest) &&
                    PublicRoom!=null && PublicRoom.SkyOnline() && PublicRoom.LocalPlanet(__instance.GetMyWorldId());
            }
        }
        [HarmonyPatch(typeof(ClusterPOIManager),"OpenTemporalTear")]
        private static class ClaimTear
        {
            private static bool Prefix(ClusterPOIManager __instance,int __0,ref bool __state)
            {
                if(!SplitFlight() || acceptingTear)return true;
                var tear=__instance.GetTemporalTear();
                var mark=SkyMarker();
                if(tear==null || tear.IsOpen() || PeerPlanet(mark,__0) || !string.IsNullOrEmpty(mark.TearRequest))return false;
                if(PublicRoom==null || !PublicRoom.SkyOnline() || !PublicRoom.LocalPlanet(__0)){
                    Show("裂口开启需要在线并由本星球执行，请恢复连接");
                    return false;
                }
                if(!GuestChart()){__state=true;return true;}
                var id=Guid.NewGuid();
                mark.TearRequest=id.ToString();
                QueueSky(id,__0,TearOrder(tear,"ask"));
                return false;
            }
            private static void Postfix(ClusterPOIManager __instance,int __0,bool __state)
            {
                if(!__state || !__instance.IsTemporalTearOpen())return;
                var id=Guid.NewGuid();
                SkyMarker().TearOpened=id.ToString();
                QueueSky(id,__0,TearOrder(__instance.GetTemporalTear(),"open"));
            }
        }

        // Only the ship's own save executes Klei's onboard checks, crew removal
        // and module destruction. A peer never receives a craft to destroy.
        [HarmonyPatch(typeof(TemporalTear),"ConsumeCraft")]
        private static class PassTear
        {
            private static bool Prefix(TemporalTear __instance,Clustercraft __0,ref Guid __state)
            {
                if(!SplitFlight())return true;
                if(__0==null || !__instance.IsOpen() || __0.Location!=__instance.Location ||
                   __0.IsFlightInProgress() || !TemporalTear.HasDuplicantOnBoard(__0))return false;
                if(PublicRoom==null || !PublicRoom.CanEnterTear(__0,out __state)){
                    Show("穿越暂停，请检查联机状态、航班归属及待完成的交割");
                    return false;
                }
                return true;
            }
            private static void Postfix(TemporalTear __instance,bool __runOriginal,Guid __state)
            {
                if(!__runOriginal || __state==Guid.Empty || !__instance.HasConsumedCraft())return;
                var mark=SkyMarker();
                if(!string.IsNullOrEmpty(mark.LocalPassage))return;
                mark.LocalPassage=__state.ToString();
                QueueSky(__state,ClusterManager.Instance.GetStartWorld().id,TearOrder(__instance,"pass"));
                Debug.Log("[Galaxy Tear] local passage "+__state);
            }
        }

        // Both vanilla checks count activated printing pods. Only publish a count,
        // excluding dormant copies so a shared pod never counts twice.
        [HarmonyPatch]
        private static class TeamBases
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(TemporalTearOpener.Instance),"CountColonies");
                yield return AccessTools.Method(typeof(Database.EstablishColonies),"GetColonyCount");
            }
            private static void Postfix(ref int __result)
            {
                if(PublicRoom!=null && PublicRoom.SkyOnline())__result=four==null?PublicRoom.TeamPads():four.TeamCount();
            }
        }
        // The three victory requirements are communal. The normal achievement tracker
        // must not register a personal unlock solely because a remote ship passed.
        [HarmonyPatch(typeof(ColonyAchievementStatus),"UpdateAchievement")]
        private static class PersonalPassage
        {
            private static bool Prefix(ColonyAchievementStatus __instance)
            {
                if(!SplitFlight() || !ReferenceEquals(__instance.Requirements,
                    Db.Get().ColonyAchievements.ReachedDistantPlanet.requirementChecklist))return true;
                var mark=SkyMarker();
                return mark.TearVictory && committing==null && !string.IsNullOrEmpty(mark.LocalPassage);
            }
        }
        [HarmonyPatch(typeof(ColonyAchievementTracker),"BeginVictorySequence")]
        private static class TeamEnding
        {
            private static bool Prefix(string __0)
            {
                return !showingTearVictory && OfferEnding(__0);
            }
        }
        private sealed partial class PairRoom
        {
            private int peerPads;
            private bool announceTear;
            private int OwnPads()
            {
                int n=0;
                foreach(var pad in Components.Telepads){
                    if(pad==null || !LocalPlanet(pad.GetMyWorldId()))continue;
                    var activation=pad.GetComponent<Activatable>();
                    if(activation==null || activation.IsActivated)n++;
                }
                return n;
            }
            internal int TeamPads(){return OwnPads()+peerPads;}
            internal bool CanEnterTear(Clustercraft craft,out Guid id)
            {
                id=Guid.Empty;
                var tag=craft.GetComponent<FlightIdentity>();
                return SkyOnline() && committing==null && !MiningLock(craft) && tag!=null && !tag.Retiring && tag.LandingCell<0 &&
                    craft.Status==Clustercraft.CraftStatus.InFlight && tag.Owner==binding.Local.ToString() &&
                    Guid.TryParse(tag.Flight,out id) && id!=Guid.Empty && replica.LocalPassage!=id.ToString();
            }
            private void ReceiveTear(Guid id,int world,string item)
            {
                var tear=CurrentTear();
                if(tear==null)throw new InvalidDataException("本星图没有时空裂口");
                bool peer=PeerPlanet(replica,world) && (PeerDestination(world) || (fourLane && !binding.Host));
                if(binding.Host && peer && item==TearOrder(tear,"ask")){
                    // Simultaneous activations are settled once. Host opening a peer's
                    // tear does not reveal its cell or start a season in the replica.
                    if(tear.IsOpen())return;
                    tear.Open();
                    replica.TearOpened=id.ToString();
                    QueueSky(id,world,TearOrder(tear,"open"));
                }else if(!binding.Host && item==TearOrder(tear,"open")){
                    if(tear.IsOpen() && replica.TearOpened!=id.ToString())throw new InvalidDataException("裂口开启记录分叉");
                    if(!peer){
                        if(!LocalPlanet(world) || replica.TearRequest!=id.ToString())
                            throw new InvalidDataException("裂口开启请求不匹配");
                        acceptingTear=true;
                        try{ClusterManager.Instance.GetClusterPOIManager().OpenTemporalTear(world);}
                        finally{acceptingTear=false;}
                    }else tear.Open();
                    replica.TearOpened=id.ToString();
                    replica.TearRequest=null;
                }else if((peer || (fourLane && !binding.Host && replica.LocalPassage==id.ToString())) && item==TearOrder(tear,"pass")){
                    if(fourLane && tear.IsOpen() && (!string.IsNullOrEmpty(replica.PeerPassage) || (binding.Host && !string.IsNullOrEmpty(replica.LocalPassage))))return;
                    if(!tear.IsOpen() || (!string.IsNullOrEmpty(replica.PeerPassage) && replica.PeerPassage!=id.ToString()))
                        throw new InvalidDataException("穿越记录分叉或裂口未开启");
                    if(fourLane && binding.Host)QueueSky(id,world,item);
                    replica.PeerPassage=id.ToString();
                    AccessTools.Field(typeof(TemporalTear),"m_hasConsumedCraft").SetValue(tear,true);
                }else if(!binding.Host && peer && item==TearOrder(tear,"win")){
                    if(!tear.IsOpen() || !tear.HasConsumedCraft() || replica.TearVictory ||
                       (replica.LocalPassage!=id.ToString() && replica.PeerPassage!=id.ToString()))
                        throw new InvalidDataException("胜利记录与穿越航班不一致");
                    replica.TearVictory=true;
                    announceTear=true;
                }else throw new InvalidDataException("未知裂口事件或星球归属不符");
                Debug.Log("[Galaxy Tear] applied "+item+" "+id+" W"+world);
            }
            private void CheckTearVictory()
            {
                if(replica.TearVictory || (string.IsNullOrEmpty(replica.LocalPassage) &&
                    string.IsNullOrEmpty(replica.PeerPassage)))return;
                var goal=Db.Get().ColonyAchievements.ReachedDistantPlanet;
                if(goal.Disabled || !goal.requirementChecklist.All(r=>r.Success()))return;
                var id=Guid.Parse(string.IsNullOrEmpty(replica.LocalPassage)?replica.PeerPassage:replica.LocalPassage);
                QueueSky(id,LocalWorld,TearOrder(CurrentTear(),"win"));
                replica.TearVictory=true;
                announceTear=true;
            }
            private void CommitTearVictory()
            {
                if(!announceTear)return;
                announceTear=false;
                var id=Db.Get().ColonyAchievements.ReachedDistantPlanet.Id;
                Debug.Log("[Galaxy Tear] committed shared victory "+id);
                showingTearVictory=true;
                try{
                    AccessTools.Method(typeof(ColonyAchievementTracker),"BeginVictorySequence")
                        .Invoke(SaveGame.Instance.ColonyAchievementTracker,new object[]{id});
                }finally{showingTearVictory=false;}
            }
        }
    }
}
