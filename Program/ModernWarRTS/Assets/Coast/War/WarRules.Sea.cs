using System;
using System.Collections.Generic;

namespace Coast
{
    // Shared by the server and chart. A one-cell rim of impassable squares
    // keeps the eight neighbouring offsets valid at the edge of the map.
    internal sealed class WarSea
    {
        const int Step=WarWater.Step, Last=WarFront.MapSize/Step, Stride=Last+3, Size=Stride*Stride;
        static readonly int[] Neighbours={1,Stride,-1,-Stride,Stride+1,Stride-1,1-Stride,-Stride-1};
        internal static readonly WarSea Main=new WarSea();
        readonly bool[] ocean=new bool[Size];
        readonly List<int> coast=new List<int>();
        readonly Search search=new Search();

        static int Cell(int x,int y)=>(y+1)*Stride+x+1;
        static int X(int cell)=>(cell%Stride-1)*Step;
        static int Y(int cell)=>(cell/Stride-1)*Step;
        static WarPoint Point(int cell)=>new WarPoint(X(cell),Y(cell));
        static int Nearest(float x)=>(int)(x/Step+.5f);
        static int Cell(WarPoint p)
        {
            if(p==null||!(p.X>=0&&p.X<=WarFront.MapSize&&p.Y>=0&&p.Y<=WarFront.MapSize))return 0;
            return Cell(Nearest(p.X),Nearest(p.Y));
        }

        WarSea()
        {
            // Flood orthogonally so two basins touching at a corner are
            // never mistaken for a channel. Retain just the largest basin.
            var label=new int[Size];
            for(int y=0;y<=Last;y++)
            for(int x=0;x<=Last;x++)
                if(WarWater.IsSea(x,y))label[Cell(x,y)]=-1;
            var queue=new int[Size];
            int largest=0,area=0;
            for(int first=0;first<Size;first++)
            {
                if(label[first]!=-1)continue;
                label[first]=first;
                queue[0]=first;
                int count=1;
                for(int i=0;i<count;i++)
                for(int j=0;j<4;j++)
                {
                    int next=queue[i]+Neighbours[j];
                    if(label[next]!=-1)continue;
                    label[next]=first;
                    queue[count++]=next;
                }
                if(count>area){largest=first;area=count;}
            }
            if(area==0)throw new InvalidOperationException("No navigable sea on the strategic map.");
            for(int i=0;i<Size;i++)
            {
                if(label[i]!=largest)continue;
                ocean[i]=true;
                for(int j=0;j<4;j++)
                    if(label[i+Neighbours[j]]!=largest){coast.Add(i);break;}
            }
        }

        internal WarPoint Anchorage(float x,float y)
        {
            int nearest=Cell(Nearest(Math.Max(0,Math.Min(WarFront.MapSize,x))),
                             Nearest(Math.Max(0,Math.Min(WarFront.MapSize,y))));
            if(ocean[nearest])return Point(nearest);
            // From land the closest navigable cell is always on the coast.
            // Row-major iteration breaks exact ties identically on each host.
            double best=double.PositiveInfinity;
            foreach(int i in coast)
            {
                double dx=X(i)-x,dy=Y(i)-y;
                double distance=dx*dx+dy*dy;
                if(distance>=best)continue;
                nearest=i;best=distance;
            }
            return Point(nearest);
        }

        // Traverse every square intersected by the segment, including both
        // adjacent squares at exact corner crossings. A recall can put either
        // endpoint between grid centres. Compare cross products without division.
        internal bool Clear(WarPoint a,WarPoint b)
        {
            int from=Cell(a),to=Cell(b);
            if(!ocean[from]||!ocean[to])return false;
            int sx=Math.Sign(X(to)-X(from)),sy=Math.Sign(Y(to)-Y(from));
            double dx=Math.Abs((double)b.X-a.X),dy=Math.Abs((double)b.Y-a.Y);
            double tx=Math.Abs(X(from)+sx*(Step/2)-(double)a.X)*dy;
            double ty=Math.Abs(Y(from)+sy*(Step/2)-(double)a.Y)*dx;
            while(from!=to)
            {
                bool moreX=from%Stride!=to%Stride,moreY=from/Stride!=to/Stride;
                bool moveX=moreX&&(!moreY||tx<=ty);
                bool moveY=moreY&&(!moreX||ty<=tx);
                if(moveX&&moveY&&(!ocean[from+sx]||!ocean[from+sy*Stride]))return false;
                if(moveX){from+=sx;tx+=Step*dy;}
                if(moveY){from+=sy*Stride;ty+=Step*dx;}
                if(!ocean[from])return false;
            }
            return true;
        }

