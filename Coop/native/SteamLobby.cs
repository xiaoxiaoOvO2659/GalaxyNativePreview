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
        private const float Timeout = 15f;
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

        internal void FourFailure(string why){CloseFour();SetStatus(why);}
        private void Update()
        {
            PollTcp();
            if(NativeMod.ClosingRoom)return;
            try
            {
                if (!SteamReady())
                {
                    if (HasLobby || working){if(steamFour)NativeMod.LostSteam();else NativeMod.RetrySteamFailure();ResetRoom("Steam 已离线，请登录后重新建房", false);}
                    else if (!wasOffline) SetStatus("Steam 未连接，恢复在线后可以重新建房");
                    wasOffline = true;
                    return;
                }
                if (!started) Initialize();
                else if (wasOffline) SetStatus("Steam 已恢复，可重新建房或接受邀请");
                wasOffline = false;
                if (working && Time.realtimeSinceStartup >= operationDeadline){
                    NativeMod.RetrySteamFailure();
                    ResetRoom("Steam 建房或加入超时，可重新尝试", true);
                }
                if (!HasLobby) return;
                if(directScope!=0 && ActiveSteamUser()!=local.m_SteamID){
                    ResetRoom("Steam 账号发生变化，请切回原账号",false);
                    return;
                }
                if (directScope==0 && SteamMatchmaking.GetLobbyOwner(lobby) != owner)
                {
                    if(steamFour && NativeMod.ContinueSteam())DetachLobby();
                    else ResetRoom("房主已离开，原房间已关闭。已配对的玩家可一键重连。", true);
                    return;
                }

                if(directScope==0 && IsHost && advertised!=(steamFour?FourVersion:RoomVersion)){
                    if(!SteamMatchmaking.SetLobbyData(lobby,LobbyKey,steamFour?FourVersion:RoomVersion)){
                        ResetRoom("续玩房间版本发布失败，请重新建房",true);return;
                    }
                    advertised=steamFour?FourVersion:RoomVersion;
                }
                UpdatePeer();
                Receive();
                if(steamFour && IsHost)return;
                float now = Time.realtimeSinceStartup;
                if (pending != null && now >= pendingUntil)
                    FailPending("Steam game request timed out");
                if (connected && now - lastContact > (NativeMod.WaitingForWorld ? 120f : NativeMod.OwnerBusy ? NativeMod.OwnerWaitSeconds : Timeout))
                {
                    connected = false;
                    NativeMod.OpeningPeerChanged();
                    gameRequests.Clear();
                    FailPending("The 暂未收到对方的 Steam 响应");
                    SetStatus("暂未收到对方的 Steam 响应");
                }
                if (!IsHost && peer != CSteamID.Nil && now >= probeAt)
                {
                    probeAt = now + 2f;
                    try
                    {
                        probeSequence = NextSequence();
                        Send(new SteamPacket(SteamPacketKind.Probe, LobbyId, probeSequence, Empty));
                    }
                    catch (IOException error) { SetStatus(error.Message); }
                }
            }
            catch (Exception error)
            {
                if (HasLobby || working) ResetRoom(error.Message, false);
                else SetStatus(error.Message);
            }
        }

        private void LateUpdate()
        {
            if(NativeMod.ClosingRoom)return;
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
            invite = Callback<GameLobbyJoinRequested_t>.Create(message => Join(message.m_steamIDLobby));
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
            if(NativeMod.SetupIssue!=null){SetStatus(NativeMod.SetupIssue);return;}
            try
            {
                if (!SteamReady())
                {
                    SetStatus("未登录 Steam，可使用已配置的 TCP");
                    return;
                }
                if (!started) Initialize();
                if (working || HasLobby) return;
                // The fallback menu button must advertise the same protocol as
                // the main lobby. Keep the legacy paired-save path in game.
                if(Game.Instance==null && !NativeMod.PairConfigured)createFour=true;
                working = true;
                operationDeadline = Time.realtimeSinceStartup + 20f;
                SetStatus("正在创建私人房间");
                var call = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePrivate, createFour?NativeMod.Seats:2);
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
            owner = local;steamFour=requestedFour;
            if(steamFour)try{NativeMod.BeginFour(false);}catch(Exception ex){ResetRoom(ex.Message,true);return;}
            if (!SteamMatchmaking.SetLobbyData(lobby, LobbyKey, steamFour?FourVersion:RoomVersion))
            {
                ResetRoom("Steam could not publish room metadata", true);
                return;
            }
            SetStatus("房间已建立，请邀请好友");
        }

        private void Join(CSteamID requested)
        {
            if(NativeMod.ClosingRoom)return;
            expanded = true;
            if(NativeMod.PeerMode && !NativeMod.LeaveForInvite()){SetStatus("请等待交割保存结束后再接受邀请");return;}
            if(NativeMod.SetupIssue!=null || NativeMod.FourActive || NativeMod.HasOpeningTcp || NativeMod.TcpPaired || NativeMod.HasRetry){
                SetStatus(NativeMod.SetupIssue??"请先断开 TCP 或停止重连");return;
            }
            if (requested == CSteamID.Nil || requested == lobby || working) return;
            if (HasLobby)
            {
                SetStatus("Leave this room before accepting another invite");
                return;
            }
            try
            {
                working = true;
                operationDeadline = Time.realtimeSinceStartup + 20f;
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
            working = false;
            var entered = new CSteamID(result.m_ulSteamIDLobby);
            bool expected = entered == joining;
            joining = CSteamID.Nil;
            if (ioFailed || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                if(ioFailed)NativeMod.RetrySteamFailure();else NativeMod.StopFourRetry();
                SetStatus("Steam 房间不可用，请让房主重新邀请 " + result.m_EChatRoomEnterResponse);
                return;
            }
            lobby = entered;
            owner = SteamMatchmaking.GetLobbyOwner(lobby);
            steamFour=SteamMatchmaking.GetLobbyData(lobby,LobbyKey)==FourVersion && (Game.Instance==null || NativeMod.FourSave) && !NativeMod.PairConfigured;
            if (!expected || owner == CSteamID.Nil || owner == local ||
                SteamMatchmaking.GetLobbyData(lobby, LobbyKey) != (steamFour?FourVersion:RoomVersion))
            {
                ResetRoom("房间阶段或配置码不符。续玩请先载入本机联机档，并核对双方版本和 DLC。", true);
                return;
            }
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
            peer = member;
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
            if (!HasLobby) return;
            UpdatePeer();
            if ((steamFour && IsHost)?MemberIndex(identity.GetSteamID())>=0:peer != CSteamID.Nil && identity.GetSteamID() == peer)
                SteamNetworkingMessages.AcceptSessionWithUser(ref identity);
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
                    var p=SteamPacket.Decode(bytes);
                    if(p.Lobby==PeerScope)NativeMod.DirectPacket(sender,p,this);
                    continue;
                }
                try { if(steamFour && IsHost)RouteFour(sender,SteamPacket.Decode(bytes));else Route(SteamPacket.Decode(bytes)); }
                catch (InvalidDataException error) { SetStatus(error.Message); }
                catch (IOException error) { SetStatus(error.Message); }
            }
        }

        private void Route(SteamPacket packet)
        {
            if (packet.Lobby != LobbyId) return;
            if (IsHost && packet.Kind == SteamPacketKind.Probe)
            {
                Send(new SteamPacket(SteamPacketKind.ProbeReply, LobbyId, packet.Sequence, Empty));
                MarkConnected();
            }
            else if (!IsHost && packet.Kind == SteamPacketKind.ProbeReply && packet.Sequence == probeSequence)
                MarkConnected();
            else if (IsHost && connected && packet.Kind == SteamPacketKind.Request && gameRequests.Count < 8)
                gameRequests.Enqueue(packet);
            else if (!IsHost && pending != null && packet.Kind == SteamPacketKind.Reply &&
                packet.Sequence == requestSequence)
            {
                pending.TrySetResult(packet.Body);
                pending = null;
            }
        }

        private void MarkConnected()
        {
            lastContact = Time.realtimeSinceStartup;
            if (connected) return;
            connected = true;
            if(steamFour && !IsHost && !NativeMod.FourGuest){NativeMod.JoinFour(null,null,this);lastFourLobby=lobby;}
            SetStatus("Steam 连接成功");
        }

        private uint NextSequence()
        {
            if (++sequence == 0) sequence++;
            return sequence;
        }

        private void Send(SteamPacket packet){SendTo(peer,packet);}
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
                if (result != EResult.k_EResultOK) throw new IOException("Steam P2P send failed: " + result);
            }
            finally { pinned.Free(); }
        }

        internal Task<byte[]> Request(byte[] payload)
        {
            if (!Connected || IsHost || pending != null) throw new IOException("Steam guest connection is unavailable");
            requestSequence = NextSequence();
            Send(new SteamPacket(SteamPacketKind.Request, LobbyId, requestSequence, payload));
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
            if (HasLobby && !IsHost) ResetRoom("Left Steam room", true);
        }

        private void ResetRoom(string message, bool contactSteam,bool retainPeers=false)
        {
            // Invalidate the old room even when Steam is no longer reachable.
            ulong old = LobbyId;
            if(steamFour){
                foreach(var p in fourPeers)if(contactSteam && p!=CSteamID.Nil){var id=new SteamNetworkingIdentity();id.SetSteamID(p);SteamNetworkingMessages.CloseChannelWithUser(ref id,Channel);}
                Array.Clear(fourPeers,0,3);if(!retainPeers)NativeMod.EndFour();lockedPeers=null;startPending=false;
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
                try { if(directScope==0)SteamMatchmaking.LeaveLobby(lobby); }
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
            if (old != 0) NativeMod.SteamRoomClosed(old);
            SetStatus(message);
        }

        internal void SetStatus(string message)
        {
            if (status == message) return;
            status = message;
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
            if (invite != null) invite.Dispose();
            if (incoming != null) incoming.Dispose();
            if (create != null) create.Dispose();
            if (join != null) join.Dispose();
            if (Instance == this) Instance = null;
        }
    }
}
