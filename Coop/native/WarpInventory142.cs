using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    [HarmonyPatch(typeof(WarpConduitReceiver),"OnSpawn")]
    private static class OutletMenu142 {
        static void Postfix(WarpConduitReceiver __instance){
            var receiver=__instance;
            receiver.gameObject.Subscribe((int)GameHashes.RefreshUserMenu,delegate(object data){
                if(receiver==null || !OwnOutlet142(receiver) || SteamLobby.Instance==null)return;
                Game.Instance.userMenu.AddButton(receiver.gameObject,new KIconButtonMenu.ButtonInfo(
                    "action_empty_contents",LocaleGT.English124?"Receiver inventory":"传送器暂存库存",
                    delegate{if(SteamLobby.Instance!=null)SteamLobby.Instance.OpenOutlet142(receiver);},
                    tooltipText:LocaleGT.English124?"Inspect outlets or release stored cargo.":"检查出料状态，或将暂存物资释放到地面。"));
            });
        }
    }
    internal static bool OwnOutlet142(WarpConduitReceiver receiver){
        if(receiver==null || four==null || !FourSave || KMonoBehaviour.isLoadingScene || ClusterManager.Instance==null)return false;
        int world=receiver.GetMyWorldId();
        return world>=0 && ClusterManager.Instance.activeWorldId==world && SeatOf(four.Mark,world)==four.Mark.FourSeat &&
            !four.Disputed(world) && four.NodeAt(world)!=null && four.NodeAt(world).Receiver==receiver;
    }
    // Persist the actual KPrefabID instance numbers, not a mass estimate. The
    // receiver appends a fresh, isolated list per batch, even for equal elements.
    // Header: world, receiver cell, sending seat, receiving seat, manual flag.
    static void RememberOutlet142(SubscribedPlanet m,Guid id,int peer,WarpConduitReceiver receiver,Storage[] bins,List<GameObject>[] prior,int[] first){
        try{
            var ids=new List<int>{receiver.GetMyWorldId(),Grid.PosToCell(receiver),peer,m.FourSeat,0};
            for(int i=0;i<3;i++)if(prior[i]!=null)
                for(int j=first[i];j<bins[i].items.Count;j++)ids.Add(bins[i].items[j].GetComponent<KPrefabID>().InstanceID);
            if(ids.Count==5)return;
            if(m.OutletBatches142==null)m.OutletBatches142=new Dictionary<string,int[]>();
            m.OutletBatches142[id.ToString("N")]=ids.ToArray();
        }catch(Exception e){Debug.LogWarning("[GT outlet] "+e.Message);}
    }
    private sealed partial class FourSession {
        float nextOutlet142;
        void PollOutlets142(){
            var batches=Mark.OutletBatches142;
            if(batches==null || batches.Count==0 || Time.realtimeSinceStartup<nextOutlet142 || InChange || Frozen ||
               committing!=null || activeSave!=null || finishingScene!=null)return;
            nextOutlet142=Time.realtimeSinceStartup+1;
            try{
                foreach(var node in warpNodes){
                    var receiver=node.Receiver;
                    if(receiver==null || SeatOf(Mark,node.From)!=Mark.FourSeat || Disputed(node.From))continue;
                    int cell=Grid.PosToCell(receiver);
                    var present=new HashSet<int>();
                    foreach(var bin in receiver.GetComponents<Storage>())foreach(var item in bin.items)
                        if(item!=null)present.Add(item.GetComponent<KPrefabID>().InstanceID);
                    foreach(var pair in batches.ToArray()){
                        int[] info=pair.Value;Guid id;
                        if(info==null || info.Length<=5 || info[0]!=node.From || info[1]!=cell || info[3]!=Mark.FourSeat ||
                           !Guid.TryParseExact(pair.Key,"N",out id) || info.Skip(5).Any(present.Contains))continue;
                        LogBook.Note(id,info[2],info[3],"管道运输",info[4]==0?"已输出":"已手动释放","W"+node.From);
                        batches.Remove(pair.Key);
                    }
                }
            }catch(Exception ex){Debug.LogWarning("[GT outlet] "+ex.Message);nextOutlet142+=15;}
        }
    }
    internal static string OutletState142(WarpConduitReceiver r,Storage bin,int index){
        bool en=LocaleGT.English124;
        if(bin.items.Count==0)return en?"Empty":"暂无库存";
        if(index==2){
            var port=r.GetComponent<SolidConduitDispenser>();
            if(port==null || !port.IsConnected)return en?"No rail":"未连接轨道";
            if(port.storage!=bin || !port.alwaysDispense)return en?"Outlet inactive":"输出端未启用";
            if(port.ConduitContents.pickupableHandle.IsValid())return en?"Rail occupied":"轨道占用 / 堵塞";
        }else{
            var port=r.GetComponents<ConduitDispenser>().FirstOrDefault(d=>d.conduitType==(index==0?ConduitType.Gas:ConduitType.Liquid));
            if(port==null || !port.IsConnected)return en?"No pipe":"未连接管道";
            if(port.storage!=bin || !port.alwaysDispense)return en?"Outlet inactive":"输出端未启用";
            if(port.blocked)return en?"Pipe blocked":"管道堵塞";
        }
        return en?"Awaiting output":"等待输出";
    }
    internal static bool CanRelease142(WarpConduitReceiver r){
        return OwnOutlet142(r) && !four.InChange && !four.Frozen && !ClosingRoom && committing==null &&
            activeSave==null && finishingScene==null && Game.Instance!=null && Game.Instance.CanSave();
    }
    internal sealed class Release142 {
        readonly WarpConduitReceiver receiver;
        readonly Storage bin;
        readonly GameObject[] items;
        readonly float[] mass;
        readonly int channel;
        bool used;
        internal Release142(WarpConduitReceiver r,int index){
            receiver=r;channel=index;bin=r.GetComponents<Storage>()[index];
            items=bin.items.ToArray();mass=items.Select(x=>x.GetComponent<PrimaryElement>().Mass).ToArray();
        }
        internal bool Matches(WarpConduitReceiver r,int index){
            if(used || receiver==null || r!=receiver || index!=channel || bin==null || bin.items.Count!=items.Length ||
               items.Length==0 || r.GetComponents<Storage>()[index]!=bin)return false;
            for(int i=0;i<items.Length;i++)
                if(items[i]==null || items[i]!=bin.items[i] || items[i].GetComponent<PrimaryElement>().Mass!=mass[i])return false;
            return true;
        }
        internal bool Confirm(WarpConduitReceiver r,int index){
            if(!Matches(r,index) || !CanRelease142(r))return false;
            used=true;
            var ids=new HashSet<int>(items.Select(o=>o.GetComponent<KPrefabID>().InstanceID));
            // Drop the original objects. Keep gas and liquid in portable containers.
            bin.DropAll(false,false,default(Vector3),false);
            var batches=four.Mark.OutletBatches142;
            if(batches!=null)foreach(var info in batches.Values)
                if(info!=null && info.Length>5 && info[0]==r.GetMyWorldId() && info[1]==Grid.PosToCell(r) && info.Skip(5).Any(ids.Contains))info[4]=1;
            return true;
        }
    }
 }
 public sealed partial class SteamLobby {
    WarpConduitReceiver outlet142;
    int channel142,page142;
    NativeMod.Release142 pending142;
    string result142;
    internal void OpenOutlet142(WarpConduitReceiver r){
        if(!NativeMod.OwnOutlet142(r))return;
        var bins=r.GetComponents<Storage>();
        if(bins.Length<3)return;
        outlet142=r;pending142=null;result142=null;page142=0;
        channel142=bins[2].items.Count>0?2:bins[1].items.Count>0?1:bins[0].items.Count>0?0:2;
        quickChat=false;diagnosticOpen=false;expanded=true;
    }
    void CloseOutlet142(){outlet142=null;pending142=null;result142=null;}
    bool DrawOutlet142(){
        if(ReferenceEquals(outlet142,null))return false;
        try{
            if(!NativeMod.OwnOutlet142(outlet142)){CloseOutlet142();return false;}
            PaintOutlet142();return true;
        }catch(Exception ex){CloseOutlet142();Debug.LogWarning("[GT outlet UI] "+ex.Message);return false;}
    }
    void PressRelease142(){
        bool en=LocaleGT.English124;
        if(!NativeMod.CanRelease142(outlet142))return;
        if(pending142==null){pending142=new NativeMod.Release142(outlet142,channel142);result142=null;}
        else{
            var request=pending142;pending142=null;
            result142=request.Confirm(outlet142,channel142)?(en?"Released at receiver":"已释放到接收端地面"):LocaleGT.T("库存已变化，请重新确认");
        }
    }
    void PaintOutlet142(){
        bool en=LocaleGT.English124;
        var bins=outlet142.GetComponents<Storage>();
        string[] labels=en?new[]{"Gas","Liquid","Solid"}:new[]{"气体","液体","固体"};
        if(Hit(new Rect(16,54,93,34),en?"Back":"返回",tile,light)){CloseOutlet142();return;}
        Text(new Rect(124,52,393,37),(en?"Receiver inventory":"传送器暂存库存")+"  ·  W"+outlet142.GetMyWorldId(),light,18);
        for(int k=0;k<3;k++){
            int i=2-k,x=16+171*k;
            if(Hit(new Rect(x,99,166,39),labels[i]+"  "+GameUtil.GetFormattedMass(bins[i].MassStored()),channel142==i?plum:tile,light,14) && channel142!=i){
                pending142=null;result142=null;page142=0;channel142=i;
            }
            Text(new Rect(x,141,166,26),NativeMod.OutletState142(outlet142,bins[i],i),bins[i].items.Count==0?muted:amber,14,TextAnchor.MiddleCenter);
        }
        var bin=bins[channel142];
        int pages=Math.Max(1,(bin.items.Count+4)/5);
        page142=Mathf.Clamp(page142,0,pages-1);
        if(Hit(new Rect(16,174,62,30),"‹",tile,light))page142=Math.Max(0,page142-1);
        if(Hit(new Rect(462,174,62,30),"›",tile,light))page142=Math.Min(pages-1,page142+1);
        Text(new Rect(80,174,380,30),labels[channel142]+"  ·  "+bin.items.Count+(en?" stacks":" 组")+"      "+(page142+1)+" / "+pages,light,14,TextAnchor.MiddleCenter);
        Block(new Rect(16,211,508,162),well);
        if(bin.items.Count==0)Text(new Rect(24,265,490,45),en?"No buffered cargo":"此通道没有暂存物资",muted,16,TextAnchor.MiddleCenter);
        for(int j=0;j<5 && page142*5+j<bin.items.Count;j++){
            var o=bin.items[page142*5+j];if(o==null)continue;
            var p=o.GetComponent<PrimaryElement>();if(p==null)continue;
            int y=212+j*32;
            Text(new Rect(28,y,321,31),STRINGS.UI.StripLinkFormatting(o.GetProperName()),light,14);
            Text(new Rect(359,y,152,31),GameUtil.GetFormattedMass(p.Mass),mint,14,TextAnchor.MiddleRight);
        }
        if(pending142!=null && !pending142.Matches(outlet142,channel142)){
            pending142=null;result142=LocaleGT.T("库存已变化，请重新确认");
        }
        bool ready=bin.items.Count!=0 && NativeMod.CanRelease142(outlet142);
        string hint=bin.items.Count>0 && !ready?(en?"Saving or updating ownership. Try again shortly.":"正在保存或更新归属，请稍后再试。"):
            result142??(en?"Releases all pages of this channel. Fluids stay bottled.":"释放当前通道全部页的物资，气体和液体保留在容器内。");
        if(pending142!=null)hint=(en?"Release all ":"确认将全部")+labels[channel142]+"  "+GameUtil.GetFormattedMass(bin.MassStored())+(en?" onto the floor?":" 释放到地面？");
        Text(new Rect(19,378,504,50),hint,pending142==null?muted:amber,14,TextAnchor.MiddleCenter);
        if(pending142!=null && Hit(new Rect(16,437,154,42),en?"Cancel":"取消",tile,light)){pending142=null;return;}
        bool enabled=GUI.enabled;
        try{
            GUI.enabled=enabled && ready;
            if(Hit(new Rect(178,437,346,42),pending142!=null?(en?"Confirm release":"确认释放"):(en?"Release this channel":"释放当前通道"),plum,light) && ready){
                PressRelease142();
            }
        }finally{GUI.enabled=enabled;}
    }
 }
}
