using System;
using System.Collections.Generic;

namespace Coast
{
    public sealed partial class WarFront
    {
        // Both units leave the contact area before either can engage again.
        // This also prevents a stopped column from intercepting an entire wave.
        internal const int BreakAwayMs=12000;

        List<WarUnit> Participants(Traffic group)
        {
            if(group.Npc!=null)return WarNpcTactics.Column(this,group.Npc);
            var r=group.Company.RunAt(group.Column);
            if(r.Fleet==null||r.Fleet.Count<2)return r.Squad;
            // A detached escort can fight at sea while the convoy waits inland.
            // Ships and passengers within the same contact area fight together.
            float x=r.X-r.FleetX,y=r.Y-r.FleetY;
            if(x*x+y*y<=ContactRadius*ContactRadius)return r.Squad;
            bool ferry=r.Path.Exists(p=>p.Mode==WarLeg.Transport);
            return r.Squad.FindAll(u=>Escorting(u,ferry)==group.Fleet);
        }

        // NPCs have stable IDs 1..8, 16 kinds, health 0..100 and no XP.
        // Include the full ordered lineup so wounded armies never reuse an
        // undamaged formation's simulation. Never cache player battles.
        static (ulong,ulong) LineupKey(List<WarUnit> units)
        {
            if(units==null)return default;
            ulong low=0,high=0;
            for(int i=0;i<units.Count;i++)
            {
                var u=units[i];
                ulong value=(uint)((u.Id<<11)|(u.Kind<<7)|u.Health);
                if(i<4)low|=value<<(i*16);
                else high|=value<<((i-4)*16);
            }
            return (low,high);
        }
        [NonSerialized] Dictionary<((ulong,ulong),(ulong,ulong),int,int),NpcBattleResult> skirmishes;

        (float x,float y) ContactPoint(Traffic group)
        {
            if(group.Npc!=null)
            {
                var p=group.Npc.Sample(Now);
                return (p.X,p.Y);
            }
            var r=group.Company.RunAt(group.Column);
            return group.Fleet?(r.FleetX,r.FleetY):(r.X,r.Y);
        }

        void BeginContact(Meeting pair,long until)
        {
            var a=pair.First;var b=pair.Second;
            int domain=a.Npc?.Domain(Now)??WarRules.MarchDomain(a.Company.RunAt(a.Column),a.Fleet);
            var attackers=Participants(a);var defenders=Participants(b);
            var record=WarNpcTactics.Contact(Now,attackers,defenders);
            var left=ContactPoint(a);var right=ContactPoint(b);
            record.FieldCell=WarCover.Battlefield((left.x+right.x)*.5f,(left.y+right.y)*.5f);
            // The two columns may straddle a forest boundary. Deployment spreads
            // the units out, so keep each side's actual pre-contact cover.
            bool Hidden(Traffic group,(float x,float y) p)=>domain==0&&
                (group.Npc?.ExposedUntil??group.Company.RunAt(group.Column).ExposedUntil)<=Now&&
                WarCover.At(p.x,p.y)==WarCover.Forest;
            record.ForestSides=(Hidden(a,left)?1:0)|(Hidden(b,right)?2:0);
            // Schedule the exact last tactical tick, even for a single large
            // offline clock advance. The live battle is stepped only to Now.
            var key=(LineupKey(attackers),LineupKey(defenders),record.FieldCell,record.ForestSides);
            skirmishes??=new();
            if(a.Npc==null||!skirmishes.TryGetValue(key,out var result))
            {
                var projection=record.Replay().Battle;
                while(!projection.Done)projection.Step();
                result=new NpcBattleResult(projection);
                if(a.Npc!=null)
                {
                    if(skirmishes.Count>=4096)skirmishes.Clear();
                    skirmishes.Add(key,result);
                }
            }
            long end=Now+result.Ticks*TickMs;
            bool offline=a.Npc!=null&&end<=until;
            var battle=offline?null:record.Replay().Battle;
            void Stop(Traffic own,Traffic foe,bool defender)
            {
                if(own.Npc!=null)
                {
                    var e=own.Npc;
                    e.ContactReturn=e.Phase==2;
                    e.MarchStart=e.Start;e.MarchEnd=e.End;
                    e.ContactWith=foe.Seat+1;e.ContactDefender=defender;
                    e.ContactDomain=domain;
                    e.Start=Now;e.Phase=1;
                    e.Record=defender?null:record;
                    e.LastContact=null;
                    e.SkippedBattle=offline?result:default;
                    e.Battle=defender?null:battle;
                    Schedule(e,end);
                    return;
                }
                var c=own.Company;
                using var scope=c.UseColumn(own.Column);
                var r=c.ActiveRun;
                r.ContactColumn=foe.Column;
                r.ContactReturn=r.Phase==3;
                // Preserve the objective replay when intercepted on the way
                // home. The contract and its rewards have already settled.
                r.CompletedSortie=r.ContactReturn&&r.Battle!=null?c.ActiveSortie:null;
                r.ContactWith=foe.Seat+1;r.ContactDefender=defender;
                r.ContactDomain=domain;r.ContactFleet=own.Fleet;
                r.ContactEnd=end;r.Last=Now;r.Phase=2;r.Battle=battle;
                r.Deployed=defender?record.Guards.Count:record.Squad.Count;
                c.ActiveSortie=defender?new WarRecord{Start=Now,Mission=14,Site=-1,Defender=true,
                    Squad=record.Squad,Guards=record.Guards,Defenses=record.Defenses,FieldCell=record.FieldCell,
                    ForestSides=record.ForestSides}:record;
            }
            Stop(a,b,false);Stop(b,a,true);
            NextAssist=Now;
        }

