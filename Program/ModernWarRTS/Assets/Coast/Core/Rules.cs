using System;
using System.Collections.Generic;
#if !SURVIVAL_SERVER
using UnityEngine;
#endif

namespace Coast
{
    public enum Kind { Infantry, Tank, Artillery, AA, Frigate, Fighter, Heli, Boat, HQ, Boss, Rocket, Hybrid, Heavy, Mortar, Destroyer, Escort, Raider, Drone, Repair, Medic, Count }

    internal enum FireMove { None, Escape, Return }

    // One fire per wreck, independent of fragment count, frame rate and visibility.
    internal sealed class WreckFires<TSource,TCell>
    {
        internal readonly ForestFires<TSource> forest;
        internal readonly List<(TSource source,TCell cell,Kind kind,Rules.BlastProfile profile,int start,int end)> fires=new();
        readonly List<(TSource source,TCell center,int damage,int last,int end)>[] exposure;
        readonly Func<TCell,int,int> distance;
        readonly Func<int,TSource,TCell,bool> known;
        bool dirty;

        readonly Action<TSource,TCell,Rules.BlastProfile> burn;
        internal WreckFires(Action<TSource,TCell,Rules.BlastProfile> burn,int cells=0,
            Func<TCell,int,int> distance=null,Func<int,TSource,TCell,bool> known=null)
        {
            this.burn=burn;
            forest=new(cells);
            this.distance=distance;
            this.known=known;
            exposure=new List<(TSource,TCell,int,int,int)>[cells];
        }

        // Reuse the affected hexes between orders and previews. Cache the last
        // damaging pulse, since the final half-second is only a visual fade.
        internal bool PrepareRoutes()
        {
            if(fires.Count==0&&!dirty)return forest.cells.Count!=0;
            if(!dirty)return true;
            foreach(var hits in exposure)hits?.Clear();
            foreach(var f in fires)
            {
                int last=f.start+(int)f.profile.FireSeconds*Battle.Hz;
                for(int id=0;id<exposure.Length;id++)
                {
                    int damage=f.profile.FireDamage(Kind.Infantry,distance(f.cell,id));
                    if(damage>0)(exposure[id]??=new()).Add((f.source,f.cell,damage,last,f.end));
                }
            }
            dirty=false;
            return fires.Count!=0||forest.cells.Count!=0;
        }

        internal bool Affected(int id)=>forest.Start(id)>=0||exposure[id]?.Count>0;

        // Wait out the visual fade as well as the final damage pulse before returning.
        internal bool Burning(int id,int tick)
        {
            if(forest.Hot(id,tick))return true;
            if(!PrepareRoutes()||exposure[id]==null)return false;
            foreach(var hit in exposure[id])if(tick<hit.end)return true;
            return false;
        }

        // Extra cost in normal hops, never a hard obstacle. Orders through a
        // chokepoint and orders ending inside the fire must still be possible.
        internal int Detour(int id,int arrival,int team=0)
        {
            int damage=Danger(id,arrival,team);
            return damage==0?0:Math.Min(8,2+damage);
        }

        // A stationary unit caught by a new fire reacts even if the attacker
        // was hidden. Team zero uses the physical danger at the hex.
        internal int Danger(int id,int tick,int team=0)
        {
            int damage=forest.Hot(id,tick)?10:0;
            if(exposure[id]==null)return damage;
            foreach(var hit in exposure[id])
                if(tick<=hit.last&&(team==0||known==null||known(team,hit.source,hit.center)))damage+=hit.damage;
            return damage;
        }

        internal bool Ignite(TSource source,TCell cell,Kind kind,bool water,int tick)
        {
            var profile=Rules.BlastFor(kind);
            if(profile.Power==0||Rules.Air(kind)&&water)return false;
            fires.Add((source,cell,kind,profile,tick,tick+(int)(profile.FireSeconds*Battle.Hz)));
            dirty=true;
            return true;
        }

