#if !SURVIVAL_SERVER
using System;
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;

namespace Coast
{
    // One writer and one reader per connection. The Unity thread only polls queues.
    internal sealed class RankTransport:IDisposable
    {
        readonly CancellationTokenSource stop=new();
        readonly ClientWebSocket client=new();
        readonly ConcurrentQueue<byte[]> received=new(),outgoing=new();
        readonly SemaphoreSlim signal=new(0);
        volatile bool ended;
        int pending,disposed;
        public bool Ended=>ended;
        public RankTransport(Uri endpoint,byte[] hello)
        {
            _=Task.Run(()=>Run(endpoint,hello));
        }
        public bool TryRead(out byte[] msg)
        {
            if(!received.TryDequeue(out msg))return false;
            Interlocked.Add(ref pending,-msg.Length);
            return true;
        }
        public void Post(byte[] data)
        {
            if(outgoing.Count>=128)throw new InvalidDataException();
            if(ended||disposed!=0)return;
            outgoing.Enqueue(data);
            signal.Release();
        }
        async Task Send(CancellationToken token)
        {
            try
            {
                while(!token.IsCancellationRequested)
                {
                    bool item=await signal.WaitAsync(4000,token).ConfigureAwait(false);
                    if(!item||!outgoing.TryDequeue(out byte[] packet))packet=RankWire.Build(RankOp.Ping);
                    await client.SendAsync(new ArraySegment<byte>(packet),WebSocketMessageType.Binary,true,token).ConfigureAwait(false);
                }
            }
            finally{stop.Cancel();}
        }
        async Task Run(Uri endpoint,byte[] hello)
        {
            Task sending=null;
            try
            {
                stop.CancelAfter(15000);
                client.Options.SetRequestHeader(RankWire.RepairHeader,"1");
                client.Options.SetRequestHeader(RankWire.MedicHeader,"1");
                client.Options.SetRequestHeader(RankWire.TierHeader,"1");
                client.Options.SetRequestHeader(RankWire.EconomyHeader,"1");
                client.Options.SetRequestHeader(RankWire.TurretHeader,"1");
                client.Options.SetRequestHeader(RankWire.TierSightHeader,"1");
                client.Options.SetRequestHeader(RankWire.BaseHealthHeader,"1");
                client.Options.SetRequestHeader(RankWire.CrashHeader,"1");
                client.Options.SetRequestHeader(RankWire.FireRouteHeader,"1");
                client.Options.SetRequestHeader(RankWire.CoverHeader,"1");
                client.Options.SetRequestHeader(RankWire.FortHPHeader,"1");
                client.Options.SetRequestHeader(RankWire.ForestHeader,"1");
                client.Options.SetRequestHeader(RankWire.WeatherHeader,"1");
                client.Options.SetRequestHeader(RankWire.StrikeHeader,"1");
                client.Options.SetRequestHeader(RankWire.UpgradeTimerHeader,"1");
                client.Options.SetRequestHeader(RankWire.AutoUpgradeHeader,"1");
                await client.ConnectAsync(endpoint,stop.Token).ConfigureAwait(false);
                stop.CancelAfter(Timeout.Infinite);
                await client.SendAsync(new ArraySegment<byte>(hello),WebSocketMessageType.Binary,true,stop.Token).ConfigureAwait(false);
                Array.Clear(hello,0,hello.Length);
                sending=Send(stop.Token);
                var buffer=new byte[256*1024+5];
                int offset=0;
                while(!stop.IsCancellationRequested)
                {
                    var part=await client.ReceiveAsync(new ArraySegment<byte>(buffer,offset,buffer.Length-offset),stop.Token).ConfigureAwait(false);
                    if(part.MessageType!=WebSocketMessageType.Binary)break;
                    offset+=part.Count;
                    if(!part.EndOfMessage){if(offset>=buffer.Length)break;continue;}
                    if(offset==0||received.Count>=192||Interlocked.Add(ref pending,offset)>2097152)break;
                    var packet=new byte[offset];
                    Buffer.BlockCopy(buffer,0,packet,0,offset);
                    received.Enqueue(packet);
                    offset=0;
                }
            }
            catch(Exception e){System.Diagnostics.Debug.WriteLine(e.GetType().Name);}
            finally
            {
                Array.Clear(hello,0,hello.Length);
                stop.Cancel();
                if(sending!=null)try{await sending.ConfigureAwait(false);}catch(Exception){}
                client.Dispose();
                ended=true;
            }
        }
        public void Dispose()
        {
            if(Interlocked.Exchange(ref disposed,1)!=0)return;
            stop.Cancel();
        }
    }
}
#endif
