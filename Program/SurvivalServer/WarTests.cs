using System.IO.Compression;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;

namespace Coast;

// Uses a private clock and an ephemeral loopback service. Never visits the
// shipping endpoint or the user's player data.
internal static class WarTests
{
    const long Start=1900000000000;
    static void Check(bool condition,string name)
    {
        if(!condition)throw new InvalidOperationException("War test: "+name);
    }

    static WarCommand C(string op,int a=0,int b=0,int c=0,string text=null)=>
        new(){Op=op,A=a,B=b,C=c,Text=text};

    static void State()
    {
        var f=WarFront.Create(Start);
        Check(f.Seats.Count==96&&f.Seats.TrueForAll(x=>x.AI)&&f.Sites.Count==22,"world shape");
        Check(f.Order("lead",C("team",0,text:"Atlas"))==null,"team leader");
        int code=f.View("lead").Front.Team.Code;
        for(int i=1;i<8;i++)Check(f.Order("ally"+i,C("teamjoin",b:code,text:"A"+i))==null,"team member");
        Check(f.Order("overflow",C("teamjoin",b:code,text:"A9"))!=null,"ninth member");
        Check(f.Order("lead",C("teamstart",text:"Unity"))==null,"team confirmation");
        Check(f.Humans(0)==8&&f.Guild(7).Members.Count==8&&f.Seats.Count(s=>s.AI)==88,"balanced placement");
        int guild=f.Guild(0).Id;
        Check(f.Order("lead",C("guildprivate",1))==null&&f.Order("ally7",C("guildleave"))==null,"private guild");
        Check(f.Order("ally7",C("guildjoin",guild))==null&&f.Guild(7)==null&&f.Guild(0).Applicants.Contains(7),"join request");
        Check(f.Order("ally1",C("guildapprove",7))!=null&&f.Order("lead",C("guildapprove",7))==null&&
            f.Guild(7)?.Id==guild,"officer approval");
        Check(!f.CanJoin(0)&&f.CanJoin(1),"population limit");
        Check(f.Order("rival",C("join",1,text:"West"))==null,"second country");
        Check(f.Order("rival",C("guildjoin",f.Guild(0).Id))!=null,"opposing guild");
        Check(f.Order("ally1",C("guildmark",0))!=null,"guild permissions");
        Check(f.Order("lead",C("guildmark",0))==null,"guild objective");
        Check(f.View("rival").Front.Guilds[0].Site<0&&f.View("ally1").Front.Guilds[0].Site==0,"private objective");
        f.Advance(Start+1000);
        Check(f.Order("lead",C("invite",1))==null&&f.Order("ally1",C("accept"))==null,"paired");
        Check(f.Reserve(0,0)==null&&f.Reserve(1,0)==null&&f.Reserve(2,0)!=null,"site lock");
        f.Score(0,0,true,1);
        f.Release(0);f.Release(1);
        Check(f.Guild(0).Points==1&&f.Seats[0].Points==1&&f.Seats[1].Points==1,"single award");
        Check(f.Order("lead",C("build",1,5,5))==null,"build");
        var player=f.Player(0);
        Check(player.Gold==1000,"reserve construction");
        f.Advance(Start+16000);
        Check(player.Level(1)==1&&f.Order("lead",C("train",0,6))==null,"training");
        f.Advance(Start+46000);
        Check(player.Units.Count==6&&player.Gold==520,"first six");
        Check(f.Order("lead",C("train",0,2))==null,"second recruitment");
        f.Advance(Start+76000);
        Check(player.Units.Count==7&&f.Order("lead",C("cancel",player.Jobs.Single().Id))==null&&player.Gold==440,"refund");
        f.Advance(Start+4*WarFront.DayMs);
        Check(f.Phase==2&&f.Seats.Any(x=>x.AI&&x.Level==2)&&f.Sites.Any(x=>x.Nation>=0),"ai economy");
        f.Player(0).Buildings[0].Level=f.Player(32).Buildings[0].Level=2;
        f.Advance(f.Now+10);
        Check(f.Order("lead",C("pvp",1))==null&&f.Raid(0,32)!=null,"mutual opt-in required");
        Check(f.Order("rival",C("pvp",1))==null&&f.Raid(0,32)==null,"authorized raid");
        Check(f.Seats[32].Defending==0&&f.Seats[0].Target==32,"both ends locked");
        f.EndRaid(0,false);
        Check(f.Seats[32].Defending<0&&f.Seats[32].Shield<f.Now&&f.Raid(0,32)!=null,"raid cancellation");
        f.Advance(f.Now+1800001);
        Check(f.Raid(0,32)==null,"retry cooldown elapsed");
        f.EndRaid(0,true);
        Check(f.Seats[32].Shield==f.Now+28800000,"defense shield");
        f.Advance(Start+11*WarFront.DayMs);
        Check(f.Phase==4,"capital");
        f.Score(0,21,true);
        var before=f.Scores.Sum();
        f.Advance(f.Now+2400000);
        Check(f.Scores.Sum()>=before+2,"timed score");
        f.Advance(f.End);
        Check(f.Expeditions.Count==0&&f.Seats.Where(s=>s.AI).All(s=>s.Arrival==0&&s.Target<0&&s.Defending<0),
            "AI expeditions and raid locks end before season reset");
        f=f.NextSeason();
        Check(f.Duration==28&&f.Season==2&&f.Profiles.Count==0&&f.Sites.All(s=>s.Nation<0),"reset");
        f.Order("lead",C("join",2,text:"Atlas"));
        Check(f.Guild(64)?.Name=="Unity"&&f.Player(64)?.Gold==1200&&f.Player(64).Units.Count==0,"honors only");
        var full=WarFront.Create(Start);
        for(int i=0;i<96;i++)Check(full.Order("p"+i,C("join",i%3,text:"Company "+i))==null,"full front");
        Check(full.Recommend()==-1&&full.Seats.All(s=>!s.AI),"capacity");
        full.Advance(Start+20000);
        Check(full.Expeditions.Count==0,"no phantom NPCs on a full front");
    }

