#if BUNKOON_STEAM_QA
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using static Coast.BunkoonSteam;

namespace Coast
{
    public sealed partial class CoastGame
    {
        IEnumerator CheckStoryLevelRetry()
        {
            var legacy=JsonUtility.FromJson<SteamProgress>("{\"version\":2,\"storyCleared\":2}");
            legacy.Validate();
            RequireGoal(legacy.storyClearTicks.Length==StoryBook.Total*StrategyMatch.MaxDifficulty&&
                legacy.storyClearTicks.All(t=>t==0),"legacy clear without time");
            RequireGoal(legacy.SuggestedStoryLevel(1)==2&&legacy.SuggestedStoryLevel(2)==2&&
                legacy.SuggestedStoryLevel(3)==1,"legacy story difficulty");
            legacy.RecordStoryClear(StoryBook.Total,9);
            RequireGoal(legacy.SuggestedStoryLevel(StoryBook.Total)==10,"last chapter difficulty");
            string dir=Path.Combine(captures,"story-retry-"+Guid.NewGuid().ToString("N"));
            Fixture(dir,900,0);
            void Finish(bool win,bool canRetry)
            {
                int previous=Progress.BestStoryLevel(chapter);
                if(win)PrepareGoal(strategy);
                else foreach(var site in strategy.Bases)if(site.team==1)site.team=2;
                ToggleOrders();
                AdvanceStrategy(.12f);
                RequireGoal(strategy.Finished&&strategy.Won==win&&CanChangeCampaignLevel==canRetry,
                    "story retry options "+chapter+" / "+strategy.CampaignLevel);
                RequireGoal(newRecord==(win&&strategy.CampaignLevel>previous)&&
                    resultBestLevel==(win?Progress.BestStoryLevel(chapter):0),"story victory record");
            }
            void Retry(int level)
            {
                int number=chapter;
                var previous=strategy;
                Tap(CampaignLevelRetryKey.center);
                RequireGoal(strategy!=previous&&chapter==number&&strategy.mission==previous.mission&&
                    strategy.Story!=null&&strategy.Story.Task==previous.Story.Task&&strategy.Story!=previous.Story&&
                    strategy.CampaignLevel==level&&strategy.Ticks==0&&ordersOnly&&!briefing&&!strategy.Finished&&
                    HasBattle(number)&&Progress.storyActiveMission==number,"direct story retry "+level);
            }
            OpenChapter(1);
            RequireGoal(briefing&&campaignLevel==1,"first story chapter starts at one");
            AcceptMission();
            for(int i=0;i<704;i++)strategy.Tick();
            Finish(true,true);
            RequireGoal(newTimeRecord&&clearTicks[0]==705,"first story time");
            yield return Capture("story-retry-win");
            Retry(2);
            for(int i=0;i<230;i++)strategy.Tick();
            LeaveStrategy();
            Fixture(dir,900,0);
            ScanChapters();
            OpenChapter(1);
            RequireGoal(!briefing&&chapter==1&&strategy.CampaignLevel==2&&CanPlay(2)&&strategy.Ticks==230&&
                Progress.storyClearTicks[0]==705,"resume after story retry");
            RequireGoal(BattleBestTicks==0&&BattleElapsedTicks==230&&!PastBestTime,"no time for resumed difficulty");
            Finish(false,true);
            yield return Capture("story-retry-loss");
            Retry(1);
            Finish(false,false);
            RequireGoal(Progress.storyCleared==1&&CanPlay(2),"story unlock after loss");
            LeaveStrategy();
            Fixture(dir,900,0);
            OpenStories(false);
            yield return Capture("story-levels");
            Tap(ChapterKey(0).center);
            RequireGoal(briefing&&chapter==1&&campaignLevel==2&&clearTicks[0]==705&&clearTicks[1]==0,
                "story selection after reload");
            yield return Capture("story-recommended");
            Tap(BriefTimeKey(1).center);
            RequireGoal(campaignLevel==1&&briefing,"select story time");
            yield return null;yield return null;
            Tap(BriefTimeKey(2).center);
            yield return null;yield return null;
            Tap(AcceptKey.center);
            RequireGoal(strategy.CampaignLevel==2,"suggested level applied");
            for(int i=0;i<638;i++)strategy.Tick();
            Finish(true,true);
            RequireGoal(clearTicks[0]==705&&clearTicks[1]==639,"story times per difficulty");
            yield return Capture("story-record-up");
            BriefStory(1);
            RequireGoal(campaignLevel==3,"level two clear recommends three");
            campaignLevel=1;
            AcceptMission();
            for(int i=0;i<541;i++)strategy.Tick();
            LeaveStrategy();
            Array.Clear(clearTicks,0,clearTicks.Length);
            OpenChapter(1);
            RequireGoal(!briefing&&BattleElapsedTicks==541&&BattleBestTicks==705&&!PastBestTime,
                "resumed chapter clock uses the saved difficulty");
            ToggleOrders();
            yield return Capture("story-clock");
            RequireGoal(lastCountdownSecond==9,"resumed countdown with 8.2s left");
            Debug.Log("COAST_STORY_COUNTDOWN_PASS");
            ToggleOrders();
            Debug.Log("COAST_STORY_CLOCK_PASS");
            Finish(true,true);
            RequireGoal(!newRecord&&newTimeRecord&&previousClearTicks==705&&clearTicks[0]==542,"faster replay");
            RequireGoal(ClearTimeComparison(strategy.Won,BattleElapsedTicks,previousClearTicks)=="신기록!  8.15초 빠름",
                "story time difference after reload");
            Debug.Log("COAST_STORY_GAP_PASS");
            yield return Capture("story-time-improved");
            RepeatMission();
            RequireGoal(campaignLevel==1&&Progress.BestStoryLevel(1)==2,"retry keeps current level and best clear");
            BriefStory(2);
            RequireGoal(campaignLevel==1&&clearTicks.All(t=>t==0),"new chapter independent of cleared chapter");
            campaignLevel=StrategyMatch.MaxDifficulty;
            AcceptMission();
            Finish(true,false);
            yield return null;yield return null;
            Tap(StrategyResumeKey.center);
            RequireGoal(briefing&&chapter==3&&Progress.storyCleared==2&&campaignLevel==1,"advance after max level");
            Fixture(dir,900,0);
            RequireGoal(Progress.storyClearTicks[0]==542&&Progress.storyClearTicks[1]==639&&
                Progress.storyClearTicks[StrategyMatch.MaxDifficulty]==0&&
                Progress.storyClearTicks[2*StrategyMatch.MaxDifficulty-1]==1,"saved chapter time records");
            Debug.Log("COAST_STORY_TIME_PASS");
            RequireGoal(Progress.SuggestedStoryLevel(1)==3&&Progress.SuggestedStoryLevel(2)==10&&
                Progress.SuggestedStoryLevel(3)==1,"independent story records after reload");
            Debug.Log("COAST_STORY_LEVELS_PASS");
            campaignLevel=4;
            AcceptMission();
            Finish(false,true);
            yield return null;yield return null;
            Retry(3);
            RequireGoal(strategy.Story.Rescuing&&!CanPlay(5),"rescue objective and trial access");
            Debug.Log("COAST_STORY_RETRY_PASS");
            LeaveStrategy();
            OpenStories(false);
            yield return Capture("story-selection-records");
            Tap(StoryNextPage.center);
            RequireGoal(storyPage==1,"story records next page");
            yield return null;yield return null;
            Tap(StoryPrevPage.center);
            yield return null;yield return null;
            Tap(ChapterKey(4).center);
            RequireGoal(front==Front.Chapters&&storyPage==0,"locked chapter with records");
            Tap(ChapterKey(1).center);
            RequireGoal(briefing&&chapter==2&&campaignLevel==10&&clearTicks[0]==0&&clearTicks[9]==1,
                "open a different chapter's records");
            Debug.Log("COAST_STORY_SELECTION_PASS");
        }

