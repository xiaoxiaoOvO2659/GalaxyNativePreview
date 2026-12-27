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
            private readonly Guid[] epochs=new Guid[4];
            private readonly bool[] writable=new bool[4];
            private readonly byte[,][] mail=new byte[4,4][];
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
            private void SendToHost(BinaryWriter w){
                for(int j=0;j<Size;j++){
                    if(j==me)continue;
                    w.Write(epochs[j].ToByteArray());
                    WriteMail(w,!writable[j] || epochs[j]==Guid.Empty?null:j==0?lanes[j].SendLane():RelayEnvelope(j));
                }
            }
            private void ReadAtHost(int from,BinaryReader r){
                for(int to=0;to<Size;to++){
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
                for(int from=0;from<Size;from++){
                    if(from==to)continue;
                    bool live=Online(from);
                    w.Write((live?epochs[from]:Guid.Empty).ToByteArray());
                    w.Write(live && mail[to,from]==null);
                    WriteMail(w,!live?null:from==0?lanes[to].SendLane():mail[from,to]);
                    mail[from,to]=null;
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
