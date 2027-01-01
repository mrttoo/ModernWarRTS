using System;

namespace Coast
{
    public sealed partial class WarCombat
    {
        const int Side=24;
        [NonSerialized] int[] terrain,queue,first;
        [NonSerialized] int terrainTick;
        [NonSerialized] bool hasObstacles;
        static int Bound(int lo,int n,int hi)=>Math.Max(lo,Math.Min(hi,n));
        static float Between(float lo,float n,float hi)=>Math.Max(lo,Math.Min(hi,n));
        static int Cell(float n)=>Bound(0,(int)(n+.5f),Side-1);
        static float Length(float x,float y)=>(float)Math.Sqrt(x*x+y*y);
        static float Distance(WarActor a,WarActor b)=>Length(a.X-b.X,a.Y-b.Y);
        static float Gap(WarActor a,WarActor b)=>Length(
            Math.Max(0,Math.Abs(a.X-b.X)-(b.Width-1)*.5f),
            Math.Max(0,Math.Abs(a.Y-b.Y)-(b.Height-1)*.5f));
        static bool Foot(int kind)=>kind==Infantry||kind==Sapper||kind==AT;
        static bool Soldier(WarActor a)=>a.Kind>=0&&!a.Objective;
        static bool FixedWing(WarActor a)=>a.Kind==Jet||a.Kind==Bomber||a.Kind==Airlift;
        int FloorY=>Raid?0:4;
        int MaxY=>Raid?23:19;

        // Occupied tiles are rebuilt after deserialization and after any collapse.
        // Path-search buffers are scratch space, never part of a saved battle.
        void Refresh()
        {
            if(terrain==null)
            {
                terrain=new int[Side*Side]; first=new int[Side*Side]; queue=new int[Side*Side];
            }
            else if(terrainTick==Ticks)return;
            Array.Clear(terrain,0,terrain.Length);
            hasObstacles=false;
            foreach(var a in Actors)
            {
                if(!a.Alive||a.Building<0)continue;
                hasObstacles=true;
                int x=Cell(a.X-(a.Width-1)*.5f),y=Cell(a.Y-(a.Height-1)*.5f);
                for(int j=y;j<y+a.Height&&j<Side;j++)
                    for(int i=x;i<x+a.Width&&i<Side;i++)terrain[i+j*Side]=a.Id;
            }
            terrainTick=Ticks;
        }
        bool Solid(int x,int y,WarActor unit)
        {
            if(x<0||y<FloorY||x>=Side||y>MaxY)return true;
            var wall=Actor(terrain[x+Side*y]);
            return wall!=null && !(wall.Building==Gate&&unit!=null&&unit.Enemy==wall.Enemy);
        }
        bool CanEnter(int x,int y,WarActor a)
        {
            if(Solid(x,y,a))return false;
            if(!Raid || Foot(a.Kind) || a.Kind<0)return true;
            // A vehicle needs a two-cell breach. Infantry can squeeze through one tile.
            return !(Solid(x-1,y,a)&&Solid(x+1,y,a)||Solid(x,y-1,a)&&Solid(x,y+1,a));
        }
        void FindSpace(ref int x,ref int y,int domain=0)
        {
            Refresh();
            int score=int.MaxValue,tx=Cell(x),ty=Cell(y);
            int bottom=domain==1?0:FloorY,top=domain==1?FloorY-1:MaxY;
            for(int j=bottom;j<=top;j++)
                for(int i=0;i<Side;i++)
                {
                    int d=(x-i)*(x-i)+(y-j)*(y-j);
                    if(d>=score||domain==0&&Solid(i,j,null))continue;
                    bool free=true;
                    foreach(var u in Actors)
                        if(u.Alive&&u.Domain==domain&&Cell(u.X)==i&&Cell(u.Y)==j){free=false;break;}
                    if(free){score=d;tx=i;ty=j;}
                }
            x=tx;y=ty;
        }

