using System;
using System.Collections.Generic;

namespace Coast
{
    internal static class SurvivalTests
    {
        static void Check(bool condition,string reason)
        {
            if(!condition)throw new InvalidOperationException("Survival · "+reason);
        }

        static void MapAndOwnership()
        {
            for(int players=2;players<=4;players++)
            {
                var m=StrategyMatch.CreateSurvival(players,players,0);
                Check(m.Survival&&m.Tiles.Length==4*StrategyMatch.Width*StrategyMatch.Height&&
                    m.Tile(43,27)==m.Tiles[1231]&&m.Tile(44,1)==null,"Board dimensions");
                Check(m.Bases.Count==16&&m.Owned(0)==16-players&&
                    m.Bases.TrueForAll(b=>b.team==0?b.gold==0:b.team<=players&&b.port),"Only active ports are owned");
                Check(m.Units.Count==0,"No troops before first order");
                for(int side=1;side<=players;side++)
                {
                    var port=m.Bases[(side-1)*2];
                    var hq=m.Bases[2*side-1];
                    Check(m.Owned(side)==1&&port.team==side&&hq.team==0&&port.gold==100&&hq.gold==0&&
                        port.tier==1&&hq.tier==1&&port.built==0&&hq.built==0,"Starting bases and funds");
                    Check(m.Produce(hq,Kind.Infantry,side)==null&&!m.Upgrade(hq,side),"Neutral base cannot be used");
                    Check(port.port&&m.Deployment(port,Kind.Frigate)!=null&&
                        m.Deployment(port,Kind.Tank)!=null,"All ports accessible");
                    Check(m.Produce(port,Kind.Tank,side)==null&&port.gold==100,"Cannot afford a tank at start");
                    var infantry=m.Produce(port,Kind.Infantry,side);
                    Check(infantry!=null&&port.gold==0&&port.HP==200,"One infantry squad spends the opening budget");
                    foreach(var b in m.Bases)
                        Check(!b.tile.sea&&m.Preview(infantry,b.tile,null,new List<StrategyTile>()),"Reachable base "+b.name);
                }
                var home=m.Bases[2*players-2];
                var opening=m.Bases[0];
                Check(!m.Visible(opening.tile)&&m.Visible(home.tile)&&m.Visible(opening.tile,1)&&
                    !m.Visible(home.tile,1),"Independent home vision");
                var rally=m.PlanRally(m.Units,home.tile,null);
                Check(rally.Count==1&&rally.TrueForAll(p=>p.unit.team==players),"Rally own units only");
                for(int i=0;i<36*Battle.Hz;i++)m.Tick();
                Check(home.gold==180&&m.Bases.TrueForAll(b=>b.team!=0||b.gold==0),"Income only at owned ports");
                int gold=home.gold;
                Check(m.Dispatch(opening,Kind.Tank,home.tile,null)==null&&
                    m.Dispatch(home,Kind.Tank,opening.tile,null)?.team==players&&
                    home.gold==gold-Rules.Get(Kind.Tank).cost,"Local spending");
                m.ActingTeam=1;
                Check(m.Dispatch(home,Kind.Tank,opening.tile,null)==null&&
                    m.Dispatch(opening,Kind.Tank,home.tile,null)?.team==1&&!m.Visible(opening.tile),"Remote spending");
                m.ActingTeam=players;
                foreach(var t in m.Tiles)
                    foreach(int n in t.neighbors)
                        Check(t.Distance(m.Tiles[n])==1&&Array.IndexOf(m.Tiles[n].neighbors,t.id)>=0,"Hex adjacency");
            }
        }

