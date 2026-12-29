using System;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class PairRoom {
        internal void DirtyPublication(int cell,int layers){
            if(captureIndex!=null)captureIndex.Invalidate(cell,layers);
        }
        private sealed partial class CaptureIndex {
            // A region holds counters only. Unregistration drops the source and its scene row.
            internal sealed class Region {
                internal int Buildings,Items,Living,Utilities;
                internal int Version(int layer){
                    return layer==Goods?Items:(layer&Life)!=0?Living:layer==Networks?Utilities:Buildings;
                }
                internal void Dirty(int layers){
                    unchecked{
                        if((layers&Structures)!=0)Buildings++;
                        if((layers&Networks)!=0)Utilities++;
                        if((layers&Goods)!=0)Items++;
                        if((layers&Life)!=0)Living++;
                    }
                }
            }
            private readonly Dictionary<long,Region> areas=new Dictionary<long,Region>();
            private static long Key(int cell){
                return ((long)Grid.WorldIdx[cell]<<48) | ((long)(cell/Grid.WidthInCells/RegionView.Edge)<<24)
                    | (uint)(cell%Grid.WidthInCells/RegionView.Edge);
            }
            internal void Invalidate(int cell,int layers){
                if(areas.Count==0 || !Grid.IsValidCell(cell))return;
                Region r;
                if(areas.TryGetValue(Key(cell),out r))r.Dirty(layers);
            }
            private bool publishing,forceRead;
            private float now;
            private double clock;
            internal long ReusedBuildings,ReusedItems,ReusedLife,Refreshes;
            internal void StartRegions(bool audit){
                now=Time.realtimeSinceStartup;
                clock=GameClock.Instance.GetTimeAsDouble();
                forceRead=audit;publishing=true;
            }
            internal void EndRegions(){publishing=false;}
            private void Track(Source s,SceneEntry row,int layer){
                if(!publishing || !Grid.IsValidCell(row.Cell))return;
                long k=Key(row.Cell);
                Region region;
                if(!areas.TryGetValue(k,out region))areas.Add(k,region=new Region());
                s.Area=region;s.Layer=layer;s.Stamp=region.Version(layer);
                s.SeenAt=now;s.Tick=clock;s.World=Grid.WorldIdx[row.Cell];
                s.Checks=0;Refreshes++;
            }
            private bool Fresh(Source s){
                return !forceRead && s.Area!=null && s.Stamp==s.Area.Version(s.Layer)
                    && s.Checks++<11 && now-s.SeenAt<60;
            }
            private bool UseLife(Source s,WorldContainer world,List<SceneEntry> rows,int layers){
                var row=s.Living;
                if(row==null || !publishing)return false;
                if((layers&LayerOf(row))==0)return true;
                var obj=s.Object;
                if(!obj.activeInHierarchy || obj.HasTag(GameTags.Stored))return false;
                int cell=Grid.PosToCell(obj);
                if(!InWorld(world,cell) || obj.GetMyWorldId()!=world.id)return true;
                if(s.World!=world.id || !Fresh(s))return false;
                if(cell!=row.Cell){
                    if(Key(cell)!=Key(row.Cell)){s.Area.Dirty(Life);Invalidate(cell,Life);return false;}
                    row.Cell=cell;
                }
                // Moving within an unchanged region need not repeat root classification.
                // Read ages, fertility, mutations and amounts every time simulation advances.
                if(clock!=s.Tick){SampleLifeRow(row,obj);s.Tick=clock;}
                var pos=obj.transform.position;
                row.X=pos.x;row.Y=pos.y;
                row.Pose=SampleDisplay(obj,row.Kind,null,false);
                rows.Add(row);ReusedLife++;return true;
            }
            internal sealed partial class HotRow {
                private Deconstructable pending;
                private KAnimGraphTileVisualizer visual;
                private bool simple;
                internal SceneEntry Entry {get{return row;}}
                internal void BindRegion(){
                    if(IsLoose){simple=row.Items[0].Unit==null;return;}
                    if(building==null || !PassiveStructure(building.Def) || row.Device==null ||
                        row.Device.Custom!=null || ports!=null || button!=null || stores!=null || toggle!=null)return;
                    pending=source.Object.GetComponent<Deconstructable>();
                    visual=source.Object.GetComponent<KAnimGraphTileVisualizer>();
                    simple=pending!=null;
                }
                internal bool TryRegion(WorldContainer world,List<SceneEntry> rows){
                    if(!simple || dirty || row.Pending!=null || material==null || !source.Object.activeInHierarchy)return false;
                    var obj=source.Object;
                    if(IsLoose){
                        if(ore==null || ore.objectLayerListItem==null || obj.HasTag(GameTags.Garbage) ||
                            obj.HasTag(GameTags.Stored) || material.Mass<=0 || material.ElementID!=row.Items[0].Element)return false;
                        var pos=obj.transform.position;
                        if(pos.x!=row.X || pos.y!=row.Y || Grid.PosToCell(obj)!=row.Cell || obj.GetMyWorldId()!=world.id)return false;
                        var item=row.Items[0];
                        item.Mass=material.Mass;item.Temp=Heat381.Read(material);item.Disease=material.DiseaseIdx;item.Count=material.DiseaseCount;
                        if(row.Pose!=null)row.Pose=SampleDisplay(obj,row.Kind,null,false);
                        index.ReusedItems++;
                    }else{
                        if(building==null || pending==null || pending.IsMarkedForDeconstruction() ||
                            (int)building.Orientation!=row.Rotation || Grid.PosToCell(obj)!=row.Cell)return false;
                        if(row.Links.HasValue){
                            if(visual==null || visual.ConnectionManager==null)return false;
                            row.Links=(int)visual.ConnectionManager.GetConnections(row.Cell,true);
                        }
                        // Flows, damage and temperatures can change without structural events.
                        if(pipe!=null)RefreshPipe(row.Device);
                        CaptureHealth(row.Device,hp);row.Temp=Heat381.Read(material);
                        index.ReusedBuildings++;
                    }
                    rows.Add(row);return true;
                }
            }
        }
    }
 }
}