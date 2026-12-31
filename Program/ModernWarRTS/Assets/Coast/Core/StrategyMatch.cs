using System;
using System.Collections.Generic;
#if !SURVIVAL_SERVER
using UnityEngine;
#endif

namespace Coast
{
    internal enum UpgradeCancel { All, Last, Queued }

    // Odd rows sit half a column to the right. The same cells drive picking, routes and combat.
    internal sealed class StrategyTile
    {
        public readonly int id,col,row;
        public readonly bool sea;
#if !SURVIVAL_SERVER
        public Vector3 center {get;private set;}
#endif
        public GroundType terrain {get;private set;}
        internal Fortification fort {get;private set;}
        internal int FortHP {get;private set;}
        internal int FortMaxHP=>fort==Fortification.Bunker?180:fort==Fortification.Trench?90:0;
        internal void SetFort(Fortification type,int? hp=null)
        {
            fort=type;
            FortHP=hp??FortMaxHP;
        }
        internal bool DamageFort(int damage)
        {
            if(FortHP<=0)return false;
            FortHP-=damage;
            if(FortHP>0)return false;
            SetFort(Fortification.Crater);
            return true;
        }
        internal bool Buildable=>terrain==GroundType.Plain&&site==null&&!sea;
        internal int CoverPercent=>fort==Fortification.Bunker?60:fort==Fortification.None?0:40;
        public List<StrategyTile> roads;
        internal bool Scorched;
        internal bool ForestCover=>terrain==GroundType.Forest&&!Scorched;
        public int HitChance=>ForestCover?60:terrain==GroundType.Hill?40:100;
        public void SetTerrain(GroundType value)
        {
            terrain=value;
#if !SURVIVAL_SERVER
            center=new Vector3(center.x,value==GroundType.Hill?.23f:value==GroundType.Water?-.14f:0,center.z);
#endif
        }
        public int[] neighbors;
        public StrategyBase site;
        public StrategyTile(int id,int x,int y,bool water)
        {
            this.id=id;col=x;row=y;sea=water;
#if !SURVIVAL_SERVER
            center=new Vector3(1.7320508f*(x+.5f*(y&1)),sea?-.14f:0,-1.5f*y);
#endif
            terrain=sea?GroundType.Water:GroundType.Plain;
        }
        public int Distance(StrategyTile other)
        {
            int dq=col-row/2-(other.col-other.row/2), dr=row-other.row;
            return (Math.Abs(dq)+Math.Abs(dr)+Math.Abs(dq+dr))/2;
        }
    }

    internal sealed class StrategyBase
    {
        public const int Hold=3*Battle.Hz,TurretInterval=3*Battle.Hz/2;
        public static int TurretRange(int tier)=>tier+1;
        public static int TurretDamage(int tier)=>6*(tier+1);
        internal int turretTick=-1, repairedUntil;
        internal StrategyUnit turretVictim;
        internal bool turretMissed;
        public static int HealthAt(int level)=>100+100*level;
        internal bool tierRecovery=true;
        public int RecoveryAt(int level)=>5+(tierRecovery?level-1:0);
        public int RecoveryPerSecond=>RecoveryAt(tier);
        internal bool separateHealth=true;
        int health;
        // Only mixed-version rooms use the original shared resource.
        public int HP
        {
            get=>separateHealth?health:gold;
            set{if(separateHealth)health=value;else gold=value;}
        }
        public int MaxHP=>separateHealth?HealthAt(tier):Capacity;
        StrategyTile fixedRally;
        // Only ground stops precede the final point or live target.
        internal readonly List<(StrategyTile tile,bool attackMove,bool patrol,bool hold)> rallyWaypoints=new();
        public bool rallyAttackMove {get;private set;}
        public bool rallyPatrol {get;private set;}
        public bool rallyHold {get;private set;}
        public int RallyCount=>rallyWaypoints.Count+(rallyPoint!=null?1:0);
        public bool attackRally {get;private set;}
        public StrategyUnit rallyUnit {get;private set;}
        public StrategyUnit rallyLeader=>attackRally?null:rallyUnit;
        public StrategyTile rallyPoint=>rallyUnit?.Location??fixedRally;
        internal int RallyIndexAt(StrategyTile point)
        {
            if(point==null)return -1;
            if(rallyPoint==point)return rallyWaypoints.Count;
            for(int i=rallyWaypoints.Count-1;i>=0;i--)
                if(rallyWaypoints[i].tile==point)return i;
            return -1;
        }
        public string RallyTargetName=>rallyUnit!=null?Rules.Name(rallyUnit.kind):fixedRally?.site?.name;
        internal bool SetRally(StrategyTile point,StrategyUnit unit=null,bool attack=false,bool append=false,bool attackMove=false,bool patrol=false,bool hold=false)
        {
            if(!append)rallyWaypoints.Clear();
            else if(fixedRally!=null&&!attackRally)
            {
                if(point!=fixedRally||unit!=null||attack)
                {
                    if(RallyCount>=StrategyUnit.QueueLimit)return false;
                    // An intermediate hold acts as a move until it becomes the destination again.
                    rallyWaypoints.Add((fixedRally,rallyAttackMove,rallyPatrol,rallyHold));
                }
            }
            fixedRally=unit==null?point:null;
            rallyUnit=unit;
            attackRally=attack;
            rallyAttackMove=attackMove;
            rallyPatrol=patrol;
            rallyHold=hold;
            return true;
        }
        internal void DropRallyTarget()
        {
            if(rallyWaypoints.Count==0){SetRally(null);return;}
            int last=rallyWaypoints.Count-1;
            (fixedRally,rallyAttackMove,rallyPatrol,rallyHold)=rallyWaypoints[last];
            rallyWaypoints.RemoveAt(last);
            rallyUnit=null;
            attackRally=false;
        }
        internal void ResetDefense()
        {
            foreach(var job in production)job.ReleaseDeposit();
            production.Clear();
            autoProduction.Clear();
            // Orders transferred elsewhere survive the loss of the paying base.
            foreach(var job in deposits)job.payer=null;
            deposits.Clear();
            SetRally(null);
            upgradeRemaining=0;
            queuedUpgrades=0;
            autoUpgradeMask=0;
#if UNITY_EDITOR
            freeUpgradeMask=0;
#endif
            tier=1;
            health=team==0?0:HealthAt(tier);
            repairedUntil=0;
            turretTick=-1;
            turretVictim=null;
            turretMissed=false;
        }
        internal bool tierEconomy=true;
        internal int difficultyLevel=StrategyMatch.StandardDifficulty;
        public int IncomeAt(int level)
        {
            int income=5+(tierEconomy?level-1:0);
            if(difficultyLevel>=StrategyMatch.StandardDifficulty||team==0)return income;
            // Evaluate ownership at payout time, including newly captured bases.
            var aid=StrategyMatch.DifficultyAid(difficultyLevel);
            return (income*(team==1?aid.playerIncome:aid.enemyIncome)+50)/100;
        }
        public int CapacityAt(int level)=>400+(tierEconomy?(level-1)*100:0);
        public int Income=>IncomeAt(tier);
        public int Capacity=>CapacityAt(tier);
        internal readonly List<ProductionOrder> production=new(ProductionOrder.Limit);
        internal readonly ProductionCycle autoProduction=new();
        // Deposits stay at the paying base even when another base builds the unit.
        internal readonly List<ProductionOrder> deposits=new();
        public int SpendableLimit
        {
            get
            {
                // Reserve room for a full refund even if income arrives before cancellation.
                int limit=Capacity-UpgradeDeposit;
                foreach(var job in deposits)limit-=job.Cost;
                return limit;
            }
        }
        public StrategyTile tile;
        public string name;
        public bool port;
        public int team,gold,held,captor,hitUntil,built;
        // Only offline matches assign a player seat. Recheck ownership after each capture.
#if UNITY_EDITOR
        internal static bool EditorUnlimitedFunds;
        internal int editorPlayer;
        internal int freeUpgradeMask;
        public bool UnlimitedFunds=>EditorUnlimitedFunds&&editorPlayer>0&&team==editorPlayer;
#else
        public bool UnlimitedFunds=>false;
#endif
        // Keep income, refunds and checkpoint balances in real gold.
        internal int Budget=>UnlimitedFunds?int.MaxValue:gold;
        public const int MaxTier=4;
        public const int StartingSupply=24,SupplyPerUpgrade=8;
        public int Supply=>StartingSupply+(tier-1)*SupplyPerUpgrade;
        public int tier=1;
        internal static int StepCost(int from)=>from<MaxTier?60*from:0;
        public int UpgradeCost=>StepCost(tier);
        public static int UpgradeSecondsAt(int from)=>from<MaxTier?3*(from+1):0;
        public int UpgradeSeconds=>UpgradeSecondsAt(tier);
        public int UpgradeTicks=>UpgradeSeconds*Battle.Hz;
        internal int upgradeRemaining;
        public bool Upgrading=>upgradeRemaining>0;
        // The tiers are contiguous, so only the active step needs a timer.
        internal int queuedUpgrades;
        // Bit n identifies the prepaid step Tn -> T(n+1) requested by production.
        internal int autoUpgradeMask;
        internal int PendingUpgradeMask=>(1<<PlannedTier)-(1<<tier);
        internal void KeepUpgradesThrough(int target)
        {
            if(target==tier)upgradeRemaining=0;
            queuedUpgrades=Math.Max(0,target-tier-1);
            autoUpgradeMask&=PendingUpgradeMask;
#if UNITY_EDITOR
            freeUpgradeMask&=PendingUpgradeMask;
#endif
        }
        public int PlannedTier=>tier+(Upgrading?1+queuedUpgrades:0);
        public int NextUpgradeCost=>StepCost(PlannedTier);
        public int CostToTier(int target)
        {
            int price=0;
            for(int level=PlannedTier;level<target;level++)price+=StepCost(level);
            return price;
        }
        // Already reserved steps have been paid for. Only spend this base's free gold.
        public int AffordableUpgrades(out int targetTier)
        {
            targetTier=PlannedTier;
            int total=0;
            while(targetTier<MaxTier)
            {
                int price=StepCost(targetTier);
                if(total+price>Budget)break;
                total+=price;
                targetTier++;
            }
            return total;
        }
        internal int StepDeposit(int from)
        {
#if UNITY_EDITOR
            if((freeUpgradeMask&(1<<from))!=0)return 0;
#endif
            return StepCost(from);
        }
        public int LastQueuedCost=>queuedUpgrades>0?StepDeposit(PlannedTier-1):0;
        // A free step is still cancellable even when its deposit is zero.
        internal bool HasUpgradeToCancel(UpgradeCancel mode)=>Upgrading&&
            (mode==UpgradeCancel.All||queuedUpgrades>0&&(mode is UpgradeCancel.Last or UpgradeCancel.Queued));
        public int UpgradeRefund(UpgradeCancel mode)=>mode switch
        {
            UpgradeCancel.Last=>LastQueuedCost,
            UpgradeCancel.Queued=>Upgrading?UpgradeDeposit-StepDeposit(tier):0,
            UpgradeCancel.All=>UpgradeDeposit,
            _=>0
        };
        public int UpgradeDeposit
        {
            get
            {
                int total=0,end=PlannedTier;
                for(int level=tier;level<end;level++)total+=StepDeposit(level);
                return total;
            }
        }
        public float UpgradeProgress=>Upgrading?1f-upgradeRemaining/(float)UpgradeTicks:0;
        public float capture=>held/(float)Hold;
    }

