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
            // Indices use the same cabin roster as WritePassengers and RestoreCarry.
            // IDs in the source save must never grant rights to unrelated local duplicants.
            private sealed class CabinDoor
            {
                public Door.ControlState Current,Requested;
                public AccessControl.Permission Standard,Bionic,Robot;
                public int[] Overrides;
            }
            private static void CaptureWork(GameObject o,CabinSettings s,bool preview=false)
            {
                var auto=o.GetComponent<Automatable>();
                if(auto!=null)s.Automatic=auto.GetAutomationOnly();
                var fab=o.GetComponent<ComplexFabricator>();
                if(fab!=null){
                    s.ForbidSeeds=fab.ForbidMutantSeeds;
                    s.Recipe=ControlField<string>(fab,"lastWorkingRecipe");
                }
                var door=o.GetComponent<Door>();
                var access=o.GetComponent<AccessControl>();
                if(door==null || access==null)return;
                var crew=Components.LiveMinionIdentities.GetWorldItems(o.GetMyWorldId());
                s.Door=new CabinDoor{
                    Current=door.CurrentState,Requested=door.RequestedState,
                    Standard=access.GetDefaultPermission(GameTags.Minions.Models.Standard),
                    Bionic=access.GetDefaultPermission(GameTags.Minions.Models.Bionic),
                    Robot=access.GetDefaultPermission(GameTags.Robot),
                    Overrides=preview?new int[0]:crew.Select(person=>{
                        var proxy=person.assignableProxy.Get();
                        return proxy==null || access.IsDefaultPermission(proxy)?-1:(int)access.GetSetPermission(proxy);
                    }).ToArray()
                };
            }
            private static void RestoreWork(GameObject o,CabinSettings s,List<MinionIdentity> crew,bool preview=false)
            {
                if(s.Automatic.HasValue){
                    var auto=o.GetComponent<Automatable>();
                    if(auto==null)throw new InvalidDataException("设备缺少自动运输设置");
                    if(auto.GetAutomationOnly()!=s.Automatic.Value)auto.SetAutomationOnly(s.Automatic.Value);
                }
                if(s.ForbidSeeds.HasValue){
                    var fab=o.GetComponent<ComplexFabricator>();
                    if(fab==null)throw new InvalidDataException("加工设备不匹配");
                    if(fab.ForbidMutantSeeds!=s.ForbidSeeds.Value)fab.ForbidMutantSeeds=s.ForbidSeeds.Value;
                    if(!string.IsNullOrEmpty(s.Recipe)){
                        int index=Array.FindIndex(fab.GetRecipes(),r=>r.id==s.Recipe);
                        if(index<0)throw new InvalidDataException("无法恢复舱内加工配方");
                        ControlSet(fab,"lastWorkingRecipe",s.Recipe);
                        ControlSet(fab,"nextOrderIdx",index);
                    }
                    if(preview)return;
                    // Native OnSpawn runs before the arriving storage contents are filled.
                    // Match its load path: only the input store participates in ValidateNextOrder.
                    if(fab.buildStorage!=null && fab.inStorage!=null && fab.buildStorage!=fab.inStorage &&
                        fab.buildStorage.items.Count!=0){
                        fab.buildStorage.Transfer(fab.inStorage,block_events:true,hide_popups:true);
                        if(fab.buildStorage.items.Count!=0)throw new InvalidDataException("舱内加工原料未恢复到进料仓");
                    }
                    fab.SetQueueDirty();
                }
                var rule=s.Door;
                if(rule==null)return;
                var door=o.GetComponent<Door>();
                var access=o.GetComponent<AccessControl>();
                if(door==null || access==null || crew==null || rule.Overrides==null || rule.Overrides.Length!=crew.Count ||
                    !Enum.IsDefined(typeof(AccessControl.Permission),rule.Standard) ||
                    !Enum.IsDefined(typeof(AccessControl.Permission),rule.Bionic) ||
                    !Enum.IsDefined(typeof(AccessControl.Permission),rule.Robot) ||
                    (uint)rule.Current>=(uint)Door.ControlState.NumStates || (uint)rule.Requested>=(uint)Door.ControlState.NumStates ||
                    rule.Overrides.Any(p=>p < -1 || p>(int)AccessControl.Permission.Neither))
                    throw new InvalidDataException("舱门乘员或权限无效");
                if(door.CurrentState!=rule.Current){
                    ControlSet(door,"requestedState",rule.Current);
                    AccessTools.Method(typeof(Door),"ApplyRequestedControlState").Invoke(door,null);
                }
                if(!preview && rule.Requested!=door.RequestedState)door.QueueStateChange(rule.Requested);
                access.SetDefaultPermission(GameTags.Minions.Models.Standard,rule.Standard);
                access.SetDefaultPermission(GameTags.Minions.Models.Bionic,rule.Bionic);
                access.SetDefaultPermission(GameTags.Robot,rule.Robot);
                for(int i=0;i<crew.Count;i++)
                    if(rule.Overrides[i]>=0)access.SetPermission(crew[i].assignableProxy.Get(),(AccessControl.Permission)rule.Overrides[i]);
            }
        }
    }
}
