using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Coast
{
    [Serializable]
    public sealed class Troop
    {
        public int id, x, y, level = 1, invested;
        public Kind kind;
        public bool hold, reserve, gift;
        public int Refund => gift ? 0 : invested * 70 / 100;
        public string Cell => Rules.Cell(x, y);
        internal Troop Copy() => (Troop)MemberwiseClone();
        internal void Place(int col, int row)
        {
            reserve = col == 0;
            x = col;
            y = reserve ? 0 : row;
        }
    }

    public sealed class Campaign
    {
        [Serializable]
        sealed class Formation
        {
            public int gold;
            public List<Troop> units = new List<Troop>();

            public Formation Copy()
            {
                var copy = new Formation { gold = gold };
                foreach (var unit in units) copy.units.Add(unit.Copy());
                return copy;
            }
        }

        [Serializable]
        sealed class SaveData
        {
            public int version = 3, stage = 1, cleared, nextId = 1, buys, merges;
            // Tutorial preferences belong to the campaign, outside formation rollback.
            public int guideEdition, briefed, trained, firstOrders, strengthRecords;
            public bool hideTraining;
            public int[] records = new int[Stages.Last], support = new int[Stages.Last];
            // While replaying completed operations these snapshots stay immutable.
            public Formation parked, parkedEntry;
            public int parkedBuys, parkedMerges;
            public Formation current = new Formation(), entry, last;

            public SaveData Copy()
            {
                var copy = (SaveData)MemberwiseClone();
                copy.records = (int[])records.Clone();
                copy.support = (int[])support.Clone();
                copy.current = current.Copy();
                // Entry and last are replaced as a whole, never edited.
                return copy;
            }
        }

        readonly string path;
        SaveData data;
        Battle active;
        int LessonBit => 1 << (Stage-1);
        public bool GuideHidden => data.hideTraining;
        public bool Briefed => (data.briefed & LessonBit)!=0;
        public bool Trained => (data.trained & LessonBit)!=0;
        public int OrdersLearned => data.firstOrders;
        public bool Acknowledge(bool skip) => Commit(() =>
        {
            data.briefed |= LessonBit;
            if(skip)data.trained |= LessonBit;
        });
        public bool HideTraining(bool hide) => Commit(() => data.hideTraining=hide);

        public int Stage => data.stage;
        public int Cleared => data.cleared;
        public int Objective => Math.Min(Stages.Last, Cleared + 1);
        public bool CanVisit(int stage) => stage == Objective || stage >= 1 &&
            stage <= Cleared / 10 * 10;
        public int Gold => data.current.gold;
        public int BestKills => data.support[Stage - 1];
        public int BuyCount => data.buys;
        public int MergeCount => data.merges;
        public int LastId => data.nextId - 1;
        public int LastReward { get; private set; }
        public string RewardText { get; private set; } = "";
        public string Error { get; private set; } = "";
        public List<Troop> Units => data.current.units;
        public IReadOnlyList<Troop> LastFormation => data.last.units;
        public int[] Records => data.records;
        public bool HasStrengthRecord(int number)=>(data.strengthRecords & (1<<(number-1)))!=0;
        public int Limit => Stages.Get(Stage).limit;
        public int RestoreGold => data.entry.gold + (Cleared < Stage ? BestKills * 10 : 0);
        public int Deployed => DeployedCount(false);
        public int AirCount => DeployedCount(true);

        int DeployedCount(bool airOnly)
        {
            int n = 0;
            foreach (var t in Units)
                if (!t.reserve && (!airOnly || Rules.Air(t.kind))) n++;
            return n;
        }

        public Campaign(string savePath = null)
        {
            path = savePath;
            if (!string.IsNullOrEmpty(path))
            {
                if (TryLoad(path)) return;
                if (TryLoad(path + ".bak"))
                {
                    Error = "직전 자동 저장을 불러왔습니다.";
                    return;
                }
                if (File.Exists(path)) Error = "저장 데이터를 읽을 수 없어 새 작전으로 시작합니다.";
            }
            data = new SaveData { guideEdition=1 };
            data.current.gold = 100;
            Grant(Kind.Infantry, 3, 2);
            data.entry = data.current.Copy();
            data.last = new Formation();
        }

        bool TryLoad(string file)
        {
            if (!File.Exists(file)) return false;
            try
            {
                SaveData loaded = JsonUtility.FromJson<SaveData>(File.ReadAllText(file, Encoding.UTF8));
                if (loaded == null || loaded.version < 1 || loaded.version > 3) return false;
                int end = loaded.version * 10;
                bool replay = loaded.cleared < end && loaded.stage <= loaded.cleared / 10 * 10;
                if (loaded.stage < 1 || loaded.stage > end || loaded.cleared < 0 || loaded.cleared > end ||
                    (!replay && loaded.cleared != end && loaded.cleared + 1 != loaded.stage) ||
                    loaded.records.Length != end || loaded.support.Length != end || loaded.nextId < 2 ||
                    (replay && (!ValidFormation(loaded.parked, loaded, loaded.cleared+1) ||
                                !ValidFormation(loaded.parkedEntry, loaded, loaded.cleared+1))) ||
                    !ValidFormation(loaded.current, loaded) || !ValidFormation(loaded.entry, loaded) ||
                    loaded.last?.units == null) return false;
                for (int i = 0; i < end; i++)
                    if (loaded.support[i] < 0 || loaded.support[i] > Stages.Get(i + 1).total ||
                        loaded.records[i] < 0 || loaded.records[i] > 1000) return false;
                if(loaded.guideEdition==0)
                {
                    // Do not interrupt a player returning to an existing formation.
                    if(loaded.cleared>0||loaded.buys>0)
                        loaded.trained=(1<<loaded.stage)-1;
                    loaded.guideEdition=1;
                }
                data = loaded;
                if (end < Stages.Last)
                {
                    Array.Resize(ref data.records, Stages.Last);
                    Array.Resize(ref data.support, Stages.Last);
                    data.version = 3;
                    // The previous final stage paid no gold or gift, even in replay.
                    if (Cleared == end)
                    {
                        data.current.gold += Stages.Get(end).reward;
                        AdvanceCampaign(Stages.Get(end));
                    }
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        static bool ValidFormation(Formation formation, SaveData save, int stage = 0)
        {
            if (formation == null || formation.gold < 0 || formation.units == null || formation.units.Count == 0) return false;
            if (stage == 0) stage = save.stage;
            var ids = new HashSet<int>();
            var cells = new byte[StageHex.Size];
            int count = 0;
            foreach (var u in formation.units)
            {
                if (u == null || u.id <= 0 || u.id >= save.nextId || !ids.Add(u.id) ||
                    u.level < 1 || u.level > 4 || !Rules.Playable(u.kind) ||
                    u.invested < 0 || u.invested > Rules.Get(u.kind).cost * (1 << (u.level - 1))) return false;
                if (u.reserve) continue;
                if (!Fits(stage, u.kind, u.x, u.y) ||
                    !Rules.Air(u.kind)&&++cells[StageHex.Index(u.x,u.y)]>TileCapacity) return false;
                count++;
            }
            return count <= Stages.Get(stage).limit;
        }

        // A failed disk write rolls back the complete transaction, including both inputs
        // of a merge, awarded units and the "already paid" flag.
        bool Commit(Action change)
        {
            SaveData previous = data.Copy();
            try
            {
                change();
                if (!string.IsNullOrEmpty(path))
                {
                    string directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
                    using (var stream = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }
                    if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak");
                    else File.Move(path + ".tmp", path);
                }
                active = null;
                Error = "";
                return true;
            }
            catch (Exception e)
            {
                data = previous;
                return Fail("저장 실패 · 변경을 취소했습니다. " + e.Message);
            }
        }

        bool Fail(string reason) { Error = reason; return false; }
        public Troop Find(int id) => Units.Find(u => u.id == id);
        public const int TileCapacity=StrategyMatch.TileCapacity;

        // Selection includes both layers. Only surface troops use a tile slot.
        public int CountAt(int x,int y,int except=0,bool surfaceOnly=false)
        {
            int count=0;
            foreach(var t in Units)
                if(!t.reserve&&t.x==x&&t.y==y&&t.id!=except&&(!surfaceOnly||!Rules.Air(t.kind)))count++;
            return count;
        }

        public int SurfaceAt(int x,int y,int except=0)=>CountAt(x,y,except,true);

        // Formation order is saved with the army. Keep the same slots for drawing and picking.
        internal int Slot(Troop troop,bool sameLayer=false)
        {
            int index=0;
            foreach(var t in Units)
            {
                if(t==troop)break;
                if(!t.reserve&&t.x==troop.x&&t.y==troop.y&&(!sameLayer||Rules.Air(t.kind)==Rules.Air(troop.kind)))index++;
            }
            return index;
        }

        internal Troop MergeAt(int x,int y,Kind kind,int level,int except)
        {
            if(level>=4)return null;
            foreach(var t in Units)
                if(!t.reserve&&t.id!=except&&t.x==x&&t.y==y&&t.kind==kind&&t.level==level)return t;
            return null;
        }

        public Troop At(int x, int y, bool air = false)
        {
            foreach (var t in Units)
                if (!t.reserve && t.x == x && t.y == y && Rules.Air(t.kind) == air) return t;
            return null;
        }

        public bool Unlocked(Kind k) => Rules.Playable(k) && Cleared + 1 >= Rules.Get(k).unlock;
        static bool Fits(int stage, Kind k, int x, int y) =>
            x >= 1 && x <= StageHex.Deploy && y >= StageHex.SeaRow && y <= StageHex.LastRow && (y > 0 || stage >= 6) &&
            (Rules.Air(k) ? stage >= 5 : Rules.Sea(k) == (y <= 0) && !(stage%10==0 && x==7 && y==0));

        public bool CanPlace(Kind k, int x, int y, int ignoreId = 0)
        {
            Error = "";
            if (!Unlocked(k)) return Fail("아직 개방되지 않은 병종입니다.");
            if (x == 0 && y == 0) return true;
            bool air = Rules.Air(k);
            if(Stage%10==0&&x==7&&y==0&&!air)return Fail("G0에는 해상 요새가 출현합니다. 다른 수로 칸에 배치하세요.");
            if (!Fits(Stage, k, x, y)) return Fail(Rules.Sea(k) ? "함선은 수로에 배치하세요." :
                air ? "항공기는 05부터 지상 또는 열린 수로 위에 배치하세요." : "육군은 지상 칸에 배치하세요.");
            if(!air&&SurfaceAt(x,y,ignoreId)>=TileCapacity)return Fail("지상·수상 부대는 한 칸에 최대 3부대입니다.");
            Troop old = ignoreId > 0 ? Find(ignoreId) : null;
            if (old != null && !old.reserve && old.kind == k) return true;
            if (Deployed >= Limit) return Fail($"출격 한도 {Limit}부대 · 합성하거나 예비대로 옮기세요.");
            return true;
        }

        void Grant(Kind k, int x = 0, int y = 0, int cost = 0)
        {
            var troop = new Troop { id = data.nextId++, kind = k, hold = Rules.Get(k).hold, gift = cost == 0, invested = cost };
            troop.Place(x, y);
            Units.Add(troop);
        }

        public bool Buy(Kind k, int x = 0, int y = 0)
        {
            if (!CanPlace(k, x, y)) return false;
            int price = Rules.Get(k).cost;
            if (Gold < price) return Fail($"{price - Gold} G가 더 필요합니다.");
            return Commit(() =>
            {
                Grant(k, x, y, price);
                data.current.gold -= price;
                data.buys++;
            });
        }

        public bool Move(int id, int x = 0, int y = 0)
        {
            var unit = Find(id);
            if (unit == null) return Fail("부대를 선택하세요.");
            if (!CanPlace(unit.kind, x, y, id)) return false;
            return Commit(() => unit.Place(x, y));
        }

        // Moving a whole tile never creates troops or changes their orders. Validate every
        // layer before writing a single formation, including when joining an occupied tile.
        public bool CanMoveStack(int fromX,int fromY,int x,int y)
        {
            Error="";
            int count=CountAt(fromX,fromY);
            if(count<2)return Fail("함께 이동할 부대가 없습니다.");
            if(x==fromX&&y==fromY)return true;
            if(x==0)return Fail("아군 배치 구역의 목적지를 선택하세요.");
            if(SurfaceAt(x,y)+SurfaceAt(fromX,fromY)>TileCapacity)return Fail("지상·수상 부대는 한 칸에 최대 3부대입니다.");
            foreach(var t in Units)
                if(!t.reserve&&t.x==fromX&&t.y==fromY&&!CanPlace(t.kind,x,y,t.id))return false;
            return true;
        }

        public bool MoveStack(int fromX,int fromY,int x,int y)
        {
            if(!CanMoveStack(fromX,fromY,x,y))return false;
            if(fromX==x&&fromY==y)return true;
            return Commit(()=>
            {
                foreach(var t in Units)
                    if(!t.reserve&&t.x==fromX&&t.y==fromY)t.Place(x,y);
            });
        }

        // Selected troops vacate their old slots together. Plan once using the same rules
        // for the hover preview and the saved formation, without merging matching troops.
        internal readonly List<(Troop unit,int from,int dest)> rally=new();
        readonly int[] stationary=new int[StageHex.Size];
        readonly int[] arrivals=new int[StageHex.Size];

        internal bool PlanRally(HashSet<int> ids,int x,int y)
        {
            rally.Clear();
            if(ids.Count==0||x<1||x>StageHex.Deploy||y<Stages.Get(Stage).board.firstRow||y>StageHex.LastRow)
                return false;
            Array.Clear(stationary,0,stationary.Length);
            Array.Clear(arrivals,0,arrivals.Length);
            foreach(var t in Units)
                if(!t.reserve&&!Rules.Air(t.kind)&&!ids.Contains(t.id))stationary[StageHex.Index(t.x,t.y)]++;

            // Pack surface units first. Aircraft can rally directly above a full tile.
            var center=StageHex.Center(x,y);
            for(int pass=0;pass<2;pass++)
            foreach(var t in Units)
            {
                if(t.reserve||!ids.Contains(t.id)||Rules.Air(t.kind)!=(pass==1))continue;
                int from=StageHex.Index(t.x,t.y),best=-1;
                if(Rules.Air(t.kind))
                {
                    if(!Fits(Stage,t.kind,x,y)){rally.Clear();return false;}
                    rally.Add((t,from,StageHex.Index(x,y)));
                    continue;
                }
                (int ring,int fresh,int spread,int occupied,int travel) score=(int.MaxValue,0,0,0,0);
                for(int row=Stages.Get(Stage).board.firstRow;row<=StageHex.LastRow;row++)
                for(int col=1;col<=StageHex.Deploy;col++)
                {
                    if(!Fits(Stage,t.kind,col,row))continue;
                    int cell=StageHex.Index(col,row);
                    if(stationary[cell]+arrivals[cell]>=TileCapacity)continue;
                    var pos=StageHex.Center(cell);
                    int ring=(int)StageHex.Distance(center,pos);
                    if(ring>score.ring)continue;
                    // Finish one stack before starting another at the same distance.
                    // Prefer adjacent stacks, then free space and a shorter move.
                    int spread=0;
                    foreach(var placed in rally)
                        spread+=(int)StageHex.Distance(pos,StageHex.Center(placed.dest));
                    var candidate=(ring,arrivals[cell]==0?1:0,spread,stationary[cell],
                        (int)StageHex.Distance(pos,StageHex.Center(from)));
                    if(candidate.CompareTo(score)>=0)continue;
                    score=candidate;
                    best=cell;
                }
                if(best<0){rally.Clear();return false;}
                arrivals[best]++;
                rally.Add((t,from,best));
            }
            if(rally.Count==ids.Count)return true;
            rally.Clear();
            return false;
        }

        internal bool MoveRally(HashSet<int> ids,int x,int y)
        {
            if(!PlanRally(ids,x,y))return Fail("아군 배치 구역 안에서 목적지를 선택하세요.");
            return Commit(()=>
            {
                foreach(var move in rally)
                    move.unit.Place(move.dest%StageHex.Width+1,StageHex.Row(move.dest));
            });
        }

        public bool SetHold(int id, bool hold)
        {
            var unit = Find(id);
            if (unit == null) return Fail("부대를 선택하세요.");
            return Commit(() =>
            {
                unit.hold=hold;
                if(Stage==1&&!unit.reserve&&(Deployed>=2||unit.level>1))
                {
                    if(hold)data.firstOrders=1;
                    else if(data.firstOrders==1)data.firstOrders=2;
                }
            });
        }

        public bool CanMerge(int source, int target)
        {
            Error = "";
            var a = Find(source);
            var b = Find(target);
            if (a == null || b == null || a == b || a.kind != b.kind || a.level != b.level)
                return Fail("같은 병종과 같은 레벨의 두 부대를 선택하세요.");
            return a.level < 4 || Fail("최대 레벨입니다.");
        }

        // A purchase used for a merge never needs a fourth slot. Charge and upgrade together
        // so cancelling the preview or failing to save cannot leave an extra unit behind.
        public bool BuyAndMerge(Kind kind,int target)
        {
            var t=Find(target);
            if(!Unlocked(kind)||t==null||t.reserve||t.kind!=kind||t.level!=1)
                return Fail("같은 병종의 레벨 1 부대를 선택하세요.");
            int price=Rules.Get(kind).cost;
            if(Gold<price)return Fail($"{price-Gold} G가 더 필요합니다.");
            return Commit(()=>
            {
                data.current.gold-=price;
                data.buys++;
                t.level++;
                t.invested+=price;
                data.merges++;
            });
        }

        public bool Merge(int source, int target)
        {
            if (!CanMerge(source, target)) return false;
            var a = Find(source);
            var b = Find(target);
            if (b.reserve && !a.reserve) (a, b) = (b, a);
            return Commit(() =>
            {
                b.level++;
                b.gift |= a.gift;
                b.invested += a.invested;
                Units.Remove(a);
                data.merges++;
            });
        }

        public bool Sell(int id)
        {
            var troop = Find(id);
            if (troop == null) return Fail("회수할 부대를 선택하세요.");
            if (Cleared == 0) return Fail("첫 승리 후 회수할 수 있습니다.");
            if (troop.gift) return Fail("지급 부대가 포함되어 회수할 수 없습니다.");
            return Commit(() =>
            {
                data.current.gold += troop.Refund;
                Units.Remove(troop);
            });
        }

        public bool Restore() => Commit(() =>
        {
            data.current = data.entry.Copy();
            data.current.gold = RestoreGold;
            data.buys = data.merges = 0;
        });

        public bool CanLaunch()
        {
            Error = "";
            if (Deployed == 0) return Fail("출격할 부대를 배치하세요.");
            if (Cleared == 0 && Deployed < 2 && !Units.Exists(t=>!t.reserve&&t.level>1)) return Fail("두 번째 보병 분대를 배치하세요.");
            if (!ValidFormation(data.current, data)) return Fail("출격 부대 수와 배치 칸을 확인하세요.");
            StageDef stage = Stages.Get(Stage);
            foreach (Kind kind in ThreatKinds)
            {
                int count = stage.Count(kind);
                if (count == 0 || Units.Exists(t => !t.reserve && Rules.CanAttack(t.kind, kind))) continue;
                if (kind == Kind.Heli) return Fail($"헬기 {count}대에 대응할 방공 부대를 배치하세요.");
                if (kind == Kind.Drone) return Fail($"무인기 {count}기에 대응할 방공 부대를 배치하세요.");
                if (Rules.Sea(kind)) return Fail($"{Rules.Name(kind, true)}에 대응할 호위함이나 전차를 배치하세요.");
                return Fail($"적 {Rules.Name(kind, true)}에 대응할 지상 공격 부대가 필요합니다.");
            }
            return true;
        }

        static readonly Kind[] ThreatKinds = { Kind.Heli, Kind.Boat, Kind.Boss, Kind.Infantry, Kind.Tank, Kind.Heavy, Kind.Mortar, Kind.Raider, Kind.Drone };

        public Battle Launch()
        {
            if (!CanLaunch() || !Commit(() =>
            {
                data.last = data.current.Copy();
                data.trained |= LessonBit;
            })) return null;
            LastReward = 0;
            RewardText = "";
            active = new Battle(Stage, data.last.units);
            return active;
        }

        void Checkpoint()
        {
            data.entry = data.current.Copy();
            data.buys = data.merges = 0;
        }

        void AdvanceCampaign(StageDef stage)
        {
            if (stage.gift.HasValue) Grant(stage.gift.Value);
            data.stage = Math.Min(stage.number + 1, Stages.Last);
            Checkpoint();
        }

        public bool Settle(Battle b)
        {
            if (b == null || active != b || !b.Finished || b.Stage != Stage) return Fail("정산할 전투가 없습니다.");
            var stage = Stages.Get(Stage);
            int index = Stage - 1;
            bool first = Cleared < Stage;
            int reward = !first ? 0 : b.Won ? stage.reward : Math.Max(0, b.Kills - BestKills) * 10;
            if (!Commit(() =>
            {
                data.current.gold += reward;
                if (!b.Won)
                {
                    if (first) data.support[index] = Math.Max(BestKills, b.Kills);
                    return;
                }
                // Legacy records measured HQ durability. Keep them until the first hex victory.
                data.records[index] = HasStrengthRecord(Stage)?Math.Max(data.records[index],b.Strength):b.Strength;
                data.strengthRecords |= 1<<index;
                if (!first) return;
                data.cleared = Stage;
                AdvanceCampaign(stage);
            })) return false;
            LastReward = reward;
            RewardText = !first ? "완료한 전장 · 추가 보상 없음" :
                b.Won ? stage.rewardText : $"격파 지원금  +{reward} G";
            return true;
        }

        public bool Replay(int stage)
        {
            if (!CanVisit(stage)) return Fail("작전을 완료하면 해당 전장에 다시 도전할 수 있습니다.");
            if (stage == Stage) return true;
            return Commit(() =>
            {
                if (Cleared < Stages.Last)
                {
                    if (Stage == Objective)
                    {
                        data.parked = data.current.Copy();
                        data.parkedEntry = data.entry;
                        data.parkedBuys = data.buys;
                        data.parkedMerges = data.merges;
                    }
                    else if (stage == Objective)
                    {
                        data.stage = stage;
                        data.current = data.parked;
                        data.entry = data.parkedEntry;
                        data.buys = data.parkedBuys;
                        data.merges = data.parkedMerges;
                        data.parked = data.parkedEntry = null;
                        return;
                    }
                }
                data.stage = stage;
                int count = 0;
                foreach (var u in Units)
                {
                    if (u.reserve) continue;
                    if (!Fits(stage, u.kind, u.x, u.y) || count >= Limit) u.Place(0, 0);
                    else count++;
                }
                Checkpoint();
            });
        }
    }
}
