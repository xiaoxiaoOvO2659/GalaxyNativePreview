using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // The native hex still selects native objects. Never treat a target-picker click as inspection.
        [HarmonyPatch(typeof(ClusterMapScreen),"SelectHex")]
        private static class InspectFleetHex
        {
            private static void Prefix(ClusterMapScreen __instance,ref bool __state)
            {
                __state=__instance.GetMode()==ClusterMapScreen.Mode.Default;
            }
            private static void Postfix(ClusterMapScreen __instance,ClusterMapHex __0,bool __state)
            {
                if(FleetRoom!=null && __state && __0!=null)FleetRoom.PickFlight(__instance,__0.location);
            }
        }
        [HarmonyPatch(typeof(ClusterMapScreen),"OnShow")]
        private static class MapFleetVisibility
        {
            private static void Postfix(ClusterMapScreen __instance,bool __0)
            {
                if(FleetRoom==null)return;
                if(__0)FleetRoom.RefreshFleet(__instance);
                else {FleetRoom.CloseFleet();FleetRoom.ClearMapRockets();}
            }
        }
        [HarmonyPatch(typeof(ClusterMapScreen),"ScreenUpdate")]
        private static class UpdateFleet
        {
            private static void Postfix(ClusterMapScreen __instance)
            {
                TickOrbit138(__instance);
                if(FleetRoom!=null)FleetRoom.RefreshFleet(__instance);
            }
        }
        private sealed partial class PairRoom
        {
            private sealed class Contact
            {
                internal Guid Id;
                internal string Name;
                internal AxialI At;
                internal AxialI? Target;
                internal int Crew,Parts,Range,Progress;
                internal Clustercraft.CraftStatus State;
                internal bool Cabin,Paused,Drilling,Travel,Fueled,HasTarget;
                internal byte Clip;
                internal float ClipTime;
                internal readonly List<List<AxialI>> Segments=new List<List<AxialI>>();
                internal string Phase {
                    get{
                        if(Clip==LandingClip)return "正在降落";
                        if(State==Clustercraft.CraftStatus.Grounded)return "停靠平台";
                        if(State==Clustercraft.CraftStatus.Launching)return "正在升空";
                        if(State==Clustercraft.CraftStatus.Landing)return "正在降落";
                        if(Drilling)return "正在采矿";
                        if(!Travel)return "在轨停泊";
                        return Fueled?"航行中":"航行受阻";
                    }
                }
            }
            // Per connection only. These handles cannot be replayed as transport UUIDs.
            private readonly Dictionary<Clustercraft,Guid> observationIds=new Dictionary<Clustercraft,Guid>();
            private bool fleetKnown109;
            private Dictionary<Guid,Contact> fleet=new Dictionary<Guid,Contact>();
            // Protocol 57. Never deserialize an asset name or an arbitrary animation.
            private const byte LandingClip=4;
            private static readonly string[] MapClips={"idle_loop","inflight_loop","boosted","launching",
                "landing","mining_loop","mining_pre","mining_pst","grounded"};
            private static bool ValidMapPose(byte clip,float at)
            {
                return clip<MapClips.Length && at>=0 && at<=86400;
            }
            private static byte DefaultClip(Clustercraft.CraftStatus status,bool arrivingNow,bool fueled,bool boosted,bool drill)
            {
                if(arrivingNow || status==Clustercraft.CraftStatus.Landing)return LandingClip;
                if(status==Clustercraft.CraftStatus.Launching)return 3;
                if(status==Clustercraft.CraftStatus.Grounded)return 8;
                if(drill)return 5;
                if(fueled)return boosted?(byte)2:(byte)1;
                return 0;
            }
            private static void WriteMapPose(BinaryWriter w,Clustercraft ship,bool fueled,bool drill)
            {
                var descent=ship.GetComponent<ArrivalView>();
                bool landing=descent!=null && descent.enabled;
                byte clip=DefaultClip(ship.Status,landing,fueled,ship.controlStationBuffTimeRemaining>0,drill);
                float at=0;
                try{
                    at=(float)(GameClock.Instance.GetTimeAsDouble()%86400);
                    var screen=ClusterMapScreen.Instance;
                    var vis=landing || screen==null || !screen.isActiveAndEnabled?null:screen.GetEntityVisAnim(ship);
                    var anim=vis==null || !vis.isActiveAndEnabled?null:vis.GetFirstAnimController();
                    if(anim!=null && anim.CurrentAnim!=null){
                        for(byte i=0;i<MapClips.Length;i++){
                            if(anim.currentAnim.HashValue!=new HashedString(MapClips[i]).HashValue)continue;
                            float t=anim.GetElapsedTime();
                            if(ValidMapPose(i,t)){clip=i;at=t;}
                            break;
                        }
                    }
                }catch(Exception){/* Map may be closing. State is still authoritative. */}
                w.Write(clip);w.Write(ValidMapPose(clip,at)?at:0f);
            }
            private sealed class MapRocket
            {
                internal GameObject Root;
                internal KBatchedAnimController Anim;
                internal Contact Sample;
                internal Vector3 Target;
                internal float Received;
                internal void Release()
                {
                    if(Root!=null){Root.SetActive(false);UnityEngine.Object.Destroy(Root);}
                }
            }
            private readonly Dictionary<Guid,MapRocket> mapRockets=new Dictionary<Guid,MapRocket>();
            private Dictionary<Guid,Contact> drawnFleet;
            private bool mapFailed;
            internal void ClearMapRockets()
            {
                foreach(var v in mapRockets.Values)v.Release();
                mapRockets.Clear();drawnFleet=null;mapFailed=false;
            }
            private static MapRocket NewMapRocket(ClusterMapScreen screen)
            {
                var root=new GameObject("Galaxy observed rocket",typeof(RectTransform),typeof(CanvasGroup));
                try{
                    root.SetActive(false);
                    root.GetComponent<CanvasGroup>().blocksRaycasts=false;
                    root.transform.SetParent(screen.mobileVisContainer.transform,false);
                    ((RectTransform)root.transform).sizeDelta=new Vector2(2,2);
                    var a=UnityEngine.Object.Instantiate(screen.mobileVisPrefab.animControllerPrefab,root.transform);
                    a.SwapAnims(new[]{Assets.GetAnim("rocket01_kanim")});
                    a.initialMode=KAnim.PlayMode.Paused;a.initialAnim="idle_loop";
                    a.randomiseLoopedOffset=false;
                    a.gameObject.SetActive(true);root.SetActive(true);
                    foreach(var g in root.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))g.raycastTarget=false;
                    return new MapRocket{Root=root,Anim=a};
                }catch{UnityEngine.Object.Destroy(root);throw;}
            }
            private void PlaceMapRocket(ClusterMapScreen screen,Contact f,int index,int count)
            {
                MapRocket v;
                if(!mapRockets.TryGetValue(f.Id,out v) || v.Root==null)
                    mapRockets[f.Id]=v=NewMapRocket(screen);
                Vector3 position=f.At.ToWorld2D();
                if(count>1 || ClusterGrid.Instance.GetEntitiesOnCell(f.At).Count!=0){
                    float angle=2*Mathf.PI*index/count+0.65f;
                    position+=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*0.46f;
                }
                if(v.Sample==null || (v.Target-position).sqrMagnitude>6f || f.Paused)
                    v.Root.transform.localPosition=position;
                v.Target=position;
                float heading=0;
                if(f.Travel && f.Segments.Count>0 && f.Segments[0][0]==f.At){
                    Vector2 d=f.Segments[0][1].ToWorld2D()-f.At.ToWorld2D();
                    heading=Vector2.SignedAngle(Vector2.up,d);
                }
                v.Root.transform.localRotation=Quaternion.Euler(0,0,heading);
                if(v.Sample==null || v.Sample.Clip!=f.Clip){
                    // The vanilla grounded frame is intentionally blank. Show a still
                    // idle pose at the planet so the contact can be found and inspected.
                    string clip=f.Clip==8?"idle_loop":MapClips[f.Clip];
                    v.Anim.Play(v.Anim.HasAnimation(clip)?clip:"idle_loop",KAnim.PlayMode.Paused);
                }
                v.Sample=f;v.Received=Time.realtimeSinceStartup;
            }
            private void UpdateMapRockets(ClusterMapScreen screen)
            {
                if(mapFailed || screen.mobileVisContainer==null || screen.mobileVisPrefab==null)return;
                try{
                    if(Time.realtimeSinceStartup-lastContact>15 || !sessionReady){
                        if(mapRockets.Count>0)ClearMapRockets();
                        return;
                    }
                    if(fleet!=drawnFleet){
                        foreach(var key in mapRockets.Keys.Where(id=>!fleet.ContainsKey(id) || !VisibleHex(fleet[id].At)).ToArray()){
                            mapRockets[key].Release();mapRockets.Remove(key);
                        }
                        foreach(var group in fleet.Values.Where(f=>VisibleHex(f.At)).GroupBy(f=>f.At)){
                            int index=0,count=group.Count();
                            foreach(var f in group.OrderBy(x=>x.Id))PlaceMapRocket(screen,f,index++,count);
                        }
                        drawnFleet=fleet;
                    }
                    foreach(var v in mapRockets.Values){
                        if(v.Root==null || v.Anim==null || v.Anim.CurrentAnim==null)continue;
                        var f=v.Sample;
                        var t=v.Root.transform;
                        t.localPosition=Vector3.MoveTowards(t.localPosition,v.Target,Time.unscaledDeltaTime*8f);
                        float elapsed=f.ClipTime+(f.Paused?0f:Mathf.Clamp(Time.realtimeSinceStartup-v.Received,0,0.35f));
                        float duration=v.Anim.CurrentAnim.totalTime;
                        if(duration<=0)continue;
                        v.Anim.SetElapsedTime(f.Clip==8?0f:f.Clip>=6?Mathf.Min(duration,elapsed):elapsed%duration);
                        v.Anim.UpdateAnim(0);
                    }
                }catch(Exception e){
                    ClearMapRockets();mapFailed=true;
                    Debug.LogWarning("[Galaxy Display] map view "+e.GetBaseException().Message);
                }
            }
            private Guid ObservationId(Clustercraft ship)
            {
                if(fourLane && four!=null)return four.Codec.ObservationId(ship);
                Guid id;
                if(!observationIds.TryGetValue(ship,out id))observationIds[ship]=id=Guid.NewGuid();
                return id;
            }
            private IEnumerable<Clustercraft> PublishedShips()
            {
                foreach(var ship in Components.Clustercrafts.Items){
                    if(ship==null || ship.gameObject==arriving || ship.ModuleInterface==null ||
                        !ClusterGrid.Instance.IsValidCell(ship.Location))continue;
                    var tag=ship.GetComponent<FlightIdentity>();
                    if(tag==null || tag.Retiring)continue;
                    if(ship.Status==Clustercraft.CraftStatus.Grounded){
                        var pad=ship.ModuleInterface.CurrentPad;
                        if(pad==null || !LocalPlanet(pad.GetMyWorldId()))continue;
                    }else if(tag.Launcher!=binding.Local.ToString())continue;
                    yield return ship;
                }
            }
            private static void WriteHex(BinaryWriter w,AxialI p){w.Write(p.r);w.Write(p.q);}
            private static string Plain(string name)
            {
                if(string.IsNullOrEmpty(name))return "";
                var s=new StringBuilder();
                bool tag=false;
                foreach(char c in name){
                    if(c=='<')tag=true;
                    if(!tag && !char.IsControl(c))s.Append(c);
                    if(c=='>')tag=false;
                    if(s.Length>=48)break;
                }
                return s.ToString();
            }
            private byte[] SendFleet()
            {
                if(durable==null)return null;
                foreach(var key in observationIds.Keys.Where(o=>o==null).ToList())observationIds.Remove(key);
                var ships=PublishedShips().ToArray();
                if(ships.Length>PairProtocol.FleetCount)throw new InvalidDataException("可见火箭超过 64 艘");
                using(var stream=new MemoryStream())
                using(var w=new BinaryWriter(stream)){
                    byte sent=0;w.Write(sent);
                    foreach(var ship in ships){
                        long checkpoint=stream.Position;
                        try{
                        var craft=ship.ModuleInterface;
                        var traveler=ship.GetComponent<ClusterTraveler>();
                        var cabin=craft.GetInteriorWorld();
                        var path=traveler.CurrentPath;
                        int count=path==null?0:path.Count;
                        if(count>128)throw new InvalidDataException("航线超过 128 格");
                        var target=craft.GetClusterDestinationSelector().GetDestination();
                        if(!ClusterGrid.Instance.IsValidCell(target))target=ship.Location;
                        w.Write(ObservationId(ship).ToByteArray());
                        w.Write(Plain(ship.Name));
                        WriteHex(w,ship.Location);WriteHex(w,target);
                        w.Write((byte)ship.Status);
                        w.Write((byte)Math.Min(255,craft.ClusterModules.Count));
                        w.Write(cabin!=null);
                        w.Write((byte)(cabin==null?0:Math.Min(255,Components.LiveMinionIdentities.GetWorldItems(cabin.id).Count)));
                        w.Write(Mathf.Clamp(ship.GetRangeInTiles(),0,10000));
                        w.Write(SpeedControlScreen.Instance.IsPaused);
                        w.Write(ship.IsFlightInProgress());
                        bool fueled=ship.IsTravellingAndFueled();
                        w.Write(fueled);
                        w.Write((byte)Mathf.Clamp(Mathf.RoundToInt(traveler.GetMoveProgress()*100),0,100));
                        bool drilling=false;
                        foreach(var part in craft.ClusterModules){
                            var m=part.Get();
                            if(m==null)continue;
                            var drill=m.GetSMI<ResourceHarvestModule.StatesInstance>();
                            if(drill!=null && drill.IsInsideState(drill.sm.not_grounded.drilling))drilling=true;
                        }
                        w.Write(drilling);
                        WriteMapPose(w,ship,fueled,drilling);
                        w.Write((byte)count);
                        var from=ship.Location;
                        for(int j=0;j<count;j++){
                            int dir=AxialI.DIRECTIONS.IndexOf(path[j]-from);
                            if(dir<0)throw new InvalidDataException("火箭航线不连续");
                            w.Write((byte)dir);from=path[j];
                        }
                        sent++;
                        }catch(Exception ex){
                            ViewWarning("flight preview",ex);
                            stream.SetLength(checkpoint);stream.Position=checkpoint;
                        }
                    }
                    stream.Position=0;w.Write(sent);
                    return stream.ToArray();
                }
            }
            private static bool VisibleHex(AxialI c)
            {
                return ClusterGrid.Instance!=null && ClusterGrid.Instance.IsCellVisible(c);
            }
            private void ReceiveFleet(byte[] data)
            {
                if(data==null && durable==null)return;
                if(data==null || durable==null)throw new InvalidDataException("火箭订阅模式不符");
                var next=new Dictionary<Guid,Contact>();
                using(var r=new CrewReader(data)){
                    int n=r.ReadByte();
                    if(n>PairProtocol.FleetCount)throw new InvalidDataException("远端火箭过多");
                    for(int i=0;i<n;i++){
                        var f=new Contact{Id=new Guid(r.ReadBytes(16)),Name=Plain(r.ReadString()),At=ReadHex(r)};
                        var target=ReadHex(r);
                        f.HasTarget=target!=f.At;
                        if(VisibleHex(target))f.Target=target;
                        f.State=(Clustercraft.CraftStatus)r.ReadByte();
                        f.Parts=r.ReadByte();f.Cabin=r.ReadBoolean();f.Crew=r.ReadByte();
                        f.Range=r.ReadInt32();f.Paused=r.ReadBoolean();f.Travel=r.ReadBoolean();f.Fueled=r.ReadBoolean();
                        f.Progress=r.ReadByte();f.Drilling=r.ReadBoolean();
                        f.Clip=r.ReadByte();f.ClipTime=r.ReadSingle();
                        if(!ValidMapPose(f.Clip,f.ClipTime))throw new InvalidDataException("火箭星图动画无效");
                        int length=r.ReadByte();
                        if(f.Id==Guid.Empty || !Enum.IsDefined(typeof(Clustercraft.CraftStatus),f.State) ||
                            length>128 || f.Progress>100 || f.Range<0 || f.Range>10000)
                            throw new InvalidDataException("远端火箭状态错误");
                        var hex=f.At;
                        var segment=new List<AxialI>();
                        for(int j=0;j<=length;j++){
                            if(j>0){
                                int dir=r.ReadByte();
                                if(dir>=AxialI.DIRECTIONS.Count)throw new InvalidDataException("航向无效");
                                hex+=AxialI.DIRECTIONS[dir];
                                if(!ClusterGrid.Instance.IsValidCell(hex))throw new InvalidDataException("航线越界");
                            }
                            if(VisibleHex(hex))segment.Add(hex);
                            else if(segment.Count>0){
                                if(segment.Count>1)f.Segments.Add(segment);
                                segment=new List<AxialI>();
                            }
                        }
                        if(segment.Count>1)f.Segments.Add(segment);
                        if(VisibleHex(f.At))next.Add(f.Id,f);
                    }
                    if(!r.IsFinished)throw new InvalidDataException("火箭订阅数据多余");
                }
                fleet=next;fleetKnown109=true;
                if(selectedFlight!=Guid.Empty && !fleet.ContainsKey(selectedFlight))CloseFleet();
            }
            private string FleetLabel(AxialI at)
            {
                var here=Here(at);
                if(here.Length==0)return "";
                var name=here[0].Name;
                if(string.IsNullOrWhiteSpace(name))name=binding.Host?"好友火箭":"房主火箭";
                return name+(here.Length>1?" +"+(here.Length-1):"")+" ";
            }

            // Decode the existing committed subscription without ever invoking a prefab loader or spawning a world.
            // Transmit the owner's stamped outline, never ask the viewer to load a remote template.
            private static void WriteFootprint(BinaryWriter w,Clustercraft ship,WorldContainer room)
            {
                var door=ship.ModuleInterface.GetPassengerModule().GetComponent<ClustercraftExteriorDoor>();
                var template=TemplateCache.GetTemplate(door.interiorTemplateName);
                var cells=new List<int>();
                if(template!=null){
                    foreach(var tile in template.cells){
                        int x=room.WorldOffset.x+room.WorldSize.x/2+tile.location_x;
                        int y=room.WorldOffset.y+room.WorldSize.y/2+tile.location_y;
                        int c=Grid.XYToCell(x,y);
                        if(InWorld(room,c))cells.Add(c);
                    }
                }
                w.Write(cells.Count);
                foreach(int cell in cells)w.Write(cell);
            }
            private sealed class Deck
            {
                internal int X,Y,W,H;
                internal readonly HashSet<int> Outline=new HashSet<int>();
                internal List<SceneEntry> Rows;
                internal readonly List<KeyValuePair<int,string>> People=new List<KeyValuePair<int,string>>();
                internal readonly Dictionary<int,StackView> Cells=new Dictionary<int,StackView>();
                internal int Key(int x,int y){return (Y+y)*Grid.WidthInCells+X+x;}
                internal bool Contains(int cell)
                {
                    return cell>=0 && cell%Grid.WidthInCells>=X && cell%Grid.WidthInCells<X+W &&
                        cell/Grid.WidthInCells>=Y && cell/Grid.WidthInCells<Y+H;
                }
            }
            private static Deck ReadDeck(byte[] bytes,Guid watch)
            {
                if(bytes==null || bytes.Length==0)return null;
                using(var r=new CrewReader(bytes)){
                    while(!r.IsFinished){
                        var id=new Guid(r.ReadBytes(16));
                        ReadHex(r);
                        var deck=new Deck{X=r.ReadInt32(),Y=r.ReadInt32(),W=r.ReadInt32(),H=r.ReadInt32()};
                        if(deck.X<0 || deck.Y<0 || deck.W<1 || deck.H<1 || deck.W>128 || deck.H>128 ||
                            deck.X>Grid.WidthInCells-deck.W || deck.Y>Grid.HeightInCells-deck.H)
                            throw new InvalidDataException("舱室尺寸异常");
                        int len=r.ReadInt32();
                        if(id!=watch)r.SkipBytes(len);
                        else{
                            deck.Rows=JsonConvert.DeserializeObject<List<SceneEntry>>(Encoding.UTF8.GetString(r.ReadBytes(len)),cabinJson);
                            if(deck.Rows==null || deck.Rows.Count>8192 || deck.Rows.Any(e=>e==null || !deck.Contains(e.Cell) ||
                                string.IsNullOrEmpty(e.Tag) || e.Tag.Length>160))throw new InvalidDataException("舱室内容无效");
                        }
                        for(int y=0;y<deck.H;y++)
                        for(int x=0;x<deck.W;x++){
                            if(!r.ReadBoolean())continue;
                            if(id!=watch){r.SkipBytes(17);continue;}
                            var cell=new StackView{Element=(SimHashes)r.ReadInt32(),Mass=r.ReadSingle(),Temp=r.ReadSingle(),
                                Disease=r.ReadByte(),Count=r.ReadInt32()};
                            if(!(cell.Mass>=0 && cell.Mass<=1e8f))
                                throw new InvalidDataException("舱内物质无效");
                            cell.Temp=Heat381.Matter(cell.Temp,cell.Element,cell.Mass);
                            deck.Cells[deck.Key(x,y)]=cell;
                        }
                        int outline=r.ReadInt32();
                        if(outline<0 || outline>deck.W*deck.H)throw new InvalidDataException("舱室轮廓无效");
                        for(int i=0;i<outline;i++){
                            int cell=r.ReadInt32();
                            if(!deck.Contains(cell))throw new InvalidDataException("舱室轮廓越界");
                            deck.Outline.Add(cell);
                        }
                        int count=r.ReadInt32();
                        if(count<0 || count>64)throw new InvalidDataException("舱内人数异常");
                        for(int i=0;i<count;i++){
                            string name=Plain(r.ReadString());int cell=r.ReadInt32();
                            if(id==watch && deck.Contains(cell))deck.People.Add(new KeyValuePair<int,string>(cell,name));
                        }
                        if(id==watch)return deck;
                    }
                }
                return null;
            }
        }
    }
}
