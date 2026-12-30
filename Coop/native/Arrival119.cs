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
    internal static string RocketNote124(string key){
        var parts=key.Split('/');string code=null;
        if(four!=null && parts.Length==5 && four.Mark.RocketIssues124!=null)
            four.Mark.RocketIssues124.TryGetValue(parts[2],out code);
        var words=(code??"").Split('|');
        string tag=words.Length>1?" · "+words[1]:"";
        bool en=LocaleGT.English124;
        string content=en?"Enable matching DLC and mods, restart and retry.":"补齐对应 DLC 或模组，重启游戏后点「重试」。";
        string inspect=en?"Recheck. If it persists, export the archive for diagnosis.":"先重新检查，仍失败可导出诊断包排查。";
        switch(words[0]){
            case "module":return (en?"Missing or incompatible rocket module":"火箭模块缺失或不兼容")+tag+"\n"+content;
            case "material":return (en?"Unavailable material":"材料不可用")+tag+"\n"+content;
            case "building":return (en?"Unavailable cabin object":"舱内对象不可用")+tag+"\n"+content;
            case "storage":return (en?"Storage layout differs":"库存结构不一致")+tag+"\n"+(en?"Match the module versions and settings, then retry.":"核对双方模块版本和库存设置，再重试。");
            case "crew":return (en?"Crew or equipment could not be restored.":"乘员、装备或背包无法还原。")+"\n"+inspect;
            case "room":return (en?"Cabin dimensions or layout differ.":"舱室尺寸或布局不一致。")+"\n"+content;
            case "timeout":return en?"Cabin not ready in 30 s.\nWait for loading to finish, then retry.":"舱室在 30 秒内未就绪。\n等游戏加载完成后再重试。";
            case "pad":return en?"Landing site unavailable.\nCheck the original pad, power and clearance.":"旧式降落点不可用。\n检查原平台、启用状态和上方空间后再重试。";
            case "owner":return en?"Destination unavailable.\nCheck planet ownership and retry on the receiving save.":"目标星球不可用。\n核对星球归属，在接收方存档内重试。";
            case "busy":return en?"Rocket already present or another operation is active.\nCheck the star map before retrying.":"同编号火箭已存在或正在处理其他操作。\n请先检查星图，勿重复发送。";
            case "ok":return en?"Content check passed. No rocket was created.\nRetry once. Export if restoration still fails.":"静态内容检查通过，尚未生成火箭。\n请点「重试」，仍失败可导出诊断包。";
            case "":return en?"No prior failure details.\nRecheck to identify missing content.":"原记录未保存失败原因。\n点击「重新检查」检测缺失内容。";
            default:return (en?"Restoration failed":"还原失败")+tag+"\n"+inspect;
        }
    }
    internal static void CheckRocket124(string key){
        if(four==null || !HeldGoods().Contains(key))return;
        if(!four.SafeSwitch || four.Codec.ReplicaActive115){Show(LocaleGT.T("请等待交割和订阅结束"));return;}
        try{four.Codec.CheckHeld124(key);}
        catch(Exception e){PairRoom.Record124(four.Mark,key.Split('/')[2],e);}
    }
    internal static string ExportRocket124(string key){
        if(four==null || !HeldGoods().Contains(key) || !HeldRocket119(key))return null;
        try{
            string tx=Guid.ParseExact(key.Split('/')[2],"N").ToString("N");
            string dir=Path.Combine(FreightRoot,"RocketRescue",tx+"-"+System.DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"));
            Directory.CreateDirectory(dir);
            var bytes=four.Mark.DeferredGoods[key];
            using(var stream=new FileStream(Path.Combine(dir,"rocket.bin"),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.Write(bytes,0,bytes.Length);stream.Flush(true);
            }
            File.WriteAllText(Path.Combine(dir,"README.txt"),"Galaxy Together "+PairProtocol.Release+"\n"+key+"\n"+RocketNote124(key)+
                "\n仅供诊断，含玩家数据。请自行保管，勿重复交割。\nDiagnostic copy with player data. Keep private. Do not resend.");
            return dir;
        }catch(Exception e){Debug.LogWarning("[GT rescue] "+e);return null;}
    }
    private sealed partial class PairRoom {
        private static Exception Issue124(string kind,string tag){
            var safe=new string((tag??"").Where(c=>!char.IsControl(c) && c!='|' && c!='<' && c!='>').Take(64).ToArray());
            return new InvalidDataException("GT124|"+kind+"|"+safe);
        }
        internal static void Record124(SubscribedPlanet mark,string tx,Exception error){
            string reason=error.GetType().Name;
            if(error is InvalidDataException && error.Message.StartsWith("GT124|",StringComparison.Ordinal))reason=error.Message.Substring(6);
            else{
                string text=error.Message;
                if(text.Contains("模块仓位"))reason="storage";
                else if(text.Contains("内部未就绪"))reason="timeout";
                else if(text.Contains("平台"))reason="pad";
                else if(text.Contains("乘员") || text.Contains("太空员"))reason="crew";
                else if(text.Contains("航天舱尺寸") || text.Contains("舱内世界"))reason="room";
                else if(text.Contains("接收星球") || text.Contains("归属") || text.Contains("destination"))reason="owner";
                else if(text.Contains("already present") || text.Contains("writer busy"))reason="busy";
                else reason="other|"+reason;
            }
            if(mark.RocketIssues124==null)mark.RocketIssues124=new Dictionary<string,string>();
            mark.RocketIssues124[tx]=reason;
            Debug.LogWarning("[GT rocket] "+tx+" "+reason+" "+error);
        }
        internal void CheckHeld124(string key){
            string[] parts=key.Split('/');
            byte[] data=replica.DeferredGoods[key];
            if(parts.Length!=5 || parts[0]!=replica.FourSeat.ToString() || !Rocket119(data) || Stamp(data)!=parts[4])throw new InvalidDataException("Invalid archive");
            if(!LocalPlanet(BitConverter.ToInt32(data,4)))throw new InvalidDataException("Deferred destination unavailable");
            Guid id=Guid.ParseExact(parts[2],"N");
            if(Components.Clustercrafts.Items.Any(c=>c!=null && c.GetComponent<FlightIdentity>()!=null &&
                c.GetComponent<FlightIdentity>().Flight==id.ToString()))throw new IOException("Rocket already present");
            ReadShip124(data,true);
            if(replica.RocketIssues124==null)replica.RocketIssues124=new Dictionary<string,string>();
            replica.RocketIssues124[parts[2]]="ok";
        }
        internal static bool Rocket119(byte[] data){return data!=null && IsRocket(data);}
        private byte[] manifest119;
        private string replay119;
        private Guid flight119;
        private GameObject hull119;
        private int closing119=-1;
        private bool draining119;
        // ClearLane preserves writing, waiting and laneCabin until the local receipt is durable.
        internal bool ReconnectRocket128 {get{return fourLane && writing!=null && manifest119!=null && replay119==null && !broken;}}
        private Exception drainCause128;
        private float deadline119,cleanupWarning124;
        private int remaining124;

        private static void Stock119(Equipment d,GameObject building){
            if(d==null || d.Stores==null)throw new InvalidDataException("模块仓位不同");
            var bins=building.GetComponents<Storage>();
            if(bins.Length!=d.Stores.Length)throw new InvalidDataException("模块仓位不同");
            for(int i=0;i<bins.Length;i++)CheckCabinStore128(bins[i],d.Stores[i]);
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
                    if(def==null)throw Issue124("building",row.Tag);
                    if(row.Cabin==null || row.Materials==null || !row.Materials.Any())throw Issue124("room",row.Tag);
                    foreach(var mat in row.Materials)if(Prefab(mat)==null)throw Issue124("material",mat);
                    if(!row.Cabin.Planned){
                        Stock119(row.Device,def.BuildingComplete);
                    }
                }else if(row.Kind!="item" && Prefab(row.Tag)==null)throw Issue124("building",row.Tag);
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
                Record124(replica,flight119.ToString("N"),ex);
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
            drainCause128=null;closing119=-1;draining119=false;restoringOrbit118=false;
        }
        // Only the objects created for this inbound UUID may be retired.
        private void Drain119(Exception error){
            Record124(replica,flight119.ToString("N"),error);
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
            drainCause128=error;draining119=true;remaining124=int.MaxValue;
            cleanupWarning124=Time.realtimeSinceStartup+30;
        }
        private bool Advance119(){
            if(draining119){
                int left=(hull119!=null?1:0)+(closing119>=0 && ClusterManager.Instance.GetWorld(closing119)!=null?1:0)+arrivingCrew.Count(m=>m!=null);
                if(left>0){
                    float now=Time.realtimeSinceStartup;
                    if(left<remaining124){remaining124=left;deadline119=now+120;}
                    if(now>deadline119){
                        // Preserve the save barrier and the original manifest while Unity still owns objects.
                        deadline119=now+120;
                        Debug.LogWarning("[Galaxy 128] awaiting rocket cleanup "+flight119+" objects="+left);
                    }
                    if(now>=cleanupWarning124){
                        cleanupWarning124=now+60;
                        TransferInfo(LocaleGT.T("火箭清理较慢，正在等待原版释放舱室")+" · "+flight119.ToString("N").Substring(0,8));
                    }
                    return false;
                }
                if(replay119==null)Hold119(drainCause128 ?? new IOException("Rollback complete"));
                else{ReturnHeld124(replica.DeferredGoods,replay119);Reset119();committing=null;Show("暂时无法还原，货物仍在搁置列表");}
                return true;
            }
            try{if(!FinishRocket())return false;}
            catch(Exception ex){if(!ViewFault(ex))throw;Drain119(ex);return false;}
            if(replay119!=null){
                byte[] original;
                if(!replica.DeferredGoods.TryGetValue(replay119,out original) || original!=manifest119)
                    throw new IOException("Rocket archive changed");
                replica.DeferredGoods.Remove(replay119);
                if(replica.RocketIssues124!=null)replica.RocketIssues124.Remove(flight119.ToString("N"));
                Debug.Log("[Galaxy 119] restored archive "+flight119);
                Reset119();committing=null;
            }else{manifest119=null;hull119=null;flight119=Guid.Empty;}
            return true;
        }
    }
 }
}
