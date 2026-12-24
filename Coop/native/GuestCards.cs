using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Database;
using Klei.AI;
using UnityEngine;

namespace GalaxyCoop.Native
{
    // Transmit identifiers and displayed levels, never deserialize arbitrary game objects.
    internal sealed class GuestCards
    {
        private CharacterContainer[] slots;
        private readonly string[] shown=new string[3];
        internal bool Ready { get { return slots!=null && shown.All(s=>s!=null); } }
        internal int Index(CharacterContainer c){return slots==null?-1:Array.IndexOf(slots,c);}
        internal void FinishEditing(){foreach(var c in slots)c.ForceStopEditingTitle();}

        internal static string Encode(MinionStartingStats s){
            if(s==null)return "";
            using(var stream=new MemoryStream())
            using(var w=new BinaryWriter(stream)){
                w.Write(s.personality.Id);
                w.Write(s.stressTrait==null?"":s.stressTrait.Id);
                w.Write(s.joyTrait==null?"":s.joyTrait.Id);
                w.Write(s.Traits.Count);
                foreach(var t in s.Traits)w.Write(t.Id);
                w.Write(s.StartingLevels.Count);
                foreach(var p in s.StartingLevels){w.Write(p.Key);w.Write(p.Value);}
                w.Write(s.skillAptitudes.Count);
                foreach(var p in s.skillAptitudes){w.Write(p.Key.Id);w.Write(p.Value);}
                return Convert.ToBase64String(stream.ToArray());
            }
        }
        private static int Count(BinaryReader r){
            int n=r.ReadInt32();
            if(n<0 || n>128)throw new InvalidDataException("候选人数据过长");
            return n;
        }
        internal static MinionStartingStats Decode(OpeningRow row){
            using(var r=new BinaryReader(new MemoryStream(Convert.FromBase64String(row.Summary),false))){
                var db=Db.Get();
                var personality=db.Personalities.TryGet(r.ReadString());
                if(personality==null)throw new InvalidDataException("本机缺少对应复制人");
                var s=new MinionStartingStats(personality);
                s.Name=row.Label;
                string stress=r.ReadString(),joy=r.ReadString();
                s.stressTrait=stress==""?null:db.traits.Get(stress);
                s.joyTrait=joy==""?null:db.traits.Get(joy);
                s.Traits.Clear();s.StartingLevels.Clear();s.skillAptitudes.Clear();
                int n=Count(r);
                for(int i=0;i<n;i++)s.Traits.Add(db.traits.Get(r.ReadString()));
                n=Count(r);
                for(int i=0;i<n;i++)s.StartingLevels.Add(r.ReadString(),r.ReadInt32());
                n=Count(r);
                for(int i=0;i<n;i++)s.skillAptitudes.Add(db.SkillGroups.Get(r.ReadString()),r.ReadSingle());
                if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("候选人数据格式错误");
                return s;
            }
        }
        internal bool Matches(MinionSelectScreen screen){return OpeningCompatibility.Matches(screen,slots);}
        internal void Apply(MinionSelectScreen screen,OpeningSnapshot view){
            if(!Matches(screen))return;
            if(slots==null){
                var all=(IEnumerable)AccessTools.Field(typeof(CharacterSelectionController),"containers").GetValue(screen);
                slots=all.Cast<CharacterContainer>().ToArray();
            }
            for(int i=0;i<3;i++){
                var row=view.Rows.FirstOrDefault(v=>v.Key=="1:"+i);
                if(row==null || row.Summary==""){shown[i]=null;continue;}
                string stamp=row.Label+"|"+row.Summary;
                if(shown[i]==stamp)continue;
                slots[i].SetMinion(Decode(row));
                shown[i]=stamp;
            }
        }

        [HarmonyPatch(typeof(CharacterContainer),"Reshuffle")]
        private static class Roll{
            private static bool Prefix(CharacterContainer __instance){
                var g=OpeningGuest.Active;
                return g==null || !g.EditCard(__instance,OpeningAction.Reroll);
            }
        }
        [HarmonyPatch(typeof(MinionSelectScreen),"ReshuffleAll")]
        private static class All{
            private static bool Prefix(){return OpeningGuest.Active==null || !OpeningGuest.Active.AllCards();}
        }
        [HarmonyPatch(typeof(CharacterContainer),"OnArchetypeEntryClick")]
        private static class Interest{
            private static bool Prefix(CharacterContainer __instance,IListableOption __0){
                var g=OpeningGuest.Active;
                return g==null || !g.EditCard(__instance,OpeningAction.Focus,__0==null?"":((SkillGroup)__0).Id);
            }
        }
        [HarmonyPatch(typeof(CharacterContainer),"OnModelEntryClick")]
        private static class Model{
            private static bool Prefix(CharacterContainer __instance,IListableOption __0){
                var g=OpeningGuest.Active;
                if(g==null)return true;
                var tags=__0==null?null:(List<Tag>)AccessTools.Field(__0.GetType(),"permittedModels").GetValue(__0);
                return !g.EditCard(__instance,OpeningAction.Model,tags==null?"":tags.Contains(GameTags.Minions.Models.Bionic)?"bionic":"normal");
            }
        }
        [HarmonyPatch(typeof(CharacterContainer),"OnNameChanged")]
        private static class Name{
            private static bool Prefix(CharacterContainer __instance,string __0){
                var g=OpeningGuest.Active;
                return g==null || !g.EditCard(__instance,OpeningAction.Rename,__0);
            }
        }
    }
}