        internal void Tick(int tick)
        {
            for(int i=fires.Count-1;i>=0;i--)
            {
                var fire=fires[i];
                if(tick>=fire.end){fires.RemoveAt(i);dirty=true;continue;}
                if(tick>fire.start&&(tick-fire.start)%Battle.Hz==0)burn(fire.source,fire.cell,fire.profile);
            }
        }

        internal void Clear(){fires.Clear();forest.Clear();dirty=true;}
    }

    public sealed class Spec
    {
        public readonly int cost, hp, damage, unlock;
        public readonly float min, range, interval, speed;
        public readonly bool hold;

        internal Spec(int cost, int hp, int damage, float cycle, float range, float speed,
            int unlock = 0, bool hold = false, float min = 0)
        {
            this.cost = cost;
            this.hp = hp;
            this.damage = damage;
            interval = cycle;
            this.range = range;
            this.speed = speed;
            this.unlock = unlock;
            this.hold = hold;
            this.min = min;
        }

        public int HP(int level) => Rules.Round(hp * Math.Pow(1.8, level - 1));
        public int Damage(int level) => Rules.Round(damage * Math.Pow(2.05, level - 1));
    }

    public static class Rules
    {
        public const float MovementScale=.8f;
        static readonly string[] Names = {
            "보병 분대", "전차", "자주포", "대공차량", "호위함", "전투기", "공격헬기", "고속정", "지휘소", "해상 요새",
            "다연장", "복합포", "중전차", "박격포", "구축전차", "방공함", "돌격차", "무인기", "정비차량", "의무병"
        };

        static readonly Spec[] Specs = {
            new Spec(100, 170, 10, .5f, 2, .8f, 1),
            new Spec(180, 300, 40, 1.5f, 3, 1, 2),
            new Spec(220, 130, 60, 3, 7, .6f, 3, true, 2),
            new Spec(160, 160, 14, .4f, 5, .9f, 4, true),
            new Spec(300, 350, 48, 1.9f, 5, .9f, 6),
            new Spec(260, 165, 83, .9f, 4, 3.85f, 5),
            new Spec(240, 185, 31, 1, 4, 1.5f, 7),
            new Spec(0, 150, 22, 1.3f, 4, 1.3f),
            new Spec(0, 1000, 0, 0, 0, 0, 0, true),
            new Spec(0, 3300, 75, 2.5f, 30, 0, 0, true),
            new Spec(310, 125, 92, 3.6f, 7.5f, .66f, 11, true, 2.5f),
            new Spec(280, 230, 19, .65f, 4.5f, 1, 16, true),
            new Spec(0, 340, 42, 2, 3.3f, .66f),
            new Spec(0, 105, 44, 3, 5.8f, .65f),
            new Spec(350, 215, 82, 1.65f, 5.6f, .8f, 21, true),
            new Spec(380, 285, 29, .54f, 5.5f, .96f, 26),
            new Spec(0, 162, 21, .85f, 2.15f, 1.52f),
            new Spec(0, 91, 14, .79f, 2.3f, 1.67f),
            new Spec(200, 200, 0, 1, 2, 1),
            new Spec(120, 140, 0, 1, 2, .95f)
        };
        static readonly Spec EnemyInfantry = new Spec(0, 65, 7, .7f, 1.6f, .7f);
        static readonly Spec EnemyTank = new Spec(0, 195, 30, 1.8f, 3, .8f);
        static readonly Spec EnemyHeli = new Spec(0, 100, 12, .8f, 3, 1.6f);

