using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast
{
    public static partial class WarRules
    {
        public static bool Duel(WarCompany c,WarRun r)=>r.Partner>=0&&r.Partner/32!=c.Seat/32;
        public static int Foot(WarCompany c)=>c.Units.Count(u=>u.Kind==0)+c.Jobs.Count(j=>!j.Build&&j.Kind==0);
        public static int Relief(WarCompany c)=>Math.Max(0,(2-Foot(c))*80-c.Gold-c.Tickets);
        public static string Gate(WarFront w,WarCompany c,int m,int site=-1)
        {
            if(m<0||m>=WarData.Missions.Length||m==14)return "계약을 선택하세요.";
            if(m==11)return Relief(c)>0?null:"병력과 자금이 부족할 때만 가능합니다.";
            if(m==9||m==10)return null;
            if(c.Stage==0&&m!=0)return "첫 보급로 호위를 완료하세요.";
            if(m>=2&&c.Stage<2)return "풍차 초소를 먼저 점령하세요.";
            if(site>=0&&m==7)return w.Phase>=2?null:"보급로 차단은 2구간부터 가능합니다.";
            if(site>=0&&m==6)return c.Level(4)>0?null:"공군기지가 필요합니다.";
            if((m==2||m==8)&&c.Level(2)==0)return "군수공장이 필요합니다.";
            if((m==4||m==5)&&(w.Phase<2||c.Level(3)<1||c.Rep<10))return "2구간 · 해군기지 · 평판 10";
            if((m==6||m==7)&&(w.Phase<3||c.Rep<32))return "3구간 · 평판 32";
            if(m==7&&c.Level(4)<1)return "공군기지가 필요합니다.";
            if(m==8&&c.FortDay==w.Day)return "오늘 요새 보수를 받았습니다. 모의전을 이용하세요.";
            if(m==12&&w.Phase<4)return "4구간에 중앙 수도가 열립니다.";
            return null;
        }

        public static int Payout(WarFront w,WarCompany c,int m,int site,bool bonus,bool support=true)
        {
            if(m<0||m>=WarData.Reward.Length)return 0;
            if(m==c.Stage&&m<2&&site<0)return bonus?0:m==0?360:420;
            bool capital=site==21;
            int value=WarData.Reward[m];
            if(site>=0)
            {
                if(capital)return bonus?0:m==3?500:c.CapitalDay==w.Day?660:2000;
                switch(m)
                {
                    case 0:value=400;break;
                    case 1:value=700;break;
                    case 2:value=900;break;
                    case 3:value=600;break;
                    case 5:value=1000;break;
                    case 6:value=900;break;
                    case 7:value=500;break;
                }
            }
            int partner=w.Seats[c.Seat].Partner;
            if(m>=8||partner>=0&&partner/32!=c.Seat/32)return bonus?0:value;
            if(!bonus)
            {
                if(!support||site>=0)return value;
                int left=Math.Max(0,(w.Profile(c.Seat)?.Threshold??0)-c.CatchupGold);
                return value+Math.Min(left,(int)(value*(w.Reward(c.Seat)-1)));
            }
            return c.Bonuses>=3?0:w.Duration==28?80:m<4||site>=0&&m==7?480:680;
        }

        // Road costs, pace and bypass offsets use travel units, not map coordinates.
        static float Dist(WarPoint a,WarPoint b)=>(float)Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y))/WarFront.MapScale;
        public static WarPoint Goal(WarFront w,WarCompany c,int m,int site,int target)
            =>Goal(w,w.Seats[c.Seat],m,site,target);
        static WarPoint Goal(WarFront w,WarSeat seat,int m,int site,int target)
        {
            if(site>=0&&site<w.Sites.Count)return new WarPoint(w.Sites[site].X,w.Sites[site].Y);
            if(target>=0&&target<w.Seats.Count)return new WarPoint(w.Seats[target].X,w.Seats[target].Y);
            if(w.MapVersion>=2&&(m==0||m==1||m==10||m==11))
                return LocalDestination(w,seat,m);
            if(w.MapVersion>0&&m>=2&&m<=8)
            {
                var point=w.MapVersion==1?WarFront.LegacyContractPoint(seat.Nation,m):WarFront.ContractPoint(seat.Nation,m);
                return new WarPoint(point.X,point.Y);
            }
            int k=(m*3+seat.Nation*7)%21;
            var s=w.Sites[k];
            float f=m==0?.12f:m==1?.27f:m==10||m==11?.08f:m==9?0:.72f;
            return new WarPoint(seat.X+(s.X-seat.X)*f,seat.Y+(s.Y-seat.Y)*f);
        }
        // The strategic terrain and NPC columns use the same road polylines.
        // The last six bridges to the capital are drawn separately and never
        // provide an AI shortcut through the locked objective.
        internal sealed partial class NpcRoads
        {
            const int Border=96,Islands=Border+21,Count=Islands+3*4;
            readonly WarPoint[] points=new WarPoint[Count];
            readonly byte[,] next=new byte[Count,Count];
            readonly Dictionary<(int,int),WarPoint[]> bends=new();
            internal readonly List<(WarPoint[] Line,bool Bridge)> Links=new();

            public NpcRoads(WarFront world)
            {
                foreach(var s in world.Seats)points[s.Id]=new WarPoint(s.X,s.Y);
                for(int i=0;i<21;i++)points[Border+i]=new WarPoint(world.Sites[i].X,world.Sites[i].Y);
                var cost=new float[Count,Count];
                for(int i=0;i<Count;i++)
                for(int j=0;j<Count;j++)
                    if(i!=j)cost[i,j]=float.PositiveInfinity;

                void Road(int a,int b)
                {
                    var from=points[a];var to=points[b];
                    bool bridge=a>=Border||b>=Border;
                    // Sample a shallow quadratic through the foothills. Bound
                    // its offset so branches stay inside their own road corridor.
                    int arc=((a*37+b*73)%19)-9;
                    var line=new[]{from,to};
                    if(!bridge&&Math.Abs(arc)>1)
                    {
                        float dx=to.X-from.X,dy=to.Y-from.Y;
                        WarPoint Bend(float t)
                        {
                            float offset=arc*.012f*4*t*(1-t);
                            return new WarPoint(from.X+dx*t-dy*offset,from.Y+dy*t+dx*offset);
                        }
                        var p=Bend(.25f);var q=Bend(.5f);var r=Bend(.75f);
                        bends[(a,b)]=new[]{p,q,r};
                        bends[(b,a)]=new[]{r,q,p};
                        line=new[]{from,p,q,r,to};
                    }
                    Links.Add((line,bridge));
                    float length=0;
                    for(int i=1;i<line.Length;i++)length+=Dist(line[i-1],line[i]);
                    Connect(a,b,line,bridge,length);
                    cost[a,b]=cost[b,a]=length;
                    next[a,b]=(byte)b;
                    next[b,a]=(byte)a;
                }
                for(int n=0;n<3;n++)
                {
                    int home=n*32,border=Border+n*7,first=Islands+n*4;
                    foreach(var link in WarFront.MainlandRoads(world,n))Road(link.A,link.B);
                    for(int k=0;k<5;k++)Road(border+k,border+k+2);
                    Road(border+4,border+5);
                    Road(border,home+23);
                    Road(border+1,((n+1)%3)*32+8);
                    int i=first;
                    foreach(int mission in new[]{2,7,3,8})
                    {
                        var p=WarFront.ContractPoint(n,mission);
                        points[i]=new WarPoint(p.X,p.Y);
                        Road(i==first?home+6:i-1,i);
                        i++;
                    }
                }

                ConnectCapital(world);
                // Geography is fixed for this front. Compute the first hop for
                // each pair once, even when catching up on many days of orders.
                for(int k=0;k<Count;k++)
                for(int i=0;i<Count;i++)
                {
                    if(float.IsInfinity(cost[i,k]))continue;
                    for(int j=0;j<Count;j++)
                    {
                        float candidate=cost[i,k]+cost[k,j];
                        if(candidate>=cost[i,j])continue;
                        cost[i,j]=candidate;
                        next[i,j]=next[i,k];
                    }
                }
            }

            public List<WarPoint> Path(WarSeat army,int mission,int site,int target)
            {
                int node=army.Id,first=Islands+army.Nation*4;
                int end=target>=0?target:site>=0?Border+site:mission switch
                {
                    2=>first,3=>first+2,8=>first+3,
                    5 or 6=>army.Nation*32+1,
                    _=>throw new ArgumentOutOfRangeException(nameof(mission))
                };
                var path=new List<WarPoint>();
                int legs=0;
                while(true)
                {
                    path.Add(points[node]);
                    if(node==end)break;
                    if(++legs>=Count)throw new InvalidOperationException("Disconnected NPC road network");
                    int to=next[node,end];
                    if(bends.TryGetValue((node,to),out var turns))path.AddRange(turns);
                    node=to;
                }
                // Sail to the port from the coastal road. Landing parties
                // continue to the outpost after embarking at the port.
                if(mission==5||mission==6)
                {
                    var port=WarFront.ContractPoint(army.Nation,6);
                    path.Add(new WarPoint(port.X,port.Y));
                    if(mission==5)
                    {
                        var beach=WarFront.ContractPoint(army.Nation,5);
                        path.Add(new WarPoint(beach.X,beach.Y));
                    }
                }
                return path;
            }
        }

        internal static List<WarPoint> ExpeditionRoute(WarFront w,WarSeat army,int m,int site,int target)
        {
            if(m==7)return new List<WarPoint>{new WarPoint(army.X,army.Y),Goal(w,army,m,site,target)};
            w.Roads??=new NpcRoads(w);
            return w.Roads.Path(army,m,site,target);
        }

        // NPC waves and emergency responses keep their existing clocks. Most
        // NPCs cross the map at the time cap. Short player routes need a faster
        // distance rate to match that pace without waiting for an NPC wave slot.
        internal const int MarchTimeMultiplier=4;
        const int PlayerMarchTimeMultiplier=2;
        public static int Travel(WarFront w,WarCompany c,WarRun r)
        {
            if(AttackObjective(r))
            {
                int slot=AssaultColumn(c,r.Site,r.Target);
                var active=c.RunAt(slot);
                if(active!=r&&active is {Phase:2,ContactWith:0}&&SameObjective(r,active))
                {
                    double distance=Math.Max(Length(r.Path),r.Fleet==null?0:Length(r.Fleet))*WarFront.MapScale;
                    return MarchTimeMultiplier*Math.Clamp((int)Math.Ceiling(distance/12),1,3);
                }
            }
            return RouteSeconds(w,c,r,c.Stage==r.Mission);
        }

        static int RouteSeconds(WarFront w,WarCompany c,WarRun r,bool first)
        {
            // Local contracts have fixed times in seconds, independent of distance.
            if(r.Mission==9)return 0;
            if(r.Mission==11)return 45;
            if(r.Mission==10)return 5;
            if(r.Mission==0&&first)return 15;
            if(r.Mission==1&&first)return 18;
            float pace=r.Squad.Count==0?2:r.Squad.Max(u=>u.Kind==11?3.4f:WarData.Domain(u.Kind)==2?.65f:WarData.Domain(u.Kind)==1?1.7f:2.55f);
            if(w.Has(c.Seat/32,1)&&pace>2)pace*=.95f;
            float seconds=0;
            for(int i=1;i<r.Path.Count;i++)
            {
                float rate=r.Path[i].Mode switch
                {
                    WarLeg.Transport or WarLeg.Fleet=>1.7f,
                    WarLeg.Air=>.65f,
                    _=>pace
                };
                seconds+=Dist(r.Path[i-1],r.Path[i])*rate;
            }
            // The slower branch sets the rendezvous time.
            if(r.Fleet?.Count>1)seconds=Math.Max(seconds,Length(r.Fleet)*1.7f);
            if(r.Site==21&&!w.Has(c.Seat/32,6))seconds+=12*pace;
            int travel=PlayerMarchTimeMultiplier*Math.Max(10,(int)Math.Ceiling(seconds*(r.Safe?1.25f:1)));
            return Math.Min(WarFront.MaxMarchSeconds,travel);
        }
        internal static void Position(WarRun r,long now)
        {
            if(r.WaitingRefill)return;
            float t=(float)(now-r.Start)/Math.Max(1,r.End-r.Start);
            t=Math.Min(1,Math.Max(0,t));
            if(r.Phase==3)t=1-t;
            PlaceOnRoute(r,t);
        }
        static float Length(List<WarPoint> path,int start=0)
        {
            float length=0;
            for(int i=start+1;i<path.Count;i++)length+=Dist(path[i-1],path[i]);
            return length;
        }
        static void Sample(List<WarPoint> path,int start,float t,out float x,out float y,out int leg)
        {
            start=Math.Max(0,Math.Min(start,path.Count-1));
            float d=t*Length(path,start);
            for(int i=start+1;i<path.Count;i++)
            {
                var a=path[i-1];var b=path[i];
                float part=Dist(a,b);
                if(d<=part||i==path.Count-1)
                {
                    float f=part>0?Math.Min(1,d/part):1;
                    if(t>=1){x=path[path.Count-1].X;y=path[path.Count-1].Y;leg=path.Count-1;return;}
                    x=a.X+(b.X-a.X)*f;y=a.Y+(b.Y-a.Y)*f;leg=i;return;
                }
                d-=part;
            }
            x=path[start].X;y=path[start].Y;leg=start;
        }
        static void PlaceOnRoute(WarRun r,float t)
        {
            if(r.Path.Count==0)return;
            bool resumed=r.Phase==0&&r.CompletedLeg>0;
            if(r.Phase==0&&r.Ambush)t*=.5f;
            Sample(r.Path,resumed?r.Junction:0,t,out r.X,out r.Y,out r.Leg);
            if(r.Fleet?.Count>1)
                Sample(r.Fleet,0,resumed?.5f+.5f*t:t,out r.FleetX,out r.FleetY,out r.FleetLeg);
        }
        internal static void RemapRoutes(WarFront old,WarFront layout)
        {
            // Anchored waypoints keep their exact identities. Patrol bypasses,
            // ambush sites and recall points between them follow the surrounding
            // landmarks, including when migrating the original 100 x 100 map.
            int scale=old.MapVersion==0?WarFront.MapScale:1;
            WarPoint Relocate(WarPoint point)
            {
                double dx=0,dy=0,total=0;
                bool Anchor(float x,float y,float nextX,float nextY)
                {
                    double u=point.X-x,v=point.Y-y,d=u*u+v*v;
                    if(d<.000001)return true;
                    double weight=1/(d*d);
                    dx+=(nextX-x*scale)*weight;dy+=(nextY-y*scale)*weight;total+=weight;
                    return false;
                }
                foreach(var s in old.Seats)
                {
                    var next=layout.Seats[s.Id];
                    if(Anchor(s.X,s.Y,next.X,next.Y))return new WarPoint(next.X,next.Y);
                }
                foreach(var s in old.Sites)
                {
                    var next=layout.Sites[s.Id];
                    if(Anchor(s.X,s.Y,next.X,next.Y))return new WarPoint(next.X,next.Y);
                }
                if(old.MapVersion==1)
                for(int n=0;n<3;n++)
                for(int m=2;m<=8;m++)
                {
                    var from=WarFront.LegacyContractPoint(n,m);
                    var to=WarFront.ContractPoint(n,m);
                    if(Anchor(from.X,from.Y,to.X,to.Y))return new WarPoint(to.X,to.Y);
                }
                float Map(float value,double delta)=>Math.Max(0,Math.Min(WarFront.MapSize,value*scale+(float)(delta/total)));
                return new WarPoint(Map(point.X,dx),Map(point.Y,dy));
            }

            // NPCs and players joining an NPC battle use the shared road graph.
            // Rebuild their legs on the new roads, trimming early returns at the
            // closest point on the route instead of completing a cancelled trip.
            List<WarPoint> Road(int seat,int mission,int site,int target,List<WarPoint> path,bool returning)
            {
                var road=ExpeditionRoute(layout,layout.Seats[seat],mission,site,target);
                if(!returning||path.Count<2)return road;
                var end=path[path.Count-1];
                if(Dist(end,Goal(old,old.Seats[seat],mission,site,target))<.0001f)return road;
                var turn=Relocate(end);
                int leg=1;
                float best=float.PositiveInfinity;
                var nearest=road[0];
                for(int i=1;i<road.Count;i++)
                {
                    var a=road[i-1];var b=road[i];
                    float dx=b.X-a.X,dy=b.Y-a.Y;
                    float t=((turn.X-a.X)*dx+(turn.Y-a.Y)*dy)/Math.Max(.0001f,dx*dx+dy*dy);
                    t=Math.Min(1,Math.Max(0,t));
                    var p=new WarPoint(a.X+dx*t,a.Y+dy*t);
                    float d=Dist(p,turn);
                    if(d<best){leg=i;nearest=p;best=d;}
                }
                road.RemoveRange(leg,road.Count-leg);
                road.Add(nearest);
                return road;
            }

            foreach(var profile in old.Profiles)
            {
                var c=profile.Company;
                var r=c?.Run;
                if(r==null)continue;
                var home=layout.Seats[c.Seat];
                if(r.Path.Count<2)
                {
                    r.Path=new List<WarPoint>{new WarPoint(home.X,home.Y)};
                    r.X=home.X;r.Y=home.Y;
                    continue;
                }
                if(r.AidStart>0)r.Path=Road(c.Seat,r.Mission,r.Site,r.Target,r.Path,r.Phase>=3);
                else
                {
                    int last=r.Path.Count-1;
                    var goal=Goal(old,c,r.Mission,r.Site,r.Target);
                    r.Path[0]=new WarPoint(home.X,home.Y);
                    for(int i=1;i<=last;i++)
                        r.Path[i]=i==last&&Dist(r.Path[i],goal)<.0001f
                            ?Goal(layout,c,r.Mission,r.Site,r.Target):Relocate(r.Path[i]);
                }
                if(r.Phase==0||r.Phase==3)Position(r,old.Now);
                else PlaceOnRoute(r,r.Phase==4 ? 0 : r.Encounter ? .5f : 1);
            }
            foreach(var e in old.Expeditions)
            {
                if(e.ReliefStart<=0||e.JointAttack)
                {
                    e.Path=Road(e.Seat,e.Mission,e.Site,e.Target,e.Path,e.Phase==2);
                    continue;
                }
                // Rapid relief goes directly to the actual battle, including
                // private encounters at the midpoint of a player's route.
                var home=layout.Seats[e.Seat];
                var caller=old.Player(e.ReliefFor);
                var r=caller?.Run;
                var goal=Relocate(e.Path[e.Path.Count-1]);
                if(e.Phase<2&&e.ReliefHome)
                    goal=new WarPoint(layout.Seats[e.ReliefFor].X,layout.Seats[e.ReliefFor].Y);
                else if(e.Phase<2&&r!=null&&ReliefStart(caller,false)==e.ReliefStart)
                    goal=new WarPoint(r.X,r.Y);
                e.Path=new List<WarPoint>{new WarPoint(home.X,home.Y),goal};
            }
        }
        static void CutRoute(WarRun r)
        {
            static void Trim(List<WarPoint> route,int leg,float x,float y)
            {
                if(route==null||route.Count<2)return;
                int i=Math.Max(1,Math.Min(leg,route.Count-1));
                var mode=route[i].Mode;
                route.RemoveRange(i,route.Count-i);
                route.Add(new WarPoint(x,y,mode));
            }
            Trim(r.Path,r.Leg,r.X,r.Y);
            Trim(r.Fleet,r.FleetLeg,r.FleetX,r.FleetY);
        }
        internal static long DetourDelay(long travel)=>Math.Max(10000L*PlayerMarchTimeMultiplier,travel/4);
        static string Detour(WarFront w,WarCompany c)
        {
            var r=c.ActiveRun;
            if(r==null||r.Phase!=1||!r.Encounter||w.Closing)return "조우전 배치 중에만 우회할 수 있습니다.";
            // Split the active edge at contact. A bypass may use only another
            // mapped road or a navigable sea leg, never an arbitrary offset.
            SplitMarch(r);
            Bypass(w,c,r);
            r.Duration+=DetourDelay(r.Duration);
            r.Safe=true;
            ResumeRoute(r,w.Now,"적 순찰대 우회 중");
            return null;
        }
        static void SplitMarch(WarRun r)
        {
            int i=Math.Max(1,Math.Min(r.Leg,r.Path.Count-1));
            r.Path.Insert(i,new WarPoint(r.X,r.Y,r.Path[i].Mode));
            r.Junction=i;
        }
        static void ResumeRoute(WarRun r,long at,string message)
        {
            if(!r.Safe)SplitMarch(r);
            r.Phase=0;r.Start=at;r.End=at+r.Duration-r.CompletedLeg;
            r.Encounter=false;r.Ready=false;r.Battle=null;r.Message=message;
            WarCombat.Recommend(r);
        }
        public static void RestoreSlots(WarCompany c,WarRun r)
        {
            var available=new List<WarUnit>(r.Squad);
            foreach(var u in available)u.Slot=-1;
            foreach(var saved in c.Formation)
            {
                var u=available.Find(x=>x.Kind==saved.Kind);if(u==null)continue;
                u.Slot=saved.Slot;u.Order=saved.Order;available.Remove(u);
            }
        }

        // Only original survivors can continue wounded. A reserve keeps its
        // own health, XP and ready time and passes the usual dispatch checks.
        static WarUnit DispatchUnit(WarCompany c,int id,WarRun prior)
        {
            var live=c.Units.Find(u=>u.Id==id);
            if(live==null)return null;
            var copy=live.Copy();
            if(prior==null)return copy;
            var survivor=prior.Squad.Find(u=>u.Id==id&&u.Health>0);
            if(survivor==null)return copy;
            copy.Health=survivor.Health;
            copy.Ready=0;
            return copy;
        }

        static string March(WarFront w,WarCompany c,WarCommand cmd,WarRun prior=null,bool checkTarget=false)
        {
            if(c.ActiveRun!=null||w.Closing)return "이미 출발했거나 시즌 종료 정산 중입니다.";
            int m=cmd.A,site=cmd.B,target=cmd.C;
            var error=Gate(w,c,m,site);
            if(error!=null)return error;
            if(site< -1||site>=w.Sites.Count||target< -1||target>=96)return "유효하지 않은 목표입니다.";
            if(cmd.Via?.Length>0&&(c.Stage<2||m==9||m==10||m==11||cmd.Via.Length>3||
                cmd.Via.Distinct().Count()!=cmd.Via.Length||cmd.Via.Any(i=>i<0||i>=w.Sites.Count||i==site||i==21&&w.Phase<4)))
                return "서로 다른 경유지를 최대 3곳 선택하세요.";
            if((m==13)!=(target>=0)||site>=0&&(target>=0||c.Stage<2)||m==12&&site!=21)return "작전 목표를 확인하세요.";
            int p=w.Seats[c.Seat].Partner;
            if(p>=0&&cmd.Column!=0)return "동반 작전은 1부대로 출발하세요.";
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var busy=c.RunAt(i);
                if(busy?.AidDetour==true)busy=c.SuspendedAt(i);
                if(busy==null||busy.Phase>=3||busy.AidStart>0)continue;
                if(busy.Mission==m&&(busy.Early||m==8||m==11))
                    return "다른 부대가 이미 이 특별 임무를 수행 중입니다.";
            }
            var other=p>=0?w.Player(p)?.Run:null;
            var r=new WarRun{Mission=m,Site=site,Target=target,Partner=p,Practice=m==9,Day=w.Day,Start=w.Now,Safe=cmd.Text=="safe",National=site>=0};
            int slot=AttackObjective(r)?AssaultColumn(c,site,target):-1;
            var group=AssaultOrder(c,slot);
            if(group!=null)
            {
                if(group.Mission!=m)return "같은 목표에 출진한 부대와 동일한 임무를 선택하세요.";
                if(group.Retreat||group.Battle?.Retreat==true)return "선발대가 철수 중입니다.";
                if(site>=0?w.Sites[site].Attacker!=c.Seat:
                    w.Seats[c.Seat].Target!=target||w.Seats[target].Defending!=c.Seat)
                    return "기존 작전이 종료되었습니다.";
                r.Joint=true;
                for(int i=0;i<WarCompany.ColumnCount;i++)
                    if(AssaultOrder(c,i) is {} member&&SameObjective(r,member))
                        r.DispatchIndex=Math.Max(r.DispatchIndex,member.DispatchIndex+1);
            }
            if(p>=0)
            {
                if(m>=8&&m!=12||c.Stage<2)return "독립 원정 전 동반 작전을 해제하세요.";
                if(other!=null&&(other.Mission!=m||other.Site!=site||other.Partner!=c.Seat||other.Phase>1))return "상대와 같은 임무에 합류하세요.";
                if(Duel(c,r)&&(site<0||m!=1&&m!=2&&m!=12))return "대항전은 적국 영토 점령을 선택하세요.";
            }
            if(site>=0)
            {
                var s=w.Sites[site];
                bool mine=s.Nation==c.Seat/32;
                if(Duel(c,r))
                {
                    if(s.Nation!=p/32&&s.Nation!=c.Seat/32||other==null&&mine)return "공격 측이 상대의 거점에 먼저 출발해야 합니다.";
                }
                else if(mine&&m!=3&&m!=0||!mine&&(m==0||m==3))return "거점 소유국이 변경되었습니다.";
                if(site==21&&m!=12&&m!=3||site!=21&&(m>3&&m!=5&&m!=6&&m!=7))return "이 거점에 없는 계약입니다.";
                if(m==2&&s.Previous!=(Duel(c,r)&&mine?p/32:c.Seat/32)||m==5&&s.Kind!=2)return "탈환 또는 상륙 대상이 아닙니다.";
                r.Capture=!mine&&(m==1||m==2||m==5||m==12);
            }
            if(checkTarget)
            {
                if(group!=null)return null;
                if(m==13)return w.Seats[target].AI?w.RaidNpc(c,target,true):w.Raid(c.Seat,target,true);
                return site>=0?w.Reserve(c.Seat,site,true):null;
            }
            if(m!=11)
            {
                if(cmd.Ids==null||cmd.Ids.Length<1||cmd.Ids.Length>8)return "파견할 병력 1~8개를 선택하세요.";
                foreach(int id in cmd.Ids)
                {
                    var unit=DispatchUnit(c,id,prior);
                    if(unit==null||unit.Ready>w.Now||unit.Guard||Away(c,id)||r.Squad.Exists(u=>u.Id==id))return "준비된 병력만 편성할 수 있습니다.";
                    r.Squad.Add(unit);
                }
                WarCombat.Recommend(r);
                var e=ValidateAssault(c,r);if(e!=null)return e;
            }
            if(m==13&&group==null)
            {
                error=w.Seats[target].AI?w.RaidNpc(c,target):w.Raid(c.Seat,target);
                if(error!=null)return error;
            }
            if(m==13&&group!=null)
            {
                r.Defenses=group.Defenses;r.Guards=group.Guards;
            }
            else if(m==13&&w.Seats[target].AI)WarNpcTactics.BuildBase(r,w.Seats[target]);
            else if(m==13||m==9)
            {
                var defender=m==9?c:w.Player(target);
                r.Defenses=defender.Buildings.Where(b=>b.Level>0).Select(b=>b.Copy()).ToList();
                r.Guards=defender.Units.Where(u=>u.Guard&&u.Ready<=w.Now).Select(u=>u.Copy()).ToList();
            }
            if(site>=0&&group==null){error=w.Reserve(c.Seat,site);if(error!=null)return error;}
            r.Pay=Payout(w,c,m,site,false);r.Bonus=Payout(w,c,m,site,true);
            r.Support=r.Pay-Payout(w,c,m,site,false,false);
            if(Duel(c,r)&&!r.Capture)r.Pay=site==21?500:600;
            r.Early=m==c.Stage&&m<2&&site<0;
            r.Merit=r.Early?1:m>=8||site==21||Duel(c,r)?0:(m<4||site>=0&&m==7?1:m<6?2:3)*(w.Duration==14?2:1);
            r.Original=r.Squad.Count;
            r.Via=cmd.Via?.ToArray();
            Plan(w,c,r,r.Via);
            r.Duration=Travel(w,c,r)*1000L;r.End=r.Start+r.Duration;
            if(prior==null)r.Ambush=!r.Safe&&p<0&&site<0&&m>=2&&m<=6&&++c.Sorties%4==0;
            else
            {
                // Continue the original contract without rerolling its ambush
                // or increasing its offer when the defense crosses midnight.
                r.Day=prior.Day;r.Pay=prior.Pay;r.Bonus=prior.Bonus;r.Merit=prior.Merit;
                r.Support=prior.Support;r.Early=prior.Early;
                r.Ambush=prior.Ambush||prior.Encounter;
            }
            if(r.Ambush)r.End-=r.Duration/2;
            c.ActiveRun=r;c.Log=null;
            if(AttackObjective(r))
            {
                if(group!=null&&group.NpcAssaultId==0)IdentifyAssault(w,c,group);
                r.NpcAssaultId=group?.NpcAssaultId??NextAssaultId(w,c);
            }
            if(group!=null)
            {
                group.Joint=true;
                StageAssaults(w,c);
                w.RedirectNpcAssault(c,r);
            }
            return null;
        }
    }
}
