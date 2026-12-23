using System;
using System.IO;
using System.IO.Compression;

namespace GalaxyCoop.Native
{
    // Same Deflate payload as saved legacy handoffs. Keep the compressed bytes
    // for durable replay, stream the raw sections once in each direction.
    internal static class OwnerStream
    {
        internal const int RawLimit=512*1024*1024, PackedLimit=256*1024*1024;
        internal const int SceneLimit=RawLimit;
        private sealed class Sink:MemoryStream
        {
            public override void Write(byte[] buffer,int offset,int count){
                if(count>PackedLimit-Position)throw new InvalidDataException("交接压缩后超过 256 MiB，已停止交接");
                base.Write(buffer,offset,count);
            }
        }
        private sealed class BoundedZip:DeflateStream
        {
            private long total;
            internal BoundedZip(Stream stream,CompressionMode mode):base(stream,mode,true){}
            public override void Write(byte[] buffer,int offset,int count){
                if(count>RawLimit-total)throw new InvalidDataException("交接原始数据超过 512 MiB，已停止交接");
                total+=count;base.Write(buffer,offset,count);
            }
            public override int Read(byte[] buffer,int offset,int count){
                int n=base.Read(buffer,offset,count);
                total+=n;
                if(total>RawLimit)throw new InvalidDataException("交接解压超过 512 MiB");
                return n;
            }
        }
        internal static byte[] Pack(Action<BinaryWriter> write){
            using(var s=new Sink()){
                using(var zip=new BoundedZip(s,CompressionMode.Compress))
                using(var w=new BinaryWriter(zip))write(w);
                if(s.Length==0 || s.Length>PackedLimit)throw new InvalidDataException("交接压缩长度错误");
                return s.ToArray();
            }
        }
        internal sealed class Reader:BinaryReader
        {
            internal Reader(byte[] bytes):base(new BoundedZip(new MemoryStream(bytes,false),CompressionMode.Decompress)){
                if(bytes.Length==0 || bytes.Length>PackedLimit)throw new InvalidDataException("交接压缩长度错误");
            }
            public override byte[] ReadBytes(int count){
                if(count<0 || count>RawLimit)throw new InvalidDataException("交接段长度错误");
                var bytes=base.ReadBytes(count);
                if(bytes.Length!=count)throw new EndOfStreamException("交接数据不完整");
                return bytes;
            }
            internal byte[] Section(int max){
                int length=ReadInt32();
                if(length<=0 || length>max)throw new InvalidDataException("交接段长度异常");
                return ReadBytes(length);
            }
            internal string Key(){
                int length=ReadByte();
                if(length==0 || length>80)throw new InvalidDataException("交接标识长度异常");
                return System.Text.Encoding.ASCII.GetString(ReadBytes(length));
            }
        }
    }
}
