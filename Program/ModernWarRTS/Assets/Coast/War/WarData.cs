using System;
using System.Collections.Generic;

namespace Coast
{
    [Serializable] public class WarCommand
    {
        public string Op,Text;
        public int A,B,C,Column;
        public int[] Ids,Via;
    }

    [Serializable] public class WarBuilding
    {
        public int Id,Kind,Level,X,Y,Rotation,Priority;
        public WarBuilding Copy() => (WarBuilding)MemberwiseClone();
    }

    [Serializable] public class WarUnit
    {
        public int Id,Kind,XP,Slot=-1,Order,Health=100;
        public bool Guard;
        public long Ready;
        public WarUnit Copy() => (WarUnit)MemberwiseClone();
    }

    [Serializable] public class WarJob
    {
        public int Id,Building,Kind,Price,Ticket,Level;
        public int RefillColumn; // 1-based. Zero belongs to the player's regular queue.
        public long Start,End,Remaining;
        public bool Build;
        internal WarJob Copy()=>(WarJob)MemberwiseClone();
    }

    // A waypoint owns the leg leading into it, in outbound order. Returning
    // columns traverse the same legs in reverse without mutating the route.
    public enum WarLeg { Road, Bridge, Transport, Fleet, Air, Landing }
    [Serializable] public class WarPoint
    {
        public float X,Y;
        public WarLeg Mode;
        public WarPoint(){}
        public WarPoint(float x,float y,WarLeg mode=WarLeg.Road){X=x;Y=y;Mode=mode;}
    }

    [Serializable] public class WarRun
    {
        public int Mission,Site=-1,Target=-1,Partner=-1,Phase,Day,Original,Deployed,Pay,Bonus,Merit,Loss,Ticket;
        public bool National,Capture,Auto,Practice,Won,Ready,Returning,Encounter,Ambush,Safe,Retreat,Early;
        public long Start,End,Last,Duration,CompletedLeg;
        public long ExposedUntil;
        public int Junction,Support,Leg;
        public int HomeOnReturn=-1;
        public long HomeCallId;
        public int HomeRaider;
        public bool HomeWaiting,HomeFighting;
        // A standing order applies to future alarms. This flag belongs only
        // to the interrupted sortie, even if the preference changes later.
        public bool ResumeAfterDefense,Redeployed;
        // Dead is the full casualty ledger. A filled vacancy is spent even
        // when its replacement later dies in a different battle.
        public int[] RefilledLossIds;
        public string RefillNotice;
        // Job IDs become unit IDs at completion. Keep them reserved until
        // every production line has delivered its part of this column.
        public int[] RefillJobIds,RefillReserveIds;
        public bool WaitingRefill=>RefillJobIds is {Length:>0};
        public int[] Via;
        // Columns share an objective while keeping their own route and roster.
        public bool Joint,WaitingAssault,JoinedAssault,AssaultOver;
        public int LeadColumn=-1,DispatchIndex;
        public long NpcAssaultId;
        // Zero means free. Seat 0 is a real opponent, so store seat + 1.
        public int ContactWith,ContactColumn;
        public bool ContactDefender,ContactReturn;
        public long ContactEnd,ClearUntil;
        public WarRecord CompletedSortie;
        // Identify the exact NPC encounter independently of personal raid/duel locks.
        public long AidStart;
        // The NPC order survives marching, temporary contacts and deployment.
        public long CallId;
        public bool WaitingForNpc;
        public int AidSeat,AidColumn;
        public bool AidOwn;
        public bool AidDefender,AidContact,AidDetour,ContactFleet;
        public int AidAlly,ContactDomain;
        public long AidPausedAt;
        public float X,Y;
        public string Message;
        public List<WarPoint> Path=new();
        public List<WarPoint> Fleet=new();
        public int FleetLeg;
        public float FleetX,FleetY;
        internal WarRun MarchView()=>(WarRun)MemberwiseClone();
        public List<WarUnit> Squad=new(), Dead=new(), Guards=new();
        public List<WarBuilding> Defenses=new();
        public WarCombat Battle;
    }

    [Serializable] public partial class WarCompany
    {
        public WarRecord Sortie,Defense;
        // Freeze the defended layout at departure, separately from the last replay.
        public WarRecord HomePlan;
        // Only active while the original route is paused for a diversion.
        public WarRun Suspended;
        public int Seat,Gold=1200,Rep,Stage,Serial,Trained,Tickets,Built,Day,Bonuses,CapitalDay=-1,FortDay=-1,Sorties;
        public string Name,Log;
        public long Joined,LastContract;
        public long LastAssaultId;
        public long[] DeclinedCalls=new long[32];
        public int CatchupGold;
        public bool Retaken,SeaWin,Auto;
        public bool AutoHomeSupport,AutoHomeRecall;
        public List<WarUnit> Units=new(), Formation=new();
        public List<WarBuilding> Buildings=new();
        public List<WarJob> Jobs=new();
        internal WarCompany PreviewTraining()
        {
            var plan=(WarCompany)MemberwiseClone();
            plan.Jobs=Jobs.ConvertAll(job=>job.Copy());
            return plan;
        }
        public List<WarBuilding> Blueprint=new();
        public List<string> History=new();
        public WarRun Run;
        public int Next()=>Seat*100000+(++Serial);
        public int Level(int kind)=>Buildings.Find(b=>b.Kind==kind)?.Level??0;
        public int Capacity=>8+Level(5)*8;
        public int Count=>Units.Count+Jobs.FindAll(j=>!j.Build).Count;
    }

