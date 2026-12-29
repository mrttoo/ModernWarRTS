using Coast;
using System.Security.Cryptography;

// dotnet run --project Program/SurvivalServer.Tests -- <path to SurvivalServer.dll>
if (args.Length != 1 || !File.Exists(args[0]) || Path.GetFileName(args[0]) != "SurvivalServer.dll")
    throw new ArgumentException("Pass the local path to a built SurvivalServer.dll.");
string dll = Path.GetFullPath(args[0]);
var data = Directory.CreateTempSubdirectory("survival-integration-");
var tokens = Enumerable.Range(0, 6).Select(_ => RandomNumberGenerator.GetBytes(32)).ToArray();
try
{
    string codeA, codeB;
    using (var server = new TestServer(dll, data.FullName))
    {
        var first = server.Join(tokens[0]);
        server.Wait(() => first.Queued, "first queue");
        var duplicate = server.Join(tokens[0]);
        server.Wait(() => duplicate.Closed, "duplicate rejection");
        Check(!first.Closed && first.Games == 0 && first.Elo == 1200 &&
            duplicate.Error?.Contains("이미 접속") == true, "duplicate token");
        first.Dispose();
        server.WaitForEmpty();
        Console.WriteLine("PASS duplicate rejection and queue cancellation");

        var four = tokens.Take(4).Select(token => server.Join(token)).ToArray();
        server.Wait(() => four.All(c => c.Match != null), "four-player match");
        Check(four.All(c=>c.Match.WeatherEnabled&&c.Match.Conditions.Weather==WeatherMode.Rain),"dedicated weather");
        Check(four.All(c=>c.Match.StrikesEnabled&&c.SupportsAutoEvacuation),"dedicated evacuation negotiation");
        var commander=four.Single(c=>c.Team==2);
        commander.SetAutoEvacuation(true);
        commander.SetAutoEvacuation(false);
        int tick=commander.Match.Ticks;
        server.Wait(()=>commander.Match.Ticks>=tick+4,"dedicated evacuation orders accepted");
        Check(four.Select(c => c.Team).Distinct().Count() == 4 && four.All(c =>
            c.Match.PlayerCount == 4 && c.Match.Units.Count == 0 && c.Match.Owned(c.Team)==1 &&
            c.Match.Owned(0)==12 && c.Match.Bases[(c.Team-1)*2].team==c.Team&&
            c.Match.Bases[(c.Team-1)*2].gold==100+c.Match.Ticks/Battle.Hz*5),
            "one port, no starting troops on all four seats");
        Commands(server, four.Single(c => c.Team == 1), four.Single(c => c.Team == 2));
        QuitInOrder(server, four);
        Console.WriteLine("PASS four-player pairing, one port per seat, 100 G, zero starting units, private fog, P1/P2 recruitment, repair and medic escorts, base tiers and income");

        var a = Social(server, tokens[4]);
        var b = Social(server, tokens[5]);
        codeA = a.MyCode;
        codeB = b.MyCode;
        Check(codeA != codeB && codeA.Length == 8 && codeB.Length == 8, "friend codes");
        Befriend(server, a, b);
        a.FriendCommand(4, b.MyCode);
        server.Wait(() => a.Blocked.Contains(codeB) && !a.Friends.Any() && !b.Friends.Any(), "block");
    }

    using (var server = new TestServer(dll, data.FullName))
    {
        VerifyRatings(server, tokens, new[] { 1184, 1195, 1205, 1216 });
        Console.WriteLine("PASS four-player ELO and persistence after restart");
        var a = server.Join(tokens[4]);
        var b = server.Join(tokens[5]);
        server.Wait(() => a.WaitSeconds >= 13 && b.WaitSeconds >= 13, "blocked queue beyond fallback", 23);
        Check(a.Candidates == 1 && b.Candidates == 1 && a.Match == null && b.Match == null, "blocked pairing");
        a.Dispose();
        b.Dispose();
        server.WaitForEmpty();
        Console.WriteLine("PASS blocks survive restart and exclude both players from pairing");

        a = Social(server, tokens[4]);
        b = Social(server, tokens[5]);
        Check(a.MyCode == codeA && b.MyCode == codeB && a.Blocked.Contains(codeB), "persistent social identities");
        a.FriendCommand(5, codeB);
        server.Wait(() => !a.Blocked.Any(), "unblock");
        Befriend(server, a, b);
        a.FriendCommand(6, codeB);
        server.Wait(() => b.Invites.Contains(codeA), "invitation");
        b.FriendCommand(7, codeA);
        server.Wait(() => a.Party.Length == 2 && b.Party.SequenceEqual(a.Party), "party membership");
        a.FriendCommand(10);
        server.Wait(() => a.Match != null && b.Match != null, "private game");
        Check(a.Team == 1 && b.Team == 2 && a.Friendly && b.Friendly, "private seats");
        QuitInOrder(server, a, b);

        a = server.Join(tokens[4]);
        b = server.Join(tokens[5]);
        server.Wait(() => a.Queued && b.Queued && a.Candidates == 2 && b.Candidates == 2, "public requeue");
        Check(a.Games == 0 && b.Games == 0 && a.Elo == 1200 && b.Elo == 1200, "unranked friend game");
        Console.WriteLine("PASS requests, acceptance, unblocking, private invites and unchanged ELO");
        server.Wait(() => a.Match != null && b.Match != null, "duel fallback", 22);
        Check(a.Match.PlayerCount == 2 && b.Match.PlayerCount == 2 && a.Team != b.Team, "duel seats");
        QuitInOrder(server, a, b);
    }
    using (var server = new TestServer(dll, data.FullName))
    {
        VerifyRatings(server, tokens[4..], new[] { 1184, 1216 });
        var a = Social(server, tokens[4]);
        Check(a.MyCode == codeA && a.Friends.Contains(codeB), "persistent friendship");
        Console.WriteLine("PASS two-player fallback, quit placements, saved ELO and friendship");
    }
    AccountIntegration.Run(dll, data.FullName, tokens[4], tokens[5], codeA, codeB);
}
finally
{
    foreach (var token in tokens) CryptographicOperations.ZeroMemory(token);
    foreach (var file in data.GetFiles()) file.Delete();
    data.Delete();
}