        public static string Name(Kind k, bool enemy = false) => enemy && k == Kind.Infantry ? "보병" :
            enemy && k == Kind.Heli ? "헬기" : Names[(int)k];
        public static Spec Get(Kind k, bool enemy = false) => enemy && k == Kind.Infantry ? EnemyInfantry :
            enemy && k == Kind.Tank ? EnemyTank : enemy && k == Kind.Heli ? EnemyHeli : Specs[(int)k];
        static readonly Spec PolarFort = new Spec(0, 6100, 104, 2, 30, 0, 0, true);
        static readonly Spec StormFort = new Spec(0, 15100, 160, 1.7f, 30, 0, 0, true);
        public static Spec Fortress(int stage) => stage == 30 ? StormFort : stage == 20 ? PolarFort : Get(Kind.Boss);
        public static bool Armor(Kind k) => k is Kind.Tank or Kind.Heavy or Kind.Raider;
        public static bool Playable(Kind k) => k >= Kind.Infantry && k < Kind.Count && Get(k).unlock > 0;
        public static bool Support(Kind k) => k is Kind.Repair or Kind.Medic;
        public static bool Deployable(Kind k) => Support(k)||Playable(k);
        public static int ProductionSeconds(Kind k)=>k switch
        {
            Kind.Infantry=>3, Kind.Medic=>4, Kind.AA=>5,
            Kind.Tank or Kind.Repair=>6, Kind.Artillery=>7,
            Kind.Heli or Kind.Hybrid=>8, Kind.Fighter or Kind.Destroyer=>9,
            Kind.Frigate or Kind.Rocket=>10, Kind.Escort=>11,
            _=>throw new ArgumentOutOfRangeException(nameof(k))
        };
        public static int PopulationCost(Kind k)=>k switch
        {
            Kind.Infantry or Kind.Medic=>2,
            Kind.Repair or Kind.AA=>3,
            Kind.Tank or Kind.Artillery or Kind.Hybrid or Kind.Heli=>4,
            Kind.Fighter or Kind.Rocket or Kind.Destroyer=>5,
            Kind.Frigate or Kind.Escort=>6,
            _=>0
        };
        public static int Tier(Kind k)=>k switch
        {
            Kind.Infantry or Kind.Tank or Kind.AA or Kind.Medic=>1,
            Kind.Artillery or Kind.Heli or Kind.Repair=>2,
            Kind.Fighter or Kind.Frigate or Kind.Hybrid=>3,
            Kind.Destroyer or Kind.Rocket or Kind.Escort=>4,
            _=>throw new ArgumentOutOfRangeException(nameof(k))
        };
        public static bool Supports(Kind helper,Kind target) => helper switch
        {
            Kind.Medic=>target==Kind.Infantry,
            Kind.Repair=>target!=Kind.Infantry&&target!=Kind.Medic&&Deployable(target),
            _=>false
        };
        internal static bool ExplosiveWeapon(Kind k)=>Indirect(k)||k is Kind.Tank or Kind.Heavy or Kind.Destroyer
            or Kind.Frigate or Kind.Escort or Kind.Boat or Kind.Fighter or Kind.Boss;
        public static bool Indirect(Kind k) => k == Kind.Artillery || k == Kind.Rocket || k == Kind.Mortar;
        internal static bool IgnitesForest(Kind k)=>k is Kind.Artillery or Kind.Rocket or Kind.Frigate or Kind.Fighter;
        public static bool Air(Kind k) => k == Kind.Fighter || k == Kind.Heli || k == Kind.Drone;

        // Surface impact only. Both armies use the same values, including friendly fire.
        internal static int CrashTicks(Kind kind)=>kind==Kind.Fighter?50:kind==Kind.Drone?48:44;
        internal readonly struct BlastProfile
        {
            public readonly int Power,Radius;
            public readonly float FireSeconds;
            readonly int second,third;
            public BlastProfile(int power,float fireSeconds,int second=0,int third=0)
            {
                Power=power;
                FireSeconds=fireSeconds;
                this.second=second;
                this.third=third;
                Radius=third>0?3:second>0?2:1;
            }
            // Fire follows the same size and falloff as the blast. Round each
            // ring independently to the nearest fifth of its initial damage.
            public int FireDamage(Kind target,int distance)=>(Damage(target,distance)+2)/5;

            public int Damage(Kind target,int distance)
            {
                if(distance>Radius||Air(target)||target is Kind.HQ or Kind.Boss)return 0;
                return distance switch {0=>Power,1=>Power/2,2=>second,3=>third,_=>0};
            }
        }

