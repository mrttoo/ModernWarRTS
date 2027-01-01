using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        // The change of leader, a roadside fight or switching from march to
        // deployment changes Start. Identify the whole order independently.
        static long NextAssaultId(WarFront w,WarCompany c)=>
            c.LastAssaultId=Math.Max(w.Now,c.LastAssaultId+1);

        // Active marches from older saves have no operation identifier.
        static void IdentifyAssault(WarFront w,WarCompany c,WarRun r)
        {
            long id=NextAssaultId(w,c);
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var member=AssaultOrder(c,i);
                if(SameObjective(r,member))member.NpcAssaultId=id;
            }
        }

        public static string NpcAssaultKey(WarCompany c,int column)
        {
            var r=AssaultOrder(c,column);
            return r==null?null:$"{r.Mission}/{r.Site}/{r.Target}/{(r.NpcAssaultId>0?r.NpcAssaultId:r.Start)}";
        }

        public static bool OurNpcAssault(WarCompany c,int column,WarExpedition e)
        {
            if(e==null||!e.JointAttack||e.Phase>=2||c==null||e.ReliefFor!=c.Seat)return false;
            var r=AssaultOrder(c,column);
            return r!=null&&r.NpcAssaultId==e.NpcAssaultId&&r.Site==e.Site&&r.Target==e.Target&&r.Mission==e.Mission;
        }

        public static string NpcAssaultError(WarFront w,WarCompany c,int column)
        {
            var r=AssaultOrder(c,column);
            if(r==null||w.Finished||w.Closing)return "진행 중인 거점 공격이나 기지 습격을 선택하세요.";
            if(r.ContactWith!=0||r!=c.RunAt(column))return "조우전이나 지원을 마친 뒤 요청하세요.";
            int lead=AssaultColumn(c,r.Site,r.Target);
            var main=AssaultOrder(c,lead);
            if(main==null||main.Retreat||main.Phase==2&&main.Battle is not {Done:false,Retreat:false})
                return "종료되거나 철수 중인 작전입니다.";
            if(r.Site>=0?w.Sites[r.Site].Attacker!=c.Seat||w.Sites[r.Site].Nation==w.Seats[c.Seat].Nation:
                w.Seats[c.Seat].Target!=r.Target||w.Seats[r.Target].Defending!=c.Seat)
                return "공격 대상이 변경되었습니다.";
            foreach(var e in w.Expeditions)
                if(OurNpcAssault(c,column,e)||e.ReliefStart>0&&!e.ReliefHome&&e.ReliefFor==c.Seat&&
                    e.ReliefColumn==lead&&main.Phase==2&&e.ReliefStart==c.SortieAt(lead)?.Start)
                    return "이미 합동 공격을 요청했습니다.";
            if(main.Phase==2&&main.Last+(main.Battle.Limit*WarCombat.Hz-main.Battle.Ticks)*(1000/WarCombat.Hz)<=w.Now+4000)
                return "전투가 끝나기 전에 도착할 수 없습니다.";
            return w.HasRelief(c.Seat,WarCombat.ObjectiveType(main))?null:"출동 가능한 자국 용병단이 없습니다.";
        }

        static string RequestNpcAssault(WarFront w,WarCompany c,WarCommand cmd)
        {
            string key=NpcAssaultKey(c,cmd.Column);
            if(key==null||cmd.Text!=key)return "요청한 합동 공격을 다시 확인하세요.";
            var error=NpcAssaultError(w,c,cmd.Column);
            if(error!=null)return error;
            var order=AssaultOrder(c,cmd.Column);
            if(order.NpcAssaultId==0)IdentifyAssault(w,c,order);
            int leader=AssaultColumn(c,order.Site,order.Target);
            using var scope=c.UseColumn(leader);
            var r=c.ActiveRun;
            long start=r.Phase==2?c.ActiveSortie.Start:r.NpcAssaultId;
            return w.DispatchRelief(c,r,Goal(w,c,r.Mission,r.Site,r.Target),start,false,false,true);
        }

        internal static List<WarPoint> NpcAssaultRoute(WarFront w,WarSeat npc,WarRun r,int kind)
        {
            var goal=Goal(w,npc,r.Mission,r.Site,r.Target);
            return WarData.Domain(kind) switch
            {
                2=>new List<WarPoint>{new WarPoint(npc.X,npc.Y),new WarPoint(goal.X,goal.Y,WarLeg.Air)},
                1=>Navy(w,npc.Nation,r,goal,null),
                _=>Land(w,npc,r,goal,null)
            };
        }
    }

    public sealed partial class WarFront
    {
        long NpcAssaultTravel(WarRun r,WarExpedition e)
        {
            // Meet the vanguard on its way to the target. Once deployment
            // starts, use a short forced march so a late request can still help.
            double distance=e.Distance()/MapScale;
            if(r.Phase!=0)return 4000L*Math.Clamp((int)Math.Ceiling(distance/24),1,3);
            long roadTime=TickMs*(long)Math.Ceiling(distance*WarCombat.Hz*2.55*WarRules.MarchTimeMultiplier);
            long rendezvous=(r.End-Now)*4/5;
            return Math.Max(4000,Math.Min(roadTime,rendezvous));
        }

        // Called after leadership changes, deployment and cancellation. Only
        // the original player's operation can claim these volunteers.
        internal void RedirectNpcAssault(WarCompany c,WarRun order)
        {
            int slot=WarRules.AssaultColumn(c,order.Site,order.Target);
            foreach(var e in Expeditions)
            {
                if(!e.JointAttack||e.Phase>=2||e.ReliefFor!=c.Seat||e.NpcAssaultId!=order.NpcAssaultId)continue;
                if(slot<0||!WarRules.OurNpcAssault(c,slot,e))
                {
                    RecallColumn(e,null,Now);
                    continue;
                }
                e.ReliefColumn=slot;
                var r=c.RunAt(slot);
                if(r.Phase!=2||r.ContactWith!=0||r.AidStart>0)continue;
                e.ReliefStart=c.SortieAt(slot).Start;
                if(e.AssaultWaiting)ArriveRelief(e);
            }
        }

        // Re-evaluate the actual leader at arrival. A different column can
        // get ahead while the original one deals with a roadside encounter.
        bool StageNpcAssault(WarExpedition e)
        {
            var c=Player(e.ReliefFor);
            int slot=c==null?-1:WarRules.AssaultColumn(c,e.Site,e.Target);
            if(slot<0||!WarRules.OurNpcAssault(c,slot,e)||Now>=End-180000)
            {
                RecallColumn(e,null,Now);
                return false;
            }
            e.ReliefColumn=slot;
            var r=c.RunAt(slot);
            if(r.Phase==2&&r.ContactWith==0&&r.AidStart==0)
            {
                e.ReliefStart=c.SortieAt(slot).Start;
                e.AssaultWaiting=false;
                return true;
            }
            if(!e.AssaultWaiting)e.Start=Now;
            e.AssaultWaiting=true;
            e.Phase=1;
            // Opening or cancelling the battle reschedules this column.
            // The season deadline is a fallback, never a new NPC battle.
            Schedule(e,End-180000);
            return false;
        }
    }
}
