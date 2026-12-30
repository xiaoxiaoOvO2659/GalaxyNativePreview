using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
 // A receiver's save date and number of pulls are not publisher clocks.
 internal sealed class Stamp115 {
    internal int Owner,Mask;
    internal string History="";
    internal float[] Times=Enumerable.Repeat(-1f,8).ToArray();
    internal bool Live,Legacy;
    internal static readonly int[] Groups={7,56,64,128};
    internal bool Has(int group){return (Mask&group)!=0;}
    internal float Oldest(int group){
        float t=float.MaxValue;
        for(int k=0;k<8;k++)if((group&Mask&(1<<k))!=0)t=Math.Min(t,Times[k]);
        return t==float.MaxValue?-1:t;
    }
    internal static bool Descends(string a,string b){
        if(string.IsNullOrEmpty(b) || string.IsNullOrEmpty(a))return false;
        return a.IndexOf(b.Substring(b.Length-32),StringComparison.Ordinal)%32==0;
    }
    // 1 = candidate, 0 = keep, -1 = host must resolve incompatible evidence.
    // Never splice two versions of a building, its pipes and stored inventory.
    internal static int Prefer(Stamp115 candidate,Stamp115 current,int group){
        if(candidate==null || !candidate.Has(group))return 0;
        if(current==null || !current.Has(group))return 1;
        if(candidate.Live!=current.Live)return candidate.Live?1:0;
        if(candidate.Legacy || current.Legacy)return -1;
        if(candidate.Owner!=current.Owner || (!Descends(candidate.History,current.History) &&
            !Descends(current.History,candidate.History)))return -1;
        bool sameHead=Descends(current.History,candidate.History) && Descends(candidate.History,current.History);
        if(!sameHead && Descends(current.History,candidate.History))return 0;
        var a=candidate.Mask&group;var b=current.Mask&group;
        if((a&b)!=b)return (a&b)==a?0:-1;
        bool newer=false,older=false;
        for(int k=0;k<8;k++)if((b&(1<<k))!=0){
            if(candidate.Times[k]<0 || current.Times[k]<0)return -1;
            newer|=candidate.Times[k]>current.Times[k];older|=candidate.Times[k]<current.Times[k];
        }
        if(older && (newer || a!=b))return -1;
        if(older)return 0;
        return newer || a!=b || !sameHead?1:0;
    }
    internal byte[] Encode(){
        using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
            w.Write(Owner);w.Write((byte)Mask);w.Write(Legacy);w.Write(Live);
            w.Write(History);foreach(float t in Times)w.Write(t);
            return s.ToArray();
        }
    }
    internal static Stamp115 Decode(byte[] bytes){
        if(bytes==null || bytes.Length>2304)throw new InvalidDataException();
        using(var s=new MemoryStream(bytes,false))using(var r=new BinaryReader(s)){
            var t=new Stamp115{Owner=r.ReadInt32(),Mask=r.ReadByte(),Legacy=r.ReadBoolean(),Live=r.ReadBoolean(),History=r.ReadString()};
            if(t.History.Length%32!=0 || t.History.Length>2048 || (t.Mask&7)==4)throw new InvalidDataException();
            for(int i=0;i<8;i++){
                float n=r.ReadSingle();if(!(n>=-1 && n<1e8f))throw new InvalidDataException();
                t.Times[i]=n;
            }
            if(s.Position!=s.Length)throw new InvalidDataException();
            return t;
        }
    }
 }
 public sealed partial class NativeMod {
    private const int ReplicaCapability115=1<<22;
    private sealed partial class PairRoom {internal bool replicaPeer115;}
    private sealed partial class FourSession {
        private static string Tail115(string history){
            return string.IsNullOrEmpty(history)?"":history.Substring(Math.Max(0,history.Length-2048));
        }
        private void StoreStamp115(int id,Stamp115 stamp){
            if(Mark.ReplicaStamps115==null)Mark.ReplicaStamps115=new Dictionary<int,byte[]>();
            Mark.ReplicaStamps115[id]=stamp.Encode();
        }
        internal void RememberView115(int world,int seat,int layers,string history,float sourceCycles){
            byte[] raw;Stamp115 stamp=null;
            if(Mark.ReplicaStamps115!=null && Mark.ReplicaStamps115.TryGetValue(world,out raw))
                stamp=Stamp115.Decode(raw);
            // Do not carry coverage through a change of authority or a rollback.
            if(stamp==null || stamp.Owner!=seat || !Stamp115.Descends(history,stamp.History) ||
               sourceCycles>=0 && stamp.Times.Any(t=>t>sourceCycles))
                stamp=new Stamp115{Owner=seat};
            stamp.History=Tail115(history);
            stamp.Mask|=layers;
            for(int i=0;i<8;i++)if((layers&(1<<i))!=0)stamp.Times[i]=sourceCycles;
            StoreStamp115(world,stamp);
        }
        private Stamp115 Describe115(int id){
            int seat=SeatOf(Mark,id);
            if(seat==me)return new Stamp115{Live=true,Owner=me,Mask=Everything,History=Tail115(Mark.FourHistory),
                Times=Enumerable.Repeat(GameClock.Instance.GetTimeInCycles(),8).ToArray()};
            byte[] raw;int version;
            if(Mark.ReplicaStamps115!=null && Mark.ReplicaStamps115.TryGetValue(id,out raw)){
                var stamp=Stamp115.Decode(raw);
                if(stamp.Owner==seat)return stamp;
            }
            // Old saves kept the world but only a local receipt count. It can
            // fill a completely empty slot, never outrank a dated view by count.
            bool legacy=Mark.ReceivedByWorld!=null && Mark.ReceivedByWorld.TryGetValue(id,out version) && version>0;
            return new Stamp115{Legacy=true,Owner=seat,Mask=legacy?Everything:0};
        }
    }
 }
}