        // Use the unit's base size, independent of faction, level and formation scale.
        // Larger wrecks burn longer. Flames fade for half a second after the last pulse.
        internal static BlastProfile BlastFor(Kind kind)=>kind switch
        {
            Kind.Drone=>new(10,3.5f),
            Kind.Mortar=>new(12,4.5f),
            Kind.Raider=>new(14,5.5f),
            Kind.AA or Kind.Repair=>new(16,6.5f),
            Kind.Boat=>new(20,7.5f),
            Kind.Tank=>new(24,8.5f,3),
            Kind.Artillery or Kind.Heli=>new(26,9.5f,4),
            Kind.Hybrid=>new(28,10.5f,5),
            Kind.Rocket or Kind.Destroyer=>new(30,11.5f,6),
            Kind.Heavy or Kind.Fighter=>new(34,12.5f,7),
            Kind.Frigate=>new(40,13.5f,8,3),
            Kind.Escort=>new(44,14.5f,10,4),
            _=>default
        };
        internal static bool ExplodesOnDestruction(Kind kind)=>!Air(kind)&&BlastFor(kind).Power!=0;

        public static bool Sea(Kind k) => k == Kind.Frigate || k == Kind.Escort || k == Kind.Boat || k == Kind.Boss;
        public static string Cell(int x, int y) => x == 0 ? "예비대" : ((char)('A' + x - 1)).ToString() + (y<0?"해":y.ToString());
        internal static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
        public static bool CanAttack(Kind attacker, Kind target) => Priority(attacker, target) >= 0;

        // Negative priorities exclude a target from selection, movement and the launch check.
        internal static int Priority(Kind attacker, Kind target)
        {
            bool sea = Sea(target), air = Air(target);
            switch (attacker)
            {
                case Kind.Destroyer: return air ? -1 : Armor(target) ? 0 : sea ? 2 : 1;
                case Kind.Escort: return air ? 0 : sea ? 1 : -1;
                case Kind.Hybrid: return air ? 0 : sea ? -1 : 1;
                case Kind.Rocket: return air ? -1 : target == Kind.Mortar ? 0 : sea ? 2 : 1;
                case Kind.Fighter:
                case Kind.AA: return air ? 0 : -1;
                case Kind.Infantry: return sea || air ? -1 : target == Kind.Infantry ? 0 : 1;
                case Kind.Tank: return air ? -1 : sea ? 2 : Armor(target) ? 0 : 1;
                case Kind.Heli: return air ? -1 : sea ? 1 : Armor(target) ? 0 : 2;
                case Kind.Artillery: return air ? -1 : sea ? 1 : 0;
                case Kind.Frigate: return air ? -1 : sea ? 0 : 1;
                default: return -1;
            }
        }
    }

#if !SURVIVAL_SERVER
    public sealed class Spawn
    {
        public Kind kind;
        public int wave, second;
        public Vector2 pos;
        public string Direction => Rules.Air(kind) && pos.x <= 2 ? (pos.y < 0 ? "후방 위" : "후방 아래") :
            pos.y < 0 ? "상단" : pos.y > StageHex.LastRow ? "하단" :
            kind == Kind.Boat ? "수로" : Rules.Air(kind) ? "정면 상공" : $"{pos.y:0}행";
    }

