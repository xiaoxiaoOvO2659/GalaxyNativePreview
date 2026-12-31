using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    [HarmonyPatch(typeof(DisconnectTool),"DisconnectCellsAction")]
    private static class AssistCut107 {
        // Cutting changes connectivity without spawning or destroying either tile.
        private static void Postfix(int __0){
            if(four!=null && !ProtectedCell(__0))MarkChange(__0,Networks);
        }
        private static bool Prefix(int __0,GameObject __1,UtilityConnections __3){
            if(!ProtectedCell(__0))return true;
            var b=__1==null?null:__1.GetComponent<Building>();
            if(b!=null && four!=null && Assisting())four.RequestCut107(__0,b.Def,__3);
            return false;
        }
    }
    private static bool AssistToolName(string name){
        return name=="DisconnectTool" || name=="DigTool" || name=="CancelTool" || name=="DeconstructTool";
    }
    [HarmonyPatch(typeof(CancelTool),"OnDragTool")]
    private static class AssistCancel {
        private static bool Prefix(CancelTool __instance,int cell){return RouteArea(__instance,cell,0);}
    }
    [HarmonyPatch(typeof(CancelTool),"OnDragComplete")]
    private static class AssistCancelAnimals {
        private static bool Prefix(){return !InspectingSubscription();}
    }
    [HarmonyPatch(typeof(DeconstructTool),"DeconstructCell")]
    private static class AssistRemove {
        private static bool Prefix(DeconstructTool __instance,int cell){return RouteArea(__instance,cell,-1);}
    }
    private static bool RouteArea(FilteredDragTool tool,int cell,int kind){
        if(!ProtectedCell(cell))return true;
        if(four!=null && Assisting())four.Area(tool,cell,kind);
        return false;
    }
    // Only replace the displayed prerequisite. Never populate the local research cache.
    [HarmonyPatch(typeof(PlanScreen),"IsDefResearched")]
    private static class AssistTech {
        private static bool Prefix(BuildingDef def,ref bool __result){
            if(def==null || !Assisting() || !four.OffersOption(def))return true;
            var item=Db.Get().TechItems.TryGet(def.PrefabID);
            if(item==null || item.ParentTech==null)return true;
            __result=four.BuildOption(def);
            return false;
        }
    }
    // Native toggles cache researchComplete independently of PlanScreen.
    // Never write that field: returning home must immediately restore visibility.
    [HarmonyPatch(typeof(PlanBuildingToggle),"StandardDisplayFilter")]
    private static class AssistToggle {
        private static bool Prefix(BuildingDef ___def,PlanScreen ___planScreen,HashedString ___buildingCategory,ref bool __result){
            if(___def==null || !Assisting() || !four.OffersOption(___def))return true;
            var active=___planScreen.ActiveCategoryToggleInfo;
            __result=four.BuildOption(___def) && (active==null || ___buildingCategory==(HashedString)active.userData);
            return false;
        }
    }
    private sealed partial class FourSession {
        private ConfirmDialogScreen prompt;
        private Permit displayed;
        private static int TechMask(){
            int mask=0;
            for(int j=0;j<BuildingIds.Length;j++)
                if(Db.Get().TechItems.IsTechItemComplete(BuildingIds[j]))mask|=1<<j;
            return mask;
        }
        internal bool BuildOption(BuildingDef def){
            var p=hosts[SeatOf(Mark,ClusterManager.Instance.activeWorldId)];
            if(p.Extended)return p.Unlocked!=null && p.Unlocked.Contains(def.Tag.GetHash());
            int index=Array.IndexOf(BuildingIds,def.PrefabID);
            return index>=0 && (p.HasTech?(p.Tech & (1<<index))!=0:Db.Get().TechItems.IsTechItemComplete(def.PrefabID));
        }
        private void Prompt(int i,Permit p){
            if(prompt!=null || p.Consented || p.Prompted || ToolMenu.Instance==null || ScreenPrefabs.Instance==null)return;
            bool en=LocaleGT.T("房主 IP")=="Host IP";
            var world=ClusterManager.Instance.GetWorld(p.World);
            string message=Player(i)+(en?" invites you to help build on ":" 邀请你协助建设 ")+world.GetProperName()+
                (en?"\nDig, build, lay pipes, cancel orders and dismantle for 30 minutes.\nUses the owner's research and materials. Leave via chat.":"\n接受后可挖掘、建造、铺管、取消工单和拆除。\n使用对方科技和材料，授权 30 分钟。\n可随时在聊天栏退出。");
            var canvas=ToolMenu.Instance.GetComponentInParent<Canvas>();
            if(canvas==null)return;
            displayed=p;p.Prompted=true;
            prompt=(ConfirmDialogScreen)KScreenManager.Instance.StartScreen(ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject,canvas.rootCanvas.gameObject);
            prompt.PopupConfirmDialog(message,()=>Respond(i,p,true),()=>Respond(i,p,false),null,null,
                en?"Planet assistance":"星球协作请求",en?"Accept":"接受",en?"Decline":"拒绝");
        }
        private void Respond(int i,Permit p,bool yes){
            if(displayed==p){displayed=null;prompt=null;}
            if(four==this && hosts[i]==p && !p.Consented && Live(p,i,false)){
                p.Prompted=false;
                AssistCommand((yes?"/allow ":"/deny ")+p.Number);
            }
        }
        internal void Area(FilteredDragTool tool,int cell,int kind){
            WorldCell t;
            if(!TryTarget(cell,out t) || !CanAssist(t.World))return;
            long mask=0;
            for(int l=0;l<(int)ObjectLayer.NumLayers && l<63;l++){
                if(tool.IsActiveLayer(l==7?"DigPlacer":tool.GetFilterLayerFromObjectLayer((ObjectLayer)l)))mask|=1L<<l;
            }
            if(mask!=0)EnqueueWork(hosts[SeatOf(Mark,t.World)],t,kind,mask);
        }
        private void EnqueueWork(Permit p,WorldCell t,int k,long arg){
            QueueOrder(p,t.X+","+t.Y+","+k+","+arg,Cell(t),k,k>1?Definition((WorkType)k):null,filter:arg);
        }
        private void QueueOrder(Permit p,string entry,int cell,int kind,BuildingDef def,Orientation rotation=Orientation.Neutral,int edge=-1,long filter=0){
            if(p.Pending.Count>=4096){
                if(!p.Full){p.Full=true;Tip("协作队列已满，超出部分请稍后重试","Queue full. Retry excess orders later.");}
                return;
            }
            if(p.Pending.Count==0)p.FlushAt=Time.realtimeSinceStartup+.2f;
            var plan=new Plan106{Order=entry,Filter=filter,Cell=cell,Kind=kind,Def=def,Rotation=rotation,Edge=edge};
            p.Pending.Enqueue(plan);
            if(p.Marks.Count>=4096){for(int n=0;n<512;n++)Drop107(p.Marks[n]);p.Marks.RemoveRange(0,512);}
            if(edge>0){
                plan.Directions=(UtilityConnections)edge;
                var prior=p.Marks.Count==0?null:p.Marks[p.Marks.Count-1];
                if(prior!=null && prior.Def==def && prior.Cell==plan.Directions.CellInDirection(cell)){
                    prior.Directions|=plan.Directions.InverseDirection();Drop107(prior);
                }
            }
            p.Marks.Add(plan);
            if(kind==0)p.HasCancel=true;
        }
        private void PumpOrders(int i){
            if(displayed!=null && (displayed.Consented || Array.IndexOf(hosts,displayed)<0)){
                displayed=null;
                if(prompt!=null)prompt.Deactivate();
                prompt=null;
            }
            var send=hosts[i];
            if(send!=null && send.Marks.Count>0){HideCancelled106(send);send.Marks.RemoveAll(m=>Expired106(m) && Drop107(m));ShowPending107(send);}
            if(send!=null && !send.Consented)Prompt(i,send);
            if(send!=null && send.Granted && send.Pending.Count>0 && inbox[i].Count<2 && Time.realtimeSinceStartup>=send.FlushAt){
                send.Full=false;
                var batch=new List<string>(64);
                int size=0;
                while(batch.Count<64 && send.Pending.Count>0 && size+send.Pending.Peek().Order.Length+1<=8000){
                    size+=send.Pending.Peek().Order.Length+1;
                    var plan=send.Pending.Dequeue();
                    plan.Seq=send.Seq+1;plan.Bit=1UL<<batch.Count;
                    plan.Expires=Time.realtimeSinceStartup+90;
                    batch.Add(plan.Order);plan.Order=null;
                }
                if(batch.Count>0)Post(i,"batch",send,"|"+(++send.Seq)+"|"+string.Join(";",batch.ToArray()));
            }
            var p=helpers[i];
            if(p==null || !p.Granted)return;
            if(applying || restoringScene)return;
            float until=Time.realtimeSinceStartup+.002f;
            for(int j=0;j<12 && p.Incoming.Count>0;j++){
                var receipt=p.Receipts.Peek();
                if(receipt.Done==receipt.Count)break;
                bool ok=false;
                try{
                    var entry=p.Incoming.Dequeue();
                    ok=entry.StartsWith("B,",StringComparison.Ordinal)?p.Extended && Build368(p.World,entry):RunOrder(p.World,entry);
                }
                catch(Exception e){Debug.LogWarning("[GT Assist] "+e.Message);}
                if(ok){receipt.Mask|=1UL<<receipt.Done;receipt.Ok++;}
                receipt.Done++;
                if(Time.realtimeSinceStartup>=until)break;
            }
            if(p.Receipts.Count>0 && inbox[i].Count<3){
                var r=p.Receipts.Peek();
                if(r.Done==r.Count && Post(i,"result",p,"|"+r.Ok+"|"+(r.Count-r.Ok)+"|"+r.Seq+"|"+r.Mask))p.Receipts.Dequeue();
            }
        }
        internal void RequestCut107(int cell,BuildingDef def,UtilityConnections mask){
            WorldCell t;
            if(!TryTarget(cell,out t) || !CanAssist(t.World) || mask==0 || def.TileLayer==ObjectLayer.NumLayers)return;
            long arg=((long)(uint)def.Tag.GetHash()<<16)|((long)(byte)def.TileLayer<<8)|(byte)mask;
            EnqueueWork(hosts[SeatOf(Mark,t.World)],t,-2,arg);
        }
        private static bool Cut107(int cell,long arg){
            int layer=(int)(arg>>8)&255;
            int mask=(int)(arg&255);
            if(layer>=(int)ObjectLayer.NumLayers || mask==0 || mask>15 || ProtectedCell(cell))return false;
            var obj=Grid.Objects[cell,layer];
            if(obj==null)return false;
            var b=obj.GetComponent<Building>();
            // Match DisconnectTool.RunOnRegion for both planned and completed tiles.
            var prefab=b==null || b.Def==null?null:b.Def.BuildingComplete;
            var provider=prefab==null?null:prefab.GetComponent<IHaveUtilityNetworkMgr>();
            if(b==null || provider==null || (int)b.Def.TileLayer!=layer || b.Def.Tag.GetHash()!=(int)(arg>>16) ||
                obj.GetComponent<KAnimGraphTileVisualizer>()==null)return false;
            var action=AccessTools.Method(typeof(DisconnectTool),"DisconnectCellsAction");
            action.Invoke(DisconnectTool.Instance,new object[]{cell,obj,provider,(UtilityConnections)mask});
            return true;
        }
        private static bool RunOrder(int world,string order){
            var a=order.Split(',');int x,y,k;long arg;
            if(a.Length!=4 || !int.TryParse(a[0],out x) || !int.TryParse(a[1],out y) ||
                !int.TryParse(a[2],out k) || !long.TryParse(a[3],out arg) || k< -2 || k>=(int)WorkType.Ladder+BuildingIds.Length)return false;
            var t=new WorldCell(world,x,y);int cell=Cell(t);
            if(!Grid.IsValidCell(cell) || Grid.Visible[cell]==0)return false;
            if(k==-2)return Cut107(cell,arg);
            if(k<=0)return AreaAt(cell,k==0,arg);
            var work=(WorkType)k;
            if(work!=WorkType.Dig){
                var def=Definition(work);
                if(def==null || !def.IsAvailable() || !Db.Get().TechItems.IsTechItemComplete(def.PrefabID) ||
                    y+def.HeightInCells>ClusterManager.Instance.GetWorld(world).WorldSize.y ||
                    !def.IsValidBuildLocation(def.BuildingPreview,Grid.CellToPosCBC(cell,Grid.SceneLayer.Building),Orientation.Neutral,false))return false;
            }
            return ExecuteWork(new WorldRequest{Kind=k==1?WorldRequestKind.Dig:WorldRequestKind.Build,
                Work=work,Target=t,Priority=5,Material=checked((int)arg)},cell);
        }
        private static bool AreaAt(int cell,bool cancel,long mask){
            bool changed=false;
            for(int l=0;l<(int)ObjectLayer.NumLayers && l<63;l++){
                var obj=Grid.Objects[cell,l];
                if(obj==null || ProtectedTarget(obj))continue;
                var b=obj.GetComponent<Building>();
                if(b==null && (l!=7 || !cancel || obj.GetComponent<Diggable>()==null))continue;
                int layer=b==null?7:(int)b.Def.ObjectLayer;
                if((mask & (1L<<layer))==0)continue;
                var task=obj.GetComponent<Deconstructable>();
                if(cancel){
                    if(task!=null && task.IsMarkedForDeconstruction())task.CancelDeconstruction();
                    else if(b==null || obj.GetComponent<Constructable>()!=null)obj.Trigger(CancelEvent,(object)BoxedBools.Box(true));
                    else continue;
                }else{
                    if(task==null || !task.allowDeconstruction || task.IsMarkedForDeconstruction() || obj.GetComponent<BuildingComplete>()==null)continue;
                    task.QueueDeconstruction(true);
                    if(!task.IsMarkedForDeconstruction())continue;
                    SetPriority(obj,5);
                }
                changed=true;
            }
            return changed;
        }
    }
 }
}
