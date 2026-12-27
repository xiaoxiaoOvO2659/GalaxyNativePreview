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
            if(!FourSave)return true;
            __result=four==null?-1:four.WarpTarget(__instance.GetMyWorldId());
            return false;
        }
    }
    // Vanilla Discover and the deferred camera callback dereference the
    // returned world immediately. Never ask for the first receiver on the map.
    [HarmonyPatch]
    private static class WarpDiscovery {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
            foreach(var m in AccessTools.GetDeclaredMethods(typeof(WarpPortal)))
                if(m.Name=="Discover" || m.Name.StartsWith("<Discover>"))yield return m;
        }
        private static bool Prefix(WarpPortal __instance){
            if(!FourSave)return true;
            int id=__instance.GetMyWorldId();
            if(!LocalScene(id) || four==null)return false;
            int target=four.WarpTarget(id);
            if(target>=0 && ClusterManager.Instance.GetWorld(target)!=null)return true;
            Show("传送器配对尚未确认，请稍后再试");return false;
        }
    }
    private static WarpReceiver PairedExit(WarpReceiver[] all,int from,int to){
        if(to<0 || from==to)return null;
        var exits=all.Where(x=>x!=null && x.GetMyWorldId()==to).ToArray();
        return exits.Length==1 && AccessTools.Field(typeof(WarpReceiver),"chore").GetValue(exits[0])==null?exits[0]:null;
    }
    private static bool MatchingExit(int from,int to){
        return PairedExit(UnityEngine.Object.FindObjectsByType<WarpReceiver>(FindObjectsSortMode.None),from,to)!=null;
    }
    // A vanilla warp asteroid can still contain a third person receiver.
    // Keep the original coroutine, but constrain both lookup paths to the paired world.
    [HarmonyPatch(typeof(WarpPortal),"Warp")]
    private static class WarpExitFilter {
        private static WarpReceiver[] Candidates(WarpReceiver[] all,WarpPortal portal){
            if(!FourSave)return all;
            int id=portal.GetMyWorldId();
            var dest=PairedExit(all,id,four==null?-1:four.WarpTarget(id));
            return dest==null?new WarpReceiver[0]:new[]{dest};
        }
        private static WarpReceiver Fallback(WarpReceiver original,WarpPortal portal){
            if(!FourSave)return original;
            return Candidates(UnityEngine.Object.FindObjectsByType<WarpReceiver>(FindObjectsSortMode.None),portal).FirstOrDefault();
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code){
            foreach(var i in code){
                yield return i;
                var f=i.operand as System.Reflection.MethodInfo;
                if(f==null || f.DeclaringType!=typeof(UnityEngine.Object))continue;
                bool list=f.Name=="FindObjectsByType" && f.ReturnType==typeof(WarpReceiver[]);
                if(!list && !(f.Name=="FindFirstObjectByType" && f.ReturnType==typeof(WarpReceiver)))continue;
                yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
                yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(WarpExitFilter),list?"Candidates":"Fallback"));
            }
        }
    }
    private static bool NativeWarp(WarpPortal portal,bool start,WorkerBase worker){
        if(four==null || worker==null || !LocalScene(portal.GetMyWorldId()))return false;
        var target=four.WarpTarget(portal.GetMyWorldId());
        if(target>=0 && LocalScene(target)){
            if(MatchingExit(portal.GetMyWorldId(),target))return true;
            Show("传送接收器缺失、重复或忙碌，未发送复制人");
            if(!start)portal.CancelAssignment();
            return false;
        }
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
        private bool linkedHere;
        private float probe;
        internal void FailPortal(){damaged=true;Block("传送中断，请读入离站前存档");}
        internal int WarpTarget(int from){
            if(from<0 || warpFrom<0 || warpTo<0 || SeatOf(Mark,from)!=me)return -1;
            return from==warpFrom?warpTo:from==warpTo?warpFrom:-1;
        }
        private static T[] Endpoints<T>() where T:Component{
            return UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        }
        private void WarpTick(){
            if(Time.realtimeSinceStartup>=probe || (warpFrom>=0 &&
                (SeatOf(Mark,warpFrom)!=me || linkedHere!=(SeatOf(Mark,warpTo)==me)))){
                probe=Time.realtimeSinceStartup+4;
                var gen=SaveGame.Instance.GetComponent<WorldGenSpawner>();
                var ids=Endpoints<WarpConduitSender>().Select(x=>x.GetMyWorldId()).Concat(gen.GetSpawnables()
                    .Where(s=>s.spawnInfo.id==WarpConduitSenderConfig.ID && Grid.IsValidCell(s.cell)).Select(s=>(int)Grid.WorldIdx[s.cell]))
                    .Where(x=>x>=0 && ClusterManager.Instance.GetWorld(x)!=null).Distinct().OrderBy(x=>x).ToArray();
                if(ids.Length==2 && ids.Any(x=>SeatOf(Mark,x)==me)){
                    gen.SpawnTag(WarpReceiverConfig.ID);gen.SpawnTag(WarpConduitReceiverConfig.ID);
                }
                int from=ids.Length==2?ids.Where(x=>SeatOf(Mark,x)==me).DefaultIfEmpty(-1).First():-1;
                int to=from<0?-1:ids.First(x=>x!=from);
                bool local=from>=0 && SeatOf(Mark,to)==me;
                if(warpFrom>=0 && (warpFrom!=from || warpTo!=to || linkedHere!=local)){
                    Gate(sender,false);Gate(receiver,false);
                    if(linkedHere){
                        DisconnectLocal(sender,receiver);
                        var oldSender=Endpoints<WarpConduitSender>().FirstOrDefault(x=>x.GetMyWorldId()==warpTo);
                        var oldReceiver=Endpoints<WarpConduitReceiver>().FirstOrDefault(x=>x.GetMyWorldId()==warpTo);
                        Gate(oldSender,false);Gate(oldReceiver,false);
                        DisconnectLocal(oldSender,oldReceiver);
                    }
                }
                warpFrom=from;warpTo=to;linkedHere=local;
                sender=Endpoints<WarpConduitSender>().FirstOrDefault(x=>x.GetMyWorldId()==from);
                receiver=Endpoints<WarpConduitReceiver>().FirstOrDefault(x=>x.GetMyWorldId()==from);
                var exits=Endpoints<WarpReceiver>().Where(x=>x.GetMyWorldId()==from).ToArray();
                exit=exits.Length==1?exits[0]:null;
                if(local){
                    var other=Endpoints<WarpConduitSender>().FirstOrDefault(x=>x.GetMyWorldId()==to);
                    var there=Endpoints<WarpConduitReceiver>().FirstOrDefault(x=>x.GetMyWorldId()==to);
                    ConnectLocal(sender,there);ConnectLocal(other,receiver);
                }else if(from>=0){
                    DisconnectLocal(sender,receiver);
                }
            }
            if(warpFrom<0)return;
            if(Disputed(warpFrom) || Disputed(warpTo)){Gate(sender,false);Gate(receiver,false);probe=0;return;}
            var lane=Lane(warpTo);
            if(SeatOf(Mark,warpTo)==me)return;
            Gate(sender,Studied(sender) && lane!=null && lane.OnlineWarp(2));
            Gate(receiver,Studied(receiver) && lane!=null && lane.OnlineWarp(1));
        }
        private static void BindBins(WarpConduitReceiver b,Storage gas,Storage liquid,Storage solid){
            b.senderGasStorage=gas;b.senderLiquidStorage=liquid;b.senderSolidStorage=solid;
            foreach(var d in b.GetComponents<ConduitDispenser>())d.storage=d.conduitType==ConduitType.Gas?gas:liquid;
            foreach(var d in b.GetComponents<SolidConduitDispenser>())d.storage=solid;
        }
        private static void DisconnectLocal(WarpConduitSender a,WarpConduitReceiver b){
            if(a!=null)a.receiver=null;
            if(b==null)return;
            var bins=b.GetComponents<Storage>();
            BindBins(b,bins[0],bins[1],bins[2]);
        }
        private static void ConnectLocal(WarpConduitSender a,WarpConduitReceiver b){
            if(a==null || b==null){Gate(a,false);Gate(b,false);return;}
            var bins=b.GetComponents<Storage>();
            if(bins.Any(x=>x.MassStored()>0)){
                // Finish dispensing already committed inbound packets first.
                Gate(a,false);Gate(b,Studied(b));return;
            }
            a.receiver=b;
            BindBins(b,a.gasStorage,a.liquidStorage,a.solidStorage);
            WarpConduitStatus.UpdateWarpConduitsOperational(a.gameObject,b.gameObject);
            Outputs(b,Studied(a) && Studied(b));
        }
        internal int WarpFrom {get{return warpFrom;}}
        internal int WarpTo {get{return warpTo;}}
        internal WarpReceiver Exit {get{return exit;}}
        internal WarpConduitSender Sender {get{return sender;}}
        internal WarpConduitReceiver Receiver {get{return receiver;}}
        internal int PortStatus(int peer){
            if(warpFrom<0 || Disputed(warpFrom) || Disputed(warpTo) || SeatOf(Mark,warpTo)!=peer || Frozen || ChangingOwner)return 0;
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
        private float incomingXp;
        private int incomingPoints;
        private static int CheckTraining(StoredMinionIdentity stored,int? expected){
            float xp=stored.TotalExperienceGained;
            if(float.IsInfinity(xp) || float.IsNaN(xp) || xp<0)throw new InvalidDataException("传送经验值无效");
            // Native CopyMinion skips RestoreResume entirely when this map is null.
            if(stored.MasteryBySkillID==null)stored.MasteryBySkillID=new Dictionary<string,bool>();
            int unspent=MinionResume.CalculateTotalSkillPointsGained(xp)-stored.MasteryBySkillID.Count(k=>k.Value)
                +(stored.grantedSkillIDs==null?0:stored.grantedSkillIDs.Count);
            if(expected.HasValue && expected.Value!=unspent)throw new InvalidDataException("传送前技能点不匹配，暂停交割");
            return unspent;
        }
        private void VerifyTraining(){
            var r=arriving.GetComponent<MinionResume>();
            if(r.TotalExperienceGained<incomingXp)
                r.RestoreResume(r.MasteryBySkillID,r.AptitudeBySkillGroup,r.GrantedSkillIDs,incomingXp);
            if(r.AvailableSkillpoints<incomingPoints || r.TotalExperienceGained<incomingXp)
                throw new IOException("传送后技能点未完整恢复，暂停交割");
        }
        private bool warpDressed;
        private static bool IsPipe(byte[] b){return b!=null && b.Length>=12 && BitConverter.ToInt32(b,8)==PipeCode;}
        private static bool IsPassage(byte[] b){return b!=null && b.Length>=12 && BitConverter.ToInt32(b,8)==PortalCode;}
        internal bool OnlineWarp(int flag){
            return fourLane && TradeReady && !four.Frozen && !four.Disputed(four.WarpFrom) && !four.Disputed(four.WarpTo) && peerWorld>=0 && peerWorld==four.WarpTo &&
                Time.realtimeSinceStartup-lastContact<3 && (peerPorts&flag)!=0;
        }
        internal bool CanWarp(){return OnlineWarp(4) && IdleLane() && !SpeedControlScreen.Instance.IsPaused;}
        private bool invalidPortNotice;
        private void ReadPorts(BinaryReader reader){
            peerWorld=reader.ReadInt32();peerPorts=reader.ReadByte();
            // Availability is refreshed every frame. An old endpoint must not
            // quarantine an unrelated delivery or acknowledge a transfer.
            if(peerPorts<=63 && (peerPorts==0 || peerWorld>=0 && PeerDestination(peerWorld))){
                if(peerPorts!=0)invalidPortNotice=false;
                return;
            }
            peerWorld=-1;peerPorts=0;
            if(!invalidPortNotice){
                invalidPortNotice=true;
                Debug.LogWarning("[Galaxy Warp] ignoring stale port advertisement");
                Show("传送器归属暂未确认，仅暂停该路线，正在自动核对");
            }
        }
        private void CheckWarpRoute(RouteIds route,bool inbound){
            if(!fourLane || !replica.FourHomes.Contains(route.From) && !replica.FourOwners.ContainsKey(route.From) ||
                !replica.FourHomes.Contains(route.To) && !replica.FourOwners.ContainsKey(route.To))throw new IOException("传送星球归属无效");
        }
        private static StackView[][] UnpackPipe(byte[] data,RouteIds route,List<int> errors=null){
            using(var r=new BinaryReader(new MemoryStream(data,false))){
                r.BaseStream.Position=12;var parts=new StackView[3][];
                for(int i=0;i<3;i++){
                    var bytes=GetBytes(r,PairProtocol.FreightLimit);
                    if(bytes==null)continue;
                    int offset=parts.Where(p=>p!=null).Sum(p=>p.Length)+(errors==null?0:errors.Count);
                    var items=ParseGoods(bytes,route.From,route.To,errors,offset);
                    if(items.Length==0)continue;
                    if(items.Sum(x=>x.Mass)>new[]{1f,10f,100f}[i]+.001f || items.Any(x=>{
                        var el=ElementLoader.FindElementByHash(x.Element);
                        return i==0?!el.IsGas:i==1?!el.IsLiquid:!el.IsSolid && x.Extra==null;
                    }))throw new IOException("传送物质或容量不匹配");
                    parts[i]=items;
                }
                if(r.BaseStream.Position!=data.Length || (parts.All(x=>x==null) && (errors==null || errors.Count==0)))throw new IOException("传送管道清单无效");
                return parts;
            }
        }
        private Ledger NewWarp(){
            var next=Ledger.Read(durable.Encode(true));
            next.Previous=next.Id;next.Id=Guid.NewGuid();next.Sent=checked(next.Sent+1);return next;
        }
        private string lastContentBlock;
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
                bool any=false,blocked=false;
                for(int i=0;i<3;i++){
                    byte[] payload=null;
                    if(take[i]){
                        try{payload=EncodeCargo(bins[i],true,route);any=true;}
                        catch(InvalidDataException ex){
                            take[i]=false;blocked=true;
                            if(lastContentBlock!=ex.Message){
                                Show("传送器保留不兼容货物 · "+ex.Message);
                                Debug.LogWarning("[Galaxy Warp] retained "+ex.Message);lastContentBlock=ex.Message;
                            }
                        }
                    }
                    PutBytes(w,payload);
                }
                if(!blocked)lastContentBlock=null;
                if(!any){nextPipe=Time.realtimeSinceStartup+4;return;}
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
            CheckWarpRoute(route,true);
            var errors=new RowErrors();
            StackView[][] parts;
            try{parts=UnpackPipe(bytes,route,errors);}
            catch(Exception ex){return ReviewEntireShipment(ex);}
            var bins=four.Receiver.GetComponents<Storage>();
            if((choiceGoods!=2 && choiceGoods!=3) || errors.Count==0)
                for(int i=0;i<3;i++)if(parts[i]!=null && bins[i].MassStored()!=0)return false;
            if(!ApproveGoods(errors,parts.Where(p=>p!=null).Sum(p=>p.Length)))return false;
            if(discarding || onlyDeferred){committing=this;return true;}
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
                var resume=m.GetComponent<MinionResume>();
                float xp=resume.TotalExperienceGained;
                int unspent=resume.AvailableSkillpoints;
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
                    var passenger=person.serializedMinion.Get().GetComponent<StoredMinionIdentity>();
                    passenger.TotalExperienceGained=xp;
                    CheckTraining(passenger,unspent);
                    var bytes=PersonBytes(passenger);
                    Debug.Log("[Galaxy Warp] departure xp="+xp+" available="+unspent);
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
                if(committing==this){four.FailPortal();FourError(e);}
                else{
                    source.CancelAssignment();
                    if(ViewFault(e))PauseInvalidTransfer(e);else throw;
                }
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
                    var id=stored.GetComponent<StoredMinionIdentity>();
                    incomingXp=id.TotalExperienceGained;incomingPoints=CheckTraining(id,null);
                    arriving=MinionStorage.DeserializeMinion(stored,Grid.CellToPos(Grid.PosToCell(four.Exit),CellAlignment.Bottom,Grid.SceneLayer.Move));
                }
                VerifyTraining();
                Debug.Log("[Galaxy Warp] arrival xp="+incomingXp+" available="+incomingPoints);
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
            VerifyTraining();warpCarry=null;return true;
        }
    }
 }
}
