using System;
using System.Collections.Generic;

namespace Coast
{
    public sealed partial class WarFront
    {
        const int RespondersPerSide=2;
        internal const int AssistRadius=80;

        // Scan on strategic time, including arrivals from outside the radius
        // after the first shots. The polling frequency of clients is irrelevant.
        void CheckReinforcements()
        {
            NextAssist=0;
            foreach(var e in Expeditions)
            {
                if(e.ContactWith==0||e.ContactDefender)continue;
                Recruit(e.Seat,e.ContactWith-1,e.Start,e.End,e.ContactDomain,e.Path,e.Position(Now));
            }
            foreach(var p in Profiles)
            for(int slot=0;slot<WarCompany.ColumnCount;slot++)
            {
                var c=p.Company;var r=c.RunAt(slot);
                if(r==null||r.ContactWith==0||r.ContactDefender)continue;
                var point=r.ContactFleet?new WarPoint(r.FleetX,r.FleetY):new WarPoint(r.X,r.Y);
                Recruit(c.Seat,r.ContactWith-1,c.SortieAt(slot).Start,r.ContactEnd,r.ContactDomain,r.ContactFleet?r.Fleet:r.Path,point,slot);
            }
        }

        void Recruit(int leader,int rival,long start,long end,int domain,List<WarPoint> line,WarPoint point,int slot=0)
        {
            int attack=0,defense=0;
            foreach(var e in Expeditions)
            {
                if(e.AssistFor!=leader||e.AssistColumn!=slot||e.AssistStart!=start||e.Phase==2)continue;
                if(e.AssistDefender)defense++;else attack++;
            }
            if(end-Now<=1000||attack>=RespondersPerSide&&defense>=RespondersPerSide)return;
            NextAssist=Now+2000;
            int allies=Seats[leader].Nation,enemies=Seats[rival].Nation;
            while(attack<RespondersPerSide||defense<RespondersPerSide)
            {
                WarExpedition chosen=null;
                List<WarPoint> approach=null;
                long eta=end;
                foreach(var e in Expeditions)
                {
                    if(e.AssistStart!=0||e.ContactWith!=0||e.Phase==1||e.ClearUntil>Now||e.Count==0||
                       e.ReliefStart!=0||e.CallSeat!=0||e.DefenseSeat!=0||e.End<=Now||e.Path.Count<2||!Seats[e.Seat].AI)continue;
                    int team=Seats[e.Seat].Nation;
                    if(team==allies?attack>=RespondersPerSide:team!=enemies||defense>=RespondersPerSide)continue;
                    if(e.Site>=0&&Sites[e.Site].Counter==e.Seat)continue;
                    var from=e.Position(Now);
                    if(!WarRules.InSupportRange(from,point)||e.Domain(Now)!=domain)continue;
                    if(e.CallId>0&&WarRules.NpcAttackAllies(this,e)>0)continue;
                    var route=WarRules.SupportRoute(this,e.Path,from,line,point,domain);
                    if(route.Count<2)continue;
                    long arrival=Now+WarRules.ResponseTime(route);
                    if(arrival>=end||arrival>eta||arrival==eta&&chosen!=null&&e.Seat>chosen.Seat)continue;
                    chosen=e;approach=route;eta=arrival;
                }
                if(chosen==null)break;
                bool guard=Seats[chosen.Seat].Nation==enemies;
                if(guard)defense++;else attack++;
                chosen.AssistFor=leader;chosen.AssistColumn=slot;chosen.AssistStart=start;chosen.AssistDefender=guard;
                chosen.AssistReturn=chosen.Phase==2;chosen.AssistLeft=Now;
                chosen.MarchStart=chosen.Start;chosen.MarchEnd=chosen.End;
                chosen.AssistPath=chosen.Path;chosen.Path=approach;
                chosen.Survivors=WarNpcTactics.Column(this,chosen);
                chosen.Phase=0;chosen.Start=Now;
                chosen.Record=null;chosen.Battle=null;chosen.SkippedBattle=default;
                Schedule(chosen,eta);
            }
        }

