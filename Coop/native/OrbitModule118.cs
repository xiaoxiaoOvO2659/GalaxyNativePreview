using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Build() marks a ground footprint even without a pad. Spawn like a
        // saved in-flight module, letting MoveToPad claim cells only on landing.
        private static GameObject BuildOrbitModule118(BuildingDef def,List<Tag> mats,float temp)
        {
            var prefab=def.BuildingComplete;
            var material=ElementLoader.GetElement(mats[0]);
            if(material==null || def.IsFoundation || prefab.GetComponent<RocketModuleCluster>()==null)
                throw new InvalidDataException("Invalid orbital module "+def.PrefabID);

            var obj=Util.KInstantiate(prefab,new Vector3(-1f,-1f,0f));
            try{
                // Match Clustercraft.UpdateGroundTags(InFlight) before OnSpawn.
                // Do not serialize these tags. The craft owns them on reload.
                obj.RemoveTag(GameTags.RocketOnGround);
                obj.AddTag(GameTags.RocketNotOnGround);
                obj.AddTag(GameTags.RocketInSpace);
                obj.AddTag(GameTags.EntityInSpace);
                var element=obj.GetComponent<PrimaryElement>();
                element.ElementID=material.id;
                element.Temperature=temp;
                obj.name=prefab.name;
                var remove=obj.GetComponent<Deconstructable>();
                if(remove!=null)remove.constructionElements=mats.ToArray();
                // OnSpawn must not register a door at Grid.InvalidCell. The
                // rocket registers it at its true destination in MoveToPad.
                var access=obj.GetComponent<AccessControl>();
                if(access!=null)access.registered=false;
                obj.GetComponent<BuildingComplete>().SetCreationTime(-1f);
                obj.SetActive(true);
                var anim=obj.GetComponent<KBatchedAnimController>();
                if(anim!=null)anim.enabled=false;
                return obj;
            }catch{
                if(obj!=null)Util.KDestroyGameObject(obj);
                throw;
            }
        }
    }
}
