using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    [KSerialization.SerializationConfig(KSerialization.MemberSerialization.OptIn)]
    public sealed class FlightIdentity:KMonoBehaviour,ISaveLoadable
    {
        [KSerialization.Serialize] public string Flight;
        [KSerialization.Serialize] public string Handoff;
        [KSerialization.Serialize] public string Entity;
        [KSerialization.Serialize] public string HoldId;
        [KSerialization.Serialize] public int LandingCell=-1;
        [KSerialization.Serialize] public int Source=-1;
        [KSerialization.Serialize] public string Launcher;
        [KSerialization.Serialize] public string Owner;
        [KSerialization.Serialize] public int Preferred379=-1;
        internal bool Retiring;
    }
    public sealed partial class NativeMod
    {
        // Only a committed outbound craft is retired. Normal deconstruction
        // and the game's emergency debris path remain untouched.
        [HarmonyPatch(typeof(WorldContainer),"TransferResourcesToDebris")]
        private static class NoFlightRefund
        {
            private static bool Prefix(WorldContainer __instance)
            {
                var tag=__instance.GetComponent<FlightIdentity>();
                if(tag==null || !tag.Retiring)return true;
                ClearTransferredItems(__instance);
                return false;
            }
        }
        [HarmonyPatch(typeof(WorldContainer),"DestroyWorldBuildings")]
        private static class ClearFlightFloor
        {
            private static void Postfix(WorldContainer __instance)
            {
                var tag=__instance.GetComponent<FlightIdentity>();
                if(tag!=null && tag.Retiring)ClearTransferredItems(__instance);
            }
        }
        private static void ClearTransferredItems(WorldContainer world)
        {
            var targets=new List<ScenePartitionerEntry>();
            var index=GameScenePartitioner.Instance;
            index.GatherEntries(world.WorldOffset.x,world.WorldOffset.y,world.WorldSize.x,world.WorldSize.y,index.pickupablesLayer,targets);
            foreach(var entry in targets){
                var item=entry.obj as Pickupable;
                if(item!=null && item.GetMyWorldId()==world.id){
                    foreach(var bin in item.GetComponents<Storage>())PairRoom.DrainCargo(bin);
                    Util.KDestroyGameObject(item.gameObject);
                }
            }
            Debug.Log("[Galaxy Crew] retired interior W"+world.id+" objects="+targets.Count);
        }
        [HarmonyPatch(typeof(ClustercraftConfig),"CreatePrefab")]
        private static class IdentifyRocket
        {
            private static void Postfix(GameObject __result){__result.AddOrGet<FlightIdentity>();}
        }
        [HarmonyPatch(typeof(Clustercraft),"SetCraftStatus")]
        private static class LaunchIdentity
        {
            private static void Postfix(Clustercraft __instance,Clustercraft.CraftStatus __0)
            {
                if((pair==null && !SplitFlight()) || __0!=Clustercraft.CraftStatus.Launching)return;
                var tag=__instance.GetComponent<FlightIdentity>();
                tag.Source=ClusterUtil.GetAsteroidWorldIdAtLocation(__instance.Location);
                tag.LandingCell=-1;tag.Handoff=null;
                tag.Flight=Guid.NewGuid().ToString();
                tag.Owner=tag.Launcher=SaveLoader.Instance.GameInfo.colonyGuid.ToString();
                Debug.Log("[Galaxy Crew] launch "+tag.Flight+" owner "+tag.Launcher);
            }
        }
        // An unobserved world can have no LaunchPad objects on the sender.
        // Keep the native destination and only replace the remote decision.
        [HarmonyPatch(typeof(Clustercraft),"CanLandAtAsteroid")]
        private static class RemoteAsteroid379 {
            private static bool Prefix(Clustercraft __instance,AxialI __0,bool __1,ref bool __result){
                if(!FourSave)return true;
                int world=ClusterUtil.GetAsteroidWorldIdAtLocation(__0);
                if(!ReadOnlyWorld(world))return true;
                if(OrbitApproach118(__instance,world)){
                    __result=true;
                    return false;
                }
                var lane=FreightFor(world);
                var pad=__instance.ModuleInterface.GetClusterDestinationSelector().GetDestinationPad(__0);
                __result=lane!=null && lane.PeerDestination(world) &&
                    lane.Choose379(world,Chosen379(__instance,world,pad),__1)>=0;
                return false;
            }
        }
        private static int Chosen379(Clustercraft ship,int world,LaunchPad pad){
            var tag=ship.GetComponent<FlightIdentity>();
            if(tag!=null && Grid.IsValidCell(tag.Preferred379) && Grid.WorldIdx[tag.Preferred379]==world)return tag.Preferred379;
            return pad!=null && pad.GetMyWorldId()==world?Grid.PosToCell(pad):-1;
        }
        [HarmonyPatch(typeof(RocketClusterDestinationSelector),"SetDestinationPad")]
        private static class Choice379 {
            private static void Prefix(RocketClusterDestinationSelector __instance,LaunchPad __0,Dictionary<int,Ref<LaunchPad>> ___m_launchPad){
                if(!FourSave)return;
                var tag=__instance.GetComponent<FlightIdentity>();
                int world=__0==null?ClusterUtil.GetAsteroidWorldIdAtLocation(__instance.GetDestination()):__0.GetMyWorldId();
                if(tag==null || !ReadOnlyWorld(world))return;
                tag.Preferred379=__0==null?-1:Grid.PosToCell(__0);
                if(__0==null)___m_launchPad.Remove(world);
                var lane=FreightFor(world);
                if(lane!=null)lane.ChangeChoice379(__instance.GetComponent<Clustercraft>(),tag.Preferred379);
            }
        }
        [HarmonyPatch(typeof(Clustercraft),"Land",new Type[]{typeof(AxialI),typeof(LaunchPad)})]
        private static class Arrive379 {
            private static bool Prefix(Clustercraft __instance,AxialI __0,LaunchPad __1){
                if(!FourSave)return true;
                int world=ClusterUtil.GetAsteroidWorldIdAtLocation(__0);
                if(!ReadOnlyWorld(world))return true;
                if(!OrbitTarget118(__instance,world))return false;
                var lane=FreightFor(world);
                if(lane!=null && __instance.Location==__0 && lane.PeerDestination(world))
                    lane.Wait379(__instance,world,Chosen379(__instance,world,__1));
                else Show("交割需要双方在线，火箭留在轨道");
                return false;
            }
        }
        // Remote modules are only drawings. Never fake LaunchPad.HasRocket:
        // the vanilla caller would dereference a non-existent LandedRocket.
        [HarmonyPatch(typeof(Clustercraft),"CanLandAtPad")]
        private static class SubscribedPad
        {
            private static bool Prefix(LaunchPad __0,ref string __1,ref Clustercraft.PadLandingStatus __result){
                if(!FourSave || __0==null || !ReadOnlyWorld(__0.GetMyWorldId()))return true;
                var link=FreightFor(__0.GetMyWorldId());
                __1=link==null?"交割需要双方在线，火箭留在轨道":link.PadProblem(Grid.PosToCell(__0));
                __result=__1==null?Clustercraft.PadLandingStatus.CanLandImmediately:Clustercraft.PadLandingStatus.CanLandEventually;
                return false;
            }
            private static void Postfix(LaunchPad __0,ref string __1,ref Clustercraft.PadLandingStatus __result)
            {
                if(__0==null)return;
                var lane=FreightFor(__0.GetMyWorldId());
                if(lane==null || !lane.PeerDestination(__0.GetMyWorldId()))return;
                string reason=lane.PadProblem(Grid.PosToCell(__0));
                if(reason==null)return;
                __1=reason;
                if(__result==Clustercraft.PadLandingStatus.CanLandImmediately)
                    __result=Clustercraft.PadLandingStatus.CanLandEventually;
            }
        }
        // DoLand and the freight journal already own the physical arrival. Replay
        // just the visible descent so ports, damage, crew and receipts cannot fire twice.
        public sealed class ArrivalView:MonoBehaviour
        {
            private Clustercraft ship;
            private LaunchPad pad;
            private KBatchedAnimController[] modules;
            private Vector3[] original;
            private double started;
            private float initial,ratio;
            private bool shown;
            internal void Begin(Clustercraft craft,LaunchPad slot)
            {
                ship=craft;pad=slot;
                var parts=ship.ModuleInterface.ClusterModules;
                modules=parts.Select(p=>p.Get().GetComponent<KBatchedAnimController>()).Where(a=>a!=null).ToArray();
                original=modules.Select(a=>a.Offset).ToArray();
                int height=ship.ModuleInterface.RocketHeight;
                initial=Mathf.Max(25f,pad.GetMyWorld().maximumBounds.y-pad.transform.position.y+height+100f);
                var tune=LaunchableRocketCluster.StatesInstance.Tuning.Get();
                ratio=Mathf.Pow(Mathf.Max(1,height),tune.heightSpeedPower)*tune.heightSpeedFactor;
                started=GameClock.Instance.GetTimeAsDouble();
                Lift(initial);
            }
            // Continuous version of LaunchableRocketCluster's fourth-power approach.
            internal static float Height(float from,float heightRatio,float elapsed)
            {
                float edge=Mathf.Pow(25f,0.25f);
                float speed=4f*edge*edge*edge/heightRatio;
                float cruise=(from-25f)/speed;
                if(elapsed<cruise)return from-speed*elapsed;
                return Mathf.Pow(Mathf.Max(0f,edge-(elapsed-cruise)/heightRatio),4f);
            }
            private void Lift(float y)
            {
                shown=true;
                for(int i=0;i<modules.Length;i++)if(modules[i]!=null)modules[i].Offset=original[i]+Vector3.up*y;
            }
            private void LateUpdate()
            {
                try{Advance();}
                catch(Exception e){StopView();Debug.LogWarning("[Galaxy Display] landing "+e.GetBaseException().Message);}
            }
            private void Advance()
            {
                if(ship==null || pad==null || GameClock.Instance==null || modules==null ||
                    ship.Status!=Clustercraft.CraftStatus.Grounded || ship.ModuleInterface==null ||
                    ship.ModuleInterface.ClusterModules.Count!=modules.Length){StopView();return;}
                float elapsed=(float)(GameClock.Instance.GetTimeAsDouble()-started);
                float y=Height(initial,ratio,Mathf.Max(0,elapsed));
                if(y<=0.0025f){StopView();return;}
                Lift(y);
            }
            // Game teardown destroys the visibility manager before some modules.
            // There is no surviving scene to restore when the application quits.
            private void OnApplicationQuit(){shown=false;enabled=false;}
            private void OnDisable()
            {
                if(!shown || Game.Instance==null)return;
                shown=false;
                for(int i=0;i<modules.Length;i++)if(modules[i]!=null)modules[i].Offset=original[i];
            }
            internal void StopView(){enabled=false;Destroy(this);}
        }

        [HarmonyPatch(typeof(Clustercraft),"Land",new Type[]{typeof(LaunchPad),typeof(bool)})]
        private static class RocketLanding
        {
            private static bool Prefix(Clustercraft __instance,LaunchPad __0,bool __1)
            {
                if(__0==null || __1)return true;
                // ONI only asserts that the cached pad belongs to this orbit.
                // A stale reference must not change the actual transfer destination.
                if(SplitFlight() && !AtPadWorld(__instance.Location,__0)){
                    Show("火箭平台与当前轨道不符，留在轨道，请重新选择平台");return false;
                }
                if(FourSave && ReadOnlyWorld(__0.GetMyWorldId())){
                    var lane=FreightFor(__0.GetMyWorldId());
                    if(lane!=null && lane.TradeReady && !four.Locked(__instance))return lane.RouteLanding(__instance,__0);
                    Show("交割需要双方在线，火箭留在轨道");return false;
                }
                if(SplitFlight() && OfflineGuest()){
                    if(!OfflineTrip(__instance,false))return false;
                    int at=__0.GetMyWorldId();
                    if(LocalScene(at))return true;
                    string reason;
                    if(__instance.CanLandAtPad(__0,out reason)!=Clustercraft.PadLandingStatus.CanLandImmediately)return false;
                    if(TakeOfflineColony(at))return true;
                    Show("交割需要双方在线，火箭留在轨道");return false;
                }
                if(pair==null)return !SplitFlight();
                return pair.RouteLanding(__instance,__0);
            }
        }
        private static bool AtPadWorld(AxialI orbit,LaunchPad pad){
            return pad!=null && pad.GetMyWorldLocation()==orbit &&
                ClusterUtil.GetAsteroidWorldIdAtLocation(orbit)==pad.GetMyWorldId();
        }
        [HarmonyPatch(typeof(CraftModuleInterface),"GetPreferredLaunchPadForWorld")]
        private static class PreferredPadWorld {
            private static void Postfix(int __0,ref LaunchPad __result){
                if(__result!=null && SplitFlight() && __result.GetMyWorldId()!=__0)__result=null;
            }
        }
        private sealed partial class PairRoom
        {
            private readonly Dictionary<GameObject,int> landingPads=new Dictionary<GameObject,int>();
            // Absolute cells are unique across worlds in a paired map (same as LandingCell).
            // Catalogue tuples are length-delimited. Earlier versions skip unknown records.
            private const int Profile379=0x39505447;
            private int[] outgoing379,incoming379;
            private Guid shapeKey379;
            private int queryWorld379=-1,ownerWorld379=-1;
            private readonly Dictionary<Clustercraft,int> orbit379=new Dictionary<Clustercraft,int>();
            private float retry379,notice379;
            private static int[] Shape379(Clustercraft ship){
                var dims=new List<int>();
                foreach(var m in ship.ModuleInterface.ClusterModules){
                    var def=m.Get().GetComponent<Building>().Def;
                    dims.Add(def.WidthInCells);dims.Add(def.HeightInCells);
                }
                return dims.ToArray();
            }
            private bool WriteShape379(BinaryWriter w){
                if(padProbe==Guid.Empty || outgoing379==null || outgoing379.Length>64)return false;
                w.Write((byte)(3+outgoing379.Length/2));w.Write(Profile379);w.Write(queryWorld379);
                w.Write(padProbe.ToByteArray());
                foreach(int n in outgoing379)w.Write(n);
                return true;
            }
            private void ReadShape379(BinaryReader r,int count,int world){
                var key=new Guid(r.ReadBytes(16));
                int[] dims=new int[(count-2)*2];
                for(int i=0;i<dims.Length;i++)dims[i]=r.ReadInt32();
                if(key==Guid.Empty || world<0 || world>=255 || dims.Any(n=>n<1 || n>255))return;
                shapeKey379=key;ownerWorld379=world;incoming379=dims;
            }
            // Same vertical sweep as ConditionFlightPathIsClear, on the simulation owner.
            private static bool Fits379(LaunchPad pad,int[] dims){
                int ceiling=ConditionFlightPathIsClear.PadTopEdgeDistanceToCeilingEdge(pad.gameObject);
                int bottom=pad.RocketBottomPosition,world=pad.GetMyWorldId(),y=0;
                if(ceiling<=0 || ceiling>Grid.HeightInCells)return false;
                var xy=Grid.CellToXY(bottom);
                // A wider upper module adds columns only from its base upwards.
                int width=0;
                for(int i=0;i<dims.Length;i+=2){
                    int w=dims[i],h=dims[i+1];
                    if(w<=0 || h<=0 || y+h>ceiling)return false;
                    if(w>width){
                        for(int x=-w/2;x<w-w/2;x++){
                            if(x>=-width/2 && x<width-width/2)continue;
                            if(xy.x+x<0 || xy.x+x>=Grid.WidthInCells)return false;
                            for(int k=y;k<ceiling;k++){
                                int c=Grid.XYToCell(xy.x+x,xy.y+k);
                                if(!Grid.IsValidCell(c) || Grid.WorldIdx[c]!=world || Grid.Solid[c])return false;
                            }
                        }
                        width=w;
                    }
                    y+=h;
                }
                return y>0;
            }
            internal int Choose379(int world,int chosen,bool immediate){
                if(immediate && !TradeReady)return -1;
                int best=-1;
                foreach(var p in remotePadStates){
                    if(Grid.WorldIdx[p.Key]!=world || chosen>=0 && chosen!=p.Key || immediate && p.Value!=PadState.Free)continue;
                    if(best<0 || p.Key<best)best=p.Key;
                }
                return best;
            }
            internal void ChangeChoice379(Clustercraft ship,int chosen){
                if(ship!=null && orbit379.ContainsKey(ship))orbit379[ship]=chosen;
            }
            internal void Wait379(Clustercraft ship,int world,int chosen){
                if(!PeerDestination(world) || !OrbitTarget118(ship,world) || landingPads.ContainsKey(ship.gameObject))return;
                orbit379[ship]=chosen;
                retry379=0;
            }
            private bool CanHandOff118(Clustercraft ship,int world){
                if(!PeerDestination(world) || !OrbitTarget118(ship,world) || laneSession==null ||
                    laneSession.Disputed(world) || four.Locked(ship) || MiningLock(ship))return false;
                var tag=ship.GetComponent<FlightIdentity>();
                Guid id;
                return tag!=null && !tag.Retiring && tag.Launcher==binding.Local.ToString() && tag.Owner==tag.Launcher &&
                    Guid.TryParse(tag.Flight,out id) && id!=Guid.Empty && tag.Source!=world &&
                    LocalPlanet(tag.Source) && !laneSession.Disputed(tag.Source);
            }
            private static int OrbitAnchor118(int world){
                var target=ClusterManager.Instance.GetWorld(world);
                return Grid.XYToCell(target.WorldOffset.x+target.WorldSize.x/2,target.WorldOffset.y+target.WorldSize.y/2);
            }
            private void RetryOrbit379(){
                if(!fourLane || !TradeReady || Time.realtimeSinceStartup<retry379 || ClusterGrid.Instance==null)return;
                retry379=Time.realtimeSinceStartup+1;
                // The vanilla arrival event is not replayed on load/reconnect.
                // Never infer a transfer from proximity or an intermediate path cell.
                foreach(var craft in Components.Clustercrafts.Items){
                    if(craft==null || craft.Status!=Clustercraft.CraftStatus.InFlight || orbit379.ContainsKey(craft) ||
                        !ClusterGrid.Instance.IsValidCell(craft.Location))continue;
                    int at=ClusterUtil.GetAsteroidWorldIdAtLocation(craft.Location);
                    if(at<0 || !PeerDestination(at) || !OrbitTarget118(craft,at))continue;
                    var identity=craft.GetComponent<FlightIdentity>();
                    if(identity==null || identity.LandingCell>=0 || identity.Retiring)continue;
                    orbit379[craft]=Chosen379(craft,at,null);
                }
                if(orbit379.Count==0)return;
                foreach(var entry in orbit379.ToArray()){
                    var ship=entry.Key;
                    if(ship==null || ship.Status!=Clustercraft.CraftStatus.InFlight || !ClusterGrid.Instance.IsValidCell(ship.Location)){
                        orbit379.Remove(ship);continue;
                    }
                    int world=ClusterUtil.GetAsteroidWorldIdAtLocation(ship.Location);
                    if(world<0 || !PeerDestination(world) || !OrbitTarget118(ship,world)){
                        orbit379.Remove(ship);continue;
                    }
                    if(!CanHandOff118(ship,world))continue;
                    int cell=peerOrbit118?OrbitAnchor118(world):Choose379(world,entry.Value,true);
                    if(!Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=world)continue;
                    QueueCell379(ship,cell);
                    if(landingPads.ContainsKey(ship.gameObject))return;
                }
            }
            private enum PadState { Free, Occupied, Disabled }
            private readonly Dictionary<int,PadState> remotePadStates=new Dictionary<int,PadState>();
            private Guid padProbe,padEcho,receivedEcho;
            private float padSample=-100,checkPadAfter;
            private int heldPad=-1,peerHeldPad=-1;
            private static PadState StateOf(LaunchPad pad)
            {
                if(pad.HasRocket())return PadState.Occupied;
                // HasRocket goes false at launch command, before the engine has
                // necessarily vacated the vanilla building slot.
                int bottom=pad.RocketBottomPosition;
                if(!Grid.IsValidCell(bottom))return PadState.Disabled;
                var module=Grid.Objects[bottom,(int)ObjectLayer.Building];
                if(module!=null && module.GetComponent<RocketModuleCluster>()!=null)return PadState.Occupied;
                var op=pad.GetComponent<Operational>();
                return op!=null && op.IsOperational?PadState.Free:PadState.Disabled;
            }
            private void SendPads(PairPacket packet)
            {
                if(durable==null)return;
                packet.PadProbe=padProbe;packet.PadEcho=padEcho;packet.HeldPad=heldPad;
                var list=new List<int>();
                foreach(var pad in Components.LaunchPads){
                    if(pad==null || !LocalPlanet(pad.GetMyWorldId()) || (fourLane && !Published(replica,replica.FourSeat).Contains(pad.GetMyWorldId())))continue;
                    int cell=Grid.PosToCell(pad);
                    if(Grid.IsValidCell(cell) && Grid.WorldIdx[cell]==pad.GetMyWorldId()){
                            var state=StateOf(pad);
                            if(state==PadState.Free && padEcho!=Guid.Empty && padEcho==shapeKey379 &&
                                ownerWorld379==pad.GetMyWorldId() && !Fits379(pad,incoming379))state=PadState.Disabled;
                            list.Add(checked(cell*4+(int)state));
                        }
                }
                packet.Pads=list.ToArray();
            }
            private void ReceivePads(PairPacket packet)
            {
                if(durable==null)return;
                remotePadStates.Clear();
                foreach(int row in packet.Pads){
                    int cell=row>>2;
                    if(!Grid.IsValidCell(cell) || (row&3)>2 || remotePadStates.ContainsKey(cell))
                        throw new InvalidDataException("收到无效或重复的火箭平台");
                    if(PeerDestination(Grid.WorldIdx[cell]))remotePadStates.Add(cell,(PadState)(row&3));
                }
                padSample=Time.realtimeSinceStartup;
                padEcho=packet.PadProbe;receivedEcho=packet.PadEcho;
                if(packet.HeldPad>=0 && peerHeldPad!=packet.HeldPad && !delivered)
                    Show("火箭已离站，等待好友清空并启用原目标平台，请勿重复发射");
                peerHeldPad=packet.HeldPad;
            }
            internal string PadProblem(int cell)
            {
                PadState state;
                if(fault!=null || (!fourLane && Time.realtimeSinceStartup-padSample>5) || !remotePadStates.TryGetValue(cell,out state))
                    return "尚未确认好友平台，请检查连接或刷新订阅";
                return state==PadState.Occupied?"好友平台已有火箭":state==PadState.Disabled?"好友平台未启用":null;
            }
            // Request a fresh owner sample after queuing, including after a reload.
            // Only the head of the departure queue can own an outstanding probe.
            private bool CheckDeparturePad(GameObject pod)
            {
                int cell;
                if(!landingPads.TryGetValue(pod,out cell))return true;
                var ship=pod.GetComponent<Clustercraft>();
                if(fourLane){
                    int to=Grid.IsValidCell(cell)?Grid.WorldIdx[cell]:-1;
                    if(to<0 || ship==null || !CanHandOff118(ship,to)){
                        // Before the pre-departure save nothing has been detached.
                        var pending=pod.GetComponent<FlightIdentity>();
                        if(pending!=null){pending.LandingCell=-1;pending.Handoff=null;}
                        if(ship!=null)orbit379.Remove(ship);
                        landingPads.Remove(pod);departures.Dequeue();
                        padProbe=Guid.Empty;outgoing379=null;
                        return false;
                    }
                    if(peerOrbit118){
                        orbit379.Remove(ship);padProbe=Guid.Empty;outgoing379=null;
                        return true;
                    }
                }
                if(padProbe==Guid.Empty){
                    if(fourLane){
                        outgoing379=Shape379(pod.GetComponent<Clustercraft>());queryWorld379=Grid.WorldIdx[cell];
                    }
                    padProbe=Guid.NewGuid();return false;
                }
                if(receivedEcho!=padProbe)return false;
                padProbe=Guid.Empty;
                if(fourLane){
                    int world=Grid.WorldIdx[cell],requested;
                    bool automatic=orbit379.TryGetValue(ship,out requested);
                    if(!automatic)requested=cell;
                    int slot=Choose379(world,requested,true);
                    var tag=ship.GetComponent<FlightIdentity>();
                    if(slot>=0 && outgoing379!=null && outgoing379.SequenceEqual(Shape379(ship))){
                        tag.LandingCell=landingPads[pod]=slot;
                        orbit379.Remove(ship);
                        return true;
                    }
                    landingPads.Remove(pod);departures.Dequeue();tag.LandingCell=-1;tag.Handoff=null;
                    if(automatic)orbit379[ship]=requested;
                    retry379=Time.realtimeSinceStartup+2;
                    if(Time.realtimeSinceStartup>=notice379){
                        notice379=Time.realtimeSinceStartup+20;
                        Show(LocaleGT.T("火箭等待降落，请检查平台占用、启用状态与上方净空"));
                    }
                    return false;
                }
                var pad=PadAt(cell);
                string reason=PadProblem(cell);
                if(reason==null && pad!=null && ship.Status==Clustercraft.CraftStatus.InFlight &&
                    ship.CanLandAtPad(pad,out reason)==Clustercraft.PadLandingStatus.CanLandImmediately)return true;
                // No inventory or crew has been packed yet. Return the ship to vanilla orbit.
                landingPads.Remove(pod);
                var identity=pod.GetComponent<FlightIdentity>();
                identity.LandingCell=-1;identity.Handoff=null;
                departures.Dequeue();
                Show((reason??"目标平台已变化")+"，火箭未交割，可重新选择平台");
                return false;
            }
            private static LaunchPad PadAt(int cell)
            {
                foreach(var pad in Components.LaunchPads)
                    if(pad!=null && Grid.PosToCell(pad)==cell && pad.GetMyWorldId()==Grid.WorldIdx[cell])return pad;
                return null;
            }
            // A committed manifest is immutable. Wait for the exact slot instead of
            // rejecting the whole pair or silently landing on a different platform.
            private byte[] checked379;
            private int[] arrival379;
            private int[] Manifest379(byte[] cabin){
                if(checked379!=null && checked379==IncomingCabin)return arrival379;
                using(var r=new CrewReader(cabin)){
                    r.SkipBytes(16);r.ReadString();int n=r.ReadInt32();
                    if(n<0){n=checked(-n);r.SkipBytes(16);}
                    if(n<1 || n>32)throw new InvalidDataException("火箭结构错误");
                    var dims=new int[2*n];
                    for(int i=0;i<n;i++){
                        var def=DefFor(r.ReadString());
                        if(def==null)throw new InvalidDataException("火箭模块或平台空间异常");
                        dims[2*i]=def.WidthInCells;dims[2*i+1]=def.HeightInCells;
                        int count=r.ReadInt32();
                        if(count<1 || count>16)throw new InvalidDataException("模块材料数错误");
                        for(int j=0;j<count;j++)r.ReadString();
                        r.ReadSingle();ReadDetail<Equipment>(r);ReadDetail<CabinSettings>(r);
                    }
                    checked379=IncomingCabin;
                    return arrival379=dims;
                }
            }
            private bool CanReceiveRocket(byte[] cabin)
            {
                var route=ReadRoute(cabin,true);
                ValidateTransfer(cabin,route.From,route.To);
                if(IsOrbitRocket118(cabin)){
                    if(!fourLane)throw new InvalidDataException("跨星交割归属无效 "+route);
                    heldPad=-1;
                    return true;
                }
                int cell=BitConverter.ToInt32(cabin,12);
                var pad=PadAt(cell);
                if(pad!=null && StateOf(pad)==PadState.Free && (!fourLane || Fits379(pad,Manifest379(cabin)))){
                    checked379=null;arrival379=null;heldPad=-1;
                    return true;
                }
                if(heldPad!=cell)Show(LocaleGT.T("火箭等待降落，请检查平台占用、启用状态与上方净空")+" W"+route.To+" 平台 ("+Grid.CellToXY(cell).x+", "+Grid.CellToXY(cell).y+")");
                heldPad=cell;checkPadAfter=Time.realtimeSinceStartup+0.5f;
                return false;
            }
            internal bool MayLaunch(Clustercraft ship)
            {
                bool local=LocalPlanet(ship.ModuleInterface.GetClusterDestinationSelector().GetDestinationWorld());
                if(!freightReady || (!local && (!delivered || writing!=null)) || fault!=null ||
                    Time.realtimeSinceStartup-lastContact>15f || !binding.PairedOrigin()){
                    Show("火箭等待已配对玩家在线及交割完成");
                    return false;
                }
                var pad=ship.ModuleInterface.CurrentPad;
                if(pad==null || !LocalPlanet(pad.GetMyWorldId()))return false;
                if(!Permitted(ship)){Show("等待主机确认航线");return false;}
                return true;
            }
            internal bool RouteLanding(Clustercraft ship,LaunchPad pad)
            {
                if(fourLane && pad!=null && PeerDestination(pad.GetMyWorldId())){
                    Wait379(ship,pad.GetMyWorldId(),Grid.PosToCell(pad));
                    return false;
                }
                string reason;
                if(ship.CanLandAtPad(pad,out reason)!=Clustercraft.PadLandingStatus.CanLandImmediately)return false;
                int target=pad.GetMyWorldId();
                var tag=ship.GetComponent<FlightIdentity>();
                if(tag==null || tag.Retiring || tag.LandingCell>=0 || MiningLock(ship))return false;
                if(LocalPlanet(target))return true;
                return QueueCell379(ship,Grid.PosToCell(pad));
            }
            private bool QueueCell379(Clustercraft ship,int cell){
                int target=Grid.WorldIdx[cell];
                var tag=ship.GetComponent<FlightIdentity>();
                if(tag==null || tag.Retiring || tag.LandingCell>=0 || MiningLock(ship))return false;
                Guid flight;
                if(tag.Owner!=tag.Launcher || !LocalPlanet(tag.Source) || tag.Launcher!=binding.Local.ToString() || !Guid.TryParse(tag.Flight,out flight) || flight==Guid.Empty ||
                    !freightReady || fault!=null || Time.realtimeSinceStartup-lastContact>15f){
                    Show("航行归属或连接无效，暂停降落");return false;
                }
                if(!PeerDestination(target))return ClaimPioneer(ship.gameObject,target);
                if(landingPads.ContainsKey(ship.gameObject))return false;
                // Each accepted landing is a new transaction. Retries use this persisted id.
                tag.Handoff=Guid.NewGuid().ToString();
                tag.LandingCell=cell;
                landingPads.Add(ship.gameObject,tag.LandingCell);
                AtBoundary(ship.gameObject);
                return false;
            }

            private const int RocketCode=-22802;
            private const int OrbitRocketCode118=-22803;
            private static bool IsOrbitRocket118(byte[] frame){return frame.Length>=12 && BitConverter.ToInt32(frame,8)==OrbitRocketCode118;}
            private static bool IsRocket(byte[] frame){return frame.Length>=12 && (BitConverter.ToInt32(frame,8)==RocketCode || IsOrbitRocket118(frame));}
            private static bool IsCabin(byte[] frame){return IsPassage(frame)||IsRescue(frame)||IsPioneer(frame)||IsRocket(frame)||IsBoard(frame);}
            private bool landedPeople;
            private byte[] PackRocket(Clustercraft ship,RouteIds route,out bool crewed,int? assignedPad=null)
            {
                int pad=assignedPad??landingPads[ship.gameObject];
                var inside=ship.ModuleInterface.GetInteriorWorld();
                var parts=ship.ModuleInterface.ClusterModules.Select(m=>m.Get()).ToList();
                bool nestedCrew=false;
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write(route.From);w.Write(route.To);
                    w.Write(!assignedPad.HasValue && fourLane && peerOrbit118?OrbitRocketCode118:RocketCode);
                    w.Write(pad);
                    var arrivalKey=Guid.NewGuid();
                    string baseName=System.Text.RegularExpressions.Regex.Replace(ship.Name??"火箭"," · [A-F0-9]{8}$","");
                    if(baseName.Length>245)baseName=baseName.Substring(0,char.IsHighSurrogate(baseName[244])?244:245);
                    w.Write(baseName+" · "+arrivalKey.ToString("N").Substring(0,8).ToUpperInvariant());
                    w.Write(-parts.Count);
                    w.Write(arrivalKey.ToByteArray());
                    foreach(var m in parts){
                        var b=m.GetComponent<BuildingComplete>();
                        var decon=m.GetComponent<Deconstructable>();
                        var e=m.GetComponent<PrimaryElement>();
                        w.Write(b.Def.PrefabID);
                        var mats=decon.constructionElements;
                        if(mats==null || mats.Length==0)mats=new[]{e.Element.tag};
                        w.Write(mats.Length);
                        foreach(var mat in mats)w.Write(mat.Name);
                        w.Write(Heat381.Read(e));
                        var device=CaptureEquipment(m.gameObject,Grid.PosToCell(m));
                        if(device.Custom==null)device.Custom=StateFields(m.gameObject);
                        device.Stores=CabinStores(m.gameObject);
                    nestedCrew|=HasPassenger(device.Stores);
                        WriteDetail(w,device);
                        WriteDetail(w,CaptureSettings(m.gameObject,Grid.PosToCell(m),false));
                        var cabin=m.GetComponent<MinionStorage>();
                        if(cabin!=null && cabin.GetStoredMinionInfo().Count!=0)throw new InvalidDataException("请先释放独立着陆舱");
                    }
                    w.Write(inside!=null);
                    crewed=false;
                    if(inside!=null)WriteInterior(w,inside,out crewed);
                    crewed|=nestedCrew;
                    var bytes=s.ToArray();
                    ValidateTransfer(bytes,route.From,route.To);
                    return bytes;
                }
            }
            private void WriteInterior(BinaryWriter w,WorldContainer room,out bool crewed)
            {
                WriteCabinScene(w,room);
                WritePassengers(w,room,out crewed);
            }
            private static void WriteCabinScene(BinaryWriter w,WorldContainer room,bool preview=false)
            {
                var scene=EncodeScene(room,preview);
                w.Write(room.WorldOffset.x);w.Write(room.WorldOffset.y);
                w.Write(room.WorldSize.x);w.Write(room.WorldSize.y);
                w.Write(scene.Length);w.Write(scene);
                for(int y=0;y<room.WorldSize.y;y++)
                for(int x=0;x<room.WorldSize.x;x++){
                    int c=Grid.XYToCell(x+room.WorldOffset.x,y+room.WorldOffset.y);
                    bool present=InWorld(room,c) && !Grid.Foundation[c];
                    w.Write(present);
                    if(!present)continue;
                    w.Write((int)Grid.Element[c].id);w.Write(Grid.Mass[c]);w.Write(Grid.Temperature[c]);
                    w.Write(Grid.DiseaseIdx[c]);w.Write(Grid.DiseaseCount[c]);
                }
            }
            private void WritePassengers(BinaryWriter w,WorldContainer room,out bool crewed)
            {
                var people=Components.LiveMinionIdentities.GetWorldItems(room.id).ToArray();
                crewed=people.Length>0;
                if(!room.IsModuleInterior && people.Length>PairProtocol.GroundCrew)throw new InvalidDataException("星球人数超过交接容量");
                w.Write(people.Length);
                if(people.Length==0)return;
                if(ClusterManager.Instance.activeWorldId==room.id)ClusterManager.Instance.SetActiveWorld(LocalWorld);
                var loads=people.ToDictionary(p=>p,p=>CaptureCarry(p,true));
                var holds=new List<MinionStorage>();
                bool packed=false;
                try{
                    foreach(var person in people){
                        var xy=Grid.CellToXY(Grid.PosToCell(person));
                        w.Write(xy.x-room.WorldOffset.x);w.Write(xy.y-room.WorldOffset.y);
                        WriteDetail(w,loads[person]);
                        var temp=Util.KInstantiate(Assets.GetPrefab(PioneerLanderConfig.ID),person.transform.position);
                        temp.SetActive(true);
                        var box=temp.GetComponent<MinionStorage>();
                        holds.Add(box);
                        box.SerializeMinion(person.gameObject);
                        var stored=box.GetStoredMinionInfo().Single();
                        var data=PersonBytes(stored.serializedMinion.Get().GetComponent<StoredMinionIdentity>(),true);
                        if(data.Length>CabinLimit)throw new InvalidDataException("单名乘员数据超过容量");
                        w.Write(data.Length);w.Write(data);
                    }
                    if(room.IsModuleInterior?(w.BaseStream.Length>CabinLimit-16 || people.Length>32):people.Length>PairProtocol.GroundCrew)
                        throw new InvalidDataException("航天舱超过交割容量");
                    packed=true;
                }finally{
                    if(packed && ownerHolds!=null)ownerHolds.AddRange(holds);
                    else FinishHolds(holds,packed);
                }
            }
            private int arrivalPadWorld;
            private byte[] roomData;
            private List<SceneEntry> roomRows;
            private float roomDeadline;
            private List<SceneEntry> arrivingModules;
            private readonly List<MinionIdentity> arrivingCrew=new List<MinionIdentity>();
            private readonly List<Carry> arrivingLoad=new List<Carry>();
            private bool restoringOrbit118;
            private GameObject RestoreShip(byte[] data){return ReadShip124(data,false);}
            private GameObject ReadShip124(byte[] data,bool inspect)
            {
                var route=!inspect && placing==null && replay119==null?ReadRoute(data,true):new RouteIds(BitConverter.ToInt32(data,0),BitConverter.ToInt32(data,4));
                ValidateTransfer(data,route.From,route.To);
                bool orbit124=InOrbitMove || (placing==null && (inspect || fourLane || replay119!=null) && IsOrbitRocket118(data));
                var owned=ClusterManager.Instance.GetWorld(route.To);
                var hex=InOrbitMove?placing.Location:orbit124?owned.GetComponent<ClusterGridEntity>().Location:default(AxialI);
                if(orbit124 && !InOrbitMove && ClusterUtil.GetAsteroidWorldIdAtLocation(hex)!=route.To)
                    throw new InvalidDataException("跨星交割归属无效 "+route);
                using(var r=new CrewReader(data)){
                    r.SkipBytes(12);
                    int cell=r.ReadInt32();
                    var pad=orbit124?null:placing==null?PadAt(cell):Components.BuildingCompletes.GetWorldItems(route.To)
                        .Where(b=>b!=null && Grid.PosToCell(b)==cell).Select(b=>b.GetComponent<LaunchPad>()).FirstOrDefault(p=>p!=null);
                    if(!orbit124 && (pad==null || pad.HasRocket() || !pad.GetComponent<Operational>().IsOperational))
                        throw new InvalidDataException("目标平台不可用，请清空平台后以交割档重连");
                    var name=r.ReadString();
                    int n=r.ReadInt32();
                    Guid entity=Guid.Empty;
                    if(n<0){
                        n=checked(-n);entity=new Guid(r.ReadBytes(16));
                        if(entity==Guid.Empty)throw new InvalidDataException("火箭身份无效");
                    }
                    if(name.Length>256 || n<1 || n>32)throw new InvalidDataException("火箭结构错误");
                    var modules124=new List<SceneEntry>();
                    // The manifest cell is a valid world anchor for inventory
                    // restoration only. Orbit modules never mark a ground tile.
                    int pos=orbit124?cell:pad.RocketBottomPosition;
                    // Resolve all module definitions, materials and storage layouts
                    // before touching the scene. A missing mod can then be retried.
                    var definitions=new BuildingDef[n];
                    var materials=new List<Tag>[n];
                    for(int i=0;i<n;i++){
                        string moduleId=r.ReadString();
                        var def=DefFor(moduleId);
                        if(def==null || def.BuildingComplete==null || def.BuildingComplete.GetComponent<RocketModuleCluster>()==null)
                            throw Issue124("module",moduleId);
                        if(!orbit124 && (!InWorld(owned,pos) || !InWorld(owned,Grid.OffsetCell(pos,0,def.HeightInCells-1))))
                            throw new InvalidDataException("火箭模块或平台空间异常");
                        var mats=new List<Tag>();
                        int count=r.ReadInt32();
                        if(count<1 || count>16)throw new InvalidDataException("模块材料数错误");
                        for(int j=0;j<count;j++){
                            string mat=r.ReadString();
                            if(Prefab(mat)==null)throw Issue124("material",mat);
                            mats.Add(new Tag(mat));
                        }
                        var temp=r.ReadSingle();
                        if(!Heat381.Valid(temp))temp=Heat381.Building(temp,def,mats[0]);
                        var device=ReadDetail<Equipment>(r);
                        var settings=ReadDetail<CabinSettings>(r);
                        if(settings.Planned || settings.Connections!=-1 || device.Stores==null ||
                            def.BuildingComplete.GetComponents<Storage>().Length!=device.Stores.Length)
                            throw Issue124("storage",moduleId);
                        if(orbit124 && (def.IsFoundation || ElementLoader.GetElement(mats[0])==null))
                            throw Issue124("material",mats[0].ToString());
                        definitions[i]=def;materials[i]=mats;
                        modules124.Add(new SceneEntry{Cell=pos,Temp=temp,Tag=def.PrefabID,Device=device,Cabin=settings});
                        if(!orbit124)pos=Grid.OffsetCell(pos,0,def.HeightInCells);
                    }
                    bool hasInterior=r.ReadBoolean();
                    if(hasInterior==r.IsFinished || hasInterior!=definitions.Any(d=>d.BuildingComplete.GetComponent<ClustercraftExteriorDoor>()!=null))
                        throw new InvalidDataException("舱内世界不匹配");
                    if(inspect || manifest119!=null){
                        for(int i=0;i<modules124.Count;i++)Stock119(modules124[i].Device,definitions[i].BuildingComplete);
                        if(hasInterior){
                            int offset=r.Position;
                            Interior119(r);
                            r.BaseStream.Position=offset;
                        }
                        if(inspect)return null;
                        committing=this;
                    }
                    restoringOrbit118=orbit124;arrivingModules=modules124;
                    arrivingCrew.Clear();arrivingLoad.Clear();
                    var go=Util.KInstantiate(Assets.GetPrefab(ClustercraftConfig.ID));
                    if(manifest119!=null)hull119=go;
                    go.SetActive(true);
                    var ship=go.GetComponent<Clustercraft>();
                    var craft=go.GetComponent<CraftModuleInterface>();
                    for(int i=0;i<n;i++){
                        var row=arrivingModules[i];
                        var def=definitions[i];
                        row.Local=restoringOrbit118?BuildOrbitModule118(def,materials[i],row.Temp):
                            def.Build(row.Cell,Orientation.Neutral,null,materials[i],row.Temp,false);
                        craft.AddModule(row.Local.GetComponent<RocketModuleCluster>());
                    }
                    landedPeople=arrivingModules.Any(m=>HasPassenger(m.Device.Stores));
                    roomData=hasInterior?r.ReadBytes(data.Length-r.Position):null;
                    arrivalPadWorld=route.To;
                    roomDeadline=Time.realtimeSinceStartup+30;
                    if(restoringOrbit118){
                        ship.Init(hex,null);
                        ship.SetCraftStatus(Clustercraft.CraftStatus.InFlight);
                    }else ship.Init(pad.GetMyWorldLocation(),pad);
                    ship.SetRocketName(name);
                    var tag=go.GetComponent<FlightIdentity>();
                    if(entity!=Guid.Empty){
                        var used=new HashSet<Guid>();
                        foreach(var other in Components.Clustercrafts.Items){
                            if(other==null || other==ship)continue;
                            var origin=other.GetComponent<FlightIdentity>();
                            if(origin!=null)used.Add(string.IsNullOrEmpty(origin.Entity)?LocalEntity(other.GetComponent<KPrefabID>()):Guid.Parse(origin.Entity));
                        }
                        var unique=entity;
                        while(used.Contains(unique))unique=Guid.NewGuid();
                        tag.Entity=unique.ToString("N");
                        if(unique!=entity && four!=null){
                            four.AskIdentity("火箭 "+name,()=>{
                                if(tag==null || tag.Entity!=unique.ToString("N"))return false;
                                var old=Components.Clustercrafts.Items.Where(x=>x!=null && x!=ship)
                                    .Select(x=>x.GetComponent<FlightIdentity>()).Where(x=>x!=null &&
                                        (string.IsNullOrEmpty(x.Entity)?LocalEntity(x.GetComponent<KPrefabID>()):Guid.Parse(x.Entity))==entity).ToArray();
                                if(old.Length!=1)return false;
                                old[0].Entity=unique.ToString("N");tag.Entity=entity.ToString("N");return true;
                            });
                        }
                    }
                    if(placing!=null || restoringOrbit118){
                        tag.Source=owned.id;tag.Owner=tag.Launcher=binding.Local.ToString();
                        tag.Flight=(placing!=null?placing.Identity:replay119!=null?flight119:waiting.Id).ToString();
                        if(restoringOrbit118)Debug.Log("[Galaxy Orbit] restored "+tag.Flight+" W"+owned.id+" parts="+n);
                        return go;
                    }
                    ArrivalView view=null;
                    try{
                        view=go.AddComponent<ArrivalView>();
                        view.Begin(ship,pad);
                    }catch(Exception e){
                        if(view!=null)view.StopView();
                        Debug.LogWarning("[Galaxy Display] descent "+e.GetBaseException().Message);
                    }
                    var transfer=new CrewedFlight(replay119!=null?flight119:waiting.Id,CrewedFlight.Vehicle.Rocket,binding.Peer);
                    transfer.CommitLanding(new Dictionary<int,Guid>{{route.To,binding.Local}},route.To,binding.Local);
                    tag.Source=route.From;tag.Owner=transfer.Owner.ToString();tag.Launcher=binding.Peer.ToString();tag.Flight=(replay119!=null?flight119:waiting.Id).ToString();
                    Debug.Log("[Galaxy Crew] accepted ship "+name+" parts="+n);
                    return go;
                }
            }

            private bool FinishRocket()
            {
                if(arriving==null || Time.realtimeSinceStartup>roomDeadline)throw new InvalidDataException("火箭内部未就绪，暂停交割");
                var craft=arriving.GetComponent<CraftModuleInterface>();
                if(!restoringOrbit118 && (craft.CurrentPad==null || craft.CurrentPad.GetMyWorldId()!=arrivalPadWorld))return false;
                if(arrivingModules!=null){
                    foreach(var module in arrivingModules)RestoreSettings(module);
                    arrivingModules=null;
                }
                if(roomRows!=null){
                    foreach(var row in roomRows.OrderBy(item=>item.Kind=="building"?0:1)){
                        if(row.Local==null)throw new InvalidDataException("舱内对象创建失败 "+row.Kind+" "+row.Tag+" @"+row.Cell);
                        if(row.Kind=="building"){
                            RestoreSettings(row,arrivingCrew);
                            if(row.Cabin.Assigned>=0){
                                if(row.Cabin.Assigned>=arrivingCrew.Count)throw new InvalidDataException("舱内指派无效");
                                var assign=row.Local.GetComponent<Assignable>();
                                if(assign!=null)assign.Assign(arrivingCrew[row.Cabin.Assigned].assignableProxy.Get());
                            }
                        }
                        else if(row.Kind=="item")RestoreStack(row.Local,row.Items[0]);
                        else RestoreLife(row,roomRows);
                    }
                    for(int i=0;i<arrivingCrew.Count;i++)RestoreCarry(arrivingCrew[i],arrivingLoad[i]);
                    Debug.Log("[Galaxy Crew] restored cabin rows="+roomRows.Count+" people="+arrivingCrew.Count);
                    arrivingLoad.Clear();arrivingCrew.Clear();
                    roomRows=null;
                    saveAfter=Time.realtimeSinceStartup+0.5f;
                    return false;
                }
                if(roomData==null)return true;
                var door=craft.GetPassengerModule().GetComponent<ClustercraftExteriorDoor>();
                if(!door.HasTargetWorld() || door.GetInteriorDoor()==null)return false;
                var room=door.GetTargetWorld();
                if(restoringOrbit118){
                    // A newly paired interior starts with a ground link. Mirror
                    // the vanilla launch, preserving the pairing for OnLand.
                    var nav=door.GetComponent<NavTeleporter>();
                    nav.EnableTwoWayTarget(false);
                    nav.Deregister();
                    room.SetParentIdx(room.id);
                }
                using(var r=new CrewReader(roomData)){
                    int dx=checked(room.WorldOffset.x-r.ReadInt32()),dy=checked(room.WorldOffset.y-r.ReadInt32());
                    if(r.ReadInt32()!=room.WorldSize.x || r.ReadInt32()!=room.WorldSize.y)throw new InvalidDataException("航天舱尺寸不匹配");
                    roomRows=DecodeScene(room,r,dx,dy);
                    for(int y=0;y<room.WorldSize.y;y++)
                    for(int x=0;x<room.WorldSize.x;x++){
                        if(!r.ReadBoolean())continue;
                        int c=Grid.XYToCell(room.WorldOffset.x+x,room.WorldOffset.y+y);
                        var element=(SimHashes)r.ReadInt32();
                        float mass=r.ReadSingle(),temp=r.ReadSingle();
                        var disease=r.ReadByte();int germs=r.ReadInt32();
                        if(!InWorld(room,c) || ElementLoader.FindElementByHash(element)==null ||
                            !(mass>=0 && mass<=1e8f) || germs<0)
                            throw new InvalidDataException("舱内物质错误");
                        if(!Grid.Foundation[c])SimMessages.ReplaceElement(c,element,null,mass,Heat381.Matter(temp,element,mass),disease,germs);
                    }
                    foreach(var row in roomRows){
                        if(row.Kind=="building"){
                            var def=DefFor(row.Tag);
                            var mats=row.Materials.Select(m=>new Tag(m)).ToList();
                            if(row.Cabin==null)throw new InvalidDataException("舱内建筑设置为空");
                            // Native interiors may already contain a control station from the module template.
                            if(!row.Cabin.Planned){
                                var existing=Components.BuildingCompletes.GetWorldItems(room.id)
                                    .FirstOrDefault(b=>b!=null && b.Def==def && Grid.PosToCell(b)==row.Cell);
                                if(existing!=null){
                                    row.Local=existing.gameObject;
                                    continue;
                                }
                            }
                            row.Local=row.Cabin.Planned?
                                InstantiateSite(row,def,mats):
                                def.Build(row.Cell,(Orientation)row.Rotation,null,mats,Heat381.Building(row.Temp,def,mats[0]),false);
                        }else if(row.Kind=="item")row.Local=SpawnItem(row.Cell,row.Items[0]);
                        else{
                            var prefab=Prefab(row.Tag);
                            row.Local=GameUtil.KInstantiate(prefab,new Vector3(row.X,row.Y,prefab.transform.position.z),
                                row.Kind=="animal"?Grid.SceneLayer.Creatures:Grid.SceneLayer.BuildingFront);
                            var plant=row.Local.GetComponent<MutantPlant>();
                            if(plant!=null && row.Mutations!=null)plant.SetSubSpecies(row.Mutations.ToList());
                            // A planted crop must be attached by the plot before its first simulation tick.
                            if(row.Kind!="plant" || row.Cabin==null || row.Cabin.Planter<0)row.Local.SetActive(true);
                        }
                    }
                    Debug.Log("[Galaxy Crew] arriving "+string.Join(",",roomRows.Select(row=>row.Tag+"@"+row.Cell+(row.Cabin!=null && row.Cabin.Planter>=0?" plot="+row.Cabin.Planter:""))));
                    int count=r.ReadInt32();
                    if(count<0 || count>32)throw new InvalidDataException("乘员数量错误");
                    for(int i=0;i<count;i++){
                        int x=r.ReadInt32(),y=r.ReadInt32();
                        if(x<0 || y<0 || x>=room.WorldSize.x || y>=room.WorldSize.y)throw new InvalidDataException("乘员坐标错误");
                        int c=Grid.XYToCell(room.WorldOffset.x+x,room.WorldOffset.y+y);
                        if(!InWorld(room,c))throw new InvalidDataException("乘员越界");
                        arrivingLoad.Add(ReadDetail<Carry>(r));
                        using(var bytes=new CrewReader(r.ReadBytes(r.ReadInt32()))){
                            var stored=ReadPerson(bytes,true);
                            var dupe=MinionStorage.DeserializeMinion(stored,Grid.CellToPosCBC(c,Grid.SceneLayer.Move));
                            arrivingCrew.Add(dupe.GetComponent<MinionIdentity>());
                            Debug.Log("[Galaxy Crew] onboard "+dupe.GetProperName()+" W"+room.id);
                        }
                    }
                    if(!r.IsFinished)throw new InvalidDataException("未知舱内数据");
                    landedPeople|=count>0;
                }
                roomData=null;
                saveAfter=Time.realtimeSinceStartup+0.5f;
                return false;
            }
        }
    }
}