    internal enum FireMode { Auto, Hold, Ambush, AutoAmbush, Rearming, AmbushCombat, AttackMove }

    internal enum RallyStep { None, Move, Escort, Attack, Hold }

    internal sealed class StrategyUnit
    {
        public int id,team,hp,shots;
        public Kind kind;
        public StrategyTile tile,next,goal;
        // Fires and missile warnings share one return point across repeated escapes.
        internal StrategyTile fireOrigin;
        internal int strikeUntil;
        internal int RemainingHop=>next==null?0:Duration-elapsed;
        internal int returnedTick=-1;
        internal Fortification pausedBuild;
        internal FireMode? ambushAfterFire;
        internal bool AtReturnedAmbushPost=>ambushAfterFire.HasValue&&tile==fireOrigin&&next==null;
        internal void CancelFireReturn()
        {
            if(ambushAfterFire.HasValue)ambushPost=null;
            ambushAfterFire=null;
            fireOrigin=null;
            strikeUntil=retryReturn=0;
            pausedBuild=Fortification.None;
        }
        internal int retryReturn;
        public StrategyUnit focus,target,lastVictim,merge;
        public const int QueueLimit=32;
        // A formation can reserve a neighbouring slot while sharing one clickable waypoint.
        internal Queue<(StrategyTile dest,StrategyUnit focus,bool direct,bool attackMove,bool patrol,RallyStep rally,StrategyTile waypoint)> pending;
        // Point zero is the unit's own departure tile. A detour to fight never moves it.
        internal List<StrategyTile> patrolRoute;
        internal List<StrategyTile> patrolMarkers;
        internal StrategyTile PatrolMarker(int i)=>i==patrolIndex||patrolMarkers==null?patrolRoute[i]:patrolMarkers[i];
        internal void AppendPatrol(StrategyTile dest,StrategyTile waypoint)
        {
            if(waypoint!=null&&waypoint!=dest)patrolMarkers??=new List<StrategyTile>(patrolRoute);
            patrolRoute.Add(dest);
            patrolMarkers?.Add(waypoint??dest);
        }
        internal void RemovePatrolPoint(int index)
        {
            patrolRoute.RemoveAt(index);
            patrolMarkers?.RemoveAt(index);
            if(index<patrolIndex)patrolIndex--;
        }
        internal void ResetPatrolMarkers()=>patrolMarkers=null;
        internal int patrolIndex;
        internal bool finishPatrolLegOnce;
        public bool Patrolling=>patrolRoute?.Count>1;
        public int QueuedCount=>pending?.Count??0;
        // The origin, first patrol point and current leg are part of the active order.
        public bool CanCancelLastOrder=>QueuedCount>0||patrolRoute?.Count>2&&patrolIndex<patrolRoute.Count-1;
        internal void Enqueue(StrategyTile dest,StrategyUnit focus,bool direct,bool attackMove,bool patrol=false,RallyStep rally=RallyStep.None,StrategyTile waypoint=null)
        {
            pending??=new();
            pending.Enqueue((dest,focus,direct,attackMove,patrol,rally,waypoint??dest));
        }
        internal void RemovePending(int index)
        {
            int count=pending.Count;
            for(int i=0;i<count;i++)
            {
                var order=pending.Dequeue();
                if(i!=index)pending.Enqueue(order);
            }
        }
        public StrategyBase targetBase,lastBase;
        internal int elapsed,ready,damageTaken,lethalTeam;
        internal Kind lethalWeapon=Kind.Count;
        internal bool blastDeath;
        public Spec Spec=>Rules.Get(kind);
        public bool Air=>Rules.Air(kind);
        public bool Ground=>!Air&&!Rules.Sea(kind);
        public int Range=>AtReturnedAmbushPost||kind==Kind.Infantry&&AmbushCombat?StrategyMatch.AmbushRadius:Reach(kind);
        public static int Reach(Kind k)=>(int)Math.Ceiling(Rules.Get(k).range*.5f);
        public int Minimum=>Rules.Indirect(kind)?2:0;
        // A new move or attack order cancels automatic ambush, including its extra reach.
        public bool InRange(int distance,bool newOrder=false)=>
            distance>=Minimum&&distance<=(newOrder?Reach(kind):Range);
        public int coveredUntil,repairedUntil,servicingUnitUntil;
        internal bool autoSupport,stabilizingPatient;
        internal int nextSupportSwitchTick;
        // On base duty goal stays anchored to the post. Only focus follows the patient.
        public bool baseDuty,returningToBase;
        public StrategyBase SupportSite=>(baseDuty||autoSupport&&focus==null)&&Support?goal?.site:null;
        internal void ReturnToBase()
        {
            focus=null;
            returningToBase=next!=null||tile.Distance(goal)>1;
            servicingUnitUntil=0;
        }
        public StrategyBase RepairSite=>kind==Kind.Repair?SupportSite:null;
        public bool Support=>Rules.Support(kind);
        public bool CanSupport(StrategyUnit ally)=>ally!=null&&ally!=this&&ally.team==team&&
            ally.hp>0&&Rules.Supports(kind,ally.kind);
        internal int lastShotTick=-1,ambushTick=-1,exposedUntil;
        internal StrategyTile ambushPost;
        internal int postDeadline,nextPatrol;
        internal StrategyTile coverPost;
        internal StrategyBase defendedBase;
        internal int coverUntil,nextCover,nextDefense;
        public FireMode fireMode;
        public bool HoldingPosition {get;internal set;}
        public bool HoldOnArrival {get;internal set;}
        // The friendly focus persists while target changes for each volley.
        public bool Escorting=>focus!=null&&focus.team==team&&(!Support||!Rules.Supports(kind,focus.kind));
        internal int nextEscortSearch;
        public bool AttackMoving=>fireMode==FireMode.AttackMove;
        public bool CanCapture=>kind==Kind.Infantry;
        internal Fortification building;
        internal int finishBuild;
        internal bool Sheltered=>kind==Kind.Infantry&&next==null&&tile.fort!=Fortification.None;
        public bool Rearming=>fireMode==FireMode.Rearming;
        public bool AmbushCombat=>fireMode==FireMode.AmbushCombat;
        public bool AfterAmbush=>Rearming||AmbushCombat;
        public bool AutoAmbush=>fireMode==FireMode.AutoAmbush||AfterAmbush;
        public bool holdFire=>fireMode==FireMode.Hold||Rearming;
        public bool Ambushing=>fireMode==FireMode.Ambush||fireMode==FireMode.AutoAmbush;
        public bool HasAmbushOrder=>Ambushing||AfterAmbush;
        public bool InForest=>Ground&&Location.ForestCover;
        public bool StationaryInForest=>hp>0&&next==null&&InForest;
        public bool missed;
        internal bool weatherMissed;
        internal FieldConditions conditions=new(WeatherMode.Clear,Daylight.Day);
        public int TravelTicks(StrategyTile dest)=>conditions.Travel(Rules.Round(BaseTravelTicks(dest)/Rules.MovementScale));
        internal int FastestTravelTicks=>conditions.Travel(Rules.Round(TerrainTicks(GroundType.Road)/Rules.MovementScale));
        internal int BaseTravelTicks(StrategyTile dest)=>TerrainTicks(dest?.terrain??GroundType.Plain);
        int TerrainTicks(GroundType terrain)
        {
            int normal=Rules.Round(2.4*Battle.Hz/Spec.speed);
            if(!Ground)return normal;
            return terrain switch
            {
                GroundType.Hill=>normal*2,
                GroundType.Road or GroundType.Bridge=>Rules.Round(normal/1.35),
                _=>normal
            };
        }
        public int Duration=>TravelTicks(next);
        public float progress=>next==null?0:elapsed/(float)Duration;
#if !SURVIVAL_SERVER
        public Vector3 Position=>next==null?tile.center:Vector3.Lerp(tile.center,next.center,progress);
#endif
        public StrategyTile Location=>progress>=.5f?next:tile;
    }

