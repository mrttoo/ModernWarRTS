using System.Collections.Generic;

namespace Coast
{
    // A private company can reveal a muzzle flash, never its route or roster.
    [System.Serializable] public struct WarFireSignal
    {
        public float X,Y;
        public long Until;
    }

    public sealed partial class WarFront
    {
        static long ExposureEnd(long start,int shot)=>start+shot*TickMs+WarSight.ExposureSeconds*1000;

        void Reveal(WarExpedition e,long until)
        {
            if(e==null||e.Phase!=1||e.ExposedUntil>=until||e.Path.Count<2)return;
            var p=e.Sample(Now);
            if(WarCover.At(p.X,p.Y)==WarCover.Forest)e.ExposedUntil=until;
        }

        // LastShot is a battle tick, not the current poll time. A late poll,
        // replay or a second observer must never extend a firing signature.
        internal void RevealFire(WarCombat battle,long start,WarRun lead=null,WarRun rival=null,
            WarExpedition attacker=null,WarExpedition defender=null)
        {
            foreach(var actor in battle.Actors)
            {
                if(actor.LastShot<=0||actor.Kind<0||actor.Domain!=0||actor.Objective)continue;
                long until=ExposureEnd(start,actor.LastShot);
                if(until<=Now)continue;
                var run=actor.Enemy?rival:lead;
                var npc=actor.Enemy?defender:attacker;
                if(actor.Support>0)
                {
                    int seat=actor.Support-1;
                    npc=actor.NpcRelief?Expeditions.Find(e=>e.Seat==seat):null;
                    var company=actor.NpcRelief?null:Player(seat);
                    run=company?.RunAt(actor.SupportColumn);
                    // Public NPC support records use wave-local slots. Match the
                    // actual dispatch instead of exposing an unrelated first column.
                    if(company!=null&&attacker!=null)
                    {
                        run=null;
                        for(int slot=0;slot<WarCompany.ColumnCount;slot++)
                        {
                            var aid=company.RunAt(slot);
                            if(aid?.AidSeat!=attacker.Seat||aid.AidStart!=start||aid.Phase!=2)continue;
                            run=aid;
                            break;
                        }
                    }
                }
                if(run!=null&&!run.Practice&&run.ExposedUntil<until&&WarCover.At(run.X,run.Y)==WarCover.Forest)
                    run.ExposedUntil=until;
                Reveal(npc,until);
            }
        }
    }

    // Strategic coordinates run from 0 to MapSize. The simulation always keeps
    // every column. Only player views, tracking and targeting use this list.
    internal sealed class WarSight
    {
        internal const int ForestRange=40;
        internal const int ExposureSeconds=5;
        internal readonly List<WarFireSignal> Signals=new();
        const int GroundRange=80,HighRange=120;
        internal static int UnitRange(bool aircraft,bool elevated)=>aircraft||elevated?HighRange:GroundRange;
        internal readonly List<(float x,float y,int radius,bool airborne)> Sources=new();
        internal readonly List<WarExpedition> Forces=new();
        readonly bool[] tracked=new bool[96];
        internal bool Tracked(int seat)=>(uint)seat<tracked.Length&&tracked[seat];

        internal bool Sees(float x,float y,bool concealed=false,bool airborne=false)
        {
            foreach(var s in Sources)
            {
                float dx=x-s.x,dy=y-s.y;
                int range=concealed?System.Math.Min(s.radius,ForestRange):s.radius;
                if(dx*dx+dy*dy<=range*range&&(airborne||s.airborne||WarCover.ClearSight(s.x,s.y,x,y)))return true;
            }
            return false;
        }

        void Scout(float x,float y,int domain,bool hasAircraft)
        {
            int range=UnitRange(hasAircraft,domain==0&&WarCover.At(x,y)==WarCover.Hill);
            Sources.Add((x,y,range,hasAircraft||domain==2));
        }

        static int ColumnDomain(WarExpedition e,int leg)
        {
            int kind=WarData.Domain(e.Kind);
            if(kind!=0)return kind;
            if(e.ReliefStart>0&&!e.JointAttack&&e.Phase!=1)return 2;
            return e.LegDomain(System.Math.Min(leg,e.Path.Count-1));
        }

        internal void Refresh(WarFront world,WarCompany company,long time)
        {
            Sources.Clear();
            Forces.Clear();
            Signals.Clear();
            System.Array.Clear(tracked,0,tracked.Length);
            if(company==null||world==null)return;
            int nation=world.Seats[company.Seat].Nation;
            foreach(var b in world.Seats)
            {
                if(b.Nation!=nation)continue;
                Sources.Add((b.X,b.Y,60+10*b.Level,false));
                tracked[b.Id]=true;
            }
            foreach(var s in world.Sites)
                if(s.Nation==nation)Sources.Add((s.X,s.Y,s.Kind==4?165:95,false));

            for(int slot=0;slot<WarCompany.ColumnCount;slot++)
            {
                var r=company.RunAt(slot);
                if(r==null||r.Phase==4||r.WaitingRefill||r.Practice||r.Squad.Count==0)continue;
                if(time>world.Now&&r.Phase is 0 or 3&&r.Path.Count>=2)
                {
                    r=r.MarchView();
                    WarRules.Position(r,time);
                }
                int route=r.Path.Count<2?0:WarRules.MarchDomain(r,false);
                if(route==0&&!r.Squad.Exists(u=>WarData.Domain(u.Kind)==0))route=WarData.Domain(r.Squad[0].Kind);
                Scout(r.X,r.Y,route,r.Squad.Exists(u=>WarData.Domain(u.Kind)==2));
                if(r.Fleet is {Count:>1})Sources.Add((r.FleetX,r.FleetY,90,false));
            }
            // Collect every observer first so list order cannot affect detection.
            foreach(var e in world.Expeditions)
            {
                if(e.Count<=0||e.Path.Count<2||world.Seats[e.Seat].Nation!=nation)continue;
                var p=e.Locate(time,out int leg);
                int domain=ColumnDomain(e,leg);
                Scout(p.X,p.Y,domain,WarData.Domain(e.Kind)==2);
            }
            foreach(var e in world.Expeditions)
            {
                if(e.Path.Count<2)continue;
                if(world.Seats[e.Seat].Nation!=nation)
                {
                    var p=e.Locate(time,out int leg);
                    int domain=ColumnDomain(e,leg);
                    bool hidden=domain==0&&time>=e.ExposedUntil&&WarCover.At(p.X,p.Y)==WarCover.Forest;
                    if(!Sees(p.X,p.Y,hidden,domain==2))continue;
                }
                Forces.Add(e);
                tracked[e.Seat]=true;
            }
            // The server filters hostile player signals. Clients also expire them
            // between snapshots using the same clock as the moving columns.
            if(world.FireSignals!=null)foreach(var signal in world.FireSignals)
                if(time<signal.Until&&Sees(signal.X,signal.Y))Signals.Add(signal);
            foreach(var profile in world.Profiles)
            {
                var other=profile.Company;
                if(world.Seats[other.Seat].Nation==nation)continue;
                for(int slot=0;slot<WarCompany.ColumnCount;slot++)
                {
                    var r=other.RunAt(slot);
                    if(r==null||r.ExposedUntil<=time||r.Phase==4||r.WaitingRefill||r.Squad.Count==0||r.Practice)continue;
                    if(WarCover.At(r.X,r.Y)==WarCover.Forest&&Sees(r.X,r.Y))
                        Signals.Add(new WarFireSignal{X=r.X,Y=r.Y,Until=r.ExposedUntil});
                }
            }
        }
    }
}
