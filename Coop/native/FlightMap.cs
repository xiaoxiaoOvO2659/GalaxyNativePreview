using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static bool SplitFlight()
        {
            var mark=SaveGame.Instance==null?null:SaveGame.Instance.GetComponent<SubscribedPlanet>();
            return mark!=null && mark.Crewless;
        }
        // Movement alone never transfers ownership. A local ship can orbit a
        // foreign world, but cannot land, claim or traverse a tear offline.
        private static bool OfflineTrip(Clustercraft ship,bool launch){
            if(!SplitFlight() || !OfflineGuest() || ship==null || ship.ModuleInterface==null ||
                committing!=null || ClosingRoom || LandingPending(ship))return false;
            var marker=SkyMarker();
            if(marker.PendingMine!=null || (marker.Mining!=null && marker.Mining.Length>0 && marker.Mining[0]==1))return false;
            var tag=ship.GetComponent<FlightIdentity>();
            if(tag==null || (!launch && tag.Owner!=SaveLoader.Instance.GameInfo.colonyGuid.ToString()))return false;
            var modules=ship.ModuleInterface;
            if(launch && (modules.CurrentPad==null || !LocalScene(modules.CurrentPad.GetMyWorldId())))return false;
            var selector=modules.GetClusterDestinationSelector();
            if(selector==null)return false;
            var to=selector.GetDestination();
            if(!ClusterGrid.Instance.IsValidCell(to))return false;
            if(ClusterGrid.Instance.cellContents[to].Any(e=>e is TemporalTear))return four!=null && PublicRoom.SkyOnline() && !four.Locked(ship);
            return true;
        }
        [HarmonyPatch(typeof(ClusterTraveler),"AdvancePathOneStep")]
        private static class FlightStep
        {
            private static bool Prefix(ClusterTraveler __instance)
            {
                var craft=__instance.GetComponent<Clustercraft>();
                if(craft!=null && SplitFlight() && OfflineGuest())return OfflineTrip(craft,false);
                if(pair==null)return craft==null || !SplitFlight();
                return craft==null || pair.Permitted(craft);
            }
        }

        private sealed partial class PairRoom
        {
            // Only the host issues a lease for the next map edge. A changed
            // route invalidates the lease without touching the local cabin.
            private readonly Dictionary<int,AxialI[]> remotePaths=new Dictionary<int,AxialI[]>();
            private readonly HashSet<int> requestedClaims=new HashSet<int>();
            private readonly HashSet<int> contested=new HashSet<int>();
            private bool floorSet;
            private int[] knownGrants=new int[0];
            private static AxialI[] Route(Clustercraft ship)
            {
                var path=ship.GetComponent<ClusterTraveler>().CurrentPath;
                if(path==null || path.Count==0)return null;
                return new[]{ship.Location,path[0],path[path.Count-1]};
            }
            internal bool Permitted(Clustercraft ship)
            {
                if(fault!=null || !freightReady || Time.realtimeSinceStartup-lastContact>15f)return false;
                var tag=ship.GetComponent<FlightIdentity>();
                if(tag==null || tag.Retiring || tag.LandingCell>=0 || MiningLock(ship))return false;
                if(binding.Host)return true;
                var current=Route(ship);
                AxialI[] path;
                return current!=null && remotePaths.TryGetValue(ship.GetComponent<KPrefabID>().InstanceID,out path) &&
                    path.SequenceEqual(current);
            }
            private byte[] MapUpdate()
            {
                using(var stream=new MemoryStream())
                using(var w=new BinaryWriter(stream)){
                    if(!binding.PairedOrigin())return null;
                    if(!binding.Host){
                        remoteProposals.Clear();
                        foreach(var craft in Components.Clustercrafts.Items){
                            if(craft==null)continue;
                            var path=Route(craft);
                            if(path!=null)remoteProposals.Add(craft.GetComponent<KPrefabID>().InstanceID,path);
                        }
                    }
                    var routes=binding.Host?remotePaths:remoteProposals;
                    if(routes.Count>PairProtocol.FleetCount)throw new InvalidDataException("同时航行的火箭过多");
                    w.Write(routes.Count);
                    foreach(var path in routes){
                        w.Write(path.Key);
                        foreach(var p in path.Value){w.Write(p.r);w.Write(p.q);}
                    }
                    // Guest negative IDs declare an already settled local colony, not a request
                    // that could be silently denied and replaced by a remote publication.
                    var offline=replica.OfflineClaims??new int[0];
                    var claims=binding.Host?(savedGrants??new int[0]):requestedClaims.Except(offline)
                        .Concat(offline.Select(id=>~id)).ToArray();
                    // Negative complements are decisions on contested requests. Never
                    // disclose an uncommitted grant or a provisional host claim.
                    if(binding.Host)claims=claims.Concat(contested.Where(LocalPlanet).Select(id=>~id)).ToArray();
                    if(claims.Length>64)throw new InvalidDataException("归属列表过长");
                    w.Write(claims.Length);
                    foreach(int c in claims)w.Write(c);
                    // A freight checkpoint can predate the last publication the
                    // peer saved. Exchange only revision counters, never cargo.
                    w.Write(Math.Max(replica.Received,replica.ReceivedByWorld.Values.DefaultIfEmpty(0).Max()));
                    return stream.ToArray();
                }
            }
            private readonly Dictionary<int,AxialI[]> remoteProposals=new Dictionary<int,AxialI[]>();
            private void ApplyMap(byte[] frame)
            {
                if(frame==null || !binding.PairedOrigin()){
                    if(frame==null && !binding.PairedOrigin())return;
                    throw new InvalidDataException("星图会话不匹配");
                }
                using(var r=new CrewReader(frame)){
                    int n=r.ReadInt32();
                    if(n<0 || n>PairProtocol.FleetCount)throw new InvalidDataException("星图航线数异常");
                    var paths=new Dictionary<int,AxialI[]>();
                    for(int i=0;i<n;i++){
                        int id=r.ReadInt32();
                        var p=new AxialI[3];
                        for(int j=0;j<3;j++){
                            p[j]=new AxialI(r.ReadInt32(),r.ReadInt32());
                            if(!ClusterGrid.Instance.IsValidCell(p[j]))throw new InvalidDataException("星图坐标无效");
                        }
                        if(!AxialI.DIRECTIONS.Contains(p[1]-p[0]) ||
                            (p[1]!=p[2] && ClusterGrid.Instance.GetAsteroidAtCell(p[1])!=null))
                            throw new InvalidDataException("星图航段不可通行");
                        if(!binding.Host && (!remoteProposals.ContainsKey(id)|| !p.SequenceEqual(remoteProposals[id])))
                            throw new InvalidDataException("星图回执与请求不一致");
                        paths.Add(id,p);
                    }
                    int count=r.ReadInt32();
                    if(count<0 || count>64)throw new InvalidDataException("归属申请无效");
                    var grants=new HashSet<int>();
                    var denied=new HashSet<int>();
                    for(int i=0;i<count;i++){
                        int raw=r.ReadInt32();
                        int id=raw<0?~raw:raw;
                        if(grants.Contains(id) || denied.Contains(id))
                            throw new InvalidDataException("星球归属重复或冲突");
                        (raw<0?denied:grants).Add(id);
                        var w=ClusterManager.Instance.GetWorld(id);
                        if(w==null || w.IsModuleInterior || id==LocalWorld || id==RemoteWorld)
                            throw new InvalidDataException("无效的降落星球");
                    }
                    int revision=r.ReadInt32();
                    if(!r.IsFinished || revision<0 || revision==int.MaxValue)throw new InvalidDataException("未知星图事件或版本无效");
                    if(binding.Host){
                        var local=replica.OfflineClaims??new int[0];
                        var prior=replica.Grants??new int[0];
                        foreach(int id in denied){
                            if(Owns(id) || Reassigned(replica,id))
                                throw new InvalidDataException("W"+id+" 双方已占领，保留双方进度，请协商回档后再重连");
                            grants.Add(id);
                        }
                        if(local.Any(id=>!FreeColony(replica,id)))throw new InvalidDataException("离线占领记录与已有归属冲突");
                        if(prior.Any(id=>savedClaims!=null && savedClaims.Contains(id)))throw new InvalidDataException("本地归属与已分配星球冲突");
                        var added=grants.Where(id=>!Owns(id) && !Reassigned(replica,id) && !prior.Contains(id)).ToArray();
                        if(prior.Length+added.Length>64)throw new InvalidDataException("星球分配超限");
                        contested.Clear();
                        contested.UnionWith(grants.Where(id=>Owns(id) && !prior.Contains(id)));
                        if(local.Length!=0){
                            foreach(int id in local)replica.ColonyBackups.Remove(id);
                            replica.Claims=(replica.Claims??new int[0]).Concat(local).ToArray();
                            replica.OfflineClaims=null;
                            MarkOwnershipDirty();
                        }
                        if(added.Length!=0){
                            replica.Grants=prior.Concat(added).ToArray();
                            MarkOwnershipDirty();
                        }
                    }else{
                        var prior=replica.Claims??new int[0];
                        if(prior.Concat(knownGrants).Any(id=>!grants.Contains(id)) ||
                            grants.Any(id=>IsOriginalPeer(replica,id)||contested.Contains(id)) ||
                            denied.Any(id=>!requestedClaims.Contains(id) && !contested.Contains(id)))
                            throw new InvalidDataException("星球分配分叉，暂停降落");
                        foreach(int id in denied){
                            requestedClaims.Remove(id);
                            if(contested.Add(id))Show("W"+id+" 已归房主，等待该星球的订阅数据");
                        }
                        // A reconnect may replay a saved grant before the lander
                        // retries. Only a local pending landing may take ownership.
                        foreach(int id in grants){
                            bool offline=PendingColony(replica,id);
                            if(!requestedClaims.Remove(id) && !offline){
                                if(!prior.Contains(id) && !knownGrants.Contains(id))
                                    Show("W"+id+" 已预留，等待本地降落请求");
                                continue;
                            }
                            if(prior.Contains(id))continue;
                            if(offline){
                                if(!FreeColony(replica,id))throw new InvalidDataException("离线星球分配冲突 W"+id);
                                replica.ColonyBackups.Remove(id);
                                replica.OfflineClaims=replica.OfflineClaims.Where(x=>x!=id).ToArray();
                            }
                            replica.Claims=(replica.Claims??new int[0]).Concat(new[]{id}).ToArray();
                            MarkOwnershipDirty();
                            ClusterManager.Instance.GetWorld(id).SetDiscovered(true);
                        }
                        knownGrants=grants.ToArray();
                    }
                    remotePaths.Clear();
                    foreach(var path in paths)remotePaths.Add(path.Key,path.Value);
                    if(!floorSet){revisionFloor=revision;floorSet=true;}
                }
            }
        }
    }
}
