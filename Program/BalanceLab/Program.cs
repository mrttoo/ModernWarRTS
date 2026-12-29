using Coast;
using static Coast.Kind;
using static System.Console;
using System.Globalization;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
if(args.Length==1&&args[0]=="--weather")
{
    StrategyTests.WeatherCombat();
    WriteLine("PASS weather combat, sight, movement, accuracy, splash, transitions and legacy rules");
    return;
}
if(args.Length==1&&args[0]=="--survival")
{
    WriteLine(SurvivalTests.Run());
    WriteLine(SurvivalLanTests.Run());
    return;
}
if(args.Length>0&&args[0]=="--replay")
{
    if(args.Length!=2||!int.TryParse(args[1],out int operation)||operation<1||operation>TheaterOperation.All.Length)
        throw new ArgumentException($"Usage: --replay <1-{TheaterOperation.All.Length}>");
    OperationReplays.Run(operation-1);
    return;
}
if(args.Length==2&&args[0]=="--campaign-balance")
{
    OperationReplays.Measure(int.Parse(args[1]));
    return;
}
if(args.Length==1&&args[0]=="--strategy")
{
    WriteLine(StrategyTests.Run());
    OperationReplays.Run();
    return;
}
if(args.Length==0)
{
    WriteLine(CoastTests.Run());
    // The first infantry is at C2. The guide suggests C1 when D1 is occupied.
    for(int x=1;x<=StageHex.Deploy;x++)for(int y=1;y<=StageHex.LastRow;y++)if(x!=3||y!=2)
    for(int flags=0;flags<=4;flags++)
    {
        var c=new Campaign();
        if(!c.Buy(Infantry,x,y)||!c.SetHold(c.At(3,2).id,(flags&1)!=0)||
            !c.SetHold(c.LastId,(flags&2)!=0))throw new Exception(c.Error);
        if(flags==4&&!c.Merge(c.At(3,2).id,c.LastId))throw new Exception(c.Error);
        var b=c.Launch();
        Fight(b);
        if(!b.Won||!c.Settle(b))throw new Exception($"Stage 1 {x}/{y} orders {flags}");
        if(flags!=0)continue;
        if(!c.Buy(Tank,x==4&&y==1?3:4,1))throw new Exception(c.Error);
        b=c.Launch();
        Fight(b);
        if(!b.Won)throw new Exception($"Lost stage 2 {x}/{y} {b.Reason} {b.Kills} {b.Strength}");
    }
    WriteLine("PASS 252 opening orders, 63 opening merges and 63 tutorial paths through stage 2");
    return;
}
const string Types="ITGASFH---RK--DE"; // infantry, tank, gun, anti-air, ship, fighter, helicopter
if(args[0]=="--north"||args[0]=="--delta"){Operation(args[1],int.Parse(args[2]),args[0]=="--north"?10:20);return;}
if(args[0]=="--campaigns"){Campaigns(args[1]);return;}
int samples=args.Length>1?int.Parse(args[1]):32;
int[] budgets=args.Length>2?args[2].Split(',').Select(int.Parse).ToArray():null;
var styles=new Dictionary<string,string>{
    ["Combined"]="TTFAHSTTFHGS", ["Armor"]="TTTATTTASTTT", ["Infantry"]="IIIAIIIITATI",
    ["Guns"]="TGGAGGGTAGTG", ["Fleet"]="TTSSFSSASSGT", ["Air"]="TFHHFFTTGGSA",
    ["Defense"]="TTAGGATTTASS", ["Escort"]="TSTFSHAGSTHG"
};
var results=new List<string>();
var campaign=new Campaign();
for(int n=1;n<=10;n++)
{
    var s=Stages.Get(n);
    var runs=new List<(string group,string mode,string layout,int seed,List<Troop> line)>();
    if(campaign.Stage==n)
    {
        CoastTests.Refit(campaign);
        var b=campaign.Launch();
        var reference=campaign.Units.Where(u=>!u.reserve).ToList();
        runs.Add(("Reference","route","original",0,reference));
        Fight(b);
        WriteLine($"S{n:00} {b.Won} {b.Time:0.0}s strength={b.Strength} alive={Survivors(b)} kills={b.Kills} boss={b.Boss?.hp} G={campaign.Gold} {Line(reference)}");
        if(!campaign.Settle(b))throw new Exception(campaign.Error);
    }
    if(samples==0)continue;
    if(n==1)
    {
        // Every possible second squad cell, with all four order pairs.
        for(int x=1;x<=4;x++)for(int y=1;y<=4;y++)if(x!=3||y!=2)
            for(int flags=0;flags<4;flags++)
                runs.Add(("Opening","open",flags.ToString(),4*x+y,new(){
                    new(){id=1,kind=Infantry,x=3,y=2,hold=(flags&1)>0},
                    new(){id=2,kind=Infantry,x=x,y=y,hold=(flags&2)>0}}));
    }
    else foreach(var style in styles)
    {
        foreach(bool merge in new[]{false,true})
        {
            if(merge&&n<3)continue;
            var army=Army(n,style.Value,merge,budgets);
            if(merge&&!army.Any(t=>t.level>1))continue;
            foreach(string layout in new[]{"default","advance","hold","random","screen"})
            for(int i=0;i<samples;i++)
                runs.Add((style.Key,merge?"merged":"base",layout,i,Place(army,layout,n,i)));
        }
    }
    // The route is a separate end-to-end check and may coincide with a sampled lineup.
    var unique=runs.DistinctBy(r=>(r.mode=="route",Line(r.line))).ToArray();
    var rows=new string[unique.Length];
    Parallel.For(0,unique.Length,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{
        var r=unique[i];
        if(r.line.Count>s.limit||r.line.Count(t=>Rules.Air(t.kind))>2||
            r.line.Any(t=>Rules.Get(t.kind).unlock>n||Rules.Sea(t.kind)&&t.y!=0)||
            s.spawns.Any(e=>!r.line.Any(t=>Rules.CanAttack(t.kind,e.kind))))
            throw new Exception("Invalid sample "+Line(r.line));
        var b=new Battle(n,r.line);
        Fight(b);
        rows[i]=$"{n},{r.group},{r.mode},{r.layout},{r.seed},{r.line.Count},{(b.Won?1:0)},{b.Time:0.00},{b.Strength},{Survivors(b)},{b.Kills},{b.Boss?.hp??-1},{b.Reason},{Line(r.line)}";
    });
    results.AddRange(rows);
    WriteLine("  "+string.Join(" ",rows.Select(l=>l.Split(',')).GroupBy(r=>r[2]).Select(g=>$"{g.Key} {g.Sum(r=>int.Parse(r[6]))}/{g.Count()}")));
}
File.WriteAllLines(args[0],new[]{"stage,style,mode,layout,seed,count,win,seconds,strength,alive,kills,boss,reason,formation"}.Concat(results));

