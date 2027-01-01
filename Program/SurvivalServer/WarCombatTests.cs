using System.Text.Json;

namespace Coast;

internal static class WarCombatTests
{
    const long Epoch=1900000000000;

    static void Check(bool result,string title)
    {
        if(!result)throw new InvalidOperationException("War combat: "+title);
    }

    static T Reload<T>(T source)=>JsonSerializer.Deserialize<T>(
        JsonSerializer.SerializeToUtf8Bytes(source,WarGateway.Format),WarGateway.Format);

    static WarRun Squad(int mission,params int[] kinds)
    {
        var r=new WarRun{Mission=mission};
        foreach(int k in kinds)r.Squad.Add(new WarUnit{Id=r.Squad.Count+1,Kind=k});
        WarCombat.Recommend(r);
        return r;
    }

    static void Finish(WarCombat b)
    {
        while(!b.Done&&b.Ticks<=(b.Limit+5)*WarCombat.Hz)b.Step();
        Check(b.Done&&b.Actors.TrueForAll(a=>float.IsFinite(a.X)&&float.IsFinite(a.Y)&&
            a.Hp>=0&&a.Hp<=a.MaxHp),"finite and bounded simulation");
    }

    static void Deployments()
    {
        Check(WarCombat.Validate(Squad(1,1,2,8,9))!=null,"specialists cannot occupy");
        Check(WarCombat.Validate(Squad(5,0,1))!=null,"no landing craft");
        var air=Squad(7,7,0,1,11);
        Check(air.Squad.Count(a=>a.Slot>=0)==3,"automatic cargo assignment");
        air.Squad.Last().Slot=12;
        Check(WarCombat.Validate(air)!=null,"overloaded plane");
        var convoy=Squad(0,0,0,0,0,1,2);
        Check(convoy.Squad.Count(u=>u.Slot>=0)==4,"deployment limit");
        var ambush=WarCombat.Start(Squad(14,0,0,0,0));
        var frozen=ambush.Actors[0];
        frozen.Order=1;
        Finish(ambush);
        Check(frozen.X==frozen.HomeX&&frozen.Y==frozen.HomeY,"hold position");
        var withdrawn=WarCombat.Start(convoy);
        withdrawn.Retreat=true;
        Finish(withdrawn);
        Check(!withdrawn.Win&&withdrawn.Ticks==5*WarCombat.Hz,"withdrawal delay");
        var capture=WarCombat.Start(Squad(1,0));
        foreach(var a in capture.Actors)if(a.Enemy)a.Active=false;
        var foot=capture.Actors[0];
        foot.X=capture.GoalX;foot.Y=capture.GoalY;foot.Order=1;
        for(int i=0;i<59;i++)capture.Step();
        Check(!capture.Done&&capture.CaptureTicks==59,"capture duration");
        foot.X-=1;capture.Step();
        Check(capture.CaptureTicks==0,"capture interruption");
        foot.X+=1;Finish(capture);
        Check(capture.Win&&capture.Ticks==120,"uninterrupted capture");
    }

    static void Battles()
    {
        foreach(var r in new[]{
            Squad(0,0,0,0,0),Squad(1,0,0,0,0),Squad(2,0,0,0,0,0,0,1,2),
            Squad(3,0,0,0,0,1,2),Squad(4,3),Squad(5,4,0,0,1,2,3),
            Squad(6,0,0,1,2,3,5),Squad(7,7,0,1,5,6),Squad(8,0,0,1,2,1,2),
            Squad(10,0,0),Squad(12,0,0,11,11,2,2),Squad(14,0,0,0,0)})
        {
            Check(WarCombat.Validate(r)==null,"valid formation "+r.Mission);
            var b=WarCombat.Start(r);
            for(int tick=0;tick<117;tick++)b.Step();
            var restored=Reload(b);
            Finish(b);Finish(restored);
            Check(b.Win,"reference roster objective "+r.Mission+" "+b.Reason);
            Check(JsonSerializer.Serialize(b,WarGateway.Format)==JsonSerializer.Serialize(restored,WarGateway.Format),
                "save and resume at fixed tick "+r.Mission);
            foreach(var u in r.Squad.Where(a=>a.Slot<0))
                Check(b.Health(u.Id)==100&&!b.Actors.Exists(a=>a.UnitId==u.Id),"reserve protection");
        }
        var raid=Squad(13,0,0,1,2,1,2);
        var buildings=new List<WarBuilding>{
            new(){Kind=0,Level=2,X=11,Y=6},new(){Kind=9,Level=1,X=8,Y=9},
            new(){Kind=13,Level=1,X=15,Y=10,Priority=0},
            new(){Kind=14,Level=1,X=15,Y=4,Priority=1},new(){Kind=15,Level=1,X=9,Y=4,Priority=2}};
        var attack=WarCombat.Start(raid,buildings);
        Check(attack.Power==10&&attack.PowerDraw==8&&attack.GoalY==9,"snapshot of defense");
        var generator=attack.Actors.Single(a=>a.Building==9);
        attack.Shots.Add(new WarProjectile{Source=1,Target=generator.Id,Damage=500,EndTick=1});
        attack.Step();
        Check(attack.Power==5&&attack.PowerDraw==5&&!attack.Actors.Single(a=>a.Building==15).Powered,
            "power shed order");
        var duel=WarCombat.Start(Squad(1,0,0,1,2),null,Squad(1,0,0,0).Squad);
        Check(duel.Duel&&duel.Actors.Count(a=>a.Enemy)==3,"player defenders replace NPCs");
        Finish(duel);
        Check(duel.Actors.Where(a=>a.Enemy).All(a=>(a.Hp==0)==(duel.GuardHealth(a.UnitId)==0)),
            "defenders have separate loss accounting");
    }

    static void LandingLosses()
    {
        foreach(bool unload in new[]{false,true})
        {
            var b=WarCombat.Start(Squad(5,4,0,0,1,2,3));
            var ship=b.Actors.Single(a=>a.UnitId==1);
            var passenger=b.Actors.Single(a=>a.UnitId==2);
            Check(!passenger.Active&&passenger.Carrier==ship.Id,"boarded transport");
            if(unload)
            {
                while(passenger.Carrier>0&&b.Ticks<600)b.Step();
                Check(passenger.Active&&passenger.Carrier==0,"passenger disembarks");
            }
            var attacker=b.Actors.First(a=>a.Enemy);
            b.Shots.Add(new WarProjectile{Source=attacker.Id,Target=ship.Id,Damage=2000,EndTick=b.Ticks+1});
            b.Step();
            Check(b.Health(1)==0&&(b.Health(2)>0)==unload,"transport casualty boundary");
            if(!unload)Check(b.Done&&!b.Win,"no surviving capture squad");
        }
    }

    static void NationalObjectives()
    {
        WarRun Field(int mission,params int[] kinds)
        {
            var r=Squad(mission,kinds);
            Check(WarCombat.ObjectiveType(r)==mission,"ordinary contract identity");
            r.Site=6;
            WarCombat.Recommend(r);
            return r;
        }
        Check(WarCombat.Validate(Field(6,0,1,2,7))!=null,"air support needs combat aircraft");
        var strike=Field(6,5,6);
        Check(WarCombat.Validate(strike)==null,"air support without occupation troops");
        var b=WarCombat.Start(strike);
        Check(b.Mission==15&&b.Actors.Count(a=>a.Enemy&&a.Objective&&a.Building>=13)==2,
            "anti-air and mortar objectives");
        Finish(b);
        Check(b.Win&&b.Damage==100&&b.Capture==0&&b.Actors.Any(a=>a.Objective&&a.Shots>0),
            "destroy both armed targets");

        var intercept=Field(7,0,1,2);
        Check(WarCombat.Validate(intercept)==null,"interception needs no air transport");
        var battle=WarCombat.Start(intercept);
        var truck=battle.Actors.Single(a=>a.Objective);
        Check(battle.Mission==16&&truck.Enemy&&truck.Building<0,"enemy supply convoy");
        for(int i=0;i<20;i++)battle.Step();
        Check(truck.Y<truck.HomeY,"truck advances without player escort");
        battle=Reload(battle);
        Finish(battle);
        Check(battle.Win&&battle.Damage==100&&battle.Actors.Single(a=>a.Objective).Hp==0,
            "interception before exit");

        var idle=Field(7,0,0);
        foreach(var unit in idle.Squad)unit.Order=1;
        var escaped=WarCombat.Start(idle);
        Finish(escaped);
        Check(!escaped.Win&&escaped.Ticks<escaped.Limit*WarCombat.Hz&&escaped.Actors.Single(a=>a.Objective).Alive,
            "supply delivery ends interception");

        // Verify the site survives the command path and the server awards a
        // support mission without changing ownership or requiring infantry.
        foreach(int mission in new[]{6,7})
        {
            var world=WarFront.Create(Epoch);
            world.NextOrders=world.End;
            Issue(world,"pilot","join");
            world.Advance(Epoch+4*WarFront.DayMs);
            world.Sites[6].Nation=1;
            var company=world.Player(0);
            company.Stage=2;
            if(mission==6)company.Buildings.Add(new WarBuilding{Id=company.Next(),Kind=4,Level=1,X=3,Y=5});
            foreach(int k in mission==6?new[]{5,6}:new[]{0,1,2})
                company.Units.Add(new WarUnit{Id=company.Next(),Kind=k});
            Issue(world,"pilot","march",mission,6,-1,company.Units.Select(a=>a.Id).ToArray());
            world.Advance(company.Run.End);
            Fight(world,"pilot",company.Run);
            Check(company.Run.Battle.Mission==mission+9,"national battle identity");
            world.Advance(world.Now+400000);
            Check(company.Run.Won&&world.Sites[6].Nation==1&&company.Gold==1200+(mission==6?1580:980),
                "national support reward");
        }
    }

    static void Issue(WarFront f,string owner,string op,int a=0,int b=0,int c=0,int[] ids=null)
    {
        var error=f.Order(owner,new WarCommand{Op=op,A=a,B=b,C=c,Text=owner,Ids=ids});
        Check(error==null,op+" "+error);
    }

    static void Fight(WarFront f,string owner,WarRun r)
    {
        Check(r.Phase==1,"waiting for formation");
        Issue(f,owner,"fight",ids:r.Squad.SelectMany(a=>new[]{a.Slot,a.Order}).ToArray());
    }

    static void FirstSorties(int days)
    {
        var f=WarFront.Create(Epoch,days);
        Issue(f,"lead","join");
        Issue(f,"lead","build",1,5,5);
        f.Advance(Epoch+15000);
        Issue(f,"lead","train",0,6);
        f.Advance(Epoch+45000);
        var c=f.Player(0);
        Check(c.Units.Count==6&&c.Gold==520,"tutorial ledger");
        for(int mission=0;mission<2;mission++)
        {
            Issue(f,"lead","march",mission,-1,-1,c.Units.Take(4).Select(u=>u.Id).ToArray());
            var r=c.Run;
            Check(r.Duration==(mission==0?15000:18000),"tutorial travel time");
            f.Advance(r.Start+r.Duration/2);
            Check(r.Phase==0&&(r.X!=r.Path[0].X||r.Y!=r.Path[0].Y),"world movement");
            f.Advance(r.End);
            Fight(f,"lead",r);
            f.Advance(f.Now+7000);
            Check(r.Phase==2&&r.Battle.Ticks==140,"20Hz tactical simulation");
            f=Reload(f);c=f.Player(0);
            f.Advance(f.Now+300000);
            Check(c.Run.Phase==4&&c.Run.Won&&c.Stage==mission+1,"offline return");
            Check(c.Gold==(mission==0?880:1300)&&c.Rep==mission+1,"one-off payment");
            int gold=c.Gold;
            f.Advance(f.Now+60000);
            Check(c.Gold==gold&&c.History.Count==mission+1,"no repeated settlement");
            Check(c.Units.Count+c.Run.Dead.Count==6,"loss conservation");
            Issue(f,"lead","report");
        }
        Issue(f,"lead","build",2,8,4);
        f.Advance(f.Now+(days==14?120000:240000));
        Issue(f,"lead","train",1,1);
        f.Advance(f.Now+(days==14?120000:240000));
        Check(c.Gold==460&&c.Units.Exists(u=>u.Kind==1),"factory and tank pacing");
    }

