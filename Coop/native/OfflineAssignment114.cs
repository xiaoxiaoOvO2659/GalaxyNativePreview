using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using HarmonyLib;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class PairRoom {
        internal void Reactivate114(){RefreshOwnerNetworks();}
    }
    private sealed partial class FourSession {
        // A takeover transfers authority over an existing copy. It is never a
        // freight receipt and never replays passengers, stored cargo or rewards.
        private sealed class Decision114 {
            internal int World,From,To;
            internal byte[] Cache,Wire;
            internal bool Ready,SceneTouched,Observer120,WaitingPod120,Spawned120;
            internal string Before,Backup,DigestBefore,ActiveBefore;
            internal string OfferedBranch117;
            internal bool ReviewBranch117;
            internal System.Action Undo;
            internal float LastProgress;
            internal int Count;
            internal Stamp115 Target;
            internal readonly List<Packet115> Import=new List<Packet115>();
            internal Guid Id;
            internal string Record {get{return Id.ToString("N")+"/"+From+"/"+To;}}
        }
        private sealed partial class Pipe {
            internal readonly HashSet<Guid> acknowledged114=new HashSet<Guid>();
            internal Guid offered114;
        }
        private Decision114 current114;
        private bool applied114,approved114;
        internal int releaseWorld114=-1,releaseTo114=-1;
        private int retiring114=-1;
        private float retry114;
        // An authenticated order can be offered again as soon as the restored
        // seat reconnects. Do not loop through native reloads on a full disk.
        private static readonly HashSet<Guid> failedReceipts117=new HashSet<Guid>();
        internal bool SelectingObserver120 {get{return current114!=null && current114.Observer120 && current114.To==me && !applied114 && approved114;}}
        private bool TakeoverLocked117 {get{return current114!=null && current114.Undo!=null;}}
        private const string Control114="GT-Ownership-115";
        private const int Signature114=0x1157a51;
        private const string Update114="房主已离线改派星球，请更新至 V0.3.115 或更高版本";
        // A former owner may have missed more than one reassignment. Retain
        // the seats that can still have a live copy, without replaying old moves.
        private void RecordDecision114(Decision114 d){
            if(Mark.Takeovers114==null)Mark.Takeovers114=new Dictionary<int,string>();
            string previous;
            var record=d.Record;
            if(me==0 && Mark.Takeovers114.TryGetValue(d.World,out previous)){
                var seats=previous.Split('/').Skip(1).Where(n=>n!=d.From.ToString() && n!=d.To.ToString()).Distinct();
                foreach(string seat in seats)record+="/"+seat;
            }
            Mark.Takeovers114[d.World]=record;
        }
        private bool PendingDecision114(int world){
            string record;
            return current114!=null && current114.World==world ||
                Mark.Takeovers114!=null && Mark.Takeovers114.TryGetValue(world,out record) &&
                Enumerable.Range(1,Size-1).Any(i=>Online(i) && links[i].offered114!=Guid.Empty &&
                    record.StartsWith(links[i].offered114.ToString("N")+"/",StringComparison.Ordinal));
        }
        private void ResetDecision114(){
            if(TakeoverLocked117)return;
            current114=null;applied114=approved114=false;
            survey115=null;reviewCopies115=null;choices115.Clear();
            releaseWorld114=releaseTo114=-1;retry114=0;
        }
        private bool ParticipantWriting121(int a,int b){
            return (a!=me && lanes[a]!=null && lanes[a].InWrite) || (b!=me && lanes[b]!=null && lanes[b].InWrite);
        }
        private bool Busy114(){
            return Frozen || damaged || change!=null || committing!=null || activeSave!=null || Applying ||
                decode!=null || retiring>=0 || Mark.ImpactPlaying || Mark.StoryPlaying>0 ||
                LocalUnsafe370 || finishingScene!=null || (!TakeoverLocked117 && delayedSaves.Count!=0) ||
                lanes.Any(l=>l!=null && l.BlocksUnrelated121) || !(TakeoverLocked117?CanWriteGroup():Game.Instance.CanSave());
        }
        private bool Observer120(int dest){
            return dest>0 && dest<Size && Mark.FourHomes[dest]<0 && Published(Mark,dest).Length==0;
        }
        private bool FirstWorld120(int world,int dest){
            return Observer120(dest) && Reserved387(Mark,world) && SeatOf(Mark,world)<0 &&
                !PendingColony(Mark,world) && !Disputed(world) && !Enrolling110(world) &&
                ClusterManager.Instance.GetWorld(world)!=null && GroundCrew(ClusterManager.Instance.GetWorld(world))==0;
        }
        internal void ForceWorld114(int world,int dest){
            bool observer=FirstWorld120(world,dest);
            int source=observer?0:SeatOf(Mark,world);
            if(me!=0 || !FourHost || instance==Guid.Empty || source<0 || source>=Size || dest<0 || dest>=Size ||
                source==dest || world<0 || world>=255 || ClusterManager.Instance.GetWorld(world)==null ||
                ClusterManager.Instance.GetWorld(world).IsModuleInterior || Enrolling110(world) || Disputed(world) ||
                (!observer && Online(source) && Online(dest)))throw new IOException("归属不符或改派目标无效");
            if(ParticipantWriting121(source,dest) || Busy114() || current114!=null || reviewCopies115!=null || PendingDecision114(world) || pending389!=null || Mark.FourPending.ContainsKey(source) || Mark.FourPending.ContainsKey(dest))
                throw new IOException("请房主先完成当前交接");
            var d=new Decision114{Observer120=observer,World=world,From=source,To=dest,Id=Guid.NewGuid()};
            if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
            current114=d;approved114=true;
            try{if(!observer)BeginSurvey115(d);ApplyDecision114(d);}
            catch(Exception ex){
                if(!RollbackDecision117(ex))ResetDecision114();
                throw;
            }
        }
        internal void ResolveRelease114(bool accept){
            if(current114==null || releaseWorld114<0 || retiring114>=0)return;
            if(!accept){ResetDecision114();SteamLobby.Instance.PlayOffline();return;}
            if(current114.To==me){failedReceipts117.Remove(current114.Id);current114.ReviewBranch117=false;}
            approved114=true;releaseWorld114=releaseTo114=-1;retry114=0;
        }
        private void TickDecision114(){
            if(current114==null || applied114 || !approved114 || Time.realtimeSinceStartup<retry114 || Busy114() || ParticipantWriting121(current114.From,current114.To))return;
            if(me!=0 && current114.To==me && (current114.ReviewBranch117 || failedReceipts117.Contains(current114.Id))){
                approved114=false;releaseWorld114=current114.World;releaseTo114=me;
                SteamLobby.Instance.ShowRelease114();return;
            }
            try{ApplyDecision114(current114);}
            catch(Exception ex){
                if(RollbackDecision117(ex))return;
                retry114=Time.realtimeSinceStartup+10;
                Debug.LogWarning("[Galaxy Takeover] "+ex);
                SafetyAlert(LocaleGT.T("离线改派未保存，保留原档")+" "+ex.Message);
            }
        }
        // The rollback point must precede DetachColony, which also removes
        // OfflineClaims, ColonyBackups and OwnerBuildings. Clone only maps
        // mutated in place. Native objects can only be restored by a real load.
        private static void StageDecision117(SubscribedPlanet m,Decision114 d){
            var rulers=m.FourRulers;var owners=m.FourOwners;var previous=m.Takeovers114;
            var cache=m.TakeoverCache115;var claims=m.OfflineClaims;var peers=m.PeerClaims;
            var seen=m.FourSeen;var history=m.FourHistory;var relinquished=m.Relinquished;
            var yielded=m.Yield110;var buildings=m.OwnerBuildings;var backups=m.ColonyBackups;
            var stories=m.LocalStories;var offered=m.OfferedStories;
            var day120=m.CycleBase113;var population120=m.InitialPopulation;
            var reserves=m.ReserveIds;var reserveHistory=m.ReserveHistory110;var warp=m.FourWarpPairs;
            d.Undo=()=>{
                m.FourRulers=rulers;m.FourOwners=owners;m.Takeovers114=previous;
                m.TakeoverCache115=cache;m.OfflineClaims=claims;m.PeerClaims=peers;
                m.FourSeen=seen;m.FourHistory=history;m.Relinquished=relinquished;
                m.Yield110=yielded;m.OwnerBuildings=buildings;m.ColonyBackups=backups;
                m.LocalStories=stories;m.OfferedStories=offered;
                m.CycleBase113=day120;m.InitialPopulation=population120;
                m.ReserveIds=reserves;m.ReserveHistory110=reserveHistory;m.FourWarpPairs=warp;
            };
            m.FourRulers=rulers.ToArray();m.FourOwners=new Dictionary<int,int>(owners);
            if(previous!=null)m.Takeovers114=new Dictionary<int,string>(previous);
            if(yielded!=null)m.Yield110=new Dictionary<int,int>(yielded);
            if(buildings!=null)m.OwnerBuildings=new Dictionary<int,byte[]>(buildings);
            if(backups!=null)m.ColonyBackups=new Dictionary<int,string>(backups);
            if(stories!=null)m.LocalStories=new Dictionary<int,int>(stories);
            if(offered!=null)m.OfferedStories=new Dictionary<int,int>(offered);
        }
        private string RecoveryPath117(Decision114 d){
            foreach(var path in new[]{d.Before,d.Backup}){
                try{
                    if(PlainPath(path) && Digest(path)==d.DigestBefore)
                        return CheckFile(FourColony(room,me),path);
                }catch(Exception ex){Debug.LogWarning("[GT Takeover] backup "+ex.Message);}
            }
            throw new IOException(LocaleGT.T("改派保存不完整"));
        }
        private Decision114 release124;
        internal bool Releasing124 {get{return release124!=null;}}
        private void StartRelease124(int id,int winner){
            if(release124!=null || current114!=null || committing!=null || Applying ||
               activeSave!=null || delayedSaves.Count!=0 || LocalUnsafe370 || !Game.Instance.CanSave())
                throw new IOException(LocaleGT.T("正在处理交割或改派，暂时无法保存。"));
            var d=new Decision114{World=id,To=winner,ActiveBefore=SaveLoader.GetActiveSaveFilePath()};
            try{
                d.Before=Checkpoint("Manual");
                d.DigestBefore=Digest(d.Before);
                string folder=Path.Combine(FreightRoot,"Four","Takeovers",LocalId);
                Directory.CreateDirectory(folder);
                d.Backup=Path.Combine(folder,"Release-W"+id+"-"+Guid.NewGuid().ToString("N")+".sav");
                PublishCopy386(d.Before,d.Backup,d.DigestBefore,".ok","改派保存不完整");
                IndexDecision114(d.Before,"星球改派前");
                StageDecision117(Mark,d);
            }catch{
                if(d.Undo!=null)d.Undo();
                SaveLoader.SetActiveSaveFilePath(d.ActiveBefore);throw;
            }
            release124=d;retiring=id;d.LastProgress=Time.realtimeSinceStartup;
            try{
                if(Mark.OfflineClaims==null)Mark.OfflineClaims=new int[0];
                Codec.DetachColony(id);YieldReserve110(id,winner);
            }catch(Exception ex){RestoreRelease124(d,ex);}
        }
        private void TickRelease124(){
            var d=release124;
            try{
                if(Components.LiveMinionIdentities.GetWorldItems(d.World).Count!=0 || !CanWriteGroup()){
                    if(Time.realtimeSinceStartup-d.LastProgress<100)return;
                    throw new TimeoutException("Release W"+d.World);
                }
                Checkpoint("Relinquish-W"+d.World);
                retiring=-1;release124=null;
            }catch(Exception ex){RestoreRelease124(d,ex);}
        }
        private void RestoreRelease124(Decision114 d,Exception error){
            // Detached native passengers require a verified reload. Never replay cargo or publish a release here.
            Debug.LogWarning("[GT release] rollback W"+d.World+" "+error);
            damaged=true;d.Undo();release124=null;retiring=-1;
            string note=LocaleGT.T("清退失败，正在恢复清退前存档")+" W"+d.World;
            try{
                var path=RecoveryPath117(d);
                SafetyAlert(note);
                LoadingOverlay.Load(()=>{
                    if(four!=this || ClosingRoom)return;
                    try{historyLoad349=true;LoadScreen.DoLoad(path);}
                    catch(Exception ex){LoadingOverlay.Clear();SafetyAlert(path+" "+ex.Message);}
                    finally{historyLoad349=false;}
                });
            }catch(Exception ex){SafetyAlert(d.Backup+" "+ex.Message);}
        }
        private bool RollbackDecision117(Exception error){
            if(!TakeoverLocked117)return false;
            var d=current114;
            Debug.LogWarning("[GT Takeover] rollback W"+d.World+" "+error);
            d.Undo();d.Undo=null;retiring114=-1;
            string text=LocaleGT.T("离线改派未保存，保留原档")+" W"+d.World+" "+error.GetBaseException().Message;
            try{SaveLoader.SetActiveSaveFilePath(d.ActiveBefore);}
            catch(Exception ex){Debug.LogWarning("[GT Takeover] active path "+ex.Message);}
            if(!d.SceneTouched){
                try{RefreshSubscriptions();probe=0;}
                catch(Exception ex){Debug.LogWarning("[GT Takeover] refresh "+ex.Message);}
                if(me==0)ResetDecision114();
                else retry114=Time.realtimeSinceStartup+10;
                assignInfo=text;SafetyAlert(text);return true;
            }
            // Never tick or serialize a colony after native passengers, rocket
            // interiors, or imported buildings may have changed. The regular
            // scene cleanup restores auto-connect from the paired save.
            damaged=true;
            if(me!=0 && d.To==me)failedReceipts117.Add(d.Id);
            ResetDecision114();
            try{
                var path=RecoveryPath117(d);
                SafetyAlert(text+" · "+LocaleGT.T("正在恢复改派前的本地存档"));
                LoadingOverlay.Load(()=>{
                    if(four!=this || ClosingRoom)return;
                    try{historyLoad349=true;LoadScreen.DoLoad(path);}
                    catch(Exception ex){LoadingOverlay.Clear();SafetyAlert(text+" · "+path+" "+ex.Message);}
                    finally{historyLoad349=false;}
                });
            }catch(Exception ex){
                SafetyAlert(text+" · "+d.Backup+" "+ex.Message);
            }
            return true;
        }
        internal bool DisputedForImport117(int id){
            return Disputed(id) && !(current114!=null && current114.World==id &&
                approved114 && current114.OfferedBranch117!=null && HostReportOnly117(id));
        }
        private void ApplyDecision114(Decision114 d){
            if(Time.frameCount<readyFrame115 || (me==0 && !CompleteSurvey115(d)))return;
            int id=d.World;
            var world=ClusterManager.Instance.GetWorld(id);
            int old=SeatOf(Mark,id);
            if(world==null || world.IsModuleInterior || DisputedForImport117(id) || Enrolling110(id))
                throw new IOException("归属不符或改派目标无效");
            if(d.Undo==null){
                if(me==0 && (!FourHost || instance==Guid.Empty || (d.Observer120?!FirstWorld120(id,d.To):old!=d.From || (Online(d.From) && Online(d.To))))){
                    ResetDecision114();
                    assignInfo=LocaleGT.T("星球归属或在线状态已变化，请重新选择改派方式");
                    SafetyAlert(assignInfo);return;
                }
                if(old==me && d.To!=me && !approved114)throw new IOException("改派未确认");
                if(d.To==me && old!=me && Components.LiveMinionIdentities.GetWorldItems(id).Count!=0)
                    throw new IOException("本地模拟星球归属不同");
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                if(d.Observer120 && me==d.To){
                    if(!FirstWorld120(id,me))throw new IOException("归属不符或改派目标无效");
                    if(Mark.SelectedCrew113==null){TryCrew388();return;}
                }
                d.ActiveBefore=SaveLoader.GetActiveSaveFilePath();
                try{
                    string before=d.Before=Checkpoint("Manual");
                    // A missing ledger index must not prevent a verified native backup.
                    string backup=Path.Combine(FreightRoot,"Four","Takeovers",LocalId);
                    Directory.CreateDirectory(backup);
                    d.Backup=Path.Combine(backup,"W"+id+"-"+Guid.NewGuid().ToString("N")+".sav");
                    d.DigestBefore=Digest(before);
                    PublishCopy386(before,d.Backup,d.DigestBefore,".ok","改派保存不完整");
                    IndexDecision114(before,"星球改派前");
                    Debug.Log("[Galaxy Takeover] before W"+id+" "+d.Id+" "+before);
                }catch{
                    try{SaveLoader.SetActiveSaveFilePath(d.ActiveBefore);}
                    catch(Exception ex){Debug.LogWarning("[Galaxy Takeover] active path "+ex.Message);}
                    throw;
                }
                d.LastProgress=Time.realtimeSinceStartup;
                StageDecision117(Mark,d);
                Codec.ForgetVisual(id);ClearPortraits();
                if(old==me && d.To!=me){
                    if(Mark.OfflineClaims==null)Mark.OfflineClaims=new int[0];
                    d.SceneTouched=true;
                    Codec.DetachColony(id);
                    retiring114=id;return;
                }
            }
            if(d.To==me && old!=me && d.Import.Count>0){
                d.SceneTouched=true;
                Codec.StartReplica115(id,Expand115(d.Import[0],id),old);
                return;
            }
            if(retiring114==id && Components.LiveMinionIdentities.GetWorldItems(id).Count>0)return;
            int home=Array.IndexOf(Mark.FourHomes,id);
            string history;
            if(!d.WaitingPod120){
                if(home>=0)Mark.FourRulers[home]=d.To;
                else Mark.FourOwners[id]=d.To;
                Mark.OfflineClaims=Mine().Where(w=>w!=id).Concat(home<0 && me==d.To?new[]{id}:new int[0]).Distinct().ToArray();
                Mark.PeerClaims=Mark.FourOwners.Where(e=>e.Value!=me).Select(e=>e.Key).ToArray();
                if(Mark.Yield110!=null)Mark.Yield110.Remove(id);
                RecordDecision114(d);
                SaveCopy115(d);
                if(me!=d.To){
                    Mark.OwnerBuildings.Remove(id);
                    if(Mark.LocalStories!=null)Mark.LocalStories.Remove(id);
                    if(Mark.OfferedStories!=null)Mark.OfferedStories.Remove(id);
                    if(ClusterManager.Instance.activeWorldId==id){
                        int[] homes=Published(Mark,me);
                        if(homes.Length!=0)ClusterManager.Instance.SetActiveWorld(homes[0]);
                        else CancelCarriedTool.Prefix(id);
                    }
                }
                RegisterReserves110();RefreshSubscriptions();probe=0;
                if(me==d.To){
                    d.SceneTouched=true;
                    if(Mark.Relinquished!=null)Mark.Relinquished=Mark.Relinquished.Where(w=>w!=id).ToArray();
                    world.SetDiscovered(true);
                    if(Mark.PublicStories!=null && Mark.PublicStories.ContainsKey(id)){
                        if(Mark.LocalStories==null)Mark.LocalStories=new Dictionary<int,int>();
                        int flags;Mark.LocalStories.TryGetValue(id,out flags);
                        Mark.LocalStories[id]=flags|Mark.PublicStories[id];
                    }
                    if(d.Observer120)d.WaitingPod120=true;
                    if(home>=0)RestorePod114(id);
                    RebindHeat105(id);Codec.Reactivate114();
                }
                Mark.FourSeen=new string[Math.Max(4,Size)];
            }
            if(d.WaitingPod120){
                // Spawning the pod and registering its occupants can take separate frames.
                if(!d.Spawned120){
                    if(!ExtraColony.NewColonies.Arrive387(Mark,id))return;
                    d.Spawned120=true;
                    Mark.CycleBase113=GameClock.Instance.GetCycle();
                    return;
                }
                if(Components.LiveMinionIdentities.GetWorldItems(id).Count!=Mark.InitialPopulation)return;
            }
            {
                // The decision and the world are in the same save. Do not advertise
                // the new ruler, or acknowledge the order, before that save exists.
                history=Checkpoint("Manual");
                string folder=Path.GetDirectoryName(FourPath(room,me));
                Directory.CreateDirectory(folder);
                string copy=Path.Combine(folder,FourName(room,me)+"-W"+id+"-"+Guid.NewGuid().ToString("N")+".sav");
                PublishCopy386(history,copy,Digest(history),".ok","改派保存不完整");
                d.Undo=null;
                try{SaveLoader.SetActiveSaveFilePath(copy);}catch(Exception ex){Debug.LogWarning("[Galaxy Takeover] active path "+ex.Message);}
            }
            IndexDecision114(history,"星球改派后");
            if(me!=0 && d.OfferedBranch117!=null)ConfirmOwner117(id);
            retiring114=-1;applied114=true;linkSaved=false;Refresh();next=0;
            var text="W"+id+" → "+Player(d.To,10)+" · "+LocaleGT.T(d.Observer120?(me==0?"增员完成，等待新玩家选人":"选人完成，已保存新星球"):"离线改派已保存，已核对可用副本");
            Debug.Log("[Galaxy Takeover] durable "+d.Record+" "+text);
            if(me==0){ResetDecision114();assignInfo=text;NotifyAll(text);}
            else Show(text);
        }
        private void IndexDecision114(string path,string label){
            try{Remember(path,label,true);}
            catch(Exception ex){Debug.LogWarning("[Galaxy Takeover] retained native save, index unavailable "+ex.Message);}
        }
        private static void RestorePod114(int id){
            var gen=SaveGame.Instance.worldGenSpawner;
            if(gen==null || Components.Telepads.Items.Any(p=>p!=null && p.GetMyWorldId()==id))return;
            foreach(var sp in gen.GetSpawnables().Where(t=>!t.isSpawned && Grid.IsValidCell(t.cell) && Grid.WorldIdx[t.cell]==id &&
                (t.spawnInfo.id==HeadquartersConfig.ID || t.spawnInfo.id==ExobaseHeadquartersConfig.ID)).ToArray()){
                sp.TrySpawn();
                var pad=Components.Telepads.Items.FirstOrDefault(p=>p!=null && p.GetMyWorldId()==id);
                if(pad==null)continue;
                var activation=pad.GetComponent<Activatable>();
                if(activation!=null && !activation.IsActivated){
                    AccessTools.Field(typeof(Activatable),"activated").SetValue(activation,true);
                    AccessTools.Method(typeof(Activatable),"UpdateFlag").Invoke(activation,null);
                }
                break;
            }
        }
        // The optional extension follows the ordinary human-readable error.
        // Old clients see the update hint. New clients answer only on the same
        // authenticated room/seat/nonce, before any obsolete view or lane is read.
        private bool normalPoll121;
        private bool WriteDecisionReply114(BinaryWriter w){
            if(current114==null || me==0){normalPoll121=false;return false;}
            // Alternate ordinary data and transfer control only on the same branch before mutation.
            if(normalPoll121 && !applied114 && !TakeoverLocked117 && current114.OfferedBranch117==Branch){
                normalPoll121=false;return false;
            }
            normalPoll121=!applied114;
            w.Write(Control114);w.Write(current114.OfferedBranch117??Branch);w.Write(current114.Id.ToByteArray());w.Write(applied114);
            if(!applied114){
                w.Write(current114.Count);
                PutPart115(w,(current114.Target??new Stamp115()).Encode());
            }
            return true;
        }
        private bool OfferDecision114(Pipe p,int seat,int serial,int count,string branch,BinaryReader r,BinaryWriter w){
            bool special=branch==Control114;
            if(!special && (Mark.Takeovers114==null || Mark.Takeovers114.Count==0 || change!=null))return false;
            if(special){
                if(r.ReadString()!=Branch || count!=Size)throw new IOException("改派指令不匹配");
                var ack=new Guid(r.ReadBytes(16));bool applied=r.ReadBoolean();
                if(p.offered114==Guid.Empty || ack!=p.offered114)
                    throw new IOException("改派编号不匹配");
                if(!applied){
                    p.Wanted115=r.ReadInt32();
                    var target=Stamp115.Decode(Part115(r,2304));
                    if(p.Plan115!=ack){
                        p.Plan115=ack;p.Target115=target;p.Delivery115=null;
                    }
                }
                if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException("改派编号不匹配");
                if(applied){p.acknowledged114.Add(ack);p.offered114=Guid.Empty;p.Delivery115=null;p.Target115=null;p.Plan115=Guid.Empty;}
            }
            Decision114 nextOrder=null;
            if(Mark.Takeovers114!=null)foreach(var row in Mark.Takeovers114){
                var cells=row.Value.Split('/');int from,to;Guid id;
                if(cells.Length<3 || !Guid.TryParseExact(cells[0],"N",out id) || !int.TryParse(cells[1],out from) ||
                   !int.TryParse(cells[2],out to) || id==Guid.Empty || from<0 || to<0 || from>=Size || to>=Size || from==to)
                    throw new IOException("改派记录损坏");
                if(seat!=from && seat!=to && cells.Skip(3).Contains(seat.ToString()))from=seat;
                if((seat!=from && seat!=to) || p.acknowledged114.Contains(id) || SeatOf(Mark,row.Key)!=to)continue;
                nextOrder=new Decision114{Id=id,World=row.Key,From=from,To=to};break;
            }
            if(!special && (nextOrder==null || (count==Size && branch==Branch && p.offered114==nextOrder.Id && p.Plan115==nextOrder.Id)))return false;
            Guid validBranch;
            if(!special && !Guid.TryParseExact(branch,"N",out validBranch))throw new IOException("改派指令不匹配");
            w.Write((byte)2);w.Write(LocaleGT.T(Update114));w.Write(Signature114);w.Write(serial);
            w.Write(room.ToByteArray());w.Write(p.Instance.ToByteArray());w.Write(seat);w.Write(Branch);
            w.Write(count<Size);
            if(count<Size){
                w.Write(serial);w.Write(room.ToByteArray());w.Write((byte)count);w.Write((byte)Mark.RosterBase389);w.Write((byte)Size);
                for(int k=count;k<Size;k++)w.Write(Mark.FourHomes[k]);
            }
            w.Write(nextOrder!=null);
            if(nextOrder!=null){
                p.offered114=nextOrder.Id;
                w.Write(nextOrder.Id.ToByteArray());w.Write(nextOrder.World);w.Write(nextOrder.From);w.Write(nextOrder.To);
                SendCopy115(p,seat,nextOrder,w);
            }
            return true;
        }
        private bool ReadDecision114(BinaryReader r){
            if(r.ReadInt32()!=Signature114 || r.ReadInt32()!=sequence || new Guid(r.ReadBytes(16))!=room ||
               new Guid(r.ReadBytes(16))!=instance || r.ReadInt32()!=me || me==0 || change!=null)return false;
            // Bind replies to the issuing branch without overwriting this colony's generation.
            string offered=r.ReadString();Guid issued;
            if(!Guid.TryParseExact(offered,"N",out issued) || current114!=null && current114.OfferedBranch117!=offered)return false;
            links[0].Contact=Time.realtimeSinceStartup;next=Time.realtimeSinceStartup+.4f;
            if(r.ReadBoolean())ReadGrowth389(r,true);
            if(!r.ReadBoolean()){
                if(!applied114 || r.BaseStream.Position!=r.BaseStream.Length)return false;
                ResetDecision114();next=0;return true;
            }
            var d=new Decision114{Id=new Guid(r.ReadBytes(16)),World=r.ReadInt32(),From=r.ReadInt32(),To=r.ReadInt32()};
            if(r.BaseStream.Length-r.BaseStream.Position<4 || d.Id==Guid.Empty || d.World<0 || d.World>=255 ||
               d.From<0 || d.From>=Size || d.To<0 || d.To>=Size || d.From==d.To || (me!=d.From && me!=d.To))return false;
            if(current114!=null && current114.Id==d.Id){
                if(current114.Record!=d.Record || current114.World!=d.World)return false;
                if(me==d.To)ReceiveCopy115(current114,r);
                return true;
            }
            if(current114!=null && !applied114)return false;
            ResetDecision114();current114=d;d.OfferedBranch117=offered;
            var pipe=links[0];
            if(pipe.Awaiting!=null){pipe.RetryFirstPlan=true;}
            string record;
            if(Mark.Takeovers114!=null && Mark.Takeovers114.TryGetValue(d.World,out record) && record==d.Record && SeatOf(Mark,d.World)==d.To){
                applied114=true;return true;
            }
            d.ReviewBranch117=offered!=Branch;
            if(SeatOf(Mark,d.World)==me && me!=d.To){
                releaseWorld114=d.World;releaseTo114=d.To;
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                SteamLobby.Instance.ShowRelease114();
            }else if(me==d.To && SeatOf(Mark,d.World)!=me){
                d.Observer120=d.From==0 && FirstWorld120(d.World,me);
                d.Target=Describe115(d.World);
                ReceiveCopy115(d,r);
            }else{d.Ready=true;approved114=true;}
            return true;
        }
    }
 }
}
