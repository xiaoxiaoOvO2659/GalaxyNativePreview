using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
namespace RescueTool {
 public sealed class Worker:KMod.UserMod2 {
    static Type native;
    static float due,tick,timeout,worldReady;
    static string root;
    static bool done,started;
    static int phase;
    static object Get(object obj,string key){
        Type t=obj as Type??obj.GetType(); object target=obj is Type?null:obj;
        var f=AccessTools.Field(t,key);
        return f!=null?f.GetValue(target):AccessTools.Property(t,key).GetValue(target,null);
    }
    static void Set(object o,string key,object value){AccessTools.Field(o.GetType(),key).SetValue(o,value);}
    static object Call(object o,string key,params object[] args){return AccessTools.Method(o.GetType(),key).Invoke(o,args);}
    static void Report(string s){File.AppendAllText(Path.Combine(root,"status.txt"),s+Environment.NewLine);}
    sealed class Plan {internal int normal=3,bionic,points; internal int Count{get{return normal+bionic;}}}
    static Plan[] settings=Enumerable.Range(1,4).Select(x=>new Plan()).ToArray();
    static string config;
    
    static void Parse(int seats,int source){
        if(!File.Exists(config))return;
        var seen=new HashSet<string>();int section=-1;
        foreach(var raw in File.ReadAllLines(config)){
            string line=raw.Trim();
            if(line.Length==0 || line.StartsWith("#") || line.StartsWith(";"))continue;
            if(line.StartsWith("[")){
                section=Array.IndexOf(new[]{"[P1]","[P2]","[P3]","[P4]"},line.ToUpperInvariant());
                if(section<0 || !seen.Add("P"+section))throw new Exception("无效或重复的席位 "+line);
                continue;
            }
            if(section<0)throw new Exception("请使用新版分席位配置，先填写 [P1] 等段落");
            if(section==source || section>=seats)continue;
            var pair=line.Split('=');int value;
            if(pair.Length!=2 || !int.TryParse(pair[1].Trim(),out value) || value<0 || value>100)throw new Exception("请填写 0 到 100 的整数 "+line);
            string key=pair[0].Trim();
            if(!seen.Add(section+"/"+key))throw new Exception("重复设置 "+key);
            switch(key){
                case "普通复制人数量":settings[section].normal=value;break;
                case "仿生复制人数量":settings[section].bionic=value;break;
                case "初始技能点":settings[section].points=value;break;
                default:throw new Exception("未知设置 "+key);
            }
        }
    }
    static bool Block(){return false;}
    public override void OnLoad(Harmony h){
        var folder=Path.Combine(Util.RootFolder(),"GTRescue");
        try {
            Directory.CreateDirectory(folder);
            string template=Path.Combine(folder,"救档设置.ini");
            if(!File.Exists(template))File.WriteAllText(template,@"# Per seat: regular Duplicants, bionic Duplicants, skill points per new recruit (in that order).
# Keep the Chinese keys. Source seat and unused seats are skipped.
# 只调整需补生的席位。来源席位与未参与的席位自动跳过。
# 每席总人数 1 到 100，初始技能点为每名新人的可分配点数，0 到 100。

[P1]
普通复制人数量=3
仿生复制人数量=0
初始技能点=0

[P2]
普通复制人数量=3
仿生复制人数量=0
初始技能点=0

[P3]
普通复制人数量=3
仿生复制人数量=0
初始技能点=0

[P4]
普通复制人数量=3
仿生复制人数量=0
初始技能点=0

");
        } catch(Exception e){Debug.LogWarning("GT Rescue: 工作目录不可写 / Cannot prepare work folder: "+e.Message);return;}
        
        string input=Path.Combine(folder,"input.sav");
        if(!File.Exists(input) || File.Exists(Path.Combine(folder,"started.txt")))return;
        root=Path.Combine(Util.RootFolder(),"GTRescueOutput",System.DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(folder,"started.txt"),root);
        config=Path.Combine(folder,"救档设置.ini");
        File.Copy(input,Path.Combine(root,"input.sav"));
        Report("已复制来源存档，等待主菜单");
        h.Patch(AccessTools.DeclaredMethod(typeof(MainMenu),"OnSpawn"),postfix:new HarmonyMethod(typeof(Worker),"Menu"));
    }
    static bool loadedCopy;
    static void AfterLoad(SaveLoader __instance,string __0,bool __result){
        loadedCopy=false;
        if(!started || done || !__result || string.IsNullOrEmpty(__0))return;
        var copy=Path.GetFullPath(Path.Combine(root,"input.sav"));
        if(!string.Equals(Path.GetFullPath(__0),copy,StringComparison.OrdinalIgnoreCase))return;
        loadedCopy=true;
        if(__instance.GameInfo.isAutoSave){
            SaveLoader.SetActiveSaveFilePath(copy);
            Report("已识别自动存档，当前保存路径已指向救档副本");
        }else Report("已核对手动存档副本");
    }
    static void Init(){
        var h=new Harmony("GT.Rescue.runtime");
        var protocol=AccessTools.TypeByName("GalaxyCoop.Native.PairProtocol");
        if(protocol==null || (string)Get(protocol,"Release")!="0.3.51")throw new Exception("请启用 Galaxy Together 0.3.51");

        native=AccessTools.TypeByName("GalaxyCoop.Native.NativeMod");
        foreach(var method in new[]{AccessTools.Method("SteamAchievementService:Unlock"),AccessTools.Method(typeof(ColonyAchievementTracker),"UnlockPlatformAchievement")})
            h.Patch(method,prefix:new HarmonyMethod(typeof(Worker),"Block"));
        h.Patch(AccessTools.DeclaredMethod(AccessTools.TypeByName("GalaxyCoop.Native.SteamLobby"),"LateUpdate"),postfix:new HarmonyMethod(typeof(Worker),"Tick"));
        h.Patch(AccessTools.DeclaredMethod(typeof(SaveLoader),"Load",new[]{typeof(string)}),postfix:new HarmonyMethod(typeof(Worker),"AfterLoad"));
        Report("救档工具就绪");
    }
    static void Menu(MainMenu __instance){if(!started)__instance.StartCoroutine(Boot());}
    static System.Collections.IEnumerator Boot(){
        for(int i=0;i<20;i++)yield return null;
        if(started)yield break;
        started=true;try{Init();}catch(Exception e){Report("失败 "+e.GetBaseException());yield break;}timeout=Time.realtimeSinceStartup+300;
        Application.runInBackground=true;Application.targetFrameRate=30;
        Report("正在载入来源存档副本");
        LoadingOverlay.Load(()=>LoadScreen.DoLoad(Path.Combine(root,"input.sav")));
    }
    static void Tick(){
        if(!started || done || Time.realtimeSinceStartup<tick)return;
        tick=Time.realtimeSinceStartup+.4f;
        try{
            if(tick>timeout)throw new Exception("未能进入可保存状态");
            if(Game.Instance==null || !Game.Instance.baseAlreadyCreated || !Game.Instance.GameStarted())return;
            var m=Get(native,"FourMarker");
            if(worldReady==0)worldReady=tick;
            if(!SpeedControlScreen.Instance.IsPaused)SpeedControlScreen.Instance.Pause(false);
            if(m==null){if(tick>worldReady+30)throw new Exception("未能初始化多人席位，请检查来源存档");return;}
            if(!loadedCopy || string.IsNullOrEmpty(SaveLoader.GetActiveSaveFilePath()) || !String.Equals(Path.GetFullPath(SaveLoader.GetActiveSaveFilePath()),Path.GetFullPath(Path.Combine(root,"input.sav")),StringComparison.OrdinalIgnoreCase))throw new Exception("当前存档并非已核对的救档副本，已停止。请勿在自动读档时手动加载其他存档");
            if(tick<worldReady+1)return;
            if(phase==0){
                if(!Game.Instance.CanSave())return;
                if((bool)Get(native,"FourActive") || Enumerable.Range(0,((int[])Get(m,"FourHomes")).Length).Any(i=>i!=(int)Get(m,"FourSeat") && (bool)AccessTools.Method(native,"FourOnline").Invoke(null,new object[]{i})))throw new Exception("仍在联机");
            }
            Rescue();
        }catch(Exception e){done=true;Report("失败 "+e.GetBaseException());App.Quit();}
    }
    static bool Spawn(WorldContainer w,int seat,Plan plan){var cm=ClusterManager.Instance;
            var pad=Components.Telepads.Items.FirstOrDefault(t=>t!=null && t.GetMyWorldId()==w.id);
            int centre=pad!=null?Grid.PosToCell(pad.gameObject):Grid.XYToCell(w.WorldOffset.x+w.WorldSize.x/2,w.WorldOffset.y+w.WorldSize.y/2);
            var options=Enumerable.Range(0,w.WorldSize.y).SelectMany(y=>Enumerable.Range(0,w.WorldSize.x).Select(x=>Grid.XYToCell(w.WorldOffset.x+x,w.WorldOffset.y+y))).Where(i=>i>=Grid.WidthInCells && i<Grid.CellCount-Grid.WidthInCells && Grid.WorldIdx[i]==w.id && Grid.Solid[i-Grid.WidthInCells] && !Grid.Solid[i] && !Grid.Solid[i+Grid.WidthInCells] && Grid.Element[i].id==SimHashes.Oxygen && Grid.Mass[i]>0.3f && Grid.Temperature[i]>275 && Grid.Temperature[i]<310).OrderBy(i=>Math.Abs(i%Grid.WidthInCells-centre%Grid.WidthInCells)+Math.Abs(i/Grid.WidthInCells-centre/Grid.WidthInCells)).Take(plan.Count).ToArray();
            if(options.Length<1)return false;
            w.SetDiscovered(true);cm.SetActiveWorld(w.id);
            AccessTools.Field(typeof(WorldContainer),"isDupeVisited").SetValue(w,true);
            for(int j=0;j<plan.Count;j++){
                bool bio=j>=plan.normal;
                var pos=Grid.CellToPosCBC(options[j%options.Length],Grid.SceneLayer.Move);
                var obj=GameUtil.KInstantiate(Assets.GetPrefab(bio?BionicMinionConfig.ID:MinionConfig.ID),pos,Grid.SceneLayer.Move);
                var stats=new MinionStartingStats(bio?BionicMinionConfig.MODEL:GameTags.Minions.Models.Standard,true);
                Immigration.Instance.ApplyDefaultPersonalPriorities(obj);obj.SetActive(true);stats.Apply(obj);
                obj.GetComponent<MinionIdentity>().SetName("Rescue P"+(seat+1)+"-"+(j+1));
                var energy=Db.Get().Amounts.Calories.Lookup(obj);if(energy!=null)energy.value=energy.GetMax();
            }
        return true;
    }
    static readonly Dictionary<int,int> control=new Dictionary<int,int>();
    static readonly Dictionary<int,int> extra=new Dictionary<int,int>();
    static readonly Dictionary<int,int> births=new Dictionary<int,int>();
    static int[] rulers;
    static int original;
    static Guid room;
    static int Owner(int id){int i;return control.TryGetValue(id,out i)?i:-1;}
    static Guid Colony(int i){return (Guid)AccessTools.Method(native,"FourColony").Invoke(null,new object[]{room,i});}
    static void Register(int id,int i,bool added){
        var w=ClusterManager.Instance.GetWorld(id);
        if(w==null || w.IsModuleInterior || i<0 || i>=rulers.Length || control.ContainsKey(id))throw new Exception("无法确认归属 W"+id);
        control.Add(id,i);if(added)extra[id]=i;
        Report("W"+id+" -> P"+(i+1)+(added?" 附属殖民地":" 初始星球")+" 人员="+Components.LiveMinionIdentities.GetWorldItems(id).Count);
    }
    static void Map(object m,int[] homes){
        room=Guid.NewGuid();var cm=ClusterManager.Instance;
        original=(int)Get(m,"FourSeat");
        rulers=(int[])Get(m,"FourRulers")??Enumerable.Range(0,homes.Length).ToArray();
        if(rulers.Length!=homes.Length)throw new Exception("归属列表不完整");
        for(int i=0;i<homes.Length;i++)if(homes[i]>=0)Register(homes[i],rulers[i],false);
        foreach(var e in (Dictionary<int,int>)Get(m,"FourOwners"))Register(e.Key,e.Value,true);
        foreach(int id in (int[])Get(m,"OfflineClaims")??new int[0]){
            if(!control.ContainsKey(id))Register(id,original,true);
            else if(Owner(id)!=original)throw new Exception("离线占领与现有归属冲突 W"+id);
        }
        var cfg=Path.Combine(Path.GetDirectoryName(config),"确认未结风险.txt");
        bool risk=((Dictionary<int,byte[]>)Get(m,"FourPending")).Count!=0 || Get(m,"PendingMine")!=null || Get(m,"Handoff")!=null || (bool)Get(m,"PickupFrozen") || (bool)Get(Get(native,"four"),"Frozen") || (bool)Get(Get(native,"four"),"InChange");
        if(risk){
            Report("警告：存在未结记录，旧交割不自动重放。可能丢失或重复，原始副本保留在 input.sav。");
            if(!File.Exists(cfg) || File.ReadAllText(cfg).Trim()!="确认")throw new Exception("如接受风险，请按说明另建 确认未结风险.txt 后重新运行");
        }
        foreach(var ship in Components.Clustercrafts.Items){
            if(ship==null || ship.ModuleInterface==null)continue;
            var pad=ship.ModuleInterface.CurrentPad;
            int owner=original;
            if(ship.Status==Clustercraft.CraftStatus.Grounded && pad!=null)owner=Owner(pad.GetMyWorldId());
            else if(ship.Status!=Clustercraft.CraftStatus.InFlight)throw new Exception("火箭正处于起降过渡状态，建议换用相邻存档");
            if(owner<0)throw new Exception("火箭所在平台尚无归属");
            var cabin=ship.ModuleInterface.GetInteriorWorld();
            if(cabin!=null)control.Add(cabin.id,owner);
            var tag=ship.GetComponent(AccessTools.TypeByName("GalaxyCoop.Native.FlightIdentity"));
            if(tag==null || (bool)Get(tag,"Retiring"))throw new Exception("火箭身份无法确认");
            string who=Colony(owner).ToString();
            Set(tag,"Owner",who);Set(tag,"Launcher",who);
            if(pad!=null && ship.Status==Clustercraft.CraftStatus.Grounded)Set(tag,"Source",pad.GetMyWorldId());
            if(string.IsNullOrEmpty((string)Get(tag,"Flight")))Set(tag,"Flight",Guid.NewGuid().ToString());
            Report("火箭 "+ship.Status+" -> P"+(owner+1)+" 舱室="+(cabin==null?"无":cabin.id.ToString()));
        }
        foreach(var w in cm.WorldContainers.Where(w=>w.IsModuleInterior && !control.ContainsKey(w.id))){
            control.Add(w.id,original);Report("独立舱室 W"+w.id+" 保留在来源席位");
        }
        foreach(var person in Components.LiveMinionIdentities.Items){
            int id=person.GetMyWorldId();
            if(Owner(id)<0)throw new Exception("人员所在星球未分配 W"+id);
            Report("保留 "+person.GetProperName()+" W"+id+" -> P"+(Owner(id)+1));
        }
    }
    static void Write(object m,int[] homes,int seat,string keys,string file){
        var type=native.GetNestedType("LocalStart",BindingFlags.NonPublic);
        var instance=Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{seat==0,room,null,null},null);
        var cm=ClusterManager.Instance;
        var home=cm.GetWorld(homes[seat]<0?homes[0]:homes[seat]);
        int other=seat==0?1:0;
        var away=cm.GetWorld(homes[other]<0?homes[0]:homes[other]);
        var starts=cm.WorldContainers.Where(w=>w.IsStartWorld).ToArray();
        var start=AccessTools.Field(typeof(WorldContainer),"isStartWorld");
        var fields=m.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly).ToDictionary(f=>f,f=>f.GetValue(m));
        var active=SaveLoader.GetActiveSaveFilePath();
        var saving=AccessTools.Field(native,"internalSave");var old=saving.GetValue(null);
        try{
            saving.SetValue(null,true);
            Set(instance,"continuing",true);Set(instance,"fourHomes",homes);Set(instance,"fourSeat",seat);
            var omit=new HashSet<int>(cm.WorldContainers.Where(w=>Owner(w.id)!=seat).Select(w=>w.id));
            Set(instance,"enrollOmit",omit);
            Set(m,"FourRulers",rulers);Set(m,"FourOwners",extra);Set(m,"FourSeat",seat);
            Set(m,"FourId",room.ToString("N"));Set(m,"FourKeys",seat==0?keys:keys.Substring(32*seat,32));
            Set(m,"OfflineClaims",extra.Where(x=>x.Value==seat).Select(x=>x.Key).ToArray());
            Set(m,"PeerClaims",extra.Where(x=>x.Value!=seat).Select(x=>x.Key).ToArray());
            Set(m,"FourHistory",Colony(seat).ToString("N"));Set(m,"FourSeen",new string[4]);Set(m,"FourClosed",new string[4]);
            foreach(var key in new[]{"FourBooks","FourPending","PublishedByWorld","ReceivedByWorld","RootsByWorld","Snapshots","OwnerBuildings","ColonyBackups"})
                Set(m,key,Activator.CreateInstance(AccessTools.Field(m.GetType(),key).FieldType));
            foreach(var key in new[]{"SaveBranch","FourGeneration","Authority","PreviousAuthority","Assignment","Handoff","ClosedTransfer","Latest","Freight","OutgoingTech","ReturnTech","Claims","Flipped","Relinquished","Grants","PendingMine","SkyPending","OfflineOre","Mining","HeldPickup","Cabin","Flights"})Set(m,key,null);
            Set(m,"PickupFrozen",false);Set(m,"HeldKg",0f);Set(m,"HeldRelics",0);
            Set(m,"MineWindows",new List<long>());Set(m,"HostDug",new Dictionary<int,float>());
            if(seat!=0)Set(m,"MineDebt",new Dictionary<int,float>());
            foreach(var key in new[]{"Published","Roots","Received"})Set(m,key,0);
            var stored=new Dictionary<string,byte[]>();
            var records=(Dictionary<string,byte[]>)Get(m,"DeferredGoods");
            if(records!=null)foreach(var item in records){
                var parts=item.Key.Split('/');
                int recipient=original;
                if(parts.Length==5 && parts[0]==original.ToString() && item.Value!=null && item.Value.Length>=12){
                    int owner=Owner(BitConverter.ToInt32(item.Value,4));
                    if(owner>=0)recipient=owner;
                }
                if(recipient!=seat)continue;
                var key=recipient==original?item.Key:recipient+item.Key.Substring(item.Key.IndexOf('/'));
                stored.Add(key,item.Value);
            }
            Set(m,"DeferredGoods",stored);
            Report("P"+(seat+1)+" 暂存物品记录="+stored.Count);
            int count=Components.LiveMinionIdentities.Items.Count(x=>x!=null && Owner(x.GetMyWorldId())==seat);
            Set(m,"InitialPopulation",count);Set(m,"SplitFlightOwner",original);
            Set(m,"SplitHome",1+(omit.Contains(home.id)?0:Components.LiveMinionIdentities.GetWorldItems(home.id).Count));Set(m,"SplitRoster",count);
            foreach(var w in starts)start.SetValue(w,false);
            Call(instance,"WriteColony",file+".stage",seat==0,home,away);
            Report("P"+(seat+1)+" 导出人数="+count);
        }finally{
            foreach(var w in starts)start.SetValue(w,true);
            foreach(var kv in fields)kv.Key.SetValue(m,kv.Value);
            SaveLoader.SetActiveSaveFilePath(active);saving.SetValue(null,old);
        }
    }

