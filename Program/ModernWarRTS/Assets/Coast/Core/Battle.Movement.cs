using System;
using UnityEngine;

namespace Coast
{
    // Odd rows are shifted half a cell. Save files keep their original column / row addresses.
    internal static class StageHex
    {
        public const int Width=17, Deploy=8, LastRow=8, SeaRow=-1, Rows=LastRow-SeaRow+1, Size=Width*Rows;
        public const float MidX=(Width+1)*.5f, Pitch=.8660254f, Radius=.57735027f;
        public static float Offset(int row)=>(row&1)==0?-.25f:.25f;
        public static Vector2 Center(int col,int row)=>new Vector2(col+Offset(row),row);
        public static int Row(int id)=>id/Width+SeaRow;
        public static Vector2 Center(int id)=>Center(id%Width+1,Row(id));
        public static int Index(int col,int row)=>col<1||col>Width||row<SeaRow||row>LastRow?-1:(row-SeaRow)*Width+col-1;
        public static int Index(Vector2 p)
        {
            int row=Mathf.RoundToInt(p.y);
            return Index(Mathf.RoundToInt(p.x-Offset(row)),row);
        }
        public static float Distance(Vector2 a,Vector2 b)
        {
            float dy=Mathf.Abs(a.y-b.y);
            return Mathf.Max(dy,Mathf.Abs(a.x-b.x)+.5f*dy);
        }
        public static int Neighbor(int id,int side)
        {
            int y=Row(id),x=id%Width+1;
            if(side<2)return Index(x+(side==0?1:-1),y);
            return Index(x+(y&1)-(side&1),y+(side<4?-1:1));
        }
    }

    public sealed partial class Battle
    {
        internal const float TravelScale=1.8f*Rules.MovementScale;
        readonly int[] route=new int[StageHex.Size], first=new int[StageHex.Size];
        readonly int[] cost=new int[StageHex.Size];
        readonly bool[] occupied=new bool[StageHex.Size];

        bool CanTarget(FighterUnit u,FighterUnit other)=>u.enemy?
            EnemyCanHit(u.kind,other.kind):Rules.CanAttack(u.kind,other.kind);

        // Units launched together may share a path. Other formations still reserve both ends.
        void BlockOccupied(FighterUnit u)
        {
            Array.Clear(occupied,0,occupied.Length);
            foreach(var other in Units)
            {
                if(other==u||!other.alive||Rules.Air(other.kind))continue;
                if(u!=null&&!u.enemy&&!other.enemy&&other.start==u.start)continue;
                int id=other.originCell;
                if(id>=0)occupied[id]=true;
                if(other.nextCell>=0)occupied[other.nextCell]=true;
            }
        }

