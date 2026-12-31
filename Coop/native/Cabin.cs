using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // The same bounded DTOs feed dormant flight publications and a final committed landing.
            // No save IDs, cell numbers inside native components or remote type directories are imported.
            private const int CabinLimit=16*1024*1024;
            private sealed class CabinSettings
            {
                public string Name;
                public string[] Filter;
                public float? Limit,Remaining,Particles;
                public bool Planned,Remove;
                [JsonProperty(DefaultValueHandling=DefaultValueHandling.Ignore)] public bool Replacement;
                public int Priority,PriorityClass,Connections=-1,Planter=-1,Assigned=-1;
                public StackView Body;
                public CabinControl Control;
                public CabinDoor Door;
                public bool? Automatic,ForbidSeeds;
                public string Recipe;
            }
            private static readonly JsonSerializerSettings cabinJson=new JsonSerializerSettings{
                TypeNameHandling=TypeNameHandling.None,MissingMemberHandling=MissingMemberHandling.Error,
                MaxDepth=64,CheckAdditionalContent=true,NullValueHandling=NullValueHandling.Ignore};
            private static void WriteDetail(BinaryWriter w,object state)
            {
                var bytes=System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(state,cabinJson));
                w.Write(bytes.Length);w.Write(bytes);
            }
            private static T ReadDetail<T>(BinaryReader r) where T:class
            {
                int n=r.ReadInt32();
                if(n<2 || n>CabinLimit)throw new InvalidDataException("舱内记录长度错误");
                var value=JsonConvert.DeserializeObject<T>(System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)),cabinJson);
                if(value==null)throw new InvalidDataException("缺少舱内记录");
                return value;
            }
            private static bool CabinBuildable(BuildingDef d)
            {
                return d!=null && d.ShowInBuildMenu && d.BuildingComplete!=null && d.BuildingUnderConstruction!=null &&
                    d.BuildingComplete.GetComponent<Deconstructable>()!=null && d.BuildingComplete.GetComponent<Telepad>()==null &&
                    d.BuildingComplete.GetComponent<RocketModuleCluster>()==null;
            }
            private static StackView CabinStack(GameObject obj,bool worn=false,HashSet<int> seen=null,int depth=0)
            {
                if(seen==null)seen=new HashSet<int>();
                if(depth>PocketDepth || !seen.Add(obj.GetInstanceID()))
                    throw new InvalidDataException("物品重复引用或嵌套过深");
                if(depth>0 && seen.Count>8192)throw new InvalidDataException("装备库存过大");
                bool parcel=!KnownSpecial(obj);
                if(parcel && !(IsItem(obj,true) && (obj.GetComponent<Storage>()!=null || StateFields(obj,null,false,true)!=null)))return StackOf(obj);
                var p=obj.GetComponent<PrimaryElement>();
                var v=new StackView{Tag=obj.GetComponent<KPrefabID>().PrefabTag.Name,Mass=p.Mass,Temp=Heat381.Read(p),
                    Element=p.ElementID,Disease=p.DiseaseIdx,Count=p.DiseaseCount,Extra=CaptureSpecial(obj,worn,seen,depth)};
                v.Extra.RegisteredParcel=parcel;
                if(depth==0)ValidateCargoStack(v,true);
                return v;
            }
            private static void ValidateCargoStack(StackView v,bool cabin)
            {
                if(v!=null && v.Extra!=null){
                    if(!cabin || v.Tag!=v.Extra.Tag || v.Mass<=0 || ElementLoader.FindElementByHash(v.Element)==null)
                        throw new InvalidDataException("无效舱内特殊物品");
                    CheckSpecial(v);
                }else ValidateStack(v);
            }
            private static StackView[][] CabinStores(GameObject obj)
            {
                var seen=new HashSet<int>();
                return obj.GetComponents<Storage>().Select(store=>{
                    var list=new List<StackView>();
                    foreach(var item in store.items){
                        if(item==null)continue;
                        if(IsSpecialUnit(item)){
                            if(!seen.Add(item.GetInstanceID()))throw new InvalidDataException("特殊载荷重复引用");
                            list.Add(PackUnit(item));
                            continue;
                        }
                        var p=item.GetComponent<PrimaryElement>();
                        if(p!=null && p.Mass==0)continue;
                        var stack=CabinStack(item,false,seen);
                        if(stack==null)throw new InvalidDataException("不支持舱内库存 "+item.name);
                        ValidateCargoStack(stack,true);
                        list.Add(stack);
                    }
                    return list.ToArray();
                }).ToArray();
            }
            private static double CheckCabinStore128(Storage store,StackView[] stacks)
            {
                if(stacks==null || stacks.Length>8192)throw new InvalidDataException("仓位记录异常");
                double total=0;
                foreach(var v in stacks){
                    if(v!=null && v.Unit!=null)CheckUnit(v,store);
                    else ValidateCargoStack(v,true);
                    total+=v.Mass;
                }
                return total;
            }
            private static void FillCabinStore(Storage store,int cell,StackView[] stacks)
            {
                double total=CheckCabinStore128(store,stacks);
                if(store.GetComponent<RocketModuleCluster>()!=null && total>store.capacityKg+0.05)
                    throw new InvalidDataException("超过火箭模块容量 "+store.name);
                DrainCargo(store);
                foreach(var v in stacks){
                    if(v.Unit!=null)PutUnit(store,cell,v);
                    else PutCargo(store,cell,v);
                }
                if(Math.Abs(store.MassStored()-total)>Math.Max(0.01,total*0.00001))
                    throw new InvalidDataException("舱内库存恢复不完整 "+store.name);
            }
            private static CabinSettings CaptureSettings(GameObject obj,int cell,bool plan)
            {
                var state=new CabinSettings{Planned=plan};
                if(!plan){
                    state.Control=CaptureControls(obj);
                    CaptureWork(obj,state);
                }
                var engine=obj.GetComponent<HEPFuelTank>();
                if(!plan && engine!=null)state.Particles=engine.AmountStored;
                var name=obj.GetComponent<UserNameable>();
                if(name!=null)state.Name=name.savedName;
                var filter=obj.GetComponent<TreeFilterable>();
                if(filter!=null)state.Filter=filter.AcceptedTags.Select(t=>t.Name).ToArray();
                var cap=obj.GetComponent<IUserControlledCapacity>();
                if(cap!=null && cap.UserMaxCapacity>=cap.MinCapacity && cap.UserMaxCapacity<=cap.MaxCapacity)
                    state.Limit=cap.UserMaxCapacity;
                var priority=obj.GetComponent<Prioritizable>();
                if(priority!=null){
                    var p=priority.GetMasterPriority();
                    state.Priority=WirePriority(p);state.PriorityClass=(int)p.priority_class;
                }
                var remove=obj.GetComponent<Deconstructable>();
                state.Remove=remove!=null && remove.IsMarkedForDeconstruction();
                Workable task=plan?(Workable)obj.GetComponent<Constructable>():state.Remove?remove:null;
                if(task!=null && task.WorkTimeRemaining>=0 && task.WorkTimeRemaining<1e8f)state.Remaining=task.WorkTimeRemaining;
                if(obj.GetComponent<RocketModuleCluster>()==null){
                    state.Connections=CabinConnections(obj,cell,-1,!plan);
                    var assign=obj.GetComponent<Assignable>();
                    if(assign!=null && assign.IsAssigned()){
                        var crew=Components.LiveMinionIdentities.GetWorldItems(obj.GetMyWorldId()).ToArray();
                        state.Assigned=Array.FindIndex(crew,m=>assign.IsAssignedTo(m.assignableProxy.Get()));
                    }
                }
                return state;
            }
            private static int CabinConnections(GameObject obj,int cell,int bits,bool built)
            {
                if(bits < -1 || bits>15)throw new InvalidDataException("管线连接无效");
                var links=(UtilityConnections)bits;
                var visual=obj.GetComponent<KAnimGraphTileVisualizer>();
                if(visual!=null && visual.ConnectionManager!=null){
                    var manager=visual.ConnectionManager;
                    var current=manager.GetConnections(cell,built);
                    if(bits>=0 && (current!=links || visual.Connections!=links)){
                        // Keep the serialized tile, the overlay animation and the network in sync.
                        visual.UpdateConnections(links);
                        visual.Refresh();
                    }
                    return (int)current;
                }
                var g=Game.Instance;
                var pipe=obj.GetComponent<Conduit>();
                if(pipe!=null){
                    var system=pipe.type==ConduitType.Gas?g.gasConduitSystem:g.liquidConduitSystem;
                    if(bits>=0)system.SetConnections(links,cell,built);
                    return (int)system.GetConnections(cell,built);
                }
                if(obj.GetComponent<SolidConduit>()!=null){
                    if(bits>=0)g.solidConduitSystem.SetConnections(links,cell,built);
                    return (int)g.solidConduitSystem.GetConnections(cell,built);
                }
                if(obj.GetComponent<LogicWire>()!=null){
                    if(bits>=0)g.logicCircuitSystem.SetConnections(links,cell,built);
                    return (int)g.logicCircuitSystem.GetConnections(cell,built);
                }
                if(obj.GetComponent<global::Wire>()!=null){
                    if(bits>=0)g.electricalConduitSystem.SetConnections(links,cell,built);
                    return (int)g.electricalConduitSystem.GetConnections(cell,built);
                }
                return -1;
            }
            private static void RestoreSettings(SceneEntry row,List<MinionIdentity> crew=null)
            {
                var obj=row.Local;
                var s=row.Cabin;
                if(s==null)throw new InvalidDataException("缺少舱内设置");
                var name=obj.GetComponent<UserNameable>();
                if(name!=null && !string.IsNullOrEmpty(s.Name) && s.Name.Length<=256)name.SetName(s.Name);
                var filter=obj.GetComponent<TreeFilterable>();
                if(filter!=null && s.Filter!=null){
                    if(s.Filter.Length>8192 || s.Filter.Any(t=>string.IsNullOrEmpty(t) || t.Length>256))
                        throw new InvalidDataException("舱内过滤设置错误");
                    filter.UpdateFilters(new HashSet<Tag>(s.Filter.Select(t=>new Tag(t))));
                }
                var cap=obj.GetComponent<IUserControlledCapacity>();
                if(cap!=null && s.Limit>=cap.MinCapacity && s.Limit<=cap.MaxCapacity)cap.UserMaxCapacity=s.Limit.Value;
                if(s.Particles.HasValue){
                    var engine=obj.GetComponent<HEPFuelTank>();
                    var storage=obj.GetComponent<HighEnergyParticleStorage>();
                    float amount=s.Particles.Value;
                    if(engine==null || storage==null || !(amount>=0 && amount<=engine.MaxCapacity))
                        throw new InvalidDataException("辐射粒子燃料数量无效");
                    // Lowering the user's fill target need not drain fuel already stored.
                    float limit=engine.UserMaxCapacity;
                    try{
                        if(amount>limit)engine.UserMaxCapacity=amount;
                        float delta=amount-storage.Particles;
                        if(delta>0)storage.Store(delta);
                        if(delta<0)storage.ConsumeAndGet(-delta);
                    }finally{if(engine.UserMaxCapacity!=limit)engine.UserMaxCapacity=limit;}
                    if(Math.Abs(storage.Particles-amount)>0.001f)
                        throw new InvalidDataException("辐射粒子燃料恢复不完整");
                }
                if(s.Connections>=0)CabinConnections(obj,row.Cell,s.Connections,!s.Planned);
                if(s.Control!=null)RestoreControls(obj,s.Control);
                ApplyEquipment(row);
                // Native load removes unknown filter entries and drops their contents.
                // Discover only goods physically delivered to a filtered locker.
                if(filter!=null && obj.GetComponent<StorageLocker>()!=null){
                    foreach(var store in obj.GetComponents<Storage>())
                    foreach(var item in store.items){
                        if(item==null)continue;
                        var id=item.GetComponent<KPrefabID>();
                        if(id==null || !filter.AcceptedTags.Contains(id.PrefabTag))continue;
                        var category=DiscoveredResources.GetCategoryForEntity(id);
                        if(category!=Tag.Invalid && store.storageFilters.Contains(category))
                            DiscoveredResources.Instance.Discover(id.PrefabTag,category);
                    }
                }
                if(!s.Planned)RestoreWork(obj,s,crew);
                if(!s.Planned)RestoreToggle(obj,row.Device.Machine!=null && row.Device.Machine.Toggle==true);
                var remove=obj.GetComponent<Deconstructable>();
                if(s.Remove && remove!=null && !remove.IsMarkedForDeconstruction())remove.QueueDeconstruction(false);
                if(!s.Remove && remove!=null && remove.IsMarkedForDeconstruction())remove.CancelDeconstruction();
                var priority=obj.GetComponent<Prioritizable>();
                var level=(PriorityScreen.PriorityClass)s.PriorityClass;
                if(priority!=null && s.Priority>=1 && s.Priority<=9 && Enum.IsDefined(typeof(PriorityScreen.PriorityClass),level))
                    priority.SetMasterPriority(new PrioritySetting(level,s.Priority));
                Workable task=s.Planned?(Workable)obj.GetComponent<Constructable>():s.Remove?remove:null;
                if(task!=null && s.Remaining>=0 && s.Remaining<1e8f)task.WorkTimeRemaining=s.Remaining.Value;
            }
            private static CabinSettings CaptureLife(GameObject obj)
            {
                var s=new CabinSettings();
                var p=obj.GetComponent<PrimaryElement>();
                if(p!=null)s.Body=new StackView{Element=p.ElementID,Mass=p.Mass,Temp=Heat381.Read(p),Disease=p.DiseaseIdx,Count=p.DiseaseCount};
                if(obj.GetComponent<Uprootable>()!=null){
                    foreach(var b in Components.BuildingCompletes.GetWorldItems(obj.GetMyWorldId())){
                        if(b==null)continue;
                        var plot=b.GetComponent<PlantablePlot>();
                        if(plot!=null && plot.plant!=null && plot.plant.gameObject==obj){s.Planter=Grid.PosToCell(b);break;}
                    }
                }
                return s;
            }
            private static void RestoreLife(SceneEntry row,List<SceneEntry> rows)
            {
                var obj=row.Local;
                var s=row.Cabin;
                if(s!=null && s.Planter>=0){
                    var plot=rows.Where(x=>x.Cell==s.Planter && x.Kind=="building")
                        .Select(x=>x.Local.GetComponent<PlantablePlot>()).FirstOrDefault(x=>x!=null);
                    if(plot==null || plot.plant!=null || row.Kind!="plant")throw new InvalidDataException("种植位置冲突");
                    obj.SetActive(true);
                    plot.ReplacePlant(obj,false);
                    if(plot.plant==null || plot.plant.gameObject!=obj)throw new InvalidDataException("舱内作物绑定失败");
                }
                if(s!=null && s.Body!=null){
                    var p=obj.GetComponent<PrimaryElement>();
                    if(p==null || !(s.Body.Mass>=0 && s.Body.Mass<1e7f) ||
                        s.Body.Count<0 || (s.Body.Disease!=255 && s.Body.Disease>=Db.Get().Diseases.resources.Count))
                        throw new InvalidDataException("舱内生物状态错误");
                    p.Mass=s.Body.Mass;
                    // Legacy cabins omitted Element. Keep the actual species material
                    // rather than assigning the unresolvable default hash.
                    if(s.Body.Element==0 || ElementLoader.FindElementByHash(s.Body.Element)==null)
                        s.Body.Element=p.ElementID;
                    RestoreStack(obj,s.Body);
                }
                RestoreLifeValues(row,obj);
            }
            // ONI owns KPrefabID and its tracker. Portable identities never replace engine IDs.
            private static Guid LocalEntity(KPrefabID obj){
                var key=SaveLoader.Instance.GameInfo.colonyGuid.ToByteArray();
                var id=BitConverter.GetBytes(obj.InstanceID);
                for(int i=0;i<4;i++)key[12+i]^=id[i];
                return new Guid(key);
            }
            private static Guid CrewKey(MinionIdentity m){
                var obj=m.GetComponent<KPrefabID>();
                var mark=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                string key;
                if(mark!=null && mark.CrewTransfers!=null && mark.CrewTransfers.TryGetValue(obj.InstanceID,out key))return Guid.Parse(key);
                return LocalEntity(obj);
            }
            private static void BindCrewKey(MinionIdentity m,string key){
                var mark=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(mark==null || string.IsNullOrEmpty(key))return;
                var incoming=Guid.Parse(key);
                if(incoming==Guid.Empty)throw new InvalidDataException("乘员身份无效");
                var obj=m.GetComponent<KPrefabID>();
                if(m.assignableProxy.Get()==null || !object.ReferenceEquals(m.assignableProxy.Get().target,m))
                    throw new InvalidDataException("乘员指派引用异常");
                var used=new HashSet<Guid>(Components.LiveMinionIdentities.Items.Where(x=>x!=null && x!=m).Select(CrewKey));
                var unique=incoming;
                while(used.Contains(unique))unique=Guid.NewGuid();
                if(mark.CrewTransfers==null)mark.CrewTransfers=new Dictionary<int,string>();
                mark.CrewTransfers[obj.InstanceID]=unique.ToString("N");
                if(unique!=incoming && four!=null){
                    four.AskIdentity("复制人 "+m.GetProperName(),()=>{
                        if(m==null || CrewKey(m)!=unique)return false;
                        var old=Components.LiveMinionIdentities.Items.Where(x=>x!=null && x!=m && CrewKey(x)==incoming).ToArray();
                        if(old.Length!=1)return false;
                        mark.CrewTransfers[old[0].GetComponent<KPrefabID>().InstanceID]=unique.ToString("N");
                        mark.CrewTransfers[obj.InstanceID]=incoming.ToString("N");
                        return true;
                    });
                }
            }
            private sealed class Carry
            {
                public string Entity;
                public StackView[] Worn;
                public StackView[][] Bags;
                public bool NativeBody;
            }
            private static Equippable[] WornBy(MinionIdentity m)
            {
                return m.GetEquipment().Slots.Select(slot=>slot.assignable as Equippable)
                    .Where(eq=>eq!=null && eq.isEquipped).ToArray();
            }
            private static Carry CaptureCarry(MinionIdentity m,bool ship=false)
            {
                var gear=WornBy(m);
                var seen=new HashSet<int>();
                var worn=gear.Select(eq=>CabinStack(eq.gameObject,true,seen)).ToArray();
                if(worn.Any(x=>x==null || x.Extra==null))throw new InvalidDataException("乘员装备不支持交割");
                bool native=ship && m.model==BionicMinionConfig.MODEL;
                var bags=m.GetComponents<Storage>().Select(store=>native && bodyStores.Contains(store.storageID)?new StackView[0]:store.items
                    .Where(item=>item!=null && !gear.Any(eq=>eq.gameObject==item))
                    .Select(item=>CabinStack(item,false,seen)).ToArray()).ToArray();
                foreach(var v in bags.SelectMany(x=>x))ValidateCargoStack(v,true);
                return new Carry{Entity=Guid.NewGuid().ToString("N"),Worn=worn,Bags=bags,NativeBody=native};
            }
            private static void RestoreCarry(MinionIdentity m,Carry state)
            {
                BindCrewKey(m,state.Entity);
                int c=Grid.PosToCell(m);
                var stores=m.GetComponents<Storage>();
                if(state.Worn==null || state.Worn.Length>32 || state.Bags==null || state.Bags.Length!=stores.Length)
                    throw new InvalidDataException("乘员物品栏不符");
                if(state.NativeBody && m.model!=BionicMinionConfig.MODEL)throw new InvalidDataException("乘员机型不符");
                for(int i=0;i<stores.Length;i++){
                    if(state.NativeBody && bodyStores.Contains(stores[i].storageID)){
                        if(state.Bags[i]==null || state.Bags[i].Length!=0)throw new InvalidDataException("仿生物品重复登记");
                        continue;
                    }
                    FillCabinStore(stores[i],c,state.Bags[i]);
                }
                foreach(var v in state.Worn){
                    ValidateCargoStack(v,true);
                    if(v.Extra==null || Prefab(v.Tag).GetComponent<Equippable>()==null)throw new InvalidDataException("乘员装备错误");
                    var eq=SpawnSpecial(c,v).GetComponent<Equippable>();
                    eq.Spawn();
                    eq.Assign(m);
                    m.GetEquipment().Equip(eq);
                    if(!eq.isEquipped)throw new InvalidDataException("乘员装备恢复失败");
                    // Equip starts the receiver's clock. Preserve elapsed wear even if
                    // its local colony is younger than the sender's.
                    if(v.Extra.EquippedCycles.HasValue)
                        eq.GetComponent<Durability>().TimeEquipped=GameClock.Instance.GetTimeInCycles()-v.Extra.EquippedCycles.Value;
                }
            }
        }
    }
}