    internal sealed partial class StrategyMatch
    {
        public const int Width=22,Height=14;
        public const int StandardDifficulty=5,MaxDifficulty=10;
        public static int BotInterval(int level)=>DifficultyAid(level).interval;
        public static int BotDelaySeconds(int level)=>DifficultyAid(level).headStart;

        // Only campaign and solo training select a level. Multiplayer keeps level five.
        internal static (int headStart,int interval,int playerIncome,int enemyIncome,int enemyDamage) DifficultyAid(int level)=>level switch
        {
            1=>(50,10*Battle.Hz,200,40,40),
            2=>(32,7*Battle.Hz,160,60,55),
            3=>(20,5*Battle.Hz,140,75,70),
            4=>(8,3*Battle.Hz,120,85,85),
            _=>(0,Battle.Hz-(level-StandardDifficulty)*Battle.Hz/10,100,100,100)
        };

        int IncomingDamage(int damage,int attacker,int defender)
        {
            int level=Survival?TrainingLevel:CampaignLevel;
            if(level>=StandardDifficulty||defender!=1||damage<=0)return damage;
            if(Survival?!IsBot(attacker):attacker!=2)return damage;
            return Math.Max(1,(damage*DifficultyAid(level).enemyDamage+50)/100);
        }

        public readonly int mission;
        public int CampaignLevel {get;private set;}=StandardDifficulty;
        public void SetCampaignLevel(int level)
        {
            if(Survival||Ticks!=0)throw new InvalidOperationException("Campaign difficulty must be set before combat");
            if(level<1||level>MaxDifficulty)throw new ArgumentOutOfRangeException(nameof(level));
            CampaignLevel=level;
            foreach(var b in Bases)b.difficultyLevel=level;
        }
        public int CampaignDelaySeconds(int level)
        {
            // Keep the original head start on each battlefield at the standard level.
            int opening=Math.Max(5,18-mission);
            if(level<=StandardDifficulty)
            {
                int extra=DifficultyAid(level).headStart;
                // Leave enough time for an actual attack in timed defense missions.
                if(Story?.Defending==true)extra=Math.Min(extra,6*(StandardDifficulty-level));
                return opening+extra;
            }
            return 1+(opening-1)*(MaxDifficulty-level)/(MaxDifficulty-StandardDifficulty);
        }
        public int Region=>mission/TheaterOperation.PerTheater;
        readonly TheaterOperation scenario;
        public TheaterOperation Operation=>scenario??TheaterOperation.All[mission];
        public readonly StrategyTile[] Tiles;
        public readonly int Columns,Rows,LocalTeam,PlayerCount;
        public bool RepairsEnabled {get;internal set;}=true;
        public bool TurretsEnabled {get;internal set;}=true;
        public bool TiersEnabled {get;internal set;}=true;
        public bool TierSightEnabled {get;private set;}=true;
        public bool BaseHealthEnabled {get;private set;}=true;
        public bool BaseRepairsEnabled {get;private set;}=true;
        public bool PriorityRepairsEnabled {get;internal set;}=true;
        public bool StandbyRepairsEnabled {get;internal set;}=true;
        public bool StandbyUnitRepairsEnabled {get;internal set;}=true;
        public bool MedicStandbyEnabled {get;internal set;}=true;
        public bool BaseDispatchEnabled {get;internal set;}=true;
        // All seats must agree on income caps and visibility when rebuilding fog.
        internal void ConfigureTiers(bool enabled,bool economy,bool tierSight=false,bool baseHealth=false,bool tierRecovery=true,bool baseRepairs=true)
        {
            TiersEnabled=enabled;
            TierSightEnabled=enabled&&tierSight;
            BaseHealthEnabled=enabled&&baseHealth;
            BaseRepairsEnabled=BaseHealthEnabled&&RepairsEnabled&&baseRepairs;
            PriorityRepairsEnabled=BaseRepairsEnabled;
            StandbyRepairsEnabled=PriorityRepairsEnabled;
            StandbyUnitRepairsEnabled=StandbyRepairsEnabled;
            MedicStandbyEnabled=StandbyUnitRepairsEnabled&&MedicsEnabled;
            BaseDispatchEnabled=StandbyUnitRepairsEnabled;
            foreach(var b in Bases)
            {
                b.tierEconomy=enabled&&economy;
                b.separateHealth=BaseHealthEnabled;
                b.tierRecovery=BaseHealthEnabled&&tierRecovery;
            }
        }
        public bool MedicsEnabled {get;internal set;}=true;
        public bool Available(Kind k)=>k==Kind.Medic?MedicsEnabled:k!=Kind.Repair||RepairsEnabled;
        public bool Survival=>Columns==SurvivalColumns;
        // The host supplies the sender for commands. Rendering always uses LocalTeam.
        internal int ActingTeam {get;set;}
        public readonly List<StrategyBase> Bases=new();
        public readonly List<StrategyUnit> Units=new();
        public int Ticks {get;private set;}
        public float Time=>Ticks/(float)Battle.Hz;
        public bool Finished {get;private set;}
        public bool Won {get;private set;}
        public int Kills {get;private set;}
        public int Losses {get;private set;}
        public string Error {get;private set;}
        public event Action<StrategyUnit> Fired;
        public event Action<StrategyBase> Captured;
        public event Action<StrategyBase> Upgraded;
        internal event Action<StrategyTile> LocalUnderAttack;
        readonly bool computer;
        int serial;

