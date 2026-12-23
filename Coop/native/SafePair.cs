using System;
using System.IO;
using System.Text;

namespace GalaxyCoop.Native
{
    // An identifier for the local recovery file and the two persisted directions.
    // Paths, operating system usernames and save contents stay on this computer.
    internal sealed class SafePair
    {
        internal int Sent,Received;
        internal Guid Id,Previous,Receipt;
        internal bool Replay;
        internal string Token;
        private void Check(){
            if(Sent<0 || Received<0 || (Sent==0)!=(Id==Guid.Empty) ||
                (Sent<=1)!=(Previous==Guid.Empty) || (Received==0)!=(Receipt==Guid.Empty) ||
                (Id!=Guid.Empty && Id==Previous) || (Replay && Sent==0) ||
                Token==null || (Token.Length==0 && (Sent!=0 || Received!=0)) ||
                (Token.Length!=0 && (Token.Length!=12 || !Array.TrueForAll(Token.ToCharArray(),Uri.IsHexDigit))))
                throw new InvalidDataException("安全档记录不完整，请检查存档与恢复");
        }
        internal byte[] Encode(){
            Check();
            using(var s=new MemoryStream())
            using(var w=new BinaryWriter(s)){
                w.Write(Sent);w.Write(Received);w.Write(Id.ToByteArray());w.Write(Previous.ToByteArray());
                w.Write(Receipt.ToByteArray());w.Write(Replay);w.Write(Encoding.ASCII.GetBytes(Token));
                return s.ToArray();
            }
        }
        internal static SafePair Decode(byte[] data){
            if(data==null || (data.Length!=57 && data.Length!=69) || data[56]>1)
                throw new InvalidDataException("没有收到有效的安全档核对信息");
            using(var r=new BinaryReader(new MemoryStream(data,false))){
                var p=new SafePair{Sent=r.ReadInt32(),Received=r.ReadInt32(),Id=new Guid(r.ReadBytes(16)),
                    Previous=new Guid(r.ReadBytes(16)),Receipt=new Guid(r.ReadBytes(16)),Replay=r.ReadBoolean(),
                    Token=Encoding.ASCII.GetString(r.ReadBytes(data.Length-57))};
                p.Check();return p;
            }
        }
        private static bool Pending(SafePair from,SafePair to){
            if(from.Sent==to.Received && from.Id==to.Receipt)return false;
            if(from.Replay && from.Sent>0 && from.Sent-1==to.Received && from.Previous==to.Receipt)return true;
            throw new InvalidDataException("双方安全档的交割编号不匹配。请各自核对安全档，仍不匹配时共同回档");
        }
        internal bool Compare(SafePair peer){
            Check();peer.Check();
            bool outgoing=Pending(this,peer),incoming=Pending(peer,this);
            return outgoing || incoming;
        }
        internal string Label {
            get{return (Token.Length==0?"无交割记录":Token)+"   发 "+Sent+" / 收 "+Received;}
        }
    }
}