    static void ExpandedMapMigration()
    {
        // Recreate the previous radial front with a private roadside battle, a
        // live NPC attack, a returning convoy and support moving in both ways.
        var f=WarFront.Create(Start);
        f.MapVersion=1;
        static (float,float) Polar(double angle,double radius)=>
            (500+(float)(radius*Math.Cos(angle*Math.PI/180)),500+(float)(radius*Math.Sin(angle*Math.PI/180)));
        int[] radii={290,345,402,460};
        foreach(var s in f.Seats)
        {
            int j=s.Id%32,row=j/8;
            (s.X,s.Y)=Polar(s.Nation*120+90+(j%8-3.5)*11+1.4*Math.Sin(j*2.4+row*1.17),
                radii[row]+7*Math.Cos(j*1.76+row*.69));
        }
        foreach(var s in f.Sites.Take(21))
            (s.X,s.Y)=Polar(150+s.Id/7*120+(s.Kind%2==0?-10:10)+1.8*Math.Cos(s.Kind*2.05),
                410-s.Kind*48+8*Math.Sin(s.Kind*1.75));
        f.Now=Start+1000;
        Check(f.Order("patrol",C("join",0,text:"Patrol"))==null&&
            f.Order("ally",C("join",1,text:"Ally"))==null,"legacy commanders");
        WarPoint Home(int id)=>new(f.Seats[id].X,f.Seats[id].Y);
        WarPoint Site(int id)=>new(f.Sites[id].X,f.Sites[id].Y);
        WarPoint Contract(int n,int mission)
        {
            var p=WarFront.LegacyContractPoint(n,mission);
            return new WarPoint(p.X,p.Y);
        }
        var caller=f.Player(0);
        caller.Sortie=new WarRecord{Start=Start,Mission=14};
        caller.Run=new WarRun{Mission=3,Phase=2,Encounter=true,Path=new(){Home(0),Site(1),Contract(0,3)}};
        var raid=new WarExpedition{Seat=37,Mission=1,Site=9,Phase=1,Start=Start,End=Start+25000,
            Count=4,AttackAid=33,Path=new(){Home(37),Site(7),Site(9)}};
        raid.Record=WarNpcTactics.Create(f,raid);
        raid.Record.Ticks=20;
        f.Sites[9].Attacker=37;
        f.Player(32).Run=new WarRun{Mission=1,Site=9,AidStart=Start,AidSeat=37,
            Start=Start,End=Start+5000,Path=new(){Home(32),Site(7),Site(9)}};
        var relief=new WarExpedition{Seat=2,Mission=14,Start=Start,End=Start+4500,ReliefFor=0,
            ReliefStart=Start,Count=2,Path=new(){Home(2),new(530,600)}};
        var back=new WarExpedition{Seat=68,Mission=5,Phase=2,Start=Start,Travel=45000,End=Start+45000,
            Count=3,Path=new(){Home(68),Home(65),Contract(2,6),Contract(2,5)}};
        f.Expeditions.AddRange(new[]{raid,relief,back});
        f.NextArrival=relief.End;
        var bytes=JsonSerializer.SerializeToUtf8Bytes(f,WarGateway.Format);
        f=JsonSerializer.Deserialize<WarFront>(bytes,WarGateway.Format);
        Check(f.TryUpgradeMap()&&!f.TryUpgradeMap()&&f.MapVersion==WarFront.CurrentMapVersion,"expanded map upgrades once");
        var r=f.Player(0).Run;
        Check((r.Path[1].X,r.Path[1].Y)==(f.Sites[1].X,f.Sites[1].Y)&&
            (r.Path[^1].X,r.Path[^1].Y)==WarFront.ContractPoint(0,3),"player waypoint and contract relocated");
        var sent=f.Expeditions[1];
        Check(sent.End==relief.End&&f.NextArrival==sent.End&&sent.Seat==2&&
            (sent.Path[0].X,sent.Path[0].Y)==(f.Seats[2].X,f.Seats[2].Y)&&
            (sent.Path[^1].X,sent.Path[^1].Y)==(r.X,r.Y),"relief follows the relocated ambush without a new ETA");
        var battle=f.Expeditions[0];
        var aid=f.Player(32).Run;
        Check(battle.Record.Ticks==20&&battle.End==raid.End&&battle.AttackAid==33&&f.Sites[9].Attacker==37&&
            (battle.Path[^1].X,battle.Path[^1].Y)==(f.Sites[9].X,f.Sites[9].Y)&&aid.End==Start+5000&&
            aid.Path.Select(p=>(p.X,p.Y)).SequenceEqual(WarRules.ExpeditionRoute(f,f.Seats[32],1,9,-1)
                .Select(p=>(p.X,p.Y))),"NPC engagement and incoming aid use the current roads");
        var returning=f.Expeditions[2];
        var end=returning.Position(returning.End);
        Check(returning.Phase==2&&returning.End==back.End&&returning.Travel==back.Travel&&
            (end.X,end.Y)==(f.Seats[68].X,f.Seats[68].Y)&&
            (returning.Path[^1].X,returning.Path[^1].Y)==WarFront.ContractPoint(2,5),
            "naval return retains direction and deadline");
    }

