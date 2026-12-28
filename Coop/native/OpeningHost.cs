using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using Klei.CustomSettings;
using UnityEngine;

namespace GalaxyCoop.Native
{
    internal sealed partial class OpeningHost
    {
        private readonly OpeningDraft draft = new OpeningDraft();
        private readonly OpeningSeat seat;
        internal OpeningHost() { seat = new OpeningSeat(draft); }
        internal bool HasGuest
        {
            get { seat.Expire(Time.realtimeSinceStartup); return seat.Online; }
        }
        private OpeningRow origin;
        // Snapshot the approved map once. UI picks may be discarded when
        // the selection screen or the generation plan is cleaned up.
        private string[] lockedWorlds;
        internal System.Numerics.BigInteger WarpAtLaunch {get{return warpAtLaunch;}}
        internal string HomeKey(int slot){
            if(lockedWorlds==null || slot<0 || slot>=lockedWorlds.Length)
                throw new InvalidDataException("没有已确认的初始星球，请重新确认星图");
            return lockedWorlds[slot];
        }
        private void LockHomes(){
            var worlds=new string[group.Length+1];
            for(int i=0;i<group.Length;i++){
                var page=Page(i).Capture();
                var hostRow=page.Rows.Single(x=>x.Slot==1);
                string primary=hostRow.Key=="@primary"?hostRow.Detail:hostRow.Key;
                var mine=page.Rows.Single(x=>x.Slot==2).Key;
                if(!page.GuestReady || i==0 && !page.HostReady || i>0 && worlds[0]!=primary ||
                    hostRow.Key=="@primary" && hostRow.Summary!=(i+1).ToString() ||
                    mine!=StartMap.Assigned(i+1))throw new InvalidDataException("初始星球已变化，请双方重新确认");
                worlds[0]=primary;worlds[i+1]=mine;
            }
            if(worlds.Any(string.IsNullOrEmpty))throw new InvalidDataException("请选择初始星");
            warpAtLaunch=StartMap.WarpMask();
            foreach(var page in group){page.lockedWorlds=worlds;page.warpAtLaunch=warpAtLaunch;}
            Debug.Log("[Galaxy Seats] confirmed P1..P"+worlds.Length+" "+string.Join(" | ",worlds));
        }
        private KScreen map;
        private MinionSelectScreen crew;
        private MinionStartingStats[] offeredRoster;
        private OpeningPhase phase;
        internal string notice;
        private bool mapWasOpened;
        internal byte Common {get;private set;}
        internal bool Selecting {get{return phase!=OpeningPhase.Playing && Common!=0;}}
        private void Agree(byte guest)
        {
            if(group!=null){AgreeGroup(guest);return;}
            byte shared=OpeningProtocol.Shared(OpeningProtocol.Local,guest);
            if(Common!=0 && (Common & guest)!=Common)
                throw new InvalidDataException("好友的 DLC 已变更，请返回主菜单重新开房");
            if(Common!=0)return;
            if(phase==OpeningPhase.Playing)shared=MapContent.SaveMask();
            if((shared & guest)!=shared)throw new InvalidDataException("好友缺少当前存档要求的 DLC");
            Common=shared;
            if (phase == OpeningPhase.Map) StartMap.RoomAgreed();
            Debug.Log("[Galaxy DLC] host="+OpeningProtocol.Local+" guest="+guest+" common="+Common);
        }
        internal bool EditingMap {get{return phase==OpeningPhase.Map && Common!=0;}}
        internal bool Split,Continuing;
        internal void ConfirmMap(int revision,bool ready)
        {
            if(!EditingMap)throw new InvalidDataException("选星阶段已结束");
            var view=Capture();
            if(ready && !HasGuest)throw new InvalidDataException("请等待好友重新连接");
            if(ready)StartMap.RequirePair(view);
            if(group!=null && ready && !AllStars())throw new InvalidDataException("等待全部初始星选定");
            draft.ConfirmHost(revision,ready);
            notice=null;
        }

        internal bool BlocksJoin { get { return mapWasOpened && phase != OpeningPhase.Playing; } }
        internal void ForgetGuest() { seat.Disconnect(); }

