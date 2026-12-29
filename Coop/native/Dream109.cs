using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Optional presence bit, outside the alert mask (0..19) and repair flags (25..28).
    private const int DreamFlag109=1<<24;
    private static readonly HashSet<MegaBrainTank> activeDreams109=new HashSet<MegaBrainTank>();
    [HarmonyPatch(typeof(MegaBrainTank.StatesInstance),"SetBonusActive")]
    private static class DreamSource109 {
        private static void Postfix(MegaBrainTank.StatesInstance __instance,bool __0){
            var tank=__instance.master;
            if(tank==null)return;
            if(__0)activeDreams109.Add(tank);else activeDreams109.Remove(tank);
        }
    }
    private sealed partial class PairRoom {
        private float dreamUntil109;
        internal bool DreamLive109(float now){
            if(!ControlReady108)dreamUntil109=0;
            return now<dreamUntil109;
        }
    }
    private sealed partial class FourSession {
        private float dreamNext109,dreamLog109;
        internal bool DreamSourceLive109;
        private Effect dreamEffect109;
        private readonly Dictionary<Effects,EffectInstance> granted109=new Dictionary<Effects,EffectInstance>();
        private bool LocalDream109(){
            activeDreams109.RemoveWhere(t=>t==null);
            foreach(var tank in activeDreams109){
                if(!tank.isActiveAndEnabled)continue;
                int world=tank.gameObject.GetMyWorldId();
                if(OwnSurface(world) && !Disputed(world))return true;
            }
            return false;
        }
        private void DreamTick109(bool closing=false){
            float now=Time.realtimeSinceStartup;
            if(!closing && now<dreamNext109)return;
            dreamNext109=closing?0:now+1;
            DreamSourceLive109=false;
            try{
                bool own=LocalDream109();
                DreamSourceLive109=own && !closing;
                bool share=false;
                if(!closing)foreach(var lane in lanes)
                    if(lane!=null && lane.DreamLive109(now))share=true;
                if(own){
                    // The original state machine now owns this effect, including removal.
                    granted109.Clear();
                    return;
                }
                if(!share && granted109.Count==0)return;
                if(share && dreamEffect109==null)
                    dreamEffect109=Singleton<StateMachineManager>.Instance.CreateStateMachine<MegaBrainTank.States>().StatBonus;
                if(!share || granted109.Count>Components.LiveMinionIdentities.Count){
                    var stale=new List<Effects>();
                    foreach(var item in granted109){
                        var fx=item.Key;
                        if(fx!=null && share && fx.isActiveAndEnabled)continue;
                        if(fx!=null && ReferenceEquals(fx.Get(dreamEffect109),item.Value))fx.Remove(dreamEffect109);
                        stale.Add(fx);
                    }
                    foreach(var fx in stale)granted109.Remove(fx);
                }
                if(!share)return;
                var crew=Components.LiveMinionIdentities;
                for(int i=0;i<crew.Count;i++){
                    var id=crew[i];
                    if(id==null)continue;
                    var fx=id.GetComponent<Effects>();
                    if(fx==null || fx.HasEffect(dreamEffect109))continue;
                    granted109[fx]=fx.Add(dreamEffect109,false);
                }
            }catch(Exception ex){
                if(now>=dreamLog109){dreamLog109=now+60;Debug.LogWarning("[Galaxy Dream] "+ex);}
            }
        }
    }
 }
}
