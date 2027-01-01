using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        internal static List<WarPoint> BaseSupportRoute(WarFront w,int seat,List<WarPoint> target,
            WarPoint to,int domain)
        {
            if(w==null||seat<0||seat>=w.Seats.Count)return new();
            var home=w.Seats[seat];
            var from=domain==1?Berth(w,home.Nation):new WarPoint(home.X,home.Y);
            return SupportRoute(w,null,from,target,to,domain);
        }

        internal static List<WarPoint> SupportRoute(WarFront w,List<WarPoint> source,WarPoint from,
            List<WarPoint> target,WarPoint to,int domain)
        {
            if(w==null||from==null||to==null)return new();
            if(domain==2)return new(){new(from.X,from.Y,WarLeg.Air),new(to.X,to.Y,WarLeg.Air)};
            if(domain==1)
            {
                var sea=WarSea.Main;
                // Old NPC port endpoints can be on the quay itself. Use the
                // adjoining navigable water and keep exact mid-sea positions.
                if(!sea.Clear(from,from))from=sea.Anchorage(from.X,from.Y);
                if(!sea.Clear(to,to))to=sea.Anchorage(to.X,to.Y);
                var path=new List<WarPoint>{new(from.X,from.Y,WarLeg.Fleet)};
                if(!sea.Clear(from,to))
                {
                    // A* uses cell centres. Include both endpoint cells so a
                    // non-centred start or finish cannot cut through a corner.
                    foreach(var p in sea.Sail(from,to))
                        if(Dist(path[path.Count-1],p)>0)path.Add(new WarPoint(p.X,p.Y,WarLeg.Fleet));
                }
                if(path.Count==1||Dist(path[path.Count-1],to)>0)path.Add(new WarPoint(to.X,to.Y,WarLeg.Fleet));
                return path;
            }
            return (w.Roads??=new NpcRoads(w)).Intercept(w,source,from,target,to);
        }

        internal sealed partial class NpcRoads
        {
            static bool OnLeg(WarPoint a,WarPoint b,WarPoint p)
            {
                float x=b.X-a.X,y=b.Y-a.Y;
                float dx=p.X-a.X,dy=p.Y-a.Y;
                float length=x*x+y*y;
                if(length==0)return false;
                float t=Math.Max(0,Math.Min(1,(dx*x+dy*y)/length));
                dx-=t*x;dy-=t*y;
                return dx*dx+dy*dy<.000004f;
            }

            // A recall, ambush or short local drill can clip an edge before
            // the next junction. Recover its complete geometry and bridge tag.
            int Locate(ref List<WarPoint> route,WarPoint p)
            {
                int leg=0;
                if(route!=null)
                    for(int i=1;i<route.Count;i++)
                        if(OnLeg(route[i-1],route[i],p)){leg=i;break;}
                if(leg!=0&&route[leg].Mode==WarLeg.Landing)return leg;
                for(int n=0;n<points.Length;n++)
                foreach(var edge in edges[n])
                {
                    if(edge.To<=n)continue;
                    var a=points[n];
                    for(int i=0;i<edge.Line.Length;i++)
                    {
                        var b=edge.Line[i];
                        if(OnLeg(a,b,p)&&(leg==0||OnLeg(a,b,route[leg-1])&&OnLeg(a,b,route[leg])))
                        {
                            route=new List<WarPoint>(edge.Line.Length+1){points[n]};
                            route.AddRange(edge.Line);
                            return i+1;
                        }
                        a=b;
                    }
                }
                return leg;
            }

            // Look towards both ends of this road, stopping at the first
            // junction or the other column if both are on the same stretch.
            List<(int Node,List<WarPoint> Tail)> Exits(List<WarPoint> road,WarPoint p,WarPoint other)
            {
                var exits=new List<(int,List<WarPoint>)>(2);
                int node=Junction(p);
                if(node>=0)
                {
                    exits.Add((node,new List<WarPoint>{new(p.X,p.Y)}));
                    return exits;
                }
                int leg=Locate(ref road,p);
                if(leg==0)return exits;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var tail=new List<WarPoint>{new(p.X,p.Y)};
                    for(int i=leg;i>0&&i<road.Count;i+=sign)
                    {
                        var a=tail[tail.Count-1];var b=road[sign<0?i-1:i];
                        if(Dist(a,b)==0)continue;
                        bool direct=OnLeg(a,b,other);
                        if(direct)b=other;
                        tail.Add(new WarPoint(b.X,b.Y,road[i].Mode));
                        node=Junction(b);
                        if(!direct&&node<0)continue;
                        exits.Add((direct?-1:node,tail));
                        break;
                    }
                }
                return exits;
            }

            static void ReverseTail(List<WarPoint> path,List<WarPoint> tail)
            {
                for(int i=tail.Count-1;i>0;i--)
                    path.Add(new WarPoint(tail[i-1].X,tail[i-1].Y,tail[i].Mode));
            }

            internal List<WarPoint> Intercept(WarFront w,List<WarPoint> source,WarPoint from,List<WarPoint> target,WarPoint to)
            {
                if(Dist(from,to)==0)return new(){new(from.X,from.Y),new(to.X,to.Y)};
                var starts=Exits(source,from,to);
                var ends=Exits(target,to,from);
                foreach(var a in starts)if(a.Node<0)return a.Tail;
                foreach(var b in ends)if(b.Node<0)
                {
                    var direct=new List<WarPoint>{new(from.X,from.Y)};
                    ReverseTail(direct,b.Tail);
                    return direct;
                }
                List<WarPoint> best=null;
                float cost=float.PositiveInfinity;
                foreach(var a in starts)
                foreach(var b in ends)
                {
                    if(Length(a.Tail)+Length(b.Tail)>=cost)continue;
                    var route=new List<WarPoint>(a.Tail);
                    Drive(w,0,route,a.Node,b.Node,false);
                    ReverseTail(route,b.Tail);
                    float length=Length(route);
                    if(length>=cost)continue;
                    best=route;cost=length;
                }
                return best??new List<WarPoint>();
            }
        }
    }
}
