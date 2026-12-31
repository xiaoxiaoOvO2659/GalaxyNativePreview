using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        public sealed partial class StatusBadge
        {
            private void Update()
            {
                if(FleetRoom!=null && !ClosingRoom && GameReady(Game.Instance))FleetRoom.UpdateDisplay();
            }
        }
        private sealed partial class PairRoom
        {
            // Only a clip on the local prefab may be used. Never accept filenames,
            // object identifiers, event handlers or prefab data from the network.
            private sealed class DisplayPose
            {
                public int Clip;
                public float At;
                public bool Left,Loop;
            }
            private static DisplayPose SampleDisplay(GameObject obj,string kind,BuildingComplete building,bool preview)
            {
                if(!preview && ((building!=null && PassiveStructure(building.Def)) || kind=="dig"))return null;
                var a=obj.GetComponent<KBatchedAnimController>();
                if(a==null || !a.enabled || a.CurrentAnim==null || !a.currentAnim.IsValid)return null;
                if(!preview && kind=="item" && a.CurrentAnim.numFrames<=1)return null;
                float t=a.GetElapsedTime();
                return new DisplayPose{Clip=a.currentAnim.HashValue,Left=a.FlipX,At=t>=0 && t<=86400?t:0,
                    Loop=a.PlayMode==KAnim.PlayMode.Loop && !a.IsStopped() && !SpeedControlScreen.Instance.IsPaused};
            }
            private static void ValidatePose(DisplayPose p)
            {
                if(p!=null && !(p.At>=0 && p.At<=86400))throw new InvalidDataException("订阅动画时间无效");
            }
            // A standalone controller has no building, SaveLoadRoot, collider, brain,
            // storage, KSelectable or KPrefabID. No Play/Stop on gameplay controllers.
            private static KBatchedAnimController DisplayController(GameObject go,KBatchedAnimController source,
                DisplayPose pose,bool ui,bool rocket,bool pod=false)
            {
                ValidatePose(pose);
                if(source==null || source.AnimFiles==null || source.AnimFiles.Length==0 ||
                    source.AnimFiles[0]==null || !source.AnimFiles[0].IsBuildLoaded)return null;
                go.SetActive(false);
                var a=go.AddComponent<KBatchedAnimController>();
                a.AnimFiles=source.AnimFiles;
                a.initialAnim=null;
                a.randomiseLoopedOffset=false;
                if(ui){
                    a.materialType=KAnimBatchGroup.MaterialType.UI;
                    a.animScale=1f;
                    a.setScaleFromAnim=true;
                }else{
                    a.animScale=source.animScale;a.animWidth=source.animWidth;a.animHeight=source.animHeight;
                    a.sceneLayer=source.sceneLayer;a.fgLayer=source.fgLayer;
                    if(!rocket){
                        a.Offset=source.Offset;a.Rotation=source.Rotation;a.FlipY=source.FlipY;
                    }
                }
                go.SetActive(true);
                HashedString clip=pose==null?HashedString.Invalid:new HashedString(pose.Clip);
                if(!clip.IsValid || !a.HasAnimation(clip)){
                    if(!rocket && !pod)return null;
                    clip=new HashedString(pod?"idle":"grounded");
                    if(!a.HasAnimation(clip))return null;
                }
                a.FlipX=pose!=null && pose.Left;
                a.Play(clip,pose!=null && pose.Loop?KAnim.PlayMode.Loop:KAnim.PlayMode.Paused);
                if(a.CurrentAnim==null)return null;
                if(pose!=null)a.SetElapsedTime(Mathf.Min(a.CurrentAnim.totalTime,pose.At));
                a.UpdateAnim(0);
                return a;
            }

            private sealed class Visual
            {
                internal GameObject Anchor;
                internal KBatchedAnimController Original;
                internal GameObject View;
                internal int Cell;
                internal bool Pod,OwnerVisibleWarp;
                internal RectTransform WarpBox;
                internal Vector3 WarpOrigin;
                internal Vector2 WarpSize;
                internal void TrackWarp(){
                    if(WarpBox==null || CameraController.Instance==null)return;
                    var camera=CameraController.Instance.baseCamera;
                    var root=WarpBox.parent as RectTransform;
                    if(camera==null || root==null)return;
                    var point=camera.WorldToViewportPoint(WarpOrigin);
                    var scale=root.rect.height/(2f*camera.orthographicSize);
                    WarpBox.anchoredPosition=new Vector2(point.x*root.rect.width,(point.y-1)*root.rect.height);
                    var size=WarpSize*scale;
                    if((WarpBox.sizeDelta-size).sqrMagnitude>.001f)WarpBox.sizeDelta=size;
                }
                internal DisplayTarget Target;
                internal void Release(){
                    if(View!=null){View.SetActive(false);UnityEngine.Object.Destroy(View);}
                    if(Original!=null)Original.enabled=true;
                }
            }
            private const int SiteLayers=Structures|Networks|Goods;
            private static bool IsViewSite(SceneEntry e){
                return e.Kind=="spring" || e.Kind=="vent" || e.Kind=="facility" || e.Kind=="relic" || e.Kind=="pod";
            }
            private static string SiteViewKind(GameObject prefab){
                switch(KindOf(prefab)){
                    case "spring":return "spring";
                    case "vent":return "vent";
                    case "locker":case "pedestal":case "pajamas":case "mail":case "minor":return "relic";
                    case null:
                        // A reserve pod is spawned only in its owner's save. Never restore
                        // a Telepad or register it with immigration on the viewer.
                        if(prefab.GetComponent<Telepad>()!=null && prefab.GetComponent<BuildingComplete>()!=null)return "pod";
                        if(prefab.GetComponent<Pickupable>()!=null || prefab.GetComponent<MinionIdentity>()!=null ||
                            LifeKind(prefab)!=null)return null;
                        var b=prefab.GetComponent<BuildingComplete>();
                        if(b!=null && Buildable(b.Def))return null;
                        if(prefab.GetComponent<WarpPortal>()!=null || prefab.GetComponent<WarpConduitSender>()!=null ||
                            prefab.GetComponent<WarpConduitReceiver>()!=null)return "facility";
                        return GalaxyContent.HasSiteView(prefab.GetComponent<KPrefabID>().PrefabTag.Name)?"facility":null;
                    default:return "facility";
                }
            }
            private readonly Dictionary<int,List<SceneEntry>> siteViews=new Dictionary<int,List<SceneEntry>>();
            private void CaptureSiteViews(WorldContainer world,List<SceneEntry> rows,int layers){
                foreach(var obj in captureIndex.Sites)CaptureSiteView(world,rows,layers,obj);
            }
            private static void CaptureSiteView(WorldContainer world,List<SceneEntry> rows,int layers,GameObject obj,bool podOnly=false){
                if(obj==null || !obj.activeInHierarchy)return;
                try{
                    int cell=Grid.PosToCell(obj);
                    if(!InWorld(world,cell) || Grid.Visible[cell]==0)return;
                    var tag=obj.GetComponent<KPrefabID>().PrefabTag.Name;
                    var kind=SiteViewKind(Prefab(tag));
                    if(kind==null || (podOnly && kind!="pod"))return;
                    var row=new SceneEntry{Kind=kind,Cell=cell,Tag=tag};
                    if((LayerOf(row)&layers)==0)return;
                    var pose=SampleDisplay(obj,kind,null,true);
                    if(pose==null){
                        var anim=obj.GetComponent<KBatchedAnimController>();
                        if(anim==null)return;
                        var initial=new HashedString(string.IsNullOrEmpty(anim.initialAnim) ?
                            (kind=="spring"?"inactive":"idle"):anim.initialAnim);
                        pose=new DisplayPose{Clip=initial.HashValue};
                    }
                    var pos=obj.transform.position;
                    row.X=pos.x;row.Y=pos.y;row.Pose=pose;
                    rows.Add(row);
                }catch(Exception ex){if(!ViewFault(ex))throw;ViewWarning("site capture",ex);}
            }
            private static bool NativePodVisible(int cell){
                foreach(var pad in Components.Telepads.Items){
                    if(pad==null || !pad.gameObject.activeInHierarchy || Grid.PosToCell(pad.gameObject)!=cell)continue;
                    var anim=pad.GetComponent<KBatchedAnimController>();
                    if(anim!=null && anim.enabled)return true;
                }
                return false;
            }
            // Incremental building events may add or remove a pod. Preserve all
            // unrelated sites, and strip visual rows before the native scene stage.
            private void PatchPods(int id,List<SceneEntry> rows,HashSet<int> cells){
                List<SceneEntry> list;
                siteViews.TryGetValue(id,out list);
                bool changed=list!=null && list.RemoveAll(row=>row.Kind=="pod" && cells.Contains(row.Cell))!=0;
                foreach(var row in rows)if(row.Kind=="pod"){
                    if(list==null)siteViews[id]=list=new List<SceneEntry>();
                    list.Add(row);changed=true;
                }
                rows.RemoveAll(IsViewSite);
                if(changed && showingWorld==id)refreshDisplay=true;
            }
            private void RememberSites(WorldContainer world,List<SceneEntry> rows,int layers){
                List<SceneEntry> list;
                if(!siteViews.TryGetValue(world.id,out list))siteViews[world.id]=list=new List<SceneEntry>();
                list.RemoveAll(row=>(LayerOf(row)&layers)!=0);
                foreach(var row in rows)if(IsViewSite(row))list.Add(row);
                rows.RemoveAll(IsViewSite);
                if(showingWorld==world.id)refreshDisplay=true;
            }
            private int shownSiteMask;
            private void ShowSites(int id){
                List<SceneEntry> list;
                if(!siteViews.TryGetValue(id,out list) || list.Count==0)return;
                var originals=new Dictionary<string,KBatchedAnimController>();
                if(captureIndex==null)captureIndex=new CaptureIndex(SaveLoader.Instance.saveManager);
                foreach(var obj in captureIndex.Sites){
                    if(obj==null || !obj.activeInHierarchy)continue;
                    int cell=Grid.PosToCell(obj);
                    if(Grid.IsValidCell(cell) && Grid.WorldIdx[cell]==id)
                        originals[cell+"/"+obj.GetComponent<KPrefabID>().PrefabTag.Name]=obj.GetComponent<KBatchedAnimController>();
                }
                var seen=new HashSet<string>();
                foreach(var row in list){
                    bool pod=row.Kind=="pod";
                    string key=row.Cell+"/"+(pod?"pod":row.Tag);
                    // A buildings-only subscription has no terrain visibility bytes.
                    // The sender already checked its own fog before publishing this pod.
                    if((shownSiteMask&LayerOf(row))==0 || !seen.Add(key))continue;
                    GameObject view=null;
                    try{
                        if(pod && NativePodVisible(row.Cell))continue;
                        var template=Prefab(row.Tag);
                        // The sender has already checked exploration. Networks can arrive without terrain.
                        bool warp=row.Kind=="facility" && KindOf(template)=="warp";
                        if(!pod && !warp && Grid.Visible[row.Cell]==0)continue;
                        var src=template.GetComponent<KBatchedAnimController>();
                        if(src==null)continue;
                        string name="Galaxy "+row.Kind+" "+row.Tag;
                        if(warp && Grid.Visible[row.Cell]==0 && WorldSelector.Instance!=null){
                            // Use the cabin UI animation path without revealing cells or creating a building.
                            var canvas=WorldSelector.Instance.GetComponentInParent<Canvas>();
                            if(canvas==null)continue;
                            var box=Box(canvas.rootCanvas.transform,name,0,0,1,1);
                            view=box.gameObject;box.SetAsFirstSibling();box.pivot=new Vector2(.5f,0);
                            var controller=DisplayController(view,src,row.Pose,true,false);
                            if(controller==null || controller.CurrentAnim==null)continue;
                            var size=controller.CurrentAnim.unScaledSize;
                            var building=template.GetComponent<BuildingComplete>();
                            float width=building==null?4:building.Def.WidthInCells;
                            var visual=new Visual{Target=new DisplayTarget(),Anchor=view,Cell=row.Cell,View=view,
                                OwnerVisibleWarp=true,WarpBox=box,WarpOrigin=new Vector3(row.X,row.Y,0),
                                WarpSize=new Vector2(width,width*size.y/Mathf.Max(.01f,size.x))};
                            visual.TrackWarp();controller.SetDirty();showing.Add(visual);
                            view=null;continue;
                        }
                        view=new GameObject(name);
                        view.layer=src.gameObject.layer;
                        var pos=Grid.CellToPosCBC(row.Cell,src.sceneLayer);
                        pos.x=row.X;pos.y=row.Y;view.transform.position=pos;
                        if(DisplayController(view,src,row.Pose,false,false,pod)==null)continue;
                        KBatchedAnimController original;
                        if(!pod && originals.TryGetValue(key,out original) && original!=null && original.enabled)original.enabled=false;
                        else original=null;
                        showing.Add(new Visual{Target=new DisplayTarget(),Anchor=view,Cell=row.Cell,View=view,Original=original,Pod=pod,OwnerVisibleWarp=warp});
                        view=null;
                    }catch(Exception ex){if(!ViewFault(ex))throw;ViewWarning("site display",ex);}
                    finally{if(view!=null){view.SetActive(false);UnityEngine.Object.Destroy(view);}}
                }
            }

            private sealed class DisplayTarget
            {
                internal GameObject Anchor;
                internal DisplayPose Pose;
                internal BuildingDef Module;
                internal int Cell;
            }
            private readonly Dictionary<int,List<DisplayTarget>> displays=new Dictionary<int,List<DisplayTarget>>();
            private readonly List<Visual> showing=new List<Visual>();
            private int showingWorld=-1;
            private float nextDisplay;
            private bool refreshDisplay;
            private void ClearDisplay()
            {
                foreach(var view in showing)view.Release();
                showing.Clear();showingWorld=-1;
            }
            private void RememberDisplay(int world,List<SceneEntry> rows)
            {
                if(showingWorld==world)refreshDisplay=true;
                var targets=new List<DisplayTarget>();
                foreach(var row in rows){
                    if(row.Local==null)continue;
                    if(row.Pose!=null)targets.Add(new DisplayTarget{Anchor=row.Local,Cell=row.Cell,Pose=row.Pose});
                    var p=row.Parked;
                    if(p==null)continue;
                    for(int i=0;i<p.Cells.Length;i++)targets.Add(new DisplayTarget{Anchor=row.Local,Cell=p.Cells[i],
                        Pose=p.Poses==null?null:p.Poses[i],Module=DefFor(p.Modules[i])});
                }
                displays[world]=targets;
            }
            private static bool SameModule(Visual view,DisplayTarget target)
            {
                var old=view.Target;
                if(view.View==null || old.Anchor!=target.Anchor || old.Cell!=target.Cell || old.Module!=target.Module)return false;
                var a=old.Pose;var b=target.Pose;
                return a==null?b==null:b!=null && a.Clip==b.Clip && a.Left==b.Left && a.Loop==b.Loop;
            }
            private void ShowTarget(DisplayTarget target,List<Visual> previous)
            {
                var obj=target.Anchor;
                if(obj==null || !obj.activeInHierarchy || Grid.Visible[target.Cell]==0 ||
                    !InWorld(ClusterManager.Instance.GetWorld(showingWorld),target.Cell))return;
                var def=target.Module;
                bool rocket=def!=null;
                if(rocket){
                    var pad=obj.GetComponent<LaunchPad>();
                    if(pad==null?obj.GetComponent<ViewBuilding136>()==null:pad.HasRocket())return;
                    if(previous!=null)for(int i=0;i<previous.Count;i++){
                        var keptView=previous[i];
                        if(!SameModule(keptView,target))continue;
                        previous.RemoveAt(i);
                        showing.Add(keptView);
                        if(target.Pose!=null && !target.Pose.Loop){
                            var frozen=keptView.View.GetComponent<KBatchedAnimController>();
                            frozen.SetElapsedTime(Mathf.Min(frozen.CurrentAnim.totalTime,target.Pose.At));
                            frozen.UpdateAnim(0);
                        }
                        return;
                    }
                }
                var source=(rocket?def.BuildingComplete:obj).GetComponent<KBatchedAnimController>();
                if(source==null)return;
                // Native tiles, symbol overrides, tints and static items are best
                // left on the existing renderer if the selected clip already agrees.
                if(!rocket && (!source.enabled || source.usingNewSymbolOverrideSystem ||
                   (source.currentAnim.HashValue==target.Pose.Clip && source.FlipX==target.Pose.Left)))return;
                var view=new GameObject("Galaxy read-only "+(rocket?def.PrefabID:obj.name));
                bool kept=false;
                try{
                    view.layer=source.gameObject.layer;
                    view.transform.position=rocket?Grid.CellToPosCBC(target.Cell,def.SceneLayer)+def.GetVisualizerOffset():obj.transform.position;
                    var a=DisplayController(view,source,target.Pose,false,rocket);
                    if(a==null)return;
                    if(!rocket){
                        a.TintColour=source.TintColour;
                        source.enabled=false;
                    }
                    showing.Add(new Visual{Target=target,Anchor=obj,Original=rocket?null:source,Cell=target.Cell,View=view});
                    kept=true;
                }finally{
                    if(!kept){view.SetActive(false);UnityEngine.Object.Destroy(view);}
                }
            }
            internal void UpdateDisplay()
            {
                int id=ClusterManager.Instance.activeWorldId;
                if(move!=null ||
                    (ClusterMapScreen.Instance!=null && ClusterMapScreen.Instance.isActiveAndEnabled) ||
                    !ReadOnlyWorld(id))id=-1;
                if(showingWorld!=id)ClearDisplay();
                UpdateObjects136(id);UpdateLines135(id);
                if(parkedPanel!=null && inspectedWorld!=id)CloseParked();
                if(id<0)return;
                if(staged!=null && destination!=null && destination.id==id)return;
                List<DisplayTarget> targets;
                if(!displays.TryGetValue(id,out targets)){
                    if(!siteViews.ContainsKey(id))return;
                    targets=new List<DisplayTarget>();
                }
                int siteMask=four==null || four.Views==null?SiteLayers:four.Views.Rule(id).Mask&SiteLayers;
                if(shownSiteMask!=siteMask){shownSiteMask=siteMask;refreshDisplay=true;}
                if(showingWorld==id && !refreshDisplay){
                    foreach(var visual in showing)if(visual.OwnerVisibleWarp){
                        if((visual.WarpBox!=null)!=(Grid.Visible[visual.Cell]==0)){refreshDisplay=true;break;}
                        visual.TrackWarp();
                    }
                    if(Time.unscaledTime<nextDisplay)return;
                    nextDisplay=Time.unscaledTime+0.25f;
                    for(int i=showing.Count-1;i>=0;i--){
                        var v=showing[i];
                        if(v.Anchor!=null && v.Anchor.activeInHierarchy && (v.Pod?!NativePodVisible(v.Cell):v.OwnerVisibleWarp || Grid.Visible[v.Cell]!=0))continue;
                        v.Release();showing.RemoveAt(i);
                    }
                    return;
                }
                List<SceneEntry> pads;
                if(parked.TryGetValue(id,out pads))RefreshTowers(pads);
                List<Visual> previous=null;
                if(showing.Count!=0){
                    previous=new List<Visual>();
                    foreach(var v in showing){
                        if(v.Target.Module!=null)previous.Add(v);
                        else v.Release();
                    }
                    showing.Clear();
                }
                showingWorld=id;refreshDisplay=false;
                ShowSites(id);
                foreach(var target in targets){
                    try{ShowTarget(target,previous);}
                    catch(Exception e){Debug.LogWarning("[Galaxy Display] W"+id+" @"+target.Cell+" "+e.GetBaseException().Message);}
                }
                if(previous!=null)foreach(var old in previous)old.Release();
            }
        }
    }
}
