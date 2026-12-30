using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        // The native pre/post checkpoints remain authoritative. This sidecar only
        // makes the existing phase 2/3 messages reproducible after a restart.
        private string AssignmentFile(Guid id){return Path.Combine(Groups,id.ToString("N")+".handoff");}
        private string AssignmentScope {get{return Sum(Identity+"|"+LocalId+"|"+me+"|"+Mark.FourKeys+"|"+Branch);}}
        private static byte[] SavedOffer(string encoded,Guid id){
            if(encoded=="")return null;
            byte[] b;
            try{b=Convert.FromBase64String(encoded);}
            catch(FormatException){Debug.LogWarning("[Galaxy Knowledge] skipped saved assignment metadata");return null;}
            if(b.Length<80 || b.Length>PairProtocol.KnowledgeLimit || new Guid(b.Take(16).ToArray())!=id)
                {Debug.LogWarning("[Galaxy Knowledge] skipped incompatible assignment offer");return null;}
            return b;
        }
        private static string AssignmentHash(byte[] body){
            return BitConverter.ToString(PairRoom.OwnerHash(body)).Replace("-","");
        }
        private static void WriteAssignmentBytes(string path,byte[] data,string digest){
            if(File.Exists(path) && PlainPath(path) && Digest(path)==digest)return;
            // Use a sibling, not another UUID appended to a long colony path.
            string tmp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
            try{
                using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    s.Write(data,0,data.Length);s.Flush(true);
                }
                if(Digest(tmp)!=digest)throw new IOException("改派校验不符");
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        private void SealAssignment(Assignment a,int phase){
            var file=AssignmentFile(a.Id);
            string hash="";
            if((me==a.From && a.Data!=null) || (me==0 && phase==3)){
                if(a.Data==null || a.Data.Length==0 || a.Data.Length>OwnerStream.PackedLimit ||
                   a.Hash==null || !PairRoom.OwnerHash(a.Data).SequenceEqual(a.Hash))throw new IOException("改派校验不符");
                hash=BitConverter.ToString(a.Hash).Replace("-","");
                // Payload precedes the sender's after-save and the coordinator's
                // release of phase 3. A payload alone is never a vote.
                WriteAssignmentBytes(file+".bin",a.Data,hash);
            }
            // The owner can resume from the pre-save before the next catalogue
            // exchange. Keep its negotiated site format in this local receipt.
            var rows=new[]{a.WarpSites?"GT371W":"GT370",AssignmentScope,a.Id.ToString("N"),a.Before.ToString("N"),a.Ship.ToString("N"),
                a.World.ToString(),a.From.ToString(),a.To.ToString(),a.Members.ToString(),phase.ToString(),
                a.SourceOffer==null?"":Convert.ToBase64String(a.SourceOffer),
                a.TargetOffer==null?"":Convert.ToBase64String(a.TargetOffer),hash,
                Digest(Path.Combine(Groups,a.Id.ToString("N")+".sav.ok")),""};
            rows[14]=Seal(rows);Atomic(file,rows);
        }
        private Assignment AssignmentRecord(Guid id,out string hash){
            var file=AssignmentFile(id);
            if(!PlainPath(file) || new FileInfo(file).Length>16384)throw new IOException("改派未确认");
            var d=File.ReadAllLines(file);
            if(d.Length!=15 || (d[0]!="GT370" && d[0]!="GT371W") || d[1]!=AssignmentScope || d[2]!=id.ToString("N") || id==Guid.Empty ||
               d[14]!=Seal(d) || d[13]!=Digest(Path.Combine(Groups,d[2]+".sav.ok")))throw new IOException("改派校验不符");
            var a=new Assignment{Id=id,Before=Guid.ParseExact(d[3],"N"),Ship=Guid.ParseExact(d[4],"N"),
                World=int.Parse(d[5]),From=int.Parse(d[6]),To=int.Parse(d[7]),Members=System.Numerics.BigInteger.Parse(d[8]),Phase=int.Parse(d[9]),
                SourceOffer=SavedOffer(d[10],id),TargetOffer=SavedOffer(d[11],id),WarpSites=d[0]=="GT371W"};
            if(a.Before==id || a.From==a.To || a.From<0 || a.To<0 || a.From>=Size || a.To>=Size ||
               a.World< -1 || a.World>=byte.MaxValue || (a.World==-1)!=(a.Ship!=Guid.Empty) || a.Phase<1 || a.Phase>3 ||
               a.Members!=(1|(System.Numerics.BigInteger.One<<a.From)|(System.Numerics.BigInteger.One<<a.To)) || (a.Members&(System.Numerics.BigInteger.One<<me))==0)
                throw new IOException("归属不符或改派目标无效");
            hash=d[12];return a;
        }
        private string AssignmentCheckpoint(Assignment a,bool after){
            string key=(after?After(a.Id):a.Id).ToString("N");
            string path=Path.Combine(Groups,key+".sav");
            if(!PlainPath(path) || !PlainPath(path+".ok"))throw new IOException("改派保存不完整");
            var info=Inspect(key);
            string kind=(a.World<0?"火箭":"星球")+(after?"改派后":"改派前");
            if(a.Members!=(System.Numerics.BigInteger.One<<Size)-1)kind+="@"+a.Members;
            string receipts=string.Join("|",lanes.Select((l,i)=>l==null?"":(a.Members&(System.Numerics.BigInteger.One<<i))==0?l.SnapshotStamp():l.SafeStamp()).ToArray());
            var active=suspendedFile??SaveLoader.GetActiveSaveFilePath();
            if(info[4]!=kind || info[5]!=Epoch.ToString("N") || info[6]!=Branch || info[2]!=Token(key,kind) ||
                info[7]!=receipts || info[8].Length!=32 || !Mark.FourHistory.EndsWith(info[8],StringComparison.Ordinal) ||
                !File.Exists(active) || Digest(active)!=info[3] || CheckFile(Guid.ParseExact(LocalId,"N"),path)==null ||
                (a.World>=0 && SeatOf(Mark,a.World)!=(after?a.To:a.From)))throw new IOException("改派档或交割记录已变化，请重新匹配");
            return path;
        }
        private string suspendedFile;
        private bool RetryableAssignment {
            get{return change!=null && change.World>=-1 && change.Phase>=2 && change.Local>=1 &&
                !change.Finished && (!change.Modified || change.Local>=2) && PlainPath(AssignmentFile(change.Id));}
        }
        private bool SuspendAssignment(Assignment a){
            if(a!=change || damaged || !RetryableAssignment)return false;
            suspendedFile=a.File??Path.Combine(Groups,a.Id.ToString("N")+".sav");
            return true;
        }
        private void ResumeAssignment(Assignment order){
            if(change!=null || restoring || recovering || blocked || !PlainPath(Guard))return;
            try{
                var g=File.ReadAllLines(Guard);
                if(g.Length!=3)return;
                bool finished=g[0]=="A" && order!=null && order.Phase>=3 && g[1]==Branch && g[2]==order.Id.ToString("N");
                if(!finished && (g[0]!="P" || g[2]!=Branch))return;
                Guid id=finished?order.Id:Guid.ParseExact(g[1],"N");
                if(!PlainPath(AssignmentFile(id)))return; // older assignments still use matching
                string hash;var a=AssignmentRecord(id,out hash);
                if(order!=null && (order.Id!=id || order.Before!=a.Before || order.From!=a.From || order.To!=a.To ||
                    order.World!=a.World || order.Ship!=a.Ship))throw new IOException("改派指令不匹配");
                // A pre-save, without the owner's phase-2 decision, cannot start a transfer.
                if(a.Phase==1 && order==null)return;
                bool after=Epoch==id;
                if(!after && (finished || Epoch!=a.Before || File.Exists(Path.Combine(Groups,After(id).ToString("N")+".sav.ok"))))
                    throw new IOException("改派档或交割记录已变化，请重新匹配");
                var path=AssignmentCheckpoint(a,after);
                a.Phase=order==null?a.Phase:order.Phase;
                a.Local=after?(me==a.To?3:2):1;
                if(a.Local>a.Phase || (!after && (a.Phase>=4 || a.Phase==3 && me!=a.To)))throw new IOException("改派保存次序不符");
                if(!finished && (after && me==a.From || me==0 && a.Phase==3)){
                    var data=AssignmentFile(id)+".bin";
                    if(!PlainPath(data) || new FileInfo(data).Length>OwnerStream.PackedLimit ||
                       new FileInfo(data).Length==0 || hash.Length!=64)throw new IOException("改派保存不完整");
                    a.Data=File.ReadAllBytes(data);
                    if(AssignmentHash(a.Data)!=hash)throw new IOException("改派校验不符");
                    a.Hash=PairRoom.OwnerHash(a.Data);a.Read=a.Data.Length;
                }
                // A crash between copying the after-save and sealing its receipt
                // can leave a partial .sav. Preserve it, but never vote from it.
                if(!after){
                    var orphan=Path.Combine(Groups,After(id).ToString("N")+".sav");
                    if(PlainPath(orphan) && !File.Exists(orphan+".ok")){
                        File.Move(orphan,Path.Combine(Groups,Guid.NewGuid().ToString("N")+".unsealed"));
                        Debug.LogWarning("[Galaxy Four] retained unsealed assignment save "+id);
                    }
                }
                if(after){a.Modified=true;a.File=path;}
                else if(Participant(a)!=null)Participant(a).BeginAssignment(a,me==a.From,true);
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                a.AwaitOrder=me!=0 && order==null;
                a.Last=Time.realtimeSinceStartup;change=a;next=0;
                Debug.Log("[Galaxy Four] resuming assignment "+id+" P"+(me+1)+" phase="+a.Phase+" local="+a.Local);
                Show("改派待核对，请参与本次改派的玩家重连。一致后自动补确认。");
            }catch(Exception e){
                Debug.LogWarning("[Galaxy Four] assignment recovery skipped "+e.Message);
                SafetyAlert("改派档或交割记录已变化，请重新匹配");
            }finally{suspendedFile=null;}
        }
        // A lost phase 5 response must not cause a second import. Only a sealed
        // completed coordinator can repeat the original final order, to a saved seat.
        private bool ReplyFinished(Guid id,int local,int seat,int serial,BinaryReader r,BinaryWriter w){
            if(me!=0 || id!=Epoch || id==Guid.Empty || local<2 || local>4 || !PlainPath(Guard))return false;
            var g=File.ReadAllLines(Guard);
            if(g.Length!=3 || g[0]!="A" || g[1]!=Branch || g[2]!=id.ToString("N"))return false;
            string hash;var a=AssignmentRecord(id,out hash);
            if((a.Members&(System.Numerics.BigInteger.One<<seat))==0 || (local!=4 && local!=(seat==a.To?3:2)))return false;
            var info=Inspect(After(id).ToString("N"));
            if(info[5]!=id.ToString("N") || info[6]!=Branch)return false;
            AddOffer(r,a,seat);
            if(r.ReadBoolean() || r.BaseStream.Position!=r.BaseStream.Length)return false;
            w.Write((byte)3);w.Write(serial);a.Header(w);w.Write(local==4?5:4);
            WriteOffer(w,seat==a.To?a.SourceOffer:a.TargetOffer);w.Write(false);
            return true;
        }
        private void ReleaseAssignmentBytes(Assignment a){
            try{
                var path=AssignmentFile(a.Id)+".bin";
                if(PlainPath(path))File.Delete(path);
            }catch(Exception ex){Debug.LogWarning("[Galaxy Four] retained handoff "+ex.Message);}
        }
    }
 }
}