        StrategyMatch(int columns,int rows,int mission,int players,int localTeam,TheaterOperation scenario=null)
        {
            Columns=columns;
            Rows=rows;
            this.mission=mission;
            this.scenario=scenario;
            LocalTeam=ActingTeam=localTeam;
            PlayerCount=players;
            UpdateConditions();
            int count=columns*rows;
            Tiles=new StrategyTile[count];
            wreckFires=new(Burn,count,(center,id)=>center.Distance(Tiles[id]),KnowsFire);
            parent=new int[count];
            queue=new int[count];
            travel=new int[count];
            traffic=new int[count];
            postValue=new int[count];
            rallyLoad=new int[count];
            rejected=new bool[count];
            vision=new Visibility[count];
            for(int y=0;y<rows;y++)
            for(int x=0;x<columns;x++)
            {
                int id=y*columns+x;
                bool water=Survival?SurvivalWater(x,y):y<Operation.Shore(x)||x==Inlet&&y<=9;
                Tiles[id]=new StrategyTile(id,x,y,water);
            }
            // Row-major order is also the tie-break used by campaign pathfinding.
            var adjacent=new List<int>(6);
            foreach(var t in Tiles)
            {
                adjacent.Clear();
                for(int y=t.row-1;y<=t.row+1;y++)
                for(int x=t.col-1;x<=t.col+1;x++)
                {
                    var n=Tile(x,y);
                    if(n!=null&&n.Distance(t)==1)adjacent.Add(n.id);
                }
                t.neighbors=adjacent.ToArray();
            }
        }
        public StrategyMatch(bool computer=true,int mission=0,TheaterOperation scenario=null):this(Width,Height,mission,2,1,scenario)
        {
            this.computer=computer;
            var op=Operation;
            int wing=mission%TheaterOperation.PerTheater;
            int home=1+wing%3, far=20-wing%3;
            int line=10+wing%2;
            int funds=120+Region*39+wing*16;
            Base(home,op.Shore(home),1,"서부항",380);
            Base(2,line,1,"서부 사령부",360);
            Base(op.north,op.Shore(op.north),0,op.forward,0);
            Base(op.south,wing==2?12:11,0,Region==1?"오아시스":"남부 보급소",0);
            Base(far,op.Shore(far),2,op.port,funds);
            Base(19,line,2,"동부 사령부",funds);
            if(mission>=4)
            {
                Base(5,7,1,"서부 전초지",235);
                Base(16,7,2,"동부 전초지",funds-55);
            }
            if(wing==3||wing==4)Base(13,8,0,"중앙 관측소",0);
            if(mission==19)Base(20,7,2,"연합 지휘소",180);
            for(int team=1;team<=2;team++)
            {
                bool left=team==1;
                int flank=left?4:17;
                Spawn(Tile(flank,op.Shore(flank)),team,Kind.Infantry);
                Spawn(Tile(flank,line),team,Kind.Tank);
                Spawn(Tile(flank,1),team,Kind.Frigate);
                Spawn(Tile(flank,6),team,Kind.Heli);
                var extra=left?op.support:op.opposition;
                Spawn(Tile(left?3:18,Rules.Sea(extra)?0:8),team,extra);
            }
            // The final assault faces a fourth enemy garrison.
            if(mission==19)
            {
                Spawn(Tile(6,9),1,Kind.Destroyer);
                Spawn(Tile(6,4),1,Kind.Fighter);
                Spawn(Tile(5,8),1,Kind.Artillery);
            }
            BuildTerrain();
            RefreshVision();
        }
        public StrategyTile Tile(int x,int y)=>x>=0&&x<Columns&&y>=0&&y<Rows?Tiles[y*Columns+x]:null;
        void Base(int x,int y,int side,string name,int money)
        {
            var tile=Tile(x,y);
            var b=new StrategyBase{tile=tile,name=name,team=side,gold=money};
#if UNITY_EDITOR
            if(!Survival)b.editorPlayer=LocalTeam;
#endif
            b.ResetDefense();
            foreach(int index in tile.neighbors)if(Tiles[index].sea)b.port=true;
            tile.site=b;
            Bases.Add(b);
        }
        public const int PopulationLimit=200;
        public (int used,int capacity) Population(int team)
        {
            if(team<1||team>PlayerCount)return (0,0);
            int used=0,capacity=0;
            foreach(var b in Bases)if(b.team==team)
            {
                capacity+=b.Supply;
                foreach(var job in b.production)used+=Rules.PopulationCost(job.kind);
            }
            foreach(var u in Units)if(u.team==team&&u.hp>0)used+=Rules.PopulationCost(u.kind);
            return (used,Math.Min(capacity,PopulationLimit));
        }
        public int Owned(int team)
        {
            int count=0;
            foreach(var b in Bases)if(b.team==team)count++;
            return count;
        }
        StrategyUnit Spawn(StrategyTile tile,int team,Kind kind)
        {
            var unit=new StrategyUnit{id=++serial,tile=tile,team=team,kind=kind,hp=Rules.Get(kind).hp,conditions=Conditions};
            Units.Add(unit);
            return unit;
        }
        public static bool Traversable(Kind k,StrategyTile t)=>Rules.Air(k)||t.terrain==GroundType.Bridge||Rules.Sea(k)==t.sea;
        public const int TileCapacity=3;
        // Only surface units reserve the two endpoints of a hop.
        int SurfaceLoad(StrategyTile tile,int team,StrategyUnit exclude,out bool hostile)
        {
            int count=0;
            hostile=false;
            foreach(var u in Units)
            {
                if(u==exclude||u.Air||u.tile!=tile&&u.next!=tile||u.hp<=0)continue;
                count++;
                if(u.team!=team)hostile=true;
            }
            return count;
        }
        bool CanEnter(StrategyUnit unit,StrategyTile tile)
        {
            if(unit.Air)return true;
            int count=SurfaceLoad(tile,unit.team,unit,out bool hostile);
            if(hostile||count>=TileCapacity)return false;
            // Keep the final slot open until a capturing squad has reserved a place.
            if(count<TileCapacity-1||tile.site==null||tile.site.team==unit.team||unit.CanCapture)return true;
            foreach(var ally in Units)
                if(ally.CanCapture&&ally.hp>0&&ally.team==unit.team&&(ally.tile==tile||ally.next==tile))return true;
            return false;
        }
        public StrategyTile Deployment(StrategyBase b,Kind k)
        {
            StrategyTile best=null;
            var score=(safe:false,value:int.MinValue);
            foreach(int id in b.tile.neighbors)
            {
                var t=Tiles[id];
                if(t.site!=null||!Traversable(k,t))continue;
                bool hostile=false;
                int count=Rules.Air(k)?0:SurfaceLoad(t,b.team,null,out hostile);
                if(hostile||count>=TileCapacity)continue;
                int value=Survival?-t.Distance(Tile(Columns/2,Rows/2)):(t.col*2+(t.row&1))*(b.team==1?1:-1);
                value-=count*10;
                var candidate=(FalloutThreat(t,Ticks+3*Battle.Hz)==null,value);
                if(candidate.CompareTo(score)>0){score=candidate;best=t;}
            }
            return best;
        }
        internal bool UpgradeQueuesEnabled=true;
        public string UpgradeCheck(StrategyBase b,int team)
        {
            if(Finished||b==null||team<=0||b.team!=team||!Bases.Contains(b))return "아군 기지를 선택하세요.";
            if(!TiersEnabled)return "기지 업그레이드는 모든 참가자에게 최신 버전이 필요합니다.";
            if(b.Upgrading&&!UpgradeQueuesEnabled)return "업그레이드 중";
            if(b.held>0)return "점령 중에는 업그레이드할 수 없습니다.";
            if(b.PlannedTier>=StrategyBase.MaxTier)return "최고 티어 기지입니다.";
            if(b.Budget<b.NextUpgradeCost)return $"{b.name}에 {b.NextUpgradeCost-b.gold} G가 더 필요합니다.";
            return null;
        }
        public bool Upgrade(StrategyBase b,int team,bool maximum=false)
        {
            Error=UpgradeCheck(b,team);
            if(Error!=null)return false;
            int target=b.PlannedTier+1;
            if(maximum&&UpgradeQueuesEnabled)b.AffordableUpgrades(out target);
            ReserveUpgrades(b,target);
            return true;
        }

        // Both manual and production orders validate the entire purchase before committing.
        static void ReserveUpgrades(StrategyBase b,int target,bool automatic=false)
        {
            if(automatic)b.autoUpgradeMask|=(1<<target)-(1<<b.PlannedTier);
#if UNITY_EDITOR
            if(b.UnlimitedFunds)b.freeUpgradeMask|=(1<<target)-(1<<b.PlannedTier);
            else
#endif
                b.gold-=b.CostToTier(target);
            if(!b.Upgrading)b.upgradeRemaining=b.UpgradeTicks;
            b.queuedUpgrades=target-b.tier-1;
        }

        public int PlanUpgrades(List<StrategyBase> sites,int team,List<StrategyBase> plan,UpgradeCancel? cancel=null,bool maximum=false)
        {
            plan.Clear();
            int cost=0;
            foreach(var site in sites)
            {
                if(cancel.HasValue?!CanCancelUpgrade(site,team,cancel.Value):UpgradeCheck(site,team)!=null)continue;
                if(plan.Contains(site))continue;
                plan.Add(site);
                if(cancel.HasValue)cost+=UpgradeCancelTotal(site,cancel.Value);
                else cost+=maximum&&UpgradeQueuesEnabled?site.AffordableUpgrades(out _):site.NextUpgradeCost;
            }
            return cost;
        }

        bool CanCancelUpgrade(StrategyBase b,int team,UpgradeCancel mode)=>
            !Finished&&team>0&&b!=null&&b.team==team&&b.HasUpgradeToCancel(mode)&&Bases.Contains(b);

        public int UpgradeCancelTotal(StrategyBase site,UpgradeCancel mode)
        {
            int refund=site.UpgradeRefund(mode);
            if(!TiersEnabled||!site.HasUpgradeToCancel(mode))return refund;
            int retained=mode==UpgradeCancel.All?site.tier:
                mode==UpgradeCancel.Last?site.PlannedTier-1:site.tier+1;
            foreach(var job in site.production)
                if(Rules.Tier(job.kind)>retained)refund+=job.Cost;
            return refund;
        }

