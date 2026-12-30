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
        [ThreadStatic] private static string writingJournal376;
        // The native save owns the header and serializes into a fresh MemoryStream.
        // Hold its buffer only until zlib closes. Never pass scene objects to the writer.
        [ThreadStatic] private static Journal378 capture378;
        private sealed class Journal378 {
            internal string Path,Hash;
            internal byte[] Data;
            internal int Count;
            internal long Offset;
            internal Exception Failure;
            internal volatile bool Done;
            internal readonly System.Diagnostics.Stopwatch Time=System.Diagnostics.Stopwatch.StartNew();
            internal long Foreground;
            internal static void Body(FileStream file,byte[] data,int count){
                using(var z=new Ionic.Zlib.ZlibStream(file,Ionic.Zlib.CompressionMode.Compress,Ionic.Zlib.CompressionLevel.BestSpeed,true)){
                    z.Write(data,0,count);z.Flush();
                }
            }
            internal void Run(object unused){
                // Yield CPU to rendering and simulation. Restore pool priority on all exits.
                var thread=System.Threading.Thread.CurrentThread;
                bool lowered=false;
                try{
                    try{
                        if(thread.Priority==System.Threading.ThreadPriority.Normal){
                            thread.Priority=System.Threading.ThreadPriority.BelowNormal;
                            lowered=true;
                        }
                    }catch(SystemException){ /* unsupported on some runtimes */ }
                    using(var file=new FileStream(Path+".partial",FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
                        if(file.Length!=Offset)throw new IOException("Journal header changed");
                        file.Position=Offset;
                        Body(file,Data,Count);
                        if(file.Length<1024 || file.Length<=Offset)throw new IOException("Incomplete journal");
                        file.Flush(true);
                    }
                    Hash=Digest(Path+".partial");
                }catch(Exception ex){Failure=ex;}
                finally{
                    Data=null;
                    if(lowered)try{thread.Priority=System.Threading.ThreadPriority.Normal;}catch(SystemException){}
                    Done=true;
                }
            }
        }
        [HarmonyPatch]
        private static class CaptureCompression378 {
            static System.Reflection.MethodBase TargetMethod(){
                return AccessTools.Method(typeof(SaveLoader),"CompressContents",new[]{typeof(BinaryWriter),typeof(byte[]),typeof(int)});
            }
            static bool Prepare(){return TargetMethod()!=null;}
            static bool Prefix(BinaryWriter __0,byte[] __1,int __2,System.Reflection.MethodBase __originalMethod){
                var job=capture378;
                if(job==null || writingJournal376==null || job.Data!=null || __2<=0 || __2>__1.Length)return true;
                var file=__0.BaseStream as FileStream;
                if(file==null || !string.Equals(file.Name,System.IO.Path.GetFullPath(writingJournal376),StringComparison.OrdinalIgnoreCase))return true;
                var patches=Harmony.GetPatchInfo(__originalMethod);
                if(patches==null || patches.Prefixes.Count!=1 || patches.Postfixes.Count+patches.Transpilers.Count+patches.Finalizers.Count!=0)return true;
                __0.Flush();
                job.Offset=file.Position;job.Data=__1;job.Count=__2;
                return false;
            }
        }
        [HarmonyPatch(typeof(SaveLoader),"Save",typeof(string),typeof(bool),typeof(bool))]
        private static class JournalHousekeeping {
            private static void Collect(string file){
                if(writingJournal376==null || file!=writingJournal376)GC.Collect();
            }
            private static void Preview(Timelapser timelapser,string file,bool initial){
                if(writingJournal376==null || file!=writingJournal376)timelapser.SaveColonyPreview(file,initial);
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
                var collect=AccessTools.Method(typeof(GC),"Collect",Type.EmptyTypes);
                var preview=AccessTools.Method(typeof(Timelapser),"SaveColonyPreview",new[]{typeof(string),typeof(bool)});
                foreach(var ins in instructions){
                    if(ins.Calls(collect)){
                        var path=new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_1);
                        path.labels.AddRange(ins.labels);ins.labels.Clear();
                        yield return path;
                        ins.operand=AccessTools.Method(typeof(JournalHousekeeping),"Collect");
                    }else if(preview!=null && ins.Calls(preview)){
                        ins.opcode=System.Reflection.Emit.OpCodes.Call;
                        ins.operand=AccessTools.Method(typeof(JournalHousekeeping),"Preview");
                    }
                    yield return ins;
                }
            }
        }
        private static bool SaveLocked()
        {
            var mark=SkyMarker();
            return !internalSave && (FourWriting || Assigning || (pair!=null && pair.Matching) || committing!=null || (four!=null && (four.LocalUnsafe370 || four.Releasing124)) || finishingScene!=null || (pair!=null && pair.ApplyingScene) ||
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
                try{if(replay119!=null){Advance119();return;}TickFreight();}
                catch(Exception e){
                    if(committing!=this)throw;
                    if((fourLane || replay119!=null) && ViewFault(e)){ProtectScene370(e);return;}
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

            private Journal378 background378;
            private string journalKind378;
            private string SaveTransfer(string prefix,Guid id)
            {
                if(four!=null && four.Releasing124 && !prefix.StartsWith("Four-Relinquish-W",StringComparison.Ordinal))
                    throw new IOException(LocaleGT.T("正在处理交割或改派，暂时无法保存。"));
                if(four!=null && four.LocalUnsafe370)throw new IOException(LocaleGT.T("本地交割中断，请重读安全档"));
                string folder=Path.GetDirectoryName(SaveLoader.GetActiveSaveFilePath());
                // An imported save may live outside the directory used for local recovery.
                if(!Path.GetFullPath(folder).StartsWith(Path.GetFullPath(Util.RootFolder()).TrimEnd('/','\\')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)){
                    folder=Path.Combine(FreightRoot,"Safe",binding.Local.ToString("N"));
                    Directory.CreateDirectory(folder);
                }
                bool journal=fourLane && prefix.StartsWith("Four-P",StringComparison.Ordinal);
                if(journal){
                    folder=Path.Combine(FreightRoot,"Four","Journal",binding.Local.ToString("N"));
                    Directory.CreateDirectory(folder);
                    if(!PlainPath(folder))throw new IOException("交割目录异常，暂停写入");
                }
                string before=!fourLane?null:prefix=="Transit"?"发射前":prefix=="BeforeWarp"?"传送前":prefix=="Orbital"?"投放前":null;
                string path=before!=null || prefix=="Four-Manual"?NewLocalSave():Path.Combine(folder,"Galaxy-"+prefix+"-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".sav");
                // A torn file must never be selected by journal/recovery scans.
                bool rescue125=prefix=="Four-Rescue125";
                if(rescue125)path=NewLocalSave();
                string output=journal || rescue125?path+".partial":path;
                if(File.Exists(path) || File.Exists(output))throw new IOException("交割存档保存失败，未确认 "+id);
                try{
                    try{
                        internalSave=true;
                        if(journal)writingJournal376=output;
                        if(journal && journalKind378!=null)capture378=new Journal378{Path=path};
                        if(SaveLoader.Instance.Save(output,false,false)!=output)
                            throw new IOException("交割存档保存失败，未确认 "+id);
                    if(capture378!=null && capture378.Data!=null){
                            persistPoint370=four.SnapshotPoint370(path,journalKind378,peerSeat,id);
                            var job=capture378;
                            job.Foreground=job.Time.ElapsedMilliseconds;
                            if(!System.Threading.ThreadPool.QueueUserWorkItem(job.Run))throw new IOException("Journal worker unavailable");
                            background378=job;
                            return path;
                        }
                    }finally{Journal383.End();capture378=null;writingJournal376=null;internalSave=false;}
                    using(var file=new FileStream(output,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){
                        if(file.Length<1024)throw new IOException("交割存档不完整");
                        file.Flush(true);
                    }
                    if(journal || rescue125){
                        File.Move(output,path);
                        if(rescue125)SaveLoader.SetActiveSaveFilePath(path);
                        if(KCrashReporter.MOST_RECENT_SAVEFILE==output)KCrashReporter.MOST_RECENT_SAVEFILE=path;
                    }
                }finally{
                    if((journal || rescue125) && background378==null && File.Exists(output))try{File.Delete(output);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                if(before!=null)four.Remember(path,before,true,this);
                return path;
            }
        }
    }
}
