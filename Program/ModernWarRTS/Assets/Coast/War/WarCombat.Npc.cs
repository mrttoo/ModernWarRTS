using System;
using System.Collections.Generic;

namespace Coast
{
    // Only the units that fit a player formation fight. Other members of the
    // column remain in reserve and cannot take combat losses.
    public static class WarNpcTactics
    {
        const int Infantry=0, Tank=1, Gun=2, Battleship=3, LandingCraft=4,
            Fighter=5, Bomber=6, Airlift=7, Engineer=8, AntiTank=9, Heavy=11, Frigate=13;
        const int FirstReinforcement=201;

        // Stable local IDs make the deployment independent of the company that
        // owns it. The record, including each opposing guard, is sufficient for
        // WarRecord.Replay to reconstruct the exact encounter.
        static readonly int[] Landing={Battleship,LandingCraft,Infantry,Tank,Infantry,Gun};
        static readonly int[] Port={Battleship,Frigate,Infantry,Tank,Infantry,Gun};
        static readonly int[] Airborne={Fighter,Airlift,Infantry,Infantry,Bomber,Fighter};
        static readonly int[] Armor={Tank,Infantry,Gun,Infantry,Tank,Gun};
        static readonly int[] Battery={Gun,Infantry,Tank,Infantry,Tank,Gun};
        static readonly int[] Fortress={Heavy,Infantry,Gun,Engineer,Infantry,Tank};
        static readonly int[] AirSupport={Gun,Bomber,Infantry,Tank,Infantry,Heavy};
        static readonly int[] Foot={Infantry,Infantry,Infantry,Infantry,Infantry,Infantry};

        internal static bool AirRaid(WarFront world,WarExpedition e)=>
            e.Mission==13&&e.Kind==Gun&&world.Seats[e.Seat].Orders>=5;

        static int[] Formation(WarFront world,WarExpedition e)=>e.Mission switch
        {
            5=>Landing, 6=>Port, 7=>Airborne, 8=>Fortress,
            13 when AirRaid(world,e)=>AirSupport,
            _=>e.Kind==Tank?Armor:e.Kind==Gun?Battery:Foot
        };

        // Semantic inputs only, including the battlefield seed's site ID.
        // The fixed radices cover every formation, tier and post size. The
        // time, company names and other reserves never affect WarCombat.
        public static long Key(WarFront world,WarExpedition e)
        {
            long k=((e.Mission*32L+(e.Site+1))*16+e.Kind)*16+e.Count;
            k=k*2+(AirRaid(world,e)?1:0);
            if(e.Target>=0)
            {
                var d=world.Seats[e.Target];
                return ((k*4+d.Level)*8+d.Orders)*16+Math.Min(4,d.Strength);
            }
            if(e.Site>=0)
            {
                var s=world.Sites[e.Site];
                return k*512+(s.Nation<0?0:1+s.Garrison);
            }
            return k*512;
        }

        // The strategic map counts the whole formation, not just the lead
        // model or the subset that fits on the tactical field.
        internal static int ColumnKind(WarFront world,WarExpedition e,int index)
        {
            if(e.ReliefStart>0)return index==0?e.Kind:e.ReliefSecond;
            if(e.Survivors!=null&&index<e.Survivors.Count)return e.Survivors[index].Kind;
            var kinds=Formation(world,e);
            return index<kinds.Length?kinds[index]:Infantry;
        }

        // Reserve troops also travel in the column. Once a column has
        // fought, its survivors replace the original template completely.
        public static List<WarUnit> Column(WarFront world,WarExpedition e)
        {
            if(e.Survivors is {Count:>0})return e.Survivors.ConvertAll(u=>u.Copy());
            var units=new List<WarUnit>(e.Count);
            for(int i=0;i<e.Count;i++)
                units.Add(new WarUnit{Id=i+1,Kind=ColumnKind(world,e,i)});
            return units;
        }

