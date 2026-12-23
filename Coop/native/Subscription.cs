using System;
using System.IO;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static bool SubscriptionAvailable {get{return pair!=null;}}
        internal static void SubscriptionGui(Rect panel){if(pair!=null)pair.DrawSubscription(panel);}

        private sealed partial class PairRoom
        {
            // Each side requests independently. Sequence 1 is the mandatory initial refresh.
            private int subscription=1,peerRequest,serving,served,reported,completed;
            private bool forcePublication;
            private int mode,interval=10,editMode;
            private string editValue="10",settingError;
            private double due;
            private float lastRefresh=-1;
            private static readonly string[] modes={"现实秒","游戏周期","仅手动"};
            private static string SubscriptionFile {get{return Path.Combine(Util.RootFolder(),"GalaxySubscription.txt");}}
            private static bool ValidInterval(int m,int value)
            {
                return m==0?value>=5 && value<=3600:m==1?value>=1 && value<=100:m==2 && value==0;
            }
            private void LoadSubscription()
            {
                try{
                    if(File.Exists(SubscriptionFile)){
                        var config=File.ReadAllText(SubscriptionFile).Trim().Split(',');
                        int m,n;
                        if(config.Length!=2 || !int.TryParse(config[0],out m) || !int.TryParse(config[1],out n) ||
                            !ValidInterval(m,n))throw new InvalidDataException("周期设置无效");
                        SetSubscription(m,n);
                    }
                }catch(Exception e){settingError="读取设置失败，暂用 10 秒 · "+e.Message;}
                Schedule();
            }
            private double ClockNow(){return mode==1?GameClock.Instance.GetTimeAsDouble():Time.realtimeSinceStartup;}
            private void Schedule(){due=ClockNow()+interval*(mode==1?600.0:1.0);}
            private void SetSubscription(int m,int n)
            {
                mode=editMode=m;interval=n;editValue=m==2?"10":n.ToString();
                settingError=null;Schedule();
            }
            private void SaveSubscription(int m,int n)
            {
                if(!ValidInterval(m,n)){settingError=m==1?"请输入 1 至 100 个游戏周期":"请输入 5 至 3600 秒";return;}
                try{
                    File.WriteAllText(SubscriptionFile,m+","+n);
                    SetSubscription(m,n);
                }catch(Exception e){settingError="无法保存订阅设置 · "+e.Message;}
            }
            private bool CanRequest {get{return peerInstance!=Guid.Empty && completed==subscription && !SceneBusy && receivedBytes==0;}}
            private void RequestSubscription()
            {
                if(!CanRequest)return;
                subscription=checked(subscription+1);
                Schedule();
            }
            private void TickSubscription()
            {
                if(reported>completed && !SceneBusy && receivedBytes==0){
                    completed=reported;lastRefresh=Time.realtimeSinceStartup;
                }
                if(mode!=2 && CanRequest && ClockNow()>=due)RequestSubscription();
            }
            private void ReceiveSubscription(PairPacket packet)
            {
                if(packet.Subscribe<1 || packet.Subscribe<peerRequest || packet.Subscribe-peerRequest>1 ||
                    (peerRequest!=served && packet.Subscribe!=peerRequest) ||
                    packet.Served<reported || packet.Served>subscription ||
                    (packet.Served>reported && packet.Publication==null))
                    throw new InvalidDataException("订阅请求或完成序号异常");
                peerRequest=packet.Subscribe;reported=packet.Served;
            }
            internal void DrawSubscription(Rect panel)
            {
                float x=panel.x+12,y=panel.y+102;
                SteamLobby.Instance.Caption(new Rect(x,y,98,30),"远端星球订阅");
                if(SteamLobby.Instance.KeyButton(new Rect(x+102,y,92,30),modes[editMode],true,true)){
                    editMode=(editMode+1)%3;
                    editValue=editMode==mode && mode!=2?interval.ToString():editMode==1?"1":"10";
                    settingError=null;
                }
                if(editMode!=2)editValue=GUI.TextField(new Rect(x+200,y,65,30),editValue,4);
                if(SteamLobby.Instance.KeyButton(new Rect(x+271,y,64,30),"应用",true,true)){
                    int n;int.TryParse(editValue,out n);SaveSubscription(editMode,editMode==2?0:n);
                }
                bool enabled=GUI.enabled;
                GUI.enabled=enabled && CanRequest;
                if(SteamLobby.Instance.KeyButton(new Rect(x+341,y,120,30),peerInstance==Guid.Empty?"等待连接":CanRequest?"手动订阅":"订阅中…",true,true))RequestSubscription();
                GUI.enabled=enabled;
                var current=mode==2?"仅手动":mode==1?"每 "+interval+" 个本地周期":"每 "+interval+" 秒";
                var age=lastRefresh<0?"等待首次更新":"上次更新 "+(int)(Time.realtimeSinceStartup-lastRefresh)+" 秒前";
                SteamLobby.Instance.Caption(new Rect(x,y+34,468,44),settingError??("当前 "+current+"  ·  "+age+"  ·  全部订阅星球"));
            }
        }
    }
}
