using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        internal static void UpgradePlayerMarches(WarFront w)
        {
            foreach(var profile in w.Profiles)
            {
                var c=profile.Company;
                for(int i=0;i<WarCompany.ColumnCount;i++)
                {
                    var r=c.RunAt(i);
                    if(r==null)continue;
                    // EndContact and FinishDiversion add the whole pause when
                    // marching resumes. Do not count it as distance travelled.
                    long at=r.ContactWith!=0?c.SortieAt(i).Start:w.Now;
                    UpgradeMarch(w,c,r,at);
                    if(r.AidDetour&&c.SuspendedAt(i) is {} paused)
                        UpgradeMarch(w,c,paused,r.AidPausedAt);
                }
            }
        }

        static long RevisedTravel(WarFront w,WarCompany c,WarRun r,bool back)
        {
            // A manual recall cuts the saved route at the turning point. Recover
            // the fraction covered on a copy, never replace the actual road or fleet.
            bool cut=back&&r.Retreat;
            bool bypass=r.CompletedLeg>0&&r.Safe;
            var route=r.MarchView();
            if(!r.Redeployed&&r.Dead is {Count:>0})
            {
                route.Squad=new List<WarUnit>(r.Squad);
                route.Squad.AddRange(r.Dead);
            }
            if(bypass)route.Safe=false;
            if(cut||bypass)Plan(w,c,route,r.Via);
            long travel;
            if(r.CallId>0)
            {
                // The original rendezvous deadline already capped this trip.
                // Applying the caller's remaining time again would shorten it twice.
                var home=w.Seats[c.Seat];
                var goal=Goal(w,c,r.Mission,r.Site,r.Target);
                travel=CallMarchTime(Dist(new WarPoint(home.X,home.Y),goal),long.MaxValue);
            }
            else
            {
                // Stage may already have advanced while the first convoy returns.
                travel=RouteSeconds(w,c,route,r.Early)*1000L;
                if(bypass)travel+=DetourDelay(travel);
            }
            if(cut)
            {
                double full=Length(route.Path);
                if(full>0)travel=(long)Math.Round(travel*Math.Min(1,Length(r.Path)/full));
            }
            return Math.Max(1,travel);
        }

        static void UpgradeMarch(WarFront w,WarCompany c,WarRun r,long at)
        {
            if(r.Phase>=4||r.Practice||r.WaitingRefill||r.HomeWaiting||r.HomeFighting||
               r.Duration<=0||r.Path==null||r.Path.Count<2)return;
            bool back=r.Phase==3||r.ContactReturn;
            // Emergency recalls, diversions and live tactical reinforcements
            // have their own clocks, unchanged by the march speed update.
            if((back&&r.HomeCallId>0)||(r.AidStart>0&&(r.CallId==0||r.Duration<=12000)))return;
            long old=r.Duration,travel=RevisedTravel(w,c,r,back);
            // A single unversioned save can contain both old and new orders.
            if(travel>=old)return;
            r.Duration=travel;
            r.CompletedLeg=(long)Math.Round((double)r.CompletedLeg*travel/old);
            // An army already deployed uses the new duration on its way home.
            // Its deployment deadline and combat timeline must stay untouched.
            if(r.WaitingForNpc||r.ContactWith==0&&r.Phase is not (0 or 3))return;
            if(at<r.Start||at>=r.End)return;

            // Position, naval escorts and encounter detection all sample this
            // interval. Keep its fraction at 'at', including half-leg ambushes.
            long span=r.End-r.Start;
            long revised=Math.Max(1,(long)Math.Round((double)span*travel/old));
            long arrival=at+(long)Math.Ceiling((double)(r.End-at)*revised/span);
            if(back)
            {
                // Wounds schedules recovery relative to arrival. Preserve only
                // the actual repair time after the accelerated return.
                foreach(var u in r.Squad)
                {
                    var live=c.Units.Find(x=>x.Id==u.Id);
                    if(live!=null&&live.Ready>=r.End)live.Ready-=r.End-arrival;
                }
            }
            else if(r.AidStart>0)w.NextArrival=Math.Min(w.NextArrival,arrival);
            r.End=arrival;
            r.Start=arrival-revised;
        }
    }
}
