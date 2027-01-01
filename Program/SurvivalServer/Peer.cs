using System.Net.WebSockets;
using System.Threading.Channels;
using System.Security.Cryptography;

namespace Coast;

// Binary-only records. Each socket has one reader, one writer and a finite
// backlog so a stalled client can never block another player's combat loop.
internal sealed class Peer
{
    readonly WebSocket ws;
    readonly Channel<byte[]> mail=Channel.CreateBounded<byte[]>(48);
    readonly CancellationTokenSource stop=new();
    int finished;
    internal string Id {get;private set;}
    internal bool SupportsBaseHealth {get;init;}
    internal bool SupportsCrashes {get;init;}
    internal bool SupportsFireRoutes {get;init;}
    internal bool SupportsCover {get;init;}
    internal bool SupportsFortHP {get;init;}
    internal bool SupportsForest {get;init;}
    internal bool SupportsWeather {get;init;}
    internal bool SupportsStrikes {get;init;}
    internal bool SupportsUpgradeTimers {get;init;}
    internal bool SupportsAutoUpgrades {get;init;}
    internal bool SupportsTierSight {get;init;}
    internal bool SupportsTurrets {get;init;}
    internal bool SupportsTierEconomy {get;init;}
    internal bool SupportsTiers {get;init;}
    internal bool SupportsMedics {get;init;}
    internal bool SupportsRepairs {get;init;}
    internal bool Friendly {get;private set;}
    internal Peer(WebSocket ws)=>this.ws=ws;
    internal void QueueStatus(int elo,int games,int candidates,int range,int seconds)=>
        Post(RankWire.Build(RankOp.Queue,w=>{w.Write(elo);w.Write(games);w.Write(candidates);w.Write(range);w.Write(seconds);}));
    internal void Result(int elo,int games,int place)
    {
        Post(RankWire.Build(RankOp.Result,w=>{w.Write(elo);w.Write(games);w.Write(place);}));
        Finish();
    }
    internal void Reject(RejectCode reason)
    {
        Post(RankWire.Build(RankOp.Reject,w=>w.Write((byte)reason)));
        Finish();
    }
    internal void Game(byte[] framed)=>Post(RankWire.GameFrame(framed));
    internal void Social(string code,string[] friends,string[] online,string[] pending,string[] sent,string[] blocked,
        string[] invites,string[] party,string message)
    {
        Post(RankWire.Build(RankOp.List,w=>{
            w.Write(code);
            foreach(var list in new[]{friends,online,pending,sent,blocked,invites,party})
            {
                w.Write(list.Length);
                foreach(var s in list)w.Write(s);
            }
            w.Write(message??"");
        }));
    }
    void Post(byte[] data)
    {
        if(Volatile.Read(ref finished)==0&&!mail.Writer.TryWrite(data))Finish();
    }
    void Finish()
    {
        if(Interlocked.Exchange(ref finished,1)==0)
        {
            mail.Writer.TryComplete();
            stop.CancelAfter(3000);
        }
    }
    async Task Send()
    {
        try
        {
            await foreach(var b in mail.Reader.ReadAllAsync(stop.Token))
                await ws.SendAsync(b.AsMemory(),WebSocketMessageType.Binary,true,stop.Token);
            if(ws.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",stop.Token);
        }
        catch(Exception e)when(e is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException){}
        finally {stop.Cancel();}
    }
    async Task<int> Read(byte[] data,int seconds)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
        int n=0;
        while(true)
        {
            if(n==data.Length)throw new InvalidDataException();
            var part=await ws.ReceiveAsync(data.AsMemory(n),deadline.Token);
            if(part.MessageType==WebSocketMessageType.Close)return 0;
            if(part.MessageType!=WebSocketMessageType.Binary)throw new InvalidDataException();
            n+=part.Count;
            if(part.EndOfMessage)return n;
        }
    }
    async Task WarSession(MatchHub hub,AccountGateway accounts,WarGateway war,byte[] buffer,int size)
    {
        if(size!=38||BitConverter.ToInt32(buffer,1)!=WarWire.Version||buffer[5]>1)
        {Reject(RejectCode.Invalid);return;}
        bool session=buffer[5]==1;
        var proof=buffer[6..38];
        CryptographicOperations.ZeroMemory(buffer);
        double previous=Clock.Seconds,credit=16;
        try
        {
            int length=0;
            while(Volatile.Read(ref finished)==0)
            {
                if(length==0||buffer[0]!=(byte)RankOp.Ping)
                {
                    string user;
                    lock(hub)user=accounts.Resolve(session,proof);
                    if(user==null){Reject(session?RejectCode.Expired:RejectCode.Linked);return;}
                    Post(war.Dispatch(user,buffer,length));
                }
                length=await Read(buffer,25);
                if(length==0)return;
                double now=Clock.Seconds;
                credit=Math.Min(16,credit+(now-previous)*9);
                previous=now;
                if(--credit<0)throw new InvalidDataException();
            }
        }
        finally{CryptographicOperations.ZeroMemory(proof);}
    }

