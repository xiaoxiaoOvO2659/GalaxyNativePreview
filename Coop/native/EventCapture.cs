using System;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            private CaptureIndex captureIndex;

            // All callbacks and Unity reads live on the game thread. The background
            // encoder receives only the serialized buffer, never these references.
            private sealed partial class CaptureIndex : IDisposable
            {
                internal sealed class Source
                {
                    internal int Slot;
                    internal SaveLoadRoot Root;
                    internal GameObject Object;
                    internal Tag Tag;
                    internal HotRow Hot;
                    internal BuildingComplete Fixed;
                    internal SceneEntry Key,Living;
                    internal Region Area;
                    internal int Stamp,World,Layer,Checks;
                    internal float SeenAt;
                    internal double Tick;
                }
                private readonly SaveManager manager;
                private readonly ConduitFlow liquid,gas;
                private readonly Dictionary<SaveLoadRoot,Source> known=new Dictionary<SaveLoadRoot,Source>();
                private readonly List<Source> sources=new List<Source>();
                internal readonly List<Source> Archive=new List<Source>();
                // Manual-only users may go many cycles between captures. Reuse tombstones
                // immediately, without retaining old game objects until another request.
                private readonly Stack<int> available=new Stack<int>();
                private int topology;
                internal readonly HashSet<GameObject> Sites=new HashSet<GameObject>();
                private readonly Dictionary<Tag,bool> siteTags=new Dictionary<Tag,bool>();
                internal long Hits,Reads,IndexHits,Registered,Removed,Signals,Inventories,OreEvents,PipeChanges;
                internal CaptureIndex(SaveManager manager)
                {
                    this.manager=manager;
                    foreach(var group in manager.GetLists())
                    foreach(var root in group.Value)if(root!=null)Add(root,group.Key);
                    liquid=Game.Instance.liquidConduitFlow;gas=Game.Instance.gasConduitFlow;
                    manager.onUnregister+=Unregister;
                    manager.onRegister+=Register;
                    liquid.onConduitsRebuilt+=Rebuilt;
                    gas.onConduitsRebuilt+=Rebuilt;
                }
                private void Rebuilt(){topology++;}
                private void Add(SaveLoadRoot root,Tag tag)
                {
                    if(known.ContainsKey(root))return;
                    var s=new Source{Root=root,Object=root.gameObject,Tag=tag};
                    known.Add(root,s);
                    try{
                        var id=s.Object.GetComponent<KPrefabID>().PrefabTag;
                        bool site;
                        if(!siteTags.TryGetValue(id,out site)){
                            var prefab=Assets.TryGetPrefab(id);
                            siteTags[id]=site=prefab!=null && SiteViewKind(prefab)!=null;
                        }
                        if(site)Sites.Add(s.Object);
                    }catch(Exception ex){if(!ViewFault(ex))throw;ViewWarning("site index",ex);}
                    if(available.Count==0){s.Slot=sources.Count;sources.Add(s);}
                    else{s.Slot=available.Pop();sources[s.Slot]=s;}
                }
                private void Register(SaveLoadRoot root)
                {
                    if(root==null)return;
                    Add(root,root.GetComponent<KPrefabID>().GetSaveLoadTag());
                    if(areas.Count!=0)try{Invalidate(Grid.PosToCell(root.gameObject),SceneBits);}catch(Exception ex){if(!ViewFault(ex))throw;ViewWarning("region registration",ex);}
                    Registered++;
                }
                private void Unregister(SaveLoadRoot root)
                {
                    Source s;
                    if(ReferenceEquals(root,null) || !known.TryGetValue(root,out s))return;
                    known.Remove(root);Sites.Remove(s.Object);
                    if(s.Hot!=null)s.Hot.Detach();
                    available.Push(s.Slot);
                    if(s.Area!=null)s.Area.Dirty(s.Layer);
                    s.Area=null;s.Living=null;
                    s.Root=null;s.Object=null;s.Hot=null;s.Key=null;s.Fixed=null;Removed++;
                }
                public void Dispose()
                {
                    if(manager!=null){
                        manager.onRegister-=Register;
                        manager.onUnregister-=Unregister;
                    }
                    liquid.onConduitsRebuilt-=Rebuilt;
                    gas.onConduitsRebuilt-=Rebuilt;
                    foreach(var s in sources)if(s.Hot!=null)s.Hot.Detach();
                    areas.Clear();Sites.Clear();siteTags.Clear();known.Clear();sources.Clear();available.Clear();Archive.Clear();
                }
                internal IEnumerable<SaveLoadRoot> Collect(WorldContainer world,List<SceneEntry> output,bool lookup,int layers,PreviewWork work)
                {
                    Archive.Clear();
                    int end=sources.Count;
                    for(int i=0;i<end;i++){
                        // Budget cached and non-world roots too, even when none reach the caller.
                        if(work!=null && work.Pause())yield return null;
                        var s=sources[i];
                        if(s.Root==null)continue;
                        var obj=s.Object;
                        if(lookup && s.Key!=null){
                            if(s.Fixed!=null && obj.activeInHierarchy && Grid.PosToCell(obj)==s.Key.Cell){
                                if(InWorld(world,s.Key.Cell)){
                                    s.Key.Rotation=(int)s.Fixed.Orientation;
                                    if((layers&LayerOf(s.Key))!=0)output.Add(s.Key);IndexHits++;
                                }
                                continue;
                            }
                            s.Key=null;s.Fixed=null;
                        }
                        if(!lookup && publishing && s.Living!=null){
                            try{if(UseLife(s,world,output,layers))continue;}
                            catch(Exception ex){if(!ViewFault(ex))throw;ViewWarning("life cache W"+world.id,ex);}
                            s.Living=null;s.Area=null;
                        }
                        if(!lookup && s.Hot!=null){
                            if((layers&(s.Area==null?s.Hot.Layer:s.Layer))==0)continue;
                            bool appended=false;
                            try{
                                if(publishing && s.Area!=null){
                                    if(world.id!=s.World && obj.GetMyWorldId()!=world.id)continue;
                                    if(s.World==world.id && InWorld(world,s.Hot.Entry.Cell) && Fresh(s) && s.Hot.TryRegion(world,output)){
                                        Hits++;continue;
                                    }
                                }
                                int before=output.Count;
                                appended=s.Hot.TryAppend(world,output);
                                if(publishing && appended && output.Count>before)Track(s,s.Hot.Entry,s.Hot.Layer);
                            }
                            catch(Exception ex){ViewWarning("cache W"+world.id,ex);}
                            if(appended){
                                // An item that moved onto a rail is later folded into its
                                // conveyor row. Keep it eligible for the opaque archive.
                                if(s.Hot.IsLoose)Archive.Add(s);
                                Hits++;continue;
                            }
                            s.Hot.Detach();s.Hot=null;s.Area=null;
                        }
                        if(!BelongsTo(s.Root,world))continue;
                        if(!lookup)Archive.Add(s);
                        if(!obj.activeInHierarchy)continue;
                        Reads++;
                        yield return s.Root;
                    }
                }
                internal void Remember(SaveLoadRoot root,SceneEntry entry,BuildingComplete building,bool lookup)
                {
                    if(publishing && !lookup && (entry.Kind=="plant" || entry.Kind=="animal") && entry.Vine==null){
                        Source life;
                        if(known.TryGetValue(root,out life)){Track(life,entry,LayerOf(entry));life.Living=entry;}
                        return;
                    }
                    if(entry.Kind=="building"){
                        if(building==null || (!PassiveStructure(building.Def) &&
                            entry.Tag!=StorageLockerConfig.ID && entry.Tag!=LogicSwitchConfig.ID))return;
                    }else if(entry.Kind=="item"){
                        var stack=entry.Items[0];
                        if(stack.Tag==null || stack.Extra!=null || stack.Rot>=0 || stack.Incubation>=0 ||
                            entry.Tag!=ElementLoader.FindElementByHash(stack.Element).tag.Name)return;
                    }else return;
                    Source s;
                    if(!known.TryGetValue(root,out s))return;
                    if(lookup){
                        if(building!=null){s.Key=entry;s.Fixed=building;}
                    }else{
                        s.Hot=new HotRow(this,s,entry,building);
                        if(publishing){s.Hot.BindRegion();Track(s,entry,s.Hot.Layer);}
                    }
                }

                internal sealed partial class HotRow
                {
                    private readonly CaptureIndex index;
                    private readonly Source source;
                    private readonly SceneEntry row;
                    private readonly PrimaryElement material;
                    private readonly BuildingComplete building;
                    private readonly BuildingHP hp;
                    private readonly BuildingEnabledButton button;
                    private readonly LogicSwitch toggle;
                    private readonly LogicPorts ports;
                    private readonly Conduit pipe;
                    private readonly Pickupable ore;
                    private readonly Storage[] stores;
                    private int eventId=-1,oreId=-1,network;
                    private bool dirty;
                    internal int Layer {get{return LayerOf(row);}}
                    internal bool IsLoose {get{return row.Kind=="item";}}
                    private PrimaryElement[][] materials;
                    private void CacheStocks()
                    {
                        materials=new PrimaryElement[stores.Length][];
                        for(int i=0;i<stores.Length;i++){
                            var list=stores[i].items;
                            materials[i]=new PrimaryElement[list.Count];
                            for(int j=0;j<list.Count;j++)if(list[j]!=null)materials[i][j]=list[j].GetComponent<PrimaryElement>();
                        }
                    }
                    internal HotRow(CaptureIndex owner,Source s,SceneEntry entry,BuildingComplete b)
                    {
                        index=owner;source=s;row=entry;building=b;
                        var obj=s.Object;
                        material=obj.GetComponent<PrimaryElement>();
                        if(row.Kind=="item"){
                            ore=obj.GetComponent<Pickupable>();
                            material.onDataChanged+=OnMass;
                            eventId=s.Root.Subscribe((int)GameHashes.OnStore,OnOre);
                            oreId=s.Root.Subscribe((int)GameHashes.OreSizeChanged,OnOre);
                            return;
                        }
                        hp=obj.GetComponent<BuildingHP>();
                        button=obj.GetComponent<BuildingEnabledButton>();
                        ports=obj.GetComponent<LogicPorts>();
                        pipe=obj.GetComponent<Conduit>();network=index.topology;
                        if(row.Tag==LogicSwitchConfig.ID){
                            toggle=obj.GetComponent<LogicSwitch>();
                            eventId=s.Root.Subscribe((int)GameHashes.LogicEvent,OnSignal);
                        }else if(row.Tag==StorageLockerConfig.ID){
                            stores=obj.GetComponents<Storage>();
                            CacheStocks();
                            eventId=s.Root.Subscribe((int)GameHashes.OnStorageChange,OnStorage);
                        }
                    }
                    private void OnMass(PrimaryElement value)
                    {
                        if(value.Mass!=row.Items[0].Mass){index.OreEvents++;dirty=true;}
                    }
                    private void OnOre(object unused){index.OreEvents++;dirty=true;}
                    private void OnSignal(object unused){index.Signals++;dirty=true;}
                    private void OnStorage(object unused){index.Inventories++;dirty=true;}
                    internal void Detach()
                    {
                        if(IsLoose && material!=null)material.onDataChanged-=OnMass;
                        if(source.Root==null)return;
                        if(eventId>=0)source.Root.Unsubscribe(eventId);
                        if(oreId>=0)source.Root.Unsubscribe(oreId);
                    }
                    internal bool TryAppend(WorldContainer w,List<SceneEntry> output)
                    {
                        var obj=source.Object;
                        if(!obj.activeInHierarchy || material==null)return false;
                        if(row.Kind=="item"){
                            if(dirty || ore==null || ore.objectLayerListItem==null || material.Mass<=0 ||
                                material.ElementID!=row.Items[0].Element)return false;
                            var pos=obj.transform.position;
                            if(!(pos.x>=0 && pos.y>=0 && pos.x<Grid.WidthInCells && pos.y<Grid.HeightInCells))return false;
                            int cell=Grid.PosToCell(obj);
                            if(!InWorld(w,cell) || obj.GetMyWorldId()!=w.id)return false;
                            row.Cell=cell;row.X=pos.x;row.Y=pos.y;
                            var stack=row.Items[0];
                            stack.Mass=material.Mass;stack.Temp=Heat381.Read(material);
                            stack.Disease=material.DiseaseIdx;stack.Count=material.DiseaseCount;
                        }else{
                            if(building==null || Grid.PosToCell(obj)!=row.Cell || (int)building.Orientation!=row.Rotation)return false;
                            if(!InWorld(w,row.Cell))return true;
                            row.Temp=Heat381.Read(material);
                            // Cutting a link does not change either neighbour's prefab or contents.
                            if(row.Links.HasValue)row.Links=CabinConnections(obj,row.Cell,-1,true);
                            var d=row.Device;
                            if(d.Custom!=null)d.Custom=PreviewFields(obj);
                            CaptureHealth(d,hp);
                            if(button!=null)d.Enabled=button.IsEnabled;
                            if(pipe!=null)RefreshPipe(d);
                            if(toggle!=null && toggle.IsSwitchedOn!=d.SwitchOn)dirty=true;
                            if(stores!=null && !dirty)RefreshStores(d);
                            if(dirty){
                                row.Device=CaptureEquipment(obj,row.Cell,building.Def);
                                if(stores!=null)CacheStocks();
                                dirty=false;
                            }else if(ports!=null && toggle==null && ports.outputPortInfo!=null){
                                if(d.Signals==null || ports.outputPortInfo.Length!=d.Signals.Length)return false;
                                for(int i=0;i<d.Signals.Length;i++)d.Signals[i]=ports.GetOutputValue(ports.outputPortInfo[i].id);
                            }
                            if(stores!=null || toggle!=null)row.Device.Panel=CapturePanel(obj);
                        }
                        try{
                            row.Pending=ReadPending(obj,IsLoose);
                            if(!IsLoose || row.Pose!=null)row.Pose=SampleDisplay(obj,row.Kind,building,false);
                        }catch(Exception ex){
                            if(!IsLoose || !ViewFault(ex))throw;
                            WarnItem(row.Tag,ex);return false;
                        }
                        output.Add(row);
                        return true;
                    }
                    private void RefreshPipe(Equipment d)
                    {
                        // Rebuild callbacks cover topology, not movement of fluid inside a segment.
                        var flow=pipe.GetFlowManager();
                        if(network!=index.topology){network=index.topology;d.Pipe=null;}
                        if(!flow.HasConduit(row.Cell)){d.Pipe=null;return;}
                        var c=flow.GetContents(row.Cell);
                        var old=d.Pipe;
                        if(c.mass<=0){if(old!=null)index.PipeChanges++;d.Pipe=null;return;}
                        if(old!=null && old.Element==c.element && old.Mass==c.mass && old.Temp==c.temperature &&
                            old.Disease==c.diseaseIdx && old.Count==c.diseaseCount)return;
                        if(old==null)old=d.Pipe=new StackView();
                        old.Element=c.element;old.Mass=c.mass;old.Temp=Heat381.Matter(c.temperature,c.element,c.mass);
                        old.Disease=c.diseaseIdx;old.Count=c.diseaseCount;index.PipeChanges++;
                    }
                    private void RefreshStores(Equipment d)
                    {
                        // Store/transfer may suppress events. Food may also age in a closed bin.
                        for(int i=0;i<stores.Length;i++){
                            if(stores[i]==null || stores[i].items.Count!=d.Stores[i].Length ||
                                materials[i].Length!=d.Stores[i].Length){dirty=true;return;}
                            for(int j=0;j<d.Stores[i].Length;j++){
                                var p=materials[i][j];
                                var stack=d.Stores[i][j];
                                if(p==null || p.gameObject!=stores[i].items[j] || !(p.Mass>0) || p.ElementID!=stack.Element){
                                    dirty=true;return;
                                }
                                if(stack.Rot<0 && stack.Incubation<0 && stack.Tag==p.Element.tag.Name){
                                    stack.Mass=p.Mass;stack.Temp=Heat381.Read(p);
                                    stack.Disease=p.DiseaseIdx;stack.Count=p.DiseaseCount;
                                    continue;
                                }
                                var fresh=PreviewStack(stores[i].items[j]);
                                if(fresh==null){dirty=true;return;}
                                d.Stores[i][j]=fresh;
                            }
                        }
                    }
                }
            }
        }
    }
}
