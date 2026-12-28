using System;
using System.Collections.Generic;
using System.IO;

namespace GalaxyCoop.Native
{
    // A crewed flight belongs to the player that launched it. Running the star
    // map does not imply ownership. The host serializes landing decisions.
    internal sealed class CrewedFlight
    {
        internal enum Vehicle { Rocket, AstronautPod }
        internal readonly Guid Id,Launcher;
        internal readonly Vehicle Kind;
        internal Guid Owner {get;private set;}
        internal int Destination {get;private set;}
        internal bool Landed {get;private set;}

        internal CrewedFlight(Guid id,Vehicle kind,Guid launcher)
        {
            if(id==Guid.Empty || launcher==Guid.Empty || !Enum.IsDefined(typeof(Vehicle),kind))
                throw new InvalidDataException("Invalid crewed launch");
            Id=id;Kind=kind;Owner=Launcher=launcher;Destination=-1;
        }

        internal Guid LandingOwner(IDictionary<int,Guid> planets,int destination)
        {
            if(destination<0 || (Landed && destination!=Destination))
                throw new InvalidDataException("Conflicting landing destination");
            Guid owner;
            if(!planets.TryGetValue(destination,out owner))return Launcher;
            if(owner==Guid.Empty)throw new InvalidDataException("Invalid planet owner");
            return owner;
        }

        // Invoke only from the host's serialized landing commit. A tentative
        // destination or a cancelled approach must never claim an asteroid.
        internal void CommitLanding(IDictionary<int,Guid> planets,int destination,Guid acceptedBy)
        {
            if(LandingOwner(planets,destination)!=acceptedBy || (Landed && Owner!=acceptedBy))
                throw new InvalidDataException("Landing owner changed");
            if(Landed)return;
            if(!planets.ContainsKey(destination))planets.Add(destination,Launcher);
            Owner=acceptedBy;
            Destination=destination;
            Landed=true;
        }
    }

    internal struct WorldCell
    {
        internal readonly int World;
        internal readonly int X;
        internal readonly int Y;

        internal WorldCell(int world, int x, int y) { World = world; X = x; Y = y; }
        public override string ToString() { return "W" + World + " " + X + "," + Y; }
    }

    internal sealed class WorldChange
    {
        internal WorldCell Target;
        internal WorldChangeKind Kind;
        internal WorkType Work;
        internal WorkState State;
        internal byte Priority;
        internal int Element;
        internal float Mass;
        internal float Temperature;
        internal byte Disease;
        internal int DiseaseCount;
    }

    internal enum WorldChangeKind : byte { Work = 1, Terrain, LooseMaterial }
    internal enum WorkType : byte { Dig = 1, Ladder, Tile, InsulatedTile, MeshTile, AirflowTile, StorageBin, PlasticLadder }
    internal enum WorkState : byte { Absent, Planned, Built, Deconstruct }
    internal enum WorldRequestKind : byte { Info = 1, Chunk, Poll, Dig, Build, Cancel, Deconstruct, Priority, View }

    internal sealed class WorldRequest
    {
        internal WorldRequestKind Kind;
        internal Guid Session;
        internal int Index;
        internal WorldCell Target;
        internal WorkType Work;
        internal int Material;
        internal byte Priority;
    }

    internal struct DuplicantView
    {
        internal int Id;
        internal float X;
        internal float Y;
        internal int Animation;
        internal float Elapsed;
        internal bool FlipX;
    }

    internal sealed class AsteroidView
    {
        internal DuplicantView[] People;
        internal WorldChange[] Materials;
    }

    internal static class WorldProtocol
    {
        internal const int Build = 766861;
        internal const int ChunkSize = 96 * 1024;
        internal const int MaxSave = 128 * 1024 * 1024;
        internal const int PageSize = 64;
        internal const int MaxEvents = 200000;
        internal const int Version = 5;
        internal const int MaterialSlices = 4;
        internal const int MaxViewMaterials = 3000;
        internal const int MaxViewPeople = 2048;

        internal static int MaterialSlice(int x) { return (x / 8) % MaterialSlices; }

