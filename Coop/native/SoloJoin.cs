using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static WorldContainer soloChoice;
        private static int soloPage;
        internal static bool SoloGame{
            get{return GameReady(Game.Instance) && Game.Instance.GameStarted() && !PairConfigured && !mirrorScene &&
                !loadingMirror && localStart==null && guest==null && (Opening==null || !Opening.Split || Opening.Continuing);}
        }
        internal static bool HasSoloSelection{get{return SoloGame && soloChoice!=null;}}
        private static int GroundCrew(WorldContainer w){return Components.LiveMinionIdentities.GetWorldItems(w.id).Count;}
        private static WorldContainer[] SettledWorlds(){
            return ClusterManager.Instance.WorldContainers.Where(w=>w!=null && !w.IsModuleInterior &&
                w.IsDiscovered && GroundCrew(w)>0).OrderByDescending(w=>w.IsStartWorld).ThenBy(w=>w.id).ToArray();
        }
        private static void SelectSolo(int id){
            if(!SoloGame || host!=null)throw new InvalidOperationException("请先载入单人殖民地并关闭原房间");
            var candidates=SettledWorlds();
            var choice=candidates.SingleOrDefault(w=>w.id==id);
            if(choice==null || candidates.Length<2)throw new InvalidOperationException("双方各需保留一颗有复制人的星球");
            if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
            soloChoice=choice;
            Show("已选 W"+id+" 给好友，请开房邀请。原单人档保留。");
        }
        internal static bool SoloChooser(SteamLobby ui){
            if(HasSoloSelection){
                if(ui.KeyButton(new Rect(360,226,166,34),"重选星球"))soloChoice=null;
                return !HasSoloSelection;
            }
            var worlds=SettledWorlds();
            if(EnrollChooser(ui,worlds))return true;
            ui.Caption(new Rect(20,219,330,36),"转双人   ·   选择交给好友的星球",1,16);
            if(worlds.Length<2){
                ui.Caption(new Rect(20,270,500,100),"好友可以暂不分配星球。点右上方「多人分档 2–4 人」，添加暂不分配的席位。",2,16);return true;
            }
            int pages=(worlds.Length+2)/3;soloPage=Math.Max(0,Math.Min(soloPage,pages-1));
            int i=0;
            foreach(var w in worlds.Skip(soloPage*3).Take(3)){
                if(ui.KeyButton(new Rect(18,263+44*i++,506,39),w.GetProperName()+"   W"+w.id+"     ·     "+GroundCrew(w)+" 名复制人"+(w.IsStartWorld?"    初始星球":""))){
                    try{SelectSolo(w.id);}catch(Exception e){Show(e.Message);}
                }
            }
            if(pages>1){
                if(ui.KeyButton(new Rect(18,397,140,30),"上一页",soloPage>0))soloPage--;
                ui.Caption(new Rect(240,397,80,30),(soloPage+1)+" / "+pages);
                if(ui.KeyButton(new Rect(384,397,140,30),"下一页",soloPage+1<pages))soloPage++;
            }
            ui.Caption(new Rect(20,pages>1?430:403,503,60),"好友接管所选星球及原有人员。其他殖民地留给房主。加入时生成两份联机档，保留原单人存档。",3,14);
            return true;
        }
        internal static void ShowSoloSelection(SteamLobby ui){
            if(!HasSoloSelection)return;
            ui.Caption(new Rect(20,278,500,44),"好友接管    "+ColonyLabel(soloChoice.id)+"   ·   "+GroundCrew(soloChoice)+" 人",1,17);
            ui.Caption(new Rect(20,328,500,110),"请保持暂停。好友从主菜单接受 Steam 邀请或用 TCP 加入。双方自动载入独立联机档，原单人档不变。\n\n其他星球和航行中的火箭由房主经营。",0,15);
            if(HasOpeningTcp && ui.KeyButton(new Rect(20,449,240,34),"关闭 TCP 房间"))ToggleOpeningTcp();
        }
        private static Guid SoloRoom(){
            if(!HasSoloSelection || !SpeedControlScreen.Instance.IsPaused)
                throw new InvalidDataException("请确认分配的星球并暂停游戏后重新邀请");
            var worlds=SettledWorlds();
            if(!worlds.Contains(soloChoice) || worlds.Length<2)throw new InvalidDataException("人员位置已变化，请重新选择星球");
            var home=worlds.First(w=>w!=soloChoice);
            var id=Guid.NewGuid().ToByteArray();id[14]=checked((byte)home.id);id[15]=checked((byte)soloChoice.id);
            return new Guid(id);
        }
        private sealed partial class LocalStart
        {
            private bool continuing,retired;
            private string finalPath;
            private readonly List<int> closingCabins=new List<int>();
            internal void StageSolo(){
                continuing=true;finalPath=PathName;
                if(File.Exists(finalPath))throw new IOException("分档目标已存在，请重新创建房间");
                PathName=CachePath(IsHost?"solo-host":"solo-guest");
            }
            internal byte[] SplitExisting(){
                byte required=MapContent.SaveMask();
                if(Opening==null || !Opening.Continuing || Opening.Common==0 || (Opening.Common&required)!=required)
                    throw new InvalidDataException("好友缺少当前单人存档需要的 DLC");
                var cm=ClusterManager.Instance;
                var ids=Room.ToByteArray();
                var home=cm.GetWorld(ids[14]);var away=cm.GetWorld(ids[15]);
                if(home==null || away!=soloChoice || GroundCrew(home)==0 || GroundCrew(away)==0)throw new InvalidDataException("无法分配空星球");
                var active=SaveLoader.GetActiveSaveFilePath();
                var remote=CachePath("solo-export");
                try{
                    WriteColony(remote,false,away,home);
                    var size=new FileInfo(remote).Length;
                    if(size<16 || size>WorldProtocol.MaxSave)throw new InvalidDataException("存档超过当前联机传输上限");
                    var data=File.ReadAllBytes(remote);
                    WriteColony(PathName,true,home,away);
                    Show("已生成独立联机档，正在发送 W"+away.id);
                    return data;
                }finally{
                    SaveLoader.SetActiveSaveFilePath(active);
                    if(File.Exists(remote))File.Delete(remote);
                }
            }
            private static bool GuestShip(Clustercraft c,int target){
                var pad=c.ModuleInterface.CurrentPad;
                if(c.Status==Clustercraft.CraftStatus.Grounded){
                    if(pad==null)throw new IOException("火箭平台尚未就绪，请等待后再邀请");
                    return pad.GetMyWorldId()==target;
                }
                if(c.Status!=Clustercraft.CraftStatus.InFlight)throw new IOException("请等火箭起降完成再邀请好友");
                return false;
            }
            private HashSet<int> ExcludedWorlds(bool hostRole,WorldContainer home,WorldContainer away){
                if(!continuing)return new HashSet<int>{away.id};
                int target=hostRole?away.id:home.id;
                var excluded=new HashSet<int>(ClusterManager.Instance.WorldContainers.Where(w=>!w.IsModuleInterior && (w.id==target)==hostRole).Select(w=>w.id));
                foreach(var ship in Components.Clustercrafts.Items){
                    if(ship==null || ship.ModuleInterface==null)continue;
                    var cabin=ship.ModuleInterface.GetInteriorWorld();
                    if(GuestShip(ship,target)==hostRole && cabin!=null)excluded.Add(cabin.id);
                }
                return excluded;
            }
            private void MarkConversion(SubscribedPlanet m,bool hostRole,WorldContainer home,WorldContainer away,List<System.Action> undo){
                var extras=ClusterManager.Instance.WorldContainers.Where(w=>w!=home && w!=away && !w.IsModuleInterior &&
                    (w.IsDiscovered || GroundCrew(w)!=0)).OrderBy(w=>w.id).ToArray();
                if(extras.Length>64 || extras.Any(w=>!w.IsDiscovered))throw new InvalidDataException("存在无法确认归属的殖民地");
                foreach(var w in extras){
                    if(w.IsStartWorld){
                        var start=AccessTools.Field(typeof(WorldContainer),"isStartWorld");
                        start.SetValue(w,false);undo.Add(()=>start.SetValue(w,true));
                    }
                }
                var old=m.Claims;var peers=m.PeerClaims;
                var time=m.MineSaved;
                undo.Add(()=>{m.Claims=old;m.PeerClaims=peers;m.SplitRoster=m.SplitHome=0;m.MineSaved=time;});
                m.Claims=hostRole?extras.Select(w=>w.id).ToArray():null;
                m.PeerClaims=hostRole?null:extras.Select(w=>w.id).ToArray();
                var omit=ExcludedWorlds(hostRole,home,away);
                m.SplitRoster=Components.LiveMinionIdentities.Items.Count(p=>p!=null && !omit.Contains(p.GetMyWorldId()));
                m.SplitHome=GroundCrew(home);
            }
            private bool FinishSolo(){
                var marker=SkyMarker();
                if(marker==null || !marker.Crewless || marker.MapGuest==IsHost || marker.SplitHome<1 ||
                    marker.Peer!=Colony(!IsHost).ToString() || SaveLoader.Instance.GameInfo.colonyGuid!=Colony(IsHost))
                    throw new InvalidDataException("单人转联机分档身份不匹配");
                if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                var ids=Room.ToByteArray();
                if(Components.LiveMinionIdentities.Count!=marker.SplitRoster ||
                    Components.LiveMinionIdentities.GetWorldItems(ids[IsHost?14:15]).Count!=marker.SplitHome){
                    if(Time.realtimeSinceStartup<rosterDeadline)return false;
                    throw new IOException("联机分档人员数量不一致，已保留单人档");
                }
                if(!retired){
                    foreach(var c in Components.Clustercrafts.Items.ToArray()){
                        if(c==null || c.ModuleInterface==null)continue;
                        if(GuestShip(c,ids[15])==IsHost){
                            var cabin=c.ModuleInterface.GetInteriorWorld();
                            if(cabin!=null)closingCabins.Add(cabin.id);
                            PairRoom.RemoveSplitShip(c);
                        }else if(c.Status==Clustercraft.CraftStatus.InFlight){
                            var tag=c.GetComponent<FlightIdentity>();
                            tag.Source=ids[14];tag.Owner=tag.Launcher=Colony(true).ToString();tag.Flight=Guid.NewGuid().ToString();
                        }
                    }
                    retired=true;return false;
                }
                if(closingCabins.Any(id=>ClusterManager.Instance.GetWorld(id)!=null)){
                    if(Time.realtimeSinceStartup>rosterDeadline)throw new IOException("分档舱室尚未清退，请恢复单人档");
                    return false;
                }
                if(!Game.Instance.CanSave())return false;
                Directory.CreateDirectory(Path.GetDirectoryName(finalPath));
                marker.SplitRoster=marker.SplitHome=0;
                if(File.Exists(finalPath) || SaveLoader.Instance.Save(finalPath,false,false)!=finalPath)
                    throw new IOException("无法保存独立联机档");
                FlushSave(finalPath);
                SaveLoader.SetActiveSaveFilePath(finalPath);
                var staged=PathName;PathName=finalPath;
                try{File.Delete(staged);}catch(IOException){Debug.LogWarning("[Galaxy Join] staging file retained");}
                Debug.Log("[Galaxy Join] ready W"+ids[IsHost?14:15]+" people="+Components.LiveMinionIdentities.Count);
                return true;
            }
        }
        private sealed partial class PairRoom{
            internal static void RemoveSplitShip(Clustercraft c){
                c.GetComponent<FlightIdentity>().Retiring=true;
                foreach(var module in c.ModuleInterface.ClusterModules)RetireStores(module.Get().gameObject);
                c.DestroyCraftAndModules();
            }
        }
    }
}
