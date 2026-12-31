using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private static Guid initialId;
        private static int initialSeat;
        private static string initialPath;
        private static byte[][] seatFiles;
        private static Func<byte[],Task<byte[]>> fourExchange;
        private static bool loadingFour;
        private static FourSession four;
        internal static SubscribedPlanet FourMarker {get{return four==null?null:four.Mark;}}
        internal static string FourIssue {get{return fourIssue;}}
        private static int LocalCycle(){
            if(GameClock.Instance==null)return 0;
            int day=GameUtil.GetCurrentCycle();
            var m=SkyMarker();
            return m!=null && m.FourSeat>0 && m.CycleBase113>0?Math.Max(1,day-m.CycleBase113):day;
        }
        // Shift just the two clock labels. Vanilla day boundaries, reports,
        // autosaves and simulation deadlines all continue using world time.
        [HarmonyPatch]
        private static class SeatClock113 {
            static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
                var days=AccessTools.Method(typeof(global::DateTime),"Days");
                var tooltip=AccessTools.Method(typeof(SaveGame),"GetColonyToolTip");
                if(days!=null)yield return days;
                if(tooltip!=null)yield return tooltip;
            }
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
                var original=AccessTools.Method(typeof(GameUtil),"GetCurrentCycle");
                var local=AccessTools.Method(typeof(NativeMod),"LocalCycle");
                foreach(var op in instructions){
                    if(op.Calls(original))op.operand=local;
                    yield return op;
                }
            }
        }
        private sealed partial class FourSession {
            internal readonly int[] peerCycle=new int[OpeningProtocol.SeatCapacity];
            private string firstJoin132;
            internal void PublishInitialBalance132(string durableFile){
                string original=firstJoin132;
                firstJoin132=null;
                if(original==null)return;
                try{
                    // Continue ignores our private transaction history. Keep both the
                    // original crew and the first durable settlement, never overwrite.
                    if(!string.Equals(SaveLoader.GetLatestSaveForCurrentDLC(),original,StringComparison.OrdinalIgnoreCase))return;
                    string target=Path.Combine(Path.GetDirectoryName(original),FourName(room,me)+"-JoinedSync-"+Guid.NewGuid().ToString("N")+".sav");
                    PublishCopy386(durableFile,target,Digest(durableFile),".ok","Initial settlement copy failed");
                    SaveLoader.SetActiveSaveFilePath(target);
                    Debug.Log("[Galaxy Join] initial balance saved for Continue");
                }catch(Exception e){Debug.LogWarning("[Galaxy Join] initial balance copy "+e.Message);Show(LocaleGT.T("选人后自动保存失败，请手动保存"));}
            }
            internal void SaveJoinedSeat113(){
                // Continue searches the game's save folders, not the active-file
                // preference or our private recovery history. Serialize only once.
                string history=Checkpoint("Manual");
                string path=FourPath(room,me);
                string folder=Path.GetDirectoryName(path);
                Directory.CreateDirectory(folder);
                string visible=Path.Combine(folder,FourName(room,me)+"-Joined-"+Guid.NewGuid().ToString("N")+".sav");
                try{
                    PublishCopy386(history,visible,Digest(history),".ok","无法创建增员存档");
                    SaveLoader.SetActiveSaveFilePath(visible);
                    firstJoin132=visible;
                    Debug.Log("[Galaxy Join] local crew saved P"+(me+1)+" (Continue)");
                }finally{
                    // An indexing error must not hide a playable copy from Continue.
                    try{Remember(history,"安全",true);}
                    catch(Exception e){Debug.LogWarning("[Galaxy Join] history "+e);SafetyAlert("安全档副本创建失败，原版档已保留 "+e.Message);}
                }
            }
        }
        internal static string SeatCycle(int seat){
            if(four==null || seat<0 || seat>=four.peerCycle.Length)return "";
            int cycle=seat==four.me?LocalCycle():four.peerCycle[seat];
            bool online=four.Online(seat);
            if(cycle<=0)return LocaleGT.T(online?"待同步":"离线");
            return (online?"":LocaleGT.T("离线")+" · ")+LocaleGT.T("周期")+" "+cycle;
        }
        internal static bool FourOnline(int i){return four!=null && four.Online(i);}
        internal static void RefreshFour(){if(four!=null)four.Refresh();}
        internal static bool FourSave { get {
            var marker=SaveGame.Instance==null?null:SaveGame.Instance.GetComponent<SubscribedPlanet>();
            return marker!=null && marker.FourId!=null && marker.FourId.Length>0;
        }}
        private static bool ValidFour(SubscribedPlanet m){
            return m.Crewless && m.FourHomes!=null && m.FourHomes.Length>=2 && m.FourHomes.Length<=OpeningProtocol.SeatCapacity &&
                m.FourSeat>=0 && m.FourSeat<m.FourHomes.Length && m.FourId!=null && m.FourId.Length==32;
        }
        // -1 means the seat began without a planet. ONI still requires an actual
        // start world for camera/save metadata. This anchor never confers ownership.
        private static int StartAnchor(int[] homes,int seat){return homes[seat]<0?homes[0]:homes[seat];}
        private static bool ValidAnchors(int[] homes){
            return homes[0]>=0 && homes.All(id=>id>=-1 && id<255) &&
                homes.Where(id=>id>=0).Distinct().Count()==homes.Count(id=>id>=0);
        }
        private static Guid FourColony(Guid id,int i){
            var bytes=id.ToByteArray();bytes[0]^=(byte)(17+i);return new Guid(bytes);
        }
        private static string FourName(Guid id,int i){return "Galaxy4-"+id.ToString("N").Substring(0,12)+"-P"+(i+1);}
        private static string FourPath(Guid id,int i){
            string name=FourName(id,i);
            return Path.Combine(SaveLoader.GetSavePrefixAndCreateFolder(),name,name+".sav");
        }
        private sealed partial class LocalStart
        {
            private int[] fourHomes;
            private int fourSeat;
            private string[] fourKeys;
            private void StampFour(SubscribedPlanet m,List<System.Action> undo){
                var oldPacks132=m.SeatPacks132;
                if(fourSeat==0)m.SeatPacks132=Opening.Capabilities132();
                undo.Add(()=>m.SeatPacks132=oldPacks132);
                m.FourNames=lobbyNames.Take(Math.Max(4,fourHomes.Length)).ToArray();
                var oldPopulation=m.InitialPopulation;
                if(InitialCounts!=null && fourSeat<InitialCounts.Length)m.InitialPopulation=InitialCounts[fourSeat];
                undo.Add(()=>m.InitialPopulation=oldPopulation);
                m.FourHomes=fourHomes;m.FourSeat=fourSeat;m.FourId=Room.ToString("N");
                var previousPairs=m.FourWarpPairs;
                m.FourWarpPairs=m.ReservePairs==null?WarpPairs.AtStart(fourHomes,Opening.WarpAtLaunch):ActiveEdges387(fourHomes,m.ReservePairs);
                undo.Add(()=>m.FourWarpPairs=previousPairs);
                m.FourKeys=fourSeat==0?string.Join("",fourKeys):fourKeys[fourSeat];
                m.FourSeen=Enumerable.Repeat("",Math.Max(4,fourHomes.Length)).ToArray();m.FourHistory=FourColony(Room,fourSeat).ToString("N");
                m.Peer=FourColony(Room,fourSeat==0?1:0).ToString();
                undo.Add(()=>{m.FourNames=null;m.FourHomes=null;m.FourId=m.FourKeys=m.FourHistory=null;m.FourSeat=0;m.FourSeen=null;});
                var visited=AccessTools.Field(typeof(WorldContainer),"isDupeVisited");
                foreach(int id in fourHomes){
                    if(id==fourHomes[fourSeat] || id==m.Planet)continue;
                    var w=ClusterManager.Instance.GetWorld(id);
                    object before=visited.GetValue(w);undo.Add(()=>visited.SetValue(w,before));
                    visited.SetValue(w,false);
                }
            }
            internal void MakeFour(){
                var cm=ClusterManager.Instance;
                // The same template may have been selected by several seats.
                // Resolve by the original printing pod's actual world, never by type.
                var ids=ExtraColony.HomeIds(Game.Instance);
                if(ids==null || ids.Length!=Seats || ids.Distinct().Count()!=Seats || ids.Any(id=>id<0))
                    throw new InvalidDataException("初始星球编号无效或重复");
                var worlds=Enumerable.Range(0,Seats).Select(i=>{
                    string key=Opening.HomeKey(i);
                    var world=cm.GetWorld(ids[i]);
                    if(world==null || world.IsModuleInterior || world.worldName!=key || i==0 && cm.GetStartWorld()!=world)
                        throw new InvalidDataException("生成结果与 P"+(i+1)+" 确认的初始星不符，已停止分档："+key);
                    return world;
                }).ToArray();
                fourHomes=worlds.Select(w=>w.id).ToArray();
                if(fourHomes.Distinct().Count()!=Seats || worlds.Where((w,i)=>!w.IsDiscovered || Components.LiveMinionIdentities.GetWorldItems(w.id).Count!=InitialCounts[i]).Any()
                    || Components.LiveMinionIdentities.Count!=InitialCounts.Sum() || OpeningProtocol.Shared(Opening.Common,MapContent.SaveMask())!=MapContent.SaveMask())
                    throw new InvalidDataException("初始星球、名单或 DLC 不匹配");
                fourKeys=worlds.Select(w=>Guid.NewGuid().ToString("N")).ToArray();
                seatFiles=new byte[Seats-1][];
                for(fourSeat=Seats-1;fourSeat>=0;--fourSeat){
                    var path=fourSeat==0?FourPath(Room,0):CachePath("split-P"+(fourSeat+1));
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    WriteColony(path,fourSeat==0,worlds[fourSeat],worlds[fourSeat==0?1:0]);
                    Debug.Log("[Galaxy Seats] split P"+(fourSeat+1)+" W"+worlds[fourSeat].id+" "+worlds[fourSeat].worldName);
                    if(fourSeat==0)initialPath=path;
                    else{
                        seatFiles[fourSeat-1]=File.ReadAllBytes(path);
                        // Same-volume rename of the generated seat file. Sending the last chunk
                        // is not evidence that the other computer committed its local save.
                        try{
                            string backup=OpeningPath126(Room,fourSeat);
                            Directory.CreateDirectory(Path.GetDirectoryName(backup));
                            File.Move(path,backup);
                        }catch(Exception e){Debug.LogWarning("[Galaxy Four] retained split cache "+path+" "+e.Message);}
                    }
                }
                Debug.Log("[Galaxy Four] split "+string.Join(",",InitialCounts)+" worlds="+string.Join(",",fourHomes));
            }
        }
        private static void LoadFour(string path){
            initialPath=path;loadingFour=true;
            LoadingOverlay.Load(()=>LoadScreen.DoLoad(path));
        }
        // Never expose a partial download under the actual colony filename.
        internal static void InstallInitial126(string path,byte[] data,byte common){
            string partial=path+"."+Guid.NewGuid().ToString("N")+".partial";
            try{
                if(!File.Exists(path)){
                    using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        output.Write(data,0,data.Length);output.Flush(true);
                    }
                    MapContent.CheckHeader(partial,common);
                    File.Move(partial,path);
                    return;
                }
                using(var input=File.OpenRead(path))
                using(var hash=System.Security.Cryptography.SHA256.Create()){
                    if(input.Length!=data.Length || !hash.ComputeHash(input).SequenceEqual(hash.ComputeHash(data)))
                        throw new InvalidDataException(LocaleGT.T("已有不同的席位档，已保留。请从主菜单读取自己的存档。"));
                }
                MapContent.CheckHeader(path,common);
            }finally{if(File.Exists(partial))File.Delete(partial);}
        }
        private static string OpeningPath126(Guid id,int seat){
            return Path.Combine(FreightRoot,"Four","Opening",id.ToString("N"),FourName(id,seat)+".sav");
        }
        private static float splitProgress126;
        private static int[] high126;
        private static bool ReadyToLoad126(){
            if(delivered.Take(Seats-1).All(x=>x))return true;
            if(Time.realtimeSinceStartup-splitProgress126<180f)return false;
            splitProgress126=Time.realtimeSinceStartup;
            try{
                string directory=Path.Combine(FreightRoot,"Four","Opening",initialId.ToString("N"));
                Directory.CreateDirectory(directory);
                for(int i=0;i<Seats-1;i++)if(!delivered[i])
                    InstallInitial126(OpeningPath126(initialId,i+1),seatFiles[i],Opening.Common);
                Debug.LogWarning("[Galaxy Four] missing initial seats saved to "+directory);
                Show(LocaleGT.T("未下载的初始档已备份至 GalaxyFreight/Four/Opening。仅向缺档玩家提供本人席位。"));
                return true;
            }catch(Exception e){
                Show(LocaleGT.T("初始档备份失败，保留下载并稍后重试。")+" "+e.Message);return false;
            }
        }
        private static byte[] InitialFile(int seat,byte[] request){
            if(seatFiles==null)return WorldProtocol.Failure("本房间仅允许读入自己的多人档续玩");
            var r=WorldProtocol.Parse(request);
            var file=seatFiles[seat];
            if(r.Kind==WorldRequestKind.Info && r.Session==Guid.Empty && r.Index==0){
                using(var hash=System.Security.Cryptography.SHA256.Create())return WorldProtocol.Info(initialId,file.Length,hash.ComputeHash(file));
            }
            if(r.Kind!=WorldRequestKind.Chunk || r.Session!=initialId)throw new InvalidDataException("多人初始档匹配失败");
            var result=WorldProtocol.Chunk(r.Index,file);
            if(r.Index>=high126[seat]){high126[seat]=r.Index+1;splitProgress126=Time.realtimeSinceStartup;}
            if(r.Index==(file.Length-1)/WorldProtocol.ChunkSize)delivered[seat]=true;
            return result;
        }
        // Each native save owns a single local check. A retry never resets the
        // transport, rewrites a checkpoint, or accepts a different seat.
        internal sealed class LocalCheck {
            internal const int Limit=20;
            internal readonly SubscribedPlanet Source;
            internal float Started,Next;
            internal string Reason="等待游戏更新本地存档",Error;
            internal bool Logged,Requested,SeatApproved;
            internal LocalCheck(SubscribedPlanet m){Source=m;Started=Time.realtimeSinceStartup;}
            internal int Seconds { get{return (int)Math.Max(0,Time.realtimeSinceStartup-Started);} }
            internal bool TimedOut { get{return Seconds>=Limit && Error==null;} }
            internal void Wait(string message){
                Reason=message;
                Next=Time.realtimeSinceStartup+(TimedOut?1f:.25f);
                if(TimedOut && !Logged){
                    Logged=true;
                    Debug.LogWarning("[Galaxy Init] timeout seat="+(Source.FourSeat+1)+" seconds="+Seconds+" "+Reason);
                }
            }
        }
        private static LocalCheck localCheck;
        internal static LocalCheck CurrentCheck(){
            var m=SaveGame.Instance==null?null:SaveGame.Instance.GetComponent<SubscribedPlanet>();
            if(m==null)return null;
            if(localCheck==null || !ReferenceEquals(m,localCheck.Source))localCheck=new LocalCheck(m);
            return localCheck;
        }
        internal static void RecheckLocal(){
            if(ClosingRoom || four!=null || !FourSave)return;
            var c=CurrentCheck();
            if(c==null || c.Requested)return;
            Debug.Log("[Galaxy Init] retry seat="+(c.Source.FourSeat+1)+" after "+(c.Error??c.Reason));
            c.Started=Time.realtimeSinceStartup;c.Next=0;c.Logged=false;c.Requested=true;
            c.Error=null;c.Reason="已请求重新核对当前存档";
        }
        internal static void RunLocalRetry(){
            // Do not run save/scene code from IMGUI. Normally Game.Update has
            // consumed the click already. The lobby also runs when paused.
            if(localCheck!=null && localCheck.Requested && four==null && !ClosingRoom &&
                Game.Instance!=null && FourSave)CheckLocalFour(Game.Instance);
        }
        private static string LocalWait(Game game){
            var pending=WorldPending(game);
            if(pending!=null)return pending;
            if(!SaveLoader.Instance.loadedFromSave)return "游戏尚未确认已从存档载入";
            if(!game.GameStarted())return "正在等待殖民地启动";
            if(!game.baseAlreadyCreated)return "初始基地尚未载入";
            if(ClusterManager.Instance.GetStartWorld()==null)return "主星尚未载入";
            if(loadingFour){
                string path=SaveLoader.GetActiveSaveFilePath();
                if(string.IsNullOrEmpty(path))return "初始存档路径尚未就绪";
                if(string.IsNullOrEmpty(initialPath) || !string.Equals(Path.GetFullPath(path),Path.GetFullPath(initialPath),StringComparison.OrdinalIgnoreCase))
                    return "当前存档与本次共同开局要求的初始存档路径不符";
            }
            return null;
        }
        private static void VerifySeat(SubscribedPlanet m,Guid colony){
            Guid id;
            if(!ValidFour(m) || !Guid.TryParseExact(m.FourId,"N",out id))
                throw new InvalidDataException("多人档标记、席位或房间编号不完整");
            if(!ValidAnchors(m.FourHomes))throw new InvalidDataException("初始星球编号无效或重复");
            if(m.FourSeen==null || m.FourSeen.Length!=Math.Max(4,m.FourHomes.Length))throw new InvalidDataException("存档缺少完整的席位同步记录");
            if(string.IsNullOrEmpty(m.FourKeys) || m.FourKeys.Length!=(m.FourSeat==0?32*m.FourHomes.Length:32))
                throw new InvalidDataException("席位凭证不完整，请读取本人的多人档");
            if(FourColony(id,m.FourSeat)!=colony)
                throw new InvalidDataException("殖民地编号与当前席位不匹配，请核对读入的存档");
            var cm=ClusterManager.Instance;
            if(StartAnchor(m.FourHomes,m.FourSeat)!=cm.GetStartWorld().id)
                throw new InvalidDataException("当前主星与存档的起始星球不匹配");
            foreach(int world in m.FourHomes){
                if(world<0)continue;
                var w=cm.GetWorld(world);
                if(w==null || w.IsModuleInterior)throw new InvalidDataException("初始星球 W"+world+" 缺失或被识别为舱室");
                bool peer=PeerPlanet(m,world);
                if(!peer && !w.IsDiscovered && !(m.ReserveChoosing && world==m.FourHomes[m.FourSeat]))throw new InvalidDataException("本地星球 W"+world+" 尚未发现");
                if(peer && Components.LiveMinionIdentities.GetWorldItems(world).Count!=0)
                    throw new InvalidDataException("订阅星球 W"+world+" 存在本地复制人，请核对归属");
            }
        }
        // LoadScreen.DoLoad can swap scenes without Game.OnCleanUp. Disconnect
        // before ForceStopGame tears down the grid; never retain the old codec.
        private static WeakReference retiringScene;
        private sealed partial class FourSession {
            private static string reloadScope;
            private static Guid reloadNonce;
            internal void RememberSeat(){
                reloadNonce=Guid.Empty;reloadScope=LinkScope;
                reloadNonce=me>0 && !peersOnly && sequence>0 ? instance : Guid.Empty;
            }
            internal void ResumeSeat(){
                if(reloadNonce!=Guid.Empty && reloadScope==LinkScope)priorPrimary=reloadNonce;
                reloadNonce=Guid.Empty;reloadScope=null;
            }
        }
        [HarmonyPatch(typeof(LoadScreen),"ForceStopGame")]
        private static class BeforeNativeReload {
            private static void Prefix(){
                if(four==null || loadingFour || ClosingRoom)return;
                retiringScene=new WeakReference(four.Mark);
                try{four.RememberSeat();}
                catch(Exception ex){Debug.LogWarning("[GT Reload] seat "+ex);}
                Debug.Log("[GT Reload] unbinding previous multiplayer scene");
                try{if(SteamLobby.Instance!=null)SteamLobby.Instance.EndSession();}
                catch(Exception ex){Debug.LogWarning("[GT Reload] lobby "+ex);}
                try{if(FourActive)EndFour();}
                catch(Exception ex){Debug.LogWarning("[GT Reload] disconnect "+ex);}
                try{GameCleanup.Prefix();}
                catch(Exception ex){Debug.LogWarning("[GT Reload] cleanup "+ex);}
                finally{
                    // Never run a writer against the next scene. Durable intents
                    // on disk remain available to the normal recovery path.
                    four=null;localCheck=null;committing=null;finishingScene=null;
                    ResetSaveQueue();
                }
            }
        }
        // Check once per loaded marker. Never recall a player who later chooses to spectate.
        private static WeakReference checkedView129,checkedSave129;
        private static int viewRetries129;
        private static WeakReference retryView129;
        private static void RestoreLocalView129(SubscribedPlanet m){
            if(m==null || !m.Crewless || m.ReserveChoosing || KMonoBehaviour.isLoadingScene ||
               (checkedView129!=null && ReferenceEquals(checkedView129.Target,m)))return;
            var cm=ClusterManager.Instance;
            if(cm==null || CameraController.Instance==null)return;
            if(retryView129==null || !ReferenceEquals(retryView129.Target,m)){
                retryView129=new WeakReference(m);viewRetries129=0;
            }
            try{
                var home=cm.GetStartWorld();
                if(home==null)return;
                bool multi=m.FourHomes!=null;
                if(multi && !ValidFour(m))return;
                int previous=cm.activeWorldId;
                var active=previous<0?null:cm.GetWorld(previous);
                if(active==null || PeerPlanet(m,previous) ||
                   (multi && !active.IsModuleInterior && SeatOf(m,previous)<0 && Reserved387(m,previous))){
                    var target=cm.WorldContainers.Where(w=>w!=null && !w.IsModuleInterior && w.IsDiscovered &&
                        (multi?SeatOf(m,w.id)==m.FourSeat:w.id==home.id && !PeerPlanet(m,w.id)))
                        .OrderByDescending(w=>w.id==home.id).ThenBy(w=>w.id).FirstOrDefault();
                    if(target==null){
                        if(++viewRetries129<120)return;
                    }else{
                        cm.SetActiveWorld(target.id);
                        if(cm.activeWorldId!=target.id && ++viewRetries129<120)return;
                        if(cm.activeWorldId==target.id){
                            if(target.id==home.id)CameraController.Instance.CameraGoHome();
                            Debug.Log("[Galaxy 129] restored local camera W"+previous+" -> W"+target.id);
                        }
                    }
                }
                checkedView129=retryView129;
            }catch(Exception ex){
                if(++viewRetries129==1)PairRoom.ViewWarning("local camera",ex);
                if(viewRetries129>=120)checkedView129=retryView129;
            }
        }
        private static void CheckLocalFour(Game game){
            if(retiringScene!=null){
                if(ReferenceEquals(retiringScene.Target,SaveGame.Instance.GetComponent<SubscribedPlanet>()))return;
                retiringScene=null;
            }
            var c=CurrentCheck();
            if(c==null || c.Error!=null || Time.realtimeSinceStartup<c.Next)return;
            c.Requested=false;
            var m=c.Source;
            try{
                var pending=LocalWait(game);
                if(pending!=null){c.Wait(pending);return;}
                var cm=ClusterManager.Instance;
                VerifySeat(m,SaveLoader.Instance.GameInfo.colonyGuid);
                BindStarterImpact(m);
                if(m.SplitHome>0 && !LocalStart.FinishEnroll(m)){
                    c.Wait("分档清理尚未完成，正在移除其他席位的火箭");return;
                }
                if(m.ReserveChoosing){
                    if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                    if(m.SelectedCrew113==null){
                        if(!TryCrew388()){c.Wait(LocaleGT.T("正在准备原版选人界面"));return;}
                        c.Started=Time.realtimeSinceStartup;c.Next=c.Started+.2f;return;
                    }
                    if(!c.SeatApproved){
                        if(!Approve390(m)){c.Wait(LocaleGT.T("名单已确认，正在等待房主确认席位"));return;}
                        c.SeatApproved=true;
                    }
                    if(!ExtraColony.NewColonies.Arrive387(m)){c.Wait(LocaleGT.T("正在等待新星球的打印舱就绪"));return;}
                }
                if(!string.IsNullOrEmpty(m.Enrollment390) &&
                    (Components.LiveMinionIdentities.GetWorldItems(cm.GetStartWorld().id).Count!=m.InitialPopulation || !game.CanSave())){
                    c.Wait(LocaleGT.T("正在等待新席位复制人登记并保存"));return;
                }
                bool fromMenu=MenuRoom;
                if(loadingFour){
                    int count=Components.LiveMinionIdentities.Count;
                    int expected=m.InitialPopulation==0?3:m.InitialPopulation;
                    if(count<expected){c.Wait("共同开局的复制人尚未到齐，已载入 "+count+" / "+expected);return;}
                    if(m.FourId!=initialId.ToString("N") || m.FourSeat!=initialSeat ||
                        count!=expected || Components.LiveMinionIdentities.GetWorldItems(cm.GetStartWorld().id).Count!=expected ||
                        cm.GetStartWorld().id!=m.FourHomes[initialSeat] || cm.GetStartWorld().worldName!=initialWorld)
                        throw new InvalidDataException("多人初始存档、席位或名单不匹配");
                    if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
                    cm.SetActiveWorld(cm.GetStartWorld().id);CameraController.Instance.CameraGoHome();
                    loadingFour=false;guest=null;seatFiles=null;
                }
                four=new FourSession(m);four.Recover390();four.ResumeSeat();
                bool joined=!string.IsNullOrEmpty(m.Enrollment390) && !m.ReserveChoosing;
                string saveWarning=null;
                if(joined){
                    m.Enrollment390=null;
                    try{four.SaveJoinedSeat113();}
                    catch(Exception fault){
                        saveWarning=LocaleGT.T("选人后自动保存失败，请手动保存")+" "+fault.Message;
                        Debug.LogWarning("[Galaxy Join] "+fault);
                    }
                }
                localCheck=null;fourIssue=null;
                four.FinishRestore();
                RestoreLocalView129(m);
                if(fromMenu)ContinueInRoom(m);
                if(FourActive){
                    fourPlaying=true;four.Connect();
                    if(joined && fromMenu && FourGuest && c.SeatApproved && saveWarning==null)four.SaveLink(true);
                }
                RefreshSubscriptions();
                Debug.Log("[Galaxy Four] local P"+(m.FourSeat+1)+" W"+cm.GetStartWorld().id+" crew="+Components.LiveMinionIdentities.Count);
                Debug.Log("[Galaxy Seats] loaded P"+(m.FourSeat+1)+" W"+cm.GetStartWorld().id+" "+cm.GetStartWorld().worldName);
                if(four.LocalBlocked)Show(four.PendingMove?"改派待核对，请参与本次改派的玩家重连。一致后自动补确认。":four.CheckNote+"。请在存档页读取匹配档。");
                else if(Published(m,m.FourSeat).Length==0)Show("暂无所属星球 · 保留席位，可查看好友星球并接收改派");
                else Show("本地经营 · "+Player(m.FourSeat)+" · "+string.Join("、",Published(m,m.FourSeat).Select(i=>"W"+i).ToArray())+" · 好友星球只读");
                if(!fromMenu && !FourActive)four.AfterLoad();
                if(saveWarning!=null)SafetyAlert(saveWarning);
            }catch(Exception e){
                if(four!=null){FourError(e);return;}
                // Leave initialPath/seat bound until a successful check or an explicit room exit.
                c.Error=e.GetBaseException().Message;
                if(string.IsNullOrWhiteSpace(c.Error))c.Error="无法读取本机联机数据";
                Debug.LogWarning("[Galaxy Init] seat="+(m.FourSeat+1)+" "+e);
                Show("本地多人档核对失败 · "+c.Error);
            }
        }
        private static void EnterFour(){
            if(!SaveLoader.Instance.loadedFromSave || !Game.Instance.GameStarted() || !Game.Instance.baseAlreadyCreated)return;
            try{ClockTick(false);}catch(Exception e){PairRoom.ViewWarning("ClockTick",e);}
            try{TickColony();}catch(Exception e){RetryNotice121("colony",e);}
            if(four!=null)four.Tick();
        }
        private static void CleanupFour(){
            LoadAfterWrite.Clear();
            localCheck=null;
            if(four!=null){four.Dispose();four=null;}
            if(!loadingFour && FourActive)EndFour();
        }
        private static bool FourWriting {get{return four!=null && four.Applying;}}
        // Only successfully serialized native saves become a new branch head.
        [HarmonyPatch(typeof(SaveLoader),"Save",typeof(string),typeof(bool),typeof(bool))]
        private static class FourHistory
        {
            private static void Prefix(out string __state){
                __state=null;
                if(four==null || !FourSave || FourWriting)return;
                __state=four.Mark.FourHistory;
                four.Mark.FourHistory+=Guid.NewGuid().ToString("N");
            }
            private static Exception Finalizer(string __0,string __result,string __state,Exception __exception){
                if(__state!=null && four!=null && (__exception!=null || string.IsNullOrEmpty(__result) ||
                    !string.Equals(__0,__result,StringComparison.OrdinalIgnoreCase)))four.Mark.FourHistory=__state;
                return __exception;
            }
        }
    }
}
