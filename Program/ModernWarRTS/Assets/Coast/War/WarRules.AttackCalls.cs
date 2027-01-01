using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        // Each side can answer the objective once, independently of the other.
        // CallId remains the original departure time even if a road encounter
        // changes both the march start and the eventual battle start.
        static bool AttackTarget(WarFront w,WarExpedition e)
        {
            var army=w.Seats[e.Seat];
            if(!army.AI||e.CallId<=0||e.Count<=0||e.Phase>=2||e.ReliefStart>0||e.AssistStart>0)return false;
            if(e.Mission==1&&e.Site>=0)
            {
                var site=w.Sites[e.Site];
                return site.Attacker==army.Id&&site.Counter<0&&site.Nation!=army.Nation;
            }
            if(e.Mission!=13||e.Target<0)return false;
            var defender=w.Seats[e.Target];
            return defender.AI&&defender.Nation!=army.Nation&&defender.Defending==army.Id&&army.Target==defender.Id;
        }

        public static bool HasAttackCall(WarFront w,WarCompany c,WarExpedition e)
        {
            if(c==null||c.Stage<2||e==null||e.CallId<=0||e.CallSeat!=0||e.AttackAid!=0||
                e.ContactWith!=0||w.Closing||w.Seats[e.Seat].Nation!=w.Seats[c.Seat].Nation||
                !AttackTarget(w,e))return false;
            if(e.Phase==1&&(e.Record?.Start!=e.Start||e.End<=w.Now))return false;
            int index=e.Seat%32;
            return c.DeclinedCalls==null||index>=c.DeclinedCalls.Length||c.DeclinedCalls[index]!=e.CallId;
        }

        internal static int DefenseNation(WarFront w,WarExpedition e)=>
            e.Mission==13&&e.Target>=0&&(e.HomeRaid||w.Seats[e.Target].AI)?w.Seats[e.Target].Nation:
            e.Mission==1&&e.Site>=0?w.Sites[e.Site].Nation:-1;

        public static bool DefendingCall(WarFront w,WarCompany c,WarExpedition e)=>
            c!=null&&e!=null&&e.DefenseCall&&e.CallId>0&&e.Phase<2&&
            w.Seats[c.Seat].Nation==DefenseNation(w,e)&&w.Seats[e.Seat].Nation!=w.Seats[c.Seat].Nation;

        public static bool HasDefenseCall(WarFront w,WarCompany c,WarExpedition e)
        {
            if(!DefendingCall(w,c,e)||c.Stage<2||w.Closing||e.DefenseSeat!=0||e.DefenseAid!=0||
                e.ContactWith!=0||e.End<=w.Now||e.Phase==1&&e.Record?.Start!=e.Start)return false;
            // Only the recipient's masked snapshot can omit target locks.
            // Commands always look up the authoritative expedition by seat.
            if(!AttackTarget(w,e)&&w.DefenseNotices?.Contains(e)!=true)return false;
            int index=32+e.Seat;
            return c.DeclinedCalls==null||index>=c.DeclinedCalls.Length||c.DeclinedCalls[index]!=e.CallId;
        }

        public static bool HasJointCall(WarFront w,WarCompany c,WarExpedition e)=>
            HasAttackCall(w,c,e)||HasDefenseCall(w,c,e);

        public static IEnumerable<WarExpedition> JointCalls(WarFront w,WarCompany c)
        {
            foreach(var e in w.Expeditions)if(HasJointCall(w,c,e))yield return e;
            if(w.DefenseNotices==null)yield break;
            foreach(var e in w.DefenseNotices)if(HasDefenseCall(w,c,e))yield return e;
        }

        static long CallMarchTime(float distance,long limit)=>
            Math.Max(4000,Math.Min((long)Math.Ceiling(distance*2550*PlayerMarchTimeMultiplier),limit));

        public static long AttackCallEta(WarFront w,WarCompany c,WarExpedition e)
        {
            if(c==null||e==null)return 0;
            var goal=Goal(w,c,e.Mission,e.Site,e.Target);
            var home=w.Seats[c.Seat];
            float distance=Dist(new WarPoint(home.X,home.Y),goal);
            // Preserve a real approach even if the player accepts a second
            // before the NPC arrives. In battle use the joint forced march.
            if(e.Phase==1)return 4000L*Math.Clamp((int)Math.Ceiling(distance/24),1,3);
            return CallMarchTime(distance,(e.End-w.Now)*4/5);
        }

        public static string AttackCallError(WarFront w,WarCompany c,WarExpedition e,int column)
        {
            if(!HasJointCall(w,c,e))return "이미 응답했거나 종료된 지원 요청입니다.";
            if((uint)column>=WarCompany.ColumnCount||c.RunAt(column)!=null)return "대기 중인 부대를 선택하세요.";
            var me=w.Seats[c.Seat];
            if(me.Partner>=0)return "동반 작전을 먼저 해제하세요.";
            if(me.Defending>=0||me.Target>=0)return "기지전 진행 중에는 지원할 수 없습니다.";
            if(e.Phase==1&&w.Now+AttackCallEta(w,c,e)>=e.End)return "전투가 끝나기 전에 도착할 수 없습니다.";
            return null;
        }

        static WarExpedition RequestFrom(WarFront w,WarCommand cmd)
        {
            var e=w.Expeditions.Find(x=>x.Seat==cmd.A);
            return e!=null&&e.CallId>0&&cmd.Text==e.CallId.ToString()?e:null;
        }

        static string DeclineAttackCall(WarFront w,WarCompany c,WarCommand cmd)
        {
            var e=RequestFrom(w,cmd);
            if(!HasJointCall(w,c,e))return "지원 요청이 만료되었습니다.";
            // Only the recipient's private save changes. A later order from
            // the same NPC has a different ID and can be answered normally.
            // Preserve the original 32 local attack slots. Two other nations
            // may send raids with equal departure times and local seat IDs.
            int index=DefendingCall(w,c,e)?32+e.Seat:e.Seat%32;
            if(c.DeclinedCalls==null||c.DeclinedCalls.Length<=index)Array.Resize(ref c.DeclinedCalls,32+w.Seats.Count);
            c.DeclinedCalls[index]=e.CallId;
            return null;
        }

        static string AnswerAttackCall(WarFront w,WarCompany c,WarCommand cmd,WarRun prior=null)
        {
            var e=RequestFrom(w,cmd);
            var error=AttackCallError(w,c,e,cmd.Column);
            if(error!=null)return error;
            return SendVolunteers(w,c,e,cmd,AttackCallEta(w,c,e),true,prior);
        }

        internal static WarExpedition CalledExpedition(WarFront w,WarRun r)
        {
            foreach(var e in w.Expeditions)
                if(e.Seat==r.AidSeat&&e.CallId==r.CallId&&e.Mission==r.Mission&&e.Site==r.Site&&e.Target==r.Target)
                    return e;
            if(r.AidDefender&&w.DefenseNotices!=null)
                foreach(var e in w.DefenseNotices)
                    if(e.Seat==r.AidSeat&&e.CallId==r.CallId)return e;
            return null;
        }

        public static bool PreparingCall(WarFront w,WarRun r)=>PreparingCall(w,r,out _);

        internal static bool PreparingCall(WarFront w,WarRun r,out long boundary)
        {
            boundary=long.MaxValue;
            if(r==null||r.CallId<=0||r.Phase!=0)return false;
            var e=CalledExpedition(w,r);
            if(e==null)return r.AidDefender&&r.WaitingForNpc;
            if(e.Phase!=0&&e.ContactWith==0)return false;
            boundary=e.End;
            return true;
        }

        // Return true only for the objective battle. Road encounters have a
        // separate roster and must never consume a reserved attack wave.
        static bool AdvanceCall(WarFront w,WarCompany c,WarRun r,WarExpedition e)
        {
            bool defense=r.AidDefender;
            if(e==null||(defense?e.DefenseSeat:e.CallSeat)!=c.Seat+1||
               (defense?e.DefenseColumn:e.CallColumn)!=c.CurrentColumn||
               defense&&!DefendingCall(w,c,e)||!AttackTarget(w,e)||w.Finished)
            {
                CancelAid(w,c,r,defense?"방어 요청 종료 · 합류 전 회군":"요청 부대 작전 종료 · 합류 전 회군");
                return false;
            }
            if(e.Phase==1&&e.ContactWith==0)
            {
                r.AidStart=e.Start;
                r.WaitingForNpc=false;
                return true;
            }
            if(!r.WaitingForNpc)
            {
                Position(r,Math.Min(w.Now,r.End));
                if(w.Now>=r.End)
                {
                    r.WaitingForNpc=true;
                    r.Message=defense?"방어선 도착 · 적 접근 대기 중":"목표 도착 · 요청 부대 대기 중";
                }
            }
            return false;
        }

        static void ResolveCall(WarFront w,WarExpedition e,bool defense,bool abort)
        {
            int seat=defense?e.DefenseSeat:e.CallSeat;
            if(seat==0)return;
            int slot=defense?e.DefenseColumn:e.CallColumn;
            var c=w.Player(seat-1);
            var r=c?.RunAt(slot);
            if(r is not {Phase:0}||r.CallId!=e.CallId||r.AidSeat!=e.Seat||r.AidDefender!=defense)
            {
                if(defense)e.DefenseSeat=e.DefenseColumn=0;
                else e.CallSeat=e.CallColumn=0;
                return;
            }
            using var scope=c.UseColumn(slot);
            if(abort)
            {
                CancelAid(w,c,r,defense?"적 공격 부대 패퇴 · 방어 지원 종료":"요청 부대 조우전 패배 · 합류 전 회군");
                return;
            }
            if(defense)e.DefenseAid=seat;else e.AttackAid=seat;
            AdvanceAid(w,c,r);
        }

        internal static void BeginCalledAttack(WarFront w,WarExpedition e)
        {
            // Insert both waiting waves on tick zero in a stable order.
            ResolveCall(w,e,false,false);
            ResolveCall(w,e,true,false);
        }

        internal static void AbortCalledAttack(WarFront w,WarExpedition e)
        {
            ResolveCall(w,e,false,true);
            ResolveCall(w,e,true,true);
        }
    }
}