        internal bool ResumeCrew { get { return phase == OpeningPhase.Crew && crew != null; } }
        internal OpeningHost ForNewRoom()
        {
            if(Continuing)return null;
            if (phase != OpeningPhase.Generating && phase != OpeningPhase.Crew &&
                phase != OpeningPhase.Launching && !(phase == OpeningPhase.Playing && Split)) return null;
            return new OpeningHost { phase = phase, crew = crew, Common = Common, origin = origin,
                Split = Split, mapWasOpened = true };
        }

        internal void ShowMap(KScreen screen)
        {
            if (phase == OpeningPhase.Playing) return;
            map = screen;
            phase = OpeningPhase.Map;
            mapWasOpened = true;
            notice = null;
        }

        internal void CloseMap(KScreen screen)
        {
            if (map != screen) return;
            map = null;
            if (phase == OpeningPhase.Map)
            {
                phase = OpeningPhase.Waiting;
                draft.Invalidate();
            }
        }

        internal void ShowCrew(MinionSelectScreen screen)
        {
            if (phase == OpeningPhase.Playing) return;
            if(crew!=screen || phase!=OpeningPhase.Crew)approvedCrew=null;
            crew = screen;
            Split = DualOpening.IsDual(screen);
            phase = OpeningPhase.Crew;
            mapWasOpened = true;
            notice = null;
        }

        internal void Started()
        {
            phase = OpeningPhase.Playing;
            map = null;
            crew = null;
        }

        internal bool Advance(OpeningPhase from, bool connected)
        {
            if (phase != from || InvalidRoster) return false;
            if (group!=null && !AllGuestsReady()){notice="等待所有好友连接并确认当前选择";return false;}
            if (!connected || !HasGuest)
            {
                notice = "好友已离线，请重连并重新确认。";
                return false;
            }
            if(phase==OpeningPhase.Crew && !Split){notice="未识别到两组独立选人，已停止出发。请返回选星界面。";return false;}
            if (phase == OpeningPhase.Crew && !DualOpening.AllCrewPagesReady(crew)){
                notice="请等待两组候选人生成完毕。";return false;
            }
            if(from==OpeningPhase.Map && !Capture().HostReady){
                notice="请先在双星面板确认星球和距离。";return false;
            }
            if (!Capture().GuestReady)
            {
                notice = "请好友确认当前版本后再继续。";
                return false;
            }

            if (from == OpeningPhase.Map){
                if(group!=null)LockHomes();
                phase = OpeningPhase.Generating;
            }
            else
                phase = OpeningPhase.Launching;
            notice = null;
            return true;
        }

        internal byte[] Dispatch(byte[] request)
        {
            OpeningEdit edit;
            float now = Time.realtimeSinceStartup;
            try
            {
                edit = OpeningProtocol.ReadRequest(request);
                // A running colony has its own pairing handshake. The opening seat
                // protects map and crew selection only.
                if (phase == OpeningPhase.Playing) Agree(edit.Available);
                else seat.Accept(edit, now, Agree);
            }
            catch (Exception error)
            {
                string reason = error.GetBaseException().Message;
                return OpeningProtocol.Reply(new OpeningSnapshot {
                    Draft = Guid.NewGuid(), Error = reason.Length > 512 ? reason.Substring(0, 512) : reason
                });
            }
            try
            {
                if (edit.Action == OpeningAction.Leave)
                    return OpeningProtocol.Reply(new OpeningSnapshot { Draft = edit.Draft, Common = Common });
                var view = Capture();
                if (edit.Action == OpeningAction.Read || edit.Action == OpeningAction.Resume)
                    return OpeningProtocol.Reply(view);
                if (!seat.Online) throw new InvalidDataException("连接已超时，请核对开局设置并重新确认。");
                draft.DemandCurrent(edit);
                if (phase != OpeningPhase.Map && phase != OpeningPhase.Crew)
                    throw new InvalidDataException("This opening stage cannot be edited");
                if (edit.Action == OpeningAction.Withdraw)draft.Withdraw(edit);
                else if (edit.Action == OpeningAction.Ready || edit.Action == OpeningAction.Acknowledge)
                {
                    if(phase==OpeningPhase.Map){StartMap.RequirePair(view);if(group!=null && !AllStars())throw new InvalidDataException("等待全部初始星选定");}
                    if (phase == OpeningPhase.Crew && !DualOpening.AllCrewPagesReady(crew))
                        throw new InvalidDataException("请等待两组候选人生成完毕。");
                    if (edit.Action == OpeningAction.Ready)
                    {
                        if(phase==OpeningPhase.Crew){
                            if(view.GuestReady)throw new InvalidDataException("请先撤销上次确认");
                            offeredRoster=edit.Key=="roster"?OpeningCompatibility.Unpack(edit.Value):null;
                        }
                        view.Receipt = draft.Offer(edit);
                        seat.Edited(now);
                        return OpeningProtocol.Reply(view);
                    }
                    draft.Acknowledge(edit);
                    if(phase==OpeningPhase.Crew)StartingCrew.Get(crew).Submit(index,offeredRoster);
                }
                else if (phase==OpeningPhase.Crew && view.GuestReady)throw new InvalidDataException("请先取消自己的选人确认");
                else if (phase == OpeningPhase.Map)
                    StartMap.EditMap(map, edit,index);
                else
                    DualOpening.EditCrew(crew, edit,index);
                seat.Edited(now);
                notice = null;
                return OpeningProtocol.Reply(Capture());
            }
            catch (Exception error)
            {
                var view = new OpeningSnapshot { Common=Common, Phase = phase, Continuing=Continuing, Split = Split };
                try { view = Capture(); }
                catch (Exception) { view = draft.Observe(view); }
                view.Error = error.GetBaseException().Message;
                if (view.Error.Length > 512) view.Error = view.Error.Substring(0, 512);
                Debug.LogWarning("[Galaxy Opening] " + view.Error);
                return OpeningProtocol.Reply(view);
            }
        }

