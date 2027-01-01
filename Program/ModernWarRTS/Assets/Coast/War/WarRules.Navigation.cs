using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        internal sealed partial class NpcRoads
        {
            // Keep the actual polylines, in both directions, alongside the NPC
            // first-hop table. Player route costs also depend on current owners.
            const int Capital=Count;
            readonly List<(int To,WarPoint[] Line,float Cost)>[] edges=new List<(int,WarPoint[],float)>[Count+1];

            void Connect(int a,int b,WarPoint[] line,bool bridge,float length)
            {
                var mode=bridge?WarLeg.Bridge:WarLeg.Road;
                var forward=new WarPoint[line.Length-1];
                var reverse=new WarPoint[forward.Length];
                for(int i=0;i<forward.Length;i++)
                {
                    var p=line[i+1];var q=line[line.Length-2-i];
                    forward[i]=new WarPoint(p.X,p.Y,mode);
                    reverse[i]=new WarPoint(q.X,q.Y,mode);
                }
                (edges[a]??=new()).Add((b,forward,length));
                (edges[b]??=new()).Add((a,reverse,length));
            }

            void ConnectCapital(WarFront w)
            {
                var c=w.Sites[21];
                var goal=new WarPoint(c.X,c.Y);
                for(int i=0;i<3;i++)
                for(int j=5;j<=6;j++)
                {
                    int post=Border+i*7+j;
                    Connect(post,Capital,new[]{points[post],goal},true,Dist(points[post],goal));
                }
            }

            // Local drills stop along a road instead of projecting a point
            // towards a distant border, which can put the objective at sea.
            internal void Local(List<WarPoint> path,int seat,int mission)
            {
                var list=edges[seat];
                var leg=list[mission%list.Count];
                foreach(var edge in list)
                    if(edge.To<Border&&(leg.To>=Border||edge.To%3==mission%3))leg=edge;
                var a=points[seat];
                float remaining=leg.Cost*(mission==0?.52f:mission==1?.86f:.31f);
                foreach(var p in leg.Line)
                {
                    float distance=Dist(a,p);
                    if(remaining<=distance)
                    {
                        float t=remaining/distance;
                        path.Add(new WarPoint(a.X+t*(p.X-a.X),a.Y+t*(p.Y-a.Y),p.Mode));
                        return;
                    }
                    path.Add(p);remaining-=distance;a=p;
                }
            }

            internal static int SiteNode(int site)=>site==21?Capital:Border+site;
            internal static int ContractNode(int nation,int mission)=>
                Islands+nation*4+(mission switch{2=>0,7=>1,3=>2,8=>3,_=>throw new ArgumentOutOfRangeException(nameof(mission))});

            internal int Junction(WarPoint p)
            {
                for(int i=0;i<points.Length;i++)
                    if(points[i].X==p.X&&points[i].Y==p.Y)return i;
                return -1;
            }

            internal bool Drive(WarFront w,int nation,List<WarPoint> path,int start,int end,bool safe,bool bypass=false)
            {
                if(start==end)return true;
                var visited=new bool[edges.Length];
                var best=new float[edges.Length];
                var via=new (int Node,WarPoint[] Line)[edges.Length];
                for(int i=0;i<best.Length;i++)best[i]=float.PositiveInfinity;
                best[start]=0;
                while(true)
                {
                    int u=-1;
                    for(int i=0;i<best.Length;i++)
                        if(!visited[i]&&(u<0||best[i]<best[u]))u=i;
                    if(u<0||float.IsInfinity(best[u]))
                    {
                        if(bypass)return false;
                        throw new InvalidOperationException("Unreachable road destination");
                    }
                    if(u==end)break;
                    visited[u]=true;
                    foreach(var (v,line,length) in edges[u])
                    {
                        if(bypass&&u==start&&v==end)continue;
                        // A locked capital may be previewed as a destination,
                        // but cannot be used as a shortcut across the straits.
                        if(visited[v]||v==Capital&&w.Phase<4&&v!=end)continue;
                        float cost=best[u]+length;
                        if(safe&&v!=end)
                        {
                            int owner=v<Border?w.Seats[v].Nation:v<Islands?w.Sites[v-Border].Nation:
                                v==Capital?w.Sites[21].Nation:(v-Islands)/4;
                            if(owner!=nation)cost+=owner<0?1:22;
                        }
                        if(cost>=best[v])continue;
                        best[v]=cost;
                        via[v]=(u,line);
                    }
                }
                var chain=new Stack<WarPoint[]>();
                for(int i=end;i!=start;i=via[i].Node)chain.Push(via[i].Line);
                while(chain.Count>0)path.AddRange(chain.Pop());
                return true;
            }
        }

        static WarPoint LocalDestination(WarFront w,WarSeat seat,int mission)
        {
            var path=new List<WarPoint>();
            (w.Roads??=new NpcRoads(w)).Local(path,seat.Id,mission);
            return path[path.Count-1];
        }

        // The gathering berth lies along the inlet cut into the regional map
        // between the coastal road and the offshore contract harbour.
        internal static WarPoint Berth(WarFront w,int nation)
        {
            var baseCamp=w.Seats[nation*32+1];
            var pier=WarFront.ContractPoint(nation,6);
            float dx=pier.X-baseCamp.X,dy=pier.Y-baseCamp.Y;
            float scale=27/(float)Math.Sqrt(dx*dx+dy*dy);
            return WarSea.Main.Anchorage(baseCamp.X+dx*scale,baseCamp.Y+dy*scale);
        }

        static WarPoint Offshore(WarPoint destination,bool dock)
            =>WarSea.Main.Anchorage(destination.X,destination.Y+(dock?27:0));

        static void AppendSea(List<WarPoint> path,WarPoint end,WarLeg mode)
        {
            var sea=WarSea.Main;
            var from=path[path.Count-1];
            var course=sea.Sail(from,end);
            for(int i=1;i<course.Length;i++)path.Add(new WarPoint(course[i].X,course[i].Y,mode));
        }

        static bool Crossing(WarRun r)=>r.Mission==5||r.Site<0&&(r.Mission==4||r.Mission==6);

        static void SailToGoal(WarFront w,WarRun r,WarPoint goal,List<WarPoint> path,WarLeg mode)
        {
            var end=Offshore(goal,r.Site>=0?w.Sites[r.Site].Kind==2:r.Mission==6);
            int previous=path.Count;
            AppendSea(path,end,mode);
            if(r.Mission==4&&r.Site<0&&Dist(end,goal)>.001f&&WarSea.Main.Clear(end,goal))
            {
                // Finish at the convoy itself without overshooting to a cell centre.
                if(path.Count>previous&&WarSea.Main.Clear(path[path.Count-2],goal))path.RemoveAt(path.Count-1);
                path.Add(new WarPoint(goal.X,goal.Y,mode));
            }
        }

        static List<WarPoint> Navy(WarFront w,int nation,WarRun r,WarPoint goal,int[] stops)
        {
            var start=Berth(w,nation);
            var path=new List<WarPoint>{new WarPoint(start.X,start.Y,WarLeg.Fleet)};
            if(stops!=null)foreach(int id in stops)
            {
                var s=w.Sites[id];
                AppendSea(path,Offshore(new WarPoint(s.X,s.Y),s.Kind==2),WarLeg.Fleet);
            }
            SailToGoal(w,r,goal,path,WarLeg.Fleet);
            if(path.Count==1)path.Add(new WarPoint(start.X,start.Y,WarLeg.Fleet));
            return path;
        }

        static List<WarPoint> Land(WarFront w,WarSeat home,WarRun r,WarPoint goal,int[] stops)
        {
            var roads=w.Roads??=new NpcRoads(w);
            int nation=home.Nation,node=home.Id;
            var path=new List<WarPoint>{new WarPoint(home.X,home.Y)};
            void Go(int to)
            {
                roads.Drive(w,nation,path,node,to,r.Safe);
                node=to;
            }
            if(stops!=null)foreach(int id in stops)Go(NpcRoads.SiteNode(id));
            if(Crossing(r))
            {
                Go(nation*32+1);
                var dock=Berth(w,nation);
                path.Add(new WarPoint(dock.X,dock.Y,WarLeg.Landing));
                SailToGoal(w,r,goal,path,WarLeg.Transport);
                if(r.Mission!=4)path.Add(new WarPoint(goal.X,goal.Y,WarLeg.Landing));
            }
            else if(r.Site>=0)Go(NpcRoads.SiteNode(r.Site));
            else if(r.Target>=0)Go(r.Target);
            else if(r.Mission is 2 or 3 or 7 or 8)Go(NpcRoads.ContractNode(nation,r.Mission));
            else if(r.Mission!=9)
            {
                Go(home.Id);
                roads.Local(path,home.Id,r.Mission);
            }
            if(path.Count==1)path.Add(new WarPoint(home.X,home.Y));
            return path;
        }

        static void Bypass(WarFront w,WarCompany c,WarRun r)
        {
            var road=w.Roads??=new NpcRoads(w);
            int last=-1,at=-1;
            var path=r.Path;
            for(int i=r.Junction;i<path.Count;i++)
            {
                var p=path[i];
                if(i>r.Junction&&(p.Mode==WarLeg.Transport||p.Mode==WarLeg.Fleet))
                {
                    var a=path[i-1];
                    var sea=WarSea.Main;
                    float dx=p.X-a.X,dy=p.Y-a.Y;
                    foreach(int sign in new[]{1,-1})
                    {
                        var q=sea.Anchorage(a.X+dx*.5f+sign*dy*.25f,a.Y+dy*.5f-sign*dx*.25f);
                        if(Dist(a,q)<.5f||Dist(q,p)<.5f||!sea.Clear(a,q)||!sea.Clear(q,p))continue;
                        path.Insert(i,new WarPoint(q.X,q.Y,p.Mode));
                        return;
                    }
                }
                if(p.Mode==WarLeg.Landing||p.Mode==WarLeg.Transport||p.Mode==WarLeg.Fleet)last=-1;
                int node=road.Junction(p);
                if(node<0)continue;
                if(last>=0&&node!=last)
                {
                    var alternate=new List<WarPoint>();
                    if(road.Drive(w,c.Seat/32,alternate,last,node,true,true)&&Length(alternate)<35)
                    {
                        path.RemoveRange(at+1,i-at);
                        path.InsertRange(at+1,alternate);
                        return;
                    }
                }
                last=node;at=i;
            }
            // On an isolated causeway the unit waits out the patrol. The
            // extra contract time still applies, without leaving the deck.
        }

        public static void Plan(WarFront w,WarCompany c,WarRun r,int[] via=null)
        {
            var home=w.Seats[c.Seat];
            var goal=Goal(w,home,r.Mission,r.Site,r.Target);
            bool ground=false,ship=false,plane=false,armedShip=false;
            foreach(var u in r.Squad)
            {
                switch(WarData.Domain(u.Kind))
                {
                    case 0:ground=true;break;
                    case 1:ship=true;armedShip|=u.Kind!=4;break;
                    case 2:plane=true;break;
                }
            }
            r.Fleet=new List<WarPoint>();
            bool airlift=r.Mission==7&&r.Site<0;
            if(r.Mission!=9&&(!ground&&!ship&&plane||airlift))
            {
                r.Path=new List<WarPoint>{new WarPoint(home.X,home.Y)};
                if(via!=null)foreach(int id in via)
                    r.Path.Add(new WarPoint(w.Sites[id].X,w.Sites[id].Y,WarLeg.Air));
                r.Path.Add(new WarPoint(goal.X,goal.Y,WarLeg.Air));
            }
            else if(r.Mission!=9&&!ground&&(ship||r.Mission==4))
                r.Path=Navy(w,home.Nation,r,goal,via);
            else r.Path=Land(w,home,r,goal,via);
            if(r.Mission!=9&&ship&&(ground||airlift)&&(!Crossing(r)||armedShip))
                r.Fleet=Navy(w,home.Nation,r,goal,via);
            r.Leg=1;r.X=r.Path[0].X;r.Y=r.Path[0].Y;
            if(r.Fleet.Count>0){r.FleetLeg=1;r.FleetX=r.Fleet[0].X;r.FleetY=r.Fleet[0].Y;}
        }

        public static List<WarPoint> Route(WarFront w,WarCompany c,int m,int site,int target,bool safe,
            int[] via=null,List<WarUnit> squad=null)
        {
            var r=new WarRun{Mission=m,Site=site,Target=target,Safe=safe};
            if(squad!=null)r.Squad=squad;
            Plan(w,c,r,via);
            return r.Path;
        }
    }
}
