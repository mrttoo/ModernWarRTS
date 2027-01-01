using System;
using System.Collections.Generic;

namespace Coast
{
    public sealed partial class WarFront
    {
        [NonSerialized] List<(int A,int B)>[] mainland;
        [NonSerialized] int mainlandVersion;

        // Terrain, bridges and NPC navigation use the same immutable seat pairs.
        // Keep the result local to this front and rebuild after map migration.
        internal static IEnumerable<(int A,int B)> MainlandRoads(WarFront world,int nation)
        {
            if(world.mainland==null||world.mainlandVersion!=world.MapVersion)
            {
                world.mainland=new List<(int A,int B)>[3];
                world.mainlandVersion=world.MapVersion;
            }
            return world.mainland[nation]??=world.ConnectTowns(nation);
        }

        // Keep only Gabriel edges: the closed disc whose diameter is the road
        // must be empty. These cannot cross and include a minimum spanning tree.
        List<(int A,int B)> ConnectTowns(int nation)
        {
            const int count=32;
            int home=nation*count;
            var candidates=new List<(float LengthSquared,int A,int B)>();
            var hops=new int[count,count];
            var degree=new int[count];
            for(int i=0;i<count;i++)
            for(int j=i+1;j<count;j++)
            {
                hops[i,j]=hops[j,i]=count;
                var a=Seats[home+i];
                var b=Seats[home+j];
                bool clear=true;
                for(int k=0;k<count;k++)
                {
                    if(k==i||k==j)continue;
                    var p=Seats[home+k];
                    if((p.X-a.X)*(p.X-b.X)+(p.Y-a.Y)*(p.Y-b.Y)>0)continue;
                    clear=false;
                    break;
                }
                float dx=b.X-a.X,dy=b.Y-a.Y;
                if(clear)candidates.Add((dx*dx+dy*dy,i,j));
            }

            // Add the shortest links between disconnected towns first.
            // Tuple sorting breaks equal-distance ties by seat ID.
            candidates.Sort();
            var roads=new List<(int A,int B)>(37);
            void Connect(int a,int b)
            {
                roads.Add((home+a,home+b));
                degree[a]++;
                degree[b]++;
                for(int i=0;i<count;i++)
                for(int j=i+1;j<count;j++)
                {
                    int via=1+Math.Min(hops[i,a]+hops[b,j],hops[i,b]+hops[a,j]);
                    if(via<hops[i,j])hops[i,j]=hops[j,i]=via;
                }
            }
            foreach(var road in candidates)
                if(hops[road.A,road.B]==count)Connect(road.A,road.B);

            // Up to six short bypasses reconnect dead ends and avoid long
            // detours without turning the road network into a dense mesh.
            while(roads.Count<37)
            {
                float best=0;
                int a=-1,b=-1;
                foreach(var road in candidates)
                {
                    int i=road.A,j=road.B;
                    if(hops[i,j]<=1||degree[i]>=4||degree[j]>=4)continue;
                    int benefit=Math.Min(6,hops[i,j])+(degree[i]==1?2:0)+(degree[j]==1?2:0);
                    float score=benefit/road.LengthSquared;
                    if(score<=best)continue;
                    best=score;
                    a=i;
                    b=j;
                }
                if(a<0)break;
                Connect(a,b);
            }
            return roads;
        }
    }
}
