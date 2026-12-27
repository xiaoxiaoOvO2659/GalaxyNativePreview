using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Keep ONI's drag, preview, corner insertion, backtracking and release cleanup.
    // Redirect only its committing step, before changes to either utility grid.
    [HarmonyPatch(typeof(BaseUtilityBuildTool),"BuildPath")]
    private static class AssistUtilityPath {
        private static readonly Type Node=AccessTools.Inner(typeof(BaseUtilityBuildTool),"PathNode");
        private static readonly FieldInfo NodeCell=Node==null?null:AccessTools.Field(Node,"cell");
        private static readonly FieldInfo NodeValid=Node==null?null:AccessTools.Field(Node,"valid");

        private static bool Prefix(IList ___path,BuildingDef ___def,IList<Tag> ___selectedElements){
            bool remote=InspectingSubscription();
            if(four==null)return !remote;
            if(___path==null || NodeCell==null || NodeValid==null)return !remote;
            try{
                // A world change may arrive while dragging. Never release a path
                // started over a replica into the native writer of another world.
                int world=ClusterManager.Instance.activeWorldId;
                foreach(object node in ___path){
                    int cell=(int)NodeCell.GetValue(node);
                    if(!Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=world)return false;
                }
                if(!remote)return true;
                if(!Assisting() || ___def==null || ___selectedElements==null)return false;
                int previous=Grid.InvalidCell;
                foreach(object node in ___path){
                    int cell=(int)NodeCell.GetValue(node);
                    if(!(bool)NodeValid.GetValue(node) || !ProtectedCell(cell)){
                        previous=Grid.InvalidCell;
                        continue;
                    }
                    int edge=previous==Grid.InvalidCell?0:(int)UtilityConnectionsExtensions.DirectionFromToCell(cell,previous);
                    four.AskBlueprint(cell,___def,___selectedElements,Orientation.Neutral,edge);
                    previous=cell;
                }
            }catch(Exception e){Debug.LogWarning("[GT Assist] utility path "+e.Message);}
            return false;
        }
    }

    private static KAnimGraphTileVisualizer PipeAt368(int cell,BuildingDef def,IUtilityNetworkMgr mgr,bool planned=false){
        var layer=planned?def.ReplacementLayer:def.TileLayer;
        if(layer==ObjectLayer.NumLayers)return null;
        var obj=Grid.Objects[cell,(int)layer];
        if(obj==null)return null;
        var vis=obj.GetComponent<KAnimGraphTileVisualizer>();
        var b=obj.GetComponent<Building>();
        return vis!=null && b!=null && b.Def!=null && b.Def.TileLayer==def.TileLayer && b.GetCell()==cell &&
            ReferenceEquals(vis.ConnectionManager,mgr)?vis:null;
    }

    private static bool MatchPipe368(KAnimGraphTileVisualizer vis,BuildingDef def,Tag primary){
        var material=vis.GetComponent<PrimaryElement>();
        return vis.GetComponent<Building>().Def==def && material!=null && material.Element!=null && material.Element.tag==primary;
    }

    private static bool PlanPipe368(int cell,BuildingDef def,IList<Tag> materials,KAnimGraphTileVisualizer vis,IUtilityNetworkMgr mgr){
        if(def.ReplacementLayer!=ObjectLayer.NumLayers && def.IsReplacementLayerOccupied(cell)){
            var pending=PipeAt368(cell,def,mgr,true);
            return pending!=null && MatchPipe368(pending,def,materials[0]);
        }
        if(MatchPipe368(vis,def,materials[0]))return true;
        var old=vis.GetComponent<BuildingComplete>();
        var remove=vis.GetComponent<Deconstructable>();
        var world=ClusterManager.Instance.GetWorld(Grid.WorldIdx[cell]);
        var pos=Grid.CellToPosCBC(cell,Grid.SceneLayer.Building);
        if(old==null || old.Def.WidthInCells!=1 || old.Def.HeightInCells!=1 ||
           def.ReplacementLayer==ObjectLayer.NumLayers || old.Def.ReplacementLayer!=def.ReplacementLayer ||
           def.GetReplacementCandidate(cell)!=vis.gameObject || (def.ReplacementTags!=null && !def.CanReplace(vis.gameObject)) ||
           remove==null || !remove.allowDeconstruction || remove.IsMarkedForDeconstruction() ||
           world==null || !def.MaterialsAvailable(materials,world) || !def.IsValidBuildLocation(null,pos,Orientation.Neutral))return false;
        // ONI's replacement work order retains the original line until completion.
        // TryReplaceTile toggles the shared prefab flag while instantiating.
        var template=def.BuildingUnderConstruction.GetComponent<Constructable>();
        if(template==null || template.IsReplacementTile)return false;
        var mask=vis.Connections | mgr.GetConnections(cell,false);
        GameObject obj;
        try{obj=def.TryReplaceTile(null,pos,Orientation.Neutral,materials);}
        finally{template.IsReplacementTile=false;}
        if(obj==null)return false;
        Grid.Objects[cell,(int)def.ReplacementLayer]=obj;
        obj.GetComponent<KAnimGraphTileVisualizer>().Connections=mask;
        SetPriority(obj,5);
        return true;
    }

    private static void ConnectPipe368(int cell,BuildingDef def,KAnimGraphTileVisualizer vis,IUtilityNetworkMgr mgr){
        var mask=vis.Connections | mgr.GetConnections(cell,false);
        vis.UpdateConnections(mask);
        // A later path node may add another edge before the replacement spawns.
        var pending=PipeAt368(cell,def,mgr,true);
        if(pending!=null)pending.Connections=mask;
    }

    // Every order describes one path node and at most one edge to its predecessor.
    // This survives packet and frame boundaries without retaining a global last cell.
    private static bool PlacePipe368(int cell,BuildingDef def,IList<Tag> materials,int connection){
        if(materials==null || materials.Count==0 || !Grid.IsValidBuildingCell(cell) || ProtectedCell(cell) || Grid.Visible[cell]==0 ||
            def.TileLayer==ObjectLayer.NumLayers || def.WidthInCells!=1 || def.HeightInCells!=1 ||
            (connection!=0 && connection!=1 && connection!=2 && connection!=4 && connection!=8))return false;
        var prefab=def.BuildingUnderConstruction.GetComponent<KAnimGraphTileVisualizer>();
        if(prefab==null || prefab.ConnectionManager==null)return false;
        var mgr=prefab.ConnectionManager;
        var direction=(UtilityConnections)connection;
        int other=Grid.InvalidCell;
        KAnimGraphTileVisualizer neighbor=null;
        if(connection!=0){
            other=direction.CellInDirection(cell);
            if(!Grid.IsValidBuildingCell(other) || Grid.WorldIdx[other]!=Grid.WorldIdx[cell] ||
                Grid.Visible[other]==0 || ProtectedCell(other) ||
                (Math.Abs(other-cell)==1 && Grid.CellToXY(cell).y!=Grid.CellToXY(other).y))return false;
            neighbor=PipeAt368(other,def,mgr);
            string reason;
            if(neighbor!=null && (!mgr.CanAddConnection(direction,cell,false,out reason) ||
                !mgr.CanAddConnection(direction.InverseDirection(),other,false,out reason)))return false;
        }
        var vis=PipeAt368(cell,def,mgr);
        if(vis==null){
            // An occupied tile of a different kind must not be overwritten.
            var world=ClusterManager.Instance.GetWorld(Grid.WorldIdx[cell]);
            if(world==null || Grid.Objects[cell,(int)def.TileLayer]!=null || !def.MaterialsAvailable(materials,world))return false;
            var obj=def.TryPlace(null,Grid.CellToPosCBC(cell,Grid.SceneLayer.Building),Orientation.Neutral,materials,null,false);
            if(obj==null)return false;
            SetPriority(obj,5);
            vis=obj.GetComponent<KAnimGraphTileVisualizer>();
            if(vis==null)return false;
        }else if(!PlanPipe368(cell,def,materials,vis,mgr))return false;
        if(neighbor!=null){
            var back=direction.InverseDirection();
            mgr.AddConnection(direction,cell,false);
            mgr.AddConnection(back,other,false);
            // Update both serialized masks, including the already-constructed
            // endpoint. The manager decides when a planned edge becomes physical.
            ConnectPipe368(cell,def,vis,mgr);
            ConnectPipe368(other,def,neighbor,mgr);
            MarkChange(other,Networks);
        }
        MarkChange(cell,Networks);
        TileVisualizer.RefreshCell(cell,def.TileLayer,def.ReplacementLayer);
        return true;
    }
 }
}
