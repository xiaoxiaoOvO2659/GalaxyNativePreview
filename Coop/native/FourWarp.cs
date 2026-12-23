using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // The original dispenser normally drains a Storage on the other asteroid.
    // In separate saves it must drain a local, serializable destination instead.
    [HarmonyPatch(typeof(WarpConduitReceiverConfig),"ConfigureBuildingTemplate")]
    private static class WarpInputs {
        private static void Postfix(GameObject go){
            foreach(float limit in new[]{1f,10f,100f}){
                var bin=go.AddComponent<Storage>();bin.showInUI=false;bin.capacityKg=limit;
            }
        }
    }
    [HarmonyPatch(typeof(WarpConduitSender),"FindPartner")]
    private static class SenderPartner {
        private static bool Prefix(){return !FourSave;}
    }
    [HarmonyPatch(typeof(WarpConduitReceiver),"FindPartner")]
    private static class ReceiverPartner {
        private static bool Prefix(WarpConduitReceiver __instance){
            if(!FourSave)return true;
            if(__instance.senderGasStorage==null){
                var bins=__instance.GetComponents<Storage>();
                __instance.SetStorage(bins[0],bins[1],bins[2]);
                Outputs(__instance,false);
                Gate(__instance,false);
            }
            return false;
        }
    }
    // The three vanilla outlets have separate output_conduit requirements.
    // Leaving alwaysDispense off while connected would couple unrelated pipes.
    private static void Outputs(Component endpoint,bool live){
        foreach(var d in endpoint.GetComponents<ConduitDispenser>())d.alwaysDispense=live;
        foreach(var d in endpoint.GetComponents<SolidConduitDispenser>())d.alwaysDispense=live;
    }
    private static void Gate(Component endpoint,bool open){
        if(endpoint==null)return;
        var op=endpoint.GetComponent<Operational>();
        if(endpoint is WarpConduitReceiver){
            var port=endpoint.GetComponent<ConduitDispenser>();
            if(port!=null && port.alwaysDispense!=open)Outputs(endpoint,open);
        }
        op.SetFlag(WarpConduitStatus.warpConnectedFlag,open);
        if(open)endpoint.GetComponent<KSelectable>().RemoveStatusItem(Db.Get().BuildingStatusItems.WarpConduitPartnerDisabled);
    }
    private static bool Studied(Component endpoint){return endpoint!=null && endpoint.GetComponent<Activatable>().IsActivated;}
    [HarmonyPatch(typeof(WarpPortal),"GetTargetWorldID")]
    private static class PairedDestination {
        private static bool Prefix(WarpPortal __instance,ref int __result){
            if(four==null)return true;
            int target=four.WarpTarget(__instance.GetMyWorldId());
            if(target<0)return true;
            __result=target;return false;
        }
    }
    private static bool NativeWarp(WarpPortal portal,bool start,WorkerBase worker){
        if(four==null || worker==null || !LocalScene(portal.GetMyWorldId()))return false;
        var target=four.WarpTarget(portal.GetMyWorldId());
        if(target>=0 && LocalScene(target))return true;
        var link=target<0?null:four.Lane(target);
        if(link==null || !link.CanWarp() || !Game.Instance.CanSave() || committing!=null){
            Show("传送暂停，请等待对方在线、接收器空闲且当前交割完成");
            if(!start)portal.CancelAssignment();
            return false;
        }
        if(start)return true;
        portal.StartCoroutine(link.PassPortal(portal,worker));
        return false;
    }
    private sealed partial class FourSession {
        private WarpConduitSender sender;
        private WarpConduitReceiver receiver;
        private WarpReceiver exit;
        private int warpFrom=-1,warpTo=-1;
        private float probe;
        internal void FailPortal(){damaged=true;Block("传送中断，请读入离站前存档");}
        internal int WarpTarget(int from){return from==warpFrom?warpTo:-1;}
        private static T[] Endpoints<T>() where T:Component{
            return UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        }
        private void WarpTick(){
            if(Time.realtimeSinceStartup>=probe){
                probe=Time.realtimeSinceStartup+4;
                var gen=SaveGame.Instance.GetComponent<WorldGenSpawner>();
                var ids=Endpoints<WarpConduitSender>().Select(x=>x.GetMyWorldId()).Concat(gen.GetSpawnables()
                    .Where(s=>s.spawnInfo.id==WarpConduitSenderConfig.ID).Select(s=>(int)Grid.WorldIdx[s.cell])).Distinct().ToArray();
                if(ids.Length==2 && ids.Any(x=>SeatOf(Mark,x)==me)){
                    gen.SpawnTag(WarpReceiverConfig.ID);gen.SpawnTag(WarpConduitReceiverConfig.ID);
                }
                int from=ids.Length==2?ids.FirstOrDefault(x=>SeatOf(Mark,x)==me):-1;
                if(!ids.Contains(from) || SeatOf(Mark,from)!=me)from=-1;
                if(warpFrom>=0 && warpFrom!=from){
                    Gate(sender,false);Gate(receiver,false);
                }
                warpFrom=from;warpTo=from<0?-1:ids.First(x=>x!=from);
                sender=Endpoints<WarpConduitSender>().FirstOrDefault(x=>x.GetMyWorldId()==from);
                receiver=Endpoints<WarpConduitReceiver>().FirstOrDefault(x=>x.GetMyWorldId()==from);
                exit=Endpoints<WarpReceiver>().FirstOrDefault(x=>x.GetMyWorldId()==from);
            }
            if(warpFrom<0)return;
            var lane=Lane(warpTo);
            if(SeatOf(Mark,warpTo)==me){
                // Both owners are now local. Route to the opposite native bins.
                if(sender!=null && sender.receiver==null){
                    var there=Endpoints<WarpConduitReceiver>().FirstOrDefault(x=>x.GetMyWorldId()==warpTo);
                    var other=Endpoints<WarpConduitSender>().FirstOrDefault(x=>x.GetMyWorldId()==warpTo);
                    if(there!=null && receiver!=null && other!=null){
                        ConnectLocal(sender,there);ConnectLocal(other,receiver);
                    }
                }
                return;
            }
            Gate(sender,Studied(sender) && lane!=null && lane.OnlineWarp(2));
            Gate(receiver,Studied(receiver) && lane!=null && lane.OnlineWarp(1));
        }
        private static void ConnectLocal(WarpConduitSender a,WarpConduitReceiver b){
            a.receiver=b;Outputs(b,true);
            foreach(var d in b.GetComponents<ConduitDispenser>())d.storage=d.conduitType==ConduitType.Gas?a.gasStorage:a.liquidStorage;
            foreach(var d in b.GetComponents<SolidConduitDispenser>())d.storage=a.solidStorage;
            WarpConduitStatus.UpdateWarpConduitsOperational(a.gameObject,b.gameObject);
        }
        internal int WarpFrom {get{return warpFrom;}}
        internal int WarpTo {get{return warpTo;}}
        internal WarpReceiver Exit {get{return exit;}}
        internal WarpConduitSender Sender {get{return sender;}}
        internal WarpConduitReceiver Receiver {get{return receiver;}}
        internal int PortStatus(int peer){
            if(warpFrom<0 || SeatOf(Mark,warpTo)!=peer || Frozen || ChangingOwner)return 0;
            int flags=Studied(sender)?1:0;
            if(Studied(receiver)){
                flags|=2;
                var stores=receiver.GetComponents<Storage>();
                for(int i=0;i<3;i++)if(stores[i].MassStored()==0)flags|=8<<i;
            }
            if(exit!=null && AccessTools.Field(typeof(WarpReceiver),"chore").GetValue(exit)==null)flags|=4;
            return flags;
        }
    }
    private sealed partial class PairRoom {
        private const int PipeCode=0x57415035,PortalCode=0x57414435;
        private int peerPorts,peerWorld=-1;
        private float nextPipe;
        private Carry warpCarry;
        private bool warpDressed;
        private static bool IsPipe(byte[] b){return b!=null && b.Length>=12 && BitConverter.ToInt32(b,8)==PipeCode;}
        private static bool IsPassage(byte[] b){return b!=null && b.Length>=12 && BitConverter.ToInt32(b,8)==PortalCode;}
        internal bool OnlineWarp(int flag){
            return fourLane && TradeReady && !four.Frozen && peerWorld>=0 && peerWorld==four.WarpTo &&
                Time.realtimeSinceStartup-lastContact<3 && (peerPorts&flag)!=0;
        }
        internal bool CanWarp(){return OnlineWarp(4) && IdleLane() && !SpeedControlScreen.Instance.IsPaused;}
        private void ReadPorts(BinaryReader reader){
            peerWorld=reader.ReadInt32();peerPorts=reader.ReadByte();
            if(peerPorts>63 || peerPorts!=0 && !PeerDestination(peerWorld))throw new IOException("传送器归属不匹配");
        }
        private void CheckWarpRoute(RouteIds route,bool inbound){
            if(!fourLane || !replica.FourHomes.Contains(route.From) && !replica.FourOwners.ContainsKey(route.From) ||
                !replica.FourHomes.Contains(route.To) && !replica.FourOwners.ContainsKey(route.To))throw new IOException("传送星球归属无效");
        }
        private static StackView[][] UnpackPipe(byte[] data,RouteIds route){
            using(var r=new BinaryReader(new MemoryStream(data,false))){
                r.BaseStream.Position=12;var parts=new StackView[3][];
                for(int i=0;i<3;i++){
                    var bytes=GetBytes(r,PairProtocol.FreightLimit);
                    if(bytes==null)continue;
                    var items=DecodeCargo(bytes,route.From,route.To);
                    if(items.Sum(x=>x.Mass)>new[]{1f,10f,100f}[i]+.001f || items.Any(x=>{
                        var el=ElementLoader.FindElementByHash(x.Element);
                        return i==0?!el.IsGas:i==1?!el.IsLiquid:!el.IsSolid && x.Extra==null;
                    }))throw new IOException("传送物质或容量不匹配");
                    parts[i]=items;
                }
                if(r.BaseStream.Position!=data.Length || parts.All(x=>x==null))throw new IOException("传送管道清单无效");
                return parts;
            }
        }
        private Ledger NewWarp(){
            var next=Ledger.Read(durable.Encode(true));
            next.Previous=next.Id;next.Id=Guid.NewGuid();next.Sent=checked(next.Sent+1);return next;
        }
        private void DispatchPipe(){
            if(!fourLane || !OnlineWarp(2) || !Studied(four.Sender) || !IdleLane(false) || committing!=null ||
                SpeedControlScreen.Instance.IsPaused || Time.realtimeSinceStartup<nextPipe)return;
            var a=four.Sender;var bins=new[]{a.gasStorage,a.liquidStorage,a.solidStorage};
            var route=CheckedRoute(four.WarpFrom,four.WarpTo,false);
            var take=new bool[3];
            for(int i=0;i<3;i++)take[i]=(peerPorts&(8<<i))!=0 && bins[i].MassStored()>0;
            if(!take.Any(x=>x))return;
            var next=NewWarp();
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
                w.Write(route.From);w.Write(route.To);w.Write(PipeCode);
                for(int i=0;i<3;i++)PutBytes(w,take[i]?EncodeCargo(bins[i],true,route):null);
                next.Cargo=stream.ToArray();
            }
            if(next.Cargo.Length>PairProtocol.FreightLimit-64)throw new IOException("传送物品属性超限");
            UnpackPipe(next.Cargo,route);
            if(CurrentHead()!=head)throw new IOException("传送记录已分叉");
            committing=this;
            for(int i=0;i<3;i++)if(take[i])DrainCargo(bins[i]);
            OutgoingOffer=null;delivered=false;BeginWrite(next);nextPipe=Time.realtimeSinceStartup+4;
            Debug.Log("[Galaxy Warp] pipes sent "+next.Id+" "+route);
        }
        private bool ArrivePipe(byte[] bytes){
            var route=ReadRoute(bytes,true);
            if(!OnlineWarp(1) || !Studied(four.Receiver) || route.To!=four.WarpFrom || route.From!=four.WarpTo)return false;
            var parts=UnpackPipe(bytes,route);
            var bins=four.Receiver.GetComponents<Storage>();
            for(int i=0;i<3;i++)if(parts[i]!=null && bins[i].MassStored()!=0)return false;
            committing=this;
            for(int i=0;i<3;i++)if(parts[i]!=null){
                foreach(var stack in parts[i])PutCargo(bins[i],Grid.PosToCell(four.Receiver),stack);
                if(Math.Abs(bins[i].MassStored()-parts[i].Sum(x=>x.Mass))>.001f)throw new IOException("接收器入库异常");
            }
            Debug.Log("[Galaxy Warp] pipes received "+waiting.Id+" "+route);
            return true;
        }
        internal System.Collections.IEnumerator PassPortal(WarpPortal source,WorkerBase worker){
            yield return SequenceUtil.WaitForEndOfFrame;
            if(source==null || worker==null)yield break;
            try{
                if(!CanWarp() || committing!=null || !Game.Instance.CanSave() || worker.HasTag(GameTags.Dying) ||
                    worker.HasTag(GameTags.Dead) || worker.GetMyWorldId()!=four.WarpFrom){
                    source.CancelAssignment();Show("未离站，等待接收端重新就绪");yield break;
                }
                var m=worker.GetComponent<MinionIdentity>();
                var route=CheckedRoute(four.WarpFrom,four.WarpTo,false);
                var load=CaptureCarry(m);
                var next=NewWarp();var knowledge=CaptureKnowledge(next.Id);
                SaveTransfer("BeforeWarp",next.Id);
                committing=this;
                worker.StopWork();
                RemoveCarry(m);
                var tmp=Util.KInstantiate(Assets.GetPrefab(PioneerLanderConfig.ID),m.transform.position);
                tmp.SetActive(true);
                try{
                    var box=tmp.GetComponent<MinionStorage>();
                    box.SerializeMinion(m.gameObject);
                    var person=box.GetStoredMinionInfo().Single();
                    var bytes=PersonBytes(person.serializedMinion.Get().GetComponent<StoredMinionIdentity>());
                    using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
                        w.Write(route.From);w.Write(route.To);w.Write(PortalCode);
                        WriteDetail(w,load);w.Write(bytes.Length);w.Write(bytes);next.Cargo=stream.ToArray();
                    }
                    CheckManifest(next.Cargo,false);
                    box.DeleteStoredMinion(person.id);
                }finally{Util.KDestroyGameObject(tmp);}
                OutgoingOffer=knowledge;BeginWrite(next);delivered=false;
                Debug.Log("[Galaxy Warp] passenger sent "+next.Id+" "+route);
            }catch(Exception e){
                if(committing==this)four.FailPortal();
                else source.CancelAssignment();
                FourError(e);
            }
        }
        private bool ArrivePortal(byte[] bytes){
            var route=ReadRoute(bytes,true);
            if(route.To!=four.WarpFrom || route.From!=four.WarpTo || four.Exit==null ||
               (four.PortStatus(peerSeat)&4)==0 || waitingOffer==null)return false;
            using(var r=new CrewReader(bytes)){
                r.SkipBytes(12);var load=ReadDetail<Carry>(r);
                int n=r.ReadInt32();
                if(n<1 || n!=bytes.Length-r.Position)throw new IOException("传送人员记录不完整");
                committing=this;
                using(var reader=new CrewReader(r.ReadBytes(n))){
                    var stored=ReadPerson(reader);
                    arriving=MinionStorage.DeserializeMinion(stored,Grid.CellToPos(Grid.PosToCell(four.Exit),CellAlignment.Bottom,Grid.SceneLayer.Move));
                }
                warpCarry=load;warpDressed=false;
            }
            Debug.Log("[Galaxy Warp] passenger arrived "+waiting.Id+" "+route);
            return true;
        }
        private bool FinishPortal(){
            if(arriving==null || four.Exit==null || arriving.GetMyWorldId()!=four.WarpFrom)throw new IOException("传送接收器已失效");
            if(!warpDressed){
                RestoreCarry(arriving.GetComponent<MinionIdentity>(),warpCarry);
                four.Exit.ReceiveWarpedDuplicant(arriving.GetComponent<WorkerBase>());
                warpDressed=true;saveAfter=Time.realtimeSinceStartup+.5f;return false;
            }
            warpCarry=null;return true;
        }
    }
 }
}
