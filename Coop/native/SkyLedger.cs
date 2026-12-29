using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // One independent ordered stream in each direction. A source persists the
            // removed projectile or completed trajectory before advertising the order.
            // A destination persists its new game event or missile before acknowledging.
            private Ledger sky,skyInbox,skyWrite;
            private bool skyReady,skyAck;
            private void BindSky()
            {
                sky=replica.Sky==null?new Ledger():Ledger.Read(replica.Sky);
            }
            private float nextFlightWarning392;
            private void WarnFlight392(string phase,Exception ex){
                float now=UnityEngine.Time.realtimeSinceStartup;
                if(now<nextFlightWarning392)return;
                nextFlightWarning392=now+30;
                UnityEngine.Debug.LogWarning("[Galaxy Impact] "+phase+" P"+(peerSeat+1)+" "+ex.Message);
                Show(phase.StartsWith("storm",StringComparison.Ordinal)?
                    "陨石雨航迹暂未同步，将自动重试":"灾星航迹暂未同步，将自动重试");
            }
            private byte[] SendSky()
            {
                if(sky==null)return null;
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    byte[] frame=sky.Encode(!skyAck);
                    w.Write(frame.Length);w.Write(frame);
                    w.Write(OwnPads());
                    if(binding.Host){
                        long start=s.Position;
                        try{WriteStorms(w);}
                        catch(Exception e){
                            if(!fourLane || !ViewFault(e))throw;
                            s.SetLength(start);s.Position=start;w.Write(-1);
                            WarnFlight392("storm publish",e);
                        }
                        start=s.Position;
                        try{WriteImpact(w);}
                        catch(Exception e){
                            if(!fourLane || !ViewFault(e))throw;
                            s.SetLength(start);s.Position=start;w.Write(false);
                            WarnFlight392("publish",e);
                        }
                    }
                    else w.Write(GameClock.Instance.GetTimeAsDouble());
                    return s.ToArray();
                }
            }
            private void ReceiveSky(byte[] data)
            {
                if(sky==null && data==null)return;
                if(sky==null || data==null)throw new InvalidDataException("星图事件模式不匹配");
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    int len=r.ReadInt32();
                    if(len<1 || len>data.Length-4)throw new InvalidDataException("陨石交割长度错误");
                    var other=Ledger.Read(r.ReadBytes(len));
                    bool ack=other.Received==sky.Sent && other.Receipt==sky.Id;
                    if(!ack && (skyAck || other.Received!=sky.Sent-1 || other.Receipt!=sky.Previous))
                        throw new InvalidDataException("星图事件回执分叉");
                    if(other.Sent==sky.Received){
                        if(other.Id!=sky.Receipt || skyInbox!=null)throw new InvalidDataException("星图事件编号分叉");
                    }else{
                        if(other.Sent!=sky.Received+1 || other.Previous!=sky.Receipt || other.Cargo.Length==0 ||
                           (skyInbox!=null && (skyInbox.Id!=other.Id || !skyInbox.Cargo.SequenceEqual(other.Cargo))))
                            throw new InvalidDataException("星图事件序列或内容分叉");
                        skyInbox=other;
                    }
                    peerPads=r.ReadInt32();
                    if(peerPads<0 || peerPads>4096)throw new InvalidDataException("对方打印舱计数无效");
                    if(!binding.Host){
                        bool storm=true;
                        try{ReadStorms(r);storm=false;ReadImpact(r);}
                        catch(Exception e){
                            if(!fourLane || !ViewFault(e))throw;
                            // This is the final, optional flight snapshot, after the ledger.
                            WarnFlight392(storm?"storm apply":"apply",e);r.BaseStream.Position=data.Length;
                        }
                    }
                    else ReceiveStormTime(r.ReadDouble());
                    if(r.BaseStream.Position!=data.Length)throw new InvalidDataException("星图事件数据多余");
                    skyReady=true;skyAck=ack;
                }
            }

            private bool TickSky()
            {
                if(PublicHold108)return false;
                if(!SkyOnline() || staged!=null || committing!=null || !Game.Instance.CanSave())return false;
                QueueImpactReport112();
                if(binding.Host && skyAck && skyInbox==null &&
                   (Backlog==null || Backlog.Length==0))CheckTearVictory();
                if(skyAck && !fourLane){PublishStories();PublishMovies();}
                bool send=skyAck && Backlog!=null && Backlog.Length>0;
                if(skyInbox==null && !send)return false;
                if(CurrentHead()!=head)throw new InvalidDataException("星图事件存档分叉");
                var next=Ledger.Read(sky.Encode(true));
                if(send){
                    using(var r=new BinaryReader(new MemoryStream(Backlog,false))){
                        int count=0;
                        while(r.BaseStream.Position<r.BaseStream.Length && count++<12){
                            if(new Guid(r.ReadBytes(16))==Guid.Empty || r.ReadInt32()<0 || r.ReadString().Length>128)
                                throw new InvalidDataException("星图事件队列无效");
                        }
                        next.Cargo=Backlog.Take((int)r.BaseStream.Position).ToArray();
                        Backlog=Backlog.Skip(next.Cargo.Length).ToArray();
                    }
                    next.Previous=sky.Id;next.Id=Guid.NewGuid();next.Sent=checked(sky.Sent+1);
                }
                if(skyInbox!=null){
                    using(var r=new BinaryReader(new MemoryStream(skyInbox.Cargo,false))){
                        int count=0;
                        while(r.BaseStream.Position<r.BaseStream.Length){
                            var id=new Guid(r.ReadBytes(16));int world=r.ReadInt32();string item=r.ReadString();
                            if(++count>12 || id==Guid.Empty || world<0 || item.Length>128)
                                throw new InvalidDataException("无效星图事件");
                            if(item.StartsWith("@tear/",StringComparison.Ordinal))ReceiveTear(id,world,item);
                            else if(item.StartsWith("@impact/",StringComparison.Ordinal))ReceiveImpact(id,world,item);
                            else if(item.StartsWith("@story/",StringComparison.Ordinal))ReceiveStory(id,world,item);
                            else if(item.StartsWith("@film/",StringComparison.Ordinal))ReceiveMovie(world,item);
                            else ExecuteSky(id,world,item);
                        }
                    }
                    next.Receipt=skyInbox.Id;next.Received=skyInbox.Sent;
                }
                skyWrite=next;if(!fourLane)replica.Sky=next.Encode(true);
                BeginWrite(Ledger.Read(durable.Encode(true)));
                return true;
            }
            private void CommitSky(string path)
            {
                if(skyWrite.Sent!=sky.Sent)skyAck=false;
                if(skyWrite.Received!=sky.Received)skyInbox=null;
                sky=skyWrite;skyWrite=null;
                CommitTearVictory();
                CommitStories();
                Debug.Log("[Galaxy Sky] durable sent="+sky.Sent+" received="+sky.Received+" "+Path.GetFileName(path));
            }
        }
    }
}
