using System;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        private readonly int[] pressure=new int[OpeningProtocol.SeatCapacity],stable=new int[OpeningProtocol.SeatCapacity];
        private readonly int[] recentMs=new int[OpeningProtocol.SeatCapacity];
        private readonly long[] measuredAt=new long[OpeningProtocol.SeatCapacity];
        internal int RecentDelay(int peer){
            return System.Diagnostics.Stopwatch.GetTimestamp()-measuredAt[peer]<15L*System.Diagnostics.Stopwatch.Frequency?recentMs[peer]:0;
        }
        private void ObserveDelay(int peer,int ms){
            recentMs[peer]=ms;measuredAt[peer]=System.Diagnostics.Stopwatch.GetTimestamp();
            int level=ms>=950?2:ms>=350?1:0;
            if(level>=pressure[peer]){pressure[peer]=level;stable[peer]=0;}
            else if(++stable[peer]>=5){pressure[peer]--;stable[peer]=0;}
        }
        private int Pressure(int peer){
            if(!LocaleGT.Auto || peer<0 || peer>=Size || peer==me)return 0;
            return Math.Max(pressure[peer],LobbyRoute(peer)?1:0);
        }
        internal int EffectiveHz(int peer,int id){
            int q=Pressure(peer);
            return Math.Min(Views.Rule(id).Hz,q==2?2:q==1?5:15);
        }
    }
 }
 public sealed partial class SteamLobby {
    private int pin=-1,corner=-1,anchor=-1,markWorld=-1;
    private float pressed;
    private RoomChat choosing;
    private void BeginPin(RoomChat room){
        choosing=room;anchor=-1;quickChat=false;LeaveField();
        markWorld=ClusterManager.Instance.activeWorldId;
    }
    private void Outline(Camera cam,int from,int to){
        var a=Grid.CellToXY(from);var b=Grid.CellToXY(to);
        var l=cam.WorldToScreenPoint(new Vector3(Math.Min(a.x,b.x),Math.Min(a.y,b.y),0));
        var h=cam.WorldToScreenPoint(new Vector3(Math.Max(a.x,b.x)+1,Math.Max(a.y,b.y)+1,0));
        float x=l.x/zoom,y=(Screen.height-h.y)/zoom,w=(h.x-l.x)/zoom,t=(h.y-l.y)/zoom;
        Block(new Rect(x,y,w,t),new Color(1f,.65f,.1f,.14f));
        Block(new Rect(x,y,w,2),amber);Block(new Rect(x,y+t-2,w,2),amber);
        Block(new Rect(x,y,2,t),amber);Block(new Rect(x+w-2,y,2,t),amber);
    }
    private void PickPin(RoomChat room){
        if(choosing==null)return;
        var input=Event.current;var camera=CameraController.Instance;
        if(choosing!=room || camera==null || camera.baseCamera==null || ClusterManager.Instance==null ||
            ClusterManager.Instance.activeWorldId!=markWorld || expanded || !Application.isFocused){choosing=null;return;}
        if((input.type==EventType.KeyDown && input.keyCode==KeyCode.Escape) || (input.type==EventType.MouseDown && input.button==1)){
            choosing=null;input.Use();return;
        }
        var cam=camera.baseCamera;
        int cell=Grid.PosToCell(cam.ScreenToWorldPoint(Input.mousePosition));
        bool valid=CanPin(markWorld,cell);
        float mid=Screen.width/zoom/2;
        var hint=new Rect(mid-225,85,450,35);
        Block(hint,ink);Text(hint,valid?"单击标点 · 长按拖动框选 · 右键取消":"请选择已探索的区域 · 右键取消",amber,14,TextAnchor.MiddleCenter);
        if(input.type==EventType.MouseDown && input.button==0){
            anchor=valid?cell:-1;pressed=Time.realtimeSinceStartup;input.Use();
        }
        bool area=anchor>=0 && Time.realtimeSinceStartup-pressed>=.3f;
        if(valid)Outline(cam,area?anchor:cell,cell);
        if(input.type==EventType.MouseUp && input.button==0){
            input.Use();
            if(anchor>=0 && valid){
                choosing=null;SendPin(room,anchor,area?cell:anchor);
                quickChat=focusDraft=true;
            }
            anchor=-1;
        }else if(input.type==EventType.MouseDrag)input.Use();
    }
    private float pinUntil;
    private RoomChat pinRoom;
    private const string PinPrefix="[GT] W";
    private static bool CanPin(int id,int cell){
        var cm=ClusterManager.Instance;
        if(cm==null || id<0 || id>254 || !Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=id || Grid.Visible[cell]==0)return false;
        var world=cm.GetWorld(id);
        return world!=null && !world.IsModuleInterior && world.IsDiscovered;
    }
    private void SendPin(RoomChat room,int cell,int end){
        var camera=CameraController.Instance;
        if(camera==null || camera.baseCamera==null || ClusterManager.Instance==null)return;
        int id=ClusterManager.Instance.activeWorldId;
        if(!CanPin(id,cell) || !CanPin(id,end)){room.Error="位置不可见或尚未订阅";return;}
        string draft=room.Draft;
        var xy=Grid.CellToXY(cell);
        try{
            room.Draft=PinPrefix+id+"  "+xy.x+", "+xy.y;
            if(end!=cell){var b=Grid.CellToXY(end);room.Draft+=" / "+b.x+", "+b.y;}
            room.Submit();
            if(room.Error==null)ShowPin(room,cell,end);
        }finally{room.Draft=draft;focusDraft=true;}
    }
    private void ShowPin(RoomChat room,int cell,int end){
        corner=end;
        pinRoom=room;pin=cell;pinUntil=Time.realtimeSinceStartup+15;
    }
    private void VisitPin(RoomChat room,string msg){
        string[] a=msg.Substring(PinPrefix.Length).Split(new[]{' ',',','/'},StringSplitOptions.RemoveEmptyEntries);
        int id,x,y;
        if((a.Length!=3 && a.Length!=5) || !int.TryParse(a[0],out id) || !int.TryParse(a[1],out x) || !int.TryParse(a[2],out y)
            || x<0 || y<0 || x>=Grid.WidthInCells || y>=Grid.HeightInCells || CameraController.Instance==null)return;
        int u=x,v=y;
        if(a.Length==5 && (!int.TryParse(a[3],out u)|| !int.TryParse(a[4],out v)||u<0||v<0||u>=Grid.WidthInCells||v>=Grid.HeightInCells))return;
        int cell=Grid.XYToCell(x,y),end=Grid.XYToCell(u,v);
        if(!CanPin(id,end)){room.Error="位置不可见或尚未订阅";return;}
        if(!CanPin(id,cell)){room.Error="位置不可见或尚未订阅";return;}
        if(ClusterManager.Instance.activeWorldId!=id)ClusterManager.Instance.SetActiveWorld(id);
        CameraController.Instance.CameraGoTo((Grid.CellToPosCCC(cell,Grid.SceneLayer.Move)+Grid.CellToPosCCC(end,Grid.SceneLayer.Move))*.5f);
        ShowPin(room,cell,end);room.Error=null;quickChat=false;LeaveField();
    }
    private void PaintPin(RoomChat room){
        if(room==null || room!=pinRoom || Time.realtimeSinceStartup>=pinUntil){pinRoom=null;return;}
        var camera=CameraController.Instance;
        if(camera==null || camera.baseCamera==null || ClusterManager.Instance==null || !CanPin(ClusterManager.Instance.activeWorldId,pin))return;
        if(corner!=pin){if(CanPin(ClusterManager.Instance.activeWorldId,corner))Outline(camera.baseCamera,pin,corner);return;}
        var pos=camera.baseCamera.WorldToScreenPoint(Grid.CellToPosCCC(pin,Grid.SceneLayer.Move));
        if(pos.z<=0)return;
        float x=pos.x/zoom,y=(Screen.height-pos.y)/zoom;
        Block(new Rect(x-11,y-1,22,2),amber);Block(new Rect(x-1,y-11,2,22),amber);
        Block(new Rect(x-56,y-37,112,23),ink);
        Text(new Rect(x-56,y-37,112,23),Grid.CellToXY(pin).ToString(),amber,14,TextAnchor.MiddleCenter);
    }
 }
}