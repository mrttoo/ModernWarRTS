using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Coast
{
    public sealed partial class CoastGame
    {
        StrategyMatch strategy;
        StrategyBase workshop;
        StrategyUnit strategyDrag;
        StrategyBase dragBase;
        StrategyUnit squad=>pickedUnits.Count>0?pickedUnits[0]:null;
        bool strategyPaused,strategyFast,ordersOnly,briefing;
        const string MissionKey="CoastCampaignOperation", ClearKey="CoastCampaignCleared";
        const string CampaignLevelKey="CoastCampaignLevel";
        const string EvacuationPreference="CoastAutoEvacuation";
        bool CanSetEvacuation=>strategy.StrikesEnabled&&(!RemotePlayer||lan.SupportsAutoEvacuation);
        void ApplyEvacuation(bool enabled)
        {
            strategy.SetAutoEvacuation(LocalSide,enabled);
            if(RemotePlayer)lan.SetAutoEvacuation(enabled);
        }
        void ToggleEvacuation()
        {
            if(!CanCommand||!CanSetEvacuation)return;
            bool enabled=!strategy.AutoEvacuation(LocalSide);
            ApplyEvacuation(enabled);
            if(testing)return;
            PlayerPrefs.SetInt(BunkoonSteam.Key(EvacuationPreference),enabled?1:0);
            PlayerPrefs.Save();
        }
        int campaignLevel=StrategyMatch.StandardDifficulty;
        int clearedMissions;
        readonly int[] bestLevels=new int[TheaterOperation.All.Length];
        static string BestLevelKey(int index)=>BunkoonSteam.Key(CampaignLevelKey+".Best."+index);
        int SuggestedLevel(int index)=>Mathf.Min(bestLevels[index]+1,StrategyMatch.MaxDifficulty);
        readonly int[] clearTicks=new int[StrategyMatch.MaxDifficulty];
        bool newTimeRecord;
        int previousClearTicks;
        static string ClearTimeKey(string scope,int level)=>scope+".ClearTicks."+level;

        string CampaignTimeScope=>InStory?null:testing?testCampaignTimeKey:BestLevelKey(strategy.mission);

        // Refresh on entering a selection screen, not on every UI frame.
        void ReadClearTimes(string scope)
        {
            for(int i=0;i<clearTicks.Length;i++)
            {
                int ticks=InStory?BunkoonSteam.Progress.StoryTime(chapter,i+1):
                    scope!=null?PlayerPrefs.GetInt(ClearTimeKey(scope,i+1),0):0;
                clearTicks[i]=Mathf.Max(0,ticks);
            }
        }

        // Compare simulation ticks, never the rounded HUD clock or real elapsed time.
        // The existing victory save commits the time together with the difficulty.
        void ResolveClearTimes(int level,string scope)
        {
            ReadClearTimes(scope);
            int slot=level-1;
            previousClearTicks=clearTicks[slot];
            int elapsed=strategy.Ticks;
            newTimeRecord=strategy.Won&&elapsed>0&&(previousClearTicks==0||elapsed<previousClearTicks);
            if(!newTimeRecord)return;
            clearTicks[slot]=elapsed;
            if(InStory)BunkoonSteam.Progress.SetStoryTime(chapter,level,elapsed);
            else if(scope!=null)PlayerPrefs.SetInt(ClearTimeKey(scope,level),elapsed);
        }
        bool WonMission(int index)=>(clearedMissions&(1<<index))!=0;
        int NextMission=>Mathf.Min(strategy.mission+1,TheaterOperation.All.Length-1);
        bool CanChangeCampaignLevel=>strategy?.Finished==true&&!strategy.Survival&&(!InStory||CanPlay(chapter))&&
            (strategy.Won?strategy.CampaignLevel<StrategyMatch.MaxDifficulty:strategy.CampaignLevel>1);
        int CampaignRetryLevel=>strategy.CampaignLevel+(strategy.Won?1:-1);
        void OpenCampaign()
        {
            BunkoonSteam.Mark(Milestone.CAMPAIGN_OPEN);
            clearedMissions=testing?0:PlayerPrefs.GetInt(BunkoonSteam.Key(ClearKey),0);
            // Older saves have clear flags but no reliable per-operation difficulty.
            if(!testing)for(int i=0;i<bestLevels.Length;i++)
                bestLevels[i]=WonMission(i)?Mathf.Clamp(PlayerPrefs.GetInt(BestLevelKey(i),1),1,StrategyMatch.MaxDifficulty):0;
            BriefMission(testing?0:PlayerPrefs.GetInt(BunkoonSteam.Key(MissionKey),0));
        }
        void BriefMission(int index)
        {
            if(InStory){BriefStory(chapter);return;}
            briefing=true;
            StartStrategy(Mathf.Clamp(index,0,TheaterOperation.All.Length-1));
            if(strategy.mission==0)BunkoonSteam.Mark(Milestone.M1_BRIEF);
            campaignLevel=SuggestedLevel(strategy.mission);
            tutorialEnabled=!testing&&strategy.mission<Lessons.Length&&
                (PlayerPrefs.GetInt(BunkoonSteam.Key(LessonKey),0)&(1<<strategy.mission))==0;
            sound.Brief();
            sound.Transmit("Brief"+(strategy.mission+1).ToString("00"),StageAudio.Priority.Guide,delay:.45f);
        }
        void AcceptMission()
        {
            if(InStory&&!CanPlay(chapter)){LeaveStrategy();return;}
            TrackMissionStart();
            if(strategy.Ticks==0)strategy.SetCampaignLevel(campaignLevel);
            briefing=false;
            sound.SilenceRadio();
            OverviewMap();
            view.StrategyCamera(ui,CampaignArea);
            if(InStory&&!PreviewAllStages)
            {
                BunkoonSteam.Progress.storyActiveMission=chapter;
                SaveProgress();
                SaveStoryBattle();
            }
            else if(!testing&&!PreviewAllStages)
            {
                PlayerPrefs.SetInt(BunkoonSteam.Key(MissionKey),strategy.mission);
                PlayerPrefs.Save();
            }
            sound.Beacon(false);
            if(tutorialEnabled)BeginTutorial();
            else
            {
                RememberLesson();
                sound.Transmit("Orders",StageAudio.Priority.Selection,delay:.25f);
            }
        }
        void RepeatMission()
        {
            int level=strategy.CampaignLevel;
            bool retry=InStory||!strategy.Won;
            BriefMission(strategy.mission);
            if(retry)campaignLevel=level;
        }

        void RetryCampaignAtNewLevel()
        {
            if(!CanChangeCampaignLevel)return;
            // Replay this result's level, independent of the best-clear recommendation.
            campaignLevel=CampaignRetryLevel;
            if(InStory)StartStoryChapter(chapter);
            else StartStrategy(strategy.mission);
            AcceptMission();
        }

        bool FriendlyShip(StrategyUnit unit)=>unit!=null&&unit.hp>0&&unit.team==LocalSide&&Rules.Sea(unit.kind);
        void TrackFleet()
        {
            var ship=FriendlyShip(squad)?squad:strategy.Units.Find(FriendlyShip);
            view.FollowShip(ship);
            if(ship==null)Notice(GameText.T("아군 함선이 없어 쿼터뷰로 전환합니다."));
        }
        void ToggleView()
        {
            CancelGesture();
            if(view.ShipView)view.FollowShip(null);
            else TrackFleet();
        }

        void StartStrategy(int index,StrategyMatch match=null)
        {
            TrackMissionEnd();
            resultBestLevel=0;
            newRecord=false;
            newTimeRecord=timeAwardPlayed=false;
            previousClearTicks=0;
            lastCountdownSecond=0;
            recordShownAt=-1;
            ResetTutorial();
            CancelGesture();
            ResetControlGroups();
            front=Front.None;
            toast=null;
            accumulator=0;
            strategyPaused=strategyFast=false;
            produceAll=true;
            ordersOnly=true;
            ReleaseRadar();
            nukePanel=default;
            showRadar=true;
            strategy=match??new StrategyMatch(true,index);
            // Resumed chapters and direct retries can skip the selection screen.
            if(!strategy.Survival)ReadClearTimes(CampaignTimeScope);
            else if(lan==null)ReadClearTimes(TrainingBestKey);
            if(!testing&&CanSetEvacuation&&PlayerPrefs.GetInt(BunkoonSteam.Key(EvacuationPreference),0)==1)
                ApplyEvacuation(true);
            firstContact=false;
            ownedSites.Clear();
            foreach(var site in strategy.Bases)if(site.team==LocalSide)ownedSites.Add(site);
            workshop=strategy.Bases.Find(b=>b.team==LocalSide);
            ClearCommand();
            baseSelected=workshop!=null;
            tags.Clear();
            lastTap=null;pinching=false;
            radarAlerts=new RadarAlert[strategy.Tiles.Length];
            strategy.LocalUnderAttack+=AlertRadar;
            strategy.Captured+=OnCapture;
            strategy.Upgraded+=OnBaseUpgraded;
            strategy.Fired+=OnStrategyShot;
            view.StartStrategy(strategy);
            view.StrategyCamera(ui,CampaignArea);
            sound.Plan(8+strategy.Region*5);
        }
        void LeaveStrategy()
        {
            TrackMissionEnd();
            SaveStoryBattle();
            bool story=InStory;
            chapter=0;
            ResetTutorial();
            CloseLan();
            ReleaseRadar();
            confirmExit=false;
            sessionFailure=null;
            sound.SetPaused(false);
            CancelGesture();ClearCommand();
            ResetControlGroups();
            strategy=null;workshop=null;briefing=false;
            ownedSites.Clear();
            radarAlerts=null;
            view.EndStrategy();
            OpenFront(story?Front.Chapters:Front.Title);
        }
        void OnCapture(StrategyBase site)
        {
            TrackCapture(site);
            bool lost=ownedSites.Remove(site);
            if(site.team==LocalSide)ownedSites.Add(site);
            if(site.team!=LocalSide)
            {
                foreach(var sites in baseGroups)sites?.Remove(site);
                if(baseSelected&&workshop==site)ClearCommand();
            }
            if(workshop?.team!=LocalSide)workshop=strategy.Bases.Find(b=>b.team==LocalSide);
            if(dragBase==site&&site.team!=LocalSide)CancelGesture();
            if(!tutorialActive&&!SurvivalOver)
            {
                if(site.team==LocalSide)sound.Transmit("Secured",StageAudio.Priority.Critical,2);
                else if(lost)sound.Transmit("Lost",StageAudio.Priority.Critical);
                else if(EnemySide(site.team)&&strategy.Visible(site.tile))
                    sound.Transmit("EnemyCapture",StageAudio.Priority.Alert,cooldown:12);
            }
            if(EnemySide(site.team)&&!strategy.Visible(site.tile))return;
            sound.Beacon(EnemySide(site.team));
            Notice(GameText.T(site.name)+(site.team==LocalSide?GameText.T(" 점령 완료  ·  새 기지에서 생산할 수 있습니다."):GameText.T("  ·  적군이 기지를 점령했습니다.")));
        }
        void OnStrategyShot(StrategyUnit u)
        {
            if(!strategy.Spotted(u))return;
            if(!firstContact&&EnemySide(u.team)&&!tutorialActive&&!SurvivalOver)
            {
                firstContact=true;
                sound.Transmit("Contact",StageAudio.Priority.Report,2);
            }
        }
        int StrategyRate=>strategyFast?2:1;

        void AdvanceStrategy(float dt)
        {
            if(strategy.Survival){AdvanceSurvival(dt);return;}
            if(briefing||ordersOnly||strategyPaused||strategy.Finished||confirmDisband)return;
            accumulator+=Mathf.Min(dt,.15f)*StrategyRate;
            while(accumulator>=1f/Battle.Hz&&!strategy.Finished&&!ordersOnly)
            {
                accumulator-=1f/Battle.Hz;
                strategy.Tick();
            }
            if(EnemySide(squad?.team)&&!strategy.Spotted(squad))ClearCommand();
            pickedUnits.RemoveAll(u=>u.hp<=0);
            pickedBases.RemoveAll(b=>b.team!=LocalSide);
            if(group==Selection.Armies&&squad==null||group==Selection.Bases&&pickedBases.Count==0)ClearCommand();
            if(InStory&&strategy.Ticks>=nextStorySave&&!strategy.Finished)SaveStoryBattle();
            if(strategy.Finished)
            {
                TrackMissionEnd();
                SaveCampaignResult();
                CancelGesture();
                sound.Result(strategy.Won);
                toast=null;
            }
        }
        void SaveCampaignResult()
        {
            // Clearing a late story chapter in preview must not credit all earlier chapters.
            if(PreviewAllStages)return;
            if(!InStory||CanPlay(chapter))
                ResolveClearTimes(strategy.CampaignLevel,CampaignTimeScope);
            if(strategy.Won)
                SetVictoryRecord(strategy.CampaignLevel,InStory?BunkoonSteam.Progress.BestStoryLevel(chapter):bestLevels[strategy.mission]);
            if(InStory){FinishStory();return;}
            if(!strategy.Won)return;
            int index=strategy.mission;
            bestLevels[index]=Mathf.Max(bestLevels[index],strategy.CampaignLevel);
            clearedMissions|=1<<index;
            if(testing)return;
            PlayerPrefs.SetInt(BestLevelKey(index),bestLevels[index]);
            PlayerPrefs.SetInt(BunkoonSteam.Key(ClearKey),clearedMissions);
            PlayerPrefs.SetInt(BunkoonSteam.Key(MissionKey),NextMission);
            PlayerPrefs.Save();
        }
        void ToggleStrategyPause()
        {
            if(strategy.Finished||SurvivalOver)return;
            confirmExit=false;
            CancelGesture();
            strategyPaused=!strategyPaused;
            if(strategyPaused)SaveStoryBattle();
            if(lan==null)
            {
                sound.SetPaused(strategyPaused||ordersOnly);
                sound.PauseRadio(strategyPaused);
            }
        }
        void ToggleOrders()
        {
            if(strategy.Finished||strategyPaused||lan!=null||SurvivalOver)return;
            ordersOnly=!ordersOnly;
            toast=null;
            sound.SetPaused(ordersOnly);
            if(!ordersOnly&&strategy.Ticks==0)
            {
                sound.Launch();
                if(!tutorialActive)sound.Transmit("Launch",StageAudio.Priority.Alert,2,delay:.2f);
            }
        }
        void StrategyBack()
        {
            if(confirmExit)confirmExit=false;
            else if(SurvivalOver)ExitSurvival();
            else if(confirmDisband)confirmDisband=false;
            else if(briefing)LeaveStrategy();
            else if(strategy.Finished)RepeatMission();
            else if(!strategyPaused&&(squad!=null||group!=Selection.None||pressed)){CancelGesture();ClearCommand();}
            else ToggleStrategyPause();
        }
        void SelectBase(StrategyBase b)
        {
            if(b?.team!=LocalSide)return;
            workshop=b;
            if(view.CampaignZoom>1&&!CampaignArea.Contains(view.OnScreen(ui,b.tile.center)))view.CenterMap(b.tile.center);
            ClearCommand();
            baseSelected=true;
            toast=null;
            sound.SelectCard();
            SelectionRadio();
        }
        void UpgradeBase()
        {
            string error=strategy.UpgradeCheck(workshop,LocalSide);
            if(error!=null){Notice(error);sound.Beacon(true);OrderRadio("Denied");return;}
            bool maximum=unitClick==UnitClick.SameKind&&strategy.UpgradeQueuesEnabled;
            if(RemotePlayer){lan.Upgrade(workshop,maximum);OrderRadio("Received");return;}
            int balance=workshop.gold;
            if(!strategy.Upgrade(workshop,LocalSide,maximum))return;
            OrderRadio("Received");
            Notice(workshop.queuedUpgrades>0?GameText.F($"T{workshop.PlannedTier} 업그레이드 예약   ·   {balance-workshop.gold} G"):
                ordersOnly?GameText.T("전투를 시작하면 업그레이드가 진행됩니다."):
                $"{GameText.T(workshop.name)}   ·   T{workshop.tier+1}  {GameText.T("업그레이드 중")}"+
                GameText.F($"  {workshop.UpgradeSeconds:0.0}초"));
            sound.Purchase();
        }
        readonly List<StrategyBase> upgradePlan=new();
        void UpgradeSelectedBases()
        {
            if(!CanCommand||group!=Selection.Bases)return;
            bool maximum=unitClick==UnitClick.SameKind&&strategy.UpgradeQueuesEnabled;
            if(RemotePlayer){lan.UpgradeGroup(pickedBases,maximum);OrderRadio("Received");return;}
            if(strategy.UpgradeGroup(pickedBases,LocalSide,out var receipt,maximum)==0)return;
            OrderRadio("Received");
            Notice(GameText.Display(receipt));
            sound.Purchase();
        }
        // Use the modifier captured at mouse-down, even if Ctrl is released first.
        UpgradeCancel UpgradeUndoMode=>unitClick==UnitClick.SameKind?UpgradeCancel.Queued:UpgradeCancel.Last;
        void CancelSelectedUpgrades(UpgradeCancel mode=UpgradeCancel.All)
        {
            if(!CanCommand||group!=Selection.Bases)return;
            if(RemotePlayer){lan.CancelUpgradeGroup(pickedBases,mode);OrderRadio("Received");return;}
            if(strategy.CancelUpgradeGroup(pickedBases,LocalSide,out var receipt,mode)==0)return;
            Notice(GameText.Display(receipt));
            OrderRadio("CancelBuild");
            sound.Click();
        }
        void CancelBaseUpgrade(StrategyBase site,UpgradeCancel mode=UpgradeCancel.All)
        {
            if(!CanCommand||site?.team!=LocalSide||!site.Upgrading||
               !(ShowProduction&&workshop==site||group==Selection.Bases&&pickedBases.Contains(site)))return;
            if(RemotePlayer){lan.CancelUpgrade(site,mode);OrderRadio("Received");return;}
            int planned=site.PlannedTier;
            int refund=strategy.CancelUpgrade(site,LocalSide,mode);
            if(site.PlannedTier==planned)return;
            Notice(mode==UpgradeCancel.All?GameText.F($"업그레이드 취소   ·   {refund} G 환불"):
                GameText.Display(StrategyMatch.UpgradeCancelReceipt(mode,1,refund)));
            OrderRadio("CancelBuild");
            sound.Click();
        }
        void OnBaseUpgraded(StrategyBase site)
        {
            if(site.team!=LocalSide)return;
            OrderRadio("Upgrade");
            Notice(GameText.F($"{GameText.T(site.name)}   ·   T{site.tier}   ·   인구 한도 {strategy.Population(LocalSide).capacity}"));
        }
        void Recruit(Kind k)
        {
            if(!CanCommand||!ShowProduction)return;
            var site=workshop;
            if(unitClick!=UnitClick.Normal){RecruitGroup(k,site);return;}
            if(RemotePlayer){lan.Recruit(site,k,select:site.rallyPoint==null);OrderRadio("Received");return;}
            var job=strategy.QueueProduction(site,k,LocalSide);
            if(job==null){Notice(strategy.Error);sound.Beacon(true);OrderRadio("Denied");return;}
            OrderRadio("Queue");
            job.completed=ProductionReady;
            Notice(GameText.F($"{GameText.T(Rules.Name(k))} 예약   ·   {Rules.ProductionSeconds(k)}초   ·   ")+
                (strategy.WaitingForTier(site,k)?TierWaitLabel(k):ordersOnly?
                    GameText.T("전투를 시작하면 생산합니다."):GameText.F($"{site.production.Count}번째")));
            sound.Purchase();
        }
        void ProductionRadio(StrategyUnit unit)
        {
            if(!tutorialActive&&unit.team==LocalSide&&!SurvivalOver)
                sound.Transmit("Ready",StageAudio.Priority.Report,2,4);
        }
        void ProductionReady(StrategyBase site,StrategyUnit unit)
        {
            ProductionRadio(unit);
            TutorialRecruit(site,unit);
            if(!ShowProduction||workshop!=site)return;
            if(site.rallyPoint==null&&site.production.Count==0&&!pressed&&!TargetingPoint&&!confirmDisband)PickUnit(unit);
            Notice(GameText.F($"{GameText.T(Rules.Name(unit.kind))} 생산 완료")+(site.rallyPoint!=null&&unit.goal==null?GameText.T("   ·   출격 위치에서 대기합니다."):""));
            sound.Beacon(false);
        }
        bool produceAll=true;
        ProductionMode ProductionFor(bool ctrl,bool shift)=>ctrl?ProductionMode.Maximum:
            shift?ProductionMode.Five:produceAll?ProductionMode.PerBase:ProductionMode.One;
        ProductionMode PreviewMode=>ProductionFor(Keyboard.current?.ctrlKey.isPressed==true,
            Keyboard.current?.shiftKey.isPressed==true);
        readonly List<StrategyBase> soloSite=new(1);
        List<StrategyBase> SingleProductionSite(StrategyBase site)
        {
            soloSite.Clear();
            soloSite.Add(site);
            return soloSite;
        }
        void RecruitGroup(Kind kind,StrategyBase solo=null)
        {
            if(!CanCommand||solo==null&&group!=Selection.Bases)return;
            // Use modifiers captured on mouse down, even if released before the button.
            var mode=ProductionFor(unitClick==UnitClick.SameKind,unitClick==UnitClick.Toggle);
            var sites=solo==null?pickedBases:SingleProductionSite(solo);
            if(RemotePlayer){lan.RecruitGroup(sites,kind,mode);OrderRadio("Received");return;}
            System.Action<StrategyBase,StrategyUnit> ready=(_,unit)=>ProductionRadio(unit);
            if(solo!=null)ready=ProductionReady;
            int count=strategy.QueueGroupProduction(sites,kind,LocalSide,mode,out var message,ready);
            OrderRadio(count>0?"Queue":"Denied");
            Notice(message);
            if(count>0)sound.Purchase();else sound.Beacon(true);
        }
        static ProductionCancel CancellationFor(ProductionMode mode)=>mode switch
        {
            ProductionMode.Five=>ProductionCancel.Five,
            ProductionMode.Maximum=>ProductionCancel.All,
            _=>ProductionCancel.Single
        };
        void CancelProduction(StrategyBase site,int id)
        {
            if(!CanCommand||site?.team!=LocalSide||
               !(ShowProduction&&site==workshop||group==Selection.Bases&&pickedBases.Contains(site)))return;
            var mode=CancellationFor(ProductionFor(unitClick==UnitClick.SameKind,unitClick==UnitClick.Toggle));
            var sites=ShowProduction?SingleProductionSite(site):pickedBases;
            if(RemotePlayer){lan.CancelProductionGroup(sites,site,id,mode);OrderRadio("Received");return;}
            int count=strategy.CancelProductionGroup(sites,site,id,LocalSide,mode,out var message);
            if(count>0)OrderRadio("CancelBuild");
            Notice(message);
            if(count>0)sound.Click();else sound.Beacon(true);
        }
        void ArmHoldRally()
        {
            if(!CanCommand||!RallySelected)return;
            if(RemotePlayer&&!lan.SupportsRallyHold){Notice(GameText.T("생산 부대 위치 고수는 최신 버전의 호스트가 필요합니다."));return;}
            ArmPoint(PointCommand.Hold);
        }
        void HoldSquadPosition()
        {
            if(!CanCommand||squad?.team!=LocalSide)return;
            if(RemotePlayer&&!lan.SupportsHoldPosition){Notice(GameText.T("위치 고수는 최신 버전의 호스트가 필요합니다."));return;}
            CancelGesture();
            extendingPatrol=false;
            if(RemotePlayer)lan.HoldPosition(pickedUnits);
            else foreach(var u in pickedUnits)strategy.HoldPosition(u);
            UnitRadio("Hold");
            Notice(pickedUnits.TrueForAll(u=>u.Support)?GameText.T("위치 고수   ·   인접한 아군만 지원합니다."):
                GameText.T("위치 고수   ·   사거리 안의 적만 공격합니다."));
            sound.Beacon(true);
        }
        enum RallyCancel { All, Last, KeepFirst }
        void ClearProductionRally()=>CancelProductionRally(RallyCancel.All);
        void UndoProductionRally()=>CancelProductionRally(RallyCancel.Last);
        void KeepFirstRally()=>CancelProductionRally(RallyCancel.KeepFirst);
        void CancelProductionRally(RallyCancel mode)
        {
            if(!CanCommand||!RallySelected)return;
            CancelGesture();
            queuePoint=extendingPatrol=false;
            if(RemotePlayer&&!lan.SupportsRallyPoint){Notice(GameText.T("집결지 해제는 최신 버전의 호스트가 필요합니다."));return;}
            if(mode==RallyCancel.KeepFirst&&RemotePlayer&&!lan.SupportsClearRallyQueue)
            {
                Notice(GameText.T("첫 집결지 유지는 최신 버전의 호스트가 필요합니다."));
                return;
            }
            if(mode==RallyCancel.Last&&RemotePlayer&&!lan.SupportsCancelLastRally)
            {
                Notice(GameText.T("마지막 명령 취소는 최신 버전의 호스트가 필요합니다."));
                return;
            }
            int removed=0;
            void Cancel(StrategyBase b)
            {
                if(mode==RallyCancel.KeepFirst)
                {
                    if(RemotePlayer)lan.ClearRallyQueue(b);
                    else if(strategy.ClearRallyQueue(b,LocalSide))removed++;
                    return;
                }
                if(mode==RallyCancel.Last)
                {
                    if(RemotePlayer)lan.CancelLastRally(b);
                    else if(strategy.CancelLastRally(b,LocalSide))removed++;
                    return;
                }
                // A plain rally to the base's own tile clears its entire route.
                // Send even before the previous waypoint has arrived in a snapshot.
                if(RemotePlayer)lan.SetRallyPoint(b,b.tile);
                else strategy.SetRallyPoint(b,b.tile,LocalSide);
            }
            if(ShowProduction)Cancel(workshop);
            else foreach(var b in pickedBases)Cancel(b);
            if(RemotePlayer||removed>0||mode==RallyCancel.All)
                OrderRadio(mode==RallyCancel.All?"Clear":"Route");
            if(mode==RallyCancel.All)Notice(GameText.T("집결지·예약 해제   ·   새 부대는 기지 주변에서 대기합니다."));
            else if(mode==RallyCancel.KeepFirst)
                Notice(RemotePlayer?GameText.T("첫 집결지만 유지하도록 요청했습니다."):
                    removed==0?GameText.T("첫 집결지 이후에 예약된 명령이 없습니다."):
                    ShowProduction?GameText.T("첫 집결지 유지   ·   이후 예약을 모두 취소했습니다."):GameText.F($"기지 {removed}곳에서 첫 집결지만 남겼습니다."));
            else if(RemotePlayer)Notice(GameText.T("선택한 기지에 마지막 명령 취소 요청"));
            else if(removed==0)Notice(GameText.T("취소할 집결 명령이 없습니다."));
            else if(!ShowProduction)Notice(GameText.F($"기지 {removed}곳에서 마지막 명령을 하나씩 취소했습니다."));
            else Notice(workshop.RallyCount>0?GameText.F($"마지막 명령 취소   ·   남은 지점 {workshop.RallyCount}개"):
                GameText.T("마지막 집결지 해제   ·   새 부대는 기지 주변에서 대기합니다."));
            sound.Beacon(false);
        }
        void UndoSquadOrder(bool clearAll=false)
        {
            if(!CanCommand||squad?.team!=LocalSide)return;
            CancelGesture();
            queuePoint=extendingPatrol=false;
            radarMarkUntil=0;
            if(RemotePlayer)
            {
                // The host may already have received an order we have not seen yet.
                if(clearAll)lan.ClearUnitQueue(pickedUnits);
                else lan.CancelLastUnitOrder(pickedUnits);
            }
            else
            {
                int removed=0;
                foreach(var u in pickedUnits)
                    if(clearAll?strategy.ClearQueuedOrders(u):strategy.CancelLastOrder(u))removed++;
                if(removed==0){Notice(GameText.T("취소할 예약 명령이 없습니다."));return;}
                if(clearAll)Notice(GameText.F($"예약 전체 취소   ·   {removed}개 부대는 현재 명령을 계속합니다."));
                else Notice(pickedUnits.Count>1?GameText.F($"{removed}개 부대의 마지막 예약을 취소했습니다."):
                    squad.QueuedCount>0?GameText.F($"마지막 예약 취소   ·   남은 예약 {squad.QueuedCount}건"):
                    squad.Patrolling?GameText.F($"마지막 예약 취소   ·   순찰 지점 {squad.patrolRoute.Count-1}개"):
                    GameText.T("마지막 예약 취소   ·   현재 명령을 계속합니다."));
            }
            OrderRadio("Cancel");
            sound.Beacon(false);
        }
        void HaltSquad()
        {
            if(squad?.team!=LocalSide)return;
            armedPoint=pressedPoint=PointCommand.None;
            extendingPatrol=false;
            if(pickedUnits.Exists(u=>u.Patrolling))Notice(GameText.T("순찰 정지"));
            else if(pickedUnits.Exists(u=>u.HoldingPosition))Notice(GameText.T("위치 고수 해제"));
            else if(pickedUnits.Exists(u=>u.QueuedCount>0))Notice(GameText.T("정지   ·   예약 명령 취소"));
            if(RemotePlayer)lan.Halt(pickedUnits);
            else foreach(var u in pickedUnits)strategy.Halt(u);
            OrderRadio("Halt",2);
            sound.Beacon(false);
        }
        // Pointer delta is Y-up, while map panning uses screen coordinates (Y-down).
        void PanWithMiddleButton(Vector2 delta)=>view.PanMap(new Vector2(-delta.x,delta.y)/ui.Scale);

        void ScrollAtEdge(Vector2 cursor,float dt)
        {
            if(!CanCommand||pressed||radarPress||view.ShipView||view.CampaignZoom<=1||
               cursor.x<0||cursor.y<0||cursor.x>ui.W||cursor.y>ui.H)return;
            const float band=16;
            float Axis(float p,float size)=>Mathf.Clamp01((p-size+band)/band)-Mathf.Clamp01((band-p)/band);
            var direction=new Vector2(Axis(cursor.x,ui.W),Axis(cursor.y,ui.H));
            if(direction!=Vector2.zero)view.PanMap(Vector2.ClampMagnitude(direction,1)*870*Mathf.Min(dt,.05f));
        }

        void StrategyInput()
        {
            var kb=Keyboard.current;
            if(view.FollowingStrike)
            {
                // The incoming alert stays interactive during our own missile flight.
                var input=Pointer.current;
                if(input!=null)
                {
                    ui.pointer=ui.ScreenPoint(input.position.ReadValue());
                    ui.down=input.press.isPressed;
                    if(input.press.wasPressedThisFrame&&nukePanel.Contains(ui.pointer))
                        Press(ui.pointer);
                    if(pressed)
                    {
                        if(input.press.wasReleasedThisFrame)Release(ui.pointer);
                        return;
                    }
                }
                if(kb?.escapeKey.wasPressedThisFrame==true||kb?.spaceKey.wasPressedThisFrame==true||
                    Pointer.current?.press.wasPressedThisFrame==true||Mouse.current?.rightButton.wasPressedThisFrame==true)
                    view.StopStrikeCamera();
                return;
            }
            if(GuidedPlay)
            {
                if(kb!=null&&LessonKeys(kb))return;
            }
            else if(kb!=null)
            {
                if(lan==null&&!briefing&&!strategy.Finished&&!SurvivalOver&&!confirmDisband&&!confirmExit&&
                    (kb.f2Key.wasPressedThisFrame||kb.f3Key.wasPressedThisFrame))
                {
                    if(kb.f2Key.wasPressedThisFrame)CycleWeather();else CycleDaylight();
                    sound.Click();
                    return;
                }
                if(kb.f1Key.wasPressedThisFrame&&!strategy.Survival&&!strategy.Finished&&!confirmDisband)
                {
                    ToggleTutorial();
                    return;
                }
                if(kb.escapeKey.wasPressedThisFrame)
                {
                    if(queueSite!=null||cycleSite!=null||TargetingPoint||DrawingBox||radarPress)CancelGesture();else Back();
                    return;
                }
                if(briefing)
                {
                    if(kb.enterKey.wasPressedThisFrame||kb.spaceKey.wasPressedThisFrame){AcceptMission();return;}
                }
                else if(!confirmDisband&&kb.spaceKey.wasPressedThisFrame)
                {
                    CancelGesture();
                    if(strategyPaused)ToggleStrategyPause();else ToggleOrders();
                    return;
                }
                if(CanCommand&&!DrawingBox)
                {
                    ControlGroupInput(kb);
                    if(kb.cKey.wasPressedThisFrame){ToggleView();sound.Click();return;}
                    Vector2 dir=new((kb.rightArrowKey.isPressed?1:0)-(kb.leftArrowKey.isPressed?1:0),
                        (kb.downArrowKey.isPressed?1:0)-(kb.upArrowKey.isPressed?1:0));
                    view.PanMap(dir*Time.unscaledDeltaTime*870);
                    if(radarPress&&(kb.homeKey.wasPressedThisFrame||kb.mKey.wasPressedThisFrame))CancelGesture();
                    if(kb.homeKey.wasPressedThisFrame)OverviewMap();
                    if(kb.mKey.wasPressedThisFrame)showRadar=!showRadar;
                    if(kb.tabKey.wasPressedThisFrame)NextBase();
                    if(!pressed&&!kb.ctrlKey.isPressed&&kb.aKey.wasPressedThisFrame)ArmAttackMove();
                    if(!pressed&&!kb.ctrlKey.isPressed&&kb.pKey.wasPressedThisFrame)ArmPatrol();
                    if(!kb.ctrlKey.isPressed&&kb.hKey.wasPressedThisFrame)
                    {
                        if(!RallySelected)HoldSquadPosition();
                        else if(!pressed)ArmHoldRally();
                    }
                    if(kb.sKey.wasPressedThisFrame)
                    {
                        if(kb.ctrlKey.isPressed)
                        {
                            if(RallySelected)KeepFirstRally();
                            else UndoSquadOrder(clearAll:true);
                            return;
                        }
                        if(RallySelected){CancelProductionRally(kb.shiftKey.isPressed?RallyCancel.Last:RallyCancel.All);return;}
                        if(kb.shiftKey.isPressed){UndoSquadOrder();return;}
                        HaltSquad();
                    }
                }
            }
            if(!GuidedPlay&&HandlePinch())return;
            var pointer=Pointer.current;
            if(pointer==null)return;
            ui.pointer=ui.ScreenPoint(pointer.position.ReadValue());
            ui.down=pointer.press.isPressed&&(!GuidedPlay||pressed);
            if(!GuidedPlay&&pointer is Mouse mouse&&Application.isFocused&&!mouse.leftButton.isPressed&&
                !mouse.middleButton.isPressed&&!mouse.rightButton.isPressed&&mouse.scroll.ReadValue().y==0)
                ScrollAtEdge(ui.pointer,Time.unscaledDeltaTime);
            if(!GuidedPlay&&CanCommand&&!DrawingBox&&Mouse.current!=null&&OnBoard(ui.pointer))
            {
                float wheel=Mouse.current.scroll.ReadValue().y;
                if(wheel!=0)view.ZoomMap(wheel>0?1.23f:1/1.23f,ui.pointer,ui);
                if(Mouse.current.middleButton.isPressed)PanWithMiddleButton(pointer.delta.ReadValue());
            }
            if(Mouse.current!=null&&Mouse.current.rightButton.wasPressedThisFrame)
            {
                StrategyRightClick(ui.pointer,kb?.shiftKey.isPressed==true);
                return;
            }
            if(pointer.press.wasPressedThisFrame)
            {
                bool selectKind=pointer is Mouse&&kb?.ctrlKey.isPressed==true;
                var box=pointer is Mouse?(!selectKind&&kb?.shiftKey.isPressed==true?BoxMode.Add:BoxMode.Replace):BoxMode.None;
                if(box==BoxMode.None&&tutorialActive&&LessonAction==Drill.SelectGroup)box=BoxMode.Replace;
                Press(ui.pointer,box,selectKind);
            }
            if(pressed&&cycleSite!=null)MoveCycleCard(ui.pointer);
            else if(pressed&&queueSite!=null)MoveQueueCard(ui.pointer);
            else if(pressed&&button==null)StrategyMove(ui.pointer);
            if(pressed&&pointer.press.wasReleasedThisFrame)Release(ui.pointer);
        }
        void SetProductionRally(StrategyTile tile,StrategyUnit hit,bool append,bool attackMove=false,bool patrol=false,bool hold=false)
        {
            if(tile==null)return;
            if(RemotePlayer&&!lan.SupportsRallyPoint){Notice(GameText.T("집결지 지정은 최신 버전의 호스트가 필요합니다."));return;}
            if(append&&RemotePlayer&&!lan.SupportsRallyRoute){Notice(GameText.T("집결 경로 예약은 최신 버전의 호스트가 필요합니다."));return;}
            var leader=hit?.team==LocalSide&&hit.hp>0?hit:null;
            var enemy=EnemySide(hit?.team)?hit:null;
            var site=!attackMove&&!patrol&&!hold&&hit==null&&EnemySide(tile.site?.team)?tile.site:null;
            bool attack=enemy!=null||site!=null;
            if(attack&&RemotePlayer&&!lan.SupportsAttackRally){Notice(GameText.T("공격 목표 지정은 최신 버전의 호스트가 필요합니다."));return;}
            if(leader!=null&&RemotePlayer&&!lan.SupportsRallyLeader){Notice(GameText.T("아군 호위 집결은 최신 버전의 호스트가 필요합니다."));return;}
            int skipped=0;
            void Assign(StrategyBase b)
            {
                if(attack)
                {
                    if(RemotePlayer)lan.SetAttackRally(b,site,enemy,append);
                    else if(!strategy.SetAttackRally(b,site,enemy,LocalSide,append))skipped++;
                }
                else if(leader!=null)
                {
                    if(RemotePlayer)lan.SetRallyLeader(b,leader,append);
                    else if(!strategy.SetRallyLeader(b,leader,LocalSide,append))skipped++;
                }
                else if(RemotePlayer)lan.SetRallyPoint(b,tile,append,attackMove,patrol,hold);
                else if(!strategy.SetRallyPoint(b,tile,LocalSide,append,attackMove,patrol,hold))skipped++;
            }
            if(ShowProduction)Assign(workshop);
            else foreach(var b in pickedBases)Assign(b);
            if(skipped>0)
            {
                Notice(GameText.F($"기지 {skipped}곳 추가 실패   ·   경로는 최대 {StrategyUnit.QueueLimit}개 지점"));
                sound.Beacon(true);
                return;
            }
            extendingRally=patrol?PointCommand.Patrol:attackMove?PointCommand.AttackMove:PointCommand.None;
            OrderRadio(append?"Route":ShowProduction&&tile==workshop.tile?"Clear":"Rally");
            Notice(hold?GameText.T("위치 고수   ·   도착 후 사거리 안의 적만 공격합니다."):
                patrol?GameText.T("생산 부대 순찰   ·   Shift + 클릭으로 경로 추가"):
                attackMove?GameText.T("생산 부대 공격 이동   ·   Shift + 클릭으로 경로 추가"):
                attack?GameText.F($"공격 목표 지정   ·   {(enemy!=null?GameText.T(Rules.Name(enemy.kind)):GameText.T(site.name))}"):
                leader!=null?GameText.F($"호위 대상 지정   ·   새 부대가 {GameText.T(Rules.Name(leader.kind))} 부대를 따라갑니다."):
                append?GameText.T("집결 경로 추가   ·   Shift + 우클릭으로 다음 지점 지정"):
                ShowProduction&&tile==workshop.tile?GameText.T("집결지 해제"):GameText.T("집결지 지정   ·   새로 생산한 부대가 자동 이동합니다."));
            sound.Place(view.Pan(tile.center));
        }
        StrategyTile WaypointAt(Vector2 pointer,StrategyTile cell)
        {
            if(showRadar&&RadarArea.Contains(pointer))cell=RadarTargetAt(pointer,out _);
            else if(OnBoard(pointer))
            {
                // The numbered badge can sit over the neighbouring hex when zoomed out.
                StrategyTile marker=null;
                float nearest=17*17;
                void Test(StrategyTile tile)
                {
                    var p=RouteMarkerPoint(tile);
                    float distance=(pointer-p).sqrMagnitude;
                    if(distance<=nearest&&OnBoard(p)){nearest=distance;marker=tile;}
                }
                if(ShowProduction&&workshop.RallyCount>1)
                {
                    foreach(var stop in workshop.rallyWaypoints)Test(stop.tile);
                    Test(workshop.rallyPoint);
                }
                else if(!RallySelected&&strategy.QueueLeader(pickedUnits) is StrategyUnit lead)
                {
                    if(lead.Patrolling)
                        for(int i=2;i<lead.patrolRoute.Count;i++)
                            if(i!=lead.patrolIndex)Test(lead.PatrolMarker(i));
                    if(lead.QueuedCount>0)
                        foreach(var order in lead.pending)
                            Test(strategy.Spotted(order.focus)?order.focus.Location:order.waypoint);
                }
                if(marker!=null&&(cell==null||nearest<(pointer-view.OnScreen(ui,cell.center)).sqrMagnitude))return marker;
            }
            else return null;
            if(cell==null)return null;
            if(ShowProduction)return workshop.RallyIndexAt(cell)>=0?cell:null;
            if(RallySelected)
            {
                foreach(var b in pickedBases)if(b.RallyIndexAt(cell)>=0)return cell;
            }
            else foreach(var u in pickedUnits)if(strategy.QueuedOrderAt(u,cell,LocalSide).index>=0)return cell;
            return null;
        }
        void CancelWaypoint(StrategyTile tile)
        {
            if(RemotePlayer&&!lan.SupportsCancelWaypoint){Notice(GameText.T("지점별 취소는 최신 버전의 호스트가 필요합니다."));return;}
            int removed=0;
            void RemoveBaseOrder(StrategyBase b)
            {
                if(b.RallyIndexAt(tile)<0)return;
                if(RemotePlayer)lan.CancelWaypoint(tile,null,b,b.rallyPoint==tile?b.rallyUnit:null);
                else if(!strategy.CancelRallyAt(b,tile,LocalSide))return;
                removed++;
            }
            if(ShowProduction)RemoveBaseOrder(workshop);
            else if(RallySelected)
            {
                foreach(var b in pickedBases)RemoveBaseOrder(b);
            }
            else if(RemotePlayer)
            {
                // A moving target can leave the clicked tile before the host receives the order.
                var groups=new Dictionary<int,List<StrategyUnit>>();
                foreach(var u in pickedUnits)
                {
                    var order=strategy.QueuedOrderAt(u,tile,LocalSide);
                    if(order.index<0)continue;
                    int id=order.focus?.id??0;
                    if(!groups.TryGetValue(id,out var units))groups[id]=units=new();
                    units.Add(u);
                    removed++;
                }
                foreach(var entry in groups)
                    lan.CancelWaypoint(tile,entry.Value,focus:strategy.QueuedOrderAt(entry.Value[0],tile,LocalSide).focus);
            }
            else foreach(var u in pickedUnits)if(strategy.CancelOrderAt(u,tile))removed++;
            if(RemotePlayer||removed>0)OrderRadio("Cancel");
            queuePoint=extendingPatrol=false;
            radarMarkUntil=0;
            Notice(RemotePlayer?GameText.T("해당 지점의 예약 취소를 요청했습니다."):
                removed==1?GameText.T("해당 지점의 예약만 취소했습니다."):GameText.F($"해당 지점의 예약 {removed}건을 취소했습니다."));
            sound.Beacon(false);
        }
        void ToggleAutoProduction(Kind kind)
        {
            bool enable=workshop.autoProduction.IndexOf(kind)<0;
            if(RemotePlayer&&(!lan.SupportsAutoProduction||enable&&workshop.autoProduction.Count>0&&!lan.SupportsProductionCycle)||
                !strategy.Available(kind))
            {
                Notice(GameText.T("서버와 모든 참가자에게 최신 버전이 필요합니다."));
                return;
            }
            if(enable&&Rules.Sea(kind)&&!workshop.port){Notice(GameText.T("함정은 항구에서만 생산합니다."));return;}
            if(RemotePlayer)lan.SetAutoProduction(workshop,kind,enable);
            else if(!strategy.SetAutoProduction(workshop,kind,LocalSide,enable))
            {
                Notice(GameText.Display(strategy.ProductionCheck(workshop,kind,LocalSide,out _)));
                return;
            }
            sound.Click();
            Notice(GameText.T(Rules.Name(kind))+"   ·   "+GameText.T(enable?"자동생산 켜짐":"자동생산 꺼짐"));
        }

        void StrategyRightClick(Vector2 point,bool append=false)
        {
            if(GuidedPlay)
            {
                if(!LessonRightClick(point,append)){RepeatLessonHint();return;}
                point=lessonTarget.center;
                lessonRetryUntil=0;
            }
            if(queueSite!=null||cycleSite!=null||TargetingPoint||DrawingBox||radarPress){CancelGesture();return;}
            CancelGesture();
            if(!CanCommand)return;
            if(ShowProduction&&!append)
                for(int i=0;i<Arsenal.Length;i++)
                    if(StrategyShopKey(i).Contains(point))
                    {
                        ToggleAutoProduction(Arsenal[i]);
                        return;
                    }
            if(append&&(RallySelected||squad?.team==LocalSide)&&
                WaypointAt(point,OnBoard(point)?TargetAt(point,out _):null) is StrategyTile waypoint)
            {
                CancelWaypoint(waypoint);
                return;
            }
            if(RallySelected)
            {
                if(showRadar&&RadarArea.Contains(point))
                {
                    var tile=RadarTargetAt(point,out var hit);
                    if(hit==null&&tile.site==null)hit=strategy.Units.FindLast(u=>u.team==LocalSide&&u.Location==tile);
                    SetProductionRally(tile,hit,append);
                }
                else if(OnBoard(point))
                {
                    var tile=TargetAt(point,out var hit);
                    SetProductionRally(tile,hit,append);
                }
                return;
            }
            if(OverRadar(point))
            {
                if(showRadar&&RadarArea.Contains(point)&&squad?.team==LocalSide)
                    DropOrder(point,minimap:true,append:append,rightClick:true);
                return;
            }
            if(squad?.team==LocalSide&&OnBoard(point))
                DropOrder(point,append:append,rightClick:true);
            else if(squad!=null||group!=Selection.None)ClearCommand();
        }
    }
}