        public int CancelUpgrade(StrategyBase b,int team,UpgradeCancel mode=UpgradeCancel.All)
        {
            if(!CanCancelUpgrade(b,team,mode))return 0;
            int refund=b.UpgradeRefund(mode);
            b.KeepUpgradesThrough(mode==UpgradeCancel.All?b.tier:
                mode==UpgradeCancel.Last?b.PlannedTier-1:b.tier+1);
            b.gold+=refund;
            // Removing a prerequisite must not leave a permanently blocked queue.
            // Use the original payer, including for orders moved between bases.
            for(int i=b.production.Count-1;i>=0;i--)
            {
                var job=b.production[i];
                if(!CanReserveTier(b,job.kind))refund+=RefundOrder(b,job);
            }
            return refund;
        }

        public int CancelUpgradeGroup(List<StrategyBase> sites,int team,out string receipt,UpgradeCancel mode=UpgradeCancel.All)
        {
            var plan=new List<StrategyBase>(sites.Count);
            int refund=PlanUpgrades(sites,team,plan,mode);
            foreach(var site in plan)CancelUpgrade(site,team,mode);
            receipt=UpgradeCancelReceipt(mode,plan.Count,refund);
            return plan.Count;
        }

        internal static string UpgradeCancelReceipt(UpgradeCancel mode,int count,int refund)=>mode switch
        {
            UpgradeCancel.Queued=>$"기지 {count}곳 대기 예약 모두 취소   ·   총 {refund} G 환불",
            UpgradeCancel.Last=>$"기지 {count}곳 마지막 예약 취소   ·   총 {refund} G 환불",
            _=>$"기지 {count}곳 업그레이드 취소   ·   총 {refund} G 환불"
        };

        public int UpgradeGroup(List<StrategyBase> sites,int team,out string receipt,bool maximum=false)
        {
            var plan=new List<StrategyBase>(sites.Count);
            int price=PlanUpgrades(sites,team,plan,maximum:maximum);
            foreach(var site in plan)Upgrade(site,team,maximum);
            receipt=$"기지 업그레이드  {plan.Count}/{sites.Count}   ·   {price} G";
            return plan.Count;
        }

        // Upgrades run alongside the production line on the simulation clock.
        internal void TickUpgrade(StrategyBase b)
        {
            if(!b.Upgrading||b.held>0||--b.upgradeRemaining>0)return;
            int previousMax=b.MaxHP;
            var running=ActiveProduction(b);
            b.tier++;
            b.autoUpgradeMask&=~(1<<(b.tier-1));
#if UNITY_EDITOR
            b.freeUpgradeMask&=~(1<<(b.tier-1));
#endif
            // On unlock, keep the current job ahead of newly eligible orders.
            // Preserve the order of everything else, including across saves.
            if(running!=null&&running.elapsed>0&&ActiveProduction(b)!=running)
            {
                b.production.Remove(running);
                b.production.Insert(0,running);
            }
            if(b.queuedUpgrades>0)
            {
                b.queuedUpgrades--;
                b.upgradeRemaining=b.UpgradeTicks;
            }
            if(BaseHealthEnabled&&b.HP>0)b.HP+=b.MaxHP-previousMax;
            if(TierSightEnabled)Reveal(b.tile,b.team,BaseSight(b.tier));
            Upgraded?.Invoke(b);
        }
        public string ProductionCheck(StrategyBase b,Kind k,int team,out StrategyTile start,
            (int used,int capacity)? previewPopulation=null)
        {
            start=null;
            if(Finished||b==null||b.team!=team||team==0||!Bases.Contains(b)||!Rules.Deployable(k))
                return "아군 기지를 선택하세요.";
            var unavailable=FacilityCheck(b,k,allowUpgrade:true);
            if(unavailable!=null)return unavailable;
            return PurchaseCheck(b,k,team,out start,previewPopulation);
        }
        string FacilityCheck(StrategyBase b,Kind k,bool allowUpgrade=false)
        {
            if(!(allowUpgrade?CanPlanProductionTier(b,k):CanReserveTier(b,k)))
                return $"{Rules.Name(k)} 생산에는 T{Rules.Tier(k)} 기지가 필요합니다.";
            if(!Available(k))return "서버와 모든 참가자에게 최신 버전이 필요합니다.";
            if(Rules.Sea(k)&&!b.port)return "함정은 항구에서만 생산합니다.";
            if(b.held>0)return "점령 중인 기지에서는 생산할 수 없습니다.";
            if(b.production.Count>=ProductionOrder.Limit)return "생산 예약이 가득 찼습니다. 목록을 클릭하면 취소할 수 있습니다.";
            return null;
        }
        string PurchaseCheck(StrategyBase b,Kind k,int team,out StrategyTile start,(int used,int capacity)? previewPopulation)
        {
            start=null;
            // Production and direct dispatch both recheck live capacity before spending.
            // The cheapest unit costs two, keeping the server at most 100 units per side.
            var pop=previewPopulation??Population(team);
            int cost=Rules.PopulationCost(k);
            if(pop.used+cost>pop.capacity)
                return pop.capacity>=PopulationLimit?"최대 인구에 도달했습니다. 부대를 해산해 자리를 확보하세요.":
                    $"인구 {pop.used+cost-pop.capacity} 부족   ·   기지 점령 또는 업그레이드로 한도를 늘리세요.";
            int price=Rules.Get(k).cost+ProductionUpgradeCost(b,k);
            if(b.Budget<price)return $"{b.name}에 {price-b.gold} G가 더 필요합니다.";
            start=Deployment(b,k);
            return start==null?"출격 공간이 없습니다. 기지 주변 부대를 이동하세요.":null;
        }
        public bool CancelRallyAt(StrategyBase b,StrategyTile point,int team)
        {
            if(Finished||team<=0||b==null||b.team!=team||!Bases.Contains(b))return false;
            int index=b.RallyIndexAt(point);
            if(index<0)return false;
            if(index==b.rallyWaypoints.Count)b.DropRallyTarget();
            else b.rallyWaypoints.RemoveAt(index);
            return true;
        }
        public bool ClearRallyQueue(StrategyBase b,int team)
        {
            if(Finished||team<=0||b==null||b.team!=team||!Bases.Contains(b)||b.rallyWaypoints.Count==0)return false;
            // Restore the first ground stop with its original order, including a hold
            // that acted as a move while it was an intermediate waypoint.
            var first=b.rallyWaypoints[0];
            return b.SetRally(first.tile,attackMove:first.attackMove,patrol:first.patrol,hold:first.hold);
        }
        public bool CancelLastRally(StrategyBase b,int team)
        {
            if(Finished||team<=0||b==null||b.team!=team||!Bases.Contains(b)||b.RallyCount==0)return false;
            b.DropRallyTarget();
            return true;
        }
        public bool SetRallyPoint(StrategyBase b,StrategyTile dest,int team,bool append=false,bool attackMove=false,bool patrol=false,bool hold=false)
        {
            if(Finished||team<=0||b==null||b.team!=team||!Bases.Contains(b)||
               dest==null||(uint)dest.id>=Tiles.Length||Tiles[dest.id]!=dest)return false;
            if(attackMove&&patrol||hold&&(attackMove||patrol))return false;
            return b.SetRally(dest==b.tile&&!append&&!attackMove&&!patrol&&!hold?null:dest,append:append,attackMove:attackMove,patrol:patrol,hold:hold);
        }
        public bool SetRallyLeader(StrategyBase b,StrategyUnit leader,int team,bool append=false)
        {
            if(Finished||team<=0||b==null||b.team!=team||!Bases.Contains(b)||
                leader==null||leader.team!=team||leader.hp<=0||!Units.Contains(leader))return false;
            return b.SetRally(null,leader,append:append);
        }
        public bool SetAttackRally(StrategyBase b,StrategyBase site,StrategyUnit enemy,int team,bool append=false)
        {
            if(Finished||team<=0||b==null||b.team!=team||!Bases.Contains(b)||(site==null)==(enemy==null))return false;
            if(enemy!=null)
            {
                if(enemy.team<=0||enemy.team==team||!Units.Contains(enemy)||!Spotted(enemy,team))return false;
            }
            else if(site.team<=0||site.team==team||!Bases.Contains(site))return false;
            return b.SetRally(site?.tile,enemy,attack:true,append:append);
        }
        StrategyUnit Launch(StrategyBase b,Kind k,int team,StrategyTile start,bool useRally)
        {
            b.built++;
            var unit=Spawn(start,team,k);
            RefreshVision();
            if(!useRally||b.rallyPoint==null)return unit;
            var last=b.rallyHold?RallyStep.Hold:b.attackRally?RallyStep.Attack:b.rallyLeader!=null?RallyStep.Escort:RallyStep.Move;
            var path=b.rallyWaypoints;
            if(path.Count==0)StartRallyStep(unit,last,b.rallyPoint,b.rallyUnit,b.rallyAttackMove,b.rallyPatrol);
            else
            {
                // Each purchase owns its orders even when the base is retasked or captured.
                for(int i=1;i<path.Count;i++)
                    unit.Enqueue(path[i].tile,null,false,path[i].attackMove&&!unit.Support,path[i].patrol,rally:RallyStep.Move);
                unit.Enqueue(b.rallyPoint,b.rallyUnit,false,b.rallyAttackMove&&!unit.Support,b.rallyPatrol,rally:last);
                var first=path[0];
                if(!StartRallyStep(unit,RallyStep.Move,first.tile,null,first.attackMove,first.patrol))
                {
                    if(first.patrol)FinishOrder(unit);
                    else unit.pending.Clear();
                }
            }
            return unit;
        }

