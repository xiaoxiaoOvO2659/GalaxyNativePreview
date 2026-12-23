using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // An idle bay can receive a replicated artifact after the destination event.
        // Re-evaluate the original state machine without moving or respawning the ship.
        private static void RefreshArtifactBays(Clustercraft ship)
        {
            foreach(var smi in ship.GetAllArtifactHarvestModules())
                smi.CheckIfCanHarvest();
        }

        [HarmonyPatch(typeof(ArtifactHarvestModule.StatesInstance),"HarvestFromHexCell")]
        private static class ArtifactPickup
        {
            private static bool Prefix(ArtifactHarvestModule.StatesInstance __instance,float __0)
            {
                if(!SplitFlight() || __instance==reservedBay)return true;
                if(LandingPending(__instance.GetComponent<RocketModuleCluster>()))return false;
                var rack=__instance.GetComponent<ArtifactModule>();
                if(rack==null || rack.Occupant!=null || rack.GetComponent<Storage>().items.Count!=0)return false;
                if(!GuestChart())return true;
                if(OfflineStock()){
                    if(__0>0 && __instance.CheckIfCanHarvest())PairRoom.StageRelic(__instance);
                    return false;
                }
                if(PublicRoom!=null && __0>0 && __instance.CheckIfCanHarvest())
                    PublicRoom.Work(__instance.GetComponent<RocketModuleCluster>(),__0,false);
                return false;
            }
        }
        private static ArtifactHarvestModule.StatesInstance reservedBay;

        // Re-enter the native recharge state after loading an empty, renewable site.
        [HarmonyPatch(typeof(ArtifactPOIStates.Instance),"RechargePOI")]
        private static class OfflineArtifactCharge
        {
            private static bool Prefix(ArtifactPOIStates.Instance __instance){
                return !GuestChart() || (OfflineStock() && CanHold(SkyMarker()) && __instance.configuration!=null &&
                    !__instance.configuration.DestroyOnHarvest() && !__instance.HasArtifactAvailableInHexCell());
            }
        }
        [HarmonyPatch(typeof(ArtifactPOIStates.Instance),"StartSM")]
        private static class ResumeArtifactSite
        {
            private static void Postfix(ArtifactPOIStates.Instance __instance)
            {
                if(SplitFlight() && __instance.configuration!=null &&
                    !__instance.configuration.DestroyOnHarvest() && !__instance.HasArtifactAvailableInHexCell())
                    __instance.sm.OnHexCellInventoryChangedSignal.Trigger(__instance);
            }
        }

        private sealed partial class PairRoom
        {
            // Original cell inventories store one unit per artifact. Include the host
            // spawn count so an old request cannot take the next roll of the same type.
            private const string ArtifactPrefix="@artifact/";
            private static int Generation(AxialI hex)
            {
                var site=new Stock(hex).Artifact;
                return site==null?0:(int)harvestCount.GetValue(site);
            }
            private static bool IsRelic(StarmapHexCellInventory.SerializedItem item)
            {
                if(!item.IsEntity || item.Mass<1)return false;
                var prefab=Assets.TryGetPrefab(item.ID);
                return prefab!=null && prefab.HasTag(GameTags.Artifact) && prefab.GetComponent<SpaceArtifact>()!=null;
            }
            private static string RelicKey(AxialI hex,Tag tag)
            {
                return ArtifactPrefix+Generation(hex).ToString(CultureInfo.InvariantCulture)+"/"+tag.Name;
            }
            private static Tag RelicTag(Line row)
            {
                int slash=row.Item.IndexOf('/',ArtifactPrefix.Length);
                int generation;
                if(slash<=ArtifactPrefix.Length || !int.TryParse(row.Item.Substring(ArtifactPrefix.Length,slash-ArtifactPrefix.Length),
                    NumberStyles.None,CultureInfo.InvariantCulture,out generation) || (row.Mass!=1 && row.Mass!=0))
                    throw new InvalidDataException("文物批次无效");
                string id=row.Item.Substring(slash+1);
                var prefab=Prefab(id);
                if(prefab==null || prefab.GetComponent<SpaceArtifact>()==null || !prefab.HasTag(GameTags.Artifact) ||
                    !Game.IsCorrectDlcActiveForCurrentSave(prefab.GetComponent<KPrefabID>()))
                    throw new InvalidDataException("文物类型或 DLC 不匹配");
                return new Tag(id);
            }
            private static void QuoteArtifact(ArtifactModule rack,Line row,Batch batch)
            {
                if(rack.Occupant!=null || rack.GetComponent<Storage>().items.Count!=0)return;
                StarmapHexCellInventory inv;
                if(!StarmapHexCellInventory.AllInventories.TryGetValue(row.Hex,out inv))return;
                foreach(var item in inv.Items){
                    if(!IsRelic(item))continue;
                    string key=RelicKey(row.Hex,item.ID);
                    if(batch.Rows.Count(l=>l.Hex==row.Hex && l.Item==key)>=item.Mass)continue;
                    row.Item=key;row.Mass=1;
                    batch.Rows.Add(row);
                    return;
                }
            }

            private static float ReserveArtifact(Line row,StarmapHexCellInventory inventory)
            {
                Tag tag=RelicTag(row);
                if(row.Item!=RelicKey(row.Hex,tag))return 0;
                var entry=inventory.Items.SingleOrDefault(item=>item.ID==tag);
                if(entry==null || !IsRelic(entry))return 0;
                // Do not spawn an extra physical artifact on the host. Vanilla deletion
                // emits the storage event which starts recharging a renewable site.
                AccessTools.Method(typeof(StarmapHexCellInventory),"DeleteItemMass").Invoke(inventory,new object[]{entry,1f});
                return 1;
            }

            private static void DeliverArtifact(Line row,RocketModuleCluster module)
            {
                var tag=RelicTag(row);
                var rack=module.GetComponent<ArtifactModule>();
                var collector=module.GetSMI<ArtifactHarvestModule.StatesInstance>();
                var store=module.GetComponent<Storage>();
                if(rack==null || collector==null || store==null || rack.Occupant!=null || store.items.Count!=0 || reservedBay!=null)
                    throw new InvalidDataException("交割文物舱已占用或失效，请恢复交割存档");
                // The ship may have returned home during provisional storage.
                var inv=ClusterGrid.Instance.AddOrGetHexCellInventory(module.CraftInterface.GetComponent<Clustercraft>().Location);
                var original=inv.Items;
                try{
                    inv.Items=new List<StarmapHexCellInventory.SerializedItem>{
                        new StarmapHexCellInventory.SerializedItem(tag,1f,Element.State.Vacuum)};
                    reservedBay=collector;
                    collector.HarvestFromHexCell(0);
                    if(inv.Items.Count!=0 || rack.Occupant==null || store.items.Count!=1 ||
                       store.items[0]!=rack.Occupant || rack.Occupant.GetComponent<KPrefabID>().PrefabTag!=tag ||
                       rack.Occupant.GetComponent<PrimaryElement>().Units!=1f)
                        throw new InvalidDataException("原版文物舱未正确接收文物");
                }finally{
                    reservedBay=null;
                    inv.Items=original;
                    inv.gameObject.Trigger((int)GameHashes.OnStorageChange);
                }
                Debug.Log("[Galaxy Artifact] delivered "+tag.Name+" flight="+row.Flight);
            }
        }
    }
}
