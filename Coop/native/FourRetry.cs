using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Steamworks;
namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private static string joiningAddress,joiningCode;
    private static string[] reuseCodes;
    internal static bool FourRetrying {get{return four!=null && four.retryAt>0;}}
    internal static string RetryCaption {get{return FourRetrying?"重连 "+Math.Max(0,(int)Math.Ceiling(four.retryAt-Time.realtimeSinceStartup))+" 秒  ·  离开房间": "一键重连";}}
    internal static void StopFourRetry(){if(four!=null)four.CancelAuto();}
    internal static void RetryFour(SteamLobby ui){
        if(four==null)return;
        if(FourActive && !PeerMode)return;
        if(PeerMode && !four.SafeSwitch)throw new IOException("请等待本地保存完成再返回原房间");
        if(FourRetrying){four.CancelAuto();fourIssue="已停止自动重连";return;}
        four.CancelAuto();
        four.ConnectLast(ui);
    }
    internal static void CheckFourRetry(SteamLobby ui){
        if(four==null || FourActive || !FourRetrying || Time.realtimeSinceStartup<four.retryAt || !ui.FreeToReconnect)return;
        try{four.ConnectLast(ui);}
        catch(InvalidDataException e){fourIssue=e.Message;four.CancelAuto();SafetyAlert(fourIssue);}
        catch(Exception e){fourIssue=e.Message;four.Later();}
    }
    internal static void RetrySteamFailure(){
        if(four!=null && four.steamRetry){four.steamRetry=false;four.Later();}
    }
    internal static void LostSteam(){
        if(FourActive && four!=null && four.linkSaved)four.Later();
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
        internal void CancelAuto(){attempts=0;retryAt=0;steamRetry=false;}
        internal void Later(){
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
            if(!File.Exists(LastPath))throw new IOException("尚无重连记录，请先建房或接受邀请");
            var v=File.ReadAllLines(LastPath);
            if(v.Length<3 || !v[0].StartsWith(Identity+"|"+me+"|",StringComparison.Ordinal))throw new InvalidDataException("存档或席位已变化，请重新建房邀请");
            if(PeerMode && !LeaveForInvite())throw new IOException("请等待本地保存完成再返回原房间");
            retryAt=0;
            if(v[1]=="Steam" && v.Length==4){
                steamRetry=true;
                try{ui.ResumeSteam(me==0,ulong.Parse(v[2]),ulong.Parse(v[3]));}
                catch{steamRetry=false;throw;}
                return;
            }
            if(v[1]!="TCP")throw new IOException("无法识别连接方式");
            if(me==0){
                var codes=v.Skip(2).ToArray();
                if(codes.Length!=Size-1 || codes.Where((c,i)=>c.Length<45 || c[0]-'2'!=i).Any())
                    throw new IOException("席位记录不完整，请新建房间");
                try{reuseCodes=codes;BeginFour(true);}finally{reuseCodes=null;}
            }else{
                if(v.Length!=4)throw new IOException("请重新输入 TCP 地址和席位码");
                JoinFour(v[2],v[3],null);
            }
            Show(me==0?"已按原席位码恢复房间":"正在核对原房间和存档");
        }
        private void SaveLink(){
            if(linkSaved || instance==Guid.Empty || !FourActive || Frozen || (me!=0 && !Online(0)))return;
            var ui=SteamLobby.Instance;
            try{
                string[] data;
                if(ui!=null && ui.HasLobby)data=ui.SteamRecord();
                else if(me==0 && FourCodes!=null)data=new[]{"TCP"}.Concat(FourCodes).ToArray();
                else if(me!=0 && joiningCode!=null)data=new[]{"TCP",joiningAddress,AssignedCode(me,joiningCode)};
                else return;
                Atomic(LastPath,new[]{LinkScope}.Concat(data).ToArray());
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
    internal bool FreeToReconnect {get{return !HasLobby && !working;}}
    internal string[] SteamRecord(){return new[]{"Steam",local.m_SteamID.ToString(),LobbyId.ToString()};}
    internal void ResumeSteam(bool host,ulong player,ulong room){
        if(!SteamReady() || !FreeToReconnect)throw new IOException("等待 Steam 恢复在线");
        if(ActiveSteamUser()!=player)throw new InvalidDataException("请切回原 Steam 账号");
        if(host){createFour=true;Create();if(!working)createFour=false;}
        else Join(new CSteamID(room));
        if(!working)throw new IOException("Steam 未受理本次重连");
    }
 }
}