        // Super-sample the line between centers for direct weapons. Ignore the
        // firing and target footprints and the friendly side of an open gate.
        WarActor Blocker(WarActor a,WarActor target)
        {
            if(!hasObstacles||a.Domain==2||target.Domain==2||Indirect(a))return null;
            int count=(int)(Math.Max(Math.Abs(target.X-a.X),Math.Abs(target.Y-a.Y))*3)+1;
            for(int i=1;i<count;i++)
            {
                float t=i/(float)count, y=a.Y+(target.Y-a.Y)*t;
                if(y<FloorY-.5f)continue;
                int actor=terrain[Cell(a.X+(target.X-a.X)*t)+Side*Cell(y)];
                if(actor==0||actor==a.Id||actor==target.Id)continue;
                var obstacle=Actor(actor);
                if(obstacle.Building!=Gate||obstacle.Enemy!=a.Enemy)return obstacle;
            }
            return null;
        }

        // Breadth-first search returns a single waypoint, not a stored path.
        // Inaccessible objectives lead to the nearest reachable tile along the wall.
        static readonly int[] DX={1,0,-1,0,1,1,-1,-1},DY={0,1,0,-1,1,-1,1,-1};
        void Waypoint(WarActor a,float x,float y)
        {
            int sx=Cell(a.X),sy=Cell(a.Y),goalX=Cell(x),goalY=Cell(y);
            int start=sx+Side*sy,head=0,tail=0;
            Array.Clear(first,0,first.Length);
            first[start]=start+1; queue[tail++]=start;
            int best=start,nearest=(sx-goalX)*(sx-goalX)+(sy-goalY)*(sy-goalY);
            while(head<tail && nearest>0)
            {
                int at=queue[head++],px=at%Side,py=at/Side;
                for(int d=0;d<8;d++)
                {
                    int nx=px+DX[d],ny=py+DY[d],node=nx+ny*Side;
                    if(nx<0||ny<FloorY||nx>=Side||ny>MaxY||first[node]!=0)continue;
                    if(!CanEnter(nx,ny,a))continue;
                    if(d>=4&&(Solid(px,ny,a)||Solid(nx,py,a)))continue;
                    first[node]=at==start?node+1:first[at];
                    queue[tail++]=node;
                    int score=(nx-goalX)*(nx-goalX)+(ny-goalY)*(ny-goalY);
                    if(score<nearest){nearest=score;best=node;}
                }
            }
            if(best==start)return;
            int step=first[best]-1;
            a.NextX=step%Side; a.NextY=step/Side;
            a.HasWaypoint=true;
        }

        void Face(WarActor a,float dx,float dy)
        {
            float len=Length(dx,dy);
            if(len>.0001f){a.DirX=dx/len;a.DirY=dy/len;}
        }

        void Walk(WarActor a,float x,float y,float speed)
        {
            x=Between(0,x,23); y=Between(FloorY,y,MaxY);
            // As soon as a unit enters its waypoint tile, choose the next one.
            // Requiring the exact center deadlocks two squads on the same path.
            if(!a.HasWaypoint||Cell(a.X)==Cell(a.NextX)&&Cell(a.Y)==Cell(a.NextY))
            {
                a.HasWaypoint=false;
                if(Cell(a.X)!=Cell(x)||Cell(a.Y)!=Cell(y))
                {
                    if(Raid || Blocked(a,x,y))Waypoint(a,x,y);
                }
                if(!a.HasWaypoint&&!CanEnter(Cell(x),Cell(y),a))return;
            }
            float dx=(a.HasWaypoint?a.NextX:x)-a.X,dy=(a.HasWaypoint?a.NextY:y)-a.Y;
            float len=Length(dx,dy);
            if(len<.01f)return;
            float scale=Math.Min(1,speed/(Hz*len));
            float nx=a.X+dx*scale,ny=a.Y+dy*scale;
            if(Solid(Cell(nx),Cell(ny),a)){a.HasWaypoint=false;return;}
            Face(a,dx,dy);
            a.X=nx;a.Y=ny;a.Moving=true;
        }

        bool Blocked(WarActor a,float x,float y)
        {
            if(!hasObstacles)return false;
            int count=(int)(Math.Max(Math.Abs(a.X-x),Math.Abs(a.Y-y))*2)+1;
            for(int i=1;i<=count;i++)
            {
                float t=(float)i/count;
                if(Solid(Cell(a.X+(x-a.X)*t),Cell(a.Y+(y-a.Y)*t),a))return true;
            }
            return false;
        }

