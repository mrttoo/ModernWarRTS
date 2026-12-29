using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        static StrategyTile Across(StrategyMatch match,StrategyTile t,int edge)
        {
            int x=t.col,y=t.row,offset=y&1;
            return edge switch
            {
                0=>match.Tile(x+offset,y-1),
                1=>match.Tile(x+1,y),
                2=>match.Tile(x+offset,y+1),
                3=>match.Tile(x+offset-1,y+1),
                4=>match.Tile(x-1,y),
                _=>match.Tile(x+offset-1,y-1)
            };
        }

        readonly StrategyTile[] adjacentSight=new StrategyTile[6];
        readonly Color[] fogCorners=new Color[6];
        bool[] surveyed;
        bool[] fogEdges;
        static float Shade(StrategyMatch match,StrategyTile tile)=>
            !match.Visible(tile)?1f:match.GroundVisible(tile)?0f:.49f;
        // Clockwise from the top vertex, in StageHex.Neighbor order.
        static readonly int[] stageEdges={2,0,4,5,1,3};
        readonly float[] adjacentFog=new float[6];
        static float Shade(Battle.Visibility view)=>view==Battle.Visibility.Hidden?1f:
            view==Battle.Visibility.Canopy?.49f:0f;

        void DrawStageFog(Battle battle)
        {
            var vision=battle.PlayerVision();
            int first=StageHex.Index(1,Stages.Get(battle.Stage).board.firstRow);
            var shadow=Hex(0x081937,.74f);
            var eye=cam.transform.position;
            // Pull every vertex along its perspective ray so the overlay covers
            // trees and ridges but still lands on the same projected tile edges.
            const float lift=.026f;
            for(int id=first;id<StageHex.Size;id++)
            {
                float dark=Shade(vision[id]);
                for(int i=0;i<6;i++)
                {
                    int next=StageHex.Neighbor(id,stageEdges[i]);
                    adjacentFog[i]=next<first?dark:Shade(vision[next]);
                }
                for(int i=0;i<6;i++)
                {
                    var corner=shadow;
                    corner.a*=(dark+adjacentFog[(i+5)%6]+adjacentFog[i])/3f;
                    fogCorners[i]=corner;
                }
                var fill=shadow;
                fill.a*=dark;
                var center=Vector3.Lerp(Field.At(StageHex.Center(id)),eye,lift);
                for(int i=0;i<6;i++)
                {
                    var a=center+Corner(i)*(StageHex.Radius*(1-lift));
                    var b=center+Corner(i+1)*(StageHex.Radius*(1-lift));
                    pen.FogSector(center,a,b,fill,fogCorners[i],fogCorners[(i+1)%6]);
                }
            }
        }

        void DrawVision(StrategyMatch match,StrategyBase home,StrategyUnit selected,int count)
        {
            // Offset the overlay along the orthographic view ray so it shades trees,
            // raised terrain and water without shifting away from the grid.
            // Preserve the projected hex footprint under either projection.
            bool perspective=ShipView||FollowingStrike;
            float ratio=perspective?.16f:0;
            var lift=perspective?cam.transform.position*ratio:-cam.transform.forward*2.6f;
            var origin=count==1&&selected?.team==match.LocalTeam?selected.Location:count==0&&home?.team==match.LocalTeam?home.tile:null;
            int radius=count==1&&selected!=null?StrategyMatch.Sight(selected):match.BaseSight(home?.tier??1);
            if(origin!=null)
                foreach(var t in match.Tiles)
                    surveyed[t.id]=match.CanSurvey(origin,t,radius,count==1&&selected.Air);
            int reach=match.TurretsEnabled&&count==0&&origin!=null?StrategyBase.TurretRange(home.tier):0;
            var shadow=Hex(0x081937,.74f);
            if(fogEdges==null||fogEdges.Length!=match.Tiles.Length)fogEdges=new bool[match.Tiles.Length];
            System.Array.Clear(fogEdges,0,fogEdges.Length);
            foreach(var tile in match.Tiles)
            {
                if(match.GroundVisible(tile))continue;
                fogEdges[tile.id]=true;
                foreach(int id in tile.neighbors)fogEdges[id]=true;
            }
            foreach(var tile in match.Tiles)
            {
                bool rim=origin!=null&&surveyed[tile.id];
                bool rangeEdge=reach>0&&origin.Distance(tile)==reach;
                if(!rim&&!rangeEdge&&!fogEdges[tile.id])continue;
                var center=tile.center;
                if(!perspective&&!mapFootprint.Contains(new Vector2(center.x,center.z)))continue;
                center.y=0;
                center=center*(1-ratio)+lift;
                float dark=Shade(match,tile);
                for(int i=0;i<6;i++)
                {
                    var across=adjacentSight[i]=Across(match,tile,i);
                    adjacentFog[i]=across==null?dark:Shade(match,across);
                }
                // The three hexes touching a corner share its opacity.
                for(int i=0;i<6;i++)
                {
                    float sum=dark+adjacentFog[(i+5)%6]+adjacentFog[i];
                    var ink=shadow;
                    ink.a*=sum/3f;
                    fogCorners[i]=ink;
                }
                var fill=shadow;
                fill.a*=dark;
                for(int i=0;i<6;i++)
                {
                    var a=center+Corner(i)*(1-ratio);
                    var b=center+Corner(i+1)*(1-ratio);
                    pen.FogSector(center,a,b,fill,fogCorners[i],fogCorners[(i+1)%6]);
                    if(rangeEdge&&(adjacentSight[i]==null||origin.Distance(adjacentSight[i])>reach))
                        pen.Line(Vector3.Lerp(center,a,.9f),Vector3.Lerp(center,b,.9f),.054f,Gold);
                    if(rim&&(adjacentSight[i]==null||!surveyed[adjacentSight[i].id]))
                        pen.Line(a,b,.044f,Hex(0x6DF5FF,.94f));
                }
            }
        }
    }
}