static void Check(bool ok, string step)
{
    if (!ok) throw new InvalidOperationException("Integration test failed: " + step);
}

static SurvivalLan Social(TestServer server, byte[] token)
{
    var player = server.Join(token, true);
    server.Wait(() => player.MyCode.Length != 0, "friend login");
    return player;
}

static void Befriend(TestServer server, SurvivalLan a, SurvivalLan b)
{
    a.FriendCommand(1, b.MyCode);
    server.Wait(() => a.Sent.Contains(b.MyCode) && b.Pending.Contains(a.MyCode), "friend request");
    b.FriendCommand(2, a.MyCode);
    server.Wait(() => a.Friends.Contains(b.MyCode) && b.Online.Contains(a.MyCode), "friend acceptance");
}

static void Commands(TestServer server, params SurvivalLan[] players)
{
    foreach (var p in players)
    {
        var port = p.Match.Bases.Single(b => b.team == p.Team && b.port);
        int initial = port.gold;
        StrategyUnit recruit = null;
        p.Recruited += unit => recruit = unit;
        var inland=p.Match.Bases[2*p.Team-1];
        Check(inland.team==0&&inland.gold==0,"unclaimed inland base");
        p.Recruit(inland,Kind.Infantry);
        server.Wait(()=>p.TakeNotice()!=null,"neutral base rejects production");
        Check(p.SupportsRallyPoint&&p.SupportsAttackRally,"attack rally negotiation");
        Check(p.Match.Population(p.Team)==(0,StrategyBase.StartingSupply),"starting population on server");
        var hostile=p.Match.Bases.First(b=>b.team!=0&&b.team!=p.Team);
        p.SetAttackRally(port,hostile,null);
        server.Wait(()=>port.attackRally&&port.rallyPoint==hostile.tile,"remote base attack rally");
        p.SetAttackRally(port,inland,null);
        server.Wait(()=>p.TakeNotice()!=null,"neutral attack rally rejected");
        Check(port.attackRally&&port.rallyPoint==hostile.tile,"preserve previous objective");
        p.SetRallyPoint(port,inland.tile);
        server.Wait(()=>port.rallyPoint==inland.tile,"set production rally");
        Check(p.SupportsRallyRoute&&p.SupportsRallyAttackMove,"rally attack move negotiation");
        Check(p.SupportsRallyHold,"rally hold negotiation");
        p.SetRallyPoint(port,inland.tile,hold:true);
        server.Wait(()=>port.rallyHold&&port.rallyPoint==inland.tile,"dedicated hold destination");
        Check(p.SupportsCancelLastRally,"last rally negotiation");
        p.SetAttackRally(port,hostile,null,append:true);
        server.Wait(()=>port.RallyCount==2&&port.attackRally,"hold then attack");
        p.CancelLastRally(port);
        server.Wait(()=>port.RallyCount==1&&port.rallyHold&&port.rallyPoint==inland.tile,"restore hold");
        Check(p.SupportsClearRallyQueue,"rally queue cancellation negotiated");
        p.SetRallyPoint(port,port.tile,append:true,patrol:true);
        p.SetAttackRally(port,hostile,null,append:true);
        server.Wait(()=>port.RallyCount==3&&port.attackRally,"mixed rally route");
        Check(p.SupportsCancelWaypoint,"cancel waypoint negotiated");
        p.CancelWaypoint(port.tile,null,port);
        server.Wait(()=>port.RallyCount==2&&port.attackRally&&port.rallyPoint==hostile.tile&&
            port.rallyWaypoints[0].tile==inland.tile,"remove intermediate patrol only");
        p.ClearRallyQueue(port);
        server.Wait(()=>port.RallyCount==1&&port.rallyHold&&port.rallyPoint==inland.tile&&!port.attackRally,"keep first hold only");
        p.CancelLastRally(port);
        server.Wait(()=>port.RallyCount==0&&port.rallyPoint==null,"remove final point");
        Check(p.SupportsRallyPatrol,"rally patrol negotiation");
        p.SetRallyPoint(port,inland.tile,patrol:true);
        server.Wait(()=>port.rallyPatrol&&port.rallyPoint==inland.tile,"dedicated patrol");
        p.SetRallyPoint(port,inland.tile,append:true,attackMove:true);
        server.Wait(()=>port.rallyAttackMove&&port.rallyPoint==inland.tile,"dedicated attack move");
        p.SetAttackRally(port,hostile,null,append:true);
        server.Wait(()=>port.attackRally&&port.RallyCount==2&&port.rallyWaypoints[0]==(inland.tile,true,false,false),
            "dedicated waypoint then attack");
        p.Recruit(port,Kind.Infantry);
        server.Wait(()=>port.production.Count==1&&port.production[0].elapsed>0,"production progress");
        int reservation=port.production[0].id;
        Check(recruit==null&&p.Match.Population(p.Team).used==2,"supply reserved before launch");
        p.CancelProduction(port,reservation);
        server.Wait(()=>port.production.Count==0&&p.TakeNotice()?.Contains("환불")==true,"production refund");
        Check(port.gold>=initial&&p.Match.Population(p.Team).used==0,"full refund on server");
        initial=port.gold;
        p.Recruit(port,p.Team==1?Kind.Infantry:Kind.Tank);
        server.Wait(() => recruit != null, "recruit",12);
        Check(port.gold < initial && recruit.team == p.Team, "server order ownership");
        Check(p.Match.Population(p.Team)==(Rules.PopulationCost(recruit.kind),StrategyBase.StartingSupply),"population after purchase");
        var dest = inland.tile;
        Check(recruit.AttackMoving&&recruit.goal==dest&&recruit.QueuedCount==1&&recruit.pending.Peek().dest==hostile.tile,
            "automatic rally move and queued assault");
        p.SetRallyPoint(port,port.tile);
        server.Wait(()=>port.rallyPoint==null,"clear production rally");
        Check(port.RallyCount==0&&recruit.QueuedCount==1,"clear preserves previous recruit");
        p.Move(new() { recruit }, dest, null, false);
        server.Wait(() => recruit.goal == dest&&recruit.QueuedCount==0, "move");
        Check(p.Match.BaseHealthEnabled&&port.HP==200&&port.MaxHP==200,"full base HP after purchase");
        Check(p.Match.TurretsEnabled,"turret compatibility negotiated");
        Check(p.Match.TierSightEnabled&&p.Match.BaseSight(port.tier)==4,"tier sight negotiated");
        Check(p.Match.RepairsEnabled, "repair compatibility negotiated");
        Check(p.Match.Units.Count==1&&p.Match.Units.All(u=>u.team==p.Team),"private fog after production");
        if(p.Team==1)
        {
            Check(p.Match.MedicsEnabled,"medic compatibility negotiated");
            var foot=recruit;
            server.Wait(()=>port.gold>=Rules.Get(Kind.Medic).cost,"income for medic",32);
            p.Recruit(port,Kind.Medic);
            server.Wait(()=>recruit?.kind==Kind.Medic,"medic production",10);
            p.Move(new(){recruit},foot.tile,foot,false);
            server.Wait(()=>recruit.focus==foot,"medic escort");
            continue;
        }
        var armor=recruit;
        Check(p.Match.TiersEnabled&&port.tier==1,"tier compatibility negotiated");
        p.Recruit(port,Kind.Repair);
        server.Wait(()=>p.TakeNotice()?.Contains("G")==true,"insufficient funds for unit plus upgrade");
        Check(!port.Upgrading&&port.production.Count==0,"no partial purchase");
        server.Wait(()=>port.gold>=port.UpgradeCost,"income for upgrade",16);
        p.Upgrade(port);
        server.Wait(()=>port.Upgrading&&port.tier==1,"upgrade timer on client");
        int paidBalance=port.gold;
        p.CancelUpgrade(port);
        server.Wait(()=>!port.Upgrading&&port.tier==1&&port.gold>=paidBalance+60,"online upgrade refund");
        server.Wait(()=>port.gold>=180,"income for T2 and T3",32);
        p.UpgradeGroup(new(){port,inland},maximum:true);
        server.Wait(()=>port.Upgrading&&port.PlannedTier==3,"maximum group upgrade before bulk refund");
        int batchBalance=port.gold;
        p.CancelUpgradeGroup(new(){port,inland},UpgradeCancel.Queued);
        server.Wait(()=>port.Upgrading&&port.PlannedTier==2&&port.gold>=batchBalance+120,
            "online refund keeps the active upgrade");
        p.CancelUpgradeGroup(new(){port,inland});
        server.Wait(()=>!port.Upgrading&&port.tier==1&&port.gold>=batchBalance+180,"online bulk refund");
        server.Wait(()=>port.gold>=port.UpgradeCost+Rules.Get(Kind.Repair).cost+Rules.Get(Kind.Infantry).cost,
            "income for mixed production queue",55);
        p.Recruit(port,Kind.Repair);
        server.Wait(()=>port.Upgrading&&port.PlannedTier==2&&port.production.Count==1,"repair order starts T2");
        Check(p.Match.AutoUpgradeProductionEnabled&&port.gold<=140,"combined price and server capability");
        int beforeCancel=port.gold;
        Check(port.autoUpgradeMask==2,"owner sees automatic T2");
        p.CancelProduction(port,port.production[0].id);
        server.Wait(()=>!port.Upgrading&&port.production.Count==0&&port.gold>=beforeCancel+260,"refund unit and T2 together");
        p.Recruit(port,Kind.Repair);
        server.Wait(()=>port.Upgrading&&port.production.Count==1,"restart automatic upgrade after refund");
        Check(port.tier==1&&port.production[0].elapsed==0,"no early training");
        p.Recruit(port,Kind.Infantry);
        server.Wait(()=>port.production.Count==2&&port.production[1].elapsed>0,"train behind locked vehicle");
        Check(port.tier==1&&port.production[0].elapsed==0&&p.Match.ActiveProduction(port)==port.production[1],
            "server and client agree on the active order");
        p.CancelProduction(port,port.production[1].id);
        server.Wait(()=>port.production.Count==1&&port.production[0].kind==Kind.Repair,"keep locked order");
        server.Wait(()=>port.tier==2&&!port.Upgrading,"upgraded port",12);
        Check(port.Income==6&&port.Capacity==500,"T2 income and capacity handshake");
        Check(port.HP==300&&port.MaxHP==300,"T2 online HP");
        Check(port.RecoveryPerSecond==6,"T2 online recovery rate");
        Check(p.Match.BaseRepairsEnabled,"server supports automatic base repair");
        Check(p.Match.PriorityRepairsEnabled,"server supports ordered base repair");
        Check(p.Match.StandbyRepairsEnabled,"server supports standby at full HP");
        Check(p.Match.StandbyUnitRepairsEnabled,"server supports unit repairs during standby");
        Check(p.Match.MedicStandbyEnabled,"server supports medics stationed at friendly bases");
        Check(p.Match.BaseDispatchEnabled,"server supports automatic trips from assigned bases");
        // Saving for a pre-order can cross a weather transition before T2 completes.
        Check(p.Match.BaseSight(port.tier)==p.Match.Conditions.Sight(4)+1,"T2 sight in current weather");
        int gold=port.gold,second=p.Match.Ticks/Battle.Hz;
        server.Wait(()=>p.Match.Ticks/Battle.Hz>second,"T2 income tick");
        Check(port.gold==gold+(p.Match.Ticks/Battle.Hz-second)*6,"authoritative T2 income");
        server.Wait(() => recruit?.kind == Kind.Repair, "field repair vehicle",12);
        p.Move(new() { recruit }, armor.tile, armor, false);
        server.Wait(() => recruit.focus == armor, "friendly repair escort");
        Check(inland.team==0&&inland.held==0&&armor.tile==dest,"armor cannot capture");
        Check(p.SupportsAttackMove&&p.SupportsOrderQueue,"attack move and queue negotiated");
        server.Wait(()=>port.gold>=Rules.Get(Kind.Infantry).cost,"income for infantry",20);
        Check(p.SupportsRallyLeader,"rally leader negotiation");
        p.SetRallyLeader(port,armor);
        server.Wait(()=>port.rallyLeader==armor,"dedicated rally leader");
        p.Recruit(port,Kind.Infantry);
        server.Wait(()=>recruit?.kind==Kind.Infantry,"occupation infantry");
        Check(recruit.Escorting&&recruit.focus==armor,"automatic escort on recruitment");
        p.SetRallyPoint(port,port.tile);
        server.Wait(()=>port.rallyPoint==null,"clear escort rally");
        Check(recruit.focus==armor,"escort survives clearing rally");
        p.Move(new(){recruit},dest,null,false,attackMove:true);
        server.Wait(()=>recruit.AttackMoving&&recruit.goal==dest,"authoritative attack move");
        p.Move(new(){recruit},port.tile,null,true,append:true);
        p.Move(new(){recruit},dest,null,false,attackMove:true,append:true);
        server.Wait(()=>recruit.QueuedCount==2&&recruit.goal==dest,"authoritative queue");
        p.CancelWaypoint(port.tile,new(){recruit});
        server.Wait(()=>recruit.QueuedCount==1&&recruit.pending.Peek().attackMove&&recruit.goal==dest,"remove first queued move");
        p.ClearUnitQueue(new(){recruit});
        p.Move(new(){recruit},port.tile,null,true,append:true);
        p.Move(new(){recruit},dest,null,false,attackMove:true,append:true);
        server.Wait(()=>recruit.QueuedCount==2&&recruit.pending.Peek().dest==port.tile,"requeue after waypoint removal");
        p.TakeNotice();
        Check(p.SupportsCancelLastUnitOrder,"unit cancellation negotiated");
        p.CancelLastUnitOrder(new(){recruit});
        server.Wait(()=>recruit.QueuedCount==1&&recruit.AttackMoving&&recruit.goal==dest&&
            recruit.pending.Peek().dest==port.tile,"dedicated cancel last unit order");
        p.TakeNotice();
        p.Move(new(){recruit},dest,null,false,attackMove:true,append:true);
        server.Wait(()=>recruit.QueuedCount==2,"append after cancellation");
        Check(p.SupportsClearUnitQueue,"clear queued orders negotiated");
        p.ClearUnitQueue(new(){recruit});
        server.Wait(()=>recruit.QueuedCount==0&&recruit.AttackMoving&&recruit.goal==dest,"clear queue without stopping");
        p.TakeNotice();
        p.Move(new(){recruit},port.tile,null,true,append:true);
        p.Move(new(){recruit},dest,null,false,attackMove:true,append:true);
        server.Wait(()=>recruit.QueuedCount==2,"queue again after clear");
        server.Wait(()=>inland.team==p.Team&&p.Match.Owned(p.Team)==2,"first neutral capture",24);
        server.Wait(()=>recruit.QueuedCount==1&&!recruit.AttackMoving&&recruit.goal==port.tile,"continue after capture");
        Check(p.SupportsPatrol,"patrol negotiated");
        p.Patrol(new(){armor},port.tile,false);
        server.Wait(()=>armor.Patrolling&&armor.goal==port.tile&&armor.patrolRoute[0]==dest,"dedicated patrol");
        Check(p.SupportsHoldPosition,"position hold negotiated");
        p.HoldPosition(new(){armor});
        server.Wait(()=>armor.HoldingPosition&&!armor.Patrolling&&armor.next==null&&armor.goal==null,"hold instead of patrol");
        p.Halt(new(){armor});
        server.Wait(()=>!armor.HoldingPosition&&armor.goal==null,"release dedicated position hold");
        Check(p.SupportsEscort,"escort negotiated");
        p.Escort(new(){armor,recruit},recruit);
        server.Wait(()=>armor.Escorting&&armor.focus==recruit&&armor.goal==recruit.Location,"dedicated friendly escort");
        p.Halt(new(){armor});
        server.Wait(()=>!armor.Escorting&&armor.goal==null,"release dedicated escort");
        server.Wait(()=>inland.gold>=100&&port.gold>=100,"two funded sites",26);
        var depots=new List<StrategyBase>{port,inland};
        p.RecruitGroup(depots,Kind.Infantry,ProductionMode.PerBase);
        server.Wait(()=>port.production.Count==1&&inland.production.Count==1,"dedicated batch production");
        p.CancelProduction(port,port.production[0].id);
        server.Wait(()=>port.production.Count==0,"dedicated port cancellation");
        int pending=inland.production[0].id;
        p.RecruitGroup(depots,Kind.Infantry,ProductionMode.One);
        server.Wait(()=>port.production.Count==1,"dedicated shortest queue");
        Check(inland.production.Count==1&&inland.production[0].id==pending,"other order unaffected");
        p.CancelProduction(port,port.production[0].id);
        p.CancelProduction(inland,pending);
        server.Wait(()=>inland.production.Count==0&&port.production.Count==0,"cancel before five");
        server.Wait(()=>port.gold>=300&&inland.gold>=200,"save for five",42);
        int beforeBatch=p.Match.Population(p.Team).used;
        p.RecruitGroup(depots,Kind.Infantry,ProductionMode.Five);
        server.Wait(()=>port.production.Count==3&&inland.production.Count==2,"five distributed on server");
        Check(p.Match.Population(p.Team).used==beforeBatch+10,"five population reservations");
        int lastJob=port.production[2].id,otherJob=inland.production[0].id;
        p.ReorderProduction(port,lastJob,port.production[0].id);
        server.Wait(()=>port.production[0].id==lastJob,"reorder on server");
        Check(inland.production[0].id==otherJob&&p.Match.Population(p.Team).used==beforeBatch+10,"independent queues");
        int partial=port.production[0].elapsed;
        p.TransferProduction(port,inland,lastJob,otherJob);
        server.Wait(()=>port.production.Count==2&&inland.production.Count==3&&inland.production[0].id==lastJob,"move across depots");
        Check(inland.production[0].elapsed>=partial&&inland.production[1].id==otherJob&&
            inland.production[0].payer==port&&p.Match.Population(p.Team).used==beforeBatch+10,"preserve progress and deposit");
        foreach(var depot in depots)
            foreach(var job in depot.production.ToArray())p.CancelProduction(depot,job.id);
        server.Wait(()=>port.production.Count==0&&inland.production.Count==0,"clear five reservations");
        server.Wait(()=>port.gold>=300&&inland.gold>=300,"save for maximum production",26);
        p.RecruitGroup(depots,Kind.Infantry,ProductionMode.Maximum);
        server.Wait(()=>port.production.Count>=3&&inland.production.Count>=3,"maximum production across two bases");
        int reserved=port.production.Count+inland.production.Count;
        Check(port.gold<100&&inland.gold<100&&p.Match.Population(p.Team).used==beforeBatch+reserved*2,
            "server recomputes maximum cost and supply");
        int firstId=port.production[0].id;
        int portPaid=port.production.Count*100+port.gold,inlandPaid=inland.production.Count*100+inland.gold;
        p.CancelProductionGroup(depots,port,firstId,ProductionCancel.Five);
        server.Wait(()=>port.production.Count+inland.production.Count==reserved-5,"cancel five across depots");
        Check(port.production.All(job=>job.id!=firstId)&&p.Match.Population(p.Team).used==beforeBatch+(reserved-5)*2,
            "clicked job included and supply returned");
        var remaining=depots.First(d=>d.production.Count>0);
        p.CancelProductionGroup(depots,remaining,remaining.production[0].id,ProductionCancel.All);
        server.Wait(()=>depots.All(d=>d.production.Count==0),"cancel remaining type");
        Check(port.gold>=portPaid&&inland.gold>=inlandPaid&&p.Match.Population(p.Team).used==beforeBatch,
            "refund to original depots");
        Check(p.Match.AutoUpgradeTransferEnabled&&port.tier==2&&inland.tier==1,"auto-upgrade transfer supported");
        p.Recruit(port,Kind.Repair);
        server.Wait(()=>port.production.Count==1&&port.production[0].elapsed>0,"start repair training before transfer");
        int repairId=port.production[0].id,worked=port.production[0].elapsed,treasury=inland.gold;
        p.TransferProduction(port,inland,repairId,0);
        server.Wait(()=>inland.Upgrading&&inland.production.Count==1&&port.production.Count==0,"transfer starts T2");
        int frozen=inland.production[0].elapsed,paid=inland.gold;
        Check(frozen>=worked&&inland.production[0].payer==port&&inland.autoUpgradeMask==2&&paid<treasury,
            "move paid unit to a lower tier without losing work");
        p.TransferProduction(inland,port,repairId,0);
        server.Wait(()=>!inland.Upgrading&&inland.production.Count==0&&port.production.Count==1,
            "returning order cancels unused automatic step");
        Check(port.production[0].elapsed>=frozen&&inland.gold>=paid+60,"server restores work and refunds construction");
        p.CancelProduction(port,repairId);
        server.Wait(()=>port.production.Count==0&&port.gold>=portPaid,"return transferred deposit");
    }
}

// The last player still has to capture neutral bases. Quitting each seat on
// a different tick ends the match with an unambiguous survival order.
static void QuitInOrder(TestServer server, params SurvivalLan[] players)
{
    var last = players[^1];
    foreach (var p in players[..^1])
    {
        p.Dispose();
        server.Wait(() => last.Match.Eliminated(p.Team), "forfeit");
        int tick = last.Match.Ticks;
        server.Wait(() => last.Match.Ticks >= tick + 4, "continued simulation");
    }
    last.Dispose();
    server.WaitForEmpty();
}

static void VerifyRatings(TestServer server, byte[][] tokens, int[] expected)
{
    for (int i = 0; i < expected.Length; i++)
    {
        using var player = server.Join(tokens[i]);
        server.Wait(() => player.Queued, "saved account");
        Check(player.Games == 1 && player.Elo == expected[i], "ELO after restart");
        player.Dispose();
        server.WaitForEmpty();
    }
}