        // Find the nearest firing position for a focus order, or route directly to the
        // destination. Re-evaluate between hops as traffic and defenders change.
        readonly int[] parent,queue,travel,traffic;
        // A stable min-heap keeps the AI, preview and actual movement on the same
        // weighted route. Every edge entering a tile has the same cost.
        int heapSize;
        void Push(int id,int ticks)
        {
            int at=heapSize++;
            travel[id]=ticks;
            while(at>0)
            {
                int above=(at-1)/2;
                if(travel[queue[above]]<=ticks)break;
                queue[at]=queue[above];
                at=above;
            }
            queue[at]=id;
        }
        int Pop()
        {
            int first=queue[0],last=queue[--heapSize],at=0;
            while(2*at+1<heapSize)
            {
                int child=2*at+1;
                if(child+1<heapSize&&travel[queue[child+1]]<travel[queue[child]])child++;
                if(travel[last]<=travel[queue[child]])break;
                queue[at]=queue[child];
                at=child;
            }
            queue[at]=last;
            return first;
        }
        StrategyTile Route(StrategyUnit u,StrategyTile goal,StrategyUnit focus,List<StrategyTile> path=null,bool adjacent=false,StrategyTile post=null,FireMove fireMove=FireMove.None,bool allowFire=false,bool ignoreFallout=false)
        {
            bool escape=fireMove==FireMove.Escape;
            bool emergency=fireMove!=FireMove.None;
            var start=u.next??u.tile;
            var aim=focus?.Location??goal;
            bool siege=!emergency&&focus==null&&goal.site!=null&&goal.site.team!=u.team&&goal.site.team!=0&&goal.site.HP>0;
            // A service order stops on an adjacent land tile, including along the shore.
            bool service=focus!=null&&focus.team==u.team;
            bool fire=focus!=null || siege&&Rules.CanAttack(u.kind,Kind.HQ);
            if(!fire&&!Traversable(u.kind,goal))return null;
            bool fallout=!ignoreFallout&&HasFallout();
            bool exposed=escape&&fallout&&FalloutThreat(start,EvacuationHorizon(u))!=null;
            bool inside=exposed&&FalloutAt(start)!=null;
            if(fallout&&!escape&&!fire&&!adjacent&&FalloutAt(aim)!=null)return null;
            Array.Fill(parent,-1);
            Array.Clear(traffic,0,traffic.Length);
            if(!u.Air)foreach(var other in Units)
            {
                if(other==u||other.Air||!emergency&&!Spotted(other,u.team))continue;
                int load=other.team!=u.team?TileCapacity+1:1;
                traffic[other.tile.id]+=load;
                if(other.next!=null)traffic[other.next.id]+=load;
            }
            bool avoid=!u.Air&&wreckFires.PrepareRoutes();
            int normal=avoid?u.TravelTicks(null):0;
            int fastest=avoid?u.FastestTravelTicks:0;
            int depart=Ticks+u.RemainingHop;
            int safest=escape&&avoid?wreckFires.Danger(start.id,Ticks):0;
            var fallback=start;
            heapSize=0;
            Push(start.id,0);
            parent[start.id]=start.id;
            while(heapSize>0)
            {
                var here=Tiles[Pop()];
                if(escape)
                {
                    // Inside a zone the quickest exit may cross several hot
                    // hexes. Never stop in another plume or on burning wreckage.
                    if(!exposed||FalloutThreat(here,depart+travel[here.id]+u.TravelTicks(null)+Battle.Hz)==null)
                    {
                        int risk=avoid?wreckFires.Danger(here.id,Ticks):0;
                        if(risk==0)return FirstStep(here);
                        if(risk<safest){safest=risk;fallback=here;}
                    }
                }
                else if(adjacent||service?here.Distance(aim)<=1:fire?FiringPosition(u,here,aim,focus):here==aim)
                    return FirstStep(here);
                foreach(int id in here.neighbors)
                {
                    if(parent[id]!=-1)continue;
                    var t=Tiles[id];
                    if(!allowFire&&u.Ground&&Woods.cells.Count>0&&
                       Woods.Unsafe(id,Ticks,here==start?u.TravelTicks(t):0))continue;
                    if(post!=null&&t.Distance(post)>(u.Escorting?EscortRadius:SupportRadius))continue;
                    if(!Traversable(u.kind,t))continue;
                    if(traffic[id]>=TileCapacity&&(emergency||!(traffic[id]>TileCapacity&&t==aim&&u.Ground)))continue;
                    if(emergency&&((t!=aim&&t.site!=null&&t.site.team!=u.team)||here==start&&!CanEnter(u,t)))continue;
                    if(fireMove==FireMove.Return&&(avoid&&wreckFires.Burning(id,Ticks)||
                        u.strikeUntil>0&&StrikeRisk(u,t)>0))continue;
                    if(u.Ground&&t.site!=null&&t.site.team!=0&&t.site.team!=u.team&&t!=aim)continue;
                    int step=u.TravelTicks(t);
                    // Reserve a safe arrival, not just a hex that is clear now.
                    if(fallout&&!inside)
                    {
                        // A pre-emptive retreat can pass through still-clear
                        // cells on the way out, never through an active plume.
                        int through=depart+travel[here.id]+step;
                        if(FalloutThreat(t,through+(exposed?0:Battle.Hz))!=null)continue;
                    }
                    parent[id]=here.id;
                    if(avoid&&wreckFires.Affected(id))
                    {
                        // A lower bound from the start keeps the cost independent of
                        // predecessor, even when roads allow an earlier arrival.
                        int arrival=depart+(start.Distance(t)-1)*fastest+(step+1)/2;
                        step+=normal*wreckFires.Detour(id,arrival,escape?0:u.team);
                    }
                    Push(id,travel[here.id]+step);
                }
            }
            // Only a trapped unit may cross burning ground to reach safety.
            if(escape&&!allowFire&&u.Ground&&(Woods.Hot(start.id,Ticks)||exposed&&Woods.cells.Count>0))
                return Route(u,goal,focus,fireMove:fireMove,allowFire:true);
            return escape?FirstStep(fallback):null;

            StrategyTile FirstStep(StrategyTile end)
            {
                var first=end;
                while(end!=start)
                {
                    path?.Add(end);
                    first=end;
                    end=Tiles[parent[end.id]];
                }
                path?.Reverse();
                return first;
            }
        }
        public bool Preview(StrategyUnit u,StrategyTile goal,StrategyUnit focus,List<StrategyTile> path,bool direct=true)
        {
            path.Clear();
            if(u?.Escorting==true&&focus==u.focus)return Route(u,goal,focus,path)!=null;
            if(u?.baseDuty==true&&focus!=null&&u.focus==focus&&goal==u.goal)
                return Route(u,goal,focus,path,post:goal)!=null;
            return CheckOrder(u,goal,focus,path,direct&&focus==null&&CanAssignToBase(u,goal))==null;
        }
        // A deliberate target may be outside the automatic search radius or have no free slots.
        public bool CanAssignToBase(StrategyUnit u,StrategyTile goal)=>
            goal?.site is StrategyBase site&&site.team!=0&&site.team==u?.team&&
            (u.kind==Kind.Medic?MedicStandbyEnabled:u.kind==Kind.Repair&&PriorityRepairsEnabled&&
                (StandbyRepairsEnabled||site.held==0&&site.HP<site.MaxHP));

        // Dragging to a healthy base still lets a truck enter it for resupply or recall.
        public bool MoveIntoBase(StrategyTile goal)=>StandbyRepairsEnabled&&goal?.site is StrategyBase site&&
            site.team==LocalTeam&&site.HP==site.MaxHP;