    static void Cooperative()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"a","join");Issue(f,"b","join");
        Issue(f,"a","guild");Issue(f,"b","guildjoin",f.Guild(0).Id);
        foreach(var c in f.Profiles.Select(x=>x.Company))
        {
            c.Stage=2;
            for(int i=0;i<4;i++)c.Units.Add(new WarUnit{Id=c.Next(),Kind=0});
        }
        f.Advance(f.Now+1000);
        Issue(f,"a","invite",1);Issue(f,"b","accept");
        foreach(var p in f.Profiles)
            Issue(f,p.Owner,"march",1,0,-1,p.Company.Units.Select(u=>u.Id).ToArray());
        f.Advance(f.Profiles.Max(p=>p.Company.Run.End));
        Fight(f,"a",f.Player(0).Run);
        Fight(f,"b",f.Player(1).Run);
        Check(f.Player(0).Run.Battle?.Deployed==8,"joint deployment");
        SharedRelief(Reload(f),false);
        f.Advance(f.Now+2000);f=Reload(f);
        f.Advance(f.Now+400000);
        Check(f.Player(0).Run.Won&&f.Player(1).Run.Won&&f.Sites[0].Nation==0,"cooperative occupation");
        Check(f.Seats[0].Points==1&&f.Seats[1].Points==1&&f.Guild(0).Points==1,"cooperative scoring");
    }

    static void Raid()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"east","join");Issue(f,"west","join",1);
        var attacker=f.Player(0);var defender=f.Player(32);
        attacker.Stage=defender.Stage=2;
        attacker.Buildings[0].Level=defender.Buildings[0].Level=2;
        foreach(int unit in new[]{0,0,1,1,2,2})
            attacker.Units.Add(new WarUnit{Id=attacker.Next(),Kind=unit});
        var guard=new WarUnit{Id=defender.Next(),Kind=0,Guard=true};
        var reserve=new WarUnit{Id=defender.Next(),Kind=1};
        defender.Units.Add(guard);defender.Units.Add(reserve);
        // Let the NPCs recruit, but isolate the siege from unrelated field clashes.
        f.NextOrders=f.NextEconomy=Epoch+4*WarFront.DayMs;
        f.Advance(f.NextOrders);
        f.NextOrders=f.End;
        Check(f.Raid(0,32)!=null,"raid requires explicit consent");
        Issue(f,"east","pvp",1);Issue(f,"west","pvp",1);
        Issue(f,"east","march",13,-1,32,attacker.Units.Select(u=>u.Id).ToArray());
        attacker.Run.ClearUntil=f.End;
        Issue(f,"west","move",defender.Buildings[0].Id,4,4);
        f.Advance(attacker.Run.End);
        Fight(f,"east",attacker.Run);
        SharedRelief(Reload(f),true);
        var battle=attacker.Run.Battle;
        Check(battle.GoalX==12&&battle.GoalY==10,"frozen defensive layout");
        var live=defender.Defense.Replay().Battle;
        defender.Defense.Watch(live,80);
        f.Advance(f.Now+4000);
        Check(live.Ticks==battle.Ticks&&live.Actors.Select(a=>a.Hp).SequenceEqual(battle.Actors.Select(a=>a.Hp)),
            "live defense follows frozen battlefield");
        f.Advance(f.Now+attacker.Run.Duration+400000);
        var record=Reload(defender.Defense);
        var replay=record.Replay().Battle;
        record.Watch(replay,5000);
        Check(replay.Ticks==battle.Ticks&&replay.Win==battle.Win&&replay.Done&&record.Defender,
            "replay preserves settlement tick and outcome");
        Check(attacker.Run.Phase==4&&attacker.Run.Won&&attacker.Gold==2200,"raid payment");
        Check(defender.Gold==1200&&defender.Units.Contains(reserve)&&reserve.XP==0,
            "no looting or deployment of reserves");
        Check(defender.Units.Contains(guard)==(battle.GuardHealth(guard.Id)>0),
            "guard casualty applied once");
        Check(f.Seats[32].Shield>f.Now&&f.Raid(0,32)!=null,"post-raid protection");
    }

    static void Relief()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"lead","join");
        Issue(f,"lead","build",1,5,5);
        f.Advance(Epoch+15000);
        var c=f.Player(0);
        c.Gold=20;c.Trained=6;
        Issue(f,"lead","march",11,-1,-1);
        Check(c.Run.Duration==45000,"supply delivery travel time");
        f.Advance(c.Run.End+c.Run.Duration);
        Check(c.Run.Phase==4&&c.Gold==20&&c.Tickets==140,"non-cash recovery");
        Issue(f,"lead","report");
        Issue(f,"lead","train",0,2);
        Check(c.Tickets==0&&c.Gold==0,"mixed recovery payment");
        Issue(f,"lead","cancel",c.Jobs[0].Id);
        Check(c.Tickets==80&&c.Gold==0,"recovery refund cannot mint gold");
        Issue(f,"lead","train",0,1);
        f.Advance(f.Now+60000);
        Check(c.Units.Count==2,"recovery recruitment");
        Issue(f,"lead","march",10,-1,-1,c.Units.Select(u=>u.Id).ToArray());
        f.Advance(c.Run.End);
        Fight(f,"lead",c.Run);
        f.Advance(f.Now+300000);
        Check(c.Run.Won&&c.Gold==180,"return to paid contracts");
    }

    static void WallLines()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"builder","join");
        var c=f.Player(0);
        Issue(f,"builder","walls",2,3,5,new[]{3});
        Issue(f,"builder","walls",7,6,7,new[]{4});
        var walls=c.Buildings.Where(b=>b.Kind==11).ToArray();
        var expected=new[]{(2,3),(3,3),(4,3),(5,3),(7,6),(7,5),(7,4)};
        Check(walls.Length==7&&walls.All(b=>b.Level==1)&&walls.Select(b=>(b.X,b.Y)).ToHashSet().SetEquals(expected)
            &&walls.Select(b=>b.Id).Distinct().Count()==7&&c.Jobs.Count==0&&c.Gold==1200-7*WarData.Cost[11],
            "horizontal and reverse vertical walls include both endpoints");

        void Reject(int x,int y,int x2,int y2,string why)
        {
            int gold=c.Gold;
            string before=JsonSerializer.Serialize(c.Buildings,WarGateway.Format);
            var error=f.Order("builder",new WarCommand{Op="walls",A=x,B=y,C=x2,Ids=new[]{y2}});
            Check(error!=null&&c.Gold==gold&&c.Jobs.Count==0&&
                JsonSerializer.Serialize(c.Buildings,WarGateway.Format)==before,"wall line rollback: "+why);
        }
        Reject(9,8,12,8,"two valid tiles then headquarters collision");
        Reject(1,11,3,13,"diagonal");
        c.Gold=3*WarData.Cost[11]-1;
        Reject(2,11,4,11,"cannot pay for last tile");
    }

    static (float X,float Y)[] Anchors(WarFront f)=>f.Seats.Select(s=>(s.X,s.Y))
        .Concat(f.Sites.Select(s=>(s.X,s.Y))).ToArray();

    static (double Min,double Mean) Spacing(WarFront f)
    {
        var points=Anchors(f);
        var nearest=Enumerable.Repeat(double.PositiveInfinity,points.Length).ToArray();
        for(int i=0;i<points.Length;i++)
        for(int j=0;j<i;j++)
        {
            float dx=points[i].X-points[j].X,dy=points[i].Y-points[j].Y;
            double distance=Math.Sqrt(dx*dx+dy*dy);
            nearest[i]=Math.Min(nearest[i],distance);
            nearest[j]=Math.Min(nearest[j],distance);
        }
        return (nearest.Min(),nearest.Average());
    }

    static void StrategicMap()
    {
        var f=WarFront.Create(Epoch);
        var points=Anchors(f);
        Check(WarFront.MapSize==1000&&WarFront.MapScale==10&&f.Seats.Count==96&&f.Sites.Count==22&&
            f.Sites[21].X==500&&f.Sites[21].Y==500,"expanded front and central capital");
        Check(!f.TryUpgradeMap()&&points.SequenceEqual(Anchors(WarFront.Create(Epoch))),
            "deterministic map for new fronts");
        Check(points.Max(p=>p.X)-points.Min(p=>p.X)>800&&points.Max(p=>p.Y)-points.Min(p=>p.Y)>800,
            "bases and objectives span both axes");
        Check(points.All(p=>p.X>=0&&p.X<=1000&&p.Y>=0&&p.Y<=1000)&&Spacing(f).Min>=40,
            "all bases and objectives are inside the map and separated");
        var all=points.ToList();
        for(int n=0;n<3;n++)
        for(int m=2;m<=8;m++)
        {
            var dest=WarFront.ContractPoint(n,m);
            Check(all.All(p=>Math.Pow(p.X-dest.X,2)+Math.Pow(p.Y-dest.Y,2)>=40*40),
                "separate contract destinations");
            all.Add(dest);
        }
        for(int nation=0;nation<3;nation++)
        {
            Check(f.Seats.Count(s=>s.Nation==nation&&s.AI)==32,"AI bases per nation");
            Issue(f,"scout"+nation,"join",nation);
            var c=f.Player(nation*32);
            var home=f.Seats[c.Seat];
            var site=f.Sites[nation*7];
            foreach(bool safe in new[]{false,true})
            {
                var path=WarRules.Route(f,c,1,site.Id,-1,safe);
                Check(path.Count>=2&&path[0].X==home.X&&path[0].Y==home.Y&&
                    path[^1].X==site.X&&path[^1].Y==site.Y,"national route endpoints");
                var leg=Squad(2,0);
                leg.Path.Add(new WarPoint(200,200));leg.Path.Add(new WarPoint(400,200));
                leg.Safe=safe;
                Check(WarRules.Travel(f,c,leg)==(safe?128:102),"infantry travel at expanded scale");
            }
        }
    }

    static void PlayerNavigation()
    {
        var f=WarFront.Create(Epoch);
        var roads=new WarRules.NpcRoads(f);
        var edges=new HashSet<(float,float,float,float)>();
        foreach(var (line,_) in roads.Links)
        for(int i=1;i<line.Length;i++)
        {
            var a=line[i-1];var b=line[i];
            edges.Add((a.X,a.Y,b.X,b.Y));
            edges.Add((b.X,b.Y,a.X,a.Y));
        }
        static IEnumerable<(float,float,WarLeg)> Steps(List<WarPoint> path)=>path.Select(p=>(p.X,p.Y,p.Mode));
        void Land(WarCompany c,WarRun r,int[] via=null)
        {
            WarRules.Plan(f,c,r,via);
            var start=f.Seats[c.Seat];var goal=WarRules.Goal(f,c,r.Mission,r.Site,r.Target);
            Check(r.Path.Count>=2&&(r.Path[0].X,r.Path[0].Y)==(start.X,start.Y)&&
                (r.Path[^1].X,r.Path[^1].Y)==(goal.X,goal.Y),"land route endpoints");
            for(int i=1;i<r.Path.Count;i++)
            {
                var a=r.Path[i-1];var b=r.Path[i];
                Check((b.Mode is WarLeg.Road or WarLeg.Bridge)&&edges.Contains((a.X,a.Y,b.X,b.Y)),
                    $"unmapped road {a.X},{a.Y} to {b.X},{b.Y}");
            }
        }
        static void Sailing(List<WarPoint> path)
        {
            Check(path.Count>=2,"missing naval route");
            for(int i=1;i<path.Count;i++)
                Check(path[i].Mode==WarLeg.Fleet&&WarSea.Main.Clear(path[i-1],path[i]),
                    "ship remains in navigable water along the entire segment");
        }

        // This line would cut across the western highlands. A clear start and
        // end alone cannot certify that the simplified route stays at sea.
        var sea=WarSea.Main;
        var west=sea.Anchorage(0,260);var east=sea.Anchorage(WarFront.MapSize,260);
        var passage=sea.Sail(west,east);
        Check(!sea.Clear(west,east)&&passage.Length>2&&
            (passage[0].X,passage[0].Y)==(west.X,west.Y)&&(passage[^1].X,passage[^1].Y)==(east.X,east.Y),
            "shipping lane detours around land between anchorages");
        for(int i=1;i<passage.Length;i++)
            Check(sea.Clear(passage[i-1],passage[i]),"simplification keeps every leg at sea");

        f.Phase=3;
        for(int n=0;n<3;n++)
        {
            var c=new WarCompany{Seat=n*32+15,Stage=2};
            for(int i=0;i<21;i++)
            {
                var capture=Squad(1,0,1);
                capture.Site=i;capture.Safe=i%2==0;
                Land(c,capture);
            }
            var raid=Squad(13,0,1,2);
            raid.Target=(n+1)%3*32+20;
            int[] via={n*7+1,n*7+4};
            Land(c,raid,via);
            int last=0;
            foreach(int id in via)
            {
                var post=f.Sites[id];
                last=raid.Path.FindIndex(last+1,p=>p.X==post.X&&p.Y==post.Y);
                Check(last>0,"ground waypoints visited in order");
            }
            var convoy=Squad(4,3,12);
            WarRules.Plan(f,c,convoy);
            Sailing(convoy.Path);
            var airborne=Squad(6,5,6);
            airborne.Site=1;
            WarRules.Plan(f,c,airborne);
            Check(airborne.Path.Count==2&&airborne.Path[1].Mode==WarLeg.Air,"air wing flies directly");
            var airlift=Squad(7,7,0,1);
            WarRules.Plan(f,c,airlift);
            Check(airlift.Path.Count==2&&airlift.Path[1].Mode==WarLeg.Air,"airlift carries ground squad");
            foreach(int mission in new[]{5,6})
            {
                var r=mission==5?Squad(5,4,0,1):Squad(6,0,1,3,5);
                var before=r.Squad.Select(u=>(u.Id,u.Kind,u.Health)).ToArray();
                WarRules.Plan(f,c,r);
                int ship=r.Path.FindIndex(p=>p.Mode==WarLeg.Transport);
                Check(ship>1&&r.Path.Take(ship).Any(p=>p.Mode==WarLeg.Road)&&
                    r.Path.Skip(ship+1).Any(p=>p.Mode==WarLeg.Landing),"march, embark and disembark");
                for(int i=1;i<r.Path.Count;i++)
                    if(r.Path[i].Mode==WarLeg.Transport)
                        Check(WarSea.Main.Clear(r.Path[i-1],r.Path[i]),"transport clears the coastline");
                Check(r.Squad.Select(u=>(u.Id,u.Kind,u.Health)).SequenceEqual(before),"planning preserves roster");
                if(mission==6)Sailing(r.Fleet);
                var again=Reload(r);
                WarRules.Plan(f,c,again);
                Check(Steps(r.Path).SequenceEqual(Steps(again.Path))&&Steps(r.Fleet).SequenceEqual(Steps(again.Fleet)),
                    "route generation is repeatable after serialization");
            }
        }

        f.Phase=4;
        var capital=f.Sites[21];
        foreach(int id in new[]{5,6,12,13,19,20})
        {
            var s=f.Sites[id];
            edges.Add((s.X,s.Y,capital.X,capital.Y));
        }
        var endgame=Squad(12,0,1);
        endgame.Site=21;
        Land(new WarCompany{Seat=0,Stage=2},endgame);
        Check(endgame.Path[^1].Mode==WarLeg.Bridge,"capital reached over a final bridge");
    }

    static void MixedConvoyRecall()
    {
        var f=WarFront.Create(Epoch);
        f.NextOrders=f.End;
        f.Advance(Epoch+8*WarFront.DayMs);
        Issue(f,"convoy","join");
        var c=f.Player(0);
        c.Stage=2;c.Rep=40;
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=3,Level=1,X=3,Y=5});
        foreach(int kind in new[]{0,1,3,5})c.Units.Add(new WarUnit{Id=c.Next(),Kind=kind});
        var ids=c.Units.Select(u=>u.Id).ToArray();
        Issue(f,"convoy","march",6,-1,-1,ids);
        var r=c.Run;
        Check(r.Fleet.Count>1&&r.Path.Exists(p=>p.Mode==WarLeg.Transport),"live mixed expedition");
        var dock=r.Fleet[0];
        var home=r.Path[0];
        f.Advance(r.Start+(r.End-r.Start)/2);
        Check((r.FleetX,r.FleetY)!=(dock.X,dock.Y)&&(r.X,r.Y)!=(home.X,home.Y),"both columns move");
        float x=r.X,y=r.Y,fx=r.FleetX,fy=r.FleetY;
        f=Reload(f);f.TryUpgradeMap();
        c=f.Player(0);r=c.Run;
        Issue(f,"convoy","recall");
        f.Advance(f.Now+1);
        static bool Near(float a,float b)=>Math.Abs(a-b)<.1f;
        Check(r.Phase==3&&Near(r.X,x)&&Near(r.Y,y)&&Near(r.FleetX,fx)&&Near(r.FleetY,fy),
            "reloaded ground and fleet columns reverse at their own positions");
        f.Advance(r.End);
        Check(r.Phase==4&&Near(r.X,home.X)&&Near(r.Y,home.Y)&&Near(r.FleetX,dock.X)&&Near(r.FleetY,dock.Y)&&
            c.Units.Select(u=>u.Id).SequenceEqual(ids)&&r.Dead.Count==0,"ground and fleet return to their own origins");
    }

    static void NpcRoadNetwork()
    {
        var f=WarFront.Create(Epoch);
        var restored=Reload(f);
        for(int nation=0;nation<3;nation++)
        {
            var links=WarFront.MainlandRoads(f,nation).ToArray();
            Check(links.Length is >31 and <=37&&links.Distinct().Count()==links.Length&&
                  links.SequenceEqual(WarFront.MainlandRoads(restored,nation)),"sparse, repeatable mainland roads");
            foreach(var (a,b) in links)
            {
                var left=f.Seats[a];
                var right=f.Seats[b];
                Check(a<b&&left.Nation==nation&&right.Nation==nation,"mainland roads stay within each nation");
                Check(f.Seats.Where(s=>s.Nation==nation&&s.Id!=a&&s.Id!=b).All(s=>
                    (s.X-left.X)*(s.X-right.X)+(s.Y-left.Y)*(s.Y-right.Y)>0),"no road crosses another or cuts through a base");
            }
        }
        foreach(var home in f.Seats)
        {
            void Verify(int m,int site,int target,float x,float y)
            {
                var road=WarRules.ExpeditionRoute(f,home,m,site,target);
                Check(road.Count>=2&&road[0].X==home.X&&road[0].Y==home.Y&&road[^1].X==x&&road[^1].Y==y,
                    "NPC road endpoints");
                Check(!road.Any(p=>p.X==WarFront.MapCenter&&p.Y==WarFront.MapCenter),
                    "roads do not bypass the capital lock");
                if(m==7)Check(road.Count==2,"air route is direct");
                if(m==5||m==6)
                {
                    var coast=f.Seats[home.Nation*32+1];
                    var dock=road[m==5?^3:^2];
                    Check(dock.X==coast.X&&dock.Y==coast.Y,"naval expedition departs from coastal road");
                }
                if(target>=0)Check(road.Any(p=>f.Sites.Any(s=>p.X==s.X&&p.Y==s.Y)),"inter-country bridge crossing");
            }
            foreach(var target in f.Seats.Where(s=>s.Nation!=home.Nation))Verify(13,-1,target.Id,target.X,target.Y);
            foreach(var s in f.Sites.Take(21))Verify(1,s.Id,-1,s.X,s.Y);
            foreach(int m in new[]{2,3,5,6,7,8})
            {
                var p=WarFront.ContractPoint(home.Nation,m);
                Verify(m,-1,-1,p.X,p.Y);
            }
        }
    }

    const int BridgeTravel=45000;
    static WarFront Front()
    {
        var f=WarFront.Create(Epoch);
        f.NextOrders=f.End;
        f.Advance(Epoch+4*WarFront.DayMs);
        return f;
    }

    // Isolate a real two-way bridge. The two columns exchange ends in
    // one clock jump, so testing just their final positions misses them.
    static List<WarPoint> Bridge(WarFront f,bool reverse)
    {
        var a=f.Sites[reverse?2:0];var b=f.Sites[reverse?0:2];
        return new(){new(a.X,a.Y),new(b.X,b.Y,WarLeg.Bridge)};
    }

    static WarExpedition Patrol(WarFront f,int seat,bool reverse,int count,int kind,int travel=BridgeTravel)
    {
        var e=new WarExpedition{Seat=seat,Kind=kind,Count=count,Mission=3,Start=f.Now,End=f.Now+travel,
            Travel=travel,Path=Bridge(f,reverse)};
        f.Seats[seat].Arrival=e.End;f.Seats[seat].Mission=e.Mission;
        f.NextArrival=Math.Min(f.NextArrival,e.End);
        f.Expeditions.Add(e);
        return e;
    }

    static WarCompany March(WarFront f,string owner,int nation,bool pvp,params int[] kinds)
    {
        var c=Volunteers(f,owner,nation,kinds);
        c.Stage=2;c.Buildings.Single(b=>b.Kind==0).Level=2;
        f.Seats[c.Seat].Shield=0;
        if(pvp)Issue(f,owner,"pvp",1);
        Issue(f,owner,"march",3,-1,-1,c.Units.Select(u=>u.Id).ToArray());
        var r=c.Run;
        r.Path=Bridge(f,nation!=0);r.Duration=BridgeTravel;r.End=r.Start+BridgeTravel;
        WarRules.Position(r,f.Now);
        return c;
    }

    static WarCommand ColumnMarch(int slot,int mission,params int[] ids)=>
        new(){Op="march",Column=slot,A=mission,B=-1,C=-1,Ids=ids,Text="safe"};

    static void IndependentSites()
    {
        var f=Front();
        var c=Volunteers(f,"sites",0,0,0,0,0,0,0,0,0);
        c.Stage=2;
        var ids=c.Units.Select(x=>x.Id).ToArray();
        WarCommand Request(int slot,int site)=>new(){Op="march",Column=slot,A=1,B=site,C=-1,
            Ids=ids.Skip(2*slot).Take(2).ToArray()};
        var other=Volunteers(f,"outsider",0,0,0);
        other.Stage=2;
        var conflict=Request(1,0);conflict.A=7;
        var contested=Request(0,0);contested.Ids=other.Units.Select(u=>u.Id).ToArray();
        Check(f.Order("sites",Request(2,0))==null&&f.Order("sites",conflict)!=null&&
            f.Order("outsider",contested)!=null&&other.Run==null&&
            f.Order("sites",Request(1,1))==null&&f.Order("sites",ColumnMarch(0,0,ids[..2]))==null,
            "a reserved site rejects competing missions and other companies");
        f.Advance(f.Now+1000);
        void Recall(int slot)=>Check(f.Order("sites",new WarCommand{Op="recall",Column=slot})==null,
            "recall slot "+slot);
        Recall(0);
        Check(f.Sites[0].Attacker==c.Seat&&f.Sites[1].Attacker==c.Seat,
            "returning a local mission cannot release a national objective");
        Recall(1);
        Check(f.Sites[0].Attacker==c.Seat&&f.Sites[1].Attacker<0&&f.Seats[c.Seat].Site==0,
            "only the recalled column's objective is released");
        f.Advance(f.Now+1001);
        Check(c.Run.HomeOnReturn==ids.Length-4&&c.RunAt(1).HomeOnReturn==ids.Length-2,
            "each report counts only the soldiers already home");
        Recall(2);
        Check(f.Sites[0].Attacker<0&&f.Seats[c.Seat].Site<0,"last objective released");
    }

    // Use actual orders and routes, fixing only the travel time so that the
    // test can exercise the exact combat tick before and after each arrival.
    static WarRun SendAssault(WarFront f,int slot,int travel,int target,params int[] ids)
    {
        var cmd=ColumnMarch(slot,target<0?1:13,ids);
        cmd.B=target<0?0:-1;cmd.C=target;
        string error=f.Order("assault",cmd);
        Check(error==null,"assault march "+slot+" "+error);
        var r=f.Player(0).RunAt(slot);
        r.Duration=travel;r.End=r.Start+travel;
        return r;
    }

    static WarCommand OpenAssault(WarCompany company,int slot)=>new(){Op="fight",Column=slot,
        Ids=company.RunAt(slot).Squad.SelectMany(u=>new[]{u.Slot,u.Order}).ToArray()};

    static void JointSiteAssault()
    {
        var f=Front();
        var c=Volunteers(f,"assault",0,0,1,0,0,1,2,1,2);
        c.Stage=2;f.Sites[0].Nation=1;
        var ids=c.Units.Select(u=>u.Id).ToArray();
        var early=SendAssault(f,0,61000,-1,ids[..2]);
        var lead=SendAssault(f,1,60000,-1,ids[2..6]);
        var late=SendAssault(f,2,63000,-1,ids[6..]);
        int gold=c.Gold,version=f.Sites[0].Version;
        int reward=WarRules.Payout(f,c,1,0,false)+WarRules.Payout(f,c,1,0,true);
        f.Advance(early.End);
        Check(lead.Phase==1&&early.Phase==1&&early.WaitingAssault&&early.LeadColumn==1&&
            late.Phase==0&&f.Order("assault",OpenAssault(c,0))!=null,
            "first arrival commands formation, even when another column was sent first");
        Check(f.Order("assault",OpenAssault(c,1))==null&&early.JoinedAssault&&early.Phase==2&&
            c.SortieAt(1).Aid.Single() is {Tick:0,Column:0},
            "columns already at the site deploy at tick zero");
        var arena=lead.Battle;
        f.Advance(late.End-1);
        Check(late.Phase==0&&arena.Ticks==39&&arena.AidCount==1,"no early armor reinforcements");
        f.Advance(late.End);
        Check(lead.Battle==arena&&late.JoinedAssault&&late.Phase==2&&arena.Ticks==40&&
            arena.AidCount==2&&c.SortieAt(1).Aid.Last() is {Tick:40,Column:2}&&
            arena.Actors.Count(a=>a.Support==c.Seat+1&&a.SupportColumn==2)==2,
            "armor joins the running infantry attack without restarting combat");
        Check(f.Order("assault",new WarCommand{Op="recall",Column=2})!=null&&!arena.Retreat,
            "a joined follower cannot retreat the entire force");
        foreach(var world in new[]{Reload(f),f})
        {
            world.Advance(world.Now+300000);
            var owner=world.Player(c.Seat);
            var runs=Enumerable.Range(0,3).Select(owner.RunAt).ToArray();
            Check(runs.All(r=>r.Phase==4&&r.Won)&&owner.Gold==gold+reward&&reward>0&&
                runs[0].Pay+runs[0].Bonus+runs[2].Pay+runs[2].Bonus==0&&owner.Bonuses==1&&
                world.Seats[c.Seat].Points==1&&world.Sites[0].Nation==0&&
                world.Sites[0].Version==version+1&&world.Sites[0].Attacker<0,
                "one capture, one payment, one score and three returns after restart");
            var battle=runs[1].Battle;
            Check(owner.Units.Select(u=>u.Id).Concat(runs.SelectMany(r=>r.Dead).Select(u=>u.Id))
                .OrderBy(id=>id).SequenceEqual(ids)&&owner.Units.All(u=>u.XP==1&&!WarRules.Away(owner,u.Id)),
                "no lost or double-counted assault soldiers");
            foreach(int slot in new[]{0,2})
            for(int i=0;i<2;i++)
            {
                int id=ids[(slot==0?0:6)+i],hp=battle.SupportHealth(c.Seat,i,slot);
                Check(hp==0?runs[slot].Dead.Any(u=>u.Id==id):runs[slot].Squad.Single(u=>u.Id==id).Health==hp,
                    "each assault wave settles against its own column");
            }
        }
    }

    static void JointBaseAssault()
    {
        var f=Front();
        var c=Volunteers(f,"assault",0,0,1,0,2,0,0,1,2);
        var home=Volunteers(f,"home",1,0,1);
        c.Stage=home.Stage=2;
        c.Buildings[0].Level=home.Buildings[0].Level=2;
        f.Seats[c.Seat].Shield=f.Seats[home.Seat].Shield=0;
        home.Units[0].Guard=true;
        int guard=home.Units[0].Id,initial=c.Gold;
        f.Advance(f.Now+1);
        Issue(f,"assault","pvp",1);Issue(f,"home","pvp",1);
        var ids=c.Units.Select(u=>u.Id).ToArray();
        var wave=SendAssault(f,0,61000,home.Seat,ids[..2]);
        var lead=SendAssault(f,2,60000,home.Seat,ids[4..]);
        var cancel=Reload(f);
        Issue(cancel,"assault","recall");
        Check(cancel.Seats[c.Seat].Target==home.Seat&&cancel.Seats[home.Seat].Defending==c.Seat,
            "one recalled approach does not end a shared siege");
        f.Advance(lead.End);
        Check(f.Order("assault",OpenAssault(c,2))==null,"open shared siege");
        f.Advance(wave.End);
        Check(wave.JoinedAssault&&home.Defense.Aid.Single().Column==0,"first wave visible to defender");
        var next=SendAssault(f,1,1000,home.Seat,ids[2..4]);
        f.Advance(next.End);
        Check(next.JoinedAssault&&lead.Battle.Ticks==40&&home.Defense.Aid.Count==2&&
            home.Defense.Aid[1] is {Column:1,Tick:40},"new dispatch joins a siege already under way");
        foreach(var world in new[]{Reload(f),f})
        {
            world.Advance(world.Now+300000);
            var defender=world.Player(home.Seat);var attacker=world.Player(c.Seat);
            var record=defender.Defense;
            var replay=record.Replay().Battle;
            record.Watch(replay,record.Ticks);
            Check(record.Defender&&replay.Done&&replay.Win&&replay.AidCount==2&&
                CombatState(replay)==CombatState(attacker.RunAt(2).Battle),
                "defender replay includes both arriving detachments and every shot");
            Check(attacker.Gold==initial+1000&&world.Seats[c.Seat].Target<0&&
                world.Seats[home.Seat].Defending<0&&world.Seats[home.Seat].Shield>world.Now&&
                defender.History.Count==1&&defender.Units.Any(u=>u.Id==guard)==(replay.GuardHealth(guard)>0)&&
                defender.Units.All(u=>u.XP==(u.Id==guard?1:0)),
                "single raid reward, guard damage, defense log and protection");
        }
    }

    static void AssaultArrivalOrder()
    {
        var f=Front();var c=Volunteers(f,"assault",0,0,0,1,1,1,2);
        c.Stage=2;f.Sites[0].Nation=1;
        var ids=c.Units.Select(u=>u.Id).ToArray();
        var infantry=SendAssault(f,2,60000,-1,ids[..2]);
        var armor=SendAssault(f,1,60000,-1,ids[2..4]);
        var tie=Reload(f);
        SendAssault(tie,0,60000,-1,ids[4..]);
        tie.Advance(infantry.End);
        var company=tie.Player(0);
        Check(company.RunAt(2).LeadColumn==2&&!company.RunAt(2).WaitingAssault&&
            company.RunAt(0).WaitingAssault&&company.RunAt(1).WaitingAssault,
            "simultaneous arrivals use dispatch order, even after reload");
        var transfer=Reload(tie);
        Check(transfer.Order("assault",new WarCommand{Op="recall",Column=2})==null&&
            transfer.Player(0).RunAt(0).LeadColumn==1&&!transfer.Player(0).RunAt(1).WaitingAssault&&
            transfer.Sites[0].Attacker==0,"waiting column takes command on leader recall");
        Check(tie.Order("assault",OpenAssault(company,2))==null&&
            company.SortieAt(2).Aid.Select(a=>a.Column).SequenceEqual(new[]{1,0}),
            "simultaneous support columns deploy in dispatch order");

        // When a faster armored vanguard arrives before the foot soldiers it
        // can open fire, but cannot capture the point on its own.
        armor.Duration-=2500;armor.End-=2500;
        f.Advance(armor.End);
        Check(f.Order("assault",OpenAssault(c,1))==null,"armored vanguard starts battle");
        f.Advance(infantry.End-1);
        Check(!armor.Battle.Done&&armor.Battle.Capture==0&&!infantry.JoinedAssault,
            "no capture before the infantry reaches the point");
        f.Advance(infantry.End);
        var cmd=ColumnMarch(0,1,ids[4..]);cmd.B=0;
        Check(infantry.JoinedAssault&&f.Order("assault",cmd)==null&&c.Run.Duration is >=4000 and <=12000,
            "joined infantry permits a fresh armored wave at actual rapid-march speed");
        f.Advance(c.Run.End);
        Check(c.Run.JoinedAssault&&armor.Battle.AidCount==2,"late dispatch reaches the ongoing fight");
        f.Advance(f.Now+300000);
        var record=c.SortieAt(1);var replay=record.Replay().Battle;
        record.Watch(replay,record.Ticks);
        Check(replay.Done&&CombatState(replay)==CombatState(armor.Battle),
            "replay waits for the same infantry and records the same damage");
    }

    static WarCommand CallAssault(WarCompany c,int slot)=>new(){Op="npcAssault",Column=slot,
        Text=WarRules.NpcAssaultKey(c,slot)};

    static void NpcAssaultMarch()
    {
        var f=Front();
        var c=Volunteers(f,"assault",0,0,0,1,2,0,0,1,2);
        c.Stage=2;f.Sites[0].Nation=1;
        int gold=c.Gold,version=f.Sites[0].Version;
        var ids=c.Units.Select(u=>u.Id).ToArray();
        var lead=SendAssault(f,0,90000,-1,ids[..4]);
        var wing=SendAssault(f,1,92000,-1,ids[4..]);
        var call=CallAssault(c,0);
        f.Seats[1].Strength=1;
        f.Seats[2].Strength=4;f.Seats[2].Treasury=19;
        f.Seats[32].Strength=6;
        Check(f.Order("assault",call)!=null&&Responders(f).Length==0,
            "foreign, underfunded and last-guard companies cannot answer the call");
        foreach(int id in new[]{3,8})
        {
            var npc=f.Seats[id];
            npc.Strength=4;npc.Treasury=100;npc.Orders=2;
        }
        var stale=CallAssault(c,0);stale.Text+="!";
        Check(WarRules.NpcAssaultError(f,c,0)==null&&f.Order("assault",stale)!=null&&
            Responders(f).Length==0,"reject stale orders without consuming the assault request");
        var error=f.Order("assault",call);
        Check(error==null&&f.Order("assault",call)!=null&&f.Order("assault",CallAssault(c,1))!=null,
            "one NPC request for all columns attacking a site "+error);
        var groups=Responders(f);
        Check(groups.Select(e=>e.Seat).Order().SequenceEqual(new[]{3,8})&&c.Gold==gold,
            "only eligible allied companies dispatched");
        var site=f.Sites[0];
        foreach(var e in groups)
        {
            var npc=f.Seats[e.Seat];
            Check(e.JointAttack&&WarRules.OurNpcAssault(c,0,e)&&e.ReliefFor==c.Seat&&!e.ReliefDefender&&
                e.Site==0&&e.Target<0&&e.Phase==0&&e.Battle==null&&e.End>f.Now&&e.End<=lead.End&&
                e.Count==2&&npc.Strength==2&&npc.Treasury==80&&npc.Arrival==e.End&&
                e.Path.Count>2&&e.Path[0].X==npc.X&&e.Path[0].Y==npc.Y&&
                e.Path[^1].X==site.X&&e.Path[^1].Y==site.Y,
                "each ally pays for its own march from its home on a route to the actual site");
        }
        long arrival=lead.End;
        f.Advance(f.Now+(groups.Min(e=>e.End)-f.Now)/2);
        Check(groups.All(e=>e.Phase==0&&e.Progress(f.Now) is >0 and <1),"NPC columns travel before joining");
        var stopped=Reload(f);
        Issue(stopped,"assault","recall");
        Check(stopped.Order("assault",new WarCommand{Op="recall",Column=1})==null,
            "last assault column can turn back");
        stopped.Advance(stopped.Now+300000);
        Check(stopped.Sites[0].Attacker<0&&stopped.Sites[0].Nation==1&&Responders(stopped).Length==0&&
            groups.All(e=>stopped.Seats[e.Seat].Strength==4&&stopped.Seats[e.Seat].Arrival==0),
            "cancelling all attackers recalls the AI without an independent battle or losses");

        f.Advance(arrival);
        Check(lead.Phase==1&&lead.Battle==null&&groups.All(e=>e.Phase==1&&e.AssaultWaiting)&&
            site.Attacker==c.Seat&&site.Version==version,"allies stage at the objective without starting a second battle");
        var transfer=Reload(f);
        Issue(transfer,"assault","recall");
        transfer.Advance(wing.End);
        var next=transfer.Player(0);
        Check(transfer.Order("assault",OpenAssault(next,1))==null&&
            next.SortieAt(1).Aid.Count(w=>w.Npc&&w.Tick==0)==2,
            "waiting allies follow a replacement commander after reload and lead recall");

        long both=wing.End;
        f.Advance(both);
        Fight(f,"assault",lead);
        var record=c.Sortie;
        Check(wing.JoinedAssault&&record.Aid.Count==3&&record.Aid.All(a=>a.Tick==0)&&
            groups.All(e=>e.Phase==1&&!e.AssaultWaiting&&e.ReliefStart==record.Start&&
                lead.Battle.Actors.Count(a=>a.NpcRelief&&a.Support==e.Seat+1&&!a.Enemy)==2)&&
            f.Order("assault",Request(c))!=null,"player and NPC waves join once at deployment");
        var replay=record.Replay().Battle;
        Finish(replay);
        foreach(var world in new[]{Reload(f),f})
        {
            var owner=world.Player(0);
            world.Advance(world.Now+400000);
            Check(owner.Run.Won&&owner.RunAt(1).Won&&CombatState(replay)==CombatState(owner.Run.Battle)&&
                world.Sites[0].Version==version+1&&world.Sites[0].Nation==0&&world.Seats[0].Points==1&&
                owner.Gold==gold+owner.Run.Pay+owner.Run.Bonus&&owner.Bonuses==1&&Responders(world).Length==0,
                "combined player and NPC attack replays, captures and pays exactly once");
            foreach(int id in new[]{3,8})
            {
                int dead=replay.Actors.Count(a=>a.Support==id+1&&a.Hp==0);
                var npc=world.Seats[id];
                Check(npc.Arrival==0&&npc.Strength==4-dead&&npc.Treasury==80,
                    "each ally recovers only its own surviving troops");
            }
        }
    }

    static void SeparateNpcAssaults()
    {
        var f=Front();
        var c=Volunteers(f,"assault",0,0,0,1,2,0,0,1,2);
        c.Stage=2;
        foreach(int id in new[]{3,4,7,8})f.Seats[id].Strength=4;
        for(int slot=0;slot<2;slot++)
        {
            f.Sites[slot].Nation=1;
            var cmd=ColumnMarch(slot,1,c.Units.Skip(slot*4).Take(4).Select(u=>u.Id).ToArray());
            cmd.B=slot;
            Check(f.Order("assault",cmd)==null&&f.Order("assault",CallAssault(c,slot))==null,
                "independent simultaneous joint attack "+slot);
        }
        var allies=Responders(f);
        Check(allies.Length==4&&allies.Select(e=>e.Seat).Distinct().Count()==4&&
            allies.All(e=>WarRules.OurNpcAssault(c,e.Site,e)&&!WarRules.OurNpcAssault(c,1-e.Site,e)),
            "orders at the same timestamp cannot share NPCs");
        f.Advance(f.Now+1000);
        Issue(f,"assault","recall");
        Check(allies.All(e=>e.Phase==(e.Site==0?2:0)),"recall affects only that objective");
        var other=c.RunAt(1);
        f.Advance(other.End);
        Check(f.Order("assault",OpenAssault(c,1))==null&&c.SortieAt(1).Aid.Count==2&&
            c.SortieAt(1).Aid.All(a=>allies.Any(e=>e.Site==1&&e.Seat==a.Seat)),
            "other attack retains its own waiting allies");
    }

    static void NpcAssaultRaid()
    {
        var f=Front();
        var c=Volunteers(f,"assault",0,0,0,1,2);
        var home=Volunteers(f,"home",1,0,1);
        c.Stage=home.Stage=2;
        c.Buildings[0].Level=home.Buildings[0].Level=2;
        f.Seats[c.Seat].Shield=f.Seats[home.Seat].Shield=0;
        home.Units[0].Guard=true;
        f.Seats[3].Strength=4;f.Seats[3].Orders=2;
        f.Advance(f.Now+1);
        Issue(f,"assault","pvp",1);Issue(f,"home","pvp",1);
        var lead=SendAssault(f,2,60000,home.Seat,c.Units.Select(u=>u.Id).ToArray());
        f.Advance(lead.End);
        Check(f.Order("assault",OpenAssault(c,2))==null,"begin non-primary column raid");
        var call=CallAssault(c,2);
        Check(f.Order("assault",call)==null,"call allied NPCs during an active base attack");
        var ally=Responders(f).Single();
        Check(ally.JointAttack&&ally.Target==home.Seat&&ally.Site<0&&ally.ReliefColumn==2&&
            ally.End-f.Now is >=4000 and <=12000&&f.Seats[home.Seat].Defending==c.Seat,
            "one available ally takes a rapid route to the same base under the existing raid lock");
        long arrival=ally.End;
        f.Advance(arrival-1);
        Check(ally.Phase==0&&lead.Battle.AidCount==0&&home.Defense.Aid.Count==0,
            "no raid reinforcement before its actual arrival");
        f.Advance(arrival);
        Check(ally.Phase==1&&!ally.AssaultWaiting&&lead.Battle.AidCount==1&&
            home.Defense.Aid.Single().Tick==lead.Battle.Ticks&&home.Defense.Aid[0].Npc,
            "late ally appears for attacker and defender on the same combat tick");
        f.Advance(f.Now+300000);
        var replay=home.Defense.Replay().Battle;
        home.Defense.Watch(replay,home.Defense.Ticks);
        Check(replay.Done&&CombatState(replay)==CombatState(lead.Battle)&&Responders(f).Length==0&&
            home.History.Count==1&&f.Seats[home.Seat].Defending<0&&f.Order("assault",call)!=null,
            "raid reports include the allied column and cannot relaunch a completed attack");
    }

    static void AssaultRecalls()
    {
        var f=Front();var c=Volunteers(f,"assault",0,0,0,1,2,0,0,0,0);
        c.Stage=2;
        var ids=c.Units.Select(u=>u.Id).ToArray();
        var lead=SendAssault(f,0,60000,-1,ids[..4]);
        SendAssault(f,1,61000,-1,ids[4..6]);
        var late=SendAssault(f,2,300000,-1,ids[6..]);
        f.Advance(lead.End+1000);
        Check(f.Order("assault",new WarCommand{Op="recall",Column=1})==null&&f.Sites[0].Attacker==c.Seat,
            "a waiting column can leave without surrendering the objective");
        var cancel=Reload(f);
        Issue(cancel,"assault","recall");
        Check(cancel.Sites[0].Attacker==c.Seat&&
            cancel.Order("assault",new WarCommand{Op="recall",Column=2})==null&&cancel.Sites[0].Attacker<0,
            "only the last departing column releases the site");
        int gold=c.Gold;
        Fight(f,"assault",lead);
        f.Advance(f.Now+700000);
        Check(lead.Won&&late.Phase==4&&late.Deployed==0&&late.Dead.Count==0&&
            ids[4..].All(id=>c.Units.Single(u=>u.Id==id).XP==0)&&
            c.Gold==gold+lead.Pay+lead.Bonus&&f.Seats[c.Seat].Points==1&&f.Sites[0].Attacker<0,
            "columns that miss combat return without a second fight, casualties or payment");
    }

    static void ParallelColumns()
    {
        IndependentSites();
        var f=Front();
        var c=Volunteers(f,"split",0,0,0,0,0,0,0,0,0,1,1);
        c.Stage=2;c.Buildings.Single(b=>b.Kind==0).Level=3;
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=5,Level=1,X=5,Y=5});
        var ids=c.Units.Select(u=>u.Id).ToArray();
        Check(f.Order("split",ColumnMarch(-1,0,ids[0]))!=null&&
            f.Order("split",ColumnMarch(WarCompany.ColumnCount,0,ids[0]))!=null&&c.Run==null,
            "invalid column numbers never address the default column");
        Check(f.Order("split",ColumnMarch(1,1,ids[4..8]))==null&&c.Run==null&&
            f.Order("split",ColumnMarch(0,0,ids[3],ids[4]))!=null&&c.Run==null&&
            f.Order("split",new WarCommand{Op="guard",A=ids[4]})!=null,
            "other columns and base guards cannot reuse a deployed soldier");
        Check(f.Order("split",ColumnMarch(0,0,ids[..4]))==null&&
            f.Order("split",ColumnMarch(2,3,ids[8..]))==null&&c.Run==c.RunAt(0)&&
            ids.All(id=>WarRules.Away(c,id))&&f.Order("split",ColumnMarch(2,0,ids[0]))!=null,
            "three independent missions reserve disjoint rosters");
        long start=f.Now;
        // Synchronize the first two deployments while recalling the third.
        for(int i=0;i<3;i++)
        {
            var r=c.RunAt(i);
            r.Duration=60000;r.End=start+r.Duration;
        }
        f.Advance(start+10000);
        Check(f.Order("split",new WarCommand{Op="recall",Column=2})==null&&c.RunAt(2).Phase==3&&
            c.Run.Phase==0&&c.RunAt(1).Phase==0,"only the selected column turns around");
        f.Advance(start+20000);
        Check(c.RunAt(2).Phase==4&&!WarRules.Away(c,ids[8])&&WarRules.Away(c,ids[4])&&
            f.Order("split",new WarCommand{Op="report",Column=2})==null&&c.RunAt(2)==null,
            "returning a column releases only its units and report");
        f.Advance(start+60000);
        for(int i=0;i<2;i++)
        {
            var r=c.RunAt(i);
            Check(r.Phase==1&&r.Mission==i&&f.Order("split",new WarCommand{Op="fight",Column=i,
                Ids=r.Squad.SelectMany(u=>new[]{u.Slot,u.Order}).ToArray()})==null,
                "each waiting column accepts its own orders");
        }
        f.Advance(f.Now+2000);
        var wire=Reload(f.View("split")).Company;
        Check(wire.Run.Battle.Ticks==40&&wire.RunAt(1).Battle.Ticks==40&&
            wire.Sortie.Mission==0&&wire.SortieAt(1).Mission==1&&wire.RunAt(2)==null,
            "two independent live arenas and a free slot survive serialization");
        int gold=c.Gold;
        foreach(var front in new[]{Reload(f),f})
        {
            var owner=front.Player(c.Seat);
            front.Advance(front.Now+300000);
            var a=owner.Run;var b=owner.RunAt(1);
            Check(a.Phase==4&&b.Phase==4&&a.Won&&b.Won&&
                owner.Gold==gold+a.Pay+a.Bonus+b.Pay+b.Bonus&&owner.History.Count==3&&
                owner.Units.Count+a.Dead.Count+b.Dead.Count==ids.Length,
                "both completed missions pay and account for casualties once");
            Issue(front,"split","report");
            front.Advance(front.Now+30000);
            Check(owner.Run==null&&owner.RunAt(1)==b&&owner.History.Count==3,
                "default report acknowledgement leaves other reports intact");
        }
    }

    static void ColumnAid()
    {
        var f=Front();
        var c=Volunteers(f,"wing",0,1,1,1,1,1,2,2,0);
        c.Stage=2;c.Buildings.Single(b=>b.Kind==0).Level=3;
        var ids=c.Units.Select(u=>u.Id).ToArray();
        Check(f.Order("wing",ColumnMarch(1,3,ids[..4]))==null&&
            f.Order("wing",ColumnMarch(2,0,ids[4..7]))==null,"two columns start separate jobs");
        for(int i=1;i<=2;i++)
        {
            var r=c.RunAt(i);
            r.Path=Bridge(f,false);r.Duration=BridgeTravel+(i-1)*4000;r.End=f.Now+r.Duration;
            WarRules.Position(r,f.Now);
        }
        var enemy=Patrol(f,32,true,4,1);
        f.Advance(f.Now+BridgeTravel/2);
        var lead=c.RunAt(1);
        var prior=Reload(c.RunAt(2));long pause=f.Now;
        Check(c.Run==null&&lead.ContactWith==enemy.Seat+1&&lead.Phase==2&&prior.Phase==0&&
            WarRules.CanHelpColumn(c,2,1),"a non-primary column can request help from another march");
        var assist=new WarCommand{Op="columnAid",Column=2,A=1,Text=(c.SortieAt(1).Start-1).ToString()};
        Check(f.Order("wing",assist)!=null&&c.SuspendedAt(2)==null,"expired contact cannot divert new orders");
        assist.Text=c.SortieAt(1).Start.ToString();
        string error=f.Order("wing",assist);
        var aid=c.RunAt(2);
        Check(error==null&&aid.AidDetour&&aid.Phase==0&&aid.End>pause&&c.SuspendedAt(2).Mission==0&&
            c.Run==null&&f.Order("wing",assist)!=null&&f.Order("wing",ColumnMarch(0,0,ids[4]))!=null,
            "detour reserves the original marching roster without duplicate dispatch "+error);
        var cancel=Reload(f);
        var recalled=cancel.Player(c.Seat);
        cancel.Advance((aid.Start+aid.End)/2);
        Check(cancel.Order("wing",new WarCommand{Op="recall",Column=2})==null,"recall a support column en route");
        cancel.Advance(recalled.RunAt(2).End);
        Check(recalled.SuspendedAt(2)==null&&recalled.RunAt(2).Phase==0&&
            recalled.RunAt(2).End-cancel.Now==prior.End-pause&&recalled.RunAt(1).ContactWith!=0,
            "cancelling aid resumes the original leg and leaves the principal in battle");
        var onRoad=Reload(f);
        f.Advance(aid.End-1);
        Check(aid.Phase==0&&c.SortieAt(1).Aid.Count==0,"support is not teleported into combat");
        f.Advance(aid.End);
        Check(aid.Phase==2&&aid.End==lead.ContactEnd&&enemy.End==lead.ContactEnd&&
            c.SortieAt(1).Aid.Count==1&&lead.Battle.Actors.Count(a=>a.Support!=0&&!a.Enemy)==3,
            "the arriving column joins the existing arena on its own side");
        var record=Reload(c.SortieAt(1));
        var projection=record.Replay().Battle;
        record.AdvanceTo(projection,int.MaxValue);
        long finish=lead.ContactEnd;
        Check(projection.Win&&finish==record.Start+projection.Ticks*(1000/WarCombat.Hz),
            "the joint replay determines the revised encounter deadline");
        foreach(var front in new[]{onRoad,Reload(f),f})
        {
            var owner=front.Player(c.Seat);
            front.Advance(finish);
            var helper=owner.RunAt(2);
            Check(owner.RunAt(1).Phase==0&&owner.RunAt(1).Mission==3&&helper.Phase==3&&helper.Won,
                "the principal continues while the helper returns to its route");
            front.Advance(helper.End);
            var resumed=owner.RunAt(2);
            Check(resumed.Phase==0&&resumed.Mission==prior.Mission&&owner.SuspendedAt(2)==null&&
                resumed.End-front.Now==prior.End-pause&&resumed.X==prior.X&&resumed.Y==prior.Y&&
                resumed.Squad.Select(u=>(u.Id,u.Health)).SequenceEqual(helper.Squad.Select(u=>(u.Id,u.Health)))&&
                owner.Units.Count+resumed.Dead.Count+owner.RunAt(1).Dead.Count==ids.Length&&
                owner.Units.Single(u=>u.Id==ids[7]).XP==0&&owner.Run==null,
                "both orders resume with separate loss ledgers across a restart");
        }
    }

    static void JointColumnAid()
    {
        var f=Front();
        var north=March(f,"north",0,true,1,1,1,1);
        var south=Volunteers(f,"south",1,1,1,1,1,1,1,2,2);
        // The defending reserves must be within marching distance of this short clash.
        f.Seats[south.Seat].X=f.Sites[2].X;
        f.Seats[south.Seat].Y=f.Sites[2].Y;
        south.Stage=2;south.Buildings.Single(b=>b.Kind==0).Level=3;
        f.Seats[south.Seat].Shield=0;
        Issue(f,"south","pvp",1);
        var ids=south.Units.Select(u=>u.Id).ToArray();
        Check(f.Order("south",ColumnMarch(1,3,ids[..4]))==null,"second column patrols the bridge");
        var lead=south.RunAt(1);
        lead.Path=Bridge(f,true);lead.Duration=BridgeTravel;lead.End=f.Now+BridgeTravel;
        WarRules.Position(lead,f.Now);
        f.Advance(f.Now+BridgeTravel/2);
        Check(lead.ContactDefender&&north.Run.ContactColumn==1&&lead.ContactWith==north.Seat+1,
            "PvP defender is resolved by seat and column");
        // Both columns have the same seat and wave-local IDs 1 and 2.
        // Deliberately give their first soldiers different starting HP.
        south.Units[4].Health=17;south.Units[5].Health=31;
        var record=south.SortieAt(1);
        WarCommand Join(int slot,params int[] units)=>new(){Op="columnAid",Column=slot,A=1,
            Text=record.Start.ToString(),Ids=units};
        Check(f.Order("south",Join(0,ids[0]))!=null&&f.Order("south",Join(0,ids[4],ids[4]))!=null&&
            f.Order("south",Join(0,ids[4],ids[5]))==null&&f.Order("south",Join(2,ids[4]))!=null&&
            f.Order("south",Join(2,ids[6],ids[7]))==null,
            "each base reinforcement requires its own available soldiers");
        var a=south.Run;var b=south.RunAt(2);
        int gold=south.Gold;
        Check(a.End==b.End&&a.End>f.Now&&a.AidDefender&&b.AidDefender&&
            !a.AidDetour&&!b.AidDetour&&ids.All(id=>WarRules.Away(south,id)),
            "both base reinforcements march to the defending side");
        f.Advance(a.End);
        Check(a.Phase==2&&b.Phase==2&&a.End==lead.ContactEnd&&b.End==a.End&&north.Run.ContactEnd==a.End&&
            north.Sortie.Aid.Count==2&&record.Aid.Count==2&&record.Aid[0].Tick==record.Aid[1].Tick,
            "simultaneous arrivals yield a single deadline and two waves on both PvP clients");
        foreach(int slot in new[]{0,2})
            Check(lead.Battle.Actors.Count(u=>u.Support==south.Seat+1&&u.SupportColumn==slot&&u.Enemy)==2,
                "each same-seat wave has its own support column");
        var projection=record.Replay().Battle;
        record.AdvanceTo(projection,int.MaxValue);
        var finish=lead.ContactEnd;
        foreach(var front in new[]{Reload(f),f})
        {
            var owner=front.Player(south.Seat);
            front.Advance(finish+Math.Max(a.Duration,b.Duration)+1);
            foreach(int slot in new[]{0,2})
            {
                var run=owner.RunAt(slot);
                Check(run.Phase==4&&run.Won!=projection.Win&&run.Pay==0&&owner.SortieAt(slot).Ticks==projection.Ticks,
                    "each supporting column returns independently without an NPC intervention payout");
                for(int i=0;i<2;i++)
                {
                    int id=ids[4+slot+i],hp=projection.SupportHealth(south.Seat,i,slot);
                    Check(run.Dead.Any(u=>u.Id==id)==(hp==0)&&owner.Units.Any(u=>u.Id==id)==(hp>0)&&
                        (hp==0||run.Squad.Single(u=>u.Id==id).Health==hp)&&!WarRules.Away(owner,id),
                        "damage to one wave never affects another soldier with the same local ID");
                }
            }
            Check(owner.Gold==gold&&owner.Units.Count+owner.Run.Dead.Count+owner.RunAt(1).Dead.Count+
                owner.RunAt(2).Dead.Count==ids.Length,"one shared PvP result, no duplicate kills or rewards");
        }
    }

    // Compare the simulation on the front with a player-style deployment,
    // an observer joining over the wire, and a server restart during combat.
    static void MovingContacts()
    {
        const int travel=BridgeTravel;
        var allies=Front();
        Patrol(allies,0,false,4,1);Patrol(allies,1,true,2,0);
        allies.Advance(allies.Now+travel-1);
        Check(allies.Expeditions.All(e=>e.Phase==0&&e.ContactWith==0&&e.End==allies.Now+1),
            "allied traffic passes without combat");

        var f=Front();
        Patrol(f,0,false,4,1);
        var ship=Patrol(f,32,true,2,3);
        ship.Mission=6;ship.Path[^1].Mode=WarLeg.Fleet;
        f.Advance(f.Now+travel-1);
        Check(f.Expeditions.All(e=>e.Phase==0&&e.ContactWith==0&&e.End==f.Now+1),
            "a ship crossing underneath a bridge does not engage the vehicles above it");

        f=Front();
        var sea=WarSea.Main;
        var lane=sea.Sail(sea.Anchorage(24,720),sea.Anchorage(92,740));
        var navy=Patrol(f,0,false,2,3);
        var rival=Patrol(f,32,true,2,3);
        navy.Mission=rival.Mission=6;
        navy.Path=lane.Select(p=>new WarPoint(p.X,p.Y,WarLeg.Fleet)).ToList();
        rival.Path=navy.Path.AsEnumerable().Reverse().ToList();
        f.Advance(f.Now+travel/2);
        Check(navy.ContactWith==rival.Seat+1&&navy.Record?.Mission==14,"oncoming fleets start a sea battle");
        var naval=navy.Record.Replay().Battle;
        Finish(naval);
        Check(naval.Actors.Count==4&&naval.Actors.All(a=>a.Domain==1)&&naval.Actors.Any(a=>a.Hp==0),
            "two real fleets exchange fire without a scripted ground force");

        f=Front();
        var a=Patrol(f,0,false,4,1);var b=Patrol(f,32,true,2,0);
        var offline=Reload(f);
        f.Advance(f.Now+travel/2);
        Check(a.Phase==1&&b.Phase==1&&a.ContactWith==b.Seat+1&&b.ContactWith==a.Seat+1&&
            a.Record?.Mission==14&&b.ContactDefender,"hostile columns share a field battle");
        var pa=a.Sample(f.Now);var pb=b.Sample(f.Now);
        Check(Math.Pow(pa.X-pb.X,2)+Math.Pow(pa.Y-pb.Y,2)<26&&a.Sample(f.Now+500)==pa&&
            b.Sample(f.Now+500)==pb,"both columns stop at their meeting point");
        var seen=AlliedView(f,a).Expeditions.Single(x=>x.Seat==a.Seat).Record;
        Check(seen.Ticks>0&&seen.Squad.Count==a.Count&&seen.Guards.Count==b.Count,
            "public contact replay contains the two travelling forces");
        var direct=seen.Replay().Battle;
        Finish(direct);
        long end=seen.Start+direct.Ticks*(1000/WarCombat.Hz);
        Check(a.End==end&&b.End==end,"contact duration uses actual tactical ticks");
        var resumed=Reload(f);resumed.TryUpgradeMap();
        foreach(var world in new[]{f,resumed,offline})world.Advance(end+1);
        var losses=WarNpcTactics.Losses(direct);
        Check(a.Count==4-losses.Attackers&&b.Count==2-losses.Defenders&&losses.Attackers+losses.Defenders>0,
            "NPC survivors match actual tactical casualties exactly once");
        var winner=direct.Win?a:b;var loser=direct.Win?b:a;
        Check(winner.Phase==0&&winner.ContactWith==0&&winner.Count>0&&winner.Survivors.Count==winner.Count&&
            (loser.Phase==2||!f.Expeditions.Contains(loser))&&a.Reward==0&&b.Reward==0,
            "winner continues and loser withdraws without a contract payout");
        foreach(var world in new[]{resumed,offline})
            Check(JsonSerializer.Serialize(world.Expeditions,WarGateway.Format)==JsonSerializer.Serialize(f.Expeditions,WarGateway.Format),
                "simultaneous movement, restart and offline contact give identical outcomes");
        var survivors=winner.Survivors.Select(u=>(u.Kind,u.Health)).ToArray();
        f.Advance(winner.End);
        Check(winner.Record?.Mission==3&&winner.Record.Squad.Select(u=>(u.Kind,u.Health)).SequenceEqual(survivors),
            "only the surviving column reaches its original objective");

        f=Front();
        var homebound=Patrol(f,0,false,4,1);
        homebound.Phase=2;homebound.Won=true;homebound.Reward=440;
        Patrol(f,32,false,1,0);
        int treasury=f.Seats[0].Treasury,reserve=f.Seats[0].Strength;
        f.Advance(f.Now+travel/2);
        Check(homebound.ContactReturn&&homebound.ContactWith==33,"returning NPCs can be intercepted");
        f.Advance(homebound.End+1);
        Check(homebound.Phase==2&&homebound.Count>0&&homebound.ContactWith==0,
            "a victorious returning column resumes its homeward journey");
        f.Advance(homebound.End);
        Check(f.Seats[0].Strength==reserve+homebound.Count&&f.Seats[0].Treasury==treasury,
            "homecoming returns survivors once without replaying the earlier contract reward");

        f=Front();
        var player=March(f,"scout",0,false,0);
        var enemy=Patrol(f,32,true,5,1);
        int gold=player.Gold,unit=player.Units.Single().Id;
        f.Advance(f.Now+travel/2);
        var run=player.Run;
        Check(run.Phase==2&&run.ContactWith==enemy.Seat+1&&run.Battle?.Mission==14&&run.Battle.Ticks>0,
            "player automatically enters a live field battle");
        var guest=Reload(f.View("observer"));
        Check(guest.Company==null&&guest.Front.Profiles.Count==0&&guest.Front.Expeditions.Count==0&&
            f.View("scout").Front.Expeditions.Single().Record==null,
            "a private player encounter is not an NPC spectator replay");
        var projected=Reload(run.Battle);
        Finish(projected);
        Check(projected.Health(unit)==0,"isolated scout destroyed by a tank column");
        resumed=Reload(f);resumed.TryUpgradeMap();
        end=run.ContactEnd;
        foreach(var world in new[]{f,resumed})
        {
            world.Advance(end+1000);
            var c=world.Player(player.Seat);
            Check(c.Units.Count==0&&c.Run.Dead.Single().Id==unit&&c.Gold==gold&&c.Run.Phase>=3,
                "destroyed scout permanently removed without paying for an uncompleted objective");
        }
        foreach(bool both in new[]{false,true})
        {
            f=Front();
            var first=March(f,"north",0,true,1,2,0,0);
            var second=March(f,"south",1,both,0,0);
            f.Advance(f.Now+travel/2);
            if(!both)
                Check(first.Run.Phase==0&&second.Run.Phase==0,"one-sided PvP consent cannot force field combat");
            else
            {
                Check(first.Run.ContactWith==second.Seat+1&&second.Run.ContactWith==first.Seat+1&&
                    second.Run.ContactDefender&&CombatState(first.Run.Battle)==CombatState(second.Run.Battle),
                    "opted-in opposing players see the same field battle");
                var reload=Reload(f);
                long stop=first.Run.ContactEnd;
                foreach(var front in new[]{f,reload})
                {
                    front.Advance(stop+1);
                    var x=front.Player(first.Seat);var y=front.Player(second.Seat);
                    Check(x.Run.ContactWith==0&&y.Run.ContactWith==0&&x.Sortie.Ticks==y.Sortie.Ticks&&
                          x.Units.Count+x.Run.Dead.Count==4&&y.Units.Count+y.Run.Dead.Count==2&&
                          x.Gold==1200&&y.Gold==1200,"PvP contact settles both ledgers exactly once");
                }
            }
        }
    }

    static void ContactReinforcements()
    {
        // At first contact the 65 s rear columns are still 15 map units
        // behind their leaders, so both have to cover real ground to join.
        var f=Front();
        var lead=Patrol(f,0,false,6,1);
        var enemy=Patrol(f,32,true,6,2);
        var rear=new[]{Patrol(f,1,false,3,2,65000),Patrol(f,33,true,3,1,65000)};
        var offline=Reload(f);
        f.Advance(f.Now+BridgeTravel,lead.Seat);
        f.Advance(f.Now); // Process the arrival queue at the contact boundary.
        Check(lead.ContactWith==enemy.Seat+1&&lead.Record?.Mission==14&&rear.All(e=>
            e.AssistStart==lead.Start&&e.AssistFor==lead.Seat&&e.AssistDefender==(e.Seat==33)&&
            e.Phase==0&&e.End>f.Now&&e.Path.Count>=2),"nearby columns of both nations move to the encounter");
        long first=rear.Min(e=>e.End),both=rear.Max(e=>e.End);
        var incoming=Reload(f);
        incoming.TryUpgradeMap();
        f.Advance(first-1);
        Check(lead.Battle.Ticks>0&&lead.Record.Aid.Count==0&&lead.Battle.Actors.All(a=>a.Support==0)&&
            rear.All(e=>e.Sample(e.Start)!=e.Sample(f.Now)),"no support spawns in the arena before its arrival");
        f.Advance(both);
        var record=AlliedView(f,lead).Expeditions.Single(e=>e.Seat==lead.Seat).Record;
        Check(record.Aid.Count==2&&record.Aid.All(a=>a.Npc)&&lead.End==enemy.End&&
            rear.All(e=>e.Phase==1&&record.Aid.Single(a=>a.Seat==e.Seat).Defender==e.AssistDefender&&
                lead.Battle.Actors.Count(a=>a.Support==e.Seat+1&&a.Enemy==e.AssistDefender)==e.Count),
            "both moving columns enter the original shared arena on their national side");
        var viewer=record.Replay().Battle;
        record.Watch(viewer,record.Ticks);
        Check(CombatState(viewer)==CombatState(lead.Battle),"contact spectators see simultaneous arrivals at the correct tick");
        var joined=Reload(f);
        joined.TryUpgradeMap();
        record.AdvanceTo(viewer,int.MaxValue);
        long stop=lead.Start+viewer.Ticks*(1000/WarCombat.Hz);
        Check(lead.End==stop,"NPC reinforcement changes the contact clock to the actual final tick");
        foreach(var copy in new[]{f,offline,incoming,joined})
        {
            copy.Advance(stop+1);
            foreach(var wave in record.Aid)
            {
                int alive=viewer.Actors.Count(a=>a.Support==wave.Seat+1&&a.Hp>0);
                var column=copy.Expeditions.SingleOrDefault(e=>e.Seat==wave.Seat);
                Check((column?.Count??0)==alive&&(column==null||column.Losses==wave.Units.Count-alive),
                    "each reinforcement pays only its own losses once, including across a restart");
            }
            Check(JsonSerializer.Serialize(copy.Expeditions,WarGateway.Format)==JsonSerializer.Serialize(f.Expeditions,WarGateway.Format),
                "watched, offline and restored contact columns leave on identical paths");
        }

        f=Front();
        var player=March(f,"principal",0,false,1,0,2,0,1,2);
        enemy=Patrol(f,32,true,6,2);
        var ally=Patrol(f,1,false,3,1,65000);
        f.Advance(f.Now+BridgeTravel,player.Seat);
        f.Advance(f.Now);
        Check(ally.AssistStart==player.Sortie.Start&&!ally.AssistDefender,"allied NPC diverts to a player's own contact");
        f.Advance(ally.End);
        Check(player.Run.Battle.Actors.Any(a=>a.NpcRelief&&a.Support==ally.Seat+1&&!a.Enemy)&&
            player.Sortie.Aid.Count==1&&f.View("guest").Front.Expeditions.All(e=>e.Record==null),
            "NPC reinforcement enters a player's live battle without publishing their private army");

        // An allied column approaching the bridge along the adjoining road
        // starts outside the radius, then enters it while the battle is live.
        f=Front();
        lead=Patrol(f,0,false,6,0);Patrol(f,32,true,6,0);
        var late=Patrol(f,33,true,3,1,35000);
        late.Path.Insert(0,new WarPoint(f.Sites[0].X+360,f.Sites[0].Y));
        f.Advance(f.Now+BridgeTravel,lead.Seat);f.Advance(f.Now);
        Check(late.AssistStart==0&&!WarRules.InSupportRange(late.Position(f.Now),lead.Position(f.Now)),
            "an outlying formation remains on its own route");
        f.Advance(f.Now+9000);
        Check(late.AssistStart==lead.Start&&late.AssistDefender&&late.End<lead.End,
            "a column entering range after initial contact responds before the deadline");
        f.Advance(late.End);
        Check(lead.Record.Aid.Single().Seat==late.Seat,"late reinforcement actually reaches the conflict");
    }

    static void ContactVolunteers()
    {
        var f=Front();
        var blue=Volunteers(f,"blue",0,1,2);
        var red=Volunteers(f,"red",1,1,0);
        var neutral=Volunteers(f,"neutral",2,0);
        var lead=Patrol(f,1,false,6,1);
        var enemy=Patrol(f,33,true,6,2);
        f.Advance(f.Now+BridgeTravel,lead.Seat);
        Check(WarRules.AidSide(f,blue,lead)==0&&WarRules.AidSide(f,red,lead)==1&&
            f.Order("neutral",Aid(lead,neutral.Units[0].Id))!=null&&neutral.Run==null,
            "an encounter accepts only the nations of its two actual participants");
        var stale=Aid(lead,blue.Units[0].Id);stale.Text=(lead.Start-1).ToString();
        Check(f.Order("blue",stale)!=null&&blue.Run==null,"expired encounter dispatch does not reserve a slot");
        NearFight(f,blue,lead);NearFight(f,red,lead,-25);
        var sides=new[]{blue,red};
        foreach(var c in sides)
        {
            var cmd=Aid(c==red?enemy:lead,c.Units.Select(u=>u.Id).ToArray());
            var error=f.Order(c.Name,cmd);
            Check(error==null&&c.Run is {AidContact:true,Phase:0}&&c.Run.AidStart==lead.Start&&
                c.Run.AidSeat==lead.Seat&&c.Run.AidDefender==(c==red)&&c.Run.Path.Count>=2&&f.Order(c.Name,cmd)!=null,
                "an idle company sends one squad to its own side of the encounter "+error);
        }
        var offline=Reload(f);
        long first=sides.Min(c=>c.Run.End),both=sides.Max(c=>c.Run.End);
        f.Advance(first-1);
        Check(lead.Record.Aid.Count==0&&sides.All(c=>c.Run.Phase==0),"players march before joining the encounter");
        f.Advance(both);
        Check(lead.Record.Aid.Count==2&&lead.End==enemy.End&&sides.All(c=>c.Run.Phase==2&&
            c.Run.Battle.FieldClash&&c.Run.End==lead.End&&
            c.Run.Battle.Actors.Count(a=>a.Support==c.Seat+1&&a.Enemy==(c==red))==2),
            "both players reinforce their own side of one live encounter");
        var record=Reload(lead.Record);
        var projection=record.Replay().Battle;
        record.AdvanceTo(projection,int.MaxValue);
        long finish=lead.End;
        Check(finish==record.Start+projection.Ticks*(1000/WarCombat.Hz),"player intervention reschedules both principals");
        var resumed=Reload(f);
        resumed.TryUpgradeMap();
        foreach(var copy in new[]{f,resumed,offline})
        {
            copy.Advance(finish+Math.Max(blue.Run.Duration,red.Run.Duration));
            foreach(var seat in sides.Select(c=>c.Seat))
            {
                var c=copy.Player(seat);
                int alive=projection.Actors.Count(a=>a.Support==seat+1&&a.Hp>0);
                bool won=projection.Win!=(seat==red.Seat);
                Check(c.Run.Phase==4&&c.Run.Won==won&&c.Gold==1200+(won?WarRules.AidPay:0)&&
                    c.Units.Count==alive&&c.Run.Dead.Count==2-alive&&c.Sortie.Ticks==projection.Ticks,
                    "player intervention awards the winning side once and returns only the survivors");
            }
        }

        f=Front();
        var moving=March(f,"scout",0,false,1,2,0);
        moving.Run.Duration=65000;moving.Run.End=moving.Run.Start+moving.Run.Duration;
        lead=Patrol(f,1,false,3,0);
        Patrol(f,32,true,3,1);
        f.Advance(f.Now+BridgeTravel,lead.Seat);
        var prior=Reload(moving.Run);
        long paused=f.Now;
        var diversion=f.Order("scout",Aid(lead));
        Check(diversion==null&&moving.Run is {AidDetour:true,AidContact:true,Phase:0},
            "a marching company diverts its deployed units to a nearby encounter "+diversion);
        var cancel=Reload(f);cancel.TryUpgradeMap();
        var scout=cancel.Player(moving.Seat);
        cancel.Advance((scout.Run.Start+scout.Run.End)/2);
        Issue(cancel,"scout","recall");
        Check(scout.Run.Phase==3&&cancel.Expeditions.Single(e=>e.Seat==lead.Seat).AttackAid==0,
            "recalling a detour releases the support slot before its return");
        cancel.Advance(scout.Run.End);
        Check(scout.Suspended==null&&scout.Run is {Phase:0,AidDetour:false}&&scout.Run.Mission==prior.Mission&&
            scout.Run.X==prior.X&&scout.Run.Y==prior.Y&&scout.Run.End-cancel.Now==prior.End-paused&&
            scout.Units.All(u=>u.XP==0)&&scout.Gold==1200,"cancelled diversion returns to precisely the suspended leg");
        f.Advance(moving.Run.End);
        Check(moving.Run.Phase==2&&lead.Battle.Actors.Count(a=>a.Support==moving.Seat+1)==3,
            "a diverted company brings its original roster to the shared battle");
        f.Advance(lead.End);
        Check(moving.Run.Phase==3&&moving.Run.Won,"successful support travels back to the interrupted route");
        var detour=Reload(moving.Run);
        f.Advance(detour.End);
        Check(moving.Suspended==null&&moving.Run is {Phase:0,AidDetour:false}&&moving.Run.Mission==prior.Mission&&
            moving.Run.X==prior.X&&moving.Run.Y==prior.Y&&moving.Run.End-f.Now==prior.End-paused&&
            moving.Run.Squad.Select(u=>(u.Id,u.Health)).SequenceEqual(detour.Squad.Select(u=>(u.Id,u.Health)))&&
            detour.Dead.Count>0&&moving.Run.Dead.Select(u=>u.Id).SequenceEqual(detour.Dead.Select(u=>u.Id))&&
            moving.Units.Select(u=>u.Id).Order().SequenceEqual(detour.Squad.Select(u=>u.Id).Order())&&
            moving.Gold==1200+WarRules.AidPay&&moving.Run.Loss==detour.Loss&&moving.Units.All(u=>u.XP==1),
            "the original roster retains damage and earns the diversion reward only once");

        // The first side's artillery shortens the actual combat below the
        // other side's previously valid ETA. No fabricated result is needed.
        f=Front();
        blue=Volunteers(f,"blue",0,2,2,2,2);
        moving=March(f,"scout",1,false,1,2,0);
        moving.Run.Duration=82000;moving.Run.End=moving.Run.Start+moving.Run.Duration;
        lead=Patrol(f,1,false,4,0);Patrol(f,33,true,4,0);
        f.Advance(f.Now+BridgeTravel,lead.Seat);
        NearFight(f,blue,lead,0);
        f.Advance(lead.End-WarRules.AidTravel(f,blue,lead)-4300);
        Check(f.Order("blue",Aid(lead,blue.Units.Select(u=>u.Id).ToArray()))==null,"artillery departs");
        f.Advance(blue.Run.End-100);
        prior=Reload(moving.Run);paused=f.Now;
        Check(f.Order("scout",Aid(lead))==null&&moving.Run.End<lead.End,"detour can reach the original engagement");
        f.Advance(blue.Run.End);
        Check(lead.End<moving.Run.End,"artillery changes the outcome before the diverted column can join");
        f.Advance(lead.End);
        Check(moving.Run.Phase==3&&moving.Run.Deployed==0,"late diversion turns back without deploying");
        f.Advance(moving.Run.End);
        Check(moving.Suspended==null&&moving.Run.Phase==0&&moving.Run.Mission==prior.Mission&&
            moving.Run.X==prior.X&&moving.Run.Y==prior.Y&&moving.Run.End-f.Now==prior.End-paused&&
            moving.Units.Count==3&&moving.Units.All(u=>u.XP==0)&&moving.Gold==1200,
            "a missed encounter restores the original route, time and ledger");
    }

    static void FieldVisibility()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"blue","join",0);
        Issue(f,"red","join",1);
        var blue=f.Player(0);
        foreach(var seat in f.Seats.Where(s=>s.Nation==0))seat.X=seat.Y=100;
        var enemy=f.Seats[33];
        enemy.X=enemy.Y=500;
        enemy.Strength=6;enemy.Mission=1;enemy.Site=0;enemy.Arrival=Epoch+10000;
        var site=f.Sites[0];
        site.X=site.Y=500;site.Attacker=33;site.Garrison=3;
        var march=new WarExpedition{Seat=33,Site=0,Count=3,Start=Epoch,End=enemy.Arrival,
            Path=new(){new(500,500),new(100,100)}};
        f.Expeditions.Add(march);
        WarFront Map()=>Reload(f.View("blue")).Front;
        var hidden=Map();
        Check(hidden.Expeditions.Count==0&&hidden.Sites[0].Attacker==-1&&hidden.Sites[0].Garrison==0&&
            hidden.Seats[33].Arrival==0&&hidden.Seats[33].Strength==0&&hidden.Seats[33].Mission==-1,"fog redacts routes and base intel");
        Check(f.View("red").Front.Expeditions.Count==1&&f.View("guest").Front.Expeditions.Count==0&&
            enemy.Strength==6&&site.Garrison==3&&site.Attacker==33,"per-viewer visibility leaves simulation intact");
        var scout=Squad(3,0);scout.X=420;scout.Y=500;blue.Run=scout;
        Check(Map().Expeditions.Count==1&&Map().Sites[0].Garrison==3,"ground sight includes boundary");
        scout.X=400;
        Check(Map().Expeditions.Count==0,"leaving sight conceals enemy again");
        scout.Squad[0].Kind=5;
        Check(Map().Expeditions.Count==1,"air reconnaissance sees farther");
        blue.Run=null;
        site.Nation=0;site.Kind=4;site.X=350;
        Check(Map().Expeditions.Count==1,"captured radar extends sight");
        site.Nation=1;
        Check(Map().Expeditions.Count==0,"lost radar no longer reveals contacts");
        var ally=new WarExpedition{Seat=1,Count=2,Start=Epoch,End=enemy.Arrival,
            Path=new(){new(510,500),new(520,500)}};
        f.Expeditions.Add(ally);
        Check(Map().Expeditions.Count==2,"allied AI reveals an enemy earlier in the list");
        ally.Count=0;
        Check(Map().Expeditions.All(e=>e.Seat!=33),"destroyed scouts give no vision");
        f.Now=march.End;
        Check(Map().Expeditions.Any(e=>e.Seat==33),"home sight detects an approaching column");
    }

    static void TerrainVisibility()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"blue","join",0);
        foreach(var seat in f.Seats.Where(s=>s.Nation==0))seat.X=seat.Y=100;
        var blue=f.Player(0);
        var scout=blue.Run=Squad(3,0);
        var target=new WarExpedition{Seat=33,Count=3,Start=Epoch,End=Epoch+10000,
            Path=new(){new(0,0),new(0,0)}};
        f.Expeditions.Add(target);
        bool Detected()=>f.View("blue").Front.Expeditions.Any(e=>e.Seat==33);
        void Place(float x,float y)
        {
            target.Path[0]=new(x,y);target.Path[1]=new(x+10,y);
        }

        // A ridge overlooking open ground, then a stretch of dense woodland.
        scout.X=340;scout.Y=100;
        Place(scout.X+120,scout.Y);
        Check(WarCover.At(scout.X,scout.Y)==WarCover.Hill&&Detected(),"hill extends ground vision to 120");
        scout.X--;
        Check(!Detected(),"hill range has a limit");
        scout.X++;
        var ally=new WarExpedition{Seat=1,Count=1,Start=Epoch,End=target.End,
            Path=new(){new(scout.X,scout.Y),new(scout.X+10,scout.Y)}};
        blue.Run=null;f.Expeditions.Add(ally);
        Check(Detected(),"allied NPC benefits from high ground");
        f.Expeditions.Remove(ally);blue.Run=scout;
        const int x=360,y=300;
        Place(x,y);scout.X=x-41;scout.Y=y;
        Check(WarCover.At(x,y)==WarCover.Forest&&!Detected(),"forest hides distant ground units");
        scout.X=x-40;
        Check(Detected(),"close scout reveals forest at 40");
        scout.X=x-60;
        Check(!Detected(),"forest conceals again after retreat");
        target.Kind=5;
        Check(Detected(),"aircraft above trees remain visible");
        target.Kind=0;scout.Squad[0].Kind=5;
        Check(!Detected(),"air reconnaissance cannot bypass cover");
        var radar=f.Sites[0];radar.Kind=4;radar.Nation=0;radar.X=x-60;radar.Y=y;
        Check(!Detected(),"radar cannot bypass cover");
        radar.X=x-40;
        Check(Detected(),"closest allied source reveals the target");

        // Across the western ridge, then from its summit and from the far side.
        radar.X=264;radar.Y=128;
        scout.Squad[0].Kind=0;scout.X=264;scout.Y=128;
        Place(324,128);
        var enemy=f.Seats[33];
        enemy.X=324;enemy.Y=128;enemy.Strength=6;
        Check(!Detected()&&f.View("blue").Front.Seats[33].Strength==0,"hill hides troops and base intel from scout and radar");
        Check(!WarCover.ClearSight(324,128,264,128)&&!WarCover.ClearSight(264,120,324,136),
            "ridge blocks reverse and diagonal sight");
        Check(WarCover.At(728,172)==WarCover.Hill&&!WarCover.ClearSight(728,172,800,172),
            "a second ridge blocks a summit observer");
        Place(284,128);
        Check(Detected(),"near ridge is visible");
        Place(324,128);scout.X=284;
        Check(Detected(),"summit observer sees over own ridge");
        scout.X=264;scout.Squad[0].Kind=5;
        Check(Detected(),"air scout sees across ridge");
        scout.Squad[0].Kind=0;target.Kind=5;
        Check(Detected(),"enemy aircraft is visible above ridge");
        target.Kind=0;
        ally.Path=new(){new(352,128),new(360,128)};
        f.Expeditions.Add(ally);
        Check(Detected(),"ally on far side shares line of sight");
        f.Expeditions.Remove(ally);
        Check(!Detected(),"ridge conceals target again after ally leaves");
    }

    static void ForestFire()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"blue","join",0);
        Issue(f,"red","join",1);
        foreach(var s in f.Seats)s.X=s.Y=100;
        var scout=f.Player(0).Run=Squad(3,0);
        scout.X=300;scout.Y=300;
        var red=f.Profiles.Single(p=>p.Owner=="red").Company;
        var privateRun=red.Run=Squad(3,2);
        privateRun.X=360;privateRun.Y=300;privateRun.Phase=2;
        WarExpedition Column(int seat)=>new(){Seat=seat,Phase=1,Count=2,Start=Epoch,End=Epoch+30000,
            Path=new(){new(330,300),new(360,300)}};
        var a=Column(33);var d=Column(34);var aid=Column(35);
        f.Expeditions.AddRange(new[]{a,d,aid});
        WarFront Map()=>Reload(f.View("blue")).Front;
        Check(Map().Expeditions.Count==0&&Map().FireSignals.Count==0,"silent columns share forest cover");
        var battle=new WarCombat{Actors=new(){
            new WarActor{Kind=2,LastShot=1},new WarActor{Kind=1,Enemy=true},
            new WarActor{Kind=0,Support=36,NpcRelief=true}}};
        f.Now=Epoch+50;
        f.RevealFire(battle,Epoch,attacker:a,defender:d);
        Check(Map().Expeditions.Single().Seat==33&&a.ExposedUntil==f.Now+5000,"only firing column exposed");
        battle.Actors[1].LastShot=11;
        battle.Actors[2].LastShot=11;
        f.Now=Epoch+550;
        f.RevealFire(battle,Epoch,attacker:a,defender:d);
        Check(Map().Expeditions.Count==3&&d.ExposedUntil==aid.ExposedUntil,"defender and support fire");
        battle.Actors[0].LastShot=21;f.Now=Epoch+1050;
        f.RevealFire(battle,Epoch,attacker:a,defender:d);
        f.RevealFire(battle,Epoch,lead:privateRun);
        var view=Map();
        Check(view.FireSignals.Single().X==360&&view.Profiles.Count==0&&f.View("red").Front.FireSignals.Count==0,
            "private shooter reveals only coordinates to enemy");
        scout.X=250;
        Check(Map().Expeditions.Count==0&&Map().FireSignals.Count==0,"gunfire does not grant unlimited range");
        scout.X=300;
        f.Now=Epoch+6049;
        f.RevealFire(battle,Epoch,attacker:a,defender:d);
        Check(Map().Expeditions.Single().Seat==33&&Map().FireSignals.Count==1,"new shot resets timer, polling does not");
        var restored=Reload(f);
        restored.Now=f.Now=Epoch+6050;
        Check(Map().Expeditions.Count==0&&Map().FireSignals.Count==0&&restored.View("blue").Front.Expeditions.Count==0,
            "concealment restored exactly five seconds after final shot");
        scout.X=320;
        Check(Map().Expeditions.Count==3,"nearby scouts still see concealed troops");
        scout.X=796;scout.Y=192;a.Path[^1]=new(720,192);a.ExposedUntil=f.Now+5000;
        Check(WarCover.At(720,192)==WarCover.Forest&&!WarCover.ClearSight(796,192,720,192)&&
            !Map().Expeditions.Any(e=>e.Seat==33),"exposure cannot penetrate a ridge");
        var support=Squad(3,0);
        support.X=360;support.Y=300;support.Phase=2;support.AidStart=Epoch;support.AidSeat=a.Seat;
        red.Columns=new(){new WarColumn{Run=support}};
        battle.Actors=new(){new WarActor{Kind=0,Support=red.Seat+1,LastShot=121}};
        f.RevealFire(battle,Epoch,attacker:a);
        Check(privateRun.ExposedUntil<=f.Now&&support.ExposedUntil==f.Now+5000,
            "public support fire exposes only the actual dispatch column");

        foreach(bool enemy in new[]{true,false})
        {
            var b=new WarCombat{Mission=14,Duel=true,Limit=45,FieldCell=WarCover.Battlefield(340,300)};
            b.Actors.Add(new WarActor{Id=1,Kind=2,Order=1,Enemy=enemy,X=17,Y=10,Hp=500,MaxHp=500,Ready=2});
            b.Actors.Add(new WarActor{Id=2,Kind=2,Order=1,Enemy=!enemy,X=6,Y=10,Hp=500,MaxHp=500});
            b.Step();
            Check(b.Shots.Count==0,"concealed battery cannot be targeted at distance");
            // Approach the hidden battery to trigger its first shot, then pull
            // back beyond detection distance while its muzzle flash is visible.
            b.Actors[1].X=7;
            b.Step();
            Check(b.Shots.Count==2&&b.Actors[0].ExposedUntil==102,"actual shot reveals battery to opposing AI");
            b.Actors[1].X=6;
            b=Reload(b);b.Actors[0].Ready=1000;b.Actors[1].Ready=102;
            while(b.Ticks<102)b.Step();
            Check(b.Actors[1].Shots==1&&b.Actors[1].Target==0,"AI loses target after ceasefire");
        }
    }

    static void ForestAmbush()
    {
        foreach(bool enemy in new[]{false,true})
        {
            var b=new WarCombat{Mission=14,Duel=true,Limit=45,Seed=1,FieldCell=WarCover.Battlefield(340,300)};
            b.Actors.Add(new WarActor{Id=1,Kind=2,Order=1,Enemy=enemy,X=17,Y=10,Hp=700,MaxHp=700});
            b.Actors.Add(new WarActor{Id=2,Kind=1,Order=1,Enemy=!enemy,X=6,Y=10,Hp=700,MaxHp=700});
            for(int i=0;i<80;i++)b.Step();
            Check(b.Actors[0].Ambushing&&b.Actors[0].Shots==0,"hold forest instead of firing at distant enemy");
            b=Reload(b);
            var gun=b.Actors[0];var tank=b.Actors[1];
            tank.X=7;
            b.Step();
            Check(gun.AmbushTick==81&&!gun.Ambushing&&b.Shots.Single().Damage==216,
                "close enemy triggers double damage on both sides");
            while(b.Ticks<180)b.Step();
            Check(gun.Shots==1,"ambush ceasefire lasts five seconds");
            b.Step();
            Check(gun.Shots==2&&b.Shots.Single().Damage==108,"nearby enemy prevents repeated double damage");
            tank.X=6;
            while(b.Ticks<281)b.Step();
            Check(gun.Ambushing&&gun.Shots==2,"rearm after concealment");
            tank.X=7;b.Step();
            Check(gun.Shots==3&&b.Shots.Single().Damage==216,"second approach triggers another ambush");

            b=Reload(b);gun=b.Actors[0];tank=b.Actors[1];
            gun.Order=0;tank.X=6;
            for(int i=0;i<161;i++)b.Step();
            Check(!gun.Ambushing&&gun.PassedForest,"advancing unit resumes mission without a permanent standoff");
        }

        // Opposing columns meet on the forest boundary at x=338 (west open, east wooded).
        var f=Front();
        var west=Patrol(f,0,false,2,1);var east=Patrol(f,32,true,2,1);
        west.Path=new(){new(306,300),new(370,300)};
        east.Path=new(){new(370,300),new(306,300)};
        var offline=Reload(f);
        f.Advance(f.Now+BridgeTravel/2);
        var record=west.Record??east.Record;
        Check(record!=null&&record.ForestSides==(east.ContactDefender?2:1),"only wooded approach gains surprise");
        var replay=Reload(record).Replay().Battle;
        Check(replay.Actors.All(a=>a.ForestApproach==(a.Enemy==east.ContactDefender)),"approach survives replay");
        Finish(replay);
        Check(replay.Actors.Any(a=>a.Enemy==east.ContactDefender&&a.AmbushTick>0),"marching forest column launches ambush");
        long end=record.Start+replay.Ticks*50L;
        f.Advance(end+1);offline.Advance(end+1);
        Check(JsonSerializer.Serialize(f.Expeditions,WarGateway.Format)==JsonSerializer.Serialize(offline.Expeditions,WarGateway.Format),
            "same ambush result in live and offline play");
    }

    static void RidgeFire()
    {
        // A one-sample spur at (752,212) between two open positions.
        int field=WarCover.Battlefield(752,212);
        Check(field!=0&&!WarCover.ClearSight(744,212,760,212),"ridge fire fixture");
        foreach(bool defender in new[]{false,true})
        {
            WarCombat Fixture(int kind,bool spotted)
            {
                var b=new WarCombat{Mission=14,Duel=true,Limit=45,FieldCell=field};
                void Add(int k,bool side,int x,int y)
                {
                    int id=b.Actors.Count+1;
                    b.Actors.Add(new WarActor{Id=id,UnitId=id,Kind=k,Enemy=side,Order=1,
                        X=x,Y=y,HomeX=x,HomeY=y,Hp=500,MaxHp=500,Ready=id==1?0:1000});
                }
                Add(kind,defender,10,10);
                Add(1,!defender,14,10);
                if(spotted)Add(0,defender,14,13);
                return b;
            }
            var direct=Fixture(1,true);
            direct.Step();
            Check(direct.Actors[0].Shots==0&&direct.Actors[0].Target==0&&direct.Shots.Count==0,
                "tank cannot fire through ridge even with observer");
            direct.Actors[0].X=12;
            direct.Step();
            Check(direct.Actors[0].Shots==1&&!direct.Shots[0].Arc,"tank can fire from crest");
            var gun=Fixture(2,false);
            gun.Step();
            Check(gun.Actors[0].Shots==0,"no blind artillery fire");
            gun=Fixture(2,true);
            gun.Step();
            Check(gun.Shots.Count==1&&gun.Shots[0].Arc&&gun.Shots[0].Target==2,"allied scout directs artillery");
            gun=Reload(gun);
            gun.Actors[2].X=9;gun.Actors[2].Y=10;gun.Actors[0].Ready=0;
            gun.Step();
            Check(gun.Actors[0].Shots==1&&gun.Actors[0].Target==0,"spotter behind ridge loses sight after reload");
            gun.Actors[2].X=15;gun.Actors[2].Hp=0;
            gun.Step();
            Check(gun.Actors[0].Shots==1,"dead observer cannot direct fire");
            var aircraft=Fixture(2,true);
            aircraft.Actors[2].Kind=14;aircraft.Actors[2].X=9;
            aircraft.Step();
            Check(aircraft.Actors[0].Shots==1,"air observation over ridge");
        }
        var f=Front();
        var a=Patrol(f,0,false,4,1);var b=Patrol(f,32,true,4,2);
        a.Path=new(){new(720,212),new(784,212)};
        b.Path=new(){new(784,212),new(720,212)};
        f.Advance(f.Now+BridgeTravel/2);
        var record=a.Record??b.Record;
        Check(record?.FieldCell==field&&Reload(record).Replay().Battle.FieldCell==field,
            "march contact terrain survives replay");
    }

    static WarFront AlliedView(WarFront original,WarExpedition subject)
    {
        // Join a copy so the observer cannot affect the battle or seat allocation.
        var copy=Reload(original);
        int nation=copy.Seats[subject.Seat].Nation;
        var ally=copy.Profiles.FirstOrDefault(p=>copy.Seats[p.Company.Seat].Nation==nation);
        if(ally==null)Issue(copy,"field-observer","join",nation);
        return Reload(copy.View(ally?.Owner??"field-observer")).Front;
    }

    static WarCombat ObserveNpcFight(WarFront f,WarExpedition e)
    {
        const int ms=1000/WarCombat.Hz;
        long start=e.Start,end=e.End;
        Check(e.Phase==1&&start==f.Now&&e.Record?.Start==start&&e.Record.Ticks==0,
            "NPC tactical record begins at contact");
        var initial=Reload(e.Record);
        var deployment=initial.Replay();
        int primary=deployment.Battle.Deployed-initial.Aid.Where(a=>a.Tick==0&&!a.Defender).Sum(a=>a.Units.Count);
        Check(WarCombat.Validate(deployment)==null&&deployment.Mission==e.Mission&&
            primary<=e.Count&&primary>0,"valid NPC troop deployment");
        if(e.Target>=0)Check(deployment.Battle.Raid&&initial.Defenses.Any(b=>b.Kind==0)&&
            initial.Guards.Count>0,"NPC raid fights a command centre and its garrison");
        var direct=deployment.Battle;
        Finish(direct);
        Check(end-start==direct.Ticks*ms,"NPC battle duration follows the tactical objective");
        f.Advance(start+ms-1);
        Check(e.Record.Ticks==0,"no partial NPC step");
        f.Advance(start+ms);
        Check(e.Record.Ticks==1,"first NPC step after 50 ms");
        int half=direct.Ticks/2;
        f.Advance(start+half*ms+1);
        var publicView=AlliedView(f,e);
        var received=publicView.Expeditions.Single(x=>x.Seat==e.Seat);
        Check(publicView.Profiles.Count==0&&received.Record?.Start==start&&received.Record.Ticks==half,
            "spectator receives the active battle's clock and public deployment");
        var viewer=received.Record.Replay().Battle;
        received.Record.Watch(viewer,received.Record.Ticks);
        var expected=initial.Replay().Battle;
        for(int i=0;i<half;i++)expected.Step();
        Check(!viewer.Done&&viewer.Ticks==half&&
            JsonSerializer.Serialize(viewer,WarGateway.Format)==JsonSerializer.Serialize(expected,WarGateway.Format),
            "late spectator sees the same actors, shots and objectives");
        var resumed=Reload(f);
        resumed.TryUpgradeMap();
        f.Advance(end-1);
        Check(e.Phase==1&&e.Record.Ticks==direct.Ticks-1,"NPC battle pending until final tick");
        if(e.Site>=0)Check(f.Sites[e.Site].Attacker==e.Seat,"site held until tactical settlement");
        f.Advance(end);
        resumed.Advance(end);
        Check(JsonSerializer.Serialize(f,WarGateway.Format)==JsonSerializer.Serialize(resumed,WarGateway.Format),
            "NPC battle survives restart and exact-time settlement");
        var final=AlliedView(f,e).Expeditions.Single(x=>x.Seat==e.Seat);
        Check(final.Phase==2&&final.Record?.Ticks==direct.Ticks&&final.Won==direct.Win,
            "NPC victory and final public tick match tactical outcome");
        final.Record.Watch(viewer,final.Record.Ticks);
        Check(JsonSerializer.Serialize(viewer,WarGateway.Format)==JsonSerializer.Serialize(direct,WarGateway.Format),
            "continued spectator observes the same last shot and battle result");
        return direct;
    }

    static void NpcExpeditions()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"observer","join");
        f.Advance(Epoch+20000);
        var active=f.Expeditions;
        Check(active.Any(x=>x.Phase==0&&x.Mission==1&&x.Site>=0)&&
              active.Any(x=>x.Phase==0&&x.Mission==13&&x.Target>=0),"opening NPC assault and raid");
        Check(active.Select(x=>x.Seat).Distinct().Count()==active.Count,"one expedition per NPC");
        var snapshot=Reload(f.View("observer")).Front;
        var sight=new WarSight();
        sight.Refresh(f,f.Player(0),f.Now);
        Check(snapshot.Profiles.Count==0&&snapshot.Expeditions.Count==sight.Forces.Count&&
            snapshot.Expeditions.Count<active.Count,"only spotted routes without company ledgers");
        var longest=active.Where(x=>!x.NpcJoint&&x.Mission==13).MaxBy(x=>x.Distance());
        foreach(var x in active)
        {
            var home=f.Seats[x.Seat];
            if(x.NpcJoint)
                Check(WarRules.NpcAttackLeader(f,x) is { } leader&&x.Travel>0&&x.End<leader.End,
                    "joint attack travels to the rendezvous before its leader");
            else
            {
                Check(x.Travel is >=180000 and <=540000&&x.Travel%60000==0,"scaled NPC march slots");
                var player=Squad(x.Mission,x.Kind);
                player.Path=x.Path;player.Site=x.Site;player.Target=x.Target;
                var company=new WarCompany{Seat=x.Seat,Stage=2};
                player.Duration=WarRules.Travel(f,company,player)*1000L;
                Check(player.Duration<=x.Travel,"player keeps up with a regular NPC on the same route");
                if(x==longest)
                {
                    Check(player.Duration==x.Travel&&x.Travel==540000,"long raid shares the NPC travel cap");
                    player.Start=x.Start;player.End=x.Start+player.Duration;
                    long midpoint=x.Start+x.Travel/2;
                    WarRules.Position(player,midpoint);
                    var npc=x.Position(midpoint);
                    Check(Math.Abs(player.X-npc.X)<.01f&&Math.Abs(player.Y-npc.Y)<.01f,
                        "player and NPC move together on a long raid");
                }
            }
            Check(home.AI&&x.Path.Count>=2&&x.Count is >0 and <=8&&x.Start<x.End,"deployed NPC squad");
            if(x.Target>=0&&!x.NpcJoint)
                Check(f.Seats[x.Target].AI&&f.Seats[x.Target].Nation!=home.Nation&&home.Target==x.Target&&
                    f.Seats[x.Target].Defending==home.Id,"NPC raids lock only opposing NPC bases");
            var p=x.Sample(f.Now);
            if(!sight.Tracked(x.Seat))
            {
                Check(!snapshot.Expeditions.Any(e=>e.Seat==x.Seat)&&snapshot.Seats[x.Seat].Arrival==0,"hidden march");
                continue;
            }
            var seen=snapshot.Expeditions.Single(e=>e.Seat==x.Seat);
            Check(seen.End==x.End&&seen.Sample(snapshot.Now)==p,"snapshot and simulation agree on position");
        }
        foreach(int mission in new[]{1,13})
        {
            // Follow each type independently across a save and the exact clock boundaries.
            var copy=Reload(f);
            var leg=copy.Expeditions.First(e=>!e.NpcJoint&&e.Mission==mission&&e.Phase==0);
            int id=leg.Seat,sent=leg.Count;
            var home=copy.Seats[id];
            var site=mission==1?copy.Sites[leg.Site]:null;
            var baseTarget=mission==13?copy.Seats[leg.Target]:null;
            float x=site?.X??baseTarget.X,y=site?.Y??baseTarget.Y;
            WarExpedition Current()=>copy.Expeditions.Single(e=>e.Seat==id);
            static bool Near((float X,float Y,float Heading) p,float a,float b)=>
                Math.Abs(p.X-a)<.01f&&Math.Abs(p.Y-b)<.01f;
            var mid=leg.Sample((leg.Start+leg.End)/2);
            Check(Near(leg.Sample(leg.Start),home.X,home.Y)&&Near(leg.Sample(leg.End),x,y)&&
                !Near(mid,home.X,home.Y)&&!Near(mid,x,y)&&float.IsFinite(mid.Heading),"NPC marches from home to objective");
            copy.NextOrders=copy.End; // No later wave intercepts the subject of this arrival test.
            copy.Advance(leg.End);
            var fight=Current();
            Check(fight.Phase==1&&fight.End>copy.Now&&Near(fight.Sample(copy.Now),x,y),"engagement at destination");
            int defenders=baseTarget?.Strength??0,gold=home.Treasury;
            var result=ObserveNpcFight(copy,fight);
            var back=Current();
            int losses=result.Actors.Count(a=>!a.Enemy&&a.Support==0&&a.UnitId>0&&a.Kind>=0&&a.Hp==0);
            int deadGuards=result.Actors.Count(a=>a.Enemy&&a.Support==0&&a.Kind>=0&&a.Hp==0);
            Check(back.Phase==2&&back.Losses==losses&&back.Count==sent-losses&&
                Near(back.Sample(copy.Now),x,y)&&Near(back.Sample(back.End),home.X,home.Y),"survivors retrace the march");
            if(site!=null)
                Check(result.Win&&result.Capture==100&&site.Nation==home.Nation&&site.Attacker<0&&site.Taken==copy.Now&&site.Until>copy.Now&&
                    back.Reward>0&&home.Treasury==gold+back.Reward,"NPC occupation transfers ownership, grants protection and pays attackers");
            else
                Check(back.EnemyLosses==deadGuards&&baseTarget.Strength==defenders-deadGuards&&
                    baseTarget.Defending<0&&baseTarget.Shield>copy.Now&&home.Target<0,
                    "NPC raid applies garrison losses, releases both ends and shields the target");
            copy.Advance(back.End-1);
            int reserve=home.Strength;
            copy.Advance(back.End);
            Check(home.Strength==reserve+back.Count&&home.Arrival==0&&!copy.Expeditions.Any(e=>e.Seat==id),
                "surviving NPC units rejoin once");
        }

        var offline=Reload(f);
        long stop=Epoch+2*3600000;
        offline.Advance(stop);
        while(f.Now<stop)f.Advance(Math.Min(f.Now+17000,stop));
        Check(f.AiClaims.All(n=>n<=2)&&f.Sites.Any(s=>s.Nation>=0),"early territorial limits");
        Check(f.Seats[0].Defending<0&&f.Player(0).Gold==1200&&f.Player(0).Defense==null,"player base protected");
        Check(JsonSerializer.Serialize(f,WarGateway.Format)==JsonSerializer.Serialize(offline,WarGateway.Format),
            "NPC orders, ownership and losses agree after offline catch-up");
    }

    static void NpcContracts()
    {
        // Isolate a late-game wave, with enough recruits to field all three domains.
        foreach(int mission in new[]{2,3,5,6,7,8})
        {
            var f=WarFront.Create(Epoch);
            Issue(f,"observer","join");
            foreach(var s in f.Seats.Where(s=>s.AI))
            {
                s.Orders=mission<5?2:5;
                s.Level=mission<5?1:3;
                s.Strength=8;
                s.Treasury=2000;
            }
            f.NextEconomy=Epoch+1800000;
            if(mission==8)f.NextOrders+=150000;
            f.Advance(f.NextOrders);
            var trip=f.Expeditions.First(e=>e.Mission==mission&&e.Site<0);
            int sent=trip.Count;
            f.Advance(trip.End);
            var battle=ObserveNpcFight(f,trip);
            Check(trip.Count==sent-battle.Actors.Count(a=>!a.Enemy&&a.Kind>=0&&a.UnitId>0&&a.Hp==0),
                "NPC contract losses exclude scripted convoy and undeployed troops "+mission);
        }
    }

    static void NpcReinforcement()
    {
        var f=WarFront.Create(Epoch);
        f.Sites[0].Nation=0;
        f.NextOrders+=150000;
        f.Advance(f.NextOrders);
        var supply=f.Expeditions.Single(e=>e.Mission==3&&e.Site==0);
        f.NextOrders=f.End;
        int sent=supply.Count;
        f.Advance(supply.End+1000);
        Check(supply.Phase==1&&supply.Record==null,"friendly unloading has no battle to spectate");
        f.Advance(supply.End);
        Check(supply.Phase==2&&supply.Losses==0&&supply.Count==sent-1&&f.Sites[0].Garrison==1,
            "friendly delivery reinforces the outpost without combat losses");
    }

    static void NpcInterception(bool inBattle)
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"watch","join");
        // Start at the first contested border, with the observer's nation in control.
        f.NextOrders=f.NextEconomy=Epoch+4*WarFront.DayMs;
        foreach(var site in f.Sites.Take(21))site.Nation=0;
        f.Advance(f.NextOrders);
        var attack=f.Expeditions.First(e=>!e.NpcJoint&&e.Mission==1&&e.Site>=0);
        var allies=Coalition(f,attack);
        int id=attack.Seat;
        var spot=f.Sites[attack.Site];
        if(inBattle)
        {
            f.Advance(attack.End+1000);
            Check(attack.Record?.Ticks==WarCombat.Hz,"NPC battle visible until a player takes over");
        }
        Check(f.Reserve(0,spot.Id)==null&&spot.Counter==id,"player can defend against an NPC offensive");
        Check(allies.Any(x=>x.ReliefDefender)&&allies.Any(x=>!x.ReliefDefender)&&
            allies.All(x=>x.Phase==2&&!x.AssaultWaiting&&x.Losses==0),
            "private interception releases the supporting companies without a second settlement");
        f.Advance(attack.End+30000);
        Check(spot.Nation==0&&spot.Attacker==0&&spot.Counter==id&&attack.Phase==1&&attack.Record==null,
            "AI does not resolve a player defense independently");
        var defense=WarCombat.Start(Squad(3,0,0,0,0,1,2));
        Finish(defense);
        int guardLosses=Math.Min(attack.Count,defense.Actors.Count(a=>a.Enemy&&a.Kind>=0&&a.Hp<=0));
        f.Player(0).Run=new WarRun{Site=spot.Id,Mission=3,Won=defense.Win,Battle=defense};
        f.Release(0);
        f.Player(0).Run=null;
        var back=f.Expeditions.Single(e=>e.Seat==id);
        Check(back.Phase==2&&!back.Won&&spot.Attacker<0&&spot.Counter<0&&back.Losses==guardLosses&&back.Record==null,
            "only player defense determines losses and its deployment stays private");
        f.Advance(back.End);
        Check(spot.Nation==0&&spot.Version==0,"no second AI settlement after interception");
    }

    static WarCompany Volunteers(WarFront f,string owner,int nation,params int[] kinds)
    {
        Issue(f,owner,"join",nation);
        var company=f.Profiles.Single(x=>x.Owner==owner).Company;
        // A real seat 0 owns unit IDs that overlap ordinary NPC squad IDs.
        foreach(int kind in kinds)company.Units.Add(new WarUnit{Id=company.Next(),Kind=kind});
        return company;
    }

    // Successful reinforcements need a base close enough to beat the combat deadline.
    static void NearFight(WarFront f,WarCompany c,WarExpedition e,int offset=25)
    {
        var p=e.Position(f.Now);
        f.Seats[c.Seat].X=p.X+offset;
        f.Seats[c.Seat].Y=p.Y;
    }

    static WarCommand Aid(WarExpedition e,params int[] ids)=>
        new(){Op="aid",A=e.Seat,Text=e.Start.ToString(),Ids=ids};

    static (WarFront Front,WarCompany Player,WarExpedition Call) AttackCall(int mission)
    {
        var f=WarFront.Create(Epoch);
        var c=Volunteers(f,"respond",0,0,1,2,0,0);
        var other=Volunteers(f,"second",0,0);
        var enemy=Volunteers(f,"foreign",1,0);
        c.Stage=other.Stage=enemy.Stage=2;
        f.Advance(f.NextOrders);
        f.NextOrders=f.End;
        // Keep the genuine initial deployments, but isolate the destination
        // battles from chance encounters during the travel-time assertions.
        foreach(var x in f.Expeditions)x.ClearUntil=f.End;
        var e=f.Expeditions.Single(x=>x.CallId>0&&x.Mission==mission&&f.Seats[x.Seat].Nation==0);
        Check(e.CallId>0&&e.Phase==0&&WarRules.HasAttackCall(f,c,e)&&
            WarRules.AttackCallError(f,c,e,2)==null,"NPC invites allies when launching an attack");
        return(f,c,e);
    }

    static WarCommand Answer(WarExpedition e,int slot,params int[] ids)=>
        new(){Op="answerCall",A=e.Seat,Column=slot,Text=e.CallId.ToString(),Ids=ids};

    static WarExpedition[] Coalition(WarFront f,WarExpedition leader)=>
        f.Expeditions.Where(x=>x.NpcJoint&&x.ReliefFor==leader.Seat&&x.NpcAssaultId==leader.CallId).ToArray();

    static void NpcCoalitionMarch()
    {
        var (f,c,e)=AttackCall(1);
        var site=f.Sites[e.Site];
        var allies=Coalition(f,e);
        long arrival=e.End;
        int version=site.Version;
        var spare=f.Seats.First(s=>s.AI&&s.Arrival==0&&s.Defending<0&&s.Nation==0);
        var leaders=f.Expeditions.Where(x=>x.CallId>0).ToArray();
        Check(leaders.Length==6&&leaders.All(x=>WarRules.NpcAttackAllies(f,x)==2&&
                x.DefenseCall==(x.Target>=0)&&WarRules.NpcDefenseAllies(f,x)==(x.Target>=0?2:0))&&
            f.Expeditions.Select(x=>x.Seat).Distinct().Count()==f.Expeditions.Count,
            "all three nations independently muster for the post and raid without double-booking a company");
        foreach(var member in f.Expeditions.Where(x=>x.NpcJoint))
        {
            var lead=WarRules.NpcAttackLeader(f,member);
            var home=f.Seats[member.Seat];
            Check(lead!=null&&member.JointAttack&&member.CallId==0&&member.ReliefFor==lead.Seat&&
                member.NpcAssaultId==lead.CallId&&member.Mission==lead.Mission&&
                member.Site==lead.Site&&member.Target==lead.Target&&
                home.Nation==f.Seats[member.ReliefDefender?lead.Target:lead.Seat].Nation&&
                home.AI&&home.Arrival==member.End&&member.End<lead.End&&member.Start==f.Now&&
                member.Path[0].X==home.X&&member.Path[0].Y==home.Y&&
                member.Path[^1].X==lead.Path[^1].X&&member.Path[^1].Y==lead.Path[^1].Y&&
                home.Strength+member.Count==spare.Strength&&member.Count==2&&home.Treasury==spare.Treasury-20&&
                !WarRules.HasJointCall(f,c,member),"only the allied leader owns the invitation and target");
        }
        var packet=Reload(f.View("respond"));
        var calls=packet.Front.Expeditions.Where(x=>WarRules.HasAttackCall(packet.Front,packet.Company,x)).ToArray();
        Check(calls.Length==2&&calls.All(x=>WarRules.NpcAttackAllies(packet.Front,x)==2)&&
            packet.Front.Expeditions.Where(x=>x.NpcJoint&&x.ReliefFor==e.Seat)
                .All(x=>WarRules.NpcAttackLeader(packet.Front,x)?.Seat==e.Seat),
            "allied snapshot offers one player slot per objective and resolves each wing to its caller");
        var offline=Reload(f);
        f.Advance(f.Now+allies.Min(x=>x.Travel)/2);
        Check(allies.All(x=>x.Phase==0&&x.Progress(f.Now) is >0 and <1),"real NPC marches precede combat");
        f.Advance(arrival-1);
        Check(allies.All(x=>x.Phase==1&&x.AssaultWaiting&&x.Record==null&&x.Battle==null)&&
            e.Phase==0&&site.Version==version&&site.Attacker==e.Seat,"early arrivals stage without seizing the site");
        var staged=Reload(f);
        f.Advance(arrival);
        Check(e.Battle.Ticks==0&&e.Record.Aid.Count==2&&WarRules.HasAttackCall(f,c,e)&&
            allies.All(x=>!x.AssaultWaiting&&x.ReliefStart==e.Start&&x.Phase==1&&
                e.Record.Aid.Single(a=>a.Seat==x.Seat) is {Npc:true,Tick:0,Defender:false}&&
                e.Battle.Actors.Count(a=>a.NpcRelief&&a.Support==x.Seat+1&&!a.Enemy)==x.Count),
            "one tactical arena receives both AI columns and still accepts the player");
        var battle=e.Battle;
        f.Advance(e.End);
        Check(e.Won&&battle.Done&&site.Version==version+1&&site.Nation==0&&site.Attacker<0&&
            WarRules.NpcAttackAllies(f,e)==0&&allies.All(x=>x.Phase==2&&x.Won==e.Won&&x.Reward==0&&
                x.Losses==battle.Actors.Count(a=>a.Support==x.Seat+1&&a.Hp==0)&&x.Count+x.Losses==2),
            "one capture and separate casualty ledgers for returning NPCs");
        long stop=f.Now+e.Travel+1000;
        foreach(var world in new[]{f,staged,offline})
        {
            world.Advance(stop);
            Check(world.Sites[e.Site].Version==version+1&&world.Sites[e.Site].Nation==0&&
                allies.All(x=>world.Seats[x.Seat].Arrival==0&&world.Seats[x.Seat].Strength==spare.Strength-x.Losses&&
                    world.Seats[x.Seat].Treasury==spare.Treasury-20),
                "live, restored and offline columns return surviving troops only once");
        }
    }

    static void NpcCoalitionRaid()
    {
        // Only one capable ally in this NPC-only front. Other candidates
        // cannot abandon their last defender or spend gold they do not own.
        var f=WarFront.Create(Epoch);
        f.NextEconomy=f.End;
        f.Seats[18].Strength=6;f.Seats[54].Strength=3;
        f.Seats[4].Strength=1;f.Seats[5].Strength=3;f.Seats[5].Treasury=19;
        f.Seats[6].Strength=2;f.Seats[6].Treasury=20;
        f.Advance(f.NextOrders);
        f.NextOrders=f.End;
        var lead=f.Expeditions.Single(x=>x.CallId>0);
        var ally=Coalition(f,lead).Single();
        var target=f.Seats[lead.Target];
        Check(lead.DefenseCall&&WarRules.NpcDefenseAllies(f,lead)==0&&
            ally.Seat==6&&ally.Count==1&&f.Seats[6].Strength==1&&f.Seats[6].Treasury==0&&
            f.Seats[4].Arrival==0&&f.Seats[5].Arrival==0&&target.Defending==lead.Seat&&
            f.Seats[6].Target<0&&ally.Target==target.Id,"only eligible AI joins and the leader owns the base lock");
        var offline=Reload(f);
        f.Advance(lead.End);
        var battle=lead.Battle;
        Check(battle.Raid&&battle.AidCount==1&&lead.Record.Aid.Single().Seat==ally.Seat&&
            battle.Actors.Single(a=>a.Support==ally.Seat+1).NpcRelief,"single allied fighter joins the real siege");
        var resumed=Reload(f);
        f.Advance(lead.End);
        int survived=battle.SupportHealth(ally.Seat,0)>0?1:0;
        Check(ally.Phase==2&&ally.Count==survived&&ally.Losses==1-survived&&ally.Won==battle.Win&&
            lead.Won==battle.Win&&target.Defending<0&&target.Shield>f.Now&&target.Strength==3-lead.EnemyLosses,
            "one garrison and one allied casualty settlement for the NPC-only raid");
        long stop=f.Now+lead.Travel+1000;
        foreach(var world in new[]{f,resumed,offline})
        {
            world.Advance(stop);
            Check(world.Expeditions.Count==0&&world.Seats[6].Strength==1+survived&&
                JsonSerializer.Serialize(world.Seats,WarGateway.Format)==JsonSerializer.Serialize(f.Seats,WarGateway.Format),
                "skipped raids and battle restores preserve the exact NPC losses, treasury and protection");
        }
    }

    static void NpcCoalitionInterrupted()
    {
        var (f,c,lead)=AttackCall(1);
        var allies=Coalition(f,lead);
        var site=f.Sites[lead.Site];
        int version=site.Version;
        Check(f.Order("respond",Answer(lead,0,c.Units[0].Id))==null,"player accepts before the ambush");
        // Force a losing encounter for the actual caller. The other
        // expeditions in this fixture remain isolated from road contacts.
        int enemy=f.Seats.First(s=>s.AI&&s.Nation==1&&s.Arrival==0&&s.Defending<0).Id;
        lead.ClearUntil=0;lead.Path=Bridge(f,false);lead.Count=1;lead.Kind=0;
        lead.Travel=BridgeTravel;lead.End=f.Seats[lead.Seat].Arrival=f.Now+BridgeTravel;
        Patrol(f,enemy,true,6,1);
        var saved=Reload(f);
        f.Advance(f.Now+BridgeTravel/2);
        Check(lead.ContactWith>0&&lead.Record.Mission==14&&lead.Record.Aid.Count==0&&
            c.Run.Deployed==0&&allies.All(x=>x.Phase==0),"neither AI nor player reinforcements enter the wrong fight");
        f.Advance(lead.End);
        Check(lead.Phase==2&&site.Attacker<0&&allies.All(x=>x.Phase==2&&x.Losses==0&&!x.AssaultWaiting),
            "leader defeat cancels the original assault and recalls all volunteers");
        long stop=f.Now+600000;
        foreach(var world in new[]{f,saved})
        {
            world.Advance(stop);
            Check(world.Sites[lead.Site].Version==version&&world.Player(c.Seat).Run is {Phase:4,Deployed:0,Pay:0}&&
                allies.All(x=>world.Seats[x.Seat].Arrival==0&&world.Seats[x.Seat].Strength==6),
                "a failed rendezvous cannot award a capture, payout or losses on the way home");
        }
    }

    static WarCommand HomeOrder(WarExpedition raid,string op,int column=0)=>
        new(){Op=op,A=raid.Seat,Text=raid.CallId.ToString(),Column=column};

    static WarFront PrepareHomeRaid()
    {
        var w=WarFront.Create(Epoch);
        var c=Volunteers(w,"haven",0,0,1,0,2,0,1);
        c.Stage=2;c.Buildings[0].Level=2;w.Seats[c.Seat].Shield=0;
        // The guard and the reserve are distinct from both marching columns.
        Issue(w,"haven","guard",c.Units[4].Id);
        for(int i=0;i<2;i++)
        {
            var order=ColumnMarch(i,i==0?0:3,c.Units[i*2].Id,c.Units[i*2+1].Id);
            Check(w.Order("haven",order)==null,"deploy a home defense candidate");
            c.RunAt(i).ClearUntil=w.End;
        }
        return w;
    }

    static (WarFront World,WarCompany Owner,WarExpedition Raid) HomeFront()
    {
        var w=PrepareHomeRaid();
        var c=w.Player(0);
        w.Advance(w.NextOrders);w.NextOrders=w.End;
        foreach(var e in w.Expeditions)e.ClearUntil=w.End;
        var lead=WarRules.HomeRaid(w,c);
        Check(lead is {HomeRaid:true,Phase:0,Mission:13}&&lead.Target==c.Seat&&lead.CallId>0&&
            w.Seats[lead.Seat].Nation!=0&&w.Seats[lead.Seat].Target==c.Seat&&
            w.Seats[c.Seat].Defending==lead.Seat&&!w.Seats[c.Seat].Pvp&&
            WarRules.NpcAttackAllies(w,lead)>0&&WarRules.NpcDefenseAllies(w,lead)==0,
            "one enemy coalition attacks an eligible player without automatically spending the defense call");
        return(w,c,lead);
    }

    static void HomeRaidAutoSettings()
    {
        var initial=PrepareHomeRaid();
        Check(initial.Order("haven",new WarCommand{Op="homeAuto",A=2,B=1})!=null&&
            initial.Order("haven",new WarCommand{Op="homeAuto",A=0,B=2})!=null&&
            !initial.Player(0).AutoHomeSupport&&!initial.Player(0).AutoHomeRecall,
            "automatic defense defaults off and rejects unknown settings and values");
        foreach(var (support,recall) in new[]{(true,false),(false,true),(true,true)})
        {
            var w=Reload(initial);
            if(support)Issue(w,"haven","homeAuto",0,1);
            if(recall)Issue(w,"haven","homeAuto",1,1);
            w=Reload(w);
            var c=w.Player(0);
            Check(c.AutoHomeSupport==support&&c.AutoHomeRecall==recall&&c.Run.Phase==0&&c.RunAt(1).Phase==0,
                "saved settings leave peaceful deployments intact");
            w.Advance(w.NextOrders);
            var raid=WarRules.HomeRaid(w,c);
            Check(raid!=null&&raid.HomeSupport==support&&WarRules.NpcDefenseAllies(w,raid)==(support?2:0),
                "automatic support dispatch is independent of recalling troops");
            for(int i=0;i<2;i++)
            {
                var r=c.RunAt(i);
                Check(recall?r.Phase==3&&r.HomeCallId==raid.CallId&&r.HomeRaider==raid.Seat:
                    r.Phase==0&&r.HomeCallId==0,"only enabled recall redirects each marching column");
            }
            if(!support||!recall)continue;
            w.NextOrders=w.End;
            foreach(var e in w.Expeditions)e.ClearUntil=w.End;
            w.Advance(raid.End);
            var waves=c.Defense.Aid.Where(a=>a.Defender).ToArray();
            Check(waves.Count(a=>a.Npc)==2&&waves.Where(a=>!a.Npc).Select(a=>a.Column).Order().SequenceEqual(new[]{0,1})&&
                waves.All(a=>a.Tick==0),"automatic responders arrive and join the same home battle once");
        }
    }

    static void HomeRaidAutoToggle()
    {
        var (w,c,e)=HomeFront();
        c.Units[5].Kind=0;
        Check(w.Order("haven",ColumnMarch(2,9,c.Units[5].Id))==null,"send the reserve on a practice mission");
        c.Run.End=w.Now+5000;c.Run.Duration=c.Run.End-c.Run.Start;
        w.Advance(c.Run.End);
        Fight(w,"haven",c.Run);
        Issue(w,"haven","homeAuto",1,1);
        Check(!e.HomeSupport&&c.Run.Phase==2&&c.Run.HomeCallId==e.CallId&&
            c.RunAt(1).Phase==3&&c.RunAt(1).HomeCallId==e.CallId&&c.RunAt(2).HomeCallId==0,
            "mid-raid recall queues active fighters, turns back marchers and skips practice");
        long back=c.RunAt(1).End;
        Issue(w,"haven","homeAuto",0,1);
        Check(e.HomeSupport&&WarRules.NpcDefenseAllies(w,e)==2,"enabling support responds to the current alarm");
        for(int enabled=0;enabled<=1;enabled++)
        {
            Issue(w,"haven","homeAuto",0,enabled);
            Issue(w,"haven","homeAuto",1,enabled);
            Check(c.AutoHomeSupport==(enabled==1)&&c.AutoHomeRecall==(enabled==1)&&
                e.HomeSupport&&WarRules.NpcDefenseAllies(w,e)==2&&c.Run.HomeCallId==e.CallId&&
                c.RunAt(1).End==back&&c.RunAt(1).HomeCallId==e.CallId,
                "changing preferences cannot withdraw or duplicate a response in progress");
        }
        w.Advance(e.End);
        int gold=c.Gold;
        w.Advance(e.End);
        Check(c.Sortie.Ticks>0&&c.Run.Phase==4&&c.Gold==gold,
            "a queued return after completing the contract never starts or pays that contract again");
    }

    static void HomeRaidAutoRetry()
    {
        var (w,c,raid)=HomeFront();
        foreach(var s in w.Seats.Where(s=>s.AI&&s.Nation==0))s.Treasury=0;
        var ally=w.Seats.First(s=>s.Nation==0&&s.AI&&s.Arrival==0&&s.Defending<0&&s.Target<0&&s.Site<0);
        ally.Treasury=20;
        var patrol=Patrol(w,ally.Id,true,2,0,2000);
        patrol.Phase=2;patrol.ClearUntil=w.End;
        Issue(w,"haven","homeAuto",0,1);Issue(w,"haven","homeAuto",1,1);
        Check(!raid.HomeSupport&&w.Order("haven",ColumnMarch(2,0,c.Units[5].Id))==null,
            "a pending call allows later manual sorties");
        var disabled=Reload(w);
        Issue(disabled,"haven","homeAuto",0,0);
        disabled.Advance(patrol.End);
        Check(!WarRules.HomeRaid(disabled,disabled.Player(0)).HomeSupport,
            "turning off pending requests suppresses retries");
        w.Advance(patrol.End);
        Check(raid.HomeSupport&&WarRules.NpcDefenseAllies(w,raid)==1&&ally.Treasury==0&&
            c.RunAt(2).Phase==0&&c.RunAt(2).HomeCallId==0,
            "a free ally answers once without recalling new player orders");
    }

    static WarCommand ColumnRecall(int slot,int value)=>new(){Op="homeAutoColumn",Column=slot,A=value};

    static void CheckHomeRedeployment(WarCompany c,int slot,int mission,int[] ids,WarCombat arena)
    {
        var r=c.RunAt(slot);
        var survivors=ids.Select((id,i)=>(id,hp:arena.SupportHealth(c.Seat,i,slot))).Where(x=>x.hp>0).ToArray();
        Check(r.HomeCallId==0&&!r.HomeFighting&&!r.HomeWaiting&&
            ids.All(id=>c.Units.Count(u=>u.Id==id)==(survivors.Any(x=>x.id==id)?1:0)),
            "a defense settles the roster once, before resuming slot "+slot);
        if(survivors.Length==0)
        {
            Check(r.Phase==4&&r.Squad.Count==0,"a wiped column remains home");
            return;
        }
        Check(r.Phase==0&&r.Mission==mission&&r.Safe&&r.End>r.Start&&!r.Retreat&&
            r.Squad.Select(u=>(u.Id,u.Health)).SequenceEqual(survivors)&&
            r.Squad.All(u=>WarRules.Away(c,u.Id)),
            "survivors resume the same safe mission with their actual health in slot "+slot);
    }

    static void HomeRaidResume()
    {
        var (w,c,raid)=HomeFront();
        c.Units[5].Ready=w.End; // Exercise the no-ready-reserve path.
        var ids=Enumerable.Range(0,2).Select(i=>c.RunAt(i).Squad.Select(u=>u.Id).ToArray()).ToArray();
        int gold=c.Gold,pay=c.Run.Pay;
        Issue(w,"haven","homeAuto",0,1);
        c.Run.End=w.Now+5000;c.Run.Duration=c.Run.End-c.Run.Start;
        w.Advance(c.Run.End);
        Check(c.Run.Phase==1&&c.RunAt(1).Phase==0,"one column deploying, another marching");
        Issue(w,"haven","homeAuto",1,1);
        var saved=Reload(w);
        w.Advance(raid.End);
        var arena=raid.Battle;
        long finish=raid.End;
        var fighting=Reload(w);
        // Exercise a total loss independently of how combat balance changes.
        var wiped=Reload(w);
        wiped.Advance(w.Now+50);
        var doomed=WarRules.HomeRaid(wiped,wiped.Player(0)).Battle.Actors
            .Where(a=>a.Support==1&&a.SupportColumn==1).ToArray();
        Check(doomed.Length==ids[1].Length,"the second column is deployed in the defense");
        foreach(var actor in doomed)actor.Hp=0;
        wiped.Advance(finish+300000);
        Check(wiped.Player(0).RunAt(1) is {Phase:4,Squad.Count:0}&&
            wiped.Player(0).Units.All(u=>!ids[1].Contains(u.Id)),"a wiped column without eligible reserves stays home");
        foreach(var world in new[]{w,saved,fighting})
        {
            world.Advance(finish);
            var owner=world.Player(0);
            CheckHomeRedeployment(owner,0,0,ids[0],arena);
            CheckHomeRedeployment(owner,1,3,ids[1],arena);
            var resumed=Enumerable.Range(0,2).Where(i=>owner.RunAt(i).Phase==0).ToArray();
            Check(resumed.Length>0&&resumed.Select(owner.RunAt).All(r=>r.Start==finish&&r.Path.Count>1&&
                r.X==world.Seats[0].X&&r.Y==world.Seats[0].Y)&&owner.Gold==gold&&
                (owner.Run.Phase==4||owner.Run.Pay==pay),
                "saved returns and battles relaunch from the base at settlement without paying early");
            var restored=Reload(world);
            restored.Advance(finish+1000);
            Check(resumed.All(i=>restored.Player(0).RunAt(i).End==owner.RunAt(i).End),
                "restoring a resumed company cannot restart the march a second time");
        }
        // Complete an actual resumed contract. The defense itself must not
        // have paid this contract or left a standing order to repeat it.
        int slot=c.Run.Phase==0?0:1;
        var task=c.RunAt(slot);
        int offer=task.Pay+task.Bonus;
        task.ClearUntil=w.End;
        w.Advance(task.End);
        Check(task.Phase==1&&w.Order("haven",new WarCommand{Op="fight",Column=slot,
            Ids=task.Squad.SelectMany(u=>new[]{u.Slot,u.Order}).ToArray()})==null,
            "form up at the original objective after automatic redeployment");
        w.Advance(w.Now+task.Duration+300000);
        Check(task.Phase==4&&c.RunAt(slot)==task&&c.Gold==gold+(task.Won?offer:0)&&
            task.Dead.Count+task.Squad.Count==ids[slot].Length&&task.Squad.All(u=>!WarRules.Away(c,u.Id)),
            "a redeployed mission pays once and brings back only its remaining survivors");
        var settled=Reload(w);
        settled.Advance(settled.Now+60000);
        Check(settled.Player(0).Gold==c.Gold&&settled.Player(0).RunAt(slot).Phase==4,
            "a settled contract does not pay or dispatch again");
    }

    static void HomeRaidReserves()
    {
        var (w,c,raid)=HomeFront();
        int gold=c.Gold;
        var tank=c.Units[5];
        tank.XP=7;
        var guard=c.Units[4];
        WarUnit Add(int kind)
        {
            var unit=new WarUnit{Id=c.Next(),Kind=kind};
            c.Units.Add(unit);
            return unit;
        }
        var injured=Add(0);injured.Ready=w.End;
        var unavailable=Add(0);unavailable.Health=0;
        var traveling=Add(0);
        var spare=Add(0);
        var artillery=Add(2);
        var wrong=Add(9);
        Issue(w,"haven","homeAuto",1,1);
        Check(w.Order("haven",ColumnMarch(2,0,traveling.Id))==null,"keep a matching unit on an independent mission");
        var third=c.RunAt(2);
        third.ClearUntil=w.End;third.Duration=1200000;third.End=third.Start+third.Duration;
        var original=Enumerable.Range(0,2).Select(i=>c.RunAt(i).Squad.Select(u=>u.Id).ToArray()).ToArray();
        w.Advance(raid.End);
        long finish=raid.End;
        foreach(bool wipe in new[]{false,true})
        {
            var world=Reload(w);
            var owner=world.Player(c.Seat);
            var battle=WarRules.HomeRaid(world,owner);
            world.Advance(finish-1);
            // Fix only the final casualty rolls. Both waves have actually
            // arrived, fought and been reconstructed from the saved defense.
            var arena=battle.Battle;
            battle.Record.AdvanceTo(arena,int.MaxValue);
            var defenders=arena.Actors.Where(a=>a.Support==owner.Seat+1).ToArray();
            Check(defenders.Length==4,"both returning columns fought in the defense");
            foreach(var actor in defenders)
                actor.Hp=wipe||actor.Kind==0&&actor.SupportColumn==0?0:
                    actor.Kind==0?actor.MaxHp:actor.MaxHp/2;
            var garrison=arena.Actors.Single(a=>a.Support==0&&a.Enemy&&a.UnitId==guard.Id&&a.Kind==0);
            garrison.Hp=garrison.MaxHp;
            world.Advance(finish);
            var runs=new[]{owner.Run,owner.RunAt(1)};
            var sent=runs.SelectMany(r=>r.Squad).ToArray();
            Check(runs.All(r=>r.Phase==0&&r.Squad.Count<=2)&&sent.Length==(wipe?3:4)&&
                sent.Count(u=>u.Id==spare.Id&&u.Kind==0)==1&&sent.Select(u=>u.Id).Distinct().Count()==sent.Length&&
                owner.RunAt(2).Squad.Single().Id==traveling.Id&&owner.RunAt(2).End==third.End,
                "one ready infantry reserve fills at most one vacancy without redirecting a third column");
            if(!wipe)Check(runs[1].Squad.Any(u=>u.Id==original[1][0])&&runs[0].Squad.Any(u=>u.Id==spare.Id),
                "one column cannot take a healthy survivor from the other returning column");
            for(int i=0;i<2;i++)
            {
                var vehicle=runs[i].Squad.Single(u=>u.Kind==i+1);
                int expected=wipe?(i==0?tank.Id:artillery.Id):original[i][1];
                Check(vehicle.Id==expected&&vehicle.Health==(wipe?100:arena.SupportHealth(owner.Seat,1,i))&&
                    (!wipe||i!=0||vehicle.XP==tank.XP)&&runs[i].Dead.Count==(wipe?2:i==0?1:0)&&
                    runs[i].Dead.All(u=>original[i].Contains(u.Id)&&owner.Units.All(live=>live.Id!=u.Id)),
                    "only lost slots receive matching reserves and battle losses remain permanent");
            }
            Check(owner.Gold==gold&&new[]{injured,unavailable,guard,wrong}.All(u=>!WarRules.Away(owner,u.Id))&&
                owner.Units.Single(u=>u.Id==guard.Id).Guard,"no purchases or borrowing unready troops, guards or a different kind");
            var saved=Reload(world);
            saved.Advance(finish+1000);
            var restored=saved.Player(owner.Seat);
            Check(sent.All(u=>WarRules.Away(restored,u.Id)&&restored.Units.Count(live=>live.Id==u.Id)==1)&&
                Enumerable.Range(0,2).All(i=>restored.RunAt(i).Squad.Select(u=>u.Id).SequenceEqual(runs[i].Squad.Select(u=>u.Id))),
                "reloading a reinforced column preserves identities and cannot fill an empty slot twice");
        }

        // Continue a saved mission which already replaced an infantry loss.
        // Only the tank dies this time, with both types available at home.
        int previous=c.Next();
        c.Run.Dead.Add(new WarUnit{Id=previous,Kind=0,Health=0});
        c.Run.RefilledLossIds=new[]{previous};
        c.Run.Loss+=WarData.Prices[0];
        var repeated=Reload(w);
        var team=repeated.Player(c.Seat);
        repeated.Advance(finish-1);
        var siege=WarRules.HomeRaid(repeated,team);
        siege.Record.AdvanceTo(siege.Battle,int.MaxValue);
        foreach(var actor in siege.Battle.Actors.Where(a=>a.Support==team.Seat+1))
            actor.Hp=actor.Kind==1&&actor.SupportColumn==0?0:actor.MaxHp;
        repeated.Advance(finish);
        Check(team.Run.Phase==0&&team.Run.Squad.Count==2&&team.Run.Squad.Any(u=>u.Id==tank.Id)&&
            !WarRules.Away(team,spare.Id)&&team.Run.RefilledLossIds.SequenceEqual(new[]{previous,original[0][1]})&&
            team.Run.Loss==WarData.Prices[0]+WarData.Prices[1],
            "do not use a second infantry reserve for a previously filled vacancy");
    }

    static WarCommand RefillMode(int slot,int wait)=>new(){Op="homeRefillColumn",Column=slot,A=wait};

    static void HomeRaidRefillSettings()
    {
        var w=PrepareHomeRaid();
        var c=w.Player(0);
        var slots=Enumerable.Range(0,WarCompany.ColumnCount);
        var legacy=JsonSerializer.Deserialize<WarCompany>("{\"AutoHomeRecall\":true}",WarGateway.Format);
        Check(slots.All(c.AutoRefill)&&slots.All(legacy.AutoRefill),
            "new and pre-setting companies retain automatic production by default");
        Check(w.Order("haven",RefillMode(-1,0))!=null&&w.Order("haven",RefillMode(WarCompany.ColumnCount,0))!=null&&
            w.Order("haven",RefillMode(0,2))!=null&&w.Order("haven",RefillMode(1,-1))!=null&&slots.All(c.AutoRefill),
            "invalid settings cannot change the refill policy");
        long arrival=c.Run.End;
        Check(w.Order("haven",RefillMode(0,0))==null&&w.Order("haven",RefillMode(2,0))==null&&
            !slots.Any(c.AutoRecall)&&c.Run.End==arrival&&c.Run.Phase==0&&c.Jobs.Count==0,
            "preconfigure a marching column and an empty slot without issuing a recall");
        Issue(w,"haven","homeAuto",1,1);
        Issue(w,"haven","homeAuto",0,1);
        w=Reload(w);c=w.Player(0);
        Check(new[]{c,Reload(w.View("haven")).Company}.All(owner=>!owner.AutoRefill(0)&&owner.AutoRefill(1)&&
            !owner.AutoRefill(2)&&owner.AutoHomeSupport&&slots.All(owner.AutoRecall)),
            "the server and owning client retain per-column refill choices independently of recall and support");
        Check(w.Order("haven",RefillMode(0,1))==null&&c.AutoRefill(0)&&c.AutoRefill(1)&&!c.AutoRefill(2)&&
            slots.All(c.AutoRecall)&&c.AutoHomeSupport,"re-enable production in just the first column");
    }

    static void HomeRaidTraining()
    {
        var (w,c,raid)=HomeFront();
        int reserve=c.Units[5].Id;
        Issue(w,"haven","homeAuto",1,1);
        w.Advance(raid.End);
        long finish=raid.End;
        w.Advance(finish-1);
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=1,Level=1,X=5,Y=5});
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=2,Level=1,X=15,Y=5});
        c.Trained=6;
        Issue(w,"haven","train",1,1);
        var manual=c.Jobs.Single();
        int gold=c.Gold,price=WarData.Prices[0];
        c.Tickets=price+20;
        var poor=Reload(w);
        void Settle(WarFront front,bool keepGun=false)
        {
            front.Advance(finish-1);
            var owner=front.Player(0);
            var e=WarRules.HomeRaid(front,owner);
            var arena=e.Battle;
            e.Record.AdvanceTo(arena,int.MaxValue);
            var waves=arena.Actors.Where(a=>a.Support==owner.Seat+1).ToArray();
            Check(waves.Length==4,"two columns arrived before training is requested");
            foreach(var actor in waves)actor.Hp=keepGun&&actor.Kind==2?actor.MaxHp/2:0;
            front.Advance(finish);
        }
        var mixed=Reload(w);
        var team=mixed.Player(0);
        Check(mixed.Order("haven",RefillMode(0,0))==null&&team.Run.HomeFighting&&team.RunAt(1).HomeFighting,
            "change the refill policy while the defense is in progress");
        Settle(mixed);
        Check(team.Run is {Phase:0,Mission:0,WaitingRefill:false}&&team.Run.Start==finish&&
            team.Run.Squad.Single().Id==reserve&&WarRules.Away(team,reserve)&&team.RunAt(1).WaitingRefill&&
            team.Jobs.Count==3&&team.Jobs.Count(j=>j.RefillColumn==2)==2&&team.Gold==gold-WarData.Prices[2]&&
            team.Tickets==20,"dispatch the ready reserve immediately and pay only for the other column's shortages");
        var direct=Reload(w);
        var ready=direct.Player(0);
        int vehicle=ready.RunAt(1).Squad.Single(u=>u.Kind==2).Id;
        Check(direct.Order("haven",RefillMode(1,0))==null,"send the surviving vehicle without waiting");
        Settle(direct,true);
        Check(ready.Run.WaitingRefill&&ready.RunAt(1) is {Phase:0,Mission:3,WaitingRefill:false}&&
            ready.RunAt(1).Squad.Single() is {Health:>0 and <100} survivor&&survivor.Id==vehicle&&
            ready.Jobs.All(j=>j.RefillColumn!=2)&&ready.Gold==gold&&ready.Tickets==20,
            "immediate mode preserves surviving HP and never buys the missing infantry");
        Settle(w);
        var first=c.Jobs.Single(j=>j.RefillColumn==1);
        var second=c.Jobs.Single(j=>j.RefillColumn==2&&j.Kind==0);
        var gun=c.Jobs.Single(j=>j.RefillColumn==2&&j.Kind==2);
        int charged=price-20+WarData.Prices[2];
        Check(first.Kind==0&&first.End==finish+WarRules.TrainTime(w,c,0)*1000L&&
            second.End==0&&gun.End==0&&c.Jobs.Count==4&&manual.RefillColumn==0&&
            c.Gold==gold-charged&&c.Tickets==0,"charge normal prices and tickets for missing slots only");
        Check(c.Run.WaitingRefill&&c.RunAt(1).WaitingRefill&&c.Run.RefillReserveIds.SequenceEqual(new[]{reserve})&&
            WarRules.Away(c,reserve)&&w.Order("haven",ColumnMarch(2,0,reserve))!=null,
            "reserve tank belongs to the waiting column and cannot be drafted again");

        var release=Reload(w);
        var early=release.Player(0);
        var change=RefillMode(0,0);
        change.Text="refill:"+second.Id;
        Check(release.Order("haven",change)!=null&&early.Run.WaitingRefill&&early.AutoRefill(0)&&
            early.Tickets==0&&early.Jobs.Count==4,"a stale confirmation cannot release the current batch");
        change.Text="refill:"+first.Id;
        Check(release.Order("haven",change)==null&&early.Run.Phase==0&&
            early.Run.Squad.Single().Id==reserve&&early.RunAt(1).WaitingRefill&&
            early.Jobs.Single(j=>j.Id==manual.Id).End==manual.End&&early.Jobs.Single(j=>j.Id==second.Id).End>finish&&
            early.Jobs.All(j=>j.Id!=first.Id)&&early.Gold==gold-charged&&early.Tickets==price,
            "switching to immediate mode refunds only that column and advances the next training job");
        long due=early.Run.End;
        Check(release.Order("haven",RefillMode(0,0))==null&&release.Order("haven",RefillMode(0,1))==null&&
            early.Run.End==due&&early.Tickets==price&&early.Jobs.Count==3&&early.AutoRefill(0),
            "resending a policy or changing it for the next siege cannot restart the march or refund twice");

        var stop=Reload(w);
        var owner=stop.Player(0);
        Issue(stop,"haven","cancel",gun.Id);
        Check(owner.Run.WaitingRefill&&!owner.RunAt(1).WaitingRefill&&owner.Gold==gold&&owner.Tickets==20&&
            owner.Jobs.Count==2&&WarRules.Away(owner,reserve),"cancel only the selected refill batch and refund unused tickets");
        Check(stop.Order("haven",new WarCommand{Op="recall",Text="refill:"+gun.Id})!=null&&owner.Run.WaitingRefill&&
            stop.Order("haven",new WarCommand{Op="recall",Text="refill:"+first.Id})==null,
            "a delayed cancellation has to identify the current refill batch");
        Check(!owner.Run.WaitingRefill&&!WarRules.Away(owner,reserve)&&owner.Tickets==price+20&&
            owner.Jobs.Single().Id==manual.Id&&owner.Jobs.Single().End==manual.End,
            "stop waiting without cancelling or restarting personal production");

        var saved=Reload(w);
        var company=saved.Player(0);
        saved.Advance(first.End-1);
        Check(company.Run.WaitingRefill&&company.RunAt(1).WaitingRefill&&company.Gold==gold-charged,
            "no early departure or duplicate payment after restoring both queues");
        saved.Advance(first.End);
        Check(company.Run.Phase==0&&company.Run.Mission==0&&company.Run.Start==first.End&&
            company.Run.Squad.Select(u=>u.Id).Order().SequenceEqual(new[]{first.Id,reserve}.Order())&&company.RunAt(1).WaitingRefill,
            "depart with the reserved tank and trained infantry while the other column waits");
        saved.Advance(company.Jobs.Single(j=>j.Id==second.Id).End);
        Check(company.RunAt(1).WaitingRefill&&company.Units.Any(u=>u.Id==second.Id)&&
            WarRules.Away(company,second.Id)&&saved.Order("haven",ColumnMarch(2,0,second.Id))!=null,
            "a finished replacement is reserved until the last type is ready");
        var departNow=Reload(saved);
        var switched=departNow.Player(0);
        Check(departNow.Order("haven",RefillMode(1,0))==null&&switched.RunAt(1) is {Phase:0,WaitingRefill:false}&&
            switched.RunAt(1).Start==departNow.Now&&switched.RunAt(1).Squad.Single().Id==second.Id&&
            WarRules.Away(switched,second.Id)&&switched.Gold==gold-charged+gun.Price&&switched.Tickets==0&&
            switched.Jobs.Single().Id==manual.Id&&switched.Jobs.Single().End==manual.End,
            "use completed infantry immediately, refund only the outstanding gun and leave manual production intact");
        var partial=Reload(saved);
        Issue(partial,"haven","cancel",gun.Id);
        var freed=partial.Player(0);
        Check(freed.Gold==gold-charged+gun.Price&&freed.Tickets==0&&freed.Units.Any(u=>u.Id==second.Id)&&
            !WarRules.Away(freed,second.Id)&&freed.Jobs.Single().Id==manual.Id,
            "completed recruits stay at home and only uncompleted production is refunded");

        saved=Reload(saved);company=saved.Player(0);
        saved.Advance(manual.End);
        long depart=company.Jobs.Single(j=>j.Id==gun.Id).End;
        Check(depart==manual.End+1000L*WarRules.TrainTime(saved,company,2)&&!WarRules.Away(company,manual.Id),
            "an existing order in the factory keeps its place and original completion time");
        saved.Advance(depart-1);
        Check(company.RunAt(1).WaitingRefill,"do not redeploy one millisecond early");
        saved.Advance(depart);
        var run=company.RunAt(1);
        Check(run.Phase==0&&run.Start==depart&&run.Mission==3&&run.Dead.Count==2&&company.Jobs.Count==0&&
            run.Squad.Select(u=>u.Id).Order().SequenceEqual(new[]{second.Id,gun.Id}.Order())&&
            run.Squad.All(u=>WarRules.Away(company,u.Id))&&company.Gold==gold-charged,
            "restore the original assignment once and only after every training lane finishes");

        var broke=poor.Player(0);
        broke.Gold=price*2;broke.Tickets=0;
        Settle(poor);
        Check(broke.Run.WaitingRefill&&!broke.RunAt(1).WaitingRefill&&broke.Gold==price&&
            broke.Jobs.Count==2&&broke.Jobs.All(j=>j.RefillColumn!=2),"unaffordable refill cannot leave a partially paid batch");
    }

    static (WarFront World,WarCompany Owner,WarExpedition Raid,WarSite Target,WarUnit Soldier,WarUnit Spare) OccupationDefense(bool armor=false)
    {
        var (w,c,raid)=HomeFront();
        foreach(var other in new[]{c.Run,c.RunAt(1)})
        {
            other.Duration=1200000;other.End=other.Start+other.Duration;
        }
        var target=w.Sites.First(s=>s.Id<21&&s.Attacker<0&&s.Nation<0);
        var soldier=c.Units[5];soldier.Kind=0;
        var spare=new WarUnit{Id=c.Next(),Kind=0};
        c.Units.Add(spare);
        var order=ColumnMarch(2,1,soldier.Id);
        if(armor)
        {
            var tank=new WarUnit{Id=c.Next(),Kind=1};
            c.Units.Add(tank);
            order.Ids=new[]{soldier.Id,tank.Id};
        }
        order.B=target.Id;
        Check(w.Order("haven",order)==null&&w.Order("haven",ColumnRecall(2,1))==null,
            "recall an occupation mission to defend the base");
        w.Advance(raid.End);
        return (w,c,raid,target,soldier,spare);
    }

    static void HomeRaidImmediateTarget()
    {
        var (w,c,raid,target,soldier,spare)=OccupationDefense(armor:true);
        spare.Ready=w.End;
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=1,Level=1,X=5,Y=5});
        int gold=c.Gold,tank=c.RunAt(2).Squad.Single(u=>u.Kind==1).Id;
        Check(w.Order("haven",RefillMode(2,0))==null,"disable training for the occupation column");
        w.Advance(raid.End-1);
        raid.Record.AdvanceTo(raid.Battle,int.MaxValue);
        foreach(var a in raid.Battle.Actors.Where(a=>a.Support==c.Seat+1&&a.SupportColumn==2))
            a.Hp=a.Kind==0?0:a.MaxHp;
        w.Advance(raid.End);
        Check(c.RunAt(2) is {Phase:4,WaitingRefill:false}&&c.Units.Any(u=>u.Id==tank)&&!WarRules.Away(c,tank)&&
            c.Units.All(u=>u.Id!=soldier.Id)&&target.Attacker<0&&c.Jobs.Count==0&&c.Gold==gold,
            "an understrength occupation stays home without buying infantry or claiming its target");
    }

    static void HomeRaidTrainingTarget()
    {
        var (w,c,raid,target,soldier,spare)=OccupationDefense();
        spare.Ready=w.End;
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=1,Level=1,X=5,Y=5});
        w.Advance(raid.End-1);
        raid.Record.AdvanceTo(raid.Battle,int.MaxValue);
        raid.Battle.Actors.Single(a=>a.Support==c.Seat+1&&a.SupportColumn==2).Hp=0;
        w.Advance(raid.End);
        var job=c.Jobs.Single(j=>j.RefillColumn==3);
        Check(c.RunAt(2).WaitingRefill&&job.Kind==0&&c.Units.All(u=>u.Id!=soldier.Id),
            "start training for an occupation with no surviving infantry");
        target.Nation=0;
        w.Advance(job.End);
        Check(!c.RunAt(2).WaitingRefill&&c.RunAt(2).Phase==4&&target.Attacker<0&&
            !WarRules.Away(c,job.Id)&&c.Jobs.Count==0,"do not attack an objective that changed hands during training");
    }

    static void HomeRaidReserveTarget()
    {
        var (w,c,raid,target,soldier,spare)=OccupationDefense();
        foreach(bool stale in new[]{false,true})
        {
            var world=Reload(w);
            var owner=world.Player(c.Seat);
            var battle=WarRules.HomeRaid(world,owner);
            world.Advance(battle.End-1);
            var arena=battle.Battle;
            battle.Record.AdvanceTo(arena,int.MaxValue);
            arena.Actors.Single(a=>a.Support==owner.Seat+1&&a.SupportColumn==2).Hp=0;
            var site=world.Sites[target.Id];
            if(stale)site.Nation=0;
            world.Advance(battle.End);
            var run=owner.RunAt(2);
            Check(owner.Units.All(u=>u.Id!=soldier.Id)&&owner.Units.Count(u=>u.Id==spare.Id)==1&&
                run.Dead.Single().Id==soldier.Id,"the original casualty cannot be restored by a failed dispatch");
            if(stale)
                Check(run.Phase==4&&run.Squad.Count==0&&!WarRules.Away(owner,spare.Id)&&site.Attacker<0,
                    "a stale objective leaves the proposed replacement free in the base");
            else
                Check(run.Phase==0&&run.Squad.Single().Id==spare.Id&&WarRules.Away(owner,spare.Id)&&site.Attacker==owner.Seat,
                    "a ready infantry reserve can restore a wiped occupation column and recapture its reservation");
        }
    }

    static void HomeRaidResumeLate()
    {
        var (w,c,raid)=HomeFront();
        var site=w.Sites.First(s=>s.Id<21&&s.Attacker<0&&s.Nation<0);
        c.Units[5].Kind=0;
        int infantry=c.Units[5].Id;
        var order=ColumnMarch(2,1,infantry);
        order.B=site.Id;
        order.Via=new[]{(site.Id+1)%21};
        Check(w.Order("haven",order)==null,"send an occupation column through a waypoint");
        var path=c.RunAt(2).Path.Select(p=>(p.X,p.Y,p.Mode)).ToArray();
        for(int i=0;i<3;i++)
        {
            var r=c.RunAt(i);
            r.ClearUntil=w.End;r.Duration=1200000;r.End=r.Start+r.Duration;
        }
        w.Advance(raid.End);
        w.Advance(raid.End-100);
        Issue(w,"haven","recall");
        Check(w.Order("haven",HomeOrder(raid,"homeRecall",1))==null,"one manual emergency return");
        Issue(w,"haven","homeAuto",1,1);
        long back=c.RunAt(2).End;
        Check(back>raid.End&&site.Attacker<0,"defense interrupts the occupation and releases its site");
        w.Advance(back-1);
        Check(c.RunAt(2) is {Phase:3,HomeCallId:0}&&c.Defense.Aid.All(a=>a.Npc),
            "a missed defense still requires completing the return leg");
        var changed=Reload(w);
        changed.Sites[site.Id].Nation=0;
        changed.Advance(back+12000);
        Check(changed.Player(0).RunAt(2).Phase==4&&changed.Sites[site.Id].Attacker<0&&
            !WarRules.Away(changed.Player(0),infantry),"a now-friendly target cancels the stale occupation");
        w=Reload(w);c=w.Player(0);
        w.Advance(back);
        var resumed=c.RunAt(2);
        Check(resumed.Phase==0&&resumed.Start==back&&resumed.Mission==1&&resumed.Site==site.Id&&
            w.Sites[site.Id].Attacker==c.Seat&&resumed.Squad.Single().Id==infantry&&
            resumed.Path.Select(p=>(p.X,p.Y,p.Mode)).SequenceEqual(path),
            "the late column reacquires the same objective and waypoint route upon reaching home");
        w.Advance(back+12000);
        Check(c.Run.Phase==4&&c.RunAt(1).Phase==4,
            "an already homebound column and a manually recalled column stay home even with automatic recall enabled");
    }

    static void HomeRaidSelective()
    {
        var w=PrepareHomeRaid();
        var c=w.Player(0);
        var slots=Enumerable.Range(0,WarCompany.ColumnCount);
        Check(!slots.Any(c.AutoRecall)&&w.Order("haven",ColumnRecall(-1,1))!=null&&
            w.Order("haven",ColumnRecall(WarCompany.ColumnCount,1))!=null&&
            w.Order("haven",ColumnRecall(0,2))!=null&&!slots.Any(c.AutoRecall),
            "invalid column settings cannot change the defaults");
        // The old company format contains only one boolean for the entire army.
        var legacy=JsonSerializer.Deserialize<WarCompany>("{\"AutoHomeRecall\":true}",WarGateway.Format);
        Check(slots.All(legacy.AutoRecall),"legacy automatic recall covers every column");
        Issue(w,"haven","homeAuto",1,1);
        Check(w.Order("haven",ColumnRecall(1,0))==null&&
            w.Order("haven",ColumnMarch(2,0,c.Units[5].Id))==null,"keep second mission and deploy third column");
        c.RunAt(2).ClearUntil=w.End;
        // Keep the important mission moving through the end of the siege.
        var mission=c.RunAt(1);
        mission.Duration=1200000;mission.End=mission.Start+mission.Duration;
        w=Reload(w);c=w.Player(0);
        var client=Reload(w.View("haven")).Company;
        Check(new[]{c,client}.All(owner=>owner.AutoRecall(0)&&!owner.AutoRecall(1)&&owner.AutoRecall(2)),
            "partial preference survives save and owner view");
        w.Advance(w.NextOrders);w.NextOrders=w.End;
        foreach(var e in w.Expeditions)e.ClearUntil=w.End;
        var raid=WarRules.HomeRaid(w,c);
        Check(raid!=null&&!raid.HomeSupport&&c.Run.HomeCallId==raid.CallId&&
            c.RunAt(2).HomeCallId==raid.CallId&&c.RunAt(1).HomeCallId==0,"recall only the first and third columns");
        var ids=new[]{0,2}.ToDictionary(i=>i,i=>c.RunAt(i).Squad.Select(u=>u.Id).ToArray());
        w.Advance(raid.End);
        var arena=raid.Battle;
        Check(c.Defense.Aid.Where(a=>!a.Npc).Select(a=>a.Column).Order().SequenceEqual(new[]{0,2}),
            "the exempt mission contributes no soldiers to the defense");
        w.Advance(raid.End);
        foreach(var slot in ids.Keys)CheckHomeRedeployment(c,slot,0,ids[slot],arena);
        var kept=c.RunAt(1);
        Check(kept.Phase==0&&kept.HomeCallId==0&&kept.Start==mission.Start&&kept.End==mission.End&&
            kept.Mission==mission.Mission&&kept.Squad.All(u=>WarRules.Away(c,u.Id))&&
            (kept.X!=mission.X||kept.Y!=mission.Y),"the exempt mission advances on its original schedule");
        Issue(w,"haven","homeAuto",1,0);
        Check(!slots.Any(c.AutoRecall),"disable all after a partial setting");
        Issue(w,"haven","homeAuto",1,1);
        Check(slots.All(c.AutoRecall),"enable all after a partial setting");
    }

    static void HomeRaidSelectiveToggle()
    {
        var w=PrepareHomeRaid();
        var c=w.Player(0);
        Check(w.Order("haven",ColumnRecall(2,1))==null,"preconfigure an empty column");
        w.Advance(w.NextOrders);
        var e=WarRules.HomeRaid(w,c);
        Check(e!=null&&w.Order("haven",ColumnMarch(2,0,c.Units[5].Id))==null,"start an assignment after the alarm");
        Check(w.Order("haven",ColumnRecall(1,1))==null&&c.RunAt(1).HomeCallId==e.CallId&&
            c.Run.HomeCallId==0&&c.RunAt(2).HomeCallId==0,"a mid-raid toggle only recalls its own slot");
        long back=c.RunAt(1).End;
        Check(w.Order("haven",ColumnRecall(1,0))==null&&!c.AutoRecall(1)&&c.RunAt(1).End==back&&
            c.RunAt(1).HomeCallId==e.CallId,"disabling future recall preserves the current order");
        Check(w.Order("haven",HomeOrder(e,"homeRecall"))==null&&c.Run.HomeCallId==e.CallId&&
            !c.AutoRecall(0)&&c.AutoRecall(2)&&c.RunAt(2).Phase==0,"manual recall overrides only this raid");
    }

    static void HomeRaidAutoPvp()
    {
        var f=Front();
        var army=Volunteers(f,"assault",0,0,0,1,1,2,2);
        var home=Volunteers(f,"home",1,0,0,1,0);
        army.Stage=home.Stage=2;
        army.Buildings[0].Level=home.Buildings[0].Level=2;
        f.Seats[army.Seat].Shield=f.Seats[home.Seat].Shield=0;
        for(int i=1;i<=2;i++)
        {
            var ally=f.Seats[home.Seat+i];
            ally.Strength=3;ally.X=f.Seats[home.Seat].X+i;ally.Y=f.Seats[home.Seat].Y;
        }
        f.Advance(f.Now+1);
        Issue(f,"assault","pvp",1);Issue(f,"home","pvp",1);
        Issue(f,"home","homeAuto",0,1);Issue(f,"home","homeAuto",1,1);
        Issue(f,"home","guard",home.Units[0].Id);
        var ids=home.Units.Skip(1).Take(2).Select(u=>u.Id).ToArray();
        // Pick a route that outlasts the siege so the untouched column is still marching.
        Check(f.Order("home",ColumnRecall(0,0))==null&&f.Order("home",ColumnMarch(0,3,home.Units[3].Id))==null,
            "keep a separate mission active during PvP");
        long originalArrival=home.Run.End;
        home.Run.ClearUntil=f.End;
        Check(f.Order("home",ColumnMarch(1,0,ids))==null,"deploy a second column before the PvP raid");
        home.RunAt(1).ClearUntil=f.End;
        var lead=SendAssault(f,2,5000,home.Seat,army.Units.Select(u=>u.Id).ToArray());
        lead.ClearUntil=f.End;
        f.Advance(lead.End);
        var party=home.RunAt(1);
        Check(party.Phase==0&&party.HomeCallId==0&&Responders(f).Length==0,
            "a cancellable PvP approach cannot trigger home automation");
        Check(f.Order("assault",OpenAssault(army,2))==null,"open a PvP siege from the third column");
        var allies=Responders(f);
        Check(allies.Length==2&&allies.All(a=>a.ReliefHome&&a.ReliefDefender&&a.ReliefFor==home.Seat)&&
            f.Order("home",Request(home,true))!=null&&Responders(f).Length==2&&
            party.Phase==3&&party.HomeRaider==army.Seat&&party.HomeCallId==home.Defense.Start&&party.End>f.Now&&
            home.Run.Phase==0&&home.Run.HomeCallId==0,
            "PvP combat requests home support once and recalls the deployed company");
        long arrival=party.End;
        var reversed=Reload(f);
        reversed.Profiles.Reverse();
        foreach(var world in new[]{f,reversed})
        {
            var owner=world.Player(home.Seat);
            var attacker=world.Player(army.Seat);
            world.Advance(arrival-1);
            Check(!owner.RunAt(1).HomeFighting&&owner.Defense.Aid.All(a=>a.Npc),"no PvP reinforcement before arrival");
            world.Advance(arrival);
            var arena=attacker.RunAt(2).Battle;
            var attacking=attacker.SortieAt(2);
            Check(owner.RunAt(1).HomeFighting&&arena.Ticks>0&&new[]{attacking,owner.Defense}.All(record=>
                record.Aid.Single(a=>!a.Npc) is {Column:1,Defender:true} wave&&wave.Seat==owner.Seat&&
                wave.Tick==arena.Ticks&&wave.Units.Count==ids.Length),
                "both private records insert the recalled defenders at the same tick in either profile order");
            long limit=world.Now+300000;
            while(!arena.Done&&world.Now<limit)world.Advance(world.Now+1000);
            var replay=owner.Defense.Replay().Battle;
            owner.Defense.Watch(replay,owner.Defense.Ticks);
            Check(replay.Done&&CombatState(replay)==CombatState(arena)&&owner.Defense.Aid.Count(a=>a.Npc)==2&&
                owner.Run.Phase==0&&owner.Run.End==originalArrival&&owner.Run.HomeCallId==0,
                "restored PvP defense replays both NPC waves and settles the correct column's survivors");
            CheckHomeRedeployment(owner,1,0,ids,arena);
        }
    }

    static void HomeRaidOrders()
    {
        foreach(string condition in new[]{"shield","tutorial","level","absent"})
        {
            var front=WarFront.Create(Epoch);
            var owner=Volunteers(front,"haven",0,0);
            if(condition!="shield")front.Seats[0].Shield=0;
            if(condition!="tutorial")owner.Stage=2;
            if(condition!="level")owner.Buildings[0].Level=2;
            if(condition=="absent")front.Profile(0).Seen=front.Now-181000;
            front.Advance(front.NextOrders);
            Check(WarRules.HomeRaid(front,owner)==null&&front.Seats[0].Defending<0&&
                !front.Expeditions.Any(x=>x.Target==0),"protected from NPC attack: "+condition);
        }
        var (w,c,e)=HomeFront();
        var packet=Reload(w.View("haven"));
        var alarm=WarRules.HomeRaid(packet.Front,packet.Company);
        Check(alarm!=null&&alarm.CallId==e.CallId&&alarm.End==e.End&&alarm.Target==c.Seat&&
            !packet.Front.Expeditions.Any(x=>x.Seat==e.Seat)&&alarm.Path is not {Count:>0}&&
            WarRules.HomeSupportError(packet.Front,packet.Company)==null&&
            !WarRules.HasJointCall(packet.Front,packet.Company,alarm),
            "home warning works outside enemy sight and does not expose a route or a duplicate public invitation");
        var wrong=HomeOrder(e,"homeSupport");wrong.Text=(e.CallId-1).ToString();
        var forged=HomeOrder(e,"homeRecall");forged.A=(e.Seat+1)%96;
        var viewer=Volunteers(w,"watch",0,0);
        Check(w.Order("haven",wrong)!=null&&w.Order("haven",forged)!=null&&
            w.Order("haven",HomeOrder(e,"homeRecall",2))!=null&&
            w.Order("watch",HomeOrder(e,"homeSupport"))!=null&&!e.HomeSupport&&c.Run.Phase==0,
            "invalid home orders do not redirect troops or consume a request");
        var request=HomeOrder(e,"homeSupport");
        Check(w.Order("haven",request)==null&&e.HomeSupport&&WarRules.NpcDefenseAllies(w,e)==2&&
            w.Order("haven",request)!=null&&WarRules.HomeSupportError(w,c)!=null&&WarRules.NpcDefenseAllies(w,e)==2,
            "two distinct friendly senders respond once");
        var guards=Coalition(w,e).Where(x=>x.ReliefDefender).ToArray();
        Check(guards.All(x=>x.Phase==0&&x.End<e.End&&w.Seats[x.Seat].Nation==0&&
                x.Path[0].X==w.Seats[x.Seat].X&&x.Path[0].Y==w.Seats[x.Seat].Y&&
                x.Path[^1].X==w.Seats[c.Seat].X&&x.Path[^1].Y==w.Seats[c.Seat].Y),
            "the defenders physically march from allied bases to the threatened headquarters");
        var restored=Reload(w);
        Check(restored.Order("haven",request)!=null&&WarRules.HomeRaid(restored,restored.Player(0)).HomeSupport,
            "a reload cannot duplicate a defense dispatch");
        w.Advance(e.End+500);
        var allied=Reload(w.View("watch"));
        Check(c.Defense.Ticks==0&&WarRules.HomeRaid(allied.Front,allied.Company)==null&&
            allied.Front.Expeditions.All(x=>x.Seat!=e.Seat||x.Record==null)&&
            WarRules.AidSide(w,viewer,e)<0&&w.Order("watch",Aid(e,viewer.Units[0].Id))!=null,
            "a home raid cannot leak the private deployment or become a public aid battle");
    }

    static void HomeRaidColumns()
    {
        var (w,c,e)=HomeFront();
        int gold=c.Gold,guard=c.Units[4].Id,reserve=c.Units[5].Id;
        int[][] ids={c.Run.Squad.Select(x=>x.Id).ToArray(),c.RunAt(1).Squad.Select(x=>x.Id).ToArray()};
        long arrival=e.End;
        // Freeze an actual player layout at departure instead of regenerating
        // a template from the company level at the end of the march.
        Issue(w,"haven","move",c.Buildings[0].Id,4,4);
        Check(w.Order("haven",HomeOrder(e,"homeSupport"))==null,"call for help during the approach");
        var allies=Coalition(w,e).Where(x=>x.ReliefDefender).ToArray();
        w.Advance(w.Now+10000);
        Issue(w,"haven","recall",0);
        for(int slot=0;slot<2;slot++)
        {
            var r=c.RunAt(slot);
            long eta=WarRules.HomeRecallEta(w,c,slot);
            var command=HomeOrder(e,"homeRecall",slot);
            Check(WarRules.HomeRecallError(w,c,slot)==null&&eta is >0 and <=12000&&
                w.Order("haven",command)==null&&r.Phase==3&&r.End==w.Now+eta&&r.HomeCallId==e.CallId&&
                r.HomeRaider==e.Seat&&w.Order("haven",command)!=null,
                "redirect a returning column or turn an outbound one without an instant arrival");
        }
        var offline=Reload(w);
        w.Advance(arrival-1);
        Check(Enumerable.Range(0,2).All(i=>c.RunAt(i).HomeWaiting&&c.RunAt(i).Phase==3)&&
            allies.All(x=>x.AssaultWaiting)&&ids.SelectMany(x=>x).All(id=>WarRules.Away(c,id))&&
            w.Order("haven",new WarCommand{Op="report",Column=1})!=null,
            "arriving early holds the troops at the base without reusing them");
        var staged=Reload(w);
        w.Advance(arrival);
        var battle=e.Battle;
        Check(battle!=null&&battle.Raid&&battle.GoalX==12&&battle.GoalY==10&&
            c.Defense is {Defender:true,Ticks:0}&&c.Defense.Start==arrival&&
            c.Defense.Guards.Single().Id==guard&&c.Defense.Aid.Count(a=>a.Npc&&a.Defender)==2,
            "the real garrison and the two allied companies protect the original headquarters");
        for(int slot=0;slot<2;slot++)
        {
            var wave=c.Defense.Aid.Single(x=>!x.Npc&&x.Seat==c.Seat&&x.Column==slot);
            Check(wave.Tick==0&&wave.Defender&&c.RunAt(slot).HomeFighting&&
                battle.Actors.Count(a=>a.Support==c.Seat+1&&a.SupportColumn==slot&&a.Enemy)==ids[slot].Length,
                "each recalled column has a distinct wave at the opening tick");
        }
        w.Advance(arrival+1000);
        var resumed=Reload(w);
        long finish=e.End;
        w.Advance(finish);
        Check(battle.Done&&c.Defense.Ticks==battle.Ticks&&w.Seats[0].Defending<0&&
            w.Seats[0].Shield==finish+8*3600000L&&WarRules.HomeRaid(w,c)==null,
            "settle one home raid and start the protection window");
        foreach(var world in new[]{w,offline,staged,resumed})
        {
            world.Advance(finish+e.Travel+60000);
            var owner=world.Player(0);
            var replay=owner.Defense.Replay().Battle;
            owner.Defense.Watch(replay,owner.Defense.Ticks);
            Check(replay.Done&&replay.Win==battle.Win&&replay.Ticks==battle.Ticks&&owner.Gold==gold&&
                owner.Units.Any(u=>u.Id==reserve&&u.XP==0)&&
                owner.Units.Any(u=>u.Id==guard)==(battle.GuardHealth(guard)>0),
                "offline home defense replays the guard losses and leaves reserves and gold untouched");
            for(int slot=0;slot<2;slot++)
            {
                var r=owner.RunAt(slot);
                Check(r.Phase==4&&ids[slot].All(id=>!WarRules.Away(owner,id))&&
                    ids[slot].Select((id,i)=>owner.Units.Any(u=>u.Id==id)==(battle.SupportHealth(0,i,slot)>0)).All(x=>x),
                    "each saved column returns exactly its survivors");
            }
            Check(allies.All(x=>world.Seats[x.Seat].Arrival==0&&world.Seats[x.Seat].Strength==6-x.Losses),
                "defense volunteers settle and return home with their actual survivors");
        }
    }

    static void HomeRaidLate()
    {
        var (w,c,e)=HomeFront();
        // Keep both marches outbound through the first shot. Only units
        // actually back at the base can participate in the ongoing battle.
        for(int i=0;i<2;i++)
        {
            var party=c.RunAt(i);
            party.End=e.End+180000;party.Duration=party.End-party.Start;
        }
        w.Advance(e.End+500);
        var arena=e.Battle;
        Check(arena!=null&&w.Order("haven",HomeOrder(e,"homeSupport"))==null&&
            w.Order("haven",HomeOrder(e,"homeRecall",1))==null,"respond to a live home battle");
        var allies=Coalition(w,e).Where(x=>x.ReliefDefender).ToArray();
        long join=c.RunAt(1).End;
        Check(allies.Length>0&&join>w.Now&&join<e.End,"late forces require a real march");
        long alliedArrival=allies.Max(x=>x.End);
        w.Advance(join-1);
        Check(c.Defense.Aid.All(x=>x.Npc),"no recalled unit fights before reaching home");
        w.Advance(join);
        var wave=c.Defense.Aid.Single(x=>!x.Npc);
        Check(wave.Defender&&wave.Column==1&&wave.Tick==arena.Ticks&&wave.Tick>0&&e.Battle==arena&&
            e.Record.Aid.Any(x=>!x.Npc&&x.Column==1&&x.Tick==wave.Tick),
            "late column joins the original fight at its arrival tick on both records");
        w.Advance(Math.Max(join,alliedArrival));
        Check(c.Defense.Aid.Any(x=>x.Npc&&x.Defender&&x.Tick>0),"NPC volunteers also join after the first shots");
        w.Advance(e.End-100);
        Check(w.Order("haven",HomeOrder(e,"homeRecall"))==null&&c.Run.End>e.End,
            "a late emergency return is allowed but cannot travel instantaneously");
        long back=c.Run.End;
        w.Advance(back+1000);
        Check(c.Run.Phase==4&&c.Run.Dead.Count==0&&c.Defense.Aid.All(x=>x.Npc||x.Column!=0)&&
            w.Order("haven",HomeOrder(e,"homeSupport"))!=null&&w.Order("haven",HomeOrder(e,"homeRecall"))!=null,
            "a missed raid creates no phantom casualties or stale support window");
    }

    static void HomeRaidQueued()
    {
        var (w,c,e)=HomeFront();
        long arrival=e.End;
        for(int i=0;i<2;i++)
        {
            var r=c.RunAt(i);
            r.End=w.Now+5000;r.Duration=r.End-r.Start;
        }
        w.Advance(w.Now+5000);
        Fight(w,"haven",c.Run);
        var field=c.Run.Battle;
        Check(c.RunAt(1).Phase==1&&w.Order("haven",HomeOrder(e,"homeRecall",1))==null&&
            c.RunAt(1).Phase==3&&c.RunAt(1).End<=w.Now+12000,"recall a deployed column before committing to combat");
        var order=HomeOrder(e,"homeRecall");
        Check(w.Order("haven",order)==null&&c.Run.Phase==2&&c.Run.HomeCallId==e.CallId&&
            field==c.Run.Battle&&!field.Done&&w.Order("haven",order)!=null,
            "queue home defense without abandoning a live battle or duplicating its troops");
        var saved=Reload(w);
        foreach(var world in new[]{w,saved})
        {
            var owner=world.Player(0);
            world.Advance(arrival-1);
            Check(owner.Sortie.Ticks>0&&owner.RunAt(1).HomeWaiting&&
                (owner.Run.Squad.Count==0||owner.Run.HomeWaiting),"finish the active assignment before assembling the survivors");
            world.Advance(arrival);
            var guards=owner.Defense.Aid.Where(a=>!a.Npc&&a.Defender&&a.Seat==owner.Seat).ToArray();
            var veterans=owner.Run.Squad.Where(u=>u.Health>0).ToArray();
            Check(guards.Single(x=>x.Column==1).Units.Count==2&&
                guards.Where(x=>x.Column==0).SelectMany(x=>x.Units).Select(u=>(u.Kind,u.Health))
                    .SequenceEqual(veterans.Select(u=>(u.Kind,u.Health))),
                "a recalled sortie cannot resurrect its dead or heal survivors on the return march");
        }
    }

    static void HomeRaidAmbush()
    {
        var (w,c,e)=HomeFront();
        var r=c.Run;
        for(int i=0;i<3;i++)
        {
            var tank=new WarUnit{Id=c.Next(),Kind=1};
            c.Units.Add(tank);r.Squad.Add(tank.Copy());
        }
        r.Mission=3;r.Original=r.Squad.Count;r.Ambush=true;
        r.Duration=120000;r.End=r.Start+r.Duration/2;
        WarCombat.Recommend(r);
        w.Advance(r.End);
        Fight(w,"haven",r);
        var ambush=r.Battle;
        Check(r.Encounter&&w.Order("haven",HomeOrder(e,"homeRecall"))==null,
            "queue defense during a patrol ambush");
        w.Advance(e.End-1);
        Check(ambush.Done&&ambush.Win&&r.HomeWaiting&&r.HomeCallId==e.CallId,
            "winning the ambush returns the survivors to base instead of resuming the old objective");
    }

    static void HomeRaidDetour()
    {
        var (w,c,e)=HomeFront();
        // Meet a patrol on a bridge. The second column leaves its own road
        // temporarily, so home defense must recall both legs of its march.
        for(int i=0;i<2;i++)
        {
            var r=c.RunAt(i);
            r.ClearUntil=0;r.Path=Bridge(w,false);r.Start=w.Now;
            r.Duration=BridgeTravel+4000*i;r.End=w.Now+r.Duration;
            WarRules.Position(r,w.Now);
        }
        int enemy=w.Seats.First(s=>s.AI&&s.Nation==1&&s.Arrival==0&&s.Defending<0).Id;
        Patrol(w,enemy,true,3,1);
        w.Advance(w.Now+BridgeTravel/2);
        Check(c.Run.ContactWith==enemy+1&&w.Order("haven",new WarCommand{
            Op="columnAid",Column=1,A=0,Text=c.Sortie.Start.ToString()})==null,
            "divert a second column to an encounter during a raid warning");
        var aid=c.RunAt(1);
        w.Advance((w.Now+aid.End)/2);
        long eta=WarRules.HomeRecallEta(w,c,1),home=w.Now+eta;
        Check(aid.AidDetour&&w.Order("haven",HomeOrder(e,"homeRecall",1))==null&&
            aid.Phase==3&&aid.End>w.Now&&aid.End<home,"recall from a detour follows two real legs");
        var saved=Reload(w);
        foreach(var world in new[]{w,saved})
        {
            var owner=world.Player(0);
            world.Advance(home-1);
            Check(owner.SuspendedAt(1)==null&&owner.RunAt(1) is {Phase:3,AidDetour:false,HomeWaiting:false}
                &&owner.RunAt(1).End==home,"restore the paused roster and continue toward base");
            world.Advance(home);
            Check(owner.RunAt(1).HomeWaiting&&owner.RunAt(1).Squad.Count==2,"wait at home at the displayed ETA");
            world.Advance(e.End);
            Check(owner.Defense.Aid.Single(a=>!a.Npc&&a.Column==1).Units.Count==2,
                "the original deployment reaches the defense exactly once after a detour");
        }
    }

    static void HomeRaidInterrupted()
    {
        var (w,c,e)=HomeFront();
        var ids=c.Run.Squad.Select(x=>x.Id).ToArray();
        Check(w.Order("haven",HomeOrder(e,"homeSupport"))==null&&
            w.Order("haven",HomeOrder(e,"homeRecall"))==null,"prepare for an incoming raid");
        var groups=Coalition(w,e);
        int enemy=w.Seats.First(s=>s.AI&&s.Nation==0&&s.Arrival==0&&s.Defending<0).Id;
        e.ClearUntil=0;e.Path=Bridge(w,false);e.Count=1;e.Kind=0;
        e.Travel=BridgeTravel;e.End=w.Seats[e.Seat].Arrival=w.Now+BridgeTravel;
        Patrol(w,enemy,true,6,1);
        w.Advance(w.Now+BridgeTravel/2);
        Check(e.ContactWith>0&&WarRules.HomeRaid(w,c)==e&&c.Defense?.Start is not >0,
            "the road encounter does not become a home defense");
        w.Advance(e.End);
        Check(e.Phase==2&&WarRules.HomeRaid(w,c)==null&&w.Seats[0].Defending<0&&
            groups.All(x=>x.Phase==2&&x.Losses==0),"the defeated attacker releases its target and both sets of volunteers");
        w.Advance(w.Now+60000);
        Check(c.Run.Phase==4&&c.Defense?.Start is not >0&&c.Run.Dead.Count==0&&
            ids.All(id=>!WarRules.Away(c,id)&&c.Units.Any(u=>u.Id==id)),
            "the aborted alarm releases recalled troops without a second battle");
    }

    static void DefenseCallOrders()
    {
        var (f,attacker,e)=AttackCall(13);
        var defense=f.Player(32);
        var second=Volunteers(f,"reserve",1,0);
        var outsider=Volunteers(f,"outsider",2,0);
        second.Stage=outsider.Stage=2;
        int unit=defense.Units.Single().Id;
        Check(e.DefenseCall&&WarRules.HasDefenseCall(f,defense,e)&&!WarRules.HasAttackCall(f,defense,e)&&
            !WarRules.HasDefenseCall(f,attacker,e)&&!WarRules.HasJointCall(f,outsider,e)&&
            f.Order("outsider",Answer(e,0,outsider.Units[0].Id))!=null,"only the two nations receive a side-specific offer");
        var packet=Reload(f.View("foreign"));
        var front=packet.Front;
        var notice=WarRules.JointCalls(front,packet.Company).Single(x=>x.Seat==e.Seat);
        Check(!front.Expeditions.Any(x=>x.Seat==e.Seat)&&notice.CallId==e.CallId&&notice.Target==e.Target&&
            (notice.Path==null||notice.Path.Count==0)&&notice.Record==null&&
            WarRules.HasDefenseCall(front,packet.Company,notice)&&WarRules.AttackCallError(front,packet.Company,notice,1)==null&&
            WarRules.AttackCallEta(front,packet.Company,notice)==WarRules.AttackCallEta(f,defense,e),
            "defense request reaches the owner without revealing the unseen attack route");
        Check(front.Expeditions.Count(x=>x.ReliefDefender&&x.NpcJoint&&
            WarRules.NpcAttackLeader(front,x)?.Seat==e.Seat)==2,"allied defenders link to a single notice outside sight");

        var own=f.Expeditions.Single(x=>x.CallId==e.CallId&&x.Seat%32==e.Seat%32&&f.Seats[x.Seat].Nation==1);
        Check(f.Order("reserve",new WarCommand{Op="declineCall",A=e.Seat,Text=e.CallId.ToString()})==null,
            "decline a defense request privately");
        var saved=Reload(f);
        var next=saved.Player(second.Seat);
        Check(!WarRules.HasDefenseCall(saved,next,saved.Expeditions.Single(x=>x.Seat==e.Seat))&&
            WarRules.HasAttackCall(saved,next,saved.Expeditions.Single(x=>x.Seat==own.Seat))&&
            WarRules.HasDefenseCall(f,defense,e),"decline survives reload without suppressing a simultaneous home offensive");
        var stale=Answer(e,1,unit);stale.Text=(e.CallId-1).ToString();
        Check(f.Order("foreign",stale)!=null&&f.Order("foreign",Answer(e,1,unit,unit))!=null&&
            e.DefenseSeat==0&&defense.RunAt(1)==null,"stale requests and duplicate units cannot reserve a defense slot");
        Check(f.Order("respond",Answer(e,2,attacker.Units[0].Id))==null&&
            f.Order("foreign",Answer(notice,1,unit))==null&&e.CallSeat==attacker.Seat+1&&
            e.DefenseSeat==defense.Seat+1&&e.DefenseColumn==1,"both columns reserve their own side");
        var r=defense.RunAt(1);
        f.Advance(r.End);
        Check(r.Phase==0&&r.AidDefender&&r.WaitingForNpc&&r.Deployed==0&&e.Phase==0,
            "arriving at the threatened base does not start a separate battle");
        Check(f.Order("foreign",new WarCommand{Op="recall",Column=1})==null&&e.DefenseSeat==0&&
            e.CallSeat==attacker.Seat+1&&WarRules.HasDefenseCall(f,defense,e)&&r.Phase==3&&r.Pay==0,
            "recalling a waiting defender only frees the defensive position");
    }

    static void DefenseCallEscalation()
    {
        foreach(bool late in new[]{false,true})
        {
            var w=WarFront.Create(Epoch);
            var ally=Volunteers(w,"wing",0,0);
            var guard=Volunteers(w,"guard",1,0);
            ally.Stage=guard.Stage=2;
            w.NextEconomy=w.End;
            w.Seats[18].Strength=w.Seats[54].Strength=6;
            w.Seats[55].Strength=w.Seats[56].Strength=3;
            w.Advance(w.NextOrders);w.NextOrders=w.End;
            var lead=w.Expeditions.Single(x=>x.CallId>0);
            Check(!lead.DefenseCall&&WarRules.NpcAttackAllies(w,lead)==0,"no alert for a solo raid");
            if(late)w.Advance(lead.End+500);
            Check(w.Order("wing",Answer(lead,0,ally.Units[0].Id))==null&&
                WarRules.HasDefenseCall(w,guard,lead)&&WarRules.NpcDefenseAllies(w,lead)==2,
                "a player joining an initially solo raid triggers one defensive call");
            Check(w.Order("guard",Answer(lead,1,guard.Units[0].Id))==null,"the defense answers a new threat");
            long join=Math.Max(Coalition(w,lead).Max(e=>e.End),Math.Max(ally.Run.End,guard.RunAt(1).End));
            if(!late)join=Math.Max(join,lead.End);
            w.Advance(join);
            Check(lead.Battle.AidCount==4&&lead.Record.Aid.Count(x=>x.Defender)==3&&
                lead.Record.Aid.All(x=>(x.Tick>0)==late),"late escalation uses the active battle only");
        }
    }

    static void DefenseCallAborted()
    {
        var (f,attacker,lead)=AttackCall(13);
        var defender=f.Player(32);
        var target=f.Seats[lead.Target];
        int garrison=target.Strength;
        var groups=Coalition(f,lead);
        Check(f.Order("foreign",Answer(lead,1,defender.Units[0].Id))==null&&
            f.Order("respond",Answer(lead,0,attacker.Units[0].Id))==null,"both sides commit before contact");
        int enemy=f.Seats.First(s=>s.AI&&s.Nation==1&&s.Arrival==0&&s.Defending<0).Id;
        lead.ClearUntil=0;lead.Path=Bridge(f,false);lead.Count=1;lead.Kind=0;
        lead.Travel=BridgeTravel;lead.End=f.Seats[lead.Seat].Arrival=f.Now+BridgeTravel;
        Patrol(f,enemy,true,6,1);
        f.Advance(f.Now+BridgeTravel/2);
        Check(lead.ContactWith>0&&lead.Record.Mission==14&&lead.Record.Aid.Count==0&&
            defender.RunAt(1).Deployed==0,"the defensive force stays out of a roadside clash");
        f.Advance(lead.End);
        Check(lead.Phase==2&&lead.CallSeat==0&&lead.DefenseSeat==0&&!lead.DefenseCall&&
            target.Defending<0&&target.Strength==garrison&&groups.All(e=>e.Phase==2&&e.Losses==0),
            "failed approach cancels both calls without fighting the garrison");
        f.Advance(f.Now+600000);
        Check(defender.RunAt(1) is {Phase:4,AidDefender:true,Deployed:0,Pay:0}&&
            attacker.Run is {Phase:4,Deployed:0,Pay:0}&&defender.Gold==1200&&attacker.Gold==1200,
            "both uncommitted support forces return without a reward");
    }

    static void DefenseCallRaid()
    {
        var (f,attack,e)=AttackCall(13);
        var defense=f.Player(32);
        var reserve=Volunteers(f,"reserve",1,0);
        reserve.Stage=2;
        var troops=Coalition(f,e);
        var strength=troops.ToDictionary(x=>x.Seat,x=>f.Seats[x.Seat].Strength+x.Count);
        long arrival=e.End;
        Check(troops.Length==4&&troops.Count(x=>x.ReliefDefender)==2&&
            f.Order("foreign",Answer(e,1,defense.Units[0].Id))==null&&
            f.Order("reserve",Answer(e,0,reserve.Units[0].Id))!=null,"the first defender reserves the player slot");
        // An offline projection cannot skip the battle when the sole human
        // response came from the defending nation.
        var alone=Reload(f);
        alone.Advance(arrival+e.Travel+180000);
        var guard=alone.Player(defense.Seat);
        Check(guard.RunAt(1) is {Phase:4,AidDefender:true,Deployed:1}&&
            guard.SortieAt(1).Aid.Single(x=>!x.Npc) is {Defender:true,Tick:0},"offline defense without a human attacker");
        Check(f.Order("respond",Answer(e,2,attack.Units[0].Id))==null,"one player per side alongside NPC volunteers");
        var offline=Reload(f);
        f.Advance(arrival-1);
        Check(troops.All(x=>x.Phase==1&&x.AssaultWaiting)&&defense.RunAt(1).WaitingForNpc&&
            attack.RunAt(2).WaitingForNpc,"all six supporting columns wait for the same raid");
        var waiting=Reload(f);
        f.Advance(arrival);
        var battle=e.Battle;
        Check(battle.Raid&&battle.AidCount==6&&e.DefenseAid==defense.Seat+1&&e.AttackAid==attack.Seat+1&&
            e.Record.Aid.All(a=>a.Tick==0)&&e.Record.Aid.Count(a=>a.Defender)==3&&
            e.Record.Aid.All(a=>battle.Actors.Count(u=>u.Support==a.Seat+1&&u.NpcRelief==a.Npc&&u.Enemy==a.Defender)==a.Units.Count)&&
            defense.RunAt(1).Battle==battle&&attack.RunAt(2).Battle==battle&&
            f.Order("reserve",Aid(e,reserve.Units[0].Id))!=null,"one opening exchange includes both national contingents");
        f.Advance(arrival+1000);
        var resumed=Reload(f);
        f.Advance(e.End);
        Check(battle.Done&&e.Won==battle.Win&&troops.All(x=>x.Phase==2&&x.Won==(e.Won!=x.ReliefDefender)&&
            x.Losses==battle.Actors.Count(a=>a.Support==x.Seat+1&&a.Hp<=0))&&
            !WarRules.HasDefenseCall(f,reserve,e),"NPC survivors and victory are determined on the correct side");
        long stop=f.Now+e.Travel+1000;
        foreach(var world in new[]{f,offline,waiting,resumed})
        {
            world.Advance(stop);
            var a=world.Player(attack.Seat);var d=world.Player(defense.Seat);
            Check(a.RunAt(2).Phase==4&&d.RunAt(1).Phase==4&&a.RunAt(2).Won==e.Won&&d.RunAt(1).Won!=e.Won&&
                a.Gold==1200+(e.Won?WarRules.AidPay:0)&&d.Gold==1200+(!e.Won?WarRules.AidPay:0)&&
                d.SortieAt(1).Defender&&CombatState(d.RunAt(1).Battle)==CombatState(battle)&&
                troops.All(x=>world.Seats[x.Seat].Arrival==0&&world.Seats[x.Seat].Strength==strength[x.Seat]-x.Losses),
                "unwatched, waiting and in-combat reloads pay only the winner and return each side's survivors");
        }
    }

    static void DefenseCallSite()
    {
        var f=WarFront.Create(Epoch);
        var c=Volunteers(f,"guardian",0,1,1,2,1);c.Stage=2;
        foreach(var site in f.Sites.Take(21))site.Nation=0;
        f.NextOrders=f.NextEconomy=Epoch+4*WarFront.DayMs;
        f.Advance(f.NextOrders);
        f.NextOrders=f.End;
        foreach(var x in f.Expeditions)x.ClearUntil=f.End;
        var e=f.Expeditions.First(x=>x.CallId>0&&x.Site>=0);
        var post=f.Sites[e.Site];
        int version=post.Version;
        Check(WarRules.HasDefenseCall(f,c,e)&&WarRules.NpcDefenseAllies(f,e)==2&&post.Attacker==e.Seat,
            "an occupied border post mobilizes defenders before contact");
        var offline=Reload(f);
        f.Advance(e.End+500);
        long arrival=f.Now+WarRules.AttackCallEta(f,c,e);
        Check(f.Order("guardian",Answer(e,0,c.Units.Select(u=>u.Id).ToArray()))==null&&
            c.Run.AidDefender&&f.Reserve(c.Seat,e.Site)!=null,"late defense blocks a duplicate private interception");
        f.Advance(arrival-1);
        Check(c.Run.Phase==0&&e.Record.Aid.All(a=>a.Npc),"a player cannot fight before reaching the post");
        f.Advance(arrival);
        var battle=e.Battle;
        Check(c.Run.Battle==battle&&e.Record.Aid.Single(a=>!a.Npc) is {Defender:true,Tick:>0} wave&&
            wave.Tick==battle.Ticks&&battle.Actors.Count(a=>a.Support==c.Seat+1&&a.Enemy)==4,
            "late defense joins the existing garrison at its real arrival tick");
        f.Advance(e.End);
        Check(post.Attacker<0&&post.Counter<0&&post.Version==version+(e.Won?1:0)&&
            post.Nation==(e.Won?f.Seats[e.Seat].Nation:0)&&c.Run.Won!=e.Won&&c.Run.Pay==(e.Won?0:WarRules.AidPay),
            "the outpost changes hands at most once and defenders receive their own outcome");

        // Compare the autonomous defense with and without a spectator. No
        // player can affect the exact casualties consumed by the offline cache.
        var live=Reload(offline);
        var lead=live.Expeditions.Single(x=>x.Seat==e.Seat);
        live.Advance(lead.End);
        live.Advance(lead.End);
        long stop=live.Now+lead.Travel+1000;
        live.Advance(stop);offline.Advance(stop);
        Check(JsonSerializer.Serialize(live.Seats,WarGateway.Format)==JsonSerializer.Serialize(offline.Seats,WarGateway.Format)&&
            live.Sites[e.Site].Nation==offline.Sites[e.Site].Nation,"cached and live NPC defenses have matching casualties");
    }

    static void AttackCallOrders()
    {
        var (f,c,e)=AttackCall(1);
        var other=f.Player(1);var enemy=f.Player(32);
        int[] ids=c.Units.Select(u=>u.Id).ToArray();
        var packet=Reload(f.View("respond"));
        var request=packet.Front.Expeditions.Single(x=>x.Seat==e.Seat);
        Check(request.CallId==e.CallId&&WarRules.HasAttackCall(packet.Front,packet.Company,request)&&
            !WarRules.HasAttackCall(f,enemy,e)&&f.Order("foreign",Answer(e,0,enemy.Units[0].Id))!=null,
            "invitation visible in allied snapshot and unavailable to enemy players");
        var stale=Answer(e,0,ids[0]);stale.Text=(e.CallId+1).ToString();
        Check(f.Order("respond",stale)!=null,"stale invitation rejected");
        c.Units[4].Guard=true;
        foreach(var bad in new[]{Array.Empty<int>(),new[]{ids[0],ids[0]},new[]{ids[4]},new[]{other.Units[0].Id},ids})
            Check(f.Order("respond",Answer(e,0,bad))!=null&&c.Run==null&&e.CallSeat==0,
                "invalid roster cannot consume an invitation");

        var dismiss=new WarCommand{Op="declineCall",A=e.Seat,Text=e.CallId.ToString()};
        Check(f.Order("second",dismiss)==null,"individual decline");
        var saved=Reload(f);
        var call=saved.Expeditions.Single(x=>x.Seat==e.Seat);
        Check(!WarRules.HasAttackCall(saved,saved.Player(1),call)&&WarRules.HasAttackCall(saved,saved.Player(0),call)&&
            saved.Order("second",Answer(call,0,other.Units[0].Id))!=null,"decline survives reload and only affects that recipient");

        Check(f.Order("respond",Answer(e,2,ids[0]))==null&&e.CallSeat==c.Seat+1&&
            f.Order("respond",Answer(e,1,ids[1]))!=null&&c.RunAt(1)==null,"one claim even with several free columns");
        var r=c.RunAt(2);
        f.Advance(f.Now+1000);
        Check(f.Order("respond",new WarCommand{Op="recall",Column=2})==null&&e.CallSeat==0&&
            f.Sites[e.Site].Attacker==e.Seat,"recall releases the player slot, not the NPC objective");
        f.Advance(r.End);
        Check(r.Phase==4&&r.Deployed==0&&r.Pay==0&&c.Units[0].XP==0&&!WarRules.Away(c,ids[0]),
            "recalled volunteers return without fighting or earning rewards");
    }

    static void AttackCallSite()
    {
        var (f,c,e)=AttackCall(1);
        long arrival=e.End,eta=WarRules.AttackCallEta(f,c,e);
        var ids=c.Units.Take(4).Select(u=>u.Id).ToArray();
        int gold=c.Gold,version=f.Sites[e.Site].Version;
        Check(f.Order("respond",Answer(e,2,ids))==null&&
            f.Order("second",Answer(e,0,f.Player(1).Units[0].Id))!=null,"first responder reserves the attack");
        var r=c.RunAt(2);
        Check(c.Run==null&&r.CallId==e.CallId&&r.AidSeat==e.Seat&&r.Phase==0&&eta>0&&
            f.Now+eta<arrival&&r.Path.Count>1&&ids.All(id=>WarRules.Away(c,id)),"volunteers deploy from the chosen column");
        var offline=Reload(f);
        f.Advance(f.Now+eta);
        Check(r.WaitingForNpc&&r.Phase==0&&e.Phase==0&&e.Battle==null&&f.Sites[e.Site].Version==version,
            "early arrival cannot initiate a separate battle");
        var withdrawn=Reload(f);
        withdrawn.Advance(withdrawn.Now+1000);
        var back=withdrawn.Player(c.Seat).RunAt(2);
        Check(withdrawn.Order("respond",new WarCommand{Op="recall",Column=2})==null&&
            back.Phase==3&&!back.WaitingForNpc&&back.End-withdrawn.Now==eta&&
            withdrawn.Sites[e.Site].Attacker==e.Seat,"waiting time is not added to the return journey");
        var resumed=Reload(f);
        f.Advance(arrival);
        Check(e.Phase==1&&e.AttackAid==c.Seat+1&&r.Phase==2&&!r.WaitingForNpc&&
            e.Record.Aid.Single(a=>!a.Npc) is {Tick:0,Defender:false} wave&&wave.Seat==c.Seat&&
            e.Record.Aid.Count(a=>a.Npc&&a.Tick==0)==2&&
            r.Battle.Actors.Count(a=>a.Support==c.Seat+1&&!a.Enemy)==ids.Length,
            "waiting allies join the NPC deployment on tick zero");
        Check(f.Order("second",Aid(e,f.Player(1).Units[0].Id))!=null,"manual aid cannot take the reserved slot");
        f.Advance(e.End);
        var replay=e.Record.Replay().Battle;
        e.Record.Watch(replay,e.Record.Ticks);
        Check(replay.Done&&replay.Win&&e.Won&&f.Sites[e.Site].Nation==0&&f.Sites[e.Site].Version==version+1,
            "the NPC settles one capture with its volunteers");
        long stop=f.Now+Math.Max(e.Travel,r.Duration)+1000;
        foreach(var world in new[]{f,offline,resumed})
        {
            world.Advance(stop);
            var owner=world.Player(c.Seat);var report=owner.RunAt(2);
            Check(report.Phase==4&&report.Won&&report.Pay==WarRules.AidPay&&owner.Gold==gold+report.Pay&&
                owner.Units.Count+report.Dead.Count==5&&world.Sites[e.Site].Version==version+1&&
                CombatState(report.Battle)==CombatState(replay),
                "live, offline and restored joint attacks produce one result and one support payout");
        }
    }

    // The same caller can be intercepted on the road. Its bridge battle
    // must not consume the volunteers reserved for the original objective.
    static void AttackCallRoad()
    {
        foreach(bool strong in new[]{false,true})
        {
            var f=Front();
            var c=Volunteers(f,"respond",0,0,1,2);
            c.Stage=2;
            var e=Patrol(f,1,false,strong?6:1,strong?1:0);
            e.Mission=1;e.Site=2;e.CallId=f.Now;f.Seats[e.Seat].Site=e.Site;
            f.Sites[e.Site].Attacker=e.Seat;
            Patrol(f,32,true,strong?1:6,strong?0:1);
            var ids=c.Units.Select(u=>u.Id).ToArray();
            Check(f.Order("respond",Answer(e,0,ids))==null,"answer before bridge");
            var saved=Reload(f);
            f.Advance(f.Now+BridgeTravel/2);
            Check(e.ContactWith>0&&c.Run.Deployed==0,"road fight is not the objective");
            f.Advance(e.End);
            Check((strong?e.Phase==0:e.Phase==2)&&e.ContactWith==0,"caller resumes or abandons march");
            foreach(var world in new[]{f,saved})
            {
                world.Advance(world.Now+300000);
                var owner=world.Player(0);
                Check(owner.Run.Phase==4&&owner.Run.Deployed==(strong?ids.Length:0),
                    "volunteers enter only the destination battle or turn back");
                if(strong)Check(owner.Sortie.Mission==1&&owner.Sortie.Aid.Count==1,"one arrival after contact");
                else Check(owner.Run.Pay==0&&owner.Units.All(u=>u.XP==0),"caller lost before the attack");
            }
        }
    }

    static void AttackCallRaid()
    {
        var (f,c,e)=AttackCall(13);
        var cmd=Answer(e,0,c.Units.Take(4).Select(u=>u.Id).ToArray());
        f.Advance(e.End+500);
        long eta=WarRules.AttackCallEta(f,c,e);
        Check(e.Phase==1&&eta is >=4000 and <=12000&&f.Order("respond",cmd)==null,
            "the original invitation still works after the NPC raid begins");
        long arrival=f.Now+eta;
        f.Advance(arrival-1);
        Check(c.Run.Phase==0&&e.Record.Aid.Count==4&&e.Record.Aid.Count(a=>a.Defender)==2&&
            e.Record.Aid.All(a=>a.Npc&&a.Tick==0),
            "only the assembled NPCs fight before the player reaches the base");
        f.Advance(arrival);
        Check(c.Run.Phase==2&&c.Run.Battle.Raid&&e.Record.Aid.Single(a=>!a.Npc).Tick==e.Battle.Ticks&&e.Battle.Ticks>0&&
            f.Seats[e.Target].Defending==e.Seat,"late arrivals join the existing NPC siege");
        f.Advance(e.End);
        Check(f.Seats[e.Target].Defending<0&&f.Seats[e.Target].Shield>f.Now&&
            !WarRules.HasAttackCall(f,c,e)&&f.Order("respond",Answer(e,1,c.Units.Last().Id))!=null,
            "raid ends once, protects its target and expires the invitation");
    }

    static void SupportOrders()
    {
        var f=WarFront.Create(Epoch);
        var company=Volunteers(f,"helper",0,0,1,2,0,0,4);
        var ally=Volunteers(f,"ally",0,0);
        // Put the border under our control so a private interception is also possible.
        foreach(var site in f.Sites.Take(21))site.Nation=0;
        f.NextOrders=f.NextEconomy=Epoch+4*WarFront.DayMs;
        f.Advance(f.NextOrders);
        var e=f.Expeditions.First(x=>!x.NpcJoint&&x.Mission==1&&x.Site>=0);
        f.NextOrders=f.End;
        int[] ids=company.Units.Select(x=>x.Id).ToArray();
        Check(f.Order("helper",Aid(e,ids[0]))!=null,"no support before contact");
        f.Advance(e.End+1000);
        var stale=Aid(e,ids[0]);stale.Text=(e.Start-1).ToString();
        Check(WarRules.AidSide(f,company,e)==1&&f.Order("helper",stale)!=null,"support requires current battle identity");
        Check(f.Order("helper",Aid(e,ids.Take(5).ToArray()))!=null,"support wave capacity");
        company.Units[3].Ready=f.Now+10000;
        company.Units[4].Guard=true;
        foreach(var bad in new[]{Array.Empty<int>(),new[]{ids[0],ids[0]},new[]{ids[0],ally.Units[0].Id},
                    new[]{ids[3]},new[]{ids[4]},new[]{ids[5]}})
            Check(f.Order("helper",Aid(e,bad))!=null&&company.Run==null&&e.DefenseAid==0,
                "invalid, duplicate, recovering, guard or incompatible support units refused atomically");
        var send=Aid(e,ids[0],ids[1]);
        NearFight(f,company,e);
        Check(WarRules.AidTravel(f,company,e)==12000,"minimum support travel time");
        var error=f.Order("helper",send);
        Check(error==null&&e.DefenseAid==company.Seat+1&&company.Run?.Phase==0,"defending the outpost "+error);
        Check(f.Order("helper",send)!=null&&f.Order("ally",Aid(e,ally.Units[0].Id))!=null&&
            f.Reserve(ally.Seat,e.Site)!=null,"no duplicate support or private takeover of the same site");
        var run=company.Run;
        f.Advance((run.Start+run.End)/2);
        Check(WarRules.Away(company,ids[0])&&e.Battle.Actors.All(a=>a.Support==0||a.NpcRelief)&&
            (run.X!=run.Path[0].X||run.Y!=run.Path[0].Y),"support travels on map before spawning");
        Issue(f,"helper","recall");
        Check(run.Phase==3&&e.DefenseAid==0,"recall frees the side immediately");
        f.Advance(run.End);
        Check(run.Phase==4&&company.Units.Count==ids.Length&&run.Dead.Count==0&&company.Gold==1200&&
            e.Record.Aid.All(a=>a.Npc)&&!WarRules.Away(company,ids[0]),"recalled squad returns without joining or earning rewards");
        Issue(f,"helper","report");
        f.Advance(e.End-1);
        Check(e.Phase==1&&f.Order("helper",send)!=null&&company.Run==null,"cannot dispatch to an engagement ending before arrival");
    }

    static void SupportTooLate()
    {
        var f=WarFront.Create(Epoch);
        var blue=Volunteers(f,"blue",0,0);
        var red=Volunteers(f,"red",1,1,1,1,1);
        // Isolate a single attacker and garrison. The known turnaround
        // depends on no friendly company being available for a joint raid.
        f.NextEconomy=f.End;
        foreach(int seat in new[]{18,54}){f.Seats[seat].Strength=6;f.Seats[seat].Orders=1;}
        f.Advance(f.NextOrders);
        f.NextOrders=f.End;
        var e=f.Expeditions.Single(x=>x.CallId>0&&x.Target>=0&&f.Seats[x.Seat].Nation==0);
        Check(WarRules.NpcAttackAllies(f,e)==0&&!e.DefenseCall,
            "an isolated raider cannot recruit foreign or empty garrisons or trigger a coalition alert");
        f.Advance(e.End+9000);
        NearFight(f,red,e);NearFight(f,blue,e,350);
        Check(f.Order("red",Aid(e,red.Units.Select(u=>u.Id).ToArray()))==null,"first support departing");
        f.Advance(red.Run.End-100);
        Check(f.Order("blue",Aid(e,blue.Units[0].Id))==null,"opposing aid still expected on time");
        long departure=blue.Run.Start,arrival=blue.Run.End;
        f.Advance(red.Run.End);
        Check(e.End<arrival,"defenders turn battle before attackers receive aid");
        long finish=e.End;
        f.Advance(finish);
        Check(blue.Run.Phase==3&&blue.Run.End==finish+(finish-departure)&&
              blue.Run.Deployed==0&&e.Record.Aid.Count==1&&!e.Won,
              "stranded support turns around at its real map position");
        f.Advance(blue.Run.End);
        Check(blue.Run.Phase==4&&blue.Units.Single().XP==0&&blue.Gold==1200&&blue.Run.Dead.Count==0,
            "late support gains no rewards and suffers no casualties");
    }

    static void SupportedRaid()
    {
        var f=WarFront.Create(Epoch);
        var attack=Volunteers(f,"blue",0,0,1,0,2,0);
        var defense=Volunteers(f,"red",1,1,0,2,1);
        var neutral=Volunteers(f,"green",2,0);
        f.Advance(f.NextOrders);
        f.NextOrders=f.End;
        var e=f.Expeditions.Single(x=>x.CallId>0&&x.Target>=0&&f.Seats[x.Seat].Nation==0);
        f.Advance(e.End+1500);
        int original=e.Count,garrison=f.Seats[e.Target].Strength;
        var initial=Reload(e.Record);
        var viewer=initial.Replay().Battle;
        initial.Watch(viewer,initial.Ticks);
        Check(WarRules.AidSide(f,attack,e)==0&&WarRules.AidSide(f,defense,e)==1&&
            WarRules.AidSide(f,neutral,e)<0&&f.Order("green",Aid(e,neutral.Units[0].Id))!=null,
            "raid support side is determined by nationality");
        NearFight(f,attack,e);NearFight(f,defense,e,-25);
        var sides=new[]{attack,defense};
        var privateIds=sides.ToDictionary(c=>c.Seat,c=>c.Units.Take(4).Select(x=>x.Id).ToArray());
        foreach(var c in sides)
        {
            long travel=WarRules.AidTravel(f,c,e);
            var error=f.Order(c.Name,Aid(e,privateIds[c.Seat]));
            Check(error==null&&c.Run?.AidStart==e.Start&&c.Run.AidSeat==e.Seat&&
                c.Run.AidDefender==(c==defense)&&c.Run.End==f.Now+travel&&travel>0,"support dispatch "+error);
        }
        long first=sides.Min(c=>c.Run.End),both=sides.Max(c=>c.Run.End);
        var offline=Reload(f);
        offline.TryUpgradeMap();
        f.Advance(first-1);
        Check(e.Record.Aid.Count==initial.Aid.Count&&e.Record.Aid.All(a=>a.Npc)&&e.Battle.Ticks>initial.Ticks,
            "fighting continues during travel");
        f.Advance(first);
        var before=initial.Replay().Battle;
        initial.AdvanceTo(before,e.Battle.Ticks);
        static string State(object value)=>JsonSerializer.Serialize(value,WarGateway.Format);
        Check(State(before.Actors)==State(e.Battle.Actors.Take(before.Actors.Count))&&
            State(before.Shots)==State(e.Battle.Shots)&&before.CaptureTicks==e.Battle.CaptureTicks,
            "joining preserves every previous actor, projectile and objective");
        f.Advance(both);
        var wire=Reload(f.View("blue")).Front.Expeditions.Single(x=>x.Seat==e.Seat).Record;
        wire.Watch(viewer,wire.Ticks);
        Check(wire.Aid.Count==initial.Aid.Count+2&&wire.Aid.Count(a=>!a.Npc)==2&&State(viewer)==State(e.Battle),
            "existing spectator sees both reinforcements at the correct ticks");
        foreach(var c in sides)
        {
            var wave=wire.Aid.Single(x=>x.Seat==c.Seat);
            Check(c.Run.Phase==2&&c.Run.Battle.Ticks==viewer.Ticks&&wave.Defender==(c==defense)&&
                wave.Units.Select(x=>x.Id).SequenceEqual(new[]{1,2,3,4})&&
                viewer.Actors.Count(a=>a.Support==c.Seat+1&&a.Enemy==wave.Defender)==4,
                "only deployed units with local IDs join their national side");
            Check(f.Order(c.Name,new WarCommand{Op="recall"})!=null&&!e.Battle.Retreat,
                "participant cannot withdraw the NPC army");
        }
        var resumed=Reload(f);
        resumed.TryUpgradeMap();
        resumed.Advance(resumed.Now);
        Check(State(resumed.Expeditions.Single(x=>x.Seat==e.Seat).Battle)==State(viewer),
            "joined battlefield survives restart at the wave boundary");
        long end=e.End;
        f.Advance(end);
        var result=Reload(e.Record);
        var replay=result.Replay().Battle;
        result.Watch(replay,result.Ticks);
        Check(replay.Done&&replay.Win==e.Won&&e.Phase==2&&replay.Actors.Any(a=>a.Support>0&&a.DamageDealt>0),
            "reinforcements fight and the public replay reaches the authoritative result");
        var casualties=replay.Actors.Where(a=>a.Support==0&&a.Kind>=0&&a.Hp==0).ToArray();
        Check(e.Count==original-casualties.Count(a=>!a.Enemy)&&
            f.Seats[e.Target].Strength==garrison-casualties.Count(a=>a.Enemy),"only NPC casualties affect NPC strength");
        long home=sides.Max(c=>c.Run.End);
        f.Advance(home);offline.Advance(home);resumed.Advance(home);
        foreach(var c in sides)
        {
            var r=c.Run;
            Check(r.Phase==4&&r.Won==(c==attack?replay.Win:!replay.Win)&&
                c.Gold==1200+r.Pay&&r.Won==(r.Pay>0)&&c.Stage==0&&c.History.Count==1,
                "each company returns with the correct side's outcome");
            var report=c.Sortie.Replay().Battle;
            c.Sortie.Watch(report,c.Sortie.Ticks);
            Check(c.Sortie.Defender==(c==defense)&&State(report)==State(replay),
                "personal playback includes both sides and the same final tick");
            for(int i=0;i<privateIds[c.Seat].Length;i++)
            {
                int id=privateIds[c.Seat][i];
                bool dead=replay.Actors.Single(a=>a.Support==c.Seat+1&&a.UnitId==i+1).Hp<=0;
                Check(r.Dead.Any(x=>x.Id==id)==dead&&c.Units.Any(x=>x.Id==id)!=dead,"private roster losses match public support actors");
            }
            Check(State(c)==State(offline.Player(c.Seat))&&State(c)==State(resumed.Player(c.Seat)),
                "offline and uninterrupted support return the same survivors and rewards");
        }
        Check(attack.Units.Any(u=>!privateIds[attack.Seat].Contains(u.Id)&&u.XP==0&&u.Ready==0),
            "the reserve left at home is unaffected");
    }

    static WarCommand Request(WarCompany c,bool home=false)=>new()
    {
        Op="requestnpc",A=home?1:0,Text=WarRules.ReliefStart(c,home).ToString()
    };

    static WarExpedition[] Responders(WarFront f)=>f.Expeditions.Where(x=>x.ReliefStart>0&&!x.NpcJoint).ToArray();
    static string CombatState(WarCombat battle)=>JsonSerializer.Serialize(battle,WarGateway.Format);

    static void SharedRelief(WarFront f,bool raid)
    {
        f.Advance(f.Now+1000);
        var leader=f.Player(0);
        var other=f.Player(raid?32:1);
        // This replay check needs both waves inside the short cooperative
        // capture. Stage two idle companies nearby, independently of which
        // bases already accepted NPC invitations. Late aid is tested separately.
        if(!raid)
        {
            int offset=25;
            foreach(var seat in f.Seats.Where(s=>s.AI&&s.Nation==0&&s.Arrival==0&&s.Site<0&&
                        s.Target<0&&s.Defending<0&&s.Strength>=2&&s.Treasury>=20).Take(2))
            {
                seat.X=leader.Run.X+offset;seat.Y=leader.Run.Y;
                offset+=25;
            }
        }
        Check(f.Order(raid?"east":"a",Request(leader))==null,"request help in a shared battle");
        if(raid)
        {
            Check(f.Order("west",Request(other))!=null&&f.Order("west",Request(other,true))==null&&
                f.Order("west",Request(other,true))!=null,"home defenders request aid once on their own side");
        }
        else Check(f.Order("b",Request(other))!=null,"cooperative partners share the call");
        var groups=Responders(f);
        Check(groups.Length==(raid?4:2)&&groups.All(e=>e.ReliefDefender==(f.Seats[e.Seat].Nation==1)),
            "one relief force per participating nation");
        f.Advance(groups.Max(e=>e.End));
        var opposing=raid?other.Defense:other.Sortie;
        Check(leader.Sortie.Aid.Count==groups.Length&&opposing.Aid.Count==groups.Length,
            "both combat records receive allied and opposing waves");
        f.Advance(f.Now+300000);
        var replay=opposing.Replay().Battle;
        opposing.Watch(replay,opposing.Ticks);
        Check(replay.Done&&CombatState(replay)==CombatState(leader.Run.Battle)&&
            groups.All(e=>replay.Actors.Any(a=>a.Support==e.Seat+1&&a.Enemy==e.ReliefDefender)),
            "home defense and cooperative records reproduce the shared combat");
    }

    static void RequestRelief()
    {
        var f=WarFront.Create(Epoch);
        var c=Volunteers(f,"lead",0,0,0,0,0);
        int[] squad=c.Units.Select(x=>x.Id).ToArray();
        Issue(f,"lead","march",0,-1,-1,squad);
        var r=c.Run;
        f.Advance(r.End);
        f.NextOrders=f.End; // Isolate normal returns from the next dispatch wave.
        Check(f.Order("lead",Request(c))!=null,"no relief before deployment");
        Fight(f,"lead",r);
        f.Advance(f.Now+1357);
        long start=c.Sortie.Start;
        var stale=Request(c);stale.Text=(start-1).ToString();
        Check(WarRules.ReliefStart(c,false)==start&&f.Order("lead",stale)!=null&&
            f.Order("lead",Request(c,true))!=null&&Responders(f).Length==0,"a request must match a live personal battle");

        var shortfall=Reload(f);
        var neighbors=shortfall.Seats.Where(s=>s.Nation==0&&s.AI&&s.Arrival==0&&s.Defending<0&&s.Target<0&&s.Site<0).ToArray();
        foreach(var s in neighbors)s.Strength=1;
        var last=neighbors[0];last.Strength=2;last.Treasury=19;
        Check(shortfall.Order("lead",Request(c))!=null&&Responders(shortfall).Length==0,"protect the last guard and the travel budget");
        last.Treasury=20;
        Check(shortfall.Order("lead",Request(c))==null&&Responders(shortfall).Single().Seat==last.Id&&
            last.Strength==1&&last.Treasury==0,"one volunteer can answer after an earlier shortage");

        var before=f.Seats.Select(s=>s.Copy()).ToArray();
        int gold=c.Gold;
        var call=Request(c);
        var error=f.Order("lead",call);
        Check(error==null&&c.Gold==gold&&f.Order("lead",call)!=null,"one free request per personal battle "+error);
        var groups=Responders(f);
        Check(groups.Length==2&&groups[0].Seat!=groups[1].Seat,"two companies answer one request");
        foreach(var e in groups)
        {
            var home=before[e.Seat];
            var now=f.Seats[e.Seat];
            Check(WarRules.OurRelief(c,false,e)&&e.ReliefStart==start&&e.ReliefFor==c.Seat&&!e.ReliefDefender&&
                home.AI&&home.Nation==0&&home.Arrival==0&&home.Defending<0&&home.Target<0&&home.Site<0&&
                e.Phase==0&&e.Count is 1 or 2&&e.Path.Count>=2&&e.End>f.Now&&WarCombat.CanSupport(r.Mission,e.Kind)&&
                now.Strength>=1&&now.Strength+e.Count==home.Strength&&now.Treasury==home.Treasury-20,
                "only idle allied companies depart and pay from their own treasury");
        }
        var offline=Reload(f);
        offline.TryUpgradeMap();
        var cancelled=Reload(f);
        Issue(cancelled,"lead","recall");
        cancelled.Advance(cancelled.Now+30000);
        Check(cancelled.Player(0).Sortie.Aid.Count==0&&Responders(cancelled).Length==0&&
            groups.All(x=>cancelled.Seats[x.Seat].Strength==before[x.Seat].Strength),
            "withdrawing before arrival releases every volunteer without deploying or taking losses");
        var viewer=Reload(c.Sortie).Replay().Battle;
        long first=groups.Min(e=>e.End),both=groups.Max(e=>e.End);
        f.Advance(first-1);
        Check(r.Battle.Ticks==(f.Now-start)/50&&r.Battle.AidCount==0,"no premature relief spawns");
        f.Advance(both);
        c.Sortie.Watch(viewer,r.Battle.Ticks);
        Check(CombatState(viewer)==CombatState(r.Battle)&&c.Sortie.Aid.Count==groups.Length&&
            groups.All(e=>e.Phase==1&&viewer.Actors.Count(a=>a.Support==e.Seat+1&&!a.Enemy)==e.Count),
            "the travel clock inserts each squad into the ongoing escort");
        Check(f.Order("lead",call)!=null,"joining does not unlock another request");
        var resumed=Reload(f);
        resumed.TryUpgradeMap();
        Finish(viewer);
        long finish=start+viewer.Ticks*50L;
        f.Advance(finish);
        Check(r.Phase==3&&r.Won&&CombatState(r.Battle)==CombatState(viewer)&&
            r.Dead.Count==viewer.Actors.Count(a=>!a.Enemy&&a.Kind>=0&&a.Support==0&&a.Hp==0),
            "NPC casualties do not count against the escort company");
        foreach(var e in groups)
        {
            int survivors=viewer.Actors.Count(a=>a.Support==e.Seat+1&&a.Hp>0);
            Check(e.Phase==2&&e.Count==survivors&&e.Count+e.Losses==c.Sortie.Aid.Single(x=>x.Seat==e.Seat).Units.Count,
                "surviving relief troops leave at the actual end of combat");
        }
        long homeAt=Math.Max(r.End,groups.Max(x=>x.End))+1000;
        foreach(var world in new[]{f,offline,resumed})
        {
            world.Advance(homeAt);
            var lead=world.Player(0);
            Check(Responders(world).Length==0&&lead.Run.Phase==4&&lead.Gold==gold+360&&lead.History.Count==1&&
                CombatState(lead.Run.Battle)==CombatState(viewer)&&groups.All(e=>
                    world.Seats[e.Seat].Arrival==0&&world.Seats[e.Seat].Strength==before[e.Seat].Strength-e.Losses),
                "normal, offline and restarted fronts return survivors once and pay the usual contract");
        }
        Check(f.Order("lead",call)!=null,"report playback cannot launch a new wave");
        Issue(f,"lead","report");
        f.Advance(f.Now+60000);
        Issue(f,"lead","march",9,-1,-1,c.Units.Select(x=>x.Id).ToArray());
        f.Advance(c.Run.End);
        Fight(f,"lead",c.Run);
        Check(f.Order("lead",Request(c))!=null&&Responders(f).Length==0,"no reinforcements for practice battles");
    }

    static void ReliefInNpcBattle()
    {
        var f=WarFront.Create(Epoch);
        var c=Volunteers(f,"column",0,0,1);
        f.Advance(f.NextOrders);
        f.NextOrders=f.End;
        var raid=f.Expeditions.Single(e=>e.CallId>0&&e.Target>=0&&f.Seats[e.Seat].Nation==0);
        int allies=WarRules.NpcAttackAllies(f,raid)+WarRules.NpcDefenseAllies(f,raid);
        f.Advance(raid.End+1000);
        NearFight(f,c,raid);
        Check(f.Order("column",Aid(raid,c.Units.Select(x=>x.Id).ToArray()))==null,"support an NPC before requesting allied help");
        f.Advance(c.Run.End);
        foreach(var seat in f.Seats.Where(z=>z.AI&&z.Nation==0&&z.Arrival==0))
        {
            seat.X=c.Run.X+25;
            seat.Y=c.Run.Y;
        }
        Check(c.Run.Phase==2&&WarRules.ReliefStart(c,false)==raid.Start&&f.Order("column",Request(c))==null,
            "participants can request help for the exact NPC raid");
        var groups=Responders(f);
        Check(groups.Length==2,"additional companies reinforce the participant");
        f.Advance(groups.Max(x=>x.End));
        var wire=Reload(f.View("column")).Front.Expeditions.Single(e=>e.Seat==raid.Seat).Record;
        var viewer=wire.Replay().Battle;
        wire.Watch(viewer,wire.Ticks);
        Check(wire.Aid.Count==allies+3&&CombatState(viewer)==CombatState(raid.Battle)&&
            groups.All(x=>viewer.Actors.Any(a=>a.Support==x.Seat+1)),"public observers see player and allied NPC waves");
        f.Advance(raid.End);
        Check(raid.Phase==2&&c.Run.Phase==3&&c.Sortie.Aid.Count==allies+3&&groups.All(x=>x.Phase==2),
            "public combat recalculates its end after additional relief arrives");
    }

    static void LegacyNpcOrders()
    {
        // The previous map already had expanded coordinates but kept only an AI arrival timestamp.
        var f=WarFront.Create(Epoch);
        f.NextOrders=Epoch+1800000;
        f.Now=Epoch+30000;
        var army=f.Seats[5];
        army.Strength=6;army.Site=3;
        f.Sites[army.Site].Attacker=army.Id;
        army.Arrival=f.NextArrival=Epoch+90000;
        var save=JsonSerializer.SerializeToNode(f,WarGateway.Format).AsObject();
        save.Remove("Expeditions");
        save.Remove("NextEconomy");
        var loaded=save.Deserialize<WarFront>(WarGateway.Format);
        Check(loaded.TryUpgradeMap()&&!loaded.TryUpgradeMap(),"legacy NPC orders migrate once");
        var trip=loaded.Expeditions.Single(e=>e.Seat==army.Id);
        Check(trip.Site==army.Site&&trip.Phase==0&&trip.End==army.Arrival&&trip.Progress(loaded.Now)>0&&
            loaded.Seats[army.Id].Strength+trip.Count==army.Strength,"legacy assault keeps ETA and troop ledger");
        loaded.Advance(trip.End);
        Check(loaded.Expeditions.Single(e=>e.Seat==army.Id).Phase==1,"migrated force reaches battle");

        // The next save format had marches but resolved a fixed 20-second
        // engagement without a deployment. Keep the original time of contact.
        loaded.Advance(trip.Start+1500);
        var staged=JsonSerializer.SerializeToNode(loaded,WarGateway.Format);
        var old=staged["Expeditions"].AsArray().Single(x=>x["Seat"].GetValue<int>()==army.Id);
        old.AsObject().Remove("Record");
        old["End"]=trip.Start+20000;
        var converted=staged.Deserialize<WarFront>(WarGateway.Format);
        Check(converted.TryUpgradeMap()&&!converted.TryUpgradeMap(),"legacy NPC standoff upgrades once");
        var migrated=converted.Expeditions.Single(e=>e.Seat==army.Id);
        Check(migrated.Record?.Start==trip.Start&&migrated.Record.Ticks==30&&migrated.End==trip.End&&
            migrated.Count==trip.Count&&converted.Seats[army.Id].Treasury==loaded.Seats[army.Id].Treasury,
            "standoff becomes a live battle without restarting or charging again");
    }

    static void LegacyMap()
    {
        // Recreate the original 100 x 100 anchors, including intermediate road junctions.
        var f=WarFront.Create(Epoch);
        static (float,float) Polar(double degrees,double radius)
        {
            double a=degrees*Math.PI/180;
            return (50+(float)(Math.Cos(a)*radius),50+(float)(Math.Sin(a)*radius));
        }
        foreach(var s in f.Seats)
            (s.X,s.Y)=Polar(90+s.Nation*120+(s.Id%8-3.5)*11,30+s.Id%32/8*5);
        foreach(var s in f.Sites)
            (s.X,s.Y)=s.Id==21?(50f,50f):Polar(150+s.Id/7*120+(s.Kind%2==0?-12:12),39-s.Kind*4.45);
        double oldSpacing=Spacing(f).Mean;
        f.MapVersion=0;
        f.NextOrders=Epoch+90000;

        Issue(f,"marcher","join");
        Issue(f,"patrol","join",1);
        foreach(var p in f.Profiles)
        {
            var c=p.Company;
            c.Stage=2;c.Sorties=3;
            for(int i=0;i<4;i++)c.Units.Add(new WarUnit{Id=c.Next(),Kind=0});
            Issue(f,p.Owner,"march",c.Seat==0?1:3,c.Seat==0?0:-1,-1,c.Units.Select(u=>u.Id).ToArray());
            var r=c.Run;
            var home=f.Seats[c.Seat];
            r.Path=new(){new(home.X,home.Y),WarRules.Goal(f,c,r.Mission,r.Site,-1)};
            if(c.Seat==0)r.Path.Insert(1,new WarPoint(f.Sites[4].X,f.Sites[4].Y));
            r.Duration=c.Seat==0?60000:30000;
            r.End=r.Start+(r.Ambush?r.Duration/2:r.Duration);
        }
        f.Advance(Epoch+15000);
        Fight(f,"patrol",f.Player(32).Run);
        f.Advance(f.Now+250);
        string battle=JsonSerializer.Serialize(f.Player(32).Run.Battle,WarGateway.Format);
        var save=JsonSerializer.SerializeToNode(f,WarGateway.Format).AsObject();
        save.Remove("MapVersion");
        save.Remove("Expeditions");
        save.Remove("NextEconomy");
        f=save.Deserialize<WarFront>(WarGateway.Format);
        Check(f.TryUpgradeMap()&&Anchors(f).SequenceEqual(Anchors(WarFront.Create(Epoch))),
            "legacy front gets current layout");
        Check(Spacing(f).Mean>oldSpacing*WarFront.MapScale,"wider spacing than scaling alone");
        f=Reload(f);
        Check(!f.TryUpgradeMap(),"map migration runs only once");
        var march=f.Player(0).Run;
        var patrol=f.Player(32).Run;
        var goal=WarRules.Goal(f,f.Player(32),3,-1,-1);
        Check(march.Phase==0&&march.End==Epoch+60000&&f.Sites[0].Attacker==0&&
            march.Path.Select(p=>(p.X,p.Y)).SequenceEqual(new[]{(f.Seats[0].X,f.Seats[0].Y),
                (f.Sites[4].X,f.Sites[4].Y),(f.Sites[0].X,f.Sites[0].Y)}),"legacy waypoint and arrival time");
        Check(patrol.Encounter&&patrol.Phase==2&&patrol.CompletedLeg==15000&&
            Math.Abs(patrol.X-(f.Seats[32].X+goal.X)/2)<.01f&&Math.Abs(patrol.Y-(f.Seats[32].Y+goal.Y)/2)<.01f&&
            JsonSerializer.Serialize(patrol.Battle,WarGateway.Format)==battle,"ambush remapped without changing combat");
        float x=march.X,y=march.Y;
        f.Advance(f.Now+1);
        Check(Math.Abs(march.X-x)<.1f&&Math.Abs(march.Y-y)<.1f,"no jump on first tick after migration");
        f.Advance(march.End);
        Check(march.Phase==1&&Math.Abs(march.X-f.Sites[0].X)<.01f&&Math.Abs(march.Y-f.Sites[0].Y)<.01f,
            "legacy march reaches relocated site");
    }

    static void MarchSpeedUpgrade()
    {
        static WarFront OldSave(WarFront front)
        {
            var save=JsonSerializer.SerializeToNode(front,WarGateway.Format).AsObject();
            save.Remove("MarchVersion");
            return save.Deserialize<WarFront>(WarGateway.Format);
        }
        static bool SamePosition(WarRun a,WarRun b)=>
            Math.Abs(a.X-b.X)<.01f&&Math.Abs(a.Y-b.Y)<.01f&&
            Math.Abs(a.FleetX-b.FleetX)<.01f&&Math.Abs(a.FleetY-b.FleetY)<.01f;

        // Old and current orders can coexist in a save from the previous release.
        var f=Front();
        f.Advance(Epoch+8*WarFront.DayMs);
        var c=Volunteers(f,"marches",0,0,1,3,5,0,0);
        c.Stage=2;c.Rep=40;
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=3,Level=1,X=3,Y=5});
        var ids=c.Units.Select(u=>u.Id).ToArray();
        Issue(f,"marches","march",6,-1,-1,ids[..4]);
        Check(f.Order("marches",ColumnMarch(1,0,ids[4]))==null&&
            f.Order("marches",ColumnMarch(2,3,ids[5]))==null,"parallel migration fixture");
        long convoy=c.Run.Duration,unchanged=c.RunAt(2).End;
        foreach(var r in new[]{c.Run,c.RunAt(1)}){r.Duration*=2;r.End=r.Start+r.Duration;}
        f.Advance(f.Now+12000);
        Check(f.Order("marches",new WarCommand{Op="recall",Column=1})==null,"recall on the old clock");
        f.Advance(f.Now+4000);
        var old=OldSave(f);
        old.Advance(old.Now);
        var owner=old.Player(0);
        Check(owner.Run.Duration==convoy&&owner.Run.End-old.Now==convoy-8000&&
            owner.RunAt(1).Phase==3&&owner.RunAt(1).End-old.Now==4000&&owner.RunAt(2).End==unchanged&&
            Enumerable.Range(0,3).All(i=>SamePosition(c.RunAt(i),owner.RunAt(i))),
            "speed upgrade keeps ground, fleet, recalled and already-fast positions");
        var again=Reload(old);
        again.Advance(again.Now+4000);
        Check(again.MarchVersion>0&&again.Player(0).Run.End==owner.Run.End&&
            again.Player(0).RunAt(1).Phase==4&&again.Player(0).RunAt(2).End==unchanged,
            "no repeated acceleration, returning column arrives at its new deadline");
        var offline=WarFront.CatchUp(OldSave(f),owner.Run.End);
        Check(offline.Player(0).Run.Phase==1&&offline.Player(0).Run.Start==owner.Run.End,
            "offline progress uses the new pace starting at the saved instant");

        // Completing the first escort advances Stage before the return. Its
        // original contract, rewards and repair delay must survive the upgrade.
        f=Front();c=Volunteers(f,"escort",0,0,0,0,0);
        Issue(f,"escort","march",0,-1,-1,c.Units.Select(u=>u.Id).ToArray());
        c.Run.Duration=60000;c.Run.End=c.Run.Start+c.Run.Duration;
        f.Advance(c.Run.End);Fight(f,"escort",c.Run);
        while(c.Run.Phase==2)f.Advance(f.Now+1000);
        Check(c.Stage==1&&c.Run.Phase==3,"returning from the old first contract");
        f.Advance(c.Run.Start+20000);
        long due=f.Now+10000;
        var restored=OldSave(f);
        restored.Advance(restored.Now);
        owner=restored.Player(0);
        Check(owner.Run.End==due&&owner.Run.Duration==15000&&SamePosition(c.Run,owner.Run)&&
            owner.Units.All(u=>u.Ready-due==c.Units.Single(x=>x.Id==u.Id).Ready-c.Run.End),
            "first return preserves progress and post-arrival recovery");
        restored.Advance(due);
        Check(owner.Run.Phase==4&&owner.Gold==c.Gold&&owner.History.Count==1,"settle the return once");

        f=Front();c=Volunteers(f,"patrol",0,0,1,2);
        c.Stage=2;c.Sorties=3;
        Issue(f,"patrol","march",3,-1,-1,c.Units.Select(u=>u.Id).ToArray());
        long normal=c.Run.Duration;
        c.Run.Duration=normal*2;c.Run.End=c.Run.Start+normal;
        f.Advance(f.Now+20000);
        restored=OldSave(f);
        restored.Advance(restored.Now);
        var march=restored.Player(0).Run;
        Check(march.Ambush&&SamePosition(march,c.Run)&&march.End-restored.Now==normal/2-10000,
            "scheduled ambush remains at the same point");
        f.Advance(c.Run.End);
        Issue(f,"patrol","detour");
        f.Advance(f.Now+20000);
        restored=OldSave(f);
        restored.Advance(restored.Now);
        march=restored.Player(0).Run;
        Check(march.CompletedLeg==normal/2&&march.Duration==normal+WarRules.DetourDelay(normal)&&
            SamePosition(march,c.Run)&&march.End-restored.Now==(c.Run.End-f.Now)/2,
            "retime the second leg without replaying the first half or dropping the bypass");

        f=Front();
        c=March(f,"bridge",0,false,1,2,0,0);
        normal=WarRules.Travel(f,c,c.Run)*1000L;
        c.Run.Duration=normal*2;c.Run.End=f.Now+c.Run.Duration;
        Patrol(f,32,true,1,0,(int)c.Run.Duration);
        f.Advance(f.Now+normal);
        Check(c.Run.ContactWith!=0&&c.Sortie.Start<f.Now,"save during a real bridge encounter");
        restored=OldSave(f);
        restored.Advance(restored.Now);
        march=restored.Player(0).Run;
        Check(march.ContactEnd==c.Run.ContactEnd&&march.Battle.Ticks==c.Run.Battle.Ticks&&
            march.End-c.Sortie.Start==(c.Run.End-c.Sortie.Start+1)/2,
            "freeze travel at the contact tick without shortening the battle");
        restored.Advance(march.ContactEnd);
        Check(march.Phase==0&&march.ContactWith==0&&SamePosition(c.Run,march)&&
            march.End-restored.Now==(c.Run.End-c.Sortie.Start+1)/2,"resume at the revised speed after combat");
    }

    static void MarchContinuity()
    {
        var f=WarFront.Create(Epoch);
        // This test times an uninterrupted return and the scripted ambush.
        // MovingContacts exercises unscheduled interceptions separately.
        f.NextOrders=f.End;
        Issue(f,"patrol","join");
        var c=f.Player(0);
        c.Stage=2;
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=2,Level=1,X=5,Y=5});
        foreach(int kind in new[]{0,0,1,2})c.Units.Add(new WarUnit{Id=c.Next(),Kind=kind});
        var ids=c.Units.Select(u=>u.Id).ToArray();
        var home=f.Seats[c.Seat];
        var goal=WarRules.Goal(f,c,2,-1,-1);
        bool Near(float x,float y)=>Math.Abs(c.Run.X-x)<.01f&&Math.Abs(c.Run.Y-y)<.01f;

        var cmd=new WarCommand{Op="march",A=2,B=-1,C=-1,Ids=ids,Via=new[]{1,1}};
        Check(f.Order("patrol",cmd)!=null&&c.Run==null,"duplicate waypoints rejected");
        cmd.Via=new[]{4,1,13};
        Check(f.Order("patrol",cmd)==null,"ordered waypoints");
        int previous=0;
        foreach(int index in cmd.Via)
        {
            var site=f.Sites[index];
            previous=c.Run.Path.FindIndex(previous+1,p=>p.X==site.X&&p.Y==site.Y);
            Check(previous>0,"waypoint visited in order");
        }
        f.Advance(f.Now+(c.Run.End-f.Now)*3/4);
        float rx=c.Run.X,ry=c.Run.Y;
        Issue(f,"patrol","recall");
        Check(Near(rx,ry),"multi-leg recall turns at current position");
        // A three-stop road itinerary may cross the map several times in the
        // 180 s travel cap. Bound one tick by actual speed, not a fixed delta.
        double length=0;
        for(int i=1;i<c.Run.Path.Count;i++)
        {
            var a=c.Run.Path[i-1];var b=c.Run.Path[i];
            length+=Math.Sqrt(Math.Pow(b.X-a.X,2)+Math.Pow(b.Y-a.Y,2));
        }
        f.Advance(f.Now+1);
        double step=Math.Sqrt(Math.Pow(c.Run.X-rx,2)+Math.Pow(c.Run.Y-ry,2));
        Check(Math.Abs(step-length/c.Run.Duration)<.002,"multi-leg return advances one millisecond");
        f.Advance(c.Run.End);Issue(f,"patrol","report");

        Issue(f,"patrol","march",2,-1,-1,ids);
        long trip=c.Run.End-f.Now;
        f.Advance(f.Now+trip/3);
        float x=c.Run.X,y=c.Run.Y;
        Check(!Near(home.X,home.Y)&&!Near(goal.X,goal.Y),"recall from intermediate point");
        Issue(f,"patrol","recall");
        f.Advance(f.Now+1);
        Check(c.Run.Phase==3&&Near(x,y)&&c.Run.End-f.Now<trip,"early recall reverses from current position");
        f.Advance(c.Run.End);
        Check(c.Run.Phase==4&&Near(home.X,home.Y)&&!c.Run.Won&&c.Gold==1200&&c.Run.Pay+c.Run.Bonus==0,"early recall returns home");
        Issue(f,"patrol","report");

        // Fourth exposed sortie triggers a patrol on the way to the contract.
        c.Sorties=3;
        Issue(f,"patrol","march",2,-1,-1,ids);
        long contact=c.Run.End;
        f.Advance(contact-1);
        x=c.Run.X;y=c.Run.Y;
        f.Advance(contact);
        Check(c.Run.Phase==1&&c.Run.Encounter&&Near(x,y)&&!Near(goal.X,goal.Y)&&!Near(home.X,home.Y),
            "patrol stops the march at contact");
        Issue(f,"patrol","detour");
        f.Advance(f.Now+1);
        Check(c.Run.Phase==0&&!c.Run.Encounter&&Near(x,y)&&c.Run.Battle==null,"detour continues at contact");
        long arrival=c.Run.End;
        f.Advance(arrival-1);
        x=c.Run.X;y=c.Run.Y;
        f.Advance(arrival);
        Check(c.Run.Phase==1&&!c.Run.Encounter&&Near(x,y)&&Near(goal.X,goal.Y)&&c.Run.Dead.Count==0,
            "detour reaches original contract without battle");
        Issue(f,"patrol","recall");
        f.Advance(f.Now+1);
        Check(c.Run.Phase==3&&Near(goal.X,goal.Y),"return from detour begins at destination");
        f.Advance(c.Run.End);
        Check(c.Run.Phase==4&&Near(home.X,home.Y)&&c.Units.Count==4,"return from detour reaches home");
    }

    static void EmergencyQueue()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"rescue","join");
        var c=f.Player(0);
        c.Buildings[0].Level=2;
        c.Buildings.Add(new WarBuilding{Id=c.Next(),Kind=1,Level=2,X=5,Y=5});
        for(int i=0;i<5;i++)c.Units.Add(new WarUnit{Id=c.Next(),Kind=1});
        c.Trained=6;c.Gold=WarData.Prices[8];
        Issue(f,"rescue","train",8,1);
        long originalEnd=c.Jobs.Single().End;
        f.Advance(Epoch+17000);
        c.Tickets=160;
        Check(c.Gold==0&&c.Capacity-c.Count==2&&WarRules.Foot(c)==0,"emergency queue preconditions");
        Issue(f,"rescue","train",0,2);
        Check(c.Tickets==0&&c.Gold==0&&c.Capacity==c.Count,"rescue consumes only tickets and two open slots");
        long training=WarRules.TrainTime(f,c,0)*1000L,first=f.Now+training;
        f.Advance(first-1);
        Check(c.Units.Count==5,"no instant completion");
        f.Advance(first);
        Check(c.Units.Count(u=>u.Kind==0)==1&&c.Units.Count==6,"first rescue squad precedes engineer");
        f=Reload(f);c=f.Player(0);
        f.Advance(first+training);
        Check(c.Units.Count(u=>u.Kind==0)==2&&c.Units.Count==7&&c.Jobs.Single().Kind==8,
            "second rescue squad precedes engineer across restart");
        long resumedEnd=originalEnd+2*training;
        f.Advance(resumedEnd-1);
        Check(c.Units.Count==7,"engineer paused during both rescue orders");
        f.Advance(resumedEnd);
        Check(c.Units.Count==8&&c.Units.Count(u=>u.Kind==8)==1&&c.Jobs.Count==0,
            "engineer preserves elapsed production time");
    }

    static void LateSupport()
    {
        var f=WarFront.Create(Epoch);
        Issue(f,"first","join");
        f.Advance(Epoch+7*WarFront.DayMs);
        var host=f.Player(0);
        host.Built=900;host.LastContract=f.Now;
        Issue(f,"late","join",1);
        var c=f.Profiles.Single(p=>p.Owner=="late").Company;
        Check(f.Speed(c.Seat)==2&&WarRules.Payout(f,c,0,-1,false)==360,"opening contracts use flat rewards");
        c.Stage=2;
        Check(WarRules.Payout(f,c,2,-1,false)==1320&&WarRules.Payout(f,c,2,0,false)==900,"support is NPC only");
        c.CatchupGold=820;
        Check(WarRules.Payout(f,c,2,-1,false)==740,"catch-up gold ceiling");
        c.Built=900;
        Check(f.Speed(c.Seat)==1&&WarRules.Payout(f,c,2,-1,false)==660,"threshold closes support");
    }

    internal static void Run()
    {
        FieldVisibility();TerrainVisibility();ForestFire();ForestAmbush();RidgeFire();Deployments();Battles();LandingLosses();NationalObjectives();
        FirstSorties(14);FirstSorties(28);Cooperative();Relief();Raid();
        WallLines();StrategicMap();LegacyMap();MarchSpeedUpgrade();MarchContinuity();EmergencyQueue();LateSupport();
        PlayerNavigation();MixedConvoyRecall();MovingContacts();ContactReinforcements();ContactVolunteers();
        ParallelColumns();ColumnAid();JointColumnAid();
        JointSiteAssault();JointBaseAssault();AssaultArrivalOrder();AssaultRecalls();
        NpcAssaultMarch();SeparateNpcAssaults();NpcAssaultRaid();
        AttackCallOrders();AttackCallSite();AttackCallRoad();AttackCallRaid();
        NpcCoalitionMarch();NpcCoalitionRaid();NpcCoalitionInterrupted();
        DefenseCallOrders();DefenseCallEscalation();DefenseCallAborted();DefenseCallRaid();DefenseCallSite();
        HomeRaidAutoSettings();HomeRaidAutoToggle();HomeRaidAutoRetry();HomeRaidAutoPvp();
        HomeRaidSelective();HomeRaidSelectiveToggle();HomeRaidResume();HomeRaidReserves();HomeRaidReserveTarget();HomeRaidResumeLate();
        HomeRaidRefillSettings();HomeRaidTraining();HomeRaidTrainingTarget();HomeRaidImmediateTarget();
        HomeRaidOrders();HomeRaidColumns();HomeRaidLate();HomeRaidQueued();
        HomeRaidAmbush();HomeRaidDetour();HomeRaidInterrupted();
        LegacyNpcOrders();NpcRoadNetwork();NpcExpeditions();NpcContracts();NpcReinforcement();
        NpcInterception(false);NpcInterception(true);SupportOrders();SupportedRaid();SupportTooLate();
        RequestRelief();ReliefInNpcBattle();
    }
}
