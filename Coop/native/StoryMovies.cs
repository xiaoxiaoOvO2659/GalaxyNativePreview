using System;
using System.Collections;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        // Public events already have a durable source. Only the two personal
        // endings need an additional notification. A choice is never sent.
        private const int StayMovie=1,ArtifactMovie=2,TearMovie=4,GeoMovie=8,MinnowMovie=16,ImpactMovie=32;
        private static int PendingMovie(SubscribedPlanet m)
        {
            if(m==null || !m.Crewless)return 0;
            int films=m.FilmSent|m.FilmReceived;
            if(m.TearVictory)films|=TearMovie;
            if(m.ImpactComplete && m.ImpactResult==ImpactDestroyed)films|=ImpactMovie;
            if(m.PublicStories!=null)foreach(int flags in m.PublicStories.Values){
                if((flags&GeoReward)!=0)films|=GeoMovie;
                if((flags&Recruited)!=0)films|=MinnowMovie;
            }
            films&=~m.FilmHandled;
            return films&-films;
        }
        private static Database.ColonyAchievement MovieAchievement(int film)
        {
            var a=Db.Get().ColonyAchievements;
            switch(film){
                case StayMovie:return a.Thriving;
                case ArtifactMovie:return a.CollectedArtifacts;
                case TearMovie:return a.ReachedDistantPlanet;
                case GeoMovie:return a.ActivateGeothermalPlant;
                case MinnowMovie:return a.MinnowRecruited;
                case ImpactMovie:return a.AsteroidDestroyed;
                default:throw new InvalidDataException("未知剧情");
            }
        }
        private static bool OfferEnding(string id)
        {
            if(!SplitFlight())return true;
            var a=Db.Get().ColonyAchievements;
            if(id==a.ReachedDistantPlanet.Id || (a.MinnowRecruited!=null && id==a.MinnowRecruited.Id))return false;
            int bit=id==a.Thriving.Id?StayMovie:id==a.CollectedArtifacts.Id?ArtifactMovie:0;
            if(bit==0)return true; // geo and impact sequences perform real world work
            SkyMarker().FilmLocal|=bit;
            return false;
        }
        private sealed partial class PairRoom
        {
            private void PublishMovies(){
                int pending=replica.FilmLocal&~replica.FilmSent;
                if((pending&~3)!=0)throw new InvalidDataException("未知本地剧情");
                for(int bit=1;bit<=2;bit*=2)if((pending&bit)!=0){
                    QueueSky(Guid.NewGuid(),LocalWorld,bit==StayMovie?"@film/stay":"@film/artifact");
                    replica.FilmSent|=bit;
                }
            }
            private void ReceiveMovie(int world,string item){
                int bit=item=="@film/stay"?StayMovie:item=="@film/artifact"?ArtifactMovie:0;
                if(bit==0 || world!=replica.Planet)throw new InvalidDataException("未知剧情或发布端不匹配");
                replica.FilmReceived|=bit;
            }
        }

        // Let mandatory native rewards and SequenceCompleted run once. The
        // final video is optional; release the caller after it registers OnStop.
        [HarmonyPatch(typeof(VideoScreen),"PlayShortWithVictoryLoop")]
        private static class HoldStoryMovie
        {
            private static bool Prefix(VideoScreen __instance,string __2)
            {
                if(!SplitFlight())return true;
                var db=Db.Get().ColonyAchievements;
                if((db.ActivateGeothermalPlant==null || __2!=db.ActivateGeothermalPlant.Id) &&
                    (db.AsteroidDestroyed==null || __2!=db.AsteroidDestroyed.Id))return true;
                Game.Instance.StartCoroutine(ReleaseMovie(__instance));
                return false;
            }
        }
        private static IEnumerator ReleaseMovie(VideoScreen screen){
            yield return null;
            if(screen!=null)screen.Stop();
        }

        private static VideoScreen playing;
        private static int filmChoice;
        private static SubscribedPlanet choiceSave;
        private static string filmError;
        private static bool MovieReady(SubscribedPlanet mark){
            return mark!=null && mark.Crewless && mark.StoryPlaying==0 && !mark.ImpactPlaying &&
                committing==null && playing==null && GameReady(Game.Instance) && RootMenu.Instance!=null &&
                RootMenu.Instance.canTogglePauseScreen && (VideoScreen.Instance==null || !VideoScreen.Instance.isActiveAndEnabled);
        }
        private static void ChooseMovie(SubscribedPlanet mark,int bit,bool watch){
            if(bit==0 || PendingMovie(mark)!=bit || !MovieReady(mark))return;
            filmChoice=watch?bit:-bit;
            choiceSave=mark;
        }
        internal static void TickMovie(){
            if(filmChoice==0)return;
            int bit=Math.Abs(filmChoice);
            bool watch=filmChoice>0;
            var mark=choiceSave;
            choiceSave=null;filmChoice=0;filmError=null;
            if(mark!=SkyMarker() || PendingMovie(mark)!=bit || !MovieReady(mark))return;
            if(!watch){mark.FilmHandled|=bit;return;}
            try{
                var a=MovieAchievement(bit);
                var clip=Assets.GetVideo(bit==MinnowMovie?a.loopVideoName:a.shortVideoName);
                if(clip==null)throw new InvalidDataException("找不到过场影片");
                var video=GameScreenManager.Instance.StartScreen(ScreenPrefabs.Instance.VideoScreen.gameObject).GetComponent<VideoScreen>();
                playing=video;
                video.OnStop+=delegate{if(playing==video)playing=null;};
                video.PlayVideo(clip,false,showProceedButton:true,syncAudio:bit!=MinnowMovie);
                mark.FilmHandled|=bit;
                Debug.Log("[Galaxy Story] watching "+a.Id);
            }catch(Exception e){
                filmError="播放失败，可重试或跳过";
                Debug.LogWarning("[Galaxy Story] "+e);
                var old=playing;playing=null;if(old!=null)old.Stop();
            }
        }
        internal static void DrawMovie(){
            if(!GameReady(Game.Instance))return;
            var mark=SkyMarker();
            int bit=PendingMovie(mark);
            if(bit==0 || !MovieReady(mark))return;
            var rect=new Rect((Screen.width-460)*0.5f,56,460,55);
            GUI.Box(rect,"");
            GUI.Label(new Rect(rect.x+13,rect.y+14,260,27),LocaleGT.T(filmError??("特别剧情  ·  "+MovieAchievement(bit).Name)));
            if(GUI.Button(new Rect(rect.x+276,rect.y+11,80,32),LocaleGT.T("观看")))ChooseMovie(mark,bit,true);
            if(GUI.Button(new Rect(rect.x+365,rect.y+11,82,32),LocaleGT.T("跳过")))ChooseMovie(mark,bit,false);
        }
    }
}
