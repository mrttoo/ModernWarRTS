using System;
using System.Collections.Generic;
using UnityEngine;

namespace Coast
{
    public sealed class FighterUnit
    {
        public readonly int id, level, maxHp, damage;
        public readonly Kind kind;
        public readonly bool enemy, hold;
        public readonly Vector2 start;
        internal FireMode fireMode;
        internal int ambushTick=-1000,guardUntil;
        internal bool passedForest;
        internal bool Ambushing=>fireMode==FireMode.AutoAmbush;
        internal bool AfterAmbush=>fireMode is FireMode.Rearming or FireMode.AmbushCombat;
        internal bool Waiting=>Ambushing||fireMode==FireMode.Rearming;
        internal bool AtReturnedAmbushPost=>ambushAfterFire&&originCell==fireOrigin&&nextCell<0;
        public float range=>Ambushing||AtReturnedAmbushPost||kind==Kind.Infantry&&fireMode==FireMode.AmbushCombat?
            StrategyMatch.AmbushRadius:spec.range;
        public float min=>Ambushing&&Rules.Indirect(kind)?StrategyMatch.AmbushRadius:spec.min;
        internal readonly Spec spec;
        internal int readyTick, aimTick, idleTicks, bossIdleTicks, pending;
        public Vector2 pos, dir;
        internal Vector2 course;
        internal int originCell,nextCell=-1,nextPlan;
        internal float hop;
        internal bool spotted;
        internal bool InSight=>!enemy||spotted;
        internal bool Visible=>alive&&InSight;
        internal FighterUnit VisibleTarget=>target!=null&&target.Visible?target:null;
        internal int Location=>nextCell>=0&&hop>=.5f?nextCell:originCell;
        internal float airspeed, turnRate;
        internal int leg=1,bankSign;
        public int hp, damageDealt, shots, kills, lastShotTick = -1000, lastHitTick = -1000;
        internal int coverTick=-1000;
        public bool moving;
        internal int fireOrigin=-1;
        internal bool ambushAfterFire;
        internal bool escapingFire=>fireOrigin>=0;
        public bool alive => hp > 0;
        public float idle => idleTicks / 20f;
        public string status { get; internal set; } = "대기";
        public FighterUnit target;
        public string Cell => Rules.Cell(Mathf.RoundToInt(start.x-StageHex.Offset((int)start.y)), (int)start.y);

        internal FighterUnit(int id, Kind kind, int level, Vector2 position, bool hold, int stage)
        {
            this.id = id;
            this.level = level;
            this.kind = kind;
            this.hold = hold;
            enemy = id < 0;
            start = pos = position;
            originCell=StageHex.Index(position);
            dir = enemy ? Vector2.left : Vector2.right;
            spec = kind == Kind.Boss ? Rules.Fortress(stage) : Rules.Get(kind, enemy);
            if (kind == Kind.Fighter) airspeed = Battle.JetMinimum;
            bool scale = enemy && kind != Kind.Boss;
            var mission = Stages.Get(stage);
            maxHp = hp = scale ? Rules.Round(spec.hp * mission.enemyHealthPercent / 100.0) : spec.HP(level);
            damage = scale ? Rules.Round(spec.damage * mission.enemyDamagePercent / 100.0) : spec.Damage(level);
        }

        internal bool Within(Vector2 point)
        {
            float d=StageHex.Distance(pos,point);
            return d>=min-.00001f&&d<=range+.00001f;
        }
    }

    public sealed class Shot
    {
        public int id;
        public FighterUnit source, target;
        public Vector2 pos, origin, dest;
        public float progress;
        public bool arc,ambush;
        internal int fired;
        internal bool concealed;
        internal bool Visible=>!concealed&&source.InSight&&target.InSight;
        internal float traveled;
    }

    public struct Impact
    {
        public Vector2 pos;
        public FighterUnit source, target;
        public bool explosion, kill, detonation;
        public int damage;
    }

