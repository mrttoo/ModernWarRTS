using System;
using System.Collections.Generic;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        // An AI nuclear launch overrides the human seat's optional response.
        // Keep player-versus-player orders under the original preference.
        int evacuationMask;
        internal bool AutoEvacuation(int team)=>team>=1&&team<=PlayerCount&&(evacuationMask&(1<<team))!=0;
        internal void SetAutoEvacuation(int team,bool enabled)
        {
            if(team<1||team>PlayerCount)return;
            if(enabled)evacuationMask|=1<<team;
            else evacuationMask&=~(1<<team);
        }

        bool HasStrikeWarning()
        {
            foreach(var s in strikes)if(s.Impact>=Ticks)return true;
            return false;
        }

        internal bool AutomaticNukeWarning(MissileStrike s,int team)=>
            s.tactical&&s.team!=team&&(!Survival||IsBot(s.team));

        bool RespondTo(StrategyUnit u,MissileStrike s)
        {
            if(s.Impact<Ticks)return false;
            if(AutomaticNukeWarning(s,u.team))return true;
            return (!u.Air||s.tactical&&s.team!=u.team)&&
                (AutoEvacuation(u.team)||(Survival?IsBot(u.team):computer&&u.team==2));
        }

        int StrikeRisk(StrategyUnit u,MissileStrike s,StrategyTile tile)=>
            (u.Air?0:s.DamageAt(tile))+IncomingDose(s,tile);

        int StrikeRisk(StrategyUnit u,StrategyTile tile)
        {
            int damage=0;
            foreach(var s in strikes)if(RespondTo(u,s))damage+=StrikeRisk(u,s,tile);
            return damage;
        }

        // Check after all commanders have acted, even during the opening AI delay.
        // Leave the objective intact so a safe unit can resume after impact.
        bool EvadeStrike(StrategyUnit u)
        {
            int danger=StrikeRisk(u,u.tile);
            if(u.next!=null)
            {
                // A new warning can catch a column already on its way in.
                // Never reverse a planned detour on every tick.
                int ahead=StrikeRisk(u,u.next);
                if(ahead>danger&&(u.Air||!wreckFires.Burning(u.tile.id,Ticks))&&FalloutAt(u.tile)==null)
                {
                    if(u.elapsed==0)u.next=null;
                    else if(danger==0||NewThreatAhead(u))ReverseHop(u);
                }
                if(u.next!=null)return true;
            }
            if(danger==0)return false;
            var step=EscapeStrikeStep(u,danger);
            if(step!=null)
            {
                foreach(var s in strikes)
                    if(RespondTo(u,s)&&StrikeRisk(u,s,u.tile)>0)u.strikeUntil=Math.Max(u.strikeUntil,s.Impact);
                PauseConstruction(u);
                StartEvacuationStep(u,step);
            }
            return true;
        }

        bool NewThreatAhead(StrategyUnit u)
        {
            foreach(var s in strikes)
                if(s.start>=Ticks-1&&RespondTo(u,s)&&StrikeRisk(u,s,u.next)>StrikeRisk(u,s,u.tile))return true;
            return false;
        }

        // Location changes halfway through a hop. Overlapping warnings can
        // hit different hexes on this same route, even if its endpoint is safe.
        int LossOnRoute(StrategyUnit u,int start,int end,int departure)
        {
            int loss=0;
            foreach(var s in strikes)
            {
                if(!RespondTo(u,s)||s.Impact<departure)continue;
                int at=end;
                while(at!=start)
                {
                    int depart=departure+travel[parent[at]];
                    if(s.Impact>=depart+(u.TravelTicks(Tiles[at])+1)/2)break;
                    at=parent[at];
                }
                loss+=StrikeRisk(u,s,Tiles[at]);
            }
            return loss;
        }

        // Reuse the route heap. Each hop reserves its endpoints immediately,
        // so later units in the same formation can choose another free exit.
        StrategyTile EscapeStrikeStep(StrategyUnit u,int danger,List<StrategyTile> preview=null)
        {
            // A displayed route begins after the already reserved step. The
            // live solver calls this only when ready to reserve the next hex.
            var start=u.next??u.tile;
            int departure=Ticks+u.RemainingHop;
            int last=Ticks;
            foreach(var s in strikes)if(RespondTo(u,s))last=Math.Max(last,s.Impact);
            // Zero risk is outside both the blast and the entire wind track.
            // If that is unreachable, minimize exposure at each impact.
            var score=(loss:danger,remaining:danger,arrival:0);
            StrategyTile best=null;
            Array.Fill(parent,-1);
            parent[start.id]=start.id;
            heapSize=0;
            Push(start.id,0);
            bool fire=!u.Air&&wreckFires.PrepareRoutes();
            while(heapSize>0)
            {
                var here=Tiles[Pop()];
                int depart=departure+travel[here.id];
                if(depart>last||score.loss==0&&score.remaining==0&&depart>=score.arrival)break;
                foreach(int id in here.neighbors)
                {
                    var tile=Tiles[id];
                    if(parent[id]!=-1||!Traversable(u.kind,tile)||
                       !u.Air&&tile.site!=null&&tile.site.team!=0&&tile.site.team!=u.team)continue;
                    int duration=u.TravelTicks(tile);
                    int arrival=depart+(duration+1)/2;
                    if(arrival>last||FalloutThreat(tile,depart+duration+Battle.Hz)!=null||!CanEnter(u,tile))continue;
                    if(fire&&(Woods.Unsafe(id,depart,duration)||wreckFires.Danger(id,arrival,u.team)>0))continue;
                    parent[id]=here.id;
                    Push(id,travel[here.id]+duration);
                    var candidate=(LossOnRoute(u,start.id,id,departure),StrikeRisk(u,tile),arrival);
                    if(candidate.CompareTo(score)>=0)continue;
                    best=tile;
                    score=candidate;
                }
            }
            if(best==null)return null;
            int head=preview?.Count??0;
            while(true)
            {
                preview?.Add(best);
                if(parent[best.id]==start.id)break;
                best=Tiles[parent[best.id]];
            }
            if(preview!=null)preview.Reverse(head,preview.Count-head);
            return best;
        }

        bool IncomingNuke(MissileStrike s,int team)=>s.tactical&&s.team!=team&&s.Impact>Ticks;
        internal bool IncomingNuke(MissileStrike s)=>IncomingNuke(s,LocalTeam);

        // Read-only projection. The movement order and queued commands are
        // never changed by rendering. Use the same halfway rule as Location.
        internal bool PreviewEvacuation(StrategyUnit u,List<StrategyTile> path,out bool late)=>
            PreviewEvacuation(u,path,out late,LocalTeam);

        bool PreviewEvacuation(StrategyUnit u,List<StrategyTile> path,out bool late,int team)
        {
            path.Clear();
            late=false;
            if(u.team!=team||u.hp<=0)return false;
            bool threatened=false;
            foreach(var s in strikes)
                if(IncomingNuke(s,team)&&RespondTo(u,s)&&
                   (IncomingDose(s,u.tile)>0||IncomingDose(s,u.next)>0||
                    u.strikeUntil>=s.Impact&&IncomingDose(s,u.fireOrigin)>0))
                {threatened=true;break;}
            if(!threatened)return false;
            if(u.next!=null)path.Add(u.next);
            int risk=StrikeRisk(u,u.next??u.tile);
            if(risk>0&&!(Story?.passenger==u&&Story.Escorting&&!HasEscort()))
                EscapeStrikeStep(u,risk,path);
            foreach(var s in strikes)
            {
                if(!IncomingNuke(s,team))continue;
                int depart=Ticks,progress=u.next==null?0:u.elapsed;
                var location=u.tile;
                foreach(var step in path)
                {
                    int work=u.TravelTicks(step);
                    int halfway=Math.Max(0,(work+1)/2-progress);
                    if(depart+halfway>s.Impact)break;
                    location=step;
                    depart+=work-progress;
                    progress=0;
                }
                if(IncomingDose(s,location)>0){late=true;break;}
            }
            return true;
        }

        // Reconsider the budget every command cycle. No target lock or extra
        // treasury survives a change of ownership, visibility or front line.
        StrategyBase PlanStrikes(int team,int missingInfantry)
        {
            if(!StrikesEnabled||!TiersEnabled||!BaseHealthEnabled||StrikeWait(team)>0)return null;
            StrategyBase ballistic=null,tactical=null,reserve=null;
            int sites=0;
            foreach(var b in Bases)
            {
                if(b.team!=team)continue;
                sites++;
                if(b.tier<MissileStrike.Tier(false)||b.HP==0||b.held!=0)continue;
                bool threatened=b.hitUntil>Ticks;
                foreach(var u in Units)
                    if(u.team!=team&&Spotted(u,team)&&u.Location.Distance(b.tile)<=3)
                    {threatened=true;break;}
                if(!threatened&&b.tier>=MissileStrike.Tier(true)&&
                    (reserve==null||b.gold>reserve.gold))reserve=b;

                // Leave enough for an emergency capture squad at a threatened post.
                int spare=threatened?Rules.Get(Kind.Infantry).cost:0;
                if(b.gold>=MissileStrike.Cost(false)+spare&&
                    (ballistic==null||b.gold>ballistic.gold))ballistic=b;
                if(b.tier>=MissileStrike.Tier(true)&&b.gold>=MissileStrike.Cost(true)+spare&&
                    (tactical==null||b.gold>tactical.gold))tactical=b;
            }

            if(reserve!=null)
            {
                int fighters=0;
                foreach(var unit in Units)
                    if(unit.team==team&&!unit.Support&&unit.hp>0)fighters++;
                if(sites<2||missingInfantry>0||fighters<2)reserve=null;
            }
            if(ballistic!=null)
            {
                var small=BestStrike(team,false);
                var large=tactical!=null?BestStrike(team,true):default;
                // Pay for the longer cooldown only if the wider hit is worth
                // substantially more than the best conventional shot.
                if(large.target!=null&&large.score>=small.score+MissileStrike.Damage(false,0))
                    LaunchStrike(tactical,large.target,team,true);
                else if(small.target!=null)
                {
                    // Don't reset the shared timer at 300 G while a safe rear
                    // base is saving for a larger strike. Break this rule for a siege.
                    if(tactical==null&&reserve!=null&&!small.urgent)return reserve;
                    LaunchStrike(ballistic,small.target,team,false);
                }
                if(StrikeWait(team)>0)return null;
            }

            // A full T4 treasury can still buy infantry without using the warhead budget.
            if(reserve!=null&&reserve.production.Count==0&&
                reserve.gold>=MissileStrike.Cost(true)+Rules.Get(Kind.Infantry).cost)
                QueueProduction(reserve,Kind.Infantry,team);
            return reserve;
        }

        (StrategyTile target,int score,bool urgent) BestStrike(int team,bool tactical)
        {
            int radius=MissileStrike.Radius(tactical);
            var fallout=tactical?PredictFallout():null;
            StrategyTile best=null;
            int high=0;
            bool urgent=false;
            foreach(var center in Tiles)
            {
                if(!Visible(center,team))continue;
                int score=0,contacts=0;
                bool unsafeZone=false,defense=false,siege=false;
                foreach(var b in Bases)
                {
                    if(b.team==0)continue;
                    int distance=center.Distance(b.tile);
                    if(b.team==team)
                    {
                        if(distance<=radius){unsafeZone=true;break;}
                        if(distance<=4)
                        {
                            defense=true;
                            if(b.hitUntil>Ticks&&b.HP*2<b.MaxHP)siege=true;
                        }
                    }
                    else if(distance<=radius&&Visible(b.tile,team)&&b.HP>0)
                    {
                        // A breach still needs infantry. Do not shell an empty base alone.
                        score+=Math.Min(b.HP,MissileStrike.Damage(tactical,distance))/2;
                        contacts++;
                    }
                }
                if(unsafeZone)continue;
                foreach(var u in Units)
                {
                    if(u.hp<=0||u.Air&&!tactical)continue;
                    if(u.team==team)
                    {
                        // A unit can enter the outer ring before reaching its goal.
                        // Location changes halfway through the last hop.
                        int hops=center.Distance(u.Location)-radius;
                        if(!u.Air&&(hops<=0||u.next!=null&&center.Distance(u.next)<=radius||
                            u.goal!=null&&center.Distance(u.goal)<=radius&&
                            (2*hops-1)*u.FastestTravelTicks<=2*MissileStrike.Flight(tactical)*Battle.Hz))
                        {unsafeZone=true;break;}
                        if(fallout!=null)
                        {
                            // Count each ally once. Aircraft escape faster but
                            // take radiation damage just like surface units.
                            int risk=Math.Max(fallout.Dose(center,u.Location),fallout.Dose(center,u.next));
                            risk=Math.Max(risk,fallout.Dose(center,u.goal));
                            score-=Math.Min(u.hp,risk)*(u.Air?1:2);
                        }
                        continue;
                    }
                    if(!Spotted(u,team))continue;
                    int distance=center.Distance(u.Location);
                    int damage=u.Air?0:MissileStrike.Damage(tactical,distance);
                    int dose=fallout?.Dose(center,u.Location)??0;
                    if(damage==0&&dose==0)continue;
                    // Use only observable movement, never the opponent's queued orders.
                    int value=Math.Min(damage,u.hp)+(damage>=u.hp?40:0);
                    if(defense&&damage>0)value+=40;
                    // A survivor can evacuate. Discount prolonged exposure and
                    // never credit radiation for damage already dealt on impact.
                    value+=Math.Min(Math.Max(0,u.hp-damage),dose)/(u.Air?4:2);
                    score+=u.next==null?value:value/2;
                    if(damage>0)contacts++;
                }
                if(unsafeZone||contacts<(tactical?3:2)||score<MissileStrike.Cost(tactical)||score<=high)continue;
                best=center;
                high=score;
                urgent=siege;
            }
            return (best,high,urgent);
        }
    }
}
