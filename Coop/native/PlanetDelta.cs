using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace GalaxyCoop.Native
{
    internal static class PlanetDelta
    {
        // Full messages begin with the claim count (0..255). A patch carries a
        // complete crew/claim header and non-overlapping spans of the ONP8 body.
        private const int Magic=0x31444E4F;
        internal static Task<SnapshotCodec.Frame> Pack(byte[] data,int length,int header,byte[] previous,int version)
        {
            if(header<12 || length>SnapshotCodec.Limit || length>data.Length || header>length-16)
                throw new InvalidDataException("星球快照大小异常");
            return Task.Run(()=>{
                int n=length-header;
                var next=new byte[n];
                Buffer.BlockCopy(data,header,next,0,n);
                SnapshotCodec.Frame frame=null;
                if(previous!=null && version>0){
                    using(var stream=new MemoryStream())
                    using(var w=new BinaryWriter(stream)){
                        w.Write(Magic);w.Write(version);w.Write(header);w.Write(n);
                        w.Write(data,0,header);
                        int shared=Math.Min(n,previous.Length);
                        int i=0;
                        while(i<n && stream.Length<length){
                            // Skip unchanged runs in 32-byte groups without changing the OND1 span format.
                            while(i<=shared-32 &&
                                BitConverter.ToInt64(next,i)==BitConverter.ToInt64(previous,i) &&
                                BitConverter.ToInt64(next,i+8)==BitConverter.ToInt64(previous,i+8) &&
                                BitConverter.ToInt64(next,i+16)==BitConverter.ToInt64(previous,i+16) &&
                                BitConverter.ToInt64(next,i+24)==BitConverter.ToInt64(previous,i+24))i+=32;
                            while(i<shared && next[i]==previous[i])i++;
                            if(i==n)break;
                            int start=i,last=i++;
                            // Absorb short gaps that would cost more than another span header.
                            while(i<shared && i-last<=8){
                                if(next[i]!=previous[i])last=i;
                                i++;
                            }
                            i=(i>=shared && n>shared)?n:last+1;
                            w.Write(start);w.Write(i-start);w.Write(next,start,i-start);
                        }
                        if(stream.Length<length){
                            frame=SnapshotCodec.Compress(stream.GetBuffer(),(int)stream.Length,data,length);
                            frame.Delta=true;
                            if(stream.Length>length/8){
                                var full=SnapshotCodec.Compress(data,length,data,length);
                                if(full.Bytes.Length<=frame.Bytes.Length)frame=full;
                            }
                        }
                    }
                }
                if(frame==null)frame=SnapshotCodec.Compress(data,length,data,length);
                frame.Next=next;
                return frame;
            });
        }
        internal static byte[] Restore(byte[] packet,byte[] previous,int version)
        {
            if(BitConverter.ToInt32(packet,0)!=Magic)return packet;
            using(var stream=new MemoryStream(packet,false))
            using(var r=new BinaryReader(stream)){
                r.ReadInt32();
                if(previous==null || version<=0 || r.ReadInt32()!=version)
                    throw new InvalidDataException("订阅基准版本不匹配，请重新连接");
                int header=r.ReadInt32(),n=r.ReadInt32();
                if(header<12 || header>packet.Length-16 || n<16 || n>SnapshotCodec.Limit-header)
                    throw new InvalidDataException("星球增量长度错误");
                var output=new byte[header+n];
                Buffer.BlockCopy(packet,16,output,0,header);
                Buffer.BlockCopy(previous,0,output,header,Math.Min(previous.Length,n));
                stream.Position+=header;
                int end=0;
                while(stream.Position<stream.Length){
                    if(stream.Length-stream.Position<8)throw new InvalidDataException("星球增量截断");
                    int start=r.ReadInt32(),count=r.ReadInt32();
                    if(start<end || start>=n || count<=0 || count>n-start || count>stream.Length-stream.Position ||
                        start>Math.Max(end,previous.Length))throw new InvalidDataException("星球增量越界或重叠");
                    Buffer.BlockCopy(packet,(int)stream.Position,output,header+start,count);
                    stream.Position+=count;end=start+count;
                }
                if(n>Math.Max(previous.Length,end))throw new InvalidDataException("星球增量缺失尾部");
                return output;
            }
        }
    }

    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            private sealed class Basis
            {
                internal int Version;
                internal byte[] Body;
            }
            private readonly Dictionary<int,Basis> bases=new Dictionary<int,Basis>();
            private int cacheBytes,headerBytes,deltaCount,fullCount;
            private void TrackBasis(SnapshotCodec.Frame frame)
            {
                Basis old;
                if(bases.TryGetValue(publishingWorld,out old)){
                    bases.Remove(publishingWorld);cacheBytes-=old.Body.Length;
                }
                // Bound session-only memory. Uncached worlds use complete transfers.
                if(cacheBytes+frame.Next.Length<=2*SnapshotCodec.Limit){
                    bases.Add(publishingWorld,new Basis{Version=publishingVersion,Body=frame.Next});
                    cacheBytes+=frame.Next.Length;
                }
                if(frame.Delta)deltaCount++;else fullCount++;
            }
            private Task<byte[]> UnpackPlanet(int world,byte[] data,byte[] hash)
            {
                int version=ReceivedVersion(world);
                byte[] previous;
                if(world==RemoteWorld)previous=replica.Latest;
                else replica.Snapshots.TryGetValue(world,out previous);
                return Task.Run(()=>SnapshotCodec.Decode(data,hash,previous,version));
            }
        }
    }
}