        // One authoritative clock per pair. Only two NPCs ever share a public
        // replay. Player deployments are kept in the participants' own ledgers.
        void StepContacts()
        {
            foreach(var p in Profiles)
            for(int slot=0;slot<WarCompany.ColumnCount;slot++)
            {
                var c=p.Company;var r=c.RunAt(slot);
                if(r==null||r.ContactWith==0||r.ContactDefender)continue;
                using var scope=c.UseColumn(slot);
                var record=c.ActiveSortie;
                var battle=r.Battle??=record.Replay().Battle;
                record.AdvanceTo(battle,(int)((Now-record.Start)/TickMs));
                record.Ticks=battle.Ticks;
                int opponent=r.ContactWith-1;
                var rival=Player(opponent);
                using var opposite=rival?.UseColumn(r.ContactColumn);
                RevealFire(battle,record.Start,r,rival?.ActiveRun,
                    defender:rival==null?Expeditions.Find(e=>e.Seat==opponent):null);
                if(rival!=null)
                {
                    rival.ActiveRun.Battle=battle;
                    rival.ActiveSortie.Ticks=battle.Ticks;
                }
                StepColumnAid(c,c,record,battle);
                if(rival!=null)StepColumnAid(c,rival,record,battle);
                if(!battle.Done)continue;
                ReleaseResponders(c.Seat,record.Start,battle,slot);
                if(rival!=null)WarRules.EndContact(this,rival,battle,record.Guards,true);
                else EndNpcContact(Expeditions.Find(x=>x.Seat==opponent),new NpcBattleResult(battle),true);
                WarRules.EndContact(this,c,battle,record.Squad,false);
            }
            foreach(var e in Expeditions)
            {
                if(e.ContactWith==0||e.ContactDefender)continue;
                var result=e.SkippedBattle;
                if(e.SkippedBattle.Ticks==0)
                {
                    if(!e.Battle.Done)continue;
                    result=new NpcBattleResult(e.Battle);
                }
                else if(Now<e.End)continue;
                e.LastContact=e.Record;
                e.LastContact.Ticks=result.Ticks;
                // A completed encounter has no firing markers on the map.
                // Keep the replay identical for observed and offline battles.
                e.LastContact.RecentShots=0;
                ReleaseResponders(e.Seat,e.Start,e.Battle);
                int id=e.ContactWith-1;
                var second=Expeditions.Find(x=>x.Seat==id);
                EndNpcContact(second,result,true);
                EndNpcContact(e,result,false);
            }
        }

        void EndNpcContact(WarExpedition e,NpcBattleResult result,bool defender)
        {
            int shot=defender?result.LastDefense:result.LastAttack;
            if(shot>0)Reveal(e,ExposureEnd(e.Start,shot));
            var roster=WarNpcTactics.Column(this,e);
            ulong health=defender?result.GuardHealth:result.Health;
            foreach(var u in roster)
                u.Health=(int)(health>>((u.Id-1)*8)&255);
            int fallen=roster.RemoveAll(u=>u.Health<=0);
            e.Losses+=fallen;e.Count=roster.Count;e.Survivors=roster;
            if(e.Count>0)e.Kind=roster[0].Kind;
            ResumeColumn(e,e.ContactReturn,e.Start,result.Won!=defender);
        }

