using System;
using System.Collections.Generic;

namespace Coast
{
    /// <summary>Campaign integration scenarios. No production save is opened by Run().</summary>
    public static class CoastTests
    {
        static void Require(bool condition, string text)
        {
            if (!condition) throw new InvalidOperationException(text);
        }

        // A reproducible playthrough. Uses only purchases, unlocks, gifts and player
        // actions available at the start of each stage. Call once per new briefing.
        public static void Refit(Campaign c)
        {
            void Check(bool ok) => Require(ok, $"{c.Stage:00} 정비 실패 · {c.Error}");
            int Buy(Kind kind, int x = 0, int y = 0)
            {
                Check(c.Buy(kind, x, y));
                return c.LastId;
            }
            void Place(Kind kind, int x, int y)
            {
                var unit = c.Units.Find(t => t.kind == kind && t.reserve);
                Require(unit != null, $"예비대 누락 · {kind}");
                Check(c.Move(unit.id, x, y));
            }
            void Upgrade(int x,int y,bool air=false)
            {
                var unit=c.At(x,y,air);
                int Material(int level)
                {
                    if(level==1)return Buy(unit.kind);
                    int target=Material(level-1);
                    Check(c.Merge(Material(level-1),target));
                    return target;
                }
                Check(c.Merge(Material(unit.level),unit.id));
            }
            switch (c.Stage)
            {
                case 1: Buy(Kind.Infantry, 3, 3); break;
                case 2: Buy(Kind.Tank, 4, 1); break;
                case 3:
                    int tank = Buy(Kind.Tank, 4, 2);
                    Place(Kind.Artillery, 1, 4);
                    Check(c.Merge(c.At(4, 1).id, tank));
                    break;
                case 4:
                    Place(Kind.AA, 4, 3);
                    Check(c.SetHold(c.At(4, 2).id, true));
                    break;
                case 5:
                    Buy(Kind.Fighter, 4, 1);
                    Check(c.SetHold(c.At(4, 2).id, false));
                    break;
                case 6:
                    Place(Kind.Frigate, 3, 0);
                    Check(c.Move(c.At(1,4).id,6,3));
                    Check(c.Merge(Buy(Kind.AA), c.At(4, 3).id));
                    break;
                case 7:
                    Buy(Kind.Heli, 4, 3);
                    Buy(Kind.Frigate, 4, 0);
                    break;
                case 8:
                    Check(c.Move(c.At(6,3).id,1,4));
                    int extra = Buy(Kind.Tank);
                    Check(c.Merge(Buy(Kind.Tank), extra));
                    Check(c.Merge(extra, c.At(4, 2).id));
                    Check(c.Merge(Buy(Kind.Fighter), c.At(4, 1, true).id));
                    break;
                case 9:
                    Check(c.Move(c.At(4,3).id,7,3));
                    Check(c.Merge(Buy(Kind.Heli), c.At(4, 3, true).id));
                    break;
                case 10:
                    Check(c.SetHold(c.At(3,3).id,true));
                    Check(c.SetHold(c.At(3,2).id,true));
                    Check(c.Move(c.At(7,3).id,4,3));
                    Check(c.Move(c.At(1,4).id,7,2));
                    Check(c.Merge(Buy(Kind.Artillery), c.At(7,2).id));
                    Check(c.Merge(Buy(Kind.Frigate), c.At(4, 0).id));
                    break;
                case 11:
                    Check(c.SetHold(c.At(3,3).id,false));
                    Check(c.SetHold(c.At(3,2).id,false));
                    Check(c.Move(c.At(7,2).id,2,4));
                    Place(Kind.Rocket,2,2);
                    Upgrade(2,2);
                    Upgrade(3,0);
                    break;
                case 12: Upgrade(4,3); break;
                case 14:
                    Upgrade(2,2);
                    Check(c.Move(c.At(2,2).id,4,1));
                    break;
                case 15:
                    Check(c.SetHold(c.At(3,2).id,true));
                    Upgrade(4,3,true);
                    Check(c.SetHold(c.At(4,3,true).id,true));
                    break;
                case 16:
                    Check(c.SetHold(c.At(3,2).id,false));
                    Check(c.SetHold(c.At(4,3,true).id,false));
                    Check(c.SetHold(c.At(2,4).id,false));
                    Check(c.Move(c.At(4,1).id,2,2));
                    Check(c.Merge(c.At(3,3).id,c.At(3,2).id));
                    Place(Kind.Hybrid,3,3);
                    Upgrade(3,3);
                    break;
                case 17:
                    Check(c.SetHold(c.At(2,4).id,true));
                    Upgrade(4,1,true);
                    break;
                case 18: Check(c.Move(c.At(2,2).id,6,2)); break;
                case 19: Upgrade(2,4); break;
                case 20:
                    Upgrade(3,3);
                    // Cover the rear with flak and split the two batteries.
                    Check(c.Move(c.At(3,2).id,1,3));
                    Check(c.Move(c.At(3,3).id,1,2));
                    Check(c.Move(c.At(6,2).id,4,4));
                    Check(c.Move(c.At(4,2).id,2,3));
                    Check(c.Move(c.At(4,3).id,2,2));
                    Check(c.Move(c.At(4,1,true).id,3,4));
                    Check(c.Move(c.At(4,3,true).id,1,3));
                    break;
                case 21:
                    Place(Kind.Destroyer,4,2);
                    Upgrade(4,2);
                    break;
                case 22: Check(c.Merge(c.At(3,0).id,c.At(4,0).id)); break;
                case 23: Upgrade(4,2); break;
                case 24: Upgrade(2,3); break;
                case 25:
                    Check(c.SetHold(c.At(1,3).id,true));
                    // Keep the frigate near the rear batteries to spot the last pair of boats.
                    Check(c.SetHold(c.At(4,0).id,true));
                    Check(c.Move(c.At(4,2).id,8,1));
                    Check(c.Move(c.At(1,2).id,7,2));
                    break;
                case 26:
                    Check(c.SetHold(c.At(1,3).id,false));
                    Check(c.Move(c.At(7,2).id,1,2));
                    Check(c.Move(c.At(8,1).id,4,2));
                    Check(c.SetHold(c.At(4,0).id,false));
                    Place(Kind.Escort,2,0);
                    Upgrade(2,0);
                    break;
                case 27:
                    Upgrade(2,0);
                    Check(c.SetHold(c.At(4,0).id,true));
                    break;
                case 28: Check(c.SetHold(c.At(4,0).id,false)); break;
                case 29:
                    Upgrade(4,0);
                    Check(c.SetHold(c.At(1,2).id,false));
                    Check(c.Move(c.At(2,3).id,3,1));
                    Check(c.Move(c.At(4,2).id,5,3));
                    break;
                case 30: Check(c.Move(c.At(5,3).id,4,2)); break;
            }
            Check(c.CanLaunch());
        }

