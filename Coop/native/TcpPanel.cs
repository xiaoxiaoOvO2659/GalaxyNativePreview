using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static TcpConfig openingConfig;
        private sealed partial class PairRoom
        {
            internal TcpConfig Connection;
            internal bool Listening {get{return binding.Host && UsesTcp && peerInstance==Guid.Empty;}}
        }

        internal static TcpConfig Invitation {
            get {
                if(openingTcp && Opening!=null && !Opening.HasGuest)return openingConfig;
                return pair!=null && pair.Listening?pair.Connection:null;
            }
        }

        // Keep the existing 32 random bytes and challenge/response. The displayed
        // code is their URL-safe representation, not a small numeric password.
        internal static string RoomCode(TcpConfig c){
            return c.Key.TrimEnd('=').Replace('+','-').Replace('/','_');
        }
        private static string TcpPath(Guid local){
            return Path.Combine(FreightRoot,"Reconnect",local.ToString("N")+".tcp");
        }
        private static string TcpLabel(PairBinding b){
            return "GT"+PairProtocol.Version+"-"+PairProtocol.Profile.ToString("X16")+"-"+
                (b==null?"open":b.Binding.ToString("N"));
        }
        private static void SaveTcp(PairBinding b,TcpConfig c){
            var path=TcpPath(b.Local);
            string record=string.Join("|",new[]{b.Binding.ToString("N"),b.Host?"H":"G",c.Address.ToString(),c.Key});
            if(File.Exists(path) && File.ReadAllText(path)==record)return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(tmp,record);
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        private static TcpConfig LoadTcp(PairBinding b){
            string path=TcpPath(b.Local);
            if(!File.Exists(path)){
                if(File.Exists(configPath))return ReadConfig(b.Host?"host":"guest");
                throw new IOException("请在其他连接方式中选择 TCP 开房或加入");
            }
            var f=File.ReadAllText(path).Split('|');
            if(f.Length!=4 || f[0]!=b.Binding.ToString("N") || f[1]!=(b.Host?"H":"G") ||
                Convert.FromBase64String(f[3]).Length!=32)
                throw new IOException("TCP 记录与本局不符，请重新开房或加入");
            return new TcpConfig{Address=Wire.Address(f[2]),Key=f[3]};
        }
        internal static IPAddress PrivateAddress(string address){
            IPAddress ip;
            if(!IPAddress.TryParse(address,out ip) || ip.AddressFamily!=AddressFamily.InterNetwork ||
                ip.ToString()!=address || address.StartsWith("127.") && !ip.Equals(IPAddress.Loopback))
                throw new InvalidDataException("请填写完整的房主 IPv4 地址，例如 192.168.1.10");
            try{return Wire.Address(address);}
            catch(InvalidDataException){throw new InvalidDataException("仅支持局域网或虚拟局域网的私有 IPv4 地址");}
        }
        internal static TcpConfig GuestConfig(string address,string code){
            var ip=PrivateAddress(address.Trim());
            code=code.Trim();
            if(code.Length==43){
                try{
                    var key=code.Replace('-','+').Replace('_','/')+"=";
                    var c=new TcpConfig{Address=ip,Key=key};
                    if(Convert.FromBase64String(key).Length==32 && RoomCode(c)==code)return c;
                }catch(FormatException){}
            }
            throw new InvalidDataException("房间码格式不正确，请粘贴房主复制的完整邀请");
        }
        private static void StartTcpOpening(TcpConfig config){
            var server=new RoomServer(config.Address,config.Key,PairProtocol.MaxPacket);
            try{
                host=new HostWorld(null,server);openingConfig=config;openingTcp=true;
                StartOpeningRoom();
                Show("TCP 开局房间已打开，等待好友加入");
            }catch{server.Dispose();host=null;openingConfig=null;openingTcp=false;throw;}
        }
        // A saved game fixes the two roles. Never use a UI role to rebind a save.
        internal static bool SavedTcpHost(){return PairBinding.Load().Host;}
        internal static bool CanOpenTcpMenu {
            get{return (Game.Instance==null || HasSoloSelection) && !PairConfigured && guest==null && host==null &&
                openingGuest==null && !ClosingRoom && localStart==null;}
        }
        private static PairBinding TcpContext(bool saved,bool asHost){
            RequireSetup();
            if(ClosingRoom || pair!=null || HasRetry || HasOpeningGuest || HasOpeningTcp ||
                (saved?!CanReconnect:!CanOpenTcpMenu))
                throw new InvalidOperationException("连接状态已变化，请返回房间页重试");
            if(!saved)return null;
            var b=PairBinding.Load();
            if(b.Host!=asHost)throw new InvalidOperationException("当前存档的房主与好友身份不可对调");
            return b;
        }
        internal static string TcpTarget(bool saved,bool asHost){return TcpLabel(TcpContext(saved,asHost));}
        internal static void HostTcp(bool saved,string address){
            var b=TcpContext(saved,true);
            var c=new TcpConfig{Address=PrivateAddress(address.Trim()),Key=Convert.ToBase64String(Wire.Nonce())};
            try{
                if(b==null)StartTcpOpening(c);else ConnectPairTcp(b,c);
            }catch(SocketException){throw new IOException("开房失败，请检查本机 IP 和 TCP 39762 端口占用");}
        }
        internal static void JoinVerifiedTcp(bool saved,TcpConfig c,string target,string response){
            var b=TcpContext(saved,false);
            if(target!=TcpLabel(b) || target!=response)
                throw new InvalidDataException("房间与本局不匹配，请核对版本、开局方式和双方存档");
            if(b!=null){ConnectPairTcp(b,c);return;}
            openingConfig=c;
            openingGuest=new OpeningGuest(bytes=>Task.Run(()=>Wire.Exchange(c.Address,Session.Port,c.Key,bytes)),null);
            Show("房间已验证，正在加入共同开局");
        }
        internal static Task<string> ProbeTcp(TcpConfig c){
            return Task.Run(()=>System.Text.Encoding.ASCII.GetString(
                Wire.Exchange(c.Address,Session.Port,c.Key,RoomServer.JoinProbe,6000)));
        }
    }

    public sealed partial class SteamLobby
    {
        private int tcpForm; // 1 host, 2 guest
        private bool tcpSave,tcpReveal;
        private string tcpIp="",tcpCode="",tcpError="",tcpTarget;
        private int tcpIndex;
        private Task<string[]> tcpAddresses;
        private Task<string> tcpProbe;
        private NativeMod.TcpConfig tcpAttempt;
        private static string[] LocalAddresses(){
            var list=new List<string>();
            try{
                foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
                    if(nic.OperationalStatus!=OperationalStatus.Up)continue;
                    foreach(var a in nic.GetIPProperties().UnicastAddresses){
                        if(a.Address.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(a.Address))continue;
                        string s=a.Address.ToString();
                        try{Wire.Address(s);}catch(InvalidDataException){continue;}
                        if(!list.Contains(s)){
                            if(nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)list.Insert(0,s);
                            else list.Add(s);
                        }
                    }
                }
            }catch(Exception){/* Manual IP entry remains available. */}
            list.Add("127.0.0.1");
            return list.ToArray();
        }
        private void ClearTcp(){
            tcpForm=0;tcpReveal=false;tcpCode=tcpIp=tcpError="";tcpProbe=null;
            tcpAttempt=null;tcpAddresses=null;tcpTarget=null;tcpIndex=0;
        }
        private void TcpPage(int mode,bool saved){
            ClearTcp();
            tcpForm=mode;tcpSave=saved;
            if(mode==1)tcpAddresses=Task.Run(()=>LocalAddresses());
        }
        private void FillInvitation(string text){
            var parts=text.Trim().Split(new[]{'#',' ','\t','\n','\r'},StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length==2){tcpIp=parts[0];tcpCode=parts[1];tcpError="";}
            else if(parts.Length==1 && parts[0].Length==43){tcpCode=parts[0];tcpError="";}
            else tcpError="请复制房主发来的 IP 和房间码";
        }
        private void SubmitTcp(){
            if(tcpProbe!=null || HasLobby || working)return;
            tcpError="";
            try{
                if(tcpForm==1){
                    NativeMod.HostTcp(tcpSave,tcpIp);
                    ClearTcp();return;
                }
                if(tcpForm!=2)return;
                tcpTarget=NativeMod.TcpTarget(tcpSave,false);
                tcpAttempt=NativeMod.GuestConfig(tcpIp,tcpCode);
                tcpProbe=NativeMod.ProbeTcp(tcpAttempt);
                tcpProbe.ContinueWith(t=>{t.Exception.Handle(e=>true);},TaskContinuationOptions.OnlyOnFaulted);
            }catch(Exception e){tcpError=e.GetBaseException().Message;}
        }
        private void PollTcp(){
            if(tcpForm==0)return;
            if(HasLobby || working || NativeMod.ClosingRoom || NativeMod.HasRetry || NativeMod.TcpPaired ||
                NativeMod.HasOpeningGuest || NativeMod.HasOpeningTcp || (tcpSave?!NativeMod.CanReconnect:!NativeMod.CanOpenTcpMenu)){
                ClearTcp();return;
            }
            if(tcpAddresses!=null && tcpAddresses.IsCompleted && tcpIp=="" && !typing){
                var ips=tcpAddresses.Result;
                tcpIp=ips.Length>1?ips[0]:"";
            }
            if(tcpProbe==null || !tcpProbe.IsCompleted)return;
            var probe=tcpProbe;tcpProbe=null;
            if(probe.IsFaulted || probe.IsCanceled){
                var e=probe.IsFaulted?probe.Exception.GetBaseException():null;
                tcpError=e is EndOfStreamException || e is InvalidDataException?
                    "房间码不匹配或房间已关闭，请重新复制邀请":"连接失败，请检查房主 IP、网络和 TCP 39762 端口";
                return;
            }
            try{
                NativeMod.JoinVerifiedTcp(tcpSave,tcpAttempt,tcpTarget,probe.Result);
                ClearTcp();otherWays=false;
            }catch(Exception e){tcpError=e.GetBaseException().Message;}
        }
        private void TcpFeedback(string hint){
            Text(new Rect(20,448,502,47),tcpError.Length==0?hint:tcpError,tcpError.Length==0?muted:amber,14);
        }
        private void TcpClipboard(string value){
            try{GUIUtility.systemCopyBuffer=value;tcpError="已复制，请私发给好友";}
            catch(Exception){tcpError="无法访问剪贴板，请手动复制";}
        }
        private static string InvitationText(NativeMod.TcpConfig c){
            return c.Address+"#"+NativeMod.RoomCode(c);
        }
        private void DrawInvite(NativeMod.TcpConfig c){
            bool fresh=NativeMod.HasOpeningTcp;
            Text(new Rect(19,225,329,38),"TCP 房间已开启  ·  等待好友",mint,17,TextAnchor.MiddleLeft,true);
            if(KeyButton(new Rect(397,227,129,34),"关闭房间")){
                if(fresh)NativeMod.ToggleOpeningTcp();else NativeMod.ConnectionAction();
                ClearTcp();return;
            }
            Block(new Rect(16,277,510,113),tile);
            Caption(new Rect(30,284,92,32),"房主 IP",3);
            Caption(new Rect(123,282,244,35),c.Address.ToString(),0,18);
            if(Hit(new Rect(373,285,139,31),"复制 IP",ink,light,14))TcpClipboard(c.Address.ToString());
            Caption(new Rect(30,321,94,29),"房间码",3);
            if(Hit(new Rect(373,322,139,29),tcpReveal?"隐藏房间码":"显示房间码",ink,light,14))tcpReveal=!tcpReveal;
            Caption(new Rect(30,352,482,32),tcpReveal?NativeMod.RoomCode(c):"••••  ••••  ••••  ••••",0,15);
            if(KeyButton(new Rect(16,403,320,36),"复制邀请  ·  IP 和房间码",true,true))TcpClipboard(InvitationText(c));
            if(KeyButton(new Rect(346,403,180,36),"仅复制房间码"))TcpClipboard(NativeMod.RoomCode(c));
            TcpFeedback("好友选择「TCP 加入」后粘贴邀请。房间码请勿公开。");
        }
        private void DrawTcpForm(){
            bool create=tcpForm==1,busy=tcpProbe!=null;
            Text(new Rect(19,224,354,40),(create?"TCP 开房":"TCP 加入")+(tcpSave?"   /   继续本局":"   /   共同开局"),mint,17,TextAnchor.MiddleLeft,true);
            if(KeyButton(new Rect(406,226,120,34),busy?"取消连接":"返回")){
                LeaveField();ClearTcp();return;
            }
            Caption(new Rect(20,270,320,30),create?"选择好友能访问的本机 IPv4":"房主 IP",3);
            bool old=GUI.enabled;GUI.enabled=old && !busy;
            GUI.SetNextControlName("GTtcpAddress");
            string input=GUI.TextField(new Rect(16,302,359,38),tcpIp,96,field);
            if(input!=tcpIp){
                tcpError="";
                if(!create && input.Contains("#"))FillInvitation(input);else tcpIp=input;
            }
            if(create){
                bool ready=tcpAddresses!=null && tcpAddresses.Status==TaskStatus.RanToCompletion;
                if(KeyButton(new Rect(385,302,141,38),ready?"切换网卡":"识别中",ready)){
                    var ips=tcpAddresses.Result;
                    tcpIndex=(tcpIndex+1)%ips.Length;tcpIp=ips[tcpIndex];tcpError="";LeaveField();
                }
                Caption(new Rect(20,348,502,53),tcpIp=="127.0.0.1"?"此地址只限本机测试，跨电脑请改用实际网卡地址。":
                    "同一局域网使用本机内网地址。异地联机请填虚拟局域网地址。",tcpIp=="127.0.0.1"?2:3);
            }else{
                if(KeyButton(new Rect(385,302,141,38),"粘贴邀请",!busy)){
                    LeaveField();
                    try{FillInvitation(GUIUtility.systemCopyBuffer??"");}
                    catch(Exception){tcpError="无法读取剪贴板，请手动输入";}
                }
                Caption(new Rect(20,345,165,32),"房间码",3);
                if(Hit(new Rect(405,345,121,30),tcpReveal?"隐藏":"显示",tile,light,14))tcpReveal=!tcpReveal;
                string code;
                if(tcpReveal){
                    GUI.SetNextControlName("GTtcpKey");
                    code=GUI.TextField(new Rect(16,379,510,34),tcpCode,96,field);
                }else code=HiddenCode(new Rect(16,379,510,34),"GTtcpKey",tcpCode,96);
                if(code!=tcpCode){
                    tcpError="";
                    if(code.Contains("#"))FillInvitation(code);else tcpCode=code;
                }
            }
            GUI.enabled=old;
            var focus=GUI.GetNameOfFocusedControl();
            EditMode(!busy && (focus=="GTtcpAddress" || focus=="GTtcpKey"));
            if(KeyButton(new Rect(16,create?403:419,510,34),busy?"正在验证房间…":create?"开房并生成房间码":"加入房间",!busy,true)){
                LeaveField();SubmitTcp();
            }
            TcpFeedback(create?"仅监听选中的地址  ·  TCP 39762":"粘贴整条邀请可自动填写两项。配对成功后支持一键重连。");
        }
    }
}
