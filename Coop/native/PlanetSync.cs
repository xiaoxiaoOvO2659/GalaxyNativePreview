using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    [KSerialization.SerializationConfig(KSerialization.MemberSerialization.OptIn)]
    public sealed class SubscribedPlanet : KMonoBehaviour, ISaveLoadable
    {
        [KSerialization.Serialize] public string SaveBranch;
        [KSerialization.Serialize] public string FourId,FourKeys,FourHistory,FourGeneration;
        [KSerialization.Serialize] public int[] FourRulers;
        [KSerialization.Serialize] public string[] FourClosed;
        [KSerialization.Serialize] public int FourSeat;
        // Diagnostic only. Never reconstruct cargo or issue a receipt from this index.
        [KSerialization.Serialize] public Dictionary<string,int[]> OutletBatches142;
        [KSerialization.Serialize] public int InitialPopulation;
        [KSerialization.Serialize] public int[] FourHomes;
        [KSerialization.Serialize] public byte OriginalMask130;
        [KSerialization.Serialize] public int[] SeatPacks132;
        [KSerialization.Serialize] public int[] ReserveIds;
        [KSerialization.Serialize] public int[] ReserveHistory110;
        [KSerialization.Serialize] public Dictionary<int,int> Yield110;
        [KSerialization.Serialize] public int RosterBase389;
        // Zero-based vanilla day at enrollment. Local to this seat, never a shared clock.
        [KSerialization.Serialize] public int CycleBase113;
        [KSerialization.Serialize] public bool ReserveChoosing;
        [KSerialization.Serialize] public string Enrollment390;
        [KSerialization.Serialize] public int[] ReservePairs;
        // Only a confirmed vanilla roster survives while the host acknowledges this seat.
        internal MinionStartingStats[] SelectedCrew113;
        // Fixed world IDs, never seat numbers. Null means pre-pairing/converted map.
        [KSerialization.Serialize] public int[] FourWarpPairs;
        [KSerialization.Serialize] public Dictionary<int,int> FourOwners=new Dictionary<int,int>();
        // Only the host issues these. Each seat persists the last decision it actually applied.
        [KSerialization.Serialize] public Dictionary<int,string> Takeovers114;
        [KSerialization.Serialize] public Dictionary<int,byte[]> ReplicaStamps115;
        [KSerialization.Serialize] public Dictionary<int,byte[]> PreviewRows136;
        [KSerialization.Serialize] public Dictionary<int,byte[]> TakeoverCache115;
        [KSerialization.Serialize] public string[] FourSeen;
        [KSerialization.Serialize] public Dictionary<int,string> CrewTransfers=new Dictionary<int,string>();
        [KSerialization.Serialize] public string[] FourNames;
        [KSerialization.Serialize] public Dictionary<string,string> RocketIssues124;
        [KSerialization.Serialize] public Dictionary<string,byte[]> DeferredGoods=new Dictionary<string,byte[]>();
        [KSerialization.Serialize] public Dictionary<int,byte[]> FourBooks=new Dictionary<int,byte[]>();
        // A different lane may save while this journal is waiting for the filesystem.
        [KSerialization.Serialize] public string[] ParkedBooks370;
        internal int ExcludedFrames;
        internal bool ImpactPlaying;
        internal int StoryPlaying;
        [KSerialization.Serialize] public int FilmLocal;
        [KSerialization.Serialize] public bool IndividualAchievements;
        [KSerialization.Serialize] public List<string> SharedAchievements=new List<string>();
        internal int TeamRevision;
        [KSerialization.Serialize] public int FilmSent;
        [KSerialization.Serialize] public int FilmReceived;
        [KSerialization.Serialize] public int FilmHandled;
        internal object ActiveVentSequence;
        internal int ActiveVentWorld;
        [KSerialization.Serialize] public Dictionary<int,int> LocalStories=new Dictionary<int,int>();
        [KSerialization.Serialize] public Dictionary<int,int> OfferedStories=new Dictionary<int,int>();
        [KSerialization.Serialize] public Dictionary<int,int> PublicStories=new Dictionary<int,int>();
        [KSerialization.Serialize] public Dictionary<int,int> PublishedByWorld=new Dictionary<int,int>();
        [KSerialization.Serialize] public Dictionary<int,int> ReceivedByWorld=new Dictionary<int,int>();
        [KSerialization.Serialize] public Dictionary<int,int> RootsByWorld=new Dictionary<int,int>();
        [KSerialization.Serialize] public Dictionary<int,byte[]> Snapshots=new Dictionary<int,byte[]>();
        [KSerialization.Serialize] public byte[] Freight;
        [KSerialization.Serialize] public byte[] Mining;
        [KSerialization.Serialize] public byte[] PendingMine;
        [KSerialization.Serialize] public long MineSaved;
        [KSerialization.Serialize] public long MineAnchor;
        [KSerialization.Serialize] public List<long> MineWindows=new List<long>();
        [KSerialization.Serialize] public Dictionary<int,float> MineDebt=new Dictionary<int,float>();
        [KSerialization.Serialize] public Dictionary<int,float> HostDug=new Dictionary<int,float>();
        internal long MineTick;
        [KSerialization.Serialize] public byte[] OfflineOre;
        [KSerialization.Serialize] public byte[] HeldPickup;
        [KSerialization.Serialize] public bool PickupFrozen;
        [KSerialization.Serialize] public float HeldKg;
        [KSerialization.Serialize] public int HeldRelics;
        internal string PickupNotice;
        internal float PickupUntil;
        [KSerialization.Serialize] public byte[] Sky;
        [KSerialization.Serialize] public byte[] SkyPending;
        [KSerialization.Serialize] public Dictionary<int,byte[]> FourPending=new Dictionary<int,byte[]>();
        [KSerialization.Serialize] public string ImpactId;
        [KSerialization.Serialize] public int ImpactWorld=-1;
        [KSerialization.Serialize] public int ImpactResult;
        [KSerialization.Serialize] public bool ImpactComplete;
        // Retained across offline saves until the owner's result enters the durable sky queue.
        [KSerialization.Serialize] public bool ImpactReport112;
        [KSerialization.Serialize] public bool LegacyImpactHost112;
        [KSerialization.Serialize] public int ImpactR,ImpactQ;
        [KSerialization.Serialize] public string TearRequest;
        [KSerialization.Serialize] public string TearOpened;
        [KSerialization.Serialize] public string LocalPassage;
        [KSerialization.Serialize] public string PeerPassage;
        [KSerialization.Serialize] public bool TearVictory;
        [KSerialization.Serialize] public byte[] OutgoingTech;
        [KSerialization.Serialize] public byte[] ReturnTech;
        [KSerialization.Serialize] public int[] Claims;
        [KSerialization.Serialize] public int[] OfflineClaims;
        [KSerialization.Serialize] public int SplitRoster,SplitHome,SplitFlightOwner;
        [KSerialization.Serialize] public int PrintScale;
        // False is the legacy rule, including saves made before the option existed.
        [KSerialization.Serialize] public bool StandardPrinting;
        internal float[] NativePrintTimes;
        internal bool PrintConfigured;
        [KSerialization.Serialize] public int[] Relinquished;
        [KSerialization.Serialize] public Dictionary<int,string> ColonyBackups=new Dictionary<int,string>();
        internal int ApprovedWorld=-1,DeclinedWorld=-1;
        internal float RetryColony;
        [KSerialization.Serialize] public byte[] Cabin;
        [KSerialization.Serialize] public byte[] Flights;
        [KSerialization.Serialize] public int[] PeerClaims;
        [KSerialization.Serialize] public int[] Grants;
        [KSerialization.Serialize] public int[] Flipped;
        [KSerialization.Serialize] public string Authority,PreviousAuthority,Assignment;
        [KSerialization.Serialize] public byte[] Handoff;
        [KSerialization.Serialize] public Dictionary<int,byte[]> OwnerBuildings=new Dictionary<int,byte[]>();
        [KSerialization.Serialize] public string ClosedTransfer;
        [KSerialization.Serialize] public bool Crewless;
        [KSerialization.Serialize] public bool MapGuest;
        [KSerialization.Serialize] public int Published;
        [KSerialization.Serialize] public int Roots;
        [KSerialization.Serialize] public int Received;
        [KSerialization.Serialize] public byte[] Latest;
        [KSerialization.Serialize] public string Peer;
        [KSerialization.Serialize] public int Planet;
    }

    public sealed partial class NativeMod
    {
        [HarmonyPatch(typeof(SaveGame), "OnPrefabInit")]
        private static class AttachReplica
        {
            private static void Postfix(SaveGame __instance) { __instance.gameObject.AddOrGet<SubscribedPlanet>(); }
        }

        // Game.UnsafeSim200ms selects discovered world rectangles. Keep discovery, camera
        // and visibility intact, and change only the list passed to the native simulation.
        [HarmonyPatch(typeof(SimMessages), "NewGameFrame")]
        private static class ExcludeSubscribedRegion
        {
            private static bool Matches(Game.SimActiveRegion region, WorldContainer world)
            {
                var p = world.WorldOffset;
                var end = p + world.WorldSize;
                return region.region.first.x == p.x && region.region.first.y == p.y &&
                    region.region.second.x == end.x && region.region.second.y == end.y;
            }

            private static void Prefix(float elapsed_seconds, ref List<Game.SimActiveRegion> activeRegions)
            {
                if (activeRegions == null || activeRegions.Count < 1 || SaveGame.Instance == null ||
                    ClusterManager.Instance == null || SaveLoader.Instance == null) return;
                var marker = SaveGame.Instance.GetComponent<SubscribedPlanet>();
                Guid peer;
                if (marker == null || !marker.Crewless || !Guid.TryParse(marker.Peer, out peer)) return;
                var home = ClusterManager.Instance.GetStartWorld();
                if (home == null || (marker.FourHomes==null && marker.Planet == home.id)) return;
                var colony = SaveLoader.Instance.GameInfo.colonyGuid;
                var link = new PairBinding { Local = colony, Peer = peer, Host = colony.ToByteArray()[14] == home.id };
                if (!link.PairedOrigin()) return;
                List<Game.SimActiveRegion> filtered=null;
                foreach(var world in ClusterManager.Instance.WorldContainers){
                    if(world==null || world.IsModuleInterior || PendingColony(marker,world.id) || (!link.IsCrewless(world.id) && !Reserved387(marker,world.id)) ||
                        Components.LiveMinionIdentities.GetWorldItems(world.id).Count!=0)continue;
                    int index=(filtered??activeRegions).FindIndex(region=>Matches(region,world));
                    if(index<0)continue;
                    if(filtered==null)filtered=new List<Game.SimActiveRegion>(activeRegions);
                    filtered.RemoveAt(index);
                }
                if(filtered==null)return;
                if(filtered.Count==0){
                    // The native sim requires at least one rectangle even while paused.
                    // Leave only the sealed boundary cell, never a playable region.
                    var edge=home.WorldOffset;
                    filtered.Add(new Game.SimActiveRegion{region=new Pair<Vector2I,Vector2I>(edge,edge+new Vector2I(1,1))});
                }
                activeRegions = filtered;
                if (elapsed_seconds > 0f) marker.ExcludedFrames++;
            }
        }

        private sealed partial class PairRoom
        {
            private SubscribedPlanet replica;
            private WorldContainer destination;
            private byte[] outgoing, incomingPlanet, digest, expectedDigest;
            private int sentBytes, receivedBytes, receivingVersion;

            private void BindReplicas()
            {
                // Split saves encode the same origin and the two physical world IDs in their colony GUIDs.
                byte[] local = binding.Local.ToByteArray(), remote = binding.Peer.ToByteArray();
                local[0] ^= (byte)(binding.Host ? 1 : 2);
                remote[0] ^= (byte)(binding.Host ? 2 : 1);
                if (!local.SequenceEqual(remote))
                {
                    if (binding.NativeHome >= 0) throw new InvalidDataException("星图来源不一致");
                    return;
                }
                binding.NativeHome = local[binding.Host ? 14 : 15];
                binding.NativePeer = local[binding.Host ? 15 : 14];
                destination = ClusterManager.Instance.GetWorld(RemoteWorld);
                if (owned.id != LocalWorld || destination == null || destination == owned ||
                    destination.IsDiscovered != binding.PairedOrigin() || destination.IsModuleInterior)
                    throw new InvalidDataException("星球归属与存档不匹配");
                replica = SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if (replica == null || replica.Received < 0 || replica.Published < 0 ||
                    (replica.Received > 0 && (replica.Peer != binding.Peer.ToString() ||
                        replica.Planet != RemoteWorld || replica.Latest == null)))
                    throw new InvalidDataException("本地订阅记录与发布者不匹配");
            }

            private static byte[] HashPlanet(byte[] bytes)
            {
                using (var sha = SHA256.Create()) return sha.ComputeHash(bytes);
            }

            private int publishingWorld,publishingVersion,receivingWorld;
            private bool receiverBusy;
            private readonly Queue<int> round=new Queue<int>();
            private static int VersionFor(Dictionary<int,int> versions,int id)
            {
                int v;
                return versions.TryGetValue(id,out v)?v:0;
            }
            private int ReceivedVersion(int id){return id==RemoteWorld?replica.Received:VersionFor(replica.ReceivedByWorld,id);}
            internal int Discovering=-1;
            private int revisionFloor;
            private byte[] PublishSlice()
            {
                if (replica == null || receiverBusy || (durable!=null && !freightReady)) return null;
                if (outgoing == null)
                {
                    if(encoding==null){
                        if(committing!=null || !Game.Instance.CanSave())return null;
                        StartCapture();
                        return null;
                    }
                    if(!encoding.IsCompleted)return null;
                    var frame=encoding.GetAwaiter().GetResult();
                    encoding=null;
                    outgoing=frame.Bytes;digest=frame.Hash;
                    snapshotRaw+=frame.Original;snapshotWire+=outgoing.Length;
                    int current=publishingWorld==LocalWorld?replica.Published:VersionFor(replica.PublishedByWorld,publishingWorld);
                    publishingVersion=checked(Math.Max(current,revisionFloor)+1);
                    if(publishingWorld==LocalWorld)replica.Published=publishingVersion;
                    else replica.PublishedByWorld[publishingWorld]=publishingVersion;
                    TrackBasis(frame);
                    sentBytes=0;
                }
                return NextSlice();
            }

            private void StartCapture()
            {
                    if(round.Count==0){
                        if(desired!=null || Time.realtimeSinceStartup<holdUntil || peerRequest==0 || (peerRequest==served && !forcePublication))return;
                        serving=peerRequest;
                        forcePublication=false;
                        if(LocalPlanet(LocalWorld))round.Enqueue(LocalWorld);
                        foreach(int id in savedClaims??new int[0])if(LocalPlanet(id))round.Enqueue(id);
                        foreach(int id in replica.Flipped??new int[0])if(LocalPlanet(id))round.Enqueue(id);
                        if(round.Count==0){
                            // A player can own a cabin and no planet. Carry the
                            // fleet and receipt header without publishing terrain.
                            publishingWorld=-56;capture.SetLength(0);
                            using(var writer=new BinaryWriter(capture,System.Text.Encoding.UTF8,true)){
                                WriteCabins(writer);headerBytes=checked((int)capture.Position);
                                writer.Write(new byte[16]);
                            }
                            encoding=PlanetDelta.Pack(capture.GetBuffer(),checked((int)capture.Length),headerBytes,null,0);
                            return;
                        }
                    }
                    publishingWorld=round.Dequeue();
                    var source=ClusterManager.Instance.GetWorld(publishingWorld);
                    if(source==null || !source.IsDiscovered || source.IsModuleInterior || !Owns(publishingWorld) ||
                        binding.IsCrewless(publishingWorld))throw new InvalidDataException("星球发布权异常 W"+publishingWorld);
                    CapturePlanet(source);
#if PARTY_LAB
                    if(publishingWorld==LocalWorld && testFrame==null)
                        testFrame=new ArraySegment<byte>(capture.GetBuffer(),headerBytes,checked((int)capture.Length-headerBytes)).ToArray();
#endif
                    Basis basis;
                    bases.TryGetValue(publishingWorld,out basis);
                    encoding=PlanetDelta.Pack(capture.GetBuffer(),checked((int)capture.Length),headerBytes,
                        basis==null?null:basis.Body,basis==null?0:basis.Version);
            }

            private byte[] NextSlice()
            {
                int size = Math.Min(PairProtocol.Slice, outgoing.Length - sentBytes);
                var bytes=new byte[48+size];
                using (var stream = new MemoryStream(bytes))
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(publishingWorld);
                    writer.Write(publishingVersion);
                    writer.Write(outgoing.Length);
                    writer.Write(sentBytes);
                    writer.Write(digest);
                    writer.Write(outgoing, sentBytes, size);
                    sentBytes += size;
                    if(sentBytes==outgoing.Length){
                        outgoing=null;
                        if(round.Count==0)served=serving;
                    }
                    return bytes;
                }
            }

            private void ReceivePublication(byte[] fragment)
            {
                if (fragment == null) return;
                if (replica == null || SceneBusy)
                    throw new InvalidDataException("未订阅该发布者");
                using (var stream = new MemoryStream(fragment, false))
                using (var reader = new BinaryReader(stream))
                {
                    int world = reader.ReadInt32(), version = reader.ReadInt32();
                    int total = reader.ReadInt32(), offset = reader.ReadInt32();
                    byte[] hash = Wire.Read(stream, 32);
                    if ((world==-56?PeerHasPlanet():world<0 || !binding.IsCrewless(world) || Owns(world)) || version <= ReceivedVersion(world) || total < (world==-56?5:16) || total > SnapshotCodec.Limit+4 ||
                        offset != receivedBytes || offset >= total || stream.Length - stream.Position != Math.Min(PairProtocol.Slice, total - offset))
                        throw new InvalidDataException("星球版本、归属或分片顺序异常 W"+world+" v"+version+" "+offset+"/"+total);
                    if (offset == 0)
                    {
                        incomingPlanet = new byte[total];
                        receivingWorld=world;
                        receivingVersion = version;
                        expectedDigest = hash;
                    }
                    if (world!=receivingWorld || version != receivingVersion || total != incomingPlanet.Length || !hash.SequenceEqual(expectedDigest))
                        throw new InvalidDataException("星球快照中途改变");
                    int size = (int)(stream.Length - stream.Position);
                    Buffer.BlockCopy(fragment, (int)stream.Position, incomingPlanet, offset, size);
                    receivedBytes += size;
                    if (receivedBytes != total) return;
                    decoding=UnpackPlanet(world,incomingPlanet,hash);
                    receivedBytes=0;incomingPlanet=null;
                }
            }

            private void FinishDecode()
            {
                    if(decoding==null || !decoding.IsCompleted || committing!=null || !Game.Instance.CanSave())return;
                    int world=receivingWorld,version=receivingVersion;
                    var planet=ReadCabins(decoding.GetAwaiter().GetResult());
                    decoding=null;
                    if(world==-56){
                        if(planet.Length!=16 || planet.Any(b=>b!=0))throw new InvalidDataException("无星球订阅含未知数据");
                        replica.Cabin=stagedCabin;replica.Flights=stagedFlights;deckTime=Time.realtimeSinceStartup;
                        replica.PeerClaims=stagedClaims;replica.ReceivedByWorld[world]=version;return;
                    }
                    destination=ClusterManager.Instance.GetWorld(world);
                    if(destination==null || destination.IsModuleInterior || Owns(world) ||
                        Components.LiveMinionIdentities.GetWorldItems(world).Count!=0)
                        throw new InvalidDataException("无法覆盖订阅星球 W"+world);
                    if(world!=RemoteWorld && !destination.IsDiscovered && ChartVisible(destination)){
                        Discovering=world;
                        try{destination.SetDiscovered(true);}finally{Discovering=-1;}
                        RefreshSubscriptions();
                    }
                    int roots = ApplyPlanet(destination, planet);
                    stagedBytes = planet;
                    stagedVersion = version;
                    stagedRoots = roots;
                    if (staged == null) CommitScene();
            }

            private byte[] stagedBytes;
            private int stagedVersion, stagedRoots;

            private void CommitScene()
            {
                if(move!=null && move.Importing)return;
                // An imported read-only copy is not a fresh publication.
                if(ReplicaActive115)return;
                if(fourCodec){
                    replica.RootsByWorld[destination.id]=stagedRoots;
                    replica.ReceivedByWorld[destination.id]=stagedVersion;
                    if(appliedLayers115!=0){
                        try{four.RememberView115(destination.id,fourSource,appliedLayers115,fourHistory115,fourTime115);}
                        catch(Exception ex){ViewWarning("view history W"+destination.id,ex);}
                        appliedLayers115=0;
                    }
                    ShowCommittedWorld(replica,destination,fourSource);
                    if(fourQueue.Count==0 && four.rejectedViews.Count==0)replica.FourSeen[fourSource]=fourHead;
                    stagedBytes=null;
                    return;
                }
                replica.Cabin=stagedCabin;
                replica.Flights=stagedFlights;
                deckTime=Time.realtimeSinceStartup;
                replica.PeerClaims=stagedClaims;
                int id=destination.id;
                if(id==RemoteWorld){
                    replica.Roots=stagedRoots;replica.Latest=stagedBytes;
#if PARTY_LAB
                    if(testReceived==null)testReceived=stagedBytes;
#endif
                    replica.Peer=binding.Peer.ToString();replica.Planet=RemoteWorld;
                    replica.Received=stagedVersion;
                }else{
                    replica.RootsByWorld[id]=stagedRoots;
                    replica.Snapshots[id]=stagedBytes;
                    replica.ReceivedByWorld[id]=stagedVersion;
                }
                stagedBytes = null;
                if (stagedVersion == 1 && CanView(id)) Show("已订阅 W" + id + " · 本地保存时写入远端副本");
            }

            private void CapturePlanet(WorldContainer world,bool transferring=false,int layers=0)
            {
                // The encoder owns this buffer until its task completes.
                var stream=ownerBuffer??capture;
                stream.SetLength(0);
                using (var writer = new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
                {
                    if(!transferring && !fourCodec)WriteCabins(writer);
                    headerBytes=checked((int)stream.Position);
                    writer.Write(0x38504E4F);
                    writer.Write(world.id);
                    writer.Write(world.WorldSize.x);
                    writer.Write(world.WorldSize.y);
                    if(layers!=0){writer.Write((byte)layers);layers=LocalLife(layers);}
                    bool fine=layers==0 || (layers&Detail)!=0;
                    if(layers==0 || (layers&3)!=0)
                    for (int y = 0; y < world.WorldSize.y; y++)
                    for (int x = 0; x < world.WorldSize.x; x++)
                    {
                        int cell = Grid.XYToCell(world.WorldOffset.x + x, world.WorldOffset.y + y);
                        bool present = Grid.IsValidCell(cell) && Grid.WorldIdx[cell] == world.id;
                        if(layers!=0 && present && (layers&(Grid.Element[cell].IsSolid?SolidLayer:Fluid))==0){
                            writer.Write((byte)2);continue;
                        }
                        writer.Write(present);
                        if (!present) continue;
                        writer.Write(Grid.Visible[cell]);
                        if(layers==0){
                            writer.Write(Grid.Spawnable[cell]);
                            writer.Write(Grid.Damage[cell]);
                        }
                        writer.Write(Grid.Foundation[cell]);
                        writer.Write((int)Grid.Element[cell].id);
                        writer.Write(Grid.Mass[cell]);
                        if(!fine)continue;
                        writer.Write(Grid.Temperature[cell]);
                        writer.Write(Grid.DiseaseIdx[cell]);
                        writer.Write(Grid.DiseaseCount[cell]);
                    }
                    if(transferring){
                        var detail=ReadScene(world,false,false,null,true);
                        long start=stream.Position;
                        writer.Write(0);
                        using(var text=new StreamWriter(stream,new System.Text.UTF8Encoding(false),16384,true))
                            new Newtonsoft.Json.JsonSerializer().Serialize(text,detail);
                        int length=checked((int)(stream.Position-start-4));
                        if(length>OwnerStream.SceneLimit)throw new InvalidDataException("交接场景超过解压保护上限");
                        stream.Position=start;writer.Write(length);stream.Position+=length;
                        WriteBuildings(writer,detail,true);
                        writer.Write(SiteMarker);
                        WriteDetail(writer,CaptureSites(world));
                        writer.Write(0);return;
                    }
                    if(captureIndex==null)captureIndex=new CaptureIndex(SaveLoader.Instance.saveManager);
                    List<SceneEntry> rows;
                    if(layers!=0 && (layers&SceneBits)==0)rows=new List<SceneEntry>();
                    else{
                        if(fourCodec && layers!=0 && !world.IsModuleInterior)captureIndex.StartRegions(auditPublication);
                        try{rows=ReadLayers(world,false,false,captureIndex,false,layers==0?Everything:layers);}
                        finally{captureIndex.EndRegions();}
                    }
                    if(layers!=0 && !world.IsModuleInterior)IncludeObjects136(world.id,layers,rows);
                    if(layers!=0 && (layers&Goods)==0)
                        for(int i=0;i<rows.Count;i++)rows[i]=rows[i].WithoutStock();
                    if(fourCodec && !world.IsModuleInterior && (layers&SiteLayers)!=0)CaptureSiteViews(world,rows,layers);
                    var sceneStart=stream.Position;
                    writer.Write(0);
                    WriteRows(writer,rows);
                    int sceneLength=checked((int)(stream.Position-sceneStart-4));
                    if(sceneLength>SceneLimit)throw new InvalidDataException("星球场景超过容量");
                    stream.Position=sceneStart;
                    writer.Write(sceneLength);stream.Position+=sceneLength;
                    // Read-only projections never restore native object archives. Handoff
                    // and the legacy two-seat codec retain their complete records.
                    if(layers!=0){writer.Write(0);return;}
                    WriteBuildings(writer,rows);
                    // Other roots without a live row retain the old opaque layout.
                    var live=new HashSet<GameObject>();
                    foreach(var row in rows)live.Add(row.Local);
                    long rootStart=stream.Position;
                    writer.Write(0);
                    int archived=0;
                    foreach(var source in captureIndex.Archive)
                    {
                        var root=source.Root;
                        if(root==null || live.Contains(source.Object))continue;
                        var building=source.Object.GetComponent<BuildingComplete>();
                        if(building!=null && ShadowDoor(source.Object,building,Grid.PosToCell(source.Object)))continue;
                        long checkpoint=stream.Position;
                        try{
                        writer.Write(source.Tag.Name);
                        var pos = stream.Position;
                        writer.Write(0);
                        root.Save(writer);
                        var end = stream.Position;
                        stream.Position = pos;
                        writer.Write(checked((int)(end - pos - 4)));
                        stream.Position = end;
                        }catch(Exception failure){
                            if(transferring)throw;
                            ViewWarning("legacy archive W"+world.id,failure);
                            stream.SetLength(checkpoint);stream.Position=checkpoint;continue;
                        }
                        archived++;
                        if (stream.Position > SnapshotCodec.Limit) throw new InvalidDataException("星球对象超过本版容量");
                    }
                    long tail=stream.Position;
                    stream.Position=rootStart;writer.Write(archived);stream.Position=tail;
                    var pending = SaveGame.Instance.worldGenSpawner.GetSpawnables()
                        .Where(s => !s.isSpawned && Grid.IsValidCell(s.cell) && Grid.WorldIdx[s.cell] == world.id)
                        .Select(s => s.spawnInfo).ToArray();
                    writer.Write(pending.Length);
                    foreach (var info in pending) KSerialization.Serializer.SerializeTypeless(info, writer);
                    KSerialization.Manager.SerializeDirectory(writer);
                    if (stream.Length > SnapshotCodec.Limit) throw new InvalidDataException("星球数据超过本版容量");
                }
            }

            private static bool BelongsTo(SaveLoadRoot root, WorldContainer world)
            {
                if(root==null)return false;
                var obj=root.gameObject;
                // The asteroid owns the local world and starmap orbital references.
                // Only publish its contents. Saving the container here also runs
                // Ref<OrbitalObject>.OnSerializing on unrelated local orbitals.
                if(obj==world.gameObject)return false;
                if(obj.GetMyWorldId()!=world.id || root.GetComponent<SaveGame>()!=null ||
                    root.GetComponent<WorldContainer>()!=null)return false;
                if (root.GetComponent<ClusterGridEntity>() != null ||
                    root.GetComponent<KPrefabID>().PrefabTag.ToString() == "StarmapHexCellInventory") return false;
                if (root.GetComponent<MinionIdentity>() != null || root.GetComponent<MinionAssignablesProxy>() != null)
                    return false;
                return true;
            }

            private struct UpdateCell
            {
                internal int Cell, DiseaseCount;
                internal SimHashes Element;
                internal float Mass, Temperature;
                internal byte Disease;
            }

            // Fixed pages avoid copying a growing list of grid updates during validation.
            private sealed class GridBatch123<T> where T:struct {
                private readonly List<T[]> pages=new List<T[]>();
                internal int Count;
                internal void Add(T value){
                    if((Count&1023)==0)pages.Add(new T[1024]);
                    pages[Count>>10][Count&1023]=value;
                    Count++;
                }
                public IEnumerator<T> GetEnumerator(){
                    for(int k=0;k<pages.Count;k++){
                        var page=pages[k];
                        int end=Math.Min(1024,Count-k*1024);
                        for(int j=0;j<end;j++)yield return page[j];
                        pages[k]=null;
                    }
                }
            }
            private int ApplyPlanet(WorldContainer world, byte[] bytes,bool transferring=false,int layers=0,RegionView regions=null)
            {
                // Handoffs and the legacy pair codec run through the same checks synchronously.
                int count=0;
                foreach(int value in PlanetSteps(world,bytes,transferring,layers,regions,null))count=value;
                return count;
            }
            private IEnumerable<int> PlanetSteps(WorldContainer world,byte[] bytes,bool transferring,int layers,RegionView regions,PreviewWork work,int offset123=0,int length123=-1)
            {
                if(!transferring && work!=null && started127.Add(world.id))
                    Debug.Log("[Galaxy View] first decode W"+world.id+" DLC="+ContentLabel+" layers="+layers);
                var changes = new GridBatch123<UpdateCell>();
                var reveals = new GridBatch123<KeyValuePair<int,byte>>();
                var spawnability=transferring?new List<KeyValuePair<int,byte>>():null;
                using (var stream = new MemoryStream(bytes,offset123,length123<0?bytes.Length:length123,false,true))
                using (var reader = new BinaryReader(stream))
                {
                    if (reader.ReadInt32() != 0x38504E4F || reader.ReadInt32() != world.id) throw new InvalidDataException("订阅星球不匹配");
                    int width = reader.ReadInt32(), height = reader.ReadInt32();
                    if (world != destination || (binding.PairedOrigin() ? !binding.IsCrewless(world.id) : world.IsDiscovered) ||
                        Components.LiveMinionIdentities.GetWorldItems(world.id).Count != 0 || width != world.WorldSize.x || height != world.WorldSize.y)
                        throw new InvalidDataException("禁止覆盖非订阅星球、有复制人的星球或尺寸不符的星球");
                    if(layers!=0 && reader.ReadByte()!=layers)throw new InvalidDataException("星球订阅图层不一致");
                    layers=LocalLife(layers);
                    bool fine=layers==0 || (layers&Detail)!=0;
                    if(layers==0 || (layers&3)!=0)
                    for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        if(work!=null && (x&31)==0 && work.Expired)yield return 0;
                        if(regions!=null && x%RegionView.Edge==0){
                            int skip=regions.Skip(x,y);
                            if(skip>0){stream.Position+=skip;x+=RegionView.Edge-1;continue;}
                        }
                        int cell = Grid.XYToCell(world.WorldOffset.x + x, world.WorldOffset.y + y);
                        byte value=reader.ReadByte();
                        if(value==2 && layers!=0)continue;
                        if(value>1)throw new InvalidDataException("无效的订阅格子");
                        bool present=value!=0;
                        if (present != (Grid.IsValidCell(cell) && Grid.WorldIdx[cell] == world.id))
                            throw new InvalidDataException("星球边界不一致");
                        if (!present) continue;
                        byte visible=reader.ReadByte(),spawnable=0;
                        if(layers==0){spawnable=reader.ReadByte();reader.ReadSingle();}
                        if(transferring && spawnable!=Grid.Spawnable[cell])spawnability.Add(new KeyValuePair<int,byte>(cell,spawnable));
                        if((fourCodec && !transferring && layers!=0 && visible!=Grid.Visible[cell]) || visible>Grid.Visible[cell])reveals.Add(new KeyValuePair<int,byte>(cell,visible));
                        bool foundation = reader.ReadBoolean();
                        var change = new UpdateCell { Cell = cell, Element = (SimHashes)reader.ReadInt32(),
                            Mass = reader.ReadSingle(), Temperature = fine?reader.ReadSingle():Grid.Temperature[cell],
                            Disease = fine?reader.ReadByte():Grid.DiseaseIdx[cell], DiseaseCount = fine?reader.ReadInt32():Grid.DiseaseCount[cell] };
                        if(!transferring && !Element127(ElementLoader.FindElementByHash(change.Element))){SkipView(change.Element.ToString());continue;}
                        if(!transferring)Cell382(ref change);
                        else CleanGerms382(ref change.Disease,ref change.DiseaseCount);
                        if (!(change.Mass >= 0 && change.Mass <= float.MaxValue) || change.DiseaseCount < 0 ||
                            ElementLoader.FindElementByHash(change.Element) == null ||
                            (change.Disease!=255 && change.Disease>=Db.Get().Diseases.resources.Count)){
                            var invalid=new InvalidDataException("星球格子数据无效");
                            if(transferring)throw invalid;
                            ViewWarning("cell W"+world.id,invalid);continue;
                        }
                        // Vacuum has no usable temperature. For a coarse view use the
                        // vanilla default for new material and never inherit old germs.
                        if(!fine && (Grid.Element[cell].id!=change.Element || (change.Mass>0 && change.Temperature<=0))){
                            change.Temperature=ElementLoader.FindElementByHash(change.Element).defaultValues.temperature;
                            change.Disease=255;change.DiseaseCount=0;
                        }
                        if(!Heat381.Valid(change.Temperature) && (change.Mass>0 || change.Temperature!=0))
                            change.Temperature=Heat381.Matter(change.Temperature,change.Element,change.Mass,Grid.Element[cell].id==change.Element?Grid.Temperature[cell]:0f);
                        if (!foundation && !Grid.Foundation[cell]){
                            examinedCells++;
                            if(Grid.Element[cell].id!=change.Element || Grid.Mass[cell]!=change.Mass ||
                               Grid.Temperature[cell]!=change.Temperature || Grid.DiseaseIdx[cell]!=change.Disease ||
                               Grid.DiseaseCount[cell]!=change.DiseaseCount)changes.Add(change);
                        }
                    }
                    int buildingCount=0;
                    List<SceneEntry> scene;
                    if(work!=null && !world.IsModuleInterior && stream.Length-stream.Position>=32768){
                        int length=reader.ReadInt32();
                        if(length<2 || length>SceneLimit || length>stream.Length-stream.Position-4)
                            throw new InvalidDataException("星球场景包长度错误");
                        var parse=UnpackPreview(bytes,checked(offset123+(int)stream.Position),length,width*height);
                        stream.Position+=length;
                        while(!parse.IsCompleted)yield return 0;
                        scene=parse.GetAwaiter().GetResult();
                        foreach(int pause in ValidateEntries(world,scene,0,0,false,n=>buildingCount=n,work))yield return pause;
                    }else scene=DecodeScene(world,reader,0,0,transferring,n=>buildingCount=n);
                    // Keep the raw archive opaque, separate from validated scene updates.
                    byte[] original;
                    int count=ReadBuildings(reader,scene,transferring,out original,buildingCount);
                    if(transferring && count==SiteMarker){
                        var sites=ReadDetail<WorldSites>(reader);
                        count=reader.ReadInt32();
                        if(count!=0 || stream.Position!=stream.Length)throw new InvalidDataException("特殊设施尾部无效");
                        StartSites(world,sites);
                        foreach(var cell in spawnability)Grid.Spawnable[cell.Key]=cell.Value;
                    }
                    if (count < 0 || count > stream.Length - stream.Position)
                        throw new InvalidDataException("星球对象包无效");
                    if(original!=null)replica.OwnerBuildings[world.id]=original;
                    if(layers!=0 && (count!=0 || stream.Position!=stream.Length || scene.Any(e=>(LayerOf(e)&layers)==0)))
                        throw new InvalidDataException("订阅图层与星球场景不符");
                    if(!transferring && fourCodec && !ReplicaActive115 && (layers&Life)!=0 && Preferences!=null){
                        int wanted=Preferences.Rule(world.id).Mask;
                        layers&=~Life|wanted;
                        if(layers==0)throw new InvalidDataException("订阅图层已变化");
                        scene.RemoveAll(e=>(LayerOf(e)&Life)!=0 && (LayerOf(e)&layers)==0);
                    }
                    if(!transferring && fourCodec && !ReplicaActive115)appliedLayers115=layers;
                    if(!transferring && fourCodec && (layers&SiteLayers)!=0)RememberSites(world,scene,layers);
                    if(replica.Crewless){
                        if(layers==0 && !transferring && !ReplicaActive115 && !world.IsModuleInterior){
                            foreach(int pause in PrepareLayers(scene,Everything,null,work,true))yield return pause;
                        }else if(layers==0)StageScene(scene);
                        else if((layers&SceneBits)!=0){
                            foreach(int pause in PrepareLayers(scene,layers,null,work,!transferring && !ReplicaActive115 && !world.IsModuleInterior))yield return pause;
                        }
                    }
                    // Update fog without invoking Grid.OnReveal and spawning a second set of objects.
                    foreach(var reveal in reveals){
                        if(work!=null && work.Pause())yield return 0;
                        Grid.Visible[reveal.Key]=reveal.Value;
                    }
                    replacedCells+=changes.Count;
                    foreach (var change in changes){
                        if(work!=null && work.Pause())yield return 0;
                        SimMessages.ReplaceElement(change.Cell, change.Element, null, change.Mass, change.Temperature,
                            change.Disease, change.DiseaseCount);
                    }
                    yield return checked(count+scene.Count);
                }
            }
        }
    }
}
