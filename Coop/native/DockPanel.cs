using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            private Clustercraft dockShip;
            private int lotIndex,riderIndex;
            private Button choosePassenger,sendPassenger;
            private TextMeshProUGUI riderLabel,boardingHint;
            private MinionIdentity shownRider;
            private Shipment PendingAt(AxialI at)
            {
                if(waiting==null)return null;
                var d=IsDock(waiting.Cargo)?ReadShipment(waiting.Cargo):pendingRider;
                return d!=null && d.Goods.Id==waiting.Id && d.At==at?d:null;
            }
            private Button changeShip,visit,connect,reject,selectLot,sendLot,takeLot;
            private TextMeshProUGUI stationList;
            private Button nextStock;
            private int stockIndex;
            private TextMeshProUGUI port,localName,linkText,loadText,unloadText;
            private GameObject shownSource;
            private Guid shownOffer,shownRequest;
            private bool HasShipment(AxialI at)
            {
                return PendingAt(at)!=null;
            }
            private void RefreshBerth(ClusterMapScreen screen,AxialI at)
            {
                var station=Station(at);
                if(!VisibleHex(at) || !OnlineDock() || screen.GetMode()!=ClusterMapScreen.Mode.Default ||
                    (station==null && !HasShipment(at))){CloseFleet();return;}
                var contacts=Here(at);
                if(contacts.Length>0){
                    SelectContact(screen,contacts.FirstOrDefault(f=>remoteLink!=null && f.Id==remoteLink.Own)??contacts[0]);
                    return;
                }
                if(inspector==null){
                    OpenPanel(screen);
                    if(inspector==null)return;
                    Caption(inspector.Find("Owner").GetComponent<TextMeshProUGUI>(),"公共星图  ·  "+HexLabel(at));
                    foreach(var name in new[]{"Previous","Next","Cabin","Updated"})inspector.Find(name).gameObject.SetActive(false);
                }
                Caption(shipTitle,station==null?(pendingRider!=null?"待接收乘员":"待领取货物"):Plain(station.Name));
                Caption(shipPhase,station==null?"等待本方确认接收":"公共太空站  ·  房主管理资源");
                Caption(shipTarget,station==null?"将本方火箭停在此格":"文物和数据银行由原版模块收集");
                Caption(shipInfo,Here(at).Length==0?"对方暂无火箭在此格":"点击星图格选择对方火箭");
                float height=DrawDock(at,null);
                inspector.sizeDelta=new Vector2(432,height);
                var parent=(RectTransform)screen.transform;
                inspector.localScale=Vector3.one*Mathf.Clamp(Mathf.Min((parent.rect.height-160)/height,parent.rect.width/960f),0.45f,1);
            }
            private void HideDock()
            {
                if(port==null)return;
                foreach(var c in new Component[]{choosePassenger,sendPassenger,riderLabel,boardingHint,stationList,nextStock,port,localName,linkText,loadText,unloadText,changeShip,visit,connect,reject,selectLot,sendLot,takeLot})
                    if(c!=null)c.gameObject.SetActive(false);
            }
            private void BuildDock()
            {
                riderLabel=Label(inspector,"Passenger",18,427,210,32,15,light);
                choosePassenger=Control("SelectPassenger","换人",230,427,64,()=>riderIndex++);
                sendPassenger=Control("SendPassenger","申请换乘",300,427,114,ProposeRider);
                boardingHint=Label(inspector,"BoardHint",18,467,396,27,14,subtle);
                stationList=Label(inspector,"Stock",18,430,300,32,15,teal);
                nextStock=Control("StockNext","下一项",326,430,88,()=>stockIndex++);
                port=Label(inspector,"Station",18,213,284,32,15,teal);
                visit=Control("Visit","访问本站",308,213,106,Visit);
                localName=Label(inspector,"Local",18,253,286,32,16,light);
                changeShip=Control("SwitchShip","换船",308,253,106,CycleShip);
                linkText=Label(inspector,"Link",18,293,198,32,15,teal);
                connect=Control("Connect","请求对接",220,293,108,Connect);
                reject=Control("Reject","拒绝",334,293,80,Reject);
                loadText=Label(inspector,"Load",18,339,211,32,15,light);
                selectLot=Control("NextLot","换货",230,339,64,()=>lotIndex++);
                sendLot=Control("SendLot","提出转运",300,339,114,Propose);
                unloadText=Label(inspector,"Unload",18,382,278,32,15,light);
                takeLot=Control("ReceiveLot","确认收货",300,382,114,Accept);
            }
            private static void SetAction(Button b,string text,bool enabled)
            {
                b.gameObject.SetActive(true);b.interactable=enabled;
                Caption(b.GetComponentInChildren<TextMeshProUGUI>(),text);
            }
            private bool Context(out AxialI at,out Contact c)
            {
                c=null;at=default(AxialI);
                if(inspector==null || pair!=this || !OnlineDock() || showCabin ||
                    ClusterMapScreen.Instance.GetMode()!=ClusterMapScreen.Mode.Default)return false;
                if(berthHex.HasValue)at=berthHex.Value;
                else if(fleet.TryGetValue(selectedFlight,out c))at=c.At;
                else return false;
                return ParkedHere(dockShip,at);
            }
            private void CycleShip()
            {
                AxialI at;Contact c;
                if(!Context(out at,out c))return;
                var list=PublishedShips().Where(s=>ParkedHere(s,at)).ToArray();
                if(list.Length>1)dockShip=list[(Array.IndexOf(list,dockShip)+1)%list.Length];
                lotIndex=0;
            }
            private void Visit()
            {
                AxialI at;Contact c;
                if(!Context(out at,out c) || Station(at)==null)return;
                var id=ObservationId(dockShip);
                visitor=visitor==id?Guid.Empty:id;
            }
            private bool RequestFor(Guid id,Contact c)
            {
                return c!=null && remoteLink!=null && remoteLink.Inviting && remoteLink.Other==id &&
                    remoteLink.Own==c.Id && remoteLink.Key!=declined && AllowedLink(remoteLink,false);
            }
            private bool ThisLink(Guid id,Contact c)
            {
                return link!=null && link.Own==id && c!=null && link.Other==c.Id && AllowedLink(link,true);
            }
            private void Connect()
            {
                AxialI at;Contact c;
                if(!Context(out at,out c) || !Parked(c))return;
                var id=ObservationId(dockShip);
                if(ThisLink(id,c)){Undock();return;}
                if(link!=null)return;
                bool requested=RequestFor(id,c);
                if((requested?remoteLink.Key:Guid.Empty)!=shownRequest)return;
                link=new Link{Own=id,Other=c.Id,Key=requested?remoteLink.Key:Guid.NewGuid(),At=at,Inviting=!requested};
                CheckLink();
            }
            private void Reject()
            {
                AxialI at;Contact c;
                if(!Context(out at,out c) || !RequestFor(ObservationId(dockShip),c) || remoteLink.Key!=shownRequest)return;
                declined=remoteLink.Key;
            }
            private void Propose()
            {
                AxialI at;Contact c;
                if(!Context(out at,out c) || !linked || !ThisLink(ObservationId(dockShip),c) || !DockReady())return;
                if(offer!=null){offer=null;return;}
                if(shownSource==null)return;
                var lot=Lots(dockShip).FirstOrDefault(v=>v.Source==shownSource);
                if(lot==null)return;
                lot.Id=Guid.NewGuid();offer=lot;
            }
            private void ProposeRider()
            {
                AxialI at;Contact c;
                if(!Context(out at,out c) || !linked || !ThisLink(ObservationId(dockShip),c) || !DockReady())return;
                if(offer!=null){if(offer.Passenger)offer=null;return;}
                if(!c.Cabin || shownRider==null || !Passengers(dockShip).Contains(shownRider))return;
                offer=new Lot{Id=Guid.NewGuid(),Source=shownRider.gameObject,Rider=Plain(shownRider.name)};
            }
            private void Accept()
            {
                AxialI at;Contact c;
                if(!Context(out at,out c) || writing!=null || MiningLock(dockShip))return;
                if(HasShipment(at)){
                    var d=PendingAt(at);
                    string why;
                    if(shownOffer==d.Goods.Id && CanReceiveLot(dockShip,d.Goods,out why))reroute=ObservationId(dockShip);
                    return;
                }
                string reason;
                if(!linked || !ThisLink(ObservationId(dockShip),c) || incomingLot==null || incomingLot.Id!=shownOffer ||
                    !CanReceiveLot(dockShip,incomingLot,out reason) || waiting!=null)return;
                approved=incomingLot;approvedAt=at;acceptId=incomingLot.Id;
                approvedFlight=acceptFlight=new Guid(dockShip.GetComponent<FlightIdentity>().Flight);
            }
            private float DrawDock(AxialI at,Contact c)
            {
                var station=Station(at);
                bool pending=HasShipment(at);
                var ships=PublishedShips().Where(s=>ParkedHere(s,at)).ToArray();
                if(station==null && !pending && (!Parked(c) || ships.Length==0)){HideDock();return 214;}
                if(port==null)BuildDock();
                if(!ships.Contains(dockShip)){
                    var preferred=link!=null?link.Own:remoteLink!=null?remoteLink.Other:visitor;
                    dockShip=ships.FirstOrDefault(s=>ObservationId(s)==preferred)??ships.FirstOrDefault();
                    lotIndex=0;
                }
                var id=dockShip==null?Guid.Empty:ObservationId(dockShip);
                port.gameObject.SetActive(true);
                stationList.gameObject.SetActive(false);nextStock.gameObject.SetActive(false);
                if(station!=null){
                    var row=new Stock(at);
                    bool relic=row.Inventory!=null && row.Inventory.Items.Any(IsRelic);
                    bool visiting=id!=Guid.Empty && visitor==id;
                    bool peer=Here(at).Any(x=>x.Id==remoteVisitor && Parked(x));
                    Caption(port,"公共站  ·  "+(relic?"有文物":"暂无文物")+(peer?"  ·  对方已到访":"")+
                        (visiting && row.Inventory!=null?"  ·  库存 "+row.Inventory.Items.Count+" 组":""));
                    if(visiting){
                        stationList.gameObject.SetActive(true);
                        var list=row.Inventory==null?null:row.Inventory.Items;
                        if(list==null || list.Count==0)Caption(stationList,"本站当前没有公共物资");
                        else{
                            if(stockIndex>=list.Count)stockIndex=0;
                            var item=list[stockIndex];
                            var prefab=Assets.TryGetPrefab(item.ID);
                            string name=prefab==null?item.ID.Name:Plain(prefab.GetProperName());
                            Caption(stationList,"本站  "+(stockIndex+1)+"/"+list.Count+"   "+name+"  "+item.Mass.ToString("0.###")+(item.IsEntity?" 件":" kg"));
                            SetAction(nextStock,"下一项",list.Count>1);
                        }
                    }
                    SetAction(visit,visiting?"结束访问":"访问本站",dockShip!=null);
                }else{Caption(port,pending?"待接收  ·  原交割格":"同格转运  ·  双方各自控制本船");visit.gameObject.SetActive(false);}
                localName.gameObject.SetActive(true);
                Caption(localName,dockShip==null?"请先将本方火箭停在此格":"本船   "+Plain(dockShip.Name));
                SetAction(changeShip,"换船 "+ships.Length,ships.Length>1);
                bool active=ThisLink(id,c),paired=active && linked,asked=!active && RequestFor(id,c);
                shownRequest=asked?remoteLink.Key:Guid.Empty;
                linkText.gameObject.SetActive(true);
                Caption(linkText,paired?"已对接  ·  独立控制":pending?"等待本方接收":active?"等待对方确认":asked?"对方请求对接":
                    link!=null?"已有对接，请先解除":!Parked(c)?"等待对方停稳":"尚未对接");
                SetAction(connect,paired?"解除对接":active?"撤回请求":asked?"接受对接":"请求对接",
                    dockShip!=null && Parked(c) && (active || link==null));
                reject.gameObject.SetActive(asked);
                foreach(var obj in new Component[]{loadText,selectLot,sendLot,choosePassenger,sendPassenger,riderLabel})obj.gameObject.SetActive(paired);
                unloadText.gameObject.SetActive(paired || pending);
                takeLot.gameObject.SetActive(paired || pending);
                boardingHint.gameObject.SetActive(paired || (pending && pendingRider!=null));
                float bottom=boardingHint.gameObject.activeSelf?498:pending?430:339;
                if(stationList.gameObject.activeSelf){
                    stationList.rectTransform.anchoredPosition=new Vector2(18,-bottom);
                    ((RectTransform)nextStock.transform).anchoredPosition=new Vector2(326,-bottom);
                    bottom+=44;
                }
                if(!paired && !pending)return bottom;
                if(paired){
                    var list=Lots(dockShip).ToArray();
                    if(lotIndex>=list.Length)lotIndex=0;
                    bool moving=offer!=null && offer.Passenger;
                    var crew=Passengers(dockShip);
                    if(riderIndex>=crew.Length)riderIndex=0;
                    shownRider=moving?(offer.Source==null?null:offer.Source.GetComponent<MinionIdentity>()):crew.ElementAtOrDefault(riderIndex);
                    Caption(riderLabel,moving?"待换乘  "+offer.Rider:!c.Cabin?"对方没有载人舱":shownRider==null?"本船无可换乘乘员":
                        "乘员  "+(riderIndex+1)+"/"+crew.Length+"  "+Plain(shownRider.name));
                    SetAction(choosePassenger,"换人",offer==null && crew.Length>1 && c.Cabin);
                    SetAction(sendPassenger,moving?"撤回换乘":"申请换乘",DockReady() && (moving || (offer==null && shownRider!=null && c.Cabin)));
                    var v=moving?null:offer??list.ElementAtOrDefault(lotIndex);
                    shownSource=v==null?null:v.Source;
                    Caption(loadText,moving?"等待对方接收乘员":v==null?"本船无可转运原料":"发出  "+StackText(v.Item));
                    SetAction(selectLot,"换货",list.Length>1 && offer==null);
                    SetAction(sendLot,moving?"换乘中":offer!=null?"撤回提议":!delivered?"交割中":"提出转运",DockReady() && v!=null);
                }
                var goods=pending?PendingAt(at).Goods:incomingLot;
                bool rider=goods!=null && goods.Passenger;
                Caption(boardingHint,rider?"接收后双方合并已解锁科技和已探索星图，不共享研究点数":
                    "换乘后乘员归对方，请为本船保留驾驶员");
                shownOffer=goods==null?Guid.Empty:goods.Id;
                string reason="本船未停稳";
                bool fits=goods!=null && dockShip!=null && CanReceiveLot(dockShip,goods,out reason);
                bool accepted=!pending && goods!=null && acceptId==goods.Id;
                Caption(unloadText,goods==null?"暂无接收请求":(rider?"换乘  "+goods.Rider:"收到  "+StackText(goods.Item))+(fits?"":" · "+reason));
                SetAction(takeLot,accepted?"已同意":rider?"接收乘员":pending?"领取入库":"确认收货",fits && !accepted && writing==null && !MiningLock(dockShip));
                return bottom;
            }
        }
    }
}
