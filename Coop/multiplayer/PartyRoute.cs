using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GalaxyCoop.Native
{
    // Pure state for the game thread. Seat identity comes from the authenticated
    // transport, never from an actor field in a message.
    internal sealed partial class PartyRoute
    {
        internal sealed class Seat
        {
            internal readonly Guid Player;
            internal readonly byte Packs;
            internal int Home=-1;
            internal string Starter;
            internal int[] Crew;
            internal bool Confirmed;
            internal Seat(Guid player,byte packs){Player=player;Packs=packs;}
        }
        internal sealed class Delivery
        {
            internal Guid Id,From,To,Departure,Arrival;
            internal int Start,End,SourceEpoch,TargetEpoch;
            internal bool Crewed;
            internal byte[] Digest;
            internal int[] SourceTech,SourceMap,TargetTech,TargetMap;
            internal bool Complete {get{return Arrival!=Guid.Empty;}}
            internal bool Involves(Guid who){return who==From || who==To;}
        }
        internal sealed class Body
        {
            internal Guid Owner;
            internal int Epoch=1,Version;
            internal byte[] Frame;
            internal readonly HashSet<Guid> Subscribers=new HashSet<Guid>();
        }
        internal const int Capacity=4;
        private readonly Dictionary<Guid,Seat> members=new Dictionary<Guid,Seat>();
        private readonly Dictionary<int,Body> worlds=new Dictionary<int,Body>();
        private readonly Dictionary<Guid,Delivery> journal=new Dictionary<Guid,Delivery>();
        private readonly HashSet<Guid> online=new HashSet<Guid>();
        private readonly Action<Delivery> persist;
        internal readonly Guid Host,Branch;
        internal int Revision {get;private set;}
        internal byte Common {get;private set;}
        internal bool Started {get;private set;}
        internal int Count {get{return members.Count;}}
        internal int Minimum {get;private set;}
        internal int Maximum {get;private set;}
        internal int PrintMultiplier {get{return Started?members.Count:1;}}
        internal PartyRoute(Guid host,Guid branch,byte packs,Action<Delivery> persistReceipt){
            Need(branch!=Guid.Empty && host!=Guid.Empty && persistReceipt!=null,"缺少四人档身份或持久化接口");
            Branch=branch;Host=host;persist=persistReceipt;
            Minimum=3;Maximum=12;Common=31;
            Join(host,packs);
        }
        private static void Need(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        private void Revise(){
            checked{Revision++;}
            foreach(var m in members.Values)m.Confirmed=false;
        }
        internal void Join(Guid id,byte packs){
            Need(id!=Guid.Empty,"无效身份");
            byte common=OpeningProtocol.Shared(Common,packs);
            Seat prior;
            if(members.TryGetValue(id,out prior)){
                Need(Started?(packs&Common)==Common:packs==prior.Packs,"重连内容包不同");
                online.Add(id);return;
            }
            Need(!Started && Count<Capacity,"房间已满或已开局");
            members.Add(id,new Seat(id,packs));Common=common;
            online.Add(id);Revise();
        }
        internal void Disconnect(Guid id){
            if(online.Remove(id) && !Started)Revise();
        }
        internal bool Present(Guid id){return online.Contains(id);}
        internal void Range(Guid who,int revision,int min,int max){
            Need(!Started && Present(who) && revision==Revision && min>=3 && max>=min && max<=255,"距离或开局版本无效");
            if(min==Minimum && max==Maximum)return;
            Minimum=min;Maximum=max;Revise();
        }
        // The host supplies validated world/crew indices from its native draft.
        internal void Pick(Guid who,int revision,int world,string starter,int[] crew){
            Need(!Started && Present(who) && Revision==revision,"星图已变化，请刷新");
            Need(world>=0 && world<255 && PairProtocol.ValidMessage(starter) && crew!=null && crew.Length==3 &&
                 crew.All(i=>i>=0) && crew.Distinct().Count()==3,"初始星球或复制人无效");
            Need(!members.Values.Any(m=>m.Player!=who && (m.Home==world || m.Starter==starter ||
                (m.Crew!=null && m.Crew.Intersect(crew).Any()))),"星球或复制人已被选择");
            var s=members[who];s.Home=world;s.Starter=starter;s.Crew=(int[])crew.Clone();Revise();
        }
        internal void Confirm(Guid who,int revision){
            Need(!Started && Present(who) && Count==Capacity && online.Count==Count && revision==Revision &&
                members.Values.All(s=>s.Home!=-1),"需要四人确认同一版星图和选人");
            members[who].Confirmed=true;
        }
        internal void Start(Guid who,int revision,Func<int,int,int> distance){
            Need(who==Host && !Started && revision==Revision && Count==Capacity && online.Count==Count &&
                members.Values.All(s=>s.Confirmed),"未完成四人共同确认");
            foreach(var a in members.Values)foreach(var b in members.Values)if(a.Home<b.Home){
                int n=distance(a.Home,b.Home);
                Need(n>=Minimum && n<=Maximum,"初始星球两两距离超出范围");
            }
            foreach(var s in members.Values)worlds.Add(s.Home,new Body{Owner=s.Player});
            Started=true;
        }
        internal Dictionary<Guid,string[]> Distribute(IEnumerable<string> ids,int seed){
            Need(Started,"请先确认星图");
            var players=members.Keys.OrderBy(x=>x).ToArray();
            var random=new Random(seed ^ 0x53746f72);
            var pool=ids.Distinct(StringComparer.Ordinal).OrderBy(s=>s,StringComparer.Ordinal).ToArray();
            for(int i=pool.Length-1;i>0;i--){int j=random.Next(i+1);var t=pool[i];pool[i]=pool[j];pool[j]=t;}
            int first=random.Next(Count);
            return players.ToDictionary(id=>id,id=>pool.Where((s,i)=>players[(first+i)%Count]==id).ToArray());
        }
        private Body Owned(Guid who,int world,int epoch){
            Body b;
            if(!Present(who) || !worlds.TryGetValue(world,out b) || b.Owner!=who || b.Epoch!=epoch)
                throw new InvalidDataException("错误的星球发布人或过期归属");
            return b;
        }
        internal void Claim(Guid who,int world){
            Need(Started && Present(who) && world>=0 && world<255 && !worlds.ContainsKey(world),"非无主星球");
            if(book!=null)book.Append(Entry.Claim,w=>{w.Write(who.ToByteArray());w.Write(world);});
            worlds.Add(world,new Body{Owner=who});
        }
        internal void Subscribe(Guid who,int world,bool value){
            Need(Present(who) && worlds.ContainsKey(world) && worlds[world].Owner!=who,"无效订阅");
            var set=worlds[world].Subscribers;
            if(value)set.Add(who);else set.Remove(who);
        }
        internal void Publish(Guid who,int world,int epoch,int version,byte[] frame){
            var b=Owned(who,world,epoch);
            Need(version>0 && version>b.Version && frame!=null && frame.Length>0 && frame.Length<=64*1024*1024,"拒绝旧版或空发布");
            b.Frame=(byte[])frame.Clone();b.Version=version;
        }
        internal void CanPublish(Guid who,int world,int epoch,int version){
            Need(version>Owned(who,world,epoch).Version,"发布版本已过期");
        }
        internal byte[] Pull(Guid who,int world,int epoch,int after){
            int total,version;
            return ReadPart(who,world,epoch,after,0,0,Int32.MaxValue,out total,out version);
        }
        internal byte[] ReadPart(Guid who,int world,int epoch,int after,int expected,int offset,int max,out int total,out int version){
            Need(Present(who) && worlds.ContainsKey(world),"未知星球或成员");
            var b=worlds[world];version=b.Version;
            Need(b.Epoch==epoch && b.Subscribers.Contains(who) && after>=0 && after<=version,"订阅或归属失效");
            total=version==after?0:b.Frame.Length;
            Need(offset>=0 && offset<=total && (offset==0?expected==0:expected==version),"星球已更新，请重新订阅");
            var part=new byte[Math.Min(max,total-offset)];
            if(part.Length>0)Buffer.BlockCopy(b.Frame,offset,part,0,part.Length);
            return part;
        }
        // Hook for the dual-save commit, never called when a move is merely requested.
        internal void CommitMove(Guid actor,int world,int epoch,Guid from,Guid to,Guid sentSave,Guid receivedSave){
            var b=Owned(from,world,epoch);
            Need(actor==Host && Present(Host) && Present(to) && from!=to && sentSave!=Guid.Empty && receivedSave!=Guid.Empty &&
                !journal.Values.Any(t=>!t.Complete && (t.Start==world || t.End==world)),"交割未结束或归属提交缺少双方存档");
            Need(epoch<Int32.MaxValue,"归属版本溢出");
            if(book!=null)book.Append(Entry.Move,w=>{
                w.Write(world);w.Write(epoch);w.Write(from.ToByteArray());w.Write(to.ToByteArray());
                w.Write(sentSave.ToByteArray());w.Write(receivedSave.ToByteArray());
            });
            checked{b.Epoch++;}b.Owner=to;b.Subscribers.Remove(to);b.Subscribers.Add(from);
            b.Frame=null;b.Version=0;
        }
        private static int[] Catalog(int[] data){
            Need(data!=null && data.Length<=16384 && data.All(n=>n>=0) && data.Distinct().Count()==data.Length,"目录无效");
            return data.OrderBy(n=>n).ToArray();
        }
        internal bool Depart(Guid actor,Guid id,int start,int epoch,int end,int targetEpoch,Guid saved,byte[] digest,bool crewed,int[] tech,int[] cells){
            Need(Started && Present(actor) && id!=Guid.Empty && saved!=Guid.Empty && digest!=null && digest.Length==32,"离站未落盘");
            Delivery prior;
            if(journal.TryGetValue(id,out prior)){
                Need(prior.From==actor && prior.Departure==saved && prior.Start==start && prior.End==end &&
                    prior.SourceEpoch==epoch && prior.TargetEpoch==targetEpoch &&
                    prior.Crewed==crewed && prior.Digest.SequenceEqual(digest) &&
                    (!crewed || (prior.SourceTech.SequenceEqual(Catalog(tech)) && prior.SourceMap.SequenceEqual(Catalog(cells)))),"交割编号内容冲突");
                return false;
            }
            Owned(actor,start,epoch);
            Need(worlds.ContainsKey(end) && worlds[end].Epoch==targetEpoch,"目的星归属已变，请确认后再发送");
            Need(worlds[end].Owner!=actor && Present(worlds[end].Owner),"只允许在线跨玩家交割");
            var t=new Delivery{Id=id,From=actor,To=worlds[end].Owner,Start=start,End=end,SourceEpoch=epoch,TargetEpoch=targetEpoch,Departure=saved,
                Digest=(byte[])digest.Clone(),Crewed=crewed,SourceTech=crewed?Catalog(tech):null,SourceMap=crewed?Catalog(cells):null};
            SaveDelivery(t);journal.Add(id,t);return true;
        }
        internal bool Arrive(Guid actor,Guid id,Guid saved,byte[] digest,int[] tech,int[] cells){
            Need(Present(actor) && saved!=Guid.Empty && journal.ContainsKey(id),"到站未落盘或未知编号");
            var d=journal[id];
            Need(d.To==actor && digest!=null && d.Digest.SequenceEqual(digest),"收件人或载荷错误");
            if(d.Complete){
                Need(d.Arrival==saved && (!d.Crewed || (d.TargetTech.SequenceEqual(Catalog(tech)) && d.TargetMap.SequenceEqual(Catalog(cells)))),"到站存档分叉");
                return false;
            }
            Need(Present(d.From) && worlds[d.End].Owner==actor && worlds[d.End].Epoch==d.TargetEpoch &&
                worlds[d.Start].Owner==d.From && worlds[d.Start].Epoch==d.SourceEpoch,"发送方掉线或目的星归属已变");
            var t=new Delivery{Id=id,From=d.From,To=d.To,Start=d.Start,End=d.End,Departure=d.Departure,Arrival=saved,
                SourceEpoch=d.SourceEpoch,TargetEpoch=d.TargetEpoch,Digest=d.Digest,Crewed=d.Crewed,SourceTech=d.SourceTech,SourceMap=d.SourceMap,
                TargetTech=d.Crewed?Catalog(tech):null,TargetMap=d.Crewed?Catalog(cells):null};
            SaveDelivery(t);journal[id]=t;return true;
        }
        private static int Pick(int[] other,int[] mine,int seed){
            var pool=other.Except(mine).ToArray();
            return pool.Length==0?-1:pool[new Random(seed).Next(pool.Length)];
        }
        internal int[] Knowledge(Guid actor,Guid id){
            Need(Present(actor) && journal.ContainsKey(id) && journal[id].Involves(actor),"仅交割双方可以查询");
            var t=journal[id];
            if(!t.Complete || !t.Crewed)return new[]{-1,-1};
            int seed=actor.GetHashCode()^id.GetHashCode();
            bool a=actor==t.From;
            return new[]{Pick(a?t.TargetTech:t.SourceTech,a?t.SourceTech:t.TargetTech,seed),
                Pick(a?t.TargetMap:t.SourceMap,a?t.SourceMap:t.TargetMap,seed^0x5d214a37)};
        }
    }
}
