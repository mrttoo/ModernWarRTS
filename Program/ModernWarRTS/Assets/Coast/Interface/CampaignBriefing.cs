using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        Rect RegionKey(int region)=>R(Left+392+region*230,PanelY+18,218,63);
        Rect MissionCard(int column)=>R(Left+22+column*313,PanelY+785,303,92);
        Rect AcceptKey=>R(Left+1016,PanelY+661,533,71);
        Rect LessonOption=>R(Left+1347,PanelY+131,201,41);
        Rect BriefBack=>R(Left+1371,PanelY+18,203,62);

        Rect CampaignLevelButton(int level)=>R(Left+1015+(level-1)*54,PanelY+557,49,52);
        Rect BriefTimeKey(int level)=>R(Left+229+(level-1)*74,PanelY+686,71,64);

        void BriefRecords(float x,float y)
        {
            int best=InStory?BunkoonSteam.Progress.BestStoryLevel(chapter):bestLevels[strategy.mission];
            ui.Fill(R(x+21,y+679,954,78),Hex(0x081832,.95f));
            ui.Fill(R(x+21,y+679,954,2),Hex(0x467097));
            ui.Label(R(x+29,y+687,190,30),HighestClear(best),18,best>0?Amber:Grey);
            ui.Label(R(x+29,y+717,190,30),GameText.T("난이도별 최단 시간"),18,White);
            for(int i=1;i<=StrategyMatch.MaxDifficulty;i++)
            {
                int level=i;
                TimeLevelButton(BriefTimeKey(level),level,campaignLevel,()=>campaignLevel=level);
            }
        }

        void CampaignOptions(float x,float y)
        {
            ui.Fill(R(x+1018,y+513,526,2),Hex(0x517AAC));
            ui.Label(R(x+1019,y+516,212,37),GameText.T("캠페인 난이도"),22,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+1231,y+516,312,37),GameText.F($"{campaignLevel}단계  ·  {DifficultyName(campaignLevel)}"),21,Amber,TextAnchor.MiddleRight);
            for(int i=1;i<=StrategyMatch.MaxDifficulty;i++)
            {
                int level=i;
                ui.Button(CampaignLevelButton(level),level.ToString(),()=>campaignLevel=level,
                    level==campaignLevel?Skin.Gold:Skin.Card,22);
            }
            int delay=strategy.CampaignDelaySeconds(campaignLevel);
            float interval=StrategyMatch.BotInterval(campaignLevel)/(float)Battle.Hz;
            bool assisted=campaignLevel<StrategyMatch.StandardDifficulty;
            ui.Label(R(x+1016,y+612,533,assisted?22:40),GameText.F($"적 첫 명령까지 {delay}초    ·    지휘 주기 {interval:0.#}초"),18,Aqua);
            if(assisted)
                ui.Label(R(x+1016,y+634,533,22),DifficultySummary(campaignLevel),17,Amber);
        }

        static string DifficultySummary(int level)
        {
            var aid=StrategyMatch.DifficultyAid(level);
            return GameText.F($"아군 수입 +{aid.playerIncome-100}%  ·  적 수입 -{100-aid.enemyIncome}%  ·  적 공격 피해 -{100-aid.enemyDamage}%");
        }

        void CampaignBriefing()
        {
            var op=strategy.Operation;
            int region=strategy.Region;
            float x=Left,y=PanelY;
            ui.Block();
            ui.Fill(R(0,0,ui.W,y+100),Hex(0x081832));
            ui.Fill(R(0,y+100,ui.W,654),Hex(0x03172F,.14f));
            ui.Fill(R(0,y+754,ui.W,ui.H-y-754),Hex(0x081832));
            ui.Panel(Mid(x+60,y+49,72,72),Skin.Crest);
            ui.Label(R(x+112,y+8,228,50),GameText.T("캠페인"),34,White,TextAnchor.MiddleLeft);
            if(InStory)
            {
                ui.Label(R(x+360,y+14,960,70),BunkoonSteam.Text("story"),32,Amber);
                ui.Label(R(x+114,y+54,243,30),chapter+" / "+StoryBook.Total,19,Aqua,TextAnchor.MiddleLeft);
            }
            else
            {
            int completed=0;
            for(int i=0;i<TheaterOperation.All.Length;i++)if(WonMission(i))completed++;
            ui.Label(R(x+114,y+54,243,30),GameText.F($"작전 완료    {completed} / {TheaterOperation.All.Length}"),18,Aqua,TextAnchor.MiddleLeft);
            for(int i=0;i<TheaterOperation.Regions.Length;i++)
            {
                int index=i;
                ui.Button(RegionKey(i),TheaterOperation.Regions[i],()=>{
                    int first=index*TheaterOperation.PerTheater;
                    int pick=first;
                    while(pick<first+TheaterOperation.PerTheater-1&&WonMission(pick))pick++;
                    BriefMission(pick);
                },region==i?Skin.Active:Skin.Card,24);
            }
            }
            ui.Button(BriefBack,InStory?"‹   "+BunkoonSteam.Text("story_play"):GameText.T("‹   시작 화면"),LeaveStrategy,Skin.Panel,22);
            ui.Label(R(x+38,y+118,488,73),GameText.T(op.name),51,White,TextAnchor.MiddleLeft);
            var goal=strategy.Story;
            if(goal!=null)
            {
                ui.Label(R(x+40,y+191,485,32),GoalProgress(goal),23,Amber,TextAnchor.MiddleLeft);
                if(goal.target!=null)ui.Label(R(x+535,y+133,406,44),GoalSite(goal.target),24,White,TextAnchor.MiddleRight);
                if(goal.second!=null)ui.Label(R(x+530,y+184,411,37),(goal.Rescuing?"→ ":"+ ")+GoalSite(goal.second),20,Aqua,TextAnchor.MiddleRight);
                else if(goal.passenger!=null)ui.Label(R(x+530,y+184,411,37),GameText.T(Rules.Name(goal.passenger.kind)),20,Aqua,TextAnchor.MiddleRight);
                DrawGoals(goal);
            }
            else
            {
            ui.Label(R(x+40,y+191,485,32),BunkoonSteam.Enabled&&!BunkoonSteam.Korean?GameText.T("적 기지를 모두 점령하세요"):GameText.T("임무    적 기지를 모두 점령하라"),23,Amber,TextAnchor.MiddleLeft);
            ui.Label(R(x+535,y+133,406,44),GameText.T("주요 목표    ")+GameText.T(op.port),24,White,TextAnchor.MiddleRight);
            ui.Label(R(x+530,y+184,411,37),GameText.T("우선 확보    ")+GameText.T(op.forward),20,Aqua,TextAnchor.MiddleRight);
            }
            foreach(var b in strategy.Bases)
            {
                var p=view.OnScreen(ui,b.tile.center);
                var tone=b.team==1?Aqua:b.team==2?Salmon:Amber;
                ui.Panel(Mid(p.x,p.y,54,54),Skin.Halo,tone);
                if(goal!=null?b.tile==goal.target||b.tile==goal.second:b==strategy.Bases[2]||b==strategy.Bases[4])
                {
                    var label=Mid(p.x,p.y-34,150,30);
                    ui.Fill(label,Hex(0x091B38,.95f));
                    ui.Label(label,GameText.T(b.name),17,tone);
                }
            }
            void Key(int n,string title,int side,Color tone)
            {
                float dx=x+212+n*209;
                Disc(dx,y+245,15,tone);
                ui.Label(R(dx+18,y+226,172,38),title+"   "+strategy.Owned(side),18,White,TextAnchor.MiddleLeft);
            }
            Key(0,GameText.T("아군 기지"),1,Aqua);
            Key(1,GameText.T("중립 기지"),0,Amber);
            Key(2,GameText.T("적군 기지"),2,Salmon);
            BriefRecords(x,y);

            ui.Panel(R(x+988,y+113,590,633),Skin.Panel);
            ui.Panel(R(x+1015,y+132,130,128),Skin.Dark);
            ui.Photo(R(x+1019,y+134,122,122),view.Commander());
            ui.Panel(R(x+1165,y+134,173,34),Skin.Cobalt);
            ui.Label(R(x+1165,y+134,173,34),GameText.T("작전 브리핑"),20);
            if(!InStory)ui.Button(LessonOption,tutorialEnabled?GameText.T("튜토리얼 켜짐  [F1]"):GameText.T("튜토리얼 꺼짐  [F1]"),ToggleTutorial,
                tutorialEnabled?Skin.Active:Skin.Card,17,tutorialEnabled?Aqua:Grey);
            ui.Label(R(x+1169,y+170,366,47),GameText.T("한도윤 중장"),34,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+1170,y+218,367,34),GameText.T("연합기동군 사령관"),21,Aqua,TextAnchor.MiddleLeft);
            void Message(int top,string title,string text,Color tone)
            {
                ui.Fill(R(x+1018,y+top+16,526,2),Hex(0x517AAC));
                ui.Fill(R(x+1018,y+top-1,117,34),Hex(0x10274B));
                ui.Label(R(x+1018,y+top-1,117,34),title,19,tone);
                ui.Label(R(x+1021,y+top+33,522,72),text,21,White,TextAnchor.UpperLeft,true);
            }
            Message(267,GameText.T("전장 상황"),goal!=null?GoalSummary(goal):op.situation,Aqua);
            Message(372,GameText.T("작전 명령"),goal!=null?GoalOrders(goal):op.orders,Amber);
            ui.Label(R(x+1020,y+477,262,33),GameText.T("아군 지원    ")+GameText.T(Rules.Name(op.support)),18,Aqua,TextAnchor.MiddleLeft);
            ui.Label(R(x+1285,y+477,258,33),GameText.T("적 주력    ")+GameText.T(Rules.Name(op.opposition)),18,Salmon,TextAnchor.MiddleRight);
            CampaignOptions(x,y);
            ui.Button(AcceptKey,InStory?BunkoonSteam.Text("deploy"):GameText.T("명령 확인     ›     부대 지휘"),AcceptMission,Skin.Gold,27);
            if(InStory)
            {
                ui.Label(R(x+88,y+766,1424,116),op.situation,27,White,TextAnchor.MiddleCenter,true);
                return;
            }
            for(int i=0;i<TheaterOperation.PerTheater;i++)
            {
                int index=region*TheaterOperation.PerTheater+i;
                var r=MissionCard(i);
                bool current=index==strategy.mission;
                ui.Button(r,"",()=>BriefMission(index),current?Skin.Active:Skin.Card);
                ui.Label(R(r.x+5,r.y+7,r.width-10,43),GameText.T(TheaterOperation.All[index].name),25);
                ui.Label(R(r.x+5,r.y+50,r.width-10,30),WonMission(index)?GameText.F($"최고 {bestLevels[index]}단계  ·  추천 {SuggestedLevel(index)}단계"):current?GameText.T("브리핑 중"):GameText.T("작전 선택"),17,
                    WonMission(index)?Amber:current?White:Grey);
            }
            if(tutorialEnabled)TapHint(new Vector2(AcceptKey.xMax-80,AcceptKey.center.y+8),Time.unscaledTime);
        }
    }
}
