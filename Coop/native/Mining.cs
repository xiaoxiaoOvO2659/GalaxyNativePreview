using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // A collector can tick while a landing waits behind an earlier
        // receipt. Do not reserve stock for a ship about to leave this save.
        private static bool LandingPending(Clustercraft ship)
        {
            var tag=ship==null?null:ship.GetComponent<FlightIdentity>();
            return tag!=null && (tag.Retiring || tag.LandingCell>=0);
        }
        private static bool LandingPending(RocketModuleCluster module)
        {
            return module!=null && module.CraftInterface!=null &&
                LandingPending(module.CraftInterface.GetComponent<Clustercraft>());
        }

        // Let vanilla choose the collector's valid items, filters, per-unit rounding and
        // proportions. During a guest quote intercept only the final stock withdrawal.
        [HarmonyPatch(typeof(StarmapHexCellInventory),"ExtractAndStoreItemMass")]
        private static class QuoteStorage
        {
            private static bool Prefix(StarmapHexCellInventory __instance,Tag __0,ref float __1,Storage __2,ref float __result)
            {
                if(pickupPreview!=null && pickupPreview.Bay==__2 && pickupPreview.Inventory==__instance)
                    return pickupPreview.Extract(__0,ref __1,ref __result);
                if(PublicRoom==null || PublicRoom.previewBay!=__2 || __2==null)return true;
                __result=PublicRoom.QuoteItem(__instance,__0,__1);
                return false;
            }
            private static void Postfix(StarmapHexCellInventory __instance,Tag __0,Storage __2,float __result){
                if(pickupPreview!=null && pickupPreview.Bay==__2 && pickupPreview.Inventory==__instance)
                    pickupPreview.Extracted(__0,__result);
            }
        }

        // The inventory may be installed after the destination event, leaving the
        // vanilla collector subscribed to the launch hex. Re-arm an eligible idle bay.
        [HarmonyPatch(typeof(Clustercraft),"Sim1000ms")]
        private static class WatchPublicStock
        {
            private static void Postfix(Clustercraft __instance)
            {
                if(!SplitFlight() || __instance.Status!=Clustercraft.CraftStatus.InFlight ||
                   __instance.IsFlightInProgress())return;
                StarmapHexCellInventory inv;
                if(!StarmapHexCellInventory.AllInventories.TryGetValue(__instance.Location,out inv) ||
                   inv==null || inv.Items.Count==0)return;
                RefreshArtifactBays(__instance);
                foreach(var bay in __instance.GetAllHexCellCollectorModules()){
                    if(bay.IsCollecting || !RocketModuleHexCellCollector.CanCollect(bay))continue;
                    RocketModuleHexCellCollector.RefreshHexCellInventoryChangeCallbacks(bay);
                    bay.TriggerHexCellStorageChangeEvent(null);
                }
            }
        }

        [HarmonyPatch(typeof(RocketModuleHexCellCollector),"CollectUpdate")]
        private static class PublicPickup
        {
            private static bool Prefix(RocketModuleHexCellCollector.Instance __0,float __1,ref bool __result,out LocalDig __state)
            {
                __state=null;
                if(SplitFlight() && LandingPending(__0.GetComponent<RocketModuleCluster>())){__result=false;return false;}
                if(!GuestChart() || (PublicRoom!=null && PublicRoom.previewBay!=null && PublicRoom.previewBay==__0.storage))return true;
                if(OfflineStock()){
                    __state=BeginDig(__0.StarmapLocation,false);
                    if(__state!=null && pickupPreview==null){
                        __state.Collector=__0.GetComponent<RocketModuleCluster>();__state.Bay=__0.storage;
                        pickupPreview=__state;
                        return true;
                    }
                    __result=true;return false;
                }
                __result=!RocketModuleHexCellCollector.CanCollect(__0);
                if(!__result && PublicRoom!=null && __1>0)
                    PublicRoom.Work(__0.GetComponent<RocketModuleCluster>(),__1,false);
                return false;
            }
            private static void Finalizer(LocalDig __state){
                if(__state!=null && pickupPreview==__state){pickupPreview=null;__state.Finish();}
            }
        }

        [HarmonyPatch(typeof(ResourceHarvestModule.StatesInstance),"HarvestFromPOI")]
        private static class PublicDrill
        {
            private static bool Prefix(ResourceHarvestModule.StatesInstance __instance,ref float __0,out LocalDig __state)
            {
                __state=null;
                if(!SplitFlight())return true;
                if(!(__0>0) || !__instance.CheckIfCanDrill())return false;
                var module=__instance.GetComponent<RocketModuleCluster>();
                if(LandingPending(module))return false;
                if(GuestChart() && !OfflineStock()){
                    PublicRoom.Work(module,__0,true);
                    return false;
                }
                // The stock method checks capacity > 0 but can overdraw the last tick.
                var entity=module.CraftInterface.GetComponent<Clustercraft>().GetPOIAtCurrentLocation();
                var mine=entity.GetSMI<HarvestablePOIStates.Instance>();
                float rate=__instance.def.harvestSpeed;
                float allowed=mine.poiCapacity;
                if(GuestChart()){
                    __state=BeginDig(entity.Location,true);
                    if(__state==null)return false;
                }
                __0=Math.Min(__0,Math.Min(allowed,__instance.GetMaxExtractKGFromDiamondAvailable())/rate);
                return __0>0;
            }
            private static void Finalizer(LocalDig __state){if(__state!=null)__state.Finish();}
            private static void Postfix(ResourceHarvestModule.StatesInstance __instance)
            {
                if(!SplitFlight() || GuestChart())return;
                var poi=__instance.GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>().GetPOIAtCurrentLocation();
                var mine=poi==null?null:poi.GetSMI<HarvestablePOIStates.Instance>();
                if(mine!=null && mine.poiCapacity<0 && mine.poiCapacity>-0.001f)mine.poiCapacity=0;
            }
        }

        private sealed partial class PairRoom
        {
            // Guest request -> host settlement -> guest receipt. Both sides retain their
            // last durable record and exchange it until the matching next sequence.
            private const byte Requested=1,Granted=2,Settled=3;
            private sealed class Line
            {
                internal Guid Flight;
                internal int Module;
                internal AxialI Hex;
                internal string Item; // empty for a drill
                internal float Mass;
                internal Line With(float mass)
                {
                    return new Line{Flight=Flight,Module=Module,Hex=Hex,Item=Item,Mass=mass};
                }
                internal bool Matches(Line other)
                {
                    return Flight==other.Flight && Module==other.Module && Hex==other.Hex && Item==other.Item;
                }
            }

            private sealed class Batch
            {
                internal byte State;
                internal int Number;
                internal Guid Id,Previous;
                internal byte[] Digest,Balance;
                internal List<Line> Rows=new List<Line>();
                internal Batch Next(byte state)
                {
                    return new Batch{State=state,Id=Id,Previous=Previous,Number=Number,Digest=Digest};
                }
                internal byte[] Pack()
                {
                    if(State==0)return null;
                    using(var s=new MemoryStream())
                    using(var w=new BinaryWriter(s)){
                        w.Write(State);w.Write(Number);w.Write(Id.ToByteArray());w.Write(Previous.ToByteArray());
                        w.Write(Rows.Count);
                        foreach(var a in Rows){
                            w.Write(a.Flight.ToByteArray());w.Write(a.Module);w.Write(a.Hex.r);w.Write(a.Hex.q);
                            w.Write(a.Item);w.Write(a.Mass);
                        }
                        if(Balance!=null)w.Write(Balance);
                        if(State==Requested)Digest=HashPlanet(s.ToArray());
                        w.Write(Digest);
                        if(s.Length>PairProtocol.MiningLimit)throw new InvalidDataException("采集批次超过上限");
                        return s.ToArray();
                    }
                }
                internal static Batch Read(byte[] bytes,bool host)
                {
                    if(bytes==null)return new Batch();
                    using(var r=new BinaryReader(new MemoryStream(bytes,false))){
                        var b=new Batch{State=r.ReadByte(),Number=r.ReadInt32(),Id=new Guid(r.ReadBytes(16)),Previous=new Guid(r.ReadBytes(16))};
                        int count=r.ReadInt32();
                        if((host?b.State!=Granted:(b.State!=Requested && b.State!=Settled)) ||
                            b.Number<1 || b.Id==Guid.Empty || b.Id==b.Previous || (b.Number==1)!=(b.Previous==Guid.Empty) ||
                            count<0 || count>128 || (count!=0 && b.State==Settled))
                            throw new InvalidDataException("太空采集记录无效");
                        for(int i=0;i<count;i++){
                            var a=new Line{Flight=new Guid(r.ReadBytes(16)),Module=r.ReadInt32(),Hex=ReadHex(r),Item=r.ReadString(),Mass=r.ReadSingle()};
                            if(a.Flight==Guid.Empty || a.Module<0 || a.Module>=128 || a.Item.Length>128 ||
                                !(a.Mass>=0 && a.Mass<=100000f) || (b.State==Requested && a.Mass==0) || b.Rows.Any(x=>x.Matches(a)))
                                throw new InvalidDataException("太空采集明细无效");
                            b.Rows.Add(a);
                        }
                        if(count==0 && b.State!=Settled){
                            if(bytes.Length<r.BaseStream.Position+48 || bytes.Length>PairProtocol.MiningLimit)
                                throw new InvalidDataException("矿点结算批次不完整");
                            b.Balance=r.ReadBytes(bytes.Length-(int)r.BaseStream.Position-32);
                        }
                        b.Digest=r.ReadBytes(32);
                        if(b.Digest.Length!=32 || r.BaseStream.Position!=bytes.Length ||
                            (b.State==Requested && !HashPlanet(bytes.Take(bytes.Length-32).ToArray()).SequenceEqual(b.Digest)))
                            throw new InvalidDataException("太空采集摘要不匹配");
                        return b;
                    }
                }
            }
            private Batch mining,mineWrite,mineInbox;
            private byte[] savedMining;
            private float nextBatch;
            private sealed class Effort
            {
                internal RocketModuleCluster Module;
                internal Guid Flight;
                internal bool Drill;
                internal float Seconds,Available;
                internal AxialI Hex;
            }
            private readonly List<Effort> effort=new List<Effort>();
            internal Storage previewBay;
            private List<Line> plan;
            private Line quote;

            private void BindMining()
            {
                savedMining=replica.Mining;
                mining=Batch.Read(savedMining,binding.Host);
            }
            private byte[] SendMining(){return savedMining;}
            private void ReceiveMining(byte[] data)
            {
                if(durable==null && data==null)return;
                if(durable==null)throw new InvalidDataException("采集模式不符");
                var other=Batch.Read(data,!binding.Host);
                if(other.Number==mining.Number){
                    if(other.Number==0)return;
                    if(other.Id!=mining.Id || other.Previous!=mining.Previous || !other.Digest.SequenceEqual(mining.Digest))
                        throw new InvalidDataException("采集编号或清单分叉");
                    if(binding.Host || mining.State==Settled)return;
                    if(other.Rows.Count!=mining.Rows.Count)throw new InvalidDataException("缺少采集回执明细");
                    for(int i=0;i<other.Rows.Count;i++)
                        if(!other.Rows[i].Matches(mining.Rows[i]) || other.Rows[i].Mass>mining.Rows[i].Mass)
                            throw new InvalidDataException("采集回执与请求不符");
                }else if(binding.Host){
                    if(other.Number!=mining.Number+1 || other.Previous!=mining.Id || other.State!=Requested)
                        throw new InvalidDataException("好友采集进度分叉，请核对最近交割档");
                }else{
                    if(mining.State==Requested && other.Number==mining.Number-1 && other.Id==mining.Previous)return;
                    throw new InvalidDataException("房主采集进度分叉，请核对最近交割档");
                }
                if(mineInbox!=null && !mineInbox.Pack().SequenceEqual(data))
                    throw new InvalidDataException("同笔采集内容发生变化");
                mineInbox=other;
            }

            private bool MiningLock(Clustercraft craft)
            {
                Guid held;
                if(replica!=null && replica.HeldPickup!=null && craft!=null &&
                    Guid.TryParse(craft.GetComponent<FlightIdentity>().HoldId,out held) &&
                    Batch.Read(replica.HeldPickup,false).Rows.Any(row=>row.Flight==held))return true;
                var job=mineWrite!=null && mineWrite.State==Requested?mineWrite:mining;
                if(job==null || job.State!=Requested)return false;
                Guid id;
                return Guid.TryParse(craft.GetComponent<FlightIdentity>().Flight,out id) && job.Rows.Any(l=>l.Flight==id);
            }

            internal void Work(RocketModuleCluster module,float dt,bool drill)
            {
                if(binding.Host || mining==null || !freightReady || fault!=null || Time.realtimeSinceStartup-lastContact>15f)return;
                var craft=module.CraftInterface.GetComponent<Clustercraft>();
                Guid id;
                if(craft==null || LandingPending(craft) || craft.Status!=Clustercraft.CraftStatus.InFlight || craft.IsFlightInProgress() ||
                    !Guid.TryParse(craft.GetComponent<FlightIdentity>().Flight,out id) || id==Guid.Empty)return;
                var tick=effort.FirstOrDefault(e=>e.Module==module && e.Drill==drill);
                if(tick==null){
                    tick=new Effort{Module=module,Drill=drill};
                    effort.Add(tick);
                }
                if(tick.Hex!=craft.Location || tick.Flight!=id)tick.Seconds=0;
                if(drill && tick.Seconds==0){
                    var site=craft.GetPOIAtCurrentLocation().GetSMI<HarvestablePOIStates.Instance>();
                    tick.Available=Rate(site)>0?site.poiCapacity:0;
                }
                tick.Hex=craft.Location;tick.Flight=id;
                tick.Seconds=Math.Min(tick.Seconds+dt,60f);
            }
            internal float QuoteItem(StarmapHexCellInventory inv,Tag tag,float mass)
            {
                var stock=inv.Items.Find(item=>item.ID==tag);
                if(stock==null || !(mass>0))return 0;
                var prefab=Assets.GetPrefab(tag);
                if(prefab!=null && prefab.HasTag(GameTags.Artifact))return 0;
                float take=Math.Min(mass,stock.Mass);
                if(take<=0)return 0;
                var line=quote.With(take);
                line.Item=tag.Name;
                plan.Add(line);
                return take;
            }

            private Batch PrepareMining()
            {
                var b=new Batch{State=Requested,Number=checked(mining.Number+1),Id=Guid.NewGuid(),Previous=mining.Id};
                foreach(var t in effort){
                    if(t.Module==null || t.Module.CraftInterface==null)continue;
                    var craft=t.Module.CraftInterface.GetComponent<Clustercraft>();
                    if(craft==null || LandingPending(craft) || craft.Status!=Clustercraft.CraftStatus.InFlight || craft.IsFlightInProgress() ||
                        craft.Location!=t.Hex || craft.GetComponent<FlightIdentity>().Flight!=t.Flight.ToString())continue;
                    int index=craft.ModuleInterface.ClusterModules.ToList().FindIndex(m=>m.Get().gameObject==t.Module.gameObject);
                    if(index<0)throw new InvalidDataException("采集火箭模块已变化");
                    quote=new Line{Flight=t.Flight,Module=index,Hex=t.Hex,Item=""};
                    var rack=t.Module.GetComponent<ArtifactModule>();
                    if(rack!=null){
                        QuoteArtifact(rack,quote,b);
                    }else if(t.Drill){
                        var drill=t.Module.GetSMI<ResourceHarvestModule.StatesInstance>();
                        if(drill==null || (t.Available<=0 && !drill.CheckIfCanDrill()))continue;
                        var cap=craft.GetPOIAtCurrentLocation().GetSMI<HarvestablePOIStates.Instance>().poiCapacity;
                        float amount=Math.Min(Math.Max(t.Available,cap),Math.Min(drill.GetMaxExtractKGFromDiamondAvailable(),drill.def.harvestSpeed*t.Seconds));
                        if(amount>0)b.Rows.Add(quote.With(amount));
                    }else{
                        var bay=t.Module.GetSMI<RocketModuleHexCellCollector.Instance>();
                        if(bay==null || !RocketModuleHexCellCollector.CanCollect(bay))continue;
                        try{
                            previewBay=bay.storage;
                            plan=b.Rows;
                            RocketModuleHexCellCollector.CollectUpdate(bay,t.Seconds);
                        }finally{previewBay=null;plan=null;}
                    }
                }
                effort.Clear();
                if(b.Rows.Count==0)return null;
                return Batch.Read(b.Pack(),false);
            }

            // Resolve once on the host's game thread against current stock, not the
            // amount in the guest's earlier snapshot. Never consume diamonds on rejection.
            private static float DrillStock(Line a)
            {
                var stock=new Stock(a.Hex);
                var deposit=stock.Deposit;
                if(deposit==null)throw new InvalidDataException("目标格不存在采矿点");
                // Work already performed against the previous public balance can overlap
                // the host's last extraction. Only renewable sites can carry that debt.
                bool renewable=Rate(deposit)>0;
                float amount=Math.Min(renewable?deposit.configuration.GetMaxCapacity():deposit.poiCapacity,a.Mass);
                float available=deposit.poiCapacity-Value(SkyMarker().MineDebt,a.Hex);
                if(amount<=0)return 0;
                var weights=deposit.configuration.GetElementsWithWeights().Where(p=>p.Value>0).ToArray();
                float total=weights.Sum(p=>p.Value);
                if(!(total>0))throw new InvalidDataException("采矿点没有可用的元素配比");
                var inv=ClusterGrid.Instance.AddOrGetHexCellInventory(a.Hex);
                float left=amount;
                for(int i=0;i<weights.Length;i++){
                    float kg=i==weights.Length-1?left:Math.Min(left,amount*(weights[i].Value/total));
                    if(kg>0)inv.AddItem(ElementLoader.FindElementByHash(weights[i].Key),kg);
                    left-=kg;
                }
                deposit.DeltaPOICapacity(-Math.Min(deposit.poiCapacity,amount));
                if(renewable)SetBalance(SkyMarker(),a.Hex,deposit,available-amount);
                return amount;
            }

            private static float ReserveStock(Line a)
            {
                StarmapHexCellInventory inv;
                if(!StarmapHexCellInventory.AllInventories.TryGetValue(a.Hex,out inv))return 0;
                if(a.Item.StartsWith(ArtifactPrefix,StringComparison.Ordinal))return ReserveArtifact(a,inv);
                var entry=inv.Items.SingleOrDefault(item=>item.ID.Name==a.Item);
                if(entry==null)return 0;
                var prefab=Assets.GetPrefab(entry.ID);
                if(prefab==null || prefab.HasTag(GameTags.Artifact))return 0;
                float take=Math.Min(a.Mass,entry.Mass);
                if(entry.IsEntity && GameTags.DisplayAsUnits.Contains(entry.ID)){
                    var element=prefab.GetComponent<PrimaryElement>();
                    if(element==null || !(element.MassPerUnit>0))return 0;
                    take=Mathf.FloorToInt(take/element.MassPerUnit)*element.MassPerUnit;
                }
                if(take<=0)return 0;
                AccessTools.Method(typeof(StarmapHexCellInventory),"DeleteItemMass").Invoke(inv,new object[]{entry,take});
                return take;
            }

            private static RocketModuleCluster ResolveModule(Line a)
            {
                var craft=Components.Clustercrafts.Items.SingleOrDefault(c=>c!=null &&
                    c.GetComponent<FlightIdentity>().Flight==a.Flight.ToString());
                if(craft==null || craft.Location!=a.Hex || craft.ModuleInterface.ClusterModules.Count<=a.Module)
                    throw new InvalidDataException("未找到原采集航班，请恢复交割存档");
                var module=craft.ModuleInterface.ClusterModules[a.Module].Get();
                if(module==null)throw new InvalidDataException("采集模块失效");
                return module.GetComponent<RocketModuleCluster>();
            }

            private static void DeliverStock(Line a,RocketModuleCluster holder=null)
            {
                if(a.Mass==0)return;
                var module=holder??ResolveModule(a);
                if(a.Item.StartsWith(ArtifactPrefix,StringComparison.Ordinal)){DeliverArtifact(a,module);return;}
                if(a.Item.Length==0){
                    var drill=module.GetSMI<ResourceHarvestModule.StatesInstance>();
                    if(drill==null || drill.GetMaxExtractKGFromDiamondAvailable()+0.0001f<a.Mass)
                        throw new InvalidDataException("采矿钻石储量已变化");
                    drill.ConsumeDiamond(a.Mass*0.05f);
                    SaveGame.Instance.ColonyAchievementTracker.totalMaterialsHarvestFromPOI+=a.Mass;
                    foreach(var part in new Stock(a.Hex).Deposit.configuration.GetElementsWithWeights()){
                        var e=ElementLoader.FindElementByHash(part.Key);
                        if(!DiscoveredResources.Instance.IsDiscovered(e.tag))
                            DiscoveredResources.Instance.Discover(e.tag,e.GetMaterialCategoryTag());
                    }
                    return;
                }
                var bay=module.GetSMI<RocketModuleHexCellCollector.Instance>();
                if(bay==null || bay.storage.RemainingCapacity()+0.001f<a.Mass)
                    throw new InvalidDataException("待交割货舱空间不足");
                var tag=new Tag(a.Item);
                var inv=ClusterGrid.Instance.AddOrGetHexCellInventory(a.Hex);
                // Use the stock game's element and prefab delivery code on the reserved
                // line only. The public mirror has already been debited by the host.
                var original=inv.Items;
                try{
                    inv.Items=new List<StarmapHexCellInventory.SerializedItem>{
                        new StarmapHexCellInventory.SerializedItem(tag,a.Mass)};
                    float received=inv.ExtractAndStoreItemMass(tag,a.Mass,bay.storage);
                    if(received!=a.Mass || inv.Items.Count!=0)throw new InvalidDataException("货舱接收失败");
                }finally{
                    inv.Items=original;
                    inv.gameObject.Trigger((int)GameHashes.OnStorageChange);
                }
            }

            private bool TickMining()
            {
                if(PublicHold108)return false;
                if(staged!=null || ownershipDirty || committing!=null || !freightReady || fault!=null ||
                    Time.realtimeSinceStartup-lastContact>15f || !Game.Instance.CanSave())return false;
                bool pickup=!binding.Host && replica.HeldPickup!=null;
                bool reconcile=pickup || (!binding.Host && replica.PendingMine!=null);
                if(mineInbox==null && (binding.Host || mining.State==Requested ||
                    (!reconcile && (effort.Count==0 || Time.realtimeSinceStartup<nextBatch))))return false;
                if(CurrentHead()!=head)throw new InvalidDataException("采集交割存档分叉");
                if(mineInbox==null){
                    mineWrite=pickup?PickupRequest():reconcile?ReconcileRequest():PrepareMining();
                    if(mineWrite==null)return false;
                    if(!reconcile)nextBatch=Time.realtimeSinceStartup+12;
                    committing=this;
                }else{
                    committing=this;
                    if(binding.Host){
                        mineWrite=mineInbox.Next(Granted);
                        if(mineInbox.Balance!=null)MergeMine();
                        else{
                            foreach(var line in mineInbox.Rows)
                                mineWrite.Rows.Add(line.With(line.Item.Length==0?DrillStock(line):ReserveStock(line)));
                        }
                    }else{
                        if(mineInbox.Balance!=null)AcceptMine();
                        else if(pickup && Batch.Read(replica.HeldPickup,false).Id==mineInbox.Id)ReceivePickups();
                        else{
                            foreach(var line in mineInbox.Rows)DeliverStock(line);
                        }
                        mineWrite=mineInbox.Next(Settled);
                    }
                }
                if(!fourLane || !binding.Host)replica.Mining=mineWrite.Pack();
                BeginWrite(Ledger.Read(durable.Encode(true)));
                return true;
            }

            // Only rotate checkpoints created by this live room, after the new .head
            // is durable. Never enumerate or retire a player save, or an earlier session.
            private readonly Queue<FileInfo> miningFiles=new Queue<FileInfo>();
            private void RetainMining(string path)
            {
                try{
                    var file=new FileInfo(path);
                    file.Refresh();
                    miningFiles.Enqueue(file);
                    while(miningFiles.Count>3){
                        var old=miningFiles.Dequeue();
                        if(string.Equals(old.FullName,SaveLoader.GetActiveSaveFilePath(),StringComparison.OrdinalIgnoreCase) ||
                           old.DirectoryName!=file.DirectoryName || !old.Name.StartsWith("Galaxy-Mining-",StringComparison.Ordinal))continue;
                        var now=new FileInfo(old.FullName);
                        if(now.Exists && (now.Attributes&FileAttributes.ReparsePoint)==0 &&
                            now.LastWriteTimeUtc==old.LastWriteTimeUtc && now.Length==old.Length)
                            now.Delete();
                    }
                }catch(Exception e){Debug.LogWarning("[Galaxy Mining] checkpoint retained: "+e.Message);}
            }
            private void CommitMining(string path)
            {
                bool initialBalance=fourLane && !binding.Host && mineWrite.State==Settled && mineWrite.Number==1 && mining.Balance!=null;
                mining=mineWrite;mineWrite=null;mineInbox=null;
                savedMining=fourLane?mining.Pack():replica.Mining;
                if(initialBalance && four!=null)four.PublishInitialBalance132(path);
                if(!fourLane)RetainMining(path);
                ConfirmPickups();
                Debug.Log("[Galaxy Mining] durable "+mining.Number+" "+mining.Id+" state="+mining.State+
                    " drill="+mining.Rows.Where(x=>x.Item.Length==0).Sum(x=>x.Mass)+
                    " pickup="+mining.Rows.Where(x=>x.Item.Length!=0).Sum(x=>x.Mass));
            }
        }
    }
}
