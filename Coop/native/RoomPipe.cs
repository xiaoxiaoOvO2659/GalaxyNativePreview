using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native {
 // One authenticated Steam lobby member per endpoint. All Steam calls remain on the game thread.
 internal sealed class RoomPipe {
    internal const int Magic=0x364D5447, Slice=3584, Limit=SteamPacket.HeaderSize+SteamPacket.MaxBodySize;
    readonly ulong room,remote;
    readonly bool host;
    Guid epoch;
    byte[] aes,mac,offer;
    Task<RSACryptoServiceProvider> key;
    float again,ackAt,next,expires;
    uint serial,received;
    ulong mask,wanted;
    byte[][] frames,parts;
    float[] sent;
    bool ack;
    internal bool Ready {get{return aes!=null;}}
    internal bool Busy {get{return frames!=null;}}
    internal int Retries,Bytes,Packets;
    internal RoomPipe(ulong room,ulong remote,bool host){
        this.room=room;this.remote=remote;this.host=host;
        if(!host){
            epoch=Guid.NewGuid();
            key=Task.Run(()=>{var k=new RSACryptoServiceProvider(2048);k.PersistKeyInCsp=false;k.ExportParameters(false);return k;});
        }
    }
    internal void Close(){
        if(key!=null)key.ContinueWith(t=>{if(t.Status==TaskStatus.RanToCompletion)t.Result.Dispose();else if(t.IsFaulted)GC.KeepAlive(t.Exception);});
        key=null;
    }
    byte[] Frame(byte op,uint id,byte index,byte count,byte[] src,int offset,int n){
        using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
            w.Write(Magic);w.Write(room);w.Write(remote);w.Write(epoch.ToByteArray());w.Write(op);
            w.Write(id);w.Write(index);w.Write(count);w.Write(src,offset,n);return s.ToArray();
        }
    }
    static byte[] Cut(byte[] a,int pos,int n){
        byte[] b=new byte[n];Buffer.BlockCopy(a,pos,b,0,n);return b;
    }
    void Keys(byte[] b){
        if(b.Length!=64)throw new InvalidDataException();
        mac=Cut(b,32,32);aes=Cut(b,0,32);
    }
    byte[] Seal(byte[] raw){
        byte flag=0;
        if(raw.Length>112)using(var s=new MemoryStream()){
            using(var z=new DeflateStream(s,CompressionMode.Compress,true))z.Write(raw,0,raw.Length);
            if(s.Length<raw.Length){raw=s.ToArray();flag=1;}
        }
        using(var a=Aes.Create())using(var h=new HMACSHA256(mac))using(var s=new MemoryStream()){
            a.Key=aes;a.GenerateIV();s.WriteByte(flag);s.Write(a.IV,0,16);
            using(var enc=a.CreateEncryptor()){var b=enc.TransformFinalBlock(raw,0,raw.Length);s.Write(b,0,b.Length);}
            var tag=h.ComputeHash(s.ToArray());s.Write(tag,0,tag.Length);return s.ToArray();
        }
    }
    byte[] Open(byte[] data){
        int n=data.Length-32;
        if(n<33 || n>Limit+33 || data[0]>1)throw new InvalidDataException();
        using(var h=new HMACSHA256(mac)){
            var t=h.ComputeHash(data,0,n);int diff=0;
            for(int i=0;i<32;i++)diff|=t[i]^data[n+i];
            if(diff!=0)throw new InvalidDataException();
        }
        using(var a=Aes.Create()){
            a.Key=aes;a.IV=Cut(data,1,16);
            using(var dec=a.CreateDecryptor())data=dec.TransformFinalBlock(data,17,n-17);
        }
        if(data.Length==0)throw new InvalidDataException();
        return data;
    }
    static byte[] Inflate(byte[] b){
        using(var z=new DeflateStream(new MemoryStream(b),CompressionMode.Decompress)){
            var result=new byte[Limit+1];int pos=0,k;
            while((k=z.Read(result,pos,result.Length-pos))>0){pos+=k;if(pos>Limit)throw new InvalidDataException();}
            return Cut(result,0,pos);
        }
    }
    internal void Queue(byte[] raw,float now){
        if(!Ready || raw.Length>Limit || raw.Length==0 || Busy)throw new IOException("房间通道忙，等待确认");
        var b=Seal(raw);int count=(b.Length+Slice-1)/Slice;
        // The next request or response implicitly acknowledges a complete inbound packet.
        if(parts!=null && mask==(1UL<<parts.Length)-1)ack=false;
        serial++;frames=new byte[count][];sent=new float[count];wanted=(1UL<<count)-1;expires=now+40;
        for(int i=0;i<count;i++)frames[i]=Frame(3,serial,(byte)i,(byte)count,b,i*Slice,Math.Min(Slice,b.Length-i*Slice));
    }
    internal byte[] Poll(float now){
        if(now<next)return null;
        if(!Ready){
            if(host || now<again || !key.IsCompleted)return null;
            again=now+3;
            if(offer==null)offer=Frame(1,0,0,0,key.Result.ExportParameters(false).Modulus,0,256);
            return offer;
        }
        if(host && offer!=null && now>=again){again=float.MaxValue;return offer;}
        if(ack && now>=ackAt){ack=false;return Frame(4,received,0,0,BitConverter.GetBytes(mask),0,8);}
        if(!Busy)return null;
        if(now>=expires){frames=null;throw new IOException("房间分片确认超时");}
        for(int i=0;i<frames.Length;i++){
            if((wanted&(1UL<<i))==0 || sent[i]>now)continue;
            if(sent[i]>0)Retries++;
            next=now+.10f;sent[i]=now+2.5f;Bytes+=frames[i].Length;Packets++;return frames[i];
        }
        return null;
    }
    internal byte[] Input(byte[] b,ulong me,float now){
        if(b.Length<43 || b.Length>Slice+43 || BitConverter.ToInt32(b,0)!=Magic ||
           BitConverter.ToUInt64(b,4)!=room || BitConverter.ToUInt64(b,12)!=me)return null;
        var token=new Guid(Cut(b,20,16));int op=b[36];uint id=BitConverter.ToUInt32(b,37);
        if(host && op==1 && b.Length==299 && token!=Guid.Empty){
            if(!Ready){
                using(var rsa=new RSACryptoServiceProvider()){
                    rsa.PersistKeyInCsp=false;
                    rsa.ImportParameters(new RSAParameters{Modulus=Cut(b,43,256),Exponent=new byte[]{1,0,1}});
                    var secret=new byte[64];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(secret);
                    var wrapped=rsa.Encrypt(secret,true);epoch=token;
                    offer=Frame(2,0,0,0,wrapped,0,wrapped.Length);Keys(secret);
                }
            }
            if(epoch==token)again=now;
            return null;
        }
        if(token!=epoch)return null;
        if(!host && !Ready && op==2 && b.Length==299 && key.IsCompleted){
            Keys(key.Result.Decrypt(Cut(b,43,256),true));Close();return null;
        }
        if(!Ready || id==0)return null;
        if(op==4 && b.Length==51 && Busy && id==serial){
            if((wanted & BitConverter.ToUInt64(b,43))!=0)LastProgress=now;
            wanted&=~BitConverter.ToUInt64(b,43);if(wanted==0)frames=null;
            return null;
        }
        int i=b[41],count=b[42];
        if(op!=3 || count<1 || count>37 || i>=count || b.Length==43 || (i<count-1 && b.Length!=43+Slice) || id<received)return null;
        if(id>received){parts=new byte[count][];received=id;mask=0;ack=false;}
        if(parts.Length!=count)return null;
        if(!ack)ackAt=now+.42f;ack=true;
        if((mask&(1UL<<i))!=0){ackAt=now;return null;}
        parts[i]=Cut(b,43,b.Length-43);mask|=1UL<<i;LastProgress=now;
        if(mask!=(1UL<<count)-1)return null;
        ackAt=now+.12f;
        using(var s=new MemoryStream()){
            foreach(var part in parts)s.Write(part,0,part.Length);
            var body=s.ToArray();var raw=Open(body);
            Array.Clear(parts,0,parts.Length);
            return body[0]==1?Inflate(raw):raw;
        }
    }
    internal float LastProgress {get;private set;}
    internal void ConfirmByResponse(){frames=null;}
    internal bool NewOffer(byte[] b){return host && Ready && b.Length==299 && b[36]==1 && new Guid(Cut(b,20,16))!=epoch;}
 }
 public sealed partial class SteamLobby {
    readonly Dictionary<CSteamID,RoomPipe> pipes=new Dictionary<CSteamID,RoomPipe>();
    bool roomSelected;
    uint roomPing;
    float roomPingAt,roomNext,roomTrace;
    void DropPipe(CSteamID id){
        lobbyRoutes.Remove(id);legacyRoutes.Remove(id);
        RoomPipe pipe;if(pipes.TryGetValue(id,out pipe)){pipe.Close();pipes.Remove(id);}
    }
    void ClearPipes(){
        foreach(var pipe in pipes.Values)pipe.Close();
        pipes.Clear();lobbyRoutes.Clear();legacyRoutes.Clear();roomSelected=false;roomPing=0;roomNext=roomTrace=0;
    }
    void RoomData(CSteamID sender,byte[] b){
        if(!ClassicRoom || !Known(sender) || b.Length<43 || BitConverter.ToUInt64(b,12)!=local.m_SteamID ||
           BitConverter.ToUInt64(b,4)!=LobbyId)return;
        RoomPipe pipe;float now=Time.realtimeSinceStartup;
        if(!pipes.TryGetValue(sender,out pipe) || pipe.NewOffer(b)){
            if(!IsHost || b.Length!=299 || b[36]!=1)return;
            DropPipe(sender);pipes[sender]=pipe=new RoomPipe(LobbyId,sender.m_SteamID,true);
        }
        var raw=pipe.Input(b,local.m_SteamID,now);
        if(!IsHost && connected && sender==peer && pipe.LastProgress>0 && pipe.LastProgress==now)NoteHostResponse(now);
        if(raw==null)return;
        var p=SteamPacket.Decode(raw);if(p.Lobby!=LobbyId)return;
        if(IsHost){
            if(p.Kind!=SteamPacketKind.Probe && p.Kind!=SteamPacketKind.Request)return;
            // The guest has only one outstanding exchange. Its next request confirms the preceding reply.
            pipe.ConfirmByResponse();
            if(p.Kind==SteamPacketKind.Probe){
                pipe.Queue(new SteamPacket(SteamPacketKind.ProbeReply,LobbyId,p.Sequence,Empty).Encode(),now);
            }else RouteFour(sender,p,false,true);
        }else if(p.Kind==SteamPacketKind.ProbeReply && p.Sequence==roomPing && (Checking || roomSelected)){
            roomPing=0;pipe.ConfirmByResponse();replyCount++;
            if(!roomSelected)TraceNet("lobby selected ms="+(int)((now-roomPingAt)*1000));
            roomSelected=true;classicTrying=false;MarkConnected();
        }else if(p.Kind==SteamPacketKind.Reply && pending!=null && p.Sequence==requestSequence){
            pipe.ConfirmByResponse();lastContact=now;roomNext=now+12;Route(p);
        }
    }
    readonly HashSet<CSteamID> lobbyRoutes=new HashSet<CSteamID>(),legacyRoutes=new HashSet<CSteamID>();
    internal bool ViaLobby(int seat){
        if(!ClassicRoom)return false;
        if(!IsHost)return seat==0 && roomSelected;
        return seat>0 && seat<=fourPeers.Length && lobbyRoutes.Contains(fourPeers[seat-1]);
    }
    string RouteLabel(){
        if(NativeMod.PeerMode)return "好友直连";
        if(!HasLobby)return NativeMod.FourActive?"TCP":"离线";
        if(!IsHost)return roomSelected?"Lobby 备用":classicSelected?"旧版 P2P":"Steam P2P";
        if(lobbyRoutes.Count>0)return lobbyRoutes.Count<NativeMod.JoinedCount-1 || legacyRoutes.Count>0?"混合含 Lobby":"Lobby 备用";
        return legacyRoutes.Count>0?"旧版 P2P":"Steam P2P";
    }
    bool NeedRoom(float now){
        return Checking && classicTrying && now-startCheck>=10 && !pipes.ContainsKey(peer);
    }
    void RoomTick(float now){
        if(!ClassicRoom)return;
        if(!IsHost && peer!=CSteamID.Nil){
            RoomPipe pipe;
            if(NeedRoom(now)){
                TraceNet("lobby fallback probing");pipes.Add(peer,new RoomPipe(LobbyId,peer.m_SteamID,false));
            }
            if((Checking || roomSelected) && pipes.TryGetValue(peer,out pipe) && pipe.Ready &&
               !pipe.Busy && pending==null && now>=roomNext && (roomPing==0 || now-roomPingAt>=12)){
                roomPing=NextSequence();roomPingAt=now;roomNext=now+12;
                pipe.Queue(new SteamPacket(SteamPacketKind.Probe,LobbyId,roomPing,Empty).Encode(),now);sentCount++;
            }
        }
        if(pipes.Count==0)return;
        foreach(var pair in pipes){
            try{
                var bytes=pair.Value.Poll(now);
                if(bytes!=null && !SteamMatchmaking.SendLobbyChatMsg(lobby,bytes,bytes.Length))
                    TraceNet("lobby send rejected");
                if(now>=roomTrace && pair.Value.Ready){
                    roomTrace=now+15;TraceNet("lobby bytes="+pair.Value.Bytes+" fragments="+pair.Value.Packets+" retries="+pair.Value.Retries);
                }
            }catch(Exception e){TraceNet("lobby transport "+e.GetType().Name);}
        }
    }
 }
}
