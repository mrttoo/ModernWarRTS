using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class CoastGame
    {
        const string LessonKey="CoastCampaignLessonsV1";
        enum Drill
        {
            Base, BindBase, Recruit, Production, BindUnit, RecallBase, Upgrade, RecallUnit, Move, Run, Capture,
            Tank, AttackMove, Queue, Remove, Rally, Route, Undo, Reinforce,
            Hold, Patrol, Extend, Escort, Ship, Camera, Overview, Sail, Finish
        }
        static readonly Drill[][] Lessons={
            new[]{Drill.Base,Drill.BindBase,Drill.Recruit,Drill.Production,Drill.BindUnit,Drill.RecallBase,Drill.Upgrade,
                Drill.RecallUnit,Drill.Move,Drill.Run,Drill.Capture,Drill.Finish},
            new[]{Drill.Tank,Drill.AttackMove,Drill.Queue,Drill.Remove,Drill.Finish},
            new[]{Drill.Base,Drill.Rally,Drill.Route,Drill.Undo,Drill.Reinforce,Drill.Production,Drill.Finish},
            new[]{Drill.Tank,Drill.Hold,Drill.Patrol,Drill.Extend,Drill.Escort,Drill.Finish},
            new[]{Drill.Ship,Drill.Camera,Drill.Overview,Drill.Sail,Drill.Finish}
        };
        static readonly string[] LessonTitles={"첫 기지 점령","이동 경로 편집","증원 부대 지휘","전차로 보병 보호","함대 지휘"};
        bool tutorialEnabled,tutorialActive;
        int lessonStep,lessonBaseKey,lessonUnitKey,lessonRecall;
        StrategyBase lessonHome,lessonGoal;
        StrategyUnit lessonUnit;
        int LessonIndex=>strategy.mission%Lessons.Length;
        Drill LessonAction=>Lessons[LessonIndex][lessonStep];
        Rect TutorialRect=>Mid(OrdersX*.5f+95,ui.H-171,758,146);
        Rect SkipLessonKey=>R(TutorialRect.xMax-113,TutorialRect.y+16,98,42);
        Rect NextLessonKey=>R(TutorialRect.xMax-113,TutorialRect.y+69,98,46);

        void ResetTutorial()
        {
            tutorialEnabled=tutorialActive=false;
            lessonHome=lessonGoal=null;
            lessonUnit=null;
            lessonStep=0;
            lessonBaseKey=lessonUnitKey=lessonRecall=-1;
        }
        void RememberLesson()
        {
            if(testing||InStory||strategy.Survival||strategy.mission>=Lessons.Length)return;
            PlayerPrefs.SetInt(BunkoonSteam.Key(LessonKey),PlayerPrefs.GetInt(BunkoonSteam.Key(LessonKey),0)|(1<<strategy.mission));
            PlayerPrefs.Save();
        }
        void BeginTutorial()
        {
            ResetTutorial();
            tutorialActive=tutorialEnabled=true;
            lessonHome=strategy.Bases.Find(b=>b.team==LocalSide);
            lessonGoal=strategy.Bases.Find(b=>b.team==0)??strategy.Bases.Find(b=>b.team!=LocalSide);
            if(lessonHome==null||lessonGoal==null){ResetTutorial();return;}
            if(strategy.Ticks==0)ClearCommand();
            OverviewMap();
            TrainingRadio();
            sound.SelectCard();
        }
        void EndLesson()
        {
            sound.SilenceRadio();
            RememberLesson();
            ResetTutorial();
            sound.Beacon(false);
            Notice(GameText.T("튜토리얼 종료   ·   F1 키로 다시 시작할 수 있습니다."));
        }
        void ToggleTutorial()
        {
            if(InStory)return;
            if(briefing){tutorialEnabled=!tutorialEnabled;sound.Click();return;}
            if(strategyPaused)ToggleStrategyPause();
            if(tutorialActive)EndLesson();
            else BeginTutorial();
        }
        bool pauseAfterTraining;
        void TutorialRecruit(StrategyBase site,StrategyUnit u)
        {
            if(!tutorialActive||u.kind!=Kind.Infantry||site!=lessonHome||LessonAction!=Drill.Production)return;
            lessonUnit=u;
            if(pauseAfterTraining&&!ordersOnly)ToggleOrders();
        }
        void TutorialRecall(int number)
        {
            if(tutorialActive)lessonRecall=number;
        }
        void NextLessonStep()
        {
            if(LessonAction==Drill.Finish){EndLesson();return;}
            lessonStep++;
            TrainingRadio();
            lessonRecall=-1;
            if(LessonAction==Drill.Finish)RememberLesson();
            sound.SelectCard();
        }

        // Each checkpoint reads the real selection, route or combat state. The guide
        // never grants resources, creates orders or advances the simulation on its own.
        bool LessonDone()
        {
            switch(LessonAction)
            {
                case Drill.Base:
                    if(!ShowProduction)return false;
                    lessonHome=workshop;
                    return true;
                case Drill.BindBase:
                    if(activeControlGroup<1||!ShowProduction||baseGroups[activeControlGroup]?.Contains(workshop)!=true)return false;
                    lessonHome=workshop;lessonBaseKey=activeControlGroup;
                    return true;
                case Drill.Recruit:
                case Drill.Reinforce:
                    if(!lessonHome.production.Exists(job=>job.kind==Kind.Infantry))return false;
                    pauseAfterTraining=ordersOnly;
                    return true;
                case Drill.Production:return lessonUnit?.hp>0;
                case Drill.BindUnit:
                    if(activeControlGroup<1||activeControlGroup==lessonBaseKey||squad?.team!=LocalSide||
                        squad.kind!=Kind.Infantry||controlGroups[activeControlGroup]?.Contains(squad)!=true)return false;
                    lessonUnit=squad;lessonUnitKey=activeControlGroup;
                    return true;
                case Drill.RecallBase:return ShowProduction&&workshop==lessonHome&&
                    (lessonBaseKey<0||lessonRecall==lessonBaseKey||baseGroups[lessonBaseKey]?.Contains(lessonHome)!=true);
                // The first lesson pauses time after training. Let the player queue the
                // upgrade and issue movement orders before the later Run step.
                case Drill.Upgrade:return lessonHome.Upgrading||lessonHome.tier>1;
                case Drill.RecallUnit:return squad?.team==LocalSide&&squad.kind==Kind.Infantry&&
                    (lessonUnitKey<0||lessonRecall==lessonUnitKey);
                case Drill.Move:return strategy.Units.Exists(u=>u.team==LocalSide&&u.CanCapture&&u.goal==lessonGoal.tile)||lessonGoal.team==LocalSide;
                case Drill.Run:return !ordersOnly;
                case Drill.Capture:return lessonGoal.team==LocalSide;
                case Drill.Tank:
                case Drill.Ship:
                    if(squad?.team!=LocalSide||(LessonAction==Drill.Tank?squad.kind!=Kind.Tank:!Rules.Sea(squad.kind)))return false;
                    lessonUnit=squad;
                    return true;
                case Drill.AttackMove:return lessonUnit?.AttackMoving==true;
                case Drill.Queue:return lessonUnit?.QueuedCount>0;
                case Drill.Remove:return lessonUnit?.QueuedCount==0&&lessonUnit.AttackMoving;
                case Drill.Rally:return lessonHome.RallyCount==1;
                case Drill.Route:return lessonHome.RallyCount>1;
                case Drill.Undo:return lessonHome.RallyCount==1;
                case Drill.Hold:return lessonUnit?.HoldingPosition==true;
                case Drill.Patrol:return lessonUnit?.Patrolling==true;
                case Drill.Extend:return lessonUnit?.patrolRoute?.Count>2;
                case Drill.Escort:return lessonUnit?.Escorting==true;
                case Drill.Camera:return view.ShipView;
                case Drill.Overview:return !view.ShipView;
                case Drill.Sail:return lessonUnit?.goal!=null;
                default:return false;
            }
        }
        void LessonOutline(Rect rect)
        {
            var ink=Color.Lerp(Amber,White,.3f+.3f*Sin(Time.unscaledTime*5));
            float x=rect.x-3,y=rect.y-3,w=rect.width+6,h=rect.height+6;
            ui.Fill(R(x,y,w,3),ink);ui.Fill(R(x,y+h-3,w,3),ink);
            ui.Fill(R(x,y,3,h),ink);ui.Fill(R(x+w-3,y,3,h),ink);
        }
        void GuideUnit(Kind kind)
        {
            var u=strategy.Units.Find(v=>v.team==LocalSide&&v.kind==kind&&v.hp>0);
            if(u==null)return;
            var p=view.StrategyPoint(ui,u);
            if(OnBoard(p))LessonOutline(Mid(p.x,p.y,56,51));
        }
        void CampaignTutorial()
        {
            if(!tutorialActive)return;
            if(!pressed&&LessonDone())NextLessonStep();
            var rect=TutorialRect;
            string title,detail;
            int suggested=lessonBaseKey==2?3:2;
            bool hasHomeKey=lessonBaseKey>0&&baseGroups[lessonBaseKey]?.Contains(lessonHome)==true;
            switch(LessonAction)
            {
                case Drill.Base:
                    title=GameText.T("파란 기지 이름표를 클릭하세요");
                    detail=GameText.T("기지마다 골드가 따로 쌓입니다. 먼저 ")+GameText.T(lessonHome.name)+GameText.T("을 선택해 보세요.");
                    LessonOutline(StrategyTag(lessonHome));break;
                case Drill.BindBase:
                    title=GameText.T("기지를 Ctrl + 1로 등록하세요");
                    detail=GameText.T("Ctrl을 누른 채 숫자를 누르세요. 1~9 중 편한 번호를 써도 됩니다.");
                    if(!ShowProduction)LessonOutline(StrategyTag(lessonHome));break;
                case Drill.Recruit:
                    title=GameText.T("보병 분대 생산을 예약하세요");
                    detail=GameText.T("오른쪽 보병 카드를 클릭하세요. 골드 100과 인구 2가 필요합니다.");
                    LessonOutline(PopulationRect);
                    LessonOutline(ShowProduction?StrategyShopKey(0):StrategyTag(lessonHome));break;
                case Drill.Production:
                    if(!lessonHome.production.Exists(job=>job.kind==Kind.Infantry))
                    {
                        title=GameText.T("보병 분대를 다시 예약하세요");
                        detail=GameText.T("예약을 취소하면 골드와 인구가 돌아옵니다. 보병 카드로 다시 시작하세요.");
                        LessonOutline(ShowProduction&&workshop==lessonHome?StrategyShopKey(0):StrategyTag(lessonHome));
                    }
                    else
                    {
                        title=ordersOnly?GameText.T("전투를 시작해 보병을 생산하세요"):GameText.T("보병이 출격할 때까지 기다리세요");
                        detail=ordersOnly?GameText.T("스페이스 키로 시간을 진행하세요. 기지마다 최대 5개까지 예약됩니다."):
                            GameText.T("보병은 3초가 걸립니다. 목록에서 생산 중이거나 대기 중인 카드를 누르면 전액 환불됩니다.");
                        LessonOutline(ordersOnly?StrategyRunKey:ShowProduction&&workshop==lessonHome?ProductionSlot(0):StrategyTag(lessonHome));
                    }
                    break;
                case Drill.BindUnit:
                    title=GameText.F($"새 보병을 Ctrl + {suggested}로 등록하세요");
                    detail=GameText.T("기지와 다른 번호를 쓰세요. 숫자키를 두 번 누르면 카메라도 이동합니다.");
                    if(squad?.kind!=Kind.Infantry)GuideUnit(Kind.Infantry);break;
                case Drill.RecallBase:
                    title=hasHomeKey?GameText.F($"{lessonBaseKey}번 키로 기지를 다시 선택하세요"):GameText.T(lessonHome.name)+GameText.T("을 다시 선택하세요");
                    detail=hasHomeKey?GameText.T("왼쪽 위의 등록된 번호를 클릭해도 기지 생산 창이 열립니다."):GameText.T("파란 기지 이름표를 클릭해 생산 창을 여세요.");
                    LessonOutline(hasHomeKey?GroupSlot(lessonBaseKey):StrategyTag(lessonHome));break;
                case Drill.Upgrade:
                    title=GameText.T("생산 창에서 기지를 업그레이드하세요");
                    detail=GameText.T("T2 업그레이드는 전투 시간 6초가 걸립니다. 완료되면 인구 한도가 8 늘어납니다.");
                    LessonOutline(ShowProduction&&workshop==lessonHome?UpgradeKey:StrategyTag(lessonHome));break;
                case Drill.RecallUnit:
                    title=lessonUnitKey>0?GameText.F($"{lessonUnitKey}번 키로 보병을 선택하세요"):GameText.T("보병을 선택하세요");
                    detail=GameText.T("지상 부대 중 보병만 기지를 점령할 수 있습니다.");
                    if(lessonUnitKey>0)LessonOutline(GroupSlot(lessonUnitKey));else GuideUnit(Kind.Infantry);break;
                case Drill.Move:
                    title=GameText.T(lessonGoal.name)+GameText.T(" 이름표를 우클릭하세요");
                    detail=GameText.T("보병을 선택한 뒤 노란 테두리 안을 우클릭해 경로를 확인하세요.");
                    LessonOutline(StrategyTag(lessonGoal));break;
                case Drill.Run:
                    title=GameText.T("전투 시작을 누르세요");
                    detail=GameText.T("지금까지 내린 명령이 실행됩니다. 스페이스바로 멈추고 다시 지휘할 수 있습니다.");
                    LessonOutline(StrategyRunKey);break;
                case Drill.Capture:
                    title=GameText.T(lessonGoal.name)+GameText.T("에 보병을 보내 점령하세요");
                    detail=ordersOnly?GameText.T("전투 재개를 눌러 주세요. 보병이 도착하면 점령이 시작됩니다."):
                        GameText.T("적이 없는 기지에 3초간 머무세요. 적 기지는 먼저 체력을 0으로 낮추세요.");
                    LessonOutline(ordersOnly?StrategyRunKey:StrategyTag(lessonGoal));break;
                case Drill.Tank:
                    title=GameText.T("아군 전차를 클릭하세요");
                    detail=GameText.T("전차는 보병보다 튼튼합니다. 먼저 이동시켜 보병이 지나갈 길을 확보하세요.");
                    GuideUnit(Kind.Tank);break;
                case Drill.AttackMove:
                    title=GameText.T("A를 누른 뒤 빈 육지 칸을 클릭하세요");
                    detail=GameText.T("공격 이동 중에는 적을 만나면 교전하고, 교전이 끝나면 전진을 계속합니다.");
                    break;
                case Drill.Queue:
                    title=GameText.T("다른 육지 칸을 Shift + 우클릭하세요");
                    detail=GameText.T("현재 명령 뒤에 이동을 예약합니다. 점선과 번호로 순서를 확인하세요.");
                    break;
                case Drill.Remove:
                    title=GameText.T("추가한 지점을 다시 Shift + 우클릭하세요");
                    detail=GameText.T("그 지점의 예약만 사라집니다. Ctrl + S를 누르면 현재 명령만 남습니다.");
                    if(lessonUnit?.QueuedCount>0)
                    {
                        var mark=RouteMarkerPoint(lessonUnit.pending.Peek().waypoint);
                        LessonOutline(Mid(mark.x,mark.y,36,36));
                    }
                    break;
                case Drill.Rally:
                    title=GameText.T("기지를 선택한 채 빈 육지를 우클릭하세요");
                    detail=GameText.T("이곳이 집결지입니다. 새로 생산한 부대가 자동으로 이곳을 향합니다.");
                    break;
                case Drill.Route:
                    title=GameText.T("두 번째 지점을 Shift + 우클릭하세요");
                    detail=GameText.T("경유지를 추가합니다. 아군을 마지막에 지정하면 호위하며 따라갑니다.");
                    break;
                case Drill.Undo:
                    title=GameText.T("Shift + S로 마지막 지점을 취소하세요");
                    detail=GameText.T("기지에서 Ctrl + S는 첫 지점만 남기고, S는 모든 집결지를 해제합니다.");
                    break;
                case Drill.Reinforce:
                    title=GameText.T("보병 분대를 생산해 경로를 확인하세요");
                    detail=GameText.T("보병을 예약하세요. 생산이 끝나면 집결지로 자동 이동합니다.");
                    LessonOutline(ShowProduction?StrategyShopKey(0):StrategyTag(lessonHome));break;
                case Drill.Hold:
                    title=GameText.T("H를 눌러 전차의 위치를 고수하세요");
                    detail=GameText.T("사거리 안의 적만 공격합니다. 도망가는 적을 뒤쫓지 않습니다.");
                    LessonOutline(HoldPositionKey);break;
                case Drill.Patrol:
                    title=GameText.T("P를 누르고 빈 육지 칸을 클릭하세요");
                    detail=GameText.T("전차가 출발지와 지정 지점 사이를 순찰하며 적과 교전합니다.");
                    LessonOutline(PatrolKey);break;
                case Drill.Extend:
                    title=GameText.T("다른 육지 칸을 Shift + 왼쪽 클릭하세요");
                    detail=GameText.T("순찰 경로에 지점이 하나 더 생깁니다. Shift + 우클릭으로 지울 수 있습니다.");
                    break;
                case Drill.Escort:
                    title=GameText.T("전차를 선택한 채 아군 보병을 우클릭하세요");
                    detail=GameText.T("전차가 순찰을 끝내고 보병을 따라다니며 적을 공격합니다.");
                    GuideUnit(Kind.Infantry);break;
                case Drill.Ship:
                    title=GameText.T("바다 위 아군 호위함을 선택하세요");
                    detail=GameText.T("함선은 바다에서 이동하며 해안 가까이에 있는 지상군도 지원합니다.");
                    GuideUnit(Kind.Frigate);break;
                case Drill.Camera:
                    title=GameText.T("C를 눌러 함선 시점으로 전환하세요");
                    detail=GameText.T("선택한 함선 뒤에서 전장을 봅니다. 상단의 함선뷰 버튼으로도 전환됩니다.");
                    LessonOutline(CameraKey);break;
                case Drill.Overview:
                    title=GameText.T("C를 다시 눌러 쿼터뷰로 돌아오세요");
                    detail=GameText.T("여러 부대를 함께 지휘할 때는 전체 전장이 보이는 시점이 편리합니다.");
                    LessonOutline(CameraKey);break;
                case Drill.Sail:
                    title=GameText.T("호위함을 이동할 바다 칸을 우클릭하세요");
                    detail=GameText.T("해안을 따라 이동해 보병의 상륙을 도우세요. 기지 점령은 보병의 임무입니다.");
                    break;
                default:
                    title=GameText.T("훈련 완료   ·   ")+GameText.T(LessonTitles[LessonIndex]);
                    detail=LessonIndex==0?GameText.T("전차와 함선으로 길을 열고 보병으로 적 기지를 모두 점령하세요."):
                        GameText.T("이제 직접 작전을 지휘하세요. 스페이스바로 전투를 시작하거나 멈출 수 있습니다.");
                    break;
            }
            bool done=LessonAction==Drill.Finish;
            int total=Lessons[LessonIndex].Length;
            float x=rect.x,y=rect.y;
            ui.Panel(rect,Skin.Panel);
            ui.Hit(rect,()=>{});
            ui.Photo(R(x+12,y+21,91,91),view.Commander());
            ui.Label(R(x+115,y+10,506,24),GameText.F($"한도윤 중장    /    {GameText.T(LessonTitles[LessonIndex])}    {lessonStep+1} / {total}"),16,Aqua,TextAnchor.MiddleLeft);
            ui.Label(R(x+115,y+36,515,37),title,24,done?Aqua:Amber,TextAnchor.MiddleLeft);
            ui.Label(R(x+115,y+74,514,44),detail,17,White,TextAnchor.UpperLeft,true);
            float width=512f/total;
            for(int i=0;i<total;i++)ui.Fill(R(x+115+i*width,y+127,width-4,4),i<=lessonStep?Aqua:Hex(0x344F73));
            if(!done)ui.Button(SkipLessonKey,GameText.T("안내 종료"),EndLesson,Skin.Card,16);
            ui.Button(NextLessonKey,done?GameText.T("확인"):GameText.T("다음 단계"),NextLessonStep,done?Skin.Gold:Skin.Cobalt,17);
        }
    }
}
