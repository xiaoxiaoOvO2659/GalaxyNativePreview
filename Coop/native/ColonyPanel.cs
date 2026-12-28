using System;
using System.Collections.Generic;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class SteamLobby {
    // IMGUI shares the stock destination window's colour hierarchy. Keep the
    // existing layout bounds so the uGUI shields continue matching all clicks.
    private readonly Color32 rim=new Color32(19,20,28,255), well=new Color32(35,37,49,255),
        plum=new Color32(135,65,96,255), focus=new Color32(160,73,111,255),
        pink=new Color32(245,185,214,255), slate=new Color32(76,82,104,255);
    private static readonly Color32[] playerTints={
        new Color32(139,226,211,255),new Color32(248,177,207,255),
        new Color32(142,207,255,255),new Color32(255,210,129,255),
        new Color32(200,177,255,255),new Color32(173,231,130,255),
        new Color32(255,157,138,255),new Color32(145,239,255,255)};
    internal static Color32 SeatColor(int i){
        if(i<0)return new Color32(189,196,210,255);
        if(i<playerTints.Length)return playerTints[i];
        return Color.HSVToRGB((i*.618034f)%1,.34f+(i%3)*.09f,.99f);
    }
    private float copyUntil;
    private string copyLabel;
    private void CopyValue(string value,string name){
        GUIUtility.systemCopyBuffer=value;copyLabel=name;copyUntil=Time.realtimeSinceStartup+2f;
    }
    private string CopyText(string name){return copyLabel==name && Time.realtimeSinceStartup<copyUntil?"已复制":name;}
    private void WindowTitle(string title){
        Block(new Rect(0,0,542,534),rim);
        Block(new Rect(2,2,538,530),ink);
        Block(new Rect(2,2,538,39),plum);
        Block(new Rect(3,3,536,1),new Color32(195,116,149,255));
        Block(new Rect(2,41,538,2),well);
        Text(new Rect(85,2,372,39),title,light,20,TextAnchor.MiddleCenter,true);
        Block(new Rect(2,503,538,29),well);
        Text(new Rect(16,503,222,29),"Galaxy Together  v"+PairProtocol.Release,light,14);
        Text(new Rect(230,503,294,29),SaveMode(),mint,14,TextAnchor.MiddleRight);
        if(Hit(new Rect(500,6,31,30),"×",plum,light,22)){expanded=false;LeaveField();}
    }
    private bool Page(Rect r,string name,bool active){
        bool hot=r.Contains(Event.current.mousePosition);
        Block(r,active?tile:hot?ink:well);
        Block(new Rect(r.x,r.y,r.width,active?3:1),active?pink:slate);
        Text(r,name,active?light:muted,15,TextAnchor.MiddleCenter,active);
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    private void Band(float y,string title,string detail){
        Block(new Rect(16,y,510,32),well);
        Text(new Rect(26,y,198,32),title,light,15,TextAnchor.MiddleLeft,true);
        Text(new Rect(224,y,291,32),detail,muted,13,TextAnchor.MiddleRight);
    }
    internal void SeatTag(int i,float x,float y,float width=122){
        Block(new Rect(x,y,width,27),well);
        Block(new Rect(x,y,3,27),SeatColor(i));
        Text(new Rect(x+4,y,width-6,27),NativeMod.Player(i,8),SeatColor(i),14,TextAnchor.MiddleCenter,true);
    }
    internal int Receiver374(int count,int chosen,ref Vector2 scroll){
        Text(new Rect(18,146,86,34),"接收人",light,14);
        if(count<OpeningProtocol.SeatCapacity && KeyButton(new Rect(16,182,86,32),"+ 新玩家",true,chosen==count))chosen=count;
        scroll=GUI.BeginScrollView(new Rect(106,146,420,72),scroll,new Rect(0,0,400,36*((count+3)/4)));
        for(int i=0;i<count;i++){
            float x=i%4*100,y=i/4*36;
            if(y+36<scroll.y || y>scroll.y+72)continue;
            var box=new Rect(x,y,97,32);
            if(KeyButton(box,NativeMod.Player(i,7),true,chosen==i))chosen=i;
            Block(new Rect(x,y,3,32),SeatColor(i));
            if(Event.current.type==EventType.Repaint && box.Contains(Event.current.mousePosition))fullText=NativeMod.Player(i,32);
        }
        GUI.EndScrollView();
        return chosen;
    }
    private sealed class PlanetArt {
        internal Sprite Icon;
        internal Rect UV;
    }
    private readonly Dictionary<int,PlanetArt> planetArt=new Dictionary<int,PlanetArt>();
    private object artOwner;
    private void WorldArt(WorldContainer world,Rect area){
        if(world==null || Event.current.type!=EventType.Repaint)return;
        if(!ReferenceEquals(artOwner,ClusterManager.Instance)){planetArt.Clear();artOwner=ClusterManager.Instance;}
        PlanetArt a;
        if(!planetArt.TryGetValue(world.id,out a)){
            a=new PlanetArt();planetArt[world.id]=a;
            var entity=world.GetComponent<ClusterGridEntity>();
            if(entity==null)return;
            var sprite=entity.GetUISprite();
            if(sprite==null || sprite.texture==null)return;
            var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            a.UV=new Rect(uv.x,uv.y,uv.z-uv.x,uv.w-uv.y);a.Icon=sprite;
        }
        if(a.Icon==null || a.Icon.texture==null)return;
        var size=a.Icon.rect.size;
        if(size.x<=0 || size.y<=0)return;
        float scale=Mathf.Min(area.width/size.x,area.height/size.y);
        var pos=area.center;area.size=size*scale;area.center=pos;
        GUI.DrawTextureWithTexCoords(area,a.Icon.texture,a.UV,true);
    }
    private void AddressLine(float y){
        if(fourAddresses==null)fourAddresses=System.Threading.Tasks.Task.Run(()=>LocalAddresses());
        var ips=fourAddresses.Status==System.Threading.Tasks.TaskStatus.RanToCompletion?fourAddresses.Result:null;
        if(ips==null || ips.Length==0){
            Text(new Rect(22,y,494,34),fourAddresses.IsCompleted?"未找到局域网地址":"正在获取房主地址…",muted,14);return;
        }
        var ip=ips[fourAddress%ips.Length];
        Text(new Rect(24,y,246,36),"房主 IP    "+ip,light,15);
        if(Hit(new Rect(273,y,120,36),CopyText("复制 IP"),tile,light,14))CopyValue(ip,"复制 IP");
        if(KeyButton(new Rect(398,y,126,36),"切换网卡",ips.Length>1))fourAddress=(fourAddress+1)%ips.Length;
    }
    private Vector2 codesScroll;
    private readonly List<int> visibleCodes391=new List<int>();
    private bool allCodes391;
    private void SeatsList(float y,bool opening){
        var codes=NativeMod.FourCodes;
        var rows=visibleCodes391;rows.Clear();
        bool setup=opening && NativeMod.Opening.Common==0;
        for(int i=0;i<codes.Length;i++)if(!setup || NativeMod.Opening.HasSeat(i))rows.Add(i);
        if(setup){
            if(Hit(new Rect(357,y-42,164,32),allCodes391?"收起空席位":"全部席位码",tile,light,14)){allCodes391=!allCodes391;codesScroll=Vector2.zero;}
            for(int i=0;i<codes.Length;i++)if(!NativeMod.Opening.HasSeat(i)){rows.Add(i);if(!allCodes391)break;}
        }
        codesScroll=GUI.BeginScrollView(new Rect(0,y,542,145),codesScroll,new Rect(0,y,523,48*rows.Count));
        for(int pos=0;pos<rows.Count;pos++){
            if(pos*48+48<codesScroll.y || pos*48>codesScroll.y+145)continue;
            int i=rows[pos];
            float top=y+48*pos;
            Block(new Rect(16,top,506,45),tile);
            SeatTag(i+1,25,top+9);
            bool online=NativeMod.FourOnline(i+1);
            string state=opening?NativeMod.Opening.SeatStatus(i):online?"已连接":"等待连接";
            if(opening && NativeMod.Opening.HasSeat(i))
                state+="   "+(NativeMod.LobbyPing[i]>0?NativeMod.LobbyPing[i]+" ms":"测量中");
            Text(new Rect(160,top,174,45),state,online || state.StartsWith("已连接")?mint:light,15);
            string action="复制席位码",key=action+i;
            if(Hit(new Rect(340,top+5,178,35),CopyText(key)==key?action:"已复制",ink,light,14)){
                try{NativeMod.ListenSeat(i);CopyValue(codes[i],key);}
                catch(Exception ex){fourError=ex.Message;}
            }
        }
        GUI.EndScrollView();
    }
    // Some player builds omit the IMGUI password overloads. Keep the same
    // text editor/control ID for all events. Only a keyboard edit can change
    // the stored value; never render it or replace it with the display mask.
    private string HiddenCode(Rect area,string name,string value,int limit){
        var e=Event.current;
        bool editing=e.type==EventType.KeyDown && GUI.enabled;
        if(editing && (((e.control || e.command) && (e.keyCode==KeyCode.C || e.keyCode==KeyCode.X || e.keyCode==KeyCode.Insert)) ||
                      (e.shift && e.keyCode==KeyCode.Delete))){
            if(GUI.GetNameOfFocusedControl()==name)e.Use();
            editing=false;
        }
        GUI.SetNextControlName(name);
        string result=GUI.TextField(area,editing?value:new string('*',value.Length),limit,field);
        return editing?result:value;
    }
    private void PasteSeatCode(string clipboard){
        var code=(clipboard??"").Trim();
        if(!NativeMod.ValidSeatCode(code)){
            fourError="请复制房主分给你的完整席位码，再点粘贴。";
            return;
        }
        fourCode=code;fourError="";
    }
    private void JoinFields(float y,bool resume){
        Text(new Rect(24,y,194,26),"房主 IP",muted,14);
        Text(new Rect(226,y,190,26),"我的席位码",muted,14);
        if(Hit(new Rect(421,y,100,25),"粘贴席位码",tile,light,13)){
            LeaveField();
            try{PasteSeatCode(GUIUtility.systemCopyBuffer);}
            catch(Exception){fourError="读取剪贴板失败，请在席位码框内手动输入。";}
        }
        GUI.SetNextControlName("GTfourIP");
        fourIp=GUI.TextField(new Rect(21,y+28,194,35),fourIp,15,field);
        string code=HiddenCode(new Rect(222,y+28,299,35),"GTfourKey",fourCode,54);
        if(code!=fourCode){fourCode=code;fourError="";}
        EditMode(GUI.GetNameOfFocusedControl()=="GTnickname" || GUI.GetNameOfFocusedControl()=="GTfourIP" || GUI.GetNameOfFocusedControl()=="GTfourKey");
        if(Hit(new Rect(21,y+70,resume?225:500,37),resume?"连接 TCP 房主":"加入 TCP 房间",mint,ink)){
            LeaveField();NativeMod.JoinFour(fourIp,fourCode,null);fourError="";
        }
        if(resume && Hit(new Rect(252,y+70,269,37),"用原席位码连接此 IP",tile,light,14)){
            LeaveField();NativeMod.ResumeTcpAddress(fourIp);fourError="";
        }
    }
 }
}
