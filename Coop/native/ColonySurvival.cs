using HarmonyLib;
using Klei;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // The vanilla pending state schedules a delayed loss screen which cannot
        // be undone by landing a rocket. Intercept before entering that state.
        [HarmonyPatch(typeof(GameFlowManager.StatesInstance),"CheckForGameOver")]
        private static class SharedColonyLoss
        {
            private static bool Prefix()
            {
                if(!SplitFlight())return true;
                if(Components.LiveMinionIdentities.Count!=0)return false;
                return four!=null?four.CanEnd:pair!=null && pair.CanEndColony();
            }
        }

        private sealed partial class PairRoom
        {
            private readonly ColonyVote lossVote=new ColonyVote();
            private bool vacant;
            private ColonyStatus LocalStatus()
            {
                if(replica==null || !replica.Crewless || Game.Instance==null ||
                   !Game.Instance.GameStarted() || Game.Instance.IsLoading() ||
                   GameFlowManager.Instance==null || GenericGameSettings.instance.disableGameOver)
                    return ColonyStatus.Unknown;
                // ONI build 766861's IsIncapacitated always returns false.
                // LiveMinionIdentities includes all of this player's worlds and cabins.
                if(Components.LiveMinionIdentities.Count!=0)return ColonyStatus.Living;
                var flow=GameFlowManager.Instance.smi;
                if(flow==null || !flow.IsInsideState(flow.sm.running) ||
                    !freightReady || durable==null || broken || fault!=null || committing!=null ||
                    writing!=null || arriving!=null || boardingLoad!=null || pendingRider!=null ||
                    (waiting!=null && IsTicket(waiting.Cargo)) || (!delivered && IsCabin(durable.Cargo)))
                    return ColonyStatus.Unknown;
                // In a lander the passenger is serialized and temporarily absent from
                // LiveMinionIdentities. Do not lose the game while that person is in transit.
                foreach(var storage in Components.MinionStorages.Items)
                    if(storage!=null && storage.GetStoredMinionInfo().Count>0)
                        return ColonyStatus.Unknown;
                return ColonyStatus.Empty;
            }
            internal bool CanEndColony()
            {
                return lossVote.Approved && peerInstance!=System.Guid.Empty &&
                    Time.realtimeSinceStartup-lastContact<2f && LocalStatus()==ColonyStatus.Empty;
            }
            private void CheckColony()
            {
                if(replica==null || !replica.Crewless || GameFlowManager.Instance==null ||
                    GameFlowManager.Instance.IsGameOver())return;
                if(CanEndColony()){
                    // Run the original check once, including when this player is paused.
                    GameFlowManager.Instance.smi.CheckForGameOver();
                    return;
                }
                if(!vacant && lossVote.Last==ColonyStatus.Empty && lossVote.Peer==ColonyStatus.Living &&
                    Components.LiveMinionIdentities.Count==0){
                    vacant=true;
                    Show("本方暂无复制人，殖民地保留。好友火箭仍可正常降落交割。");
                }
                if(vacant && Components.LiveMinionIdentities.Count>0 && writing==null && committing==null){
                    vacant=false;
                    Show("本方已有复制人，可以继续经营");
                }
            }
        }
    }
}
