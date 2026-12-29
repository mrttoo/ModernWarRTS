using System;
using System.Collections.Generic;

namespace Coast
{
    internal enum GroundType { Plain, Forest, Hill, Road, Water, Bridge }

    internal sealed partial class StrategyMatch
    {
        // Short tidal channels connect to the existing sea. The south end stays open
        // as an alternative land route if a bridge is defended.
        int Inlet=>mission switch
        {
            0 or 2=>14, 4 or 16 or 17=>10, 7=>13, 9 or 11 or 18=>9,
            10 or 13=>8, 15 or 19=>7, _=>-1
        };

        void BuildTerrain()
        {
            var west=Bases[0].tile;
            var east=Bases[4].tile;
            if(Inlet>=0)
            {
                int row=Math.Max(6+mission%2,Operation.Shore(Inlet)+1);
                row=Math.Max(row,Math.Max(Operation.Shore(Inlet-1),Operation.Shore(Inlet+1)));
                var bridge=Tile(Inlet,row);
                bridge.SetTerrain(GroundType.Bridge);
                var left=Tile(Inlet-1,row);
                var right=Tile(Inlet+1,row);
                Pave(west,left);
                Link(left,bridge);
                Link(bridge,right);
                Pave(right,east);
            }
            else
            {
                Pave(west,Bases[2].tile);
                Pave(Bases[2].tile,east);
            }
            Pave(Bases[1].tile,Bases[3].tile);
            Pave(Bases[3].tile,Bases[5].tile);
            if(mission%3==1)Pave(Bases[2].tile,Bases[3].tile);
            if(mission%3==2&&mission>=4)Pave(Bases[6].tile,Bases[1].tile);

            // Resolve the same two-hex patches on every retry. Keep starting
            // deployment rings, garrisons and paved routes free of cover.
            foreach(var t in Tiles)
            {
                if(t.sea||t.site!=null||t.roads!=null)continue;
                bool open=false;
                foreach(var b in Bases)
                    if(b.team!=0&&t.Distance(b.tile)<=1){open=true;break;}
                if(open)continue;
                // The first operation offers a covered approach to the bridge
                // between its fast coastal road and the southern supply line.
                if(mission==0)
                {
                    if(t.row==6&&t.col is 9 or 10){t.SetTerrain(GroundType.Hill);continue;}
                    if(t.row is 7 or 8&&t.col is 8 or 9){t.SetTerrain(GroundType.Forest);continue;}
                }
                int q=t.col-t.row/2;
                int seed=mission+(scenario?.terrainSeed??0)*101;
                uint patch=TerrainSample(q>>1,t.row>>1,seed+1)%100;
                if(TerrainSample(q,t.row,seed+74)%5==0)continue;
                int hills=Region==1?28:Region==2?24:18;
                int trees=Region==1?25:Region==3?48:39;
                if(patch<hills)t.SetTerrain(GroundType.Hill);
                else if(patch>=100-trees)t.SetTerrain(GroundType.Forest);
            }
        }
        static uint TerrainSample(int x,int y,int seed)
        {
            unchecked
            {
                uint value=(uint)x*73856093u^(uint)y*19349663u^(uint)seed*83492791u;
                value^=value>>16;
                value*=0x7feb352du;
                return value^(value>>15);
            }
        }
        static void Link(StrategyTile a,StrategyTile b)
        {
            void Add(StrategyTile from,StrategyTile to)
            {
                from.roads??=new List<StrategyTile>(3);
                if(!from.roads.Contains(to))from.roads.Add(to);
                if(from.site==null&&!from.sea)from.SetTerrain(GroundType.Road);
            }
            Add(a,b);
            Add(b,a);
        }
        void Pave(StrategyTile start,StrategyTile goal)
        {
            Array.Fill(parent,-1);
            int head=0,tail=1;
            queue[0]=start.id;
            parent[start.id]=start.id;
            while(head<tail)
            {
                var here=Tiles[queue[head++]];
                if(here==goal)break;
                foreach(int id in here.neighbors)
                {
                    if(parent[id]>=0||Tiles[id].sea)continue;
                    parent[id]=here.id;
                    queue[tail++]=id;
                }
            }
            if(parent[goal.id]<0)return;
            for(var t=goal;t!=start;t=Tiles[parent[t.id]])Link(t,Tiles[parent[t.id]]);
        }
    }
}