    public sealed partial class Battle
    {
        public readonly List<FighterUnit> Units = new List<FighterUnit>(32);
        public readonly List<Shot> Shots = new List<Shot>(32);
        public readonly List<Impact> Impacts = new List<Impact>(32);
        // A shell can land on empty terrain or damage several units away
        // from its destination. Preserve the landing once per projectile.
        internal readonly List<Shot> Landings = new();
        readonly List<(FighterUnit plane,int cell,int tick)> crashes=new();
        // Store remaining allied HP in thousandths, compatible with existing record slots.
        public int Strength
        {
            get
            {
                int hp=0,total=0;
                foreach(var u in Units)if(!u.enemy){hp+=u.hp;total+=u.maxHp;}
                return total==0?0:Rules.Round(1000.0*hp/total);
            }
        }
        public readonly int Stage;
        public readonly float Limit;
        public int Kills { get; private set; }
        public int Spawned { get; private set; }
        public int Wave { get; private set; }
        public int Ticks { get; private set; }
        public float Time => Ticks / (float)Hz;
        public bool Won { get; private set; }
        public bool Finished { get; private set; }
        public FighterUnit Boss { get; private set; }
        public FighterUnit FirstLoss { get; private set; }
        public FighterUnit MVP { get; private set; }
        public bool BossPending => bossAt > 0 && Boss == null;
        public float BossDelay => BossPending ? (bossAt - Ticks) / (float)Hz : 0;
        public float WarningTime => Math.Max(0, warningAt - Ticks) / (float)Hz;
        public Vector2 WarningPos { get; private set; }
        public string Reason { get; private set; } = "";
        public string Threat { get; private set; } = "";
        public string Tip { get; private set; } = "";

        readonly StageDef stage;
        readonly int[] incoming = new int[(int)Kind.Count];
        int shotId, bossAt, warnAgain, warningAt, barrages;
        public bool FocusStrike { get; private set; }

        public Battle(int stage, IEnumerable<Troop> lineup)
        {
            wreckFires=new(Burn,StageHex.Size,(center,id)=>
                (int)StageHex.Distance(StageHex.Center(center),StageHex.Center(id)));
            Stage = stage;
            this.stage = Stages.Get(stage);
            Limit = this.stage.boss ? 120 : 90;
            foreach (var t in lineup)
                if (!t.reserve) Units.Add(new FighterUnit(t.id, t.kind, t.level, StageHex.Center(t.x,t.y), t.hold, stage));
            SpawnDue();
            RefreshSight();
            PrepareAmbushes();
        }

        void SpawnDue()
        {
            while (Spawned < stage.total && Ticks >= stage.spawns[Spawned].second * Hz)
            {
                var spawn = stage.spawns[Spawned];
                var pos=spawn.pos;
                if(!Rules.Air(spawn.kind))
                {
                    BlockOccupied(null);
                    int x=Mathf.RoundToInt(pos.x),y=(int)pos.y;
                    int entry=-1;
                    for(int d=0;d<StageHex.Width;d++)
                    {
                        int right=StageHex.Index(x+d,y),left=StageHex.Index(x-d,y);
                        if(right>=0&&!occupied[right]&&(y<=0||stage.board[right]!=GroundType.Water)){entry=right;break;}
                        if(left>=0&&!occupied[left]&&(y<=0||stage.board[left]!=GroundType.Water)){entry=left;break;}
                    }
                    if(entry<0)break; // Retry on the next tick if the whole row is occupied.
                    pos=StageHex.Center(entry);
                }
                Wave=spawn.wave;
                Spawned++;
                Units.Add(new FighterUnit(-Spawned, spawn.kind, 1, pos, false, Stage));
            }
            if (!BossPending || Ticks < bossAt) return;
            Boss = new FighterUnit(-stage.total - 1, Kind.Boss, 1, StageHex.Center(7,0), true, Stage);
            Units.Add(Boss);
            warnAgain = Ticks + stage.barrage * Hz;
        }