        public static string Run() => Playthrough(null);

        public static string RunWithSave(string scratchPath)
        {
            if (string.IsNullOrWhiteSpace(scratchPath) || System.IO.File.Exists(scratchPath) ||
                System.IO.File.Exists(scratchPath + ".bak") || System.IO.File.Exists(scratchPath + ".tmp"))
                throw new ArgumentException("An unused test save path is required.", nameof(scratchPath));
            return Playthrough(scratchPath);
        }

        static string Playthrough(string path)
        {
            Require(Stages.Get(11).Slow(14,6)&&!Stages.Get(11).Slow(14,3)&&Stages.Get(16).Slow(14,3)&&
                !Stages.Get(16).Slow(14,6)&&!Stages.Get(20).Slow(2,1),"Terrain lanes");
            Require(Rules.CanAttack(Kind.Rocket,Kind.Boss)&&!Rules.CanAttack(Kind.Rocket,Kind.Heli)&&
                Rules.CanAttack(Kind.Hybrid,Kind.Heli)&&Rules.CanAttack(Kind.Hybrid,Kind.Heavy)&&
                !Rules.CanAttack(Kind.Hybrid,Kind.Boss),"New unit targeting");
            Require(Stages.Get(21).Slow(12,1)&&!Stages.Get(21).Slow(12,3)&&
                Stages.Get(26).Slow(12,5)&&!Stages.Get(26).Slow(12,8),"Delta lanes");
            Require(Rules.CanAttack(Kind.Destroyer,Kind.Raider)&&!Rules.CanAttack(Kind.Destroyer,Kind.Drone)&&
                Rules.CanAttack(Kind.Escort,Kind.Drone)&&Rules.CanAttack(Kind.Escort,Kind.Boss)&&
                !Rules.CanAttack(Kind.Escort,Kind.Raider),"Delta targeting");
            CheckFlight();
            CheckHexOpening();
            CheckStacking();
            CheckStageTerrain();
            CheckStageFog();
            CheckFireRoutes();
            CheckStageAmbush(false);
            CheckStageAmbush(true);
            var c = new Campaign(path);
            int[] expected = { 4, 5, 8, 8, 10, 10, 14, 16, 18, 20, 18, 17, 18, 19, 21, 19, 20, 21, 24, 24,
                21, 22, 22, 24, 25, 24, 25, 26, 28, 26 };
            Require(!c.CanLaunch() && c.CanPlace(Kind.Infantry, 3, 2) && !c.Buy(Kind.Tank, 1, 1) &&
                !c.Buy(Kind.Infantry, 1, 0) && c.Gold == 100 && c.Deployed == 1, "Opening deployment");
            var text = new System.Text.StringBuilder();
            for (int n = 1; n <= Stages.Last; ++n)
            {
                Require(c.Stage == n && Stages.Get(n).total == expected[n - 1], "Stage roster");
                Require(!c.Trained&&!c.Briefed, "Fresh lesson");
                if(n==2)
                {
                    Require(c.Acknowledge(true)&&c.Trained&&c.Briefed&&c.HideTraining(true),"Lesson skip");
                    if(path!=null)c=Reload(c,path);
                    Require(c.GuideHidden&&c.Trained&&c.HideTraining(false),"Lesson settings");
                }
                if(n==3)Require(c.Acknowledge(false)&&c.Briefed&&!c.Trained,"Unit briefing");
                if(n==3)
                {
                    if(path!=null)c=Reload(c,path);
                    Require(c.Briefed&&!c.Trained,"Remember introduction");
                    TestMergeAndRollback(c);
                }
                if (n is 11 or 16 or 21 or 26)
                {
                    int gold=c.Gold;
                    int count=c.Units.Count;
                    var gift=Stages.Get(n-1).gift.Value;
                    Require(c.Unlocked(gift)&&c.Units.Exists(u=>u.gift&&u.kind==gift&&u.reserve)&&
                        (n!=11||!c.Unlocked(Kind.Hybrid)),"Operation reinforcement");
                    if(n>20)Require(c.Replay(20)&&c.CanVisit(11),"Return to operation two");
                    Require(c.Replay(1)&&!c.CanVisit(n+1)&&c.Buy(Kind.Infantry),"Detached replay");
                    if(path!=null)c=Reload(c,path);
                    Require(c.Replay(n)&&c.Gold==gold&&c.Units.Count==count&&c.RestoreGold==gold,"Return from replay");
                }
                if (n == 4) Require(!c.CanLaunch() && c.Error.Contains("헬기"), "Missing air counter");
                if(n==3)
                {
                    int a=c.At(3,2).id,buddy=c.At(3,3).id;
                    int tank=c.At(4,1).id;
                    Require(c.Move(buddy,3,2)&&c.Move(tank,3,2)&&c.CountAt(3,2)==3&&c.CanLaunch(),"Stack deployment");
                    if(path!=null)c=Reload(c,path);
                    Require(c.MoveStack(3,2,8,8)&&c.CountAt(3,2)==0&&c.CountAt(8,8)==3,"Relocate three troops");
                    if(path!=null)c=Reload(c,path);
                    Require(c.CountAt(8,8)==3&&c.MoveStack(8,8,3,2),"Reload moved stack");
                    var stacked=c.Launch();
                    Require(stacked!=null&&stacked.Units.FindAll(u=>!u.enemy&&u.Cell=="C2").Count==3,
                        "Three units at launch");
                    if(path!=null)c=Reload(c,path);
                    Require(c.CountAt(3,2)==3&&c.Move(tank,4,1)&&c.Move(buddy,3,3)&&c.At(3,2).id==a,
                        "Move individual unit from stack");
                }
                if (n == 6) TestLayers(c, path);
                Refit(c);
                if(n==8||n==10)CheckRally(c);
                if(n==1)
                {
                    int id=c.At(3,3).id;
                    Require(c.SetHold(id,true)&&c.OrdersLearned==1,"Learn hold");
                    if(path!=null)c=Reload(c,path);
                    Require(c.OrdersLearned==1&&c.SetHold(id,false)&&c.OrdersLearned==2,"Learn advance");
                }
                if (n == 1) Require(!c.Sell(c.At(3, 3).id) && c.CanMerge(c.At(3, 2).id, c.At(3, 3).id), "Opening locks");
                if (path != null) c = Reload(c, path);
                if(n==3)Require(c.Briefed&&c.Trained,"Sortie ends training across formation rollback");
                if (n == 3)
                    Require(c.At(4, 1) == null && c.At(4, 2).level == 2 && c.At(4, 2).Refund == 252 &&
                        c.At(1, 4).hold && c.Gold == 100, "Merged formation");
                var b = c.Launch();
                Require(b != null && b.Ticks == 0 && b.Strength == 1000 && !b.Units.Exists(u=>u.kind==Kind.HQ) && !c.Settle(b), "Launch");
                if (path != null)
                {
                    // Loading an interrupted sortie resumes the briefing without paying.
                    var interrupted = Reload(c, path);
                    Require(interrupted.Trained&&interrupted.LastFormation.Count == c.Units.Count && interrupted.CanLaunch(), "Interrupted battle");
                }
                CheckCombat(b, c);
                text.AppendLine($"Stage {n:00} · {b.Time:0.0}s · strength {b.Strength} · {b.Kills} kills · {b.Reason} · {c.Gold} G");
                Require(b.Won && b.Kills == expected[n - 1], text + b.Tip);
                int before = c.Gold;
                Require(c.Settle(b), c.Error);
                Require(c.LastReward == Stages.Get(n).reward && !c.Settle(b) &&
                    c.Gold == before + Stages.Get(n).reward && c.Records[n - 1] == b.Strength, "Settlement paid once");
                if (path != null) c = Reload(c, path);
                Require(c.Cleared == n && c.HasStrengthRecord(n) && c.Records[n - 1] > 0, "Victory record");
            }
            int finalGold = c.Gold;
            Require(c.Replay(1) && c.AirCount == 0 && c.Deployed <= 6 &&
                !c.Units.Exists(t => !t.reserve && Rules.Sea(t.kind)), "Replay terrain");
            var replay = Play(c);
            Require(replay.Won && c.Settle(replay) && c.LastReward == 0 && c.Gold == finalGold, "Replay rewards");
            TestDefeatSupport();
            text.AppendLine("PASS · three-unit deployment, whole-tile movement, compact multi-tile rally, purchase merge, separation and formation reload, both teams forest ambush, double damage, ceasefire, rearm and follow-up, stage fog, air and sea contacts, 136/170 terrain tiles, forest exposure, ridge sight, direct and indirect fire, bridges, hex deployment, base-free combat, first-stage merge, rollback, waves, fixed ticks, artillery, boss, rewards, replay" +
                (path == null ? "" : ", disk reload"));
            return text.ToString();
        }

