using UnityEngine;

namespace Coast
{
    public sealed partial class Battle
    {
        internal ForestFires<FighterUnit> Woods=>wreckFires.forest;
        internal bool ForestCover(int id)=>id>=0&&stage.board[id]==GroundType.Forest&&!Woods.Charred(id,Ticks);

        void IgniteForest(Shot shot)
        {
            int cell=StageHex.Index(shot.dest);
            if(cell<0||stage.board[cell]!=GroundType.Forest||!Woods.Ignite(cell,Ticks,shot.source))return;
            for(int i=0;i<6;i++)
            {
                int next=StageHex.Neighbor(cell,i);
                if(next>=0&&stage.board[next]==GroundType.Forest)
                    Woods.Ignite(next,Ticks+ForestFires<FighterUnit>.Spread,shot.source);
            }
        }

        void UpdateForest()
        {
            if(Woods.cells.Count==0)return;
            Woods.Expire(Ticks);
            foreach(var unit in Units)
            {
                if(!unit.alive||Rules.Air(unit.kind)||Rules.Sea(unit.kind))continue;
                if(Woods.Charred(unit.fireOrigin,Ticks))unit.ambushAfterFire=false;
                if(unit.nextCell>=0)
                {
                    if(Woods.Hot(unit.nextCell,Ticks)&&!Woods.Hot(unit.originCell,Ticks))
                    {
                        (unit.originCell,unit.nextCell)=(unit.nextCell,unit.originCell);
                        unit.hop=1-unit.hop;
                    }
                    continue;
                }
                if(unit.escapingFire||!Woods.Hot(unit.originCell,Ticks))continue;
                unit.fireOrigin=unit.originCell;
                unit.nextPlan=Ticks;
                unit.target=null;
            }
        }

        void BurnForest()
        {
            if(Woods.cells.Count==0)return;
            foreach(var u in Units)
            {
                if(u.pending>=u.hp||Rules.Air(u.kind)||Rules.Sea(u.kind)||!Woods.Pulse(u.Location,Ticks))continue;
                Hit(Woods.Source(u.Location),u,ForestFires<FighterUnit>.Damage(u.kind),false);
            }
        }
    }
}
