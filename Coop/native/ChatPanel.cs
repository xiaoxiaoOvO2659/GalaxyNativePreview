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
            internal int Repeats;
            internal float LastNotice;
        }
        internal readonly List<Line> Lines=new List<Line>();
        // System events have no player-message IDs, ACKs, unread count or chat scroll state.
        internal const int NoticeLimit=100;
        internal readonly List<Line> Notices=new List<Line>();
        internal Vector2 NoticeScroll;
        private float toastUntil;
        private string transientNotice;
        internal string Toast {get{return Time.realtimeSinceStartup<toastUntil?transientNotice:null;}}
        internal bool InHistory(string text){
            if(!string.IsNullOrEmpty(text))foreach(var row in Notices)if(row.Text==text)return true;
            return false;
        }
        internal bool Notify(string text,int from=-1,string category=null,bool popup=true){
            if(string.IsNullOrWhiteSpace(text))return false;
            float now=Time.realtimeSinceStartup;
            var clock=System.DateTime.Now.ToString("HH:mm:ss");
            // A busy lane can report the same status every poll. Fold it into
            // the history row without refreshing the on-screen timeout.
            for(int i=0;i<Notices.Count;i++){
                var previous=Notices[i];
                if(now-previous.LastNotice>=(popup?300f:30f))break;
                if(previous.PlayerIndex!=from || previous.Seat!=category || previous.Text!=text)continue;
                previous.Repeats++;previous.LastNotice=now;previous.Time=clock;
                if(i>0){Notices.RemoveAt(i);Notices.Insert(0,previous);}
                return false;
            }
            var row=new Line{Time=clock,Text=text,PlayerIndex=from,Seat=category,LastNotice=now,Repeats=1};
            if(Notices.Count>=NoticeLimit)Notices.RemoveAt(Notices.Count-1);
            Notices.Insert(0,row);
            if(popup){transientNotice=text;toastUntil=now+6f;}
            return true;
        }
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
        // A verified friend packet proves this room is responsive, not that
        // the host has returned. Leave the host clock and all leases alone.
        private float lastDirect=-100;
        internal void ResetRoute(){
            Online=Moving=Matching=Busy=false;Last=lastDirect=-100;
            Count=Cursor=Current=Mean=Peak=0;Error=null;
            Array.Clear(Samples,0,Samples.Length);
        }
        internal void DirectResponse(float received){
            lastDirect=received;
            Online=true; // CommunityTick may be deferred during saves.
        }
        internal float Age {get{return Time.realtimeSinceStartup-Math.Max(Last,lastDirect);}}
        internal bool Ready {get{return Online && (Moving || Age<(Broadcast!=null?15f:5f));}}
        internal string Ping {get{
            if(!Online)return "等待配对";
            if(Matching)return "待确认";
            if(Moving)return "交接中";
            if(!Ready || Age>=6)return Age<45?"等待回应":"响应超时";
            if(lastDirect>Last && Time.realtimeSinceStartup-Last>=6)return "好友直连";
            return Current==0 && NativeMod.PeerMode?"已连接":Current==0?"测量中":Current+" ms";
        }}
        internal void Sample(int ms){
            if(ms<=0)return;
            Current=Samples[Cursor]=ms;
            Cursor=(Cursor+1)%Samples.Length;
            Count=Math.Min(Samples.Length,Count+1);
            Peak=0;int sum=0;
            for(int i=0;i<Count;i++){sum+=Samples[i];Peak=Math.Max(Samples[i],Peak);}
            Mean=(sum+Count/2)/Count;
        }
        internal int MarkCell107=-1;
        internal float MarkUntil107;
        internal void SendMarker107(string msg){
            if(!Ready){Error="等待连接恢复";return;}
            if(Broadcast!=null){
                if(!Broadcast(msg)){Error="请等待好友连接或上一条消息送达";return;}
            }else{
                if(outgoing.Count>=8){Error="有消息等待确认，请稍后再发";return;}
                outgoing.Enqueue(Add(sent+outgoing.Count+1,msg,true));
            }
            Error=null;
        }
        internal Line Add(int id,string text,bool mine){
            var row=new Line{Id=id,Text=text,Time=System.DateTime.Now.ToString("HH:mm"),Mine=mine};
            if(SteamLobby.ReadMarker107(this,text))return row;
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
                if((this==NativeMod.SetupChat392 || !NativeMod.AssistanceInput(this,text)) && !Broadcast(text)){Error="请等待好友连接或上一条消息送达";return;}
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
        private static float nextWarn;
        internal static void WarnInvalid(){
            float now=Time.realtimeSinceStartup;
            if(now<nextWarn)return;
            nextWarn=now+30;
            Debug.LogWarning("[Galaxy Chat] Invalid chat or latency sample skipped");
        }
        internal void Accept(PairPacket packet){
            if(packet.Latency<0 || packet.Latency>15000 || (!Host && packet.Latency!=0))WarnInvalid();
            else if(Host)Sample(packet.Latency);
            if(packet.ChatAck<Ack || packet.ChatAck>sent)WarnInvalid();
            else Ack=packet.ChatAck;
            if(packet.ChatId==0)return;
            if(packet.ChatId<=received || (long)packet.ChatId>received+8L){WarnInvalid();return;}
            if(packet.ChatId!=received+1)WarnInvalid();
            received=packet.ChatId;
            if(packet.Message!=null && packet.Message.StartsWith(NativeMod.TeamPrefix,StringComparison.Ordinal))return;
            if(PairProtocol.ValidMessage(packet.Message))Add(received,packet.Message,false);
            else WarnInvalid();
        }
        internal int Received {get{return received;}}
        internal void SendTeam(PairPacket packet,string text){
            outgoing.Enqueue(new Line{Id=sent+1,Text=text});
            Send(packet);
        }
        internal void Written(PairPacket packet){
            if(packet.ChatId==0)return;
            sent=outgoing.Dequeue().Id;
        }
    }

    public sealed partial class NativeMod
    {
        internal static RoomChat Chat {get{return four!=null?four.Group:pair==null?null:pair.ChatState();}}
        // A normal receipt is already durable. Do not replace the current HUD
        // warning, drive the chat unread indicator or publish another packet.
        private static void TransferInfo(string message){
            var room=Chat;
            if(room==null){Show(message);return;}
            room.Notify(message,-1,"交割记录",false);
            Debug.Log("[Galaxy Native] "+message);
        }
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
            private readonly TeamChannel legacyTeam=new TeamChannel();
            private void SendChat(PairPacket packet){
                chat.Host=binding.Host;
                chat.Send(packet);
                if(packet.ChatId==0){
                    string progress=legacyTeam.Send(replica,peerInstance,PairProtocol.ChatLimit);
                    if(progress.Length>0)chat.SendTeam(packet,progress);
                }
            }
            private void AcceptChat(PairPacket packet){
                chat.Host=binding.Host;
                chat.Last=Time.realtimeSinceStartup;
                int before=chat.Received;
                chat.Accept(packet);
                if(chat.Received!=before && packet.Message!=null && packet.Message.StartsWith(TeamPrefix,StringComparison.Ordinal))
                    legacyTeam.Read(replica,packet.Message);
            }
        }
    }

    public sealed partial class SteamLobby
    {
        private const string Composer="GalaxyChatText";
        // Same overload as GUI.TextField, but claim the edit ID before it processes the first character.
        private delegate void EditField(Rect rect,int id,GUIContent content,bool multiline,int limit,GUIStyle style);
        private static EditField chatEditor;
        private static bool editorChecked;
        private int composerId,imeFrame=-100;
        private GUIStyle chatStyle;
        // Only target the game window on the Unity thread. Never switch the user's keyboard layout.
        private static class CandidateWindow {
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
            private struct Form {
                public uint Index,Style;
                public int X,Y,Left,Top,Right,Bottom;
            }
            [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetFocus();
            [System.Runtime.InteropServices.DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr window);
            [System.Runtime.InteropServices.DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr window,IntPtr context);
            [System.Runtime.InteropServices.DllImport("imm32.dll")] private static extern bool ImmSetCandidateWindow(IntPtr context,ref Form form);
            [System.Runtime.InteropServices.DllImport("imm32.dll")] private static extern bool ImmGetCandidateWindow(IntPtr context,uint index,out Form form);
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
            private struct Bounds {public int Left,Top,Right,Bottom;}
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
            private struct Composition {public uint Style;public int X,Y;public Bounds Area;}
            [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window,out Bounds bounds);
            [System.Runtime.InteropServices.DllImport("imm32.dll")] private static extern bool ImmGetCompositionWindow(IntPtr context,out Composition form);
            [System.Runtime.InteropServices.DllImport("imm32.dll")] private static extern bool ImmSetCompositionWindow(IntPtr context,ref Composition form);
            private static Composition prior;
            private static IntPtr savedWindow,savedContext;
            private static Form original,last;
            private static bool unavailable;
            internal static void Position(Vector2 caret,bool restore,float lineHeight=0,bool refresh=false){
                if(unavailable || Application.platform!=RuntimePlatform.WindowsPlayer)return;
                try{
                    IntPtr window=restore?savedWindow:GetFocus();
                    if(window==IntPtr.Zero)return;
                    var context=ImmGetContext(window);
                    if(context==IntPtr.Zero)return;
                    try{
                        if(restore){
                            if(context==savedContext){ImmSetCompositionWindow(context,ref prior);ImmSetCandidateWindow(context,ref original);}
                            return;
                        }
                        if(window!=savedWindow || context!=savedContext){
                            if(!ImmGetCandidateWindow(context,0,out original))original=default(Form);
                            if(!ImmGetCompositionWindow(context,out prior))prior=default(Composition);
                            savedWindow=window;savedContext=context;last=default(Form);
                        }
                        Bounds bounds;
                        if(!GetClientRect(window,out bounds) || bounds.Right<=0 || bounds.Bottom<=0)return;
                        int x=Mathf.Clamp(Mathf.RoundToInt(caret.x*bounds.Right/Screen.width),0,bounds.Right-1);
                        int y=Mathf.Clamp(Mathf.RoundToInt(caret.y*bounds.Bottom/Screen.height),0,bounds.Bottom-1);
                        int line=Mathf.Max(1,Mathf.RoundToInt(lineHeight*bounds.Bottom/Screen.height));
                        if(last.Style!=0 && last.X==x && last.Y==y && last.Top==y-line && !refresh)return;
                        var point=new Composition{Style=2,X=x,Y=Math.Max(0,y-line)};
                        ImmSetCompositionWindow(context,ref point);
                        // CFS_EXCLUDE lets the IME choose the side with enough room.
                        var next=new Form{Style=0x80,X=x,Y=y,Left=x,Right=x+1,Top=y-line,Bottom=y};
                        if(ImmSetCandidateWindow(context,ref next))last=next;
                    }finally{ImmReleaseContext(window,context);}
                }catch(Exception e){unavailable=true;Debug.LogWarning("[Galaxy Chat] IME "+e.Message);}
                finally{if(restore)savedWindow=savedContext=IntPtr.Zero;}
            }
        }
        private int commitFrame392=-1;
        private string commit392="",early392="";
        // An IMGUI control can be recreated between key, composition and repaint.
        // Keep the committed selection with this draft, outside the transient editor.
        private string caretDraft112;
        private int caret112,selection112;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string FrameCommit392(){
            var raw=Application.isFocused?Input.inputString:null;
            if(string.IsNullOrEmpty(raw))return "";
            var result=new System.Text.StringBuilder();
            foreach(char ch in raw){
                if(result.Length>=PairProtocol.ChatLimit)break;
                if(ch>=128 && !char.IsControl(ch))result.Append(ch);
            }
            return result.ToString();
        }
        private void CheckCommit392(){
            if(commitFrame392==Time.frameCount)return;
            commitFrame392=Time.frameCount;early392="";
            commit392=typing?FrameCommit392():"";
            if(commit392.Length>0)imeFrame=Time.frameCount;
        }
        private static string Insert392(string draft,TextEditor editor,string value){
            int selected=editor==null?0:editor.SelectedText.Length;
            int length=Math.Min(value.Length,PairProtocol.ChatLimit-draft.Length+selected);
            if(length>0 && char.IsHighSurrogate(value[length-1]))length--;
            if(length<=0)return draft;
            string word=length==value.Length?value:value.Substring(0,length);
            if(editor==null)return draft+word;
            // Unity tracks glyph positions separately from UTF-16 string offsets.
            editor.ReplaceSelection(word);
            return editor.text;
        }
        private string ReadDraft(Rect box,string draft,bool enter){
            if(!editorChecked){
                editorChecked=true;
                try{
                    var method=AccessTools.Method(typeof(GUI),"DoTextField",new[]{typeof(Rect),typeof(int),typeof(GUIContent),typeof(bool),typeof(int),typeof(GUIStyle)});
                    if(method!=null)chatEditor=(EditField)Delegate.CreateDelegate(typeof(EditField),method);
                }catch(Exception e){Debug.LogWarning("[Galaxy Chat] "+e.Message);}
            }
            if(chatStyle==null)chatStyle=new GUIStyle(field){fontSize=16};
            EditMode(true);
            if(Input.imeCompositionMode!=IMECompositionMode.On)Input.imeCompositionMode=IMECompositionMode.On;
            // A committed word may be present without any character events. Consume it
            // before Enter is processed, then suppress matching events in this frame.
            var ev=Event.current;
            if(ev.type==EventType.Used)return draft;
            string insert="";
            if(!composing && commit392.Length>0){
                early392=insert=commit392;
                commit392="";
            }
            bool unicodeKey=ev.type==EventType.KeyDown && ev.character>=128 && !char.IsControl(ev.character) && !char.IsSurrogate(ev.character);
            if(unicodeKey){
                if(early392.Length>0 && early392[0]==ev.character)early392=early392.Substring(1);
                else insert+=ev.character;
                imeFrame=Time.frameCount;
            }
            GUI.SetNextControlName(Composer);
            if(chatEditor==null){
                if(unicodeKey || enter)ev.Use();
                if(insert.Length>0)draft=Insert392(draft,null,insert);
                string raw=GUI.TextField(box,draft,PairProtocol.ChatLimit,chatStyle);
                GUI.FocusControl(Composer);
                if(Event.current.type==EventType.Repaint)AnchorIme(box,chatStyle.GetCursorPixelPosition(box,new GUIContent(raw),raw.Length).x);
                return raw;
            }
            // Allocate the same editor as on repaint before consuming a committed key.
            composerId=GUIUtility.GetControlID(FocusType.Keyboard,box);
            if(unicodeKey || enter || (composing && ev.type==EventType.KeyDown))ev.Use();
            if(focusDraft || GUIUtility.keyboardControl!=composerId)GUIUtility.keyboardControl=composerId;
            var editor=(TextEditor)GUIUtility.GetStateObject(typeof(TextEditor),composerId);
            // OnFocus selects everything. Finish that transition before restoring
            // the selection and applying the next committed word.
            editor.position=box;editor.style=chatStyle;editor.controlID=composerId;
            editor.text=draft;editor.DetectFocusChange();
            if(caretDraft112!=draft)caret112=selection112=draft.Length;
            editor.cursorIndex=caret112;editor.selectIndex=selection112;
            if(insert.Length>0)draft=Insert392(draft,editor,insert);
            var content=new GUIContent(draft);
            chatEditor(box,composerId,content,false,PairProtocol.ChatLimit,chatStyle);
            caretDraft112=content.text;
            caret112=editor.cursorIndex;selection112=editor.selectIndex;
            if(Event.current.type==EventType.Repaint){
                var caret=chatStyle.GetCursorPixelPosition(box,content,Mathf.Clamp(editor.cursorIndex,0,content.text.Length));
                float x=Mathf.Clamp(caret.x-editor.scrollOffset.x,box.x+8,box.xMax-8);
                AnchorIme(box,x);
                focusDraft=false;
            }
            return content.text;
        }
        private string lastComposition;
        private void AnchorIme(Rect box,float x){
            var pos=GUIUtility.GUIToScreenPoint(new Vector2(Mathf.Clamp(x,box.x+8,box.xMax-8),box.center.y+12));
            Input.compositionCursorPos=pos;
            string text=Input.compositionString;
            if(Application.isFocused)CandidateWindow.Position(pos,false,24*zoom,focusDraft || lastComposition!=text);
            else CandidateWindow.Position(Vector2.zero,true);
            lastComposition=text;
        }
        private bool focusDraft,typing,authorityTab,quickChat,noticeHistory;
        private Rect transcript;
        private RoomChat visibleRoom;
        private float noteUntil;
        private string note;
        private Vector2 storyScroll;
        private Rect pane,launcher,toast;
        // Keep the menu layout independent of the colony HUD. Both use logical
        // IMGUI units and normalized travel so resizing does not strand a handle.
        private sealed class DockLayout {
            internal Vector2? Dock,Panel;
        }
        private readonly DockLayout menuLayout=new DockLayout(),colonyLayout=new DockLayout();
        private Vector2 grabOffset;
        private bool dragDock,dragPanel;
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
                shields=new RectTransform[7];
                for(int i=0;i<shields.Length;i++){
                    var o=new GameObject("Panel hit area",typeof(RectTransform),typeof(UnityEngine.UI.Image));
                    var rt=(RectTransform)o.transform;rt.SetParent(layer.transform,false);
                    rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
                    o.GetComponent<UnityEngine.UI.Image>().color=Color.clear;
                    shields[i]=rt;
                }
            }
            SizeShield(shields[5],draftRoom392!=null?grip392:default(Rect));
            SizeShield(shields[6],open392?box392:default(Rect));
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
                    if(!(ui.draftRoom392!=null && (ui.grip392.Contains(at) || ui.open392 && ui.box392.Contains(at))) && !(ui.quickChat && ui.transcript.Contains(at)) && !ui.launcher.Contains(at) && !ui.toast.Contains(at) && !(ui.expanded && ui.pane.Contains(at)))return true;
                }else if(!ui.typing && !(NativeMod.SubscriptionAvailable &&
                    (__0==(KKeyCode)KeyCode.Return || __0==(KKeyCode)KeyCode.KeypadEnter) && ChatKey()))return true;
                __result=false;return false;
            }
        }
        private void EditMode(bool active){
            if(active==typing)return;
            if(active){oldIme=Input.imeCompositionMode;Input.imeCompositionMode=IMECompositionMode.On;}
            else {CandidateWindow.Position(Vector2.zero,true);Input.imeCompositionMode=oldIme;composing=false;}
            typing=active;
        }
        private void LeaveField(){
            if(typing){
                if(composerId!=0 && GUIUtility.keyboardControl==composerId)GUIUtility.keyboardControl=0;
                GUI.FocusControl(null);
            }
            composerId=0;imeFrame=-100;caretDraft112=null;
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
                    case "改派归属":fullText="星球和火箭改派只需房主及交接双方在线并暂停。";break;
                    case "一键重连":fullText="按当前存档和上次的联机方式恢复连接，无需重新分配星球。";break;
                    case "重建交割关系":fullText=LocaleGT.T("只重建你和一名队友的交割记录。双方同意后，旧的在途交割不再发送。");break;
                    case "导出连接诊断":fullText="将本次连接记录保存到桌面。不会自动发送。";break;
                    case "请求协作":fullText="邀请在线队友来本星球建设。各自接受后获得 30 分钟权限。";break;
                    case "结束协作":fullText="收回本星球所有协作权限。已放置的工单保留。";break;
                    case "标记":fullText="单击标点 · 长按拖动框选 · 右键取消";break;
                    case "网络忙时降频 · 开":case "网络忙时降频 · 关":
                        fullText="网络变慢时，降低复制人动画帧率，优先刷新正在看的星球。不会改变游戏倍速或手动订阅。";break;
                    case "导出提示词":fullText="将只读排查说明保存到诊断目录并复制到剪贴板。粘贴给本机智能体即可，不自动上传日志。";break;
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
        private readonly Vector3[] materialCorners=new Vector3[4];
        private float BuildPanelRight(){
            var screen=PlanScreen.Instance==null?null:PlanScreen.Instance.ProductInfoScreen;
            var panel=screen==null?null:screen.materialSelectionPanel;
            if(panel==null || !panel.gameObject.activeInHierarchy)return 428f;
            var rect=panel.transform as RectTransform;
            if(rect==null)return 428f;
            rect.GetWorldCorners(materialCorners);
            var canvas=panel.GetComponentInParent<Canvas>();
            var cam=canvas==null || canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            float edge=RectTransformUtility.WorldToScreenPoint(cam,materialCorners[2]).x/zoom;
            return edge>0 && edge<Screen.width/zoom?Mathf.Max(428f,edge+12f):580f;
        }
        private void PlaceDock(float w,float h,float width,bool colony){
            var layout=colony?colonyLayout:menuLayout;
            float right=w-width-10,top=colony?268:6,bottom=h-(colony?128:46);
            var ev=Event.current;
            if(dragDock || dragPanel){
                if(ev.rawType==EventType.MouseUp || ev.rawType==EventType.MouseDown ||
                   ev.type==EventType.Ignore || (!expanded && dragPanel))dragDock=dragPanel=false;
                if(ev.type==EventType.MouseUp && ev.button==0)ev.Use();
            }
            if((dragDock || dragPanel) && ev.type==EventType.MouseDrag && ev.button==0){
                var p=ev.mousePosition-grabOffset;
                if(dragDock)layout.Dock=new Vector2(Mathf.InverseLerp(10,right,p.x),Mathf.InverseLerp(top,bottom,p.y));
                else layout.Panel=new Vector2(Mathf.InverseLerp(6,w-548,p.x),Mathf.InverseLerp(6,h-540,p.y));
                ev.Use();
            }
            float x=colony?12:w*.022f,y=colony?bottom:h*.73f;
            if(layout.Dock.HasValue){
                var pos=layout.Dock.Value;
                x=Mathf.Lerp(10,right,pos.x);y=Mathf.Lerp(top,bottom,pos.y);
            }
            if(colony && !dragDock && (NativeMod.FleetOpen || (PlanScreen.Instance!=null &&
                PlanScreen.Instance.ActiveCategoryToggleInfo!=null)))x=Mathf.Min(right,Mathf.Max(x,BuildPanelRight()));
            launcher=new Rect(x,y,width,40);
            pane=colony?new Rect((w-542)*.5f,(h-534)*.5f,542,534):
                new Rect(Mathf.Clamp(x,6,w-548),Mathf.Clamp(y-542,6,h-540),542,534);
            if(layout.Panel.HasValue){
                var pos=layout.Panel.Value;
                pane.position=new Vector2(Mathf.Lerp(6,w-548,pos.x),Mathf.Lerp(6,h-540,pos.y));
            }else if(!colony && layout.Dock.HasValue && pane.Overlaps(launcher)){
                if(launcher.yMax+8<=h-540)pane.y=launcher.yMax+8;
                else if(launcher.xMax+8<=w-548)pane.x=launcher.xMax+8;
                else if(launcher.x>=556)pane.x=launcher.x-550;
            }
            if(expanded && !dragDock && pane.Overlaps(launcher))
                launcher.y=pane.yMax+44<=h-6?pane.yMax+4:pane.y-44;
            if(ev.type!=EventType.MouseDown || ev.button!=0 ||
                (draftRoom392!=null && grip392.Contains(ev.mousePosition)))return;
            if(new Rect(launcher.x,launcher.y,24,40).Contains(ev.mousePosition)){
                dragDock=ev.clickCount<2;
                if(!dragDock)layout.Dock=null;
                grabOffset=ev.mousePosition-launcher.position;ev.Use();
            }else if(expanded && new Rect(pane.x+2,pane.y+2,494,39).Contains(ev.mousePosition)){
                // Save/reconnect and assignment actions can occupy the title bar.
                float localX=ev.mousePosition.x-pane.x;
                if((NativeMod.SaveInvitation || colony && !NativeMod.FourSave) && localX<200)return;
                if(colony && showAssignment && localX>=194 && localX<354)return;
                dragPanel=ev.clickCount<2;
                if(!dragPanel)layout.Panel=null;
                grabOffset=ev.mousePosition-pane.position;ev.Use();
            }
        }
        private readonly GUIContent dockMeasure=new GUIContent();
        private float DockWidth(string value,int size,bool bold=false){
            label.fontSize=size;label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            dockMeasure.text=value;
            return Mathf.Ceil(label.CalcSize(dockMeasure).x)+2;
        }
        private void DockStatus(Rect launch,RoomChat room,bool readOnly,string state){
            Bars(launch.x+7,launch.y+11,room);
            string title=LocaleGT.T(readOnly?(NativeMod.Assisting()?"协作":"只读"):"联机");
            state=LocaleGT.T(state);
            float x=launch.x+27,space=launch.width-31,titleWidth=DockWidth(title,15,true);
            // Keep short labels and latency on one line. Stack longer translated
            // states inside the same button without taking space from chat or pin.
            bool stack=titleWidth+5+DockWidth(state,14)>space;
            Text(new Rect(x,launch.y,stack?space:titleWidth,stack?19:40),title,readOnly?amber:light,15,TextAnchor.MiddleCenter,true,false);
            float offset=stack?0:titleWidth+5;
            Text(new Rect(x+offset,launch.y+(stack?19:0),space-offset,stack?19:40),state,SignalColor(room),14,TextAnchor.MiddleCenter,false,false);
        }
        // The transcript is paint only. No transparent raycaster or GUI buttons
        // over the map. The player may still select a cell through any line.
        private float ChatTop(RoomChat room){
            return launcher.y-4-(room==null?0:24*Math.Max(1,Math.Min(3,room.Lines.Count))+6);
        }
        private void RecentChat(RoomChat room){
            if(Event.current.type!=EventType.Repaint)return;
            float x=launcher.x,y=ChatTop(room),width=launcher.width;
            var hint=room==draftRoom392?null:NativeMod.HudMessage;
            if(room!=null && room!=draftRoom392 && NativeMod.SafetyReason==null && !NativeMod.HasRetry){
                if(room.InHistory(hint))hint=null;
                hint=room.Toast??hint;
            }
            if(!string.IsNullOrEmpty(hint) && !NativeMod.SaveInvitation){
                Block(new Rect(x,y-48,width,44),new Color32(43,43,56,183));
                Text(new Rect(x+8,y-48,width-16,44),hint,amber,13);
            }
            if(room==null)return;
            int count=Math.Min(3,room.Lines.Count);
            float height=24*Math.Max(1,count)+6;
            var area=new Rect(x,y,width,height);
            var old=GUI.color;
            bool hovering=area.Contains(Event.current.mousePosition);
            if(hovering)GUI.color=new Color(old.r,old.g,old.b,.24f);
            try{
                Block(area,new Color32(33,35,46,hovering?(byte)20:(byte)68));
                if(count==0)Text(new Rect(x+10,y,width-20,height),"按 Enter 输入消息",muted,14);
                for(int i=0;i<count;i++){
                    var line=room.Lines[room.Lines.Count-count+i];
                    float top=y+3+i*24;
                    string speaker=!line.Mine && line.PlayerIndex<0 && line.Seat==null?LocaleGT.T(room.Host?"好友":"房主"):Speaker(room,line,5);
                    string stamp=line.Mine && line.Id>room.Ack?LocaleGT.T("发送中"):line.Time;
                    float nameWidth=Mathf.Min(72,DockWidth(speaker,13,true)),stampWidth=Mathf.Min(54,DockWidth(stamp,12));
                    float start=x+13+nameWidth,end=area.xMax-8-stampWidth;
                    Text(new Rect(x+8,top,nameWidth,24),speaker,SpeakerColor(line),13,TextAnchor.MiddleLeft,true,false);
                    Text(new Rect(start,top,end-start-5,24),line.Text,light,14,TextAnchor.MiddleLeft,false,false);
                    Text(new Rect(end,top,stampWidth,24),stamp,muted,12,TextAnchor.MiddleRight,false,false);
                }
            }finally{GUI.color=old;}
        }
        private string Speaker(RoomChat room,RoomChat.Line line,int max){
            return line.Mine?LocaleGT.T("我"):line.PlayerIndex>=0?NativeMod.Player(line.PlayerIndex,max):line.Seat??(room.Host?"好友":"房主");
        }
        private Color SpeakerColor(RoomChat.Line line){
            return line.Mine?(NativeMod.FourMarker==null?mint:SeatColor(NativeMod.FourMarker.FourSeat)):line.PlayerIndex>=0?SeatColor(line.PlayerIndex):amber;
        }
        private void Dash(RoomChat room,float w,float h){
            if(!quickChat)noticeHistory=false;
            int unread=room==null?0:room.Unread;
            bool recover=!NativeMod.FourSave && NativeMod.CanReconnect && !working;
            bool colony=NativeMod.InColony;
            bool readOnly=colony && NativeMod.ViewingPeer;
            const float grip=24;
            float chatWidth=room==null?0:colony?62:80;
            float pinWidth=room!=null && colony?48:0;
            float reconnectWidth=recover && room==null?98:0;
            float width=room!=null || recover?282:NativeMod.SaveInvitation?259:184+grip;
            PlaceDock(w,h,width,colony);
            // A route change can hide the composer before its usual close event.
            bool draft=room!=null && room==draftRoom392;
            if((colony || draft) && !expanded && !quickChat && typing)LeaveField();
            bool openKey=room!=null && (draft || colony && !expanded) && !quickChat && Event.current.type==EventType.KeyDown && !TextInputActive() &&
                (Event.current.keyCode==KeyCode.Return || Event.current.keyCode==KeyCode.KeypadEnter) && !typing;
            if(openKey){expanded=false;quickChat=focusDraft=true;EditMode(true);room.Follow=true;Event.current.Use();}
            if(quickChat && (room==null || (!colony && !draft) || expanded ||
                (Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape && !composing))){
                quickChat=false;LeaveField();
                if(Event.current.type==EventType.KeyDown)Event.current.Use();
            }
            if(expanded && Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape && !composing){
                if(!typing){if(tcpForm!=0)ClearTcp();else expanded=false;}
                LeaveField();Event.current.Use();
            }
            if((typing || (quickChat && noticeHistory)) && Event.current.type==EventType.MouseDown &&
               !(quickChat?transcript:pane).Contains(Event.current.mousePosition) && !launcher.Contains(Event.current.mousePosition)){
                quickChat=false;LeaveField();
            }
            DockGrip396(launcher);
            var launch=launcher;launch.xMin+=grip;
            launch.width-=chatWidth+reconnectWidth+(pinWidth>0?pinWidth+2:0);
            var state=NativeMod.FourSave?(NativeMod.FourActive?(room!=null && room.Online?room.Ping:"等待队友"):"本地离线"):
                NativeMod.HasRetry?"自动重连中":room!=null?room.Ping:recover?"未配对":NativeMod.FourGuest?NativeMod.GuestDelay:HasLobby?"房间中":"多人游戏";
            if(Hit(launch,"",tile,light)){
                quickChat=false;expanded=!expanded;LeaveField();
            }
            if(NativeMod.SafetyReason!=null || IncomingRebuild372(false)>=0)state="待处理";
            DockStatus(launch,room,readOnly,draft?SetupDelay396(room):state);
            if(reconnectWidth>0 && Hit(new Rect(launch.xMax,launch.y,reconnectWidth,40),"一键重连",mint,ink))ReconnectButton();
            if(room!=null && Hit(new Rect(launch.xMax,launch.y,chatWidth,40),unread>0?"聊天 "+unread:"聊天",unread>0?mint:tile,unread>0?ink:light)){
                if(quickChat){quickChat=false;LeaveField();}
                else{expanded=false;quickChat=focusDraft=true;records=false;showFriends=false;room.Follow=true;}
            }
            if(pinWidth>0 && Hit(new Rect(launcher.xMax-pinWidth,launch.y,pinWidth,40),"标记",tile,light,15)){
                expanded=false;BeginPin(room);
            }
            toast=default(Rect);
            if(quickChat && room!=null){
                transcript=new Rect(Mathf.Clamp(launcher.x,6,w-548),Mathf.Clamp(launcher.y-400,6,h-407),542,395);
                Transcript374(room,transcript);
                return;
            }
            if(!expanded && (colony || draft))RecentChat(room);
            if(NativeMod.SaveInvitation && !expanded){
                toast=new Rect(launcher.x,ChatTop(room)-40,launcher.width,36);
                if(Hit(toast,NativeMod.UpgradeInvitation?"保留双人档   ·   同意升级多人":"房主请求共同保存   ·   同意并保存",mint,ink,14))NativeMod.QueuePoint();
            }
            if(!expanded){CloseOutlet142();inspectPublic392=null;CloseRebuild372();hiddenSafety=confirmGoods=hiddenReview=confirmReview=null;deferredReviews370.Clear();safetyScroll=Vector2.zero;diagnosticOpen=false;LeaveField();ClearTcp();return;}
            if(room==null)quickChat=authorityTab=false;
            GUI.BeginGroup(pane);
            try{
                bool front=Game.Instance==null && room==null && !NativeMod.FourSave && !NativeMod.FourActive &&
                    !NativeMod.HasOpeningTcp && !NativeMod.PairConfigured && !HasLobby && !working && !recover;
                WindowTitle(front?"联机游戏":NativeMod.IsLocalPair || NativeMod.FourActive || NativeMod.FourSave || steamFour?"多人联机":"联机游戏");
                if(!colony && !NativeMod.SaveInvitation)DockGrip396(new Rect(10,2,24,40),true);
                if(diagnosticOpen){DiagnosticPanel();return;}
                if(RebuildPanel372())return;
                if(SafetyPanel())return;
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
                Band(154,"公共剧情","个人奖励独立");
                TeamRow368(marker);
                int h=NativeMod.StoryHeight();
                if(h>0){
                    storyScroll=GUI.BeginScrollView(new Rect(16,241,510,184),storyScroll,new Rect(0,0,482,h+3));
                    NativeMod.DrawStories(new Rect(0,-184,482,h));GUI.EndScrollView();
                }else Text(new Rect(28,251,480,50),"暂无公共剧情",muted,16,TextAnchor.MiddleCenter);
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
            string desc=room==null? "ONI "+NativeMod.BuildLabel+"  ·  "+NativeMod.ContentLabel:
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
        private readonly float[] noticeHeights=new float[RoomChat.NoticeLimit];
        private void DrawNotices(RoomChat room){
            const float view=305;
            Block(new Rect(16,136,510,view),well);
            float total=6;
            for(int i=0;i<room.Notices.Count;i++){
                string text=LocaleGT.T(room.Notices[i].Text);
                noticeHeights[i]=Math.Max(22,Mathf.Ceil(body.CalcHeight(new GUIContent(text),443)))+36;
                total+=noticeHeights[i]+6;
            }
            if(room.Notices.Count==0)Text(new Rect(25,224,492,65),"本次联机暂无通知",muted,15,TextAnchor.MiddleCenter);
            room.NoticeScroll=GUI.BeginScrollView(new Rect(16,136,510,view),room.NoticeScroll,new Rect(0,0,480,Math.Max(total,view)));
            try{
                float y=6;
                for(int i=0;i<room.Notices.Count;i++){
                    var line=room.Notices[i];
                    float hh=noticeHeights[i];
                    if(y+hh>=room.NoticeScroll.y && y<=room.NoticeScroll.y+view){
                        Block(new Rect(7,y,475,hh),ink);
                        Block(new Rect(7,y,3,hh),pink);
                        string heading=LocaleGT.T(line.Seat??"联机通知");
                        if(line.PlayerIndex>=0)heading+="  ·  "+NativeMod.Player(line.PlayerIndex,15);
                        if(line.Repeats>1)heading+="  ×"+line.Repeats;
                        Text(new Rect(21,y+2,352,24),heading,pink,14,TextAnchor.MiddleLeft,true,false);
                        Text(new Rect(374,y+2,93,24),line.Time,muted,13,TextAnchor.MiddleRight,false,false);
                        GUI.Label(new Rect(21,y+26,443,hh-30),LocaleGT.T(line.Text),body);
                    }
                    y+=hh+6;
                }
            }finally{GUI.EndScrollView();}
            Text(new Rect(24,447,488,34),"仅保留本次联机最近 100 条通知",muted,13);
        }
        private void Transcript374(RoomChat room,Rect bounds){
            Block(bounds,new Color32(32,34,46,246));
            var save=pane;
            pane=new Rect(bounds.x,bounds.y-96,542,491);
            GUI.BeginGroup(pane);
            try{DrawChat(room);}finally{GUI.EndGroup();pane=save;}
        }
        private void DrawChat(RoomChat room){
            Band(100,noticeHistory?"通知历史":room.Broadcast!=null?"房间聊天":"双人聊天","");
            if(room!=draftRoom392 && Hit(new Rect(394,102,126,28),noticeHistory?"返回聊天":"通知历史",noticeHistory?plum:tile,light,14)){
                noticeHistory=!noticeHistory;
                if(noticeHistory){LeaveField();room.NoticeScroll=Vector2.zero;}
                else{focusDraft=true;EditMode(true);}
            }
            if(noticeHistory){DrawNotices(room);return;}
            var action=room!=draftRoom392 && room.Broadcast!=null && room.Ready?NativeMod.AssistAction:null;
            if(action!=null && Hit(new Rect(146,102,116,28),action,tile,light,14))
                NativeMod.AssistanceInput(room,action=="请求协作"?"/assist":action=="退出协作"?"/leaveassist":"/endassist");
            float start=action!=null?267:150;
            Text(new Rect(start,100,384-start,32),room.Ready?(room==draftRoom392?"已连接":NativeMod.PeerMode?"好友直连":room.Ping):"等待好友连接",muted,13,TextAnchor.MiddleRight);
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
                    Text(new Rect(x+11,y+3,424,22),Speaker(room,line,14)+"      "+line.Time,SpeakerColor(line),14,TextAnchor.MiddleLeft,false,false);
                    if(line.Mine)Text(new Rect(x+342,y+3,103,22),line.Id<=room.Ack?(room.Broadcast==null?"已送达":"已发送"):"发送中",muted,12,TextAnchor.MiddleRight);
                    var area=new Rect(x+11,y+24,434,hh-26);
                    GUI.Label(area,line.Text,body);
                }
                y+=hh+5;
            }
            GUI.EndScrollView();
            room.Follow=room.Scroll.y>=end-3;
            if(room.Follow)room.Unread=0;
            if(!room.Follow && Hit(new Rect(363,354,137,30),room.Unread==0?"回到最新":room.Unread+" 条新消息",mint,ink,13))room.Follow=true;
            var e=Event.current;
            composing=!string.IsNullOrEmpty(Input.compositionString);
            CheckCommit392();
            if(composing)imeFrame=Time.frameCount;
            bool enter=e.type==EventType.KeyDown && (e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter);
            bool send=typing && enter && !composing && Time.frameCount-imeFrame>1;
            var box=new Rect(16,403,418,42);
            string text=ReadDraft(box,room.Draft,enter);
            if(text!=room.Draft){room.Draft=text;room.Error=null;}
            bool ok=room.Ready && PairProtocol.ValidMessage(room.Draft);
            bool click=Hit(new Rect(442,403,84,42),"发送",ok?mint:tile,ok?ink:muted);
            if((click && !composing && commit392.Length==0 || send) && !string.IsNullOrWhiteSpace(room.Draft)){
                room.Submit();GUI.FocusControl(null);focusDraft=true;
                if(room.Draft.Length==0){
                    if(chatEditor!=null && composerId!=0){
                        var editor=(TextEditor)GUIUtility.GetStateObject(typeof(TextEditor),composerId);
                        editor.cursorIndex=editor.selectIndex=0;
                    }
                    if(open392){open392=false;LeaveField();}
                    if(quickChat){quickChat=false;LeaveField();}
                }
            }
            Text(new Rect(18,452,418,36),room.Moving?"交接完成后自动发送队列中的消息":room.Error??"Enter 发送     Esc 退出输入     仅保留最近 60 条",room.Error==null?muted:amber,13);
            Text(new Rect(436,452,89,36),room.Draft.Length+" / "+PairProtocol.ChatLimit,muted,13,TextAnchor.MiddleRight);
        }
        private string confirmGoods;
        private bool dropGoods,rememberGoods;
        private void GoodsReview(string issue,string token){
            bool ready=NativeMod.CanRetryLane;
            int good=NativeMod.GoodRows,bad=NativeMod.BadRows;
            bool confirm=confirmGoods!=null && confirmGoods==token;
            Band(63,confirm?(dropGoods?"确认删除货物":"确认接收并暂存"):"交割需要处理","其他连接继续");
            Block(new Rect(16,114,510,122),well);
            string title=LocaleGT.T("正常")+" "+good+"   ·   "+LocaleGT.T("异常")+" "+bad+"   ·   "+LocaleGT.T("合计")+" "+(good+bad);
            Text(new Rect(29,120,480,30),title,light,16);
            string detail=LocaleGT.T(issue);
            float height=Mathf.Max(70,Mathf.Ceil(detail.Length/26f)*22+22);
            safetyScroll=GUI.BeginScrollView(new Rect(24,155,490,75),safetyScroll,new Rect(0,0,462,height));
            Text(new Rect(4,0,455,height),detail,amber,15,TextAnchor.UpperLeft);
            GUI.EndScrollView();
            if(confirm){
                Text(new Rect(25,237,490,55),dropGoods?"将丢弃整笔货物，包括可接收的物品。双方均不保留这笔货物，无法撤销。":"正常物品立即接收，异常组连同内部物品原样暂存。补齐模组后读档自动还原。",amber,14);
                if(Hit(new Rect(16,295,510,34),(rememberGoods?"[√] ":"[  ] ")+LocaleGT.T(dropGoods?"本次连接，同一玩家整批货物相同时自动删除":"本次连接，同一玩家同类异常自动暂存"),rememberGoods?plum:tile,light,14))rememberGoods=!rememberGoods;
                if(KeyButton(new Rect(16,337,248,45),"返回",true))confirmGoods=null;
                if(KeyButton(new Rect(273,337,253,45),dropGoods?"确认删除整笔货物":"确认接收并保留",ready,true)){
                    if(NativeMod.DecideGoods(token,dropGoods,rememberGoods))confirmGoods=null;
                }
            }else{
                Text(new Rect(25,241,490,89),good>0?"继续将接收全部货物，无法还原的物品暂存到本地存档。删除会丢弃整笔货物。两项都需确认。":"所有物品暂时无法还原。继续可将整笔货物原样存入本地存档。删除会丢弃整笔货物。",light,15);
                if(KeyButton(new Rect(16,337,122,45),"重试",ready,true))NativeMod.RetryLane(issue);
                if(KeyButton(new Rect(145,337,122,45),"继续",ready)){confirmGoods=token;rememberGoods=false;dropGoods=false;}
                if(KeyButton(new Rect(274,337,122,45),"搁置")){
                    if(ready && NativeMod.QueueGoods(token))confirmGoods=null;
                    else {hiddenSafety=token;DeferReview370(token);}
                }
                if(KeyButton(new Rect(403,337,123,45),"删除",ready)){confirmGoods=token;rememberGoods=false;dropGoods=true;}
            }
            Text(new Rect(20,395,505,45),confirm && rememberGoods?"可在「更多」中清除自动处理规则。断开后自动清除。":ready?"搁置将整批保存到「更多」，签收后可继续下一笔。":"正在核对。此时搁置只隐藏提醒，货物不会签收。",muted,14);
            if(!confirm && NativeMod.SafetyLane && KeyButton(new Rect(16,449,224,36),"重建交割关系"))OpenRebuild372(NativeMod.ReviewSeat372);
            ExportButton();
        }
        private string hiddenSafety;
        private Vector2 safetyScroll;
        private string confirmReview,hiddenReview;
        private bool removeReview,rememberReview;
        private readonly HashSet<string> deferredReviews370=new HashSet<string>();
        private void DeferReview370(string token){
            if(token!=null)deferredReviews370.Add(token);
            NativeMod.DeferLane();safetyScroll=Vector2.zero;
        }
        private void ReviewActions(string issue,bool lane,bool local=false){
            bool ledger=lane && NativeMod.HasLedgerIssue;
            bool frame=lane && !ledger && NativeMod.HasFrame;
            string key=lane?NativeMod.FrameToken:(local?"init:":"notice:")+issue;
            if(confirmReview!=key)confirmReview=null;
            bool confirm=key!=null && confirmReview==key;
            bool ready=!lane || NativeMod.CanRetryLane;
            string info=frame?"数据不完整。继续将保存本地残片，删除只丢弃残片。双方仍按原编号核对，不会直接签收。":
                lane?"当前没有可签收的完整货物。继续将恢复核对，删除只清除本次错误记录。人员、载具和原交割均保留。":
                "重试将重新核对或返回连接选项。继续保留本地进度，删除只清除这条提醒。不会改写存档或确认未知归属。";
            if(confirm){
                info=frame?(removeReview?"确认删除这份残片？原交割仍待核对，不会删除发送方的物资。":"确认保存收到的原始残片并恢复通信？残片仅供排查，无法代替完整货物。"):
                     lane?(removeReview?"确认删除错误记录？原交割仍保留，下一次核对失败时会再次提醒。":"确认继续核对原交割？未保存的内容不会签收，异常仍存在时将再次提醒。"):
                     (removeReview?"确认删除这条提醒？不会删除存档或跳过身份与归属核对。":"确认继续本地游戏？已连接的玩家不受影响，未通过核对的操作仍待处理。");
            }
            if(ledger){
                info=!confirm?"重试重新核对原记录。继续将先归档原始数据，再按双方当前进度核对。搁置和删除都不会丢弃货物。":
                    removeReview?"确认清除这次提醒？原记录和未签收内容保留，重新打开面板可再次核对。":
                    "确认归档后继续？无法核实的旧交割将停发，不会自动到账。需要恢复原交割时，请先读匹配的存档。";
            }
            Text(new Rect(22,242,500,confirm && frame?52:85),info,confirm?amber:light,14);
            if(confirm){
                if(frame && Hit(new Rect(16,297,510,34),(rememberReview?"[√] ":"[  ] ")+LocaleGT.T("本次连接对该玩家完全相同的残片沿用此选择"),rememberReview?plum:tile,light,14))rememberReview=!rememberReview;
                if(KeyButton(new Rect(16,337,248,45),"返回",true))confirmReview=null;
                if(KeyButton(new Rect(273,337,253,45),removeReview?"确认删除":"确认继续",ready,true)){
                    if(lane && !NativeMod.ResolveFrame(key,removeReview,rememberReview))return;
                    if(ledger && removeReview){hiddenReview=key;DeferReview370(key);}
                    if(!lane){
                        if(removeReview){
                            NativeMod.ClearNotice(issue);
                            if(fourError==issue)fourError="";
                            if(historyError==issue)historyError=null;
                        }
                        hiddenReview=key;
                        if(!removeReview)expanded=false;
                    }
                    confirmReview=null;rememberReview=false;
                }
            }else{
                if(KeyButton(new Rect(16,337,122,45),"重试",ready,true)){
                    if(lane)NativeMod.RetryLane(issue);
                    else if(local)NativeMod.RecheckLocal();
                    else{
                        hiddenReview=key;pairPage=2;fourLink=true;fourHistoryPage=showFourStories=showAssignment=records=false;
                        try{
                            if(NativeMod.FourActive && NativeMod.RetryPreparation(issue))return;
                            if(NativeMod.NeedsRecovery && NativeMod.FourActive){
                                fourLink=false;fourHistoryPage=true;safeList=null;
                                if(NativeMod.FourHost && !NativeMod.FourRescuing)NativeMod.FourGroup(false);
                            }else if(NativeMod.FourSave && !NativeMod.FourActive && !NativeMod.FourRetrying)NativeMod.RetryFour(this);
                            else if(NativeMod.CanReconnect)NativeMod.QuickReconnect(this);
                            else if(NativeMod.FourActive)NativeMod.RefreshFour();
                        }catch(Exception ex){hiddenReview=null;NativeMod.SafetyAlert(ex.GetBaseException().Message);}
                    }
                    safetyScroll=Vector2.zero;
                }
                if(KeyButton(new Rect(145,337,122,45),"继续",ready)){confirmReview=key;rememberReview=false;removeReview=false;}
                if(KeyButton(new Rect(274,337,122,45),"搁置")){
                    hiddenReview=key;
                    if(lane)DeferReview370(key);else NativeMod.DeferNotice(issue);
                    if(local)expanded=false;
                }
                if(KeyButton(new Rect(403,337,123,45),"删除",ready)){confirmReview=key;rememberReview=false;removeReview=true;}
            }
            if(!ready)Text(new Rect(18,439,345,48),"请等待连接和存档核对完成",amber,14);
        }
        private bool SafetyPanel(){
            // A deferred lane must not conceal another player's newly arrived issue.
            for(int i=0;i<4 && NativeMod.SafetyLane && deferredReviews370.Contains(NativeMod.GoodsToken??NativeMod.FrameToken);i++)
                NativeMod.DeferLane();
            var issue=NativeMod.SafetyReason;
            string token=NativeMod.GoodsToken;
            if(token!=confirmGoods)confirmGoods=null;
            if(string.IsNullOrEmpty(issue)){hiddenSafety=null;confirmReview=null;hiddenReview=null;deferredReviews370.Clear();return false;}
            if(NativeMod.SafetyLane && deferredReviews370.Contains(token??NativeMod.FrameToken))return false;
            if(token!=null){
                confirmReview=null;
                if(hiddenSafety==token)return false;
                GoodsReview(issue,token);return true;
            }
            bool lane=NativeMod.SafetyLane;
            if(hiddenReview==(lane?NativeMod.FrameToken:"notice:"+issue))return false;
            Band(63,lane?"交割需要处理":"联机核对提醒",lane?"其他连接继续":"请核对后再继续");
            Block(new Rect(16,114,510,124),well);
            string detail=LocaleGT.T(issue);
            float height=Mathf.Max(110,Mathf.Ceil(detail.Length/26f)*23+40);
            safetyScroll=GUI.BeginScrollView(new Rect(22,119,498,114),safetyScroll,new Rect(0,0,470,height));
            Text(new Rect(6,0,459,height),detail,amber,16,TextAnchor.UpperLeft);
            GUI.EndScrollView();
            ReviewActions(issue,lane);
            bool rebuild=lane && confirmReview==null && NativeMod.ReviewSeat372>=0;
            if(rebuild && KeyButton(new Rect(275,395,251,42),"重建交割关系"))OpenRebuild372(NativeMod.ReviewSeat372);
            if(KeyButton(new Rect(16,395,rebuild?251:510,42),"查看存档与恢复",NativeMod.FourSave || (!NativeMod.FourActive && !HasLobby && !working))){
                hiddenReview=lane?NativeMod.FrameToken:"notice:"+issue;ClearTcp();showFriends=false;fourHistoryPage=records=true;fourLink=showFourStories=showAssignment=false;
                choice=historyError=null;safeList=null;
            }
            if(!lane || NativeMod.CanRetryLane)Text(new Rect(20,445,350,47),"重新打开联机面板可再次处理",muted,14);
            ExportButton();return true;
        }
        internal void CloseBuildPanel(){expanded=false;}
        private RoomChat draftRoom392;
        private void DockGrip396(Rect r,bool title=false){
            if(!title)Block(new Rect(r.x,r.y,24,40),tile);
            for(int i=0;i<3;i++)Block(new Rect(r.x+6,r.y+14+i*5,12,2),muted);
        }
        private static string SetupDelay396(RoomChat room){
            if(!room.Ready)return room.Ping;
            if(NativeMod.FourGuest)return NativeMod.GuestDelay;
            var host=NativeMod.Opening;
            int ping=0;
            if(host!=null && NativeMod.FourHost){
                for(int i=0;i<NativeMod.RoomSize-1 && i<NativeMod.LobbyPing.Length;i++)
                    if(host.HasSeat(i))ping=Math.Max(ping,NativeMod.LobbyPing[i]);
            }
            return ping>0?ping+" ms":room.Ping;
        }
        private Vector2? dock392;
        private Rect grip392,box392;
        private bool open392;
        private void OpeningChat392(RoomChat room){
            var ev=Event.current;
            float w=Screen.width/zoom,h=Screen.height/zoom;
            float width=Mathf.Clamp((w-h*1.06f)*.5f-16,196,232);
            var pos=new Rect(12,h-128,width,40);
            grip392=StartMap.FloatPanel(pos,ref dock392,724039,24);
            grip392.x=Mathf.Clamp(grip392.x,4,w-width-4);
            grip392.y=Mathf.Clamp(grip392.y,92,h-98);
            box392=new Rect(Mathf.Clamp(grip392.x,5,w-547),Mathf.Clamp(grip392.y-400,4,h-400),542,395);
            DockGrip396(grip392);
            var state396=new Rect(grip392.x+24,grip392.y,width-86,40);
            if(Hit(state396,"",tile,light)){
                StartMap.ToggleSetup396();
                if(open392){open392=false;LeaveField();}
            }
            DockStatus(state396,room,false,SetupDelay396(room));
            bool click=Hit(new Rect(grip392.xMax-62,grip392.y,62,40),room.Unread>0?"聊天 "+room.Unread:"聊天",
                room.Unread>0?mint:tile,room.Unread>0?ink:light);
            bool enter=ev.type==EventType.KeyDown && (ev.keyCode==KeyCode.Return || ev.keyCode==KeyCode.KeypadEnter);
            if(open392){
                if(click || ev.type==EventType.KeyDown && ev.keyCode==KeyCode.Escape && !composing ||
                    ev.type==EventType.MouseDown && !box392.Contains(ev.mousePosition) && !grip392.Contains(ev.mousePosition)){
                    if(ev.type==EventType.KeyDown)ev.Use();
                    open392=false;LeaveField();
                }
            }else if(click || enter && !TextInputActive() && !typing){
                if(enter)ev.Use();
                open392=focusDraft=true;noticeHistory=false;room.Follow=true;
            }
            if(open392)Transcript374(room,box392);
            else{
                var old=launcher;launcher=grip392;
                try{RecentChat(room);}finally{launcher=old;}
            }
        }
        private void Init392(){
            if(label!=null)return;
            label=new GUIStyle(GUI.skin.label){richText=false,wordWrap=true,clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0)};
            body=new GUIStyle(label){fontSize=16,alignment=TextAnchor.UpperLeft,padding=new RectOffset(1,1,0,0)};body.normal.textColor=light;
            field=new GUIStyle(GUI.skin.textField){richText=false,fontSize=16,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(9,9,3,3)};
        }
        private void OnGUI(){
            if(NativeMod.ClosingRoom)return;
            var draftChat=NativeMod.SetupChat392;
            if(draftRoom392!=draftChat){
                if(open392)LeaveField();
                open392=false;draftRoom392=draftChat;logRevision=-1;
            }
            if(NativeMod.CrewOpen388 || NativeMod.OpeningGui()){
                uiFrame=-10;zoom=1;
                if(draftChat!=null){
                    Init392();uiFrame=Time.frameCount;
                    if(quickChat){quickChat=false;LeaveField();}
                    OpeningChat392(draftChat);
                }else LeaveField();
                if(Event.current.type==EventType.Repaint){
                    zoom=1;Shield();
                    for(int i=0;i<3;i++)SizeShield(shields[i],default(Rect));
                }
                return;
            }
            StartMap.HeaderBounds=default(Rect);
            NativeMod.DrawMovie();
            var room=draftChat??NativeMod.Chat;
            if(room!=visibleRoom){
                if(visibleRoom!=null && visibleRoom.Pending>0){
                    note="连接已结束，未确认的消息不会自动重发";noteUntil=Time.realtimeSinceStartup+6;
                }
                visibleRoom=room;logRevision=-1;quickChat=false;LeaveField();
            }
            Init392();
            zoom=Mathf.Min(Mathf.Clamp(Screen.height/960f,1f,1.6f),Screen.height/720f,Screen.width/760f);
            if(zoom<=0)return;
            uiFrame=Time.frameCount;
            var previous=GUI.matrix;
            try{
                GUI.matrix=Matrix4x4.Scale(new Vector3(zoom,zoom,1));
                fullText=null;
                var dialog=new Rect((Screen.width/zoom-520)*.5f,(Screen.height/zoom-246)*.5f,520,246);
                if(NativeMod.BuildDialog(this,dialog,expanded) || NativeMod.ColonyDialog(this,dialog)){
                    if(Event.current.type==EventType.Repaint){Shield();SizeShield(shields[1],new Rect(0,0,Screen.width/zoom,Screen.height/zoom));}
                    return;
                }
                // The invitation lobby and the colony share one launcher. Only the
                // full-screen vanilla setup pages need a separate floating handle.
                if(open392){open392=false;LeaveField();}
                grip392=default(Rect);
                PickPin(room);PaintPin(room);if(choosing!=null)return;
                Dash(room,Screen.width/zoom,Screen.height/zoom);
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
