using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class SteamLobby {
    private const int ClassicChannel=28643;
    private Callback<P2PSessionRequest_t> classicInvite;
    private Callback<P2PSessionConnectFail_t> classicFail;
    private readonly HashSet<CSteamID> classicUsers=new HashSet<CSteamID>();
    private readonly HashSet<CSteamID> classicReady=new HashSet<CSteamID>();
    private readonly HashSet<uint> classicProbes=new HashSet<uint>();
    private bool classicTrying,classicSelected;
    private float nextClassic;
    private byte[] classicBuffer;
    private bool ClassicRoom {get{return steamFour && directScope==0 && HasLobby;}}
    private void ClassicEvents(){
        classicInvite=Callback<P2PSessionRequest_t>.Create(m=>{
            var id=m.m_steamIDRemote;
            if(!(NativeMod.PeerMode && NativeMod.AllowSteamPeer(id)) && (!ClassicRoom || !Known(id)))return;
            try{classicUsers.Add(id);TraceNet("legacy accept="+SteamNetworking.AcceptP2PSessionWithUser(id));}
            catch(Exception e){TraceNet("legacy accept "+e.GetType().Name);}
        });
        classicFail=Callback<P2PSessionConnectFail_t>.Create(m=>{
            if(!ClassicRoom || !Known(m.m_steamIDRemote))return;
            TraceNet("legacy failed code="+m.m_eP2PSessionError);
            DropClassic(m.m_steamIDRemote);
        });
    }
    private void DropClassic(CSteamID id){
        classicReady.Remove(id);
        if(classicUsers.Remove(id))try{SteamNetworking.CloseP2PChannelWithUser(id,ClassicChannel);}
        catch(Exception e){TraceNet("legacy close "+e.GetType().Name);}
    }
    private void ClearClassic(){
        ResetPaths();ClearPipes();classicTrying=classicSelected=false;nextClassic=0;classicProbes.Clear();
        foreach(var id in new List<CSteamID>(classicUsers))DropClassic(id);
        classicReady.Clear();
    }
    private void ModernFailure(int code){TraceNet("new P2P failure "+code);TryClassic();}
    private void TryClassic(){
        if(classicTrying || !Checking || !steamFour || IsHost || directScope!=0)return;
        classicTrying=true;nextClassic=0;TraceNet("legacy probing");
    }
    private void SendClassic(CSteamID id,SteamPacket packet,int channel=ClassicChannel){
        var b=packet.Encode();
        classicUsers.Add(id);
        try{
            if(SteamNetworking.SendP2PPacket(id,b,(uint)b.Length,EP2PSend.k_EP2PSendReliable,channel))return;
        }catch(Exception e){throw new IOException("旧版 Steam P2P 接口不可用",e);}
        throw new IOException("旧版 Steam P2P 发送失败");
    }
    private void ClassicTick(float now){
        if(!ClassicRoom)return;
        if(Checking && now-startCheck>=3)TryClassic();
        if(!IsHost && peer!=CSteamID.Nil && (classicSelected || Checking && classicTrying) && now>=nextClassic){
            ClassicProbe(now);
        }
        uint size;CSteamID sender;
        for(int i=0;i<16 && SteamNetworking.IsP2PPacketAvailable(out size,ClassicChannel);i++){
            if(classicBuffer==null)classicBuffer=new byte[1024*1024];
            if(!SteamNetworking.ReadP2PPacket(classicBuffer,(uint)classicBuffer.Length,out size,out sender,ClassicChannel))break;
            if(!Known(sender) || size<SteamPacket.HeaderSize || size>SteamPacket.HeaderSize+SteamPacket.MaxBodySize)continue;
            var b=new byte[size];Buffer.BlockCopy(classicBuffer,0,b,0,(int)size);
            try{ClassicPacket(sender,SteamPacket.Decode(b));}
            catch(InvalidDataException){TraceNet("legacy invalid packet");}
            catch(IOException e){TraceNet("legacy io "+e.Message);}
        }
    }
    private void ClassicProbe(float now){
            nextClassic=now+2;
            var seq=NextSequence();
            classicProbes.RemoveWhere(k=>!probes.ContainsKey(k) || now-probes[k]>30);
            foreach(var key in new List<uint>(probes.Keys))if(now-probes[key]>30)probes.Remove(key);
            probes[seq]=now;classicProbes.Add(seq);
            try{SendClassic(peer,new SteamPacket(SteamPacketKind.Probe,LobbyId,seq,Empty));sentCount++;}
            catch(IOException e){reason=e.Message;TraceNet("legacy probe failed");}
    }
    private bool SelectClassic(uint seq,float now){
        if(!(Checking || classicSelected) || !classicProbes.Remove(seq) || !Ack(seq,now))return false;
        if(!classicSelected)TraceNet("legacy selected");
        classicSelected=true;return true;
    }
    private void ClassicPacket(CSteamID sender,SteamPacket p){
        if(p.Lobby!=LobbyId || !Known(sender))return;
        if(!IsHost && sender==peer && PathReply(p,true))return;
        if(IsHost){
            if(p.Kind==SteamPacketKind.Probe){
                if(classicReady.Add(sender))TraceNet("legacy probe received "+Token(sender.m_SteamID));
                SendClassic(sender,new SteamPacket(SteamPacketKind.ProbeReply,LobbyId,p.Sequence,Empty));
            }else if(p.Kind==SteamPacketKind.Request && classicReady.Contains(sender))RouteFour(sender,p,true);
        }else if(p.Kind==SteamPacketKind.ProbeReply && SelectClassic(p.Sequence,Time.realtimeSinceStartup))MarkConnected();
        else if(sender==peer && connected && p.Kind==SteamPacketKind.Reply)Route(p);
    }
    private Callback<LobbyInvite_t> offers;
    private Callback<LobbyChatMsg_t> roomMessages;
    private Guid roomChallenge;
    private bool roomConfirmed,numberOpen,numberEntry=true;
    private float nextHello;
    private string steamNumber="";
    private readonly HashSet<CSteamID> nudged=new HashSet<CSteamID>();
    private readonly Dictionary<CSteamID,float> answered=new Dictionary<CSteamID,float>();
    // No seats, save data or credentials travel over lobby chat. Steam supplies the sender.
    private static byte[] Beacon(ulong room,ulong to,Guid token,bool reply){
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write(0x31485447);w.Write(room);w.Write(to);w.Write(token.ToByteArray());w.Write(reply);
            return stream.ToArray();
        }
    }
    private static Guid ReadBeacon(byte[] data,ulong room,ulong to,bool reply){
        if(data==null || data.Length!=37 || BitConverter.ToInt32(data,0)!=0x31485447 ||
            BitConverter.ToUInt64(data,4)!=room || BitConverter.ToUInt64(data,12)!=to || data[36]!=(reply?1:0))return Guid.Empty;
        var b=new byte[16];Buffer.BlockCopy(data,20,b,0,16);return new Guid(b);
    }
    private void SendBeacon(CSteamID to,Guid token,bool reply){
        var b=Beacon(LobbyId,to.m_SteamID,token,reply);
        bool ok=SteamMatchmaking.SendLobbyChatMsg(lobby,b,b.Length);
        TraceNet("room "+(reply?"ack":"hello")+" queued="+ok);
    }
    private void LobbyMessage(LobbyChatMsg_t msg){
        if(NativeMod.PeerMode && msg.m_ulSteamIDLobby==meshRoom.m_SteamID &&
           !(testingReturn && meshRoom==lobby && msg.m_ulSteamIDUser==owner.m_SteamID)){MeshMessage(msg);return;}
        if(!steamFour || lobby==CSteamID.Nil || msg.m_ulSteamIDLobby!=LobbyId || NativeMod.ClosingRoom)return;
        try{
            var data=new byte[4096];CSteamID sender;EChatEntryType kind;
            int n=SteamMatchmaking.GetLobbyChatEntry(lobby,(int)msg.m_iChatID,out sender,data,data.Length,out kind);
            if(n<4 || n>data.Length || sender.m_SteamID!=msg.m_ulSteamIDUser || kind!=EChatEntryType.k_EChatEntryTypeChatMsg)return;
            if(sender==local){if(BitConverter.ToInt32(data,0)==0x31485447)TraceNet("room local echo");return;}
            Array.Resize(ref data,n);
            if(BitConverter.ToInt32(data,0)==RoomPipe.Magic){RoomData(sender,data);return;}
            if(n!=37)return;
            var nonce=ReadBeacon(data,LobbyId,local.m_SteamID,!IsHost);
            if(nonce==Guid.Empty)return;
            if(IsHost){
                SyncMembers();
                if(!Known(sender))return;
                float at;if(answered.TryGetValue(sender,out at) && Time.realtimeSinceStartup<at)return;
                answered[sender]=Time.realtimeSinceStartup+2;
                TraceNet("room hello received "+Token(sender.m_SteamID));
                SendBeacon(sender,nonce,true);Nudge(sender);
            }else if(Checking && sender==owner && nonce==roomChallenge){
                NoteHostResponse(Time.realtimeSinceStartup);
                if(roomConfirmed)return;
                roomConfirmed=true;probeAt=0;Allow(sender);TraceNet("room ack verified");
            }
        }catch(Exception ex){TraceNet("room chat "+ex.GetType().Name);}
    }
    private void Nudge(CSteamID user){
        try{
            Allow(user);
            SendTo(user,new SteamPacket(SteamPacketKind.Probe,LobbyId,NextSequence(),Empty));
            TraceNet("reverse probe sent "+Token(user.m_SteamID));
        }catch(Exception ex){TraceNet("reverse probe "+ex.GetType().Name);}
    }
    private void Rendezvous(float now){
        if(!steamFour || lobby==CSteamID.Nil || directScope!=0)return;
        try{
            if(IsHost){
                foreach(var u in fourPeers){
                    if(u==CSteamID.Nil || nudged.Contains(u))continue;
                    nudged.Add(u);Nudge(u);
                }
            }else if(Checking && owner!=CSteamID.Nil && now>=nextHello){
                nextHello=now+(roomConfirmed?12:5);
                SendBeacon(owner,roomChallenge,false);
                if(peer==owner)Allow(owner);
            }
        }catch(Exception ex){TraceNet("rendezvous "+ex.GetType().Name);}
    }
    private static bool Rebuild(int round,bool busy,ESteamNetworkingConnectionState state){
        return !busy && round>=3 && (state==ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer ||
            state==ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally ||
            state==ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Dead ||
            (round%3==0 && state!=ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected));
    }
    private static CSteamID ParseNumber(string value){
        ulong v;
        if(!ulong.TryParse((value??"").Trim(),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out v))return CSteamID.Nil;
        var id=new CSteamID(v);return id.IsValid() && id.IsLobby()?id:CSteamID.Nil;
    }
    private bool OpenByNumber(){
        if(!IsHost || !steamFour || lobby==CSteamID.Nil)return false;
        if(!numberOpen && !SteamMatchmaking.SetLobbyType(lobby,ELobbyType.k_ELobbyTypeFriendsOnly))return false;
        numberOpen=true;return true;
    }
    private void NumberHost(float y){
        if(Hit(new Rect(19,y,238,39),"邀请 Steam 好友",tile,light))Invite();
        if(Hit(new Rect(265,y,258,39),numberOpen?CopyText("复制房号")+"  "+LobbyId:"开放好友并复制房号",mint,ink,14)){
            if(!OpenByNumber()){
                SetStatus("未能开启好友加入，请使用邀请");return;
            }
            CopyValue(LobbyId.ToString(),"复制房号");
            SetStatus("已开放好友加入，房号已复制。本房间不会公开列出");
        }
    }
    private void JoinNumber(){
        LeaveField();var target=ParseNumber(steamNumber);
        if(target==CSteamID.Nil){fourError="无效的 Steam 房间号，请重新复制。";return;}
        if(!SteamReady()){fourError="请先登录 Steam";return;}
        fourError="";if(!started)Initialize();Join(target);
    }
    private void NumberFields(float y,bool resume){
        if(Hit(new Rect(20,y,247,30),"Steam 房间号",numberEntry?plum:tile,light,14)){LeaveField();numberEntry=true;fourError="";}
        if(Hit(new Rect(274,y,247,30),"TCP 连接",!numberEntry?plum:tile,light,14)){LeaveField();numberEntry=false;fourError="";}
        if(!numberEntry){JoinFields(y+35,resume);return;}
        Text(new Rect(22,y+33,500,30),"请房主先点「开放好友并复制房号」，再输入数字房号。",muted,14);
        GUI.SetNextControlName("GTnumber");
        steamNumber=GUI.TextField(new Rect(21,y+66,375,34),steamNumber,20,field);
        EditMode(GUI.GetNameOfFocusedControl()=="GTnumber" || GUI.GetNameOfFocusedControl()=="GTnickname");
        if(Hit(new Rect(402,y+66,119,34),"粘贴房号",tile,light,14))steamNumber=(GUIUtility.systemCopyBuffer??"").Trim();
        if(Hit(new Rect(21,y+105,500,37),"加入 Steam 房间",mint,ink))JoinNumber();
    }
    private Callback<SteamNetworkingMessagesSessionFailed_t> failures;
    private CSteamID offered;
    private string inviter;
    private float expires;
    private readonly Queue<string> journal=new Queue<string>();
    private readonly Dictionary<uint,float> probes=new Dictionary<uint,float>();
    private readonly Dictionary<CSteamID,float> held=new Dictionary<CSteamID,float>();
    private float startCheck=-1, nextSample, nextHeld, previousUpdate;
    private int attempt, memberCount, sentCount, replyCount;
    private string state, members, reason;
    private Task export;
    private string exportResult;
    private float exportUntil;
    private bool Checking {get{return startCheck>=0 && !connected;}}
    private static string Token(ulong id){
        if(id==0)return "-";
        using(var sha=System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(BitConverter.GetBytes(id)),0,6).Replace("-","");
    }
    private void TraceNet(string value){
        string line=System.DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")+" t="+Time.realtimeSinceStartup.ToString("F2")+
            " thread="+System.Threading.Thread.CurrentThread.ManagedThreadId+" room="+Token(LobbyId)+" "+(IsHost?"host":HasLobby?"guest":"idle")+" "+value;
        if(journal.Count>=350)journal.Dequeue();
        journal.Enqueue(line);
        Debug.Log("[Galaxy Link] "+line);
    }
    private static string ReportDir(){return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);}
    private void ExportReport(){
        if(export!=null)return;
        string data="Galaxy Together "+PairProtocol.Release+" | "+Application.unityVersion+" | "+Environment.Version+
            " | protocol "+LobbyProtocol+(steamFour?" four":"")+" | sent="+sentCount+" replies="+replyCount+" | "+System.DateTime.UtcNow.ToString("O")+"\r\n"+string.Join("\r\n",journal.ToArray());
        data+="\r\n"+NativeMod.BuildReport+"\r\n"+NativeMod.HookReport;
        data+="\r\n运行采样\r\n"+string.Join("\r\n",healthHistory.ToArray())+"\r\n"+fileHealth+"\r\n"+fileInventory;
        string dir=ReportDir();
        if(string.IsNullOrEmpty(dir))dir=Application.persistentDataPath;
        string path=Path.Combine(dir,"GalaxyDiag-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+System.Diagnostics.Process.GetCurrentProcess().Id+".txt");
        exportResult=dir==Application.persistentDataPath?"已导出至游戏日志目录":"已导出至桌面";
        exportUntil=0;
        export=Task.Run(()=>File.WriteAllText(path,data));
    }
    private void ExportButton(){
        if(!diagnosticOpen){if(Hit(new Rect(379,449,145,36),"本地诊断",tile,light))diagnosticOpen=true;return;}
        if(export!=null && export.IsCompleted){
            if(export.Exception!=null)exportResult="导出失败，请重试";
            export=null;exportUntil=Time.realtimeSinceStartup+5;
        }
        if(Hit(new Rect(379,449,145,36),export!=null?"导出中":Time.realtimeSinceStartup<exportUntil?exportResult:"导出连接诊断",tile,light))ExportReport();
    }
    private void Offer(CSteamID room,string name){
        if(room==CSteamID.Nil || room==lobby)return;
        offered=room;expires=Time.realtimeSinceStartup+180;
        inviter=name??"Steam 好友";
        inviter=inviter.Replace("<","＜").Replace(">","＞").Replace("\n"," ").Replace("\r"," ");
        if(inviter.Length>12)inviter=inviter.Substring(0,12)+"…";
        TraceNet("invite room="+Token(room.m_SteamID));
        if(Game.Instance==null && !HasLobby && !NativeMod.FourActive){expanded=true;records=false;}
        else if(NativeMod.FourSave && !HasLobby && (!NativeMod.FourActive || NativeMod.PeerMode)){expanded=true;fourLink=true;quickChat=showAssignment=fourHistoryPage=showFourStories=false;}
        else SetStatus("收到 Steam 邀请，请先离房后在大厅接受");
    }
    private void SteamEvents(){
        ClassicEvents();
        roomMessages=Callback<LobbyChatMsg_t>.Create(LobbyMessage);
        offers=Callback<LobbyInvite_t>.Create(m=>{
            if(m.m_ulGameID!=SteamUtils.GetAppID().m_AppId || NativeMod.ClosingRoom)return;
            Offer(new CSteamID(m.m_ulSteamIDLobby),SteamFriends.GetFriendPersonaName(new CSteamID(m.m_ulSteamIDUser)));
        });
        failures=Callback<SteamNetworkingMessagesSessionFailed_t>.Create(m=>{
            if(!HasLobby)return;
            var user=m.m_info.m_identityRemote.GetSteamID();
            if(user!=peer && Array.IndexOf(fourPeers,user)<0)return;
            TraceNet("session failed user="+Token(user.m_SteamID)+" code="+m.m_info.m_eEndReason+" state="+m.m_info.m_eState);
            if(Checking && user==peer)ModernFailure(m.m_info.m_eEndReason);
            if(Checking && user==peer)reason="Steam 会话失败 "+m.m_info.m_eEndReason;
        });
    }
    private void BeginCheck(float now){
        ClearClassic();
        roomConfirmed=false;roomChallenge=Guid.NewGuid();nextHello=0;
        attempt=1;startCheck=now;probeAt=0;probes.Clear();sentCount=replyCount=0;reason=null;
        TraceNet("handshake begin owner="+Token(owner.m_SteamID));
    }
    private void ResetCheck(){
        ClearClassic();
        numberOpen=roomConfirmed=false;answered.Clear();nudged.Clear();
        startCheck=-1;attempt=memberCount=sentCount=replyCount=0;
        nextSample=nextHeld=0;members=state=reason=null;held.Clear();probes.Clear();
    }
    private bool Advance(float now){
        if(!Checking)return false;
        if(now-startCheck<30)return false;
        startCheck=now;probeAt=0;attempt++;nextHello=0;roomConfirmed=false;roomChallenge=Guid.NewGuid();
        probes.Clear();reason=null;
        SetStatus("Steam 尚未回应，正在持续重试。离开房间可停止");
        TraceNet("retry "+attempt);
        return true;
    }
    private void RestartChannel(){
        if(peer==CSteamID.Nil || pending!=null)return;
        try{
            var id=new SteamNetworkingIdentity();id.SetSteamID(peer);
            SteamNetConnectionInfo_t info;SteamNetConnectionRealTimeStatus_t stats;
            var st=SteamNetworkingMessages.GetSessionConnectionInfo(ref id,out info,out stats);
            if(steamFour && !IsHost && Checking && Rebuild(attempt,NativeMod.AllowSteamPeer(peer),st))
                TraceNet("session rebuild "+st+" closed="+SteamNetworkingMessages.CloseSessionWithUser(ref id));
            else {CloseChannel();TraceNet("channel retry "+st);}
            Allow(peer);
        }catch(Exception ex){TraceNet("rebuild "+ex.GetType().Name);}
    }
    private bool Ack(uint seq,float now){
        float at;
        if(!probes.TryGetValue(seq,out at) || now-at>30 || now<at || at<lastContact && connected)return false;
        probes.Remove(seq);replyCount++;
        if(!connected)TraceNet("probe reply seq="+seq+" ms="+(int)((now-at)*1000));
        return true;
    }
    private bool Allow(CSteamID user){
        var id=new SteamNetworkingIdentity();id.SetSteamID(user);
        bool ok=SteamNetworkingMessages.AcceptSessionWithUser(ref id);
        TraceNet("accept user="+Token(user.m_SteamID)+" ok="+ok);
        return ok;
    }
    private bool Known(CSteamID user){
        return user!=CSteamID.Nil && ((steamFour && IsHost)?MemberIndex(user)>=0:peer==user);
    }
    private void SampleNet(float now){
        if(directScope!=0)return;
        if(held.Count>0 && now>=nextHeld){
            nextHeld=now+0.5f;
            foreach(var user in new List<CSteamID>(held.Keys)){
                if(now>held[user]){held.Remove(user);TraceNet("pending session expired");}
                else if(Known(user) && Allow(user))held.Remove(user);
            }
        }
        if(now<nextSample || (!Checking && !IsHost))return;
        nextSample=now+(Checking?2:5);
        try{
            memberCount=SteamMatchmaking.GetNumLobbyMembers(lobby);
            string list="";
            for(int i=0;i<Math.Min(4,memberCount);i++)list+=" "+Token(SteamMatchmaking.GetLobbyMemberByIndex(lobby,i).m_SteamID);
            if(list!=members){members=list;TraceNet("members="+memberCount+list);}
            SteamRelayNetworkStatus_t relay;
            string s="relay="+SteamNetworkingUtils.GetRelayNetworkStatus(out relay);
            foreach(var u in (steamFour && IsHost?fourPeers:new[]{peer})){
                if(u==CSteamID.Nil)continue;
                SteamNetConnectionInfo_t info;SteamNetConnectionRealTimeStatus_t stats;
                var id=new SteamNetworkingIdentity();id.SetSteamID(u);
                var st=SteamNetworkingMessages.GetSessionConnectionInfo(ref id,out info,out stats);
                s+=" "+Token(u.m_SteamID)+"="+st+" end="+info.m_eEndReason+" relayPOP="+info.m_idPOPRelay+" ping="+stats.m_nPing;
            }
            if(state!=s){state=s;TraceNet(s);}
        }catch(Exception e){TraceNet("sample unavailable "+e.GetType().Name);}
    }
    private void CheckPanel(){
        float now=Time.realtimeSinceStartup;
        Band(159,pipes.Count>0?"正在测试 Lobby 备用通道":classicTrying?"同时测试新版与旧版 P2P":"Steam 连接检查","第 "+attempt+" 次");
        Text(new Rect(26,202,486,38),"成员 "+memberCount+" 人    ·    "+(pipes.Count>0?"P2P 暂未连通，正在核对备用通道":roomConfirmed?"房间握手成功，等待 P2P":"等待房间握手或 P2P"),light,16);
        Text(new Rect(26,243,486,42),peer==CSteamID.Nil?"等待房主出现在成员列表":"已发送 "+sentCount+" 次探测    ·    有效回复 "+replyCount,light,16);
        Text(new Rect(26,286,486,43),reason??("等待房主回应，"+Math.Max(0,(int)Math.Ceiling(30-now+startCheck))+" 秒后继续重试"),amber,15);
        if(Hit(new Rect(18,338,506,42),"重新测试连接",mint,ink)){
            BeginCheck(now);RestartChannel();SetStatus("正在重新测试 Steam 连接");
        }
    }
 }
}
