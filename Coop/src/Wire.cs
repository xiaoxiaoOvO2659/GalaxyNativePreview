using System;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GalaxyCoop {
    public static class Wire {
        public const int Port=39761;
        public static IPAddress Address(string text) {
            var ip=IPAddress.Parse(text);
            var b=ip.GetAddressBytes();
            if(b.Length!=4 || !(b[0]==10 || b[0]==127 || b[0]==192 && b[1]==168 ||
               b[0]==172 && b[1]>=16 && b[1]<=31 || b[0]==100 && b[1]>=64 && b[1]<=127))
                throw new InvalidDataException("Use a private IPv4 address");
            return ip;
        }
        public static byte[] Read(Stream s,int n){
            if(n<0 || n>1048576) throw new InvalidDataException();
            byte[] data=new byte[n];
            for(int p=0;p<n;){
                int count=s.Read(data,p,n-p);
                if(count==0) throw new EndOfStreamException();
                p+=count;
            }
            return data;
        }
        public static byte[] Nonce(){
            var n=new byte[32];
            using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(n);
            return n;
        }
        static byte[] Mac(string secret,byte[] salt,byte[] data){
            var key=Convert.FromBase64String(secret);
            if(key.Length!=32) throw new InvalidDataException("Invalid room key");
            using(var h=new HMACSHA256(key)){
                h.TransformBlock(salt,0,salt.Length,salt,0);
                return h.ComputeHash(data);
            }
        }
        public static void Send(Stream s,string key,byte[] salt,byte[] data){
            var tag=Mac(key,salt,data);
            s.Write(BitConverter.GetBytes(data.Length),0,4);
            s.Write(data,0,data.Length);
            s.Write(tag,0,32);
        }
        public static byte[] Receive(Stream s,string key,byte[] salt,int max){
            int n=BitConverter.ToInt32(Read(s,4),0);
            if(n<1 || n>max) throw new InvalidDataException();
            var data=Read(s,n);
            var tag=Read(s,32);
            var check=Mac(key,salt,data);
            int diff=0;for(int i=0;i<32;i++) diff|=tag[i]^check[i];
            if(diff!=0) throw new InvalidDataException("Room key mismatch");
            return data;
        }
        public static Frame Query(string address,string key,string request){
            var data=Exchange(Address(address),Port,key,Encoding.ASCII.GetBytes(request));
            using(var r=new BinaryReader(new MemoryStream(data))){
                if(r.ReadInt32()!=766861 || r.ReadInt32()!=3) throw new InvalidDataException();
                var f=new Frame{Session=r.ReadString(),Status=r.ReadString(),World=r.ReadInt32()};
                int n=r.ReadInt32();if(n<1||n>256)throw new InvalidDataException();
                f.Worlds=new int[n];for(int i=0;i<n;i++)f.Worlds[i]=r.ReadInt32();
                f.Width=r.ReadInt32();f.Height=r.ReadInt32();
                if(f.Width<1||f.Height<1||f.Width>1024||f.Height>1024) throw new InvalidDataException();
                f.Map=Read(r.BaseStream,f.Width*f.Height);
                int count=r.ReadInt32();
                if(count<0 || count>4096)throw new InvalidDataException();
                f.People=new int[count];
                for(int i=0;i<count;i++){
                    f.People[i]=r.ReadInt32();
                    if(f.People[i]<0 || f.People[i]>=f.Map.Length)throw new InvalidDataException();
                }
                f.Paused=r.ReadBoolean();
                if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
                return f;
            }
        }
        internal static byte[] Exchange(IPAddress address,int port,string key,byte[] request,int replyWaitMs=20000,int connectWaitMs=0){
            using(var c=new TcpClient()){
                // Shorten only establishment and the server's initial challenge.
                // The authenticated response can include a slow durable save.
                c.ReceiveTimeout=connectWaitMs>0?connectWaitMs:20000;c.SendTimeout=replyWaitMs>=45000?15000:5000;c.NoDelay=true;
                // The socket owns the connection's completion handle. Do not
                // dispose an IAsyncResult wait handle while a callback can still signal it.
                var connect=c.ConnectAsync(address,port);
                try{
                    if(!connect.Wait(connectWaitMs>0?connectWaitMs:replyWaitMs>=45000?12000:3000)){
                        connect.ContinueWith(t=>{t.Exception.Handle(_=>true);},
                            System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
                        throw new TimeoutException();
                    }
                }catch(AggregateException){
                    connect.GetAwaiter().GetResult(); // preserve SocketException for the retry policy
                    throw;
                }
                var s=c.GetStream();
                var challenge=Read(s,32);
                var nonce=Nonce();
                s.Write(nonce,0,32);
                Send(s,key,challenge,request);
                c.ReceiveTimeout=replyWaitMs;
                return Receive(s,key,nonce,1048576);
            }
        }
    }
    public class Frame {
        public int Width,Height,World;
        public int[] Worlds,People;
        public bool Paused;
        public string Session,Status;
        public byte[] Map;
    }
}
