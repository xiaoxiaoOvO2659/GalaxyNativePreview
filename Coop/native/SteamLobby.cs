using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using HarmonyLib;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class SteamLobby : MonoBehaviour
    {
        private const string LobbyKey = "ogt_protocol";
        private const string LobbyProtocol = "native-5-766861";
        private static string RoomVersion { get { return LobbyProtocol + (NativeMod.PairConfigured ? "-pair-" : "-opening-") + PairProtocol.Version+"-"+PairProtocol.Profile.ToString("X16"); } }
        private const int Channel = 28641;
        private const float Timeout = 45f;
        private static readonly byte[] Empty = new byte[0];
        private readonly IntPtr[] messages = new IntPtr[16];
        private readonly Queue<SteamPacket> gameRequests = new Queue<SteamPacket>();

        internal static SteamLobby Instance { get; private set; }
        private Callback<GameLobbyJoinRequested_t> invite;
        private Callback<SteamNetworkingMessagesSessionRequest_t> incoming;
        private CallResult<LobbyCreated_t> create;
        private CallResult<LobbyEnter_t> join;
        private CSteamID lobby;
        private CSteamID owner;
        private CSteamID local;
        private CSteamID peer;
        private CSteamID joining;
        private bool working;
        private float operationDeadline;
        private bool started;
        private bool wasOffline;
        private float ownerMissingSince=-1,updateFaultSince=-1,diagnosticRetry;
        private bool AllowOwnerLookup(CSteamID current,float now){
            if(current!=CSteamID.Nil){ownerMissingSince=-1;return current==owner;}
            if(ownerMissingSince<0){ownerMissingSince=now;TraceNet("owner unavailable, waiting");}
            return now-ownerMissingSince<12;
        }
        private bool expanded;
        private bool connected;
        private readonly List<KeyValuePair<CSteamID, string>> friends = new List<KeyValuePair<CSteamID, string>>();
        private bool showFriends;
        private Vector2 friendsScroll;
        private float lastContact;
        private float probeAt;
        private float pendingUntil;
        private uint sequence;
        private uint probeSequence;
        private uint requestSequence;
        private TaskCompletionSource<byte[]> pending;
        private string status = "未登录 Steam，可使用已配置的 TCP";

        internal bool IsHost { get { return HasLobby && owner == local; } }
        internal bool HasLobby { get { return directScope!=0 || lobby != CSteamID.Nil; } }
        internal bool Connected { get { return HasLobby && connected; } }
        internal ulong LobbyId { get { return directScope!=0?directScope:lobby.m_SteamID; } }

        [HarmonyPatch(typeof(MainMenu), "OnSpawn")]
        private static class MenuStart
        {
            private static void Postfix()
            {
                NativeMod.ClosingRoom=false;
                if (Instance != null)
                {
                    if (Instance.HasLobby || Instance.working) Instance.ResetRoom("已回到主菜单，原房间已关闭", Instance.SteamReady());
                    NativeMod.ReturnedToMenu();
                }
                NativeMod.CheckInstall();
                if (Instance != null) return;
                var component = new GameObject("Galaxy Together Steam");
                DontDestroyOnLoad(component);
                Instance = component.AddComponent<SteamLobby>();
            }
        }

        internal string ListName(bool hostRole)
        {
            if(!HasLobby || !SteamReady())return null;
            if(hostRole==IsHost)return SteamFriends.GetPersonaName();
            return peer==CSteamID.Nil?null:SteamFriends.GetFriendPersonaName(peer);
        }

        private bool SteamReady()
        {
            return SteamManager.Initialized && SteamUser.BLoggedOn();
        }

        // Keep the original client, map/crew draft and owner through a Steam interruption.
        private OpeningGuest retryDraft392;
        private CSteamID retryOwner392,retryUser392;
        private float retryAt392;
        private bool HoldDraft392(){
            var guest=NativeMod.SteamDraft392;
            if(guest==null || guest.Steam!=this || guest.Lobby==0 || directScope!=0)return false;
            if(retryDraft392==guest)return true;
            if(!steamFour || IsHost || owner==CSteamID.Nil || guest.Lobby!=LobbyId)return false;
            retryDraft392=guest;retryOwner392=owner;retryUser392=local;
            ResetRoom("等待房主恢复响应，正在重新读取开局状态…",false,true);
            retryAt392=Time.realtimeSinceStartup+2;
            return true;
        }
        private bool RejoinDraft392(float now){
            if(retryDraft392==null)return false;
            if(retryDraft392!=NativeMod.SteamDraft392 || SteamUser.GetSteamID()!=retryUser392){
                LeaveOpeningRoom();return true;
            }
            if(HasLobby)return false;
            if(working){
                if(now>=operationDeadline)ResetRoom("Steam 建房或加入超时，可重新尝试",true,true);
                return true;
            }
            if(now>=retryAt392){
                retryAt392=now+8;
                Join(new CSteamID(retryDraft392.Lobby),true);
            }
            return true;
        }
        internal void FourFailure(string why){CloseFour();SetStatus(why);}
        private void Update()
        {
            float entered=Time.realtimeSinceStartup;
            if(previousUpdate>0 && entered-previousUpdate>3 && HasLobby)TraceNet("update gap ms="+(int)((entered-previousUpdate)*1000));
            previousUpdate=entered;
            if(entered>=expires)offered=CSteamID.Nil;
            PollTcp();
            if(NativeMod.ClosingRoom)return;
            try
            {
                if (!SteamReady())
                {
                    if(HoldDraft392()){wasOffline=true;return;}
                    if (HasLobby || working){if(steamFour)NativeMod.LostSteam();else NativeMod.RetrySteamFailure();ResetRoom("Steam 已离线，请登录后重新建房", false);}
                    else if (!wasOffline) SetStatus("Steam 未连接，恢复在线后可以重新建房");
                    wasOffline = true;
                    return;
                }
                if(!NativeMod.PeerMode && (meshRoom!=CSteamID.Nil || meshPaths.Count>0))ReleaseMesh();
                if (!started) Initialize();
                else if (wasOffline) SetStatus("Steam 已恢复，可重新建房或接受邀请");
                wasOffline = false;
                if(RejoinDraft392(entered))return;
                TickReclaim(entered);
                DiscoveryTick();
                if (working && Time.realtimeSinceStartup >= operationDeadline){
                    NativeMod.RetrySteamFailure();
                    ResetRoom("Steam 建房或加入超时，可重新尝试", true);
                }
                if (!HasLobby) return;
                if(directScope!=0 && ActiveSteamUser()!=local.m_SteamID){
                    ResetRoom("Steam 账号发生变化，请切回原账号",false);
                    return;
                }
                if (directScope==0 && !AllowOwnerLookup(SteamMatchmaking.GetLobbyOwner(lobby),entered))
                {
                    if(HoldDraft392())return;
                    if(testingReturn)ResetRoom("房主或存档不匹配，正在重新查找",true);
                    else if(steamFour && NativeMod.ContinueSteam())DetachLobby();
                    else {if(steamFour)NativeMod.LostSteam();ResetRoom("原房间不可用。已配对的玩家会重试，也可接受新邀请。", true);}
                    return;
                }

                if(directScope==0 && IsHost && advertised!=(steamFour?FourVersion:RoomVersion)){
                    if(!SteamMatchmaking.SetLobbyData(lobby,LobbyKey,steamFour?FourVersion:RoomVersion)){
                        if(steamFour)NativeMod.LostSteam();
                        ResetRoom("续玩房间版本发布失败，请重新建房",true);return;
                    }
                    advertised=steamFour?FourVersion:RoomVersion;
                }
                UpdatePeer();
                Rendezvous(Time.realtimeSinceStartup);
                if(entered>=diagnosticRetry)try{SampleNet(entered);}
                catch(Exception e){diagnosticRetry=entered+5;TraceNet("sample "+e.GetType().Name);}
                Receive();
                try{RoomTick(Time.realtimeSinceStartup);}catch(Exception ex){TraceNet("lobby "+ex.GetType().Name);}
                try{ClassicTick(Time.realtimeSinceStartup);}catch(Exception ex){TraceNet("legacy "+ex.GetType().Name);}
                if(steamFour && IsHost){updateFaultSince=-1;return;}
                float now = Time.realtimeSinceStartup;
                if(ClassicRoom && connected && !IsHost && peer!=CSteamID.Nil)MaintainRoute(now);
                bool expired=pending!=null && now>=pendingUntil;
                if (expired)
                    FailPending("等待 Steam 响应超时，正在尝试恢复连接");
                float wait=NativeMod.WaitingForWorld?120f:NativeMod.OwnerBusy?NativeMod.OwnerWaitSeconds:Timeout;
                if(wait==Timeout && steamFour && !IsHost && directScope==0 && !testingReturn &&
                   (!connected || now-lastPrimaryResponse>=12f) && NativeMod.CanFailover)wait=12f;
                if(connected && silentSince>=0){
                    lastPrimaryResponse=lastContact;silentSince=-1;
                }else if(!connected && !Checking && steamFour && !IsHost && directScope==0 && !testingReturn &&
                         NativeMod.FourGuest && !NativeMod.PeerMode && !NativeMod.OfflineChosen){
                    // Steam can briefly lose the member while still reporting the
                    // correct owner. ResumePrimary must not wait forever on it.
                    SilentTimeout(now+wait);BeginCheck(now);
                }
                if (connected && (now-lastContact>wait || expired && steamFour && !IsHost && now-lastPrimaryResponse>=wait))
                {
                    connected = false;
                    NativeMod.OpeningPeerChanged();
                    gameRequests.Clear();
                    FailPending("暂未收到对方的 Steam 响应");
                    if(steamFour && !IsHost){SilentTimeout(now);BeginCheck(now);}
                    SetStatus("暂未收到对方的 Steam 响应");
                }
                if(testingReturn && (classicSelected || roomSelected) && !connected)MarkConnected();
                if(Checking){
                    if(testingReturn && now-startCheck>=15f){
                        // Discard a stale host candidate without taking down the live mesh.
                        ResetRoom("房主或存档不匹配，正在重新查找",true,true);
                        keepNext=now+6f;
                        return;
                    }
                    if(TrySilentMesh(now))return;
                    if(!testingReturn && steamFour && !IsHost && directScope==0 && now-startCheck>=15f &&
                       now-lastPrimaryResponse>=15f && !NativeMod.WaitingForWorld && !NativeMod.OwnerBusy &&
                       !NativeMod.PeerMode && !NativeMod.CanFailover && NativeMod.CanRediscover){
                        // A paired two-seat save may have no mesh. A stale Lobby
                        // must not pin it to an old host session indefinitely.
                        NativeMod.LostSteam();
                        ResetRoom("原房间不可用。已配对的玩家会重试，也可接受新邀请。",true);
                        return;
                    }
                    if(Advance(now))RestartChannel();
                }
                if (!roomSelected && !classicSelected && !IsHost && peer != CSteamID.Nil && now >= probeAt)
                {
                    probeAt = now + 2f;
                    try
                    {
                        probeSequence = NextSequence();
                        if(probes.Count>=10){
                            foreach(var key in new List<uint>(probes.Keys))if(now-probes[key]>30)probes.Remove(key);
                        }
                        probes[probeSequence]=now;
                        if(!connected)TraceNet("probe send seq="+probeSequence);
                        Send(new SteamPacket(SteamPacketKind.Probe, LobbyId, probeSequence, Empty));sentCount++;
                    }
                    catch (IOException error) { if(Checking){reason="Steam 收发失败";TraceNet("io "+error.GetType().Name);} SetStatus(error.Message); }
                }
                updateFaultSince=-1;
            }
            catch (Exception error)
            {
                if(HasLobby && started && !working){
                    if(updateFaultSince<0){updateFaultSince=entered;TraceNet("retry update "+error.GetType().Name);}
                    if(entered-updateFaultSince<12)return;
                }
                TraceNet("update exception "+error.GetType().Name);
                if(HoldDraft392())return;
                if (HasLobby || working){if(steamFour)NativeMod.LostSteam();else NativeMod.RetrySteamFailure();ResetRoom(error.Message, started && !wasOffline);}
                else SetStatus(error.Message);
            }
            finally{float ms=(Time.realtimeSinceStartup-entered)*1000;if(ms>250)TraceNet("slow update ms="+(int)ms);}
        }

        private void LateUpdate()
        {
            if(NativeMod.ClosingRoom)return;
            if(Time.realtimeSinceStartup>=diagnosticRetry)try{
                SampleRates();
                HealthTick(Time.realtimeSinceStartup);
            }catch(Exception e){diagnosticRetry=Time.realtimeSinceStartup+5;TraceNet("health "+e.GetType().Name);}
            NativeMod.RunLocalRetry();
            NativeMod.CheckFourRetry(this);
            NativeMod.TickRestore();
            NativeMod.TickMovie();
            NativeMod.UpdateTransport(this);
            RunLobbyStart();
        }

        private void Initialize()
        {
            local = SteamUser.GetSteamID();
            SteamEvents();
            hostRoomUpdate=Callback<LobbyDataUpdate_t>.Create(HostRoomData);
            invite = Callback<GameLobbyJoinRequested_t>.Create(message => {
                TraceNet("join requested "+Token(message.m_steamIDLobby.m_SteamID));
                if(HasLobby || working || NativeMod.FourActive){
                    Offer(message.m_steamIDLobby,SteamFriends.GetFriendPersonaName(message.m_steamIDFriend));return;
                }
                Join(message.m_steamIDLobby);
            });
            incoming = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(Accept);
            create = CallResult<LobbyCreated_t>.Create(OnCreated);
            join = CallResult<LobbyEnter_t>.Create(OnJoined);
            SteamNetworkingUtils.InitRelayNetworkAccess();
            started = true;
            SetStatus("Steam 就绪，可开房或接受邀请");
            ulong launched = SteamPacket.LaunchLobby(Environment.GetCommandLineArgs());
            if (launched != 0) Join(new CSteamID(launched));
        }

        private void Create()
        {
            if (working || HasLobby) return;
            NativeMod.safetyIssue=null;
            if(NativeMod.SetupIssue!=null){SetStatus(NativeMod.SetupIssue);return;}
            try
            {
                if (!SteamReady())
                {
                    SetStatus("未登录 Steam，可使用已配置的 TCP");
                    return;
                }
                if(!NativeMod.PeerMode && (meshRoom!=CSteamID.Nil || meshPaths.Count>0))ReleaseMesh();
                if (!started) Initialize();
                if (working || HasLobby) return;
                // The fallback menu button must advertise the same protocol as
                // the main lobby. Keep the legacy paired-save path in game.
                if(Game.Instance==null && !NativeMod.PairConfigured)createFour=true;
                working = true;
                operationDeadline = Time.realtimeSinceStartup + 20f;
                SetStatus("正在创建私人房间");
                var call = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePrivate, createFour?Math.Min(250,NativeMod.Seats):2);
                if (call == SteamAPICall_t.Invalid) throw new IOException("Steam 未受理建房请求，请重新尝试");
                create.Set(call);
            }
            catch (Exception error) { ResetRoom(error.Message, true); }
        }

        private void OnCreated(LobbyCreated_t result, bool ioFailed)
        {
            if (!working || joining != CSteamID.Nil) return;
            bool requestedFour=createFour;createFour=false;
            working = false;
            if (ioFailed || result.m_eResult != EResult.k_EResultOK)
            {
                NativeMod.RetrySteamFailure();SetStatus("Steam 建房失败 " + result.m_eResult);
                return;
            }
            lobby = new CSteamID(result.m_ulSteamIDLobby);
            owner = local;steamFour=requestedFour;TraceNet("created");
            if(steamFour)try{NativeMod.BeginFour(false);}catch(Exception ex){ResetRoom(ex.Message,true);return;}
            if (!SteamMatchmaking.SetLobbyData(lobby, LobbyKey, steamFour?FourVersion:RoomVersion))
            {
                NativeMod.RetrySteamFailure();
                ResetRoom("Steam could not publish room metadata", true);
                return;
            }
            SetStatus("房间已建立，请邀请好友");
        }

        private bool testingReturn;
        private void Join(CSteamID requested,bool background=false,bool showPanel=true)
        {
            if(NativeMod.ClosingRoom)return;
            if(showPanel && !background)expanded = true;
            if(requested==CSteamID.Nil || requested==lobby || working || HasLobby || NativeMod.ClosingRoom)return;
            if(!background)NativeMod.safetyIssue=null;
            if(!background && NativeMod.PeerMode && !NativeMod.LeaveForInvite()){SetStatus("请等待交割保存结束后再接受邀请");return;}
            if(NativeMod.SetupIssue!=null || (NativeMod.FourActive && !background) || NativeMod.HasOpeningTcp || NativeMod.TcpPaired || NativeMod.HasRetry){
                SetStatus(NativeMod.SetupIssue??(NativeMod.HasRetry?"请先停止重连":NativeMod.FourActive?"请先离开当前多人房间":"请先断开 TCP"));return;
            }
            if (requested == CSteamID.Nil || requested == lobby || working) return;
            held.Clear();
            if (HasLobby)
            {
                SetStatus("Leave this room before accepting another invite");
                return;
            }
            try
            {
                working = true;
                operationDeadline = Time.realtimeSinceStartup + 20f;
                testingReturn=background && retryDraft392==null;
                joining = requested;
                SetStatus("正在加入邀请的房间");
                var call = SteamMatchmaking.JoinLobby(requested);
                if (call == SteamAPICall_t.Invalid) throw new IOException("Steam 未受理加入请求，请重新尝试");
                join.Set(call);
            }
            catch (Exception error) { ResetRoom(error.Message, true); }
        }

        private void OnJoined(LobbyEnter_t result, bool ioFailed)
        {
            if (!working || joining == CSteamID.Nil) return;
            if(coldJoin!=0){ColdEnter(result,ioFailed);return;}
            if(reclaim!=null){ReclaimEnter(result,ioFailed);return;}
            working = false;
            var entered = new CSteamID(result.m_ulSteamIDLobby);
            TraceNet("enter "+Token(entered.m_SteamID)+" result="+result.m_EChatRoomEnterResponse+" io="+ioFailed);
            bool expected = entered == joining;
            joining = CSteamID.Nil;
            if (ioFailed || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                testingReturn=false;
                NativeMod.RetrySteamFailure();
                ForgetDiscovery();
                SetStatus("Steam 房间不可用（"+result.m_EChatRoomEnterResponse+"），请核对最新房号和好友加入权限，或请房主重新邀请。");
                return;
            }
            lobby = entered;
            owner = SteamMatchmaking.GetLobbyOwner(lobby);
            if(retryDraft392!=null && (retryDraft392!=NativeMod.SteamDraft392 || entered.m_SteamID!=retryDraft392.Lobby ||
                !expected || owner!=retryOwner392 || SteamUser.GetSteamID()!=retryUser392 || SteamMatchmaking.GetLobbyData(lobby,LobbyKey)!=FourVersion)){
                ResetRoom("房间阶段或配置码不符。续玩请先载入本机联机档，并核对双方版本和 DLC。",true,true);return;
            }
            steamFour=SteamMatchmaking.GetLobbyData(lobby,LobbyKey)==FourVersion && (Game.Instance==null || NativeMod.FourSave || retryDraft392!=null) && !NativeMod.PairConfigured;
            if(retryDraft392!=null){retryDraft392=null;BeginCheck(Time.realtimeSinceStartup);return;}
            if(!CheckDiscovery()){NativeMod.RetrySteamFailure();ResetRoom("房主或存档不匹配，正在重新查找",true);return;}
            if (!expected || owner == CSteamID.Nil || owner == local ||
                SteamMatchmaking.GetLobbyData(lobby, LobbyKey) != (steamFour?FourVersion:RoomVersion))
            {
                ResetRoom("房间阶段或配置码不符。续玩请先载入本机联机档，并核对双方版本和 DLC。", true);
                return;
            }
            if(offered==entered)offered=CSteamID.Nil;
            BeginCheck(Time.realtimeSinceStartup);
            SetStatus("已加入房间，正在测试 Steam 连接");
        }

        private void UpdatePeer()
        {
            if(directScope!=0)return;
            if(steamFour && IsHost){SyncMembers();return;}
            CSteamID member = CSteamID.Nil;
            for (int index = 0; index < SteamMatchmaking.GetNumLobbyMembers(lobby); index++)
            {
                CSteamID candidate = SteamMatchmaking.GetLobbyMemberByIndex(lobby, index);
                if (candidate == local || (!IsHost && candidate != owner)) continue;
                member = candidate;
                break;
            }
            if (member == peer) return;
            if (peer != CSteamID.Nil)
            {
                CloseChannel();
                SetStatus("好友已离开房间");
            }
            if(peer!=CSteamID.Nil)ClearClassic();
            peer = member;probes.Clear();
            TraceNet("peer="+Token(member.m_SteamID));
            NativeMod.OpeningPeerChanged();
            connected = false;
            probeAt = 0f;
            gameRequests.Clear();
            FailPending("The Steam peer changed");
        }

        private void Accept(SteamNetworkingMessagesSessionRequest_t request)
        {
            var identity = request.m_identityRemote;
            if(NativeMod.AllowSteamPeer(identity.GetSteamID())){SteamNetworkingMessages.AcceptSessionWithUser(ref identity);return;}
            if (!HasLobby){
                if(joining!=CSteamID.Nil && held.Count<12)held[identity.GetSteamID()]=Time.realtimeSinceStartup+90;
                return;
            }
            UpdatePeer();
            var user=identity.GetSteamID();
            if(Known(user) && Allow(user))return;
            if(held.Count<12){held[user]=Time.realtimeSinceStartup+90;TraceNet("pending member "+Token(user.m_SteamID));}
        }

        private void Receive(bool direct=false)
        {
            int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(direct?Channel+1:Channel, messages, messages.Length);
            for (int index = 0; index < count; index++)
            {
                byte[] bytes = null;
                CSteamID sender=CSteamID.Nil;
                try
                {
                    var message = SteamNetworkingMessage_t.FromIntPtr(messages[index]);
                    sender=message.m_identityPeer.GetSteamID();
                    if ((direct?!NativeMod.AllowSteamPeer(sender):steamFour && IsHost?MemberIndex(sender)<0:peer == CSteamID.Nil || sender != peer) ||
                        message.m_cbSize < SteamPacket.HeaderSize ||
                        message.m_cbSize > SteamPacket.HeaderSize + SteamPacket.MaxBodySize) continue;
                    bytes = new byte[message.m_cbSize];
                    Marshal.Copy(message.m_pData, bytes, 0, bytes.Length);
                }
                finally { SteamNetworkingMessage_t.Release(messages[index]); }
                if(direct){
                    try{
                        if(NativeMod.PeerMode)MeshInput(sender,bytes,0);
                        else{
                            var p=SteamPacket.Decode(bytes);
                            if(p.Lobby==PeerScope)NativeMod.DirectPacket(sender,p,this);
                        }
                    }catch(InvalidDataException){TraceNet("invalid direct frame");}
                     catch(IOException ex){TraceNet("direct transport "+ex.GetType().Name);}
                    continue;
                }
                try { if(steamFour && IsHost)RouteFour(sender,SteamPacket.Decode(bytes));else {
                    var packet=SteamPacket.Decode(bytes);
                    if(!PathReply(packet,false) && ((!roomSelected && !classicSelected) || packet.Kind==SteamPacketKind.Reply))Route(packet);
                } }
                catch (InvalidDataException error) { SetStatus(error.Message); }
                catch (IOException error) { if(Checking){reason="Steam 收发失败";TraceNet("io "+error.GetType().Name);} SetStatus(error.Message); }
            }
        }

        private void Route(SteamPacket packet)
        {
            if (packet.Lobby != LobbyId){if(Checking)TraceNet("wrong room");return;}
            if(steamFour && !IsHost && Checking && packet.Kind==SteamPacketKind.Probe){
                NoteHostResponse(Time.realtimeSinceStartup);
                TraceNet("reverse probe received");probeAt=0;return;
            }
            if (IsHost && packet.Kind == SteamPacketKind.Probe)
            {
                Send(new SteamPacket(SteamPacketKind.ProbeReply, LobbyId, packet.Sequence, Empty));
                MarkConnected();
            }
            else if (!IsHost && packet.Kind == SteamPacketKind.ProbeReply && !classicProbes.Contains(packet.Sequence) && Ack(packet.Sequence,Time.realtimeSinceStartup))
                MarkConnected();
            else if(Checking && packet.Kind==SteamPacketKind.ProbeReply)TraceNet("late or unknown seq="+packet.Sequence);
            else if (IsHost && connected && packet.Kind == SteamPacketKind.Request && gameRequests.Count < 8)
                gameRequests.Enqueue(packet);
            else if (!IsHost && pending != null && packet.Kind == SteamPacketKind.Reply &&
                packet.Sequence == requestSequence)
            {
                lastContact=Time.realtimeSinceStartup;NoteHostResponse(lastContact);route.Done(packet,lastContact);
                pending.TrySetResult(packet.Body);
                pending = null;
            }
        }

        private void MarkConnected()
        {
            lastContact = Time.realtimeSinceStartup;
            lastPrimaryResponse=lastContact;
            if (connected) return;
            if(testingReturn){
                if(!NativeMod.PeerMode || !steamFour || IsHost || peer!=owner){ResetRoom("房主或存档不匹配，正在重新查找",true);return;}
                if(!NativeMod.LeaveForInvite())return;
                testingReturn=false;NativeMod.ArmSteamReturn();
            }
            route=new SteamPath(roomSelected?2:classicSelected?1:0,lastContact);
            connected = true;startCheck=-1;probes.Clear();TraceNet("connected; start registration");
            if(steamFour && !IsHost && !NativeMod.FourGuest){NativeMod.JoinFour(null,null,this);lastFourLobby=lobby;}
            if(!roomSelected)ClearPipes();
            SetStatus(roomSelected?"Steam 连接成功 · Lobby 备用":classicSelected?"Steam 连接成功 · 旧版 P2P":"Steam 连接成功");
        }

        private uint NextSequence()
        {
            if (++sequence == 0) sequence++;
            return sequence;
        }

        // Probe the unused transport without replaying live requests or changing room membership.
        private SteamPath route=new SteamPath(0,0);
        private readonly SteamReplies hostReplies=new SteamReplies();
        private void ResetPaths(){route=new SteamPath(0,Time.realtimeSinceStartup);hostReplies.Clear();}
        private bool PathReply(SteamPacket p,bool legacy){
            bool reply=!IsHost && connected && p.Lobby==LobbyId && p.Kind==SteamPacketKind.ProbeReply &&
                route.Echo(legacy?1:0,p.Sequence,Time.realtimeSinceStartup);
            if(reply)NoteHostResponse(Time.realtimeSinceStartup);
            return reply;
        }
        private void ProbePaths(SteamPath state,float now,ulong scope,Action<SteamPacket,int> send){
            if(now<state.Next)return;
            state.Next=now+3.5f;
            for(int k=0;k<2;k++){
                if(k==1 && state.Active==0 && !state.Stalled(now))continue;
                var packet=new SteamPacket(SteamPacketKind.Probe,scope,NextSequence(),Empty);
                state.Probe(k,packet.Sequence,now);
                try{send(packet,k);}catch(IOException ex){TraceNet("route probe "+k+" "+ex.Message);}
            }
        }
        private void MaintainRoute(float now){
            ProbePaths(route,now,LobbyId,(p,k)=>{if(k==1)SendClassic(peer,p);else SendTo(peer,p);});
            RoomPipe pipe;
            bool available=pipes.TryGetValue(peer,out pipe) && pipe.Ready && !pipe.Busy;
            if(route.Active!=2 && route.Stalled(now) && pipe==null){
                pipes.Add(peer,new RoomPipe(LobbyId,peer.m_SteamID,false));
            }
            int target=route.Choose(now,available);
            if(target==route.Active)return;
            int previous=route.Active;
            if(previous==2 && pipe!=null){roomPing=0;pipe.ConfirmByResponse();}
            roomSelected=target==2;classicSelected=target==1;
            route.Select(target,now);lastContact=now;probeAt=nextClassic=now;
            TraceNet("live route "+previous+" -> "+target+" retry="+(route.Flight!=null));
            if(route.Flight!=null){
                try{Send(route.Flight);}
                catch(IOException ex){TraceNet("route retry "+ex.Message);route.Failed(now);}
            }
        }
        private void Send(SteamPacket packet){
            if(roomSelected){
                var pipe=pipes[peer];
                if(roomPing!=0){roomPing=0;pipe.ConfirmByResponse();}
                pipe.Queue(packet.Encode(),Time.realtimeSinceStartup);
            }else if(classicSelected)SendClassic(peer,packet);else SendTo(peer,packet);}
        private void SendTo(CSteamID target,SteamPacket packet,int channel=Channel)
        {
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(target);
            byte[] bytes = packet.Encode();
            var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                EResult result = SteamNetworkingMessages.SendMessageToUser(ref identity, pinned.AddrOfPinnedObject(),
                    (uint)bytes.Length, Steamworks.Constants.k_nSteamNetworkingSend_Reliable | Steamworks.Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession, channel);
                if(result!=EResult.k_EResultOK){
                    TraceNet("send failed "+packet.Kind+" code="+result);
                    throw new IOException("Steam P2P send failed: " + result);
                }
            }
            finally { pinned.Free(); }
        }

        internal Task<byte[]> Request(byte[] payload)
        {
            if (!Connected || IsHost || pending != null) throw new IOException("Steam guest connection is unavailable");
            if(ClassicRoom)MaintainRoute(Time.realtimeSinceStartup);
            requestSequence = NextSequence();
            var request=new SteamPacket(SteamPacketKind.Request,LobbyId,requestSequence,payload);
            if(ClassicRoom)route.Begin(request,Time.realtimeSinceStartup);
            try{Send(request);}catch(IOException e){
                if(!ClassicRoom)throw;
                route.Failed(Time.realtimeSinceStartup);TraceNet("retry queued "+e.Message);
            }
            pendingUntil = Time.realtimeSinceStartup + (NativeMod.WaitingForWorld ? 120f : NativeMod.OwnerBusy ? NativeMod.OwnerWaitSeconds : Timeout);
            pending = new TaskCompletionSource<byte[]>();
            return pending.Task;
        }

        internal void ResetExchange()
        {
            gameRequests.Clear();
            FailPending("Steam 配对连接已更新");
        }

        internal void ProcessGameRequests(Func<byte[], byte[]> dispatch)
        {
            if (!IsHost || gameRequests.Count == 0) return;
            SteamPacket packet = gameRequests.Dequeue();
            Send(new SteamPacket(SteamPacketKind.Reply, LobbyId, packet.Sequence, dispatch(packet.Body)));
        }

        private void FailPending(string reason)
        {
            if (pending == null) return;
            route.Flight=null;
            pending.TrySetException(new IOException(reason));
            pending = null;
        }

        private void CloseChannel()
        {
            if (peer == CSteamID.Nil) return;
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(peer);
            SteamNetworkingMessages.CloseChannelWithUser(ref identity, Channel);
        }

        internal void LeaveOpeningRoom()
        {
            if(retryDraft392!=null){retryDraft392=null;ResetRoom("Left Steam room",SteamReady(),true);}
            else if (HasLobby && !IsHost) ResetRoom("Left Steam room", true);
        }

        private void ResetRoom(string message, bool contactSteam,bool retainPeers=false)
        {
            if(testingReturn && NativeMod.PeerMode && !NativeMod.OfflineChosen)retainPeers=true;
            testingReturn=false;
            ownerMissingSince=updateFaultSince=-1;
            // Invalidate the old room even when Steam is no longer reachable.
            ulong old = LobbyId;
            silentSince=lastPrimaryResponse=-1;
            DropCold(contactSteam);
            DropReclaim(contactSteam);
            ForgetDiscovery();
            TraceNet("leave");ResetCheck();
            if(steamFour){
                foreach(var p in fourPeers)if(contactSteam && p!=CSteamID.Nil){
                    try{var id=new SteamNetworkingIdentity();id.SetSteamID(p);SteamNetworkingMessages.CloseChannelWithUser(ref id,Channel);}
                    catch(Exception e){TraceNet("close channel "+e.GetType().Name);}
                }
                Array.Clear(fourPeers,0,fourPeers.Length);if(!retainPeers)NativeMod.EndFour();lockedPeers=null;startPending=false;
            }
            createFour=steamFour=false;
            bool cancel = working;
            working = false;
            operationDeadline = 0;
            joining = CSteamID.Nil;
            if (cancel)
            {
                if (create != null) create.Cancel();
                if (join != null) join.Cancel();
            }
            if (contactSteam && HasLobby)
            {
                try { CloseChannel(); }
                catch (Exception e) { Debug.LogWarning("[Galaxy Steam] Close channel: "+e.Message); }
                try { if(directScope==0 && (!retainPeers || lobby!=meshRoom))SteamMatchmaking.LeaveLobby(lobby); }
                catch (Exception e) { Debug.LogWarning("[Galaxy Steam] Leave: "+e.Message); }
            }
            advertised=null;
            lastContact = probeAt = pendingUntil = 0;
            probeSequence = requestSequence = 0;
            directScope=0;
            lobby = owner = peer = CSteamID.Nil;
            connected = false;
            gameRequests.Clear();
            showFriends = false;
            friends.Clear();
            FailPending(message);
            if (old != 0 && retryDraft392==null) NativeMod.SteamRoomClosed(old);
            SetStatus(message);
        }

        internal void SetStatus(string message)
        {
            if (status == message) return;
            status = message;
            if(message!=null && (message.Contains("房间阶段或配置码不符") || message.Contains("协议或游戏版本不一致")))NativeMod.SafetyAlert(message);
            Debug.Log("[Galaxy Steam] " + message);
        }

        private void Invite()
        {
            if (!SteamUtils.IsOverlayEnabled())
            {
                friends.Clear();
                const EFriendFlags filter = EFriendFlags.k_EFriendFlagImmediate;
                int count = SteamFriends.GetFriendCount(filter);
                for (int index = 0; index < count; index++)
                {
                    CSteamID friend = SteamFriends.GetFriendByIndex(index, filter);
                    if (friend != CSteamID.Nil)
                        friends.Add(new KeyValuePair<CSteamID, string>(friend, SteamFriends.GetFriendPersonaName(friend)));
                }
                showFriends = true;
                SetStatus(friends.Count > 0 ? "Steam overlay unavailable | choose a friend below" : "No Steam friends available");
                return;
            }
            SteamFriends.ActivateGameOverlayInviteDialog(lobby);
            SetStatus("Steam invite dialog opened");
        }

        private void SendInvite(CSteamID friend)
        {
            bool sent = SteamMatchmaking.InviteUserToLobby(lobby, friend);
            SetStatus(sent ? "Steam invite sent" : "Steam could not send the invite");
        }

        private bool records;
        private string advertised;
        private void OnDestroy()
        {
            EditMode(false);
            if (HasLobby || working) ResetRoom("已离开 Steam 房间", CanLeaveAtShutdown());
            if(classicInvite!=null)classicInvite.Dispose();
            if(classicFail!=null)classicFail.Dispose();
            if(roomMessages!=null)roomMessages.Dispose();
            if(hostRoomUpdate!=null)hostRoomUpdate.Dispose();
            if(offers!=null)offers.Dispose();
            if(failures!=null)failures.Dispose();
            if (invite != null) invite.Dispose();
            if (incoming != null) incoming.Dispose();
            if (create != null) create.Dispose();
            if (join != null) join.Dispose();
            if (Instance == this) Instance = null;
        }
    }
}