        internal OpeningSnapshot Capture()
        {
            var view = new OpeningSnapshot { Common=group!=null && Common==0?(byte)1:Common, Phase = phase, Continuing=Continuing, Split = Split };
            string context = null;
            if (phase == OpeningPhase.Map)
            {
                context = StartMap.ReadMap(map, view);
                if(group!=null)context+=StartMap.ViewFor(view,index);
                origin = view.Rows.FirstOrDefault(r=>r.Key=="@origin");
            }
            else
            {
                if (phase == OpeningPhase.Crew) DualOpening.ReadCrew(crew, view,index);
                if (origin != null && phase != OpeningPhase.Waiting && phase != OpeningPhase.Playing)
                    view.Rows = view.Rows.Concat(new[]{origin}).ToArray();
            }
            if(group!=null && lockedWorlds!=null && phase!=OpeningPhase.Map && phase!=OpeningPhase.Waiting)
                view.Rows=view.Rows.Concat(new[]{new OpeningRow{Key="@home",Label=HomeKey(index),Detail=index.ToString(),Slot=-4}}).ToArray();
            return draft.Observe(view, context, group!=null && phase==OpeningPhase.Map?StartMap.Vote395(view,index):null);
        }

        internal bool CanShowDepart {get{return phase==OpeningPhase.Crew && crew!=null;}}
        internal void DepartFromHeader(){
            if(InvalidRoster || !CanShowDepart)return;
            var button=AccessTools.Field(typeof(CharacterSelectionController),"proceedButton").GetValue(crew) as KButton;
            if(button!=null)button.SignalClick(KKeyCode.Mouse0);
        }
        private bool InvalidRoster {
            get{
                if(phase!=OpeningPhase.Crew || crew==null)return false;
                var team=StartingCrew.Get(crew);
                return team!=null && !team.SlotsValid;
            }
        }
        internal string Status()
        {
            if(InvalidRoster)return OpeningCompatibility.Mismatch;
            if(group!=null)return GroupStatus();
            if (Common != 0 && phase != OpeningPhase.Playing && phase != OpeningPhase.Launching && !HasGuest)
                return "好友已离线，已保留开局选择。请重连并重新确认。";
            if (phase == OpeningPhase.Waiting) return Common==0?"等待好友连接，正在核对共有 DLC":"双方 DLC 已确认，请进入原版选星界面。";
            if (phase == OpeningPhase.Generating) return "正在生成地形，随后进入共同选人。";
            if (phase == OpeningPhase.Crew || phase == OpeningPhase.Map)
            {
                try
                {
                    var view = Capture();
                    if(phase==OpeningPhase.Map)return view.HostReady && view.GuestReady?"双方已确认星球和距离，点击原版开始按钮。":"共同选星  ·  "+(view.HostReady?"你已确认":"你待确认")+"  /  "+(view.GuestReady?"好友已确认":"好友待确认");
                    return view.GuestReady?"好友已确认自己的名单，准备好后点击原版出发。":"你负责主星选人  ·  好友正在选择自己的名单";
                }
                catch (Exception error) { return "共享开局 · " + error.GetBaseException().Message; }
            }
            return "正在建立殖民地。";
        }
    }

