using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    internal static bool UpgradeInvitation {get{return SaveInvitation && pair.upgradeKey!=Guid.Empty;}}
    private static bool requestUpgrade;
    internal static void QueueUpgrade(){
        if(pair==null || !pair.IsPointHost || saveRoom!=null || pair.pointStage!=0)return;
        QueuePoint();requestUpgrade=true;
    }
    private sealed partial class PairRoom {
        internal Guid upgradeKey;
        private string upgradePlan,stagedUpgrade;
        internal string upgraded;
        private int[] Homes {get{return binding.Host?new[]{LocalWorld,RemoteWorld}:new[]{RemoteWorld,LocalWorld};}}
        private Dictionary<int,int> Ownership(){
            var map=new Dictionary<int,int>();
            foreach(var w in ClusterManager.Instance.WorldContainers.Where(w=>!w.IsModuleInterior)){
                if(PeerPlanet(replica,w.id))map.Add(w.id,binding.Host?1:0);
                else if(LocalPlanet(w.id) || binding.Additional(w.id))map.Add(w.id,binding.Host?0:1);
            }
            if(!Homes.All(map.ContainsKey))throw new IOException("请确认两颗初始星球归属");
            return map;
        }
        private string PlanUpgrade(){
            if(!CanPoint() || Moving || fourLane || !binding.PairedOrigin() || !delivered ||
               replica.PendingMine!=null || replica.HeldPickup!=null || replica.PickupFrozen ||
               replica.OfflineOre!=null || replica.OutgoingTech!=null || replica.StoryPlaying!=0 || replica.ImpactPlaying ||
               (replica.SkyPending!=null && replica.SkyPending.Length>0) || skyInbox!=null || mineInbox!=null ||
               (mining!=null && mining.State==Requested) || offer!=null || staged!=null)
                throw new IOException("请等待交割、采矿及剧情结算后再升级");
            bool pinned;
            var history=HistoryKey(replica,binding.Host,out pinned);
            string owners=string.Join(",",Ownership().OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value).ToArray());
            return Stamp(System.Text.Encoding.UTF8.GetBytes(binding.Binding+"|"+CurrentBranch()+"|"+history+"|"+owners));
        }
        private void StageUpgrade(){
            if(upgradeKey==Guid.Empty)return;
            if(PlanUpgrade()!=upgradePlan)throw new IOException("双方交割记录或星球归属不同，请先核对双人档");
            int seat=binding.Host?0:1;
            var path=FourPath(point,seat);
            var writer=new LocalStart(binding.Host,point,null,null);
            writer.ConvertPair(path,seat,Homes,Ownership(),upgradeKey,binding.Local,binding.Peer);
            stagedUpgrade=path;
        }
        private void FinishUpgrade(){
            if(stagedUpgrade==null || PlanUpgrade()!=upgradePlan)throw new IOException("升级期间归属或交割记录变化，请重新发起");
            PublishSeat(stagedUpgrade);upgraded=stagedUpgrade;
            vaultNote="已保留双人档。请双方读取 "+Path.GetFileName(upgraded)+"，从多人房间继续。";
            Show(vaultNote);
        }
    }
    private sealed partial class LocalStart {
        // Both old saves are retained. The new room begins after a jointly sealed,
        // fully settled boundary and never replays parcels from the old ledger.
        internal void ConvertPair(string file,int seat,int[] homes,Dictionary<int,int> owners,Guid key,Guid local,Guid peer){
            var m=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            var cm=ClusterManager.Instance;
            if(m==null || File.Exists(file) || File.Exists(file+".stage"))throw new IOException("升级档路径已占用");
            var before=typeof(SubscribedPlanet).GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly).ToDictionary(f=>f,f=>f.GetValue(m));
            var undo=new List<System.Action>();
            var active=SaveLoader.GetActiveSaveFilePath();bool prior=internalSave;
            try{
                internalSave=true;continuing=true;fourHomes=homes;fourSeat=seat;enrollOmit=new HashSet<int>();
                m.FourRulers=homes.Select(w=>owners[w]).ToArray();
                m.FourSeat=seat;m.FourHomes=homes;m.FourId=Room.ToString("N");
                m.FourKeys=(seat==0?Guid.NewGuid().ToString("N"):"")+key.ToString("N");
                m.FourOwners=owners.Where(x=>!homes.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value);
                m.OfflineClaims=m.FourOwners.Where(x=>x.Value==seat).Select(x=>x.Key).ToArray();
                m.PeerClaims=m.FourOwners.Where(x=>x.Value!=seat).Select(x=>x.Key).ToArray();
                m.FourBooks=new Dictionary<int,byte[]>();m.FourSeen=new string[4];m.FourClosed=new string[4];
                m.FourHistory=FourColony(Room,seat).ToString("N");
                m.FourPending=new Dictionary<int,byte[]>();
                m.Claims=m.Grants=m.Flipped=m.Relinquished=null;
                m.Authority=m.PreviousAuthority=m.Assignment=m.SaveBranch=m.ClosedTransfer=null;
                m.Freight=m.Sky=m.Mining=m.Flights=m.Cabin=m.Latest=m.ReturnTech=m.Handoff=null;
                m.Published=m.Roots=m.Received=0;
                m.PublishedByWorld=new Dictionary<int,int>();m.ReceivedByWorld=new Dictionary<int,int>();
                m.RootsByWorld=new Dictionary<int,int>();
                foreach(var craft in Components.Clustercrafts.Items){
                    if(craft==null)continue;
                    var tag=craft.GetComponent<FlightIdentity>();if(tag==null)continue;
                    string owner=tag.Owner,launcher=tag.Launcher;
                    undo.Add(()=>{tag.Owner=owner;tag.Launcher=launcher;});
                    if(owner==local.ToString())tag.Owner=FourColony(Room,seat).ToString();
                    if(owner==peer.ToString())tag.Owner=FourColony(Room,1-seat).ToString();
                    if(launcher==local.ToString())tag.Launcher=FourColony(Room,seat).ToString();
                    if(launcher==peer.ToString())tag.Launcher=FourColony(Room,1-seat).ToString();
                }
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                WriteColony(file+".stage",seat==0,cm.GetWorld(homes[seat]),cm.GetWorld(homes[1-seat]));
            }finally{
                foreach(var f in before)f.Key.SetValue(m,f.Value);
                foreach(var restore in undo)restore();
                SaveLoader.SetActiveSaveFilePath(active);internalSave=prior;
            }
        }
    }
 }
}