        public void Tick()
        {
            if (Finished) return;
            Impacts.Clear();
            Landings.Clear();
            Ticks++;
            UpdateForest();
            // Resume on the exact tick the five-second ceasefire ends.
            PrepareAmbushes();
            AmbushVolley();
            // Plan from the same positions before moving. Shots fired at this instant
            // never travel for an extra frame on their launch tick.
            foreach (var unit in Units)
            {
                if (!unit.alive || unit.nextCell>=0) continue;
                if (unit.escapingFire) EscapeFire(unit);
                if (unit.nextCell>=0||unit.Waiting)continue;
                if (unit.kind == Kind.Fighter) PlanFlight(unit);
                else Aim(unit);
            }
            foreach (var unit in Units)
            {
                if (!unit.alive) continue;
                unit.moving = false;
                if (unit.kind == Kind.Fighter) Fly(unit);
                else if (unit.nextCell>=0||!unit.Waiting&&!unit.hold&&!unit.escapingFire&&unit.target==null) Advance(unit);
            }
            AdvanceShots();
            UpdateBarrage();
            wreckFires.Tick(Ticks);
            BurnForest();
            ResolveCrashes();
            ResolveHits();
            SpawnDue();
            RefreshSight();
            PrepareAmbushes();
            // An incoming shot must not reconstruct a launch point lost in the fog.
            foreach(var shot in Shots)
                if(!shot.source.InSight||!shot.target.InSight)shot.concealed=true;
            CheckResult();
        }

        void Aim(FighterUnit u)
        {
            u.status = "표적 대기";
            var target = u.target;
            // Fire ordinary projectiles at nearby contacts until the post is concealed again.
            if(u.AtReturnedAmbushPost)
                target=CloseObserver(u)?AmbushContact(u):null;
            else if (target == null || ((u.kind == Kind.Hybrid || u.kind == Kind.Escort) && !Rules.Air(target.kind)) || !target.alive || !u.Within(target.pos) || !FireLane(u,u.Location,target) || u == Boss)
                target = SelectTarget(u);
            if (target != u.target)
            {
                u.target = target;
                u.aimTick = u.AtReturnedAmbushPost||u.fireMode==FireMode.AmbushCombat&&u.lastShotTick==u.ambushTick?Ticks:Ticks+4;
            }
            if (target == null) return;
            if (target.pos != u.pos) u.dir = (target.pos - u.pos).normalized;
            TryFire(u, target);
        }

        void TryFire(FighterUnit u, FighterUnit target)
        {
            if (Ticks < u.aimTick) { u.status = "조준"; return; }
            if (Ticks < u.readyTick) { u.status = "재장전"; return; }
            u.status = "사격";
            u.lastShotTick = Ticks;
            u.readyTick = Ticks + Rules.Round(u.spec.interval * Hz);
            u.shots++;
            u.passedForest=false;
            Shots.Add(new Shot {
                id = ++shotId, source = u, target = target, pos = u.pos, origin = u.pos, dest = target.pos,
                fired = Ticks, arc = Rules.Indirect(u.kind), ambush=u.Ambushing
            });
        }

        static bool EnemyCanHit(Kind kind, Kind ally) => kind == Kind.Heli || kind == Kind.Boat ||
            (!Rules.Air(ally) && (kind != Kind.Infantry || !Rules.Sea(ally)));

        FighterUnit SelectTarget(FighterUnit u)
        {
            FighterUnit best = null;
            int bestRank = int.MaxValue, bestCluster = -1;
            float nearest = float.MaxValue;
            bool hasType = false, tooClose = false;
            foreach (var other in Units)
            {
                if (!other.alive || u.enemy == other.enemy) continue;
                int rank = u.enemy ? (EnemyCanHit(u.kind, other.kind) ? 0 : -1) : Rules.Priority(u.kind, other.kind);
                if (rank < 0) continue;
                hasType = true;
                if (u.min > 0 && StageHex.Distance(u.pos,other.pos) < u.min) tooClose = true;
                if (rank > bestRank || !u.Within(other.pos) || !FireLane(u,u.Location,other)) continue;
                int cluster = Rules.Indirect(u.kind) ? Cluster(other.pos, !u.enemy, u.kind == Kind.Rocket ? 1.6f : 1) : 0;
                float sq = (u.pos - other.pos).sqrMagnitude;
                if (rank == bestRank && (cluster < bestCluster ||
                    (cluster == bestCluster && (sq > nearest ||
                    (sq == nearest && Math.Abs(other.id) >= Math.Abs(best.id)))))) continue;
                best = other;
                nearest = sq;
                bestRank = rank;
                bestCluster = cluster;
            }
            if (best != null) return best;
            if (u.enemy) return null;
            if (hasType)
            {
                u.status = tooClose ? "최소 사거리 안" : "사거리 밖";
                u.idleTicks++;
                if (Boss != null) u.bossIdleTicks++;
            }
            return null;
        }