        internal static byte[] Request(WorldRequestKind kind, Guid session, int index, WorldCell target = default(WorldCell),
            WorkType work = WorkType.Dig, int material = 0, byte priority = 5)
        {
            return Encode(writer =>
            {
                writer.Write(Version);
                writer.Write(Build);
                writer.Write((byte)kind);
                writer.Write(session.ToByteArray());
                writer.Write(index);
                if (kind == WorldRequestKind.Poll || kind == WorldRequestKind.View)
                {
                    writer.Write(target.World);
                    return;
                }
                if (kind < WorldRequestKind.Dig) return;
                WriteCell(writer, target);
                writer.Write((byte)work);
                writer.Write(material);
                writer.Write(priority);
            });
        }

        internal static WorldRequest Parse(byte[] bytes)
        {
            using (var reader = Read(bytes))
            {
                if (reader.ReadInt32() != Version || reader.ReadInt32() != Build)
                    throw new InvalidDataException("Multiplayer protocol or game build differs");
                var request = new WorldRequest { Kind = (WorldRequestKind)reader.ReadByte(),
                    Session = new Guid(Wire.Read(reader.BaseStream, 16)), Index = reader.ReadInt32() };
                if (request.Kind < WorldRequestKind.Info || request.Kind > WorldRequestKind.View)
                    throw new InvalidDataException("Unknown world request");
                if (request.Kind == WorldRequestKind.Poll || request.Kind == WorldRequestKind.View)
                    request.Target = new WorldCell(reader.ReadInt32(), 0, 0);
                else if (request.Kind >= WorldRequestKind.Dig)
                {
                    request.Target = ReadCell(reader);
                    request.Work = ReadWorkType(reader);
                    request.Material = reader.ReadInt32();
                    request.Priority = reader.ReadByte();
                    if (request.Priority < 1 || request.Priority > 9)
                        throw new InvalidDataException("Invalid work priority");
                }
                End(reader);
                return request;
            }
        }

        internal static byte[] Info(Guid session, int bytes, byte[] hash)
        {
            return Result(writer => { writer.Write(session.ToByteArray()); writer.Write(bytes); writer.Write(hash); });
        }

        internal static void ReadInfo(byte[] bytes, out Guid session, out int length, out byte[] hash)
        {
            using (var reader = ReadResult(bytes))
            {
                session = new Guid(Wire.Read(reader.BaseStream, 16));
                length = reader.ReadInt32();
                if (session == Guid.Empty || length < 16 || length > MaxSave)
                    throw new InvalidDataException("Invalid starting checkpoint size or identity");
                hash = Wire.Read(reader.BaseStream, 32);
                End(reader);
            }
        }

        internal static byte[] Chunk(int index, byte[] checkpoint)
        {
            if (index < 0 || index > (checkpoint.Length - 1) / ChunkSize)
                throw new InvalidDataException("Checkpoint chunk out of range");
            int offset = index * ChunkSize;
            return Result(writer =>
            {
                writer.Write(index);
                writer.Write(checkpoint, offset, Math.Min(ChunkSize, checkpoint.Length - offset));
            });
        }

        internal static void ReadChunk(byte[] bytes, int index, byte[] destination)
        {
            using (var reader = ReadResult(bytes))
            {
                if (index < 0 || index > (destination.Length - 1) / ChunkSize || reader.ReadInt32() != index)
                    throw new InvalidDataException("Unexpected checkpoint chunk");
                int offset = index * ChunkSize;
                int length = Math.Min(ChunkSize, destination.Length - offset);
                byte[] chunk = Wire.Read(reader.BaseStream, length);
                End(reader);
                Buffer.BlockCopy(chunk, 0, destination, offset, length);
            }
        }

        internal static byte[] Acknowledge(WorldRequest request, bool accepted)
        {
            return Result(writer =>
            {
                WriteCell(writer, request.Target);
                writer.Write((byte)request.Kind);
                writer.Write((byte)request.Work);
                writer.Write(accepted);
            });
        }

