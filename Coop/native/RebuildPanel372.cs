using System;
using UnityEngine;

namespace GalaxyCoop.Native {
    public sealed partial class SteamLobby {
        // Keep confirmations scoped to this loaded session, seat and request.
        private NativeMod.TransferLog rebuildLog372;
        private int rebuildPeer372=-1;
        private Guid rebuildId372;
        private readonly Guid[] deferredRebuild372=new Guid[OpeningProtocol.SeatCapacity];
        private bool acceptRebuild372;

        private void CloseRebuild372(){
            rebuildLog372=null;
            acceptRebuild372=false;
            Array.Clear(deferredRebuild372,0,deferredRebuild372.Length);
        }

        private int IncomingRebuild372(bool skipDeferred){
            var m=NativeMod.FourMarker;
            if(m==null || m.FourHomes==null || !NativeMod.FourActive)return -1;
            for(int i=0;i<m.FourHomes.Length && i<deferredRebuild372.Length;i++){
                if(i!=m.FourSeat && NativeMod.RebuildState372(i)==2 &&
                   (!skipDeferred || deferredRebuild372[i]!=NativeMod.RebuildToken372(i)))return i;
            }
            return -1;
        }

        private void OpenRebuild372(int peer){
            rebuildLog372=NativeMod.Transfers;
            rebuildPeer372=peer;
            rebuildId372=peer<0?Guid.Empty:NativeMod.RebuildToken372(peer);
            acceptRebuild372=false;
            confirmGoods=confirmReview=null;
        }

        private Vector2 rebuildScroll;
        private void ChooseRebuild372(int count,int me){
            Band(62,"重建交割关系","仅限双方");
            Text(new Rect(23,102,500,61),"选择一名交割持续异常的队友。请先尝试重试或读取匹配的存档。",light,15);
            int y=175;
            rebuildScroll=GUI.BeginScrollView(new Rect(0,y,544,248),rebuildScroll,new Rect(0,y,526,(count-1)*80));
            for(int i=0;i<count;i++){
                if(i==me)continue;
                int state=NativeMod.RebuildState372(i);
                string blocked=state==0?NativeMod.RebuildBlock372(i):null;
                Block(new Rect(16,y,510,72),well);
                Text(new Rect(29,y+3,311,29),NativeMod.Player(i),light,16,TextAnchor.MiddleLeft,true,false);
                if(blocked!=null)Text(new Rect(29,y+30,310,38),blocked,amber,13,TextAnchor.MiddleLeft,false,false);
                else Text(new Rect(29,y+30,310,38),state==1?"等待对方确认":state==2?"收到重建请求":state==3?"正在重建交割关系":"双方确认后生效",muted,14);
                if(KeyButton(new Rect(352,y+14,161,44),state==2?"查看重建请求":state!=0?"查看重建进度":"发起重建",blocked==null,state==2)){
                    GUI.EndScrollView();OpenRebuild372(i);return;
                }
                y+=80;
            }
            GUI.EndScrollView();
            if(KeyButton(new Rect(16,428,510,44),"返回记录"))rebuildLog372=null;
        }

        private bool RebuildPanel372(){
            var log=NativeMod.Transfers;
            var m=NativeMod.FourMarker;
            if(log==null || m==null || m.FourHomes==null || NativeMod.NeedsRecovery ||
               NativeMod.ChangingOwner || NativeMod.FourRescuing){
                if(rebuildLog372!=null)CloseRebuild372();
                return false;
            }
            if(rebuildLog372!=null && rebuildLog372!=log)CloseRebuild372();
            if(rebuildLog372==null){
                // An incoming request must not replace a decision already on screen.
                if(confirmReview!=null || confirmGoods!=null || queuePanel)return false;
                int incoming=IncomingRebuild372(true);
                if(incoming<0)return false;
                OpenRebuild372(incoming);
            }
            int peer=rebuildPeer372;
            if(peer<0){ChooseRebuild372(m.FourHomes.Length,m.FourSeat);return true;}
            if(peer>=m.FourHomes.Length || peer==m.FourSeat || rebuildId372!=NativeMod.RebuildToken372(peer)){
                rebuildLog372=null;
                return false;
            }
            int state=NativeMod.RebuildState372(peer);
            bool incomingRequest=state==2;
            string blocked=state==0 || incomingRequest?NativeMod.RebuildBlock372(peer):NativeMod.RebuildProblem372(peer);
            Band(62,"重建交割关系",state==0?"发起前确认":state==1?"等待对方确认":incomingRequest?"收到重建请求":"正在重建交割关系");
            Block(new Rect(16,108,510,69),well);
            Text(new Rect(28,111,485,25),incomingRequest?"请求来自":"交割对象",muted,14);
            Text(new Rect(28,136,485,36),NativeMod.Player(peer),mint,19,TextAnchor.MiddleLeft,true,false);
            Text(new Rect(24,186,493,60),"仅重建你们两人的交割记录。各自保留当前殖民地、人员、载具和库存。公共资源结算不变。",light,15);
            Block(new Rect(16,252,510,84),well);
            Text(new Rect(28,256,485,76),"旧记录会归档。在途交割停止发送，不会自动补发或退款，尚未抵达的人员、载具或物资可能丢失。",amber,15);
            if(blocked!=null)Text(new Rect(24,340,493,72),blocked,amber,14,TextAnchor.MiddleLeft,false,false);
            else Text(new Rect(24,340,493,72),state==0?"对方同意后才会重建。若要找回原交割，请返回并读取匹配的存档。":
                state==1?"已发送请求。可返回游戏等待，或在对方同意前撤回。":
                state==3?"双方已同意。正在保存并核对新的交割记录。":
                acceptRebuild372?"确认放弃旧交割的自动续传，与这名玩家重新开始交割？":"同意前请核对队友和在途交割。稍后可重新打开联机面板处理。",muted,14);
            if(incomingRequest && !acceptRebuild372){
                if(KeyButton(new Rect(16,427,155,46),"拒绝")){
                    if(NativeMod.ReplyRebuild372(peer,false))rebuildLog372=null;
                }else if(KeyButton(new Rect(180,427,161,46),"稍后处理")){
                    deferredRebuild372[peer]=rebuildId372;rebuildLog372=null;
                }else if(KeyButton(new Rect(350,427,176,46),"同意重建",blocked==null,true))acceptRebuild372=true;
            }else if(state==3){
                if(KeyButton(new Rect(16,427,510,46),"返回"))rebuildLog372=null;
            }else if(KeyButton(new Rect(16,427,248,46),"返回")){
                if(incomingRequest)acceptRebuild372=false;
                else rebuildLog372=null;
            }else if(KeyButton(new Rect(273,427,253,46),state==0?"确认发送请求":state==1?"撤回重建请求":"确认重建",blocked==null,state!=1)){
                bool ok=state==0?NativeMod.RequestRebuild372(peer):NativeMod.ReplyRebuild372(peer,incomingRequest);
                if(ok){
                    if(state==1)rebuildLog372=null;
                    else OpenRebuild372(peer);
                }
            }
            return true;
        }
    }
}
