using Coast;
using static Coast.Kind;

// Simulate a winning route on each campaign battlefield using ordinary player
// orders, treasury limits and production slots, with the opposing AI enabled.
internal static class OperationReplays
{
    static readonly Kind[] Rotation={Tank,Heli,Destroyer,Tank,Fighter,Hybrid,Artillery};

    public static void Main()
    {
        for(int i=0;i<TheaterOperation.All.Length;i++)
        {
            var m=new StrategyMatch(true,i);
            int ambushes=0;
            m.Fired+=u=>{if(u.team==2&&u.ambushTick==m.Ticks)ambushes++;};
            Play(m);if(i==0)foreach(var u in m.Units)Console.WriteLine($"team {u.team} {u.kind} {u.tile.col},{u.tile.row} {u.goal?.site?.name} {u.fireMode}");
            if(!m.Won){Console.WriteLine($"FAIL {m.mission} {m.Time} bases {m.Owned(1)}:{m.Owned(2)}");continue;}
            Console.WriteLine($"PASS {m.mission} {m.Time:0.00}s  enemy ambush shots={ambushes}");
        }
    }

    static void Play(StrategyMatch m)
    {
        // Opening purchases at the port, rear base and forward outpost,
        // then offset in the replenishment cycle (-1 for an armored column).
        var (naval,rear,front,offset)=m.mission switch {
            2 =>(AA,Artillery,Tank,-1),
            3 or 6 or 15 or 17 =>(AA,Tank,Tank,-1),
            9 =>(Hybrid,Tank,Tank,-1),
            7 or 10 or 12=>(Tank,AA,Tank,-1),
            11=>(AA,Fighter,Tank,-1),
            16 or 18=>(Tank,Tank,Tank,1),
            _=>(Tank,Tank,m.mission==1?Artillery:Tank,-1)
        };
        var sites=m.Bases;
        var blue=m.Units.Where(u=>u.team==1).ToArray();
        bool flank=m.mission is 6 or 7 or 10 or 11 or 12 or 15 or 17 or 19;
        bool north=m.mission is 1 or 6;
        void Send(StrategyUnit u,int goal)
        {
            if(u?.hp>0)m.Order(u,sites[goal].tile);
        }
        void Buy(int site,Kind kind,int goal)
        {
            var b=sites[site];
            while(b.tier<Rules.Tier(kind))
                if(!m.Upgrade(b,1))return;
            Send(m.Produce(b,kind,1),goal);
        }
        Send(blue[0],2);Send(blue[1],3);Send(blue[2],4);
        Send(blue[3],north?2:flank?7:5);Send(blue[4],flank?7:4);
        if(m.mission==19){Send(blue[5],7);Send(blue[6],2);Send(blue[7],7);}
        Buy(0,naval,flank?2:4);Buy(1,rear,flank?3:5);
        Buy(0,Tank,4);Buy(1,Infantry,3);
        if(sites.Count>6&&sites[6].team==1)Buy(6,front,flank?(north?7:3):2);
        for(int second=0;second<300&&!m.Finished;second++)
        {
            if(second==(flank?32:26)){Send(blue[0],4);Send(blue[1],5);}
            if(second>15&&second%5==0)
            {
                foreach(var b in sites.Where(b=>b.team==1))
                {
                    var goal=sites.Where(s=>s.team==2).MinBy(s=>s.tile.Distance(b.tile));
                    var kind=offset<0?Tank:Rotation[(b.built+offset)%Rotation.Length];
                    if(m.Units.Count(u=>u.team==1&&u.CanCapture)<3)kind=Infantry;
                    Buy(sites.IndexOf(b),kind,sites.IndexOf(goal));
                }
                foreach(var u in m.Units.Where(u=>u.team==1&&u.goal==null&&u.tile.site?.captor!=1))
                {
                    var goal=sites.Where(s=>s.team==2&&(!Rules.Sea(u.kind)||s.port))
                        .MinBy(s=>s.tile.Distance(u.tile));
                    if(goal!=null)m.Order(u,goal.tile);
                }
            }
            for(int tick=0;tick<Battle.Hz;tick++)m.Tick();
        }
    }
}

