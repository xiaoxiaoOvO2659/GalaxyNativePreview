using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Rule=GalaxyCoop.Native.NativeMod.ViewRule;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static ViewBook Preferences {get{return four==null?null:four.Views;}}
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
    // Preserve wire bits and persisted timers while sorting the controls by load.
    private static readonly int[] displayOrder={0,1,3,4,5,6,2,7};
    private static readonly string[] costHints={"暂停画面更新，保留联机与交割","极低 · 仅固体地形","低 · 增加气液、建筑、工单和喷泉","中 · 增加管线、剧情设施、库存和遗迹","较高 · 增加动植物和 2 Hz 人物动画","最高 · 增加温度、病菌，人物动画 8 Hz","自定义 · 悬停查看各项内容"};
    private static readonly string[] layerNames={"固体地形","气体与液体","温度与病菌","建筑与喷泉","管线与设施","库存与遗迹","动植物","复制人动画"};
    private static readonly string[] awayNames={"后台保持频率","后台间隔 ×4","仅观看时更新"};
    private static readonly string[] timeNames={"现实秒","本地周期","仅手动"};
    private void EditView(int id){
        editing=NativeMod.Preferences;viewId=id;draftRule=editing.Rule(id).Copy();
        ruleNumber=draftRule.Every.ToString();viewNote=null;viewEditor=true;LeaveField();
    }
    private Vector2 cycleScroll;
    private void DrawViews(SubscribedPlanet m){
        if(NativeMod.Preferences==null){Text(new Rect(16,105,510,42),status,light,15);return;}
        float step=514f/Math.Min(4,m.FourHomes.Length);
        if(m.FourHomes.Length>4)cycleScroll=GUI.BeginScrollView(new Rect(16,90,514,54),cycleScroll,new Rect(16,95,step*m.FourHomes.Length,38));
        for(int i=0;i<m.FourHomes.Length;i++){
            float x=16+i*step;
            Block(new Rect(x,95,step-4,38),well);
            Block(new Rect(x,95,3,38),playerTints[i%playerTints.Length]);
            Text(new Rect(x+4,95,step-10,19),NativeMod.Player(i,9),playerTints[i%playerTints.Length],14,TextAnchor.MiddleCenter,true);
            Text(new Rect(x+4,113,step-10,19),NativeMod.SeatCycle(i),light,13,TextAnchor.MiddleCenter);
        }
        if(m.FourHomes.Length>4)GUI.EndScrollView();
        var targets=new List<int>{-1};
        for(int i=0;i<m.FourHomes.Length;i++)if(i!=m.FourSeat)targets.AddRange(NativeMod.Published(m,i));
        if(!viewEditor || editing!=NativeMod.Preferences || !targets.Contains(viewId))EditView(-1);
        int ix=targets.IndexOf(viewId);
        var world=viewId<0?null:ClusterManager.Instance.GetWorld(viewId);
        Block(new Rect(16,137,510,37),well);
        if(Hit(new Rect(16,137,38,37),"‹",tile,light,21)) {EditView(targets[(ix+targets.Count-1)%targets.Count]);return;}
        if(Hit(new Rect(488,137,38,37),"›",tile,light,21)){EditView(targets[(ix+1)%targets.Count]);return;}
        string scope=viewId<0?"默认设置  ·  所有未单独设置的星球":
            (world==null?"W"+viewId:world.GetProperName()+"  W"+viewId)+(editing.Custom(viewId)?"   ·   独立设置":"   ·   跟随默认");
        if(world!=null)WorldArt(world,new Rect(63,138,37,35));
        Text(new Rect(93,137,360,37),scope,light,16,TextAnchor.MiddleCenter,true);
        var rule=draftRule;
        for(int n=0;n<Rule.CustomTier;n++){
            var slot=new Rect(16+85*n,178,82,33);
            if(Hit(slot,Rule.Names[n],rule.Tier==n?focus:tile,light,14)){rule.Preset(n);viewNote=null;}
            if(Event.current.type==EventType.Repaint && slot.Contains(Event.current.mousePosition))
                fullText=LocaleGT.T(costHints[n])+"\n"+LocaleGT.T("按预计负载从左到右递增，实际帧率取决于对象数量和刷新间隔。");
        }
        for(int j=0;j<displayOrder.Length;j++){
            int i=displayOrder[j],bit=1<<i;
            float x=j%2==0?16:273,y=214+34*(j/2);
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
            if(Event.current.type==EventType.Repaint && new Rect(x+40,y,126,33).Contains(Event.current.mousePosition)){
                if(i==3)fullText="建筑、工单、泉眼和地热喷口。";
                if(i==4)fullText="管线、自动化、传送器和剧情机器，含神经振荡器和 Minnow 设施。";
                if(i==5)fullText="散落物、库存、遗迹储物柜、文物台、邮箱和小型化石。";
            }
            bool prior=GUI.enabled;GUI.enabled=prior && on;
            string rate=i==7?rule.Hz+" Hz":rule.Gap[i]==0?"随间隔":rule.Gap[i]<0?"手动":rule.Gap[i]+" 秒";
            if(Hit(new Rect(x+166,y,86,33),on?rate:"—",tile,light,14)){
                if(i==7)rule.Hz=Rule.Rates[1+Array.IndexOf(Rule.Rates,rule.Hz)%(Rule.Rates.Length-1)];
                else rule.Gap[i]=Rule.Gaps[(Array.IndexOf(Rule.Gaps,rule.Gap[i])+1)%Rule.Gaps.Length];
                viewNote=null;
            }
            GUI.enabled=prior;
        }
        Text(new Rect(20,352,84,34),"刷新间隔",light,14);
        if(Hit(new Rect(103,352,102,34),timeNames[rule.Mode],tile,light,14)){
            rule.Mode=(rule.Mode+1)%3;ruleNumber=rule.Mode==1?"1":"10";LeaveField();viewNote=null;
        }
        if(rule.Mode!=2)ruleNumber=GUI.TextField(new Rect(211,354,57,30),ruleNumber,4);
        if(Hit(new Rect(274,352,252,34),awayNames[rule.Away],tile,light,14))rule.Away=(rule.Away+1)%3;
        if(Hit(new Rect(16,389,140,30),rule.RealTime?"实时事件   开":"实时事件   关",rule.RealTime?plum:tile,light,14)){
            rule.RealTime=!rule.RealTime;viewNote=null;
        }
        Text(new Rect(162,387,364,34),viewNote??costHints[rule.Tier],viewNote==null?muted:pink,13,TextAnchor.MiddleCenter);
        string notice=string.IsNullOrEmpty(fourError)?NativeMod.FourIssue??NativeMod.RollbackNotice??editing.Notice:fourError;
        Text(new Rect(16,419,510,32),notice??NativeMod.ViewStatus(viewId),notice==null?light:amber,14,TextAnchor.MiddleCenter);
        bool enabled=GUI.enabled;GUI.enabled=enabled && NativeMod.FourActive;
        if(Hit(new Rect(16,454,129,39),"立即刷新全部",tile,light,14))NativeMod.PullView(-1);
        GUI.enabled=enabled;
        if(Hit(new Rect(149,454,114,39),viewId<0?"恢复标准":"跟随默认",tile,light,14)){
            try{
                NativeMod.ApplyRule(viewId,viewId<0?new Rule():null);
                EditView(viewId);viewNote="已恢复设置";
            }catch(Exception e){viewNote=e.Message;}
        }
        bool save=Hit(new Rect(267,454,99,39),"保存设置",tile,light,14);
        bool online=GUI.enabled;GUI.enabled=online && NativeMod.FourActive;
        bool pull=Hit(new Rect(370,454,156,39),"保存并立即订阅",mint,ink,14);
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
