using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed class ColonyPrompt
        {
            internal SubscribedPlanet Marker;
            internal int World,Choice;
            internal JettisonableCargoModule.StatesInstance Module;
            internal bool Resume;
            internal string Error;
        }
        private static ColonyPrompt colonyPrompt;
        // Retain the recovery action if the winner closes the room first.
        private static PairRoom pendingRuling;
        private static PairRoom Arbitration(){
            if(pair!=null && pair.Dispute>=0)return pair;
            if(pendingRuling!=null && !pendingRuling.SameColony())pendingRuling=null;
            return pendingRuling;
        }
        private static bool ConfirmColony(int id,JettisonableCargoModule.StatesInstance module=null){
            var m=SkyMarker();
            if(!FreeColony(m,id))return false;
            if(m.ApprovedWorld==id && m.ColonyBackups.ContainsKey(id))return true;
            if(colonyPrompt!=null && colonyPrompt.Marker==m)return false;
            if(module==null && m.DeclinedWorld==id && Time.realtimeSinceStartup<m.RetryColony)return false;
            colonyPrompt=new ColonyPrompt{Marker=m,World=id,Module=module,Resume=!SpeedControlScreen.Instance.IsPaused};
            if(colonyPrompt.Resume)SpeedControlScreen.Instance.Pause(false);
            return false;
        }
        private static void TickColony(){
            var q=colonyPrompt;
            if(q!=null && (q.Marker==null || q.Marker!=SkyMarker() || !OfflineGuest())){
                colonyPrompt=null;q=null;
            }
            var arbitration=Arbitration();
            if(arbitration!=null){arbitration.TickRuling();return;}
            if(q==null || q.Choice==0)return;
            try{
                if(q.Choice==1){
                    if(!FreeColony(q.Marker,q.World))throw new IOException("星球归属已变化，请重新核对");
                    if(four!=null)q.Marker.ColonyBackups[q.World]=four.Checkpoint("Before-W"+q.World);
                    else q.Marker.ColonyBackups[q.World]=SaveHere("占领前 W"+q.World).Id.ToString();
                    q.Marker.ApprovedWorld=q.World;
                    q.Marker.DeclinedWorld=-1;
                }else{
                    q.Marker.DeclinedWorld=q.World;
                    q.Marker.RetryColony=Time.realtimeSinceStartup+30;
                }
                colonyPrompt=null;
                if(q.Resume && SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Unpause(false);
                if(q.Choice==1 && q.Module!=null && q.Module.gameObject!=null)
                    AccessTools.Method(typeof(JettisonableCargoModule.StatesInstance),"ChooseLanderLocation").Invoke(q.Module,null);
            }catch(Exception e){
                q.Choice=0;q.Error=e.GetBaseException().Message;Show(q.Error);
            }
        }
        private static string ColonyLabel(int id){
            var w=ClusterManager.Instance.GetWorld(id);
            return (w==null?"":w.GetProperName()+"  ")+"W"+id;
        }
        internal static bool ColonyDialog(SteamLobby ui,Rect area){
            if(four!=null && four.ConflictDialog(ui,area))return true;
            var q=colonyPrompt;
            var arb=Arbitration();
            bool dispute=arb!=null;
            if(!dispute && (q==null || q.Marker==null || q.Marker!=SkyMarker()))return false;
            ui.Card(area);
            float x=area.x+22,y=area.y+12,w=area.width-44;
            ui.Caption(new Rect(x,y,w,36),(dispute?"占领冲突   ·   ":"离线占领确认   ·   ")+ColonyLabel(dispute?arb.Dispute:q.World),1,18);
            if(dispute){arb.DrawRuling(ui,x,y,w);return true;}
            ui.Caption(new Rect(x,y+44,w,52),"请先与好友核对，确认对方没有占领这颗星球。离线期间双方看到的归属可能不同。",0,16);
            ui.Caption(new Rect(x,y+102,w,58),q.Error??(Reserved387(q.Marker,q.World)?LocaleGT.T("这是预留星。确认后先存档，使用登陆人员，不再选人。重连时若有冲突，由房主裁决。"):"确认后先保存占领前安全档。若双方都已占领，由房主决定归属。另一方可回档，或放弃星球并订阅对方。"),2,14);
            if(ui.KeyButton(new Rect(x,y+174,156,40),"暂不占领"))q.Choice=2;
            if(ui.KeyButton(new Rect(x+172,y+174,w-172,40),"已核对，确认占领",true,true))q.Choice=1;
            return true;
        }

        private sealed partial class PairRoom
        {
            internal int Dispute=-1;
            private byte ruling;
            private bool rulingConfirmed,releasing,released,armedRelease;
            private int rulingAction;
            private string releaseError;
            private readonly System.Collections.Generic.Queue<int> disputes=new System.Collections.Generic.Queue<int>();
            private byte[] LandingIntro(){
                var ids=replica.OfflineClaims??new int[0];
                if(ids.Length>64 || ids.Distinct().Count()!=ids.Length || ids.Any(id=>!FreeColony(replica,id)))
                    throw new InvalidDataException("离线占领记录与已有归属冲突");
                return ids.Select(id=>checked((byte)id)).ToArray();
            }
            private void ReadLandings(byte[] intro){
                if(intro==null || intro.Length==0)return;
                if(intro.Length>64 || intro.Distinct().Count()!=intro.Length)
                    throw new InvalidDataException("离线占领清单无效");
                foreach(int id in intro.OrderBy(n=>n)){
                    var w=ClusterManager.Instance.GetWorld(id);
                    if(w==null || w.IsModuleInterior || id==LocalWorld || id==RemoteWorld)
                        throw new InvalidDataException("离线占领星球无效");
                    if(PendingColony(replica,id))disputes.Enqueue(id);
                }
                if(disputes.Count>0)FinishDispute();
            }
            private void FinishDispute(){
                ruling=0;rulingAction=0;rulingConfirmed=armedRelease=released=false;
                pendingRuling=null;releaseError=null;
                Dispute=disputes.Count>0?disputes.Dequeue():-1;
                if(Dispute<0){
                    forcePublication=true;
                    Show("已确定星球归属，正在同步所有者进度");return;
                }
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                Show("W"+Dispute+" 离线占领冲突，等待房主决定");
            }
            private bool Keeping{get{return (ruling==1)==binding.Host;}}
            private void ReceiveRuling(PairPacket p){
                var msg=p.FlightMap;
                if(msg==null || msg.Length!=3 || msg[0]!=Dispute || msg[1]>2 || msg[2]>2 ||
                    p.Publication!=null || p.Freight!=null || p.Authority!=AuthorityId)
                    throw new InvalidDataException("占领冲突确认不匹配");
                if(binding.Host){
                    if(msg[1]!=0 && msg[1]!=ruling)throw new InvalidDataException("归属决定不一致");
                    if(ruling!=0 && msg[1]==ruling)rulingConfirmed=true;
                }else{
                    if(ruling!=0 && ruling!=msg[1])throw new InvalidDataException("归属决定已变化");
                    ruling=msg[1];rulingConfirmed=ruling!=0 && msg[2]!=0;
                }
                lastContact=Time.realtimeSinceStartup;
                if(msg[2]==2){
                    if(!rulingConfirmed || (!Keeping && !released))throw new InvalidDataException("尚未保存放弃星球的结果");
                    released=true;
                    if(!binding.Host)FinishDispute();
                }else if(rulingConfirmed && !Keeping && !releasing && !released)pendingRuling=this;
            }
            internal bool SameColony(){return replica!=null && replica==SkyMarker() && PendingColony(replica,Dispute);}
            internal void DrawRuling(SteamLobby ui,float x,float y,float w){
                if(ruling==0){
                    ui.Caption(new Rect(x,y+40,w,60),"双方都在离线期间占领了这里。已暂停跨星同步，两份星球进度均未覆盖。",0,16);
                    ui.Caption(new Rect(x,y+104,w,58),binding.Host?"请选择保留哪一方的星球。另一方可以回档，或放弃这颗星球并订阅所有者的进度。":"等待房主决定归属。请保持连接。",2,14);
                    if(binding.Host){
                        if(ui.KeyButton(new Rect(x,y+174,w/2-6,40),"保留房主的星球"))ruling=1;
                        if(ui.KeyButton(new Rect(x+w/2+6,y+174,w/2-6,40),"保留好友的星球"))ruling=2;
                    }
                    return;
                }
                ui.Caption(new Rect(x,y+44,w,38),"房主决定保留"+(ruling==1?"房主":"好友")+"的星球。",0,16);
                if(Keeping || releasing || released || !rulingConfirmed){
                    ui.Caption(new Rect(x,y+90,w,72),!rulingConfirmed?"正在确认归属…":Keeping?
                        "本机进度保留。等待对方选择回档或放弃星球，请保持连接。":"正在保存归属，等待接收所有者的数据。",2,15);
                    return;
                }
                ui.Caption(new Rect(x,y+82,w,80),releaseError??(armedRelease?
                    "确认放弃后，本方在此星球的人员、停靠载具和物资将被移除，不另做备份。其他星球保留当前进度。":
                    "回档会恢复占领前的整份存档。放弃星球只舍弃此处本方的人员、停靠载具和物资，随后直接订阅对方。"),2,14);
                if(pair!=this){
                    if(ui.KeyButton(new Rect(x,y+174,w,40),"连接已断开，返回联机面板"))pendingRuling=null;
                    return;
                }
                if(ui.KeyButton(new Rect(x,y+174,w/2-6,40),armedRelease?"返回":"回到占领前")){
                    if(armedRelease){armedRelease=false;releaseError=null;}else rulingAction=2;
                }
                if(ui.KeyButton(new Rect(x+w/2+6,y+174,w/2-6,40),armedRelease?"确认放弃并订阅":"放弃星球",true,true)){
                    if(armedRelease)rulingAction=3;else armedRelease=true;
                }
            }
            internal void TickRuling(){
                if(rulingAction==0 || !rulingConfirmed || Keeping || releasing || released)return;
                int choice=rulingAction;rulingAction=0;
                if(choice==3){
                    try{Relinquish();}
                    catch(Exception e){
                        releaseError=e.GetBaseException().Message;
                        if(committing==this){broken=true;fault=releaseError;}
                        Debug.LogWarning("[Galaxy Colony] release stopped "+e);
                    }
                    return;
                }
                string key;
                var f=replica.ColonyBackups.TryGetValue(Dispute,out key)?
                    LocalHistory(binding).FirstOrDefault(a=>a.Id.ToString()==key):null;
                if(f==null || !SameGeneration(f)){releaseError="未找到可直接读取的占领前安全档。请核对存档，或选择放弃星球。";return;}
                f.Verify();pendingRuling=null;
                DropHistoryLink();
                StageHistory(f,f.Branch,false);
            }
            private void Relinquish(){
                int id=Dispute;
                if(pair!=this || !SameColony() || !FreeColony(replica,id) || writing!=null || move!=null ||
                   committing!=null || !Game.Instance.CanSave() || !SpeedControlScreen.Instance.IsPaused ||
                   CurrentHead()!=head || FlightStamp()!=head)
                    throw new IOException("请保持暂停并等待存档就绪");
                DetachColony(id);
                if(binding.Host)replica.Grants=(replica.Grants??new int[0]).Concat(new[]{id}).Distinct().ToArray();
                pendingRuling=null;releasing=true;
                RefreshSubscriptions();
                BeginWrite(Ledger.Read(durable.Encode(true)));
            }
            internal void DetachColony(int id){
                var manager=ClusterManager.Instance;
                var world=manager.GetWorld(id);
                if(manager.activeWorldId==id)manager.SetActiveWorld(LocalWorld);
                var retiring=new System.Collections.Generic.List<Clustercraft>();
                ownerHolds=new System.Collections.Generic.List<MinionStorage>();
                bool packed=false;
                try{
                    // Reuse the owner transfer's native detach logic, discarding
                    // the payload locally. No losing inventory goes to the winner.
                    move=new Move{Id=Guid.NewGuid(),Before=AuthorityId,World=id,FromHost=binding.Host};
                    using(var w=new BinaryWriter(Stream.Null)){
                        bool crewed;WritePassengers(w,world,out crewed);
                        ExportVessels(w,retiring);
                    }
                    packed=true;
                }finally{
                    move=null;
                    var holds=ownerHolds;ownerHolds=null;
                    FinishHolds(holds,packed);
                }
                if(!fourCodec)MarkOwnershipDirty();
                foreach(var c in retiring){
                    c.GetComponent<FlightIdentity>().Retiring=true;
                    foreach(var module in c.ModuleInterface.ClusterModules)RetireStores(module.Get().gameObject);
                    c.DestroyCraftAndModules();
                }
                if(replica.OwnerBuildings!=null)replica.OwnerBuildings.Remove(id);
                replica.OfflineClaims=replica.OfflineClaims.Where(x=>x!=id).ToArray();
                if(replica.ColonyBackups!=null)replica.ColonyBackups.Remove(id);
                replica.Relinquished=(replica.Relinquished??new int[0]).Concat(new[]{id}).Distinct().ToArray();
            }
            private void CommitRelease(){
                if(Components.LiveMinionIdentities.GetWorldItems(Dispute).Count!=0)return;
                CommitTick();
                if(writing!=null)return;
                releasing=false;released=true;RefreshSubscriptions();
                Debug.Log("[Galaxy Colony] relinquished W"+Dispute+" saved, ready for subscription");
            }
        }
    }
}