    static void JoinDuringSorties()
    {
        var f=WarFront.Create(Start);
        f.Advance(Start+20000);
        var occupied=f.Expeditions.Select(e=>e.Seat).Concat(f.Expeditions.Where(e=>e.Target>=0)
            .Select(e=>e.Target)).ToHashSet();
        Check(occupied.Count>0,"live NPC seats");
        int open=Enumerable.Range(0,3).Min(n=>32-occupied.Count(id=>id/32==n));
        for(int i=0;i<open*3;i++)
            Check(f.Order("late"+i,C("join",i%3,text:"Late "+i))==null,"available seats during AI campaign");
        Check(occupied.All(id=>f.Seats[id].AI)&&f.Profiles.All(p=>p.Company.Gold==1200&&p.Company.Units.Count==0),
            "new players replace idle NPCs without inheriting active raids or armies");
    }

    static void GuildContinuity()
    {
        var first=WarFront.Create(Start);
        foreach(var owner in new[]{"chief","deputy","member"})
            Check(first.Order(owner,C("join",0,text:owner))==null,"founding team");
        const string name="Ocean";
        Check(first.Order("chief",C("guild",text:name))==null,"first guild");
        var old=first.Guild(0);
        foreach(var owner in new[]{"deputy","member"})
            Check(first.Order(owner,C("guildjoin",old.Id))==null,"founding member");
        Check(first.Order("chief",C("guilddeputy",1))==null&&first.Order("chief",C("guildprivate",1))==null,
            "old officers");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(first.NextSeason(),WarGateway.Format);
        var f=JsonSerializer.Deserialize<WarFront>(bytes,WarGateway.Format);
        Check(f.Order("outsider",C("join",0,text:"Outsider"))==null&&
            f.Order("outsider",C("guild",text:name))==null,"same display name");
        var competing=f.Guild(0);
        Check(competing.Id==old.Id&&competing.Lineage!=old.Lineage,"number reuse");
        foreach(var owner in new[]{"deputy","member","chief"})
            Check(f.Order(owner,C("join",0,text:owner))==null,"returning guild");
        var restored=f.Guild(1);
        Check(restored!=null&&restored.Lineage==old.Lineage&&restored.Name!=competing.Name&&restored.Private,
            "separate guild identity");
        Check(restored.Leader==3&&restored.Deputy==1&&restored.Members.SequenceEqual(new[]{1,2,3}),
            "restore by account, not seat or order");
        Check(competing.Members.Count==1&&competing.Leader==0&&competing.Deputy==-1&&f.Guild(0)==competing,
            "same-name outsider retains independent guild");
        Check(f.Order("deputy",C("guildmark",0))==null&&f.Order("member",C("guildmark",0))!=null,
            "returning officer rights");
        Check(f.View("outsider").Front.Guilds.All(g=>g.Lineage==null),"server-only lineage");
        var team=JsonSerializer.Deserialize<WarFront>(bytes,WarGateway.Format);
        Check(team.Order("deputy",C("team",2,text:"Deputy"))==null,"joint re-entry");
        int code=team.View("deputy").Front.Team.Code;
        Check(team.Order("chief",C("teamjoin",b:code,text:"Chief"))==null&&
              team.Order("deputy",C("teamstart",text:name))==null,"joint restoration");
        Check(team.Guild(64)?.Lineage==old.Lineage&&team.Guild(64).Leader==65&&team.Guild(64).Deputy==64,
            "office is independent of party leadership");
        Check(team.Order("member",C("join",0,text:"Member"))==null&&team.Guild(0)==null,
            "country boundaries remain intact");
    }

