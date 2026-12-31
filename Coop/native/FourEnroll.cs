using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static bool Selecting388;
    internal static MinionSelectScreen screen388;
    private static Game scene388;
    private static bool TryCrew388(){
        if(CrewOpen388 && screen388.isActiveAndEnabled)return true;
        screen388=null;
        scene388=Game.Instance;
        if(GameScreenManager.Instance==null || GameScreenManager.Instance.ssOverlayCanvas==null)return false;
        var prefabs=Resources.FindObjectsOfTypeAll<MinionSelectScreen>();
        var prefab=prefabs.FirstOrDefault(p=>!p.gameObject.scene.IsValid());
        if(prefab==null)return false;
        Selecting388=true;
        try{
            screen388=Util.KInstantiateUI<MinionSelectScreen>(prefab.gameObject,GameScreenManager.Instance.ssOverlayCanvas,true);
            screen388.Activate();
            return true;
        }catch(Exception e){
            Debug.LogWarning("[Galaxy Join] crew screen "+e);
            var abandoned=screen388;
            screen388=null;
            if(abandoned!=null)abandoned.Deactivate();
            throw new InvalidOperationException(LocaleGT.T("原版选人界面未能打开，请重新核对")+" "+e.Message);
        }finally{Selecting388=false;}
    }
    internal static bool CrewOpen388 {get{return scene388!=null && Game.Instance==scene388 && screen388!=null;}}
    // The normal new-game screen also picks a new colony name and save path.
    // This is already a named seat. Keep the path supplied by the transfer.
    [HarmonyPatch(typeof(BaseNaming),"GenerateBaseName")]
    private static class PreserveSeat388 {
        private static bool Prefix(BaseNaming __instance,KInputTextField ___inputField,KButton ___shuffleBaseNameButton){
            if(!Selecting388 && (!CrewOpen388 || __instance.GetComponent<MinionSelectScreen>()!=screen388))return true;
            ___inputField.text=SaveLoader.Instance.GameInfo.baseName;
            ___inputField.interactable=false;
            ___shuffleBaseNameButton.gameObject.SetActive(false);
            return false;
        }
    }
    [HarmonyPatch(typeof(MinionSelectScreen),"OnProceed")]
    private static class ReserveConfirm388 {
        [HarmonyPriority(Priority.First+100)]
        private static bool Prefix(MinionSelectScreen __instance){
            if(!CrewOpen388 || __instance!=screen388)return true;
            var mark=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            if(mark==null || (!mark.ReserveChoosing && (four==null || !four.SelectingObserver120)) || mark.SelectedCrew113!=null)return false;
            var cards=OpeningCompatibility.Cards(__instance);
            if(cards.Length==0 || cards.Any(c=>c==null || c.Stats==null))return false;
            mark.SelectedCrew113=cards.Select(c=>c.Stats).ToArray();
            if(mark.ReserveChoosing)mark.InitialPopulation=cards.Length;
            __instance.Deactivate();screen388=null;return false;
        }
    }
    private static readonly List<int> picks=new List<int>();
    private static bool selecting;
    private static string enrollNote;
    internal static int[] ActiveEdges387(int[] homes,int[] pairs){
        var active=new List<int>();
        for(int i=0;i+1<pairs.Length;i+=2)if(homes.Contains(pairs[i]) && homes.Contains(pairs[i+1])){
            active.Add(pairs[i]);active.Add(pairs[i+1]);
        }
        return active.ToArray();
    }
    private static string Invites {get{return Path.Combine(FreightRoot,"Four","Invites");}}
    private static string InviteFile(Guid room,int seat,Guid epoch){
        return Path.Combine(Invites,FourName(room,seat)+"-"+epoch.ToString("N").Substring(0,8)+".sav");
    }
    private static void PublishSeat(string file){
        File.Move(file+".stage",file);
        Debug.Log("[Galaxy Four] enrolled "+file);
    }
    internal static bool EnrollDone(SteamLobby ui){
        if(four==null || four.enrollPath==null)return false;
        string path=four.enrollPath;
        ui.Caption(new Rect(18,110,506,96),"已增员，请读取 "+Path.GetFileName(path)+" 后重新组房。"+(four.Mark.FourSeat==0?"只需把新生成的好友档交给新玩家。":""),0,16);
        if(ui.KeyButton(new Rect(18,222,506,40),"读取我的增员档",File.Exists(path)))LoadingOverlay.Load(()=>LoadScreen.DoLoad(path));
        if(four.Mark.FourSeat==0 && ui.KeyButton(new Rect(18,272,506,40),"打开好友档目录"))Application.OpenURL(new Uri(Invites).AbsoluteUri);
        return true;
    }
    private static bool EnrollChooser(SteamLobby ui,WorldContainer[] worlds){
        if(ui.KeyButton(new Rect(356,219,168,35),selecting?"返回双人邀请":"多人分档")){
            selecting=!selecting;picks.Clear();soloPage=0;enrollNote=null;
            if(selecting && !SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
        }
        if(!selecting)return false;
        picks.RemoveAll(id=>id>=0 && !worlds.Any(w=>w.id==id));
        ui.Caption(new Rect(20,219,330,36),"房主 + "+picks.Count+" 位好友  ·  选择星球或添加空席",1,15);
        int pages=Math.Max(1,(worlds.Length+1)/2);
        soloPage=Math.Max(0,Math.Min(soloPage,pages-1));
        int y=261;
        foreach(var w in worlds.Skip(soloPage*2).Take(2)){
            int i=picks.IndexOf(w.id);
            if(ui.KeyButton(new Rect(18,y,506,35),(i<0?"房主":"好友"+(i+1).ToString())+"   W"+w.id+"   "+w.GetProperName()+"  ·  "+GroundCrew(w)+" 人",i>=0 || (picks.Count<OpeningProtocol.SeatCapacity-1 && picks.Count(v=>v>=0)<worlds.Length-1),i>=0)){
                if(i>=0)picks.RemoveAt(i);else picks.Add(w.id);
                enrollNote=null;
            }
            y+=39;
        }
        if(ui.KeyButton(new Rect(18,340,183,34),"+ 暂不分配",picks.Count<OpeningProtocol.SeatCapacity-1 && worlds.Length>0)){
            picks.Add(-1);enrollNote=null;
        }
        string empty=string.Concat(picks.Select((v,k)=>v<0?(k+1).ToString()+" ":"").ToArray());
        ui.Caption(new Rect(206,340,189,34),empty.Length==0?"可稍后改派":"暂无星球 · 好友"+empty,0,14);
        if(ui.KeyButton(new Rect(399,340,126,34),"移除空席",empty.Length>0)){
            picks.RemoveAt(picks.LastIndexOf(-1));enrollNote=null;
        }
        if(ui.KeyButton(new Rect(18,382,87,32),"上页",soloPage>0))soloPage--;
        if(ui.KeyButton(new Rect(110,382,87,32),"下页",soloPage+1<pages))soloPage++;
        if(ui.KeyButton(new Rect(202,382,156,32),"生成独立档",picks.Count>0)){
            try{
                string file=ConvertParty(picks.ToArray());
                enrollNote="房主读入 "+Path.GetFileName(file)+"，从好友档目录分别发送对应文件。";
            }catch(Exception e){enrollNote=e.Message;}
        }
        if(ui.KeyButton(new Rect(363,382,162,32),"打开好友档目录",Directory.Exists(Invites)))Application.OpenURL(new Uri(Invites).AbsoluteUri);
        ui.Caption(new Rect(18,418,506,62),enrollNote??"暂不分配的好友可先只读查看，之后再接管星球。分档时房主留一颗有人的星球。",0,14);
        return true;
    }
    private static string ConvertParty(int[] targets){
        var worlds=SettledWorlds();
        var assigned=targets.Where(id=>id>=0).ToArray();
        if(!SoloGame || host!=null || FourSave || !Game.Instance.CanSave() || !SpeedControlScreen.Instance.IsPaused ||
           targets.Length<1 || targets.Length>=OpeningProtocol.SeatCapacity || targets.Any(id=>id< -1) || assigned.Distinct().Count()!=assigned.Length || worlds.Length<=assigned.Length ||
           assigned.Any(id=>!worlds.Any(w=>w.id==id)))throw new IOException("请先暂停并关闭原房间。房主须保留一颗有人的星球，已分配的星球不能重复。");
        var homes=new[]{worlds.First(w=>!targets.Contains(w.id)).id}.Concat(targets).ToArray();
        var owners=ClusterManager.Instance.WorldContainers.Where(w=>!w.IsModuleInterior && w.IsDiscovered && !homes.Contains(w.id)).ToDictionary(w=>w.id,w=>0);
        var idRoom=Guid.NewGuid();
        string keys=string.Concat(homes.Select(i=>Guid.NewGuid().ToString("N")).ToArray());
        var files=new List<string>();
        for(int i=homes.Length-1;i>=0;i--){
            string file=i==0?FourPath(idRoom,0):InviteFile(idRoom,i,idRoom);
            new LocalStart(i==0,idRoom,null,null).Enroll(file,i,homes,owners,keys,Guid.Empty,true);
            files.Add(file);
        }
        foreach(var file in files)PublishSeat(file);
        return files.Last();
    }

    private sealed partial class LocalStart {
        private HashSet<int> enrollOmit;
        internal void Enroll(string file,int seat,int[] homes,Dictionary<int,int> owners,string keys,Guid epoch,bool solo,bool online=false){
            var cm=ClusterManager.Instance;
            var m=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            if(m==null || File.Exists(file))throw new IOException("分档位置已占用或存档缺失");
            var before=typeof(SubscribedPlanet).GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly).ToDictionary(f=>f,f=>f.GetValue(m));
            var active=SaveLoader.GetActiveSaveFilePath();
            var prior=internalSave;
            var starts=cm.WorldContainers.Where(w=>w.IsStartWorld).ToArray();
            var start=AccessTools.Field(typeof(WorldContainer),"isStartWorld");
            int last=homes.Length-1;
            try{
                internalSave=true;continuing=true;fourHomes=homes;fourSeat=seat;
                var home=cm.GetWorld(StartAnchor(homes,seat));
                var away=cm.GetWorld(StartAnchor(homes,seat==0?1:0));
                bool fresh=solo || seat==last;
                // Only the new seat starts its own day count. Existing players keep
                // their original offset when the roster grows again.
                if(!solo && seat==last)m.CycleBase113=GameClock.Instance.GetCycle();
                if(!solo && Reserved387(m,homes[last])){
                    RememberReserves110(m);
                    m.ReserveIds=m.ReserveIds.Where(w=>w!=homes[last]).ToArray();
                    m.ReserveChoosing=seat==last;
                    if(m.ReserveChoosing)m.Enrollment390=online?epoch.ToString("N"):null;
                    if(m.ReserveChoosing)m.InitialPopulation=3;
                    if(m.ReservePairs!=null)m.FourWarpPairs=ActiveEdges387(homes.Concat(owners.Keys).ToArray(),m.ReservePairs);
                }
                m.FourRulers=solo?Enumerable.Range(0,homes.Length).ToArray():m.FourRulers.Concat(new[]{last}).ToArray();
                m.FourSeat=seat;m.FourHomes=homes;m.FourId=Room.ToString("N");
                m.FourKeys=seat==0?keys:fresh?keys.Substring(32*seat,32):m.FourKeys;
                m.FourOwners=owners;
                m.OfflineClaims=owners.Where(p=>p.Value==seat).Select(p=>p.Key).ToArray();
                m.PeerClaims=owners.Where(p=>p.Value!=seat).Select(p=>p.Key).ToArray();
                if(online){if(m.RosterBase389==0)m.RosterBase389=last;}
                else if(!solo){m.Authority=epoch.ToString();m.RosterBase389=0;}
                if(!fresh){
                    Array.Resize(ref m.FourClosed,Math.Max(4,homes.Length));
                    Array.Resize(ref m.FourSeen,Math.Max(4,homes.Length));
                    if(m.ParkedBooks370!=null)Array.Resize(ref m.ParkedBooks370,Math.Max(4,homes.Length));
                }
                if(fresh){
                    m.CrewTransfers=new Dictionary<int,string>();m.DeferredGoods=new Dictionary<string,byte[]>();
                    m.ParkedBooks370=null;m.Freight=m.OutgoingTech=m.ReturnTech=null;
                    m.LocalStories=new Dictionary<int,int>();m.OfferedStories=new Dictionary<int,int>();
                    m.FilmLocal=m.FilmSent=m.FilmReceived=m.FilmHandled=0;
                    m.PickupFrozen=false;m.HeldKg=0;m.HeldRelics=0;
                    m.FourBooks=new Dictionary<int,byte[]>();m.FourSeen=new string[Math.Max(4,homes.Length)];m.FourClosed=new string[Math.Max(4,homes.Length)];
                    m.FourHistory=FourColony(Room,seat).ToString("N");
                    m.Mining=m.PendingMine=m.OfflineOre=m.HeldPickup=m.SkyPending=null;
                    m.MineWindows=new List<long>();m.MineDebt=new Dictionary<int,float>();m.HostDug=new Dictionary<int,float>();
                    m.PublishedByWorld=new Dictionary<int,int>();m.ReceivedByWorld=new Dictionary<int,int>();
                    m.PreviewRows136=null;m.ReplicaStamps115=null;m.TakeoverCache115=null;
                    m.RootsByWorld=new Dictionary<int,int>();m.Snapshots=new Dictionary<int,byte[]>();m.OwnerBuildings=new Dictionary<int,byte[]>();
                    m.FourPending=new Dictionary<int,byte[]>();m.Received=0;
                }
                // Existing peers keep their own flights. All invitations are exported from P1.
                m.SplitFlightOwner=fresh?0:seat;
                enrollOmit=new HashSet<int>(cm.WorldContainers.Where(w=>!w.IsModuleInterior && SeatOf(m,w.id)!=seat).Select(w=>w.id));
                foreach(var ship in Components.Clustercrafts.Items){
                    if(ship==null || ship.ModuleInterface==null)continue;
                    int owner=ShipSeat(ship,m);
                    var cabin=ship.ModuleInterface.GetInteriorWorld();
                    if(owner!=seat && cabin!=null)enrollOmit.Add(cabin.id);
                }
                int count=Components.LiveMinionIdentities.Items.Count(x=>x!=null && !enrollOmit.Contains(x.GetMyWorldId()));
                if(fresh && !m.ReserveChoosing && homes[seat]>=0 && GroundCrew(home)==0)throw new IOException("不能分配没有复制人的殖民地");
                if(Components.LiveMinionIdentities.Items.Any(x=>x!=null && enrollOmit.Contains(x.GetMyWorldId()) &&
                   !cm.GetWorld(x.GetMyWorldId()).IsModuleInterior && SeatOf(m,x.GetMyWorldId())<0))throw new IOException("请先确认所有复制人所在星球的归属");
                m.SplitHome=1+(enrollOmit.Contains(home.id)?0:GroundCrew(home));m.SplitRoster=count;
                foreach(var w in starts)start.SetValue(w,false);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                WriteColony(file+".stage",seat==0,home,away);
            }finally{
                foreach(var w in starts)start.SetValue(w,true);
                foreach(var f in before)f.Key.SetValue(m,f.Value);
                SaveLoader.SetActiveSaveFilePath(active);internalSave=prior;
            }
        }
        private static int ShipSeat(Clustercraft c,SubscribedPlanet m){
            var p=c.ModuleInterface.CurrentPad;
            if(c.Status==Clustercraft.CraftStatus.Grounded && p!=null){
                int owner=SeatOf(m,p.GetMyWorldId());
                if(owner>=0)return owner;
            }
            if(c.Status==Clustercraft.CraftStatus.InFlight)return m.SplitFlightOwner;
            throw new IOException("请等待火箭起降完成并确认平台归属");
        }
        internal static bool FinishEnroll(SubscribedPlanet m){
            if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
            if(Components.LiveMinionIdentities.Count!=m.SplitRoster || GroundCrew(ClusterManager.Instance.GetStartWorld())!=m.SplitHome-1)
                throw new IOException("多人分档人员数量不符，请检查分档前存档");
            bool retiring=false;
            foreach(var c in Components.Clustercrafts.Items.ToArray()){
                if(c==null || c.ModuleInterface==null)continue;
                if(ShipSeat(c,m)!=m.FourSeat){
                    if(!c.GetComponent<FlightIdentity>().Retiring)PairRoom.RemoveSplitShip(c);
                    retiring=true;
                }else if(c.Status==Clustercraft.CraftStatus.InFlight){
                    var tag=c.GetComponent<FlightIdentity>();
                    if(string.IsNullOrEmpty(tag.Owner)){
                        tag.Source=StartAnchor(m.FourHomes,m.FourSeat);tag.Owner=tag.Launcher=SaveLoader.Instance.GameInfo.colonyGuid.ToString();
                        tag.Flight=Guid.NewGuid().ToString();
                    }
                }
            }
            if(retiring)return false;
            var home=ClusterManager.Instance.GetStartWorld();
            var first=Components.LiveMinionIdentities.GetWorldItems(home.id).FirstOrDefault();
            if(first!=null){
                ClusterManager.Instance.SetActiveWorld(home.id);
                CameraController.Instance.SnapTo(first.transform.position,9);
            }
            m.SplitHome=m.SplitRoster=m.SplitFlightOwner=0;
            return true;
        }
    }

    internal static void Select388(int i){if(four!=null)four.Choose388(i);}
    internal static bool CanAdd388 {get{return FourHost && four!=null && Seats<OpeningProtocol.SeatCapacity && four.Mark.ReserveIds!=null && four.Mark.ReserveIds.Length>0;}}
    internal static string NewCode388(){
        if(!CanAdd388 || fourServers==null)throw new IOException("No reserve available");
        int i=Seats-1;
        if(FourCodes.Length<=i){
            Array.Resize(ref FourCodes,i+1);Array.Resize(ref fourServers,i+1);
            FourCodes[i]=!string.IsNullOrEmpty(four.PendingCode390)?four.PendingCode390:SeatPrefix(i+2,i+2)+"-"+Convert.ToBase64String(Wire.Nonce()).TrimEnd('=').Replace('+','-').Replace('/','_');
        }
        ListenSeat(i);return FourCodes[i];
    }
    private static void SendReserve388(Visitor who,string path,int seat,Guid room){
        if(new FileInfo(path).Length>WorldProtocol.MaxSave)throw new IOException("Invitation exceeds save limit");
        var data=File.ReadAllBytes(path);
        MapContent.CheckHeader(path,MapContent.SaveMask());
        using(var hash=System.Security.Cryptography.SHA256.Create())
            who.Info=WorldProtocol.Info(room,data.Length,hash.ComputeHash(data));
        who.Seat=seat;who.Reserved=true;who.Save=data;who.Last=Time.realtimeSinceStartup;
        Debug.Log("[Galaxy Join] offered P"+(seat+1)+" bytes="+data.Length);
    }
    private sealed partial class FourSession {
        private Visitor invited388;
        private Guid released388;
        private string enrollmentKeys;
        internal void Choose388(int index){
            if(waiting390!=null || pending389!=null || !CanAdd388 || me!=0 || index<0 || VisitorIndex!=index || (fourServers!=null && index!=Size-1))return;
            if(!visitors[index].Supports390){Show(LocaleGT.T("在线增员需要新玩家更新至 0.3.90 或以上"));return;}
            invited388=visitors[index];chosen=Size;confirmKey=null;
            assignInfo=LocaleGT.T("分配预留星球给")+" "+invited388.Name+" · "+LocaleGT.T("确认后自动发档，无需其他玩家暂停");
        }
        private bool Valid388(){
            return invited388!=null && invited388.Save==null && Array.IndexOf(visitors,invited388)>=0 && Time.realtimeSinceStartup-invited388.Last<15;
        }
        private Assignment pending389;
        private Visitor pendingVisitor389;
        private void QueueReserve389(Assignment a){
            if(!FourHost || !CanEnroll(a) || a.Before!=Epoch || waiting390!=null || pending389!=null)throw new IOException("请重新选择在线好友和预留星球");
            a.OnlineReserve=true;
            pending389=a;pendingVisitor389=invited388;
            assignInfo=LocaleGT.T("等待房主本地写盘，其他玩家可继续经营");
        }
        private void CommitReserve389(){
            var a=pending389;
            if(a==null)return;
            if(!FourHost || instance==Guid.Empty || Frozen || change!=null || a.Before!=Epoch ||
               pendingVisitor389!=invited388 || !Valid388() || !Reserved387(Mark,-3-a.World) || !CanEnroll(a)){
                pending389=null;pendingVisitor389=null;
                assignInfo=LocaleGT.T("请重新选择在线好友和预留星球");return;
            }
            // Only the host takes a save barrier. No vote, guard change or guest checkpoint.
            if(Applying || committing!=null || activeSave!=null || !Game.Instance.CanSave() ||
               Mark.ImpactPlaying || Mark.StoryPlaying>0 || ownershipPending || retiring>=0)return;
            pending389=null;pendingVisitor389=null;
            try{
                Offer390(a);
            }catch(Exception e){
                enrollmentKeys=null;
                assignInfo=LocaleGT.T("增员未完成，请核对新席位档")+" "+e.GetBaseException().Message;
                Show(assignInfo);Debug.LogWarning("[Galaxy Join] "+e);
            }
        }
        // A valid existing seat may learn only an append-only suffix from its host.
        // Never replace local worlds, transaction books, or an existing owner here.
        private void ReadGrowth389(BinaryReader r,bool decision=false){
            if(me==0 || r.ReadInt32()!=sequence || new Guid(r.ReadBytes(16))!=room || r.ReadByte()!=Size)
                throw new InvalidDataException("Invalid roster update");
            int original=r.ReadByte(),n=r.ReadByte();
            if(original<2 || original>Size || n<=Size || (Mark.RosterBase389!=0 && Mark.RosterBase389!=original))
                throw new InvalidDataException("Invalid roster generation");
            var add=new List<int>();
            for(int i=Size;i<n;i++){
                int world=r.ReadInt32();
                // A previously registered reserve can reappear as a home after a host rollback.
                // Retain the local claim for the existing reserve arbitration protocol.
                int previous;
                if(!WasReserve110(Mark,world) || world<0 || Mark.FourHomes.Contains(world) ||
                   (Mark.FourOwners.TryGetValue(world,out previous) && previous==me && !PendingColony(Mark,world)) ||
                   add.Contains(world) || ClusterManager.Instance.GetWorld(world)==null)
                    throw new InvalidDataException("Invalid reserve W"+world);
                add.Add(world);
            }
            long body=r.BaseStream.Position;
            if(r.ReadByte()!=1 || (!decision && r.ReadInt32()!=sequence))throw new InvalidDataException("Missing roster response");
            r.BaseStream.Position=body;
            Mark.RosterBase389=original;
            foreach(int world in add)AppendSeat389(world);
            Debug.Log("[Galaxy Join] roster delta P"+(me+1)+" added="+add.Count+" seats="+Size+" paused="+SpeedControlScreen.Instance.IsPaused);
        }
        private static byte[,][] Grow388(byte[,][] old,int size){
            var copy=new byte[size,size][];
            for(int i=0;i<size-1;i++)for(int j=0;j<size-1;j++)copy[i,j]=old[i,j];
            return copy;
        }
        private void AppendSeat389(int id){
            int added=Size,n=added+1;
            if(Mark.RosterBase389==0)Mark.RosterBase389=added;
            var homes=Mark.FourHomes.Concat(new[]{id}).ToArray();
            var rulers=Mark.FourRulers.Concat(new[]{added}).ToArray();
            RememberReserves110(Mark);
            var pairs=Mark.ReservePairs==null?Mark.FourWarpPairs:ActiveEdges387(homes.Concat(Mark.FourOwners.Keys.Where(w=>w!=id)).ToArray(),Mark.ReservePairs);
            var expandedMail=Grow388(mail,n);var expandedSecrets=Grow388(secrets,n);
            Mark.ReserveIds=(Mark.ReserveIds??new int[0]).Where(x=>x!=id).ToArray();
            if(me!=0 && Mark.FourOwners.Remove(id)){
                Mark.PeerClaims=Mark.FourOwners.Where(x=>x.Value!=me).Select(x=>x.Key).ToArray();
            }
            Mark.FourHomes=homes;Mark.FourRulers=rulers;Mark.FourWarpPairs=pairs;
            RoomSize=n;
            if(me==0)Mark.FourKeys=enrollmentKeys;
            enrollmentKeys=null;
            Array.Resize(ref Mark.FourClosed,Math.Max(4,n));Array.Resize(ref Mark.FourSeen,Math.Max(4,n));
            if(Mark.ParkedBooks370!=null)Array.Resize(ref Mark.ParkedBooks370,Math.Max(4,n));
            mail=expandedMail;secrets=expandedSecrets;
            Array.Resize(ref team,n);team[added]=new TeamChannel();
            Array.Resize(ref lanes,Math.Max(4,n));links[added]=new Pipe();
            inbox[added]=new Queue<string>();chatOut[added]=new Queue<string>();
            LoadNames();lanes[added]=new PairRoom(Mark,added,this);
            linkSaved=false;next=0;
            // A paused host may receive this world's first snapshot before a sim tick.
            RefreshSubscriptions();
            if(pairs!=null && SeatOf(Mark,WarpPairs.To(pairs,id))==me)probe=0;
        }
        private bool CanEnroll(Assignment a){
            int id=-3-a.World;
            return Size<OpeningProtocol.SeatCapacity && a.Ship==Guid.Empty && a.From==0 && a.To==1 && (Reserved387(Mark,id)?!PendingColony(Mark,id) && !Disputed(id) && !Mark.FourOwners.ContainsKey(id) && !Mark.FourHomes.Contains(id) && GroundCrew(ClusterManager.Instance.GetWorld(id))==0:
                Mark.FourOwners.ContainsKey(id) && Mark.FourOwners[id]==0 && (me!=0 || GroundCrew(ClusterManager.Instance.GetWorld(id))>0));
        }
        private string StageEnroll(Assignment a){
            int id=-3-a.World;
            if(!CanEnroll(a))throw new IOException("请选择房主已登记且有复制人的附属星球");
            var homes=Mark.FourHomes.Concat(new[]{id}).ToArray();
            var owners=new Dictionary<int,int>(Mark.FourOwners);owners.Remove(id);
            var keys=Mark.FourKeys+Guid.NewGuid().ToString("N");
            if(a.OnlineReserve && me==0)enrollmentKeys=keys;
            var file=Path.Combine(Path.GetDirectoryName(FourPath(room,me)),FourName(room,me)+"-Add-"+a.Id.ToString("N").Substring(0,8)+".sav");
            if(me==0)new LocalStart(false,room,null,null).Enroll(InviteFile(room,Size,a.Id),Size,homes,owners,keys,a.Id,false,a.OnlineReserve);
            new LocalStart(me==0,room,null,null).Enroll(file,me,homes,owners,keys,a.Id,false,a.OnlineReserve);
            return file;
        }
        private void ReleaseEnroll(Assignment a){
            PublishSeat(a.File);
            if(me==0)PublishSeat(InviteFile(room,Size,a.Id));
            Atomic(Guard,"A",Branch,a.Id.ToString("N"));
            a.Finished=true;
            SteamLobby.Instance.FourFailure("增员完成，请各自读取新档");
            blocked=true;
            reason="请读取 "+Path.GetFileName(a.File);
            enrollPath=a.File;
            Show(reason);
        }
        internal string enrollPath;
    }
 }
}
