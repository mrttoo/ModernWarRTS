using System;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        // Value cover by what can actually be hit from it. Terrain is fixed for an operation.
        readonly int[] postValue;
        bool postsScored;
        void ScoreAmbushPosts()
        {
            foreach(var woods in Tiles)
            {
                if(woods.terrain!=GroundType.Forest)continue;
                foreach(var approach in Tiles)
                {
                    if(woods.Distance(approach)>AmbushRadius||!ClearSight(woods,approach))continue;
                    if(approach.site!=null)postValue[woods.id]+=5;
                    else if(approach.terrain==GroundType.Bridge)postValue[woods.id]+=6;
                    else if(approach.terrain==GroundType.Road)postValue[woods.id]+=2;
                }
            }
            postsScored=true;
        }

        StrategyBase ThreatenedBase(StrategyTile position,int team)
        {
            foreach(var b in Bases)
                if(b.team==team&&(b.captor!=0||b.hitUntil>Ticks)&&position.Distance(b.tile)<=4)return b;
            return null;
        }

        int PostScore(StrategyUnit guard,StrategyTile woods)
        {
            int travel=guard.tile.Distance(woods);
            if(travel>3||(!Survival&&woods.col>guard.tile.col+1))return -1;
            int score=postValue[woods.id]-3*travel+(Survival?0:2*(guard.tile.col-woods.col));
            if(travel==0)score+=6;
            int occupants=0,contact=0;
            foreach(var other in Units)
            {
                if(other==guard||other.Air)continue;
                if(other.team==guard.team)
                {
                    if(other.tile==woods||other.next==woods||other.ambushPost==woods)occupants++;
                    continue;
                }
                // Never infer an unseen column's route or look at its orders.
                if(!Spotted(other,guard.team))continue;
                if(other.Location==woods)occupants++;
                if(!other.Ground)continue;
                int distance=woods.Distance(other.Location);
                if(distance<=AmbushRadius)return -1;
                if(distance<=5)contact=Math.Max(contact,2*(6-distance));
            }
            return occupants>=TileCapacity?-1:score+contact;
        }

        void AssignAmbushPosts(int team=2)
        {
            if(!postsScored)ScoreAmbushPosts();
            int ground=0,assigned=0;
            foreach(var u in Units)
            {
                if(u.team!=team||!u.Ground||u.Support||u.kind==Kind.AA)continue;
                ground++;
                if(u.ambushPost!=null||u.HasAmbushOrder)assigned++;
            }
            // Keep the main column advancing. Send at most one new guard per decision.
            if(assigned>=Math.Min(2,(ground+1)/3))return;
            StrategyUnit guard=null;
            StrategyTile best=null;
            int score=0;
            foreach(var u in Units)
            {
                if(u.team!=team||!u.Ground||u.Support||u.kind==Kind.AA||Rules.Indirect(u.kind)||u.next!=null||u.fireOrigin!=null||
                    u.ambushPost!=null||u.HasAmbushOrder||u.holdFire||u.nextPatrol>Ticks||
                    u.coverPost!=null||u.building!=Fortification.None||
                    u.focus!=null||u.target!=null||u.targetBase!=null||u.tile.site?.captor==team||
                    AmbushWait(u)>0||
                    ThreatenedBase(u.tile,team)!=null)continue;
                foreach(var t in Tiles)
                {
                    if(!t.ForestCover)continue;
                    int value=PostScore(u,t);
                    if(value<=score)continue;
                    score=value;
                    best=t;
                    guard=u;
                }
            }
            if(guard==null||!Order(guard,best))return;
            guard.ambushPost=best;
            guard.postDeadline=Ticks+10*Battle.Hz;
            guard.nextPatrol=Ticks+45*Battle.Hz;
        }

        void UpdateAmbushPost(StrategyUnit guard)
        {
            // Keep the post through the ceasefire and any subsequent close engagement.
            if(guard.fireOrigin!=null||guard.AfterAmbush)return;
            if(guard.next==null&&guard.tile==guard.ambushPost&&!guard.Ambushing)
                SetAmbush(guard,true,automatic:true);
            if(Ticks%Battle.Hz!=0)return;
            var defend=ThreatenedBase(guard.Location,guard.team);
            if(defend==null&&Ticks<guard.postDeadline)return;
            // Let an approaching unit trigger the shared ambush volley before recalling its guard.
            if(guard.Ambushing)
                foreach(var unit in Units)
                    if(unit.team!=guard.team&&Spotted(unit,guard.team)&&Rules.CanAttack(guard.kind,unit.kind)&&
                        guard.Location.Distance(unit.Location)<=AmbushRadius&&
                        HasFireLine(guard,guard.Location,unit.Location,unit.Air))return;
            guard.ambushPost=null;
            SetAmbush(guard,false);
            Halt(guard);
            if(defend!=null)Order(guard,defend.tile);
        }
    }
}