static int Survivors(Battle b)=>b.Units.Count(u=>u.id>0&&u.alive);
static void Fight(Battle b){while(!b.Finished)b.Tick();}
static string Line(List<Troop> line)=>string.Join(" ",line.Select(u=>$"{Types[(int)u.kind]}{u.level}{u.Cell}{(u.hold?'=':'+')}"));

// Independent budget snapshots, without resale, support, or replay income.
// Keep the two opening squads and every gift. Unused troops stay in reserve.
static List<Troop> Army(int stage,string style,bool merge,int[] budgets)
{
    int gold=0,limit=Stages.Get(stage).limit;
    var pool=new List<Troop>();
    void Add(Kind k)=>pool.Add(new Troop{id=pool.Count+1,kind=k});
    Add(Infantry);Add(Infantry);
    for(int j=1;j<stage;j++){
        var old=Stages.Get(j);
        gold+=budgets==null?old.reward:budgets[j-1];
        if(old.gift.HasValue)Add(old.gift.Value);
    }
    int no=0;
    while(gold>=100)
    {
        Kind k=(Kind)Types.IndexOf(style[no%style.Length]);
        no++;
        var spec=Rules.Get(k);
        if(no>80)break;
        if(spec.unlock>stage||gold<spec.cost)continue;
        int cap=merge?8:1;
        if(Rules.Air(k)&&pool.Count(u=>Rules.Air(u.kind))>=2*cap)continue;
        if(Rules.Sea(k)&&pool.Count(u=>u.kind==k)>=4*cap)continue;
        Add(k);gold-=spec.cost;
    }
    foreach(var t in pool.ToArray())
    {
        if(!merge||!pool.Contains(t))continue;
        while(t.level<4){
            var other=pool.Find(o=>o!=t&&o.kind==t.kind&&o.level==t.level);
            if(other==null)break;
            bool full=pool.Count>limit||Rules.Air(t.kind)&&pool.Count(o=>Rules.Air(o.kind))>2;
            if(!full&&pool.Count(o=>o.kind==t.kind)==2&&t.kind!=Tank&&t.kind!=Frigate)break;
            t.level++;pool.Remove(other);
        }
    }
    var active=new List<Troop>();
    foreach(var unit in pool.OrderByDescending(t=>t.level).ThenBy(t=>t.kind==Infantry?1:0))
    {
        if(Rules.Air(unit.kind)&&active.Count(t=>Rules.Air(t.kind))>=2)continue;
        if(Rules.Sea(unit.kind)&&active.Count(t=>Rules.Sea(t.kind))>=4)continue;
        active.Add(unit);
        if(active.Count==limit)break;
    }
    return active.OrderBy(t=>t.id).ToList();
}

