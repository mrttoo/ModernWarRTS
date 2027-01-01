using Coast;
using System.Net;

if(args.Contains("--war-test"))
{
    Console.WriteLine(await WarTests.RunAsync());
    return;
}
if(args.Contains("--test"))
{
    Console.WriteLine(RankingTests.Run());
    Console.WriteLine(await AccountTests.RunAsync());
    Console.WriteLine(await WarTests.RunAsync());
    return;
}
var builder=WebApplication.CreateBuilder(args);
if(string.IsNullOrEmpty(builder.Configuration["urls"]))builder.WebHost.UseUrls("http://127.0.0.1:47732");
builder.WebHost.ConfigureKestrel(s=>{
    s.AddServerHeader=false;
    s.Limits.MaxConcurrentConnections=260;
    s.Limits.MaxConcurrentUpgradedConnections=192;
    s.Limits.MaxRequestBodySize=0;
});
var data=Path.GetFullPath(Environment.GetEnvironmentVariable("SURVIVAL_DATA")??"data");
Directory.CreateDirectory(data);
using var exclusive=new FileStream(Path.Combine(data,"run.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
var hub=new MatchHub(data);
var accounts=new AccountGateway(data,hub);
var war=new WarGateway(data);
var app=builder.Build();
var stop=app.Lifetime.ApplicationStopping;
app.UseWebSockets();
app.MapGet("/health",()=>{
    lock(hub)return Results.Json(new {service="modernwarrts",version=RankWire.Version,crashDamage=true,machineBlast=true,scaledBlasts=true,wreckFire=true,scaledWreckFire=true,wreckFireDuration=true,fireRoutes=true,fireEscape=true,fireReturn=true,fireAmbush=true,fireReturnCombat=true,waiting=hub.Waiting,matches=hub.Matches,connected=hub.Connected,accounts=true,repairs=true,medics=true,tiers=true,tierEconomy=true,turrets=true,tierSight=true,baseHealth=true,tierRecovery=true,baseRepairs=true,priorityRepairs=true,standbyRepairs=true,standbyUnitRepairs=true,medicStandby=true,baseDispatch=true,continuousSupport=true,healthPriority=true,movingTriage=true,treatmentTriage=true,treatmentSwitchPoints=StrategyMatch.SupportSwitchPoints,movingSwitchPoints=StrategyMatch.SupportSwitchPoints,supportSwitchSeconds=StrategyMatch.SupportSwitchSeconds,criticalHealthPercent=StrategyMatch.CriticalHealthPercent,stableHealthPercent=StrategyMatch.StableHealthPercent,rescueHealthPercent=StrategyMatch.RescueHealthPercent});
});
app.MapGet("/play",async context=>{
    if(!context.WebSockets.IsWebSocketRequest||context.Request.Headers.ContainsKey("Origin"))
    {context.Response.StatusCode=400;return;}
    using var socket=await context.WebSockets.AcceptWebSocketAsync();
    var ip=context.Connection.RemoteIpAddress;
    if(ip!=null&&IPAddress.IsLoopback(ip)&&
        IPAddress.TryParse(context.Request.Headers["X-Real-IP"].ToString(),out var source))ip=source;
    var peer=new Peer(socket){
        SupportsRepairs=context.Request.Headers[RankWire.RepairHeader]=="1",
        SupportsBaseHealth=context.Request.Headers[RankWire.BaseHealthHeader]=="1",
        SupportsCrashes=context.Request.Headers[RankWire.CrashHeader]=="1",
        SupportsFireRoutes=context.Request.Headers[RankWire.FireRouteHeader]=="1",
        SupportsCover=context.Request.Headers[RankWire.CoverHeader]=="1",
        SupportsFortHP=context.Request.Headers[RankWire.FortHPHeader]=="1",
        SupportsForest=context.Request.Headers[RankWire.ForestHeader]=="1",
        SupportsWeather=context.Request.Headers[RankWire.WeatherHeader]=="1",
        SupportsStrikes=context.Request.Headers[RankWire.StrikeHeader]=="1",
        SupportsUpgradeTimers=context.Request.Headers[RankWire.UpgradeTimerHeader]=="1",
        SupportsAutoUpgrades=context.Request.Headers[RankWire.AutoUpgradeHeader]=="1",
        SupportsTierSight=context.Request.Headers[RankWire.TierSightHeader]=="1",
        SupportsTurrets=context.Request.Headers[RankWire.TurretHeader]=="1",
        SupportsTierEconomy=context.Request.Headers[RankWire.EconomyHeader]=="1",
        SupportsTiers=context.Request.Headers[RankWire.TierHeader]=="1",
        SupportsMedics=context.Request.Headers[RankWire.MedicHeader]=="1"
    };
    await peer.Run(hub,accounts,war,ip?.ToString()??"local",stop);
});
stop.Register(()=>{lock(hub)hub.Shutdown();war.Flush();});
var loop=Task.Run(async ()=>{
    try
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(20));
        while(await timer.WaitForNextTickAsync(stop))
            lock(hub)if(!stop.IsCancellationRequested)hub.Tick(Clock.Seconds);
    }
    catch(OperationCanceledException) when(stop.IsCancellationRequested){}
    catch(Exception ex)
    {
        app.Logger.LogCritical(ex,"Match loop terminated");
        Environment.ExitCode=1;
        app.Lifetime.StopApplication();
    }
});
var warLoop=war.Run(stop);
await app.RunAsync();
await warLoop;
await loop;