        static void Ambush()
        {
            var m=StrategyMatch.CreateSurvival(4,3,0);
            for(int i=0;i<16*Battle.Hz;i++)m.Tick();
            var guard=m.Produce(m.Bases[4],Kind.Tank,3);
            var foe=m.Produce(m.Bases[6],Kind.Infantry,4);
            guard.tile=m.Tile(20,14);
            guard.tile.SetTerrain(GroundType.Forest);
            m.Tile(19,14).SetTerrain(GroundType.Plain);
            m.Tile(18,14).SetTerrain(GroundType.Plain);
            foe.tile=m.Tile(17,14);
            m.RefreshVision();
            Check(m.Spotted(guard)&&!m.Spotted(guard,4)&&!m.Spotted(guard,1)&&!m.Spotted(guard,2)&&
                m.SetAmbush(guard,true,true),"P3 concealed from P4");
            foe.tile=m.Tile(18,14);
            int before=foe.hp;
            m.Tick();
            Check(m.ObservedByEnemy(guard)&&m.Spotted(guard,4)&&!m.Spotted(guard,1)&&!m.Spotted(guard,2)&&
                foe.hp==before-guard.Spec.damage*2&&guard.Rearming,"P4 triggers only P3's ambush");
            foe.tile=m.Tile(17,14);
            for(int i=0;i<StrategyMatch.ExposureSeconds*Battle.Hz;i++)m.Tick();
            Check(!m.Spotted(guard,4)&&guard.Ambushing,"P3 re-conceals");
            foe.tile=m.Tile(18,14);
            foe.hp=1;
            m.Tick();
            Check(m.TeamKills(3)==1&&m.TeamLosses(4)==1&&m.TeamKills(1)==0&&m.TeamKills(2)==0,"Independent scores");
        }

        static void LastFlag()
        {
            var m=StrategyMatch.CreateSurvival(4,2,0);
            m.Tick();
            m.Forfeit(3);
            m.Forfeit(4);
            Check(m.Eliminated(3)&&m.Eliminated(4)&&m.Owned(0)==14&&!m.Units.Exists(u=>u.team>2),"Departure");
            var last=m.Bases[15];
            foreach(var b in m.Bases)if(b!=last)b.team=2;
            m.Tick();
            int outAt=m.Ticks;
            Check(m.Eliminated(1)&&!m.Finished&&m.Winner==0&&!m.Units.Exists(u=>u.team==1),"Neutral still required");
            var infantry=m.Produce(m.Bases[2],Kind.Infantry,2);
            infantry.tile=last.tile;
            for(int i=0;i<StrategyBase.Hold-1;i++)m.Tick();
            Check(!m.Finished&&last.team==0,"Three-second occupation");
            m.Tick();
            Check(m.Won&&m.Finished&&m.Winner==2&&m.Owned(2)==m.Bases.Count&&m.SurvivalTicks(1)==outAt&&
                m.SurvivalTicks(2)==m.Ticks,"Last flag and individual survival times");
        }

        static void TrainingDuel(StrategyMatch match,int defender,int attacker,int percent)
        {
            match.TurretsEnabled=false;
            match.SetConditions(WeatherMode.Clear,Daylight.Day);
            var target=match.TestSpawn(match.Tile(10,8),defender,Kind.Tank);
            var bot=match.TestSpawn(match.Tile(11,8),attacker,Kind.Tank);
            foreach(var u in match.Units)
            {
                u.tile.SetTerrain(GroundType.Plain);
                match.HoldPosition(u);
                u.ready=0;
            }
            match.Tick();
            Check(target.hp==target.Spec.hp-(bot.Spec.damage*percent+50)/100&&bot.hp==bot.Spec.hp-target.Spec.damage,
                $"Training {match.TrainingLevel} damage P{attacker} vs P{defender}");
        }

