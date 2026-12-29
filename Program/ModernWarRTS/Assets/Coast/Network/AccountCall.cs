#if !SURVIVAL_SERVER
using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Coast
{
    // A one-shot operation on a separate socket. Authentication never joins the
    // match queue and never passes credentials in URLs or query strings.
    internal sealed class AccountCall:IDisposable
    {
        readonly RankTransport transport;
        readonly Stopwatch clock=Stopwatch.StartNew();
        public AccountOp Operation {get;}
        public AccountStatus Status {get;private set;}=AccountStatus.Offline;
        public string Name {get;private set;}="";
        public int Elo {get;private set;}
        public int Games {get;private set;}
        public byte[] Token {get;private set;}
        bool done;

        public AccountCall(Uri endpoint,AccountOp op,byte[] token,string name="",string password="")
        {
            Operation=op;
            if(endpoint.Scheme!="wss"&&!(endpoint.Scheme=="ws"&&endpoint.IsLoopback))
                throw new ArgumentException("Protected connection required");
            if(op!=AccountOp.Login&&token?.Length!=32)throw new ArgumentException("Missing profile");
            var data=RankWire.Build(RankOp.Account,w=>{
                w.Write(RankWire.Version);
                w.Write((byte)op);
                if(op!=AccountOp.Login)w.Write(token);
                if(op==AccountOp.Register||op==AccountOp.Login)
                {
                    w.Write(name);
                    w.Write(password);
                }
            });
            transport=new RankTransport(endpoint,data);
        }

        public bool Poll()
        {
            if(done)return true;
            if(!transport.TryRead(out var packet))
            {
                if(!transport.Ended&&clock.Elapsed.TotalSeconds<22)return false;
                // One last read after observing the receive loop terminate.
                if(!transport.TryRead(out packet)){Dispose();return true;}
            }
            try
            {
                if(packet.Length<2||packet.Length>180||packet[0]!=(byte)RankOp.Account)return true;
                using var stream=new MemoryStream(packet,false);
                using var r=new BinaryReader(stream,Encoding.UTF8);
                r.ReadByte();
                var status=(AccountStatus)r.ReadByte();
                if(status==AccountStatus.Ok&&Operation!=AccountOp.Logout)
                {
                    var user=r.ReadString();
                    int rating=r.ReadInt32(),games=r.ReadInt32();
                    var key=r.ReadBytes(32);
                    if(key.Length!=32||user.Length<4||user.Length>20||games<0)return true;
                    Name=user;Elo=rating;Games=games;Token=key;
                }
                if(stream.Position==stream.Length)Status=status;
            }
            catch(Exception e)when(e is IOException or FormatException or ArgumentException)
            {Status=AccountStatus.Offline;}
            finally{Array.Clear(packet,0,packet.Length);Dispose();}
            return true;
        }
        public void Dispose()
        {
            done=true;
            transport.Dispose();
        }
    }
}
#endif