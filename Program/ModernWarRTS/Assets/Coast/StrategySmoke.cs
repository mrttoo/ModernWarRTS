using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Coast
{
    sealed partial class StageView
    {
        internal Transform TestHull(StrategyUnit unit)=>actors[unit.id].model.Body;
        internal int TestWakeVertices=>wash.VertexCount;
        internal (int tier,float size,Mesh mesh) TestBase(StrategyBase site)
        {
            var post=actors[-1-site.tile.id];
            return (post.level,post.T.localScale.x,post.model.Body.GetComponentInChildren<MeshFilter>().sharedMesh);
        }
    }

    public sealed partial class CoastGame
    {
        string testCampaignTimeRoot;
        string testCampaignTimeKey=>testCampaignTimeRoot==null?null:testCampaignTimeRoot+"."+strategy.mission;
        IEnumerator CheckCampaignLevelRetry()
        {
            testCampaignTimeRoot="Test.CampaignTime."+Guid.NewGuid().ToString("N");
            try { yield return CheckCampaignRecords(); }
            finally
            {
                for(int mission=0;mission<=1;mission++)
                    for(int level=1;level<=StrategyMatch.MaxDifficulty;level++)
                        PlayerPrefs.DeleteKey(ClearTimeKey(testCampaignTimeRoot+"."+mission,level));
                testCampaignTimeRoot=null;
                PlayerPrefs.Save();
            }
        }
        IEnumerator CheckCampaignRecords()
        {
            void Finish(bool win,bool canChange,int ticks=1)
            {
                string key=ClearTimeKey(testCampaignTimeKey,strategy.CampaignLevel);
                int oldTicks=PlayerPrefs.GetInt(key);
                while(strategy.Ticks<ticks-1&&!strategy.Finished)strategy.Tick();
                int previous=bestLevels[strategy.mission];
                foreach(var site in strategy.Bases)site.team=win?1:2;
                if(ordersOnly)ToggleOrders();
                AdvanceStrategy(.15f);
                if(!strategy.Finished||strategy.Won!=win||CanChangeCampaignLevel!=canChange)
                    throw new InvalidOperationException("Campaign result buttons at level "+strategy.CampaignLevel);
                if(newRecord!=(win&&strategy.CampaignLevel>previous)||resultBestLevel!=(win?bestLevels[strategy.mission]:0))
                    throw new InvalidOperationException("Campaign victory record");
                bool faster=win&&(oldTicks==0||ticks<oldTicks);
                if(strategy.Ticks!=ticks||newTimeRecord!=faster||previousClearTicks!=oldTicks||
                    PlayerPrefs.GetInt(key)!=(faster?ticks:oldTicks)||clearTicks[strategy.CampaignLevel-1]!=PlayerPrefs.GetInt(key))
                    throw new InvalidOperationException("Campaign time comparison "+ticks);
            }
            void Retry(int expected)
            {
                var old=strategy;
                Tap(CampaignLevelRetryKey.center);
                if(strategy==old||strategy.mission!=old.mission||strategy.CampaignLevel!=expected||
                    briefing||!ordersOnly||strategy.Ticks!=0||strategy.Finished||CanChangeCampaignLevel||
                    strategy.Owned(1)==0||strategy.Owned(2)==0)
                    throw new InvalidOperationException("Direct campaign retry at level "+expected);
            }

            Finish(true,true,893);
            string Comparison()=>ClearTimeComparison(strategy.Won,BattleElapsedTicks,previousClearTicks);
            if(Comparison()!="첫 기록")throw new InvalidOperationException("First victory comparison");
            yield return Capture("campaign-retry-win");
            Retry(2);
            if(BattleBestTicks!=0||PastBestTime)throw new InvalidOperationException("Unplayed level timer");
            Finish(false,true);
            if(Comparison()!=null)throw new InvalidOperationException("Loss without a time to compare");
            yield return Capture("campaign-retry-loss");
            Retry(1);
            if(BattleBestTicks!=893||BattleElapsedTicks!=0||PastBestTime)
                throw new InvalidOperationException("Clock after direct campaign retry");
            Finish(false,false);
            if(Comparison()!="44.60초 일찍 종료")throw new InvalidOperationException("Defeat time comparison");
            yield return Capture("campaign-time-defeat");
            if(bestLevels[0]!=1)throw new InvalidOperationException("Loss changed the campaign record");
            foreach(int duration in new[]{893,895,892,657})
            {
                BriefMission(0);
                campaignLevel=1;
                AcceptMission();
                if(duration==895)
                {
                    AdvanceStrategy(.15f);
                    if(BattleElapsedTicks!=0)throw new InvalidOperationException("Orders paused the clock");
                    ToggleOrders();
                    for(int tick=0;tick<692;tick++)strategy.Tick();
                    yield return null;yield return null;
                    if(lastCountdownSecond!=0)throw new InvalidOperationException("Countdown started early");
                    for(int second=10;second>0;second--)
                    {
                        while(strategy.Ticks<893-second*Battle.Hz)strategy.Tick();
                        if(second==10)yield return Capture("countdown-ten");
                        else if(second==3)yield return Capture("countdown-three");
                        else { yield return null;yield return null; }
                        if(lastCountdownSecond!=second)throw new InvalidOperationException("Countdown missing "+second);
                        if(second==6)
                        {
                            ToggleOrders();
                            AdvanceStrategy(.15f);
                            yield return null;yield return null;
                            ToggleOrders();
                            yield return null;yield return null;
                            if(BattleElapsedTicks!=773||lastCountdownSecond!=6)
                                throw new InvalidOperationException("Countdown pause and resume");
                        }
                    }
                    while(strategy.Ticks<892)strategy.Tick();
                    Debug.Log("COAST_CAMPAIGN_COUNTDOWN_PASS");
                    if(BattleBestTicks!=893||PastBestTime)throw new InvalidOperationException("Before best time");
                    AdvanceStrategy(.05f);
                    if(BattleElapsedTicks!=893||PastBestTime)throw new InvalidOperationException("Tied clock");
                    yield return Capture("campaign-clock-tie");
                    AdvanceStrategy(.05f);
                    if(BattleElapsedTicks!=894||!PastBestTime)throw new InvalidOperationException("One tick over best");
                    yield return Capture("campaign-clock-over");
                    Debug.Log("COAST_CAMPAIGN_CLOCK_PASS");
                }
                Finish(true,true,duration);
                string expected=duration switch
                {
                    893=>"최단 기록과 동일",895=>"0.10초 늦음",
                    892=>"신기록!  0.05초 빠름",_=>"신기록!  11.75초 빠름"
                };
                if(Comparison()!=expected)throw new InvalidOperationException("Campaign comparison "+Comparison());
                if(duration==893)yield return Capture("campaign-time-tie");
                if(duration==895)yield return Capture("campaign-time-slower");
                if(duration==657)yield return Capture("campaign-time-improved");
            }
            if(ClearTimeComparison(true,1235,1)!="61.70초 늦음"||
                ClearTimeComparison(false,1401,1400)!="0.05초 늦게 종료")
                throw new InvalidOperationException("Time differences in seconds");
            Debug.Log("COAST_CAMPAIGN_GAP_PASS");
            if(ClearClock(1199)!="00:59.95"||ClearClock(1200)!="01:00.00"||ClearClock(72001)!="60:00.05")
                throw new InvalidOperationException("Fixed-tick clock formatting");
            Debug.Log("COAST_CAMPAIGN_TIME_PASS");

            BriefMission(1);
            campaignLevel=StrategyMatch.MaxDifficulty;
            AcceptMission();
            Finish(true,false);
            BriefMission(1);
            campaignLevel=3;
            AcceptMission();
            Finish(true,true);
            if(clearTicks[0]!=0||clearTicks[9]!=1)throw new InvalidOperationException("Campaign times by mission and difficulty");
            yield return Capture("campaign-best-held");
            Retry(4);
            if(bestLevels[1]!=StrategyMatch.MaxDifficulty)throw new InvalidOperationException("Campaign record lost");
            Finish(true,true);
            yield return null;yield return null;
            Tap(StrategyResumeKey.center);
            if(!briefing||strategy.mission!=2)throw new InvalidOperationException("Next operation after retry");
            if(Array.Exists(clearTicks,t=>t!=0))throw new InvalidOperationException("Stale times in new operation");
            yield return null;yield return null;
            Tap(MissionCard(0).center);
            if(clearTicks[0]!=657||clearTicks[9]!=0||campaignLevel!=2)
                throw new InvalidOperationException("Briefing times after switching operation");
            yield return Capture("campaign-selection-records");
            Tap(BriefTimeKey(1).center);
            if(campaignLevel!=1||!briefing)throw new InvalidOperationException("Campaign record selection");
            yield return null;yield return null;
            Tap(MissionCard(1).center);
            if(clearTicks[0]!=0||clearTicks[2]!=1||clearTicks[3]!=1||clearTicks[9]!=1||campaignLevel!=10)
                throw new InvalidOperationException("Briefing records at maximum difficulty");
            Debug.Log("COAST_CAMPAIGN_SELECTION_PASS");
            Debug.Log("COAST_CAMPAIGN_RETRY_PASS");
        }

        // Batch-only input replay. Keep the match clock independent of render and capture time.
        IEnumerator CheckStrategy()
        {
            void Assert(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException("Strategy UI: "+message+" "+strategy?.Error);
            }
            IEnumerator Until(int tick)
            {
                Assert(!ordersOnly&&!strategyPaused&&!strategyFast,"clock");
                while(!strategy.Finished&&strategy.Ticks<tick)
                {
                    AdvanceStrategy(1f/Battle.Hz);
                    if(strategy.Ticks%5==0)yield return null;
                }
            }

            IEnumerator Refresh()
            {
                yield return null;yield return null;
            }
            void Base(int i)=>Tap(StrategyTag(strategy.Bases[i]).center);
            void Buy(Kind k)
            {
                int before=strategy.Units.Count;
                Tap(StrategyShopKey(Array.IndexOf(Arsenal,k)).center);
                strategy.FinishTestProduction();
                Assert(squad?.kind==k&&strategy.Units.Count==before+1,"buy "+k);
            }
            Debug.Log(StrategyTests.Run());
            Time.captureFramerate=4;
            void CheckOverview()
            {
                Assert(!briefing&&!view.ShipView&&Camera.main.orthographic&&view.CampaignZoom==1,"campaign overview");
                foreach(var tile in strategy.Tiles)
                    Assert(CampaignArea.Contains(view.OnScreen(ui,tile.center)),"map framing");
                Assert(showRadar&&radar!=null&&preview==null&&!OnBoard(RadarArea.center),"campaign minimap");
            }
            openedAt-=2;
            yield return Capture("strategy-title");
            Tap(StrategyKey.center);
            Assert(briefing&&strategy.mission==0,"entry");
            yield return CheckCampaignLessons();
            yield return CheckProductionModifiers();
            StartStrategy(0);
            yield return Refresh();
            yield return CheckMultiBaseProduction();
            StartStrategy(0);
            var factory=workshop;
            factory.gold=400;
            yield return Refresh();
            int original=strategy.Units.Count;
            Tap(StrategyShopKey(1).center);
            Tap(StrategyShopKey(0).center);
            Tap(StrategyShopKey(0).center);
            AdvanceStrategy(.1f);
            Assert(factory.production.Count==3&&factory.gold==20&&factory.production[0].elapsed==0&&
                strategy.Units.Count==original&&ShowProduction,"planning reservations");
            Tap(StrategyRunKey.center);
            for(int tick=0;tick<3*Battle.Hz;tick++)AdvanceStrategy(1f/Battle.Hz);
            Assert(factory.production[0].elapsed==3*Battle.Hz&&factory.production[1].elapsed==0,"only head advances");
            ui.pointer=CampaignArea.center;
            yield return Capture("production-queue");
            Debug.Log("COAST_PRODUCTION_QUEUE_PASS");
            int keep=factory.production[2].id,paid=factory.gold;
            ui.pointer=ProductionSlot(1).center;
            yield return Capture("production-refund");
            Tap(ProductionSlot(1).center);
            Assert(factory.production.Count==2&&factory.production[1].id==keep&&factory.gold==paid+100&&
                factory.production[0].elapsed==3*Battle.Hz,"middle refund");
            yield return Refresh();
            Tap(ProductionSlot(0).center);
            Assert(factory.production.Count==1&&factory.production[0].id==keep&&factory.gold==paid+280,"active refund");
            for(int tick=1;tick<3*Battle.Hz;tick++)AdvanceStrategy(1f/Battle.Hz);
            Assert(strategy.Units.Count==original,"no early deployment");
            AdvanceStrategy(1f/Battle.Hz);
            Assert(strategy.Units.Count==original+1&&squad?.kind==Kind.Infantry&&factory.production.Count==0,"launch");
            Debug.Log("COAST_PRODUCTION_CANCEL_PASS");
            BriefMission(0);
            yield return Refresh();
            Assert(campaignLevel==1,"first campaign difficulty");
            yield return Capture("campaign-briefing");
            // Complete a nearly captured map, exercising the same win and briefing path as a full run.
            foreach(var (level,nextLevel) in new[]{(1,2),(2,3),(1,3),(10,10)})
            {
                Tap(CampaignLevelButton(level).center);
                Tap(AcceptKey.center);
                Assert(strategy.CampaignLevel==level,"manual selection");
                foreach(var depot in strategy.Bases)if(depot.team==2)depot.team=1;
                ToggleOrders();
                AdvanceStrategy(1f/Battle.Hz);
                Assert(strategy.Won&&WonMission(0),"record victory");
                BriefMission(1);
                yield return Refresh();
                Assert(campaignLevel==1,"no difficulty spillover");
                Tap(MissionCard(0).center);
                yield return Refresh();
                Assert(campaignLevel==nextLevel,"next difficulty, cap and high score");
                if(campaignLevel==2)yield return Capture("campaign-next-level");
            }
            bestLevels[0]=0;clearedMissions=0;
            BriefMission(0);
            yield return Refresh();
            Debug.Log("COAST_CAMPAIGN_PROGRESS_PASS");
            int language=GameText.Index;
            try
            {
                for(int lang=1;lang<GameText.Languages.Length;lang++)
                {
                    GameText.Load(lang);
                    Assert(GameText.T(QueueHelp)!=QueueHelp&&
                        !GameText.F($"최고 {1}단계  ·  추천 {2}단계").Contains("최고"),"localized queue and progression");
                }
            }
            finally { GameText.Load(language); }
            Debug.Log("COAST_QUEUE_LANGUAGES_PASS");
            for(int level=1;level<=StrategyMatch.MaxDifficulty;level++)
            {
                Tap(CampaignLevelButton(level).center);
                yield return Refresh();
                Assert(campaignLevel==level&&briefing&&strategy.Ticks==0,"select campaign level "+level);
            }
            yield return Capture("campaign-level-10");
            for(int region=0;region<4;region++)
            {
                Tap(RegionKey(region).center);
                yield return Refresh();
                for(int col=0;col<5;col++)
                {
                    Tap(MissionCard(col).center);
                    yield return Refresh();
                    Assert(briefing&&strategy.mission==region*5+col&&strategy.Ticks==0&&campaignLevel==1,"new mission starts at level one");
                    Debug.Log("MISSION_READY "+strategy.Operation.name);
                    if(col==3)yield return Capture("campaign-region-"+region);
                }
            }
            Tap(RegionKey(0).center);
            yield return Refresh();
            Tap(CampaignLevelButton(10).center);
            Tap(AcceptKey.center);
            Assert(strategy.CampaignLevel==10&&trainingLevel==1,"campaign level independent of training");
            yield return Refresh();
            Tap(StrategyPauseKey.center);
            yield return Refresh();
            Tap(StrategyRetryKey.center);
            yield return Refresh();
            Assert(briefing&&campaignLevel==10,"retry keeps campaign level");
            Tap(CampaignLevelButton(5).center);
            yield return Refresh();
            Tap(AcceptKey.center);
            Assert(strategy.CampaignLevel==5&&!briefing,"retry with changed level");
            Debug.Log("COAST_CAMPAIGN_LEVELS_PASS 1-10");
            yield return Capture("strategy-board");
            CheckOverview();
            var originalBase=workshop;
            var focus=strategy.Tile(14,7);
            var other=strategy.Tile(7,6);
            Tap(MapDot(RadarArea,focus,strategy));
            yield return Capture("campaign-minimap");
            Assert(view.CampaignZoom>1&&CameraCentered(focus),"minimap targets staggered row");
            float radarZoom=view.CampaignZoom;
            Tap(MapDot(RadarArea,other,strategy));
            yield return Refresh();
            Assert(view.CampaignZoom==radarZoom&&CameraCentered(other),"minimap pan without changing zoom");
            Assert(baseSelected&&workshop==originalBase&&squad==null&&ordersOnly,"minimap keeps command state");
            yield return CheckRadarDrag("campaign");
            Tap(RadarKey.center);
            yield return Refresh();
            Assert(!showRadar&&OnBoard(RadarArea.center),"collapse minimap");
            Tap(RadarKey.center);
            yield return Refresh();
            Tap(CameraKey.center);
            yield return Refresh();
            Assert(view.ShipView,"switch to ship");
            Tap(MapDot(RadarArea,focus,strategy));
            yield return Refresh();
            Assert(!view.ShipView&&CameraCentered(focus),"minimap leaves ship view");
            Tap(RadarArea.min+Vector2.one);
            yield return Refresh();
            Assert(CampaignArea.Contains(view.OnScreen(ui,strategy.Tile(0,0).center)),"minimap edge");
            OverviewMap();
            yield return Refresh();
            CheckOverview();
            Debug.Log("COAST_CAMPAIGN_MINIMAP_PASS");
            Tap(StrategyRunKey.center);
            StrategyRightClick(CampaignArea.center);
            StrategyRightClick(StrategyPauseKey.center);
            Assert(!strategyPaused&&!ordersOnly,"empty right click does not pause");
            yield return Until(5*Battle.Hz);
            Debug.Log("COAST_RIGHT_CLICK_PASS campaign");
            yield return Capture("campaign-opening");
            CheckOverview();
            Tap(CameraKey.center);
            yield return Refresh();
            Assert(view.ShipView,"manual tracking before retry");
            Tap(StrategyPauseKey.center);
            yield return Refresh();
            StrategyRightClick(CampaignArea.center);
            Assert(strategyPaused,"right click preserves explicit pause");
            Tap(StrategyRetryKey.center);
            yield return Refresh();
            Assert(briefing,"retry briefing");
            Tap(AcceptKey.center);
            yield return Capture("campaign-retry");
            CheckOverview();
            Debug.Log("COAST_CAMPAIGN_CAMERA_PASS");
            Tap(CameraKey.center);
            yield return Capture("ship-perspective");
            var lead=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Frigate);
            Assert(view.ShipView&&!Camera.main.orthographic&&strategy.Ticks==0,"stern camera");
            var shipPoint=view.StrategyPoint(ui,lead);
            Assert(CampaignArea.Contains(shipPoint)&&view.StrategyPick(strategy,ui,shipPoint)==lead,"pick flagship");
            var destination=strategy.Tile(6,1);
            var aimPoint=view.OnScreen(ui,destination.center);
            Assert(view.StrategyCell(strategy,ui,aimPoint)==destination,"perspective sea ray");
            Tap(CameraKey.center);
            yield return Capture("strategy-quarter");
            Assert(!view.ShipView&&Camera.main.orthographic,"quarter camera");
            Assert(!briefing&&ordersOnly&&strategy.mission==0,"deploy");
            Tap(StrategySpeedKey.center);Assert(strategyFast,"fast");Tap(StrategySpeedKey.center);
            Tap(StrategyPauseKey.center);
            yield return Capture("strategy-guide");
            Tap(StrategyResumeKey.center);
            yield return Refresh();
            for(int i=0;i<3;i++)Tap(new Vector2(Left+540,54));
            yield return Refresh();
            Assert(view.CampaignZoom>2,"zoom");
            view.CenterMap(workshop.tile.center);
            yield return Capture("campaign-zoom");
            Tap(new Vector2(Left+410,55));
            yield return Refresh();
            Assert(view.CampaignZoom==1,"overview");
            var bridge=Array.Find(strategy.Tiles,t=>t.terrain==GroundType.Bridge);
            Assert(bridge!=null,"tidal crossing");
            view.ZoomMap(2.18f,CampaignArea.center,ui);
            view.CenterMap(bridge.center);
            yield return Refresh();
            foreach(var tile in new[]{bridge,strategy.Tile(9,6),strategy.Tile(9,7)})
            {
                ui.pointer=view.OnScreen(ui,tile.center);
                Assert(view.StrategyCell(strategy,ui,ui.pointer)==tile,"terrain hit test "+tile.terrain);
            }
            ui.pointer=view.OnScreen(ui,bridge.center);
            yield return Capture("strategy-bridge");
            OverviewMap();
            yield return Refresh();
            ui.pointer=Vector2.zero;
            Debug.Log("COAST_TERRAIN_PASS");
            // Keep the camera fixed while the frigate drifts, runs, turns and stops.
            var frigate=strategy.Units.Find(v=>v.team==1&&v.kind==Kind.Frigate);
            view.ZoomMap(2.85f,CampaignArea.center,ui);
            view.CenterMap(strategy.Tile(6,1).center);
            var hull=view.TestHull(frigate);
            var still=hull.localRotation;
            float angle=0,swellStart=view.Clock;
            for(int i=0;i<8;i++)
            {
                yield return null;
                angle=Mathf.Max(angle,Quaternion.Angle(still,hull.localRotation));
            }
            yield return Capture("ship-idle");
            Debug.Log($"COAST_HULL elapsed={view.Clock-swellStart:F2} angle={angle:F2}");
            Assert(angle>.25f,"hull responds to swell");
            Assert(view.TestWakeVertices==0,"no trailing foam at rest");
            Assert(strategy.Order(frigate,strategy.Tile(7,1)),"sea lane");
            Tap(StrategyRunKey.center);
            yield return Until(180);
            Assert(view.TestWakeVertices>=32,"continuous wake");
            yield return Capture("ship-wake");
            Tap(CameraKey.center);
            yield return Capture("ship-course");
            Assert(view.ShipView,"resume tracking");
            Assert(strategy.Order(frigate,strategy.Tile(8,0)),"turn at sea");
            yield return Until(254);
            yield return Capture("ship-banking");
            Assert(Vector3.Dot(Camera.main.transform.forward,hull.parent.right)>.82f,"track ship heading");
            Tap(CameraKey.center);
            yield return Capture("ship-turn");
            yield return Until(287);
            Assert(frigate.next==null&&view.TestWakeVertices>0,"wake persists after stopping");
            yield return Capture("ship-stop");
            yield return Until(500);
            Assert(view.TestWakeVertices==0,"wake dissipates");
            yield return Capture("ship-rest");
            Debug.Log("COAST_SHIP_PASS");
            StartStrategy(0);
            yield return Refresh();
            var distantShip=strategy.Units.Find(u=>u.team==2&&u.kind==Kind.Frigate);
            strategy.Units.RemoveAll(u=>u!=distantShip);
            distantShip.tile=strategy.Tile(workshop.tile.col+7,workshop.tile.row);
            strategy.RefreshVision();
            view.ZoomMap(2f,CampaignArea.center,ui);
            view.CenterMap(workshop.tile.center);
            ui.pointer=Vector2.zero;
            yield return Capture("base-sight-t1");
            Assert(!view.HasStrategyActor(distantShip),"T1 port fog");
            for(int level=2;level<=4;level++)
            {
                var key=strategy.StrikesEnabled&&workshop.tier>=MissileStrike.Tier(false)?StrikeSlot(false):UpgradeKey;
                ui.pointer=key.center;
                if(level==4)yield return Capture("base-sight-preview");
                Tap(key.center);
                strategy.FinishTestUpgrade(workshop);
                ui.pointer=Vector2.zero;
                yield return Refresh();
                Assert(workshop.tier==level&&view.HasStrategyActor(distantShip)==(level==4),
                    "port sight during planning T"+level);
            }
            yield return Capture("base-sight-t4");
            Debug.Log("COAST_BASE_SIGHT_PASS");
            StartStrategy(0);
            yield return Refresh();
            var intruder=strategy.Units.Find(u=>u.team==2&&u.kind==Kind.Tank);
            strategy.Units.RemoveAll(u=>u!=intruder);
            intruder.tile=strategy.Tile(workshop.tile.col+3,workshop.tile.row);
            for(int i=2;i<=4;i++)Assert(strategy.TestUpgrade(workshop,1),"defense upgrade");
            strategy.RefreshVision();
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(workshop.tile.center);
            Time.captureFramerate=30;
            yield return Refresh();
            int initialHp=intruder.hp;
            Tap(StrategyRunKey.center);
            AdvanceStrategy(1f/Battle.Hz);
            yield return Refresh();
            Assert(workshop.turretVictim==intruder&&intruder.hp==initialHp-30&&view.ActiveProjectiles>0,
                "T4 turret fires at a tank");
            yield return Capture("defense-turret");
            Debug.Log("COAST_TURRET_PASS");
            intruder.tile=strategy.Tile(workshop.tile.col+1,workshop.tile.row);
            intruder.ready=0;
            AdvanceStrategy(1f/Battle.Hz);
            yield return Refresh();
            Assert(workshop.HP==460&&workshop.MaxHP==500&&workshop.gold==20,"tank damages T4 health only");
            yield return Capture("base-health");
            Debug.Log("COAST_BASE_HEALTH_PASS");
            strategy.Units.Remove(intruder);
            for(int i=0;i<4*Battle.Hz;i++)AdvanceStrategy(1f/Battle.Hz);
            Assert(workshop.HP==460,"T4 recovery cooldown");
            for(int i=0;i<Battle.Hz;i++)AdvanceStrategy(1f/Battle.Hz);
            yield return Refresh();
            Assert(workshop.HP==468&&workshop.gold==60,"T4 recovers 8 HP independently of income");
            yield return Capture("base-recovery");
            Debug.Log("COAST_TIER_RECOVERY_PASS");
            Time.captureFramerate=4;
            StartStrategy(0);
            yield return Refresh();
            var redPost=strategy.Bases.Find(b=>b.team==2);
            redPost.gold=redPost.Capacity;
            for(int tier=2;tier<=4;tier++)Assert(strategy.TestUpgrade(redPost,2),"upgrade opposing HQ");
            yield return Refresh();
            Assert(!strategy.Visible(redPost.tile)&&view.TestBase(redPost).tier==1,"conceal upgraded HQ");
            var spotter=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Heli);
            var origin=spotter.tile;
            spotter.tile=strategy.Tile(redPost.tile.col-1,redPost.tile.row);
            strategy.RefreshVision();
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(redPost.tile.center);
            yield return Refresh();
            Assert(view.TestBase(redPost).tier==4,"reveal upgraded HQ");
            yield return Capture("hq-enemy");
            spotter.tile=origin;
            strategy.RefreshVision();
            yield return Refresh();
            Assert(view.TestBase(redPost).tier==1,"hide HQ after scouting");
            var redBunker=view.TestBase(redPost).mesh;
            strategy.Produce(workshop,Kind.Infantry,1);
            int attackers=0;
            foreach(var unit in strategy.Units)
                if(unit.team==1&&unit.Ground&&attackers<3)
                {
                    unit.tile=redPost.tile;
                    attackers++;
                }
            strategy.RefreshVision();
            yield return Capture("hq-garrison");
            Assert(view.StackSize(redPost.tile)==3&&view.TestBase(redPost).tier==4,"three units at a T4 HQ");
            redPost.HP=0;
            redPost.captor=1;
            redPost.held=StrategyBase.Hold-1;
            strategy.Tick();
            yield return Refresh();
            var captured=view.TestBase(redPost);
            Assert(redPost.team==1&&captured.tier==1&&captured.mesh!=redBunker,"repaint captured HQ");
            StartStrategy(0);
            yield return Refresh();
            Assert(workshop.tier==1,"initial tier");
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(workshop.tile.center);
            yield return Capture("hq-tier1");
            var previousPost=view.TestBase(workshop);
            void CheckPost(int tier)
            {
                var current=view.TestBase(workshop);
                Assert(current.tier==tier&&current.size>previousPost.size&&current.mesh!=previousPost.mesh,
                    "distinct, larger HQ tier "+tier);
                previousPost=current;
            }
            Tap(StrategyShopKey(Array.IndexOf(Arsenal,Kind.Fighter)).center);
            strategy.FinishTestProduction();
            Assert(workshop.gold==380&&squad==null&&!workshop.Upgrading,"Insufficient combined T3 price");
            Tap(StrategyShopKey(Array.IndexOf(Arsenal,Kind.Artillery)).center);
            yield return Refresh();
            Assert(workshop.gold==100&&workshop.PlannedTier==2&&workshop.production.Count==1,
                "Artillery card buys T2 and the unit");
            ui.pointer=ProductionSlot(0).center;
            yield return Refresh();
            Assert(cancelPlan.Count==1&&cancelUpgradeRefund==60&&workshop.gold==100,"T2 refund preview");
            Tap(ProductionSlot(0).center);
            yield return Refresh();
            Assert(workshop.gold==380&&!workshop.Upgrading&&workshop.production.Count==0,"Automatic T2 refund");
            Press(UpgradeKey.center,selectKind:true);Release(UpgradeKey.center);
            yield return Refresh();
            Assert(workshop.PlannedTier==4&&workshop.gold==20&&workshop.tier==1,"Ctrl upgrade to T4");
            int upgradeLeft=workshop.upgradeRemaining;
            Press(UndoUpgradeKey.center,selectKind:true);Release(UndoUpgradeKey.center);
            yield return Refresh();
            Assert(workshop.PlannedTier==2&&workshop.gold==320&&workshop.upgradeRemaining==upgradeLeft,
                "Ctrl undo clears queued upgrades only");
            Tap(StrategyShopKey(Array.IndexOf(Arsenal,Kind.Artillery)).center);
            yield return Refresh();
            Assert(workshop.production.Count==1&&workshop.production[0].elapsed==0&&workshop.gold==100,
                "Artillery waits for T2");
            Tap(StrategyShopKey(Array.IndexOf(Arsenal,Kind.Infantry)).center);
            yield return Refresh();
            Assert(workshop.production.Count==2&&strategy.ActiveProduction(workshop)==workshop.production[1],
                "Infantry behind artillery is ready first");
            Tap(ProductionSlot(1).center);
            yield return Refresh();
            Tap(UpgradeCancelKey(UpgradeKey).center);
            yield return Refresh();
            Assert(workshop.gold==380&&!workshop.Upgrading&&workshop.production.Count==0,"T2 and artillery refund");
            Tap(UpgradeKey.center);
            yield return Refresh();
            Assert(workshop.tier==1&&workshop.Upgrading&&workshop.gold==320,"T2 pending");
            Tap(QueueUpgradeKey.center);
            yield return Refresh();
            Tap(QueueUpgradeKey.center);
            yield return Refresh();
            Assert(workshop.PlannedTier==4&&workshop.gold==20&&workshop.tier==1,"T3 and T4 queued");
            Tap(UndoUpgradeKey.center);
            yield return Refresh();
            Assert(workshop.PlannedTier==3&&workshop.gold==200&&workshop.Upgrading,"T4 undone");
            Tap(UpgradeCancelKey(UpgradeKey).center);
            Assert(!workshop.Upgrading&&workshop.gold==380,"T2 upgrade refunded");
            yield return Refresh();
            Tap(UpgradeKey.center);
            strategy.FinishTestUpgrade(workshop);
            yield return Refresh();
            Assert(workshop.tier==2&&workshop.gold==320,"T2 paid");
            CheckPost(2);
            yield return Capture("hq-tier2");
            OverviewMap();
            yield return Capture("campaign-tier2");
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(workshop.tile.center);
            yield return Refresh();
            Tap(UpgradeKey.center);
            strategy.FinishTestUpgrade(workshop);
            yield return Refresh();
            Assert(workshop.tier==3&&workshop.gold==200,"T3 paid");
            CheckPost(3);
            yield return Capture("hq-tier3");
            Tap((strategy.StrikesEnabled?StrikeSlot(false):UpgradeKey).center);
            strategy.FinishTestUpgrade(workshop);
            yield return Refresh();
            Assert(workshop.tier==4&&workshop.gold==20,"T4 paid");
            Assert(workshop.Income==8&&workshop.Capacity==700,"T4 economy");
            workshop.gold=workshop.Capacity;
            ui.pointer=Vector2.zero;
            yield return Refresh();
            CheckPost(4);
            yield return Capture("hq-tier4");
            OverviewMap();
            yield return Capture("campaign-tier4");
            Debug.Log("COAST_HQ_TIERS_PASS");
            Debug.Log("COAST_TIERS_PASS");
            Buy(Kind.Fighter);
            var jet=squad;
            yield return Refresh();
            var station=strategy.Tile(7,6);
            var pin=view.OnScreen(ui,station.center);
            Tap(pin);
            Assert(jet.goal==station,"fighter station order");
            view.ZoomMap(2.35f,CampaignArea.center,ui);
            view.CenterMap(station.center);
            Tap(StrategyRunKey.center);
            ui.pointer=Vector2.zero;
            // Record the approach and the first circuits without touching a normal save.
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-patrolReplay")>=0)
            {
                Time.captureFramerate=30;
                yield return FilmPatrol(420);
                Time.captureFramerate=4;
            }
            yield return Until(150);
            Assert(jet.tile==station&&jet.next==null,"fighter arrived");
            var last=view.StrategyPosition(jet);
            Vector3 lo=last,hi=last;
            int circuitEnd=strategy.Ticks+10*Battle.Hz;
            while(strategy.Ticks<circuitEnd)
            {
                yield return Until(strategy.Ticks+5);
                var p=view.StrategyPosition(jet);
                float distance=Vector3.Distance(p,last);
                Assert(distance>.52f*Rules.MovementScale&&distance<1.3f*Rules.MovementScale&&jet.tile==station,"continuous flight");
                lo=Vector3.Min(lo,p);
                hi=Vector3.Max(hi,p);
                last=p;
            }
            Assert(hi.x-lo.x>6&&hi.z-lo.z>4,"wide patrol");
            yield return Capture("campaign-patrol");
            ClearCommand();
            Tap(view.StrategyPoint(ui,jet));
            Assert(squad==jet,"pick moving fighter");
            ClearCommand();
            Tap(view.StationPoint(ui,jet));
            Assert(squad==jet,"pick fighter by station");
            Tap(StrategyRunKey.center);
            var stopped=view.StrategyPosition(jet);
            yield return Refresh();
            Assert(view.StrategyPosition(jet)==stopped,"pause patrol");
            var secondStation=strategy.Tile(4,8);
            Tap(view.OnScreen(ui,secondStation.center));
            Assert(jet.goal==secondStation,"redirect patrol");
            Tap(StrategyRunKey.center);
            yield return Until(strategy.Ticks+125);
            Assert(jet.tile==secondStation&&jet.next==null,"new patrol station");
            Debug.Log($"COAST_PATROL_PASS width={hi.x-lo.x:F2} depth={hi.z-lo.z:F2}");
            StartStrategy(0);
            yield return Refresh();
            Tap(UpgradeKey.center);
            strategy.FinishTestUpgrade(workshop);
            yield return Refresh();
            Buy(Kind.Repair);
            var mechanic=squad;
            var damaged=strategy.Units.Find(u=>u.team==LocalSide&&u.kind==Kind.Tank);
            damaged.tile=strategy.Tile(8,7);
            damaged.hp=100;
            mechanic.tile=strategy.Tile(7,7);
            view.ZoomMap(2.8f,CampaignArea.center,ui);
            view.CenterMap(damaged.tile.center);
            yield return Refresh();
            StrategyRightClick(view.OnScreen(ui,view.StrategyPosition(damaged)+Vector3.up*view.Height(damaged.kind)*.38f));
            Assert(mechanic.focus==damaged,"field repair order");
            Tap(StrategyRunKey.center);
            yield return Until(Battle.Hz);
            Assert(damaged.hp==115&&mechanic.shots==0,"field repair tick");
            yield return Capture("campaign-field-repair");
            Debug.Log("COAST_FIELD_REPAIR_PASS");
            strategy.Halt(mechanic);
            strategy.Units.RemoveAll(u=>u!=mechanic);
            var repairPost=strategy.Bases[1];
            repairPost.HP=60;
            mechanic.tile=strategy.Tile(repairPost.tile.col+2,repairPost.tile.row);
            view.CenterMap(strategy.Tile(repairPost.tile.col+1,repairPost.tile.row).center);
            yield return Until(Battle.Hz+1);
            Assert(mechanic.RepairSite==repairPost&&mechanic.next!=null,"automatic base approach");
            yield return Until(7*Battle.Hz);
            Assert(mechanic.next==null&&mechanic.tile.Distance(repairPost.tile)==1&&
                repairPost.HP>90&&repairPost.repairedUntil>strategy.Ticks,"mechanic repairs friendly base");
            yield return Capture("campaign-base-repair");
            Debug.Log("COAST_BASE_REPAIR_PASS");
            strategy.Halt(mechanic);
            mechanic.tile=strategy.Tile(repairPost.tile.col+4,repairPost.tile.row);
            repairPost.HP=50;
            repairPost.hitUntil=strategy.Ticks+30*Battle.Hz;
            view.CenterMap(strategy.Tile(repairPost.tile.col+2,repairPost.tile.row).center);
            yield return Refresh();
            StrategyRightClick(StrategyTag(repairPost).center);
            Assert(mechanic.baseDuty&&mechanic.RepairSite==repairPost,"base tag right click");
            HaltSquad();
            Assert(!mechanic.baseDuty,"stop manual base repair");
            StrategyRightClick(MapDot(RadarArea,repairPost.tile,strategy));
            Assert(mechanic.baseDuty&&mechanic.RepairSite==repairPost,"minimap repair order");
            HaltSquad();
            StrategyRightClick(view.OnScreen(ui,repairPost.tile.center));
            Assert(mechanic.baseDuty&&mechanic.RepairSite==repairPost,"right click base model");
            for(int i=0;i<22&&repairPost.HP==50;i++)yield return Until(strategy.Ticks+Battle.Hz);
            Assert(repairPost.HP==65&&mechanic.baseDuty&&mechanic.tile.Distance(repairPost.tile)==1,
                "repair after travelling more than three cells");
            yield return Capture("campaign-priority-repair");
            Debug.Log("COAST_PRIORITY_REPAIR_PASS");
            HaltSquad();
            repairPost.HP=repairPost.MaxHP;
            mechanic.tile=strategy.Tile(repairPost.tile.col+4,repairPost.tile.row);
            yield return Refresh();
            StrategyRightClick(StrategyTag(repairPost).center);
            Assert(mechanic.baseDuty&&mechanic.RepairSite==repairPost,"healthy base right click");
            for(int i=0;i<22&&mechanic.tile.Distance(repairPost.tile)>1;i++)
                yield return Until(strategy.Ticks+Battle.Hz);
            yield return Until(strategy.Ticks+Battle.Hz);
            Assert(mechanic.next==null&&mechanic.tile.Distance(repairPost.tile)==1&&
                mechanic.RepairSite==repairPost&&repairPost.HP==repairPost.MaxHP,"stay by full base");
            yield return Capture("campaign-repair-standby");
            var nearbyArmor=strategy.Produce(repairPost,Kind.Tank,LocalSide);
            Assert(nearbyArmor!=null,"deploy nearby tank");
            nearbyArmor.tile=strategy.Tile(mechanic.tile.col+1,mechanic.tile.row);
            nearbyArmor.hp=80;
            var parkedAt=mechanic.tile;
            yield return Until(strategy.Ticks+Battle.Hz);
            Assert(nearbyArmor.hp==95&&mechanic.servicingUnitUntil>strategy.Ticks&&
                mechanic.tile==parkedAt&&mechanic.next==null&&mechanic.RepairSite==repairPost,
                "service nearby armor without abandoning the base");
            yield return Capture("campaign-standby-unit");
            repairPost.HP-=40;
            yield return Until(strategy.Ticks+1);
            Assert(repairPost.HP==repairPost.MaxHP-25&&mechanic.baseDuty&&mechanic.servicingUnitUntil==0&&
                nearbyArmor.hp==95,"immediate standby repair");
            yield return Capture("campaign-standby-response");
            yield return Until(strategy.Ticks+3*Battle.Hz);
            Assert(repairPost.HP==repairPost.MaxHP&&mechanic.RepairSite==repairPost&&
                nearbyArmor.hp==110&&mechanic.tile==parkedAt,"stationary service after recovery");
            Debug.Log("COAST_STANDBY_UNIT_PASS");
            repairPost.HP-=20;
            yield return Until(strategy.Ticks+1);
            Assert(repairPost.HP==repairPost.MaxHP-5,"repeat repair without another order");
            yield return Until(strategy.Ticks+Battle.Hz);
            Assert(repairPost.HP==repairPost.MaxHP,"station restored");
            Press(view.StrategyPoint(ui,mechanic));
            Release(StrategyTag(repairPost).center);
            Assert(!mechanic.baseDuty&&mechanic.goal==repairPost.tile,"drag into a healthy base for service");
            Debug.Log("COAST_STANDBY_REPAIR_PASS");
            // Isolate the long two-patient dispatch from enemy reinforcements.
            // The campaign replay below starts a fresh match with the AI enabled.
            StartStrategy(0,new StrategyMatch(false,0));
            // Place the patient before the first render. An existing actor
            // would still be walking from spawn when the escort click lands.
            var wounded=strategy.Units.Find(u=>u.team==LocalSide&&u.kind==Kind.Infantry);
            wounded.tile=strategy.Tile(9,8);
            wounded.hp=70;
            yield return Refresh();
            Buy(Kind.Medic);
            var medic=squad;
            medic.tile=strategy.Tile(8,8);
            view.ZoomMap(3.1f,CampaignArea.center,ui);
            view.CenterMap(wounded.tile.center);
            yield return Refresh();
            StrategyRightClick(view.StrategyPoint(ui,wounded));
            Assert(medic.focus==wounded,"medic escort");
            Tap(StrategyRunKey.center);
            yield return Until(Battle.Hz);
            Assert(wounded.hp==85&&medic.shots==0,"medic treatment");
            yield return Capture("campaign-medic");
            Debug.Log("COAST_MEDIC_PASS");
            strategy.Halt(medic);
            wounded.tile=strategy.Tile(11,8);
            view.CenterMap(strategy.Tile(10,8).center);
            yield return Until(2*Battle.Hz);
            Assert(medic.autoSupport&&medic.focus==wounded&&medic.next!=null,"automatic medic approach");
            yield return Capture("campaign-auto-support");
            yield return Until(16*Battle.Hz);
            Assert(medic.tile.Distance(wounded.tile)<=1&&wounded.hp>85,"automatic medic treatment");
            Debug.Log("COAST_AUTO_SUPPORT_PASS");
            strategy.Halt(medic);
            strategy.Units.RemoveAll(u=>u!=medic&&u!=wounded);
            var aidPost=strategy.Bases[1];
            medic.tile=strategy.Tile(aidPost.tile.col+4,aidPost.tile.row);
            wounded.hp=wounded.Spec.hp;
            wounded.tile=strategy.Tile(aidPost.tile.col+2,aidPost.tile.row);
            view.CenterMap(wounded.tile.center);
            yield return Refresh();
            StrategyRightClick(MapDot(RadarArea,aidPost.tile,strategy));
            Assert(medic.baseDuty&&medic.SupportSite==aidPost,"minimap medic station");
            HaltSquad();
            Assert(!medic.baseDuty,"stop medic standby");
            StrategyRightClick(StrategyTag(aidPost).center);
            Assert(medic.baseDuty&&medic.SupportSite==aidPost,"medic assignment by base tag");
            for(int i=0;i<22&&medic.tile.Distance(aidPost.tile)>1;i++)
                yield return Until(strategy.Ticks+Battle.Hz);
            yield return Until(strategy.Ticks+Battle.Hz);
            Assert(medic.tile.Distance(aidPost.tile)==1&&medic.next==null&&medic.baseDuty,"medic stands by");
            var medicPost=medic.tile;
            wounded.tile=strategy.Tile(medic.tile.col+1,medic.tile.row);
            yield return Capture("campaign-medic-standby");
            wounded.hp=50;
            yield return Until(strategy.Ticks+Battle.Hz);
            Assert(wounded.hp==65&&medic.servicingUnitUntil>strategy.Ticks&&medic.tile==medicPost&&
                medic.SupportSite==aidPost&&medic.next==null,"treat wounded infantry from aid post");
            yield return Capture("campaign-medic-aid");
            Debug.Log("COAST_MEDIC_STANDBY_PASS");
            wounded.tile=strategy.Tile(aidPost.tile.col+3,aidPost.tile.row);
            wounded.hp=wounded.Spec.hp-90;
            var secondPatient=strategy.Produce(aidPost,Kind.Infantry,LocalSide);
            Assert(secondPatient!=null,"second field patient");
            secondPatient.tile=strategy.Tile(aidPost.tile.col+2,aidPost.tile.row);
            secondPatient.hp-=60;
            yield return Until(strategy.Ticks+Battle.Hz/2);
            Assert(medic.focus==wounded&&medic.next!=null&&medic.SupportSite==aidPost,"field dispatch");
            yield return Capture("campaign-support-dispatch");
            Assert(secondPatient.hp==secondPatient.Spec.hp-60,"choose lower HP fraction over nearer patient");
            Debug.Log("COAST_SUPPORT_PRIORITY_PASS");
            secondPatient.tile=strategy.Tile(aidPost.tile.col+2,aidPost.tile.row+1);
            secondPatient.hp=wounded.hp-wounded.Spec.hp/10+1;
            var currentHop=medic.next;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==wounded&&medic.next==currentHop,"stay on course just below ten points");
            yield return Capture("campaign-moving-hold");
            int dispatchHP=--secondPatient.hp;
            int nextSwitch=strategy.Ticks+1+3*Battle.Hz;
            yield return Until(strategy.Ticks+2);
            Assert(medic.focus==secondPatient&&medic.next==currentHop&&currentHop!=null&&
                medic.SupportSite==aidPost,"change medical target en route");
            yield return Capture("campaign-moving-triage");
            Debug.Log("COAST_MOVING_TRIAGE_PASS");
            Debug.Log("COAST_MOVING_THRESHOLD_PASS");
            int priorHP=wounded.hp;
            wounded.hp=wounded.Spec.hp/5+1;
            yield return Until(nextSwitch-1);
            Assert(medic.focus==secondPatient&&medic.SupportSite==aidPost,"hold target for three seconds");
            yield return Capture("campaign-support-cooldown");
            Debug.Log("COAST_SUPPORT_COOLDOWN_PASS");
            wounded.hp=priorHP;
            for(int i=0;i<16&&secondPatient.hp==dispatchHP;i++)yield return Until(strategy.Ticks+Battle.Hz);
            int treatedHP=dispatchHP+StrategyMatch.RepairRate;
            Assert(secondPatient.hp==treatedHP&&medic.focus==secondPatient&&medic.next==null&&
                medic.servicingUnitUntil>strategy.Ticks,"keep treating after first pulse");
            // Keep both positions on the outer ring near the road so the AI does not reach the aid post during this drill.
            wounded.tile=strategy.Tile(aidPost.tile.col+2,aidPost.tile.row-2);
            wounded.hp=secondPatient.hp-wounded.Spec.hp/10+1;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==secondPatient&&medic.next==null,"stay below ten percentage points");
            yield return Capture("campaign-treatment-start");
            wounded.hp--;
            yield return Until(strategy.Ticks+2);
            Assert(medic.focus==wounded&&medic.next!=null&&medic.SupportSite==aidPost&&
                secondPatient.hp==treatedHP&&!medic.returningToBase,"change target during treatment");
            yield return Capture("campaign-treatment-triage");
            Debug.Log("COAST_TREATMENT_TRIAGE_PASS");
            Debug.Log("COAST_TREATMENT_THRESHOLD_PASS");
            int criticalHealth=wounded.hp;
            for(int i=0;i<16&&wounded.hp==criticalHealth;i++)yield return Until(strategy.Ticks+Battle.Hz);
            Assert(wounded.hp==criticalHealth+StrategyMatch.RepairRate&&medic.focus==wounded&&
                medic.SupportSite==aidPost,"treat the newly critical infantry");
            yield return Capture("campaign-continuous-support");
            Debug.Log("COAST_CONTINUOUS_SUPPORT_PASS");
            for(int i=0;i<90&&!medic.returningToBase;i++)yield return Until(strategy.Ticks+Battle.Hz);
            Assert(medic.returningToBase&&wounded.hp==wounded.Spec.hp&&secondPatient.hp==secondPatient.Spec.hp&&medic.SupportSite==aidPost,
                $"return to post after treatment ({wounded.hp}, {secondPatient.hp}, {medic.returningToBase})");
            yield return Capture("campaign-support-return");
            // Observe arrival before fresh enemy fire can trigger a new dispatch.
            for(int i=0;i<10*Battle.Hz&&medic.returningToBase;i++)yield return Until(strategy.Ticks+1);
            Assert(medic.next==null&&medic.SupportSite==aidPost&&medic.tile.Distance(aidPost.tile)<=1&&
                !medic.returningToBase,"back on duty");
            Debug.Log("COAST_BASE_DISPATCH_PASS");
            wounded.hp=wounded.Spec.hp/2;
            for(int i=0;i<Battle.Hz&&medic.focus!=wounded;i++)yield return Until(strategy.Ticks+1);
            Assert(medic.focus==wounded,"emergency drill dispatch");
            secondPatient.hp=secondPatient.Spec.hp*4/10;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==secondPatient,"normal switch before emergency");
            wounded.hp=wounded.Spec.hp/5+1;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==secondPatient,"above emergency threshold");
            yield return Capture("campaign-emergency-before");
            wounded.hp--;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==wounded&&medic.SupportSite==aidPost,"immediate emergency switch");
            yield return Capture("campaign-emergency-support");
            Debug.Log("COAST_EMERGENCY_SUPPORT_PASS");
            secondPatient.hp=secondPatient.Spec.hp/10+1;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==wounded,"hold emergency assignment just above ten percent");
            yield return Capture("campaign-rescue-before");
            secondPatient.hp--;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==secondPatient&&medic.SupportSite==aidPost,"immediate ten percent rescue");
            yield return Capture("campaign-rescue-switch");
            Debug.Log("COAST_RESCUE_PASS");
            wounded.hp=wounded.Spec.hp/10+1;
            secondPatient.hp=secondPatient.Spec.hp/2-1;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==secondPatient&&medic.SupportSite==aidPost,"hold new emergency patient below half");
            yield return Capture("campaign-stabilizing");
            secondPatient.hp++;
            yield return Until(strategy.Ticks+1);
            Assert(medic.focus==wounded&&medic.SupportSite==aidPost,"release emergency patient at half");
            yield return Capture("campaign-stabilized");
            Debug.Log("COAST_STABILIZE_PASS");
            StartStrategy(0);
            yield return Refresh();
            yield return CheckBoxSelection();
            StartStrategy(0);
            yield return Refresh();
            yield return CheckRallyPoint();
            StartStrategy(0);
            yield return Refresh();
            yield return CheckQueuedOrders();
            StartStrategy(0);
            yield return Refresh();
            yield return CheckControlGroups();
            StartStrategy(0);
            Assert(controlGroups[1]==null&&baseGroups[9]==null&&activeControlGroup<0,"clear groups on restart");
            strategy.Bases[1].team=0;
            strategy.RefreshVision();
            yield return Refresh();
            Buy(Kind.Tank);
            SelectBase(workshop);
            yield return Refresh();
            int beforeRejected=workshop.gold;
            Tap(StrategyShopKey(0).center);
            strategy.FinishTestProduction();
            Assert(strategy.Population(1)==(24,24)&&ShowProduction&&workshop.gold==beforeRejected&&
                strategy.Error.Contains("인구"),"full population blocks purchase");
            yield return Capture("academy-cap");
            Tap(UpgradeKey.center);
            strategy.FinishTestUpgrade(workshop);
            yield return Refresh();
            Buy(Kind.Infantry);
            Assert(strategy.Population(1)==(26,32),"expanded supply permits purchase");
            Debug.Log("COAST_POPULATION_UI_PASS");
            StartStrategy(0);
            yield return CheckVisibleKind();
            StartStrategy(0);
            yield return Refresh();
            yield return CheckRadarAttack();
            StartStrategy(0);
            yield return Refresh();
            yield return CheckRadarAlerts();
            StartStrategy(0);
            yield return Refresh();
            yield return CheckStack();
            StartStrategy(0);
            yield return Refresh();
            yield return CheckOrders();
            // Keep the visibility check independent of the campaign's reinforcement route.
            StartStrategy(0,StrategyTests.ForestPatrol(out var scoutTank,out var ambusher,out _));
            yield return Refresh();
            Assert(ambusher.Ambushing&&!strategy.Spotted(ambusher)&&!view.HasStrategyActor(ambusher),"AI conceals forest guards");
            view.ZoomMap(2.4f,CampaignArea.center,ui);
            view.CenterMap(ambusher.tile.center);
            yield return Capture("strategy-enemy-hidden");
            strategy.SetHoldFire(scoutTank,true);
            strategy.Order(scoutTank,strategy.Tile(9,9));
            ToggleOrders();
            while(strategy.Ticks<26*Battle.Hz&&ambusher.ambushTick<0)yield return Until(strategy.Ticks+1);
            yield return Refresh();
            Assert(ambusher.Rearming&&ambusher.lastVictim==scoutTank&&strategy.Spotted(ambusher)&&
                view.HasStrategyActor(ambusher)&&strategy.ExposureLeft(ambusher)>0,"AI surprise and reveal");
            yield return Capture("strategy-enemy-ambush");
            Debug.Log("COAST_ENEMY_AMBUSH_PASS");
            OverviewMap();
            StartStrategy(0);
            yield return Refresh();
            var opening=strategy.Units.FindAll(u=>u.team==1);
            int[] goals={2,3,4,5,4};
            for(int i=0;i<opening.Count;i++)
            {
                var u=opening[i];
                Tap(view.OnScreen(ui,view.StrategyPosition(u)+Vector3.up*view.Height(u.kind)*.38f));
                Assert(squad==u,"unit pick "+u.kind);
                Base(goals[i]);
                Assert(u.goal==strategy.Bases[goals[i]].tile,"order "+u.kind);
            }
            for(int i=0;i<4;i++)
            {
                Base(i%2);
                yield return Refresh();
                Buy(i==3?Kind.Infantry:Kind.Tank);Base(i==3?3:4+i%2);
            }
            AdvanceStrategy(.1f);
            Assert(strategy.Ticks==0,"planning");
            yield return Capture("strategy-order");
            Tap(StrategyRunKey.center);
            yield return Until(18*Battle.Hz);
            yield return Capture("strategy-capture");
            yield return Until(36*Battle.Hz);
            Assert(strategy.Owned(1)==4,"neutral sites");
            strategy.Order(opening[0],strategy.Bases[4].tile);
            strategy.Order(opening[1],strategy.Bases[5].tile);
            foreach(var occupier in strategy.Units)
                if(occupier.team==1&&occupier.CanCapture&&occupier!=opening[0])strategy.Order(occupier,strategy.Bases[5].tile);
            yield return Capture("strategy-battle");
            // Reinforce every four seconds and keep the siege screenshot at 40 s.
            for(int sec=36;sec<=300&&!strategy.Finished;sec+=4)
            {
                yield return Until(sec*Battle.Hz);
                if(sec==40)yield return Capture("strategy-siege");
                if(strategy.Finished)break;
                foreach(var site in strategy.Bases)
                {
                    // Reinforce with a capture squad as soon as the base can afford one.
                    if(site.team!=1||site.gold<Rules.Get(Kind.Infantry).cost)continue;
                    StrategyBase target=null;
                    foreach(var enemy in strategy.Bases)
                        if(enemy.team==2&&(target==null||site.tile.Distance(enemy.tile)<site.tile.Distance(target.tile)))target=enemy;
                    int squads=strategy.Units.FindAll(u=>u.team==1&&u.CanCapture).Count;
                    var kind=site==strategy.Bases[0]&&site.built==2?Kind.AA:squads<3?Kind.Infantry:Kind.Tank;
                    var reinforcement=strategy.Produce(site,kind,1);
                    if(reinforcement!=null)strategy.Order(reinforcement,target.tile);
                }
                foreach(var idle in strategy.Units)
                {
                    if(idle.team!=1||idle.goal!=null||idle.tile.site?.captor==1)continue;
                    StrategyBase nearest=null;
                    foreach(var enemy in strategy.Bases)
                        if(enemy.team==2&&(!Rules.Sea(idle.kind)||enemy.port)&&
                           (nearest==null||idle.tile.Distance(enemy.tile)<idle.tile.Distance(nearest.tile)))nearest=enemy;
                    if(nearest!=null)strategy.Order(idle,nearest.tile);
                }
            }
            Assert(strategy.Won&&WonMission(0),"win");
            Debug.Log("COAST_STRATEGY_WIN "+strategy.Time);
            yield return Capture("strategy-win");
            Tap(StrategyResumeKey.center);
            yield return Refresh();
            Assert(briefing&&strategy.mission==1&&WonMission(0)&&campaignLevel==1,"next mission");
            Tap(MissionCard(0).center);
            yield return Refresh();
            Assert(campaignLevel==Mathf.Min(bestLevels[0]+1,10),"recommend next level");
            Tap(CampaignLevelButton(5).center);
            Tap(AcceptKey.center);
            yield return Refresh();
            Tap(UpgradeKey.center);
            strategy.FinishTestUpgrade(workshop);
            yield return Refresh();
            Buy(Kind.Artillery);var gun=squad;
            var enemyTank=strategy.Units.Find(u=>u.team==2&&u.kind==Kind.Tank);
            var scout=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Heli);
            var start=scout.tile;
            var contact=enemyTank.tile;
            yield return Refresh();
            Assert(!strategy.Spotted(enemyTank)&&!view.HasStrategyActor(enemyTank),"hidden tank model");
            var dark=view.StrategyPoint(ui,enemyTank);
            Assert(view.StrategyPick(strategy,ui,dark)==null,"hidden tank pick");
            Tap(dark);
            Assert(gun.focus==null,"hidden tank target");
            scout.tile=strategy.Tile(11,10);
            strategy.RefreshVision();
            yield return Refresh();
            Assert(strategy.Spotted(enemyTank)&&view.HasStrategyActor(enemyTank),"scouted tank");
            Tap(view.StrategyPoint(ui,enemyTank));
            Assert(gun.focus==enemyTank,"attack");
            PickUnit(scout);
            ui.pointer=view.StrategyPoint(ui,scout);
            yield return Capture("strategy-sight");
            ClearCommand();
            Tap(view.StrategyPoint(ui,enemyTank));
            Assert(squad==enemyTank,"inspect visible enemy");
            scout.tile=start;
            strategy.RefreshVision();
            yield return Refresh();
            Assert(squad==null&&!view.HasStrategyActor(enemyTank)&&gun.focus==null&&gun.goal==contact,"hide lost contact");
            Debug.Log("COAST_FOG_PASS");
            var patrol=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Tank);
            var departure=patrol.tile;
            patrol.tile=strategy.Tile(9,6);
            enemyTank.tile=strategy.Tile(11,6);
            strategy.RefreshVision();
            PickUnit(patrol);
            ui.pointer=view.OnScreen(ui,patrol.tile.center);
            yield return Refresh();
            Assert(!strategy.Visible(enemyTank.tile)&&!view.HasStrategyActor(enemyTank),"ridge hides tank");
            yield return Capture("strategy-ridge");
            var batteryStart=gun.tile;
            gun.tile=strategy.Tile(8,6);
            scout.tile=strategy.Tile(8,5);
            strategy.RefreshVision();
            yield return Refresh();
            ui.pointer=view.StrategyPoint(ui,enemyTank);
            yield return Refresh();
            Assert(strategy.Spotted(enemyTank)&&!strategy.HasFireLine(patrol,patrol.tile,enemyTank.tile)&&
                view.RouteTicks>0,"tank needs new firing position");
            yield return Capture("strategy-direct");
            PickUnit(gun);
            ui.pointer=view.StrategyPoint(ui,enemyTank);
            yield return Refresh();
            Assert(strategy.HasFireLine(gun,gun.tile,enemyTank.tile)&&!strategy.ClearSight(gun.tile,enemyTank.tile)&&
                view.RouteTicks==0,"artillery can hold position");
            yield return Capture("strategy-indirect");
            Debug.Log("COAST_RIDGE_FIRE_PASS");
            gun.tile=batteryStart;
            scout.tile=start;
            PickUnit(patrol);
            patrol.tile=strategy.Tile(10,6);
            strategy.RefreshVision();
            ui.pointer=view.OnScreen(ui,patrol.tile.center);
            yield return Refresh();
            Assert(StrategyMatch.Sight(patrol)==5&&view.HasStrategyActor(enemyTank),"hill reveals tank");
            yield return Capture("strategy-hill");
            PickUnit(enemyTank);
            enemyTank.tile=strategy.Tile(8,8);
            strategy.RefreshVision();
            yield return Refresh();
            Assert(strategy.Visible(enemyTank.tile)&&squad==null&&!view.HasStrategyActor(enemyTank),"forest conceals tank");
            Assert(view.StrategyPick(strategy,ui,view.StrategyPoint(ui,enemyTank))==null,"concealed tank pick");
            patrol.tile=strategy.Tile(9,6);
            strategy.RefreshVision();
            PickUnit(patrol);
            ui.pointer=view.OnScreen(ui,enemyTank.tile.center);
            yield return Refresh();
            Assert(view.HasStrategyActor(enemyTank),"forest contact at two");
            yield return Capture("strategy-forest");
            patrol.tile=departure;
            enemyTank.tile=contact;
            strategy.RefreshVision();
            yield return Refresh();
            Debug.Log("COAST_TERRAIN_VISION_PASS");
            PickUnit(gun);
            var land=strategy.Tile(6,7);
            Tap(view.OnScreen(ui,land.center));
            Assert(gun.goal==land,"move");
            var sea=strategy.Tile(9,0);
            Tap(view.OnScreen(ui,sea.center));
            Assert(gun.goal==land,"terrain");
            var ship=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Frigate);
            Press(view.OnScreen(ui,view.StrategyPosition(ship)));Release(view.OnScreen(ui,sea.center));
            Assert(ship.goal==sea,"drag");
            Tap(StrategyRunKey.center);
            yield return Until(2*Battle.Hz);
            Tap(StrategyRunKey.center);AdvanceStrategy(.15f);
            Assert(ordersOnly&&strategy.Ticks==2*Battle.Hz,"pause");
            yield return Capture("strategy-pause");
            // A battery fires from the same forest, then returns to concealment on hold.
            var woods=strategy.Tile(8,8);
            strategy.Halt(gun);
            gun.next=null;
            gun.elapsed=0;
            gun.tile=woods;
            scout.tile=strategy.Tile(8,4);
            enemyTank.tile=strategy.Tile(10,6);
            strategy.RefreshVision();
            PickUnit(gun);
            ui.pointer=view.OnScreen(ui,woods.center);
            yield return Refresh();
            Assert(!strategy.Spotted(gun,2)&&strategy.Spotted(enemyTank),"concealed gun before firing");
            Tap(StrategyRunKey.center);
            yield return Until(strategy.Ticks+1);
            Assert(strategy.Spotted(gun,2)&&strategy.ExposureLeft(gun)>0,"firing reveals gun");
            yield return Refresh();
            Tap(FireControlKey.center);
            Assert(gun.holdFire,"fire control");
            yield return Until(strategy.Ticks+Battle.Hz);
            ui.pointer=view.OnScreen(ui,woods.center);
            yield return Capture("strategy-exposed");
            Tap(AmbushKey.center);
            Assert(gun.holdFire&&!gun.Ambushing,"Cannot ambush during exposure");
            yield return Until(gun.exposedUntil);
            Assert(!strategy.Spotted(gun,2)&&gun.shots==1,"hold to hide again");
            yield return Capture("strategy-concealed");
            Tap(FireControlKey.center);
            Assert(!gun.holdFire,"resume fire");

            // Check player selection and rendering when a distant enemy fires and disappears.
            gun.tile=batteryStart;
            enemyTank.tile=contact;
            strategy.Bases[4].gold=400;
            var flak=strategy.Produce(strategy.Bases[4],Kind.AA,2);
            flak.tile=woods;
            scout.tile=strategy.Tile(11,8);
            strategy.RefreshVision();
            ClearCommand();
            yield return Refresh();
            Assert(!view.HasStrategyActor(flak),"concealed enemy");
            yield return Until(strategy.Ticks+1);
            yield return Refresh();
            Assert(view.HasStrategyActor(flak)&&strategy.Spotted(flak),"revealed enemy");
            Tap(view.StrategyPoint(ui,flak));
            Assert(squad==flak,"inspect exposed enemy");
            strategy.SetHoldFire(flak,true);
            yield return Until(flak.exposedUntil);
            yield return Refresh();
            Assert(squad==null&&!view.HasStrategyActor(flak)&&!strategy.Spotted(flak),"lost exposed enemy");
            Debug.Log("COAST_FOREST_EXPOSURE_PASS");
            var foot=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Infantry);
            flak.tile=strategy.Tile(18,8);
            scout.tile=start;
            gun.tile=patrol.tile=foot.tile=woods;
            enemyTank.tile=strategy.Tile(11,8);
            strategy.RefreshVision();
            PickStack(woods);
            yield return Refresh();
            Assert(pickedUnits.Count==3,"forest stack");
            Tap(AmbushKey.center);
            yield return Refresh();
            Assert(pickedUnits.TrueForAll(u=>u.Ambushing),"arm forest stack");
            Tap(AmbushKey.center);
            yield return Refresh();
            Assert(pickedUnits.TrueForAll(u=>!u.Ambushing),"cancel forest ambush");
            Tap(AmbushKey.center);
            ui.pointer=view.OnScreen(ui,woods.center);
            yield return Capture("strategy-ambush");
            Assert(strategy.Order(enemyTank,strategy.Tile(10,8)),"approach ambush");
            int hpBeforeAmbush=enemyTank.hp;
            int deadline=strategy.Ticks+Battle.Hz*4;
            while(enemyTank.Location.Distance(woods)>2&&strategy.Ticks<deadline)
            {
                Assert(pickedUnits.TrueForAll(u=>u.Ambushing),"ambush fired too early");
                yield return Until(strategy.Ticks+1);
            }
            Assert(pickedUnits.TrueForAll(u=>!u.Ambushing&&u.ambushTick==strategy.Ticks&&u.lastVictim==enemyTank),
                "synchronized opening shots");
            int volley=foot.Spec.damage+patrol.Spec.damage+gun.Spec.damage;
            Assert(hpBeforeAmbush-enemyTank.hp==2*volley,"double damage from each ambusher");
            Debug.Log($"COAST_AMBUSH_DAMAGE_PASS {volley} -> {hpBeforeAmbush-enemyTank.hp}");
            yield return Capture("strategy-surprise");
            Debug.Log("COAST_AMBUSH_PASS");
            Tap(AmbushKey.center);
            Assert(pickedUnits.TrueForAll(u=>!u.Ambushing),"Stack rearm blocked");
            Tap(FireControlKey.center);
            strategy.Halt(enemyTank);
            enemyTank.tile=strategy.Tile(10,8);
            enemyTank.next=null;
            enemyTank.elapsed=0;
            strategy.SetHoldFire(enemyTank,true);
            yield return Until(gun.exposedUntil);
            yield return Refresh();
            Tap(AmbushKey.center);
            Tap(AutoAmbushKey.center);
            Assert(pickedUnits.Count==3&&pickedUnits.TrueForAll(u=>!u.Ambushing&&u.holdFire),
                "Cannot ambush under close observation");
            yield return Capture("strategy-detected");
            enemyTank.tile=contact;
            enemyTank.next=null;
            enemyTank.elapsed=0;
            strategy.RefreshVision();
            yield return Refresh();
            Tap(AmbushKey.center);
            Assert(pickedUnits.Count==3&&pickedUnits.TrueForAll(u=>u.Ambushing),"Rearm when hidden");
            Debug.Log("COAST_REAMBUSH_PASS");
            yield return Refresh();
            Tap(AutoAmbushKey.center);
            Assert(pickedUnits.TrueForAll(u=>u.AutoAmbush&&u.Ambushing),"Upgrade to automatic ambush");
            yield return Refresh();
            Tap(AutoAmbushKey.center);
            Assert(pickedUnits.TrueForAll(u=>!u.AutoAmbush&&!u.Ambushing),"Cancel automatic ambush");
            yield return Refresh();
            Tap(AutoAmbushKey.center);
            Assert(pickedUnits.TrueForAll(u=>u.AutoAmbush&&u.Ambushing),"Enable automatic ambush");
            // A one-hex wreck keeps the ambushers two hexes away out of the fire.
            var trigger=strategy.TestVehicle(Kind.AA,2,strategy.Tile(10,8));
            trigger.hp=Math.Min(trigger.hp,volley);
            yield return Until(strategy.Ticks+1);
            Assert(trigger.hp==0&&pickedUnits.TrueForAll(u=>u.Rearming&&u.holdFire&&u.ambushTick==strategy.Ticks),
                "Stack automatically ceases fire");
            yield return Until(gun.exposedUntil-3*Battle.Hz);
            yield return Capture("strategy-auto-wait");
            // A second observer reaches the woods just before the ceasefire expires.
            yield return Until(gun.exposedUntil-1);
            strategy.Halt(flak);
            flak.next=null;
            flak.elapsed=0;
            flak.tile=strategy.Tile(10,8);
            // The observer steps onto the AA wreck just in time for its fifth fire pulse.
            int fireDamage=Rules.BlastFor(trigger.kind).FireDamage(flak.kind,flak.Location.Distance(trigger.Location));
            Assert(fireDamage==3,"New observer occupies the burning AA hex");
            int beforeResume=flak.hp;
            yield return Until(gun.exposedUntil);
            Assert(pickedUnits.TrueForAll(u=>u.AmbushCombat&&!u.holdFire)&&
                gun.lastShotTick==strategy.Ticks&&patrol.lastShotTick==strategy.Ticks&&
                foot.lastShotTick==strategy.Ticks&&foot.lastVictim==flak&&foot.Location.Distance(flak.Location)==2&&
                beforeResume-flak.hp==volley+fireDamage,"Normal return fire plus one wreck fire pulse");
            yield return Capture("strategy-auto-combat");
            Debug.Log("COAST_AUTO_RETURN_FIRE_PASS");
            int beforeFollowUp=flak.hp;
            yield return Until(foot.ready);
            Assert(foot.lastShotTick==strategy.Ticks&&foot.lastVictim==flak&&foot.Location.Distance(flak.Location)==2&&
                beforeFollowUp-flak.hp==foot.Spec.damage,"Infantry keeps firing at two");
            Debug.Log("COAST_INFANTRY_RETURN_FIRE_PASS");
            strategy.Halt(flak);
            flak.next=null;
            flak.elapsed=0;
            flak.tile=strategy.Tile(18,8);
            yield return Until(foot.exposedUntil);
            Assert(pickedUnits.Count==3&&pickedUnits.TrueForAll(u=>u.AutoAmbush&&u.Ambushing),
                "Stack automatically rearms");
            yield return Capture("strategy-auto-ambush");
            Debug.Log("COAST_AUTO_AMBUSH_PASS");
            Tap(StrategyPauseKey.center);
            yield return Refresh();
            Tap(StrategyRetryKey.center);
            yield return Refresh();
            Tap(AcceptKey.center);
            yield return Refresh();
            Tap(StrategyRunKey.center);
            yield return Until(360*Battle.Hz);
            Assert(strategy.Finished&&!strategy.Won,"defeat");
            yield return Capture("strategy-loss");
            Tap(StrategyHomeKey.center);
            Assert(strategy==null&&front==Front.Title,"return");
            yield return Capture("strategy-return");
            Tap(StrategyKey.center);
            yield return Refresh();
            Assert(briefing,"reopen campaign");
            Tap(AcceptKey.center);
            yield return Refresh();
            CheckOverview();
        }

        bool CameraCentered(StrategyTile tile)
        {
            var ground=tile.center;
            ground.y=0;
            return Vector2.Distance(view.OnScreen(ui,ground),CampaignArea.center)<2;
        }

        IEnumerator CheckRadarDrag(string mode)
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException(mode+" minimap drag: "+step);
            }
            foreach(var tile in strategy.Tiles)
                Check(RadarTileAt(MapDot(RadarArea,tile,strategy))==tile,"hex coordinate round trip");
            var unit=squad;
            var goal=unit?.goal;
            var site=workshop;
            bool hadBase=baseSelected;
            float zoom=view.CampaignZoom;
            var start=strategy.Tile(strategy.Columns/3,strategy.Rows/2-1);
            var end=strategy.Tile(strategy.Columns*2/3,strategy.Rows/2);
            var from=MapDot(RadarArea,start,strategy);
            var to=MapDot(RadarArea,end,strategy);
            Press(from,BoxMode.Replace);
            StrategyMove(from);
            yield return null;yield return null;
            Check(pressed&&radarPress&&button==null&&CameraCentered(start),"press");
            StrategyMove(to);
            yield return Capture(mode+"-minimap-drag");
            Check(pressed&&!DrawingBox&&CameraCentered(end)&&view.CampaignZoom==zoom,"follow before release");
            StrategyMove(CampaignArea.center);
            yield return null;yield return null;
            var corner=strategy.Tile(strategy.Columns-1,0);
            Check(!OnBoard(CampaignArea.center)&&CampaignArea.Contains(view.OnScreen(ui,corner.center)),"edge clamp");
            StrategyMove(from);
            yield return null;yield return null;
            Check(CameraCentered(start),"reenter");
            Release(CampaignArea.center);
            yield return null;yield return null;
            Check(!pressed&&!radarPress&&OnBoard(CampaignArea.center),"release outside");
            // Release outside the minimap pans to its edge. Start this check away from the clamp.
            Tap(from);
            yield return null;yield return null;
            Check(CameraCentered(start),"middle drag origin");
            // A physical mouse motion up and right moves the ground up and right.
            var before=view.OnScreen(ui,start.center);
            var delta=new Vector2(20,14)*ui.Scale;
            PanWithMiddleButton(delta);
            yield return null;yield return null;
            var travel=view.OnScreen(ui,start.center)-before;
            Check(Vector2.Distance(travel,new Vector2(20,-14))<1,"middle drag direction");
            PanWithMiddleButton(-delta);
            yield return null;yield return null;
            Check(CameraCentered(start)&&view.CampaignZoom==zoom,"reverse middle drag without zoom");
            Debug.Log("COAST_MIDDLE_DRAG_PASS "+mode);
            Check(squad==unit&&unit?.goal==goal&&workshop==site&&hadBase==baseSelected,"selection and orders");
            Press(from,BoxMode.Replace);
            StrategyMove(to);
            CancelGesture();
            Check(!radarPress&&!pressed&&OnBoard(CampaignArea.center),"cancel");
            Debug.Log("COAST_RADAR_DRAG_PASS "+mode);
            Tap(from);
            yield return null;yield return null;
            var origin=view.OnScreen(ui,start.center);
            ScrollAtEdge(new Vector2(ui.W,0),.02f);
            yield return null;yield return null;
            var shift=view.OnScreen(ui,start.center)-origin;
            Check(shift.x<-5&&shift.y>5,"edge scroll up and right");
            ScrollAtEdge(new Vector2(0,ui.H),.02f);
            yield return null;yield return null;
            Check(CameraCentered(start),"edge scroll down and left");
            ScrollAtEdge(new Vector2(ui.W+1,0),.02f);
            ScrollAtEdge(CampaignArea.center,.02f);
            Press(from,BoxMode.Replace);
            ScrollAtEdge(Vector2.zero,.02f);
            CancelGesture();
            yield return null;yield return null;
            Check(CameraCentered(start),"edge guard");
            Debug.Log("COAST_EDGE_SCROLL_PASS "+mode);
            view.CenterMap(end.center);
            yield return null;yield return null;
        }

        IEnumerator CheckRadarAttack()
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Minimap attack: "+step+" "+strategy.Error);
            }
            Vector2 Dot(StrategyTile t)=>MapDot(RadarArea,t,strategy);
            var tank=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Tank);
            var heli=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Heli);
            var foe=strategy.Units.Find(u=>u.team==2&&u.kind==Kind.Tank);
            var home=foe.tile;
            PickUnit(tank);
            StrategyRightClick(Dot(home));
            Check(!radarAttack&&tank.goal==home&&tank.focus==null,"fog gives only a move order");
            foe.tile=strategy.Tile(5,10);
            strategy.RefreshVision();
            strategy.SetHoldFire(tank,true);
            pickedUnits.Add(heli);
            var cameraBefore=Camera.main.transform.position;
            StrategyRightClick(Dot(foe.tile));
            Check(radarAttack&&tank.focus==foe&&heli.focus==foe&&!tank.holdFire,"group locks contact");
            yield return Capture("campaign-minimap-attack");
            Check(cameraBefore==Camera.main.transform.position,"no camera jump");
            foe.tile=strategy.Tile(4,9);
            strategy.RefreshVision();
            Check(tank.goal==foe.tile&&heli.goal==foe.tile,"follow moving enemy");
            strategy.Tick();
            Check(tank.lastVictim==foe,"fire on designated unit");
            foe.tile=home;
            strategy.RefreshVision();
            Check(!strategy.Spotted(foe)&&tank.focus==null&&heli.focus==null,"break tracking in fog");

            strategy.Units.RemoveAll(u=>u.team!=1);
            var site=strategy.Bases[5];
            tank.tile=strategy.Tile(18,10);
            tank.next=null;
            tank.ready=0;
            strategy.RefreshVision();
            PickUnit(tank);
            int before=site.HP,balance=site.gold;
            StrategyRightClick(Dot(site.tile)+Vector2.right*4);
            Check(tank.goal==site.tile&&tank.focus==null&&radarAttack,"base icon");
            strategy.Tick();
            Check(tank.lastBase==site&&site.HP<before&&site.gold==balance,"damage base");
            Debug.Log("COAST_RADAR_ATTACK_PASS campaign");
        }

        IEnumerator CheckRadarAlerts()
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Minimap warning: "+step);
            }
            var defender=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Tank);
            var gun=strategy.Units.Find(u=>u.team==2&&u.kind==Kind.Tank);
            var raider=strategy.Units.Find(u=>u.team==2&&u.kind==Kind.Infantry);
            var site=strategy.Bases[1];
            strategy.Units.RemoveAll(u=>u!=defender&&u!=gun&&u!=raider);
            defender.tile=strategy.Tile(6,6);
            gun.tile=strategy.Tile(7,6);
            raider.tile=strategy.Tile(3,10);
            strategy.RefreshVision();
            Check(Array.TrueForAll(radarAlerts,a=>a.until==0),"clean start");
            Time.captureFramerate=30;
            strategy.Tick();
            Check(gun.lastVictim==defender&&raider.lastBase==site,"both targets under fire");
            var unitAlert=radarAlerts[defender.Location.id];
            var baseAlert=radarAlerts[site.tile.id];
            float now=Time.unscaledTime;
            Check(unitAlert.Pulse(now)==1&&baseAlert.Pulse(now)==1,"unit and base light up");
            Check(radarAlerts[gun.Location.id].until==0,"no enemy warning");
            Check(unitAlert.Pulse(now+.6f)==0&&unitAlert.Pulse(now+.8f)==1,"blink");
            Check(baseAlert.Pulse(now+3.1f)==0,"expiry");
            unitAlert.Trigger(now+1);
            Check(unitAlert.started==now&&unitAlert.Pulse(now+3.1f)==1,"sustained fire");
            yield return Capture("campaign-minimap-alert");
            Time.captureFramerate=4;
            Debug.Log("COAST_RADAR_ALERT_PASS campaign");
        }

        IEnumerator CheckRallyPoint()
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Production rally "+step+" "+strategy.Error);
            }
            var home=strategy.Bases[0];
            Tap(StrategyTag(home).center);
            home.gold=400;
            var goal=strategy.Tile(7,8);
            var point=view.OnScreen(ui,goal.center);
            StrategyRightClick(point);
            Check(ShowProduction&&home.rallyPoint==goal&&home.gold==400&&home.built==0,"map");
            Tap(StrategyShopKey(0).center);
            strategy.FinishTestProduction();
            Tap(StrategyShopKey(0).center);
            strategy.FinishTestProduction();
            Check(ShowProduction&&home.built==2&&strategy.Units.FindAll(u=>u.team==LocalSide&&u.goal==goal).Count==2,"repeat purchases");
            ui.pointer=point;
            yield return Capture("rally-point");
            var next=strategy.Tile(9,8);
            StrategyRightClick(MapDot(RadarArea,next,strategy));
            Check(home.rallyPoint==next,"minimap");
            StrategyRightClick(StrategyTag(home).center);
            Check(home.rallyPoint==null&&strategy.Units.FindAll(u=>u.team==LocalSide&&u.goal==goal).Count==2,"clear");
            Tap(StrategyShopKey(0).center);
            strategy.FinishTestProduction();
            Check(squad?.kind==Kind.Infantry&&squad.goal==null,"normal purchase restored");
            Debug.Log("COAST_RALLY_POINT_PASS");
            var lead=strategy.Units.Find(u=>u.team==LocalSide&&u.kind==Kind.Tank);
            lead.tile=goal;
            strategy.RefreshVision();
            home.gold=400;
            Tap(StrategyTag(home).center);
            yield return null;yield return null;
            StrategyRightClick(view.StrategyPoint(ui,lead));
            Check(home.rallyLeader==lead&&home.gold==400&&ShowProduction,"friendly model");
            Tap(StrategyShopKey(0).center);
            strategy.FinishTestProduction();
            Tap(StrategyShopKey(0).center);
            strategy.FinishTestProduction();
            Check(ShowProduction&&strategy.Units.FindAll(u=>u.Escorting&&u.focus==lead).Count==2,"auto escort");
            ui.pointer=view.StrategyPoint(ui,lead);
            yield return Capture("rally-leader");
            StrategyRightClick(MapDot(RadarArea,next,strategy));
            Check(home.rallyLeader==null&&home.rallyPoint==next,"ground overrides leader");
            Tap(BasesKey.center);
            StrategyRightClick(MapDot(RadarArea,goal,strategy));
            Check(pickedBases.Count==2&&pickedBases.TrueForAll(b=>b.rallyLeader==lead),"group leader via radar");
            Tap(StrategyTag(home).center);
            StrategyRightClick(StrategyTag(home).center);
            Check(home.rallyPoint==null&&strategy.Bases[1].rallyLeader==lead,"independent leader reset");
            Debug.Log("COAST_RALLY_LEADER_PASS");
            var enemy=strategy.Units.Find(u=>u.team!=LocalSide&&u.kind==Kind.Tank);
            enemy.tile=next;
            strategy.RefreshVision();
            home.gold=400;
            yield return null;yield return null;
            StrategyRightClick(view.StrategyPoint(ui,enemy));
            Check(home.attackRally&&home.rallyUnit==enemy&&home.gold==400,"hostile model");
            Tap(StrategyShopKey(1).center);
            strategy.FinishTestProduction();
            Check(ShowProduction&&strategy.Units.Exists(u=>u.team==LocalSide&&u.focus==enemy),"automatic attack");
            ui.pointer=view.StrategyPoint(ui,enemy);
            yield return Capture("rally-attack-unit");
            var hostile=strategy.Bases[4];
            StrategyRightClick(StrategyTag(hostile).center);
            Check(home.attackRally&&home.rallyUnit==null&&home.rallyPoint==hostile.tile,"hostile base tag");
            Tap(StrategyShopKey(0).center);
            strategy.FinishTestProduction();
            Check(ShowProduction&&strategy.Units.Exists(u=>u.team==LocalSide&&u.goal==hostile.tile)&&
                strategy.Units.Exists(u=>u.team==LocalSide&&u.focus==enemy),"new purchases only");
            ui.pointer=StrategyTag(hostile).center;
            yield return Capture("rally-attack-base");
            Tap(BasesKey.center);
            StrategyRightClick(MapDot(RadarArea,next,strategy));
            Check(pickedBases.Count==2&&pickedBases.TrueForAll(b=>b.attackRally&&b.rallyUnit==enemy),"group attack via radar");
            StrategyRightClick(MapDot(RadarArea,hostile.tile,strategy));
            Check(pickedBases.TrueForAll(b=>b.attackRally&&b.rallyPoint==hostile.tile),"group siege via radar");
            Debug.Log("COAST_ATTACK_RALLY_PASS");
        }

        IEnumerator CheckQueuedOrders()
        {
            var tank=strategy.Units.Find(u=>u.team==LocalSide&&u.kind==Kind.Tank);
            var enemy=strategy.Units.Find(u=>u.team!=LocalSide&&u.kind==Kind.Tank);
            var foot=strategy.Units.Find(u=>u.team==LocalSide&&u.kind==Kind.Infantry);
            tank.tile=strategy.Tile(7,8);
            foot.tile=strategy.Tile(6,8);
            enemy.tile=strategy.Tile(10,9);
            strategy.RefreshVision();
            view.ZoomMap(2.2f,CampaignArea.center,ui);
            view.CenterMap(strategy.Tile(8,8).center);
            PickUnit(tank);
            yield return null;yield return null;
            Vector2 At(int x,int y)=>view.OnScreen(ui,strategy.Tile(x,y).center);
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException($"Queued orders {step} ({tank.goal?.col},{tank.goal?.row} + {tank.QueuedCount}) {strategy.Error}");
            }
            var keyboard=InputSystem.AddDevice<Keyboard>();
            var mouse=InputSystem.AddDevice<Mouse>();
            void InputAt(Vector2 point,MouseButton? button,params Key[] keys)
            {
                var state=new MouseState{position=ui.Pixel(point)};
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
                InputSystem.QueueStateEvent(mouse,button.HasValue?state.WithButton(button.Value):state);
                InputSystem.Update();
                StrategyInput();
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                InputSystem.QueueStateEvent(mouse,new MouseState{position=ui.Pixel(point)});
                InputSystem.Update();
                StrategyInput();
            }
            try
            {
                InputAt(At(6,6),MouseButton.Right,Key.LeftShift);
                InputAt(At(9,6),MouseButton.Right,Key.RightShift);
                Check(tank.goal==strategy.Tile(6,6)&&tank.QueuedCount==1&&tank.pending.Peek().dest==strategy.Tile(9,6),"two waypoints");
                InputAt(At(11,7),null,Key.A,Key.LeftShift);
                InputAt(At(11,7),MouseButton.Left);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.LeftShift);
                InputAt(MapDot(RadarArea,strategy.Tile(7,10),strategy),MouseButton.Right,Key.LeftShift);
                Check(tank.QueuedCount==4&&squad==tank,"mixed queue");
                var orders=tank.pending.ToArray();
                Check(orders[1].attackMove&&orders[2].focus==enemy&&orders[3].dest==strategy.Tile(7,10),"attack move, attack and radar");
                yield return Capture("queued-orders");
                InputAt(RouteMarkerPoint(strategy.Tile(11,7)),MouseButton.Right,Key.LeftShift);
                var kept=tank.pending.ToArray();
                Check(kept.Length==3&&kept[0]==orders[0]&&kept[1]==orders[2]&&kept[2]==orders[3]&&
                    tank.goal==strategy.Tile(6,6),"cancel middle attack move by badge");
                yield return Capture("waypoint-unit");
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.RightShift);
                InputAt(MapDot(RadarArea,strategy.Tile(7,10),strategy),MouseButton.Right,Key.LeftShift);
                Check(tank.QueuedCount==1&&tank.pending.Peek()==orders[0],"remove attack and radar move");
                InputAt(At(11,7),null,Key.A,Key.LeftShift);
                InputAt(At(11,7),MouseButton.Left);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.LeftShift);
                InputAt(MapDot(RadarArea,strategy.Tile(7,10),strategy),MouseButton.Right,Key.LeftShift);
                Check(tank.QueuedCount==4,"queue again after waypoint cancellation");
                InputAt(At(7,8),null,Key.LeftShift,Key.S);
                Check(tank.goal==strategy.Tile(6,6)&&tank.QueuedCount==3&&tank.pending.ToArray()[2].focus==enemy,
                    "remove last radar move");
                yield return Capture("unit-undo-attack");
                InputAt(At(7,8),null,Key.RightShift,Key.S);
                Check(tank.QueuedCount==2&&tank.pending.ToArray()[1].attackMove&&tank.pending.Peek().dest==strategy.Tile(9,6),
                    "remove targeted attack only");
                yield return Capture("unit-undo-move");
                InputAt(At(7,8),null,Key.LeftShift,Key.S);
                Check(tank.QueuedCount==1&&tank.pending.Peek().dest==strategy.Tile(9,6),"remove attack move only");
                InputAt(At(7,8),null,Key.LeftShift,Key.S);
                InputAt(At(7,8),null,Key.LeftShift,Key.S);
                Check(tank.QueuedCount==0&&tank.goal==strategy.Tile(6,6)&&squad==tank,"empty undo keeps active move");
                InputAt(At(9,6),MouseButton.Right,Key.LeftShift);
                InputAt(At(11,7),null,Key.A,Key.LeftShift);
                InputAt(At(11,7),MouseButton.Left);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.LeftShift);
                InputAt(At(8,10),null,Key.P,Key.RightShift);
                InputAt(At(8,10),MouseButton.Left);
                Check(tank.QueuedCount==4,"mixed queue before Ctrl+S");
                yield return Capture("unit-clear-before");
                InputAt(At(6,6),null,Key.LeftCtrl,Key.S);
                Check(tank.goal==strategy.Tile(6,6)&&tank.QueuedCount==0&&squad==tank,"clear mixed queue without stopping");
                yield return Capture("unit-clear");
                InputAt(At(7,8),null,Key.RightCtrl,Key.S);
                Check(tank.goal==strategy.Tile(6,6)&&tank.QueuedCount==0&&squad==tank,"empty Ctrl+S preserves move");
                InputAt(At(7,8),null,Key.S);
                Check(tank.goal==null&&tank.QueuedCount==0,"cancel with S");
                InputAt(view.StrategyPoint(ui,foot),MouseButton.Left,Key.LeftShift);
                Check(pickedUnits.Count==2,"retain shift selection");
                InputAt(At(7,9),MouseButton.Right);
                InputAt(At(9,8),null,Key.A);
                InputAt(At(9,8),MouseButton.Left,Key.RightShift);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.RightShift);
                Check(pickedUnits.TrueForAll(u=>u.QueuedCount==2&&u.pending.Peek().attackMove&&u.pending.ToArray()[1].focus==enemy),"formation queue");
                InputAt(At(9,8),MouseButton.Right,Key.RightShift);
                Check(pickedUnits.TrueForAll(u=>u.QueuedCount==1&&u.pending.Peek().focus==enemy&&u.goal!=null),"remove group attack move");
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.RightShift);
                Check(pickedUnits.TrueForAll(u=>u.QueuedCount==0&&u.goal!=null),"remove group target");
                InputAt(At(9,8),null,Key.A,Key.RightShift);
                InputAt(At(9,8),MouseButton.Left);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.RightShift);
                InputAt(At(7,8),null,Key.RightShift,Key.S);
                Check(pickedUnits.Count==2&&pickedUnits.TrueForAll(u=>u.goal!=null&&u.QueuedCount==1&&u.pending.Peek().attackMove),
                    "one cancellation per selected unit");
                InputAt(At(7,8),null,Key.RightCtrl,Key.S);
                Check(pickedUnits.Count==2&&pickedUnits.TrueForAll(u=>u.goal!=null&&u.QueuedCount==0),"clear group without stopping");
                InputAt(At(6,7),MouseButton.Right);
                Check(pickedUnits.TrueForAll(u=>u.goal==strategy.Tile(6,7)&&u.QueuedCount==0),"replace formation queue");
                InputAt(At(9,8),null,Key.LeftShift,Key.A);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Left);
                Check(pickedUnits.TrueForAll(u=>u.QueuedCount==1&&u.pending.Peek().focus==enemy),"A on enemy");
                Debug.Log("COAST_QUEUED_ORDERS_PASS");
                InputAt(At(6,6),null,Key.P);
                Check(TargetingPatrol,"arm patrol");
                InputAt(At(6,6),MouseButton.Left);
                Check(pickedUnits.TrueForAll(u=>u.Patrolling&&u.goal==strategy.Tile(6,6)&&
                    u.patrolRoute[0]==u.tile&&u.QueuedCount==0),"formation patrol from individual origins");
                InputAt(At(9,6),MouseButton.Left,Key.LeftShift);
                Check(pickedUnits.TrueForAll(u=>u.patrolRoute.Count==3&&u.patrolRoute[2]==strategy.Tile(9,6)),"extend formation patrol");
                InputAt(view.StrategyPoint(ui,foot),MouseButton.Left,Key.LeftShift);
                Check(pickedUnits.Count==1&&squad==tank,"toggle ally during patrol");
                InputAt(At(11,7),null,Key.RightShift,Key.P);
                InputAt(At(11,7),MouseButton.Left);
                InputAt(MapDot(RadarArea,strategy.Tile(8,10),strategy),MouseButton.Left,Key.RightShift);
                Check(tank.patrolRoute.Count==5&&tank.patrolRoute[3]==strategy.Tile(11,7)&&
                    tank.patrolRoute[4]==strategy.Tile(8,10)&&tank.goal==strategy.Tile(6,6),"add P and minimap waypoints");
                yield return Capture("patrol-circuit");
                InputAt(At(11,7),MouseButton.Right,Key.LeftShift);
                Check(tank.patrolRoute.Count==4&&tank.patrolRoute[3]==strategy.Tile(8,10)&&
                    tank.goal==strategy.Tile(6,6)&&foot.patrolRoute.Count==3,"remove intermediate patrol only");
                InputAt(MapDot(RadarArea,strategy.Tile(8,10),strategy),MouseButton.Right,Key.RightShift);
                InputAt(At(11,7),null,Key.P,Key.RightShift);
                InputAt(At(11,7),MouseButton.Left);
                InputAt(MapDot(RadarArea,strategy.Tile(8,10),strategy),MouseButton.Left,Key.RightShift);
                InputAt(At(8,9),null,Key.P);
                InputAt(At(8,9),MouseButton.Right);
                Check(!TargetingPoint&&tank.patrolRoute.Count==5,"cancel targeting only");
                InputAt(At(7,8),null,Key.LeftShift,Key.S);
                Check(tank.patrolRoute.Count==4&&tank.patrolRoute[3]==strategy.Tile(11,7)&&tank.goal==strategy.Tile(6,6)&&
                    foot.patrolRoute.Count==3,"remove only selected patrol extension");
                yield return Capture("unit-undo-patrol");
                Debug.Log("COAST_UNIT_UNDO_PASS");
                InputAt(At(7,8),null,Key.LeftCtrl,Key.S);
                Check(tank.Patrolling&&tank.patrolRoute.Count==2&&tank.goal==strategy.Tile(6,6)&&
                    foot.patrolRoute.Count==3,"clear only selected patrol extensions");
                yield return Capture("unit-clear-patrol");
                Debug.Log("COAST_UNIT_QUEUE_CLEAR_PASS");
                InputAt(At(7,8),null,Key.S);
                Check(!tank.Patrolling&&tank.goal==null&&foot.Patrolling,"stop only selected patrol");
                InputAt(PatrolKey.center,MouseButton.Left);
                Check(TargetingPatrol,"panel button");
                InputAt(At(9,6),MouseButton.Left);
                Check(tank.Patrolling&&tank.patrolRoute.Count==2,"patrol pair");
                InputAt(At(6,7),MouseButton.Right);
                Check(!tank.Patrolling&&tank.goal==strategy.Tile(6,7),"replace patrol with move");
                Debug.Log("COAST_PATROL_ORDERS_PASS");
                InputAt(view.StrategyPoint(ui,foot),MouseButton.Left,Key.LeftShift);
                Check(pickedUnits.Count==2&&foot.Patrolling,"add patrolling ally");
                InputAt(At(9,6),MouseButton.Right,Key.LeftShift);
                InputAt(At(7,8),null,Key.A);
                InputAt(At(7,8),null,Key.H);
                Check(!TargetingPoint&&pickedUnits.TrueForAll(u=>u.HoldingPosition&&!u.Patrolling&&
                    u.next==null&&u.goal==null&&u.QueuedCount==0),"hold formation and cancel armed attack");
                InputAt(view.StrategyPoint(ui,foot),MouseButton.Left,Key.LeftShift);
                Check(pickedUnits.Count==1&&squad==tank&&tank.HoldingPosition,"hold survives selection change");
                yield return Capture("hold-position");
                InputAt(At(7,8),null,Key.S);
                Check(!tank.HoldingPosition&&foot.HoldingPosition,"release selected only");
                InputAt(HoldPositionKey.center,MouseButton.Left);
                Check(tank.HoldingPosition,"hold position panel");
                InputAt(At(6,7),MouseButton.Right);
                Check(!tank.HoldingPosition&&tank.goal==strategy.Tile(6,7),"resume movement");
                Debug.Log("COAST_HOLD_POSITION_PASS");
                foot.tile=strategy.Tile(10,6);
                strategy.RefreshVision();
                yield return null;yield return null;
                var leaderPoint=view.StrategyPoint(ui,foot);
                InputAt(leaderPoint,MouseButton.Right,Key.LeftShift);
                Check(tank.QueuedCount==1&&tank.pending.Peek().focus==foot&&tank.goal==strategy.Tile(6,7),"queue escort");
                InputAt(leaderPoint,MouseButton.Right,Key.LeftShift);
                Check(tank.QueuedCount==0&&tank.goal==strategy.Tile(6,7),"cancel queued escort");
                Debug.Log("COAST_WAYPOINT_UNIT_PASS");
                InputAt(leaderPoint,MouseButton.Right);
                Check(tank.Escorting&&tank.focus==foot&&tank.QueuedCount==0&&foot.HoldingPosition,"escort on friendly right click");
                yield return Capture("escort");
                InputAt(leaderPoint,MouseButton.Left,Key.LeftShift);
                InputAt(leaderPoint,MouseButton.Right);
                Check(pickedUnits.Count==2&&tank.focus==foot&&foot.HoldingPosition,"exclude selected leader from escorts");
                InputAt(leaderPoint,MouseButton.Left,Key.LeftShift);
                InputAt(At(7,8),null,Key.S);
                Check(!tank.Escorting&&tank.goal==null&&foot.HoldingPosition,"stop selected escort");
                InputAt(MapDot(RadarArea,foot.tile,strategy),MouseButton.Right);
                Check(tank.Escorting&&tank.focus==foot,"friendly minimap escort");
                InputAt(At(7,8),null,Key.H);
                Check(!tank.Escorting&&tank.HoldingPosition,"hold replaces escort");
                Debug.Log("COAST_ESCORT_PASS");
                OverviewMap();
                var port=strategy.Bases[0];
                port.gold=400;
                SelectBase(port);
                yield return null;yield return null;
                InputAt(At(6,6),MouseButton.Right,Key.LeftShift);
                InputAt(MapDot(RadarArea,strategy.Tile(9,6),strategy),MouseButton.Right,Key.RightShift);
                InputAt(At(11,7),MouseButton.Right,Key.LeftShift);
                Check(port.RallyCount==3&&port.rallyWaypoints[0]==(strategy.Tile(6,6),false,false,false)&&
                    port.rallyWaypoints[1]==(strategy.Tile(9,6),false,false,false)&&port.rallyPoint==strategy.Tile(11,7),"map and radar rally route");
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.RightShift);
                Check(port.RallyCount==4&&port.rallyUnit==enemy&&port.attackRally,"final rally attack");
                InputAt(StrategyShopKey(1).center,MouseButton.Left);
                strategy.FinishTestProduction();
                var hunter=strategy.Units[strategy.Units.Count-1];
                Check(ShowProduction&&hunter.goal==strategy.Tile(6,6)&&hunter.focus==null&&hunter.QueuedCount==3&&
                    hunter.pending.ToArray()[2].focus==enemy,"recruit inherits attack route");
                yield return Capture("rally-route-attack");
                InputAt(MapDot(RadarArea,strategy.Tile(9,6),strategy),MouseButton.Right,Key.LeftShift);
                Check(port.RallyCount==3&&port.rallyWaypoints[0].tile==strategy.Tile(6,6)&&
                    port.rallyWaypoints[1].tile==strategy.Tile(11,7)&&port.rallyUnit==enemy&&hunter.QueuedCount==3,
                    "remove rally stop without retasking deployed tank");
                yield return Capture("waypoint-base");
                InputAt(RouteMarkerPoint(strategy.Tile(6,6)),MouseButton.Right,Key.RightShift);
                Check(port.RallyCount==2&&port.rallyWaypoints[0].tile==strategy.Tile(11,7)&&port.attackRally,"remove first rally by badge");
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.LeftShift);
                Check(port.RallyCount==1&&port.rallyPoint==strategy.Tile(11,7)&&!port.attackRally,"remove final attack");
                InputAt(At(11,7),MouseButton.Right,Key.RightShift);
                Check(port.RallyCount==0&&hunter.QueuedCount==3,"remove only rally");
                InputAt(At(6,6),MouseButton.Right,Key.LeftShift);
                InputAt(MapDot(RadarArea,strategy.Tile(9,6),strategy),MouseButton.Right,Key.RightShift);
                InputAt(At(11,7),MouseButton.Right,Key.LeftShift);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.RightShift);
                Debug.Log("COAST_WAYPOINT_BASE_PASS");
                InputAt(view.StrategyPoint(ui,foot),MouseButton.Right,Key.LeftShift);
                Check(port.RallyCount==4&&port.rallyLeader==foot,"replace only final target");
                InputAt(StrategyShopKey(0).center,MouseButton.Left);
                strategy.FinishTestProduction();
                var guard=strategy.Units[strategy.Units.Count-1];
                Check(guard.QueuedCount==3&&guard.pending.ToArray()[2].focus==foot&&hunter.pending.ToArray()[2].focus==enemy,
                    "recruit inherits escort route independently");
                yield return Capture("rally-route-escort");
                InputAt(At(9,6),MouseButton.Right);
                Check(port.RallyCount==1&&port.rallyPoint==strategy.Tile(9,6),"plain click replaces route");
                InputAt(StrategyTag(port).center,MouseButton.Right);
                Check(port.RallyCount==0&&guard.QueuedCount==3,"clear without retasking");
                Debug.Log("COAST_RALLY_ROUTE_PASS");
                port.gold=400;
                InputAt(At(6,6),null,Key.A);
                Check(TargetingPoint&&ShowProduction,"base attack move armed");
                InputAt(At(6,6),MouseButton.Left);
                InputAt(MapDot(RadarArea,strategy.Tile(9,6),strategy),MouseButton.Left,Key.LeftShift);
                InputAt(At(12,8),MouseButton.Left,Key.RightShift);
                Check(port.gold==400&&port.RallyCount==3&&port.rallyWaypoints[0]==(strategy.Tile(6,6),true,false,false)&&
                    port.rallyWaypoints[1]==(strategy.Tile(9,6),true,false,false)&&port.rallyAttackMove&&
                    port.rallyPoint==strategy.Tile(12,8),"repeat attack move clicks");
                yield return Capture("rally-attack-move");
                InputAt(StrategyShopKey(1).center,MouseButton.Left);
                strategy.FinishTestProduction();
                var advance=strategy.Units[strategy.Units.Count-1];
                Check(ShowProduction&&advance.AttackMoving&&advance.goal==strategy.Tile(6,6)&&
                    advance.QueuedCount==2&&advance.pending.Peek().attackMove&&advance.pending.ToArray()[1].attackMove,
                    "production attack move replay");
                InputAt(At(11,7),MouseButton.Left,Key.LeftShift);
                Check(port.RallyCount==4&&port.rallyAttackMove&&advance.QueuedCount==2,"extend after buying without retasking");
                InputAt(At(9,6),MouseButton.Right);
                InputAt(At(11,7),null,Key.LeftShift,Key.A);
                InputAt(At(11,7),MouseButton.Left);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.RightShift);
                Check(port.RallyCount==3&&port.rallyWaypoints[0]==(strategy.Tile(9,6),false,false,false)&&
                    port.rallyWaypoints[1]==(strategy.Tile(11,7),true,false,false)&&port.rallyUnit==enemy&&port.attackRally,
                    "mixed base route");
                yield return Capture("rally-mixed-move");
                InputAt(At(6,6),null,Key.A);
                InputAt(At(6,6),MouseButton.Right);
                Check(!TargetingPoint&&port.RallyCount==3&&advance.QueuedCount==2,"cancel base targeting");
                InputAt(BasesKey.center,MouseButton.Left);
                InputAt(At(6,6),null,Key.A);
                InputAt(At(6,6),MouseButton.Left);
                Check(group==Selection.Bases&&pickedBases.Count==2&&pickedBases.TrueForAll(b=>b.rallyAttackMove&&
                    b.RallyCount==1&&b.rallyPoint==strategy.Tile(6,6))&&port.gold==220,"all HQ no instant dispatch");
                Debug.Log("COAST_PRODUCTION_ATTACK_MOVE_PASS");
                InputAt(At(9,8),null,Key.P);
                InputAt(At(9,8),MouseButton.Left);
                Check(pickedBases.Count==2&&pickedBases.TrueForAll(b=>b.rallyPatrol&&b.RallyCount==1&&
                    b.rallyPoint==strategy.Tile(9,8)),"all bases patrol");
                SelectBase(port);
                port.gold=400;
                yield return null;yield return null;
                InputAt(At(5,8),null,Key.P);
                Check(TargetingPatrol&&ShowProduction,"base patrol armed");
                InputAt(At(5,8),MouseButton.Left);
                Check(port.rallyPatrol&&port.RallyCount==1&&port.rallyPoint==strategy.Tile(5,8),"replace patrol");
                yield return Capture("rally-patrol-single");
                InputAt(MapDot(RadarArea,strategy.Tile(9,8),strategy),MouseButton.Left,Key.LeftShift);
                InputAt(At(12,5),MouseButton.Left,Key.RightShift);
                Check(port.gold==400&&port.RallyCount==3&&port.rallyWaypoints[0]==(strategy.Tile(5,8),false,true,false)&&
                    port.rallyWaypoints[1]==(strategy.Tile(9,8),false,true,false)&&port.rallyPatrol&&
                    port.rallyPoint==strategy.Tile(12,5),"map and radar patrol");
                yield return Capture("rally-patrol");
                InputAt(StrategyShopKey(1).center,MouseButton.Left);
                strategy.FinishTestProduction();
                var patrolUnit=strategy.Units[strategy.Units.Count-1];
                Check(ShowProduction&&patrolUnit.Patrolling&&patrolUnit.patrolRoute.Count==4&&
                    patrolUnit.patrolRoute[0]==patrolUnit.tile&&patrolUnit.goal==strategy.Tile(5,8)&&
                    patrolUnit.patrolRoute[2]==strategy.Tile(9,8)&&patrolUnit.patrolRoute[3]==strategy.Tile(12,5),
                    "new tank owns ordered patrol");
                InputAt(At(11,7),null,Key.LeftShift,Key.A);
                InputAt(At(11,7),MouseButton.Left,Key.LeftShift);
                Check(port.RallyCount==4&&port.rallyAttackMove&&patrolUnit.patrolRoute.Count==4,"explicit A overrides patrol");
                InputAt(At(9,8),null,Key.RightShift,Key.P);
                InputAt(At(9,8),MouseButton.Left,Key.RightShift);
                Check(port.RallyCount==5&&port.rallyPatrol,"explicit P overrides attack move");
                InputAt(At(5,8),null,Key.P);
                InputAt(At(5,8),MouseButton.Right);
                Check(!TargetingPoint&&port.RallyCount==5,"cancel patrol targeting");
                Debug.Log("COAST_PRODUCTION_PATROL_PASS");
                port.gold=400;
                InputAt(At(9,6),null,Key.H);
                Check(TargetingHold&&ShowProduction,"base hold targeting");
                InputAt(At(9,6),MouseButton.Left);
                Check(port.rallyHold&&!port.rallyPatrol&&port.RallyCount==1&&port.rallyPoint==strategy.Tile(9,6)&&
                    port.gold==400&&patrolUnit.Patrolling,"free hold destination for future recruits");
                yield return Capture("rally-hold");
                InputAt(StrategyShopKey(1).center,MouseButton.Left);
                strategy.FinishTestProduction();
                var stationed=strategy.Units[strategy.Units.Count-1];
                Check(stationed.HoldOnArrival&&!stationed.HoldingPosition&&stationed.goal==strategy.Tile(9,6)&&
                    stationed.focus==null&&ShowProduction,"move to post before holding");
                InputAt(At(5,8),MouseButton.Right);
                InputAt(At(9,8),null,Key.LeftShift,Key.H);
                InputAt(MapDot(RadarArea,strategy.Tile(9,8),strategy),MouseButton.Left);
                Check(port.RallyCount==2&&port.rallyHold&&port.rallyPoint==strategy.Tile(9,8)&&
                    stationed.HoldOnArrival&&stationed.goal==strategy.Tile(9,6),"queued hold on radar");
                yield return Capture("rally-hold-route");
                InputAt(At(5,8),null,Key.H);
                InputAt(At(5,8),MouseButton.Right);
                Check(!TargetingPoint&&port.RallyCount==2&&port.rallyHold,"cancel hold targeting");
                InputAt(BasesKey.center,MouseButton.Left);
                InputAt(At(9,6),null,Key.H);
                InputAt(At(9,6),MouseButton.Left);
                Check(pickedBases.Count==2&&pickedBases.TrueForAll(b=>b.rallyHold&&b.rallyPoint==strategy.Tile(9,6)),
                    "group hold rally");
                Debug.Log("COAST_PRODUCTION_HOLD_PASS");
                bool Cleared(StrategyBase b)=>b.RallyCount==0&&b.rallyPoint==null&&b.rallyUnit==null&&
                    !b.attackRally&&!b.rallyAttackMove&&!b.rallyPatrol&&!b.rallyHold;
                InputAt(At(5,8),null,Key.S);
                Check(group==Selection.Bases&&pickedBases.Count==2&&pickedBases.TrueForAll(Cleared),"clear both bases independently");
                InputAt(At(5,8),null,Key.P);
                InputAt(At(5,8),MouseButton.Left);
                InputAt(At(9,8),MouseButton.Left,Key.LeftShift);
                var otherBase=pickedBases.Find(b=>b!=port);
                SelectBase(port);
                yield return null;yield return null;
                InputAt(At(12,5),null,Key.LeftShift,Key.A);
                InputAt(At(12,5),MouseButton.Left);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.LeftShift);
                Check(port.RallyCount==4&&port.rallyUnit==enemy&&port.attackRally,"mixed route before S");
                yield return Capture("rally-keep-before");
                InputAt(At(5,8),null,Key.H);
                InputAt(At(5,8),null,Key.LeftCtrl,Key.S);
                Check(!TargetingPoint&&ShowProduction&&workshop==port&&port.RallyCount==1&&port.rallyPatrol&&
                    port.rallyPoint==strategy.Tile(5,8)&&!port.attackRally&&port.rallyUnit==null&&
                    otherBase.RallyCount==2&&hunter.QueuedCount==3&&stationed.HoldOnArrival,
                    "Ctrl+S keeps only the selected base's first patrol point");
                yield return Capture("rally-keep");
                InputAt(At(5,8),null,Key.RightCtrl,Key.S);
                Check(port.RallyCount==1&&port.rallyPatrol&&port.rallyPoint==strategy.Tile(5,8),"keep sole rally");
                InputAt(At(9,8),null,Key.LeftShift,Key.P);
                InputAt(At(9,8),MouseButton.Left);
                InputAt(At(12,5),null,Key.LeftShift,Key.A);
                InputAt(At(12,5),MouseButton.Left);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.LeftShift);
                Check(port.RallyCount==4&&port.rallyUnit==enemy&&port.attackRally,"append after Ctrl+S");
                yield return Capture("rally-clear-before");
                int fundsBeforeClear=port.gold,unitsBeforeClear=strategy.Units.Count;
                InputAt(At(5,8),null,Key.H);
                Check(TargetingHold,"armed before S");
                InputAt(At(5,8),null,Key.S);
                Check(!TargetingPoint&&ShowProduction&&workshop==port&&Cleared(port)&&otherBase.rallyPatrol&&
                    otherBase.RallyCount==2&&stationed.HoldOnArrival&&patrolUnit.Patrolling&&hunter.QueuedCount==3&&
                    port.gold==fundsBeforeClear&&strategy.Units.Count==unitsBeforeClear,"clear selected base only");
                yield return Capture("rally-clear");
                InputAt(At(5,8),null,Key.S);
                var spawn=strategy.Deployment(port,Kind.Infantry);
                InputAt(StrategyShopKey(0).center,MouseButton.Left);
                strategy.FinishTestProduction();
                var idle=strategy.Units[strategy.Units.Count-1];
                Check(strategy.Units.Count==unitsBeforeClear+1&&idle.tile==spawn&&idle.goal==null&&idle.next==null&&
                    idle.focus==null&&idle.QueuedCount==0&&!idle.Patrolling&&!idle.AttackMoving&&!idle.HoldingPosition&&
                    !idle.HoldOnArrival,"new unit waits at deployment after repeated S");
                Debug.Log("COAST_RALLY_CLEAR_PASS");
                SelectBase(port);
                port.gold=400;
                yield return null;yield return null;
                InputAt(At(5,8),null,Key.P);
                InputAt(At(5,8),MouseButton.Left);
                InputAt(At(9,8),MouseButton.Left,Key.LeftShift);
                InputAt(At(12,5),null,Key.A,Key.RightShift);
                InputAt(At(12,5),MouseButton.Left);
                InputAt(view.StrategyPoint(ui,enemy),MouseButton.Right,Key.LeftShift);
                Check(port.RallyCount==4&&port.attackRally,"four commands before undo");
                yield return Capture("rally-undo-before");
                InputAt(At(9,6),null,Key.H);
                InputAt(At(9,6),null,Key.LeftShift,Key.S);
                Check(ShowProduction&&!TargetingPoint&&port.RallyCount==3&&port.rallyAttackMove&&
                    port.rallyPoint==strategy.Tile(12,5)&&port.rallyUnit==null&&!port.attackRally,"undo attack only");
                yield return Capture("rally-undo");
                InputAt(At(9,6),null,Key.RightShift,Key.S);
                Check(port.RallyCount==2&&port.rallyPatrol&&port.rallyPoint==strategy.Tile(9,8)&&
                    otherBase.RallyCount==2&&port.gold==400&&stationed.HoldOnArrival,"restore patrol");
                yield return Capture("rally-undo-patrol");
                InputAt(StrategyShopKey(0).center,MouseButton.Left);
                strategy.FinishTestProduction();
                var shortened=strategy.Units[strategy.Units.Count-1];
                Check(shortened.Patrolling&&shortened.patrolRoute.Count==3&&shortened.QueuedCount==0,
                    "new recruit follows shortened route");
                InputAt(At(9,6),null,Key.RightShift,Key.S);
                Check(port.RallyCount==1&&port.rallyPoint==strategy.Tile(5,8)&&shortened.patrolRoute.Count==3,
                    "existing recruit keeps both stops");
                InputAt(BasesKey.center,MouseButton.Left);
                InputAt(At(9,6),null,Key.LeftShift,Key.S);
                Check(Cleared(port)&&otherBase.RallyCount==1&&otherBase.rallyPatrol,"one step per selected base");
                InputAt(At(9,6),null,Key.RightShift,Key.S);
                InputAt(At(9,6),null,Key.LeftShift,Key.S);
                Check(pickedBases.Count==2&&pickedBases.TrueForAll(Cleared)&&shortened.Patrolling,"empty undo");
                Debug.Log("COAST_RALLY_UNDO_PASS");
                InputAt(At(9,6),null,Key.LeftCtrl,Key.S);
                Check(pickedBases.TrueForAll(Cleared),"empty queues stay empty");
                strategy.SetRallyPoint(port,strategy.Tile(9,6),LocalSide,hold:true);
                strategy.SetRallyPoint(otherBase,strategy.Tile(5,8),LocalSide,attackMove:true);
                InputAt(At(12,5),MouseButton.Right,Key.LeftShift);
                Check(pickedBases.TrueForAll(b=>b.RallyCount==2),"two distinct headquarters routes");
                InputAt(At(9,6),MouseButton.Right,Key.RightShift);
                Check(port.RallyCount==1&&port.rallyPoint==strategy.Tile(12,5)&&otherBase.RallyCount==2,
                    "no append on unmatched headquarters");
                strategy.SetRallyPoint(port,strategy.Tile(9,6),LocalSide,hold:true);
                strategy.SetRallyPoint(port,strategy.Tile(12,5),LocalSide,append:true);
                InputAt(At(9,6),null,Key.RightCtrl,Key.S);
                Check(pickedBases.Count==2&&pickedBases.TrueForAll(b=>b.RallyCount==1)&&
                    port.rallyHold&&port.rallyPoint==strategy.Tile(9,6)&&otherBase.rallyAttackMove&&
                    otherBase.rallyPoint==strategy.Tile(5,8)&&shortened.patrolRoute.Count==3,"keep each first command");
                yield return Capture("rally-keep-group");
                Debug.Log("COAST_RALLY_KEEP_PASS");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        IEnumerator CheckGuidedInputs()
        {
            yield return Capture("guide-title");
            Tap(StrategyKey.center);
            for(int i=0;i<Lessons.Length;i++)
            {
                if(i>0)BriefMission(i);
                yield return null;yield return null;
                Tap(LessonOption.center);
                if(i==0)yield return Capture("guide-briefing");
                Tap(AcceptKey.center);
                int count=0;
                while(tutorialActive)
                {
                    yield return null;yield return null;
                    if(++count>30)throw new InvalidOperationException("Guide stalled at "+LessonAction);
                    var action=LessonAction;
                    var input=lessonInput;
                    var start=lessonFrom;
                    var end=lessonTo;
                    Debug.Log($"COAST_GUIDE {i} {action} {input} {start} {end}");
                    var selected=squad;
                    var command=CurrentPoint;
                    bool fast=strategyFast,paused=ordersOnly;
                    void Rejected(string attempt)
                    {
                        if(!tutorialActive||pressed||dragging||LessonAction!=action||CurrentPoint!=command||
                           squad!=selected||strategyFast!=fast||ordersOnly!=paused||lessonRetryUntil<=Time.unscaledTime)
                            throw new InvalidOperationException($"Guide accepted {attempt} during {action}");
                        lessonRetryUntil=0;
                    }
                    Tap(StrategySpeedKey.center);
                    Rejected("speed");
                    // The real input gate is already active while the guide is still travelling.
                    float deadline=Time.unscaledTime+4;
                    while(lessonMotion.progress<1)
                    {
                        var moving=lessonMotion;
                        if(Time.unscaledTime>deadline||!moving.shown.focus.Contains(moving.shown.tip))
                            throw new InvalidOperationException("Guide motion stalled or left focus at "+action);
                        yield return null;
                        if(lessonMotion.progress<moving.progress||lessonMotion.progress-moving.progress>.31f)
                            throw new InvalidOperationException("Guide motion jumped at "+action);
                    }
                    if(!lessonMotion.shown.focus.Contains(start)||!lessonMotion.shown.focus.Contains(end)||
                        (lessonMotion.shown.tip-start).sqrMagnitude>1)
                        throw new InvalidOperationException("Guide missed target at "+action);
                    if(action!=Drill.Finish){Tap(NextLessonKey.center);Rejected("skip");}
                    if(input==LessonInput.Drag)
                    {
                        Press(end,BoxMode.Replace);Release(start);
                        Rejected("backwards drag");
                        var goal=squad?.goal;
                        Press(start,BoxMode.Replace);
                        StrategyMove(CampaignArea.center);
                        yield return null;
                        Release(CampaignArea.center);
                        Rejected("wrong map destination");
                        if(squad?.goal!=goal)throw new InvalidOperationException("Wrong destination replaced order");
                        Press(start,BoxMode.Replace);
                        StrategyMove(Vector2.Lerp(start,end,.5f));
                        Release(StrategySpeedKey.center);
                        Rejected("wrong drop");
                    }
                    else if(input==LessonInput.Tap)
                    {
                        StrategyRightClick(start);
                        Rejected("wrong button");
                        Press(start);Release(StrategySpeedKey.center);
                        Rejected("wrong release");
                    }
                    else if(input==LessonInput.ShiftRight||input==LessonInput.Right)
                    {
                        StrategyRightClick(CampaignArea.center,input==LessonInput.ShiftRight);
                        Rejected("wrong waypoint");
                        StrategyRightClick(start,input!=LessonInput.ShiftRight);
                        Rejected("wrong modifier");
                    }
                    else if(input==LessonInput.ShiftTap){Tap(start);Rejected("missing Shift");}
                    if(i==0&&action==Drill.Infantry)
                    {
                        Tap(StrategyTag(strategy.Bases.Find(b=>b.team==LocalSide&&b!=lessonHome)).center);
                        if(ShowProduction||lessonRetryUntil<=Time.unscaledTime)
                            throw new InvalidOperationException("Wrong base opened");
                        yield return Capture("guide-retry");
                    }
                    if(input==LessonInput.Drag)lessonStarted=Time.unscaledTime-1.28f;
                    if(i==0||input!=LessonInput.Tap||action is Drill.AttackMove or Drill.AutoQuantity)
                        yield return Capture($"guide-{i}-{action}-{count}");
                    switch(input)
                    {
                        case LessonInput.Tap:Tap(start);break;
                        case LessonInput.ShiftTap:Press(start,BoxMode.Add);Release(start);break;
                        case LessonInput.Right:
                        case LessonInput.ShiftRight:StrategyRightClick(start,input==LessonInput.ShiftRight);break;
                        case LessonInput.Drag:
                            Press(start,BoxMode.Replace);
                            StrategyMove(Vector2.Lerp(start,end,.5f));
                            yield return null;
                            Release(end);
                            break;
                        case LessonInput.None:
                            if(action==Drill.Production&&!ordersOnly)
                                for(int tick=0;tick<3*Battle.Hz;tick++)AdvanceStrategy(1f/Battle.Hz);
                            else if(action==Drill.AutoWait&&!ordersOnly)
                                for(int tick=0;tick<6*Battle.Hz&&lessonHome.production.Count==0;tick++)AdvanceStrategy(1f/Battle.Hz);
                            else if(action==Drill.Capture&&!ordersOnly)
                                for(int tick=0;tick<60*Battle.Hz&&lessonGoal.team!=LocalSide;tick++)strategy.Tick();
                            else throw new InvalidOperationException("Missing input for "+action);
                            break;
                    }
                    yield return null;yield return null;
                    if(tutorialActive&&action==LessonAction&&input==lessonInput&&start==lessonFrom)
                        throw new InvalidOperationException($"Unresponsive hint {action} {start} {strategy.Error}");
                }
                if(lessonInput!=LessonInput.None||lessonMotion.shown.focus.width>0)
                    throw new InvalidOperationException("Lingering tutorial hand or focus");
                bool speed=strategyFast;
                Tap(StrategySpeedKey.center);
                if(strategyFast==speed)throw new InvalidOperationException("Still locked after tutorial");
                Tap(StrategySpeedKey.center);
                if(i==2)
                {
                    // The paid helicopter remains in the line while a new cycle is edited.
                    void Toggle(Kind kind)=>StrategyRightClick(StrategyShopKey(Array.IndexOf(Arsenal,kind)).center);
                    Toggle(Kind.Tank);
                    Toggle(Kind.Infantry);
                    Toggle(Kind.AA);
                    var cycle=workshop.autoProduction;
                    if(cycle.Count!=3||cycle.Next!=Kind.Tank||cycle.IndexOf(Kind.Infantry)!=1||cycle.IndexOf(Kind.AA)!=2)
                        throw new InvalidOperationException("Right-click production order changed");
                    yield return Capture("guide-cycle");
                    yield return CheckCycleDrag();
                    var more=QuantityKey(StrategyShopKey(0),1).center;
                    int funds=workshop.gold,orders=workshop.production.Count;
                    Tap(more);Tap(more);
                    Tap(QuantityKey(StrategyShopKey(1),1).center);
                    yield return null;
                    Tap(QuantityKey(StrategyShopKey(0),-1).center);
                    if(cycle.Quantity(Kind.Infantry)!=2)throw new InvalidOperationException("Decrease automatic infantry "+cycle.Quantity(Kind.Infantry));
                    Tap(more);
                    Press(StrategyShopKey(0).center);
                    Release(StrategyShopKey(1).center);
                    if(cycle.Next!=Kind.Infantry||cycle.Quantity(Kind.Infantry)!=3||cycle.Quantity(Kind.Tank)!=2||
                        cycle.Quantity(Kind.AA)!=1||workshop.gold!=funds||workshop.production.Count!=orders)
                        throw new InvalidOperationException("Automatic amounts after drag");
                    yield return Capture("auto-amounts");
                    var autoSite=workshop;
                    Tap(AutoPauseKey.center);
                    if(!cycle.Paused||workshop!=autoSite||workshop.gold!=funds||workshop.production.Count!=orders)
                        throw new InvalidOperationException("Pause changed the selected base or its paid orders");
                    yield return Capture("auto-paused");
                    Tap(AutoPauseKey.center);
                    if(cycle.Paused||cycle.Next!=Kind.Infantry||cycle.Quantity(Kind.Infantry)!=3||
                        cycle.IndexOf(Kind.Tank)!=1||cycle.Quantity(Kind.Tank)!=2||cycle.IndexOf(Kind.AA)!=2||
                        cycle.Quantity(Kind.AA)!=1||workshop.gold!=funds||workshop.production.Count!=orders)
                        throw new InvalidOperationException("Resume changed the automatic cycle or paid orders");
                    yield return Capture("auto-resumed");
                    Debug.Log("COAST_AUTO_PAUSE_PASS");
                    Toggle(Kind.Infantry);
                    Toggle(Kind.Infantry);
                    if(cycle.IndexOf(Kind.Infantry)!=2||cycle.IndexOf(Kind.AA)!=1||cycle.Next!=Kind.Tank)
                        throw new InvalidOperationException("Re-added infantry did not move to the end");
                }
                Debug.Log($"COAST_GATE_PASS {i} steps={count}");
            }
        }

        IEnumerator CheckCycleDrag()
        {
            var mouse=InputSystem.AddDevice<Mouse>();
            void Input(Vector2 point,bool down)
            {
                var state=new MouseState{position=ui.Pixel(point)};
                InputSystem.QueueStateEvent(mouse,down?state.WithButton(MouseButton.Left):state);
                InputSystem.Update();
                StrategyInput();
            }
            try
            {
                var site=workshop;
                var cycle=site.autoProduction;
                var paid=site.production[0];
                int funds=site.gold=site.SpendableLimit;
                var foot=StrategyShopKey(0).center;
                var tank=StrategyShopKey(1).center;
                var aa=StrategyShopKey(2).center;
                Input(foot,true);Input(StrategyShopKey(3).center,true);Input(StrategyShopKey(3).center,false);
                Input(foot,true);Input(tank,true);Input(foot,false);
                Input(foot,true);Input(tank,true);CancelGesture();Input(tank,false);
                if(pressed||cycleMoving||cycle.Next!=Kind.Tank||cycle.IndexOf(Kind.Infantry)!=1||site.gold!=funds)
                    throw new InvalidOperationException("Canceled drag placed an order");
                Input(aa,true);Input(tank,true);
                if(!cycleMoving||cycle.IndexOf(Kind.AA)!=2)throw new InvalidOperationException("Premature cycle change");
                yield return Capture("cycle-drag");
                Input(tank,false);
                if(cycle.Next!=Kind.AA||cycle.IndexOf(Kind.Tank)!=1||cycle.IndexOf(Kind.Infantry)!=2)
                    throw new InvalidOperationException("Failed to insert AA first");
                yield return Capture("cycle-drop");
                Input(aa,true);Input(foot,false);
                if(cycle.Next!=Kind.Tank||cycle.IndexOf(Kind.AA)!=2||site.gold!=funds||
                   site.production.Count!=1||site.production[0]!=paid)
                    throw new InvalidOperationException("Cycle drag affected paid work");
                Input(foot,true);Input(foot,false);
                if(site.production.Count!=2||site.production[1].kind!=Kind.Infantry||
                    site.gold!=funds-Rules.Get(Kind.Infantry).cost)
                    throw new InvalidOperationException("Registered card lost click-to-order");
                Debug.Log("COAST_CYCLE_DRAG_PASS");
            }
            finally {InputSystem.RemoveDevice(mouse);}
        }

        IEnumerator CheckCampaignLessons()
        {
            var kb=InputSystem.AddDevice<Keyboard>();
            void KeyPress(params Key[] keys)
            {
                InputSystem.QueueStateEvent(kb,new KeyboardState(keys));
                InputSystem.Update();StrategyInput();
                InputSystem.QueueStateEvent(kb,new KeyboardState());
                InputSystem.Update();
            }
            IEnumerator Expect(Drill step)
            {
                yield return null;yield return null;
                if(!tutorialActive||LessonAction!=step)throw new InvalidOperationException(
                    $"Lesson {strategy.mission} expected {step} got {LessonAction}, {strategy.Error}");
            }
            Vector2 Cell(int x,int y)=>view.OnScreen(ui,strategy.Tile(x,y).center);
            void Select(Kind k)=>Tap(view.StrategyPoint(ui,strategy.Units.Find(u=>u.team==LocalSide&&u.kind==k)));
            try
            {
                yield return null;yield return null;
                Tap(LessonOption.center);
                yield return Capture("academy-briefing");
                Tap(AcceptKey.center);
                yield return Expect(Drill.Infantry);
                KeyPress(Key.Space);
                KeyPress(Key.Tab);
                if(!ordersOnly||ShowProduction)throw new InvalidOperationException("Lesson shortcut bypass");
                yield return Capture("academy-infantry");
                Select(Kind.Infantry);
                yield return Expect(Drill.Move);
                yield return Capture("academy-move");
                StrategyRightClick(StrategyTag(lessonGoal).center);
                yield return Expect(Drill.Capture);
                if(ordersOnly)throw new InvalidOperationException("Pier order left battle paused");
                while(strategy.Ticks<90*Battle.Hz&&lessonGoal.team!=LocalSide&&!strategy.Finished)strategy.Tick();
                if(lessonGoal.team!=LocalSide)throw new InvalidOperationException("Pier capture exceeded 90s");
                Debug.Log($"COAST_PIER_SECONDS {strategy.Ticks/(float)Battle.Hz}");
                yield return Expect(Drill.Finish);
                yield return Capture("academy-captured");
                Tap(NextLessonKey.center);
                if(tutorialActive)throw new InvalidOperationException("lesson complete");
                KeyPress(Key.F1);
                if(!tutorialActive)throw new InvalidOperationException("reopen tutorial");
                yield return null;yield return null;
                Tap(SkipLessonKey.center);
                if(tutorialActive)throw new InvalidOperationException("skip tutorial");
                Debug.Log("COAST_ACADEMY_CAPTURE_PASS");
                for(int i=1;i<Lessons.Length;i++)
                {
                    BriefMission(i);
                    yield return null;yield return null;
                    KeyPress(Key.F1);
                    Tap(AcceptKey.center);
                    yield return Expect(Lessons[i][0]);
                    if(i==1)
                    {
                        Select(Kind.Tank);
                        yield return Expect(Drill.AttackMove);
                        KeyPress(Key.A);
                        yield return null;
                        Tap(Cell(7,8));
                        yield return Expect(Drill.Queue);
                        StrategyRightClick(Cell(9,8),true);
                        yield return Expect(Drill.Remove);
                        yield return Capture("academy-queue");
                        StrategyRightClick(Cell(9,8),true);
                        yield return Expect(Drill.SelectGroup);
                        Press(lessonFrom,BoxMode.Replace);
                        Release(lessonTo);
                    }
                    if(i==2)
                    {
                        Tap(StrategyTag(lessonHome).center);
                        yield return Expect(Drill.Rally);
                        StrategyRightClick(Cell(7,8));
                        yield return Expect(Drill.Route);
                        StrategyRightClick(Cell(9,8),true);
                        yield return Expect(Drill.Undo);
                        KeyPress(Key.LeftShift,Key.S);
                        yield return Expect(Drill.Reinforce);
                        Tap(StrategyShopKey(0).center);
                        yield return Expect(Drill.AutoOn);
                        var heli=StrategyShopKey(Array.IndexOf(Arsenal,Kind.Heli)).center;
                        int funds=lessonHome.gold;
                        StrategyRightClick(heli);
                        if(lessonHome.gold!=funds||lessonHome.autoProduction.Next!=Kind.Heli)
                            throw new InvalidOperationException("Auto-production must wait for funds");
                        yield return Expect(Drill.AutoAdd);
                        StrategyRightClick(StrategyShopKey(0).center);
                        if(lessonHome.autoProduction.IndexOf(Kind.Infantry)!=1||lessonHome.autoProduction.Next!=Kind.Heli)
                            throw new InvalidOperationException("Automatic infantry must follow helicopter");
                        yield return Expect(Drill.AutoQuantity);
                        Tap(QuantityKey(StrategyShopKey(0),1).center);
                        if(lessonHome.autoProduction.Quantity(Kind.Infantry)!=2)throw new InvalidOperationException("Automatic quantity");
                        yield return Expect(Drill.Production);
                        Tap(StrategyRunKey.center);
                        for(int tick=0;tick<6*Battle.Hz&&!lessonHome.production.Exists(j=>j.kind==Kind.Heli);tick++)
                            AdvanceStrategy(1f/Battle.Hz);
                        yield return null;
                        yield return Expect(Drill.AutoMove);
                        if(lessonHome.autoProduction.Next!=Kind.Infantry)
                            throw new InvalidOperationException("Missing next automatic infantry");
                        Press(StrategyShopKey(0).center);
                        MoveCycleCard(heli);
                        Release(heli);
                        yield return Expect(Drill.AutoOff);
                        if(lessonHome.autoProduction.Next!=Kind.Heli||lessonHome.autoProduction.IndexOf(Kind.Infantry)!=0)
                            throw new InvalidOperationException("Failed to move infantry before helicopter");
                        StrategyRightClick(heli);
                        yield return Expect(Drill.AutoEnd);
                        if(lessonHome.autoProduction.Count!=1||lessonHome.autoProduction.Next!=Kind.Infantry)
                            throw new InvalidOperationException("Removing helicopter changed infantry order");
                        StrategyRightClick(StrategyShopKey(0).center);
                        if(lessonHome.autoProduction.Count!=0||!lessonHome.production.Exists(j=>j.kind==Kind.Heli))
                            throw new InvalidOperationException("Disabling auto-production canceled the order");
                    }
                    if(i==3)
                    {
                        Select(Kind.Tank);
                        yield return Expect(Drill.Hold);
                        KeyPress(Key.H);
                        yield return Expect(Drill.Patrol);
                        KeyPress(Key.P);
                        yield return null;
                        Tap(Cell(7,8));
                        yield return Expect(Drill.Extend);
                        Press(Cell(9,8),BoxMode.Add);Release(Cell(9,8));
                        yield return Expect(Drill.Escort);
                        StrategyRightClick(view.StrategyPoint(ui,strategy.Units.Find(u=>u.kind==Kind.Infantry&&u.team==LocalSide)));
                    }
                    if(i==4)
                    {
                        Select(Kind.Frigate);
                        yield return Expect(Drill.Camera);
                        KeyPress(Key.C);
                        yield return Expect(Drill.Overview);
                        KeyPress(Key.C);
                        yield return Expect(Drill.Sail);
                        StrategyRightClick(Cell(9,1));
                    }
                    yield return Expect(Drill.Finish);
                }
                Debug.Log("COAST_ACADEMY_ALL_LESSONS_PASS");
            }
            finally { InputSystem.RemoveDevice(kb); }
        }

        IEnumerator CheckProductionModifiers()
        {
            // Virtual devices exercise both keys and releasing Shift before the mouse.
            var keyboard=InputSystem.AddDevice<Keyboard>();
            var mouse=InputSystem.AddDevice<Mouse>();
            void Input(Vector2 point,Key shift=Key.None,bool down=false)
            {
                var state=new MouseState{position=ui.Pixel(point)};
                InputSystem.QueueStateEvent(keyboard,shift==Key.None?new KeyboardState():new KeyboardState(shift));
                InputSystem.QueueStateEvent(mouse,down?state.WithButton(MouseButton.Left):state);
                InputSystem.Update();
                StrategyInput();
            }
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Production modifier "+step);
            }
            try
            {
                StartStrategy(0);
                var a=workshop;
                a.tier=4;a.gold=700;a.HP=a.MaxHP;
                yield return null;yield return null;
                var point=StrategyShopKey(0).center;
                Input(point,Key.LeftShift);
                yield return Capture("shift-five-preview");
                Check(productionPlan.Count==5&&a.production.Count==0&&a.gold==700,"single preview");
                Input(point,Key.LeftShift,true);
                Input(point);
                Check(a.production.Count==5&&a.gold==200&&a.production.TrueForAll(job=>job.kind==Kind.Infantry),"left Shift");
                Input(CampaignArea.center);
                yield return Capture("shift-five-single");
                Tap(ProductionSlot(2).center);
                Check(a.production.Count==4&&a.gold==300,"individual cancellation");
                Input(point,Key.RightShift,true);Input(point);
                Check(a.production.Count==5&&a.gold==200,"one slot left");
                Debug.Log("COAST_SHIFT_FIVE_SINGLE_PASS");
                StartStrategy(0);
                a=workshop;
                var b=strategy.Bases[1];
                yield return null;yield return null;
                Tap(StrategyShopKey(0).center);
                Tap(BasesKey.center);
                yield return null;yield return null;
                point=GroupShopKey(0).center;
                Input(point,Key.RightShift);
                yield return Capture("shift-five-distribution");
                Check(PlannedAt(a)==2&&PlannedAt(b)==3&&produceAll,"group preview");
                Input(point,Key.RightShift,true);Input(point,Key.RightShift);
                Input(CampaignArea.center);
                Check(a.production.Count==3&&b.production.Count==3&&a.gold==80&&b.gold==60&&
                    group==Selection.Bases&&produceAll,"right Shift distributes five in all mode");
                yield return Capture("shift-five-group");
                Debug.Log("COAST_SHIFT_FIVE_GROUP_PASS");
                StartStrategy(0);
                a=workshop;
                yield return null;yield return null;
                point=StrategyShopKey(1).center;
                Input(point,Key.LeftCtrl);
                yield return Capture("ctrl-max-single");
                Check(productionPlan.Count==2&&a.gold==380&&a.production.Count==0,"Ctrl preview uses actual gold");
                Input(point,Key.LeftCtrl,true);Input(point);
                Check(ShowProduction&&a.gold==20&&a.production.Count==2&&a.production.TrueForAll(job=>job.kind==Kind.Tank),
                    "left Ctrl single purchase, release before mouse");
                Debug.Log("COAST_CTRL_MAX_SINGLE_PASS");
                point=ProductionSlot(1).center;
                Input(point,Key.RightShift);
                yield return Capture("cancel-single");
                Check(cancelPlan.Count==2&&a.gold==20,"single Shift refund preview");
                Input(point,Key.RightShift,true);Input(point);
                Check(a.production.Count==0&&a.gold==380&&ShowProduction,"Shift cancels fewer than five");
                Tap(StrategyShopKey(1).center);
                Tap(StrategyShopKey(0).center);
                Tap(StrategyShopKey(0).center);
                yield return null;yield return null;
                Input(point,Key.LeftCtrl,true);Input(point);
                Check(a.production.Count==1&&a.production[0].kind==Kind.Tank&&a.gold==200,"Ctrl only matching units at one base");
                Debug.Log("COAST_CANCEL_BATCH_SINGLE_PASS");
                StartStrategy(0);
                a=workshop;b=strategy.Bases[1];
                a.tier=b.tier=3;
                a.HP=a.MaxHP;b.HP=b.MaxHP;
                a.gold=600;b.gold=350;
                yield return null;yield return null;
                Tap(StrategyShopKey(1).center);
                Tap(BasesKey.center);
                yield return null;yield return null;
                point=GroupShopKey(0).center;
                Input(point,Key.RightCtrl);
                yield return Capture("ctrl-max-preview");
                Check(productionPlan.Count==7&&PlannedAt(a)==4&&PlannedAt(b)==3&&productionPlan[0]==b,
                    "right Ctrl preview balances seven");
                Input(point,Key.RightCtrl,true);Input(point,Key.RightCtrl);
                Input(CampaignArea.center);
                Check(produceAll&&group==Selection.Bases&&a.gold==20&&b.gold==50&&a.production.Count==5&&
                    a.production[0].kind==Kind.Tank&&b.production.Count==3,"Ctrl fill preserves earlier order");
                yield return Capture("ctrl-max-group");
                Tap(GroupJobKey(0,2).center);
                Check(a.gold==120&&b.gold==50,"refund one of seven");
                Tap(GroupShopKey(0).center);
                Check(a.production.Count==5&&a.gold==20&&b.gold==50,"normal click after Ctrl");
                Debug.Log("COAST_CTRL_MAX_GROUP_PASS");
                Tap(StrategyRunKey.center);
                for(int tick=0;tick<Battle.Hz;tick++)AdvanceStrategy(1f/Battle.Hz);
                int aFunds=a.gold,bFunds=b.gold,before=strategy.Population(1).used;
                var tank=a.production[0];var first=b.production[0];var clicked=a.production[1];
                point=GroupJobKey(0,1).center;
                Input(point,Key.LeftShift);
                yield return Capture("cancel-five");
                Check(cancelPlan.Count==5&&MarkedForCancellation(clicked)&&!MarkedForCancellation(tank)&&
                    !MarkedForCancellation(first)&&a.gold==aFunds&&b.gold==bFunds,"Shift preview across bases");
                Input(point,Key.LeftShift,true);Input(point);
                Check(a.production.Count+b.production.Count==3&&!a.production.Contains(clicked)&&
                    a.gold+b.gold==aFunds+bFunds+500&&strategy.Population(1).used==before-10&&
                    tank.elapsed==Battle.Hz&&first.elapsed==Battle.Hz,"Shift cancels exactly five and keeps progress");
                yield return null;yield return null;
                point=GroupJobKey(1,0).center;
                Input(point,Key.RightCtrl);
                yield return Capture("cancel-all");
                Check(cancelPlan.Count==2&&MarkedForCancellation(first)&&!MarkedForCancellation(tank),"Ctrl preview");
                Input(point,Key.RightCtrl,true);Input(point);
                Check(a.production.Count==1&&a.production[0]==tank&&tank.elapsed==Battle.Hz&&b.production.Count==0&&
                    a.gold==aFunds+400&&b.gold==bFunds+300&&strategy.Population(1).used==before-14&&
                    group==Selection.Bases,"Ctrl refunds matching units to source sites");
                Input(CampaignArea.center);
                yield return Capture("cancel-result");
                Debug.Log("COAST_CANCEL_BATCH_GROUP_PASS");
                StartStrategy(0);
                a=workshop;b=strategy.Bases[1];
                a.tier=b.tier=4;a.gold=b.gold=700;
                foreach(var site in new[]{a,b})
                    foreach(var kind in new[]{Kind.Tank,Kind.Infantry,Kind.AA})
                        Check(strategy.QueueProduction(site,kind,1)!=null,"drag fixture");
                for(int i=0;i<Battle.Hz;i++)strategy.TickProduction(a);
                var active=a.production[0];var rear=a.production[2];var other=b.production[0];
                int funds=a.gold,used=strategy.Population(1).used;
                yield return null;yield return null;
                var head=ProductionSlot(0).center;
                var tail=ProductionSlot(2).center;
                Input(tail,down:true);Input(head,down:true);
                yield return Capture("queue-drag-single");
                Check(queueMoving&&moveTo==0&&VisibleJob(a,0)==rear&&a.production[0]==active,"preview only");
                Input(head);
                Check(a.production[0]==rear&&a.production[1]==active&&active.elapsed==Battle.Hz,"drag to first");
                yield return null;yield return null;
                Input(head,down:true);Input(tail,down:true);Input(head);
                Check(a.production[0]==rear&&a.production.Count==3,"drag back without refund");
                Tap(BasesKey.center);
                yield return null;yield return null;
                head=GroupJobKey(0,0).center;tail=GroupJobKey(0,2).center;
                var secondRow=GroupJobKey(1,0).center;
                Input(head,down:true);Input(tail,down:true);Input(tail,Key.Escape,true);Input(tail);
                Check(!queueMoving&&!strategyPaused&&a.production[0]==rear,"Esc aborts queue drag");
                Input(head,Key.LeftCtrl,true);Input(secondRow,down:true);Input(CampaignArea.center);
                Check(a.production[0]==rear&&b.production[0]==other&&a.gold==funds,"no transfer outside queues");
                Input(head,down:true);Input(tail,down:true);
                yield return Capture("queue-drag-group");
                Input(tail);
                Check(a.production[0]==active&&a.production[2]==rear&&b.production[0]==other,"insert at back");
                strategy.TickProduction(a);
                Check(active.elapsed==Battle.Hz+1,"resume partial progress");
                yield return null;yield return null;
                Input(secondRow,Key.LeftShift,true);Input(GroupJobKey(1,4).center);
                Check(b.production[2]==other&&a.production[0]==active&&strategy.Population(1).used==used&&
                    a.gold==funds&&b.gold==funds,"second row, empty slot and no extra cost");
                Input(CampaignArea.center);
                yield return Capture("queue-reordered");
                Debug.Log("COAST_QUEUE_DRAG_PASS");
                for(int i=0;i<2*Battle.Hz;i++)strategy.TickProduction(a);
                for(int i=0;i<Battle.Hz;i++)strategy.TickProduction(b);
                var paused=b.production[0];
                int progress=active.elapsed;
                Input(head,Key.LeftCtrl,true);Input(secondRow,down:true);
                yield return Capture("transfer-preview");
                Check(queueMoving&&moveSite==b&&moveTo==0&&VisibleJob(b,0)==active&&VisibleJob(b,1)==paused&&
                    VisibleJob(a,0)==a.production[1]&&a.production.Count==3&&b.production.Count==3,"cross-base preview");
                Input(secondRow);
                Check(a.production.Count==2&&b.production.Count==4&&b.production[0]==active&&
                    b.production[1]==paused&&active.elapsed==progress&&a.gold==funds&&b.gold==funds&&
                    strategy.Population(1).used==used,"move with work and funding");
                Input(CampaignArea.center);
                yield return Capture("transfer-done");
                strategy.TickProduction(b);
                Check(active.elapsed==progress+1&&paused.elapsed==Battle.Hz,"transferred unit resumes");
                Input(secondRow,Key.LeftShift,true);Input(GroupJobKey(0,4).center);
                Check(a.production[2]==active&&b.production[0]==paused&&active.elapsed==progress+1,"append to other base");
                yield return null;yield return null;
                Input(tail,down:true);Input(secondRow);
                yield return null;yield return null;
                Input(secondRow,down:true);Input(secondRow);
                Check(b.production[0]==paused&&a.gold==funds+active.Cost&&b.gold==funds,"refund to paying base");
                StartStrategy(0);
                a=workshop;b=strategy.Bases[1];
                var gun=strategy.QueueProduction(a,Kind.Artillery,1);
                yield return null;yield return null;
                Tap(BasesKey.center);
                yield return null;yield return null;
                head=GroupJobKey(0,0).center;secondRow=GroupJobKey(1,0).center;
                Input(head,down:true);Input(secondRow,down:true);
                yield return Capture("transfer-upgrade-preview");
                Check(queueMoving&&moveRefund==60&&moveCharge==60&&moveRetainedTier==1&&
                    a.gold==100&&b.gold==360&&a.Upgrading&&!b.Upgrading,"preview both treasury changes without payment");
                Input(secondRow);
                Check(!a.Upgrading&&a.gold==160&&b.Upgrading&&b.gold==300&&b.production[0]==gun&&
                    gun.payer==a,"drag transfers the automatic upgrade");
                Input(CampaignArea.center);
                yield return Capture("transfer-upgrade-done");
                Debug.Log("COAST_TRANSFER_PASS");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        IEnumerator CheckMultiBaseProduction()
        {
            var a=strategy.Bases[0];
            var b=strategy.Bases[1];
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Multi-base UI "+step);
            }
            void Toggle(StrategyBase site)
            {
                var p=StrategyTag(site).center;
                Press(p,BoxMode.Add);
                Release(p);
            }
            Toggle(b);
            yield return null;yield return null;
            Check(group==Selection.Bases&&pickedBases.Count==2&&commonRoster.Count==11&&produceAll,"shift add");
            ui.pointer=GroupShopKey(commonRoster.IndexOf(Kind.Artillery)).center;
            yield return Capture("multibase-auto-upgrade-preview");
            Tap(GroupShopKey(commonRoster.IndexOf(Kind.Artillery)).center);
            yield return null;yield return null;
            Check(a.PlannedTier==2&&b.PlannedTier==2&&a.gold==100&&b.gold==80&&
                a.production.Count==1&&b.production.Count==1,"Buy both projects and orders from the roster");
            ui.pointer=GroupJobKey(0,0).center;
            yield return null;yield return null;
            Check(cancelUpgradeRefund==60,"Selected row includes its own upgrade refund");
            Press(GroupJobKey(0,0).center,selectKind:true);Release(GroupJobKey(0,0).center);
            yield return null;yield return null;
            Check(a.gold==380&&b.gold==360&&!a.Upgrading&&!b.Upgrading&&a.production.Count==0&&b.production.Count==0,
                "Ctrl cancellation refunds both automatic projects");
            b.gold=180;
            Press(GroupUpgradeKey.center,selectKind:true);Release(GroupUpgradeKey.center);
            yield return null;yield return null;
            Check(a.PlannedTier==4&&b.PlannedTier==3&&a.gold==20&&b.gold==0,"Ctrl upgrade per treasury");
            Press(UndoSelectedUpgradesKey.center,selectKind:true);Release(UndoSelectedUpgradesKey.center);
            yield return null;yield return null;
            Check(a.PlannedTier==2&&b.PlannedTier==2&&a.gold==320&&b.gold==120&&a.Upgrading&&b.Upgrading&&
                ui.At(UndoSelectedUpgradesKey.center)==null,"Ctrl group undo retains both T2 upgrades");
            Tap(CancelSelectedUpgradesKey.center);
            Check(a.gold==380&&b.gold==180,"Ctrl upgrade group refund");
            b.gold=360;
            yield return null;yield return null;
            Tap(GroupUpgradeKey.center);
            Check(a.Upgrading&&b.Upgrading&&a.gold==320&&b.gold==300,"group upgrade");
            yield return null;yield return null;
            Tap(GroupUpgradeKey.center);
            yield return null;yield return null;
            Check(a.PlannedTier==3&&b.PlannedTier==3&&a.gold==200&&b.gold==180,"T3 on both queues");
            Tap(UndoSelectedUpgradesKey.center);
            yield return null;yield return null;
            Check(a.PlannedTier==2&&b.PlannedTier==2&&a.gold==320&&b.gold==300,"undo T3 on both queues");
            Check(commonRoster.Contains(Kind.Artillery)&&commonRoster.Contains(Kind.Fighter),"Upcoming and future tiers");
            Tap(GroupShopKey(commonRoster.IndexOf(Kind.Repair)).center);
            yield return null;yield return null;
            Check(a.production.Count==1&&b.production.Count==1&&a.gold==120&&b.gold==100,"T2 group pre-order");
            Tap(GroupShopKey(commonRoster.IndexOf(Kind.Infantry)).center);
            yield return null;yield return null;
            Check(a.production.Count==2&&b.production.Count==2&&strategy.ActiveProduction(a)==a.production[1]&&
                strategy.ActiveProduction(b)==b.production[1],"Both rows train infantry behind repair vehicles");
            yield return Capture("multibase-skip-tier-wait");
            Tap(GroupJobKey(0,1).center);
            Tap(GroupJobKey(1,1).center);
            yield return null;yield return null;
            Tap(CancelSelectedUpgradesKey.center);
            Check(!a.Upgrading&&!b.Upgrading&&a.gold==380&&b.gold==360&&group==Selection.Bases&&
                a.production.Count==0&&b.production.Count==0,
                "bulk refund preserves selection");
            yield return null;yield return null;
            Check(ui.At(CancelSelectedUpgradesKey.center)==null,"disable bulk refund when idle");
            Tap(GroupUpgradeKey.center);
            yield return null;yield return null;
            Tap(GroupUpgradeCancelKey(BaseQueueRow(0)).center);
            Check(!pickedBases[0].Upgrading&&pickedBases[1].Upgrading&&group==Selection.Bases,"cancel one upgrade");
            Tap(GroupUpgradeCancelKey(BaseQueueRow(1)).center);
            Check(!a.Upgrading&&!b.Upgrading&&a.gold==380&&b.gold==360,"group refund");
            Toggle(a);
            Check(ShowProduction&&workshop==b,"shift remove");
            Tap(BasesKey.center);
            yield return null;yield return null;
            Tap(GroupShopKey(1).center);
            Check(a.production.Count==1&&b.production.Count==1&&a.gold==200&&b.gold==180,"all tanks");
            Tap(GroupShopKey(0).center);
            Check(a.production.Count==2&&b.production.Count==2&&group==Selection.Bases,"repeat all");
            Tap(StrategyRunKey.center);
            for(int tick=0;tick<2*Battle.Hz;tick++)AdvanceStrategy(1f/Battle.Hz);
            ui.pointer=CampaignArea.center;
            yield return Capture("multibase-all");
            Check(a.production[0].elapsed==b.production[0].elapsed&&a.production[0].elapsed>0,"independent progress");
            int left=a.gold,right=b.gold;
            Tap(GroupJobKey(1,0).center);
            Check(b.gold==right+180&&b.production.Count==1&&a.production.Count==2&&a.gold==left,"cancel one");
            Tap(GroupModeKey(false).center);
            Tap(GroupShopKey(0).center);
            Check(a.production.Count==2&&b.production.Count==2&&b.gold==right+80,"shortest");
            Tap(GroupShopKey(0).center);
            Check(a.production.Count==2&&b.production.Count==3&&b.gold==right-20,"shortest remaining time");
            Tap(GroupShopKey(0).center);
            Check(a.production.Count==3&&b.production.Count==3&&a.gold==left-100,"rebalance");
            for(int tick=0;tick<Battle.Hz;tick++)AdvanceStrategy(1f/Battle.Hz);
            ui.pointer=GroupJobKey(1,1).center;
            yield return Capture("multibase-auto");
            Check(group==Selection.Bases&&pickedBases.Count==2&&b.production[0].elapsed==Battle.Hz,"preserve group");
            a.tier=4;b.tier=2;
            yield return null;yield return null;
            Check(commonRoster.Count==11&&commonRoster.Contains(Kind.Fighter),"auto-upgrade independent of current tier");
            b.tier=4;
            yield return null;yield return null;
            Check(commonRoster.Count==11&&!commonRoster.Contains(Kind.Frigate),"exclude ships");
            Tap(BaseQueueRow(1).position+new Vector2(42,15));
            Check(ShowProduction&&workshop==b,"open specific site");
            Debug.Log("COAST_MULTIBASE_UI_PASS");
        }

        IEnumerator CheckControlGroups()
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Control groups "+step);
            }
            // Send events only to a virtual device inside this batch test.
            var keyboard=InputSystem.AddDevice<Keyboard>();
            void Stroke(params Key[] keys)
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
                InputSystem.Update();
                StrategyInput();
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                InputSystem.Update();
            }
            try
            {
                Vector2 At(int x,int y)=>view.OnScreen(ui,strategy.Tile(x,y).center);
                Press(At(2,5),BoxMode.Replace);
                Release(At(6,12));
                Check(pickedUnits.Count>1,"select a formation");
                var original=pickedUnits.ToArray();
                var ship=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Frigate);
                Stroke(Key.LeftCtrl,Key.Digit1);
                Check(activeControlGroup==1&&view.CampaignZoom==1,"assign with left Ctrl");
                yield return Capture("control-group-assigned");
                PickUnit(ship);
                Stroke(Key.RightCtrl,Key.Numpad0);
                Check(activeControlGroup==0&&squad==ship,"right Ctrl and keypad zero");
                Stroke(Key.LeftShift,Key.Digit2);
                Check(controlGroups[2].Count==1&&controlGroups[2][0]==ship,"append to empty group");
                SelectBase(workshop);
                var before=Camera.main.transform.position;
                Stroke(Key.Numpad1);
                Check(!ShowProduction&&pickedUnits.Count==original.Length&&Array.TrueForAll(original,pickedUnits.Contains),
                    "recall original selection");
                yield return null;
                Check(view.CampaignZoom==1&&Camera.main.transform.position==before,"first tap keeps camera");
                Stroke(Key.RightShift,Key.Numpad2);
                Check(controlGroups[2].Count==original.Length+1&&controlGroups[2].Contains(ship)&&
                    Array.TrueForAll(original,controlGroups[2].Contains),"append multi-selection to existing group");
                Check(activeControlGroup==1&&pickedUnits.Count==original.Length&&!pickedUnits.Contains(ship),
                    "append preserves current selection");
                yield return Capture("control-group-append");
                Stroke(Key.LeftShift,Key.Digit2);
                Stroke(Key.Digit2);
                Check(pickedUnits.Count==original.Length+1&&squad==ship&&view.CampaignZoom==1,
                    "no duplicates and append does not count as recall");
                Stroke(Key.Digit1);
                lastRecallTime-=1;
                Stroke(Key.Digit1);
                Check(view.CampaignZoom==1,"slow repeat keeps camera");
                Stroke(Key.Digit0);
                Check(squad==ship&&pickedUnits.Count==1&&view.CampaignZoom==1,"different number breaks double tap");
                Stroke(Key.Digit1);
                Stroke(Key.Digit1);
                yield return Capture("control-group-focused");
                Check(view.CampaignZoom>1&&Camera.main.transform.position!=before&&
                    pickedUnits.TrueForAll(u=>CampaignArea.Contains(view.OnScreen(ui,u.Position))),"double tap centres group");
                Check(pickedUnits.TrueForAll(u=>u.goal==null),"no movement orders on recall");
                Stroke(Key.A);
                Tap(At(7,8));
                Check(pickedUnits.TrueForAll(u=>u.AttackMoving),"attack move with recalled group");
                Stroke(Key.S);
                PickUnit(original[0]);
                Stroke(Key.LeftCtrl,Key.Digit0);
                PickUnit(strategy.Units.Find(u=>u.team==2));
                Stroke(Key.LeftCtrl,Key.Digit0);
                Stroke(Key.LeftShift,Key.Digit2);
                Check(controlGroups[2].Count==original.Length+1,"reject enemy append");
                Stroke(Key.Digit0);
                Check(squad==original[0]&&pickedUnits.Count==1,"replace and reject enemy assignment");
                strategy.Disband(pickedUnits);
                ClearCommand();
                Stroke(Key.Digit1);
                Check(pickedUnits.Count==original.Length-1&&!pickedUnits.Contains(original[0]),"skip removed member");
                Stroke(Key.Digit0);
                Check(activeControlGroup==1&&pickedUnits.Count==original.Length-1,"empty slot preserves selection");
                Stroke(Key.LeftShift,Key.Digit2);
                Check(controlGroups[2].Count==original.Length&&!controlGroups[2].Contains(original[0]),"discard casualties on append");
                Debug.Log("COAST_GROUP_APPEND_PASS");
                Debug.Log("COAST_CONTROL_GROUPS_PASS");
                var port=strategy.Bases[0];
                var hq=strategy.Bases[1];
                SelectBase(port);
                Stroke(Key.LeftCtrl,Key.Digit9);
                PickUnit(ship);
                view.CenterMap(strategy.Bases[4].tile.center);
                yield return null;yield return null;
                var farCamera=Camera.main.transform.position;
                Stroke(Key.RightShift,Key.Digit9);
                Stroke(Key.Numpad9);
                Check(ShowProduction&&workshop==port&&pickedUnits.Count==0&&activeControlGroup==9,"recall production");
                Check(Camera.main.transform.position==farCamera,"single base recall does not pan");
                Stroke(Key.Digit9);
                yield return Capture("academy-base-group");
                Check(view.CampaignZoom>1&&Camera.main.transform.position!=farCamera&&
                    CampaignArea.Contains(view.OnScreen(ui,port.tile.center)),"double tap base within camera bounds");
                SelectBase(hq);
                Stroke(Key.LeftShift,Key.Numpad9);
                Stroke(Key.Digit9);
                Check(group==Selection.Bases&&pickedBases.Count==2&&pickedBases.Contains(port)&&pickedBases.Contains(hq),"append base");
                hq.team=2;
                Stroke(Key.Digit9);
                Check(ShowProduction&&workshop==port&&baseGroups[9].Count==1,"discard captured building");
                PickUnit(ship);
                Stroke(Key.LeftCtrl,Key.Digit9);
                SelectBase(port);
                Stroke(Key.Digit9);
                Check(!ShowProduction&&squad==ship&&baseGroups[9]==null,"replace building with unit");
                Debug.Log("COAST_BUILDING_HOTKEYS_PASS");
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        IEnumerator CheckVisibleKind()
        {
            var tank=strategy.Units.Find(u=>u.team==LocalSide&&u.kind==Kind.Tank);
            var enemy=strategy.Units.Find(u=>u.team!=LocalSide&&u.kind==Kind.Tank);
            var other=strategy.Produce(workshop,Kind.Tank,LocalSide);
            var distant=strategy.Produce(workshop,Kind.Tank,LocalSide);
            var heli=strategy.Units.Find(u=>u.team==LocalSide&&u.kind==Kind.Heli);
            tank.tile=heli.tile=strategy.Tile(7,8);
            other.tile=strategy.Tile(9,8);
            enemy.tile=strategy.Tile(10,9);
            distant.tile=strategy.Tile(20,10);
            strategy.RefreshVision();
            view.ZoomMap(2.6f,CampaignArea.center,ui);
            view.CenterMap(strategy.Tile(8,8).center);
            yield return null;yield return null;
            Vector2 Point(StrategyUnit u)=>view.StrategyPoint(ui,u);
            if(!strategy.Spotted(enemy)||!OnBoard(Point(enemy))||OnBoard(Point(distant)))
                throw new InvalidOperationException("Visible kind test layout");
            Tap(Point(heli));Tap(Point(tank));
            if(squad!=tank||pickedUnits.Count!=1)throw new InvalidOperationException("Different units in one hex");
            Tap(Point(tank));
            if(pickedUnits.Count!=2||squad!=tank||!pickedUnits.Contains(other))
                throw new InvalidOperationException("Only friendly on-screen tanks");
            yield return Capture("double-click-tanks");
            // Exercise the normal pointer and key path entirely inside the batch player.
            var keyboard=InputSystem.AddDevice<Keyboard>();
            var mouse=InputSystem.AddDevice<Mouse>();
            void ModifiedClick(Key modifier,StrategyUnit unit)
            {
                var state=new MouseState{position=ui.Pixel(Point(unit))};
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(modifier));
                InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left));
                InputSystem.Update();
                StrategyInput();
                // Releasing the modifier first must not change the pending click.
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left,false));
                InputSystem.Update();
                StrategyInput();
            }
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException($"Modified click {step} ({pickedUnits.Count} selected)");
            }
            try
            {
                AssignControlGroup(4);
                ModifiedClick(Key.LeftShift,heli);
                Check(pickedUnits.Count==3&&pickedUnits.Contains(heli)&&activeControlGroup<0,"add helicopter");
                yield return Capture("shift-click-add");
                ModifiedClick(Key.RightShift,tank);
                Check(pickedUnits.Count==2&&squad==other&&pickedUnits.Contains(heli),"remove primary tank");
                ModifiedClick(Key.LeftShift,enemy);
                ModifiedClick(Key.LeftCtrl,enemy);
                Check(pickedUnits.Count==2&&squad==other&&pickedUnits.Contains(heli),"ignore enemy");
                ModifiedClick(Key.LeftShift,other);
                ModifiedClick(Key.LeftShift,heli);
                Check(squad==null&&pickedUnits.Count==0,"remove final unit");
                ModifiedClick(Key.RightShift,heli);
                Check(pickedUnits.Count==1&&squad==heli,"begin a new selection");
                ModifiedClick(Key.RightCtrl,tank);
                Check(squad==tank&&pickedUnits.Count==2&&pickedUnits.Contains(other),"match double-click selection");
                yield return Capture("ctrl-click-tanks");
                PickGroup(false);
                ModifiedClick(Key.LeftShift,tank);
                Check(group==Selection.None&&!pickedUnits.Contains(tank)&&pickedUnits.Contains(distant),"edit all-army selection");
                RecallControlGroup(4);
                Check(pickedUnits.Count==2&&squad==tank&&pickedUnits.Contains(other),"saved group stays intact");
                Check(strategy.Units.TrueForAll(u=>u.goal==null&&u.merge==null),"selection never issues an order");
                Debug.Log("COAST_MODIFIER_CLICKS_PASS");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
            OverviewMap();
            yield return null;yield return null;
            Tap(Point(other));Tap(Point(other));
            if(pickedUnits.Count!=3||!pickedUnits.Contains(distant)||pickedUnits.Contains(enemy))
                throw new InvalidOperationException("Recheck visibility after zoom");
            Debug.Log("COAST_VISIBLE_KIND_PASS");
        }

        IEnumerator CheckBoxSelection()
        {
            void Assert(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException($"Box selection {step} ({pickedUnits.Count} selected)");
            }
            Vector2 At(int x,int y)=>view.OnScreen(ui,strategy.Tile(x,y).center);
            var ship=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Frigate);
            var tank=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Tank);
            var foot=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Infantry);
            Press(At(8,12),BoxMode.Replace);Release(At(19,5));
            Assert(squad==null&&!strategy.Units.Exists(u=>u.goal!=null),"ignore enemies");
            Press(At(6,12),BoxMode.Replace);Release(At(2,9));
            Assert(pickedUnits.Count==1&&squad==tank,"single unit");
            var solo=strategy.Tile(7,8);
            yield return null;yield return null;
            Tap(new Vector2(OrdersX+180,ui.H-54));
            Assert(armedPoint==PointCommand.AttackMove,"arm attack move from button");
            ui.pointer=At(7,8);
            yield return Capture("attack-move-ready");
            Tap(At(7,8));
            Assert(tank.AttackMoving&&tank.goal==solo&&squad==tank,"attack move click");
            ArmAttackMove();
            StrategyRightClick(At(6,6));
            Assert(!TargetingPoint&&tank.AttackMoving&&tank.goal==solo,"cancel destination");
            HaltSquad();
            Assert(!tank.AttackMoving&&tank.goal==null,"stop attack move");
            StrategyRightClick(MapDot(RadarArea,solo,strategy));
            Assert(tank.goal==solo&&squad==tank&&foot.goal==null,"minimap single unit");
            StrategyRightClick(RadarKey.center);
            Assert(tank.goal==solo&&showRadar,"minimap toggle ignores right click");
            strategy.Halt(tank);
            Press(At(2,5),BoxMode.Add);Release(At(6,12));
            Assert(pickedUnits.Count==3&&pickedUnits.Contains(tank),"add without duplicates");
            Press(At(9,8),BoxMode.Replace);StrategyMove(At(12,9));
            Assert(DrawingBox&&boxMembers.Count==0,"empty preview");
            StrategyRightClick(At(12,9));
            Assert(!DrawingBox&&pickedUnits.Count==3&&tank.goal==null,"cancel");
            ClearCommand();
            view.ZoomMap(1.62f,CampaignArea.center,ui);
            view.CenterMap(strategy.Tile(6,6).center);
            yield return null;yield return null;
            Vector2 start=At(6,11);
            Vector2 end=new Vector2(At(2,6).x,view.StrategyPoint(ui,foot).y-32);
            Press(start,BoxMode.Replace);
            StrategyMove(end);
            ui.pointer=end;
            yield return Capture("strategy-box");
            Assert(DrawingBox&&boxMembers.Count==4&&squad==null&&Vector2.Distance(start,At(6,11))<1,"reverse drag without pan");
            Release(end);
            Assert(pickedUnits.Count==4&&!pickedUnits.Contains(ship)&&pickedUnits.TrueForAll(u=>u.team==1),"allies only");
            yield return null;yield return null;
            var destination=strategy.Tile(6,7);
            Tap(At(7,8));
            Assert(pickedUnits.TrueForAll(u=>u.goal!=null&&u.goal.Distance(strategy.Tile(7,8))<=1),"left order");
            Press(view.StrategyPoint(ui,tank),BoxMode.Replace);Release(At(7,9));
            Assert(pickedUnits.Count==4&&pickedUnits.TrueForAll(u=>u.goal.Distance(strategy.Tile(7,9))<=1),"drag selected unit");
            StrategyRightClick(At(6,7));
            Assert(pickedUnits.TrueForAll(u=>u.goal==destination)&&ship.goal==null,"compact right order");
            var cameraBefore=Camera.main.transform.position;
            float zoomBefore=view.CampaignZoom;
            var distant=strategy.Tile(18,9);
            Assert(!CampaignArea.Contains(At(18,9)),"offscreen destination");
            ArmAttackMove();
            Tap(MapDot(RadarArea,distant,strategy));
            Assert(pickedUnits.TrueForAll(u=>u.AttackMoving&&u.goal==distant)&&radarAttack,"minimap group attack move");
            Debug.Log("COAST_ATTACK_MOVE_PASS");
            StrategyRightClick(MapDot(RadarArea,distant,strategy));
            yield return Capture("campaign-minimap-order");
            Assert(pickedUnits.Count==4&&pickedUnits.TrueForAll(u=>u.goal==distant&&u.focus==null)
                &&ship.goal==null&&radarDestination==distant,"minimap group move");
            Assert(Camera.main.transform.position==cameraBefore&&view.CampaignZoom==zoomBefore,"minimap order keeps camera");
            StrategyRightClick(MapDot(RadarArea,destination,strategy));
            Assert(pickedUnits.TrueForAll(u=>u.goal==destination),"minimap regroup");
            Tap(StrategyRunKey.center);
            for(int i=0;i<Mathf.CeilToInt(16*Battle.Hz/Rules.MovementScale);i++)
            {
                AdvanceStrategy(1f/Battle.Hz);
                if(i%10==0)yield return null;
            }
            Tap(StrategyRunKey.center);
            Assert(pickedUnits.TrueForAll(u=>u.tile==destination)
                &&ship.tile==strategy.Tile(4,1),"compact arrival");
            yield return Capture("strategy-box-arrival");
            Debug.Log("COAST_RADAR_ORDER_PASS campaign");
            Debug.Log("COAST_BOX_PASS");
        }

        IEnumerator CheckStack()
        {
            var center=strategy.Tile(5,7);
            Vector2 Unit(StrategyUnit u)=>view.OnScreen(ui,view.StrategyPosition(u)+Vector3.up*view.Height(u.kind)*.38f);
            for(int i=0;i<4;i++)
            {
                Tap(StrategyTag(strategy.Bases[i%2]).center);
                yield return null;yield return null;
                Tap(StrategyShopKey(1).center);
                strategy.FinishTestProduction();
                yield return null;yield return null;
            }
            Tap(ArmyKey.center);
            StrategyRightClick(MapDot(RadarArea,center,strategy));
            if(group!=Selection.None||radarDestination!=center)throw new InvalidOperationException("All units via minimap");
            Tap(StrategyRunKey.center);
            for(int i=0;i<Mathf.CeilToInt(23*Battle.Hz/Rules.MovementScale);i++)
            {
                AdvanceStrategy(1f/Battle.Hz);
                if(i%10==0)yield return null;
            }
            Tap(StrategyRunKey.center);
            var stack=strategy.Units.FindAll(u=>u.team==1&&u.tile==center);
            if(stack.Count!=5||stack.FindAll(u=>u.Air).Count!=2||strategy.Units.FindAll(u=>u.team==1&&u.tile.Distance(center)<=1).Count!=8)
                throw new InvalidOperationException("Stack arrival "+stack.Count);
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(center.center);
            yield return null;yield return null;
            foreach(var u in stack)
            {
                // Separate deliberate single clicks from the double-click window, even in batch mode.
                while(Time.unscaledTime-lastTapTime<=.36f)yield return null;
                Tap(Unit(u));
                if(squad!=u||pickedUnits.Count!=1)
                {
                    yield return Capture("strategy-pick-error");
                    throw new InvalidOperationException($"Stack pick {u.id} {u.kind} at {Unit(u)} got {squad?.id}, count {pickedUnits.Count}");
                }
                yield return null;yield return null;
            }
            while(Time.unscaledTime-lastTapTime<=.36f)yield return null;
            Tap(Unit(stack[0]));
            yield return null;yield return null;
            Tap(StackAllKey.center);
            if(pickedUnits.Count!=5)throw new InvalidOperationException("Stack select");
            ui.pointer=Unit(stack[0]);
            yield return Capture("strategy-stack");
            var helicopter=stack.Find(u=>u.Air);
            if(view.StackSize(center)!=3||view.StrategyPosition(helicopter).y-center.center.y<1.3f)
                throw new InvalidOperationException("Helicopter clearance");
            Tap(StackNext.center);
            yield return null;yield return null;
            Tap(StackCard(0).center);
            if(squad!=stack[3]||pickedUnits.Count!=1)throw new InvalidOperationException("Fourth stack card");
            yield return null;yield return null;
            Tap(StackNext.center);
            yield return null;yield return null;
            Tap(StackCard(2).center);
            if(squad!=stack[2]||pickedUnits.Count!=1)throw new InvalidOperationException("Stack card");
            Tap(ArmyKey.center);Tap(Unit(stack[0]));
            if(group!=Selection.None||stack.Exists(u=>u.goal!=center))
                throw new InvalidOperationException("Rally on occupied tile");
            Debug.Log("COAST_AIR_STACK_PASS 3 surface + 2 helicopters");
            Debug.Log("COAST_STACK_PASS");
        }

        IEnumerator CheckOrders()
        {
            void Assert(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException("Strategy controls: "+message+" "+strategy.Error);
            }
            Vector2 Site(int i)=>StrategyTag(strategy.Bases[i]).center;
            Vector2 Unit(StrategyUnit u)=>view.OnScreen(ui,view.StrategyPosition(u)+Vector3.up*view.Height(u.kind)*.38f);
            Vector2 Point(int x,int y)=>view.OnScreen(ui,strategy.Tile(x,y).center);
            var a=strategy.Bases[0];var b=strategy.Bases[1];
            var tank=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Tank);
            var heli=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Heli);
            var infantry=strategy.Units.Find(u=>u.team==1&&u.kind==Kind.Infantry);
            int gold=a.gold;
            Press(Site(0));Release(HelpKey.center);
            Press(Site(0));Release(StrategyShopKey(0).center);
            Press(Site(0));Release(new Vector2(5,ui.H-1));
            Assert(a.gold==gold&&a.built==0,"cancel outside map");
            Press(Site(0));StrategyMove(Site(2));ui.pointer=Site(2);
            yield return Capture("strategy-dispatch");
            Assert(a.gold==gold,"free preview");
            Release(Site(2));
            strategy.FinishTestProduction();
            Assert(squad?.kind==Kind.Infantry&&squad.goal==strategy.Bases[2].tile&&a.gold==gold-100,"drag HQ");
            Tap(ArmyKey.center);
            Assert(group==Selection.Armies&&pickedUnits.Count==6,"select all");
            Press(Point(6,8));StrategyMove(Point(11,8));ui.pointer=Point(11,8);
            yield return Capture("strategy-group");
            Release(Point(11,8));
            Assert(group==Selection.None&&squad==null&&tank.goal!=null&&infantry.goal!=null&&
                strategy.Units.FindAll(u=>u.team==1&&u.goal==strategy.Tile(11,8)).Count==5,"fill target hex first");
            Press(ArmyKey.center);Release(Site(4));
            Assert(group==Selection.None&&tank.goal==strategy.Bases[4].tile,"direct group drag");
            Tap(BasesKey.center);
            StrategyRightClick(MapDot(RadarArea,strategy.Bases[3].tile,strategy));
            Assert(group==Selection.Bases&&a.built==1&&b.built==0&&a.rallyPoint==strategy.Bases[3].tile&&
                b.rallyPoint==a.rallyPoint,"set all HQ rally points without recruiting");
            Press(BasesKey.center);StrategyMove(Site(3));ui.pointer=Site(3);
            yield return Capture("strategy-headquarters");
            Release(Site(3));
            strategy.FinishTestProduction();
            Assert(group==Selection.None&&a.built==2&&b.built==1&&squad==null,"all HQ dispatch");
            b.gold=5;
            Tap(BasesKey.center);Tap(Site(3));
            strategy.FinishTestProduction();
            Assert(b.gold==5&&b.built==1&&a.built==3&&group==Selection.None,"skip broke HQ");
            heli.tile=tank.tile;
            yield return null;yield return null;
            var tankPoint=Unit(tank);
            Tap(tankPoint);Tap(tankPoint);
            Assert(pickedUnits.Count==1&&squad==tank,"double click excludes other kinds in shared cell");
            yield return null;yield return null;
            Tap(StackAllKey.center);
            Assert(pickedUnits.Count==2&&pickedUnits.Contains(heli)&&pickedUnits.Contains(tank),"select all at shared cell");
            Press(tankPoint);Release(Site(5));
            Assert(heli.goal==tank.goal&&tank.goal==strategy.Bases[5].tile,"shared cell order");
            heli.tile=strategy.Tile(4,6);
            strategy.Halt(tank);tank.tile=b.tile;tank.hp-=20;b.gold=210;
            yield return null;yield return null;
            Tap(Unit(tank));
            yield return Capture("strategy-selected");
            Assert(squad==tank&&pickedUnits.Count==1,"pick garrison");
            Tap(RefillKey.center);
            Assert(tank.hp==tank.Spec.hp&&b.gold<210,"replenish");
            yield return null;yield return null;
            Tap(EnterBaseKey.center);
            Assert(!strategy.Units.Contains(tank)&&workshop==b&&ShowProduction,"enter HQ");
            yield return null;yield return null;
            Tap(Unit(heli));
            yield return null;yield return null;
            Tap(DisbandKey.center);
            yield return null;yield return null;
            Tap(CancelDisbandKey.center);
            Assert(!confirmDisband&&strategy.Units.Contains(heli)&&squad==heli,"cancel disband");
            yield return null;yield return null;
            Tap(DisbandKey.center);
            yield return null;yield return null;
            Tap(ConfirmDisbandKey.center);
            Assert(!confirmDisband&&!strategy.Units.Contains(heli)&&squad==null,"confirm disband");
            Debug.Log("COAST_COMMANDS_PASS");
        }
    }
}
