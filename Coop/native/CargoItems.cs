using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // Serializable values only. No remote game types, references, or instance IDs.
            private sealed class Special
            {
                public string Tag,Facade;
                public float Units,Rot=-1,Durability=-1,Fuel;
                public float? EquippedCycles;
                public SimHashes FuelType;
                public string[] Genes;
                public Extension Custom;
                public bool Analyzed,Rehydrated,ArtifactAnalyzed,RegisteredParcel;
                public string[] Spices;
                public float[] Doses;
                public StackView[] Contents=null; // Pre-38 single gas/liquid pocket, read only.
                public float[] Bank,Egg;
                public string[] Keys;
                public StackView[][] Bins;
            }

            private static bool PackagedItem(GameObject obj)
            {
                var id=obj.GetComponent<KPrefabID>().PrefabTag.Name;
                return obj.HasTag(GameTags.IncubatableEgg) || obj.GetComponent<DehydratedFoodPackage>()!=null ||
                    obj.GetComponent<MedicinalPill>()!=null || id==ResearchDatabankConfig.ID ||
                    id==OrbitalResearchDatabankConfig.ID || id==TableSaltConfig.ID;
            }
            private static bool KnownSpecial(GameObject o)
            {
                return o!=null && o.GetComponent<Pickupable>()!=null && o.GetComponent<Building>()==null &&
                    o.GetComponent<MinionIdentity>()==null && o.GetComponent<CreatureBrain>()==null &&
                    (o.GetComponent<Edible>()!=null || o.GetComponent<Equippable>()!=null ||
                     o.GetComponent<PlantableSeed>()!=null || o.GetComponent<SpaceArtifact>()!=null || BionicPart(o) || PackagedItem(o));
            }

            // OnSpawn may not have set the UI tag when an item has just entered storage.
            private static readonly System.Reflection.FieldInfo loadCharmed=AccessTools.Field(typeof(SpaceArtifact),"loadCharmed");
            private static readonly System.Reflection.FieldInfo savedDurability=AccessTools.Field(typeof(Durability),"durability");
            private static Special CaptureSpecial(GameObject o,bool worn,HashSet<int> seen,int depth)
            {
                var s=new Special{Custom=StateFields(o),Tag=o.GetComponent<KPrefabID>().PrefabTag.Name,Units=o.GetComponent<PrimaryElement>().Units};
                var artifact=o.GetComponent<SpaceArtifact>();
                if(artifact!=null)s.ArtifactAnalyzed=!(bool)loadCharmed.GetValue(artifact);
                var rot=o.GetSMI<Rottable.Instance>();
                if(rot!=null)s.Rot=rot.RotValue;
                var food=o.GetComponent<Edible>();
                if(food!=null){
                    s.Rehydrated=o.HasTag(GameTags.Rehydrated);
                    s.Spices=food.Spices.Select(x=>x.Id.Name).ToArray();
                    s.Doses=food.Spices.Select(x=>x.TotalKG).ToArray();
                }
                var seed=o.GetComponent<MutantPlant>();
                if(seed!=null){
                    s.Genes=seed.MutationIDs==null?new string[0]:seed.MutationIDs.ToArray();
                    s.Analyzed=(bool)AccessTools.Field(typeof(MutantPlant),"analyzed").GetValue(seed);
                }
                var equip=o.GetComponent<Equippable>();
                if(equip!=null && equip.isEquipped && !worn)throw new InvalidDataException("不能发射穿戴中的装备");
                var life=o.GetComponent<Durability>();
                if(life!=null){
                    // GetDurability() is a display calculation while equipped. Only the
                    // serialized base is normalized. Vanilla settles wear on unequip.
                    s.Durability=(float)savedDurability.GetValue(life);
                    if(worn && equip!=null && equip.isEquipped)
                        s.EquippedCycles=GameClock.Instance.GetTimeInCycles()-life.TimeEquipped;
                }
                var facade=o.GetComponent<EquippableFacade>();
                if(facade!=null)s.Facade=facade.FacadeID;
                var jet=o.GetComponent<JetSuitTank>();
                if(jet!=null){s.Fuel=jet.amount;s.FuelType=jet.lastFuelUsed;}
                if(o.HasTag(GameTags.IncubatableEgg)){
                    var amounts=Db.Get().Amounts;
                    s.Egg=new[]{amounts.Incubation.Lookup(o).value,amounts.Viability.Lookup(o).value};
                }
                s.Bank=ReadBank(o.GetComponent<Electrobank>());
                CapturePockets(o,s,seen,depth);
                return s;
            }

            private static void CheckSpecial(StackView v)
            {
                int remaining=PocketItems;
                CheckSpecialNode(v,0,ref remaining);
            }
            private static void CheckSpecialNode(StackView v,int depth,ref int remaining)
            {
                var s=v.Extra;
                var prefab=Prefab(s.Tag);
                if(prefab==null)throw new InvalidDataException("本机未注册物品 "+s.Tag+"，请核对内容模组和 DLC");
                if(s.Custom!=null)StateFields(prefab,s.Custom);
                else if(StateFields(prefab,null,false,true)!=null)throw new InvalidDataException("缺少扩展组件状态 "+s.Tag);
                NormalizeStack(v);
                CleanGerms382(ref v.Disease,ref v.Count);
                CheckMaterial(prefab,v);
                if(s.RegisteredParcel && !ParcelDefinition(prefab))
                    throw new InvalidDataException("物品定义不匹配 "+s.Tag);
                if((!s.RegisteredParcel && !KnownSpecial(prefab)) || !(s.Units>0 && s.Units<=10000 && s.Rot>=-1 && s.Rot<1e10f &&
                    s.Durability>=-1 && s.Durability<=1 && s.Fuel>=0 && s.Fuel<=100 &&
                    Math.Abs(prefab.GetComponent<PrimaryElement>().MassPerUnit*s.Units-v.Mass)<0.01f) || v.Count<0 ||
                    (v.Disease!=255 && v.Disease>=Db.Get().Diseases.resources.Count))
                    throw new InvalidDataException("物品类型或数量无效 "+s.Tag);
                if(s.EquippedCycles.HasValue && (!(s.EquippedCycles.Value>=0f && s.EquippedCycles.Value<1e7f) ||
                    s.Durability<0 || prefab.GetComponent<Durability>()==null || prefab.GetComponent<Equippable>()==null))
                    throw new InvalidDataException("装备穿戴时长无效 "+s.Tag);
                if(prefab.GetComponent<SpaceArtifact>()!=null){
                    if(s.Units!=1f || prefab.GetComponent<PrimaryElement>().ElementID!=v.Element ||
                        !Game.IsCorrectDlcActiveForCurrentSave(prefab.GetComponent<KPrefabID>()))
                        throw new InvalidDataException("文物属性与原版定义不符");
                }else if(s.ArtifactAnalyzed)throw new InvalidDataException("无效的文物分析标记");
                if(s.Genes!=null && (s.Genes.Length>16 || prefab.GetComponent<MutantPlant>()==null ||
                    s.Genes.Any(id=>!Db.Get().PlantMutations.resources.Any(g=>g.Id==id))))
                    throw new InvalidDataException("种子突变无效");
                if(s.Spices!=null && (s.Spices.Length>16 || s.Doses==null || s.Doses.Length!=s.Spices.Length ||
                    s.Doses.Any(n=>!(n>=0 && n<1e6f)) ||
                    s.Spices.Any(id=>string.IsNullOrEmpty(id) || SpiceGrinder.SettingOptions==null ||
                        !SpiceGrinder.SettingOptions.ContainsKey(new Tag(id)))))
                    throw new InvalidDataException("食品调味无效");
                if(!string.IsNullOrEmpty(s.Facade) && !Db.GetEquippableFacades().resources.Any(f=>f.Id==s.Facade))
                    throw new InvalidDataException("装备外观不可用");
                if(s.Fuel>0 && ElementLoader.FindElementByHash(s.FuelType)==null)throw new InvalidDataException("装备燃料无效");
                bool egg=prefab.HasTag(GameTags.IncubatableEgg);
                if(egg!=(s.Egg!=null) || (egg && (s.Egg.Length!=2 || s.Egg.Any(x=>!(x>=0 && x<=100)))))
                    throw new InvalidDataException("动物蛋孵化或存活状态无效");
                var pack=prefab.GetComponent<DehydratedFoodPackage>();
                if(pack!=null && (s.Bins==null || s.Bins.Length!=1 || s.Bins[0]==null || s.Bins[0].Length!=1 ||
                    s.Bins[0][0]==null || s.Bins[0][0].Tag!=pack.FoodTag.Name || s.Bins[0][0].Extra==null))
                    throw new InvalidDataException("脱水包装与内部食物不符");
                CheckBank(prefab,s.Bank);
                CheckPockets(s,prefab,depth,ref remaining);
                if(s.Contents!=null){
                    if(s.Contents.Length>32 || prefab.GetComponent<Storage>()==null)throw new InvalidDataException("装备库存无效");
                    foreach(var item in s.Contents){
                        ValidateStack(item);
                        if(item.Tag!=null || item.Extra!=null || item.Unit!=null)throw new InvalidDataException("装备仅允许气液库存");
                    }
                }
            }

            private static void PutCargo(Storage store,int cell,StackView v)
            {
                if(v.Extra==null){
                    if(v.Tag==null){
                        if(ElementLoader.FindElementByHash(v.Element).IsGas)
                            store.AddGasChunk(v.Element,v.Mass,v.Temp,v.Disease,v.Count,false,false);
                        else store.AddLiquid(v.Element,v.Mass,v.Temp,v.Disease,v.Count,false,false);
                    }else{
                        var item=SpawnItem(cell,v);
                        try{
                            RestoreStack(item,v);
                            store.Store(item,true,false,false);
                        }catch{
                            if(item!=null && !store.items.Contains(item))Util.KDestroyGameObject(item);
                            throw;
                        }
                    }
                    return;
                }
                var obj=SpawnSpecial(cell,v);
                try{
                    var relic=obj.GetComponent<SpaceArtifact>();
                    var rack=store.GetComponent<ArtifactModule>();
                    if(rack!=null){
                        if(relic==null || rack.Occupant!=null || store.items.Count!=0)throw new InvalidDataException("文物舱内容冲突");
                        rack.ForceDeposit(obj);
                        store.Store(obj);
                        if(rack.Occupant!=obj || store.items.Count!=1 || store.items[0]!=obj)
                            throw new InvalidDataException("文物舱恢复失败");
                    }else store.Store(obj,true,false,false);
                }catch{foreach(var bin in obj.GetComponents<Storage>())DrainCargo(bin);Util.KDestroyGameObject(obj);throw;}
            }
            private static GameObject SpawnSpecial(int cell,StackView v)
            {
                var s=v.Extra;
                var obj=Util.KInstantiate(Prefab(s.Tag),Grid.CellToPosCCC(cell,Grid.SceneLayer.Ore));
                try{
                    var p=obj.GetComponent<PrimaryElement>();
                    if(p.ElementID!=v.Element)p.SetElement(v.Element,false);
                    p.Units=s.Units;
                    p.Temperature=Heat381.Restore(v.Temp,p,"special cargo");
                    if(s.Rehydrated)obj.GetComponent<KPrefabID>().AddTag(GameTags.Rehydrated,true);
                    var seed=obj.GetComponent<MutantPlant>();
                    if(seed!=null && s.Genes!=null){
                        seed.DummySetSubspecies(s.Genes.ToList());
                        AccessTools.Field(typeof(MutantPlant),"analyzed").SetValue(seed,s.Analyzed);
                    }
                    var equip=obj.GetComponent<Equippable>();
                    if(equip!=null && !string.IsNullOrEmpty(s.Facade))EquippableFacade.AddFacadeToEquippable(equip,s.Facade);
                    var life=obj.GetComponent<Durability>();
                    if(life!=null && s.Durability>=0)savedDurability.SetValue(life,s.Durability);
                    var jet=obj.GetComponent<JetSuitTank>();
                    if(jet!=null){jet.amount=s.Fuel;jet.lastFuelUsed=s.FuelType;}
                    WriteBank(obj,s.Bank);
                    if(s.Custom!=null)StateFields(obj,s.Custom,true);
                    obj.SetActive(true);
                    var relic=obj.GetComponent<SpaceArtifact>();
                    if(relic!=null && s.ArtifactAnalyzed)relic.RemoveCharm();
                    var food=obj.GetComponent<Edible>();
                    if(food!=null && s.Spices!=null)
                        for(int i=0;i<s.Spices.Length;i++)food.SpiceEdible(new SpiceInstance{Id=new Tag(s.Spices[i]),TotalKG=s.Doses[i]},SpiceGrinderConfig.SpicedStatus);
                    v.Rot=s.Rot;
                    RestoreStack(obj,v,true);
                    if(s.Egg!=null){
                        obj.GetComponent<StateMachineController>().Spawn();
                        var amounts=Db.Get().Amounts;
                        amounts.Incubation.Lookup(obj).SetValue(s.Egg[0]);
                        amounts.Viability.Lookup(obj).SetValue(s.Egg[1]);
                    }
                    RestorePockets(obj,s,cell);
                    if(s.Contents!=null)foreach(var child in s.Contents)PutCargo(obj.GetComponent<Storage>(),cell,child);
                    return obj;
                }catch{foreach(var bin in obj.GetComponents<Storage>())DrainCargo(bin);Util.KDestroyGameObject(obj);throw;}
            }

            private static readonly JsonSerializerSettings ItemFormat=new JsonSerializerSettings{
                TypeNameHandling=TypeNameHandling.None,MissingMemberHandling=MissingMemberHandling.Error,
                CheckAdditionalContent=true,MaxDepth=48,NullValueHandling=NullValueHandling.Ignore};
        }
    }
}
