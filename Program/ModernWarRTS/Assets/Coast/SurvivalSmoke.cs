using System;
using System.Collections;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        string testTrainingBestKey;
        IEnumerator CheckTrainingProgression()
        {
            testTrainingBestKey="Test.TrainingBest."+Guid.NewGuid().ToString("N");
            try
            {
                yield return CheckTrainingRecord();
            }
            finally
            {
                for(int level=1;level<=StrategyMatch.MaxDifficulty;level++)
                    PlayerPrefs.DeleteKey(ClearTimeKey(testTrainingBestKey,level));
                PlayerPrefs.DeleteKey(testTrainingBestKey);
                PlayerPrefs.Save();
                testTrainingBestKey=null;
            }
        }

        IEnumerator CheckTrainingRecord()
        {
            void Win(int level,int next,int ticks=400)
            {
                string key=ClearTimeKey(testTrainingBestKey,level);
                int oldTicks=PlayerPrefs.GetInt(key);
                while(strategy.Ticks<ticks-1&&!strategy.Finished)strategy.Tick();
                bool improved=level>bestTrainingLevel;
                int best=Math.Max(bestTrainingLevel,level);
                foreach(var site in strategy.Bases)site.team=1;
                AdvanceSurvival(.25f);
                AdvanceSurvival(.25f);
                if(!strategy.Won||strategy.TrainingLevel!=level||SuggestedTrainingLevel!=next||
                    bestTrainingLevel!=best||PlayerPrefs.GetInt(testTrainingBestKey)!=best)
                    throw new InvalidOperationException("Training victory at level "+level);
                if(CanLowerTraining||CanAdvanceTraining!=(level<StrategyMatch.MaxDifficulty))
                    throw new InvalidOperationException("Next difficulty button at level "+level);
                if(newRecord!=improved||resultBestLevel!=best)
                    throw new InvalidOperationException("Training victory record at level "+level);
                bool faster=oldTicks==0||ticks<oldTicks;
                if(strategy.Ticks!=ticks||newTimeRecord!=faster||previousClearTicks!=oldTicks||
                    PlayerPrefs.GetInt(key)!=(faster?ticks:oldTicks))
                    throw new InvalidOperationException("Training time at level "+level);
            }

            Win(1,2,571);
            yield return Capture("training-next");
            Tap(ChangeTrainingLevelKey.center);
            if(strategy.TrainingLevel!=2||strategy.Bases[0].Income!=8||strategy.Units.Count!=0||
                strategy.Owned(1)!=1||SurvivalOver||CanChangeTrainingLevel)
                throw new InvalidOperationException("Next difficulty should start a fresh level two battle");
            Win(2,3);
            yield return Capture("training-record-up");
            Tap(SurvivalResumeKey.center);
            if(strategy.TrainingLevel!=2||SuggestedTrainingLevel!=3||SurvivalOver)
                throw new InvalidOperationException("Retry should keep level two and the level three recommendation");
            strategyFast=true;
            AdvanceStrategy(.1f);
            if(BattleBestTicks!=400||BattleElapsedTicks!=4||PastBestTime)
                throw new InvalidOperationException("Double speed training clock at level two");
            ToggleOrders();
            AdvanceStrategy(.25f);
            if(BattleElapsedTicks!=4)throw new InvalidOperationException("Paused training clock");
            ToggleOrders();
            for(int tick=4;tick<310;tick++)strategy.Tick();
            yield return Capture("training-clock");
            if(lastCountdownSecond!=5)throw new InvalidOperationException("Training countdown at 4.5s");
            AdvanceStrategy(.26f);
            yield return null;yield return null;
            if(BattleElapsedTicks!=320||lastCountdownSecond!=4)
                throw new InvalidOperationException("Double speed countdown at 4s");
            Debug.Log("COAST_TRAINING_COUNTDOWN_PASS");
            strategyFast=false;
            Debug.Log("COAST_TRAINING_CLOCK_PASS");
            Win(2,3);
            yield return Capture("training-record-tie");
            Tap(SurvivalExitKey.center);
            yield return null;yield return null;
            Tap(TrainingKey.center);
            yield return null;yield return null;
            if(front!=Front.Training||trainingLevel!=3)
                throw new InvalidOperationException("Training lobby should select level three");
            yield return Capture("training-after-win");
            Tap(RoomActionKey.center);
            if(strategy.TrainingLevel!=3)throw new InvalidOperationException("Next training battle");
            for(int level=3;level>=1;level--)
            {
                strategy.Forfeit(1);
                AdvanceSurvival(0);
                if(!SurvivalOver||newRecord||resultBestLevel!=0||bestTrainingLevel!=2||CanAdvanceTraining||CanLowerTraining!=(level>1))
                    throw new InvalidOperationException("Incorrect defeat options at level "+level);
                if(level==3)yield return Capture("training-lower");
                else if(level==1)yield return Capture("training-min");
                else {yield return null;yield return null;}
                Tap(level>1?ChangeTrainingLevelKey.center:SurvivalResumeKey.center);
                int expected=Math.Max(1,level-1);
                if(SurvivalOver||CanChangeTrainingLevel||strategy.TrainingLevel!=expected||bestTrainingLevel!=2||
                    strategy.Owned(1)!=1||strategy.Units.Count!=0||strategy.Bases[0].Income!=(expected==1?10:8))
                    throw new InvalidOperationException("Defeat retry from level "+level);
            }
            Debug.Log("COAST_TRAINING_LOWER_PASS");
            Win(1,3,487);
            if(ClearTimeComparison(strategy.Won,BattleElapsedTicks,previousClearTicks)!="신기록!  4.20초 빠름")
                throw new InvalidOperationException("Training time difference on a lower level");
            Debug.Log("COAST_TRAINING_GAP_PASS");
            if(clearTicks[1]!=400||clearTicks[2]!=0)throw new InvalidOperationException("Training time isolation");
            yield return Capture("training-time-improved");
            Debug.Log("COAST_TRAINING_TIME_PASS");
            LeaveStrategy();
            bestTrainingLevel=0;
            OpenSurvivalLobby(true);
            if(bestTrainingLevel!=2||trainingLevel!=3)
                throw new InvalidOperationException("Lower wins and losses must preserve the saved best");
            yield return null;yield return null;
            Tap(TrainingLevelButton(10).center);
            yield return null;yield return null;
            Tap(RoomActionKey.center);
            strategy.Forfeit(1);
            AdvanceSurvival(0);
            LeaveStrategy();
            OpenSurvivalLobby(true);
            if(trainingLevel!=3||bestTrainingLevel!=2)throw new InvalidOperationException("Selecting ten is not a win");
            yield return null;yield return null;
            Tap(TrainingLevelButton(10).center);
            yield return null;yield return null;
            Tap(RoomActionKey.center);
            Win(10,10);
            yield return Capture("training-max");
            LeaveStrategy();
            bestTrainingLevel=0;
            Array.Clear(clearTicks,0,clearTicks.Length);
            OpenSurvivalLobby(true);
            if(bestTrainingLevel!=10||trainingLevel!=10)throw new InvalidOperationException("Training record cap");
            if(clearTicks[0]!=487||clearTicks[1]!=400||clearTicks[2]!=0||clearTicks[9]!=400)
                throw new InvalidOperationException("Training time list after reopening");
            yield return Capture("training-selection-records");
            Tap(TrainingLevelButton(1).center);
            if(trainingLevel!=1||bestTrainingLevel!=10||clearTicks[9]!=400)
                throw new InvalidOperationException("Training record selection");
            Debug.Log("COAST_TRAINING_SELECTION_PASS");
            Debug.Log("COAST_TRAINING_RECORD_PASS");
            Debug.Log("COAST_TRAINING_PROGRESSION_PASS");
        }

        // This replay runs only when launched with the dedicated batch test flag.
        IEnumerator CheckSurvivalPlayer()
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Survival player: "+step);
            }
            Debug.Log(SurvivalTests.Run());
            Debug.Log(SurvivalLanTests.Run());
            Time.captureFramerate=5;
            openedAt-=2;
            yield return Capture("survival-title");
            Tap(TrainingKey.center);
            Check(front==Front.Training&&lan==null,"training menu");
            yield return Capture("training-room");
            Check(trainingLevel==1,"default training level");
            for(int level=1;level<=10;level++)
            {
                Tap(TrainingLevelButton(level).center);
                Check(trainingLevel==level,"level button "+level);
                yield return null;yield return null;
            }
            yield return Capture("training-level-10");
            Tap(RoomActionKey.center);
            Check(strategy.TrainingLevel==10,"selected level applied");
            foreach(var depot in strategy.Bases)
            {
                depot.team=1;depot.tier=4;depot.gold=depot.Capacity;depot.HP=depot.MaxHP;
            }
            strategy.RefreshVision();
            PickGroup(true);
            yield return null;yield return null;
            Tap(GroupShopKey(0).center);
            yield return null;yield return null;
            Check(pickedBases.Count==16&&strategy.Bases.TrueForAll(site=>site.production.Count==1)&&
                BaseQueueRow(15).yMax<ui.H-86&&GroupJobKey(15,4).height>=18,"16 visible queues");
            yield return Capture("multibase-16");
            strategy.Forfeit(1);
            yield return null;yield return null;
            Tap(SurvivalResumeKey.center);
            Check(strategy.TrainingLevel==10&&!SurvivalOver&&strategy.Units.Count==0,"empty retry keeps difficulty");
            LeaveStrategy();
            yield return null;yield return null;
            Tap(TrainingKey.center);
            yield return null;yield return null;
            Tap(TrainingLevelButton(5).center);
            yield return null;yield return null;
            Tap(RoomActionKey.center);
            Check(strategy.TrainingLevel==5,"return to standard training");
            Debug.Log("COAST_TRAINING_LEVELS_PASS 1-10");
            Check(strategy.Survival&&strategy.PlayerCount==4&&strategy.IsBot(2)&&strategy.IsBot(3)&&
                strategy.IsBot(4)&&!strategy.IsBot(1)&&strategy.Tiles.Length==1232,"training setup");
            Check(strategy.Units.Count==0&&strategy.Bases.TrueForAll(b=>b.built==0),"training starts with bases only");
            Check(strategy.Owned(0)==12&&strategy.Owned(1)==1&&workshop.port&&workshop.gold==100,"one training port");
            Debug.Log("COAST_EMPTY_TRAINING_PASS");
            yield return Capture("training-start");
            StrategyRightClick(CampaignArea.center);
            StrategyRightClick(StrategyPauseKey.center);
            Check(!strategyPaused&&!ordersOnly,"training right click keeps running");
            Check(workshop.rallyPoint!=null,"training rally set");
            StrategyRightClick(StrategyTag(workshop).center);
            Check(workshop.rallyPoint==null,"training rally cleared");
            Tap(StrategyShopKey(0).center);
            strategy.FinishTestProduction();
            Check(squad?.team==1&&squad.kind==Kind.Infantry,"training purchase");
            var objective=strategy.Bases[8];
            var point=view.OnScreen(ui,objective.tile.center);
            Check(OnBoard(point),"neutral in starting view "+point);
            StrategyRightClick(MapDot(RadarArea,objective.tile,strategy));
            Check(squad.goal==objective.tile,"minimap order on neutral");
            Tap(StrategyRunKey.center);
            AdvanceStrategy(.25f);
            Check(strategy.Ticks==0&&ordersOnly,"offline pause");
            Tap(StrategyRunKey.center);
            for(int i=0;i<150;i++)
            {
                AdvanceStrategy(.2f);
                if(i%12==0)yield return null;
            }
            Check(objective.team==1&&strategy.Owned(2)>1&&strategy.Owned(3)>1&&strategy.Owned(4)>1,"human and bots expand");
            Debug.Log("COAST_RADAR_ORDER_PASS training");
            OverviewMap();
            yield return Capture("training-overview");
            Tap(RadarArea.center);
            Check(view.CampaignZoom>1,"radar navigation");
            yield return CheckRadarDrag("training");
            Tap(StrategyPauseKey.center);
            yield return Capture("training-standings");
            Tap(SurvivalResumeKey.center);
            Check(!strategyPaused,"return to training");
            for(int i=0;i<2000&&!SurvivalOver;i++)AdvanceStrategy(.25f);
            Check(SurvivalOver&&strategy.Eliminated(1),"training end");
            yield return Capture("training-result");
            Tap(SurvivalExitKey.center);
            Check(strategy==null&&front==Front.Title,"return to title");
            yield return null;yield return null;
            Tap(SurvivalKey.center);
            yield return null;yield return null;
            Tap(LanTabKey.center);
            yield return Capture("survival-connect");
            Check(front==Front.Survival&&ValidAddress("127.0.0.1")&&!ValidAddress("300.0.0.1"),"survival lobby");
            // Use exactly the production lobby and command path with the game as
            // the second seat, plus three independent peers on a private port.
            using var host=SurvivalLan.Host(0);
            serverIp="127.0.0.1";
            restoreBackground=Application.runInBackground;
            AttachRoom(SurvivalLan.Join(serverIp,host.BoundPort));
            for(int i=0;i<120&&lan!=null&&!lan.Connected;i++){host.Pump();PumpSurvival();yield return null;}
            Check(lan!=null&&lan.Team==2,"join as player 2");
            using var p3=SurvivalLan.Join(serverIp,host.BoundPort);
            using var p4=SurvivalLan.Join(serverIp,host.BoundPort);
            IEnumerator Wait(Func<bool> ready)
            {
                for(int i=0;i<140;i++)
                {
                    host.Pump();p3.Pump();p4.Pump();PumpSurvival();
                    if(ready())yield break;
                    yield return null;
                }
                throw new InvalidOperationException("Survival network timeout "+lan?.Error);
            }
            yield return Wait(()=>lan.Count==4&&p3.Connected&&p4.Connected);
            p3.SetReady(true);p4.SetReady(true);
            yield return null;yield return null;
            Tap(RoomActionKey.center);
            yield return Wait(()=>host.CanStart&&lan.Ready);
            yield return Capture("survival-ready");
            host.Start();
            yield return Wait(()=>strategy!=null);
            Check(LocalSide==2&&workshop.team==2&&strategy.Units.Count==0&&host.Match.Units.Count==0,"empty client and host");
            Check(strategy.Owned(0)==12&&strategy.Owned(2)==1&&workshop.port&&workshop.gold==100,"one multiplayer port");
            Debug.Log("COAST_EMPTY_SURVIVAL_PASS");
            yield return Capture("survival-player-two");
            StrategyRightClick(CampaignArea.center);
            Check(!strategyPaused&&!ordersOnly,"survival right click keeps playing");
            Debug.Log("COAST_RIGHT_CLICK_PASS survival");
            yield return Wait(()=>workshop.rallyPoint!=null);
            var hq=strategy.Bases[3];
            var goal=hq.tile;
            StrategyRightClick(MapDot(RadarArea,goal,strategy));
            yield return Wait(()=>workshop.rallyPoint==goal);
            int initial=workshop.gold;
            Tap(StrategyShopKey(0).center);
            yield return Wait(()=>workshop.production.Count==1);
            for(int j=0;j<Battle.Hz;j++)host.Match.Tick();
            yield return Wait(()=>workshop.production[0].elapsed==Battle.Hz);
            Check(strategy.Units.Count==0&&workshop.gold==5,"LAN production in progress");
            yield return Capture("production-lan");
            Tap(ProductionSlot(0).center);
            yield return Wait(()=>workshop.production.Count==0&&workshop.gold==105);
            Check(host.Match.Bases[2].gold==105&&strategy.Population(2).used==0,"LAN refund");
            Debug.Log("COAST_PRODUCTION_QUEUE_LAN_PASS");
            initial=workshop.gold;
            Tap(StrategyShopKey(0).center);
            yield return Wait(()=>workshop.production.Count==1);
            host.Match.FinishTestProduction(host.Match.Bases[2]);
            yield return Wait(()=>strategy.Units.Exists(u=>u.team==2&&u.kind==Kind.Infantry&&u.goal==goal));
            Check(ShowProduction&&workshop.gold==initial-100&&workshop.HP==200&&host.Match.Bases[0].gold==105,"client purchase");
            StrategyRightClick(MapDot(RadarArea,workshop.tile,strategy));
            yield return Wait(()=>workshop.rallyPoint==null);
            PickUnit(strategy.Units.Find(u=>u.team==2&&u.kind==Kind.Infantry));
            Check(squad.goal==goal,"LAN rally retained after reset");
            Debug.Log("COAST_RALLY_POINT_LAN_PASS");
            int infantryId=squad.id;
            StrategyRightClick(MapDot(RadarArea,goal,strategy));
            yield return Wait(()=>squad.goal==goal);
            Check(host.Match.Units.Exists(u=>u.id==infantryId&&u.goal?.id==goal.id),"host received minimap move");
            // Claim the neutral headquarters before using it for additional recruitment.
            for(int tick=0;tick<90*Battle.Hz;tick++)host.Match.Tick();
            yield return Wait(()=>strategy.Ticks==host.Match.Ticks&&hq.team==2);
            Check(strategy.Owned(2)==2&&hq.gold>=280,"captured base produces income");
            var harbor=strategy.Bases[2];
            int portFunds=harbor.gold,hqFunds=hq.gold;
            Tap(BasesKey.center);
            yield return null;yield return null;
            Tap(GroupShopKey(0).center);
            yield return Wait(()=>harbor.production.Count==1&&hq.production.Count==1);
            Check(harbor.gold==portFunds-100&&hq.gold==hqFunds-100,"LAN multi-base charge");
            Tap(GroupModeKey(false).center);
            Tap(GroupShopKey(0).center);
            Tap(GroupShopKey(0).center);
            yield return Wait(()=>harbor.production.Count==2&&hq.production.Count==2);
            Check(host.Match.Bases[2].production.Count==2&&host.Match.Bases[3].production.Count==2,"server balances bursts");
            yield return Capture("multibase-lan");
            for(int j=1;j>=0;j--)
            {
                Tap(GroupJobKey(0,j).center);
                Tap(GroupJobKey(1,j).center);
                yield return Wait(()=>harbor.production.Count==j&&hq.production.Count==j);
            }
            Check(harbor.gold==portFunds&&hq.gold==hqFunds,"LAN group refunds");
            Debug.Log("COAST_MULTIBASE_LAN_PASS");
            var batchButton=GroupShopKey(0).center;
            Press(batchButton,BoxMode.Add);
            Release(batchButton);
            yield return Wait(()=>harbor.production.Count==3&&hq.production.Count==2);
            Check(!produceAll&&harbor.gold==portFunds-300&&hq.gold==hqFunds-200&&
                host.Match.Bases[2].production.Count==3&&host.Match.Bases[3].production.Count==2,"LAN five in auto mode");
            yield return Capture("shift-five-lan");
            for(int j=2;j>=0;j--)
            {
                Tap(GroupJobKey(0,j).center);
                if(j<2)Tap(GroupJobKey(1,j).center);
                yield return Wait(()=>harbor.production.Count==j&&hq.production.Count==j);
            }
            Check(harbor.gold==portFunds&&hq.gold==hqFunds,"LAN five refunds");
            Debug.Log("COAST_SHIFT_FIVE_LAN_PASS");
            Press(batchButton,selectKind:true);
            Release(batchButton);
            int portMax=portFunds/100,hqMax=hqFunds/100;
            yield return Wait(()=>harbor.production.Count==portMax&&hq.production.Count==hqMax);
            Check(portMax+hqMax>5&&harbor.gold==portFunds%100&&hq.gold==hqFunds%100&&
                host.Match.Bases[2].production.Count==portMax&&host.Match.Bases[3].production.Count==hqMax,
                "LAN maximum in auto mode");
            yield return Capture("ctrl-max-lan");
            for(int j=System.Math.Max(portMax,hqMax)-1;j>=0;j--)
            {
                if(j<portMax)Tap(GroupJobKey(0,j).center);
                if(j<hqMax)Tap(GroupJobKey(1,j).center);
                yield return Wait(()=>harbor.production.Count==System.Math.Min(portMax,j)&&
                    hq.production.Count==System.Math.Min(hqMax,j));
            }
            Check(harbor.gold==portFunds&&hq.gold==hqFunds,"LAN maximum refunds");
            Debug.Log("COAST_CTRL_MAX_LAN_PASS");
            yield return null;yield return null;
            Press(batchButton,selectKind:true);Release(batchButton);
            yield return Wait(()=>harbor.production.Count==portMax&&hq.production.Count==hqMax);
            // Let LateUpdate bind the clickable slots to the new reservation IDs.
            yield return null;yield return null;
            int last=harbor.production[portMax-1].id;
            int untouched=hq.production[0].id;
            Press(GroupJobKey(0,portMax-1).center);
            Release(GroupJobKey(0,0).center);
            yield return Wait(()=>harbor.production[0].id==last);
            Check(host.Match.Bases[2].production[0].id==last&&hq.production[0].id==untouched,"LAN drag across own row");
            Debug.Log("COAST_QUEUE_DRAG_LAN_PASS");
            for(int i=0;i<Battle.Hz;i++)host.Match.TickProduction(host.Match.Bases[2]);
            // This order triggers the snapshot carrying both new ownership and progress.
            yield return null;yield return null;
            Press(GroupJobKey(0,0).center);Release(GroupJobKey(1,0).center);
            yield return Wait(()=>hq.production[0].id==last);
            Check(harbor.production.Count==portMax-1&&hq.production.Count==hqMax+1&&hq.production[1].id==untouched&&
                hq.production[0].elapsed==Battle.Hz&&hq.production[0].payer==harbor&&
                host.Match.Bases[3].production[0].elapsed==Battle.Hz,"LAN queue transfer with work");
            yield return Capture("transfer-lan");
            Debug.Log("COAST_TRANSFER_LAN_PASS");
            yield return null;yield return null;
            var cancelKey=GroupJobKey(0,1).center;
            Check(ui.At(cancelKey)!=null,"LAN reservation card ready");
            int removed=harbor.production[1].id;
            Press(cancelKey,BoxMode.Add);Release(cancelKey);
            yield return Wait(()=>harbor.production.Count+hq.production.Count==portMax+hqMax-5);
            Check(!harbor.production.Exists(job=>job.id==removed)&&harbor.gold+hq.gold==
                portFunds+hqFunds-100*(portMax+hqMax-5),"LAN Shift cancels five including clicked job");
            yield return Capture("cancel-lan");
            cancelKey=GroupJobKey(1,0).center;
            Press(cancelKey,selectKind:true);Release(cancelKey);
            yield return Wait(()=>harbor.production.Count+hq.production.Count==0);
            Check(harbor.gold==portFunds&&hq.gold==hqFunds&&host.Match.Bases[2].gold==portFunds&&
                host.Match.Bases[3].gold==hqFunds,"LAN Ctrl refunds both depots");
            Debug.Log("COAST_CANCEL_BATCH_LAN_PASS");
            goal=strategy.Bases[10].tile;
            SelectBase(hq);
            yield return null;yield return null;
            Tap(StrategyShopKey(1).center);
            yield return Wait(()=>workshop.production.Count>0);
            host.Match.FinishTestProduction(host.Match.Tiles[workshop.tile.id].site);
            yield return Wait(()=>squad?.kind==Kind.Tank);
            var leader=squad;
            SelectBase(hq);
            yield return null;yield return null;
            StrategyRightClick(MapDot(RadarArea,leader.Location,strategy));
            yield return Wait(()=>hq.rallyLeader==leader);
            Tap(StrategyShopKey(0).center);
            yield return Wait(()=>workshop.production.Count>0);
            host.Match.FinishTestProduction(host.Match.Tiles[workshop.tile.id].site);
            yield return Wait(()=>strategy.Units.Count==3);
            Check(ShowProduction&&strategy.Units.Exists(u=>u.Escorting&&u.focus==leader)&&
                host.Match.Units.Exists(u=>u.Escorting&&u.focus?.id==leader.id),"LAN automatic escort");
            Debug.Log("COAST_RALLY_LEADER_LAN_PASS");
            yield return CheckRadarDrag("survival");
            yield return null;yield return null;
            var cameraBefore=Camera.main.transform.position;
            var rally=Array.Find(strategy.Tiles,t=>t.Distance(goal)==1&&!t.sea&&t.site==null);
            Tap(ArmyKey.center);
            Check(pickedUnits.Count>1,"multiplayer group selection");
            var reinforcements=pickedUnits.ToArray();
            PickUnit(reinforcements[0]);
            AssignControlGroup(9);
            PickGroup(false);
            AssignControlGroup(9,append:true);
            ClearCommand();
            RecallControlGroup(9);
            Check(pickedUnits.Count==3&&pickedUnits.TrueForAll(u=>u.team==2),"client group recall");
            StrategyRightClick(MapDot(RadarArea,rally,strategy));
            bool Filled(StrategyMatch board)=>board.Units.FindAll(u=>u.team==2&&u.Ground&&u.goal?.id==rally.id).Count==StrategyMatch.TileCapacity;
            yield return Wait(()=>Filled(strategy));
            yield return Capture("survival-minimap-order");
            Check(Filled(host.Match)&&Camera.main.transform.position==cameraBefore,"host rally and local camera");
            ClearCommand();
            RecallControlGroup(9);
            Check(pickedUnits.Count==3&&pickedUnits.TrueForAll(u=>u.goal==rally),"group survives network snapshot");
            Debug.Log("COAST_CONTROL_GROUPS_LAN_PASS");
            Debug.Log("COAST_RADAR_ORDER_PASS survival");

            // Reveal a third player's tank to player two on the next authoritative snapshot.
            host.Match.Units.Find(u=>u.id==infantryId).tile=host.Match.Bases[2].tile;
            var enemy=host.Match.Produce(host.Match.Bases[4],Kind.Tank,3);
            var raider=host.Match.Produce(host.Match.Bases[4],Kind.Infantry,3);
            var ownerTank=host.Match.Units.Find(u=>u.team==2&&u.kind==Kind.Tank);
            ownerTank.tile=host.Match.Tile(34,19);
            enemy.tile=host.Match.Tile(33,19);
            host.Match.RefreshVision();
            var tank=strategy.Units.Find(u=>u.team==2&&u.kind==Kind.Tank);
            PickUnit(tank);
            var site=strategy.Bases[4];
            StrategyRightClick(MapDot(RadarArea,site.tile,strategy)+Vector2.right*3.5f);
            yield return Wait(()=>tank.goal==site.tile&&strategy.Units.Exists(u=>u.id==enemy.id));
            Check(ownerTank.goal?.id==site.tile.id&&radarAttack,"host receives base target");
            var contact=strategy.Units.Find(u=>u.id==enemy.id);
            Check(strategy.Spotted(contact),"network target visible");
            StrategyRightClick(MapDot(RadarArea,contact.Location,strategy));
            yield return Wait(()=>tank.focus==contact);
            Check(ownerTank.focus==enemy&&radarAttack&&Camera.main.transform.position==cameraBefore,"host receives unit target");
            yield return Capture("survival-minimap-attack");
            Debug.Log("COAST_RADAR_ATTACK_PASS survival");
            var port=strategy.Bases[2];
            SelectBase(port);
            yield return null;yield return null;
            StrategyRightClick(MapDot(RadarArea,site.tile,strategy));
            yield return Wait(()=>port.attackRally&&port.rallyPoint==site.tile);
            Tap(StrategyShopKey(1).center);
            yield return Wait(()=>workshop.production.Count>0);
            host.Match.FinishTestProduction(host.Match.Tiles[workshop.tile.id].site);
            yield return Wait(()=>strategy.Units.Exists(u=>u.team==2&&u!=tank&&u.kind==Kind.Tank&&u.goal==site.tile));
            StrategyRightClick(MapDot(RadarArea,contact.Location,strategy));
            yield return Wait(()=>port.attackRally&&port.rallyUnit==contact);
            Tap(StrategyShopKey(0).center);
            yield return Wait(()=>workshop.production.Count>0);
            host.Match.FinishTestProduction(host.Match.Tiles[workshop.tile.id].site);
            yield return Wait(()=>strategy.Units.Exists(u=>u.team==2&&u.kind==Kind.Infantry&&u.focus==contact));
            Check(ShowProduction&&host.Match.Units.Exists(u=>u.team==2&&u.kind==Kind.Infantry&&u.focus==enemy),
                "remote attack rally on production");
            var stop=Array.Find(strategy.Tiles,t=>t.site==null&&!t.sea&&t.Distance(port.tile)==3&&
                !strategy.Units.Exists(u=>u.Location==t));
            ArmAttackMove();
            Tap(MapDot(RadarArea,stop,strategy));
            yield return Wait(()=>port.rallyAttackMove&&port.rallyPoint==stop);
            StrategyRightClick(MapDot(RadarArea,contact.Location,strategy),append:true);
            yield return Wait(()=>port.RallyCount==2&&port.rallyUnit==contact);
            Check(port.rallyWaypoints[0]==(stop,true,false,false),"client route order");
            Tap(StrategyShopKey(0).center);
            yield return Wait(()=>workshop.production.Count>0);
            host.Match.FinishTestProduction(host.Match.Tiles[workshop.tile.id].site);
            yield return Wait(()=>strategy.Units.Exists(u=>u.team==2&&u.AttackMoving&&u.goal==stop&&u.QueuedCount==1&&u.pending.Peek().focus==contact));
            Check(host.Match.Units.Exists(u=>u.team==2&&u.AttackMoving&&u.goal?.id==stop.id&&u.QueuedCount==1&&u.pending.Peek().focus==enemy),
                "authoritative route and delayed attack");
            Debug.Log("COAST_PRODUCTION_ATTACK_MOVE_LAN_PASS");
            Debug.Log("COAST_RALLY_ROUTE_LAN_PASS");
            PickUnit(tank);
            Debug.Log("COAST_ATTACK_RALLY_LAN_PASS");

            Check(Array.TrueForAll(radarAlerts,a=>a.until==0),"no warnings for purchases and orders");
            raider.tile=host.Match.Tile(36,19);
            host.Match.RefreshVision();
            var home=host.Match.Bases[3];
            int beforeAttack=host.Match.Ticks;
            Time.captureFramerate=30;
            host.Match.Tick();
            host.Match.Tick();
            yield return Wait(()=>strategy.Ticks==beforeAttack+2);
            Check(enemy.lastVictim==ownerTank&&raider.lastBase==home,"attack on player two");
            Check(radarAlerts[tank.Location.id].until>Time.unscaledTime&&radarAlerts[home.tile.id].until>Time.unscaledTime,
                "player two unit and base alerts");
            Check(radarAlerts[enemy.Location.id].until==0,"enemy damage ignored");
            yield return Capture("survival-minimap-alert");
            Time.captureFramerate=5;
            Debug.Log("COAST_RADAR_ALERT_PASS survival");
            Tap(StrategyPauseKey.center);
            for(int i=2;i<40;i++)host.Match.Tick();
            yield return Wait(()=>strategy.Ticks==beforeAttack+40);
            Check(strategyPaused&&!ordersOnly,"online clock runs through menu");
            yield return Capture("survival-score");
            Tap(SurvivalResumeKey.center);
            host.Match.Bases[2].gold=400;
            // Publish the test funds on the host's two-tick snapshot interval.
            host.Match.Tick();host.Match.Tick();
            yield return Wait(()=>strategy.Ticks==host.Match.Ticks&&port.gold>=100);
            SelectBase(port);
            yield return null;yield return null;
            var secondStop=Array.Find(strategy.Tiles,t=>t.site==null&&!t.sea&&t.Distance(port.tile)==4&&
                t.Distance(stop)<=2&&!strategy.Units.Exists(u=>u.Location==t));
            ArmPatrol();
            Tap(MapDot(RadarArea,stop,strategy));
            var patrolDot=MapDot(RadarArea,secondStop,strategy);
            StrategyPress(patrolDot,BoxMode.Add);
            StrategyRelease(patrolDot);
            yield return Wait(()=>port.rallyPatrol&&port.RallyCount==2&&port.rallyPoint==secondStop);
            Check(port.rallyWaypoints[0]==(stop,false,true,false),"remote production patrol stops");
            Tap(StrategyShopKey(0).center);
            yield return Wait(()=>workshop.production.Count>0);
            host.Match.FinishTestProduction(host.Match.Tiles[workshop.tile.id].site);
            bool OnPatrol(StrategyUnit u)=>u.team==2&&u.Patrolling&&u.patrolRoute.Count==3&&
                u.patrolRoute[1].id==stop.id&&u.patrolRoute[2].id==secondStop.id;
            yield return Wait(()=>strategy.Units.Exists(OnPatrol));
            Check(host.Match.Units.Exists(OnPatrol),"authoritative production patrol");
            Debug.Log("COAST_PRODUCTION_PATROL_LAN_PASS");
            ArmHoldRally();
            Tap(patrolDot);
            yield return Wait(()=>port.rallyHold&&port.RallyCount==1&&port.rallyPoint==secondStop);
            Tap(StrategyShopKey(0).center);
            yield return Wait(()=>workshop.production.Count>0);
            host.Match.FinishTestProduction(host.Match.Tiles[workshop.tile.id].site);
            yield return Wait(()=>strategy.Units.Exists(u=>u.team==2&&u.HoldOnArrival&&u.goal==secondStop));
            var sentry=strategy.Units.Find(u=>u.team==2&&u.HoldOnArrival);
            var actualSentry=host.Match.Units.Find(u=>u.id==sentry.id);
            Check(actualSentry.HoldOnArrival&&!actualSentry.HoldingPosition&&actualSentry.goal.id==secondStop.id,
                "server moves to hold point");
            for(int i=0;i<60*Battle.Hz&&!actualSentry.HoldingPosition;i++)host.Match.Tick();
            if((host.Match.Ticks&1)!=0)host.Match.Tick();
            yield return Wait(()=>sentry.HoldingPosition&&!sentry.HoldOnArrival&&sentry.tile==secondStop);
            Check(actualSentry.HoldingPosition&&actualSentry.next==null&&actualSentry.goal==null&&
                host.Match.Units.Exists(OnPatrol),"independent hold and patrol");
            Debug.Log("COAST_PRODUCTION_HOLD_LAN_PASS");
            SelectBase(port);
            yield return null;yield return null;
            SetProductionRally(stop,null,false,patrol:true);
            SetProductionRally(secondStop,null,true,patrol:true);
            yield return Wait(()=>port.rallyPatrol&&port.RallyCount==2);
            int beforeClear=port.gold;
            ClearProductionRally();
            yield return Wait(()=>port.RallyCount==0&&host.Match.Bases[2].RallyCount==0);
            Check(ShowProduction&&port.gold==beforeClear&&!port.rallyPatrol&&sentry.HoldingPosition&&
                host.Match.Units.Exists(OnPatrol),"clear client rally, preserve issued orders");
            var spawn=host.Match.Deployment(host.Match.Bases[2],Kind.Infantry);
            Tap(StrategyShopKey(0).center);
            yield return Wait(()=>workshop.production.Count>0);
            host.Match.FinishTestProduction(host.Match.Tiles[workshop.tile.id].site);
            yield return Wait(()=>squad?.team==2&&squad.kind==Kind.Infantry&&squad.id>sentry.id);
            var waiting=host.Match.Units.Find(u=>u.id==squad.id);
            Check(waiting.tile==spawn&&waiting.goal==null&&waiting.QueuedCount==0&&!waiting.Patrolling&&
                squad.goal==null&&!squad.Patrolling&&squad.QueuedCount==0,"new remote recruit waits at base");
            Debug.Log("COAST_RALLY_CLEAR_LAN_PASS");
            lan.Move(pickedUnits,stop,null,false);
            lan.Move(pickedUnits,secondStop,null,false,attackMove:true,append:true);
            lan.Patrol(pickedUnits,port.tile,true);
            yield return Wait(()=>squad.QueuedCount==2&&squad.goal==stop);
            UndoSquadOrder();
            yield return Wait(()=>squad.QueuedCount==1&&squad.pending.Peek().attackMove);
            Check(waiting.QueuedCount==1&&waiting.goal.id==stop.id,"host keeps first queued order");
            UndoSquadOrder();
            yield return Wait(()=>squad.QueuedCount==0&&squad.goal==stop);
            Check(waiting.goal.id==stop.id&&waiting.QueuedCount==0&&sentry.HoldingPosition,"LAN preserves current order");
            Debug.Log("COAST_UNIT_UNDO_LAN_PASS");
            lan.Move(pickedUnits,secondStop,null,false,attackMove:true,append:true);
            lan.Patrol(pickedUnits,port.tile,true);
            yield return Wait(()=>squad.QueuedCount==2);
            UndoSquadOrder(clearAll:true);
            yield return Wait(()=>squad.QueuedCount==0&&squad.goal==stop);
            Check(waiting.QueuedCount==0&&waiting.goal.id==stop.id&&sentry.HoldingPosition,"host clears only future orders");
            Debug.Log("COAST_UNIT_QUEUE_CLEAR_LAN_PASS");
            lan.Move(pickedUnits,secondStop,null,false,attackMove:true,append:true);
            lan.Patrol(pickedUnits,port.tile,true);
            yield return Wait(()=>squad.QueuedCount==2);
            CancelWaypoint(secondStop);
            yield return Wait(()=>squad.QueuedCount==1&&squad.pending.Peek().patrol);
            Check(waiting.QueuedCount==1&&waiting.goal.id==stop.id,"cancel waypoint on remote unit");
            CancelWaypoint(port.tile);
            yield return Wait(()=>squad.QueuedCount==0);
            SelectBase(port);
            yield return null;yield return null;
            SetProductionRally(stop,null,false,hold:true);
            SetProductionRally(secondStop,null,true,attackMove:true);
            SetProductionRally(sentry.Location,sentry,true);
            yield return Wait(()=>port.RallyCount==3&&port.rallyLeader==sentry);
            UndoProductionRally();
            yield return Wait(()=>port.RallyCount==2&&port.rallyAttackMove&&port.rallyPoint==secondStop);
            UndoProductionRally();
            yield return Wait(()=>port.RallyCount==1&&port.rallyHold&&port.rallyPoint==stop);
            Check(host.Match.Bases[2].rallyHold&&actualSentry.HoldingPosition&&host.Match.Units.Exists(OnPatrol),
                "remote cancellation preserves units and restores hold");
            UndoProductionRally();
            yield return Wait(()=>port.RallyCount==0&&host.Match.Bases[2].RallyCount==0);
            Debug.Log("COAST_RALLY_UNDO_LAN_PASS");
            SetProductionRally(stop,null,false,hold:true);
            SetProductionRally(secondStop,null,true,attackMove:true);
            SetProductionRally(sentry.Location,sentry,true);
            yield return Wait(()=>port.RallyCount==3&&port.rallyLeader==sentry);
            KeepFirstRally();
            yield return Wait(()=>port.RallyCount==1&&port.rallyHold&&port.rallyPoint==stop);
            Check(host.Match.Bases[2].RallyCount==1&&host.Match.Bases[2].rallyHold&&
                waiting.goal.id==stop.id&&actualSentry.HoldingPosition,"remote keep first leaves deployed units alone");
            Debug.Log("COAST_RALLY_KEEP_LAN_PASS");
            SetProductionRally(port.tile,null,true,attackMove:true);
            SetProductionRally(sentry.Location,sentry,true);
            yield return Wait(()=>port.RallyCount==3&&port.rallyLeader==sentry);
            CancelWaypoint(port.tile);
            yield return Wait(()=>port.RallyCount==2&&port.rallyLeader==sentry);
            CancelWaypoint(sentry.Location);
            yield return Wait(()=>port.RallyCount==1&&port.rallyPoint==stop&&port.rallyHold);
            Check(host.Match.Bases[2].rallyHold&&actualSentry.HoldingPosition,"remove escort, restore hold");
            Debug.Log("COAST_WAYPOINT_LAN_PASS");
            host.Dispose();
            yield return Wait(()=>sessionFailure!=null);
            AdvanceSurvival(.1f);
            yield return Capture("survival-disconnect");
            Tap(SurvivalExitKey.center);
            Check(front==Front.Title&&lan==null&&strategy==null,"clean exit");
            yield return null;yield return null;
            Tap(SurvivalKey.center);
            yield return null;yield return null;
            Tap(LanTabKey.center);
            yield return null;yield return null;
            Tap(RoomHostKey.center);
            Check(lan!=null&&lan.IsHost&&!lan.CanStart,"host lobby");
            using var a=SurvivalLan.Join("127.0.0.1",lan.BoundPort);
            using var b=SurvivalLan.Join("127.0.0.1",lan.BoundPort);
            IEnumerator HostWait(Func<bool> done)
            {
                for(int i=0;i<140;i++)
                {
                    a.Pump();b.Pump();PumpSurvival();
                    if(done())yield break;
                    yield return null;
                }
                throw new InvalidOperationException("Survival host timeout");
            }
            yield return HostWait(()=>a.Count==3&&b.Count==3);
            a.SetReady(true);b.SetReady(true);
            yield return HostWait(()=>lan.CanStart);
            yield return Capture("survival-host");
            Tap(RoomActionKey.center);
            yield return HostWait(()=>strategy!=null&&a.Match!=null&&b.Match!=null);
            Check(LocalSide==1&&strategy.Owned(0)==13&&strategy.Owned(1)==1&&strategy.PlayerCount==3&&strategy.Units.Count==0,"three-player start");
            strategy.Forfeit(1);
            AdvanceSurvival(.3f);
            yield return HostWait(()=>a.Match.Eliminated(1)&&b.Match.Ticks>0);
            Check(SurvivalOver&&!strategy.Finished&&strategy.Ticks>0,"eliminated host continues");
            Check(!CanChangeTrainingLevel,"No difficulty changes on multiplayer defeat");
            yield return Capture("survival-host-result");
            Tap(SurvivalExitKey.center);
            Check(confirmExit,"host exit warning");
            yield return null;yield return null;
            Tap(new Vector2(ui.W*.5f+148,ui.H*.5f+85));
            Check(lan==null&&strategy==null&&front==Front.Title,"host exits");
        }
    }
}
