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
        // Direct deployment and auto deployment both use this entry. Run ONI's
        // own Storage.Transfer loop, intercepting only its synchronous Travel calls.
        [ThreadStatic] private static OrbitalBatch deploying;
        private sealed class OrbitalBatch
        {
            internal OrbitalDeployCargoModule.StatesInstance Module;
            internal AxialI From,To;
            internal readonly List<GameObject> Pods=new List<GameObject>();
        }
        [HarmonyPatch(typeof(OrbitalDeployCargoModule.StatesInstance),"DeployCargoPods")]
        private static class DeployOrbit
        {
            private static bool Prefix(OrbitalDeployCargoModule.StatesInstance __instance,Storage ___storage)
            {
                if(!SplitFlight())return true;
                if(deploying!=null)return deploying.Module==__instance;
                if(___storage.MassStored()<=0)return true;
                if(OfflineGuest()){
                    var ship=__instance.GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>();
                    var body=ship.GetOrbitAsteroid();
                    if(body!=null && OfflineTrip(ship,false)){
                        int world=body.GetComponent<WorldContainer>().id;
                        if(LocalScene(world))return true;
                        if(FourCanSend(world))return FreightFor(world).Deploy(__instance,___storage);
                    }
                    Show("请先登陆占领，向好友投放需要联机");return false;
                }
                return pair.Deploy(__instance,___storage);
            }
        }
        [HarmonyPatch(typeof(RailGunPayload.StatesInstance),"Travel")]
        private static class CaptureOrbitalPods
        {
            private static bool Prefix(RailGunPayload.StatesInstance __instance,AxialI __0,AxialI __1)
            {
                var b=deploying;
                if(b==null)return true;
                if(__0!=b.From || __1!=b.To || b.Pods.Contains(__instance.gameObject) ||
                    b.Pods.Count>=OrbitalCargoModuleConfig.NUM_CAPSULES)
                    throw new InvalidDataException("轨道货舱数量或航线异常");
                b.Pods.Add(__instance.gameObject);
                return false;
            }
        }

        private sealed partial class PairRoom
        {
            private const int OrbitalCode=-23201;
            private static bool IsOrbital(byte[] frame){return frame!=null && frame.Length>=16 && BitConverter.ToInt32(frame,8)==OrbitalCode;}
            private StackView[][] reviewedPods;
            private static StackView[][] ReadOrbit(byte[] frame,RouteIds route,List<int> errors=null)
            {
                using(var r=new BinaryReader(new MemoryStream(frame))){
                    r.BaseStream.Position=12;
                    int count=r.ReadInt32();
                    if(count<=0 || count>OrbitalCargoModuleConfig.NUM_CAPSULES)throw new InvalidDataException("轨道货舱数量异常");
                    var pods=new StackView[count][];int offset=0;
                    for(int i=0;i<count;i++){
                        int n=r.ReadInt32();
                        if(n<12 || n>frame.Length-r.BaseStream.Position)throw new InvalidDataException("轨道货舱清单损坏");
                        pods[i]=ParseGoods(r.ReadBytes(n),route.From,route.To,errors,offset);
                        offset=pods.Take(i+1).Sum(p=>p.Length)+(errors==null?0:errors.Count);
                    }
                    if(r.BaseStream.Position!=frame.Length)throw new InvalidDataException("未知轨道货舱数据");
                    return pods;
                }
            }
            internal bool CanUseShip(Clustercraft ship)
            {
                var tag=ship==null?null:ship.GetComponent<FlightIdentity>();
                Guid id;
                return tag!=null && (fourLane?TradeReady && SameScene() && !four.Locked(ship):OnlineDock()) && !tag.Retiring && tag.LandingCell<0 && !MiningLock(ship) &&
                    tag.Launcher==binding.Local.ToString() && tag.Owner==tag.Launcher && LocalPlanet(tag.Source) &&
                    Guid.TryParse(tag.Flight,out id) && id!=Guid.Empty;
            }
            internal bool Deploy(OrbitalDeployCargoModule.StatesInstance module,Storage store)
            {
                var ship=module.gameObject.GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>();
                var asteroid=ship.GetOrbitAsteroid();
                if(asteroid==null)return false;
                int target=asteroid.GetComponent<WorldContainer>().id;
                if(!CanUseShip(ship)){Show("火箭归属、连接或交割未就绪，暂停投放");return false;}
                if(LocalPlanet(target))return true;
                if(!PeerDestination(target)){Show("目标星球尚未确认归属，货物保留在火箭上");return false;}
                if(!DockReady() || staged!=null || !Game.Instance.CanSave()){Show("交割忙，请稍后重新投放");return false;}
                bool started=false;
                try{
                    if(CurrentHead()!=head)throw new InvalidDataException("交割存档分叉");
                    var route=CheckedRoute(ship.GetComponent<FlightIdentity>().Source,target,false);
                    var mass=store.MassStored();
                    var preview=EncodeCargo(store,false,route);
                    if(!(mass>0 && mass<=OrbitalCargoModuleConfig.TOTAL_STORAGE_MASS+0.01f) ||
                        preview.Length+64*OrbitalCargoModuleConfig.NUM_CAPSULES>PairProtocol.FreightLimit-128)
                        throw new InvalidDataException("请减少单批投放的物品或属性数量");
                    var next=Ledger.Read(durable.Encode(true));
                    next.Previous=next.Id;next.Id=Guid.NewGuid();next.Sent=checked(next.Sent+1);
                    SaveTransfer("Orbital",next.Id);
                    var batch=new OrbitalBatch{Module=module,From=ship.Location,To=asteroid.Location};
                    committing=this;started=true;
                    deploying=batch;
                    try{module.DeployCargoPods();}finally{deploying=null;}
                    using(var s=new MemoryStream())
                    using(var w=new BinaryWriter(s)){
                        w.Write(route.From);w.Write(route.To);w.Write(OrbitalCode);w.Write(batch.Pods.Count);
                        foreach(var pod in batch.Pods){
                            var bytes=EncodeCargo(pod.GetComponent<Storage>(),true,route);
                            w.Write(bytes.Length);w.Write(bytes);
                        }
                        if(s.Length>PairProtocol.FreightLimit-57)throw new InvalidDataException("轨道批次过大");
                        next.Cargo=s.ToArray();
                    }
                    var contents=ReadOrbit(next.Cargo,route);
                    if(store.MassStored()!=0 || Math.Abs(contents.Sum(p=>p.Sum(i=>i.Mass))-mass)>0.01f)
                        throw new InvalidDataException("轨道分舱未完成");
                    foreach(var pod in batch.Pods){
                        DrainCargo(pod.GetComponent<Storage>());
                        Util.KDestroyGameObject(pod);
                    }
                    OutgoingOffer=null;
                    BeginWrite(next);delivered=false;
                    Debug.Log("[Galaxy Orbital] dispatch "+route+" "+next.Id+" pods="+contents.Length+" kg="+mass);
                }catch(Exception e){
                    string reason=e.GetBaseException().Message;
                    if(started){
                        if(fourLane && ViewFault(e)){ProtectScene370(e);return false;}
                        broken=true;fault="轨道投放中断，已锁定保存，请读回安全档。"+reason;
                        SafetyAlert(fault);Debug.LogWarning("[Galaxy Orbital] "+e);
                    }else if(fourLane && ViewFault(e)){PauseInvalidTransfer(e);return false;}
                    Show(fault??("无法投放，货物保留在火箭上。"+reason));
                }
                return false;
            }
            private GameObject[] orbitArrivals;
            private GameObject ReceiveOrbit(byte[] data,RouteIds route)
            {
                var pods=ReadOrbit(data,route);
                orbitArrivals=pods.Select(p=>Land(p,route,true)).ToArray();
                Debug.Log("[Galaxy Orbital] receive "+route+" "+waiting.Id+" pods="+pods.Length);
                return orbitArrivals[0];
            }
            private void CheckOrbit()
            {
                var route=ReadRoute(waiting.Cargo,true);
                var pods=reviewedPods??ReadOrbit(waiting.Cargo,route);
                if(orbitArrivals==null || orbitArrivals.Length!=pods.Length)throw new InvalidDataException("缺少到站货舱");
                for(int i=0;i<pods.Length;i++){
                    var pod=orbitArrivals[i];
                    if(pod==null || pod.GetMyWorldId()!=route.To ||
                        Math.Abs(pod.GetComponent<Storage>().MassStored()-pods[i].Sum(v=>v.Mass))>0.01f)
                        throw new InvalidDataException("到站货舱不完整，停止确认");
                }
            }
        }
    }
}