        int Cluster(Vector2 pos, bool enemy, float radius)
        {
            int n = 0;
            foreach (var unit in Units)
                if (unit.enemy == enemy && unit.alive && (!enemy || !Rules.Air(unit.kind)) &&
                    StageHex.Distance(pos,unit.pos) <= radius) n++;
            return n;
        }

        void AdvanceShots()
        {
            for (int i = Shots.Count - 1; i >= 0; --i)
            {
                Shot shot = Shots[i];
                int age = Ticks - shot.fired;
                if (age == 0) continue;
                if(shot.ambush){Shots.RemoveAt(i);continue;}
                if (shot.arc)
                {
                    shot.progress = age / 16f;
                    shot.pos = Vector2.Lerp(shot.origin, shot.dest, shot.progress);
                    if (age < 16) continue;
                }
                else if (shot.target.alive)
                {
                    shot.dest = shot.target.pos;
                    float step = (shot.source.kind == Kind.Frigate ? 8f : 12f) / Hz;
                    shot.pos = Vector2.MoveTowards(shot.pos, shot.dest, step);
                    shot.traveled += step;
                    float left = (shot.dest - shot.pos).magnitude;
                    shot.progress = shot.traveled / (shot.traveled + left);
                    if (left > .0001f) continue;
                }
                if(shot.arc||shot.target.alive)
                {
                    Landings.Add(shot);
                    if(Rules.IgnitesForest(shot.source.kind)&&(shot.arc||!Rules.Air(shot.target.kind)))
                        IgniteForest(shot);
                }
                ResolveShot(shot);
                Shots.RemoveAt(i);
            }
        }

        void ResolveShot(Shot shot)
        {
            int multiplier=shot.ambush?StrategyMatch.AmbushMultiplier:1;
            if(shot.arc)
            {
                float radius=shot.source.kind==Kind.Rocket?1.6f:1;
                foreach(var unit in Units)
                {
                    if(unit.enemy==shot.source.enemy||!unit.alive||Rules.Air(unit.kind)||
                        StageHex.Distance(unit.pos,shot.dest)>radius)continue;
                    int amount=unit==shot.target?shot.source.damage:Rules.Round(shot.source.damage*.5);
                    Hit(shot.source,unit,amount*multiplier,true);
                }
                return;
            }
            if(!shot.target.alive)return;
            int damage=shot.source.damage;
            if(shot.source.kind==Kind.Destroyer&&Rules.Armor(shot.target.kind))
                damage=Rules.Round(damage*1.6);
            if(Covered(shot))shot.target.coverTick=Ticks;
            else Hit(shot.source,shot.target,damage*multiplier,damage*multiplier>=22);
        }
        void UpdateBarrage()
        {
            if (Boss == null || !Boss.alive) return;
            bool overdrive = Stage >= 20 && Boss.hp <= Boss.maxHp / 2;
            if (overdrive && warningAt > 0) warnAgain = Math.Min(warnAgain, warningAt - 30 + stage.rapid * Hz);
            if (Ticks >= warnAgain)
            {
                FocusStrike=Stage==30 && barrages%2==1;
                int max = 0;
                foreach (var u in Units)
                {
                    if (u.enemy || !u.alive) continue;
                    int n = FocusStrike ? u.damageDealt+1 : Cluster(u.pos, false, 1.2f);
                    if (n <= max) continue;
                    max = n;
                    WarningPos = u.pos;
                }
                if (max > 0) { warningAt = Ticks + 30; barrages++; }
                warnAgain = Ticks + (overdrive ? stage.rapid : stage.barrage) * Hz;
            }
            if (Ticks != warningAt) return;
            foreach (var u in Units)
                if (!u.enemy && u.alive && StageHex.Distance(u.pos,WarningPos) <= 1.2f)
                    Hit(Boss, u, Stage == 30 ? (FocusStrike ? 265 : 205) : Stage == 20 ? 175 : 120, true);
        }