        static Campaign Reload(Campaign old, string path)
        {
            var next = new Campaign(path);
            Require(next.Error == "" && next.Stage == old.Stage && old.Cleared == next.Cleared &&
                old.Gold == next.Gold && old.Units.Count == next.Units.Count && old.RestoreGold == next.RestoreGold,
                "Read saved campaign · " + next.Error);
            foreach (var t in old.Units)
            {
                var copy = next.Find(t.id);
                Require(copy != null && copy.level == t.level && copy.invested == t.invested && copy.kind == t.kind &&
                    copy.hold == t.hold && copy.gift == t.gift && copy.x == t.x && copy.y == t.y && copy.reserve == t.reserve,
                    "Read saved troop");
            }
            return next;
        }

        static Battle Play(Campaign c)
        {
            var b = c.Launch();
            Require(b != null, c.Error);
            while (!b.Finished) b.Tick();
            return b;
        }

        static void CheckStageAmbush(bool enemy)
        {
            var map=Stages.Get(1).board;
            int woods=-1;
            for(int row=1;row<=StageHex.LastRow&&woods<0;row++)
            for(int x=1;x<=StageHex.Width-3;x++)
            {
                int id=StageHex.Index(x,row);
                if(map[id]==GroundType.Forest&&map[id+1]==GroundType.Plain&&
                    map[id+2]==GroundType.Plain&&map[id+3]==GroundType.Plain){woods=id;break;}
            }
            Require(woods>=0,"Test forest with an open approach");
            var battle=new Battle(1,Array.Empty<Troop>());
            int side=enemy?-1:1;
            FighterUnit Unit(Kind kind,int id,int cell,bool hold=true)=>
                new FighterUnit(id,kind,1,StageHex.Center(cell),hold,1);
            var guard=Unit(Kind.Infantry,side,woods);
            var attacker=Unit(Kind.Tank,-side,woods+3);
            attacker.readyTick=10000;
            void Relocate(int offset)
            {
                attacker.originCell=woods+offset;
                attacker.pos=StageHex.Center(attacker.originCell);
                battle.RefreshSight();
            }
            battle.Units.Clear();
            battle.Units.Add(attacker);
            battle.Units.Add(guard);
            battle.RefreshSight();
            battle.Tick();
            Require(guard.Ambushing&&!guard.spotted&&guard.shots==0,"Forest guard hidden");
            Relocate(2);
            battle.Tick();
            Require(guard.ambushTick==battle.Ticks&&guard.shots==1&&guard.spotted&&
                attacker.hp==attacker.maxHp-2*guard.damage,"Opening shot at two cells");
            for(int i=1;i<Battle.RehideTicks;i++)battle.Tick();
            Require(guard.shots==1&&guard.fireMode==FireMode.Rearming,"Five seconds of silence");
            battle.Tick();
            Require(guard.shots==2&&guard.fireMode==FireMode.AmbushCombat,"Resume at two cells");
            Relocate(3);
            for(int i=0;i<Battle.RehideTicks;i++)
            {
                battle.Tick();
                // This two-unit sight test now spans the second reinforcement.
                if(battle.Units.Count>2)battle.Units.RemoveRange(2,battle.Units.Count-2);
            }
            Require(guard.Ambushing&&guard.shots==2&&attacker.hp==attacker.maxHp-3*guard.damage,
                "Normal follow-up, then rearm under cover");
            attacker.hp=guard.damage*2;
            attacker.readyTick=0;
            attacker.target=guard;
            attacker.aimTick=0;
            Relocate(2);
            battle.Tick();
            Require(!attacker.alive&&attacker.shots==0&&guard.shots==3,"Lethal ambush precedes counterfire");

            // The same initial contact at three cells is in range of a tank.
            // The guard must wait until the approach, even with a loaded gun.
            battle=new Battle(1,Array.Empty<Troop>());
            var sentry=Unit(Kind.Tank,side,woods);
            attacker=Unit(Kind.Tank,-side,woods+3);
            battle.Units.Clear();
            battle.Units.Add(sentry);
            battle.Units.Add(attacker);
            battle.RefreshSight();
            for(int i=0;i<Battle.ForestPause+5;i++)battle.Tick();
            Require(sentry.Ambushing&&sentry.shots==0,"Hold guards without ranged fire");
            Relocate(2);
            battle.Tick();
            Require(attacker.hp==attacker.maxHp-2*sentry.damage,"Tank ambush");

            battle=new Battle(1,Array.Empty<Troop>());
            battle.Units.Clear();
            var advance=Unit(Kind.Infantry,side,woods,false);
            attacker=Unit(Kind.Tank,-side,woods+3);
            battle.Units.Add(advance);
            battle.Units.Add(attacker);
            battle.RefreshSight();
            battle.Tick();
            Require(advance.Ambushing,"Advance takes cover");
            for(int i=0;i<Battle.ForestPause;i++)battle.Tick();
            Require(!advance.Waiting&&advance.nextCell>=0,"Advance leaves an empty ambush post");

            battle=new Battle(1,Array.Empty<Troop>());
            battle.Units.Clear();
            guard=Unit(Kind.Infantry,side,woods,false);
            guard.readyTick=10000;
            attacker=Unit(Kind.Tank,-side,woods+3);
            attacker.readyTick=10000;
            var wreck=Unit(Kind.AA,2*side,woods+1);
            wreck.hp=1;
            battle.Units.Add(guard);
            battle.Units.Add(attacker);
            battle.Units.Add(wreck);
            battle.RefreshSight();
            battle.Tick();
            Require(guard.Ambushing,"initial stage ambush");
            battle.Shots.Add(new Shot{source=attacker,target=wreck,dest=wreck.pos,origin=attacker.pos,arc=true,fired=-15});
            battle.Tick();
            battle.Tick();
            Require(!wreck.alive&&guard.escapingFire&&!guard.Ambushing,"evacuate stage ambush");
            void StepGuard()
            {
                battle.Tick();
                if(battle.Units.Count>3)battle.Units.RemoveRange(3,battle.Units.Count-3);
            }
            Relocate(2);
            for(int i=0;i<20*Battle.Hz&&!guard.AtReturnedAmbushPost;i++)StepGuard();
            Require(guard.AtReturnedAmbushPost&&!guard.Ambushing,"stage guard returns under observation");
            guard.readyTick=0;
            int initial=attacker.hp;
            StepGuard();
            Require(guard.lastShotTick==battle.Ticks&&guard.target==attacker&&guard.ambushTick<0,"fire on arrival at two");
            for(int i=0;i<3*Battle.Hz&&attacker.hp>initial-2*guard.damage;i++)StepGuard();
            Require(guard.shots==2&&attacker.hp==initial-2*guard.damage,"ordinary shots while detected");
            Relocate(3);
            for(int i=0;i<Battle.RehideTicks&&!guard.Ambushing;i++)StepGuard();
            Require(guard.originCell==woods&&!guard.escapingFire&&guard.Ambushing,"restore stage ambush on return");
            guard.readyTick=0;
            Relocate(2);
            int before=attacker.hp;
            battle.Tick();
            Require(attacker.hp==before-2*guard.damage,"restored stage surprise damage");
        }