static List<Troop> Place(List<Troop> army,string layout,int stage,int seed)
{
    var rng=new Random(20261223+stage*101+seed*1777);
    var slots=Enumerable.Range(1,4).SelectMany(x=>Enumerable.Range(0,5).Select(y=>(x,y))).ToList();
    var air=slots.Where(p=>p.y!=0||stage>=6).ToList();
    var line=new List<Troop>();
    foreach(var old in army)
    {
        var u=old.Copy();
        var cells=Rules.Air(u.kind)?air:slots;
        var options=cells.Where(p=>Rules.Air(u.kind)||Rules.Sea(u.kind)==(p.y==0));
        bool guard=layout=="screen";
        int preferred=u.kind switch{AA=>2,Artillery=>stage==10?3:1,Infantry=>3,_=>4};
        var cell=options.OrderBy(p=>rng.NextDouble()+(guard?Math.Abs(p.x-preferred)*.68:0)).First();
        cells.Remove(cell);u.Place(cell.x,cell.y);
        u.hold=layout switch{
            "advance"=>false,"hold"=>true,"random"=>rng.Next(2)==0,
            "screen"=>u.kind==AA||u.kind==Hybrid||u.kind==Rocket||u.kind==Artillery||u.kind==Tank&&stage>=4&&stage<10,
            _=>Rules.Get(u.kind).hold
        };
        line.Add(u);
    }
    return line;
}

static void Operation(string path,int count,int start)
{
    var log=new List<string>{"stage,layout,seed,win,strength,alive,kills,boss,time,reason,formation"};
    var c=new Campaign();
    List<Troop> baseline=null;
    for(int n=1;n<=start+10;n++)
    {
        CoastTests.Refit(c);
        var b=c.Launch();
        Fight(b);
        if(n==start)baseline=c.Units.Where(t=>!t.reserve).Select(t=>t.Copy()).ToList();
        if(n>start){
            var troops=c.Units.Where(t=>!t.reserve).ToList();
            WriteLine($"{n} {b.Won} {b.Time:0.0}s {b.Reason} strength={b.Strength} alive={Survivors(b)} kills={b.Kills} boss={b.Boss?.hp} gold={c.Gold}");
            foreach(string layout in new[]{"refit","old","default","advance","hold","random","screen"}){
                string[] rows=new string[layout=="refit"?1:count];
                int wins=0;
                Parallel.For(0,rows.Length,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{
                    var line=layout=="refit"?troops:Place(layout=="old"?baseline:troops,layout,n,i);
                    var test=new Battle(n,line);
                    Fight(test);
                    if(test.Won)Interlocked.Increment(ref wins);
                    rows[i]=$"{n},{layout},{i},{(test.Won?1:0)},{test.Strength},{Survivors(test)},{test.Kills},{test.Boss?.hp??-1},{test.Time:0.00},{test.Reason},{Line(line)}";
                });
                log.AddRange(rows);
                if(count>0)Write($" {layout} {wins}");
            }
            if(count>0)WriteLine();
        }
        if(!c.Settle(b))throw new Exception(c.Error);
        if(!b.Won)break;
    }
    if(start==20){
        // Branch only the final purchase. Each option uses the same earned gold.
        foreach(var branch in new[]{Rocket,Heli,Fighter,Escort,Hybrid})
        {
            var alt=new Campaign();
            void Check(bool ok){if(!ok)throw new Exception(alt.Error);}
            int Material(int level)
            {
                if(level==1){Check(alt.Buy(branch));return alt.LastId;}
                int id=Material(level-1);
                Check(alt.Merge(Material(level-1),id));
                return id;
            }
            for(int n=1;n<=28;n++){
                CoastTests.Refit(alt);
                var b=alt.Launch();
                Fight(b);
                Check(b.Won&&alt.Settle(b));
            }
            var unit=alt.Units.First(t=>t.kind==branch&&!t.reserve);
            Check(alt.Merge(Material(unit.level),unit.id));
            for(int n=29;n<=30;n++)
            {
                var troops=alt.Units.Where(t=>!t.reserve).ToList();
                int wins=0;
                for(int i=0;i<count;i++){
                    var line=Place(troops,"screen",n,i);
                    var test=new Battle(n,line);
                    Fight(test);
                    if(test.Won)wins++;
                    log.Add($"{n},alt-{branch},{i},{(test.Won?1:0)},{test.Strength},{Survivors(test)},{test.Kills},{test.Boss?.hp??-1},{test.Time:0.00},{test.Reason},{Line(line)}");
                }
                WriteLine($"{n} {branch} {wins}/{count}");
                var b=alt.Launch();
                Fight(b);
                if(!b.Won)break;
                Check(alt.Settle(b));
            }
        }
        File.WriteAllLines(path,log);
        return;
    }
    // Keep the campaign through 18, then branch purchases while retaining both
    // successive battle settlements. Only deployment changes during retries.
    foreach(var branch in new[]{Frigate,Heli,Fighter,Rocket})
    {
        var run=new Campaign();
        void Check(bool ok){if(!ok)throw new Exception(run.Error);}
        int Material(Kind k,int level){
            if(level==1){Check(run.Buy(k));return run.LastId;}
            int target=Material(k,level-1);
            Check(run.Merge(Material(k,level-1),target));
            return target;
        }
        for(int n=1;n<=18;n++){
            CoastTests.Refit(run);
            var fight=run.Launch();
            Fight(fight);
            Check(fight.Won&&run.Settle(fight));
        }
        for(int n=19;n<=20;n++)
        {
            var unit=run.Units.Where(t=>t.kind==branch).OrderBy(t=>t.level).First();
            if(branch==Frigate||n==20)Check(run.Merge(Material(branch,unit.level),unit.id));
            var lineup=run.Units.Where(t=>!t.reserve).Select(t=>t.Copy()).ToList();
            bool cleared=false;
            for(int i=0;i<Math.Max(count,1);i++)
            {
                string layout=new[]{"default","advance","screen","random"}[i%4];
                var line=Place(lineup,layout,n,i);
                foreach(var t in lineup)Check(run.Move(t.id));
                foreach(var t in line){Check(run.Move(t.id,t.x,t.y));Check(run.SetHold(t.id,t.hold));}
                var test=run.Launch();
                Fight(test);
                Check(run.Settle(test));
                log.Add($"{n},{branch}-{layout},{i},{(test.Won?1:0)},{test.Strength},{Survivors(test)},{test.Kills},{test.Boss?.hp??-1},{test.Time:0.00},{test.Reason},{Line(line)}");
                if(test.Won){cleared=true;break;}
            }
            if(!cleared)break;
        }
        WriteLine($"{branch} cleared={run.Cleared}");
    }
    File.WriteAllLines(path,log);
}

