using System;
using System.IO;
using UnityEngine;
using static Coast.BunkoonSteam;
using static Coast.StoryTask;

namespace Coast
{
    public sealed partial class CoastGame
    {
        int chapter,nextStorySave;
        bool InStory=>chapter>0;
        // Use the campaign's terrain generator, with chapter-specific coastlines and forces.
        static readonly (int map,string port,string post,string shore,Kind ally,Kind foe,string orders)[] fronts={
            (0,"피난항","민간 선착장","3222234533223344433223",Kind.Infantry,Kind.Infantry,"피난항 앞바다에 호위함을 배치하고 선착장을 지켜라."),
            (2,"교량 동항","서안 검문소","2233443222345566543322",Kind.Tank,Kind.AA,"서안 검문소를 확보하고 다리를 건너 동부 사령부를 제압하라."),
            (3,"통신항","중계소","3222333454332223345433",Kind.Heli,Kind.Tank,"중계소 방면을 헬기로 정찰하고 보병을 진입시켜라."),
            (5,"물자항","보급 창고","2222343222345432233222",Kind.Repair,Kind.Artillery,"보급 창고로 전차를 보내고 정비차량을 뒤따르게 하라."),
            (7,"적철항","방어 진지","2223445432233456543222",Kind.Artillery,Kind.Hybrid,"방어 진지를 확보하고 자주포로 적 복합포의 접근을 막아라."),
            (9,"해협 관문","등대","3223345654432345674322",Kind.Frigate,Kind.Frigate,"함대를 모아 등대 북쪽의 해협을 돌파하라."),
            (10,"초계항","감시소","3334455332233454333323",Kind.Fighter,Kind.AA,"정찰기를 엄호하고 지상 부대로 대공 진지를 제거하라."),
            (12,"산맥 동항","고개 초소","3322333456785433233333",Kind.Hybrid,Kind.Artillery,"고개 초소에 집결한 뒤 적 자주포를 우회 공격하라."),
            (14,"외곽항","외곽 검문소","4433345654332345654433",Kind.Medic,Kind.Hybrid,"의무병과 함께 검문소를 확보하고 동쪽 방어선을 돌파하라."),
            (16,"항공 기지","방공 초소","3344554333456654333344",Kind.AA,Kind.Fighter,"대공차량을 분산 배치해 보병의 진격을 엄호하라."),
            (18,"수도항","구조 신호소","4433334654332346787433",Kind.Destroyer,Kind.Rocket,"구조 신호소를 탈환하고 적 다연장을 먼저 제거하라."),
            (19,"새벽항","전진 본부","3345676543343456654433",Kind.Rocket,Kind.Hybrid,"전진 본부를 확보한 뒤 연합 지휘소까지 모두 점령하라.")
        };
        // One row per theatre, in briefing order. The same terrain may serve different missions.
        static readonly StoryTask[] missions={
            Headquarters,Both,Rescue,Both,Defend,Convoy,GuardPort,Escort,Both,Port,Rescue,Conquest, // 1 Capital
            Recon,Search,Lifeboat,Escort,Defend,Recon,Recon,Rescue,Port,Search,GuardPort,Headquarters, // 13 Aster
            Recon,Search,Rescue,Hold,Defend,Search,Recon,Convoy,Port,Lifeboat,GuardPort,Port, // 25 Sable
            Search,Recon,Escort,Hold,Defend,Search,Recon,Rescue,Both,Lifeboat,Hold,Headquarters, // 37 Kestrel
            Recon,Search,Rescue,Escort,Defend,Recon,GuardPort,Escort,Port,Convoy,Hold,Port, // 49 Orion
            Recon,Search,Escort,Hold,Defend,Search,Recon,Rescue,Both,Search,Defend,Headquarters, // 61 Atlas
            Search,Recon,Escort,Hold,Defend,Search,Recon,Rescue,Both,Hold,Defend,Conquest, // 73 Ember
            Recon,Search,Escort,Escort,Defend,Hold,Recon,Escort,Both,Search,Hold,Conquest, // 85 Solstice
            Recon,Search,Convoy,Hold,GuardPort,Search,Recon,Lifeboat,Port,Lifeboat,GuardPort,Port, // 97 Cinder
            Recon,Search,Escort,Hold,Defend,Rescue,Recon,Rescue,Port,Convoy,GuardPort,Conquest, // 109 Vega
            Recon,Lifeboat,Convoy,GuardPort,Defend,Convoy,Recon,GuardPort,Port,Search,GuardPort,Port, // 121 Polaris
            Search,Recon,Escort,Hold,Defend,Search,Recon,Rescue,Both,Rescue,Hold,Headquarters, // 133 Borealis
            Recon,Search,Convoy,Hold,GuardPort,Escort,Recon,GuardPort,Port,Convoy,GuardPort,Port, // 145 Halcyon
            Recon,Search,Escort,Hold,Defend,Search,Recon,Rescue,Both,Recon,Hold,Headquarters, // 157 Mirage
            Recon,Search,Convoy,Hold,GuardPort,Recon,Recon,Lifeboat,Port,Convoy,GuardPort,Port, // 169 Corsair
            Search,Recon,Escort,Hold,Defend,Search,Recon,Rescue,Both,Search,GuardPort,Headquarters, // 181 Lantern
            Recon,Search,Convoy,Hold,Defend,Search,Recon,Rescue,Port,Lifeboat,GuardPort,Headquarters, // 193 Pelican
            Recon,Search,Convoy,Escort,GuardPort,Hold,Recon,Rescue,Port,Convoy,GuardPort,Port, // 205 Meridian
            Search,Recon,Escort,Hold,Defend,Search,Recon,Rescue,Both,Search,Defend,Headquarters, // 217 Echo
            Recon,Search,Escort,Escort,Defend,Search,Recon,Rescue,Both,Hold,Defend,Headquarters, // 229 Argent
            Recon,Search,Escort,Hold,Defend,Search,Recon,Rescue,Both,Recon,Hold,Conquest, // 241 Sierra
            Recon,Search,Convoy,Escort,GuardPort,Recon,Recon,Rescue,Port,Hold,GuardPort,Port, // 253 Trident
            Recon,Search,Escort,Hold,Defend,Search,Recon,Rescue,Both,Convoy,Defend,Headquarters, // 265 Cobalt
            Search,Recon,Escort,Hold,Defend,GuardPort,Recon,Rescue,Port,Search,Hold,Headquarters, // 277 Aurora
            Recon,Search,Convoy,Escort,GuardPort,Hold,Recon,Lifeboat,Both,Convoy,GuardPort,Headquarters, // 289 Haven
        };
        static StrategyMatch NewChapter(int number)
        {
            var battle=CreateStoryMap(number);
            battle.ConfigureStory(missions[number-1],number);
            return battle;
        }
        static StrategyMatch CreateStoryMap(int number)
        {
            if(number>StoryBook.PerPage)return StoryBook.Create(number,fronts[(number-1)%StoryBook.PerPage].post);
            var f=fronts[number-1];
            var map=TheaterOperation.All[f.map];
            var op=new TheaterOperation(Text("story_title_"+number),f.port,f.post,f.shore,map.north,map.south,
                f.ally,f.foe,Text("story_body_"+number),f.orders);
            return new StrategyMatch(true,f.map,op);
        }
#if UNITY_EDITOR
        static bool PreviewAllStages { get; set; }
#else
        static bool PreviewAllStages=>false;
#endif
        static bool FullStoryAccess=>PreviewAllStages||Owns(Pack.Story);
        static bool CanPlay(int n)=>PreviewAllStages
            ? n>=1&&n<=StoryBook.Total
            : StoryBook.Entitled(n)&&n<=Progress.storyCleared+1;
        static string BattleFile(int n)=>"mission-"+n.ToString("00")+".bin";
        readonly bool[] savedChapters=new bool[StoryBook.Total+1];
        bool HasBattle(int n)=>savedChapters[n];
        void ScanChapters()
        {
            int focus=Progress.storyActiveMission;
            if(!CanPlay(focus))focus=Math.Min(Progress.storyCleared+1,FullStoryAccess?StoryBook.Total:StoryBook.Free);
            storyPage=(focus-1)/StoryBook.PerPage;
            ReadStoryPage();
        }
        int storyPage;
        void ChangeStoryPage(int delta)
        {
            CancelGesture();
            storyPage=Math.Clamp(storyPage+delta,0,StoryBook.Pages-1);
            ReadStoryPage();
        }
        void ReadStoryPage()
        {
            int first=storyPage*StoryBook.PerPage+1;
            for(int n=first;n<first+StoryBook.PerPage;n++)
            {
                if(PreviewAllStages||DirectoryPath==null){savedChapters[n]=false;continue;}
                string path=Path.Combine(DirectoryPath,BattleFile(n));
                savedChapters[n]=File.Exists(path)||File.Exists(path+".bak");
            }
        }
        void OpenChapter(int n)
        {
            Refresh();
            if(!CanPlay(n))return;
            if(!HasBattle(n)){BriefStory(n);return;}
            string path=Path.Combine(DirectoryPath,BattleFile(n));
            foreach(var file in new[]{path,path+".bak"})
            {
                if(!File.Exists(file))continue;
                StrategyMatch battle;
                try
                {
                    if(new FileInfo(file).Length>4000000)throw new InvalidDataException();
                    battle=NewChapter(n);
                    battle.RestoreBattle(File.ReadAllBytes(file),n);
                }
                catch(Exception e){Debug.LogWarning("Story restore "+e.GetType().Name);continue;}
                chapter=n;
                briefing=false;
                campaignLevel=battle.CampaignLevel;
                StartStrategy(battle.mission,battle);
                BunkoonSteam.Mark(Milestone.STORY_START);
                nextStorySave=battle.Ticks+15*Battle.Hz;
                OverviewMap();
                view.StrategyCamera(ui,CampaignArea);
                Notice(GameText.T("저장한 전투를 불러왔습니다. 명령을 확인한 뒤 시작하세요."));
                return;
            }
            BriefStory(n);
            Notice(GameText.T("전투 저장을 읽을 수 없어 임무 브리핑을 표시합니다."));
        }
        void StartStoryChapter(int n)
        {
            var battle=NewChapter(n);
            chapter=n;
            briefing=true;
            StartStrategy(battle.mission,battle);
            tutorialEnabled=false;
        }
        void BriefStory(int n)
        {
            if(!CanPlay(n))return;
            campaignLevel=Progress.SuggestedStoryLevel(n);
            StartStoryChapter(n);
            sound.Brief();
            sound.Transmit(StoryBook.Voice(n),StageAudio.Priority.Guide,delay:.45f);
        }
        void SaveProgress()
        {
            if(!Save())Notice(GameText.T("스토리 진행 상황을 저장할 수 없습니다."));
        }
        void SaveStoryBattle()
        {
            if(PreviewAllStages||!InStory||strategy==null||briefing||strategy.Finished||!CanPlay(chapter))return;
            nextStorySave=strategy.Ticks+15*Battle.Hz;
            if(Write(BattleFile(chapter),strategy.SaveBattle(chapter)))savedChapters[chapter]=true;
            else Notice(GameText.T("전투를 저장할 수 없습니다. 저장 공간을 확인해 주세요."));
        }
        void FinishStory()
        {
            if(!CanPlay(chapter))return;
            if(strategy.Won)Progress.RecordStoryClear(chapter,strategy.CampaignLevel);
            Progress.storyActiveMission=0;
            if(!Save()){Notice(GameText.T("진행 상황을 저장하지 못했습니다."));return;}
            string file=Path.Combine(DirectoryPath,BattleFile(chapter));
            try
            {
                File.Delete(file+".bak");
                File.Delete(file);
                savedChapters[chapter]=false;
            }
            catch(IOException e){Debug.LogWarning(e.Message);}
            catch(UnauthorizedAccessException e){Debug.LogWarning(e.Message);}
        }
    }
}