    static void Rescue(){
        var m=Get(native,"FourMarker");var cm=ClusterManager.Instance;
        int[] homes=(int[])Get(m,"FourHomes");
        int source=(int)Get(m,"FourSeat");
        if(homes==null || homes.Length<2 || homes.Length>4 || source<0 || source>=homes.Length || homes[0]<0 || homes.Any(i=>i< -1 || (i>=0 && cm.GetWorld(i)==null)))
            throw new Exception("需要 2 至 4 席且首座星球可用");
        if(phase==0){
            Report("识别到 "+homes.Length+" 人档，保留来源 P"+(source+1)+"，星球 "+string.Join(",",homes));
            Map(m,homes);Parse(homes.Length,source);
            Report("原有人员 "+string.Join(",",Components.LiveMinionIdentities.Items.Select(x=>x.GetProperName()).ToArray()));
            for(int seat=0;seat<homes.Length;seat++){
                if(seat==source)continue;
                var plan=settings[seat];
                var worlds=control.Where(e=>e.Value==seat).Select(e=>cm.GetWorld(e.Key)).Where(x=>!x.IsModuleInterior).OrderByDescending(x=>x.id==homes[seat]).ThenBy(x=>x.id).ToArray();
                if(worlds.Length==0){Report("P"+(seat+1)+" 无星球，保留原席位，不补生");continue;}
                if(Components.LiveMinionIdentities.Items.Any(x=>Owner(x.GetMyWorldId())==seat)){Report("P"+(seat+1)+" 已有原生人员，不重复补生");continue;}
                var w=worlds.First();
                Report("P"+(seat+1)+" W"+w.id+" 普通="+plan.normal+" 仿生="+plan.bionic+" 每人技能点="+plan.points);
                if(plan.Count<1 || plan.Count>100)throw new Exception("每个补生席位人数合计需在 1 至 100 之间");
                if(plan.bionic>0 && (!Game.IsDlcActiveForCurrentSave("DLC3_ID") || Assets.GetPrefab(BionicMinionConfig.ID)==null))throw new Exception("该档未启用仿生人 DLC");
                foreach(var candidate in worlds){if(Spawn(candidate,seat,plan)){births[seat]=candidate.id;Report("补生于 W"+candidate.id);break;}}
                if(!births.ContainsKey(seat))Report("警告：P"+(seat+1)+" 各星球均无适温有氧落脚点，仅保留原场景");
            }
            cm.SetActiveWorld(homes[source]<0?homes[0]:homes[source]);phase=1;due=tick+2;return;
        }
        if(tick<due || !Game.Instance.CanSave())return;
        if(phase==1){
            for(int i=0;i<homes.Length;i++){
                if(!births.ContainsKey(i))continue;
                var plan=settings[i];int points=plan.points;
                var roster=Components.LiveMinionIdentities.GetWorldItems(births[i]);
                if(roster.Count!=plan.Count || roster.Count(x=>x.model==BionicMinionConfig.MODEL)!=plan.bionic)throw new Exception("生成数量或机型不符");
                foreach(var person in roster){
                    var resume=person.GetComponent<MinionResume>();
                    if(resume.AvailableSkillpoints!=points)resume.ForceSetSkillPoints(points+resume.TotalSkillPointsGained-resume.AvailableSkillpoints);
                    if(resume.AvailableSkillpoints!=points)throw new Exception("技能点校验失败 "+person.GetProperName());
                    Report(person.GetProperName()+" "+person.GetComponent<KPrefabID>().PrefabTag.Name+" points="+resume.AvailableSkillpoints);
                }
            }

            string keys=string.Concat(Enumerable.Range(0,homes.Length).Select(x=>Guid.NewGuid().ToString("N")).ToArray());
            for(int i=homes.Length-1;i>=0;i--){
                string file=Path.Combine(root,"Galaxy4-"+room.ToString("N").Substring(0,12)+"-P"+(i+1)+".sav");
                Write(m,homes,i,keys,file);
                if(!File.Exists(file+".stage") || new FileInfo(file+".stage").Length==0)throw new Exception("分档输出失败");
                Report("Created P"+(i+1)+" "+new FileInfo(file+".stage").Length);
            }
            foreach(var stage in Directory.GetFiles(root,"Galaxy4-*.sav.stage"))File.Move(stage,stage.Substring(0,stage.Length-6));
            Report("OK");done=true;App.Quit();
        }
    }
 }
}


