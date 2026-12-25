using Klei.AI;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
    public sealed partial class NativeMod {
        private static bool LocalAlertMode(){
            if(SaveGame.Instance==null || KMonoBehaviour.isLoadingScene || ClusterManager.Instance==null)return false;
            var m=SaveGame.Instance.GetComponent<SubscribedPlanet>();
            return m!=null && m.Crewless;
        }
        // ColonyDiagnostic has its own alert sounds and inactive-world badges.
        // Set the result here because derived diagnostics override Evaluate.
        [HarmonyPatch(typeof(ColonyDiagnostic),"SetResult")]
        private static class ScopeDiagnostic {
            static void Prefix(ColonyDiagnostic __instance,ref ColonyDiagnostic.DiagnosticResult __0){
                if(!(__instance is MeteorDiagnostic) && ReadOnlyWorld(__instance.worldID))
                    __0=ColonyDiagnosticUtility.NoDataResult;
            }
        }
        // The vanilla report discards the producer's location. Filter only the
        // reporting call, never the simulation step or the producer's output.
        [HarmonyPatch]
        private static class ScopeOxygen {
            static IEnumerable<MethodBase> TargetMethods(){
                yield return AccessTools.Method(typeof(BuildingElementEmitter),"UnsafeUpdate");
                yield return AccessTools.Method(typeof(ElementConverter),"ConvertMass");
                yield return AccessTools.Method(typeof(EntityElementExchanger),"OnSimConsume");
                yield return AccessTools.Method(typeof(OxyCoral.Instance),"CreateOxygenBubble");
            }
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
                var report=AccessTools.Method(typeof(ReportManager),"ReportValue");
                foreach(var ins in instructions){
                    if(ins.Calls(report)){
                        yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(ins);
                        yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(ScopeOxygen),"Record"));
                    }else yield return ins;
                }
            }
            static void Record(ReportManager manager,ReportManager.ReportType kind,float amount,string note,string context,object producer){
                if(kind==ReportManager.ReportType.OxygenCreated && LocalAlertMode()){
                    var c=producer as Component;
                    var coral=producer as OxyCoral.Instance;
                    if(ProtectedTarget(c!=null?c.gameObject:coral!=null?coral.gameObject:null))return;
                }
                manager.ReportValue(kind,amount,note,context);
            }
        }
        [HarmonyPatch(typeof(ReportManager),"ReportValueWithPrefabInstanceContext")]
        private static class ScopeBreathing {
            static bool Prefix(ReportManager.ReportType __0,KPrefabID __2){
                return __0!=ReportManager.ReportType.OxygenCreated || __2==null || !ProtectedTarget(__2.gameObject);
            }
        }
        private static WorldContainer AlertWorld(ClusterManager cluster){
            var active=cluster.activeWorld;
            if(!LocalAlertMode() || (active!=null && !ReadOnlyWorld(active.id)))return active;
            foreach(var minion in Components.LiveMinionIdentities.Items){
                if(minion==null)continue;
                var w=cluster.GetWorld(minion.GetMyWorldId());
                if(w!=null && !ReadOnlyWorld(w.id))return w;
            }
            return null;
        }
        [HarmonyPatch(typeof(Tutorial),"GetUnrefrigeratedFood")]
        private static class ScopeFridge {
            static bool Prefix(ref int __result){
                if(!LocalAlertMode() || AlertWorld(ClusterManager.Instance)!=null)return true;
                __result=0;return false;
            }
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
                var get=AccessTools.PropertyGetter(typeof(ClusterManager),"activeWorld");
                foreach(var ins in instructions){
                    if(ins.Calls(get)){ins.opcode=OpCodes.Call;ins.operand=AccessTools.Method(typeof(NativeMod),"AlertWorld");}
                    yield return ins;
                }
            }
        }
        [HarmonyPatch(typeof(Tutorial),"EnoughFood")]
        private static class ScopeFood {
            static bool Prefix(ref bool __result){
                if(!LocalAlertMode() || !InspectingSubscription())return true;
                var w=AlertWorld(ClusterManager.Instance);
                int count=w==null?0:Components.LiveMinionIdentities.GetWorldItems(w.id).Count;
                __result=count==0 || w.worldInventory==null || WorldResourceAmountTracker<RationTracker>.Get().CountAmount(null,w.worldInventory)>=count*TUNING.FOOD.FOOD_CALORIES_PER_CYCLE;
                return false;
            }
        }
        // Only the query is filtered. Do not edit the registered generator list.
        [HarmonyPatch]
        private static class ScopeGenerator {
            static IEnumerable<MethodBase> TargetMethods(){
                foreach(string name in new[]{"OxygenGeneratorBuilt","OxygenGeneratorNotBuilt","ZoomToNextOxygenGenerator"})
                    yield return AccessTools.Method(typeof(Tutorial),name);
            }
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
                var field=AccessTools.Field(typeof(Tutorial),"oxygenGenerators");
                foreach(var ins in instructions){
                    yield return ins;
                    if(ins.opcode==OpCodes.Ldfld && field.Equals(ins.operand))
                        yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(ScopeGenerator),"LocalList"));
                }
            }
            static List<GameObject> LocalList(List<GameObject> all){
                if(!LocalAlertMode() || !all.Exists(o=>o==null || ProtectedTarget(o)))return all;
                return all.FindAll(o=>o!=null && !ProtectedTarget(o));
            }
        }
        private static bool LocalFacility(object o){
            var c=o as Component;
            return c!=null && !ProtectedTarget(c.gameObject);
        }
        [HarmonyPatch]
        private static class ScopeFacilities {
            static IEnumerable<MethodBase> TargetMethods(){
                foreach(string name in new[]{"ToiletExists","HygeneExists","FoodSourceExistsOnStartingWorld","CanTreatSickDuplicant"})
                    yield return AccessTools.Method(typeof(Tutorial),name);
            }
            static bool Prefix(MethodBase __originalMethod,ref bool __result){
                if(!LocalAlertMode())return true;
                switch(__originalMethod.Name){
                    case "ToiletExists":
                        __result=Components.Toilets.Items.Exists(LocalFacility) || Components.GunkExtractors.Items.Exists(LocalFacility);break;
                    case "HygeneExists":
                        __result=Components.HandSanitizers.Items.Exists(LocalFacility);break;
                    case "FoodSourceExistsOnStartingWorld":
                        __result=Components.GetMinionIdentitiesByModel(MinionConfig.MODEL).Count==0 ||
                            Components.ComplexFabricators.Items.Exists(c=>c is MicrobeMusher && LocalFacility(c));
                        if(!__result)foreach(int id in Components.PlantablePlots.GetWorldsIds()){
                            if(!ReadOnlyWorld(id) && Components.PlantablePlots.GetItems(id).Count>0){__result=true;break;}
                        }
                        break;
                    default:
                        __result=true;
                        if(!Components.Clinics.Items.Exists(LocalFacility))
                            foreach(var person in Components.LiveMinionIdentities.Items){
                                if(!LocalFacility(person))continue;
                                foreach(var s in person.GetSicknesses().ModifierList)
                                    if(s.Sickness.severity>=Klei.AI.Sickness.Severity.Major){__result=false;return false;}
                            }
                        break;
                }
                return false;
            }
        }
    }
}
