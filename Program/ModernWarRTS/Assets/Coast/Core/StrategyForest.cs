using System;
using System.Collections.Generic;

namespace Coast
{
    // Indexed by hex. The simulation owns ignition, damage pulses and regrowth
    // even if a client cannot see the projectile or the affected hex.
    internal sealed class ForestFires<T>
    {
        internal const int Spread=5*Battle.Hz/2, Heat=7*Battle.Hz, Recovery=15*Battle.Hz;
        internal readonly List<int> cells=new();
        readonly int[] ignition;
        readonly T[] sources;
        internal ForestFires(int size)
        {
            ignition=new int[size];
            Array.Fill(ignition,-1);
            sources=new T[size];
        }
        internal int Start(int id)=>ignition[id];
        internal T Source(int id)=>sources[id];
        internal bool Charred(int id,int tick)=>id>=0&&ignition[id]>=0&&tick>=ignition[id]&&tick-ignition[id]<Recovery;
        internal bool Hot(int id,int tick)=>Charred(id,tick)&&tick-ignition[id]<Heat;
        // A safe refuge must stay safe until the unit has finished the hop.
        internal bool Unsafe(int id,int tick,int travel)=>ignition[id]>=0&&
            ignition[id]<=tick+travel&&tick-ignition[id]<Heat;
        internal bool Pulse(int id,int tick)=>Hot(id,tick)&&(tick-ignition[id]+1)%(Battle.Hz/2)==0;
        internal static int Damage(Kind kind)=>kind is Kind.Infantry or Kind.Medic?5:3;

        // A direct strike can overtake a spreading fire. Overlapping salvos
        // cannot stack damage or keep resetting the time of the first pulse.
        internal bool Ignite(int id,int start,T source)
        {
            if(ignition[id]>=0&&ignition[id]<=start)return false;
            if(ignition[id]<0)cells.Add(id);
            ignition[id]=start;
            sources[id]=source;
            return true;
        }
        internal void Expire(int tick)
        {
            for(int i=cells.Count-1;i>=0;i--)
            {
                int id=cells[i];
                if(tick-ignition[id]<Recovery)continue;
                sources[id]=default;
                ignition[id]=-1;
                cells.RemoveAt(i);
            }
        }
        internal void Clear()
        {
            foreach(int id in cells){ignition[id]=-1;sources[id]=default;}
            cells.Clear();
        }
    }

    internal sealed partial class StrategyMatch
    {
        internal ForestFires<int> Woods=>wreckFires.forest;

        internal void IgniteForest(StrategyTile tile,int team,int start)
        {
            if(tile.terrain!=GroundType.Forest||!Woods.Ignite(tile.id,start,team))return;
            foreach(int id in tile.neighbors)
                if(Tiles[id].terrain==GroundType.Forest)Woods.Ignite(id,start+ForestFires<int>.Spread,team);
        }

        static void ReverseHop(StrategyUnit u)
        {
            float progress=u.progress;
            (u.tile,u.next)=(u.next,u.tile);
            u.elapsed=Math.Min(u.Duration-1,Rules.Round((1-progress)*u.Duration));
        }

        void UpdateForest()
        {
            if(Woods.cells.Count==0)return;
            foreach(int id in Woods.cells)Tiles[id].Scorched=Woods.Charred(id,Ticks);
            Woods.Expire(Ticks);
            foreach(var u in Units)
            {
                if(!u.Ground)continue;
                if(u.Location.Scorched&&u.HasAmbushOrder)u.fireMode=FireMode.Auto;
                if(u.ambushPost?.Scorched==true)u.ambushPost=null;
                if(u.fireOrigin?.Scorched==true)u.ambushAfterFire=null;
                if(u.next!=null)
                {
                    // A newly ignited destination can invalidate an already reserved
                    // step. Reverse it in place without jumping or releasing either slot.
                    if(Woods.Hot(u.next.id,Ticks)&&!Woods.Hot(u.tile.id,Ticks))
                        ReverseHop(u);
                    continue;
                }
                if(Woods.Hot(u.tile.id,Ticks))u.fireOrigin??=u.tile;
            }
        }

        void BurnForest()
        {
            if(Woods.cells.Count==0)return;
            foreach(var u in Units)
            {
                int id=u.Location.id;
                if(u.Ground&&u.damageTaken<u.hp&&Woods.Pulse(id,Ticks))
                    Hit(u,ForestFires<int>.Damage(u.kind),Woods.Source(id));
            }
        }
    }
}
