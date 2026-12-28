using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyCoop.Native
{
    internal sealed class StartingCrew
    {
        internal const int CrewSize = 3;
        private static readonly ConditionalWeakTable<MinionSelectScreen, StartingCrew> Screens = new ConditionalWeakTable<MinionSelectScreen, StartingCrew>();
        private static readonly ConditionalWeakTable<Game, MinionStartingStats[][]> Confirmed = new ConditionalWeakTable<Game, MinionStartingStats[][]>();

        private sealed class Page
        {
            internal readonly ProcGen.World World;
            internal CharacterContainer[] Cards;
            internal KButton Tab;

            internal Page(ProcGen.World world) { World = world; }
        }

        private readonly MinionSelectScreen screen;
        private readonly Dictionary<int,MinionStartingStats[]> rosters=new Dictionary<int,MinionStartingStats[]>();
        internal void Submit(int slot,MinionStartingStats[] team){
            if(slot<=0 || slot>=pages.Length)throw new InvalidOperationException("开局席位无效");
            if(team==null)rosters.Remove(slot);else rosters[slot]=team;
        }
        internal void RefreshHost(){
            if(NativeMod.FourHost && NativeMod.Opening!=null)pages[0].Cards=OpeningCompatibility.Cards(screen);
        }
        private readonly Page[] pages;
        private readonly bool chinese = Localization.GetLocale()!=null && (Localization.GetLocale().Code??"").StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        private int activePage;

        private StartingCrew(MinionSelectScreen screen, ProcGenGame.Cluster cluster)
        {
            this.screen = screen;
            pages = new[]{new Page(cluster.currentWorld.Settings.world)}.Concat(StartMap.Extras(cluster).Select(w=>new Page(w.Settings.world))).ToArray();
            pages[0].Cards = ((System.Collections.IEnumerable)AccessTools.Field(screen.GetType(),"containers").GetValue(screen)).Cast<CharacterContainer>().ToArray();
        }

        internal static MinionStartingStats[][] Take(Game game)
        {
            MinionStartingStats[][] crew;
            if (!Confirmed.TryGetValue(game, out crew)) return null;
            Confirmed.Remove(game);
            return crew;
        }

        [HarmonyPatch(typeof(MinionSelectScreen), "OnSpawn")]
        private static class CreateTabs
        {
            private static void Postfix(MinionSelectScreen __instance)
            {
                if(NativeMod.Selecting388 || __instance==NativeMod.screen388)return;
                var cluster = SaveLoader.Instance==null ? null : SaveLoader.Instance.Cluster;
                StartingCrew old;
                if (cluster==null || Screens.TryGetValue(__instance,out old) || StartMap.ExtraWorld(cluster)==null) return;

                var selection = new StartingCrew(__instance, cluster);
                Screens.Add(__instance, selection);
                if(NativeMod.Opening!=null)selection.CreateGuestCards();
                else{selection.AddTabs();selection.UpdateButtons();}
            }
        }

        [HarmonyPatch(typeof(MinionSelectScreen), "OnProceed")]
        private static class ConfirmTeams
        {
            private static bool Prefix(MinionSelectScreen __instance)
            {
                StartingCrew selection;
                if (!Screens.TryGetValue(__instance, out selection)) return true;
                return selection.ConfirmOrShowNext();
            }
        }

        private KButton Proceed { get { return (KButton)AccessTools.Field(screen.GetType(),"proceedButton").GetValue(screen); } }
        internal static StartingCrew Get(MinionSelectScreen screen) { StartingCrew value;return Screens.TryGetValue(screen,out value)?value:null; }
        private void AddTabs()
        {
            var row = new GameObject("Galaxy Starting Worlds", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            var rect = row.GetComponent<RectTransform>();
            rect.SetParent(screen.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.83f);
            rect.sizeDelta = new Vector2(760, 35);
            rect.anchoredPosition = Vector2.zero;
            layout.spacing = 8;
            layout.childForceExpandHeight = true;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childControlWidth = true;

            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                var tab = Util.KInstantiateUI<KButton>(Proceed.gameObject, row, true);
                tab.ClearOnClick();
                tab.onClick += () => Show(index);
                pages[i].Tab = tab;
                var label = tab.GetComponentInChildren<LocText>();
                label.enableAutoSizing = true;
                label.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            }
        }

        private void Show(int index)
        {
            if (index == activePage) return;
            foreach (var card in pages[activePage].Cards)
            {
                card.ForceStopEditingTitle();
                card.gameObject.SetActive(false);
            }

            activePage = index;
            var page = pages[index];
            if (page.Cards == null)
            {
                CreateCards(page,(GameObject)AccessTools.Field(screen.GetType(),"containerParent").GetValue(screen),false);
            }
            else
            {
                foreach (var card in page.Cards)
                    card.gameObject.SetActive(true);
            }
            UpdateButtons();
        }

        // Keep the extra native cards alive for delayed generation without changing
        // the host's visible page, layout or input focus.
        private void CreateGuestCards()
        {
            var layer=new GameObject("Galaxy Guest Crew",typeof(RectTransform),typeof(CanvasGroup));
            layer.transform.SetParent(screen.transform,false);
            var group=layer.GetComponent<CanvasGroup>();
            group.alpha=0;group.interactable=false;group.blocksRaycasts=false;
            foreach(var page in pages.Skip(1))CreateCards(page,layer,true);
        }
        private void CreateCards(Page page,GameObject parent,bool remote)
        {
            var template=ProcGen.SettingsCache.worlds.GetWorldData(page.World.filePath);
            var prefab=(CharacterContainer)AccessTools.Field(screen.GetType(),"containerPrefab").GetValue(screen);
            page.Cards=new CharacterContainer[CrewSize];
            for(int i=0;i<CrewSize;i++){
                var card=Util.KInstantiateUI<CharacterContainer>(prefab.gameObject,parent);
                card.SetController(screen);
                if(remote)screen.OnReshuffleEvent-=card.Reshuffle;
                card.SetReshufflingState(true);
                card.DisableSelectButton();
                if(template!=null && template.worldTags!=null && template.worldTags.Contains("Aquatic")){
                    aquatic.Add(card,new object());
                    if(card.Stats!=null)Swim(card);
                }
                page.Cards[i]=card;
            }
        }
        // The guest generates a preview with the host's cluster. Vanilla also
        // subscribes the swimming grant to every reroll here, before cards sync.
        [HarmonyPatch(typeof(MinionSelectScreen),"IsAquaticStartWorld")]
        private static class SeatAquatic391 {
            private static void Postfix(ref bool __result){
                string key=null;
                if(NativeMod.CrewOpen388 && ClusterManager.Instance!=null){
                    var world=ClusterManager.Instance.GetStartWorld();
                    if(world!=null)key=world.worldName;
                }else if(OpeningGuest.Active!=null)key=OpeningGuest.Active.CrewHome391;
                if(string.IsNullOrEmpty(key))return;
                var template=ProcGen.SettingsCache.worlds.GetWorldData(key);
                if(template!=null)__result=template.worldTags!=null && template.worldTags.Contains("Aquatic");
            }
        }
        private static void Swim(CharacterContainer card){AccessTools.Method(typeof(MinionSelectScreen),"EnsureSwimmingSkill").Invoke(null,new object[]{card});}
        private static readonly ConditionalWeakTable<CharacterContainer,object> aquatic = new ConditionalWeakTable<CharacterContainer,object>();
        // DelayedGeneration and a coroutine started during page creation can finish in
        // either order. Run the game's own aquatic check on the completed roll instead.
        [HarmonyPatch(typeof(CharacterContainer),"GenerateCharacter")]
        private static class AfterRoll
        {
            private static void Postfix(CharacterContainer __instance){
                object marker;
                if(aquatic.TryGetValue(__instance,out marker))Swim(__instance);
            }
        }

        private void UpdateButtons()
        {
            for (int i = 0; i < pages.Length; i++)
            {
                var page = pages[i];
                string name = Strings.Get(page.World.name);
                string marker = i == activePage ? "▶ " : "";
                string role = i == 0 ? (chinese ? "主星" : "Main") : (chinese ? "附加星" : "Second");
                page.Tab.GetComponentInChildren<LocText>().text = marker+role+" · "+name;
            }
            Proceed.GetComponentInChildren<LocText>().text =
                pages.Any(page => page.Cards == null)
                    ? (chinese ? "下一颗星球" : "NEXT WORLD")
                    : global::STRINGS.UI.IMMIGRANTSCREEN.EMBARK.ToString();
        }

        internal bool SlotsValid {get{RefreshHost();return OpeningCompatibility.Matches(screen,pages[0].Cards);}}
        private bool ConfirmOrShowNext()
        {
            if(NativeMod.Opening!=null && !SlotsValid)return false;
            if(NativeMod.FourHost && NativeMod.Opening!=null){
                for(int i=0;i<pages.Length;i++)if(pages[i].World.filePath!=NativeMod.Opening.HomeKey(i)){
                    Debug.LogWarning("[Galaxy Seats] crew page mismatch P"+(i+1));
                    Proceed.GetComponentInChildren<LocText>().text="星球与选人页不符，请返回选星";
                    return false;
                }
            }
            foreach (var card in pages[activePage].Cards)
                card.ForceStopEditingTitle();

            int next = Array.FindIndex(pages, page => page.Cards == null);
            if (next >= 0)
            {
                Show(next);
                return false;
            }
            if (pages.Any(page => page.Cards.Any(card => card.Stats == null)))
                return false;

            // Seat zero is spawned by the vanilla sequence. Keep every guest's
            // confirmed roster independent, including identical asteroid types.
            var plan = new MinionStartingStats[pages.Length][];
            for(int i=1;i<pages.Length;i++){
                if(!rosters.TryGetValue(i,out plan[i]))
                    plan[i]=pages[i].Cards.Select(card=>card.Stats).ToArray();
            }
            if(NativeMod.FourHost){
                NativeMod.InitialCounts=pages.Select((p,i)=>i==0?p.Cards.Length:plan[i].Length).ToArray();
                UnityEngine.Debug.Log("[Galaxy Start] confirmed counts "+string.Join(",",NativeMod.InitialCounts));
            }
            Confirmed.Remove(Game.Instance);
            Confirmed.Add(Game.Instance, plan);
            return true;
        }
    }
}
