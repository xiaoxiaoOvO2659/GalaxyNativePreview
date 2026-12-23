using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    // Sender identity or the remote channel selected by this receiver. Never
    // use KPrefabID.InstanceID across saves or reuse an address after rebuild.
    [KSerialization.SerializationConfig(KSerialization.MemberSerialization.OptIn)]
    public sealed class RadioEndpoint : KMonoBehaviour, ISaveLoadable
    {
        [KSerialization.Serialize] public string Station;
        [KSerialization.Serialize] public int Source=-1, Cell=-1;
        internal bool Ready;
        internal LogicBroadcaster Mirror;
        internal int Generation;
        internal bool HasRemote { get { return Source>=0 && !string.IsNullOrEmpty(Station); } }
        internal bool Matches(LogicBroadcaster sender)
        {
            if(sender==null || Grid.PosToCell(sender)!=Cell || sender.GetMyWorldId()!=Source)return false;
            var tag=sender.GetComponent<RadioEndpoint>();
            return tag!=null && tag.Station==Station;
        }
        internal LogicBroadcaster FindMirror()
        {
            if(Matches(Mirror))return Mirror;
            Mirror=null;
            foreach(var sender in Components.LogicBroadcasters)
                if(Matches(sender)){Mirror=sender;break;}
            return Mirror;
        }
    }

    public sealed partial class NativeMod
    {
        private static readonly HashSet<RadioEndpoint> radios=new HashSet<RadioEndpoint>();
        private static string StationId(LogicBroadcaster sender)
        {
            var tag=sender.GetComponent<RadioEndpoint>();
            if(string.IsNullOrEmpty(tag.Station))tag.Station=Guid.NewGuid().ToString("N");
            return tag.Station;
        }

        [HarmonyPatch(typeof(LogicInterasteroidSenderConfig),"DoPostConfigureComplete")]
        private static class MarkSender
        {
            private static void Postfix(GameObject __0){__0.AddOrGet<RadioEndpoint>();}
        }
        [HarmonyPatch(typeof(LogicInterasteroidReceiverConfig),"DoPostConfigureComplete")]
        private static class MarkReceiver
        {
            private static void Postfix(GameObject __0){__0.AddOrGet<RadioEndpoint>();}
        }
        [HarmonyPatch(typeof(LogicBroadcaster),"OnSpawn")]
        private static class StartSender
        {
            private static void Postfix(LogicBroadcaster __instance)
            {
                if(SplitFlight() && !PeerPlanet(SaveGame.Instance.GetComponent<SubscribedPlanet>(),__instance.GetMyWorldId()))
                    StationId(__instance);
            }
        }

        // Catch both edges even when several simulation ticks run within a
        // single rendered frame. No network I/O inside game callbacks.
        [HarmonyPatch(typeof(LogicBroadcaster),"OnLogicValueChanged")]
        private static class BroadcastEdge
        {
            private static void Postfix(LogicBroadcaster __instance){if(pair!=null)pair.RadioChanged(__instance);else if(four!=null)four.Radio(__instance);}
        }
        [HarmonyPatch(typeof(LogicBroadcaster),"OnOperationalChanged")]
        private static class BroadcastState
        {
            private static void Postfix(LogicBroadcaster __instance){if(pair!=null)pair.RadioChanged(__instance);else if(four!=null)four.Radio(__instance);}
        }
        [HarmonyPatch(typeof(LogicBroadcastReceiver),"OnSpawn")]
        private static class RegisterReceiver
        {
            private static void Postfix(LogicBroadcastReceiver __instance)
            {
                var link=__instance.GetComponent<RadioEndpoint>();
                link.Ready=true;
                radios.Add(link);
            }
        }
        [HarmonyPatch(typeof(LogicBroadcastReceiver),"OnCleanUp")]
        private static class RemoveReceiver
        {
            private static void Prefix(LogicBroadcastReceiver __instance)
            {
                radios.Remove(__instance.GetComponent<RadioEndpoint>());
            }
        }

        [HarmonyPatch(typeof(LogicBroadcastReceiver),"SetChannel")]
        private static class ChooseStation
        {
            private static bool Prefix(LogicBroadcastReceiver __instance,LogicBroadcaster __0)
            {
                if(!SplitFlight())return true;
                var link=__instance.GetComponent<RadioEndpoint>();
                // OnSpawn calls SetChannel even when the old Ref no longer
                // resolves. Only an explicit new selection can replace the UUID.
                if(!link.Ready && link.HasRemote)return true;
                if(link.Ready && ProtectedTarget(__instance.gameObject))return false;
                var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(__0!=null && PeerPlanet(marker,__0.GetMyWorldId())){
                    var station=__0.GetComponent<RadioEndpoint>();
                    if(station==null || string.IsNullOrEmpty(station.Station)){
                        Show("等待所属玩家发布发射器信息");
                        return false;
                    }
                    if(link.HasRemote && link.Matches(__0))return true;
                    link.Source=__0.GetMyWorldId();
                    link.Cell=Grid.PosToCell(__0);
                    link.Station=station.Station;
                    link.Mirror=__0;
                }else{
                    link.Source=link.Cell=-1;
                    link.Station=null;
                    link.Mirror=null;
                }
                link.Generation++;
                return true;
            }
        }
        [HarmonyPatch(typeof(LogicBroadcastReceiver),"GetChannel")]
        private static class SelectedStation
        {
            private static void Postfix(LogicBroadcastReceiver __instance,ref LogicBroadcaster __result)
            {
                var link=__instance.GetComponent<RadioEndpoint>();
                if(link!=null && link.HasRemote)__result=link.FindMirror();
            }
        }
        [HarmonyPatch(typeof(LogicBroadcastReceiver),"SyncWithBroadcast")]
        private static class NoReplicaFeedback
        {
            private static bool Prefix(LogicBroadcastReceiver __instance)
            {
                var link=__instance.GetComponent<RadioEndpoint>();
                if(link!=null && link.HasRemote)return false;
                if(!SplitFlight())return true;
                var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                var source=__instance.GetChannel();
                return !PeerPlanet(marker,__instance.GetMyWorldId()) &&
                    (source==null || !PeerPlanet(marker,source.GetMyWorldId()));
            }
        }

        // Keep the original receiver's line-of-sight checks, status items
        // and animations. A remote channel is valid only while routed.
        [HarmonyPatch(typeof(LogicBroadcastReceiver),"SimEveryTick")]
        private static class RemoteRangeCheck
        {
            [ThreadStatic] internal static LogicBroadcastReceiver Checking;
            private static void Prefix(LogicBroadcastReceiver __instance)
            {
                var link=__instance.GetComponent<RadioEndpoint>();
                if(link!=null && link.HasRemote)Checking=__instance;
            }
            private static void Finalizer(){Checking=null;}
        }
        [HarmonyPatch(typeof(LogicBroadcastReceiver),"CheckChannelValid")]
        private static class ChannelLease
        {
            private static void Postfix(LogicBroadcastReceiver __instance,ref bool __result)
            {
                if(__result && RemoteRangeCheck.Checking==__instance){
                    var link=__instance.GetComponent<RadioEndpoint>();
                    var lane=FreightFor(link.Source);__result=lane!=null && lane.HasSignal(link);
                }
            }
        }
        // ONI can run several circuit ticks in one rendered frame and several
        // simulation steps per circuit tick. Only a real circuit tick may
        // consume an edge. Rebuilding wires also calls PropagateSignals.
        [HarmonyPatch(typeof(LogicCircuitManager),"PropagateSignals")]
        private static class PlayRadio
        {
            private static void Prefix(bool __0)
            {
                if(!__0 && SpeedControlScreen.Instance!=null && !SpeedControlScreen.Instance.IsPaused){
                    if(pair!=null)pair.ClockRadio();else if(four!=null)four.Radio(null);
                }
            }
        }
    }
}
