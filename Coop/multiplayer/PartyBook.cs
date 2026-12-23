using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace GalaxyCoop.Native
{
    // Room records only. Never write remote payloads, unauthenticated seat names or
    // connection credentials to the game save. The caller must pin Head in its own
    // safe-save metadata. A different tip is a fork, not permission to truncate.
    internal sealed partial class PartyRoute
    {
        private enum Entry:byte {Start=1,Claim,Move,Depart,Arrive}
        private Book book;
        internal byte[] Head {get{return (byte[])book.Hash.Clone();}}
        private sealed class Book
        {
            internal byte[] Hash=new byte[32];
            private readonly string path;
            internal long Length;
            internal Book(string file){path=file;}
            internal static byte[] Sum(byte[] row){
                using(var sha=SHA256.Create())return sha.ComputeHash(row);
            }
            internal void Append(Entry op,Action<BinaryWriter> write){
                byte[] row;
                using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
                    w.Write(Hash);w.Write((byte)op);write(w);row=stream.ToArray();
                }
                Need(row.Length<=160*1024,"交割目录超长");
                var hash=Sum(row);
                using(var f=new FileStream(path,Length==0?FileMode.CreateNew:FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                using(var w=new BinaryWriter(f)){
                    Need(f.Length==Length,"四人记录长度改变");
                    if(Length!=0){
                        f.Position=Length-32;
                        var buf=new byte[32];
                        Need(f.Read(buf,0,32)==32 && Hash.SequenceEqual(buf),"四人记录分叉");
                    }
                    w.Write(row.Length);w.Write(row);w.Write(hash);w.Flush();f.Flush(true);
                }
                Length+=row.Length+36;Hash=hash;
            }
        }
        internal void BeginBook(string file){
            Need(book==null && Started && Count==Capacity && online.Count==Count && journal.Count==0 &&
                worlds.Count==Count && worlds.Values.All(b=>b.Epoch==1),"只能在四人共同开局后建立记录");
            var next=new Book(file);
            next.Append(Entry.Start,w=>{
                w.Write(0x31425447);w.Write(WorldProtocol.Build);w.Write(PairProtocol.Profile);
                w.Write(Branch.ToByteArray());w.Write(Host.ToByteArray());
                w.Write(Minimum);w.Write(Maximum);w.Write(Revision);
                foreach(var s in members.Values.OrderByDescending(s=>s.Player==Host).ThenBy(s=>s.Player)){
                    w.Write(s.Player.ToByteArray());w.Write(s.Packs);w.Write(s.Home);w.Write(s.Starter);
                    foreach(int n in s.Crew)w.Write(n);
                }
            });
            book=next;
        }
        private void SaveDelivery(Delivery t){
            if(book==null){persist(t);return;}
            book.Append(t.Complete?Entry.Arrive:Entry.Depart,w=>{
                w.Write(t.Id.ToByteArray());w.Write((t.Complete?t.To:t.From).ToByteArray());
                w.Write((t.Complete?t.Arrival:t.Departure).ToByteArray());w.Write(t.Digest);
                if(!t.Complete){
                    w.Write(t.Start);w.Write(t.SourceEpoch);w.Write(t.End);w.Write(t.TargetEpoch);
                }
                w.Write(t.Crewed);
                if(t.Crewed)foreach(var set in t.Complete?new[]{t.TargetTech,t.TargetMap}:new[]{t.SourceTech,t.SourceMap}){
                    w.Write((ushort)set.Length);foreach(int n in set)w.Write(n);
                }
            });
        }
        private static int[] Indices(BinaryReader r){
            int n=r.ReadUInt16();Need(n<=16384,"四人交割目录损坏");
            var ids=new int[n];for(int i=0;i<n;i++)ids[i]=r.ReadInt32();return ids;
        }
        private static Guid Id(BinaryReader r){return new Guid(r.ReadBytes(16));}
        internal static PartyRoute ResumeBook(string path,Guid host,Guid branch,byte[] expected,Func<int,int,int> distance){
            Need(expected!=null && expected.Length==32 && distance!=null,"缺少四人档记录摘要或星图");
            var src=new Book(path);
            PartyRoute room=null;
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var input=new BinaryReader(f)){
                while(f.Position<f.Length){
                    int length=input.ReadInt32();
                    Need(length>=33 && length<=160*1024 && f.Length-f.Position>=length+32,"四人记录不完整");
                    var row=input.ReadBytes(length);var hash=input.ReadBytes(32);
                    Need(Book.Sum(row).SequenceEqual(hash),"四人记录校验失败");
                    using(var r=new BinaryReader(new MemoryStream(row,false))){
                        Need(src.Hash.SequenceEqual(r.ReadBytes(32)),"四人记录顺序异常");
                        var op=(Entry)r.ReadByte();
                        if(room==null){
                            Need(op==Entry.Start && r.ReadInt32()==0x31425447 && r.ReadInt32()==WorldProtocol.Build &&
                                r.ReadUInt64()==PairProtocol.Profile && Id(r)==branch && Id(r)==host,"四人存档分支、房主或版本不符");
                            int min=r.ReadInt32(),max=r.ReadInt32(),revision=r.ReadInt32();
                            for(int i=0;i<Capacity;i++){
                                var seat=Id(r);byte packs=r.ReadByte();
                                if(i==0){
                                    Need(seat==host,"四人房主不符");
                                    room=new PartyRoute(host,branch,packs,t=>{});
                                    room.Range(host,room.Revision,min,max);
                                }else room.Join(seat,packs);
                                room.Pick(seat,room.Revision,r.ReadInt32(),r.ReadString(),
                                    new[]{r.ReadInt32(),r.ReadInt32(),r.ReadInt32()});
                            }
                            Need(revision>=room.Revision,"四人开局版本异常");room.Revision=revision;
                            foreach(var seat in room.members.Keys)room.Confirm(seat,revision);
                            room.Start(host,revision,distance);
                        }else if(op==Entry.Claim)room.Claim(Id(r),r.ReadInt32());
                        else if(op==Entry.Move)room.CommitMove(host,r.ReadInt32(),r.ReadInt32(),Id(r),Id(r),Id(r),Id(r));
                        else if(op==Entry.Depart || op==Entry.Arrive){
                            Guid tx=Id(r),actor=Id(r),saved=Id(r);byte[] digest=r.ReadBytes(32);
                            int start=0,se=0,end=0,te=0;
                            if(op==Entry.Depart){start=r.ReadInt32();se=r.ReadInt32();end=r.ReadInt32();te=r.ReadInt32();}
                            byte crew=r.ReadByte();Need(crew<=1,"四人交割类型异常");
                            var tech=crew==1?Indices(r):null;var map=crew==1?Indices(r):null;
                            Need(op==Entry.Depart?room.Depart(actor,tx,start,se,end,te,saved,digest,crew==1,tech,map):
                                room.journal.ContainsKey(tx) && room.journal[tx].Crewed==(crew==1) && room.Arrive(actor,tx,saved,digest,tech,map),
                                "四人交割记录重复或类型不符");
                        }else throw new InvalidDataException("未知四人记录");
                        Need(r.BaseStream.Position==row.Length,"四人记录存在多余数据");
                    }
                    src.Hash=hash;
                }
                src.Length=f.Length;
            }
            Need(room!=null && expected.SequenceEqual(src.Hash),"四人存档与交割记录分叉");
            room.online.Clear();room.online.Add(host);
            foreach(var body in room.worlds.Values)body.Subscribers.Clear();
            room.book=src;return room;
        }
    }
}
