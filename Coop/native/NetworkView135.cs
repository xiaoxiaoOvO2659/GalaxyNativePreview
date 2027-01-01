using System;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
public sealed partial class NativeMod {
    // The scissors normally look up Grid.Objects. Supply only the visible snapshot edges.
    [HarmonyLib.HarmonyPatch(typeof(DisconnectTool),"RunOnRegion")]
    private static class PreviewCut135 {
        private static void Postfix(DisconnectTool __instance,Vector3 __0,Vector3 __1,Action<int,GameObject,IHaveUtilityNetworkMgr,UtilityConnections> __2){
            if(four==null || __2==null || !InspectingSubscription() || !Assisting())return;
            try{
                Vector2 lo=Vector2.Min(__0,__1);
                Vector2 hi=Vector2.Max(__0,__1);
                four.Codec.CutLines135(__instance,lo,hi,__2);
            }catch(Exception ex){PairRoom.ViewWarning("network tool",ex);}
        }
    }
    private sealed partial class PairRoom {
        internal void CutLines135(DisconnectTool tool,Vector2 lo,Vector2 hi,Action<int,GameObject,IHaveUtilityNetworkMgr,UtilityConnections> action){
            Dictionary<long,Line135> map;
            if(!lines135.TryGetValue(ClusterManager.Instance.activeWorldId,out map))return;
            bool commit=action.Method.Name.Contains("DisconnectCellsAction");
            int sent=0;
            foreach(var line in map.Values){
                if(line.Bits<=0 || line.Def.TileLayer==ObjectLayer.NumLayers)continue;
                int cell=line.Cell,x=cell%Grid.WidthInCells,y=cell/Grid.WidthInCells;
                if(x<(int)lo.x || x>(int)hi.x || y<(int)lo.y || y>(int)hi.y || !Grid.IsVisible(cell) || !ProtectedCell(cell))continue;
                int bits=line.Bits & ((x>(int)lo.x?1:0)|(x<(int)hi.x?2:0)|(y<(int)hi.y?4:0)|(y>(int)lo.y?8:0));
                if(bits==0 || Grid.Objects[cell,(int)line.Def.TileLayer]!=null ||
                    !tool.IsActiveLayer(tool.GetFilterLayerFromGameObject(line.Def.BuildingComplete)))continue;
                var prefab=line.Def.BuildingComplete;
                var provider=prefab.GetComponent<IHaveUtilityNetworkMgr>();
                if(provider==null)continue;
                if(action.Method.Name=="VisualizeAction")action(cell,prefab,provider,(UtilityConnections)bits);
                else if(commit){four.RequestCut107(cell,line.Def,(UtilityConnections)bits);sent++;}
            }
            if(commit)Debug.Log("[Galaxy View] cut edges="+sent+" region="+lo+".."+hi);
        }
        // Pure visual records. Never retain an inventory, prefab instance, or a flow handle.
        private struct Line135 {
            internal BuildingDef Def;
            internal int Cell,Bits,Clip,Rotation;
            internal float X,Y;
            internal bool Plan;
            internal SimHashes Element;
            internal float Mass,Temp,ContentTemp;
        }
        private sealed class Drawing135 {
            internal GameObject Root;
            internal Line135 Line;
        }
        private readonly Dictionary<int,Dictionary<long,Line135>> lines135=new Dictionary<int,Dictionary<long,Line135>>();
        private readonly Dictionary<long,Drawing135> drawn135=new Dictionary<long,Drawing135>();
        private readonly HashSet<long> keep135=new HashSet<long>();
        private readonly List<long> drop135=new List<long>();
        private int visible135=-1;
        private HashedString mode135;
        private float next135;
        private static bool IsLine135(SceneEntry e){
            return e.Kind=="building" && BuildingLayer(DefFor(e.Tag))==Networks;
        }
        private void StoreLines135(int world,List<SceneEntry> rows,HashSet<int> cells){
            Dictionary<long,Line135> map;
            if(cells==null || !lines135.TryGetValue(world,out map))map=new Dictionary<long,Line135>();
            else{
                drop135.Clear();
                foreach(var kv in map)if(cells.Contains(kv.Value.Cell))drop135.Add(kv.Key);
                foreach(long key in drop135)map.Remove(key);
            }
            Exception fault=null;
            foreach(var row in rows){
                if(!IsLine135(row))continue;
                try{
                    var def=DefFor(row.Tag);
                    var stock=row.Device==null?null:row.Device.Pipe??row.Device.Rail;
                    bool plan=IsSite(row);
                    long key=((long)row.Cell<<16) | ((long)def.ObjectLayer<<1) | (plan?1L:0L);
                    int bits=row.Links??-1;
                    if(bits< -1 || bits>15)throw new ArgumentException("Invalid utility connections");
                    map[key]=new Line135{Def=def,Cell=row.Cell,Plan=plan,Bits=bits,Rotation=row.Rotation,
                        Clip=row.Pose==null?0:row.Pose.Clip,X=row.X,Y=row.Y,
                        Element=stock==null?SimHashes.Vacuum:stock.Element,Temp=row.Temp,ContentTemp=stock==null?0:stock.Temp,Mass=stock==null?0:stock.Mass};
                }catch(Exception ex){if(!ViewFault(ex))throw;fault=ex;}
            }
            lines135[world]=map;
            next135=0;
            if(fault!=null)ViewWarning("network W"+world,fault);
        }
        private void Release135(GameObject go){
            Reveal144(go);
            if(go==null)return;
            go.SetActive(false);UnityEngine.Object.Destroy(go);
        }
        private void ClearLines135(){
            foreach(var view in drawn135.Values)Release135(view.Root);
            packetCount135=0;drawn135.Clear();visible135=-1;next135=0;
        }
        private void ForgetLines135(int world){
            lines135.Remove(world);
            if(visible135==world)ClearLines135();
        }
        private GameObject DrawLine135(Line135 line,bool overlay){
            var prefab=line.Plan?line.Def.BuildingUnderConstruction:line.Def.BuildingComplete;
            var src=prefab.GetComponent<KBatchedAnimController>();
            if(src==null)return null;
            var go=new GameObject("GT network preview");
            try{
                go.SetActive(false);
                go.layer=overlay?LayerMask.NameToLayer("MaskedOverlay"):prefab.layer;
                go.AddComponent<ViewBuilding136>().Def=line.Def;
                var a=go.AddComponent<KBatchedAnimController>();
                a.AnimFiles=src.AnimFiles;a.randomiseLoopedOffset=false;a.initialAnim=null;
                a.sceneLayer=overlay?Grid.SceneLayer.FXFront:src.sceneLayer;
                a.fgLayer=overlay?Grid.SceneLayer.FXFront2:src.fgLayer;
                a.animScale=src.animScale;a.animWidth=src.animWidth;a.animHeight=src.animHeight;
                a.Offset=src.Offset;
                go.transform.SetPosition(new Vector3(line.X,line.Y,Grid.GetLayerZ(a.sceneLayer)));
                ViewTile136 tile=null;
                if(line.Bits>=0 && !line.Plan){
                    var source=prefab.GetComponent<KAnimGraphTileVisualizer>();
                    if(source!=null){
                        tile=go.AddComponent<ViewTile136>();
                        tile.skipCleanup=true;
                        tile.connectionManager=new ViewConnections136{Names=source.ConnectionManager??Game.Instance.liquidConduitSystem,Bits=(UtilityConnections)line.Bits};
                    }
                }
                go.SetActive(true);
                var rot=(Orientation)line.Rotation;
                Align145(a,prefab,line.Def,rot);
                a.FlipX=rot==Orientation.FlipH;a.FlipY=rot==Orientation.FlipV;
                if(rot==Orientation.R90 || rot==Orientation.R180 || rot==Orientation.R270)
                    a.Rotation=rot==Orientation.R90?-90:rot==Orientation.R180?180:90;
                if(overlay){
                    a.SetLayer(go.layer);
                    var layer=line.Def.ObjectLayer;
                    if(layer==ObjectLayer.SolidConduit)a.TintColour=new Color32(201,201,201,0);
                    if(layer==ObjectLayer.LiquidConduit || layer==ObjectLayer.GasConduit){
                        var vis=layer==ObjectLayer.LiquidConduit?Game.Instance.liquidConduitVisInfo:Game.Instance.gasConduitVisInfo;
                        float k=line.Def.ThermalConductivity;
                        a.TintColour=GlobalAssets.Instance.colorSet.GetColorByName(k==1f?vis.overlayTintName:k<1f?vis.overlayInsulatedTintName:vis.overlayRadiantTintName);
                    }
                }
                var clip=new HashedString(line.Clip);
                if(line.Bits>=0){
                    var graph=prefab.GetComponent<KAnimGraphTileVisualizer>();
                    var bits=(UtilityConnections)line.Bits;
                    var name=graph!=null && graph.ConnectionManager!=null?graph.ConnectionManager.GetVisualizerString(bits):
                        Game.Instance.liquidConduitSystem.GetVisualizerString(bits);
                    if(line.Plan && a.HasAnimation(name+"_place"))name+="_place";
                    if(a.HasAnimation(name))clip=new HashedString(name);
                }
                if(!clip.IsValid || !a.HasAnimation(clip))clip=new HashedString(src.initialAnim??"idle");
                if(!a.HasAnimation(clip))clip=new HashedString("off");
                if(!a.HasAnimation(clip))clip=new HashedString("idle");
                if(!a.HasAnimation(clip))clip=new HashedString("ui");
                if(a.HasAnimation(clip))a.Play(clip,KAnim.PlayMode.Paused);
                if(tile!=null)tile.Refresh();
                a.UpdateAnim(0);
                if(a.HasAnimation(clip))Cover144(go,line.Def,line.Cell,line.Rotation,line.Plan);

                return go;
            }catch{Release135(go);throw;}
        }
        private void UpdateLines135(int id){
            try{
                Dictionary<long,Line135> map;
                if(id<0 || !lines135.TryGetValue(id,out map)){
                    if(visible135>=0)ClearLines135();
                    return;
                }
                var mode=OverlayScreen.Instance.GetMode();
                if(visible135!=id || mode135!=mode){ClearLines135();mode135=mode;visible135=id;}
                if(packetCount135>0)nativePackets.Render();
                if(Time.unscaledTime<next135)return;
                next135=Time.unscaledTime+.15f;
                var cam=CameraController.Instance.baseCamera;
                var center=cam.transform.position;
                float height=cam.orthographicSize+3,width=cam.orthographicSize*cam.aspect+3;
                keep135.Clear();
                int budget=96;
                Exception error=null;
                foreach(var pair in map){
                    var line=pair.Value;
                    if(Math.Abs(line.X-center.x)>width || Math.Abs(line.Y-center.y)>height || Grid.Visible[line.Cell]==0)continue;
                    bool overlay=mode==line.Def.ViewMode && mode.IsValid;
                    if(!overlay && (mode==OverlayModes.LiquidConduits.ID || mode==OverlayModes.GasConduits.ID ||
                        mode==OverlayModes.SolidConveyor.ID || mode==OverlayModes.Power.ID || mode==OverlayModes.Logic.ID))continue;
                    Drawing135 view;
                    if(drawn135.TryGetValue(pair.Key,out view)){
                        var old=view.Line;
                        if(view.Root!=null && old.Def==line.Def && old.Bits==line.Bits && old.Clip==line.Clip && old.Rotation==line.Rotation &&
                           old.X==line.X && old.Y==line.Y){
                            view.Line=line;
                            keep135.Add(pair.Key);continue;
                        }
                        Release135(view.Root);drawn135.Remove(pair.Key);
                    }
                    if(budget--<=0){next135=0;continue;}
                    try{
                        drawn135.Add(pair.Key,new Drawing135{Line=line,Root=DrawLine135(line,overlay)});
                        keep135.Add(pair.Key);
                    }catch(Exception ex){if(!ViewFault(ex))throw;error=ex;}
                }
                drop135.Clear();
                foreach(var pair in drawn135)if(!keep135.Contains(pair.Key))drop135.Add(pair.Key);
                foreach(long key in drop135){Release135(drawn135[key].Root);drawn135.Remove(key);}
                try{Packets135();}catch(Exception ex){if(!ViewFault(ex))throw;error=ex;}
                if(error!=null)ViewWarning("network W"+id,error);
            }catch(Exception ex){
                if(!ViewFault(ex))throw;
                ClearLines135();visible135=id;next135=Time.unscaledTime+2;
                ViewWarning("network W"+id,ex);
            }
        }
    }
}
}