    public sealed class StageDef
    {
        public readonly string name, hint, rewardText;
        public readonly int number, reward, limit, enemyHealthPercent, enemyDamagePercent;
        public readonly bool sea, air, boss;
        public readonly Kind? gift;
        public int operation => (number-1)/10+1;
        public string operationName => operation==3?"녹색 해협":operation==2?"극야 전선":"청람 해안";
        public bool snow => number >= 16 && number <= 20;
        public bool desert => number >= 11 && number <= 15;
        public bool city => number >= 21 && number <= 25;
        public bool jungle => number >= 26;
        public string terrain => (city?"도심  ·  외곽 험지":jungle?"정글  ·  중앙 늪지":snow?"설원  ·  북쪽 눈밭":desert?"사막  ·  남쪽 모래밭":"")+
            (number>=11?" 지상 이동 -30%":"");
        public string fortress => number==30?"폭풍 요새":number == 20 ? "빙벽 요새" : "해상 요새";
        public int barrage => number==30?5:number==20?6:8;
        public int rapid => number==30?3:number==20?4:8;
        internal readonly StageTerrain board;
        public bool Slow(float x, float y)
        {
            if(x<=StageHex.Deploy||x>StageHex.Width-3)return false;
            bool outer=y<=2||y>=7;
            return snow&&y<=4 || desert&&y>=5 || city&&outer || jungle&&!outer;
        }
        public readonly List<Spawn> spawns = new List<Spawn>();
        public int total => spawns.Count;
        public int Count(Kind k)
        {
            if (k == Kind.Boss) return boss ? 1 : 0;
            int n = 0;
            foreach (var spawn in spawns) if (spawn.kind == k) n++;
            return n;
        }

        internal StageDef(int n, string name, string hint, int reward, int healthPercent, int damagePercent, string unlock, Kind? gift, params string[] waves)
        {
            number = n;
            this.name = name;
            this.hint = hint;
            this.reward = reward;
            enemyHealthPercent = healthPercent;
            enemyDamagePercent = damagePercent;
            this.gift = gift;
            rewardText = (reward > 0 ? $"{reward} G" + (unlock.Length > 0 ? "  ·  " : "") : "") + unlock;
            limit = n <= 3 ? 6 : n <= 6 ? 8 : n<=20?10:n<=25?11:12;
            sea = n >= 6;
            air = n >= 5;
            boss = n % 10 == 0;
            board=new StageTerrain(this);
            for (int i = 0; i < waves.Length; i++) AddWave(i + 1, waves[i]);
        }

        // Digits encode infantry lanes. A-D encode armour lanes. Entries are shared by
        // the forecast and simulation, including the left-flank air raid on Coral Bay.
        void AddWave(int wave, string roster)
        {
            const int front=StageHex.Width-2;
            int boats = 0;
            foreach (char code in roster)
            {
                var unit = new Spawn { wave = wave, second = (wave - 1) * Stages.WaveInterval };
                switch (code)
                {
                    case 'E': case 'G':
                        unit.kind = Kind.Raider;
                        unit.pos = new Vector2(front-3, code=='E'?3:6);
                        break;
                    case 'Q': case 'V':
                        unit.kind = Kind.Drone;
                        unit.pos = new Vector2(9,code=='Q'?-.65f:8.85f);
                        break;
                    case 'M': case 'N': case 'X': case 'Y':
                        bool heavy = code == 'M' || code == 'N';
                        unit.kind = heavy ? Kind.Heavy : Kind.Mortar;
                        unit.pos = new Vector2(heavy ? front-1 : StageHex.Width, code == 'M' || code == 'X' ? 3 : 6);
                        break;
                    case 'S':
                        unit.kind = Kind.Boat;
                        unit.pos = new Vector2(roster.IndexOf("SS", StringComparison.Ordinal) < 0 ? front : front-1 + 2 * boats++, 0);
                        break;
                    case 'U': case 'L': case 'R': case 'P': case 'H': case 'J': case 'F':
                        unit.kind = Kind.Heli;
                        unit.pos = code == 'U' ? new Vector2(StageHex.MidX+1, -.5f) :
                            code == 'L' ? new Vector2(StageHex.MidX+1, 8.8f) :
                            code == 'R' ? new Vector2(2, -.5f) :
                            code == 'P' ? new Vector2(2, 8.8f) :
                            code == 'F' ? new Vector2(9, 8.8f) :
                            new Vector2(front, code == 'H' ? 3 : 6);
                        break;
                    default:
                        bool tank = code >= 'A' && code <= 'D';
                        if (!tank && (code < '1' || code > '4')) throw new ArgumentException(roster);
                        unit.kind = tank ? Kind.Tank : Kind.Infantry;
                        float lane = tank ? code - 'A' + 1 : code - '0';
                        unit.pos = new Vector2(front, lane<=2?lane*2-1:lane*2);
                        if (spawns.Exists(s => s.wave == wave && s.pos == unit.pos)) unit.pos.x += .7f;
                        break;
                }
                spawns.Add(unit);
            }
        }
    }

