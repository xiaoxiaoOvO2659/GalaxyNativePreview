using HarmonyLib;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace GalaxyCoop.Native
{
    internal static class ExtraColony
    {
        // World template names are not identities. Resolve the actual containers
        // while DoReveal still has the placement offsets and native pod locations.
        private static readonly ConditionalWeakTable<Game,int[]> Homes=new ConditionalWeakTable<Game,int[]>();
        internal static int[] HomeIds(Game game){
            int[] ids;
            return game!=null && Homes.TryGetValue(game,out ids)?(int[])ids.Clone():null;
        }

        // The building spawner requires both a visible cell and a discovered world.
        [HarmonyPatch(typeof(WorldGenSpawner), "DoReveal")]
        static class RevealBases
        {
            static void Postfix(ProcGenGame.Cluster clusterLayout)
            {
                var extras=StartMap.Extras(clusterLayout).ToArray();
                if(extras.Length==0)return;
                Homes.Remove(Game.Instance);
                var homes=Enumerable.Repeat(-1,extras.Length+1).ToArray();
                homes[0]=ClusterManager.Instance.GetStartWorld().id;
                for(int slot=1;slot<homes.Length;slot++)
                {
                    var world=extras[slot-1];
                    var source=world.SpawnData.buildings.FirstOrDefault(b=>b.id==HeadquartersConfig.ID);
                    if(source!=null)source.id=ExobaseHeadquartersConfig.ID;
                    var pod = world.SpawnData.buildings.FirstOrDefault(b => b.id == ExobaseHeadquartersConfig.ID);
                    if (pod == null) continue;
                    int x = world.WorldOffset.x + pod.location_x;
                    int y = world.WorldOffset.y + pod.location_y;
                    int cell = Grid.XYToCell(x, y);
                    var colony = Grid.IsValidCell(cell) ? ClusterManager.Instance.GetWorld(Grid.WorldIdx[cell]) : null;
                    if (colony == null || colony.worldName != world.Settings.world.filePath || homes.Contains(colony.id))
                    {
                        Debug.LogWarning("[Galaxy Colony] Cannot resolve starting pod world " + world.Settings.world.filePath);
                        continue;
                    }
                    homes[slot]=colony.id;
                    if (!colony.IsDiscovered)
                        colony.SetDiscovered();
                    GridVisibility.Reveal(x, y, 18, 16.5f);
                }
                if(homes.Any(id=>id<0)){
                    Debug.LogWarning("[Galaxy Colony] Missing starter world assignment");
                    return;
                }
                Homes.Add(Game.Instance,homes);
                Debug.Log("[Galaxy Colony] starter IDs by seat "+string.Join(",",homes));
            }
        }

        // The welcome animation moves every live duplicant to the main pod.
        // Initialize the extra colonies after that sequence and before the first save.
        [HarmonyPatch(typeof(WattsonMessage), "StartInitialSave")]
        static class NewColonies
        {
            static void Prefix(bool ___initialSaveStarted)
            {
                if (___initialSaveStarted) return;
                var selectedCrew = StartingCrew.Take(Game.Instance);
                StartMap.EndGeneration();
                if (selectedCrew == null) return;
                var homes=HomeIds(Game.Instance);
                if(homes==null || homes.Length!=selectedCrew.Length){
                    Debug.LogWarning("[Galaxy Colony] Cannot match starting rosters to generated worlds");
                    return;
                }
                for(int slot=1;slot<homes.Length;slot++)
                {
                    var world=ClusterManager.Instance.GetWorld(homes[slot]);
                    var crew=selectedCrew[slot];
                    if(world==null || crew==null)continue;
                    var pad = Components.Telepads.Items.FirstOrDefault(p => Grid.WorldIdx[Grid.PosToCell(p)] == world.id &&
                        p.GetComponent<Building>().Def.PrefabID == ExobaseHeadquartersConfig.ID);
                    if (pad == null)
                    {
                        Debug.LogWarning("[Galaxy Colony] Missing mini pod " + world.worldName);
                        continue;
                    }
                    if (Components.LiveMinionIdentities.Items.Any(m => Grid.WorldIdx[Grid.PosToCell(m)] == world.id)) continue;
                    var activation = pad.GetComponent<Activatable>();
                    if (activation != null && !activation.IsActivated)
                    {
                        AccessTools.Field(typeof(Activatable),"activated").SetValue(activation,true);
                        AccessTools.Method(typeof(Activatable),"UpdateFlag").Invoke(activation,null);
                    }
                    var pos = pad.transform.position;
                    SaveGame.Instance.GetComponent<UserNavigation>().SetWorldCameraStartPosition(world.id, new Vector3(pos.x, pos.y, 0));
                    int center = Grid.PosToCell(pad.gameObject);
                    for (int i = 0; i < crew.Length; i++)
                    {
                        var stats = crew[i];
                        var prefab = Assets.GetPrefab(BaseMinionConfig.GetMinionIDForModel(stats.personality.model));
                        var spawnPosition = Grid.CellToPosCBC(center + (i % 3) - 1, Grid.SceneLayer.Move);
                        var dupe = GameUtil.KInstantiate(prefab, spawnPosition, Grid.SceneLayer.Move);
                        Immigration.Instance.ApplyDefaultPersonalPriorities(dupe);
                        dupe.SetActive(true);
                        stats.Apply(dupe);
                        pad.AddNewBaseMinion(dupe, false);
                        if (stats.personality.model == GameTags.Minions.Models.Bionic)
                            PlaceBionicSupplies(center + (i % 3) - 1);
                    }
                    pad.ScheduleNewBaseEvents();
                    world.SetDupeVisited();
                    Debug.Log("[Galaxy Colony] "+world.worldName+" pod="+pad.name+" created="+crew.Length);
                }
            }

            // Vanilla schedules these supplies at the main pod. Put the same allotment
            // beside the chosen bionic duplicant before the first save.
            private static void PlaceBionicSupplies(int cell)
            {
                var position = Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore);
                for (int i = 0; i < 5; i++)
                    GameUtil.KInstantiate(Assets.GetPrefab("DisposableElectrobank_RawMetal"), position, Grid.SceneLayer.Ore).SetActive(true);
                GameUtil.KInstantiate(Assets.GetPrefab("LubricationStick"), position, Grid.SceneLayer.Ore).SetActive(true);
            }
        }
    }
}
