namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        bool FreeForCover(StrategyUnit u)=>u.CanCapture&&u.hp>0&&u.next==null&&u.fireOrigin==null&&
            u.coverPost==null&&u.nextCover<=Ticks&&u.building==Fortification.None&&
            u.ambushPost==null&&!u.HasAmbushOrder&&!u.holdFire&&!u.HoldingPosition&&
            (u.tile.site==null||u.tile.site.team==u.team);

        bool SafePost(StrategyUnit u,StrategyTile t)
        {
            if(!t.Buildable||!Visible(t,u.team)||!CanEnter(u,t)||
               wreckFires.PrepareRoutes()&&wreckFires.Danger(t.id,Ticks,u.team)>0)return false;
            foreach(var ally in Units)
                if(ally!=u&&ally.team==u.team&&(ally.coverPost==t||
                   ally.tile==t&&ally.building!=Fortification.None))return false;
            return true;
        }

        // Only use contacts the squad's side can see. Ground troops are the
        // priority since infantry cannot return fire against aircraft.
        StrategyTile CoverThreat(StrategyTile origin,int team)
        {
            StrategyTile nearest=null;
            int best=5;
            foreach(var foe in Units)
            {
                if(foe.team==team||!foe.Ground||!Spotted(foe,team))continue;
                int d=origin.Distance(foe.Location);
                if(d>=best)continue;
                best=d;
                nearest=foe.Location;
            }
            return nearest;
        }

        // Keep a capture squad in the column. Commit at most one new guard
        // per decision, facing a known approach to a nearby friendly base.
        void PlanBaseDefense(int team)
        {
            if(!FortificationsEnabled)return;
            int free=0,guards=0;
            foreach(var u in Units)
            {
                if(u.team!=team||!u.CanCapture||u.ambushPost!=null||u.HasAmbushOrder)continue;
                if(u.defendedBase!=null)guards++;
                else if(u.coverPost==null)free++;
            }
            if(free<2||guards>=2)return;
            StrategyUnit guard=null;
            StrategyTile post=null;
            StrategyBase home=null;
            int best=int.MinValue;
            foreach(var b in Bases)
            {
                if(b.team!=team||b.captor!=0)continue;
                bool assigned=false;
                foreach(var u in Units)if(u.team==team&&u.defendedBase==b){assigned=true;break;}
                if(assigned)continue;
                var threat=CoverThreat(b.tile,team);
                bool danger=threat!=null||b.hitUntil>Ticks;
                var front=threat;
                if(front==null)
                    foreach(var other in Bases)
                        if(other.team!=team&&(front==null||b.tile.Distance(other.tile)<b.tile.Distance(front)))
                            front=other.tile;
                if(front==null)continue;
                foreach(int id in b.tile.neighbors)
                {
                    var t=Tiles[id];
                    if(!t.Buildable||(!danger&&(t.fort!=Fortification.None||t.Distance(front)>=b.tile.Distance(front))))continue;
                    if(t.fort==Fortification.None&&threat!=null&&t.Distance(threat)<=1)continue;
                    foreach(var u in Units)
                    {
                        if(u.team!=team||!FreeForCover(u)||u.nextDefense>Ticks||u.target!=null||u.targetBase!=null||
                           u.tile.Distance(b.tile)>2||u.tile.Distance(t)>1||!SafePost(u,t))continue;
                        int score=(danger?100:0)+t.CoverPercent-5*t.Distance(front)-3*u.tile.Distance(t);
                        if(score<=best)continue;
                        best=score;
                        guard=u;
                        post=t;
                        home=b;
                    }
                }
            }
            if(guard!=null)TakePost(guard,post,home);
        }

        void TakePost(StrategyUnit u,StrategyTile post,StrategyBase home)
        {
            if(post!=u.tile&&!Order(u,post))return;
            if(post==u.tile)Halt(u);
            u.coverPost=post;
            u.defendedBase=home;
            u.coverUntil=Ticks+(post==u.tile?5*Battle.Hz:2*u.TravelTicks(post)+Battle.Hz);
        }

        // Re-evaluate at hop boundaries, before the next step can take away
        // stationary cover. Never pull a squad off a capturable objective.
        void SeekFiringPost(StrategyUnit u)
        {
            if(!FreeForCover(u)||u.goal==null&&u.target==null&&u.targetBase==null&&!u.Sheltered)return;
            if(Ticks<(Survival?BotDelaySeconds(TrainingLevel):CampaignDelaySeconds(CampaignLevel))*Battle.Hz)return;
            u.nextCover=Ticks+Battle.Hz/2;
            var threat=CoverThreat(u.tile,u.team);
            var objective=u.goal?.site;
            if(objective!=null&&objective.team!=u.team&&u.tile.Distance(objective.tile)<=1&&
               (objective.team==0||objective.HP==0))return;
            if(threat==null&&objective!=null&&objective.team!=0&&objective.team!=u.team&&
               Visible(objective.tile,u.team)&&objective.HP>0)threat=objective.tile;
            if(threat==null&&(!u.Sheltered||u.tile.fort!=Fortification.Crater))return;

            StrategyTile best=null;
            int score=int.MinValue;
            void Consider(StrategyTile t)
            {
                if(t.fort==Fortification.None||!SafePost(u,t))return;
                int distance=t.Distance(u.tile);
                int range=threat==null?0:t.Distance(threat);
                bool canFire=threat!=null&&range<=u.Range&&HasFireLine(u,t,threat);
                if(!canFire&&distance>0&&(threat==null||range>=u.tile.Distance(threat)))return;
                int value=(canFire?100:0)+t.CoverPercent-8*distance-12*range;
                if(value<=score)return;
                score=value;
                best=t;
            }
            Consider(u.tile);
            foreach(int id in u.tile.neighbors)
            {
                var step=Tiles[id];
                Consider(step);
                if(step.sea||!Visible(step,u.team))continue;
                foreach(int next in step.neighbors)
                    if(Tiles[next].Distance(u.tile)==2)Consider(Tiles[next]);
            }
            if(best!=null)
            {
                TakePost(u,best,null);
                return;
            }
            // A wounded squad out of firing range can dig in behind the
            // lead squad. Do not make the only occupier stop the assault.
            if(u.hp*3>u.Spec.hp*2||threat==null||u.tile.Distance(threat)<=u.Range||
               u.targetBase!=null||u.nextDefense>Ticks||!SafePost(u,u.tile))return;
            foreach(var ally in Units)
            {
                if(ally==u||ally.team!=u.team||!ally.CanCapture||ally.coverPost!=null||
                   ally.HasAmbushOrder||ally.ambushPost!=null||ally.hp<=0)continue;
                if(ally.Location.Distance(threat)>=u.tile.Distance(threat))continue;
                TakePost(u,u.tile,null);
                break;
            }
        }

        void ReleasePost(StrategyUnit u)
        {
            if(u.fireOrigin==null)Halt(u);
            u.nextCover=Ticks+5*Battle.Hz;
            u.coverPost=null;
            u.defendedBase=null;
        }

        void UpdateInfantryCover(StrategyUnit u)
        {
            if(u.coverPost==null)SeekFiringPost(u);
            if(u.coverPost==null)return;
            var home=u.defendedBase;
            if(u.fireOrigin!=null||Ticks>=u.coverUntil||home!=null&&(home.team!=u.team||home.captor!=0)||
               !SafePost(u,u.coverPost))
            {
                ReleasePost(u);
                return;
            }
            if(u.tile!=u.coverPost)return;
            if(u.goal!=null)
            {
                Halt(u);
                u.coverUntil=Ticks+5*Battle.Hz;
            }
            if(u.Sheltered)
            {
                // A fresh impact can finish the job before the crew does.
                if(u.building!=Fortification.None)Halt(u);
                return;
            }
            var threat=CoverThreat(u.tile,u.team);
            if(threat!=null&&u.tile.Distance(threat)<=u.Range)
            {
                ReleasePost(u);
                return;
            }
            if(u.building!=Fortification.None)return;
            var type=home==null||threat!=null||home.hitUntil>Ticks?Fortification.Trench:Fortification.Bunker;
            if(BuildCover(u,type,u.team))
            {
                u.coverUntil=u.finishBuild+(home==null?4:8)*Battle.Hz;
                u.nextDefense=u.coverUntil+25*Battle.Hz;
            }
            else ReleasePost(u);
        }
    }
}
