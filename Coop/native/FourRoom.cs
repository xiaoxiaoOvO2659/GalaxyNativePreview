using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;
namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static int RoomSize=4;
        internal static readonly int[] LobbyPing=new int[3];
        internal static string GuestDelay {get{return openingGuest==null || openingGuest.Ping<=0?"测量中":openingGuest.Ping+" ms";}}
        internal static int Seats {get{return four==null?RoomSize:four.Mark.FourHomes.Length;}}
        private const int FourPort=39771;
        private static RoomServer[] fourServers;
        internal static string[] FourCodes;
        internal static bool FourHost {get;private set;}
        internal static bool FourGuest {get;private set;}
        internal static bool FourActive {get{return FourHost || FourGuest;}}
        private static string fourIssue;
        private static string initialWorld;
        internal static int[] InitialCounts;
        private static bool fourPlaying;
        private static bool MenuRoom {get{return FourActive && !fourPlaying && !loadingFour && four==null;}}
        private static Guid expectedRoom;
        private static int expectedSize;
        internal static string ResumeHint {get;private set;}
        private static void ClearRoomHint(){ResumeHint=null;expectedRoom=Guid.Empty;expectedSize=0;}
        private static void WaitForSave(SteamLobby ui,OpeningSnapshot notice){
            expectedRoom=notice.Draft;expectedSize=notice.Revision;
            openingGuest.Release(false);openingGuest=null;
            var known=Enumerable.Range(1,expectedSize-1).Where(i=>File.Exists(Path.Combine(FreightRoot,"Reconnect",
                "four-"+FourColony(expectedRoom,i).ToString("N")+".txt"))).ToArray();
            ResumeHint=known.Length==1?FourName(expectedRoom,known[0]):
                FourName(expectedRoom,1)+(expectedSize==2?"":" 至 P"+expectedSize);
            ui.ShowRoomMode(false);
            Show("房主已读档，请读取本人对应的最新档 "+ResumeHint);
        }
        // Join order is not an identity. Only a verified local marker may
        // turn the pending menu connection into a game session.
        private static void ContinueInRoom(SubscribedPlanet m){
            if(FourHost && m.FourSeat!=0)throw new InvalidDataException("房主须读取自己的 P1 档，已停止连接");
            if(FourGuest){
                if(m.FourSeat==0 || (expectedRoom!=Guid.Empty &&
                    (m.FourId!=expectedRoom.ToString("N") || m.FourHomes.Length!=expectedSize)))
                    throw new InvalidDataException("所选档与房间不匹配，请读取 "+(ResumeHint??"自己的好友席位档")+" 后重新加入");
                if(joiningCode!=null && joiningCode[0]-'1'!=m.FourSeat)
                    throw new InvalidDataException("本机是 P"+(m.FourSeat+1)+"，请向房主索取对应席位码后重新连接");
                if(openingGuest!=null){openingGuest.Release(false);openingGuest=null;}
            }else{
                ResetOpening();
                if(FourCodes!=null)Array.Resize(ref FourCodes,m.FourHomes.Length-1);
                Array.Clear(playerKeys,0,3);
            }
            ClearRoomHint();RoomSize=m.FourHomes.Length;
            SteamLobby.Instance.ShowRoomMode(true);
            Debug.Log("[Galaxy Four] menu -> resume P"+(m.FourSeat+1)+" seats="+RoomSize);
        }
        private static readonly bool[] delivered=new bool[3];
        private static readonly Guid[] playerKeys=new Guid[3];
        internal static void BeginFour(bool tcp){
            RequireSetup();
            bool resume=FourSave && four!=null && four.Mark.FourSeat==0;
            if(Opening!=null || FourActive || PairConfigured || (Game.Instance!=null && !resume) || openingGuest!=null || host!=null || guest!=null)
                throw new InvalidOperationException("请先回到主菜单并关闭其他房间");
            try{
                if(!resume)RoomSize=4;
                if(tcp){
                    fourServers=new RoomServer[Seats-1];FourCodes=new string[Seats-1];
                    for(int i=0;i<FourCodes.Length;i++){
                        var key=reuseCodes==null?Convert.ToBase64String(Wire.Nonce()):reuseCodes[i].Substring(reuseCodes[i].IndexOf('-')+1).Replace('-','+').Replace('_','/')+"=";
                        FourCodes[i]=reuseCodes==null?(i+2)+"-"+key.TrimEnd('=').Replace('+','-').Replace('/','_'):reuseCodes[i];
                        fourServers[i]=new RoomServer(IPAddress.Any,key,PairProtocol.MaxPacket,CodePort(FourCodes[i]),15000){ReplyWaitMs=85000};
                    }
                }
                FourHost=true;fourIssue=null;
                if(resume){fourPlaying=true;four.Connect();return;}
                BeginNames();Opening=new OpeningHost();Opening.Four();openingStatusAt=0;
                Show("房间已建立，等待好友加入");
            }catch{EndFour();throw;}
        }
        // Initial invitations identify a port. A sparse lobby can assign that same
        // port a different save seat. Persist both for automatic reconnect.
        internal static bool ValidSeatCode(string code){
            int p=code.IndexOf('-');
            return (p==1 || p==2) && code.Length==p+44 && code[0]>='2' && code[0]<='4' && code[p-1]>='2' && code[p-1]<='4' &&
                code.Skip(p+1).All(c=>c=='-' || c=='_' || c>='0' && c<='9' || c>='A' && c<='Z' || c>='a' && c<='z');
        }
        private static int CodePort(string code){
            if(!ValidSeatCode(code))
                throw new InvalidDataException("请粘贴房主分给你的完整席位码");
            return FourPort+code[code.IndexOf('-')-1]-'2';
        }
        private static string AssignedCode(int seat,string code){
            int port=CodePort(code)-FourPort+2;
            return (seat+1).ToString()+(port==seat+1?"":port.ToString())+code.Substring(code.IndexOf('-'));
        }
        internal static int JoinedCount {get{return FourHost && Opening!=null?1+Opening.JoinedGuests().Length:0;}}
        internal static void StartJoined(int[] joined){
            if(!FourHost || four!=null || Opening==null || fourPlaying)throw new InvalidOperationException("请先创建房间");
            if(joined==null || joined.Length==0)throw new InvalidOperationException("请等待至少一位好友加入");
            var keys=joined.Select(i=>playerKeys[i]).ToArray();
            var names=joined.Select(i=>lobbyNames[i+1]).ToArray();
            var kept=fourServers==null?null:joined.Select(i=>fourServers[i]).ToArray();
            var codes=FourCodes==null?null:joined.Select((i,k)=>AssignedCode(k+1,FourCodes[i])).ToArray();
            var old=fourServers;
            Opening=Opening.LockGuests(joined);
            RoomSize=joined.Length+1;
            Array.Clear(playerKeys,0,3);keys.CopyTo(playerKeys,0);
            Array.Clear(lobbyNames,1,3);names.CopyTo(lobbyNames,1);
            fourServers=kept;FourCodes=codes;
            if(old!=null)foreach(var unused in old.Except(kept))unused.Dispose();
            Debug.Log("[Galaxy Four] locked "+RoomSize+" players, DLC "+Opening.Common);
        }
        internal static void JoinFour(string address,string invitation,SteamLobby steam){
            RequireSetup();
            bool resume=FourSave && four!=null && four.Mark.FourSeat>0;
            if(FourActive || (Game.Instance!=null && !resume) || PairConfigured || Opening!=null || openingGuest!=null || guest!=null || host!=null)
                throw new InvalidOperationException("请先关闭原房间，在主菜单加入多人开局");
            if(steam!=null)fourExchange=steam.Request;
            else{
                var ip=Wire.Address(address.Trim());
                var code=invitation.Trim();
                int port=CodePort(code);string key=code.Substring(code.IndexOf('-')+1).Replace('-','+').Replace('_','/')+"=";
                if(Convert.FromBase64String(key).Length!=32)throw new InvalidDataException("席位码不完整");
                if(resume && code[0]-'1'!=four.Mark.FourSeat)throw new InvalidDataException("席位码与本机存档不匹配");
                joiningAddress=address.Trim();joiningCode=code;
                fourExchange=bytes=>Task.Run(()=>{
                    try{return Wire.Exchange(ip,port,key,bytes,90000);}
                    catch(EndOfStreamException ex){
                        throw new IOException("房主连接已关闭，跨星交割暂停。请保留本席最新存档，等房主重建房间后再连接。",ex);
                    }
                });
            }
            fourIssue=null;
            if(!resume)openingGuest=new OpeningGuest(fourExchange,steam);
            else{fourPlaying=true;four.Connect();}
            FourGuest=true;
        }
        internal static void EndFour(){
            ClearRoomHint();
            if(fourServers!=null)foreach(var listener in fourServers)if(listener!=null)listener.Dispose();
            fourServers=null;FourCodes=null;joiningCode=joiningAddress=null;
            if(four!=null)four.Disconnect();
            InitialCounts=null;initialWorld=null;initialId=Guid.Empty;initialSeat=0;initialPath=null;seatFiles=null;fourExchange=null;loadingFour=false;
            if(FourHost)ResetOpening();
            if(FourGuest){
                if(openingGuest!=null && !ClosingRoom)openingGuest.Release(false);
                openingGuest=null;guest=null;
            }
            FourHost=FourGuest=fourPlaying=false;RoomSize=4;
            Array.Clear(delivered,0,3);Array.Clear(playerKeys,0,3);
        }
        internal static string FourProgress {
            get{return FourHost?(fourPlaying?"共同开局已生成   ·   已发送初始档 "+delivered.Count(x=>x)+" / "+(Seats-1):Opening.Status()):
                "正在载入多人独立档";}
        }
        internal static byte[] FourRequest(int i,byte[] request){
            try{
                if(!FourHost || i<0 || i>=3)throw new InvalidDataException("无效多人席位");
                if(four!=null && OpeningProtocol.Matches(request)){
                    OpeningProtocol.ReadRequest(request);
                    return OpeningProtocol.ContinueRoom(Guid.Parse(four.Mark.FourId),Seats);
                }
                if(i>=Seats-1)throw new InvalidDataException("无效多人席位");
                if(four!=null && four.IsReturnProbe(request))return request;
                if(FourSession.Matches(request)){
                    if(four==null)return new byte[]{0};
                    return four.Answer(i,request,fourServers==null);
                }
                if(Opening==null)return WorldProtocol.Failure("请先读取自己的多人存档");
                if(OpeningProtocol.Matches(request)){
                    var edit=OpeningProtocol.ReadRequest(request);
                    if(playerKeys.Where((v,k)=>k!=i).Contains(edit.Client))throw new InvalidDataException("请勿重复占用席位");
                    if(fourPlaying && playerKeys[i]!=edit.Client)throw new InvalidDataException("已出发，不能更换席位");
                    var result=Opening.DispatchFour(i,request);
                    var state=OpeningProtocol.ReadReply(result);
                    LobbyPing[i]=edit.Ping;
                    if(state.Error.Length==0 && edit.Action!=OpeningAction.Leave){playerKeys[i]=edit.Client;lobbyNames[i+1]=CleanNickname(edit.Nickname);}else if(edit.Action==OpeningAction.Leave)lobbyNames[i+1]=null;
                    return result;
                }
                if(!fourPlaying || playerKeys[i]==Guid.Empty || !GameReady(Game.Instance))return WorldProtocol.Failure(Waiting);
                return InitialFile(i,request);
            }catch(Exception ex){return WorldProtocol.Failure(ex.GetBaseException().Message);}
        }
        private static void TickFour(SteamLobby steam){
            if(MenuRoom && !FourSave && GameReady(Game.Instance) && Game.Instance.GameStarted() && SaveLoader.Instance.loadedFromSave){
                FourError(new InvalidDataException("所选存档不属于多人房间，已停止连接。请读取本人的 Galaxy4 席位档。"));
                return;
            }
            if(FourHost){
                if(!fourPlaying && !FourSave)StartMap.RefreshRoom();
                if(!fourPlaying && !FourSave && Opening!=null && Opening.Common!=0 && GameReady(Game.Instance) &&
                    !SaveLoader.Instance.loadedFromSave && Game.Instance.GameStarted() && Game.Instance.baseAlreadyCreated &&
                    Game.Instance.CanSave() && !string.IsNullOrEmpty(SaveLoader.GetActiveSaveFilePath()) &&
                    InitialCounts!=null && InitialCounts.Length==Seats && Components.LiveMinionIdentities.Count>=InitialCounts.Sum()){
                    if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                    initialId=Guid.NewGuid();initialSeat=0;initialWorld=Opening.HomeKey(0);
                    new LocalStart(true,initialId,null,null).MakeFour();
                    fourPlaying=true;Opening.Started();
                    Show("共同开局已完成，等待好友下载初始档");
                }
                if(fourServers!=null)for(int i=0;i<fourServers.Length;i++){int seat=i;fourServers[i].Tick(bytes=>FourRequest(seat,bytes));}
                if(!loadingFour && four==null && seatFiles!=null && delivered.Take(Seats-1).All(x=>x))LoadFour(initialPath);
                return;
            }
            if(openingGuest!=null){
                if(openingGuest.Leaving){LeaveOpeningGuest();EndFour();return;}
                if(!openingGuest.Tick()){
                    if(openingGuest.ResumeRoom!=null)WaitForSave(steam,openingGuest.ResumeRoom);
                    else openingGuest.SyncFrontend();
                    return;
                }
                initialWorld=openingGuest.AssignedWorld;initialSeat=openingGuest.AssignedSeat;
                openingGuest.Release(true);
                guest=new GuestWorld(openingGuest.Exchange,openingGuest.Steam,false,openingGuest.Common);
                openingGuest=null;
            }
            if(guest!=null && !loadingFour)guest.TickTransport();
        }
    }

    public sealed partial class SteamLobby
    {
        private bool startPending,createFour,steamFour;
        internal void ShowRoomMode(bool loaded){
            startPending=false;lockedPeers=null;showFriends=false;
            fourError="";fourLink=loaded;expanded=true;records=false;
            showAssignment=showFourStories=fourHistoryPage=quickChat=false;
            focusDraft=false;EditMode(false);
        }
        private string fourIp="",fourCode="",fourError="";
        private Task<string[]> fourAddresses;
        private int fourAddress;
        private readonly CSteamID[] fourPeers=new CSteamID[3];
        private static string FourVersion { get{return RoomVersion+"-4-v15";} }
        private CSteamID[] lockedPeers;
        private int MemberIndex(CSteamID member){
            if(!IsHost || !steamFour || member==local || member==CSteamID.Nil)return -1;
            int count=SteamMatchmaking.GetNumLobbyMembers(lobby);
            for(int i=0;i<count;i++)if(SteamMatchmaking.GetLobbyMemberByIndex(lobby,i)==member)return Array.IndexOf(fourPeers,member);
            return -1;
        }
        private void SyncMembers(){
            if(!steamFour || !IsHost)return;
            if(NativeMod.FourSave)lockedPeers=null;
            for(int i=0;i<3;i++){
                var user=fourPeers[i];
                if(user==CSteamID.Nil || MemberIndex(user)>=0)continue;
                var id=new SteamNetworkingIdentity();id.SetSteamID(user);
                SteamNetworkingMessages.CloseChannelWithUser(ref id,Channel);
                DropPipe(user);DropClassic(user);nudged.Remove(user);answered.Remove(user);fourPeers[i]=CSteamID.Nil;
                if(NativeMod.FourHost && NativeMod.Opening!=null)NativeMod.Opening.Lost(i);
            }
            int count=SteamMatchmaking.GetNumLobbyMembers(lobby);
            for(int j=0;j<count;j++){
                var user=SteamMatchmaking.GetLobbyMemberByIndex(lobby,j);
                if(user==CSteamID.Nil || user==local || Array.IndexOf(fourPeers,user)>=0)continue;
                int i=lockedPeers==null?Array.IndexOf(fourPeers,CSteamID.Nil):Array.IndexOf(lockedPeers,user);
                if(i>=0 && i<NativeMod.Seats-1)fourPeers[i]=user;
            }
        }
        private void RouteFour(CSteamID sender,SteamPacket packet,bool legacy=false,bool viaRoom=false){
            int i=MemberIndex(sender);
            if(i<0 || packet.Lobby!=LobbyId)return;
            if(packet.Kind==SteamPacketKind.Probe)
            {
                if(NativeMod.Opening!=null && Array.IndexOf(NativeMod.Opening.JoinedGuests(),i)<0)TraceNet("probe received seat="+i+" seq="+packet.Sequence);
                SendTo(sender,new SteamPacket(SteamPacketKind.ProbeReply,LobbyId,packet.Sequence,Empty));
            }
            else if(packet.Kind==SteamPacketKind.Request)
                {
                    if(viaRoom)lobbyRoutes.Add(sender);else lobbyRoutes.Remove(sender);
                    if(legacy)legacyRoutes.Add(sender);else legacyRoutes.Remove(sender);
                    var response=new SteamPacket(SteamPacketKind.Reply,LobbyId,packet.Sequence,NativeMod.FourRequest(i,packet.Body));
                    if(viaRoom)pipes[sender].Queue(response.Encode(),Time.realtimeSinceStartup);
                    else if(legacy)SendClassic(sender,response);else SendTo(sender,response);
                }
        }
        private void CloseFour(){
            if(HasLobby && steamFour)ResetRoom("已离开多人房间",SteamReady());
            else NativeMod.EndFour();
            lockedPeers=null;startPending=false;if(!NativeMod.FourSave)fourCode="";fourError="";fourAddresses=null;fourAddress=0;LeaveField();
        }
        private int[] pendingPlayers;
        private void RequestLobbyStart(){
            if(!NativeMod.FourHost || NativeMod.Opening==null || NativeMod.Opening.Common!=0)return;
            pendingPlayers=NativeMod.Opening.JoinedGuests();
            startPending=true;
        }
        private void RunLobbyStart(){
            if(!startPending)return;
            startPending=false;
            try{
                var menu=UnityEngine.Object.FindFirstObjectByType<MainMenu>();
                if(menu==null || Game.Instance!=null || !NativeMod.FourHost || NativeMod.Opening==null)
                    throw new InvalidOperationException("请回到主菜单后开始游戏");
                var start=HarmonyLib.AccessTools.DeclaredMethod(typeof(MainMenu),"NewGame",Type.EmptyTypes);
                if(start==null)throw new MissingMethodException("无法找到原版新游戏入口");
                if(steamFour){
                    SyncMembers();
                    if(SteamMatchmaking.GetNumLobbyMembers(lobby)!=pendingPlayers.Length+1)
                        throw new InvalidOperationException("有好友正在连接，请等名单更新后再开始");
                }
                var selected=pendingPlayers.Select(i=>fourPeers[i]).ToArray();
                NativeMod.StartJoined(pendingPlayers);
                if(steamFour){
                    lockedPeers=selected;Array.Clear(fourPeers,0,3);selected.CopyTo(fourPeers,0);
                }
                fourError="";showFriends=false;LeaveField();expanded=false;
                start.Invoke(menu,null);
            }catch(Exception e){expanded=true;fourError=e.GetBaseException().Message;}
        }
        private void FourPanel(){
            bool active=NativeMod.FourActive || HasLobby || working;
            float top=active?58:102;
            if(NativeMod.ResumeHint!=null){
                Band(60,"继续已有存档","已保留房间连接");
                Text(new Rect(25,116,495,46),"房主已读档，请载入自己的最新进度",light,20,TextAnchor.MiddleCenter,true);
                Block(new Rect(20,179,500,76),tile);
                Text(new Rect(25,179,490,76),NativeMod.ResumeHint,mint,20,TextAnchor.MiddleCenter,true);
                Text(new Rect(30,270,481,95),"回到主菜单，点击「载入游戏」，选择上方编号中属于你的存档。核对通过后会自动连接。\n请勿读取房主的 P1 档。",light,16);
                if(Hit(new Rect(19,387,315,45),"收起面板，去读档",mint,ink))expanded=false;
                if(Hit(new Rect(342,387,180,45),"离开房间",tile,light))CloseFour();
                Text(new Rect(24,443,498,40),"找不到对应存档时，请先与房主确认原来的席位。",muted,14);
                return;
            }
            if(!active && NativeMod.NetworkMod!=null){
                Band(106,"联机 Mod 冲突","暂时无法建房或加入");
                Text(new Rect(26,170,488,64),NativeMod.NetworkMod,amber,22,TextAnchor.MiddleCenter,true);
                Text(new Rect(35,250,470,125),"检测到另一个联机 Mod 已加载，可能同时处理 Steam 邀请，导致连接中断。\n请在模组列表中停用上方项目，保留 Galaxy Together，然后重启游戏。",light,16);
                return;
            }
            try{
                if(!active){
                    if(offered==CSteamID.Nil)NicknameRow(103);
                    else{
                        Text(new Rect(23,101,250,43),inviter+" 邀请你加入",light,15);
                        if(Hit(new Rect(278,103,145,39),"接受邀请",mint,ink)){Join(offered);return;}
                        if(Hit(new Rect(430,103,92,39),"忽略",tile,light))offered=CSteamID.Nil;
                    }
                    Band(151,"创建房间","最多 4 人");
                    Text(new Rect(24,186,492,36),"共同开局点「开始游戏」，续玩可建房后读取自己的 P1 档。",light,15);
                    if(Hit(new Rect(20,233,248,40),"创建 Steam 房间",mint,ink)){LeaveField();createFour=true;Create();if(!working)createFour=false;}
                    if(Hit(new Rect(274,233,248,40),"创建 TCP 房间",tile,light)){LeaveField();fourError="";NativeMod.BeginFour(true);return;}
                    NumberFields(288,false);
                }else{
                    bool host=NativeMod.FourHost && NativeMod.Opening!=null;
                    bool waiting=host && NativeMod.Opening.Common==0;
                    int joined=NativeMod.JoinedCount;
                    Band(top,waiting?"联机大厅":host?"共同开局":"加入房间",host?NativeMod.Player(0,10)+"   ·   房主":"");
                    Text(new Rect(23,97,498,44),waiting?"已加入   "+joined+" / 4     "+(joined>1?"确认好友到齐后即可开始":(memberCount>joined?"Steam 房间 "+memberCount+" 人，等待连接":"等待好友加入")):
                        host?NativeMod.FourProgress:NativeMod.FourGuest?(roomSelected?"Lobby 备用   ·   ":classicSelected?"旧版 P2P   ·   ":"已连接房主   ·   ")+NativeMod.GuestDelay+"   ·   等待开局或读档":status,light,16);
                    if(Checking)CheckPanel();
                    if(host && NativeMod.FourCodes!=null){
                        SeatsList(146,true);AddressLine(295);
                        Text(new Rect(24,342,492,40),waiting?"将房主 IP 和不同的席位码分别发给好友。":"开局名单已确定，断线的好友可用原席位码重连。",muted,14);
                    }else if(host && IsHost && steamFour){
                        if(waiting)NumberHost(145);
                        if(showFriends && waiting)FourFriends();
                        else for(int i=0;i<NativeMod.Seats-1;i++){
                            float y=196+i*51;Block(new Rect(17,y,508,47),tile);
                            SeatTag(i+1,26,y+10);
                            Text(new Rect(178,y,201,46),NativeMod.Opening.SeatStatus(i),light,15);
                            if(NativeMod.Opening.HasSeat(i))Text(new Rect(380,y,126,46),NativeMod.LobbyPing[i]>0?NativeMod.LobbyPing[i]+" ms":"测量中",mint,15,TextAnchor.MiddleRight);
                        }
                    }
                    if(waiting && KeyButton(new Rect(208,394,316,43),joined>1?"开始游戏   ·   "+joined+" 人":"开始游戏",joined>1 && !startPending,true))RequestLobbyStart();
                    if(!working && Hit(new Rect(18,394,waiting?181:506,43),host?"关闭房间":"离开房间",tile,light))CloseFour();
                }
            }catch(Exception ex){fourError=ex.GetBaseException().Message;}
            string issue=string.IsNullOrEmpty(fourError)?NativeMod.SetupIssue:fourError;
            ExportButton();
            Text(new Rect(22,440,350,55),issue??(NativeMod.FourHost && NativeMod.Opening!=null && NativeMod.Opening.Common==0?
                "续玩时收起面板，读取自己的 P1 档。好友将收到对应存档提示。":NativeMod.FourCodes!=null?"TCP 端口 39771 至 39773":
                active || started?status:"请先启动 Steam 或使用 TCP。"),issue==null?muted:amber,14);
        }
        private Vector2 fourScroll;
        private void FourFriends(){
            fourScroll=GUI.BeginScrollView(new Rect(32,193,460,190),fourScroll,new Rect(0,0,433,friends.Count*34));
            for(int i=0;i<friends.Count;i++)
                if(Hit(new Rect(0,i*34,425,31),"邀请   "+friends[i].Value,tile,light))SendInvite(friends[i].Key);
            GUI.EndScrollView();
        }
    }
}