        static void TrainingLevels()
        {
            for(int team=2;team<=4;team++)TrainingDuel(StrategyMatch.CreateTraining(1),1,team,40);
            TrainingDuel(StrategyMatch.CreateTraining(1),2,3,100);
            TrainingDuel(StrategyMatch.CreateSurvival(4,1,(1<<2)|(1<<3)|(1<<4)),1,2,100);
            var captured=StrategyMatch.CreateTraining(1).Bases[1];
            captured.team=4;
            Check(captured.Income==2,"Bot income after capture");
            captured.team=1;
            Check(captured.Income==10&&captured.IncomeAt(4)==16,"Player income after recapture");
            int previousInterval=int.MaxValue;
            for(int level=1;level<=StrategyMatch.MaxDifficulty;level++)
            {
                var m=StrategyMatch.CreateTraining(level);
                int interval=StrategyMatch.BotInterval(level);
                var (delay,period,player,enemy,damage)=level switch
                {
                    1=>(50,10*Battle.Hz,10,2,40),
                    2=>(32,7*Battle.Hz,8,3,55),
                    3=>(20,5*Battle.Hz,7,4,70),
                    4=>(8,3*Battle.Hz,6,4,85),
                    _=>(0,Battle.Hz-(level-5)*Battle.Hz/10,5,5,100)
                };
                Check(StrategyMatch.BotDelaySeconds(level)==delay&&interval==period,"Training pacing "+level);
                Check(m.Bases.TrueForAll(b=>b.Income==(b.team==0?5:b.team==1?player:enemy)),"Training income "+level);
                if(level>1)TrainingDuel(StrategyMatch.CreateTraining(level),1,2,damage);
                Check(m.TrainingLevel==level&&interval<previousInterval&&m.Units.Count==0&&m.Owned(0)==12&&
                    m.Owned(1)==1&&m.Owned(2)==1&&m.Owned(3)==1&&m.Owned(4)==1,"Training level "+level);
                Check(m.Bases.TrueForAll(b=>b.gold==(b.team==0?0:100)),"Equal human and bot starting funds "+level);
                previousInterval=interval;
                int first=StrategyMatch.BotDelaySeconds(level)*Battle.Hz+interval/4;
                for(int i=1;i<first;i++)m.Tick();
                Check(m.Units.Count==0&&!m.Bases.Exists(b=>b.built>0||b.production.Count>0),"Training opening "+level);
                m.Tick();
                var site=m.Bases[2];
                Check(site.production.Count==1&&site.built==0&&site.gold==100+first/Battle.Hz*site.Income-site.production[0].Cost,
                    "Bot pays from training income "+level);
                int duration=site.production[0].Duration;
                for(int i=1;i<duration;i++)m.Tick();
                Check(site.built==0,"No early production "+level);
                m.Tick();
                Check(site.built==1,"First production "+level);
                for(int i=0;i<interval;i++)m.Tick();
                Check(m.Bases.Exists(b=>b.team==2&&b.built>0)&&m.Units.Exists(u=>u.team==2&&u.goal!=null),
                    "Training AI mobilizes "+level);
            }
        }

