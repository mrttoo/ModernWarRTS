using System;
using System.Collections.Generic;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        public const int AmbushRadius=2, AmbushMultiplier=2;

        internal Action<string> PhaseEnded {get;set;}

        public void Tick()
        {
            if(Finished)return;
            Ticks++;
            UpdateConditions();
            foreach(var site in Bases)
            {
                // A tier unlocked at the end of this tick grants no retroactive training.
                TickProduction(site);
                TickUpgrade(site);
            }
            foreach(var u in Units)AdvanceHop(u);
            UpdateForest();
            // Radiation is a movement hazard for both sides, independent of
            // the optional advance warning response to incoming missiles.
            bool fallout=HasFallout();
            foreach(var u in Units)if(u.fireOrigin!=null||fallout)UpdateEvacuation(u,fallout);
            foreach(var u in Units)if(u.building!=Fortification.None)AdvanceConstruction(u);
            RefreshVision();
            // Restore a suspended ambush before bot planning and before ordinary fire.
            foreach(var u in Units)
            {
                if(!u.ambushAfterFire.HasValue||u.tile!=u.fireOrigin||fallout&&FalloutAt(u.tile)!=null||!ConcealedForAmbush(u)||
                   wreckFires.Burning(u.tile.id,Ticks))continue;
                bool automatic=u.ambushAfterFire==FireMode.AutoAmbush;
                u.ambushAfterFire=null; // Preserve the AI post when ArmAmbush clears the old movement.
                ArmAmbush(u,automatic);
            }
            PhaseEnded?.Invoke("sight");
            if(Survival)RunBots();
            else if(computer)
            {
                int elapsed=Ticks-CampaignDelaySeconds(CampaignLevel)*Battle.Hz;
                if(elapsed>=0&&elapsed%BotInterval(CampaignLevel)==0)CommandEnemy();
                // Take cover on arrival, before movement and the next firing check.
                foreach(var u in Units)if(u.ambushPost!=null)UpdateAmbushPost(u);
            }
            PhaseEnded?.Invoke("bots");
            // Starting a hop does not change Location until the next tick.
            // Share the same index between attack-move checks and the volley.
            IndexTargets();
            bool warning=HasStrikeWarning();
            foreach(var u in Units)
            {
                bool bot=Survival?IsBot(u.team):computer&&u.team==2;
                if(warning&&Story?.passenger==u&&Story.Escorting&&!HasEscort())continue;
                if(warning&&EvadeStrike(u))continue;
                if(bot&&u.CanCapture&&u.next==null&&u.strikeUntil==0&&FortificationsEnabled)UpdateInfantryCover(u);
                // Hold skips pursuit and automatic support trips. Fire and adjacent care still run.
                if(u.HoldingPosition||u.fireOrigin!=null||u.building!=Fortification.None)continue;
                if(Story?.passenger==u&&Story.Escorting&&!HasEscort())continue;
                if(u.Support&&u.next==null&&u.merge==null&&Story?.passenger!=u)
                {
                    if(u.autoSupport&&!ValidSupportTarget(u))Halt(u);
                    if((Ticks-1)%(Battle.Hz/2)==0)
                    {
                        if(u.baseDuty&&u.QueuedCount==0&&u.focus==null&&u.tile.Distance(u.goal)<=1)
                            TryAssignPatient(u);
                        else if(u.goal==null||u.autoSupport&&u.focus==null)SeekWounded(u);
                    }
                }
                Move(u);
                // Keep the order, but wait outside the blast until it resolves.
                if(warning&&u.next!=null&&StrikeRisk(u,u.next)>0)u.next=null;
            }
            if(Units.RemoveAll(Dead)>0){RefreshVision();IndexTargets();}
            PhaseEnded?.Invoke("movement");
            // Resolve every opening shot together before survivors can return fire.
            bool surprise=false;
            foreach(var u in Units)
            {
                if(!u.Ambushing)continue;
                // Detection prevents a new order, but approaching enemies trigger an armed ambush.
                if(!u.StationaryInForest){u.fireMode=FireMode.Auto;continue;}
                Fire(u);
                if(u.ambushTick==Ticks)surprise=true;
            }
            if(surprise)
            {
                ResolveVolley(true);
                RefreshVision();
                IndexTargets();
            }
            // Turret shots and ordinary unit shots resolve in the same volley.
            if(TurretsEnabled)foreach(var site in Bases)FireTurret(site);
            foreach(var u in Units)
            {
                if(u.Ambushing||u.ambushTick==Ticks)continue;
                if(u.AfterAmbush)
                {
                    // Only the opening shot imposes a ceasefire. Gunfire exposure alone
                    // must not keep the unit firing once close observers have left.
                    bool observed=(vision[u.Location.id].units&~(1<<u.team))!=0;
                    bool resume=Ticks-u.ambushTick>=ExposureSeconds*Battle.Hz&&observed;
                    u.fireMode=resume?FireMode.AmbushCombat:FireMode.Rearming;
                }
                Fire(u);
            }
            wreckFires.Tick(Ticks);
            BurnForest();
            ResolveCrashes();
            ResolveStrikes();
            ResolveVolley(false);
            // A repair on this tick must not undo the loss of a defense objective.
            bool breached=Story?.Defending==true&&Story.target.site.HP==0;
            // Assigned trucks react to this volley immediately. The cooldown belongs
            // to the base, so repeated orders and multiple trucks cannot stack repairs.
            bool supportTick=Ticks%Battle.Hz==0;
            foreach(var u in Units)
            {
                if(!u.Support||u.merge!=null||u.hp<=0)continue;
                // Check fresh damage before spending this second's repair or healing pulse.
                // A new focus never cancels a hop already in progress.
                if((u.baseDuty||u.autoSupport)&&u.CanSupport(u.focus))ReassessPatient(u);
                if(u.next==null&&(supportTick||u.baseDuty&&u.kind==Kind.Repair&&StandbyRepairsEnabled))
                    SupportNearby(u,supportTick);
            }
            PhaseEnded?.Invoke("fire");
            foreach(var b in Bases)Settle(b);
            // Apply income and ownership changes before recurring purchases.
            foreach(var b in Bases)if(b.autoProduction.Count>0)TryAutoProduction(b);
            if(Survival)CheckSurvival();
            RefreshVision();
            // Check the final sight picture, including observers lost during this volley.
            foreach(var u in Units)
                if(u.fireOrigin==null&&u.AfterAmbush&&ConcealedForAmbush(u))ArmAmbush(u,true);
            if(Survival)return;
            if(Story!=null){ResolveStory(breached);return;}
            Won=Owned(2)==0;
            Finished=Won||Owned(1)==0;
        }

        public const int RepairRate=15,SupportRadius=3,SupportSwitchPoints=10,SupportSwitchSeconds=3;
        public const int RescueHealthPercent=10,CriticalHealthPercent=20,StableHealthPercent=50;

        bool NeedsTruck(StrategyBase site,int team)=>BaseRepairsEnabled&&site.team==team&&
            site.held==0&&site.HP<site.MaxHP&&(site.HP>0||!BreachContested(site));

        bool ValidSupportTarget(StrategyUnit helper)
        {
            if(helper.RepairSite is StrategyBase site)
                return NeedsTruck(site,helper.team)&&helper.tile.Distance(site.tile)<=SupportRadius;
            return helper.CanSupport(helper.focus)&&helper.focus.hp<helper.focus.Spec.hp&&
                helper.tile.Distance(helper.focus.Location)<=SupportRadius;
        }

        // Compare exact health fractions before distance, even across different unit types.
        static long CompareHealth(StrategyUnit a,StrategyUnit b)=>
            (long)a.hp*b.Spec.hp-(long)b.hp*a.Spec.hp;

        static bool PatientFirst(StrategyUnit helper,StrategyUnit candidate,StrategyUnit best)
        {
            if(best==null)return true;
            long comparison=CompareHealth(candidate,best);
            if(comparison!=0)return comparison<0;
            int here=helper.Location.Distance(candidate.Location);
            int there=helper.Location.Distance(best.Location);
            return here!=there?here<there:candidate.id<best.id;
        }

        // Only used to weigh base work against the best available unit for a free truck.
        static int SupportScore(int distance,int hp,int max,bool assigned)=>
            (distance<=1?200:0)+(max-hp)*100/max-3*distance+(assigned?6:0);

        static bool Critical(StrategyUnit patient)=>
            100L*patient.hp<=(long)CriticalHealthPercent*patient.Spec.hp;

        static void AssignPatient(StrategyUnit helper,StrategyUnit patient)
        {
            helper.focus=patient;
            helper.stabilizingPatient=patient!=null&&Critical(patient);
            helper.servicingUnitUntil=0;
        }

        bool CanSwitchPatient(StrategyUnit helper,StrategyUnit current,StrategyUnit candidate)
        {
            long gap=CompareHealth(current,candidate);
            if(gap<=0)return false;
            // Only a more severely wounded ally at or below 10% can interrupt stabilization.
            if(helper.stabilizingPatient)
                return 100L*candidate.hp<=(long)RescueHealthPercent*candidate.Spec.hp;
            if(Critical(candidate))return true;
            return Ticks>=helper.nextSupportSwitchTick&&
                100*gap>=(long)SupportSwitchPoints*current.Spec.hp*candidate.Spec.hp;
        }

        // Reserve a patient while approaching so two helpers can split up.
        StrategyUnit FindWounded(StrategyUnit helper,StrategyTile post=null,StrategyUnit current=null)
        {
            StrategyUnit best=null;
            foreach(var ally in Units)
            {
                if(!helper.CanSupport(ally)||ally.hp>=ally.Spec.hp)continue;
                if(current!=null&&!CanSwitchPatient(helper,current,ally))continue;
                int d=helper.Location.Distance(ally.Location);
                if((post==null?d:post.Distance(ally.Location))>SupportRadius)continue;
                if(!PatientFirst(helper,ally,best))continue;
                bool taken=false;
                foreach(var other in Units)
                    if(other!=helper&&other.team==helper.team&&other.Support&&other.focus==ally&&
                       (post!=null||current!=null||other.Location.Distance(ally.Location)<=d)){taken=true;break;}
                if(taken)continue;
                var start=helper.next??helper.tile;
                if(start.Distance(ally.Location)>1&&Route(helper,ally.Location,ally,post:post)==null)continue;
                best=ally;
            }
            return best;
        }

        void ReassessPatient(StrategyUnit helper)
        {
            var post=helper.baseDuty?helper.goal:null;
            if(post!=null&&helper.kind==Kind.Repair&&post.site.HP<post.site.MaxHP)return;
            // An ordinary patient may become critical during the trip or treatment.
            // Keep this assignment even after the first few healing pulses.
            var current=helper.focus;
            if(Critical(current))helper.stabilizingPatient=true;
            else if(100L*current.hp>=(long)StableHealthPercent*current.Spec.hp)
                helper.stabilizingPatient=false;
            var urgent=FindWounded(helper,post,current);
            if(urgent==null)return;
            AssignPatient(helper,urgent);
            helper.nextSupportSwitchTick=Ticks+SupportSwitchSeconds*Battle.Hz;
            if(post==null)helper.goal=urgent.Location;
        }

        // Keep the original base as the search origin even when moving between patients.
        bool TryAssignPatient(StrategyUnit helper)
        {
            var site=helper.SupportSite;
            if(!BaseDispatchEnabled||site==null||helper.kind==Kind.Repair&&site.HP<site.MaxHP)return false;
            var patient=FindWounded(helper,site.tile);
            if(patient==null)return false;
            // Reserve adjacent patients too, so equal ratios keep the current assignment.
            AssignPatient(helper,patient);
            return true;
        }

        // A direct move, merge or assigned escort takes precedence over local triage.
        bool SeekWounded(StrategyUnit helper)
        {
            var best=FindWounded(helper);
            int high=best==null?int.MinValue:SupportScore(helper.Location.Distance(best.Location),
                best.hp,best.Spec.hp,helper.focus==best);
            StrategyBase repair=null;
            if(helper.kind==Kind.Repair&&BaseRepairsEnabled)
            foreach(var site in Bases)
            {
                int d=helper.Location.Distance(site.tile);
                if(d>SupportRadius||!NeedsTruck(site,helper.team))continue;
                int score=SupportScore(d,site.HP,site.MaxHP,helper.RepairSite==site);
                if(score<=high)continue;
                bool taken=false;
                foreach(var other in Units)
                    if(other!=helper&&other.team==helper.team&&other.RepairSite==site&&
                       other.Location.Distance(site.tile)<=d){taken=true;break;}
                if(taken||d>1&&Route(helper,site.tile,null,adjacent:true)==null)continue;
                repair=site;
                high=score;
            }
            if(repair!=null)best=null;
            if(best==null&&repair==null)
            {
                if(helper.autoSupport)Halt(helper);
                return false;
            }
            AssignPatient(helper,best);
            helper.goal=repair?.tile??best.Location;
            // A bot that sends a truck to a damaged base keeps it there after recovery.
            helper.baseDuty=repair!=null&&StandbyRepairsEnabled&&
                (Survival?IsBot(helper.team):computer&&helper.team==2);
            helper.autoSupport=!helper.baseDuty;
            return true;
        }
        void SupportNearby(StrategyUnit helper,bool supportTick)
        {
            var site=helper.SupportSite;
            if(helper.kind==Kind.Repair&&site!=null&&helper.tile.Distance(site.tile)<=1&&
               site.repairedUntil<=Ticks&&NeedsTruck(site,helper.team))
            {
                site.HP=Math.Min(site.MaxHP,site.HP+RepairRate);
                site.repairedUntil=Ticks+Battle.Hz;
                helper.servicingUnitUntil=0;
                return;
            }
            // Standby checks the base after every volley. Unit repairs still run once
            // per second and never replace the base assignment with an escort order.
            if(!supportTick)return;
            if(helper.baseDuty&&(site==null||site.team!=helper.team||helper.tile.Distance(site.tile)>1&&helper.focus==null||
                helper.kind==Kind.Repair&&(!StandbyUnitRepairsEnabled||site.HP!=site.MaxHP)))return;
            // Damage can arrive between scans, including in this second's volley.
            if(helper.baseDuty&&helper.focus==null&&BaseDispatchEnabled&&!TryAssignPatient(helper))return;
            StrategyUnit best=null;
            foreach(var ally in Units)
            {
                if(!helper.CanSupport(ally)||ally.hp>=ally.Spec.hp||ally.repairedUntil>Ticks||
                   helper.tile.Distance(ally.Location)>1)continue;
                if(ally==helper.focus){best=ally;break;}
                if((helper.baseDuty||helper.autoSupport)&&helper.focus!=null)continue;
                if(PatientFirst(helper,ally,best))best=ally;
            }
            if(best==null)return;
            best.hp=Math.Min(best.Spec.hp,best.hp+RepairRate);
            best.repairedUntil=Ticks+Battle.Hz;
            if(helper.baseDuty)helper.servicingUnitUntil=best.repairedUntil;
            // The pulse itself may put another casualty below this one. Only retarget,
            // never apply a second pulse. Full recovery uses the normal completion path.
            if((helper.baseDuty||helper.autoSupport)&&helper.focus==best&&best.hp<best.Spec.hp)
                ReassessPatient(helper);
        }

        // Only the simulation owns damage. Record the tactical hex even if the
        // patrolling model is off camera or no client sees the aircraft fall.
        internal readonly List<(int id,int team,StrategyTile tile,int tick,int observers,Kind kind)> crashes=new();

        readonly Queue<StrategyUnit> detonations=new();

        readonly WreckFires<int,StrategyTile> wreckFires;

        bool KnowsFire(int team,int source,StrategyTile tile)=>team==source||Visible(tile,team);

        void Burn(int team,StrategyTile tile,Rules.BlastProfile profile)
        {
            foreach(var target in Units)
            {
                if(target.damageTaken>=target.hp)continue;
                int amount=profile.FireDamage(target.kind,target.Location.Distance(tile));
                if(amount>0)Hit(target,amount,team);
            }
        }

        void Blast(int team,StrategyTile tile,Kind kind)
        {
            bool ignited=wreckFires.Ignite(team,tile,kind,tile.terrain==GroundType.Water,Ticks);
            var blast=Rules.BlastFor(kind);
            foreach(var target in Units)
            {
                if(target.damageTaken>=target.hp)continue;
                int amount=blast.Damage(target.kind,target.Location.Distance(tile));
                if(amount<=0)continue;
                Hit(target,amount,team,detonation:true);
                if(ignited&&target.next==null&&target.damageTaken<target.hp)target.fireOrigin??=target.tile;
            }
        }

        void ResolveCrashes()
        {
            for(int i=crashes.Count-1;i>=0;i--)
            {
                var crash=crashes[i];
                if(Ticks<crash.tick)continue;
                crashes.RemoveAt(i);
                Blast(crash.team,crash.tile,crash.kind);
            }
        }

        void ResolveVolley(bool surprise)
        {
            // Drain the entire chain before removals, support and capture checks.
            while(detonations.Count!=0)
            {
                var wreck=detonations.Dequeue();
                Blast(wreck.team,wreck.Location,wreck.kind);
            }
            foreach(var u in Units)
            {
                if(u.lastShotTick==Ticks&&(u.ambushTick==Ticks)==surprise)
                {
                    var impact=u.lastVictim?.Ground==true?u.lastVictim.Location:null;
                    if(!u.weatherMissed&&impact!=null&&Rules.IgnitesForest(u.kind))
                        IgniteForest(impact,u.team,Ticks+(Rules.Indirect(u.kind)?10:7));
                    if(!u.weatherMissed)ResolveGroundImpact(u);
                    if(u.InForest)u.exposedUntil=Ticks+ExposureSeconds*Battle.Hz;
                    Fired?.Invoke(u);
                }
                // Include splash and lethal damage before the victim is removed.
                if(u.team==LocalTeam&&u.damageTaken>0)LocalUnderAttack?.Invoke(u.Location);
                u.hp=Math.Max(0,u.hp-u.damageTaken);
                u.damageTaken=0;
                if(u.hp==0)
                {
                    if(u.Air)
                    {
                        var tile=u.Location;
                        crashes.Add((u.id,u.team,tile,Ticks+Rules.CrashTicks(u.kind),vision[tile.id].sky|(1<<u.team),u.kind));
                    }
                    if(Survival)
                    {
                        deaths[u.team]++;
                        if(u.lethalTeam!=0&&u.lethalTeam!=u.team)frags[u.lethalTeam]++;
                    }
                    else if(u.team==1)Losses++;else Kills++;
                }
            }
            Units.RemoveAll(Dead);
        }
        static bool Dead(StrategyUnit u)=>u.hp==0;
        // Spotting is shared, but each surface weapon needs its own clear line.
        // Aircraft fly above the ridges, including when targeted by anti-air fire.
        public bool HasFireLine(StrategyUnit u,StrategyTile from,StrategyTile to,bool targetAir=false)=>
            u.Air||targetAir||Rules.Indirect(u.kind)||ClearSight(from,to);

        bool FiringPosition(StrategyUnit u,StrategyTile from,StrategyTile aim,StrategyUnit focus)
        {
            if(!u.InRange(from.Distance(aim),newOrder:true)||!HasFireLine(u,from,aim,focus?.Air==true))return false;
            // An unobserved base is a valid destination. Move the battery into
            // spotting range unless another friendly observer already sees it.
            return focus!=null||Visible(aim,u.team)||CanSurvey(from,aim,SightAt(u,from),u.Air);
        }

        internal bool StoppedByCover(StrategyUnit shooter,StrategyUnit target)
        {
            int chance=HitChance(target,Rules.Indirect(shooter.kind));
            if(chance==100)return false;
            return TerrainSample(shooter.id,shooter.shots,target.id+mission*101)%100>=chance;
        }

        void Hit(StrategyUnit victim,int damage,int team,Kind weapon=Kind.Count,bool detonation=false)
        {
            damage=IncomingDamage(damage,team,victim.team);
            // Credit the shot crossing zero HP, even if other salvos also land this tick.
            if(victim.damageTaken<victim.hp&&victim.damageTaken+damage>=victim.hp)
            {
                victim.lethalTeam=team;
                victim.lethalWeapon=weapon;
                victim.blastDeath=detonation||Rules.ExplosiveWeapon(weapon);
                if(Rules.ExplodesOnDestruction(victim.kind))detonations.Enqueue(victim);
            }
            victim.damageTaken+=damage;
        }

        // Immutable between movement and volley resolution. Link by Units index
        // so equal-priority shots still use the original list order.
        int[] firstTarget,nextTarget;
        void IndexTargets()
        {
            firstTarget??=new int[Tiles.Length];
            if(nextTarget==null||nextTarget.Length<Units.Count)
                nextTarget=new int[Math.Max(64,Units.Count*2)];
            Array.Fill(firstTarget,-1);
            for(int i=Units.Count-1;i>=0;i--)
            {
                int id=Units[i].Location.id;
                nextTarget[i]=firstTarget[id];
                firstTarget[id]=i;
            }
        }

        void FireTurret(StrategyBase site)
        {
            if(site.team==0||site.turretTick>=0&&Ticks-site.turretTick<StrategyBase.TurretInterval)return;
            StrategyUnit target=null;
            int nearest=StrategyBase.TurretRange(site.tier)+1;
            foreach(var enemy in Units)
            {
                if(enemy.team==site.team)continue;
                int distance=site.tile.Distance(enemy.Location);
                if(distance>=nearest||!Spotted(enemy,site.team))continue;
                if(!enemy.Air&&!ClearSight(site.tile,enemy.Location))continue;
                target=enemy;
                nearest=distance;
            }
            if(target==null)return;
            site.turretVictim=target;
            site.turretTick=Ticks;
            int chance=HitChance(target,false);
            bool offTarget=WeatherMiss(-1-site.tile.id,Ticks,target.id);
            site.turretMissed=offTarget||chance<100&&TerrainSample(site.tile.id,Ticks,target.id+mission*101)%100>=chance;
            if(site.turretMissed)
            {
                if(!offTarget)target.coveredUntil=Ticks+Battle.Hz/2;
                if(target.team==LocalTeam)LocalUnderAttack?.Invoke(target.Location);
            }
            else Hit(target,StrategyBase.TurretDamage(site.tier),site.team);
        }

        // The order destination stays in goal. A temporary contact is never
        // assigned to focus, so losing sight cannot erase the march order.
        bool EngageOnRoute(StrategyUnit u,StrategyTile escortPost=null)
        {
            var contact=Acquire(u,true);
            if(u.target!=null||u.targetBase!=null)return true;
            if(contact==null)return false;
            var step=Route(u,contact.Location,contact,post:escortPost);
            if(step==null||step==u.tile||!CanEnter(u,step))return false;
            u.next=step;
            return true;
        }

        StrategyUnit Acquire(StrategyUnit u,bool approach)
        {
            u.target=null;
            u.targetBase=null;
            // A detected returning guard uses the same close targets as an ambush.
            // Only a concealed, armed guard gets the surprise damage in Fire.
            bool closeOnly=u.Ambushing||u.AtReturnedAmbushPost;
            StrategyUnit contact=null;
            int nearest=int.MaxValue,contactIndex=int.MaxValue;
            int best=int.MaxValue,bestIndex=int.MaxValue;
            var origin=u.Location;
            int reach=closeOnly?AmbushRadius:u.Range,minimum=u.Minimum;
            int sight=approach?Sight(u):0;
            int radius=Math.Max(reach,sight);
            int q=origin.col-origin.row/2;
            for(int y=Math.Max(0,origin.row-radius);y<=Math.Min(Rows-1,origin.row+radius);y++)
            {
                int dy=y-origin.row,mid=q+y/2;
                int left=Math.Max(0,mid-radius-Math.Min(0,dy));
                int right=Math.Min(Columns-1,mid+radius-Math.Max(0,dy));
                for(int id=y*Columns+left;id<=y*Columns+right;id++)
                {
                    if(firstTarget[id]<0)continue;
                    var tile=Tiles[id];
                    int distance=origin.Distance(tile);
                    if(!approach&&distance<minimum)continue;
                    for(int i=firstTarget[id];i>=0;i=nextTarget[i])
                    {
                        var enemy=Units[i];
                        if(enemy.team==u.team)continue;
                        int priority=Rules.Priority(u.kind,enemy.kind);
                        if(priority<0||!Spotted(enemy,u.team))continue;
                        if(distance<minimum||distance>reach||!HasFireLine(u,origin,tile,enemy.Air))
                        {
                            if(approach&&distance<=sight&&(distance<nearest||distance==nearest&&i<contactIndex))
                            {
                                nearest=distance;
                                contactIndex=i;
                                contact=enemy;
                            }
                            continue;
                        }
                        int score=closeOnly?distance:enemy==u.focus?-1:priority*10+distance;
                        if(score>best||score==best&&i>=bestIndex)continue;
                        best=score;
                        bestIndex=i;
                        u.target=enemy;
                    }
                }
            }
            if(!closeOnly&&u.target==null&&Rules.CanAttack(u.kind,Kind.HQ))
            {
                foreach(var b in Bases)
                {
                    if(b.team==0||b.team==u.team||b.HP==0||!Visible(b.tile,u.team))continue;
                    int distance=u.Location.Distance(b.tile);
                    if(!u.InRange(distance)||!HasFireLine(u,u.Location,b.tile))continue;
                    if(b.tile!=u.goal&&distance>=best)continue;
                    best=b.tile==u.goal?-1:distance;
                    u.targetBase=b;
                }
            }
            return contact;
        }

        void Fire(StrategyUnit u)
        {
            bool ambush=u.Ambushing;
            // Do not restart the five-second exposure timer by shooting at distant targets.
            bool hiding=u.AtReturnedAmbushPost&&
                (vision[u.tile.id].units&~(1<<u.team))==0;
            if(u.Support||u.holdFire||hiding||u.building!=Fortification.None||ambush&&Ticks<u.ready)
            {
                u.target=null;
                u.targetBase=null;
                return;
            }
            Acquire(u,false);
            if(Ticks<u.ready||u.target==null&&u.targetBase==null)return;
            if(ambush)
            {
                u.ambushTick=Ticks;
                u.fireMode=u.AutoAmbush?FireMode.Rearming:FireMode.Auto;
            }
            u.ready=Ticks+Rules.Round(u.Spec.interval*Battle.Hz);
            u.shots++;
            u.lastShotTick=Ticks;
            u.lastVictim=u.target;
            u.lastBase=u.targetBase;
            u.weatherMissed=WeatherMiss(u.id,u.shots,u.target?.id??(-1-u.targetBase.tile.id));
            u.missed=u.weatherMissed||u.target!=null&&StoppedByCover(u,u.target);
            if(u.weatherMissed)
            {
                if(u.target?.team==LocalTeam)LocalUnderAttack?.Invoke(u.target.Location);
                if(u.targetBase?.team==LocalTeam)LocalUnderAttack?.Invoke(u.targetBase.tile);
                return;
            }
            int damage=u.Spec.damage;
            if(u.target!=null)
            {
                if(u.kind==Kind.Destroyer&&Rules.Armor(u.target.kind))damage=Rules.Round(damage*1.6);
                // Double each normal result after armor and splash rounding.
                int multiplier=ambush?AmbushMultiplier:1;
                // The shell still bursts when the primary target ducks behind cover.
                // Each squad in the blast area rolls separately.
                if(u.missed)CoverMiss(u.target);
                else Hit(u.target,damage*multiplier,u.team,u.kind);
                if(Rules.Indirect(u.kind))
                    foreach(var other in Units)
                        if(other.team!=u.team&&other!=u.target&&!other.Air&&other.Location.Distance(u.target.Location)<=1)
                        {
                            if(StoppedByCover(u,other))CoverMiss(other);
                            else Hit(other,(damage/2)*multiplier,u.team,u.kind);
                        }
            }
            else
            {
                var b=u.targetBase;
                b.HP=Math.Max(0,b.HP-IncomingDamage(damage,u.team,b.team));
                b.hitUntil=Ticks+4*Battle.Hz;
                if(b.team==LocalTeam)LocalUnderAttack?.Invoke(b.tile);
            }
        }

        void CoverMiss(StrategyUnit target)
        {
            target.coveredUntil=Ticks+Battle.Hz/2;
            if(target.team==LocalTeam)LocalUnderAttack?.Invoke(target.Location);
        }

        // Neither natural recovery nor a truck can undo a breach during an assault.
        bool BreachContested(StrategyBase b)
        {
            if(b.hitUntil>Ticks)return true;
            foreach(var u in Units)
            {
                if(u.team==b.team||!u.Ground)continue;
                if(u.tile==b.tile&&u.next==null)return true;
                if(u.goal==b.tile&&u.focus==null&&u.Location.Distance(b.tile)<=u.Range&&
                   Rules.CanAttack(u.kind,Kind.HQ)&&Visible(b.tile,u.team)&&HasFireLine(u,u.Location,b.tile))
                    return true;
            }
            return false;
        }

        void Settle(StrategyBase b)
        {
            int side=0;
            if(b.HP==0)
            {
                foreach(var u in Units)
                    if(u.CanCapture&&u.tile==b.tile&&u.next==null&&u.team!=b.team){side=u.team;break;}
            }
            if(side!=b.captor){b.captor=side;b.held=0;}
            if(side!=0)
            {
                if(++b.held<StrategyBase.Hold)return;
                b.team=side;
                b.gold=0;
                b.ResetDefense();
                b.captor=b.held=b.hitUntil=b.built=0;
                Captured?.Invoke(b);
                return;
            }
            if(b.team==0||Ticks%Battle.Hz!=0)return;
            if(BaseHealthEnabled)
            {
                b.gold=Math.Max(b.gold,Math.Min(b.SpendableLimit,b.gold+b.Income));
                if(b.HP==b.MaxHP||b.hitUntil>Ticks)return;
            }
            if(b.HP==0&&BreachContested(b))return;
            if(BaseHealthEnabled)b.HP=Math.Min(b.MaxHP,b.HP+b.RecoveryPerSecond);
            else b.gold=Math.Max(b.gold,Math.Min(b.SpendableLimit,b.gold+b.Income));
        }

        // The opponent draws from the same local treasuries and issues the same orders.
        static readonly Kind[] PortQueue={Kind.AA,Kind.Tank,Kind.Frigate,Kind.Heli,Kind.Infantry,Kind.Fighter};
        static readonly Kind[] LandQueue={Kind.Artillery,Kind.Infantry,Kind.Tank,Kind.Hybrid,Kind.Destroyer};
        // Both campaign and training commanders fund escorts from their own bases.
        // Keep at most one of each and replace casualties only after a short delay.
        readonly int[] nextSupport=new int[5];
        StrategyBase CommandSupport(int team,bool recruit=true)
        {
            StrategyUnit medic=null,truck=null;
            int fighters=0;
            foreach(var u in Units)
            {
                if(u.team!=team)continue;
                if(u.kind==Kind.Medic)medic=u;
                else if(u.kind==Kind.Repair)truck=u;
                else fighters++;
            }
            if(medic!=null)DirectSupport(medic);
            if(truck!=null)DirectSupport(truck);
            if(!recruit||fighters<2||Ticks<nextSupport[team]||medic!=null&&truck!=null)return null;

            // Wounds justify immediate help. A healthy column gets escorts after mobilizing.
            bool ready=Ticks>=(Survival?10:CampaignDelaySeconds(CampaignLevel)+9)*Battle.Hz&&fighters>=4;
            StrategyUnit patient=null;
            int best=int.MinValue;
            foreach(var ally in Units)
            {
                if(ally.team!=team||ally.Support||ally.hp<=0||!ready&&ally.hp==ally.Spec.hp)continue;
                if(ally.kind==Kind.Infantry?medic!=null:truck!=null)continue;
                int score=(ally.Spec.hp-ally.hp)*100/ally.Spec.hp+(ally.Ground?5:0);
                if(score>best){best=score;patient=ally;}
            }
            // A damaged garrison can justify a truck even without wounded vehicles.
            StrategyBase damaged=null;
            if(truck==null&&BaseRepairsEnabled)
            foreach(var site in Bases)
            {
                if(!NeedsTruck(site,team))continue;
                int score=(site.MaxHP-site.HP)*100/site.MaxHP;
                if(score>best){best=score;damaged=site;}
            }
            if(patient==null&&damaged==null)return null;
            Kind job=damaged==null&&patient.kind==Kind.Infantry?Kind.Medic:Kind.Repair;
            StrategyBase depot=null;
            int distance=int.MaxValue;
            foreach(var b in Bases)
            {
                if(b.team!=team||b.production.Count>0||b.hitUntil>Ticks||b.held>0||b.gold<100)continue;
                // A reserve at one safe depot prevents cheap infantry orders from
                // consuming the budget before a repair vehicle can be afforded.
                int upgrade=TiersEnabled&&b.tier<Rules.Tier(job)&&!b.Upgrading?b.UpgradeCost:0;
                int missing=Math.Max(0,Rules.Get(job).cost+upgrade-b.gold);
                if(missing>0&&fighters<4)continue;
                int d=b.tile.Distance(damaged?.tile??patient.Location)+missing/b.Income;
                if(d>=distance)continue;
                var spawn=Deployment(b,job);
                if(spawn==null||damaged!=null&&spawn.Distance(damaged.tile)>SupportRadius)continue;
                bool danger=false;
                foreach(var enemy in Units)
                    if(enemy.team!=team&&Spotted(enemy,team)&&enemy.Location.Distance(b.tile)<=2)
                    {danger=true;break;}
                if(!danger){distance=d;depot=b;}
            }
            if(depot==null)return null;
            if(TiersEnabled&&depot.tier<Rules.Tier(job))
            {
                if(!depot.Upgrading)Upgrade(depot,team);
                return depot;
            }
            if(depot.gold<Rules.Get(job).cost)return depot;
            var helper=QueueProduction(depot,job,team);
            if(helper==null)return null;
            nextSupport[team]=Ticks+6*Battle.Hz;
            helper.completed=(_,unit)=>DirectSupport(unit);
            return depot;
        }

        void DirectSupport(StrategyUnit helper)
        {
            if(helper.fireOrigin!=null||helper.returnedTick==Ticks||helper.baseDuty||helper.autoSupport&&helper.CanSupport(helper.focus)&&helper.focus.hp<helper.focus.Spec.hp)return;
            // Station a medic for wounded defenders. Away from a garrison, keep escorting the column.
            if(helper.kind==Kind.Medic&&MedicStandbyEnabled)
            foreach(var ally in Units)
            {
                if(!helper.CanSupport(ally)||ally.hp>=ally.Spec.hp)continue;
                foreach(var site in Bases)
                {
                    if(site.team!=helper.team||ally.Location.Distance(site.tile)>1)continue;
                    // A medic arriving from the opposite side might not reach an outer defender.
                    if(ally.Location!=site.tile&&(helper.Location.Distance(site.tile)>1||
                        helper.Location.Distance(ally.Location)>1))continue;
                    if(Order(helper,site.tile))return;
                }
            }
            if(SeekWounded(helper))return;
            // When nobody nearby needs help, bots escort their column.
            // Skip unreachable targets such as ships far offshore.
            StrategyUnit best=null;
            int high=int.MinValue;
            foreach(var ally in Units)
            {
                if(!helper.CanSupport(ally)||ally.Support)continue;
                int score=(ally.Spec.hp-ally.hp)*100/ally.Spec.hp
                    +(ally.hp<ally.Spec.hp?60:0)+(ally==helper.focus?12:0)
                    +(ally.Ground?8:0)-2*helper.Location.Distance(ally.Location);
                if(score<=high)continue;
                if(Route(helper,ally.Location,ally)==null)continue;
                high=score;best=ally;
            }
            if(best==null)Halt(helper);
            else if(best!=helper.focus)Order(helper,best.Location,best);
        }

        // Invest at safe bases. A threatened garrison can still field its T1 defenders.
        ProductionOrder Reinforce(StrategyBase b,Kind kind,bool danger)
        {
            if(TiersEnabled&&!b.Upgrading&&!danger&&b.hitUntil<=Ticks&&b.tier<StrategyBase.MaxTier)
            {
                bool unlock=Rules.Tier(kind)>b.tier;
                var pop=Population(b.team);
                bool expand=b.built>=b.tier*2||pop.capacity<PopulationLimit&&pop.used+Rules.PopulationCost(kind)>pop.capacity;
                if(unlock||expand)
                {
                    if(b.gold<b.UpgradeCost||!Upgrade(b,b.team))return null;
                }
            }
            if(TiersEnabled&&b.tier<Rules.Tier(kind))
            {
                if(!danger)return null;
                kind=b.gold>=Rules.Get(Kind.Tank).cost?Kind.Tank:Kind.Infantry;
            }
            return b.gold>=Rules.Get(kind).cost?QueueProduction(b,kind,b.team):null;
        }

        // Replace lost occupation squads before spending the last depot's
        // funds on upgrades. A single infantry unit cannot cover every front.
        int MissingInfantry(int team)
        {
            int troops=0,infantry=0;
            foreach(var u in Units)
                if(u.team==team&&!u.Support)
                {
                    troops++;
                    if(u.CanCapture&&u.ambushPost==null&&!u.HasAmbushOrder&&u.defendedBase==null)infantry++;
                }
            foreach(var site in Bases)if(site.team==team)
                foreach(var job in site.production)if(job.kind==Kind.Infantry)infantry++;
            return Math.Min(4,1+troops/5)-infantry;
        }

        void CommandEnemy()
        {
            int missing=MissingInfantry(2);
            var missileBase=PlanStrikes(2,missing);
            var supportBase=CommandSupport(2,missing<=0);
            int defenseRadius=Math.Max(1,2+(CampaignLevel-StandardDifficulty)/2);
            foreach(var b in Bases)
            {
                if(b.team!=2||b==supportBase||b==missileBase||b.production.Count>0)continue;
                if(missing>0&&QueueProduction(b,Kind.Infantry,2)!=null){missing--;continue;}
                var queue=b.port?PortQueue:LandQueue;
                Kind kind=queue[b.built%queue.Length];
                if(b.built%3==0&&(b.port||!Rules.Sea(Operation.opposition)))kind=Operation.opposition;
                bool danger=b.hitUntil>Ticks;
                foreach(var enemy in Units)
                {
                    if(enemy.team==2||!Spotted(enemy,2)||enemy.Location.Distance(b.tile)>defenseRadius)continue;
                    danger=true;
                    kind=enemy.Air?Kind.AA:b.gold<180?Kind.Infantry:Kind.Tank;
                    break;
                }
                Reinforce(b,kind,danger);
            }
            PlanBaseDefense(2);
            AssignAmbushPosts();
            foreach(var u in Units)
            {
                if(u.team!=2||u.Support||u.fireOrigin!=null||u.returnedTick==Ticks||u.ambushPost!=null||u.HasAmbushOrder||
                    u.coverPost!=null||u.building!=Fortification.None||u.next!=null||u.tile.site?.captor==2)continue;
                if(u.target?.hp>0)continue;
                // Protect threatened bases and hunt targets on the appropriate layer.
                StrategyUnit threat=null;
                int best=int.MaxValue;
                foreach(var enemy in Units)
                {
                    if(enemy.team==2||!Spotted(enemy,2)||!Rules.CanAttack(u.kind,enemy.kind))continue;
                    int d=u.tile.Distance(enemy.Location);
                    if(u.Ground&&d>u.Range+1&&u.kind!=Kind.AA)continue;
                    if(d>=best)continue;
                    best=d;threat=enemy;
                }
                if(threat!=null&&Order(u,threat.Location,threat))continue;
                StrategyBase objective=null;
                best=int.MaxValue;
                foreach(var b in Bases)
                {
                    if(b.team==2||Rules.Sea(u.kind)&&!b.port)continue;
                    int distance=u.tile.Distance(b.tile);
                    if(Story!=null&&(Story.Defending||Story.Task==StoryTask.Hold)&&b.tile==Story.target)distance-=20;
                    if(distance>=best)continue;
                    if(u.Ground&&b.team!=0&&b.HP>0&&!Rules.CanAttack(u.kind,Kind.HQ))continue;
                    if(!u.CanCapture&&(b.team==0||b.HP==0))continue;
                    if(u.Ground&&SurfaceLoad(b.tile,u.team,u,out bool defended)>=TileCapacity&&!defended)continue;
                    best=distance;objective=b;
                }
                if(objective!=null&&Order(u,objective.tile))continue;
                if(u.kind==Kind.AA||u.kind==Kind.Fighter)ScreenAdvance(u);
            }
        }
        void ScreenAdvance(StrategyUnit u)
        {
            foreach(var ally in Units)
                if(ally.team==2&&ally.Ground&&!ally.Support&&ally.kind!=Kind.AA&&ally.tile.col<u.tile.col)
                    foreach(int id in ally.tile.neighbors)
                        if(Order(u,Tiles[id]))return;
        }
    }
}
