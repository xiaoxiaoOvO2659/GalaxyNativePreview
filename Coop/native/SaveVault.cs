using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static string FreightRoot {get{return Path.Combine(Util.RootFolder(),"GalaxyFreight");}}
        private static string Library {get{return Path.Combine(FreightRoot,"Library");}}
        private static string Short(Guid id){return id.ToString("N").Substring(0,10);}
        private static Guid CurrentBranch()
        {
            var mark=SkyMarker();
            Guid value;
            if(mark==null || string.IsNullOrEmpty(mark.SaveBranch))return Guid.Empty;
            if(!Guid.TryParseExact(mark.SaveBranch,"N",out value) || value==Guid.Empty)
                throw new InvalidDataException("联机存档分支损坏");
            return value;
        }
        private static string BranchJournal(Guid id,Guid branch)
        {
            return Path.Combine(FreightRoot,id.ToString("N")+(branch==Guid.Empty?"":"."+branch.ToString("N"))+".head");
        }
        private static void CheckBranch(Guid remote)
        {
            if(CurrentBranch()!=remote)throw new InvalidDataException("存档分支不一致，请双方核对回档点与批次。已停止跨星操作。");
        }
        private static string Digest(string file)
        {
            using(var sha=SHA256.Create())
            using(var stream=File.OpenRead(file))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
        }
        private static void FlushSave(string file)
        {
            using(var f=new FileStream(file,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){
                if(f.Length<1024)throw new IOException("原版存档未写完");
                f.Flush(true);
            }
        }
        private static void AtomicRecord(string path,params string[] lines)
        {
            string temp=path+"."+Short(Guid.NewGuid())+".tmp";
            File.WriteAllLines(temp,lines);
            using(var f=new FileStream(temp,FileMode.Open,FileAccess.ReadWrite,FileShare.None))f.Flush(true);
            File.Move(temp,path);
        }

        // No machine-specific paths, executable types or connection credentials in a package.
        private sealed class VaultEntry
        {
            internal string Folder,Hash,Stamp;
            internal Guid Local,Room,Peer,Branch,Point,Transfer;
            internal bool Host;
            internal string Original="colony.sav";
            internal string FileName {get{return Path.Combine(Folder,Original);}}
            internal string Record {get{return Path.Combine(Folder,"record.txt");}}
            internal string Seal {get{return Path.Combine(Folder,"ready.sha256");}}
            internal string Title {get{return Original+" · "+(Host?"房主":"好友")+" W"+Local.ToByteArray()[Host?14:15]+
                (Point==Guid.Empty?" · 换机":" · 回档 "+Short(Point));}}
            internal void Write()
            {
                AtomicRecord(Record,PairProtocol.Release,PairProtocol.Profile.ToString(),Local.ToString(),Room.ToString(),
                    Peer.ToString(),Branch.ToString(),Point.ToString(),Host?"host":"guest",Stamp,Transfer.ToString(),Hash,Original);
            }
            internal void Publish(){AtomicRecord(Seal,Digest(Record));}
            internal static VaultEntry Read(string folder)
            {
                var v=new VaultEntry{Folder=folder};
                if(new FileInfo(v.Record).Length>1024 || new FileInfo(v.Seal).Length>80 || File.ReadAllText(v.Seal).Trim()!=Digest(v.Record))
                    throw new InvalidDataException("存档清单不完整或已更改");
                var a=File.ReadAllLines(v.Record);
                if((a.Length!=11 && a.Length!=12) || (a[0]!=PairProtocol.Release && a[0]!="0.3.48" && a[0]!="0.3.47" && a[0]!="0.3.46" && a[0]!="0.3.2-transit.1" && a[0]!="0.3.1-colony.1" && a[0]!="0.3.0-opening.1" && a[0]!="0.2.83-world.1" && a[0]!="0.2.82-print.1" && a[0]!="0.2.81-stories.1" && a[0]!="0.2.80-join.1" && a[0]!="0.2.79-claim.1" && a[0]!="0.2.78-orbit.1" && a[0]!="0.2.77-mining.1" && a[0]!="0.2.76-tcp.1" && a[0]!="0.2.75-knowledge.1" && a[0]!="0.2.74-history.1" && a[0]!="0.2.73-safe.1" && a[0]!="0.2.72-flight.1" && a[0]!="0.2.71-pad.1" && a[0]!="0.2.70-view.1" && a[0]!="0.2.69-work.2" && a[0]!="0.2.69-work.1" && a[0]!="0.2.68-state.1" && a[0]!="0.2.67-hud.1" && a[0]!="0.2.66-view.1" && a[0]!="0.2.65-wear.1" && a[0]!="0.2.64-rejoin.1" && a[0]!="0.2.63-native.1" && a[0]!="0.2.62-rooms.1" && a[0]!="0.2.61-recovery.1" && a[0]!="0.2.60-opening.1" && a[0]!="0.2.59-independent.1") || a[1]!=TrialProfile(a[0]).ToString())
                    throw new InvalidDataException("双方需使用同一版整合包及 DLC 配置");
                v.Local=Guid.Parse(a[2]);v.Room=Guid.Parse(a[3]);v.Peer=Guid.Parse(a[4]);
                v.Branch=Guid.Parse(a[5]);v.Point=Guid.Parse(a[6]);v.Host=a[7]=="host";
                v.Stamp=a[8];v.Transfer=Guid.Parse(a[9]);v.Hash=a[10];
                if(a.Length==12){
                    v.Original=a[11];
                    if(v.Original!=Path.GetFileName(v.Original) || v.Original.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                       !v.Original.EndsWith(".sav",StringComparison.OrdinalIgnoreCase))throw new IOException("存档文件名无效");
                }
                var bytes=v.Local.ToByteArray();
                bytes[0]^=(byte)(v.Host?1:2);
                if(new Guid(bytes)!=v.Room || bytes[14]==bytes[15] || (!v.Host && a[7]!="guest"))throw new InvalidDataException("房间或角色错误");
                bytes[0]^=(byte)(v.Host?2:1);
                if(new Guid(bytes)!=v.Peer || v.Local==Guid.Empty || v.Room==Guid.Empty || v.Peer==Guid.Empty ||
                   (v.Stamp!="" && !Regex.IsMatch(v.Stamp,"^[0-9A-F]{64}$")) || !Regex.IsMatch(v.Hash,"^[0-9A-F]{64}$"))
                    throw new InvalidDataException("配对或交割记录无效");
                return v;
            }
            internal Guid Destination(int batch)
            {
                if(Point==Guid.Empty)return Branch;
                if(batch<1 || batch>9999)throw new InvalidDataException("回档批次需在 1 至 9999 之间");
                using(var sha=SHA256.Create())
                    return new Guid(sha.ComputeHash(Room.ToByteArray().Concat(Point.ToByteArray()).Concat(BitConverter.GetBytes(batch)).ToArray()).Take(16).ToArray());
            }
        }

        private static VaultEntry CaptureVault(Guid pointId)
        {
            RequireSetup();RequireVaultReady();
            if(!IsLocalPair || File.Exists(pairPath) || SaveLocked() || activeSave!=null || delayedSaves.Count!=0 ||
                !Game.Instance.CanSave())throw new IOException("请使用共同开局档，等待保存及交割完成");
            var b=RecoverBinding();
            var v=new VaultEntry{Local=b.Local,Room=b.Binding,Peer=b.Peer,Host=b.Host,Point=pointId,Branch=CurrentBranch()};
            if(pointId==Guid.Empty && pair!=null && !pair.CanPoint())
                throw new IOException("联机导出请先暂停，等待交割和订阅完成");
            string journal=JournalFile(b.Local),path;
            v.Stamp=PairRoom.ReadJournal(journal,out path);
            if(v.Stamp!=PairRoom.ComputeStamp(SkyMarker()))throw new IOException("交割记录与当前存档不符，请先恢复确认档");
            if(path!=null)v.Transfer=Guid.Parse(File.ReadAllLines(journal)[2]);
            v.Original=Path.GetFileName(SaveLoader.GetActiveSaveFilePath());
            if(string.IsNullOrEmpty(v.Original))v.Original="Galaxy-"+Short(v.Room)+".sav";
            v.Folder=Path.Combine(Library,System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+(b.Host?"H":"G")+"-"+
                (pointId==Guid.Empty?"Move-"+Short(Guid.NewGuid()):Short(pointId)));
            if(Directory.Exists(v.Folder))throw new IOException("保存目录已存在");
            Directory.CreateDirectory(v.Folder);
            if(SaveLoader.Instance.Save(v.FileName,false,false)!=v.FileName)throw new IOException("原版存档写入失败");
            FlushSave(v.FileName);
            CheckFile(v.Local,v.FileName);
            v.Hash=Digest(v.FileName);
            v.Write();
            if(pointId==Guid.Empty)v.Publish();
            if(pointId==Guid.Empty)RememberSave(v.FileName,"换机备份");
            return v;
        }

        // Host proposes (1), guest explicitly accepts and saves (2), host saves (3).
        // Each seal requires evidence of the peer's durable write. No .sav goes on the wire.
        private sealed partial class PairRoom
        {
            internal Guid point;
            internal byte pointStage;
            private VaultEntry prepared;
            private float pointDeadline;
            internal bool CanPoint()
            {
                return DockReady() && !receiverBusy && !SceneBusy && !SaveLocked() && activeSave==null &&
                    delayedSaves.Count==0 && SpeedControlScreen.Instance.IsPaused && !broken;
            }
            internal void RequestPoint()
            {
                if(!CanPoint())throw new IOException("请双方暂停游戏，等待交割与订阅应用完成");
                if(binding.Host && pointStage==0){
                    upgradePlan=requestUpgrade?PlanUpgrade():null;
                    upgradeKey=requestUpgrade?Guid.NewGuid():Guid.Empty;
                    point=Guid.NewGuid();pointStage=1;pointDeadline=Time.realtimeSinceStartup+120;
                    vaultNote=requestUpgrade?"等待好友同意升级，原双人档会保留。":"已暂停。等待好友点击「同意并保存」，请保持暂停。";
                }else if(!binding.Host && pointStage==1){
                    prepared=CaptureVault(point);StageUpgrade();
                    pointStage=2;vaultNote="已保存，等待房主写入";
                }else throw new IOException("请等待房主发起共同保存");
            }
            private void ResetPoint(string note)
            {
                point=Guid.Empty;pointStage=0;prepared=null;upgradeKey=Guid.Empty;upgradePlan=stagedUpgrade=null;
                if(note!=null)vaultNote=note;
            }
            internal void MonitorPoint()
            {
                if(pointStage>0 && pointStage<4 && (Time.realtimeSinceStartup>pointDeadline ||
                    (prepared!=null && (!SpeedControlScreen.Instance.IsPaused || prepared.Stamp!=FlightStamp()))))
                    ResetPoint("共同保存已过期或进度已变化，请重新发起");
            }
            private void ReceivePoint(PairPacket p)
            {
                if(p.PointStage==0){
                    // The host only transmits in a reply. The first poll after its click
                    // necessarily predates the proposal and is not a cancellation.
                    if(binding.Host && pointStage==1)return;
                    if(pointStage!=0)ResetPoint(pointStage<4?"对方取消了共同保存":null);
                    return;
                }
                if(!binding.Host && p.PointStage==1 && point!=p.Point){
                    point=p.Point;pointStage=1;prepared=null;pointDeadline=Time.realtimeSinceStartup+120;
                    upgradeKey=p.UpgradeKey;upgradePlan=p.UpgradePlan;
                    Show(upgradeKey!=Guid.Empty?"房主请求升级多人档。双方保留旧档，确认后另存新档。":"房主请求共同保存，点击「同意并保存」会暂停本机并写入共同回档点。");
                    return;
                }
                if(p.Point!=point)return;
                try{
                    if(p.UpgradeKey!=upgradeKey || p.UpgradePlan!=upgradePlan)throw new IOException("双方升级请求不一致");
                    if(binding.Host && pointStage==1 && p.PointStage==2){
                        if(!CanPoint())return;
                        prepared=CaptureVault(point);StageUpgrade();pointStage=3;
                    }else if((!binding.Host && pointStage==2 && p.PointStage==3) ||
                             (binding.Host && pointStage==3 && p.PointStage==4)){
                        if(!CanPoint() || prepared.Stamp!=FlightStamp())throw new IOException("进度已变化，请重新共同保存");
                        prepared.Publish();RememberSave(prepared.FileName,"共同保存");entries=null;quickPoints=null;pointStage=(byte)(binding.Host?5:4);
                        vaultNote="共同回档点 "+Short(point)+" 已保存。双方回主菜单后选相同编号及批次。";
                        if(binding.Host && upgradeKey!=Guid.Empty)FinishUpgrade();else Show(vaultNote);
                    }else if(!binding.Host && pointStage==4 && p.PointStage==5){
                        if(upgradeKey!=Guid.Empty)FinishUpgrade();ResetPoint(null);
                    }
                }catch(Exception e){ResetPoint(e.GetBaseException().Message);}
            }
        }


        private static VaultEntry starting;
        private static Guid targetBranch;
        private static string bootstrap,loadError;
        private static string VaultPath(Guid local,Guid branch)
        {
            return Path.Combine(FreightRoot,"Restored",local.ToString("N"),branch.ToString("N"));
        }
        private static void RequireVaultReady()
        {
            if(starting!=null || loadError!=null)throw new IOException(loadError??"正在恢复联机档");
        }
        private static void CheckVacant(Guid local,Guid branch)
        {
            if(File.Exists(BranchJournal(local,branch)) || Directory.Exists(VaultPath(local,branch)))
                throw new IOException("此分支已存在。换机请使用空白档案，回档请双方改用新的批次。");
        }
        private static string StageVault(string folder,int batch)
        {
            RequireSetup();RequireVaultReady();
            if(!CanRestore() || HasOpeningTcp || File.Exists(pairPath))throw new IOException("请离房并停止重连，使用共同开局模式");
            var v=VaultEntry.Read(folder);
            Guid target=v.Destination(batch);
            CheckVacant(v.Local,target);
            string destination=Path.Combine(FreightRoot,"Staging",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(destination);
            string copy=Path.Combine(destination,"load.sav");
            try{
                File.Copy(v.FileName,copy);
                if(Digest(copy)!=v.Hash)throw new InvalidDataException("存档校验失败，文件不完整或已更改");
                CheckFile(v.Local,copy);
            }catch{DiscardStaging(copy);throw;}
            bootstrap=copy;targetBranch=target;starting=v;
            return copy;
        }
        private static void DiscardStaging(string copy)
        {
            if(copy==null)return;
            try{
                if(File.Exists(copy)){
                    File.SetAttributes(copy,FileAttributes.Normal);
                    File.Delete(copy);
                }
                Directory.Delete(Path.GetDirectoryName(copy));
            }catch(Exception e){Debug.LogWarning("[Galaxy Vault] "+e.Message);}
        }
        // Run only after the native loader has reconstructed the actual worlds and ledger.
        // Never install a journal merely from an imported text file.
        private static bool FinishVaultLoad(Game game)
        {
            if(starting==null)return loadError==null;
            if(!game.GameStarted() || !string.Equals(SaveLoader.GetActiveSaveFilePath(),bootstrap,StringComparison.OrdinalIgnoreCase))return false;
            var v=starting;
            try{
                var b=RecoverBinding();
                var marker=SkyMarker();
                if(b.Binding!=v.Room || b.Host!=v.Host || b.Local!=v.Local || b.Peer!=v.Peer ||
                   CurrentBranch()!=v.Branch || PairRoom.ComputeStamp(marker)!=v.Stamp)
                    throw new InvalidDataException("档内配对、分支或交割记录与迁移包不符");
                CheckVacant(b.Local,targetBranch);
                var folder=VaultPath(b.Local,targetBranch);
                string name="Galaxy-"+Short(v.Room)+(v.Host?"-Host-":"-Guest-")+Short(targetBranch);
                var active=Path.Combine(SaveLoader.GetSavePrefix(),name,name+"-"+Short(Guid.NewGuid())+".sav");
                marker.SaveBranch=targetBranch==Guid.Empty?null:targetBranch.ToString("N");
                if(File.Exists(active) || SaveLoader.Instance.Save(active,false,false)!=active)
                    throw new IOException("恢复档保存失败，请返回主菜单重试");
                FlushSave(active);
                CheckFile(b.Local,active);
                Directory.CreateDirectory(folder);
                if(v.Stamp!=""){
                    string confirmed=Path.Combine(folder,"confirmed.sav");
                    File.Copy(active,confirmed);
                    FlushSave(confirmed);
                    if(Digest(active)!=Digest(confirmed))throw new IOException("恢复档副本损坏");
                    AtomicRecord(JournalFile(b.Local),v.Stamp,confirmed,v.Transfer.ToString(),Digest(confirmed));
                }
                SaveLoader.SetActiveSaveFilePath(active);
                refreshTrial=0;
                vaultNote="已恢复 "+v.Title+" · 分支 "+Short(targetBranch);
                Show(vaultNote);
            }catch(Exception e){
                loadError="恢复失败，请返回主菜单。"+e.GetBaseException().Message;
                Show(loadError);
            }finally{
                starting=null;
                DiscardStaging(bootstrap);
                bootstrap=null;
            }
            return loadError==null;
        }

        // Quarantine verified historical copies only. Never walk the cloud or autosave tree.
        private sealed class HistoryItem
        {
            internal string Source,Hash;
            internal bool Folder;
        }
        private static List<HistoryItem> preview;
        private static bool PlainPath(string path)
        {
            if(!File.Exists(path) && !Directory.Exists(path))return false;
            string root=Path.GetFullPath(Util.RootFolder()).TrimEnd('\\','/');
            path=Path.GetFullPath(path);
            if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return false;
            while(!string.Equals(path,root,StringComparison.OrdinalIgnoreCase)){
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
                path=Path.GetDirectoryName(path);
            }
            return true;
        }
        private static List<HistoryItem> ScanHistory()
        {
            RequireVaultReady();
            if(!IsLocalPair || !CanRestore() || SaveLocked())throw new IOException("请离房并停止重连后再清理");
            var id=RecoverBinding().Local;
            string active=Path.GetFullPath(SaveLoader.GetActiveSaveFilePath());
            var keep=new HashSet<string>(StringComparer.OrdinalIgnoreCase){active};
            var result=new List<HistoryItem>();
            if(!Directory.Exists(FreightRoot))return result;
            foreach(string head in Directory.GetFiles(FreightRoot,"*.head")){
                string checkpoint;
                PairRoom.ReadJournal(head,out checkpoint);
                keep.Add(Path.GetFullPath(checkpoint));
            }
            string journal=JournalFile(id),last;
            if(PairRoom.ReadJournal(journal,out last)!=PairRoom.ComputeStamp(SkyMarker()))
                throw new IOException("记录分叉，已取消清理");
            if(last!=null)CheckFile(id,last);
            string backups=Path.Combine(FreightRoot,"Backups",id.ToString("N"));
            if(PlainPath(backups)){
                var list=new List<HistoryItem>();
                foreach(string d in Directory.GetDirectories(backups).OrderByDescending(s=>s)){
                    if(!Regex.IsMatch(Path.GetFileName(d),@"^\d{8}-\d{6}-\d{3}$") || !PlainPath(d) ||
                       Directory.GetFileSystemEntries(d).Length!=3)continue;
                    string head=Path.Combine(d,Path.GetFileName(journal)),sha=Path.Combine(d,"SHA256.txt");
                    if(!PlainPath(head) || !PlainPath(sha))continue;
                    string original;
                    PairRoom.ReadJournal(head,out original);
                    var sav=Path.Combine(d,Path.GetFileName(original));
                    if(!PlainPath(sav) || keep.Contains(sav))continue;
                    CheckFile(id,sav);
                    string digest=Digest(sav);
                    if(File.ReadAllText(sha)!=digest+"  "+Path.GetFileName(sav))continue;
                    list.Add(new HistoryItem{Source=d,Folder=true,Hash=digest+Digest(head)});
                }
                result.AddRange(list.Skip(3));
            }
            string dir=Path.GetDirectoryName(active);
            if(string.Equals(Path.GetFileName(dir),"auto_save",StringComparison.OrdinalIgnoreCase))dir=Path.GetDirectoryName(dir);
            if(PlainPath(dir) && dir.StartsWith(Path.GetFullPath(SaveLoader.GetSavePrefix()).TrimEnd('\\','/')+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
               && !string.Equals(Path.GetFileName(dir),"auto_save",StringComparison.OrdinalIgnoreCase)){
                var list=new List<HistoryItem>();
                foreach(var file in Directory.GetFiles(dir,"Galaxy-*.sav").OrderByDescending(File.GetLastWriteTimeUtc)){
                    if(keep.Contains(file) || !PlainPath(file) || !Regex.IsMatch(Path.GetFileName(file),
                        @"^Galaxy-(Freight|Sky|Mining|Knowledge|Transit|Boarding|Dock|Orbital)-\d{8}-\d{9}-[a-f0-9]{8}\.sav$"))continue;
                    SaveGame.Header h;
                    if(SaveLoader.LoadHeader(file,out h).colonyGuid!=id || h.buildVersion!=WorldProtocol.Build)continue;
                    list.Add(new HistoryItem{Source=file,Hash=new FileInfo(file).Length+"-"+File.GetLastWriteTimeUtc(file).Ticks});
                }
                result.AddRange(list.Skip(3));
            }
            return result;
        }
        private static string ArchiveHistory()
        {
            var current=ScanHistory();
            if(preview==null || preview.Count==0 || !current.Select(i=>i.Source+i.Hash).SequenceEqual(preview.Select(i=>i.Source+i.Hash)))
                throw new IOException("历史列表已变，请重新预览");
            string dest=Path.Combine(FreightRoot,"Archive",System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Short(Guid.NewGuid()));
            Directory.CreateDirectory(dest);
            if(!PlainPath(dest))throw new IOException("归档目录无效");
            AtomicRecord(Path.Combine(dest,"original.txt"),current.Select(i=>i.Source).ToArray());
            preview=null;
            foreach(var entry in current){
                string to=Path.Combine(dest,Path.GetFileName(entry.Source));
                if(entry.Folder)Directory.Move(entry.Source,to);
                else File.Move(entry.Source,to);
            }
            return dest;
        }


        private static string vaultNote="",entryPath="",batchText="1",approved,action;
        private static bool oldPanel,moreTools;
        private static VaultEntry[] quickPoints;
        private static PairRoom saveRoom;
        private static Guid saveRequest;
        private static float waitForSave;
        internal static bool SaveInvitation {get{return pair!=null && !pair.IsPointHost &&
            pair.pointStage==1 && saveRoom==null;}}
        private sealed partial class PairRoom
        {
            internal bool IsPointHost {get{return binding.Host;}}
        }
        internal static void QueuePoint(){
            if(pair==null || saveRoom!=null || (pair.IsPointHost?pair.pointStage!=0:pair.pointStage!=1))return;
            requestUpgrade=false;saveRoom=pair;saveRequest=pair.point;waitForSave=Time.realtimeSinceStartup+30f;
            action="point";
        }
        private static void PauseForSave(){
            if(!IsLocalPair || SpeedControlScreen.Instance==null)throw new IOException("请先载入联机档。");
            if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause();
        }
        private static void TryQuickPoint(bool first){
            if(pair==null || pair!=saveRoom || pair.point!=saveRequest ||
               (pair.IsPointHost?pair.pointStage!=0:pair.pointStage!=1))
                throw new IOException("联机状态已改变，未执行共同保存。");
            if(first)PauseForSave();
            if(!SpeedControlScreen.Instance.IsPaused || Time.realtimeSinceStartup>=waitForSave)
                throw new IOException("已继续游戏或等待超时，未执行共同保存。");
            if(!pair.CanPoint()){
                vaultNote="已暂停，等待当前订阅或交割完成后自动保存。";
                if(first)Show(vaultNote);
                return;
            }
            saveRoom=null;
            pair.RequestPoint();
            Show(vaultNote);
        }
        private static string[] entries;
        private static int index;
        private static VaultEntry selected;
        private static void ResetVaultScreen()
        {
            entries=null;selected=null;approved=null;preview=null;action=null;loadError=null;
            oldPanel=moreTools=false;quickPoints=null;saveRoom=null;vaultNote="";entryPath="";index=0;
        }
        private static void TickVault()
        {
            if(pair!=null)pair.MonitorPoint();
            string task=action;action=null;
            if(task==null && saveRoom==null)return;
            try{
                if(saveRoom!=null){TryQuickPoint(task=="point");return;}
                if(task=="export"){
                    if(pair!=null)PauseForSave();
                    var v=CaptureVault(Guid.Empty);
                    GUIUtility.systemCopyBuffer=v.Folder;entries=null;quickPoints=null;
                    vaultNote="换机目录已复制到剪贴板，请将整个文件夹带到新电脑。";
                }
                if(task=="preview"){
                    preview=ScanHistory();
                    vaultNote="可移入归档 "+preview.Count+" 项，每类另留最新 3 项。归档仍占用磁盘空间。";
                }
                if(task=="archive"){
                    GUIUtility.systemCopyBuffer=ArchiveHistory();
                    vaultNote="已移入归档，路径已复制。原位置见 original.txt。";
                }
                if(task=="load"){
                    if(Game.Instance!=null || selected==null)throw new IOException("请从主菜单导入");
                    int batch;
                    int.TryParse(batchText,out batch);
                    if(approved!=Digest(selected.Record)+batchText)throw new IOException("选择已变，请重新确认");
                    string path=StageVault(selected.Folder,batch);
                    LoadingOverlay.Load(()=>LoadScreen.DoLoad(path));
                }
            }catch(Exception e){
                if(task=="load"){DiscardStaging(bootstrap);bootstrap=null;starting=null;}
                saveRoom=null;vaultNote=e.GetBaseException().Message;Show(vaultNote);preview=null;
            }
        }
        private static int[] quickBatches;
        private static string[] quickSeals;
        private static void ScanQuickPoints(){
            var points=new List<VaultEntry>();
            var batches=new List<int>();
            var seals=new List<string>();
            if(Directory.Exists(Library)){
                foreach(var folder in Directory.GetDirectories(Library).OrderByDescending(s=>s)){
                    if(!File.Exists(Path.Combine(folder,"ready.sha256")))continue;
                    try{
                        var v=VaultEntry.Read(folder);
                        if(v.Point==Guid.Empty)continue;
                        int batch=1;
                        while(batch<10000 && (File.Exists(BranchJournal(v.Local,v.Destination(batch))) ||
                            Directory.Exists(VaultPath(v.Local,v.Destination(batch)))))batch++;
                        if(batch>9999)continue;
                        batches.Add(batch);seals.Add(Digest(v.Record));points.Add(v);
                        if(points.Count==3)break;
                    }catch(Exception e){vaultNote="备份核对失败 · "+e.GetBaseException().Message;}
                }
            }
            quickPoints=points.ToArray();quickBatches=batches.ToArray();quickSeals=seals.ToArray();
        }
        private static void QuickVault(float x,float y,float w,bool old){
            if(!showPoints || IsLocalPair){DrawHistory(x,y,w);return;}
            {
                if(SteamLobby.Instance.KeyButton(new Rect(x+w-106,y,106,34),"返回"))showPoints=false;
                if(quickPoints==null)ScanQuickPoints();
                SteamLobby.Instance.Caption(new Rect(x,y,w-115,43),"共同回档   双方选择同一编号和批次，载入后另建分支。");
                if(quickPoints.Length==0)SteamLobby.Instance.Caption(new Rect(x,y+66,w,42),"还没有共同回档点。正常续玩请用原版「载入游戏」。");
                for(int i=0;i<quickPoints.Length;i++){
                    var v=quickPoints[i];
                    GUI.enabled=old && CanRestore() && starting==null;
                    string tag=Path.GetFileName(v.Folder);
                    SteamLobby.Instance.Caption(new Rect(x,y+48+i*55,w-135,50),v.Title+"\n"+tag.Substring(0,Math.Min(15,tag.Length))+"   ·   批次 "+quickBatches[i]);
                    if(SteamLobby.Instance.KeyButton(new Rect(x+w-128,y+50+i*55,128,41),"载入此回档点")){
                        selected=v;batchText=quickBatches[i].ToString();approved=quickSeals[i]+batchText;
                        action="load";
                    }
                }
                GUI.enabled=old;
                if(SteamLobby.Instance.KeyButton(new Rect(x,y+222,w,31),"更多工具    ·    换机导入、历史回档点与自选批次"))moreTools=true;
            }
        }
        private static bool DrawVault(float x,float y,float w)
        {
            bool old=GUI.enabled;
            try{
                if(Game.Instance!=null && !IsLocalPair){
                    SteamLobby.Instance.Caption(new Rect(x,y,w,80),"请载入共同开局档。换机导入与共同回档请从主菜单进入。");
                    return true;
                }
                if(!moreTools){QuickVault(x,y,w,old);if(!showPoints || IsLocalPair)return true;}
                else if(IsLocalPair){
                    if(SteamLobby.Instance.KeyButton(new Rect(x,y,110,31),"返回")){moreTools=oldPanel=false;confirmUntil=0;}
                    if(SteamLobby.Instance.KeyButton(new Rect(x+118,y,175,31),"历史归档"))oldPanel=false;
                    if(SteamLobby.Instance.KeyButton(new Rect(x+301,y,w-301,31),"交割备份与恢复"))oldPanel=true;
                    if(oldPanel)return false;
                    SteamLobby.Instance.Caption(new Rect(x,y+52,w,48),"离房并停止重连后可整理本机历史。每类另留最新 3 项，归档仍占用磁盘空间。");
                    SteamLobby.Instance.Caption(new Rect(x,y+111,w,45),"预览只统计数量。确认后移动旧交割档和手动备份，自动复制归档目录。");
                    if(SteamLobby.Instance.KeyButton(new Rect(x,y+165,242,32),"导出本机换机包"))action="export";
                    GUI.enabled=old && CanRestore();
                    if(SteamLobby.Instance.KeyButton(new Rect(x,y+220,242,31),"预览历史清理"))action="preview";
                    GUI.enabled=GUI.enabled && preview!=null && preview.Count>0;
                    if(SteamLobby.Instance.KeyButton(new Rect(x+250,y+220,w-250,31),"确认移入归档"))action="archive";
                }else{
                    if(SteamLobby.Instance.KeyButton(new Rect(x,y,86,28),"返回")){moreTools=false;quickPoints=null;}
                    SteamLobby.Instance.Caption(new Rect(x+96,y,w-96,28),"换机只导入自己的包。共同回档需相同编号和批次。");
                    if(entries==null){
                        entries=Directory.Exists(Library)?Directory.GetDirectories(Library).Where(d=>File.Exists(Path.Combine(d,"ready.sha256"))).OrderByDescending(d=>d).ToArray():new string[0];
                        index=0;
                        if(entries.Length>0)entryPath=entries[0];
                    }
                    GUI.enabled=old && entries.Length>0;
                    if(SteamLobby.Instance.KeyButton(new Rect(x,y+34,98,29),"上一份")){index=(index+entries.Length-1)%entries.Length;entryPath=entries[index];selected=null;}
                    if(SteamLobby.Instance.KeyButton(new Rect(x+104,y+34,98,29),"下一份")){index=(index+1)%entries.Length;entryPath=entries[index];selected=null;}
                    GUI.enabled=old;
                    SteamLobby.Instance.Caption(new Rect(x+216,y+36,w-216,29),entries.Length==0?"尚无本地备份":(index+1)+"/"+entries.Length+"  "+Path.GetFileName(entries[index]));
                    string path=GUI.TextField(new Rect(x,y+73,w-109,29),entryPath,500);
                    if(SteamLobby.Instance.KeyButton(new Rect(x+w-103,y+73,103,29),"粘贴目录"))path=GUIUtility.systemCopyBuffer.Trim().Trim('"');
                    if(path!=entryPath){entryPath=path;selected=null;vaultNote="";}
                    if(SteamLobby.Instance.KeyButton(new Rect(x,y+112,140,30),"核对配对信息")){
                        selected=null;approved=null;
                        if(!Path.IsPathRooted(entryPath))throw new IOException("请先粘贴本机完整目录");
                        selected=VaultEntry.Read(Path.GetFullPath(entryPath));
                        vaultNote="请核对角色，勿载入对方的包。导入会在本机生成新存档。";
                    }
                    if(selected!=null){
                        SteamLobby.Instance.Caption(new Rect(x+147,y+115,w-147,30),selected.Title);
                        if(SteamLobby.Instance.KeyButton(new Rect(x,y+158,140,30),"复制包路径"))GUIUtility.systemCopyBuffer=selected.Folder;
                        if(selected.Point!=Guid.Empty){
                            SteamLobby.Instance.Caption(new Rect(x+150,y+161,92,31),"回档批次");
                            batchText=GUI.TextField(new Rect(x+238,y+158,77,30),batchText,4);
                        }
                        GUI.enabled=old && CanRestore() && starting==null;
                        if(SteamLobby.Instance.KeyButton(new Rect(x,y+213,w,34),selected.Point==Guid.Empty?"导入换机包并载入":"按此批次建立新分支并载入")){
                            approved=Digest(selected.Record)+batchText;action="load";
                        }
                    }
                }
            }catch(Exception e){vaultNote=e.GetBaseException().Message;}
            finally{GUI.enabled=old;}
            SteamLobby.Instance.Caption(new Rect(x,y+265,w,93),loadError??(!moreTools && IsLocalPair && Time.realtimeSinceStartup<confirmUntil?
                "即将读取  "+Path.GetFileName(confirmedPath):!string.IsNullOrEmpty(vaultNote)?vaultNote:
                "正常续玩用原版读档。共同回档请在主菜单进入此页。"));
            return true;
        }
    }
}