        static void CheckStageFog()
        {
            var b=new Battle(10,Array.Empty<Troop>());
            Require(!b.Units.Exists(t=>t.Visible),"No allied observers");
            b.Units.Clear();
            FighterUnit Add(int id,Kind kind,int x)
            {
                var u=new FighterUnit(id,kind,1,StageHex.Center(x,0),true,10);
                b.Units.Add(u);
                return u;
            }
            var fleet=Add(1,Kind.Frigate,1);
            var near=Add(-1,Kind.Boat,6);
            var far=Add(-2,Kind.Boss,7);
            var air=Add(-3,Kind.Heli,7);
            b.RefreshSight();
            Require(fleet.Visible&&near.Visible&&!far.Visible&&!air.Visible&&
                b.PlayerVision()[near.Location]==Battle.Visibility.Clear&&
                b.PlayerVision()[far.Location]==Battle.Visibility.Hidden,"Sea sight boundary");
            var scout=Add(2,Kind.Fighter,13);
            b.RefreshSight();
            Require(far.Visible&&air.Visible&&b.PlayerVision()[far.Location]==Battle.Visibility.Clear,
                "Shared airborne spotting");
            fleet.target=far;
            scout.pos=StageHex.Center(StageHex.Width,0);
            b.RefreshSight();
            Require(!far.Visible&&!air.Visible&&fleet.VisibleTarget==null&&
                b.PlayerVision()[far.Location]==Battle.Visibility.Hidden,"Lost contact on fly-by");
            air.pos=StageHex.Center(6,0);
            b.RefreshSight();
            Require(air.Visible,"Air contact uses live coordinates");
            fleet.hp=0;
            b.RefreshSight();
            Require(!air.Visible&&!near.Visible&&!fleet.Visible&&
                b.PlayerVision()[near.Location]==Battle.Visibility.Hidden,"Lost last nearby scout");
        }

