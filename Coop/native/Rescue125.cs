using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static bool RequestDismantle125(string key){
        if(four==null || !four.SafeSwitch || four.rescue125!=null || !HeldGoods().Contains(key) || !HeldRocket119(key))return false;
        four.rescue125=key;
        return true;
    }
    private sealed partial class FourSession {
        internal string rescue125;
        private void TickRescue125(){
            string key=rescue125;rescue125=null;
            if(!SafeSwitch || !HeldGoods().Contains(key) || !HeldRocket119(key)){Show(LocaleGT.T("请等待交割和订阅结束"));return;}
            try{Codec.Salvage125(key,Mark.DeferredGoods[key]);}
            catch(Exception ex){Debug.LogWarning("[GT rescue] "+ex);Show(LocaleGT.T("拆船未完成，请检查目标星球、落脚点及存档空间。"));}
        }
        internal void IndexRescue125(string path){IndexDecision114(path,LocaleGT.T("拆船救援后"));}
        internal string RescueSave125(string label){
            var path=Checkpoint("Rescue125");
            if(committing==null)IndexDecision114(path,LocaleGT.T(label));return path;
        }
    }
    private sealed partial class PairRoom {
        // Local-only remainder. Never send another arrival acknowledgement for a held flight.
        private const int Remainder125=-125001;
        private sealed class SalvageContents125 {
            public List<StackView> Goods=new List<StackView>();
            public List<Person125> People=new List<Person125>();
            internal void Collect(Equipment device){
                if(device==null)return;
                if(device.Stores!=null)foreach(var store in device.Stores)Goods.AddRange(store);
                if(device.Rail!=null)Goods.Add(device.Rail);
                if(device.Pipe!=null)Goods.Add(device.Pipe);
            }
        }
        private sealed class Person125 {public Carry Load;public byte[] Body;}
        // Module IDs and construction materials are not inventory. Skip missing definitions
        // without instantiating a hull. Snapshot rows and grid atmosphere are separate.
        private static SalvageContents125 Contents125(byte[] data){
            using(var r=new CrewReader(data)){
                r.SkipBytes(8);
                if(r.ReadInt32()==Remainder125){
                    var saved=ReadDetail<SalvageContents125>(r);
                    if(!r.IsFinished)throw new InvalidDataException();
                    return saved;
                }
                var result=new SalvageContents125();
                r.ReadInt32();r.ReadString();
                int count=r.ReadInt32();
                if(count<0){count=checked(-count);r.SkipBytes(16);}
                if(count<1 || count>32)throw new InvalidDataException();
                for(int i=0;i<count;i++){
                    r.ReadString();int n=r.ReadInt32();
                    if(n<1 || n>16)throw new InvalidDataException();
                    for(int j=0;j<n;j++)r.ReadString();
                    r.ReadSingle();result.Collect(ReadDetail<Equipment>(r));
                    r.SkipBytes(r.ReadInt32());
                }
                if(r.ReadBoolean()){
                    r.SkipBytes(8);int w=r.ReadInt32(),h=r.ReadInt32();
                    if(w<=0 || h<=0 || (long)w*h>Grid.CellCount)throw new InvalidDataException();
                    using(var stream=new MemoryStream(r.ReadBytes(r.ReadInt32()),false)){
                        foreach(var row in ReadJsonRows(stream)){
                            if(row.Items!=null)result.Goods.AddRange(row.Items);
                            if(row.Kind=="building")result.Collect(row.Device);
                        }
                    }
                    for(int i=0;i<w*h;i++)if(r.ReadBoolean())r.SkipBytes(17);
                    int n=r.ReadInt32();
                    if(n<0 || n>32)throw new InvalidDataException();
                    for(int j=0;j<n;j++){
                        r.SkipBytes(8);
                        result.People.Add(new Person125{Load=ReadDetail<Carry>(r),Body=r.ReadBytes(r.ReadInt32())});
                    }
                }
                if(!r.IsFinished)throw new InvalidDataException();
                return result;
            }
        }
        private static int SafeCell125(int world){
            var anchors=Components.Telepads.Items.Where(p=>p!=null && p.GetMyWorldId()==world).Select(p=>Grid.PosToCell(p))
                .Concat(Components.LiveMinionIdentities.GetWorldItems(world).Where(m=>m!=null).Select(m=>Grid.PosToCell(m.gameObject)));
            foreach(int anchor in anchors)
                foreach(int dx in new[]{0,-1,1,-2,2,-3,3,-4,4}){
                    int c=Grid.OffsetCell(anchor,dx,0);
                    if(Grid.IsValidCell(c) && Grid.WorldIdx[c]==world && Grid.IsValidCell(Grid.CellAbove(c)) &&
                        Grid.WorldIdx[Grid.CellAbove(c)]==world && !Grid.Solid[c] && !Grid.Solid[Grid.CellAbove(c)] &&
                        Grid.IsValidCell(Grid.CellBelow(c)) && Grid.Solid[Grid.CellBelow(c)])return c;
                }
            throw new InvalidDataException("No safe destination");
        }
        private static bool CanDrop125(StackView item){
            if(item==null)return false;
            try{
                if(item.Unit!=null)CheckUnit(item,Assets.GetPrefab(DebrisPayloadConfig.ID).GetComponent<Storage>());
                else ValidateCargoStack(item,true);
                return true;
            }
            catch(Exception ex){if(!ViewFault(ex))throw;return false;}
        }
        private static void Drop125(int cell,StackView item){
            if(item.Unit!=null){SpawnUnit125(cell,item);return;}
            var obj=SpawnItem(cell,item);
            if(obj==null)throw new InvalidDataException("Missing salvage "+item.Tag);
            RestoreStack(obj,item,true);
        }
        internal System.Action finishRescue125;
        private static MinionIdentity Evacuate125(int cell,Person125 person){
            using(var reader=new CrewReader(person.Body)){
                var stored=ReadPerson(reader,true);
                var dupe=MinionStorage.DeserializeMinion(stored,Grid.CellToPosCBC(cell,Grid.SceneLayer.Move));
                return dupe.GetComponent<MinionIdentity>();
            }
        }
        internal void Salvage125(string key,byte[] data){
            var f=key.Split('/');
            if(four==null || this!=four.Codec || !four.SafeSwitch || ReplicaActive115 || delayedSaves.Count!=0 ||
                f.Length!=5 || f[0]!=replica.FourSeat.ToString() || Stamp(data)!=f[4] || replica.DeferredGoods[key]!=data)
                throw new IOException("Busy or invalid archive");
            Guid tx=Guid.ParseExact(f[2],"N");
            int world=BitConverter.ToInt32(data,4);
            if(!LocalPlanet(world) || tx==Guid.Empty || Components.Clustercrafts.Items.Any(c=>c!=null &&
                c.GetComponent<FlightIdentity>()!=null && c.GetComponent<FlightIdentity>().Flight==tx.ToString()))
                throw new InvalidDataException("Destination or duplicate flight");
            int cell=SafeCell125(world);
            var plan=Contents125(data);
            var pending=new SalvageContents125();
            var drop=new List<StackView>();
            foreach(var v in plan.Goods)(CanDrop125(v)?drop:pending.Goods).Add(v);
            foreach(var p in plan.People){
                p.Load.Worn=p.Load.Worn.Where(v=>{if(CanDrop125(v))return true;pending.Goods.Add(v);return false;}).ToArray();
                for(int i=0;i<p.Load.Bags.Length;i++)
                    p.Load.Bags[i]=p.Load.Bags[i].Where(v=>{if(CanDrop125(v))return true;pending.Goods.Add(v);return false;}).ToArray();
            }
            if(plan.People.Count==0 && drop.Count==0 && pending.Goods.Count!=0 && !Rocket119(data))return;
            byte[] remainder=null;
            if(pending.Goods.Count!=0){
                using(var stream=new MemoryStream())
                using(var writer=new BinaryWriter(stream)){
                    writer.Write(data,0,8);writer.Write(Remainder125);WriteDetail(writer,pending);
                    remainder=stream.ToArray();
                    Contents125(remainder);
                }
            }
            string before=four.RescueSave125("拆船救援前");
            committing=this;
            try{
                var crew=plan.People.Select(p=>Evacuate125(cell,p)).ToArray();
                foreach(var v in drop)Drop125(cell,v);
                int frame=Time.frameCount;
                finishRescue125=()=>{
                    if(Time.frameCount<=frame+1)return;
                    try{
                        var live=Components.LiveMinionIdentities.GetWorldItems(world);
                        for(int i=0;i<crew.Length;i++){
                            if(crew[i]==null || !live.Contains(crew[i]))throw new InvalidDataException("Crew not registered");
                            RestoreCarry(crew[i],plan.People[i].Load);
                        }
                        replica.DeferredGoods.Remove(key);
                        if(remainder!=null){
                            f[3]="0";f[4]=Stamp(remainder);
                            replica.DeferredGoods.Add(string.Join("/",f),remainder);
                        }
                        if(replica.RocketIssues124!=null)replica.RocketIssues124.Remove(f[2]);
                        string after=four.RescueSave125("拆船救援后");
                        finishRescue125=null;committing=null;
                        four.IndexRescue125(after);
                    }catch(Exception error){Revert125(tx,before,error);return;}
                    Show(LocaleGT.T("已救出乘员")+" "+plan.People.Count+" · "+LocaleGT.T("物资组数")+" "+drop.Count+" · "+LocaleGT.T("暂存")+" "+pending.Goods.Count);
                };
            }catch(Exception ex){Revert125(tx,before,ex);}
        }
        private void Revert125(Guid tx,string before,Exception ex){
                finishRescue125=null;
                Debug.LogWarning("[GT rescue] reverting "+tx+" "+ex);
                // Never save a partially spawned party. Reload the exact pre-image.
                SafetyAlert(LocaleGT.T("拆船失败，正在恢复救援前存档"));
                LoadingOverlay.Load(()=>{
                    try{historyLoad349=true;LoadScreen.DoLoad(before);}
                    finally{historyLoad349=false;}
                });

        }
    }
 }
}
