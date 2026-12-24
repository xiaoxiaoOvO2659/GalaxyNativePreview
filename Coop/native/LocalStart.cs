using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static LocalStart localStart;

        // The controller serializes its own list independently of the scene roots.
        // Only project the saved array. A later seat may still need the live crew.
        [ThreadStatic] private static HashSet<int> splitAbsent;
        [HarmonyPatch(typeof(AssignmentGroupController), "OnSerialize")]
        private static class WriteSplitGroup
        {
            private static void Postfix(AssignmentGroupController __instance,
                ref Ref<MinionAssignablesProxy>[] ___minionsInGroupAtLoad)
            {
                if(splitAbsent!=null)
                    FilterGroup(__instance,ref ___minionsInGroupAtLoad,splitAbsent);
            }
        }

        // Old split files can point at proxies omitted from this seat. Resolve at
        // the same point as vanilla, before AddToAssignmentGroup can accept null.
        [HarmonyPatch(typeof(AssignmentGroupController), "RestoreGroupAssignees")]
        private static class ReadSplitGroup
        {
            private static void Prefix(AssignmentGroupController __instance,
                ref Ref<MinionAssignablesProxy>[] ___minionsInGroupAtLoad)
            {
                if(__instance.generateGroupOnStart && SplitFlight())
                    FilterGroup(__instance,ref ___minionsInGroupAtLoad,null);
            }
        }

        private static void FilterGroup(AssignmentGroupController controller,
            ref Ref<MinionAssignablesProxy>[] members,HashSet<int> absent)
        {
            if(members==null || members.Length==0)return;
            var kept=Array.FindAll(members,entry=>{
                var proxy=entry==null?null:entry.Get();
                return proxy!=null && (absent==null || !absent.Contains(proxy.TargetInstanceID));
            });
            if(kept.Length==members.Length)return;
            Debug.Log("[Galaxy Split] "+(absent==null?"restore":"write")+" "+controller.AssignmentGroupID+
                " members="+members.Length+" retained="+kept.Length);
            members=kept;
        }

        private sealed partial class LocalStart
        {
            internal readonly bool IsHost;
            internal readonly Guid Room;
            internal readonly SteamLobby Steam;
            internal readonly Func<byte[], Task<byte[]>> Exchange;
            internal RoomServer Server;
            private readonly TcpConfig tcp;
            internal string PathName;
            internal bool Loaded;
            private float rosterDeadline;
            internal string Failure;

            internal LocalStart(bool isHost, Guid room, SteamLobby steam, Func<byte[], Task<byte[]>> exchange)
            {
                IsHost = isHost;
                Room = room;
                Steam = steam;
                tcp=steam==null?openingConfig:null;
                Exchange = exchange;
                PathName = Path.Combine(SaveLoader.GetSavePrefixAndCreateFolder(), Name(isHost), Name(isHost) + ".sav");
            }

            private string Name(bool hostRole)
            {
                return "Galaxy-" + Room.ToString("N").Substring(0, 12) + (hostRole ? "-Host" : "-Guest");
            }

            private Guid Colony(bool hostRole)
            {
                byte[] bytes = Room.ToByteArray();
                bytes[0] ^= (byte)(hostRole ? 1 : 2);
                return new Guid(bytes);
            }

            internal static Guid NewRoom(bool swapped)
            {
                var worlds = ClusterManager.Instance.WorldContainers.Where(w => w.IsDiscovered && !w.IsModuleInterior)
                    .OrderByDescending(w => w.IsStartWorld).ToArray();
                if (worlds.Length != 2) throw new InvalidDataException("双星归属与实际星图不匹配。");
                var bytes = Guid.NewGuid().ToByteArray();
                bytes[14] = checked((byte)worlds[swapped ? 1 : 0].id);
                bytes[15] = checked((byte)worlds[swapped ? 0 : 1].id);
                return new Guid(bytes);
            }

            internal byte[] Split(bool swap)
            {
                byte required=MapContent.SaveMask();
                if(Opening!=null && OpeningProtocol.Shared(Opening.Common,required)!=required)
                    throw new InvalidDataException("生成的星图超出双方共有 DLC，请重新开局");
                var worlds = ClusterManager.Instance.WorldContainers.Where(w => w.IsDiscovered && !w.IsModuleInterior)
                    .OrderByDescending(w => w.IsStartWorld).ToArray();
                if (worlds.Length != 2 || !worlds[0].IsStartWorld || worlds[1].IsStartWorld ||
                    worlds.Any(w => Components.LiveMinionIdentities.GetWorldItems(w.id).Count != 3))
                    throw new InvalidDataException("共同开局需要两颗已就绪的初始星，每星三人。");
                string remote = CachePath("assigned");
                int home = swap ? 1 : 0;
                WriteColony(remote, false, worlds[1 - home], worlds[home]);
                byte[] snapshot = File.ReadAllBytes(remote);
                File.Delete(remote);
                WriteColony(PathName, true, worlds[home], worlds[1 - home]);
                Show("已分配星球 · 房主 W" + worlds[home].id + " · 好友 W" + worlds[1 - home].id);
                return snapshot;
            }

            // The live six-person world is used twice. Only omit references to the
            // three deliberately excluded identities while writing this particular file.
            private static void FilterCrew<T>(List<Ref<T>> entries,HashSet<int> absent,List<System.Action> undo) where T:KMonoBehaviour
            {
                if(entries==null || entries.Count==0)return;
                var original=entries.ToArray();
                undo.Add(()=>{entries.Clear();entries.AddRange(original);});
                entries.RemoveAll(item=>{
                    var person=item==null?null:item.Get();
                    return person!=null && absent.Contains(person.GetComponent<KPrefabID>().InstanceID);
                });
            }

            private void WriteColony(string path, bool hostRole, WorldContainer home, WorldContainer away)
            {
                var manager = SaveLoader.Instance.saveManager;
                var original = manager.GetLists();
                var roots = new Dictionary<Tag, List<SaveLoadRoot>>();
                var omit=enrollOmit??(fourHomes==null?ExcludedWorlds(hostRole,home,away):new HashSet<int>(fourHomes.Where(id=>id!=home.id)));
                var absent=new HashSet<int>(Components.LiveMinionIdentities.Items.Where(m=>m!=null && omit.Contains(m.GetMyWorldId()))
                    .Select(m=>m.GetComponent<KPrefabID>().InstanceID));
                int removed = 0;
                foreach (var group in original)
                {
                    var keep = new List<SaveLoadRoot>();
                    foreach (var root in group.Value)
                    {
                        if (root != null && root.GetComponent<MinionIdentity>() != null &&
                            absent.Contains(root.GetComponent<KPrefabID>().InstanceID))
                        {
                            removed++;
                            continue;
                        }
                        var proxy = root == null ? null : root.GetComponent<MinionAssignablesProxy>();
                        if (proxy != null && absent.Contains(proxy.TargetInstanceID)) continue;
                        keep.Add(root);
                    }
                    if (keep.Count > 0) roots.Add(group.Key, keep);
                }
                if (removed != absent.Count || (!continuing && removed!=(fourHomes==null?3:InitialCounts.Sum()-InitialCounts[fourSeat])) || File.Exists(path)) throw new InvalidDataException("无法安全生成独立初始存档。");
                var loader = SaveLoader.Instance;
                var originalInfo = loader.GameInfo;
                var info = originalInfo;
                info.colonyGuid = fourHomes==null?Colony(hostRole):FourColony(Room,fourSeat);
                info.baseName = fourHomes==null?Name(hostRole):FourName(Room,fourSeat);
                var infoProperty = AccessTools.Property(typeof(SaveLoader), "GameInfo");
                var baseName = AccessTools.Field(typeof(SaveGame), "baseName");
                var scene = AccessTools.Field(typeof(SaveManager), "sceneObjects");
                var start = AccessTools.Field(typeof(WorldContainer), "isStartWorld");
                var mirror = SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if (mirror == null || (enrollOmit==null && (mirror.Received != 0 || mirror.Crewless)))
                    throw new InvalidDataException("共同开局的订阅标记异常");
                var oldPeer = mirror.Peer;
                int oldPlanet = mirror.Planet;
                var visited = AccessTools.Field(typeof(WorldContainer), "isDupeVisited");
                object oldVisited = visited.GetValue(away);
                bool oldStart = home.IsStartWorld, oldAwayStart = away.IsStartWorld;
                int current = ClusterManager.Instance.activeWorldId;
                string originalName = SaveGame.Instance.BaseName;
                var undo=new List<System.Action>();
                var previousAbsent=splitAbsent;
                try
                {
                    foreach(var schedule in ScheduleManager.Instance.GetSchedules())
                        FilterCrew(schedule.GetAssigned(),absent,undo);
                    foreach(var pad in Components.Telepads){
                        if(pad==null)continue;
                        foreach(var name in new[]{"aNewHopeEvents","extraPowerBanksEvents"})
                            FilterCrew((List<Ref<MinionIdentity>>)AccessTools.Field(typeof(Telepad),name).GetValue(pad),absent,undo);
                    }
                    if(enrollOmit==null && continuing)MarkConversion(mirror,hostRole,home,away,undo);
                    scene.SetValue(manager, roots);
                    start.SetValue(home, true);
                    if(away!=home)start.SetValue(away, false);
                    mirror.Crewless = true;
                    mirror.MapGuest = !hostRole;
                    mirror.Planet = away.id;
                    mirror.Peer = Colony(!hostRole).ToString();
                    if(away!=home)visited.SetValue(away, false);
                    if(enrollOmit!=null)mirror.Peer=FourColony(Room,fourSeat==0?1:0).ToString();
                    else if(fourHomes!=null)StampFour(mirror,undo);
                    ClusterManager.Instance.TimelapseModeOverrideActiveWorld(home.id);
                    infoProperty.SetValue(loader, info, null);
                    baseName.SetValue(SaveGame.Instance, info.baseName);
                    splitAbsent=absent;
                    if (loader.Save(path, false, false) != path || !File.Exists(path))
                        throw new IOException("独立存档写入失败。");
                    using (var stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite)) stream.Flush(true);
                }
                finally
                {
                    splitAbsent=previousAbsent;
                    for(int i=undo.Count-1;i>=0;i--)undo[i]();
                    scene.SetValue(manager, original);
                    start.SetValue(home, oldStart);
                    start.SetValue(away, oldAwayStart);
                    mirror.Crewless = false;
                    mirror.MapGuest = false;
                    mirror.Peer = oldPeer;
                    mirror.Planet = oldPlanet;
                    visited.SetValue(away, oldVisited);
                    ClusterManager.Instance.TimelapseModeOverrideActiveWorld(current);
                    infoProperty.SetValue(loader, originalInfo, null);
                    baseName.SetValue(SaveGame.Instance, originalName);
                }
            }

            internal void Load()
            {
                localStart = this;
                ResetOpening();
                host = null;
                guest = null;
                LoadingOverlay.Load(() => LoadScreen.DoLoad(PathName));
            }

            internal void Tick(Game game)
            {
                if (Failure != null) return;
                if (!Loaded)
                {
                    if (!SaveLoader.Instance.loadedFromSave || !game.GameStarted() ||
                        !string.Equals(Path.GetFullPath(SaveLoader.GetActiveSaveFilePath()), Path.GetFullPath(PathName),
                            StringComparison.OrdinalIgnoreCase)) return;
                    if (rosterDeadline == 0f) rosterDeadline = Time.realtimeSinceStartup + 12f;
                    if(continuing){if(!FinishSolo())return;}
                    else if (Components.LiveMinionIdentities.Count < 3 && Time.realtimeSinceStartup < rosterDeadline) return;
                    var binding = new PairBinding { Host = IsHost, Binding = Room, Local = Colony(IsHost), Peer = Colony(!IsHost) };
                    using (var sha = SHA256.Create())
                    using (var input = File.OpenRead(PathName))
                        binding.Checkpoint = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
                    var ids = Room.ToByteArray();
                    binding.NativeHome = ids[IsHost ? 14 : 15];
                    binding.NativePeer = ids[IsHost ? 15 : 14];
                    var home = binding.Home();
                    if (home.id != binding.NativeHome || binding.NativeHome == binding.NativePeer ||
                        ClusterManager.Instance.GetWorld(binding.NativePeer) == null)
                        throw new InvalidDataException("分配的归属与本地星图不一致。");
                    if (!continuing && Components.LiveMinionIdentities.GetWorldItems(home.id).Count != 3)
                        throw new InvalidDataException("本地初始名单不完整 W" + home.id + " local=" + Components.LiveMinionIdentities.GetWorldItems(home.id).Count + " total=" + Components.LiveMinionIdentities.Count);
                    ClusterManager.Instance.SetActiveWorld(home.id);
                    CameraController.Instance.CameraGoHome();
                    pair = new PairRoom(binding, Steam, null, Exchange, Server){Connection=tcp};
                    // The launch file fingerprint is checked once above. Later
                    // autosaves use the embedded binding and the freight journal.
                    binding.Checkpoint=null;
                    Server = null;
                    Loaded = true;
                    Show("本地模拟 W" + home.id + (IsHost ? " · 房主" : " · 好友"));
                }
                pair.Tick();
            }
        }
    }
}