        internal static bool ReadAcknowledgement(byte[] bytes, WorldRequest order)
        {
            using (var reader = ReadResult(bytes))
            {
                var target = ReadCell(reader);
                if (target.World != order.Target.World || target.X != order.Target.X || target.Y != order.Target.Y ||
                    reader.ReadByte() != (byte)order.Kind || reader.ReadByte() != (byte)order.Work)
                    throw new InvalidDataException("Work acknowledgement does not match the order");
                bool accepted = reader.ReadBoolean();
                End(reader);
                return accepted;
            }
        }

        internal static byte[] Changes(int world, IList<WorldChange> log, int cursor, int pageSize = PageSize)
        {
            if (cursor < 0 || cursor > log.Count) throw new InvalidDataException("World change cursor is out of range");
            return Result(writer =>
            {
                writer.Write(world);
                writer.Write(cursor);
                int count = Math.Min(pageSize, log.Count - cursor);
                writer.Write(count);
                for (int i = cursor; i < cursor + count; i++)
                {
                    var change = log[i];
                    WriteCell(writer, change.Target);
                    writer.Write((byte)change.Kind);
                    if (change.Kind == WorldChangeKind.Work)
                    {
                        writer.Write((byte)change.Work);
                        writer.Write((byte)change.State);
                        writer.Write(change.Priority);
                        writer.Write(change.Element);
                        continue;
                    }
                    WriteElement(writer, change);
                }
            });
        }

        internal static WorldChange[] ReadChanges(byte[] bytes, int world, int cursor)
        {
            using (var reader = ReadResult(bytes))
            {
                if (reader.ReadInt32() != world || reader.ReadInt32() != cursor)
                    throw new InvalidDataException("World change stream is out of order or from a different asteroid");
                int count = reader.ReadInt32();
                if (count < 0 || count > PageSize) throw new InvalidDataException("Invalid world change count");
                var changes = new WorldChange[count];
                for (int i = 0; i < count; i++)
                {
                    var change = new WorldChange { Target = ReadCell(reader), Kind = (WorldChangeKind)reader.ReadByte() };
                    if (change.Target.World != world)
                        throw new InvalidDataException("World change is from a different asteroid");
                    if (change.Kind < WorldChangeKind.Work || change.Kind > WorldChangeKind.Terrain)
                        throw new InvalidDataException("Unknown world change");
                    if (change.Kind == WorldChangeKind.Work)
                    {
                        change.Work = ReadWorkType(reader);
                        change.State = (WorkState)reader.ReadByte();
                        change.Priority = reader.ReadByte();
                        change.Element = reader.ReadInt32();
                        if (change.State > WorkState.Deconstruct || change.Priority < 1 || change.Priority > 9 ||
                            (change.Work == WorkType.Dig && change.State > WorkState.Planned))
                            throw new InvalidDataException("Invalid work state");
                    }
                    else ReadElement(reader, change);
                    changes[i] = change;
                }
                End(reader);
                return changes;
            }
        }

        internal static byte[] Failure(string message)
        {
            return Encode(writer => { writer.Write(false); writer.Write(message); });
        }

        internal static byte[] View(int world, int slice, AsteroidView view)
        {
            if (view.People.Length > MaxViewPeople || view.Materials.Length > MaxViewMaterials)
                throw new InvalidDataException("Asteroid view exceeds preview limits");
            return Result(writer =>
            {
                writer.Write(world);
                writer.Write(slice);
                writer.Write(view.People.Length);
                foreach (var person in view.People)
                {
                    writer.Write(person.Id);
                    writer.Write(person.X);
                    writer.Write(person.Y);
                    writer.Write(person.Animation);
                    writer.Write(person.Elapsed);
                    writer.Write(person.FlipX);
                }
                writer.Write(view.Materials.Length);
                foreach (var material in view.Materials)
                {
                    writer.Write(material.Target.X);
                    writer.Write(material.Target.Y);
                    WriteElement(writer, material);
                }
            });
        }

