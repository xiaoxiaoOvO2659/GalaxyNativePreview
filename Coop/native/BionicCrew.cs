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
            // StoredMinionIdentity is only one component of the native stored dupe.
            // These stores travel with the stored body, not with the rocket's loose cargo.
            private sealed class BionicState
            {
                public bool[] Power,Upgrade,Oxygen;
                public string[] Slots;
                public Dictionary<string,float> Amounts;
                public InternalItem[][] Stores;
            }
            private sealed class InternalItem
            {
                public StackView Body;
                public float[] Battery;
            }
            private static readonly Tag[] bodyStores={
                GameTags.StoragesIds.BionicBatteryStorage,
                GameTags.StoragesIds.BionicUpgradeStorage,
                GameTags.StoragesIds.BionicOxygenTankStorage
            };
            private static Storage[] InternalStores(StoredMinionIdentity id)
            {
                var stores=id.GetComponents<Storage>();
                return bodyStores.Select(key=>{
                    var bin=stores.SingleOrDefault(s=>s.storageID==key);
                    if(bin==null)throw new InvalidDataException("缺少仿生复制人内置仓位 "+key);
                    return bin;
                }).ToArray();
            }
            private static MinionStorageDataHolder.DataPackData BodyData<T>(MinionStorageDataHolder holder)
            {
                var data=holder==null?null:holder.GetDataPack<T>();
                if(data==null || data.PeekData()==null)throw new InvalidDataException("缺少仿生状态 "+typeof(T).DeclaringType.Name);
                return data.PeekData();
            }
            private static InternalItem ReadInternalItem(GameObject obj)
            {
                var bank=obj.GetComponent<Electrobank>();
                var v=StackOf(obj);
                if(v==null)throw new InvalidDataException("无法交割仿生内置物品 "+obj.name);
                return new InternalItem{Body=v,Battery=ReadBank(bank)};
            }
            private static BionicState CaptureBionic(StoredMinionIdentity id)
            {
                var holder=id.GetComponent<MinionStorageDataHolder>();
                var upgrade=BodyData<BionicUpgradesMonitor.Instance>(holder);
                var allowed=BionicMinionConfig.GetAmounts();
                var state=new BionicState{
                    Power=BodyData<BionicBatteryMonitor.Instance>(holder).Bools,
                    Oxygen=BodyData<BionicOxygenTankMonitor.Instance>(holder).Bools,
                    Upgrade=upgrade.Bools,
                    Slots=upgrade.Tags.Select(t=>t==Tag.Invalid?null:t.Name).ToArray(),
                    Amounts=id.minionModifiers.amounts.ModifierList.Where(a=>allowed.Contains(a.modifier.Id))
                        .ToDictionary(a=>a.modifier.Id,a=>a.value),
                    Stores=InternalStores(id).Select(s=>s.items.Where(o=>o!=null).Select(ReadInternalItem).ToArray()).ToArray()
                };
                CheckBionic(state);
                return state;
            }
            private static void CheckBionic(BionicState state)
            {
                if(state==null || state.Power==null || state.Power.Length!=2 || state.Upgrade==null || state.Upgrade.Length!=1 ||
                   state.Oxygen==null || state.Oxygen.Length!=1 || state.Slots==null || state.Slots.Length>32 ||
                   state.Stores==null || state.Stores.Length!=bodyStores.Length || state.Amounts==null)
                    throw new InvalidDataException("仿生乘员状态结构不完整");
                var allowed=BionicMinionConfig.GetAmounts();
                if(state.Amounts.Any(x=>!allowed.Contains(x.Key) || !(Math.Abs(x.Value)<1e10f)) ||
                   !state.Amounts.ContainsKey(Db.Get().Amounts.BionicOil.Id) || !state.Amounts.ContainsKey(Db.Get().Amounts.BionicGunk.Id))
                    throw new InvalidDataException("仿生乘员生理数据异常");
                var chips=new List<string>();
                for(int i=0;i<bodyStores.Length;i++){
                    var items=state.Stores[i];
                    if(items==null || items.Length>256)throw new InvalidDataException("仿生内置库存过多");
                    foreach(var item in items){
                        if(item==null || item.Body==null || item.Body.Unit!=null || item.Body.Extra!=null)
                            throw new InvalidDataException("仿生内置物品记录异常");
                        var v=item.Body;
                        ValidateStack(v);
                        var prefab=v.Tag==null?null:Prefab(v.Tag);
                        bool charged=prefab!=null && prefab.GetComponent<Electrobank>()!=null;
                        if(i==0 && (prefab==null || (!charged && !prefab.HasTag(GameTags.EmptyPortableBattery))) ||
                           i==1 && (prefab==null || !prefab.HasTag(GameTags.BionicUpgrade)) ||
                           i==2 && (prefab!=null || !ElementLoader.FindElementByHash(v.Element).HasTag(GameTags.Breathable)))
                            throw new InvalidDataException("仿生物品与内置仓位不符 "+i+" "+v.Tag);
                        if(i==1)chips.Add(v.Tag);
                        CheckBank(prefab,item.Battery);
                    }
                }
                foreach(string tag in state.Slots)
                    if(!string.IsNullOrEmpty(tag) && !chips.Remove(tag))throw new InvalidDataException("仿生升级槽缺少组件 "+tag);
            }
            private static void RestoreBionic(StoredMinionIdentity id,BionicState state)
            {
                CheckBionic(state);
                var holder=id.GetComponent<MinionStorageDataHolder>();
                var stores=InternalStores(id);
                if(holder==null || stores.Any(s=>s.items.Count!=0))throw new InvalidDataException("仿生载体未就绪");
                // MinionStorage.CopyMinion calls PullFrom before the monitors start.
                holder.UpdateData<BionicBatteryMonitor.Instance>(new MinionStorageDataHolder.DataPackData{Bools=state.Power});
                holder.UpdateData<BionicOxygenTankMonitor.Instance>(new MinionStorageDataHolder.DataPackData{Bools=state.Oxygen});
                holder.UpdateData<BionicUpgradesMonitor.Instance>(new MinionStorageDataHolder.DataPackData{
                    Bools=state.Upgrade,Tags=state.Slots.Select(tag=>string.IsNullOrEmpty(tag)?Tag.Invalid:new Tag(tag)).ToArray()});
                foreach(var entry in state.Amounts){
                    var amount=Db.Get().Amounts.Get(entry.Key);
                    var instance=id.minionModifiers.amounts.Get(entry.Key);
                    if(instance==null)instance=id.minionModifiers.amounts.Add(new Klei.AI.AmountInstance(amount,id.gameObject));
                    instance.value=entry.Value;
                }
                int cell=Grid.PosToCell(id);
                for(int i=0;i<stores.Length;i++){
                    var bin=stores[i];
                    foreach(var item in state.Stores[i]){
                        if(item.Body.Tag==null){PutCargo(bin,cell,item.Body);continue;}
                        var obj=SpawnItem(cell,item.Body);
                        RestoreStack(obj,item.Body);
                        WriteBank(obj,item.Battery);
                        bin.Store(obj,true,false,false);
                        if(!bin.items.Contains(obj))throw new InvalidDataException("仿生物品入仓失败");
                    }
                    if(Math.Abs(bin.MassStored()-state.Stores[i].Sum(x=>x.Body.Mass))>0.01f)
                        throw new InvalidDataException("仿生内置库存质量异常");
                }
            }
            private static void EmptyBody(StoredMinionIdentity id)
            {
                if(id!=null && id.model==BionicMinionConfig.MODEL)
                    foreach(var bin in InternalStores(id))if(bin.items.Count!=0)bin.ConsumeAllIgnoringDisease();
            }
            private static void RetireStored(MinionStorage box,MinionStorage.Info info)
            {
                EmptyBody(info.serializedMinion.Get().GetComponent<StoredMinionIdentity>());
                box.DeleteStoredMinion(info.id);
            }
        }
    }
}
