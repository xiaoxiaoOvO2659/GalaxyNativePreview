using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class PairRoom {
        private bool patching;
        private static readonly int[] bridgeLayers={(int)ObjectLayer.LiquidConduitConnection,(int)ObjectLayer.GasConduitConnection,(int)ObjectLayer.SolidConduitConnection};
        // Only the native anchors in the named cells are authoritative for this patch.
        // In particular a footprint passing through one of these cells is not an anchor.
        private static IEnumerable<SaveLoadRoot> CellRoots(HashSet<int> cells,int mask){
            var seen=new HashSet<GameObject>();
            foreach(int cell in cells){
                if((mask&Goods)!=0){
                    var head=Grid.Objects[cell,(int)ObjectLayer.Pickupables];
                    var pickup=head==null?null:head.GetComponent<Pickupable>();
                    var it=pickup==null?null:pickup.objectLayerListItem;
                    while(it!=null){
                        var obj=it.gameObject;it=it.nextItem;
                        if(obj==null || !seen.Add(obj))break;
                        if(obj.HasTag(GameTags.Stored))continue;
                        var root=obj.GetComponent<SaveLoadRoot>();
                        if(root!=null)yield return root;
                    }
                }
                if((mask&(Structures|Networks|Goods))==0)continue;
                // Conduit bridges occupy their two ports, not their transform cell.
                // Only publish a neighbour whose actual anchor is in this patch.
                if((mask&Networks)!=0){
                    for(int dir=0;dir<4;dir++){
                        int port=cell+(dir==0?1:dir==1?-1:dir==2?Grid.WidthInCells:-Grid.WidthInCells);
                        if(!Grid.IsValidCell(port) || Grid.WorldIdx[port]!=Grid.WorldIdx[cell])continue;
                        foreach(int layer in bridgeLayers){
                            var obj=Grid.Objects[port,layer];
                            if(obj==null || Grid.PosToCell(obj)!=cell || !seen.Add(obj))continue;
                            if(obj.GetComponent<BuildingComplete>()==null && obj.GetComponent<BuildingUnderConstruction>()==null)continue;
                            var root=obj.GetComponent<SaveLoadRoot>();
                            if(root!=null)yield return root;
                        }
                    }
                }
                for(int layer=0;layer<(int)ObjectLayer.NumLayers;layer++){
                    if(layer==(int)ObjectLayer.Pickupables || layer==(int)ObjectLayer.DigPlacer)continue;
                    var obj=Grid.Objects[cell,layer];
                    if(obj==null || Grid.PosToCell(obj)!=cell || !seen.Add(obj))continue;
                    if(obj.GetComponent<BuildingComplete>()==null && obj.GetComponent<BuildingUnderConstruction>()==null)continue;
                    var root=obj.GetComponent<SaveLoadRoot>();
                    if(root!=null)yield return root;
                }
            }
        }
        internal byte[] ChangeBytes(int id,int layers,HashSet<int> cells){
            var world=ClusterManager.Instance.GetWorld(id);
            if(!LocalPlanet(id) || world==null || world.IsModuleInterior)throw new IOException("无权发布实时变更");
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write((byte)cells.Count);
                foreach(int c in cells){
                    if(!InWorld(world,c))throw new IOException("实时变更越界");
                    w.Write(c);
                    bool removed=(layers&SolidLayer)!=0 && !Grid.Element[c].IsSolid && (layers&Fluid)==0;
                    bool grid=(removed || (layers&(Grid.Element[c].IsSolid?SolidLayer:Fluid))!=0) && !Grid.Foundation[c];
                    w.Write(grid);if(!grid)continue;
                    w.Write(Grid.Visible[c]);w.Write((int)(removed?SimHashes.Vacuum:Grid.Element[c].id));w.Write(removed?0f:Grid.Mass[c]);
                    if((layers&Detail)!=0){
                        w.Write(removed?0f:Grid.Temperature[c]);w.Write(removed?(byte)255:Grid.DiseaseIdx[c]);w.Write(removed?0:Grid.DiseaseCount[c]);
                    }
                }
                var rows=(layers&SceneBits)==0?new List<SceneEntry>():ReadLayers(world,false,false,null,false,layers,cells);
                if((layers&Goods)==0)for(int j=0;j<rows.Count;j++)rows[j]=rows[j].WithoutStock();
                long at=s.Position;w.Write(0);WriteRows(w,rows);
                s.Position=at;w.Write((int)(s.Length-at-4));return s.ToArray();
            }
        }
        // A live patch can span multiple frames. Its publisher is independent
        // of the most recently decoded planet snapshot.
        private int liveSeat=-1,liveWorld=-1,liveCells;
        private WorldContainer LiveTarget(int seat,int id){
            if(four==null || four.Codec!=this || ReplicaActive115 || move!=null || four.Disputed(id) ||
                SeatOf(replica,id)!=seat || !PeerPlanet(replica,id) || !binding.IsCrewless(id))
                throw new IOException("实时更新目标归属异常");
            var world=ClusterManager.Instance.GetWorld(id);
            if(world==null || !world.IsDiscovered || world.IsModuleInterior || Components.LiveMinionIdentities.GetWorldItems(id).Count!=0)
                throw new IOException("禁止覆盖本地模拟星球");
            return world;
        }
        private void TickLiveChange(){
            if(liveSeat<0){TickScene();return;}
            if(!patching || LiveTarget(liveSeat,liveWorld)!=destination)throw new IOException("实时更新目标归属异常");
            TickScene();
            if(staged!=null)return;
            int world=liveWorld;
            liveSeat=liveWorld=-1;
            four.AppliedLiveChange(world,liveCells);
        }
        internal bool TryRecoverLiveChange(Exception error){
            if(liveSeat<0 || four==null || four.Codec!=this || ReplicaActive115 || move!=null || !ViewFault(error))return false;
            int seat=liveSeat,id=liveWorld;
            liveSeat=liveWorld=-1;
            staged=null;patching=false;stageCursor=0;
            ViewWarning("events W"+id,error);
            four.Correct(seat,id);
            return true;
        }
        internal int BeginChanges(int seat,int id,int layers,byte[] data){
            if(FourStaged)throw new IOException("实时更新目标归属异常");
            var world=LiveTarget(seat,id);
            using(var r=new BinaryReader(new MemoryStream(data,false))){
                var cells=new HashSet<int>();var raw=new List<UpdateCell>();var reveal=new List<byte>();
                int count=r.ReadByte();
                if(count<1 || count>16)throw new IOException("实时格子数量异常");
                for(int j=0;j<count;j++){
                    int c=r.ReadInt32();
                    if(!InWorld(world,c) || !cells.Add(c))throw new IOException("实时格子重复或越界");
                    if(!r.ReadBoolean())continue;
                    reveal.Add(r.ReadByte());
                    var u=new UpdateCell{Cell=c,Element=(SimHashes)r.ReadInt32(),Mass=r.ReadSingle()};
                    var element=ElementLoader.FindElementByHash(u.Element);
                    if(!Element127(element)){
                        if((layers&Detail)!=0){r.ReadSingle();r.ReadByte();r.ReadInt32();}
                        reveal.RemoveAt(reveal.Count-1);SkipView(u.Element.ToString());continue;
                    }
                    if(((layers&(element.IsSolid?SolidLayer:Fluid))==0 &&
                        !(u.Element==SimHashes.Vacuum && u.Mass==0 && (layers&SolidLayer)!=0)) || !(u.Mass>=0 && u.Mass<=float.MaxValue))
                        throw new IOException("实时物质异常");
                    if((layers&Detail)!=0){
                        u.Temperature=r.ReadSingle();u.Disease=r.ReadByte();u.DiseaseCount=r.ReadInt32();
                    }else if(Grid.Element[c].id==u.Element && Grid.Temperature[c]>0){
                        u.Temperature=Grid.Temperature[c];u.Disease=Grid.DiseaseIdx[c];u.DiseaseCount=Grid.DiseaseCount[c];
                    }else{u.Temperature=element.defaultValues.temperature;u.Disease=255;}
                    if(!Heat381.Valid(u.Temperature))u.Temperature=Heat381.Matter(u.Temperature,u.Element,u.Mass,Grid.Element[c].id==u.Element?Grid.Temperature[c]:0f);
                    if(u.DiseaseCount<0 ||
                        (u.Disease!=255 && u.Disease>=Db.Get().Diseases.resources.Count))throw new IOException("实时物质数值异常");
                    raw.Add(u);
                }
                var rows=DecodeScene(world,r);
                if(r.BaseStream.Position!=r.BaseStream.Length || rows.Any(e=>!cells.Contains(e.Cell) || (LayerOf(e)&layers)==0))
                    throw new IOException("实时变更对象与请求不符");
                liveSeat=seat;liveWorld=id;liveCells=count;
                destination=world;
                if((layers&SceneBits)!=0){
                    if((layers&Structures)!=0)PatchPods(id,rows,cells);
                    StageLayers(rows,layers,cells);
                    if(!staged.Any() && stageAt<=Time.realtimeSinceStartup){staged=null;patching=false;}
                    else if(stageAt<=Time.realtimeSinceStartup)TickScene();
                }
                for(int j=0;j<raw.Count;j++){
                    var u=raw[j];int c=u.Cell;
                    if(reveal[j]>Grid.Visible[c])Grid.Visible[c]=reveal[j];
                    if((layers&Fluid)==0 && u.Element==SimHashes.Vacuum && !Grid.Element[c].IsSolid)continue;
                    if(!Grid.Foundation[c] && (Grid.Element[c].id!=u.Element || Grid.Mass[c]!=u.Mass ||
                        Grid.Temperature[c]!=u.Temperature || Grid.DiseaseIdx[c]!=u.Disease || Grid.DiseaseCount[c]!=u.DiseaseCount)){
                        if(!Grid.Element[c].IsSolid || !ElementLoader.FindElementByHash(u.Element).IsSolid)Grid.Damage[c]=0;
                        SimMessages.ReplaceElement(c,u.Element,null,u.Mass,u.Temperature,u.Disease,u.DiseaseCount);
                    }
                }
                if(staged!=null)return 0;
                liveSeat=liveWorld=-1;
                return count;
            }
        }
    }
 }
}
