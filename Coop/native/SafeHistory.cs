using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private const int Generations=10;
        // Protect the vanilla rolling slots as well as their history copies.
        // Change the result only inside this Save call, never the user's setting.
        [HarmonyLib.HarmonyPatch(typeof(SaveLoader),"Save",typeof(string),typeof(bool),typeof(bool))]
        private static class HoldOfflineAutosaves
        {
            private static bool Keep(bool original){
                return original || (FourSave && (four==null || !four.CanRotate)) || (IsLocalPair && (pair==null || !pair.MayTrimHistory()));
            }
            private static IEnumerable<HarmonyLib.CodeInstruction> Transpiler(IEnumerable<HarmonyLib.CodeInstruction> code){
                int hits=0;
                foreach(var op in code){
                    yield return op;
                    var method=op.operand as System.Reflection.MethodInfo;
                    if(method==null || method.Name!="get_keepAllAutosaves" ||
                        method.DeclaringType.FullName!="Klei.GenericGameSettings" || method.ReturnType!=typeof(bool))continue;
                    hits++;
                    yield return new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Call,
                        HarmonyLib.AccessTools.Method(typeof(HoldOfflineAutosaves),"Keep"));
                }
                if(hits!=1)throw new InvalidOperationException("无法确认当前版本的自动存档轮换入口");
            }
        }
        private static string HistoryRoot {get{return Path.Combine(FreightRoot,"SafeHistory");}}
        private sealed class SafeFile
        {
            internal Guid Room,Local,Peer,Branch,Transfer,Id;
            internal string Stamp,Hash,Key,Name,Folder,Origin;
            internal bool Host,Pinned;
            internal int Cycle;
            internal long Ticks;
            internal string FileName{get{return Path.Combine(Folder,Name);}}
            internal string When{get{return new System.DateTime(Ticks,DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm:ss.fff");}}
            internal string Journal{get{return BranchJournal(Local,Branch);}}
            internal string Root{get{return HistoryFolder(Room,Local,Branch);}}
            internal string Title{get{return When+"   ·   周期 "+Cycle+"   ·   "+Origin;}}
            private static readonly Dictionary<Guid,string> verified=new Dictionary<Guid,string>();
            internal void VerifyCached(){
                var fi=new FileInfo(FileName);
                string token=Hash+":"+fi.Length+":"+fi.LastWriteTimeUtc.Ticks,prior;
                if(verified.TryGetValue(Id,out prior) && prior==token)return;
                Verify();
                if(verified.Count>128)verified.Clear();
                verified[Id]=token;
            }
            internal void Verify(){
                if(!PlainPath(FileName) || CheckFile(Local,FileName)==null || Digest(FileName)!=Hash)
                    throw new IOException("安全档损坏，请选择其他记录");
            }
            internal void Write(){
                var rec=Path.Combine(Folder,"history.txt");
                AtomicRecord(rec,"GTH1",Room.ToString(),Local.ToString(),Peer.ToString(),Branch.ToString(),Transfer.ToString(),
                    Id.ToString(),Host?"H":"G",Stamp,Hash,Key,Name,Origin,Cycle.ToString(),Ticks.ToString(),Pinned?"1":"0");
                AtomicRecord(Path.Combine(Folder,"ready.sha256"),Digest(rec));
            }
            internal static SafeFile Read(string folder){
                var rec=Path.Combine(folder,"history.txt");
                var seal=Path.Combine(folder,"ready.sha256");
                if(!PlainPath(folder) || !PlainPath(rec) || !PlainPath(seal) || new FileInfo(rec).Length>4096 ||
                    new FileInfo(seal).Length>80 || File.ReadAllText(seal).Trim()!=Digest(rec))throw new IOException("安全档清单校验失败");
                var a=File.ReadAllLines(rec);
                if(a.Length!=16 || a[0]!="GTH1")throw new IOException("无法识别的安全档");
                var f=new SafeFile{Folder=folder,Room=Guid.Parse(a[1]),Local=Guid.Parse(a[2]),Peer=Guid.Parse(a[3]),Branch=Guid.Parse(a[4]),
                    Transfer=Guid.Parse(a[5]),Id=Guid.Parse(a[6]),Host=a[7]=="H",Stamp=a[8],Hash=a[9],Key=a[10],
                    Name=a[11],Origin=a[12],Cycle=int.Parse(a[13]),Ticks=long.Parse(a[14]),Pinned=a[15]=="1"};
                var bytes=f.Local.ToByteArray();bytes[0]^=(byte)(f.Host?1:2);
                if(new Guid(bytes)!=f.Room || f.Local==Guid.Empty || f.Room==Guid.Empty)throw new IOException("安全档房间不符");
                bytes[0]^=(byte)(f.Host?2:1);
                if(new Guid(bytes)!=f.Peer || f.Id==Guid.Empty || f.Name!=Path.GetFileName(f.Name) ||
                    f.Name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || !f.Name.EndsWith(".sav",StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(Path.GetFullPath(folder),Path.GetFullPath(Path.Combine(f.Root,Short(f.Id))),StringComparison.OrdinalIgnoreCase) ||
                    !Regex.IsMatch(f.Hash,"^[A-F0-9]{64}$") || (f.Stamp!="" && !Regex.IsMatch(f.Stamp,"^[A-F0-9]{64}$")) ||
                    !Regex.IsMatch(f.Key,"^[A-F0-9]{64}$") || f.Ticks<1 || f.Ticks>System.DateTime.MaxValue.Ticks)
                    throw new IOException("安全档来源或文件名不匹配");
                return f;
            }
        }
        private static string HistoryFolder(Guid room,Guid local,Guid branch){
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                var key=sha.ComputeHash(room.ToByteArray().Concat(local.ToByteArray()).Concat(branch.ToByteArray()).ToArray());
                return Path.Combine(HistoryRoot,BitConverter.ToString(key,0,10).Replace("-",""));
            }
        }
        private static List<SafeFile> ListHistory(string root){
            var list=new List<SafeFile>();
            if(!Directory.Exists(root) || !PlainPath(root))return list;
            foreach(var folder in Directory.GetDirectories(root)){
                try{list.Add(SafeFile.Read(folder));}catch(Exception){continue;}
            }
            return list.OrderByDescending(f=>f.Ticks).ToList();
        }
        private static List<SafeFile> LocalHistory(PairBinding b){
            var branch=CurrentBranch();
            return ListHistory(HistoryFolder(b.Binding,b.Local,branch)).Where(f=>f.Room==b.Binding && f.Local==b.Local && f.Branch==branch).ToList();
        }
        // Only directories created by this feature, with a sealed manifest and exactly
        // three known files, are eligible. Leave native saves, damaged and foreign files alone.
        private sealed partial class PairRoom{
            internal bool MayTrimHistory(){
                return sessionReady && peerSafety!=null && freightReady && delivered && fault==null && !Matching &&
                    Dispute<0 && !ownershipDirty && move==null && !pendingSafety && !Moving &&
                    Time.realtimeSinceStartup-lastContact<5 && replica!=null && (replica.OfflineClaims==null || replica.OfflineClaims.Length==0)
                    && replica.PendingMine==null && replica.HeldPickup==null && committing==null;
            }
        }
        private static void TrimHistory(SafeFile last){
            // The original game's rolling save slots may rotate. Their immutable
            // history copies must survive every offline save and incomplete handshake.
            if(pair==null || !pair.MayTrimHistory())return;
            var rows=ListHistory(last.Root);
            var keep=new HashSet<Guid>(rows.Take(Generations).Select(f=>f.Id)){last.Id};
            var marker=SkyMarker();
            if(marker!=null && marker.ColonyBackups!=null)
                foreach(var key in marker.ColonyBackups.Values){
                    Guid id;if(Guid.TryParse(key,out id))keep.Add(id);
                }
            var frontier=rows.FirstOrDefault(f=>f.Origin=="交割" || f.Origin=="导入");
            if(frontier!=null)keep.Add(frontier.Id);
            // The latest committed checkpoint carries the complete outstanding transaction,
            // including the replay UUID. Keep its independent replica even after ten autosaves.
            var pending=rows.FirstOrDefault(f=>f.Pinned && f.Stamp==last.Stamp);
            if(pending!=null)keep.Add(pending.Id);
            foreach(var f in rows){
                if(keep.Contains(f.Id))continue;
                try{
                    var image=Path.ChangeExtension(f.FileName,".png");
                    if(Directory.GetFileSystemEntries(f.Folder).Length!=(File.Exists(image)?4:3) || !PlainPath(f.FileName) ||
                       string.Equals(f.FileName,SaveLoader.GetActiveSaveFilePath(),StringComparison.OrdinalIgnoreCase))continue;
                    string active;
                    PairRoom.ReadJournal(f.Journal,out active);
                    if(string.Equals(active,f.FileName,StringComparison.OrdinalIgnoreCase))continue;
                    File.Delete(f.FileName);
                    if(PlainPath(image))File.Delete(image);
                    File.Delete(Path.Combine(f.Folder,"ready.sha256"));
                    File.Delete(Path.Combine(f.Folder,"history.txt"));
                    Directory.Delete(f.Folder,false);
                }catch(Exception e){Debug.LogWarning("[Galaxy History] retention "+e.Message);}
            }
        }
        private static SafeFile StoreHistory(PairBinding b,string source,string stamp,Guid transfer,string origin,string hash,Guid inPlace=default(Guid)){
            var marker=SkyMarker();
            if(marker==null || b.Local!=SaveLoader.Instance.GameInfo.colonyGuid || PairRoom.ComputeStamp(marker)!=stamp)
                throw new IOException("存档与交割记录不匹配");
            CheckFile(b.Local,source);
            bool pinned;
            string key=PairRoom.HistoryKey(marker,b.Host,out pinned);
            var f=new SafeFile{Room=b.Binding,Local=b.Local,Peer=b.Peer,Branch=CurrentBranch(),Host=b.Host,Transfer=transfer,
                Id=inPlace==Guid.Empty?Guid.NewGuid():inPlace,Name=Path.GetFileName(source),Origin=origin,Hash=hash,Stamp=stamp,Key=key,Pinned=pinned,
                Cycle=1+(int)GameClock.Instance.GetTimeInCycles(),Ticks=origin=="导入"?File.GetLastWriteTimeUtc(source).Ticks:System.DateTime.UtcNow.Ticks};
            f.Folder=Path.Combine(f.Root,Short(f.Id));
            if(inPlace==Guid.Empty && Directory.Exists(f.Folder))throw new IOException("历史编号冲突，请重新保存");
            Directory.CreateDirectory(f.Folder);
            if(!PlainPath(f.Folder))throw new IOException("安全档目录无效");
            if(inPlace==Guid.Empty)File.Copy(source,f.FileName,false);
            FlushSave(f.FileName);f.Verify();f.Write();
            historyRefresh=0;
            TrimHistory(f);
            return f;
        }
        private static void RememberSave(string file,string origin){
            if(string.IsNullOrEmpty(file) || !File.Exists(file) || !IsLocalPair || starting!=null || historyLoading!=null ||
               committing!=null || SaveLocked() || File.Exists(pairPath) || loadError!=null)return;
            try{
                var b=RecoverBinding();
                string path,journal=JournalFile(b.Local);
                var stamp=PairRoom.ReadJournal(journal,out path);
                if(PairRoom.ComputeStamp(SkyMarker())!=stamp)return;
                var id=path==null?Guid.Empty:Guid.Parse(File.ReadAllLines(journal)[2]);
                StoreHistory(b,file,stamp,id,origin,Digest(file));
            }catch(Exception e){HistoryWarning(e);}
        }
        private static void HistoryWarning(Exception e){
            vaultNote="安全档副本未完成，请检查磁盘。"+e.GetBaseException().Message;
            Debug.LogWarning("[Galaxy History] "+e);Show(vaultNote);
        }
        private static void ProtectHead(PairBinding b,string file,string stamp,string journal){
            if(file==null || stamp=="")return;
            var lines=File.ReadAllLines(journal);
            if(lines.Length!=4)return; // No independent digest for pre-0.2.73 files
            if(LocalHistory(b).Any(f=>f.Hash==lines[3] && f.Stamp==stamp && File.Exists(f.FileName)))return;
            StoreHistory(b,file,stamp,Guid.Parse(lines[2]),"导入",lines[3]);
        }
        private sealed partial class PairRoom
        {
            // Compare the same ordered host/guest directions on both machines. Local time,
            // world simulation and personal research are deliberately absent.
            internal static string HistoryKey(SubscribedPlanet r,bool host,out bool pinned){
                var cargo=r.Freight==null?new Ledger():Ledger.Read(r.Freight);
                var events=r.Sky==null?new Ledger():Ledger.Read(r.Sky);
                var mine=Batch.Read(r.Mining,host);
                pinned=r.OutgoingTech!=null || r.ReturnTech!=null || mine.State==Requested ||
                    (cargo.Sent!=0 && r.ClosedTransfer!=cargo.Id.ToString() && cargo.Cargo.Length!=0) ||
                    (r.SkyPending!=null && r.SkyPending.Length>0);
                using(var ms=new MemoryStream())
                using(var w=new BinaryWriter(ms)){
                    w.Write(r.Authority??"");
                    foreach(var ids in new[]{r.Flipped,host?r.Claims:r.PeerClaims,host?r.Grants:r.Claims}){
                        var sorted=(ids??new int[0]).OrderBy(n=>n).ToArray();
                        w.Write(sorted.Length);foreach(var id in sorted)w.Write(id);
                    }
                    foreach(var l in new[]{cargo,events}){
                        w.Write(host?l.Sent:l.Received);w.Write((host?l.Id:l.Receipt).ToByteArray());
                        w.Write(host?l.Received:l.Sent);w.Write((host?l.Receipt:l.Id).ToByteArray());
                    }
                    var sent=cargo.Cargo.Length==0 || IsTicket(cargo.Cargo) || IsDock(cargo.Cargo)
                        ?new byte[0]:HashPlanet(cargo.Cargo);
                    var received=cargo.ReceiptHash??new byte[0];
                    foreach(var proof in host?new[]{sent,received}:new[]{received,sent}){
                        w.Write(proof.Length);w.Write(proof);
                    }
                    w.Write(mine.Number);w.Write(mine.Id.ToByteArray());w.Write(mine.Digest??new byte[0]);
                    w.Write(r.OutgoingTech!=null || r.ReturnTech!=null? (host?1:2):0);
                    return Stamp(ms.ToArray());
                }
            }
        }
    }
}
