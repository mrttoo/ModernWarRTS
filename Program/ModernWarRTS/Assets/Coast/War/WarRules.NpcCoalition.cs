using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        // A wave launches several operations at the same instant. Neither the
        // timestamp nor the seat alone is enough to identify a joint attack.
        internal static bool NpcAllyOf(WarExpedition member,WarExpedition leader)=>
            member.NpcJoint&&member.Phase<2&&member.ReliefFor==leader.Seat&&
            member.NpcAssaultId==leader.CallId&&member.Mission==leader.Mission&&
            member.Site==leader.Site&&member.Target==leader.Target;

        public static WarExpedition NpcAttackLeader(WarFront w,WarExpedition member)
        {
            if(member==null||member.Phase>=2)return null;
            if(member.CallId>0)return member;
            if(!member.NpcJoint)return null;
            foreach(var leader in w.Expeditions)
                if(leader.CallId>0&&leader.Phase<2&&NpcAllyOf(member,leader))return leader;
            if(member.ReliefDefender&&w.DefenseNotices!=null)
                foreach(var leader in w.DefenseNotices)
                    if(NpcAllyOf(member,leader))return leader;
            return null;
        }

        public static int NpcAttackAllies(WarFront w,WarExpedition leader)=>CountAllies(w,leader,false);
        public static int NpcDefenseAllies(WarFront w,WarExpedition leader)=>CountAllies(w,leader,true);

        static int CountAllies(WarFront w,WarExpedition leader,bool defense)
        {
            if(leader==null||leader.CallId<=0||leader.Phase>=2)return 0;
            int count=0;
            foreach(var e in w.Expeditions)if(e.ReliefDefender==defense&&NpcAllyOf(e,leader))count++;
            return count;
        }
    }

    public sealed partial class WarFront
    {
        // A lone raider can become a joint attack later, when a player
        // accepts its invitation. A garrison calls at most once per attack.
        internal void RequestNpcDefense(WarExpedition leader)
        {
            if(leader.CallId<=0||leader.DefenseCall||leader.HomeRaid||leader.Phase>=2||leader.ContactWith!=0)return;
            int nation=WarRules.DefenseNation(this,leader);
            if(nation<0||nation==Seats[leader.Seat].Nation)return;
            leader.DefenseCall=true;
            InviteNpcAllies(leader,true);
        }

        void InviteNpcAllies(WarExpedition leader,bool defense)
        {
            int nation=defense?WarRules.DefenseNation(this,leader):Seats[leader.Seat].Nation;
            int reserve=ReservedSeats(nation);
            var goal=leader.Path[leader.Path.Count-1];
            for(int i=0;i<2;i++)
            {
                var npc=NearestRelief(nation*32,leader.Mission,goal,out _,out int free);
                if(npc==null||free<=reserve)break;
                int kind=ReliefKind(npc,leader.Mission);
                var ally=new WarExpedition{
                    Seat=npc.Id,Mission=leader.Mission,Site=leader.Site,Target=leader.Target,
                    NpcJoint=true,JointAttack=true,ReliefDefender=defense,ReliefFor=leader.Seat,NpcAssaultId=leader.CallId,
                    ReliefStart=leader.CallId,Start=Now,Count=Math.Min(2,npc.Strength-1),
                    Kind=kind,ReliefSecond=kind==5?5:0,
                    Path=kind==5?new List<WarPoint>{new WarPoint(npc.X,npc.Y),new WarPoint(goal.X,goal.Y,WarLeg.Air)}:
                        WarRules.ExpeditionRoute(this,npc,leader.Mission,leader.Site,leader.Target)
                };
                // Use the NPC road clock but muster ahead of the main force.
                // No reservation on the target or player response slot is taken.
                double pace=kind==5?.65:2.55;
                int slots=(int)Math.Ceiling(ally.Distance()*pace/(15*MapScale));
                if(leader.Phase==1&&leader.ContactWith==0)
                {
                    ally.Travel=4000L*Math.Clamp((int)Math.Ceiling(ally.Distance()/(24d*MapScale)),1,3);
                    if(Now+ally.Travel>=leader.End)break;
                }
                else
                {
                    long remaining=leader.ContactWith==0?leader.End-Now:leader.MarchEnd-leader.Start;
                    long limit=remaining*4/5;
                    long march=MarchSlotMs*Math.Min(Math.Max(1,slots),Math.Max(1L,limit/MarchSlotMs));
                    ally.Travel=Math.Max(4000,Math.Min(limit,march));
                }
                LaunchRelief(npc,ally);
            }
        }

        void ArriveNpcAlly(WarExpedition ally)
        {
            var leader=WarRules.NpcAttackLeader(this,ally);
            if(leader==null||ally.Phase!=0||Now>=End-180000)
            {
                RecallColumn(ally,null,Now);
                return;
            }
            ally.Phase=1;ally.Start=Now;
            // A leader held up on the road must not draw these units away
            // from the objective. Only the target battle releases the wait.
            ally.AssaultWaiting=true;
            Schedule(ally,End-180000);
            if(leader.ContactWith!=0||leader.Phase!=1||leader.Battle==null||leader.Battle.Done)return;
            ally.AssaultWaiting=false;
            ally.ReliefStart=leader.Start;
            JoinAid(leader,ReliefWave(ally,leader.Battle.Ticks));
        }

        List<WarAidWave> MusterNpcAllies(WarExpedition leader,out ulong formation,out bool enRoute)
        {
            formation=0;enRoute=false;
            if(leader.CallId<=0)return null;
            List<WarAidWave> allies=null;
            foreach(var ally in Expeditions)
            {
                if(!WarRules.NpcAllyOf(ally,leader))continue;
                if(ally.Phase==0){enRoute=true;continue;}
                ally.AssaultWaiting=false;
                ally.Start=ally.ReliefStart=leader.Start;
                (allies??=new List<WarAidWave>()).Add(ReliefWave(ally,0));
                // Eleven bits per company, including side and a one-unit code.
                int second=ally.Count==1?0:ally.ReliefSecond+1;
                formation=(formation<<11)|(uint)(1+ally.Kind+16*second+(ally.ReliefDefender?1024:0));
            }
            return allies;
        }

        void RecallNpcAllies(WarExpedition leader,NpcBattleResult result=default)
        {
            if(leader.CallId<=0)return;
            int fallen=result.FallenAllies;
            foreach(var ally in Expeditions)
            {
                if(!WarRules.NpcAllyOf(ally,leader))continue;
                int count=ally.Count;
                // Only a skipped, NPC-only simulation uses the cached casualty
                // bits. Live or restored fights use each owner's actual units.
                if(leader.SkippedBattle.Ticks>0)
                {
                    ally.Won=result.Won!=ally.ReliefDefender;
                    RecallColumn(ally,null,Now,fallen);
                    fallen>>=count;
                }
                else RecallColumn(ally,leader.Battle,Now);
            }
        }
    }
}
