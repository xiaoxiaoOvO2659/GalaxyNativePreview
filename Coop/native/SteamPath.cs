using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GalaxyCoop.Native {
    // One outstanding exchange per authenticated endpoint. Never mint a new request on failover.
    internal sealed class SteamPath {
        internal int Active;
        internal SteamPacket Flight;
        private int attempted;
        internal float Last,Sent,Next,Hold;
        private readonly uint[] ids=new uint[2];
        private readonly float[] times=new float[2],good={-100,-100};
        private readonly int[] wins=new int[2];
        internal SteamPath(int path,float now){Active=path;Last=now;}
        internal void Begin(SteamPacket p,float now){Flight=p;Sent=now;attempted=1<<Active;}
        internal bool Done(SteamPacket p,float now){
            if(Flight==null || p.Kind!=SteamPacketKind.Reply || Flight.Lobby!=p.Lobby || Flight.Sequence!=p.Sequence)return false;
            Flight=null;attempted=0;Last=now;return true;
        }
        internal void Failed(float now){Next=now;Sent=Last=now-7;}
        internal void Probe(int path,uint id,float now){
            if(ids[path]!=0 || now-good[path]>8)wins[path]=0;
            ids[path]=id;times[path]=now;
        }
        internal bool Echo(int path,uint id,float now){
            if(path>1 || id==0 || ids[path]!=id)return false;
            ids[path]=0;
            if(now-times[path]>3){wins[path]=0;return true;}
            good[path]=now;wins[path]=Math.Min(3,wins[path]+1);
            return true;
        }
        internal bool Stalled(float now){
            return Flight==null ? Active!=2 && now-Last>6 && now-good[Active]>6 : now-Sent>=(Active==2?15:6);
        }
        internal int Choose(float now,bool lobbyReady){
            bool stalled=Stalled(now);
            if(!stalled && (Flight!=null || now<Hold))return Active;
            for(int k=0;k<2;k++){
                if(k==Active || now-good[k]>4)continue;
                // A small probe can pass while both P2P transports lose the payload.
                if(Flight!=null && Active!=2 && (attempted&(1<<k))!=0)continue;
                if(stalled || k<Active && wins[k]>=3)return k;
            }
            return stalled && lobbyReady?2:Active;
        }
        internal void Select(int path,float now){
            if(Flight!=null)attempted|=1<<path;
            Active=path;Hold=now+9;Last=Sent=now;
            for(int k=0;k<2;k++){good[k]=-100;wins[k]=0;ids[k]=0;}
            Next=now;
        }
    }

    // Cache only the latest reply. A delayed request from the previous route is never dispatched again.
    internal sealed class SteamReplies {
        private sealed class Entry {internal SteamPacket Request,Reply;}
        private readonly Dictionary<ulong,Entry> recent=new Dictionary<ulong,Entry>();
        internal void Clear(){recent.Clear();}
        internal void Forget(ulong user){recent.Remove(user);}
        internal SteamPacket Answer(ulong user,SteamPacket p,Func<byte[],byte[]> dispatch){
            Entry last;
            if(recent.TryGetValue(user,out last) && last.Request.Lobby==p.Lobby){
                if(last.Request.Sequence==p.Sequence){
                    if(!last.Request.Body.SequenceEqual(p.Body))throw new IOException("Steam request sequence mismatch");
                    return last.Reply;
                }
                if(unchecked((int)(p.Sequence-last.Request.Sequence))<=0)return null;
            }
            var row=new Entry{Request=p};
            recent[user]=row;
            row.Reply=new SteamPacket(SteamPacketKind.Reply,p.Lobby,p.Sequence,dispatch(p.Body));
            return row.Reply;
        }
    }
}
