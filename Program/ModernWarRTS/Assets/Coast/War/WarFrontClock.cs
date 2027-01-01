using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast
{
    // Shared by the server, offline clock and map. No per-frame positions are
    // persisted or transmitted. Both ends interpolate the same ordered road legs.
    [Serializable] public sealed class WarExpedition
    {
        public int Seat, Site=-1, Target=-1, Mission, Kind, Count, Phase;
        public int Losses, EnemyLosses, Reward;
        public int ContactWith;
        public bool ContactDefender,ContactReturn;
        public long MarchStart,MarchEnd,ClearUntil;
        public long ExposedUntil;
        public List<WarUnit> Survivors=new();
        public int AttackAid,DefenseAid; // 0 available, otherwise supporting seat + 1
        // Each side can reserve one player column for the objective. Neither
        // reservation is consumed by a separate encounter on the road.
        public long CallId;
        public int CallSeat,CallColumn;
        public bool DefenseCall;
        public int DefenseSeat,DefenseColumn;
        public bool HomeRaid,HomeSupport;
        // An existing marching column can divert, join and retrace its detour.
        // AssistFor holds the primary seat, including seat zero.
        public int ContactDomain,AssistFor,AssistColumn;
        public long AssistStart,AssistLeft;
        public bool AssistDefender,AssistReturn,AssistLost;
        public List<WarPoint> AssistPath;
        // A relief column moves independently but fights in the requester's
        // existing arena. It never claims another site, raid or battle record.
        public long ReliefStart;
        public int ReliefFor,ReliefSecond,ReliefColumn;
        public bool ReliefDefender,ReliefHome;
        // A requested attack can arrive before a tactical arena exists.
        public long NpcAssaultId;
        public bool JointAttack,AssaultWaiting,NpcJoint;
        public bool Won;
        public long Start, End, Travel;
        public List<WarPoint> Path=new List<WarPoint>();
        // Only the frozen deployment and elapsed tick are persisted or sent.
        // Collision grids, projectiles and full actor lists live on the clock.
        public WarRecord Record;
        // A spectator can miss a wave between the final two network polls.
        public WarRecord LastContact;
        [field:NonSerialized] public WarCombat Battle { get; internal set; }
        [NonSerialized] internal NpcBattleResult SkippedBattle;

        internal WarExpedition VisibleColumn(WarFront world,int viewer)
        {
            bool privateBattle=HomeRaid&&ContactWith==0&&Target!=viewer;
            // An air raid's lineup depends on Orders, which is hidden when
            // the sender's base is in fog. Send only the visible force.
            bool air=ReliefStart==0&&Survivors is not {Count:>0}&&WarNpcTactics.AirRaid(world,this);
            if(!privateBattle&&!air)return this;
            var copy=(WarExpedition)MemberwiseClone();
            if(privateBattle){copy.Record=null;copy.Battle=null;}
            if(air)copy.Survivors=WarNpcTactics.Column(world,this);
            return copy;
        }

        public float Progress(long now)=>Math.Max(0,Math.Min(1,(float)(now-Start)/Math.Max(1,End-Start)));
        static float Length(WarPoint a,WarPoint b)
        {
            float dx=b.X-a.X,dy=b.Y-a.Y;
            return (float)Math.Sqrt(dx*dx+dy*dy);
        }
        internal float Distance()
        {
            float distance=0;
            for(int i=1;i<Path.Count;i++)distance+=Length(Path[i-1],Path[i]);
            return distance;
        }
        public WarPoint Position(long now)
        {
            var p=Sample(now);
            return new WarPoint(p.X,p.Y);
        }
        internal int Domain(long now)
        {
            Locate(now,out int i);
            return LegDomain(Math.Min(i,Path.Count-1));
        }
        internal int LegDomain(int i)
        {
            if(Site<0)
            {
                if(Mission==7)return 2;
                if(Mission==6&&i==Path.Count-1||Mission==5&&i>=Path.Count-2)return 1;
            }
            return WarRules.TravelDomain(Path[i].Mode);
        }
        public (float X,float Y,float Heading) Sample(long now)=>Locate(now,out _);
        internal (float X,float Y,float Heading) Locate(long now,out int leg)
        {
            float t=Phase==0?Progress(now):Phase==1?1:1-Progress(now);
            if(ContactWith!=0)
            {
                t=(float)(Start-MarchStart)/Math.Max(1,MarchEnd-MarchStart);
                if(ContactReturn)t=1-t;
            }
            float remaining=t*Distance();
            for(leg=1;leg<Path.Count;leg++)
            {
                var a=Path[leg-1];var b=Path[leg];
                float length=Length(a,b);
                if(length<=.0001f)continue;
                if((t<1&&remaining<=length)||leg==Path.Count-1)
                {
                    int sign=Phase==2||ContactWith!=0&&ContactReturn?-1:1;
                    float angle=(float)(Math.Atan2((b.Y-a.Y)*sign,(b.X-a.X)*sign)*180/Math.PI);
                    if(t>=1)return (b.X,b.Y,angle);
                    float f=Math.Min(1,remaining/length);
                    return (a.X+(b.X-a.X)*f,a.Y+(b.Y-a.Y)*f,angle);
                }
                remaining-=length;
            }
            var last=Path[Path.Count-1];
            return (last.X,last.Y,0);
        }
        internal void CutShort(long now)
        {
            if(now>=End)return;
            var p=Locate(now,out int leg);
            if(leg<Path.Count)
            {
                var mode=Path[leg].Mode;
                Path.RemoveRange(leg,Path.Count-leg);
                Path.Add(new WarPoint(p.X,p.Y,mode));
            }
            Travel=Math.Max(1,now-Start);
        }
    }

    internal readonly struct NpcBattleResult
    {
        public readonly int Ticks,Losses,EnemyLosses,GarrisonLosses;
        public readonly int LastAttack,LastDefense;
        // One byte per NPC (IDs 1..8). Offline results must give a returning
        // patrol the same wounded soldiers as a watched battle.
        public readonly ulong Health,GuardHealth;
        // Projected NPC-only battles have up to four additional soldiers per side.
        // Their order in the opening waves is independent of company IDs.
        public readonly int FallenAllies;
        public readonly bool Won;
        public NpcBattleResult(WarCombat battle)
        {
            Ticks=battle.Ticks;Won=battle.Win;
            (Losses,EnemyLosses)=WarNpcTactics.Losses(battle);
            GarrisonLosses=WarNpcTactics.GarrisonLosses(battle);
            LastAttack=LastDefense=0;
            FallenAllies=0;
            int bit=1;
            foreach(var actor in battle.Actors)
            {
                if(actor.NpcRelief)
                {
                    if(actor.Hp<=0)FallenAllies|=bit;
                    bit<<=1;
                }
                if(actor.Kind<0||actor.Domain!=0||actor.Objective||actor.Support!=0)continue;
                if(actor.Enemy)LastDefense=Math.Max(LastDefense,actor.LastShot);
                else LastAttack=Math.Max(LastAttack,actor.LastShot);
            }
            Health=GuardHealth=0;
            for(int id=1;id<=8;id++)
            {
                Health|=(ulong)Math.Max(0,battle.Health(id))<<((id-1)*8);
                if(battle.FieldClash)GuardHealth|=(ulong)Math.Max(0,battle.GuardHealth(id))<<((id-1)*8);
            }
        }
    }

    public sealed partial class WarFront
    {
        public long NextArrival=long.MaxValue;
        public long NextAssist;
        public int Round;
        const long MarchSlotMs=15000L*WarRules.MarchTimeMultiplier;
        const int MaxMarchSlots=9;
        internal const int MaxMarchSeconds=(int)(MaxMarchSlots*MarchSlotMs/1000);
        // Keep the existing battle/encounter margin when the last wave returns.
        const long LastWaveLeadMs=600000+2*MaxMarchSlots*(MarchSlotMs-15000L);

        // Advance on server time, including while no client is watching. Process the
        // AI's scheduled arrivals in order even if a host slept through several hours.
        public void Advance(long utcMs,int stopOnContact=-1,WarExpedition approach=null)
        {
            if(utcMs<Now||Finished)return;
            // The saved clock is the last known position. Upgrade before looking
            // for crossings or consuming time spent offline, on the authority only.
            if(MarchVersion<CurrentMarchVersion)
            {
                WarRules.UpgradePlayerMarches(this);
                MarchVersion=CurrentMarchVersion;
            }
            long until=Math.Min(utcMs,End);
            if(NextAssist==0&&(Expeditions.Exists(e=>e.ContactWith>0)||Profiles.Exists(p=>p.Company.InContact())))
                NextAssist=Now;
            while(true)
            {
                long at=Math.Max(Now,MarchBoundary(Math.Min(until,Math.Min(NextOrders,NextArrival))));
                if(at>Now&&FindContact(at,out var pair))
                {
                    MoveClock(pair.Time);
                    BeginContact(pair,stopOnContact<0?until:Now);
                    if(pair.First.Seat==stopOnContact||pair.Second.Seat==stopOnContact)return;
                    if(approach!=null&&(pair.First.Npc==approach||pair.Second.Npc==approach))return;
                    continue;
                }
                MoveClock(at);
                if(NextArrival<=at)AdvanceExpeditions(stopOnContact<0?until:at);
                if(NextOrders<=at)
                {
                    NextOrders=at+150000;
                    if(at<End-LastWaveLeadMs&&Profiles.Count<Seats.Count)DispatchWave();
                }
                if(NextAssist>0&&NextAssist<=at)CheckReinforcements();
                // A fast practice frame can span an entire raid. Give the
                // spectator a frame at arrival, including late reinforcements.
                if(approach is {Phase:1,AssaultWaiting:false})return;
                if(stopOnContact>=0&&Expeditions.Exists(e=>e.HomeRaid&&e.Target==stopOnContact&&
                    e.ContactWith==0&&e.Phase<2&&e.Start==at))return;
                if(at>=until)break;
            }
            // A battle can end between scheduled events and send a relief
            // column home before the end of this offline catch-up.
            if(NextArrival<=Now)AdvanceExpeditions(until);
        }

        void MoveClock(long at)
        {
            long old=Math.Max(LastScore,Start+Duration*DayMs*3/4);
            if(at>old)
            {
                double hours=(at-old)/3600000d;
                foreach(var s in Sites)if(s.Nation>=0)Scores[s.Nation]+=hours*(s.Kind==7?3:1);
            }
            LastScore=Now=at;
            Phase=Math.Min(4,1+(int)((at-Start)*4/(Duration*DayMs)));
            foreach(var e in Expeditions)
                if(e.Phase==1&&e.AssistStart==0&&e.Record?.Start>0&&e.SkippedBattle.Ticks==0)StepNpc(e);
            if(Teams.Count>0)Teams.RemoveAll(t=>t.Until<=Now);
            foreach(var p in Profiles)
            {
                var c=p.Company;
                var s=Seats[c.Seat];
                s.Online=Now-p.Seen<=30000;
                if(s.Invite>=0&&p.InviteUntil<=Now)s.Invite=-1;
                if(!s.Online&&Now-p.Seen>180000&&s.Partner>=0&&Idle(s.Id)&&Idle(s.Partner))Unpair(s.Id);
                WarRules.Tick(this,c);
                s.Level=c.Level(0);
                s.Mission=c.FirstRun()?.Mission??-1;
            }
            StepContacts();
        }

        static bool AvailableAi(WarSeat s)=>s.AI&&s.Arrival==0&&s.Site<0&&s.Defending<0&&s.Target<0;

        // Old saves only stored an attacking seat, a target and an ETA. Turn
        // those into a real formation without charging a second departure cost.
        bool UpgradeExpeditions()
        {
            Expeditions??=new List<WarExpedition>();
            if(NextEconomy>0)
            {
                // Upgrading a front saved during an old 20-second standoff:
                // keep its original contact time and start the actual fight.
                bool changed=false;
                foreach(var e in Expeditions)
                {
                    if(e.ContactWith!=0||e.AssistStart>0||e.ReliefStart>0||e.Phase!=1||e.Record?.Start>0||!NpcFight(e))continue;
                    BeginNpcBattle(e,Now);
                    StepNpc(e);
                    changed=true;
                }
                if(changed)NextArrival=Expeditions.Min(e=>e.End);
                return changed;
            }
            NextEconomy=Round==0?Now+4000:NextOrders;
            NextOrders=Math.Min(NextEconomy,Now+4000);
            foreach(var site in Sites)
            {
                int id=site.Counter>=0?site.Counter:site.Attacker;
                if(id<0||!Seats[id].AI||Seats[id].Arrival<=0)continue;
                var army=Seats[id];
                long end=army.Arrival;
                var e=Launch(army,1,site.Id,legacy:true);
                e.Travel=90000+id%5*15000;
                e.Start=end-e.Travel;
                Schedule(e,end);
            }
            return true;
        }

        void Economy()
        {
            // Replace losses with paid recruits. Background work pays a small
            // stipend even to a depleted garrison so it can eventually deploy.
            Round++;
            foreach(var s in Seats)
            {
                if(!s.AI)continue;
                if(s.Orders==0){s.Treasury-=200;s.Orders=1;}
                else
                {
                    s.Treasury+=80;
                    if((s.Id+Round)%4==0)s.Treasury+=300+((s.Id+Round/4)%4)*80;
                }
                if(!AvailableAi(s))continue;
                if(s.Orders==1&&s.Strength>=4&&s.Treasury>=600){s.Treasury-=600;s.Orders=2;}
                if(s.Orders==2&&s.Treasury>=800){s.Treasury-=800;s.Orders=3;s.Level=2;}
                if(Phase>=2&&s.Orders==3&&s.Treasury>=1500){s.Treasury-=1500;s.Orders=4;}
                if(Phase>=3&&s.Orders==4&&s.Treasury>=1600){s.Treasury-=1600;s.Orders=5;s.Level=3;}
                while(s.Strength<(s.Level+1)*3)
                {
                    int cost=s.Strength<4||s.Orders<2?80:240;
                    if(s.Treasury<cost)break;
                    s.Treasury-=cost;s.Strength++;
                }
            }
        }

        int ReservedSeats(int nation)
        {
            // Avoid chaining sorties over the last open slot. A recruiting
            // team gets first claim on returning seats, up to its full size.
            int reserve=1;
            foreach(var team in Teams)
                if(team.Nation==nation)reserve=Math.Max(reserve,team.Owners.Count);
            return reserve;
        }

        WarSeat ReadyAi(int nation,int index,bool defender=false)
        {
            int reserve=ReservedSeats(nation);
            WarSeat candidate=null;
            for(int i=0;i<32;i++)
            {
                var s=Seats[nation*32+(index+i)%32];
                if(!AvailableAi(s))continue;
                if(candidate==null&&(defender?s.Shield<=Now&&s.Strength>0:s.Strength>=4&&s.Treasury>=20))
                    candidate=s;
                if(--reserve<0&&candidate!=null)return candidate;
            }
            return null;
        }

        void DispatchWave()
        {
            int first=Expeditions.Count;
            bool territorial=Now>=NextEconomy;
            if(territorial)
            {
                NextEconomy=Now+1800000;
                Economy();
                // Preserve the territorial cap of two attacks per hour and
                // two neutral claims per nation during the opening quarter.
                for(int n=0;n<3;n++)TryAssault((Round+n)%3);
            }
            int wave=(int)((Now-Start)/150000);
            for(int n=0;n<3;n++)
            {
                int nation=(wave+n)%3;
                var raider=ReadyAi(nation,7*wave+18);
                if(raider!=null)
                {
                    int country=(nation+1+wave%2)%3;
                    var victim=HomeTarget(raider,country)??ReadyAi(country,13*wave+22,true);
                    if(victim==null)victim=ReadyAi((nation+2-wave%2)%3,13*wave+22,true);
                    if(victim!=null)
                    {
                        raider.Target=victim.Id;
                        victim.Defending=raider.Id;
                        var attack=Launch(raider,13,target:victim.Id);
                        if(!victim.AI)MobilizeHomeRaid(attack);
                    }
                }

                var squad=ReadyAi(nation,5*wave+3);
                if(squad==null)continue;
                // Send relief to an owned outpost. This never reserves the
                // objective or obstructs a player's support contract.
                var support=SupplyTarget(nation,wave);
                if(support!=null)Launch(squad,3,support.Id);
                else
                {
                    int mission=(wave+nation)%2==0?2:3;
                    if(squad.Orders>=4)mission=5+(wave+nation)%(squad.Orders==5?4:2);
                    Launch(squad,mission);
                }
            }
            // First reserve this wave's ordinary sorties and defenders. Only
            // companies still idle can accept another commander's invitation.
            int last=Expeditions.Count;
            for(int i=first;i<last;i++)
                if(Expeditions[i].CallId>0&&!Expeditions[i].HomeRaid)InviteNpcAllies(Expeditions[i],false);
            // Offer defensive assignments only after all attacking coalitions
            // have formed. No company can accept two orders in the same wave.
            for(int i=first;i<last;i++)
            {
                var leader=Expeditions[i];
                if(leader.HomeRaid)WarRules.AutoHomeDefense(this,Player(leader.Target));
                else if(WarRules.NpcAttackAllies(this,leader)>0)RequestNpcDefense(leader);
            }
        }

        WarSite SupplyTarget(int nation,int wave)
        {
            WarSite destination=null;
            for(int i=0;i<21;i++)
            {
                var site=Sites[(wave*7+i)%21];
                if(site.Nation!=nation)continue;
                if(site.Attacker>=0&&Seats[site.Attacker].AI&&Seats[site.Attacker].Nation!=nation)return site;
                if(wave%2!=0&&(destination==null||site.Garrison<destination.Garrison))destination=site;
            }
            return destination;
        }

        void TryAssault(int nation)
        {
            if(Phase==1&&AiClaims[nation]>=2)return;
            var army=ReadyAi(nation,Round*11);
            if(army==null)return;
            for(int j=0;j<14;j++)
            {
                int i=(j+Round*5)%14;
                int border=i<7?nation:(nation+2)%3;
                var site=Sites[border*7+i%7];
                if(site.Attacker>=0||site.Nation==nation||Now<site.Until||Phase==1&&site.Nation>=0)continue;
                site.Attacker=army.Id;
                army.Site=site.Id;
                Launch(army,1,site.Id);
                return;
            }
        }

        WarExpedition Launch(WarSeat army,int mission,int site=-1,int target=-1,bool legacy=false)
        {
            int kind=mission==7?5:mission==5||mission==6?3:army.Orders>=2?(army.Id%3==0?2:1):0;
            var e=new WarExpedition{Seat=army.Id,Site=site,Target=target,Mission=mission,
                CallId=mission==1&&site>=0||mission==13&&target>=0?Math.Max(1,Now):0,
                Kind=kind,Start=Now,Count=Math.Min(army.Strength,Math.Min(8,Math.Max(4,army.Strength-1))),
                Path=WarRules.ExpeditionRoute(this,army,mission,site,target)};
            // Time is measured on the same road segments as player movement.
            // Round to 15 s slots before scaling to keep offline catch-up bounded.
            float pace=kind==5?.65f:kind==3?1.7f:2.55f;
            e.Travel=MarchSlotMs*Math.Min(MaxMarchSlots,Math.Max(3,(int)Math.Ceiling(e.Distance()*pace/(15*MapScale))));
            if(!legacy)army.Treasury-=20;
            army.Strength-=e.Count;
            army.Mission=mission;
            Expeditions.Add(e);
            Schedule(e,Now+e.Travel);
            return e;
        }

        void Schedule(WarExpedition e,long end)
        {
            Seats[e.Seat].Arrival=e.End=end;
            NextArrival=Math.Min(NextArrival,end);
        }

        // Exact completion times are needed by the same event queue that
        // orders territory scoring, new deployments and player interventions.
        // Only keep values, never share a mutable battle between companies.
        [NonSerialized] Dictionary<(long,(ulong,ulong),int,ulong),NpcBattleResult> outcomes;

        bool NpcFight(WarExpedition e)=>e.Site<0||e.Mission!=3&&Sites[e.Site].Counter!=e.Seat;

        void BeginNpcBattle(WarExpedition e,long until)
        {
            const int tickMs=1000/WarCombat.Hz;
            var allies=MusterNpcAllies(e,out ulong formation,out bool enRoute);
            // Every player layout and returning roster is unique. Simulate
            // the real garrison even when nobody is watching the front.
            if(e.HomeRaid){OpenHomeBattle(e,allies);return;}
            WarRecord Deployment()
            {
                var record=WarNpcTactics.Create(this,e);
                if(allies!=null)record.Aid=allies;
                return record;
            }
            var key=(WarNpcTactics.Key(this,e),LineupKey(e.Survivors),WarNpcTactics.Field(e),formation);
            outcomes??=new();
            if(!outcomes.TryGetValue(key,out var result))
            {
                e.Record=Deployment();
                var projection=e.Record.Replay().Battle;
                while(!projection.Done)projection.Step();
                result=new NpcBattleResult(projection);
                if(outcomes.Count>=4096)outcomes.Clear();
                outcomes.Add(key,result);
            }
            Schedule(e,e.Start+result.Ticks*tickMs);
            if(e.CallSeat==0&&e.DefenseSeat==0&&!enRoute&&e.End+e.Travel<until)
            {
                // The entire battle AND its return trip fall within one
                // offline catch-up. Consume the exact simulation at its event.
                e.SkippedBattle=result;
                e.Record=null;
                return;
            }
            // Unity may deserialize an old null record as an empty instance.
            if(e.Record==null||e.Record.Start<=0)e.Record=Deployment();
            e.Battle=e.Record.Replay().Battle;
            if(e.CallSeat>0||e.DefenseSeat>0)WarRules.BeginCalledAttack(this,e);
        }

        void StepNpc(WarExpedition e)
        {
            var battle=e.Battle??=e.Record.Replay().Battle;
            long tick=(Now-e.Record.Start)/(1000/WarCombat.Hz);
            e.Record.AdvanceTo(battle,(int)tick);
            e.Record.Ticks=battle.Ticks;
            RevealFire(battle,e.Record.Start,attacker:e,
                defender:e.ContactWith>0?Expeditions.Find(other=>other.Seat==e.ContactWith-1):null);
            if(battle.FieldCell!=0)
            {
                int fired=0;
                foreach(var actor in battle.Actors)
                {
                    if(actor.Support!=0||!actor.Alive||battle.Ticks-actor.LastShot>WarCombat.Hz)continue;
                    if(actor.Enemy)fired|=WarRecord.Counterfire;
                    fired|=WarRecord.ShotBit(actor.UnitId,actor.Enemy);
                }
                e.Record.RecentShots=fired;
            }
        }

        void AdvanceExpeditions(long until)
        {
            NextArrival=long.MaxValue;
            int returnedNations=0;
            for(int i=Expeditions.Count-1;i>=0;i--)
            {
                var e=Expeditions[i];
                if(e.End>Now){NextArrival=Math.Min(NextArrival,e.End);continue;}
                var army=Seats[e.Seat];
                if(e.AssistStart>0)
                {
                    AdvanceResponder(e);
                    continue;
                }
                if(e.ReliefStart>0&&e.Phase<2)
                {
                    if(e.NpcJoint)ArriveNpcAlly(e);
                    else ArriveRelief(e);
                    continue;
                }
                if(e.Phase==0)
                {
                    e.Phase=1;e.Start=Now;
                    if(NpcFight(e))BeginNpcBattle(e,until);
                    else Schedule(e,Now+20000);
                }
                else if(e.Phase==1)
                {
                    if(e.Site>=0&&Sites[e.Site].Counter==army.Id)
                    {
                        // Only the defending player's battle may settle this attack.
                        Schedule(e,Now+30000);
                        continue;
                    }
                    Resolve(e);
                }
                else
                {
                    army.Strength+=e.Count;
                    army.Arrival=0;army.Mission=-1;
                    returnedNations|=1<<army.Nation;
                    Expeditions.RemoveAt(i);
                }
            }
            // A previously busy ally just became available. Retry only the
            // support request, never recall a new sortie on a repeated tick.
            if(returnedNations!=0)
                foreach(var profile in Profiles)
                {
                    var c=profile.Company;
                    var seat=Seats[c.Seat];
                    if(c.AutoHomeSupport&&seat.Defending>=0&&(returnedNations&(1<<seat.Nation))!=0)
                        WarRules.AutoHomeDefense(this,c,columns:0);
                }
            // Include the next player insertion even across a long offline jump.
            foreach(var p in Profiles)
            for(int i=0;i<WarCompany.ColumnCount;i++)
                if(p.Company.RunAt(i) is {AidStart:>0,Phase:0,WaitingForNpc:false} aid)
                    NextArrival=Math.Min(NextArrival,aid.End);
        }

        void ResolveCounter(WarSite site,WarRun run)
        {
            int id=site.Counter;
            site.Counter=-1;
            var e=Expeditions.Find(a=>a.Seat==id&&a.Site==site.Id&&a.Phase<2);
            if(e==null)return;
            if(run?.Won!=true&&run?.Battle?.Done!=true)
            {
                // Cancelling before the defense fought restores the original
                // assault. It cannot hand the attackers a free capture.
                site.Attacker=id;
                Seats[id].Site=site.Id;
                if(e.Phase==1)
                {
                    e.Start=Now;
                    BeginNpcBattle(e,Now);
                }
                return;
            }
            if(e.Phase==0)e.CutShort(Now);
            Resolve(e,run);
        }

        void Resolve(WarExpedition e,WarRun defense=null)
        {
            var army=Seats[e.Seat];
            if(e.Battle!=null&&!e.Battle.Done)
            {
                // A restored save can span a change of simulation version.
                // Never settle an unfinished battle at an outdated deadline.
                Schedule(e,e.Start+(e.Battle.Ticks+1)*(1000/WarCombat.Hz));
                return;
            }
            var outcome=e.Battle!=null?new NpcBattleResult(e.Battle):e.SkippedBattle;
            if(outcome.LastAttack>0)Reveal(e,ExposureEnd(e.Start,outcome.LastAttack));
            int losses=outcome.Losses;
            e.EnemyLosses=outcome.EnemyLosses;
            if(e.Target>=0)
            {
                var defender=Seats[e.Target];
                if(e.HomeRaid&&defender.Defending==army.Id)
                {
                    e.Won=outcome.Won;
                    e.Reward=e.Won?640:0;
                    WarRules.CloseHomeBattle(this,e,e.Battle);
                    defender.Shield=Now+8*3600000L;
                }
                else if(army.AI&&defender.AI&&defender.Defending==army.Id&&army.Target==defender.Id)
                {
                    e.Won=outcome.Won;
                    e.EnemyLosses=Math.Min(defender.Strength,e.EnemyLosses);
                    defender.Strength-=e.EnemyLosses;
                    defender.Shield=Now+900000;
                    if(!e.Won)defender.Treasury+=320;
                    e.Reward=e.Won?640:0;
                }
                if(defender.Defending==army.Id)defender.Defending=-1;
                army.Target=-1;
            }
            else if(e.Mission==1)
            {
                var site=Sites[e.Site];
                if(defense!=null)
                {
                    e.Won=!defense.Won;
                    // In an interception the player's actual combat is the
                    // only source of casualties. Keep its roster private.
                    losses=defense.Battle?.Actors.Count(a=>a.Enemy&&a.Kind>=0&&a.Hp<=0)??0;
                    e.EnemyLosses=defense.Dead.Count;
                }
                else e.Won=site.Attacker==army.Id&&outcome.Won;
                if(e.Won)
                {
                    if(Phase==1)AiClaims[army.Nation]++;
                    Claim(army.Id,site);
                    e.Reward=700;
                }
                else if(defense==null&&site.Nation>=0)
                    site.Garrison=Math.Max(0,site.Garrison-outcome.GarrisonLosses);
                if(site.Attacker==army.Id)site.Attacker=-1;
                army.Site=-1;
            }
            else if(e.Site>=0)
            {
                var site=Sites[e.Site];
                losses=0;
                if(site.Nation==army.Nation)
                {
                    e.Won=true;
                    if(site.Garrison<2){site.Garrison++;e.Count--;}
                    e.Reward=340;
                }
            }
            else
            {
                e.Won=outcome.Won;
                if(e.Won)e.Reward=440+e.Mission*30;
            }
            int killed=Math.Min(losses,e.Count);
            e.Losses+=killed;
            ReturningRoster(e,outcome,defense!=null,e.Count-killed);
            e.Count-=killed;
            army.Treasury+=e.Reward;
            RecallNpcAllies(e,outcome);
            // The joint attack has settled. The surviving NPC can now
            // respond to an unrelated roadside encounter on its way home.
            e.CallSeat=e.CallColumn=e.DefenseSeat=e.DefenseColumn=0;
            e.DefenseCall=false;
            e.Battle=null;
            e.Phase=2;e.Start=Now;
            Schedule(e,Now+(e.Count>0?e.Travel:5000));
        }

        public WarFront NextSeason()
        {
            var fresh=Create(End+3600000,28,Number,Season+1);
            foreach(var p in Profiles)
            {
                var c=p.Company;
                var seat=Seats[c.Seat];
                var guild=Guild(c.Seat);
                if(guild!=null&&string.IsNullOrEmpty(guild.Lineage))guild.Lineage=Guid.NewGuid().ToString("N");
                fresh.Honors.Add(new WarHonor{Owner=p.Owner,Name=c.Name,Emblem=seat.Emblem,Number=Season,Points=seat.Points,
                    NationalRank=seat.Points==0?0:1+Scores.Count(v=>v>Scores[seat.Nation]+1e-8),
                    Rank=seat.Points==0?0:1+Seats.Count(a=>!a.AI&&a.Points>seat.Points),
                    GuildRank=guild==null||guild.Id!=p.GuildCredit?0:1+Guilds.Count(g=>g.Points>guild.Points),
                    Guild=guild?.Name,GuildLineage=guild?.Lineage,Private=guild?.Private==true,
                    Leader=guild?.Leader==seat.Id,Deputy=guild?.Deputy==seat.Id,Blueprint=c.Blueprint,Formation=c.Formation});
            }
            foreach(var h in Honors)if(!fresh.Honors.Exists(a=>a.Owner==h.Owner))fresh.Honors.Add(h);
            return fresh;
        }

        public static WarFront CatchUp(WarFront front,long now)
        {
            front.Advance(now);
            while(now>=front.End+3600000)
            {
                front=front.NextSeason();
                front.Advance(now);
            }
            return front;
        }
    }
}
