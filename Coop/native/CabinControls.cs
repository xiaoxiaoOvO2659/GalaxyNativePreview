using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // Local prefab selects the schema. Never accept a type or a field name from the wire.
            private sealed class CabinControl
            {
                public string Tag,Body;
                public float[] Values;
                public int[] Numbers;
                public bool[] Flags;
            }
            private static T ControlField<T>(Component c,string name)
            {
                return (T)AccessTools.Field(c.GetType(),name).GetValue(c);
            }
            private static void ControlSet<T>(Component c,string name,T value)
            {
                AccessTools.Field(c.GetType(),name).SetValue(c,value);
            }
            private static CabinControl CaptureControls(GameObject o)
            {
                var tank=o.GetComponent<SmartReservoir>();
                if(tank!=null)return new CabinControl{Values=new[]{tank.ActivateValue,tank.DeactivateValue},
                    Flags=new[]{ControlField<bool>(tank,"activated")}};
                var meter=o.GetComponent<LimitValve>();
                if(meter!=null)return new CabinControl{Values=new[]{meter.Limit,meter.Amount}};
                var alarm=o.GetComponent<LogicAlarm>();
                if(alarm!=null)return new CabinControl{Tag=alarm.notificationName,Body=alarm.notificationTooltip,
                    Numbers=new[]{(int)alarm.notificationType},Flags=new[]{alarm.pauseOnNotify,alarm.zoomOnNotify},Values=new[]{alarm.cooldown}};
                var battery=o.GetComponent<BatterySmart>();
                if(battery!=null)return new CabinControl{Values=new[]{battery.ActivateValue,battery.DeactivateValue},
                    Flags=new[]{ControlField<bool>(battery,"activated")}};
                var filter=o.GetComponent<Filterable>();
                if(filter!=null)return new CabinControl{Tag=filter.SelectedTag.Name};
                var timer=o.GetComponent<LogicTimerSensor>();
                if(timer!=null)return new CabinControl{Values=new[]{timer.onDuration,timer.offDuration,timer.timeElapsedInCurrentState},
                    Flags=new[]{timer.displayCyclesMode,timer.IsSwitchedOn}};
                var clock=o.GetComponent<LogicTimeOfDaySensor>();
                if(clock!=null)return new CabinControl{Values=new[]{clock.startTime,clock.duration},Flags=new[]{clock.IsSwitchedOn}};
                var counter=o.GetComponent<LogicCounter>();
                if(counter!=null)return new CabinControl{Numbers=new[]{counter.maxCount,counter.currentCount},
                    Flags=new[]{counter.resetCountAtMax,counter.advancedMode,counter.receivedFirstSignal,
                        ControlField<bool>(counter,"wasResetting"),ControlField<bool>(counter,"wasIncrementing"),counter.IsSwitchedOn}};
                var buffer=o.GetComponent<LogicGateBuffer>();
                var gate=o.GetComponent<LogicGateFilter>();
                Component delay=buffer!=null?(Component)buffer:gate;
                if(delay!=null)return new CabinControl{Values=new[]{ControlField<float>(delay,"delayAmount")},
                    Numbers=new[]{ControlField<int>(delay,"delayTicksRemaining")},
                    Flags=new[]{ControlField<bool>(delay,buffer!=null?"input_was_previously_positive":"input_was_previously_negative")}};
                var reader=o.GetComponent<LogicRibbonReader>();
                var writer=o.GetComponent<LogicRibbonWriter>();
                Component ribbon=reader!=null?(Component)reader:writer;
                if(ribbon!=null)return new CabinControl{Numbers=new[]{ControlField<int>(ribbon,"selectedBit"),ControlField<int>(ribbon,"currentValue")}};
                var memory=o.GetComponent<LogicMemory>();
                if(memory!=null)return new CabinControl{Numbers=new[]{ControlField<int>(memory,"value")}};
                var loc=o.GetComponent<LogicClusterLocationSensor>();
                if(loc!=null)return new CabinControl{Numbers=ControlField<List<AxialI>>(loc,"activeLocations").SelectMany(p=>new[]{p.q,p.r}).ToArray(),
                    Flags=new[]{loc.ActiveInSpace,loc.IsSwitchedOn}};
                return null;
            }
            private static void RestoreControls(GameObject o,CabinControl c,bool preview=false)
            {
                var v=c.Values??new float[0];
                var n=c.Numbers??new int[0];
                var b=c.Flags??new bool[0];
                var invalid=new InvalidDataException("舱内控制参数无效 "+o.name);
                if(v.Any(x=>float.IsNaN(x)||float.IsInfinity(x)||x<0 || x>1e8f))throw invalid;
                var tank=o.GetComponent<SmartReservoir>();
                if(tank!=null && v.Length==2 && b.Length==1 && v.Max()<=100){
                    tank.ActivateValue=v[0];tank.DeactivateValue=v[1];
                    ControlSet(tank,"activated",b[0]);return;
                }
                var meter=o.GetComponent<LimitValve>();
                if(meter!=null && v.Length==2 && v[0]<=meter.maxLimitKg){
                    meter.Limit=v[0];meter.Amount=v[1];return;
                }
                var alarm=o.GetComponent<LogicAlarm>();
                if(alarm!=null && n.Length==1 && b.Length==2 && v.Length==1 &&
                    (n[0]==0 || Enum.IsDefined(typeof(NotificationType),n[0])) &&
                    (c.Tag??"").Length<=1024 && (c.Body??"").Length<=8192){
                    alarm.notificationName=c.Tag??"";alarm.notificationTooltip=c.Body??"";
                    alarm.notificationType=(NotificationType)n[0];alarm.pauseOnNotify=b[0];
                    alarm.zoomOnNotify=b[1];alarm.cooldown=v[0];
                    if(!preview)alarm.UpdateNotification(true);
                    return;
                }
                var battery=o.GetComponent<BatterySmart>();
                if(battery!=null && v.Length==2 && b.Length==1 && v.Max()<=100){
                    battery.ActivateValue=v[0];battery.DeactivateValue=v[1];
                    ControlSet(battery,"activated",b[0]);return;
                }
                var filter=o.GetComponent<Filterable>();
                if(filter!=null && !string.IsNullOrEmpty(c.Tag) && c.Tag.Length<=256){
                    // Discovery differs between colonies. The recipient's picker may omit a valid tag.
                    var tag=new Tag(c.Tag);
                    if(filter.SelectedTag!=tag)filter.SelectedTag=tag;
                    return;
                }
                var timer=o.GetComponent<LogicTimerSensor>();
                if(timer!=null && v.Length==3 && b.Length==2){
                    timer.onDuration=v[0];timer.offDuration=v[1];timer.timeElapsedInCurrentState=v[2];
                    timer.displayCyclesMode=b[0];ControlSet(timer,"switchedOn",b[1]);return;
                }
                var clock=o.GetComponent<LogicTimeOfDaySensor>();
                if(clock!=null && v.Length==2 && b.Length==1 && v.Max()<=1){
                    clock.startTime=v[0];clock.duration=v[1];ControlSet(clock,"switchedOn",b[0]);return;
                }
                var counter=o.GetComponent<LogicCounter>();
                if(counter!=null && n.Length==2 && n[0]>0 && n[1]>=0 && b.Length==6){
                    counter.maxCount=n[0];counter.currentCount=n[1];counter.resetCountAtMax=b[0];
                    counter.advancedMode=b[1];counter.receivedFirstSignal=b[2];
                    ControlSet(counter,"wasResetting",b[3]);ControlSet(counter,"wasIncrementing",b[4]);
                    ControlSet(counter,"switchedOn",b[5]);return;
                }
                var buffer=o.GetComponent<LogicGateBuffer>();
                var gate=o.GetComponent<LogicGateFilter>();
                Component delay=buffer!=null?(Component)buffer:gate;
                if(delay!=null && v.Length==1 && n.Length==1 && b.Length==1 &&
                    v[0]<=(buffer!=null?buffer.GetSliderMax(0):gate.GetSliderMax(0))){
                    ControlSet(delay,"delayAmount",v[0]);ControlSet(delay,"delayTicksRemaining",n[0]);
                    ControlSet(delay,buffer!=null?"input_was_previously_positive":"input_was_previously_negative",b[0]);return;
                }
                var reader=o.GetComponent<LogicRibbonReader>();
                var writer=o.GetComponent<LogicRibbonWriter>();
                Component ribbon=reader!=null?(Component)reader:writer;
                if(ribbon!=null && n.Length==2 && n[0]>=0 && n[0]<(reader!=null?reader.GetBitDepth():writer.GetBitDepth())){
                    ControlSet(ribbon,"selectedBit",n[0]);ControlSet(ribbon,"currentValue",n[1]);return;
                }
                var memory=o.GetComponent<LogicMemory>();
                if(memory!=null && n.Length==1 && (n[0]==0 || n[0]==1)){ControlSet(memory,"value",n[0]);return;}
                var loc=o.GetComponent<LogicClusterLocationSensor>();
                if(loc!=null && b.Length==2 && n.Length%2==0 && n.Length<=2*ClusterGrid.Instance.cellContents.Count){
                    var locations=new List<AxialI>();
                    for(int i=0;i<n.Length;i+=2){
                        var cell=new AxialI(n[i],n[i+1]);
                        if(!ClusterGrid.Instance.cellContents.ContainsKey(cell))throw invalid;
                        locations.Add(cell);
                    }
                    ControlSet(loc,"activeLocations",locations);
                    ControlSet(loc,"activeInSpace",b[0]);ControlSet(loc,"switchedOn",b[1]);return;
                }
                throw invalid;
            }
        }
    }
}
