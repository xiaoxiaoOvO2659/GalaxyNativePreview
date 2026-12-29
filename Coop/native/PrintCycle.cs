using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static bool LocalPrinter(Telepad pad){
            if(pad==null)return false;
            if(!SplitFlight())return true;
            int world=pad.GetMyWorldId();
            var m=SkyMarker();
            if(m.FourHomes!=null)return SeatOf(m,world)==m.FourSeat;
            return LocalScene(world);
        }

        // Vanilla cycles through every Telepad, including subscribed worlds.
        // The grouped notification already cycles through the real source pods.
        [HarmonyPatch(typeof(NotificationScreen),"AddNotification")]
        private static class PrinterNotice {
            private static void Prefix(Notification __0){
                if(__0==null || !(__0.customClickData is Telepad) || !SplitFlight())return;
                var status=Db.Get().BuildingStatusItems.NewDuplicantsAvailable;
                if(ReferenceEquals(__0.tooltipData,status) && __0.customClickCallback==status.notificationClickCallback)
                    __0.customClickCallback=Focus;
            }
            private static bool Ready(Telepad pad){
                if(!LocalPrinter(pad) || !pad.isActiveAndEnabled)return false;
                var op=pad.GetComponent<Operational>();
                return op!=null && op.IsOperational;
            }
            private static void Focus(object data){
                if(!SplitFlight() || KMonoBehaviour.isLoadingScene || CameraController.Instance==null)return;
                var pad=data as Telepad;
                if(!Ready(pad))pad=Components.Telepads.Items.FirstOrDefault(Ready);
                if(pad==null)return;
                int world=pad.GetMyWorldId();
                GameUtil.FocusCameraOnWorld(world,pad.transform.position,10f,()=>{
                    if(SelectTool.Instance==null || !SplitFlight() || !Ready(pad) ||
                       ClusterManager.Instance==null || ClusterManager.Instance.activeWorldId!=world)return;
                    var target=pad.GetComponent<KSelectable>();
                    if(target!=null)SelectTool.Instance.Select(target);
                });
            }
        }

        [HarmonyPatch(typeof(Immigration),"IsHalted")]
        private static class PrinterClock {
            private static void Postfix(ref bool __result){
                if(__result || !SplitFlight())return;
                foreach(var pad in Components.Telepads.Items){
                    if(!LocalPrinter(pad))continue;
                    var op=pad.GetComponent<Operational>();
                    if(op!=null && op.IsOperational)return;
                }
                __result=true;
            }
        }
        [HarmonyPatch(typeof(ImmigrantScreen),"InitializeImmigrantScreen")]
        private static class OpenLocalPrinter {
            private static bool Prefix(Telepad __0){
                if(LocalPrinter(__0))return true;
                Show("该打印舱仅供查看，请选择自己星球的打印舱");return false;
            }
        }
        [HarmonyPatch]
        private static class PrinterActions {
            private static IEnumerable<MethodBase> TargetMethods(){
                foreach(var name in new[]{"OnAcceptDelivery","RejectAll","Update"})
                    yield return AccessTools.Method(typeof(Telepad),name);
            }
            private static bool Prefix(Telepad __instance){return LocalPrinter(__instance);}
        }

        // The scheduled bionic bonus closes over the pod that owns the queue
        // but vanilla later looks up the colony's start world instead.
        [HarmonyPatch]
        private static class PrinterBonus {
            private static FieldInfo origin;
            private static MethodBase TargetMethod(){
                var method=typeof(Telepad).GetNestedTypes(BindingFlags.NonPublic)
                    .SelectMany(t=>AccessTools.GetDeclaredMethods(t))
                    .Single(m=>m.Name.StartsWith("<ScheduleNewBaseEvents>") &&
                        PatchProcessor.GetOriginalInstructions(m).Any(i=>i.Calls(AccessTools.Method(typeof(GameUtil),"GetTelepad"))));
                origin=AccessTools.GetDeclaredFields(method.DeclaringType).Single(f=>f.FieldType==typeof(Telepad));
                return method;
            }
            private static bool Prefix(object __instance){
                return !SplitFlight() || LocalPrinter((Telepad)origin.GetValue(__instance));
            }
            private static GameObject Resolve(int world,Telepad source){
                return SplitFlight()?source.gameObject:GameUtil.GetTelepad(world);
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code){
                foreach(var i in code){
                    if(!i.Calls(AccessTools.Method(typeof(GameUtil),"GetTelepad"))){yield return i;continue;}
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld,origin);
                    yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(PrinterBonus),"Resolve"));
                }
            }
        }

        // Recovery has no valid world on the stored dupe. A spectator camera
        // must not send a recovered minion into a subscribed colony.
        [HarmonyPatch(typeof(StoredMinionIdentity),"CleanupLimboMinions")]
        private static class LimboRecovery {
            private static GameObject RecoveryPod(){
                var pad=GameUtil.GetActiveTelepad();
                if(!SplitFlight() || (pad!=null && LocalPrinter(pad.GetComponent<Telepad>())))return pad;
                var owned=Components.Telepads.Items.Where(LocalPrinter).OrderBy(x=>x.GetMyWorldId()).ThenBy(x=>Grid.PosToCell(x)).FirstOrDefault();
                if(owned!=null)return owned.gameObject;
                Show("没有可用的本地打印舱，无法安置待恢复的复制人");
                return null;
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code){
                foreach(var i in code){
                    if(i.Calls(AccessTools.Method(typeof(GameUtil),"GetActiveTelepad")))
                        i.operand=AccessTools.Method(typeof(LimboRecovery),"RecoveryPod");
                    yield return i;
                }
            }
        }
        [HarmonyPatch(typeof(SaveGame),"OnSpawn")]
        private static class PrintCycle
        {
            private static void Prefix(SaveGame __instance){
                var mark=__instance.GetComponent<SubscribedPlanet>();
                if(mark!=null && !mark.PrintConfigured)ApplyPrintRule(mark,mark.StandardPrinting);
            }
        }

        // A new scene has a new native interval table, but the saved remaining time
        // is already in units of PrintScale. Never multiply a modified table twice.
        internal static void ApplyPrintRule(SubscribedPlanet mark,bool standard){
            if(mark==null || !mark.Crewless || (mark.PrintConfigured && mark.StandardPrinting==standard))return;
            Guid peer;
            if(!Guid.TryParse(mark.Peer,out peer) || peer==Guid.Empty)return;
            var timer=Immigration.Instance;
            if(timer==null || timer.spawnInterval==null || timer.spawnInterval.Length==0)return;
            if(mark.NativePrintTimes==null)mark.NativePrintTimes=(float[])timer.spawnInterval.Clone();
            int seats=mark.FourHomes==null?2:mark.FourHomes.Length;
            int scale=standard?1:seats;
            int previous=Math.Max(1,mark.PrintScale);
            var intervals=(float[])mark.NativePrintTimes.Clone();
            for(int i=0;i<intervals.Length;++i)intervals[i]*=scale;
            timer.spawnInterval=intervals;
            if(!timer.ImmigrantsAvailable && timer.timeBeforeSpawn>0 && previous!=scale)
                timer.timeBeforeSpawn*=scale/(float)previous;
            mark.StandardPrinting=standard;
            mark.PrintScale=scale;
            mark.PrintConfigured=true;
            Debug.Log("[Galaxy Print] players="+seats+" scale="+scale+" previous="+previous+
                " total="+timer.GetTotalWaitTime()+" remaining="+timer.timeBeforeSpawn);
        }
    }

    public sealed partial class SteamLobby
    {
        private void PrintRuleRow(SubscribedPlanet m,bool host,float y){
            if(m==null || !m.PrintConfigured)return;
            int count=m.FourHomes==null?2:m.FourHomes.Length;
            Block(new Rect(16,y,510,36),well);
            Text(new Rect(27,y,198,36),host?"打印周期  ·  全员生效":"打印周期  ·  房主设置",light,14);
            bool on=m.StandardPrinting;
            if(host){
                if(Hit(new Rect(222,y,105,36),"标准",on?focus:tile,light,14))NativeMod.ApplyPrintRule(m,true);
                if(Hit(new Rect(331,y,195,36),"按人数延长  ×"+count,on?tile:focus,light,14))NativeMod.ApplyPrintRule(m,false);
            }else{
                Text(new Rect(229,y,281,36),on?"标准  ×1":"按人数延长  ×"+count,mint,15,TextAnchor.MiddleRight,true);
            }
        }
    }
}
