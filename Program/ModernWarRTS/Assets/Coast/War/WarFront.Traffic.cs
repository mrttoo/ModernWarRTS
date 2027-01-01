using System;
using System.Collections.Generic;

namespace Coast
{
    public sealed partial class WarFront
    {
        const double ContactRadius=5;
        // Store relative times. A segment can pass a crossing entirely between
        // server polls, particularly during offline catch-up or a fast return.
        readonly struct Passage
        {
            public readonly double Start,End,X,Y,Vx,Vy;
            public readonly int Domain;
            public Passage(double start,double end,WarPoint a,WarPoint b,int domain)
            {
                Start=start;End=end;X=a.X;Y=a.Y;
                Vx=(b.X-X)/(end-start);Vy=(b.Y-Y)/(end-start);
                Domain=domain;
            }

            public double Meet(Passage other,double from,double until)
            {
                double t=Math.Max(from,Math.Max(Start,other.Start));
                double limit=Math.Min(until,Math.Min(End,other.End));
                if(Domain!=other.Domain||limit<t)return double.PositiveInfinity;
                double dx=X+(t-Start)*Vx-other.X-(t-other.Start)*other.Vx;
                double dy=Y+(t-Start)*Vy-other.Y-(t-other.Start)*other.Vy;
                double c=dx*dx+dy*dy-ContactRadius*ContactRadius;
                if(c<=0)return t;
                double vx=Vx-other.Vx,vy=Vy-other.Vy;
                double approach=-(dx*vx+dy*vy);
                if(approach<=0)return double.PositiveInfinity;
                double discriminant=approach*approach-(vx*vx+vy*vy)*c;
                if(discriminant<0)return double.PositiveInfinity;
                double entry=t+c/(approach+Math.Sqrt(discriminant));
                return entry<=limit?entry:double.PositiveInfinity;
            }
        }

        // Reuse segment buffers. A long winding route usually has just one
        // moving segment inside the current clock interval.
        sealed class Traffic
        {
            internal WarExpedition Npc;
            internal WarCompany Company;
            internal int Column;
            internal int Seat=>Npc?.Seat??Company.Seat;
            internal bool Fleet;
            internal long From,Until;
            readonly List<Passage> legs=new();
            double x0,x1,y0,y1;

            internal bool Trace(WarExpedition npc,WarCompany company,bool fleet,long now,long until,int column)
            {
                Npc=npc;Company=company;Fleet=fleet;Column=column;
                var r=company?.RunAt(column);
                var path=npc?.Path??(fleet?r.Fleet:r.Path);
                bool back=npc!=null?npc.Phase==2:r.Phase==3;
                bool resumed=r!=null&&!back&&r.CompletedLeg>0;
                int first=resumed&&!fleet?r.Junction:0;
                long start=npc?.Start??r.Start,end=npc?.End??r.End;
                From=Math.Max(0,(npc?.ClearUntil??r.ClearUntil)-now);
                Until=Math.Min(until,end-1)-now;
                if(Until<From||path==null||path.Count<=first+1||end<=start)return false;
                double total=0;
                for(int i=first+1;i<path.Count;i++)total+=Length(path[i],path[i-1]);
                if(total<.0001)return false;
                double duration=end-start;
                double t=start-now;
                if(resumed&&fleet){t-=duration;duration*=2;}
                if(r!=null&&!back&&r.Ambush)duration*=2;
                double rate=duration/total;
                legs.Clear();
                x0=y0=double.PositiveInfinity;x1=y1=double.NegativeInfinity;
                for(int i=first+1;i<path.Count&&t<=Until;i++)
                {
                    int j=back?path.Count+first-i:i;
                    var a=path[back?j:j-1];var b=path[back?j-1:j];
                    double next=t+rate*Length(a,b);
                    if(next>t&&next>=From)
                    {
                        int domain=npc?.LegDomain(j)??WarRules.TravelDomain(path[j].Mode);
                        legs.Add(new Passage(t,next,a,b,domain));
                        x0=Math.Min(x0,Math.Min(a.X,b.X));x1=Math.Max(x1,Math.Max(a.X,b.X));
                        y0=Math.Min(y0,Math.Min(a.Y,b.Y));y1=Math.Max(y1,Math.Max(a.Y,b.Y));
                    }
                    t=next;
                }
                return legs.Count!=0;
            }
            static double Length(WarPoint a,WarPoint b)
            {
                double x=a.X-b.X,y=a.Y-b.Y;
                return Math.Sqrt(x*x+y*y);
            }

