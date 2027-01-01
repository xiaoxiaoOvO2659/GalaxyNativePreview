using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Steamworks;
namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static string DiscoveryScope {get{return four==null?null:four.PairScope;}}
    internal static ulong DiscoveryOwner {get{return four==null?0:four.LastOwner;}}
    private static string joiningAddress,joiningCode;
    private static string[] reuseCodes;
    internal static bool FourRetrying {get{return four!=null && four.retryAt>0;}}
    internal static bool OfflineChosen {get{return four!=null && four.manualOffline;}}
    internal static bool CanRediscover {get{return four!=null && four.autoPaired && !four.manualOffline &&
        !four.DeferConnection && (!FourActive || four.SafeReturn);}}
    internal static void ChooseOffline(){
        if(four==null)return;
        four.CancelAuto();four.SetOffline(true);
    }
    internal static void RetryFour(SteamLobby ui){
        if(four==null)return;
        if(FourActive && !PeerMode)return;
        if(PeerMode && !four.SafeReturn)throw new IOException("请等待本地保存完成再返回原房间");
        four.SetOffline(false);
        four.CancelAuto();
        try{four.ConnectLast(ui);}
        catch(InvalidDataException){throw;}
        catch(Exception){four.Later();throw;}
    }
    internal static void CheckFourRetry(SteamLobby ui){
        if(four==null || ClosingRoom || FourActive || four.manualOffline || !ui.FreeToReconnect)return;
        // A dropped callback, failed invite or failed transport may have already
        // torn the room down. The paired save still wants a connection.
        if(!FourRetrying){
            if(four.autoPaired)four.Later();
            return;
        }
        if(SetupIssue!=null || Time.realtimeSinceStartup<four.retryAt || four.DeferConnection)return;
        try{four.ConnectLast(ui);}
        catch(InvalidDataException e){
            if(fourIssue!=e.Message){fourIssue=e.Message;SafetyAlert(fourIssue);}
            four.retryAt=Time.realtimeSinceStartup+15f;
        }
        catch(Exception e){fourIssue=e.Message;four.Later();}
    }
    internal static void ArmSteamReturn(){if(four!=null)four.steamRetry=true;}
    internal static bool TryColdSteamPeers(SteamLobby ui){
        return four!=null && four.steamRetry && !FourActive && four.AutoFriends(ui);
    }
    internal static void RetrySteamFailure(){
        if(four!=null && four.steamRetry){four.steamRetry=false;four.Later();}
    }
    internal static void LostSteam(){
        if(four!=null && (four.steamRetry || (FourActive && four.linkSaved)))four.Later();
    }
    private sealed partial class FourSession {
        internal bool linkSaved,steamRetry,autoPaired;
        private float retryPrimaryAt;
        private int primaryFailures;
        private bool SoftLoss(Exception error){
            if(me==0 || ClosingRoom || damaged || (change!=null && !RetryableAssignment) || Frozen || recovering || waitingMatch ||
                error is InvalidDataException || !(error is IOException || error is System.Net.Sockets.SocketException ||
                error is TimeoutException || error is OperationCanceledException))return false;
            if(coldTcp && AutoFriends(SteamLobby.Instance))return true;
            if(!FourActive)return true;
            primaryFailures=Math.Min(8,primaryFailures+1);
            retryPrimaryAt=Time.realtimeSinceStartup+primaryFailures;
            if(sequence>1 || Online(0))priorPrimary=instance;
            confirmed[0]=false;links[0].Contact=-100;
            Show("等待房主响应，"+primaryFailures+" 秒后继续重连。离开房间可停止");
            return true;
        }
        private bool ResumePrimary(){
            if(retryPrimaryAt==0)return false;
            if(Time.realtimeSinceStartup<retryPrimaryAt || DeferConnection)return true;
            if(joiningCode==null && (SteamLobby.Instance==null || !SteamLobby.Instance.Connected))return true;
            bool saved=linkSaved;
            Connect();linkSaved=saved;
            return false;
        }
        internal float retryAt;
        private int attempts;
        internal string PreviousTcpCode(){
            if(me<=0 || !File.Exists(LastPath))return null;
            var v=File.ReadAllLines(LastPath);
            if(v.Length!=4 || v[1]!="TCP" || !v[0].StartsWith(RouteIdentity389+"|"+me+"|",StringComparison.Ordinal) ||
                !ValidSeatCode(v[3]) || SeatNumber(v[3])-1!=me)return null;
            return v[3];
        }
        private string LastPath {get{return Path.Combine(FreightRoot,"Reconnect","four-"+LocalId+".txt");}}
        private string LinkScope {get{return RouteIdentity389+"|"+me+"|"+Branch+"|"+Epoch.ToString("N");}}
        internal bool manualOffline;
        private string PreferencePath {get{return LastPath+".offline";}}
        internal void SetOffline(bool disabled){
            if(manualOffline==disabled)return;
            manualOffline=disabled;
            try{Atomic(PreferencePath,disabled?"offline":"auto");}
            catch(Exception e){Debug.LogWarning("[Galaxy Retry] preference "+e.GetType().Name);
                SafetyAlert("离线选择仅本次有效，无法保存设置");}
        }
        internal void AfterLoad(){
            if(ClosingRoom || FourActive)return;
            try{
                manualOffline=File.Exists(PreferencePath) && File.ReadAllText(PreferencePath).Trim()=="offline";
                if(manualOffline){Show("离线游玩中，点击一键重连恢复自动连接");return;}
                if(!File.Exists(LastPath))return;
                var record=File.ReadAllLines(LastPath);
                if(record.Length<3 || !record[0].StartsWith(RouteIdentity389+"|"+me+"|",StringComparison.Ordinal) ||
                   (record[1]!="Steam" && record[1]!="TCP")){
                    SafetyAlert("存档或席位已变化，请重新建房邀请");return;
                }
                autoPaired=true;
                retryAt=Time.realtimeSinceStartup+3f;
                Debug.Log("[Galaxy Retry] auto load P"+(me+1)+" "+record[1]);
                Show("即将自动连接，可在存档页选择离线游玩");
            }catch(Exception e){Debug.LogWarning("[Galaxy Retry] read "+e.GetType().Name);SafetyAlert("无法读取本地重连记录，请手动配对");}
        }
        internal void CancelAuto(){attempts=0;retryAt=0;steamRetry=false;}
        // A link reset preserves a staged lane and its writer. Only durable
        // records are advertised, including while the journal is being retried.
        private bool SceneMutation140 {get{return committing!=null && !committing.ReconnectWrite140;}}
        private string ConnectionDelay140 {get{
            if(enrollPath!=null)return "正在载入增员存档，完成后自动重连";
            if(damaged)return "本地世界恢复中断，请重新读取安全档";
            if(restoring)return "正在恢复存档分支，请等待恢复完成";
            if(InChange || retiring>=0)return "正在切换星球归属，完成后自动重连";
            if(SceneMutation140)return "正在还原交割实体，完成后自动重连";
            if(Codec.FourStaged && !Codec.PreviewOnly121)return "正在导入星球，完成后自动重连";
            return null;
        }}
        internal bool DeferConnection {get{return ConnectionDelay140!=null;}}
        internal void Later(){
            if(manualOffline || ClosingRoom){CancelAuto();return;}
            attempts=Math.Min(8,attempts+1);
            retryAt=Time.realtimeSinceStartup+attempts;
            Show(ConnectionDelay140 ??
                "等待连接，"+attempts+" 秒后继续重连，离开房间可停止");
        }
        internal void ConnectLast(SteamLobby ui){
            if(DeferConnection)
                throw new IOException(LocaleGT.T(ConnectionDelay140));
            if(!File.Exists(LastPath))throw new InvalidDataException("尚无重连记录，请先建房或接受邀请");
            var v=File.ReadAllLines(LastPath);
            if(v.Length<3 || !v[0].StartsWith(RouteIdentity389+"|"+me+"|",StringComparison.Ordinal))throw new InvalidDataException("存档或席位已变化，请重新建房邀请");
            autoPaired=true;
            if(PeerMode && !LeaveForInvite())throw new IOException("请等待本地保存完成再返回原房间");
            retryAt=0;
            if(v[1]=="Steam" && v.Length==4){
                ulong user,roomId;
                if(!ulong.TryParse(v[2],out user) || !ulong.TryParse(v[3],out roomId) || user==0 || roomId==0)
                    throw new InvalidDataException("无法读取本地重连记录，请手动配对");
                if(attempts>0 && AutoFriends(ui))return;
                steamRetry=true;
                try{ui.ResumeSteam(me==0,user,roomId);}
                catch{steamRetry=false;throw;}
                return;
            }
            if(v[1]!="TCP")throw new InvalidDataException("无法识别连接方式");
            if(me==0){
                var codes=v.Skip(2).ToArray();
                // Power loss after the committed enrollment row but before SaveLink.
                if(v[0]==LinkScope && codes.Length>=1 && Mark.RosterBase389>=2 && codes.Length+1>=Mark.RosterBase389){
                    while(codes.Length<Size-1){
                        int seat=codes.Length+1;
                        var row=Row390(seat);
                        if(row==null || row[8]!="committed" || row[5]!=Mark.FourKeys.Substring(32*seat,32) ||
                            int.Parse(row[2])!=Mark.FourHomes[seat] || !ValidSeatCode(row[9]) || SeatNumber(row[9])!=seat+1)break;
                        codes=codes.Concat(new[]{row[9]}).ToArray();
                    }
                }
                if(codes.Length!=Size-1 || codes.Where((c,i)=>!ValidSeatCode(c) || SeatNumber(c)-2!=i).Any())
                    throw new InvalidDataException("席位记录不完整，请新建房间");
                try{reuseCodes=codes;BeginFour(true);}finally{reuseCodes=null;}
            }else{
                if(v.Length!=4 || !ValidSeatCode(v[3]) || SeatNumber(v[3])!=me+1)
                    throw new InvalidDataException("请重新输入 TCP 地址和席位码");
                JoinFour(v[2],v[3],null);
                coldTcp=Size>=3 && !Observing;
            }
            Show(me==0?"已按原席位码恢复房间":"正在核对原房间和存档");
        }
        private string RouteIdentity389 {get{
            int n=Mark.RosterBase389;
            return n>=2 && n<=Size?room.ToString("N")+"|"+(Mark.OriginalMask130==0?packs:Mark.OriginalMask130)+"|"+string.Join(",",Mark.FourHomes.Take(n).Select(x=>x.ToString()).ToArray()):Identity;
        }}
        internal string PairScope {get{return room==Guid.Empty?null:RouteIdentity389;}}
        internal ulong LastOwner {get{
            try{
                string path=LastPath+".host";
                if(PlainPath(path)){var v=File.ReadAllLines(path);ulong id;
                    if(v.Length==2 && v[0]==RouteIdentity389 && ulong.TryParse(v[1],out id))return id;}
            }catch(IOException){}
            return 0;
        }}
        private bool linkWriteWarned113;
        internal void SaveLink(bool confirmedJoin=false){
            // A new seat has already received the host's authenticated enrollment
            // reply. Persist that route even if the first regular heartbeat is pending.
            if(linkSaved || instance==Guid.Empty || !FourActive || Frozen || (me!=0 && !confirmedJoin && !Online(0)))return;
            var ui=SteamLobby.Instance;
            try{
                string[] data;
                if(ui!=null && ui.HasLobby)data=ui.SteamRecord();
                else if(me==0 && FourCodes!=null)data=new[]{"TCP"}.Concat(FourCodes.Take(Size-1)).ToArray();
                else if(me!=0 && joiningCode!=null)data=new[]{"TCP",joiningAddress,AssignedCode(me,joiningCode)};
                else return;
                Atomic(LastPath,new[]{LinkScope}.Concat(data).ToArray());
                if(me!=0 && data[0]=="Steam" && ui.CurrentHost!=0)
                    Atomic(LastPath+".host",new[]{RouteIdentity389,ui.CurrentHost.ToString()});
                if(!manualOffline && File.Exists(PreferencePath) && File.ReadAllText(PreferencePath).Trim()=="offline")Atomic(PreferencePath,"auto");
                SetOffline(false);
                autoPaired=linkSaved=true;linkWriteWarned113=false;CancelAuto();
            }catch(Exception ex){
                DelayAux(0,"SaveLink",ex);
                if(!linkWriteWarned113){linkWriteWarned113=true;Show(LocaleGT.T("重连记录尚未写入，将自动重试"));}
            }
        }
        private byte[] Response(Task<byte[]> result){
            try{return result.GetAwaiter().GetResult();}
            catch(Exception e){
                var reason=e.GetBaseException();
                if((linkSaved || attempts>0) && !(reason is InvalidDataException) &&
                   (reason is IOException || reason is System.Net.Sockets.SocketException || reason is TimeoutException || result.IsCanceled))Later();
                throw;
            }
        }
    }
 }
 public sealed partial class SteamLobby {
    // While the mesh is live, only act on a fresh lobby-data response for the
    // paired owner's advertised room. Keep playing through stale presence.
    private Callback<LobbyDataUpdate_t> hostRoomUpdate;
    private ulong watchRoom;
    private float watchNext,watchUntil;
    private bool watchReady;
    private void HostRoomData(LobbyDataUpdate_t msg){
        ReclaimData(msg);
        if(watchRoom==0 || msg.m_ulSteamIDLobby!=watchRoom || msg.m_ulSteamIDMember!=watchRoom)return;
        watchReady=msg.m_bSuccess!=0;
    }
    private bool ReturnCandidate(CSteamID friend,string scope,ulong cached,out ulong candidate){
        if(Match(SteamFriends.GetFriendRichPresence(friend,DiscoveryKey),scope,friend.m_SteamID,out candidate))return true;
        candidate=cached;
        return meshRoom==CSteamID.Nil && cached!=0 && new CSteamID(cached).IsValid() && new CSteamID(cached).IsLobby();
    }
    internal bool ReturnToHost(float now,ulong host,string scope,ulong cached=0){
        if(host==0 || scope==null || !FreeToReconnect || !started || NativeMod.ClosingRoom || NativeMod.OfflineChosen)return false;
        if(!watchReady && now<watchNext)return false;
        try{
            var friend=new CSteamID(host);
            ulong candidate;
            if(watchReady && now<=watchUntil && ReturnCandidate(friend,scope,cached,out candidate)
                && candidate==watchRoom){
                var room=new CSteamID(candidate);
                string stamp=Tag(scope,host,candidate);
                if(SteamMatchmaking.GetLobbyData(room,DiscoveryKey)==stamp && room!=meshRoom){
                    if(candidate==cached && !string.IsNullOrEmpty(SteamMatchmaking.GetLobbyData(room,KeepKey))){
                        watchRoom=0;watchReady=false;watchNext=now+8;
                        return StartColdLobby(room,host,scope);
                    }
                    watchRoom=0;watchReady=false;watchNext=now+12;
                    bool open=expanded;
                    expectedOwner=host;expectedTag=stamp;previousRoom=candidate;
                    Join(room,true);expanded=open;
                    if(!working){ForgetDiscovery();NativeMod.RetrySteamFailure();}
                    return true;
                }
            }
            watchReady=false;watchRoom=0;watchNext=now+3;
            SteamFriends.RequestFriendRichPresence(friend);
            if(ReturnCandidate(friend,scope,cached,out candidate)
                && new CSteamID(candidate)!=meshRoom && SteamMatchmaking.RequestLobbyData(new CSteamID(candidate))){
                watchRoom=candidate;watchUntil=now+6;
            }
        }catch(Exception e){watchNext=now+8;watchReady=false;TraceNet("mesh discovery "+e.GetType().Name);}
        return false;
    }
    private const string DiscoveryKey="gt_rejoin1";
    private string announcement,expectedTag,searchScope;
    private ulong expectedOwner,previousRoom;
    private float nextPublish,nextSearch,searchDeadline;
    private static string Tag(string scope,ulong host,ulong id){
        using(var sha=System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes("gt352|"+scope+"|"+host+"|"+id)),0,16).Replace("-","");
    }
    private static bool Match(string value,string scope,ulong host,out ulong id){
        id=0;if(string.IsNullOrEmpty(value) || value.Length>54)return false;
        var fields=value.Split('.');
        return fields.Length==2 && ulong.TryParse(fields[0],out id) && id!=0 && fields[1]==Tag(scope,host,id);
    }
    private void ForgetDiscovery(){
        if(announcement!=null)try{SteamFriends.SetRichPresence(DiscoveryKey,"");}catch(Exception){}
        announcement=expectedTag=searchScope=null;expectedOwner=previousRoom=0;nextPublish=0;
    }
    private void DiscoveryTick(){
        float now=Time.realtimeSinceStartup;
        if(IsHost && directScope==0 && steamFour && NativeMod.FourActive && now>=nextPublish){
            nextPublish=now+5;
            try{
                string scope=NativeMod.DiscoveryScope;
                if(scope==null)return;
                var tag=Tag(scope,local.m_SteamID,LobbyId);
                string msg=LobbyId+"."+tag;
                if(announcement==msg)return;
                if(!SteamMatchmaking.SetLobbyData(lobby,DiscoveryKey,tag) || !OpenByNumber() ||
                   !SteamFriends.SetRichPresence(DiscoveryKey,msg)){TraceNet("discovery publication pending");
                    if(announcement==null)SetStatus("正在重试发布房间，也可直接邀请好友");return;}
                announcement=msg;TraceNet("discovery published");
                SetStatus("房间已就绪，同局队友读档后会自动连接");
            }catch(Exception e){TraceNet("discovery publish "+e.GetType().Name);}
        }
        if(searchScope==null || !working || now<nextSearch)return;
        nextSearch=now+1;
        if(searchScope!=NativeMod.DiscoveryScope){ResetRoom("存档或席位已变化，请重新建房邀请",true);return;}
        ulong found=0,who=0;
        try{
            const EFriendFlags filter=EFriendFlags.k_EFriendFlagImmediate;
            int count=SteamFriends.GetFriendCount(filter);
            for(int i=0;i<count;i++){
                var friend=SteamFriends.GetFriendByIndex(i,filter);
                if(expectedOwner!=0 && friend.m_SteamID!=expectedOwner)continue;
                ulong candidate;
                if(!Match(SteamFriends.GetFriendRichPresence(friend,DiscoveryKey),searchScope,friend.m_SteamID,out candidate))continue;
                if(found!=0){TraceNet("ambiguous discovery");ResetRoom("多个好友正在主持同一存档，请接受指定房主的邀请",true);return;}
                found=candidate;who=friend.m_SteamID;
            }
        }catch(Exception e){TraceNet("discovery read "+e.GetType().Name);}
        if(found==0 && now<searchDeadline)return;
        if(found==0){
            working=false;
            if(NativeMod.TryColdSteamPeers(this)){
                ForgetDiscovery();operationDeadline=0;
                SetStatus("房主暂时离线，正在自动连接同档好友");return;
            }
        }
        if(found==0){found=previousRoom;TraceNet("discovery cache miss, checking last room");}
        else{expectedOwner=who;expectedTag=Tag(searchScope,who,found);TraceNet("discovery matched "+Token(found));}
        searchScope=null;working=false;
        Join(new CSteamID(found),showPanel:false);
        if(!working){ForgetDiscovery();NativeMod.RetrySteamFailure();}
    }
    private bool CheckDiscovery(){
        if(previousRoom==0)return true;
        bool ok=steamFour && (expectedOwner==0 || owner.m_SteamID==expectedOwner);
        string tag=SteamMatchmaking.GetLobbyData(lobby,DiscoveryKey);
        ok=ok && (expectedTag==null ? (string.IsNullOrEmpty(tag) || tag==Tag(NativeMod.DiscoveryScope,owner.m_SteamID,LobbyId)) : tag==expectedTag);
        if(ok){TraceNet("discovery verified");ForgetDiscovery();}
        return ok;
    }
    internal ulong CurrentHost {get{return owner.m_SteamID;}}
    internal void PlayOffline(){
        NativeMod.ChooseOffline();
        if(working || HasLobby)ResetRoom("已离开房间",SteamReady());else CloseFour();
        if(NativeMod.PeerMode)NativeMod.EndFour();
        SetStatus("离线游玩中，点击一键重连恢复自动连接");
    }
    internal bool FreeToReconnect {get{return !HasLobby && !working;}}
    internal string[] SteamRecord(){return new[]{"Steam",local.m_SteamID.ToString(),LobbyId.ToString()};}
    internal void ResumeSteam(bool host,ulong player,ulong room){
        if(!SteamReady() || !FreeToReconnect)throw new IOException("等待 Steam 恢复在线");
        if(ActiveSteamUser()!=player)throw new InvalidDataException("请切回原 Steam 账号");
        if(host){if(!StartReclaim(player,room)){createFour=true;Create();if(!working)createFour=false;}}
        else if(NativeMod.DiscoveryScope!=null && room!=0){
            if(!started)Initialize();
            expectedOwner=NativeMod.DiscoveryOwner;previousRoom=room;
            searchScope=NativeMod.DiscoveryScope;nextSearch=0;working=true;
            searchDeadline=Time.realtimeSinceStartup+6;operationDeadline=searchDeadline+10;
            SetStatus("正在查找此存档的房主当前房间");
            TraceNet("discovery started");
            if(expectedOwner!=0)try{SteamFriends.RequestFriendRichPresence(new CSteamID(expectedOwner));}catch(Exception){}
        }else Join(new CSteamID(room),showPanel:false);
        if(!working)throw new IOException("Steam 未受理本次重连");
    }
 }
}
