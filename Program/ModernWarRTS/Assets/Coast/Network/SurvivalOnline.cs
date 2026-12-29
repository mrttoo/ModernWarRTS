#if !SURVIVAL_SERVER
using System;
using System.IO;
using System.Text;

namespace Coast
{
    internal sealed partial class SurvivalLan
    {
        RankTransport web;
        double lastPacket;
        public bool Queued {get;private set;}
        public int Elo,Games,Candidates,Range,WaitSeconds,NewElo,Place;
        public string MyCode="";
        public RejectCode? Rejection {get;private set;}
        static readonly string[] Empty=Array.Empty<string>();
        public string[] Friends=Empty,Online=Empty,Pending=Empty,Sent=Empty,Blocked=Empty,Invites=Empty,Party=Empty;
        public static SurvivalLan JoinOnline(Uri endpoint,byte[] token,bool social,bool session=false)
        {
            Require(token.Length==32&&(endpoint.Scheme=="wss"||endpoint.Scheme=="ws"&&endpoint.IsLoopback));
            var room=new SurvivalLan{Ranked=!social,Friendly=social,lastPacket=Now};
            byte[] hello=RankWire.Build(session?RankOp.Session:RankOp.Login,w=>{w.Write(RankWire.Version);w.Write(social);w.Write(token);});
            room.web=new RankTransport(endpoint,hello);
            room.links.Add(new Link(data=>room.web.Post(RankWire.GameFrame(data))));
            return room;
        }
        public void FriendCommand(int op,string code="")
        {
            if(!Friendly||Closed||Match!=null||string.IsNullOrEmpty(MyCode))return;
            if(op<1||op>11||code.Length!=0&&code.Length!=8)return;
            foreach(char ch in code)if(ch<'0'||ch>'9')return;
            try{web.Post(RankWire.Build(RankOp.Social,w=>{w.Write((byte)op);w.Write(Encoding.ASCII.GetBytes(code));}));}
            catch(InvalidDataException){Fail("요청이 너무 많습니다. 잠시 후 다시 시도하세요.");}
        }
        void PumpInternet()
        {
            try
            {
                for(int i=0;i<64&&web.TryRead(out var bytes);i++)
                {
                    lastPacket=Now;
                    using var stream=new MemoryStream(bytes,false);
                    using var r=new BinaryReader(stream);
                    switch((RankOp)r.ReadByte())
                    {
                        case RankOp.Ping: break;
                        case RankOp.Queue when Ranked&&Match==null:
                            Queued=true;
                            Elo=r.ReadInt32();Games=r.ReadInt32();Candidates=r.ReadInt32();
                            Range=r.ReadInt32();WaitSeconds=r.ReadInt32();
                            break;
                        case RankOp.Play:
                            Require(r.ReadInt32()==bytes.Length-5);
                            Handle(links[0],(Packet)r.ReadByte(),r);
                            break;
                        case RankOp.Result when Match!=null:
                            NewElo=r.ReadInt32();Games=r.ReadInt32();Place=r.ReadInt32();
                            Require(Place>=1&&Place<=Count);
                            break;
                        case RankOp.List when Friendly&&Match==null:
                            string[] List()
                            {
                                int count=r.ReadInt32();
                                Require(count>=0&&count<=128);
                                var items=new string[count];
                                for(int j=0;j<count;j++){items[j]=r.ReadString();Require(items[j].Length==8);}
                                return items;
                            }
                            MyCode=r.ReadString();
                            Friends=List(); Online=List(); Pending=List(); Sent=List();
                            Blocked=List(); Invites=List(); Party=List();
                            notice=r.ReadString();
                            break;
                        case RankOp.Reject:
                            Rejection=(RejectCode)r.ReadByte();
                            Fail(Rejection switch

                            {
                                RejectCode.Linked=>"이미 계정에 연결한 기록입니다. 로그인해 주세요.",
                                RejectCode.Expired=>"로그인 기간이 만료되었습니다. 다시 로그인해 주세요.",
                                RejectCode.Duplicate=>"이미 접속했거나 이전 경기가 진행 중입니다. 잠시 후 다시 시도하세요.",
                                RejectCode.Busy=>"서버가 가득 찼습니다. 잠시 후 다시 시도하세요.",
                                RejectCode.Storage=>"서버에서 기록을 저장하지 못했습니다.",
                                RejectCode.Timeout=>"오랫동안 명령이 없어 대전에서 제외되었습니다.",
                                _=>"서버와 게임 버전 또는 요청 형식이 다릅니다."
                            });
                            return;
                        default: throw new InvalidDataException();
                    }
                    Require(stream.Position==stream.Length);
                }
                if(web.Ended||Now-lastPacket>26)
                {
                    if(Place!=0||Match?.Finished==true)Dispose();
                    else Fail(Match==null?"서버 연결을 확인하세요. 주소와 게임 버전을 확인해 주세요.":"게임 서버와 연결이 끊겼습니다.");
                }
            }
            catch(Exception e)when(WireError(e)||e is ArgumentException or FormatException or OverflowException)
            {Fail("게임 서버의 응답을 읽을 수 없습니다.");}
        }
    }
}
#endif