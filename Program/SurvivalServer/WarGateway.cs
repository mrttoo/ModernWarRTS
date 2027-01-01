using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Coast;

// The war loop has its own clock, persistence and lock. Never perform a disk
// write or simulate a delayed expedition with MatchHub locked.
internal sealed class WarGateway
{
    internal static readonly JsonSerializerOptions Format=new()
    {
        IncludeFields=true,
        IgnoreReadOnlyProperties=true,
        MaxDepth=24
    };
    readonly object sync=new();
    readonly string file;
    readonly int days;
    List<WarFront> fronts;
    long checkpoint;
    bool dirty;

    public WarGateway(string directory)
    {
        file=Path.Combine(directory,"war-v1.json");
        days=Environment.GetEnvironmentVariable("BUNKOON_WAR_DAYS")=="28"?28:14;
        if(!File.Exists(file)){fronts=new();return;}
        using var stream=File.OpenRead(file);
        fronts=JsonSerializer.Deserialize<List<WarFront>>(stream,Format)??throw new InvalidDataException("War save is missing");
        if(fronts.Any(f=>f.Duration is not (14 or 28)||f.Seats.Count!=96||f.Sites.Count!=22||
            f.NextOrders<=0||f.Start<=0||f.Profiles.Any(p=>string.IsNullOrWhiteSpace(p.Owner))))
            throw new InvalidDataException("Invalid war save");
        foreach(var front in fronts)dirty|=front.TryUpgradeMap();
    }

    static long Time=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public async Task Run(CancellationToken stop)
    {
        try
        {
            using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1));
            while(await timer.WaitForNextTickAsync(stop))
            {
                lock(sync)
                {
                    long now=Time;
                    for(int i=0;i<fronts.Count;i++)
                    {
                        if(fronts[i].Profiles.Count==0&&fronts[i].Teams.Count==0)continue;
                        fronts[i]=WarFront.CatchUp(fronts[i],now);
                        dirty=true;
                    }
                    if(now-checkpoint>=30000)Flush();
                }
            }
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested){}
    }

    public void Flush()
    {
        lock(sync)
        {
            if(!dirty)return;
            string temp=file+".pending";
            using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(f,fronts,Format);
                f.Flush(true);
            }
            File.Move(temp,file,true);
            dirty=false;checkpoint=Time;
        }
    }

    WarFront Locate(string user,long now,int code)
    {
        // Account bindings survive reconnects. Do not accept a player ID,
        // current time, wallet, position or role from a client.
        for(int i=0;i<fronts.Count;i++)
        {
            var f=fronts[i];
            if(now>=f.End)f=fronts[i]=WarFront.CatchUp(f,now);
            if(f.Profiles.Exists(p=>p.Owner==user)||f.Teams.Exists(t=>t.Owners.Contains(user)))return f;
        }
        if(code>0)
        {
            var team=fronts.Find(f=>f.Teams.Exists(t=>t.Code==code));
            if(team!=null)return team;
        }
        var free=fronts.Find(f=>f.Profiles.Count<96&&f.Honors.Exists(h=>h.Owner==user))??
                 fronts.Find(f=>f.Profiles.Count<96);
        if(free!=null)return free;
        var front=WarFront.Create(now,days,fronts.Count+1);
        fronts.Add(front);
        return front;
    }

    internal byte[] Dispatch(string user,byte[] data,int length)
    {
        WarInput input=null;
        if(length!=0)
        {
            if(data[0]==WarWire.Command&&length>1)
            {
                try{input=JsonSerializer.Deserialize<WarInput>(data.AsSpan(1,length-1),Format);}
                catch(JsonException){throw new InvalidDataException();}
                if(input?.Cmd==null)throw new InvalidDataException();
            }
            else if(length!=1||data[0]!=WarWire.Poll)throw new InvalidDataException();
        }
        lock(sync)
        {
            long now=Time;
            var f=Locate(user,now,input?.Cmd.Op=="teamjoin"?input.Cmd.B:0);
            f.Advance(now);
            var p=f.Profiles.Find(q=>q.Owner==user);
            if(p!=null){p.Seen=now;f.Seats[p.Company.Seat].Online=true;}
            string error=null;
            if(input!=null)
            {
                if(input.Season!=f.Season||input.Revision!=(p?.Revision??0))
                    error="최신 전선 상태를 확인한 뒤 다시 시도하세요.";
                else
                {
                    error=f.Order(user,input.Cmd);
                    p=f.Profiles.Find(q=>q.Owner==user);
                    if(string.IsNullOrEmpty(error)&&p!=null)p.Revision++;
                    dirty=true;
                    Flush();
                }
            }
            using var result=new MemoryStream();
            result.WriteByte(WarWire.Snapshot);
            using(var zip=new GZipStream(result,CompressionLevel.Fastest,true))
                JsonSerializer.Serialize(zip,f.View(user,error),Format);
            return result.ToArray();
        }
    }
}
