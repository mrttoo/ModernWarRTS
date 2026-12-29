using Coast;
using static Coast.Kind;

// Simulate a winning route on each campaign battlefield using ordinary player
// orders, treasury limits and production slots, with the opposing AI enabled.
internal static class OperationReplays
{
    public static void Run()
    {
        for(int i=0;i<TheaterOperation.All.Length;i++)Run(i);
    }

    public static void Run(int mission)
    {
        var m=new StrategyMatch(true,mission);
        int ambushes=0;
        m.Fired+=u=>{if(u.team==2&&u.ambushTick==m.Ticks)ambushes++;};
        Play(m);
        if(!m.Won)throw new Exception($"Campaign replay failed: {m.Operation.name} " +
            $"({(m.Finished?"defeat":"timeout")} at {m.Time:0.00}s, bases {m.Owned(1)} vs {m.Owned(2)})");
        Console.WriteLine($"PASS {m.Operation.name} {m.Time:0.00}s  enemy ambush shots={ambushes}");
    }

    enum Advance { Nearest, WestFirst, SouthFirst }

    // Keep infantry in every production cycle. On contested fronts, send all
    // reinforcements down one axis instead of splitting by distance from home.
    static (Kind[] rotation, Advance advance) Plan(int mission)=>mission switch
    {
        1 or 9 or 11 or 14 => ([Tank,Infantry],Advance.Nearest),
        6 or 8 or 15 => ([Infantry,Tank],Advance.WestFirst),
        10 => ([Tank,Infantry,Heli],Advance.WestFirst),
        4 => ([Infantry,Tank],Advance.SouthFirst),
        12 => ([Tank,Infantry,Infantry],Advance.SouthFirst),
        7 => ([Infantry,Infantry,Heli],Advance.Nearest),
        13 => ([Heli,Infantry,Tank],Advance.SouthFirst),
        18 => ([Infantry,Heli],Advance.WestFirst),
        19 => ([Tank,Infantry,Infantry],Advance.Nearest),
        _ => ([Heli,Infantry],Advance.Nearest)
    };

    // Compare difficulty settings with identical, deliberately infrequent inputs.
    public static void Measure(int level)
    {
        int wins=0,losses=0;
        for(int i=0;i<TheaterOperation.All.Length;i++)
        {
            var m=new StrategyMatch(true,i);
            m.SetCampaignLevel(level);
            Play(m,relaxed:true);
            if(m.Won)wins++;
            losses+=m.Losses;
            Console.WriteLine($"mission {i+1} {(m.Won?"win":m.Finished?"defeat":"timeout")} seconds {m.Time:0.00} losses {m.Losses}");
        }
        Console.WriteLine($"level {level} wins {wins}/{TheaterOperation.All.Length} losses {losses}");
    }

    static void Play(StrategyMatch m,bool relaxed=false)
    {
        var (rotation,advance)=Plan(m.mission);
        if(relaxed){rotation=[Infantry,Tank];advance=Advance.Nearest;}
        // Reinforce contested approaches before investing in higher tiers.
        bool extendedOpening=m.mission is 7 or 17 or 19;
        int openingUnits=extendedOpening?6:2;
        int orderInterval=extendedOpening?3:2;

        void Dispatch(StrategyUnit u)
        {
            // Air defense cannot attack a fortified base. Escort a friendly
            // strike unit instead, keeping naval escorts with the fleet.
            if(!Rules.CanAttack(u.kind,HQ))
            {
                var ally=m.Units.Where(a=>a.team==1&&Rules.CanAttack(a.kind,HQ)&&
                        Rules.Sea(a.kind)==Rules.Sea(u.kind))
                    .MinBy(a=>a.tile.Distance(u.tile));
                if(ally!=null)m.Order(u,ally.tile,ally);
                return;
            }

            // Only infantry can capture. Revisit neutral depots if the first
            // squad was diverted or killed. Try the next target on a blocked route.
            int Priority(StrategyBase b)=>b.team==0?b.tile.Distance(u.tile):advance switch
            {
                Advance.WestFirst=>b.tile.col,
                Advance.SouthFirst=>-b.tile.row,
                _=>b.tile.Distance(u.tile)
            };
            var targets=m.Bases.Where(b=>b.team==0?u.CanCapture:b.team==2&&(!Rules.Sea(u.kind)||b.port))
                .OrderBy(b=>b.team).ThenBy(Priority);
            foreach(var b in targets)
                if(m.Order(u,b.tile,attackMove:!u.CanCapture))return;
        }

        void Reinforce(StrategyBase b)
        {
            // Field the opening force before investing in income and base defense.
            var kind=rotation[b.built%rotation.Length];
            int tier=b.built+b.production.Count>=openingUnits?StrategyBase.MaxTier:Rules.Tier(kind);
            // Keep the existing production line active while construction runs.
            if(b.tier<tier&&!b.Upgrading)
            {
                if(b.gold<b.UpgradeCost||!m.Upgrade(b,1))return;
            }
            if(b.tier<Rules.Tier(kind))return;
            if(b.production.Count>0||b.gold<Rules.Get(kind).cost)return;
            var job=m.QueueProduction(b,kind,1);
            if(!relaxed&&job!=null)job.completed=(_,u)=>Dispatch(u);
        }

        for(int second=0;second<420&&!m.Finished;second++)
        {
            if(relaxed?second>=20&&second%10==0:second%orderInterval==0)
            {
                foreach(var b in m.Bases)if(b.team==1)Reinforce(b);
                foreach(var u in m.Units)
                {
                    // Preserve fire evacuation and return, active captures and escorts.
                    if(u.team!=1||u.fireOrigin!=null||u.tile.site?.captor==1||u.Escorting)continue;
                    if(u.goal==null||u.goal.site?.team==1)Dispatch(u);
                }
            }
            for(int tick=0;tick<Battle.Hz;tick++)m.Tick();
        }
    }
}