    public static class Stages
    {
        public const int Last = 30;
        public const int WaveInterval = 6;
        // Per stage: gold, normal enemy HP %, normal enemy damage %, unlocks, waves.
        static readonly StageDef[] All = {
            new StageDef(1, "숲길 초소", "빈칸에 두 번째 보병을 배치하세요.", 230, 90, 85, "전차 개방", null, "23", "23"),
            new StageDef(2, "갈림길", "전차를 위쪽 길에 배치하고 보병은 전진시키세요.", 230, 95, 85, "자주포 지급", Kind.Artillery, "13", "23A"),
            new StageDef(3, "돌다리", "같은 레벨의 전차를 합쳐 다리에 화력을 모아 보세요.", 200, 115, 105, "대공차량 지급", Kind.AA, "123", "234AB"),
            new StageDef(4, "능선 공습", "대공차량을 D3에 놓고 전차도 고수시켜 보세요.", 260, 122, 108, "전투기 개방", null, "23HJ", "14HJ"),
            new StageDef(5, "강어귀", "위아래로 진입하는 헬기를 요격하세요.", 300, 164, 132, "호위함 지급", Kind.Frigate, "13BUL", "24CUL"),
            new StageDef(6, "첫 포구", "호위함으로 수로를 맡기고 해안을 지원하세요.", 350, 169, 91, "공격헬기 개방", null, "13BSS", "24CSS"),
            new StageDef(7, "해안 도로", "전차나 호위함을 합성하고 수로 쪽에 대공차량을 두세요.", 410, 185, 99, "", null, "1234BC", "SSUH", "ADSS"),
            new StageDef(8, "산호만", "마지막 공습에 대비해 후방에 방공망을 남기세요.", 440, 190, 143, "", null, "1234BSH", "ACSSUL", "DSR"),
            new StageDef(9, "쌍둥이 부두", $"{WaveInterval}초에 헬기 4대가 몰려옵니다. 후방 고수와 전투기를 조합하세요.", 510, 205, 157, "", null, "14BCUL", "SSULRF", "23ADSS"),
            new StageDef(10, "철벽항", "후방 공습에 대비하고 합성한 자주포는 B열에서 요새를 노리세요.", 440, 202, 150, "다연장 지급 · 제2작전 개방", Kind.Rocket, "14BCSSH", "23ADSSL", "BCSSRP"),
            new StageDef(11, "모래 관문", "5~8행의 모래밭은 느립니다. 다연장으로 중전차 뒤의 보병을 노리세요.", 320, 202, 154, "", null, "134MSH", "23ADSS", "14NUJL"),
            new StageDef(12, "황금 유전", "적 박격포는 뭉친 지상군을 포격합니다. 공격헬기로 접근하세요.", 340, 219, 164, "", null, "24BSSH", "13MXL", "ABSSYR"),
            new StageDef(13, "바람 협곡", "후방 아래에서 헬기가 옵니다. 전차는 빠른 윗길로 보내세요.", 360, 233, 173, "", null, "14MNU", "23SSXY", "BCSSHLP"),
            new StageDef(14, "적사 운하", "고속정이 연달아 옵니다. 호위함을 합성하고 해안을 지원하세요.", 380, 250, 184, "", null, "ADSSUL", "14MNSS", "SSXYRPH"),
            new StageDef(15, "태양 성채", "앞뒤에서 공습이 옵니다. 방공 부대를 나누고 박격포부터 제압하세요.", 420, 266, 198, "복합포 지급", Kind.Hybrid, "14MNSHU", "BCSSXY", "MNSSULRP"),
            new StageDef(16, "눈꽃 기지", "1~4행의 눈밭은 느립니다. 복합포를 전차 뒤에 놓아 공습을 막으세요.", 360, 255, 188, "", null, "23MSSH", "BCXYUL", "14NSSRP"),
            new StageDef(17, "빙하 수로", "눈밭을 통과하는 중전차를 노리고 호위함으로 수로를 막으세요.", 380, 275, 202, "", null, "14MNSSU", "BCSSXY", "MNSHJRP"),
            new StageDef(18, "백야 능선", "박격포가 세 차례 포격합니다. 전차와 지원 부대 사이를 벌리세요.", 400, 288, 214, "", null, "ADSSXYH", "MNXYUL", "BCSSXYRP"),
            new StageDef(19, "푸른 빙벽", "두 번째 공습은 후방을 노립니다. 마지막 중전차에 대비해 화력을 남기세요.", 450, 347, 244, "", null, "MNSSULHJ", "14XYSSRP", "MNSSXYUL"),
            new StageDef(20, "극야항", "요새 내구도가 절반이 되면 포격이 빨라집니다. 사거리를 확보하고 분산하세요.", 520, 251, 174, "구축전차 지급 · 제3작전 개방", Kind.Destroyer, "MNSSXYHU", "ADSSXYLP", "MNSSUJRP"),
            new StageDef(21, "회색 부두", "돌격차가 중앙으로 파고듭니다. 구축전차를 후방에 고수시키고 전차로 앞을 막으세요.", 430, 305, 217, "", null, "14EBSHU", "23GNXSS", "ADEYSLR"),
            new StageDef(22, "고가 도로", "돌격차 두 대가 동시에 접근합니다. 중앙 두 행에 전차와 구축전차를 나누세요.", 440, 338, 242, "", null, "14EGMSH", "ANXSSLJ", "23EGSSRP"),
            new StageDef(23, "유리 광장", "무인기는 상공을 가로질러 후방으로 옵니다. 복합포를 후방에 남기세요.", 470, 359, 254, "", null, "BENSSQU", "14GMXSL", "EGYSSHJR"),
            new StageDef(24, "환승 지구", "박격포의 사각을 파고드세요. 전진하는 부대 뒤에 장거리 화력을 두세요.", 480, 392, 277, "", null, "EGXYSSHU", "14MNSSVJ", "EGXYSSRP"),
            new StageDef(25, "중앙 항만", "후방 무인기와 고속정에 대비해 수로와 후방 양쪽에 방공망을 두세요.", 540, 426, 301, "방공함 지급", Kind.Escort, "EGMNSSQU", "ADXYSSVL", "EGMNSSRPQ"),
            new StageDef(26, "맹그로브", "중앙 늪지의 지상군이 느려집니다. 방공함을 수로에 배치하고 외곽으로 전진하세요.", 470, 399, 274, "", null, "ADEGSSQV", "14MNXYSH", "EGSSULRP"),
            new StageDef(27, "우림 수로", "무인기를 먼저 요격하세요. 방공함이 공중을 맡을 때 호위함으로 수로를 지키세요.", 490, 452, 316, "", null, "MNSSQVUJ", "EGXYSSRL", "ADMNSSQVP"),
            new StageDef(28, "안개 계곡", "고속 돌격차 뒤에 박격포가 따릅니다. 다연장과 구축전차를 분산해 배치하세요.", 510, 481, 332, "", null, "14EGXYSSQ", "ADMNSSVJ", "EGXYSSRPQ"),
            new StageDef(29, "폭우 관문", "세 차례의 공습이 이어집니다. 전투기와 방공함을 합성하고 후방에도 방공 부대를 두세요.", 570, 537, 362, "", null, "EGMNSSQVU", "ADXYSSQVL", "EGMNSSQVRP"),
            new StageDef(30, "폭풍 군도", "폭풍 요새는 밀집 부대와 누적 피해 1위 부대를 번갈아 포격합니다. 주력을 흩어 놓으세요.", 0, 419, 286, "녹색 해협 완료 · 전장 다시 플레이", null, "EGMNSSQU", "ADXYSSVL", "EGMNSSQVRP")
        };
        public static StageDef Get(int n) => All[n - 1];
    }
#endif
}
