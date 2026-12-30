using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        private const int ReplicaMagic115=0x52503115, ReplicaLimit115=SnapshotCodec.Limit;
        private sealed class Packet115 {
            internal int Group,Provider;
            internal bool Restored;
            internal Stamp115 Stamp;
            internal byte[] Packed,Hash;
        }
        private sealed class Source115 {
            internal float Until;
            internal byte[] Wire;
            internal int Offset;
            internal bool Done;
            internal readonly List<Packet115> Parts=new List<Packet115>();
        }
        private sealed class Survey115 {
            internal Guid Id;
            internal int World,Owner;
            internal string Generation;
            internal float Until;
            internal readonly Dictionary<int,Source115> Donors=new Dictionary<int,Source115>();
            internal readonly List<Packet115> Best=new List<Packet115>();
        }
        private Survey115 survey115;
        private sealed partial class Pipe {
            internal Guid Plan115;
            internal byte[] Delivery115;
            internal int Wanted115;
            internal Stamp115 Target115;
        }
        private sealed class Choice115 {
            internal Guid Id;
            internal int World,Group;
            internal string Key;
            internal Packet115 A,B;
        }
        private Choice115 reviewCopies115;
        private readonly Dictionary<string,bool> choices115=new Dictionary<string,bool>();
        private static void PutPart115(BinaryWriter w,byte[] b){w.Write(b.Length);w.Write(b);}
        private static byte[] Part115(BinaryReader r,int limit){
            int size=r.ReadInt32();
            if(size<1 || size>limit || size>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException();
            return r.ReadBytes(size);
        }
        private static byte[] Bundle115(Guid token,int id,List<Packet115> parts){
            if(parts.Count==0)return null;
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write(token.ToByteArray());w.Write(id);w.Write((byte)parts.Count);
                foreach(var p in parts){
                    w.Write(p.Group);w.Write(p.Provider);PutPart115(w,p.Stamp.Encode());
                    w.Write(p.Hash);PutPart115(w,p.Packed);
                    if(s.Length>ReplicaLimit115)throw new InvalidDataException("星球快照大小异常");
                }
                return s.ToArray();
            }
        }
        private List<Packet115> Unbundle115(byte[] bytes,Guid token,int id,int provider=-1,int owner=-1){
            var result=new List<Packet115>();
            using(var s=new MemoryStream(bytes,false))using(var r=new BinaryReader(s)){
                if(bytes.Length>ReplicaLimit115 || new Guid(r.ReadBytes(16))!=token || r.ReadInt32()!=id)throw new InvalidDataException();
                int n=r.ReadByte();long rawLength=0;
                if(n<1 || n>4)throw new InvalidDataException();
                for(int i=0;i<n;i++){
                    var p=new Packet115{Group=r.ReadInt32(),Provider=r.ReadInt32(),Stamp=Stamp115.Decode(Part115(r,2304)),
                        Hash=r.ReadBytes(32),Packed=Part115(r,ReplicaLimit115)};
                    if(!Stamp115.Groups.Contains(p.Group) || !p.Stamp.Has(p.Group) || result.Any(q=>q.Group==p.Group) ||
                        p.Provider<0 || p.Provider>=Size || p.Stamp.Owner<0 || p.Stamp.Owner>=Size ||
                        (provider>=0 && (p.Provider!=provider || p.Stamp.Owner!=owner || p.Stamp.Live!=(provider==owner))))throw new InvalidDataException();
                    rawLength+=Math.Abs((long)BitConverter.ToInt32(p.Packed,0));
                    if(rawLength>ReplicaLimit115)throw new InvalidDataException();
                    result.Add(p);
                }
                if(s.Position!=s.Length)throw new InvalidDataException();
            }
            return result;
        }
        private byte[] Expand115(Packet115 packet,int world){
            var bytes=SnapshotCodec.Decode(packet.Packed,packet.Hash,null,0);
            if(bytes.Length<17 || BitConverter.ToInt32(bytes,0)!=0x38504E4F || BitConverter.ToInt32(bytes,4)!=world ||
               NativeMod.LocalLife(bytes[16])!=(packet.Stamp.Mask&packet.Group))throw new InvalidDataException("星球订阅图层不一致");
            return bytes;
        }
        private List<Packet115> CaptureParts115(int world){
            var stamp=Describe115(world);
            var list=new List<Packet115>();long total=0;
            foreach(int group in Stamp115.Groups){
                int mask=stamp.Mask&group;if(mask==0)continue;
                var bytes=Codec.CaptureReplica115(world,mask);
                total+=bytes.Length;if(total>ReplicaLimit115)throw new InvalidDataException("星球快照大小异常");
                var f=SnapshotCodec.Compress(bytes,bytes.Length,bytes,bytes.Length);
                list.Add(new Packet115{Stamp=stamp,Provider=me,Group=group,Packed=f.Bytes,Hash=f.Hash});
            }
            Debug.Log("[GT replica] W"+world+" P"+(me+1)+" layers="+stamp.Mask+" source="+stamp.Owner+" t="+stamp.Oldest(56));
            return list;
        }
        private bool Choose115(Guid id,int world,Packet115 incoming,Packet115 existing,out bool use){
            int cmp=Stamp115.Prefer(incoming.Stamp,existing==null?null:existing.Stamp,incoming.Group);
            use=cmp>0;
            if(cmp>=0)return true;
            string key=id.ToString("N")+"/"+incoming.Provider+"/"+existing.Provider+"/"+incoming.Group;
            if(choices115.TryGetValue(key,out use))return true;
            if(reviewCopies115==null){
                reviewCopies115=new Choice115{Id=id,World=world,Group=incoming.Group,Key=key,A=existing,B=incoming};
                SteamLobby.Instance.ShowRelease114();
            }
            return false;
        }
        private string DescribeCopy115(Packet115 packet,int group){
            var stamp=packet.Stamp;float t=stamp.Oldest(group);
            string detail=stamp.Legacy || t<0?LocaleGT.T("旧档，进度未知"):LocaleGT.T("源周期")+" "+(1+(int)t);
            return Player(packet.Provider,11)+" · "+detail+" · "+(stamp.Has(Goods)?LocaleGT.T("含物资"):LocaleGT.T("无物资记录"));
        }
        internal bool DrawChoice115(SteamLobby ui){
            var c=reviewCopies115;if(c==null || me!=0)return false;
            var section=c.Group==7?"地形与流体":c.Group==56?"建筑、管线与库存":c.Group==64?"植物":"动物";
            ui.Caption(new Rect(22,68,494,42),"W"+c.World+" · "+LocaleGT.T("请房主选择改派副本")+" · "+LocaleGT.T(section),2,17);
            ui.Caption(new Rect(24,124,490,75),"副本历史分叉或精度不同。请选择有冲突的部分采用哪份进度，不会合并两份库存。",0,15);
            ui.Caption(new Rect(25,215,492,55),DescribeCopy115(c.A,c.Group),0,15);
            ui.Caption(new Rect(25,275,492,55),DescribeCopy115(c.B,c.Group),0,15);
            ui.Caption(new Rect(25,340,492,56),"未订阅的内容可能缺失。改派前保留本地备份。",2,14);
            bool a=ui.KeyButton(new Rect(18,422,244,42),LocaleGT.T("使用")+" "+Player(c.A.Provider,9));
            bool b=ui.KeyButton(new Rect(272,422,252,42),LocaleGT.T("使用")+" "+Player(c.B.Provider,9),true,true);
            if(a || b){choices115[c.Key]=b;reviewCopies115=null;}
            return true;
        }

        // Query only connected peers. No votes, no dependency on an absent player.
        private void BeginSurvey115(Decision114 d){
            var q=new Survey115{Id=d.Id,World=d.World,Owner=d.From,Generation=Branch};
            q.Best.AddRange(CaptureParts115(d.World));
            // The last recipient might never have joined. Preserve their queued
            // copy for any group not since refreshed from that new owner.
            byte[] cached;string record;Guid last;
            if(d.From!=me && Mark.Takeovers114!=null && Mark.Takeovers114.TryGetValue(d.World,out record) &&
               Guid.TryParseExact(record.Split('/')[0],"N",out last) && Mark.TakeoverCache115!=null &&
               Mark.TakeoverCache115.TryGetValue(d.World,out cached)){
                try{
                    foreach(var packet in Unbundle115(cached,last,d.World)){
                        if(q.Best.Any(p=>p.Group==packet.Group && !p.Stamp.Legacy))continue;
                        Expand115(packet,d.World);
                        packet.Restored=true;packet.Stamp.Live=false;
                        q.Best.RemoveAll(p=>p.Group==packet.Group);
                        q.Best.Add(packet);
                    }
                }catch(Exception error){PairRoom.ViewWarning("cached W"+d.World,error);}
            }
            for(int i=1;i<Size && d.From!=me;i++){
                if(!Online(i) || i==d.To || lanes[i]==null || !lanes[i].replicaPeer115)continue;
                q.Donors[i]=new Source115{Until=Time.realtimeSinceStartup+(LobbyRoute(i)?10:4)};
            }
            survey115=q;assignInfo=LocaleGT.T("正在比较在线玩家的星球副本");
        }
        private bool CompleteSurvey115(Decision114 d){
            var q=survey115;if(q==null || q.Id!=d.Id)return true;
            if(q.Generation!=Branch || SeatOf(Mark,d.World)!=d.From)throw new InvalidDataException("改派中发现存档分支不同");
            foreach(var item in q.Donors){
                var donor=item.Value;
                if(!donor.Done && Online(item.Key) && Time.realtimeSinceStartup<donor.Until)return false;
                if(!donor.Done){donor.Done=true;Debug.LogWarning("[GT replica] unavailable P"+(item.Key+1));}
            }
            foreach(var item in q.Donors){
                var list=item.Value.Parts;
                while(list.Count>0){
                    var candidate=list[0];var prior=q.Best.FirstOrDefault(p=>p.Group==candidate.Group);
                    bool use;if(!Choose115(d.Id,d.World,candidate,prior,out use))return false;
                    if(use){q.Best.Remove(prior);q.Best.Add(candidate);}
                    list.RemoveAt(0);
                }
            }
            q.Best.Sort((a,b)=>a.Group.CompareTo(b.Group));
            if(d.To==me)d.Import.AddRange(q.Best.Where(p=>p.Provider!=me || p.Restored));
            else d.Cache=Bundle115(d.Id,d.World,q.Best);
            Debug.Log("[GT replica] selected W"+d.World+" "+string.Join(" ",q.Best.Select(p=>p.Group+"=P"+(p.Provider+1))));
            survey115=null;return true;
        }
        private void ServeSurvey115(){
            var q=survey115;
            if(me==0 || q==null)return;
            if(Time.realtimeSinceStartup>q.Until || q.Generation!=Branch || instance==Guid.Empty){survey115=null;return;}
            var sender=q.Donors[0];
            if(sender.Done || Applying || decode!=null || change!=null || committing!=null)return;
            try{
                if(SeatOf(Mark,q.World)==q.Owner && !Disputed(q.World) && !Enrolling110(q.World)){
                    var parts=CaptureParts115(q.World);
                    sender.Wire=Bundle115(q.Id,q.World,parts);
                }
            }catch(Exception ex){PairRoom.ViewWarning("survey W"+q.World,ex);}
            sender.Done=true;
        }
        // A survey uses only the optional preview tail and never consumes a
        // receipt. Offset requests on the authenticated host pipe are idempotent.
        private bool WriteSurvey115(BinaryWriter w,int to){
            var q=survey115;Source115 donor;
            if(q==null || !q.Donors.TryGetValue(to,out donor) || (me==0?donor.Done:!donor.Done))return false;
            w.Write((byte)0);w.Write(ReplicaMagic115);w.Write(q.Id.ToByteArray());w.Write(q.World);w.Write(q.Owner);
            w.Write(q.Generation);w.Write(donor.Offset);
            if(me!=0){
                int n=donor.Wire==null?0:donor.Wire.Length;w.Write(n);
                if(n>0)w.Write(donor.Wire,donor.Offset,Math.Min(n-donor.Offset,LobbyRoute(to)?4096:Slice));
            }
            if(me!=0 && (donor.Wire==null || donor.Offset+(LobbyRoute(to)?4096:Slice)>=donor.Wire.Length))survey115=null;
            return true;
        }
        private void ReadSurvey115(BinaryReader r,int from){
            try{
                if(r.ReadInt32()!=ReplicaMagic115 || (me!=0 && (from!=0 || peersOnly)))return;
                var id=new Guid(r.ReadBytes(16));int world=r.ReadInt32(),owner=r.ReadInt32();string branch=r.ReadString();int offset=r.ReadInt32();
                if(id==Guid.Empty || world<0 || world>=255 || owner<0 || owner>=Size || branch!=Branch || offset<0)return;
                var q=survey115;
                if(me!=0){
                    if(r.BaseStream.Position!=r.BaseStream.Length)return;
                    if(q==null || q.Id!=id){
                        if(offset!=0)return;
                        q=survey115=new Survey115{Id=id,World=world,Owner=owner,Generation=branch};
                        q.Donors[0]=new Source115();
                    }
                    var src=q.Donors[0];
                    if(world!=q.World || owner!=q.Owner || (offset!=0 && (src.Wire==null || offset>=src.Wire.Length)))return;
                    src.Offset=offset;q.Until=Time.realtimeSinceStartup+10;next=0;return;
                }
                Source115 dst;
                if(q==null || q.Id!=id || world!=q.World || owner!=q.Owner || !q.Donors.TryGetValue(from,out dst) || dst.Done || offset!=dst.Offset)return;
                int size=r.ReadInt32(),chunk=checked((int)(r.BaseStream.Length-r.BaseStream.Position));
                if(size==0){dst.Done=true;return;}
                if(size<1 || size>ReplicaLimit115 || chunk<1 || chunk>Slice || (long)offset+chunk>size)return;
                if(dst.Wire==null)dst.Wire=new byte[size];
                if(dst.Wire.Length!=size)return;
                r.Read(dst.Wire,offset,chunk);dst.Offset+=chunk;dst.Until=Time.realtimeSinceStartup+12;
                if(dst.Offset==size){
                    dst.Done=true;
                    var list=Unbundle115(dst.Wire,id,world,from,owner);
                    foreach(var part in list)Expand115(part,world);
                    dst.Parts.AddRange(list);dst.Wire=null;
                }
            }catch(Exception error){PairRoom.ViewWarning("survey P"+(from+1),error);}
            finally{r.BaseStream.Position=r.BaseStream.Length;}
        }
        // Only the recipient downloads the selected parts. The compressed copy
        // is saved alongside the host's decision so restarting requires no donor.
        private void SendCopy115(Pipe p,int seat,Decision114 order,BinaryWriter w){
            byte[] cached;
            if(order.To!=seat || Mark.TakeoverCache115==null || !Mark.TakeoverCache115.TryGetValue(order.World,out cached) ||
               cached.Length<16 || new Guid(cached.Take(16).ToArray())!=order.Id){w.Write(-1);return;}
            if(p.Plan115!=order.Id || p.Target115==null){w.Write(0);return;}
            if(p.Delivery115==null){
                var list=Unbundle115(cached,order.Id,order.World);
                var selected=new List<Packet115>();
                foreach(var part in list){
                    var local=new Packet115{Provider=seat,Stamp=p.Target115,Group=part.Group};
                    bool use;
                    if(!Choose115(order.Id,order.World,part,local,out use)){w.Write(0);return;}
                    if(use)selected.Add(part);
                }
                p.Delivery115=Bundle115(order.Id,order.World,selected)??new byte[0];
                Debug.Log("[GT replica] delivery W"+order.World+" P"+(seat+1)+" bytes="+p.Delivery115.Length);
            }
            int offset=p.Wanted115, length=p.Delivery115.Length;
            if(length==0 || offset==length){w.Write(-1);return;}
            if(offset<0 || offset>length)throw new InvalidDataException();
            int n=Math.Min(length-offset,LobbyRoute(seat)?4096:Slice);
            w.Write(length);w.Write(offset);w.Write(p.Delivery115,offset,n);
        }
        private void ReceiveCopy115(Decision114 d,BinaryReader r){
            int size=r.ReadInt32();
            if(size>ReplicaLimit115 || size< -1)throw new InvalidDataException();
            if(d.Ready || applied114){r.BaseStream.Position=r.BaseStream.Length;return;}
            if(size==-1){
                if(r.BaseStream.Position!=r.BaseStream.Length || d.Wire!=null)throw new InvalidDataException();
                d.Ready=true;approved114=true;return;
            }
            if(size==0){next=Time.realtimeSinceStartup+.12f;return;}
            int offset=r.ReadInt32(),n=checked((int)(r.BaseStream.Length-r.BaseStream.Position));
            if(offset!=d.Count || n<1 || n>Slice || offset+n>size)throw new InvalidDataException();
            if(d.Wire==null)d.Wire=new byte[size];
            if(d.Wire.Length!=size)throw new InvalidDataException();
            r.Read(d.Wire,offset,n);d.Count+=n;next=0;
            if(d.Count!=size)return;
            try{
                var list=Unbundle115(d.Wire,d.Id,d.World);
                foreach(var part in list)Expand115(part,d.World);
                d.Import.AddRange(list);
                d.Wire=null;d.Ready=true;approved114=true;
                Debug.Log("[GT replica] received W"+d.World+" parts="+list.Count);
            }catch{d.Wire=null;d.Count=0;throw;}
        }
        private void SaveCopy115(Decision114 d){
            if(me!=0)return;
            Mark.TakeoverCache115=Mark.TakeoverCache115==null?new Dictionary<int,byte[]>():new Dictionary<int,byte[]>(Mark.TakeoverCache115);
            if(d.Cache==null)Mark.TakeoverCache115.Remove(d.World);
            else Mark.TakeoverCache115[d.World]=d.Cache;
        }
        private int readyFrame115;
        private void AdvanceImport115(){
            try{
                if(!Codec.AdvanceReplica115())return;
                if(current114!=null && current114.Import.Count>0){
                    var p=current114.Import[0];
                    Debug.Log("[GT replica] applied W"+current114.World+" group="+p.Group+" provider="+p.Provider);
                    current114.Import.RemoveAt(0);
                    current114.LastProgress=Time.realtimeSinceStartup;
                }
                readyFrame115=Time.frameCount+2;
            }catch(Exception error){
                if(RollbackDecision117(error))return;
                retry114=Time.realtimeSinceStartup+10;
                PairRoom.ViewWarning("apply takeover",error);
                SafetyAlert(LocaleGT.T("改派副本应用失败，已保留原档并等待重试"));
            }
        }
    }
 }
}