    static void ConcurrentBattleWorkload()
    {
        // Time simulation only. No rendering, network, disk, waiting or assertions
        // are in the measured section. Each seat owns its own tactical instance.
        const int seconds=30;
        var f=WarFront.Create(Start);
        for(int i=0;i<96;i++)
        {
            string owner="bench"+i;
            Check(f.Order(owner,C("join",i%3,text:owner))==null,"load: join");
            var c=f.Profiles[i].Company;
            c.Stage=2;
            foreach(int kind in new[]{0,0,0,0,1,2})
                c.Units.Add(new WarUnit{Id=c.Next(),Kind=kind});
            c.Run=new WarRun{Mission=3,Phase=1,Original=c.Units.Count,Start=Start,End=Start+90000,
                Squad=c.Units.Select(u=>u.Copy()).ToList()};
            WarCombat.Recommend(c.Run);
            var command=C("fight");
            command.Ids=c.Run.Squad.SelectMany(u=>new[]{u.Slot,u.Order}).ToArray();
            Check(f.Order(owner,command)==null,"load: deploy");
        }
        Check(f.Profiles.Select(p=>p.Company.Run.Battle).Distinct().Count()==96,"96 separate battles");
        const int frames=seconds*WarCombat.Hz;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        for(int step=1;step<=frames;step++)f.Advance(Start+step*1000L/WarCombat.Hz);
        timer.Stop();
        Check(f.Profiles.All(p=>p.Company.Run.Phase==2&&p.Company.Run.Battle.Ticks==frames),
            "all 96 battles remained active throughout benchmark");
        Console.WriteLine(FormattableString.Invariant(
            $"War simulation: 96 simultaneous defenses, {frames*96} battle ticks at {WarCombat.Hz} Hz, {seconds}s simulated in {timer.Elapsed.TotalSeconds:F3}s wall ({seconds/timer.Elapsed.TotalSeconds:F1}x realtime)."));
    }

    static async Task<WarReply> Exchange(ClientWebSocket ws,byte[] packet,CancellationToken ct)
    {
        await ws.SendAsync(packet.AsMemory(),WebSocketMessageType.Binary,true,ct);
        var bytes=new byte[256*1024];
        int received=0;
        while(true)
        {
            var part=await ws.ReceiveAsync(bytes.AsMemory(received),ct);
            Check(part.MessageType==WebSocketMessageType.Binary,"binary reply");
            received+=part.Count;
            if(part.EndOfMessage)break;
        }
        Check(bytes[0]==WarWire.Snapshot,"snapshot");
        using var stream=new MemoryStream(bytes,1,received-1);
        using var zip=new GZipStream(stream,CompressionMode.Decompress);
        return JsonSerializer.Deserialize<WarReply>(zip,WarGateway.Format);
    }

