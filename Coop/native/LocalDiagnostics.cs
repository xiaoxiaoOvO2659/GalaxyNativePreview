using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static string HealthCounters(){
        if(four==null)return "";
        return "房主通道 收 "+four.HostIn+" B  发 "+four.HostOut+" B    全量 "+four.fullFrames+"  增量 "+four.deltaFrames;
    }
 }
 public sealed partial class SteamLobby {
    private bool diagnosticOpen;
    private float nextHealth,previousHealth,frameGap;
    private Task<string> healthJob;
    private string liveHealth="正在采样",localAdvice="正在检查",fileHealth="正在核对文件",fileInventory="",healthDirectory;
    private readonly Queue<string> healthHistory=new Queue<string>();
    private readonly Dictionary<string,string> firstFiles=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,string> signatures=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,string> hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    private string[] monitored;
    private int checks;
    private string[] ModFiles(){
        var own=typeof(NativeMod).Assembly.Location;
        var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase){own};
        foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){
            try{
                if(a.IsDynamic)continue;
                var p=a.Location;
                if(!string.IsNullOrEmpty(p) && p.Replace('\\','/').IndexOf("/mods/",StringComparison.OrdinalIgnoreCase)>=0)files.Add(p);
            }catch(NotSupportedException){}
        }
        foreach(var name in new[]{"mod_info.yaml","mod.yaml"})files.Add(Path.Combine(Path.GetDirectoryName(own),name));
        return files.OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private string InspectAndWrite(string snapshot){
        if(monitored==null)monitored=ModFiles();
        var lines=new List<string>();var changed=new List<string>();int missing=0;
        foreach(var path in monitored){
            var label=Path.GetFileName(path);
            try{
                var f=new FileInfo(path);
                if(!f.Exists){missing++;lines.Add(label+" 缺失");continue;}
                string stamp=f.Length+"-"+f.LastWriteTimeUtc.Ticks,prior;
                if(!signatures.TryGetValue(path,out prior) || stamp!=prior || checks%60==0 && path.EndsWith("GalaxyNativePreview.dll",StringComparison.OrdinalIgnoreCase)){
                    using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                    using(var sha=SHA256.Create())hashes[path]=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
                    signatures[path]=stamp;
                }
                if(!firstFiles.ContainsKey(path))firstFiles[path]=hashes[path];
                if(firstFiles[path]!=hashes[path])changed.Add(label);
                lines.Add(label+" "+hashes[path]);
            }catch(IOException){missing++;lines.Add(label+" 读取失败");}
            catch(UnauthorizedAccessException){missing++;lines.Add(label+" 无法访问");}
        }
        string summary=missing>0?"无法读取 "+missing+" 个文件，请核对安装及文件权限":
            changed.Count>0?"运行中已变化 "+changed[0]+"，保存后重启并核对版本":"已监控 "+monitored.Length+" 个文件，未发现变化";
        string inventory=string.Join("\r\n",lines.ToArray());
        Directory.CreateDirectory(healthDirectory);
        string pathLog=Path.Combine(healthDirectory,"session.log");
        if(File.Exists(pathLog) && new FileInfo(pathLog).Length>=524288){
            var prev=Path.Combine(healthDirectory,"previous.log");
            if(File.Exists(prev))File.Delete(prev);
            File.Move(pathLog,prev);
        }
        File.AppendAllText(pathLog,snapshot+"\r\n"+summary+"\r\n"+(checks==0||changed.Count>0||missing>0?inventory+"\r\n":""));
        checks++;
        return summary+"\n"+inventory;
    }
    private void HealthTick(float now){
        if(previousHealth>0)frameGap=Math.Max(frameGap,now-previousHealth);
        previousHealth=now;
        if(now<nextHealth)return;
        nextHealth=now+5;
        try{
            if(healthJob!=null){
                if(!healthJob.IsCompleted)return;
                var ended=healthJob;healthJob=null;
                if(ended.IsFaulted)fileHealth="写入或检查失败 "+ended.Exception.GetBaseException().GetType().Name;
                else{
                    string result=ended.Result;int split=result.IndexOf('\n');
                    fileHealth=result.Substring(0,split);fileInventory=result.Substring(split+1);
                }
            }
            if(healthDirectory==null)healthDirectory=Path.Combine(Util.RootFolder(),"GalaxyDiagnostics");
            var c=NativeMod.Chat;
            var m=NativeMod.FourMarker;
            var mode=NativeMod.FourActive?(NativeMod.PeerMode?"好友直连":steamFour?"Steam":"TCP"):HasLobby||Checking?"Steam":NativeMod.TcpPaired?"TCP":"本地";
            var team=m!=null && m.FourHomes!=null?string.Join("  ",Enumerable.Range(0,m.FourHomes.Length).Select(i=>(i+1)+" "+NativeMod.RouteName(i)).ToArray()):
                "开局已加入 "+NativeMod.JoinedCount+"    Steam 成员 "+memberCount;
            string signal=c==null?"尚无游戏内延迟样本":"延迟 "+c.Ping+"    均值 "+c.Mean+" ms    峰值 "+c.Peak+" ms"+
                "\n待发聊天 "+c.Pending+"    交割 "+(c.Moving?"进行中":"空闲")+"    同步 "+(c.Busy?"进行中":"空闲");
            liveHealth=mode+"    "+team+"\n"+signal+"\n"+NativeMod.HealthCounters()+
                "\nSteam 探测 "+sentCount+" 发 / "+replyCount+" 回    重试 "+attempt+"    帧间隔峰值 "+(int)(frameGap*1000)+" ms";
            localAdvice=NativeMod.SetupIssue??(NativeMod.FourRetrying?"正在重连，请等待配对完成。":
                Checking && now-startCheck>8 && replyCount==0?"Steam 探测未收到回复。核对双方在线状态，再重新连接。":
                c!=null && c.Moving?"交割期间请保持连接，等待双方存档完成。":
                c!=null && c.Online && !c.Ready?"响应超时。检查对方是否仍在线，再从存档页重连。":
                c!=null && c.Online && c.Mean>300?"近期平均延迟较高，可先降低订阅频率并检查网络。":
                frameGap>3?"游戏主线程有长间隔。读档或切换场景也可能引起，不一定是网络故障。":
                c==null || !c.Online?"未取得在线样本，连接后再判断。":"本轮采样未发现明显连接异常。");
            frameGap=0;
            string sample=System.DateTime.UtcNow.ToString("O")+" GT "+PairProtocol.Release+" 协议 "+PairProtocol.Version+" DLC "+NativeMod.ContentLabel+" "+NativeMod.BuildReport+"\n"+liveHealth+"\n"+localAdvice;
            if(healthHistory.Count>=120)healthHistory.Dequeue();
            healthHistory.Enqueue(sample);
            healthJob=Task.Run(()=>InspectAndWrite(sample));
        }catch(Exception ex){fileHealth="采样失败 "+ex.GetType().Name;}
    }
    private void DiagnosticPanel(){
        Band(58,"本地诊断","约 5 秒刷新 · 不自动上传");
        Text(new Rect(22,96,497,145),liveHealth,light,14);
        Band(244,"模组文件","本次启动以来");
        Text(new Rect(22,280,498,49),fileHealth,fileHealth.StartsWith("已监控")?mint:amber,14);
        Text(new Rect(22,334,498,66),localAdvice,light,15);
        Text(new Rect(22,397,498,44),"日志位于游戏文档目录下的 GalaxyDiagnostics 文件夹。",muted,13);
        if(Hit(new Rect(16,449,128,36),"返回",tile,light))diagnosticOpen=false;
        if(Hit(new Rect(151,449,214,36),CopyText("诊断目录")=="诊断目录"?"复制日志目录":"已复制",tile,light) && healthDirectory!=null)CopyValue(healthDirectory,"诊断目录");
        ExportButton();
    }
 }
}
