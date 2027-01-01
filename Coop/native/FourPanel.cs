using System;
using System.Linq;
using UnityEngine;
using Steamworks;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static bool DrawRelease114(SteamLobby ui){
            return four!=null && (four.DrawChoice115(ui) || four.ReleasePanel114(ui));
        }
        internal static void CancelForce114(){if(four!=null)four.CancelReview114();}
        private sealed partial class FourSession {
            private Assignment review114;
            private bool sourceOnline114,targetOnline114,onlineClick114,confirmedForce114;
            private string branchReview114;
            private float reviewReady114;
            private int releaseArmed114=-1,releaseDest114=-1;
            private float releasePressed114;
            private string releaseError114;

            private bool MissingParty114(int source,int dest,int world,Guid ship){
                return me==0 && world>=0 && ship==Guid.Empty && source>=0 && source<Size &&
                    dest>=0 && dest<Size && source!=dest && (!Online(source) || !Online(dest));
            }
            private void ReviewForce114(int source,int dest,int world){
                confirmKey=assignInfo=null;
                review114=new Assignment{World=world,From=source,To=dest,Before=Epoch};
                branchReview114=Branch;sourceOnline114=Online(source);targetOnline114=Online(dest);
                reviewReady114=Time.realtimeSinceStartup+.4f;
            }
            internal void CancelReview114(){review114=null;confirmKey=null;confirmedForce114=false;}
            private void DrawForce114(SteamLobby ui){
                var a=review114;
                if(!FourActive || me!=0 || a.Before!=Epoch || branchReview114!=Branch || SeatOf(Mark,a.World)!=a.From ||
                   !MissingParty114(a.From,a.To,a.World,Guid.Empty) || Online(a.From)!=sourceOnline114 || Online(a.To)!=targetOnline114){
                    CancelReview114();assignInfo="在线状态或归属已变化，请重新选择。";return;
                }
                ui.Caption(new Rect(22,101,496,38),"确认离线改派",2,19);
                ui.Card(new Rect(18,146,506,54));
                ui.Caption(new Rect(28,149,484,26),"W"+a.World+"     "+Player(a.From,12)+"   →   "+Player(a.To,12),0,16);
                ui.Caption(new Rect(28,175,484,23),sourceOnline114?"接收方离线":targetOnline114?"原主人离线":"交接双方均离线",3);
                ui.Caption(new Rect(24,206,494,68),"会比较房主和在线玩家的副本。接收人离线时由房主暂存，上线后再与本地进度核对。",0,15);
                ui.Caption(new Rect(24,278,494,62),"副本可能缺少复制人、建筑或库存。原主人的进度不会自动合并。",2,15);
                ui.Caption(new Rect(24,342,494,61),a.From==me?"你将交出本地星球，清退此星球上的人员和停靠火箭。":"原主人重新连接时再处理本地星球。",0,15);
                if(ui.KeyButton(new Rect(18,422,244,42),"取消")){CancelReview114();return;}
                if(ui.KeyButton(new Rect(272,422,252,42),"确认按副本改派",Time.realtimeSinceStartup>=reviewReady114,true)){
                    try{confirmedForce114=true;RequestAssignment(a.From,a.To,a.World,Guid.Empty);}
                    catch(Exception e){assignInfo=e.GetBaseException().Message;}
                    finally{CancelReview114();}
                }
            }
            internal bool ReleasePanel114(SteamLobby ui){
                if(releaseWorld114<0){releaseArmed114=-1;releaseError114=null;return false;}
                if(releaseTo114==me){
                    bool older=current114!=null && current114.ReviewBranch117;
                    ui.Caption(new Rect(22,90,496,50),"W"+releaseWorld114+" · "+LocaleGT.T(older?"已连接，星球归属待核对，保留本地副本":"离线改派未保存，保留原档"),2,16);
                    ui.Caption(new Rect(24,162,494,100),older?"房主和本机存档分支不同。确认后先备份本机存档，再接收房主的改派。":"上次接管未完成。请检查存档空间和权限，再重试接收。也可选择离线游玩。",0,15);
                    if(ui.KeyButton(new Rect(18,422,244,42),"离线游玩"))ResolveRelease114(false);
                    else if(ui.KeyButton(new Rect(272,422,252,42),older?"确认接收":"重试",true,true))ResolveRelease114(true);
                    return true;
                }
                float elapsed=Time.realtimeSinceStartup-releasePressed114;
                bool armed=releaseArmed114==releaseWorld114 && releaseDest114==releaseTo114 && elapsed<15;
                ui.Caption(new Rect(22,63,496,44),"房主已改派这颗星球",2,19);
                ui.Card(new Rect(18,116,506,50));
                ui.Caption(new Rect(28,119,484,43),"W"+releaseWorld114+"     "+Player(me,12)+"   →   "+Player(releaseTo114,12),0,16);
                ui.Caption(new Rect(24,173,494,76),"交出前会先备份当前进度。交出后，这颗星球改为只读，其他星球保留。",0,15);
                ui.Caption(new Rect(24,253,494,68),"此星球的本地人员和停靠火箭将被清退。库存不会合并到新主人存档。",2,15);
                ui.Caption(new Rect(24,325,494,75),releaseError114??(armed?"请再次确认。交出后只能从备份找回此星球的本地进度。":"选择离线游玩可保留当前存档，稍后再处理。"),armed || releaseError114!=null?2:3,15);
                bool offline=ui.KeyButton(new Rect(18,422,244,42),"离线游玩");
                bool accept=ui.KeyButton(new Rect(272,422,252,42),armed?"确认清退并交出":"备份并交出",
                    !armed || elapsed>=.4f,true);
                if(accept && !armed){
                    releaseArmed114=releaseWorld114;releaseDest114=releaseTo114;
                    releasePressed114=Time.realtimeSinceStartup;releaseError114=null;
                }else if(offline || accept){
                    releaseArmed114=-1;releaseError114=null;
                    try{ResolveRelease114(accept);}
                    catch(Exception e){releaseError114=e.GetBaseException().Message;}
                }
                return true;
            }
        }
    }
    public sealed partial class SteamLobby
    {
        internal void ShowRelease114(){
            diagnosticOpen=queuePanel=false;
            ShowRoomMode(true);
        }
        private object inspectPublic392;
        private bool fourLink,showFourStories,showAssignment;
        private Vector2 storyOffset;
        private void LocalCheckPanel(){
            var c=NativeMod.CurrentCheck();
            if(c==null)return;
            bool failed=c.Error!=null, slow=c.TimedOut;
            string seat=c.Source.FourSeat==0?"房主":"好友";
            bool joining=c.Source.ReserveChoosing && c.Source.SelectedCrew113!=null;
            string label=failed?"本地多人档核对失败":slow?"本地多人档核对超时":joining?"正在加入殖民地":"正在核对本地多人档";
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
            Text(new Rect(20,282,502,32),failed?"跨星操作已暂停":("已等待 "+c.Seconds+" 秒   ·   "+(slow||joining?"仍在自动核对":"无需等待好友上线")),failed||slow?amber:muted,14,TextAnchor.MiddleCenter);
            string action=failed?"请确认读入了自己席位的存档。问题仍在时，请返回主菜单，读取本人最新的安全档。":
                slow?"可以重新核对，或先收起面板。若仍停在这一步，请返回主菜单，重新读取本人存档。":
                "就绪后会自动打开联机面板。重新核对不会回档，也不会重新分配星球。";
            Text(new Rect(34,325,474,66),action,light,15,TextAnchor.MiddleLeft);
            if(Hit(new Rect(16,427,177,47),"收起面板",tile,light)){expanded=false;LeaveField();return;}
            if(KeyButton(new Rect(201,427,325,47),c.Requested?"正在重新核对…":"重新核对",!NativeMod.ClosingRoom && !c.Requested,true))
                NativeMod.RecheckLocal();
        }
        private Vector2 rosterScroll;
        private void RoomRoster(SubscribedPlanet m,string way,float top,bool codes){
            int count=m.FourHomes.Length;
            int height=codes?148:top>180?178:148;
            int stride=count<=3?46:37;
            float right=count*stride>height?510:526;
            rosterScroll=GUI.BeginScrollView(new Rect(0,top,544,height),rosterScroll,new Rect(0,top,right,count*stride));
            for(int i=0;i<count;i++){
                if((i+1)*stride<rosterScroll.y || i*stride>rosterScroll.y+height)continue;
                bool mine=i==m.FourSeat,online=mine || NativeMod.FourOnline(i);
                float y=top+stride*i,h=stride-3;
                var row=new Rect(16,y,right-16,h);
                Block(row,mine?focus:tile);
                Block(new Rect(16,y,3,h),SeatColor(i));
                Text(new Rect(28,y,171,h),NativeMod.Player(i,16),SeatColor(i),15,TextAnchor.MiddleLeft,true,false);
                string role=i==0?(mine?"房主（我）":"房主"):mine?"（我）":"";
                Text(new Rect(202,y,90,h),role,light,14);
                bool copy=codes && !mine && i>0 && i<=NativeMod.FourCodes.Length;
                string key="复制席位码"+(i-1);
                bool hover=row.Contains(Event.current.mousePosition);
                if(hover && Event.current.type==EventType.Repaint)fullText=NativeMod.Player(i,32)+(copy?"  ·  "+LocaleGT.T("复制席位码"):"");
                if(copy && (hover || !online || CopyText(key)!=key)){
                    Text(new Rect(293,y,right-305,h),CopyText(key)==key?"复制席位码":"已复制",light,14,TextAnchor.MiddleRight);
                }else{
                    string route=mine?NativeMod.SeatCycle(i):!online?"离线":i==0?way:NativeMod.RouteName(i);
                    int delay=online && !mine?NativeMod.SeatDelay(i):0;
                    Text(new Rect(293,y,right-305,h),LocaleGT.T(route)+(delay>0?"   "+delay+" ms":""),!online?muted:delay>300?amber:mint,14,TextAnchor.MiddleRight);
                }
                if(copy && GUI.Button(row,GUIContent.none,GUIStyle.none))CopyValue(NativeMod.FourCodes[i-1],key);
            }
            GUI.EndScrollView();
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
        private string rescuePath124,rescueKey124;
        private int heldIndex;
        private string deleteHeld;
        private float confirmHeldUntil;
        private void FourDashboard(){
            var m=NativeMod.FourMarker;
            if(m==null){LocalCheckPanel();return;}
            if(DrawOutlet142())return;
            if(NativeMod.DrawRelease114(this))return;
            if(NativeMod.EnrollDone(this))return;
            if(queuePanel){
                var list=NativeMod.HeldGoods();
                if(list.Length==0){queuePanel=false;deleteHeld=null;return;}
                heldIndex=Mathf.Clamp(heldIndex,0,list.Length-1);
                string key=list[heldIndex];
                Text(new Rect(24,70,460,48),LocaleGT.T("已搁置货物")+"    "+(heldIndex+1)+" / "+list.Length,light,19);
                Text(new Rect(24,110,460,45),"ID  "+key.Split('/')[2],mint,15);
                if(Time.realtimeSinceStartup>confirmHeldUntil)deleteHeld=null;
                bool dropping=deleteHeld==key,resuming=deleteHeld=="+"+key;
                bool rocket119=NativeMod.HeldRocket119(key);
                if(rocket119 && deleteHeld=="!"+key){
                    Text(new Rect(24,159,465,108),"确认永久拆除这艘火箭？乘员及库存将转移到目标星球，无法解析的物品暂存。船体、舱内建筑和环境不会保留。",light,16);
                    if(Hit(new Rect(20,282,222,42),"取消",tile,light,15))deleteHeld=null;
                    if(Hit(new Rect(252,282,222,42),"确认拆船",plum,light,15)){
                        deleteHeld=null;
                        if(!NativeMod.RequestDismantle125(key))SetStatus(LocaleGT.T("请等待交割和订阅结束"));
                    }
                    return;
                }
                if(rocket119 && !resuming && !dropping)Text(new Rect(24,154,465,90),NativeMod.RocketNote124(key),light,15,TextAnchor.MiddleLeft,false,false);
                else Text(new Rect(24,174,465,64),rocket119?LocaleGT.T(dropping?"仅删除提醒，火箭、乘员和货物保留，可手动还原。":"确认自动还原整艘火箭？失败后将返回搁置列表，无需重新发送。"):dropping?"确认永久丢弃这批货物？":resuming?"确认转入自动还原？暂时无法解析的物品将保留原始数据。":"重试只还原本笔。继续转入自动还原。搁置保留原始数据，删除仅丢弃本笔货物。",muted,15);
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
                    if(rocket119){
                        if(Hit(new Rect(20,358,140,40),"重新检查",tile,mint,15))NativeMod.CheckRocket124(key);
                        if(Hit(new Rect(171,358,155,40),"导出诊断包",tile,light,15)){
                            rescueKey124=key;rescuePath124=NativeMod.ExportRocket124(key);
                        }
                        if(Hit(new Rect(337,358,137,40),"紧急拆船",plum,light,15)){deleteHeld="!"+key;confirmHeldUntil=Time.realtimeSinceStartup+30;}
                        if(rescueKey124!=key)Text(new Rect(24,406,465,70),"整船已保留，无需重发。回档重发可能产生不同编号，若已到站，请勿重复恢复同一艘船。诊断包含玩家数据，请妥善保管。",muted,14);
                        if(rescueKey124==key)Text(new Rect(24,402,465,85),rescuePath124==null?LocaleGT.T("导出失败，请检查本地目录和磁盘空间"):LocaleGT.T("诊断包已导出")+"\n"+rescuePath124,muted,13,TextAnchor.MiddleLeft,false,false);
                    }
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
                Text(new Rect(70,21,392,19),active?(NativeMod.PeerMode?"直连合计   ":"房主通道   ")+LocaleGT.T(rates):"等待连接",light,13,TextAnchor.MiddleCenter);
            }
            int online=Enumerable.Range(0,m.FourHomes.Length).Count(i=>NativeMod.FourOnline(i));
            Text(new Rect(15,1,146,22),NativeMod.Player(m.FourSeat,9)+(host?" · 房主":" · 我"),light,14);
            Text(new Rect(370,1,117,22),active?"在线 "+online+" / "+m.FourHomes.Length:"本地离线",light,14,TextAnchor.MiddleRight);
            var tabs=saveTabs;
            for(int i=0;i<tabs.Length;i++){
                bool on=fourHistoryPage?i==1:showFourStories?i==3:i==(fourLink?2:0);
                if(Page(new Rect(16+128*i,52,125,39),tabs[i],on)){
                    NativeMod.CancelForce114();
                    inspectPublic392=null;transferPage=false;viewEditor=false;fourLink=i==2;fourHistoryPage=i==1;showFourStories=i==3;
                    showAssignment=false;choice=historyError=null;safeList=null;LeaveField();
                }
            }
            if(NativeMod.FourRescuing && (!fourLink || fourHistoryPage || showAssignment || showFourStories)){NativeMod.FourRescuePanel();return;}
            if(NativeMod.ChangingOwner || (showAssignment && fourLink)){
                NativeMod.FourAssignments();
                if(!NativeMod.ChangingOwner && Hit(new Rect(194,5,160,33),"返回房间",tile,light)){NativeMod.CancelForce114();showAssignment=false;}
                return;
            }
            if(fourHistoryPage){if(transferPage)DrawTransfers();else HistoryFour();return;}
            if(showFourStories){
                int rows=NativeMod.StoryHeight();
                PrintRuleRow(m,host,103);
                if(!diagnosticOpen){
                    Text(new Rect(16,410,510,36),"网络慢时优先刷新当前星球，降低远端人物动画帧率。",muted,13,TextAnchor.MiddleCenter);
                    if(Hit(new Rect(16,449,190,36),LocaleGT.Auto?"网络忙时降频 · 开":"网络忙时降频 · 关",tile,light,14))LocaleGT.Toggle();
                    if(Hit(new Rect(211,449,161,36),LocaleGT.Language,tile,light,14))LocaleGT.Cycle();
                }
                bool rules=NativeMod.HasGoodsRules;
                int stored=NativeMod.PendingGoodsCount;
                if(rules && Hit(new Rect(16,154,stored>0?316:510,37),"清除本次连接的货物自动处理规则",tile,light,14))NativeMod.ResetGoodsRules();
                if(stored>0 && Hit(new Rect(rules?338:16,154,rules?188:510,37),LocaleGT.T(NativeMod.HeldGoods().Length>0?"已搁置货物":"还原暂存物品")+" · "+stored,tile,light,14)){if(NativeMod.HeldGoods().Length>0)queuePanel=true;else NativeMod.RetryStored();}
                if(!rules && stored==0)Band(154,"公共剧情","个人奖励独立");
                TeamRow368(m);
                if(rows==0){
                    Text(new Rect(30,244,482,46),"暂无公共剧情",light,20,TextAnchor.MiddleCenter,true);
                    Text(new Rect(35,291,472,56),"好友触发的公共剧情会出现在这里。\n你可以自行选择是否观看。",muted,15,TextAnchor.MiddleCenter);
                }
                ExportButton();
                if(rows>0){
                    storyOffset=GUI.BeginScrollView(new Rect(16,241,510,165),storyOffset,new Rect(0,0,482,rows));
                    NativeMod.DrawStories(new Rect(0,-184,482,rows));GUI.EndScrollView();
                }
                return;
            }
            if(fourLink && Checking && !NativeMod.PeerMode){
                Text(new Rect(21,100,496,50),status,light,16);
                CheckPanel();ExportButton();
                if(Hit(new Rect(18,393,506,41),"离开房间，继续本地游戏",tile,light)){
                    PlayOffline();
                }
                return;
            }
            if(!fourLink){
                DrawViews(m);return;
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
                            Text(new Rect(26,346,486,62),"建房后即可改派星球，队友无需全部在线。",muted,14);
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
                            if(NativeMod.CanAdd388 && (NativeMod.FourCodes==null || visitor==NativeMod.Seats-1)){
                                Text(new Rect(24,183,490,60),vacancy>0?"先使用观战席，分配预留星球后再选人。":"仅房主与新玩家参与，其他玩家可继续经营。",light,15);
                                if(Hit(new Rect(16,251,250,42),"分配预留星球",plum,light,15)){NativeMod.Select388(visitor);showAssignment=true;}
                            }else Text(new Rect(24,183,490,64),vacancy==0?"没有可用的空席位，观众可留在房间。":"批准后发送空席位档。对方载入后，可在改派中分配星球。",light,15);
                            if(vacancy>0 && Hit(new Rect(16,NativeMod.CanAdd388?302:251,250,42),LocaleGT.T("批准空席位")+" P"+(vacancy+1),plum,light,15))NativeMod.AllowVisitor(visitor,true);
                            if(Hit(new Rect(276,251,250,42),"稍后处理",tile,light))NativeMod.AllowVisitor(visitor,false);
                        }else if(NativeMod.IdentityNotice!=null && offered==CSteamID.Nil){
                            Text(new Rect(24,146,489,92),NativeMod.IdentityNotice+" 编号冲突。覆盖只交换本地与来访实体的编号，不删除人员或舱内物资。",amber,15);
                            if(Hit(new Rect(16,251,250,42),"确认覆盖编号",plum,light))NativeMod.DecideIdentity(true);
                            if(Hit(new Rect(276,251,250,42),"保留本地编号",tile,light))NativeMod.DecideIdentity(false);
                        }else if(host && NativeMod.FourCodes!=null){
                            RoomRoster(m,way,140,true);AddressLine(296);
                            if(NativeMod.CanAdd388 && Hit(new Rect(20,338,490,35),"复制新玩家席位码",plum,light)){
                                try{CopyValue(NativeMod.NewCode388(),"P"+(NativeMod.Seats+1));}catch(Exception e){SetStatus(e.Message);}
                            }else if(!NativeMod.CanAdd388)Text(new Rect(23,339,494,36),m.FourHomes.Length>4?"点击好友行复制席位码，请单独发送。":"请把对应的席位码单独发给每位好友。",muted,14);
                        }else if(host && steamFour){
                            NumberHost(149);
                            if(showFriends)FourFriends();else RoomRoster(m,way,198,false);
                        }else{
                            RoomRoster(m,way,138,false);
                            if(NativeMod.PeerMode && offered!=CSteamID.Nil){
                                Text(new Rect(22,287,496,40),inviter+" 邀请你返回 Steam 房间",mint,15);
                                if(Hit(new Rect(16,331,322,38),"接受邀请并切换",mint,ink)){Join(offered);return;}
                                if(Hit(new Rect(346,331,180,38),"忽略邀请",tile,light))offered=CSteamID.Nil;
                            }else Text(new Rect(24,287,496,86),NativeMod.PeerMode?NativeMod.PeerInfo:NativeMod.PrimaryHealth,muted,14);
                        }
                        if(host && inspectPublic392!=null && inspectPublic392==NativeMod.SettlementTarget392){
                            Text(new Rect(19,382,502,62),NativeMod.PublicPartner+" · "+LocaleGT.T("仅覆盖公共星图资源，不重放旧记录。各自星球、人员和库存保留。稍后处理将在双方在线时自动核对。"),amber,14);
                            if(Hit(new Rect(16,449,250,39),"确认使用房主公共资源",plum,light,14)){NativeMod.ApprovePublic();inspectPublic392=null;}
                            if(Hit(new Rect(273,449,134,39),"稍后处理",tile,light,14)){NativeMod.DeferPublic();inspectPublic392=null;}
                            if(Hit(new Rect(414,449,112,39),"返回房间",tile,light,14))inspectPublic392=null;
                            return;
                        }
                        inspectPublic392=null;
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

            if(host && active && fourLink && NativeMod.PendingSeat390){
                if(Hit(new Rect(16,434,510,43),NativeMod.CancelText390,tile,amber))NativeMod.CancelSeat390();
            }else if(host && active && fourLink && NativeMod.PublicApproval){
                Text(new Rect(22,434,326,43),NativeMod.PublicPartner+" · "+LocaleGT.T("公共结算记录不同"),amber,14);
                if(Hit(new Rect(351,434,175,43),"重新核对公共结算",tile,amber,14))inspectPublic392=NativeMod.SettlementTarget392;
            }else if(host && NativeMod.DeferredPublic && !NativeMod.PublicApproval && active && fourLink){
                if(Hit(new Rect(16,434,510,43),"重新核对公共结算",tile,amber))NativeMod.ReviewPublic();
            }else Text(new Rect(24,431,492,60),error??(fourLink?(active?(NativeMod.PeerMode && online>1?"已通过好友直连恢复联机":!host && NativeMod.FourOnline(0) && (status=="正在核对原房间和存档" || status==LocaleGT.T("正在核对原房间和存档"))?NativeMod.PrimaryHealth:status):"每人先读取自己的最新存档，再恢复连接。"):(NativeMod.RollbackNotice??"关闭的图层保留上次画面。星际运输与交割始终同步。")),error==null?muted:amber,14);
        }
    }
}
