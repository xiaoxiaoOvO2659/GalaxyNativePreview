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
    private int anchor=-1,markWorld=-1;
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

            }
            anchor=-1;
        }else if(input.type==EventType.MouseDrag)input.Use();
    }
    private const string PinPrefix="[GT] W";
    private static bool CanPin(int id,int cell){
        var cm=ClusterManager.Instance;
        if(cm==null || id<0 || id>254 || !Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=id || Grid.Visible[cell]==0)return false;
        var world=cm.GetWorld(id);
        return world!=null && !world.IsModuleInterior && world.IsDiscovered;
    }
    private void SendPin(RoomChat room,int cell,int end){
        if(ClusterManager.Instance==null || room==null)return;
        int id=ClusterManager.Instance.activeWorldId;
        if(!CanPin(id,cell) || !CanPin(id,end)){room.Error="位置不可见或尚未订阅";return;}
        var a=Grid.CellToXY(cell);var b=Grid.CellToXY(end);
        string text=PinPrefix+id+"  "+((a.x+b.x)/2)+", "+((a.y+b.y)/2);
        room.SendMarker107(text);
    }
    internal static bool ReadMarker107(RoomChat room,string msg){
        if(msg==null || !msg.StartsWith(PinPrefix,StringComparison.Ordinal))return false;
        string[] a=msg.Substring(PinPrefix.Length).Split(new[]{' ',',','/'},StringSplitOptions.RemoveEmptyEntries);
        int id,x,y;
        if((a.Length!=3 && a.Length!=5) || !int.TryParse(a[0],out id) || !int.TryParse(a[1],out x) || !int.TryParse(a[2],out y))return false;
        if(ClusterManager.Instance!=null && x>=0 && y>=0 && x<Grid.WidthInCells && y<Grid.HeightInCells){
            int cell=Grid.XYToCell(x,y);
            if(CanPin(id,cell)){
                room.MarkCell107=cell;room.MarkUntil107=Time.realtimeSinceStartup+3f;
            }
        }
        return true;
    }
    // Visual layer only. AcousticDisturbance.Emit would wake nearby sleepers.
    private sealed class PinWave107 : MonoBehaviour {
        internal RoomChat room;
        internal float until;
        internal int world,cell;
        private struct Tile {
            public KBatchedAnimController fx;
            public float start;
        }
        private readonly System.Collections.Generic.List<Tile> tiles=new System.Collections.Generic.List<Tile>(96);
        private const float Trail=.19f;
        private readonly System.Collections.Generic.Stack<KBatchedAnimController> idle=new System.Collections.Generic.Stack<KBatchedAnimController>();
        private float previous=-1;
        private void Update(){
            try{
                float age=Time.realtimeSinceStartup-until+3f;
                if(age>=3f || room.MarkUntil107!=until || ClusterManager.Instance==null ||
                   ClusterManager.Instance.activeWorldId!=world || !CanPin(world,cell)){
                    Destroy(gameObject);return;
                }
                for(int i=tiles.Count-1;i>=0;i--){
                    var tile=tiles[i];
                    float t=(age-tile.start)/Trail;
                    if(t>=1 || tile.fx==null){
                        if(tile.fx!=null){tile.fx.TintColour=Color.clear;idle.Push(tile.fx);}
                        tiles.RemoveAt(i);
                    }else tile.fx.TintColour=new Color(1,1,1,Mathf.Clamp01((1-t)*1.8f));
                }
                // Three one-second pulses share the same room marker and real-time deadline.
                float pulse=Mathf.Floor(age);
                if(previous>=pulse+.8f)return;
                var center=Grid.CellToXY(cell);
                for(int y=-10;y<=10;y++)for(int x=-10;x<=10;x++){
                    int r2=x*x+y*y;
                    if(r2>100)continue;
                    float start=pulse+(10f-Mathf.Sqrt(r2))*.08f;
                    if(start<=previous || start>age || age-start>=Trail)continue;
                    int cx=center.x+x,cy=center.y+y;
                    if(cx<0 || cy<0 || cx>=Grid.WidthInCells || cy>=Grid.HeightInCells)continue;
                    int at=Grid.XYToCell(cx,cy);
                    if(Grid.WorldIdx[at]!=world || Grid.Visible[at]==0)continue;
                    var pos=Grid.CellToPosCCC(at,Grid.SceneLayer.FXFront2);
                    var fx=idle.Count==0?null:idle.Pop();
                    if(fx==null){
                        fx=FXHelpers.CreateEffect("radialgrid_kanim",pos,transform,false,Grid.SceneLayer.FXFront2,false);
                        fx.destroyOnAnimComplete=false;
                        fx.HighlightColour=new Color32(48,48,48,255);
                        fx.Play("grid_loop",KAnim.PlayMode.Loop);
                    }else fx.transform.SetPosition(pos);
                    fx.TintColour=new Color(1,1,1,Mathf.Clamp01((1-(age-start)/Trail)*1.8f));
                    tiles.Add(new Tile{fx=fx,start=start});
                }
                previous=age;
            }catch(Exception ex){
                Debug.LogWarning("[Galaxy] Pin wave: "+ex.Message);
                Destroy(gameObject);
            }
        }
    }
    private float waveUntil107;
    private PinWave107 wave107;
    private void PaintPin(RoomChat room){
        if(room==null || Event.current.type!=EventType.Repaint || ClusterManager.Instance==null)return;
        float left=room.MarkUntil107-Time.realtimeSinceStartup;
        if(left<=0 || !CanPin(ClusterManager.Instance.activeWorldId,room.MarkCell107))return;
        var camera=CameraController.Instance;
        if(camera==null || camera.baseCamera==null)return;
        var pos=camera.baseCamera.WorldToScreenPoint(Grid.CellToPosCCC(room.MarkCell107,Grid.SceneLayer.Move));
        if(pos.z<=0)return;
        float x=pos.x/zoom,y=(Screen.height-pos.y)/zoom-26;
        if(waveUntil107!=room.MarkUntil107 && left>.19f){
            waveUntil107=room.MarkUntil107;
            if(wave107!=null)UnityEngine.Object.Destroy(wave107.gameObject);
            wave107=new GameObject("Galaxy Pin Wave").AddComponent<PinWave107>();
            wave107.until=waveUntil107;wave107.room=room;
            wave107.world=ClusterManager.Instance.activeWorldId;wave107.cell=room.MarkCell107;
        }
        float scale=1+.14f*Mathf.Sin((3-left)*8);
        var matrix=GUI.matrix;var color=GUI.color;
        try{
            GUI.color=new Color(color.r,color.g,color.b,color.a*Mathf.Clamp01(left*4));
            GUIUtility.ScaleAroundPivot(new Vector2(scale,scale),new Vector2(x,y));
            var outline=new Color32(38,31,43,255);
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)if(i!=0 || j!=0)
                Text(new Rect(x-27+i*2,y-34+j*2,54,68),"!",outline,49,TextAnchor.MiddleCenter,true,false);
            Text(new Rect(x-27,y-34,54,68),"!",new Color32(255,202,77,255),49,TextAnchor.MiddleCenter,true,false);
        }finally{GUI.matrix=matrix;GUI.color=color;}
    }
 }
}
