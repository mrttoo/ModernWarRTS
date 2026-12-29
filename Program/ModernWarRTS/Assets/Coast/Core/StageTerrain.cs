using System;

namespace Coast
{
    // Built once per mission. Board meshes, picking, fire control and pathfinding use the same cells.
    internal sealed class StageTerrain
    {
        readonly GroundType[] tiles=new GroundType[StageHex.Size];
        readonly int[] costs=new int[StageHex.Size];
        public readonly int firstRow;
        public readonly int river;
        public GroundType this[int id]=>tiles[id];
        public float Height(int id)=>id>=0&&tiles[id]==GroundType.Hill?.16f:0;
        public int Cost(int id)=>costs[id];
        public float Speed(int id)=>tiles[id] is GroundType.Bridge or GroundType.Road?1.35f:
            tiles[id]==GroundType.Hill?.5f:costs[id]==14?.7f:1;
        public int HitChance(int id)=>tiles[id]==GroundType.Forest?60:tiles[id]==GroundType.Hill?40:100;

        public StageTerrain(StageDef info)
        {
            int n=info.number;
            firstRow=info.sea?StageHex.SeaRow:1;
            river=n is 3 or 5 or 8 or 12 or 15 or 18 or 22 or 25 or 27 or 30?StageHex.Deploy+1+n%3:0;
            // Fixed layouts for the first air defence, naval and late jungle battles.
            int layout=n switch {4=>3,6=>1,29=>7,_=>0};
            var random=new Random(50137+941*n+layout);
            // Two winding, continuous routes. Bridges carry both roads across the river.
            int top=2+n%2,bottom=6+n%2;
            for(int x=1;x<=StageHex.Width;x++)
            {
                int prevTop=top,prevBottom=bottom;
                if(x%4==0&&x!=river&&x!=river+1)
                {
                    top=Math.Max(2,Math.Min(3,top+random.Next(-1,2)));
                    bottom=Math.Max(6,Math.Min(7,bottom+random.Next(-1,2)));
                }
                for(int y=firstRow;y<=StageHex.LastRow;y++)
                {
                    int id=StageHex.Index(x,y);
                    bool road=(y==top||y==bottom||y==prevTop||y==prevBottom)&&x>=3&&x<=StageHex.Width-2;
                    var type=GroundType.Plain;
                    if(y<=0)type=GroundType.Water;
                    else if(x==river)type=road?GroundType.Bridge:GroundType.Water;
                    else if(road)type=GroundType.Road;
                    else if(x>=4&&x<=StageHex.Width-2)
                    {
                        int roll=random.Next(100);
                        if(roll<(info.jungle?37:info.desert?12:23))type=GroundType.Forest;
                        else if(roll>=84)type=GroundType.Hill;
                    }
                    tiles[id]=type;
                    costs[id]=type switch
                    {
                        GroundType.Road or GroundType.Bridge=>7, GroundType.Hill=>20,
                        GroundType.Plain when info.Slow(x,y)=>14, _=>10
                    };
                }
            }
        }

        public bool Clear(int from,int to)
        {
            int row=StageHex.Row(from),end=StageHex.Row(to);
            int start=from%StageHex.Width+1-(row>>1);
            int dx=to%StageHex.Width+1-(end>>1)-start;
            foreach(var step in StrategyMatch.SightRay(dx,end-row))
            {
                int y=row+step.r;
                int id=StageHex.Index(start+step.q+(y>>1),y);
                if(id>=0&&tiles[id]==GroundType.Hill)return false;
            }
            return true;
        }
    }

    public sealed partial class Battle
    {
        internal enum Visibility : byte { Hidden, Canopy, Clear }

        int Sight(FighterUnit u,int from)=>StrategyMatch.Sight(u.kind)+
            (!Rules.Air(u.kind)&&stage.board[from]==GroundType.Hill?StrategyMatch.HillBonus:0);

        // Aircraft fly continuously, including beyond the edge of the surface grid.
        // Never use a plane's original takeoff cell as its current position.
        internal Visibility Survey(FighterUnit observer,int from,int to)
        {
            bool flying=Rules.Air(observer.kind);
            var origin=flying?observer.pos:StageHex.Center(from);
            float distance=StageHex.Distance(origin,StageHex.Center(to));
            if(distance>Sight(observer,from)||(!flying&&!stage.board.Clear(from,to)))return Visibility.Hidden;
            return distance>StrategyMatch.ForestDetection&&ForestCover(to)?
                Visibility.Canopy:Visibility.Clear;
        }

        internal bool Sees(FighterUnit observer,int from,FighterUnit target)
        {
            if(Rules.Air(target.kind))
            {
                var origin=Rules.Air(observer.kind)?observer.pos:StageHex.Center(from);
                return StageHex.Distance(origin,target.pos)<=Sight(observer,from);
            }
            var sight=Survey(observer,from,target.Location);
            return sight==Visibility.Clear||sight==Visibility.Canopy&&
                Ticks-target.lastShotTick<StrategyMatch.ExposureSeconds*Hz;
        }

        // Build the overlay only when a frame is drawn, using the same tests as unit detection.
        readonly Visibility[] fog=new Visibility[StageHex.Size];
        int fogTick=-1;
        internal Visibility[] PlayerVision()
        {
            if(fogTick==Ticks)return fog;
            fogTick=Ticks;
            Array.Clear(fog,0,fog.Length);
            foreach(var scout in Units)
            {
                if(scout.enemy||!scout.alive)continue;
                int from=scout.Location;
                int radius=Sight(scout,from);
                var p=Rules.Air(scout.kind)?scout.pos:StageHex.Center(from);
                int left=Math.Max(1,(int)p.x-radius-1),right=Math.Min(StageHex.Width,(int)p.x+radius+1);
                for(int y=Math.Max(stage.board.firstRow,(int)p.y-radius);y<=Math.Min(StageHex.LastRow,(int)p.y+radius);y++)
                for(int x=left;x<=right;x++)
                {
                    int id=StageHex.Index(x,y);
                    if(fog[id]==Visibility.Clear)continue;
                    var view=Survey(scout,from,id);
                    if(view>fog[id])fog[id]=view;
                }
            }
            return fog;
        }

        internal void RefreshSight()
        {
            fogTick=-1;
            foreach(var target in Units)
            {
                if(!target.alive)continue;
                target.spotted=false;
                foreach(var scout in Units)
                    if(scout.enemy!=target.enemy&&scout.alive&&Sees(scout,scout.Location,target))
                    {
                        target.spotted=true;
                        break;
                    }
            }
        }

        internal bool FireLane(FighterUnit shooter,int from,FighterUnit target)
        {
            if(!target.spotted&&!Sees(shooter,from,target))return false;
            return Rules.Air(target.kind)||Rules.Air(shooter.kind)||Rules.Indirect(shooter.kind)||stage.board.Clear(from,target.Location);
        }

        // A stable roll per shot keeps 1x, 2x and replay outcomes identical.
        bool Covered(Shot shot)
        {
            if(Rules.Air(shot.target.kind)||Rules.Sea(shot.target.kind))return false;
            int chance=Woods.Charred(shot.target.Location,Ticks)?100:stage.board.HitChance(shot.target.Location);
            if(chance==100)return false;
            uint roll=unchecked((uint)(shot.id*73856093 ^ Stage*19349663 ^ shot.target.id*83492791));
            roll^=roll>>16;
            return roll%100>=chance;
        }
    }
}
