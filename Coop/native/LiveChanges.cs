using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // Native callbacks only mark cells. Inspect their final contents later, on the game thread.
    private static void MarkChange(int cell,int layers){
        if(four!=null && Grid.IsValidCell(cell))four.DirtyCell(cell,layers);
    }
    private static void MarkWork(Component target){
        if(four==null || target==null)return;
        MarkChange(Grid.PosToCell(target.gameObject),Structures|Networks);
    }
    [HarmonyPatch(typeof(SimMessages),"Dig")]
    private static class DigRequest {
        static void Postfix(int __0,bool __3){
            if(!__3 && four!=null && Grid.IsValidCell(__0))four.RememberDig(__0);
        }
    }
    [HarmonyPatch(typeof(WorldDamage),"OnDigComplete")]
    private static class DugCell {
        static void Postfix(int __0){
            if(four!=null && Grid.IsValidCell(__0))four.RememberDig(__0);
        }
    }
    [HarmonyPatch(typeof(WorldDamage),"OnSolidStateChanged")]
    private static class UpdatedSolid {
        static void Postfix(int __0){
            if(four!=null && Grid.IsValidCell(__0))four.SolidUpdated(__0);
        }
    }
    [HarmonyPatch]
    private static class LifeChanges {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
            foreach(var type in new[]{typeof(BuildingUnderConstruction),typeof(BuildingComplete),typeof(Diggable)}){
                yield return AccessTools.DeclaredMethod(type,"OnSpawn");
                yield return AccessTools.DeclaredMethod(type,"OnCleanUp");
            }
        }
        static void Prefix(Component __instance){
            if(four==null)return;
            var plan=__instance as BuildingUnderConstruction;
            var done=__instance as BuildingComplete;
            int mask=plan!=null?PairRoom.BuildingLayer(plan.Def):
                done!=null?PairRoom.BuildingLayer(done.Def):Structures;
            if(done!=null && done.Def!=null && done.Def.IsFoundation)mask|=SolidLayer|Fluid;
            if(__instance is Diggable)mask|=SolidLayer|Fluid;
            MarkChange(Grid.PosToCell(__instance.gameObject),mask);
        }
    }
    [HarmonyPatch(typeof(Workable),"WorkTick")]
    private static class WorkChanges {
        static void Postfix(Workable __instance){
            if(four!=null && (__instance is Constructable || __instance is Deconstructable))MarkWork(__instance);
        }
    }
    [HarmonyPatch(typeof(Deconstructable),"QueueDeconstruction",new Type[]{typeof(bool)})]
    private static class RemovingBuilding {
        static void Postfix(Deconstructable __instance){MarkWork(__instance);}
    }
    [HarmonyPatch]
    private static class LooseChanges {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
            foreach(var name in new[]{"OnSpawn","OnCleanUp","OnStore","OnOreSizeChanged"})
                yield return AccessTools.DeclaredMethod(typeof(Pickupable),name);
        }
        static void Prefix(Pickupable __instance){
            if(four==null || __instance.GetComponent<Health>()!=null || __instance.GetComponent<Storage>()!=null)return;
            MarkChange(__instance.cachedCell,Goods);
            int cell=Grid.PosToCell(__instance.gameObject);
            if(cell!=__instance.cachedCell)MarkChange(cell,Goods);
        }
    }
    [HarmonyPatch(typeof(Pickupable),"OnCellChange")]
    private static class MovedObject {
        static void Prefix(Pickupable __instance){
            if(four==null)return;
            int cell=Grid.PosToCell(__instance.gameObject);
            if(cell==__instance.cachedCell || __instance.GetComponent<Health>()!=null ||
                __instance.GetComponent<Storage>()!=null || __instance.HasTag(GameTags.Stored))return;
            MarkChange(__instance.cachedCell,Goods);MarkChange(cell,Goods);
        }
    }
    [HarmonyPatch]
    private static class BinChanges {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
            yield return AccessTools.DeclaredMethod(typeof(Storage),"Store");
            yield return AccessTools.DeclaredMethod(typeof(Storage),"MakeWorldActive");
            yield return AccessTools.DeclaredMethod(typeof(Storage),"Remove",new[]{typeof(GameObject),typeof(bool)});
        }
        static void Prefix(Storage __instance){
            if(four==null || __instance.GetComponent<Building>()==null)return;
            MarkChange(Grid.PosToCell(__instance.gameObject),Structures|Goods);
        }
    }

    private sealed partial class FourSession {
        private sealed class ChangeSet {
            internal int Version,World,Generation,Layers;
            internal byte[] Data;
        }
        private sealed partial class Pipe {
            internal int Watch=-1,Mask,PeerGeneration,Generation,LocalMask,LocalView=-1,Delivered;
            internal bool Resync;
            internal readonly Dictionary<int,int> DirtyCells=new Dictionary<int,int>();
            internal readonly Queue<int> CellOrder=new Queue<int>();
            internal void ResetCells(){DirtyCells.Clear();CellOrder.Clear();}
            // Keep the oldest dirty cell first. Fill the batch from the same
            // 16x16 sector and layer mask before mixing unrelated updates.
            internal int[] RegionalBatch(int width){
                if(CellOrder.Count<=16)return CellOrder.ToArray();
                int anchor=CellOrder.Peek(),mask=DirtyCells[anchor];
                int x=anchor%width/16,y=anchor/width/16;
                var selected=new int[16];int n=0;
                for(int pass=0;pass<3;pass++){
                    foreach(int cell in CellOrder){
                        int tier=DirtyCells[cell]!=mask?2:cell%width/16==x && cell/width/16==y?0:1;
                        if(tier==pass){selected[n++]=cell;if(n==16)return selected;}
                    }
                }
                Array.Resize(ref selected,n);return selected;
            }
            internal void SentCells(int[] cells){
                foreach(int cell in cells)DirtyCells.Remove(cell);
                int left=CellOrder.Count;
                while(left-->0){int cell=CellOrder.Dequeue();if(DirtyCells.ContainsKey(cell))CellOrder.Enqueue(cell);}
            }
            internal readonly Queue<ChangeSet> Changes=new Queue<ChangeSet>();
            internal float NextBatch;
        }
        internal long ChangeTx,ChangeRx,ChangeBatches,ChangeCells,ChangeResets;
        private int StreamWorld(int seat){
            if(instance==Guid.Empty || damaged || Frozen || change!=null || !Online(seat))return -1;
            var cm=ClusterManager.Instance;
            int id=cm.activeWorldId;
            if(id<0 || SeatOf(Mark,id)!=seat || !ReadOnlyWorld(id) || Views.Rule(id).StreamMask==0)return -1;
            var w=cm.GetWorld(id);
            return w!=null && w.IsDiscovered && !w.IsModuleInterior?id:-1;
        }
        private const int Excavated=SolidLayer|Fluid|Structures|Goods;
        // Native completion may be delivered before the managed Grid has swapped buffers.
        // Sample after the transition, with a bounded delayed read for the other callback order.
        private sealed class PendingDig {internal float Expires,Recheck;}
        private readonly Dictionary<int,PendingDig> digs=new Dictionary<int,PendingDig>();
        private readonly List<int> finishedDigs=new List<int>();
        internal void RememberDig(int c){
            if(instance==Guid.Empty || SeatOf(Mark,Grid.WorldIdx[c])!=me)return;
            if(digs.Count>=1024){DirtyCell(c,Excavated);return;}
            if(!digs.ContainsKey(c))digs[c]=new PendingDig{Expires=Time.realtimeSinceStartup+4f};
            SolidUpdated(c);
        }
        internal void SolidUpdated(int c){
            PendingDig d;
            if(digs.TryGetValue(c,out d) && d.Recheck==0 && !Grid.Solid[c] && !Grid.Element[c].IsSolid){
                DirtyCell(c,Excavated);d.Recheck=Time.realtimeSinceStartup+.25f;
            }
        }
        private void DigTick(){
            if(digs.Count==0)return;
            finishedDigs.Clear();
            float now=Time.realtimeSinceStartup;
            foreach(var kv in digs){
                int c=kv.Key;var d=kv.Value;
                if(!Grid.IsValidCell(c)){finishedDigs.Add(c);continue;}
                if(d.Recheck==0)SolidUpdated(c);
                if(now>=d.Expires || (d.Recheck!=0 && now>=d.Recheck)){
                    finishedDigs.Add(c);DirtyCell(c,Excavated);
                }
            }
            foreach(int c in finishedDigs)digs.Remove(c);
        }
        internal void DirtyCell(int cell,int layers){
            if(Codec!=null && Grid.IsValidCell(cell))Codec.DirtyPublication(cell,layers);
            if(instance==Guid.Empty || damaged || change!=null || recovering || blocked)return;
            int id=Grid.WorldIdx[cell];
            for(int i=0;i<Size;i++){
                var p=links[i];
                if(i==me || p==null || p.Watch!=id || p.Resync || (p.Mask&layers)==0 || SeatOf(Mark,id)!=me)continue;
                int old;
                if(!p.DirtyCells.TryGetValue(cell,out old)){
                    if(p.DirtyCells.Count>=512){p.ResetCells();p.Resync=true;continue;}
                    p.CellOrder.Enqueue(cell);
                }
                p.DirtyCells[cell]=old|(p.Mask&layers);
            }
        }
        private void Follow(int i){
            var p=links[i];
            int id=StreamWorld(i),mask=id<0 || Disputed(id)?0:Views.Rule(id).StreamMask;
            // Keep the last detailed readings until the next scheduled or manual snapshot.
            if((mask&Detail)!=0 && Pressure(i)>0)mask&=~Detail;
            if(p.LocalView==id && p.LocalMask==mask)return;
            p.Generation++;p.LocalView=id;p.LocalMask=mask;p.Changes.Clear();
        }
        private void Correct(int id){
            if(id<0 || SeatOf(Mark,id)==me)return;
            Timer(id).Due=new double[8];nextViewTick=0;ChangeResets++;
        }
        internal byte[] AttachChanges(int i,byte[] body){
            Follow(i);var p=links[i];
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
                w.Write((ushort)0);
                int room=Math.Min(12288,LaneLimit-body.Length-2);
                if(room>=15){
                    w.Write(p.LocalView);w.Write(p.LocalMask);w.Write(p.Generation);
                    if(p.Watch>=0 && CanPublishCrew(p.Watch) && p.Requested>0 && p.ToCapture==null &&
                        (p.Resync || p.DirtyCells.Count>0) && Time.realtimeSinceStartup>=p.NextBatch && room>=256){
                        var cells=p.RegionalBatch(Grid.WidthInCells);
                        byte[] data=null;int layers=0;
                        while(!p.Resync && cells.Length!=0){
                            layers=0;foreach(int cell in cells)layers|=p.DirtyCells[cell];
                            if((layers&3)!=0)layers|=p.Mask&(SolidLayer|Fluid|Detail);
                            if((layers&(Networks|Structures))!=0)layers|=p.Mask&Goods;
                            try{data=Codec.ChangeBytes(p.Watch,layers,new HashSet<int>(cells));}
                            catch(Exception ex){
                                PairRoom.ViewWarning("live capture W"+p.Watch,ex);
                                p.Resync=true;break;
                            }
                            if(data.Length+28<=room)break;
                            if(cells.Length==1){
                                if(room<12288){data=null;break;}
                                p.Resync=true;break;
                            }
                            Array.Resize(ref cells,cells.Length/2);
                        }
                        if(p.Resync || data!=null){
                            w.Write(p.Watch);w.Write(p.PeerGeneration);w.Write(p.Requested);
                            w.Write(p.Resync?0:layers);
                            if(!p.Resync){w.Write(data);p.SentCells(cells);}
                            else{p.Resync=false;p.ResetCells();}
                            p.NextBatch=Time.realtimeSinceStartup+.075f;
                        }
                    }
                }
                int n=(int)s.Length-2;
                if(n>12)ChangeTx+=n-12;
                s.Position=0;w.Write((ushort)n);s.Position=s.Length;w.Write(body);
                return s.ToArray();
            }
        }
        internal void ReceiveChanges(int i,BinaryReader r){
            int n=r.ReadUInt16();
            if(n==0)return;
            if(n>r.BaseStream.Length-r.BaseStream.Position)throw new IOException("实时订阅包不完整");
            long end=r.BaseStream.Position+n;
            try{
                if(n<12 || n>12288)throw new IOException("实时订阅包不完整");
                DecodeChanges(i,r,n);
            }catch(Exception ex){
                PairRoom.ViewWarning("events P"+(i+1),ex);
                links[i].Changes.Clear();Correct(links[i].LocalView);
            }finally{r.BaseStream.Position=end;}
        }
        private void DecodeChanges(int i,BinaryReader r,int n){
            var p=links[i];
            int id=r.ReadInt32(),mask=r.ReadInt32(),generation=r.ReadInt32();
            if(id< -1 || id>254 || mask<0 || mask>63 || generation<0 || (id<0)!=(mask==0))
                throw new IOException("实时订阅范围无效");
            if(id!=p.Watch || mask!=p.Mask || generation!=p.PeerGeneration){
                p.ResetCells();p.Resync=false;p.Watch=id;p.Mask=mask;p.PeerGeneration=generation;
            }
            if(n==12)return;
            if(n<28)throw new IOException("实时订阅正文截断");
            var ev=new ChangeSet{World=r.ReadInt32(),Generation=r.ReadInt32(),Version=r.ReadInt32(),Layers=r.ReadInt32(),Data=r.ReadBytes(n-28)};
            ChangeRx+=n-12;Follow(i);
            if(ev.Generation!=p.Generation || ev.World!=p.LocalView || ev.World<0)return;
            if(ev.Version<=0 || ev.Version>p.Ask || (ev.Layers&~p.LocalMask)!=0)throw new IOException("实时订阅基准或图层无效");
            if(ev.Layers==0 || p.Changes.Count>=32){p.Changes.Clear();Correct(ev.World);return;}
            p.Changes.Enqueue(ev);
        }
        private bool ApplyChanges(){
            for(int i=0;i<Size;i++){
                var p=links[i];if(i==me || p.Changes.Count==0)continue;
                Follow(i);if(p.Changes.Count==0)continue;
                var ev=p.Changes.Peek();
                if(ev.Version>p.Delivered)continue;
                p.Changes.Dequeue();
                if(Disputed(ev.World) || p.MissingBaseline.Contains(ev.World) || ev.Version<p.Delivered || !confirmed[i] || ev.World!=p.LocalView || ev.Generation!=p.Generation)continue;
                try{
                    p.ChangedSince.Add(ev.World);
                    ChangeCells+=Codec.BeginChanges(i,ev.World,ev.Layers,ev.Data);ChangeBatches++;
                    Timer(ev.World).Last=LastView=Time.realtimeSinceStartup;
                }catch(Exception ex){
                    if(Codec.FourStaged){damaged=true;throw;}
                    PairRoom.ViewWarning("events W"+ev.World,ex);
                    p.Changes.Clear();Correct(ev.World);
                }
                return true;
            }
            return false;
        }
    }
 }
}
