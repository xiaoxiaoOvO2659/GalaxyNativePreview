using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static string historyError;
        private static float historyRefresh;
        private static int historyPage,invalidHistory;
        private static List<SafeFile> historyRows;
        private static Guid armHistory;
        private static bool showPoints,saveNow;
        private static bool SameGeneration(SafeFile f){
            try{
                string file;
                return PairRoom.ReadJournal(f.Journal,out file)==f.Stamp &&
                    (file==null || Guid.Parse(File.ReadAllLines(f.Journal)[2])==f.Transfer);
            }catch{return false;}
        }
        private static void ResetHistoryView(){
            historyRows=null;historyPage=0;historyRefresh=0;showPoints=saveNow=false;
            historyRequested=false;historyChoice=armHistory=Guid.Empty;
            historyError=historyFailure=null;resumeHistory=false;queuedHistory=null;
        }
        private static SafeFile SaveHere(string origin="手动保存"){
            if(!IsLocalPair || SaveLocked() || !Game.Instance.CanSave() || saveRoom!=null || activeSave!=null ||
               delayedSaves.Count!=0 || File.Exists(pairPath) || (pair!=null && !pair.CanChangeHistory()))
                throw new IOException("请等待本机保存和交割完成");
            var b=RecoverBinding();
            string path;
            var stamp=PairRoom.ReadJournal(JournalFile(b.Local),out path);
            if(stamp!=PairRoom.ComputeStamp(SkyMarker()))throw new IOException("当前交割记录不符，请先恢复安全档");
            var id=path==null?Guid.Empty:Guid.Parse(File.ReadAllLines(JournalFile(b.Local))[2]);
            var active=SaveLoader.GetActiveSaveFilePath();
            var generation=Guid.NewGuid();
            var folder=Path.Combine(HistoryFolder(b.Binding,b.Local,CurrentBranch()),Short(generation));
            if(Directory.Exists(folder))throw new IOException("安全档目录已存在");
            Directory.CreateDirectory(folder);
            var temp=Path.Combine(folder,Path.GetFileName(active));
            try{
                if(SaveLoader.Instance.Save(temp,false,false)!=temp)throw new IOException("原版保存失败");
                FlushSave(temp);
                var rec=StoreHistory(b,temp,stamp,id,origin,Digest(temp),generation);
                historyPage=0;vaultNote="已保存 "+rec.Name+" · 周期 "+rec.Cycle;
                return rec;
            }finally{
                SaveLoader.SetActiveSaveFilePath(active);
                // Native Timelapser writes its PNG asynchronously beside this file.
            }
        }
        private static IEnumerable<string> HistoryFolders(string parent,int depth){
            if(!Directory.Exists(parent) || !PlainPath(parent))yield break;
            if(depth==0){yield return parent;yield break;}
            foreach(var sub in Directory.GetDirectories(parent)){
                var name=Path.GetFileName(sub);if(name.Length!=20 || name.Any(c=>!Uri.IsHexDigit(c)))continue;
                foreach(var entry in HistoryFolders(sub,depth-1))yield return entry;
            }
        }
        private static void RefreshHistory(){
            if(historyRows!=null && Time.realtimeSinceStartup<historyRefresh)return;
            historyRefresh=Time.realtimeSinceStartup+10;
            var rows=IsLocalPair?LocalHistory(RecoverBinding()):HistoryFolders(HistoryRoot,1)
                .SelectMany(folder=>ListHistory(folder)).OrderByDescending(f=>f.Ticks).ToList();
            historyRows=new List<SafeFile>();invalidHistory=0;
            foreach(var f in rows){
                try{
                    if(!IsLocalPair && !SameGeneration(f))continue;
                    f.VerifyCached();
                    historyRows.Add(f);
                }catch{invalidHistory++;}
            }
            if(IsLocalPair && needsRecovery)historyRows=historyRows.OrderByDescending(SameGeneration).ToList();
            historyPage=Math.Max(0,Math.Min(historyPage,(historyRows.Count-1)/3));
        }
        private static void SelectHistory(SafeFile f){
            historyError=null;
            if(armHistory==f.Id && Time.realtimeSinceStartup<confirmUntil){
                queuedHistory=f;confirmUntil=0;armHistory=Guid.Empty;return;
            }
            f.Verify();
            armHistory=f.Id;confirmUntil=Time.realtimeSinceStartup+10;
        }
        private static void DrawHistory(float x,float y,float w){
            var ui=SteamLobby.Instance;
            bool local=IsLocalPair;
            if(local)ReadTrialRecord();
            if(pair!=null && pair.Matching){
                var plan=pair;
                ui.Caption(new Rect(x,y,w,34),"找到兼容的共同进度",1,18);
                ui.Card(new Rect(x,y+45,w,115));
                ui.Caption(new Rect(x+13,y+52,w-26,30),"本机   "+plan.agreed.Title);
                ui.Caption(new Rect(x+13,y+82,w-26,35),plan.agreed.Name,1);
                ui.Caption(new Rect(x+13,y+121,w-26,28),"好友   周期 "+plan.otherCycle+"      "+(plan.peerApprovedHistory?"已确认":"等待确认"));
                ui.Caption(new Rect(x,y+176,w,60),"双方确认后各自读取历史档，另建分支并重连。\n原有存档保留，尚未保存的进度会丢失。",2);
                if(ui.KeyButton(new Rect(x,y+244,310,40),plan.approvedHistory?"已确认 · 等待好友":"确认回档并重连",!plan.approvedHistory,true))plan.ApproveHistory();
                if(ui.KeyButton(new Rect(x+320,y+244,w-320,40),"取消",!plan.approvedHistory))DropHistoryLink();
                ui.Caption(new Rect(x,y+298,w,56),vaultNote,3);return;
            }
            RefreshHistory();
            int n=historyRows.Count;
            bool warn=local && needsRecovery;
            bool ready=pair!=null && pair.peerSafety!=null;
            string heading=warn?"需要恢复  ·  已筛选可读副本":ready?"安全档已核对  ·  "+(pair.pendingSafety?"在途续传":"双方已配对"):
                local?"本机安全档":"读取联机安全档";
            ui.Caption(new Rect(x,y,w-175,30),heading,warn?2:1,16);
            if(ui.KeyButton(new Rect(x+w-168,y,78,30),"上一页",historyPage>0))historyPage--;
            if(ui.KeyButton(new Rect(x+w-82,y,82,30),"下一页",(historyPage+1)*3<n))historyPage++;
            ui.Caption(new Rect(x,y+32,w,23),n+" 份  ·  第 "+(historyPage+1)+" / "+Math.Max(1,(n+2)/3)+" 页"+
                (invalidHistory==0?"":"  ·  已跳过 "+invalidHistory+" 份损坏副本")+
                (ready?"     本机 "+pair.localSafety.Token+"  好友 "+pair.peerSafety.Token:""),3,12);
            bool idle=saveRoom==null && pendingLoad==null && historyLoading==null && queuedHistory==null && !saveNow;
            bool armed=false;
            for(int i=0;i<3 && historyPage*3+i<n;i++){
                int k=historyPage*3+i;var f=historyRows[k];float top=y+61+60*i;
                bool same=SameGeneration(f),rec=k==0 && warn && same;
                bool confirm=armHistory==f.Id && Time.realtimeSinceStartup<confirmUntil;
                armed|=confirm;
                ui.Card(new Rect(x,top,w-128,55));
                ui.Caption(new Rect(x+10,top+1,w-148,27),(rec?"推荐  ":"")+f.Name,rec?1:0,14);
                ui.Caption(new Rect(x+10,top+27,w-148,24),f.Title+(local?same?"   ·   本机可读":"   ·   需配对":(f.Host?"   ·   房主":"   ·   好友")),3,12);
                var caption=confirm?(same?"确认读取":"确认匹配"):same?"读取并重连":"匹配好友";
                if(ui.KeyButton(new Rect(x+w-120,top,120,55),caption,idle,confirm || k==0))SelectHistory(f);
            }
            if(n==0)ui.Caption(new Rect(x,y+82,w,104),local?"还没有可用的历史副本。可点「保存本机」创建安全档。\n原版存档仍可从游戏的载入菜单打开。":"尚无本机历史安全档。请先用原版菜单载入联机档。\n有共同保存或换机包时，可使用下方按钮。",3);
            string hint=armed?"再点一次确认。读取会放弃未保存的进度。跨交割回档须双方确认。":
                warn?(n>0 && SameGeneration(historyRows[0])?
                    "当前安全档异常。请读取推荐副本，载入后自动重连。":recordText+"。请选择历史档与好友匹配。"):
                !string.IsNullOrEmpty(vaultNote)?vaultNote:"读取本机档后自动重连。跨交割回档时，双方确认后再读取。";
            ui.Caption(new Rect(x,y+242,w,49),historyFailure??loadError??historyError??hint,warn || armed?2:3,13);
            if(local){
                if(ui.KeyButton(new Rect(x,y+296,100,34),"保存本机",idle && !warn))saveNow=true;
                bool invite=ready && !pair.IsPointHost && pair.pointStage==1;
                if(ui.KeyButton(new Rect(x+105,y+296,145,34),UpgradeInvitation?"同意升级多人":invite?"同意共同保存":ready && !pair.IsPointHost?"等待房主发起":"双方共同保存",
                    idle && ready && (invite || pair.IsPointHost && pair.pointStage==0),invite))QueuePoint();
                if(pair!=null && pair.upgraded!=null){
                    if(ui.KeyButton(new Rect(x+255,y+296,110,34),"读取新档",idle)){
                        string nextFile=pair.upgraded;LoadingOverlay.Load(()=>LoadScreen.DoLoad(nextFile));
                    }
                }else if(ui.KeyButton(new Rect(x+255,y+296,110,34),"升级多人",idle && ready && pair.IsPointHost && pair.pointStage==0 && !warn))QueueUpgrade();
                if(ui.KeyButton(new Rect(x+370,y+296,w-370,34),"备份清理",idle)){moreTools=true;confirmUntil=0;}
            }else{
                if(ui.KeyButton(new Rect(x,y+296,245,34),"读取共同存档")){showPoints=true;quickPoints=null;}
                if(ui.KeyButton(new Rect(x+254,y+296,w-254,34),"导入换机包"))moreTools=true;
            }
            string location=n==0?(journalTarget??HistoryRoot):historyRows[Math.Min(n-1,historyPage*3)].FileName;
            string shortLocation=n>0 && location.Length>83?"首条路径   GalaxyFreight / SafeHistory / … / "+Path.GetFileName(location):location;
            ui.Caption(new Rect(x,y+334,w-113,35),shortLocation,3,12);
            if(ui.KeyButton(new Rect(x+w-107,y+338,107,30),"复制路径")){
                GUIUtility.systemCopyBuffer=location;vaultNote="已复制上方首条记录的完整路径";
            }
        }
    }
}