        internal static AsteroidView ReadView(byte[] bytes, int world, int slice, bool previewRecovery=false)
        {
            using (var reader = ReadResult(bytes))
            {
                if (reader.ReadInt32() != world || reader.ReadInt32() != slice || slice < 0 || slice >= MaterialSlices)
                    throw new InvalidDataException("Asteroid view response does not match the request");
                int count = reader.ReadInt32();
                if (count < 0 || count > MaxViewPeople) throw new InvalidDataException("Invalid duplicant view count");
                var people = new DuplicantView[count];
                for (int index = 0; index < count; index++)
                {
                    var person = new DuplicantView { Id = reader.ReadInt32(), X = reader.ReadSingle(), Y = reader.ReadSingle(),
                        Animation = reader.ReadInt32(), Elapsed = reader.ReadSingle(), FlipX = reader.ReadBoolean() };
                    if (!previewRecovery && (person.Id < 0 || !Finite(person.X) || !Finite(person.Y) || !Finite(person.Elapsed) || person.Elapsed < 0f))
                        throw new InvalidDataException("Invalid duplicant view entry");
                    people[index] = person;
                }
                count = reader.ReadInt32();
                if (count < 0 || count > MaxViewMaterials) throw new InvalidDataException("Invalid loose material view count");
                var materials = new WorldChange[count];
                for (int i = 0; i < count; i++)
                {
                    var target = new WorldCell(world, reader.ReadInt32(), reader.ReadInt32());
                    if (!previewRecovery && (target.X < 0 || target.Y < 0 || MaterialSlice(target.X) != slice))
                        throw new InvalidDataException("Loose material lies outside the requested slice");
                    var change = new WorldChange { Kind = WorldChangeKind.LooseMaterial, Target = target };
                    ReadElement(reader, change, previewRecovery);
                    if (!previewRecovery && change.Mass == 0f) throw new InvalidDataException("Empty loose material view entry");
                    materials[i] = change;
                }
                End(reader);
                return new AsteroidView { People = people, Materials = materials };
            }
        }

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        private static void WriteElement(BinaryWriter writer, WorldChange change)
        {
            writer.Write(change.Element);
            writer.Write(change.Mass);
            writer.Write(change.Temperature);
            writer.Write(change.Disease);
            writer.Write(change.DiseaseCount);
        }

        private static void ReadElement(BinaryReader reader, WorldChange change, bool previewRecovery=false)
        {
            change.Element = reader.ReadInt32();
            change.Mass = reader.ReadSingle();
            change.Temperature = reader.ReadSingle();
            change.Disease = reader.ReadByte();
            change.DiseaseCount = reader.ReadInt32();
            if (!previewRecovery && (!Finite(change.Mass) || change.Mass < 0f || change.DiseaseCount < 0))
                throw new InvalidDataException("Invalid element values");
        }

        private static byte[] Result(Action<BinaryWriter> write)
        {
            return Encode(writer => { writer.Write(true); write(writer); });
        }

        private static byte[] Encode(Action<BinaryWriter> write)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                write(writer);
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static BinaryReader Read(byte[] bytes) { return new BinaryReader(new MemoryStream(bytes, false)); }

        private static BinaryReader ReadResult(byte[] bytes)
        {
            var reader = Read(bytes);
            try
            {
                if (!reader.ReadBoolean()) throw new InvalidDataException(reader.ReadString());
                return reader;
            }
            catch { reader.Dispose(); throw; }
        }

        private static void End(BinaryReader reader)
        {
            if (reader.BaseStream.Position != reader.BaseStream.Length)
                throw new InvalidDataException("Unexpected trailing data");
        }

        private static void WriteCell(BinaryWriter writer, WorldCell cell)
        {
            writer.Write(cell.World);
            writer.Write(cell.X);
            writer.Write(cell.Y);
        }

        private static WorldCell ReadCell(BinaryReader reader)
        {
            return new WorldCell(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        }

        private static WorkType ReadWorkType(BinaryReader reader)
        {
            var work = (WorkType)reader.ReadByte();
            if (work < WorkType.Dig || work > WorkType.PlasticLadder) throw new InvalidDataException("Unknown work type");
            return work;
        }
    }
}
