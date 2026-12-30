using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    // A profile is local to the reader. No preview preference is part of the save or ledger.
    internal const int SolidLayer=1,Fluid=2,Detail=4,Structures=8,Networks=16,Goods=32,Plants=64,Animals=128,Life=Plants|Animals,SceneBits=248,Everything=255;
    internal sealed class ViewRule {
        internal static readonly string[] Names={"暂停订阅","仅地形","低负载","标准","动态","完整","自定义"};
        internal const int CustomTier=6;
        private static readonly int[] Masks={0,SolidLayer,SolidLayer|Fluid|Structures,59|Plants,Everything&~Detail,Everything};
        private static readonly int[] Speeds={0,0,0,0,2,8};
        internal static readonly int[] Rates={0,2,5,8,15};
        internal static readonly int[] Gaps={0,5,10,30,60,120,300,-1};
        internal bool RealTime=true;
        internal int StreamMask {
            get{
                if(!RealTime)return 0;
                int layers=Mask&~Life;
                for(int k=0;k<Gap.Length;k++)if(Gap[k]<0 || (Gap[k]==0 && Mode==2))layers&=~(1<<k);
                return (layers&3)==0?layers&~Detail:layers;
            }
        }
        internal int Mask=SolidLayer|Fluid|Structures|Networks|Goods|Plants,Hz=0,Mode,Every=10,Away=1;
        internal int[] Gap=new int[8];
        internal ViewRule Copy(){var r=(ViewRule)MemberwiseClone();r.Gap=(int[])Gap.Clone();return r;}
        internal void Preset(int i){
            Mask=Masks[i];Hz=Speeds[i];Array.Clear(Gap,0,Gap.Length);
        }
        internal int Tier {
            get{
                if(Gap.Any(v=>v!=0))return CustomTier;
                for(int i=0;i<CustomTier;i++)if(Mask==Masks[i] && Hz==Speeds[i])return i;
                return CustomTier;
            }
        }
        internal void Validate(){
            if(Mask<0 || Mask>Everything || ((Mask&Detail)!=0 && (Mask&3)==0) ||
                !Rates.Contains(Hz) || Mode<0 || Mode>2 || Every<1 || Every>(Mode==1?100:3600) ||
                (Mode==0 && Every<5) || Away<0 || Away>2 || Gap.Length!=8 || Gap.Any(x=>!Gaps.Contains(x)))
                throw new InvalidDataException("请填 5–3600 秒或 1–100 周期");
        }
        internal string Line(int id){return string.Join(",",new[]{id,Mask,Hz,Mode,Every,Away}.Concat(Gap).Concat(new[]{RealTime?1:0}));}
    }
    internal sealed class ViewBook {
        private readonly string path;
        private readonly Dictionary<int,ViewRule> rules=new Dictionary<int,ViewRule>();
        internal string Notice;
        internal ViewBook(SubscribedPlanet mark,int mode,int interval){
            path=Path.Combine(Util.RootFolder(),"GalaxyViews-"+Guid.Parse(mark.FourId).ToString("N")+"-"+mark.FourSeat+".txt");
            rules[-1]=new ViewRule{Mode=mode,Every=mode==2?10:interval};
            try{
                if(!File.Exists(path))return;
                var read=new Dictionary<int,ViewRule>();
                foreach(var line in File.ReadAllLines(path)){
                    int[] a=line.Split(',').Select(x=>int.Parse(x)).ToArray();
                    if(a.Length<13 || a.Length>15 || (a.Length>=14 && a[a.Length-1]!=0 && a[a.Length-1]!=1) || a[0]<-1 || a[0]>254)throw new IOException("星球编号异常");
                    bool old=a.Length!=15;
                    var gaps=a.Skip(6).Take(old?7:8).ToList();
                    if(old){
                        gaps.Add(a[12]);
                        if((a[1]&Plants)!=0)a[1]|=Animals;
                        else if(a[1]==59 && a[2]==0 && gaps.All(g=>g==0))a[1]|=Plants;
                    }
                    var rule=new ViewRule{Mask=a[1],Hz=a[2],Mode=a[3],Every=a[4],Away=a[5],Gap=gaps.ToArray(),RealTime=a.Length==13 || a[a.Length-1]==1};
                    rule.Validate();read.Add(a[0],rule);
                }
                if(!read.ContainsKey(-1))throw new IOException("缺少默认设置");
                rules=read;
            }catch(Exception e){Notice="订阅设置读取失败 · "+e.Message;Debug.LogWarning("[Galaxy Views] "+Notice);}
        }
        internal bool Custom(int id){return id>=0 && rules.ContainsKey(id);}
        internal ViewRule Rule(int id){ViewRule r;return rules.TryGetValue(id,out r)?r:rules[-1];}
        internal void Store(int id,ViewRule rule){
            var next=new Dictionary<int,ViewRule>(rules);
            if(rule==null && id>=0)next.Remove(id);
            else{rule.Validate();next[id]=rule.Copy();}
            string temp=path+".tmp";
            File.WriteAllLines(temp,next.OrderBy(x=>x.Key).Select(x=>x.Value.Line(x.Key)).ToArray());
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            rules.Clear();foreach(var x in next)rules.Add(x.Key,x.Value);
        }
    }
    // Legacy bit 6 requests both. Only peers advertising split views use bit 7.
    private static int WireLife(int mask,bool split){
        int bits=mask&Life;
        if(bits==0)return mask;
        return (mask&~Life)|(!split || bits==Life?64:bits==Plants?128:192);
    }
    private static int LocalLife(int mask){
        int bits=mask&Life;
        return (mask&~Life)|(bits==64?Life:bits==128?Plants:bits==192?Animals:0);
    }
    private sealed class ViewRequest {
        internal string Header120;
        internal bool AuditObjects;
        internal readonly Dictionary<int,int> Layers=new Dictionary<int,int>();
        internal int For(int id){int mask;return Layers.TryGetValue(id,out mask)?mask:0;}
    }
    private sealed partial class FourSession {
        internal readonly ViewBook Views;
        internal float PipePulse(int id){
            TimerSet t;return schedules.TryGetValue(id,out t)?t.Pulse:0;
        }
        private sealed class TimerSet {
            internal float Pulse;
            internal double[] Due=new double[8];
            internal bool Manual;
            internal float Last=-1,AwaySince=-1;
        }
        private readonly Dictionary<int,TimerSet> schedules=new Dictionary<int,TimerSet>();
        private TimerSet Timer(int id){
            TimerSet t;if(!schedules.TryGetValue(id,out t))schedules[id]=t=new TimerSet();return t;
        }
        private int lastWorld=-1;
        private float nextViewTick;
        internal void QueueViews(int only,bool force=false){
            for(int i=0;i<Size;i++)if(i!=me){
                foreach(int id in Published(Mark,i))if(only<0 || id==only){
                    Timer(id).Manual=true;links[i].Dirty=true;if(force)links[i].ForceFull=true;
                }
            }
        }
        internal void RuleChanged(int id){
            foreach(int w in schedules.Keys.ToArray())if(w==id || (id<0 && !Views.Custom(w)))schedules.Remove(w);
            nextViewTick=0;
        }
        private int Due(int id,bool first,bool take){
            var t=Timer(id);var rule=Views.Rule(id);
            if(Disputed(id) || (!first && !t.Manual && delayedViews.ContainsKey(id)))return 0;
            bool away=id!=ClusterManager.Instance.activeWorldId;
            bool manual=t.Manual;
            if(!away)t.AwaySince=-1;
            else if(t.AwaySince<0)t.AwaySince=Time.realtimeSinceStartup;
            if(take)t.Manual=false;
            if(away && rule.Away==2 && !manual && !first)return 0;
            int pressure=Pressure(SeatOf(Mark,id));
            int mask=0;
            for(int k=0;k<8;k++){
                int bit=1<<k;if((bit&rule.Mask)==0)continue;
                int gap=rule.Gap[k];
                bool clock=gap==0 && rule.Mode==1;
                bool onDemand=gap==-1 || (gap==0 && rule.Mode==2);
                double now=clock?GameClock.Instance.GetTimeAsDouble():Time.realtimeSinceStartup;
                if(!manual && !first && (onDemand || now<t.Due[k]))continue;
                int factor=pressure==0?1:(pressure+1)*(away?2:1)*((bit&(Detail|Life|Goods|Networks))!=0?2:1);
                if(away && rule.Away==1 && LocaleGT.Auto && rule.Mode==0 && gap==0 && !manual &&
                    Time.realtimeSinceStartup-t.AwaySince>=180)factor=Math.Max(3,factor);
                mask|=bit;
                if(take)t.Due[k]=now+factor*(gap>0?gap:rule.Every)*(clock?600d:1d)*(away && rule.Away==1?4:1);
            }
            if(take && mask!=0)t.Pulse=Time.realtimeSinceStartup;
            // Detail is a refinement of the current material, inventories belong to a building.
            if((mask&Detail)!=0)mask|=rule.Mask&3;
            if((mask&Goods)!=0)mask|=rule.Mask&Structures;
            return mask;
        }
        private void ViewTick(){
            int active=ClusterManager.Instance.activeWorldId;
            float now=Time.realtimeSinceStartup;
            if(now<nextViewTick && lastWorld==active)return;
            nextViewTick=now+.35f;
            if(lastWorld!=active){
                lastWorld=active;
                if(SeatOf(Mark,active)>=0 && SeatOf(Mark,active)!=me && Views.Rule(active).Mode!=2)
                    Timer(active).Due=new double[8];
            }
            if(delayedViews.Count!=0)foreach(var missed in delayedViews.ToArray()){
                if(now<retryWorldAt[missed.Key])continue;
                delayedViews.Remove(missed.Key);
                if(SeatOf(Mark,missed.Key)!=missed.Value || missed.Value==me || Disputed(missed.Key))continue;
                retryWorldAt[missed.Key]=now+30;
                QueueViews(missed.Key,true);
            }
            UpdateRate(now);
            for(int i=0;i<Size;i++)if(i!=me && Online(i) && !links[i].Dirty)
                foreach(int id in Published(Mark,i))if(Due(id,false,false)!=0){links[i].Dirty=true;break;}
        }
        internal float Age(int id){
            TimerSet t;return schedules.TryGetValue(id,out t) && t.Last>=0?Time.realtimeSinceStartup-t.Last:-1;
        }
    }
 }
}
