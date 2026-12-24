using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class SteamLobby {
    private Callback<LobbyInvite_t> offers;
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
        else if(NativeMod.FourSave && !HasLobby && !NativeMod.FourActive){expanded=true;fourLink=true;quickChat=showAssignment=fourHistoryPage=showFourStories=false;}
        else SetStatus("收到 Steam 邀请，请先离房后在大厅接受");
    }
    private void SteamEvents(){
        offers=Callback<LobbyInvite_t>.Create(m=>{
            if(m.m_ulGameID!=SteamUtils.GetAppID().m_AppId || NativeMod.ClosingRoom)return;
            Offer(new CSteamID(m.m_ulSteamIDLobby),SteamFriends.GetFriendPersonaName(new CSteamID(m.m_ulSteamIDUser)));
        });
        failures=Callback<SteamNetworkingMessagesSessionFailed_t>.Create(m=>{
            if(!HasLobby)return;
            var user=m.m_info.m_identityRemote.GetSteamID();
            if(user!=peer && Array.IndexOf(fourPeers,user)<0)return;
            TraceNet("session failed user="+Token(user.m_SteamID)+" code="+m.m_info.m_eEndReason+" state="+m.m_info.m_eState);
            if(Checking && user==peer)reason="Steam 会话失败 "+m.m_info.m_eEndReason;
        });
    }
    private void BeginCheck(float now){
        attempt=1;startCheck=now;probeAt=0;probes.Clear();sentCount=replyCount=0;reason=null;
        TraceNet("handshake begin owner="+Token(owner.m_SteamID));
    }
    private void ResetCheck(){
        startCheck=-1;attempt=memberCount=sentCount=replyCount=0;
        nextSample=nextHeld=0;members=state=reason=null;held.Clear();probes.Clear();
    }
    private bool Advance(float now){
        if(!Checking || attempt>3)return false;
        if(now-startCheck<15)return false;
        startCheck=now;probeAt=0;attempt++;
        if(attempt>3){
            probes.Clear();TraceNet("probe timeout sent="+sentCount+" replies="+replyCount);
            SetStatus("连接超时，请重新测试或导出双方诊断");return false;
        }
        TraceNet("retry "+attempt);
        return true;
    }
    private void RestartChannel(){
        try{CloseChannel();}catch(Exception e){TraceNet("close "+e.GetType().Name);}
        if(peer!=CSteamID.Nil)Allow(peer);
    }
    private bool Ack(uint seq,float now){
        float at;
        if(!probes.TryGetValue(seq,out at) || now-at>15 || now<at || at<lastContact && connected)return false;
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
        Band(159,"Steam 连接检查",attempt>3?"连接超时":"第 "+attempt+" / 3 次");
        Text(new Rect(26,202,486,38),"已进入 Steam 房间    ·    成员 "+memberCount+" 人",light,16);
        Text(new Rect(26,243,486,42),peer==CSteamID.Nil?"等待房主出现在成员列表":"已发送 "+sentCount+" 次探测    ·    有效回复 "+replyCount,light,16);
        Text(new Rect(26,286,486,43),reason??(attempt>3?"请双方导出诊断报告，核对同一房间的记录。":"等待房主回应，"+Math.Max(0,(int)Math.Ceiling(15-now+startCheck))+" 秒后"+(attempt<3?"自动重试":"停止测试")),amber,15);
        if(Hit(new Rect(18,338,506,42),"重新测试连接",mint,ink)){
            BeginCheck(now);RestartChannel();SetStatus("正在重新测试 Steam 连接");
        }
    }
 }
}
