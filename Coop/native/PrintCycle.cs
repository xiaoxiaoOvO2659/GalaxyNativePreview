using System;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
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
