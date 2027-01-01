using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast
{
    public static partial class WarRules
    {
        // Only the head of each lane has an actual deadline. Project the
        // remaining queue for the HUD, including paused jobs and training perks.
        static long RefillEnd(WarFront w,WarCompany c,int slot)
        {
            Span<long> lanes=stackalloc long[5];
            lanes.Fill(w.Now);
            int infantry=0;
            long end=w.Now;
            foreach(var j in c.Jobs)
            {
                if(j.Build)continue;
                int lane=WarData.Facility[j.Kind];
                long due=j.End>0?j.End:lanes[lane]+(j.Remaining>0?j.Remaining:Seconds(w,c,j,infantry)*1000L);
                lanes[lane]=due;
                if(j.Kind==0)infantry++;
                if(j.RefillColumn==slot+1)end=Math.Max(end,due);
            }
            return end;
        }

        static void UpdateRefillTimes(WarFront w,WarCompany c)
        {
            for(int slot=0;slot<WarCompany.ColumnCount;slot++)
                if(c.RunAt(slot) is {WaitingRefill:true} r)r.End=RefillEnd(w,c,slot);
        }

        // Test the entire order on a private queue. Even priority infantry
        // that would pause another job has no side effects on failure.
        static string QueueRefill(WarFront w,WarCompany c,WarRun r,List<int> held,List<int> missing)
        {
            int slot=c.CurrentColumn;
            var plan=c.PreviewTraining();
            foreach(var group in missing.OrderBy(k=>k==0?0:1).GroupBy(k=>k))
            {
                string error=Train(w,plan,group.Key,group.Count(),slot+1);
                if(error!=null)return error;
            }
            long due=RefillEnd(w,plan,slot);
            if(due>=w.End-600000)return "시즌 정산 전 재출진 불가";

            // Waiting does not acquire a site or an ally's battle. Validate
            // now before paying and once more on actual departure.
            string invalid;
            c.ActiveRun=null;
            try{invalid=RefillTarget(w,c,r,due);}
            finally{c.ActiveRun=r;}
            if(invalid!=null)return invalid;

            var orders=plan.Jobs.Where(j=>j.RefillColumn==slot+1).ToArray();
            c.Gold=plan.Gold;c.Tickets=plan.Tickets;c.Serial=plan.Serial;c.Jobs=plan.Jobs;
            r.RefillJobIds=orders.Select(j=>j.Id).ToArray();
            r.RefillReserveIds=held.Skip(r.Squad.Count).ToArray();
            r.Phase=3;r.Start=w.Now;r.End=due;
            r.X=w.Seats[c.Seat].X;r.Y=w.Seats[c.Seat].Y;
            r.Message="기지에서 보충 병력 생산 중";
            UpdateRefillTimes(w,c);
            int tickets=orders.Sum(j=>j.Ticket);
            Record(c,$"{slot+1}부대 · 보충 생산 {orders.Length}기 · {orders.Sum(j=>j.Price)} G"+
                (tickets>0?$" · 모집권 {tickets} G":""));
            return null;
        }

        static string RefillTarget(WarFront w,WarCompany c,WarRun r,long due)
        {
            int slot=c.CurrentColumn;
            if(r.AidStart==0)
            {
                var cmd=new WarCommand{Column=slot,A=r.Mission,B=r.Site,C=r.Target,Via=r.Via};
                return March(w,c,cmd,r,checkTarget:true);
            }
            const string late="생산 완료 전 지원 종료";
            if(r.AidOwn)
            {
                if(c.SortieAt(r.AidColumn)?.Start!=r.AidStart)return late;
                return ColumnRoute(w,c,slot,r.AidColumn,out long travel,out _,r)??
                    (due+travel>=c.RunAt(r.AidColumn).ContactEnd?late:null);
            }
            if(r.CallId>0)
            {
                var e=CalledExpedition(w,r);
                return AttackCallError(w,c,e,slot)??(e.Phase==1&&due+AttackCallEta(w,c,e)>=e.End?late:null);
            }
            var target=AidTarget(w,r);
            return CheckAid(w,c,target,out long eta,out _)??(due+eta>=target.End?late:null);
        }

        static string SetRefillMode(WarFront w,WarCompany c,WarCommand cmd)
        {
            if((uint)cmd.A>1)return "재출진 방식을 확인하세요.";
            var r=c.ActiveRun;
            int order=r?.WaitingRefill==true?r.RefillJobIds[0]:0;
            // The confirmation may outlive its order. Never cancel another
            // batch or change the saved preference from a stale dialog.
            if(cmd.Text?.StartsWith("refill:",StringComparison.Ordinal)==true&&cmd.Text!="refill:"+order)
                return "보충 생산 상태가 바뀌었습니다. 다시 선택하세요.";
            int bit=1<<c.CurrentColumn;
            if(cmd.A==1)c.ImmediateDispatchMask&=~bit;
            else
            {
                c.ImmediateDispatchMask|=bit;
                if(order>0)
                {
                    RefundRefill(w,c,c.CurrentColumn,"즉시 출진 전환");
                    DispatchRefill(w,c,r,trained:false);
                }
            }
            return null;
        }

        static void AdvanceRefill(WarFront w,WarCompany c,WarRun r)
        {
            int slot=c.CurrentColumn;
            if(c.Jobs.Exists(j=>j.RefillColumn==slot+1))
            {
                if(w.Closing)CancelRefill(w,c,slot);
                return;
            }
            DispatchRefill(w,c,r,trained:true);
        }

        static void DispatchRefill(WarFront w,WarCompany c,WarRun r,bool trained)
        {
            // Only this column's held units can be dispatched. Production
            // for the player or another slot never substitutes for a job.
            var ready=c.Units.FindAll(u=>u.Health>0&&!u.Guard&&u.Ready<=w.Now&&
                (Array.IndexOf(r.RefillJobIds,u.Id)>=0||r.RefillReserveIds!=null&&Array.IndexOf(r.RefillReserveIds,u.Id)>=0));
            r.Phase=4;r.End=w.Now;
            r.RefillJobIds=r.RefillReserveIds=null;
            ResumeHomeMission(w,c,r,ready,trained);
            if(c.ActiveRun==r)r.HomeOnReturn=c.Units.Count(u=>!Away(c,u.Id));
        }

        static void RefundRefill(WarFront w,WarCompany c,int slot,string reason)
        {
            var orders=c.Jobs.FindAll(j=>j.RefillColumn==slot+1);
            foreach(var job in orders)RefundJob(w,c,job);
            UpdateRefillTimes(w,c);
            int tickets=orders.Sum(j=>j.Ticket);
            Record(c,$"{slot+1}부대 · {reason} · {orders.Sum(j=>j.Price)} G 환불"+
                (tickets>0?$" · 모집권 {tickets} G 반환":""));
        }

        static string CancelRefill(WarFront w,WarCompany c,int slot)
        {
            if((uint)slot>=WarCompany.ColumnCount||c.RunAt(slot) is not {WaitingRefill:true} r)
                return "이미 종료된 보충 생산입니다.";
            r.Phase=4;r.End=w.Now;r.RefillJobIds=r.RefillReserveIds=null;
            r.Pay=r.Bonus=r.Merit=0;
            r.HomeOnReturn=c.Units.Count(u=>!Away(c,u.Id));
            r.Message=w.Closing?"시즌 정산 · 재출진 취소":"보충 생산 및 재출진 취소";
            RefundRefill(w,c,slot,r.Message);
            return null;
        }
    }
}