            internal long Meet(Traffic other)
            {
                if(x1+ContactRadius<other.x0||other.x1+ContactRadius<x0||
                   y1+ContactRadius<other.y0||other.y1+ContactRadius<y0)return long.MaxValue;
                long after=Math.Max(From,other.From),before=Math.Min(Until,other.Until);
                int i=0,j=0;
                while(i<legs.Count&&j<other.legs.Count)
                {
                    var a=legs[i];var b=other.legs[j];
                    double entry=a.Meet(b,after,before);
                    if(entry<=before)return (long)Math.Ceiling(entry);
                    if(a.End<=b.End)i++;
                    if(b.End<=a.End)j++;
                }
                return long.MaxValue;
            }
        }

        [NonSerialized] List<Traffic> tracks;
        readonly struct Meeting
        {
            public readonly Traffic First,Second;
            public readonly long Time;
            public Meeting(Traffic a,Traffic b,long time,long seasonStart)
            {
                // Primary keeps the replay. Never expose a player's army on
                // the public NPC record, even if the player has a higher ID.
                // Rotate the opening side each dispatch wave so mirrored
                // lineups do not always grant initiative to the same nation.
                bool reverse=((time-seasonStart)/150000&1)!=0;
                bool flip=(a.Npc==null)==(b.Npc==null)?(a.Seat>b.Seat)!=reverse:a.Npc!=null;
                First=flip?b:a;Second=flip?a:b;Time=time;
            }
        }

        long MarchBoundary(long at)
        {
            if(NextAssist>0)at=Math.Min(at,NextAssist);
            foreach(var p in Profiles)
            for(int slot=0;slot<WarCompany.ColumnCount;slot++)
            {
                var r=p.Company.RunAt(slot);
                if(r==null||r.Phase>=4)continue;
                if(r.WaitingRefill)
                {
                    // The next job can change lane timings. Catch-up must stop
                    // at the real completion instant before the new march.
                    foreach(var j in p.Company.Jobs)
                        if(!j.Build&&j.End>Now)at=Math.Min(at,j.End);
                    continue;
                }
                if(r.ContactWith!=0)at=Math.Min(at,r.ContactEnd);
                else if(r.Phase!=2&&r.End>Now)at=Math.Min(at,r.End);
                else if(r.Phase==2&&r.AidStart==0)at=Math.Min(at,Now+1000);
            }
            return at;
        }

        static bool Escorting(WarUnit unit,bool ferry)=>WarData.Domain(unit.Kind)==1&&(!ferry||unit.Kind!=4);

        bool FindContact(long until,out Meeting best)
        {
            best=default;
            // Leave enough time for the last possible encounter before reset.
            until=Math.Min(until,End-60000);
            if(until<Now||Expeditions.Count+Profiles.Count<2)return false;
            tracks??=new List<Traffic>();
            int count=0;
            void Add(WarExpedition npc,WarCompany c,bool fleet=false,int column=0)
            {
                if(count==tracks.Count)tracks.Add(new Traffic());
                if(tracks[count].Trace(npc,c,fleet,Now,until,column))count++;
            }
            foreach(var e in Expeditions)
            {
                if(e.Phase==1||e.AssistStart>0||e.ContactWith!=0||e.Count<=0||e.ReliefStart>0||e.ClearUntil>until)continue;
                if(e.Site>=0&&Sites[e.Site].Counter==e.Seat)continue;
                Add(e,null);
            }
            foreach(var p in Profiles)
            for(int slot=0;slot<WarCompany.ColumnCount;slot++)
            {
                var c=p.Company;
                var r=c.RunAt(slot);
                if(r==null||r.WaitingRefill||r.Phase!=0&&r.Phase!=3||r.ContactWith!=0||r.Partner>=0||r.AidStart>0||r.HomeCallId>0||
                   r.Early||r.Practice||r.Mission==11||r.Squad.Count==0||r.ClearUntil>until)continue;
                if(r.Fleet is {Count:>1})
                {
                    bool ferry=r.Path.Exists(point=>point.Mode==WarLeg.Transport);
                    bool sea=false,main=false;
                    foreach(var u in r.Squad)
                    {
                        if(Escorting(u,ferry))sea=true;
                        else main=true;
                    }
                    if(main)Add(null,c,false,slot);
                    if(sea)Add(null,c,true,slot);
                }
                else Add(null,c,false,slot);
            }
            for(int i=0;i<count;i++)
            for(int j=i+1;j<count;j++)
            {
                var a=tracks[i];var b=tracks[j];
                var sa=Seats[a.Seat];var sb=Seats[b.Seat];
                if(sa.Nation==sb.Nation||a.Company!=null&&b.Company!=null&&(!sa.Pvp||!sb.Pvp))continue;
                long dt=a.Meet(b);
                if(dt==long.MaxValue)continue;
                var pair=new Meeting(a,b,Now+dt,Start);
                if(best.First==null||pair.Time<best.Time||pair.Time==best.Time&&
                   (pair.First.Seat<best.First.Seat||pair.First.Seat==best.First.Seat&&pair.Second.Seat<best.Second.Seat))best=pair;
            }
            return best.First!=null;
        }
    }
}
