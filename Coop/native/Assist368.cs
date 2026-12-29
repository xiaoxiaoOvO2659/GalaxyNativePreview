using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        // Do not depend on the peer's prefabs being registered in the same order.
        // Only names cross the wire. Never construct a Tag from network input.
        private static string Name368(string name){
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(name));
        }
        internal void AskBlueprint(int cell,BuildingDef def,IList<Tag> materials,Orientation orientation,int connection){
            WorldCell t;
            if(def==null || materials==null || materials.Count==0 || !TryTarget(cell,out t) || !CanAssist(t.World))return;
            var p=hosts[SeatOf(Mark,t.World)];
            if(!p.Extended){
                if(connection==-1 && orientation==Orientation.Neutral && materials.Count==1)AskWork(cell,def,materials[0]);
                else Tip("对方需更新到 0.3.68 才能接收此蓝图","This plan requires 0.3.68 on the other end.");
                return;
            }
            var entry=new StringBuilder("B,");
            entry.Append(t.X).Append(',').Append(t.Y).Append(',').Append(Name368(def.PrefabID))
                .Append(',').Append((int)orientation).Append(',').Append(connection);
            foreach(Tag tag in materials){
                if(!tag.IsValid || string.IsNullOrEmpty(tag.Name))return;
                entry.Append(',').Append(Name368(tag.Name));
            }
            if(entry.Length>7999){Tip("此蓝图过大，未发送","Blueprint too large to send.");return;}
            QueueOrder(p,entry.ToString(),cell,2,def,orientation,connection);
        }
        private static bool Rotation368(BuildingDef def,Orientation o){
            if(o==Orientation.Neutral || o==def.InitialOrientation)return o!=Orientation.NumRotations;
            switch(def.PermittedRotations){
                case PermittedRotations.FlipH:return o==Orientation.FlipH;
                case PermittedRotations.FlipV:return o==Orientation.FlipV;
                case PermittedRotations.R90:return o==Orientation.R90;
                case PermittedRotations.R360:return o==Orientation.R90 || o==Orientation.R180 || o==Orientation.R270;
                default:return false;
            }
        }
        private bool Build368(int world,string entry){
            var a=entry.Split(',');int x,y,o,link;
            if(a.Length<7 || !int.TryParse(a[1],out x) || !int.TryParse(a[2],out y) ||
               !int.TryParse(a[4],out o) || o<0 || o>(int)Orientation.FlipV || !int.TryParse(a[5],out link) || link< -1)return false;
            int cell=Cell(new WorldCell(world,x,y));
            if(!Grid.IsValidCell(cell) || Grid.Visible[cell]==0 || ProtectedCell(cell))return false;
            string id=Encoding.UTF8.GetString(Convert.FromBase64String(a[3]));
            var def=Assets.GetBuildingDef(id);
            var rotation=(Orientation)o;
            if(def==null || def.PrefabID!=id || def.BuildingComplete==null || def.BuildingUnderConstruction==null ||
                def.BuildingPreview==null || def.MaterialCategory==null || def.MaterialCategory.Length!=a.Length-6 ||
                !OwnerUnlocked(def) || !Rotation368(def,rotation))return false;
            var prefab=def.BuildingComplete.GetComponent<KPrefabID>();
            if(prefab==null || prefab.HasTag(GameTags.RocketInteriorBuilding) ||
                (prefab.HasTag(GameTags.UniquePerWorld) && BuildingInventory.Instance.BuildingCountForWorld_BAD_PERF(def.Tag,world)>0))return false;
            if(prefab.HasTag(GameTags.Telepad))
                foreach(var pad in Components.Telepads.Items)
                    if(pad!=null && Grid.WorldIdx[Grid.PosToCell(pad)]==world)return false;
            foreach(var offset in def.PlacementOffsets){
                var delta=Rotatable.GetRotatedCellOffset(offset,rotation);
                if(!Grid.IsCellOffsetValid(cell,delta))return false;
                int part=Grid.OffsetCell(cell,delta);
                if(!Grid.IsValidBuildingCell(part) || Grid.WorldIdx[part]!=world || Grid.Visible[part]==0)return false;
            }
            var materials=new List<Tag>(a.Length-6);
            for(int j=0;j<def.MaterialCategory.Length;j++){
                string name=Encoding.UTF8.GetString(Convert.FromBase64String(a[6+j]));
                Tag category=def.MaterialCategory[j];
                List<Tag> choices;
                if(!categoryMaterials.TryGetValue(category,out choices))
                    categoryMaterials[category]=choices=MaterialSelector.GetValidMaterials(category);
                foreach(var tag in choices)if(tag.Name==name){materials.Add(tag);break;}
                if(materials.Count!=j+1)return false;
            }
            var primary=ElementLoader.GetElement(materials[0]);
            if(primary==null || primary.disabled)return false;
            if(link>=0)return rotation==Orientation.Neutral && PlacePipe368(cell,def,materials,link);
            if(def.isUtility || !def.MaterialsAvailable(materials,ClusterManager.Instance.GetWorld(world)))return false;
            // Non-sandbox ONI validates placement in TryPlace. Final foundation
            // and construction checks run in the owner's native work system.
            applying=true;
            try{
                var obj=def.TryPlace(def.BuildingPreview,Grid.CellToPosCBC(cell,Grid.SceneLayer.Building),rotation,materials,null,false);
                if(obj==null)return false;
                SetPriority(obj,5);
                return true;
            }finally{applying=false;}
        }
    }
 }
}