        string CheckOrder(StrategyUnit u,StrategyTile goal,StrategyUnit focus,List<StrategyTile> path,bool station=false)
        {
            if(Finished||goal==null||u==null||u.hp<=0)return "부대를 선택하세요.";
            if(focus!=null)
            {
                if(!Spotted(focus,u.team))return "시야 밖의 부대는 지정할 수 없습니다.";
                if(focus.team==u.team)
                {
                    if(u==focus||u.Support&&!u.CanSupport(focus))return "이 부대는 해당 아군을 지원할 수 없습니다.";
                    // Recheck the chain when a queued order becomes active as well.
                    if(!u.Support&&EscortCycle(u,focus))return "서로를 호위하도록 지정할 수 없습니다.";
                }
                else if(!Rules.CanAttack(u.kind,focus.kind))
                    return "이 병종은 해당 적을 공격할 수 없습니다.";
            }
            else
            {
                bool assault=goal.site!=null&&goal.site.team!=0&&goal.site.team!=u.team;
                if(assault&&goal.site.HP>0&&!Rules.CanAttack(u.kind,Kind.HQ)&&!u.Air)
                    return "이 병종은 기지 방어를 공격할 수 없습니다.";
                if(!Traversable(u.kind,goal)&&!(assault&&goal.site.HP>0))
                    return goal.sea?"지상 부대는 바다를 건널 수 없습니다.":"함정은 바다에서만 이동합니다.";
            }
            if(Route(u,goal,focus,path,adjacent:station)!=null)return null;
            // Validation only. Keep a temporarily blocked waypoint without
            // drawing or executing a path through fire or a radioactive zone.
            if((u.Ground&&Woods.cells.Count>0||HasFallout())&&
               Route(u,goal,focus,adjacent:station,allowFire:true,ignoreFallout:true)!=null)return null;
            return "경로가 막혔거나 목적지를 사용할 수 없습니다.";
        }
        public bool Order(StrategyUnit u,StrategyTile goal,StrategyUnit focus=null,bool direct=true,bool attackMove=false,bool append=false,bool patrol=false,StrategyTile waypoint=null)
        {
            bool station=!patrol&&direct&&focus==null&&CanAssignToBase(u,goal);
            Error=CheckOrder(u,goal,focus,null,station);
            if(Error!=null)return false;
            if(patrol&&(focus!=null||!Traversable(u.kind,goal)))
            {
                Error="이 부대가 이동할 수 있는 순찰 지점을 선택하세요.";
                return false;
            }
            if(append&&u.goal!=null&&!u.autoSupport)
            {
                if(patrol&&u.Patrolling&&u.QueuedCount==0)
                {
                    if(u.patrolRoute[u.patrolRoute.Count-1]==goal)return true;
                    if(u.patrolRoute.Count<=StrategyUnit.QueueLimit)
                    {
                        u.AppendPatrol(goal,waypoint);
                        return true;
                    }
                    Error=$"순찰 지점은 최대 {StrategyUnit.QueueLimit}개입니다.";
                    return false;
                }
                if(u.QueuedCount>=StrategyUnit.QueueLimit)
                {
                    Error=$"부대마다 최대 {StrategyUnit.QueueLimit}개까지 예약할 수 있습니다.";
                    return false;
                }
                u.Enqueue(goal,focus,direct,attackMove,patrol,waypoint:waypoint);
                return true;
            }
            if(patrol&&goal==u.Location)
            {
                Error="현재 위치와 다른 순찰 지점을 선택하세요.";
                return false;
            }
            u.pending?.Clear();
            BeginOrder(u,goal,focus,station,attackMove,patrol);
            return true;
        }
        void BeginOrder(StrategyUnit u,StrategyTile goal,StrategyUnit focus,bool station,bool attackMove,bool patrol,bool hold=false)
        {
            u.building=Fortification.None;
            u.CancelFireReturn();
            u.HoldingPosition=false;
            u.HoldOnArrival=hold;
            u.finishPatrolLegOnce=false;
            u.nextEscortSearch=0;
            u.patrolRoute?.Clear();
            u.ResetPatrolMarkers();
            if(patrol)
            {
                u.patrolRoute??=new();
                u.patrolRoute.Add(u.Location);
                u.patrolRoute.Add(goal);
                u.patrolIndex=1;
                u.fireMode=FireMode.Auto;
                // Consecutive Shift+P orders behind a move form one circuit.
                // A later move or target ends the patrol. Visit its stops once in that case.
                bool circuit=true;
                if(u.QueuedCount>0&&u.pending.Peek().rally==RallyStep.Move)
                    foreach(var leg in u.pending)
                        if(!leg.patrol){circuit=false;break;}
                while(circuit&&u.QueuedCount>0&&u.pending.Peek().patrol)
                {
                    var leg=u.pending.Dequeue();
                    var point=leg.rally==RallyStep.Move?ProductionDestination(u,leg.dest):leg.dest;
                    if(point==null)continue;
                    if(point!=u.patrolRoute[u.patrolRoute.Count-1])u.AppendPatrol(point,leg.waypoint);
                }
            }
            u.baseDuty=station;
            u.returningToBase=false;
            u.autoSupport=false;
            u.servicingUnitUntil=0;
            u.goal=goal;
            u.focus=focus;
            u.merge=null;
            if(!patrol&&attackMove&&!u.Support&&focus==null)u.fireMode=FireMode.AttackMove;
            else if(u.AttackMoving||u.HasAmbushOrder||focus!=null||goal.site!=null&&goal.site.team!=0&&goal.site.team!=u.team)
                u.fireMode=FireMode.Auto;
        }
        // Silence follows the shooter, including shots taken before entering the woods.
        public int AmbushWait(StrategyUnit u)=>u.lastShotTick<0?0:
            Math.Max(0,ExposureSeconds*Battle.Hz-(Ticks-u.lastShotTick));
        bool ConcealedForAmbush(StrategyUnit u)=>u.StationaryInForest&&AmbushWait(u)==0&&!ObservedByEnemy(u);
        public bool CanStartAmbush(StrategyUnit u,bool automatic=false)=>!Finished&&u!=null&&
            !u.Support&&!u.AutoAmbush&&(!u.Ambushing||automatic)&&ConcealedForAmbush(u);

        void ArmAmbush(StrategyUnit u,bool automatic)
        {
            Halt(u);
            u.target=null;
            u.targetBase=null;
            u.fireMode=automatic?FireMode.AutoAmbush:FireMode.Ambush;
            if(u.ambushPost!=null)u.postDeadline=Ticks+16*Battle.Hz;
        }

        public bool SetAmbush(StrategyUnit u,bool enabled,bool automatic=false)
        {
            if(Finished||u==null||u.hp<=0)return false;
            if(!enabled)
            {
                if(!u.HasAmbushOrder&&!u.ambushAfterFire.HasValue)return false;
                u.ambushAfterFire=null;
                u.fireMode=FireMode.Auto;
                return true;
            }
            if(!CanStartAmbush(u,automatic))return false;
            ArmAmbush(u,automatic);
            return true;
        }
        public void SetHoldFire(StrategyUnit u,bool hold)
        {
            if(u.Support)return;
            u.ambushAfterFire=null;
            u.fireMode=hold?FireMode.Hold:FireMode.Auto;
            if(!hold)return;
            u.target=null;
            u.targetBase=null;
            var site=u.goal?.site;
            if(!u.Escorting&&(u.focus!=null||site!=null&&site.team!=0&&site.team!=u.team))Halt(u);
        }
        public void HoldPosition(StrategyUnit u)
        {
            if(Finished||u==null||u.hp<=0)return;
            Halt(u);
            // Location is the hex used for sight and range, including halfway through a hop.
            u.tile=u.Location;
            u.next=null;
            u.elapsed=0;
            u.target=null;
            u.targetBase=null;
            u.fireMode=FireMode.Auto;
            u.HoldingPosition=true;
        }
        public bool ClearQueuedOrders(StrategyUnit u)
        {
            if(Finished||u==null||u.team!=ActingTeam||u.hp<=0)return false;
            bool changed=u.QueuedCount>0;
            u.pending?.Clear();
            if(!u.Patrolling||u.patrolRoute.Count<=2)return changed;
            u.ResetPatrolMarkers();

            // Keep the original shuttle. Finish an active extension once, without
            // changing the current hop, combat target or the order's destination.
            int keep=2;
            if(u.patrolIndex>=2)
            {
                changed|=!u.finishPatrolLegOnce;
                u.finishPatrolLegOnce=true;
                u.patrolRoute[2]=u.goal;
                u.patrolIndex=2;
                keep=3;
            }
            if(u.patrolRoute.Count==keep)return changed;
            u.patrolRoute.RemoveRange(keep,u.patrolRoute.Count-keep);
            return true;
        }

        public bool CancelLastOrder(StrategyUnit u)
        {
            if(Finished||u==null||u.team!=ActingTeam||u.hp<=0||!u.CanCancelLastOrder)return false;
            if(u.QueuedCount>0)u.RemovePending(u.QueuedCount-1);
            else u.RemovePatrolPoint(u.patrolRoute.Count-1);
            return true;
        }