        internal int CrashCell(FighterUnit plane)
        {
            // Aircraft move freely between hexes. Project a jet one cell
            // along its last heading, keeping the landing on the playable board.
            var p=plane.kind==Kind.Fighter?plane.pos+plane.dir:plane.pos;
            int row=Mathf.Clamp(Mathf.RoundToInt(p.y),stage.board.firstRow,StageHex.LastRow);
            int col=Mathf.Clamp(Mathf.RoundToInt(p.x-StageHex.Offset(row)),1,StageHex.Width);
            return StageHex.Index(col,row);
        }

        readonly Queue<FighterUnit> detonations=new();

        readonly WreckFires<FighterUnit,int> wreckFires;

        void Burn(FighterUnit source,int cell,Rules.BlastProfile profile)
        {
            var center=StageHex.Center(cell);
            foreach(var target in Units)
            {
                if(target.pending>=target.hp||target.Location<0)continue;
                int amount=profile.FireDamage(target.kind,(int)StageHex.Distance(StageHex.Center(target.Location),center));
                if(amount>0)Hit(source,target,amount,false);
            }
        }

        void Blast(FighterUnit source,int cell)
        {
            if(cell<0)return;
            var center=StageHex.Center(cell);
            bool ignited=wreckFires.Ignite(source,cell,source.kind,stage.board[cell]==GroundType.Water,Ticks);
            var blast=Rules.BlastFor(source.kind);
            foreach(var target in Units)
            {
                if(target.pending>=target.hp||target.Location<0)continue;
                int distance=(int)StageHex.Distance(StageHex.Center(target.Location),center);
                int amount=blast.Damage(target.kind,distance);
                if(amount<=0)continue;
                Hit(source,target,amount,true,detonation:true);
                if(ignited&&target.nextCell<0&&target.pending<target.hp)
                {
                    if(!target.escapingFire)target.fireOrigin=target.originCell;
                    target.nextPlan=Ticks;
                }
            }
        }

        void ResolveCrashes()
        {
            for(int i=crashes.Count-1;i>=0;i--)
            {
                var crash=crashes[i];
                if(Ticks<crash.tick)continue;
                crashes.RemoveAt(i);
                Blast(crash.plane,crash.cell);
            }
        }

        void Hit(FighterUnit source, FighterUnit target, int damage, bool explosion,bool detonation=false)
        {
            // Track effective damage only. Do not remove victims until every shot at
            // this instant has landed, including returning fire and delayed shells.
            int amount = Math.Min(damage, target.hp - target.pending);
            if (amount <= 0) return;
            target.pending += amount;
            bool lethal = target.pending == target.hp;
            if(lethal&&Rules.ExplodesOnDestruction(target.kind))detonations.Enqueue(target);
            if(source.enemy!=target.enemy)
            {
                source.damageDealt += amount;
                if(lethal) source.kills++;
                if(source.enemy) incoming[(int)source.kind] += amount;
            }
            Impacts.Add(new Impact { pos = target.pos, source = source, target = target, damage = amount,
                explosion = explosion, kill = lethal, detonation=detonation });
        }

        void ResolveHits()
        {
            // Process secondary explosions in the same volley, including ambushes.
            while(detonations.Count!=0)
            {
                var wreck=detonations.Dequeue();
                Blast(wreck,wreck.Location);
            }
            foreach (var u in Units)
            {
                if (u.pending <= 0) continue;
                u.hp -= u.pending;
                u.pending = 0;
                u.lastHitTick = Ticks;
                if (u.alive) continue;
                if(Rules.Air(u.kind))crashes.Add((u,CrashCell(u),Ticks+Rules.CrashTicks(u.kind)));
                u.status = "격파";
                u.moving = false;
                u.target = null;
                if (u.enemy)
                {
                    if (u != Boss) Kills++;
                }
                else if (FirstLoss == null) FirstLoss = u;
            }
            for (int i = Shots.Count - 1; i >= 0; --i)
                if (!Shots[i].arc && !Shots[i].target.alive) Shots.RemoveAt(i);
        }

