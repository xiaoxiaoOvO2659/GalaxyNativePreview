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
    public sealed partial class NativeMod {
        private sealed partial class FourSession {
            private byte requested132;
            private float notice132;
            private void NeedPacks132(byte required){
                OpeningProtocol.Shared(OpeningProtocol.Local,required);
                var extra=packs & ~required;
                var missing=required & ~OpeningProtocol.Local;
                var add=required & ~packs;
                sequence=0;next=Time.realtimeSinceStartup+5;
                if(requested132==required && Time.realtimeSinceStartup<notice132)return;
                requested132=required;notice132=Time.realtimeSinceStartup+90;
                var en=LocaleGT.English124;
                string msg=extra!=0?(en?"Host save lacks this DLC. Check the host save first: ":"房主存档缺少以下内容，请先核对房主存档：")+MapContent.MissingPacks(extra):
                    missing!=0?(en?"Required DLC unavailable: ":"本机缺少存档所需 DLC：")+MapContent.MissingPacks(missing):
                    (en?"Host added DLC. Save your progress, then add it in the pause menu and reload: ":"房主已追加内容。请先保存进度，再从暂停菜单添加并读档：")+MapContent.MissingPacks(add);
                if(Group!=null)Group.Notify(msg,-1,"DLC");
                Show(msg);
            }
            internal string UpgradeReason132(int bit){
                bool en=LocaleGT.English124;
                if(me!=0){
                    if((requested132&bit)!=0 && (packs&~requested132)==0)return null;
                    return en?"The host must add this DLC first.":"请由房主先在暂停菜单添加该 DLC。";
                }
                for(int i=1;i<Size;i++){
                    var seen=Mark.SeatPacks132;
                    if(seen==null || i>=seen.Length || seen[i]==0)
                        return "P"+(i+1)+(en?" needs to reconnect once to report enabled DLC.":" 尚未确认启用内容，请该玩家先重连一次。");
                    if((seen[i]&bit)==0)return "P"+(i+1)+(en?" has not enabled this DLC.":" 未启用此 DLC，无法为本局添加。");
                }
                return null;
            }
        }
        // Keep vanilla backup, save and reload. Never grant entitlements or edit preferences.
        [HarmonyPatch(typeof(PauseScreen),"OnClickAddDLCButton",typeof(string))]
        private static class AddPrompt132 {
            private static bool Prefix(string __0){return CheckAdd132(__0);}
        }
        private static bool CheckAdd132(string id){
            int bit=MapContent.Flag132(id);
            if(!FourSave || bit==0 || SaveLoader.Instance.GameInfo.dlcIds.Contains(id))return true;
            string why=four==null || SaveLocked() || activeSave!=null || delayedSaves.Count!=0 || ClosingRoom?
                (LocaleGT.English124?"Wait for loading and saving to finish.":"请等待读档或保存完成再添加。"):four.UpgradeReason132(bit);
            if(why==null && (OpeningProtocol.Local&bit)!=0)return true;
            var msg=why??MapContent.MissingPacks(bit);
            if(four!=null && four.Group!=null)four.Group.Notify(msg,-1,"DLC");
            Show(msg);return false;
        }
        [HarmonyPatch(typeof(SaveLoader),"UpgradeActiveSaveDLCInfo",typeof(string),typeof(bool))]
        private static class AddSave132 {
            private static bool Prefix(string __0){
                if(!CheckAdd132(__0))return false;
                if(FourSave && four!=null && MapContent.Flag132(__0)!=0 && four.Mark.OriginalMask130==0)
                    four.Mark.OriginalMask130=MapContent.SaveMask();
                return true;
            }
        }
    }
    internal sealed partial class OpeningHost {
        internal string Detail132(){
            var lines=new List<string>{"P1  "+MapContent.Label(OpeningProtocol.Local)};
            if(group!=null)for(int i=0;i<group.Length;i++)
                if(group[i].HasGuest && group[i].packs!=0)lines.Add("P"+(i+2)+"  "+MapContent.Label(group[i].packs));
            return string.Join("\n",lines.ToArray());
        }
    }
    internal static class MapContent
    {
        private static readonly string[] Packs={"EXPANSION1_ID","DLC2_ID","DLC3_ID","DLC4_ID","DLC5_ID"};
        private static readonly string[] Names={"眼冒金星","冰霜大陆","仿生","史前","水生"};
        internal static int Flag132(string id){
            int i=Array.IndexOf(Packs,id);
            return i<=0?0:1<<i;
        }
        internal static byte Available()
        {
            int mask=0;
            for(int i=0;i<Packs.Length;i++)
                if(DlcManager.IsContentSubscribed(Packs[i]))mask|=1<<i;
            return (byte)mask;
        }
        internal static string Label(byte mask)
        {
            return LocaleGT.T("共有 DLC  ·")+"  "+MissingPacks(mask);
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