        IEnumerator CheckSteam()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-storyRetryTest")>=0)
            {
                yield return CheckStoryLevelRetry();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-dlcTest")>=0)
            {
                yield return CheckDlc();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-languageTest")>=0)
            {
                yield return CheckLanguages();
                yield break;
            }
            void Check(bool ok,string detail){if(!ok)throw new Exception("Steam test "+detail);}
            string dir=Path.Combine(captures,"test-"+Guid.NewGuid().ToString("N"));
            string old=Path.Combine(dir,"steam-v1","11");
            Directory.CreateDirectory(old);
            const string json="{\"version\":1,\"storyCleared\":2,\"storyActiveMission\":3,\"skin\":1,\"ironCitadel\":true}";
            File.WriteAllText(Path.Combine(old,"content.json"),json);
            openedAt-=3;
            yield return Capture("steam-title");
            Tap(StoreKey.center);
            yield return Capture("steam-offline");
            Check(front==Front.Store&&!Owns(Pack.Story),"offline");
            Fixture(dir,900,0);
            Stop();
            Tap(PackKey(2).center);
            yield return Capture("story-free");
            Check(front==Front.Chapters&&CanPlay(1)&&!CanPlay(2)&&!CanPlay(5),"free list");
            Tap(ChapterKey(0).center);
            Check(chapter==1&&briefing&&Army==0&&Post(true)==0&&!Toggle(Pack.Vanguard),"offline trial");
            AcceptMission();
            LeaveStrategy();
            Fixture(dir,900,0);
            OpenStories(false);
            OpenChapter(1);
            Check(chapter==1&&!briefing,"free resume");
            for(int i=1;i<=StoryBook.Free;i++)
            {
                if(i>1){OpenChapter(i);AcceptMission();}
                Check(chapter==i,"free mission "+i);
                PrepareGoal(strategy);
                ToggleOrders();
                AdvanceStrategy(.12f);
                Check(strategy.Won&&Progress.storyCleared==i,"free win "+i);
                LeaveStrategy();
            }
            Fixture(dir,900,0);
            Check(Progress.storyCleared==4&&CanPlay(4)&&!CanPlay(5),"trial limit");
            OpenChapter(5);
            Check(!InStory,"trial bypass");
            yield return Capture("story-free-complete");
            Fixture(dir,900,4);
            Check(CanPlay(5)&&!CanPlay(6),"DLC access");
            OpenChapter(5);AcceptMission();LeaveStrategy();
            Fixture(dir,900,0);
            OpenChapter(5);
            Check(!InStory&&CanPlay(4),"revoked save");
            Fixture(dir,900,4);
            OpenChapter(5);
            Check(chapter==5&&!briefing,"restored DLC save");
            LeaveStrategy();
            OpenFront(Front.Store);
            Debug.Log("BUNKOON_FREE_FOUR_PASS");
            string[] languages={"koreana","english","japanese","schinese","tchinese","spanish","french","german","brazilian","italian","russian","indonesian"};
            foreach(var language in languages)
            {
                Fixture(dir,11,31,language);
                var titles=new System.Collections.Generic.HashSet<string>();
                for(int n=1;n<=StoryBook.Total;n++)
                {
                    string body=Text("story_body_"+n),title=StoryBook.Title(n);
                    string key=GoalKey(missions[n-1]);
                    Check(Text("goal_"+key)!="goal_"+key,"goal label "+language);
                    if(key=="convoy")key="escort";
                    if(key!="conquest")Check(!string.Format(Text("goal_do_"+key),90).StartsWith("goal_"),"goal order "+language);
                    Check(body.Length>4&&!body.StartsWith("story_body_")&&titles.Add(title)&&!title.Contains("phase_")&&!title.Contains("sector_"),language+" story "+n);
                }
                Check(language=="koreana"||Control("전투 시작")!="전투 시작","controls "+language);
            }
            Fixture(dir,11,31);
            Check(Progress.storyCleared==2&&Progress.storyActiveMission==3&&Army==1&&Post(true)==3,"v1");
            yield return Capture("steam-store");
            Tap(PackKey(1).center);
            yield return null;
            Tap(PackKey(4).center);
            Check(Army==2&&Post(true)==3&&Post(false)==4,"equip");
            Fixture(dir,12,31,"english");
            Check(Army==0&&Progress.storyCleared==0&&Post(true)==0,"account");
            yield return Capture("steam-english");
            Fixture(dir,11,31);
            Check(Army==2&&Post(false)==4&&File.ReadAllText(Path.Combine(old,"content.json"))==json,"reload");
            var maps=new System.Collections.Generic.HashSet<string>();
            for(int n=1;n<=StoryBook.Total;n++)
            {
                var clip=Resources.Load<AudioClip>("Audio/Radio/"+StoryBook.Voice(n));
                Check(clip&&clip.length>1&&clip.frequency==32000,"voice "+n);
                Resources.UnloadAsset(clip);
                CheckStoryGoal(n);
                var original=NewChapter(n);
                Check(maps.Add(original.Operation.coast),"duplicate coast "+n);
                Check(original.Operation.coast.Length==22&&original.Bases.TrueForAll(b=>!b.tile.sea),"terrain "+n);
                original.SetCampaignLevel(10);
                original.QueueProduction(original.Bases[0],Kind.Infantry,1);
                original.Order(original.Units[0],original.Bases[2].tile,null);
                for(int i=0;i<(n<=12?Battle.Hz*12:15);i++)original.Tick();
                var bytes=original.SaveBattle(n);
                var restored=NewChapter(n);
                restored.RestoreBattle(bytes,n);
                Check(restored.SaveBattle(n).SequenceEqual(bytes),"restore "+n);
                for(int i=0;i<(n<=12?Battle.Hz*5:5);i++){original.Tick();restored.Tick();}
                Check(restored.SaveBattle(n).SequenceEqual(original.SaveBattle(n)),"continue "+n);
                if(n%25==0){Debug.Log("STORY_TEST "+n);yield return null;}
            }
            CheckGoalFailures();
            Debug.Log("BUNKOON_STORY_GOALS_PASS");
            Debug.Log("BUNKOON_300_CHECKPOINTS_OK");
            yield return null;
            Tap(PackKey(2).center);
            yield return Capture("steam-chapters");
            Check(front==Front.Chapters,"list");
            Tap(ChapterKey(3).center);
            Check(!InStory,"locked");
            Tap(ChapterKey(2).center);
            yield return Capture("steam-brief");
            Check(chapter==3&&briefing,"brief");
            Tap(AcceptKey.center);
            Check(!briefing&&ordersOnly,"accept");
            ToggleOrders();
            for(int i=0;i<48;i++)AdvanceStrategy(.1f);
            yield return Capture("steam-battle");
            SaveStoryBattle();
            int ticks=strategy.Ticks;
            Check(ticks>0,"time");
            LeaveStrategy();
            Check(HasBattle(3),"saved");
            File.WriteAllBytes(Path.Combine(DirectoryPath,BattleFile(3)),new byte[]{0});
            OpenCampaign();
            Check(!InStory&&strategy.mission==0,"free");
            LeaveStrategy();
            OpenFront(Front.Chapters);
            OpenChapter(3);
            Check(!briefing&&strategy.Ticks==ticks&&chapter==3,"resume");
            PrepareGoal(strategy);
            ToggleOrders();
            AdvanceStrategy(.12f);
            Check(strategy.Won&&Progress.storyCleared==3&&CanPlay(4)&&!HasBattle(3)&&clearedMissions==0,"win");
            yield return Capture("steam-win");
            Tap(StrategyResumeKey.center);
            Check(briefing&&chapter==4,"advance");
            LeaveStrategy();
            Fixture(dir,11,0);
            Check(Army==0&&Post(true)==0&&CanPlay(1)&&!CanPlay(5),"revoked");
            Fixture(dir,901,4);
            Progress.storyCleared=299;Save();
            Fixture(dir,901,4);
            OpenStories(false);
            Check(storyPage==24&&CanPlay(300)&&!CanPlay(301),"last page");
            yield return Capture("story-last-page");
            Tap(StoryPrevPage.center);
            yield return new WaitForEndOfFrame();
            yield return null;
            yield return new WaitForEndOfFrame();
            Check(storyPage==23,"previous page");
            Tap(StoryNextPage.center);
            yield return Capture("story-next-page");
            Check(storyPage==24,"next page");
            sound.RadioMuted=false;
            Tap(ChapterKey(11).center);
            Check(chapter==300&&briefing,"last mission");
            sound.UpdateMix(.6f,0);
            yield return Capture("story-last-brief");
            AcceptMission();
            LeaveStrategy();OpenChapter(300);
            Check(!briefing&&chapter==300,"last resume");
            PrepareGoal(strategy);
            ToggleOrders();
            AdvanceStrategy(.12f);
            Check(Progress.storyCleared==300&&!CanPlay(301),"last win");
            yield return Capture("story-complete");
            Fixture(dir,901,4);
            Check(Progress.storyCleared==300,"last reload");
            foreach(int n in new[]{3,5,6,8})
            {
                BriefStory(n);
                yield return Capture("goal-brief-"+n);
                AcceptMission();
                yield return Capture("goal-field-"+n);
                if(n==3)
                {
                    var rescuer=strategy.Units.First(strategy.Story.CanBoard);
                    rescuer.tile=strategy.Story.target;
                    strategy.Tick();
                    yield return Capture("goal-return");
                }
                LeaveStrategy();
            }
            Debug.Log("BUNKOON_STORY_END_PASS");
        }
    }
}
#endif
