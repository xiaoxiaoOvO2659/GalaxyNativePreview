using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json;
using HarmonyLib;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // An owner can store a material that has not been discovered locally.
        // The normal on-load filter cleanup would eject that stack on the subscriber.
        [HarmonyPatch(typeof(TreeFilterable),"RemoveIncorrectAcceptedTags")]
        private static class PreserveRemoteFilters
        {
            private static bool Prefix(TreeFilterable __instance)
            {
                if(SaveGame.Instance==null || SaveLoader.Instance==null || ClusterManager.Instance==null)return true;
                var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                Guid peer;
                if(marker==null || !marker.Crewless || !Guid.TryParse(marker.Peer,out peer))return true;
                var home=ClusterManager.Instance.GetStartWorld();
                int cell=Grid.PosToCell(__instance.gameObject);
                if(home==null || (marker.FourHomes==null && marker.Planet==home.id) || !Grid.IsValidCell(cell))
                    return true;
                var local=SaveLoader.Instance.GameInfo.colonyGuid;
                var link=new PairBinding{Local=local,Peer=peer,Host=local.ToByteArray()[14]==home.id};
                return !link.IsCrewless(Grid.WorldIdx[cell]);
            }
        }

        private sealed partial class PairRoom
        {
            // This section is independent of KSerialization. Peer bytes are never
            // deserialized as game classes and instance IDs are always local.
            private sealed class StackView
            {
                public string Tag;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public Special Extra;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public SpecialUnit Unit;
                [JsonIgnore] public bool RecoveredHeat,KeepGerms;
                public float Mass, Temp, Rot=-1, Incubation=-1;
                public SimHashes Element;
                public byte Disease=255;
                public int Count;
            }

            // Reuse only empty scratch space for routine previews. A large one-off world
            // must not pin buffers (or Unity references) for the rest of the game.
            private Dictionary<SceneKey,MatchBucket> spareIndex;
            private HashSet<int> spareIds;
            private struct MatchBucket {
                internal SceneEntry First;
                internal List<SceneEntry> Extra;
                internal int Count {get{return Extra==null?1:1+Extra.Count;}}
                internal SceneEntry At(int i){return i==0?First:Extra[i-1];}
                internal bool TwinDoors(){
                    int doors=0;
                    for(int i=0;i<Count;i++){
                        var c=At(i);
                        if(c.Local!=null && !IsSite(c) && c.Local.GetComponent<Door>()!=null && ++doors>1)return true;
                    }
                    return false;
                }
            }
            private sealed class CropSample {
                public int Percent,Issues,Plot=-1;
                public bool Ripe,Active,Wild,Wilt;
                internal string Summary(){
                    bool en=LocaleGT.T("本地周期")=="Cycles";
                    string state=Wilt?(en?"Wilting":"萎蔫"):Ripe?(en?"Ready to harvest":"成熟"):Active?(en?"Growing":"生长中"):(en?"Growth paused":"停止生长");
                    string line=(en?"Owner • ":"对方星球 · ")+state+" "+Percent+"%"+(Wild?(en?" · Wild":" · 野生"):(en?" · Domestic":" · 驯化"));
                    for(int i=0;i<Reasons.Length;i++)if((Issues&(1<<i))!=0)line+=" · "+(en?ReasonsEn[i]:Reasons[i]);
                    return line;
                }
                static readonly string[] Reasons={"温度","气压","气氛","浸没","施肥","干燥","灌溉","光照","黑暗","种植容器","掩埋","根部","辐射","授粉","病菌"};
                static readonly string[] ReasonsEn={"Temperature","Pressure","Atmosphere","Flooded","Fertilizer","Dry","Irrigation","Light","Darkness","Planter","Buried","Roots","Radiation","Pollination","Germs"};
            }
            // The owner supplies the crop animation. Local heat and uproot events must not
            // run the harvest/death state machine of a freshly spawned preview.
            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StandardCropPlant,object> previewCrops=new System.Runtime.CompilerServices.ConditionalWeakTable<StandardCropPlant,object>();
            [HarmonyPatch(typeof(StandardCropPlant),"OnSpawn")]
            private static class PreviewCropSpawn {
                private static bool Preview(StandardCropPlant crop){
                    object key;return previewCrops.TryGetValue(crop,out key);
                }
                private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> input,System.Reflection.Emit.ILGenerator generator){
                    // Keep base.OnSpawn, skip only the local lifecycle in GT-created replicas.
                    foreach(var op in input){
                        yield return op;
                        var method=op.operand as System.Reflection.MethodInfo;
                        if(op.opcode!=System.Reflection.Emit.OpCodes.Call || method==null || method.Name!="OnSpawn" ||
                           !method.DeclaringType.IsAssignableFrom(typeof(StandardCropPlant)))continue;
                        var normal=generator.DefineLabel();
                        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
                        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(PreviewCropSpawn),"Preview"));
                        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Brfalse,normal);
                        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ret);
                        var next=new CodeInstruction(System.Reflection.Emit.OpCodes.Nop);next.labels.Add(normal);yield return next;
                    }
                }
            }
            private static StatusItem cropStatus;
            private static bool IsPreviewCrop(GameObject obj){
                var plant=obj.GetComponent<StandardCropPlant>();object key;
                return plant!=null && previewCrops.TryGetValue(plant,out key);
            }
            private static void ShowCrop(GameObject obj,CropSample sample){
                var sel=obj.GetComponent<KSelectable>();
                if(sel==null)return;
                if(cropStatus!=null && sel.HasStatusItem(cropStatus))sel.RemoveStatusItem(cropStatus,true);
                if(sample==null)return;
                if(cropStatus==null){
                    cropStatus=new StatusItem("GalaxyCrop3100","Crop","Crop","",StatusItem.IconType.Info,NotificationType.Neutral,false,OverlayModes.None.ID,showWorldIcon:false);
                    cropStatus.resolveStringCallback=(s,d)=>((CropSample)d).Summary();
                    cropStatus.resolveTooltipCallback=cropStatus.resolveStringCallback;
                }
                sel.AddStatusItem(cropStatus,sample);
                var monitor=obj.GetComponent<ReceptacleMonitor>();
                if(monitor==null)return;
                PlantablePlot plot=null;
                if(!sample.Wild && Grid.IsValidCell(sample.Plot) && Grid.WorldIdx[sample.Plot]==obj.GetMyWorldId() &&
                    Grid.GetCellRange(sample.Plot,Grid.PosToCell(obj))<=3){
                    var floor=Grid.Objects[sample.Plot,(int)ObjectLayer.Building];
                    if(floor!=null)plot=floor.GetComponent<PlantablePlot>();
                }
                if(plot!=null && monitor.GetReceptacle()!=plot)monitor.SetReceptacle(plot);
                else if(sample.Wild && monitor.Replanted)monitor.SetReceptacle();
            }
            private sealed class SceneEntry
            {
                internal SceneEntry WithoutStock(){
                    if(Device==null || Device.Stores==null || Device.Stores.Length==0 || IsSite(this))return this;
                    var copy=(SceneEntry)MemberwiseClone();copy.Device=Device.WithoutStock();return copy;
                }
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public CropSample Crop;
                public string Kind, Tag;
                public int Cell, Rotation;
                public float X, Y, Value = -1f, Temp;
                public string[] Materials;
                public StackView[] Items;
                public Equipment Device;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public DigState Dig;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public PendingOrder Pending;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public int? Links;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public ParkedView Parked;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public int? TowerHeight;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public DisplayPose Pose;
                public float?[] Life;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public VineLink Vine;
                [JsonIgnore] public SceneEntry VineParent;
                public string[] Mutations;
                public int AnimalId;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public CabinSettings Cabin;
                public Dictionary<string,float> EggWeights;
                [JsonIgnore] public GameObject Local;
                [JsonIgnore] public bool Block136;
            }

            private sealed class VineLink {
                public int X,Y,Depth,Shape;
                public bool Left;
            }
            // A vine segment has no independent lifecycle. Store the adjacent
            // parent as a relative offset so the link also survives relocation.
            private static VineLink VineParentOf(GameObject obj){
                var branch=obj.GetSMI<VineBranch.Instance>();
                var mother=branch==null || branch.Mother==null?null:branch.Mother.GetSMI<VineMother.Instance>();
                if(mother==null)return null;
                for(int side=0;side<2;side++){
                    var parent=branch.Mother;
                    var child=side==0?mother.LeftBranch:mother.RightBranch;
                    for(int d=1;child!=null && d<=VineMotherConfig.MAX_BRANCH_NETWORK_COUNT;d++){
                        if(child==obj){
                            var a=Grid.PosToXY(parent.transform.position);var b=Grid.PosToXY(obj.transform.position);
                            return new VineLink{X=a.x-b.x,Y=a.y-b.y,Depth=d,Shape=(int)branch.MyShape,Left=side==0};
                        }
                        parent=child;
                        var link=parent.GetSMI<VineBranch.Instance>();
                        child=link==null?null:link.Branch;
                    }
                }
                return null;
            }
            private static void AttachVine(SceneEntry entry,GameObject obj){
                var child=obj.GetSMI<VineBranch.Instance>();
                var parent=entry.VineParent.Local;
                if(entry.Vine.Depth==1){
                    var mother=parent.GetSMI<VineMother.Instance>();
                    child.SetupRootInformation(mother);
                    if(entry.Vine.Left)mother.sm.LeftBranch.Set(obj,mother);
                    else mother.sm.RightBranch.Set(obj,mother);
                }else{
                    var root=parent.GetSMI<VineBranch.Instance>();
                    child.SetupRootInformation(root);
                    root.sm.Branch.Set(obj,root);
                }
                child.sm.BranchShape.Set(entry.Vine.Shape,child);
            }
            private List<SceneEntry> staged;
            private readonly Dictionary<int,Dictionary<int,GameObject>> animalsByWorld=new Dictionary<int,Dictionary<int,GameObject>>();
            private Dictionary<int,GameObject> animals;
            private int stage,stageCursor;
            private float stageAt;
            private static bool Buildable(BuildingDef def)
            {
                // Native ruins have complete prefabs and can be deconstructed, but
                // their definitions are intentionally absent from the player's menu.
                if(def==null)return false;
                if(!def.ShowInBuildMenu)return (def.PrefabID==TilePOIConfig.ID || def.PrefabID==POIDoorInternalConfig.ID) &&
                    def.BuildingComplete!=null && def.BuildingComplete.GetComponent<Deconstructable>()!=null;
                if(supportedDefs.Contains(def))return true;
                bool ok=def.BuildingComplete != null &&
                    def.BuildingUnderConstruction != null && def.BuildingComplete.GetComponent<Deconstructable>() != null &&
                    def.BuildingComplete.GetComponent<Telepad>() == null && def.BuildingComplete.GetComponent<RocketModuleCluster>()==null &&
                    !def.PrefabID.StartsWith("Rocket",StringComparison.Ordinal);
                if(ok)supportedDefs.Add(def);
                return ok;
            }
            private static readonly HashSet<BuildingDef> supportedDefs=new HashSet<BuildingDef>();

            private static string LifeKind(GameObject obj)
            {
                if (obj == null || obj.GetComponent<MinionIdentity>() != null || obj.GetComponent<Building>() != null)
                    return null;
                if (obj.GetComponent<CreatureBrain>() != null) return "animal";
                if (obj.GetComponent<Uprootable>() != null) return "plant";
                return null;
            }

            private static bool IsItem(GameObject obj,bool nested=false)
            {
                if (obj == null || obj.GetComponent<Pickupable>() == null || obj.GetComponent<MinionIdentity>() != null ||
                    obj.GetComponent<MinionAssignablesProxy>() != null || (!nested && obj.GetComponent<Storage>() != null) ||
                    obj.GetComponent<Building>() != null || LifeKind(obj) != null) return false;
                var primary = obj.GetComponent<PrimaryElement>();
                return primary != null && primary.Element != null && primary.Element.IsSolid;
            }

   private static readonly HashSet<string> missingViews=new HashSet<string>();
   private static void SkipView(string id){
    if(missingViews.Count<128 && missingViews.Add(id))
     Debug.LogWarning("[Galaxy View] 缺少兼容的本地定义，仅跳过只读显示 "+id);
   }
   // Only the read-only receiver consults this cache. A transfer must retain its full payload.
   private static readonly Dictionary<KPrefabID,bool> viewIds127=new Dictionary<KPrefabID,bool>();
   private static readonly Dictionary<BuildingDef,bool> viewDefs127=new Dictionary<BuildingDef,bool>();
   private static readonly Dictionary<SimHashes,bool> viewElements127=new Dictionary<SimHashes,bool>();
   private static readonly HashSet<int> started127=new HashSet<int>();
   private static readonly HashSet<int> finished127=new HashSet<int>();
   private static bool Element127(Element element){
       if(element==null)return false;
       if(string.IsNullOrEmpty(element.dlcId) || element.dlcId=="EXPANSION1_ID")return true;
       bool ok;
       if(!viewElements127.TryGetValue(element.id,out ok)){
           // Leave mod-specific identifiers to their own registered definitions.
           ok=!DlcManager.CONTENT_ONLY_DLC_IDS.Contains(element.dlcId) ||
              (DlcManager.IsContentSubscribed(element.dlcId) && Game.IsDlcActiveForCurrentSave(element.dlcId));
           viewElements127[element.id]=ok;
       }
       return ok;
   }
   private static bool Prefab127(GameObject prefab){
       if(prefab==null)return false;
       var id=prefab.GetComponent<KPrefabID>();
       if(id==null)return false;
       bool ok;
       if(!viewIds127.TryGetValue(id,out ok)){
           ok=prefab.GetDef<PlantBranch.Def>()==null && DlcManager.IsCorrectDlcSubscribed(id) && Game.IsCorrectDlcActiveForCurrentSave(id);
           viewIds127[id]=ok;
       }
       return ok;
   }
   private static bool Building127(BuildingDef def,bool site){
       if(def==null)return false;
       bool ok;
       if(!viewDefs127.TryGetValue(def,out ok)){
           ok=DlcManager.IsCorrectDlcSubscribed(def) && Game.IsCorrectDlcActiveForCurrentSave(def) && Prefab127(def.BuildingComplete);
           viewDefs127[def]=ok;
       }
       return ok && (!site || Prefab127(def.BuildingUnderConstruction));
   }
   private static bool Stack127(StackView v,int depth){
       if(v==null || depth>16 || !Element127(ElementLoader.FindElementByHash(v.Element)) ||
          (v.Tag!=null && !Prefab127(Prefab(v.Tag))))return false;
       var ext=v.Extra;
       if(ext==null)return true;
       if(ext.Contents!=null)foreach(var child in ext.Contents)if(!Stack127(child,depth+1))return false;
       if(ext.Bins!=null)foreach(var bin in ext.Bins)if(bin!=null)foreach(var child in bin)
           if(!Stack127(child,depth+1))return false;
       return true;
   }
   private static bool VisibleStack(StackView v){
    try{
        if(!Stack127(v,0)){SkipView(v==null?"stack":v.Tag??v.Element.ToString());return false;}
        PreviewStack382(v);ValidateCargoStack(v,true);return true;}
    catch(Exception ex){
        if(!ViewFault(ex))throw;
        WarnItem(v==null?"?":v.Tag??v.Element.ToString(),ex);return false;
    }
   }
   internal static bool ViewFault(Exception ex){
       if(ex is OperationCanceledException || ex is System.Threading.ThreadInterruptedException)return false;
       return !(ex is OutOfMemoryException || ex is StackOverflowException || ex is System.Threading.ThreadAbortException ||
           ex is AccessViolationException);
   }
   private static readonly Dictionary<string,float> viewWarnings=new Dictionary<string,float>();
   internal static void ViewWarning(string part,Exception error){
       if(!ViewFault(error))throw error;
       float now=Time.realtimeSinceStartup,last;
       string key=part+" "+error.GetType().Name;
       if(viewWarnings.TryGetValue(key,out last) && now-last<30)return;
       if(viewWarnings.Count>=128)viewWarnings.Clear();
       viewWarnings[key]=now;
       Debug.LogWarning("[Galaxy View] isolated "+key+" "+error.Message);
       if(now>=nextItemWarning){
           nextItemWarning=now+30;
           Show("部分只读画面暂时无法更新，联机继续。");
       }
   }
   private static float nextItemWarning;
   private static void WarnItem(string tag,Exception ex){
       string key="item "+tag+" "+ex.GetType().Name;
       if(missingViews.Count>=128 || !missingViews.Add(key))return;
       Debug.LogWarning("[Galaxy View] skipped "+key+" "+ex.Message);
       if(Time.realtimeSinceStartup>=nextItemWarning){
           nextItemWarning=Time.realtimeSinceStartup+30;
           Show("已跳过异常物品的只读显示，联机继续。");
       }
   }
   private static bool VisibleRow(SceneEntry e){
    if(e.Kind=="item")return e.Items==null || e.Items.All(VisibleStack);
    if(e.Kind=="animal" || e.Kind=="plant"){
     if(!Prefab127(Prefab(e.Tag))){SkipView(e.Tag);return false;}
    }
    if(e.Kind!="building")return true;
    var def=DefFor(e.Tag);
    if(!Building127(def,IsSite(e)) || !Buildable(def) || (e.Materials!=null && e.Materials.Any(x=>!string.IsNullOrEmpty(x) && !Prefab127(Prefab(x))))){
     SkipView(e.Tag);return false;
    }
    var d=e.Device;
    if(d==null)return true;
    var template=IsSite(e)?def.BuildingUnderConstruction:def.BuildingComplete;
    if(d.Custom!=null){
     try{StateFields(template,d.Custom);}
     catch(InvalidDataException){SkipView(e.Tag+" components");d.Custom=null;}
     catch(JsonException){SkipView(e.Tag+" components");d.Custom=null;}
    }
    if(d.Stores!=null){
     if(d.Stores.Length!=0 && template.GetComponents<Storage>().Length!=d.Stores.Length){
      SkipView(e.Tag+" storage");d.SkipInventory=true;d.Stores=NoStores;
     }
     for(int i=0;i<d.Stores.Length;i++)
      if(d.Stores[i]!=null && !d.Stores[i].All(VisibleStack))d.Stores[i]=d.Stores[i].Where(VisibleStack).ToArray();
    }
    if(d.Rail!=null && !VisibleStack(d.Rail)){d.SkipRail=true;d.Rail=null;}
    if(d.Pipe!=null && (!VisibleStack(d.Pipe) || d.Pipe.Tag!=null)){d.SkipPipe=true;d.Pipe=null;}
    return true;
   }
            private static StackView PreviewStack(GameObject obj)
            {
                try{
                    if(IsItem(obj,true) && (obj.GetComponent<Electrobank>()!=null || StateFields(obj,null,false,true)!=null))return CabinStack(obj);
                    return StackOf(obj);
                }catch(Exception ex){
                    if(!ViewFault(ex))throw;
                    WarnItem(obj==null?"?":obj.name,ex);return null;
                }
            }

            private static StackView StackOf(GameObject obj)
            {
                if(obj==null || obj.GetComponent<MinionIdentity>()!=null || obj.GetComponent<Building>()!=null || LifeKind(obj)!=null)return null;
                var p=obj.GetComponent<PrimaryElement>();
                if(p==null || p.Element==null || p.Mass<=0 || (!IsItem(obj) && !p.Element.IsLiquid && !p.Element.IsGas))return null;
                var rot=obj.GetSMI<Rottable.Instance>();
                var hatch=Db.Get().Amounts.Incubation.Lookup(obj);
                return new StackView { Tag = p.Element.IsSolid?obj.GetComponent<KPrefabID>().PrefabTag.Name:null,
                    Mass=p.Mass, Temp=Heat381.Read(p), Element=p.ElementID, Disease=p.DiseaseIdx, Count=p.DiseaseCount,
                    Incubation=hatch==null?-1:hatch.value,
                    Rot=rot==null?-1:rot.RotValue };
            }

            // Some loaded scenes contain a second DoorComplete at the exact same
            // anchor. Only the door occupying the native building layer publishes.
            private static bool ShadowDoor(GameObject obj,BuildingComplete building,int cell)
            {
                if(!Grid.IsValidCell(cell))return false;
                var current=Grid.Objects[cell,(int)building.Def.ObjectLayer];
                return current!=null && current!=obj && obj.GetComponent<Door>()!=null &&
                    current.GetComponent<Door>()!=null && Grid.PosToCell(current)==cell;
            }
            internal static int BuildingLayer(BuildingDef def){
                if(def==null)return Structures;
                var layer=def.ObjectLayer;
                if((layer>=ObjectLayer.GasConduit && layer<=ObjectLayer.SolidConduitConnection) ||
                   (layer>=ObjectLayer.Wire && layer<=ObjectLayer.TravelTubeConnection))return Networks;
                return Structures;
            }
            private static int LayerOf(SceneEntry entry){
                if(entry.Kind=="pod")return Structures;
                if(entry.Kind=="relic")return Goods;
                if(entry.Kind=="facility")return Networks;
                if(entry.Kind=="item")return Goods;
                if(entry.Kind=="animal")return Animals;
                if(entry.Kind=="plant")return Plants;
                if(entry.Kind=="building")return BuildingLayer(DefFor(entry.Tag));
                return Structures;
            }
            private static List<SceneEntry> ReadScene(WorldContainer world,bool preview=false,bool indexOnly=false,CaptureIndex index=null,bool transferring=false)
            {
                return ReadLayers(world,preview,indexOnly,index,transferring,Everything);
            }
            private static List<SceneEntry> ReadLayers(WorldContainer world,bool preview,bool indexOnly,CaptureIndex index,bool transferring,int layers,HashSet<int> cells=null)
            {
                var result = new List<SceneEntry>();
                foreach(int unused in ScanLayers(world,preview,indexOnly,index,transferring,layers,cells,result,null)){}
                return result;
            }

            private static IEnumerable<int> ScanLayers(WorldContainer world,bool preview,bool indexOnly,CaptureIndex index,bool transferring,int layers,HashSet<int> cells,List<SceneEntry> result,PreviewWork work)
            {
                var riding=new HashSet<GameObject>();
                var single=indexOnly?new Dictionary<string,string[]>():null;
                var candidates=cells!=null?CellRoots(cells,layers):index==null?SaveLoader.Instance.saveManager.GetLists().Values.SelectMany(list=>list):index.Collect(world,result,indexOnly,layers,work);
                foreach(var root in candidates)
                {
                    if(work!=null && ReferenceEquals(root,null)){yield return 0;continue;}
                    try{
                    if(index==null && (root==null || !root.gameObject.activeInHierarchy || !BelongsTo(root,world)))continue;
                    var obj = root.gameObject;
                    var pos = obj.transform.position;
                    int cell = Grid.PosToCell(obj);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world.id || (cells!=null && !cells.Contains(cell))) continue;
                    var entry = new SceneEntry { Local=obj, Cell=cell, Tag=obj.GetComponent<KPrefabID>().PrefabTag.Name,
                        X=pos.x,Y=pos.y };
                    var building = obj.GetComponent<BuildingComplete>();
                    var plan=obj.GetComponent<BuildingUnderConstruction>();
                    if(layers!=Everything){
                        var def=plan!=null?plan.Def:building!=null?building.Def:null;
                        if(def!=null && (layers&BuildingLayer(def))==0){
                            if((layers&Goods)!=0 && obj.GetComponent<SolidConduit>()!=null){
                                var carried=RailItem(cell);if(carried!=null)riding.Add(carried.gameObject);
                            }
                            continue;
                        }
                        if(def==null && (layers&(Life|Goods))==0)continue;
                    }
                    if(plan!=null){
                        var task=obj.GetComponent<Constructable>();
                        if(task==null || !Buildable(plan.Def)){
                            if(world.IsModuleInterior)throw new InvalidDataException("不支持的舱内蓝图 "+entry.Tag);
                            continue;
                        }
                        entry.Kind="building";entry.Tag=plan.Def.PrefabID;entry.Rotation=(int)plan.Orientation;
                        entry.Materials=task.SelectedElementsTags.Select(t=>t.Name).ToArray();
                        entry.Cabin=indexOnly?new CabinSettings{Planned=true}:CaptureSettings(obj,cell,true);
                        entry.Cabin.Replacement=task.IsReplacementTile;
                        if(!indexOnly){
                            entry.Device=CaptureEquipment(obj,cell);
                            if(transferring || (world.IsModuleInterior && !preview))entry.Device.Stores=CabinStores(obj);
                        }
                    }
                    else
                    if (building != null)
                    {
                        // Full snapshots use the site index. Cell events only scan
                        // changed anchors and must never index a pod for removal.
                        if(cells!=null && !indexOnly && !transferring && !world.IsModuleInterior &&
                            (layers&Structures)!=0 && obj.GetComponent<Telepad>()!=null){
                            CaptureSiteView(world,result,layers,obj,true);
                            continue;
                        }
                        if (!Buildable(building.Def) && !(world.IsModuleInterior && CabinBuildable(building.Def))) continue;
                        if(!indexOnly && ShadowDoor(obj,building,cell))continue;
                        var decon = obj.GetComponent<Deconstructable>();
                        if (decon == null) continue;
                        entry.Kind = "building";
                        entry.Tag = building.Def.PrefabID;
                        entry.Rotation = (int)building.Orientation;
                        var primary = obj.GetComponent<PrimaryElement>();
                        entry.Temp = Heat381.Read(primary);
                        var mats = decon.constructionElements;
                        if(single!=null && (mats==null || mats.Length<=1)){
                            var name=mats==null || mats.Length==0?primary.Element.tag.Name:mats[0].Name;
                            if(name==null)entry.Materials=new string[1];
                            else if(!single.TryGetValue(name,out entry.Materials))single[name]=entry.Materials=new[]{name};
                        }else entry.Materials = mats == null || mats.Length == 0 ? new[]{primary.Element.tag.Name} :
                            mats.Length==1?new[]{mats[0].Name}:mats.Select(m=>m.Name).ToArray();
                        if(!indexOnly){
                            entry.Device=CaptureEquipment(obj,cell,building.Def);
                            if((transferring || (world.IsModuleInterior && !preview)) && entry.Device.Custom==null)entry.Device.Custom=StateFields(obj);
                        }
                        if(!indexOnly && !transferring && !world.IsModuleInterior){
                            entry.Pending=ReadPending(obj,false);
                            if(!PassiveStructure(building.Def))entry.Device.Panel=CapturePanel(obj);
                            int mask=CabinConnections(obj,cell,-1,true);
                            if(mask>=0)entry.Links=mask;
                            var pad=obj.GetComponent<LaunchPad>();
                            if(pad!=null){
                                entry.Parked=ReadParked(pad,world);
                                entry.TowerHeight=Mathf.Clamp(pad.maxTowerHeight,0,128);
                            }
                        }
                        if(obj.GetComponent<SolidConduit>()!=null){
                            var cargo=RailItem(cell);
                            if(cargo!=null){
                                riding.Add(cargo.gameObject);
                                if(!indexOnly)entry.Device.Rail=(world.IsModuleInterior || transferring) && !preview
                                    ?CabinStack(cargo.gameObject):PreviewStack(cargo.gameObject);
                            }
                        }
                    }
                    else
                    {
                        entry.Kind = LifeKind(obj);
                        if((layers&(entry.Kind==null?Goods:LayerOf(entry)))==0)continue;
                        if(entry.Kind=="animal" && obj.HasTag(GameTags.Stored)){
                            var stored=obj.GetComponent<Pickupable>();
                            if(stored!=null && stored.storage!=null && stored.storage.gameObject.GetDef<GravitasCreatureManipulator.Def>()!=null)
                                continue; // carried once in the site's native storage
                        }
                        if (entry.Kind != null)
                        {
                            if(entry.Tag==VineBranchConfig.ID)entry.Vine=VineParentOf(obj);
                            if(indexOnly){
                                var plant=obj.GetComponent<MutantPlant>();
                                if(plant!=null && plant.MutationIDs!=null)entry.Mutations=plant.MutationIDs.ToArray();
                                result.Add(entry);
                                continue;
                            }
                            SampleLifeRow(entry,obj);
                        }
                        else
                        {
                            var pickup = obj.GetComponent<Pickupable>();
                            if (pickup == null || pickup.objectLayerListItem == null ||
                                ((world.IsModuleInterior || transferring) && !preview && obj.HasTag(GameTags.Stored))) continue;
                            // A meteor fragment can briefly be beyond the map while
                            // PosToCell truncates its negative coordinate to cell zero.
                            // Never send an off-grid loose item or move it on the owner.
                            if(!world.IsModuleInterior && !(pos.x>=0 && pos.x<Grid.WidthInCells &&
                                pos.y>=0 && pos.y<Grid.HeightInCells))continue;
                            if((world.IsModuleInterior || transferring) && obj.GetComponent<Equippable>()!=null && obj.GetComponent<Equippable>().isEquipped)continue;
                            var stack = (world.IsModuleInterior || transferring) && !preview?CabinStack(obj):PreviewStack(obj);
                            if (stack == null || (stack.Tag==null && obj.GetComponent<SubstanceChunk>()==null)) continue;
                            if(stack.Tag==null)entry.Tag="@"+(int)stack.Element;
                            entry.Kind="item";
                            if(!indexOnly && !world.IsModuleInterior){
                                try{entry.Pending=ReadPending(obj,true);}
                                catch(Exception ex){if(transferring || !ViewFault(ex))throw;WarnItem(entry.Tag,ex);}
                            }
                            entry.Items=new[]{stack};
                        }
                    }
                    if(world.IsModuleInterior || transferring){
                        if(entry.Kind=="building" && plan==null && !indexOnly){
                            entry.Cabin=CaptureSettings(obj,cell,false);
                            if(!preview)entry.Device.Stores=CabinStores(obj);
                        }
                        if(entry.Kind=="plant" || entry.Kind=="animal")entry.Cabin=CaptureLife(obj);
                    }
                    if(!indexOnly && !transferring && (!world.IsModuleInterior || preview))
                        try{entry.Pose=SampleDisplay(obj,entry.Kind,building,preview);}
                        catch(Exception ex){if(entry.Kind!="item" || !ViewFault(ex))throw;WarnItem(entry.Tag,ex);}
                    if(index!=null)index.Remember(root,entry,building,indexOnly);
                    result.Add(entry);
                    }catch(Exception fault){
                        if(transferring || (world.IsModuleInterior && !preview))throw;
                        ViewWarning("capture W"+world.id,fault);
                    }
                }
                result.RemoveAll(e=>e.Kind=="item" && riding.Contains(e.Local));
                if(!world.IsModuleInterior && (layers&Structures)!=0)CaptureDigs(world,result,cells);
            }

            private static byte[] EncodeScene(WorldContainer world,bool preview=false)
            {
                using (var stream=new MemoryStream())
                {
                    using(var text=new StreamWriter(stream))
                    {
                        new JsonSerializer().Serialize(text,ReadScene(world,preview));
                    }
                    return stream.ToArray();
                }
            }

            private static GameObject Prefab(string name)
            {
                if (string.IsNullOrEmpty(name) || name.Length>160) throw new InvalidDataException("无效的物体类型");
                return Assets.TryGetPrefab(new Tag(name));
            }

            private static readonly Dictionary<string,BuildingDef> buildingDefs=new Dictionary<string,BuildingDef>(StringComparer.Ordinal);
            private static BuildingDef DefFor(string name)
            {
                if(string.IsNullOrEmpty(name))return null;
                BuildingDef def;
                if(!buildingDefs.TryGetValue(name,out def)){
                    def=Assets.BuildingDefs.FirstOrDefault(d=>d.PrefabID==name);
                    if(def!=null)buildingDefs.Add(name,def);
                }
                return def;
            }
            internal static void ClearDefinitions(){viewIds127.Clear();viewDefs127.Clear();viewElements127.Clear();started127.Clear();finished127.Clear();missingViews.Clear();buildingDefs.Clear();supportedDefs.Clear();passiveDefs.Clear();}

            private static bool InWorld(WorldContainer w,int cell)
            {
                return Grid.IsValidCell(cell) && Grid.WorldIdx[cell]==w.id;
            }

            private static List<SceneEntry> DecodeScene(WorldContainer world,BinaryReader reader,int dx=0,int dy=0,bool transferring=false,System.Action<int> countRows=null)
            {
                int size=reader.ReadInt32();
                if(size<2 || size>(transferring?OwnerStream.SceneLimit:world.IsModuleInterior?CabinLimit:SceneLimit) || size>reader.BaseStream.Length-reader.BaseStream.Position)
                    throw new InvalidDataException("星球场景包长度错误");
                List<SceneEntry> result;
                // The handoff already owns an uncompressed planet buffer. Use a bounded
                // read-only slice so the JSON reader cannot consume the following archive.
                var parent=transferring?reader.BaseStream as MemoryStream:null;
                var slice=parent==null?new MemoryStream(reader.ReadBytes(size),false):
                    new MemoryStream(parent.GetBuffer(),checked((int)parent.Position),size,false);
                if(parent!=null)parent.Position+=size;
                using(var stream=slice){
                    if(world.IsModuleInterior || transferring)result=ReadJsonRows(stream);
                    else using(var packed=new BinaryReader(stream)){
                        try{result=ReadRows(packed,world.WorldSize.x*world.WorldSize.y);}
                        catch(Exception ex){
                            if(!ViewFault(ex) || ex is InvalidDataException)throw;
                            throw new InvalidDataException("W"+world.id+" scene decode",ex);
                        }
                    }
                }
                foreach(var unused in ValidateEntries(world,result,dx,dy,transferring,countRows,null)){}
                return result;
            }

            private static IEnumerable<int> ValidateEntries(WorldContainer world,List<SceneEntry> result,int dx,int dy,bool transferring,System.Action<int> countRows,PreviewWork work)
            {
                if(result==null || result.Count>(world.IsModuleInterior?16:1)*world.WorldSize.x*world.WorldSize.y)
                    throw new InvalidDataException("星球场景对象数量错误");
                if(countRows!=null)countRows(result.Count(x=>x!=null && x.Kind=="building"));
                HashSet<SceneEntry> omitted=null;
                foreach(var e in result)
                {
                    if(work!=null && work.Pause())yield return 0;
                    if(e!=null && (dx!=0 || dy!=0)){
                        e.X+=dx;e.Y+=dy;
                        if(e.Cabin!=null && e.Cabin.Planter>=0)e.Cabin.Planter=checked(e.Cabin.Planter+dx+dy*Grid.WidthInCells);
                        e.Cell=checked(e.Cell+dx+dy*Grid.WidthInCells);
                    }
                    if(world.IsModuleInterior && e!=null && InWorld(world,e.Cell) && (e.Kind=="item" || e.Kind=="building")){
                        var xy=Grid.CellToXY(e.Cell);
                        e.X=xy.x+0.5f;e.Y=xy.y+0.5f;
                    }
                    try{
                    if(e==null || !InWorld(world,e.Cell) || !(e.X>=0 && e.X<Grid.WidthInCells && e.Y>=0 && e.Y<Grid.HeightInCells) ||
                        Grid.PosToCell(new Vector3(e.X,e.Y,0))!=e.Cell)
                        throw new InvalidDataException("场景位置越界 W"+world.id+(e==null?"":(" "+e.Tag+" cell="+e.Cell+" xy="+e.X+","+e.Y)));
                    if(!transferring && !world.IsModuleInterior)Preview382(e,world);
                    if(IsViewSite(e)){
                        var source=Prefab(e.Tag);
                        if(!world.IsModuleInterior && !transferring && !Prefab127(source)){
                            SkipView(e.Tag);
                            if(omitted==null)omitted=new HashSet<SceneEntry>();
                            omitted.Add(e);continue;
                        }
                        if(world.IsModuleInterior || transferring || source==null || SiteViewKind(source)!=e.Kind || e.Pose==null)
                            throw new InvalidDataException("Unknown site display");
                        ValidatePose(e.Pose);continue;
                    }
                    if(!world.IsModuleInterior && !transferring && e.Cabin!=null && !IsSite(e))throw new InvalidDataException("非舱内对象");
                    if(!transferring && !world.IsModuleInterior && !VisibleRow(e)){
                        if(omitted==null)omitted=new HashSet<SceneEntry>();
                        omitted.Add(e);continue;
                    }
                    if(e.Vine!=null && (e.Vine.Depth<1 || e.Vine.Depth>VineMotherConfig.MAX_BRANCH_NETWORK_COUNT ||
                        e.Vine.Shape<0 || e.Vine.Shape>(int)VineBranch.Shape.RightEnd ||
                        Math.Abs((long)e.Vine.X)+Math.Abs((long)e.Vine.Y)!=1) && e.Tag==VineBranchConfig.ID)
                        throw new InvalidDataException("藤蔓连接无效");
                    ValidatePending(e);
                    ValidatePose(e.Pose);
                    if(e.Kind=="dig"){
                        ValidateDig(world,e);
                        continue;
                    }
                    if(e.Dig!=null)throw new InvalidDataException("工单对象类型不符");
                    if((e.Links.HasValue || e.Parked!=null || e.TowerHeight.HasValue) &&
                       (e.Kind!="building" || world.IsModuleInterior || transferring || e.Links<0 || e.Links>15))
                        throw new InvalidDataException("订阅建筑附加数据无效");
                    if(e.Kind=="building")
                    {
                        var def=DefFor(e.Tag);
                        if(e.TowerHeight.HasValue && (e.TowerHeight<0 || e.TowerHeight>128 ||
                            def==null || def.BuildingComplete==null || def.BuildingComplete.GetComponent<LaunchPad>()==null))
                            throw new InvalidDataException("订阅发射塔信息无效");
                        if(e.Parked!=null)CheckParked(e,def,world);
                        if(IsSite(e))ValidateSite(e,def);
                        if(!transferring && !world.IsModuleInterior && !IsSite(e) && e.Tag==NuclearReactorConfig.ID && (e.Device==null || e.Device.Reaction==null))
                            throw new InvalidDataException("缺少反应堆阶段，停止覆盖");
                        if((!Buildable(def) && !(world.IsModuleInterior && CabinBuildable(def))) || e.Materials==null || e.Materials.Length==0 || e.Materials.Length>16 ||
                            !Enum.IsDefined(typeof(Orientation),(Orientation)e.Rotation) ||
                            e.Materials.Any(m=>string.IsNullOrEmpty(m) || m.Length>160 || Assets.TryGetPrefab(new Tag(m))==null))
                            throw new InvalidDataException("无效的建筑或建材 "+e.Tag);
                        def.RunOnArea(e.Cell,(Orientation)e.Rotation,c=>{
                            if(!InWorld(world,c))throw new InvalidDataException("建筑跨越星球边界");
                        });
                        var d=e.Device;
                        if(d==null || d.Stores==null || d.Stores.Length>64 || !(d.Progress>=-1 && d.Progress<1e9f))
                            throw new InvalidDataException("机器状态错误");
                        if(d.Custom!=null)StateFields(IsSite(e)?def.BuildingUnderConstruction:def.BuildingComplete,d.Custom);
                        CheckBuildingState(e.Tag,d);
                        foreach(var group in d.Stores){
                            if(group==null)throw new InvalidDataException("缺少库存");
                            foreach(var item in group)ValidateCargoStack(item,(item!=null && item.Extra!=null && (item.Extra.Custom!=null || item.Extra.Bank!=null)) || world.IsModuleInterior || transferring);
                        }
                        if(d.Rail!=null)ValidateCargoStack(d.Rail,(d.Rail!=null && d.Rail.Extra!=null && (d.Rail.Extra.Custom!=null || d.Rail.Extra.Bank!=null)) || world.IsModuleInterior || transferring);
                        if(d.Pipe!=null){ValidateStack(d.Pipe);if(d.Pipe.Tag!=null)throw new InvalidDataException("管道内容错误");}
                    }
                    else if(e.Kind=="item")
                    {
                        if(e.Items==null || e.Items.Length!=1 || e.Items[0]==null || (e.Items[0].Tag??("@"+(int)e.Items[0].Element))!=e.Tag)
                            throw new InvalidDataException("无效散落物");
                    }
                    else if((e.Kind!="animal" && e.Kind!="plant") || LifeKind(Prefab(e.Tag))!=e.Kind ||
                        !(e.Value>=-1 && e.Value<1e9f) || e.Items!=null)
                        throw new InvalidDataException("无效生物 "+e.Tag);
                    if(e.Items!=null)foreach(var stack in e.Items)ValidateCargoStack(stack,(stack!=null && stack.Extra!=null && (stack.Extra.Custom!=null || stack.Extra.Bank!=null)) || world.IsModuleInterior || transferring);
                    // Crafted items may inherit their material from recipe ingredients.
                    if(e.Life!=null && (e.Life.Length!=12 || e.Life.Any(v=>v.HasValue && !(Math.Abs(v.Value)<1e12f))))
                        throw new InvalidDataException("生物数值错误");
                    if(e.EggWeights!=null && (e.EggWeights.Count>128 || e.EggWeights.Values.Any(v=>!(v>=0 && v<=100))))
                        throw new InvalidDataException("繁殖权重错误");
                    if(e.Mutations!=null && (e.Mutations.Length>16 || e.Mutations.Any(id=>!Db.Get().PlantMutations.resources.Any(m=>m.Id==id))))
                        throw new InvalidDataException("植物突变错误");
                    }catch(Exception bad){
                        if(transferring || world.IsModuleInterior || !ViewFault(bad))throw;
                        if(e!=null && e.Kind=="item")WarnItem(e.Tag+" W"+world.id,bad);
                        else if(e!=null && IsLine135(e))ViewWarning("network W"+world.id,bad);
                        else ViewWarning("decode W"+world.id+" "+(e==null?"null":e.Tag),bad);
                        if(omitted==null)omitted=new HashSet<SceneEntry>();
                        omitted.Add(e);
                    }
                }
                if(omitted!=null)result.RemoveAll(omitted.Contains);
            }

            // Do not allocate a concatenated string for every object on both sides of the lookup.
            private struct SceneKey : IEquatable<SceneKey>
            {
                internal int Cell;
                internal string Kind,Tag;
                public bool Equals(SceneKey other){return Cell==other.Cell && Kind==other.Kind && Tag==other.Tag;}
                public override bool Equals(object other){return other is SceneKey && Equals((SceneKey)other);}
                public override int GetHashCode(){return unchecked(Cell*397 ^ Tag.GetHashCode());}
            }
            private static SceneKey Key(SceneEntry e)
            {
                return new SceneKey{Kind=e.Kind,Tag=e.Tag,Cell=e.Kind=="animal"?0:e.Cell};
            }

            private static bool Compatible(SceneEntry a,SceneEntry b)
            {
                if(a.Vine!=null && (b.Vine==null || b.Vine.X!=a.Vine.X || b.Vine.Y!=a.Vine.Y ||
                    a.Vine.Depth!=b.Vine.Depth || a.Vine.Left!=b.Vine.Left))return false;
                if(IsSite(a) || IsSite(b))return IsSite(a) && IsSite(b) && SameSite(a,b);
                if(a.Kind=="plant")return (a.Mutations??new string[0]).SequenceEqual(b.Mutations??new string[0]);
                return a.Kind!="building" || (a.Rotation==b.Rotation && (a.Materials.Length==1 && b.Materials.Length==1?a.Materials[0]==b.Materials[0]:a.Materials.SequenceEqual(b.Materials)));
            }

            private int stagedLayers=Everything;
            private void StageScene(List<SceneEntry> rows){StageLayers(rows,Everything);}
            private void StageLayers(List<SceneEntry> rows,int layers,HashSet<int> cells=null)
            {
                foreach(int unused in PrepareLayers(rows,layers,cells,null,cells!=null && !ReplicaActive115 && move==null && !destination.IsModuleInterior)){}
            }
            private IEnumerable<int> PrepareLayers(List<SceneEntry> rows,int layers,HashSet<int> cells,PreviewWork work,bool readOnlyObjects)
            {
                if(staged!=null)throw new InvalidOperationException("上次星球更新仍未完成");
                if(!animalsByWorld.TryGetValue(destination.id,out animals))
                    animalsByWorld.Add(destination.id,animals=new Dictionary<int,GameObject>());
                if(readOnlyObjects){
                    StoreObjects136(destination.id,rows,layers,cells);
                    stagedLayers=0;patching=cells!=null;slicedPreview=work!=null;
                    staged=new List<SceneEntry>();stage=1;stageCursor=0;createdPreview=false;
                    stageAt=Time.realtimeSinceStartup;
                    yield break;
                }
                stagedLayers=layers;
                bool removing=false;
                patching=cells!=null;
                // Never keep a live SaveManager list enumerator across frames.
                if(work!=null && captureIndex==null)captureIndex=new CaptureIndex(SaveLoader.Instance.saveManager);
                var existing=new List<SceneEntry>(rows.Count);
                foreach(int pause in ScanLayers(destination,false,true,patching?null:captureIndex,false,layers,cells,existing,work))yield return pause;
                bool reuse=work!=null && existing.Count<=8192;
                var old=reuse && spareIndex!=null?spareIndex:new Dictionary<SceneKey,MatchBucket>(existing.Count);
                var retained=reuse && spareIds!=null?spareIds:new HashSet<int>();
                if(reuse){spareIndex=null;spareIds=null;}
                foreach(var candidate in existing){
                    if(work!=null && work.Pause())yield return 0;
                    if(candidate.Local==null || (LayerOf(candidate)&layers)==0)continue;
                    var key=Key(candidate);
                    MatchBucket bucket;
                    if(!old.TryGetValue(key,out bucket))bucket.First=candidate;
                    else{
                        if(bucket.Extra==null)bucket.Extra=new List<SceneEntry>();
                        bucket.Extra.Add(candidate);
                    }
                    old[key]=bucket;
                }

                if(rows.Any(x=>x.Tag==VineBranchConfig.ID)){
                    var plants=rows.Where(x=>x.Kind=="plant").ToLookup(x=>x.Cell);
                    rows=rows.OrderBy(x=>x.Vine==null?0:x.Vine.Depth).ToList();
                    foreach(var branch in rows.Where(x=>x.Tag==VineBranchConfig.ID && x.Vine!=null)){
                        var link=branch.Vine;
                        if(link.Depth<1 || link.Depth>VineMotherConfig.MAX_BRANCH_NETWORK_COUNT ||
                            link.Shape<0 || link.Shape>(int)VineBranch.Shape.RightEnd ||
                            Math.Abs((long)link.X)+Math.Abs((long)link.Y)!=1)throw new InvalidDataException("藤蔓连接无效");
                        int root=Grid.OffsetCell(branch.Cell,link.X,link.Y);
                        branch.VineParent=plants[root].FirstOrDefault(x=>link.Depth==1?x.Tag==VineMotherConfig.ID:
                            x.Tag==VineBranchConfig.ID && x.Vine!=null && x.Vine.Depth==link.Depth-1);
                    }
                }
                foreach(var entry in rows.Where(r=>r.Kind=="animal")){
                    GameObject known;
                    if(animals.TryGetValue(entry.AnimalId,out known) && known!=null &&
                        InWorld(destination,Grid.PosToCell(known)) && known.GetComponent<KPrefabID>().PrefabTag.Name==entry.Tag &&
                        retained.Add(known.GetInstanceID()))entry.Local=known;
                }
                if((layers&Animals)!=0)animals.Clear();
                foreach(var entry in rows)
                {
                    if(work!=null && work.Pause())yield return 0;
                    if(entry.Local!=null)continue;
                    SceneEntry best=null;
                    float nearest=float.MaxValue;
                    // Removing even the unregistered twin clears HasDoor and
                    // the automation endpoint in Door/LogicPorts.OnCleanUp.
                    // Let both finish cleanup, then use the normal stage-1
                    // Build path once, before stage 2 applies permissions.
                    MatchBucket candidates;
                    if(!old.TryGetValue(Key(entry),out candidates))continue;
                    if(entry.Kind=="plant" && move!=null && move.Importing && candidates.First.Local!=null && IsPreviewCrop(candidates.First.Local))continue;
                    if(entry.Kind=="building" && !IsSite(entry) && candidates.Count>1 &&
                        candidates.TwinDoors())continue;
                    for(int i=0;i<candidates.Count;i++){
                        var candidate=candidates.At(i);
                        if(candidate.Local==null || retained.Contains(candidate.Local.GetInstanceID()) || !Compatible(entry,candidate))continue;
                        float dist=(entry.X-candidate.X)*(entry.X-candidate.X)+(entry.Y-candidate.Y)*(entry.Y-candidate.Y);
                        if(dist<nearest){nearest=dist;best=candidate;}
                    }
                    if(best==null)continue;
                    entry.Local=best.Local;
                    retained.Add(entry.Local.GetInstanceID());
                }
                foreach(var group in old.Values)
                for(int b=0;b<group.Count;b++){
                    var entry=group.At(b);
                    if(work!=null && work.Pause())yield return 0;
                    if(entry.Local==null || retained.Contains(entry.Local.GetInstanceID()))continue;
                    if(work!=null && !InWorld(destination,Grid.PosToCell(entry.Local)))continue;
                    bool preview=!destination.IsModuleInterior && (move==null || !move.Importing);
                    if(entry.Kind=="building" && entry.Local.GetComponent<SolidConduit>()!=null){
                        try{ApplyRail(entry.Cell,null);}
                        catch(Exception ex){if(!preview || !ViewFault(ex))throw;WarnItem(entry.Tag+" rail",ex);}
                    }
                    if(entry.Kind=="building")foreach(var store in entry.Local.GetComponents<Storage>())
                        foreach(var item in Stored(store).ToList()){
                            try{store.ConsumeIgnoringDisease(item);}
                            catch(Exception ex){if(!preview || !ViewFault(ex))throw;WarnItem(entry.Tag+" inventory",ex);}
                        }
                    removing=true;
                    try{Util.KDestroyGameObject(entry.Local);}
                    catch(Exception ex){if(!preview || entry.Kind!="item" || !ViewFault(ex))throw;WarnItem(entry.Tag,ex);}
                }
                if(reuse && retained.Count<=8192){
                    old.Clear();retained.Clear();spareIndex=old;spareIds=retained;
                }
                staged=rows;
                stage=1;stageCursor=0;
                slicedPreview=work!=null;createdPreview=false;
                stageAt=Time.realtimeSinceStartup+(patching?(removing?.035f:0):slicedPreview && !removing?0:.25f);
            }

            private static GameObject SpawnItem(int cell,StackView stack)
            {
                NormalizeStack(stack);
                var pos=Grid.CellToPosCCC(cell,Grid.SceneLayer.Ore);
                if(stack.Tag==null){
                    if(ElementLoader.FindElementByHash(stack.Element).IsGas)
                        return GasSourceManager.Instance.CreateChunk(stack.Element,stack.Mass,stack.Temp,stack.Disease,stack.Count,pos).gameObject;
                    return LiquidSourceManager.Instance.CreateChunk(stack.Element,stack.Mass,stack.Temp,stack.Disease,stack.Count,pos).gameObject;
                }
                if(stack.Extra!=null)return SpawnSpecial(cell,stack);
                var prefab=Prefab(stack.Tag);
                var p=prefab.GetComponent<PrimaryElement>();
                if(p.Element.tag==new Tag(stack.Tag))
                    return p.Element.substance.SpawnResource(pos,stack.Mass,stack.Temp,255,0,true);
                var obj=Util.KInstantiate(prefab,pos);
                var primary=obj.GetComponent<PrimaryElement>();
                if(primary.ElementID!=stack.Element)primary.SetElement(stack.Element,false);
                primary.Mass=stack.Mass;
                primary.Temperature=stack.Temp;
                obj.SetActive(true);
                return obj;
            }

            private sealed class Equipment
            {
                [JsonIgnore] internal bool SkipInventory;
                public Extension Custom;
                internal Equipment WithoutStock(){var copy=(Equipment)MemberwiseClone();copy.Stores=NoStores;return copy;}
                public StackView[][] Stores;
                public StackView Pipe, Rail;
                public int[] Signals;
                public string Station,StationName;
                public int? HP;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public MachineState Machine;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public bool? Broken;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public ReactorView Reaction;
                [JsonProperty(NullValueHandling=NullValueHandling.Ignore)] public PanelView Panel;
                public bool? Enabled;
                public Dictionary<string,int> Orders;
                [JsonIgnore] public bool SkipProgress,SkipPipe,SkipRail;
                public float Progress;
                public float? Charge, Threshold, Flow;
                public bool Above;
                public bool? SwitchOn;
            }

            private static Pickupable RailItem(int cell)
            {
                var flow=SolidConduit.GetFlowManager();
                if(!flow.HasConduit(cell))return null;
                var h=flow.GetContents(cell).pickupableHandle;
                return h.IsValid()?flow.GetPickupable(h):null;
            }

            private static void ApplyRail(int cell,StackView stack)
            {
                var flow=SolidConduit.GetFlowManager();
                var old=RailItem(cell);
                if(old!=null){
                    var view=PreviewStack(old.gameObject);
                    if(view==null)return;
                    if(stack!=null && stack.Tag==view.Tag && stack.Element==view.Element){
                        old.GetComponent<PrimaryElement>().Mass=stack.Mass;
                        RestoreStack(old.gameObject,stack);
                        return;
                    }
                    var removed=flow.RemovePickupable(cell);
                    if(removed!=null)Util.KDestroyGameObject(removed.gameObject);
                }
                if(stack==null || !flow.HasConduit(cell))return;
                var item=SpawnItem(cell,stack);
                RestoreStack(item,stack);
                flow.AddPickupable(cell,item.GetComponent<Pickupable>());
            }

            private static readonly Dictionary<BuildingDef,bool> passiveDefs=new Dictionary<BuildingDef,bool>();
            private static bool PassiveStructure(BuildingDef def)
            {
                // Only use the shortcut on vanilla pipe, wire, ladder and tile prefabs.
                // Always sample per-instance ports, damage, enabled state and pipe contents.
                if(def==null)return false;
                bool passive;
                if(passiveDefs.TryGetValue(def,out passive))return passive;
                var p=def.BuildingComplete;
                var id=def.PrefabID;
                passive=(id==LiquidConduitConfig.ID || id==GasConduitConfig.ID || id==LogicWireConfig.ID ||
                         id==TileConfig.ID || id==LadderConfig.ID) &&
                    p.GetComponent<Storage>()==null && p.GetComponent<LogicBroadcaster>()==null &&
                    p.GetComponent<Battery>()==null && p.GetComponent<IThresholdSwitch>()==null &&
                    p.GetComponent<ValveBase>()==null && p.GetComponent<LogicSwitch>()==null &&
                    p.GetComponent<ComplexFabricator>()==null;
                passiveDefs.Add(def,passive);
                return passive;
            }
            private static void CaptureDevice(GameObject obj,Equipment data)
            {
                var sender=obj.GetComponent<LogicBroadcaster>();
                if(sender!=null && !obj.GetMyWorld().IsModuleInterior){
                    data.Station=StationId(sender);
                    data.StationName=obj.GetComponent<UserNameable>().savedName;
                }
                var battery=obj.GetComponent<Battery>();
                if(battery!=null)data.Charge=battery.JoulesAvailable;
                var sensor=obj.GetComponent<IThresholdSwitch>();
                if(sensor!=null){data.Threshold=sensor.Threshold;data.Above=sensor.ActivateAboveThreshold;}
                var valve=obj.GetComponent<ValveBase>();
                if(valve!=null)data.Flow=valve.CurrentFlow;
                var toggle=obj.GetComponent<LogicSwitch>();
                if(toggle!=null)data.SwitchOn=toggle.IsSwitchedOn;
                var stores=obj.GetComponents<Storage>();
                data.Stores=stores.Length==0?NoStores:stores.Select(s=>s.items.Select(PreviewStack).Where(x=>x!=null).ToArray()).ToArray();
                var machine=obj.GetComponent<ComplexFabricator>();
                if(machine!=null){
                    data.Orders=machine.GetRecipes().ToDictionary(r=>r.id,r=>machine.GetRecipeQueueCount(r));
                    data.Progress=machine.OrderProgress;
                }
            }
            private static Equipment CaptureEquipment(GameObject obj,int cell,BuildingDef def=null)
            {
                var data=new Equipment{Custom=PreviewFields(obj)};
                if(PassiveStructure(def) && obj.GetComponent<Storage>()==null)data.Stores=NoStores;
                else{
                    CaptureDevice(obj,data);
                    if(def!=null)data.Machine=CaptureMachine(obj);
                }
                var hp=obj.GetComponent<BuildingHP>();
                CaptureHealth(data,hp);
                var reactor=obj.GetComponent<Reactor>();
                if(reactor!=null)data.Reaction=CaptureReactor(reactor);
                var button=obj.GetComponent<BuildingEnabledButton>();
                if(button!=null)data.Enabled=button.IsEnabled;
                var ports=obj.GetComponent<LogicPorts>();
                if(ports!=null && ports.outputPortInfo!=null)
                    data.Signals=ports.outputPortInfo.Select(p=>ports.GetOutputValue(p.id)).ToArray();
                var pipe=obj.GetComponent<Conduit>();
                if(pipe!=null && pipe.GetFlowManager().HasConduit(cell)){
                    var c=pipe.GetFlowManager().GetContents(cell);
                    if(c.mass>0)data.Pipe=new StackView{Element=c.element,Mass=c.mass,Temp=Heat381.Matter(c.temperature,c.element,c.mass),
                        Disease=c.diseaseIdx,Count=c.diseaseCount};
                }
                return data;
            }

            private static void ApplyEquipment(SceneEntry row){ApplyEquipmentView(row,true,false);}
            private static void ApplyEquipmentView(SceneEntry row,bool inventory,bool readOnly)
            {
                var obj=row.Local;
                var data=row.Device;
                if(data.SkipInventory)inventory=false;
                if(data.Custom!=null)StateFields(obj,data.Custom,true);
                if(data.Station!=null && !obj.GetMyWorld().IsModuleInterior){
                    Guid station;
                    if(obj.GetComponent<LogicBroadcaster>()==null || !Guid.TryParseExact(data.Station,"N",out station) ||
                        station==Guid.Empty || (data.StationName!=null && data.StationName.Length>256))
                        throw new InvalidDataException("星际信号发射器标识无效");
                    obj.GetComponent<RadioEndpoint>().Station=data.Station;
                    var name=obj.GetComponent<UserNameable>();
                    if(!string.IsNullOrEmpty(data.StationName) && name.savedName!=data.StationName)name.SetName(data.StationName);
                }
                // Missing optional fields never require a component lookup. Keep the live
                // checks for health, rails and empty pipes (an empty update clears them).
                if(readOnly && inventory && data.Stores!=null && data.Stores.Length==0 && obj.GetComponent<Storage>()==null)inventory=false;
                var stores=inventory?obj.GetComponents<Storage>():null;
                var battery=data.Charge.HasValue?obj.GetComponent<Battery>():null;
                if(battery!=null && data.Charge>=0 && data.Charge<=battery.Capacity){
                    float delta=data.Charge.Value-battery.JoulesAvailable;
                    if(delta>0)battery.AddEnergy(delta);
                    else if(delta<0)battery.ConsumeEnergy(-delta,false);
                }
                var sensor=data.Threshold.HasValue?obj.GetComponent<IThresholdSwitch>():null;
                if(sensor!=null && data.Threshold>=sensor.RangeMin && data.Threshold<=sensor.RangeMax){
                    if(sensor.Threshold!=data.Threshold.Value)sensor.Threshold=data.Threshold.Value;
                    if(sensor.ActivateAboveThreshold!=data.Above)sensor.ActivateAboveThreshold=data.Above;
                }
                var valve=data.Flow.HasValue?obj.GetComponent<ValveBase>():null;
                if(valve!=null && data.Flow>=0 && data.Flow<=valve.MaxFlow)valve.CurrentFlow=data.Flow.Value;
                var toggle=data.SwitchOn.HasValue?obj.GetComponent<LogicSwitch>():null;
                if(toggle!=null && data.SwitchOn.HasValue && toggle.IsSwitchedOn!=data.SwitchOn.Value)toggle.ToggledByPlayer();
                if(inventory && stores.Length!=data.Stores.Length)throw new InvalidDataException("库存组件不匹配 "+row.Tag);
                var hp=obj.GetComponent<BuildingHP>();
                if(readOnly && hp!=null && (data.HP>hp.MaxHitPoints || (hp.destroyOnDamaged && (data.HP==0 || data.Broken==true))))Repair382("health range");
                else RestoreHealth(data,hp);
                var button=obj.GetComponent<BuildingEnabledButton>();
                if(button!=null && data.Enabled.HasValue && button.IsEnabled!=data.Enabled.Value)button.IsEnabled=data.Enabled.Value;
                var machine=data.Orders!=null?obj.GetComponent<ComplexFabricator>():null;
                if(machine!=null){
                    foreach(var recipe in machine.GetRecipes()){
                        int n;
                        if(data.Orders.TryGetValue(recipe.id,out n) && n>=-1 && n<=100000 && n!=machine.GetRecipeQueueCount(recipe))
                            machine.SetRecipeQueueCount(recipe,n);
                    }
                    if(!data.SkipProgress)machine.OrderProgress=data.Progress;
                }
                for(int i=0;inventory && i<stores.Length;i++){
                    if(row.Cabin!=null)FillCabinStore(stores[i],row.Cell,data.Stores[i]);
                    else FillBin(row,stores[i],data.Stores[i],readOnly);
                }
                if(obj.GetComponent<SolidConduit>()!=null){
                    try{if(!data.SkipRail)ApplyRail(row.Cell,data.Rail);}
                    catch(Exception ex){if(!readOnly || !ViewFault(ex))throw;WarnItem(row.Tag+" rail",ex);}
                }
                if(data.Reaction!=null)RestoreReactor(obj,data.Reaction);
                if(data.Machine!=null)RestoreMachine(obj,data.Machine,row.Cabin!=null);
                var pipe=obj.GetComponent<Conduit>();
                if(pipe!=null && !data.SkipPipe){
                    var c=data.Pipe;
                    if(c!=null && ElementLoader.FindElementByHash(c.Element).IsGas!=(pipe.type==ConduitType.Gas)){
                        if(readOnly){Repair382("pipe phase");return;}
                        throw new InvalidDataException("管道相态错误");
                    }
                    var flow=pipe.GetFlowManager();
                    var current=flow.GetContents(row.Cell);
                    if(c!=null && c.KeepGerms && current.element==c.Element && current.mass>0 && Germs382(current.diseaseIdx,current.diseaseCount)){
                        c.Disease=current.diseaseIdx;c.Count=current.diseaseCount;
                    }
                    if(c!=null && c.RecoveredHeat && current.element==c.Element && current.mass>0 && Heat381.Valid(current.temperature))c.Temp=current.temperature;
                    if(c==null?current.mass>0:current.element!=c.Element || current.mass!=c.Mass ||
                        current.temperature!=c.Temp || current.diseaseIdx!=c.Disease || current.diseaseCount!=c.Count)
                        flow.SetContents(row.Cell,c==null?ConduitFlow.ConduitContents.Empty:
                            new ConduitFlow.ConduitContents(c.Element,c.Mass,c.Temp,c.Disease,c.Count));
                }
                var ports=data.Signals!=null?obj.GetComponent<LogicPorts>():null;
                if(ports!=null && data.Signals!=null && ports.outputPortInfo!=null && ports.outputPortInfo.Length==data.Signals.Length)
                    for(int i=0;i<data.Signals.Length;i++)
                        if(ports.GetOutputValue(ports.outputPortInfo[i].id)!=data.Signals[i])
                            ports.SendSignal(ports.outputPortInfo[i].id,data.Signals[i]);
            }

            private static void CheckMaterial(GameObject prefab,StackView s){
                var p=prefab==null?null:prefab.GetComponent<PrimaryElement>();
                var element=ElementLoader.FindElementByHash(s.Element);
                if(p==null || p.Element==null || element==null || (p.ElementID!=s.Element &&
                    (!element.IsSolid || !p.Element.IsSolid || p.Element.tag==prefab.GetComponent<KPrefabID>().PrefabTag || prefab.GetComponent<SpaceArtifact>()!=null)))
                    throw new InvalidDataException("物品与材质不匹配 "+(s.Tag??(s.Extra==null?"?":s.Extra.Tag))+" "+s.Element);
            }
            private static void NormalizeStack(StackView s){
                if(s==null || Heat381.Valid(s.Temp))return;
                s.RecoveredHeat=true;
                s.Temp=Heat381.Resolve(s.Temp,ElementLoader.FindElementByHash(s.Element),"stack "+s.Element);
            }
            private static void ValidateStack(StackView s)
            {
                NormalizeStack(s);
                if(s!=null)CleanGerms382(ref s.Disease,ref s.Count);
                if(s==null || !(s.Mass>0 && s.Mass<=1e7f && s.Rot>=-1 && s.Rot<1e10f) ||
                    s.Count<0 || (s.Disease!=255 && s.Disease>=Db.Get().Diseases.resources.Count))
                    throw new InvalidDataException("物品状态错误");
                var element=ElementLoader.FindElementByHash(s.Element);
                if(element==null || (s.Tag==null ? !(element.IsGas || element.IsLiquid) : !IsItem(Prefab(s.Tag))))
                    throw new InvalidDataException("无效物质 "+s.Tag);
                if(s.Tag!=null)CheckMaterial(Prefab(s.Tag),s);
            }

            private static void RestoreStack(GameObject obj,StackView s,bool fresh=false)
            {
                if(s.Extra!=null && s.Extra.Custom!=null){
                    StateFields(obj,s.Extra.Custom,true);
                    if(!fresh && s.Extra.Bins!=null){
                        var current=CaptureSpecial(obj,false,new HashSet<int>{obj.GetInstanceID()},0);
                        if(JsonConvert.SerializeObject(current.Bins,ItemFormat)!=JsonConvert.SerializeObject(s.Extra.Bins,ItemFormat))
                            RestorePockets(obj,s.Extra,Grid.PosToCell(obj));
                    }
                }
                var p=obj.GetComponent<PrimaryElement>();
                if(p.ElementID!=s.Element){
                    p.SetElement(s.Element,false);p.Mass=s.Mass;
                }
                if(!fresh && s.Extra!=null && s.Extra.Bank!=null)WriteBank(obj,s.Extra.Bank);
                if(!fresh && s.RecoveredHeat && Heat381.Valid(p.Temperature))s.Temp=p.Temperature;
                p.Temperature=Heat381.Restore(s.Temp,p,"inventory");
                if(!s.KeepGerms && (p.DiseaseIdx!=s.Disease || p.DiseaseCount!=s.Count)){
                    if(p.DiseaseCount>0)p.ModifyDiseaseCount(-p.DiseaseCount,"Galaxy");
                    if(s.Count>0 && s.Disease!=255)p.AddDisease(s.Disease,s.Count,"Galaxy");
                }
                var rot=obj.GetSMI<Rottable.Instance>();
                if(rot!=null && s.Rot>=0)rot.RotValue=s.Rot;
                if(s.Incubation>=0 && s.Incubation<=1e7f){
                    var incubation=Db.Get().Amounts.Incubation.Lookup(obj);
                    if(incubation!=null)incubation.SetValue(s.Incubation);
                }
            }

            private static IEnumerable<GameObject> Stored(Storage store)
            {
                return store.items.Where(o=>o!=null && PreviewStack(o)!=null);
            }

            private static void FillBin(SceneEntry entry,Storage store,StackView[] stacks,bool readOnly)
            {
                var filter=entry.Local.GetComponent<TreeFilterable>();
                var items=Stored(store).ToList();
                var missing=new List<StackView>();
                foreach(var stack in stacks)
                {
                    try{
                    if(filter!=null && stack.Tag!=null && !filter.ContainsTag(new Tag(stack.Tag)))
                        filter.AddTagToFilter(new Tag(stack.Tag));
                    var found=items.FirstOrDefault(o=>o.GetComponent<PrimaryElement>().ElementID==stack.Element &&
                        (stack.Tag==null || o.GetComponent<KPrefabID>().PrefabTag.Name==stack.Tag) &&
                        o.GetComponent<PrimaryElement>().Mass==stack.Mass);
                    if(found!=null){
                        items.Remove(found);
                        RestoreStack(found,stack);
                    }else missing.Add(stack);
                    }catch(Exception ex){if(!readOnly || !ViewFault(ex))throw;WarnItem(entry.Tag+" inventory",ex);}
                }
                foreach(var item in items)try{store.ConsumeIgnoringDisease(item);}
                catch(Exception ex){if(!readOnly || !ViewFault(ex))throw;WarnItem(entry.Tag+" old inventory",ex);}
                foreach(var s in missing){
                    try{
                    if(s.Tag!=null){
                        var item=SpawnItem(entry.Cell,s);
                        RestoreStack(item,s);
                        store.Store(item,true);
                    }else if(ElementLoader.FindElementByHash(s.Element).IsGas)
                        store.AddGasChunk(s.Element,s.Mass,s.Temp,s.Disease,s.Count,false,false);
                    else store.AddLiquid(s.Element,s.Mass,s.Temp,s.Disease,s.Count,false,false);
                    }catch(Exception ex){if(!readOnly || !ViewFault(ex))throw;WarnItem(entry.Tag+" incoming inventory",ex);}
                }
            }

            private static void SampleLifeRow(SceneEntry entry,GameObject obj){
                entry.Value=-1;entry.Mutations=null;entry.EggWeights=null;
                var amount = (entry.Kind=="animal" ? Db.Get().Amounts.Age : Db.Get().Amounts.Maturity).Lookup(obj);
                if (amount != null) entry.Value = amount.value;
                entry.Life=LifeValues(obj,null);
                if(entry.Kind=="plant"){
                    entry.Crop=null;
                    try{
                        var g=obj.GetComponent<Growing>();
                        if(g!=null){
                            var c=new CropSample{Percent=Mathf.Clamp(Mathf.RoundToInt(100*g.PercentGrown()),0,100),Active=g.IsGrowing(),Ripe=g.IsGrown(),Wild=g.IsWildPlanted()};
                            var wilt=obj.GetComponent<WiltCondition>();
                            if(wilt!=null && (c.Wilt=wilt.IsWilting())){
                                var causes=new List<WiltCondition.Condition>();wilt.CurrentWiltSources(causes);
                                foreach(var cause in causes)c.Issues|=1<<(int)cause;
                            }
                            var monitor=obj.GetComponent<ReceptacleMonitor>();
                            if(!c.Wild && monitor!=null && monitor.GetReceptacle()!=null)c.Plot=Grid.PosToCell(monitor.GetReceptacle());
                            entry.Crop=c;
                        }
                    }catch(Exception ex){Debug.LogWarning("[GT] crop "+entry.Tag+" "+ex.Message);}
                }
                if(entry.Kind=="animal"){
                    entry.AnimalId=obj.GetInstanceID();
                    var fertility=obj.GetSMI<FertilityMonitor.Instance>();
                    if(fertility!=null && fertility.breedingChances!=null){
                        entry.EggWeights=new Dictionary<string,float>();
                        foreach(var chance in fertility.breedingChances)entry.EggWeights[chance.egg.Name]=chance.weight;
                    }
                }
                var mutant=obj.GetComponent<MutantPlant>();
                if(mutant!=null && mutant.MutationIDs!=null)entry.Mutations=mutant.MutationIDs.ToArray();
            }
            private static float?[] LifeValues(GameObject obj,float?[] values)
            {
                var a=Db.Get().Amounts;
                var amounts=new[]{a.HitPoints,a.Calories,a.Wildness,a.Fertility,a.ScaleGrowth,a.MilkProduction,
                    a.Fertilization,a.Irrigation,a.Maturity2,a.Viability,a.Incubation,a.ElementGrowth};
                var result=new float?[amounts.Length];
                for(int i=0;i<amounts.Length;i++){
                    var amount=amounts[i].Lookup(obj);
                    if(amount==null)continue;
                    if(values!=null && values[i].HasValue)amount.SetValue(values[i].Value);
                    result[i]=amount.value;
                }
                return result;
            }

            private static void RestoreLifeValues(SceneEntry e,GameObject obj)
            {
                if(e.Life!=null && (e.Kind=="animal" || e.Kind=="plant"))LifeValues(obj,e.Life);
                if(e.Kind=="animal"){

                    var fertility=obj.GetSMI<FertilityMonitor.Instance>();
                    if(fertility!=null && fertility.breedingChances!=null && e.EggWeights!=null)
                        foreach(var chance in fertility.breedingChances){
                            float value;
                            if(e.EggWeights.TryGetValue(chance.egg.Name,out value))chance.weight=value;
                        }
                }
                if((e.Kind=="animal" || e.Kind=="plant") && e.Value>=0)
                {
                    var amount=(e.Kind=="animal"?Db.Get().Amounts.Age:Db.Get().Amounts.Maturity).Lookup(obj);
                    if(amount!=null)amount.SetValue(e.Value);
                }
            }

            private void TickScene()
            {
                if(staged==null || Time.realtimeSinceStartup<stageAt)return;
                bool previous=restoringScene;
                try{restoringScene=true;ApplySceneRows();}
                finally{restoringScene=previous;}
            }
            private void ApplySceneRows()
            {
                if(staged==null || Time.realtimeSinceStartup<stageAt)return;
                if(!binding.IsCrewless(destination.id) ||
                    (Components.LiveMinionIdentities.GetWorldItems(destination.id).Count!=0 && !(move!=null && move.Importing)))
                    throw new InvalidOperationException("订阅场景归属改变");
                long deadline=slicedPreview?PreviewDeadline():System.Diagnostics.Stopwatch.GetTimestamp()+System.Diagnostics.Stopwatch.Frequency/125;
                int start=stageCursor;
                // Bound native allocations as well as elapsed time. Reconciled objects
                // already in the read-only scene don't consume the creation budget.
                int creates123=slicedPreview && stage==1 && !ReplicaActive115 && !destination.IsModuleInterior &&
                    (move==null || !move.Importing)?(FourSession.LowMemory123()?40:80):int.MaxValue;
                while(stageCursor<staged.Count)
                {
                    if(stageCursor>start && (stageCursor-start)%8==0 && System.Diagnostics.Stopwatch.GetTimestamp()>=deadline)return;
                    if(creates123==0)return;
                    var e=staged[stageCursor++];
                    var obj=e.Local;
                    try{
                    if(stage==1)
                    {
                        if(obj!=null && !InWorld(destination,Grid.PosToCell(obj)))throw new InvalidDataException("目标已离开订阅星球");
                        if(e.Kind=="dig"){
                            if(obj==null)obj=SpawnDig(e);
                        }
                        else if(e.Kind=="building" && obj==null)
                        {
                            var def=DefFor(e.Tag);
                            var layer=IsSite(e) && e.Cabin.Replacement?def.ReplacementLayer:def.ObjectLayer;
                            bool busy=false;
                            def.RunOnArea(e.Cell,(Orientation)e.Rotation,c=>{
                                if(Grid.Objects[c,(int)layer]!=null)busy=true;
                            });
                            if(busy){
                                if(move!=null && move.Importing)throw new InvalidDataException("交接位置被占用 "+e.Tag+" @"+e.Cell);
                                continue;
                            }
                            if(!IsSite(e) && !Heat381.Valid(e.Temp))e.Temp=Heat381.Building(e.Temp,def,new Tag(e.Materials[0]));
                            obj=IsSite(e)?SpawnSite(e,def):def.Build(e.Cell,(Orientation)e.Rotation,null,e.Materials.Select(m=>new Tag(m)).ToList(),e.Temp,false);
                        }
                        else if(e.Kind=="item")
                        {
                            if(obj==null)obj=SpawnItem(e.Cell,e.Items[0]);
                            else{
                                var p=obj.GetComponent<PrimaryElement>();
                                if(!slicedPreview || p.Mass!=e.Items[0].Mass)p.Mass=e.Items[0].Mass;
                                if(e.Items[0].RecoveredHeat && Heat381.Valid(p.Temperature))e.Items[0].Temp=p.Temperature;
                                if(!slicedPreview || p.Temperature!=e.Items[0].Temp)p.Temperature=e.Items[0].Temp;
                            }
                        }
                        else if(e.Kind=="animal" || e.Kind=="plant")
                        {
                            if(e.Tag==VineBranchConfig.ID && (e.VineParent==null || e.VineParent.Local==null)){
                                if(obj!=null)continue;
                                if(move!=null && move.Importing)throw new InvalidDataException("移交的藤蔓缺少母株");
                                continue;
                            }
                            var pos=new Vector3(e.X,e.Y,Prefab(e.Tag).transform.position.z);
                            if(obj==null)
                            {
                                obj=GameUtil.KInstantiate(Prefab(e.Tag),pos,
                                    e.Kind=="animal" ? Grid.SceneLayer.Creatures : Grid.SceneLayer.BuildingFront);
                                if(e.Kind=="plant" && !destination.IsModuleInterior && (move==null || !move.Importing)){
                                    var crop=obj.GetComponent<StandardCropPlant>();
                                    if(crop!=null)previewCrops.Add(crop,new object());
                                }
                                var mutant=obj.GetComponent<MutantPlant>();
                                if(mutant!=null && e.Mutations!=null)mutant.SetSubSpecies(e.Mutations.ToList());
                                obj.SetActive(true);
                            }
                            else if(e.Kind=="animal")obj.transform.SetPosition(new Vector3(e.X,e.Y,obj.transform.position.z));
                            if(e.Tag==VineBranchConfig.ID)AttachVine(e,obj);
                        }
                        if(slicedPreview && e.Local==null && obj!=null){createdPreview=true;creates123--;}
                        e.Local=obj;
                    }
                    else if(obj!=null && InWorld(destination,Grid.PosToCell(obj)))
                    {
                        if(e.Kind=="dig")RestoreDig(e);
                        else if(IsSite(e))RestoreSite(e);
                        else if(e.Kind=="building"){
                            var material=obj.GetComponent<PrimaryElement>();
                            if(material!=null && !obj.GetComponent<BuildingComplete>().Def.IsFoundation){
                                if(!Heat381.Valid(e.Temp))e.Temp=Heat381.Restore(e.Temp,material,"existing "+e.Tag);
                                if(material.Temperature!=e.Temp)material.Temperature=e.Temp;
                                material.InternalTemperature=e.Temp;
                            }
                            if(move!=null && move.Importing)RestoreSettings(e,migrating);
                            else{
                                // Stage 1 has created all neighbours. Zero is an explicit cut.
                                if(e.Links.HasValue)CabinConnections(obj,e.Cell,e.Links.Value,true);
                                RestorePanel(obj,e.Device.Panel);
                                ApplyEquipmentView(e,(stagedLayers&Goods)!=0,!destination.IsModuleInterior);
                                RestorePending(e);
                            }
                        }
                        if(e.Kind=="item"){
                            RestoreStack(obj,e.Items[0]);
                            RestorePending(e);
                        }
                        if(e.Kind=="animal")animals[e.AnimalId]=obj;
                        RestoreLifeValues(e,obj);
                        if(e.Kind=="plant" && !destination.IsModuleInterior){
                            ShowCrop(obj,move!=null && move.Importing?null:e.Crop);
                            if(e.Pose!=null && IsPreviewCrop(obj)){
                                var anim=obj.GetComponent<KBatchedAnimController>();
                                var clip=new HashedString(e.Pose.Clip);
                                if(anim!=null && clip.IsValid && anim.HasAnimation(clip)){
                                    anim.Play(clip,KAnim.PlayMode.Paused);
                                    if(anim.CurrentAnim!=null)anim.SetElapsedTime(Mathf.Min(anim.CurrentAnim.totalTime,e.Pose.At));
                                    anim.UpdateAnim(0);
                                }
                            }
                        }
                    }
                    else if(move!=null && move.Importing && (e.Kind=="building" || e.Kind=="dig"))
                        throw new InvalidDataException("交接工单或建筑已失效 "+e.Tag+" @"+e.Cell);
                    }catch(Exception bad){
                        if((move!=null && move.Importing) || destination.IsModuleInterior || !ViewFault(bad))throw;
                        if(e.Kind=="item")WarnItem(e.Tag+" W"+destination.id,bad);
                        else ViewWarning("apply W"+destination.id+" "+e.Tag,bad);
                    }
                }
                stageCursor=0;
                if(stage++==1){
                    stageAt=Time.realtimeSinceStartup+(patching || slicedPreview && !createdPreview?0:.45f);
                    // With all objects already present we can start restoring their state
                    // immediately. The second pass inherits the very same deadline.
                    if(slicedPreview && !createdPreview && !patching && System.Diagnostics.Stopwatch.GetTimestamp()<deadline){
                        long previous=previewUntil;
                        previewUntil=deadline;
                        try{ApplySceneRows();}finally{previewUntil=previous;}
                    }
                }
                else if(patching){
                    patching=false;staged=null;
                }else{
                    if(slicedPreview && finished127.Add(destination.id))
                        Debug.Log("[Galaxy View] first apply W"+destination.id+" rows="+staged.Count+" managedBytes="+GC.GetTotalMemory(false));
                    Debug.Log("[Galaxy Native] Applied W"+destination.id+" live scene "+staged.Count+" records");
                    if((stagedLayers&Structures)!=0 && (move==null || !move.Importing))RememberParked(destination.id,staged);
                    CommitScene();
                    staged=null;
                }
            }
        }
    }
}
