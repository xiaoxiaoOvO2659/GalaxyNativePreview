using System;
using System.Linq;
using UnityEngine;
using Klei.CustomSettings;

namespace GalaxyCoop.Native {
    internal sealed partial class OpeningHost {
        private float refreshProgress;
        private OpeningPhase boardPhase;
        private OpeningRow[] board;
        private System.Numerics.BigInteger boardWarp;
        private string approvedCrew;
        private System.Numerics.BigInteger warpAtLaunch;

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
            bool cached=boardPhase==phase && (board==null || board.Length==group.Length+1) && Time.realtimeSinceStartup<refreshProgress;
            if(cached && (phase!=OpeningPhase.Map || board==null))return board;
            try{
                bool mapPhase=phase==OpeningPhase.Map;
                var warp=mapPhase?StartMap.WarpMask():warpAtLaunch;
                // A new map revision must not arrive with the previous pairings.
                if(cached && boardWarp==warp)return board;
                boardPhase=phase;boardWarp=warp;refreshProgress=Time.realtimeSinceStartup+.25f;
                if(!mapPhase && approvedCrew!=null && approvedCrew!=HostCards())approvedCrew=null;
                var rows=new OpeningRow[group.Length+1];
                var firstProgress=Capture();
                for(int i=0;i<rows.Length;i++){
                    var page=Page(Math.Max(0,i-1));
                    bool online=i==0 || page.HasGuest;
                    var snapshot=i<2?firstProgress:page.Capture();
                    bool ready=i==0?(mapPhase?snapshot.HostReady:approvedCrew!=null):snapshot.GuestReady;
                    var world=snapshot.Rows.FirstOrDefault(r=>r.Slot==(i==0?1:2));
                    int pair=StartMap.PreviewGroup(i,StartMap.WarpGroup(rows.Length,warp,i));
                    // Keep the readiness prefix and the old teleporter suffix for
                    // older clients. Only the additional pair carries the B tag.
                    rows[i]=new OpeningRow{Key="@progress/"+i,Slot=-10,Label=NativeMod.Player(i,rows.Length>=4?7:12),
                        Detail=world==null?"":world.Label,Summary=(!online?"0":ready?"2":"1")+(pair==1?"T":pair>1?((char)(64+pair))+"T":"")};
                }
                board=rows;
            }catch(Exception e){board=null;boardPhase=phase;refreshProgress=Time.realtimeSinceStartup+2;Debug.LogWarning("[Galaxy Setup] progress "+e.Message);}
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
        internal static System.Numerics.BigInteger WarpMask(){
            NormalizeWarp(NativeMod.RoomSize);
            return CustomGameSettings.Instance.GetCurrentQualitySetting(Klei.CustomSettings.CustomGameSettingConfigs.Teleporters).id=="Enabled"
                ? (System.Numerics.BigInteger.One<<warpOne)|(System.Numerics.BigInteger.One<<warpTwo):0;
        }
        internal static bool ReadyRow(OpeningRow r){return r.Summary.StartsWith("2");}
        private static int ProgressPair(OpeningRow row){
            if(row.Summary.Length==3 && row.Summary[2]=='T')return row.Summary[1]-64;
            return row.Summary.EndsWith("T",StringComparison.Ordinal)?1:0;
        }
        private static void PanelFill(Rect area,Color color){
            var old=GUI.color;GUI.color=color;
            GUI.DrawTexture(area,Texture2D.whiteTexture);GUI.color=old;
        }
        private static Vector2 progressScroll,pairScroll374;
        private static bool pairs374;
        private static void Fit374(Rect r,string text,GUIStyle style){
            var content=new GUIContent(text);
            if(style.CalcSize(content).x>r.width){
                int n=text.Length;
                while(n>0 && style.CalcSize(new GUIContent(text.Substring(0,n)+"…")).x>r.width)n--;
                if(n>0 && char.IsHighSurrogate(text[n-1]))n--;
                content=new GUIContent(text.Substring(0,n)+"…",text);
            }
            GUI.Label(r,content,style);
        }
        private static void PairBoard374(Rect r,OpeningRow[] rows,GUIStyle style){
            var list=rows.GroupBy(ProgressPair).OrderBy(g=>g.Key==0?int.MaxValue:g.Key).ToArray();
            float w=r.width-(list.Length>5?18:0);
            pairScroll374=GUI.BeginScrollView(r,pairScroll374,new Rect(0,0,w,list.Length*45));
            float y=0;
            foreach(var group in list){
                var mates=group.ToArray();
                var tint=group.Key==0?Color.gray:(Color)SteamLobby.SeatColor(group.Key-1);
                PanelFill(new Rect(0,y,w,42),new Color(.235f,.26f,.345f));
                PanelFill(new Rect(0,y,3,42),tint);
                style.normal.textColor=tint;style.fontSize=12;style.alignment=TextAnchor.MiddleCenter;
                Fit374(new Rect(4,y,w-8,19),group.Key==0?LocaleGT.T("未配对"):"#"+group.Key,style);
                style.normal.textColor=Color.white;style.fontSize=13;
                if(mates.Length==2){
                    Fit374(new Rect(4,y+18,w/2-15,22),mates[0].Label,style);
                    Fit374(new Rect(w/2-11,y+18,22,22),"↔",style);
                    Fit374(new Rect(w/2+11,y+18,w/2-15,22),mates[1].Label,style);
                }else Fit374(new Rect(4,y+18,w-8,22),mates[0].Label,style);
                y+=45;
            }
            GUI.EndScrollView();
        }
        private static void DrawProgress(Rect area,OpeningRow[] rows){
            var style=new GUIStyle(GUI.skin.label){fontSize=13,richText=false,wordWrap=false,
                clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0),alignment=TextAnchor.MiddleLeft};
            int count=rows.Count(ReadyRow);
            float x=area.x,w=area.width,y=area.y;
            style.normal.textColor=Color.white;
            bool canPair=rows.Length>4 && rows.Any(a=>ProgressPair(a)>0);
            if(canPair){
                if(GUI.Button(new Rect(x,y,w/2-1,24),LocaleGT.T("进度")+" "+count+"/"+rows.Length))pairs374=false;
                if(GUI.Button(new Rect(x+w/2+1,y,w/2-1,24),LocaleGT.T("配对")+" ×"+(rows.Length/2)))pairs374=true;
                PanelFill(new Rect(x+(pairs374?w/2+1:0),y+22,w/2-1,2),new Color(.97f,.76f,.86f));
                if(pairs374){PairBoard374(new Rect(x,y+26,w,232),rows,style);return;}
            }else GUI.Label(new Rect(x+3,y,w-3,25),LocaleGT.T("确认进度")+"   "+count+" / "+rows.Length,style);
            y+=26;
            if(rows.Length>4){
                progressScroll=GUI.BeginScrollView(new Rect(x,y,w,232),progressScroll,new Rect(0,0,w-18,58*rows.Length));
                x=y=0;w-=18;
            }
            foreach(var row in rows){
                bool off=row.Summary.StartsWith("0",StringComparison.Ordinal);
                int pair=ProgressPair(row);
                var partner=pair==0?null:rows.FirstOrDefault(other=>other!=row && ProgressPair(other)==pair);
                Color accent=SteamLobby.SeatColor(pair-1);
                PanelFill(new Rect(x,y,w,54),new Color(.235f,.26f,.345f));
                PanelFill(new Rect(x,y,3,54),accent);
                style.fontSize=13;style.fontStyle=FontStyle.Bold;style.normal.textColor=Color.white;
                Fit374(new Rect(x+10,y+1,w-100,18),row.Label,style);
                style.fontStyle=FontStyle.Normal;style.alignment=TextAnchor.MiddleRight;style.fontSize=12;
                style.normal.textColor=off?Color.gray:ReadyRow(row)?new Color(.46f,.92f,.77f):new Color(1,.79f,.48f);
                GUI.Label(new Rect(x+w-90,y+1,82,18),LocaleGT.T(off?"已离线":ReadyRow(row)?"已确认":"选择中"),style);
                style.alignment=TextAnchor.MiddleLeft;style.normal.textColor=new Color(.9f,.91f,.95f);
                Fit374(new Rect(x+10,y+(partner==null?24:18),w-15,18),row.Detail==""?LocaleGT.T("待选星"):row.Detail,style);
                if(partner!=null){
                    style.normal.textColor=accent;
                    Fit374(new Rect(x+10,y+35,w-15,18),(rows.Length>=4?WarpPairName(pair):LocaleGT.T("搭档"))+"  ↔  "+partner.Label,style);
                }
                y+=58;
            }
            if(rows.Length>4)GUI.EndScrollView();
        }
    }
}
