using System;

namespace Coast
{
    public static partial class WarRules
    {
        static bool AttackObjective(WarRun r)=>r.Partner<0&&r.AidStart==0&&
            (r.Mission==13&&r.Target>=0||r.Site>=0&&r.Mission is 1 or 2 or 5 or 6 or 7 or 12);

        // A column fighting on the road (or answering an allied distress call)
        // still owns its original order until it turns back.
        public static WarRun AssaultOrder(WarCompany c,int slot)
        {
            var r=c?.RunAt(slot);
            if(r?.AidDetour==true)r=c.SuspendedAt(slot);
            return r!=null&&r.Phase<3&&!r.ContactReturn&&!r.AssaultOver&&AttackObjective(r)?r:null;
        }

        static bool SameObjective(WarRun a,WarRun b)=>a!=null&&b!=null&&
            a.Site==b.Site&&a.Target==b.Target&&a.Mission==b.Mission;

        static int ArrivalRank(WarCompany c,int i,WarRun r)
        {
            if(r.ContactWith>0||r!=c.RunAt(i))return 3;
            return r.Phase==2?0:r.Phase==1?1:2;
        }

        // Choose by actual arrival, never slot number. A dispatch sequence
        // breaks ties when clients issue multiple orders at the same clock.
        public static int AssaultColumn(WarCompany c,int site,int target)
        {
            int best=-1,rank=4,index=int.MaxValue;
            long first=long.MaxValue;
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var r=AssaultOrder(c,i);
                if(r==null||r.Site!=site||r.Target!=target||r.JoinedAssault)continue;
                int priority=ArrivalRank(c,i,r);
                long time=priority<=1?r.Start:r.End;
                if(priority>rank||priority==rank&&(time>first||time==first&&r.DispatchIndex>=index))continue;
                best=i;rank=priority;first=time;index=r.DispatchIndex;
            }
            return best;
        }