        static void CheckStageTerrain()
        {
            bool testedForest=false,testedFarSight=false,testedRidge=false;
            for(int n=1;n<=Stages.Last;n++)
            {
                var info=Stages.Get(n);
                var board=info.board;
                var battle=new Battle(n,Array.Empty<Troop>());
                foreach(var spawn in info.spawns)
                    Require(spawn.pos.x>=1&&spawn.pos.x<=StageHex.Width&&
                        (Rules.Air(spawn.kind)||StageHex.Index(spawn.pos)>=0),"Spawn outside stage "+n);
                int count=0,bridges=0,hills=0,forests=0;
                FighterUnit Unit(Kind kind,int id,int cell)=>new FighterUnit(id,kind,1,StageHex.Center(cell),true,n);
                for(int row=board.firstRow;row<=StageHex.LastRow;row++)
                for(int x=1;x<=StageHex.Width;x++)
                {
                    int id=StageHex.Index(x,row);
                    count++;
                    if(row<=0){Require(board[id]==GroundType.Water,"Sea lanes");continue;}
                    if(x<=StageHex.Deploy)Require(board[id]!=GroundType.Water,"Open deployment");
                    if(board[id] is GroundType.Road or GroundType.Bridge)
                        Require(board.Speed(id)==1.35f,"Road speed");
                    if(board[id]==GroundType.Bridge)bridges++;
                    if(board[id]==GroundType.Forest)
                    {
                        forests++;
                        Require(board.HitChance(id)==60,"Forest cover");
                        if(!testedForest&&x>=4&&board.Clear(id-3,id))
                        {
                            var target=Unit(Kind.Tank,-1,id);
                            var scout=Unit(Kind.Infantry,1,id-3);
                            Require(!battle.Sees(scout,id-3,target)&&battle.Sees(scout,id-2,target),"Forest detection");
                            target.lastShotTick=1-5*Battle.Hz;
                            Require(battle.Sees(scout,id-3,target),"Gunfire exposure");
                            target.lastShotTick--;
                            Require(!battle.Sees(scout,id-3,target),"Concealment at five seconds");
                            testedForest=true;
                        }
                    }
                    if(board[id]!=GroundType.Hill)continue;
                    hills++;
                    Require(board.HitChance(id)==40&&board.Speed(id)==.5f,"Hill cover and speed");
                    if(!testedRidge)
                    {
                        var target=Unit(Kind.Tank,-1,id+1);
                        var tank=Unit(Kind.Tank,1,id-1);
                        var gun=Unit(Kind.Artillery,2,id-1);
                        Require(!board.Clear(id-1,id+1)&&!board.Clear(id+1,id-1)&&
                            !battle.FireLane(gun,id-1,target),"No blind fire");
                        target.spotted=battle.Sees(tank,id,target);
                        Require(target.spotted&&!battle.FireLane(tank,id-1,target)&&battle.FireLane(gun,id-1,target),
                            "Shared spotting only enables indirect fire behind hills");
                        testedRidge=true;
                    }
                    if(!testedFarSight&&x+5<=StageHex.Width&&board.Clear(id,id+5)&&
                        board[id+5]!=GroundType.Forest&&board[id+5]!=GroundType.Water)
                    {
                        var scout=Unit(Kind.Tank,1,id);
                        var target=Unit(Kind.Tank,-1,id+5);
                        Require(battle.Sees(scout,id,target)&&!battle.Sees(scout,id+1,target),"Hill sight bonus");
                        testedFarSight=true;
                    }
                }
                Require(count==(info.sea?170:136)&&hills>0&&forests>0&&bridges==(board.river==0?0:2),"Stage terrain "+n);
            }
            Require(testedForest&&testedFarSight&&testedRidge,"Coverage of sight cases");
        }

        static void CheckStacking()
        {
            var c=new Campaign();
            int gift=c.At(3,2).id;
            Require(c.BuyAndMerge(Kind.Infantry,gift)&&c.Gold==0&&c.BuyCount==1&&c.MergeCount==1&&
                c.Deployed==1&&c.At(3,2).gift&&c.At(3,2).level==2&&c.CanLaunch(),"Purchase into merge");
            Require(c.SetHold(gift,true)&&c.OrdersLearned==1&&c.SetHold(gift,false)&&c.OrdersLearned==2,
                "Opening order lesson after purchase merge");
            Require(!c.BuyAndMerge(Kind.Infantry,gift)&&c.Gold==0&&c.Restore(),"Purchase rollback");
            Require(c.Buy(Kind.Infantry,3,2)&&c.CountAt(3,2)==2&&c.CanLaunch()&&c.Settle(Play(c))&&c.Stage==2,
                "Fight from shared opening tile");
            Require(c.Buy(Kind.Infantry,3,2)&&c.CountAt(3,2)==3,"Three identical troops");
            int extra=c.LastId;
            Require(c.SetHold(extra,true)&&c.Move(gift,2,3)&&c.MoveStack(3,2,2,3)&&c.CountAt(2,3)==3&&
                c.Find(extra).hold&&!c.Find(gift).hold&&c.MergeCount==0&&c.MoveStack(2,3,3,2),
                "Join matching units without merging or changing orders");
            int third=c.LastId,price=Rules.Get(Kind.Infantry).cost,gold=c.Gold;
            Require(!c.Buy(Kind.Infantry,3,2)&&c.Gold==gold&&c.CountAt(3,2)==3&&
                c.BuyAndMerge(Kind.Infantry,third)&&c.Gold==gold-price&&c.CountAt(3,2)==3&&
                c.Find(third).invested==price*2,"Full stack allows a purchase merge but not a fourth troop");
            Require(c.Merge(c.MergeAt(3,2,Kind.Infantry,1,gift).id,gift)&&c.CountAt(3,2)==2&&
                c.Find(third).level==2&&c.Move(third)&&c.CountAt(3,2)==1&&c.Move(third,3,2),"Stack reserve and merge");
        }

