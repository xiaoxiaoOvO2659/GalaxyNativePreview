using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static bool FourRescuing {get{return four!=null && four.recovering;}}
    internal static void FourRescuePanel(){if(four!=null)four.RecoveryPanel();}
    internal static string GroupNotice {get{return four!=null && four.saveUntil>Time.realtimeSinceStartup?four.SaveNotice:null;}}
    internal static bool AskingGroup {get{return four!=null && four.askAt>0;}}
    internal static void FourGroup(bool save){
        if(four==null || !FourActive || !FourHost)throw new IOException("请房主先建立多人房间");
        if(four.WriteInterrupted)throw new IOException("写入中断，请重新读取安全档");
        if(save)four.RequestGroupSave();else four.Match();
    }
    private sealed partial class FourSession {
        // Only opaque round IDs and shared identity hashes leave this computer.
        private string LocalId {get{return FourColony(room,me).ToString("N");}}
        private string Groups {get{return Path.Combine(FreightRoot,"Four","Groups",LocalId);}}
        private string Guard {get{return Path.Combine(Groups,"current");}}
        private string Branch {get{return string.IsNullOrEmpty(Mark.FourGeneration)?Guid.Empty.ToString("N"):Guid.ParseExact(Mark.FourGeneration,"N").ToString("N");}}
        private string Journal(int i){return Path.Combine(FreightRoot,"Four",LocalId+"-"+i+".head");}
        internal static void Atomic(string path,params string[] lines){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
            try{
                File.WriteAllLines(tmp,lines);
                using(var stream=File.Open(tmp,FileMode.Open,FileAccess.Write,FileShare.None))stream.Flush(true);
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }catch{
                try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
                throw;
            }
        }
        private static string Sum(string value){
            return BitConverter.ToString(PairRoom.OwnerHash(System.Text.Encoding.UTF8.GetBytes(value))).Replace("-","");
        }
        private string Identity {get{return room.ToString("N")+"|"+(Mark.OriginalMask130==0?packs:Mark.OriginalMask130)+"|"+string.Join(",",Mark.FourHomes.Select(x=>x.ToString()).ToArray());}}
        private string Token(string id,string kind){
            var owners=string.Join(";",Enumerable.Range(0,Size).Select(i=>string.Join(",",Published(Mark,i).OrderBy(x=>x).Select(x=>x.ToString()).ToArray())).ToArray());
            return id+Sum(Identity+"|"+kind+"|"+Epoch.ToString("N")+"|"+Branch+"|"+owners);
        }
        private static string Seal(string[] lines){return Sum(string.Join("\n",lines.Take(lines.Length-1).ToArray()));}
        private string[] Inspect(string id){
            Guid.ParseExact(id,"N");
            var path=Path.Combine(Groups,id+".sav");
            var info=File.ReadAllLines(path+".ok");
            if(info.Length!=10 || info[0]!=Identity || info[1]!=LocalId || info[2].Length!=96 || !info[2].StartsWith(id,StringComparison.Ordinal) ||
               info[9]!=Seal(info) || !File.Exists(path) || info[3]!=Digest(path))throw new IOException("共同安全档不完整 "+id.Substring(0,8));
            return info;
        }
        private void Archive(Guid group,string kind,string source){
            string id=group.ToString("N"),path=Path.Combine(Groups,id+".sav");
            Directory.CreateDirectory(Groups);
            bool subset=change!=null && change.Members!=(System.Numerics.BigInteger.One<<Size)-1;
            if(subset && (kind=="共同存档" || kind=="星球改派后" || kind=="星球改派前" || kind=="火箭改派前" || kind=="火箭改派后"))kind+="@"+change.Members;
            var receipts=lanes.Select((l,i)=>l==null?"":subset && (change.Members&(System.Numerics.BigInteger.One<<i))==0?l.SnapshotStamp():l.SafeStamp()).ToArray();
            File.Copy(source,path,false);FlushSave(path);
            var info=new[]{Identity,LocalId,Token(id,kind),Digest(path),kind,Epoch.ToString("N"),Branch,
                string.Join("|",receipts),Mark.FourHistory.Substring(Mark.FourHistory.Length-32),""};
            info[9]=Seal(info);
            Atomic(path+".ok",info);
            Debug.Log("[Galaxy Four] group "+kind+" "+id+" P"+(me+1));
        }
        private IEnumerable<string> Seals(){
            return Directory.Exists(Groups)?Directory.GetFiles(Groups,"*.sav.ok").Where(x=>Path.GetFileName(x).Length==39)
                .OrderByDescending(File.GetLastWriteTimeUtc).ThenBy(x=>x):Enumerable.Empty<string>();
        }
        private void TrimGroups(){
            try{
                if(File.Exists(Guard) && File.ReadAllLines(Guard).FirstOrDefault()!="A")return;
                var keep=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for(int i=0;i<Size;i++)if(i!=me){
                    var h=HeadAt(LocalId,i);
                    if(h!=null)keep.Add(Path.GetFullPath(h[1]));
                }
                foreach(var seal in Seals().Skip(12).ToArray()){
                    Guid key;if(!Guid.TryParseExact(Path.GetFileName(seal).Substring(0,32),"N",out key))continue;
                    string path=seal.Substring(0,seal.Length-3);
                    if(keep.Contains(Path.GetFullPath(path)) || ActivePath(path) || !PlainPath(path) || !PlainPath(seal))continue;
                    try{Inspect(key.ToString("N"));}catch(IOException){continue;}
                    File.Delete(seal);File.Delete(path);
                }
            }catch(Exception e){Debug.LogWarning("[Galaxy Four] retained previous groups "+e.Message);}
        }
        private static Guid After(Guid before){
            var bytes=before.ToByteArray();bytes[0]^=128;return new Guid(bytes);
        }
        internal bool WriteInterrupted {get{return damaged;}}
        private bool blocked,restoring,waitingMatch;
        internal bool recovering;
        private string reason;
        internal string CheckNote {
            get{
                if(blocked)return reason;
                if(instance==Guid.Empty)return null;
                for(int i=0;i<Size;i++)if(i!=me && Online(i)){
                    var stage=!confirmed[i]?"核对归属与只读订阅":lanes[i].CheckStage;
                    if(stage!=null)return Player(i,8)+" · "+stage;
                }
                return checkNote;
            }
        }
        private string checkNote;

        // Transmit only our own unresolved pairs. A peer cannot echo an old
        // notice back into a repaired session or overwrite live CheckStage.
        private readonly float[] warnedUntil=new float[OpeningProtocol.SeatCapacity*OpeningProtocol.SeatCapacity];
        internal int Alerts {get{
            int mask=0;
            for(int i=0;i<Size;i++)if(i!=me && lanes[i]!=null && lanes[i].Diverged){
                if(Size>4)continue;
                mask|=1<<(4*Math.Min(i,me)+Math.Max(i,me));
                // Public lanes always include the host. Bits 17..19 describe their
                // notices only, and cannot acknowledge or change a transfer.
                if(lanes[i].PublicWarning372)mask|=1<<(16+Math.Max(i,me));
            }
            return mask;
        }}
        private void ResetWarnings(){
            Array.Clear(warnedUntil,0,warnedUntil.Length);
            for(int i=0;i<Size;i++)if(i!=me && lanes[i].Diverged)WarnLane(i);
        }
        internal void Announce(int mask,int source){

            if(Size>4 && source!=me)return;
            for(int i=0;i<Size;i++)for(int j=i+1;j<Size;j++){
                if(i!=source && j!=source || source!=me && (i==me || j==me))continue;
                int index=Math.Max(4,Size)*i+j;

                if(Size>4?(lanes[i==me?j:i]==null || !lanes[i==me?j:i].Diverged):(mask&(1<<index))==0){warnedUntil[index]=0;continue;}
                if(warnedUntil[index]>Time.realtimeSinceStartup)continue;
                warnedUntil[index]=Time.realtimeSinceStartup+60;
                var notice=SeatLabel(Mark,i,8)+" 与 "+SeatLabel(Mark,j,8)+
                    (i==0 && (Size>4?(source==me && lanes[j]!=null && lanes[j].PublicWarning372):(mask&(1<<(16+j)))!=0)?" 公共结算记录不同。请房主在房间页核对星图资源，无需先重建交割。":
                     " 交割记录不同。保留各自进度，人员、载具或物资可能重复或缺失。");
                if(Group==null || Group.Notify(notice))Show(notice);
            }
        }
        internal void WarnLane(int other){
            Announce(Alerts,me);
        }
        private void Block(string why){
            blocked=true;reason=why;
            if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
            Show(why+"，请在房间重连并匹配多人安全档");
        }
        private void ReadGuard(){
            if(!File.Exists(Guard))return;
            var g=File.ReadAllLines(Guard);
            if(g.Length==3 && g[0]=="A" && g[1]==Branch && g[2]==Epoch.ToString("N"))return;
            if(g.Length==4 && g[0]=="R" && g[3]==Digest(SaveLoader.GetActiveSaveFilePath())){
                var info=Inspect(g[1]);
                if(info[3]!=g[3] || info[5]!=Epoch.ToString("N") || info[6]!=Branch ||
                   !Mark.FourHistory.EndsWith(info[8],StringComparison.Ordinal) || info[2]!=Token(g[1],info[4]))
                    throw new IOException("共同恢复档的归属或分支不符");
                var stamps=info[7].Split('|');
                for(int i=0;i<Size;i++){
                    byte[] book;
                    if(i!=me && stamps[i]!=(Mark.FourBooks!=null && Mark.FourBooks.TryGetValue(i,out book)?
                        BitConverter.ToString(PairRoom.OwnerHash(book)).Replace("-",""):""))throw new IOException("交割账本不符");
                }
                // The R record remains until every journal and a new native save are durable.
                for(int i=0;i<Size;i++)if(i!=me){
                    if(stamps[i]==""){if(File.Exists(Journal(i)))File.Delete(Journal(i));}
                    else Atomic(Journal(i),stamps[i],Path.Combine(Groups,g[1]+".sav"),Guid.Empty.ToString(),info[3]);
                }
                Mark.FourGeneration=Guid.ParseExact(g[2],"N").ToString("N");
                // A partner may have selected an older local save with the same receipts.
                // Its next authenticated publication anchors the jointly approved branch.
                Mark.FourSeen=new string[Math.Max(4,Size)];restoring=true;return;
            }
            if(g.Length>0 && (g[0]=="A" || g[0]=="P")){
                Show("归属凭据与所选进度不同，保留本地星球，连接后核对实际归属");return;
            }
            // A recovery request names one exact snapshot. Loading a different save
            // must not enroll its peers in that restore or replace its journals.
            Guid snapshot128,generation128;
            if(g.Length==4 && g[0]=="R" && Guid.TryParseExact(g[1],"N",out snapshot128) &&
               Guid.TryParseExact(g[2],"N",out generation128) && g[3].Length==64 && g[3].All(Uri.IsHexDigit)){
                Debug.LogWarning("[Galaxy 128] pending restore belongs to another snapshot; keeping its marker and journals");
                Show("另一个存档有待完成的共同恢复，已保留记录，当前存档单独核对");return;
            }
            Block("共同恢复记录异常");
        }
        internal void FinishRestore(){
            if(!restoring)return;
            if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
            var restored=Checkpoint("Restored-"+Branch.Substring(0,8));
            Atomic(Guard,"A",Branch,Epoch.ToString("N"));
            restoring=false;Remember(restored);
            Debug.Log("[Galaxy Four] restored branch "+Branch+" "+restored);
        }
        internal float saveUntil,askAt;
        internal string SaveNotice;
        internal void NotifySave(string msg,float duration){
            SaveNotice=msg;saveUntil=Time.realtimeSinceStartup+duration;
            if(msg!=null){
                if(Group!=null)Group.Notify(msg,-1,"共同存档",false);
                Show(msg);Debug.Log("[Galaxy Save] "+msg);
            }
        }
        private System.Numerics.BigInteger invited;
        private System.Numerics.BigInteger ConnectedSeats(){
            var mask=System.Numerics.BigInteger.One<<me;
            for(int i=0;i<Size;i++)if(i!=me && Online(i))mask|=System.Numerics.BigInteger.One<<i;
            return mask;
        }
        private bool SnapshotReady(){
            if(instance==Guid.Empty || Applying || ownershipPending || clashes.Count>0 || committing!=null || damaged)return false;
            for(int i=0;i<Size;i++)if(i!=me && Online(i) && !confirmed[i])return false;
            return (me==0 || Online(0)) && (ConnectedSeats() & ~(System.Numerics.BigInteger.One<<me))!=0;
        }
        internal void RequestGroupSave(){
            if(askAt>0){askAt=0;NotifySave("已取消共同存档",4);return;}
            if(me!=0 || change!=null || Frozen || ConnectedSeats()==1)throw new IOException("共同存档至少需要一名在线队友");
            invited=ConnectedSeats();
            askAt=Time.realtimeSinceStartup;
            NotifySave("已通知在线玩家共同存档，请暂停游戏并等待队友。",60);
        }
        private void CheckGroupSave(){
            if(askAt<=0 || me!=0)return;
            if(!FourHost || change!=null || Frozen || invited!=ConnectedSeats() || Time.realtimeSinceStartup-askAt>60){
                askAt=0;NotifySave("共同存档已取消，请核对在线和暂停状态。",5);return;
            }
            if(Time.realtimeSinceStartup-askAt<2 || !ReadyForAssignment() ||
                Enumerable.Range(1,Size-1).Any(i=>Online(i) && (!assignReady[i] || links[i].Contact<askAt || Time.realtimeSinceStartup-links[i].Contact>5)))return;
            askAt=0;
            try{GroupSave();}catch(IOException ex){NotifySave(ex.Message,6);}
        }
        internal void GroupSave(){RequestAssignment(0,1,-2,Guid.Empty);}
        private readonly List<string>[] catalogs=new List<string>[OpeningProtocol.SeatCapacity];
        private readonly bool[] recoveryVotes=new bool[OpeningProtocol.SeatCapacity],released=new bool[OpeningProtocol.SeatCapacity];
        private string selected="",proposed="",prepared,problem;
        private bool decision,unlocked;
        private readonly bool[] observed=new bool[OpeningProtocol.SeatCapacity];
        private Vector2 archiveScroll;
        private readonly Dictionary<string,string> independent=new Dictionary<string,string>();
        private readonly Dictionary<string,string> vectors=new Dictionary<string,string>();
        private readonly Dictionary<string,string[]> sets=new Dictionary<string,string[]>();
        private string[] chosenSet,cachedCommon;
        private string SelectedFor(int i){return chosenSet==null?selected:chosenSet[i];}
        private string[] VerifiedIndependent(string path){
            var rows=File.ReadAllLines(path+".match");
            if(rows.Length!=12 || rows[11]!=Seal(rows) || rows[0]!=Identity || rows[1]!=LocalId || rows[4]!="独立存档" ||
               rows[2].Length!=96 || rows[10].Length!=64*Math.Max(4,Size) || rows[10].Any(c=>!Uri.IsHexDigit(c)) ||
               rows[9]!=Seal(rows.Take(10).ToArray()) || rows[3]!=Digest(path) ||
               rows[2]!=Token(rows[2].Substring(0,32),rows[4]) || rows[6]!=Branch || rows[5]!=Epoch.ToString("N"))
                throw new IOException("独立安全档损坏或归属不符");
            Guid.ParseExact(rows[2].Substring(0,32),"N");
            return rows;
        }
        private void IndexIndependent(){
            string dir=Path.Combine(FreightRoot,"Four","History",LocalId);
            if(!Directory.Exists(dir))return;
            foreach(var name in Directory.GetFiles(dir,"*.sav.match").OrderByDescending(n=>n).Take(8)){
                try{
                    string file=name.Substring(0,name.Length-6);
                    var lines=VerifiedIndependent(file);
                    independent[lines[2]]=file;vectors[lines[2]]=lines[10];
                    catalogs[me].Add(lines[2]);
                }catch(Exception ex){Debug.LogWarning("[Galaxy Four] skip local "+ex.Message);}
            }
        }
        private int matchBudget;
        private bool Fit(string[] pick,int i){
            if(i==1)matchBudget=50000;
            if(--matchBudget<0)return false;
            if(i==Size)return true;
            string contract=pick[0].Substring(32);
            foreach(var candidate in catalogs[i]){
                string proof;
                if(!candidate.EndsWith(contract,StringComparison.Ordinal) || !vectors.TryGetValue(candidate,out proof))continue;
                bool valid=true;
                for(int j=0;j<i;j++){
                    if(string.CompareOrdinal(proof,j*64,vectors[pick[j]],i*64,64)!=0){valid=false;break;}
                }
                if(!valid)continue;
                pick[i]=candidate;if(Fit(pick,i+1))return true;
                if(matchBudget<0)return false;
            }
            return false;
        }
        private string MatchFile(string token){
            string path;
            return independent.TryGetValue(token,out path)?path:Path.Combine(Groups,token.Substring(0,32)+".sav");
        }
        private void PublishIndependent(string token){
            string path;
            if(!independent.TryGetValue(token,out path))return;
            var lines=VerifiedIndependent(path);
            if(lines[2]!=token || lines[10]!=vectors[token])throw new IOException("独立档已改变");
            Directory.CreateDirectory(Groups);
            var copy=Path.Combine(Groups,token.Substring(0,32)+".sav");
            PublishCopy386(path,copy,lines[3],".ok","恢复副本已变化");
            Atomic(copy+".ok",lines.Take(10).ToArray());
        }
        // A prepared seat is evidence for a single exact post-assignment save,
        // never permission to load another history entry or change any ledger.
        private readonly string[] stagedMove=new string[OpeningProtocol.SeatCapacity],finishMove=new string[OpeningProtocol.SeatCapacity];
        internal bool PendingMove {get{return LoadedMove().StartsWith("P",StringComparison.Ordinal);}}
        private string LoadedMove(){
            if(Epoch==Guid.Empty || !PlainPath(Guard) || restoring || change!=null || !SpeedControlScreen.Instance.IsPaused)return "";
            try{
                var g=File.ReadAllLines(Guard);
                string id=Epoch.ToString("N");
                if(g.Length!=3 || !(g[0]=="P" && g[1]==id && g[2]==Branch ||
                    g[0]=="A" && g[1]==Branch && g[2]==id))return "";
                var after=After(Epoch).ToString("N");
                if(!PlainPath(Path.Combine(Groups,after+".sav")) || !PlainPath(Path.Combine(Groups,after+".sav.ok")))return "";
                var info=Inspect(after);
                if(!Eligible(info) || (info[4].Split('@')[0]!="星球改派后" && info[4].Split('@')[0]!="火箭改派后") || info[5]!=id || info[6]!=Branch ||
                   info[2]!=Token(after,info[4]) || !Mark.FourHistory.EndsWith(info[8],StringComparison.Ordinal) ||
                   Digest(SaveLoader.GetActiveSaveFilePath())!=info[3] ||
                   info[7]!=string.Join("|",lanes.Select((l,i)=>l==null?"":(ScopeOf(info[2])&(System.Numerics.BigInteger.One<<i))==0?l.SnapshotStamp():l.SafeStamp()).ToArray()))return "";
                return g[0]+info[2];
            }catch(Exception e){Debug.LogWarning("[Galaxy Four] no in-place resume "+e.Message);return "";}
        }
        private void ApplyMove(string ticket){
            if(ticket.Length!=96 || !recovering || stagedMove[me]==null || stagedMove[me].Length!=97 ||
                stagedMove[me].Substring(1)!=ticket || stagedMove[me]!=LoadedMove() || recoveryVotes.Any(x=>x))
                throw new IOException("改派档或交割记录已变化，请重新匹配");
            Atomic(Guard,"A",Branch,Epoch.ToString("N"));
            ClearMatch();blocked=false;reason=null;
            OpenTrade();Refresh();
            Debug.Log("[Galaxy Four] resumed assignment "+Epoch+" in place P"+(me+1));
            TransferInfo("已补齐参与者改派确认，无需回档 · "+Epoch.ToString("N").Substring(0,8));
        }
        private bool CanFinishMove(string ticket){
            return ticket.Length==96 && !recoveryVotes.Any(x=>x) && !decision &&
                stagedMove.Take(Size).Any(t=>t=="P"+ticket) &&
                Enumerable.Range(0,Size).All(i=>(ScopeOf(ticket)&(System.Numerics.BigInteger.One<<i))==0 || Online(i) && catalogs[i]!=null && catalogs[i].Contains(ticket) &&
                    (stagedMove[i]=="P"+ticket || stagedMove[i]=="A"+ticket));
        }
        private void FinishPacket(int i,BinaryWriter w,string ticket){
            w.Write((byte)6);w.Write(links[i].Sequence);w.Write(ticket);
        }
        private void ClearMatch(){
            Array.Clear(stagedMove,0,OpeningProtocol.SeatCapacity);Array.Clear(finishMove,0,OpeningProtocol.SeatCapacity);
            independent.Clear();vectors.Clear();sets.Clear();chosenSet=cachedCommon=null;
            waitingMatch=recovering=decision=unlocked=false;Array.Clear(observed,0,OpeningProtocol.SeatCapacity);count=0;selected=proposed="";prepared=problem=null;
            Array.Clear(catalogs,0,OpeningProtocol.SeatCapacity);Array.Clear(recoveryVotes,0,OpeningProtocol.SeatCapacity);Array.Clear(released,0,OpeningProtocol.SeatCapacity);
        }
        internal void Match(){
            if(recovering)return;
            if(restoring || change!=null || (!blocked && !SpeedControlScreen.Instance.IsPaused))
                throw new IOException("请先暂停，等待交割和订阅结束");
            if(committing!=null || activeSave!=null || Codec.FourStaged){
                if(!waitingMatch)Show("正在完成本次保存和订阅，随后自动匹配安全档");
                waitingMatch=true;return;
            }
            waitingMatch=false;recovering=true;
            catalogs[me]=new List<string>();
            foreach(var seal in Seals().Take(12)){
                try{var info=Inspect(Path.GetFileName(seal).Substring(0,32));if(info[4]!="独立存档" && Eligible(info))catalogs[me].Add(info[2]);}
                catch(Exception e){Debug.LogWarning("[Galaxy Four] skip group "+e.Message);}
            }
            IndexIndependent();
            stagedMove[me]=LoadedMove();
            if(stagedMove[me]!="" && !catalogs[me].Contains(stagedMove[me].Substring(1)))stagedMove[me]="";
            if(stagedMove[me]!="")reason="正在核对改派参与者的存档。一致后可直接继续。";
            Debug.Log("[Galaxy Four] matching "+catalogs[me].Count+" groups "+reason);
            Show("已暂停跨星操作，请打开安全存档核对多人回档点");
        }
        private System.Numerics.BigInteger cachedRoster;
        private readonly Dictionary<string,System.Numerics.BigInteger> groupMasks=new Dictionary<string,System.Numerics.BigInteger>();
        private bool Eligible(string[] info){
            if(!info[4].StartsWith("火箭改派前@",StringComparison.Ordinal) && !info[4].StartsWith("火箭改派后@",StringComparison.Ordinal) && !info[4].StartsWith("共同存档@",StringComparison.Ordinal) && !info[4].StartsWith("星球改派前@",StringComparison.Ordinal) && !info[4].StartsWith("星球改派后@",StringComparison.Ordinal))return true;
            System.Numerics.BigInteger mask;
            if(!System.Numerics.BigInteger.TryParse(info[4].Substring(info[4].IndexOf('@')+1),out mask) || mask<=1 || mask>=(System.Numerics.BigInteger.One<<Size) || (mask&1)==0 ||
               (mask&(System.Numerics.BigInteger.One<<me))==0 || info[2]!=Token(info[2].Substring(0,32),info[4]) || info[5]!=Epoch.ToString("N") || info[6]!=Branch)return false;
            var stamps=info[7].Split('|');
            for(int i=0;i<Size;i++)if((mask&(System.Numerics.BigInteger.One<<i))==0 && (i>=stamps.Length || lanes[i]==null ||
                !lanes[i].NoLocalTransfer() || lanes[i].SnapshotStamp()!=stamps[i]))return false;
            groupMasks[info[2]]=mask;
            return true;
        }
        private System.Numerics.BigInteger ScopeOf(string t){System.Numerics.BigInteger mask;return groupMasks.TryGetValue(t,out mask)?mask:(System.Numerics.BigInteger.One<<Size)-1;}
        private bool Voted(bool[] flags,int first=0){
            return selected!="" && Enumerable.Range(first,Size-first).All(i=>(ScopeOf(selected)&(System.Numerics.BigInteger.One<<i))==0 || flags[i]);
        }
        private string[] Common(){
            var mask=ConnectedSeats();
            if(me!=0 || mask==1 || Enumerable.Range(0,Size).Any(i=>(mask&(System.Numerics.BigInteger.One<<i))!=0 && catalogs[i]==null))return new string[0];
            if(mask!=cachedRoster){cachedRoster=mask;cachedCommon=null;}
            if(cachedCommon!=null)return cachedCommon;
            var available=new List<string>();
            foreach(string t in catalogs[0]){
                if(ScopeOf(t)!=mask)continue;
                if(vectors.ContainsKey(t)){
                    var pick=new string[Size];pick[0]=t;
                    if(!Fit(pick,1))continue;
                    sets[t]=pick;
                }else if(!Enumerable.Range(0,Size).All(i=>(mask&(System.Numerics.BigInteger.One<<i))==0 || catalogs[i].Contains(t)))continue;
                available.Add(t);
            }
            return cachedCommon=available.OrderByDescending(t=>File.GetLastWriteTimeUtc(MatchFile(t)+(independent.ContainsKey(t)?".match":".ok"))).ToArray();
        }
        private void Choose(string token){
            if(me!=0 || !Common().Contains(token) || recoveryVotes.Any(x=>x))throw new IOException("回档点不可更改，请重建房间");
            sets.TryGetValue(token,out chosenSet);selected=token;proposed=Guid.NewGuid().ToString("N");
        }
        private void Approve(){
            if(selected.Length!=96 || !catalogs[me].Contains(selected) || proposed.Length!=32)throw new IOException("没有匹配的共同安全档");
            string id=selected.Substring(0,32);
            PublishIndependent(selected);
            var info=Inspect(id);
            if(info[2]!=selected || !Eligible(info))throw new IOException("文件已改变，请重新匹配");
            var folder=Path.Combine(FreightRoot,"Safe",LocalId);Directory.CreateDirectory(folder);
            var path=Path.Combine(folder,"Galaxy-Four-Resume-"+proposed+".sav");
            File.Copy(Path.Combine(Groups,id+".sav"),path,false);FlushSave(path);
            if(Digest(path)!=info[3])throw new IOException("恢复副本校验失败");
            prepared=path;recoveryVotes[me]=true;
        }
        private void Authorize(){
            if(released[me])return;
            string id=selected.Substring(0,32);
            var info=Inspect(id);
            if(!recoveryVotes[me] || selected!=info[2] || Digest(prepared)!=info[3])throw new IOException("共同回档副本损坏");
            Atomic(Guard,"R",id,proposed,info[3]);blocked=true;released[me]=true;
            Debug.Log("[Galaxy Four] authorized "+id+" branch "+proposed);
        }
        private void LoadGroup(){
            if(!released[me] || !unlocked || Digest(prepared)!=Inspect(selected.Substring(0,32))[3])throw new IOException("请重新核对共同存档");
            string file=prepared;
            SteamLobby.Instance.FourFailure("共同回档完成后，请用新房间重新连接");
            LoadingOverlay.Load(()=>LoadScreen.DoLoad(file));
        }
        private void SendMatch(BinaryWriter w){
            w.Write(recoveryVotes[me]?"":stagedMove[me]);
            w.Write((byte)catalogs[me].Count);
            foreach(var token in catalogs[me]){string v;w.Write(token);w.Write(vectors.TryGetValue(token,out v)?v:"");}
            w.Write(recoveryVotes[me]?proposed:"");w.Write(released[me]);w.Write(decision);
        }
        private void AnswerMatch(int i,BinaryReader r,BinaryWriter w,bool requested){
            string moveProof=requested?r.ReadString():"";
            if(moveProof!="" && (moveProof.Length!=97 || (moveProof[0]!='A' && moveProof[0]!='P') ||
               moveProof.Skip(1).Any(c=>!Uri.IsHexDigit(c))))throw new IOException("无效改派存档凭据");
            bool repeat=!recovering && requested && finishMove[i]!=null && moveProof!="" && finishMove[i]==moveProof.Substring(1);
            if(!recovering && !repeat){
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                Match();
                if(waitingMatch){w.Write((byte)5);w.Write(links[i].Sequence);return;}
            }
            if(requested){
                var list=new List<string>();
                int n=r.ReadByte();if(n>20)throw new IOException("共同存档数量异常");
                while(n-->0){
                    var t=r.ReadString();if(t.Length!=96 || t.Any(c=>!Uri.IsHexDigit(c)))throw new IOException("安全档编号无效");string proof=r.ReadString();
                    if(proof.Length!=0){
                        if(proof.Length!=64*Math.Max(4,Size) || proof.Any(c=>!Uri.IsHexDigit(c)) || (catalogs[0]!=null && catalogs[0].Contains(t)) || catalogs.Where((c,k)=>k!=i && c!=null).Any(c=>c.Contains(t)) ||
                           (vectors.ContainsKey(t) && vectors[t]!=proof))throw new IOException("历史档交割摘要不符");
                        if(!repeat)vectors[t]=proof;
                    }
                    if(list.Contains(t) || proof.Length==0 && vectors.ContainsKey(t))throw new IOException("安全档编号重复");
                    list.Add(t);
                }
                var ok=r.ReadString();bool ack=r.ReadBoolean(),seen=r.ReadBoolean();
                if(r.BaseStream.Position!=r.BaseStream.Length || (ok!="" && (ok!=proposed || !list.Contains(SelectedFor(i)))) ||
                    (seen && (!decision || !ack)) || (ack && (!released[0] || ok=="")))throw new IOException("回档确认无效");
                if(moveProof!="" && (!list.Contains(moveProof.Substring(1)) || ok!=""))throw new IOException("改派凭据与本席候选存档不符");
                if(repeat){FinishPacket(i,w,finishMove[i]);return;}
                if(catalogs[i]==null || !catalogs[i].SequenceEqual(list))cachedCommon=null;
                catalogs[i]=list;recoveryVotes[i]=ok!="";released[i]=ack;observed[i]=seen;
                stagedMove[i]=moveProof;
                if(moveProof!="" && CanFinishMove(moveProof.Substring(1))){
                    string ticket=moveProof.Substring(1);
                    ApplyMove(ticket);
                    for(int k=1;k<Size;k++)if((ScopeOf(ticket)&(System.Numerics.BigInteger.One<<k))!=0)finishMove[k]=ticket;
                    FinishPacket(i,w,ticket);return;
                }
                var common=Common();
                if(selected=="" && common.Length>0)Choose(common[0]);
                if(selected!="" && (ScopeOf(selected)&(System.Numerics.BigInteger.One<<i))==0){w.Write((byte)5);w.Write(links[i].Sequence);return;}
                if(selected!="" && !list.Contains(SelectedFor(i)))throw new IOException("恢复档已变化，请重新匹配");
                if(Voted(recoveryVotes) && common.Contains(selected))Authorize();
                if(Voted(released))decision=true;
                if(decision && Voted(observed,1))unlocked=true;
            }
            w.Write((byte)4);w.Write(links[i].Sequence);w.Write(SelectedFor(i));w.Write(proposed);
            w.Write((byte)recoveryVotes.Count(x=>x));w.Write(released[0]);w.Write(decision);w.Write(observed[i]);
        }
        private int count;
        private void AcceptMatch(BinaryReader r){
            if(!recovering){
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                Match();
                if(waitingMatch){links[0].Contact=Time.realtimeSinceStartup;next=Time.realtimeSinceStartup+.35f;return;}
            }
            string t=r.ReadString(),g=r.ReadString();
            count=r.ReadByte();bool commit=r.ReadBoolean();decision=r.ReadBoolean();unlocked=r.ReadBoolean();
            if(r.BaseStream.Position!=r.BaseStream.Length || (t!="" && (!catalogs[me].Contains(t) || g.Length!=32)) ||
               (recoveryVotes[me] && (selected!=t || proposed!=g)) || (decision && !commit) || (unlocked && !decision))throw new IOException("共同回档提议已改变，请重连");
            selected=t;proposed=g;
            if(commit)Authorize();
            links[0].Contact=Time.realtimeSinceStartup;next=Time.realtimeSinceStartup+.35f;
        }
        internal void RecoveryPanel(){
            var ui=SteamLobby.Instance;var common=Common();
            int confirmedCount=me==0?recoveryVotes.Count(v=>v):count;
            ui.Caption(new Rect(23,104,495,42),"多人共同恢复     "+Player(me,8)+"     已确认 "+confirmedCount+" / "+Enumerable.Range(0,Size).Count(i=>(ScopeOf(selected)&(System.Numerics.BigInteger.One<<i))!=0),0,17);
            ui.Caption(new Rect(23,149,493,57),problem??(selected==""?
                (me==0 && catalogs.Take(Size).All(c=>c!=null)?"没有各席均可用的安全档，请检查各自的备份。":"正在匹配各席的存档、归属和交割记录…"):
                "恢复批次 "+proposed.Substring(0,8)+"  ·  回档将丢失之后的进展。\n核对批次后各自读档，独立档的本机编号可以不同。"),0,14);
            try{
                var items=me==0?common:selected==""?new string[0]:new[]{selected};
                archiveScroll=GUI.BeginScrollView(new Rect(18,214,505,166),archiveScroll,new Rect(0,0,475,items.Length*44));
                try{
                    int y=0;
                    foreach(var token in items){
                        string file=MatchFile(token)+(independent.ContainsKey(token)?".match":".ok");
                        var info=File.ReadAllLines(file);
                        string label=File.GetLastWriteTime(file).ToString("MM-dd HH:mm:ss")+"    "+(info[4].StartsWith("共同存档@")?"共同存档 · "+string.Join("/",Enumerable.Range(0,Size).Where(i=>(ScopeOf(token)&(System.Numerics.BigInteger.One<<i))!=0).Select(i=>Player(i,5)).ToArray()):info[4])+"    "+token.Substring(0,8);
                        if(ui.KeyButton(new Rect(5,y,463,40),(token==selected?"选中   ":"")+label,me==0 && !recoveryVotes.Any(x=>x),token==selected))Choose(token);
                        y+=44;
                    }
                }finally{GUI.EndScrollView();}
                if(ui.KeyButton(new Rect(23,390,491,41),unlocked?"读取共同安全档":recoveryVotes[me]?"等待其他玩家确认":"确认共同回档",
                    selected!="" && (unlocked || !recoveryVotes[me]),true)){
                    if(unlocked)LoadGroup();else Approve();
                }
                ui.Caption(new Rect(24,438,490,48),reason??"如需取消，请在房间页断开连接。已确认的回档需重新匹配。",0,14);
            }catch(Exception e){problem=e.Message;}
        }
    }
 }
}
