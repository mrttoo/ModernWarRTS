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
            Tank, AttackMove, Queue, Remove, SelectGroup, Rally, Route, Undo, Reinforce,
            Hold, Patrol, Extend, Escort, Ship, Camera, Overview, Sail, Finish, AutoOn, AutoWait, AutoOff, AutoAdd, AutoEnd, AutoMove, Infantry, AutoQuantity
        }
        static readonly Drill[][] Lessons={
            new[]{Drill.Infantry,Drill.Move,Drill.Capture,Drill.Finish},
            new[]{Drill.Tank,Drill.AttackMove,Drill.Queue,Drill.Remove,Drill.SelectGroup,Drill.Finish},
            new[]{Drill.Base,Drill.Rally,Drill.Route,Drill.Undo,Drill.Reinforce,Drill.AutoOn,Drill.AutoAdd,
                Drill.AutoQuantity,Drill.Production,Drill.AutoWait,Drill.AutoMove,Drill.AutoOff,Drill.AutoEnd,Drill.Finish},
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
            lessonInput=LessonInput.None;
            lessonMotion=default;
            lessonRetryUntil=0;
            lessonStarted=Time.unscaledTime;
            lessonBaseKey=lessonUnitKey=lessonRecall=-1;
        }
        void RememberLesson()
        {
            if(PreviewAllStages||testing||InStory||strategy.Survival||strategy.mission>=Lessons.Length)return;
            PlayerPrefs.SetInt(BunkoonSteam.Key(LessonKey),PlayerPrefs.GetInt(BunkoonSteam.Key(LessonKey),0)|(1<<strategy.mission));
            PlayerPrefs.Save();
        }
        void BeginTutorial()
        {
            CancelGesture();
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
        void EndLesson()=>EndLesson(false);
        void EndLesson(bool interrupted)
        {
            if(LessonIndex==0&&LessonAction!=Drill.Finish)EndPierGuide(interrupted);
            CancelGesture();
            sound.SilenceRadio();
            if(!interrupted)RememberLesson();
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
            if(LessonAction==Drill.Infantry&&pierGuide)BunkoonSteam.Mark(Milestone.GUIDE_SELECT);
            if(LessonAction==Drill.Move)
            {
                if(pierGuide)BunkoonSteam.Mark(Milestone.GUIDE_MOVE);
                // A valid player order releases the initial planning pause.
                if(ordersOnly)ToggleOrders();
            }
            lessonStep++;
            lessonRetryUntil=0;
            lessonStarted=Time.unscaledTime;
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
                    var training=lessonHome.production.Find(job=>job.kind==Kind.Infantry);
                    if(training==null)return false;
                    // F1 can resume training with an automatically reserved squad already in line.
                    training.completed??=ProductionReady;
                    pauseAfterTraining=ordersOnly&&LessonAction==Drill.Recruit;
                    return true;
                case Drill.AutoOn:return lessonHome.autoProduction.IndexOf(Kind.Heli)>=0;
                case Drill.AutoAdd:return lessonHome.autoProduction.IndexOf(Kind.Infantry)>=0;
                case Drill.AutoQuantity:return lessonHome.autoProduction.Quantity(Kind.Infantry)>=2;
                case Drill.AutoWait:
                    if(!lessonHome.production.Exists(job=>job.kind==Kind.Heli))return false;
                    if(!ordersOnly)ToggleOrders();
                    return true;
                case Drill.AutoMove:return lessonHome.autoProduction.IndexOf(Kind.Infantry)>=0&&
                    lessonHome.autoProduction.IndexOf(Kind.Infantry)<lessonHome.autoProduction.IndexOf(Kind.Heli);
                case Drill.AutoOff:return lessonHome.autoProduction.IndexOf(Kind.Heli)<0;
                case Drill.AutoEnd:return lessonHome.autoProduction.IndexOf(Kind.Infantry)<0;
                case Drill.Production:return lessonUnit?.hp>0;
                case Drill.BindUnit:
                    if(activeControlGroup<1||activeControlGroup==lessonBaseKey||squad?.team!=LocalSide||
                        squad.kind!=Kind.Infantry||controlGroups[activeControlGroup]?.Contains(squad)!=true)return false;
                    lessonUnit=squad;lessonUnitKey=activeControlGroup;
                    return true;
                case Drill.RecallBase:return ShowProduction&&workshop==lessonHome&&
                    (lessonBaseKey<0||lessonRecall==lessonBaseKey||baseGroups[lessonBaseKey]?.Contains(lessonHome)!=true);
                case Drill.Upgrade:return lessonHome.Upgrading||lessonHome.tier>1;
                case Drill.RecallUnit:return squad?.team==LocalSide&&squad.kind==Kind.Infantry&&
                    (lessonUnitKey<0||lessonRecall==lessonUnitKey);
                case Drill.Infantry:
                    if(squad?.team!=LocalSide||!squad.CanCapture||squad.hp<=0)return false;
                    lessonUnit=squad;
                    return true;
                case Drill.Move:return lessonUnit?.goal==lessonGoal.tile||lessonGoal.team==LocalSide;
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
                case Drill.SelectGroup:return pickedUnits.Count>=2&&squad?.team==LocalSide;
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
        void LessonOutline(Rect rect,float alpha=1)
        {
            var ink=Color.Lerp(Amber,White,.3f+.3f*Sin(Time.unscaledTime*5));
            ink.a=alpha;
            float x=rect.x-3,y=rect.y-3,w=rect.width+6,h=rect.height+6;
            ui.Fill(R(x,y,w,3),ink);ui.Fill(R(x,y+h-3,w,3),ink);
            ui.Fill(R(x,y,3,h),ink);ui.Fill(R(x+w-3,y,3,h),ink);
        }
        void GuideUnit(Kind kind,LessonInput input=LessonInput.Tap)
        {
            var u=lessonUnit?.kind==kind&&lessonUnit.hp>0?lessonUnit:
                strategy.Units.Find(v=>v.team==LocalSide&&v.kind==kind&&v.hp>0);
            if(u==null)return;
            var p=view.StrategyPoint(ui,u);
            if(OnBoard(p))PointAt(Mid(p.x,p.y,42,38),input);
            else PointAt(OverviewKey);
        }
        void GuideBase(StrategyBase site)
        {
            var tag=StrategyTag(site);
            PointAt(OnBoard(tag.center)?tag:OverviewKey);
        }
        void GuideDrag(StrategyUnit unit,Rect destination)
        {
            if(unit==null)return;
            var from=view.StrategyPoint(ui,unit);
            if(!OnBoard(from)||!OnBoard(destination.center)){PointAt(OverviewKey);return;}
            lessonInput=LessonInput.Drag;
            lessonFrom=from;
            lessonTo=destination.center;
            lessonTarget=destination;
        }
        void GuideCell(LessonInput input,bool second=false)
        {
            bool sea=LessonAction==Drill.Sail;
            bool rally=LessonAction==Drill.Rally||LessonAction==Drill.Route;
            if(rally&&(!ShowProduction||workshop!=lessonHome)){GuideBase(lessonHome);return;}
            if(!rally&&squad!=lessonUnit){GuideUnit(sea?Kind.Frigate:Kind.Tank);return;}
            var origin=rally?lessonHome.tile:lessonUnit?.Location;
            if(origin==null)return;
            var previous=rally?lessonHome.rallyPoint:lessonUnit.goal;
            var example=strategy.Tile(sea||second?9:7,sea?1:8);
            bool Usable(StrategyTile tile)
            {
                if(tile==null||tile==origin||tile.site!=null||tile.sea!=sea||second&&tile==previous)return false;
                if(second&&lessonUnit?.patrolRoute?.Contains(tile)==true)return false;
                var point=view.OnScreen(ui,tile.center);
                return TargetAt(point,out var hit)==tile&&hit==null;
            }
            if(!Usable(example))
            {
                example=null;
                int nearest=int.MaxValue;
                foreach(var tile in strategy.Tiles)
                {
                    int distance=tile.Distance(origin);
                    if(distance>=nearest||!Usable(tile))continue;
                    nearest=distance;
                    example=tile;
                }
            }
            if(example==null){PointAt(OverviewKey);return;}
            var p=view.OnScreen(ui,example.center);
            var target=Mid(p.x,p.y,40,36);
            if(input==LessonInput.Drag)GuideDrag(lessonUnit,target);
            else PointAt(target,input);
        }
        void CampaignTutorial()
        {
            if(!tutorialActive)return;
            if(!pressed&&LessonIndex==0&&LessonAction!=Drill.Finish&&lessonGoal.team!=LocalSide)
            {
                // F1 may reopen mid-battle, or the highlighted squad may be lost en route.
                if(!strategy.Units.Exists(u=>u.team==LocalSide&&u.CanCapture&&u.hp>0))
                {EndLesson(true);return;}
                if(lessonStep>0&&(lessonUnit==null||lessonUnit.hp<=0||!strategy.Units.Contains(lessonUnit)))
                {
                    lessonStep=0;
                    lessonUnit=null;
                    lessonStarted=Time.unscaledTime;
                    TrainingRadio();
                }
            }
            if(!pressed&&LessonDone())NextLessonStep();
            lessonInput=LessonInput.None;
            lessonTarget=default;
            var rect=TutorialRect;
            string title,detail;
            string shortcut=null;
            System.Action perform=null;
            int suggested=lessonBaseKey==2?3:2;
            bool hasHomeKey=lessonBaseKey>0&&baseGroups[lessonBaseKey]?.Contains(lessonHome)==true;
            switch(LessonAction)
            {
                case Drill.Base:
                    title=GameText.T("파란 기지 이름표를 클릭하세요");
                    detail=GameText.T("기지마다 골드가 따로 쌓입니다. 먼저 ")+GameText.T(lessonHome.name)+GameText.T("을 선택해 보세요.");
                    GuideBase(lessonHome);break;
                case Drill.BindBase:
                    title=GameText.T("기지를 Ctrl + 1로 등록하세요");
                    detail=GameText.T("Ctrl을 누른 채 숫자를 누르세요. 1~9 중 편한 번호를 써도 됩니다.");
                    if(!ShowProduction)GuideBase(lessonHome);
                    else {shortcut="Ctrl + 1";perform=()=>AssignControlGroup(1);}
                    break;
                case Drill.Recruit:
                    title=GameText.T("보병 분대 생산을 예약하세요");
                    detail=GameText.T("오른쪽 보병 카드를 클릭하세요. 골드 100과 인구 2가 필요합니다.");
                    LessonOutline(PopulationRect);
                    if(ShowProduction&&workshop==lessonHome)PointAt(StrategyShopKey(0));else GuideBase(lessonHome);
                    break;
                case Drill.Production:
                    if(!lessonHome.production.Exists(job=>job.kind==Kind.Infantry))
                    {
                        title=GameText.T("보병 분대를 다시 예약하세요");
                        detail=GameText.T("예약을 취소하면 골드와 인구가 돌아옵니다. 보병 카드로 다시 시작하세요.");
                        if(ShowProduction&&workshop==lessonHome)PointAt(StrategyShopKey(0));else GuideBase(lessonHome);
                    }
                    else
                    {
                        title=ordersOnly?GameText.T("전투를 시작해 보병을 생산하세요"):GameText.T("보병이 출격할 때까지 기다리세요");
                        detail=ordersOnly?GameText.T("스페이스 키로 시간을 진행하세요. 기지마다 최대 5개까지 예약됩니다."):
                            GameText.T("보병은 3초가 걸립니다. 목록에서 생산 중이거나 대기 중인 카드를 누르면 전액 환불됩니다.");
                        if(ordersOnly)PointAt(StrategyRunKey);
                        else if(ShowProduction&&workshop==lessonHome)PointAt(ProductionSlot(0),LessonInput.None);
                    }
                    break;
                case Drill.BindUnit:
                    title=GameText.F($"새 보병을 Ctrl + {suggested}로 등록하세요");
                    detail=GameText.T("기지와 다른 번호를 쓰세요. 숫자키를 두 번 누르면 카메라도 이동합니다.");
                    if(squad?.kind!=Kind.Infantry||squad.team!=LocalSide)GuideUnit(Kind.Infantry);
                    else {shortcut=$"Ctrl + {suggested}";perform=()=>AssignControlGroup(suggested);}
                    break;
                case Drill.RecallBase:
                    title=hasHomeKey?GameText.F($"{lessonBaseKey}번 키로 기지를 다시 선택하세요"):GameText.T(lessonHome.name)+GameText.T("을 다시 선택하세요");
                    detail=hasHomeKey?GameText.T("왼쪽 위의 등록된 번호를 클릭해도 기지 생산 창이 열립니다."):GameText.T("파란 기지 이름표를 클릭해 생산 창을 여세요.");
                    if(hasHomeKey)PointAt(GroupSlot(lessonBaseKey));else GuideBase(lessonHome);
                    break;
                case Drill.Upgrade:
                    title=GameText.T("생산 창에서 기지를 업그레이드하세요");
                    detail=GameText.T("T2 업그레이드는 전투 시간 6초가 걸립니다. 완료되면 인구 한도가 8 늘어납니다.");
                    if(ShowProduction&&workshop==lessonHome)PointAt(UpgradeKey);else GuideBase(lessonHome);
                    break;
                case Drill.Infantry:
                    title=GameText.T("보병을 선택하세요");
                    detail=GameText.T("지상 부대 중 보병만 기지를 점령할 수 있습니다.");
                    GuideUnit(Kind.Infantry);break;
                case Drill.RecallUnit:
                    title=lessonUnitKey>0?GameText.F($"{lessonUnitKey}번 키로 보병을 선택하세요"):GameText.T("보병을 선택하세요");
                    detail=GameText.T("지상 부대 중 보병만 기지를 점령할 수 있습니다.");
                    if(lessonUnitKey>0)PointAt(GroupSlot(lessonUnitKey));else GuideUnit(Kind.Infantry);break;
                case Drill.Move:
                    title=GameText.T("보병을 기지 이름표까지 드래그하세요");
                    detail=GameText.T("보병을 누른 채 점선을 따라가 노란 테두리 안에서 놓으세요. 목표를 우클릭해도 됩니다.");
                    if(squad?.team==LocalSide&&squad.CanCapture)GuideDrag(squad,StrategyTag(lessonGoal));
                    else GuideUnit(Kind.Infantry);
                    break;
                case Drill.Run:
                    title=GameText.T("전투 시작을 누르세요");
                    detail=GameText.T("지금까지 내린 명령이 실행됩니다. 스페이스바로 멈추고 다시 지휘할 수 있습니다.");
                    PointAt(StrategyRunKey);break;
                case Drill.Capture:
                    bool capturing=lessonGoal.captor==LocalSide&&lessonGoal.held>0;
                    title=GameText.T(lessonGoal.name)+"   ·   "+(capturing?
                        GameText.T("점령 중")+" "+FloorToInt(100*lessonGoal.capture)+"%":GameText.T("기지로 이동 중"));
                    detail=ordersOnly?GameText.T("전투 재개를 눌러 주세요. 보병이 도착하면 점령이 시작됩니다."):
                        GameText.T("도착 후 3초 동안 적이 없으면 자동으로 점령합니다.");
                    if(ordersOnly)PointAt(StrategyRunKey);else PointAt(StrategyTag(lessonGoal),LessonInput.None);
                    break;
                case Drill.Tank:
                    title=GameText.T("아군 전차를 클릭하세요");
                    detail=GameText.T("전차는 보병보다 튼튼합니다. 먼저 이동시켜 보병이 지나갈 길을 확보하세요.");
                    GuideUnit(Kind.Tank);break;
                case Drill.AttackMove:
                    title=GameText.T("A를 누른 뒤 빈 육지 칸을 클릭하세요");
                    detail=GameText.T("공격 이동 중에는 적을 만나면 교전하고, 교전이 끝나면 전진을 계속합니다.");
                    if(squad!=lessonUnit)GuideUnit(Kind.Tank);
                    else if(CurrentPoint==PointCommand.AttackMove)GuideCell(LessonInput.Tap);
                    else PointAt(AttackMoveKey);
                    break;
                case Drill.Queue:
                    title=GameText.T("다른 육지 칸을 Shift + 우클릭하세요");
                    detail=GameText.T("현재 명령 뒤에 이동을 예약합니다. 점선과 번호로 순서를 확인하세요.");
                    GuideCell(LessonInput.ShiftRight,true);
                    break;
                case Drill.Remove:
                    title=GameText.T("추가한 지점을 다시 Shift + 우클릭하세요");
                    detail=GameText.T("그 지점의 예약만 사라집니다. Ctrl + S를 누르면 현재 명령만 남습니다.");
                    if(lessonUnit?.QueuedCount>0)
                    {
                        var mark=RouteMarkerPoint(lessonUnit.pending.Peek().waypoint);
                        if(squad!=lessonUnit)GuideUnit(Kind.Tank);
                        else if(OnBoard(mark))PointAt(Mid(mark.x,mark.y,36,36),LessonInput.ShiftRight);
                        else PointAt(OverviewKey);
                    }
                    break;
                case Drill.SelectGroup:
                    title=GameText.T("드래그로 여러 부대를 선택하세요");
                    detail=GameText.T("빈 곳에서 누른 채 아군 두 부대 이상을 사각형 안에 넣고 놓으세요.");
                    GuideGroup();
                    break;
                case Drill.Rally:
                    title=GameText.T("기지를 선택한 채 빈 육지를 우클릭하세요");
                    detail=GameText.T("이곳이 집결지입니다. 새로 생산한 부대가 자동으로 이곳을 향합니다.");
                    GuideCell(LessonInput.Right);
                    break;
                case Drill.Route:
                    title=GameText.T("두 번째 지점을 Shift + 우클릭하세요");
                    detail=GameText.T("경유지를 추가합니다. 아군을 마지막에 지정하면 호위하며 따라갑니다.");
                    GuideCell(LessonInput.ShiftRight,true);
                    break;
                case Drill.Undo:
                    title=GameText.T("Shift + S로 마지막 지점을 취소하세요");
                    detail=GameText.T("기지에서 Ctrl + S는 첫 지점만 남기고, S는 모든 집결지를 해제합니다.");
                    if(!ShowProduction||workshop!=lessonHome)GuideBase(lessonHome);
                    else {shortcut="Shift + S";perform=UndoProductionRally;}
                    break;
                case Drill.Reinforce:
                    title=GameText.T("보병 분대를 생산해 경로를 확인하세요");
                    detail=GameText.T("보병을 예약하세요. 생산이 끝나면 집결지로 자동 이동합니다.");
                    if(ShowProduction&&workshop==lessonHome)PointAt(StrategyShopKey(0));else GuideBase(lessonHome);
                    break;
                case Drill.AutoQuantity:
                    title=GameText.T("보병 카드의 + 버튼을 누르세요");
                    detail=GameText.T("한 차례에 생산할 수량을 조절합니다. 헬기 1기와 보병 2기를 순서대로 반복 생산합니다.");
                    if(ShowProduction&&workshop==lessonHome)PointAt(QuantityKey(StrategyShopKey(0),1));
                    else GuideBase(lessonHome);
                    break;
                case Drill.AutoMove:
                    title=GameText.T("보병 카드를 헬기 카드로 드래그하세요");
                    detail=GameText.T("보병을 1번으로 옮기세요. 드래그 중 바뀔 순서가 표시됩니다. 이미 예약한 헬기는 그대로 생산됩니다.");
                    if(!ShowProduction||workshop!=lessonHome){GuideBase(lessonHome);break;}
                    lessonInput=LessonInput.Drag;
                    lessonFrom=StrategyShopKey(0).center;
                    lessonTarget=StrategyShopKey(System.Array.IndexOf(Arsenal,Kind.Heli));
                    lessonTo=lessonTarget.center;
                    break;
                case Drill.AutoOn:
                case Drill.AutoAdd:
                case Drill.AutoOff:
                case Drill.AutoEnd:
                    bool infantry=LessonAction is Drill.AutoAdd or Drill.AutoEnd;
                    (title,detail)=LessonAction switch
                    {
                        Drill.AutoOn=>("헬기 카드를 우클릭하세요",
                            "이 기지에서 헬기를 반복 생산합니다. 보병이 출격하고 업그레이드 비용까지 모이면 자동으로 예약됩니다."),
                        Drill.AutoAdd=>("보병 카드도 우클릭하세요",
                            "헬기 1번, 보병 2번 순서로 반복합니다. 다음 병종의 자금이 부족하면 그 차례에서 기다립니다."),
                        Drill.AutoOff=>("헬기 카드를 다시 우클릭하세요",
                            "노란 화살표는 다음 차례입니다. 헬기만 목록에서 빼도 이미 예약한 헬기는 생산됩니다."),
                        _=>("보병 카드를 다시 우클릭하세요",
                            "마지막 병종을 빼면 자동생산이 멈춥니다. 다시 추가한 병종은 맨 뒤로 갑니다.")
                    };
                    title=GameText.T(title);
                    detail=GameText.T(detail);
                    if(ShowProduction&&workshop==lessonHome)
                    {
                        var card=StrategyShopKey(System.Array.IndexOf(Arsenal,infantry?Kind.Infantry:Kind.Heli));
                        PointAt(card,LessonInput.Right);
                        lessonFrom.x=card.x+44;
                    }
                    else GuideBase(lessonHome);
                    break;
                case Drill.AutoWait:
                    title=GameText.T("헬기 자동생산을 확인하세요");
                    detail=GameText.T("자금과 인구가 충분해지면 한 기씩 생산합니다. 노란 자동생산 표시를 확인하세요.");
                    if(ordersOnly)PointAt(StrategyRunKey);
                    else PointAt(StrategyShopKey(System.Array.IndexOf(Arsenal,Kind.Heli)),LessonInput.None);
                    break;
                case Drill.Hold:
                    title=GameText.T("H를 눌러 전차의 위치를 고수하세요");
                    detail=GameText.T("사거리 안의 적만 공격합니다. 도망가는 적을 뒤쫓지 않습니다.");
                    if(squad==lessonUnit)PointAt(HoldPositionKey);else GuideUnit(Kind.Tank);
                    break;
                case Drill.Patrol:
                    title=GameText.T("P를 누르고 빈 육지 칸을 클릭하세요");
                    detail=GameText.T("전차가 출발지와 지정 지점 사이를 순찰하며 적과 교전합니다.");
                    if(squad!=lessonUnit)GuideUnit(Kind.Tank);
                    else if(TargetingPatrol)GuideCell(LessonInput.Tap);
                    else PointAt(PatrolKey);
                    break;
                case Drill.Extend:
                    title=GameText.T("다른 육지 칸을 Shift + 왼쪽 클릭하세요");
                    detail=GameText.T("순찰 경로에 지점이 하나 더 생깁니다. Shift + 우클릭으로 지울 수 있습니다.");
                    GuideCell(LessonInput.ShiftTap,true);
                    break;
                case Drill.Escort:
                    title=GameText.T("전차를 선택한 채 아군 보병을 우클릭하세요");
                    detail=GameText.T("전차가 순찰을 끝내고 보병을 따라다니며 적을 공격합니다.");
                    if(squad==lessonUnit)GuideUnit(Kind.Infantry,LessonInput.Right);else GuideUnit(Kind.Tank);
                    break;
                case Drill.Ship:
                    title=GameText.T("바다 위 아군 호위함을 선택하세요");
                    detail=GameText.T("함선은 바다에서 이동하며 해안 가까이에 있는 지상군도 지원합니다.");
                    GuideUnit(Kind.Frigate);break;
                case Drill.Camera:
                    title=GameText.T("C를 눌러 함선 시점으로 전환하세요");
                    detail=GameText.T("선택한 함선 뒤에서 전장을 봅니다. 상단의 함선뷰 버튼으로도 전환됩니다.");
                    PointAt(CameraKey);break;
                case Drill.Overview:
                    title=GameText.T("C를 다시 눌러 쿼터뷰로 돌아오세요");
                    detail=GameText.T("여러 부대를 함께 지휘할 때는 전체 전장이 보이는 시점이 편리합니다.");
                    PointAt(CameraKey);break;
                case Drill.Sail:
                    title=GameText.T("호위함을 바다 칸까지 드래그하세요");
                    detail=GameText.T("해안을 따라 이동해 보병의 상륙을 도우세요. 기지 점령은 보병의 임무입니다.");
                    GuideCell(LessonInput.Drag);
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
            var key=R(x+504,y+43,121,57);
            if(shortcut!=null)PointAt(key);
            else if(done)PointAt(NextLessonKey);
            DimLessonBackground();
            ui.Panel(rect,Skin.Panel);
            ui.Hit(rect,()=>{});
            ui.Photo(R(x+12,y+21,91,91),view.Commander());
            ui.Label(R(x+115,y+10,506,24),GameText.F($"한도윤 중장    /    {GameText.T(LessonTitles[LessonIndex])}    {lessonStep+1} / {total}"),16,Aqua,TextAnchor.MiddleLeft);
            float textWidth=shortcut==null?514:380;
            ui.Label(R(x+115,y+36,textWidth,37),title,24,done?Aqua:Amber,TextAnchor.MiddleLeft);
            ui.Label(R(x+115,y+74,textWidth,47),detail,17,White,TextAnchor.UpperLeft,true);
            if(shortcut!=null)ui.Button(key,shortcut,perform,Skin.Gold,20,Navy);
            float width=512f/total;
            for(int i=0;i<total;i++)ui.Fill(R(x+115+i*width,y+127,width-4,4),i<=lessonStep?Aqua:Hex(0x344F73));
            if(!done)ui.Button(SkipLessonKey,GameText.T("안내 종료"),EndLesson,Skin.Card,16);
            else ui.Button(NextLessonKey,GameText.T("확인"),NextLessonStep,Skin.Gold,17,Navy);
            if(lessonTarget.width>0&&(LessonAction!=Drill.SelectGroup||lessonInput!=LessonInput.Drag))
                LessonOutline(lessonTarget,SmoothStep(0,1,(lessonMotion.progress-.75f)*4));
            DrawLessonGesture();
        }
    }
}