        static void CheckHexOpening()
        {
            for(int id=0;id<StageHex.Size;id++)
            {
                Require(StageHex.Index(StageHex.Center(id))==id,"Hex address");
                for(int side=0;side<6;side++)
                {
                    int other=StageHex.Neighbor(id,side);
                    if(other<0)continue;
                    Require(StageHex.Distance(StageHex.Center(id),StageHex.Center(other))==1,"Hex neighbors");
                }
            }
            var game=new Campaign();
            Require(game.Buy(Kind.Infantry,3,3)&&game.Merge(game.At(3,2).id,game.At(3,3).id)&&
                game.Deployed==1&&game.At(3,3).level==2&&game.CanLaunch(),"Opening merge");
            var battle=Play(game);
            Require(battle.Won&&battle.Kills==4&&battle.Units.Count==5&&game.Settle(battle),
                "Clear the opening with a single merged squad and no base");
        }

        static void TestMergeAndRollback(Campaign c)
        {
            int gold = c.Gold;
            var tank = c.At(4, 1);
            Require(c.SetHold(tank.id, true) && c.Buy(Kind.Tank) && c.Merge(tank.id, c.LastId) &&
                c.At(4, 1).id == tank.id && tank.hold && tank.Refund == 252, "Reserve merge placement");
            Require(Rules.Get(Kind.Tank).HP(2) == 540 && Rules.Get(Kind.Tank).Damage(2) == 82, "Merge multipliers");
            Require(c.Sell(tank.id) && c.Gold == gold - 180 + 252, "Refund based on investment");
            Require(c.Merge(c.At(3, 3).id, c.At(3, 2).id) && !c.Sell(c.At(3, 2).id), "Gift protection");
            Require(c.Restore() && c.Gold == gold && c.At(4, 1).level == 1 && !c.At(4, 1).hold &&
                c.BuyCount == 0 && c.MergeCount == 0, "Briefing restored");
            Require(c.Buy(Kind.Tank, 4, 2) && c.Move(c.Units.Find(t => t.kind == Kind.Artillery).id, 1, 4),
                "Separate tanks");
            Require(Play(c).Won && c.Restore(), "Split formation viable");
        }

        static void CheckRally(Campaign c)
        {
            var original=c.Units.FindAll(t=>!t.reserve).ConvertAll(t=>t.Copy());
            int cost=c.Gold,merges=c.MergeCount;
            var ids=new HashSet<int>();
            foreach(var t in original)ids.Add(t.id);
            Require(!c.MoveRally(ids,9,2)&&!c.MoveRally(ids,0,0),"Off-board rally");
            Require(c.PlanRally(ids,7,0)&&c.rally.Count==ids.Count,"Mixed assembly");
            var expected=new Dictionary<int,int>();
            foreach(var m in c.rally)expected.Add(m.unit.id,m.dest);
            Require(c.MoveRally(ids,7,0)&&c.CanLaunch()&&c.Gold==cost&&c.MergeCount==merges,"Commit rally");
            foreach(var t in original)
            {
                var now=c.Find(t.id);
                Require(now.level==t.level&&now.hold==t.hold&&StageHex.Index(now.x,now.y)==expected[t.id]&&
                    c.SurfaceAt(now.x,now.y)<=Campaign.TileCapacity,"Preview matches placement");
                if(!Rules.Air(t.kind))Require(Rules.Sea(t.kind)==(now.y<=0)&&
                    !(c.Stage==10&&now.Cell=="G0"),"Rally respects lanes and fortress");
            }
            Require(c.CountAt(7,0)==(c.Stage==10?2:4)&&c.At(7,0,true)!=null,"Air above sea or fortress");
            Require(c.MoveRally(ids,6,5)&&c.SurfaceAt(6,5)==3&&c.CountAt(6,5)==5,"Fill destination first");
            foreach(var t in c.Units)
                if(!t.reserve&&!Rules.Sea(t.kind))
                    Require(StageHex.Distance(StageHex.Center(t.x,t.y),StageHex.Center(6,5))<=1,"Close formation");
            // Leave the three surface units behind and rally the aircraft above them.
            ids.RemoveWhere(id=>c.Find(id).Cell=="F5"&&!Rules.Air(c.Find(id).kind));
            Require(c.MoveRally(ids,6,5)&&c.SurfaceAt(6,5)==3&&c.CountAt(6,5)==5,"Respect other occupants");
            // Restore the reference formation without needing any temporary free slots.
            foreach(var t in original)Require(c.Move(t.id),"Reserve after rally");
            foreach(var t in original)Require(c.Move(t.id,t.x,t.y),"Restore after rally");
        }

        static void TestLayers(Campaign c, string path)
        {
            Require(c.CanPlace(Kind.Tank,8,8)&&c.CanPlace(Kind.Frigate,8,-1)&&
                !c.CanPlace(Kind.Infantry,9,8)&&!c.CanPlace(Kind.Infantry,8,9),"Expanded deployment");
            Require(!c.CanPlace(Kind.Tank, 1, 0) && !c.CanPlace(Kind.Frigate, 3, 1), "Terrain limits");
            Require(c.Buy(Kind.Fighter, 3, 2) && c.At(3, 2).kind == Kind.Infantry &&
                c.At(3, 2, true).kind == Kind.Fighter, "Layered deployment");
            int tank=c.At(4,2).id,other=c.At(3,3).id;
            Require(c.Move(tank,3,2)&&c.Move(other,3,2)&&c.SurfaceAt(3,2)==3&&c.CountAt(3,2)==4&&
                !c.Move(c.At(4,3).id,3,2),"Full surface below fighter");
            Require(!c.MoveStack(3,2,4,3)&&!c.MoveStack(3,2,1,0)&&!c.MoveStack(3,2,0,0)&&
                !c.MoveStack(3,2,9,1)&&c.CountAt(3,2)==4&&c.CountAt(4,3)==1,"Reject partial group move");
            Require(c.MoveStack(3,2,4,1)&&c.At(4,1,true)?.kind==Kind.Fighter&&c.Find(tank).Cell=="D1"&&
                c.CountAt(4,1)==5&&c.CountAt(3,2)==0&&c.CanLaunch(),"Move both layers onto fighter");
            Require(c.Buy(Kind.Fighter, 4, 1) && c.AirCount == 3 &&
                c.CanLaunch(), "Three aircraft above the same tile");
            if (!string.IsNullOrEmpty(path))
                Require(new Campaign(path).AirCount == 3, "Reload three aircraft");
            Require(c.Deployed == c.Limit && !c.CanPlace(Kind.Fighter, 2, 2) &&
                !c.CanPlace(Kind.Infantry, 2, 2), "Shared deployment limit");
            Require(c.Restore() && c.AirCount == 1, "Air roster restored");
        }

