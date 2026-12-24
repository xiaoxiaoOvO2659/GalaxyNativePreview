using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    // Lives only for one verified pair. No text enters save files or journals.
    internal sealed class RoomChat
    {
        internal sealed class Line
        {
            internal string Text,Time,Seat;
            internal int PlayerIndex=-1;
            internal int Id;
            internal bool Mine;
        }
        internal readonly List<Line> Lines=new List<Line>();
        private readonly Queue<Line> outgoing=new Queue<Line>();
        private int sent,received;
        internal int Ack,Unread,Revision;
        internal string Draft="",Error,PadNotice;
        internal Vector2 Scroll;
        internal bool Follow=true;
        internal readonly int[] Samples=new int[30];
        internal int Count,Cursor,Current,Mean,Peak;
        internal float Last;
        internal bool Host,Online,Busy,Moving,Matching;
        internal string Link;
        internal int Pending { get{return sent+outgoing.Count-Ack;} }
        internal float Age {get{return Time.realtimeSinceStartup-Last;}}
        internal bool Ready {get{return Online && (Moving || Age<(Broadcast!=null?15f:5f));}}
        internal string Ping {get{return !Online?"等待配对":Matching?"待确认":Moving?"交接中":!Ready?(Age<45?"等待回应":"响应超时"):Age>=6?"等待回应":Current==0?"测量中":Current+" ms";}}
        internal void Sample(int ms){
            if(ms<=0)return;
            Current=Samples[Cursor]=ms;
            Cursor=(Cursor+1)%Samples.Length;
            Count=Math.Min(Samples.Length,Count+1);
            Peak=0;int sum=0;
            for(int i=0;i<Count;i++){sum+=Samples[i];Peak=Math.Max(Samples[i],Peak);}
            Mean=(sum+Count/2)/Count;
        }
        internal Line Add(int id,string text,bool mine){
            var row=new Line{Id=id,Text=text,Time=System.DateTime.Now.ToString("HH:mm"),Mine=mine};
            if(Lines.Count==60)Lines.RemoveAt(0);
            Lines.Add(row);Revision++;
            if(!mine){
                Unread=Math.Min(Unread+1,60);
            }
            return row;
        }
        internal Func<string,bool> Broadcast;
        internal void Submit(){
            string text=Draft.Trim();
            if(!Ready){Error="等待连接恢复";return;}
            if(!PairProtocol.ValidMessage(text)){Error="请输入有效的单行文字";return;}
            if(Broadcast!=null){
                if(!Broadcast(text)){Error="请等待好友连接或上一条消息送达";return;}
                Draft="";Error=null;Follow=true;return;
            }
            if(outgoing.Count>=8){Error="有消息等待确认，请稍后再发";return;}
            outgoing.Enqueue(Add(sent+outgoing.Count+1,text,true));
            Draft="";Error=null;Follow=true;
        }
        internal void Send(PairPacket packet){
            packet.ChatAck=received;
            if(!Host)packet.Latency=Current;
            if(outgoing.Count==0)return;
            var line=outgoing.Peek();
            packet.ChatId=line.Id;packet.Message=line.Text;
        }
        internal void Accept(PairPacket packet){
            if(packet.ChatAck<Ack || packet.ChatAck>sent || (packet.ChatId!=0 && packet.ChatId!=received+1) ||
                (!Host && packet.Latency!=0))throw new InvalidDataException("聊天序号或延迟来源异常");
            if(Host)Sample(packet.Latency);
            Ack=packet.ChatAck;
            if(packet.Message!=null)Add(++received,packet.Message,false);
        }
        internal void Written(PairPacket packet){
            if(packet.ChatId==0)return;
            sent=outgoing.Dequeue().Id;
        }
    }

    public sealed partial class NativeMod
    {
        internal static RoomChat Chat {get{return four!=null?four.Group:pair==null?null:pair.ChatState();}}
        private sealed partial class PairRoom
        {
            private long requestTime;
            private readonly RoomChat chat=new RoomChat();
            internal RoomChat ChatState(){
                chat.Link=UsesTcp?"TCP":"Steam";
                chat.Online=peerInstance!=Guid.Empty && fault==null;
                chat.Moving=Moving;chat.Matching=Matching;
                chat.Busy=SceneBusy || subscription>completed;
                chat.PadNotice=heldPad>=0?"火箭等待降落 · 请清空并启用 W"+Grid.WorldIdx[heldPad]+" 平台 "+Grid.CellToXY(heldPad):
                    peerHeldPad>=0 && !delivered?"火箭已离站 · 等待好友腾空目标平台，勿重复发射":null;
                return chat;
            }
            private void SampleLatency(){
                if(Moving)return;
                double ms=(System.Diagnostics.Stopwatch.GetTimestamp()-requestTime)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                chat.Sample(Math.Max(1,Math.Min(15000,(int)Math.Round(ms))));
            }
            private void SendChat(PairPacket packet){chat.Host=binding.Host;chat.Send(packet);}
            private void AcceptChat(PairPacket packet){
                chat.Host=binding.Host;
                chat.Last=Time.realtimeSinceStartup;
                chat.Accept(packet);
            }
        }
    }

    public sealed partial class SteamLobby
    {
        private const string Composer="GalaxyChatText";
        private bool focusDraft,typing,authorityTab,quickChat;
        private Rect transcript;
        private RoomChat visibleRoom;
        private float noteUntil;
        private string note;
        private Vector2 storyScroll;
        private Rect pane,launcher,toast;
        private Vector2 dockPosition,grabOffset;
        private bool customDock,dragDock;
        private bool otherWays;
        private int uiFrame=-10;
        private float zoom;
        private IMECompositionMode oldIme;
        private bool composing;
        private readonly Color32 ink=new Color32(48,52,68,255),tile=new Color32(63,69,89,255),
            muted=new Color32(198,201,217,255),light=new Color32(241,246,255,255),
            mint=new Color32(136,219,186,255),amber=new Color32(255,196,113,255),rose=new Color32(242,130,157,255);
        private GUIStyle label,body,field;
        // IMGUI and the game's uGUI receive pointer events independently.
        // Intercept only the visible rectangles, even above the build menu.
        private RectTransform[] shields;
        private void Shield(){
            if(shields==null){
                var layer=new GameObject("Galaxy panel input",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.GraphicRaycaster));
                layer.transform.SetParent(transform,false);
                var canvas=layer.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32760;
                shields=new RectTransform[5];
                for(int i=0;i<shields.Length;i++){
                    var o=new GameObject("Panel hit area",typeof(RectTransform),typeof(UnityEngine.UI.Image));
                    var rt=(RectTransform)o.transform;rt.SetParent(layer.transform,false);
                    rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
                    o.GetComponent<UnityEngine.UI.Image>().color=Color.clear;
                    shields[i]=rt;
                }
            }
            SizeShield(shields[0],launcher);
            SizeShield(shields[1],quickChat?transcript:expanded?pane:default(Rect));
            SizeShield(shields[2],toast);
            Rect header=StartMap.HeaderBounds;
            SizeShield(shields[4],new Rect(header.position/zoom,header.size/zoom));
            Rect bounds=StartMap.Bounds;
            SizeShield(shields[3],new Rect(bounds.position/zoom,bounds.size/zoom));
        }
        private void SizeShield(RectTransform rt,Rect r){
            bool active=r.width>0;
            if(rt.gameObject.activeSelf!=active)rt.gameObject.SetActive(active);
            if(!active)return;
            var pos=new Vector2(r.x,-r.y)*zoom;
            if(rt.anchoredPosition!=pos)rt.anchoredPosition=pos;
            if(rt.sizeDelta!=r.size*zoom)rt.sizeDelta=r.size*zoom;
        }
        private static bool TextInputActive(){
            var sys=UnityEngine.EventSystems.EventSystem.current;
            var go=sys==null?null:sys.currentSelectedGameObject;
            if(go==null)return false;
            var field=go.GetComponentInParent<TMPro.TMP_InputField>();
            var input=go.GetComponentInParent<UnityEngine.UI.InputField>();
            return (field!=null && field.isFocused) || (input!=null && input.isFocused);
        }
        private static bool ChatKey(){
            return Instance!=null && Instance.visibleRoom!=null && !Instance.expanded && !TextInputActive() &&
                (Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter));
        }
        internal static bool Editing {get{return Instance!=null && Instance.typing && Time.frameCount-Instance.uiFrame<=1;}}
        [HarmonyPatch(typeof(KInputController),"GetKeyDown")]
        private static class GuardKeys
        {
            private static bool Prefix(KKeyCode __0,ref bool __result){
                var ui=Instance;
                if(ui==null || Time.frameCount-ui.uiFrame>1)return true;
                bool mouse=((int)__0>=323 && (int)__0<=329) || __0==KKeyCode.MouseScrollUp || __0==KKeyCode.MouseScrollDown;
                if(mouse && ui.choosing!=null){__result=false;return false;}
                if(mouse){
                    var p=Input.mousePosition;
                    var at=new Vector2(p.x,Screen.height-p.y)/ui.zoom;
                    if(!(ui.quickChat && ui.transcript.Contains(at)) && !ui.launcher.Contains(at) && !ui.toast.Contains(at) && !(ui.expanded && ui.pane.Contains(at)))return true;
                }else if(!ui.typing && !(NativeMod.SubscriptionAvailable &&
                    (__0==(KKeyCode)KeyCode.Return || __0==(KKeyCode)KeyCode.KeypadEnter) && ChatKey()))return true;
                __result=false;return false;
            }
        }
        private void EditMode(bool active){
            if(active==typing)return;
            if(active){oldIme=Input.imeCompositionMode;Input.imeCompositionMode=IMECompositionMode.On;}
            else {Input.imeCompositionMode=oldIme;composing=false;}
            typing=active;
        }
        private void LeaveField(){
            if(typing)GUI.FocusControl(null);
            focusDraft=false;EditMode(false);
        }
        private void Block(Rect r,Color c){
            var old=GUI.color;GUI.color=c;
            GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
        }
        private string fullText;
        internal void Card(Rect r){Block(r,tile);}
        internal void Caption(Rect r,string s,int tone=0,int size=14){
            Text(r,s,tone==1?mint:tone==2?amber:tone==3?muted:light,size);
        }
        internal bool KeyButton(Rect r,string s,bool enabled=true,bool primary=false){
            bool old=GUI.enabled;
            GUI.enabled=enabled && old;
            try{return Hit(r,s,GUI.enabled && primary?mint:tile,GUI.enabled?(primary?ink:light):muted,14) && GUI.enabled;}
            finally{GUI.enabled=old;}
        }
        private void Text(Rect r,string s,Color c,int size=15,TextAnchor align=TextAnchor.MiddleLeft,bool bold=false,bool translate=true){
            label.fontSize=size;label.alignment=align;label.normal.textColor=c;
            label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            if(string.IsNullOrEmpty(s))return;
            if(translate)s=LocaleGT.T(s);var content=new GUIContent(s);
            while(label.fontSize>12 && label.CalcHeight(content,r.width)>r.height)label.fontSize--;
            if(label.CalcHeight(content,r.width)>r.height){
                if(Event.current.type==EventType.Repaint && r.Contains(Event.current.mousePosition))fullText=s;
                int lo=0,hi=s.Length;
                while(lo+1<hi){
                    int mid=(lo+hi)/2;
                    content.text=s.Substring(0,mid)+"…";
                    if(label.CalcHeight(content,r.width)<=r.height)lo=mid;else hi=mid;
                }
                if(lo>0 && char.IsHighSurrogate(s[lo-1]))lo--;
                content.text=s.Substring(0,lo)+"…";
            }
            GUI.Label(r,content,label);
        }
        private bool Hit(Rect r,string s,Color bg,Color fg,int size=15){
            bool hover=GUI.enabled && r.Contains(Event.current.mousePosition);
            if(bg==(Color)mint){bg=focus;fg=light;}
            else if(fg==(Color)mint)fg=pink;
            if(!GUI.enabled){bg=ink;fg=muted;}
            Color fill=hover?Color.Lerp(bg,light,.15f):bg;
            Block(r,rim);Block(new Rect(r.x+1,r.y+1,r.width-2,r.height-3),fill);
            Block(new Rect(r.x+2,r.y+1,r.width-4,1),Color.Lerp(fill,light,.22f));
            Text(r,s,fg,size,TextAnchor.MiddleCenter,true);
            if(hover && Event.current.type==EventType.Repaint){
                switch(s){
                    case "共同存档":fullText="通知全体玩家暂停，各自保存同一轮安全档。60 秒内未就绪会取消。";break;
                    case "共同回档":fullText="先查找所有玩家都拥有的兼容存档，核对后再恢复。";break;
                    case "备份我的进度":fullText="在线、离线都能用。只保存自己的进度，不要求队友暂停。原版手动保存和自动保存也兼容。";break;
                    case "复制路径":fullText="把联机存档文件夹的路径复制到剪贴板。";break;
                    case "刷新":fullText="重新检查本机存档和交割记录，隐藏损坏或不匹配的档案。";break;
                    case "改派归属":fullText="全员暂停后，房主可以将星球或火箭连同人员和物资交给队友。";break;
                    case "一键重连":fullText="按当前存档和上次的联机方式恢复连接，无需重新分配星球。";break;
                    case "导出连接诊断":fullText="将本次连接记录保存到桌面。不会自动发送。";break;
                    case "聊天":fullText="按 Enter 展开聊天并输入消息，按 Esc 收起。";break;
                }
                if(s.StartsWith("按人数延长"))fullText="按存档参与人数延长打印周期。暂时离线不会缩短周期。";
            }
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        private Color32 SignalColor(RoomChat room){
            if(room==null || !room.Online)return muted;
            if(room.Moving || room.Matching)return amber;
            return !room.Ready || room.Current>300?rose:room.Current>140?amber:mint;
        }
        private void Bars(float x,float y,RoomChat room){
            int count=room==null || !room.Ready?0:room.Current>300?1:room.Current>140?2:3;
            for(int i=0;i<3;i++)Block(new Rect(x+i*6,y+11-i*5,4,6+i*5),i<count?SignalColor(room):new Color32(106,121,147,255));
        }
        private void PlaceDock(float w,float h,float width,bool colony){
            float right=Mathf.Max(10,w-356),bottom=h-128;
            float x=12,y=bottom;
            if(colony){
                if(customDock){
                    x=Mathf.Lerp(10,right,dockPosition.x);y=Mathf.Lerp(268,bottom,dockPosition.y);
                }
                if(!dragDock && (NativeMod.FleetOpen || (PlanScreen.Instance!=null &&
                    PlanScreen.Instance.ActiveCategoryToggleInfo!=null)))x=Mathf.Min(right,Mathf.Max(x,428));
                var ev=Event.current;
                var handle=new Rect(x,y,24,40);
                if(ev.type==EventType.MouseDown && ev.button==0 && handle.Contains(ev.mousePosition)){
                    dragDock=ev.clickCount==1;
                    if(!dragDock)customDock=false;
                    grabOffset=ev.mousePosition-handle.position;ev.Use();
                }else if(dragDock && ev.type==EventType.MouseDrag){
                    var p=ev.mousePosition-grabOffset;
                    dockPosition=new Vector2(Mathf.InverseLerp(10,right,p.x),Mathf.InverseLerp(268,bottom,p.y));
                    customDock=true;ev.Use();
                }else if(dragDock && ev.rawType==EventType.MouseUp){dragDock=false;}
                pane=new Rect((w-542)*.5f,(h-534)*.5f,542,534);
                if(expanded && pane.Overlaps(new Rect(x,y,width,40)))y=pane.yMax+4;
            }else{
                dragDock=false;x=Mathf.Clamp(w*.022f,6,w-302);y=h*.73f;
                pane=new Rect(Mathf.Clamp(x,6,w-548),Mathf.Clamp(y-542,6,h-542),542,534);
            }
            launcher=new Rect(x,y,width,40);
        }
        // The transcript is paint only. No transparent raycaster or GUI buttons
        // over the map. The player may still select a cell through any line.
        private void RecentChat(RoomChat room){
            if(Event.current.type!=EventType.Repaint)return;
            float x=launcher.x,y=launcher.y-(NativeMod.SaveInvitation?44:4);
            var hint=NativeMod.HudMessage;
            if(!string.IsNullOrEmpty(hint) && !NativeMod.SaveInvitation){
                y-=46;
                Block(new Rect(x,y,344,44),new Color32(43,43,56,183));
                Text(new Rect(x+8,y,328,44),hint,amber,13);
            }
            if(room==null)return;
            int count=Math.Min(3,room.Lines.Count);
            float height=24*Math.Max(1,count)+6;
            y-=height;
            var area=new Rect(x,y,344,height);
            var old=GUI.color;
            bool hovering=area.Contains(Event.current.mousePosition);
            if(hovering)GUI.color=new Color(old.r,old.g,old.b,.24f);
            try{
                Block(area,new Color32(33,35,46,hovering?(byte)20:(byte)68));
                if(count==0)Text(new Rect(x+10,y,324,height),"按 Enter 输入消息",muted,14);
                for(int i=0;i<count;i++){
                    var line=room.Lines[room.Lines.Count-count+i];
                    float top=y+3+i*24;
                    Text(new Rect(x+8,top,81,24),Speaker(room,line,5),SpeakerColor(line),13,TextAnchor.MiddleLeft,true,false);
                    Text(new Rect(x+92,top,191,24),line.Text,light,14,TextAnchor.MiddleLeft,false,false);
                    Text(new Rect(x+285,top,51,24),line.Mine && line.Id>room.Ack?"发送中":line.Time,
                        muted,12,TextAnchor.MiddleRight);
                }
            }finally{GUI.color=old;}
        }
        private string Speaker(RoomChat room,RoomChat.Line line,int max){
            return line.Mine?LocaleGT.T("我"):line.PlayerIndex>=0?NativeMod.Player(line.PlayerIndex,max):line.Seat??(room.Host?"好友":"房主");
        }
        private Color SpeakerColor(RoomChat.Line line){
            return line.Mine?mint:line.PlayerIndex>=0?playerTints[line.PlayerIndex]:amber;
        }
        private void Dash(RoomChat room,float w,float h){
            int unread=room==null?0:room.Unread;
            bool recover=!NativeMod.FourSave && NativeMod.CanReconnect && !working;
            bool colony=NativeMod.InColony;
            bool readOnly=colony && NativeMod.ViewingPeer;
            float grip=colony?24:0;
            PlaceDock(w,h,(recover?286:room==null?184:282)+grip,colony);
            bool openKey=room!=null && colony && !expanded && !quickChat && Event.current.type==EventType.KeyDown && !TextInputActive() &&
                (Event.current.keyCode==KeyCode.Return || Event.current.keyCode==KeyCode.KeypadEnter) && !typing;
            if(openKey){quickChat=focusDraft=true;room.Follow=true;Event.current.Use();}
            if(quickChat && (room==null || !colony || expanded ||
                (Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape && !composing))){
                quickChat=false;LeaveField();
                if(Event.current.type==EventType.KeyDown)Event.current.Use();
            }
            if(expanded && Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape && !composing){
                if(!typing){if(tcpForm!=0)ClearTcp();else expanded=false;}
                LeaveField();Event.current.Use();
            }
            if(typing && Event.current.type==EventType.MouseDown && !(quickChat?transcript:pane).Contains(Event.current.mousePosition)){
                quickChat=false;LeaveField();
            }
            if(colony){
                Block(new Rect(launcher.x,launcher.y,24,40),tile);
                for(int i=0;i<3;i++)Block(new Rect(launcher.x+6,launcher.y+14+i*5,12,2),muted);
            }
            var launch=launcher;launch.x+=grip;launch.width=room==null?184:202;
            var state=NativeMod.FourSave?(NativeMod.FourActive?(room!=null && room.Online?room.Ping:"等待队友"):"本地离线"):
                NativeMod.HasRetry?"自动重连中":room!=null?room.Ping:recover?"未配对":NativeMod.FourGuest?NativeMod.GuestDelay:HasLobby?"房间中":"多人游戏";
            if(Hit(launch,"",tile,light)){
                quickChat=false;expanded=!expanded;LeaveField();
            }
            Bars(launch.x+11,launch.y+11,room);
            Text(new Rect(launch.x+35,launch.y,51,40),readOnly?"只读":"联机",readOnly?amber:light,15,TextAnchor.MiddleLeft,true);
            Text(new Rect(launch.x+70,launch.y,launch.width-76,40),state,SignalColor(room),14,TextAnchor.MiddleCenter);
            if(recover && Hit(new Rect(launch.xMax,launch.y,102,40),"一键重连",mint,ink))ReconnectButton();
            if(room!=null && Hit(new Rect(launch.xMax,launch.y,80,40),unread>0?"聊天 "+unread:"聊天",unread>0?mint:tile,unread>0?ink:light)){
                if(quickChat){quickChat=false;LeaveField();}
                else{expanded=false;quickChat=focusDraft=true;records=false;showFriends=false;room.Follow=true;}
            }
            toast=default(Rect);
            if(quickChat && room!=null){
                transcript=new Rect(Mathf.Clamp(launcher.x,6,w-548),Mathf.Clamp(launcher.y-400,6,h-407),542,395);
                Block(transcript,new Color32(32,34,46,246));
                var save=pane;
                pane=new Rect(transcript.x,transcript.y-96,542,491);
                GUI.BeginGroup(pane);
                try{DrawChat(room);}finally{GUI.EndGroup();pane=save;}
                return;
            }
            if(!expanded && colony)RecentChat(room);
            if(NativeMod.SaveInvitation && !expanded){
                toast=new Rect(launcher.x,launcher.y-40,259,36);
                if(Hit(toast,NativeMod.UpgradeInvitation?"保留双人档   ·   同意升级多人":"房主请求共同保存   ·   同意并保存",mint,ink,14))NativeMod.QueuePoint();
            }
            if(!expanded){diagnosticOpen=false;LeaveField();ClearTcp();return;}
            if(room==null)quickChat=authorityTab=false;
            GUI.BeginGroup(pane);
            try{
                bool front=Game.Instance==null && room==null && !NativeMod.FourSave && !NativeMod.FourActive &&
                    !NativeMod.HasOpeningTcp && !NativeMod.PairConfigured && !HasLobby && !working && !recover;
                WindowTitle(front?"联机游戏":NativeMod.IsLocalPair || NativeMod.FourActive || NativeMod.FourSave || steamFour?"多人联机":"联机游戏");
                if(diagnosticOpen){DiagnosticPanel();return;}
                if(Checking && !steamFour){
                    Text(new Rect(21,100,496,50),status,light,16);CheckPanel();ExportButton();
                    if(Hit(new Rect(18,393,506,41),"离开房间",tile,light))ResetRoom("已离开 Steam 房间",SteamReady());
                    return;
                }
                if(NativeMod.FourSave){FourDashboard();return;}
                if(front){
                    for(int i=0;i<2;i++){
                        if(Page(new Rect(16+i*257,52,253,39),i==0?"联机大厅":"存档与恢复",records==(i==1))){
                            records=i==1;ClearTcp();LeaveField();fourError="";
                        }
                    }
                    if(records)NativeMod.DrawRecords(new Rect(5,-14,532,510));
                    else FourPanel();
                    return;
                }
                if(NativeMod.FourActive || steamFour){FourPanel();return;}
                if(NativeMod.SaveInvitation){
                    if(Hit(new Rect(16,5,183,32),NativeMod.UpgradeInvitation?"同意升级多人档":"房主邀请  ·  同意并保存",mint,ink,14))NativeMod.QueuePoint();
                }
                if(room!=null){
                    Bars(383,12,room);
                    Text(new Rect(407,4,88,34),room.Ping,light,14);
                }
                if(NativeMod.IsLocalPair){PairDashboard(room);return;}
                int selected=records?1:authorityTab?2:0;
                for(int i=0;i<3;i++){
                    if(Page(new Rect(16+i*171,56,167,36),i==0?"房间与订阅":i==1?"存档与恢复":"归属管理",selected==i)){
                        LeaveField();ClearTcp();showFriends=false;records=i==1;authorityTab=i==2 && room!=null;
                        if(i==2 && room==null){note="请先进入配对的双人存档";noteUntil=Time.realtimeSinceStartup+4;}
                    }
                }
                if(records)NativeMod.DrawRecords(new Rect(5,-14,532,510));
                else if(authorityTab && room!=null)NativeMod.DrawAuthority();
                else DrawRoom(room);
            }finally{GUI.EndGroup();}
        }

        private int pairPage;
        private void PairDashboard(RoomChat room){
            if(records)pairPage=1;
            if(tcpForm!=0 || showFriends)pairPage=2;
            for(int i=0;i<saveTabs.Length;i++){
                if(Page(new Rect(16+128*i,52,125,39),saveTabs[i],i==pairPage)){
                    LeaveField();ClearTcp();showFriends=false;records=i==1;pairPage=i;authorityTab=false;
                }
            }
            if(pairPage==1){
                if(NativeMod.CanReconnect && Hit(new Rect(16,5,158,32),"一键重连",mint,ink))ReconnectButton();
                NativeMod.DrawRecords(new Rect(5,-14,532,510));return;
            }
            if(pairPage==3){
                var marker=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(marker!=null && marker.PrintConfigured)PrintRuleRow(marker,room!=null && room.Host,103);
                else Caption(new Rect(24,103,490,38),"当前存档沿用原有打印周期");
                Band(154,"公共剧情","个人成就和奖励独立");
                int h=NativeMod.StoryHeight();
                if(h>0){
                    storyScroll=GUI.BeginScrollView(new Rect(16,200,510,225),storyScroll,new Rect(0,0,482,h+3));
                    NativeMod.DrawStories(new Rect(0,-184,482,h));GUI.EndScrollView();
                }else Text(new Rect(28,210,480,50),"暂无公共剧情",muted,16,TextAnchor.MiddleCenter);
                ExportButton();return;
            }
            if(pairPage==2 && authorityTab && room!=null){
                if(!NativeMod.SaveInvitation && Hit(new Rect(16,5,150,32),"返回房间",tile,light))authorityTab=false;
                NativeMod.DrawAuthority();return;
            }
            DrawRoom(room);
        }
        private void DrawRoom(RoomChat room){
            if(NativeMod.FourActive || steamFour){FourPanel();return;}
            float now=Time.realtimeSinceStartup;
            Block(new Rect(16,104,510,110),tile);
            Text(new Rect(28,109,486,39),NativeMod.ConnectionSummary(),light,15);
            string details=room==null || !room.Online?(room!=null && room.Link=="TCP"?"请好友读入配对存档并连接 TCP":status):
                room.Moving?"归属交接期间暂停延迟采样，聊天消息将在交接后发送。":
                "往返延迟    平均 "+(room.Count==0?"—":room.Mean+" ms")+"      峰值 "+(room.Count==0?"—":room.Peak+" ms")+
                "      最近响应 "+Math.Max(0,(int)room.Age)+" 秒前";
            var pickup=NativeMod.HeldNotice();
            if(pickup!=null && details!=null && details.StartsWith("待核算",StringComparison.Ordinal))
                details="暂存物资在核算前不能卸货或使用";
            Text(new Rect(28,147,486,30),details,muted,14);
            string desc=room==null?"游戏 766861  ·  原版双星  ·  "+NativeMod.ContentLabel:
                room.Matching?"请在「存档与恢复」确认共同回档":room.Moving?"双方请保持暂停  ·  在「房间与改派」查看传输进度":room.PadNotice!=null?room.PadNotice:
                NativeMod.CheckingSafety?"正在核对双方安全档与交割记录…":
                !room.Ready?"等待对方响应":room.Busy?"正在接收或应用星球数据":"星球同步空闲  ·  Enter 打开聊天";
            if(pickup!=null && (room==null || (!room.Matching && !room.Moving && room.PadNotice==null)))desc=pickup;
            Text(new Rect(28,178,486,28),desc,pickup!=null?amber:room==null?muted:SignalColor(room),14);
            if(NativeMod.IsLocalPair && pairPage==0){
                Band(226,"星球订阅",room==null?"尚未连接":"双人存档");
                if(room!=null){
                    Block(new Rect(16,272,510,98),tile);
                    NativeMod.SubscriptionGui(new Rect(19,182,510,94));
                    Caption(new Rect(24,386,492,62),"按本地时间或周期刷新好友星球，也可切换为仅手动订阅。");
                }else{
                    Caption(new Rect(28,281,480,57),"双方载入各自的配对档后重连。原存档可直接续玩，无需升级。");
                    if(NativeMod.CanReconnect && Hit(new Rect(16,351,250,42),"一键重连",mint,ink))ReconnectButton();
                    if(Hit(new Rect(276,351,250,42),"房间与改派",tile,light))pairPage=2;
                }
                return;
            }
            var invitation=NativeMod.Invitation;
            if(invitation!=null){DrawInvite(invitation);return;}
            if(tcpForm!=0){DrawTcpForm();return;}
            bool canStart=!working && NativeMod.SetupIssue==null && !NativeMod.TcpPaired && !NativeMod.HasRetry;
            int n=0;
            bool recover=!NativeMod.FourSave && NativeMod.CanReconnect && !working;
            if(!recover || HasLobby || NativeMod.HasRetry)otherWays=false;
            if(recover && !otherWays && ActionButton(n++,"一键重连",true)){ReconnectButton();return;}
            if(recover && !HasLobby && canStart){
                if(ActionButton(n++,otherWays?"返回重连":"其他连接方式")){otherWays=!otherWays;return;}
                if(!otherWays)canStart=false;
            }
            if(room==null && !HasLobby && !NativeMod.HasOpeningTcp && NativeMod.SoloGame){
                if(NativeMod.SoloChooser(this))return;
            }
            if(!HasLobby && canStart && !NativeMod.HasOpeningTcp && ActionButton(n++,"创建 Steam 房间",!recover))Create();
            if(!HasLobby && canStart && NativeMod.CanOpenTcpMenu){
                if(ActionButton(n++,"TCP 开房")){TcpPage(1,false);return;}
                if(!NativeMod.SoloGame && ActionButton(n++,"TCP 加入")){TcpPage(2,false);return;}
            }
            if(recover && otherWays && !HasLobby && canStart){
                try{
                    bool host=NativeMod.SavedTcpHost();
                    if(ActionButton(n++,host?"TCP 开房":"TCP 加入")){TcpPage(host?1:2,true);return;}
                }catch(Exception e){note=e.GetBaseException().Message;noteUntil=now+3;}
            }
            if(NativeMod.TcpPaired && !NativeMod.HasRetry && ActionButton(n++,"断开 TCP"))NativeMod.ConnectionAction();
            if(NativeMod.HasRetry && ActionButton(n++,"停止重连"))NativeMod.ConnectionAction();
            if(IsHost && directScope==0 && !NativeMod.HasRetry && ActionButton(n++,"邀请 Steam 好友",!recover))Invite();
            if(HasLobby && ActionButton(n++,directScope==0?"离开房间":"断开直连")){
                ResetRoom("已离开 Steam 房间，可重新建房",true);
                return;
            }
            if(IsHost && showFriends && friends.Count>0){
                Text(new Rect(20,270,300,28),"Steam 好友",light);
                if(Hit(new Rect(430,270,92,28),"返回",tile,light))showFriends=false;
                friendsScroll=GUI.BeginScrollView(new Rect(16,305,510,180),friendsScroll,new Rect(0,0,486,friends.Count*33));
                int index=0;
                foreach(var friend in friends){
                    float y=index++*33;
                    Text(new Rect(8,y,369,30),friend.Value,light);
                    if(Hit(new Rect(380,y,96,30),"邀请",tile,mint))SendInvite(friend.Key);
                }
                GUI.EndScrollView();return;
            }
            if(room==null && NativeMod.HasSoloSelection){
                NativeMod.ShowSoloSelection(this);return;
            }
            if(room!=null && NativeMod.IsLocalPair){
                Band(277,"归属管理",room.Host?"房主":"好友");
                if(Hit(new Rect(16,327,510,40),room.Host?"改派星球与太空舱":"查看星球与太空舱归属",tile,light))authorityTab=true;
                Caption(new Rect(20,377,500,56),"改派前请双方暂停游戏，交接完成后再继续。");return;
            }
            if(room!=null){
                Block(new Rect(16,272,510,98),tile);
                NativeMod.SubscriptionGui(new Rect(19,182,510,94));
                if(NativeMod.StoryHeight()>0){
                    storyScroll=GUI.BeginScrollView(new Rect(16,376,510,67),storyScroll,new Rect(0,0,482,NativeMod.StoryHeight()+3));
                    NativeMod.DrawStories(new Rect(0,-184,482,60));GUI.EndScrollView();
                }else if(room.Online && room.Count!=0){
                    Text(new Rect(20,376,139,30),"最近 "+room.Count+" 次往返",light,14);
                    Text(new Rect(20,402,146,29),"含游戏处理时间",muted,13);
                    for(int i=0;i<room.Count;i++){
                        int ms=room.Samples[(room.Cursor-1-i+room.Samples.Length)%room.Samples.Length];
                        float bar=Mathf.Clamp(40f*ms/Math.Max(100,room.Peak),3f,40f);
                        Block(new Rect(509-i*11,425-bar,8,bar),ms>300?rose:ms>140?amber:mint);
                    }
                }else Text(new Rect(20,379,500,58),status,muted,14);
            }else{
                Text(new Rect(20,283,500,28),recover?(otherWays?"重新邀请或改用 TCP":"恢复这局游戏"):"联机准备",light,16,TextAnchor.MiddleLeft,true);
                Text(new Rect(20,320,500,92),otherWays?"房主可以重新创建 Steam 房间并邀请原好友。\n改用 TCP 时，房主开房并复制邀请，好友粘贴后加入。":recover?
                    "双方点「一键重连」，沿用上次的 Steam 或 TCP 连接。\n系统自动核对双方安全档，正常续玩无需回档。\n如提示记录分叉，请打开「存档与恢复」。":NativeMod.SetupIssue??
                    "Steam 通过好友邀请加入。\nTCP 由房主开房并复制邀请，好友粘贴后加入。\n继续游戏时，双方先载入各自的联机存档。",muted);
            }
            Block(new Rect(16,452,510,1),tile);
            if(room!=null && now>=noteUntil && SaveGame.Instance!=null){
                var m=SaveGame.Instance.GetComponent<SubscribedPlanet>();
                if(m!=null && m.PrintConfigured){PrintRuleRow(m,room.Host,458);return;}
            }
            Text(new Rect(20,459,502,35),now<noteUntil?note:
                "v"+PairProtocol.Release+"   ·   P"+PairProtocol.Version+"   ·   配置码  "+PairProtocol.Profile.ToString("X16"),now<noteUntil?amber:muted,13);
        }
        private bool ActionButton(int index,string title,bool primary=false){
            return Hit(new Rect(16+index*172,226,166,34),title,primary?mint:tile,primary?ink:light);
        }
        private int logRevision=-1;
        private readonly float[] heights=new float[60];
        private float logHeight;
        private void DrawChat(RoomChat room){
            Band(100,room.Broadcast!=null?"房间聊天":"双人聊天",room.Ready?(NativeMod.PeerMode?"好友直连":"往返延迟  "+room.Ping):"等待好友连接");
            if(Game.Instance!=null && Hit(new Rect(174,101,153,30),"地图标记",tile,light,14))BeginPin(room);
            const float view=253;
            Block(new Rect(16,136,510,view),well);
            if(room.Revision!=logRevision){
                logRevision=room.Revision;logHeight=6;
                for(int i=0;i<room.Lines.Count;i++){
                    heights[i]=Math.Max(22,Mathf.Ceil(body.CalcHeight(new GUIContent(room.Lines[i].Text),434)))+29;
                    logHeight+=heights[i]+5;
                }
            }
            float end=Math.Max(0,logHeight-view);
            if(room.Follow)room.Scroll.y=end;
            room.Scroll=GUI.BeginScrollView(new Rect(16,136,510,view),room.Scroll,new Rect(0,0,485,Math.Max(view,logHeight)));
            if(room.Lines.Count==0)Text(new Rect(15,94,471,50),"和队友商量下一次发射计划吧",muted,15,TextAnchor.MiddleCenter);
            float y=6;
            for(int i=0;i<room.Lines.Count;i++){
                var line=room.Lines[i];
                float x=line.Mine?28:8,hh=heights[i];
                if(y+hh>=room.Scroll.y && y<=room.Scroll.y+view){
                    Block(new Rect(x,y,456,hh),line.Mine?new Color32(82,54,76,255):ink);
                    Text(new Rect(x+11,y+3,424,22),Speaker(room,line,14)+"      "+line.Time,line.Mine?(Color)pink:SpeakerColor(line),14,TextAnchor.MiddleLeft,false,false);
                    if(line.Mine)Text(new Rect(x+342,y+3,103,22),line.Id<=room.Ack?(room.Broadcast==null?"已送达":"已发送"):"发送中",muted,12,TextAnchor.MiddleRight);
                    var area=new Rect(x+11,y+24,434,hh-26);
                    if(line.Text.StartsWith(PinPrefix,StringComparison.Ordinal) && Game.Instance!=null){
                        if(Hit(area,LocaleGT.T("定位")+"   "+line.Text,tile,pink,14))VisitPin(room,line.Text);
                    }else GUI.Label(area,line.Text,body);
                }
                y+=hh+5;
            }
            GUI.EndScrollView();
            room.Follow=room.Scroll.y>=end-3;
            if(room.Follow)room.Unread=0;
            if(!room.Follow && Hit(new Rect(363,354,137,30),room.Unread==0?"回到最新":room.Unread+" 条新消息",mint,ink,13))room.Follow=true;
            var e=Event.current;
            bool send=typing && e.type==EventType.KeyDown && (e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter)
                && !composing && string.IsNullOrEmpty(Input.compositionString);
            if(send)e.Use();
            GUI.SetNextControlName(Composer);
            var box=new Rect(16,403,418,42);
            string text=GUI.TextField(box,room.Draft,PairProtocol.ChatLimit,field);
            if(text=="" && !typing)Text(new Rect(28,403,380,42),"输入消息…",muted,15);
            if(text!=room.Draft){room.Draft=text;room.Error=null;}
            if(focusDraft || (quickChat && e.type==EventType.Repaint && Application.isFocused && GUI.GetNameOfFocusedControl()!=Composer)){
                GUI.FocusControl(Composer);
                if(Application.isFocused && e.type==EventType.Repaint && GUI.GetNameOfFocusedControl()==Composer)focusDraft=false;
            }
            EditMode(GUI.GetNameOfFocusedControl()==Composer);
            if(typing){
                Input.compositionCursorPos=new Vector2((pane.x+box.x+10)*zoom,(pane.y+box.yMax)*zoom);
                if(e.type==EventType.Repaint)composing=!string.IsNullOrEmpty(Input.compositionString);
            }
            bool ok=room.Ready && PairProtocol.ValidMessage(room.Draft);
            bool click=Hit(new Rect(442,403,84,42),"发送",ok?mint:tile,ok?ink:muted);
            if((click || send) && !string.IsNullOrWhiteSpace(room.Draft)){
                room.Submit();GUI.FocusControl(null);focusDraft=true;
                if(quickChat && room.Draft.Length==0){quickChat=false;LeaveField();}
            }
            Text(new Rect(18,452,418,36),room.Moving?"交接完成后自动发送队列中的消息":room.Error??"Enter 发送     Esc 退出输入     仅保留最近 60 条",room.Error==null?muted:amber,13);
            Text(new Rect(436,452,89,36),room.Draft.Length+" / "+PairProtocol.ChatLimit,muted,13,TextAnchor.MiddleRight);
        }
        private void OnGUI(){
            if(NativeMod.ClosingRoom)return;
            if(NativeMod.OpeningGui()){
                uiFrame=-10;LeaveField();
                if(Event.current.type==EventType.Repaint){
                    zoom=1;Shield();
                    for(int i=0;i<3;i++)SizeShield(shields[i],default(Rect));
                }
                return;
            }
            StartMap.HeaderBounds=default(Rect);
            NativeMod.DrawMovie();
            var room=NativeMod.Chat;
            if(room!=visibleRoom){
                if(visibleRoom!=null && visibleRoom.Pending>0){
                    note="连接已结束，未确认的消息不会自动重发";noteUntil=Time.realtimeSinceStartup+6;
                }
                visibleRoom=room;logRevision=-1;quickChat=false;LeaveField();
            }
            if(label==null){
                label=new GUIStyle(GUI.skin.label){richText=false,wordWrap=true,clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0)};
                body=new GUIStyle(label){fontSize=16,alignment=TextAnchor.UpperLeft,padding=new RectOffset(1,1,0,0)};body.normal.textColor=light;
                field=new GUIStyle(GUI.skin.textField){richText=false,fontSize=16,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(9,9,3,3)};
            }
            zoom=Mathf.Min(Mathf.Clamp(Screen.height/960f,1f,1.6f),Screen.height/720f,Screen.width/760f);
            if(zoom<=0)return;
            uiFrame=Time.frameCount;
            var previous=GUI.matrix;
            try{
                GUI.matrix=Matrix4x4.Scale(new Vector3(zoom,zoom,1));
                fullText=null;
                var dialog=new Rect((Screen.width/zoom-520)*.5f,(Screen.height/zoom-246)*.5f,520,246);
                if(NativeMod.ColonyDialog(this,dialog)){
                    if(Event.current.type==EventType.Repaint){Shield();SizeShield(shields[1],new Rect(0,0,Screen.width/zoom,Screen.height/zoom));}
                    return;
                }
                PickPin(room);PaintPin(room);if(choosing!=null)return;Dash(room,Screen.width/zoom,Screen.height/zoom);
                if(NativeMod.GroupNotice!=null){
                    float cx=Screen.width/zoom/2-235;
                    Block(new Rect(cx,6,470,40),plum);
                    Text(new Rect(cx+6,6,458,40),NativeMod.GroupNotice,light,15,TextAnchor.MiddleCenter,true);
                }
#if PARTY_LAB
                PartyOverlay(Screen.width/zoom,Screen.height/zoom);
#endif
                if(fullText!=null && Event.current.type==EventType.Repaint){
                    var p=Event.current.mousePosition;
                    label.fontSize=15;label.fontStyle=FontStyle.Normal;
                    float h=Mathf.Min(Screen.height/zoom-16,Mathf.Ceil(label.CalcHeight(new GUIContent(fullText),484))+24);
                    float x=Mathf.Clamp(p.x-250,6,Screen.width/zoom-514);
                    float y=p.y+h+18<Screen.height/zoom?p.y+12:Mathf.Max(6,p.y-h-12);
                    Block(new Rect(x,y,508,h),ink);
                    Block(new Rect(x,y,508,2),mint);
                    Text(new Rect(x+12,y+8,484,h-16),fullText,light);
                }
                if(Event.current.type==EventType.Repaint)Shield();
            }finally{GUI.matrix=previous;}
        }
    }
}
