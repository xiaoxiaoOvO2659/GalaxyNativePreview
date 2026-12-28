using System;
using System.IO;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class FourSession
        {
            // A single slot per ordered pair. The producer gets credit only when
            // the previous message has been picked up. This is not a delivery
            // receipt: only the destination's saved ledger can acknowledge cargo.
            internal const int LaneLimit=28*1024;
            private readonly Guid[] epochs=new Guid[OpeningProtocol.SeatCapacity];
            private readonly bool[] writable=new bool[OpeningProtocol.SeatCapacity];
            private byte[,][] mail;
            private void OpenTrade(){epochs[me]=instance;}
            private void CloseTrade(){
                for(int i=0;i<Size;i++)ResetTrade(i,Guid.Empty);
            }
            private void ResetTrade(int seat,Guid nonce){
                DropHosted(seat);
                epochs[seat]=nonce;assignReady[seat]=false;
                inbox[seat].Clear();chatOut[seat].Clear();life[seat]=votes[seat]=0;reports[seat]=null;
                for(int j=0;j<Size;j++)mail[seat,j]=mail[j,seat]=null;
                writable[seat]=false;confirmed[seat]=false;
                if(seat!=me)lanes[seat].ClearLane();
            }
            private static void WriteMail(BinaryWriter w,byte[] data){
                if(data!=null && data.Length>LaneLimit+128)throw new InvalidDataException("交割分片超限");
                w.Write(data==null?0:data.Length);
                if(data!=null)w.Write(data);
            }
            private static byte[] ReadMail(BinaryReader r){
                int n=r.ReadInt32();
                if(n<0 || n>LaneLimit+128 || r.BaseStream.Length-r.BaseStream.Position<n)throw new InvalidDataException("交割分片截断");
                return n==0?null:r.ReadBytes(n);
            }
            // Reserve the subscription slice and every peer header before taking relay credit.
            // Stage in round-robin order but keep the wire in canonical seat order.
            private readonly int[] nextRelay=new int[OpeningProtocol.SeatCapacity];
            private readonly byte[][] stagedRelay=new byte[OpeningProtocol.SeatCapacity][];
            private void StageRelay(BinaryWriter w,int guest){
                int left=PairProtocol.MaxPacket-(int)w.BaseStream.Position-9216-21*Size;
                int start=nextRelay[guest];
                for(int n=0;n<Size;n++){
                    int i=(start+n)%Size;
                    if(i==guest)continue;
                    if(left<LaneLimit+128){nextRelay[guest]=i;return;}
                    byte[] data;
                    if(me==0)data=!Online(i)?null:i==0?lanes[guest].SendLane():mail[i,guest];
                    else data=!writable[i] || epochs[i]==Guid.Empty?null:i==0?lanes[i].SendLane():RelayEnvelope(i);
                    stagedRelay[i]=data;
                    if(data!=null)left-=data.Length;
                }
                nextRelay[guest]=0;
            }
            private void SendToHost(BinaryWriter w){
                Array.Clear(stagedRelay,0,Size);
                StageRelay(w,me);
                for(int j=0;j<Size;j++){
                    if(j==me)continue;
                    w.Write(epochs[j].ToByteArray());
                    WriteMail(w,stagedRelay[j]);stagedRelay[j]=null;
                }
            }
            private void ReadAtHost(int from,BinaryReader r,int senderSize){
                for(int to=0;to<senderSize;to++){
                    if(to==from)continue;
                    var epoch=new Guid(r.ReadBytes(16));
                    var data=ReadMail(r);
                    if(data==null || epochs[to]!=epoch || !Online(to))continue;
                    if(to==0)lanes[from].ReadLane(data);
                    else{
                        // The sender retains its envelope until the destination returns its serial.
                        if(mail[from,to]!=null)continue;
                        mail[from,to]=data;
                    }
                }
            }
            private void SendToGuest(int to,BinaryWriter w){
                Array.Clear(stagedRelay,0,Size);
                StageRelay(w,to);
                for(int from=0;from<Size;from++){
                    if(from==to)continue;
                    bool live=Online(from);
                    w.Write((live?epochs[from]:Guid.Empty).ToByteArray());
                    w.Write(live && mail[to,from]==null);
                    WriteMail(w,live?stagedRelay[from]:null);
                    if(!live || stagedRelay[from]!=null)mail[from,to]=null;
                    stagedRelay[from]=null;
                }
            }
            private void ReadAtGuest(BinaryReader r){
                for(int from=0;from<Size;from++){
                    if(from==me)continue;
                    var epoch=new Guid(r.ReadBytes(16));
                    if(epoch!=epochs[from])ResetTrade(from,epoch);
                    writable[from]=r.ReadBoolean();
                    var data=ReadMail(r);
                    if(data==null)continue;
                    if(epoch==Guid.Empty || !Online(from)){
                        UnityEngine.Debug.LogWarning("[Galaxy Relay] stale frame ignored P"+(from+1));
                        continue;
                    }
                    if(from==0)lanes[from].ReadLane(data);else ReceiveEnvelope(from,data,false);
                }
            }
        }
    }
}