    internal static class DualOpening
    {
        [HarmonyPatch(typeof(MinionSelectScreen), "OnSpawn")]
        [HarmonyPriority(Priority.Last)]
        private static class TrackCrew
        {
            private static void Postfix(MinionSelectScreen __instance)
            {
                OpeningGuest.TrackCrew(__instance);
                if(NativeMod.Opening!=null || OpeningGuest.Active!=null)OpeningCompatibility.Fit(__instance);
                if (NativeMod.Opening != null && SaveLoader.Instance != null && !SaveLoader.Instance.loadedFromSave)
                    NativeMod.Opening.ShowCrew(__instance);
            }
        }

        [HarmonyPatch(typeof(MinionSelectScreen), "OnProceed")]
        [HarmonyPriority(Priority.First)]
        private static class ConfirmCrew
        {
            private static bool Prefix()
            {
                if(OpeningGuest.GuestProceed())return false;
                return NativeMod.AllowOpeningAdvance(OpeningPhase.Crew);
            }
        }

        private static object Field(object target, string name)
        {
            return AccessTools.Field(target.GetType(), name).GetValue(target);
        }

        private static object Property(object target, string name)
        {
            return AccessTools.Property(target.GetType(), name).GetValue(target, null);
        }

        private static object Call(object target, string name, Type[] types, params object[] args)
        {
            var staticType = target as Type;
            var type = staticType ?? target.GetType();
            var method = AccessTools.Method(type, name, types);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            return method.Invoke(staticType == null ? target : null, args);
        }

        private static StartingCrew CrewSelection(MinionSelectScreen screen){return StartingCrew.Get(screen);}

        private static CharacterContainer[][] CrewPages(MinionSelectScreen screen, object selection, out string[] labels)
        {
            if (selection == null)
            {
                labels = new[] { "主星" };
                return new[] { ((IEnumerable)Field(screen, "containers")).Cast<CharacterContainer>().ToArray() };
            }
            ((StartingCrew)selection).RefreshHost();
            var pages = ((IEnumerable)Field(selection, "pages")).Cast<object>().ToArray();
            labels = pages.Select(page => Strings.Get(((ProcGen.World)Field(page, "World")).name).ToString()).ToArray();
            return pages.Select(page => (CharacterContainer[])Field(page, "Cards")).ToArray();
        }

        internal static bool IsDual(MinionSelectScreen screen)
        {
            string[] labels;
            return CrewPages(screen, CrewSelection(screen), out labels).Length == (NativeMod.FourHost?NativeMod.RoomSize:2);
        }

        internal static bool AllCrewPagesReady(MinionSelectScreen screen)
        {
            string[] labels;
            var pages = CrewPages(screen, CrewSelection(screen), out labels);
            return pages.Length > 0 && pages.All(page => page != null && page.Length>0 && page.All(card => card!=null && card.Stats != null));
        }

        internal static void ReadCrew(MinionSelectScreen screen, OpeningSnapshot view,int slot=1)
        {
            string[] labels;
            var pages = CrewPages(screen, CrewSelection(screen), out labels);
            var rows = new List<OpeningRow>();
            for (int i = 0; i < pages.Length; i++)
            {
                if(i!=0 && i!=slot)continue;
                rows.Add(new OpeningRow { Key = i==0?"0":"1", Slot = i==0?1:2, Label = labels[i], Detail = pages[i] == null ? "未打开" : "" });
                // The guest's draft is independent of changes to the host's cards.
                if (i==0 || pages[i] == null) continue;
                for (int j = 0; j < pages[i].Length; j++)
                {
                    var stats = pages[i][j].Stats;
                    var detail = stats == null ? "" : string.Join(" / ", stats.Traits.Where(trait => trait != null)
                        .Select(trait => trait.Id).Concat(stats.StartingLevels.OrderBy(level => level.Key)
                        .Select(level => level.Key + " " + level.Value)).Concat(stats.skillAptitudes.Keys.Select(skill => skill.Id)));
                    rows.Add(new OpeningRow { Key = "1:" + j, Slot = 2, Label = stats == null ? "生成中" : stats.Name, Detail = detail, Summary=GuestCards.Encode(stats) });
                }
            }
            rows.Add(new OpeningRow { Key = "@skill:", Slot = -1, Label = "随机兴趣", Detail = "" });
            foreach (var skill in Db.Get().SkillGroups.resources.Where(skill => skill.allowAsAptitude).OrderBy(skill => skill.Id))
                rows.Add(new OpeningRow { Key = "@skill:" + skill.Id, Slot = -1, Label = ((IListableOption)skill).GetProperName(), Detail = "" });
            if (Game.IsDlcActiveForCurrentSave("DLC3_ID"))
            {
                rows.Add(new OpeningRow { Key = "@model:", Slot = -2, Label = "随机体型", Detail = "" });
                rows.Add(new OpeningRow { Key = "@model:normal", Slot = -2, Label = "普通复制人", Detail = "" });
                rows.Add(new OpeningRow { Key = "@model:bionic", Slot = -2, Label = "仿生复制人", Detail = "" });
            }
            view.Rows = rows.ToArray();
        }

