using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace GalaxyCoop.Native
{
    // Entries are ordered by the writer's own generation, not by a shared clock.
    internal sealed class HistoryOffer
    {
        internal sealed class Item{
            internal Guid Id;
            internal string Key;
            internal int Cycle;
        }
        internal SafePair Live;
        internal bool Search;
        internal List<Item> Rows=new List<Item>();
        internal byte[] Write(){
            using(var s=new MemoryStream())
            using(var w=new BinaryWriter(s)){
                var b=Live.Encode();
                w.Write((byte)b.Length);w.Write(b);w.Write(Search);w.Write((byte)Rows.Count);
                foreach(var i in Rows){w.Write(i.Id.ToByteArray());w.Write(i.Key);w.Write(i.Cycle);}
                return s.ToArray();
            }
        }
        internal static HistoryOffer Read(byte[] data){
            if(data==null || data.Length>2048)throw new InvalidDataException("缺少安全档核对信息");
            using(var r=new BinaryReader(new MemoryStream(data,false))){
                var result=new HistoryOffer{Live=SafePair.Decode(r.ReadBytes(r.ReadByte()))};
                int flag=r.ReadByte(),count=r.ReadByte();
                if(flag>1 || count>12)throw new InvalidDataException("安全档数量无效");
                result.Search=flag==1;
                for(int n=0;n<count;n++){
                    var item=new Item{Id=new Guid(r.ReadBytes(16)),Key=r.ReadString(),Cycle=r.ReadInt32()};
                    if(item.Id==Guid.Empty || result.Rows.Any(x=>x.Id==item.Id) || item.Key.Length!=64 ||
                        item.Key.Any(c=>!Uri.IsHexDigit(c)) || item.Cycle<0)throw new InvalidDataException("安全档摘要不完整");
                    result.Rows.Add(item);
                }
                if(r.BaseStream.Position!=data.Length)throw new InvalidDataException("安全档信息多余");
                return result;
            }
        }
        internal static Item[] Select(HistoryOffer host,HistoryOffer guest){
            // The shortest worst rollback wins. Both ends break ties in host order.
            return (from h in host.Rows.Select((v,n)=>new{v,n})
                    from g in guest.Rows.Select((v,n)=>new{v,n})
                    where h.v.Key==g.v.Key
                    orderby Math.Max(h.n,g.n),h.n+g.n,h.n
                    select new[]{h.v,g.v}).FirstOrDefault();
        }
    }
}
