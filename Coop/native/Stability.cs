using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native
{
    // Workers receive only bytes. A negative length selects a raw body when
    // deflation would expand it. Hash the original body to verify decoding.
    internal static class SnapshotCodec
    {
        internal const int Limit=64*1024*1024;
        internal sealed class Frame
        {
            internal byte[] Bytes,Hash,Next;
            internal bool Delta;
            internal int Original;
        }
        internal static Task<Frame> Pack(byte[] input,int length)
        {
            if(length<16 || length>Limit || length>input.Length)throw new InvalidDataException("星球快照大小异常");
            return Task.Run(()=>Compress(input,length,input,length));
        }
        internal static Frame Compress(byte[] input,int length,byte[] original,int originalLength)
        {
                using(var sha=SHA256.Create())
                using(var s=new MemoryStream()){
                    s.Write(BitConverter.GetBytes(length),0,4);
                    using(var z=new DeflateStream(s,System.IO.Compression.CompressionLevel.Fastest,true))z.Write(input,0,length);
                    if(s.Length>=length+4){
                        s.SetLength(0);s.Write(BitConverter.GetBytes(-length),0,4);s.Write(input,0,length);
                    }
                    return new Frame{Bytes=s.ToArray(),Original=originalLength,Hash=sha.ComputeHash(original,0,originalLength)};
                }
        }
        internal static Task<byte[]> Unpack(byte[] bytes,byte[] digest)
        {
            return Task.Run(()=>Decode(bytes,digest,null,0));
        }
        internal static byte[] Decode(byte[] bytes,byte[] digest,byte[] previous,int version)
        {
                if(bytes==null || bytes.Length<5 || bytes.Length>Limit+4)throw new InvalidDataException("订阅包长度无效");
                int n=BitConverter.ToInt32(bytes,0);
                if(n>Limit || n< -Limit || Math.Abs(n)<16)throw new InvalidDataException("星球解压长度异常");
                byte[] body=new byte[Math.Abs(n)];
                if(n<0){
                    if(bytes.Length!=body.Length+4)throw new InvalidDataException("星球原文长度不符");
                    Buffer.BlockCopy(bytes,4,body,0,body.Length);
                }else{
                    using(var s=new MemoryStream(bytes,4,bytes.Length-4,false))
                    using(var z=new DeflateStream(s,CompressionMode.Decompress)){
                        int offset=0;
                        while(offset<n){
                            int got=z.Read(body,offset,n-offset);
                            if(got==0)throw new InvalidDataException("星球快照截断");
                            offset+=got;
                        }
                        if(z.ReadByte()!=-1)throw new InvalidDataException("星球快照解压超限");
                    }
                }
                if(version>0)body=PlanetDelta.Restore(body,previous,version);
                using(var sha=SHA256.Create())
                    if(!sha.ComputeHash(body).SequenceEqual(digest))throw new InvalidDataException("星球快照校验失败");
                return body;
        }
    }

    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            private readonly MemoryStream capture=new MemoryStream();
            private Task<SnapshotCodec.Frame> encoding;
            private Task<byte[]> decoding;
            private long snapshotRaw,snapshotWire,examinedCells,replacedCells;
            private bool SceneBusy {get{return decoding!=null || staged!=null;}}
            internal bool ApplyingScene {get{return staged!=null;}}
            internal void DrainScene()
            {
                if(broken){Drain();return;}
                try{TickScene();}
                catch{broken=true;throw;}
            }
            private static void Observe(Task task)
            {
                if(task!=null)task.ContinueWith(t=>{t.Exception.Handle(_=>true);},TaskContinuationOptions.OnlyOnFaulted);
            }
            private void ReleaseSnapshots()
            {
                Observe(encoding);Observe(decoding);Observe(incoming);
                encoding=null;decoding=null;incoming=null;
                outgoing=null;incomingPlanet=null;round.Clear();
                if(captureIndex!=null){captureIndex.Dispose();captureIndex=null;}
                bases.Clear();capture.Dispose();
            }
        }

        // SaveActive has a single ready callback. Starting a second working_pre
        // animation can fire and clear that callback before the first one ends.
        private sealed class SaveRequest
        {
            internal string Path;
            internal bool Auto,Pointer;
        }
        private static readonly Queue<SaveRequest> delayedSaves=new Queue<SaveRequest>();
        private static SaveRequest activeSave;
        private static bool issuingSave;
        private static void ResetSaveQueue()
        {
            delayedSaves.Clear();activeSave=null;issuingSave=false;
        }
        [HarmonyPatch(typeof(Game),"StartDelayedSave")]
        private static class SequenceSaves
        {
            private static bool Prefix(string __0,bool __1,bool __2)
            {
                if(issuingSave || !SplitFlight())return true;
                var request=new SaveRequest{Path=__0,Auto=__1,Pointer=__2};
                if(activeSave==null && delayedSaves.Count==0){activeSave=request;return true;}
                if(__1 && delayedSaves.Any(p=>p.Auto && p.Path==__0 && p.Pointer==__2))return false;
                if(delayedSaves.Count>=16){
                    Show("等待保存的请求过多，请稍后重试。未保存 "+__0);
                    return false;
                }
                delayedSaves.Enqueue(request);
                return false;
            }
            private static void Finalizer(Exception __exception)
            {
                if(__exception!=null)activeSave=null;
            }
        }
        [HarmonyPatch(typeof(Game),"DelayedSave")]
        private static class ObserveSaveEnd
        {
            private static void Postfix(ref IEnumerator __result)
            {
                if(activeSave!=null)__result=WaitForSave(__result,activeSave);
            }
            private static IEnumerator WaitForSave(IEnumerator original,SaveRequest request)
            {
                try{
                    while(original.MoveNext())yield return original.Current;
                }finally{
                    if(activeSave==request)activeSave=null;
                    var disposable=original as IDisposable;
                    if(disposable!=null)disposable.Dispose();
                }
            }
        }
        private static void NextSave(Game game)
        {
            if(activeSave!=null || delayedSaves.Count==0 || SaveLocked())return;
            var request=delayedSaves.Dequeue();
            activeSave=request;issuingSave=true;
            try{game.StartDelayedSave(request.Path,request.Auto,request.Pointer);}
            finally{issuingSave=false;}
        }

        private sealed class LinkLost:IOException
        {
            internal LinkLost(string reason):base(reason){}
        }
        private static PairRoom finishingScene;
        private static PairBinding reconnectBinding;
        private static ulong reconnectLobby;
        private static int retries;
        private static float retryAt;
        private const string LeaseBusy="房主正在释放旧连接，请保持游戏开启";
        private static void CancelRetry()
        {
            reconnectBinding=null;retries=0;reconnectLobby=0;
        }
        private static void ScheduleRetry(PairBinding binding,ulong lobby,string reason)
        {
            reconnectBinding=binding;reconnectLobby=lobby;
            float delay=reason==LeaseReleased?(binding.Host?0.1f:0.7f):
                reason==LeaseBusy?2f:Math.Min(8,1<<Math.Min(3,retries));
            retryAt=Time.realtimeSinceStartup+delay;
            retries=Math.Min(retries+1,4);
            Show(reason==LeaseReleased?reason:"跨星暂停，正在自动重连 · "+reason);
        }
        private static void RetryPair(SteamLobby steam)
        {
            if(reconnectBinding==null || Time.realtimeSinceStartup<retryAt)return;
            var old=reconnectBinding;
            if(reconnectLobby!=0){
                if(steam==null || !steam.HasLobby || steam.LobbyId!=reconnectLobby){CancelRetry();return;}
                if(!steam.Connected)return;
            }else if(steam!=null && steam.HasLobby){CancelRetry();return;}
            var binding=PairBinding.Load();
            if(binding.Binding!=old.Binding || binding.Host!=old.Host || binding.Local!=old.Local ||
                binding.Peer!=old.Peer || binding.Checkpoint!=old.Checkpoint)
                throw new InvalidDataException("重新配对时存档绑定变化，请确认本地进度");
            try{
                if(reconnectLobby==0)OpenPairTcp(binding);
                else{
                    if(binding.Host!=steam.IsHost)throw new InvalidDataException("Steam 房间身份变化");
                    pair=new PairRoom(binding,steam,null,steam.IsHost?null:(Func<byte[],Task<byte[]>>)steam.Request);
                }
                reconnectBinding=null;
            }catch(SocketException e){ScheduleRetry(old,reconnectLobby,e.Message);}
        }
        private static void RecoverLink(LinkLost error)
        {
            var previous=pair;
            StopPair(null);
            if(previous!=null)previous.Retry(error.Message);
        }
        private sealed partial class PairRoom
        {
            internal void Retry(string reason)
            {
                if(replica==null || !replica.Crewless || fault!=null || broken){Show(reason);return;}
                if (steam != null && (!steam.HasLobby || steam.LobbyId != lobby)) return;
                if(steam!=null)steam.ResetExchange();
                ScheduleRetry(binding,lobby,reason);
            }
            private byte[] CompleteExchange()
            {
                var request=incoming;incoming=null;
                try{return request.GetAwaiter().GetResult();}
                catch(Exception e){
                    if(e is SocketException || e is TimeoutException || (e is IOException && !(e is InvalidDataException)))
                        throw new LinkLost(e.Message);
                    throw;
                }
            }
        }
    }
}
