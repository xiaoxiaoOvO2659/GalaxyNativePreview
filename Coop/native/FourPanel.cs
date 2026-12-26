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
            if((failed || slow) && !NativeMod.ClosingRoom && hiddenReview!="init:"+detail){
                Block(new Rect(16,158,510,80),well);
                Text(new Rect(27,161,484,74),detail,amber,15);
                ReviewActions(detail,false,true);ExportButton();return;
            }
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
        private static readonly string[] saveTabs={"订阅","存档","房间与改派","更多"};
        private static string SaveMode(){
            if(Game.Instance==null)return "主菜单";
            if(NativeMod.FourSave){
                var m=NativeMod.FourMarker;
                return m==null || m.FourHomes==null?"多人存档 · 核对中":LocaleGT.T("多人存档 ·")+" "+m.FourHomes.Length+" "+LocaleGT.T("人");
            }
            return NativeMod.IsLocalPair?"双人存档 · 兼容模式":"单人存档";
        }
        private long lastIn,lastOut;
        private float rateAt;
        private string rates="收 —    发 —";
        private static string SpeedText(long bytes,float seconds){
            float kb=bytes/1024f/seconds;
            return kb>=1024?(kb/1024).ToString("0.0")+" MiB/s":kb.ToString("0.0")+" KiB/s";
        }
        private void SampleRates(){
            float now=Time.realtimeSinceStartup;
            long rx=NativeMod.LinkIn,tx=NativeMod.LinkOut;
            if(rateAt>0 && now-rateAt<2 && rx>=lastIn && tx>=lastOut)return;
            rates=rateAt>0 && rx>=lastIn && tx>=lastOut && now>rateAt?
                "收 "+SpeedText(rx-lastIn,now-rateAt)+"     发 "+SpeedText(tx-lastOut,now-rateAt):"收 —    发 —";
            rateAt=now;lastIn=rx;lastOut=tx;
        }
        private bool queuePanel;
        private int heldIndex;
        private string deleteHeld;
        private float confirmHeldUntil;
        private void FourDashboard(){
            var m=NativeMod.FourMarker;
            if(m==null){LocalCheckPanel();return;}
            if(NativeMod.EnrollDone(this))return;
            if(queuePanel){
                var list=NativeMod.HeldGoods();
                if(list.Length==0){queuePanel=false;deleteHeld=null;return;}
                heldIndex=Mathf.Clamp(heldIndex,0,list.Length-1);
                string key=list[heldIndex];
                Text(new Rect(24,70,460,48),LocaleGT.T("已搁置货物")+"    "+(heldIndex+1)+" / "+list.Length,light,19);
                Text(new Rect(24,125,460,45),"ID  "+key.Split('/')[2],mint,15);
                if(Time.realtimeSinceStartup>confirmHeldUntil)deleteHeld=null;
                bool dropping=deleteHeld==key,resuming=deleteHeld=="+"+key;
                Text(new Rect(24,174,465,64),dropping?"确认永久丢弃这批货物？":resuming?"确认转入自动还原？暂时无法解析的物品将保留原始数据。":"重试只还原本笔。继续转入自动还原。搁置保留原始数据，删除仅丢弃本笔货物。",muted,15);
                if(Hit(new Rect(20,250,112,40),"‹",tile,light,17)){heldIndex--;deleteHeld=null;}
                if(Hit(new Rect(141,250,112,40),"›",tile,light,17)){heldIndex++;deleteHeld=null;}
                if(Hit(new Rect(264,250,210,40),"返回",tile,light,15)){queuePanel=false;deleteHeld=null;}
                if(dropping || resuming){
                    if(Hit(new Rect(20,305,222,42),"取消",tile,light,15))deleteHeld=null;
                    if(Hit(new Rect(252,305,222,42),dropping?"确认删除":"确认继续",plum,light,15)){
                        if(!NativeMod.ReleaseGoods(key,dropping))SetStatus(LocaleGT.T("请等待交割和订阅结束"));
                        deleteHeld=null;
                    }
                }else{
                    if(Hit(new Rect(20,305,106,42),"重试",tile,mint,15))NativeMod.RetryStoredOne(key);
                    if(Hit(new Rect(136,305,106,42),"继续",tile,light,15)){deleteHeld="+"+key;confirmHeldUntil=Time.realtimeSinceStartup+15;}
                    if(Hit(new Rect(252,305,106,42),"搁置",tile,light,15)){heldIndex=(heldIndex+1)%list.Length;if(list.Length==1)queuePanel=false;}
                    if(Hit(new Rect(368,305,106,42),"删除",plum,light,15)){deleteHeld=key;confirmHeldUntil=Time.realtimeSinceStartup+15;}
                }
                return;
            }
            bool active=NativeMod.FourActive;
            bool host=m.FourSeat==0;
            var chat=NativeMod.Chat;
            Block(new Rect(4,4,492,37),plum);
            if(!showAssignment && !NativeMod.ChangingOwner){
                Text(new Rect(161,3,210,19),RouteLabel()+"  ·  "+(active && chat!=null?chat.Ping:"未连接"),mint,14,TextAnchor.MiddleCenter);
                Text(new Rect(70,21,392,19),active?(NativeMod.PeerMode?"直连合计   ":"房主通道   ")+rates:"等待连接",light,13,TextAnchor.MiddleCenter);
            }
            int online=Enumerable.Range(0,m.FourHomes.Length).Count(i=>NativeMod.FourOnline(i));
            Text(new Rect(15,1,146,22),NativeMod.Player(m.FourSeat,9)+(host?" · 房主":" · 我"),light,14);
            Text(new Rect(370,1,117,22),active?"在线 "+online+" / "+m.FourHomes.Length:"本地离线",light,14,TextAnchor.MiddleRight);
            var tabs=saveTabs;
            for(int i=0;i<tabs.Length;i++){
                bool on=fourHistoryPage?i==1:showFourStories?i==3:i==(fourLink?2:0);
                if(Page(new Rect(16+128*i,52,125,39),tabs[i],on)){
                    viewEditor=false;fourLink=i==2;fourHistoryPage=i==1;showFourStories=i==3;
                    showAssignment=false;choice=historyError=null;safeList=null;LeaveField();
                }
            }
            if(NativeMod.FourRescuing && (!fourLink || fourHistoryPage || showAssignment || showFourStories)){NativeMod.FourRescuePanel();return;}
            if(NativeMod.ChangingOwner || (showAssignment && fourLink)){
                NativeMod.FourAssignments();
                if(!NativeMod.ChangingOwner && Hit(new Rect(194,5,160,33),"返回房间",tile,light))showAssignment=false;
                return;
            }
            if(fourHistoryPage){HistoryFour();return;}
            if(showFourStories){
                int rows=NativeMod.StoryHeight();
                PrintRuleRow(m,host,103);
                if(!diagnosticOpen){
                    if(Hit(new Rect(16,449,190,36),LocaleGT.Auto?"自适应同步 · 开":"自适应同步 · 关",tile,light,14))LocaleGT.Toggle();
                    if(Hit(new Rect(211,449,161,36),LocaleGT.Language,tile,light,14))LocaleGT.Cycle();
                }
                bool rules=NativeMod.HasGoodsRules;
                int stored=NativeMod.PendingGoodsCount;
                if(rules && Hit(new Rect(16,154,stored>0?316:510,37),"清除本次连接的货物自动处理规则",tile,light,14))NativeMod.ResetGoodsRules();
                if(stored>0 && Hit(new Rect(rules?338:16,154,rules?188:510,37),LocaleGT.T(NativeMod.HeldGoods().Length>0?"已搁置货物":"还原暂存物品")+" · "+stored,tile,light,14)){if(NativeMod.HeldGoods().Length>0)queuePanel=true;else NativeMod.RetryStored();}
                if(!rules && stored==0)Band(154,"公共剧情","个人成就和奖励独立");
                if(rows==0){
                    Text(new Rect(30,204,482,46),"暂无公共剧情",light,20,TextAnchor.MiddleCenter,true);
                    Text(new Rect(35,251,472,56),"好友触发的公共剧情会出现在这里。\n你可以自行选择是否观看。",muted,15,TextAnchor.MiddleCenter);
                }
                ExportButton();
                if(rows>0){
                    storyOffset=GUI.BeginScrollView(new Rect(16,200,510,225),storyOffset,new Rect(0,0,482,rows));
                    NativeMod.DrawStories(new Rect(0,-184,482,rows));GUI.EndScrollView();
                }
                return;
            }
            if(fourLink && Checking){
                Text(new Rect(21,100,496,50),status,light,16);
                CheckPanel();ExportButton();
                if(Hit(new Rect(18,393,506,41),"离开房间，继续本地游戏",tile,light)){
                    PlayOffline();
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
                    if(!active && (NativeMod.FourRetrying || working) && offered==CSteamID.Nil){
                        Band(100,"正在恢复原房间","本地游戏继续");
                        Text(new Rect(24,159,490,88),working?status:"正在等待下一次连接。恢复后自动核对本地进度，离开房间后停止重试。",light,15);
                        if(Hit(new Rect(16,385,510,38),"离线游玩，停止自动连接",tile,light)){
                            PlayOffline();
                        }
                    }else if(!active && !working && !HasLobby){
                        if(offered!=CSteamID.Nil){
                            Text(new Rect(24,97,244,40),inviter+" 邀请你加入",light,15);
                            if(Hit(new Rect(276,97,148,37),"接受邀请",mint,ink)){Join(offered);return;}
                            if(Hit(new Rect(430,97,90,37),"忽略",tile,light))offered=CSteamID.Nil;
                        }else Band(100,"恢复上次连接","存档 "+m.FourId.Substring(0,12));
                        Caption(new Rect(22,141,496,39),NativeMod.OfflineChosen?"离线游玩中，点击一键重连恢复自动连接":host?"使用已有连接，请在「存档」页一键重连。":"存档页可一键重连。星球和火箭归属由房主改派。");
                        NicknameRow(189);
                        if(host){
                            Band(244,"重新建房","Steam 好友可自动重连");
                            if(Hit(new Rect(17,288,252,40),"创建 Steam 房间",tile,light)){createFour=true;Create();if(!working)createFour=false;}
                            if(Hit(new Rect(274,288,252,40),"创建 TCP 房间",tile,light)){NativeMod.BeginFour(true);fourError="";}
                            Text(new Rect(26,346,486,62),"请先建房或重连，等待房主及交接双方在线并暂停。",muted,14);
                        }else{
                            NumberFields(233,true);
                            if(m.FourHomes.Length>=3 && Hit(new Rect(21,383,245,35),"房主离线时与好友直连",tile,light,14)){
                                fourError="";NativeMod.ResumeFriends(this);return;
                            }
                            if(lastFourLobby!=CSteamID.Nil && Hit(new Rect(272,383,249,35),"上次的 Steam 房间",tile,light))Join(lastFourLobby);
                        }
                    }else if(active){
                        string way=NativeMod.PeerMode?"好友直连":steamFour?"Steam":"TCP";
                        Band(100,way+" 联机","Galaxy4-"+m.FourId.Substring(0,12)+"-P"+(m.FourSeat+1));
                        int visitor=NativeMod.VisitorIndex;
                        if(!host && NativeMod.Observing){
                            Text(new Rect(24,146,490,80),NativeMod.VisitStatus,mint,16);
                            if(NativeMod.VisitFile!=null){
                                Text(new Rect(24,225,490,70),System.IO.Path.GetFileName(NativeMod.VisitFile),light,14);
                            }
                        }else if(host && visitor>=0 && offered==CSteamID.Nil){
                            int vacancy=NativeMod.VacantFor(visitor);
                            Text(new Rect(24,145,490,40),LocaleGT.T("观众")+" · "+NativeMod.VisitorName(visitor),mint,17);
                            Text(new Rect(24,183,490,64),vacancy==0?"没有可用的空席位，观众可留在房间。":"批准后发送空席位档。对方载入后，可在改派中分配星球。",light,15);
                            if(vacancy>0 && Hit(new Rect(16,251,250,42),LocaleGT.T("批准空席位")+" P"+(vacancy+1),plum,light,15))NativeMod.AllowVisitor(visitor,true);
                            if(Hit(new Rect(276,251,250,42),"稍后处理",tile,light))NativeMod.AllowVisitor(visitor,false);
                        }else if(NativeMod.IdentityNotice!=null && offered==CSteamID.Nil){
                            Text(new Rect(24,146,489,92),NativeMod.IdentityNotice+" 编号冲突。覆盖只交换本地与来访实体的编号，不删除人员或舱内物资。",amber,15);
                            if(Hit(new Rect(16,251,250,42),"确认覆盖编号",plum,light))NativeMod.DecideIdentity(true);
                            if(Hit(new Rect(276,251,250,42),"保留本地编号",tile,light))NativeMod.DecideIdentity(false);
                        }else if(host && NativeMod.PublicApproval){
                            Text(new Rect(24,146,489,91),"与"+NativeMod.PublicPartner+"的公共结算冲突。确认后采用房主星图资源，旧公共记录不再重放。各自星球、人员和库存保留。",amber,15);
                            if(Hit(new Rect(16,251,310,42),"确认使用房主公共资源",plum,light,15))NativeMod.ApprovePublic();
                            if(Hit(new Rect(334,251,192,42),"稍后处理",tile,light,15))NativeMod.DeferPublic();
                            Text(new Rect(24,300,490,66),"稍后处理不影响联机经营。可从房间页重新核对。",muted,14);
                        }else if(host && NativeMod.FourCodes!=null){
                            SeatsList(140,false);AddressLine(296);
                            Text(new Rect(23,339,494,36),"请把对应的席位码单独发给每位好友。",muted,14);
                        }else if(host && steamFour){
                            NumberHost(149);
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
                            if(NativeMod.PeerMode && offered!=CSteamID.Nil){
                                Text(new Rect(22,287,496,40),inviter+" 邀请你返回 Steam 房间",mint,15);
                                if(Hit(new Rect(16,331,322,38),"接受邀请并切换",mint,ink)){Join(offered);return;}
                                if(Hit(new Rect(346,331,180,38),"忽略邀请",tile,light))offered=CSteamID.Nil;
                            }else Text(new Rect(24,287,496,86),NativeMod.PeerMode?NativeMod.PeerInfo:NativeMod.PrimaryHealth,muted,14);
                        }
                        if(host){
                            if(Hit(new Rect(16,385,173,38),"改派归属",plum,light))showAssignment=true;
                        }else{
                            if(NativeMod.PeerMode){
                                if(Hit(new Rect(16,385,173,38),"返回原房间",mint,ink)){NativeMod.RetryFour(this);return;}
                            }else if(m.FourHomes.Length>2 && Hit(new Rect(16,385,173,38),"转为好友直连",tile,light)){NativeMod.SwitchDirect(this);return;}
                        }
                        if(Hit(new Rect(197,385,329,38),host?"关闭房间，离线游玩":"离开房间，离线游玩",tile,light)){
                            PlayOffline();
                        }
                    }else Text(new Rect(24,165,494,62),status,light,16,TextAnchor.MiddleCenter);
                }catch(Exception e){fourError=e.GetBaseException().Message;NativeMod.SafetyAlert(fourError);}
            }
            string error=!string.IsNullOrEmpty(fourError)?fourError:NativeMod.FourIssue;

            if(host && NativeMod.DeferredPublic && !NativeMod.PublicApproval && active && fourLink){
                if(Hit(new Rect(16,434,510,43),"重新核对公共结算",tile,amber))NativeMod.ReviewPublic();
            }else Text(new Rect(24,431,492,60),error??(fourLink?(active?status:"每人先读取自己的最新存档，再恢复连接。"):(NativeMod.RollbackNotice??"关闭的图层保留上次画面。星际运输与交割始终同步。")),error==null?muted:amber,14);
        }
    }
}
