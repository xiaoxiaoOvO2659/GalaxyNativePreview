using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static bool historyRequested;
        private static Guid historyChoice;
        private static SafeFile historyLoading,queuedHistory;
        private static Guid historyTarget;
        private static string historyCopy,expectedJournal,historyFailure;
        private static bool resumeHistory;
        private static float resumeAfter;
        private static bool loadingFromMenu,historyAuto;

        // Native Load redirects autosaves to their original manual save. Only the exact
        // staging copy may be redirected back, so recovery never writes to the old colony.
        [HarmonyLib.HarmonyPatch(typeof(SaveLoader),"Load",typeof(string))]
        private static class HistoryPointer
        {
            private static void Postfix(SaveLoader __instance,string __0,bool __result){
                if(!__result || historyLoading==null || !string.Equals(__0,historyCopy,StringComparison.OrdinalIgnoreCase))return;
                historyAuto=__instance.GameInfo.isAutoSave;
                if(historyAuto)SaveLoader.SetActiveSaveFilePath(historyCopy);
            }
        }
        private static string HeadSeal(string path){return File.Exists(path)?Digest(path):"";}
        private static void DropHistoryLink(){
            historyRequested=false;historyChoice=Guid.Empty;
            CancelRetry();StopPair(null);
            var ui=SteamLobby.Instance;
            if(ui!=null && ui.HasLobby)ui.LeaveForHistory();
        }
        internal static void LookForHistory(){
            try{
                historyRefresh=0;historyPage=0;vaultNote="";historyError=null;
                RefreshHistory();
                if(historyRows.Count!=0 && !historyRows.Any(SameGeneration))AskHistory(Guid.Empty);
            }catch(Exception e){historyError=vaultNote=e.GetBaseException().Message;Show(vaultNote);}
        }
        private static void AskHistory(Guid id){
            if(!IsLocalPair || File.Exists(pairPath) || SaveLocked() || activeSave!=null || delayedSaves.Count!=0)
                throw new IOException("请等待本机保存及交割完成");
            if(pair!=null && !pair.CanChangeHistory())throw new IOException("有未完成的交割或订阅，请稍后再试");
            DropHistoryLink();
            historyChoice=id;historyRequested=true;
            QuickReconnect(SteamLobby.Instance);
            vaultNote="正在匹配历史档，请好友也点击一键重连";
        }
        private sealed partial class PairRoom
        {
            private HistoryOffer historyOffer;
            private readonly bool historyProbe;
            private readonly Guid requestedHistory;
            private string probeHead;
            private string ExpectedHead{get{return historyProbe?probeHead:head;}}
            internal SafeFile agreed;
            internal int otherCycle;
            internal bool approvedHistory,peerApprovedHistory;
            private bool historyReady,sentConsent;
            private Guid jointBranch;
            private float finishAfter;
            internal bool Matching{get{return agreed!=null;}}
            internal bool CanChangeHistory(){
                return !Moving && !broken && writing==null && waiting==null && !SceneBusy && pointStage==0 &&
                    (peerInstance==Guid.Empty || DockReady());
            }
            private HistoryOffer LocalOffer(){
                if(historyOffer!=null)return historyOffer;
                historyOffer=new HistoryOffer{Live=localSafety,Search=historyProbe};
                foreach(var f in LocalHistory(binding)){
                    if(historyProbe && requestedHistory!=Guid.Empty && requestedHistory!=f.Id)continue;
                    try{
                        f.VerifyCached();
                        historyOffer.Rows.Add(new HistoryOffer.Item{Id=f.Id,Key=f.Key,Cycle=f.Cycle});
                        if(historyOffer.Rows.Count>=Generations+2)break;
                    }catch(Exception){continue;}
                }
                return historyOffer;
            }
            private bool MatchHistory(HistoryOffer other,Guid remote){
                var local=LocalOffer();
                bool mismatch=false;
                try{local.Live.Compare(other.Live);}catch(InvalidDataException){mismatch=true;}
                if(!mismatch && !local.Search && !other.Search)return false;
                var match=HistoryOffer.Select(binding.Host?local:other,binding.Host?other:local);
                historyRequested=false;historyChoice=Guid.Empty;
                if(match==null)throw new InvalidDataException("无兼容的历史安全档。跨星操作已停止，请从主菜单选择相同共同存档。");
                var mine=match[binding.Host?0:1];
                agreed=LocalHistory(binding).Single(f=>f.Id==mine.Id && f.Key==mine.Key);
                agreed.Verify();
                otherCycle=match[binding.Host?1:0].Cycle;
                jointBranch=new Guid(HashPlanet((binding.Host?instance:remote).ToByteArray()
                    .Concat((binding.Host?remote:instance).ToByteArray()).Concat(match[0].Id.ToByteArray())
                    .Concat(match[1].Id.ToByteArray()).ToArray()).Take(16).ToArray());
                CheckVacant(agreed.Local,jointBranch);
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                vaultNote="请核对本机文件与双方周期，双方确认后才会读档";
                SteamLobby.Instance.OpenHistory();
                Show("已找到双方兼容的安全档，请在存档页分别确认");
                Debug.Log("[Galaxy History] matched "+jointBranch+" cycle="+mine.Cycle+" peer="+otherCycle);
                return true;
            }
            internal void ApproveHistory(){
                if(!Matching || approvedHistory)return;
                agreed.Verify();CheckVacant(agreed.Local,jointBranch);
                if(CurrentHead()!=ExpectedHead || FlightStamp()!=head)throw new IOException("原存档发生变化，请重新匹配");
                approvedHistory=true;
            }
            private void SendPlan(PairPacket p){
                p.Authority=jointBranch;
                p.Handover=new byte[]{8,(byte)(approvedHistory?(peerApprovedHistory?2:1):0)};
                if(p.Handover[1]==2)sentConsent=true;
            }
            private void ReceivePlan(PairPacket p){
                if(p.Turn==1){
                    if(p.Handover==null || p.Handover.Length!=1 || p.Handover[0]!=7 || p.Publication!=null)
                        throw new InvalidDataException("历史档握手不完整");
                    return;
                }
                if(p.Authority!=jointBranch || p.Handover==null || p.Handover.Length!=2 || p.Handover[0]!=8 ||
                   p.Handover[1]>2 || p.Publication!=null || p.Freight!=null || (peerApprovedHistory && p.Handover[1]==0))
                    throw new InvalidDataException("历史回档选择已变化，已中止");
                peerApprovedHistory=p.Handover[1]>0;
                if(approvedHistory && p.Handover[1]==2 && (sentConsent || binding.Host) && !historyReady){
                    historyReady=true;finishAfter=Time.realtimeSinceStartup+(binding.Host?1.0f:0.25f);
                }
            }
            internal void FinishPlan(){
                if(!historyReady || Time.realtimeSinceStartup<finishAfter)return;
                if(CurrentHead()!=ExpectedHead || FlightStamp()!=head)throw new IOException("确认期间存档已变化");
                historyReady=false;
                StageHistory(agreed,jointBranch,true);
            }
        }
        private static void StageHistory(SafeFile row,Guid branch,bool joint){
            if(historyLoading!=null || starting!=null || pendingLoad!=null || activeSave!=null || delayedSaves.Count!=0 ||
               finishingScene!=null || saveRoom!=null || HasOpeningTcp || File.Exists(pairPath) ||
               (committing!=null && !committing.RecoveryOnly) || (pair!=null && !joint && !pair.CanChangeHistory()))
                throw new IOException("请等待保存、交割和订阅完成");
            RequireSetup();RequireVaultReady();
            var f=SafeFile.Read(row.Folder);
            if(f.Id!=row.Id || f.Hash!=row.Hash || f.Stamp!=row.Stamp || f.Key!=row.Key)throw new IOException("选择的存档已改变");
            f.Verify();
            if(Game.Instance!=null && (!IsLocalPair || RecoverBinding().Local!=f.Local || CurrentBranch()!=f.Branch))
                throw new IOException("请从主菜单切换不同殖民地或分支");
            expectedJournal=HeadSeal(f.Journal);
            if(joint){
                if(branch==f.Branch || branch==Guid.Empty)throw new IOException("共同分支错误");
                CheckVacant(f.Local,branch);
            }else{
                string path;
                if(branch!=f.Branch || PairRoom.ReadJournal(f.Journal,out path)!=f.Stamp || (path!=null && Guid.Parse(File.ReadAllLines(f.Journal)[2])!=f.Transfer))
                    throw new IOException("跨交割记录的旧档需双方一起回档");
            }
            var dir=Path.Combine(FreightRoot,"Staging",Short(Guid.NewGuid()));
            Directory.CreateDirectory(dir);
            string temp=Path.Combine(dir,f.Name);
            File.Copy(f.FileName,temp);
            FlushSave(temp);
            if(Digest(temp)!=f.Hash)throw new IOException("暂存文件校验失败");
            loadingFromMenu=Game.Instance==null;
            DropHistoryLink();
            historyAuto=false;historyTarget=branch;historyLoading=f;historyCopy=temp;historyRequested=false;historyChoice=Guid.Empty;
            Debug.Log("[Galaxy History] loading "+f.Name+" cycle="+f.Cycle+" joint="+joint);
            try{LoadingOverlay.Load(()=>LoadScreen.DoLoad(temp));}
            catch{historyLoading=null;DiscardStaging(temp);throw;}
        }
        private static bool FinishHistoryLoad(Game game){
            if(historyLoading==null){
                if(historyFailure!=null)return false;
                if(resumeHistory && Time.realtimeSinceStartup>=resumeAfter && IsLocalPair){
                    resumeHistory=false;
                    QuickReconnect(SteamLobby.Instance);
                }
                return true;
            }
            if(!game.GameStarted() || !string.Equals(SaveLoader.GetActiveSaveFilePath(),historyCopy,StringComparison.OrdinalIgnoreCase))return false;
            var f=historyLoading;
            try{
                var b=RecoverBinding();var marker=SkyMarker();
                if(b.Local!=f.Local || b.Binding!=f.Room || b.Peer!=f.Peer || b.Host!=f.Host ||
                    CurrentBranch()!=f.Branch || PairRoom.ComputeStamp(marker)!=f.Stamp || HeadSeal(f.Journal)!=expectedJournal)
                    throw new IOException("档内身份、分支或交割内容与记录不符");
                bool joint=historyTarget!=f.Branch;
                bool pinned;
                if(joint && PairRoom.HistoryKey(marker,b.Host,out pinned)!=f.Key)
                    throw new IOException("读档后的双方交割信息与匹配结果不一致");
                string name="Galaxy-"+Short(b.Binding)+(b.Host?"-Host-":"-Guest-")+Short(historyTarget);
                var dir=Path.Combine(SaveLoader.GetSavePrefix(),name+"-"+Short(Guid.NewGuid()));
                Directory.CreateDirectory(dir);
                string active=Path.Combine(dir,f.Name);
                if(joint){
                    CheckVacant(b.Local,historyTarget);
                    marker.SaveBranch=historyTarget.ToString("N");
                }
                if(joint || historyAuto){
                    internalSave=true;
                    try{if(SaveLoader.Instance.Save(active,false,false)!=active)throw new IOException("恢复后的原版存档保存失败");}
                    finally{internalSave=false;}
                }else File.Copy(historyCopy,active);
                FlushSave(active);CheckFile(b.Local,active);
                var hash=Digest(active);
                if(!joint && !historyAuto && hash!=f.Hash)throw new IOException("恢复副本不完整");
                if(f.Stamp!=""){
                    string journal=BranchJournal(b.Local,historyTarget);
                    bool repair=joint;
                    if(!joint){
                        string path;
                        PairRoom.ReadJournal(journal,out path);
                        try{CheckedSafeFile(b.Local,path,f.Stamp);}catch(Exception){repair=true;}
                    }
                    if(repair){
                        var root=Path.Combine(FreightRoot,"Recovered",Short(b.Local),Short(Guid.NewGuid()));
                        Directory.CreateDirectory(root);
                        string file=Path.Combine(root,f.Name);
                        File.Copy(active,file);FlushSave(file);
                        if(Digest(file)!=hash || HeadSeal(f.Journal)!=expectedJournal)throw new IOException("确认档已变化");
                        string tmp=Path.Combine(FreightRoot,"~"+Guid.NewGuid().ToString("N")+".pending");
                        AtomicRecord(tmp,f.Stamp,file,f.Transfer.ToString(),hash);
                        if(joint)File.Move(tmp,journal);else File.Replace(tmp,journal,tmp+".previous");
                    }
                }
                SaveLoader.SetActiveSaveFilePath(active);
                historyLoading=null;
                if(joint)try{StoreHistory(b,active,f.Stamp,f.Transfer,"共同回档",hash);}catch(Exception e){HistoryWarning(e);}
                refreshTrial=historyRefresh=0;
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                resumeHistory=true;resumeAfter=Time.realtimeSinceStartup+(b.Host?0.5f:2f);
                Show("已读取 "+f.Name+"，正在恢复原连接");
                Debug.Log("[Galaxy History] verified "+f.Name+" branch="+historyTarget+" fromMenu="+loadingFromMenu);
                DiscardStaging(historyCopy);
            }catch(Exception e){
                historyLoading=null;historyFailure=loadError="安全档恢复中止，请返回主菜单。"+e.GetBaseException().Message;
                Show(loadError);Debug.LogWarning("[Galaxy History] "+e);
            }
            return historyLoading==null && historyFailure==null;
        }
        private static void TickHistory(){
            try{
                TickColony();
                if(saveNow){saveNow=false;SaveHere();}
                if(pair!=null && pair.Matching)pair.FinishPlan();
                if(queuedHistory==null)return;
                var f=queuedHistory;queuedHistory=null;
                if(SameGeneration(f))StageHistory(f,f.Branch,false);
                else AskHistory(f.Id);
            }catch(Exception e){historyError=vaultNote=e.GetBaseException().Message;Show(vaultNote);}
        }
    }
    public sealed partial class SteamLobby{
        internal void LeaveForHistory(){ResetRoom("恢复后将重新连接原好友",true);}
        internal void OpenHistory(){expanded=records=true;quickChat=authorityTab=showFriends=false;LeaveField();}
    }
}
