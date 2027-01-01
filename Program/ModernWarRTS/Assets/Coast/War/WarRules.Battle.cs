using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast
{
    public static partial class WarRules
    {
        static WarCompany Mate(WarFront w,WarCompany c,WarRun r)
        {
            if(r.Partner<0)return null;
            var other=w.Player(r.Partner);
            return other?.Run!=null&&other.Run.Partner==c.Seat&&other.Run.Phase<=2?other:null;
        }
        static string Fight(WarFront w,WarCompany c,WarCommand cmd)
        {
            var r=c.ActiveRun;
            if(r==null||r.Phase!=1||r.Ready||r.WaitingAssault||w.Now>=w.End-180000)return "전투를 시작할 수 없습니다.";
            if(cmd.Ids==null||cmd.Ids.Length!=r.Squad.Count*2)return "진형을 다시 확인하세요.";
            var copy=r.Squad.Select(x=>x.Copy()).ToList();
            for(int i=0;i<copy.Count;i++)
            {
                int slot=cmd.Ids[2*i],order=cmd.Ids[2*i+1];
                if(slot< -1||slot>23||order<0||order>8)return "배치와 명령을 확인하세요.";
                copy[i].Slot=slot;copy[i].Order=order;
            }
            var old=r.Squad;r.Squad=copy;
            var err=ValidateAssault(c,r.Encounter?new WarRun{Mission=14,Squad=copy}:r);
            if(err!=null){r.Squad=old;return err;}
            c.Formation=copy.Where(u=>u.Slot>=0).Select(x=>x.Copy()).ToList();
            r.Auto=cmd.A==1;c.Auto=cmd.B==1;
            return Begin(w,c,r);
        }

        static string Begin(WarFront w,WarCompany c,WarRun r)
        {
            r.Ready=true;
            var other=Mate(w,c,r);
            if(r.Partner>=0&&(other==null||!other.Run.Ready))return null;
            if(other!=null&&w.Sites.Count>r.Site&&r.Site>=0&&w.Sites[r.Site].Attacker!=c.Seat)
                return Begin(w,other,other.Run);
            var together=new WarRun{Mission=r.Encounter?14:r.Mission,Site=r.Site,Partner=r.Partner,Squad=new List<WarUnit>(r.Squad)};
            bool duel=Duel(c,r);
            if(other!=null&&!duel)
            {
                together.Squad.AddRange(other.Run.Squad);
                string error=WarCombat.Validate(together);
                if(error!=null){r.Ready=other.Run.Ready=false;return error;}
            }
            var guards=duel?other.Run.Squad.Where(u=>u.Slot>=0).ToList():r.Guards;
            var battle=WarCombat.Start(together,r.Defenses,guards,r.Practice?0:WarCover.Battlefield(r.X,r.Y));
            battle.AutoRetreat=r.Auto&&other==null;
            WarRecord Snapshot(bool defender)=>new WarRecord{
                Start=w.Now,Mission=together.Mission,Site=r.Site,Defender=defender,Auto=battle.AutoRetreat,FieldCell=battle.FieldCell,
                Squad=together.Squad.Where(u=>u.Slot>=0).Select(u=>u.Copy()).ToList(),
                Guards=guards.Select(u=>u.Copy()).ToList(),Defenses=r.Defenses};
            c.ActiveSortie=Snapshot(false);
            if(other!=null)other.Sortie=Snapshot(duel);
            var home=r.Target>=0?w.Player(r.Target):null;
            if(home!=null)home.Defense=Snapshot(true);
            void Lock(WarRun run)
            {
                run.Battle=battle;run.Phase=2;run.Last=w.Now;
                run.Deployed=run.Squad.Count(u=>u.Slot>=0);
            }
            Lock(r);if(other!=null)Lock(other.Run);
            if(r.Joint)ReinforceAssault(w,c,r);
            if(r.NpcAssaultId>0)w.RedirectNpcAssault(c,r);
            if(home!=null)AutoHomeDefense(w,home);
            return null;
        }

        static string Recall(WarFront w,WarCompany c)
        {
            var r=c.ActiveRun;
            if(r==null||r.Phase>=3)return "이미 복귀 중입니다.";
            if(r.ContactWith!=0)return "이동 중 조우전은 자동으로 진행됩니다.";
            if(r.JoinedAssault)return "합동 공격 철수는 선발대에서 명령하세요.";
            if(r.AidStart>0)
            {
                if(r.Phase!=0)return "합류한 지원대는 교전이 끝나면 자동 귀환합니다.";
                CancelAid(w,c,r,r.AidDetour?"지원 취소 · 기존 경로로 복귀":"지원 취소 · 기지로 회군");
                return null;
            }
            var other=Mate(w,c,r);
            if(r.Phase==2)
            {
                if(!r.Battle.Retreat)
                {
                    if(c.ActiveSortie!=null)c.ActiveSortie.RetreatAt=r.Battle.Ticks;
                    if(other?.Sortie!=null)other.Sortie.RetreatAt=r.Battle.Ticks;
                    if(r.Target>=0&&w.Player(r.Target)?.Defense!=null)w.Player(r.Target).Defense.RetreatAt=r.Battle.Ticks;
                }
                r.Retreat=true;r.Battle.Retreat=true;
                if(other!=null)other.Run.Battle.Retreat=true;
                return null;
            }
            if(other!=null)Return(w,other,other.Run,"동반 원정 취소",w.Now);
            Return(w,c,r,"원정 취소",w.Now);return null;
        }

        static void Return(WarFront w,WarCompany c,WarRun r,string message,long now)
        {
            if(r.Phase==3||r.Phase==4)return;
            if(r.Phase<2)
            {
                if(!r.ResumeAfterDefense)r.Pay=r.Bonus=r.Merit=0;
                r.Retreat=!r.Won;
            }
            if(r.Phase==0||r.Encounter)
            {
                if(r.Phase==0)Position(r,now);
                if(!r.WaitingForNpc)r.Duration=r.CompletedLeg+(r.Phase==0?Math.Max(0,now-r.Start):0);
                CutRoute(r);
            }
            bool shared=r.Joint&&OtherAttacker(c,c.CurrentColumn,r);
            if(r.AidStart==0&&!r.JoinedAssault&&!r.AssaultOver&&!shared)
            {
                if(r.Mission==13)w.EndRaid(c.Seat,r.Phase==2);
                w.Release(c.Seat,r);
            }
            r.Phase=3;r.Start=now;r.End=now+r.Duration;
            r.WaitingAssault=r.WaitingForNpc=false;
            if(r.HomeCallId>0&&r.Squad.Count>0)ExpediteHome(r,now);
            if(shared&&!r.JoinedAssault&&!r.AssaultOver)StageAssaults(w,c);
            if(r.NpcAssaultId>0)w.RedirectNpcAssault(c,r);
            r.Message=message;
        }

        static void Hurt(WarCompany c,WarUnit u,int health,long time)
        {
            var live=c.Units.Find(x=>x.Id==u.Id);
            if(live==null)return;
            if(health<=0){c.Units.Remove(live);return;}
            live.XP++;
            int factor=c.Level(WarData.Facility[u.Kind]==1?7:8);
            live.Ready=time+(100-health)*(60-factor*15)*10L;
        }

        static void Wounds(WarCompany c,WarRun r,WarCombat b,bool enemy,long at)
        {
            foreach(var u in r.Squad)
            {
                if(u.Slot<0)continue;
                int health=enemy?b.GuardHealth(u.Id):b.Health(u.Id);
                u.Health=health;
                if(health<=0){r.Dead.Add(u.Copy());r.Loss+=WarData.Prices[u.Kind];}
                if(!r.Practice)Hurt(c,u,health,at);
            }
            r.Squad.RemoveAll(u=>u.Health<=0);
        }

        static void Settle(WarFront w,WarCompany c,WarRun r,bool win,long at)
        {
            var battle=r.Battle;
            r.Won=win;
            if(win&&!r.Practice)
            {
                if(r.Early&&c.Stage==r.Mission)c.Stage++;
                // Simultaneous departures see the same rewards. Apply shared
                // limits once, in settlement order, rather than paying twice.
                if(r.Bonus>0&&r.Day==c.Day&&c.Bonuses>=3)r.Bonus=0;
                if(r.Support>0)
                {
                    int left=Math.Max(0,(w.Profile(c.Seat)?.Threshold??0)-c.CatchupGold);
                    r.Pay-=Math.Max(0,r.Support-left);
                    r.Support=Math.Min(r.Support,left);
                }
                if(r.Site<0&&r.Mission<8){c.LastContract=at;c.CatchupGold+=r.Support;}
                if(r.Mission==2)c.Retaken=true;
                if(r.Mission==4)c.SeaWin=true;
                if(r.Site==21&&r.Capture)c.CapitalDay=r.Day;
                if(r.Bonus>0&&c.Day==r.Day)c.Bonuses++;
                c.Rep+=r.Merit;
            }
            else
            {
                r.Pay=!r.Practice&&battle.Raid&&!battle.Retreat&&!r.Retreat&&battle.Damage>=50?300:0;
                r.Bonus=r.Merit=0;
            }
            if(r.Mission==8&&r.Pay>0)c.FortDay=r.Day;
            c.Gold+=r.Pay+r.Bonus;
            var defender=r.Target>=0?w.Player(r.Target):null;
            if(r.Target>=0)
            {
                if(defender!=null)
                    foreach(var u in r.Guards)Hurt(defender,u,battle.GuardHealth(u.Id),at);
                else if(w.Seats[r.Target].AI)
                {
                    var npc=w.Seats[r.Target];
                    int lost=r.Guards.Count(u=>battle.GuardHealth(u.Id)<=0);
                    npc.Strength=Math.Max(0,npc.Strength-lost);
                }
            }
            Return(w,c,r,r.Practice?"모의전 · 손실과 보상 없음":battle.Reason,at);
            // Return releases both raid reservations, including in PvP.
            if(defender!=null)
            {
                string result=win?"기지 방어 실패":"기지 방어 성공";
                FinishHomeColumns(w,defender,c.Seat,defender.Defense.Start,battle,at,result);
                Record(defender,result+" · "+c.Name+"  /  파괴율 "+battle.Damage+"%");
            }
        }

        static void Record(WarCompany c,string text)
        {
            c.Log=text;c.History.Insert(0,text);if(c.History.Count>12)c.History.RemoveAt(12);
        }
        static void Advance(WarFront w,WarCompany c,WarRun r)
        {
            if(r.WaitingRefill){AdvanceRefill(w,c,r);return;}
            if(r.HomeWaiting||r.HomeFighting)return;
            if(r.Phase==4||r.WaitingAssault||r.JoinedAssault&&r.Phase==2)return;
            if(r.AidStart>0&&r.Phase<=2)
            {
                if(r.AidOwn)
                {
                    if(r.Phase==0)Position(r,Math.Min(w.Now,r.End));
                    // StepContacts inserts and settles waves after this tick.
                    return;
                }
                AdvanceAid(w,c,r);
                if(r.Phase<3)return;
            }
            if(r.Phase==0)
            {
                Position(r,Math.Min(w.Now,r.End));
                if(w.Now<r.End&&!w.Finished)return;
                long arrival=r.End;
                if(r.Mission==11)
                {
                    r.Ticket=Relief(c);c.Tickets+=r.Ticket;r.Won=true;r.Phase=1;
                    Return(w,c,r,"보급품 배송 완료",arrival);
                }
                else
                {
                    r.Phase=1;r.Ready=false;r.Start=arrival;
                    r.End=arrival+(r.Early&&r.Mission==0?w.End-arrival:r.Partner>=0?270000:90000);
                    r.Encounter=r.Ambush;
                    if(r.Encounter){r.Ambush=false;r.CompletedLeg=r.Duration-r.Duration/2;r.Message="적 순찰대 조우";}
                }
            }
            if(r.Phase==1&&(w.Now>=r.End||w.Now>=w.End-180000))
            {
                bool auto=c.Auto&&c.Formation.Count>0&&!r.Encounter&&r.Partner<0&&!WarCombat.IsRaid(r.Mission)&&w.Now<w.End-180000;
                if(auto)RestoreSlots(c,r);
                if(auto&&ValidateAssault(c,r)==null)
                {
                    Begin(w,c,r);r.Last=r.End;
                }
                else {Recall(w,c);r.Message="배치 시간 만료";}
            }
            if(r.Phase==2)
            {
                var other=Mate(w,c,r);
                bool enemy=Duel(c,r);
                if(other!=null&&enemy&&w.Sites[r.Site].Attacker!=c.Seat)return;
                var battle=r.Battle;
                if(r.Joint&&WarCombat.Occupation(battle.Mission)&&InfantryComing(c,r))
                {
                    // A tank column may arrive first. It can fight but cannot
                    // capture before the infantry wave actually reaches the flag.
                    battle.InfantryUntil=battle.Ticks+(int)((w.Now-r.Last)/50);
                    c.ActiveSortie.InfantryUntil=battle.InfantryUntil;
                    if(r.Target>=0&&w.Player(r.Target)?.Defense is {} defense)defense.InfantryUntil=battle.InfantryUntil;
                }
                if(other!=null&&other.Run.Battle!=null&&other.Run.Battle.Ticks>battle.Ticks)
                {battle=r.Battle=other.Run.Battle;r.Last=other.Run.Last;}
                while(!battle.Done&&r.Last+50<=w.Now){battle.Step();r.Last+=50;}
                if(!r.Practice)w.RevealFire(battle,r.Last-battle.Ticks*(1000/WarCombat.Hz),r,enemy?other?.Run:null);
                if(r.Joint)ReinforceAssault(w,c,r);
                if(!battle.Done&&!battle.Retreat&&r.Target>=0&&w.Player(r.Target) is {} baseOwner)
                    ReinforcePlayerHome(w,c,baseOwner,battle);
                if(other!=null){other.Run.Battle=battle;other.Run.Last=r.Last;}
                if(!battle.Done)return;
                w.FinishRelief(c,r.Last);
                if(c.ActiveSortie!=null)c.ActiveSortie.Ticks=battle.Ticks;
                if(other?.Sortie!=null)other.Sortie.Ticks=battle.Ticks;
                if(r.Target>=0&&w.Player(r.Target)?.Defense!=null)w.Player(r.Target).Defense.Ticks=battle.Ticks;
                long at=r.Last;
                Wounds(c,r,battle,false,at+r.Duration);
                if(r.Encounter)
                {
                    if(battle.Win&&!battle.Retreat&&r.Squad.Count>0)
                    {
                        ResumeRoute(r,at,"매복 돌파 · 목표로 이동 중");
                        if(r.HomeCallId>0)Return(w,c,r,"매복 돌파 · 기지 방어 복귀",at);
                        else if(WarCombat.Validate(r)!=null)Return(w,c,r,"필수 병력 손실로 회군",at);
                        return;
                    }
                    r.ResumeAfterDefense=false;
                }
                bool win=battle.Win&&!r.Retreat&&!r.Encounter;
                if(enemy&&other!=null&&other.Run.Retreat)win=true;
                if(r.National&&win)w.Score(c.Seat,r.Site,r.Capture,enemy?-1:r.Partner);
                if(other!=null)
                {
                    var mate=other.Run;
                    Wounds(other,mate,battle,enemy,at+mate.Duration);
                    if(enemy&&!win)w.Score(other.Seat,r.Site,false);
                    Settle(w,other,mate,enemy?!win:win,at);
                }
                if(r.Joint)FinishAssault(w,c,r,win,at);
                Settle(w,c,r,win,at);
            }
            if(r.Phase==3)
            {
                Position(r,w.Now);
                if(w.Now<r.End&&!w.Finished)return;
                if(r.AidDetour){FinishDiversion(w,c,r);return;}
                if(r.HomeCallId>0&&HomeArrival(w,c,r))return;
                var reserves=r.ResumeAfterDefense?HomeReserves(w,c):null;
                r.Phase=4;
                // A short siege may have ended while this column was still on
                // its way back. It still has to reach home before departing.
                if(r.ResumeAfterDefense)
                {
                    ResumeHomeMission(w,c,r,reserves);
                    if(c.ActiveRun==r)r.HomeOnReturn=c.Units.Count(u=>!Away(c,u.Id));
                    return;
                }
                // Preserve the garrison size at this return, even if another
                // detachment comes home before the report is opened.
                r.HomeOnReturn=c.Units.Count(u=>!Away(c,u.Id));
                string label=r.AidStart>0?(r.AidDefender?"방어 지원":r.CallId>0?"합동 공격 지원":"공격 지원"):WarData.Missions[r.Mission];
                Record(c,label+"  ·  "+(r.Practice?"모의":r.Won?"성공":r.Retreat?"회군":"실패")+"  +"+(r.Pay+r.Bonus)+" G   손실 "+(r.Practice?0:r.Dead.Count));
            }
        }
    }
}
