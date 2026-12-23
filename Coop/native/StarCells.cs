using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // A guest observes public stocks even while paused. Do not regenerate, spawn or
        // extract a second copy of host resources in its local simulation.
        private static bool GuestChart()
        {
            if(SaveGame.Instance==null)return false;
            var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            return marker!=null && marker.Crewless && marker.MapGuest;
        }
        [HarmonyPatch]
        private static class HostStocks
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                // Mineral deposits use the active wall clock in MiningClock.
                yield return AccessTools.Method(typeof(ArtifactPOIStates.Instance),"SpawnArtifactOnHexCell");
                yield return AccessTools.Method(typeof(ArtifactPOIStates),"SelfDestroy");
                yield return AccessTools.Method(typeof(ClusterGridOneTimeResourceSpawner.Instance),"SpawnResources");
                yield return AccessTools.Method(typeof(ArtifactPOIStates),"SpawnArtifactOnHexCellIfFullyCharged");
            }
            private static bool Prefix(){return !GuestChart();}
        }

        private sealed partial class PairRoom
        {
            private readonly Dictionary<AxialI,byte[]> sentCells=new Dictionary<AxialI,byte[]>();
            private readonly Dictionary<AxialI,byte> traffic=new Dictionary<AxialI,byte>();
            private readonly Dictionary<AxialI,GameObject> markers=new Dictionary<AxialI,GameObject>();
            private int scanFrom;
            private AxialI[] cells;
            private static readonly System.Reflection.FieldInfo harvestCount=AccessTools.Field(typeof(ArtifactPOIStates.Instance),"numHarvests");

            private sealed class Stock
            {
                internal HarvestablePOIStates.Instance Deposit;
                internal ArtifactPOIStates.Instance Artifact;
                internal TemporalTear Tear;
                internal StarmapHexCellInventory Inventory;
                internal float Amount,Charge,Debt;
                private int newDebris;
                internal int Spawned;
                internal bool RemoveArtifact;
                internal List<StarmapHexCellInventory.SerializedItem> Items;
                internal AxialI Hex;

                internal Stock(AxialI cell)
                {
                    Hex=cell;
                    StarmapHexCellInventory.AllInventories.TryGetValue(cell,out Inventory);
                    foreach(var e in ClusterGrid.Instance.cellContents[cell]){
                        if(e==null || e.Layer!=EntityLayer.POI)continue;
                        if(e is HarvestablePOIClusterGridEntity)Deposit=e.GetSMI<HarvestablePOIStates.Instance>();
                        if(e is ArtifactPOIClusterGridEntity || e is HarvestablePOIClusterGridEntity)Artifact=e.GetSMI<ArtifactPOIStates.Instance>();
                        if(e is TemporalTear)Tear=(TemporalTear)e;
                    }
                }

                private int DebrisKind()
                {
                    if(Deposit==null)return 0;
                    var name=Deposit.GetComponent<KPrefabID>().PrefabTag.Name;
                    for(int i=1;i<=3;i++)if(name==DebrisPrefix+i)return i;
                    return 0;
                }
                internal byte[] Pack()
                {
                    using(var s=new MemoryStream())
                    using(var w=new BinaryWriter(s)){
                        w.Write((byte)((Deposit!=null?1:0)|(Artifact!=null?2:0)|(Tear!=null?4:0)|(DebrisKind()<<3)));
                        if(Deposit!=null){w.Write(Deposit.poiCapacity);w.Write(Value(SkyMarker().MineDebt,Hex));}
                        if(Artifact!=null){w.Write(Artifact.poiCharge);w.Write((int)harvestCount.GetValue(Artifact));}
                        // Tear changes use the durable sky stream. A cell only verifies its location.
                        w.Write(checked((ushort)(Inventory==null?0:Inventory.Items.Count)));
                        if(Inventory!=null)foreach(var item in Inventory.Items){w.Write(item.ID.Name);w.Write(item.Mass);}
                        return s.ToArray();
                    }
                }

                internal void Read(BinaryReader r)
                {
                    int flags=r.ReadByte();
                    int debris=flags>>3;flags&=7;
                    if(debris!=0){
                        if(debris>3 || (flags&1)==0 || !Game.IsDlcActiveForCurrentSave("DLC4_ID"))
                            throw new InvalidDataException("撞击体碎片矿区类型错误");
                        if(Deposit==null){
                            if(ClusterGrid.Instance.cellContents[Hex].Any(e=>e!=null && (e.Layer==EntityLayer.POI || e.Layer==EntityLayer.Asteroid)))
                                throw new InvalidDataException("撞击体碎片矿区位置冲突");
                            newDebris=debris;
                        }
                        else if(DebrisKind()!=debris)throw new InvalidDataException("撞击体碎片矿区与房主不一致");
                    }
                    if(flags>7 || ((flags&1)!=0)!=(Deposit!=null || newDebris!=0) || ((flags&4)!=0)!=(Tear!=null) ||
                        ((flags&2)!=0 && Artifact==null && newDebris==0))throw new InvalidDataException("星图资源点类型与房主不符");
                    if(Deposit!=null || newDebris!=0){
                        Amount=r.ReadSingle();Debt=r.ReadSingle();
                        if(!(Debt>=0 && Debt<float.MaxValue) || float.IsNaN(Amount) || float.IsInfinity(Amount) || Amount<0)throw new InvalidDataException("矿点储量错误");
                    }
                    RemoveArtifact=Artifact!=null && (flags&2)==0;
                    if((flags&2)!=0){
                        Charge=r.ReadSingle();Spawned=r.ReadInt32();
                        if(!(Charge>=0 && Charge<=1) || Spawned<0)throw new InvalidDataException("文物点数据错误");
                    }
                    int count=r.ReadUInt16();
                    Items=new List<StarmapHexCellInventory.SerializedItem>();
                    var seen=new HashSet<string>();
                    for(int i=0;i<count;i++){
                        string id=r.ReadString();
                        float mass=r.ReadSingle();
                        if(id.Length==0 || id.Length>256 || !seen.Add(id) || !(mass>0 && mass<float.PositiveInfinity))
                            throw new InvalidDataException("星图格库存异常");
                        var item=new StarmapHexCellInventory.SerializedItem(new Tag(id),mass);
                        item.RecalculateState();
                        if(item.IsEntity && Assets.GetPrefab(item.ID)==null)throw new InvalidDataException("星图物品未知");
                        Items.Add(item);
                    }
                }

                internal void Apply()
                {
                    if(newDebris!=0){
                        // SetActive defers registration until the next frame. Finish the
                        // native spawn now so its random initial stock precedes Apply.
                        var obj=Util.KInstantiate(Assets.GetPrefab(DebrisPrefix+newDebris));
                        var grid=obj.GetComponent<HarvestablePOIClusterGridEntity>();
                        grid.Init(Hex);
                        obj.SetActive(true);
                        grid.Spawn();
                        obj.GetComponent<StateMachineController>().Spawn();
                        var created=new Stock(Hex);
                        Deposit=created.Deposit;Artifact=created.Artifact;
                        if(DebrisKind()!=newDebris)throw new InvalidDataException("碎片矿区未正确注册");
                        // The state machine's first root entry can run a frame later,
                        // when the peer is paused. Suppress only its random initial fill.
                        if(Deposit.configuration==null || Deposit.configuration.typeId==HashedString.Invalid)
                            Deposit.configuration=obj.GetComponent<HarvestablePOIConfigurator>().MakeConfiguration();
                    }
                    if(Deposit!=null)SetBalance(SkyMarker(),Hex,Deposit,Amount-Debt);
                    if(RemoveArtifact)Util.KDestroyGameObject(Artifact.gameObject);
                    if(Inventory==null && Items.Count>0)Inventory=ClusterGrid.Instance.AddOrGetHexCellInventory(Hex);
                    if(Inventory!=null && (Inventory.Items.Count!=Items.Count ||
                       !Inventory.Items.Zip(Items,(a,b)=>a.ID==b.ID && a.Mass==b.Mass).All(b=>b))){
                        Inventory.Items.Clear();
                        Inventory.Items.AddRange(Items);
                        Inventory.gameObject.Trigger((int)GameHashes.OnStorageChange);
                    }
                    if(Artifact!=null && !RemoveArtifact){
                        Artifact.poiCharge=Charge;
                        harvestCount.SetValue(Artifact,Spawned);
                    }
                }
            }

            // Artwork stays transparent to clicks. The original hex handles selection.
            private void DrawTraffic()
            {
                var screen=ClusterMapScreen.Instance;
                if(screen==null || !screen.isActiveAndEnabled)return;
                var grid=(Dictionary<AxialI,ClusterMapVisualizer>)AccessTools.Field(typeof(ClusterMapScreen),"m_cellVisByLocation").GetValue(screen);
                if(grid==null || grid.Count==0)return;
                foreach(var item in markers.ToArray()){
                    if(item.Value!=null && traffic.ContainsKey(item.Key) && ClusterGrid.Instance.IsCellVisible(item.Key))continue;
                    if(item.Value!=null)UnityEngine.Object.Destroy(item.Value);
                    markers.Remove(item.Key);
                }
                foreach(var item in traffic){
                    if(!ClusterGrid.Instance.IsCellVisible(item.Key) || !grid.ContainsKey(item.Key))continue;
                    GameObject obj;
                    if(!markers.TryGetValue(item.Key,out obj)){
                        var style=screen.GetComponentInChildren<LocText>(true);
                        if(style==null)continue;
                        obj=new GameObject("Galaxy map contact",typeof(RectTransform));
                        var rect=(RectTransform)obj.transform;
                        rect.SetParent(grid[item.Key].transform,false);
                        rect.sizeDelta=new Vector2(400,86);
                        rect.localScale=Vector3.one*0.004f;
                        rect.anchoredPosition=new Vector2(0,-0.56f);
                        var label=obj.AddComponent<TMPro.TextMeshProUGUI>();
                        label.font=style.font;
                        label.fontSize=44;
                        label.enableAutoSizing=true;
                        label.fontSizeMin=24;label.fontSizeMax=44;
                        label.richText=false;
                        label.alignment=TMPro.TextAlignmentOptions.Center;
                        label.raycastTarget=false;
                        label.color=new Color(0.52f,0.92f,1f);
                        markers.Add(item.Key,obj);
                    }
                    obj.GetComponent<TMPro.TextMeshProUGUI>().text=
                        ((item.Value&1)!=0?FleetLabel(item.Key):"")+((item.Value&2)!=0?"货舱 ":"")+((item.Value&4)!=0?"流星 ":"")+((item.Value&8)!=0?"导弹":"");
                }
            }

            private byte[] SendCells()
            {
                if(durable==null)return null;
                if(cells==null)cells=ClusterGrid.Instance.cellContents.Keys.OrderBy(c=>c.r).ThenBy(c=>c.q).ToArray();
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(ClusterGrid.Instance.numRings);
                    w.Write(binding.Host?replica.MineTick:0L);
                    // Moving objects are observations only. Never spawn a second traveler:
                    // vanilla would reveal its path and advance its simulation.
                    var moving=new Dictionary<AxialI,byte>();
                    foreach(var entry in ClusterGrid.Instance.cellContents){
                        int flags=0;
                        foreach(var e in entry.Value){
                            if(e==null)continue;
                            // Remote rockets use owner telemetry, including parked ships.
                            if(e.Layer==EntityLayer.Payload && e.IsVisible){
                                if(e is ClusterMapLongRangeMissileGridEntity){if(binding.Host)flags|=8;}
                                else flags|=2;
                            }
                            if(binding.Host && e.Layer==EntityLayer.Meteor && !(e is ClusterMapMeteorShowerVisualizer) && e.IsVisible)flags|=4;
                        }
                        if(flags!=0)moving.Add(entry.Key,(byte)flags);
                    }
                    if(moving.Count>512)throw new InvalidDataException("星图移动对象过多");
                    w.Write(moving.Count);
                    foreach(var m in moving){w.Write(m.Key.r);w.Write(m.Key.q);w.Write(m.Value);}
                    if(!binding.Host || mineWrite!=null)return s.ToArray();

                    // Compare to the last ordered reply. On reconnect a new PairRoom sends
                    // a full baseline, including empty hexes that clear stale local stock.
                    for(int i=0;i<cells.Length;i++){
                        var hex=cells[scanFrom];
                        var row=new Stock(hex);
                        byte[] last;
                        bool known=sentCells.TryGetValue(hex,out last);
                        bool empty=row.Deposit==null && row.Artifact==null && row.Tear==null &&
                            (row.Inventory==null || row.Inventory.Items.Count==0);
                        var data=empty?emptyStock:row.Pack();
                        if(!known || (last!=data && !last.SequenceEqual(data))){
                            if(data.Length+8>PairProtocol.CellLimit-4616)throw new InvalidDataException("星图格库存超限");
                            if(s.Length+8+data.Length>PairProtocol.CellLimit)break;
                            w.Write(hex.r);w.Write(hex.q);w.Write(data);
                            sentCells[hex]=data;
                        }
                        scanFrom=(scanFrom+1)%cells.Length;
                    }
                    return s.ToArray();
                }
            }
            private static readonly byte[] emptyStock=new byte[3];

            private static AxialI ReadHex(BinaryReader r)
            {
                var c=new AxialI(r.ReadInt32(),r.ReadInt32());
                if(!ClusterGrid.Instance.IsValidCell(c))throw new InvalidDataException("无效的公共星图格");
                return c;
            }

            private void ReceiveCells(byte[] frame)
            {
                if(durable==null && frame==null)return;
                if(durable==null || frame==null)throw new InvalidDataException("星图同步模式不匹配");
                using(var r=new BinaryReader(new MemoryStream(frame,false))){
                    if(r.ReadInt32()!=ClusterGrid.Instance.numRings)throw new InvalidDataException("星图大小不匹配");
                    long anchor=r.ReadInt64();
                    if(!binding.Host && replica.HeldPickup!=null)replica.PickupFrozen=true;
                    FreezeMine();
                    int n=r.ReadInt32();
                    if(n<0 || n>512)throw new InvalidDataException("移动对象数错误");
                    traffic.Clear();
                    for(int i=0;i<n;i++){
                        var cell=ReadHex(r);
                        byte mask=r.ReadByte();
                        if(mask==0 || mask>(binding.Host?3:15) || traffic.ContainsKey(cell))
                            throw new InvalidDataException("星图移动对象错误");
                        traffic.Add(cell,mask);
                    }
                    foreach(var contact in fleet.Values){
                        byte existing;
                        traffic.TryGetValue(contact.At,out existing);
                        traffic[contact.At]=(byte)(existing|1);
                    }
                    if(binding.Host && r.BaseStream.Position!=frame.Length)throw new InvalidDataException("只有房主可发布星图库存");
                    var changes=new Dictionary<AxialI,Stock>();
                    while(r.BaseStream.Position<frame.Length){
                        var c=ReadHex(r);
                        var stock=new Stock(c);
                        stock.Read(r);
                        changes.Add(c,stock);
                    }
                    foreach(var stock in changes.Values)stock.Apply();
                    if(!binding.Host && anchor>0)replica.MineAnchor=anchor;
                    DrawTraffic();
                }
            }
        }
    }
}
