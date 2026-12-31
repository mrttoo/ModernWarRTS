using System;
using System.Collections.Generic;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        // Fixtures for scenarios that need units and initial orders without advancing combat.
        public StrategyUnit Produce(StrategyBase b,Kind k,int team,bool useRally=true)
        {
            Error=ProductionCheck(b,k,team,out var start);
            if(Error!=null||WaitingForTier(b,k))return null;
            b.gold-=Rules.Get(k).cost;
            return Launch(b,k,team,start,useRally);
        }
        public StrategyUnit Dispatch(StrategyBase site,Kind kind,StrategyTile goal,StrategyUnit enemy)
        {
            Error=DispatchCheck(site,kind,goal,enemy);
            if(Error!=null||WaitingForTier(site,kind))return null;
            var unit=Produce(site,kind,ActingTeam,false);
            unit.goal=goal;
            unit.focus=enemy;
            return unit;
        }
        internal void TestFire(Kind kind,StrategyTile tile,int team)
        {
            wreckFires.Ignite(team,tile,kind,tile.terrain==GroundType.Water,Ticks);
        }
        internal void TestWreck(Kind kind,StrategyTile tile,int team)
        {
            var victim=Spawn(tile,team,kind);
            Hit(victim,victim.hp,team);
            ResolveVolley(false);
        }
        internal int TestFires=>wreckFires.fires.Count;
        internal StrategyUnit TestSpawn(StrategyTile tile,int team,Kind kind)=>Spawn(tile,team,kind);
        internal StrategyBase TestStrikePlan(int team)=>PlanStrikes(team,MissingInfantry(team));

        // Isolate tier prerequisites without moving the armies in unrelated fixtures.
        internal void FinishTestUpgrade(StrategyBase site)
        {
            int left=site.upgradeRemaining;
            for(int i=0;i<left;i++)TickUpgrade(site);
            if(left==0||site.Upgrading)throw new InvalidOperationException("Expected an active, uncontested upgrade");
        }
        internal bool TestUpgrade(StrategyBase site,int team)
        {
            if(!Upgrade(site,team))return false;
            FinishTestUpgrade(site);
            return true;
        }
        internal void FinishTestProduction(StrategyBase site=null)
        {
            foreach(var b in Bases)
                if((site==null&&b.team==LocalTeam)||b==site)
                    for(int i=0;i<ProductionOrder.Limit*12*Battle.Hz&&b.production.Count>0;i++)TickProduction(b);
        }
    }

    // Deterministic scenarios shared by the standalone balance lab and the player smoke test.
    internal static class StrategyTests
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Strategy · " + message);
        }

        static StrategyMatch Empty()
        {
            var match = new StrategyMatch(false);
            match.Units.Clear();
            return match;
        }

        static void Advance(StrategyMatch match, int ticks)
        {
            for (int i = 0; i < ticks && !match.Finished; i++) match.Tick();
        }

        static StrategyUnit Recruit(StrategyMatch match, Kind kind, int team = 1)
        {
            var port = match.Bases[team == 1 ? 0 : 4];
            port.tier=Math.Max(port.tier,Rules.Tier(kind));
            port.gold = 400;
            var unit = match.Produce(port, kind, team);
            Check(unit != null && unit.kind == kind && unit.team == team && match.Units.Contains(unit)
                && port.gold < 400 && port.gold >= 0, $"Recruit {kind} for team {team}");
            return unit;
        }

        // Run through the normal bot scheduler with the other side's force
        // appearing just before the first command. No special AI launch path.
        internal static StrategyMatch MissileEncounter(int count,bool training=false,bool ally=false,bool visible=true,
            int tier=4,int gold=700,bool enabled=true,bool moving=false,bool air=false)
        {
            var m=training?StrategyMatch.CreateTraining():new StrategyMatch();
            m.StrikesEnabled=enabled;
            m.Units.Clear();
            int first=training?StrategyMatch.BotInterval(m.TrainingLevel)/4:
                m.CampaignDelaySeconds(m.CampaignLevel)*Battle.Hz;
            Advance(m,first-1);
            var site=m.Bases[training?2:4];
            site.tier=tier;site.gold=gold;site.HP=site.MaxHP;
            var center=m.Tile(10,8);
            if(visible)m.TestSpawn(center,2,Kind.Heli);
            if(ally)m.TestSpawn(center,2,Kind.Infantry);
            for(int i=0;i<count;i++)
            {
                var tile=m.Tile(10+i%2,8+i/2);
                var enemy=m.TestSpawn(tile,1,air?Kind.Heli:Kind.Tank);
                if(moving)enemy.next=m.Tile(tile.col-1,tile.row);
            }
            m.Tick();
            return m;
        }

        static void FalloutTargeting()
        {
            // Compare two equally valuable armor groups. A fourth unit lies
            // beyond the blast, in the downwind path of just one target.
            StrategyTile Choose(int column,int side)
            {
                var m=Empty();
                m.SetConditions(WeatherMode.Downpour,Daylight.Day);
                var launcher=m.Bases[4];
                launcher.tier=4;launcher.gold=700;launcher.HP=launcher.MaxHP;
                // Keep both groups clear of the base-defense scoring bonus.
                foreach(int x in new[]{7,13})
                {
                    var group=m.Tile(x,8);
                    m.TestSpawn(group,2,Kind.Heli);
                    m.TestSpawn(group,1,Kind.Tank);
                    m.TestSpawn(group,1,Kind.Tank);
                    m.TestSpawn(m.Tile(x+1,8),1,Kind.Tank);
                }
                var extra=m.TestSpawn(m.Tile(column+1,5),side,Kind.Tank);
                extra.tile.SetTerrain(GroundType.Plain);
                m.RefreshVision();
                Check(m.Spotted(extra,2)&&m.PredictFallout().Dose(m.Tile(column,8),extra.tile)>0,
                    "Commander sees a downwind contact beyond the blast");
                m.TestStrikePlan(2);
                Check(m.strikes.Count==1&&m.strikes[0].tactical,"Use tactical strike against grouped armor");
                Check((m.PredictFallout().Dose(m.strikes[0].target,extra.tile)>0)==(side==1),
                    $"Fallout risk for side {side} at {column} strike {m.strikes[0].target.col},{m.strikes[0].target.row}");
                return m.strikes[0].target;
            }
            Check(Choose(7,2).col>=12&&Choose(13,2).col<=8,"Protect downwind friendly units");
            Check(Choose(7,1).col<=8&&Choose(13,1).col>=12,"Prefer extra spotted enemies downwind");
        }

        internal static void MissileCommanders()
        {
            FalloutTargeting();
            foreach(bool training in new[]{false,true})
            {
                var m=MissileEncounter(2,training);
                Check(m.strikes.Count==1&&!m.strikes[0].tactical&&m.strikes[0].team==2,"AI conventional strike");
                var large=MissileEncounter(3,training);
                Check(large.strikes.Count==1&&large.strikes[0].tactical&&large.strikes[0].team==2&&
                    large.strikes[0].target.Distance(large.Tile(10,8))<=1,"AI tactical strike on massed armor");
                Advance(large,2*Battle.Hz);
                Check(large.strikes.Count==1&&large.StrikeWait(2)==148,"AI respects team reload");
            }
            Check(MissileEncounter(3,tier:3,gold:300).strikes.Count==1,"AI can use a T3 launcher");
            Check(MissileEncounter(3,tier:2).strikes.Count==0&&MissileEncounter(3,gold:299).strikes.Count==0&&
                MissileEncounter(3,enabled:false).strikes.Count==0,"AI requires tier, funds and compatible rules");
            Check(MissileEncounter(1).strikes.Count==0&&MissileEncounter(3,air:true).strikes.Count==0&&
                MissileEncounter(3,moving:true).strikes.Count==0,"AI conserves missiles on poor targets");
            Check(MissileEncounter(3,ally:true).strikes.Count==0&&MissileEncounter(3,visible:false).strikes.Count==0,
                "AI avoids friendly fire and unseen targets");
            var siege=Empty();
            var launcher=siege.Bases[4];
            launcher.tier=4;launcher.gold=420;
            var squad=siege.TestSpawn(siege.Tile(8,10),2,Kind.Infantry);
            siege.TestSpawn(siege.Tile(12,10),2,Kind.Heli);
            siege.TestSpawn(siege.Tile(15,10),1,Kind.Tank);
            siege.TestSpawn(siege.Tile(14,10),1,Kind.Tank);
            siege.RefreshVision();
            Check(siege.TestStrikePlan(2)==launcher&&launcher.gold==420,"AI saves at a safe rear base");
            var front=siege.Bases[5];
            front.HP=70;front.hitUntil=100;
            squad.tile=siege.Tile(13,10);squad.goal=siege.Tile(15,10);
            siege.RefreshVision();
            siege.TestStrikePlan(2);
            Check(siege.strikes.Count==0,"AI protects a squad approaching the outer blast ring");
            squad.goal=null;
            siege.TestStrikePlan(2);
            Check(siege.strikes.Count==1&&!siege.strikes[0].tactical&&launcher.gold==120,
                "AI breaks reserve for a threatened garrison");
        }

        internal static StrategyMatch EvacuationDrill(bool tactical,bool training=false,bool player=false)
        {
            // Keep the player's evacuation drill free of unrelated bot reinforcements
            // during the full fallout period. The AI and training drills retain bots.
            var m=training?StrategyMatch.CreateTraining():new StrategyMatch(!player);
            m.Units.Clear();
            m.TurretsEnabled=false;
            m.SetConditions(WeatherMode.Clear,Daylight.Day);
            var center=m.Tile(10,8);
            foreach(var tile in m.Tiles)
                if(!tile.sea&&tile.Distance(center)<=3)tile.SetTerrain(GroundType.Plain);
            int attacker=player?2:1,defender=player?1:2;
            var launcher=m.Bases.Find(b=>b.team==attacker);
            launcher.tier=4;launcher.gold=700;
            m.SetHoldFire(m.TestSpawn(center,attacker,Kind.Heli),true);
            var tank=m.TestSpawn(center,defender,Kind.Tank);
            tank.goal=center;
            m.TestSpawn(m.Tile(11,8),defender,Kind.Repair);
            var guard=m.TestSpawn(m.Tile(9,8),defender,Kind.Infantry);
            guard.building=Fortification.Bunker;
            guard.finishBuild=StrategyMatch.BuildTicks(guard.building);
            m.RefreshVision();
            Check(m.LaunchStrike(launcher,center,attacker,tactical),"Launch evacuation drill");
            return m;
        }

        internal static void MissileEvacuation()
        {
            AfterMissileImpact();
            foreach(bool tactical in new[]{false,true})
            {
                var drill=EvacuationDrill(tactical,player:true);
                var tank=drill.Units[1];
                var strike=drill.strikes[0];
                drill.HoldPosition(tank);
                Advance(drill,4);
                Check(!drill.AutoEvacuation(1)&&(tank.next!=null)==tactical&&
                      (drill.Units[3].building==Fortification.Bunker)!=tactical,
                    "An enemy nuke overrides manual mode, conventional warnings remain optional");
                drill.SetAutoEvacuation(1,true);
                Advance(drill,strike.Impact-drill.Ticks);
                Check(tank.hp==tank.Spec.hp&&strike.DamageAt(tank.Location)==0&&tank.HoldingPosition,
                    "Opting in during warning evacuates held player units");
                if(tactical)continue;
                var manual=EvacuationDrill(false,player:true);
                manual.SetAutoEvacuation(1,true);
                manual.Tick();
                var moving=manual.Units[1];
                var end=moving.next;
                manual.SetAutoEvacuation(1,false);
                manual.Halt(moving);
                Advance(manual,moving.Duration+1);
                Check(end!=null&&moving.tile==end&&moving.next==null,"Turning off finishes only the current hop");
            }
            foreach(bool tactical in new[]{false,true})
            foreach(bool training in new[]{false,true})
            {
                var m=EvacuationDrill(tactical,training);
                var strike=m.strikes[0];
                var tank=m.Units[1];
                m.Tick();
                Check(tank.next!=null&&m.Units[2].next!=null&&m.Units[3].next!=null&&
                      m.Units[3].building==Fortification.None,"Immediate evacuation overrides support and construction");
                Advance(m,strike.Impact-1);
                for(int i=1;i<=3;i++)
                    Check(m.Units[i].hp==m.Units[i].Spec.hp&&strike.DamageAt(m.Units[i].Location)==0,
                        $"Evacuate {m.Units[i].kind} training={training} tactical={tactical}");
                if(!training)
                {
                    // Check the first safe hop before the bot can assign a new objective.
                    if(tactical)
                    {
                        Advance(m,strike.FalloutEnd-1-m.Ticks);
                        Check(tank.next==null&&tank.fireOrigin==strike.target&&tank.hp==tank.Spec.hp,
                            "Wait outside the contaminated objective");
                    }
                    Advance(m,tactical?1:5*Battle.Hz);
                    Check(tank.next!=null&&tank.goal==strike.target&&tank.next.Distance(strike.target)<
                        tank.tile.Distance(strike.target),"Resume objective after impact during reload");
                }
            }
            var battle=new StrategyMatch();
            battle.Units.Clear();
            var center=battle.Tile(10,8);
            foreach(var tile in battle.Tiles)if(!tile.sea)tile.SetTerrain(GroundType.Plain);
            var slow=battle.TestSpawn(center,2,Kind.Artillery);
            var plane=battle.TestSpawn(center,2,Kind.Heli);
            battle.SetHoldFire(plane,true);
            var inward=battle.TestSpawn(battle.Tile(12,8),2,Kind.Tank);
            inward.next=battle.Tile(11,8);inward.elapsed=15;inward.goal=center;
            battle.strikes.Add(new MissileStrike(1,battle.Bases[0].tile,center,false,0));
            battle.Tick();
            Check(inward.next==battle.Tile(12,8)&&inward.Location==inward.next&&inward.elapsed>0,
                "Reverse an inbound hop without snapping");
            Advance(battle,5*Battle.Hz-1);
            Check(plane.tile==center&&plane.next==null&&inward.hp==inward.Spec.hp&&inward.next==null,
                "Aircraft ignore warning, column waits outside");
            Check(slow.hp==slow.Spec.hp-90&&slow.Location.Distance(center)==1,
                "Slow gun reaches lower damage ring before impact");
            battle.Tick();
            Check(inward.next!=null,"Inbound column resumes after impact");

            var snow=new StrategyMatch();
            snow.Units.Clear();
            snow.SetConditions(WeatherMode.Snow,Daylight.Day);
            center=snow.Tile(10,8);
            foreach(var tile in snow.Tiles)
                if(!tile.sea)tile.SetTerrain(tile.row==8?GroundType.Road:GroundType.Plain);
            // Both roads are fast enough in snow. Only the east exit has space.
            for(int i=0;i<StrategyMatch.TileCapacity;i++)snow.TestSpawn(snow.Tile(8,8),2,Kind.Tank);
            var column=snow.TestSpawn(center,2,Kind.Tank);
            snow.strikes.Add(new MissileStrike(1,snow.Bases[0].tile,center,false,0));
            Advance(snow,5*Battle.Hz);
            Check(column.Location.col>=11&&column.Location.Distance(center)>1&&column.hp==column.Spec.hp,
                "Snow evacuation takes the fast road with a free exit");

            var fleet=StrategyMatch.CreateSurvival(4,1,1<<3);
            fleet.SetConditions(WeatherMode.Clear,Daylight.Day);
            var sea=fleet.Tile(12,0);
            var ship=fleet.TestSpawn(sea,3,Kind.Escort);
            var human=fleet.TestSpawn(fleet.Tile(13,0),2,Kind.Frigate);
            fleet.SetHoldFire(human,true);
            fleet.SetHoldFire(ship,true);
            fleet.strikes.Add(new MissileStrike(1,fleet.Bases[0].tile,sea,true,0));
            fleet.strikes.Add(new MissileStrike(4,fleet.Bases[6].tile,fleet.Tile(10,0),false,0));
            Advance(fleet,8*Battle.Hz);
            Check(ship.Location.sea&&ship.Location.Distance(sea)>2&&ship.hp==ship.Spec.hp,
                "Bot ship avoids overlapping strikes at the map edge");
            Check(human.Location==fleet.Tile(13,0)&&human.hp==human.Spec.hp-280&&!fleet.AutoEvacuation(2),
                "Player-versus-player fleet retains manual control");
            Advance(fleet,12*Battle.Hz);
            Check(human.Location.sea&&human.Location.Distance(sea)>2&&human.hp>0,
                "Remote fleet leaves fallout without opting into strike warnings");
        }

        static void NormalEvacuationSpeed()
        {
            foreach(bool player in new[]{true,false})
            foreach(bool training in new[]{false,true})
            {
                var m=EvacuationDrill(true,training,player);
                m.SetAutoEvacuation(1,true);
                var gun=m.TestSpawn(m.strikes[0].target,player?1:2,Kind.Artillery);
                m.Tick();
                var dest=gun.next;
                Check(dest!=null&&gun.elapsed==0,"Artillery starts evacuation");
                int duration=gun.TravelTicks(dest);
                for(int i=1;i<duration;i++)
                {
                    m.Tick();
                    Check(gun.elapsed==i&&gun.next==dest,"Evacuation advances one tick at a time");
                }
                m.Tick();
                Check(gun.tile==dest,"Evacuation takes the full travel time");
            }
        }

        static void IncomingFallout()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            m.SetConditions(WeatherMode.Downpour,Daylight.Day);
            var center=m.Tile(10,8);
            var s=new MissileStrike(2,m.Bases[4].tile,center,true,0);
            m.strikes.Add(s);
            var post=m.Tile(11,5);
            var tank=m.TestSpawn(post,1,Kind.Tank);
            var pilot=m.TestSpawn(post,1,Kind.Heli);
            var outside=m.TestSpawn(m.Tile(7,9),1,Kind.Infantry);
            foreach(var u in m.Units)m.HoldPosition(u);
            int dose=m.IncomingDose(s,post);
            Check(s.DamageAt(post)==0&&dose>0&&!m.AutoEvacuation(1),"Only drifting fallout threatens the post");
            m.Tick();
            Check(tank.next!=null&&pilot.next!=null&&outside.next==null&&tank.strikeUntil==s.Impact,
                "Automatic pre-impact evacuation on land and in air, safe units stay put");
            var path=new List<StrategyTile>();
            Check(m.PreviewEvacuation(tank,path,out bool late)&&!late&&path.Count>0&&path[0]==tank.next&&
                m.IncomingDose(s,path[path.Count-1])==0,"Preview includes the reserved hop and safe destination");
            var exit=path[path.Count-1];
            Check(!m.PreviewEvacuation(outside,path,out _)&&path.Count==0,"No route for safe units");
            Advance(m,s.Impact-m.Ticks-1);
            Check(tank.Location==exit,"Displayed exit matches actual evacuation");
            Check(m.IncomingDose(s,post)==dose&&m.IncomingDose(s,tank.Location)==0&&
                m.IncomingDose(s,pilot.Location)==0,"Evacuate outside fixed forecast before detonation");
            Advance(m,s.FalloutEnd-m.Ticks+12*Battle.Hz);
            Check(tank.hp==tank.Spec.hp&&pilot.hp==pilot.Spec.hp&&tank.tile==post&&pilot.tile==post&&
                tank.HoldingPosition&&pilot.HoldingPosition,"Return to the post without exposure");
            var slow=Empty();
            var target=slow.Tile(10,8);
            var gun=slow.TestSpawn(target,1,Kind.Artillery);
            var strike=new MissileStrike(2,slow.Bases[4].tile,target,true,0);
            slow.strikes.Add(strike);
            slow.Tick();
            Check(slow.PreviewEvacuation(gun,path,out late)&&late,"Slow artillery remains at risk");
            Advance(slow,strike.Impact-slow.Ticks-1);
            Check(slow.IncomingDose(strike,gun.Location)>0,"Gun still inside danger zone before impact");
            slow.Tick();
            Check(!slow.PreviewEvacuation(gun,path,out _),"Warning clears on impact");
            var fleet=StrategyMatch.CreateSurvival(4,1,1<<3);
            fleet.SetConditions(WeatherMode.Clear,Daylight.Day);
            var nuke=new MissileStrike(3,fleet.Bases[4].tile,fleet.Tile(12,0),true,0);
            var ship=fleet.TestSpawn(fleet.Tile(13,0),1,Kind.Frigate);
            fleet.strikes.Add(nuke);
            Advance(fleet,nuke.Impact-1);
            Check(!fleet.AutoEvacuation(1)&&ship.Location.sea&&fleet.IncomingDose(nuke,ship.Location)==0,
                "An AI nuke forces naval evacuation in survival");
        }

        static void AfterMissileImpact()
        {
            foreach(bool tactical in new[]{false,true})
            foreach(bool player in new[]{false,true})
            {
                var m=EvacuationDrill(tactical,player:player);
                m.SetAutoEvacuation(1,true);
                var tank=m.Units[1];
                var truck=m.Units[2];
                var guard=m.Units[3];
                m.HoldPosition(tank);
                var home=tank.tile;
                var depot=truck.tile;
                var post=guard.tile;
                guard.finishBuild=2*Battle.Hz;
                Advance(m,m.strikes[0].Impact);
                Check(tank.Location!=home&&truck.Location!=depot&&guard.Location!=post&&
                    post.fort==Fortification.None,"Wait outside until impact");
                if(tactical)
                {
                    Advance(m,MissileStrike.FalloutSeconds*Battle.Hz-1);
                    Check(tank.tile!=home&&tank.hp==tank.Spec.hp&&guard.tile!=post,
                        $"Wait for fallout to clear player {player} tank={tank.tile.col},{tank.tile.row} hp={tank.hp} guard={guard.tile.col},{guard.tile.row} hp={guard.hp}");
                }
                // An AI truck can receive its next assignment before the slower tank arrives.
                bool held=false,parked=false,built=false;
                // Drifting fallout can force a second retreat before the crew
                // walks home and finishes the remaining construction.
                for(int i=0;i<(tactical?18:11)*Battle.Hz;i++)
                {
                    m.Tick();
                    held|=tank.tile==home&&tank.next==null&&tank.HoldingPosition&&tank.fireOrigin==null;
                    parked|=truck.tile==depot&&truck.next==null&&truck.fireOrigin==null;
                    built|=guard.tile==post&&post.fort==Fortification.Bunker;
                }
                Check(held&&parked&&built,
                    $"Return tactical={tactical} player={player} hold={held} truck={parked} build={built}");
            }

            StrategyMatch Drill()
            {
                var m=Empty();
                m.SetConditions(WeatherMode.Clear,Daylight.Day);
                foreach(var t in m.Tiles)if(!t.sea)t.SetTerrain(GroundType.Plain);
                m.SetAutoEvacuation(1,true);
                m.strikes.Add(new MissileStrike(2,m.Bases[4].tile,m.Tile(10,8),false,0));
                return m;
            }
            var march=Drill();
            var leader=march.TestSpawn(march.Tile(10,8),1,Kind.Tank);
            var scout=march.TestSpawn(march.Tile(9,8),1,Kind.Tank);
            var escort=march.TestSpawn(march.Tile(11,8),1,Kind.Tank);
            var destination=march.Tile(5,8);
            var last=march.Tile(4,9);
            march.RefreshVision();
            Check(march.Order(leader,destination,attackMove:true)&&march.Order(leader,last,append:true)&&
                march.Order(scout,last,patrol:true)&&march.Order(escort,leader.tile,leader),"Orders before warning");
            Advance(march,5*Battle.Hz);
            Check(leader.goal==destination&&leader.AttackMoving&&leader.QueuedCount==1&&
                scout.Patrolling&&scout.goal==last&&escort.focus==leader,"Preserve orders in refuge");
            Advance(march,3*Battle.Hz);
            Check(leader.next!=null&&leader.goal==destination&&leader.fireOrigin==null&&
                scout.Patrolling&&scout.next!=null&&escort.Escorting&&escort.focus==leader,"Resume active orders");
            Advance(march,30*Battle.Hz);
            Check(leader.tile==last&&leader.QueuedCount==0,"Execute remaining waypoint");

            var blocked=Drill();
            var origin=blocked.Tile(10,8);
            var unit=blocked.TestSpawn(origin,1,Kind.Tank);
            Advance(blocked,5*Battle.Hz);
            var refuge=unit.next??unit.tile;
            for(int i=0;i<StrategyMatch.TileCapacity;i++)blocked.TestSpawn(origin,1,Kind.Tank);
            Advance(blocked,4*Battle.Hz);
            Check(unit.tile==refuge&&unit.next==null,"Wait for space at original post");
            blocked.Units.RemoveAt(1);
            Advance(blocked,8*Battle.Hz);
            Check(unit.tile==origin&&unit.fireOrigin==null,"Retry blocked return");

            var manual=Drill();
            var driver=manual.TestSpawn(manual.Tile(9,8),1,Kind.Tank);
            Advance(manual,4*Battle.Hz);
            manual.HoldPosition(driver);
            var requested=driver.tile;
            Advance(manual,10*Battle.Hz);
            Check(driver.tile==requested&&driver.HoldingPosition&&driver.fireOrigin==null,"New hold supersedes return");

            var overlap=Drill();
            var woods=overlap.Tile(9,8);
            woods.SetTerrain(GroundType.Forest);
            var ambush=overlap.TestSpawn(woods,1,Kind.Infantry);
            overlap.RefreshVision();
            Check(overlap.SetAmbush(ambush,true,true),"Start forest ambush");
            Advance(overlap,4*Battle.Hz);
            overlap.strikes.Add(new MissileStrike(1,overlap.Bases[0].tile,woods,true,overlap.Ticks));
            Advance(overlap,8*Battle.Hz);
            Check(ambush.hp==ambush.Spec.hp&&ambush.Location.Distance(woods)>2&&ambush.fireOrigin==woods,
                "Second warning preserves the first ambush post");
            Advance(overlap,MissileStrike.FalloutSeconds*Battle.Hz);
            // Allow for the extra hexes walked to avoid the moving front.
            for(int i=0;i<20*Battle.Hz&&!ambush.Ambushing;i++)overlap.Tick();
            Check(ambush.tile==woods&&ambush.Ambushing&&ambush.AutoAmbush,"Rearm ambush at original post");
        }

        static void FalloutCombat()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            var target=m.Tile(10,8);
            target.SetTerrain(GroundType.Plain);
            var a=new MissileStrike(1,m.Bases[0].tile,target,true,0);
            m.strikes.Add(a);
            m.strikes.Add(new MissileStrike(2,m.Bases[4].tile,target,true,0));
            Advance(m,a.Impact-1);
            Check(m.FalloutAt(target)==null,"No fallout during flight");
            m.Tick();
            Check(target.fort==Fortification.Crater&&m.FalloutAt(target)==a,"Impact crater and zone");
            var tank=m.TestSpawn(target,1,Kind.Tank);
            var edge=m.TestSpawn(m.Tile(12,8),2,Kind.Tank);
            // A cut-off unit has no exit and takes every pulse until expiry.
            edge.tile.neighbors=Array.Empty<int>();
            var outside=m.Tile(13,8);
            var scout=m.TestSpawn(outside,1,Kind.Heli);
            foreach(var u in m.Units)m.SetHoldFire(u,true);
            Advance(m,Battle.Hz);
            int dose=MissileStrike.RadiationPerSecond;
            Check(tank.hp==tank.Spec.hp-dose&&edge.hp==edge.Spec.hp-5&&scout.hp==scout.Spec.hp,
                "Fallout affects both teams to radius two without stacking");
            scout.tile=target;
            Advance(m,Battle.Hz);
            Check(scout.hp==scout.Spec.hp-dose&&scout.next!=null,"Aircraft start evacuating after exposure");
            Advance(m,12*Battle.Hz);
            Check(m.FalloutAt(tank.Location)==null&&m.FalloutAt(scout.Location)==null,
                "Ground and air evacuate overlapping zones");
            int safe=tank.hp;
            Advance(m,a.FalloutEnd-m.Ticks);
            Check(tank.hp==safe&&m.FalloutAt(target)==null&&edge.hp<edge.Spec.hp-5&&
                edge.hp>edge.Spec.hp-dose*MissileStrike.FalloutSeconds,"Decaying fallout lifetime");
            int after=edge.hp;
            Advance(m,Battle.Hz*2);
            Check(edge.hp==after&&target.fort==Fortification.Crater,"Safe crater after fallout");
        }

        static void FalloutPreview()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            m.SetConditions(WeatherMode.Downpour,Daylight.Day);
            // Cross a wind change during flight. Reuse the same forecast at
            // a different row parity to catch bad offset-coordinate caches.
            Advance(m,10*Battle.Hz);
            var target=m.Tile(10,9);
            var forecast=m.PredictFallout();
            var other=m.Tile(8,8);
            var expected=new int[m.Tiles.Length];
            var actual=new int[m.Tiles.Length];
            foreach(var tile in m.Tiles)
            {
                forecast.Dose(other,tile);
                expected[tile.id]=forecast.Dose(target,tile);
            }
            Check(m.strikes.Count==0&&m.FalloutAt(target)==null&&m.WindAt(forecast.Impact)!=m.WindAt(m.Ticks),
                "Hover predicts impact wind without launching");
            var s=new MissileStrike(1,m.Bases[0].tile,target,true,m.Ticks);
            m.strikes.Add(s);
            Advance(m,s.Impact-m.Ticks);
            for(int age=0;age<MissileStrike.FalloutSeconds;age++)
            {
                foreach(var tile in m.Tiles)
                    if(m.FalloutAt(tile,out int level)!=null)actual[tile.id]+=MissileStrike.DoseRate(level);
                Advance(m,Battle.Hz);
            }
            bool drift=false;
            foreach(var tile in m.Tiles)
            {
                Check(expected[tile.id]==actual[tile.id],"Preview matches every live fallout hex");
                drift|=actual[tile.id]>0&&tile.Distance(target)>MissileStrike.Radius(true);
            }
            Check(drift,"Preview includes downwind plume");
        }

        static void FalloutWind()
        {
            StrategyMatch Forecast(WeatherMode weather)
            {
                var m=Empty();
                m.TurretsEnabled=false;
                m.SetConditions(weather,Daylight.Day);
                m.strikes.Add(new MissileStrike(1,m.Bases[0].tile,m.Tile(10,8),true,0));
                Advance(m,m.strikes[0].Impact);
                return m;
            }
            var strong=Forecast(WeatherMode.Thunderstorm);
            var weak=Forecast(WeatherMode.Fog);
            var center=strong.Tile(10,8);
            var downwind=strong.Tile(11,5);
            var upwind=strong.Tile(8,11);
            Check(strong.FalloutAt(downwind)==null&&strong.FalloutAt(upwind)==null,"Initial plume radius");
            var stranded=strong.TestSpawn(center,1,Kind.Tank);
            center.neighbors=Array.Empty<int>();
            var sentry=strong.TestSpawn(downwind,2,Kind.Heli);
            strong.HoldPosition(sentry);
            strong.SetHoldFire(sentry,true);
            var first=strong.WindAt(strong.Ticks);
            strong.Tick();
            Check(sentry.next!=null&&strong.FalloutAt(sentry.next)==null&&strong.FalloutAt(downwind)==null,
                "Evacuate ahead of drifting plume through clear hexes");
            Advance(strong,9*Battle.Hz-1);
            Advance(weak,9*Battle.Hz);
            Check(strong.WindAt(strong.Ticks).q!=first.q&&strong.FalloutAt(downwind)!=null&&
                weak.FalloutAt(weak.Tile(11,5))==null&&strong.FalloutAt(upwind)==null,
                "Wind turns and carries radiation farther in a storm");
            Check(strong.FalloutAt(sentry.Location)==null&&sentry.hp==sentry.Spec.hp,"Escape advancing radiation");
            strong.FalloutAt(center,out int level);
            int hp=stranded.hp;
            Advance(strong,Battle.Hz);
            int firstDose=hp-stranded.hp;
            Advance(strong,15*Battle.Hz);
            strong.FalloutAt(center,out int faded);
            hp=stranded.hp;
            Advance(strong,Battle.Hz);
            Check(faded>0&&faded<level&&hp>stranded.hp&&hp-stranded.hp<firstDose&&
                strong.ClearanceSeconds(center)==4&&strong.FalloutAt(upwind)==null,
                "Concentration and actual damage fall together");
            Advance(strong,5*Battle.Hz);
            foreach(var tile in strong.Tiles)Check(strong.FalloutAt(tile)==null,"Plume cleared");
        }

        static void FalloutNavigation()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            m.SetConditions(WeatherMode.Clear,Daylight.Day);
            foreach(var tile in m.Tiles)if(!tile.sea)tile.SetTerrain(GroundType.Road);
            var center=m.Tile(10,8);
            var strike=new MissileStrike(2,m.Bases[4].tile,center,true,0);
            m.strikes.Add(strike);
            Advance(m,strike.Impact-1);
            var west=m.Tile(7,8);
            var east=m.Tile(13,8);
            var tank=m.TestSpawn(west,1,Kind.Tank);
            Check(m.Order(tank,east,attackMove:true)&&m.Order(tank,center,append:true),"Orders before fallout");
            tank.next=m.Tile(8,8);
            tank.elapsed=8;
            m.Tick();
            Check(tank.next==west&&tank.Location==west&&tank.elapsed>0&&tank.QueuedCount==1,
                "Reverse an inbound hop on detonation without losing orders");
            var path=new List<StrategyTile>();
            Check(m.Preview(tank,east,null,path)&&path.Count>west.Distance(east)&&
                path.TrueForAll(t=>m.FalloutAt(t)==null),"Preview the safe detour");
            var plane=m.TestSpawn(east,1,Kind.Heli);
            Check(m.Order(plane,west,patrol:true),"Patrol around fallout");
            bool crossed=false,returned=false;
            while(m.Ticks<strike.FalloutEnd-1&&!m.Finished)
            {
                m.Tick();
                Check(m.FalloutAt(tank.Location)==null&&m.FalloutAt(plane.Location)==null,
                    "No exposure during attack move or patrol");
                crossed|=tank.tile==east;
                returned|=plane.tile==west;
            }
            Check(crossed&&returned&&tank.goal==center&&tank.next==null&&plane.Patrolling,
                "Wait at safe waypoint for a blocked queued destination");
            m.Tick();
            Check(tank.next!=null&&tank.next.Distance(center)<east.Distance(center),"Resume when fallout expires");

            var ai=new StrategyMatch();
            ai.Units.Clear();
            ai.TurretsEnabled=false;
            ai.SetConditions(WeatherMode.Clear,Daylight.Day);
            center=ai.Tile(10,8);
            strike=new MissileStrike(1,ai.Bases[0].tile,center,true,0);
            ai.strikes.Add(strike);
            Advance(ai,strike.Impact);
            var defender=ai.TestSpawn(center,2,Kind.Tank);
            ai.HoldPosition(defender);
            var builder=ai.TestSpawn(ai.Tile(9,8),1,Kind.Infantry);
            builder.tile.SetTerrain(GroundType.Plain);
            builder.building=Fortification.Bunker;
            builder.finishBuild=ai.Ticks+StrategyMatch.BuildTicks(builder.building);
            ai.Tick();
            Check(defender.next!=null&&defender.fireOrigin==center&&builder.pausedBuild==Fortification.Bunker,
                "Enemy garrison and manual construction crew both evacuate");
            Advance(ai,14*Battle.Hz);
            Check(defender.hp>0&&builder.hp>0&&ai.FalloutAt(defender.Location)==null&&
                ai.FalloutAt(builder.Location)==null,"Both sides reach safe hexes");
        }

        internal static void MissileCombat()
        {
            FalloutCombat();
            IncomingFallout();
            NormalEvacuationSpeed();
            FalloutPreview();
            FalloutWind();
            FalloutNavigation();
            var m=Empty();
            var site=m.Bases[1];
            site.tier=3;site.gold=600;
            m.TurretsEnabled=false;
            m.Tick();
            var target=m.Tile(5,10);
            Check(!m.LaunchStrike(site,target,1,true)&&!m.LaunchStrike(site,target,2,false)&&
                !m.LaunchStrike(site,m.Bases[4].tile,1,false)&&site.gold==600,"strike tier, ownership and fog");
            site.gold=299;
            Check(!m.LaunchStrike(site,target,1,false)&&site.gold==299,"strike funding");
            site.gold=300;
            Check(m.LaunchStrike(site,target,1,false)&&site.gold==0,"ballistic launch");
            var other=m.Bases[0];
            other.tier=4;other.gold=600;
            Check(!m.LaunchStrike(other,target,1,true)&&other.gold==600,"shared cooldown");
            var direct=m.TestSpawn(target,2,Kind.Tank);
            var nearby=m.TestSpawn(m.Tile(6,10),2,Kind.Tank);
            var moved=m.TestSpawn(m.Tile(8,10),2,Kind.Tank);
            Advance(m,5*Battle.Hz-1);
            Check(direct.hp==300,"warning before impact");
            m.Tick();
            Check(direct.hp==60&&nearby.hp==210&&moved.hp==300&&m.FalloutAt(target)==null,"ballistic falloff");
            Advance(m,55*Battle.Hz);
            Check(m.StrikeWait(1)==0,"cooldown expires");

            m=Empty();
            site=m.Bases[1];site.tier=4;site.gold=700;
            var enemy=m.Bases[5];
            m.TurretsEnabled=false;
            var scout=m.TestSpawn(enemy.tile,1,Kind.Heli);
            m.SetHoldFire(scout,true);
            m.Tick();
            Check(m.LaunchStrike(site,enemy.tile,1,true)&&site.gold==100,"tactical launch");
            Advance(m,8*Battle.Hz-1);
            var ally=m.TestSpawn(m.Tile(18,10),1,Kind.Tank);
            var edge=m.TestSpawn(m.Tile(17,10),2,Kind.Tank);
            var outside=m.TestSpawn(m.Tile(16,10),2,Kind.Tank);
            var squad=m.TestSpawn(enemy.tile,2,Kind.Infantry);
            foreach(var u in m.Units)m.SetHoldFire(u,true);
            edge.tile.SetTerrain(GroundType.Plain);
            edge.tile.SetFort(Fortification.Trench);
            m.Tick();
            Check(enemy.HP==0&&enemy.team==2&&m.Kills==1&&scout.hp==185,"breach without capture or air damage");
            Check(ally.hp==20&&edge.hp==180&&outside.hp==300&&edge.tile.fort==Fortification.Crater,
                "tactical blast, friendly fire and cover");
        }

        internal static void WeatherCombat()
        {
            var m=Empty();
            foreach(var tile in m.Tiles)if(!tile.sea)tile.SetTerrain(GroundType.Plain);
            var tank=m.TestSpawn(m.Tile(9,8),1,Kind.Tank);
            var enemy=m.TestSpawn(m.Tile(12,8),2,Kind.Tank);
            m.SetConditions(WeatherMode.Clear,Daylight.Day);
            Check(m.Spotted(enemy)&&StrategyMatch.Sight(tank)==3&&tank.Duration==60,"daytime baseline");
            m.SetConditions(WeatherMode.Fog,Daylight.Night);
            Check(!m.Spotted(enemy)&&StrategyMatch.Sight(tank)==1&&m.BaseSight(2)==2,"fog and night visibility");
            tank.tile.SetTerrain(GroundType.Hill);
            m.RefreshVision();
            Check(StrategyMatch.Sight(tank)==3&&m.Spotted(enemy),"scouting from high ground");
            tank.tile.SetTerrain(GroundType.Plain);
            m.Units.Remove(enemy);
            m.SetConditions(WeatherMode.Clear,Daylight.Day);
            var goal=m.Tile(10,8);
            Check(m.Order(tank,goal),"weather march");
            Advance(m,21);
            float progress=tank.progress;
            m.SetConditions(WeatherMode.Thunderstorm,Daylight.Night);
            Check(tank.Duration==83&&Math.Abs(progress-tank.progress)<.01f&&tank.Location!=goal,"storm mid-hop");
            Advance(m,tank.Duration-tank.elapsed-1);
            Check(tank.tile!=goal&&tank.Location==goal,"slow approach");
            m.Tick();
            Check(tank.tile==goal,"weather ETA");

            var battle=Empty();
            var gun=battle.TestSpawn(battle.Tile(9,8),1,Kind.Artillery);
            var victim=battle.TestSpawn(battle.Tile(11,8),2,Kind.Tank);
            var flank=battle.TestSpawn(battle.Tile(12,8),2,Kind.Tank);
            battle.TestSpawn(victim.tile,1,Kind.Heli).fireMode=FireMode.Hold;
            victim.fireMode=flank.fireMode=FireMode.Hold;
            victim.tile.SetTerrain(GroundType.Forest);
            battle.SetConditions(WeatherMode.Thunderstorm,Daylight.Night);
            int shot=1;
            while(shot<100&&!battle.WeatherMiss(gun.id,shot,victim.id))shot++;
            gun.shots=shot-1;
            gun.focus=victim;
            gun.goal=victim.tile;
            battle.Tick();
            Check(gun.missed&&gun.lastVictim==victim&&victim.hp==victim.Spec.hp&&flank.hp==flank.Spec.hp&&
                battle.Woods.cells.Count==0,"weather miss cancels shell");
            battle.SetConditions(WeatherMode.Clear,Daylight.Day);
            gun.ready=0;
            battle.Tick();
            Check(!gun.missed&&victim.hp<victim.Spec.hp&&flank.hp<flank.Spec.hp,"clear shell and splash");
            var automatic=Empty();
            Advance(automatic,FieldConditions.LightTicks-FieldConditions.LightFade/2-1);
            Check(automatic.Conditions.TimeOfDay==Daylight.Day,"before sunset");
            automatic.Tick();
            Check(automatic.Conditions.TimeOfDay==Daylight.Sunset,"sunset midpoint");
            Advance(automatic,FieldConditions.FrontTicks-FieldConditions.FrontFade/2-automatic.Ticks);
            Check(automatic.Conditions.Weather==WeatherMode.Rain,"rain midpoint");
            automatic.ConfigureWeather(false);
            Check(automatic.Conditions.Speed==100&&automatic.Conditions.Accuracy==100,"legacy weather");
        }

        static void FireAmbushReturn()
        {
            foreach(int team in new[]{1,2})
            foreach(bool automatic in new[]{false,true})
            foreach(int distance in new[]{1,2})
            {
                var m=StrategyMatch.CreateSurvival(4,team,0);
                m.TurretsEnabled=false;
                foreach(var t in m.Tiles)if(!t.sea)t.SetTerrain(GroundType.Plain);
                var woods=m.Tile(11,12);
                woods.SetTerrain(GroundType.Forest);
                var guard=new StrategyUnit{id=100,team=team,kind=Kind.Infantry,tile=woods,hp=Rules.Get(Kind.Infantry).hp};
                m.Units.Add(guard);
                m.RefreshVision();
                Check(m.SetAmbush(guard,true,automatic),"initial forest order");
                m.TestWreck(Kind.AA,m.Tile(12,12),3-team);
                m.Tick();
                Check(guard.next!=null&&!guard.Ambushing,"leave forest without attacking in ambush");
                for(int i=0;i<15*Battle.Hz&&guard.next!=woods;i++)m.Tick();
                Check(guard.next==woods,"return to watched post");
                var observer=new StrategyUnit{id=101,team=3-team,kind=Kind.Tank,tile=m.Tile(11+distance,12),
                    hp=Rules.Get(Kind.Tank).hp,fireMode=FireMode.Hold};
                m.Units.Add(observer);
                // The observer is in position before the guard finishes the return hop.
                guard.ready=m.Ticks+guard.Duration-guard.elapsed;
                Advance(m,guard.Duration-guard.elapsed);
                Check(guard.tile==woods&&guard.next==null&&!guard.Ambushing&&guard.ambushTick<0&&
                    guard.lastVictim==observer&&guard.lastShotTick==m.Ticks&&
                    observer.hp==observer.Spec.hp-guard.Spec.damage,"ordinary attack on arrival");
                Advance(m,guard.ready-m.Ticks);
                Check(guard.lastShotTick==m.Ticks&&observer.hp==observer.Spec.hp-2*guard.Spec.damage,
                    "sustained normal fire at the returned post");
                observer.tile=m.Tile(14,12);
                Advance(m,StrategyMatch.ExposureSeconds*Battle.Hz-1);
                Check(!guard.Ambushing&&observer.hp==observer.Spec.hp-2*guard.Spec.damage,"wait through firing exposure");
                m.Tick();
                Check(guard.Ambushing&&guard.AutoAmbush==automatic&&guard.fireOrigin==null,"restore original ambush mode");
                int hp=observer.hp;
                observer.tile=m.Tile(13,12);
                m.Tick();
                Check(guard.ambushTick==m.Ticks&&observer.hp==hp-2*guard.Spec.damage&&guard.Rearming==automatic,
                    "restored ambush volley and follow-up mode");

                m.Units.Remove(observer);
                Advance(m,6*Battle.Hz);
                if(!guard.Ambushing)Check(m.SetAmbush(guard,true,automatic),"rearm for manual override");
                m.TestWreck(Kind.AA,m.Tile(12,12),team);
                Advance(m,4*Battle.Hz);
                m.HoldPosition(guard);
                var refuge=guard.tile;
                Advance(m,12*Battle.Hz);
                Check(refuge!=woods&&guard.tile==refuge&&!guard.Ambushing&&!guard.ambushAfterFire.HasValue,
                    "new order cancels return and ambush");
            }
        }

        static void EscapeWrecks()
        {
            foreach(int team in new[]{1,2})
            foreach(bool naval in new[]{false,true})
            {
                var m=StrategyMatch.CreateSurvival(4,team,0);
                m.TurretsEnabled=false;
                if(!naval)foreach(var t in m.Tiles)if(!t.sea)t.SetTerrain(GroundType.Plain);
                int x=naval?10:12,y=naval?0:12;
                var center=m.Tile(x,y);
                var start=m.Tile(x-1,y);
                var u=new StrategyUnit{id=100,team=team,kind=naval?Kind.Boat:Kind.Tank,tile=start};
                u.hp=u.Spec.hp;
                m.Units.Add(u);
                m.HoldPosition(u);
                m.TestWreck(naval?Kind.Boat:Kind.AA,center,3-team);
                m.Tick();
                Check(u.next!=null&&u.next.Distance(center)>1,"held unit escapes "+u.kind);
                Advance(m,u.Duration);
                Check(u.tile.Distance(center)>1&&u.next==null&&u.HoldingPosition,"hold at refuge "+u.kind);
                m.TestWreck(naval?Kind.Boat:Kind.AA,u.tile,team);
                m.Tick();
                Check(u.next!=null&&u.fireOrigin==start,"second escape keeps first post");
                Advance(m,6*Battle.Hz);
                Check(u.tile!=start&&u.fireOrigin==start,"second fire delays return");
                Advance(m,12*Battle.Hz);
                Check(u.tile==start&&u.next==null&&u.HoldingPosition&&u.fireOrigin==null,"return to original post");
                m.TestWreck(naval?Kind.Boat:Kind.AA,center,team);
                Advance(m,3*Battle.Hz);
                var alternate=m.Tile(x-3,y);
                Check(m.Order(u,alternate)&&u.fireOrigin==null&&u.goal==alternate,"manual override");
                Advance(m,12*Battle.Hz);
                Check(u.tile==alternate&&u.next==null,"new order cancels automatic return");
            }
        }

        static void WreckRoutes()
        {
            foreach(int team in new[]{1,2})
            foreach(bool naval in new[]{false,true})
            {
                var m=StrategyMatch.CreateSurvival(4,team,0);
                m.TurretsEnabled=false;
                if(!naval)foreach(var t in m.Tiles)if(!t.sea)t.SetTerrain(GroundType.Plain);
                int x=naval?10:12,y=naval?0:12;
                var start=m.Tile(x-2,y);
                var wreck=m.Tile(x,y);
                var goal=m.Tile(x+2,y);
                var mover=new StrategyUnit{id=1,team=team,kind=naval?Kind.Boat:Kind.Tank,tile=start};
                mover.hp=mover.Spec.hp;
                m.Units.Add(mover);
                m.RefreshVision();
                var path=new System.Collections.Generic.List<StrategyTile>();
                Check(m.Preview(mover,goal,null,path)&&path.Count==4,"direct before fire");
                m.TestFire(naval?Kind.Boat:Kind.AA,wreck,3-team);
                Check(m.Preview(mover,wreck,null,path)&&path[path.Count-1]==wreck,"burning destination stays reachable");
                Check(m.Preview(mover,goal,null,path)&&path[0].Distance(wreck)>1,"avoid fire on approach "+mover.kind);
                var first=path[0];
                var aircraft=new StrategyUnit{team=team,kind=Kind.Heli,tile=start,hp=100};
                Check(m.Preview(aircraft,goal,null,path)&&path.Count==4&&path.Contains(wreck),"air ignores fire");
                Check(m.Order(mover,goal),"order around fire");
                m.Tick();
                Check(mover.next==first,"preview matches movement");
                for(int t=0;t<30*Battle.Hz&&mover.tile!=goal;t++)m.Tick();
                Check(mover.tile==goal&&mover.hp==mover.Spec.hp,"arrive safely "+mover.kind);
                Check(m.Preview(mover,start,null,path)&&path.Count==4,"direct after fire");
            }
        }

        static void CancelRallySteps()
        {
            var m=Empty();
            var home=m.Bases[0];
            var other=m.Bases[1];
            var a=m.Tile(5,8);
            var b=m.Tile(9,8);
            var c=m.Tile(12,5);
            Check(!m.CancelLastRally(home,1)&&!m.CancelLastRally(null,1),"empty route");
            var leader=Recruit(m,Kind.Tank);
            m.SetRallyPoint(other,c,1,patrol:true);
            m.SetRallyPoint(home,a,1,patrol:true);
            m.SetRallyPoint(home,b,1,true,attackMove:true);
            m.SetRallyPoint(home,c,1,true,hold:true);
            m.SetRallyLeader(home,leader,1,true);
            var sent=Recruit(m,Kind.Heli);
            int gold=home.gold,built=home.built;
            Check(!m.CancelLastRally(home,2)&&home.RallyCount==4,"foreign cancellation");
            Check(m.CancelLastRally(home,1)&&home.RallyCount==3&&home.rallyUnit==null&&home.rallyHold&&home.rallyPoint==c,
                "remove escort and restore hold");
            Check(m.CancelLastRally(home,1)&&home.RallyCount==2&&!home.rallyHold&&home.rallyAttackMove&&home.rallyPoint==b,
                "remove hold and restore attack move");
            Check(m.CancelLastRally(home,1)&&home.RallyCount==1&&!home.rallyAttackMove&&home.rallyPatrol&&home.rallyPoint==a,
                "restore patrol");
            Check(sent.QueuedCount==3&&sent.pending.ToArray()[2].focus==leader&&home.gold==gold&&home.built==built&&
                other.rallyPatrol&&other.rallyPoint==c,"preserve deployed orders, funds and other bases");
            var next=Recruit(m,Kind.Heli);
            Check(next.Patrolling&&next.goal==a&&next.QueuedCount==0,"new recruit inherits shortened route");
            m.SetAttackRally(home,m.Bases[4],null,1,true);
            Check(home.attackRally&&m.CancelLastRally(home,1)&&!home.attackRally&&home.rallyPatrol,"remove siege");
            Check(m.CancelLastRally(home,1)&&home.RallyCount==0&&!home.rallyPatrol&&home.rallyPoint==null&&
                !m.CancelLastRally(home,1)&&next.Patrolling,"remove final order exactly once");
            Check(Recruit(m,Kind.Infantry).goal==null,"no rally after final cancellation");
            Check(!m.ClearRallyQueue(home,1)&&!m.ClearRallyQueue(null,1),"no first rally");
            m.SetRallyLeader(home,leader,1);
            Check(!m.ClearRallyQueue(home,1)&&home.rallyLeader==leader,"keep sole escort");
            m.SetAttackRally(home,m.Bases[4],null,1);
            Check(!m.ClearRallyQueue(home,1)&&home.attackRally&&home.rallyPoint==m.Bases[4].tile,"keep sole attack");
            m.SetRallyPoint(home,a,1,hold:true);
            m.SetRallyPoint(home,b,1,true,patrol:true);
            m.SetRallyPoint(home,c,1,true,attackMove:true);
            m.SetRallyLeader(home,leader,1,true);
            var dispatched=Recruit(m,Kind.Heli);
            gold=home.gold;built=home.built;
            Check(!m.ClearRallyQueue(home,2)&&home.RallyCount==4,"protected base");
            Check(m.ClearRallyQueue(home,1)&&home.RallyCount==1&&home.rallyPoint==a&&home.rallyHold&&
                home.rallyUnit==null&&!home.attackRally&&!home.rallyAttackMove&&!home.rallyPatrol&&
                !m.ClearRallyQueue(home,1),"restore first order once");
            Check(dispatched.QueuedCount==3&&dispatched.pending.ToArray()[2].focus==leader&&
                home.gold==gold&&home.built==built&&other.rallyPoint==c&&other.rallyPatrol,"existing orders unchanged");
            var defender=Recruit(m,Kind.Heli);
            Check(defender.HoldOnArrival&&defender.goal==a&&defender.QueuedCount==0,"first hold inherited");
            Check(m.SetRallyPoint(home,b,1,true,attackMove:true)&&m.CancelLastRally(home,1)&&home.rallyHold&&
                home.rallyPoint==a&&home.RallyCount==1,"append and undo after Ctrl+S");
        }

        static void ProductionHold()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            var home=m.Bases[0];
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int x=2;x<=14;x++)At(x).SetTerrain(GroundType.Plain);
            int funds=home.gold;
            Check(!m.SetRallyPoint(home,At(7),2,hold:true)&&!m.SetRallyPoint(home,At(7),1,patrol:true,hold:true)&&
                !m.SetRallyPoint(home,At(7),1,attackMove:true,hold:true),"reject invalid hold");
            Check(m.SetRallyPoint(home,At(7),1,hold:true)&&home.rallyHold&&home.gold==funds&&home.built==0,"free hold destination");
            var tank=Recruit(m,Kind.Tank);
            Check(tank.HoldOnArrival&&!tank.HoldingPosition&&tank.goal==At(7)&&tank.focus==null,"move before holding");
            m.SetRallyPoint(home,home.tile,1);
            Check(!home.rallyHold&&home.RallyCount==0&&tank.HoldOnArrival,"independent hold order");
            void Arrive(StrategyUnit u,StrategyTile dest)
            {
                for(int i=0;i<90*Battle.Hz&&!u.HoldingPosition;i++)m.Tick();
                Check(u.HoldingPosition&&u.tile==dest&&!u.HoldOnArrival&&u.next==null&&u.goal==null&&u.QueuedCount==0,
                    "hold after reaching destination");
            }
            Arrive(tank,At(7));
            var enemy=Recruit(m,Kind.Tank,2);
            m.SetHoldFire(enemy,true);
            enemy.tile=At(10);
            Advance(m,2*Battle.Hz);
            Check(tank.shots==0&&tank.tile==At(7),"ignore beyond range");
            enemy.tile=At(9);
            m.Tick();
            Check(tank.shots==1&&tank.target==enemy,"defend at maximum range");
            enemy.tile=At(10);
            Advance(m,4*Battle.Hz);
            Check(tank.HoldingPosition&&tank.next==null&&tank.tile==At(7)&&tank.shots==1&&tank.target==null,"no pursuit");
            enemy.tile=At(9);
            m.Tick();
            Check(tank.shots==2&&tank.tile==At(7),"resume when target returns");
            m.Disband(new(){tank});
            m.SetRallyPoint(home,At(4),1,attackMove:true);
            m.SetRallyPoint(home,At(6),1,true,hold:true);
            var medic=Recruit(m,Kind.Medic);
            Check(!medic.HoldOnArrival&&medic.goal==At(4)&&medic.pending.Peek().rally==RallyStep.Hold,"queued hold");
            Arrive(medic,At(6));
            m.SetRallyPoint(home,At(7),1,hold:true);
            var other=Recruit(m,Kind.Heli);
            Check(m.Order(other,At(3))&&!other.HoldOnArrival,"move overrides pending hold");
            Advance(m,45*Battle.Hz);
            Check(!other.HoldingPosition&&other.tile==At(3),"no stale hold");
            home.ResetDefense();
            Check(!home.rallyHold&&home.rallyPoint==null,"hold reset on ownership change");
        }

        static void ProductionPatrol()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            var home=m.Bases[0];
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int x=2;x<=13;x++)At(x).SetTerrain(GroundType.Plain);
            int gold=home.gold;
            Check(!m.SetRallyPoint(home,At(8),2,patrol:true)&&!m.SetRallyPoint(home,At(8),1,attackMove:true,patrol:true),
                "reject foreign or ambiguous patrol");
            Check(m.SetRallyPoint(home,At(8),1,patrol:true)&&home.gold==gold&&home.built==0,"free patrol");
            var solo=Recruit(m,Kind.Tank);
            Check(solo.Patrolling&&solo.patrolRoute.Count==2&&solo.patrolRoute[0]==solo.tile&&solo.goal==At(8),"patrol from spawn");
            Check(m.SetRallyPoint(home,At(10),1,true,patrol:true)&&m.SetRallyPoint(home,At(12),1,true,patrol:true)&&
                home.RallyCount==3&&solo.patrolRoute.Count==2,"extend future patrols only");
            m.Disband(new(){solo});
            var tank=Recruit(m,Kind.Tank);
            var start=tank.tile;
            Check(tank.patrolRoute.Count==4&&tank.patrolRoute[0]==start&&tank.QueuedCount==0,"copy patrol");
            m.SetRallyPoint(home,home.tile,1);
            Check(!home.rallyPatrol&&home.RallyCount==0,"clear patrol");
            tank.tile=At(4);
            var enemy=Recruit(m,Kind.Infantry,2);
            enemy.tile=At(6);
            m.SetHoldFire(enemy,true);
            m.Tick();
            Check(tank.shots>0&&tank.lastVictim==enemy&&tank.goal==At(8),"production patrol engages");
            foreach(var stop in new[]{At(8),At(10),At(12),start,At(8)})
            {
                Check(tank.Patrolling&&tank.goal==stop,"next production patrol leg");
                for(int i=0;i<90*Battle.Hz&&tank.goal==stop;i++)m.Tick();
                Check(tank.tile==stop&&tank.goal!=stop&&enemy.hp<=0,"resume and repeat production patrol");
            }
            m.Disband(new(){tank});
            m.SetRallyPoint(home,At(5),1);
            m.SetRallyPoint(home,At(7),1,true,patrol:true);
            m.SetRallyPoint(home,At(9),1,true,patrol:true);
            var scout=Recruit(m,Kind.Heli);
            Check(!scout.Patrolling&&scout.QueuedCount==2,"move before patrol");
            for(int i=0;i<60*Battle.Hz&&!scout.Patrolling;i++)m.Tick();
            Check(scout.Patrolling&&scout.patrolRoute.Count==3&&scout.patrolRoute[0]==At(5)&&scout.goal==At(7),
                "patrol from staging point");
            m.SetRallyPoint(home,At(11),1,true,attackMove:true);
            var next=Recruit(m,Kind.Heli);
            for(int i=0;i<90*Battle.Hz&&!next.AttackMoving;i++)m.Tick();
            Check(next.AttackMoving&&next.tile==At(9)&&next.goal==At(11)&&scout.Patrolling,"visit both stops before attack move");
        }

        static void ProductionAttackMove()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            var home=m.Bases[0];
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int x=2;x<=13;x++)At(x).SetTerrain(GroundType.Plain);
            int funds=home.gold;
            Check(m.SetRallyPoint(home,At(8),1,attackMove:true)&&home.rallyAttackMove&&!home.attackRally&&
                home.gold==funds&&home.built==0,"arm free production attack move");
            Check(m.SetRallyPoint(home,At(10),1,true)&&m.SetRallyPoint(home,At(12),1,true,true)&&
                home.rallyWaypoints[0]==(At(8),true,false,false)&&home.rallyWaypoints[1]==(At(10),false,false,false),"mixed rally modes");
            var tank=Recruit(m,Kind.Tank);
            tank.tile=At(4);
            Check(tank.AttackMoving&&tank.goal==At(8)&&tank.focus==null&&tank.QueuedCount==2&&
                !tank.pending.Peek().attackMove&&tank.pending.ToArray()[1].attackMove,"copy every mode");
            var enemy=Recruit(m,Kind.Infantry,2);
            enemy.tile=At(6);
            m.SetHoldFire(enemy,true);
            m.SetRallyPoint(home,home.tile,1);
            m.Tick();
            Check(tank.next==null&&tank.lastVictim==enemy&&tank.goal==At(8)&&tank.QueuedCount==2,"engage before first stop");
            for(int i=0;i<60*Battle.Hz&&tank.goal==At(8);i++)m.Tick();
            Check(enemy.hp<=0&&tank.tile==At(8)&&tank.goal==At(10)&&!tank.AttackMoving,"resume into move");
            for(int i=0;i<45*Battle.Hz&&tank.goal==At(10);i++)m.Tick();
            Check(tank.tile==At(10)&&tank.goal==At(12)&&tank.AttackMoving,"resume attack move");
            Advance(m,30*Battle.Hz);
            Check(tank.tile==At(12)&&tank.goal==null&&!tank.AttackMoving,"complete production attack move");
            m.SetRallyPoint(home,At(5),1,attackMove:true);
            m.SetRallyPoint(home,At(7),1,true,true);
            var medic=Recruit(m,Kind.Medic);
            Check(!medic.AttackMoving&&medic.goal==At(5)&&!medic.pending.Peek().attackMove,"support follows route");
            m.SetRallyLeader(home,tank,1,true);
            var guard=Recruit(m,Kind.Heli);
            Check(guard.AttackMoving&&guard.QueuedCount==2&&guard.pending.Peek().attackMove&&
                guard.pending.ToArray()[1].focus==tank,"attack move then escort");
            Advance(m,90*Battle.Hz);
            Check(guard.Escorting&&!guard.AttackMoving&&guard.focus==tank,"transition into escort");
            m.Disband(new(){tank});
            Check(home.rallyAttackMove&&home.rallyPoint==At(7)&&home.RallyCount==2,"restore previous mode");
            Check(m.SetRallyPoint(home,At(7),1,true)&&!home.rallyAttackMove&&home.RallyCount==2,"change last mode in place");
            Check(m.SetRallyPoint(home,At(9),1)&&!home.rallyAttackMove&&home.RallyCount==1,"plain rally replaces modes");
        }

        static void RallyRoutes()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            var home=m.Bases[0];
            var a=m.Tile(6,7);
            var b=m.Tile(7,8);
            var c=m.Tile(9,8);
            void Stops()
            {
                Check(m.SetRallyPoint(home,a,1)&&m.SetRallyPoint(home,b,1,true)&&
                    m.SetRallyPoint(home,b,1,true)&&home.RallyCount==2,"append distinct rally stops");
            }
            void Reach(StrategyUnit u,StrategyTile stop)
            {
                for(int i=0;i<90*Battle.Hz&&u.tile!=stop;i++)m.Tick();
                Check(u.tile==stop,"visit rally stop "+stop.id);
            }
            Stops();
            Check(m.SetRallyPoint(home,c,1,true)&&home.RallyCount==3,"three rally stops");
            var first=Recruit(m,Kind.Tank);
            var next=Recruit(m,Kind.Infantry);
            Check(first.goal==a&&first.QueuedCount==2&&first.pending.Peek().dest==b&&
                next.goal==a&&next.QueuedCount==2,"copy route for every recruit");
            m.Halt(next);
            m.SetRallyPoint(home,home.tile,1);
            Check(home.RallyCount==0&&first.QueuedCount==2&&next.QueuedCount==0,"independent routes");
            Reach(first,a);
            Check(first.goal==b&&first.QueuedCount==1,"second stop");
            Reach(first,b);
            Check(first.goal==c&&first.QueuedCount==0,"third stop");
            Reach(first,c);
            Stops();
            m.SetRallyLeader(home,first,1,true);
            var guard=Recruit(m,Kind.Heli);
            Check(guard.focus==null&&guard.QueuedCount==2&&m.Order(first,m.Tile(10,9)),"defer escort");
            Reach(guard,a);
            Check(guard.focus==null&&guard.goal==b,"escort waits for last waypoint");
            Reach(guard,b);
            Check(guard.Escorting&&guard.focus==first&&guard.goal==first.Location,"escort moving leader");
            var enemy=Recruit(m,Kind.Tank,2);
            enemy.tile=c;
            m.SetHoldFire(first,true);
            m.SetHoldFire(guard,true);
            m.SetHoldFire(enemy,true);
            m.RefreshVision();
            Check(m.SetAttackRally(home,null,enemy,1,true)&&home.RallyCount==3,"replace final escort");
            var hunter=Recruit(m,Kind.Tank);
            Check(hunter.focus==null&&hunter.QueuedCount==2,"defer attack");
            enemy.tile=m.Tile(10,8);
            Reach(hunter,a);
            Reach(hunter,b);
            Check(hunter.focus==enemy&&hunter.goal==enemy.Location,"attack current target after waypoints");
            Advance(m,30*Battle.Hz);
            Check(enemy.hp==0&&home.RallyCount==2&&home.rallyPoint==b,"keep stops when target dies");
            Check(m.SetAttackRally(home,m.Bases[4],null,1,true),"append hostile base");
            var siege=Recruit(m,Kind.Infantry);
            Reach(siege,a);
            Reach(siege,b);
            Check(siege.goal==m.Bases[4].tile&&siege.QueuedCount==0,"attack base after stops");
            m.SetRallyPoint(home,a,1);
            for(int i=1;i<StrategyUnit.QueueLimit;i++)Check(m.SetRallyPoint(home,i%2==1?b:a,1,true),"fill route");
            Check(!m.SetRallyLeader(home,first,1,true)&&home.RallyCount==StrategyUnit.QueueLimit,"bounded rally route");
            home.ResetDefense();
            Check(home.RallyCount==0,"reset route on capture");
        }

        static void AttackRally()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            var home=m.Bases[0];
            var enemy=Recruit(m,Kind.Tank,2);
            var scout=Recruit(m,Kind.Heli);
            scout.tile=m.Tile(7,8);
            m.SetHoldFire(scout,true);
            m.SetHoldFire(enemy,true);
            m.RefreshVision();
            Check(!m.SetAttackRally(home,null,enemy,1)&&!m.SetAttackRally(home,null,scout,1)&&
                !m.SetAttackRally(home,m.Bases[1],null,1)&&!m.SetAttackRally(home,m.Bases[2],null,1)&&
                !m.SetAttackRally(home,m.Bases[4],null,2),"reject hidden, allied, neutral and foreign commands");
            enemy.tile=scout.tile;
            m.RefreshVision();
            int gold=home.gold,built=home.built;
            Check(m.SetAttackRally(home,null,enemy,1)&&home.attackRally&&home.rallyLeader==null&&
                home.gold==gold&&home.built==built,"free attack designation");
            var first=Recruit(m,Kind.Tank);
            Check(first.focus==enemy&&first.goal==enemy.tile&&!first.Escorting,"targeted production");
            enemy.tile=m.Tile(8,8);
            m.RefreshVision();
            var second=Recruit(m,Kind.Infantry);
            Check(first.goal==enemy.tile&&second.focus==enemy&&second.goal==enemy.tile&&home.rallyPoint==enemy.tile,
                "track visible target between purchases");
            Check(Recruit(m,Kind.AA).goal==null&&Recruit(m,Kind.Medic).focus==null,"no invalid attack orders");
            var direct=m.Dispatch(home,Kind.Infantry,m.Bases[1].tile,null);
            Check(direct!=null&&direct.focus==null&&direct.goal==m.Bases[1].tile&&home.rallyUnit==enemy,"direct override");
            var known=enemy.tile;
            enemy.tile=m.Bases[4].tile;
            m.RefreshVision();
            Check(home.rallyPoint==null&&!home.attackRally&&first.focus==null&&first.goal==known,"forget hidden target");
            enemy.tile=scout.tile;
            m.RefreshVision();
            Check(m.SetAttackRally(home,null,enemy,1),"reassign after visibility restored");
            var hunter=Recruit(m,Kind.Tank);
            Advance(m,60*Battle.Hz);
            Check(enemy.hp<=0&&home.rallyPoint==null&&hunter.focus==null&&first.shots+second.shots+hunter.shots>0,
                "attack and clear destroyed target");
            m=Empty();
            m.TurretsEnabled=false;
            home=m.Bases[0];
            var site=m.Bases[4];
            Check(m.SetAttackRally(home,site,null,1)&&home.attackRally&&home.rallyPoint==site.tile,"hostile base rally");
            var tank=Recruit(m,Kind.Tank);
            Check(tank.goal==site.tile&&tank.focus==null&&Recruit(m,Kind.AA).goal==null,"siege orders");
            var foot=Recruit(m,Kind.Infantry);
            Advance(m,180*Battle.Hz);
            Check(tank.shots>0&&site.team==1&&home.rallyPoint==null&&!home.attackRally&&foot.tile==site.tile,
                "siege and clear after occupation");
        }

        static void LeaderRally()
        {
            var m=Empty();
            var home=m.Bases[0];
            var lead=Recruit(m,Kind.Infantry);
            var enemy=Recruit(m,Kind.Tank,2);
            var dest=m.Tile(7,8);
            Check(m.Order(lead,dest)&&m.SetRallyPoint(home,dest,1)&&m.SetRallyLeader(home,lead,1),"assign leader");
            Check(!m.SetRallyLeader(home,enemy,1)&&!m.SetRallyLeader(home,enemy,2)&&
                !m.SetRallyLeader(home,null,1)&&home.rallyLeader==lead&&lead.goal==dest,"reject invalid leaders");
            var tank=Recruit(m,Kind.Tank);
            var medic=Recruit(m,Kind.Medic);
            var repair=Recruit(m,Kind.Repair);
            Check(tank.Escorting&&tank.focus==lead&&medic.focus==lead&&repair.focus==lead,"guards and support");
            Advance(m,45*Battle.Hz);
            Check(lead.tile==dest&&home.rallyPoint==dest&&tank.tile.Distance(dest)<=1&&tank.focus==lead&&
                repair.tile.Distance(dest)<=1&&medic.tile.Distance(dest)<=1,"follow moving leader");
            lead.hp-=10;
            Advance(m,Battle.Hz);
            Check(lead.hp==lead.Spec.hp&&medic.focus==lead,"medic heals escorted infantry");
            var later=Recruit(m,Kind.Heli);
            Check(later.focus==lead&&later.goal==dest,"later recruits follow current location");
            var dispatch=m.Dispatch(home,Kind.Infantry,m.Bases[1].tile,null);
            Check(dispatch!=null&&dispatch.focus==null&&dispatch.goal==m.Bases[1].tile&&home.rallyLeader==lead,"dispatch overrides leader");
            Check(m.SetRallyPoint(home,m.Bases[1].tile,1)&&home.rallyLeader==null&&tank.focus==lead,"fixed point replaces leader");
            Check(m.SetRallyLeader(home,tank,1)&&later.focus==lead,"previous escorts keep orders");
            var guard=Recruit(m,Kind.Infantry);
            Check(guard.focus==tank,"change leader");
            m.Disband(new(){tank});
            Check(home.rallyPoint==null&&guard.goal==null&&guard.focus==null&&Recruit(m,Kind.Infantry).goal==null,"remove leader");
            m.SetRallyLeader(home,lead,1);
            lead.hp=0;
            m.Tick();
            Check(home.rallyPoint==null&&later.focus==null,"dead leader");
            m.SetRallyLeader(home,later,1);
            home.ResetDefense();
            Check(home.rallyLeader==null,"clear leader on capture");
        }

        static void ProductionRally()
        {
            var m=Empty();
            var home=m.Bases[0];
            var goal=m.Tile(7,8);
            int gold=home.gold;
            Check(!m.SetRallyPoint(home,goal,2)&&!m.SetRallyPoint(home,null,1),"rally ownership and destination");
            Check(m.SetRallyPoint(home,goal,1)&&home.gold==gold&&home.built==0,"set free rally");
            var tank=Recruit(m,Kind.Tank);
            Check(tank.goal==goal&&m.Bases[1].rallyPoint==null,"base-specific production rally");
            Check(m.SetRallyPoint(home,m.Tile(9,8),1)&&tank.goal==goal,"redirect future production only");
            var next=Recruit(m,Kind.Infantry);
            Check(next.goal==home.rallyPoint,"updated destination");
            var dispatch=m.Dispatch(home,Kind.Infantry,m.Bases[1].tile,null);
            Check(dispatch?.goal==m.Bases[1].tile&&home.rallyPoint==next.goal,"direct dispatch override");
            Check(m.SetRallyPoint(home,home.tile,1)&&Recruit(m,Kind.Tank).goal==null,"clear rally");
            Advance(m,60*Battle.Hz);
            Check(tank.tile==goal&&next.tile==m.Tile(9,8),"arrive at rally");
            m=Empty();
            home=m.Bases[0];
            goal=m.Tile(7,8);
            m.SetRallyPoint(home,goal,1);
            for(int i=0;i<StrategyMatch.TileCapacity;i++)Check(Recruit(m,Kind.Infantry).goal==goal,"fill rally");
            Check(Recruit(m,Kind.Infantry).goal?.Distance(goal)==1,"overflow beside rally");
            Check(Recruit(m,Kind.Heli).goal==goal,"air rally over full tile");
            m.SetRallyPoint(home,goal,1,patrol:true);
            m.SetRallyPoint(home,m.Tile(10,8),1,true,patrol:true);
            var patrol=Recruit(m,Kind.Tank);
            Check(patrol.Patrolling&&patrol.goal.Distance(goal)==1&&patrol.patrolRoute.Count==3&&
                patrol.patrolRoute[2]==m.Tile(10,8),"patrol around full stop without losing the next stop");
            home.ResetDefense();
            Check(home.rallyPoint==null&&!home.rallyPatrol&&home.RallyCount==0,"clear rally on ownership change");
        }

        static void Economy()
        {
            var m = Empty();
            var home = m.Bases[0];
            var inland = m.Bases[1];
            var away = m.Bases[4];
            home.gold = 398;
            inland.gold = 0;
            away.gold = 200;
            Advance(m, 19);
            Check(home.gold == 398 && inland.gold == 0 && away.gold == 200, "Early income");
            Advance(m, 1);
            Check(home.gold == 400 && inland.gold == 5 && away.gold == 205, "Local income and cap");
            Check(m.Produce(inland, Kind.Infantry, 1) == null && m.Produce(away, Kind.Tank, 1) == null,
                "Insufficient funds and ownership");
            inland.gold = 400;
            Check(m.Produce(inland, Kind.Frigate, 1) == null && m.Units.Count == 0 &&
                inland.gold == 400 && away.gold == 205, "Invalid deployment charged funds");
            Recruit(m, Kind.Tank);
            Check(inland.gold == 400 && away.gold == 205, "Purchase affected another base");
            while (m.Deployment(home,Kind.Tank) != null) Recruit(m,Kind.Tank);
            home.gold = 400;
            Check(m.Produce(home,Kind.Tank,1)==null && home.gold==400,"Blocked spawn charged funds");
            for (var kind = Kind.Infantry; kind < Kind.Count; kind++)
                if (Rules.Playable(kind)) Recruit(Empty(), kind);
        }

        static void Tiers()
        {
            var m=Empty();
            var port=m.Bases[0];
            var inland=m.Bases[1];
            Check(!m.Bases.Exists(b=>b.tier!=1)&&!m.Upgrade(port,2)&&!m.Upgrade(m.Bases[2],1),"Base ownership");
            port.held=1;
            Check(!m.Upgrade(port,1)&&port.gold==380,"Contested base");
            port.held=0;
            for(int level=1;level<=4;level++)
            {
                port.gold=400;
                Check(port.tier==level&&inland.tier==1&&inland.gold==360,"Independent base progression");
                for(Kind k=0;k<Kind.Count;k++)
                {
                    if(!Rules.Deployable(k))continue;
                    int need=Rules.Tier(k);
                    int cost=Rules.Get(k).cost;
                    for(int from=level;from<need;from++)cost+=60*from;
                    Check(need>=1&&need<=4&&(m.ProductionCheck(port,k,1,out _)==null)==(cost<=400)&&
                        port.gold==400&&!port.Upgrading,"Tier and price preview "+k);
                    if(need>level)
                        Check(m.Dispatch(port,k,m.Tile(6,7),null)==null&&m.Produce(port,k,1)==null&&
                              port.gold==400&&m.Units.Count==0,"No premature launch "+k);
                }
                if(level==4)break;
                port.gold=level*60-1;
                Check(!m.Upgrade(port,1)&&port.tier==level&&port.gold==level*60-1,"Unfunded upgrade");
                port.gold++;
                Check(m.Upgrade(port,1)&&port.gold==0&&port.tier==level,"Upgrade cost");
                int duration=3*(level+1)*Battle.Hz;
                Check(port.upgradeRemaining==duration&&port.UpgradeProgress==0,"Upgrade duration");
                for(int i=1;i<duration;i++)m.TickUpgrade(port);
                Check(port.tier==level&&port.upgradeRemaining==1,"No early upgrade");
                m.TickUpgrade(port);
                Check(port.tier==level+1&&!port.Upgrading,"Upgrade on final tick");
            }
            Check(!m.Upgrade(port,1)&&port.tier==4&&port.gold==400,"Tier cap");
            inland.tier=4;
            Check(m.Produce(inland,Kind.Frigate,1)==null,"T4 still needs port");
        }

        static void Turrets()
        {
            for(int team=1;team<=2;team++)
            for(int tier=1;tier<=4;tier++)
            {
                var m=Empty();
                var observer=Recruit(m,Kind.Heli,team);
                var tank=Recruit(m,Kind.Tank,3-team);
                tank.fireMode=observer.fireMode=FireMode.Hold;
                var hq=m.Bases[team==1?1:5];
                hq.tier=tier;
                int reach=StrategyBase.TurretRange(tier),damage=StrategyBase.TurretDamage(tier);
                StrategyTile At(int d)=>m.Tile(hq.tile.col+(team==1?d:-d),hq.tile.row);
                for(int i=1;i<=reach+1;i++)At(i).SetTerrain(GroundType.Plain);
                observer.tile=At(2);
                tank.tile=At(reach+1);
                int hp=tank.hp;
                m.Tick();
                Check(tank.hp==hp&&hq.turretTick<0,"do not fire outside range");
                tank.tile=At(reach);
                m.Tick();
                Check(hq.turretVictim==tank&&tank.hp==hp-damage&&reach==tier+1&&damage==6*(tier+1),
                    $"T{tier} turret team {team}");
                Advance(m,StrategyBase.TurretInterval-1);
                Check(tank.hp==hp-damage,"turret cooldown");
                m.Tick();
                Check(tank.hp==hp-2*damage,"turret reload");
            }
            var test=Empty();
            var site=test.Bases[1];
            site.tier=3;
            var victim=Recruit(test,Kind.Infantry,2);
            victim.fireMode=FireMode.Hold;
            victim.tile=test.Tile(5,10);
            test.Tile(3,10).SetTerrain(GroundType.Plain);
            test.Tile(4,10).SetTerrain(GroundType.Plain);
            victim.tile.SetTerrain(GroundType.Forest);
            test.Tick();
            Check(site.turretTick<0,"no turret fire on hidden infantry");
            var scout=Recruit(test,Kind.Heli);
            scout.tile=test.Tile(6,10);
            scout.fireMode=FireMode.Hold;
            test.Tile(4,10).SetTerrain(GroundType.Hill);
            test.Tick();
            Check(test.Spotted(victim)&&site.turretTick<0,"ridge blocks spotted ground target");
            victim.tile=site.tile;
            victim.hp=1;
            int alerts=0;
            test.LocalUnderAttack+=_=>alerts++;
            test.Tick();
            Check(victim.hp==0&&test.Kills==1&&alerts==0,"turret kill credit");
            var enemy=Recruit(test,Kind.Fighter,2);
            enemy.fireMode=FireMode.Hold;
            enemy.tile=test.Bases[3].tile;
            test.Tick();
            Check(test.Bases[3].turretTick<0,"neutral base unarmed");
            site.ResetDefense();
            enemy.tile=test.Tile(4,10);
            test.Tick();
            Check(site.turretVictim==enemy&&enemy.hp==enemy.Spec.hp-12,"reset and anti-air");
        }

        static void TimedUpgrades()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            int events=0;
            m.Upgraded+=site=>events++;
            int gold=a.gold;
            Check(m.Upgrade(a,1)&&m.Upgrade(b,1)&&a.gold==gold-60&&a.queuedUpgrades==0,
                "Independent projects charge once");
            Check(m.QueueProduction(a,Kind.Infantry,1)!=null&&m.QueueProduction(a,Kind.Fighter,1)==null,
                "Existing roster can train while upgrading");
            Advance(m,3*Battle.Hz);
            Check(a.UpgradeProgress==.5f&&m.Units.Count==1&&a.tier==1&&a.MaxHP==200&&
                a.Income==5&&m.Population(1).capacity==48,"Parallel training, tier effects pending");
            b.held=1;
            m.TickUpgrade(b);
            Check(b.upgradeRemaining==3*Battle.Hz,"Capture pauses construction");
            b.held=0;
            Advance(m,3*Battle.Hz-1);
            Check(events==0&&a.tier==1&&b.tier==1,"No early completion during simulation");
            m.Tick();
            Check(events==2&&a.tier==2&&b.tier==2&&a.MaxHP==300&&a.Income==6&&
                m.Population(1).capacity==64&&m.ProductionCheck(a,Kind.Repair,1,out _)==null,
                "Both upgrades apply on the final tick");
            b.gold=b.Capacity;
            Check(m.Upgrade(b,1)&&m.Upgrade(b,1),"Start and queue before capture");
            b.HP=0;
            m.TestSpawn(b.tile,2,Kind.Infantry);
            Advance(m,StrategyBase.Hold);
            Check(b.team==2&&!b.Upgrading&&b.queuedUpgrades==0&&b.UpgradeDeposit==0&&b.tier==1&&events==2,
                "Capturing a base discards its projects");
        }

        static void MaximumUpgrades()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            foreach(int gold in new[]{0,59,60,179,180,359,360,400})
            {
                a.gold=gold;
                int expected=gold<60?1:gold<180?2:gold<360?3:4;
                int cost=expected==1?0:expected==2?60:expected==3?180:360;
                Check(a.AffordableUpgrades(out int goal)==cost&&goal==expected,"Maximum upgrade preview "+gold);
                Check(m.Upgrade(a,1,maximum:true)==(expected>1)&&a.PlannedTier==expected&&a.gold==gold-cost&&
                    a.UpgradeDeposit==cost&&a.tier==1,"Maximum upgrade budget "+gold);
                Check(!m.Upgrade(a,1,maximum:true)&&a.gold==gold-cost,"No additional affordable tier");
                Check(m.CancelUpgrade(a,1)==cost&&a.gold==gold,"Refund maximum upgrade "+gold);
            }
            a.gold=400;b.gold=300;
            Check(m.Upgrade(a,1)&&a.PlannedTier==2&&m.TestUpgrade(b,1),"Ordinary click remains one tier");
            var tank=m.QueueProduction(b,Kind.Tank,1);
            Check(tank!=null,"Concurrent production");
            Advance(m,Battle.Hz);
            int left=a.upgradeRemaining;
            b.gold=299;
            var sites=new List<StrategyBase>{a,b,a,m.Bases[2],m.Bases[4],null};
            var plan=new List<StrategyBase>();
            Check(m.PlanUpgrades(sites,1,plan,maximum:true)==420&&plan.Count==2&&a.PlannedTier==2&&b.PlannedTier==2,
                "Different per-site budgets, no duplicate or foreign bases");
            Check(m.UpgradeGroup(sites,1,out var receipt,maximum:true)==2&&receipt.Contains("420 G")&&
                a.PlannedTier==4&&a.gold==40&&a.upgradeRemaining==left&&b.PlannedTier==3&&b.gold==179&&
                b.production[0]==tank&&tank.elapsed==Battle.Hz,"Independent maximum, no reset or pooled funds");
            Check(m.CancelUpgradeGroup(sites,1,out _,UpgradeCancel.Last)==1&&a.PlannedTier==3&&b.PlannedTier==3&&a.gold==220,
                "Cancel last queued step after maximum");
            b.held=1;
            b.gold=180;
            Check(m.UpgradeGroup(sites,1,out _,maximum:true)==1&&a.PlannedTier==4&&b.PlannedTier==3&&
                b.gold==180,"Append after prior reservations, skip a contested base");
            Check(m.CancelUpgradeGroup(sites,1,out _)==2&&a.gold==400&&b.gold==300&&b.production[0]==tank,
                "Full refund returns to each treasury");
        }

        static void ClearQueuedUpgrades()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            var enemy=m.Bases[4];
            a.gold=b.gold=enemy.gold=400;
            Check(m.Upgrade(a,1,true)&&m.Upgrade(b,1)&&m.Upgrade(enemy,2,true),"Queue setup");
            Advance(m,2*Battle.Hz);
            int left=a.upgradeRemaining;
            Check(m.CancelUpgrade(a,1,UpgradeCancel.Queued)==300&&a.gold==340&&a.UpgradeDeposit==60&&
                a.upgradeRemaining==left&&a.PlannedTier==2&&a.queuedUpgrades==0,"Only pending T3 and T4 refunded");
            Check(m.CancelUpgrade(a,1,UpgradeCancel.Queued)==0&&a.gold==340&&a.upgradeRemaining==left,
                "No second refund or cancellation of the active step");
            Check(m.Upgrade(a,1,true)&&m.Upgrade(b,1,true),"Requeue without restarting T2");
            var sites=new List<StrategyBase>{a,a,b,enemy,null};
            var plan=new List<StrategyBase>();
            for(int ticks=b.upgradeRemaining;ticks>0;ticks--)m.TickUpgrade(b);
            Check(b.tier==2&&b.PlannedTier==4&&b.gold==40,"T3 has started on second base");
            b.held=1;
            int paused=b.upgradeRemaining;
            Check(m.PlanUpgrades(sites,1,plan,UpgradeCancel.Queued)==480&&plan.Count==2,
                "Preview ignores active costs, duplicate and foreign sites");
            Check(m.CancelUpgradeGroup(sites,1,out var message,UpgradeCancel.Queued)==2&&message.Contains("480 G")&&
                a.gold==340&&b.gold==220&&a.upgradeRemaining==left&&b.upgradeRemaining==paused&&
                a.PlannedTier==2&&b.PlannedTier==3&&enemy.PlannedTier==4&&enemy.gold==40,
                "Independent refunds for running and contested sites");
            Check(m.CancelUpgradeGroup(sites,1,out _,UpgradeCancel.Queued)==0&&a.gold==340&&b.gold==220,
                "Empty queues leave active steps alone");
            b.held=0;
            Advance(m,left);
            Check(a.tier==2&&!a.Upgrading&&b.tier==2&&b.upgradeRemaining==paused-left,
                "Original timer finishes on schedule and removed steps never start");
            Check(m.CancelUpgrade(b,1)==120&&!b.Upgrading,"Full cancellation still refunds the active step");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            a.gold=b.gold=400;
            var job=m.QueueProduction(a,Kind.Infantry,1);
            Check(job!=null&&m.Upgrade(a,1,true)&&m.Upgrade(b,1,true),"Upgrade and production deposits");
            Advance(m,Battle.Hz);
            Check(m.CancelUpgrade(a,1,UpgradeCancel.Queued)==120&&a.gold==a.Capacity-job.Cost-60&&
                a.production.Count==1&&a.production[0]==job&&job.elapsed==Battle.Hz&&
                b.PlannedTier==4&&b.gold==40,"Training and unselected upgrade queue are untouched");
        }

        static void QueuedUpgrades()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            int events=0;
            m.Upgraded+=s=>events++;
            a.gold=a.Capacity;
            Check(m.Upgrade(a,1),"Start T2");
            Advance(m,Battle.Hz);
            int left=a.upgradeRemaining;
            Check(m.Upgrade(a,1)&&m.Upgrade(a,1)&&!m.Upgrade(a,1)&&a.PlannedTier==4&&
                a.gold==40&&a.SpendableLimit==40&&a.UpgradeDeposit==360&&a.upgradeRemaining==left,
                "Charge T2-T4 once without resetting progress");
            Advance(m,left-1);
            Check(a.tier==1&&events==0&&a.gold==40,"No early unlock or income overflow");
            m.Tick();
            Check(a.tier==2&&events==1&&a.upgradeRemaining==9*Battle.Hz&&a.queuedUpgrades==1&&
                a.UpgradeDeposit==300&&a.gold==46,"Start T3 automatically and release only the spent deposit");
            Advance(m,9*Battle.Hz);
            Check(a.tier==3&&events==2&&a.upgradeRemaining==12*Battle.Hz&&a.UpgradeDeposit==180&&
                m.CancelUpgrade(a,1,UpgradeCancel.Last)==0,"Last step becomes active");
            Advance(m,12*Battle.Hz);
            Check(a.tier==4&&events==3&&!a.Upgrading&&a.UpgradeDeposit==0&&m.CancelUpgrade(a,1)==0,
                "Three steps complete on time with no completed refunds");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            Check(m.TestUpgrade(b,1),"Mixed tiers");
            a.gold=400;b.gold=500;
            var sites=new List<StrategyBase>{a,b,a,m.Bases[2],m.Bases[4]};
            var plan=new List<StrategyBase>();
            Check(m.UpgradeGroup(sites,1,out _)==2,"Mixed starts");
            Advance(m,Battle.Hz);
            left=a.upgradeRemaining;
            Check(m.PlanUpgrades(sites,1,plan)==300&&plan.Count==2&&m.UpgradeGroup(sites,1,out _)==2&&
                a.PlannedTier==3&&b.PlannedTier==4&&a.gold==220&&b.gold==200,
                "Group appends a different tier per site");
            Check(m.UpgradeGroup(sites,1,out _)==1&&a.gold==40&&b.gold==200&&m.UpgradeGroup(sites,1,out _)==0,
                "Skip full queues");
            Check(m.PlanUpgrades(sites,1,plan,UpgradeCancel.Last)==360&&m.CancelUpgradeGroup(sites,1,out _,UpgradeCancel.Last)==2&&
                a.gold==220&&b.gold==380&&a.queuedUpgrades==1&&b.queuedUpgrades==0&&a.upgradeRemaining==left,
                "Remove one queued step per distinct base, keep active timers");
            Check(m.CancelUpgradeGroup(sites,1,out _)==2&&a.gold==400&&b.gold==500&&!a.Upgrading&&!b.Upgrading,
                "Refund all remaining steps");
            a.gold=179;
            Check(m.Upgrade(a,1)&&!m.Upgrade(a,1)&&a.gold==119&&a.PlannedTier==2,"Cannot queue without funds");
            a.gold=120;
            Check(m.Upgrade(a,1),"Queue with exact funds");
            for(int i=a.upgradeRemaining;i>0;i--)m.TickUpgrade(a);
            Check(a.tier==2&&a.Upgrading&&m.CancelUpgrade(a,1)==120&&a.gold==120,
                "Completed tier remains paid after cancellation");
        }

        static void GroupUpgradeCancellation()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            var other=m.Bases[2];
            var enemy=m.Bases[4];
            other.team=1;
            other.ResetDefense();
            other.gold=enemy.gold=300;
            Check(m.TestUpgrade(b,1),"Prepare T2 for group cancellation");
            a.gold=a.Capacity;
            b.gold=b.Capacity;
            var job=m.QueueProduction(a,Kind.Tank,1);
            Check(job!=null&&m.Upgrade(a,1)&&m.Upgrade(b,1)&&m.Upgrade(other,1)&&m.Upgrade(enemy,2),
                "Independent construction and training");
            Advance(m,Battle.Hz);
            b.held=1;
            int left=other.upgradeRemaining,otherGold=other.gold,enemyGold=enemy.gold;
            var sites=new List<StrategyBase>{a,b,enemy,a,null,m.Bases[3]};
            var plan=new List<StrategyBase>();
            Check(m.PlanUpgrades(sites,1,plan,UpgradeCancel.All)==180&&plan.Count==2&&a.Upgrading&&b.Upgrading,
                "Preview counts selected allied upgrades once, including contested ones");
            Check(m.CancelUpgradeGroup(sites,1,out var receipt)==2&&receipt.Contains("180 G")&&
                !a.Upgrading&&!b.Upgrading&&a.tier==1&&b.tier==2&&a.gold==a.Capacity-job.Cost&&b.gold==b.Capacity,
                "Mixed costs returned to their own bases");
            Check(m.CancelUpgradeGroup(sites,1,out _)==0&&a.gold==a.Capacity-job.Cost&&b.gold==b.Capacity&&
                a.production[0]==job&&job.elapsed==Battle.Hz&&other.upgradeRemaining==left&&other.gold==otherGold&&
                enemy.Upgrading&&enemy.gold==enemyGold,"No duplicate refund or changes outside selection");
            b.held=0;
            Check(m.Upgrade(a,1)&&m.Upgrade(b,1),"Restart two upgrades");
            m.FinishTestUpgrade(a);
            int paid=a.gold;
            Check(m.CancelUpgradeGroup(sites,1,out _)==1&&a.gold==paid&&a.tier==2&&b.gold==b.Capacity,
                "Skip projects completed before the cancellation arrived");
        }

        static void UpgradeCancellation()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            Check(m.TestUpgrade(b,1),"Different starting tiers");
            a.gold=a.Capacity;
            b.gold=b.Capacity;
            var job=m.QueueProduction(a,Kind.Tank,1);
            var selection=new List<StrategyBase>{a,b,a,m.Bases[2],m.Bases[4],null};
            var plan=new List<StrategyBase>();
            Check(m.PlanUpgrades(selection,1,plan)==180&&plan.Count==2&&!a.Upgrading&&!b.Upgrading,
                "Preview skips duplicate, neutral, enemy and missing bases");
            Check(m.UpgradeGroup(selection,1,out _)==2&&a.Upgrading&&b.Upgrading&&
                a.gold==a.Capacity-job.Cost-60&&b.gold==b.Capacity-120,"Mixed tier group payment");
            Advance(m,Battle.Hz);
            Check(m.CancelUpgrade(b,2)==0&&b.Upgrading,"No foreign refunds");
            int left=b.upgradeRemaining;
            Check(m.CancelUpgrade(a,1)==60&&m.CancelUpgrade(a,1)==0&&a.gold==a.Capacity-job.Cost&&
                a.production[0]==job&&job.elapsed==Battle.Hz&&b.upgradeRemaining==left,
                "Refund once without disturbing production, income ceiling or other bases");
            Check(m.CancelProduction(a,job.id,1)==job.Cost&&a.gold==a.Capacity,"Both deposits returned");
            b.held=1;
            Check(m.CancelUpgrade(b,1)==120&&b.gold==b.Capacity&&b.tier==2,"Contested site cancellation");
            a.gold=59;
            Check(m.UpgradeGroup(selection,1,out _)==0,"Skip contested and underfunded bases");
            b.held=0;
            Check(m.UpgradeGroup(selection,1,out _)==1&&b.Upgrading&&!a.Upgrading,"Partial group success");
            m.FinishTestUpgrade(b);
            Check(m.CancelUpgrade(b,1)==0&&b.tier==3&&b.gold==b.CapacityAt(2)-120,"No refund on completion");
            Check(m.Upgrade(b,1),"Restart after completion");
            while(b.upgradeRemaining>1)m.TickUpgrade(b);
            Check(m.CancelUpgrade(b,1)==180&&b.tier==3&&b.gold==b.CapacityAt(2)-120,"Full late T4 refund");
            m.Tick();
            Check(b.tier==3&&!b.Upgrading,"Canceled upgrade never completes");
        }

        static void TierEconomy()
        {
            var m=Empty();
            var home=m.Bases[0];
            var enemy=m.Bases[4];
            for(int level=1;level<=4;level++)
            {
                int income=4+level,cap=300+level*100;
                foreach(var b in new[]{home,enemy})
                {
                    if(level>1)
                    {
                        int expected=b.gold-b.UpgradeCost;
                        Check(m.TestUpgrade(b,b.team)&&b.gold==expected,"Pay once, no free funds");
                    }
                    Check(b.Income==income&&b.Capacity==cap,"Tier budget "+level);
                }
                int before=home.gold,other=enemy.gold;
                Advance(m,Battle.Hz-1);
                Check(home.gold==before,"No partial tick income");
                Advance(m,1);
                Check(home.gold==before+income&&enemy.gold==other+income,"Equal tier income "+level);
                home.gold=enemy.gold=cap-1;
                Advance(m,2*Battle.Hz);
                Check(home.gold==cap&&enemy.gold==cap&&m.Bases[2].gold==0,"Cap and neutrality "+level);
            }
            var unit=m.Produce(home,Kind.Infantry,1);
            unit.tile=home.tile;
            Advance(m,Battle.Hz);
            Check(m.Service(new(){unit},true)&&home.gold==700,"T4 refund capped at 700");
            m=Empty();
            m.ConfigureTiers(true,false);
            home=m.Bases[0];
            Check(m.TestUpgrade(home,1)&&home.Income==5&&home.Capacity==400,"Legacy economy stays playable");
        }

        static void AutomaticSupport()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Repair,Kind.Medic})
            {
                var m=Empty();
                var helper=Recruit(m,kind,team);
                var patient=Recruit(m,kind==Kind.Repair?Kind.Tank:Kind.Infantry,team);
                helper.tile=m.Tile(5,8);
                patient.tile=m.Tile(9,8);
                patient.hp-=30;
                Advance(m,Battle.Hz);
                Check(helper.next==null&&helper.focus==null,"Respect search radius");
                patient.tile=m.Tile(8,8);
                Advance(m,Battle.Hz);
                Check(helper.next!=null&&helper.focus==patient&&helper.autoSupport&&patient.hp==patient.Spec.hp-30,
                    "Approach wounded ally "+kind+" team "+team);
                Advance(m,18*Battle.Hz);
                Check(helper.tile.Distance(patient.tile)<=1&&helper.focus==null&&helper.goal==null&&
                      patient.hp==patient.Spec.hp,"Automatic recovery and release");
                patient.hp-=50;
                var goal=m.Tile(4,8);
                Check(m.Order(helper,goal),"Direct move");
                Advance(m,Battle.Hz);
                Check(helper.goal==goal&&helper.focus==null,"Do not interrupt player orders");
            }
        }

        static void BaseRepairs()
        {
            foreach(int team in new[]{1,2})
            {
                var m=Empty();
                var b=m.Bases[team==1?1:5];
                var truck=Recruit(m,Kind.Repair,team);
                int dx=team==1?1:-1;
                StrategyTile At(int d)=>m.Tile(b.tile.col+dx*d,b.tile.row);
                b.HP=55;
                b.hitUntil=45*Battle.Hz;
                truck.tile=At(4);
                Advance(m,Battle.Hz);
                Check(truck.goal==null&&b.HP==55,"No remote base repair");
                truck.tile=At(3);
                m.Tick();
                Check(truck.RepairSite==b&&truck.next!=null,"Auto approach base team "+team);
                Advance(m,12*Battle.Hz-1);
                Check(truck.tile.Distance(b.tile)==1&&truck.next==null&&b.HP>55&&b.repairedUntil>m.Ticks,
                    "Repair from adjacent tile team "+team);
                var second=Recruit(m,Kind.Repair,team);
                second.tile=b.tile;
                b.HP=90;
                b.gold=0;
                Advance(m,Battle.Hz);
                Check(b.HP==105&&b.gold==5,"Only one repair tick, no treasury cost");
                b.hitUntil=0;
                Advance(m,Battle.Hz);
                Check(b.HP==125,"Truck adds to natural recovery");
                b.HP=b.MaxHP-1;
                Advance(m,Battle.Hz+1);
                Check(b.HP==b.MaxHP&&truck.goal==null&&second.goal==null,"Cap and release");
                m.Units.Remove(second);
                b.HP=60;
                b.hitUntil=m.Ticks+20*Battle.Hz;
                Check(m.Order(truck,At(4)),"Manual move away from base");
                Advance(m,Battle.Hz);
                Check(truck.goal==At(4)&&!truck.autoSupport&&b.HP==60,"Respect manual movement");
                m.Units.Clear();
                var medic=Recruit(m,Kind.Medic,team);
                var foreign=Recruit(m,Kind.Repair,3-team);
                medic.tile=foreign.tile=At(1);
                Advance(m,Battle.Hz);
                Check(b.HP==60&&medic.goal==null&&foreign.goal==null,"Medic and opposing truck cannot repair");
                m.Units.Clear();
                truck=Recruit(m,Kind.Repair,team);
                truck.tile=At(1);
                b.HP=0;
                b.hitUntil=0;
                var invader=Recruit(m,Kind.Infantry,3-team);
                invader.tile=b.tile;
                invader.fireMode=FireMode.Hold;
                Advance(m,StrategyBase.Hold);
                Check(b.team==3-team&&truck.goal==null&&b.repairedUntil==0,"Repair cannot cancel a capture");
            }
            var legacy=Empty();
            legacy.ConfigureTiers(true,true,true,false);
            var old=legacy.Bases[1];
            old.gold=100;
            Recruit(legacy,Kind.Repair).tile=old.tile;
            Advance(legacy,Battle.Hz);
            Check(old.gold==105,"Never repair legacy treasury");
        }

        static void PriorityBaseRepairs()
        {
            var m=Empty();
            var b=m.Bases[1];
            var truck=Recruit(m,Kind.Repair);
            var tank=Recruit(m,Kind.Tank);
            truck.tile=m.Tile(7,10);
            tank.tile=m.Tile(6,10);
            tank.hp=20;
            b.HP=80;
            b.hitUntil=60*Battle.Hz;
            // A fully occupied base still has accessible repair positions.
            for(int i=0;i<StrategyMatch.TileCapacity;i++)Recruit(m,Kind.Infantry).tile=b.tile;
            var path=new System.Collections.Generic.List<StrategyTile>();
            Check(m.Order(truck,tank.tile,tank)&&m.Preview(truck,b.tile,null,path)&&
                path.Count>0&&path[path.Count-1].Distance(b.tile)==1,"Preview work from an adjacent cell");
            Check(m.Order(truck,b.tile)&&truck.baseDuty&&truck.RepairSite==b&&
                truck.focus==null&&!truck.autoSupport,"Manual base assignment replaces escort");
            Advance(m,Battle.Hz);
            Check(truck.baseDuty&&truck.next!=null&&tank.hp==20&&b.HP==80,"Ignore damaged unit en route");
            for(int i=0;i<30*Battle.Hz&&truck.tile.Distance(b.tile)>1;i++)m.Tick();
            Check(truck.tile.Distance(b.tile)==1&&truck.baseDuty,"Reach distant full base");
            tank.tile=truck.tile;
            int before=b.HP;
            Advance(m,2*Battle.Hz);
            Check(b.HP==before+30&&tank.hp==20&&truck.RepairSite==b,"Selected base comes before critical tank");
            b.HP=b.MaxHP-5;
            Advance(m,2*Battle.Hz);
            Check(b.HP==b.MaxHP&&truck.baseDuty&&truck.RepairSite==b&&tank.hp==35&&truck.focus==tank,
                "Repair the adjacent tank without leaving the restored base");
            m.Halt(truck);
            Advance(m,2*Battle.Hz);
            Check(!truck.baseDuty&&tank.hp>35,"Stop releases truck for automatic support");
            b.HP=150;
            var group=m.PlanRally(new(){tank,truck},b.tile,null);
            Check(group.Exists(o=>o.unit==truck&&o.dest==b.tile&&o.focus==null)&&
                group.Exists(o=>o.unit==tank&&o.dest!=b.tile),"Mixed rally assigns full base only to truck");
            Check(m.Order(truck,b.tile),"Override automatic target");
            m.Halt(truck);
            Check(truck.RepairSite==null&&!truck.baseDuty&&truck.goal==null,"Cancel priority order");
            Check(m.Order(truck,b.tile)&&m.Order(truck,tank.tile,tank)&&
                !truck.baseDuty&&truck.focus==tank,"New escort replaces priority order");
            Check(m.Order(truck,b.tile),"Reassign priority target");
            // Keep the garrison and tank from firing on the newly hostile site.
            foreach(var unit in m.Units)m.SetHoldFire(unit,true);
            b.team=2;
            m.Tick();
            Check(!truck.baseDuty&&truck.RepairSite==null&&b.HP==150,"Lost base ends assignment");
            b.team=1;
            b.HP=b.MaxHP;
            Check(m.CanAssignToBase(truck,b.tile)&&!m.CanAssignToBase(truck,m.Bases[2].tile)&&
                !m.CanAssignToBase(truck,m.Bases[4].tile)&&!m.CanAssignToBase(tank,b.tile),
                "Standby only for a truck and a friendly base");
        }

        static void StandbyBaseRepairs()
        {
            var m=Empty();
            var b=m.Bases[1];
            var truck=Recruit(m,Kind.Repair);
            truck.tile=m.Tile(7,10);
            Check(b.HP==b.MaxHP&&m.Order(truck,b.tile),"Order standby at healthy base");
            Advance(m,26*Battle.Hz);
            Check(truck.baseDuty&&truck.tile.Distance(b.tile)==1&&truck.next==null&&b.repairedUntil==0,
                "Travel beyond scan range and wait without wasting repair ticks");
            var second=Recruit(m,Kind.Repair);
            second.tile=truck.tile;
            Check(m.Order(second,b.tile),"Second guard");
            b.HP-=40;
            m.Tick();
            Check(b.HP==b.MaxHP-25&&b.repairedUntil==m.Ticks+Battle.Hz,
                "Same-tick repair once, even with two trucks");
            Advance(m,Battle.Hz-1);
            Check(b.HP==b.MaxHP-20,"No duplicate repair at whole-second boundary");
            Advance(m,Battle.Hz+1);
            Check(b.HP==b.MaxHP&&truck.baseDuty&&second.baseDuty,"Stay after healing");
            Advance(m,2*Battle.Hz);
            var attacker=Recruit(m,Kind.Tank,2);
            attacker.tile=m.Tile(0,10);
            m.Tick();
            Check(attacker.lastBase==b&&b.HP==b.MaxHP-attacker.Spec.damage+StrategyMatch.RepairRate,
                "Repeat standby repair during the actual attack volley");
            m.Units.Remove(attacker);
            b.HP=0;
            var enemy=Recruit(m,Kind.Infantry,2);
            enemy.tile=b.tile;
            enemy.fireMode=FireMode.Hold;
            Advance(m,StrategyBase.Hold-1);
            Check(b.HP==0&&truck.baseDuty&&b.held>0,"Guard cannot undo an active breach");
            m.Tick();
            Check(b.team==2&&!truck.baseDuty&&!second.baseDuty,"Lost base releases guards");

            m=Empty();
            b=m.Bases[1];
            truck=Recruit(m,Kind.Repair);
            truck.tile=m.Tile(3,10);
            Check(m.MoveIntoBase(b.tile)&&m.Order(truck,b.tile,direct:false),"Drag to enter a healthy base");
            Advance(m,8*Battle.Hz);
            Check(truck.tile==b.tile&&truck.goal==null&&!truck.baseDuty,"Ordinary base service still available");
        }

        static void StandbyUnitRepairs()
        {
            foreach(int team in new[]{1,2})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                var truck=Recruit(m,Kind.Repair,team);
                var other=Recruit(m,Kind.Repair,team);
                var tank=Recruit(m,Kind.Tank,team);
                var heli=Recruit(m,Kind.Heli,team);
                var foot=Recruit(m,Kind.Infantry,team);
                var dx=team==1?1:-1;
                StrategyTile At(int d)=>m.Tile(site.tile.col+dx*d,site.tile.row);
                truck.tile=other.tile=At(1);
                tank.tile=foot.tile=At(2);
                heli.tile=At(3);
                tank.hp=30;foot.hp=1;heli.hp=heli.Spec.hp;
                Check(m.Order(truck,site.tile)&&m.Order(other,site.tile),"Two trucks on standby");
                Advance(m,Battle.Hz);
                Check(tank.hp==45&&foot.hp==1&&heli.hp==heli.Spec.hp&&truck.next==null&&other.next==null,
                    "Only adjacent friendly machines, no duplicate repairs");
                m.Units.Remove(other);
                heli.tile=site.tile;
                heli.hp=1;
                Advance(m,Battle.Hz);
                Check(heli.hp==16&&tank.hp==45&&truck.RepairSite==site&&truck.tile==At(1)&&truck.focus==heli,
                    "Divert from a critical tank to a helicopter at one HP");
                site.HP-=40;
                site.hitUntil=m.Ticks+8*Battle.Hz;
                m.Tick();
                Check(site.HP==site.MaxHP-25&&truck.servicingUnitUntil==0,"Interrupt unit repair immediately");
                Advance(m,Battle.Hz-1);
                Check(tank.hp==45&&heli.hp==16&&site.HP==site.MaxHP-25,
                    "Do not use the base cooldown to repair vehicles");
                Advance(m,2*Battle.Hz);
                Check(site.HP==site.MaxHP&&tank.hp+heli.hp==76&&truck.baseDuty,
                    "Resume one repair after restoration");
            }
        }

        static void StandbyMedic()
        {
            foreach(int team in new[]{1,2})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                var medic=Recruit(m,Kind.Medic,team);
                var foot=Recruit(m,Kind.Infantry,team);
                var second=Recruit(m,Kind.Infantry,team);
                var tank=Recruit(m,Kind.Tank,team);
                var dx=team==1?1:-1;
                StrategyTile At(int d)=>m.Tile(site.tile.col+dx*d,site.tile.row);
                medic.tile=At(5);
                tank.tile=foot.tile=second.tile=site.tile;
                Check(!m.CanAssignToBase(medic,m.Bases[2].tile)&&
                    !m.CanAssignToBase(medic,m.Bases[team==1?5:1].tile),"Only friendly aid posts");
                Check(m.Order(medic,site.tile)&&medic.baseDuty&&medic.SupportSite==site&&
                    medic.RepairSite==null,"Medic sent to full garrison");
                Advance(m,24*Battle.Hz);
                var post=medic.tile;
                Check(post.Distance(site.tile)==1&&medic.next==null&&medic.baseDuty,"Wait outside full garrison");
                site.HP=80;
                site.hitUntil=m.Ticks+20*Battle.Hz;
                foot.hp=20;second.hp=50;tank.hp=1;
                Advance(m,Battle.Hz);
                Check(foot.hp==35&&second.hp==50&&tank.hp==1&&site.HP==80&&
                    medic.servicingUnitUntil>m.Ticks,"Treat the most wounded infantry even under base damage");
                foot.tile=At(4);
                Advance(m,9*Battle.Hz);
                Check(medic.tile==post&&medic.focus==null&&medic.next==null&&medic.baseDuty&&
                    foot.hp==35&&second.hp==second.Spec.hp&&site.HP==80&&tank.hp==1,"No pursuit or vehicle repair");
                foot.tile=post;
                Advance(m,Battle.Hz);
                Check(foot.hp==50&&medic.tile==post,"Treat returning infantry");
                m.Halt(medic);
                Check(!medic.baseDuty&&medic.goal==null&&medic.servicingUnitUntil==0,"Release medic");
                Check(m.Order(medic,site.tile)&&m.Order(medic,foot.tile,foot)&&!medic.baseDuty&&
                    medic.focus==foot,"Escort overrides aid post");
                Check(m.Order(medic,site.tile),"Reassign medic");
                site.team=3-team;
                m.Tick();
                Check(!medic.baseDuty&&medic.SupportSite==null,"Lost base releases medic");
            }
        }

        static void SupportHealthPriority()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Medic,Kind.Repair})
            foreach(bool stationed in new[]{false,true})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                var helper=Recruit(m,kind,team);
                var near=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.AA,team);
                var far=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.Tank,team);
                StrategyTile At(int d)=>m.Tile(site.tile.col+(team==1?d:-d),site.tile.row);
                helper.tile=At(1);
                near.tile=At(2);
                far.tile=At(3);
                // 149/300 is below 80/160, even though the tank has more HP
                // and both damage percentages truncate to 50.
                near.hp=near.Spec.hp/2;
                far.hp=far.Spec.hp/2-1;
                if(stationed)Check(m.Order(helper,site.tile),"Assign for health priority");
                m.Tick();
                Check(helper.focus==far&&helper.next!=null&&helper.baseDuty==stationed,
                    $"Lower fraction beats proximity {team} {kind} {stationed}");
                // Recovery alone can make the other patient more urgent.
                for(int i=0;i<15*Battle.Hz&&far.hp==far.Spec.hp/2-1;i++)m.Tick();
                Check(helper.next==null&&far.hp==far.Spec.hp/2-1+StrategyMatch.RepairRate,"First field treatment");
                Check(near.hp==near.Spec.hp/2&&helper.focus==far&&helper.baseDuty==stationed&&
                    !helper.returningToBase,"One pulse below ten points keeps the current patient");
                while(far.hp<far.Spec.hp*6/10&&helper.focus==far)
                {
                    int previous=far.hp;
                    Advance(m,Battle.Hz);
                    Check(far.hp>previous,"Continue healing until the gap reaches ten points");
                }
                Check(helper.focus==near&&far.hp>=far.Spec.hp*6/10,"Recovery opens a ten-point gap");
                if(!stationed)continue;
                m.Halt(helper);
                helper.next=null;helper.elapsed=0;helper.tile=At(1);
                far.hp=far.Spec.hp/2;
                Check(m.Order(helper,site.tile),"Reset for equal health fractions");
                Advance(m,Battle.Hz);
                Check(near.hp==near.Spec.hp/2+15&&far.hp==far.Spec.hp/2,
                    "Equal health fractions prefer the closer unit");
            }
        }

        static void TreatmentTriage()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Medic,Kind.Repair})
            foreach(bool stationed in new[]{false,true})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                StrategyTile At(int d)=>m.Tile(site.tile.col+(team==1?d:-d),site.tile.row);
                var helper=Recruit(m,kind,team);
                var first=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.Tank,team);
                var urgent=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.AA,team);
                helper.tile=At(1);
                first.tile=At(3);
                urgent.tile=site.tile;
                first.hp=first.Spec.hp/2-StrategyMatch.RepairRate;
                if(stationed)Check(m.Order(helper,site.tile),"Set treatment post");
                for(int i=0;i<15*Battle.Hz&&first.hp<first.Spec.hp/2;i++)m.Tick();
                Check(first.hp==first.Spec.hp/2&&helper.focus==first&&helper.next==null,"Start field care");
                urgent.hp=urgent.Spec.hp/2;
                m.Tick();
                Check(helper.focus==first,"Keep patient on equal fractions during treatment");
                urgent.hp=urgent.Spec.hp*4/10+1;
                m.Tick();
                Check(helper.focus==first&&helper.next==null,"One HP above the ten-point boundary stays put");
                urgent.hp--;
                m.Tick();
                Check(helper.focus==urgent&&helper.goal==(stationed?site.tile:urgent.tile)&&
                    helper.servicingUnitUntil==0&&!helper.returningToBase,"Interrupt at exactly ten percentage points");
                m.Tick();
                Check(helper.next!=null,"Travel to new patient");
                for(int i=0;i<15*Battle.Hz&&urgent.hp<urgent.Spec.hp/2;i++)m.Tick();
                Check(urgent.hp>urgent.Spec.hp/2&&urgent.hp<urgent.Spec.hp*6/10&&helper.focus==urgent,
                    "Small reversal during recovery does not switch back");
                Advance(m,Battle.Hz);
                Check(urgent.hp>=urgent.Spec.hp*6/10&&first.hp==first.Spec.hp/2&&helper.focus==first,
                    "Resume interrupted patient once the gap reaches ten points");
                m.Halt(helper);
                first.hp=first.Spec.hp;urgent.hp=urgent.Spec.hp;
                Advance(m,3*Battle.Hz);
                helper.tile=At(1);helper.next=null;helper.elapsed=0;
                first.tile=At(2);first.hp=first.Spec.hp/2;
                if(stationed)Check(m.Order(helper,site.tile),"Set local treatment post");
                Advance(m,Battle.Hz-1);
                urgent.hp=urgent.Spec.hp/4;
                m.Tick();
                Check(urgent.hp==urgent.Spec.hp/4+StrategyMatch.RepairRate&&first.hp==first.Spec.hp/2&&helper.focus==urgent,
                    "Damage on service tick redirects exactly one pulse");
                int aboveCritical=first.Spec.hp/5+1;
                first.hp=aboveCritical;
                Advance(m,3*Battle.Hz-1);
                Check(helper.focus==urgent&&first.hp==aboveCritical&&urgent.hp==urgent.Spec.hp/4+3*StrategyMatch.RepairRate,
                    "Treatment continues throughout the switch cooldown");
                m.Tick();
                Check(helper.focus==first&&first.hp==aboveCritical+StrategyMatch.RepairRate,"Switch on the three-second pulse");
                Check(m.Order(helper,urgent.tile,urgent),"Order escort during a new cooldown");
                Advance(m,Battle.Hz);
                Check(helper.focus==urgent&&urgent.hp==urgent.Spec.hp/4+4*StrategyMatch.RepairRate,
                    "Do not interrupt manual treatment");
            }
        }

        static void MovingTriage()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Medic,Kind.Repair})
            foreach(bool stationed in new[]{false,true})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                var helper=Recruit(m,kind,team);
                var first=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.Tank,team);
                var urgent=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.AA,team);
                var outside=Recruit(m,first.kind,team);
                var wrong=Recruit(m,kind==Kind.Medic?Kind.Tank:Kind.Infantry,team);
                StrategyTile At(int d)=>m.Tile(site.tile.col+(team==1?d:-d),site.tile.row);
                helper.tile=At(1);
                first.tile=At(3);
                urgent.tile=site.tile;
                outside.tile=At(6);wrong.tile=At(2);
                first.hp=first.Spec.hp/2;
                if(stationed)Check(m.Order(helper,site.tile),"Set triage post");
                m.Tick();
                var hop=helper.next;
                Check(helper.focus==first&&hop!=null,"Start automatic trip");
                outside.hp=wrong.hp=1;
                urgent.hp=urgent.Spec.hp/2;
                m.Tick();
                Check(helper.focus==first,"Equal fraction, wrong type and out of radius do not interrupt");
                urgent.hp=urgent.Spec.hp*4/10+1;
                m.Tick();
                Check(helper.focus==first&&helper.next==hop&&helper.elapsed==2&&
                    helper.goal==(stationed?site.tile:first.tile),"Keep route one HP above the ten-point boundary");
                urgent.hp--;
                m.Tick();
                Check(helper.focus==urgent&&helper.next==hop&&helper.elapsed==3&&helper.baseDuty==stationed&&
                    helper.goal==(stationed?site.tile:urgent.tile),"Switch at exactly ten points mid-hop");
                first.hp=first.Spec.hp/5+1;
                m.Tick();
                Check(helper.focus==urgent&&helper.next==hop&&helper.elapsed==4,
                    "Do not reverse direction immediately after switching");
                Advance(m,3*Battle.Hz-2);
                Check(helper.focus==urgent&&helper.goal==(stationed?site.tile:urgent.tile),
                    "Hold the new target through the last tick before three seconds");
                m.Tick();
                Check(helper.focus==first&&helper.goal==(stationed?site.tile:first.tile),
                    "Reassess exactly three seconds after switching en route");
                Check(m.Order(helper,urgent.tile,urgent),"Manual escort while en route");
                m.Tick();
                Check(helper.focus==urgent&&!helper.baseDuty&&!helper.autoSupport,"Respect player override");
            }
        }

        static void EmergencySupport()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Medic,Kind.Repair})
            foreach(bool stationed in new[]{false,true})
            foreach(bool moving in new[]{false,true})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                StrategyTile At(int d)=>m.Tile(site.tile.col+(team==1?d:-d),site.tile.row);
                var helper=Recruit(m,kind,team);
                var first=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.Tank,team);
                var second=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.AA,team);
                var other=Recruit(m,first.kind,team);
                helper.tile=At(1);
                first.tile=second.tile=At(moving?3:2);
                other.tile=site.tile;
                first.hp=first.Spec.hp/2;
                if(stationed)Check(m.Order(helper,site.tile),"Set emergency support post");
                Advance(m,moving?1:Battle.Hz);
                Check(helper.focus==first&&(moving?helper.next!=null:first.hp>first.Spec.hp/2),"Start ordinary support");
                var hop=helper.next;
                second.hp=second.Spec.hp*4/10;
                m.Tick();
                Check(helper.focus==second,"Start normal cooldown");
                first.hp=first.Spec.hp/5+1;
                m.Tick();
                Check(helper.focus==second,"One HP over 20 percent respects cooldown");
                second.hp=second.Spec.hp/4;
                first.hp--;
                m.Tick();
                Check(helper.focus==first&&helper.next==hop&&helper.goal==(stationed?site.tile:first.tile)&&
                    helper.nextSupportSwitchTick==m.Ticks+3*Battle.Hz,"20 percent overrides cooldown and five-point gap");
                second.hp=second.Spec.hp/5;
                m.Tick();
                Check(helper.focus==first,"Equal emergencies do not interrupt");
                second.hp=second.Spec.hp/10+1;
                m.Tick();
                Check(helper.focus==first&&helper.next==hop,"One HP above ten percent cannot interrupt stabilization");
                first.hp=first.Spec.hp*3/20;
                second.hp--;
                m.Tick();
                Check(helper.focus==second&&helper.next==hop&&helper.goal==(stationed?site.tile:second.tile)&&
                    helper.nextSupportSwitchTick==m.Ticks+3*Battle.Hz,"Exactly ten percent bypasses stabilization and cooldown");
                first.hp=first.Spec.hp/10;
                m.Tick();
                Check(helper.focus==second,"Keep the current patient on equal ten percent");
                first.hp--;
                other.hp=1;
                m.Tick();
                Check(helper.focus==other&&helper.next==hop,"Choose the lowest of multiple patients below ten percent");
                m.Tick();
                Check(helper.focus==other,"Never leave a more urgent patient");
                first.hp=first.Spec.hp/10+1;
                second.hp=second.Spec.hp/10+1;
                other.hp=other.Spec.hp/2-1;
                m.Tick();
                Check(helper.focus==other,"Keep stabilizing the new patient one HP below half");
                Check(m.Order(helper,second.tile,second),"Manual emergency escort");
                m.Tick();
                Check(helper.focus==second,"Emergency triage respects direct orders");
            }
        }

        static void StabilizePatient()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Medic,Kind.Repair})
            foreach(bool stationed in new[]{false,true})
            foreach(bool initiallyCritical in new[]{false,true})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                var helper=Recruit(m,kind,team);
                var patient=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.Tank,team);
                var other=Recruit(m,patient.kind,team);
                helper.tile=site.tile;
                patient.tile=other.tile=m.Tile(site.tile.col+(team==1?1:-1),site.tile.row);
                int half=patient.Spec.hp/2;
                int low=patient.Spec.hp/5;
                patient.hp=initiallyCritical?low:half;
                if(stationed)Check(m.Order(helper,site.tile),"Station for emergency care");
                m.Tick();
                Check(helper.focus==patient,"Initial patient");
                patient.hp=low;
                int aboveRescue=other.Spec.hp/10+1;
                other.hp=aboveRescue;
                m.Tick();
                Check(helper.focus==patient,"Current patient becomes critical");
                for(int i=0;i<12*Battle.Hz&&patient.hp<half;i++)
                {
                    Check(helper.focus==patient&&other.hp==aboveRescue,"Do not divert below half after cooldown");
                    m.Tick();
                }
                Check(patient.hp>=half&&patient.hp<half+StrategyMatch.RepairRate&&helper.focus==other&&other.hp==aboveRescue,
                    "Reassess on the pulse reaching or crossing half health without double healing");
                patient.hp=aboveRescue;
                other.hp=half-1;
                m.Tick();
                Check(helper.focus==other,"Lock follows the replacement patient");
                other.hp=half;
                m.Tick();
                Check(helper.focus==patient,"Release each emergency assignment independently");
            }
        }

        static void SupportSwitchExceptions()
        {
            foreach(var kind in new[]{Kind.Repair,Kind.Medic})
            {
                var m=Empty();
                var site=m.Bases[1];
                var helper=Recruit(m,kind);
                var first=Recruit(m,kind==Kind.Repair?Kind.Tank:Kind.Infantry);
                var urgent=Recruit(m,first.kind);
                helper.tile=site.tile;
                first.tile=urgent.tile=m.Tile(site.tile.col+3,site.tile.row);
                first.hp=first.Spec.hp/2;
                Check(m.Order(helper,site.tile),"Post for support exceptions");
                m.Tick();
                urgent.hp=1;
                m.Tick();
                Check(helper.focus==urgent,"Automatic switch starts cooldown");
                if(kind==Kind.Repair)
                {
                    site.HP-=50;
                    m.Tick();
                    Check(helper.focus==null&&helper.returningToBase,"Base damage recalls truck during cooldown");
                }
                else
                {
                    urgent.hp=urgent.Spec.hp;
                    m.Tick();
                    Check(helper.focus==first&&!helper.returningToBase,"Completed patient releases medic immediately");
                }
            }
        }

        static void ContinuousSupport()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Medic,Kind.Repair})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                var helper=Recruit(m,kind,team);
                var targetKind=kind==Kind.Medic?Kind.Infantry:Kind.Tank;
                var first=Recruit(m,targetKind,team);
                var next=Recruit(m,targetKind,team);
                var last=Recruit(m,targetKind,team);
                var outside=Recruit(m,targetKind,team);
                StrategyTile At(int d)=>m.Tile(site.tile.col+(team==1?d:-d),site.tile.row);
                helper.tile=At(1);
                first.tile=next.tile=At(3);
                outside.tile=At(4);
                outside.hp=1;
                last.tile=m.Tile(site.tile.col,site.tile.row-3);
                first.hp-=30;
                Check(m.Order(helper,site.tile),"Start continuous support");
                m.Tick();
                Check(helper.focus==first,"Select first casualty");
                next.hp-=15;
                last.hp-=15;
                for(int t=0;t<15*Battle.Hz&&first.hp<first.Spec.hp;t++)m.Tick();
                var field=helper.tile;
                Check(first.hp==first.Spec.hp&&next.hp==next.Spec.hp-15&&helper.focus==next&&
                    !helper.returningToBase&&field.Distance(site.tile)==2,"Reserve adjacent patient without returning");
                Advance(m,Battle.Hz);
                Check(next.hp==next.Spec.hp&&helper.tile==field&&helper.focus==last&&
                    helper.SupportSite==site&&!helper.returningToBase,"Chain to another part of the base radius");
                for(int t=0;t<30*Battle.Hz&&last.hp<last.Spec.hp;t++)
                {
                    Check(!helper.returningToBase&&helper.focus==last&&helper.Location.Distance(site.tile)<=3,
                        "No intermediate return or pursuit outside base radius");
                    m.Tick();
                }
                Check(last.hp==last.Spec.hp&&outside.hp==1&&helper.returningToBase&&helper.focus==null,
                    "Return only after last eligible patient");
                Advance(m,15*Battle.Hz);
                Check(helper.SupportSite==site&&helper.tile.Distance(site.tile)<=1&&helper.next==null&&
                    !helper.returningToBase&&outside.hp==1,"Stay assigned after round trip");
            }
        }

        static void BaseDispatch()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Medic,Kind.Repair})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                var helper=Recruit(m,kind,team);
                var patient=Recruit(m,kind==Kind.Medic?Kind.Infantry:Kind.Tank,team);
                var wrong=Recruit(m,kind==Kind.Medic?Kind.Tank:Kind.Infantry,team);
                StrategyTile At(int d)=>m.Tile(site.tile.col+(team==1?d:-d),site.tile.row);
                helper.tile=At(1);
                wrong.tile=At(2);
                wrong.hp=1;
                patient.tile=At(4);
                patient.hp-=30;
                Check(m.Order(helper,site.tile),"Assign support post");
                Advance(m,Battle.Hz);
                Check(helper.focus==null&&helper.next==null&&wrong.hp==1,"Radius is centered on the base");
                patient.tile=At(3);
                m.Tick();
                Check(helper.focus==patient&&helper.next!=null&&helper.SupportSite==site&&helper.goal==site.tile,
                    $"Dispatch {kind} from team {team} to third ring");
                for(int i=0;i<15*Battle.Hz&&patient.hp<patient.Spec.hp;i++)m.Tick();
                Check(patient.hp==patient.Spec.hp&&helper.tile.Distance(site.tile)==2&&helper.returningToBase&&
                    helper.focus==null&&helper.SupportSite==site&&wrong.hp==1,"Complete treatment and return");
                Advance(m,12*Battle.Hz);
                Check(helper.tile.Distance(site.tile)<=1&&helper.next==null&&helper.baseDuty&&
                    !helper.returningToBase,"Resume base duty");

                patient.hp-=60;
                Advance(m,Battle.Hz);
                Check(helper.focus==patient,"Leave again for new damage");
                patient.tile=At(4);
                Advance(m,12*Battle.Hz);
                Check(patient.hp==patient.Spec.hp-60&&helper.focus==null&&helper.next==null&&
                    helper.tile.Distance(site.tile)<=1&&helper.SupportSite==site,"Recall when patient leaves radius");

                patient.tile=At(3);
                for(int i=0;i<16*Battle.Hz&&patient.hp==patient.Spec.hp-60;i++)m.Tick();
                Check(patient.hp==patient.Spec.hp-45&&helper.focus==patient,"Start field support");
                site.HP-=90;
                site.hitUntil=m.Ticks+20*Battle.Hz;
                m.Tick();
                if(kind==Kind.Repair)
                {
                    Check(helper.returningToBase&&helper.focus==null&&helper.next!=null,"Truck recalled on impact");
                    for(int i=0;i<15*Battle.Hz&&site.HP<site.MaxHP;i++)m.Tick();
                    Check(site.HP==site.MaxHP&&patient.hp==patient.Spec.hp-45,"Restore base before vehicle");
                    Advance(m,Battle.Hz);
                    Check(helper.focus==patient,"Resume interrupted repairs");
                }
                else Check(helper.focus==patient&&!helper.returningToBase,"Medic stays with patient under base fire");
                Check(m.Order(helper,At(5))&&!helper.baseDuty&&helper.focus==null&&
                    !helper.returningToBase,"Manual move overrides dispatch");
            }
        }

        static void Stacking()
        {
            var m=Empty();
            var goal=m.Tile(10,8);
            var group=new System.Collections.Generic.List<StrategyUnit>();
            for(int i=0;i<10;i++)
            {
                var u=Recruit(m,i==2?Kind.Heli:Kind.Tank);
                u.tile=m.Tile(2+i%4,6+i/4);
                group.Add(u);
            }
            void Gather(StrategyTile center)
            {
                var orders=m.PlanRally(group,center,null);
                Check(orders.Count==group.Count,"Rally missing units");
                foreach(var order in orders)
                    Check(m.Order(order.unit,order.dest,order.focus),"Invalid rally order");
                Check(group.FindAll(u=>u.goal==center).Count==4,"Three surface slots plus helicopter");
                int[] loads=new int[m.Tiles.Length];
                for(int i=0;i<45*Battle.Hz;i++)
                {
                    m.Tick();
                    Array.Clear(loads,0,loads.Length);
                    foreach(var u in m.Units)
                    {
                        if(u.Air)continue;
                        Check(++loads[u.tile.id]<=3,"Current tile overflow");
                        if(u.next!=null)Check(++loads[u.next.id]<=3,"Arrival reservation overflow");
                    }
                }
                Check(group.FindAll(u=>u.tile==center).Count==4&&group[2].tile==center,"Four arrivals");
                foreach(var u in group)
                    Check(u.tile.Distance(center)<=1&&u.next==null&&u.goal==null,"Gathered within one hex");
            }
            Gather(goal);
            Gather(goal);
            Gather(m.Bases[1].tile);
            var flight=Recruit(m,Kind.Fighter);
            Check(m.Order(flight,m.Bases[1].tile),"Fly over full garrison");
            Advance(m,20*Battle.Hz);
            Check(flight.tile==m.Bases[1].tile,"Fighter arrived above full garrison");
            var ship=Recruit(m,Kind.Frigate);
            group.Add(ship);
            var plan=m.PlanRally(group,goal,null);
            var sea=plan.Find(order=>order.unit==ship).dest;
            Check(sea!=null&&sea.sea&&Array.TrueForAll(m.Tiles,t=>!t.sea||t.Distance(goal)>=sea.Distance(goal)),
                "Ship rallies to nearest sea");

            m=Empty();
            var a=m.Bases[0];
            // Provide enough supply to exercise every surface slot and six aircraft.
            a.tier=m.Bases[1].tier=StrategyBase.MaxTier;
            var slot=m.Deployment(a,Kind.Tank);
            foreach(int id in a.tile.neighbors)
            {
                var t=m.Tiles[id];
                if(t.sea||t==slot)continue;
                for(int i=0;i<3;i++)Recruit(m,Kind.Tank).tile=t;
            }
            for(int i=0;i<3;i++)Check(Recruit(m,Kind.Tank).tile==slot,"Production uses all three places");
            Check(m.Deployment(a,Kind.Tank)==null,"No fourth spawn");
            for(int i=0;i<6;i++)Recruit(m,Kind.Heli).tile=slot;
            Check(m.Deployment(a,Kind.Heli)!=null,"Air launch above full surface");
            m.Units.Remove(m.Units.Find(u=>u.tile==slot&&!u.Air));
            Check(Recruit(m,Kind.Tank).tile==slot,"Spawn under aircraft");
            var hostile=Recruit(m,Kind.Fighter,2);
            hostile.tile=m.Tile(10,8);
            var armor=Recruit(m,Kind.Tank,2);
            armor.tile=m.Tile(11,8);
            m.RefreshVision();
            Check(m.Order(armor,hostile.tile),"Enemy armor passes under aircraft");
        }
        static void Vision()
        {
            var m=Empty();
            // Isolate each unit's base radius from the terrain cases below.
            foreach(var t in m.Tiles)if(!t.sea)t.SetTerrain(GroundType.Plain);
            var home=m.Bases[0];
            m.RefreshVision();
            foreach(var t in m.Tiles)
                Check(m.Visible(t)==m.Bases.Exists(b=>b.team==1&&b.tile.Distance(t)<=m.BaseSight(b.tier)),
                    "Base vision boundary");
            var enemy=Recruit(m,Kind.Tank,2);
            var gun=Recruit(m,Kind.Artillery);
            var scout=Recruit(m,Kind.Heli);
            var ally=m.Tile(9,8);
            gun.tile=ally;
            enemy.tile=m.Tile(12,8);
            scout.tile=m.Tile(5,8);
            m.RefreshVision();
            Check(!m.Spotted(enemy)&&!m.Order(gun,enemy.tile,enemy),"No direct orders into fog");
            var hiddenPath=new System.Collections.Generic.List<StrategyTile>();
            var emptyPath=new System.Collections.Generic.List<StrategyTile>();
            Check(m.Preview(gun,enemy.tile,null,hiddenPath),"Blind move permitted");
            enemy.tile=m.Tile(18,10);
            m.RefreshVision();
            Check(m.Preview(gun,m.Tile(12,8),null,emptyPath)&&hiddenPath.Count==emptyPath.Count,"Hidden traffic route length");
            for(int i=0;i<emptyPath.Count;i++)Check(hiddenPath[i]==emptyPath[i],"Hidden traffic route");
            enemy.tile=m.Tile(12,8);
            m.Tick();
            Check(gun.InRange(3)&&gun.shots==0&&gun.target==null,"No blind unit fire");
            scout.next=m.Tile(6,8);
            scout.elapsed=scout.Duration/2-1;
            m.RefreshVision();
            Check(!m.Spotted(enemy),"Scout before halfway");
            m.Tick();
            Check(m.Spotted(enemy)&&gun.shots==1&&m.Order(gun,enemy.tile,enemy),"Shared scout sight");
            var last=enemy.tile;
            enemy.tile=m.Tile(13,8);
            m.RefreshVision();
            Check(!m.Spotted(enemy)&&gun.focus==null&&gun.target==null&&gun.goal==last,"Last known contact");
            enemy.tile=last;
            m.RefreshVision();
            Check(m.Spotted(enemy),"Reacquire");
            m.Disband(new System.Collections.Generic.List<StrategyUnit>{scout});
            Check(!m.Spotted(enemy),"Scout removed");
            m.Units.Clear();
            home.team=2;
            m.RefreshVision();
            Check(!m.Visible(home.tile)&&m.Visible(home.tile,2),"Lost base sight");
            home.team=1;
            foreach(var kind in new[]{Kind.Infantry,Kind.Tank,Kind.Artillery,Kind.Rocket,Kind.AA,Kind.Destroyer,
                Kind.Hybrid,Kind.Heli,Kind.Fighter,Kind.Frigate,Kind.Escort})
            {
                var unit=Recruit(m,kind);
                unit.tile=Rules.Sea(kind)?m.Tile(10,1):m.Tile(10,7);
                m.RefreshVision();
                foreach(var t in m.Tiles)
                {
                    bool visible=unit.tile.Distance(t)<=StrategyMatch.Sight(kind)||
                        m.Bases.Exists(b=>b.team==1&&b.tile.Distance(t)<=m.BaseSight(b.tier));
                    Check(m.Visible(t)==visible,"Sight radius "+kind);
                }
                m.Units.Clear();
            }
        }

        static void TierSight()
        {
            for(int team=1;team<=2;team++)
            {
                var m=Empty();
                var post=m.Bases[team==1?1:5];
                post.gold=400;
                StrategyTile At(int distance)=>m.Tile(post.tile.col+(team==1?distance:-distance),post.tile.row);
                for(int d=1;d<=8;d++)At(d).SetTerrain(GroundType.Plain);
                var enemy=Recruit(m,Kind.Infantry,3-team);
                enemy.fireMode=FireMode.Hold;
                for(int tier=1;tier<=StrategyBase.MaxTier;tier++)
                {
                    int radius=tier+3;
                    enemy.tile=At(radius);
                    m.RefreshVision();
                    if(tier>1)
                    {
                        Check(!m.Spotted(enemy,team),"contact outside previous radius");
                        Check(m.Upgrade(post,team)&&!m.Spotted(enemy,team),"upgrade observation radius pending");
                        m.FinishTestUpgrade(post);
                    }
                    Check(m.Spotted(enemy,team)&&!m.Visible(At(radius+1),team),"instant tier sight "+team+"/"+tier);
                    m.RefreshVision();
                    Check(m.Spotted(enemy,team)&&!m.Visible(At(radius+1),team),"persistent tier sight");
                }
                At(7).SetTerrain(GroundType.Forest);
                m.RefreshVision();
                Check(m.Visible(At(7),team)&&!m.Spotted(enemy,team),"T4 respects canopy");
                At(7).SetTerrain(GroundType.Plain);
                At(6).SetTerrain(GroundType.Hill);
                m.RefreshVision();
                Check(m.Visible(At(6),team)&&!m.Visible(At(7),team),"T4 respects ridge");
                enemy.tile=At(5);
                m.Tick();
                Check(post.turretVictim==enemy&&enemy.hp==enemy.Spec.hp-30,"T4 fires at five without scout");
                enemy.tile=post.tile;
                post.HP=0;
                post.captor=3-team;
                post.held=StrategyBase.Hold-1;
                m.Tick();
                Check(post.team==3-team&&post.tier==1&&!m.Visible(post.tile,team)&&
                    m.Visible(At(4),3-team)&&!m.Visible(At(5),3-team),"capture resets sight");
            }
            var legacy=Empty();
            legacy.ConfigureTiers(true,true,false);
            var base1=legacy.Bases[1];
            Check(legacy.TestUpgrade(base1,1)&&legacy.BaseSight(base1.tier)==4,"legacy sight");
        }

        static void TerrainVision()
        {
            var m=Empty();
            foreach(var t in m.Tiles)if(!t.sea)t.SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            var target=Recruit(m,Kind.Tank,2);
            tank.tile=m.Tile(8,9);
            target.tile=m.Tile(11,9);
            var ridge=m.Tile(9,9);
            m.RefreshVision();
            Check(m.Spotted(target)&&m.Spotted(tank,2)&&m.Order(tank,target.tile,target),"Plain contact");
            ridge.SetTerrain(GroundType.Hill);
            m.RefreshVision();
            Check(m.Visible(ridge)&&!m.Visible(target.tile)&&!m.Spotted(tank,2)&&tank.focus==null,"Ridge shadow on both sides");
            Check(!m.Order(tank,target.tile,target),"No targeting through ridge");
            tank.tile=ridge;
            m.RefreshVision();
            Check(StrategyMatch.Sight(tank)==5&&m.Spotted(target)&&m.Spotted(tank,2),"Summit and foot can see each other");
            Check(m.Visible(m.Tile(14,9))&&!m.Visible(m.Tile(15,9)),"Summit radius");
            var second=m.Tile(10,9);
            second.SetTerrain(GroundType.Hill);
            m.RefreshVision();
            Check(!m.Spotted(target)&&!m.Spotted(tank,2),"Second ridge blocks summit");
            var scout=Recruit(m,Kind.Heli);
            scout.tile=ridge;
            m.RefreshVision();
            Check(StrategyMatch.Sight(scout)==6&&m.Spotted(target)&&m.Spotted(scout,2)&&!m.Spotted(tank,2),"Aircraft above ridge");
            target.tile=m.Tile(12,9);
            target.tile.SetTerrain(GroundType.Forest);
            m.RefreshVision();
            Check(m.Visible(target.tile)&&!m.Spotted(target),"Canopy hides distant troops from aircraft");
            scout.tile=second;
            m.RefreshVision();
            Check(m.Spotted(target)&&m.Order(tank,target.tile,target),"Shared forest contact at two");
            scout.tile=ridge;
            second.SetTerrain(GroundType.Plain);
            m.RefreshVision();
            Check(!m.Spotted(target)&&tank.focus==null&&!m.Order(tank,target.tile,target),"Forest conceals again at three");
            tank.tile=second;
            m.RefreshVision();
            Check(m.Spotted(target),"Ground patrol at two");
            second.SetTerrain(GroundType.Forest);
            target.tile.SetTerrain(GroundType.Plain);
            tank.tile=ridge;
            scout.tile=m.Tile(0,0);
            m.RefreshVision();
            Check(m.Spotted(target),"Forest does not hide troops beyond it");
            var home=m.Bases[1].tile;
            var guard=m.Tile(home.col+2,home.row);
            m.Tile(home.col+1,home.row).SetTerrain(GroundType.Hill);
            m.RefreshVision();
            Check(!m.Visible(guard),"Base behind hill");
            foreach(int id in ridge.neighbors)
            {
                var block=m.Tiles[id];
                int row=2*block.row-ridge.row;
                var end=m.Tile(2*(block.col-block.row/2)-(ridge.col-ridge.row/2)+row/2,row);
                block.SetTerrain(GroundType.Hill);
                Check(m.ClearSight(ridge,block)&&!m.ClearSight(ridge,end)&&!m.ClearSight(end,ridge),"Six ridge directions");
                block.SetTerrain(GroundType.Plain);
            }
        }

        static void Ambush()
        {
            var m=Empty();
            var enemy=Recruit(m,Kind.Tank,2);
            var tank=Recruit(m,Kind.Tank);
            var foot=Recruit(m,Kind.Infantry);
            var gun=Recruit(m,Kind.Artillery);
            var heli=Recruit(m,Kind.Heli);
            var woods=m.Tile(9,9);
            for(int x=9;x<=12;x++)m.Tile(x,9).SetTerrain(GroundType.Plain);
            tank.tile=foot.tile=gun.tile=woods;
            heli.tile=m.Tile(1,0);
            enemy.tile=m.Tile(12,9);
            enemy.hp=2*(tank.Spec.damage+foot.Spec.damage+gun.Spec.damage);
            Check(!m.SetAmbush(tank,true),"No open ground ambush");
            woods.SetTerrain(GroundType.Forest);
            heli.tile=woods;
            Check(!m.SetAmbush(heli,true),"Aircraft cannot hide");
            heli.tile=m.Tile(1,0);
            m.RefreshVision();
            Check(m.Order(gun,enemy.tile,enemy)&&m.SetAmbush(gun,true)&&gun.focus==null&&gun.goal==null,
                "Ambush cancels attack orders");
            m.SetHoldFire(foot,true);
            Check(m.SetAmbush(foot,true)&&!foot.holdFire&&m.SetAmbush(tank,true),"Arm stack");
            m.Tick();
            Check(gun.shots==0&&gun.target==null&&m.Spotted(enemy),"Wait even with a target at three");
            Check(m.Order(enemy,m.Tile(11,9)),"Approach forest");
            for(int i=0;i<Battle.Hz*4&&enemy.hp>0;i++)m.Tick();
            Check(enemy.Location.Distance(woods)==2&&enemy.hp==0&&enemy.shots==0,"Ambush precedes return fire");
            foreach(var u in new[]{tank,foot,gun})
                Check(u.ambushTick==m.Ticks&&u.shots==1&&u.lastVictim==enemy&&!u.Ambushing&&
                    m.ExposureLeft(u)>0,"Synchronized ambush "+u.kind);

            m=Empty();
            tank=Recruit(m,Kind.Tank);
            gun=Recruit(m,Kind.Artillery);
            enemy=Recruit(m,Kind.Tank,2);
            heli=Recruit(m,Kind.Heli);
            tank.tile=gun.tile=m.Tile(17,10);
            tank.tile.SetTerrain(GroundType.Forest);
            heli.tile=m.Tile(14,8);
            enemy.tile=m.Tile(15,10);
            enemy.tile.SetTerrain(GroundType.Plain);
            m.Tile(16,10).SetTerrain(GroundType.Hill);
            m.SetHoldFire(heli,true);
            m.SetHoldFire(enemy,true);
            m.RefreshVision();
            Check(!m.SetAmbush(tank,true),"Enemy base detects nearby forest");
            m.Tile(18,10).SetTerrain(GroundType.Hill);
            m.RefreshVision();
            Check(m.SetAmbush(tank,true)&&m.SetAmbush(gun,true),"Arm behind ridges");
            m.Tile(18,10).SetTerrain(GroundType.Plain);
            m.Tick();
            Check(tank.Ambushing&&tank.shots==0&&gun.lastVictim==enemy&&gun.shots==1,
                "Ambush respects ridge and ignores bases");
            m.Tile(16,10).SetTerrain(GroundType.Plain);
            enemy.tile=m.Tile(16,10);
            Check(!m.SetAmbush(gun,true),"No immediate repeat barrage");
            m.Tick();
            Check(tank.shots==1,"Armed tank triggers at close range");
            m.SetHoldFire(tank,true);
            m.SetHoldFire(gun,true);
            enemy.tile=m.Tile(14,10);
            m.Tile(18,10).SetTerrain(GroundType.Hill);
            Advance(m,StrategyMatch.ExposureSeconds*Battle.Hz);
            Check(m.SetAmbush(gun,true),"Rearm concealed battery");
            enemy.tile=m.Tile(16,10);
            m.Tick();
            Check(gun.Ambushing&&gun.shots==1,"Minimum range still applies");
            Check(m.SetAmbush(gun,false)&&!gun.Ambushing,"Cancel ambush");
            enemy.tile=m.Tile(14,10);
            m.RefreshVision();
            Check(m.SetAmbush(tank,true)&&m.Order(tank,m.Tile(17,11))&&!tank.Ambushing,"Move cancels ambush");
            m.SetHoldFire(gun,true);
            m.Tick();
            Check(tank.next!=null&&!m.SetAmbush(tank,true),"No ambushing in transit");
        }

        static void AmbushDamage()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Tank,Kind.Destroyer,Kind.Artillery,Kind.Rocket})
            {
                var m=Empty();
                var shooter=Recruit(m,kind,team);
                var target=Recruit(m,Kind.Tank,3-team);
                var neighbor=Recruit(m,Kind.Tank,3-team);
                shooter.tile=m.Tile(9,9);
                shooter.tile.SetTerrain(GroundType.Forest);
                target.tile=m.Tile(13,9);
                neighbor.tile=m.Tile(12,9);
                for(int x=10;x<=12;x++)m.Tile(x,9).SetTerrain(GroundType.Plain);
                m.SetHoldFire(target,true);
                m.SetHoldFire(neighbor,true);
                m.RefreshVision();
                Check(m.SetAmbush(shooter,true),"Prepare damage test");
                target.tile=m.Tile(11,9);
                m.Tick();
                int normal=kind==Kind.Destroyer?Rules.Round(shooter.Spec.damage*1.6):shooter.Spec.damage;
                int splash=Rules.Indirect(kind)?normal/2:0;
                Check(shooter.shots==1&&target.hp==target.Spec.hp-2*normal&&neighbor.hp==neighbor.Spec.hp-2*splash,
                    $"Double first shot and splash for team {team} {kind}");
                target.hp=target.Spec.hp;
                int before=neighbor.hp;
                Advance(m,shooter.ready-m.Ticks);
                Check(shooter.shots==2&&target.hp==target.Spec.hp-normal&&neighbor.hp==before-splash,
                    $"Normal follow-up for team {team} {kind}");
            }
            var match=Empty();
            var tank=Recruit(match,Kind.Tank);
            var enemy=Recruit(match,Kind.Tank,2);
            tank.tile=match.Tile(9,9);
            tank.tile.SetTerrain(GroundType.Forest);
            match.Tile(10,9).SetTerrain(GroundType.Plain);
            enemy.tile=match.Tile(12,9);
            match.SetHoldFire(enemy,true);
            match.RefreshVision();
            Check(match.SetAmbush(tank,true),"Prepare miss test");
            enemy.tile=match.Tile(11,9);
            enemy.tile.SetTerrain(GroundType.Hill);
            do{tank.shots++;}while(!match.StoppedByCover(tank,enemy));
            tank.shots--;
            match.Tick();
            Check(tank.missed&&enemy.hp==enemy.Spec.hp&&!tank.Ambushing,"Miss consumes ambush");
            enemy.tile.SetTerrain(GroundType.Plain);
            Advance(match,tank.ready-match.Ticks);
            Check(enemy.hp==enemy.Spec.hp-tank.Spec.damage,"No bonus after a missed opener");
        }

        static void Reambush()
        {
            foreach(int team in new[]{1,2})
            {
                var m=Empty();
                var shooter=Recruit(m,Kind.Tank,team);
                var patrol=Recruit(m,Kind.Tank,3-team);
                shooter.tile=m.Tile(9,9);
                shooter.tile.SetTerrain(GroundType.Forest);
                for(int x=10;x<=13;x++)m.Tile(x,9).SetTerrain(GroundType.Plain);
                patrol.tile=m.Tile(12,9);
                m.SetHoldFire(patrol,true);
                m.RefreshVision();
                Check(m.SetAmbush(shooter,true),"First ambush without waiting");
                patrol.tile=m.Tile(11,9);
                m.Tick();
                Check(shooter.ambushTick==m.Ticks&&!m.SetAmbush(shooter,true),"No immediate second ambush");
                Advance(m,shooter.ready-m.Ticks);
                Check(shooter.shots==2,"Automatic follow-up");
                m.SetHoldFire(shooter,true);
                patrol.tile=m.Tile(13,9);
                Advance(m,5*Battle.Hz-1);
                Check(!m.Spotted(shooter,3-team)&&!m.SetAmbush(shooter,true)&&shooter.holdFire,
                    "Even a hidden shooter must wait five seconds after its latest shot");
                m.Tick();
                Check(m.SetAmbush(shooter,true),"Ready on the five-second boundary");
                patrol.tile=m.Tile(11,9);
                m.Tick();
                Check(shooter.ambushTick==m.Ticks&&shooter.shots==3,"Second ambush triggers");
                m.SetHoldFire(shooter,true);
                Advance(m,5*Battle.Hz);
                Check(m.AmbushWait(shooter)==0&&!m.SetAmbush(shooter,true),"Patrol still sees the shooter");
                patrol.tile=m.Tile(12,9);
                m.RefreshVision();
                Check(m.SetAmbush(shooter,true),"Can rearm when patrol loses contact");
            }
        }

        static void AutoAmbush()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Tank,Kind.Infantry})
            {
                var m=Empty();
                var guard=Recruit(m,kind,team);
                var patrol=Recruit(m,Kind.Tank,3-team);
                for(int x=9;x<=12;x++)m.Tile(x,9).SetTerrain(GroundType.Plain);
                guard.tile=m.Tile(9,9);
                patrol.tile=m.Tile(11,9);
                m.SetHoldFire(patrol,true);
                m.RefreshVision();
                Check(!m.SetAmbush(guard,true,true),"No automatic ambush in open ground");
                guard.tile.SetTerrain(GroundType.Forest);
                m.RefreshVision();
                Check(!m.SetAmbush(guard,true,true),"No automatic ambush while detected");
                if(kind==Kind.Infantry)
                {
                    m.Tick();
                    Check(guard.Range==1&&guard.shots==0,"Ordinary infantry cannot fire at two");
                }
                patrol.tile=m.Tile(12,9);
                m.RefreshVision();
                Check(m.SetAmbush(guard,true,true),"Arm automatic ambush");
                for(int round=1;round<=2;round++)
                {
                    patrol.tile=m.Tile(11,9);
                    m.Tick();
                    Check(guard.shots==round&&guard.ambushTick==m.Ticks&&guard.holdFire&&guard.Rearming&&
                        patrol.hp==patrol.Spec.hp-round*2*guard.Spec.damage,"Automatic opening shot and ceasefire");
                    if(round==1)patrol.tile=m.Tile(12,9);
                    Advance(m,5*Battle.Hz-1);
                    Check(guard.Rearming&&guard.shots==round,"Wait for full silence period");
                    m.Tick();
                    if(round==2)
                    {
                        int hp=patrol.Spec.hp-round*2*guard.Spec.damage;
                        Check(guard.AmbushCombat&&guard.AutoAmbush&&!guard.holdFire&&guard.shots==round+1&&
                            guard.lastShotTick==m.Ticks&&patrol.hp==hp-guard.Spec.damage,
                            "Resume normal fire at exactly five seconds while observed at two");
                        Advance(m,guard.ready-m.Ticks);
                        Check(guard.shots==round+2&&patrol.hp==hp-2*guard.Spec.damage,
                            "Return fire uses ordinary reload and damage");
                        if(kind==Kind.Infantry)
                            Check(guard.Range==2&&!guard.InRange(3)&&!guard.InRange(2,newOrder:true),
                                "Two-tile infantry range is limited to automatic return fire");
                        patrol.tile=m.Tile(12,9);
                        Advance(m,5*Battle.Hz-1);
                        Check(guard.Rearming&&guard.shots==round+2&&m.Spotted(guard,3-team),
                            "Distant observation of gunfire does not prolong combat");
                        Check(guard.Range==StrategyUnit.Reach(kind),"Restore normal range after contact ends");
                        m.Tick();
                    }
                    Check(guard.Ambushing&&guard.AutoAmbush&&!guard.holdFire,"Automatic rearm when concealed");
                }
                patrol.tile=m.Tile(11,9);
                patrol.tile.SetTerrain(GroundType.Hill);
                do{guard.shots++;}while(!m.StoppedByCover(guard,patrol));
                guard.shots--;
                m.Tick();
                Check(guard.missed&&guard.Rearming,"Miss also starts automatic ceasefire");
                m.SetHoldFire(guard,true);
                patrol.tile=m.Tile(12,9);
                Advance(m,5*Battle.Hz);
                Check(guard.holdFire&&!guard.AutoAmbush,"Manual hold overrides automatic rearm");
                Check(m.SetAmbush(guard,true,true)&&m.Order(guard,m.Tile(10,9))&&!guard.AutoAmbush,
                    "Movement cancels automatic ambush");
            }
        }

        internal static StrategyMatch ForestPatrol(out StrategyUnit patrol,out StrategyUnit guard,out StrategyUnit column)
        {
            // The AI must pick the post, reach it and arm the ambush unaided.
            var m=new StrategyMatch();
            m.Units.Clear();
            foreach(var tile in m.Tiles)if(!tile.sea)tile.SetTerrain(GroundType.Plain);
            var woods=m.Tile(11,9);
            woods.SetTerrain(GroundType.Forest);
            m.Tile(10,9).SetTerrain(GroundType.Road);
            patrol=Recruit(m,Kind.Tank);
            guard=Recruit(m,Kind.Infantry,2);
            column=Recruit(m,Kind.Artillery,2);
            patrol.tile=m.Tile(8,9);
            guard.tile=m.Tile(12,9);
            column.tile=m.Tile(20,10);
            foreach(var b in m.Bases)if(b.team==2)b.gold=0;
            Advance(m,22*Battle.Hz);
            return m;
        }

        static void EnemyAmbush()
        {
            var m=ForestPatrol(out var patrol,out var guard,out var column);
            var woods=m.Tile(11,9);
            Check(guard.tile==woods&&guard.Ambushing&&!m.Spotted(guard)&&guard.shots==0,"AI waits hidden at three");
            Check(!column.Ambushing&&column.goal!=null,"Keep forces advancing");
            m.SetHoldFire(patrol,true);
            Check(m.Order(patrol,m.Tile(9,9)),"Player approach");
            for(int i=0;i<Battle.Hz*4&&guard.ambushTick<0;i++)m.Tick();
            Check(guard.ambushTick==m.Ticks&&guard.lastVictim==patrol&&patrol.Location.Distance(woods)==2&&
                patrol.hp==patrol.Spec.hp-2*guard.Spec.damage,"AI doubles opening damage at two");
            Check(guard.Rearming&&guard.ambushPost==woods&&m.Spotted(guard)&&
                m.ExposureLeft(guard)==StrategyMatch.ExposureSeconds*Battle.Hz,"AI reveal after first shot");
            Check(!m.SetAmbush(guard,true),"AI cannot immediately rearm");
            Advance(m,5*Battle.Hz-1);
            Check(guard.Rearming&&guard.shots==1&&guard.tile==woods,"AI observes full ceasefire");
            m.Tick();
            Check(guard.AmbushCombat&&guard.shots==2&&guard.lastVictim==patrol&&guard.ambushPost==woods&&
                patrol.Location.Distance(woods)==2,"AI infantry resumes fire at two");
            Advance(m,guard.ready-m.Ticks);
            Check(guard.shots==3&&guard.lastVictim==patrol&&patrol.Location.Distance(woods)==2,
                "AI infantry keeps firing at two");
            Check(m.Order(patrol,m.Tile(8,9)),"Player withdrawal");
            Advance(m,9*Battle.Hz);
            Check(guard.Ambushing&&guard.AutoAmbush&&guard.shots>=3,"AI automatically rearms");
            int shots=guard.shots;
            Check(m.Order(patrol,m.Tile(9,9)),"Second player approach");
            Advance(m,3*Battle.Hz);
            Check(guard.Rearming&&guard.shots==shots+1&&guard.lastVictim==patrol,"AI repeats ambush");

            foreach(bool recall in new[]{false,true})
            {
                m=new StrategyMatch();
                Advance(m,18*Battle.Hz);
                guard=m.Units.Find(u=>u.team==2&&u.Ambushing);
                Check(guard!=null,"Opening forest guard");
                if(recall)m.Bases[5].hitUntil=m.Ticks+Battle.Hz*4;
                Advance(m,(recall?1:17)*Battle.Hz);
                Check(!guard.Ambushing&&guard.ambushPost==null&&guard.goal!=null&&
                    (!recall||guard.goal==m.Bases[5].tile),"AI recalls guard for defense or timeout");
            }
        }

        static void ForestRoutes()
        {
            foreach(int team in new[]{1,2})
            foreach(var kind in new[]{Kind.Infantry,Kind.Tank,Kind.Artillery,Kind.Medic,Kind.Repair})
            {
                var m=StrategyMatch.CreateSurvival(4,team,0);
                m.TurretsEnabled=false;
                foreach(var cell in m.Tiles)if(!cell.sea)cell.SetTerrain(GroundType.Plain);
                var t=m.Tile(12,12);
                t.SetTerrain(GroundType.Forest);
                var u=m.TestSpawn(t,team,kind);
                m.HoldPosition(u);
                m.IgniteForest(t,3-team,1);
                m.Tick();
                Check(u.next!=null&&u.fireOrigin==t,"Both sides evacuate "+kind);
                Advance(m,u.Duration+1);
                Check(u.tile!=t&&u.next==null&&u.HoldingPosition,"Refuge holds "+kind);
                Advance(m,12*Battle.Hz);
                Check(u.tile==t&&u.next==null&&u.fireOrigin==null&&u.HoldingPosition,"Return after forest fire "+kind);

                var from=m.Tile(10,12);
                var goal=m.Tile(14,12);
                u.tile=from;
                u.hp=u.Spec.hp;
                m.RefreshVision();
                m.IgniteForest(t,3-team,m.Ticks);
                var path=new List<StrategyTile>();
                Check(m.Preview(u,goal,null,path)&&path.Count>4&&!path.Contains(t),"Forest detour "+kind);
                Check(m.Order(u,goal),"Detour order");
                var next=path[0];
                m.Tick();
                Check(u.next==next,"Detour matches preview");
                Advance(m,7);
                next.SetTerrain(GroundType.Forest);
                m.IgniteForest(next,3-team,m.Ticks+1);
                m.Tick();
                Check(u.next==from&&u.goal==goal,"Mid-step turn around");
                Advance(m,30*Battle.Hz);
                Check(u.Location==goal&&u.hp==u.Spec.hp,"Complete original order without injury");
                m.HoldPosition(u);
                var blocked=m.Tile(13,12);
                blocked.SetTerrain(GroundType.Forest);
                m.IgniteForest(blocked,3-team,m.Ticks);
                Check(m.Order(u,blocked),"Temporary blockage keeps order");
                Advance(m,2*Battle.Hz);
                Check(u.next==null&&u.goal==blocked&&u.tile==goal,"Wait for burning goal");
                Advance(m,11*Battle.Hz);
                Check(u.tile==blocked&&u.hp==u.Spec.hp,"Enter after fire subsides");
            }
        }

        static void ForestHazard()
        {
            var m=Empty();
            var t=m.Tile(9,9);
            var edge=m.Tile(10,9);
            foreach(var tile in m.Tiles)if(tile.Distance(t)<=3)tile.SetTerrain(GroundType.Plain);
            t.SetTerrain(GroundType.Forest);
            edge.SetTerrain(GroundType.Forest);
            var infantry=m.TestSpawn(t,1,Kind.Infantry);
            var tank=m.TestSpawn(t,1,Kind.Tank);
            var heli=m.TestSpawn(t,1,Kind.Heli);
            var observer=m.TestSpawn(m.Tile(12,9),2,Kind.Infantry);
            observer.fireMode=FireMode.Hold;
            foreach(var u in m.Units)u.fireMode=FireMode.Hold;
            m.RefreshVision();
            Check(!m.Spotted(infantry,2)&&t.HitChance==60,"Intact canopy");
            int hp=infantry.hp,armor=tank.hp,air=heli.hp;
            m.IgniteForest(t,2,1);
            // Isolate this hex to measure the full damage when there is no exit.
            var exits=t.neighbors;
            t.neighbors=Array.Empty<int>();
            m.Tick();
            Check(m.Spotted(infantry,2)&&!infantry.InForest&&t.HitChance==100&&!edge.Scorched,"Canopy destroyed");
            m.IgniteForest(t,2,2);
            Advance(m,19);
            Check(infantry.hp==hp-10&&tank.hp==armor-6&&heli.hp==air,"Fire pulses once per hex");
            Advance(m,31);
            Check(edge.Scorched&&m.Woods.Hot(edge.id,m.Ticks),"Neighbour ignited");
            Advance(m,100);
            Check(infantry.hp==hp-70&&tank.hp==armor-42&&t.Scorched&&!m.Woods.Hot(t.id,m.Ticks),"Cold charcoal");
            t.neighbors=exits;
            Advance(m,150);
            Check(t.HitChance==60&&!m.Spotted(infantry,2)&&edge.Scorched&&infantry.hp==hp-70,"Independent regrowth");

            var ai=new StrategyMatch();
            ai.Units.Clear();
            t=ai.Tile(9,9);
            t.SetTerrain(GroundType.Forest);
            foreach(int id in t.neighbors)ai.Tiles[id].SetTerrain(GroundType.Plain);
            var guard=ai.TestSpawn(t,2,Kind.Tank);
            guard.fireMode=FireMode.AutoAmbush;
            guard.HoldingPosition=true;
            ai.IgniteForest(t,1,1);
            ai.Tick();
            Check(guard.next!=null&&!guard.Ambushing&&!guard.next.Scorched,"AI abandons burning ambush");
            Advance(ai,guard.Duration+2);
            Check(guard.Location!=t&&guard.fireOrigin==t,"AI waits outside the fire");
        }

        static void ForestFire()
        {
            var m=Empty();
            var ambush=Recruit(m,Kind.Destroyer,2);
            var silent=Recruit(m,Kind.Infantry,2);
            var tank=Recruit(m,Kind.Tank);
            // A tank destroyer has the reach to return fire without igniting the forest.
            var gun=Recruit(m,Kind.Destroyer);
            ambush.tile=silent.tile=m.Tile(9,9);
            ambush.tile.SetTerrain(GroundType.Forest);
            tank.tile=gun.tile=m.Tile(12,9);
            for(int x=10;x<=12;x++)m.Tile(x,9).SetTerrain(GroundType.Plain);
            m.RefreshVision();
            int duration=StrategyMatch.ExposureSeconds*Battle.Hz;
            Check(m.Visible(ambush.tile)&&!m.Spotted(ambush),"Forest initially concealed");
            m.SetHoldFire(ambush,true);
            m.Tick();
            Check(ambush.shots==0&&!m.Spotted(ambush),"Hold fire preserves camouflage");
            m.SetHoldFire(ambush,false);
            m.Tick();
            Check(m.ExposureLeft(ambush)==duration&&m.Spotted(ambush)&&!m.Spotted(silent)&&gun.shots==0,
                "Only shooter revealed, after the volley");
            Check(m.Order(gun,ambush.tile,ambush),"Shared sight permits counterfire");
            m.Tick();
            Check(gun.shots==1&&gun.target==ambush&&m.ExposureLeft(ambush)==duration-1,"Return fire");
            gun.ready=int.MaxValue; // Keep the observer alive for the full exposure timer.
            Advance(m,ambush.ready-m.Ticks);
            Check(ambush.shots==2&&m.ExposureLeft(ambush)==duration,"Last shot renews exposure");
            m.SetHoldFire(ambush,true);
            var midway=m.Tile(10,9);
            midway.SetTerrain(GroundType.Hill);
            m.RefreshVision();
            Check(!m.Spotted(ambush)&&gun.focus==null,"Exposure respects ridges");
            midway.SetTerrain(GroundType.Plain);
            m.RefreshVision();
            Check(m.Order(gun,ambush.tile,ambush),"Reacquire while exposed");
            Advance(m,duration-1);
            Check(ambush.shots==2&&m.Spotted(ambush)&&m.ExposureLeft(ambush)==1,"Visible until last tick");
            m.Tick();
            Check(!m.Spotted(ambush)&&gun.focus==null&&gun.target==null&&
                !m.Order(gun,ambush.tile,ambush),"Conceal again on expiry");
            tank.tile=m.Tile(11,9);
            m.RefreshVision();
            Check(m.Spotted(ambush)&&m.Spotted(silent),"Close patrol still detects both");
            Check(m.Order(ambush,tank.tile,tank)&&!ambush.holdFire,"Attack order releases hold");
        }

        static void RidgeFire()
        {
            var m=Empty();
            foreach(var tile in m.Tiles)if(!tile.sea)tile.SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            var gun=Recruit(m,Kind.Artillery);
            var rockets=Recruit(m,Kind.Rocket);
            var spotter=Recruit(m,Kind.Fighter);
            var enemy=Recruit(m,Kind.Tank,2);
            var ridge=m.Tile(10,9);
            ridge.SetTerrain(GroundType.Hill);
            tank.tile=gun.tile=rockets.tile=m.Tile(9,9);
            enemy.tile=m.Tile(11,9);
            spotter.tile=m.Tile(0,0);
            int hp=enemy.hp;
            m.Tick();
            Check(!m.Spotted(enemy)&&enemy.hp==hp&&gun.shots==0&&rockets.shots==0,"No blind fire over ridge");
            spotter.tile=m.Tile(8,9);
            m.RefreshVision();
            var path=new System.Collections.Generic.List<StrategyTile>();
            Check(m.Spotted(enemy)&&m.Preview(tank,enemy.tile,enemy,path)&&path.Count>0&&
                m.ClearSight(path[path.Count-1],enemy.tile),"Tank routes to a clear shot");
            Check(m.Preview(gun,enemy.tile,enemy,path)&&path.Count==0&&m.Order(gun,enemy.tile,enemy),
                "Battery can fire from sheltered position");
            m.Tick();
            Check(tank.shots==0&&tank.target==null&&tank.ready==0,"Ridge blocks direct fire despite spotter");
            Check(gun.shots==1&&rockets.shots==1&&gun.next==null&&
                enemy.hp==hp-gun.Spec.damage-rockets.Spec.damage,"Shared sight enables both indirect weapons");
            spotter.tile=m.Tile(0,0);
            gun.ready=rockets.ready=0;
            m.Tick();
            Check(gun.shots==1&&rockets.shots==1&&gun.focus==null&&rockets.target==null,"Stop barrage on loss of sight");
            spotter.tile=m.Tile(8,9);
            gun.ready=rockets.ready=int.MaxValue;
            m.RefreshVision();
            Check(m.Order(tank,enemy.tile,enemy),"Attack behind ridge");
            m.Tick();
            Check(tank.next!=null&&tank.shots==0,"Reposition before firing");
            for(int i=0;i<Battle.Hz*10&&tank.shots==0;i++)m.Tick();
            Check(tank.shots>0&&m.ClearSight(tank.Location,enemy.Location),"Shoot after clearing ridge");

            m=Empty();
            var fort=m.Bases[5];
            tank=Recruit(m,Kind.Tank);
            gun=Recruit(m,Kind.Artillery);
            spotter=Recruit(m,Kind.Fighter);
            tank.tile=gun.tile=m.Tile(fort.tile.col-2,fort.tile.row);
            m.Tile(fort.tile.col-1,fort.tile.row).SetTerrain(GroundType.Hill);
            int gold=fort.gold,fortHp=fort.HP;
            m.Tick();
            Check(!m.Visible(fort.tile)&&fort.gold==gold&&fort.HP==fortHp&&gun.shots==0,"No blind bombardment of known HQ");
            spotter.tile=tank.tile;
            m.RefreshVision();
            Check(m.Preview(tank,fort.tile,null,path)&&path.Count>0&&m.Preview(gun,fort.tile,null,path)&&path.Count==0,
                "Direct and indirect siege routes");
            m.Tick();
            Check(tank.shots==0&&gun.targetBase==fort&&fort.HP==fortHp-gun.Spec.damage&&fort.gold==gold,"Only indirect siege over ridge");
        }

        static void TerrainRules()
        {
            var m=Empty();
            var tank=Recruit(m,Kind.Tank);
            var gun=Recruit(m,Kind.Artillery);
            var target=Recruit(m,Kind.Infantry,2);
            var plane=Recruit(m,Kind.Heli,2);
            var plain=m.Tile(5,9);
            var hill=m.Tile(6,9);
            var end=m.Tile(7,9);
            plain.SetTerrain(GroundType.Plain);
            end.SetTerrain(GroundType.Plain);
            hill.SetTerrain(GroundType.Hill);
            var forest=m.Tile(6,8);
            forest.SetTerrain(GroundType.Forest);
            tank.tile=plain;
            int normal=tank.TravelTicks(plain);
            Check(tank.TravelTicks(hill)==2*normal&&tank.TravelTicks(forest)==normal&&
                plane.TravelTicks(hill)==plane.TravelTicks(plain),"Hill entry speed");
            Check(m.Order(tank,hill),"Hill order");
            Advance(m,normal);
            Check(tank.Location==plain&&tank.next==hill,"Cover before halfway");
            Advance(m,1);
            Check(tank.Location==hill,"Cover from halfway");
            Advance(m,normal);
            Check(tank.tile==hill&&tank.next==null&&m.Order(tank,plain),"Hill exit order");
            Advance(m,normal+1);
            Check(tank.tile==plain&&tank.next==null,"Hill exit uses normal speed");
            m.Tile(6,10).SetTerrain(GroundType.Road);
            m.Tile(7,10).SetTerrain(GroundType.Road);
            var route=new System.Collections.Generic.List<StrategyTile>();
            Check(m.Preview(tank,end,null,route)&&!route.Contains(hill)&&route.Count==3,"Prefer faster road detour");
            foreach(var t in new[]{plain,forest,hill})
            {
                target.tile=t;
                plane.tile=t;
                int hits=0;
                for(int i=1;i<=10000;i++)
                {
                    tank.shots=gun.shots=i;
                    if(!m.StoppedByCover(tank,target))hits++;
                    Check(!m.StoppedByCover(gun,target)&&!m.StoppedByCover(tank,plane),"Indirect and air bypass");
                }
                int expected=t==plain?10000:t==forest?6000:4000;
                Check(Math.Abs(hits-expected)<200,"Terrain hit rate "+t.terrain+" "+hits);
            }
            target.tile=hill;
            while(!m.StoppedByCover(tank,target))tank.shots++;
            tank.shots--;
            int before=target.hp;
            plane.tile=m.Tile(18,0);
            m.Tick();
            Check(tank.missed&&target.coveredUntil>m.Ticks&&target.hp==before,"Blocked shot dealt damage");
        }
        static void MovementAndCombat()
        {
            var m = Empty();
            foreach (var tile in m.Tiles)
            {
                Check(tile.neighbors.Length <= 6, "Hex degree");
                foreach (int id in tile.neighbors)
                    Check(id != tile.id && Array.IndexOf(m.Tiles[id].neighbors, tile.id) >= 0, "Hex adjacency");
            }
            var tank = Recruit(m, Kind.Tank);
            var ship = Recruit(m, Kind.Frigate);
            var jet = Recruit(m, Kind.Fighter);
            var land = m.Tile(3, 4);
            var water = m.Tile(3, 0);
            Check(!m.Order(tank, water) && !m.Order(ship, land), "Terrain restrictions");
            Check(m.Order(tank, land) && m.Order(ship, water) && m.Order(jet, water), "Combined orders");
            Advance(m, 30 * 20);
            Check(tank.tile == land && ship.tile == water && jet.tile == water, "Land, sea and air movement");

            m = Empty();
            tank = Recruit(m, Kind.Tank);
            var enemy = Recruit(m, Kind.Infantry, 2);
            tank.tile = m.Tile(3, 4);
            enemy.tile = m.Tile(4, 4);
            m.RefreshVision();
            var hp = enemy.hp;
            Check(m.Order(tank, enemy.tile, enemy), "Attack order");
            Advance(m, 3 * 20);
            Check(tank.shots > 0 && enemy.hp < hp, "Automatic combat");
            var fighter = Recruit(m,Kind.Fighter);
            Check(!m.Order(fighter,enemy.tile,enemy),"Fighter attacking ground unit");
            var heli = Recruit(m,Kind.Heli,2);
            Check(!m.Order(fighter,heli.tile,heli),"Cannot intercept unseen aircraft");
            heli.tile=m.Tile(7,2);
            m.RefreshVision();
            Check(m.Order(fighter,heli.tile,heli),"Air intercept order");
            Advance(m,15*20);
            Check(heli.hp==0,"Fighter failed to intercept");
        }

        static void BaseHealth()
        {
            foreach(int team in new[]{1,2})
            {
                var m=Empty();
                var site=m.Bases[team==1?1:5];
                Check(site.HP==200&&m.Bases[2].HP==0,"initial base health");
                site.gold=100;
                var squad=m.Produce(site,Kind.Infantry,team);
                Check(squad!=null&&site.gold==0&&site.HP==200,"spending cannot damage base");
                m.Units.Clear();
                var tank=Recruit(m,Kind.Tank,3-team);
                tank.tile=site.tile;
                tank.fireMode=FireMode.Hold;
                Advance(m,StrategyBase.Hold);
                Check(site.team==team&&site.held==0&&site.HP==200,"empty treasury is not a breach");
                site.gold=300;
                tank.fireMode=FireMode.Auto;
                m.Tick();
                Check(site.gold==300&&site.HP==200-tank.Spec.damage,"base attack only damages HP");
                m.Units.Clear();
                Advance(m,3*Battle.Hz);
                Check(site.gold==315&&site.HP==160,"income continues under fire");
                Advance(m,2*Battle.Hz);
                Check(site.gold==325&&site.HP==165,"independent base recovery");
                int missing=35;
                for(int level=2;level<=4;level++)
                {
                    site.gold=site.UpgradeCost;
                    Check(m.TestUpgrade(site,team)&&site.MaxHP==100+level*100&&site.HP==site.MaxHP-missing&&
                          site.gold==0,"upgrade preserves damage T"+level);
                    Advance(m,Battle.Hz);
                    missing-=4+level;
                    Check(site.HP==site.MaxHP-missing,"one second of recovery T"+level+" team "+team);
                }
                Advance(m,9*Battle.Hz);
                Check(site.HP==500&&site.gold==80,"T4 recovery cap");
            }
            var legacy=Empty();
            legacy.ConfigureTiers(true,true,true,false);
            var home=legacy.Bases[0];
            Check(home.HP==home.gold&&home.MaxHP==home.Capacity,"legacy battle rules");
            legacy.ConfigureTiers(true,true,true,true,false);
            home.tier=4;
            home.HP=400;
            Advance(legacy,Battle.Hz);
            Check(home.HP==405,"previous host uses flat recovery");
        }

        static void EscortOrders()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int x=2;x<=13;x++)At(x).SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            var lead=Recruit(m,Kind.Infantry);
            tank.tile=At(3);
            lead.tile=At(4);
            m.SetHoldFire(lead,true);
            m.HoldPosition(tank);
            Check(m.Order(lead,At(7))&&m.Escort(new(){lead,tank},lead)==1&&lead.goal==At(7)&&
                tank.Escorting&&!tank.HoldingPosition,"Keep selected leader's orders");
            Check(m.Escort(new(){lead},tank)==0&&lead.goal==At(7),"Reject mutual escort");
            Advance(m,15*Battle.Hz);
            Check(lead.tile==At(7)&&tank.tile.Distance(lead.tile)<=1&&tank.next==null&&
                tank.focus==lead&&tank.goal==lead.tile,"Follow and wait beside friendly unit");
            var enemy=Recruit(m,Kind.Infantry,2);
            enemy.tile=At(8);
            m.SetHoldFire(enemy,true);
            m.Tick();
            Check(tank.target==enemy&&tank.shots>0&&tank.focus==lead,"Fire without replacing escort focus");
            Advance(m,12*Battle.Hz);
            Check(enemy.hp<=0&&tank.Escorting&&tank.focus==lead,"Keep escort after kill");
            m.SetHoldFire(tank,true);
            Check(tank.Escorting&&m.Order(lead,At(3)),"Ceasefire preserves escort");
            Advance(m,4*lead.TravelTicks(At(3))+tank.TravelTicks(At(3))+2);
            Check(lead.tile==At(3)&&tank.tile.Distance(lead.tile)<=1&&tank.focus==lead&&tank.holdFire,
                $"Follow on return trip (leader {lead.tile.col}, escort {tank.tile.col}, next {tank.next?.col})");
            m.SetHoldFire(tank,false);
            Check(m.Order(tank,At(6))&&m.Escort(new(){tank},lead,true)==1&&tank.QueuedCount==1,"Queue escort");
            Advance(m,18*Battle.Hz);
            Check(tank.Escorting&&tank.tile.Distance(lead.tile)<=1,"Execute queued escort");
            m.Disband(new(){lead});
            Check(!tank.Escorting&&tank.goal==null&&tank.focus==null,"Release on leader removal");
            var guard=Recruit(m,Kind.Infantry);
            tank.tile=At(4);
            guard.tile=At(5);
            enemy=Recruit(m,Kind.Tank,2);
            enemy.tile=At(8);
            m.SetHoldFire(enemy,true);
            m.SetHoldFire(tank,true);
            Check(m.Escort(new(){guard},tank)==1,"Assign short-range guard");
            m.Tick();
            Check(guard.next!=null&&guard.next.Distance(enemy.tile)<3&&guard.focus==tank,"Intercept visible threat");
            for(int i=0;i<2*guard.TravelTicks(At(7))+2;i++)
            {
                m.Tick();
                Check(guard.Location.Distance(tank.tile)<=StrategyMatch.EscortRadius,"Stay near leader");
            }
            Check(guard.shots>0,"Reach firing range while escorting");
            enemy.tile=At(13);
            Advance(m,12*Battle.Hz);
            Check(guard.focus==tank&&guard.next==null&&guard.tile.Distance(tank.tile)<=1,"Regroup after lost contact");
            Check(m.Escort(new(){guard},enemy)==0&&m.Escort(new(){guard},guard)==0&&guard.focus==tank,
                "Reject enemy and self escort without losing current order");
            m.Halt(guard);
            Check(!guard.Escorting&&guard.goal==null,"Stop escort");
        }

        static void HoldPositionOrders()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int i=2;i<=12;i++)At(i).SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            var enemy=Recruit(m,Kind.Tank,2);
            tank.tile=At(4);
            enemy.tile=At(7);
            m.SetHoldFire(enemy,true);
            m.RefreshVision();
            Check(m.Order(tank,enemy.tile,enemy)&&m.Order(tank,At(3),append:true),"Pursue before holding");
            m.Tick();
            Check(tank.next!=null&&tank.focus==enemy,"Moving to firing position");
            m.HoldPosition(tank);
            Check(tank.HoldingPosition&&tank.tile==At(4)&&tank.next==null&&tank.goal==null&&
                tank.focus==null&&tank.QueuedCount==0,"Hold cancels pursuit and queued commands immediately");
            Advance(m,2*Battle.Hz);
            Check(tank.shots==0&&tank.target==null&&tank.tile==At(4),"Visible but outside range");
            enemy.tile=At(6);
            m.Tick();
            Check(tank.target==enemy&&tank.shots==1&&enemy.hp<enemy.Spec.hp,"Fire at maximum range");
            enemy.tile=At(7);
            Advance(m,4*Battle.Hz);
            Check(tank.target==null&&tank.shots==1&&tank.next==null&&tank.tile==At(4),"Do not follow retreating target");
            m.SetHoldFire(tank,true);
            enemy.tile=At(5);
            m.Tick();
            Check(tank.HoldingPosition&&tank.shots==1,"Ceasefire in place");
            m.HoldPosition(tank);
            m.Tick();
            Check(tank.shots==2&&tank.tile==At(4)&&!tank.holdFire,"Resume fire when target re-enters");
            m.HoldPosition(tank);
            m.Tick();
            Check(tank.shots==2,"Repeating hold respects reload");
            Check(m.Order(tank,At(2))&&!tank.HoldingPosition,"Move releases position");
            m.Tick();
            tank.elapsed=tank.Duration-1;
            var reached=tank.Location;
            m.HoldPosition(tank);
            Check(tank.tile==reached&&tank.next==null&&tank.elapsed==0,"Keep current hex past midpoint");
            m.Halt(tank);
            Check(!tank.HoldingPosition,"S releases hold");
            m.Units.Clear();
            var gun=Recruit(m,Kind.Artillery);
            enemy=Recruit(m,Kind.Infantry,2);
            gun.tile=At(5);
            enemy.tile=At(6);
            m.SetHoldFire(enemy,true);
            m.HoldPosition(gun);
            Advance(m,2*Battle.Hz);
            Check(gun.shots==0&&gun.next==null&&gun.tile==At(5),"Do not reposition inside minimum range");
            enemy.tile=At(7);
            m.Tick();
            Check(gun.shots==1&&gun.target==enemy,"Indirect fire in range");
            m.Units.Clear();
            var medic=Recruit(m,Kind.Medic);
            var foot=Recruit(m,Kind.Infantry);
            medic.tile=At(5);
            foot.tile=At(8);
            foot.hp=20;
            m.HoldPosition(medic);
            Advance(m,3*Battle.Hz);
            Check(medic.tile==At(5)&&medic.next==null&&medic.goal==null&&foot.hp==20,"No automatic support trip");
            foot.tile=At(6);
            Advance(m,Battle.Hz);
            Check(foot.hp>20&&medic.HoldingPosition&&medic.tile==At(5),"Treat adjacent allies only");
        }

        static void PatrolOrders()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int i=2;i<=12;i++)At(i).SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            tank.tile=At(4);
            void Leg(int from,int to)
            {
                Check(tank.Patrolling&&tank.goal==At(to),"Patrol leg destination");
                for(int i=0;i<45*Battle.Hz&&tank.goal==At(to);i++)m.Tick();
                Check(tank.tile==At(to)&&tank.goal!=At(to),$"Patrol {from} to {to}");
            }
            m.SetHoldFire(tank,true);
            Check(m.Order(tank,At(8),patrol:true)&&tank.patrolRoute[0]==At(4)&&!tank.holdFire,"Start patrol");
            var enemy=Recruit(m,Kind.Infantry,2);
            enemy.tile=At(6);
            enemy.fireMode=FireMode.Hold;
            m.Tick();
            Check(tank.next==null&&tank.target==enemy&&tank.goal==At(8)&&tank.shots>0,"Patrol engages");
            Leg(4,8);
            Check(enemy.hp<=0,"Patrol resumes after kill");
            Leg(8,4);
            Check(m.Order(tank,At(10),append:true,patrol:true)&&m.Order(tank,At(3),append:true,patrol:true),"Extend patrol");
            Check(tank.patrolRoute.Count==4&&tank.QueuedCount==0,"Keep route separate from one-time orders");
            for(int i=0;i<2;i++){Leg(4,8);Leg(8,10);Leg(10,3);Leg(3,4);}
            m.Halt(tank);
            Check(!tank.Patrolling&&tank.goal==null,"Stop patrol");
            Check(m.Order(tank,At(5))&&m.Order(tank,At(7),append:true,patrol:true)&&
                m.Order(tank,At(3),append:true,patrol:true),"Queue patrol after move");
            for(int i=0;i<15*Battle.Hz&&!tank.Patrolling;i++)m.Tick();
            Check(tank.patrolRoute[0]==At(5)&&tank.QueuedCount==0,"Depart from actual end of move");
            Leg(5,7);Leg(7,3);
            Check(m.Order(tank,At(9),append:true,attackMove:true),"Queue attack move after patrol");
            Leg(3,5);
            Check(!tank.Patrolling&&tank.AttackMoving&&tank.goal==At(9),"Leave patrol for queued attack move");
            Check(m.Order(tank,At(6),patrol:true)&&m.Order(tank,At(7))&&!tank.Patrolling,"Replace patrol");
            var foot=Recruit(m,Kind.Infantry);
            foot.tile=At(5);
            enemy=Recruit(m,Kind.Tank,2);
            enemy.fireMode=FireMode.Hold;
            enemy.tile=At(8);
            m.Halt(tank);
            m.SetHoldFire(tank,true);
            Check(m.Order(foot,At(2),patrol:true),"Patrol past contact");
            m.Tick();
            Check(foot.next!=null&&foot.next.Distance(enemy.tile)<3&&foot.goal==At(2),"Leave route to intercept");
            enemy.tile=At(12);
            for(int i=0;i<25*Battle.Hz&&foot.goal==At(2);i++)m.Tick();
            Check(foot.tile==At(2)&&foot.goal==At(5)&&foot.Patrolling,"Return after losing sight");
        }

        static void PopulationRules()
        {
            var m=Empty();
            var home=m.Bases[0];
            var second=m.Bases[1];
            Check(m.Population(1)==(0,48)&&m.Population(2)==(0,48),"initial capacity");
            for(Kind k=0;k<Kind.Count;k++)if(Rules.Deployable(k))
                Check(Rules.PopulationCost(k)>=2&&Rules.PopulationCost(k)<=6,"population cost "+k);
            for(int i=0;i<23;i++)m.Units.Add(new StrategyUnit{team=1,kind=Kind.Infantry,hp=100,id=1000+i,tile=m.Tile(6,8)});
            int funds=home.gold;
            Check(m.Produce(home,Kind.Tank,1)==null&&m.Dispatch(home,Kind.AA,m.Tile(7,8),null)==null&&
                home.gold==funds&&home.built==0&&m.Units.Count==23,"reject excess without spending");
            var foot=m.Produce(home,Kind.Infantry,1);
            Check(foot!=null&&m.Population(1)==(48,48)&&m.Produce(second,Kind.Infantry,1)==null,"shared exact limit");
            second.team=2;
            Check(m.Population(1)==(48,24)&&m.Population(2)==(0,72)&&foot.hp>0&&
                m.Produce(home,Kind.Infantry,1)==null,"base loss retains army");
            second.team=1;
            Check(m.TestUpgrade(home,1)&&m.Population(1)==(48,56),"upgrade expands");
            m.Disband(new(){foot});
            m.Units[0].hp=0;
            home.gold=home.Capacity;
            Check(m.Population(1)==(44,56)&&m.Produce(home,Kind.Heli,1)!=null&&m.Population(1)==(48,56),"release and rebuild");
            foreach(var site in m.Bases){site.team=1;site.tier=4;}
            Check(m.Population(1).capacity==200,"hard population limit");
        }

        static void CancelWaypoint()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int x=2;x<=14;x++)At(x).SetTerrain(GroundType.Plain);
            var scout=Recruit(m,Kind.Heli);
            var home=m.Bases[0];
            scout.tile=At(3);
            m.Order(scout,At(5),attackMove:true);
            m.Order(scout,At(6),append:true);
            m.Order(scout,At(7),append:true,patrol:true);
            m.Order(scout,At(6),append:true,attackMove:true);
            m.Order(scout,At(8),append:true,waypoint:At(9));
            var original=scout.pending.ToArray();
            m.Tick();
            var hop=scout.next;
            Check(!m.CancelOrderAt(scout,At(5))&&m.CancelOrderAt(scout,At(6))&&scout.QueuedCount==3&&
                scout.pending.Peek()==original[0]&&scout.pending.ToArray()[1]==original[1]&&
                scout.pending.ToArray()[2]==original[3]&&scout.AttackMoving&&scout.next==hop,"only topmost duplicate removed");
            Check(m.CancelOrderAt(scout,At(9))&&scout.QueuedCount==2&&scout.goal==At(5),"cancel shared formation point");
            m.Order(scout,At(5),patrol:true);
            foreach(int x in new[]{7,9,11})m.Order(scout,At(x),append:true,patrol:true);
            for(int i=0;i<60*Battle.Hz&&scout.goal!=At(9);i++)m.Tick();
            m.Tick();
            hop=scout.next;
            Check(scout.goal==At(9)&&!m.CancelOrderAt(scout,At(9))&&!m.CancelOrderAt(scout,At(5))&&
                m.CancelOrderAt(scout,At(7))&&scout.patrolIndex==2&&scout.patrolRoute[2]==scout.goal&&
                scout.next==hop&&scout.patrolRoute[3]==At(11),"keep current patrol leg when earlier point removed");
            m.SetRallyPoint(home,At(5),1,hold:true);
            m.SetRallyPoint(home,At(6),1,true,attackMove:true);
            m.SetRallyPoint(home,At(7),1,true,patrol:true);
            m.SetRallyLeader(home,scout,1,true);
            Check(!m.CancelRallyAt(home,At(6),2)&&!m.CancelRallyAt(home,At(14),1)&&
                m.CancelRallyAt(home,At(6),1)&&home.rallyLeader==scout&&home.RallyCount==3&&
                home.rallyWaypoints[0].hold&&home.rallyWaypoints[1].patrol,"keep other rally modes and leader");
            Check(m.CancelRallyAt(home,scout.Location,1)&&home.rallyPatrol&&home.rallyPoint==At(7)&&
                m.CancelRallyAt(home,At(7),1)&&home.rallyHold&&home.rallyPoint==At(5),"restore intermediate order type");
            var defender=Recruit(m,Kind.Heli);
            Check(defender.HoldOnArrival&&defender.goal==At(5)&&defender.QueuedCount==0,"inherit remaining order");
        }

        static void ClearUnitQueue()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int x=2;x<=14;x++)At(x).SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            var enemy=Recruit(m,Kind.Tank,2);
            tank.tile=At(4);enemy.tile=At(6);
            m.SetHoldFire(enemy,true);
            m.RefreshVision();
            Check(m.Order(tank,At(8),attackMove:true)&&m.Order(tank,At(11),append:true)&&
                m.Order(tank,At(9),append:true,attackMove:true)&&m.Order(tank,At(7),append:true,patrol:true)&&
                m.Order(tank,enemy.tile,enemy,append:true),"arm mixed queue");
            m.Tick();
            int ready=tank.ready;
            Check(tank.target==enemy&&m.ClearQueuedOrders(tank)&&tank.QueuedCount==0&&tank.goal==At(8)&&
                tank.AttackMoving&&tank.target==enemy&&tank.ready==ready&&!m.ClearQueuedOrders(tank),"keep ongoing combat");
            Check(m.Order(tank,enemy.tile,enemy)&&m.Order(tank,At(7),append:true)&&m.ClearQueuedOrders(tank)&&
                tank.focus==enemy&&tank.goal==enemy.tile,"keep direct attack");
            Check(m.Order(enemy,At(13))&&m.Order(enemy,At(12),append:true)&&!m.ClearQueuedOrders(enemy)&&
                enemy.QueuedCount==1,"foreign queue unchanged");
            m.Units.Clear();
            var scout=Recruit(m,Kind.Heli);
            scout.tile=At(3);
            Check(m.Order(scout,At(5),patrol:true)&&m.Order(scout,At(7),append:true,patrol:true)&&
                m.Order(scout,At(9),append:true,patrol:true)&&m.Order(scout,At(11),append:true,patrol:true),"patrol route");
            for(int i=0;i<60*Battle.Hz&&scout.goal!=At(9);i++)m.Tick();
            m.Tick();
            var hop=scout.next;
            int elapsed=scout.elapsed;
            Check(hop!=null&&scout.goal==At(9)&&m.Order(scout,At(13),append:true)&&m.ClearQueuedOrders(scout)&&
                scout.QueuedCount==0&&scout.Patrolling&&scout.goal==At(9)&&scout.next==hop&&scout.elapsed==elapsed&&
                scout.patrolRoute[scout.patrolIndex]==scout.goal&&!m.ClearQueuedOrders(scout),"keep current patrol hop once");
            foreach(int x in new[]{9,3,5,3})
            {
                Check(scout.goal==At(x),"resume original patrol");
                for(int i=0;i<30*Battle.Hz&&scout.goal==At(x);i++)m.Tick();
                Check(scout.tile==At(x)&&scout.patrolRoute.Count==2,"no cancelled point revisited");
            }
            Check(m.Order(scout,At(10),append:true,patrol:true)&&m.Order(scout,At(11),append:true)&&
                m.ClearQueuedOrders(scout)&&scout.QueuedCount==0&&scout.patrolRoute.Count==2,"clear circuit and exit together");
            m.HoldPosition(scout);
            Check(!m.ClearQueuedOrders(scout)&&scout.HoldingPosition,"keep current hold");
        }

        static void CancelQueuedOrders()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int x=2;x<=12;x++)At(x).SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            tank.tile=At(4);
            var enemy=Recruit(m,Kind.Tank,2);
            enemy.tile=At(6);
            m.SetHoldFire(enemy,true);
            m.RefreshVision();
            Check(m.Order(tank,At(8),attackMove:true)&&m.Order(tank,At(9),append:true)&&
                m.Order(tank,At(10),append:true,patrol:true)&&m.Order(tank,enemy.tile,enemy,append:true),"queue during attack move");
            m.Tick();
            Check(tank.target==enemy&&tank.shots>0&&m.CancelLastOrder(tank)&&tank.target==enemy&&tank.AttackMoving&&
                tank.QueuedCount==2&&tank.pending.Peek().dest==At(9)&&tank.pending.ToArray()[1].patrol,"undo attack during combat");
            Check(m.CancelLastOrder(tank)&&tank.QueuedCount==1&&tank.pending.Peek().dest==At(9),"undo patrol");
            Check(m.CancelLastOrder(tank)&&!m.CancelLastOrder(tank)&&tank.goal==At(8)&&tank.target==enemy,
                "empty undo preserves active attack move");
            Check(m.Order(enemy,At(10))&&m.Order(enemy,At(9),append:true)&&!m.CancelLastOrder(enemy)&&enemy.QueuedCount==1,
                "do not change enemy orders");
            m.Disband(new(){tank});
            Check(!m.CancelLastOrder(tank),"ignore disbanded unit");
            var scout=Recruit(m,Kind.Heli);
            scout.tile=At(3);
            Check(m.Order(scout,At(5),patrol:true)&&m.Order(scout,At(7),append:true,patrol:true)&&
                m.Order(scout,At(8),append:true,patrol:true)&&m.Order(scout,At(9),append:true,attackMove:true),"extend patrol then exit");
            m.Tick();
            var hop=scout.next;
            Check(m.CancelLastOrder(scout)&&scout.QueuedCount==0&&scout.patrolRoute.Count==4,"undo exit first");
            Check(m.CancelLastOrder(scout)&&scout.patrolRoute.Count==3&&scout.goal==At(5)&&scout.next==hop,"shorten circuit in motion");
            for(int i=0;i<60*Battle.Hz&&scout.goal==At(5);i++)m.Tick();
            Check(scout.goal==At(7)&&!m.CancelLastOrder(scout)&&scout.patrolIndex==2,"keep current patrol leg");
            for(int i=0;i<60*Battle.Hz&&scout.goal==At(7);i++)m.Tick();
            Check(scout.goal==At(3)&&m.CancelLastOrder(scout)&&!m.CancelLastOrder(scout)&&scout.patrolRoute.Count==2,
                "keep patrol origin and first destination");
            m.HoldPosition(scout);
            Check(!m.CancelLastOrder(scout)&&scout.HoldingPosition,"empty cancellation preserves hold");
        }

        static void QueuedOrders()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int i=2;i<=12;i++)At(i).SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            tank.tile=At(5);
            Check(m.Order(tank,At(3),append:true)&&tank.goal==At(3)&&tank.QueuedCount==0,"First Shift order starts immediately");
            Check(m.Order(tank,At(7),attackMove:true,append:true)&&m.Order(tank,At(4),append:true),"Mixed waypoints");
            Check(!m.Order(tank,null)&&!tank.AttackMoving&&tank.goal==At(3)&&tank.QueuedCount==2,"Rejected order preserves queue");
            void UntilGoal(StrategyTile dest)
            {
                for(int i=0;i<40*Battle.Hz&&tank.goal!=dest;i++)m.Tick();
                Check(tank.goal==dest,"Next waypoint");
            }
            UntilGoal(At(7));
            Check(tank.tile==At(3)&&tank.AttackMoving&&tank.QueuedCount==1,"Turn at first waypoint");
            var enemy=Recruit(m,Kind.Infantry,2);
            enemy.tile=At(5);
            enemy.fireMode=FireMode.Hold;
            m.Tick();
            Check(tank.target==enemy&&tank.next==null&&tank.QueuedCount==1,"Engage without losing tail");
            UntilGoal(At(4));
            Check(enemy.hp==0&&tank.tile==At(7)&&!tank.AttackMoving,"Resume and reach attack-move waypoint");
            UntilGoal(null);
            Check(tank.tile==At(4),"Final waypoint");
            var victim=Recruit(m,Kind.Tank,2);
            victim.tile=At(6);
            victim.fireMode=FireMode.Hold;
            m.SetHoldFire(tank,true);
            m.RefreshVision();
            Check(m.Order(tank,At(5))&&m.Order(tank,victim.tile,victim,append:true)&&m.Order(tank,At(3),append:true),"Queue focus");
            victim.tile=At(7);
            UntilGoal(At(7));
            Check(tank.focus==victim&&tank.tile==At(5)&&!tank.holdFire,"Follow visible target on activation");
            UntilGoal(At(3));
            Check(victim.hp<=0&&tank.focus==null,"Continue after target death");
            var lost=Recruit(m,Kind.Infantry,2);
            lost.tile=At(6);
            m.RefreshVision();
            Check(m.Order(tank,lost.tile,lost,append:true)&&m.Order(tank,At(8),append:true),"Queue contact before fog");
            lost.tile=At(12);
            UntilGoal(At(8));
            Check(tank.focus==null&&tank.QueuedCount==0,"Skip lost contact");
            lost.tile=At(4);
            m.RefreshVision();
            Check(m.Order(tank,lost.tile,lost,append:true)&&m.Order(tank,At(6),append:true),"Queue target before destruction");
            lost.hp=0;
            UntilGoal(At(6));
            Check(tank.tile==At(8)&&tank.focus==null&&tank.QueuedCount==0,"Skip destroyed queued target");
            for(int i=0;i<StrategyUnit.QueueLimit;i++)Check(m.Order(tank,At(2),append:true),"Fill queue");
            Check(!m.Order(tank,At(2),append:true)&&tank.QueuedCount==StrategyUnit.QueueLimit,"Queue limit");
            Check(m.Order(tank,At(6))&&tank.QueuedCount==0&&tank.goal==At(6),"Immediate replacement");
            m.Order(tank,At(2),append:true);
            m.Halt(tank);
            Check(tank.QueuedCount==0&&tank.goal==null,"Stop clears queue");
        }

        static void AttackMove()
        {
            var m=Empty();
            m.TurretsEnabled=false;
            StrategyTile At(int x)=>m.Tile(x,12);
            for(int i=2;i<=10;i++)At(i).SetTerrain(GroundType.Plain);
            var tank=Recruit(m,Kind.Tank);
            var enemy=Recruit(m,Kind.Infantry,2);
            tank.tile=At(4);
            enemy.tile=At(6);
            enemy.fireMode=FireMode.Hold;
            m.SetHoldFire(tank,true);
            Check(m.Order(tank,At(9),attackMove:true),"Attack move order");
            m.Tick();
            Check(tank.AttackMoving&&tank.next==null&&tank.target==enemy&&enemy.hp<enemy.Spec.hp&&tank.goal==At(9),"Stop and engage");
            Advance(m,24*Battle.Hz);
            Check(enemy.hp<=0&&tank.tile==At(9)&&tank.goal==null&&!tank.AttackMoving,"Resume after kill and complete");
            m.Units.Clear();
            var foot=Recruit(m,Kind.Infantry);
            foot.tile=At(5);
            enemy=Recruit(m,Kind.Tank,2);
            enemy.tile=At(8);
            enemy.fireMode=FireMode.Hold;
            Check(m.Order(foot,At(2),attackMove:true),"Attack move past contact");
            m.Tick();
            Check(foot.next!=null&&foot.next.Distance(enemy.tile)<3&&foot.goal==At(2)&&foot.focus==null,"Approach without replacing goal");
            Check(foot.shots==0,"Do not fire beyond range");
            enemy.tile=At(10);
            enemy.tile.SetTerrain(GroundType.Forest);
            Advance(m,25*Battle.Hz);
            Check(foot.tile==At(2)&&enemy.hp==enemy.Spec.hp,"Resume when contact disappears");
            m.Order(foot,At(7),attackMove:true);
            m.Order(foot,At(4));
            Check(!foot.AttackMoving&&foot.goal==At(4),"Move replaces attack move");
            m.Order(foot,At(7),attackMove:true);
            m.Halt(foot);
            Check(!foot.AttackMoving&&foot.goal==null,"Cancel attack move");
        }

        static void Siege()
        {
            var m=Empty();
            var b=m.Bases[4];
            var ship=Recruit(m,Kind.Frigate);
            Check(m.Order(ship,b.tile),"Bombardment order");
            Advance(m,85*20);
            Check(b.team==2 && b.HP==0 && b.gold==b.Capacity && ship.tile.sea && b.held==0,
                "Bombardment should strip defenses without occupying");
            var tank=Recruit(m,Kind.Tank);
            Check(m.Order(tank,b.tile),"Ground landing order");
            Advance(m,85*20);
            Check(b.team==2&&tank.tile==b.tile&&b.held==0,"Armor secures breach without capture");
            var foot=Recruit(m,Kind.Infantry);
            Check(m.Order(foot,b.tile,attackMove:true),"Send occupation squad");
            Advance(m,85*Battle.Hz);
            Check(b.team==1&&foot.tile==b.tile,"Infantry takes the breached base");
        }

        static void InfantryOnly()
        {
            var m=Empty();
            var neutral=m.Bases[2];
            foreach(Kind kind in Enum.GetValues(typeof(Kind)))
            {
                if(kind==Kind.Infantry||!Rules.Deployable(kind))continue;
                m.Units.Clear();
                var unit=Recruit(m,kind);
                unit.tile=neutral.tile;
                Advance(m,StrategyBase.Hold+1);
                Check(neutral.team==0&&neutral.held==0&&neutral.captor==0,"Cannot occupy with "+kind);
            }
        }

        static void Capture()
        {
            var m = Empty();
            // Isolate the capture timer from evacuation after a turret shoots down the jet.
            m.TurretsEnabled=false;
            var port = m.Bases[4];
            var other = m.Bases[5];
            port.tier=4;
            var jet = Recruit(m, Kind.Fighter);
            jet.tile = port.tile;
            port.HP = 0;
            Advance(m, 80);
            Check(port.team == 2 && port.capture == 0, "Aircraft captured a base");
            var tank = Recruit(m, Kind.Tank);
            tank.tile = port.tile;
            port.HP = 0;
            Advance(m, 80);
            Check(port.team==2&&port.held==0,"Armor cannot occupy a base");
            var foot=Recruit(m,Kind.Infantry);
            foot.tile=port.tile;
            Advance(m, 30);
            Check(port.team == 2 && port.capture > 0 && port.capture < 1, "Capture progress");
            foot.tile = m.Tile(7, 4);
            Advance(m, 1);
            Check(port.capture == 0, "Abandoned capture");
            foot.tile = port.tile;
            port.HP = 0;
            Advance(m, 59);
            Check(port.team == 2, "Early capture");
            Advance(m, 2);
            Check(port.team == 1 && port.tier==1 && port.HP==200 && !m.Finished, "Captured base resets to T1");
            Advance(m, 20);
            Check(port.gold==5&&port.Capacity==400,"Captured base resets to T1 budget");
            foot.tile = other.tile;
            other.HP = 0;
            Advance(m, 61);
            Check(m.Finished && m.Won && other.team == 1 && m.Bases.Exists(b => b.team == 0),
                "Last enemy base wins with neutral territory remaining");
        }

        static void FieldOrders()
        {
            var m=Empty();
            var a=m.Bases[0];
            int funds=a.gold;
            Check(m.Dispatch(a,Kind.Infantry,m.Tile(9,0),null)==null&&
                m.Dispatch(a,Kind.Infantry,a.tile,null)==null&&a.gold==funds&&a.built==0,"Invalid dispatch");
            var first=m.Dispatch(a,Kind.Infantry,m.Bases[2].tile,null);
            Check(first!=null&&first.goal==m.Bases[2].tile&&a.gold==funds-first.Spec.cost,"Dispatch");
            var other=Recruit(m,Kind.Infantry);
            m.Halt(first);
            first.hp-=40;
            int total=first.hp+other.hp;
            Check(m.Join(other,first),"Merge order");
            Advance(m,12*Battle.Hz);
            Check(other.merge==null&&first.hp==first.Spec.hp&&first.hp+other.hp==total,"Merge conservation");
            first.hp-=other.hp;
            Check(m.Join(other,first),"Full transfer");
            Advance(m,2);
            Check(!m.Units.Contains(other)&&first.hp==first.Spec.hp&&m.Losses==0,"Transfer not casualty");
            Check(m.Order(first,a.tile),"Park at HQ");
            Advance(m,8*Battle.Hz);
            first.hp-=25;
            var group=new System.Collections.Generic.List<StrategyUnit>{first};
            a.gold=0;
            Check(!m.Service(group,false)&&first.hp<first.Spec.hp,"No free repairs");
            a.gold=320;
            Check(m.Service(group,false)&&first.hp==first.Spec.hp&&a.gold<320,"Repair");
            Check(m.Service(group,true)&&a.gold==a.Capacity&&m.Units.Count==0,"Redeem cap");
        }
        static void FieldRepair()
        {
            var m=Empty();
            var bay=m.Bases[1];
            bay.gold=400;
            Check(m.TestUpgrade(bay,1),"Repair depot");
            bay.gold=400;
            m.RepairsEnabled=false;
            Check(m.Produce(bay,Kind.Repair,1)==null&&bay.gold==400,"Legacy lobby cannot produce repair units");
            m.RepairsEnabled=true;
            var truck=m.Produce(bay,Kind.Repair,1);
            Check(truck!=null&&bay.gold==200&&!Rules.CanAttack(truck.kind,Kind.HQ),"Noncombatant field repair");
            truck.tile=m.Tile(6,7);
            truck.hp=10;
            var armor=Recruit(m,Kind.Tank);
            var foot=Recruit(m,Kind.Infantry);
            var heli=Recruit(m,Kind.Heli);
            var enemy=Recruit(m,Kind.AA,2);
            armor.tile=foot.tile=truck.tile;
            enemy.tile=m.Tile(7,7);
            heli.tile=m.Tile(10,7);
            foot.hp=enemy.hp=heli.hp=1;
            armor.hp=200;
            foreach(var u in m.Units)m.SetHoldFire(u,true);
            Advance(m,Battle.Hz);
            Check(truck.hp==10&&armor.hp==215&&foot.hp==1&&enemy.hp==1&&heli.hp==1&&truck.shots==0,
                "Auto repair excludes self, infantry, enemies and distant units");
            heli.tile=m.Tile(5,7);
            Check(m.Order(truck,armor.tile,armor),"Prioritize tank");
            Advance(m,Battle.Hz);
            Check(armor.hp==230&&heli.hp==1,"Manual repair priority");
            m.Halt(truck);
            Advance(m,Battle.Hz);
            Check(heli.hp==16,"Prioritize the lowest health fraction");
            m.Disband(new(){enemy,foot,heli});
            truck.hp=truck.Spec.hp;
            var second=Recruit(m,Kind.Repair);
            second.tile=truck.tile;
            Advance(m,Battle.Hz);
            Check(armor.hp==245,"No stacked repair");
            armor.hp=299;
            Advance(m,Battle.Hz);
            Check(armor.hp==300,"Repair health cap");
            m.Disband(new(){second});
            armor.tile=m.Tile(10,7);
            armor.hp=100;
            Check(m.Order(truck,armor.tile,armor),"Follow remote armor");
            Advance(m,Battle.Hz);
            Check(truck.next!=null&&armor.hp==100,"Moving truck cannot repair");
            Advance(m,20*Battle.Hz);
            Check(truck.tile.Distance(armor.tile)<=1&&armor.hp>100,"Follow into repair range");
            m.Disband(new(){armor});
            m.Tick();
            Check(truck.focus==null&&truck.goal==null,"Stop escort when target is gone");
            var ship=Recruit(m,Kind.Frigate);
            truck.tile=m.Tile(5,m.Operation.Shore(5));
            ship.tile=m.Tile(5,m.Operation.Shore(5)-1);
            ship.hp=200;
            Check(m.Order(truck,ship.tile,ship),"Service ship from shore");
            Advance(m,Battle.Hz);
            Check(ship.hp==215&&!truck.tile.sea,"Shore repairs");
        }

        static void FieldMedicine()
        {
            var m=Empty();
            var bay=m.Bases[1];
            bay.gold=400;
            m.MedicsEnabled=false;
            Check(m.Produce(bay,Kind.Medic,1)==null&&bay.gold==400,"Legacy lobby cannot produce medics");
            m.MedicsEnabled=true;
            var medic=m.Produce(bay,Kind.Medic,1);
            Check(medic!=null&&bay.gold==280,"Medic price");
            var first=Recruit(m,Kind.Infantry);
            var second=Recruit(m,Kind.Infantry);
            var tank=Recruit(m,Kind.Tank);
            var foe=Recruit(m,Kind.Infantry,2);
            medic.tile=first.tile=m.Tile(6,7);
            tank.tile=second.tile=m.Tile(5,7);
            foe.tile=m.Tile(7,7);
            foreach(var u in m.Units)m.SetHoldFire(u,true);
            first.hp=70;second.hp=100;medic.hp=tank.hp=foe.hp=1;
            Advance(m,Battle.Hz);
            Check(first.hp==85&&second.hp==100&&medic.hp==1&&tank.hp==1&&foe.hp==1&&medic.shots==0,"Medic triage");
            Check(!m.Order(medic,foe.tile,foe)&&!m.Order(medic,tank.tile,tank)&&m.Order(medic,second.tile,second),"Friendly infantry only");
            Advance(m,Battle.Hz);
            Check(second.hp==115&&first.hp==85,"Medic override");
            var backup=Recruit(m,Kind.Medic);
            backup.tile=medic.tile;
            first.hp=first.Spec.hp;
            Advance(m,Battle.Hz);
            Check(second.hp==130,"No stacked healing");
            m.Disband(new(){foe,backup});
            second.tile=m.Tile(10,7);
            Advance(m,Battle.Hz);
            Check(medic.next!=null&&second.hp==130,"Medic follows on foot");
            Advance(m,24*Battle.Hz);
            Check(second.hp==second.Spec.hp&&medic.tile.Distance(second.tile)<=1,"Treatment cap");
            var truck=Recruit(m,Kind.Repair);
            Check(!truck.CanSupport(medic)&&!medic.CanSupport(truck),"Personnel and vehicle support stay separate");
            foreach(var u in m.Units)
                Check(u.Duration==Rules.Round(u.BaseTravelTicks(null)*1.25),"Travel scale "+u.kind);
            Check(tank.Duration==60,"Three second tank move");
        }

        static void SupportCommanders()
        {
            foreach(bool training in new[]{false,true})
            {
                var defense=training?StrategyMatch.CreateTraining():new StrategyMatch();
                var fort=defense.Bases.Find(b=>b.team==2&&(training||!b.port));
                if(training)
                {
                    fort.gold=400;
                    defense.Produce(fort,Kind.Tank,2);
                    defense.Produce(fort,Kind.Infantry,2);
                }
                fort.gold=400;
                fort.HP=20;
                // Allow the bot to buy T2, finish the upgrade and train its truck.
                int deadline=(training?0:18)*Battle.Hz+fort.UpgradeTicks+
                    (Rules.ProductionSeconds(Kind.Repair)+4)*Battle.Hz;
                while(defense.Ticks<deadline&&!defense.Finished&&fort.repairedUntil<=defense.Ticks)
                    defense.Tick();
                Check(defense.Units.Exists(u=>u.team==2&&u.RepairSite==fort)&&fort.repairedUntil>defense.Ticks,
                    "AI funds and repairs damaged base "+training);
                var guard=defense.Units.Find(u=>u.team==2&&u.RepairSite==fort);
                var vehicle=defense.Units.Find(u=>u.team==2&&u.kind==Kind.Tank);
                defense.Halt(vehicle);
                vehicle.next=null;
                vehicle.elapsed=0;
                vehicle.tile=guard.tile;
                vehicle.hp=40;
                fort.HP=fort.MaxHP;
                Advance(defense,Battle.Hz);
                Check(guard.baseDuty&&guard.RepairSite==fort&&guard.next==null&&vehicle.hp==55,
                    "AI services nearby vehicle while stationed "+training);
                fort.HP-=60;
                fort.hitUntil=defense.Ticks+4*Battle.Hz;
                Advance(defense,Battle.Hz);
                Check(guard.RepairSite==fort&&fort.HP==fort.MaxHP-45&&vehicle.hp==55,
                    "AI prioritizes base over vehicle "+training);

                var m=training?StrategyMatch.CreateTraining():new StrategyMatch();
                var depot=m.Bases.Find(b=>b.team==2&&(training||!b.port));
                if(training)depot.gold=depot.Capacity; // Set up a wounded column before the bot's first decision.
                var foot=training?m.Produce(depot,Kind.Infantry,2):m.Units.Find(u=>u.team==2&&u.kind==Kind.Infantry);
                var tank=training?m.Produce(depot,Kind.Tank,2):m.Units.Find(u=>u.team==2&&u.kind==Kind.Tank);
                foot.tile=tank.tile=depot.tile;
                foot.hp=10;tank.hp=70;
                foreach(var b in m.Bases)if(b.team==2)b.gold=400;
                int first=training?Battle.Hz/4:18*Battle.Hz;
                Advance(m,first);
                m.FinishTestProduction(depot);
                var medic=m.Units.Find(u=>u.team==2&&u.kind==Kind.Medic);
                Check(medic?.SupportSite==depot&&medic.baseDuty&&!medic.Ambushing&&depot.gold<400,
                    "Bot stations medic at wounded garrison "+training);
                for(int t=0;t<20*Battle.Hz;t++)
                {
                    m.Tick();
                    if(t%Battle.Hz==0)foreach(var b in m.Bases)if(b.team==2)b.gold=b.SpendableLimit;
                    if(m.Units.Exists(u=>u.team==2&&u.kind==Kind.Repair))break;
                }
                var truck=m.Units.Find(u=>u.team==2&&u.kind==Kind.Repair);
                Check(truck!=null&&truck.focus!=null&&truck.CanSupport(truck.focus)&&!truck.Ambushing&&
                    m.Units.FindAll(u=>u.team==2&&u.Support).Count==2&&foot.hp>10&&medic.SupportSite==depot,
                    "Bot medic treats defenders and stays at post "+training);
                // Keep the defender on the third ring while the bot keeps issuing orders.
                var field=m.Tile(depot.tile.col-3,depot.tile.row);
                foot.tile=field;foot.next=null;foot.elapsed=0;foot.hp=foot.Spec.hp-30;
                depot.gold=depot.Capacity;
                // Unlimited test funding can fill the base before the second patient arrives.
                var pop=m.Population(2);
                if(pop.used+Rules.PopulationCost(Kind.Infantry)>pop.capacity)
                {
                    var spare=m.Units.FindLast(u=>u.team==2&&!u.Support&&u!=foot&&u!=tank&&u!=truck.focus);
                    int side=m.ActingTeam;
                    m.ActingTeam=2;
                    m.Disband(new(){spare});
                    m.ActingTeam=side;
                }
                var second=m.Produce(depot,Kind.Infantry,2);
                Check(second!=null,$"support test reserve {training} {m.Population(2)} {m.Error}");
                second.tile=depot.tile;
                second.hp-=15;
                m.PhaseEnded=phase=>{if(phase=="bots"){m.Halt(foot);m.Halt(second);}};
                bool dispatched=false,switched=false,injured=false,continued=false,returned=false;
                int canSwitchAt=0;
                for(int t=0;t<45*Battle.Hz;t++)
                {
                    m.Tick();
                    if(!dispatched&&medic.focus==foot&&medic.SupportSite==depot)
                    {
                        dispatched=true;
                        Check(second.hp==second.Spec.hp-15,"AI chose more injured defender before adjacent unit "+training);
                        second.tile=field;
                        second.hp=foot.hp-foot.Spec.hp/10+1;
                    }
                    else if(dispatched&&!switched&&second.hp==foot.hp-foot.Spec.hp/10+1)
                    {
                        Check(medic.focus==foot&&medic.next!=null,"AI keeps route below ten points "+training);
                        second.hp--;
                    }
                    else if(dispatched&&!switched)
                    {
                        Check(medic.focus==second&&medic.next!=null&&medic.SupportSite==depot,
                            "Bot switches to more critical defender mid-hop "+training);
                        switched=true;
                        canSwitchAt=m.Ticks+3*Battle.Hz;
                        foot.hp=foot.Spec.hp/5+1;
                    }
                    if(switched&&m.Ticks<canSwitchAt)
                    {
                        Check(medic.focus==second,"AI respects the three-second cooldown "+training);
                        if(m.Ticks==canSwitchAt-1)foot.hp=foot.Spec.hp-30;
                    }
                    if(switched&&!injured&&second.hp==foot.hp-foot.Spec.hp/10+StrategyMatch.RepairRate)
                    {
                        Check(medic.focus==second&&medic.next==null,"AI treating second patient "+training);
                        foot.hp=second.hp-foot.Spec.hp/10+1;
                        injured=true;
                    }
                    else if(injured&&!continued&&foot.hp==second.hp-foot.Spec.hp/10+1)
                    {
                        Check(medic.focus==second,"AI holds below ten points "+training);
                        foot.hp--;
                    }
                    else if(injured&&!continued)
                    {
                        Check(m.Ticks>=canSwitchAt&&medic.focus==foot&&!medic.returningToBase&&second.hp==foot.hp+foot.Spec.hp/10,
                            "AI interrupts field treatment for critical defender "+training);
                        continued=true;
                        second.hp=second.Spec.hp/5;
                        m.Tick();
                        Check(medic.focus==second&&medic.SupportSite==depot,"AI interrupts cooldown at 20 percent "+training);
                        foot.hp=foot.Spec.hp/10+1;
                        m.Tick();
                        Check(medic.focus==second,"AI holds just above ten percent "+training);
                        foot.hp--;
                        m.Tick();
                        Check(medic.focus==foot&&medic.SupportSite==depot,"AI interrupts emergency care at ten percent "+training);
                        second.hp=second.Spec.hp/10+1;
                        for(int tick=0;tick<8*Battle.Hz&&foot.hp<foot.Spec.hp/2;tick++)
                        {
                            Check(medic.focus==foot,"AI stabilizes the new patient "+training);
                            m.Tick();
                        }
                        Check(foot.hp>=foot.Spec.hp/2&&medic.focus==second,"AI resumes triage at half health "+training);
                    }
                    if(continued&&second.hp==second.Spec.hp&&foot.hp==foot.Spec.hp&&medic.tile.Distance(depot.tile)<=1&&
                        medic.next==null&&medic.SupportSite==depot){returned=true;break;}
                }
                Check(returned,"AI dispatch and return "+training);
            }
        }

        static void FirstPier()
        {
            var m=new StrategyMatch();
            m.SetCampaignLevel(1);
            var foot=m.Units.Find(u=>u.team==1&&u.CanCapture);
            var pier=m.Bases.Find(b=>b.team==0);
            Check(foot!=null&&pier?.name==TheaterOperation.All[0].forward,"Starting infantry and pier");
            int capturedAt=-1;
            m.Captured+=site=>{if(site==pier&&site.team==1)capturedAt=m.Ticks;};
            Check(m.Order(foot,pier.tile),"Initial pier order");
            // Reserve at least one minute for reading and the two inputs.
            while(m.Ticks<30*Battle.Hz&&!m.Finished&&capturedAt<0)m.Tick();
            Check(capturedAt>=StrategyBase.Hold&&pier.team==1,"Starting infantry must capture within 30s");
        }

        static void CampaignLevels()
        {
            var duel=Empty();
            duel.SetCampaignLevel(1);
            duel.TurretsEnabled=false;
            duel.SetConditions(WeatherMode.Clear,Daylight.Day);
            var ally=duel.TestSpawn(duel.Tile(10,8),1,Kind.Tank);
            var foe=duel.TestSpawn(duel.Tile(11,8),2,Kind.Tank);
            foreach(var u in duel.Units)
            {
                u.tile.SetTerrain(GroundType.Plain);
                duel.HoldPosition(u);
                u.ready=0;
            }
            duel.Tick();
            Check(foe.hp==foe.Spec.hp-ally.Spec.damage&&ally.hp==ally.Spec.hp-(foe.Spec.damage*40+50)/100,
                "Level one reduces incoming fire only");
            var west=duel.Bases[0];
            var east=duel.Bases[4];
            west.gold=east.gold=0;
            Advance(duel,Battle.Hz-1);
            Check(west.gold==10&&east.gold==2,"Level one base payouts");
            east.team=1;
            Check(east.Income==10&&east.IncomeAt(4)==16,"Capture and tier update the income bonus");
            var survival=StrategyMatch.CreateSurvival(4,1,(1<<2)|(1<<3)|(1<<4));
            Check(survival.Bases.TrueForAll(b=>b.Income==5),"Multiplayer keeps normal income even with three bots");
            int previous=int.MaxValue;
            for(int level=1;level<=StrategyMatch.MaxDifficulty;level++)
            {
                var m=new StrategyMatch();
                Check(m.CampaignLevel==5,"Default campaign level");
                m.SetCampaignLevel(level);
                int delay=m.CampaignDelaySeconds(level)*Battle.Hz;
                int interval=StrategyMatch.BotInterval(level);
                Check(m.CampaignLevel==level&&delay>0&&delay<previous,"Campaign opening "+level);
                previous=delay;
                var port=m.Bases[4];
                Advance(m,delay-1);
                Check(port.built==0,"Early enemy order "+level);
                m.Tick();
                Check(port.built==0&&port.production.Count==1,"First enemy order "+level);
                m.FinishTestProduction(port);
                port.gold=port.Capacity;
                Advance(m,interval-1);
                Check(port.built==1,"Early reinforcement "+level);
                m.Tick();
                Check(port.built==1&&port.production.Count==1,"Enemy command interval "+level);
            }
        }

        static void AutoProductionTiming()
        {
            var match=Empty();
            var port=match.Bases[0];
            var land=match.Bases[1];
            int price=Rules.Get(Kind.Infantry).cost;
            port.gold=price-port.Income;
            Check(!match.SetAutoProduction(port,Kind.Tank,2)&&!match.SetAutoProduction(land,Kind.Frigate,1)&&
                !match.SetAutoProduction(port,Kind.HQ,1),"Only valid owned facilities can repeat");
            Check(match.SetAutoProduction(port,Kind.Infantry,1),"Enable before affordable");
            Advance(match,Battle.Hz-1);
            Check(port.production.Count==0&&port.gold==price-port.Income,"No premature payment");
            match.Tick();
            Check(port.production.Count==1&&port.gold==0&&land.production.Count==0,"Use this base's income exactly once");
            port.gold=port.SpendableLimit;
            int duration=port.production[0].Duration;
            Advance(match,duration-1);
            Check(port.production.Count==1&&port.built==0,"No speculative queue filling");
            match.Tick();
            Check(port.built==1&&port.production.Count==1&&port.production[0].elapsed==0,"Repeat on completion");
            var running=port.production[0];
            Check(match.SetAutoProduction(port,Kind.Tank,1)&&match.SetAutoProduction(port,Kind.Tank,1)&&
                port.autoProduction.Count==2&&port.autoProduction.Next==Kind.Tank,"Append after the current turn exactly once");
            Check(match.SetAutoProduction(port,Kind.Infantry,1,false)&&port.autoProduction.Next==Kind.Tank&&
                match.SetAutoProduction(port,Kind.Tank,1,false)&&port.production[0]==running,"Disable preserves paid work");
            Advance(match,duration);
            Check(port.built==2&&port.production.Count==0,"No repeat after disable");
            port.gold=port.Capacity;
            var manual=match.QueueProduction(port,Kind.Infantry,1);
            Check(manual!=null&&match.SetAutoProduction(port,Kind.Tank,1)&&port.production.Count==1,
                "Manual orders take precedence");
            Advance(match,manual.Duration);
            Check(port.production.Count==1&&port.production[0].kind==Kind.Tank,"Resume after manual queue");
            port.ResetDefense();
            Check(port.autoProduction.Count==0&&port.production.Count==0,"Capture clears auto-production");

            var cycle=Empty();
            var a=cycle.Bases[0];
            var b=cycle.Bases[1];
            a.gold=price;
            b.gold=0;
            cycle.SetAutoProduction(a,Kind.Infantry,1);
            cycle.SetAutoProduction(a,Kind.Tank,1);
            cycle.SetAutoProduction(a,Kind.Medic,1);
            cycle.SetAutoProduction(b,Kind.AA,1);
            Check(a.autoProduction.Next==Kind.Tank&&b.autoProduction.Next==Kind.AA,"Independent rotations");
            Advance(cycle,duration);
            a.gold=Rules.Get(Kind.Tank).cost-a.Income;
            Advance(cycle,Battle.Hz-1);
            Check(a.production.Count==0&&a.autoProduction.Next==Kind.Tank,"Wait for the tank despite affordable medic");
            cycle.Tick();
            foreach(var expected in new[]{Kind.Tank,Kind.Medic,Kind.Infantry,Kind.Tank})
            {
                Check(a.production.Count==1&&a.production[0].kind==expected,"Round robin "+expected);
                a.gold=a.SpendableLimit;
                Advance(cycle,a.production[0].Duration);
            }
            Check(a.autoProduction.Next==Kind.Infantry,"Wrapped after medic");
            cycle.SetAutoProduction(a,Kind.Tank,1,false);
            cycle.SetAutoProduction(a,Kind.Tank,1);
            Check(a.autoProduction.IndexOf(Kind.Tank)==2&&a.autoProduction.Next==Kind.Tank,"Re-add at tail");
            cycle.SetAutoProduction(a,Kind.Tank,1,false);
            Check(a.autoProduction.Next==Kind.Infantry,"Removing next wraps to first");

            var edit=Empty();
            var site=edit.Bases[0];
            edit.SetAutoProduction(site,Kind.Tank,1);
            edit.SetAutoProduction(site,Kind.Medic,1);
            edit.SetAutoProduction(site,Kind.Infantry,1);
            var paid=site.production[0];
            int funds=site.gold;
            Check(!edit.ReorderAutoProduction(site,Kind.Medic,Kind.Tank,2)&&
                !edit.ReorderAutoProduction(site,Kind.Infantry,Kind.Frigate,1)&&
                !edit.ReorderAutoProduction(site,Kind.Medic,Kind.Medic,1),"Reject foreign and invalid drags");
            Check(edit.ReorderAutoProduction(site,Kind.Infantry,Kind.Tank,1)&&
                site.autoProduction.IndexOf(Kind.Infantry)==0&&site.autoProduction.IndexOf(Kind.Tank)==1&&
                site.autoProduction.IndexOf(Kind.Medic)==2,"Insertion shifts intervening units");
            Check(edit.ReorderAutoProduction(site,Kind.Infantry,Kind.Medic,1)&&
                site.autoProduction.Next==Kind.Medic&&site.autoProduction.IndexOf(Kind.Infantry)==2,"Move to last slot");
            Check(edit.ReorderAutoProduction(site,Kind.Infantry,Kind.Medic,1)&&site.autoProduction.Next==Kind.Infantry&&
                site.gold==funds&&site.production.Count==1&&site.production[0]==paid,"Move into the next turn without spending");
            Advance(edit,paid.Duration);
            Check(site.production.Count==1&&site.production[0].kind==Kind.Infantry&&site.autoProduction.Next==Kind.Medic,
                "Production follows the edited cycle");
        }

        static void AutoQuantities()
        {
            var m=Empty();
            var b=m.Bases[0];
            b.tier=3;
            b.gold=Rules.Get(Kind.Infantry).cost;
            var cycle=b.autoProduction;
            foreach(var k in new[]{Kind.Infantry,Kind.Tank,Kind.AA})Check(m.SetAutoProduction(b,k,1),"Register "+k);
            Check(!m.ChangeAutoQuantity(b,Kind.AA,-1,1)&&!m.ChangeAutoQuantity(b,Kind.Tank,1,2)&&
                !m.ChangeAutoQuantity(b,Kind.Medic,1,1)&&!m.ChangeAutoQuantity(b,Kind.Tank,100,1),"Reject invalid quantities");
            m.ChangeAutoQuantity(b,Kind.Infantry,1,1);
            m.ChangeAutoQuantity(b,Kind.Infantry,1,1);
            m.ChangeAutoQuantity(b,Kind.Tank,1,1);
            Check(b.gold==0&&cycle.Issued(Kind.Infantry)==1,"Immediate payment counts toward infantry batch");
            for(int round=0;round<2;round++)
            foreach(var kind in new[]{Kind.Infantry,Kind.Infantry,Kind.Infantry,Kind.Tank,Kind.Tank,Kind.AA})
            {
                Check(b.production.Count==1&&b.production[0].kind==kind,"3/2/1 rotation "+round+" "+kind);
                m.FinishTestProduction(b);
                m.Units.Clear();
                b.gold=0;
                var waiting=cycle.Next.Value;
                int done=cycle.Issued(waiting);
                m.Tick();
                Check(cycle.Next==waiting&&cycle.Issued(waiting)==done&&b.production.Count==0,"Wait without skipping");
                b.gold=b.SpendableLimit;
                m.Tick();
            }
            Check(cycle.Issued(Kind.Infantry)==1,"Start third rotation");
            cycle.Move(Kind.Infantry,Kind.Tank);
            Check(cycle.Next==Kind.Tank&&cycle.Quantity(Kind.Tank)==2&&cycle.Issued(Kind.Tank)==0,"Do not transfer partial batch");
            cycle.Advance();cycle.Advance();cycle.Advance();
            Check(cycle.Next==Kind.Infantry&&cycle.Issued(Kind.Infantry)==2,"Resume moved partial batch");
            cycle.ChangeQuantity(Kind.Infantry,-1);
            Check(cycle.Next==Kind.AA,"Shortened batch already paid");
            cycle.Set(Kind.Infantry,false);cycle.Set(Kind.Infantry,true);
            Check(cycle.Quantity(Kind.Infantry)==1&&cycle.Issued(Kind.Infantry)==0,"Re-register at default quantity");
            for(int i=1;i<ProductionCycle.MaxQuantity;i++)cycle.ChangeQuantity(Kind.AA,1);
            Check(!cycle.ChangeQuantity(Kind.AA,1)&&cycle.Quantity(Kind.AA)==ProductionCycle.MaxQuantity,"Quantity limit");
        }

        static void AutoProductionPause()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            var cycle=a.autoProduction;
            a.gold=a.SpendableLimit;
            b.gold=b.SpendableLimit;
            Check(!m.SetAutoProductionPaused(a,true,1),"Cannot pause an empty list");
            m.SetAutoProduction(a,Kind.Infantry,1);
            m.ChangeAutoQuantity(a,Kind.Infantry,1,1);
            m.ChangeAutoQuantity(a,Kind.Infantry,1,1);
            m.SetAutoProduction(a,Kind.Tank,1);
            m.ChangeAutoQuantity(a,Kind.Tank,1,1);
            m.SetAutoProduction(b,Kind.Infantry,1);
            var paid=a.production[0];
            Check(!m.SetAutoProductionPaused(a,true,2)&&m.SetAutoProductionPaused(a,true,1)&&
                cycle.Paused&&a.production[0]==paid&&!b.autoProduction.Paused,"Pause only the owned base");
            Advance(m,paid.Duration);
            Check(a.built==1&&a.production.Count==0&&b.built==1&&b.production.Count==1,"Finish paid work and keep other bases active");
            m.SetAutoProduction(b,Kind.Infantry,1,false);
            a.gold=a.SpendableLimit;
            m.SetAutoProduction(a,Kind.AA,1);
            Check(a.production.Count==0&&a.gold==a.SpendableLimit&&cycle.Paused,"Editing a paused cycle cannot buy units");
            var manual=m.QueueProduction(a,Kind.Infantry,1);
            Check(manual!=null,"Manual recruitment during pause");
            Advance(m,manual.Duration+Battle.Hz);
            Check(a.built==2&&a.production.Count==0&&cycle.Next==Kind.Infantry&&cycle.Issued(Kind.Infantry)==1&&
                cycle.Quantity(Kind.Infantry)==3&&cycle.Quantity(Kind.Tank)==2&&cycle.IndexOf(Kind.Tank)==1&&
                cycle.IndexOf(Kind.AA)==2,"Preserve order and partial batch through manual production");
            a.gold=0;
            Check(m.SetAutoProductionPaused(a,false,1)&&!cycle.Paused&&a.production.Count==0,"Resume waits for funds");
            a.gold=a.SpendableLimit;
            m.Tick();
            Check(a.production.Count==1&&cycle.Issued(Kind.Infantry)==2,"Continue at the second infantry");
            m.SetAutoProductionPaused(a,true,1);
            Advance(m,paid.Duration);
            a.gold=a.SpendableLimit;
            Check(m.SetAutoProductionPaused(a,false,1)&&a.production.Count==1&&a.production[0].kind==Kind.Infantry&&
                cycle.Next==Kind.Tank,"One infantry left before the tank");
            m.SetAutoProductionPaused(a,true,1);
            a.ResetDefense();
            Check(!cycle.Paused&&cycle.Count==0,"Capture clears pause");
        }

        static void ProductionTiming()
        {
            AutoProductionTiming();
            AutoQuantities();
            AutoProductionPause();
            for(Kind k=Kind.Infantry;k<Kind.Count;k++)
            {
                if(!Rules.Deployable(k))continue;
                var match=Empty();
                var port=match.Bases[0];
                port.tier=4;
                port.gold=port.Capacity;
                var order=match.QueueProduction(port,k,1);
                Check(order!=null&&port.gold==port.Capacity-order.Cost&&port.built==0,"Reservation "+k);
                Advance(match,order.Duration-1);
                Check(match.Units.Count==0&&order.elapsed==order.Duration-1,"No early launch "+k);
                match.Tick();
                Check(match.Units.Count==1&&match.Units[0].kind==k&&port.built==1&&port.production.Count==0&&
                    match.Population(1).used==Rules.PopulationCost(k),"Launch once "+k);
            }
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            a.tier=4;
            a.gold=a.Capacity;
            b.gold=b.Capacity;
            for(int i=0;i<ProductionOrder.Limit;i++)Check(m.QueueProduction(a,Kind.Infantry,1)!=null,"Fill queue");
            int gold=a.gold;
            Check(m.QueueProduction(a,Kind.Infantry,1)==null&&a.gold==gold,"Queue limit");
            var first=a.production[0];
            var last=a.production[4];
            var other=m.QueueProduction(b,Kind.Tank,1);
            Advance(m,10);
            Check(first.elapsed==10&&other.elapsed==10&&last.elapsed==0,"Concurrent bases");
            var second=a.production[1];
            Check(!m.ReorderProduction(a,last.id,first.id,2)&&!m.ReorderProduction(a,last.id,other.id,1)&&
                !m.ReorderProduction(a,other.id,first.id,1)&&!m.ReorderProduction(a,last.id,last.id,1),"Invalid reorder");
            Check(m.ReorderProduction(a,last.id,first.id,1)&&a.production[0]==last&&a.production[1]==first&&
                a.production[2]==second&&b.production[0]==other&&a.gold==gold,"Insert without swapping or charging");
            m.TickProduction(a);
            Check(last.elapsed==1&&first.elapsed==10&&m.ReorderProduction(a,last.id,a.production[4].id,1),"Pause work");
            m.TickProduction(a);
            Check(first.elapsed==11&&last.elapsed==1&&a.production[4]==last,"Resume work");
            Check(m.CancelProduction(a,last.id,2)==0&&m.CancelProduction(b,last.id,1)==0,"Invalid cancellation");
            Check(m.CancelProduction(a,last.id,1)==100&&m.CancelProduction(a,last.id,1)==0,"Refund once");
            Check(!m.ReorderProduction(a,last.id,first.id,1)&&!m.ReorderProduction(a,first.id,last.id,1),"Stale reorder");
            Check(m.CancelProduction(a,first.id,1)==100&&a.production[0].elapsed==0,"No inherited progress");
            var rally=m.Tile(7,8);
            m.SetRallyPoint(a,rally,1);
            Advance(m,first.Duration);
            Check(a.built==1&&a.production[0].elapsed==0&&m.Units[0].goal==rally&&b.built==0,"FIFO with latest rally");
            Advance(m,first.Duration);
            Check(a.built==2&&b.built==1,"Independent completion");
            a.team=2;
            a.ResetDefense();
            Check(a.production.Count==0&&m.Population(1).used==8,"Capture clears reservations");

            m=Empty();
            a=m.Bases[0];
            a.gold=a.Capacity;
            var waiting=m.QueueProduction(a,Kind.Infantry,1);
            while(m.Deployment(a,Kind.Infantry)!=null)Recruit(m,Kind.Infantry);
            a.gold=a.SpendableLimit;
            m.TickProduction(a);
            a.held=1;
            m.TickProduction(a);
            Check(waiting.elapsed==1,"Contested base pauses");
            a.held=0;
            for(int i=0;i<waiting.Duration;i++)m.TickProduction(a);
            Check(waiting.elapsed==waiting.Duration&&a.production.Count==1,"Blocked launch waits");
            m.Units.Clear();
            m.TickProduction(a);
            Check(m.Units.Count==1&&a.production.Count==0,"Resume blocked launch");
        }

        static void TransferOrders()
        {
            var m=Empty();
            var a=m.Bases[0];var b=m.Bases[1];
            a.tier=4;a.gold=a.Capacity;b.gold=100;
            var tank=m.QueueProduction(a,Kind.Tank,1);
            var foot=m.QueueProduction(b,Kind.Infantry,1);
            var portOnly=m.QueueProduction(a,Kind.Frigate,1);
            int funds=a.gold,used=m.Population(1).used;
            for(int i=0;i<20;i++){m.TickProduction(a);m.TickProduction(b);}
            Check(!m.TransferProduction(a,b,tank.id,foot.id,2)&&!m.TransferProduction(a,m.Bases[4],tank.id,0,1)&&
                !m.TransferProduction(a,b,tank.id,tank.id,1)&&!m.TransferProduction(a,b,portOnly.id,0,1),"Invalid transfer");
            b.held=1;
            Check(!m.TransferProduction(a,b,tank.id,0,1),"Contested destination");
            b.held=0;
            Check(m.TransferProduction(a,b,tank.id,foot.id,1)&&b.production[0]==tank&&b.production[1]==foot&&
                a.production[0]==portOnly&&tank.elapsed==20&&foot.elapsed==20&&b.gold==0&&a.gold==funds&&
                a.SpendableLimit==funds&&m.Population(1).used==used,"Paid transfer into unfunded base");
            Check(!m.TransferProduction(a,b,tank.id,0,1),"No replay");
            m.TickProduction(b);
            Check(tank.elapsed==21&&foot.elapsed==20,"Only new front builds");
            Check(m.CancelProduction(b,tank.id,1)==tank.Cost&&b.gold==0&&a.gold==funds+tank.Cost&&
                a.SpendableLimit==a.gold&&m.CancelProduction(b,tank.id,1)==0,"Refund to original treasury once");
            b.tier=4;b.gold=b.SpendableLimit;
            Check(!m.TransferProduction(a,b,portOnly.id,0,1),"Inland ship rejected");
            for(int i=1;i<ProductionOrder.Limit;i++)m.QueueProduction(b,Kind.Infantry,1);
            Check(!m.TransferProduction(b,a,foot.id,0,2),"Foreign source rejected");
            var fresh=m.QueueProduction(a,Kind.Infantry,1);
            Check(!m.TransferProduction(a,b,fresh.id,0,1)&&a.production.Contains(fresh),"Queue full");
            m.CancelProduction(b,b.production[4].id,1);
            Check(m.TransferProduction(a,b,fresh.id,0,1)&&b.production[4]==fresh,"Append");
            int before=a.SpendableLimit;
            b.ResetDefense();
            Check(a.SpendableLimit==before+fresh.Cost&&a.gold==funds+tank.Cost-fresh.Cost,"Capture releases remote deposit");
        }

        static void TransferUpgradeOrders()
        {
            var m=Empty();
            var a=m.Bases[0];var b=m.Bases[1];
            a.gold=400;b.gold=59;
            var gun=m.QueueProduction(a,Kind.Artillery,1);
            m.TickUpgrade(a);
            int left=a.upgradeRemaining;
            Check(!m.TransferProduction(a,b,gun.id,0,1)&&a.gold==120&&b.gold==59&&a.upgradeRemaining==left&&
                a.production[0]==gun&&!b.Upgrading&&b.production.Count==0,"Missing one gold cannot touch either base");
            b.gold=60;
            m.AutoUpgradeTransferEnabled=false;
            Check(!m.TransferProduction(a,b,gun.id,0,1),"Legacy host requires an existing upgrade");
            m.AutoUpgradeTransferEnabled=true;
            Check(!m.TransferProduction(a,b,gun.id,gun.id,1)&&a.gold==120&&a.upgradeRemaining==left&&
                !b.Upgrading&&b.gold==60,"Stale anchor leaves projects untouched");
            Check(m.TransferCheck(a,b,gun.id,0,1,out _,out _)==null&&m.TransferUpgradeRefund(a,gun,out var keep)==60&&
                keep==1&&a.gold==120&&b.gold==60&&a.upgradeRemaining==left&&!b.Upgrading,"Preview does not spend gold");
            Check(m.TransferProduction(a,b,gun.id,0,1)&&a.gold==180&&!a.Upgrading&&a.autoUpgradeMask==0&&
                b.gold==0&&b.autoUpgradeMask==2&&b.upgradeRemaining==b.UpgradeTicks&&b.production[0]==gun&&
                gun.payer==a&&a.deposits.Count==1&&b.deposits.Count==0,"Transfer refunds source and purchases T2 once");
            Check(!m.TransferProduction(a,b,gun.id,0,1)&&m.CancelProduction(b,gun.id,1)==280&&
                a.gold==400&&b.gold==60&&!b.Upgrading,"No replay, separate construction and unit refunds");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            a.gold=1000;
            var jet=m.QueueProduction(a,Kind.Fighter,1);
            var repair=m.QueueProduction(a,Kind.Repair,1);
            Advance(m,Battle.Hz);
            b.gold=180;
            left=a.upgradeRemaining;
            Check(m.TransferProduction(a,b,jet.id,0,1)&&a.PlannedTier==2&&a.upgradeRemaining==left&&
                a.gold==480&&b.PlannedTier==3&&b.gold==0&&b.UpgradeDeposit==180,"Only T3 unused, buy T2 and T3 at destination");
            m.TickUpgrade(b);
            int bLeft=b.upgradeRemaining;
            Check(m.TransferProduction(a,b,repair.id,jet.id,1)&&!a.Upgrading&&a.gold==540&&
                b.upgradeRemaining==bLeft&&b.gold==0&&b.production[0]==repair,"Reuse prepaid T2 without restarting");
            Check(m.TransferProduction(b,a,repair.id,0,1)&&b.PlannedTier==3&&b.upgradeRemaining==bLeft&&
                a.PlannedTier==2&&a.gold==480,"Higher-tier order still needs the whole chain");
            Check(m.TransferProduction(b,a,jet.id,0,1)&&!b.Upgrading&&b.gold==180&&a.gold==360&&
                a.PlannedTier==3&&a.production[0]==repair&&a.production[1]==jet,"Round trip preserves funds and order");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            a.tier=3;a.gold=260;b.gold=180;
            jet=m.QueueProduction(a,Kind.Fighter,1);
            Check(m.Upgrade(b,1),"Manual destination T2");
            Advance(m,37);
            b.gold=120;
            left=b.upgradeRemaining;
            int supply=m.Population(1).used;
            Check(jet.elapsed==37&&m.TransferProduction(a,b,jet.id,0,1)&&jet.elapsed==37&&b.gold==0&&
                b.upgradeRemaining==left&&b.autoUpgradeMask==4&&m.Population(1).used==supply,
                "Extend the manual upgrade, preserve actual progress and population");
            Advance(m,left+9*Battle.Hz);
            Check(jet.elapsed==37&&b.tier==3&&!b.Upgrading,"Partial training waits for both steps");
            m.Tick();
            Check(jet.elapsed==38,"Resume on first eligible tick");
            Advance(m,jet.Duration-jet.elapsed);
            Check(b.built==1&&a.built==0&&b.production.Count==0&&a.deposits.Count==0&&m.Population(1).used==supply,
                "Finish once at the receiving site");
        }

        static void AutomaticProductionUpgrades()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            a.gold=279;
            Check(m.QueueProduction(a,Kind.Artillery,1)==null&&!a.Upgrading&&a.gold==279&&a.production.Count==0,
                "Reject the whole order one gold short");
            a.gold=280;
            Check(m.QueueProduction(a,Kind.Artillery,1,a.tile)==null&&!a.Upgrading&&a.gold==280,
                "Failed dispatch cannot trigger construction");
            var gun=m.QueueProduction(a,Kind.Artillery,1);
            Check(gun!=null&&a.PlannedTier==2&&a.gold==0&&a.upgradeRemaining==6*Battle.Hz&&a.UpgradeDeposit==60,
                "Exact combined price starts only the required tier");
            Advance(m,6*Battle.Hz);
            Check(a.tier==2&&gun.elapsed==0,"No early production on an automatic upgrade");
            m.Tick();
            Check(gun.elapsed==1&&m.CancelProduction(a,gun.id,1)==220,"Training follows upgrade");
            a.gold=500;
            var fighter=m.QueueProduction(a,Kind.Fighter,1);
            Check(fighter!=null&&a.PlannedTier==3&&a.gold==120&&m.CancelProduction(a,fighter.id,1)==380&&
                !a.Upgrading&&a.gold==500&&m.CancelUpgrade(a,1)==0,"Cancel automatic T3 with its only order");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            // Refunds may put a treasury above its regular income ceiling.
            a.gold=710;
            var destroyer=m.QueueProduction(a,Kind.Destroyer,1);
            Check(destroyer!=null&&a.PlannedTier==4&&a.queuedUpgrades==2&&a.gold==0&&a.UpgradeDeposit==360,
                "Queue every missing step up to T4");
            Check(m.CancelUpgrade(a,1,UpgradeCancel.Last)==530&&a.PlannedTier==3&&a.production.Count==0&&
                a.gold==530&&m.CancelUpgrade(a,1)==180,"Removing T4 refunds its dependent order");
            Check(m.Upgrade(a,1),"Existing T2 project");
            Advance(m,Battle.Hz);
            int remaining=a.upgradeRemaining;
            var jet=m.QueueProduction(a,Kind.Fighter,1);
            Check(jet!=null&&a.PlannedTier==3&&a.upgradeRemaining==remaining&&a.gold==270,
                "Extend without restarting the active project");
            Check(m.QueueProduction(a,Kind.Fighter,1)!=null&&a.gold==10&&a.PlannedTier==3&&
                m.CancelUpgrade(a,1,UpgradeCancel.Queued)==640&&a.gold==650&&a.upgradeRemaining==remaining,
                "Existing prerequisites are paid only once");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            var sites=new List<StrategyBase>{a,b};
            var plan=new List<StrategyBase>();
            a.gold=400;b.tier=2;b.gold=500;
            Check(m.PlanProduction(sites,Kind.Artillery,1,ProductionMode.One,plan)==null&&plan[0]==b&&
                !a.Upgrading&&a.gold==400,"Prefer the already equipped site on equal lengths");
            Check(m.QueueGroupProduction(sites,Kind.Artillery,1,ProductionMode.PerBase,out var receipt)==2&&
                receipt.Contains("500 G")&&a.gold==120&&b.gold==280&&a.PlannedTier==2&&!b.Upgrading,
                "Charge only the base missing T2");
            Check(m.CancelUpgradeGroup(sites,1,out _)==1&&a.gold==400&&a.production.Count==0&&
                b.production.Count==1&&b.gold==280,"Group refund only touches dependent orders");
            foreach(var mode in new[]{ProductionMode.Five,ProductionMode.Maximum})
            {
                m=Empty();a=m.Bases[0];b=m.Bases[1];
                sites=new(){a,b};
                a.gold=600;b.gold=259;
                Check(m.PlanProduction(sites,Kind.Repair,1,mode,plan)==null&&plan.Count==2&&
                    m.PlanUpgradeCost(plan,Kind.Repair)==60&&!a.Upgrading&&!b.Upgrading,"Batch preview");
                Check(m.QueueGroupProduction(sites,Kind.Repair,1,mode,out receipt)==2&&receipt.Contains("460 G")&&
                    a.gold==140&&a.PlannedTier==2&&b.gold==259&&!b.Upgrading,"Batch deducts one upgrade per assigned site");
            }
            b.gold=400;
            Check(m.QueueProduction(b,Kind.Frigate,1)==null&&!b.Upgrading&&b.gold==400,"Inland restriction");
            b.held=1;
            Check(m.QueueProduction(b,Kind.Repair,1)==null&&!b.Upgrading&&b.gold==400,"Contested site");
            b.held=0;
            for(int i=0;i<21;i++)m.TestSpawn(b.tile,1,Kind.Infantry);
            Check(m.QueueProduction(b,Kind.Repair,1)==null&&!b.Upgrading&&b.gold==400,"No spending against future supply");
        }

        static void AutomaticProductionRefunds()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            // Above-cap balances exercise several concurrent prerequisites.
            a.gold=1000;
            var jet=m.QueueProduction(a,Kind.Fighter,1);
            var repair=m.QueueProduction(a,Kind.Repair,1);
            var gun=m.QueueProduction(a,Kind.Artillery,1);
            Advance(m,Battle.Hz);
            int left=a.upgradeRemaining;
            Check(m.CancelProduction(a,jet.id,1)==380&&a.PlannedTier==2&&a.upgradeRemaining==left&&
                a.UpgradeDeposit==60&&a.autoUpgradeMask==2,"Keep the active shared T2 and refund only T3");
            Check(m.CancelProduction(a,repair.id,1)==200&&a.upgradeRemaining==left&&a.PlannedTier==2,
                "Different classes still share T2");
            Check(m.CancelProduction(a,gun.id,1)==280&&!a.Upgrading&&a.gold==1000&&a.autoUpgradeMask==0&&
                a.deposits.Count==0&&m.Population(1).used==0&&m.CancelProduction(a,gun.id,1)==0,
                "Last dependent releases the active step once");

            Check(m.Upgrade(a,1),"Manual T2");
            Advance(m,7);
            left=a.upgradeRemaining;
            jet=m.QueueProduction(a,Kind.Fighter,1);
            Check(m.CancelProduction(a,jet.id,1)==380&&a.PlannedTier==2&&a.upgradeRemaining==left&&
                a.gold==940&&a.autoUpgradeMask==0,"Preserve manual progress below an automatic step");
            Check(m.CancelUpgrade(a,1)==60,"Manual refund remains available");
            gun=m.QueueProduction(a,Kind.Artillery,1);
            Check(m.Upgrade(a,1)&&m.CancelProduction(a,gun.id,1)==220&&a.PlannedTier==3&&a.gold==820,
                "A manual extension still needs the automatic tier below it");
            Check(m.CancelUpgrade(a,1)==180&&a.autoUpgradeMask==0,"Forget canceled steps");
            jet=m.QueueProduction(a,Kind.Fighter,1);
            Advance(m,a.upgradeRemaining);
            Check(a.tier==2&&m.CancelProduction(a,jet.id,1)==380&&a.tier==2&&!a.Upgrading&&a.gold==940,
                "Never refund a completed tier");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            a.gold=700;b.gold=400;
            var sites=new List<StrategyBase>{a,b};
            var plan=new List<(StrategyBase site,ProductionOrder job)>();
            Check(m.QueueGroupProduction(sites,Kind.Repair,1,ProductionMode.PerBase,out _)==2,"Automatic T2 at both bases");
            gun=m.QueueProduction(a,Kind.Artillery,1);
            int anchor=a.production[0].id;
            m.PlanProductionCancellation(sites,a,anchor,1,ProductionCancel.All,plan);
            Check(m.ProductionUpgradeRefund(plan)==60&&a.Upgrading&&b.Upgrading&&a.gold==220&&b.gold==140,
                "Preview only refunds the unused project without mutating it");
            Check(m.CancelProductionGroup(sites,a,anchor,1,ProductionCancel.All,out var receipt)==2&&
                receipt.Contains("460 G")&&a.gold==420&&a.PlannedTier==2&&a.production[0]==gun&&
                b.gold==400&&!b.Upgrading,"Ctrl evaluates each base independently");
            Check(m.Upgrade(b,1)&&m.TransferProduction(a,b,gun.id,0,1)&&!a.Upgrading&&a.gold==480&&
                m.CancelProduction(b,gun.id,1)==220&&a.gold==700&&b.Upgrading&&b.gold==340,
                "Move refunds source immediately, later cancellation preserves manual destination");

            m=Empty();a=m.Bases[0];b=m.Bases[1];sites=new(){a,b};
            a.gold=b.gold=660;
            Check(m.QueueGroupProduction(sites,Kind.Repair,1,ProductionMode.Maximum,out _)==6,"Six shared preorders");
            anchor=a.production[0].id;
            m.PlanProductionCancellation(sites,a,anchor,1,ProductionCancel.Five,plan);
            Check(plan.Count==5&&m.ProductionUpgradeRefund(plan)==60&&
                m.CancelProductionGroup(sites,a,anchor,1,ProductionCancel.Five,out receipt)==5&&receipt.Contains("1060 G")&&
                a.gold+b.gold==1060&&a.Upgrading!=b.Upgrading,"Shift excludes the sixth order's upgrade");
            var last=a.Upgrading?a:b;
            Check(last.production.Count==1&&m.CancelProduction(last,last.production[0].id,1)==260&&
                a.gold==660&&b.gold==660&&!a.Upgrading&&!b.Upgrading,"Final cancellation balances both treasuries");
        }

        static void ReadyProductionFirst()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            a.gold=b.gold=400;
            var sites=new List<StrategyBase>{a,b};
            Check(m.Upgrade(a,1)&&m.Upgrade(b,1)&&
                m.QueueGroupProduction(sites,Kind.Repair,1,ProductionMode.PerBase,out _)==2,"Two locked queues");
            var repairA=a.production[0];
            var repairB=b.production[0];
            Advance(m,4*Battle.Hz);
            Check(m.ActiveProduction(a)==null&&m.ActiveProduction(b)==null&&repairA.elapsed==0&&repairB.elapsed==0,
                "All locked orders wait");
            Check(m.QueueGroupProduction(sites,Kind.Infantry,1,ProductionMode.PerBase,out _)==2,"Two ready orders");
            var footA=a.production[1];
            var footB=b.production[1];
            int used=m.Population(1).used;
            Advance(m,Battle.Hz);
            Check(footA.elapsed==Battle.Hz&&footB.elapsed==Battle.Hz&&a.production[0]==repairA&&b.production[0]==repairB,
                "Each base trains its first ready unit without moving locked orders");
            Advance(m,Battle.Hz);
            Check(a.tier==2&&b.tier==2&&m.ActiveProduction(a)==footA&&m.ActiveProduction(b)==footB&&
                repairA.elapsed==0&&repairB.elapsed==0,"Unlock does not interrupt active training");
            Advance(m,footA.Duration-footA.elapsed);
            Check(a.built==1&&b.built==1&&a.production.Count==1&&b.production.Count==1&&
                a.production[0]==repairA&&b.production[0]==repairB,"Keep both unlocked orders");
            m.Tick();
            Check(repairA.elapsed==1&&repairB.elapsed==1&&m.Population(1).used==used,"Resume in order without charging supply again");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            a.gold=b.gold=400;
            Check(m.QueueProduction(a,Kind.Infantry,1)!=null&&m.Upgrade(b,1),"Mixed queue fixture");
            var locked=m.QueueProduction(b,Kind.Repair,1);
            Check(locked!=null&&m.QueueGroupProduction(new(){a,b},Kind.Infantry,1,ProductionMode.One,out _)==1&&
                b.production.Count==2,"Equal queue lengths prefer the base that can start immediately");
            Advance(m,b.production[1].Duration);
            Check(b.built==1&&b.tier==1&&b.production.Count==1&&b.production[0]==locked&&locked.elapsed==0,
                "Finish from the middle before the upgrade");
            Advance(m,b.upgradeRemaining+1);
            Check(locked.elapsed==1,"Previously skipped order starts on unlock");
        }

        static void ProductionDuringUpgrades()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            a.gold=b.gold=400;
            var sites=new List<StrategyBase>{a,b};
            Check(m.Upgrade(a,1)&&m.CommonProduction(sites,Kind.Artillery,1)&&
                m.QueueProduction(a,Kind.Fighter,1)==null&&a.PlannedTier==2,"Unfunded extension preserves T2");
            Advance(m,Battle.Hz);
            Check(m.Upgrade(b,1)&&m.CommonProduction(sites,Kind.Artillery,1),"Shared upcoming tier");
            var plan=new List<StrategyBase>();
            Check(m.PlanProduction(new(){b,a},Kind.Artillery,1,ProductionMode.One,plan)==null&&plan[0]==a,
                "With equal queues prefer the earlier unlock");
            Check(m.QueueGroupProduction(sites,Kind.Artillery,1,ProductionMode.PerBase,out _)==2&&
                a.gold==120&&b.gold==120&&m.Population(1).used==8,"Prepay and reserve current supply at each base");
            var first=a.production[0];
            var second=b.production[0];
            Advance(m,5*Battle.Hz);
            Check(a.tier==2&&b.tier==1&&first.elapsed==0&&second.elapsed==0&&m.Units.Count==0,
                "No production credit during construction");
            Advance(m,Battle.Hz);
            Check(b.tier==2&&first.elapsed==Battle.Hz&&second.elapsed==0,"Independent starts on unlock");
            Advance(m,first.Duration-Battle.Hz);
            Check(a.built==1&&b.built==0,"Full training time after T2");
            Advance(m,Battle.Hz);
            Check(b.built==1&&m.Population(1).used==8,"Both deployed without charging supply twice");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            a.gold=b.gold=400;
            Check(m.Upgrade(a,1)&&m.Upgrade(a,1),"Queue two levels");
            var repair=m.QueueProduction(a,Kind.Repair,1);
            Check(repair!=null&&m.CancelUpgrade(a,1,UpgradeCancel.Last)==120&&a.production[0]==repair,
                "Removing T3 preserves a T2 order");
            var foot=m.QueueProduction(a,Kind.Infantry,1);
            Advance(m,Battle.Hz);
            Check(foot!=null&&foot.elapsed==Battle.Hz&&repair.elapsed==0&&a.production[0]==repair&&
                m.ActiveProduction(a)==foot,"Train behind a waiting order");
            Check(foot.elapsed==Battle.Hz&&m.UpgradeCancelTotal(a,UpgradeCancel.All)==260&&
                m.CancelUpgrade(a,1)==260&&a.gold==300&&a.production.Count==1&&a.production[0]==foot&&
                m.Population(1).used==2,"Only incompatible jobs refunded with the prerequisite");

            Check(m.TestUpgrade(b,1),"Transfer fixture");
            b.gold=b.Capacity;
            var moving=m.QueueProduction(b,Kind.Repair,1);
            Advance(m,Battle.Hz);
            Check(moving!=null&&m.Upgrade(a,1)&&m.TransferProduction(b,a,moving.id,foot.id,1),
                "Transfer a partially trained job to a future facility");
            int payerBalance=b.gold;
            m.Tick();
            Check(foot.elapsed==2*Battle.Hz+1&&moving.elapsed==Battle.Hz&&m.CancelUpgrade(a,1)==260&&b.gold==payerBalance+200&&
                a.gold==300&&a.production[0]==foot,"Pause and refund a transferred order to its payer");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            Check(m.TestUpgrade(a,1)&&m.TestUpgrade(b,1),"Tier three fixture");
            a.gold=b.gold=500;
            Check(m.Upgrade(a,1)&&m.Upgrade(b,1)&&m.QueueProduction(b,Kind.Frigate,1)==null,
                "Inland base still rejects ships");
            Check(m.QueueProduction(a,Kind.Frigate,1)!=null&&m.QueueProduction(b,Kind.Fighter,1)!=null,
                "Reserve naval and air units during T3");
            Advance(m,9*Battle.Hz);
            Check(a.production[0].elapsed==0&&b.production[0].elapsed==0,"Wait through T3");
            m.Tick();
            Check(a.production[0].elapsed==1&&b.production[0].elapsed==1,"Training begins after T3");
        }

        static void MultiBaseProduction()
        {
            var m=Empty();
            var a=m.Bases[0];
            var b=m.Bases[1];
            var sites=new System.Collections.Generic.List<StrategyBase>{a,b};
            a.tier=4;b.tier=1;
            a.gold=a.Capacity;b.gold=b.Capacity;
            int Buy(Kind kind,bool all=false)=>m.QueueGroupProduction(sites,kind,1,all?ProductionMode.PerBase:ProductionMode.One,out _);
            m.AutoUpgradeProductionEnabled=false;
            Check(m.CommonProduction(sites,Kind.Tank,1)&&!m.CommonProduction(sites,Kind.Artillery,1),"legacy shared tier");
            Check(Buy(Kind.Artillery,true)==0&&a.gold==a.Capacity,"legacy host requires committed tiers");
            m.AutoUpgradeProductionEnabled=true;
            b.tier=4;b.gold=b.Capacity;
            Check(!m.CommonProduction(sites,Kind.Frigate,1)&&Buy(Kind.Frigate,true)==0,"inland excludes ships");
            Check(m.QueueGroupProduction(new(){a,a},Kind.Infantry,1,ProductionMode.PerBase,out _)==0&&
                m.QueueGroupProduction(new(){a,m.Bases[4]},Kind.Infantry,1,ProductionMode.PerBase,out _)==0,"invalid group");
            Check(Buy(Kind.Tank)==1&&a.production.Count==1&&Buy(Kind.Infantry)==1&&b.production.Count==1,
                "back-to-back clicks rebalance");
            Check(Buy(Kind.Infantry)==1&&b.production.Count==2,"remaining time tie break");
            Check(Buy(Kind.Infantry)==1&&a.production.Count==2,"queue length first");
            Check(Buy(Kind.Infantry,true)==2&&a.production.Count==3&&b.production.Count==3,"one per base");
            int old=b.gold;
            Check(m.CancelProduction(a,a.production[1].id,1)==100&&b.gold==old&&b.production.Count==3,"isolated refund");
            a.held=1;
            Check(Buy(Kind.Infantry,true)==1&&a.production.Count==2&&b.production.Count==4,"contested skip");
            a.held=0;a.gold=0;
            Check(Buy(Kind.Infantry)==1&&b.production.Count==5&&Buy(Kind.Infantry)==0,"funds and limit");
            m=Empty();a=m.Bases[0];b=m.Bases[1];
            sites[0]=a;sites[1]=b;
            a.gold=b.gold=400;
            m.QueueProduction(a,Kind.Infantry,1);
            for(int i=0;i<22;i++)m.Units.Add(new StrategyUnit{team=1,kind=Kind.Infantry,hp=1,tile=a.tile});
            Check(Buy(Kind.Infantry,true)==1&&b.production.Count==1&&m.Population(1)==(48,48),
                "shortest base gets last two supply");
            Check(Buy(Kind.Infantry)==0&&a.gold==300&&b.gold==300,"no overspend");
        }

        static void ShiftProduction()
        {
            var m=Empty();
            var a=m.Bases[0];var b=m.Bases[1];
            a.tier=b.tier=4;
            a.gold=b.gold=700;
            var sites=new System.Collections.Generic.List<StrategyBase>{a};
            var plan=new System.Collections.Generic.List<StrategyBase>();
            int Buy(Kind kind=Kind.Infantry)=>m.QueueGroupProduction(sites,kind,1,ProductionMode.Five,out _);
            Check(m.PlanProduction(sites,Kind.Infantry,1,ProductionMode.Five,plan)==null&&plan.Count==5&&
                a.gold==700&&a.production.Count==0,"non-mutating preview");
            Check(Buy()==5&&a.gold==200&&m.Population(1).used==10,"five at one site");
            Check(Buy()==0&&a.gold==200&&a.production.Count==5,"no batch overflow");
            int middle=a.production[2].id;
            Check(m.CancelProduction(a,middle,1)==100&&Buy()==1&&a.gold==200,"only vacant slot");
            sites.Add(b);
            Check(Buy(Kind.Tank)==3&&b.gold==160&&a.gold==200,"partial by funds, full site skipped");
            foreach(var site in sites)
                while(site.production.Count>0)m.CancelProduction(site,site.production[0].id,1);
            Check(a.gold==700&&b.gold==700&&m.Population(1).used==0,"refund all batch entries");
            m.QueueProduction(a,Kind.Tank,1);
            m.QueueProduction(a,Kind.Infantry,1);
            Check(m.PlanProduction(sites,Kind.Infantry,1,ProductionMode.Five,plan)==null&&
                plan.Count==5&&plan[0]==b&&plan[1]==b&&plan[2]==b&&plan[3]==a&&plan[4]==b,
                "projected length and remaining time after each addition");
            Check(Buy()==5&&a.production.Count==3&&b.production.Count==4&&a.gold==320&&b.gold==300,
                "five distributed in auto mode");
            Check(Buy()==3&&a.production.Count==5&&b.production.Count==5,"partial shared space");
            m=Empty();a=m.Bases[0];b=m.Bases[1];
            sites[0]=a;sites[1]=b;
            for(int i=0;i<21;i++)m.Units.Add(new StrategyUnit{team=1,kind=Kind.Infantry,hp=1,tile=a.tile});
            Check(Buy()==3&&a.production.Count==2&&b.production.Count==1&&m.Population(1)==(48,48),"batch supply limit");
            Check(Buy()==0&&a.gold==180&&b.gold==260,"no extra charge");
            m=StrategyMatch.CreateSurvival(2,1,0);
            sites.Clear();
            foreach(var site in m.Bases){site.team=1;site.gold=400;sites.Add(site);}
            Check(Buy()==5&&m.Population(1).used==10&&sites[5].production.Count==0,"five total across sixteen sites");
        }

        static void MaximumProduction()
        {
            var m=Empty();
            var a=m.Bases[0];var b=m.Bases[1];
            var sites=new System.Collections.Generic.List<StrategyBase>{a};
            var plan=new System.Collections.Generic.List<StrategyBase>();
            int Buy(Kind kind=Kind.Infantry)=>m.QueueGroupProduction(sites,kind,1,ProductionMode.Maximum,out _);
            a.gold=359;
            Check(Buy(Kind.Tank)==1&&a.gold==179,"max rounds down gold");
            Check(Buy(Kind.Tank)==0&&a.gold==179,"insufficient funds no charge");
            Check(m.CancelProduction(a,a.production[0].id,1)==180,"cancel max entry");
            a.tier=b.tier=4;
            a.gold=b.gold=700;
            Check(Buy()==5&&a.gold==200&&Buy()==0,"max limited by slots");
            sites.Add(b);
            Check(Buy()==5&&b.gold==200&&m.Population(1).used==20,"skip full base");
            foreach(var site in sites)
                while(site.production.Count>0)m.CancelProduction(site,site.production[0].id,1);
            m.QueueProduction(a,Kind.Infantry,1);
            Check(m.PlanProduction(sites,Kind.Infantry,1,ProductionMode.Maximum,plan)==null&&
                plan.Count==9&&plan[0]==b&&a.gold==600&&b.gold==700,"max preview starts at shortest");
            Check(Buy()==9&&a.production.Count==5&&b.production.Count==5&&a.gold==200&&b.gold==200,"more than five total");

            m=Empty();a=m.Bases[0];b=m.Bases[1];
            sites[0]=a;sites[1]=b;
            m.QueueProduction(a,Kind.Tank,1);
            for(int i=0;i<19;i++)m.Units.Add(new StrategyUnit{team=1,kind=Kind.Infantry,hp=1,tile=a.tile});
            Check(Buy()==3&&a.production.Count==2&&b.production.Count==2&&m.Population(1)==(48,48),
                "population limited allocation compares length then remaining time");
            Check(Buy()==0&&a.gold==100&&b.gold==160,"no overspending when population full");

            m=StrategyMatch.CreateSurvival(2,1,0);
            sites.Clear();
            foreach(var site in m.Bases){site.team=1;site.tier=4;site.gold=700;sites.Add(site);}
            Check(Buy()==80&&m.Population(1).used==160&&sites.TrueForAll(site=>site.production.Count==5&&site.gold==200),
                "max all slots across sixteen bases");
        }

        static void BatchCancellation()
        {
            var m=StrategyMatch.CreateSurvival(2,1,0);
            var a=m.Bases[0];var b=m.Bases[1];var outside=m.Bases[3];
            var sites=new System.Collections.Generic.List<StrategyBase>{a,b};
            var plan=new System.Collections.Generic.List<(StrategyBase site,ProductionOrder job)>();
            foreach(var depot in new[]{a,b,outside})
            {
                depot.team=1;depot.tier=4;depot.gold=700;depot.HP=depot.MaxHP;
            }
            var unrelated=m.QueueProduction(outside,Kind.Infantry,1);
            var armor=m.QueueProduction(a,Kind.Tank,1);
            var running=m.QueueProduction(b,Kind.Infantry,1);
            var medic=m.QueueProduction(b,Kind.Medic,1);
            Check(m.QueueGroupProduction(sites,Kind.Infantry,1,ProductionMode.Maximum,out _)==7,"mixed cancellation setup");
            armor.elapsed=22;running.elapsed=30;
            var clicked=a.production[1];
            int supply=m.Population(1).used;
            int Cancel(ProductionCancel mode)=>m.CancelProductionGroup(sites,a,clicked.id,1,mode,out _);
            m.PlanProductionCancellation(sites,a,clicked.id,1,ProductionCancel.Five,plan);
            Check(plan.Count==5&&plan[0].job==clicked&&!plan.Exists(e=>e.job==running||e.job.kind!=Kind.Infantry)&&
                a.production.Count==5&&b.production.Count==5,"preview includes clicked job without mutations");
            Check(m.CancelProductionGroup(new(){a,m.Bases[2]},a,clicked.id,1,ProductionCancel.All,out _)==0&&
                m.CancelProductionGroup(new(){a,a},a,clicked.id,1,ProductionCancel.Five,out _)==0&&
                m.CancelProductionGroup(new(){b},a,clicked.id,1,ProductionCancel.All,out _)==0,"reject wrong ownership or selection");
            Check(Cancel(ProductionCancel.Five)==5&&m.Population(1).used==supply-10&&
                a.gold+b.gold==700*2-180-120-300,"five across selected bases");
            foreach(var entry in plan)Check(!entry.site.production.Contains(entry.job),"preview agrees with cancellation");
            Check(a.production[0]==armor&&armor.elapsed==22&&b.production[0]==running&&running.elapsed==30&&
                b.production[1]==medic,"preserve progress and order");
            Check(Cancel(ProductionCancel.All)==0&&m.Population(1).used==supply-10,"stale clicked ID cannot trigger again");
            Check(m.CancelProductionGroup(sites,b,running.id,1,ProductionCancel.All,out _)==3&&
                a.production.Count==1&&b.production.Count==1&&b.production[0]==medic&&medic.elapsed==0&&
                a.gold==520&&b.gold==580&&outside.production[0]==unrelated&&outside.gold==600&&
                m.Population(1).used==supply-16,"refund at source, unselected depot unchanged");
            Check(m.CancelProductionGroup(new(){a},a,armor.id,1,ProductionCancel.Five,out _)==1&&
                a.gold==700&&b.gold==580,"fewer than five and full refund on active job");
            foreach(var site in sites)
                while(site.production.Count>0)m.CancelProduction(site,site.production[0].id,1);
            Check(m.QueueGroupProduction(sites,Kind.Infantry,1,ProductionMode.Maximum,out _)==10&&
                m.CancelProductionGroup(sites,b,b.production[2].id,1,ProductionCancel.All,out _)==10&&
                a.gold==700&&b.gold==700&&m.Population(1).used==2,"Ctrl cancels more than five");
        }

        static void InfantryCover()
        {
            var m=Empty();
            var infantry=Recruit(m,Kind.Infantry);
            var tank=Recruit(m,Kind.Tank);
            var gun=Recruit(m,Kind.Artillery,2);
            var cell=m.Tile(6,9);
            infantry.tile=tank.tile=cell;
            foreach(GroundType terrain in Enum.GetValues(typeof(GroundType)))
            {
                cell.SetTerrain(terrain);
                Check(m.CanBuild(infantry,Fortification.Trench)==(terrain==GroundType.Plain),"Plain construction only");
            }
            cell.SetTerrain(GroundType.Plain);
            Check(!m.CanBuild(tank,Fortification.Bunker)&&!m.CanBuild(gun,Fortification.Trench),"Infantry only");
            Check(m.BuildCover(infantry,Fortification.Trench),"Start trench");
            Advance(m,2*Battle.Hz);
            m.Halt(infantry);
            Advance(m,3*Battle.Hz);
            Check(cell.fort==Fortification.None,"Cancelled trench");
            foreach(var type in new[]{Fortification.Trench,Fortification.Bunker})
            {
                Check(m.BuildCover(infantry,type),"Start "+type);
                Advance(m,StrategyMatch.BuildTicks(type)-1);
                Check(cell.fort!=type&&infantry.building==type,"No early cover");
                m.Tick();
                Check(infantry.Sheltered&&cell.fort==type&&!m.CanBuild(infantry,type)&&
                    cell.FortHP==(type==Fortification.Bunker?180:90),"Completed "+type);
                int misses=0;
                for(int i=1;i<=10000;i++)
                {
                    gun.shots=i;
                    if(m.StoppedByCover(gun,infantry))misses++;
                    Check(!m.StoppedByCover(gun,tank),"No vehicle bonus");
                }
                Check(Math.Abs(misses-(type==Fortification.Bunker?6000:4000))<200,"Cover rate "+misses);
            }
            Check(m.Order(infantry,m.Tile(7,9)),"Leave bunker");
            m.Tick();
            Check(!infantry.Sheltered&&cell.fort==Fortification.Bunker,"Vacant bunker persists");
            foreach(var weapon in new[]{Kind.Artillery,Kind.Rocket,Kind.Destroyer,Kind.Frigate,Kind.Tank})
            {
                var battle=Empty();
                var attacker=battle.TestSpawn(battle.Tile(5,9),1,weapon);
                var victim=battle.TestSpawn(battle.Tile(7,9),2,Kind.Infantry);
                foreach(var t in battle.Tiles)if(!t.sea&&t.site==null)t.SetTerrain(GroundType.Plain);
                battle.Tick();
                Check(attacker.lastVictim==victim&&victim.hp==victim.Spec.hp-attacker.Spec.damage,"First strike "+weapon);
                Check(victim.tile.fort==(weapon==Kind.Tank?Fortification.None:Fortification.Crater),"Crater "+weapon);
                if(weapon==Kind.Tank)continue;
                Check(victim.Sheltered&&victim.tile.CoverPercent==40,"Crater occupied");
                if(weapon==Kind.Artillery)
                {
                    var neighbor=battle.TestSpawn(victim.tile,2,Kind.Tank);
                    attacker.ready=0;
                    do{attacker.shots++;}while(!battle.StoppedByCover(attacker,victim));
                    attacker.shots--;
                    int hp=victim.hp;
                    battle.Tick();
                    Check(attacker.missed&&victim.hp==hp&&neighbor.hp==neighbor.Spec.hp-attacker.Spec.damage/2,
                        "A sheltered squad cannot protect a nearby tank from splash");
                }
                battle.ActingTeam=2;
                Check(battle.BuildCover(victim,Fortification.Bunker),"Upgrade crater");
                Check(battle.Order(victim,battle.Tile(8,9))&&victim.building==Fortification.None,"Movement cancels work");
            }
        }

        static void FortDurability()
        {
            foreach(var weapon in new[]{Kind.Tank,Kind.Frigate,Kind.Destroyer,Kind.Artillery,Kind.Rocket})
            {
                var m=Empty();
                var tile=m.Tile(7,9);
                tile.SetTerrain(GroundType.Plain);
                tile.SetFort(Fortification.Bunker);
                var squad=m.TestSpawn(tile,1,Kind.Infantry);
                var gun=m.TestSpawn(m.Tile(5,9),2,weapon);
                m.Tile(6,9).SetTerrain(GroundType.Plain);
                // Even a successful evasion leaves the structure exposed.
                do{gun.shots++;}while(!m.StoppedByCover(gun,squad));
                gun.shots--;
                m.Tick();
                int damage=weapon==Kind.Tank?0:gun.Spec.damage;
                Check(gun.missed&&squad.hp==squad.Spec.hp&&tile.FortHP==180-damage,"Fort impact "+weapon);
                if(weapon!=Kind.Rocket)continue;
                gun.ready=0;
                m.Tick();
                Check(tile.fort==Fortification.Crater&&tile.FortHP==0&&squad.Sheltered&&
                    tile.CoverPercent==40,"Two rockets leave crater cover");
                m.SetHoldFire(gun,true);
                Check(m.BuildCover(squad,Fortification.Bunker),"Rebuild on shell hole");
                Advance(m,StrategyMatch.BuildTicks(Fortification.Bunker));
                Check(tile.FortHP==180&&tile.CoverPercent==60,"Rebuilt bunker at full strength");
            }

            var battle=Empty();
            var bunker=battle.Tile(7,9);
            var trench=battle.Tile(6,9);
            foreach(var t in new[]{bunker,trench})t.SetTerrain(GroundType.Plain);
            bunker.SetFort(Fortification.Bunker);
            trench.SetFort(Fortification.Trench);
            battle.TestSpawn(bunker,1,Kind.Infantry);
            battle.TestSpawn(bunker,1,Kind.Infantry);
            var gunner=battle.TestSpawn(battle.Tile(9,9),2,Kind.Artillery);
            for(int i=1;i<=3;i++)
            {
                gunner.ready=0;
                battle.Tick();
                Check(bunker.FortHP==180-i*60&&trench.FortHP==90-i*30,"One impact per tile "+i);
            }
            Check(bunker.fort==Fortification.Crater&&trench.fort==Fortification.Crater,"Empty trench destroyed by splash");

            var upgrade=Empty();
            var worker=upgrade.TestSpawn(upgrade.Tile(7,9),1,Kind.Infantry);
            upgrade.Tile(6,9).SetTerrain(GroundType.Plain);
            worker.tile.SetTerrain(GroundType.Plain);
            worker.tile.SetFort(Fortification.Trench);
            Check(upgrade.BuildCover(worker,Fortification.Bunker),"Upgrade under fire");
            var artillery=upgrade.TestSpawn(upgrade.Tile(5,9),2,Kind.Artillery);
            upgrade.Tick();
            Check(artillery.lastVictim==worker,"Artillery sees the construction crew");
            Check(worker.tile.FortHP==30&&worker.building==Fortification.Bunker,"Damaged trench during upgrade");
            artillery.ready=0;
            upgrade.Tick();
            Check(worker.tile.fort==Fortification.Crater&&worker.building==Fortification.None,"Collapse cancels upgrade");
        }

        internal static StrategyMatch CoverDrill()
        {
            var m=new StrategyMatch();
            m.SetCampaignLevel(10);
            m.Units.Clear();
            foreach(var b in m.Bases)b.gold=0;
            foreach(var t in m.Tiles)if(!t.sea&&t.site==null)t.SetTerrain(GroundType.Plain);
            return m;
        }

        // Leave a real shell hole in front of an advancing squad.
        internal static StrategyMatch CraterDrill(out StrategyUnit squad)
        {
            var m=CoverDrill();
            var gun=m.TestSpawn(m.Tile(6,9),1,Kind.Artillery);
            var tank=m.TestSpawn(m.Tile(8,9),2,Kind.Tank);
            m.Tick();
            Check(tank.tile.fort==Fortification.Crater,"AI drill impact");
            m.SetHoldFire(gun,true);
            m.Units.Remove(tank);
            m.TestSpawn(m.Tile(7,9),1,Kind.Infantry);
            squad=m.TestSpawn(m.Tile(9,9),2,Kind.Infantry);
            return m;
        }

        static void EnemyCover()
        {
            foreach(bool threatened in new[]{false,true})
            {
                var m=CoverDrill();
                var guard=m.TestSpawn(m.Tile(18,10),2,Kind.Infantry);
                var column=m.TestSpawn(m.Tile(13,10),2,Kind.Infantry);
                if(threatened)m.TestSpawn(m.Tile(15,10),1,Kind.Infantry);
                var type=threatened?Fortification.Trench:Fortification.Bunker;
                Check(!m.CanBuild(guard,type),"Player cannot build for AI");
                Advance(m,Battle.Hz-1);
                Check(guard.coverPost==null,"No construction before opening delay");
                m.Tick();
                Check(guard.building==type&&column.coverPost==null&&column.goal!=null,"Spare guard "+type);
                Advance(m,StrategyMatch.BuildTicks(type));
                Check(guard.Sheltered&&guard.tile.fort==type,"AI completed "+type);
                Advance(m,10*Battle.Hz);
                Check(guard.coverPost==null&&guard.next!=null,"Guard rejoins the advance");
            }
            var defense=CoverDrill();
            var worker=defense.TestSpawn(defense.Tile(18,10),2,Kind.Infantry);
            defense.TestSpawn(defense.Tile(13,10),2,Kind.Infantry);
            Advance(defense,Battle.Hz);
            var raider=defense.TestSpawn(defense.Tile(17,10),1,Kind.Infantry);
            defense.Tick();
            Check(worker.building==Fortification.None&&worker.lastVictim==raider,"Stop digging to return fire");

            var field=CoverDrill();
            var wounded=field.TestSpawn(field.Tile(9,9),2,Kind.Infantry);
            wounded.hp=wounded.Spec.hp/2;
            field.TestSpawn(field.Tile(8,9),2,Kind.Infantry);
            field.TestSpawn(field.Tile(7,9),1,Kind.Infantry);
            Advance(field,Battle.Hz);
            Check(wounded.building==Fortification.Trench,"Wounded reserve digs behind the lead squad");

            var fight=CraterDrill(out var squad);
            Advance(fight,Battle.Hz);
            Check(squad.coverPost==fight.Tile(8,9)&&squad.next==squad.coverPost,"Divert to shell hole");
            Advance(fight,squad.TravelTicks(squad.coverPost));
            Check(squad.Sheltered&&squad.tile.fort==Fortification.Crater&&squad.shots>0&&
                squad.building==Fortification.None,"Fire from crater without rebuilding");
            var fire=CraterDrill(out var other);
            fire.TestFire(Kind.Tank,fire.Tile(8,9),1);
            Advance(fire,Battle.Hz);
            Check(other.coverPost==null,"Reject burning crater");

            var approach=CraterDrill(out var distant);
            distant.tile=approach.Tile(10,9);
            Advance(approach,Battle.Hz+2*distant.TravelTicks(approach.Tile(8,9)));
            Check(distant.Sheltered&&distant.coverPost==approach.Tile(8,9)&&distant.coverUntil>approach.Ticks,
                "Two-hop approach leaves time to fire");

            var training=StrategyMatch.CreateTraining();
            foreach(var b in training.Bases)b.gold=0;
            var trench=training.Tile(9,9);
            trench.SetTerrain(GroundType.Plain);
            trench.SetFort(Fortification.Crater);
            var bot=training.TestSpawn(training.Tile(10,9),2,Kind.Infantry);
            var human=training.TestSpawn(training.Tile(8,9),1,Kind.Infantry);
            Advance(training,Battle.Hz);
            Check(bot.coverPost==trench&&human.coverPost==null&&human.goal==null,"Training bot only");
        }

        public static string Run()
        {
            MissileCombat();
            MissileCommanders();
            MissileEvacuation();
            InfantryCover();
            FortDurability();
            EnemyCover();
            FireAmbushReturn();
            EscapeWrecks();
            WreckRoutes();
            ForestHazard();
            ForestRoutes();
            BatchCancellation();
            MaximumProduction();
            ShiftProduction();
            TransferOrders();
            TransferUpgradeOrders();
            MultiBaseProduction();
            AutomaticProductionUpgrades();
            AutomaticProductionRefunds();
            ReadyProductionFirst();
            ProductionDuringUpgrades();
            ProductionTiming();
            FirstPier();
            CampaignLevels();
            Tiers();
            TimedUpgrades();
            QueuedUpgrades();
            ClearQueuedUpgrades();
            MaximumUpgrades();
            UpgradeCancellation();
            GroupUpgradeCancellation();
            TierEconomy();
            Turrets();
            AutomaticSupport();
            BaseRepairs();
            PriorityBaseRepairs();
            StandbyBaseRepairs();
            StandbyUnitRepairs();
            StandbyMedic();
            BaseDispatch();
            SupportHealthPriority();
            MovingTriage();
            TreatmentTriage();
            EmergencySupport();
            StabilizePatient();
            SupportSwitchExceptions();
            ContinuousSupport();
            FieldRepair();
            FieldMedicine();
            SupportCommanders();
            var names=new System.Collections.Generic.HashSet<string>();
            var coasts=new System.Collections.Generic.HashSet<string>();
            foreach(var op in TheaterOperation.All)
            {
                var map=new StrategyMatch(false,names.Count);
                Check(map.CampaignDelaySeconds(5)==Math.Max(5,18-map.mission)&&
                    map.CampaignDelaySeconds(1)>map.CampaignDelaySeconds(5)&&map.CampaignDelaySeconds(10)==1,
                    "Campaign timing "+op.name);
                Check(names.Add(op.name)&&coasts.Add(op.coast)&&map.Tiles.Length>=308,"Unique operation");
                Check(map.Bases[0].port&&map.Bases[2].port&&map.Bases[4].port,"Port access "+op.name);
                var retry=new StrategyMatch(false,map.mission);
                var kinds=new System.Collections.Generic.HashSet<GroundType>();
                foreach(var tile in map.Tiles)
                {
                    kinds.Add(tile.terrain);
                    Check(tile.terrain==retry.Tiles[tile.id].terrain,"Different terrain on retry");
                    if(tile.site!=null)Check(tile.terrain==GroundType.Plain,"Covered base");
                    if(tile.terrain==GroundType.Bridge)
                        Check(StrategyMatch.Traversable(Kind.Frigate,tile)&&StrategyMatch.Traversable(Kind.Tank,tile)
                            &&tile.roads.Count==2,"Broken crossing");
                }
                Check(kinds.Contains(GroundType.Hill)&&kinds.Contains(GroundType.Forest)&&kinds.Contains(GroundType.Road),"Terrain variety");
                foreach(var b in map.Bases)
                    Check(!b.tile.sea&&b.tile.site==b&&map.Deployment(b,Kind.Tank)!=null,"Base "+op.name);
                foreach(var u in map.Units)
                    Check(StrategyMatch.Traversable(u.kind,u.tile)&&u.tile.site==null,"Start "+op.name);
                map.Units.Clear();
                var column=Recruit(map,Kind.Tank);
                foreach(var b in map.Bases)
                    Check(map.Order(column,b.tile),"Unreachable "+op.name+" "+b.name);
            }
            Check(names.Count==20,"Campaign length");
            Economy();
            ProductionRally();
            LeaderRally();
            AttackRally();
            RallyRoutes();
            CancelRallySteps();
            ProductionHold();
            ProductionPatrol();
            ProductionAttackMove();
            Vision();
            TierSight();
            TerrainVision();
            Ambush();
            AmbushDamage();
            Reambush();
            AutoAmbush();
            EnemyAmbush();
            ForestFire();
            RidgeFire();
            TerrainRules();
            Stacking();
            FieldOrders();
            MovementAndCombat();
            BaseHealth();
            AttackMove();
            PopulationRules();
            CancelWaypoint();
            ClearUnitQueue();
            CancelQueuedOrders();
            QueuedOrders();
            PatrolOrders();
            HoldPositionOrders();
            EscortOrders();
            Siege();
            InfantryOnly();
            Capture();
            var passive = new StrategyMatch();
            Advance(passive, 360 * 20);
            Check(passive.Finished && !passive.Won && !passive.Bases.Exists(b => b.team == 1),
                "Computer failed to capture undefended territory within six minutes");
            return $"PASS Strategy · same-type batch cancellation and per-base refunds, Ctrl max gold, slots and population, shortest first across 16 bases, Shift production, five total, simulated balancing and partial limits, common roster, shortest queue, batch production, shared population, timed production for all 13 classes, queue limits, concurrent bases, refunds, occupied exits, T1-T4 separate base HP, base sight, defense turrets, local income, capacity, upgrades and production, automatic support for both sides, enemy patrols, forest ambush, 5s ceasefire, normal fire while detected and automatic rearm for both teams, exposure, ridge fire, shared vision, fog, terrain, cover, route timing, 3 surface slots plus aircraft, rally, production rally, economy, dispatch, merge, base services, movement, combat, capture, AI victory at {passive.Ticks / 20f:0.0}s";
        }
    }
}