        static bool InfantryComing(WarCompany c,WarRun r)
        {
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var ally=AssaultOrder(c,i);
                if(ally==null||ally==r||!SameObjective(ally,r)||ally.JoinedAssault)continue;
                // A later dispatch sees the live garrison of the attacking
                // force, including passengers and previously joined waves.
                if(ally.Phase==2&&ally.ContactWith==0&&ally.Battle!=null)
                {
                    if(ally.Battle.Actors.Exists(a=>!a.Enemy&&a.Kind==0&&a.Hp>0&&
                        (a.Support==0||a.Support==c.Seat+1)))return true;
                    continue;
                }
                if(ally.Squad.Exists(u=>u.Kind==0&&u.Slot>=0&&u.Health>0&&!r.Squad.Exists(x=>x.Id==u.Id)))return true;
            }
            return false;
        }

        // Armor and artillery may reinforce a capture. The actual capture
        // rule in WarCombat still requires live infantry on the flag.
        public static string ValidateAssault(WarCompany c,WarRun r)=>
            WarCombat.Validate(r,r.Partner<0||Duel(c,r),AttackObjective(r)&&InfantryComing(c,r));

        static bool OtherAttacker(WarCompany c,int slot,WarRun r)
        {
            for(int i=0;i<WarCompany.ColumnCount;i++)
                if(i!=slot&&SameObjective(AssaultOrder(c,i),r))return true;
            return false;
        }

        // Resolve every arrival before advancing any arena. This makes a
        // tick with two arrivals identical regardless of slot iteration order.
        static void StageAssaults(WarFront w,WarCompany c)
        {
            // With three slots only one objective can have multiple columns.
            // Decide the leader before changing any phase, including when
            // simultaneous arrivals are processed in reverse dispatch order.
            int slot=-1;
            WarRun lead=null;
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var r=AssaultOrder(c,i);
                if(r==null||!r.Joint||r.JoinedAssault)continue;
                if(slot<0)
                {
                    slot=AssaultColumn(c,r.Site,r.Target);
                    if(slot<0)return;
                    lead=AssaultOrder(c,slot);
                    if(i==slot&&!OtherAttacker(c,slot,r))
                    {
                        if(r.WaitingAssault)r.End=w.Now+90000;
                        r.WaitingAssault=r.Joint=false;r.LeadColumn=-1;
                        return;
                    }
                }
                bool present=lead==c.RunAt(slot)&&lead.ContactWith==0&&(lead.Phase!=0||lead.End<=w.Now);
                r.LeadColumn=present?slot:-1;
                if(!present||c.RunAt(i)!=r||r.ContactWith!=0||r.Phase==2)continue;
                if(r.Phase==0)
                {
                    if(r.End>w.Now)continue;
                    Position(r,r.End);
                    r.Phase=1;r.Ready=false;r.Start=r.End;
                    r.End=r.Start+90000;
                }
                if(r.WaitingAssault&&slot==i)
                {
                    r.End=w.Now+90000;
                    r.Message="선발대 변경 · 전술 배치";
                }
                r.WaitingAssault=i!=slot;
                if(r.WaitingAssault)r.Message=(slot+1)+"부대와 합동 공격 대기";
            }
        }

        // A fresh shared record is bound to all participants every time the
        // server ticks. JSON round trips do not preserve object identity.
        static void ReinforceAssault(WarFront w,WarCompany c,WarRun lead)
        {
            var b=lead.Battle;
            var record=c.ActiveSortie;
            // Dispatch sequence is the tie breaker for two arrivals at the
            // same tick. A waiting column's Start is its arrival time.
            Span<int> arrivals=stackalloc int[WarCompany.ColumnCount];
            int count=0;
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                if(i==c.CurrentColumn)continue;
                var r=c.RunAt(i);
                if(!SameObjective(lead,r)||!r.Joint||r.ContactWith!=0||r.Phase<1||r.Phase>2)continue;
                int insert=count++;
                while(insert>0)
                {
                    var prior=c.RunAt(arrivals[insert-1]);
                    if(prior.Start<r.Start||prior.Start==r.Start&&prior.DispatchIndex<=r.DispatchIndex)break;
                    arrivals[insert]=arrivals[insert-1];
                    insert--;
                }
                arrivals[insert]=i;
            }
            for(int n=0;n<count;n++)
            {
                int i=arrivals[n];
                var r=c.RunAt(i);
                if(r.Phase==1&&r.WaitingAssault&&!b.Retreat&&!b.Done)
                {
                    var wave=new WarAidWave{Seat=c.Seat,Column=i,Tick=b.Ticks,Assault=true};
                    foreach(var u in r.Squad)
                        if(u.Slot>=0)
                        {
                            var copy=u.Copy();
                            copy.Id=wave.Units.Count+1;
                            wave.Units.Add(copy);
                        }
                    record.Aid.Add(wave);
                    if(lead.Target>=0)w.Player(lead.Target)?.Defense?.Aid.Add(wave);
                    b.AddSupport(wave);
                    r.WaitingAssault=false;r.JoinedAssault=true;r.Phase=2;r.Ready=true;
                    r.Deployed=wave.Units.Count;r.Message=(c.CurrentColumn+1)+"부대와 합동 공격";
                    r.Pay=r.Bonus=r.Support=r.Merit=0;
                }
                if(!r.JoinedAssault||r.Phase!=2)continue;
                r.Battle=b;r.Last=lead.Last;r.LeadColumn=c.CurrentColumn;
                using var scope=c.UseColumn(i);
                c.ActiveSortie=record;
            }
        }

        static void FinishAssault(WarFront w,WarCompany c,WarRun lead,bool win,long at)
        {
            var b=lead.Battle;
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                if(i==c.CurrentColumn)continue;
                var r=AssaultOrder(c,i);
                if(!SameObjective(lead,r))continue;
                using var scope=c.UseColumn(i);
                if(r.JoinedAssault)
                {
                    int n=0;
                    foreach(var u in r.Squad)
                    {
                        if(u.Slot<0)continue;
                        u.Health=b.SupportHealth(c.Seat,n++,i);
                        if(u.Health<=0){r.Dead.Add(u.Copy());r.Loss+=WarData.Prices[u.Kind];}
                        Hurt(c,u,u.Health,at+r.Duration);
                    }
                    r.Squad.RemoveAll(u=>u.Health<=0);
                    r.Won=win;r.Retreat=lead.Retreat||b.Retreat;
                    Return(w,c,r,"합동 공격 · "+b.Reason,at);
                }
                else
                {
                    // Never tear down a separate roadside battle or a relief
                    // detour. Return as soon as its roster is available again.
                    r.AssaultOver=true;
                    if(r==c.ActiveRun&&r.ContactWith==0)
                        Return(w,c,r,"합류 전 전투 종료 · 회군",at);
                }
            }
        }
    }
}
