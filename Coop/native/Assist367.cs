using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private static bool AssistToolName(string name){
        return name=="DigTool" || name=="CancelTool" || name=="DeconstructTool";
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
            QueueOrder(p,t.X+","+t.Y+","+k+","+arg);
        }
        private void QueueOrder(Permit p,string entry){
            if(p.Pending.Count>=4096){
                if(!p.Full){p.Full=true;Tip("协作队列已满，超出部分请稍后重试","Queue full. Retry excess orders later.");}
                return;
            }
            if(p.Pending.Count==0)p.FlushAt=Time.realtimeSinceStartup+.08f;
            p.Pending.Enqueue(entry);
        }
        private void PumpOrders(int i){
            if(displayed!=null && (displayed.Consented || Array.IndexOf(hosts,displayed)<0)){
                displayed=null;
                if(prompt!=null)prompt.Deactivate();
                prompt=null;
            }
            var send=hosts[i];
            if(send!=null && !send.Consented)Prompt(i,send);
            if(send!=null && send.Granted && send.Pending.Count>0 && inbox[i].Count<2 && Time.realtimeSinceStartup>=send.FlushAt){
                send.Full=false;
                var batch=new List<string>(64);
                int size=0;
                while(batch.Count<64 && send.Pending.Count>0 && size+send.Pending.Peek().Length+1<=8000){
                    size+=send.Pending.Peek().Length+1;
                    string order=send.Pending.Dequeue();
                    if(order.Length>0)batch.Add(order);
                }
                if(batch.Count>0)Post(i,"batch",send,"|"+(++send.Seq)+"|"+string.Join(";",batch.ToArray()));
            }
            var p=helpers[i];
            if(p==null || !p.Granted)return;
            if(applying || restoringScene)return;
            float until=Time.realtimeSinceStartup+.002f;
            for(int j=0;j<12 && p.Incoming.Count>0;j++){
                bool ok=false;
                try{
                    var entry=p.Incoming.Dequeue();
                    ok=entry.StartsWith("B,",StringComparison.Ordinal)?p.Extended && Build368(p.World,entry):RunOrder(p.World,entry);
                }
                catch(Exception e){Debug.LogWarning("[GT Assist] "+e.Message);}
                if(ok)p.Accepted++;else p.Skipped++;
                if(Time.realtimeSinceStartup>=until)break;
            }
            if(p.Incoming.Count==0 && p.Accepted+p.Skipped>0 && inbox[i].Count<3 &&
                Post(i,"result",p,"|"+p.Accepted+"|"+p.Skipped))p.Accepted=p.Skipped=0;
        }
        private static bool RunOrder(int world,string order){
            var a=order.Split(',');int x,y,k;long arg;
            if(a.Length!=4 || !int.TryParse(a[0],out x) || !int.TryParse(a[1],out y) ||
                !int.TryParse(a[2],out k) || !long.TryParse(a[3],out arg) || k< -1 || k>=(int)WorkType.Ladder+BuildingIds.Length)return false;
            var t=new WorldCell(world,x,y);int cell=Cell(t);
            if(!Grid.IsValidCell(cell) || Grid.Visible[cell]==0)return false;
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