        public static WarRecord Contact(long now,List<WarUnit> first,List<WarUnit> second)
        {
            return new WarRecord{Start=now,Mission=14,Site=-1,Defenses=new List<WarBuilding>(),
                Squad=WarCombat.ContactLine(first),Guards=WarCombat.ContactLine(second)};
        }

        internal static int Field(WarExpedition e)
        {
            if(e.Path==null||e.Path.Count==0)return 0;
            var point=e.Path[e.Path.Count-1];
            return WarCover.Battlefield(point.X,point.Y);
        }

        public static WarRecord Create(WarFront world,WarExpedition e)
        {
            var r=new WarRun{Mission=e.Mission,Site=e.Site,Squad=Column(world,e)};
            int cap=WarCombat.MaxUnits(e.Mission);
            if(r.Squad.Count>cap)r.Squad.RemoveRange(cap,r.Squad.Count-cap);
            WarCombat.Recommend(r);
            if(e.Target>=0&&!e.HomeRaid)BuildBase(r,world.Seats[e.Target]);
            else if(e.Site>=0&&e.Mission==1)
            {
                var s=world.Sites[e.Site];
                int guards=s.Nation<0?3:2;
                for(int i=0;i<guards;i++)Guard(r,Infantry);
                if(s.Nation>=0)
                    for(int i=0;i<s.Garrison;i++)
                        Guard(r,i==0?AntiTank:Tank,FirstReinforcement+i);
            }
            if(r.Guards.Count>0)
                WarCombat.Recommend(new WarRun{Mission=3,Squad=r.Guards});
            return new WarRecord{Start=e.Start,Mission=e.Mission,Site=e.Site,FieldCell=Field(e),
                Squad=r.Squad,Guards=r.Guards,Defenses=r.Defenses};
        }

        static void Guard(WarRun r,int kind,int id=0)=>
            r.Guards.Add(new WarUnit{Id=id>0?id:101+r.Guards.Count,Kind=kind,Guard=true});

        internal static void BuildBase(WarRun r,WarSeat d)
        {
            // NPCs store their construction tier instead of a player layout.
            // Keep the command post entrance at (12,10) clear for capture.
            void Place(int kind,int x,int y,int level=1)
            {
                int id=r.Defenses.Count+1;
                r.Defenses.Add(new WarBuilding{Id=id,Priority=id,Kind=kind,Level=level,X=x,Y=y});
            }
            Place(0,11,7,d.Level);
            Place(13,9,10);
            Place(1,7,7);
            if(d.Orders>=2)Place(2,15,6);
            if(d.Level>=2)
            {
                Place(9,15,9);
                Place(14,15,11);
                for(int x=8;x<=15;x++)
                    if(x!=11&&x!=12)Place(11,x,14);
                Place(12,11,14);
            }
            if(d.Orders>=4)Place(3,10,0);
            if(d.Orders>=5)
            {
                Place(4,4,4);
                Place(15,7,10);
            }
            int guards=Math.Min(d.Strength,1+d.Level);
            for(int i=0;i<guards;i++)Guard(r,Infantry);
        }

        // Permanent post guards do not consume the additional soldiers sent
        // from company barracks. Only charge losses to the matching roster.
        public static int GarrisonLosses(WarCombat battle)
        {
            if(battle.Mission!=1)return 0;
            int count=0;
            foreach(var a in battle.Actors)
                if(a.Support==0&&a.Enemy&&a.Kind>=0&&a.Hp<=0&&a.UnitId>=FirstReinforcement)count++;
            return count;
        }

        public static (int Attackers,int Defenders) Losses(WarCombat battle)
        {
            int attackers=0,defenders=0;
            foreach(var a in battle.Actors)
            {
                // Player reinforcements have their own casualty ledger.
                if(a.Support!=0||a.Kind<0||a.Objective||a.Hp>0)continue;
                if(a.Enemy)defenders++;
                else if(a.UnitId>0)attackers++;
            }
            return (attackers,defenders);
        }
    }
}