    static async Task Network(string dir)
    {
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct=cts.Token;
        var builder=WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        await using var app=builder.Build();
        var hub=new MatchHub(dir);
        var accounts=new AccountGateway(dir,hub);
        var war=new WarGateway(dir);
        app.UseWebSockets();
        app.MapGet("/play",async context=>{
            using var socket=await context.WebSockets.AcceptWebSocketAsync();
            await new Peer(socket).Run(hub,accounts,war,"local",app.Lifetime.ApplicationStopping);
        });
        await app.StartAsync(ct);
        var url=new UriBuilder(app.Urls.Single()){Scheme="ws",Path="play"}.Uri;
        byte[] Hello()=>RankWire.Build((RankOp)WarWire.Hello,w=>{
            w.Write(WarWire.Version);w.Write((byte)0);w.Write(RandomNumberGenerator.GetBytes(32));
        });
        byte[] Input(WarCommand c,long revision)=>new[]{WarWire.Command}.Concat(
            JsonSerializer.SerializeToUtf8Bytes(new WarInput{Cmd=c,Revision=revision,Season=1},WarGateway.Format)).ToArray();
        var login=Hello();
        using var client=new ClientWebSocket();
        await client.ConnectAsync(url,ct);
        var first=await Exchange(client,login,ct);
        Check(!first.Joined&&first.Front.Seats.Count==96,"handshake");
        var joined=await Exchange(client,Input(C("join",0,text:"백호"),0),ct);
        Check(joined.Joined&&joined.Company.Name=="백호","online join");
        var build=Input(C("build",1,5,5),joined.Revision);
        var paid=await Exchange(client,build,ct);
        var duplicate=await Exchange(client,build,ct);
        Check(paid.Company.Gold==1000&&duplicate.Company.Gold==1000&&!string.IsNullOrEmpty(duplicate.Error),"duplicate request");
        using var guest=new ClientWebSocket();
        await guest.ConnectAsync(url,ct);
        var foreign=await Exchange(guest,Hello(),ct);
        Check(!foreign.Joined&&foreign.Company==null&&foreign.Front.Profiles.Count==0&&foreign.Front.Seats[0].Name=="백호","redaction");
        await guest.CloseAsync(WebSocketCloseStatus.NormalClosure,"",ct);
        await client.CloseAsync(WebSocketCloseStatus.NormalClosure,"",ct);
        war=new WarGateway(dir);
        using var reconnect=new ClientWebSocket();
        await reconnect.ConnectAsync(url,ct);
        var loaded=await Exchange(reconnect,login,ct);
        Check(loaded.Joined&&loaded.Company.Gold==1000&&loaded.Company.Jobs.Count==1,"restart");
        await reconnect.CloseAsync(WebSocketCloseStatus.NormalClosure,"",ct);

        // Seed a separate gateway just after an NPC raid starts. Exercise the
        // real compressed spectator snapshots without waiting for the march.
        // Save while allied support is still en route, then let the gateway
        // advance across the arrival before an unrelated viewer joins.
        static WarFront SupportingFront(long start)
        {
            var f=WarFront.Create(start);
            Check(f.Order("support",C("join",0,text:"Vanguard"))==null,"support company");
            var c=f.Player(0);
            c.Stage=2;
            c.Units.Add(new WarUnit{Id=c.Next(),Kind=0});
            f.Advance(f.NextOrders);
            var e=f.Expeditions.Single(x=>x.CallId>0&&x.Target>=0&&f.Seats[x.Seat].Nation==0);
            f.NextOrders=f.End; // Keep later patrols from intercepting this spectator fixture.
            f.Advance(e.End+1000);
            // Join the joint attack while the fight is live and both nations'
            // NPC support waves are already on the field.
            var cmd=C("answerCall",e.Seat,text:e.CallId.ToString());
            cmd.Ids=new[]{c.Units[0].Id};
            Check(f.Order("support",cmd)==null,"support en route");
            return f;
        }
        var plan=SupportingFront(Start);
        long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var front=SupportingFront(now-(plan.Player(0).Run.End-plan.Start)-1000);
        int raidSeat=front.Player(0).Run.AidSeat;
        string path=Directory.CreateDirectory(Path.Combine(dir,"spectator")).FullName;
        File.WriteAllBytes(Path.Combine(path,"war-v1.json"),JsonSerializer.SerializeToUtf8Bytes(new[]{front},WarGateway.Format));
        war=new WarGateway(path);
        using var viewer=new ClientWebSocket();
        await viewer.ConnectAsync(url,ct);
        var welcome=await Exchange(viewer,Hello(),ct);
        var observed=await Exchange(viewer,Input(C("join",0,text:"Observer"),welcome.Revision),ct);
        WarRecord Record(WarReply reply)=>reply.Front.Expeditions.Single(e=>e.Seat==raidSeat).Record;
        var entry=Record(observed);
        Check(observed.Joined&&entry?.Mission==13&&entry.Ticks>0,"late join during live NPC raid");
        var screen=entry.Replay().Battle;
        entry.Watch(screen,entry.Ticks);
        Check(screen.Raid&&!screen.Done&&screen.Ticks==entry.Ticks,"network spectator seeks to live tick");
        Check(entry.Aid.Count(w=>!w.Npc)==1&&screen.Actors.Count(a=>a.Support==1&&!a.Enemy)==1&&
            entry.Aid.Count(w=>w.Npc&&w.Tick==0)==4&&entry.Aid.Count(w=>w.Npc&&w.Defender)==2&&
            entry.Aid.Where(w=>w.Npc).All(w=>observed.Front.Expeditions.Any(x=>x.NpcJoint&&
                x.Seat==w.Seat&&x.ReliefFor==raidSeat&&x.ReliefDefender==w.Defender))&&
            observed.Front.Profiles.Count==0&&observed.Company.Units.Count==0,
            "network observer sees joined support without inheriting the participant's roster");
        await Task.Delay(150,ct);
        var poll=await Exchange(viewer,new[]{WarWire.Poll},ct);
        var update=Record(poll);
        Check(update.Start==entry.Start&&update.Ticks>entry.Ticks&&poll.Revision==observed.Revision&&
            poll.Company.Run==null&&poll.Company.Gold==1200,"watching advances combat without issuing orders");
        update.Watch(screen,update.Ticks);
        var fresh=update.Replay().Battle;
        update.Watch(fresh,update.Ticks);
        Check(screen.Ticks==update.Ticks&&JsonSerializer.Serialize(screen,WarGateway.Format)==JsonSerializer.Serialize(fresh,WarGateway.Format),
            "spectators agree after a network update");
        var request=C("requestnpc",text:update.Start.ToString());
        var refused=await Exchange(viewer,Input(request,poll.Revision),ct);
        Check(!string.IsNullOrEmpty(refused.Error)&&refused.Revision==poll.Revision&&
            !refused.Front.Expeditions.Any(x=>x.ReliefStart>0&&!x.NpcJoint),"spectators cannot request aid for someone else's battle");
        var command=Input(request,front.Profile(0).Revision);
        war.Dispatch("support",command,command.Length);
        var mobilized=await Exchange(viewer,new[]{WarWire.Poll},ct);
        Check(mobilized.Front.Expeditions.Count(x=>x.ReliefStart==update.Start&&x.ReliefFor==0)==2&&
            mobilized.Front.Profiles.Count==0&&mobilized.Company.Run==null,
            "spectators see NPC reinforcements dispatched by the actual participant");
        await viewer.CloseAsync(WebSocketCloseStatus.NormalClosure,"",ct);
        await app.StopAsync(ct);
    }

    public static async Task<string> RunAsync()
    {
        State();
        ExpandedMapMigration();
        JoinDuringSorties();
        GuildContinuity();
        ConcurrentBattleWorkload();
        WarCombatTests.Run();
        string dir=Path.Combine(Path.GetTempPath(),"Bunkoon-WarTests-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{await Network(dir);}
        finally{Directory.Delete(dir,true);}
        return "War passed: 96 slots, AI, guild, economy, season, WebSocket auth, duplicate, redaction, restart, live NPC spectating and two-way reinforcements.";
    }
}
