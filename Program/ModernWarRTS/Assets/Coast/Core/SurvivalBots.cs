using System;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        static readonly Kind[] Reinforcements={Kind.Tank,Kind.Hybrid,Kind.Artillery,Kind.Infantry,
            Kind.Heli,Kind.Destroyer,Kind.Tank,Kind.Rocket};

        // Delay orders independently of production and combat simulation ticks.
        void RunBots()
        {
            if(botMask==0)return;
            var aid=DifficultyAid(TrainingLevel);
            int elapsed=Ticks-aid.headStart*Battle.Hz;
            if(elapsed<=0)return;
            int interval=aid.interval;
            // Stagger planning to keep a frame with four large armies inexpensive.
            for(int team=1;team<=PlayerCount;team++)
                if(IsBot(team)&&!Eliminated(team)&&elapsed%interval==(team-1)*interval/4)
                    CommandSurvival(team);
            foreach(var guard in Units)
                if(guard.ambushPost!=null)UpdateAmbushPost(guard);
        }

        void CommandSurvival(int team)
        {
            int army=0,ships=0,ground=0;
            int reserveLimit=36+(TrainingLevel-StandardDifficulty)*6;
            int defenseRadius=4+(TrainingLevel-StandardDifficulty)/2;
            foreach(var u in Units)
            {
                if(u.team!=team)continue;
                army++;
                if(u.Ground&&!u.Support)ground++;
                if(Rules.Sea(u.kind))ships++;
            }
            int missing=MissingInfantry(team);
            var missileBase=PlanStrikes(team,missing);
            var supportBase=CommandSupport(team,army<reserveLimit&&missing<=0);
            if(supportBase!=null)army++;
            foreach(var b in Bases)
            {
                if(b==supportBase||b==missileBase||b.team!=team||b.production.Count>0||b.gold<100||b.held!=0)continue;
                if(missing>0&&QueueProduction(b,Kind.Infantry,team)!=null)
                {
                    missing--;army++;ground++;
                    continue;
                }
                // Retain reserves at the front rather than spending a threatened
                // garrison's last funds on support far behind its defenders.
                bool danger=b.hitUntil>Ticks,airRaid=false;
                foreach(var enemy in Units)
                {
                    if(enemy.team==team||!Spotted(enemy,team)||enemy.Location.Distance(b.tile)>defenseRadius)continue;
                    danger=true;
                    if(enemy.Air)airRaid=true;
                }
                if(army>=reserveLimit&&!danger&&ground>4)continue;
                var kind=Reinforcements[(b.built+team+(b.port?1:0))%Reinforcements.Length];
                if(ground<3)kind=ground==0&&b.gold<Rules.Get(Kind.Tank).cost?Kind.Infantry:Kind.Tank;
                else if(b.port&&ships==0)kind=Kind.Frigate;
                else if(b.built%7==5&&army>8)kind=Kind.Fighter;
                if(danger)kind=airRaid?Kind.AA:b.gold>=180?Kind.Tank:Kind.Infantry;
                var unit=Reinforce(b,kind,danger);
                if(unit==null)continue;
                army++;
                if(Rules.Sea(unit.kind))ships++;
                else if(!Rules.Air(unit.kind))ground++;
            }

            PlanBaseDefense(team);
            if(TrainingLevel>=3&&ground>=(TrainingLevel>=8?5:6)&&Ticks%(Battle.Hz*4)<Battle.Hz)
                AssignAmbushPosts(team);
            foreach(var u in Units)
            {
                if(u.team!=team||u.Support||u.fireOrigin!=null||u.returnedTick==Ticks||u.ambushPost!=null||u.next!=null||u.HasAmbushOrder||
                    u.coverPost!=null||u.building!=Fortification.None||
                    u.tile.site?.captor==team||u.target?.hp>0||u.targetBase!=null)continue;
                var threatened=ThreatenedBase(u.tile,team);
                var enemy=NearbyThreat(u);
                if(enemy!=null&&Order(u,enemy.Location,enemy))continue;
                if(threatened!=null&&u.Ground&&u.tile!=threatened.tile&&Order(u,threatened.tile))continue;
                // Preserve a valid march while its target is still contested.
                if(u.goal?.site!=null&&u.goal.site.team!=team&&u.goal!=u.tile&&
                    (u.Air||u.goal.site.team!=0||IncomingTo(u.goal,team)<TileCapacity))continue;
                if(Rules.Sea(u.kind))FleetOrder(u);
                else AdvanceColumn(u);
            }
        }

        StrategyUnit NearbyThreat(StrategyUnit unit)
        {
            int best=int.MaxValue;
            StrategyUnit result=null;
            foreach(var foe in Units)
            {
                if(foe.team==unit.team||!Spotted(foe,unit.team)||!Rules.CanAttack(unit.kind,foe.kind))continue;
                int distance=unit.tile.Distance(foe.Location);
                if(!unit.Air&&distance>unit.Range+2)continue;
                if(distance>=best)continue;
                best=distance;
                result=foe;
            }
            return result;
        }

        int IncomingTo(StrategyTile tile,int team)
        {
            int count=0;
            foreach(var u in Units)
                if(u.team==team&&u.Ground&&!u.Support&&(u.goal==tile||u.tile==tile))count++;
            return count;
        }

        void AdvanceColumn(StrategyUnit u)
        {
            int best=int.MaxValue;
            StrategyBase objective=null;
            foreach(var site in Bases)
            {
                if(site.team==u.team||!u.CanCapture&&site.team==0)continue;
                int distance=u.Location.Distance(site.tile);
                int incoming=IncomingTo(site.tile,u.team);
                // A single capture squad suffices for an outlying neutral post.
                // Combine arms on fortified targets. Aircraft scout ahead.
                bool neutral=site.team==0;
                int score=distance+(neutral?-3:0);
                if(u.CanCapture)
                {
                    int assigned=0;
                    foreach(var ally in Units)
                        if(ally!=u&&ally.team==u.team&&ally.CanCapture&&
                           (ally.goal==site.tile||ally.tile==site.tile))assigned++;
                    // Prefer an unclaimed flank, but keep a second squad close
                    // enough to finish an assault if the lead squad falls.
                    score+=assigned*Math.Min(4,TrainingLevel+2);
                    if(!neutral&&Visible(site.tile,u.team)&&site.HP==0)score-=5;
                }
                else if(u.Ground)score+=Math.Max(0,incoming-2)*3;
                else score+=neutral?4:0;
                // Experienced bots exploit weakened garrisons only after scouting them.
                if(TrainingLevel>StandardDifficulty&&!neutral&&Visible(site.tile,u.team)&&site.HP<150)
                    score-=TrainingLevel-StandardDifficulty;
                if(u.goal==site.tile)score-=2;
                if(score>=best)continue;
                objective=site;
                best=score;
            }
            if(objective==null)return;
            if(Order(u,objective.tile))return;
            // AA units cannot assault a defended base, and a packed garrison
            // needs a reserve waiting beside it. Approach on the nearest flank.
            int closest=int.MaxValue;
            StrategyTile flank=null;
            foreach(int id in objective.tile.neighbors)
            {
                var t=Tiles[id];
                if(!Traversable(u.kind,t)||IncomingTo(t,u.team)>=TileCapacity)continue;
                int d=u.tile.Distance(t);
                if(d>=closest)continue;
                closest=d;
                flank=t;
            }
            if(flank!=null&&u.tile!=flank)Order(u,flank);
        }

        void FleetOrder(StrategyUnit ship)
        {
            StrategyBase port=null;
            int best=int.MaxValue;
            foreach(var b in Bases)
            {
                if(!b.port||b.team==0||b.team==ship.team)continue;
                int distance=b.tile.Distance(ship.tile);
                if(distance>=best)continue;
                best=distance;
                port=b;
            }
            if(port==null)return;
            foreach(var id in port.tile.neighbors)
                if(Tiles[id].sea&&Order(ship,Tiles[id]))return;
        }
    }
}
