using System;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        // These objects belong to a single short-lived grant, never a save or simulation.
        private sealed class Plan106 {
            internal string Order;
            internal long Filter;
            internal bool Hidden,Shown;
            internal GameObject Visual;
            internal UtilityConnections Directions;
            internal int Cell,Kind,Seq,Edge,After=-1;
            internal float Expires;
            internal ulong Bit;
            internal BuildingDef Def;
            internal Orientation Rotation;
            internal int Layer { get {return Kind==1?SolidLayer:Kind<=0?Structures|Networks|SolidLayer:Edge>=0?Networks:Structures;} }
        }
        private sealed class Receipt106 {internal int Seq,Count,Done,Ok;internal ulong Mask;}
        private static bool Expired106(Plan106 m){return m.Seq>0 && m.Expires<=Time.realtimeSinceStartup;}
        private bool ReceiptResult106(Permit p,int from,string[] a,int miss){
            if(a.Length==6){
                int left;
                if(!int.TryParse(a[4],out left) || left<0 || miss<0)return false;
                left+=miss;
                foreach(var mark in p.Marks)if(mark.Seq>0 && mark.After<0 && left-->0){
                    mark.After=links[from]==null?0:links[from].Ask;
                    if(miss>0)mark.Expires=0;
                }
                return true;
            }
            int seq;ulong mask;
            if(!int.TryParse(a[6],out seq) || seq<=0 || !ulong.TryParse(a[7],out mask))return false;
            foreach(var m in p.Marks){
                if(m.Seq!=seq || m.After>=0)continue;
                if((m.Bit&mask)==0)m.Expires=0;
                else {
                    m.After=links[from]==null?0:links[from].Ask;
                    m.Expires=Time.realtimeSinceStartup+(m.Kind==0?.35f:60f);
                }
            }
            return true;
        }
        // A cancel supersedes earlier local hints, including unsent orders.
        // Keep the original order queue intact for the owner's native cancel filters.
        private static void HideCancelled106(Permit p){
            if(!p.HasCancel)return;
            p.HasCancel=false;
            var cancelled=new Dictionary<int,long>();
            for(int j=p.Marks.Count-1;j>=0;j--){
                var m=p.Marks[j];
                long filter;
                cancelled.TryGetValue(m.Cell,out filter);
                if(m.Kind==0)cancelled[m.Cell]=filter|m.Filter;
                else if(filter!=0){
                    int layer=m.Kind==1?7:m.Def==null?-1:(int)m.Def.ObjectLayer;
                    if(layer<0 || (filter&(1L<<layer))!=0)m.Hidden=true;
                }
            }
            p.Marks.RemoveAll(m=>m.Hidden && Drop107(m));
        }
        private void Confirm106(int seat,int world,int ask,int layers){
            var p=hosts[seat];
            if(p==null || p.World!=world)return;
            foreach(var m in p.Marks)
                if(m.After>=0 && ask>m.After && (layers&m.Layer)!=0)m.Expires=0;
        }
        private static bool Drop107(Plan106 m){
            m.Shown=false;
            if(m.Visual!=null){m.Visual.SetActive(false);UnityEngine.Object.Destroy(m.Visual);m.Visual=null;}
            return true;
        }
        private static void Close107(Permit p){
            if(p!=null)foreach(var m in p.Marks)Drop107(m);
        }
        private static void Show107(Plan106 m){
            try{
                if(m.Def==null){
                    // Clone the original tool cursor. No Diggable or work components.
                    InterfaceTool tool=m.Kind==1?(InterfaceTool)DigTool.Instance:m.Kind==0?(InterfaceTool)CancelTool.Instance:
                        m.Kind==-2?(InterfaceTool)DisconnectTool.Instance:DeconstructTool.Instance;
                    if(tool==null || tool.visualizer==null)return;
                    var marker=m.Visual=UnityEngine.Object.Instantiate(tool.visualizer,Grid.CellToPosCBC(m.Cell,tool.visualizerLayer),Quaternion.identity);
                    marker.SetActive(true);
                    return;
                }
                var prefab=m.Def.BuildingPreview;
                if(prefab==null || prefab.GetComponent<KAnimGraphTileVisualizer>()!=null ||
                    prefab.GetComponent<BuildingUnderConstruction>()!=null || prefab.GetComponent<BuildingComplete>()!=null)return;
                var pos=Grid.CellToPosCBC(m.Cell,m.Def.SceneLayer);
                var obj=m.Visual=GameUtil.KInstantiate(prefab,pos,m.Edge>=0?m.Def.SceneLayer:Grid.SceneLayer.Ore,"GT plan",LayerMask.NameToLayer("Place"));
                var anim=obj.GetComponent<KBatchedAnimController>();
                if(anim!=null){
                    anim.isMovable=true;
                    if(m.Edge<0)anim.Offset=m.Def.GetVisualizerOffset();
                }
                var rot=obj.GetComponent<Rotatable>();
                if(rot!=null)rot.SetOrientation(m.Rotation);
                obj.SetActive(true);
                if(anim!=null){
                    anim.TintColour=new Color(.72f,.94f,1f,.83f);
                    if(m.Edge>=0){
                        var graph=m.Def.BuildingUnderConstruction.GetComponent<KAnimGraphTileVisualizer>();
                        if(graph!=null && graph.ConnectionManager!=null){
                            var name=graph.ConnectionManager.GetVisualizerString(m.Directions);
                            if(anim.HasAnimation(name+"_place"))name+="_place";
                            if(anim.HasAnimation(name))anim.Play(name,KAnim.PlayMode.Loop);
                        }
                    }
                }
            }catch(Exception e){Drop107(m);Debug.LogWarning("[GT plan] "+e.Message);}
        }
        private static void ShowPending107(Permit p){
            if(p.Marks.Count==0)return;
            if(ClusterManager.Instance.activeWorldId!=p.World){
                if(p.Visible){Close107(p);p.Visible=false;}
                return;
            }
            bool redraw=!p.Visible;
            p.Visible=true;
            int budget=32;
            foreach(var m in p.Marks){
                if(m.Hidden || Expired106(m) || (!redraw && m.Shown))continue;
                m.Shown=true;Show107(m);
                if(--budget==0)break;
            }
        }
        private int watchingSeat107=-1,watchingWorld107=-1;
        private float nextWatch107;
        private readonly Dictionary<int,int> visitors107=new Dictionary<int,int>();
        private readonly Dictionary<int,float> seen107=new Dictionary<int,float>();
        private void Watch107(){
            float now=Time.realtimeSinceStartup;
            int world=ClusterManager.Instance.activeWorldId;
            int seat=SeatOf(Mark,world);
            if(seat<0 || seat>=Size || seat==me || !Online(seat) || !Paired(seat) || !ReadOnlyWorld(world))seat=-1;
            if(watchingSeat107>=0 && watchingSeat107<Size && watchingSeat107!=seat && Online(watchingSeat107) && inbox[watchingSeat107].Count<3){
                inbox[watchingSeat107].Enqueue(AssistPrefix+"watch|-1");next=0;
            }
            if(seat>=0 && (seat!=watchingSeat107 || world!=watchingWorld107 || now>=nextWatch107) && inbox[seat].Count<3){
                inbox[seat].Enqueue(AssistPrefix+"watch|"+world);next=0;nextWatch107=now+5;
            }
            watchingSeat107=seat;watchingWorld107=world;
            for(int i=0;i<Size;i++)if(visitors107.ContainsKey(i) && (!Online(i) || now-seen107[i]>16 || !OwnSurface(visitors107[i])))visitors107.Remove(i);
        }
        private void Visitor107(int seat,int world){
            int prior;
            if(world<0){visitors107.Remove(seat);return;}
            if(!Online(seat) || !Paired(seat) || world>=255 || !OwnSurface(world))return;
            seen107[seat]=Time.realtimeSinceStartup;
            if(visitors107.TryGetValue(seat,out prior) && prior==world)return;
            visitors107[seat]=world;
            var label=ClusterManager.Instance.GetWorld(world).GetProperName();
            bool en=LocaleGT.T("房主 IP")=="Host IP";
            if(Group!=null)Group.Notify(Player(seat)+(en?" is viewing ":" 正在查看 ")+label+" (W"+world+")",seat,en?"Visitors":"访客");
        }
    }
 }
}