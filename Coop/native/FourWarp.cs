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
    private static readonly float[] NativeLimit={1,10,100},PipeLimit={60,600,200};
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
        if(link==null || !link.CanPass(portal.GetMyWorldId()) || !Game.Instance.CanSave() || committing!=null){
            Show("传送暂停，请等待对方在线、接收器空闲且当前交割完成");
            if(!start)portal.CancelAssignment();
            return false;
        }
        if(start)return true;
        portal.StartCoroutine(link.PassPortal(portal,worker));
        return false;
    }
    private sealed partial class FourSession {
        internal sealed class WarpNode {
            internal bool? Buffered;
            internal void Configure(bool enabled){
                if(Buffered==enabled)return;
                var caps=enabled?PipeLimit:NativeLimit;
                if(Sender!=null){
                    Sender.gasStorage.capacityKg=caps[0];Sender.liquidStorage.capacityKg=caps[1];Sender.solidStorage.capacityKg=caps[2];
                    foreach(var c in Sender.GetComponents<ConduitConsumer>())
                        if(c.storage==Sender.gasStorage || c.storage==Sender.liquidStorage)c.capacityKG=c.storage.capacityKg;
                }
                if(Receiver!=null){
                    var stores=Receiver.GetComponents<Storage>();
                    for(int i=0;i<3;i++)stores[i].capacityKg=enabled?2*caps[i]:caps[i];
                    // Native dispensers keep emptied chunks for reuse. Each
                    // transactional arrival appends separate chunks, so retire
                    // only empty local fluid shells when refreshing this node.
                    if(enabled)for(int i=0;i<2;i++){
                        var bin=stores[i];
                        for(int j=bin.items.Count-1;j>=0;j--){
                            var item=bin.items[j];
                            if(item==null || item.GetComponent<SubstanceChunk>()==null)continue;
                            var el=item.GetComponent<PrimaryElement>();
                            if(el==null || !el.KeepZeroMassObject || el.Mass!=0f)continue;
                            el.KeepZeroMassObject=false;
                            bin.ConsumeIgnoringDisease(item);
                        }
                    }
                }
                Buffered=enabled;
            }
            internal int From,To;
            internal bool Local;
            internal WarpConduitSender Sender;
            internal WarpConduitReceiver Receiver;
            internal WarpReceiver Exit;
        }
        internal WarpNode[] warpNodes=new WarpNode[0];
        private float probe;
        private bool badWarpPairs;
        internal void FailPortal(){damaged=true;Block("传送中断，请读入离站前存档");}
        internal WarpNode NodeAt(int from){
            if(from>=0 && SeatOf(Mark,from)==me)
                foreach(var node in warpNodes)if(node.From==from)return node;
            return null;
        }
        internal int WarpTarget(int from){
            var node=NodeAt(from);
            return node==null?-1:node.To;
        }
        private static T[] Endpoints<T>() where T:Component{
            return UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        }
        private int[] scanned133,route133;
        private int[] WarpWorlds(WorldGenSpawner gen,WarpConduitSender[] senders){
            scanned133=null;
            if(Mark.FourWarpPairs!=null){
                if(WarpPairs.Valid(WarpEligible110(Mark),Mark.FourWarpPairs))return Mark.FourWarpPairs;
                if(!badWarpPairs){
                    badWarpPairs=true;
                    Show("传送器配对与存档不符，仅暂停该路线");
                }
                return new int[0];
            }
            // Legacy saves only ever knew one physical pair. Never infer two
            // edges by sorting four IDs, even if custom worlds added extras.
            var ids=senders.Select(x=>x.GetMyWorldId()).Concat(gen.GetSpawnables()
                .Where(s=>s.spawnInfo.id==WarpConduitSenderConfig.ID && Grid.IsValidCell(s.cell)).Select(s=>(int)Grid.WorldIdx[s.cell]))
                .Where(x=>x>=0 && ClusterManager.Instance.GetWorld(x)!=null).Distinct().OrderBy(x=>x).ToArray();
            scanned133=ids;
            // Do not require a simulated copy of the peer world. Only advertise
            // our real sender. OnlinePorts still requires a live reciprocal sample.
            var homes=Mark.FourHomes;
            if(ids.Length==1 && WarpPairs.SingleLocal(homes,Mark.FourWarpPairs,ids,ids[0]) &&
               Mark.ReservePairs==null && SeatOf(Mark,ids[0])==me &&
               senders.Any(s=>s.GetMyWorldId()==ids[0])){
                int to=WarpPairs.To(homes,ids[0]);
                if(ClusterManager.Instance.GetWorld(to)!=null && SeatOf(Mark,to)==1-me)return homes;
            }
            if(ids.Length>2 && !badWarpPairs){
                badWarpPairs=true;
                Show("传送器配对与存档不符，仅暂停该路线");
            }
            return ids.Length==2?ids:new int[0];
        }
        private void RefreshWarp(){
            var gen=SaveGame.Instance.GetComponent<WorldGenSpawner>();
            var sends=Endpoints<WarpConduitSender>();
            var ids=WarpWorlds(gen,sends);
            route133=ids;
            var mine=ids.Where(id=>SeatOf(Mark,id)==me).ToArray();
            foreach(var old in warpNodes){
                if(mine.Contains(old.From) && WarpPairs.To(ids,old.From)==old.To && old.Local==mine.Contains(old.To))continue;
                Gate(old.Sender,false);Gate(old.Receiver,false);
                DisconnectLocal(old.Sender,old.Receiver);
            }
            if(mine.Length==0){warpNodes=new WarpNode[0];return;}
            gen.SpawnTag(WarpReceiverConfig.ID);gen.SpawnTag(WarpConduitReceiverConfig.ID);
            var receives=Endpoints<WarpConduitReceiver>();
            var exits=Endpoints<WarpReceiver>();
            warpNodes=mine.Select(from=>{
                int to=WarpPairs.To(ids,from);
                var dests=exits.Where(x=>x.GetMyWorldId()==from).ToArray();
                return new WarpNode{From=from,To=to,Local=mine.Contains(to),
                    Sender=sends.FirstOrDefault(x=>x.GetMyWorldId()==from),
                    Receiver=receives.FirstOrDefault(x=>x.GetMyWorldId()==from),
                    Exit=dests.Length==1?dests[0]:null};
            }).ToArray();
            foreach(var n in warpNodes){
                if(n.Local)ConnectLocal(n.Sender,NodeAt(n.To).Receiver);
                else DisconnectLocal(n.Sender,n.Receiver);
            }
        }
        internal bool PipePressure {
            get{
                foreach(var n in warpNodes){
                    if(n.Local)continue;
                    var lane=Lane(n.To);
                    if(lane==null || !lane.TradeReady)continue;
                    if(lane.PipePending)return true;
                    var a=n.Sender;
                    if(a==null || !lane.Buffered375)continue;
                    int flags=lane.OnlinePorts(n);
                    if((flags&8)!=0 && a.gasStorage.MassStored()>=54 ||
                       (flags&16)!=0 && a.liquidStorage.MassStored()>=540 ||
                       (flags&32)!=0 && a.solidStorage.MassStored()>=180)return true;
                }
                return false;
            }
        }
        private void WarpTick(){
            PollOutlets142();
            foreach(var n in warpNodes)
                if(SeatOf(Mark,n.From)!=me || n.Local!=(SeatOf(Mark,n.To)==me)){probe=0;break;}
            if(Time.realtimeSinceStartup>=probe){
                probe=Time.realtimeSinceStartup+4;
                RefreshWarp();
            }
            foreach(var n in warpNodes){
                if(Disputed(n.From) || Disputed(n.To)){Gate(n.Sender,false);Gate(n.Receiver,false);continue;}
                if(n.Local){n.Configure(false);continue;}
                var lane=Lane(n.To);
                n.Configure(lane!=null && lane.Buffered375);
                int flags=lane==null?0:lane.OnlinePorts(n);
                Gate(n.Sender,Studied(n.Sender) && (flags&2)!=0);
                Gate(n.Receiver,Studied(n.Receiver) && (flags&1)!=0);
            }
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
            if(b==null){Gate(a,false);return;}
            var bins=b.GetComponents<Storage>();
            if(bins.Any(x=>x.ExactMassStored()>0)){
                // A reassignment can make both worlds local while the other
                // sender is still hidden. Already delivered packets belong to b.
                BindBins(b,bins[0],bins[1],bins[2]);
                Gate(a,false);Gate(b,Studied(b));return;
            }
            if(a==null){Gate(b,false);return;}
            a.receiver=b;
            BindBins(b,a.gasStorage,a.liquidStorage,a.solidStorage);
            WarpConduitStatus.UpdateWarpConduitsOperational(a.gameObject,b.gameObject);
            Outputs(b,Studied(a) && Studied(b));
        }
        // Retain the single-pair inspection properties. Routing uses the actual
        // source world, including after one player takes over a second planet.
        internal int WarpFrom {get{return warpNodes.Length==0?-1:warpNodes[0].From;}}
        internal int WarpTo {get{return warpNodes.Length==0?-1:warpNodes[0].To;}}
        internal WarpReceiver Exit {get{return warpNodes.Length==0?null:warpNodes[0].Exit;}}
        internal WarpConduitSender Sender {get{return warpNodes.Length==0?null:warpNodes[0].Sender;}}
        internal WarpConduitReceiver Receiver {get{return warpNodes.Length==0?null:warpNodes[0].Receiver;}}
        internal int PortStatus(int peer){return StatusAt(NodeAt(WarpFrom),peer);}
        internal int StatusAt(WarpNode n,int peer){
            if(n==null || n.Local || Disputed(n.From) || Disputed(n.To) || SeatOf(Mark,n.From)!=me ||
                SeatOf(Mark,n.To)!=peer || Frozen || ChangingOwner)return 0;
            var sender=n.Sender;var receiver=n.Receiver;var exit=n.Exit;
            int flags=Studied(sender)?1:0;
            if(Studied(receiver)){
                flags|=2;
                var stores=receiver.GetComponents<Storage>();
                for(int i=0;i<3;i++)
                    if(stores[i].items.Count<128 && stores[i].MassStored()<=(n.Buffered==true?PipeLimit[i]:0))flags|=8<<i;
            }
            if(exit!=null && AccessTools.Field(typeof(WarpReceiver),"chore").GetValue(exit)==null)flags|=4;
            return flags;
        }
    }
    private sealed partial class PairRoom {
        internal bool Buffered375;
        internal bool PipePending {get{return waiting!=null && IsPipe(waiting.Cargo);}}
        private bool advertised375;
        private float retry375;
        private readonly Dictionary<int,float> pipeWait=new Dictionary<int,float>();
        private const int PipeCode=0x57415035,PortalCode=0x57414435;
        private int peerPorts,peerWorld=-1;
        private float nextPipe;
        private Carry warpCarry;
        private RouteIds arrivingWarpRoute;
        private float incomingXp;
        private int incomingPoints;
        private static int CheckTraining(StoredMinionIdentity stored,int? expected){
            float xp=stored.TotalExperienceGained;
            if(float.IsInfinity(xp) || float.IsNaN(xp) || xp<0)throw new InvalidDataException("传送经验值无效");
            // Native CopyMinion skips RestoreResume entirely when this map is null.
            if(stored.MasteryBySkillID==null)stored.MasteryBySkillID=new Dictionary<string,bool>();
            int unspent=MinionResume.CalculateTotalSkillPointsGained(xp)-stored.MasteryBySkillID.Count(k=>k.Value)
                +(stored.grantedSkillIDs==null?0:stored.grantedSkillIDs.Count);
            if(expected.HasValue && expected.Value!=unspent)Debug.LogWarning("[Galaxy Warp] serialized skill points "+unspent+" vs "+expected.Value+"; retaining native resume");
            return unspent;
        }
        private void VerifyTraining(){
            var r=arriving.GetComponent<MinionResume>();
            if(r.TotalExperienceGained<incomingXp)
                r.RestoreResume(r.MasteryBySkillID,r.AptitudeBySkillGroup,r.GrantedSkillIDs,incomingXp);
            if(r.AvailableSkillpoints<incomingPoints || r.TotalExperienceGained<incomingXp)
                Debug.LogWarning("[Galaxy Warp] restored skill points "+r.AvailableSkillpoints+" vs "+incomingPoints+" xp="+r.TotalExperienceGained+" vs "+incomingXp);
        }
        private bool warpDressed;
        private static bool IsPipe(byte[] b){return b!=null && b.Length>=12 && BitConverter.ToInt32(b,8)==PipeCode;}
        private static bool IsPassage(byte[] b){return b!=null && b.Length>=12 && BitConverter.ToInt32(b,8)==PortalCode;}
        // Keep the existing five-byte availability field. If the same two
        // players own both routes, alternate advertisements and age each
        // remote world's slots independently (including an explicit close).
        private struct PortSample {internal int Flags;internal float Seen;}
        private readonly Dictionary<int,PortSample> portsByWorld=new Dictionary<int,PortSample>();
        private int nextPort,nextSender;
        private void WritePorts(BinaryWriter w){
            var nodes=four.warpNodes;
            for(int i=0;i<nodes.Length;i++){
                int j=(nextPort+i)%nodes.Length;
                var n=nodes[j];
                if(n.Local || SeatOf(replica,n.To)!=peerSeat)continue;
                nextPort=(j+1)%nodes.Length;
                // Free bins without a receiver is reserved. Older peers see a closed port.
                if(!advertised375 || (!Buffered375 && Time.realtimeSinceStartup>=retry375)){
                    advertised375=true;retry375=Time.realtimeSinceStartup+30;
                    w.Write(n.From);w.Write((byte)56);return;
                }
                w.Write(n.From);w.Write((byte)four.StatusAt(n,peerSeat));return;
            }
            w.Write(-1);w.Write((byte)0);
        }
        internal int OnlinePorts(FourSession.WarpNode n){
            return Math.Max(0,LivePorts134(n));
        }
        // Negative means no usable sample. Zero is a valid snapshot of inactive endpoints.
        internal int LivePorts134(FourSession.WarpNode n){
            PortSample sample;
            if(!fourLane || n==null || n.Local || !TradeReady || four.Frozen || ChangingOwner ||
                SeatOf(replica,n.From)!=replica.FourSeat || SeatOf(replica,n.To)!=peerSeat ||
                four.Disputed(n.From) || four.Disputed(n.To) || !portsByWorld.TryGetValue(n.To,out sample) ||
                Time.realtimeSinceStartup-lastContact>=3)return -1;
            // A shared peer advertises one of its routes per packet. Give
            // each a full turn, keeping the peer heartbeat cutoff unchanged.
            int routes=0;
            foreach(var other in four.warpNodes)
                if(!other.Local && SeatOf(replica,other.To)==peerSeat)routes++;
            if(Time.realtimeSinceStartup-sample.Seen>=3*routes)return -1;
            return sample.Flags;
        }
        internal bool CanWarp(){return CanPass(four.WarpFrom);}
        internal bool CanPass(int from){
            return (OnlinePorts(four.NodeAt(from))&4)!=0 && IdleLane() && !SpeedControlScreen.Instance.IsPaused;
        }
        private bool invalidPortNotice;
        private void ReadPorts(BinaryReader reader){
            peerWorld=reader.ReadInt32();peerPorts=reader.ReadByte();
            if(peerWorld==-1 && peerPorts==0){portsByWorld.Clear();return;}
            if(peerPorts<=63 && peerWorld>=0 && PeerDestination(peerWorld) &&
                (replica.FourWarpPairs==null || SeatOf(replica,WarpPairs.To(replica.FourWarpPairs,peerWorld))==replica.FourSeat)){
                if(peerPorts==56){
                    if(!Buffered375){Buffered375=true;advertised375=false;}
                    return;
                }
                portsByWorld[peerWorld]=new PortSample{Flags=peerPorts,Seen=Time.realtimeSinceStartup};
                invalidPortNotice=false;return;
            }
            portsByWorld.Remove(peerWorld);
            peerWorld=-1;peerPorts=0;
            if(!invalidPortNotice){
                invalidPortNotice=true;
                Debug.LogWarning("[Galaxy Warp] ignoring stale port advertisement");
                Show("传送器归属暂未确认，仅暂停该路线，正在自动核对");
            }
        }
        private void CheckWarpRoute(RouteIds route,bool inbound){
            if(replica.FourWarpPairs!=null && (!WarpPairs.Valid(WarpEligible110(replica),replica.FourWarpPairs) ||
                WarpPairs.To(replica.FourWarpPairs,route.From)!=route.To))
                throw new InvalidDataException("传送器配对与存档不符，仅暂停该路线");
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
                    var items=ParseGoods(bytes,route.From,route.To,errors,offset,Math.Max(200f,PipeLimit[i]));
                    if(items.Length==0)continue;
                    if(items.Sum(x=>x.Mass)>PipeLimit[i]+.001f || items.Any(x=>{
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
        // Coalesce repeated pulls while busy. Only bins occupied at the time
        // of the request are eligible. Keep blocked bins for a later port update.
        private readonly Dictionary<int,int> requestedBins=new Dictionary<int,int>();
        internal void PullBins(FourSession.WarpNode node){
            var sender=node.Sender;
            if(!fourLane || sender==null || sender.gasStorage==null || sender.liquidStorage==null || sender.solidStorage==null)return;
            int mask=(sender.gasStorage.items.Count>0?1:0) |
                (sender.liquidStorage.items.Count>0?2:0) |
                (sender.solidStorage.items.Count>0?4:0);
            if(mask==0)requestedBins.Remove(node.From);
            else requestedBins[node.From]=mask;
        }
        private void DispatchPipe(){
            if(!fourLane || !IdleLane(false) || committing!=null ||
                SpeedControlScreen.Instance.IsPaused || Time.realtimeSinceStartup<nextPipe)return;
            var nodes=four.warpNodes;
            for(int i=0;i<nodes.Length;i++){
                int j=(nextSender+i)%nodes.Length;
                var n=nodes[j];int flags=OnlinePorts(n);
                if((flags&2)==0 || !Studied(n.Sender))continue;
                DispatchFrom(n,flags);
                if(committing!=null || Time.realtimeSinceStartup<nextPipe){nextSender=(j+1)%nodes.Length;return;}
            }
            nextPipe=Time.realtimeSinceStartup+.2f;
        }
        // A backed-up conveyor may accumulate more than the wire limit of
        // 128 tiny stacks. Preserve the FIFO tail in the original storage.
        private byte[] EncodeBin(Storage bin,RouteIds route){
            var all=bin.items;
            try{
                if(all.Count>128)bin.items=all.GetRange(0,128);
                return EncodeCargo(bin,false,route);
            }finally{bin.items=all;}
        }
        private static void DrainBin(Storage bin){
            if(bin.items.Count<=128){DrainCargo(bin);return;}
            var all=bin.items;
            bin.items=all.GetRange(0,128);
            try{DrainCargo(bin);all.RemoveRange(0,128);}
            finally{bin.items=all;}
        }
        // Both directions already have separate counters, ids and proofs in the
        // lane book. Share the upcoming snapshot, never the acknowledgement.
        private float lastDeparture385=-100,lastPaired385=-100;
        // One reverse slot per incoming UUID in this lane. A crash before
        // publishing the book can leave a different temperature on reload.
        // Derive identity from the operation, never from transient attributes.
        private Guid ReturnId385(Ledger next){
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream)){
                writer.Write("GalaxyTogether/return385");
                writer.Write(binding.Local.ToByteArray());
                writer.Write(binding.Peer.ToByteArray());
                writer.Write(next.Previous.ToByteArray());
                writer.Write(next.Sent);
                writer.Write(next.Receipt.ToByteArray());
                writer.Write(next.Received);
                writer.Write(next.ReceiptHash);
                writer.Flush();
                return new Guid(HashPlanet(stream.ToArray()).Take(16).ToArray());
            }
        }
        private void PairReturn385(){
            if(!fourLane || !Buffered375 || !delivered || waiting==null || !IsPipe(waiting.Cargo) ||
                pendingReply!=null || savedOffer!=null || waitingOffer!=null || ownershipDirty ||
                (!PublicHold108 && (mineInbox!=null || skyInbox!=null)) || move!=null || staged!=null || departures.Count!=0 ||
                queueShipment || onlyDeferred || discarding || deferredRows!=null || reviewToken!=null ||
                SpeedControlScreen.Instance.IsPaused || Time.realtimeSinceStartup-lastDeparture385<3)return;
            bool draining=false;
            try{
                var route=ReadRoute(waiting.Cargo,true);
                var node=four.NodeAt(route.To);
                int flags=OnlinePorts(node);
                if((flags&2)==0 || node.To!=route.From || !Studied(node.Sender))return;
                DispatchFrom(node,flags,writing,ref draining);
            }catch(Exception ex){
                if(draining || !ViewFault(ex))throw;
                Debug.LogWarning("[Galaxy Warp] return deferred "+ex.Message);
            }
        }
        private void DispatchFrom(FourSession.WarpNode n,int flags){
            bool draining=false;
            DispatchFrom(n,flags,null,ref draining);
        }
        private void DispatchFrom(FourSession.WarpNode n,int flags,Ledger receipt,ref bool draining){
            var a=n.Sender;var bins=new[]{a.gasStorage,a.liquidStorage,a.solidStorage};
            var take=new bool[3];
            for(int i=0;i<3;i++)take[i]=(flags&(8<<i))!=0 && bins[i].MassStored()>0;
            if(!take.Any(x=>x)){pipeWait.Remove(n.From);return;}
            float now=Time.realtimeSinceStartup;
            bool viaPull=false;
            if(Buffered375){
                float start;
                if(!pipeWait.TryGetValue(n.From,out start))pipeWait[n.From]=start=now;
                var rule=four.Views.Rule(n.To);
                float timeout=rule.Mode==0?Mathf.Clamp(rule.Every,6,30):30;
                bool full=false;
                for(int i=0;i<3;i++)if(take[i] && (bins[i].MassStored()>=PipeLimit[i]*.90f || bins[i].items.Count>=100))full=true;
                int requested;
                requestedBins.TryGetValue(n.From,out requested);
                for(int i=0;i<3;i++)if(take[i] && (requested&(1<<i))!=0)viaPull=true;
                // Do not break a growing load into tiny returns. A recent
                // paired send can otherwise be followed by an immediate pull
                // for the next few packets. Keep the normal deadline and
                // always release a full bin. Never stall the incoming write.
                if(receipt==null && !full && now-start<timeout && now-lastPaired385<12f &&
                   now-lastDeparture385<5f)return;
                if(!full && now-start<Math.Min(4f,timeout) && receipt!=null){
                    bool useful=false;
                    for(int i=0;i<3;i++)
                        if(take[i] && bins[i].MassStored()>=PipeLimit[i]*.18f)useful=true;
                    if(!useful)return;
                }
                if(receipt==null && !viaPull && now-start<timeout && !full && (now-start<4 || four.PipePulse(n.To)<start))return;
            }else{
                for(int i=0;i<3;i++)if(take[i] && bins[i].MassStored()>NativeLimit[i]+.001f){
                    take[i]=false;
                    if(lastContentBlock!="buffer"){lastContentBlock="buffer";Show("传送器暂存量超过旧版容量，请双方更新联机模组");}
                }
                if(!take.Any(x=>x)){nextPipe=now+4;return;}
            }
            var route=CheckedRoute(n.From,n.To,false);
            CheckWarpRoute(route,false);
            var next=NewWarp();
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
                w.Write(route.From);w.Write(route.To);w.Write(PipeCode);
                bool any=false,blocked=false;
                for(int i=0;i<3;i++){
                    byte[] payload=null;
                    if(take[i]){
                        try{payload=EncodeBin(bins[i],route);any=true;}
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
            if(receipt!=null){
                next.Received=receipt.Received;
                next.Receipt=receipt.Receipt;
                next.ReceiptHash=receipt.ReceiptHash;
                next.Id=ReturnId385(next);
            }
            draining=true;
            committing=this;
            int pending;
            requestedBins.TryGetValue(n.From,out pending);
            for(int i=0;i<3;i++)if(take[i]){
                DrainBin(bins[i]);
                pending&=~(1<<i);
            }
            if(pending==0)requestedBins.Remove(n.From);else requestedBins[n.From]=pending;
            OutgoingOffer=null;
            if(receipt==null)delivered=false;
            else lastPaired385=now;
            lastDeparture385=now;
            BeginWrite(next);pipeWait.Remove(n.From);nextPipe=Time.realtimeSinceStartup+(Buffered375 ? .25f : 4f);
            Debug.Log("[Galaxy Warp] pipes sent "+next.Id+" "+route+(viaPull?" subscription":""));
        }
        private bool ArrivePipe(byte[] bytes){
            var route=ReadRoute(bytes,true);
            CheckWarpRoute(route,true);
            var node=four.NodeAt(route.To);
            if(node==null || node.To!=route.From || (OnlinePorts(node)&1)==0 || !Studied(node.Receiver))return false;
            var errors=new RowErrors();
            StackView[][] parts;
            try{parts=UnpackPipe(bytes,route,errors);}
            catch(Exception ex){return ReviewEntireShipment(ex);}
            var bins=node.Receiver.GetComponents<Storage>();
            if((choiceGoods!=2 && choiceGoods!=3) || errors.Count==0){
                for(int i=0;i<3;i++)
                    if(parts[i]!=null && bins[i].MassStored()+parts[i].Sum(x=>x.Mass)>2*PipeLimit[i]+.001f)return false;
            }
            if(!ApproveGoods(errors,parts.Where(p=>p!=null).Sum(p=>p.Length)))return false;
            if(discarding || onlyDeferred){committing=this;return true;}
            committing=this;
            // Isolate native element merging from already acknowledged contents.
            var first142=new int[3];
            var prior=new List<GameObject>[3];
            bool complete=false;
            try{
                for(int i=0;i<3;i++)if(parts[i]!=null){
                    first142[i]=bins[i].items.Count;
                    prior[i]=bins[i].items;bins[i].items=new List<GameObject>();
                    foreach(var stack in parts[i])PutCargo(bins[i],Grid.PosToCell(node.Receiver),stack);
                    if(Math.Abs(bins[i].MassStored()-parts[i].Sum(x=>x.Mass))>.001f)throw new IOException("接收器入库异常");
                }
                complete=true;
            }catch(Exception e){
                if(!ViewFault(e))throw;
                IsolateArrival370(e);return false;
            }finally{
                for(int i=0;i<3;i++)if(prior[i]!=null){
                    try{if(complete)prior[i].AddRange(bins[i].items);else DrainCargo(bins[i]);}
                    finally{bins[i].items=prior[i];}
                }
            }
            RememberOutlet142(replica,waiting.Id,peerSeat,node.Receiver,bins,prior,first142);
            Debug.Log("[Galaxy Warp] pipes received "+waiting.Id+" "+route);
            return true;
        }
        internal System.Collections.IEnumerator PassPortal(WarpPortal source,WorkerBase worker){
            yield return SequenceUtil.WaitForEndOfFrame;
            if(source==null || worker==null)yield break;
            try{
                int from=source.GetMyWorldId();
                if(!CanPass(from) || committing!=null || !Game.Instance.CanSave() || worker.HasTag(GameTags.Dying) ||
                    worker.HasTag(GameTags.Dead) || worker.GetMyWorldId()!=from){
                    source.CancelAssignment();Show("未离站，等待接收端重新就绪");yield break;
                }
                var m=worker.GetComponent<MinionIdentity>();
                var route=CheckedRoute(from,four.WarpTarget(from),false);
                CheckWarpRoute(route,false);
                var resume=m.GetComponent<MinionResume>();
                float xp=resume.TotalExperienceGained;
                int unspent=resume.AvailableSkillpoints;
                var load=CaptureCarry(m,true);
                var next=NewWarp();var knowledge=TryCapture(next.Id);
                SaveTransfer("BeforeWarp",next.Id);
                committing=this;
                worker.StopWork();
                RemoveCarry(m,load);
                var tmp=Util.KInstantiate(Assets.GetPrefab(PioneerLanderConfig.ID),m.transform.position);
                tmp.SetActive(true);
                try{
                    var box=tmp.GetComponent<MinionStorage>();
                    box.SerializeMinion(m.gameObject);
                    var person=box.GetStoredMinionInfo().Single();
                    var passenger=person.serializedMinion.Get().GetComponent<StoredMinionIdentity>();
                    passenger.TotalExperienceGained=xp;
                    CheckTraining(passenger,unspent);
                    var bytes=PersonBytes(passenger,load.NativeBody);
                    Debug.Log("[Galaxy Warp] departure xp="+xp+" available="+unspent);
                    using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
                        w.Write(route.From);w.Write(route.To);w.Write(PortalCode);
                        WriteDetail(w,load);w.Write(bytes.Length);w.Write(bytes);next.Cargo=stream.ToArray();
                    }
                    CheckManifest(next.Cargo,false);
                    RetireStored(box,person);
                }finally{Util.KDestroyGameObject(tmp);}
                OutgoingOffer=knowledge;BeginWrite(next);delivered=false;
                Debug.Log("[Galaxy Warp] passenger sent "+next.Id+" "+route);
            }catch(Exception e){
                if(committing==this){if(ViewFault(e))ProtectScene370(e);else{four.FailPortal();FourError(e);}}
                else{
                    source.CancelAssignment();
                    if(ViewFault(e))PauseInvalidTransfer(e);else throw;
                }
            }
        }
        private bool ArrivePortal(byte[] bytes){
            var route=ReadRoute(bytes,true);
            CheckWarpRoute(route,true);
            var node=four.NodeAt(route.To);
            if(node==null || route.From!=node.To || node.Exit==null ||
               (four.StatusAt(node,peerSeat)&4)==0)return false;
            using(var r=new CrewReader(bytes)){
                r.SkipBytes(12);var load=ReadDetail<Carry>(r);
                int n=r.ReadInt32();
                if(n<1 || n!=bytes.Length-r.Position)throw new IOException("传送人员记录不完整");
                committing=this;
                using(var reader=new CrewReader(r.ReadBytes(n))){
                    var stored=ReadPerson(reader,load.NativeBody);
                    var id=stored.GetComponent<StoredMinionIdentity>();
                    incomingXp=id.TotalExperienceGained;incomingPoints=CheckTraining(id,null);
                    arriving=MinionStorage.DeserializeMinion(stored,Grid.CellToPos(Grid.PosToCell(node.Exit),CellAlignment.Bottom,Grid.SceneLayer.Move));
                }
                VerifyTraining();
                Debug.Log("[Galaxy Warp] arrival xp="+incomingXp+" available="+incomingPoints);
                // waiting.Cargo is a receipt ticket, not a route. Freeze the
                // verified cabin's world IDs until the arrival has saved.
                arrivingWarpRoute=route;warpCarry=load;warpDressed=false;
            }
            Debug.Log("[Galaxy Warp] passenger arrived "+waiting.Id+" "+route);
            return true;
        }
        private bool FinishPortal(){
            var node=arriving==null?null:four.NodeAt(arriving.GetMyWorldId());
            if(node==null || node.Exit==null || arrivingWarpRoute.To!=node.From || arrivingWarpRoute.From!=node.To)
                throw new IOException("传送接收器已失效");
            if(!warpDressed){
                RestoreCarry(arriving.GetComponent<MinionIdentity>(),warpCarry);
                node.Exit.ReceiveWarpedDuplicant(arriving.GetComponent<WorkerBase>());
                warpDressed=true;saveAfter=Time.realtimeSinceStartup+.5f;return false;
            }
            try{VerifyTraining();}
            catch(Exception ex){Debug.LogWarning("[Galaxy Warp] optional skill comparison "+ex);}
            warpCarry=null;return true;
        }
    }
 }
}
