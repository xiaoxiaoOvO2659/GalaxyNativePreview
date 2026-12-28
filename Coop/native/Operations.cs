using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            private sealed class PendingOrder
            {
                public bool Remove,Toggle,Sweep;
                public int Priority,Level;
                public float? Remaining;
            }
            private static PendingOrder ReadPending(GameObject obj,bool item)
            {
                bool remove=false,toggle=false;
                float? remaining=null;
                if(item){
                    if(!obj.HasTag(GameTags.Garbage) || obj.GetComponent<Clearable>()==null)return null;
                }else{
                    var d=obj.GetComponent<Deconstructable>();
                    var b=obj.GetComponent<BuildingEnabledButton>();
                    remove=d!=null && d.IsMarkedForDeconstruction();
                    toggle=b!=null && ControlField<bool>(b,"queuedToggle");
                    if(!remove && !toggle)return null;
                    if(remove && d.WorkTimeRemaining>=0 && d.WorkTimeRemaining<1e8f)remaining=d.WorkTimeRemaining;
                }
                var priority=obj.GetComponent<Prioritizable>();
                var p=priority!=null?priority.GetMasterPriority():new PrioritySetting(PriorityScreen.PriorityClass.basic,5);
                return new PendingOrder{Sweep=item,Remove=remove,Toggle=toggle,Priority=WirePriority(p),
                    Level=(int)p.priority_class,Remaining=remaining};
            }
            private static void ValidatePending(SceneEntry e)
            {
                var p=e.Pending;
                if(p==null)return;
                if((p.Sweep?e.Kind!="item" || p.Remove || p.Toggle:e.Kind!="building" || e.Cabin!=null) ||
                    p.Priority<1 || p.Priority>9 || !Enum.IsDefined(typeof(PriorityScreen.PriorityClass),(PriorityScreen.PriorityClass)p.Level) ||
                    (p.Remaining.HasValue && !(p.Remaining>=0 && p.Remaining<1e8f)))
                    throw new InvalidDataException("待处理工单参数无效");
            }
            private static void RestorePending(SceneEntry e)
            {
                var p=e.Pending;
                var obj=e.Local;
                if(e.Kind=="item"){
                    var clear=obj.GetComponent<Clearable>();
                    if(clear==null)return;
                    if(p!=null)clear.MarkForClear();
                    else if(obj.HasTag(GameTags.Garbage))clear.CancelClearing();
                }else{
                    var d=obj.GetComponent<Deconstructable>();
                    if(d!=null){
                        if(p!=null && p.Remove){
                            if(!d.IsMarkedForDeconstruction())d.QueueDeconstruction(false);
                            if(p.Remaining.HasValue)d.WorkTimeRemaining=p.Remaining.Value;
                        }else if(d.IsMarkedForDeconstruction())d.CancelDeconstruction();
                    }
                    RestoreToggle(obj,p!=null && p.Toggle);
                }
                if(p==null)return;
                var priority=obj.GetComponent<Prioritizable>();
                if(priority!=null)priority.SetMasterPriority(new PrioritySetting((PriorityScreen.PriorityClass)p.Level,p.Priority));
            }
            // Restore requests, never the previous worker, reservations or Chore instances.
            private sealed class DigState
            {
                public int Flags,Priority,Level;
                public float Damage;
            }
            private static void CaptureDigs(WorldContainer w,List<SceneEntry> rows,HashSet<int> cells=null)
            {
                foreach(var dig in Components.Diggables.Items){
                    if(dig==null || !dig.gameObject.activeInHierarchy || dig.digTypeFlags==0)continue;
                    int cell=Grid.PosToCell(dig.gameObject);
                    if(!InWorld(w,cell) || (cells!=null && !cells.Contains(cell)) || Diggable.GetDiggable(cell)!=dig)continue;
                    // Constructable.PlaceDiggables owns its prerequisites.
                    if(dig.choreTypeIdHash==Db.Get().ChoreTypes.BuildDig.IdHash)continue;
                    var p=dig.GetComponent<Prioritizable>().GetMasterPriority();
                    var pos=Grid.CellToPosCBC(cell,Grid.SceneLayer.Move);
                    rows.Add(new SceneEntry{Kind="dig",Tag=DigPlacerConfig.ID,Cell=cell,X=pos.x,Y=pos.y,Local=dig.gameObject,
                        Dig=new DigState{Flags=dig.digTypeFlags,Priority=WirePriority(p),Level=(int)p.priority_class,
                            Damage=Grid.Damage[cell]}});
                }
            }
            private static void ValidateDig(WorldContainer w,SceneEntry e)
            {
                var d=e.Dig;
                if(w.IsModuleInterior || e.Tag!=DigPlacerConfig.ID || e.Device!=null || e.Cabin!=null || e.Items!=null ||
                    e.Links.HasValue || e.Parked!=null || d==null || d.Flags<1 || d.Flags>3 || d.Priority<1 || d.Priority>9 ||
                    !Enum.IsDefined(typeof(PriorityScreen.PriorityClass),(PriorityScreen.PriorityClass)d.Level) ||
                    !(d.Damage>=0 && d.Damage<1))throw new InvalidDataException("挖掘工单无效");
            }
            private static GameObject SpawnDig(SceneEntry e)
            {
                var prior=Diggable.GetDiggable(e.Cell);
                if(prior!=null)return prior.gameObject;
                // PlaceDig reads the viewing player's filter. Use the native placer
                // with the sender's already resolved tile/backwall mask instead.
                var obj=GameUtil.KInstantiate(Assets.GetPrefab(new Tag(DigPlacerConfig.ID)),
                    Grid.CellToPosCBC(e.Cell,Grid.SceneLayer.Move),Grid.SceneLayer.Move);
                obj.GetComponent<Diggable>().digTypeFlags=e.Dig.Flags;
                obj.SetActive(true);
                return obj;
            }
            private static void RestoreDig(SceneEntry e)
            {
                var d=e.Dig;
                var dig=e.Local.GetComponent<Diggable>();
                dig.SetDigTypeFlags(d.Flags,true);
                e.Local.GetComponent<Prioritizable>().SetMasterPriority(
                    new PrioritySetting((PriorityScreen.PriorityClass)d.Level,d.Priority));
                Grid.Damage[e.Cell]=d.Damage;
            }

            private static bool IsSite(SceneEntry e)
            {
                return e.Kind=="building" && e.Cabin!=null && e.Cabin.Planned;
            }
            private static void ValidateSite(SceneEntry e,BuildingDef def)
            {
                var v=e.Cabin;
                if(!Buildable(def) || !def.ShowInBuildMenu || e.Materials==null || e.Materials.Length==0 ||
                    e.Materials.Any(x=>string.IsNullOrEmpty(x) || x.Length>160) ||
                    ElementLoader.GetElement(new Tag(e.Materials[0]))==null ||
                    (v.Replacement && def.ReplacementLayer==ObjectLayer.NumLayers) ||
                    v.Remove || v.Connections< -1 || v.Connections>15 || v.Priority<0 || v.Priority>9 ||
                    (v.Remaining.HasValue && !(v.Remaining>=0 && v.Remaining<1e8f)) ||
                    e.Device==null || e.Device.Reaction!=null || e.Device.Machine!=null || e.Parked!=null)
                    throw new InvalidDataException("施工工单无效 "+e.Tag);
            }
            private static bool SameSite(SceneEntry incoming,SceneEntry old)
            {
                if(incoming.Rotation!=old.Rotation || incoming.Cabin.Replacement!=old.Cabin.Replacement ||
                    !incoming.Materials.SequenceEqual(old.Materials))return false;
                // Changing the delivered ingredients requires a fresh native fetch list.
                var stores=old.Local.GetComponents<Storage>();
                if(stores.Length!=incoming.Device.Stores.Length)return false;
                for(int i=0;i<stores.Length;i++){
                    var live=Stored(stores[i]).Select(StackOf).ToArray();
                    var want=incoming.Device.Stores[i];
                    if(live.Length!=want.Length)return false;
                    for(int k=0;k<live.Length;k++)
                        if(live[k].Tag!=want[k].Tag || live[k].Element!=want[k].Element || live[k].Mass!=want[k].Mass ||
                            live[k].Temp!=want[k].Temp || live[k].Disease!=want[k].Disease || live[k].Count!=want[k].Count)return false;
                }
                return true;
            }
            private static GameObject InstantiateSite(SceneEntry e,BuildingDef def,IList<Tag> materials)
            {
                // Like BuildingDef.TryReplaceTile, set the flag before Instantiate:
                // OnPrefabInit can otherwise mark the plan over a live pipe.
                var template=def.BuildingUnderConstruction.GetComponent<Constructable>();
                if(template==null)throw new InvalidDataException("施工对象丢失 "+e.Tag);
                bool previous=template.IsReplacementTile;
                GameObject obj;
                try{
                    template.IsReplacementTile=e.Cabin.Replacement;
                    obj=def.Instantiate(Grid.CellToPosCBC(e.Cell,Grid.SceneLayer.Building),(Orientation)e.Rotation,materials);
                }finally{template.IsReplacementTile=previous;}
                var rot=obj.GetComponent<Rotatable>();
                if(rot!=null && e.Rotation!=0)rot.SetOrientation((Orientation)e.Rotation);
                return obj;
            }
            private static GameObject SpawnSite(SceneEntry e,BuildingDef def)
            {
                var obj=InstantiateSite(e,def,e.Materials.Select(x=>new Tag(x)).ToList());
                // Before OnSpawn -> FetchList2.Submit(check_storage_contents:true).
                var stores=obj.GetComponents<Storage>();
                if(stores.Length!=e.Device.Stores.Length)throw new InvalidDataException("施工仓位不匹配 "+e.Tag);
                for(int i=0;i<stores.Length;i++)
                    if(e.Device.Stores[i].Length!=0)FillCabinStore(stores[i],e.Cell,e.Device.Stores[i]);
                return obj;
            }
            private static void RestoreSite(SceneEntry e)
            {
                var v=e.Cabin;
                var obj=e.Local;
                var task=obj.GetComponent<Constructable>();
                if(task==null)throw new InvalidDataException("施工对象丢失 "+e.Tag);
                if(v.Connections>=0)CabinConnections(obj,e.Cell,v.Connections,false);
                var level=(PriorityScreen.PriorityClass)v.PriorityClass;
                if(v.Priority>0 && Enum.IsDefined(typeof(PriorityScreen.PriorityClass),level))
                    obj.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(level,v.Priority));
                if(v.Remaining.HasValue)task.WorkTimeRemaining=v.Remaining.Value;
            }

            private sealed class WorkClock
            {
                public int Index;
                public string Kind;
                public float Time;
            }
            private sealed class MachineState
            {
                public float? Joules,Refill,Heater,Pressure,Salt;
                public int SaltMode;
                public bool? Toggle;
                public bool[] Delivery;
                public WorkClock[] Work;
                public SteamBuffer Steam;
            }
            private sealed class SteamBuffer
            {
                public float Mass,Temp;
                public byte Disease;
                public int Count;
            }
            private static MachineState CaptureMachine(GameObject obj)
            {
                var state=new MachineState();
                var generator=obj.GetComponent<Generator>();
                if(generator!=null)state.Joules=generator.JoulesAvailable;
                var energy=obj.GetComponent<EnergyGenerator>();
                if(energy!=null && !energy.ignoreBatteryRefillPercent)state.Refill=energy.GetSliderValue(0);
                var steam=obj.GetComponent<SteamTurbine>();
                if(steam!=null)state.Steam=new SteamBuffer{Mass=ControlField<float>(steam,"storedMass"),
                    Temp=ControlField<float>(steam,"storedTemperature"),Disease=ControlField<byte>(steam,"diseaseIdx"),
                    Count=ControlField<int>(steam,"diseaseCount")};
                var heater=obj.GetComponent<SpaceHeater>();
                if(heater!=null && heater.produceHeat && heater.maxPower>heater.minPower)
                    state.Heater=heater.CurrentPowerConsumption;
                var well=obj.GetComponent<OilWellCap>();
                if(well!=null)state.Pressure=well.GetSliderValue(0);
                var salt=obj.GetComponent<Desalinator>();
                if(salt!=null){
                    var s=salt.smi;
                    state.Salt=salt.SaltStorageLeft;
                    if(s.IsInsideState(s.sm.full) || s.IsInsideState(s.sm.fullWaitingForEmpty))state.SaltMode=1;
                    if(s.IsInsideState(s.sm.earlyEmpty) || s.IsInsideState(s.sm.earlyWaitingForEmpty))state.SaltMode=2;
                }
                var button=obj.GetComponent<BuildingEnabledButton>();
                if(button!=null && ControlField<bool>(button,"queuedToggle"))state.Toggle=true;
                var manual=obj.GetComponents<ManualDeliveryKG>().Where(m=>m.allowPause).ToArray();
                if(manual.Length!=0)state.Delivery=manual.Select(m=>ControlField<bool>(m,"userPaused")).ToArray();
                var tasks=obj.GetComponents<Workable>();
                var clocks=new List<WorkClock>();
                for(int i=0;i<tasks.Length;i++){
                    var t=tasks[i];
                    if(t is Deconstructable || t is Constructable)continue;
                    if(t.WorkTimeRemaining>=0 && t.WorkTimeRemaining<t.workTime && t.WorkTimeRemaining<1e8f)
                        clocks.Add(new WorkClock{Index=i,Kind=t.GetType().Name,Time=t.WorkTimeRemaining});
                }
                if(clocks.Count!=0)state.Work=clocks.ToArray();
                return state.Joules.HasValue || state.Steam!=null || state.Heater.HasValue || state.Pressure.HasValue ||
                    state.Salt.HasValue || state.Toggle.HasValue || state.Delivery!=null || state.Work!=null?state:null;
            }

            private static void RestoreMachine(GameObject obj,MachineState v,bool owner)
            {
                var invalid=new InvalidDataException("设备运行参数不匹配 "+obj.name);
                if(v.Joules.HasValue){
                    var g=obj.GetComponent<Generator>();
                    if(g==null || !(v.Joules>=0 && v.Joules<=1e9f))throw invalid;
                    // ApplyDeltaJoules on transformers also debits the input battery.
                    // Restore the serialized output buffer without issuing that transaction twice.
                    g.AssignJoulesAvailable(v.Joules.Value);
                }
                if(v.Refill.HasValue){
                    var gen=obj.GetComponent<EnergyGenerator>();
                    if(gen==null || !(v.Refill>=0 && v.Refill<=100))throw invalid;
                    gen.SetSliderValue(v.Refill.Value,0);
                }
                if(v.Steam!=null){
                    var t=obj.GetComponent<SteamTurbine>();
                    var b=v.Steam;
                    if(t==null || !(b.Mass>=0 && b.Mass<=1e6f) ||
                        b.Count<0 || (b.Disease!=255 && b.Disease>=Db.Get().Diseases.resources.Count))throw invalid;
                    if(b.Mass>0 && !Heat381.Valid(b.Temp))b.Temp=Heat381.Matter(b.Temp,SimHashes.Steam,b.Mass,ControlField<float>(t,"storedTemperature"));
                    if(b.Mass==0 && !Heat381.Valid(b.Temp))b.Temp=0;
                    ControlSet(t,"storedMass",b.Mass);ControlSet(t,"storedTemperature",b.Temp);
                    ControlSet(t,"diseaseIdx",b.Disease);ControlSet(t,"diseaseCount",b.Count);
                }
                if(v.Heater.HasValue){
                    var heater=obj.GetComponent<SpaceHeater>();
                    if(heater==null || !heater.produceHeat || !(heater.maxPower>heater.minPower &&
                        v.Heater>=heater.minPower && v.Heater<=heater.maxPower))throw invalid;
                    if(heater.CurrentPowerConsumption!=v.Heater.Value)
                        heater.SetUserSpecifiedPowerConsumptionValue(v.Heater.Value);
                }
                if(v.Pressure.HasValue){
                    var well=obj.GetComponent<OilWellCap>();
                    if(well==null || !(v.Pressure>=well.GetSliderMin(0) && v.Pressure<=well.GetSliderMax(0)))throw invalid;
                    well.SetSliderValue(v.Pressure.Value,0);
                }
                if(v.Salt.HasValue){
                    var salt=obj.GetComponent<Desalinator>();
                    if(salt==null || !(v.Salt>=-1e6f && v.Salt<=salt.maxSalt) || v.SaltMode<0 || v.SaltMode>2)throw invalid;
                    var s=salt.smi;
                    salt.SaltStorageLeft=v.Salt.Value;
                    if(owner && v.SaltMode==1 && !s.IsInsideState(s.sm.fullWaitingForEmpty))s.GoTo(s.sm.fullWaitingForEmpty);
                    if(owner && v.SaltMode==2 && !s.IsInsideState(s.sm.earlyWaitingForEmpty))s.GoTo(s.sm.earlyWaitingForEmpty);
                }
                if(!owner)return;
                if(v.Delivery!=null){
                    var targets=obj.GetComponents<ManualDeliveryKG>().Where(m=>m.allowPause).ToArray();
                    if(targets.Length!=v.Delivery.Length)throw invalid;
                    for(int i=0;i<targets.Length;i++){
                        if(ControlField<bool>(targets[i],"userPaused")==v.Delivery[i])continue;
                        AccessTools.Method(typeof(ManualDeliveryKG),v.Delivery[i]?"OnPause":"OnResume").Invoke(targets[i],null);
                    }
                }
                if(v.Work!=null){
                    var tasks=obj.GetComponents<Workable>();
                    if(v.Work.Length>tasks.Length)throw invalid;
                    foreach(var w in v.Work){
                        if(w==null || (uint)w.Index>=(uint)tasks.Length || !(w.Time>=0 && w.Time<1e8f))throw invalid;
                        var t=tasks[w.Index];
                        if(t.GetType().Name!=w.Kind || t is Constructable || t is Deconstructable)throw invalid;
                        t.WorkTimeRemaining=w.Time;
                    }
                }
            }
            private static void RestoreToggle(GameObject obj,bool queued)
            {
                var button=obj.GetComponent<BuildingEnabledButton>();
                if(button!=null && ControlField<bool>(button,"queuedToggle")!=queued)
                    AccessTools.Method(typeof(BuildingEnabledButton),"OnMenuToggle").Invoke(button,null);
            }
            private static void RefreshOwnerNetworks()
            {
                // Only flag the native managers. Let ONI rebuild on the next normal tick.
                var g=Game.Instance;
                g.gasConduitSystem.ForceRebuildNetworks();
                g.liquidConduitSystem.ForceRebuildNetworks();
                g.solidConduitSystem.ForceRebuildNetworks();
                g.logicCircuitSystem.ForceRebuildNetworks();
                g.electricalConduitSystem.ForceRebuildNetworks();
            }
        }
    }
}
