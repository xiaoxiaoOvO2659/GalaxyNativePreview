using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        internal static bool FleetOpen { get { return FleetRoom!=null && FleetRoom.ShowingFleet; } }
        private sealed partial class PairRoom
        {
            internal bool ShowingFleet { get { return inspector!=null; } }
            private Guid selectedFlight;
            private AxialI? berthHex;
            private RectTransform inspector,deckRoot;
            private TMP_FontAsset flightFont;
            private TextMeshProUGUI shipTitle,shipPhase,shipTarget,shipInfo,shipPage,deckInfo,deckDetails,deckAge;
            private byte[] displayedFrame;
            private Deck displayedDeck;
            private int selectedCell=-1;
            private float deckTime;
            private readonly List<ClusterMapPath> flightLines=new List<ClusterMapPath>();
            private string pathKey;
            private bool showCabin;
            private Button deckButton;
            private static readonly Color teal=new Color(0.46f,0.93f,0.95f);
            private static readonly Color light=new Color(0.94f,0.93f,0.98f);
            private static readonly Color subtle=new Color(0.75f,0.75f,0.84f);
            private static RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
            {
                var rect=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
                rect.SetParent(parent,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
                rect.anchoredPosition=new Vector2(x,-y);
                rect.sizeDelta=new Vector2(w,h);
                return rect;
            }
            private static Image Fill(RectTransform rect,Color color,bool block=false)
            {
                var image=rect.gameObject.AddComponent<Image>();
                image.color=color;image.raycastTarget=block;
                return image;
            }
            private TextMeshProUGUI Label(Transform parent,string name,float x,float y,float w,float h,int size,Color color,string text="")
            {
                var label=Box(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
                label.font=flightFont;label.color=color;label.fontSize=size;label.richText=false;
                label.raycastTarget=false;label.alignment=TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;
                label.text=text;
                return label;
            }
            private static Button Click(RectTransform parent,Image background,System.Action action)
            {
                var button=parent.gameObject.AddComponent<Button>();
                button.targetGraphic=background;
                var colors=button.colors;
                colors.highlightedColor=new Color(0.78f,1,1);colors.pressedColor=teal;
                button.colors=colors;
                button.navigation=new Navigation{mode=Navigation.Mode.None};
                button.onClick.AddListener(()=>action());
                return button;
            }
            private Button Control(string name,string text,int x,int y,int width,System.Action action)
            {
                var root=Box(inspector,name,x,y,width,32);
                var button=Click(root,Fill(root,new Color(0.32f,0.29f,0.42f),true),action);
                Label(root,"Caption",0,0,width,32,16,light,text).alignment=TextAlignmentOptions.Center;
                return button;
            }
            private void OpenPanel(ClusterMapScreen screen)
            {
                var style=screen.GetComponentInChildren<LocText>(true);
                if(style==null || style.font==null)return;
                flightFont=style.font;
                inspector=Box(screen.transform,"Galaxy Flight Inspection",22,0,432,214);
                inspector.anchorMin=inspector.anchorMax=new Vector2(0,0.5f);
                inspector.pivot=new Vector2(0,0.5f);
                Fill(inspector,new Color(0.117f,0.10f,0.16f,0.98f),true);
                Fill(Box(inspector,"Bar",0,0,432,48),new Color(0.28f,0.24f,0.35f));
                Fill(Box(inspector,"Accent",0,0,5,48),teal);
                Label(inspector,"Owner",18,7,194,34,16,teal,(binding.Host?"好友":"房主")+"的火箭  ·  只读");
                shipPage=Label(inspector,"Index",200,7,80,34,15,light);
                shipPage.alignment=TextAlignmentOptions.Center;
                Control("Previous","<",282,8,38,()=>RotateFlight(-1));
                Control("Next",">",324,8,38,()=>RotateFlight(1));
                Control("Dismiss","关闭",368,8,56,CloseFleet);
                shipTitle=Label(inspector,"Name",18,48,396,42,22,light);
                shipTitle.fontStyle=FontStyles.Bold;
                shipPhase=Label(inspector,"Phase",18,88,400,26,17,teal);
                shipTarget=Label(inspector,"Target",18,116,400,26,16,light);
                shipInfo=Label(inspector,"Status",18,147,400,24,15,subtle);
                deckButton=Control("Cabin","查看舱内",18,174,108,ToggleDeck);
                deckAge=Label(inspector,"Updated",142,174,276,30,14,subtle);
            }
            private void ToggleDeck()
            {
                showCabin=!showCabin;
                selectedCell=-1;
                ClearDeck();
                RefreshFleet(ClusterMapScreen.Instance);
            }
            private static void Discard(Component obj)
            {
                if(obj==null)return;
                obj.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(obj.gameObject);
            }
            private void ClearDeck()
            {
                Discard(deckRoot);deckRoot=null;displayedFrame=null;displayedDeck=null;
            }
            private void ClearLines()
            {
                foreach(var p in flightLines)Discard(p);
                flightLines.Clear();pathKey=null;
            }
            internal void CloseFleet()
            {
                berthHex=null;port=null;dockShip=null;selectedFlight=Guid.Empty;selectedCell=-1;showCabin=false;
                ClearLines();ClearDeck();Discard(inspector);inspector=null;
            }
            private Contact[] Here(AxialI hex)
            {
                return fleet.Values.Where(c=>c.At==hex && VisibleHex(c.At)).OrderBy(c=>c.Id).ToArray();
            }
            private void RotateFlight(int direction)
            {
                Contact old;
                if(!fleet.TryGetValue(selectedFlight,out old))return;
                var list=Here(old.At);
                if(list.Length<2)return;
                SelectContact(ClusterMapScreen.Instance,list[(Array.IndexOf(list,old)+direction+list.Length)%list.Length]);
            }
            private void SelectContact(ClusterMapScreen screen,Contact next)
            {
                if(next.Id!=selectedFlight){
                    CloseFleet();
                    selectedFlight=next.Id;
                }
                RefreshFleet(screen);
            }
            internal void PickFlight(ClusterMapScreen screen,AxialI location)
            {
                if(!VisibleHex(location) || screen.GetMode()!=ClusterMapScreen.Mode.Default){CloseFleet();return;}
                var hits=Here(location);
                if(hits.Length==0){
                    CloseFleet();
                    if(durable!=null && (Station(location)!=null || HasShipment(location))){
                        berthHex=location;
                        RefreshFleet(screen);
                    }
                    return;
                }
                int last=Array.FindIndex(hits,v=>v.Id==selectedFlight);
                SelectContact(screen,hits[(last+1)%hits.Length]);
            }
            private static string HexLabel(AxialI p)
            {
                var asteroid=ClusterGrid.Instance.GetAsteroidAtCell(p);
                var name=asteroid==null?"":Plain(asteroid.GetProperName())+"  ";
                return name+"("+p.r+", "+p.q+")";
            }
            private void DrawLines(ClusterMapScreen screen,Contact f)
            {
                var paths=f.Segments.Where(s=>s.All(VisibleHex)).ToList();
                string key=string.Join("|",paths.Select(s=>string.Join("/",s.Select(c=>c.r+","+c.q))));
                if(pathKey==key && flightLines.All(line=>line!=null))return;
                ClearLines();
                foreach(var segment in paths){
                    var line=screen.pathDrawer.AddPath();
                    line.SetPoints(ClusterMapPathDrawer.GetDrawPathList(segment[0].ToWorld2D(),segment.Skip(1).ToList()));
                    line.SetColor(teal);
                    foreach(var graphic in line.GetComponentsInChildren<Graphic>(true))graphic.raycastTarget=false;
                    flightLines.Add(line);
                }
                pathKey=key;
            }
            private static void Caption(TextMeshProUGUI label,string value)
            {
                value=LocaleGT.T(value);if(label.text!=value)label.text=value;
            }
            private float refreshAt;
            internal void RefreshFleet(ClusterMapScreen screen)
            {
                if(screen==null || !screen.isActiveAndEnabled)return;
                UpdateMapRockets(screen);
                if(Time.realtimeSinceStartup>=refreshAt){
                    refreshAt=Time.realtimeSinceStartup+0.35f;
                    DrawTraffic();
                }
                if(selectedFlight==Guid.Empty){
                    if(berthHex.HasValue)RefreshBerth(screen,berthHex.Value);
                    return;
                }
                Contact f;
                if(!fleet.TryGetValue(selectedFlight,out f) || !VisibleHex(f.At) ||
                    Time.realtimeSinceStartup-lastContact>15 || screen.GetMode()!=ClusterMapScreen.Mode.Default){
                    CloseFleet();return;
                }
                try{
                    if(inspector==null)OpenPanel(screen);
                    if(inspector==null)return;
                    var list=Here(f.At);
                    Caption(shipPage,list.Length>1?(Array.IndexOf(list,f)+1)+" / "+list.Length:"");
                    Caption(shipTitle,string.IsNullOrEmpty(f.Name)?"火箭":f.Name);
                    Caption(shipPhase,f.Phase+(f.Paused?"  ·  已暂停":"")+"     "+HexLabel(f.At));
                    Caption(shipTarget,"目的地   "+(!f.HasTarget?"当前位置":f.Target.HasValue && VisibleHex(f.Target.Value)?
                        HexLabel(f.Target.Value):"未探索"));
                    Caption(shipInfo,f.Parts+" 个模块   ·   "+f.Crew+" 名乘员   ·   续航 "+f.Range+" 格"+
                        (f.Travel?"   ·   本段 "+f.Progress+"%":""));
                    DrawLines(screen,f);
                    deckButton.interactable=f.Cabin;
                    if(!f.Cabin)showCabin=false;
                    Caption(deckButton.GetComponentInChildren<TextMeshProUGUI>(),showCabin?"收起舱室":"查看舱内");
                    float height=showCabin?644:214;
                    if(showCabin || fourCodec)HideDock();
                    else height=DrawDock(f.At,f);
                    inspector.sizeDelta=new Vector2(432,height);
                    var parent=(RectTransform)screen.transform;
                    inspector.localScale=Vector3.one*Mathf.Clamp(Mathf.Min((parent.rect.height-160)/height,
                        parent.rect.width/960f),0.45f,1);
                    if(showCabin && replica!=null && (deckRoot==null || displayedFrame!=replica.Flights)){
                        ClearDeck();
                        displayedFrame=replica.Flights;
                        displayedDeck=ReadDeck(displayedFrame,f.Id);
                        RenderDeck();
                    }
                    if(!showCabin && deckRoot!=null)ClearDeck();
                    Caption(deckAge,!f.Cabin?"无载人舱室":!showCabin?"青色航线仅显示已探索航段":
                        displayedDeck==null?"等待所属玩家发布舱室":"舱室快照  ·  "+Mathf.FloorToInt(Time.realtimeSinceStartup-deckTime)+" 秒前收到");
                }catch(Exception e){
                    CloseFleet();
                    Debug.LogWarning("[Galaxy Fleet] view closed "+e);
                    Show("远端火箭查看失败 "+e.GetBaseException().Message);
                }
            }
            private static string StackText(StackView stack)
            {
                if(stack==null)return "";
                var e=ElementLoader.FindElementByHash(stack.Element);
                var prefab=stack.Tag==null?null:Prefab(stack.Tag);
                return (prefab!=null?Plain(prefab.GetProperName()):e==null?"物质":Plain(e.name))+
                    " "+stack.Mass.ToString("0.###")+" kg";
            }
            private static string RowName(SceneEntry row)
            {
                if(row.Kind=="building"){
                    var def=DefFor(row.Tag);
                    return (row.Cabin!=null && row.Cabin.Planned?"蓝图 · ":"")+(def==null?row.Tag:Plain(def.Name));
                }
                if(row.Kind=="item" && row.Items!=null)return StackText(row.Items.FirstOrDefault());
                var go=Prefab(row.Tag);
                return go==null?row.Tag:Plain(go.GetProperName());
            }
            private static string Describe(SceneEntry row)
            {
                string result=RowName(row);
                var d=row.Device;
                if(d==null)return result;
                if(d.Charge.HasValue)result+="  "+d.Charge.Value.ToString("0")+" J";
                if(d.SwitchOn.HasValue)result+=d.SwitchOn.Value?"  开启":"  关闭";
                if(d.Enabled==false)result+="  已禁用";
                if(d.Pipe!=null)result+="  "+StackText(d.Pipe);
                if(d.Rail!=null)result+="  "+StackText(d.Rail);
                if(d.Stores!=null){
                    var items=d.Stores.Where(s=>s!=null).SelectMany(s=>s).ToArray();
                    if(items.Length>0)result+="  "+string.Join("、",items.Take(2).Select(StackText))+(items.Length>2?" 等":"");
                }
                return result;
            }
            private RectTransform cellFocus;
            private void InspectCell(int cell)
            {
                if(displayedDeck==null || deckRoot==null)return;
                selectedCell=cell;
                if(cellFocus!=null)Discard(cellFocus);
                var target=deckRoot.Find("Cell "+cell) as RectTransform;
                if(target!=null){
                    float size=target.sizeDelta.x;
                    cellFocus=Box(target,"Focus",0,0,size,size);
                    Fill(Box(cellFocus,"Top",0,0,size,2),teal);
                    Fill(Box(cellFocus,"Bottom",0,size-2,size,2),teal);
                    Fill(Box(cellFocus,"Left",0,0,2,size),teal);
                    Fill(Box(cellFocus,"Right",size-2,0,2,size),teal);
                }
                var items=new List<string>();
                var deck=displayedDeck;
                if(cell>=0){
                    items.AddRange(deck.People.Where(p=>p.Key==cell).Select(p=>p.Value));
                    items.AddRange(deck.Rows.Where(r=>r.Cell==cell).Select(Describe));
                    StackView v;
                    if(deck.Cells.TryGetValue(cell,out v) && v.Mass>0)
                        items.Add(StackText(v)+"   "+(v.Temp-273.15f).ToString("0.#")+" °C");
                }
                Caption(deckInfo,"乘员   "+(deck.People.Count==0?"无人":string.Join("  ·  ",deck.People.Select(p=>p.Value))));
                Caption(deckDetails,items.Count==0?"点击舱内格子，查看物质、建筑和库存":string.Join("\n",items.Take(3)));
            }
            private static Color TileColor(StackView v)
            {
                if(v==null || v.Mass<=0)return new Color(0.19f,0.17f,0.24f);
                var e=ElementLoader.FindElementByHash(v.Element);
                if(e==null)return new Color(0.28f,0.25f,0.33f);
                if(e.IsLiquid)return new Color(0.14f,0.41f,0.72f);
                if(e.IsGas)return e.id==SimHashes.Oxygen?new Color(0.19f,0.38f,0.48f):new Color(0.31f,0.27f,0.38f);
                return new Color(0.44f,0.4f,0.48f);
            }
            private static Sprite Symbol(SceneEntry item)
            {
                if(item.Kind=="building"){
                    var d=DefFor(item.Tag);
                    return d==null?null:d.GetUISprite();
                }
                var obj=Prefab(item.Tag);
                if(obj==null)return null;
                var icon=Def.GetUISprite(obj);
                return icon==null?null:icon.first;
            }
            private bool DrawCabinObject(RectTransform tile,SceneEntry row,float pitch)
            {
                if(row.Pose==null)return false;
                var def=row.Kind=="building"?DefFor(row.Tag):null;
                var prefab=def==null?Prefab(row.Tag):IsSite(row)?def.BuildingUnderConstruction:def.BuildingComplete;
                if(prefab==null)return false;
                var anim=prefab.GetComponent<KBatchedAnimController>();
                if(anim==null)return false;
                var box=Box(tile,"Read-only animation",0,0,pitch-2,pitch-2);
                box.pivot=new Vector2(0.5f,0.5f);
                box.anchoredPosition=new Vector2((pitch-1)*0.5f,-(pitch-1)*0.5f);
                bool ok=false;
                try{
                    var a=DisplayController(box.gameObject,anim,row.Pose,true,false);
                    if(a==null || a.CurrentAnim.unScaledSize.x<=0 || a.CurrentAnim.unScaledSize.y<=0)return false;
                    var size=a.CurrentAnim.unScaledSize;
                    box.sizeDelta=new Vector2(size.x,size.y)*((pitch-2)/Mathf.Max(size.x,size.y));
                    a.SetDirty();ok=true;return true;
                }catch(Exception e){
                    Debug.LogWarning("[Galaxy Display] cabin "+row.Tag+" "+e.GetBaseException().Message);return false;
                }finally{if(!ok)Discard(box);}
            }
            private void RenderDeck()
            {
                deckRoot=Box(inspector,"Read-only cabin",12,215,408,418);
                Fill(deckRoot,new Color(0.08f,0.07f,0.12f),true);
                var deck=displayedDeck;
                if(deck==null){
                    Label(deckRoot,"Waiting",14,172,380,50,17,subtle,"正在等待本次航行的舱室快照…");
                    return;
                }
                deckInfo=Label(deckRoot,"Manifest",12,0,384,34,16,teal);
                deckDetails=Label(deckRoot,"Cell details",12,343,384,70,15,light);
                var groups=deck.Rows.GroupBy(s=>s.Cell).ToDictionary(g=>g.Key,g=>g.OrderByDescending(r=>
                    r.Kind=="animal" || r.Kind=="plant"?3:r.Kind=="building"?2:1).First());
                var occupied=deck.People.Select(p=>p.Key).ToList();
                var keys=groups.Keys.Concat(occupied).Concat(deck.Cells.Where(k=>k.Value.Mass>0 &&
                    k.Value.Element!=SimHashes.Void && k.Value.Element!=SimHashes.Unobtanium).Select(k=>k.Key)).ToArray();
                if(deck.Outline.Count>0)keys=deck.Outline.Concat(groups.Keys).Concat(occupied).ToArray();
                if(keys.Length==0)keys=deck.Cells.Keys.ToArray();
                if(keys.Length==0){InspectCell(-1);return;}
                int left=keys.Min(c=>c%Grid.WidthInCells),right=keys.Max(c=>c%Grid.WidthInCells);
                int bottom=keys.Min(c=>c/Grid.WidthInCells),top=keys.Max(c=>c/Grid.WidthInCells);
                int w=right-left+1,h=top-bottom+1;
                if(w*h>4096)throw new InvalidOperationException("舱室过大");
                float pitch=Mathf.Min(390f/w,302f/h);
                float ox=(408-w*pitch)/2,oy=35+(302-h*pitch)/2;
                for(int y=top;y>=bottom;y--)
                for(int x=left;x<=right;x++){
                    int cell=y*Grid.WidthInCells+x;
                    StackView medium;SceneEntry obj;
                    groups.TryGetValue(cell,out obj);
                    int crew=occupied.Count(k=>k==cell);
                    bool hull=deck.Outline.Contains(cell);
                    if(!hull && deck.Outline.Count>0 && obj==null && crew==0)continue;
                    if(!deck.Cells.TryGetValue(cell,out medium) && obj==null && crew==0 && !hull)continue;
                    var tile=Box(deckRoot,"Cell "+cell,ox+(x-left)*pitch,oy+(top-y)*pitch,pitch-1,pitch-1);
                    var color=hull && medium==null?new Color(0.40f,0.38f,0.48f):TileColor(medium);
                    Click(tile,Fill(tile,color,true),()=>InspectCell(cell));
                    if(obj!=null && !DrawCabinObject(tile,obj,pitch)){
                        var icon=Symbol(obj);
                        if(icon!=null){
                            var img=Fill(Box(tile,"Icon",1,1,pitch-3,pitch-3),obj.Cabin!=null && obj.Cabin.Planned?teal:Color.white);
                            img.sprite=icon;img.preserveAspect=true;
                        }else{
                            var title=RowName(obj);
                            if(title.Length>0)Label(tile,"Object",0,0,pitch,pitch,(int)(pitch*0.6f),light,title.Substring(0,1)).alignment=TextAlignmentOptions.Center;
                        }
                    }
                    if(crew>0){
                        float s=pitch*0.72f;
                        var flag=Box(tile,"Crew",pitch-s,0,s,s);
                        Fill(flag,new Color(0.85f,0.35f,0.47f));
                        Label(flag,"Count",0,0,s,s,(int)(s*0.8f),Color.white,crew.ToString()).alignment=TextAlignmentOptions.Center;
                    }
                }
                InspectCell(selectedCell);
            }
        }
    }
}
