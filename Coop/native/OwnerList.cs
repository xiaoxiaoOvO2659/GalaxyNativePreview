using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // SortRows resets both the stock indent and sibling order. Let it finish first.
        [HarmonyPatch(typeof(WorldSelector),"SortRows")]
        private static class OwnerSort
        {
            internal static int Revision;
            private static void Postfix(){Revision++;}
        }

        internal sealed class CabinLabel
        {
            internal Guid Id;
            internal string Name,Status;
            internal int Parent,Seat;
        }
        private sealed partial class FourSession
        {
            internal IEnumerable<CabinLabel> Cabins(){
                return lanes.Where(p=>p!=null && p.ControlReady108).SelectMany(p=>p.CabinLabels())
                    .GroupBy(c=>c.Id).Where(g=>g.Count()==1).Select(g=>g.First());
            }
        }
        private sealed partial class PairRoom
        {
            internal IEnumerable<CabinLabel> CabinLabels()
            {
                if(move!=null || (fourLane ? !fleetKnown109 :
                    fault!=null || !sessionReady || Time.realtimeSinceStartup-lastContact>15))yield break;
                foreach(var c in fleet.Values){
                    if(!c.Cabin || !VisibleHex(c.At))continue;
                    int id=c.State==Clustercraft.CraftStatus.Grounded?
                        ClusterUtil.GetAsteroidWorldIdAtLocation(c.At):-1;
                    yield return new CabinLabel{Id=c.Id,Name=c.Name,Status=c.Phase,
                        Seat=fourLane?peerSeat:binding.Host?1:0,Parent=id>=0 && PeerDestination(id)?id:-1};
                }
            }
        }

        public sealed partial class StatusBadge
        {
            private sealed class Heading
            {
                internal RectTransform Root;
                internal TextMeshProUGUI Title,Count;
                internal Image Chevron;
                internal bool Folded;
            }
            private WorldSelector selector;
            private Heading[] headings;
            private int sorted=-1;
            private int[] mine,offlineMine,theirs,grants,changedOwners;
            private readonly Dictionary<int,RectTransform> chartRows=new Dictionary<int,RectTransform>();
            private readonly Dictionary<Guid,RectTransform> cabinRows=new Dictionary<Guid,RectTransform>();
            private CabinLabel[] remoteCabins=new CabinLabel[0];
            private float nextListCheck;
            private bool listFailed;
            private static RectTransform Part(Transform parent,string name)
            {
                var o=new GameObject(name,typeof(RectTransform));
                o.layer=parent.gameObject.layer;
                o.transform.SetParent(parent,false);
                return (RectTransform)o.transform;
            }
            private static void Stretch(RectTransform rect,float left,float right)
            {
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                rect.offsetMin=new Vector2(left,0);rect.offsetMax=new Vector2(-right,0);
            }
            private static TextMeshProUGUI TextFor(Transform parent,string name,LocText sample,float left,float right)
            {
                var rect=Part(parent,name);
                Stretch(rect,left,right);
                var label=rect.gameObject.AddComponent<TextMeshProUGUI>();
                label.font=sample.font;
                label.fontSize=15;label.fontStyle=FontStyles.Bold;
                label.enableAutoSizing=true;label.fontSizeMin=11;label.fontSizeMax=15;
                label.raycastTarget=false;label.richText=false;
                label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;
                label.alignment=TextAlignmentOptions.MidlineLeft;
                return label;
            }
            private static void Bar(Transform parent,string name,Color tint,float x,float y,float width,float height,float rotation)
            {
                var rect=Part(parent,name);
                rect.sizeDelta=new Vector2(width,height);
                rect.anchoredPosition=new Vector2(x,y);
                rect.localRotation=Quaternion.Euler(0,0,rotation);
                var image=rect.gameObject.AddComponent<Image>();
                image.color=tint;image.raycastTarget=false;
            }
            private Heading CreateHeading(int group,LocText sample)
            {
                return BuildHeading374(group,sample,selector.worldRowContainer.transform,headings.Length,headings.Length>5?SkyMarker().FourSeat:-1,delegate{sorted=-1;});
            }
            private static Heading BuildHeading374(int group,LocText sample,Transform parent,int total,int own,System.Action refresh)
            {
                var h=new Heading();
                var rect=h.Root=Part(parent,"GalaxyOwner"+group);
                rect.sizeDelta=new Vector2(300,26);
                var layout=rect.gameObject.AddComponent<LayoutElement>();
                layout.minHeight=layout.preferredHeight=26;
                layout.preferredWidth=300;
                var bg=rect.gameObject.AddComponent<Image>();
                var button=rect.gameObject.AddComponent<Button>();
                button.targetGraphic=bg;
                button.navigation=new Navigation{mode=Navigation.Mode.None};
                var colors=button.colors;
                colors.normalColor=new Color32(54,59,76,255);
                colors.highlightedColor=new Color32(75,82,103,255);
                colors.pressedColor=new Color32(42,46,60,255);
                colors.selectedColor=colors.normalColor;
                button.colors=colors;
                var tint=SteamLobby.SeatColor(group==total-1?-1:group);
                h.Folded=total>5 && group!=own;
                var accent=Part(rect,"Accent");Stretch(accent,0,0);accent.anchorMax=new Vector2(0,1);
                accent.sizeDelta=new Vector2(3,0);accent.anchoredPosition=new Vector2(1.5f,0);
                var stripe=accent.gameObject.AddComponent<Image>();stripe.raycastTarget=false;stripe.color=tint;
                var mark=Part(rect,"Fold");mark.anchorMin=mark.anchorMax=new Vector2(0,0.5f);
                mark.sizeDelta=new Vector2(12,12);mark.anchoredPosition=new Vector2(16,0);
                h.Chevron=mark.gameObject.AddComponent<Image>();h.Chevron.color=Color.clear;h.Chevron.raycastTarget=false;
                Bar(mark,"L",tint,-2,0,7,2,-45);Bar(mark,"R",tint,2,0,7,2,45);
                h.Title=TextFor(rect,"Owner",sample,30,41);
                h.Title.color=Color.white;
                h.Count=TextFor(rect,"Count",sample,0,11);
                h.Count.alignment=TextAlignmentOptions.MidlineRight;h.Count.color=tint;
                button.onClick.AddListener(delegate{h.Folded=!h.Folded;refresh();});
                return h;
            }
            private static string GroupStatus(SubscribedPlanet m,int seat){
                bool self=seat==m.FourSeat;
                if(!self && !FourOnline(seat))return "离线";
                var ids=Published(m,seat);
                if(ids.Length==0)return "暂无所属星球";
                if(self)return "我在经营";
                int enabled=0,received=0;
                foreach(int id in ids){
                    var rule=Preferences==null?null:Preferences.Rule(id);
                    if(rule!=null && rule.Mask==0 && rule.Hz==0)continue;
                    enabled++;
                    if(four!=null && four.Age(id)>=0)received++;
                }
                if(enabled==0)return "暂停订阅";
                if(received==0)return "等待订阅";
                return received==ids.Length?"已订阅":"部分订阅";
            }
            private void LateUpdate()
            {
                if(listFailed || WorldSelector.Instance==null || !GameReady(Game.Instance))return;
                var mark=SkyMarker();
                if(mark==null || !mark.Crewless)return;
                try{
                    var view=WorldSelector.Instance;
                    if(view.worldRows==null || view.worldRows.Count==0 || view.worldRowContainer==null)return;
                    if(selector!=view){
                        selector=view;headings=new Heading[ValidFour(mark)?mark.FourHomes.Length+1:3];chartRows.Clear();ClearCabinRows();sorted=-1;
                    }
                    if(ValidFour(mark) && headings.Length!=mark.FourHomes.Length+1){
                        for(int j=Math.Min(headings.Length-1,mark.FourHomes.Length);j<headings.Length;j++){
                            var old=headings[j];
                            if(old!=null && old.Root!=null){old.Root.gameObject.SetActive(false);Destroy(old.Root.gameObject);}
                            headings[j]=null;
                        }
                        System.Array.Resize(ref headings,mark.FourHomes.Length+1);
                        sorted=-1;
                    }
                    bool dirty=changedOwners!=mark.Flipped || sorted!=OwnerSort.Revision || offlineMine!=mark.OfflineClaims || mine!=mark.Claims || theirs!=mark.PeerClaims || grants!=mark.Grants;
                    if(!dirty && Time.unscaledTime<nextListCheck)return;
                    nextListCheck=Time.unscaledTime+2f;
                    // Old saves may contain a committed reserve snapshot without a native selector row.
                    if(ValidFour(mark) && mark.ReceivedByWorld!=null){
                        foreach(int id in mark.FourHomes){
                            int version;
                            if(id<0 || !mark.ReceivedByWorld.TryGetValue(id,out version) || version<=0)continue;
                            var home=ClusterManager.Instance.GetWorld(id);
                            if(home!=null && !home.IsDiscovered && PeerPlanet(mark,id)){
                                ShowCommittedWorld(mark,home,SeatOf(mark,id));
                                if(home.IsDiscovered)dirty=true;
                            }
                        }
                    }
                    if(RefreshCabinLabels() || dirty || ChartChanged()){
                        changedOwners=mark.Flipped;offlineMine=mark.OfflineClaims;mine=mark.Claims;theirs=mark.PeerClaims;grants=mark.Grants;
                        RefreshGroups(mark);
                        sorted=OwnerSort.Revision;
                    }
                    for(int i=0;i<headings.Length;i++){
                        string name=i==2?LocaleGT.T("未占领星球"):i==0?"房主":"好友";
                        if(ValidFour(mark)){
                            if(i==mark.FourHomes.Length)name=LocaleGT.T("未占领星球");
                            else{
                                int cycle=i==mark.FourSeat?LocalCycle():four!=null && four.Mark==mark && i<four.peerCycle.Length?four.peerCycle[i]:0;
                                name=SeatLabel(mark,i,9)+" · "+LocaleGT.T("周期")+" "+(cycle>0?cycle.ToString():"—");
                                name+=(i==0?"  "+LocaleGT.T("房主"):"")+(i==mark.FourSeat?LocaleGT.T("（我）"):"");
                                name+=" · "+LocaleGT.T(GroupStatus(mark,i));
                            }
                        }else if(i!=2){
                            var lobby=SteamLobby.Instance;
                            var user=lobby==null?null:lobby.ListName(i==0);
                            if((i==1)==mark.MapGuest)name+="（我）";
                            if(!string.IsNullOrWhiteSpace(user))name+="  "+user.Replace('\n',' ').Replace('\r',' ');
                        }
                        if(headings[i].Title.text!=name)headings[i].Title.text=name;
                    }
                }catch(Exception e){
                    listFailed=true;
                    Debug.LogWarning("[Galaxy List] "+e);
                    RestoreList();
                }
            }
            private static void Fold(MultiToggle row,bool folded)
            {
                var group=row.GetComponent<CanvasGroup>();
                if(group==null && !folded)return;
                if(group==null)group=row.gameObject.AddComponent<CanvasGroup>();
                group.alpha=folded?0:1;
                group.blocksRaycasts=group.interactable=!folded;
                row.GetComponent<LayoutElement>().ignoreLayout=folded;
            }
            private void RestoreList()
            {
                ClearCabinRows();
                foreach(var rect in chartRows.Values)if(rect!=null)Destroy(rect.gameObject);
                if(headings!=null)foreach(var h in headings)if(h!=null && h.Root!=null)Destroy(h.Root.gameObject);
                if(selector==null || selector.worldRows==null)return;
                foreach(var row in selector.worldRows.Values)if(row!=null)Fold(row,false);
                AccessTools.Method(typeof(WorldSelector),"SortRows").Invoke(selector,null);
            }
            private void ClearCabinRows()
            {
                foreach(var rect in cabinRows.Values)if(rect!=null)Destroy(rect.gameObject);
                cabinRows.Clear();remoteCabins=new CabinLabel[0];
            }
            private bool RefreshCabinLabels()
            {
                var next=(four!=null?four.Cabins():pair!=null?pair.CabinLabels():Enumerable.Empty<CabinLabel>()).OrderBy(c=>c.Id).ToArray();
                bool changed=next.Length!=remoteCabins.Length;
                for(int i=0;i<next.Length && !changed;i++){
                    var old=remoteCabins[i];var c=next[i];
                    changed=c.Seat!=old.Seat || c.Id!=old.Id || old.Name!=c.Name || old.Parent!=c.Parent || old.Status!=c.Status;
                }
                if(!changed)return false;
                remoteCabins=next;
                foreach(var id in cabinRows.Keys.Where(id=>!next.Any(c=>c.Id==id)).ToArray()){
                    var rect=cabinRows[id];cabinRows.Remove(id);
                    if(rect!=null){rect.gameObject.SetActive(false);Destroy(rect.gameObject);}
                }
                return true;
            }
            // Display the publisher's cabins only. No WorldContainer, native toggle,
            // fake world ID or ownership record is created by these labels.
            private void PlaceCabin(CabinLabel c,LocText sample,int order,bool folded,bool docked)
            {
                RectTransform rect;
                if(!cabinRows.TryGetValue(c.Id,out rect) || rect==null){
                    cabinRows[c.Id]=rect=Part(selector.worldRowContainer.transform,"GalaxyPeerCabin");
                    rect.sizeDelta=new Vector2(300,24);
                    var layout=rect.gameObject.AddComponent<LayoutElement>();
                    layout.minHeight=layout.preferredHeight=24;layout.preferredWidth=300;
                    var bg=rect.gameObject.AddComponent<Image>();
                    bg.raycastTarget=false;bg.color=new Color32(35,39,52,196);
                    var icon=Part(rect,"Icon");icon.anchorMin=icon.anchorMax=new Vector2(0,0.5f);
                    icon.sizeDelta=new Vector2(19,19);
                    var art=icon.gameObject.AddComponent<Image>();
                    art.sprite=Assets.GetSprite("ic_rocket");art.raycastTarget=false;art.preserveAspect=true;
                    var title=TextFor(rect,"Cabin",sample,0,78);
                    title.fontStyle=FontStyles.Normal;title.color=new Color32(212,216,230,255);
                    var state=TextFor(rect,"Phase",sample,0,9);
                    state.fontSize=12;state.fontSizeMax=12;state.alignment=TextAlignmentOptions.MidlineRight;
                    state.color=new Color32(146,213,221,255);
                }
                int x=docked?50:29;
                rect.Find("Icon").GetComponent<RectTransform>().anchoredPosition=new Vector2(x,0);
                var name=rect.Find("Cabin").GetComponent<TextMeshProUGUI>();
                name.rectTransform.offsetMin=new Vector2(x+16,0);
                name.text=string.IsNullOrWhiteSpace(c.Name)?"太空舱":c.Name;
                rect.Find("Phase").GetComponent<TextMeshProUGUI>().text=LocaleGT.T(c.Status);
                rect.SetSiblingIndex(order);rect.gameObject.SetActive(!folded);
            }
            private static bool ChartOnly(WorldContainer world,MultiToggle row)
            {
                return world!=null && !world.IsModuleInterior && row!=null && !row.gameObject.activeSelf &&
                    ChartVisible(world) && ClusterMapScreen.GetRevealLevel(world.GetComponent<ClusterGridEntity>())==ClusterRevealLevel.Visible;
            }
            private bool ChartChanged()
            {
                foreach(var item in selector.worldRows)
                    if(ChartOnly(ClusterManager.Instance.GetWorld(item.Key),item.Value)!=chartRows.ContainsKey(item.Key))return true;
                return false;
            }
            // Unclaimed chart discoveries have no native switch permission. This line is
            // just a label, not a synthetic world, selectable toggle or discovery event.
            private void ShowChartRow(WorldContainer world,LocText sample)
            {
                RectTransform rect;
                if(!chartRows.TryGetValue(world.id,out rect)){
                    rect=Part(selector.worldRowContainer.transform,"GalaxyChart"+world.id);
                    chartRows.Add(world.id,rect);
                    rect.sizeDelta=new Vector2(300,24);
                    var layout=rect.gameObject.AddComponent<LayoutElement>();
                    layout.minHeight=layout.preferredHeight=24;layout.preferredWidth=300;
                    var bg=rect.gameObject.AddComponent<Image>();
                    bg.raycastTarget=false;bg.color=new Color32(35,39,52,196);
                    var icon=Part(rect,"Icon");icon.anchorMin=icon.anchorMax=new Vector2(0,0.5f);
                    icon.anchoredPosition=new Vector2(29,0);icon.sizeDelta=new Vector2(20,20);
                    var sprite=icon.gameObject.AddComponent<Image>();
                    sprite.raycastTarget=false;sprite.preserveAspect=true;
                    sprite.sprite=world.GetComponent<ClusterGridEntity>().GetUISprite();
                    var title=TextFor(rect,"World",sample,46,10);
                    title.fontStyle=FontStyles.Normal;title.color=new Color32(212,216,230,255);
                }
                rect.Find("World").GetComponent<TextMeshProUGUI>().text=world.GetComponent<ClusterGridEntity>().Name;
            }
            private void RefreshGroups(SubscribedPlanet mark)
            {
                var worlds=ClusterManager.Instance;
                int start=worlds.GetStartWorld().id;
                int local=ValidFour(mark)?mark.FourSeat:mark.MapGuest?1:0;
                var sample=selector.worldRows[start].GetComponent<HierarchyReferences>().GetReference<LocText>("Label");
                var groups=Enumerable.Range(0,headings.Length).Select(x=>new List<int>()).ToArray();
                var floating=new List<int>();
                var cabins=new Dictionary<int,List<int>>();
                // Prefer actual native rows as soon as the world becomes selectable.
                foreach(int key in chartRows.Keys.ToArray()){
                    MultiToggle row;
                    if(selector.worldRows.TryGetValue(key,out row) && ChartOnly(worlds.GetWorld(key),row))continue;
                    chartRows[key].gameObject.SetActive(false);
                    Destroy(chartRows[key].gameObject);
                    chartRows.Remove(key);
                }
                foreach(var item in selector.worldRows){
                    var w=worlds.GetWorld(item.Key);
                    if(w==null || item.Value==null)continue;
                    if(!item.Value.gameObject.activeSelf){
                        if(!ChartOnly(w,item.Value))continue;
                        ShowChartRow(w,sample);
                    }
                    if(w.IsModuleInterior){
                        MultiToggle parent;
                        if(w.ParentWorldId!=w.id && selector.worldRows.TryGetValue(w.ParentWorldId,out parent) &&
                            parent!=null && parent.gameObject.activeSelf){
                            if(!cabins.ContainsKey(w.ParentWorldId))cabins[w.ParentWorldId]=new List<int>();
                            cabins[w.ParentWorldId].Add(w.id);
                        }else floating.Add(w.id);
                        continue;
                    }
                    if(ValidFour(mark)){
                        int seat=SeatOf(mark,w.id);
                        groups[seat>=0?seat:mark.FourHomes.Length].Add(w.id);
                        continue;
                    }
                    int group=w.id==start || PendingColony(mark,w.id) || (mine!=null && Array.IndexOf(mine,w.id)>=0)?local:
                        w.id==mark.Planet || (theirs!=null && Array.IndexOf(theirs,w.id)>=0) ||
                        (!mark.MapGuest && grants!=null && Array.IndexOf(grants,w.id)>=0)?1-local:2;
                    if(group!=2 && Reassigned(mark,w.id))group=1-group;
                    groups[group].Add(w.id);
                }
                int index=0;
                for(int i=0;i<headings.Length;i++){
                    var h=headings[i]??(headings[i]=CreateHeading(i,sample));
                    h.Root.SetSiblingIndex(index++);
                    h.Count.text=groups[i].Count.ToString();
                    h.Chevron.transform.localRotation=Quaternion.Euler(0,0,h.Folded?90:0);
                    foreach(int id in groups[i].OrderBy(id=>worlds.GetWorld(id).DiscoveryTimestamp).ThenBy(id=>id)){
                        PlaceRow(id,index++,16,h.Folded);
                        if(cabins.ContainsKey(id))foreach(int child in cabins[id])PlaceRow(child,index++,40,h.Folded);
                        foreach(var c in remoteCabins)if(c.Seat==i && c.Parent==id)PlaceCabin(c,sample,index++,h.Folded,true);
                    }
                    if(i==local)foreach(int id in floating)PlaceRow(id,index++,16,h.Folded);
                    foreach(var c in remoteCabins)
                        if(c.Seat==i && !groups[i].Contains(c.Parent))PlaceCabin(c,sample,index++,h.Folded,false);
                }
            }
            private void PlaceRow(int id,int order,int indent,bool folded)
            {
                RectTransform chart;
                if(chartRows.TryGetValue(id,out chart)){
                    chart.SetSiblingIndex(order);chart.gameObject.SetActive(!folded);
                    return;
                }
                var row=selector.worldRows[id];
                row.transform.SetSiblingIndex(order);
                var refs=row.GetComponent<HierarchyReferences>();
                refs.GetReference<RectTransform>("Indent").anchoredPosition=Vector2.right*indent;
                refs.GetReference<RectTransform>("Status").anchoredPosition=Vector2.right*(24-indent);
                Fold(row,folded);
            }
        }
    }
}