        internal static void EditCrew(MinionSelectScreen screen, OpeningEdit edit,int slot=1)
        {
            var selection = CrewSelection(screen);
            string[] labels;
            var pages = CrewPages(screen, selection, out labels);
            if(edit.Action==OpeningAction.RerollAll){
                if(slot>=pages.Length || pages[slot]==null)throw new InvalidDataException("请等待候选人生成");
                foreach(var cardEntry in pages[slot])cardEntry.Reshuffle(true);
                return;
            }
            string[] key = edit.Key.Split(':');
            int page;
            if (!int.TryParse(key[0], NumberStyles.None, CultureInfo.InvariantCulture, out page) || page >= pages.Length)
                throw new InvalidDataException("Unknown opening crew planet");
            if(page!=1 || slot>=pages.Length)throw new InvalidDataException("只能编辑自己星球的复制人");
            page=slot;
            int card;
            if (key.Length != 2 || pages[page] == null ||
                !int.TryParse(key[1], NumberStyles.None, CultureInfo.InvariantCulture, out card) || card >= pages[page].Length)
                throw new InvalidDataException("Open this crew page before editing a candidate");
            var candidate = pages[page][card];
            if (candidate.Stats == null) throw new InvalidDataException("The candidate is still being generated");
            if (edit.Action == OpeningAction.Reroll)
                candidate.Reshuffle(true);
            else if (edit.Action == OpeningAction.Focus)
            {
                var skill = edit.Value == "" ? null : Db.Get().SkillGroups.TryGet(edit.Value);
                if (edit.Value != "" && (skill == null || !skill.allowAsAptitude))
                    throw new InvalidDataException("That starting interest is not available");
                Call(candidate, "OnArchetypeEntryClick", new[] { typeof(IListableOption), typeof(object) }, skill, null);
            }
            else if (edit.Action == OpeningAction.Model)
                SelectModel(candidate, edit.Value);
            else if (edit.Action == OpeningAction.Rename)
            {
                string name = edit.Value.Trim();
                if (name.Length == 0 || name.Length > 32 || name.Any(character => char.IsControl(character) || character == '<' || character == '>'))
                    throw new InvalidDataException("Use a name of 1 to 32 plain-text characters");
                candidate.ForceStopEditingTitle();
                Call(candidate, "OnNameChanged", new[] { typeof(string) }, name);
                candidate.SetMinion(candidate.Stats);
            }
            else throw new InvalidDataException("Unknown opening crew edit");
        }

        private static void SelectModel(CharacterContainer candidate, string model)
        {
            if (!Game.IsDlcActiveForCurrentSave("DLC3_ID") || (model != "" && model != "normal" && model != "bionic"))
                throw new InvalidDataException("That starting model is not available");
            object option = null;
            if (model != "")
            {
                bool bionic = model == "bionic";
                var modelType = AccessTools.Inner(typeof(CharacterContainer), "MinionModelOption");
                var tag = bionic ? GameTags.Minions.Models.Bionic : GameTags.Minions.Models.Standard;
                var icon = Assets.GetSprite(bionic ? "ui_duplicant_bionicminion_selection" : "ui_duplicant_minion_selection");
                option = Activator.CreateInstance(modelType, model, new List<Tag> { tag }, icon);
            }
            Call(candidate, "OnModelEntryClick", new[] { typeof(IListableOption), typeof(object) }, option, null);
        }
    }
}