        void Sail(WarActor a,float x,float y)
        {
            y=Between(Raid?-3:0,y,FloorY-1); x=Between(0,x,23);
            float dx=x-a.X,dy=y-a.Y,d=Length(dx,dy);
            if(d<.05f)return;
            float scale=Math.Min(1,Units[a.Kind].Speed/(Hz*d));
            Face(a,dx,dy);
            a.X+=dx*scale;a.Y+=dy*scale;a.Moving=true;
        }

        // Fixed-wing craft retain forward speed while turning. Holding aircraft
        // orbit their entry zone, and a fighter must line up before taking a shot.
        void Fly(WarActor a,float x,float y,bool orbit)
        {
            float max=Units[a.Kind].Speed;
            if(orbit)
            {
                float phase=Ticks*.05f*max/3.4f+a.Id*1.1f;
                x=Between(2,x,21)+3*(float)Math.Cos(phase);
                y=Between(2,y,MaxY-2)+3*(float)Math.Sin(phase);
            }
            float desired=(float)Math.Atan2(y-a.Y,x-a.X);
            float diff=desired-a.Heading;
            while(diff>Math.PI)diff-=(float)(2*Math.PI);
            while(diff<-Math.PI)diff+=(float)(2*Math.PI);
            float turn=(FixedWing(a)?1.6f:3.1f)/Hz;
            a.Heading+=Between(-turn,diff,turn);
            float cruise=max*(Math.Abs(diff)>.55f?.72f:1);
            a.Speed=Between(Math.Max(max*.45f,a.Speed-.09f),cruise,a.Speed+.12f);
            a.DirX=(float)Math.Cos(a.Heading); a.DirY=(float)Math.Sin(a.Heading);
            a.X+=a.DirX*a.Speed/Hz; a.Y+=a.DirY*a.Speed/Hz; a.Moving=true;
        }

        void Move(WarActor a,float x,float y)
        {
            if(a.Domain==1)Sail(a,x,y);
            else if(a.Domain==2)Fly(a,x,y,false);
            else
            {
                float speed=Units[a.Kind].Speed;
                if(a.Enemy&&Foot(a.Kind))speed*=1+.05f*LevelOf(Housing);
                Walk(a,x,y,speed);
            }
        }

        // Separation is deterministic in stable actor order. Hold orders and
        // units capturing the flag are anchors, so a passing tank cannot push them.
        [NonSerialized] WarActor[] groundContacts,seaContacts;
        void Separate()
        {
            if(groundContacts==null||groundContacts.Length<Actors.Count)
            {
                int size=Actors.Capacity;
                groundContacts=new WarActor[size];seaContacts=new WarActor[size];
            }
            int ground=0,sea=0;
            foreach(var a in Actors)
            {
                if(!a.Alive||a.Building>=0||a.Domain==2)continue;
                bool naval=a.Domain==1;
                var contacts=naval?seaContacts:groundContacts;
                int count=naval?sea++:ground++;
                contacts[count]=a;
                float min=naval?1.05f:.68f;
                for(int j=0;j<count;j++)
                {
                    var b=contacts[j];
                    float dx=a.X-b.X;
                    if(Math.Abs(dx)>=min)continue;
                    float dy=a.Y-b.Y;
                    if(dx*dx+dy*dy>=min*min)continue;
                    float len=Length(dx,dy);
                    if(len<.0001f){dx=1;dy=0;len=.001f;}
                    else{dx/=len;dy/=len;}
                    float push=(min-len)*.5f;
                    Push(a,dx*push,dy*push);
                    Push(b,-dx*push,-dy*push);
                }
            }
        }
        void Push(WarActor a,float dx,float dy)
        {
            if(a.Order==Hold||a.Objective||
               a.Kind==Infantry&&Length(a.X-GoalX,a.Y-GoalY)<.45f)return;
            float x=Between(0,a.X+dx,23),y=a.Y+dy;
            if(a.Domain==1)y=Between(Raid?-3:0,y,FloorY-1);
            else if(Solid(Cell(x),Cell(y),a))return;
            a.X=x;a.Y=Between(a.Domain==1?(Raid?-3:0):FloorY,y,MaxY);
        }
    }
}
