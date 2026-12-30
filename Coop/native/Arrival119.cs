using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static bool HeldRocket119(string key){
        byte[] data;
        return four!=null && four.Mark.DeferredGoods.TryGetValue(key,out data) && PairRoom.Rocket119(data);
    }
    private sealed partial class PairRoom {
        internal static bool Rocket119(byte[] data){return data!=null && IsRocket(data);}
        private byte[] manifest119;
        private string replay119;
        private Guid flight119;
        private GameObject hull119;
        private int closing119=-1;
        private bool draining119;
        private float deadline119;

        private static void Stock119(Equipment d){
            if(d==null || d.Stores==null)throw new InvalidDataException("模块仓位不同");
            foreach(var bag in d.Stores)foreach(var item in bag)ValidateCargoStack(item,true);
            if(d.Rail!=null)ValidateCargoStack(d.Rail,true);
            if(d.Pipe!=null)ValidateStack(d.Pipe);
        }
        // Inspect the source coordinates without allocating an interior world.
        // Actual world bounds and native deserialization are checked again on spawn.
        private static void Interior119(CrewReader r){
            r.ReadInt32();r.ReadInt32();
            int w=r.ReadInt32(),h=r.ReadInt32(),size=r.ReadInt32();
            if(w<=0 || h<=0 || (long)w*h>Grid.CellCount || size<2 || size>r.BaseStream.Length-r.Position)
                throw new InvalidDataException("航天舱尺寸不匹配");
            List<SceneEntry> rows;
            using(var s=new MemoryStream(r.ReadBytes(size),false))rows=ReadJsonRows(s);
            foreach(var row in rows){
                if(row.Kind=="building"){
                    var def=DefFor(row.Tag);
                    if(def==null || row.Cabin==null || row.Materials==null || !row.Materials.Any() ||
                        row.Materials.Any(m=>Prefab(m)==null))throw new InvalidDataException("舱内建筑设置为空");
                    if(!row.Cabin.Planned){
                        Stock119(row.Device);
                        if(def.BuildingComplete.GetComponents<Storage>().Length!=row.Device.Stores.Length)
                            throw new InvalidDataException("模块仓位不同");
                    }
                }else if(row.Kind!="item" && Prefab(row.Tag)==null)throw new InvalidDataException("Unknown cabin prefab "+row.Tag);
                if(row.Items!=null)foreach(var item in row.Items)ValidateCargoStack(item,true);
            }
            for(int i=0;i<w*h;i++){
                if(!r.ReadBoolean())continue;
                var element=(SimHashes)r.ReadInt32();float mass=r.ReadSingle();
                r.ReadSingle();r.ReadByte();
                if(r.ReadInt32()<0 || !(mass>=0 && mass<=1e8f) || ElementLoader.FindElementByHash(element)==null)
                    throw new InvalidDataException("舱内物质错误");
            }
            int count=r.ReadInt32();
            if(count<0 || count>32 || rows.Any(x=>x.Kind=="building" && x.Cabin.Assigned>=count))
                throw new InvalidDataException("舱内指派无效");
            for(int i=0;i<count;i++){
                int x=r.ReadInt32(),y=r.ReadInt32();
                if(x<0 || y<0 || x>=w || y>=h)throw new InvalidDataException("乘员坐标错误");
                var load=ReadDetail<Carry>(r);
                if(load.Worn==null || load.Worn.Length>32 || load.Bags==null)throw new InvalidDataException("乘员物品栏不符");
                foreach(var item in load.Worn.Concat(load.Bags.SelectMany(b=>b)))ValidateCargoStack(item,true);
                int len=r.ReadInt32();
                if(len<=0 || len>r.BaseStream.Length-r.Position)throw new InvalidDataException("无法恢复太空员");
                r.SkipBytes(len);
            }
            if(!r.IsFinished)throw new InvalidDataException("未知舱内数据");
        }

        private void Start119(byte[] data,string key,Guid id){
            if(committing!=null || manifest119!=null)throw new InvalidOperationException("Rocket writer busy");
            manifest119=data;replay119=key;flight119=id;
            try{arriving=RestoreShip(data);}
            catch(Exception ex){
                if(!ViewFault(ex))throw;
                if(hull119!=null){Drain119(ex);return;}
                if(committing==this)committing=null;
                if(key!=null){Reset119();throw;}
                Hold119(ex);
            }
        }
        private void Hold119(Exception ex){
            Debug.LogWarning("[Galaxy 119] stored rocket "+flight119+" "+ex);
            queueShipment=onlyDeferred=true;
            deferredRows=new List<byte[]>{manifest119};
            Show(LocaleGT.T("火箭已搁置，人员及货物保留，可在搁置列表重试")+" · "+flight119.ToString("N").Substring(0,8));
            Reset119();
        }
        private void Reset119(){
            arriving=null;roomRows=null;roomData=null;arrivingModules=null;arrivingLoad.Clear();arrivingCrew.Clear();
            hull119=null;manifest119=null;replay119=null;flight119=Guid.Empty;
            closing119=-1;draining119=false;restoringOrbit118=false;
        }
        // Only the objects created for this inbound UUID may be retired.
        private void Drain119(Exception error){
            Debug.LogWarning("[Galaxy 119] rolling back "+flight119+" "+error);
            var ship=hull119.GetComponent<Clustercraft>();
            var room=ship.ModuleInterface.GetInteriorWorld();
            if(room!=null)closing119=room.id;
            foreach(var person in arrivingCrew){
                if(person==null)continue;
                if(room==null || person.gameObject.GetMyWorldId()!=room.id)throw new InvalidDataException("乘员越界");
                var pod=Util.KInstantiate(Assets.GetPrefab(PioneerLanderConfig.ID),person.transform.position);
                pod.SetActive(true);
                var box=pod.GetComponent<MinionStorage>();
                box.SerializeMinion(person.gameObject);FinishHolds(new[]{box},true);
            }
            if(arrivingModules!=null)foreach(var row in arrivingModules){
                if(row.Local!=null && !ship.ModuleInterface.ClusterModules.Any(m=>m.Get().gameObject==row.Local))
                    Util.KDestroyGameObject(row.Local);
            }
            RemoveSplitShip(ship);
            draining119=true;deadline119=Time.realtimeSinceStartup+30;
        }
        private bool Advance119(){
            if(draining119){
                if(hull119!=null || (closing119>=0 && ClusterManager.Instance.GetWorld(closing119)!=null) ||
                    arrivingCrew.Any(m=>m!=null)){
                    if(Time.realtimeSinceStartup>deadline119)throw new IOException("Rocket cleanup incomplete");
                    return false;
                }
                if(replay119==null)Hold119(new IOException("Rollback complete"));
                else{Reset119();committing=null;Show("暂时无法还原，货物仍在搁置列表");}
                return true;
            }
            try{if(!FinishRocket())return false;}
            catch(Exception ex){if(!ViewFault(ex))throw;Drain119(ex);return false;}
            if(replay119!=null){
                byte[] original;
                if(!replica.DeferredGoods.TryGetValue(replay119,out original) || original!=manifest119)
                    throw new IOException("Rocket archive changed");
                replica.DeferredGoods.Remove(replay119);
                Debug.Log("[Galaxy 119] restored archive "+flight119);
                Reset119();committing=null;
            }else{manifest119=null;hull119=null;flight119=Guid.Empty;}
            return true;
        }
    }
 }
}