        internal WarPoint[] Sail(WarPoint from,WarPoint to)
        {
            int start=Cell(from),goal=Cell(to);
            if(!ocean[start]||!ocean[goal])
                throw new ArgumentException("Sea routes must start and finish at navigable anchorages.");
            if(start==goal)return new[]{from};
            if(Clear(from,to))return new[]{from,to};
            // Reuse one scratch heap across campaigns. Direct crossings,
            // anchorage lookups and visibility checks never touch the heap.
            lock(search)return search.Route(this,start,goal);
        }

        // Integer octile A* with an indexed min-heap. Each cell occurs at
        // most once in the open set. Negative indices denote closed cells.
        sealed class Search
        {
            readonly int[] heap=new int[Size],index=new int[Size],parent=new int[Size],cost=new int[Size];
            readonly long[] priority=new long[Size];
            int count;

            void Offer(int node,int previous,int length,int goal)
            {
                int slot=index[node];
                if(slot<0||slot>0&&cost[node]<=length)return;
                parent[node]=previous;cost[node]=length;
                int dx=Math.Abs(node%Stride-goal%Stride),dy=Math.Abs(node/Stride-goal/Stride);
                int h=10*Math.Max(dx,dy)+4*Math.Min(dx,dy);
                // Prefer less distance remaining, then smaller cell ID.
                priority[node]=((long)(length+h)<<32)+((long)h<<16)+node;
                if(slot==0)slot=++count;
                while(slot>1&&priority[heap[slot/2]]>priority[node])
                {
                    int above=heap[slot/2];
                    heap[slot]=above;index[above]=slot;
                    slot/=2;
                }
                heap[slot]=node;index[node]=slot;
            }

            int Pop()
            {
                int node=heap[1],last=heap[count--];
                index[node]=-1;
                if(count==0)return node;
                int slot=1;
                while(slot*2<=count)
                {
                    int child=slot*2;
                    if(child<count&&priority[heap[child+1]]<priority[heap[child]])child++;
                    int below=heap[child];
                    if(priority[below]>=priority[last])break;
                    heap[slot]=below;index[below]=slot;
                    slot=child;
                }
                heap[slot]=last;index[last]=slot;
                return node;
            }

            internal WarPoint[] Route(WarSea sea,int start,int goal)
            {
                Array.Clear(index,0,index.Length);
                count=0;
                Offer(start,0,0,goal);
                while(count>0)
                {
                    int at=Pop();
                    if(at==goal)break;
                    for(int j=0;j<Neighbours.Length;j++)
                    {
                        int delta=Neighbours[j],next=at+delta;
                        if(!sea.ocean[next]||index[next]<0)continue;
                        if(j>=4)
                        {
                            int row=delta<0?-Stride:Stride;
                            if(!sea.ocean[at+row]||!sea.ocean[next-row])continue;
                        }
                        Offer(next,at,cost[at]+(j<4?10:14),goal);
                    }
                }
                if(index[goal]>=0)throw new InvalidOperationException("Disconnected maritime route.");

                // Reuse the heap to unwind the route. Pull each straight
                // section taut before emitting its next bend.
                int top=0;
                for(int i=goal;i!=start;i=parent[i])heap[top++]=i;
                var result=new List<WarPoint>{Point(start)};
                var probe=new WarPoint();
                while(top>0)
                {
                    int next=top-1;
                    while(next>0)
                    {
                        probe.X=X(heap[next-1]);probe.Y=Y(heap[next-1]);
                        if(!sea.Clear(result[result.Count-1],probe))break;
                        next--;
                    }
                    result.Add(Point(heap[next]));
                    top=next;
                }
                return result.ToArray();
            }
        }
    }
}
