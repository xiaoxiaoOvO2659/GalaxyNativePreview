using System;
using System.Linq;
using UnityEngine;
using Steamworks;

namespace GalaxyCoop.Native
{
    public sealed partial class SteamLobby
    {
        private bool fourLink,showFourStories,showAssignment;
        private Vector2 storyOffset;
        private void LocalCheckPanel(){
            var c=NativeMod.CurrentCheck();
            if(c==null)return;
            bool failed=c.Error!=null, slow=c.TimedOut;
            string seat=c.Source.FourSeat==0?"房主":"好友";
            string label=failed?"本地多人档核对失败":slow?"本地多人档核对超时":"正在核对本地多人档";
            string detail=NativeMod.ClosingRoom?"上次房间仍在关闭，请返回主菜单重新读档":c.Error??c.Reason;
            Band(56,"本地存档",seat+"   ·   席位 "+(c.Source.FourSeat+1));
            Text(new Rect(20,107,502,42),label,failed||slow?amber:light,20,TextAnchor.MiddleCenter,true);
            Block(new Rect(16,163,510,106),well);
            Text(new Rect(32,171,478,23),failed?"未通过的检查":"当前步骤",muted,14);
            Text(new Rect(32,196,478,64),detail,light,16,TextAnchor.MiddleLeft,true);
            Text(new Rect(20,282,502,32),failed?"跨星操作已暂停":("已等待 "+c.Seconds+" 秒   ·   "+(slow?"仍在自动核对":"无需等待好友上线")),failed||slow?amber:muted,14,TextAnchor.MiddleCenter);
            string action=failed?"请确认读入了自己席位的存档。问题仍在时，请返回主菜单，读取本人最新的安全档。":
                slow?"可以重新核对，或先收起面板。若仍停在这一步，请返回主菜单，重新读取本人存档。":
                "就绪后会自动打开联机面板。重新核对不会回档，也不会重新分配星球。";
            Text(new Rect(34,325,474,66),action,light,15,TextAnchor.MiddleLeft);
            if(Hit(new Rect(16,427,177,47),"收起面板",tile,light)){expanded=false;LeaveField();return;}
            if(KeyButton(new Rect(201,427,325,47),c.Requested?"正在重新核对…":"重新核对",!NativeMod.ClosingRoom && !c.Requested,true))
                NativeMod.RecheckLocal();
        }
        private void FourDashboard(){
            var m=NativeMod.FourMarker;
            if(m==null){LocalCheckPanel();return;}
            if(NativeMod.EnrollDone(this))return;
            bool active=NativeMod.FourActive;
            bool host=m.FourSeat==0;
            var chat=NativeMod.Chat;
            int online=Enumerable.Range(0,m.FourHomes.Length).Count(i=>NativeMod.FourOnline(i));
            Text(new Rect(15,4,175,34),NativeMod.Player(m.FourSeat,9)+(host?" · 房主":" · 我"),light,14);
            Text(new Rect(363,4,124,34),active?"在线 "+online+" / "+m.FourHomes.Length:"本地离线",light,14,TextAnchor.MiddleRight);
            string[] tabs={"订阅","房间",chat!=null && chat.Unread>0?"聊天 "+chat.Unread:"聊天","存档","剧情","改派"};
            for(int i=0;i<tabs.Length;i++){
                bool on=chatTab?i==2:fourHistoryPage?i==3:showFourStories?i==4:showAssignment?i==5:i==(fourLink?1:0);
                if(Page(new Rect(16+85*i,52,83,39),tabs[i],on)){viewEditor=false;fourLink=i==1;fourHistoryPage=i==3;showFourStories=i==4;showAssignment=i==5;choice=historyError=null;safeList=null;chatTab=i==2;focusDraft=chatTab;LeaveField();}
            }
            if(NativeMod.FourRescuing && (!fourLink || fourHistoryPage || chatTab || showAssignment || showFourStories)){NativeMod.FourRescuePanel();return;}
            if(NativeMod.ChangingOwner || (showAssignment && !chatTab && !fourHistoryPage)){NativeMod.FourAssignments();return;}
            if(chatTab && chat!=null){DrawChat(chat);return;}
            if(fourHistoryPage){HistoryFour();return;}
            if(showFourStories){
                int rows=NativeMod.StoryHeight();
                Band(102,"公共剧情","个人成就和奖励独立");
                if(rows==0){
                    Text(new Rect(30,204,482,46),"暂无公共剧情",light,20,TextAnchor.MiddleCenter,true);
                    Text(new Rect(35,251,472,56),"好友触发的公共剧情会出现在这里。\n你可以自行选择是否观看。",muted,15,TextAnchor.MiddleCenter);
                }
                if(rows>0){
                    storyOffset=GUI.BeginScrollView(new Rect(16,164,510,290),storyOffset,new Rect(0,0,482,rows));
                    NativeMod.DrawStories(new Rect(0,-184,482,rows));GUI.EndScrollView();
                }
                return;
            }
            if(!fourLink){
                if(viewEditor){DrawViews(m);return;}
                Band(100,"星球归属","其他玩家的星球仅供查看");
                for(int i=0;i<m.FourHomes.Length;i++){
                    var planets=NativeMod.Published(m,i);

                    bool mine=i==m.FourSeat;
                    float y=136+i*49;
                    Block(new Rect(16,y,510,46),mine?new Color32(86,61,85,255):tile);
                    SeatTag(i,24,y+9);
                    if(planets.Length==0){
                        Text(new Rect(162,y,192,46),"暂无所属星球",light,15);
                        Text(new Rect(354,y,160,46),"可接收改派",muted,14,TextAnchor.MiddleRight);
                        continue;
                    }
                    int id=planets[0];
                    var world=ClusterManager.Instance.GetWorld(id);
                    WorldArt(world,new Rect(154,y+3,43,40));
                    string name=world==null?"W"+id:world.GetProperName();
                    if(planets.Length>1)name+=" 等 "+planets.Length+" 颗";
                    Text(new Rect(205,y,170,46),name,light,15,TextAnchor.MiddleLeft,true);
                    int count;m.ReceivedByWorld.TryGetValue(id,out count);
                    Text(new Rect(370,y,144,46),mine?"我在经营":!NativeMod.FourOnline(i)?"离线副本":
                        count==0?"等待订阅":"只读   ·   已订阅",mine?pink:NativeMod.FourOnline(i)?mint:muted,14,TextAnchor.MiddleRight);
                }
                DrawViewBar();
            }else{
                try{
                    if(!active && !working && !HasLobby){
                        Band(100,"恢复上次连接","存档 "+m.FourId.Substring(0,12));
                        if(Hit(new Rect(16,140,510,40),NativeMod.RetryCaption,mint,ink)){
                            fourError="";NativeMod.RetryFour(this);return;
                        }
                        NicknameRow(189);
                        if(host){
                            Band(244,"重新建房","重建后请重新邀请好友");
                            if(Hit(new Rect(17,288,252,40),"创建 Steam 房间",tile,light)){createFour=true;Create();if(!working)createFour=false;}
                            if(Hit(new Rect(274,288,252,40),"创建 TCP 房间",tile,light)){NativeMod.BeginFour(true);fourError="";}
                            Text(new Rect(26,346,486,62),"沿用上次 TCP 地址和席位码时，选择「一键重连」。",muted,14);
                        }else{
                            Band(234,"其他连接方式","也可接受房主的 Steam 邀请");
                            JoinFields(268,true);
                            if(m.FourHomes.Length>=3 && Hit(new Rect(21,383,245,35),"房主离线时与好友直连",tile,light,14)){
                                fourError="";NativeMod.ResumeFriends(this);return;
                            }
                            if(lastFourLobby!=CSteamID.Nil && Hit(new Rect(272,383,249,35),"上次的 Steam 房间",tile,light))Join(lastFourLobby);
                        }
                    }else if(active){
                        string way=NativeMod.PeerMode?"好友直连":steamFour?"Steam":"TCP";
                        Band(100,way+" 联机","Galaxy4-"+m.FourId.Substring(0,12)+"-P"+(m.FourSeat+1));
                        if(host && NativeMod.FourCodes!=null){
                            SeatsList(140,false);AddressLine(296);
                            Text(new Rect(23,339,494,36),"请把对应的席位码单独发给每位好友。",muted,14);
                        }else if(host && steamFour){
                            if(Hit(new Rect(20,155,501,40),"邀请 Steam 好友",mint,ink))Invite();
                            if(showFriends)FourFriends();
                        }else{
                            int k=0;
                            for(int i=0;i<m.FourHomes.Length;i++){
                                if(i==m.FourSeat)continue;
                                float y=140+48*k++;
                                Block(new Rect(16,y,510,45),tile);SeatTag(i,24,y+9);
                                Text(new Rect(164,y,186,45),i==0?"房主":"好友",light,15);
                                string route=NativeMod.RouteName(i);
                                Text(new Rect(337,y,176,45),i==0 && NativeMod.FourOnline(0)?way+"   ·   已连接":route,
                                    !NativeMod.FourOnline(i)?muted:route=="房主中转"?amber:mint,15,TextAnchor.MiddleRight);
                            }
                            Text(new Rect(24,287,496,86),NativeMod.PeerMode?NativeMod.PeerInfo:NativeMod.FourOnline(0)?
                                "好友间优先直连，连接失败时自动由房主转发。":"正在核对房间，原连接最多保留 30 秒。",muted,14);
                        }
                        if(Hit(new Rect(16,385,510,38),host?"关闭房间，继续本地游戏":"离开房间，继续本地游戏",tile,light)){
                            NativeMod.StopFourRetry();CloseFour();
                        }
                    }else Text(new Rect(24,165,494,62),status,light,16,TextAnchor.MiddleCenter);
                }catch(Exception e){fourError=e.GetBaseException().Message;}
            }
            string error=!string.IsNullOrEmpty(fourError)?fourError:NativeMod.FourIssue;
            if(fourLink && error==null)PrintRuleRow(m,host,430);
            Text(fourLink && error==null?new Rect(20,468,502,32):new Rect(24,434,492,60),error??(fourLink?(active?status:"每人先读取自己的最新存档，再恢复连接。"):"关闭的图层保留上次画面。星际运输与交割始终同步。"),error==null?muted:amber,14);
        }
    }
}
