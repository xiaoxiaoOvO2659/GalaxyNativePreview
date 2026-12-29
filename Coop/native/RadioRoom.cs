using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // The host registers both directions. A guest advertises its
            // receiver requests and responds only to routes issued by the host.
            // IDs and sequence numbers belong to the authenticated PairRoom.
            private const int RadioCount=32, RadioBatch=32, RadioBacklog=8192;
            private const byte Offline=255;
            private sealed class RadioStream
            {
                internal int Id,From,Cell,To,Sequence,Generation;
                internal Guid Station;
                internal RadioEndpoint Link;
                internal LogicBroadcaster Source;
                internal int Level=-1;
                internal bool? InRange;
                internal readonly Queue<byte> Changes=new Queue<byte>();
            }
            private readonly Dictionary<int,RadioStream> listeners=new Dictionary<int,RadioStream>();
            private readonly Dictionary<int,RadioStream> transmit=new Dictionary<int,RadioStream>();
            private int nextRoute;

            private bool RadioRoute(int from,int cell,int to,bool sending)
            {
                if(!Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=from)return false;
                int peer=sending?to:from;
                if(!LocalPlanet(sending?from:to) || Owns(peer))return false;
                // A new receiver can subscribe before its planet's first
                // scene is published. The host already has the durable grant
                // and the guest may only publish to a host-issued request.
                var world=ClusterManager.Instance.GetWorld(peer);
                if(world==null || world.IsModuleInterior || (!sending && !PeerDestination(peer)))return false;
                if(fourLane && !PeerDestination(peer))return false;
                if(!fourLane && binding.Host && !Reassigned(replica,peer) && peer!=RemoteWorld && (savedGrants==null || Array.IndexOf(savedGrants,peer)<0))
                    return false;
                var a=ClusterManager.Instance.GetWorld(from).GetComponent<ClusterGridEntity>().Location;
                var b=ClusterManager.Instance.GetWorld(to).GetComponent<ClusterGridEntity>().Location;
                return AxialUtil.GetDistance(a,b)<=LogicBroadcaster.RANGE;
            }

            private void CollectListeners()
            {
                foreach(var old in listeners.Values.ToArray()){
                    var link=old.Link;
                    if(link==null || !radios.Contains(link) || link.Generation!=old.Generation ||
                        link.GetMyWorldId()!=old.To || !RadioRoute(old.From,old.Cell,old.To,false))
                        listeners.Remove(old.Id);
                }
                foreach(var link in radios){
                    if(link==null || !link.HasRemote || listeners.Values.Any(x=>x.Link==link))continue;
                    int to=link.GetMyWorldId();
                    if(!RadioRoute(link.Source,link.Cell,to,false))continue;
                    if(listeners.Count>=RadioCount)throw new InvalidDataException("跨玩家接收器超过每端 32 台");
                    var route=new RadioStream{Id=checked(++nextRoute),From=link.Source,Cell=link.Cell,To=to,
                        Station=Guid.ParseExact(link.Station,"N"),Link=link,Generation=link.Generation};
                    listeners.Add(route.Id,route);
                    Debug.Log("[Galaxy Radio] "+(binding.Host?"host route ":"subscribe ")+route.Id+" W"+route.From+" -> W"+route.To);
                }
            }
            private static bool SourceMatches(RadioStream route,LogicBroadcaster sender)
            {
                if(sender==null || Grid.PosToCell(sender)!=route.Cell || sender.GetMyWorldId()!=route.From)return false;
                var tag=sender.GetComponent<RadioEndpoint>();
                Guid id;
                return tag!=null && Guid.TryParseExact(tag.Station,"N",out id) && id==route.Station;
            }
            private void RadioWarning(string why){
                if(Time.realtimeSinceStartup<warnRadioAt)return;
                warnRadioAt=Time.realtimeSinceStartup+30;
                Debug.LogWarning("[Galaxy Radio] "+why);
                Show(LocaleGT.T("自动化信号异常，等待下次更新"));
            }
            private void Sample(RadioStream route)
            {
                var sender=route.Source;
                int value=Offline;
                if(sender!=null && sender.GetComponent<Operational>().IsOperational && sender.IsSpaceVisible()){
                    value=sender.GetCurrentValue();
                    if(value<0 || value>15){RadioWarning("Unknown signal "+value);return;}
                }
                if(route.Level==value)return;
                if(route.Changes.Count>=RadioBacklog){RadioWarning("Sender backlog full, resampling after drain");return;}
                route.Changes.Enqueue((byte)value);
                route.Level=value;
            }
            internal void RadioChanged(LogicBroadcaster sender)
            {
                foreach(var route in transmit.Values)
                    if(route.Source==sender && sender!=null)Sample(route);
            }
            private bool RadioOnline()
            {
                if(fourLane)return ControlReady108;
                return fault==null && peerInstance!=Guid.Empty && Time.realtimeSinceStartup-lastContact<=15f;
            }
            internal bool HasSignal(RadioEndpoint link)
            {
                return RadioOnline() && listeners.Values.Any(s=>s.Link==link && s.Generation==link.Generation &&
                    s.Level>=0 && s.Level!=Offline);
            }
            private static readonly System.Reflection.MethodInfo rangeStatus=
                HarmonyLib.AccessTools.Method(typeof(LogicBroadcastReceiver),"UpdateRangeStatus");
            internal void ClockRadio()
            {
                if(!RadioOnline())return;
                foreach(var sub in listeners.Values){
                    var link=sub.Link;
                    if(link==null || link.Generation!=sub.Generation || !radios.Contains(link))continue;
                    var rx=link.GetComponent<LogicBroadcastReceiver>();
                    var source=link.FindMirror();
                    bool inRange=source!=null && LogicBroadcastReceiver.CheckRange(source.gameObject,rx.gameObject);
                    if(sub.Changes.Count!=0)sub.Level=sub.Changes.Dequeue();
                    bool valid=inRange && sub.Level>=0 && sub.Level!=Offline;
                    var op=rx.GetComponent<Operational>();
                    op.SetFlag(LogicBroadcastReceiver.validChannelInRange,valid);
                    if(sub.InRange!=inRange){
                        rangeStatus.Invoke(rx,new object[]{inRange});
                        sub.InRange=inRange;
                    }
                    // Hold the last output while unavailable, as vanilla does.
                    if(!valid || !rx.IsSpaceVisible() || !op.IsOperational)continue;
                    var ports=rx.GetComponent<LogicPorts>();
                    if(ports.GetOutputValue(rx.PORT_ID)!=sub.Level)ports.SendSignal(rx.PORT_ID,sub.Level);
                }
            }
            private void CloseRadio()
            {
                transmit.Clear();
                listeners.Clear();
            }
            private byte[] SendRadio()
            {
                if(durable==null)return null;
                CollectListeners();
                using(var s=new MemoryStream())
                using(var w=new BinaryWriter(s)){
                    w.Write((byte)listeners.Count);
                    foreach(var route in listeners.Values){
                        w.Write(route.Id);w.Write(route.Station.ToByteArray());
                        w.Write(route.From);w.Write(route.Cell);w.Write(route.To);
                    }
                    w.Write((byte)transmit.Count);
                    foreach(var route in transmit.Values){
                        if(!SourceMatches(route,route.Source))
                            route.Source=Components.LogicBroadcasters.FirstOrDefault(b=>SourceMatches(route,b));
                        Sample(route);
                        if(!fourLane && fault!=null)throw new InvalidDataException(fault);
                        int count=Math.Min(RadioBatch,route.Changes.Count);
                        w.Write(route.Id);w.Write(route.Sequence);w.Write((byte)count);
                        for(int i=0;i<count;i++)w.Write(route.Changes.Dequeue());
                        route.Sequence=checked(route.Sequence+count);
                    }
                    return s.ToArray();
                }
            }
            private void ReceiveRadio(byte[] frame)
            {
                if(durable==null && frame==null)return;
                if(durable==null || frame==null)throw new InvalidDataException("自动化会话不匹配");
                using(var r=new CrewReader(frame)){
                    int n=r.ReadByte();
                    if(n>RadioCount)throw new InvalidDataException("跨星自动化路由过多");
                    var keep=new HashSet<int>();
                    for(int i=0;i<n;i++){
                        int id=r.ReadInt32();
                        var station=new Guid(r.ReadBytes(16));
                        int from=r.ReadInt32(),cell=r.ReadInt32(),to=r.ReadInt32();
                        if(id<=0 || !keep.Add(id) || station==Guid.Empty || !RadioRoute(from,cell,to,true))
                            throw new InvalidDataException("无效的信号归属、射程或路由 W"+from+" -> W"+to);
                        RadioStream route;
                        if(!transmit.TryGetValue(id,out route)){
                            route=new RadioStream{Id=id,Station=station,From=from,Cell=cell,To=to};
                            transmit.Add(id,route);
                            Debug.Log("[Galaxy Radio] "+(binding.Host?"host approved ":"host requested ")+id+" W"+from+" -> W"+to);
                        }else if(route.Station!=station || route.From!=from || route.Cell!=cell || route.To!=to)
                            throw new InvalidDataException("自动化频道在传输中改变");
                    }
                    foreach(int id in transmit.Keys.Where(k=>!keep.Contains(k)).ToArray())transmit.Remove(id);
                    int streams=r.ReadByte();
                    if(streams!=listeners.Count)throw new InvalidDataException("自动化订阅数量不一致");
                    keep.Clear();
                    for(int i=0;i<streams;i++){
                        int id=r.ReadInt32(),first=r.ReadInt32(),count=r.ReadByte();
                        RadioStream sub;
                        if(!listeners.TryGetValue(id,out sub) || !keep.Add(id) || first!=sub.Sequence || count>RadioBatch)
                            throw new InvalidDataException("自动化事件乱序或订阅已过期");
                        if(sub.Changes.Count+count>RadioBacklog)throw new InvalidDataException("接收器积压超过 8192 次变化，请恢复模拟后重连");
                        for(int j=0;j<count;j++){
                            byte value=r.ReadByte();
                            if(value>15 && value!=Offline)throw new InvalidDataException("未知自动化事件");
                            sub.Changes.Enqueue(value);
                        }
                        sub.Sequence=checked(sub.Sequence+count);
                    }
                    if(!r.IsFinished)throw new InvalidDataException("多余自动化数据");
                }
            }
        }
    }
}
