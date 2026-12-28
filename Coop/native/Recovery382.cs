using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
  internal static void ViewRepair382(string field){PairRoom.Repair382(field);}
  internal static void ViewGerms382(ref byte id,ref int count){PairRoom.CleanGerms382(ref id,ref count);}
  private sealed partial class PairRoom {
    // Game thread only. No extra fields go on the wire or into transaction receipts.
    private static float nextRepair382;
    private static int repairs382;
    internal static void Repair382(string field){
        repairs382++;
        float now=Time.realtimeSinceStartup;
        if(now<nextRepair382)return;
        Debug.LogWarning("[GT recovery] "+field+" count="+repairs382);
        repairs382=0;nextRepair382=now+15;
    }
    private static bool Germs382(byte id,int count){
        return count>=0 && (id==255?count==0:id<Db.Get().Diseases.resources.Count);
    }
    internal static void CleanGerms382(ref byte id,ref int count){
        if(Germs382(id,count))return;
        Repair382("germs");id=255;count=0;
    }
    private static void Cell382(ref UpdateCell c){
        int cell=c.Cell;
        bool same=Grid.Element[cell].id==c.Element;
        if(!(c.Mass>=0 && c.Mass<=float.MaxValue) && same){
            c.Mass=Grid.Mass[cell];Repair382("cell mass");
        }
        if(!Germs382(c.Disease,c.DiseaseCount)){
            Repair382("cell germs");
            c.Disease=same?Grid.DiseaseIdx[cell]:(byte)255;
            c.DiseaseCount=same?Grid.DiseaseCount[cell]:0;
            CleanGerms382(ref c.Disease,ref c.DiseaseCount);
        }
    }
    private static void PreviewStack382(StackView s){
        if(s==null)return;
        if(!Germs382(s.Disease,s.Count)){
            s.KeepGerms=true;
            CleanGerms382(ref s.Disease,ref s.Count);
        }
        if(!(s.Rot>=-1 && s.Rot<1e10f)){s.Rot=-1;Repair382("rot");}
        if(!(s.Incubation>=-1 && s.Incubation<=1e7f)){s.Incubation=-1;Repair382("incubation");}
        var ext=s.Extra;
        if(ext==null)return;
        if(!(ext.Rot>=-1 && ext.Rot<1e10f)){ext.Rot=-1;Repair382("cargo rot");}
        if(!(ext.Durability>=-1 && ext.Durability<=1)){ext.Durability=-1;Repair382("durability");}
    }
    private static void Preview382(SceneEntry e,WorldContainer world){
        if(e.Pose!=null && !(e.Pose.At>=0 && e.Pose.At<=86400)){e.Pose.At=0;Repair382("pose");}
        if(e.Kind=="animal" || e.Kind=="plant"){
            if(!(e.Value>=-1 && e.Value<1e9f)){e.Value=-1;Repair382("age");}
            if(e.Life!=null && e.Life.Length!=12){e.Life=null;Repair382("life");}
            if(e.Life!=null)for(int i=0;i<e.Life.Length;i++){
                var n=e.Life[i];
                if(n.HasValue && !(Math.Abs(n.Value)<1e12f)){e.Life[i]=null;Repair382("life field");}
            }
            if(e.EggWeights!=null && (e.EggWeights.Count>128 || e.EggWeights.Values.Any(x=>!(x>=0 && x<=100)))){
                e.EggWeights=null;Repair382("breeding");
            }
            if(e.Mutations!=null && (e.Mutations.Length>16 || e.Mutations.Any(id=>!Db.Get().PlantMutations.resources.Any(m=>m.Id==id)))){
                e.Mutations=null;Repair382("mutations");
            }
        }
        if(e.Kind!="building")return;
        if(e.Links<0 || e.Links>15){e.Links=null;Repair382("network links");}
        if(e.TowerHeight<0 || e.TowerHeight>128){e.TowerHeight=null;Repair382("tower");}
        var p=e.Parked;
        if(p!=null){
            if(p.Modules!=null && p.Stats!=null && !ValidStats(p.Stats,p.Modules.Length)){p.Stats=null;Repair382("rocket stats");}
            if(p.Poses!=null && (p.Modules==null || p.Poses.Length!=p.Modules.Length || p.Poses.Any(x=>x!=null && !(x.At>=0 && x.At<=86400)))){
                p.Poses=null;Repair382("rocket poses");
            }
            try{CheckParked(e,DefFor(e.Tag),world);}
            catch(Exception ex){if(!ViewFault(ex))throw;e.Parked=null;Repair382("parked preview");}
        }
        var d=e.Device;
        if(d==null)return;
        if(!(d.Progress>=-1 && d.Progress<1e9f)){d.SkipProgress=true;d.Progress=0;Repair382("machine progress");}
        if(d.HP<0 || (d.Broken.HasValue && !d.HP.HasValue) || (d.Broken==false && d.HP==0)){
            d.HP=null;d.Broken=null;Repair382("building health");
        }
        if(d.Reaction!=null){
            try{CheckBuildingState(e.Tag,d);}
            catch(InvalidDataException){d.Reaction=null;Repair382("reactor preview");}
        }
        if(d.Stores==null || d.Stores.Length>64 || Array.IndexOf(d.Stores,null)>=0){
            d.SkipInventory=true;d.Stores=NoStores;Repair382("storage layout");
        }
    }
  }
 }
}
