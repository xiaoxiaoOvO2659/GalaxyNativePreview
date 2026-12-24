using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        [HarmonyPatch(typeof(RailGun),"LaunchProjectile")]
        private static class RouteShot
        {
            private static bool Prefix(RailGun __instance)
            {
                var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(marker==null || !marker.Crewless){
                    if(pair==null)return true;
                    Show("仅同源双星分档可交割");
                    return false;
                }
                int from=__instance.gameObject.GetMyWorldId();
                int to=__instance.GetComponent<ClusterDestinationSelector>().GetDestinationWorld();
                if(from<0 || to<0 || from==to || !LocalScene(from)){
                    Show("发射源或目标星球无效，请重新选择目的地");return false;
                }
                if(PeerPlanet(marker,from))return false;
                if(FourSave && LocalScene(from) && LocalScene(to))return true;
                if(pair!=null && pair.LocalPlanet(from) && pair.LocalPlanet(to))return true;
                string reason="跨星发射暂停，等待目标玩家连接";
                var receiver=FreightFor(to);
                if(receiver==null || (FourSave && !receiver.TradeReady) || !receiver.CanShip(__instance,out reason)){
                    Show(reason);
                    return false;
                }
                return true;
            }
        }

        // Guest publishes at the edge of its world. Host runs the original
        // ClusterTraveler and publishes host-origin pods at the destination hex.
        private static bool ToSubscriber(GameObject pod,out bool isHost)
        {
            isHost=false;
            if(SaveGame.Instance==null || SaveLoader.Instance==null || ClusterManager.Instance==null ||
                pod==null || pod.GetComponent<KPrefabID>()==null || pod.GetComponent<KPrefabID>().PrefabTag.Name!=RailGunPayloadConfig.ID)return false;
            var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            if(!PeerPlanet(marker,pod.GetComponent<ClusterDestinationSelector>().GetDestinationWorld()))return false;
            isHost=FourSave || SaveLoader.Instance.GameInfo.colonyGuid.ToByteArray()[14]==ClusterManager.Instance.GetStartWorld().id;
            return true;
        }

        [HarmonyPatch(typeof(RailGunPayload.StatesInstance),"UpdateLaunch")]
        private static class OutboundPod
        {
            private static bool Prefix(RailGunPayload.StatesInstance __instance){
                bool hostRole;
                var pod=__instance.gameObject;
                if(pod.GetMyWorld()!=null || !ToSubscriber(pod,out hostRole) || hostRole)return true;
                if(pair!=null)pair.AtBoundary(pod);
                return false;
            }
        }

        // Validate before ONI leaves its travelling state. StartLand would
        // silently choose GetStartWorld() for an invalid cached destination.
        private static bool CheckPayloadArrival(ClusterDestinationSelector selector){
            var obj=selector.gameObject;
            var mark=obj.GetComponent<TransitOrigin>();
            if(mark==null || !SplitFlight())return true;
            var gun=obj.GetSMI<RailGunPayload.StatesInstance>();
            var life=obj.GetSMI<TravellingCargoLander.StatesInstance>();
            if(gun==null && life==null)return true;
            int to=selector.GetDestinationWorld();
            int cached=gun!=null?gun.sm.destinationWorld.Get(gun):life.sm.destinationWorld.Get(life);
            var world=ClusterManager.Instance.GetWorld(to);
            if(world==null || world.IsModuleInterior || (mark.IntendedWorld>=0 && mark.IntendedWorld!=to) ||
                (mark.RescueTarget>=0 && mark.RescueTarget!=to) ||
                (cached!=to && ClusterManager.Instance.GetWorld(cached)!=null && mark.IntendedWorld!=to && mark.RescueTarget!=to)){
                Show("在途货舱或逃生舱的目的地不一致，保留在轨，请核对存档");return false;
            }
            if(cached!=to){
                if(gun!=null)gun.sm.destinationWorld.Set(to,gun);
                else life.sm.destinationWorld.Set(to,life);
                Debug.Log("[Galaxy Route] restored payload destination W"+to);
            }
            return true;
        }
        [HarmonyPatch(typeof(ClusterDestinationSelector),"OnClusterLocationChanged")]
        private static class AtDestination
        {
            private static bool Prefix(ClusterDestinationSelector __instance,object data){
                bool hostRole;
                if(__instance.GetComponent<TransitOrigin>()!=null &&
                    ((ClusterLocationChangedEvent)data).newLocation==__instance.GetDestination() &&
                    !CheckPayloadArrival(__instance))return false;
                if(InterceptRescue(__instance,(ClusterLocationChangedEvent)data))return false;
                if(!ToSubscriber(__instance.gameObject,out hostRole) || !hostRole ||
                    ((ClusterLocationChangedEvent)data).newLocation!=__instance.GetDestination())return true;
                var lane=FreightFor(__instance.GetDestinationWorld());
                if(lane!=null)lane.AtBoundary(__instance.gameObject);
                return false;
            }
        }

        private sealed partial class PairRoom
        {
            // Stop-and-wait independently in each direction. The last outbound
            // record survives acknowledgement, so reconnect needs no extra save.
            private sealed class Ledger
            {
                internal int Sent,Received;
                internal Guid Previous,Id,Receipt;
                internal byte[] Cargo=new byte[0];
                // Local-only evidence for a lost receipt. Identical retries can be acknowledged
                // after a cold restart without spawning a second copy of the parcel.
                internal byte[] ReceiptHash;
                internal byte[] Encode(bool include){return WriteLedger(include,true);}
                internal byte[] ForPeer(bool include){return WriteLedger(include,false);}
                private byte[] WriteLedger(bool include,bool local)
                {
                    using(var s=new MemoryStream())
                    using(var w=new BinaryWriter(s)){
                        bool proof=local && ReceiptHash!=null;
                        w.Write((byte)(proof?2:1));
                        w.Write(Sent);w.Write(Previous.ToByteArray());w.Write(Id.ToByteArray());
                        w.Write(Received);w.Write(Receipt.ToByteArray());
                        if(proof)w.Write(ReceiptHash);
                        if(include)w.Write(Cargo);
                        return s.ToArray();
                    }
                }
                internal static Ledger Read(byte[] bytes)
                {
                    using(var r=new BinaryReader(new MemoryStream(bytes))){
                        int version=r.ReadByte();
                        if(version!=1 && version!=2)throw new InvalidDataException("未知交割协议");
                        var l=new Ledger{Sent=r.ReadInt32(),Previous=new Guid(r.ReadBytes(16)),Id=new Guid(r.ReadBytes(16)),
                            Received=r.ReadInt32(),Receipt=new Guid(r.ReadBytes(16))};
                        if(version==2){
                            l.ReceiptHash=r.ReadBytes(32);
                            if(l.ReceiptHash.Length!=32 || l.Received==0)throw new InvalidDataException("交割清单摘要缺失");
                        }
                        l.Cargo=r.ReadBytes(bytes.Length-checked((int)r.BaseStream.Position));
                        if(l.Sent<0 || l.Received<0 || (l.Id==Guid.Empty)!=(l.Sent==0) ||
                            (l.Previous==Guid.Empty)!=(l.Sent<=1) || (l.Receipt==Guid.Empty)!=(l.Received==0) ||
                            (l.Sent==0 && l.Cargo.Length!=0) || (l.Sent>0 && l.Id==l.Previous))
                            throw new InvalidDataException("交割记录损坏");
                        return l;
                    }
                }
            }

            private Ledger durable,writing,waiting;
            private bool freightReady,delivered;
            private float saveAfter;
            private string journal,head;
            private GameObject arriving;
            private readonly Queue<GameObject> departures=new Queue<GameObject>();
            internal void AtBoundary(GameObject pod)
            {
                var tag=pod.GetComponent<TransitOrigin>();
                if(tag!=null){
                    if(string.IsNullOrEmpty(tag.Transfer))tag.Transfer=Guid.NewGuid().ToString();
                    tag.Queued=true;
                }
                if(!departures.Contains(pod))departures.Enqueue(pod);
            }
            private static string Stamp(byte[] bytes){return BitConverter.ToString(HashPlanet(bytes)).Replace("-","");}
            private string CurrentHead()
            {
                string checkpoint;
                return ReadHead(out checkpoint);
            }
            // Only the atomically published journal selects a recovery point.
            // A newer .sav may be a partial write or an uncommitted transaction.
            private string ReadHead(out string checkpoint)
            {
                return ReadJournal(journal,out checkpoint);
            }
            internal static string ReadJournal(string journal,out string checkpoint)
            {
                checkpoint=null;
                string[] lines;
                try{lines=File.ReadAllLines(journal);}
                catch(FileNotFoundException){return "";}
                catch(DirectoryNotFoundException){return "";}
                Guid transfer;
                if((lines.Length!=3 && lines.Length!=4) || (lines.Length==4 && (lines[3].Length!=64 || lines[3].Any(c=>!Uri.IsHexDigit(c)))) ||
                   lines[0].Length!=64 ||
                   lines[0].Any(c=>!Uri.IsHexDigit(c)) || !Guid.TryParseExact(lines[2],"D",out transfer) ||
                   string.IsNullOrWhiteSpace(lines[1]) || !lines[1].EndsWith(".sav",StringComparison.OrdinalIgnoreCase) ||
                   lines[1].IndexOfAny(Path.GetInvalidPathChars())>=0)
                    throw new InvalidDataException("交割记录不完整，已停止跨星操作。请恢复与存档配套的记录 "+journal);
                checkpoint=lines[1];
                return lines[0];
            }

            private bool ownershipDirty;
            private void MarkOwnershipDirty()
            {
                ownershipDirty=true;
                committing=this;
            }
            private int[] savedClaims,savedGrants;
            private string FlightStamp(){return fourLane?LaneStamp():ComputeStamp(replica);}
            internal static string ComputeStamp(SubscribedPlanet replica)
            {
                if(replica.Freight==null)return "";
                if(replica.Relinquished==null && string.IsNullOrEmpty(replica.Authority) && replica.Sky==null && replica.Mining==null && replica.OutgoingTech==null && replica.ReturnTech==null && (replica.Claims==null || replica.Claims.Length==0) && (replica.Grants==null || replica.Grants.Length==0))
                    return Stamp(replica.Freight);
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(replica.Freight.Length);w.Write(replica.Freight);
                    foreach(var list in new[]{replica.Claims,replica.Grants}){
                        w.Write(list==null?0:list.Length);
                        if(list!=null)foreach(int world in list)w.Write(world);
                    }
                    if(replica.Relinquished!=null){
                        w.Write(-79);w.Write(replica.Relinquished.Length);
                        foreach(int id in replica.Relinquished)w.Write(id);
                    }
                    if(replica.OutgoingTech!=null || replica.ReturnTech!=null)
                        foreach(var frame in new[]{replica.OutgoingTech,replica.ReturnTech}){
                            w.Write(frame==null?0:frame.Length);
                            if(frame!=null)w.Write(frame);
                        }
                    if(replica.Mining!=null){w.Write(replica.Mining.Length);w.Write(replica.Mining);}
                    if(replica.Sky!=null){w.Write(-20);w.Write(replica.Sky.Length);w.Write(replica.Sky);}
                    if(!string.IsNullOrEmpty(replica.Authority)){
                        w.Write(-56);w.Write(replica.Authority);w.Write(replica.PreviousAuthority??"");
                        w.Write(replica.Assignment??"");
                        foreach(int id in replica.Flipped??new int[0])w.Write(id);
                        if(replica.Handoff!=null)w.Write(HashPlanet(replica.Handoff));
                        if(!string.IsNullOrEmpty(replica.ClosedTransfer))w.Write(replica.ClosedTransfer);
                    }
                    return Stamp(s.ToArray());
                }
            }
            private void BindFreight()
            {
                if(replica==null || !replica.Crewless)return;
                journal=JournalFile(binding.Local);
                savedClaims=replica.Claims;savedGrants=replica.Grants;
                head=FlightStamp();
                string checkpoint;
                probeHead=ReadHead(out checkpoint);
                if(probeHead!=head && (!historyProbe || checkpoint==null)){
                    if(checkpoint==null)throw new InvalidDataException("缺少本地交割记录，已停止跨星操作。请恢复 "+journal);
                    throw new InvalidDataException("交割存档分叉，请加载本机已确认的存档 "+Path.GetFileName(checkpoint)+
                        (File.Exists(checkpoint)?"。路径 "+checkpoint:"。文件缺失，请检查备份。记录 "+journal));
                }
                durable=replica.Freight==null?new Ledger():Ledger.Read(replica.Freight);
                savedOffer=OutgoingOffer;savedReply=ReturnOffer;
                CheckKnowledge(savedOffer,durable.Id,true);
                if(savedReply!=null && !LegacyReply(savedReply,durable.Receipt))CheckKnowledge(savedReply,durable.Receipt,true);
                if(durable.Sent>0 && replica.ClosedTransfer!=durable.Id.ToString())CheckManifest(durable.Cargo,false);
                if(durable.Sent>0 && replica.ClosedTransfer==durable.Id.ToString())delivered=true;
                BindMining();
                BindSky();
                if(!historyProbe)ResumeDepartures();
            }

            internal bool CanShip(RailGun gun,out string reason)
            {
                reason="跨星发射暂停，等待好友在线或上个货舱交割";
                if(durable==null || !freightReady || !delivered || departures.Count!=0 || writing!=null || waiting!=null ||
                    fault!=null || Time.realtimeSinceStartup-lastContact>15f || !LocalPlanet(gun.gameObject.GetMyWorldId()) ||
                    !PeerDestination(gun.GetComponent<ClusterDestinationSelector>().GetDestinationWorld()))return false;
                try{
                    if(CurrentHead()!=head)throw new InvalidDataException("本地交割记录分叉");
                    // Recompute against the local explored route before vanilla consumes
                    // the payload. A cached destination alone does not guarantee a path.
                    if(!gun.GetSMI<RailGun.StatesInstance>().IsDestinationReachable(true))
                        throw new InvalidDataException("跨星发射暂停，请先探索通往目标星球的可用航线");
                    EncodeCargo(gun.resourceStorage,false,CheckedRoute(gun.gameObject.GetMyWorldId(),
                        gun.GetComponent<ClusterDestinationSelector>().GetDestinationWorld(),false));
                    return true;
                }catch(Exception e){reason=e.Message;return false;}
            }

            // Negotiate registered loose goods without transferring executable types.
            private static bool ParcelDefinition(GameObject obj){
                if(!IsItem(obj,true) || KnownSpecial(obj))return false;
                var p=obj.GetComponent<PrimaryElement>();
                var id=obj.GetComponent<KPrefabID>();
                if(id==null || id.PrefabTag==p.Element.tag || p.MassPerUnit<=0 || !Game.IsCorrectDlcActiveForCurrentSave(id))return false;
                try{StateFields(obj,null,false,true);return true;}catch(InvalidDataException){return false;}
            }
            private static bool CatalogueEntry(GameObject obj){
                if(!KnownSpecial(obj))return ParcelDefinition(obj);
                if(obj.GetComponent<PrimaryElement>()==null)return false;
                try{StateFields(obj,null,false,true);return true;}catch(InvalidDataException){return false;}
            }
            private static ulong ItemKey(GameObject prefab){
                var p=prefab.GetComponent<PrimaryElement>();
                var key=prefab.GetComponent<KPrefabID>().PrefabTag.Name+"|"+(int)p.ElementID+"|"+
                    p.MassPerUnit.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
                var ext=StateFields(prefab,null,false,true);
                key+="|"+string.Join(",",prefab.GetComponents<Storage>().Select(pocket=>PocketKey(pocket).Length+":"+PocketKey(pocket)).ToArray())+"|"+(ext==null?"":ext.Schema);
                using(var sha=System.Security.Cryptography.SHA256.Create())
                    return BitConverter.ToUInt64(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key)),0);
            }
            private static ulong[] catalogue;
            private static object registeredPrefabs;
            private static int registryCount;
            private readonly HashSet<ulong> remoteItems=new HashSet<ulong>();
            private int catalogOffset,catalogReceived;
            private bool catalogReady;
            private void WriteCatalogue(BinaryWriter w){
                if(catalogue==null || !ReferenceEquals(registeredPrefabs,Assets.Prefabs) || registryCount!=Assets.Prefabs.Count){
                    catalogue=Assets.Prefabs.Where(x=>x!=null && CatalogueEntry(x.gameObject)).Select(x=>ItemKey(x.gameObject)).Distinct().ToArray();
                    registeredPrefabs=Assets.Prefabs;registryCount=Assets.Prefabs.Count;
                }
                if(catalogOffset>=catalogue.Length)catalogOffset=0;
                w.Write(catalogReady);
                if(peerHasCatalog){w.Write((byte)0);return;}
                int n=Math.Min(32,catalogue.Length-catalogOffset);
                w.Write((byte)(n+1));w.Write(catalogue.Length);w.Write(catalogOffset);
                for(int i=0;i<n;i++)w.Write(catalogue[catalogOffset++]);
            }
            private bool peerHasCatalog;
            private void ReadCatalogue(BinaryReader r){
                peerHasCatalog=r.ReadBoolean();
                int n=r.ReadByte()-1;if(n<0)return;
                int total=r.ReadInt32(),start=r.ReadInt32();
                if(total<0 || total>1000000 || start<0 || start>total || n>32 || n>total-start)
                    throw new InvalidDataException("物品目录分段无效");
                bool accept=!catalogReady && (start==0 || start==catalogReceived);
                if(accept && start==0){remoteItems.Clear();catalogReceived=0;}
                for(int i=0;i<n;i++){ulong key=r.ReadUInt64();if(accept)remoteItems.Add(key);}
                if(accept){catalogReceived+=n;catalogReady=catalogReceived==total;}
            }
            private void CheckNestedDefinitions(Special s){
                if(s==null)return;
                if(!s.RegisteredParcel && (!catalogReady || !remoteItems.Contains(ItemKey(Prefab(s.Tag)))))
                    throw new InvalidDataException("目标玩家尚未确认物品 "+s.Tag+"，已保留在发送端");
                if(s.Bins==null)return;
                foreach(var bin in s.Bins)foreach(var child in bin){
                    if(child.Tag!=null && child.Tag!=ElementLoader.FindElementByHash(child.Element).tag.Name &&
                        !KnownSpecial(Prefab(child.Tag)) && (!catalogReady || !remoteItems.Contains(ItemKey(Prefab(child.Tag)))))
                        throw new InvalidDataException("目标玩家尚未确认内部物品 "+child.Tag);
                    CheckNestedDefinitions(child.Extra);
                }
            }
            private void PrepareParcel(GameObject obj,StackView item){
                var prefab=Prefab(item.Tag);
                if(!fourLane || !ParcelDefinition(prefab) || !ParcelDefinition(obj))
                    throw new InvalidDataException("无法无损交割该物品，请核对扩展组件 "+item.Tag);
                if(!catalogReady || !remoteItems.Contains(ItemKey(prefab)))
                    throw new InvalidDataException(!catalogReady?"等待目标玩家同步物品目录":"目标玩家缺少匹配的物品定义 "+item.Tag+"，货物保留在发送端，请核对模组和 DLC");
                if(item.Extra==null)item.Extra=CaptureSpecial(obj,false,new HashSet<int>{obj.GetInstanceID()},0);
                item.Extra.RegisteredParcel=true;
                CheckSpecial(item);
            }
            private byte[] EncodeCargo(Storage store,bool loaded,RouteIds route)
            {
                if(store.items.Count==0 || store.items.Count>128)throw new InvalidDataException("跨星发射需要 1 至 128 组原料");
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(route.From);w.Write(route.To);w.Write(-store.items.Count);
                    var seen=new HashSet<int>();
                    foreach(var obj in store.items){
                        var item=CabinStack(obj,false,seen);
                        if(item!=null && (item.Extra==null || item.Extra.RegisteredParcel) && item.Tag!=null && new Tag(item.Tag)!=ElementLoader.FindElementByHash(item.Element).tag)
                            PrepareParcel(obj,item);
                        if(item==null || item.Extra==null){
                            if(item==null || (item.Tag!=null && new Tag(item.Tag)!=ElementLoader.FindElementByHash(item.Element).tag) ||
                                (item.Tag==null && obj.GetComponent<SubstanceChunk>()==null))
                                throw new InvalidDataException("不支持此类货物，请移出发射器");
                            ValidateStack(item);
                        }
                        if(fourLane)CheckNestedDefinitions(item.Extra);
                        w.Write((int)item.Element);w.Write(item.Mass);w.Write(item.Temp);w.Write(item.Disease);w.Write(item.Count);
                        w.Write(item.Extra==null?"":JsonConvert.SerializeObject(item.Extra,ItemFormat));
                    }
                    var bytes=s.ToArray();
                    if(bytes.Length>PairProtocol.FreightLimit-64)throw new InvalidDataException("货舱属性超过传输上限");
                    if(loaded)DecodeCargo(bytes,route.From,route.To);
                    return bytes;
                }
            }

            private static StackView[] DecodeCargo(byte[] bytes,int from,int to)
            {
                using(var r=new BinaryReader(new MemoryStream(bytes))){
                    if(r.ReadInt32()!=from || r.ReadInt32()!=to || from==to)throw new InvalidDataException("货舱星球归属错误");
                    int n=r.ReadInt32();
                    bool extended=n<0;
                    if(extended)n=checked(-n);
                    if(n<1 || n>128 || (!extended && bytes.Length!=12+n*17))throw new InvalidDataException("货舱长度错误");
                    var result=new StackView[n];
                    // Storage.Transfer subtracts units. For an egg one unit weighs two kilograms.
                    float units=0;
                    for(int i=0;i<n;i++){
                        var v=new StackView{Element=(SimHashes)r.ReadInt32(),Mass=r.ReadSingle(),Temp=r.ReadSingle(),
                            Disease=r.ReadByte(),Count=r.ReadInt32()};
                        var element=ElementLoader.FindElementByHash(v.Element);
                        if(element==null || v.Element==SimHashes.Vacuum || v.Element==SimHashes.Void)
                            throw new InvalidDataException("未知发射原料");
                        string detail=extended?r.ReadString():"";
                        if(detail.Length!=0){
                            v.Extra=JsonConvert.DeserializeObject<Special>(detail,ItemFormat);
                            if(v.Extra==null)throw new InvalidDataException("物品属性为空");
                            CheckSpecial(v);
                            if(v.Extra.RegisteredParcel)v.Tag=v.Extra.Tag;
                        }else{
                            if(element.IsSolid)v.Tag=element.tag.Name;
                            ValidateStack(v);
                        }
                        result[i]=v;
                        units+=v.Extra==null?v.Mass:v.Extra.Units;
                    }
                    if(r.BaseStream.Position!=bytes.Length || !(units>0 && units<=200.01f))throw new InvalidDataException("发射载荷超限");
                    return result;
                }
            }

            private void Dispatch(GameObject pod)
            {
                var store=pod.GetComponent<Storage>();
                try{
                    var route=Departure(pod);
                    if(writing!=null || !delivered || CurrentHead()!=head || fault!=null)throw new InvalidDataException("发射目标或交割状态变化");
                    var next=Ledger.Read(durable.Encode(true));
                    bool pioneer=pod.GetComponent<KPrefabID>().PrefabTag.Name==PioneerLanderConfig.ID;
                    var ship=pod.GetComponent<Clustercraft>();
                    var dispatch=DispatchId(pod);
                    if(dispatch==durable.Id || dispatch==durable.Receipt)throw new InvalidDataException("运输编号已使用");
                    SaveTransfer("Transit",dispatch);
                    committing=this;
                    bool occupied=pioneer;
                    bool rescue=IsRescueObject(pod);
                    next.Cargo=ship!=null?PackRocket(ship,route,out occupied):rescue?PackRescue(pod,route,out occupied):
                        pioneer?PackPioneer(pod,route.From,route.To):EncodeCargo(store,true,route);
                    OutgoingOffer=occupied?CaptureKnowledge(dispatch):null;
                    next.Sent=checked(next.Sent+1);
                    next.Previous=next.Id;
                    next.Id=dispatch;
                    Debug.Log("[Galaxy Transit] dispatch "+route+" "+next.Id);
                    BeginWrite(next);
                    delivered=false;
                    if(ship!=null){landingPads.Remove(pod);ship.GetComponent<FlightIdentity>().Retiring=true;
                        foreach(var part in ship.ModuleInterface.ClusterModules)RetireStores(part.Get().gameObject);
                        ship.DestroyCraftAndModules();return;}
                    if(rescue){RetireStores(pod);Util.KDestroyGameObject(pod);return;}
                    if(pioneer){
                        var cabin=pod.GetComponent<MinionStorage>();
                        RetireStored(cabin,cabin.GetStoredMinionInfo().Single());
                    }else{
                        // At the cross-owner boundary the payload may already be off-grid.
                        // Native OnCleanUp would then look in world -1, not its launch world.
                        foreach(var bank in pod.GetComponentsInChildren<Electrobank>(true)){
                            if(bank.gameObject.GetMyWorldId()==route.From)continue;
                            if(Components.Electrobanks.GetItems(route.From).Contains(bank))
                                Components.Electrobanks.Remove(route.From,bank);
                            var self=bank as SelfChargingElectrobank;
                            if(self!=null && Components.SelfChargingElectrobanks.GetItems(route.From).Contains(self))
                                Components.SelfChargingElectrobanks.Remove(route.From,self);
                        }
                        DrainCargo(store);
                    }
                    Util.KDestroyGameObject(pod);
                }catch(Exception e){
                    if(committing==this)throw;
                    fault="跨星发射已停止 "+e.Message;
                    Show(fault);
                }
            }

            private void BeginWrite(Ledger next)
            {
                committing=this;
                if(!fourLane)replica.Freight=next.Encode(true);
                writing=next;
                saveAfter=Time.realtimeSinceStartup+0.5f;
            }

            private byte[] SendFreight()
            {
                if(durable==null)return null;
                if(!delivered && IsCabin(durable.Cargo))return durable.ForPeer(false).Concat(Ticket(durable.Cargo)).ToArray();
                return durable.ForPeer(!delivered);
            }

            private void ReceiveFreight(PairPacket packet)
            {
                var bytes=packet.Freight;
                if(durable==null && bytes==null && packet.Offer==null && packet.Reply==null)return;
                if(durable==null || bytes==null)throw new InvalidDataException("双方交割模式不匹配");
                var other=Ledger.Read(bytes);
                bool ack=other.Received==durable.Sent && other.Receipt==durable.Id;
                if(!ack && (other.Received!=durable.Sent-1 || other.Receipt!=durable.Previous || delivered))
                    throw new InvalidDataException("交割回执分叉，已停止跨星操作");
                if(other.Sent==durable.Received){
                    if(other.Id!=durable.Receipt || waiting!=null)throw new InvalidDataException("交割编号分叉");
                    if(other.Cargo.Length!=0 && durable.ReceiptHash!=null &&
                        !HashPlanet(other.Cargo).SequenceEqual(durable.ReceiptHash))
                        throw new InvalidDataException("已签收的运输编号对应不同货物，已停止交割");
                }else{
                    if(other.Sent!=durable.Received+1 || other.Previous!=durable.Receipt || other.Cargo.Length==0 ||
                        (waiting!=null && (waiting.Id!=other.Id || !waiting.Cargo.SequenceEqual(other.Cargo))))
                        throw new InvalidDataException("交割顺序或货物内容分叉");
                    if(!IsTicket(other.Cargo))CheckManifest(other.Cargo,true);
                    if(IsDock(other.Cargo) && ReadShipment(other.Cargo).Goods.Id!=other.Id)
                        throw new InvalidDataException("对接事务编号不一致");
                }
                ReceiveKnowledge(packet,other,ack);
                if(other.Sent!=durable.Received)waiting=other;
                if(savedOffer!=null)ack=false;
                if(writing==null || writing.Sent==durable.Sent){
                    if(ack && !delivered && durable.Sent>0)Show("到站交割已保存 "+durable.Id);
                    delivered=ack;
                }
                freightReady=true;
            }
            private GameObject Land(StackView[] items,RouteIds route,bool orbital=false)
            {
                var owned=ClusterManager.Instance.GetWorld(route.To);
                int x=owned.WorldOffset.x+owned.WorldSize.x/2;
                int y=owned.WorldOffset.y+owned.WorldSize.y-4;
                int cell=Grid.XYToCell(x,y);
                var pod=Util.KInstantiate(Assets.GetPrefab(RailGunPayloadConfig.ID),Grid.CellToPosCBC(cell,Grid.SceneLayer.Front));
                try{
                    var store=pod.GetComponent<Storage>();
                    foreach(var v in items)PutCargo(store,cell,v);
                    if(Math.Abs(store.MassStored()-items.Sum(i=>i.Mass))>0.01f)throw new InvalidDataException("到站装舱失败");
                    store.SetContentsDeleteOffGrid(false);
                    pod.SetActive(true);
                    // Electrobank.OnSpawn registers by world. Unity Start would run after Travel
                    // has moved the pod off-grid, leaving these banks outside the owner's index.
                    foreach(var bank in pod.GetComponentsInChildren<Electrobank>(true))bank.Spawn();
                    var flight=pod.GetSMI<RailGunPayload.StatesInstance>();
                    flight.StartSM();
                    flight.sm.onSurface.Set(false,flight);
                    if(binding.Host && !fourLane && !orbital){
                        var source=ClusterManager.Instance.GetWorld(route.From).GetComponent<ClusterGridEntity>().Location;
                        var target=owned.GetComponent<ClusterGridEntity>().Location;
                        pod.GetComponent<TransitOrigin>().Source=route.From;
                        pod.GetComponent<TransitOrigin>().IntendedWorld=route.To;
                        // The sender validated its own explored corridor. The host may
                        // still have fog between the same two worlds. Only this incoming
                        // ballistic entity can traverse it, without surveying any cell.
                        var selector=pod.GetComponent<ClusterDestinationSelector>();
                        selector.canNavigateFogOfWar=true;
                        pod.GetComponent<ClusterTraveler>().revealsFogOfWarAsItTravels=false;
                        if(ClusterGrid.Instance.GetPath(source,target,selector)==null)
                            throw new InvalidDataException("未找到入站货舱航线，暂停交割");
                        flight.Travel(source,target);
                        Debug.Log("[Galaxy Freight] host started native cluster flight");
                        return pod;
                    }
                    flight.sm.destinationWorld.Set(route.To,flight);
                    flight.StartLand();
                    flight.GoTo(flight.sm.landing.landing);
                    return pod;
                }catch{
                    DrainCargo(pod.GetComponent<Storage>());
                    Util.KDestroyGameObject(pod);
                    throw;
                }
            }

            private void TickFreight()
            {
                if(durable==null)return;
                if(writing==null && replica!=null && (replica.ImpactPlaying || replica.StoryPlaying>0))return;
                if(writing==null && !ownershipDirty && pendingReply==null)ResolveRescue();
                if(writing==null && pendingReply!=null){
                    if(staged!=null)return;
                    if(CurrentHead()!=head)throw new InvalidDataException("科技交割存档分叉");
                    committing=this;
                    savingKnowledge=true;
                    ImportKnowledge(pendingReply);
                    OutgoingOffer=null;
                    BeginWrite(Ledger.Read(durable.Encode(true)));
                }
                if(writing==null && ownershipDirty){
                    if(staged!=null)return;
                    BeginWrite(Ledger.Read(durable.Encode(true)));
                }
                if(writing==null && waiting==null){
                    if(publicLane && (TickSky() || TickMining()))return;
                    if(!fourLane && (DispatchDock() || TickSky() || TickMining()))return;
                    if(freightReady && delivered && departures.Count!=0 && staged==null && Time.realtimeSinceStartup-lastContact<=15f){
                        var pod=departures.Peek();
                        if(pod==null)throw new InvalidDataException("待交割货舱失效，请恢复最近存档");
                        if(!CheckDeparturePad(pod))return;
                        Dispatch(pod);
                        departures.Dequeue();
                    }else if(fourLane)DispatchPipe();
                    return;
                }
                if(!binding.PairedOrigin() || replica!=SaveGame.Instance.GetComponent<SubscribedPlanet>() ||
                    !string.Equals(CurrentHead(),head,StringComparison.Ordinal))
                    throw new InvalidDataException("交割归属或存档变化，请恢复最近交割存档");
                if(writing==null){
                    if(staged!=null)return;
                    var next=Ledger.Read(durable.Encode(true));
                    next.Received=waiting.Sent;
                    next.Receipt=waiting.Id;
                    next.ReceiptHash=!fourLane && (IsTicket(waiting.Cargo) || IsDock(waiting.Cargo))?null:HashPlanet(waiting.Cargo);
                    if(IsPipe(waiting.Cargo)){
                        if(!ArrivePipe(waiting.Cargo))return;
                    }else if(IsDock(waiting.Cargo)){
                        if(!ReceiveShipment()){
                            // A full or absent bay may wait through multiple saves. Do not
                            // strand the mining grant that owns its capacity reservation.
                            if(!TickSky())TickMining();
                            return;
                        }
                    }else if(IsTicket(waiting.Cargo)){
                        if(heldPad>=0 && Time.realtimeSinceStartup<checkPadAfter)return;
                        if(IncomingCabin==null || !IncomingCabin.Take(16).SequenceEqual(waiting.Id.ToByteArray()))return;
                        var cabin=IncomingCabin.Skip(16).ToArray();
                        if(!Ticket(cabin).SequenceEqual(waiting.Cargo))throw new InvalidDataException("乘员版本与交割编号不一致");
                        if(IsPassage(cabin)){
                            if(!ArrivePortal(cabin))return;
                        }else if(IsBoard(cabin)){
                            if(!ReceiveRider(cabin)){
                                if(!TickSky())TickMining();
                                return;
                            }
                        }else{
                            if(IsRocket(cabin) && !CanReceiveRocket(cabin))return;
                            committing=this;
                            arriving=IsRocket(cabin)?RestoreShip(cabin):IsRescue(cabin)?RestoreRescue(cabin):RestorePioneer(cabin);
                        }
                    }else{
                        committing=this;
                        arriving=ReceiveGoods(waiting.Cargo);
                    }
                    Debug.Log("[Galaxy Transit] receive "+ReadRoute(IsTicket(waiting.Cargo)?IncomingCabin.Skip(16).ToArray():waiting.Cargo,true)+" "+waiting.Id);
                    BeginWrite(next);
                    return;
                }
                if(Time.realtimeSinceStartup<saveAfter || staged!=null)return;
                bool inbound=writing.Received!=durable.Received;
                bool crew=inbound && IsTicket(waiting.Cargo);
                if(crew && warpCarry!=null){if(!FinishPortal())return;}
                else if(crew && boardingLoad!=null){if(!FinishBoarding())return;}
                else if(crew && arriving!=null && arriving.GetComponent<Clustercraft>()!=null){if(!FinishRocket())return;}
                else if(crew && pendingRescue!=null)VerifyRescue();
                else if(crew && (arriving==null || arriving.GetComponent<MinionStorage>().GetStoredMinionInfo().Count!=1))throw new InvalidDataException("载人舱未就绪，请恢复上一次交割档");
                if(inbound && !crew && !IsPipe(waiting.Cargo) && !IsDock(waiting.Cargo) && arriving!=null && arriving.GetSMI<RailGunPayload.StatesInstance>().IsTraveling())return;
                if(inbound && !crew && !IsPipe(waiting.Cargo) && !IsDock(waiting.Cargo) && (arriving==null || arriving.GetComponent<Storage>().MassStored()<=0))
                    throw new InvalidDataException("到站货舱未就绪，停止确认并恢复上次交割档");
                if(inbound && IsOrbital(waiting.Cargo))CheckOrbit();
                if(inbound)ReceivePeople(crew && (pendingRescue!=null?pendingRescue.People:arriving.GetComponent<Clustercraft>()==null || landedPeople));
                var id=skyWrite!=null?(skyWrite.Received!=sky.Received?skyWrite.Receipt:skyWrite.Id):mineWrite!=null?mineWrite.Id:inbound?writing.Receipt:writing.Id;
                Directory.CreateDirectory(Path.GetDirectoryName(journal));
                if(fourLane)StageBook();
                string path=SaveTransfer(fourLane?"Four-P"+(peerSeat+1):skyWrite!=null?"Sky":mineWrite!=null?"Mining":savingKnowledge?"Knowledge":"Freight",id);
                string stamp=FlightStamp();
                string temp=Path.Combine(FreightRoot,"~"+Guid.NewGuid().ToString("N")+".tmp");
                string fileHash=NativeMod.Digest(path);
                if(fourLane)four.CaptureTransfer(path,fileHash,peerSeat,id,skyWrite!=null?"公共事件":mineWrite!=null?"资源结算":savingKnowledge?"知识交接":inbound?"到站":"离站");
                File.WriteAllLines(temp,new[]{stamp,path,id.ToString(),fileHash});
                using(var f=new FileStream(temp,FileMode.Open,FileAccess.ReadWrite,FileShare.None))f.Flush(true);
                if(File.Exists(journal))File.Replace(temp,journal,null);
                else File.Move(temp,journal);
                head=stamp;
                if(!fourLane)try{StoreHistory(binding,path,stamp,id,"交割",fileHash);}catch(Exception e){HistoryWarning(e);}
                refreshTrial=0;
                bool ownershipOnly=ownershipDirty && writing.Sent==durable.Sent && !inbound;
                if(ownershipDirty){
                    savedClaims=replica.Claims;savedGrants=replica.Grants;
                    ownershipDirty=false;forcePublication=true;
                }
                durable=writing;
                savedOffer=OutgoingOffer;savedReply=ReturnOffer;
                committing=null;
                if(!inbound && IsCabin(durable.Cargo))forcePublication=true;
                writing=null;
                if(inbound){laneCabin=null;pendingRescue=null;orbitArrivals=null;waiting=null;waitingOffer=null;arriving=null;boardingLoad=null;boardingShip=null;pendingRider=null;}
                if(skyWrite!=null){CommitSky(path);return;}
                if(mineWrite!=null){CommitMining(path);return;}
                if(savingKnowledge){
                    pendingReply=null;savingKnowledge=false;delivered=true;
                    NotifyKnowledge();
                    return;
                }
                if(fourLane)four.Refresh();
                if(ownershipOnly){Show("星球归属已保存");return;}
                Debug.Log("[Galaxy Freight] "+(inbound?"received ":"sent ")+id+" saved "+path);
                if(inbound && savedReply!=null)NotifyKnowledge();
                else Show((inbound?"已保存到站交割 ":"已保存离站交割 ")+id);
            }
        }
    }
}
