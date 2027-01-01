using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private static float next138;
    private static bool warned138;
    private static void TickOrbit138(ClusterMapScreen screen){
        if(Time.realtimeSinceStartup<next138)return;
        next138=Time.realtimeSinceStartup+0.25f;
        try{
            PairRoom.Render138(screen,screen.GetMode()==ClusterMapScreen.Mode.Default?four:null);
        }catch(Exception e){
            if(!warned138){warned138=true;Debug.LogWarning("[GT orbit HUD] "+e);}
        }
    }
    private static string Tr138(string cn,string en){return LocaleGT.English124?en:cn;}
    private sealed partial class FourSession {
        internal void Status138(List<string[]> active,List<string[]> done){
            if(lanes==null)return;
            // A saved receipt can mean safe storage pending manual recovery.
            // Only local deferred bytes establish this state, never diagnostic history.
            if(Mark.DeferredGoods!=null)foreach(var entry in Mark.DeferredGoods){
                if(!PairRoom.Rocket119(entry.Value))continue;
                var f=entry.Key.Split('/');
                Guid id;int from;
                if(f.Length!=5 || f[3]!="hold" || !Guid.TryParseExact(f[2],"N",out id) ||
                    !int.TryParse(f[1],out from) || from<0 || from>=Size)continue;
                string cause=RocketNote124(entry.Key).Split('\n')[0];
                active.Add(new[]{Tr138("火箭交割","Rocket transfer")+"     P"+(from+1)+" → P"+(me+1)+"     #"+id.ToString("N").Substring(0,8),
                    cause,Tr138("暂存于 P","Held by P")+(me+1)+Tr138("   ·   查看已搁置货物","   ·   See held cargo")});
            }
            foreach(var lane in lanes)if(lane!=null)lane.Status138(active,done,Online(lane.Seat138));
            foreach(var craft in Components.Clustercrafts.Items){
                if(craft==null || craft.Status!=Clustercraft.CraftStatus.InFlight || !LocalOrbitCraft118(craft))continue;
                var selector=craft.ModuleInterface.GetClusterDestinationSelector();
                if(selector==null || !ClusterGrid.Instance.IsValidCell(selector.GetDestination()))continue;
                int dest=selector.GetDestinationWorld();
                if(!OrbitApproach118(craft,dest))continue;
                int peer=SeatOf(Mark,dest);
                if(peer<0 || peer>=lanes.Length || peer==me)continue;
                bool arrived=OrbitTarget118(craft,dest);
                string state=!arrived?Tr138("飞行中","In flight"):
                    Disputed(dest)?Tr138("等待目标星球归属确认","Destination ownership disputed"):
                    !Online(peer)?Tr138("已抵达，对方离线","Arrived, peer offline"):
                    lanes[peer]==null || !lanes[peer].TradeReady?Tr138("已抵达，等待交割通道","Arrived, waiting for connection"):
                    Tr138("已抵达，等待离站保存","Arrived, awaiting departure save");
                active.Add(new[]{Tr138("火箭交割","Rocket transfer")+"     P"+(me+1)+" → P"+(peer+1)+"     W"+dest,
                    state,Tr138("归属 ","Owner ")+"P"+(me+1)+"   ·   "+craft.Name});
            }
        }
    }
    private sealed partial class PairRoom {
        internal int Seat138 {get{return peerSeat;}}
        private static RectTransform panel138;
        private static TextMeshProUGUI heading138,detail138,caption138;
        private static int index138;
        private static readonly List<string[]> live138=new List<string[]>(),history138=new List<string[]>();
        private Guid emitted138,partial138;
        private bool PartialRocket138 {get{return laneBuffer!=null && parts137!=null && parts137.Length>0 &&
            parts137[0] && IsRocket(laneBuffer.GetBuffer());}}
        private int sentBytes138;
        private readonly System.Collections.BitArray sentParts138=new System.Collections.BitArray((CabinLimit+PartSize-1)/PartSize);
        private void ObservePart138(int count){
            if(!IsRocket(durable.Cargo))return;
            if(emitted138!=durable.Id){
                emitted138=durable.Id;sentParts138.SetAll(false);sentBytes138=0;
            }
            int part=laneOffset/PartSize;
            if(part<0 || part>=sentParts138.Length || sentParts138[part])return;
            sentParts138[part]=true;sentBytes138+=count;
        }
        internal static void Render138(ClusterMapScreen screen,FourSession session){
            live138.Clear();history138.Clear();
            if(session==null)index138=0;
            if(session!=null)session.Status138(live138,history138);
            if(live138.Count==0)live138.AddRange(history138);
            if(live138.Count==0){
                if(panel138!=null)panel138.gameObject.SetActive(false);
                return;
            }
            if(panel138==null || panel138.parent!=screen.transform){
                var style=screen.GetComponentInChildren<LocText>(true);
                if(style==null || style.font==null)return;
                panel138=Box(screen.transform,"GT Orbit 138",0,-96,442,86);
                panel138.anchorMin=panel138.anchorMax=panel138.pivot=new Vector2(.5f,0);
                var bg=Fill(panel138,new Color(.104f,.102f,.157f,.96f),true);
                Fill(Box(panel138,"Header",0,0,442,28),new Color(.49f,.225f,.335f));
                Fill(Box(panel138,"Edge",0,28,4,58),teal);
                heading138=Line138("Route",0,17,light,style.font);
                detail138=Line138("State",28,16,teal,style.font);
                caption138=Line138("Custody",55,15,light,style.font);
                Click(panel138,bg,()=>{index138++;next138=0;});
            }
            panel138.gameObject.SetActive(true);
            index138%=live138.Count;
            panel138.GetComponent<UnityEngine.UI.Image>().raycastTarget=live138.Count>1;
            var row=live138[index138];
            heading138.text=row[0]+(live138.Count>1?"     "+(index138+1)+"/"+live138.Count+"  ›":"");
            detail138.text=row[1];caption138.text=row[2];
        }
        private static TextMeshProUGUI Line138(string key,int top,int size,Color color,TMP_FontAsset font){
            var t=Box(panel138,key,13,top,420,28).gameObject.AddComponent<TextMeshProUGUI>();
            t.font=font;t.fontSize=size;t.color=color;t.richText=false;t.raycastTarget=false;
            t.alignment=TextAlignmentOptions.MidlineLeft;t.textWrappingMode=TextWrappingModes.NoWrap;
            t.overflowMode=TextOverflowModes.Ellipsis;return t;
        }
        private void Row138(List<string[]> rows,Guid id,bool inbound,string state,string custody){
            int a=inbound?peerSeat:replica.FourSeat,b=inbound?replica.FourSeat:peerSeat;
            rows.Add(new[]{Tr138("火箭交割","Rocket transfer")+"     P"+(a+1)+" → P"+(b+1)+"     #"+id.ToString("N").Substring(0,8),
                state,custody+"   ·   "+Player(a,8)+" → "+Player(b,8)});
        }
        internal void Status138(List<string[]> active,List<string[]> done,bool online){
            if(durable==null || replica==null)return;
            string transit=Tr138("归属待签收","In transit");
            string reason=PausedReason??fault;
            string hold=!online?Tr138("对方离线，等待重连","Peer offline, waiting for reconnect"):
                !string.IsNullOrEmpty(reason)?LocaleGT.T(reason):
                LedgerHeld || peerLedgerHeld370 || broken || WaitOrbitPeer118 || Rebuilding372?LocaleGT.T(CheckStage):
                !TradeReady?Tr138("核对交割连接","Checking transfer link"):null;
            var cargo=durable.Cargo;
            if(cargo!=null && IsRocket(cargo) && durable.Id!=Guid.Empty){
                bool ack=delivered && !StoppedBranch370;
                string phase=StoppedBranch370?Tr138("已归档停发，请核对交割记录","Archived, review transfer log"):
                    ack?Tr138("对方已签收","Receipt confirmed"):hold??
                    (sentBytes138>=cargo.Length && emitted138==durable.Id?Tr138("全部分片已排入发送，等待签收","All parts queued, awaiting receipt"):
                    Tr138("发送进度 ","Sending ")+(emitted138==durable.Id?100L*sentBytes138/cargo.Length:0)+"%");
                Row138(ack?done:active,durable.Id,false,phase,ack?Tr138("签收方 ","Received by ")+"P"+(peerSeat+1):transit);
            }
            if(partial138==durable.Receipt || (laneIncoming!=Guid.Empty && laneIncoming!=partial138))partial138=Guid.Empty;
            if(partial138!=Guid.Empty && laneBuffer==null && laneCabin==null)
                Row138(active,partial138,true,hold??Tr138("分片不完整，等待重传","Incomplete data, awaiting retry"),transit);
            if(laneIncoming!=Guid.Empty && laneIncoming!=durable.Receipt){
                if(PartialRocket138){
                    Row138(active,laneIncoming,true,hold??Tr138("已接收分片 ","Parts received ")+(parts137.Length-missing137)+"/"+parts137.Length,transit);
                }else if(laneCabin!=null && laneCabin.Length>=28 && (BitConverter.ToInt32(laneCabin,24)==OrbitRocketCode118 || BitConverter.ToInt32(laneCabin,24)==RocketCode)){
                    Row138(active,laneIncoming,true,hold??(writing!=null?Tr138("正在保存","Saving"):Tr138("接收完成，正在恢复","Received, restoring")),transit);
                }
            }
            if(durable.Receipt==Guid.Empty)return;
            foreach(var craft in Components.Clustercrafts.Items){
                if(craft==null)continue;
                var tag=craft.GetComponent<FlightIdentity>();
                Guid id;
                if(tag==null || tag.Retiring || !Guid.TryParse(tag.Flight,out id) || id!=durable.Receipt || !LocalOrbitCraft118(craft))continue;
                Row138(done,id,true,Tr138("已保存","Saved")+" · W"+tag.Source+" · "+
                    (craft.Status==Clustercraft.CraftStatus.InFlight?Tr138("在轨","In orbit"):craft.Status==Clustercraft.CraftStatus.Grounded?Tr138("已降落","Landed"):Tr138("正在降落","Landing")),
                    Tr138("归属 ","Owner ")+"P"+(replica.FourSeat+1));
                break;
            }
        }
    }
 }
}
