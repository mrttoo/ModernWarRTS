using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Coast
{
    // The host owns the only ticking game. Seat IDs become immutable at start.
    internal sealed partial class SurvivalLan:IDisposable
    {
        public const int Port=47731;
        public int BoundPort {get;private set;}
        public bool IsHost {get;private set;}
        public bool Ranked {get;private set;}
        public bool Friendly {get;private set;}
        public bool Internet=>Ranked||Friendly;
        public bool Connected=>!Closed&&Team>0;
        public bool Closed {get;private set;}
        public string Error {get;private set;}
        public int Count {get;private set;}
        public int Team {get;private set;}
        public StrategyMatch Match {get;private set;}
        public bool Ready=>SeatReady(Team);
        public bool SeatReady(int team)=>team>0&&team<=Count&&(readyMask&(1<<team))!=0;
        public bool CanStart=>IsHost&&!Closed&&Match==null&&Count>=2&&readyMask==(2<<Count)-2;
        public event Action<StrategyUnit> Recruited;

        readonly List<Link> links=new();
        Socket listener;
        // Seat bits 1..4 are unchanged. New hosts advertise the optional ready
        // extension so legacy peers still receive only unit kinds they understand.
        const byte TierFlag=1,MedicFlag=32,RepairFlag=64,ExtendedReady=128;
        // Ready has no seat mask. These bits advertise optional Seats fields in order.
        const byte EconomyReady=2,TurretReady=4,TierSightReady=8,BaseHealthReady=16;
        // The host simulates recovery. Keep the one-byte health field readable as
        // true by previous clients (1 = flat, 2 = tiered, 3 = auto repair, 4 = priority, 5 = standby, 6 = service nearby units).
        const byte TieredRecovery=2,BaseRepairs=3,PriorityRepairs=4,StandbyRepairs=5,StandbyUnitRepairs=6,MedicStandby=7,BaseDispatch=8,AttackOrders=9,QueuedOrders=10,PatrolOrders=11,PositionOrders=12,EscortOrders=13,RallyPointOrders=14,RallyLeaderOrders=15,AttackRallyOrders=16,RallyRouteOrders=17,RallyAttackMoveOrders=18,RallyPatrolOrders=19,RallyHoldOrders=20,CancelLastRallyOrders=21,CancelLastUnitOrders=22,ClearUnitQueueOrders=23,ClearRallyQueueOrders=24,CancelWaypointOrders=25;
        public bool SupportsCancelWaypoint {get;private set;}
        const byte FortificationOrders=26,WeatherRules=27,StrikeRules=28,GroupUpgradeOrders=29,GroupUpgradeCancelOrders=30,UpgradeQueueOrders=31,MaximumUpgradeOrders=32;
        const byte EvacuationOrders=33,ClearUpgradeQueueOrders=34,AdvanceProductionOrders=35,SkipTierWaitOrders=36;
        const byte AutoUpgradeProductionOrders=37,AutoUpgradeTransferOrders=38,AutoProductionOrders=39,ProductionCycleOrders=40;
        public bool SupportsAutoProduction {get;private set;}
        public bool SupportsProductionCycle {get;private set;}
        const byte ReorderCycleOrders=41;
        const byte QuantityOrders=42;
        const byte PauseCycleOrders=43;
        public bool SupportsAutoPause {get;private set;}
        public bool SupportsAutoQuantity {get;private set;}
        public bool SupportsCycleReorder {get;private set;}
        bool skipTierWaitOrders,autoUpgradeProductionOrders,autoUpgradeTransferOrders;
        bool advanceProductionOrders;
        bool clearUpgradeQueueOrders;
        public bool SupportsAutoEvacuation {get;private set;}
        bool groupUpgradeOrders,groupUpgradeCancelOrders,upgradeQueueOrders,maximumUpgradeOrders;
        bool fortifications,weatherRules,strikeRules;
        public bool SupportsClearRallyQueue {get;private set;}
        public bool SupportsClearUnitQueue {get;private set;}
        public bool SupportsCancelLastUnitOrder {get;private set;}
        public bool SupportsCancelLastRally {get;private set;}
        public bool SupportsRallyHold {get;private set;}
        public bool SupportsRallyPatrol {get;private set;}
        public bool SupportsRallyAttackMove {get;private set;}
        public bool SupportsRallyRoute {get;private set;}
        public bool SupportsAttackRally {get;private set;}
        public bool SupportsRallyLeader {get;private set;}
        public bool SupportsRallyPoint {get;private set;}
        public bool SupportsEscort {get;private set;}
        public bool SupportsHoldPosition {get;private set;}
        public bool SupportsPatrol {get;private set;}
        public bool SupportsOrderQueue {get;private set;}
        public bool SupportsAttackMove {get;private set;}
        bool tierEconomy,turretsEnabled,tierSight,baseHealth,tierRecovery,baseRepairs,priorityRepairs,standbyRepairs,standbyUnitRepairs,medicStandby,baseDispatch;
        int readyMask,previousTick=-1;
        bool extendedReady,repairsEnabled,medicsEnabled,tiersEnabled;
        bool changed;
        string notice;
        public string TakeNotice(){var s=notice;notice=null;return s;}

        SurvivalLan(){}
        public static string[] LocalAddresses()
        {
            var ips=new List<string>();
            try
            {
                foreach(var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if(card.OperationalStatus!=OperationalStatus.Up||card.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                    foreach(var addr in card.GetIPProperties().UnicastAddresses)
                    {
                        var ip=addr.Address;
                        if(ip.AddressFamily!=AddressFamily.InterNetwork||IPAddress.IsLoopback(ip))continue;
                        var s=ip.ToString();
                        if(!ips.Contains(s))ips.Add(s);
                    }
                }
            }
            catch(Exception){ /* Some Unity platforms cannot enumerate adapters. */ }
            if(ips.Count==0)ips.Add("127.0.0.1");
            return ips.ToArray();
        }
        public static string LocalAddress()=>LocalAddresses()[0];
        static Socket Tcp()=>new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);
        public static SurvivalLan Host(int port=Port)
        {
            var room=new SurvivalLan{IsHost=true,Team=1,Count=1,readyMask=2};
            try
            {
                var socket=room.listener=Tcp();
                socket.ExclusiveAddressUse=true;
                // Port zero is reserved for isolated loopback verification.
                socket.Bind(new IPEndPoint(port==0?IPAddress.Loopback:IPAddress.Any,port));
                socket.Listen(4);
                socket.Blocking=false;
                room.BoundPort=((IPEndPoint)socket.LocalEndPoint).Port;
            }
            catch(Exception){room.Fail($"방을 열 수 없습니다. TCP 포트 {port} 사용 여부를 확인하세요.");}
            return room;
        }
        public static SurvivalLan Join(string ip,int port=Port)
        {
            var room=new SurvivalLan{BoundPort=port};
            try
            {
                if(!IPAddress.TryParse(ip,out var address)||address.AddressFamily!=AddressFamily.InterNetwork||
                   address.ToString()!=ip||address.Equals(IPAddress.Any))
                {
                    room.Fail("호스트의 IPv4 주소를 확인하세요.");
                    return room;
                }
                var host=new Link(Tcp(),MaxFrame);
                room.links.Add(host);
                host.connecting=host.socket.BeginConnect(address,port,null,null);
            }
            catch(Exception){room.Fail("호스트의 IP 주소와 방 상태를 확인하세요.");}
            return room;
        }
        public void SetReady(bool yes)
        {
            if(!IsHost&&Connected&&Match==null)Submit(Frame(Packet.Ready,w=>{
                w.Write(yes);
                if(extendedReady)
                {
                    w.Write((byte)(RepairFlag|MedicFlag|TierFlag|EconomyReady|TurretReady|TierSightReady|BaseHealthReady|ExtendedReady));
                    // A legacy reader sees a nonzero Boolean for fire data.
                    w.Write((byte)255); // Fire routes, infantry cover, cover HP, forest, weather, strikes, timers, automatic steps.
                }
            }));
        }
        public void Start()
        {
            if(!CanStart)return;
            listener.Dispose();
            listener=null;
            for(int i=links.Count-1;i>=0;i--)
                if(links[i].seat==0){links[i].Dispose();links.RemoveAt(i);}
            Match=StrategyMatch.CreateSurvival(Count,1,0);
            Match.ConfigureWeather(weatherRules);
            Match.StrikesEnabled=strikeRules;
            Match.FortificationsEnabled=fortifications;
            Match.RepairsEnabled=repairsEnabled;
            Match.MedicsEnabled=medicsEnabled;
            Match.ConfigureTiers(tiersEnabled,tierEconomy,tierSight,baseHealth);
            Match.TurretsEnabled=turretsEnabled;
            changed=true;
            Pump();
        }
        void Seats()
        {
            Count=1;
            readyMask=2;
            repairsEnabled=medicsEnabled=tiersEnabled=tierEconomy=turretsEnabled=tierSight=baseHealth=true;
            foreach(var link in links)
            {
                if(link.seat==0)continue;
                link.seat=++Count;
                repairsEnabled&=link.supportsRepairs;
                medicsEnabled&=link.supportsMedics;
                tiersEnabled&=link.supportsTiers;
                tierEconomy&=link.supportsTierEconomy;
                turretsEnabled&=link.supportsTurrets;
                tierSight&=link.supportsTierSight;
                baseHealth&=link.supportsBaseHealth;
                if(link.ready)readyMask|=1<<Count;
            }
            turretsEnabled&=tiersEnabled&&tierEconomy;
            tierSight&=turretsEnabled;
            baseHealth&=tierSight;
            fortifications=baseHealth&&repairsEnabled&&links.TrueForAll(l=>l.seat==0||l.supportsCover);
            weatherRules=fortifications&&links.TrueForAll(l=>l.seat==0||l.supportsWeather);
            strikeRules=weatherRules&&links.TrueForAll(l=>l.seat==0||l.supportsStrikes);
            foreach(var link in links)
                if(link.seat>0)link.Enqueue(Frame(Packet.Seats,w=>{
                    w.Write(Protocol);
                    w.Write((byte)link.seat);
                    w.Write((byte)Count);
                    w.Write((byte)(readyMask|ExtendedReady|(repairsEnabled?RepairFlag:0)|(medicsEnabled?MedicFlag:0)|(tiersEnabled?TierFlag:0)));
                    if(tiersEnabled&&tierEconomy)w.Write(true);
                    if(turretsEnabled)w.Write(true);
                    if(tierSight)w.Write(true);
                    if(baseHealth)w.Write(strikeRules?PauseCycleOrders:weatherRules?WeatherRules:fortifications?FortificationOrders:repairsEnabled?CancelWaypointOrders:TieredRecovery);
                }));
        }
        void Lost(Link link)
        {
            link.Dispose();
            links.Remove(link);
            if(!IsHost)
            {
                if(Match?.Finished==true)Dispose();
                else Fail(Connected?"호스트와 연결이 끊겼습니다.":"방에 연결할 수 없습니다. IP 주소와 빈자리를 확인하세요.");
                return;
            }
            if(link.seat==0)return;
            if(Match==null){Seats();return;}
            if(!Match.Finished&&!Match.Eliminated(link.seat))
            {
                Match.Forfeit(link.seat);
                changed=true;
                notice=$"플레이어 {link.seat}의 연결이 끊겨 탈락했습니다.";
            }
        }
        public void Pump()
        {
            if(Closed)return;
            #if !SURVIVAL_SERVER
            if(Internet){PumpInternet();return;}
            #endif
            if(listener!=null)
            {
                try
                {
                    for(int i=0;i<4&&listener.Poll(0,SelectMode.SelectRead);i++)
                    {
                        var client=listener.Accept();
                        if(links.Count>=3){client.Dispose();continue;}
                        var link=new Link(client,8192);
                        link.Open();
                        links.Add(link);
                    }
                }
                catch(SocketException e)when(e.SocketErrorCode==SocketError.WouldBlock){}
                catch(SocketException){Fail("대기실 연결을 열 수 없습니다.");return;}
            }
            for(int i=links.Count-1;i>=0;i--)
            {
                var link=links[i];
                try
                {
                    if(Now-link.received>(link.seat==0?12:45))throw new IOException();
                    if(link.connecting!=null)
                    {
                        if(!link.connecting.IsCompleted)continue;
                        link.socket.EndConnect(link.connecting);
                        link.connecting=null;
                        link.Open();
                        link.Enqueue(Frame(Packet.Hello,w=>w.Write(Protocol)));
                    }
                    link.Read(this);
                }
                catch(Exception e)when(WireError(e)){Lost(link);}
            }
            bool update=IsHost&&Match!=null&&(changed||Match.Ticks-previousTick>=2||
                Match.Finished&&Match.Ticks!=previousTick);
            if(update){changed=false;previousTick=Match.Ticks;}
            for(int i=links.Count-1;i>=0;i--)
            {
                var link=links[i];
                if(link.connecting!=null)continue;
                try
                {
                    if(update)link.Enqueue(Frame(Packet.World,w=>Match.WriteWorld(w,link.seat,link.supportsCrashes,link.supportsFireRoutes,link.supportsFortHP,link.supportsForest,link.supportsUpgradeTimers,link.supportsAutoUpgrades)));
                    else if(link.seat!=0&&Now-link.sent>3)link.Enqueue(Frame(Packet.Ping));
                    link.Flush();
                }
                catch(Exception e)when(WireError(e)){Lost(link);}
            }
        }
        static bool WireError(Exception e)=>e is SocketException or IOException or InvalidDataException or ObjectDisposedException;
        void Handle(Link link,Packet type,BinaryReader reader)
        {
            if(type==Packet.Ping&&link.seat>0)return;
            if(IsHost)
            {
                if(type==Packet.Hello&&link.seat==0&&Match==null)
                {
                    Require(reader.ReadInt32()==Protocol);
                    link.seat=1;
                    Seats();
                    return;
                }
                Require(link.seat>0);
                if(type==Packet.Ready)
                {
                    bool ready=reader.ReadBoolean();
                    int flags=reader.BaseStream.Position<reader.BaseStream.Length?reader.ReadByte():0;
                    if(Match!=null)return; // Last lobby toggle already in flight.
                    link.ready=ready;
                    link.supportsRepairs=(flags&RepairFlag)!=0;
                    link.supportsMedics=(flags&MedicFlag)!=0;
                    link.supportsTiers=(flags&TierFlag)!=0;
                    link.supportsTierEconomy=(flags&EconomyReady)!=0;
                    link.supportsTurrets=(flags&TurretReady)!=0;
                    link.supportsTierSight=(flags&TierSightReady)!=0;
                    link.supportsBaseHealth=(flags&BaseHealthReady)!=0;
                    link.supportsCrashes=(flags&ExtendedReady)!=0;
                    int extra=reader.BaseStream.Position<reader.BaseStream.Length?reader.ReadByte():0;
                    link.supportsFireRoutes=(extra&1)!=0;
                    link.supportsCover=(extra&2)!=0;
                    link.supportsFortHP=(extra&4)!=0;
                    link.supportsForest=(extra&8)!=0;
                    link.supportsWeather=(extra&16)!=0;
                    link.supportsStrikes=(extra&32)!=0;
                    link.supportsUpgradeTimers=(extra&64)!=0;
                    link.supportsAutoUpgrades=(extra&128)!=0;
                    Seats();
                    return;
                }
                if(type==Packet.Command&&Match!=null)
                {
                    HandleCommand(link,reader);
                    return;
                }
            }
            else
            {
                if(type==Packet.Seats&&Match==null)
                {
                    Require(reader.ReadInt32()==Protocol);
                    int seat=reader.ReadByte(),count=reader.ReadByte();
                    Require(seat>=(Internet?1:2)&&seat<=count&&count>=2&&count<=4);
                    Team=seat;
                    Count=count;
                    int flags=reader.ReadByte();
                    extendedReady=(flags&ExtendedReady)!=0;
                    repairsEnabled=(flags&RepairFlag)!=0;
                    medicsEnabled=(flags&MedicFlag)!=0;
                    tiersEnabled=(flags&TierFlag)!=0;
                    tierEconomy=reader.BaseStream.Position<reader.BaseStream.Length&&reader.ReadBoolean();
                    turretsEnabled=tierEconomy&&reader.BaseStream.Position<reader.BaseStream.Length&&reader.ReadBoolean();
                    tierSight=turretsEnabled&&reader.BaseStream.Position<reader.BaseStream.Length&&reader.ReadBoolean();
                    int healthVersion=tierSight&&reader.BaseStream.Position<reader.BaseStream.Length?reader.ReadByte():0;
                    baseHealth=healthVersion>0;
                    tierRecovery=healthVersion>=TieredRecovery;
                    baseRepairs=healthVersion>=BaseRepairs;
                    priorityRepairs=healthVersion>=PriorityRepairs;
                    standbyRepairs=healthVersion>=StandbyRepairs;
                    standbyUnitRepairs=healthVersion>=StandbyUnitRepairs;
                    medicStandby=healthVersion>=MedicStandby;
                    baseDispatch=healthVersion>=BaseDispatch;
                    SupportsCancelWaypoint=healthVersion>=CancelWaypointOrders;
                    fortifications=healthVersion>=FortificationOrders;
                    weatherRules=healthVersion>=WeatherRules;
                    strikeRules=healthVersion>=StrikeRules;
                    groupUpgradeOrders=healthVersion>=GroupUpgradeOrders;
                    groupUpgradeCancelOrders=healthVersion>=GroupUpgradeCancelOrders;
                    upgradeQueueOrders=healthVersion>=UpgradeQueueOrders;
                    maximumUpgradeOrders=healthVersion>=MaximumUpgradeOrders;
                    SupportsAutoEvacuation=healthVersion>=EvacuationOrders;
                    clearUpgradeQueueOrders=healthVersion>=ClearUpgradeQueueOrders;
                    advanceProductionOrders=healthVersion>=AdvanceProductionOrders;
                    skipTierWaitOrders=healthVersion>=SkipTierWaitOrders;
                    autoUpgradeProductionOrders=healthVersion>=AutoUpgradeProductionOrders;
                    autoUpgradeTransferOrders=healthVersion>=AutoUpgradeTransferOrders;
                    SupportsAutoProduction=healthVersion>=AutoProductionOrders;
                    SupportsProductionCycle=healthVersion>=ProductionCycleOrders;
                    SupportsCycleReorder=healthVersion>=ReorderCycleOrders;
                    SupportsAutoQuantity=healthVersion>=QuantityOrders;
                    SupportsAutoPause=healthVersion>=PauseCycleOrders;
                    SupportsClearRallyQueue=healthVersion>=ClearRallyQueueOrders;
                    SupportsClearUnitQueue=healthVersion>=ClearUnitQueueOrders;
                    SupportsCancelLastUnitOrder=healthVersion>=CancelLastUnitOrders;
                    SupportsCancelLastRally=healthVersion>=CancelLastRallyOrders;
                    SupportsRallyHold=healthVersion>=RallyHoldOrders;
                    SupportsRallyPatrol=healthVersion>=RallyPatrolOrders;
                    SupportsRallyAttackMove=healthVersion>=RallyAttackMoveOrders;
                    SupportsRallyRoute=healthVersion>=RallyRouteOrders;
                    SupportsAttackRally=healthVersion>=AttackRallyOrders;
                    SupportsRallyLeader=healthVersion>=RallyLeaderOrders;
                    SupportsRallyPoint=healthVersion>=RallyPointOrders;
                    SupportsEscort=healthVersion>=EscortOrders;
                    SupportsHoldPosition=healthVersion>=PositionOrders;
                    SupportsPatrol=healthVersion>=PatrolOrders;
                    SupportsOrderQueue=healthVersion>=QueuedOrders;
                    SupportsAttackMove=healthVersion>=AttackOrders;
                    readyMask=flags&0x1e;
                    link.seat=1;
                    return;
                }
                Require(Connected);
                if(type==Packet.World)
                {
                    if(Match==null)
                    {
                        Match=StrategyMatch.CreateSurvival(Count,Team,0);
                        Match.UpgradeQueuesEnabled=upgradeQueueOrders;
                        Match.AdvanceProductionEnabled=advanceProductionOrders;
                        Match.SkipTierWaitEnabled=skipTierWaitOrders;
                        Match.AutoUpgradeProductionEnabled=autoUpgradeProductionOrders;
                        Match.AutoUpgradeTransferEnabled=autoUpgradeTransferOrders;
                        Match.ConfigureWeather(weatherRules);
                        Match.StrikesEnabled=strikeRules;
                        Match.FortificationsEnabled=fortifications;
                        Match.RepairsEnabled=repairsEnabled;
                        Match.MedicsEnabled=medicsEnabled;
                        Match.ConfigureTiers(tiersEnabled,tierEconomy,tierSight,baseHealth,tierRecovery,baseRepairs);
                        Match.PriorityRepairsEnabled=Match.BaseRepairsEnabled&&priorityRepairs;
                        Match.StandbyRepairsEnabled=Match.PriorityRepairsEnabled&&standbyRepairs;
                        Match.StandbyUnitRepairsEnabled=Match.StandbyRepairsEnabled&&standbyUnitRepairs;
                        Match.MedicStandbyEnabled=Match.StandbyUnitRepairsEnabled&&Match.MedicsEnabled&&medicStandby;
                        Match.BaseDispatchEnabled=Match.StandbyUnitRepairsEnabled&&baseDispatch;
                        Match.TurretsEnabled=turretsEnabled;
                    }
                    Match.ReadWorld(reader);
                    if(selectId!=0)
                    {
                        var u=Match.Units.Find(unit=>unit.id==selectId&&unit.team==Team);
                        if(u!=null)Recruited?.Invoke(u);
                        selectId=0;
                    }
                    return;
                }
                if(type==Packet.Notice)
                {
                    int size=reader.ReadUInt16();
                    Require(size<=512);
                    notice=System.Text.Encoding.UTF8.GetString(reader.ReadBytes(size));
                    return;
                }
                if(type==Packet.Select){selectId=reader.ReadInt32();RecruitSite=reader.ReadInt32();return;}
            }
            throw new InvalidDataException();
        }
        int selectId;
        public int RecruitSite {get;private set;}
        void Submit(byte[] packet)
        {
            if(!Connected||IsHost)return;
            try{links[0].Enqueue(packet);}
            catch(InvalidDataException){Fail("명령을 전송할 수 없어 연결을 종료했습니다.");}
        }
        void Fail(string message){Error=message;Dispose();}
        public void Dispose()
        {
            Closed=true;
            #if !SURVIVAL_SERVER
            web?.Dispose();
            #endif
            listener?.Dispose();
            listener=null;
            foreach(var link in links)link.Dispose();
            links.Clear();
        }
    }
}
