using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private static readonly List<int> picks=new List<int>();
    private static bool selecting;
    private static string enrollNote;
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
        internal void Enroll(string file,int seat,int[] homes,Dictionary<int,int> owners,string keys,Guid epoch,bool solo){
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
                m.FourRulers=solo?Enumerable.Range(0,homes.Length).ToArray():m.FourRulers.Concat(new[]{last}).ToArray();
                m.FourSeat=seat;m.FourHomes=homes;m.FourId=Room.ToString("N");
                m.FourKeys=seat==0?keys:fresh?keys.Substring(32*seat,32):m.FourKeys;
                m.FourOwners=owners;
                m.OfflineClaims=owners.Where(p=>p.Value==seat).Select(p=>p.Key).ToArray();
                m.PeerClaims=owners.Where(p=>p.Value!=seat).Select(p=>p.Key).ToArray();
                if(!solo)m.Authority=epoch.ToString();
                if(!fresh){
                    Array.Resize(ref m.FourClosed,Math.Max(4,homes.Length));
                    Array.Resize(ref m.FourSeen,Math.Max(4,homes.Length));
                    if(m.ParkedBooks370!=null)Array.Resize(ref m.ParkedBooks370,Math.Max(4,homes.Length));
                }
                if(fresh){
                    m.FourBooks=new Dictionary<int,byte[]>();m.FourSeen=new string[Math.Max(4,homes.Length)];m.FourClosed=new string[Math.Max(4,homes.Length)];
                    m.FourHistory=FourColony(Room,seat).ToString("N");
                    m.Mining=m.PendingMine=m.OfflineOre=m.HeldPickup=m.SkyPending=null;
                    m.MineWindows=new List<long>();m.MineDebt=new Dictionary<int,float>();m.HostDug=new Dictionary<int,float>();
                    m.PublishedByWorld=new Dictionary<int,int>();m.ReceivedByWorld=new Dictionary<int,int>();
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
                if(fresh && homes[seat]>=0 && GroundCrew(home)==0)throw new IOException("不能分配没有复制人的殖民地");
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

    private sealed partial class FourSession {
        private bool CanEnroll(Assignment a){
            int id=-3-a.World;
            return Size<OpeningProtocol.SeatCapacity && a.Ship==Guid.Empty && a.From==0 && a.To==1 && Mark.FourOwners.ContainsKey(id) &&
                Mark.FourOwners[id]==0 && (me!=0 || GroundCrew(ClusterManager.Instance.GetWorld(id))>0);
        }
        private string StageEnroll(Assignment a){
            int id=-3-a.World;
            if(!CanEnroll(a))throw new IOException("请选择房主已登记且有复制人的附属星球");
            var homes=Mark.FourHomes.Concat(new[]{id}).ToArray();
            var owners=new Dictionary<int,int>(Mark.FourOwners);owners.Remove(id);
            var keys=Mark.FourKeys+Guid.NewGuid().ToString("N");
            var file=Path.Combine(Path.GetDirectoryName(FourPath(room,me)),FourName(room,me)+"-Add-"+a.Id.ToString("N").Substring(0,8)+".sav");
            if(me==0)new LocalStart(false,room,null,null).Enroll(InviteFile(room,Size,a.Id),Size,homes,owners,keys,a.Id,false);
            new LocalStart(me==0,room,null,null).Enroll(file,me,homes,owners,keys,a.Id,false);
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