        void AdvanceResponder(WarExpedition e)
        {
            if(e.Phase==2)
            {
                e.Path=e.AssistPath;e.AssistPath=null;
                ResumeColumn(e,e.AssistReturn,e.AssistLeft,!e.AssistLost);
                e.AssistStart=e.AssistLeft=0;e.AssistFor=e.AssistColumn=0;
                e.AssistDefender=e.AssistReturn=e.AssistLost=false;
                return;
            }
            int id=e.AssistFor;
            var commander=Player(id);
            var force=commander==null?Expeditions.Find(x=>x.Seat==id):null;
            using var scope=commander?.UseColumn(e.AssistColumn);
            var run=commander?.ActiveRun;
            bool active=force!=null?force.ContactWith>0&&force.Start==e.AssistStart:
                run?.ContactWith>0&&commander.ActiveSortie.Start==e.AssistStart;
            if(!active){WithdrawResponder(e,null);return;}
            if(e.Phase==1)
            {
                Schedule(e,force?.End??run.ContactEnd);
                return;
            }
            // A previously cacheable offline battle has acquired an observer
            // whose arrival changes its outcome. Rebuild exactly to this tick.
            if(force!=null&&force.SkippedBattle.Ticks>0)
            {
                force.SkippedBattle=default;
                StepNpc(force);
            }
            var arena=force!=null?force.Battle:run.Battle;
            if(arena==null||arena.Done){WithdrawResponder(e,null);return;}
            var wave=new WarAidWave{Seat=e.Seat,Tick=arena.Ticks,Defender=e.AssistDefender,Npc=true};
            foreach(var unit in e.Survivors)
                wave.Units.Add(new WarUnit{Id=wave.Units.Count+1,Kind=unit.Kind,Health=unit.Health,XP=unit.XP});
            e.Start=Now;e.Phase=1;
            if(force!=null)JoinAid(force,wave);
            else JoinContact(commander,wave);
            Schedule(e,force?.End??run.ContactEnd);
        }

        void JoinContact(WarCompany commander,WarAidWave wave)
        {
            var run=commander.ActiveRun;
            var arena=run.Battle;
            var record=commander.ActiveSortie;
            (record.Aid??=new()).Add(wave);
            record.AdvanceTo(arena,wave.Tick);
            run.ContactEnd=NewDeadline(record);
            // A second wave (including an NPC arriving later in this same
            // clock step) can shorten or extend every helper's deadline.
            void Refresh(WarCompany company,int target)
            {
                for(int i=0;i<WarCompany.ColumnCount;i++)
                    if(company.RunAt(i) is {Phase:2,AidOwn:true} aid&&
                       aid.AidColumn==target&&aid.AidStart==record.Start)aid.End=run.ContactEnd;
            }
            Refresh(commander,commander.CurrentColumn);
            int opposite=run.ContactWith-1;
            var second=Player(opposite);
            if(second!=null)
            {
                second.SortieAt(run.ContactColumn).Aid=record.Aid;
                second.RunAt(run.ContactColumn).ContactEnd=run.ContactEnd;
                second.RunAt(run.ContactColumn).Battle=arena;
                Refresh(second,run.ContactColumn);
            }
            else Schedule(Expeditions.Find(x=>x.Seat==opposite),run.ContactEnd);
        }

        static long NewDeadline(WarRecord record)
        {
            var projection=record.Replay().Battle;
            record.AdvanceTo(projection,int.MaxValue);
            return record.Start+projection.Ticks*TickMs;
        }

        void ReleaseResponders(int leader,long start,WarCombat battle,int slot=0)
        {
            foreach(var e in Expeditions)
                if(e.AssistFor==leader&&e.AssistColumn==slot&&e.AssistStart==start&&e.Phase!=2)WithdrawResponder(e,battle);
        }

        void WithdrawResponder(WarExpedition e,WarCombat battle)
        {
            long duration=Math.Max(1,e.Start-e.AssistLeft);
            if(e.Phase==0)
            {
                duration=Math.Max(1,Now-e.AssistLeft);
                long original=e.Travel;
                e.CutShort(Now);
                e.Travel=original;
            }
            else if(battle!=null)
            {
                for(int i=0;i<e.Survivors.Count;i++)
                    e.Survivors[i].Health=battle.SupportHealth(e.Seat,i);
                e.Losses+=e.Survivors.RemoveAll(u=>u.Health<=0);
                e.Count=e.Survivors.Count;
                if(e.Count>0)e.Kind=e.Survivors[0].Kind;
                e.AssistLost=battle.Win==e.AssistDefender;
            }
            e.Start=Now;e.Phase=2;
            Schedule(e,Now+(e.Count>0?duration:1));
        }
    }
}