        public void Halt(StrategyUnit u)
        {
            u.building=Fortification.None;
            u.CancelFireReturn();
            u.HoldingPosition=false;
            u.pending?.Clear();
            FinishOrder(u);
        }
        void FinishOrder(StrategyUnit u)
        {
            u.patrolRoute?.Clear();
            u.ResetPatrolMarkers();
            u.finishPatrolLegOnce=false;
            u.HoldOnArrival=false;
            if(u.AttackMoving)u.fireMode=FireMode.Auto;
            u.baseDuty=u.returningToBase=false;
            u.autoSupport=false;
            u.servicingUnitUntil=0;
            u.goal=null;
            u.focus=null;
            u.merge=null;
            // Recheck vision and reachability from the actual end of the previous leg.
            while(u.hp>0&&u.QueuedCount>0)
            {
                var order=u.pending.Dequeue();
                if(order.rally!=RallyStep.None)
                {
                    if(StartRallyStep(u,order.rally,order.dest,order.focus,order.attackMove,order.patrol))break;
                    continue;
                }
                if(order.focus!=null&&!Spotted(order.focus,u.team))continue;
                var goal=order.focus?.Location??order.dest;
                if(order.patrol&&(goal==u.Location||!Traversable(u.kind,goal)))continue;
                bool station=!order.patrol&&order.direct&&order.focus==null&&CanAssignToBase(u,goal);
                if(CheckOrder(u,goal,order.focus,null,station)!=null)continue;
                BeginOrder(u,goal,order.focus,station,order.attackMove,order.patrol);
                break;
            }
        }
        void AdvanceHop(StrategyUnit u)
        {
            if(u.next==null)return;
            u.elapsed++;
            if(u.elapsed<u.Duration)return;
            u.tile=u.next;u.next=null;u.elapsed=0;
        }
        void PauseConstruction(StrategyUnit u)
        {
            if(u.building==Fortification.None)return;
            u.pausedBuild=u.building;
            u.building=Fortification.None;
            u.finishBuild=Math.Max(1,u.finishBuild-Ticks);
        }

        int EvacuationHorizon(StrategyUnit u)=>Ticks+u.TravelTicks(null)+Battle.Hz;

        // A direct order cancels this detour through CancelFireReturn. Queued
        // waypoints, patrol indices and live targets stay on the normal order.
        void UpdateEvacuation(StrategyUnit u,bool fallout)
        {
            if(u.next!=null)
            {
                // A detonation can invalidate a reserved hop. Reverse in place
                // without teleporting or cancelling the rest of the order.
                int arrival=Ticks+u.RemainingHop;
                if(fallout&&FalloutThreat(u.next,arrival+Battle.Hz) is MissileStrike ahead&&
                   (!u.Ground||!Woods.Hot(u.tile.id,Ticks)))
                {
                    // If both ends are exposed, turn a column headed deeper
                    // inward only on impact. Subsequent hops belong to the exit path.
                    if(FalloutThreat(u.tile,EvacuationHorizon(u))==null||ahead.Impact==Ticks&&
                        u.tile.Distance(ahead.target)>u.next.Distance(ahead.target))ReverseHop(u);
                }
                return;
            }
            var zone=fallout?FalloutThreat(u.tile,EvacuationHorizon(u)):null;
            if(zone!=null)
            {
                u.fireOrigin??=u.tile;
                u.strikeUntil=Math.Max(u.strikeUntil,zone.Impact);
                PauseConstruction(u);
            }
            if(u.fireOrigin==null)return;
            bool escape=zone!=null||!u.Air&&wreckFires.PrepareRoutes()&&wreckFires.Danger(u.tile.id,Ticks)>0;
            if(!escape)
            {
                if(u.strikeUntil>0&&Ticks<=u.strikeUntil)return;
                // Returning automatically to an unsafe post would undo the evacuation.
                // A new direct order still supersedes the saved return as usual.
                var destination=u.HoldingPosition||u.goal==null?u.fireOrigin:u.focus?.Location??u.goal;
                int horizon=u.strikeUntil>0?Ticks+MissileStrike.FalloutSeconds*Battle.Hz:EvacuationHorizon(u);
                if(fallout&&FalloutThreat(destination,horizon)!=null)return;
                if((u.strikeUntil>0||u.fireOrigin.Scorched)&&u.goal!=null&&!u.HoldingPosition)
                {
                    if(u.strikeUntil>0)u.returnedTick=Ticks;
                    u.CancelFireReturn();
                    return;
                }
                if(u.strikeUntil>0&&StrikeRisk(u,u.fireOrigin)>0)return;
                if(!u.Air&&wreckFires.Burning(u.fireOrigin.id,Ticks))return;
                if(u.tile==u.fireOrigin)
                {
                    // Recheck concealment with this tick's sight picture before releasing the post.
                    if(u.ambushAfterFire.HasValue&&u.InForest)return;
                    var build=u.pausedBuild;
                    // A bot decision on the same tick must not overwrite a restored order.
                    if(u.strikeUntil>0)u.returnedTick=Ticks;
                    u.CancelFireReturn();
                    if(build!=Fortification.None&&CanBuild(u,build,u.team))
                    {
                        u.building=build;
                        u.finishBuild+=Ticks;
                        if(u.coverPost==u.tile)u.coverUntil=u.finishBuild+4*Battle.Hz;
                    }
                    return;
                }
                if(Ticks<u.retryReturn)return;
                // A formation may have filled the old position while the unit was away.
                if(!CanEnter(u,u.fireOrigin)){u.retryReturn=Ticks+Battle.Hz/2;return;}
            }
            var step=Route(u,escape?u.tile:u.fireOrigin,null,fireMove:escape?FireMove.Escape:FireMove.Return);
            if(step==null||step==u.tile)
            {
                if(!escape)u.retryReturn=Ticks+Battle.Hz/2;
                return;
            }
            StartEvacuationStep(u,step);
        }

        static void StartEvacuationStep(StrategyUnit u,StrategyTile step)
        {
            u.fireOrigin??=u.tile;
            if(u.tile==u.fireOrigin&&u.InForest&&u.HasAmbushOrder)
                u.ambushAfterFire=u.AutoAmbush?FireMode.AutoAmbush:FireMode.Ambush;
            if(!u.ambushAfterFire.HasValue&&u.strikeUntil==0)u.ambushPost=null;
            if(u.HasAmbushOrder)u.fireMode=FireMode.Auto;
            u.next=step;
        }

        void Move(StrategyUnit u)
        {
            if(u.next!=null)return;
            if(u.merge!=null){ApproachAlly(u);return;}
            if(u.goal==null)return;
            if(u.Escorting){FollowAlly(u);return;}
            if(u.CanSupport(u.focus)&&u.tile.Distance(u.focus.Location)<=1)
            {
                if(u.QueuedCount>0&&u.focus.hp>=u.focus.Spec.hp)FinishOrder(u);
                return;
            }
            if(u.baseDuty&&u.focus!=null)
            {
                var step=Route(u,u.goal,u.focus,post:u.goal);
                if(step!=null&&CanEnter(u,step)){u.next=step;return;}
                u.ReturnToBase();
            }
            if(u.SupportSite!=null&&u.tile.Distance(u.goal)<=1)
            {
                if(u.QueuedCount>0)FinishOrder(u);
                return;
            }
            if(u.focus==null&&u.goal==u.tile)
            {
                if(u.HoldOnArrival&&u.QueuedCount==0){HoldPosition(u);return;}
                if(u.QueuedCount>0||u.Patrolling)
                {
                    if(u.CanCapture&&u.tile.site!=null&&u.tile.site.team!=u.team)return;
                    if((u.AttackMoving||u.Patrolling&&!u.Support&&!u.holdFire)&&EngageOnRoute(u))return;
                }
                if(u.Patrolling&&u.QueuedCount==0)
                {
                    if(u.finishPatrolLegOnce)
                    {
                        u.RemovePatrolPoint(u.patrolIndex);
                        u.patrolIndex--;
                        u.finishPatrolLegOnce=false;
                    }
                    u.patrolIndex=(u.patrolIndex+1)%u.patrolRoute.Count;
                    u.goal=u.patrolRoute[u.patrolIndex];
                    return;
                }
                FinishOrder(u);
                return;
            }
            else if(!u.Ground&&u.goal.site!=null&&u.goal.site.HP==0&&!Traversable(u.kind,u.goal))
            {FinishOrder(u);return;}
            if(u.AttackMoving||u.Patrolling&&!u.Support&&!u.holdFire)
            {
                if(EngageOnRoute(u))return;
            }
            else if(u.focus==null&&u.goal.site!=null&&u.goal.site.team!=u.team&&u.target?.hp>0)return;
            var next=Route(u,u.goal,u.focus,adjacent:u.SupportSite!=null);
            if(next==null||next==u.tile||!CanEnter(u,next))return;
            u.next=next;
        }
    }
}
