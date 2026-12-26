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
    internal static void ChooseOffline(){
        if(four==null)return;
        four.CancelAuto();four.SetOffline(true);
    }
    internal static void StopFourRetry(){if(four!=null)four.CancelAuto();}
    internal static void RetryFour(SteamLobby ui){
        if(four==null)return;
        if(FourActive && !PeerMode)return;
        if(PeerMode && !four.SafeSwitch)throw new IOException("请等待本地保存完成再返回原房间");
        four.SetOffline(false);
        four.CancelAuto();
        try{four.ConnectLast(ui);}
        catch(InvalidDataException){throw;}
        catch(IOException){four.Later();throw;}
    }
    internal static void CheckFourRetry(SteamLobby ui){
        if(SetupIssue!=null || four==null || FourActive || !FourRetrying || Time.realtimeSinceStartup<four.retryAt || !ui.FreeToReconnect)return;
        try{four.ConnectLast(ui);}
        catch(InvalidDataException e){fourIssue=e.Message;four.CancelAuto();SafetyAlert(fourIssue);}
        catch(Exception e){fourIssue=e.Message;four.Later();}
    }
    internal static void RetrySteamFailure(){
        if(four!=null && four.steamRetry){four.steamRetry=false;four.Later();}
    }
    internal static void LostSteam(){
        if(four!=null && (four.steamRetry || (FourActive && four.linkSaved)))four.Later();
    }
    private sealed partial class FourSession {
        internal bool linkSaved,steamRetry;
        private float retryPrimaryAt;
        private int primaryFailures;
        private bool SoftLoss(Exception error){
            if(me==0 || ClosingRoom || damaged || change!=null || Frozen || recovering || waitingMatch ||
                error is InvalidDataException || !(error is IOException || error is System.Net.Sockets.SocketException ||
                error is TimeoutException || error is OperationCanceledException))return false;
            primaryFailures=Math.Min(10,primaryFailures+1);
            retryPrimaryAt=Time.realtimeSinceStartup+2*primaryFailures;
            if(sequence>1 || Online(0))priorPrimary=instance;
            confirmed[0]=false;links[0].Contact=-100;
            Show("等待房主响应，"+(2*primaryFailures)+" 秒后继续重连。离开房间可停止");
            return true;
        }
        private bool ResumePrimary(){
            if(retryPrimaryAt==0)return false;
            if(Time.realtimeSinceStartup<retryPrimaryAt || committing!=null || Applying || activeSave!=null)return true;
            if(joiningCode==null && (SteamLobby.Instance==null || !SteamLobby.Instance.Connected))return true;
            bool saved=linkSaved;
            Connect();linkSaved=saved;
            return false;
        }
        internal float retryAt;
        private int attempts;
        private string LastPath {get{return Path.Combine(FreightRoot,"Reconnect","four-"+LocalId+".txt");}}
        private string LinkScope {get{return Identity+"|"+me+"|"+Branch+"|"+Epoch.ToString("N");}}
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
            if(ClosingRoom || FourActive || enrollPath!=null || damaged || restoring || committing!=null || Codec.FourStaged)return;
            try{
                manualOffline=File.Exists(PreferencePath) && File.ReadAllText(PreferencePath).Trim()=="offline";
                if(manualOffline){Show("离线游玩中，点击一键重连恢复自动连接");return;}
                if(!File.Exists(LastPath))return;
                var record=File.ReadAllLines(LastPath);
                if(record.Length<3 || !record[0].StartsWith(Identity+"|"+me+"|",StringComparison.Ordinal) ||
                   (record[1]!="Steam" && record[1]!="TCP")){
                    SafetyAlert("存档或席位已变化，请重新建房邀请");return;
                }
                retryAt=Time.realtimeSinceStartup+3f;
                Debug.Log("[Galaxy Retry] auto load P"+(me+1)+" "+record[1]);
                Show("即将自动连接，可在存档页选择离线游玩");
            }catch(Exception e){Debug.LogWarning("[Galaxy Retry] read "+e.GetType().Name);SafetyAlert("无法读取本地重连记录，请手动配对");}
        }
        internal void CancelAuto(){attempts=0;retryAt=0;steamRetry=false;}
        internal void Later(){
            if(manualOffline){CancelAuto();return;}
            attempts=Math.Min(10,attempts+1);
            if(Frozen || damaged || change!=null || ClosingRoom){
                CancelAuto();Show("重连已停止，请核对最新安全档及房间信息");return;
            }
            retryAt=Time.realtimeSinceStartup+Math.Min(20,2*attempts);
            Show("跨星操作暂停，"+Math.Min(20,2*attempts)+" 秒后继续重连，离开房间可停止");
        }
        internal void ConnectLast(SteamLobby ui){
            if(enrollPath!=null || damaged || restoring || change!=null || committing!=null || Codec.FourStaged || activeSave!=null)
                throw new IOException("请先完成交割或读入正确的存档");
            if(!File.Exists(LastPath))throw new InvalidDataException("尚无重连记录，请先建房或接受邀请");
            var v=File.ReadAllLines(LastPath);
            if(v.Length<3 || !v[0].StartsWith(Identity+"|"+me+"|",StringComparison.Ordinal))throw new InvalidDataException("存档或席位已变化，请重新建房邀请");
            if(PeerMode && !LeaveForInvite())throw new IOException("请等待本地保存完成再返回原房间");
            retryAt=0;
            if(v[1]=="Steam" && v.Length==4){
                ulong user,roomId;
                if(!ulong.TryParse(v[2],out user) || !ulong.TryParse(v[3],out roomId) || user==0 || roomId==0)
                    throw new InvalidDataException("无法读取本地重连记录，请手动配对");
                steamRetry=true;
                try{ui.ResumeSteam(me==0,user,roomId);}
                catch{steamRetry=false;throw;}
                return;
            }
            if(v[1]!="TCP")throw new InvalidDataException("无法识别连接方式");
            if(me==0){
                var codes=v.Skip(2).ToArray();
                if(codes.Length!=Size-1 || codes.Where((c,i)=>c.Length<45 || c[0]-'2'!=i).Any())
                    throw new InvalidDataException("席位记录不完整，请新建房间");
                try{reuseCodes=codes;BeginFour(true);}finally{reuseCodes=null;}
            }else{
                if(v.Length!=4)throw new InvalidDataException("请重新输入 TCP 地址和席位码");
                JoinFour(v[2],v[3],null);
            }
            Show(me==0?"已按原席位码恢复房间":"正在核对原房间和存档");
        }
        internal string PairScope {get{return room==Guid.Empty?null:Identity;}}
        internal ulong LastOwner {get{
            try{
                string path=LastPath+".host";
                if(PlainPath(path)){var v=File.ReadAllLines(path);ulong id;
                    if(v.Length==2 && v[0]==Identity && ulong.TryParse(v[1],out id))return id;}
            }catch(IOException){}
            return 0;
        }}
        private void SaveLink(){
            if(linkSaved || instance==Guid.Empty || !FourActive || Frozen || (me!=0 && !Online(0)))return;
            var ui=SteamLobby.Instance;
            try{
                string[] data;
                if(ui!=null && ui.HasLobby)data=ui.SteamRecord();
                else if(me==0 && FourCodes!=null)data=new[]{"TCP"}.Concat(FourCodes).ToArray();
                else if(me!=0 && joiningCode!=null)data=new[]{"TCP",joiningAddress,AssignedCode(me,joiningCode)};
                else return;
                SetOffline(false);
                Atomic(LastPath,new[]{LinkScope}.Concat(data).ToArray());
                if(me!=0 && data[0]=="Steam" && ui.CurrentHost!=0)
                    Atomic(LastPath+".host",new[]{Identity,ui.CurrentHost.ToString()});
                linkSaved=true;CancelAuto();
            }catch(Exception ex){linkSaved=true;CancelAuto();Show("本机重连记录写入失败，请下次使用新邀请");Debug.LogWarning("[Galaxy Four] reconnect "+ex.Message);}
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
                SetStatus("房间已就绪，好友读档后点「一键重连」即可加入");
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
        if(found==0){found=previousRoom;TraceNet("discovery cache miss, checking last room");}
        else{expectedOwner=who;expectedTag=Tag(searchScope,who,found);TraceNet("discovery matched "+Token(found));}
        searchScope=null;working=false;
        Join(new CSteamID(found));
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
    private void PlayOffline(){
        NativeMod.ChooseOffline();
        if(working || HasLobby)ResetRoom("已离开房间",SteamReady());else CloseFour();
        SetStatus("离线游玩中，点击一键重连恢复自动连接");
    }
    internal bool FreeToReconnect {get{return !HasLobby && !working;}}
    internal string[] SteamRecord(){return new[]{"Steam",local.m_SteamID.ToString(),LobbyId.ToString()};}
    internal void ResumeSteam(bool host,ulong player,ulong room){
        if(!SteamReady() || !FreeToReconnect)throw new IOException("等待 Steam 恢复在线");
        if(ActiveSteamUser()!=player)throw new InvalidDataException("请切回原 Steam 账号");
        if(host){createFour=true;Create();if(!working)createFour=false;}
        else if(NativeMod.DiscoveryScope!=null && room!=0){
            if(!started)Initialize();
            expectedOwner=NativeMod.DiscoveryOwner;previousRoom=room;
            searchScope=NativeMod.DiscoveryScope;nextSearch=0;working=true;
            searchDeadline=Time.realtimeSinceStartup+6;operationDeadline=searchDeadline+10;
            SetStatus("正在查找此存档的房主当前房间");
            TraceNet("discovery started");
            if(expectedOwner!=0)try{SteamFriends.RequestFriendRichPresence(new CSteamID(expectedOwner));}catch(Exception){}
        }else Join(new CSteamID(room));
        if(!working)throw new IOException("Steam 未受理本次重连");
    }
 }
}
