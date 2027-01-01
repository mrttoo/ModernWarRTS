using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast
{
    public sealed partial class WarFront
    {
        // A home is attacked only by a coalition. Reserve space for new
        // companies and a real second attacker before locking the target.
        WarSeat HomeTarget(WarSeat raider,int country)
        {
            WarSeat target=null;
            foreach(var profile in Profiles)
            {
                var c=profile.Company;
                var s=Seats[c.Seat];
                if(s.Nation!=country||s.AI||s.Shield>Now||s.Target>=0||s.Defending>=0||
                    c.Stage<2||c.Level(0)<2||Now-profile.Seen>180000)continue;
                if(target==null||s.Shield<target.Shield)target=s;
            }
            if(target==null)return null;
            int free=0,first=raider.Nation*32;
            bool help=false;
            for(int i=first;i<first+32;i++)
            {
                var other=Seats[i];
                if(other==raider||!AvailableAi(other))continue;
                free++;
                if(AbleToHelp(other,13))help=true;
            }
            return help&&free>ReservedSeats(raider.Nation)?target:null;
        }

        void MobilizeHomeRaid(WarExpedition e)
        {
            e.HomeRaid=true;
            var c=Player(e.Target);
            c.HomePlan=new WarRecord{Start=e.CallId,Mission=13,Site=-1,Defender=true,
                Defenses=c.Buildings.Where(b=>b.Level>0).Select(b=>b.Copy()).ToList(),
                Guards=c.Units.Where(u=>u.Guard&&u.Ready<=Now&&!WarRules.Away(c,u.Id)).Select(u=>u.Copy()).ToList()};
            InviteNpcAllies(e,false);
            c.Log=Seats[e.Seat].Name+"의 합동 습격 · 기지 방어 준비";
        }

        internal string CallHomeSupport(WarExpedition e)
        {
            InviteNpcAllies(e,true);
            if(WarRules.NpcDefenseAllies(this,e)==0)return "시간 안에 출진할 자국 용병단이 없습니다.";
            e.HomeSupport=true;
            return null;
        }

        void OpenHomeBattle(WarExpedition e,List<WarAidWave> allies)
        {
            var c=Player(e.Target);
            var plan=c.HomePlan;
            var record=WarNpcTactics.Create(this,e);
            record.Guards=plan.Guards;
            record.Defenses=plan.Defenses;
            if(allies!=null)record.Aid=allies;
            // Assemble all opening waves before projecting a single deadline.
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var r=c.RunAt(i);
                if(r is {HomeWaiting:true}&&WarRules.HomeOrder(r,e))
                    record.Aid.Add(WarRules.HomeWave(c.Seat,i,r,0));
            }
            e.Record=record;
            e.Battle=record.Replay().Battle;
            // Defense.Ticks stays zero while the owner is watching live.
            // The shared battle record carries the authoritative simulation tick.
            c.Defense=new WarRecord{Start=Now,Mission=13,Site=-1,Defender=true,FieldCell=record.FieldCell,
                Defenses=record.Defenses,Guards=record.Guards,Squad=record.Squad,Aid=record.Aid};
            c.HomePlan=null;
            Schedule(e,NewDeadline(record));
        }
    }

    public static partial class WarRules
    {
        public static WarExpedition HomeRaid(WarFront w,WarCompany c)
        {
            if(c==null||w==null||w.Seats[c.Seat].Defending<0)return null;
            foreach(var e in w.Expeditions)
                if(e.HomeRaid&&e.Target==c.Seat&&e.Phase<2)return e;
            if(w.DefenseNotices!=null)
                foreach(var e in w.DefenseNotices)
                    if(e.HomeRaid&&e.Target==c.Seat)return e;
            return null;
        }

        internal static bool HomeOrder(WarRun r,WarExpedition e)=>
            e!=null&&e.CallId>0&&r.HomeCallId==e.CallId&&r.HomeRaider==e.Seat;

        // The front owns these orders. A sleeping client, a spectator and a
        // reconnect must all see the same deployment and the same casualties.
        static string SetHomeAuto(WarFront w,WarCompany c,int option,int value)
        {
            if(option==1)return SetHomeRecall(w,c,WarCompany.AllColumns,value);
            if(option!=0||(uint)value>1)return "자동 방어 설정을 확인하세요.";
            bool enabled=value==1;
            if(c.AutoHomeSupport==enabled)return null;
            c.AutoHomeSupport=enabled;
            if(enabled)AutoHomeDefense(w,c,columns:0);
            return null;
        }

        static string SetHomeRecall(WarFront w,WarCompany c,int columns,int value)
        {
            if((uint)value>1)return "자동 복귀 설정을 확인하세요.";
            int before=c.AutoRecallMask();
            int after=value==1?before|columns:before&~columns;
            if(before==after)return null;
            c.AutoHomeRecall=after==WarCompany.AllColumns;
            c.PartialHomeRecall=c.AutoHomeRecall?0:after;
            // Editing one slot during a siege must never redirect other
            // deployments, even if their standing orders are also enabled.
            if(value==1)AutoHomeDefense(w,c,support:false,columns:after&~before);
            return null;
        }

        internal static void AutoHomeDefense(WarFront w,WarCompany c,bool support=true,int columns=WarCompany.AllColumns)
        {
            support&=c.AutoHomeSupport;
            columns&=c.AutoRecallMask();
            int raider=w.Seats[c.Seat].Defending;
            if(raider<0||(!support&&columns==0))return;
            var raid=HomeRaid(w,c);
            long call;
            if(raid!=null)
            {
                call=raid.CallId;
                if(support&&!raid.HomeSupport&&HomeSupportError(w,c)==null)w.CallHomeSupport(raid);
            }
            else
            {
                // A PvP march can be cancelled. Wait for actual combat before
                // interrupting the defender's other contracts.
                if(w.Seats[raider].AI||c.Defense is not {Start:>0,Ticks:0})return;
                call=c.Defense.Start;
                if(support)RequestNpc(w,c,new WarCommand{A=1,Text=call.ToString()});
            }
            // Recall once at the alarm. New deployments after the alarm
            // remain under the player's control.
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                if((columns&(1<<i))==0)continue;
                using var scope=c.UseColumn(i);
                RecallHome(w,c,raider,call,automatic:true);
            }
        }

        public static string HomeSupportError(WarFront w,WarCompany c)
        {
            var e=HomeRaid(w,c);
            if(e==null||w.Finished)return "진행 중인 기지 습격이 없습니다.";
            if(e.HomeSupport)return "이미 방어 지원을 요청했습니다.";
            if(e.Phase==1&&e.ContactWith==0&&e.End-w.Now<=4000)return "전투 종료 전 도착할 수 없습니다.";
            return w.HasRelief(c.Seat,13)?null:"출동 가능한 자국 용병단이 없습니다.";
        }

        static bool HomeUnit(WarUnit u)=>u.Health>0&&WarCombat.CanSupport(13,u.Kind);

        public static string HomeRecallError(WarFront w,WarCompany c,int column)
        {
            var e=HomeRaid(w,c);
            if(e==null||w.Finished)return "진행 중인 기지 습격이 없습니다.";
            return RecallBlocked(c,column,e.Seat,e.CallId);
        }

        static string RecallBlocked(WarCompany c,int column,int raider,long call)
        {
            if((uint)column>=WarCompany.ColumnCount)return "부대 번호를 확인하세요.";
            var r=c.RunAt(column);
            if(r==null||r.Phase>=4)return "출진 중인 부대가 아닙니다.";
            if(r.WaitingRefill)return "기지에서 보충 병력을 기다리고 있습니다.";
            if(r.HomeCallId==call&&r.HomeRaider==raider)return "이미 방어 복귀 명령을 내렸습니다.";
            if(r.Practice||r.Mission==11)return "모의전과 보급 부대는 복귀할 수 없습니다.";
            var columnRun=r.AidDetour?c.SuspendedAt(column):r;
            if(columnRun==null||!columnRun.Squad.Exists(HomeUnit))return "기지전에 투입할 지상군이나 전투 항공기가 없습니다.";
            return null;
        }

        static long ReturnTime(WarRun r)
        {
            double distance=Math.Max(Length(r.Path),r.Fleet==null?0:Length(r.Fleet));
            return 4000L*Math.Clamp((int)Math.Ceiling(distance/24),1,3);
        }

        public static long HomeRecallEta(WarFront w,WarCompany c,int column)
        {
            var r=c?.RunAt(column);
            if(r==null||r.Phase>=4||r.WaitingRefill||r.HomeWaiting||r.HomeFighting)return 0;
            long eta=HomeLegEta(r,w.Now);
            if(r.AidDetour&&c.SuspendedAt(column) is {} prior)
                eta+=HomeLegEta(prior,r.AidPausedAt);
            return eta;
        }

        static long HomeLegEta(WarRun r,long now)
        {
            if(r.Phase==2)return ReturnTime(r);
            if(r.Phase==3&&r.HomeCallId>0)return Math.Max(0,r.End-now);
            if(r.Phase==1&&!r.Encounter)return Math.Min(r.Duration,ReturnTime(r));
            // Preview the same leg cut as a real recall, without mutating it.
            var preview=r.MarchView();
            preview.Path=new List<WarPoint>(r.Path);
            preview.Fleet=r.Fleet==null?new List<WarPoint>():new List<WarPoint>(r.Fleet);
            if(r.Phase!=1)Position(preview,now);
            CutRoute(preview);
            long remaining=r.Phase==3?r.End-now:r.Phase==1?r.CompletedLeg:
                r.WaitingForNpc?r.Duration:r.CompletedLeg+now-r.Start;
            return Math.Max(0,Math.Min(remaining,ReturnTime(preview)));
        }

        static string OrderHomeDefense(WarFront w,WarCompany c,WarCommand cmd,bool support)
        {
            var e=HomeRaid(w,c);
            if(e==null||cmd.A!=e.Seat||cmd.Text!=e.CallId.ToString())return "기지 습격이 종료되었거나 변경되었습니다.";
            if(support)return HomeSupportError(w,c)??w.CallHomeSupport(e);
            return RecallHome(w,c,e.Seat,e.CallId);
        }

        static string RecallHome(WarFront w,WarCompany c,int raider,long call,bool automatic=false)
        {
            var error=RecallBlocked(c,c.CurrentColumn,raider,call);
            if(error!=null)return error;
            var r=c.ActiveRun;
            r.HomeCallId=call;r.HomeRaider=raider;
            // A battle at the actual objective will settle normally. Only an
            // unfinished outbound leg, deployment or detour can be resumed.
            if(automatic&&r.Partner<0&&!r.AssaultOver&&!r.ContactReturn&&
                (r.Phase<2||r.AidDetour||r.ContactWith!=0||r.Encounter&&r.Phase==2))
                r.ResumeAfterDefense=true;
            if(r.Phase==3)ExpediteHome(r,w.Now);
            else if(r.Phase==2||r.ContactWith!=0)r.Message="현재 교전 종료 후 기지 방어 복귀";
            else
            {
                error=Recall(w,c);
                if(error!=null){r.HomeCallId=0;r.HomeRaider=0;r.ResumeAfterDefense=false;return error;}
            }
            if(r.Phase==3)
            {
                r.Message="기지 방어를 위해 복귀 중입니다.";
                if(r.End<=w.Now)Advance(w,c,r);
            }
            return null;
        }

        // Travel back along the portion already traversed, including any
        // ferry connection. A column already returning never loses progress.
        static void ExpediteHome(WarRun r,long at)
        {
            Position(r,at);
            CutRoute(r);
            r.Duration=Math.Max(0,Math.Min(r.End-at,ReturnTime(r)));
            r.Start=at;r.End=at+r.Duration;
        }

        static bool HomeArrival(WarFront w,WarCompany c,WarRun r)
        {
            if(!r.Squad.Exists(HomeUnit))return false;
            // For PvP the attacking column advances the shared battle. It
            // inserts any arrivals after stepping to the current front time.
            if(c.Defense is {Ticks:0} defense&&defense.Start==r.HomeCallId&&
               w.Seats[c.Seat].Defending==r.HomeRaider&&!w.Seats[r.HomeRaider].AI)
            {
                r.HomeWaiting=true;
                return true;
            }
            var e=HomeRaid(w,c);
            if(!HomeOrder(r,e))return false;
            if(e.ContactWith==0&&e.Phase==1)
            {
                if(e.Battle==null||e.Battle.Done)return false;
                w.JoinAid(e,HomeWave(c.Seat,c.CurrentColumn,r,e.Battle.Ticks));
            }
            else
            {
                r.HomeWaiting=true;
                r.Message="기지 도착 · 습격 대비 중";
            }
            return true;
        }

        static void ReinforcePlayerHome(WarFront w,WarCompany attacker,WarCompany owner,WarCombat battle)
        {
            // Depending on profile order the defender may still be due to
            // tick at this same instant. Use the arrival deadline in either case.
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var r=owner.RunAt(i);
                if(r is not {Phase:3,HomeFighting:false,AidDetour:false}||r.End>w.Now||
                   r.HomeRaider!=attacker.Seat||r.HomeCallId!=owner.Defense.Start||!r.Squad.Exists(HomeUnit))continue;
                Position(r,w.Now);
                var wave=HomeWave(owner.Seat,i,r,battle.Ticks);
                attacker.ActiveSortie.Aid.Add(wave);
                owner.Defense.Aid.Add(wave);
                battle.AddSupport(wave);
            }
        }

        internal static WarAidWave HomeWave(int seat,int column,WarRun r,int tick)
        {
            var wave=new WarAidWave{Seat=seat,Column=column,Defender=true,Tick=tick};
            foreach(var u in r.Squad)
                if(HomeUnit(u))wave.Units.Add(u.Copy());
            r.HomeWaiting=false;r.HomeFighting=true;
            r.Message="기지 방어전에 합류했습니다.";
            return wave;
        }

        internal static void CloseHomeBattle(WarFront w,WarExpedition e,WarCombat battle)
        {
            var c=w.Player(e.Target);
            c.HomePlan=null;
            // A later encounter on the attacker's way back is a separate fight.
            e.HomeRaid=e.HomeSupport=false;
            string result=battle==null?"적 습격 부대 패퇴":battle.Win?"기지 방어 실패":"기지 방어 성공";
            if(battle!=null)
            {
                c.Defense.Ticks=battle.Ticks;
                foreach(var u in c.Defense.Guards)Hurt(c,u,battle.GuardHealth(u.Id),w.Now);
                // Do not expose the player's roster on the returning enemy.
                e.Record=null;
            }
            // Release the siege lock before validating fresh aid orders.
            if(w.Seats[c.Seat].Defending==e.Seat)w.Seats[c.Seat].Defending=-1;
            FinishHomeColumns(w,c,e.Seat,e.CallId,battle,w.Now,result);
            Record(c,result+" · "+w.Seats[e.Seat].Name+(battle!=null?" / 파괴율 "+battle.Damage+"%":""));
        }

        // Snapshot before releasing ANY returning column. Otherwise a healthy
        // survivor from a later column would look like a spare at the base.
        static List<WarUnit> HomeReserves(WarFront w,WarCompany c)=>c.Units
            .Where(u=>!u.Guard&&u.Ready<=w.Now&&u.Health>0&&!Away(c,u.Id)).ToList();

        static bool Unfilled(WarRun run,WarUnit dead)=>
            run.RefilledLossIds==null||Array.IndexOf(run.RefilledLossIds,dead.Id)<0;

        // Revalidate the exact original objective after all defense casualties
        // are known. A stale call must not attach to that NPC's next battle.
        static void ResumeHomeMission(WarFront w,WarCompany c,WarRun prior,List<WarUnit> reserves,bool trained=false)
        {
            prior.ResumeAfterDefense=false;
            int slot=c.CurrentColumn;
            string mission=prior.AidStart>0?(prior.AidContact?"조우전 지원":prior.AidDefender?"방어 지원":"공격 지원"):
                prior.Site>=0?w.Sites[prior.Site].Name:WarData.Missions[prior.Mission];
            string label=$"{slot+1}부대 · "+mission;
            // Plan locally. Commit reserve assignments only once the original
            // mission (including any site or relief reservation) is accepted.
            var ids=prior.Squad.Select(u=>u.Id).ToList();
            var filled=new List<int>();
            var shortage=new List<int>();
            foreach(var dead in prior.Dead)
            {
                if(ids.Count+shortage.Count>=prior.Original)break;
                if(!Unfilled(prior,dead))continue;
                var spare=reserves.Find(u=>u.Kind==dead.Kind&&!ids.Contains(u.Id));
                if(spare==null){shortage.Add(dead.Kind);continue;}
                ids.Add(spare.Id);
                filled.Add(dead.Id);
            }
            string error=w.Closing?"시즌 종료 정산 중":
                prior.AssaultOver||prior.Partner>=0||w.Seats[c.Seat].Partner>=0?"기존 작전 종료":null;
            string unavailable=null;
            bool immediate=!c.AutoRefill(slot);
            if(error==null&&!immediate&&!trained&&shortage.Count>0)
            {
                unavailable=QueueRefill(w,c,prior,ids,shortage);
                if(unavailable==null)
                {
                    reserves.RemoveAll(u=>ids.Contains(u.Id));
                    return;
                }
                // No order was charged. Keep the established fallback for
                // companies that cannot train the remaining types.
                Record(c,$"{slot+1}부대 · 보충 생산 불가 · "+unavailable);
            }
            if(ids.Count==0)error??=unavailable??"출진 가능한 병력 없음";
            if(error==null)
            {
                var cmd=new WarCommand{Column=slot,Ids=ids.ToArray()};
                c.ActiveRun=null;
                if(prior.AidStart>0)
                {
                    cmd.A=prior.AidOwn?prior.AidColumn:prior.AidSeat;
                    cmd.Text=(prior.CallId>0?prior.CallId:prior.AidStart).ToString();
                    error=prior.AidOwn?DispatchColumnAid(w,c,cmd,prior):
                        prior.CallId>0?AnswerAttackCall(w,c,cmd,prior):DispatchAid(w,c,cmd,prior);
                }
                else
                {
                    cmd.A=prior.Mission;cmd.B=prior.Site;cmd.C=prior.Target;
                    cmd.Via=prior.Via;cmd.Text=prior.Safe?"safe":null;
                    error=March(w,c,cmd,prior);
                }
            }
            if(error!=null)
            {
                c.ActiveRun=prior;
                prior.Pay=prior.Bonus=prior.Merit=0;
                prior.Message="재출진 불가 · "+error;
                Record(c,label+" · "+prior.Message);
                return;
            }
            var run=c.ActiveRun;
            run.Dead=prior.Dead;run.Loss=prior.Loss;run.Original=prior.Original;
            run.RefilledLossIds=prior.RefilledLossIds;
            int missing=run.Original-run.Squad.Count;
            string refill="";
            if(filled.Count>0)
            {
                reserves.RemoveAll(u=>ids.Contains(u.Id));
                run.RefilledLossIds=(prior.RefilledLossIds??Array.Empty<int>()).Concat(filled).ToArray();
                var kinds=prior.Dead.Where(u=>filled.Contains(u.Id)).GroupBy(u=>u.Kind)
                    .Select(group=>$"{WarData.Units[group.Key]} {group.Count()}기").ToArray();
                refill=string.Join(" · ",kinds);
                run.RefillNotice=(refill.Length<=16?refill:$"{kinds.Length}개 병종 {filled.Count}기")+" 보충";
            }
            if(missing>0)
            {
                string notice=filled.Count==0?(immediate?"현재 병력으로 출진":"보충 생산 불가"):
                    refill.Length<=8?refill+" 보충":$"예비 {filled.Count}기 보충";
                run.RefillNotice=notice+$" · {missing}기 미보충";
            }
            run.Redeployed=true;
            run.Message=(immediate?"기지 방어 종료 · 즉시 출진":trained?"보충 생산 완료 · 자동 재출진":"기지 방어 종료 · 자동 재출진")+"\n"+
                (run.Ambush?"적 순찰대 접근 중":unavailable??"기존 임무를 계속합니다.");
            Record(c,label+$" · {run.Squad.Count}기 "+(immediate?"즉시 출진":"재출진")+(filled.Count>0?" · "+refill+" 보충":"")+
                (missing>0?$" · {missing}기 미보충":""));
        }

        static void FinishHomeColumns(WarFront w,WarCompany c,int raider,long call,WarCombat battle,long at,string result)
        {
            var reserves=HomeReserves(w,c);
            int arrivedMask=0;
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var r=c.RunAt(i);
                if(r==null||r.HomeCallId!=call||r.HomeRaider!=raider)continue;
                bool arrived=r.HomeWaiting||r.HomeFighting;
                if(r.HomeFighting&&battle!=null)
                {
                    int index=0;
                    foreach(var u in r.Squad)
                    {
                        if(!HomeUnit(u))continue;
                        u.Health=battle.SupportHealth(c.Seat,index++,i);
                        if(u.Health<=0){r.Dead.Add(u.Copy());r.Loss+=WarData.Prices[u.Kind];}
                        Hurt(c,u,u.Health,at);
                    }
                    r.Squad.RemoveAll(u=>u.Health<=0);
                }
                r.HomeWaiting=r.HomeFighting=false;r.HomeCallId=0;r.HomeRaider=0;
                if(arrived)
                {
                    arrivedMask|=1<<i;
                    r.Phase=4;r.End=at;
                    r.Message=result;
                }
                else if(r.Phase==3)r.Message=r.ResumeAfterDefense?"방어전 종료 · 기지 도착 후 재출진":"기지 방어전 종료 · 귀환 중";
                else if(r.Phase<3)
                {
                    r.ResumeAfterDefense=false;
                    r.Message="기지 방어전 종료 · 복귀 예약 해제";
                }
            }
            if(arrivedMask==0)return;
            // An armor-only wave may rely on another column's infantry to
            // capture the objective. Re-establish those marches first.
            for(int pass=0;pass<2;pass++)
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                if((arrivedMask&(1<<i))==0)continue;
                var run=c.RunAt(i);
                if(!run.ResumeAfterDefense)continue;
                bool infantry=run.Squad.Exists(u=>u.Kind==0)||run.Dead.Exists(u=>u.Kind==0&&Unfilled(run,u));
                if(infantry!=(pass==0))continue;
                using var scope=c.UseColumn(i);
                ResumeHomeMission(w,c,run,reserves);
            }
            int home=c.Units.Count(u=>!Away(c,u.Id));
            for(int i=0;i<WarCompany.ColumnCount;i++)
                if((arrivedMask&(1<<i))!=0&&c.RunAt(i).Phase==4)c.RunAt(i).HomeOnReturn=home;
        }
    }
}
