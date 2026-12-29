using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        static string ElapsedAt(int tick)=>$"{tick/(Battle.Hz*60):00}:{tick/Battle.Hz%60:00}";
        void SurvivalHeader()
        {
            ui.Panel(Mid(49,39,61,63),Skin.Crest);
            ui.Label(R(90,3,186,40),lan==null?GameText.F($"훈련  ·  {strategy.TrainingLevel}단계"):GameText.T("서바이벌"),25,White,TextAnchor.MiddleLeft);
            ui.Label(R(90,41,177,29),$"P{LocalSide}   ·   {GameText.T(StrategyMatch.SurvivalName)}",18,StageView.SideLight(LocalSide),TextAnchor.MiddleLeft);
            ui.Fill(R(266,15,2,49),Hex(0x39516E));
            ui.Label(R(278,2,292,32),GameText.F($"전체 기지 점령   {strategy.Owned(LocalSide)} / {strategy.Bases.Count}"),20,Amber);
            ui.Button(R(285,37,56,34),"−",()=>view.ZoomMap(.75f,CampaignArea.center,ui),Skin.Card,21);
            ui.Button(R(347,37,157,34),GameText.F($"전체 보기  {view.CameraZoom:0.0}×"),OverviewMap,Skin.Card,16);
            ui.Button(R(510,37,56,34),"+",()=>view.ZoomMap(1.33f,CampaignArea.center,ui),Skin.Card,21);
            float cx=(580+ui.W-610)*.5f;
            int alive=0;
            for(int i=1;i<=strategy.PlayerCount;i++)
            {
                bool outOfPlay=strategy.Eliminated(i);
                if(!outOfPlay)alive++;
                var color=outOfPlay?Grey:StageView.SideLight(i);
                float x=cx+(i-1-strategy.PlayerCount*.5f)*101;
                ui.Panel(R(x,11,96,55),i==LocalSide?Skin.Card:Skin.Dark);
                ui.Fill(R(x+10,12,76,4),color);
                ui.Label(R(x+1,17,94,23),$"P{i}"+(i==LocalSide?GameText.T(" 나"):strategy.IsBot(i)?GameText.T(" 봇"):""),16,color);
                ui.Label(R(x+1,38,94,25),outOfPlay?GameText.T("탈락"):GameText.F($"기지 {strategy.Owned(i)}"),15,outOfPlay?Grey:White);
            }
            if(lan==null)
            {
                ui.Button(StrategyRunKey,ordersOnly?GameText.T("전투 재개"):GameText.T("일시 정지"),ToggleOrders,ordersOnly?Skin.Gold:Skin.Card,22);
                ui.Button(StrategySpeedKey,strategyFast?"2×":"1×",()=>strategyFast=!strategyFast,strategyFast?Skin.Active:Skin.Card,24);
            }
            else
            {
                ui.Label(R(ui.W-602,38,148,36),ElapsedAt(strategy.SurvivalTicks(LocalSide)),23);
                ui.Fill(R(ui.W-451,14,2,49),Hex(0x39516E));
                ui.Label(R(ui.W-447,9,266,32),GameText.F($"생존 {alive} / {strategy.PlayerCount}     중립 {strategy.Owned(0)}"),20,White);
                string session=lan.Friendly?GameText.T("친구 대전"):lan.Ranked?GameText.F($"랭크전   ·   ELO {lan.Elo}"):lan.IsHost?GameText.T("LAN   ·   호스트"):GameText.T("LAN   ·   참가자");
                ui.Label(R(ui.W-447,41,266,28),session,16,Aqua);
            }
            ui.Button(StrategyPauseKey,GameText.T("전황 보기"),ToggleStrategyPause,Skin.Panel,21);
        }

        float TrainingTimeOffset=>lan==null&&SurvivalOver?TimePanelHalf:0;
        float SurvivalActionY=>ui.H*.5f+242+TrainingTimeOffset;
        Rect SurvivalExitKey=>CanChangeTrainingLevel?Mid(ui.W*.5f-282,SurvivalActionY,240,66):Mid(ui.W*.5f-225,SurvivalActionY,321,66);
        Rect SurvivalResumeKey=>CanChangeTrainingLevel?Mid(ui.W*.5f-28,SurvivalActionY,240,66):Mid(ui.W*.5f+225,SurvivalActionY,321,66);
        Rect ChangeTrainingLevelKey=>Mid(ui.W*.5f+254,SurvivalActionY,296,66);
        void SurvivalDialog()
        {
            ui.Block();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x030F24,.74f));
            float cx=ui.W*.5f,cy=ui.H*.5f;
            bool over=SurvivalOver,host=lan?.IsHost==true,ranked=lan?.Ranked==true;
            bool friendly=lan?.Friendly==true;
            if(confirmExit)
            {
                ui.Panel(Mid(cx,cy,702,330),Skin.Panel);
                ui.Label(Mid(cx,cy-97,637,63),host?GameText.T("방을 종료할까요?"):GameText.T("전장에서 나갈까요?"),34,Amber);
                string warning=ranked?GameText.T("지금 나가면 기권 처리되고 ELO에 반영됩니다.\n이 전장에 다시 참가할 수 없습니다."):
                    host?GameText.T("호스트가 나가면 모든 참가자의 대전이 종료됩니다."):GameText.T("남은 기지는 중립으로 바뀌며 재접속할 수 없습니다.");
                ui.Label(Mid(cx,cy-20,656,78),warning,22,White,wrap:true);
                ui.Button(Mid(cx-148,cy+85,276,67),GameText.T("취소"),()=>confirmExit=false,Skin.Card,24);
                ui.Button(Mid(cx+148,cy+85,276,67),ranked?GameText.T("기권하기"):host?GameText.T("방 종료"):GameText.T("나가기"),LeaveStrategy,Skin.Red,24);
                return;
            }
            bool won=strategy.Winner==LocalSide;
            string title=sessionFailure!=null?GameText.T("연결 종료"):won?GameText.T("전 기지 점령 성공"):over?GameText.T("생존 종료"):lan==null?GameText.T("훈련 일시 정지"):GameText.T("실시간 전황");
            if(lan==null)title+=GameText.F($"   ·   {strategy.TrainingLevel}단계");
            string line=sessionFailure??(won?GameText.F($"{strategy.Bases.Count}개 기지를 모두 확보했습니다."):
                strategy.Winner>0?GameText.F($"P{strategy.Winner} 진영이 모든 기지를 점령했습니다."):
                over?GameText.T("마지막 기지를 잃었습니다."):
                GameText.T("체력이 0인 기지에 보병이 3초간 머물러야 점령합니다."));
            ui.Panel(Mid(cx,cy,896,617+TrainingTimeOffset*2),Skin.Panel);
            cy-=TrainingTimeOffset;
            ui.Label(Mid(cx,cy-242,over?790:484,69),title,40,won?Amber:over?Salmon:White);
            if(!over)ui.Button(PauseAudioKey,GameText.T("소리 설정"),OpenAudio,Skin.Cobalt,19);
            ui.Label(Mid(cx,cy-183,830,52),line,21,Grey,wrap:true);
            float left=cx-391;
            void Row(float y,int i)
            {
                bool header=i==0;
                bool lost=!header&&strategy.Eliminated(i);
                var ink=header?Grey:i==LocalSide?Amber:White;
                ui.Label(R(left,y,212,47),header?GameText.T("진영"):$"P{i}  {StartingCorner(i)}"+(i==LocalSide?GameText.T("  (나)"):strategy.IsBot(i)?GameText.T("  (봇)"):""),19,
                    header?Grey:StageView.SideLight(i),TextAnchor.MiddleLeft);
                ui.Label(R(left+215,y,122,47),header?GameText.T("기지"):strategy.Owned(i).ToString(),20,ink);
                ui.Label(R(left+339,y,145,47),header?GameText.T("생존 시간"):
                    lan==null&&over?ClearClock(strategy.SurvivalTicks(i)):ElapsedAt(strategy.SurvivalTicks(i)),20,ink);
                ui.Label(R(left+485,y,163,47),header?GameText.T("격파 / 손실"):$"{strategy.TeamKills(i)} / {strategy.TeamLosses(i)}",19,ink);
                ui.Label(R(left+651,y,132,47),header?GameText.T("상태"):lost?GameText.T("탈락"):strategy.Winner==i?GameText.T("승리"):GameText.T("생존"),19,lost?Salmon:ink);
            }
            Row(cy-151,0);
            for(int i=1;i<=strategy.PlayerCount;i++)
            {
                float y=cy-100+(i-1)*54;
                ui.Panel(R(left-14,y,810,48),i==LocalSide?Skin.Cobalt:Skin.Dark);
                Row(y,i);
            }
            string tip=over&&host&&!strategy.Finished?GameText.T("호스트가 이 화면에 머무르면 남은 참가자들의 대전이 계속됩니다."):
                lan!=null&&!over?GameText.T("미니맵 우클릭으로 이동·공격  ·  메뉴에서도 대전은 계속됩니다."):
                !over?GameText.T("미니맵 드래그로 시점 이동  ·  우클릭으로 이동하거나 적 부대와 기지를 공격하세요."):" ";
            if(lan==null&&over&&won)DrawVictoryRecord(cx,cy+162,true);
            else if(ranked&&over)
            {
                string place=lan.Place>0?GameText.F($"{lan.Place}위   ·   "):"";
                bool scored=lan.NewElo>0;
                string score=scored?$"ELO   {lan.Elo}  →  {lan.NewElo}   ({lan.NewElo-lan.Elo:+0;-0;0})":
                    GameText.F($"ELO   {lan.Elo}   ·   경기 종료 후 반영");
                ui.Label(Mid(cx,cy+161,824,65),place+score,24,scored?Amber:Aqua);
            }
            else ui.Label(Mid(cx,cy+(over?161:190),824,over?65:42),friendly&&over?GameText.T("친구 대전   ·   ELO 변동 없음"):tip,19,Aqua,wrap:true);
            if(lan==null&&over)DrawClearTimes(cx,cy+220,800,strategy.TrainingLevel);
            if(!over)AtmosphereButtons(cx,cy+140);
            ui.Button(SurvivalExitKey,host&&!strategy.Finished?GameText.T("방 종료"):GameText.T("시작 화면"),ExitSurvival,Skin.Card,22);
            if(!over)ui.Button(SurvivalResumeKey,GameText.T("전투로 돌아가기"),ToggleStrategyPause,Skin.Gold,22);
            else if(lan==null)
            {
                ui.Button(SurvivalResumeKey,GameText.T("다시 훈련"),()=>RestartTraining(strategy.TrainingLevel),
                    CanChangeTrainingLevel?Skin.Cobalt:Skin.Gold,22);
                if(CanAdvanceTraining)
                    ui.Button(ChangeTrainingLevelKey,GameText.F($"다음 난이도 · {NextTrainingLevel}단계"),
                        ()=>RestartTraining(NextTrainingLevel),Skin.Gold,22,Navy);
                else if(CanLowerTraining)
                    ui.Button(ChangeTrainingLevelKey,GameText.F($"난이도 낮추기 · {strategy.TrainingLevel-1}단계"),
                        RetryEasierTraining,Skin.Gold,22,Navy);
            }
            else if(!host||strategy.Finished)ui.Button(SurvivalResumeKey,friendly?GameText.T("친구 대기실"):ranked?GameText.T("랭크전 대기실"):GameText.T("새 대전"),()=>
            {
                LeaveStrategy();
                OpenSurvivalLobby(false);
                if(friendly)OpenFriends();
                else if(!ranked)SelectOnlineTab(false);
            },Skin.Gold,22);
        }
        void RetryEasierTraining()
        {
            if(!CanLowerTraining)return;
            RestartTraining(strategy.TrainingLevel-1);
        }
        void RestartTraining(int level)
        {
            LeaveStrategy();
            BeginSurvival(StrategyMatch.CreateTraining(level));
        }
    }
}
