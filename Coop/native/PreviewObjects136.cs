using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
public sealed partial class NativeMod {
    [HarmonyLib.HarmonyPatch(typeof(Rendering.BlockTileRenderer),"GetConnectionBits")]
    private static class TileEdges136 {
        private static void Postfix(int __0,int __1,int __2,ref Rendering.BlockTileRenderer.Bits __result){
            var room=FleetRoom;
            if(room==null || room.objectWorld136<0)return;
            room.TileBits136(__0,__1,__2,false,ref __result);
        }
    }
    [HarmonyLib.HarmonyPatch(typeof(Rendering.BlockTileRenderer),"GetDecorConnectionBits")]
    private static class DecorEdges136 {
        private static void Postfix(int __0,int __1,int __2,ref Rendering.BlockTileRenderer.Bits __result){
            var room=FleetRoom;
            if(room!=null && room.objectWorld136>=0)room.TileBits136(__0,__1,__2,true,ref __result);
        }
    }
    private sealed partial class PairRoom {
        internal void TileBits136(int x,int y,int layer,bool decor,ref Rendering.BlockTileRenderer.Bits bits){
            ObjectSet136 set;BuildingDef def;
            int cell=y*Grid.WidthInCells+x;
            if(!objects136.TryGetValue(objectWorld136,out set) || !set.Tiles.TryGetValue(cell,out def) ||
                (int)def.TileLayer!=layer || !Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=objectWorld136 ||
                Grid.Objects[cell,layer]!=null)return;
            int mask=0,bit=1;
            for(int dy=-1;dy<=1;dy++)for(int dx=1;dx>=-1;dx--){
                if(dx==0 && dy==0)continue;
                int next=cell+dy*Grid.WidthInCells+dx;
                BuildingDef other;int a,b;
                if(x+dx>=0 && x+dx<Grid.WidthInCells && set.Tiles.TryGetValue(next,out other) &&
                   (int)other.TileLayer==layer && (decor ?
                    set.Connectors.TryGetValue(def,out a) && set.Connectors.TryGetValue(other,out b) && a==b :
                    other==def))mask|=bit;
                bit<<=1;
            }
            bits=(Rendering.BlockTileRenderer.Bits)mask;
        }
        // Only decoded values cross the subscription boundary. Real imports still use PrepareLayers.
        private sealed class ObjectSet136 {
            internal int Mask;
            internal readonly Dictionary<int,BuildingDef> Tiles=new Dictionary<int,BuildingDef>();
            internal readonly Dictionary<BuildingDef,int> Connectors=new Dictionary<BuildingDef,int>();
            private readonly Dictionary<long,KPrefabID> neighbors=new Dictionary<long,KPrefabID>();
            private readonly Dictionary<BuildingDef,AnimTileable> shapes=new Dictionary<BuildingDef,AnimTileable>();
            internal int Revision;
            private static long Key(int cell,ObjectLayer layer){return ((long)cell<<32)|(uint)layer;}
            internal void IndexTiles(){
                Tiles.Clear();neighbors.Clear();Revision++;
                foreach(var row in Rows){
                    if(row.Kind!="building")continue;
                    var def=DefFor(row.Tag);
                    if(def==null || def.BuildingComplete==null)continue;
                    if(def.BlockTileAtlas!=null){
                        Tiles[row.Cell]=def;
                        if(!Connectors.ContainsKey(def)){
                            var vis=def.BuildingComplete.GetComponent<KAnimGridTileVisualizer>();
                            if(vis!=null)Connectors[def]=vis.GetBlockTileConnectorID();
                        }
                        continue;
                    }
                    if(IsSite(row) || BuildingLayer(def)!=Structures)continue;
                    AnimTileable shape;
                    if(!shapes.TryGetValue(def,out shape))shapes[def]=shape=def.BuildingComplete.GetComponent<AnimTileable>();
                    if(shape==null)continue;
                    var id=shape.GetComponent<KPrefabID>();
                    foreach(var offset in def.PlacementOffsets){
                        var cell=Grid.OffsetCell(row.Cell,Rotatable.GetRotatedCellOffset(offset,(Orientation)row.Rotation));
                        neighbors[Key(cell,def.ObjectLayer)]=id;
                    }
                }
            }
            private static readonly string[] caps={"cap_left","cap_right","cap_top","cap_bottom"};
            internal void RefreshCaps(SceneEntry row){
                try{EndCaps(row);}catch(Exception ex){ViewWarning("preview end caps",ex);}
            }
            internal void EndCaps(SceneEntry row){
                if(row.Kind!="building" || row.Local==null || row.Block136 || IsSite(row))return;
                var def=DefFor(row.Tag);AnimTileable shape;
                if(def==null || !shapes.TryGetValue(def,out shape) || shape==null)return;
                var anim=row.Local.GetComponent<KBatchedAnimController>();
                if(anim==null)return;
                int xmin=0,xmax=0,ymin=0,ymax=0;
                foreach(var d in def.PlacementOffsets){
                    xmin=Math.Min(xmin,d.x);xmax=Math.Max(xmax,d.x);
                    ymin=Math.Min(ymin,d.y);ymax=Math.Max(ymax,d.y);
                }
                for(int i=0;i<4;i++){
                    var delta=new CellOffset(i==0?xmin-1:i==1?xmax+1:0,i==2?ymax+1:i==3?ymin-1:0);
                    int cell=Grid.OffsetCell(row.Cell,Rotatable.GetRotatedCellOffset(delta,(Orientation)row.Rotation));
                    KPrefabID other;
                    bool cap=!neighbors.TryGetValue(Key(cell,shape.objectLayer),out other) || other==null ||
                        (shape.tags!=null && shape.tags.Length>0 ? !other.HasAnyTags(shape.tags) : other.gameObject!=def.BuildingComplete);
                    anim.SetSymbolVisiblity(caps[i],cap);
                    anim.SetSymbolVisiblity(caps[i]+"_fg",cap);
                    anim.SetSymbolVisiblity(caps[i]+"_place",cap);
                }
            }
            internal readonly List<SceneEntry> Rows=new List<SceneEntry>();
        }
        private readonly Dictionary<int,ObjectSet136> objects136=new Dictionary<int,ObjectSet136>();
        private readonly Dictionary<long,SceneEntry> visibleObjects136=new Dictionary<long,SceneEntry>();
        private readonly HashSet<long> keptObjects136=new HashSet<long>();
        private readonly List<long> retired136=new List<long>();
        internal int objectWorld136=-1;
        private float nextObjects136;
        private int capsRevision136;
        private static int ObjectLayer136(SceneEntry row){return LayerOf(row)&SceneBits;}
        private ObjectSet136 RestoreObjects136(int id){
            ObjectSet136 set;
            if(objects136.TryGetValue(id,out set))return set;
            objects136[id]=set=new ObjectSet136();
            byte[] raw;
            if(replica==null || replica.PreviewRows136==null || !replica.PreviewRows136.TryGetValue(id,out raw))return set;
            try{
                var world=ClusterManager.Instance.GetWorld(id);
                using(var r=new BinaryReader(new MemoryStream(raw,false))){
                    int mask=r.ReadInt32()&SceneBits;
                    var rows=DecodeScene(world,r);
                    set.Rows.AddRange(rows);set.Mask=mask;set.IndexTiles();
                    if((mask&Networks)!=0)StoreLines135(id,rows,null);
                }
            }catch(Exception ex){ViewWarning("preview cache W"+id,ex);}
            return set;
        }
        private void StoreObjects136(int id,List<SceneEntry> rows,int layers,HashSet<int> cells){
            var set=RestoreObjects136(id);
            int mask=layers&SceneBits;
            if((mask&Networks)!=0)StoreLines135(id,rows,cells);
            set.Rows.RemoveAll(e=>(ObjectLayer136(e)&mask)!=0 && (cells==null || cells.Contains(e.Cell)));
            set.Rows.AddRange(rows);
            if(cells==null)set.Mask|=mask;
            if((mask&Structures)!=0)set.IndexTiles();
            nextObjects136=0;
            if(cells!=null)return;
            // Keep the latest complete snapshot for offline reassignment. Never serialize a controller.
            try{
                using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                    w.Write(set.Mask);w.Write(0);WriteRows(w,set.Rows);
                    if(s.Length>SceneLimit)throw new InvalidDataException("Preview cache too large");
                    s.Position=4;w.Write((int)s.Length-8);
                    if(replica.PreviewRows136==null)replica.PreviewRows136=new Dictionary<int,byte[]>();
                    replica.PreviewRows136[id]=s.ToArray();
                }
            }catch(Exception ex){ViewWarning("preview cache W"+id,ex);}
        }
        private void IncludeObjects136(int world,int layers,List<SceneEntry> rows){
            if(!fourCodec || !binding.IsCrewless(world) || replica==null || SeatOf(replica,world)==replica.FourSeat)return;
            var saved=RestoreObjects136(world);
            int mask=saved.Mask&layers;
            if(mask==0)return;
            rows.RemoveAll(e=>(ObjectLayer136(e)&mask)!=0);
            foreach(var e in saved.Rows)if((ObjectLayer136(e)&mask)!=0)rows.Add(e);
        }
        private void ClearObjects136(){
            foreach(var e in visibleObjects136.Values)ReleaseObject136(e);
            visibleObjects136.Clear();capsRevision136=-1;objectWorld136=-1;nextObjects136=0;
        }
        private void ForgetObjects136(int world){
            if(objectWorld136==world)ClearObjects136();
            objects136.Remove(world);
            if(replica!=null && replica.PreviewRows136!=null)replica.PreviewRows136.Remove(world);
        }
        private static SimHashes TileElement136(SceneEntry row){
            var mat=row.Materials==null || row.Materials.Length==0?null:ElementLoader.GetElement(new Tag(row.Materials[0]));
            return mat==null?SimHashes.SandStone:mat.id;
        }
        private static void ReleaseObject136(SceneEntry row){
            var go=row.Local;row.Local=null;
            if(go==null)return;
            try{
                if(row.Block136 && World.Instance!=null && World.Instance.blockTileRenderer!=null)
                    World.Instance.blockTileRenderer.RemoveBlock(DefFor(row.Tag),false,TileElement136(row),row.Cell);
            }catch(Exception ex){ViewWarning("tile cleanup",ex);}
            finally{row.Block136=false;Release135(go);}
        }
        private static GameObject Model136(SceneEntry row){
            var def=row.Kind=="building"?DefFor(row.Tag):null;
            if(def!=null)return IsSite(row)?def.BuildingUnderConstruction:def.BuildingComplete;
            if(row.Kind=="item" && row.Items[0].Tag==null)return Assets.TryGetPrefab(row.Items[0].Element.CreateTag());
            return Prefab(row.Tag);
        }
        private static string ObjectName136(SceneEntry row){
            if(row.Kind=="building")return DefFor(row.Tag).Name;
            var model=Model136(row);
            var name=model==null?null:model.GetComponent<KSelectable>();
            return name==null?row.Tag:name.GetName();
        }
        private void DrawObject136(SceneEntry row){
            var prefab=Model136(row);
            if(prefab==null)return;
            var def=row.Kind=="building"?DefFor(row.Tag):null;
            var src=prefab.GetComponent<KBatchedAnimController>();
            if(src==null && (def==null || def.BlockTileAtlas==null))return;
            var go=new GameObject("GT read only "+row.Tag);
            go.SetActive(false);row.Local=go;
            try{
                go.layer=prefab.layer;
                if(def!=null)go.AddComponent<ViewBuilding136>().Def=def;
                var scene=def!=null?def.SceneLayer:row.Kind=="animal"?Grid.SceneLayer.Creatures:
                    row.Kind=="item"?Grid.SceneLayer.Ore:Grid.SceneLayer.BuildingFront;
                go.transform.SetPosition(new Vector3(row.X,row.Y,Grid.GetLayerZ(scene)));
                if(def!=null && def.BlockTileAtlas!=null && Grid.Objects[row.Cell,(int)def.ObjectLayer]==null){
                    go.SetActive(true);
                    World.Instance.blockTileRenderer.AddBlock(go.layer,def,false,TileElement136(row),row.Cell,IsSite(row));
                    row.Block136=true;return;
                }
                if(src==null){ReleaseObject136(row);return;}
                var a=go.AddComponent<KBatchedAnimController>();
                a.AnimFiles=src.AnimFiles;a.initialAnim=null;a.randomiseLoopedOffset=false;
                a.sceneLayer=scene;a.fgLayer=src.fgLayer;a.Offset=src.Offset;
                a.animScale=src.animScale;a.animWidth=src.animWidth;a.animHeight=src.animHeight;
                if(row.Kind=="animal")a.isMovable=true;
                go.SetActive(true);
                var rot=(Orientation)row.Rotation;
                a.FlipX=row.Pose==null?rot==Orientation.FlipH:row.Pose.Left;
                a.FlipY=rot==Orientation.FlipV;
                if(rot==Orientation.R90 || rot==Orientation.R180 || rot==Orientation.R270)
                    a.Rotation=rot==Orientation.R90?-90:rot==Orientation.R180?180:90;
                var clip=row.Pose==null?new HashedString(src.initialAnim??"idle"):new HashedString(row.Pose.Clip);
                if(!clip.IsValid || !a.HasAnimation(clip))clip=new HashedString("idle");
                if(!a.HasAnimation(clip))clip=new HashedString("off");
                if(!a.HasAnimation(clip))clip=new HashedString("ui");
                if(a.HasAnimation(clip)){
                    a.Play(clip,row.Pose!=null && row.Pose.Loop?KAnim.PlayMode.Loop:KAnim.PlayMode.Paused);
                    if(row.Pose!=null && a.CurrentAnim!=null)a.SetElapsedTime(Mathf.Min(row.Pose.At,a.CurrentAnim.totalTime));
                    a.UpdateAnim(0);
                }
            }catch{ReleaseObject136(row);throw;}
        }
        // Foundation cells carry no terrain payload. A render-only tile has no
        // SimCellOccupier to remove the previous water/rock in the replica grid.
        private void ClearUnderlay139(int id,ObjectSet136 set){
            if(!fourCodec || ReplicaActive115 || move!=null || !ReadOnlyWorld(id))return;
            var world=ClusterManager.Instance.GetWorld(id);
            if(world==null || world.IsModuleInterior || Components.LiveMinionIdentities.GetWorldItems(id).Count!=0)return;
            foreach(var row in set.Rows){
                if(row.Kind!="building" || IsSite(row))continue;
                try{
                    var def=DefFor(row.Tag);
                    if(def==null || !def.IsFoundation || def.BuildingComplete==null)continue;
                    var occ=def.BuildingComplete.GetComponent<SimCellOccupier>();
                    if(occ==null || !occ.doReplaceElement)continue;
                    foreach(var offset in def.PlacementOffsets){
                        int c=Grid.OffsetCell(row.Cell,Rotatable.GetRotatedCellOffset(offset,(Orientation)row.Rotation));
                        if(!Grid.IsValidCell(c) || Grid.WorldIdx[c]!=id || Grid.Foundation[c] ||
                            Grid.Objects[c,(int)def.ObjectLayer]!=null)continue;
                        var e=Grid.Element[c];
                        if(e==null || (!e.IsLiquid && !e.IsSolid))continue;
                        Grid.Damage[c]=0;
                        SimMessages.ReplaceElement(c,SimHashes.Vacuum,null,0f,0f,255,0);
                    }
                }catch(Exception ex){ViewWarning("tile underlay W"+id,ex);}
            }
        }
        private void UpdateObjects136(int id){
            try{
                if(objectWorld136!=id){ClearObjects136();objectWorld136=id;}
                if(id<0 || Time.unscaledTime<nextObjects136)return;
                nextObjects136=Time.unscaledTime+.2f;
                var set=RestoreObjects136(id);
                var cam=CameraController.Instance.baseCamera;
                var center=cam.transform.position;
                float height=cam.orthographicSize+6,width=cam.orthographicSize*cam.aspect+6;
                keptObjects136.Clear();
                int budget=72;bool pads=false;
                bool changed=capsRevision136!=set.Revision;
                if(changed)ClearUnderlay139(id,set);
                foreach(var row in set.Rows){
                    if(IsLine135(row) || Math.Abs(row.X-center.x)>width || Math.Abs(row.Y-center.y)>height ||
                        Grid.Visible[row.Cell]==0)continue;
                    long key=((long)row.Cell<<32)|(uint)row.Tag.GetHashCode();
                    while(!keptObjects136.Add(key))key++;
                    SceneEntry last;
                    if(visibleObjects136.TryGetValue(key,out last)){
                        if(last==row){
                            if(changed)set.RefreshCaps(row);
                            continue;
                        }
                        if(last.Tag==row.Tag && last.Kind==row.Kind && last.X==row.X && last.Y==row.Y &&
                           last.Rotation==row.Rotation && last.Pose==null && row.Pose==null && last.Parked==null && row.Parked==null &&
                           IsSite(row)==IsSite(last) && (!last.Block136 || TileElement136(row)==TileElement136(last))){
                            row.Local=last.Local;last.Local=null;row.Block136=last.Block136;
                            visibleObjects136[key]=row;if(changed)set.RefreshCaps(row);continue;
                        }
                        ReleaseObject136(last);visibleObjects136.Remove(key);
                    }
                    if(budget--<=0){nextObjects136=0;continue;}
                    try{DrawObject136(row);set.RefreshCaps(row);}
                    catch(Exception ex){ViewWarning("objects W"+id,ex);}
                    visibleObjects136[key]=row;
                    if(row.Parked!=null)pads=true;
                }
                retired136.Clear();
                foreach(var kv in visibleObjects136)if(!keptObjects136.Contains(kv.Key))retired136.Add(kv.Key);
                foreach(long key in retired136){
                    var row=visibleObjects136[key];if(row.Parked!=null)pads=true;
                    ReleaseObject136(row);visibleObjects136.Remove(key);
                }
                capsRevision136=set.Revision;
                if(pads)RememberParked(id,set.Rows.Where(e=>e.Parked!=null).ToList());
            }catch(Exception ex){ViewWarning("objects W"+id,ex);nextObjects136=Time.unscaledTime+2;}
        }
    }
}
}