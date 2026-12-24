using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Rule=GalaxyCoop.Native.NativeMod.ViewRule;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static ViewBook Preferences {get{return four.Views;}}
    internal static void ApplyRule(int id,ViewRule rule){
        four.Views.Store(id,rule);four.RuleChanged(id);
    }
    internal static void PullView(int id){if(FourActive)four.QueueViews(id,true);}
    internal static string ViewStatus(int id){
        float last=id<0?(four.LastView<0?-1:Time.realtimeSinceStartup-four.LastView):four.Age(id);
        return !FourActive?"离线 · 保留上次画面":(last<0?"等待刷新":(int)last+" "+LocaleGT.T("秒前更新"))+
             "   "+LocaleGT.T("·   接收")+" "+four.Rate.ToString("0.0")+ " "+LocaleGT.T("KiB/s   ·   采集")+" "+four.LastCost.ToString("0.0")+" ms";
    }
 }

 public sealed partial class SteamLobby {
    private bool viewEditor;
    private int viewId=-1;
    private Rule draftRule;
    private NativeMod.ViewBook editing;
    private string ruleNumber,viewNote;
    private static readonly string[] layerNames={"固体地形","气体与液体","温度与病菌","建筑与工单","管线与自动化","物品与库存","动植物","复制人动画"};
    private static readonly string[] awayNames={"后台保持频率","后台间隔 ×4","仅观看时更新"};
    private static readonly string[] timeNames={"现实秒","本地周期","仅手动"};
    private void EditView(int id){
        editing=NativeMod.Preferences;viewId=id;draftRule=editing.Rule(id).Copy();
        ruleNumber=draftRule.Every.ToString();viewNote=null;viewEditor=true;LeaveField();
    }
    private void DrawViewBar(){
        var book=NativeMod.Preferences;
        Band(337,LocaleGT.T("远端画面   ·")+"   "+LocaleGT.T(Rule.Names[book.Rule(-1).Tier]),"本机偏好  /  可为每颗星球单独设置");
        if(Hit(new Rect(16,376,252,34),"订阅设置",mint,ink))EditView(-1);
        bool prior=GUI.enabled;GUI.enabled=prior && NativeMod.FourActive;
        if(Hit(new Rect(273,376,253,34),"立即刷新全部",tile,light))NativeMod.PullView(-1);
        GUI.enabled=prior;
        Text(new Rect(20,411,504,32),book.Notice??NativeMod.ViewStatus(-1),muted,14,TextAnchor.MiddleCenter);
    }
    private void DrawViews(SubscribedPlanet m){
        var targets=new List<int>{-1};
        for(int i=0;i<m.FourHomes.Length;i++)if(i!=m.FourSeat)targets.AddRange(NativeMod.Published(m,i));
        if(editing!=NativeMod.Preferences || !targets.Contains(viewId))EditView(-1);
        int ix=targets.IndexOf(viewId);
        var world=viewId<0?null:ClusterManager.Instance.GetWorld(viewId);
        Block(new Rect(16,99,510,37),well);
        if(Hit(new Rect(16,99,38,37),"‹",tile,light,21)) {EditView(targets[(ix+targets.Count-1)%targets.Count]);return;}
        if(Hit(new Rect(488,99,38,37),"›",tile,light,21)){EditView(targets[(ix+1)%targets.Count]);return;}
        string scope=viewId<0?"默认设置  ·  所有未单独设置的星球":
            (world==null?"W"+viewId:world.GetProperName()+"  W"+viewId)+(editing.Custom(viewId)?"   ·   独立设置":"   ·   跟随默认");
        if(world!=null)WorldArt(world,new Rect(63,100,37,35));
        Text(new Rect(93,99,360,37),scope,light,16,TextAnchor.MiddleCenter,true);
        var rule=draftRule;
        for(int i=0;i<4;i++)
            if(Hit(new Rect(16+103*i,142,100,33),Rule.Names[i],rule.Tier==i?focus:tile,light))rule.Preset(i);
        Text(new Rect(430,142,96,33),rule.Tier==4?"自定义":"预设",rule.Tier==4?pink:muted,14,TextAnchor.MiddleCenter,true);
        for(int i=0;i<8;i++){
            int bit=1<<i;
            float x=i<4?16:273,y=182+36*(i%4);
            bool on=i==7?rule.Hz!=0:(rule.Mask&bit)!=0;
            Block(new Rect(x,y,252,33),well);
            if(Hit(new Rect(x,y,38,33),on?"开":"关",on?plum:ink,on?light:muted,14)){
                if(i==7)rule.Hz=on?0:8;
                else{
                    rule.Mask^=bit;
                    if(i==2 && !on && (rule.Mask&3)==0)rule.Mask|=3;
                    if((rule.Mask&3)==0)rule.Mask&=~NativeMod.Detail;
                }
                viewNote=null;
            }
            Text(new Rect(x+44,y,118,33),layerNames[i],on?light:muted,14);
            bool prior=GUI.enabled;GUI.enabled=prior && on;
            string rate=i==7?rule.Hz+" Hz":rule.Gap[i]==0?"随间隔":rule.Gap[i]<0?"手动":rule.Gap[i]+" 秒";
            if(Hit(new Rect(x+166,y,86,33),on?rate:"—",tile,light,14)){
                if(i==7)rule.Hz=Rule.Rates[1+Array.IndexOf(Rule.Rates,rule.Hz)%(Rule.Rates.Length-1)];
                else rule.Gap[i]=Rule.Gaps[(Array.IndexOf(Rule.Gaps,rule.Gap[i])+1)%Rule.Gaps.Length];
                viewNote=null;
            }
            GUI.enabled=prior;
        }
        Text(new Rect(20,330,84,34),"刷新间隔",light,14);
        if(Hit(new Rect(103,330,102,34),timeNames[rule.Mode],tile,light,14)){
            rule.Mode=(rule.Mode+1)%3;ruleNumber=rule.Mode==1?"1":"10";LeaveField();viewNote=null;
        }
        if(rule.Mode!=2)ruleNumber=GUI.TextField(new Rect(211,332,57,30),ruleNumber,4);
        if(Hit(new Rect(274,330,252,34),awayNames[rule.Away],tile,light,14))rule.Away=(rule.Away+1)%3;
        if(Hit(new Rect(16,369,140,30),rule.RealTime?"实时事件   开":"实时事件   关",rule.RealTime?plum:tile,light,14)){
            rule.RealTime=!rule.RealTime;viewNote=null;
        }
        Text(new Rect(162,367,364,34),viewNote??"随间隔沿用上方时间。手动项不接收实时事件。",viewNote==null?muted:pink,13,TextAnchor.MiddleCenter);
        Text(new Rect(16,396,510,30),NativeMod.FourIssue??NativeMod.ViewStatus(viewId),NativeMod.FourIssue==null?light:amber,14,TextAnchor.MiddleCenter);
        if(Hit(new Rect(16,435,85,43),"返回",tile,light)){viewEditor=false;LeaveField();return;}
        if(Hit(new Rect(104,435,124,43),viewId<0?"恢复标准":"跟随默认",tile,light)){
            try{
                NativeMod.ApplyRule(viewId,viewId<0?new Rule():null);
                EditView(viewId);viewNote="已恢复设置";
            }catch(Exception e){viewNote=e.Message;}
        }
        bool save=Hit(new Rect(231,435,118,43),"保存设置",tile,light);
        bool online=GUI.enabled;GUI.enabled=online && NativeMod.FourActive;
        bool pull=Hit(new Rect(352,435,174,43),"保存并立即订阅",mint,ink);
        GUI.enabled=online;
        if(save || pull){
            try{
                int n;if(!int.TryParse(ruleNumber,out n))n=0;
                rule.Every=rule.Mode==2?10:n;NativeMod.ApplyRule(viewId,rule);
                if(pull)NativeMod.PullView(viewId);
                editing.Notice=null;viewNote=pull?"已保存并请求更新所选内容":"已保存至本机";LeaveField();
            }catch(Exception e){viewNote=e.Message;}
        }
    }
 }
}
