using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Klei.CustomSettings;
using UnityEngine;

namespace GalaxyCoop.Native
{
    internal static class MapContent
    {
        private static readonly string[] Packs={"EXPANSION1_ID","DLC2_ID","DLC3_ID","DLC4_ID","DLC5_ID"};
        private static readonly string[] Names={"眼冒金星","冰霜大陆","仿生","史前","水生"};
        internal static byte Available()
        {
            int mask=0;
            for(int i=0;i<Packs.Length;i++)
                if(DlcManager.IsContentSubscribed(Packs[i]))mask|=1<<i;
            return (byte)mask;
        }
        internal static string Label(byte mask)
        {
            return "共有 DLC  ·  "+string.Join(" / ",Names.Where((name,i)=>(mask&(1<<i))!=0).ToArray());
        }
        internal static byte SaveMask()
        {
            return Required(SaveLoader.Instance.GameInfo.dlcIds);
        }
        internal static string MissingPacks(int missing)
        {
            return string.Join(" / ",Names.Where((name,i)=>(missing&(1<<i))!=0).Select(LocaleGT.T).ToArray());
        }
        internal static byte HeaderMask(string file)
        {
            SaveGame.Header header;
            var ids=SaveLoader.LoadHeader(file,out header).dlcIds;
            if(header.buildVersion<=0)throw new InvalidDataException("开局检查点与双方共有 DLC 或版本不符，已停止读档");
            return PackMask(ids);
        }
        internal static void CheckHeader(string file,byte common)
        {
            CheckMask(HeaderMask(file),common);
        }
        internal static void CheckMask(byte required,byte common)
        {
            RequireLocal(required);
            if(OpeningProtocol.Shared(required,common)!=required)
                throw new InvalidDataException("开局检查点与双方共有 DLC 或版本不符，已停止读档");
        }
        internal static byte Required(List<string> list)
        {
            return RequireLocal(PackMask(list));
        }
        private static byte RequireLocal(byte mask)
        {
            if((mask&~OpeningProtocol.Local)!=0)
                throw new InvalidDataException("请启用存档所需的 DLC "+MissingPacks(mask&~OpeningProtocol.Local));
            return OpeningProtocol.Shared(mask,OpeningProtocol.Local);
        }
        internal static byte PackMask(List<string> list)
        {
            int mask=0;
            if(list==null)throw new InvalidDataException("存档缺少 DLC 信息");
            foreach(var id in list){
                if(string.IsNullOrEmpty(id) || DlcManager.CONTENT_ONLY_DLC_IDS.Contains(id))continue;
                int i=Array.IndexOf(Packs,id);
                if(i<0)
                    throw new InvalidDataException("请启用存档所需的 DLC "+id);
                mask|=1<<i;
            }
            return (byte)mask;
        }
        // The base cluster's requiredDlcIds omit the start worlds appended by GT.
        internal static void IncludeWorlds130(List<string> ids,IEnumerable<string> worlds,SubscribedPlanet marker){
            if(ids==null || worlds==null)return;
            foreach(string key in worlds){
                if(string.IsNullOrEmpty(key))continue;
                for(int i=1;i<Packs.Length;i++){
                    if(!key.StartsWith("dlc"+(i+1)+"::worlds/",StringComparison.OrdinalIgnoreCase) || ids.Contains(Packs[i]))continue;
                    if((OpeningProtocol.Local&(1<<i))==0){
                        Debug.LogWarning("[Galaxy DLC] unavailable world pack "+Packs[i]);continue;
                    }
                    if(marker!=null && marker.OriginalMask130==0)marker.OriginalMask130=PackMask(ids);
                    ids.Add(Packs[i]);
                    Debug.Log("[Galaxy DLC] restored "+Packs[i]+" for "+key);
                }
            }
        }

        [HarmonyPatch(typeof(SaveLoader),"Load",typeof(IReader))]
        private static class RepairLoaded130 {
            private static void Postfix(SaveLoader __instance,bool __result){
                if(!__result || !NativeMod.FourSave || ClusterManager.Instance==null)return;
                var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                IncludeWorlds130(__instance.GameInfo.dlcIds,ClusterManager.Instance.WorldContainers
                    .Where(w=>w!=null && !w.IsModuleInterior).Select(w=>w.worldName),marker);
            }
        }
        // Only the informational install receipts. Error and restart dialogs have
        // separate handling and must still be shown by the game.
        [HarmonyPatch(typeof(KMod.Manager),"NotifyDialog")]
        private static class InstallReceipts130 {
            private static void Prefix(List<KMod.Event> ___events){
                if(___events==null || Game.Instance!=null)return;
                int count=___events.RemoveAll(e=>e.event_type==KMod.EventType.Installed);
                if(count!=0)Debug.Log("[Galaxy] installed mod receipts: "+count);
            }
        }
        private static byte Mask {
            get {
                var room=NativeMod.Opening;
                return room!=null && room.Selecting?room.Common:OpeningGuest.MenuMask;
            }
        }
        private static bool Blocked(string id)
        {
            byte mask=Mask;
            if(mask==0)return false;
            int i=Array.IndexOf(Packs,id);
            return i>0 && (mask&(1<<i))==0;
        }

        // A normal NewGame call populates several menus and mixing defaults.
        // Negotiate first so those menus never need to change under the cursor.
        [HarmonyPatch(typeof(MainMenu),"NewGame",new Type[0])]
        private static class WaitForPeer
        {
            private static bool Prefix(){
                var room=NativeMod.Opening;
                return !NativeMod.HasOpeningGuest && (room==null || room.Common!=0);
            }
        }
        // Only narrow existing entitlements, only for the shared draft.
        // Do not write to KPlayerPrefs, Steam, or the installed DLC cache.
        [HarmonyPatch(typeof(DlcManager),"IsContentSubscribed")]
        private static class RestrictMenu
        {
            private static void Postfix(string __0,ref bool __result){
                if(__result && Blocked(__0))__result=false;
            }
        }
        [HarmonyPatch(typeof(CustomGameSettings),"GetCurrentMixingSettingLevel",typeof(string))]
        private static class Mixing
        {
            private static void Postfix(CustomGameSettings __instance,string __0,ref SettingLevel __result){
                if(Mask==0)return;
                var setting=__instance.MixingSettings[__0];
                if(Blocked(__0) || (setting.required_content!=null && setting.required_content.Any(Blocked)))
                    __result=setting.GetLevel("Disabled");
            }
        }
        private static bool PrivatePath(string path)
        {
            if(string.IsNullOrEmpty(path))return false;
            for(int i=2;i<=5;i++)
                if(path.StartsWith("dlc"+i+"::",StringComparison.OrdinalIgnoreCase))return Blocked(Packs[i-1]);
            return false;
        }
        internal static bool PublicPath(string id){return !PrivatePath(id);}
        internal static bool Shared(string id){return !Blocked(id);}
    }
}
