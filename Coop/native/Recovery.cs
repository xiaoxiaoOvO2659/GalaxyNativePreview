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
        // Reconstruct the original room, never negotiate a new origin on reconnect.
        private static PairBinding RecoverBinding()
        {
            var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            var local=SaveLoader.Instance.GameInfo.colonyGuid;
            var room=local.ToByteArray();
            int home=ClusterManager.Instance.GetStartWorld().id;
            bool host=home==room[14];
            Guid peer;
            if(marker==null || !marker.Crewless || !Guid.TryParse(marker.Peer,out peer) ||
                local==Guid.Empty || peer==Guid.Empty || room[14]==room[15] || home!=room[host?14:15])
                throw new InvalidDataException("缺少有效的共同开局分档，无法恢复联机");
            room[0]^=(byte)(host?1:2);
            var result=new PairBinding{Binding=new Guid(room),Host=host,Local=local,Peer=peer,
                NativeHome=home,NativePeer=room[host?15:14]};
            if(result.Binding==Guid.Empty || !result.PairedOrigin())
                throw new InvalidDataException("配对星球或殖民地编号不匹配");
            return result;
        }

        // The room keeps only the local commit after transport disposal. No
        // packets, new departures or receipts are allowed during this drain.
        private static PairRoom committing;
        private static bool internalSave;
        private static bool SaveLocked()
        {
            var mark=SkyMarker();
            return !internalSave && (FourWriting || Assigning || (pair!=null && pair.Matching) || committing!=null || (four!=null && four.LocalUnsafe370) || finishingScene!=null || (pair!=null && pair.ApplyingScene) ||
                (pair!=null && pair.Moving) || (mark!=null && (mark.ImpactPlaying || mark.StoryPlaying>0)));
        }
        [HarmonyPatch(typeof(Game),"CanSave")]
        private static class SaveBarrier
        {
            private static void Postfix(ref bool __result){if(SaveLocked())__result=false;}
        }
        private static bool ResumeTransport()
        {
            if(pair!=null && !pair.SameScene())StopPair(null);
            if(finishingScene!=null){
                if(finishingScene.SameScene()){
                    finishingScene.DrainScene();
                    if(finishingScene.ApplyingScene)return false;
                }
                finishingScene=null;
            }
            if(committing==null)return true;
            if(!committing.SameScene()){committing=null;return true;}
            if(committing==pair)return true;
            committing.Drain();
            return false;
        }

        [HarmonyPatch(typeof(CargoLander.StatesInstance),"DoLand")]
        private static class FinishPioneer
        {
            private static void Postfix(CargoLander.StatesInstance __instance)
            {
                var tag=__instance.gameObject.GetComponent<TransitOrigin>();
                if(tag!=null)tag.Descending=false;
            }
        }
        private sealed partial class PairRoom
        {
            private bool broken;
            private float nextWarning;
            internal bool SameScene(){return owned!=null && owned==ClusterManager.Instance.GetStartWorld() &&
                (replica==null || replica==SaveGame.Instance.GetComponent<SubscribedPlanet>());}
            internal void Drain()
            {
                if(broken){
                    if(Time.realtimeSinceStartup>=nextWarning){
                        Show("交割中断，已锁定保存，请读回上一次安全存档。记录 "+journal);
                        nextWarning=Time.realtimeSinceStartup+10;
                    }
                    return;
                }
                try{
                    TickScene();
                    if(move!=null)AdvanceMove();else CommitTick();
                }catch{broken=true;throw;}
            }
            internal void CommitTick()
            {
                try{TickFreight();}
                catch(Exception e){
                    if(committing!=this)throw;
                    if(fourLane && ViewFault(e)){ProtectScene370(e);return;}
                    broken=true;
                    UnityEngine.Debug.LogWarning("[Galaxy Transit] commit stopped "+e);
                    throw new IOException("交割未完成，禁止保存，请重读最近安全存档。"+e.GetBaseException().Message,e);
                }
            }
            private static Guid DispatchId(GameObject pod)
            {
                var ship=pod.GetComponent<FlightIdentity>();
                Guid id;
                if(!Guid.TryParse(ship!=null?(ship.Handoff??ship.Flight):pod.GetComponent<TransitOrigin>().Transfer,out id) || id==Guid.Empty)
                    throw new InvalidDataException("缺少有效运输编号");
                return id;
            }
            private void ResumeDepartures()
            {
                var seen=new HashSet<Guid>();
                foreach(var root in SaveLoader.Instance.saveManager.GetLists().Values.SelectMany(g=>g).ToArray()){
                    if(root==null)continue;
                    var pod=root.gameObject;
                    var ship=pod.GetComponent<FlightIdentity>();
                    if(ship!=null && ship.LandingCell>=0){
                        if(fourLane && Grid.IsValidCell(ship.LandingCell) && !PeerDestination(Grid.WorldIdx[ship.LandingCell]))continue;
                        if(!Grid.IsValidCell(ship.LandingCell) || ship.Launcher!=binding.Local.ToString() || ship.Owner!=ship.Launcher || !LocalPlanet(ship.Source) ||
                            !PeerDestination(Grid.WorldIdx[ship.LandingCell]) ||
                            pod.GetComponent<Clustercraft>().Status!=Clustercraft.CraftStatus.InFlight)
                            throw new InvalidDataException("待交割火箭的归属或状态异常");
                        landingPads.Add(pod,ship.LandingCell);
                        AtBoundary(pod);
                    }
                    var tag=pod.GetComponent<TransitOrigin>();
                    if(tag==null)continue;
                    if(fourLane && !PeerDestination(tag.RescueTarget>=0?tag.RescueTarget:IsDropLander(pod)?pod.GetMyWorldId():
                        pod.GetComponent<ClusterDestinationSelector>()==null?-1:pod.GetComponent<ClusterDestinationSelector>().GetDestinationWorld()))continue;
                    if(tag.RescueTarget>=0){
                        var target=ClusterManager.Instance.GetWorld(tag.RescueTarget);
                        if(target==null || target.IsModuleInterior || !LocalPlanet(tag.Source) || !IsEscapeOrDebris(pod))
                            throw new InvalidDataException("在途救生物归属异常");
                        var destination=target.GetComponent<ClusterGridEntity>().Location;
                        bool reached=pod.GetComponent<BallisticClusterGridEntity>().Location==destination;
                        Guid rescueId;
                        if(!Guid.TryParse(tag.Transfer,out rescueId) || rescueId==Guid.Empty || tag.Queued && !reached)
                            throw new InvalidDataException("在途救生物编号或位置错误");
                        if(reached)RescueArrived(pod);
                        continue;
                    }else if(IsDropLander(pod)){
                        if(tag.Descending){
                            if(pod.GetComponent<MinionStorage>()!=null && pod.GetComponent<MinionStorage>().GetStoredMinionInfo().Count!=1)
                                throw new InvalidDataException("在途太空员舱乘员数异常");
                            var sm=pod.GetSMI<CargoLander.StatesInstance>();
                            if(!sm.IsInsideState(sm.sm.landing)){
                                sm.OnJettisoned();
                                sm.GoTo(sm.sm.landing);
                            }
                            if(PeerDestination(pod.GetMyWorldId()))AtBoundary(pod);
                        }
                    }else if((binding.Host || fourLane) && pod.GetComponent<KPrefabID>().PrefabTag.Name==RailGunPayloadConfig.ID){
                        var selector=pod.GetComponent<ClusterDestinationSelector>();
                        if(PeerDestination(selector.GetDestinationWorld()) && pod.GetSMI<RailGunPayload.StatesInstance>().IsTraveling() &&
                            pod.GetComponent<BallisticClusterGridEntity>().Location==selector.GetDestination())AtBoundary(pod);
                    }
                    if(tag.Queued)AtBoundary(pod);
                }
                foreach(var pod in departures){
                    var id=DispatchId(pod);
                    if(!seen.Add(id) || id==durable.Id || id==durable.Receipt)
                        throw new InvalidDataException("存档中存在重复的在途运输编号 "+id);
                    Debug.Log("[Galaxy Transit] resumed "+Departure(pod)+" "+id);
                }
            }

            private string SaveTransfer(string prefix,Guid id)
            {
                if(four!=null && four.LocalUnsafe370)throw new IOException(LocaleGT.T("本地交割中断，请重读安全档"));
                string folder=Path.GetDirectoryName(SaveLoader.GetActiveSaveFilePath());
                // An imported save may live outside the directory used for local recovery.
                if(!Path.GetFullPath(folder).StartsWith(Path.GetFullPath(Util.RootFolder()).TrimEnd('/','\\')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)){
                    folder=Path.Combine(FreightRoot,"Safe",binding.Local.ToString("N"));
                    Directory.CreateDirectory(folder);
                }
                if(fourLane && prefix.StartsWith("Four-P",StringComparison.Ordinal)){
                    folder=Path.Combine(FreightRoot,"Four","Journal",binding.Local.ToString("N"));
                    Directory.CreateDirectory(folder);
                    if(!PlainPath(folder))throw new IOException("交割目录异常，暂停写入");
                }
                string before=!fourLane?null:prefix=="Transit"?"发射前":prefix=="BeforeWarp"?"传送前":prefix=="Orbital"?"投放前":null;
                string path=before!=null || prefix=="Four-Manual"?NewLocalSave():Path.Combine(folder,"Galaxy-"+prefix+"-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".sav");
                try{
                    internalSave=true;
                    if(File.Exists(path) || SaveLoader.Instance.Save(path,false,false)!=path)
                        throw new IOException("交割存档保存失败，未确认 "+id);
                }finally{internalSave=false;}
                using(var file=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){
                    if(file.Length<1024)throw new IOException("交割存档不完整");
                    file.Flush(true);
                }
                if(before!=null)four.Remember(path,before,true);
                return path;
            }
        }
    }
}