    // These are deployed units in dispatch order, with wave-local IDs. Neither
    // the reserve roster nor the company's private unit IDs belong in a replay.
    [Serializable] public class WarAidWave
    {
        public int Seat,Tick,Column;
        public bool Defender,Npc,Assault;
        public List<WarUnit> Units=new();
    }

    [Serializable] public class WarRecord
    {
        public long Start;
        public int Mission,Site,RetreatAt=-1,Ticks,InfantryUntil,FieldCell;
        // Bit 0 and bit 1 describe the actual approach of each marching army.
        public int ForestSides;
        // Public NPC markers have eight local unit IDs per side. The chart
        // must not animate continuous gunfire from a battery behind a ridge.
        public int RecentShots;
        internal const int Counterfire=1<<16;
        internal static int ShotBit(int id,bool defender)=>id>=1&&id<=8?1<<((defender?8:0)+id-1):0;
        public bool Auto,Defender;
        public List<WarUnit> Squad,Guards;
        public List<WarBuilding> Defenses;
        public List<WarAidWave> Aid=new();

        public WarRun Replay()
        {
            var r=new WarRun{Mission=Mission,Site=Site,Squad=Squad,Guards=Guards,Defenses=Defenses,Phase=2};
            r.Battle=WarCombat.Start(r,Defenses,Guards,FieldCell);
            if(ForestSides!=0&&r.Battle.FieldClash)
                foreach(var a in r.Battle.Actors)
                    a.ForestApproach=a.Domain==0&&(ForestSides&(a.Enemy?2:1))!=0;
            r.Battle.AutoRetreat=Auto;
            AdvanceTo(r.Battle,0);
            return r;
        }

        public void Watch(WarCombat battle,int tick)
        {
            if(Ticks>0)tick=Math.Min(tick,Ticks);
            AdvanceTo(battle,tick);
        }

        // Arrivals happen *after* the completed tick. An observer seeking
        // exactly to that tick sees the new units, including simultaneous waves.
        public void AdvanceTo(WarCombat battle,int tick)
        {
            battle.InfantryUntil=InfantryUntil;
            while(!battle.Done)
            {
                while(Aid!=null&&battle.AidCount<Aid.Count&&Aid[battle.AidCount].Tick<=battle.Ticks)
                    battle.AddSupport(Aid[battle.AidCount]);
                if(battle.Ticks>=tick)return;
                if(RetreatAt>=0&&battle.Ticks>=RetreatAt)battle.Retreat=true;
                battle.Step();
            }
        }
    }

    public static class WarData
    {
        public static readonly string[] Countries={"아르카디아 연방","발칸 제국","노바 공화국"};
        public static readonly string[] Buildings={"지휘소","병영","군수공장","해군기지","공군기지","생활관","보급창","야전병원","정비소","발전소","레이더","방벽","정문","포탑","박격포","방공포","해안포"};
        public static readonly string[] Units={"보병","전차","자주포","전함","수송선","전투기","폭격기","수송기","공병","대전차 보병","장갑차","중전차","고속정","방공함","정찰 무인기","공격헬기"};
        public static readonly string[] Missions={"첫 보급로 호위","풍차 초소 점령","돌다리 탈환","서부 중계소 방어","연안 항로 호위","해협 초소 상륙","청람항 탈환","고립 고원 공수","요새 습격","방어 모의전","후방 경비","후방 지원","수도 공략","적 기지 습격","매복 돌파"};
        public static readonly string[] Orders={"전진","고수","호위","점령 우선","정문 돌파","포대 제압","전력 차단","지휘소","방공 제압 후"};
        public static readonly int[] Prices={80,240,280,620,260,420,540,360,140,180,200,420,220,520,160,460};
        public static readonly int[] Seconds={60,240,360,1800,600,960,1440,720,120,180,180,600,480,1440,240,1080};
        public static readonly int[] Facility={1,2,2,3,3,4,4,4,1,1,2,2,3,3,4,4};
        public static readonly int[] Cost={0,200,600,1500,2400,240,300,360,400,300,450,20,80,300,360,400,500};
        public static readonly int[] Reward={300,400,660,500,760,820,900,1050,1000,0,180,0,2000,1000,0};
        public static int Level(int k)=>k<8?1:2+(k%2);
        public static int Domain(int k)=>k==3||k==4||k==12||k==13?1:k>=5&&k<=7||k>=14?2:0;
        public static int Price(int kind,int level)=>kind==0?(level-1)*800:Cost[kind]*(level==3?2:1);
        public static int Power(int k)=>k==13?2:k==14||k==15?3:k==16?4:0;
        public static int Width(WarBuilding b)=>b.Rotation%2==0?Wide(b.Kind):Deep(b.Kind);
        public static int Height(WarBuilding b)=>b.Rotation%2!=0?Wide(b.Kind):Deep(b.Kind);
        static int Wide(int k)=>k==0||k==2?3:k==4?4:k==11?1:2;
        static int Deep(int k)=>k==0?3:k==11||k==12?1:2;
        public static int BuildTime(int k,int l)
        {
            if(k==11||k==12)return 0;
            if(k==0)return l==2?7200:43200;
            if(l==1)return k==1?15:k==2?240:k==3?21600:k==4?28800:k==5?600:1800;
            if(k<=2)return l==2?7200:28800;
            if(k<=4)return l==2?21600:43200;
            if(k<=10)return l==2?3600:14400;
            return l==2?7200:21600;
        }
    }
}
