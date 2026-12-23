using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // Only reciprocal, current-session observation handles open a link.
            // These handles are never used for custody or as freight IDs.
            private sealed class Link
            {
                internal Guid Key,Own,Other;
                internal AxialI At;
                internal bool Inviting;
                internal bool Matches(Link peer)
                {
                    return peer!=null && Key==peer.Key && Own==peer.Other && Other==peer.Own &&
                        At==peer.At && Inviting!=peer.Inviting;
                }
            }
            private Link link,remoteLink;
            private bool linked;
            private Guid visitor,remoteVisitor,declined,remoteDecline;
            private Guid acceptId,acceptFlight,peerAccept,peerFlight;
            private sealed class Lot
            {
                internal Guid Id;
                internal StackView Item;
                internal string Rider;
                internal bool Passenger {get{return Rider!=null;}}
                internal CargoBayCluster Bay;
                internal GameObject Source;
            }
            private Lot offer,incomingLot,approved;
            private Guid approvedFlight;
            private AxialI approvedAt;
            private static bool Parked(Contact c)
            {
                return c!=null && c.State==Clustercraft.CraftStatus.InFlight && !c.Travel && !c.HasTarget;
            }
            private bool ParkedHere(Clustercraft ship,AxialI at)
            {
                if(ship==null || ship.Status!=Clustercraft.CraftStatus.InFlight || ship.Location!=at ||
                    ship.IsFlightInProgress() || ship.ModuleInterface==null || ship.ModuleInterface.GetClusterDestinationSelector().GetDestination()!=at ||
                    !VisibleHex(at))return false;
                var tag=ship.GetComponent<FlightIdentity>();
                Guid id;
                return tag!=null && !tag.Retiring && tag.LandingCell<0 && tag.Launcher==binding.Local.ToString() &&
                    tag.Owner==tag.Launcher && Guid.TryParse(tag.Flight,out id) && id!=Guid.Empty && LocalPlanet(tag.Source);
            }
            private Clustercraft OwnContact(Guid id)
            {
                return observationIds.Where(x=>x.Key!=null && x.Value==id).Select(x=>x.Key).FirstOrDefault();
            }
            private static ArtifactPOIClusterGridEntity Station(AxialI at)
            {
                if(!VisibleHex(at))return null;
                return ClusterGrid.Instance.cellContents[at].OfType<ArtifactPOIClusterGridEntity>()
                    .FirstOrDefault(e=>e!=null && e.GetComponent<KPrefabID>().PrefabTag.Name.StartsWith("ArtifactSpacePOI_GravitasSpaceStation",StringComparison.Ordinal));
            }
            private bool OnlineDock()
            {
                return durable!=null && freightReady && peerInstance!=Guid.Empty && fault==null &&
                    Time.realtimeSinceStartup-lastContact<=15 && SameScene();
            }
            private bool AllowedLink(Link l,bool local)
            {
                if(l==null || !OnlineDock())return false;
                Contact c;
                return fleet.TryGetValue(local?l.Other:l.Own,out c) && c.At==l.At && Parked(c)
                    && ParkedHere(OwnContact(local?l.Own:l.Other),l.At);
            }
            private void Undock()
            {
                if(link!=null)declined=link.Key;
                link=null;linked=false;offer=null;acceptId=acceptFlight=Guid.Empty;
            }
            private void CheckLink()
            {
                if(visitor!=Guid.Empty){
                    var v=OwnContact(visitor);
                    if(v==null || !ParkedHere(v,v.Location) || Station(v.Location)==null)visitor=Guid.Empty;
                }
                if(link==null)return;
                bool match=link.Matches(remoteLink);
                if(!AllowedLink(link,true) || remoteDecline==link.Key || (!match && (linked || !link.Inviting))){
                    Undock();Show("对接已结束，未确认的提议已取消");return;
                }
                linked=match;
                if(incomingLot==null || incomingLot.Id!=acceptId)acceptId=acceptFlight=Guid.Empty;
            }
            private static void WriteLot(BinaryWriter w,Lot lot)
            {
                w.Write(lot.Id.ToByteArray());
                var v=lot.Item;
                w.Write((int)v.Element);w.Write(v.Mass);w.Write(v.Temp);w.Write(v.Disease);w.Write(v.Count);
            }
            private static Guid DockGuid(BinaryReader r){return new Guid(r.ReadBytes(16));}
            private static Lot ReadLot(BinaryReader r)
            {
                var lot=new Lot{Id=DockGuid(r)};
                var v=new StackView{Element=(SimHashes)r.ReadInt32(),Mass=r.ReadSingle(),Temp=r.ReadSingle(),
                    Disease=r.ReadByte(),Count=r.ReadInt32()};
                var e=ElementLoader.FindElementByHash(v.Element);
                if(lot.Id==Guid.Empty || e==null || (!e.IsSolid && !e.IsLiquid && !e.IsGas) ||
                    v.Element==SimHashes.Void || v.Element==SimHashes.Vacuum || (v.Disease==255 && v.Count!=0))
                    throw new InvalidDataException("对接物资无效");
                if(e.IsSolid)v.Tag=e.tag.Name;
                ValidateStack(v);
                lot.Item=v;
                return lot;
            }
            private byte[] SendDock()
            {
                if(durable==null)return null;
                CheckLink();
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(visitor.ToByteArray());w.Write(declined.ToByteArray());
                    w.Write(link!=null);
                    if(link!=null){
                        w.Write(link.Key.ToByteArray());w.Write(link.Own.ToByteArray());w.Write(link.Other.ToByteArray());
                        WriteHex(w,link.At);w.Write(link.Inviting);
                        w.Write(offer!=null);
                        if(offer!=null){
                            w.Write((byte)(offer.Passenger?1:0));
                            if(offer.Passenger)WriteRider(w,offer);
                            else WriteLot(w,offer);
                        }
                        w.Write(acceptId.ToByteArray());w.Write(acceptFlight.ToByteArray());
                    }
                    return s.ToArray();
                }
            }
            private void ReceiveDock(byte[] bytes)
            {
                if(durable==null && bytes==null)return;
                if(durable==null || bytes==null)throw new InvalidDataException("对接协议不匹配");
                var old=remoteLink;
                remoteLink=null;incomingLot=null;peerAccept=peerFlight=Guid.Empty;
                using(var r=new BinaryReader(new MemoryStream(bytes,false))){
                    remoteVisitor=DockGuid(r);remoteDecline=DockGuid(r);
                    if(r.ReadBoolean()){
                        var l=new Link{Key=DockGuid(r),Own=DockGuid(r),Other=DockGuid(r),At=ReadHex(r),Inviting=r.ReadBoolean()};
                        if(l.Key==Guid.Empty || l.Own==Guid.Empty || l.Other==Guid.Empty || l.Other==l.Own)
                            throw new InvalidDataException("无效的对接编号");
                        Lot cargo=null;
                        if(r.ReadBoolean()){
                            byte mode=r.ReadByte();
                            if(mode>1)throw new InvalidDataException("未知对接交割类型");
                            cargo=mode==1?ReadRider(r):ReadLot(r);
                        }
                        var ack=DockGuid(r);var target=DockGuid(r);
                        if((ack==Guid.Empty)!=(target==Guid.Empty))throw new InvalidDataException("缺少接收船编号");
                        if(AllowedLink(l,false) && l.Key!=declined){
                            remoteLink=l;
                            if(link!=null && link.Matches(l)){
                                incomingLot=cargo;peerAccept=ack;peerFlight=target;
                            }else if(l.Inviting && (old==null || old.Key!=l.Key)){
                                // Resolve simultaneous requests deterministically. The loser still needs explicit consent.
                                if(link!=null && link.Inviting && !linked && !binding.Host)Undock();
                                Show("收到火箭对接请求，请查看星图 "+HexLabel(l.At));
                            }
                        }
                    }
                    if(r.BaseStream.Position!=bytes.Length)throw new InvalidDataException("未知对接消息");
                }
                CheckLink();
            }

            private static IEnumerable<CargoBayCluster> Bays(Clustercraft ship)
            {
                return ship.ModuleInterface.ClusterModules.Select(m=>m.Get()).Where(m=>m!=null)
                    .Select(m=>m.GetComponent<CargoBayCluster>()).Where(b=>b!=null && b.storage!=null);
            }
            private static IEnumerable<Lot> Lots(Clustercraft ship)
            {
                foreach(var bay in Bays(ship)){
                    foreach(var obj in bay.storage.items){
                        var v=StackOf(obj);
                        if(v==null || (v.Tag==null && obj.GetComponent<SubstanceChunk>()==null) ||
                            (v.Tag!=null && new Tag(v.Tag)!=ElementLoader.FindElementByHash(v.Element).tag))continue;
                        yield return new Lot{Source=obj,Bay=bay,Item=v};
                    }
                }
            }
            private static CargoBayCluster AvailableBay(Clustercraft ship,StackView v)
            {
                string reason;
                return FindBay(ship,v,out reason);
            }
            private static CargoBayCluster FindBay(Clustercraft ship,StackView v,out string reason)
            {
                reason="缺少对应货仓";
                var e=ElementLoader.FindElementByHash(v.Element);
                var kind=e.IsSolid?CargoBay.CargoType.Solids:e.IsLiquid?CargoBay.CargoType.Liquids:CargoBay.CargoType.Gasses;
                foreach(var b in Bays(ship)){
                    var filter=b.GetComponent<TreeFilterable>();
                    if(b.storageType!=kind)continue;
                    if(filter==null || !filter.AcceptedTags.Contains(e.tag)){
                        if(reason=="缺少对应货仓")reason="未勾选原料";
                        continue;
                    }
                    if(b.RemainingCapacity>=v.Mass && b.storage.capacityKg-b.AmountStored>=v.Mass)return b;
                    reason="单仓余量不足";
                }
                return null;
            }
            private bool DockReady()
            {
                return (fourLane?TradeReady && SameScene():OnlineDock()) && delivered && writing==null && waiting==null && pendingReply==null &&
                    departures.Count==0 && !ownershipDirty && committing==null;
            }
            private const int DockCode=-23001;
            private sealed class Shipment
            {
                internal Lot Goods;
                internal AxialI At;
                internal Guid Flight;
            }
            private static bool IsDock(byte[] data){return data!=null && data.Length>=12 && BitConverter.ToInt32(data,8)==DockCode;}
            private static Shipment ReadShipment(byte[] data)
            {
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    r.BaseStream.Position=12;
                    var d=new Shipment{At=ReadHex(r),Flight=DockGuid(r),Goods=ReadLot(r)};
                    if(d.Flight==Guid.Empty || r.BaseStream.Position!=data.Length)throw new InvalidDataException("对接清单错误");
                    return d;
                }
            }
            private static bool SameGoods(Lot a,Lot b)
            {
                if(a==null || b==null || a.Id!=b.Id || a.Passenger!=b.Passenger)return false;
                return a.Passenger?a.Rider==b.Rider:a.Item.Element==b.Item.Element && a.Item.Mass==b.Item.Mass;
            }
            private bool DispatchDock()
            {
                CheckLink();
                if(!linked || offer==null || peerAccept!=offer.Id || !DockReady() || staged!=null)return false;
                if(CurrentHead()!=head || !binding.PairedOrigin())throw new InvalidDataException("对接存档或归属变化");
                var ship=OwnContact(link.Own);
                if(MiningLock(ship))return false;
                if(offer.Passenger)return DispatchRider(ship);
                var actual=Lots(ship).FirstOrDefault(v=>v.Source==offer.Source && v.Bay==offer.Bay);
                if(actual!=null)actual.Id=offer.Id;
                if(!SameGoods(offer,actual)){
                    offer=null;Show("本地货物已变化，请重新提出转运");return false;
                }
                var next=Ledger.Read(durable.Encode(true));
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(LocalWorld);w.Write(RemoteWorld);w.Write(DockCode);WriteHex(w,link.At);
                    w.Write(peerFlight.ToByteArray());WriteLot(w,actual);
                    next.Cargo=s.ToArray();
                }
                CheckManifest(next.Cargo,false);
                next.Sent=checked(next.Sent+1);next.Previous=next.Id;next.Id=actual.Id;
                SaveTransfer("Dock",next.Id);
                committing=this;
                float before=actual.Bay.AmountStored;
                actual.Bay.storage.ConsumeIgnoringDisease(actual.Source);
                if(Math.Abs(before-actual.Bay.AmountStored-actual.Item.Mass)>0.005f)
                    throw new InvalidDataException("对接扣货失败");
                replica.OutgoingTech=null;
                BeginWrite(next);
                delivered=false;offer=null;forcePublication=true;
                Debug.Log("[Galaxy Dock] debited "+StackText(actual.Item)+" "+actual.Id);
                return true;
            }

            private Guid reroute;
            private float dockWarning;
            private bool ReceiveShipment()
            {
                var d=ReadShipment(waiting.Cargo);
                if(d.Goods.Id!=waiting.Id || waitingOffer!=null)throw new InvalidDataException("对接货物编号或载荷不匹配");
                if(!OnlineDock())return false;
                Clustercraft ship=null;
                if(SameGoods(approved,d.Goods) && approvedAt==d.At && approvedFlight==d.Flight)
                    ship=PublishedShips().SingleOrDefault(s=>ParkedHere(s,d.At) && s.GetComponent<FlightIdentity>().Flight==d.Flight.ToString());
                if(reroute!=Guid.Empty)ship=OwnContact(reroute);
                var bay=ParkedHere(ship,d.At)?AvailableBay(ship,d.Goods.Item):null;
                if(bay==null || MiningLock(ship)){
                    if(Time.realtimeSinceStartup>=dockWarning){
                        Show("货物待领取，请在原格 "+HexLabel(d.At)+" 选择停泊火箭并检查货仓过滤和容量");
                        dockWarning=Time.realtimeSinceStartup+12;
                    }
                    return false;
                }
                var v=d.Goods.Item;
                float before=bay.AmountStored;
                committing=this;
                bay.storage.AddElement(v.Element,v.Mass,v.Temp,v.Disease,v.Count,false,false);
                if(Math.Abs(bay.AmountStored-before-v.Mass)>0.005f)throw new InvalidDataException("对接入库失败，禁止确认");
                Debug.Log("[Galaxy Dock] credited "+StackText(v)+" "+waiting.Id);
                reroute=Guid.Empty;approved=null;forcePublication=true;
                return true;
            }
        }
    }
}