        static void CrashDamage()
        {
            foreach(bool naval in new[]{false,true})
            {
                var m=StrategyMatch.CreateSurvival(4,1,0);
                m.TurretsEnabled=false;
                var kind=naval?Kind.Frigate:Kind.Tank;
                var plane=naval?Kind.Heli:Kind.Fighter;
                int row=naval?1:12,side=naval?2:1;
                StrategyUnit Add(Kind type,int team,int x)
                {
                    var u=new StrategyUnit{id=m.Units.Count+1,kind=type,team=team,hp=Rules.Get(type).hp,
                        tile=m.Tile(x,row),fireMode=FireMode.Hold};
                    m.Units.Add(u);
                    return u;
                }
                var source=Add(plane,side,12);
                var ally=Add(kind,side,12);
                var other=Add(kind,3,12);
                var air=Add(Kind.Heli,3,12);
                var leaving=Add(kind,side,11);
                var entering=Add(kind,3,14);
                var weak=Add(kind,side,13);
                var victim=Add(kind,3,11);
                weak.hp=victim.hp=12;
                source.damageTaken=source.hp;
                source.lethalTeam=3;
                m.Tick();
                int hp=ally.hp;
                Check(source.hp==0&&m.crashes.Count==1,"schedule crash");
                StrategyMatch Copy(int team,bool supports=true)
                {
                    var copy=StrategyMatch.CreateSurvival(4,team,0);
                    copy.TurretsEnabled=m.TurretsEnabled;
                    using var stream=new System.IO.MemoryStream();
                    m.WriteWorld(new System.IO.BinaryWriter(stream),team,supports);
                    stream.Position=0;
                    copy.ReadWorld(new System.IO.BinaryReader(stream));
                    return copy;
                }
                var remote=Copy(3);
                Check(remote.crashes.Count==1&&remote.crashes[0].tile.id==source.Location.id&&
                    remote.crashes[0].tick==1+Rules.CrashTicks(plane),"visible crash synchronization");
                Check(Copy(4).crashes.Count==0&&Copy(3,false).crashes.Count==0,"hidden and legacy snapshots");
                for(int i=1;i<Rules.CrashTicks(plane);i++)m.Tick();
                Check(ally.hp==hp&&other.hp==hp&&victim.hp==12,"no premature damage");
                leaving.tile=m.Tile(10,row);
                entering.tile=m.Tile(13,row);
                m.Tick();
                // Two secondary detonations, one on each side of the aircraft.
                // Center is struck by both inner rings. At x=10 only a frigate's
                // third ring can reach from the opposite side at x=13.
                int center=naval?26+20+20:34+12+12;
                int near=naval?13+40+8:17+24+3;
                int outer=naval?4+20+3:7+12;
                Check(ally.hp==hp-center&&other.hp==hp-center&&air.hp==air.Spec.hp,
                    "crash and two secondary explosions on both sides");
                Check(leaving.hp==hp-outer&&entering.hp==hp-near&&weak.hp==0&&victim.hp==0,"current positions and lethal splash");
                Check(m.TeamKills(side)==1&&m.TeamLosses(side)==2&&m.TeamLosses(3)==1,"no friendly kill credit");
                var after=Copy(3);
                Check(after.crashes.Count==0&&after.Units.Find(u=>u.id==other.id).hp==hp-center,"remote impact HP");
                m.Tick();
                for(int i=2;i<Battle.Hz;i++)m.Tick();
                Check(other.hp==hp-center&&entering.hp==hp-near,"no fire before one second");
                Check(ally.next!=null&&other.next!=null&&air.next==null,"both sides escape, aircraft stay");
                // Cancel automatic hops before repositioning the two fire pulse probes.
                m.HoldPosition(leaving);
                m.HoldPosition(entering);
                leaving.fireMode=entering.fireMode=FireMode.Hold;
                leaving.tile=m.Tile(17,row);
                entering.tile=m.Tile(12,row);
                m.Tick();
                // The flanking frigates burn for 4 each. On land, two tanks flank the fighter.
                int burn=naval?4+4:2+7+2;
                Check(other.hp==hp-center-burn&&ally.hp==other.hp&&air.hp==air.Spec.hp,"fire on both teams, surface only");
                Check(leaving.hp==hp-outer&&entering.hp==hp-near-burn,"recheck positions at fire time");
                Check(Copy(3).Units.Find(u=>u.id==other.id).hp==other.hp,"remote burn HP");
                var casualty=Add(Kind.Infantry,3,14);
                casualty.hp=2;
                for(int i=0;i<Battle.Hz;i++)m.Tick();
                Check(casualty.hp==0&&m.TeamKills(side)==2,"lethal fire credit");
            }
        }

        static void FirePreview()
        {
            var host=StrategyMatch.CreateSurvival(4,1,0);
            var center=host.Tile(12,12);
            var mover=new StrategyUnit{id=1,kind=Kind.Tank,hp=300,team=1,tile=host.Tile(10,12)};
            host.Units.Add(mover);
            host.Units.Add(new StrategyUnit{id=2,kind=Kind.Heli,hp=100,team=1,tile=center});
            host.RefreshVision();
            Check(host.Visible(center,1)&&!host.Visible(host.Tile(24,13),1),"route sight fixture");
            host.TestFire(Kind.AA,center,2);
            host.TestFire(Kind.AA,host.Tile(24,13),2);
            StrategyMatch Copy(bool preview)
            {
                var copy=StrategyMatch.CreateSurvival(4,1,0);
                using var stream=new System.IO.MemoryStream();
                host.WriteWorld(new System.IO.BinaryWriter(stream),1,showFires:preview);
                stream.Position=0;
                copy.ReadWorld(new System.IO.BinaryReader(stream));
                return copy;
            }
            var client=Copy(true);
            Check(host.TestFires==2&&client.TestFires==1&&Copy(false).TestFires==0,"visible fires only, legacy clients");
            var a=new List<StrategyTile>();
            var b=new List<StrategyTile>();
            Check(host.Preview(mover,host.Tile(14,12),null,a)&&
                client.Preview(client.Units[0],client.Tile(14,12),null,b)&&a.Count==b.Count&&a.Count>0,
                "remote route preview");
            for(int i=0;i<a.Count;i++)Check(a[i].id==b[i].id,"remote route matches host");
        }

