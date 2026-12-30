using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // The native save animation may still own the only write callback when
    // the player presses Load. Let the current scene finish its writes first.
    [HarmonyPatch(typeof(LoadScreen),"DoLoad",new Type[]{typeof(string)})]
    private static class LoadAfterWrite {
        private static FourSession waiting;
        private static bool Busy {get{return activeSave!=null || delayedSaves.Count!=0 || committing!=null || finishingScene!=null;}}
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(string __0){
            if(four==null || Game.Instance==null || ClosingRoom || loadingFour || historyLoad349 || string.IsNullOrEmpty(__0))return true;
            if(waiting==four)return false;
            if(!Busy)return true;
            waiting=four;
            Debug.Log("[GT Reload] waiting for native save");
            Game.Instance.StartCoroutine(WaitForWrite(four,__0));
            return false;
        }
        private static System.Collections.IEnumerator WaitForWrite(FourSession owner,string path){
            float start=Time.realtimeSinceStartup;
            while(four==owner && !ClosingRoom && Busy && Time.realtimeSinceStartup-start<60f)
                yield return null;
            if(waiting!=owner)yield break;
            waiting=null;
            if(four!=owner || ClosingRoom)yield break;
            if(Busy){
                LoadingOverlay.Clear();
                Show("保存仍在进行，已保留当前游戏。请等保存完成后再加载。");
                yield break;
            }
            try{LoadScreen.DoLoad(path);}
            catch(Exception e){
                LoadingOverlay.Clear();
                Debug.LogWarning("[GT Reload] "+e);
                Show("读档失败 · "+e.GetBaseException().Message);
            }
        }
        internal static void Clear(){waiting=null;}
    }
    // Explicit history loads always win over automatic recovery.
    private static bool historyLoad349;
    [HarmonyPatch(typeof(LoadScreen),"DoLoad",new Type[]{typeof(string)})]
    private static class LatestLocalPoint {
        private static void Prefix(ref string __0){
            if(historyLoad349 || string.IsNullOrEmpty(__0) || loadingFour || (FourActive && !MenuRoom))return;
            try{
                SaveGame.Header h;
                var id=SaveLoader.LoadHeader(__0,out h).colonyGuid;
                if(h.buildVersion<=0 || id==Guid.Empty)return;
                var staged=FourSession.PendingArchive(id,__0) ?? FourSession.ResumeInterrupted(id,__0);
                if(staged!=null){
                    Debug.Log("[Galaxy Capture] staged recovery "+Path.GetFileName(staged));
                    __0=staged;return;
                }
            }catch(Exception e){Debug.LogWarning("[Galaxy Capture] no automatic selection "+e.Message);}
        }
    }
    private sealed partial class FourSession {
        // A pending ledger is NOT a save. Redirect only from the exact source bytes
        // to a flushed local save for this seat, while the old journal still matches.
        internal static void StageResume(Guid local,int peer,Guid tx,string prior,string stamp,string path,string digest,string sourceDigest=null){
            string journal=Path.Combine(FreightRoot,"Four",local.ToString("N")+"-"+peer+".head");
            string intent=journal+"."+tx.ToString("N")+".pending";
            if(!File.Exists(intent) || File.Exists(intent+".ready"))return;
            // A missing original is represented by "", never by a later active save.
            if(sourceDigest==null)sourceDigest=ActiveSourceDigest370();
            if(sourceDigest.Length==0)return;
            string[] row={"GT349",local.ToString("N"),peer.ToString(),tx.ToString("N"),prior??"",stamp,
                Path.GetFileName(path),digest,sourceDigest,""};
            row[9]=Seal(row);Atomic(intent+".ready",row);
        }
        internal static string ActiveSourceDigest370(){
            var source=SaveLoader.GetActiveSaveFilePath();
            return string.IsNullOrEmpty(source) || !File.Exists(source)?"":Digest(source);
        }
        internal static string ResumeInterrupted(Guid id,string input){
            string local=id.ToString("N"),dir=Path.Combine(FreightRoot,"Four");
            if(!Directory.Exists(dir) || !PlainPath(dir) || !File.Exists(input))return null;
            string chosen=null,hash=null;
            foreach(string ready in Directory.EnumerateFiles(dir,local+"-*.head.*.pending.ready")){
                try{
                    if(!PlainPath(ready) || new FileInfo(ready).Length>4096)continue;
                    string[] a=File.ReadAllLines(ready);int peer;Guid tx;
                    if(a.Length!=10 || a[0]!="GT349" || a[1]!=local || !int.TryParse(a[2],out peer) || peer<0 || peer>=OpeningProtocol.SeatCapacity ||
                       !Guid.TryParseExact(a[3],"N",out tx) || tx==Guid.Empty || a[9]!=Seal(a) ||
                       !TicketName.IsMatch(a[6]) || !a[6].StartsWith("Galaxy-Four-P"+(peer+1)+"-"))continue;
                    string head=Path.Combine(dir,local+"-"+peer+".head"),intent=head+"."+a[3]+".pending";
                    if(ready!=intent+".ready" || !PlainPath(intent) || !File.Exists(intent))continue;
                    string path=Path.Combine(dir,"Journal",local,a[6]);
                    if(hash==null)hash=Digest(input);
                    if(hash!=a[8] && hash!=a[7])continue;
                    string[] h=File.Exists(head)?File.ReadAllLines(head):new string[0];
                    if(h.Length==0?a[4]!="":h.Length!=4 || (h[0]!=a[4] && !(h[0]==a[5] && h[3]==a[7])))continue;
                    if(!PlainPath(path) || Digest(path)!=a[7] || CheckFile(id,path)==null)continue;
                    if(chosen!=null && chosen!=path){Debug.LogWarning("[Galaxy Persistence] ambiguous interrupted saves");return null;}
                    chosen=path;
                }catch(Exception ex){Debug.LogWarning("[Galaxy Persistence] recovery skipped "+ex.Message);}
            }
            return chosen;
        }
        // An interrupted assignment may be opened from its exact pre-save.
        // The pending marker remains locked until every seat proves its own post-save.
        internal static string PendingArchive(Guid id,string input){
            string local=id.ToString("N"),dir=Path.Combine(FreightRoot,"Four","Groups",local);
            string guard=Path.Combine(dir,"current");
            if(!PlainPath(guard))return null;
            var g=File.ReadAllLines(guard);
            Guid assignment;
            if(g.Length!=3 || g[0]!="P" || !Guid.TryParseExact(g[1],"N",out assignment) || assignment==Guid.Empty)return null;
            string prior=Path.Combine(dir,g[1]+".sav"),next=Path.Combine(dir,After(assignment).ToString("N")+".sav");
            if(!PlainPath(prior+".ok") || !PlainPath(next+".ok") || !PlainPath(next))return null;
            var a=File.ReadAllLines(prior+".ok");var b=File.ReadAllLines(next+".ok");
            if(a.Length!=10 || b.Length!=10 || a[9]!=Seal(a) || b[9]!=Seal(b) || a[0]!=b[0] || a[1]!=local || b[1]!=local ||
               !a[2].StartsWith(g[1],StringComparison.Ordinal) || !b[2].StartsWith(After(assignment).ToString("N"),StringComparison.Ordinal) ||
               a[6]!=g[2] || b[6]!=g[2] || b[5]!=g[1] || a[7]!=b[7] ||
               !(a[4].Split('@')[0]=="星球改派前" || a[4].Split('@')[0]=="火箭改派前") || a[4].Replace("改派前","改派后")!=b[4] ||
               a[3]!=Digest(input) || b[3]!=Digest(next) || CheckFile(id,next)==null)return null;
            return next;
        }
        private static readonly Regex TicketName=new Regex(@"^Galaxy-Four-P[1-9][0-9]{0,2}-\d{8}-\d{9}-[0-9a-f]{8}\.sav$");
        private static readonly Regex LocalName=new Regex(@"^\d{8}-\d{9}-[0-9a-f]{8}\.sav$");
        private static string Shelf(string section,string local){return Path.Combine(FreightRoot,"Four",section,local);}
        private string Transfers {get{return Shelf("Transit",LocalId);}}
        private string Contract {get{return Token("","本席续传");}}
        private string Vector(){
            return string.Join("|",Enumerable.Range(0,Math.Max(4,Size)).Select(i=>{
                byte[] data;
                return i==me?Mark.FourId:Mark.FourBooks.TryGetValue(i,out data)?
                    BitConverter.ToString(PairRoom.OwnerHash(data)).Replace("-",""):"";
            }).ToArray());
        }
        // Stored separately from the vanilla file. Keys 0..11 are common to ordinary and
        // transaction points. Keep only a bounded suffix, never infer lineage from time.
        // Capture after the native save appended its history entry, before another
        // lane or a manual save can advance the colony. Only the hash and seal wait.
        internal string[] SnapshotPoint370(string original,string kind,int peer,Guid tx){
            var line=Mark.FourHistory;
            if(line.Length<32 || line.Length%32!=0)throw new IOException("存档谱系异常");
            var raw=Path.GetFullPath(original);
            var root=Path.GetFullPath(Util.RootFolder()).TrimEnd('\\','/')+Path.DirectorySeparatorChar;
            return new[]{"GT37",LocalId,Contract,Branch,Epoch.ToString("N"),Vector(),"",
                line.Substring(Math.Max(0,line.Length-4096)),kind,peer.ToString(),tx.ToString("N"),
                raw.StartsWith(root,StringComparison.OrdinalIgnoreCase)?raw.Substring(root.Length):Path.GetFileName(raw),""};
        }
        private void Describe(string copy,string original,string digest,string kind,int peer,Guid tx,string[] snapshot=null){
            var rows=snapshot==null?SnapshotPoint370(original,kind,peer,tx):(string[])snapshot.Clone();
            if(rows[1]!=LocalId || rows[9]!=peer.ToString() || rows[10]!=tx.ToString("N") ||
                Path.GetFileName(rows[11])!=Path.GetFileName(original))throw new InvalidDataException("交割备用档写入失败");
            rows[6]=digest;
            rows[12]=Seal(rows);Atomic(copy+".point",rows);
        }
        private static string[] ReadPoint(string copy,string local){
            var file=copy+".point";
            if(!PlainPath(file) || new FileInfo(file).Length>65536)throw new IOException("缺少本席存档凭据");
            var a=File.ReadAllLines(file);
            if(a.Length!=13 || a[0]!="GT37" || a[1]!=local || a[12]!=Seal(a) ||
               a[5].Split('|').Length<4 || a[5].Split('|').Length>OpeningProtocol.SeatCapacity || a[6].Length!=64 || a[7].Length<32 || a[7].Length%32!=0 ||
               !Regex.IsMatch(a[9],@"^(-1|[0-9]{1,3})$") || int.Parse(a[9])>=a[5].Split('|').Length || Path.IsPathRooted(a[11]) || a[11].Contains("..") ||
               a[11].Contains(":") || (a[9]=="-1"?!LocalName.IsMatch(Path.GetFileName(copy)):
                !TicketName.IsMatch(Path.GetFileName(copy)) || Path.GetFileName(copy)!=Path.GetFileName(a[11])))
                throw new IOException("本席存档凭据无效");
            return a;
        }
        // Older builds could leave an unsealed, truncated .sav after a failed copy.
        // Only replace that prefix after the full staged file matches the expected hash.
        private static void PublishCopy386(string raw,string copy,string digest,string seal,string error){
            bool exists=File.Exists(copy);
            if(exists){
                if(!PlainPath(copy))throw new IOException(error);
                if(Digest(copy)==digest){FlushSave(copy);return;}
                if(new FileInfo(copy).Length>=new FileInfo(raw).Length)throw new IOException(error);
            }
            if(File.Exists(copy+seal))throw new IOException(error);
            var temp=Path.Combine(Path.GetDirectoryName(copy),Path.GetRandomFileName()+".partial");
            try{
                File.Copy(raw,temp,false);
                FlushSave(temp);
                if(Digest(temp)!=digest || File.Exists(copy+seal))throw new IOException(error);
                if(exists)File.Replace(temp,copy,null);
                else File.Move(temp,copy);
            }finally{
                try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        internal void CaptureTransfer(string raw,string digest,int peer,Guid tx,string kind,string[] snapshot=null){
            if(!TicketName.IsMatch(Path.GetFileName(raw)) || !PlainPath(raw))throw new IOException("交割存档位置无效");
            Directory.CreateDirectory(Transfers);
            if(!PlainPath(Transfers))throw new IOException("本席交割目录无效");
            string copy=Path.Combine(Transfers,Path.GetFileName(raw));
            PublishCopy386(raw,copy,digest,".point","交割备用档写入失败");
            Describe(copy,raw,digest,kind,peer,tx,snapshot);
            pendingCleanup=true;
        }
        // Read the published GTB2 block only. Never deserialize a second world or touch
        // KSerialization.Manager while the selected colony is running.
        internal byte[] ConfirmedBook(int peer,string expected){
            try{
                var h=HeadAt(LocalId,peer);
                if(h==null || h[0]!=expected || blocked || restoring)return null;
                var copy=Path.Combine(Transfers,Path.GetFileName(h[1]));
                var a=ReadPoint(copy,LocalId);
                if(!ProofContract390(a[2],peer,a[5].Split('|').Length) || a[3]!=Branch || a[4]!=Epoch.ToString("N") ||
                   a[9]!=peer.ToString() || a[6]!=h[3] || a[10]!=Guid.Parse(h[2]).ToString("N") ||
                   a[5].Split('|')[peer]!=expected || !LiveBranch(LocalId,a) ||
                   !PlainPath(copy) || new FileInfo(copy).Length>128*1024*1024 || !ValidCopy(copy,a))return null;
                string tail=Mark.FourHistory.Substring(Mark.FourHistory.Length-32);
                if(a[7].IndexOf(tail,StringComparison.Ordinal)%32!=0)return null;
                var raw=File.ReadAllBytes(copy);
                if(BitConverter.ToInt32(raw,12)==0)return FindBook(raw,raw.Length,expected);
                int attempts=0;
                for(int p=checked(16+BitConverter.ToInt32(raw,4));p<raw.Length-6 && attempts<32;p++){
                    if(raw[p]!=120 || (raw[p]*256+raw[p+1])%31!=0 || (raw[p+1]&32)!=0)continue;
                    attempts++;
                    try{
                        using(var chunk=new MemoryStream(raw,p+2,raw.Length-p-6,false))
                        using(var zip=new System.IO.Compression.DeflateStream(chunk,System.IO.Compression.CompressionMode.Decompress))
                        using(var plain=new MemoryStream()){
                            byte[] block=new byte[65536];int n;
                            while((n=zip.Read(block,0,block.Length))>0){
                                if(plain.Length+n>256*1024*1024)return null;
                                plain.Write(block,0,n);
                            }
                            var hit=FindBook(plain.GetBuffer(),(int)plain.Length,expected);
                            if(hit!=null)return hit;
                        }
                    }catch(InvalidDataException){continue;}catch(IOException){continue;}
                }
            }catch(Exception ex){Debug.LogWarning("[Galaxy ledger] "+ex.Message);}
            return null;
        }
        private static byte[] FindBook(byte[] raw,int end,string expected){
            for(int i=4;i<=end-36;i++){
                if(raw[i]!=71 || BitConverter.ToInt32(raw,i)!=0x32425447)continue;
                int len=BitConverter.ToInt32(raw,i-4);
                if(len<36 || len>end-i)continue;
                using(var sha=System.Security.Cryptography.SHA256.Create()){
                    if(BitConverter.ToString(sha.ComputeHash(raw,i,len)).Replace("-","")!=expected)continue;
                }
                byte[] result=new byte[len];Buffer.BlockCopy(raw,i,result,0,len);return result;
            }
            return null;
        }
        private static string[] HeadAt(string local,int i){
            string path=Path.Combine(FreightRoot,"Four",local+"-"+i+".head");
            if(!File.Exists(path))return null;
            if(!PlainPath(path))throw new IOException("交割记录路径异常");
            var a=File.ReadAllLines(path);
            if(a.Length!=4 || a[0].Length!=64 || a[3].Length!=64 || !Path.IsPathRooted(a[1]))throw new IOException("交割记录不完整");
            Guid.ParseExact(a[2],"D");return a;
        }
        private static bool LiveBranch(string local,string[] a){
            var guard=Path.Combine(Shelf("Groups",local),"current");
            if(!File.Exists(guard))return true;
            var state=File.ReadAllLines(guard);
            return state.Length==3 && state[0]=="A" && state[1]==a[3] && state[2]==a[4];
        }
        private static bool Current(string[] a){
            var stamps=a[5].Split('|');string local=a[1];int self=-1;
            for(int i=0;i<stamps.Length;i++){
                if(stamps[i].Length==32){
                    if(self!=-1 || FourColony(Guid.ParseExact(stamps[i],"N"),i).ToString("N")!=local)return false;
                    self=i;continue;
                }
                var h=HeadAt(local,i);
                if(h==null?stamps[i]!="":stamps[i]!=h[0])return false;
                if(a[9]==i.ToString() && (h==null || h[3]!=a[6] || Guid.Parse(h[2]).ToString("N")!=a[10] ||
                   Path.GetFileName(h[1])!=Path.GetFileName(a[11])))return false;
            }
            return self>=0 && a[9]!=self.ToString() && LiveBranch(local,a);
        }
        private static IEnumerable<string> Points(string local){
            foreach(string section in new[]{"History","Transit"}){
                string dir=Shelf(section,local);
                if(!Directory.Exists(dir) || !PlainPath(dir))continue;
                foreach(var file in Directory.GetFiles(dir,"*.sav.point").OrderByDescending(x=>x))
                    yield return file.Substring(0,file.Length-6);
            }
        }
        private static bool ValidCopy(string file,string[] a){
            return PlainPath(file) && Digest(file)==a[6] && CheckFile(Guid.ParseExact(a[1],"N"),file)!=null;
        }
        private static string RawFile(string[] a){return Path.GetFullPath(Path.Combine(Util.RootFolder(),a[11]));}
        private bool pendingCleanup=true;
        private float sweepAt;
        private readonly Queue<string> obsolete=new Queue<string>();
        private readonly HashSet<int> deferredCleanup117=new HashSet<int>();
        internal int reclaimed;
        private bool Stable {
            get{return CanRotate && !Frozen && !damaged && change==null && activeSave==null && retiring<0 &&
                Mark.PendingMine==null && Mark.FourPending.Count==0 && !Mark.PickupFrozen &&
                lanes.All(l=>l==null || l.TradeReady && l.IdleLane(false));}
        }
        private static bool ActivePath(string path){
            var name=SaveLoader.GetActiveSaveFilePath();
            return !string.IsNullOrEmpty(name) && string.Equals(Path.GetFullPath(name),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase);
        }
        // A history point covers the whole roster. A journal belongs to exactly
        // one pair. Never use another pair's availability as its receipt.
        private bool CleanupReady117(int peer){
            if(peer<0)return Stable;
            return peer<Size && peer!=me && Online(peer) && lanes[peer]!=null &&
                lanes[peer].TradeReady && lanes[peer].IdleLane(false) && !Mark.FourPending.ContainsKey(peer) &&
                (peer!=0 || Mark.PendingMine==null && !Mark.PickupFrozen);
        }
        private bool Ticket117(string file,string[] proof,int peer){
            var name=Path.GetFileName(file);
            var stamps=proof[5].Split('|');
            return name.StartsWith("Galaxy-Four-P"+(peer+1)+"-",StringComparison.Ordinal) &&
                proof[9]==peer.ToString() && stamps.Length>me && stamps[me]==Mark.FourId &&
                string.Equals(Path.GetFullPath(file),Path.GetFullPath(Path.Combine(Transfers,name)),StringComparison.OrdinalIgnoreCase) &&
                string.Equals(RawFile(proof),Path.GetFullPath(Path.Combine(Shelf("Journal",LocalId),name)),StringComparison.OrdinalIgnoreCase);
        }
        // The head must still point at a complete, recoverable *newer* commit
        // for this pair. An orphan made after the head is never a cleanup target.
        private bool CommittedAfter117(int peer,string file){
            var h=HeadAt(LocalId,peer);
            if(h==null || !TicketName.IsMatch(Path.GetFileName(h[1])) ||
               string.CompareOrdinal(Path.GetFileName(h[1]),Path.GetFileName(file))<=0 ||
               lanes[peer].SafeStamp()!=h[0])return false;
            var backup=Path.Combine(Transfers,Path.GetFileName(h[1]));
            var proof=ReadPoint(backup,LocalId);
            return Ticket117(backup,proof,peer) && proof[2]==Contract && proof[3]==Branch && proof[4]==Epoch.ToString("N") &&
                proof[5].Split('|')[peer]==h[0] && proof[6]==h[3] && proof[10]==Guid.Parse(h[2]).ToString("N") &&
                string.Equals(Path.GetFullPath(h[1]),RawFile(proof),StringComparison.OrdinalIgnoreCase) &&
                ValidCopy(backup,proof) && ValidCopy(RawFile(proof),proof);
        }
        // Recheck references when dequeuing. A different route can have pinned
        // the source of a parked write since collection, even across a roster change.
        private bool Pinned117(string file,string[] proof,int peer){
            string dir=Path.Combine(FreightRoot,"Four"),name=Path.GetFileName(file);
            string raw=RawFile(proof),backup=Path.GetFullPath(file);
            string prefix=LocalId+"-"+peer+".head.";
            foreach(string path in Directory.EnumerateFiles(dir,"*.head*")){
                string leaf=Path.GetFileName(path);
                if(peer>=0 && leaf.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) &&
                   leaf.EndsWith(".pending",StringComparison.OrdinalIgnoreCase))return true;
                bool ready=leaf.EndsWith(".pending.ready",StringComparison.OrdinalIgnoreCase);
                if(!ready && !leaf.EndsWith(".head",StringComparison.OrdinalIgnoreCase) &&
                   !leaf.EndsWith(".head.tmp",StringComparison.OrdinalIgnoreCase))continue;
                if(!PlainPath(path) || new FileInfo(path).Length>65536)return true;
                var rows=File.ReadAllLines(path);
                // Read pins even from incomplete records. A damaged unrelated
                // receipt need not validate before a healthy pair can clean up.
                if(rows.Any(row=>row.Equals(proof[6],StringComparison.OrdinalIgnoreCase)))return true;
                if(ready && leaf.StartsWith(LocalId+"-",StringComparison.OrdinalIgnoreCase) &&
                   rows.Length>6 && rows[6].Equals(name,StringComparison.OrdinalIgnoreCase))return true;
                if(rows.Length>1 && rows[1].EndsWith(name,StringComparison.OrdinalIgnoreCase) && Path.IsPathRooted(rows[1])){
                    string held=Path.GetFullPath(rows[1]);
                    if(held.Equals(raw,StringComparison.OrdinalIgnoreCase) || held.Equals(backup,StringComparison.OrdinalIgnoreCase))return true;
                }
            }
            return false;
        }
        // No name-only cleanup in the user's save_files folder. Only files written by
        // this seat, with a matching manifest and intact commits, can be retired.
        private void Collect(){
            var counts=new int[OpeningProtocol.SeatCapacity];int histories=0;
            var oldHistory=new List<string>();
            foreach(var file in Points(LocalId)){
                try{
                    var a=ReadPoint(file,LocalId);
                    if(a[2]!=Contract || a[3]!=Branch || a[4]!=Epoch.ToString("N"))continue;
                    int peer=int.Parse(a[9]);
                    if(peer<0){
                        if(histories>=8)oldHistory.Add(file);
                        else if(PlainPath(file) && PlainPath(file+".ok"))histories++;
                    }else if(peer<Size && peer!=me && Ticket117(file,a,peer)){
                        if(counts[peer]>=3){
                            if(CleanupReady117(peer))obsolete.Enqueue(file);
                            else deferredCleanup117.Add(peer);
                        }
                        else if(PlainPath(file) && PlainPath(RawFile(a)))counts[peer]++;
                    }
                }catch(IOException){continue;}
            }
            if(oldHistory.Count==0)return;
            if(!Stable){deferredCleanup117.Add(-1);return;}
            if(Watermarks()!=Vector())return;
            // Whole-roster history still requires every active ledger to validate.
            for(int i=0;i<Size;i++)if(i!=me){
                var h=HeadAt(LocalId,i);
                if(h==null || !TicketName.IsMatch(Path.GetFileName(h[1])))continue;
                var backup=Path.Combine(Transfers,Path.GetFileName(h[1]));
                var proof=ReadPoint(backup,LocalId);
                if(proof[6]!=h[3] || proof[9]!=i.ToString() || !ValidCopy(backup,proof) || !ValidCopy(RawFile(proof),proof))return;
            }
            foreach(var file in oldHistory)obsolete.Enqueue(file);
        }
        private void Retire(string file){
            if(!PlainPath(file))return;
            var a=ReadPoint(file,LocalId);
            if(a[2]!=Contract || a[3]!=Branch || a[4]!=Epoch.ToString("N") || !LiveBranch(LocalId,a) || ActivePath(file))return;
            string raw=RawFile(a);
            int peer=int.Parse(a[9]);
            if(!CleanupReady117(peer)){deferredCleanup117.Add(peer);return;}
            if(Pinned117(file,a,peer) || !ValidCopy(file,a))return;
            if(a[9]=="-1"){
                if(Watermarks()!=Vector() || !PlainPath(file+".ok"))return;
                var seal=File.ReadAllLines(file+".ok");
                if(seal.Length!=5 || seal[1]!=a[6] || seal[0]!=a[5])return;
                if(PlainPath(file+".match"))File.Delete(file+".match");
                File.Delete(file+".ok");
            }else{
                if(!Ticket117(file,a,peer) || ActivePath(raw) || !CommittedAfter117(peer,file) || !ValidCopy(raw,a))return;
                DeleteManaged(raw);
            }
            DeleteManaged(file);File.Delete(file+".point");reclaimed++;
        }
        private static void DeleteManaged(string file){
            var image=Path.ChangeExtension(file,".png");
            bool preview=PlainPath(image) && Math.Abs((File.GetLastWriteTimeUtc(image)-File.GetLastWriteTimeUtc(file)).TotalMinutes)<2;
            File.Delete(file);
            if(preview)File.Delete(image);
        }
        internal void ServiceStorage(){
            if(Time.realtimeSinceStartup<sweepAt || (!pendingCleanup && obsolete.Count==0 && deferredCleanup117.Count==0))return;
            sweepAt=Time.realtimeSinceStartup+.5f;
            if(Frozen || damaged || LocalUnsafe370 || change!=null || activeSave!=null || committing!=null || retiring>=0)return;
            try{
                if(!pendingCleanup && obsolete.Count==0 && !deferredCleanup117.Any(CleanupReady117))return;
                if(pendingCleanup || obsolete.Count==0){
                    obsolete.Clear();deferredCleanup117.Clear();
                    pendingCleanup=false;Collect();
                    if(obsolete.Count==0){sweepAt=Time.realtimeSinceStartup+5;return;}
                }
                Retire(obsolete.Dequeue());
            }catch(Exception e){Debug.LogWarning("[Galaxy Capture] retention skipped "+e.Message);}
        }
        internal string Space(){
            long bytes=0;int[] counts=new int[4];int k=0;
            foreach(string section in new[]{"History","Transit","Groups","Journal"}){
                string dir=Shelf(section,LocalId);
                if(PlainPath(dir))foreach(var name in Directory.GetFiles(dir,"*.sav")){
                    if(!PlainPath(name))continue;
                    bytes+=new FileInfo(name).Length;counts[k]++;
                }
                k++;
            }
            return "本席 "+(bytes/1048576d).ToString("0.0")+" MiB   ·   本地 "+counts[0]+"   交割 "+counts[1]+"   共同 "+counts[2]+"   已清理 "+reclaimed;
        }
        internal List<string> LocalCandidates(bool repair){
            var recent=new List<string>();
            string vector=repair?null:Watermarks();
            foreach(string file in Points(LocalId).OrderByDescending(File.GetLastWriteTimeUtc)){
                try{
                    var a=ReadPoint(file,LocalId);
                    if(!LocalHistory390(a) || !LiveBranch(LocalId,a))continue;
                    // Independent saves may precede a delivery. Never relax transit or recovery proofs.
                    if((repair || a[9]!="-1") && (!Current(a) || (!repair && a[5]!=vector)))continue;
                    if(a[9]=="-1" && !PlainPath(file+".ok"))continue;
                    if(PlainPath(file) && (!repair || ValidCopy(file,a)))recent.Add(file);
                    else if(a[9]!="-1" && ValidCopy(RawFile(a),a))recent.Add(RawFile(a));
                }catch(Exception){continue;}
            }
            return recent.OrderByDescending(x=>File.GetLastWriteTimeUtc(x)).ToList();
        }
        internal bool VerifyLocal(string path){
            if(!PlainPath(path))return false;
            if(TicketName.IsMatch(Path.GetFileName(path))){
                var info=ReadPoint(Path.Combine(Transfers,Path.GetFileName(path)),LocalId);
                return info[2]==Contract && Current(info) && ValidCopy(path,info);
            }
            if(!PlainPath(path+".ok"))return false;
            var seal=File.ReadAllLines(path+".ok");
            if(seal.Length<3 || seal.Length>5)return false;
            if(!File.Exists(path+".point"))return Digest(path)==seal[1] && CheckFile(Guid.ParseExact(LocalId,"N"),path)!=null;
            var a=ReadPoint(path,LocalId);
            return a[9]=="-1" && LocalHistory390(a) && seal[1]==a[6] && LiveBranch(LocalId,a) && ValidCopy(path,a);
        }
        internal string Present(string file){
            string stamp=File.GetLastWriteTime(file).ToString("MM-dd HH:mm:ss");
            if(TicketName.IsMatch(Path.GetFileName(file))){
                var a=ReadPoint(Path.Combine(Transfers,Path.GetFileName(file)),LocalId);
                return stamp+"   "+a[8]+" · "+Player(int.Parse(a[9]),8)+"   "+a[10].Substring(0,8);
            }
            var seal=File.ReadAllLines(file+".ok");
            string kind=File.Exists(file+".point")?ReadPoint(file,LocalId)[8]:"本机";
            if(seal[2]==Path.GetFileName(file))return stamp+"   "+LocaleGT.T(kind)+"   "+Player(me,10);
            string title=Path.GetFileNameWithoutExtension(seal[2]);
            return stamp+"   "+LocaleGT.T(kind)+"   "+(title.Length>14?title.Substring(0,12)+"…":title);
        }
        internal bool AllPresent {get{return Enumerable.Range(0,Size).All(Online);}}
        internal bool LocalBlocked {get{return blocked && !restoring && !recovering && !waitingMatch && !damaged;}}
    }
 }
}
