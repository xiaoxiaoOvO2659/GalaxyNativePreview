using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Newtonsoft.Json;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // Keep the original SaveLoadRoot payload as evidence for components
            // without a live adapter. It is never passed to a game deserializer.
            private const int BuildingArchive=-54001;
            private static void WriteBuildings(BinaryWriter output,List<SceneEntry> rows,bool transfer=false)
            {
                int count=rows.Count(e=>e.Kind=="building");
                output.Write(BuildingArchive);
                output.Write(count);
                var stream=output.BaseStream;
                long start=stream.Position;
                output.Write(0);
                using(var scratch=new MemoryStream())
                using(var body=new BinaryWriter(scratch))
                using(var zip=new DeflateStream(stream,System.IO.Compression.CompressionLevel.Fastest,true))
                using(var records=new BinaryWriter(zip)){
                    records.Write(1);
                    records.Write(count);
                    foreach(var e in rows){
                        if(e.Kind!="building")continue;
                        scratch.SetLength(0);
                        try{
                            var root=e.Local.GetComponent<SaveLoadRoot>();
                            if(root==null)throw new InvalidDataException("建筑缺少原版保存组件 "+e.Tag);
                            root.Save(body);
                        }catch(Exception ex){
                            if(transfer)throw;
                            // This opaque archive is not deserialized for display.
                            ViewWarning("legacy building "+e.Tag,ex);
                            scratch.SetLength(0);
                        }
                        records.Write(e.Cell);records.Write(e.Tag);
                        records.Write((int)scratch.Length);records.Write(scratch.GetBuffer(),0,(int)scratch.Length);
                        if(stream.Position-start>(transfer?OwnerStream.SceneLimit:SnapshotCodec.Limit))throw new InvalidDataException("建筑原版记录超过容量");
                    }
                    scratch.SetLength(0);
                    KSerialization.Manager.SerializeDirectory(body);
                    records.Write((int)scratch.Length);records.Write(scratch.GetBuffer(),0,(int)scratch.Length);
                }
                long end=stream.Position;
                if(end-start-4>(transfer?OwnerStream.SceneLimit:SnapshotCodec.Limit))throw new InvalidDataException("建筑原版记录超过容量");
                stream.Position=start;output.Write(checked((int)(end-start-4)));stream.Position=end;
            }
            private static int ReadBuildings(BinaryReader r,List<SceneEntry> rows,bool transfer,out byte[] original,int buildingCount)
            {
                original=null;
                int marker=r.ReadInt32();
                if(marker!=BuildingArchive)return marker; // pre-54 durable handoff
                int count=r.ReadInt32(),size=r.ReadInt32();
                if(count!=buildingCount || size<=0 || size>(transfer?OwnerStream.SceneLimit:SnapshotCodec.Limit) ||
                    size>r.BaseStream.Length-r.BaseStream.Position-4)throw new InvalidDataException("建筑原版记录不完整");
                foreach(var e in rows)
                    if(e.Kind=="building" && !IsSite(e) && e.Tag==NuclearReactorConfig.ID && e.Device.Reaction==null)
                        throw new InvalidDataException("缺少反应堆阶段，停止覆盖");
                if(transfer)original=r.ReadBytes(size);
                else r.BaseStream.Position+=size; // already retained by the planet snapshot
                return r.ReadInt32();
            }

            // Never deserialize a remote object graph over a running local one.
            // The local prefab and a bounded schema select the native transitions.
            private sealed class ReactorView
            {
                [JsonProperty(Required=Required.Always)] public int Mode;
                public float Elapsed,Remaining,Spent,EmitClock,Emission;
                public int Cycles;
                public bool CanVent,Emitting;
            }
            private static int ReactorMode(Reactor.StatesInstance s)
            {
                if(s.IsInsideState(s.sm.dead) || s.sm.melted.Get(s))return 3;
                if(s.IsInsideState(s.sm.meltdown) || s.sm.meltingDown.Get(s))return 2;
                return s.IsInsideState(s.sm.on) || s.sm.reactionUnderway.Get(s)?1:0;
            }
            private static ReactorView CaptureReactor(Reactor r)
            {
                var s=r.smi;
                if(s==null)throw new InvalidDataException("反应堆尚未加载，无法发布");
                var emitter=r.GetComponent<RadiationEmitter>();
                return new ReactorView{Mode=ReactorMode(s),Elapsed=s.sm.timeSinceMeltdown.Get(s),
                    Emission=emitter.emitRads,Emitting=emitter.IsSimActive,
                    Remaining=s.sm.meltdownMassRemaining.Get(s),CanVent=s.sm.canVent.Get(s),
                    Cycles=r.numCyclesRunning,Spent=ControlField<float>(r,"spentFuel"),
                    EmitClock=ControlField<float>(r,"timeSinceMeltdownEmit")};
            }
            private static void CheckBuildingState(string tag,Equipment d)
            {
                var v=d.Reaction;
                if(v!=null && (tag!=NuclearReactorConfig.ID || v.Mode<0 || v.Mode>3 ||
                    !(v.Elapsed>=0 && v.Elapsed<1e12f && v.Remaining>=0 && v.Remaining<=1e8f &&
                    v.Spent>=0 && v.Spent<=1e8f && v.EmitClock>=0 && v.EmitClock<1e8f &&
                    v.Emission>=0 && v.Emission<=4800) ||
                    v.Cycles<0 || (v.Mode==2 && v.Remaining<=0)))
                    throw new InvalidDataException("反应堆状态无效");
                if(d.HP<0 || (d.Broken.HasValue && !d.HP.HasValue) ||
                    (d.Broken==false && d.HP==0))throw new InvalidDataException("建筑损坏状态无效");
            }
            private static void RestoreReactor(GameObject obj,ReactorView v)
            {
                var r=obj.GetComponent<Reactor>();
                if(r==null || r.smi==null)throw new InvalidDataException("目标缺少反应堆状态机");
                var s=r.smi;
                var sm=s.sm;
                // Enter the saved phase directly. Never replay fuel consumption or the explosion.
                bool change=v.Mode==3?!s.IsInsideState(sm.dead):v.Mode==2?!s.IsInsideState(sm.meltdown):
                    v.Mode==1?!s.IsInsideState(sm.on):!s.IsInsideState(sm.off);
                if(change){
                    sm.melted.Set(false,s);sm.meltingDown.Set(false,s);sm.reactionUnderway.Set(false,s);
                    if(!s.IsInsideState(sm.off))s.GoTo(sm.off);
                }
                sm.timeSinceMeltdown.Set(v.Elapsed,s);
                sm.meltdownMassRemaining.Set(v.Remaining,s);
                sm.canVent.Set(v.CanVent,s);
                if(change){
                    if(v.Mode==3)s.GoTo(sm.dead);
                    if(v.Mode==2)s.GoTo(sm.meltdown.loop);
                    if(v.Mode==1)s.GoTo(sm.on.reacting);
                }
                r.numCyclesRunning=v.Cycles;
                ControlSet(r,"spentFuel",v.Spent);
                ControlSet(r,"timeSinceMeltdownEmit",v.EmitClock);
                var emitter=r.GetComponent<RadiationEmitter>();
                if(emitter.emitRads!=v.Emission){emitter.emitRads=v.Emission;emitter.Refresh();}
                if(emitter.IsSimActive!=v.Emitting)emitter.SetEmitting(v.Emitting);
                if(ReactorMode(s)!=v.Mode)throw new InvalidDataException("反应堆阶段恢复失败");
            }

            private static readonly System.Reflection.FieldInfo healthMachine=AccessTools.Field(typeof(BuildingHP),"smi");
            private static void CaptureHealth(Equipment data,BuildingHP hp)
            {
                if(hp==null)return;
                data.HP=hp.HitPoints;
                data.Broken=null;
                // A partly repaired machine can still be in the broken state.
                if(hp.HitPoints>0 && hp.HitPoints<hp.MaxHitPoints){
                    var s=(BuildingHP.SMInstance)healthMachine.GetValue(hp);
                    if(s!=null && s.IsInsideState(s.sm.damaged))data.Broken=true;
                }
            }
            private static void RestoreHealth(Equipment data,BuildingHP hp)
            {
                if(hp==null || !data.HP.HasValue)return;
                int n=data.HP.Value;
                if(n<0 || n>hp.MaxHitPoints)throw new InvalidDataException("建筑耐久超出范围");
                if(n==hp.MaxHitPoints && hp.HitPoints==n && data.Broken!=true)return;
                var s=(BuildingHP.SMInstance)healthMachine.GetValue(hp);
                if(s==null)throw new InvalidDataException("建筑耐久尚未加载");
                bool broken=n==0 || data.Broken==true;
                if(broken && hp.destroyOnDamaged)throw new InvalidDataException("建筑正在销毁，请在销毁完成后重试");
                if(n!=hp.HitPoints)hp.SetHitPoints(n);
                if(broken){
                    if(!s.IsInsideState(s.sm.damaged))s.GoTo(s.sm.damaged);
                    else s.UpdateMeter();
                }else if(n<hp.MaxHitPoints){
                    if(!s.IsInsideState(s.sm.healthy.imperfect))s.GoTo(s.sm.healthy.imperfect.waiting);
                    else s.UpdateMeter();
                }else if(!s.IsInsideState(s.sm.healthy.perfect))s.GoTo(s.sm.healthy.perfect);
            }

            // Read-only subscriptions omit assignments, crew references and work requests.
            private sealed class PanelView
            {
                public string Name;
                public string[] Filter;
                public float? Limit;
                public CabinControl Control;
                public bool? Automatic,ForbidSeeds;
                public string Recipe;
                public CabinDoor Door;
            }
            private static PanelView CapturePanel(GameObject obj)
            {
                var name=obj.GetComponent<UserNameable>();
                var cap=obj.GetComponent<IUserControlledCapacity>();
                var filter=obj.GetComponent<TreeFilterable>();
                var control=CaptureControls(obj);
                var work=new CabinSettings();
                CaptureWork(obj,work,true);
                if(name==null && cap==null && filter==null && control==null && work.Door==null &&
                    !work.Automatic.HasValue && !work.ForbidSeeds.HasValue)return null;
                var v=new PanelView{Control=control,Automatic=work.Automatic,ForbidSeeds=work.ForbidSeeds,
                    Recipe=work.Recipe,Door=work.Door};
                if(name!=null)v.Name=name.savedName;
                if(cap!=null && cap.UserMaxCapacity>=cap.MinCapacity && cap.UserMaxCapacity<=cap.MaxCapacity)
                    v.Limit=cap.UserMaxCapacity;
                if(filter!=null)v.Filter=filter.AcceptedTags.Select(t=>t.Name).ToArray();
                return v;
            }
            private static void RestorePanel(GameObject obj,PanelView v)
            {
                if(v==null)return;
                var name=obj.GetComponent<UserNameable>();
                if(name!=null && !string.IsNullOrEmpty(v.Name) && v.Name.Length<=256 && name.savedName!=v.Name)name.SetName(v.Name);
                var cap=obj.GetComponent<IUserControlledCapacity>();
                if(cap!=null && v.Limit>=cap.MinCapacity && v.Limit<=cap.MaxCapacity && cap.UserMaxCapacity!=v.Limit)
                    cap.UserMaxCapacity=v.Limit.Value;
                var filter=obj.GetComponent<TreeFilterable>();
                if(filter!=null && v.Filter!=null){
                    if(v.Filter.Length>8192 || v.Filter.Any(t=>string.IsNullOrEmpty(t) || t.Length>256))
                        throw new InvalidDataException("订阅过滤设置错误");
                    var tags=new HashSet<Tag>(v.Filter.Select(t=>new Tag(t)));
                    if(!tags.SetEquals(filter.AcceptedTags))filter.UpdateFilters(tags);
                }
                if(v.Control!=null)RestoreControls(obj,v.Control,true);
                if(v.Automatic.HasValue || v.ForbidSeeds.HasValue || v.Door!=null)
                    RestoreWork(obj,new CabinSettings{Automatic=v.Automatic,ForbidSeeds=v.ForbidSeeds,
                        Recipe=v.Recipe,Door=v.Door},new List<MinionIdentity>(),true);
            }
        }
    }
}
