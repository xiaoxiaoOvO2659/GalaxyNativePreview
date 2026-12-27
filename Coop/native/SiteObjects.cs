using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        private sealed partial class PairRoom
        {
            // Only this local allowlist can select components or callbacks. No remote CLR type names.
            private sealed class SiteObject {
                public string Kind,Tag;
                public int Cell;
                public bool A,B,C,D,Lore,Activated,Awaiting;
                public float X,Y;
                public int N;
                public long Germs;
                public Klei.SimUtil.DiseaseInfo Disease;
                public double Age;
                public float[] Rolls,Clocks;
                public string[] Keys;
                public int[] Counts;
                public StackView[][] Bins;
                public GeothermalVent.ElementInfo[] Materials;
                [Newtonsoft.Json.JsonIgnore] public GameObject Local;
            }
            private static IEnumerable<GameObject> SiteRoots(WorldContainer w){
                return SaveLoader.Instance.saveManager.GetLists().Values.SelectMany(x=>x)
                    .Where(o=>o!=null && o.gameObject.activeInHierarchy && BelongsTo(o,w))
                    .Select(o=>o.gameObject).ToArray();
            }
            private static string KindOf(GameObject o){
                if(o.GetComponent<Geyser>()!=null)return "spring";
                if(o.GetComponent<GeneShuffler>()!=null)return "gene";
                if(o.GetComponent<PajamaDispenser>()!=null)return "pajamas";
                if(o.GetComponent<SetLocker>()!=null)return "locker";
                if(o.GetComponent<GeothermalController>()!=null)return "geo";
                if(o.GetComponent<GeothermalVent>()!=null)return "vent";
                if(o.GetComponent<MegaBrainTank>()!=null)return "brain";
                if(o.GetComponent<PedestalArtifactSpawner>()!=null)return "pedestal";
                if(o.GetComponent<LonelyMinionMailbox>()!=null)return "mail";
                if(o.GetDef<MinnowImperativePOIStates.Def>()!=null)return "minnow";
                if(o.GetDef<LonelyMinionHouse.Def>()!=null)return "house";
                if(o.GetDef<MorbRoverMaker.Def>()!=null)return "rover";
                if(o.GetDef<GravitasCreatureManipulator.Def>()!=null)return "critter";
                if(o.GetDef<HijackedHeadquarters.Def>()!=null)return "print";
                if(o.GetDef<MinorFossilDigSite.Def>()!=null)return "minor";
                if(o.GetDef<FossilHuntInitializer.Def>()!=null)return "dig";
                if(o.GetComponent<WarpPortal>()!=null || o.GetComponent<WarpReceiver>()!=null ||
                    o.GetComponent<WarpConduitSender>()!=null || o.GetComponent<WarpConduitReceiver>()!=null)return "warp";
                return null;
            }
            private static bool HasWarpState(int world){
                foreach(var o in SiteRoots(ClusterManager.Instance.GetWorld(world))){
                    if(KindOf(o)!="warp")continue;
                    var a=o.GetComponent<Activatable>();
                    var p=o.GetComponent<WarpPortal>();
                    var e=o.GetComponent<WarpReceiver>();
                    if((a!=null && (a.IsActivated || SiteField<bool>(a,"awaitingActivation"))) ||
                       (p!=null && (p.IsConsumed || p.rechargeProgress>0 || SiteField<bool>(p,"discovered"))) ||
                       (e!=null && (e.Used || e.IsConsumed)) || o.GetComponents<Storage>().Any(x=>x.ExactMassStored()>0))return true;
                }
                return false;
            }
            // Only the endpoint's own bins belong to this world. The dispenser's
            // sender*Storage can point into its partner on an entirely different world.
            private readonly List<Storage> departingWarpStores=new List<Storage>();
            private bool includeWarpSites;
            internal void ReleaseWarpStores(){
                foreach(var bin in departingWarpStores)if(bin!=null)DrainCargo(bin);
            }
            internal void ConfirmEmptyWarpStores(){
                // The native storage may keep zero-mass placeholders. Verify after
                // delayed cleanup, before writing the source's assigned checkpoint.
                foreach(var bin in departingWarpStores)if(bin!=null)RequireSite(bin.ExactMassStored()==0f,bin.name);
            }
            private static void WarpSite(GameObject o,SiteObject r,bool load){
                var portal=o.GetComponent<WarpPortal>();
                if(portal!=null){
                    if(!load){
                        r.A=portal.IsConsumed;r.B=SiteField<bool>(portal,"discovered");r.X=portal.rechargeProgress;
                    }else{
                        RequireSite(r.X>=0 && r.X<=WarpPortal.RECHARGE_TIME,r.Tag);
                        var smi=SiteField<WarpPortal.WarpPortalSM.Instance>(portal,"warpPortalSMI");
                        bool charging=r.A || r.X>0;
                        if(smi!=null){
                            if(portal.assignable!=null && portal.assignable.IsAssigned())portal.CancelAssignment();
                            if(charging && !smi.IsInsideState(smi.sm.recharging))smi.GoTo(smi.sm.recharging);
                            if(!charging && !smi.IsInsideState(smi.sm.idle))smi.GoTo(smi.sm.idle);
                        }
                        portal.IsConsumed=charging;portal.rechargeProgress=r.X;
                        SiteSet(portal,"discovered",r.B);
                    }
                    return;
                }
                var exit=o.GetComponent<WarpReceiver>();
                if(exit!=null){
                    if(load){exit.IsConsumed=r.A;exit.Used=r.B;}
                    else{r.A=exit.IsConsumed;r.B=exit.Used;}
                    return;
                }
                if(!load)return;
                var a=o.GetComponent<Activatable>();
                bool waiting=r.Awaiting && !r.Activated;
                if(!waiting)a.CancelChore();
                else if(SiteField<Chore>(a,"activateChore")==null && a.SidescreenButtonInteractable())
                    a.OnSidescreenButtonPressed();
                Gate(o.GetComponent<WarpConduitSender>(),false);
                Gate(o.GetComponent<WarpConduitReceiver>(),false);
            }
            private static IEnumerable<WorldGenSpawner.Spawnable> PendingSites(WorldContainer w){
                return SaveGame.Instance.worldGenSpawner.GetSpawnables().Where(s=>!s.isSpawned && InWorld(w,s.cell));
            }
            private static string SiteKey(WorldGenSpawner.Spawnable s){return s.cell+"/"+s.spawnInfo.id;}
            private SiteObject DescribeSite(GameObject o){
                var kind=KindOf(o);
                if(kind==null)return null;
                if(kind=="warp"){
                    if(!fourLane || !includeWarpSites)return null;
                    departingWarpStores.AddRange(o.GetComponents<Storage>());
                }
                var r=new SiteObject{Kind=kind,Tag=o.GetComponent<KPrefabID>().PrefabTag.Name,Cell=Grid.PosToCell(o),
                    Bins=CabinStores(o),Clocks=o.GetComponents<Workable>().Select(t=>t.WorkTimeRemaining>=0 &&
                        t.WorkTimeRemaining<1e8f?t.WorkTimeRemaining:-1f).ToArray()};
                SiteValues(o,r,false);
                return r;
            }
            private static void SiteValues(GameObject o,SiteObject r,bool load){
                var activation=o.GetComponent<Activatable>();
                if(activation!=null){
                    if(load){
                        SiteSet(activation,"activated",r.Activated);SiteSet(activation,"awaitingActivation",r.Awaiting);
                        AccessTools.Method(typeof(Activatable),"UpdateFlag").Invoke(activation,null);
                    }else{
                        r.Activated=activation.IsActivated;r.Awaiting=SiteField<bool>(activation,"awaitingActivation");
                    }
                }
                var lore=o.GetComponent<LoreBearer>();
                if(lore!=null){
                    if(load)SiteSet(lore,"BeenClicked",r.Lore);
                    else r.Lore=SiteField<bool>(lore,"BeenClicked");
                }
                switch(r.Kind){
                case "warp":WarpSite(o,r,load);break;
                case "spring":{
                    var g=o.GetComponent<Geyser>();var c=g.configuration;
                    var study=o.GetComponent<Studyable>();
                    if(!load){
                        r.Age=g.GetCurrentLifeTimeAsDouble();
                        r.Rolls=new[]{c.rateRoll,c.iterationLengthRoll,c.iterationPercentRoll,c.yearLengthRoll,c.yearPercentRoll};
                        if(study!=null){r.A=study.Studied;r.B=SiteField<bool>(study,"markedForStudy");}
                    }else{
                        RequireSite(r.Rolls.Length==5 && r.Rolls.All(Real) && r.Age>=0 && r.Age<float.MaxValue,"喷泉");
                        c.rateRoll=r.Rolls[0];c.iterationLengthRoll=r.Rolls[1];c.iterationPercentRoll=r.Rolls[2];
                        c.yearLengthRoll=r.Rolls[3];c.yearPercentRoll=r.Rolls[4];
                        c.Init(true);g.ApplyConfigurationEmissionValues(c);
                        g.AlterTime((float)(r.Age-GameClock.Instance.GetTimeAsDouble()),true);
                        if(study!=null){
                            study.CancelChore();SiteSet(study,"studied",r.A);SiteSet(study,"markedForStudy",r.B && !r.A);
                            study.Refresh();AccessTools.Method(typeof(Geyser),"RefreshStudiedMeter").Invoke(g,null);
                        }
                    }
                    break;}
                case "gene":{
                    var g=o.GetComponent<GeneShuffler>();
                    if(load){
                        g.IsConsumed=r.A;g.RechargeRequested=r.B;
                        AccessTools.Method(typeof(GeneShuffler),"RefreshConsumedState").Invoke(g,null);
                        AccessTools.Method(typeof(GeneShuffler),"RefreshRechargeChore").Invoke(g,null);
                    }else{r.A=g.IsConsumed;r.B=g.RechargeRequested;}
                    break;}
                case "pajamas":{
                    var p=o.GetComponent<PajamaDispenser>();
                    if(!load)r.A=SiteField<bool>(p,"hasDispenseChore");
                    else if(r.A!=p.HasOpenChore()){if(r.A)p.FetchPajamas();else p.CancelFetch();}
                    break;}
                case "locker":{
                    var l=o.GetComponent<SetLocker>();
                    if(load){
                        RequireSite(r.Keys==null || r.Keys.All(k=>Assets.GetPrefab(k)!=null && l.possible_contents_ids.Any(x=>x.Contains(k))),"储物柜");
                        SiteSet(l,"contents",r.Keys);SiteSet(l,"used",r.A);
                        if(r.A)l.smi.GoTo(l.smi.sm.off);
                        else if(r.B && !SiteField<bool>(l,"pendingRummage"))l.ActivateChore();
                    }else{r.Keys=SiteField<string[]>(l,"contents");r.A=SiteField<bool>(l,"used");r.B=SiteField<bool>(l,"pendingRummage");}
                    break;}
                case "pedestal":{
                    var p=o.GetComponent<PedestalArtifactSpawner>();
                    if(load)SiteSet(p,"artifactSpawned",r.A);else r.A=SiteField<bool>(p,"artifactSpawned");
                    break;}
                case "house":{
                    var h=o.GetSMI<LonelyMinionHouse.Instance>();
                    if(load)h.sm.QuestProgress.Set(r.X,h);else r.X=h.sm.QuestProgress.Get(h);
                    break;}
                case "minor":{
                    var f=o.GetSMI<MinorFossilDigSite.Instance>();
                    if(load){f.sm.IsQuestCompleted.Set(r.C,f);f.sm.IsRevealed.Set(r.B,f);f.sm.MarkedForDig.Set(r.A,f);}
                    else{r.A=f.sm.MarkedForDig.Get(f);r.B=f.sm.IsRevealed.Get(f);r.C=f.sm.IsQuestCompleted.Get(f);}
                    break;}
                case "dig":{
                    var f=o.GetSMI<FossilHuntInitializer.Instance>();
                    if(load){f.sm.storyCompleted.Set(r.A,f);f.sm.wasStoryStarted.Set(r.B,f);}
                    else{r.A=f.sm.storyCompleted.Get(f);r.B=f.sm.wasStoryStarted.Get(f);}
                    break;}
                case "brain":{
                    var b=o.GetComponent<MegaBrainTank>();
                    if(load)SiteSet(b,"introDisplayed",r.A);else r.A=SiteField<bool>(b,"introDisplayed");
                    break;}
                case "print":{
                    var p=o.GetSMI<HijackedHeadquarters.Instance>();
                    if(load){
                        RequireSite(r.Keys.Length==r.Counts.Length && r.Counts.All(n=>n>=0),"打印记录");
                        p.printCounts.Clear();
                        for(int i=0;i<r.Keys.Length;i++)p.printCounts.Add(new Tag(r.Keys[i]),r.Counts[i]);
                        SiteSet(p,"m_introPopupSeen",r.A);p.userMaxCapacity=r.X;
                        p.sm.hasBeenCompleted.Set(r.B,p);p.sm.passcodeUnlocked.Set(r.C,p);p.sm.interceptCharges.Set(r.N,p);
                    }else{
                        r.Keys=p.printCounts.Keys.Select(t=>t.Name).ToArray();r.Counts=p.printCounts.Values.ToArray();
                        r.A=SiteField<bool>(p,"m_introPopupSeen");r.X=p.userMaxCapacity;
                        r.B=p.sm.hasBeenCompleted.Get(p);r.C=p.sm.passcodeUnlocked.Get(p);r.N=p.sm.interceptCharges.Get(p);
                    }
                    break;}
                case "rover":{
                    var p=o.GetSMI<MorbRoverMaker.Instance>();
                    if(load){
                        SiteSet(p,"lastastMaterialsConsumedTemp",r.Y);SiteSet(p,"lastastMaterialsConsumedDiseases",r.Disease);
                        p.sm.WasUncoverByDuplicant.Set(r.A,p);p.sm.UncoverOrderRequested.Set(r.B,p);
                        p.sm.Germs.Set(r.Germs,p);p.sm.CraftProgress.Set(r.X,p);
                    }else{
                        r.Y=SiteField<float>(p,"lastastMaterialsConsumedTemp");r.Disease=SiteField<Klei.SimUtil.DiseaseInfo>(p,"lastastMaterialsConsumedDiseases");
                        r.A=p.sm.WasUncoverByDuplicant.Get(p);r.B=p.sm.UncoverOrderRequested.Get(p);
                        r.Germs=p.sm.Germs.Get(p);r.X=p.sm.CraftProgress.Get(p);
                    }
                    break;}
                case "critter":{
                    var p=o.GetSMI<GravitasCreatureManipulator.Instance>();
                    if(load){
                        p.ScannedSpecies.Clear();foreach(string key in r.Keys)p.ScannedSpecies.Add(new Tag(key));
                        SiteSet(p,"m_introPopupSeen",r.A);SiteSet(p,"m_morphModeUnlocked",r.B);
                        if(r.C){
                            var animal=o.GetComponent<Storage>().items.Single(a=>a!=null && a.GetComponent<CreatureBrain>()!=null);
                            p.SetCritterTarget(animal);
                            if(r.D)p.GoTo(p.sm.operational.working.loop);
                        }
                        p.sm.cooldownTimer.Set(r.X,p);p.sm.workingTimer.Set(r.Y,p);
                    }else{
                        r.C=p.IsCritterStored;
                        r.D=p.IsInsideState(p.sm.operational.working.loop);
                        RequireSite(r.C || p.sm.creatureTarget.Get(p)==null,"捕捉中的动物");
                        r.Keys=p.ScannedSpecies.Select(t=>t.Name).ToArray();
                        r.A=SiteField<bool>(p,"m_introPopupSeen");r.B=SiteField<bool>(p,"m_morphModeUnlocked");
                        r.X=p.sm.cooldownTimer.Get(p);r.Y=p.sm.workingTimer.Get(p);
                    }
                    break;}
                case "minnow":{
                    var p=o.GetSMI<MinnowImperativePOIStates.Instance>();
                    if(load){
                        p.sm.hasShownQuestPopup.Set(r.A,p);p.sm.hasShownCompletedPopup.Set(r.B,p);
                        p.sm.hasClickedSideScreen.Set(r.C,p);p.sm.isCompleted.Set(r.D,p);
                    }else{
                        r.A=p.sm.hasShownQuestPopup.Get(p);r.B=p.sm.hasShownCompletedPopup.Get(p);
                        r.C=p.sm.hasClickedSideScreen.Get(p);r.D=p.sm.isCompleted.Get(p);
                    }
                    break;}
                case "geo":{
                    var p=o.GetComponent<GeothermalController>();
                    if(load){
                        var type=p.State.GetType();RequireSite(Enum.IsDefined(type,r.N),"地热控制器");SiteSet(p,"state",Enum.ToObject(type,r.N));
                        p.smi.GoTo(p.smi.sm.root);
                    }else r.N=(int)p.State;
                    break;}
                case "vent":{
                    var p=o.GetComponent<GeothermalVent>();
                    var list=SiteField<List<GeothermalVent.ElementInfo>>(p,"availableMaterial");
                    var progress=SiteField<object>(p,"progress");
                    if(load){
                        RequireSite(Enum.IsDefined(progress.GetType(),r.N) && r.Materials.All(x=>x.mass>=0 && Real(x.mass) &&
                            Real(x.temperature) && ElementLoader.FindElementByHash(x.elementHash)!=null),"地热喷口");
                        SiteSet(p,"progress",Enum.ToObject(progress.GetType(),r.N));SiteSet(p,"recentMass",r.X);
                        list.Clear();
                        foreach(var m in r.Materials){
                            var local=m;local.elementIdx=ElementLoader.FindElementByHash(local.elementHash).idx;
                            list.Add(local);
                        }
                        p.smi.GoTo(p.smi.sm.root);
                    }else{r.N=(int)progress;r.X=SiteField<float>(p,"recentMass");r.Materials=list.ToArray();}
                    break;}
                }
            }
            private static void PrimeSite(GameObject o,SiteObject r){
                var activation=o.GetComponent<Activatable>();
                if(activation!=null){
                    SiteSet(activation,"activated",r.Activated);
                    SiteSet(activation,"awaitingActivation",r.Awaiting);
                }
                if(r.Kind=="geo" || r.Kind=="vent"){
                    var component=r.Kind=="geo"?(object)o.GetComponent<GeothermalController>():o.GetComponent<GeothermalVent>();
                    string key=r.Kind=="geo"?"state":"progress";
                    var type=SiteField<object>(component,key).GetType();
                    RequireSite(Enum.IsDefined(type,r.N),r.Tag);
                    SiteSet(component,key,Enum.ToObject(type,r.N));
                }
            }
            private static void PrepareSites(WorldContainer w,WorldSites sites){
                var fog=sites.Fog.GroupBy(x=>x).ToDictionary(g=>g.Key,g=>g.Count());
                var roots=SiteRoots(w).Where(o=>KindOf(o)!=null).ToDictionary(o=>Grid.PosToCell(o)+"/"+o.GetComponent<KPrefabID>().PrefabTag.Name);
                var active=sites.Objects.ToDictionary(r=>r.Cell+"/"+r.Tag);
                foreach(var r in sites.Objects){
                    var prefab=Prefab(r.Tag);
                    RequireSite(InWorld(w,r.Cell) && prefab!=null && r.Kind!=null && KindOf(prefab)==r.Kind &&
                        Real(r.X) && Real(r.Y) && r.Clocks.All(Real),"对象 "+r.Tag);
                }
                // The source array contains only pending entries. Retire old callbacks
                // for cleared rocks, resources and rewards, without calling OnReveal.
                foreach(var s in PendingSites(w).ToList()){
                    string key=SiteKey(s);
                    int n;
                    if(fog.TryGetValue(key,out n) && n>0){fog[key]=n-1;continue;}
                    SiteObject placed;
                    // A pre-371 handoff has no warp rows. Do not discard its
                    // local templates just because its source revealed them.
                    if(!active.ContainsKey(key) && s.spawnInfo.id.StartsWith("Warp",StringComparison.Ordinal)){
                        var template=Prefab(s.spawnInfo.id);
                        if(template!=null && KindOf(template)=="warp")continue;
                    }
                    if(active.TryGetValue(key,out placed) && !roots.ContainsKey(key)){
                        var info=s.spawnInfo;
                        var obj=WorldGenSpawner.Spawnable.GetSpawnableCallback(info.type)(info,0);
                        RequireSite(obj!=null && placed.Local==null,"原版生成 "+key);
                        placed.Local=obj;
                        PrimeSite(obj,placed);
                        var pedestal=obj.GetComponent<PedestalArtifactSpawner>();
                        if(pedestal!=null)SiteSet(pedestal,"artifactSpawned",true);
                        obj.SetActive(true);
                        obj.Trigger(1119167081,(object)info);
                    }
                    s.FreeResources();
                }
                // WorldGenSpawner.SpawnTag may already have instantiated a
                // receiver in the destination's fog, even on read-only worlds.
                foreach(var kv in roots)if(KindOf(kv.Value)=="warp" && !active.ContainsKey(kv.Key)){
                    int n;
                    if(fog.TryGetValue(kv.Key,out n) && n>0)fog[kv.Key]=n-1;
                }
                int unresolved=fog.Values.Sum();
                Debug.Log("[Galaxy Sites] pending W"+w.id+" unmatched="+unresolved);
                RequireSite(unresolved==0,"两份存档的未探索对象不匹配");
                foreach(var kv in roots)if(!active.ContainsKey(kv.Key)){
                    if(KindOf(kv.Value)=="warp")continue;
                    foreach(var store in kv.Value.GetComponents<Storage>())DrainCargo(store);
                    Util.KDestroyGameObject(kv.Value);
                }
                // A previous reveal may already have retired the local callback.
                foreach(var kv in active){
                    var r=kv.Value;
                    if(r.Local!=null)continue;
                    GameObject o;
                    roots.TryGetValue(kv.Key,out o);
                    if(o==null){
                        var prefab=Prefab(r.Tag);
                        Debug.Log("[Galaxy Sites] no fog anchor "+kv.Key);
                        RequireSite(prefab.GetComponent<BuildingComplete>()==null,"缺少原版模板 "+kv.Key);
                        o=Util.KInstantiate(prefab,Grid.CellToPosCBC(r.Cell,Grid.SceneLayer.Building));
                        RequireSite(o!=null,r.Tag);
                        PrimeSite(o,r);
                        o.SetActive(true);
                    }
                    r.Local=o;
                }
            }
            private void FinishSites(){
                var sites=arrivingSites;
                if(sites==null)return;
                foreach(var r in sites.Objects){
                    var o=r.Local;
                    RequireSite(o!=null && o.GetMyWorldId()==sites.World && Grid.PosToCell(o)==r.Cell && KindOf(o)==r.Kind,r.Tag);
                    var bins=o.GetComponents<Storage>();
                    var tasks=o.GetComponents<Workable>();
                    RequireSite(bins.Length==r.Bins.Length && tasks.Length==r.Clocks.Length,r.Tag);
                    for(int i=0;i<bins.Length;i++)FillCabinStore(bins[i],r.Cell,r.Bins[i]);
                    SiteValues(o,r,true);
                    for(int i=0;i<tasks.Length;i++)if(r.Clocks[i]>=0)tasks[i].WorkTimeRemaining=r.Clocks[i];
                }
                foreach(var q in sites.Quests)PutQuest(q,sites);
                Debug.Log("[Galaxy Sites] restored W"+sites.World+" objects="+sites.Objects.Count+" quests="+sites.Quests.Count);
                arrivingSites=null;
            }
        }
    }
}
