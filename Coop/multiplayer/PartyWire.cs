using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Collections.Generic;

namespace GalaxyCoop.Native
{
    // A fixed-size header rejects stale rooms before decoding a command. Neither
    // the TCP wire payload nor a Steam packet supplies the authenticated sender.
    internal sealed class PartyWire
    {
        internal enum Op:byte {Join=1, Range, Pick, Confirm, Subscribe, Publish, Pull, Status, Knowledge, Leave, SendPart, ReadPart, Depart, Arrive}
        private const int Magic=0x3454474f;
        private const int Schema=2;
        internal const int Max=120*1024;
        internal const int Piece=96*1024;
        private sealed class Upload{
            internal int World,Epoch,Version,Total;
            internal MemoryStream Bytes=new MemoryStream();
        }
        private readonly Dictionary<Guid,Upload> pending=new Dictionary<Guid,Upload>();
        private readonly PartyRoute room;
        private readonly Dictionary<Guid,Guid> leases=new Dictionary<Guid,Guid>();
        private readonly Dictionary<Guid,System.DateTime> seen=new Dictionary<Guid,System.DateTime>();
        internal PartyWire(PartyRoute room){this.room=room;}
        internal static byte[] Request(Guid branch,Guid lease,Op action,int revision,Action<BinaryWriter> body){
            using(var s=new MemoryStream())using(var b=new BinaryWriter(s)){
                b.Write(Magic);b.Write(Schema);b.Write(WorldProtocol.Build);b.Write(PairProtocol.Profile);
                b.Write(branch.ToByteArray());b.Write(lease.ToByteArray());b.Write((byte)action);b.Write(revision);
                if(body!=null)body(b);
                if(s.Length>Max)throw new InvalidDataException("四人消息超长");
                return s.ToArray();
            }
        }
        private static void End(BinaryReader r){
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("消息尾部多余数据");
        }
        private static int[] IndexSet(BinaryReader r){
            int count=r.ReadUInt16();
            if(count>16384 || count*4>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException("知识目录长度异常");
            var list=new int[count];
            for(int i=0;i<count;i++)list[i]=r.ReadInt32();
            return list;
        }
        internal void Expire(System.DateTime now){
            foreach(var id in seen.Where(kv=>(now-kv.Value).TotalSeconds>30).Select(kv=>kv.Key).ToArray()){
                room.Disconnect(id);pending.Remove(id);seen.Remove(id);leases.Remove(id);
            }
        }
        internal byte[] Handle(Guid authenticated,byte[] request,System.DateTime now){
            try{
                if(request==null || request.Length>Max || authenticated==Guid.Empty || authenticated==room.Host)throw new InvalidDataException("无效四人通道");
                Expire(now);
                using(var r=new BinaryReader(new MemoryStream(request,false),new UTF8Encoding(false,true)))
                using(var result=new MemoryStream())using(var w=new BinaryWriter(result)){
                    if(r.ReadInt32()!=Magic || r.ReadInt32()!=Schema || r.ReadInt32()!=WorldProtocol.Build ||
                        r.ReadUInt64()!=PairProtocol.Profile || new Guid(r.ReadBytes(16))!=room.Branch)
                        throw new InvalidDataException("房间、分支或游戏版本不匹配");
                    var lease=new Guid(r.ReadBytes(16));
                    var op=(Op)r.ReadByte();int revision=r.ReadInt32();
                    Guid current;
                    bool known=leases.TryGetValue(authenticated,out current);
                    if(op==Op.Join){
                        byte packs=r.ReadByte();End(r);
                        if(lease==Guid.Empty || (known && current!=lease))throw new InvalidDataException("原连接尚未到期");
                        room.Join(authenticated,packs);leases[authenticated]=lease;
                    }else{
                        if(!known || current!=lease || !room.Present(authenticated))throw new InvalidDataException("连接已过期");
                    }
                    w.Write(true);
                    byte[] data=null;
                    switch(op){
                    case Op.Join:case Op.Status:End(r);break;
                    case Op.Leave:
                        End(r);pending.Remove(authenticated);leases.Remove(authenticated);seen.Remove(authenticated);room.Disconnect(authenticated);break;
                    case Op.Range:{
                        int min=r.ReadInt32(),max=r.ReadInt32();End(r);room.Range(authenticated,revision,min,max);break;}
                    case Op.Pick:{
                        int world=r.ReadInt32();string starter=r.ReadString();
                        int[] crew={r.ReadInt32(),r.ReadInt32(),r.ReadInt32()};End(r);
                        room.Pick(authenticated,revision,world,starter,crew);break;}
                    case Op.Confirm:End(r);room.Confirm(authenticated,revision);break;
                    case Op.Subscribe:{
                        int world=r.ReadInt32();byte on=r.ReadByte();End(r);
                        if(on>1)throw new InvalidDataException("订阅标志不正确");
                        room.Subscribe(authenticated,world,on!=0);break;}
                    case Op.Publish:{
                        int world=r.ReadInt32(),epoch=r.ReadInt32(),version=r.ReadInt32();
                        byte[] frame=r.ReadBytes((int)(r.BaseStream.Length-r.BaseStream.Position));
                        room.Publish(authenticated,world,epoch,version,frame);break;}
                    case Op.Pull:{
                        int world=r.ReadInt32(),epoch=r.ReadInt32(),after=r.ReadInt32();End(r);
                        data=room.Pull(authenticated,world,epoch,after);
                        if(data.Length>Max-32)throw new InvalidDataException("需要分块读取大型订阅");break;}
                    case Op.SendPart:{
                        int world=r.ReadInt32(),epoch=r.ReadInt32(),version=r.ReadInt32(),total=r.ReadInt32(),offset=r.ReadInt32();
                        int n=(int)(r.BaseStream.Length-r.BaseStream.Position);
                        room.CanPublish(authenticated,world,epoch,version);
                        if(total<=0 || total>64*1024*1024 || offset<0 || offset>=total || n!=Math.Min(total-offset,Piece))
                            throw new InvalidDataException("分片无效");
                        if(offset==0)pending[authenticated]=new Upload{World=world,Epoch=epoch,Version=version,Total=total};
                        Upload u;
                        if(!pending.TryGetValue(authenticated,out u) || u.World!=world || u.Version!=version || u.Epoch!=epoch ||
                            u.Total!=total || u.Bytes.Length!=offset)throw new InvalidDataException("分片顺序异常");
                        u.Bytes.Write(r.ReadBytes(n),0,n);
                        if(u.Bytes.Length==total){
                            room.Publish(authenticated,world,epoch,version,u.Bytes.ToArray());
                            pending.Remove(authenticated);
                        }
                        break;}
                    case Op.ReadPart:{
                        int world=r.ReadInt32(),epoch=r.ReadInt32(),after=r.ReadInt32(),expected=r.ReadInt32(),offset=r.ReadInt32();
                        End(r);int total,version;
                        var chunk=room.ReadPart(authenticated,world,epoch,after,expected,offset,Piece,out total,out version);
                        using(var ms=new MemoryStream())using(var b=new BinaryWriter(ms)){
                            b.Write(total);b.Write(version);b.Write(chunk);data=ms.ToArray();
                        }
                        break;}
                    case Op.Depart:{
                        Guid id=new Guid(r.ReadBytes(16)),saved=new Guid(r.ReadBytes(16));
                        int start=r.ReadInt32(),epoch=r.ReadInt32(),end=r.ReadInt32(),targetEpoch=r.ReadInt32();
                        byte[] digest=r.ReadBytes(32);byte crewed=r.ReadByte();
                        if(crewed>1)throw new InvalidDataException("未知交割类型");
                        var tech=IndexSet(r);var cells=IndexSet(r);End(r);
                        if(crewed==0 && (tech.Length!=0 || cells.Length!=0))throw new InvalidDataException("货运不携带知识目录");
                        bool changed=room.Depart(authenticated,id,start,epoch,end,targetEpoch,saved,digest,crewed!=0,tech,cells);
                        data=new[]{(byte)(changed?1:0)};break;}
                    case Op.Arrive:{
                        Guid id=new Guid(r.ReadBytes(16)),saved=new Guid(r.ReadBytes(16));
                        byte[] digest=r.ReadBytes(32);
                        var tech=IndexSet(r);var cells=IndexSet(r);End(r);
                        bool changed=room.Arrive(authenticated,id,saved,digest,tech,cells);
                        data=new[]{(byte)(changed?1:0)};break;}
                    case Op.Knowledge:{
                        Guid id=new Guid(r.ReadBytes(16));End(r);
                        var pair=room.Knowledge(authenticated,id);
                        data=BitConverter.GetBytes(pair[0]).Concat(BitConverter.GetBytes(pair[1])).ToArray();break;}
                    default:throw new InvalidDataException("未知四人事件");
                    }
                    if(op!=Op.Leave)seen[authenticated]=now;
                    w.Write(room.Revision);w.Write(room.Count);w.Write(room.Common);w.Write(room.Started);
                    if(data!=null)w.Write(data);
                    return result.ToArray();
                }
            }catch(Exception e){
                if(!(e is IOException || e is ArgumentException || e is InvalidDataException || e is FormatException))throw;
                using(var b=new MemoryStream())using(var w=new BinaryWriter(b)){
                    w.Write(false);w.Write(e.Message);return b.ToArray();
                }
            }
        }
    }
    // Three private invitation channels isolate the one pending request per
    // RoomServer. A blocked or disconnected peer cannot replace another's slot.
    internal sealed class PartyListener:IDisposable
    {
        internal readonly Guid Player;
        private readonly RoomServer listener;
        private readonly PartyWire wire;
        internal PartyListener(PartyWire wire,Guid player,IPAddress ip,int port,string key){
            this.wire=wire;Player=player;
            listener=new RoomServer(ip,key,PartyWire.Max,port);
        }
        internal int Port {get{return listener.BoundPort;}}
        internal void Tick(System.DateTime now){wire.Expire(now);listener.Tick(bytes=>wire.Handle(Player,bytes,now));}
        public void Dispose(){listener.Dispose();}
    }
}