        void ResumeColumn(WarExpedition e,bool back,long stop,bool won)
        {
            var roster=e.Survivors;
            e.Phase=back?2:0;e.Start=e.MarchStart;e.End=e.MarchEnd;
            e.ContactWith=e.ContactDomain=0;e.ContactReturn=e.ContactDefender=false;
            e.AttackAid=e.DefenseAid=0;
            e.MarchStart=e.MarchEnd=0;e.ClearUntil=Now+BreakAwayMs;
            e.Record=null;e.Battle=null;e.SkippedBattle=default;
            bool resume=won&&e.Count>0;
            if(!back&&resume)
            {
                if(WarCombat.Occupation(e.Mission)&&!roster.Exists(u=>u.Kind==0))resume=false;
                if(e.Mission==5&&!roster.Exists(u=>u.Kind==4)||e.Mission==7&&!roster.Exists(u=>u.Kind==7))resume=false;
            }
            if(!back&&!resume)
            {
                if(e.CallSeat>0||e.DefenseSeat>0)WarRules.AbortCalledAttack(this,e);
                if(e.HomeRaid)WarRules.CloseHomeBattle(this,e,null);
                e.DefenseCall=false;
                RecallNpcAllies(e);
                // Losing a march does not settle its intended objective.
                // Release the reservation without damaging a base or garrison.
                var seat=Seats[e.Seat];
                if(e.Site>=0&&Sites[e.Site].Attacker==e.Seat)Sites[e.Site].Attacker=-1;
                if(e.Target>=0&&Seats[e.Target].Defending==e.Seat)Seats[e.Target].Defending=-1;
                seat.Target=seat.Site=-1;
                e.CutShort(stop);
                e.Phase=2;e.Start=Now;
                Schedule(e,Now+(e.Count==0?1000:e.Travel));
            }
            else
            {
                long pause=Now-stop;
                e.Start+=pause;
                Schedule(e,e.Count>0?e.End+pause:Now+1000);
            }
        }

        void ReturningRoster(WarExpedition e,NpcBattleResult result,bool counter,int left)
        {
            if(left==0){e.Survivors?.Clear();return;}
            // Start with the pre-battle lineup to preserve IDs, including
            // reserves beyond the mission deployment cap.
            var units=WarNpcTactics.Column(this,e);
            if(!counter&&result.Ticks>0)
            {
                foreach(var u in units)
                    u.Health=Math.Min(u.Health,(int)(result.Health>>((u.Id-1)*8)&255));
                units.RemoveAll(u=>u.Health==0);
            }
            if(units.Count>left)units.RemoveRange(left,units.Count-left);
            e.Survivors=units;
        }
    }

    public static partial class WarRules
    {
        internal static void EndContact(WarFront w,WarCompany c,WarCombat battle,List<WarUnit> deployed,bool defender)
        {
            var r=c.ActiveRun;
            bool back=r.ContactReturn,win=battle.Win!=defender;
            long pause=w.Now-c.ActiveSortie.Start;
            r.Start+=pause;r.End+=pause;
            r.Phase=back?3:0;
            r.ContactEnd=0;r.ContactWith=r.ContactColumn=0;r.ContactReturn=r.ContactDefender=false;
            r.ContactDomain=0;r.ContactFleet=false;
            r.ClearUntil=w.Now+WarFront.BreakAwayMs;
            int losses=0;
            foreach(var u in r.Squad)
            {
                if(!deployed.Exists(d=>d.Id==u.Id))continue;
                u.Health=defender?battle.GuardHealth(u.Id):battle.Health(u.Id);
                if(u.Health<=0){r.Dead.Add(u.Copy());r.Loss+=WarData.Prices[u.Kind];losses++;}
                Hurt(c,u,u.Health,w.Now);
            }
            r.Squad.RemoveAll(u=>u.Health<=0);
            string result=win?"조우전 승리":"조우전 패배";
            Record(c,result+"  ·  "+losses+"기 손실");
            if(back)
            {
                // A homebound column has already settled its contract.
                if(r.CompletedSortie?.Start>0)
                {
                    c.ActiveSortie=r.CompletedSortie;r.CompletedSortie=null;
                    r.Battle=c.ActiveSortie.Replay().Battle;
                    c.ActiveSortie.AdvanceTo(r.Battle,c.ActiveSortie.Ticks);
                    r.Deployed=r.JoinedAssault?c.ActiveSortie.Aid.Find(a=>a.Seat==c.Seat&&a.Column==c.CurrentColumn&&a.Assault)?.Units.Count??0:
                        c.ActiveSortie.Squad.Count;
                }
                r.Message=result+" · 기지로 귀환 중";
                if(r.HomeCallId>0&&r.Squad.Count>0)ExpediteHome(r,w.Now);
                if(r.Squad.Count==0)FinishLostColumn(w,c,r);
                return;
            }
            WarCombat.Recommend(r);
            if(r.AssaultOver||!win||r.Squad.Count==0||ValidateAssault(c,r)!=null)
            {
                r.ResumeAfterDefense=false;
                Return(w,c,r,r.AssaultOver?"합동 공격 종료 · 회군":!win?"조우전 패배 · 회군":"필수 병력 손실로 회군",w.Now);
                if(r.Squad.Count==0)FinishLostColumn(w,c,r);
                return;
            }
            r.Battle=null;r.Message="조우전 승리 · 목표로 이동 중";
            if(r.HomeCallId>0)Recall(w,c);
        }

        static void FinishLostColumn(WarFront w,WarCompany c,WarRun r)
        {
            r.Message="조우전 · 원정대 전멸";
            r.End=w.Now;
            Advance(w,c,r);
        }
    }
}
