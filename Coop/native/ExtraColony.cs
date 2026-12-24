using HarmonyLib;
using System;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native
{
    internal static class ExtraColony
    {
        // The building spawner requires both a visible cell and a discovered world.
        [HarmonyPatch(typeof(WorldGenSpawner), "DoReveal")]
        static class RevealBases
        {
            static void Postfix(ProcGenGame.Cluster clusterLayout)
            {
                foreach (var world in clusterLayout.worlds)
                {
                    if (!StartMap.Extras(clusterLayout).Contains(world)) continue;
                    var source=world.SpawnData.buildings.FirstOrDefault(b=>b.id==HeadquartersConfig.ID);
                    if(source!=null)source.id=ExobaseHeadquartersConfig.ID;
                    var pod = world.SpawnData.buildings.FirstOrDefault(b => b.id == ExobaseHeadquartersConfig.ID);
                    if (pod == null) continue;
                    int x = world.WorldOffset.x + pod.location_x;
                    int y = world.WorldOffset.y + pod.location_y;
                    int cell = Grid.XYToCell(x, y);
                    var colony = Grid.IsValidCell(cell) ? ClusterManager.Instance.GetWorld(Grid.WorldIdx[cell]) : null;
                    if (colony == null || colony.worldName != world.Settings.world.filePath)
                    {
                        Debug.LogWarning("[Galaxy Colony] Cannot resolve starting pod world " + world.Settings.world.filePath);
                        continue;
                    }
                    if (!colony.IsDiscovered)
                        colony.SetDiscovered();
                    GridVisibility.Reveal(x, y, 18, 16.5f);
                }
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
                foreach (var world in ClusterManager.Instance.WorldContainers.ToArray())
                {
                    MinionStartingStats[] crew;
                    if (!selectedCrew.TryGetValue(world.worldName, out crew)) continue;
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
