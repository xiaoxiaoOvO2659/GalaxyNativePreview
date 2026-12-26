using System;
using System.Linq;
using UnityEngine;
using Klei.CustomSettings;

namespace GalaxyCoop.Native {
    internal sealed partial class OpeningHost {
        private float refreshProgress;
        private OpeningPhase boardPhase;
        private OpeningRow[] board;
        private string approvedCrew;
        private int warpAtLaunch;

        // This is a display-only readiness indicator. Vanilla launch still validates the roster.
        private string HostCards(){
            if(!CanShowDepart || InvalidRoster)return null;
            var cards=OpeningCompatibility.Cards(crew);
            if(cards==null || cards.Length==0 || cards.Any(x=>x==null || x.Stats==null))return null;
            return string.Join("|",cards.Select(c=>GuestCards.Encode(c.Stats)+":"+c.Stats.Name).ToArray());
        }
        internal void ToggleHostCrew(){
            try{approvedCrew=approvedCrew==null?HostCards():null;refreshProgress=0;}
            catch(Exception e){approvedCrew=null;Debug.LogWarning("[Galaxy Setup] "+e.Message);}
        }
        internal OpeningRow[] Progress(){
            if(group==null || (phase!=OpeningPhase.Map && phase!=OpeningPhase.Crew))return null;
            if(boardPhase==phase && Time.realtimeSinceStartup<refreshProgress)return board;
            boardPhase=phase;refreshProgress=Time.realtimeSinceStartup+.25f;
            board=null;
            try{
                bool mapPhase=phase==OpeningPhase.Map;
                if(!mapPhase && approvedCrew!=null && approvedCrew!=HostCards())approvedCrew=null;
                int warp=mapPhase?StartMap.WarpMask():warpAtLaunch;
                var rows=new OpeningRow[group.Length+1];
                var firstProgress=Capture();
                for(int i=0;i<rows.Length;i++){
                    var page=Page(Math.Max(0,i-1));
                    bool online=i==0 || page.HasGuest;
                    var snapshot=i<2?firstProgress:page.Capture();
                    bool ready=i==0?(mapPhase?snapshot.HostReady:approvedCrew!=null):snapshot.GuestReady;
                    var world=snapshot.Rows.FirstOrDefault(r=>r.Slot==(i==0?1:2));
                    rows[i]=new OpeningRow{Key="@progress/"+i,Slot=-10,Label=NativeMod.Player(i,12),
                        Detail=world==null?"":world.Label,Summary=(!online?"0":ready?"2":"1")+((warp&(1<<i))!=0?"T":"")};
                }
                board=rows;
            }catch(Exception e){refreshProgress+=2;Debug.LogWarning("[Galaxy Setup] progress "+e.Message);}
            return board;
        }
        internal byte[] WithProgress(OpeningSnapshot state,byte[] original){
            if(state.Phase!=OpeningPhase.Map && state.Phase!=OpeningPhase.Crew)return original;
            var rows=Progress();
            if(rows==null || state.Rows.Length+rows.Length>512)return original;
            try{
                state.Rows=state.Rows.Concat(rows).ToArray();
                return OpeningProtocol.Reply(state);
            }catch(Exception){return original;}
        }
    }

    internal static partial class StartMap {
        internal static int WarpMask(){
            return CustomGameSettings.Instance.GetCurrentQualitySetting(Klei.CustomSettings.CustomGameSettingConfigs.Teleporters).id=="Enabled"
                ? (1<<warpOne)|(1<<warpTwo):0;
        }
        internal static bool ReadyRow(OpeningRow r){return r.Summary.StartsWith("2");}
        private static void DrawProgress(Rect area,OpeningRow[] rows){
            float y=area.yMax-49;
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=13,richText=false,wordWrap=false,clipping=TextClipping.Clip};
            int n=rows.Count(ReadyRow);
            style.normal.textColor=Color.white;
            GUI.Label(new Rect(area.x,y,131,23),LocaleGT.T("确认进度")+"  "+n+" / "+rows.Length,style);
            bool warp=rows.Any(r=>r.Summary.EndsWith("T"));
            GUI.Label(new Rect(area.x,y+22,131,22),LocaleGT.T(warp?"传送器已开":"传送器已关"),style);
            float width=(area.width-137)/rows.Length;
            for(int i=0;i<rows.Length;i++){
                var row=rows[i];bool ok=ReadyRow(row),off=row.Summary=="0";
                float x=area.x+133+i*width;
                var old=GUI.color;GUI.color=new Color(.245f,.27f,.36f,1);
                GUI.DrawTexture(new Rect(x,y,width-3,46),Texture2D.whiteTexture);GUI.color=old;
                style.normal.textColor=ok?new Color(.46f,.92f,.77f):off?Color.gray:new Color(1,.79f,.48f);
                GUI.Label(new Rect(x,y,width-3,23),row.Label+"  "+LocaleGT.T(off?"已离线":ok?"已确认":"选择中"),style);
                style.normal.textColor=Color.white;
                GUI.Label(new Rect(x,y+22,width-3,21),(row.Summary.EndsWith("T")?"↔  ":"")+(row.Detail==""?LocaleGT.T("待选星"):row.Detail),style);
            }
        }
    }
}