        int NextStep(FighterUnit u,FireMove fireMove=FireMove.None,bool allowFire=false)
        {
            bool escape=fireMove==FireMove.Escape;
            bool sea=Rules.Sea(u.kind);
            bool surface=false,any=false;
            if(fireMove==FireMove.None)foreach(var other in Units)
            {
                if(!other.alive||u.enemy==other.enemy||!CanTarget(u,other))continue;
                any=true;
                if(!Rules.Air(other.kind)){surface=true;break;}
            }
            if(fireMove==FireMove.None&&!any)return u.originCell;
            BlockOccupied(u);
            if(fireMove==FireMove.Return&&occupied[u.fireOrigin])return u.originCell;
            bool avoid=wreckFires.PrepareRoutes();
            float ticksPerHex=Hz/(u.spec.speed*TravelScale);
            Array.Fill(first,-1);
            int start=u.originCell;
            first[start]=route[0]=start;
            cost[start]=0;
            int count=1;
            int best=start;
            float score=escape?wreckFires.Danger(start,Ticks):float.MaxValue;
            while(count>0)
            {
                int id=route[--count];
                var p=StageHex.Center(id);
                if(escape)
                {
                    int risk=wreckFires.Danger(id,Ticks);
                    if(risk==0)return first[id];
                    if(risk<score){score=risk;best=id;}
                }
                else if(fireMove==FireMove.Return)
                {
                    if(id==u.fireOrigin)return first[id];
                }
                else foreach(var target in Units)
                {
                    if(!target.alive||u.enemy==target.enemy||!CanTarget(u,target))continue;
                    if(surface&&target.kind==Kind.Fighter)continue;
                    float d=StageHex.Distance(p,target.pos);
                    if(d>=u.min&&d<=u.range&&FireLane(u,id,target))return first[id];
                    float gap=d<u.min?u.min-d:d>u.range?d-u.range:d*.01f;
                    if(gap<score){score=gap;best=id;}
                }
                for(int side=0;side<6;side++)
                {
                    // Prefer the forward neighbor when several firing positions tie.
                    int neighbor=StageHex.Neighbor(id,u.enemy?side^1:side);
                    if(neighbor<0||first[neighbor]>=0||occupied[neighbor])continue;
                    if(!sea&&!allowFire&&Woods.cells.Count>0&&Woods.Unsafe(neighbor,Ticks,
                       id==start?(int)Math.Ceiling(ticksPerHex/stage.board.Speed(neighbor)):0))continue;
                    if(fireMove==FireMove.Return&&avoid&&wreckFires.Burning(neighbor,Ticks))continue;
                    if(sea!=(StageHex.Row(neighbor)<=0)||(!sea&&stage.board[neighbor]==GroundType.Water))continue;
                    if(stage.boss&&neighbor==StageHex.Index(7,0))continue;
                    // All entries to a cell cost the same, so the first settled predecessor is optimal.
                    first[neighbor]=id==start?neighbor:first[id];
                    cost[neighbor]=cost[id]+stage.board.Cost(neighbor);
                    if(avoid&&wreckFires.Affected(neighbor))
                    {
                        // Stage movement starts this tick. Damage follows Location at mid-hop.
                        int prior=(int)StageHex.Distance(StageHex.Center(start),StageHex.Center(neighbor))-1;
                        int entry=(int)Math.Ceiling(ticksPerHex*.5f/stage.board.Speed(neighbor));
                        int arrival=Ticks+prior*(int)Math.Ceiling(ticksPerHex/1.35f)+entry-1;
                        cost[neighbor]+=10*wreckFires.Detour(neighbor,arrival);
                    }
                    int slot=count++;
                    while(slot>0&&cost[route[slot-1]]<=cost[neighbor])
                    {
                        route[slot]=route[slot-1];
                        slot--;
                    }
                    route[slot]=neighbor;
                }
            }
            if(escape&&!allowFire&&Woods.Hot(start,Ticks))return NextStep(u,fireMove,true);
            return first[best];
        }

        void EscapeFire(FighterUnit u)
        {
            bool escape=wreckFires.PrepareRoutes()&&wreckFires.Danger(u.originCell,Ticks)>0;
            if(!escape)
            {
                if(wreckFires.Burning(u.fireOrigin,Ticks))return;
                if(u.originCell==u.fireOrigin)
                {
                    if(!u.ambushAfterFire)u.fireOrigin=-1;
                    return;
                }
            }
            if(Ticks<u.nextPlan)return;
            int next=NextStep(u,escape?FireMove.Escape:FireMove.Return);
            if(next==u.originCell){u.nextPlan=Ticks+4;return;}
            if(u.originCell==u.fireOrigin&&(u.Ambushing||u.AfterAmbush))u.ambushAfterFire=true;
            u.status=escape?"화재 대피":"원위치 복귀";
            u.fireMode=FireMode.Auto;
            u.target=null;
            u.nextCell=next;
            u.hop=0;
        }

        void Advance(FighterUnit u)
        {
            if(Rules.Air(u.kind))
            {
                FighterUnit nearest=null;
                float distance=float.MaxValue;
                foreach(var target in Units)
                {
                    if(!target.alive||u.enemy==target.enemy||!CanTarget(u,target))continue;
                    float d=(u.pos-target.pos).sqrMagnitude;
                    if(d<distance){distance=d;nearest=target;}
                }
                if(nearest==null)return;
                u.dir=(nearest.pos-u.pos).normalized;
                u.pos=Vector2.MoveTowards(u.pos,nearest.pos,u.spec.speed*Rules.MovementScale/Hz);
                u.moving=true;
                u.status="접근";
                return;
            }
            if(u.nextCell<0)
            {
                if(Ticks<u.nextPlan)return;
                int next=NextStep(u);
                if(next==u.originCell){u.nextPlan=Ticks+4;u.status="대열 대기";return;}
                u.fireMode=FireMode.Auto;
                u.nextCell=next;
                u.hop=0;
            }
            var from=StageHex.Center(u.originCell);
            var to=StageHex.Center(u.nextCell);
            float speed=u.spec.speed*TravelScale*stage.board.Speed(u.nextCell);
            u.hop=Mathf.Min(1,u.hop+speed/Hz);
            u.dir=(to-from).normalized;
            u.pos=Vector2.Lerp(from,to,u.hop);
            u.moving=true;
            if(!u.escapingFire)u.status=u.dir.x<0&&!u.enemy?"거리 확보":"전진";
            if(u.hop>=1){u.originCell=u.nextCell;u.nextCell=-1;}
        }
    }
}
