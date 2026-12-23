using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Only advance an older, recognised ancestor along its own seat's lineage.
    // No ledger is rewritten here. BindLane checks the loaded books a second time.
    [HarmonyPatch(typeof(LoadScreen),"DoLoad",new Type[]{typeof(string)})]
    private static class LatestLocalPoint {
        internal static string notice;
        private static void Prefix(ref string __0){
            if(string.IsNullOrEmpty(__0) || loadingFour || (FourActive && !MenuRoom))return;
            notice=null;
            try{
                SaveGame.Header h;
                var id=SaveLoader.LoadHeader(__0,out h).colonyGuid;
                if(h.buildVersion!=WorldProtocol.Build || id==Guid.Empty)return;
                var staged=FourSession.PendingArchive(id,__0);
                if(staged!=null){
                    Debug.Log("[Galaxy Capture] staged ownership "+Path.GetFileName(staged));
                    __0=staged;return;
                }
                var next=FourSession.Advance(id,__0);
                if(next==null)return;
                Debug.Log("[Galaxy Capture] local resume "+Path.GetFileName(__0)+" -> "+Path.GetFileName(next));
                notice="已恢复本席最新交割进度，其他玩家无需回档";__0=next;
            }catch(Exception e){Debug.LogWarning("[Galaxy Capture] no automatic selection "+e.Message);}
        }
    }
    private sealed partial class FourSession {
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
               !((a[4]=="星球改派前" && b[4]=="星球改派后") || (a[4]=="火箭改派前" && b[4]=="火箭改派后")) ||
               a[3]!=Digest(input) || b[3]!=Digest(next) || CheckFile(id,next)==null)return null;
            return next;
        }
        private static readonly Regex TicketName=new Regex(@"^Galaxy-Four-P[1-4]-\d{8}-\d{9}-[0-9a-f]{8}\.sav$");
        private static readonly Regex LocalName=new Regex(@"^\d{8}-\d{9}-[0-9a-f]{8}\.sav$");
        private static string Shelf(string section,string local){return Path.Combine(FreightRoot,"Four",section,local);}
        private string Transfers {get{return Shelf("Transit",LocalId);}}
        private string Contract {get{return Token("","本席续传");}}
        private string Vector(){
            return string.Join("|",Enumerable.Range(0,4).Select(i=>{
                byte[] data;
                return i==me?Mark.FourId:Mark.FourBooks.TryGetValue(i,out data)?
                    BitConverter.ToString(PairRoom.OwnerHash(data)).Replace("-",""):"";
            }).ToArray());
        }
        // Stored separately from the vanilla file. Keys 0..11 are common to ordinary and
        // transaction points. Keep only a bounded suffix, never infer lineage from time.
        private void Describe(string copy,string original,string digest,string kind,int peer,Guid tx){
            var line=Mark.FourHistory;
            if(line.Length<32 || line.Length%32!=0)throw new IOException("存档谱系异常");
            var raw=Path.GetFullPath(original);
            var root=Path.GetFullPath(Util.RootFolder()).TrimEnd('\\','/')+Path.DirectorySeparatorChar;
            var rows=new[]{"GT37",LocalId,Contract,Branch,Epoch.ToString("N"),Vector(),digest,
                line.Substring(Math.Max(0,line.Length-4096)),kind,peer.ToString(),tx.ToString("N"),
                raw.StartsWith(root,StringComparison.OrdinalIgnoreCase)?raw.Substring(root.Length):Path.GetFileName(raw),""};
            rows[12]=Seal(rows);Atomic(copy+".point",rows);
        }
        private static string[] ReadPoint(string copy,string local){
            var file=copy+".point";
            if(!PlainPath(file) || new FileInfo(file).Length>16384)throw new IOException("缺少本席存档凭据");
            var a=File.ReadAllLines(file);
            if(a.Length!=13 || a[0]!="GT37" || a[1]!=local || a[12]!=Seal(a) ||
               a[5].Split('|').Length!=4 || a[6].Length!=64 || a[7].Length<32 || a[7].Length%32!=0 ||
               !Regex.IsMatch(a[9],@"^(-1|[0-3])$") || Path.IsPathRooted(a[11]) || a[11].Contains("..") ||
               a[11].Contains(":") || (a[9]=="-1"?!LocalName.IsMatch(Path.GetFileName(copy)):
                !TicketName.IsMatch(Path.GetFileName(copy)) || Path.GetFileName(copy)!=Path.GetFileName(a[11])))
                throw new IOException("本席存档凭据无效");
            return a;
        }
        internal void CaptureTransfer(string raw,string digest,int peer,Guid tx,string kind){
            if(!TicketName.IsMatch(Path.GetFileName(raw)) || !PlainPath(raw))throw new IOException("交割存档位置无效");
            Directory.CreateDirectory(Transfers);
            if(!PlainPath(Transfers))throw new IOException("本席交割目录无效");
            string copy=Path.Combine(Transfers,Path.GetFileName(raw));
            File.Copy(raw,copy,false);FlushSave(copy);
            if(Digest(copy)!=digest)throw new IOException("交割备用档写入失败");
            Describe(copy,raw,digest,kind,peer,tx);
            pendingCleanup=true;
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
            for(int i=0;i<4;i++){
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
        private static bool Descends(string old,string line){
            var last=old.Substring(old.Length-32);
            int at=line.IndexOf(last,StringComparison.Ordinal);
            return at>=0 && at%32==0 && at+32<line.Length;
        }
        private static string RawFile(string[] a){return Path.GetFullPath(Path.Combine(Util.RootFolder(),a[11]));}
        // If a point was copied to another path its digest, not its name, identifies it.
        internal static string Advance(Guid id,string input){
            string local=id.ToString("N");
            if(!Directory.Exists(Shelf("Transit",local)))return null;
            string digest=Digest(input);
            var rows=new Dictionary<string,string[]>();
            string[] src=null;
            foreach(var file in Points(local)){
                try{
                    var a=ReadPoint(file,local);
                    rows.Add(file,a);
                    if(a[6]==digest)src=a;
                }catch(IOException){continue;}
            }
            if(src==null || !LiveBranch(local,src) || Current(src))return null;
            string chosen=null;string[] prior=src;
            foreach(var row in rows){
                var a=row.Value;
                if(a[2]!=src[2] || a[3]!=src[3] || a[4]!=src[4] || !Current(a) || !Descends(src[7],a[7]))continue;
                if(chosen!=null && Descends(a[7],prior[7]))continue;
                if(chosen!=null && !Descends(prior[7],a[7]) && a[6]!=prior[6])return null;
                string path=row.Key;
                if(!ValidCopy(path,a)){
                    if(a[9]=="-1" || !ValidCopy(RawFile(a),a))continue;
                    path=RawFile(a);
                }
                prior=a;chosen=path;
            }
            return chosen;
        }

        private bool pendingCleanup=true;
        private float sweepAt;
        private readonly Queue<string> obsolete=new Queue<string>();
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
        // No name-only cleanup in the user's save_files folder. Only files written by
        // this seat, with a matching manifest and intact commits, can be retired.
        private void Collect(){
            var counts=new int[4];int histories=0;
            var retiringFiles=new List<string>();
            foreach(var file in Points(LocalId)){
                try{
                    var a=ReadPoint(file,LocalId);
                    if(a[2]!=Contract || a[3]!=Branch || a[4]!=Epoch.ToString("N"))continue;
                    int peer=int.Parse(a[9]);
                    if(peer<0){
                        if(histories>=8)retiringFiles.Add(file);
                        else if(PlainPath(file) && PlainPath(file+".ok"))histories++;
                    }else if(peer<Size && peer!=me){
                        if(counts[peer]>=3)retiringFiles.Add(file);
                        else if(PlainPath(file) && PlainPath(RawFile(a)))counts[peer]++;
                    }
                }catch(IOException){continue;}
            }
            if(retiringFiles.Count==0)return;
            // A checksum failure on an active transaction freezes retirement, even
            // when the in-memory book is sound. Never purge the last good copy.
            for(int i=0;i<Size;i++)if(i!=me){
                var h=HeadAt(LocalId,i);
                if(h==null || !TicketName.IsMatch(Path.GetFileName(h[1])))continue;
                var backup=Path.Combine(Transfers,Path.GetFileName(h[1]));
                var proof=ReadPoint(backup,LocalId);
                if(proof[6]!=h[3] || proof[9]!=i.ToString() || !ValidCopy(backup,proof) || !ValidCopy(RawFile(proof),proof))return;
            }
            foreach(var file in retiringFiles)obsolete.Enqueue(file);
        }
        private void Retire(string file){
            if(!PlainPath(file))return;
            var a=ReadPoint(file,LocalId);
            if(a[2]!=Contract || a[3]!=Branch || a[4]!=Epoch.ToString("N") || !LiveBranch(LocalId,a) || ActivePath(file))return;
            string raw=RawFile(a);
            for(int i=0;i<Size;i++)if(i!=me){
                var h=HeadAt(LocalId,i);
                if(h==null)continue;
                if(h[3]==a[6] || string.Equals(Path.GetFullPath(h[1]),raw,StringComparison.OrdinalIgnoreCase))return;
            }
            if(!ValidCopy(file,a))return;
            if(a[9]=="-1"){
                if(!PlainPath(file+".ok"))return;
                var seal=File.ReadAllLines(file+".ok");
                if(seal.Length!=5 || seal[1]!=a[6] || seal[0]!=a[5])return;
                if(PlainPath(file+".match"))File.Delete(file+".match");
                File.Delete(file+".ok");
            }else{
                if(!string.Equals(Path.GetDirectoryName(raw),Path.GetFullPath(Shelf("Journal",LocalId)),StringComparison.OrdinalIgnoreCase) ||
                   ActivePath(raw) || !ValidCopy(raw,a))return;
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
            if(Time.realtimeSinceStartup<sweepAt || (!pendingCleanup && obsolete.Count==0))return;
            sweepAt=Time.realtimeSinceStartup+.5f;
            if(!Stable)return;
            try{
                if(Watermarks()!=Vector())return;
                if(pendingCleanup || obsolete.Count==0){
                    obsolete.Clear();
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
                if(recent.Count>=5)break;
                try{
                    var a=ReadPoint(file,LocalId);
                    if(a[2]!=Contract || !Current(a) || (!repair && a[5]!=vector))continue;
                    if(a[9]=="-1" && !PlainPath(file+".ok"))continue;
                    if(ValidCopy(file,a))recent.Add(file);
                    else if(a[9]!="-1" && ValidCopy(RawFile(a),a))recent.Add(RawFile(a));
                }catch(Exception){continue;}
            }
            return recent.OrderByDescending(x=>File.GetLastWriteTimeUtc(x)).ToList();
        }
        internal string Present(string file){
            string stamp=File.GetLastWriteTime(file).ToString("MM-dd HH:mm:ss");
            if(TicketName.IsMatch(Path.GetFileName(file))){
                var a=ReadPoint(Path.Combine(Transfers,Path.GetFileName(file)),LocalId);
                return stamp+"   "+a[8]+" · "+Player(int.Parse(a[9]),8)+"   "+a[10].Substring(0,8);
            }
            var seal=File.ReadAllLines(file+".ok");
            string kind=File.Exists(file+".point")?ReadPoint(file,LocalId)[8]:"本机";
            if(seal[2]==Path.GetFileName(file))return stamp+"   "+kind+" · 本席   "+seal[2].Substring(19,8);
            string title=Path.GetFileNameWithoutExtension(seal[2]);
            return stamp+"   "+kind+"   "+(title.Length>14?title.Substring(0,12)+"…":title);
        }
        internal bool AllPresent {get{return Enumerable.Range(0,Size).All(Online);}}
        internal bool LocalBlocked {get{return blocked && !restoring && !recovering && !waitingMatch && !damaged;}}
    }
 }
}