        void CheckResult()
        {
            if (Kills == stage.total)
            {
                if (!stage.boss || (Boss != null && !Boss.alive))
                {
                    // Settle damage from the last aircraft before recording strength.
                    if(crashes.Count!=0&&Ticks<Limit*Hz)return;
                    Finish(true, stage.boss ? stage.fortress + " 격파" : "적 전멸");
                    return;
                }
                if (bossAt == 0) bossAt = Ticks + 2 * Hz;
            }
            if (Ticks >= Limit * Hz) { Finish(false, "시간 초과"); return; }
            foreach (var unit in Units) if (!unit.enemy && unit.alive) return;
            foreach (var shot in Shots) if (!shot.source.enemy&&!shot.ambush) return;
            if(crashes.Count!=0)return;
            Finish(false, "아군 전멸");
        }

        void Finish(bool won, string reason)
        {
            Finished = true;
            Won = won;
            Reason = reason;
            FighterUnit idle = null;
            foreach (var u in Units)
            {
                if (u.enemy) continue;
                if (MVP == null || u.damageDealt > MVP.damageDealt) MVP = u;
                if (u.hold && (idle == null || u.idleTicks > idle.idleTicks)) idle = u;
                if (u.kind == Kind.Artillery && u.hold && u.Cell == "A4" && u.bossIdleTicks > 0)
                    Tip = $"A4 자주포가 요새 사거리 밖에서 {u.bossIdleTicks / 20f:0.#}초 대기했습니다. B4에서 닿습니다.";
            }
            int index = 0;
            for (int i = 1; i < incoming.Length; ++i) if (incoming[i] > incoming[index]) index = i;
            Kind threat = (Kind)index;
            if (incoming[index] > 0)
                Threat = $"{(threat==Kind.Boss ? stage.fortress : Rules.Name(threat, true))} · 피해 {incoming[index]}";
            if (won && Tip.Length == 0)
                Tip = stage.boss ? $"{stage.fortress} 격파 · 아군 잔여 전력 {Strength*.1f:0}%"
                                 : Stages.Get(Stage + 1).hint;
            if (Tip.Length > 0) return;
            if (!won && Stage == 2 && !Units.Exists(u => !u.enemy && u.kind == Kind.Tank))
                Tip = "적 전차는 보병보다 사거리가 깁니다. D1에 전차를 놓고 보병을 전진시키세요.";
            else if (!won && Stage >= 7 && !Units.Exists(u => !u.enemy && u.level > 1))
                Tip = "같은 병종과 레벨의 두 부대를 합성하세요. 전차나 호위함을 먼저 강화해 보세요.";
            else if (Boss != null && Boss.alive)
                Tip = $"요새 내구도 {Boss.hp} 남음 · 합성한 자주포를 B열에 두고 호위함을 분산하세요.";
            else if (idle != null && idle.idle >= 5)
                Tip = $"{idle.Cell} {Rules.Name(idle.kind)}의 사거리 밖 대기 {idle.idle:0.#}초 · 전진 명령을 시도하세요.";
            else if (threat == Kind.Boss) Tip = "요새의 광역 포격을 피하도록 부대 사이를 벌리세요.";
            else if (threat == Kind.Raider) Tip = "중앙 돌격차를 구축전차로 먼저 노리세요. 앞줄에 전차를 두면 접근을 늦출 수 있습니다.";
            else if (threat == Kind.Drone) Tip = "무인기가 지상군을 공격합니다. 복합포를 후방에 두고 전투기를 전진시키세요.";
            else if (threat == Kind.Mortar) Tip = "박격포는 착탄 지점 주변까지 공격합니다. 지상군을 분산하고 공격헬기를 보내세요.";
            else if (threat == Kind.Heavy) Tip = "합성한 전차로 중전차를 막고 다연장과 공격헬기로 지원하세요.";
            else if (threat == Kind.Boat) Tip = "호위함을 해안 전방에 배치해 고속정을 먼저 막으세요.";
            else if (threat == Kind.Heli) Tip = "전투기와 대공차량을 나누어 상공을 지키세요.";
            else if (FirstLoss != null) Tip = $"{FirstLoss.Cell} 부대가 먼저 쓰러졌습니다. 전차로 앞을 지켜 보세요.";
            else Tip = "전차를 전진시키고 자주포로 후방에서 지원하세요.";
        }
    }
}