        static void TestDefeatSupport()
        {
            var c = new Campaign();
            for (int i = 1; i <= 2; ++i)
            {
                Refit(c);
                Require(c.Settle(Play(c)), "Preparation");
            }
            int gold = c.Gold;
            foreach (var u in c.Units)
                if (u.Cell != "C2") Require(c.Move(u.id), "Reserve");
            var defeat = Play(c);
            Require(!defeat.Won && defeat.Kills > 0 && c.Settle(defeat) &&
                c.LastReward == defeat.Kills * 10 && c.Stage == 3, "Defeat support");
            Require(c.Settle(Play(c)) && c.LastReward == 0, "Duplicate defeat");
            Require(c.Buy(Kind.Infantry) && c.Restore() && c.Restore() && c.Gold == gold + defeat.Kills * 10 &&
                c.BestKills == defeat.Kills, "Support retained once");
        }

        static void CheckFlight()
        {
            foreach (bool hold in new[] { false, true })
            {
                var b = new Battle(5, new[] { new Troop { kind=Kind.Fighter, id=1, level=3, hold=hold, x=4, y=1 } });
                var jet = b.Units[0];
                float previousTurn=0;
                int passes=0;
                int turns = 0;
                while (!b.Finished && jet.alive && b.Time < 24)
                {
                    var p = jet.pos;
                    var nose = jet.dir;
                    float speed = jet.airspeed, rate = jet.turnRate;
                    b.Tick();
                    float travelled = (jet.pos - p).magnitude * Battle.Hz;
                    if(nose.x*jet.dir.x<0)
                    {
                        float run=Math.Abs(jet.pos.x-previousTurn);
                        if(passes>0)Require(hold?run>7&&run<10:run>12,"Long fighter passes");
                        passes++;
                        previousTurn=jet.pos.x;
                    }
                    Require(jet.pos.x>=0&&jet.pos.x<=StageHex.Width+1&&jet.pos.y>=-1.1f&&jet.pos.y<=9.1f,"Flight bounds");
                    Require(travelled >= Battle.JetMinimum - .001f && travelled <= jet.spec.speed + .001f, "Jet airspeed");
                    Require(travelled - speed <= Battle.JetAcceleration / Battle.Hz + .001f &&
                        speed - travelled <= Battle.JetBrake / Battle.Hz + .001f, "Jet acceleration");
                    Require(Math.Abs(jet.turnRate - rate) <= Battle.JetRoll / Battle.Hz + .001f &&
                        UnityEngine.Vector2.Angle(nose, jet.dir) <= Battle.JetTurn / Battle.Hz + .01f, "Jet turn");
                    if (Math.Abs(jet.turnRate) > 60) turns++;
                    foreach (var s in b.Shots)
                    {
                        if (s.source != jet || s.fired != b.Ticks) continue;
                        var line = s.dest - s.origin;
                        Require(s.origin == p && Rules.Air(s.target.kind) && line.magnitude <= jet.range &&
                            UnityEngine.Vector2.Dot(nose, line.normalized) >= Battle.LaunchCos - .001f, "Jet launch geometry");
                    }
                }
                Require(jet.shots > 0 && jet.damageDealt > 0 && turns > 20, "Air patrol and intercept");
                Require(passes>=3, "Repeated fighter passes");
            }
        }

        static void CheckFireRoutes()
        {
            foreach(int side in new[]{1,-1})
            {
                var b=new Battle(1,Array.Empty<Troop>());
                b.Units.Clear();
                var guard=new FighterUnit(side*801,Kind.Infantry,1,StageHex.Center(8,4),true,1){readyTick=1000};
                var enemy=new FighterUnit(-side*802,Kind.Tank,1,StageHex.Center(14,4),true,1){readyTick=1000};
                b.Units.Add(guard);
                b.Units.Add(enemy);
                int start=guard.originCell;
                b.Woods.Ignite(start,1,enemy);
                b.Tick();
                Require(guard.nextCell>=0&&guard.fireOrigin==start,"Stage forest evacuation "+side);
                for(int i=0;i<45;i++)b.Tick();
                Require(guard.originCell!=start&&!b.Woods.Hot(guard.originCell,b.Ticks),"Stage safe refuge "+side);
            }
            foreach(int side in new[]{1,-1})
            foreach(bool naval in new[]{false,true})
            {
                var b=new Battle(1,Array.Empty<Troop>());
                b.Units.Clear();
                int row=naval?0:4;
                var guard=new FighterUnit(side*801,naval?Kind.Boat:Kind.Tank,1,StageHex.Center(8,row),true,1){readyTick=1000};
                var wreck=new FighterUnit(side*802,naval?Kind.Boat:Kind.AA,1,StageHex.Center(9,row),true,1){readyTick=1000};
                var observer=new FighterUnit(-side*803,Kind.Artillery,1,StageHex.Center(14,4),true,1){readyTick=1000};
                b.Units.Add(guard);
                b.Units.Add(wreck);
                b.Units.Add(observer);
                wreck.hp=1;
                b.Shots.Add(new Shot{source=observer,target=wreck,dest=wreck.pos,origin=observer.pos,arc=true,fired=-15});
                int post=guard.originCell;
                b.Tick();
                int end=1+(int)(Rules.BlastFor(wreck.kind).FireSeconds*Battle.Hz);
                for(int t=2;t<end;t++)b.Tick();
                Require(guard.originCell!=post&&guard.nextCell<0&&guard.fireOrigin==post,$"wait until wreck goes out {side} {naval} wreck {wreck.hp} post {post} now {guard.originCell} from {guard.fireOrigin} next {guard.nextCell} t={b.Time}");
                for(int t=0;t<5*Battle.Hz;t++)b.Tick();
                Require(guard.originCell==post&&guard.nextCell<0&&!guard.escapingFire&&guard.hold,
                    $"return to stage post side={side} naval={naval}");
            }
            foreach(bool enemy in new[]{false,true})
            {
                var b=new Battle(1,Array.Empty<Troop>());
                b.Units.Clear();
                int sign=enemy?-1:1;
                var mover=new FighterUnit(sign*801,Kind.Tank,1,StageHex.Center(9-sign*2,4),false,1)
                    {nextPlan=2,readyTick=1000,passedForest=true};
                var wreck=new FighterUnit(sign*802,Kind.AA,1,StageHex.Center(9,4),true,1){hp=1,readyTick=1000};
                var shooter=new FighterUnit(-sign*803,Kind.Artillery,1,StageHex.Center(9+sign*4,4),true,1){readyTick=1000};
                b.Units.Add(mover);
                b.Units.Add(wreck);
                b.Units.Add(shooter);
                b.Shots.Add(new Shot{source=shooter,target=wreck,dest=wreck.pos,origin=shooter.pos,arc=true,fired=-15});
                b.Tick();
                Require(!wreck.alive,"stage hazard ignition");
                b.Tick();
                Require(mover.nextCell>=0&&StageHex.Distance(StageHex.Center(mover.nextCell),wreck.pos)>1,
                    $"stage avoids fire enemy={enemy} next={mover.nextCell} status={mover.status}");
            }
        }

