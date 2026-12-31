using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Steamworks;
namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class PairRoom {
        private string Bilateral(Ledger l){
            string a=l.Sent+"-"+l.Id.ToString("N"),b=l.Received+"-"+l.Receipt.ToString("N");
            return replica.FourSeat<peerSeat?a+"/"+b:b+"/"+a;
        }
        internal string PairProof(){
            if(Diverged || durable==null || broken || fault!=null || writing!=null || waiting!=null || pendingReply!=null ||
               savedOffer!=null || departures.Count!=0 || move!=null || mineInbox!=null || skyInbox!=null ||
               (publicLane && (sky==null || mining==null || mining.State==Requested || Backlog!=null && Backlog.Length>0)))return null;
            string stamp=Bilateral(durable);
            if(publicLane)stamp+="|"+Bilateral(sky)+"|"+mining.Number+"-"+mining.Id.ToString("N");
            return BitConverter.ToString(OwnerHash(System.Text.Encoding.UTF8.GetBytes(stamp))).Replace("-","");
        }
        internal string SnapshotStamp(){return LaneStamp();}
        internal string SafeStamp(){
            string stamp=LaneStamp();
            if(CurrentHead()!=stamp || stamp!=head)throw new IOException("请先恢复最新的交割档");
            return stamp;
        }
    }
    private static string FourDirectory(){
        return Path.Combine(FreightRoot,"Four","History",SaveLoader.Instance.GameInfo.colonyGuid.ToString("N"));
    }
    private static string NewLocalSave(){
        var folder=FourDirectory();
        Directory.CreateDirectory(folder);
        if(!PlainPath(folder))throw new IOException("本席历史目录无效");
        var name=System.DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
        return Path.Combine(folder,name+".sav");
    }
    private sealed partial class FourSession {
        private string Watermarks(){
            return string.Join("|",lanes.Select((p,i)=>p==null?(i==me?Mark.FourId:""):p.SafeStamp()).ToArray());
        }
        private void RecordIndependent(string dest,string digest){
            var match=Independent137(digest);
            if(match!=null)Atomic(dest+".match",match);
        }
        private string[] Independent137(string digest){
            if(change!=null || Frozen || Mark.FourPending.Count!=0 || Mark.PendingMine!=null || Mark.PickupFrozen || Mark.StoryPlaying!=0 || Mark.ImpactPlaying)return null;
            var proof=lanes.Select(p=>p==null?new string('0',64):p.PairProof()).ToArray();
            if(proof.Any(p=>p==null))return null;
            var id=Guid.NewGuid().ToString("N");
            var info=new[]{Identity,LocalId,Token(id,"独立存档"),digest,"独立存档",Epoch.ToString("N"),Branch,
                string.Join("|",lanes.Select(l=>l==null?"":l.SafeStamp()).ToArray()),Mark.FourHistory.Substring(Mark.FourHistory.Length-32),""};
            info[9]=Seal(info);
            var lines=info.Concat(new[]{string.Concat(proof),""}).ToArray();
            lines[11]=Seal(lines);return lines;
        }
        // Drain to Z_STREAM_END, including Adler-32. A successful LoadHeader and a
        // hash of the copy alone cannot distinguish a directory from a whole save.
        internal static bool Complete137(string file,string tail){
            using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var r=new BinaryReader(f)){
                if(f.Length<16)return false;
                f.Position=4;int header=r.ReadInt32();
                if(header<0 || header+16L>=f.Length)return false;
                f.Position=12;bool compressed=r.ReadInt32()!=0;
                f.Position=header+16L;
                var block=new byte[65536];var output=new byte[65536];
                if(!compressed)return HasHistory137(f,tail,block);
                int prev=-1,b;
                while((b=f.ReadByte())>=0){
                    if(prev==120 && ((120<<8)+b)%31==0 && (b&32)==0){
                        long next=f.Position;
                        f.Position-=2;
                        try{if(Inflate137(f,block,output,tail))return true;}
                        catch(Ionic.Zlib.ZlibException){}
                        // A candidate that consumed several buffers was already in
                        // the body. Do not scan compressed bytes for new headers.
                        if(f.Position-next>65536)return false;
                        f.Position=next;
                    }
                    prev=b;
                }
                return false;
            }
        }
        private static bool HasHistory137(Stream f,string tail,byte[] block){
            int n,matched=0;
            while((n=f.Read(block,0,block.Length))>0)if(FindHistory137(block,n,tail,ref matched))return true;
            return false;
        }
        private static bool FindHistory137(byte[] block,int count,string tail,ref int matched){
            if(string.IsNullOrEmpty(tail))return true;
            for(int i=0;i<count;i++){
                if(matched==tail.Length){
                    int c=block[i];
                    if(!(c>=48 && c<=57 || c>=97 && c<=102))return true;
                    matched=0;
                }
                if(block[i]==tail[matched])matched++;
                else matched=block[i]==tail[0]?1:0;
            }
            return false;
        }
        private static bool Inflate137(Stream f,byte[] block,byte[] output,string tail){
            var z=new Ionic.Zlib.ZlibCodec();
            z.InitializeInflate(true);
            try{
                z.InputBuffer=block;z.OutputBuffer=output;
                bool found=false;int matched=0;
                for(;;){
                    if(z.AvailableBytesIn==0){
                        z.NextIn=0;z.AvailableBytesIn=f.Read(block,0,block.Length);
                    }
                    int before=z.AvailableBytesIn;
                    z.NextOut=0;z.AvailableBytesOut=output.Length;
                    int result=z.Inflate(Ionic.Zlib.FlushType.None);
                    if(!found)found=FindHistory137(output,z.NextOut,tail,ref matched);
                    if(result==1)return found && z.AvailableBytesIn==0 && f.Position==f.Length;
                    if(result!=0 || before==z.AvailableBytesIn && z.NextOut==0)return false;
                }
            }finally{z.EndInflate();}
        }
        private static readonly object historyGate137=new object();
        private void NativeHistory137(string file,string dest,string stamp,string kind){
            var point=SnapshotPoint370(file,kind,-1,Guid.Empty);
            var match=Independent137("");
            var tail=point[7].Substring(point[7].Length-32);
            System.Threading.Tasks.Task.Run(()=>{
                try{
                    lock(historyGate137){
                        var tmp=dest+".partial";
                        try{
                            for(int attempt=0;;attempt++){
                                try{
                                    using(var src=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read))
                                    using(var dst=File.Open(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
                                        src.CopyTo(dst);dst.Flush(true);
                                    }
                                    if(Complete137(tmp,tail))break;
                                    throw new IOException("Incomplete native save body or stale history");
                                }catch(IOException){
                                    if(attempt>=10)throw;
                                    System.Threading.Thread.Sleep(Math.Min(1500,100<<attempt));
                                }
                            }
                            string digest=Digest(tmp);
                            point[6]=digest;point[12]=Seal(point);
                            File.Move(tmp,dest);
                            Atomic(dest+".point",point);
                            Atomic(dest+".ok",stamp,digest,Path.GetFileName(file),point[4],point[3]);
                            if(match!=null){
                                match[3]=digest;
                                match[9]=Seal(match.Take(10).ToArray());
                                match[11]=Seal(match);Atomic(dest+".match",match);
                            }
                        }finally{File.Delete(tmp);}
                    }
                }catch(Exception ex){Debug.LogWarning("[Galaxy History] native copy skipped "+ex.Message);}
            });
        }
        internal void Remember(string file,string kind="安全",bool managed=false,PairRoom departure119=null,bool native137=false){
            try{
                if(departure119!=null)departure119.SafeStamp();
                if(lanes.Any(l=>l!=null && l.Diverged)){
                    if(departure119!=null && !departure119.Diverged){FlushSave(file);Debug.Log("[Galaxy 119] kept departure checkpoint without global proof");return;}
                    if(managed)throw new IOException("交割记录不同，请使用原版保存保留本地进度");
                    return;
                }
                if(file==null || committing!=null || Applying || retiring>=0 || clashes.Count!=0 || ownershipPending)return;
                string stamp;
                try{stamp=Watermarks();}
                catch(IOException){
                    if(departure119!=null){
                        // Keep the flushed native checkpoint. Never advertise an unverified
                        // vector for a global restore or bypass the departing pair's ledger.
                        departure119.SafeStamp();
                        FlushSave(file);
                        Debug.Log("[Galaxy 119] independent departure checkpoint "+Path.GetFileName(file));
                        return;
                    }
                    if(managed || ConnectedSeats()==(System.Numerics.BigInteger.One<<Size)-1)throw;
                    Debug.Log("[Galaxy Four] kept native save without independent proof while peers absent");return;
                }
                var dest=managed?file:NewLocalSave();
                if(native137 && !managed){NativeHistory137(file,dest,stamp,kind);return;}
                if(!managed)File.Copy(file,dest,false);
                else if(!PlainPath(file) || Path.GetFullPath(FourDirectory())!=Path.GetDirectoryName(Path.GetFullPath(file)) ||
                    !LocalName.IsMatch(Path.GetFileName(file)))throw new IOException("本席安全档写入位置不符");
                FlushSave(dest);
                string digest=Digest(dest);
                File.WriteAllLines(dest+".tmp",new[]{stamp,digest,Path.GetFileName(file),Epoch.ToString("N"),Branch});
                File.Move(dest+".tmp",dest+".ok");
                Describe(dest,file,digest,kind,-1,Guid.Empty);
                pendingCleanup=true;
                if(!managed || kind=="安全")RecordIndependent(dest,digest);
            }catch(Exception e){Debug.LogWarning("[Galaxy Four] history "+e);if(managed)throw;Show("安全档副本创建失败，原版档已保留 "+e.Message);}
        }
        // Only the explicit player backup gets a second entry in vanilla Continue.
        // Automatic transaction checkpoints and manually selected old saves are unchanged.
        internal bool BackUpForContinue115(){
            string history=Checkpoint("Manual");
            bool indexed=false;
            try{
                Remember(history,"安全",true);
                indexed=File.Exists(history+".ok");
            }catch(Exception error){Debug.LogWarning("[Galaxy Backup] history "+error);}

            const string warning="安全档已保留，但未生成继续游戏副本。请从联机存档页读取。";
            try{
                string folder=Path.GetDirectoryName(FourPath(room,me));
                Directory.CreateDirectory(folder);
                if(!PlainPath(folder))throw new IOException("存档目录无效");
                string visible=Path.Combine(folder,FourName(room,me)+"-Backup-"+Guid.NewGuid().ToString("N")+".sav");
                PublishCopy386(history,visible,Digest(history),".ok",warning);
            }catch(Exception e){
                Debug.LogWarning("[Galaxy Backup] "+e);
                throw new IOException(LocaleGT.T(indexed?warning:"继续游戏副本未生成。请用原版保存。"));
            }
            if(!indexed)SafetyAlert(LocaleGT.T("可从主菜单继续。联机安全档索引未更新。"));
            return indexed;
        }
        internal List<string> Usable(){
            if(lanes.Any(l=>l!=null && l.Diverged))return LocalCandidates(true);
            var folder=FourDirectory();var result=LocalCandidates(false);
            if(!Directory.Exists(folder))return result;
            string stamp;
            try{stamp=Watermarks();}catch(IOException){return result;}
            foreach(string seal in Directory.GetFiles(folder,"*.sav.ok").OrderByDescending(x=>x)){
                try{
                    var path=seal.Substring(0,seal.Length-3);
                    if(File.Exists(path+".point"))continue;
                    var record=File.ReadAllLines(seal);
                    if(record.Length<3 || record.Length>5 || (record.Length<5?Guid.Empty.ToString("N"):record[4])!=Branch ||
                       (record.Length==3?Epoch!=Guid.Empty:record[3]!=Epoch.ToString("N")) || record[0]!=stamp || !File.Exists(path) || Digest(path)!=record[1])continue;
                    if(!result.Contains(path))result.Add(path);
                }catch(IOException){continue;}
            }
            return result.OrderByDescending(x=>File.GetLastWriteTimeUtc(x)).ToList();
        }
    }
    internal static List<string> GroupTimeline(){return four.GroupRows();}
    private sealed partial class FourSession {
        internal List<string> GroupRows(){
            return Seals().Where(f=>PlainPath(f) && PlainPath(f.Substring(0,f.Length-3)))
                .Select(f=>f.Substring(0,f.Length-3)).ToList();
        }
    }
    internal static string FourTitle(string file){return four.Present(file);}
    internal static string RollbackNotice {get{return four==null?null:four.CheckNote;}}
    internal static string StorageSummary(){return four.Space();}
    internal static string StoreHint {get{return four.LocalBlocked?"交割记录落后，优先读取第一份存档。无匹配时请全员共同恢复。":
        four.AllPresent?"可单独回档。保留已结算的交割，好友重连后更新只读副本。":"离线保护中。等全员重连且交割结清后再清理旧档。";}}
    internal static string HistoryLocation {get{return FourDirectory();}}
    internal static List<string> FourFiles(bool create){
        return BrowseLocal(create).Where(path=>{
            try{return four.VerifyLocal(path);}catch(Exception ex){PairRoom.ViewWarning("history",ex);return false;}
        }).ToList();
    }
    internal static List<string> BrowseLocal(bool create){
        if(!create && four!=null && four.LocalBlocked && !FourActive)return four.LocalCandidates(true);
        if(four==null || Assigning || FourWriting || committing!=null || !Game.Instance.CanSave() || four.ownershipPending)
            throw new IOException("请等待交割和订阅结束");
        if(create && !four.BackUpForContinue115())return four.LocalCandidates(true);
        return four.Usable();
    }
    internal static void ResumeFile(string file){
        if(FourActive || !BrowseLocal(false).Contains(file) || !four.VerifyLocal(file) ||
                (File.Exists(file+".ok") && !FourSession.Complete137(file,null)))
            throw new IOException("存档校验失败或状态已变化，请刷新并选择其他存档");
        LoadingOverlay.Load(()=>{historyLoad349=true;try{LoadScreen.DoLoad(file);}finally{historyLoad349=false;}});
    }
 }
 public sealed partial class SteamLobby {
    private bool fourHistoryPage;
    private List<string> safeList;
    private string historyError,choice,storeInfo;
    private CSteamID lastFourLobby;
    private int historyIndex,historyFilter;
    private List<string> shownFiles;
    private string[] titles,details;
    private static readonly string[] filters={"可单独读取","本地备份","交割记录","共同存档"};
    private void PageHistory(){
        choice=null;
        shownFiles=historyFilter==3?NativeMod.GroupTimeline():safeList.Where(f=>historyFilter==0 || Path.GetFileName(f).StartsWith("Galaxy-Four-P",StringComparison.Ordinal)==(historyFilter==2)).ToList();
        historyIndex=Mathf.Clamp(historyIndex,0,Math.Max(0,(shownFiles.Count-1)/4));
        titles=new string[4];details=new string[4];
        for(int j=0;j<4 && historyIndex*4+j<shownFiles.Count;j++){
            string file=shownFiles[historyIndex*4+j];
            try{
                SaveGame.Header header;
                var info=SaveLoader.LoadHeader(file,out header);
                titles[j]=historyFilter==3?File.GetLastWriteTime(file).ToString("MM-dd HH:mm:ss")+"   "+
                    LocaleGT.T("共同存档")+" · "+Path.GetFileName(file).Substring(0,8):NativeMod.FourTitle(file);
                details[j]=(historyIndex==0 && j==0?LocaleGT.T("最新")+"  ·  ":"")+
                    LocaleGT.T("周期")+" "+info.numberOfCycles+"  ·  "+info.numberOfDuplicants+" "+LocaleGT.T("复制人")+"  ·  "+
                    (new FileInfo(file).Length/1048576d).ToString("0.0")+" MB";
            }catch(Exception ex){Debug.LogWarning("[Galaxy History] "+ex.Message);details[j]=Path.GetFileName(file);}
        }
    }
    private void HistoryFour(){
        try{
            if(NativeMod.FourHost){
                if(Hit(new Rect(16,152,249,35),NativeMod.AskingGroup?"取消共同存档":"共同存档",tile,mint))NativeMod.FourGroup(true);
                if(Hit(new Rect(274,152,252,35),"共同回档",tile,mint))NativeMod.FourGroup(false);
            }else if(!NativeMod.FourActive && (working || HasLobby)){
                if(Hit(new Rect(16,152,510,36),"离线游玩，停止自动连接",tile,light)){PlayOffline();return;}
            }else if((!NativeMod.FourActive || NativeMod.PeerMode) && !working && !HasLobby){
                bool canStop=NativeMod.FourRetrying;
                if(canStop && Hit(new Rect(275,152,250,36),"离线游玩",tile,light)){PlayOffline();return;}
                if(Hit(new Rect(16,152,canStop?249:510,36),"一键重连",mint,ink)){
                    try{fourError="";NativeMod.RetryFour(this);if(working || HasLobby){fourLink=true;fourHistoryPage=false;}}
                    catch(Exception ex){historyError=ex.GetBaseException().Message;NativeMod.SafetyAlert(historyError);}
                    return;
                }
            }else Caption(new Rect(21,152,500,36),"在线玩家暂停后，由房主发起共同保存或恢复。");
            if(safeList==null){safeList=NativeMod.BrowseLocal(false);storeInfo=NativeMod.StorageSummary();historyIndex=historyFilter=0;PageHistory();}
            if(Hit(new Rect(16,106,147,35),"备份我的进度",mint,tile)){
                safeList=NativeMod.BrowseLocal(true);storeInfo=NativeMod.StorageSummary();historyError=null;historyIndex=0;PageHistory();
            }
            if(Hit(new Rect(170,106,130,35),"交割记录",tile,mint,14)){transferPage=true;transferDetail=null;transferIndex=0;return;}
            if(Hit(new Rect(307,106,120,35),CopyText("复制路径"),tile,light))CopyValue(NativeMod.HistoryLocation,"复制路径");
            if(Hit(new Rect(434,106,92,35),"刷新",tile,light)){safeList=NativeMod.BrowseLocal(false);storeInfo=NativeMod.StorageSummary();historyError=null;historyIndex=0;PageHistory();}
            if(shownFiles==null)PageHistory();
            if(Hit(new Rect(16,193,142,30),filters[historyFilter],tile,mint,14)){
                historyIndex=0;historyFilter=(historyFilter+1)%filters.Length;historyError=null;PageHistory();
            }
            Text(new Rect(166,193,202,30),NativeMod.Player(NativeMod.FourMarker.FourSeat,10)+"   "+(historyIndex+1)+" / "+Math.Max(1,(shownFiles.Count+3)/4),light,14);
            if(Hit(new Rect(376,193,70,30),"‹",tile,light,18)){historyIndex--;historyError=null;PageHistory();}
            if(Hit(new Rect(456,193,70,30),"›",tile,light,18)){historyIndex++;historyError=null;PageHistory();}
            if(shownFiles.Count==0)Caption(new Rect(23,242,496,60),"当前分类没有可用存档");
            for(int j=0;j<4 && historyIndex*4+j<shownFiles.Count;j++){
                string file=shownFiles[historyIndex*4+j];
                int y=226+j*45;
                Block(new Rect(16,y,510,43),choice==file?plum:well);
                Text(new Rect(25,y,364,22),titles[j]??"无法读取存档头",light,14);
                Text(new Rect(25,y+21,364,20),details[j],muted,13);
                if(historyFilter==3)Text(new Rect(395,y+3,129,36),"共同回档",mint,14,TextAnchor.MiddleCenter);
                else if(titles[j]!=null && Hit(new Rect(395,y+3,129,36),choice==file?"确认读档":"读取",choice==file?mint:tile,light)){
                    if(NativeMod.FourActive)historyError="请先保存并离开房间，再读取本席档案。";
                    else if(choice!=file){choice=file;historyError="未保存的进度将丢失。再次点击确认读档。";}
                    else NativeMod.ResumeFile(file);
                }
            }
        }catch(Exception e){historyError=e.GetBaseException().Message;choice=null;if(safeList==null)safeList=new List<string>();}
        Text(new Rect(22,410,500,34),historyFilter==3?"共同档由房主发起共同回档，核对后读取。":NativeMod.FourActive?"离房后可单独读档。交割记录不同会提示，双方各自保留进度。":"离线可用原版保存。手动备份也会生成可从主菜单继续的存档。",light,14);
        Text(new Rect(22,439,500,48),historyError??(NativeMod.GroupNotice??(NativeMod.RollbackNotice??storeInfo??NativeMod.StoreHint)),historyError==null?muted:amber,13);
    }
 }
}