// Campaigns through stage 10. Retry income is credited but never budgeted.
static void Campaigns(string path)
{
    var log=new List<string>{"plan,stage,attempt,layout,gold,win,seconds,strength,reward,formation"};
    foreach(string plan in new[]{"TF/H/GS","GS/FH/T","SH/T/FG","FH/GS/T","GH/SF/T","TG/F/HS",
                              "TF/H/A","GS/S/FH","TG/G/S","AF/H/GS","FH/T/AG","GS/T/SA"})
    {
        var c=new Campaign();
        void Check(bool ok){if(!ok)throw new Exception(plan+" "+c.Stage+" "+c.Error);}
        for(int n=1;n<=10;n++)
        {
            if(n<=7)CoastTests.Refit(c);
            else
            {
                if(n==8)Check(c.Move(c.At(1,4).id,2,4));
                foreach(char ch in plan.Split('/')[n-8]){
                    var kind=(Kind)Types.IndexOf(ch);
                    var target=c.Units.Where(u=>u.kind==kind&&!u.reserve).OrderByDescending(u=>u.level).Last();
                    Check(c.Buy(kind));
                    int id=c.LastId;
                    if(target.level==2){Check(c.Buy(kind));Check(c.Merge(c.LastId,id));}
                    Check(c.Merge(id,target.id));
                }
            }
            var lineup=c.Units.Where(t=>!t.reserve).Select(t=>t.Copy()).ToList();
            for(int i=0;i<33;i++)
            {
                string layout=i==0?"original":new[]{"default","screen","advance","random"}[(i-1)%4];
                if(i>0){
                    foreach(var t in lineup)Check(c.Move(t.id));
                    foreach(var t in Place(lineup,layout,n,i)){
                        Check(c.Move(t.id,t.x,t.y));
                        Check(c.SetHold(t.id,t.hold));
                    }
                }
                var b=c.Launch();
                Check(b!=null);
                Fight(b);
                int balance=c.Gold;
                string formation=Line(c.Units.Where(t=>!t.reserve).ToList());
                Check(c.Settle(b));
                log.Add($"{plan},{n},{i+1},{layout},{balance},{(b.Won?1:0)},{b.Time:0.00},{b.Strength},{c.LastReward},{formation}");
                if(b.Won)break;
            }
            if(c.Cleared!=n)break;
        }
        WriteLine($"{plan} cleared={c.Cleared} gold={c.Gold}");
    }
    File.WriteAllLines(path,log);
}
