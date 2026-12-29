namespace Coast
{
    internal enum StoryTask
    {
        Headquarters, Port, Both, Hold, Defend, GuardPort, Escort, Convoy,
        Rescue, Lifeboat, Recon, Search, Conquest
    }

    // Positions belong to the scenario. Only elapsed ticks and the identity of the
    // protected unit change during play. In a rescue, boarding starts the return leg.
    internal sealed class StoryObjective
    {
        internal StoryTask Task;
        internal StrategyTile target, second;
        internal StrategyUnit passenger;
        internal int elapsed, required;
        internal bool Escorting=>Task is StoryTask.Escort or StoryTask.Convoy;
        internal bool Rescuing=>Task is StoryTask.Rescue or StoryTask.Lifeboat;
        internal bool Naval=>Task is StoryTask.Convoy or StoryTask.Lifeboat;
        internal bool Defending=>Task is StoryTask.Defend or StoryTask.GuardPort;
        internal StrategyTile Active=>Rescuing&&passenger!=null?second:target;
        internal bool CanBoard(StrategyUnit u)=>u.team==1&&u.hp>0&&u.merge==null&&
            (Naval?Rules.Sea(u.kind):u.Ground&&!u.Support);
    }

    internal sealed partial class StrategyMatch
    {
        internal StoryObjective Story {get;private set;}

        internal void ConfigureStory(StoryTask task,int chapter)
        {
            var s=Story=new StoryObjective{Task=task};
            var post=Bases[2].tile;
            var sea=Tile(13+chapter%3,1);
            int arc=(chapter-1)/12;
            switch(task)
            {
                case StoryTask.Headquarters:s.target=Bases[5].tile;break;
                case StoryTask.Port:s.target=Bases[4].tile;break;
                case StoryTask.Both:s.target=post;s.second=Bases[5].tile;break;
                case StoryTask.Hold:
                    s.target=post;s.required=(35+arc)*Battle.Hz;break;
                case StoryTask.Defend:
                case StoryTask.GuardPort:
                    s.target=Bases[task==StoryTask.Defend?1:0].tile;
                    s.required=(90+arc*2)*Battle.Hz;break;
                case StoryTask.Escort:
                case StoryTask.Convoy:
                    s.target=s.Naval?sea:post;
                    SpawnConvoy();RefreshVision();break;
                case StoryTask.Rescue:
                case StoryTask.Lifeboat:
                    s.target=s.Naval?sea:post;
                    s.second=s.Naval?Tile(Bases[0].tile.col,1):Bases[1].tile;break;
                case StoryTask.Recon:
                    s.target=Bases[4].tile;s.required=4*Battle.Hz;break;
                case StoryTask.Search:
                    s.target=post;s.required=8*Battle.Hz;break;
                case StoryTask.Conquest:break;
                default:throw new System.ArgumentOutOfRangeException(nameof(task));
            }
        }

        void SpawnConvoy()
        {
            var s=Story;
            var start=Tile(3,s.Naval?1:Bases[1].tile.row);
            var kind=s.Naval?Kind.Frigate:Kind.Repair;
            // A pre-objective checkpoint may already occupy the starting tile.
            StrategyTile best=null;
            foreach(var tile in Tiles)
            {
                if(!Traversable(kind,tile)||tile.Distance(s.target)<=1||
                   best!=null&&tile.Distance(start)>=best.Distance(start))continue;
                if(SurfaceLoad(tile,1,null,out bool hostile)<TileCapacity&&!hostile)best=tile;
            }
            if(best==null)throw new System.InvalidOperationException("No convoy starting tile");
            s.passenger=Spawn(best,1,kind);
        }

        internal bool HasEscort()
        {
            foreach(var u in Units)
                if(u!=Story.passenger&&u.team==1&&u.hp>0&&!u.Support&&
                    u.Location.Distance(Story.passenger.Location)<=2)return true;
            return false;
        }

        // Resolve only after damage, deaths and ownership changes for the tick.
        void ResolveStory(bool breached)
        {
            var s=Story;
            if(breached||Owned(1)==0||s.passenger?.hp<=0||s.Defending&&s.target.site.team!=1)
            {
                Finished=true;Won=false;return;
            }
            bool secured=s.target?.site?.team==1;
            switch(s.Task)
            {
                case StoryTask.Headquarters:
                case StoryTask.Port:Won=secured;break;
                case StoryTask.Both:Won=secured&&s.second.site.team==1;break;
                case StoryTask.Defend:
                case StoryTask.GuardPort:Won=++s.elapsed>=s.required;break;
                case StoryTask.Hold:
                    s.elapsed=secured?s.elapsed+1:0;
                    Won=s.elapsed>=s.required;break;
                case StoryTask.Convoy:
                case StoryTask.Escort:
                    Won=s.passenger.tile.Distance(s.target)<=1&&HasEscort();break;
                case StoryTask.Rescue:
                case StoryTask.Lifeboat:
                    if(s.passenger!=null)Won=s.passenger.tile.Distance(s.second)<=1;
                    else foreach(var u in Units)
                        if(s.CanBoard(u)&&u.tile.Distance(s.target)<=1){s.passenger=u;break;}
                    break;
                case StoryTask.Recon:
                case StoryTask.Search:
                    bool present=false;
                    foreach(var u in Units)
                        if(u.team==1&&u.hp>0&&u.next==null&&u.tile.Distance(s.target)<=1&&
                           (s.Task==StoryTask.Recon?u.Air:u.Ground&&!u.Support)){present=true;break;}
                    s.elapsed=present?s.elapsed+1:0;
                    Won=s.elapsed>=s.required;break;
                case StoryTask.Conquest:Won=Owned(2)==0;break;
            }
            Finished=Won;
        }
    }
}
