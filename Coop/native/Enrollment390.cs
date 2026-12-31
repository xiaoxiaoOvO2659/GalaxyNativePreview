using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private static string JoinFolder390(Guid id){
        return Path.Combine(FreightRoot,"Four","Enrollment",id.ToString("N"));
    }
    // A random, private invitation token survives a menu restart. A nickname is never a credential.
    private static Guid Visitor390(Guid room){
        string path=Path.Combine(JoinFolder390(room),"visitor");
        if(File.Exists(path))return Guid.ParseExact(File.ReadAllLines(path)[0],"N");
        var id=Guid.NewGuid();FourSession.Atomic(path,id.ToString("N"));return id;
    }
    private static string Partial390(){
        return Path.Combine(JoinFolder390(expectedRoom),visitSeat+"-"+BitConverter.ToString(visitHash,0,12).Replace("-","")+".partial");
    }
    private static void ResumeChunks390(){
        string file=Partial390();Directory.CreateDirectory(Path.GetDirectoryName(file));
        if(!File.Exists(file))return;
        using(var f=File.OpenRead(file)){
            if(f.Length>visitSave.Length)return;
            visitIndex=(int)Math.Min(f.Length/WorldProtocol.ChunkSize,(visitSave.Length-1)/WorldProtocol.ChunkSize);
            int end=visitIndex*WorldProtocol.ChunkSize;
            for(int p=0;p<end;){int read=f.Read(visitSave,p,end-p);if(read==0)throw new EndOfStreamException();p+=read;}
            Debug.Log("[Galaxy Join] resumed chunks="+visitIndex);
        }
    }
    private static void StoreChunk390(){
        int offset=visitIndex*WorldProtocol.ChunkSize;
        using(var f=new FileStream(Partial390(),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
            f.SetLength(offset);f.Position=offset;
            f.Write(visitSave,offset,Math.Min(WorldProtocol.ChunkSize,visitSave.Length-offset));f.Flush(true);
        }
    }
    private static string FinishChunks390(){
        string tmp=Partial390();
        using(var sha=System.Security.Cryptography.SHA256.Create())
            if(!sha.ComputeHash(visitSave).SequenceEqual(visitHash)){
                File.Delete(tmp);throw new InvalidDataException("Invitation checksum failed");
            }
        // Older hosts have no pack hint. Keep the verified partial instead of
        // downloading its final chunk every few seconds on an incompatible client.
        visitPacks113=MapContent.HeaderMask(tmp);
        if(MissingVisitPacks113())return null;
        MapContent.CheckMask(visitPacks113,MapContent.Available());
        string path=Path.Combine(Path.GetDirectoryName(FourPath(expectedRoom,visitSeat)),FourName(expectedRoom,visitSeat)+"-observer-"+BitConverter.ToString(visitHash,0,12).Replace("-","")+".sav");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if(File.Exists(path)){
            if(Digest(path)!=Digest(tmp))throw new IOException("Existing invitation differs");
            File.Delete(tmp);
        }else File.Move(tmp,path);
        return path;
    }
    private static float crewSent126;
    private static Task<byte[]> crewTask390;
    private static SubscribedPlanet selecting390;
    private static float retry390;
    private static bool Approve390(SubscribedPlanet m){
        if(string.IsNullOrEmpty(m.Enrollment390))return true;
        if(!ReferenceEquals(m,selecting390)){selecting390=m;crewTask390=null;retry390=0;}
        if(Time.realtimeSinceStartup<retry390)return false;
        retry390=Time.realtimeSinceStartup+0.4f;
        if(!FourGuest || fourExchange==null){
            Show(LocaleGT.T("请从主菜单加入原房间，继续确认增员"));retry390+=5;return false;
        }
        try{
            if(crewTask390!=null){
                if(!crewTask390.IsCompleted){
                    if(Time.realtimeSinceStartup-crewSent126<135f)return false;
                    crewTask390.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                    crewTask390=null;throw new TimeoutException();
                }
                var response=crewTask390;crewTask390=null;
                var b=response.GetAwaiter().GetResult();
                if(b.Length==17 && b[0]==90 && new Guid(b.Skip(1).ToArray())==Guid.Parse(m.Enrollment390)){
                    expectedSize=Math.Max(expectedSize,m.FourHomes.Length);return true;
                }
                if(b.Length==1 && b[0]==255){Show(LocaleGT.T("邀请已撤销或不匹配，请返回主菜单联系房主"));retry390+=5;return false;}
            }
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write(ObserverMagic);w.Write(PairProtocol.TransportProfile);w.Write(Guid.Parse(m.FourId).ToByteArray());
                w.Write(Guid.Parse(m.Enrollment390).ToByteArray());w.Write(-2);w.Write(m.FourKeys);
                w.Write(m.FourSeat);crewSent126=Time.realtimeSinceStartup;crewTask390=fourExchange(s.ToArray());
            }
        }catch(Exception e){retry390+=2;Debug.LogWarning("[Galaxy Join] confirmation retry "+e.GetBaseException().Message);}
        return false;
    }
    internal static bool PendingSeat390 {get{return FourHost && four!=null && four.waiting390!=null;}}
    internal static string CancelText390 {get{return four.CancelText390();}}
    internal static void CancelSeat390(){four.Cancel390();}
    private sealed partial class FourSession {
        // One atomic row per appended seat. Offered rows do not grant simulation authority.
        // room, seat, world, assignment, visitor, new key, previous contract, file hash, state, tcp, seal
        internal string[] waiting390;
        private float cancelUntil390;
        private string RowPath390(int seat){return Path.Combine(JoinFolder390(room),"host-"+seat+".row");}
        private void WriteRow390(string[] row){
            row[10]=Seal(row);Atomic(RowPath390(int.Parse(row[1])),row);
        }
        private string[] Row390(int seat){
            string file=RowPath390(seat);if(!File.Exists(file))return null;
            var row=File.ReadAllLines(file);
            if(row.Length!=11 || row[10]!=Seal(row) || row[0]!=room.ToString("N") || row[1]!=seat.ToString())
                throw new InvalidDataException("Invalid enrollment record");
            Guid.ParseExact(row[3],"N");Guid.ParseExact(row[5],"N");
            return row;
        }
        private string OfferPath390(string[] row){return InviteFile(room,int.Parse(row[1]),Guid.ParseExact(row[3],"N"));}
        private bool ValidWorld390(string[] row){
            int w=int.Parse(row[2]);
            return row[6]==Contract && int.Parse(row[1])==Size && Reserved387(Mark,w) && !Mark.FourHomes.Contains(w) &&
                !Mark.FourOwners.ContainsKey(w) && ClusterManager.Instance.GetWorld(w)!=null && GroundCrew(ClusterManager.Instance.GetWorld(w))==0;
        }
        internal void Recover390(){
            if(me!=0 || Frozen)return;
            try{
                while(Size<OpeningProtocol.SeatCapacity){
                    var row=Row390(Size);
                    if(row==null || row[8]=="cancelled")return;
                    if(!ValidWorld390(row))throw new IOException("Enrollment roster or ownership changed");
                    if(row[8]=="offered"){waiting390=row;return;}
                    if(row[8]!="committed")throw new IOException("Unknown enrollment state");
                    enrollmentKeys=Mark.FourKeys+row[5];AppendSeat389(int.Parse(row[2]));
                    Debug.Log("[Galaxy Join] recovered appended roster="+Size);
                }
            }catch(Exception ex){Show(LocaleGT.T("增员未完成，请核对新席位档")+" "+ex.Message);}
        }
        internal string CancelText390(){
            return LocaleGT.T(cancelUntil390>Time.realtimeSinceStartup?"确认撤销":"撤销待选人")+" W"+waiting390[2];
        }
        internal void Cancel390(){
            if(waiting390==null)return;
            if(cancelUntil390<=Time.realtimeSinceStartup){cancelUntil390=Time.realtimeSinceStartup+6;return;}
            var row=(string[])waiting390.Clone();row[8]="cancelled";WriteRow390(row);
            for(int i=0;i<visitors.Length;i++)if(visitors[i]!=null && visitors[i].Token.ToString("N")==row[4])visitors[i]=null;
            waiting390=null;ready390=false;cancelUntil390=0;invited388=null;chosen=-1;assignInfo=null;
            if(fourServers!=null && fourServers.Length>=Size){
                if(fourServers[Size-1]!=null)fourServers[Size-1].Dispose();
                Array.Resize(ref fourServers,Size-1);Array.Resize(ref FourCodes,Size-1);
            }
            Show(LocaleGT.T("已撤销增员，预留星球仍在休眠"));
        }
        private void Offer390(Assignment a){
            int w=-3-a.World;
            var prior=Row390(Size);
            if(prior!=null && prior[8]!="cancelled")throw new IOException("Pending enrollment");
            string path=InviteFile(room,Size,a.Id),key=Guid.NewGuid().ToString("N");
            new LocalStart(false,room,null,null).Enroll(path,Size,Mark.FourHomes.Concat(new[]{w}).ToArray(),
                new Dictionary<int,int>(Mark.FourOwners),Mark.FourKeys+key,a.Id,false,true);
            if(new FileInfo(path+".stage").Length>WorldProtocol.MaxSave)throw new IOException("Invitation exceeds save limit");
            PublishSeat(path);
            string code=FourCodes!=null && FourCodes.Length>=Size?FourCodes[Size-1]:"";
            var row=new[]{room.ToString("N"),Size.ToString(),w.ToString(),a.Id.ToString("N"),invited388.Token.ToString("N"),key,Contract,Digest(path),"offered",code,""};
            WriteRow390(row);waiting390=row;ready390=false;cancelUntil390=0;
            var target=invited388;invited388=null;chosen=-1;confirmKey=null;
            assignInfo=LocaleGT.T("已发送席位档，等待新玩家确认选人");
            SendReserve388(target,path,Size,room);Show(assignInfo);
        }
        internal void RestoreOffer390(Visitor v,int channel){
            if(!v.Supports390)return;
            for(int i=Size-1;i>=Math.Max(2,Mark.RosterBase389);i--){
                if(fourServers!=null && channel!=i-1 || Online(i))continue;
                var prior=Row390(i);
                if(prior==null || prior[8]!="committed" || prior[4]!=v.Token.ToString("N") ||
                   prior[5]!=Mark.FourKeys.Substring(32*i,32) || Mark.FourHomes[i]!=int.Parse(prior[2]) ||
                   File.Exists(RowPath390(i)+".started."+prior[3]))continue;
                string file=OfferPath390(prior);
                if(Digest(file)!=prior[7])throw new IOException("Invitation changed");
                SendReserve388(v,file,i,room);return;
            }
            var row=waiting390;
            if(row==null || row[4]!=v.Token.ToString("N") || (fourServers!=null && channel!=Size-1))return;
            var path=OfferPath390(row);
            if(!ValidWorld390(row) || Digest(path)!=row[7])throw new IOException("Invitation changed");
            SendReserve388(v,path,Size,room);
        }
        private readonly HashSet<int> joined390=new HashSet<int>();
        private void CloseOffers390(){
            for(int i=2;i<Size;i++){
                if(joined390.Contains(i) || !Paired(i))continue;
                var row=Row390(i);
                if(row!=null && row[8]=="committed" && row[5]==Mark.FourKeys.Substring(32*i,32)){
                    Atomic(RowPath390(i)+".started."+row[3],"started");
                    for(int k=0;k<visitors.Length;k++)if(visitors[k]!=null && visitors[k].Reserved && visitors[k].Seat==i)visitors[k]=null;
                }
                joined390.Add(i);
            }
        }
        private bool ready390;
        internal byte[] AcceptCrew390(Guid id,string key,int seat,int channel){
            if(seat<1 || seat>Size || (fourServers!=null && channel!=seat-1))return new byte[]{255};
            var row=seat==Size?waiting390:Row390(seat);
            if(row==null || row[3]!=id.ToString("N") || key!=row[5])return new byte[]{255};
            if(seat<Size && !File.Exists(RowPath390(seat)+".started."+row[3]) && row[8]=="committed" && Mark.FourKeys.Substring(32*seat,32)==key && Mark.FourHomes[seat]==int.Parse(row[2]))
                return new byte[]{90}.Concat(id.ToByteArray()).ToArray();
            if(row[8]!="offered" || seat!=Size)return new byte[]{255};
            ready390=true;return new byte[]{0};
        }
        private float retryCommit390;
        private void Finalize390(){
            if(!ready390 || waiting390==null || Time.realtimeSinceStartup<retryCommit390 || !FourHost || Frozen ||
                change!=null || Applying || committing!=null || activeSave!=null || !Game.Instance.CanSave() ||
                Mark.ImpactPlaying || Mark.StoryPlaying>0 || ownershipPending || retiring>=0)return;
            try{
                var row=(string[])waiting390.Clone();
                if(!ValidWorld390(row))throw new IOException("Enrollment ownership changed");
                int w=int.Parse(row[2]);Guid id=Guid.Parse(row[3]);
                string path=Path.Combine(Path.GetDirectoryName(FourPath(room,0)),FourName(room,0)+"-Add-"+id.ToString("N")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".sav");
                enrollmentKeys=Mark.FourKeys+row[5];
                new LocalStart(true,room,null,null).Enroll(path,0,Mark.FourHomes.Concat(new[]{w}).ToArray(),
                    new Dictionary<int,int>(Mark.FourOwners),enrollmentKeys,id,false,true);
                // The durable decision precedes publication. An old host save can replay the append alone.
                row[8]="committed";WriteRow390(row);waiting390=null;ready390=false;
                AppendSeat389(w);released388=id;assignInfo=null;cancelUntil390=0;
                PublishSeat(path);SaveLoader.SetActiveSaveFilePath(path);Remember(path);
                Show(LocaleGT.T("增员完成，已生成新席位档"));
                Debug.Log("[Galaxy Join] committed P"+Size+" W"+w);
            }catch(Exception e){
                retryCommit390=Time.realtimeSinceStartup+5;enrollmentKeys=null;
                Show(LocaleGT.T("增员未完成，请核对新席位档")+" "+e.GetBaseException().Message);
                Debug.LogWarning("[Galaxy Join] "+e);
            }
        }
        internal string PendingCode390 {get{return waiting390==null?null:waiting390[9];}}
        // Validate the exact old prefix including every previous owner, branch and epoch.
        private string PrefixToken390(int count,string kind){
            string homes=string.Join(",",Mark.FourHomes.Take(count).Select(x=>x.ToString()).ToArray());
            var owners=string.Join(";",Enumerable.Range(0,count).Select(i=>string.Join(",",Published(Mark,i).OrderBy(x=>x).Select(x=>x.ToString()).ToArray())).ToArray());
            return Sum(room.ToString("N")+"|"+(Mark.OriginalMask130==0?packs:Mark.OriginalMask130)+"|"+homes+"|"+kind+"|"+Epoch.ToString("N")+"|"+Branch+"|"+owners);
        }
        private bool LocalHistory390(string[] row){
            return row[2]==Contract || (row[9]=="-1" && row[3]==Branch && row[4]==Epoch.ToString("N") &&
                ProofContract390(row[2],-1,row[5].Split('|').Length));
        }
        private bool ProofContract390(string token,int peer,int width){
            if(token==Contract)return true;
            if(Mark.RosterBase389<2 || peer< -1 || peer>=Size || peer==me)return false;
            for(int n=Size-1;n>=Mark.RosterBase389 && n>Math.Max(peer,me);n--){
                if(Mark.FourRulers[n]!=n)return false;
                if(width==Math.Max(4,n) && token==PrefixToken390(n,"本席续传"))return true;
            }
            return false;
        }
    }
 }
}
