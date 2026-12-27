using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace GalaxyCoop.Native {
 // Four-seat reports use exact tick differences. A run represents consecutive
 // sessions with the same gap and duration. Old uncompressed reports remain readable.
 internal static class MiningIntervals {
    const int Packed=-2, MaxStamps=131072;
    static void Put(BinaryWriter w,long value){
        while(value>=128){w.Write((byte)((value&127)|128));value>>=7;}
        w.Write((byte)value);
    }
    static long Take(BinaryReader r){
        long value=0;
        for(int shift=0;shift<=56;shift+=7){
            byte b=r.ReadByte();
            value|=(long)(b&127)<<shift;
            if(b<128)return value;
        }
        throw new InvalidDataException("星图计时数据过长");
    }
    internal static void Write(BinaryWriter w,List<long> spans,bool multi){
        if(spans.Count%2!=0 || spans.Count>(multi?MaxStamps:1024))throw new InvalidDataException("星图计时区间数量超限，保留原档");
        long prev=0;
        foreach(long t in spans){
            if(t<=0 || t<prev || t>System.DateTime.MaxValue.Ticks)throw new InvalidDataException("星图计时异常，请核对电脑时间");
            prev=t;
        }
        if(!multi || spans.Count<4){
            w.Write(spans.Count);foreach(long t in spans)w.Write(t);
            return;
        }
        w.Write(Packed);w.Write(spans.Count);prev=0;
        for(int i=0;i<spans.Count;){
            long gap=spans[i]-prev,length=spans[i+1]-spans[i];
            int end=i+2;
            while(end<spans.Count && spans[end]-spans[end-1]==gap && spans[end+1]-spans[end]==length)end+=2;
            Put(w,(end-i)/2);Put(w,gap);Put(w,length);
            prev=spans[end-1];i=end;
        }
    }
    internal static List<long> Read(BinaryReader r,bool multi){
        int n=r.ReadInt32();
        bool packed=multi && n==Packed;
        if(packed)n=r.ReadInt32();
        if(n<0 || n%2!=0 || n>(packed?MaxStamps:1024))throw new InvalidDataException("星图计时区间无效");
        var spans=new List<long>(n);
        long prev=0;
        while(spans.Count<n){
            long times=packed?Take(r):1,gap=packed?Take(r):0,duration=packed?Take(r):0;
            if(times<1 || times>(n-spans.Count)/2)throw new InvalidDataException("星图计时段重复次数异常");
            for(int i=0;i<times;i++){
                long start=packed?checked(prev+gap):r.ReadInt64();
                long end=packed?checked(start+duration):r.ReadInt64();
                if(start<=0 || start<prev || end<start || end>System.DateTime.MaxValue.Ticks)
                    throw new InvalidDataException("星图计时异常，请核对电脑时间");
                spans.Add(start);spans.Add(end);prev=end;
            }
        }
        return spans;
    }
    // A peer's clock may be ahead. Do not grant those seconds again locally.
    internal static long Add(List<long> spans,long start,long end){
        if(end<=start)return 0;
        int n=spans.Count;
        if(n==0 || spans[n-1]<start){spans.Add(start);spans.Add(end);return end-start;}
        if(start>=spans[n-2]){
            long extra=Math.Max(0,end-spans[n-1]);
            spans[n-1]+=extra;return extra;
        }
        int a=0;while(a<n && spans[a+1]<start)a+=2;
        int b=a;long added=end-start;
        while(b<n && spans[b]<=end){
            added-=Math.Max(0,Math.Min(end,spans[b+1])-Math.Max(start,spans[b]));b+=2;
        }
        if(b>a){
            start=Math.Min(start,spans[a]);end=Math.Max(end,spans[b-1]);spans.RemoveRange(a,b-a);
        }
        spans.InsertRange(a,new[]{start,end});return added;
    }
 }
 public sealed partial class NativeMod {
    // Only the host and the guest's lane to P1 exchange public stock and events.
    private static PairRoom PublicRoom {get{return four==null?pair:four.Public;}}
    private static bool OfflineStock(){
        if(four==null)return OfflineGuest();
        return four.Mark.FourSeat!=0 && !four.StockOnline;
    }
    private sealed partial class FourSession {
        internal PairRoom Public {get{return me!=0?lanes[0]:lanes.FirstOrDefault(p=>p!=null && p.TradeReady)??lanes[1];}}
        internal bool StockOnline {get{return me==0 || (instance!=Guid.Empty && Online(0) && lanes[0].HasStock);}}
        internal void PublicTick(){if(me!=0 && StockOnline)Public.CheckImpact();}
        internal void Orders(Guid id,int world,string item){
            if(me!=0){lanes[0].Order(id,world,item);return;}
            if(item.StartsWith("@",StringComparison.Ordinal)){
                for(int i=1;i<Size;i++)lanes[i].Order(id,world,item);
            }else{
                var lane=Lane(world);
                if(lane==null)throw new InvalidDataException("未知陨石落点");
                lane.Order(id,world,item);
            }
        }
        internal int TeamCount(){
            return me==0?Codec.TeamPads()+lanes.Where(p=>p!=null).Sum(p=>p.PadCount):Public.Total;
        }
        internal bool Locked(Clustercraft ship){return me!=0 && lanes[0].Held(ship);}
    }
    private sealed partial class PairRoom {
        internal int PadCount {get{return peerPads;}}
        internal int Total;
        internal bool HasStock;
        internal bool Held(Clustercraft ship){return MiningLock(ship);}
        private bool publicLane {get{return fourLane && (peerSeat==0 || binding.Host);}}
        internal void CheckImpact(){TickImpact();}
        private byte[] Backlog {
            get{if(!fourLane)return replica.SkyPending;
                byte[] b;return replica.FourPending.TryGetValue(peerSeat,out b)?b:null;}
            set{if(!fourLane)replica.SkyPending=value;
                else if(value==null || value.Length==0)replica.FourPending.Remove(peerSeat);
                else replica.FourPending[peerSeat]=value;}
        }
        internal void Order(Guid id,int world,string item){
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
                var data=Backlog;if(data!=null)w.Write(data);
                w.Write(id.ToByteArray());w.Write(world);w.Write(item);
                Backlog=stream.ToArray();
            }
        }
        internal void WritePublic(BinaryWriter w){
            if(!publicLane)throw new InvalidDataException("公共事件路由不符");
            byte[] mine=null,events=null,cells=null;
            try{
                // Only our own hold is advertised on this frame. The peer can
                // rebind before a delayed packet arrives. Sending null for a
                // *remote* hold would look like a fresh, empty public ledger.
                if(!LedgerHeld && !Rebuilding372){
                    if(!Diverged){mine=SendMining();events=SendSky();}
                    cells=SettlementCells();
                }
            }catch(Exception e){
                PublicFault("publish",e);mine=events=cells=null;
            }
            WriteWarnings(w,true);
            if(binding.Host)w.Write(four.TeamCount());
            PutBytes(w,mine);PutBytes(w,events);PutBytes(w,cells);
        }
        internal void ReadPublic(BinaryReader r){
            if(!publicLane)throw new InvalidDataException("公共事件来源不符");
            bool consistent=ReadWarnings(r,true);
            if(!binding.Host){
                Total=r.ReadInt32();
                if(Total<0 || Total>16384)throw new InvalidDataException("打印舱计数异常");
            }
            var mine=GetBytes(r,PairProtocol.MiningLimit);
            var events=GetBytes(r,PairProtocol.SkyLimit);
            var cells=GetBytes(r,PairProtocol.CellLimit);
            if(!consistent || Diverged){HasStock=false;SettlementResponse(cells);return;}
            try{ReceiveMining(mine);ReceiveSky(events);ReceiveCells(cells);HasStock=true;}
            catch(Exception e){PublicFault("apply",e);}
        }
        private void PublicFault(string stage,Exception e){
            if(!ViewFault(e))throw e;
            if(!publicConflict)Debug.LogWarning("[Galaxy Settlement] "+stage+" P"+(peerSeat+1)+" "+e);
            HasStock=false;
            if(!awaitEcho)FlagDifference(true);
        }
        private void InitPublic(){
            if(!publicLane)return;
            if(sky==null)sky=new Ledger();
            mining=Batch.Read(savedMining,binding.Host);
            if(!binding.Host)replica.Mining=savedMining;
        }
        private void ClearPublic(){
            HasStock=false;skyReady=skyAck=false;
            sentCells.Clear();effort.Clear();lastStormTime=-1;stormRemainder=0;
            if(writing==null){skyInbox=null;mineInbox=null;}
        }
        private void StagePublic(BinaryWriter w){
            if(!publicLane)return;
            PutBytes(w,mineWrite==null?savedMining:mineWrite.Pack());
            PutBytes(w,(skyWrite??sky).Encode(true));
        }
        private void ReadSavedPublic(BinaryReader r){
            if(!publicLane || r.BaseStream.Position==r.BaseStream.Length)return;
            savedMining=GetBytes(r,PairProtocol.MiningLimit);
            sky=Ledger.Read(GetBytes(r,PairProtocol.SkyLimit));
        }
        // Once per offline interval, merge its union into the host clock. A
        // second guest playing during those same seconds gets no extra growth.
        private void MergeWindows(List<long> spans){
            var acc=new List<long>();
            var ranges=new List<KeyValuePair<long,long>>();
            foreach(var list in new[]{replica.MineWindows,spans})
                for(int i=0;i<list.Count;i+=2)ranges.Add(new KeyValuePair<long,long>(list[i],list[i+1]));
            foreach(var v in ranges.OrderBy(e=>e.Key)){
                if(acc.Count==0 || acc.Last()<v.Key){acc.Add(v.Key);acc.Add(v.Value);}
                else acc[acc.Count-1]=Math.Max(acc.Last(),v.Value);
            }
            replica.MineWindows=acc;
        }
    }
 }
}