        static void FireDuration(Kind kind)
        {
            int pulses=kind switch
            {
                Kind.Drone=>3,
                Kind.Mortar=>4,
                Kind.Raider=>5,
                Kind.AA or Kind.Repair=>6,
                Kind.Boat=>7,
                Kind.Tank=>8,
                Kind.Artillery or Kind.Heli=>9,
                Kind.Hybrid=>10,
                Kind.Rocket or Kind.Destroyer=>11,
                Kind.Heavy or Kind.Fighter=>12,
                Kind.Frigate=>13,
                Kind.Escort=>14,
                _=>0
            };
            var profile=Rules.BlastFor(kind);
            Check(profile.FireSeconds==(pulses>0?pulses+.5f:0),"fire duration "+kind);
            int[] hits=new int[3];
            const int start=17;
            var fires=new WreckFires<int,int>((team,cell,source)=>
            {
                Check(cell==42&&source.Power==profile.Power,"wreck identity "+kind);
                hits[team]++;
            });
            for(int team=1;team<=2;team++)fires.Ignite(team,42,kind,Rules.Sea(kind),start);
            for(int elapsed=0;elapsed<=(pulses+2)*Battle.Hz;elapsed++)
            {
                fires.Tick(start+elapsed);
                int expected=Math.Min(pulses,elapsed/Battle.Hz);
                Check(hits[1]==expected&&hits[2]==expected,"fire pulses "+kind);
            }
        }

        public static string Run()
        {
            foreach(Kind kind in Enum.GetValues(typeof(Kind)))
            {
                FireDuration(kind);
                var blast=Rules.BlastFor(kind);
                if(kind is Kind.Infantry or Kind.Medic or Kind.HQ or Kind.Boss or Kind.Count)
                {
                    Check(blast.Power==0&&blast.Radius==0,"non-explosive "+kind);
                    continue;
                }
                Check(blast.Power>0&&blast.Radius>=1&&blast.Radius<=3,"blast coverage "+kind);
                for(int d=0;d<=blast.Radius;d++)
                {
                    int damage=blast.Damage(Kind.Infantry,d);
                    int fire=blast.FireDamage(Kind.Infantry,d);
                    Check(fire>0&&fire==blast.FireDamage(Kind.Frigate,d)&&
                        (d==0||fire<blast.FireDamage(Kind.Infantry,d-1)),"wreck fire falloff "+kind);
                    Check(blast.FireDamage(Kind.Fighter,d)==0&&blast.FireDamage(Kind.HQ,d)==0&&
                        blast.FireDamage(Kind.Boss,d)==0,"protected from fire "+kind);
                    Check(damage>0&&damage==blast.Damage(Kind.Frigate,d)&&
                        (d==0?damage==blast.Power:damage<blast.Damage(Kind.Infantry,d-1)),"falloff "+kind);
                    Check(blast.Damage(Kind.Heli,d)==0&&blast.Damage(Kind.HQ,d)==0&&
                          blast.Damage(Kind.Boss,d)==0,"protected targets "+kind);
                }
                Check(blast.Damage(Kind.Tank,blast.Radius+1)==0&&blast.FireDamage(Kind.Tank,blast.Radius+1)==0,
                    "blast and fire boundary "+kind);
            }
            FirePreview();
            CrashDamage();
            TrainingLevels();
            MapAndOwnership();
            Ambush();
            LastFlag();
            var m=StrategyMatch.CreateTraining();
            int[] built=new int[5];
            // Guards returning to their posts prolong the final sieges.
            for(int i=0;i<1500*Battle.Hz&&!m.Finished;i++)
            {
                m.Tick();
                if(i!=30*Battle.Hz)continue;
                foreach(var b in m.Bases)built[b.team]+=b.built;
                for(int side=2;side<=4;side++)
                    Check(m.IsBot(side)&&built[side]>0&&m.Owned(side)>1,"Bot production and capture");
            }
            Check(!m.IsBot(1)&&m.Eliminated(1)&&m.SurvivalTicks(1)<m.Ticks&&m.Finished&&
                !m.Won&&m.Winner>1&&m.Owned(m.Winner)==m.Bases.Count,"Training conquest");
            return $"PASS Survival · one port and 100 G per player and bot, all other bases neutral, zero starting units · 44x28 · 2–4 players · orders, fog, ambush, departure, 3 bots · P{m.Winner} took all {m.Bases.Count} bases at {m.Time:0.0}s";
        }
    }
}
