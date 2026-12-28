using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GalaxyCoop.Native
{
    internal static class PlanetView
    {
        internal static AsteroidView Capture(WorldContainer world, int slice)
        {
            var people = new List<DuplicantView>();
            foreach (var identity in Components.LiveMinionIdentities.Items)
            {
                if (identity == null) continue;
                int cell = Grid.PosToCell(identity);
                if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world.id) continue;
                int id = identity.GetComponent<KPrefabID>().InstanceID;
                if (id < 0) continue;
                Vector3 position = identity.transform.position;
                var anim = identity.GetComponent<KBatchedAnimController>();
                people.Add(new DuplicantView { Id = id, X = position.x - world.WorldOffset.x,
                    Y = position.y - world.WorldOffset.y, Animation = anim == null ? 0 : anim.currentAnim.HashValue,
                    Elapsed = anim == null || anim.CurrentAnim == null ? 0f :
                        Mathf.Clamp(anim.GetElapsedTime(), 0f, anim.CurrentAnim.totalTime),
                    FlipX = anim != null && anim.FlipX });
            }

            var stacks = new Dictionary<MaterialKey, WorldChange>();
            foreach (var pickup in Components.Pickupables.Items)
            {
                int cell;
                var primary = LooseElement(pickup, world, slice, out cell);
                if (primary == null) continue;
                int element = (int)primary.ElementID;
                var key = new MaterialKey(cell, element);
                WorldChange stack;
                if (!stacks.TryGetValue(key, out stack))
                {
                    int x, y;
                    Grid.CellToXY(cell, out x, out y);
                    stack = new WorldChange { Kind = WorldChangeKind.LooseMaterial, Element = element,
                        Target = new WorldCell(world.id, x - world.WorldOffset.x, y - world.WorldOffset.y),
                        Temperature = Heat381.Read(primary), Disease = primary.DiseaseIdx };
                    stacks.Add(key, stack);
                }
                stack.Mass += primary.Mass;
                stack.DiseaseCount += primary.DiseaseCount;
            }
            var materials = new WorldChange[stacks.Count];
            stacks.Values.CopyTo(materials, 0);
            return new AsteroidView { People = people.ToArray(), Materials = materials };
        }

        internal static int Apply(WorldContainer world, int slice, AsteroidView view)
        {
            var positions = new Dictionary<int, DuplicantView>();
            foreach (var person in view.People)
            {
                if (person.Id<0 || !(person.X>=0 && person.Y>=0 && person.X<world.WorldSize.x && person.Y<world.WorldSize.y) ||
                    positions.ContainsKey(person.Id)){NativeMod.ViewRepair382("legacy crew");continue;}
                var sample=person;
                if(!(sample.Elapsed>=0 && sample.Elapsed<=86400)){sample.Elapsed=0;NativeMod.ViewRepair382("legacy pose");}
                positions.Add(sample.Id, sample);
            }

            int moved = 0;
            foreach (var identity in Components.LiveMinionIdentities.Items)
            {
                if (identity == null) continue;
                int current=Grid.PosToCell(identity);
                if(!Grid.IsValidCell(current) || Grid.WorldIdx[current]!=world.id)continue;
                DuplicantView sample;
                if (!positions.TryGetValue(identity.GetComponent<KPrefabID>().InstanceID, out sample)) continue;
                Vector3 previous = identity.transform.position;
                var next = new Vector3(world.WorldOffset.x + sample.X, world.WorldOffset.y + sample.Y, previous.z);
                if ((previous - next).sqrMagnitude >= 0.0001f)
                {
                    identity.transform.SetPosition(next);
                    moved++;
                }
                var anim = identity.GetComponent<KBatchedAnimController>();
                var animation = new HashedString(sample.Animation);
                if (anim != null && animation.IsValid && anim.HasAnimation(animation))
                {
                    anim.FlipX = sample.FlipX;
                    if (anim.currentAnim != animation)
                        anim.Play(animation, KAnim.PlayMode.Loop, 0f);
                    if (anim.CurrentAnim == null) continue;
                    anim.SetElapsedTime(Mathf.Min(sample.Elapsed, anim.CurrentAnim.totalTime));
                    anim.UpdateAnim(0f);
                }
            }
            ApplyMaterials(world, slice, view.Materials);
            return moved;
        }

        private static PrimaryElement LooseElement(Pickupable pickup, WorldContainer world, int slice, out int cell)
        {
            cell = Grid.InvalidCell;
            if (pickup == null || pickup.objectLayerListItem == null) return null;
            cell = pickup.cachedCell;
            if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world.id) return null;
            int x, y;
            Grid.CellToXY(cell, out x, out y);
            if (WorldProtocol.MaterialSlice(x - world.WorldOffset.x) != slice) return null;
            var primary = pickup.GetComponent<PrimaryElement>();
            var prefab = pickup.GetComponent<KPrefabID>();
            return primary != null && primary.Element != null && primary.Element.IsSolid && primary.Mass > 0f &&
                prefab != null && prefab.PrefabTag == primary.Element.tag ? primary : null;
        }

        private static void ApplyMaterials(WorldContainer world, int slice, WorldChange[] materials)
        {
            var desired = new Dictionary<MaterialKey, WorldChange>();
            var preserve = new HashSet<MaterialKey>();
            foreach (var stack in materials)
            {
                int x = stack.Target.X;
                int y = stack.Target.Y;
                if (x < 0 || y < 0 || x >= world.WorldSize.x || y >= world.WorldSize.y || WorldProtocol.MaterialSlice(x)!=slice){
                    NativeMod.ViewRepair382("legacy material coordinates");continue;
                }
                int cell = Grid.XYToCell(world.WorldOffset.x + x, world.WorldOffset.y + y);
                var material = ElementLoader.FindElementByHash((SimHashes)stack.Element);
                if (Grid.WorldIdx[cell] != world.id || material == null || !material.IsSolid)
                    {NativeMod.ViewRepair382("legacy material");continue;}
                var key = new MaterialKey(cell, stack.Element);
                if (desired.ContainsKey(key)){NativeMod.ViewRepair382("legacy duplicate");continue;}
                if(!(stack.Mass>0 && stack.Mass<=float.MaxValue)){preserve.Add(key);NativeMod.ViewRepair382("legacy mass");continue;}
                NativeMod.ViewGerms382(ref stack.Disease,ref stack.DiseaseCount);
                desired.Add(key, stack);
            }

            var groups = new Dictionary<MaterialKey, List<PrimaryElement>>();
            foreach (var pickup in Components.Pickupables.Items)
            {
                int cell;
                var primary = LooseElement(pickup, world, slice, out cell);
                if (primary == null) continue;
                var key = new MaterialKey(cell, (int)primary.ElementID);
                List<PrimaryElement> group;
                if (!groups.TryGetValue(key, out group))
                {
                    group = new List<PrimaryElement>();
                    groups.Add(key, group);
                }
                group.Add(primary);
            }

            foreach (var group in groups)
            {
                WorldChange wanted;
                if (desired.TryGetValue(group.Key, out wanted))
                {
                    float mass = 0f;
                    foreach (var primary in group.Value) mass += primary.Mass;
                    if (Mathf.Abs(mass - wanted.Mass) < 0.001f)
                    {
                        desired.Remove(group.Key);
                        continue;
                    }
                }
                if(!desired.ContainsKey(group.Key) && preserve.Contains(group.Key))continue;
                foreach (var primary in group.Value) Util.KDestroyGameObject(primary.gameObject);
            }
            foreach (var entry in desired)
            {
                var stack = entry.Value;
                var material = ElementLoader.FindElementByHash((SimHashes)stack.Element);
                material.substance.SpawnResource(Grid.CellToPosCCC(entry.Key.Cell, Grid.SceneLayer.Ore), stack.Mass,
                    Heat381.Resolve(stack.Temperature,material,"loose"), stack.Disease, stack.DiseaseCount, true);
            }
        }

        private struct MaterialKey : IEquatable<MaterialKey>
        {
            internal readonly int Cell;
            private readonly int element;

            internal MaterialKey(int cell, int element) { Cell = cell; this.element = element; }
            public bool Equals(MaterialKey other) { return Cell == other.Cell && element == other.element; }
            public override bool Equals(object obj) { return obj is MaterialKey && Equals((MaterialKey)obj); }
            public override int GetHashCode() { return unchecked(Cell * 397 ^ element); }
        }
    }
}
