using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private const int CancelEvent = 2127324410;
        private static readonly string[] BuildingIds = {
            LadderConfig.ID, TileConfig.ID, InsulationTileConfig.ID, MeshTileConfig.ID,
            GasPermeableMembraneConfig.ID, StorageLockerConfig.ID, LadderFastConfig.ID
        };
        private static readonly WorldChange[] NoChanges = new WorldChange[0];

        private static bool WorkTypeOf(BuildingDef definition, out WorkType work)
        {
            int index = Array.IndexOf(BuildingIds, definition.PrefabID);
            work = index < 0 ? WorkType.Dig : (WorkType)(index + (int)WorkType.Ladder);
            return index >= 0;
        }

        private static BuildingDef Definition(WorkType work)
        {
            return Assets.GetBuildingDef(BuildingIds[(int)work - (int)WorkType.Ladder]);
        }

        private static GameObject WorkAt(int cell, WorkType work)
        {
            if (!Grid.IsValidCell(cell)) return null;
            if (work == WorkType.Dig) return Grid.Objects[cell, 7];
            BuildingDef definition = Definition(work);
            var entity = Grid.Objects[cell, (int)definition.ObjectLayer];
            if (HasDefinition(entity, definition, cell)) return entity;
            if (definition.TileLayer != ObjectLayer.NumLayers)
            {
                entity = Grid.Objects[cell, (int)definition.TileLayer];
                if (HasDefinition(entity, definition, cell)) return entity;
            }
            if (definition.ReplacementLayer != ObjectLayer.NumLayers)
            {
                entity = Grid.Objects[cell, (int)definition.ReplacementLayer];
                if (HasDefinition(entity, definition, cell)) return entity;
            }
            return null;
        }

        private static bool HasDefinition(GameObject entity, BuildingDef definition, int cell)
        {
            if (entity == null) return false;
            var building = entity.GetComponent<Building>();
            return building != null && building.Def == definition && building.GetCell() == cell;
        }

        private static bool TryWork(GameObject entity, out WorkType work, out WorldCell target)
        {
            work = WorkType.Dig;
            target = default(WorldCell);
            if (entity == null) return false;
            var building = entity.GetComponent<Building>();
            int cell = building == null ? Grid.PosToCell(entity) : building.GetCell();
            if (!TryTarget(cell, out target)) return false;
            if (building == null)
                return entity.GetComponent<Diggable>() != null && Grid.Objects[cell, 7] == entity;
            return WorkTypeOf(building.Def, out work) && WorkAt(cell, work) == entity;
        }

        private static byte WirePriority(PrioritySetting priority)
        {
            return (byte)Mathf.Clamp(priority.priority_value, 1, 9);
        }

        private static void SetPriority(GameObject entity, byte priority)
        {
            var prioritizable = entity == null ? null : entity.GetComponent<Prioritizable>();
            if (prioritizable != null)
                prioritizable.SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, priority));
        }

        private static bool DispatchWork(GameObject entity, WorldRequestKind operation, byte priority = 5)
        {
            if (ProtectedTarget(entity)) return false;
            if (applying || (!mirrorScene && (host == null || !host.Tracking))) return true;
            WorkType work;
            WorldCell target;
            if (!TryWork(entity, out work, out target)) return true;
            if (!mirrorScene)
            {
                host.Watch(target);
                return true;
            }
            if (guest != null) guest.Send(target, operation, work, priority);
            return false;
        }

        [HarmonyPatch(typeof(BuildingDef), "TryPlace", typeof(GameObject), typeof(Vector3), typeof(Orientation),
            typeof(IList<Tag>), typeof(string), typeof(bool), typeof(int))]
        private static class RouteBuild
        {
            private static bool Prefix(BuildingDef __instance, Vector3 pos, Orientation orientation, IList<Tag> selected_elements)
            {
                if (ProtectedCell(Grid.PosToCell(pos))) return false;
                if (applying || (!mirrorScene && (host == null || !host.Tracking))) return true;
                WorkType work;
                WorldCell target;
                if (!WorkTypeOf(__instance, out work) || orientation != Orientation.Neutral ||
                    !TryTarget(Grid.PosToCell(pos), out target))
                    return !mirrorScene;
                if (!mirrorScene)
                {
                    host.Watch(target);
                    return true;
                }
                if (guest != null && selected_elements != null && selected_elements.Count == 1)
                {
                    var material = ElementLoader.GetElement(selected_elements[0]);
                    var plan = PlanScreen.Instance;
                    var product = plan == null ? null : plan.ProductInfoScreen;
                    var panel = product == null ? null : product.materialSelectionPanel;
                    var screen = panel == null ? null : panel.PriorityScreen;
                    byte priority = screen == null ? (byte)5 : WirePriority(screen.GetLastSelectedPriority());
                    if (material != null) guest.Send(target, WorldRequestKind.Build, work, priority, (int)material.id);
                }
                return false;
            }
        }

        [HarmonyPatch(typeof(CancellableDig), "OnCancel")]
        private static class RouteCancelDig
        {
            private static bool Prefix(CancellableDig __instance)
            {
                return DispatchWork(__instance.gameObject, WorldRequestKind.Cancel);
            }
        }

        [HarmonyPatch(typeof(Constructable), "OnCancel")]
        private static class RouteCancelBuild
        {
            private static bool Prefix(Constructable __instance)
            {
                return DispatchWork(__instance.gameObject, WorldRequestKind.Cancel);
            }
        }

        [HarmonyPatch(typeof(Cancellable), "OnCancel")]
        private static class HoldGuestBlueprint
        {
            private static bool Prefix(Cancellable __instance)
            {
                if (ProtectedTarget(__instance.gameObject)) return false;
                if (!mirrorScene || applying) return true;
                return __instance.GetComponent<Constructable>() == null;
            }
        }

        [HarmonyPatch(typeof(Deconstructable), "QueueDeconstruction", typeof(bool))]
        private static class RouteDemolish
        {
            private static bool Prefix(Deconstructable __instance)
            {
                if (ProtectedTarget(__instance.gameObject)) return false;
                if (applying || (!mirrorScene && (host == null || !host.Tracking))) return true;
                var screen = ToolMenu.Instance == null ? null : ToolMenu.Instance.PriorityScreen;
                byte priority = screen == null ? (byte)5 : WirePriority(screen.GetLastSelectedPriority());
                return DispatchWork(__instance.gameObject, WorldRequestKind.Deconstruct, priority);
            }
        }

        [HarmonyPatch(typeof(Deconstructable), "CancelDeconstruction")]
        private static class RouteCancelDemolish
        {
            private static bool Prefix(Deconstructable __instance)
            {
                return !__instance.IsMarkedForDeconstruction() || DispatchWork(__instance.gameObject, WorldRequestKind.Cancel);
            }
        }

        [HarmonyPatch(typeof(Prioritizable), "SetMasterPriority")]
        private static class RoutePriority
        {
            private static bool Prefix(Prioritizable __instance, PrioritySetting priority)
            {
                if (mirrorScene && !applying && priority.priority_class != PriorityScreen.PriorityClass.basic) return false;
                return DispatchWork(__instance.gameObject, WorldRequestKind.Priority, WirePriority(priority));
            }
        }

        private static bool ExecuteWork(WorldRequest order, int cell)
        {
            if (!Grid.IsValidCell(cell) || Grid.Visible[cell] == 0) return false;
            var entity = WorkAt(cell, order.Work);
            applying = true;
            try
            {
                switch (order.Kind)
                {
                    case WorldRequestKind.Dig:
                        if (order.Work != WorkType.Dig || !CanDig(cell)) return false;
                        entity = DigTool.PlaceDig(cell, 0);
                        if (entity == null) return false;
                        SetPriority(entity, order.Priority);
                        return true;
                    case WorldRequestKind.Build:
                        if (order.Work == WorkType.Dig || entity != null) return false;
                        var definition = Definition(order.Work);
                        var material = ElementLoader.FindElementByHash((SimHashes)order.Material);
                        if (material == null || !MaterialSelector.GetValidMaterials(definition.MaterialCategory[0]).Contains(material.tag))
                            return false;
                        var materials = new List<Tag> { material.tag };
                        var world = ClusterManager.Instance.GetWorld(Grid.WorldIdx[cell]);
                        if (!definition.MaterialsAvailable(materials, world)) return false;
                        entity = definition.TryPlace(definition.BuildingPreview, Grid.CellToPosCBC(cell, Grid.SceneLayer.Building),
                            Orientation.Neutral, materials, null, false);
                        if (entity == null) return false;
                        SetPriority(entity, order.Priority);
                        return true;
                    case WorldRequestKind.Cancel:
                        if (entity == null) return false;
                        var deconstruct = entity.GetComponent<Deconstructable>();
                        if (deconstruct != null && deconstruct.IsMarkedForDeconstruction())
                        {
                            deconstruct.CancelDeconstruction();
                            return true;
                        }
                        if (order.Work != WorkType.Dig && entity.GetComponent<Constructable>() == null) return false;
                        entity.Trigger(CancelEvent, (object)BoxedBools.Box(true));
                        return true;
                    case WorldRequestKind.Deconstruct:
                        var task = entity == null ? null : entity.GetComponent<Deconstructable>();
                        if (task == null || !task.allowDeconstruction || task.IsMarkedForDeconstruction()) return false;
                        task.QueueDeconstruction(true);
                        if (!task.IsMarkedForDeconstruction()) return false;
                        SetPriority(entity, order.Priority);
                        return true;
                    case WorldRequestKind.Priority:
                        if (entity == null || entity.GetComponent<Prioritizable>() == null) return false;
                        SetPriority(entity, order.Priority);
                        return true;
                    default:
                        return false;
                }
            }
            finally { applying = false; }
        }

        private static WorldChange ReadWork(int cell, WorldCell target, WorkType work)
        {
            var state = new WorldChange { Kind = WorldChangeKind.Work, Work = work, Target = target, Priority = 5 };
            var entity = WorkAt(cell, work);
            if (entity == null) return state;
            var priority = entity.GetComponent<Prioritizable>();
            if (priority != null) state.Priority = WirePriority(priority.GetMasterPriority());
            if (work == WorkType.Dig || entity.GetComponent<Constructable>() != null)
                state.State = WorkState.Planned;
            else
            {
                var deconstructable = entity.GetComponent<Deconstructable>();
                state.State = deconstructable != null && deconstructable.IsMarkedForDeconstruction()
                    ? WorkState.Deconstruct : WorkState.Built;
            }
            var primary = entity.GetComponent<PrimaryElement>();
            if (work != WorkType.Dig && primary != null) state.Element = (int)primary.ElementID;
            return state;
        }

        private static void ApplyWork(int cell, WorldChange change)
        {
            var entity = WorkAt(cell, change.Work);
            applying = true;
            try
            {
                if (change.State == WorkState.Absent)
                {
                    if (entity != null)
                    {
                        if (change.Work == WorkType.Dig) entity.Trigger(CancelEvent, (object)BoxedBools.Box(true));
                        else Util.KDestroyGameObject(entity);
                    }
                    return;
                }
                if (change.Work == WorkType.Dig)
                {
                    if (entity == null) entity = DigTool.PlaceDig(cell, 0);
                }
                else
                {
                    var definition = Definition(change.Work);
                    var material = ElementLoader.FindElementByHash((SimHashes)change.Element);
                    if (material == null) throw new InvalidDataException("Unknown construction material");
                    var materials = new List<Tag> { material.tag };
                    if (change.State == WorkState.Planned)
                    {
                        if (entity == null)
                            entity = definition.Instantiate(Grid.CellToPosCBC(cell, Grid.SceneLayer.Building), Orientation.Neutral, materials);
                    }
                    else if (entity == null || entity.GetComponent<Constructable>() != null)
                    {
                        if (entity != null) Util.KDestroyGameObject(entity);
                        entity = definition.Build(cell, Orientation.Neutral, null, materials, Heat381.Valid(definition.Temperature)?definition.Temperature:293.15f, false);
                    }
                }
                if (entity == null) throw new InvalidDataException("Could not mirror work at " + change.Target);
                var task = entity.GetComponent<Deconstructable>();
                if (task != null)
                {
                    if (change.State == WorkState.Deconstruct && !task.IsMarkedForDeconstruction()) task.QueueDeconstruction(false);
                    else if (change.State == WorkState.Built && task.IsMarkedForDeconstruction()) task.CancelDeconstruction();
                }
                SetPriority(entity, change.Priority);
            }
            finally { applying = false; }
        }

        private sealed class ObservedCell
        {
            private readonly int cell;
            private readonly WorldCell target;
            private readonly WorldChange[] work = new WorldChange[1 + BuildingIds.Length];
            private bool solid;

            internal ObservedCell(int cell, WorldCell target)
            {
                this.cell = cell;
                this.target = target;
                solid = Grid.Solid[cell];
                for (int index = 0; index < work.Length; index++)
                    work[index] = ReadWork(cell, target, (WorkType)(index + 1));
            }

            internal void Sample(Action<WorldChange> publish)
            {
                for (int index = 0; index < work.Length; index++)
                {
                    var current = ReadWork(cell, target, (WorkType)(index + 1));
                    var prior = work[index];
                    if (current.State == prior.State && current.Priority == prior.Priority && current.Element == prior.Element) continue;
                    work[index] = current;
                    publish(current);
                }
                bool isSolid = Grid.Solid[cell];
                if (solid != isSolid)
                {
                    solid = isSolid;
                    publish(new WorldChange
                    {
                        Target = target, Kind = WorldChangeKind.Terrain, Element = (int)Grid.Element[cell].id,
                        Mass = Grid.Mass[cell], Temperature = Mathf.Max(0f, Grid.Temperature[cell]),
                        Disease = Grid.DiseaseIdx[cell], DiseaseCount = Grid.DiseaseCount[cell]
                    });
                }
            }
        }
    }
}
