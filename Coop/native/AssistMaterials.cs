using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
 public sealed partial class NativeMod {
    private sealed partial class FourSession {
        private static bool AssistAvailable(BuildingDef def){
            return def!=null && def.IsAvailable() && def.ShouldShowInBuildMenu() &&
                Game.IsCorrectDlcActiveForCurrentSave(def);
        }
        internal static bool OwnerUnlocked(BuildingDef def){
            return AssistAvailable(def) && Db.Get().TechItems.IsTechItemComplete(def.PrefabID);
        }
        internal bool OffersOption(BuildingDef def){
            return ExtendedOptions || Array.IndexOf(BuildingIds,def.PrefabID)>=0;
        }
        internal bool ExtendedOptions {
            get{return hosts[SeatOf(Mark,ClusterManager.Instance.activeWorldId)].Extended;}
        }
        // The game's stable Tag hash works for both elements and manufactured
        // ingredients. Keep it local to the menu; actual orders carry exact IDs.
        private readonly Dictionary<Tag,List<Tag>> categoryMaterials=new Dictionary<Tag,List<Tag>>();
        private bool reportedStockLimit;
        private string PackExtendedStock(WorldContainer world){
            var unlocked=new HashSet<int>();
            var tags=new HashSet<Tag>();
            // IsTechItemComplete linearly scans resources. Index once per
            // snapshot, preserving the native first-match and no-item rules.
            var techs=new Dictionary<string,TechItem>(StringComparer.Ordinal);
            foreach(var item in Db.Get().TechItems.resources)
                if(item!=null && item.Id!=null && !techs.ContainsKey(item.Id))techs.Add(item.Id,item);
            foreach(var def in Assets.BuildingDefs){
                if(def==null)continue;
                try{
                    TechItem item;
                    if(!AssistAvailable(def) || (techs.TryGetValue(def.PrefabID,out item) && !item.IsComplete()))continue;
                    unlocked.Add(def.Tag.GetHash());
                    if(def.MaterialCategory==null)continue;
                    foreach(string category in def.MaterialCategory){
                        if(string.IsNullOrEmpty(category))continue;
                        Tag key=category;
                        List<Tag> materials;
                        if(!categoryMaterials.TryGetValue(key,out materials))
                            categoryMaterials[key]=materials=MaterialSelector.GetValidMaterials(key);
                        tags.UnionWith(materials);
                    }
                }catch(Exception e){
                    Debug.LogWarning("[GT Assist] build option "+def.PrefabID+" "+e.Message);
                }
            }
            // Keep enough headroom for the permit header and Base64. Unknown
            // local prefabs simply have no matching menu button or material.
            using(var stream=new MemoryStream())
            using(var w=new BinaryWriter(stream)){
                w.Write(0);
                int count=0;
                foreach(var tag in tags){
                    float kg=world.worldInventory.GetAmount(tag,true);
                    if(!(kg>0) || float.IsInfinity(kg))continue;
                    if(stream.Length+8>6000){StockLimit();break;}
                    w.Write(tag.GetHash());w.Write(kg);count++;
                }
                foreach(int id in unlocked){
                    if(stream.Length+4>6000){StockLimit();break;}
                    w.Write(id);
                }
                stream.Position=0;w.Write(count);
                return "|"+Convert.ToBase64String(stream.ToArray())+"|368";
            }
        }
        private void StockLimit(){
            if(reportedStockLimit)return;
            reportedStockLimit=true;
            Debug.LogWarning("[GT Assist] partial building menu: stock exceeds 6000 bytes");
        }
        private void ReadExtendedStock(Permit p,byte[] bytes){
            if(bytes.Length<4 || bytes.Length>6000 || bytes.Length%4!=0)return;
            var stock=new Dictionary<Tag,float>();
            var unlocked=new HashSet<int>();
            using(var r=new BinaryReader(new MemoryStream(bytes))){
                int n=r.ReadInt32();
                if(n<0 || n>(bytes.Length-4)/8)return;
                for(int j=0;j<n;j++){
                    var tag=new Tag(r.ReadInt32());float kg=r.ReadSingle();
                    if(tag.IsValid && kg>0 && !float.IsInfinity(kg))stock[tag]=kg;
                }
                while(r.BaseStream.Position<bytes.Length)unlocked.Add(r.ReadInt32());
            }
            p.Extended=true;p.Unlocked=unlocked;
            p.Stock=stock;p.StockUntil=Time.realtimeSinceStartup+20;
        }
        // A permit carries only the owner's net buildable mass. No inventory objects.
        private string PackStock(Permit p){
            p.RefreshAt=Time.realtimeSinceStartup+5;
            try{
                var world=ClusterManager.Instance.GetWorld(p.World);
                if(p.Extended)return PackExtendedStock(world);
                var tags=new HashSet<Tag>();
                using(var stream=new MemoryStream())
                using(var w=new BinaryWriter(stream)){
                    foreach(var id in BuildingIds){
                        var def=Assets.GetBuildingDef(id);
                        if(def==null || def.MaterialCategory.Length!=1)continue;
                        foreach(var tag in MaterialSelector.GetValidMaterials(def.MaterialCategory[0])){
                            if(!tags.Add(tag))continue;
                            var e=ElementLoader.GetElement(tag);
                            if(e==null)continue;
                            float kg=world.worldInventory.GetAmount(tag,true);
                            if(!(kg>0) || float.IsInfinity(kg))continue;
                            if(stream.Length>=6000)throw new InvalidDataException("Assist material list too large");
                            w.Write((int)e.id);w.Write(kg);
                        }
                    }
                    return "|"+Convert.ToBase64String(stream.ToArray())+"|"+TechMask();
                }
            }catch(Exception e){Debug.LogWarning("[GT Assist] material snapshot "+e.Message);return "";}
        }
        private void ReadStock(Permit p,string[] fields){
            if(fields.Length<5)return;
            var bytes=Convert.FromBase64String(fields[4]);
            if(fields.Length==6 && fields[5]=="368"){ReadExtendedStock(p,bytes);return;}
            p.HasTech=fields.Length==6 && int.TryParse(fields[5],out p.Tech);
            if(bytes.Length%8!=0 || bytes.Length>6000)return;
            var stock=new Dictionary<Tag,float>();
            using(var r=new BinaryReader(new MemoryStream(bytes))){
                while(r.BaseStream.Position<bytes.Length){
                    var e=ElementLoader.FindElementByHash((SimHashes)r.ReadInt32());
                    float kg=r.ReadSingle();
                    if(e!=null && kg>0 && !float.IsInfinity(kg))stock[e.tag]=kg;
                }
            }
            p.Stock=stock;p.StockUntil=Time.realtimeSinceStartup+20;
        }
        internal bool AssistMass(Tag tag,out float kg){
            kg=0;
            if(ClusterManager.Instance==null)return false;
            int world=ClusterManager.Instance.activeWorldId;
            int i=SeatOf(Mark,world);
            if(i<0 || i>=Size || i==me || hosts[i]==null || !CanAssist(world))return false;
            var p=hosts[i];
            if(p.Stock!=null && Time.realtimeSinceStartup<p.StockUntil)p.Stock.TryGetValue(tag,out kg);
            return true;
        }
    }

    // ToggleEntry caches local category visibility permanently on research
    // completion. Answer only its query, without changing that cached value.
    [HarmonyPatch]
    private static class AssistCategory {
        private static MethodBase TargetMethod(){
            return AccessTools.Method(AccessTools.Inner(typeof(PlanScreen),"ToggleEntry"),"AreAnyRequiredTechItemsAvailable");
        }
        private static bool Prefix(List<BuildingDef> ___buildingDefs,ref bool __result){
            if(!Assisting() || !four.ExtendedOptions || ___buildingDefs==null)return true;
            __result=false;
            foreach(var def in ___buildingDefs){
                if(def!=null && four.BuildOption(def)){__result=true;break;}
            }
            return false;
        }
    }

    // Redirect just the construction UI call sites. Gameplay, inventory, discovery
    // and the final owner-side MaterialsAvailable check always use native values.
    [HarmonyPatch]
    private static class AssistMaterialMenu {
        private static IEnumerable<MethodBase> TargetMethods(){
            foreach(var type in new[]{typeof(MaterialSelector),typeof(MaterialSelectionPanel),typeof(ProductInfoScreen),typeof(ResourceRemainingDisplayScreen)})
                foreach(var method in AccessTools.GetDeclaredMethods(type)){
                    switch(method.Name){
                        case "SetToggleBGImage":case "RefreshToggleContents":case "IsEnoughMass":
                        case "AutoSelectAvailableMaterialInternal":case "Filter":case "Update":case "GetString":
                            if(method.GetMethodBody()!=null)yield return method;
                            break;
                    }
                }
        }
        private static float Amount(WorldInventory inv,Tag tag,bool related){
            float kg;
            if(four!=null && ClusterManager.Instance!=null && ClusterManager.Instance.activeWorld!=null &&
                inv==ClusterManager.Instance.activeWorld.worldInventory && four.AssistMass(tag,out kg))return kg;
            return inv.GetAmount(tag,related);
        }
        private static bool Known(DiscoveredResources resources,Tag tag){
            float kg;
            if(four!=null && four.AssistMass(tag,out kg))return kg>0;
            return resources.IsDiscovered(tag);
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
            var amount=AccessTools.Method(typeof(WorldInventory),"GetAmount",new[]{typeof(Tag),typeof(bool)});
            var known=AccessTools.Method(typeof(DiscoveredResources),"IsDiscovered",new[]{typeof(Tag)});
            foreach(var ins in instructions){
                if(ins.Calls(amount) || ins.Calls(known)){
                    ins.operand=AccessTools.Method(typeof(AssistMaterialMenu),ins.Calls(amount)?"Amount":"Known");
                    ins.opcode=OpCodes.Call;
                }
                yield return ins;
            }
        }
    }
 }
}
