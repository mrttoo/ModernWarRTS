using System;
using System.Collections.Generic;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        public const int HillBonus=2, ForestDetection=2, ExposureSeconds=5;
        public static int Sight(Kind kind)=>kind switch
        {
            Kind.Infantry=>4, Kind.Tank=>3, Kind.Artillery=>2, Kind.Rocket=>2,
            Kind.AA=>5, Kind.Hybrid=>3, Kind.Destroyer=>4,
            Kind.Heli=>6, Kind.Fighter=>7, Kind.Frigate=>5, Kind.Escort=>6,
            Kind.HQ=>4, _=>3
        };

        public int BaseSight(int tier)=>Conditions.Sight(Sight(Kind.HQ))+(TierSightEnabled?tier-1:0);

        static int SightAt(StrategyUnit u,StrategyTile tile)=>u.conditions.Sight(Sight(u.kind))+
            (u.Ground&&tile.terrain==GroundType.Hill?HillBonus:0);
        public static int Sight(StrategyUnit u)=>SightAt(u,u.Location);

        // One bit per player. Team numbers themselves are not bit masks. A distant forest
        // can be in sight without revealing the troops under its canopy.
        struct Visibility { public int sky,surface,units; }
        readonly Visibility[] vision;
        int SightMask(int team)=>1<<(team<0?LocalTeam:team);
        public bool ObservedByEnemy(StrategyUnit u)
        {
            ref var view=ref vision[u.Location.id];
            int observers=u.Air?view.sky:view.units;
            if(ExposureLeft(u)>0)observers|=view.surface;
            return (observers&~(1<<u.team))!=0;
        }
        public bool Visible(StrategyTile tile,int team=-1)=>tile!=null&&(vision[tile.id].surface&SightMask(team))!=0;
        public bool GroundVisible(StrategyTile tile,int team=-1)=>(vision[tile.id].units&SightMask(team))!=0;
        public int ExposureLeft(StrategyUnit u)=>u.InForest?Math.Max(0,u.exposedUntil-Ticks):0;
        public bool LocationVisible(StrategyUnit u,int team=-1)
        {
            if(team<0)team=LocalTeam;
            if(u.team==team)return true;
            var tile=u.Location;
            if(u.Air)return (vision[tile.id].sky&SightMask(team))!=0;
            // Gunfire gives away this unit, never its silent stackmates or a position behind a ridge.
            return GroundVisible(tile,team)||Visible(tile,team)&&ExposureLeft(u)>0;
        }
        public bool Spotted(StrategyUnit unit,int team=-1)=>
            unit!=null&&unit.hp>0&&LocationVisible(unit,team);

        // All boards use the same axial offsets. Cache the intervening cells,
        // not their terrain, so the two directions always test the same hills.
        const int RayLimit=SurvivalColumns+SurvivalRows/2;
        static readonly (int q,int r)[,][] rays=BuildRays();
        static (int q,int r)[,][] BuildRays()
        {
            var table=new (int q,int r)[2*RayLimit+1,2*SurvivalRows+1][];
            var cells=new List<(int,int)>();
            for(int x=-RayLimit;x<=RayLimit;x++)
            for(int y=-SurvivalRows;y<=SurvivalRows;y++)
            {
                cells.Clear();
                // The cross product measures distance to the center line.
                // Compare it with the largest projection of a hex vertex.
                int span=Math.Max(Math.Abs(2*x+y),Math.Max(Math.Abs(x+2*y),Math.Abs(x-y)));
                bool alongEdge=x==y||x==-2*y||y==-2*x;
                for(int q=Math.Min(0,x);q<=Math.Max(0,x);q++)
                for(int r=Math.Min(0,y);r<=Math.Max(0,y);r++)
                {
                    if((q==0&&r==0)||(q==x&&r==y))continue;
                    int separation=3*Math.Abs(x*r-y*q);
                    if(separation<span||alongEdge&&separation==span)cells.Add((q,r));
                }
                table[x+RayLimit,y+SurvivalRows]=cells.ToArray();
            }
            return table;
        }

        internal static (int q,int r)[] SightRay(int x,int y)=>rays[x+RayLimit,y+SurvivalRows];

        internal bool ClearSight(StrategyTile origin,StrategyTile target)
        {
            int start=origin.col-origin.row/2;
            int x=target.col-target.row/2-start,y=target.row-origin.row;
            foreach(var step in SightRay(x,y))
            {
                int row=origin.row+step.r;
                if(Tile(start+step.q+row/2,row)?.terrain==GroundType.Hill)return false;
            }
            return true;
        }

        public bool CanSurvey(StrategyTile origin,StrategyTile target,int radius,bool airborne)=>
            origin.Distance(target)<=radius&&(airborne||ClearSight(origin,target));

        void Reveal(StrategyTile origin,int team,int radius,bool airborne=false)
        {
            // Enumerate an axial hex disc, converting back to odd-row board columns.
            int q=origin.col-origin.row/2;
            for(int y=Math.Max(0,origin.row-radius);y<=Math.Min(Rows-1,origin.row+radius);y++)
            {
                int dy=y-origin.row,mid=q+y/2;
                int left=Math.Max(0,mid-radius-Math.Min(0,dy));
                int right=Math.Min(Columns-1,mid+radius-Math.Max(0,dy));
                for(int x=left;x<=right;x++)
                {
                    var tile=Tiles[y*Columns+x];
                    ref var sight=ref vision[tile.id];
                    int mask=1<<team;
                    sight.sky|=mask;
                    if((sight.units&mask)!=0)continue;
                    if(!airborne&&!ClearSight(origin,tile))continue;
                    sight.surface|=mask;
                    if(!tile.ForestCover||tile.Distance(origin)<=ForestDetection)sight.units|=mask;
                }
            }
        }

        internal void RefreshVision()
        {
            Array.Clear(vision,0,vision.Length);
            foreach(var b in Bases)
            {
                if(b.rallyLeader!=null&&(b.rallyLeader.hp<=0||b.rallyLeader.team!=b.team))b.DropRallyTarget();
                if(b.team!=0)Reveal(b.tile,b.team,BaseSight(b.tier));
            }
            foreach(var u in Units)if(u.hp>0)
            {
                u.conditions=Conditions;
                Reveal(u.Location,u.team,Sight(u),u.Air);
            }
            // Use the producing side's completed sight map, including allied spotters.
            foreach(var b in Bases)
            {
                if(!b.attackRally)continue;
                if(b.rallyUnit!=null)
                {
                    if(b.rallyUnit.team==b.team||!Spotted(b.rallyUnit,b.team))b.DropRallyTarget();
                }
                else if(b.rallyPoint.site.team==0||b.rallyPoint.site.team==b.team)b.DropRallyTarget();
            }
            foreach(var u in Units)
            {
                if(u.target!=null&&(!Spotted(u.target,u.team)||
                    !HasFireLine(u,u.Location,u.target.Location,u.target.Air)))u.target=null;
                if(u.targetBase!=null&&(!Visible(u.targetBase.tile,u.team)||
                    !HasFireLine(u,u.Location,u.targetBase.tile)))u.targetBase=null;
                if(u.baseDuty)
                {
                    if(!CanAssignToBase(u,u.goal))FinishOrder(u);
                    else if(u.focus!=null&&(!u.CanSupport(u.focus)||u.focus.hp>=u.focus.Spec.hp||
                        u.goal.Distance(u.focus.Location)>SupportRadius||
                        u.kind==Kind.Repair&&u.RepairSite.HP<u.RepairSite.MaxHP))
                    {
                        if(!TryAssignPatient(u))u.ReturnToBase();
                    }
                    else if(u.returningToBase&&u.next==null&&u.tile.Distance(u.goal)<=1)
                        u.returningToBase=false;
                    continue;
                }
                if(u.focus==null)continue;
                if(u.Support&&!u.Escorting&&!u.CanSupport(u.focus)){FinishOrder(u);continue;}
                if(Spotted(u.focus,u.team))u.goal=u.focus.Location;
                else if(u.focus.hp<=0||!Traversable(u.kind,u.goal))FinishOrder(u);
                else u.focus=null; // Continue only to the last observed tile.
            }
        }
    }
}
