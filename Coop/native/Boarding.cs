using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // A proposal carries no character state or knowledge. Once accepted the durable
            // manifest uses the same ticket and chunked path as a crewed rocket landing.
            private const int BoardCode=-23101;
            private static bool IsBoard(byte[] bytes)
            {
                return bytes!=null && bytes.Length>=12 && BitConverter.ToInt32(bytes,8)==BoardCode;
            }
            private static void WriteRider(BinaryWriter w,Lot proposal)
            {
                w.Write(proposal.Id.ToByteArray());
                w.Write(proposal.Rider);
            }
            private static Lot ReadRider(BinaryReader r)
            {
                var l=new Lot{Id=DockGuid(r),Rider=r.ReadString()};
                if(l.Id==Guid.Empty || string.IsNullOrWhiteSpace(l.Rider) || Plain(l.Rider)!=l.Rider)
                    throw new InvalidDataException("换乘人员标识错误");
                return l;
            }
            private static Shipment ReadBoard(byte[] bytes)
            {
                if(!IsBoard(bytes) || bytes.Length>CabinLimit-16)throw new InvalidDataException("换乘数据无效");
                using(var r=new CrewReader(bytes)){
                    r.SkipBytes(12);
                    var info=new Shipment{At=ReadHex(r),Flight=DockGuid(r),Goods=ReadRider(r)};
                    int length=r.ReadInt32();
                    if(info.Flight==Guid.Empty || length<2)throw new InvalidDataException("换乘目标或行李错误");
                    r.SkipBytes(length);
                    length=r.ReadInt32();
                    if(length<=0 || length!=bytes.Length-r.Position)throw new InvalidDataException("换乘人员数据不完整");
                    return info;
                }
            }
            private Shipment pendingRider;
            private Carry boardingLoad;
            private Clustercraft boardingShip;
            private bool dressed;
            private static AssignmentGroupController Roster(Clustercraft ship)
            {
                var m=ship.ModuleInterface.GetPassengerModule();
                return m==null?null:m.GetComponent<AssignmentGroupController>();
            }
            private static MinionIdentity[] Passengers(Clustercraft ship)
            {
                var inside=ship.ModuleInterface.GetInteriorWorld();
                if(inside==null || Roster(ship)==null)return new MinionIdentity[0];
                return Components.LiveMinionIdentities.GetWorldItems(inside.id)
                    .Where(p=>p!=null && p.GetMyWorldId()==inside.id && p.assignableProxy.Get()!=null &&
                        !string.IsNullOrWhiteSpace(Plain(p.name))).ToArray();
            }
            private static int EntryCell(Clustercraft ship,out string reason)
            {
                reason="没有可用舱室";
                var module=ship.ModuleInterface.GetPassengerModule();
                if(module==null || Roster(ship)==null)return -1;
                var door=module.GetComponent<ClustercraftExteriorDoor>();
                if(door==null || !door.HasTargetWorld() || door.GetInteriorDoor()==null)return -1;
                var room=door.GetTargetWorld();
                if(room==null || room!=ship.ModuleInterface.GetInteriorWorld())return -1;
                // Match ClustercraftExteriorDoor.FerryMinion. The target is local, never a peer's Grid cell.
                int cell=Grid.PosToCell(door.GetInteriorDoor().transform.position+Vector3.left*3f);
                reason="舱门被阻挡";
                if(!Grid.IsValidCell(cell) || !InWorld(room,cell) || Grid.Solid[cell] ||
                    !InWorld(room,Grid.CellAbove(cell)) || Grid.Solid[Grid.CellAbove(cell)])return -1;
                reason="";return cell;
            }
            private static bool CanReceiveLot(Clustercraft ship,Lot l,out string reason)
            {
                return l.Passenger?EntryCell(ship,out reason)>=0:FindBay(ship,l.Item,out reason)!=null;
            }
            private static void RemoveCarry(MinionIdentity m,Carry load)
            {
                // The origin cabin survives. Native proxy cleanup alone would drop gear on its floor.
                foreach(var eq in WornBy(m)){
                    m.GetEquipment().Unequip(eq);
                    foreach(var pocket in eq.GetComponents<Storage>())pocket.ConsumeAllIgnoringDisease();
                    Util.KDestroyGameObject(eq.gameObject);
                }
                // Native bionic monitors move these bins into StoredMinion during serialization.
                foreach(var store in m.GetComponents<Storage>())
                    if(!load.NativeBody || !bodyStores.Contains(store.storageID))store.ConsumeAllIgnoringDisease();
            }
            private bool DispatchRider(Clustercraft ship)
            {
                var m=Passengers(ship).SingleOrDefault(p=>p.gameObject==offer.Source);
                Contact target;
                if(m==null || Plain(m.name)!=offer.Rider || !fleet.TryGetValue(link.Other,out target) || !target.Cabin){
                    offer=null;Show("人员或舱室已变化，换乘取消");return false;
                }
                Carry load;
                try{load=CaptureCarry(m,true);}
                catch(InvalidDataException e){offer=null;Show("请先卸下无法转移的随身物品 "+e.Message);return false;}
                var next=Ledger.Read(durable.Encode(true));
                next.Previous=next.Id;next.Sent=checked(next.Sent+1);next.Id=offer.Id;
                if(next.Id==next.Previous || next.Id==next.Receipt)throw new InvalidDataException("换乘编号已使用");
                var knowledge=CaptureKnowledge(next.Id);
                SaveTransfer("Boarding",next.Id);
                committing=this;
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(LocalWorld);w.Write(RemoteWorld);w.Write(BoardCode);
                    WriteHex(w,link.At);w.Write(peerFlight.ToByteArray());WriteRider(w,offer);
                    WriteDetail(w,load);
                    var group=Roster(ship);
                    var proxy=m.assignableProxy.Get();
                    if(group.CheckMinionIsMember(proxy))group.SetMember(proxy,false);
                    RemoveCarry(m,load);
                    var temp=Util.KInstantiate(Assets.GetPrefab(PioneerLanderConfig.ID),m.transform.position);
                    temp.SetActive(true);
                    try{
                        var box=temp.GetComponent<MinionStorage>();
                        box.SerializeMinion(m.gameObject);
                        var stored=box.GetStoredMinionInfo().Single();
                        var bytes=PersonBytes(stored.serializedMinion.Get().GetComponent<StoredMinionIdentity>(),load.NativeBody);
                        w.Write(bytes.Length);w.Write(bytes);
                        next.Cargo=s.ToArray();CheckManifest(next.Cargo,false);
                        RetireStored(box,stored);
                    }finally{Util.KDestroyGameObject(temp);}
                }
                replica.OutgoingTech=knowledge;
                BeginWrite(next);
                delivered=false;offer=null;forcePublication=true;
                Debug.Log("[Galaxy Boarding] departed "+next.Id+" bytes="+next.Cargo.Length);
                return true;
            }
            private bool ReceiveRider(byte[] bytes)
            {
                var d=ReadBoard(bytes);
                if(d.Goods.Id!=waiting.Id || waitingOffer==null)throw new InvalidDataException("换乘交割或知识快照缺失");
                pendingRider=d;
                if(!OnlineDock())return false;
                Clustercraft ship=null;
                if(SameGoods(approved,d.Goods) && approvedAt==d.At && approvedFlight==d.Flight)
                    ship=PublishedShips().SingleOrDefault(s=>ParkedHere(s,d.At) && s.GetComponent<FlightIdentity>().Flight==d.Flight.ToString());
                if(reroute!=Guid.Empty)ship=OwnContact(reroute);
                string reason;
                int cell=ParkedHere(ship,d.At)?EntryCell(ship,out reason):-1;
                if(cell<0 || MiningLock(ship)){
                    if(Time.realtimeSinceStartup>=dockWarning){
                        Show(d.Goods.Rider+" 等待登船，请在原格 "+HexLabel(d.At)+" 选择本方载人火箭接收");
                        dockWarning=Time.realtimeSinceStartup+12;
                    }
                    return false;
                }
                using(var r=new CrewReader(bytes)){
                    r.SkipBytes(36);ReadRider(r);
                    var carry=ReadDetail<Carry>(r);
                    var person=r.ReadBytes(r.ReadInt32());
                    committing=this;
                    using(var src=new CrewReader(person)){
                        var stored=ReadPerson(src,carry.NativeBody);
                        if(Plain(stored.GetComponent<StoredMinionIdentity>().storedName)!=d.Goods.Rider)
                            throw new InvalidDataException("乘员与换乘申请不一致");
                        arriving=MinionStorage.DeserializeMinion(stored,Grid.CellToPos(cell,CellAlignment.Bottom,Grid.SceneLayer.Move));
                    }
                    boardingShip=ship;boardingLoad=carry;dressed=false;
                }
                reroute=Guid.Empty;approved=null;forcePublication=true;
                Debug.Log("[Galaxy Boarding] arrived "+waiting.Id+" W"+arriving.GetMyWorldId());
                return true;
            }
            private bool FinishBoarding()
            {
                if(arriving==null || boardingShip==null || boardingShip.ModuleInterface.GetInteriorWorld()==null ||
                    arriving.GetMyWorldId()!=boardingShip.ModuleInterface.GetInteriorWorld().id)
                    throw new InvalidDataException("换乘目标舱室已变化");
                var m=arriving.GetComponent<MinionIdentity>();
                var group=Roster(boardingShip);
                if(!dressed){
                    group.SetMember(m.assignableProxy.Get(),true);
                    RestoreCarry(m,boardingLoad);
                    dressed=true;saveAfter=Time.realtimeSinceStartup+0.5f;
                    return false;
                }
                if(!group.CheckMinionIsMember(m.assignableProxy.Get()) || !Passengers(boardingShip).Contains(m))
                    throw new InvalidDataException("换乘人员未登记为目标火箭乘员");
                return true;
            }
        }
    }
}
