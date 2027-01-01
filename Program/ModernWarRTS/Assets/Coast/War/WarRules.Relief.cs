using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        // A commander can simultaneously have a sortie and a home defense.
        // Their timestamps and command roles identify two distinct battles.
        public static long ReliefStart(WarCompany c,bool home)
        {
            if(home)return c?.Defense?.Start??0;
            var r=c?.ActiveRun;
            if(r==null||r.Phase!=2)return 0;
            return r.AidStart>0?r.AidStart:c.ActiveSortie?.Start??0;
        }

        public static bool OurRelief(WarCompany c,bool home,WarExpedition e)
        {
            if(e.ReliefStart<=0||e.ReliefHome!=home||e.ReliefStart!=ReliefStart(c,home))return false;
            if(e.JointAttack&&(e.AssaultWaiting||c.ActiveRun is not {ContactWith:0,AidStart:0}||
                !OurNpcAssault(c,c.CurrentColumn,e)))return false;
            if(e.ReliefFor==c.Seat)return home||e.ReliefColumn==c.CurrentColumn;
            return !home&&c.ActiveRun.Partner==e.ReliefFor&&!Duel(c,c.ActiveRun);
        }

        public static string ReliefError(WarFront w,WarCompany c,bool home)
        {
            if(home&&HomeRaid(w,c)!=null)return HomeSupportError(w,c);
            if(ReliefStart(c,home)<=0||w.Finished)return "진행 중인 전투가 없습니다.";
            if(home)
            {
                if(c.Defense.Ticks!=0||w.Seats[c.Seat].Defending<0)return "기지 방어전이 끝났습니다.";
            }
            else
            {
                var r=c.ActiveRun;
                if(r.JoinedAssault)return "합동 공격의 선발대에서 지원을 요청하세요.";
                if(r.ContactWith!=0||r.AidContact)return "조우전에서는 근처 자국 부대가 자동으로 지원합니다.";
                if(r.Practice)return "모의전에서는 요청할 수 없습니다.";
                if(r.Battle==null||r.Battle.Done||r.Retreat||r.Battle.Retreat)return "교전 종료 또는 철수 중입니다.";
            }
            foreach(var column in w.Expeditions)
                if(OurRelief(c,home,column))return "이미 지원을 요청했습니다.";
            int mission=home?13:c.ActiveRun.Battle.Mission;
            return w.HasRelief(c.Seat,mission)?null:"출동 가능한 자국 용병단이 없습니다.";
        }

        static string RequestNpc(WarFront w,WarCompany c,WarCommand cmd)
        {
            if(cmd.A!=0&&cmd.A!=1)return "지원할 전투를 확인하세요.";
            bool home=cmd.A==1;
            long start=ReliefStart(c,home);
            if(start<=0||cmd.Text!=start.ToString())return "요청한 전투가 종료되었습니다.";
            if(home&&HomeRaid(w,c) is {Phase:1,ContactWith:0} siege&&siege.Start==start)
                return HomeSupportError(w,c)??w.CallHomeSupport(siege);
            var error=ReliefError(w,c,home);
            if(error!=null)return error;
            if(!home&&AssaultOrder(c,cmd.Column)==c.ActiveRun)
                return RequestNpcAssault(w,c,new WarCommand{Column=cmd.Column,Text=NpcAssaultKey(c,cmd.Column)});
            var main=home?w.Player(w.Seats[c.Seat].Defending):c;
            int slot=home?main?.RaidingColumn(c.Seat)??0:c.CurrentColumn;
            var r=main?.RunAt(slot);
            if(r==null||r.Phase!=2||r.Battle==null||r.Battle.Done||r.Battle.Retreat||
               home&&(r.Target!=c.Seat||main.SortieAt(slot)?.Start!=start))return "현재 지원할 수 없는 전투입니다.";
            var defender=home||r.AidDefender||Duel(c,r)&&!r.Capture;
            var goal=new WarPoint(r.X,r.Y);
            return w.DispatchRelief(c,r,goal,start,home,defender);
        }

    }

    public sealed partial class WarFront
    {
        const int ReliefCost=20;
        const int TickMs=1000/WarCombat.Hz;

        static int ReliefKind(WarSeat s,int mission)
        {
            if(mission==4)return s.Orders>=4?12:-1;
            if(mission==7)return s.Orders>=5?5:-1;
            if((mission==5||mission==6)&&s.Orders>=4)return 3;
            if(s.Orders>=5&&s.Id%4==0)return 5;
            return s.Orders<2?0:s.Id%3==0?2:1;
        }

        static bool AbleToHelp(WarSeat s,int mission)=>AvailableAi(s)&&s.Strength>=2&&
            s.Treasury>=ReliefCost&&WarCombat.CanSupport(mission,ReliefKind(s,mission));

        internal bool HasRelief(int seat,int mission)
        {
            int first=Seats[seat].Nation*32;
            for(int i=first;i<first+32;i++)
                if(AbleToHelp(Seats[i],mission))return true;
            return false;
        }

        WarSeat NearestRelief(int first,int mission,WarPoint goal,out double nearest,out int available)
        {
            WarSeat npc=null;
            nearest=double.MaxValue;
            available=0;
            for(int i=first;i<first+32;i++)
            {
                var s=Seats[i];
                if(!AvailableAi(s))continue;
                available++;
                if(!AbleToHelp(s,mission))continue;
                double dx=s.X-goal.X,dy=s.Y-goal.Y,d=dx*dx+dy*dy;
                if(d>=nearest)continue;
                nearest=d;npc=s;
            }
            return npc;
        }

        void LaunchRelief(WarSeat npc,WarExpedition e)
        {
            npc.Treasury-=ReliefCost;npc.Strength-=e.Count;npc.Mission=e.Mission;
            Expeditions.Add(e);
            Schedule(e,Now+e.Travel);
        }

        internal string DispatchRelief(WarCompany company,WarRun r,WarPoint goal,long start,bool home,bool defender,bool joint=false)
        {
            int first=Seats[company.Seat].Nation*32;
            int mission=joint?WarCombat.ObjectiveType(r):r.Battle.Mission;
            long deadline=r.Phase==2?r.Last+(r.Battle.Limit*WarCombat.Hz-r.Battle.Ticks)*TickMs:End-180000;
            // Distances are ranked before rounding the ETA to a combat tick.
            // Seat order breaks ties; each dispatch immediately locks its sender.
            for(int sent=0;sent<2;sent++)
            {
                var npc=NearestRelief(first,mission,goal,out double nearest,out _);
                if(npc==null)break;
                int kind=ReliefKind(npc,mission);
                var e=new WarExpedition{
                    Seat=npc.Id,Mission=r.Encounter?14:r.Mission,Kind=kind,Count=Math.Min(2,npc.Strength-1),
                    Start=Now,ReliefStart=start,ReliefFor=company.Seat,ReliefColumn=home?0:company.CurrentColumn,ReliefHome=home,
                    ReliefDefender=defender,ReliefSecond=kind==5?5:WarData.Domain(kind)==1?12:0,
                    JointAttack=joint,NpcAssaultId=joint?r.NpcAssaultId:0,
                    Site=joint?r.Site:-1,Target=joint?r.Target:-1,
                    Path=joint?WarRules.NpcAssaultRoute(this,npc,r,kind):new List<WarPoint>{new WarPoint(npc.X,npc.Y),goal}
                };
                e.Travel=joint?NpcAssaultTravel(r,e):WarRules.MarchTimeMultiplier*(3000L+TickMs*Math.Min(6*WarCombat.Hz,
                    (int)Math.Ceiling(Math.Sqrt(nearest)*WarCombat.Hz/(10*MapScale))));
                if(Now+e.Travel>=deadline)
                {
                    if(sent==0)return "전투 제한 시간 내에 도착할 수 없습니다.";
                    break;
                }
                LaunchRelief(npc,e);
            }
            return null;
        }

        static WarAidWave ReliefWave(WarExpedition e,int tick)
        {
            var wave=new WarAidWave{Seat=e.Seat,Tick=tick,Defender=e.ReliefDefender,Npc=true};
            for(int i=0;i<e.Count;i++)
                wave.Units.Add(new WarUnit{Id=i+1,Kind=i==0?e.Kind:e.ReliefSecond});
            return wave;
        }

        void ArriveRelief(WarExpedition e)
        {
            if(e.JointAttack&&(e.Phase==0||e.AssaultWaiting))
            {
                if(!StageNpcAssault(e))return;
                e.Phase=0;
            }
            var caller=Player(e.ReliefFor);
            var commander=e.ReliefHome?Player(Seats[e.ReliefFor].Defending):caller;
            int slot=e.ReliefHome?commander?.RaidingColumn(e.ReliefFor)??0:e.ReliefColumn;
            using var scope=commander?.UseColumn(slot);
            var r=commander?.ActiveRun;
            if(e.Phase!=0||r?.Phase!=2||r.Battle==null||r.Battle.Done||r.Battle.Retreat||
               WarRules.ReliefStart(caller,e.ReliefHome)!=e.ReliefStart||
               e.ReliefHome&&(r.Target!=e.ReliefFor||commander.ActiveSortie?.Start!=e.ReliefStart))
            {
                RecallColumn(e,null,Now);
                return;
            }
            var battle=r.Battle;
            var wave=ReliefWave(e,battle.Ticks);
            if(r.AidStart>0)
            {
                // The player is already fighting inside a public NPC operation.
                // Its shared record and projected finish are authoritative.
                var force=Expeditions.Find(x=>x.Seat==r.AidSeat&&x.Record?.Start==r.AidStart&&x.Phase==1);
                if(force?.Battle==null){RecallColumn(e,null,Now);return;}
                JoinAid(force,wave);
            }
            else
            {
                // A co-op operation, duel or base raid has multiple private
                // recordings, but only one authoritative combat instance.
                void RecordWave(WarRecord record)
                {
                    if(record?.Start==e.ReliefStart)(record.Aid??=new List<WarAidWave>()).Add(wave);
                }
                RecordWave(commander.ActiveSortie);
                if(r.Partner>=0)RecordWave(Player(r.Partner)?.Sortie);
                if(r.Target>=0)RecordWave(Player(r.Target)?.Defense);
                battle.AddSupport(wave);
            }
            e.Phase=1;e.Start=Now;
            // Normal settlement releases the column. This upper bound also
            // prevents orphaned columns from occupying their home indefinitely.
            Schedule(e,Now+(battle.Limit*WarCombat.Hz-battle.Ticks+1)*TickMs);
        }

        internal void FinishRelief(WarCompany c,long at)
        {
            var r=c.ActiveRun;
            var home=r.AidStart==0&&r.Target>=0?Player(r.Target):null;
            var partner=r.Partner>=0?Player(r.Partner):null;
            foreach(var e in Expeditions)
            {
                if(e.ReliefStart<=0||e.Phase==2)continue;
                if(WarRules.OurRelief(c,false,e)||partner!=null&&WarRules.OurRelief(partner,false,e)||
                   home!=null&&WarRules.OurRelief(home,true,e))
                    RecallColumn(e,r.Battle,at);
            }
        }

        void RecallColumn(WarExpedition e,WarCombat b,long at,int fallen=0)
        {
            if(e.Phase==0)e.CutShort(at);
            else if(!e.AssaultWaiting)
            {
                if(b!=null)
                {
                    e.Won=b.Win!=e.ReliefDefender;
                    for(int i=0;i<e.Count;i++)
                        if(b.SupportHealth(e.Seat,i)<=0)fallen|=1<<i;
                }
                if((fallen&1)!=0&&e.Count==2)e.Kind=e.ReliefSecond;
                int losses=0;
                for(int i=0;i<e.Count;i++)if((fallen&(1<<i))!=0)losses++;
                e.Losses+=losses;
                e.Count-=losses;
            }
            e.AssaultWaiting=false;
            e.Start=at;e.Phase=2;
            Schedule(e,at+(e.Count>0?e.Travel:5000));
        }
    }
}
