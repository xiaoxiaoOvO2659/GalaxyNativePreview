using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace GalaxyCoop.Native {
    internal static class OpeningCompatibility {
        internal const string Mismatch="请等待候选人生成，至少保留一张有效卡片。";
        private static readonly FieldInfo containers=AccessTools.Field(typeof(CharacterSelectionController),"containers");
        internal static CharacterContainer[] Cards(MinionSelectScreen screen){
            if(screen==null)return new CharacterContainer[0];
            return ((System.Collections.IEnumerable)containers.GetValue(screen)).Cast<CharacterContainer>().ToArray();
        }
        // Keep a vertical scroll grid inside the viewport without naming any UI hierarchy or mod.
        internal static void Fit(MinionSelectScreen screen){
            var cards=Cards(screen);
            if(cards.Length==0 || cards[0]==null)return;
            var grid=cards[0].GetComponentInParent<UnityEngine.UI.GridLayoutGroup>();
            if(grid==null || grid.constraint!=UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount)return;
            var scroll=grid.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            if(scroll==null || !scroll.vertical || scroll.horizontal)return;
            var rt=(UnityEngine.RectTransform)grid.transform;
            float scale=UnityEngine.Mathf.Abs(rt.lossyScale.x);
            if(scale<=0 || grid.cellSize.x+grid.spacing.x<=0)return;
            float available=UnityEngine.Screen.width*.94f/scale-grid.padding.horizontal;
            int fit=UnityEngine.Mathf.Max(1,UnityEngine.Mathf.FloorToInt((available+grid.spacing.x)/(grid.cellSize.x+grid.spacing.x)));
            if(fit<grid.constraintCount)grid.constraintCount=fit;
        }
        internal static bool Matches(MinionSelectScreen screen,CharacterContainer[] original){
            var list=Cards(screen);
            return list.Length>0 && list.All(x=>x!=null) && (original==null || list.SequenceEqual(original));
        }
        internal static string Pack(CharacterContainer[] list){
            if(list.Length==0)throw new InvalidDataException(Mismatch);
            using(var stream=new MemoryStream())
            using(var w=new BinaryWriter(stream)){
                foreach(var c in list){
                    if(c==null || c.Stats==null)throw new InvalidDataException(Mismatch);
                    w.Write(c.Stats.Name);w.Write(GuestCards.Encode(c.Stats));
                    if(stream.Length>OpeningProtocol.TeamBudget*3/4)throw new InvalidDataException("名单超过单次消息容量，请减少人物或附加内容");
                }
                return Convert.ToBase64String(stream.ToArray());
            }
        }
        internal static MinionStartingStats[] Unpack(string data){
            using(var r=new BinaryReader(new MemoryStream(Convert.FromBase64String(data),false))){
                var team=new System.Collections.Generic.List<MinionStartingStats>();
                while(r.BaseStream.Position<r.BaseStream.Length){
                    var row=new OpeningRow{Label=r.ReadString(),Summary=r.ReadString()};
                    if(row.Label.Length>256 || row.Summary.Length>16384)throw new InvalidDataException("人物资料超长");
                    var s=GuestCards.Decode(row);
                    if(s.Traits.Any(x=>x==null) || s.StartingLevels.Any(x=>x.Key.Length>128 || x.Value< -10000 || x.Value>10000) ||
                        s.skillAptitudes.Values.Any(x=>float.IsNaN(x)||Math.Abs(x)>10000) || GuestCards.Encode(s)!=row.Summary)
                        throw new InvalidDataException("房主无法还原人物，请核对双方的角色、特质和技能模组");
                    team.Add(s);
                }
                if(team.Count==0)throw new InvalidDataException(Mismatch);
                return team.ToArray();
            }
        }
    }
}
