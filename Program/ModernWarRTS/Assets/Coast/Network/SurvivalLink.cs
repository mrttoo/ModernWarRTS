using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;

namespace Coast
{
    // Socket I/O is polled on the game thread. A partial frame, a busy receiver
    // or an absent peer must never block the simulation or the other seats.
    internal sealed partial class SurvivalLan
    {
        const int MaxFrame=256*1024;
        const int Protocol=0x53555208;
        enum Packet:byte { Hello, Seats, Ready, World, Command, Notice, Select, Ping }
        static double Now=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
        static void Require(bool ok)
        {
            if(!ok)throw new InvalidDataException();
        }
        static byte[] Frame(Packet type,Action<BinaryWriter> body=null)
        {
            using var stream=new MemoryStream();
            using var writer=new BinaryWriter(stream);
            writer.Write(0);
            writer.Write((byte)type);
            body?.Invoke(writer);
            int length=(int)stream.Position-4;
            Require(length<=MaxFrame);
            stream.Position=0;
            writer.Write(length);
            return stream.ToArray();
        }

        sealed class Link:IDisposable
        {
            public readonly Socket socket;
            readonly Action<byte[]> sink;
            public int seat;
            public bool supportsCrashes,supportsFireRoutes,supportsCover,supportsFortHP,supportsForest,supportsWeather,supportsStrikes;
            public bool supportsUpgradeTimers;
            public bool supportsAutoUpgrades;
            public bool ready,supportsRepairs,supportsMedics,supportsTiers,supportsTierEconomy,supportsTurrets,supportsTierSight,supportsBaseHealth;
            public IAsyncResult connecting;
            public double received=Now, sent=Now;
            readonly Queue<byte[]> pending=new();
            readonly byte[] input;
            int outOffset,queued,offset,length=4;
            bool header=true;
            double budgetAt=Now;
            double tokens=100;

            public Link(Socket socket,int maxBytes)
            {
                this.socket=socket;
                input=new byte[maxBytes];
            }
            // The online transport handles its own queue and message boundaries.
            public Link(Action<byte[]> sink)
            {
                this.sink=sink??throw new ArgumentNullException(nameof(sink));
                input=Array.Empty<byte>();
            }
            public void Open()
            {
                socket.NoDelay=true;
                socket.Blocking=false;
            }
            public void Dispose()=>socket?.Dispose();

            public void Enqueue(byte[] packet)
            {
                if(sink!=null){sink(packet);return;}
                Require(queued+packet.Length<=MaxFrame*2&&pending.Count<256);
                pending.Enqueue(packet);
                queued+=packet.Length;
            }
            public void Flush()
            {
                for(int i=0;i<24&&pending.Count>0;i++)
                {
                    var frame=pending.Peek();
                    int n=socket.Send(frame,outOffset,frame.Length-outOffset,SocketFlags.None,out var error);
                    if(error==SocketError.WouldBlock)return;
                    if(error!=SocketError.Success||n<=0)throw new IOException();
                    sent=Now;
                    outOffset+=n;
                    queued-=n;
                    if(outOffset!=frame.Length)return;
                    pending.Dequeue();
                    outOffset=0;
                }
            }
            public void Read(SurvivalLan owner)
            {
                // Limit work per player each update, as well as over time.
                for(int i=0;i<16;i++)
                {
                    if(!socket.Poll(0,SelectMode.SelectRead))return;
                    int n=socket.Receive(input,offset,length-offset,SocketFlags.None,out var error);
                    if(error==SocketError.WouldBlock)return;
                    if(error!=SocketError.Success||n<=0)throw new IOException();
                    offset+=n;
                    if(offset!=length)continue;
                    offset=0;
                    if(header)
                    {
                        length=input[0]|input[1]<<8|input[2]<<16|input[3]<<24;
                        Require(length>0&&length<=input.Length);
                        header=false;
                        continue;
                    }
                    received=Now;
                    tokens=Math.Min(100,tokens+50*(received-budgetAt))-1;
                    budgetAt=received;
                    Require(tokens>=0);
                    using var stream=new MemoryStream(input,0,length,false);
                    using var reader=new BinaryReader(stream);
                    owner.Handle(this,(Packet)reader.ReadByte(),reader);
                    Require(stream.Position==stream.Length);
                    header=true;
                    length=4;
                }
            }
        }
    }
}
