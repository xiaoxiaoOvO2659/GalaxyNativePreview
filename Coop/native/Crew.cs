using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using KSerialization;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // The initial save may have no stored astronaut. Resolve that schema
        // from the installed game only. Never load a peer's type directory.
        [ThreadStatic] private static bool readingCrew;
        [HarmonyPatch(typeof(KSerialization.Manager),"GetDeserializationTemplate",new Type[]{typeof(Type)})]
        private static class LocalCrewSchema
        {
            private static readonly Dictionary<Type,KSerialization.DeserializationTemplate> cache=new Dictionary<Type,KSerialization.DeserializationTemplate>();
            private static bool Prefix(Type __0,ref KSerialization.DeserializationTemplate __result)
            {
                if(!readingCrew)return true;
                if(!cache.TryGetValue(__0,out __result)){
                    using(var stream=new MemoryStream())
                    using(var writer=new BinaryWriter(stream)){
                        KSerialization.Manager.GetSerializationTemplate(__0).SerializeTemplate(writer);
                        __result=new KSerialization.DeserializationTemplate(__0.GetKTypeString(),new FastReader(stream.ToArray()));
                        cache.Add(__0,__result);
                    }
                }
                return false;
            }
        }

        private sealed class CrewReader:BinaryReader,IReader
        {
            private readonly byte[] data;
            internal CrewReader(byte[] bytes):base(new MemoryStream(bytes,false)){data=bytes;}
            public int Position {get{return checked((int)BaseStream.Position);}}
            public bool IsFinished {get{return Position==data.Length;}}
            private void Check(int n){if(n<0 || n>data.Length-Position)throw new InvalidDataException("乘员数据截断");}
            public override byte[] ReadBytes(int n){Check(n);return base.ReadBytes(n);}
            public override char[] ReadChars(int n){Check(n);return base.ReadChars(n);}
            public void SkipBytes(int n){Check(n);BaseStream.Position+=n;}
            public byte[] RawBytes(){return data;}
            public string ReadKleiString(){int n=ReadInt32();return n<0?null:System.Text.Encoding.UTF8.GetString(ReadBytes(n));}
        }

        // Keep a local landing in the vanilla save. It does not advance the bilateral
        // freight head until a successful handshake and the ownership checkpoint.
        private static bool PendingColony(SubscribedPlanet m,int id){
            return m!=null && m.OfflineClaims!=null && Array.IndexOf(m.OfflineClaims,id)>=0;
        }
        private static bool FreeColony(SubscribedPlanet m,int id){
            if(m==null || !m.Crewless || id<0 || id>=255 || (Reserved387(m,id) && (m.FourHomes==null || four==null || four.Enrolling110(id))) || id==m.Planet || (m.FourHomes!=null && m.FourHomes.Contains(id)) ||
                id==ClusterManager.Instance.GetStartWorld().id || Reassigned(m,id) || PeerPlanet(m,id) ||
                (m.Claims!=null && m.Claims.Contains(id)) || (m.Grants!=null && m.Grants.Contains(id)) ||
                (m.ReceivedByWorld!=null && m.ReceivedByWorld.ContainsKey(id)))return false;
            var w=ClusterManager.Instance.GetWorld(id);
            return w!=null && !w.IsModuleInterior;
        }
        private static bool CanDropOffline(Clustercraft ship,int id){
            if(!OfflineTrip(ship,false))return false;
            var body=ship.GetStableOrbitAsteroid();
            return body!=null && body.GetComponent<WorldContainer>().id==id &&
                (LocalScene(id) || FourCanSend(id) || FreeColony(SkyMarker(),id));
        }
        private static bool TakeOfflineColony(int id){
            var m=SkyMarker();
            if(!OfflineGuest() || committing!=null || ClosingRoom || !FreeColony(m,id))return false;
            if(PendingColony(m,id))return true;
            if(!ConfirmColony(id))return false;
            m.ApprovedWorld=-1;
            var list=m.OfflineClaims??new int[0];
            if(list.Length+(m.Claims==null?0:m.Claims.Length)>=64){Show("离线归属列表已满，请重连");return false;}
            m.OfflineClaims=list.Concat(new[]{id}).ToArray();
            ClusterManager.Instance.GetWorld(id).SetDiscovered(true);
            Show("已占领 W"+id+"，可在本地经营，重连后同步");
            Debug.Log("[Galaxy Colony] offline landing W"+id);
            return true;
        }

        [HarmonyPatch(typeof(CargoLander.StatesInstance),"ResetAnimPosition")]
        private static class QueuePioneer
        {
            private static void Postfix(CargoLander.StatesInstance __instance)
            {
                var obj=__instance.gameObject;
                var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                var transit=obj.GetComponent<TransitOrigin>();
                if(transit!=null && marker!=null && marker.Crewless)transit.Descending=true;
                var lane=FreightFor(obj.GetMyWorldId());
                if(lane!=null && marker!=null && marker.Crewless && lane.PeerDestination(obj.GetMyWorldId()) &&
                    IsDropLander(obj)){
                    Debug.Log("[Galaxy Crew] queued landing W"+obj.GetMyWorldId());
                    lane.AtBoundary(obj);
                }
            }
        }
        [HarmonyPatch(typeof(CargoLander.StatesInstance),"LandingUpdate")]
        private static class PioneerBoundary
        {
            private static bool Prefix(CargoLander.StatesInstance __instance)
            {
                var obj=__instance.gameObject;
                if(!IsDropLander(obj))return true;
                var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(marker==null || !marker.Crewless)return true;
                if(committing!=null && !committing.MayDescend(obj))return false;
                int world=obj.GetMyWorldId();
                if((world==ClusterManager.Instance.GetStartWorld().id && !ReadOnlyWorld(world)) || (pair!=null && pair.LocalPlanet(world)))return pair==null || pair.MayDescend(obj);
                var lane=FreightFor(world);
                if(FourSave && ReadOnlyWorld(world)){if(lane!=null)lane.AtBoundary(obj);return false;}
                if(OfflineGuest())return LocalScene(world) || TakeOfflineColony(world);
                if(pair.PeerDestination(world)){
                    lane.AtBoundary(obj);
                    return false;
                }
                return pair.ClaimPioneer(obj,world);
            }
        }
        private sealed partial class PairRoom
        {
            internal bool MayDescend(GameObject pod){return pod!=arriving;}
            internal bool ClaimPioneer(GameObject pod,int world)
            {
                if(ownershipDirty || !freightReady || fault!=null || Time.realtimeSinceStartup-lastContact>15f)return false;
                var w=ClusterManager.Instance.GetWorld(world);
                if(w==null || w.IsModuleInterior || world==RemoteWorld)return false;
                if(replica.Claims==null || !replica.Claims.Contains(world)){
                    if((replica.PeerClaims!=null && replica.PeerClaims.Contains(world)) || (replica.Grants!=null && replica.Grants.Contains(world))){
                        Show("该星球已有其他所有者，暂停降落");return false;
                    }
                    if(!binding.Host){if(!contested.Contains(world))requestedClaims.Add(world);return false;}
                    var registry=new Dictionary<int,Guid>{{LocalWorld,binding.Local},{RemoteWorld,binding.Peer}};
                    var flight=new CrewedFlight(Guid.NewGuid(),CrewedFlight.Vehicle.AstronautPod,binding.Local);
                    flight.CommitLanding(registry,world,binding.Local);
                    replica.Claims=(replica.Claims??new int[0]).Concat(new[]{world}).ToArray();
                    MarkOwnershipDirty();
                    w.SetDiscovered(true);
                    Show("正在保存 W"+world+" 归属");return false;
                }
                return true;
            }
            // Publish an opaque, dormant cabin using the same scene codec as
            // asteroids. Only a matching committed arrival may activate entities.
            private byte[] stagedFlights;
            private byte[] CaptureFlights()
            {
                using(var stream=new MemoryStream())
                using(var w=new BinaryWriter(stream)){
                    foreach(var ship in PublishedShips()){
                        long checkpoint=stream.Position;
                        try{
                        var interior=ship.ModuleInterface.GetInteriorWorld();
                        if(interior==null)continue;
                        w.Write(ObservationId(ship).ToByteArray());
                        w.Write(ship.Location.r);w.Write(ship.Location.q);
                        WriteCabinScene(w,interior,true);
                        WriteFootprint(w,ship,interior);
                        var roster=Components.LiveMinionIdentities.GetWorldItems(interior.id);
                        w.Write(roster.Count);
                        foreach(var m in roster){
                            w.Write(m.GetProperName());
                            w.Write(Grid.PosToCell(m));
                        }
                        if(stream.Length>SnapshotCodec.Limit/2)throw new InvalidDataException("航行中舱内快照超过容量");
                        }catch(Exception ex){
                            ViewWarning("cabin preview",ex);
                            stream.SetLength(checkpoint);stream.Position=checkpoint;
                        }
                    }
                    return stream.ToArray();
                }
            }
            private byte[] stagedCabin;
            private int[] stagedClaims;
            private void WriteCabins(BinaryWriter w)
            {
                    var claims=savedClaims??new int[0];
                    w.Write(claims.Length);
                    foreach(int id in claims)w.Write(id);
                    bool sending=durable!=null && !delivered && IsCabin(durable.Cargo);
                    w.Write(sending?durable.Cargo.Length+16:0);
                    if(sending){w.Write(durable.Id.ToByteArray());w.Write(durable.Cargo);}
                    var flights=CaptureFlights();
                    w.Write(flights.Length);w.Write(flights);
            }
            private byte[] ReadCabins(byte[] bytes)
            {
                using(var r=new CrewReader(bytes)){
                    var n=r.ReadInt32();
                    if(n<0 || n>255)throw new InvalidDataException("星球归属发布源错误");
                    var claims=new HashSet<int>();
                    for(int i=0;i<n;i++){
                        int id=r.ReadInt32();
                        var world=ClusterManager.Instance.GetWorld(id);
                        if(id==LocalWorld || id==RemoteWorld || world==null || world.IsModuleInterior || !claims.Add(id) || (savedClaims!=null && savedClaims.Contains(id)) || PendingColony(replica,id) ||
                            (binding.Host ? savedGrants==null || !savedGrants.Contains(id) : knownGrants.Contains(id)))
                            throw new InvalidDataException("星球归属冲突");
                    }
                    if(replica.PeerClaims!=null && replica.PeerClaims.Any(c=>!claims.Contains(c)))
                        throw new InvalidDataException("星球归属回退");
                    stagedClaims=claims.ToArray();
                    n=r.ReadInt32();
                    if(n<0 || n>CabinLimit)throw new InvalidDataException("乘员发布长度异常");
                    stagedCabin=n==0?null:r.ReadBytes(n);
                    if(n!=0){
                        var frame=stagedCabin.Skip(16).ToArray();
                        if(!IsCabin(frame))throw new InvalidDataException("未知载人舱");
                        CheckManifest(frame,true);
                    }
                    int length=r.ReadInt32();
                    if(length<0 || length>SnapshotCodec.Limit/2)throw new InvalidDataException("航行快照长度错误");
                    stagedFlights=r.ReadBytes(length);
                    return r.ReadBytes(bytes.Length-r.Position);
                }
            }
            private static byte[] Ticket(byte[] cargo)
            {
                return BitConverter.GetBytes(PioneerCode).Concat(HashPlanet(cargo)).ToArray();
            }
            private static bool IsTicket(byte[] bytes){return bytes.Length==36 && BitConverter.ToInt32(bytes,0)==PioneerCode;}
            private const int PioneerCode=-21501;
            private static bool IsPioneer(byte[] frame){return frame.Length>=12 && BitConverter.ToInt32(frame,8)==PioneerCode;}
            private static void ValidateTransfer(byte[] frame,int source,int target)
            {
                if(!IsCabin(frame)){DecodeCargo(frame,source,target);return;}
                if(frame.Length<32 || frame.Length>CabinLimit-16 || source==target ||
                    BitConverter.ToInt32(frame,0)!=source || BitConverter.ToInt32(frame,4)!=target)
                    throw new InvalidDataException("载人舱交割星球或长度错误");
                int cell=BitConverter.ToInt32(frame,12);
                if(!Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=target)throw new InvalidDataException("载人舱落点不属于接收星球");
            }
            // Legacy manual transfers hold all inventory in their own Carry record.
            private static byte[] PersonBytes(StoredMinionIdentity identity,bool includeBody=false)
            {
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    var proxy=identity.assignableProxy;
                    var assigned=identity.assignedItems;
                    var equipped=identity.equippedItems;
                    try{
                        identity.assignableProxy=new Ref<MinionAssignablesProxy>();
                        identity.assignedItems=null;identity.equippedItems=null;
                        KSerialization.Serializer.SerializeTypeless(identity,w);
                        if(includeBody && identity.model==BionicMinionConfig.MODEL)WriteDetail(w,CaptureBionic(identity));
                    }finally{identity.assignableProxy=proxy;identity.assignedItems=assigned;identity.equippedItems=equipped;}
                    return s.ToArray();
                }
            }
            private static GameObject ReadPerson(CrewReader r,bool includeBody=false)
            {
                    var stored=Util.KInstantiate(SaveLoader.Instance.saveManager.GetPrefab(StoredMinionConfig.ID),Vector3.zero);
                    stored.SetActive(true);
                    var id=stored.GetComponent<StoredMinionIdentity>();
                    try{
                        readingCrew=true;
                        try{
                            if(!KSerialization.Deserializer.DeserializeTypeless(id,r) ||
                                string.IsNullOrEmpty(id.storedName))throw new InvalidDataException("无法恢复太空员");
                        }finally{readingCrew=false;}
                        id.assignableProxy=new Ref<MinionAssignablesProxy>();
                        id.assignedItems=null;id.equippedItems=null;
                        if(includeBody && id.model==BionicMinionConfig.MODEL)RestoreBionic(id,ReadDetail<BionicState>(r));
                        if(!r.IsFinished)throw new InvalidDataException("未知乘员附加数据");
                        id.ValidateProxy();
                        return stored;
                    }catch{try{EmptyBody(id);}finally{Util.KDestroyGameObject(stored);}throw;}
            }
            private static byte[] PackPioneer(GameObject pod,int source,int target)
            {
                var box=pod.GetComponent<MinionStorage>();
                var identity=box.GetStoredMinionInfo().Single().serializedMinion.Get().GetComponent<StoredMinionIdentity>();
                if(identity.equippedItems!=null && identity.equippedItems.Count!=0)
                    throw new InvalidDataException("请卸下穿戴装备后再派遣太空员");
                var primary=pod.GetComponent<PrimaryElement>();
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(source);w.Write(target);w.Write(PioneerCode);w.Write(Grid.PosToCell(pod));
                    w.Write(Heat381.Read(primary));w.Write(primary.DiseaseIdx);w.Write(primary.DiseaseCount);
                    w.Write(PersonBytes(identity,true));
                    var bytes=s.ToArray();
                    ValidateTransfer(bytes,source,target);
                    return bytes;
                }
            }
            private GameObject RestorePioneer(byte[] frame)
            {
                CheckManifest(frame,true);
                using(var r=new CrewReader(frame)){
                    r.SkipBytes(12);
                    int cell=r.ReadInt32();
                    var temp=r.ReadSingle();byte disease=r.ReadByte();int germs=r.ReadInt32();
                    CleanGerms382(ref disease,ref germs);
                    var stored=ReadPerson(r,true);
                    var id=stored.GetComponent<StoredMinionIdentity>();
                    GameObject pod=null;
                    try{
                        pod=Util.KInstantiate(Assets.GetPrefab(PioneerLanderConfig.ID),Grid.CellToPosCBC(cell,Grid.SceneLayer.Building));
                        var e=pod.GetComponent<PrimaryElement>();
                        e.Temperature=Heat381.Restore(temp,e,"lander");
                        if(germs>0)e.AddDisease(disease,germs,"Pioneer");
                        pod.GetComponent<MinionStorage>().SetStoredMinionInfo(new List<MinionStorage.Info>{
                            new MinionStorage.Info(id.storedName,new Ref<KPrefabID>(stored.GetComponent<KPrefabID>()))});
                        pod.SetActive(true);
                        var sm=pod.GetSMI<CargoLander.StatesInstance>();
                        sm.StartSM();sm.OnJettisoned();sm.GoTo(sm.sm.landing);
                        Debug.Log("[Galaxy Crew] restored pioneer "+id.storedName+" W"+pod.GetMyWorldId());
                        return pod;
                    }catch{
                        if(pod!=null)Util.KDestroyGameObject(pod);
                        Util.KDestroyGameObject(stored);
                        throw;
                    }
                }
            }
        }
    }
}