    public async Task Run(MatchHub hub,AccountGateway accounts,WarGateway war,string remote,CancellationToken shuttingDown)
    {
        bool joined=false;
        var sender=Send();
        using var signal=shuttingDown.Register(stop.Cancel);
        try
        {
            var buffer=new byte[8193];
            int size=await Read(buffer,8);
            if(size>0&&buffer[0]==WarWire.Hello)
            {
                await WarSession(hub,accounts,war,buffer,size);
                return;
            }
            if(size>0&&buffer[0]==(byte)RankOp.Account)
            {
                Post(await accounts.Process(buffer,size,remote));
                return;
            }
            bool session=buffer[0]==(byte)RankOp.Session;
            if(size!=38||(!session&&buffer[0]!=(byte)RankOp.Login)||BitConverter.ToInt32(buffer,1)!=RankWire.Version||buffer[5]>1)
            {Reject(RejectCode.Invalid);return;}
            Friendly=buffer[5]==1;
            var proof=buffer[6..38];
            CryptographicOperations.ZeroMemory(buffer);
            double last=Clock.Seconds,credit=80;
            lock(hub)
            {
                Id=accounts.Resolve(session,proof);
                CryptographicOperations.ZeroMemory(proof);
                if(Id==null){Reject(session?RejectCode.Expired:RejectCode.Linked);return;}
                joined=hub.Join(this,last);
            }
            if(!joined)return;
            while(Volatile.Read(ref finished)==0)
            {
                int length=await Read(buffer,25);
                if(length==0||Volatile.Read(ref finished)!=0)break;
                double now=Clock.Seconds;
                credit=Math.Min(80,credit+(now-last)*30);
                last=now;
                if(--credit<0)throw new InvalidDataException();
                switch((RankOp)buffer[0])
                {
                    case RankOp.Ping when length==1:
                        Post(RankWire.Build(RankOp.Ping));
                        break;
                    case RankOp.Play when length>=6:
                        lock(hub)hub.Input(this,buffer[1..length],now);
                        break;
                    case RankOp.Social when Friendly && (length==2||length==10):
                        if((credit-=6)<0||buffer[1]<1||buffer[1]>11)throw new InvalidDataException();
                        for(int i=2;i<length;i++)if(buffer[i]<'0'||buffer[i]>'9')throw new InvalidDataException();
                        string code=System.Text.Encoding.ASCII.GetString(buffer,2,length-2);
                        lock(hub)hub.SocialInput(this,buffer[1],code);
                        break;
                    default: throw new InvalidDataException();
                }
            }
        }
        catch(InvalidDataException){Reject(RejectCode.Invalid);}
        catch(Exception e)when(e is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException){}
        finally
        {
            Finish();
            lock(hub)
            {
                if(shuttingDown.IsCancellationRequested)hub.Shutdown();
                else if(joined)hub.Leave(this);
            }
            await sender;
            signal.Dispose();
            stop.Dispose();
        }
    }
}
internal static class Clock
{
    public static double Seconds=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
}
