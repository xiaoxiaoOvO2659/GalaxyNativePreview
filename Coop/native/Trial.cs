using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static string SetupIssue="正在检查联机组件",ContentLabel="";
        private static string confirmedPath,journalTarget,confirmStamp,recordText,backupNote;
        private static float refreshTrial,confirmUntil;
        private static Guid displayedColony;
        private static string pendingLoad;
        internal static string NetworkConflict(string[] names){
            foreach(var name in names){
                string id=name.Replace("_","").Replace("-","").Replace(" ","").ToLowerInvariant();
                if(id=="onitogether" || id=="onitogetherexperimental" || id=="oxygennotincludedtogether")
                    return "ONI Together";
                if(id=="multiplayermod" || id=="onimultiplayer")return "ONI Multiplayer";
            }
            return null;
        }
        internal static string NetworkMod;
        internal static void CheckInstall()
        {
            NetworkMod=NetworkConflict(AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetName().Name).ToArray());
            ContentLabel=DlcManager.GetActiveContentLetters();
            OpeningProtocol.Local=MapContent.Available();

            if(NetworkMod!=null)Debug.LogWarning("[Galaxy] Additional multiplayer mod detected: "+NetworkMod);
            PairProtocol.Profile=TrialProfile(PairProtocol.Release);
            DetectBuild();
        }
        private static ulong TrialProfile(string release)
        {
            // Identical baseline frames. Optional observer support is advertised in resume replies only.
            if(release=="0.3.47" || release=="0.3.48" || release=="0.3.49" || release=="0.3.50" || release=="0.3.51" || release=="0.3.52" || release=="0.3.53" || release=="0.3.54" || release=="0.3.55" || release=="0.3.56" || release=="0.3.57" || release=="0.3.58" || release=="0.3.59" || release=="0.3.60" || release=="0.3.61" || release=="0.3.62" || release=="0.3.63" || release=="0.3.64" || release=="0.3.65" || release=="0.3.66" || release=="0.3.67" || release=="0.3.68" || release=="0.3.69" || release=="0.3.70" || release=="0.3.71" || release=="0.3.72" || release=="0.3.73" || release=="0.3.74" || release=="0.3.75" || release=="0.3.76" || release=="0.3.77" || release=="0.3.78" || release=="0.3.79" || release=="0.3.80" || release=="0.3.81" || release=="0.3.82" || release=="0.3.83" || release=="0.3.84" || release=="0.3.85" || release=="0.3.86" || release=="0.3.88" || release=="0.3.89" || release=="0.3.90" || release=="0.3.91" || release=="0.3.92" || release=="0.3.93" || release=="0.3.94" || release=="0.3.95" || release=="0.3.96" || release=="0.3.97" || release=="0.3.98" || release=="0.3.99" || release=="0.3.100" || release=="0.3.104" || release=="0.3.105" || release=="0.3.106" || release=="0.3.107" || release=="0.3.108" || release=="0.3.109" || release=="0.3.110" || release=="0.3.111" || release=="0.3.112" || release=="0.3.113" || release=="0.3.114" || release=="0.3.115" || release=="0.3.116" || release=="0.3.117" || release=="0.3.118" || release=="0.3.119" || release=="0.3.120" || release=="0.3.121" || release=="0.3.122" || release=="0.3.123" || release=="0.3.124" || release=="0.3.125" || release=="0.3.126" || release=="0.3.127" || release=="0.3.128" || release=="0.3.129" || release=="0.3.130" || release=="0.3.131" || release=="0.3.132" || release=="0.3.133" || release=="0.3.134" || release=="0.3.135" || release=="0.3.136" || release=="0.3.137" || release=="0.3.138" || release=="0.3.139" || release=="0.3.140" || release=="0.3.141" || release=="0.3.142" || release=="0.3.143" || release=="0.3.144" || release=="0.3.145")release="0.3.46";
            string identity=release+"|"+ProfileSalt+"|NativeStarts-1|EXPANSION1";
            using(var sha=SHA256.Create())return BitConverter.ToUInt64(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(identity)),0);
        }
        internal static void RequireSetup()
        {
            if(SetupIssue!=null)throw new InvalidDataException(SetupIssue);
        }
        internal static bool IsLocalPair {get{return GameReady(Game.Instance) && Game.Instance.GameStarted() && !FourSave && SplitFlight();}}
        internal static bool HasRetry {get{return reconnectBinding!=null;}}
        internal static bool TcpPaired {get{return pair!=null && pair.UsesTcp;}}
        internal static bool HasTcpSettings {get{
            return File.Exists(configPath) || (IsLocalPair && File.Exists(TcpPath(SaveLoader.Instance.GameInfo.colonyGuid)));
        }}
        internal static void ConnectionAction()
        {
            try{
                if(reconnectBinding!=null){CancelRetry();Show("已取消自动重连，本地模拟继续");return;}
                if(pair!=null && !pair.UsesTcp)return;
                if(pair==null && !GameReady(Game.Instance)){Show("正在加载星图，请稍后重新连接");return;}
                TogglePairTcp();
            }catch(Exception e){
                Debug.LogWarning("[Galaxy Trial] "+e);
                Show(e.GetBaseException().Message);
            }
        }
        internal static string ConnectionSummary()
        {
            if(SetupIssue!=null)return SetupIssue;
            if(reconnectBinding!=null){
                var wait=Math.Max(0,(int)Math.Ceiling(retryAt-Time.realtimeSinceStartup));
                return (reconnectLobby==0?"TCP":"Steam")+" · "+(wait==0?"等待对方恢复连接":wait+" 秒后自动重试")+" · 可点一键重连";
            }
            if(pair!=null)return pair.Summary();
            if(IsLocalPair){
                try{
                    var b=PairBinding.Load();
                    return "本地 W"+b.NativeHome+(b.Host?" · 房主":" · 好友")+" · 点击一键重连恢复配对";
                }catch(Exception e){return e.Message;}
            }
            if(HasSoloSelection)return "单人转双人 · 已选 W"+soloChoice.id+" 给好友 · 请保持暂停";
            if(SoloGame)return "当前为单人殖民地 · 选择星球后可开房邀请好友";
            if(HasOpeningTcp)return "TCP 开局房间已打开 · 双方确认后进入游戏";
            return "新开局请先邀请好友 · 续玩请双方先读各自的联机档";
        }
        private sealed partial class PairRoom
        {
            internal bool UsesTcp{get{return steam==null;}}
            internal string Summary()
            {
                var state=peerInstance==Guid.Empty?"等待配对":Moving?"正在移交":!freightReady?"核对记录":SceneBusy?"应用订阅":!DockReady()?"交割处理中":"已连接";
                var volumes=durable==null?"":"  ·  发 "+durable.Sent+" / 收 "+durable.Received;
                return (UsesTcp?"TCP":"Steam")+(binding.Host?" 房主":" 好友")+"  ·  W"+LocalWorld+" ↔ W"+RemoteWorld+"  ·  "+state+volumes;
            }
        }
        private static string JournalFile(Guid id){return BranchJournal(id,CurrentBranch());}
        private static void ClearTrial()
        {
            displayedColony=Guid.Empty;
            confirmedPath=journalTarget=confirmStamp=recordText=backupNote=pendingLoad=null;
            needsRecovery=false;
            confirmUntil=refreshTrial=0;
        }
        private static string CheckFile(Guid id,string path)
        {
            if(!Path.IsPathRooted(path) || !File.Exists(path))throw new IOException("确认档缺失，请恢复配套备份");
            string full=Path.GetFullPath(path);
            if(!full.StartsWith(Path.GetFullPath(Util.RootFolder()).TrimEnd('/','\\')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("确认档不在本机游戏目录，请手动核对路径");
            SaveGame.Header header;
            var info=SaveLoader.LoadHeader(full,out header);
            if(header.buildVersion<=0 || info.colonyGuid!=id)
                throw new InvalidDataException("确认档版本或殖民地不匹配，已阻止恢复");
            MapContent.Required(info.dlcIds);
            return full;
        }
        private static string CheckedSafeFile(Guid id,string path,string stamp)
        {
            string file=CheckFile(id,path);
            var lines=File.ReadAllLines(JournalFile(id));
            if((lines.Length!=3 && lines.Length!=4) || lines[0]!=stamp || lines[1]!=path ||
                (lines.Length==4 && !string.Equals(lines[3],Digest(file),StringComparison.OrdinalIgnoreCase)))
                throw new IOException("安全档已变化或校验失败，请从配套备份恢复");
            return file;
        }
        internal static bool CheckingSafety{get{return pair!=null && IsLocalPair && pair.peerSafety==null;}}
        private static bool needsRecovery;
        internal static bool CheckRecoveryFirst(){
            if(!IsLocalPair || SaveLocked() || activeSave!=null || committing!=null)return false;
            refreshTrial=0;confirmedPath=null;confirmUntil=0;
            ReadTrialRecord();
            return needsRecovery;
        }
        private static void ReadTrialRecord()
        {
            var id=SaveLoader.Instance.GameInfo.colonyGuid;
            if(displayedColony!=id){ClearTrial();displayedColony=id;}
            if(Time.realtimeSinceStartup<refreshTrial)return;
            refreshTrial=Time.realtimeSinceStartup+3;
            journalTarget=null;
            try{
                string path;
                string stamp=PairRoom.ReadJournal(JournalFile(id),out path);
                if(path!=null && Path.IsPathRooted(path))journalTarget=Path.GetFullPath(path);
                needsRecovery=false;
                if(path==null){
                    var marker=SkyMarker();
                    if(marker!=null && marker.Freight!=null)throw new IOException("本地交割记录缺失，请恢复配套备份");
                    recordText="还没有交割安全档，正常使用各自的原版存档";confirmedPath=null;return;
                }
                if(confirmedPath!=path || confirmStamp!=stamp || !File.Exists(path)){
                    CheckedSafeFile(id,path,stamp);confirmUntil=0;
                }
                confirmedPath=path;confirmStamp=stamp;
                if(pair==null && !SaveLocked() && committing==null){
                    var current=SkyMarker();
                    needsRecovery=current==null || PairRoom.ComputeStamp(current)!=stamp;
                }
                recordText="本机安全档  "+Path.GetFileName(path);
            }catch(Exception e){needsRecovery=true;confirmedPath=null;recordText=e.GetBaseException().Message;}
        }
        private static string VerifiedRecovery()
        {
            string path;
            if(!IsLocalPair || SaveLoader.Instance.GameInfo.colonyGuid!=displayedColony || confirmedPath==null ||
                PairRoom.ReadJournal(JournalFile(displayedColony),out path)!=confirmStamp || confirmedPath!=path)
                throw new IOException("记录已更新，请刷新后重试");
            return CheckedSafeFile(displayedColony,path,confirmStamp);
        }
        private static string BackupConfirmed()
        {
            var source=VerifiedRecovery();
            var id=displayedColony;
            var folder=Path.Combine(Util.RootFolder(),"GalaxyFreight","Backups",id.ToString("N"),System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(folder);
            var sav=Path.Combine(folder,Path.GetFileName(source));
            File.Copy(source,sav);
            File.Copy(JournalFile(id),Path.Combine(folder,Path.GetFileName(JournalFile(id))));
            using(var sha=SHA256.Create())
            using(var a=File.OpenRead(source))
            using(var b=File.OpenRead(sav)){
                var digest=sha.ComputeHash(a);
                if(!digest.SequenceEqual(sha.ComputeHash(b)))throw new IOException("备份校验失败，请重试");
                File.WriteAllText(Path.Combine(folder,"SHA256.txt"),BitConverter.ToString(digest).Replace("-","")+"  "+Path.GetFileName(source));
            }
            return folder;
        }
        private static bool CanRestore()
        {
            var lobby=SteamLobby.Instance;
            return pair==null && reconnectBinding==null && (lobby==null || !lobby.HasLobby) &&
                activeSave==null && delayedSaves.Count==0 && finishingScene==null &&
                (committing==null || committing.RecoveryOnly);
        }
        private sealed partial class PairRoom{internal bool RecoveryOnly{get{return broken;}}}
        internal static void TickRestore()
        {
            TickHistory();
            TickVault();
            if(pendingLoad==null)return;
            var requested=pendingLoad;pendingLoad=null;
            try{
                if(!CanRestore() || requested!=VerifiedRecovery())throw new IOException("存档或联机状态变化，已取消恢复");
                LoadingOverlay.Load(()=>LoadScreen.DoLoad(requested));
            }catch(Exception e){vaultNote=backupNote=e.GetBaseException().Message;}
        }
        internal static void DrawRecords(Rect r)
        {
            float x=r.x+12,y=r.y+121,w=r.width-24;
            if(DrawVault(x,y,w))return;
            y+=40;
            ReadTrialRecord();
            string queue=SaveLocked()?"正在写入或保护存档":"待保存 "+(delayedSaves.Count+(activeSave==null?0:1));
            SteamLobby.Instance.Caption(new Rect(x,y,w,28),"本地 "+displayedColony.ToString("N").Substring(0,12)+"  ·  "+queue);
            SteamLobby.Instance.Caption(new Rect(x,y+27,w,29),"当前存档  "+Path.GetFileName(SaveLoader.GetActiveSaveFilePath()));
            SteamLobby.Instance.Caption(new Rect(x,y+56,w,46),recordText);
            bool old=GUI.enabled;
            try{
                GUI.enabled=old && confirmedPath!=null;
                if(SteamLobby.Instance.KeyButton(new Rect(x,y+100,110,30),"复制路径"))GUIUtility.systemCopyBuffer=confirmedPath;
                if(SteamLobby.Instance.KeyButton(new Rect(x+118,y+100,130,30),"备份确认档")){
                    string folder=BackupConfirmed();GUIUtility.systemCopyBuffer=folder;
                    backupNote="已备份确认档及交割记录，目录已复制。";
                }
                GUI.enabled=GUI.enabled && CanRestore();
                bool armed=Time.realtimeSinceStartup<confirmUntil;
                if(SteamLobby.Instance.KeyButton(new Rect(x+256,y+100,w-256,30),armed?"确认放弃未保存进度":"读取确认档")){
                    if(armed){pendingLoad=VerifiedRecovery();confirmUntil=0;}
                    else confirmUntil=Time.realtimeSinceStartup+8;
                }
            }catch(Exception e){backupNote=e.GetBaseException().Message;refreshTrial=0;}
            finally{GUI.enabled=old;}
            SteamLobby.Instance.Caption(new Rect(x,y+137,w,58),Time.realtimeSinceStartup<confirmUntil?
                "读取将放弃未保存进度。8 秒内再次点击确认，超时取消。":
                backupNote??"正常续玩请读自己的最新档。异常恢复请先离房并停止重连，读取确认档会放弃该档后的进度。");
        }
    }
}