        static void CheckCombat(Battle b, Campaign c)
        {
            var fast = new Battle(c.Stage, c.Units);
            int pending = -1;
            bool warning = false,focus=false;
            int lastWarning=0,overdriveAt=0;
            while (!b.Finished)
            {
                // Normal and double speed group the same ticks into different frames.
                fast.Tick();
                fast.Tick();
                for (int i = 0; i < 2 && !b.Finished; ++i)
                {
                    // Fire control observes the previous tick's HP before damage resolves.
                    if(overdriveAt==0&&b.Stage>=20&&b.Boss!=null&&b.Boss.hp<=b.Boss.maxHp/2)
                        overdriveAt=b.Ticks+1;
                    b.Tick();
                    Require(b.Ticks <= 120 * Battle.Hz, "Time cap");
                    var spawns=Stages.Get(b.Stage).spawns;
                    int elapsedWave=1+b.Ticks/(Stages.WaveInterval*Battle.Hz);
                    Require(b.Wave==Math.Min(elapsedWave,spawns[spawns.Count-1].wave),"Wave timing "+b.Stage);
                    if(b.Ticks%(Stages.WaveInterval*Battle.Hz)==0)
                        Require(b.Spawned==spawns.FindLastIndex(s=>s.wave<=elapsedWave)+1,"Full wave "+b.Stage);
                    if (b.BossPending && pending < 0) pending = b.Ticks;
                    if (b.Boss != null && b.Boss.hp == b.Boss.maxHp && b.Ticks == pending + 40)
                    {
                        Require(b.Kills == Stages.Get(b.Stage).total && b.Boss.hp == Rules.Fortress(b.Stage).hp, "Fortress spawn");
                        var gun = b.Units.Find(u => u.kind == Kind.Artillery);
                        Require(gun.Within(b.Boss.pos) && StageHex.Distance(b.Boss.pos,StageHex.Center(1,4)) > gun.range,
                            "Fortress range");
                    }
                    if (b.WarningTime == 1.5f)
                    {
                        int gap=b.Ticks-lastWarning;
                        if(lastWarning>0)
                        {
                            var mission=Stages.Get(b.Stage);
                            int normal=mission.barrage*Battle.Hz;
                            int rapid=mission.rapid*Battle.Hz;
                            int expectedGap=overdriveAt==0?normal:Math.Min(normal,Math.Max(rapid,overdriveAt-lastWarning));
                            Require(gap==expectedGap,$"Barrage interval {b.Stage}: {gap}/{expectedGap}");
                        }
                        if(b.Stage==30)
                        {
                            Require(b.FocusStrike==focus,"Storm targeting cycle");
                            focus=!focus;
                        }
                        lastWarning=b.Ticks;
                        warning=true;
                    }
                    foreach (var u in b.Units)
                    {
                        if (u.hold && u.kind != Kind.Fighter && u.moving) Require(u.escapingFire, "Only fire can displace a held unit");
                        if (Rules.Sea(u.kind)) Require(u.pos.y >= StageHex.SeaRow && u.pos.y <= 0, "Sea bounds");
                        if (Rules.Air(u.kind) || Rules.Sea(u.kind)) continue;
                        Require(u.pos.y >= 1 && u.pos.y <= StageHex.LastRow, "Land bounds");
                        Require(u.originCell>=0&&Stages.Get(b.Stage).board[u.originCell]!=GroundType.Water,"Bridge route");
                        if(u.nextCell>=0)
                            Require(StageHex.Distance(StageHex.Center(u.originCell),StageHex.Center(u.nextCell))==1,
                                "Travel along a hex edge");
                        else Require(u.pos==StageHex.Center(u.originCell),"Stop at the hex center");
                    }
                }
                Require(b.Ticks == fast.Ticks && b.Kills == fast.Kills && b.Units.Count == fast.Units.Count &&
                    b.Shots.Count == fast.Shots.Count && b.Won == fast.Won, "Fixed-tick replay");
                for (int i = 0; i < b.Units.Count; ++i)
                    Require(b.Units[i].pos == fast.Units[i].pos && b.Units[i].hp == fast.Units[i].hp, "Tick state");
            }
            if (b.Stage == 3)
            {
                var hold = b.Units.Find(u => u.kind == Kind.Artillery);
                var lineup = c.Units.ConvertAll(t => t.Copy());
                lineup.Find(t => t.id == hold.id).hold = false;
                var advance = new Battle(3, lineup);
                while (!advance.Finished) advance.Tick();
                var mobile = advance.Units.Find(u => u.id == hold.id);
                Require(mobile.pos.x > hold.pos.x && mobile.shots > hold.shots && mobile.idle < hold.idle,
                    "Mobile artillery comparison");
            }
            if (Stages.Get(b.Stage).boss) Require(pending > 0 && warning && b.Boss != null && !b.Boss.alive, "Fortress battle");
        }
    }
}
