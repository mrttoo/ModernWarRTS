using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        public const int AidLimit=4,AidPay=160;

        // The caller names the public engagement, never its allegiance or outcome.
        public static int AidSide(WarFront w,WarCompany c,WarExpedition e)
        {
            if(c==null||e==null||e.HomeRaid&&e.ContactWith==0||e.ContactDefender||e.AssistStart>0||e.Phase!=1||e.Record?.Start!=e.Start||e.Start<=0||
               !w.Seats[e.Seat].AI||e.Site>=0&&w.Sites[e.Site].Counter>=0)return -1;
            int nation=w.Seats[c.Seat].Nation;
            if(nation==w.Seats[e.Seat].Nation)return 0;
            if(e.ContactWith>0)return nation==w.Seats[e.ContactWith-1].Nation?1:-1;
            if(e.Target>=0)
            {
                var home=w.Seats[e.Target];
                return home.AI&&home.Nation==nation?1:-1;
            }
            return e.Site>=0&&w.Sites[e.Site].Nation==nation?1:-1;
        }

        // Express deployment is based on straight-line distance. Normal contract
        // marching times routinely exceed the entire tactical engagement.
        public static long AidTravel(WarFront w,WarCompany c,WarExpedition e)
        {
            var home=w.Seats[c.Seat];
            if(e.ContactWith>0&&c.ActiveRun!=null)
                return Diversion(w,c,e,out var route)==null?ResponseTime(route):0;
            var to=e.ContactWith>0?e.Position(w.Now):e.Path[e.Path.Count-1];
            double dx=home.X-to.X,dy=home.Y-to.Y;
            return MarchTimeMultiplier*1000L*(3+Math.Min(6,(int)(Math.Sqrt(dx*dx+dy*dy)/(10*WarFront.MapScale))));
        }

        public static string AidError(WarFront w,WarCompany c,WarExpedition e)
            =>AidError(w,c,e,out _);

        public static string AidError(WarFront w,WarCompany c,WarExpedition e,out long eta)
            =>CheckAid(w,c,e,out eta,out _);

        static string CheckAid(WarFront w,WarCompany c,WarExpedition e,out long eta,out List<WarPoint> route)
        {
            eta=0;route=null;
            int side=AidSide(w,c,e);
            if(side<0)return "교전 중인 자국 부대만 지원할 수 있습니다.";
            if(w.Closing)return "시즌 정산 중입니다.";
            if(c.ActiveRun!=null)
            {
                if(e.ContactWith==0)return "기존 원정을 먼저 마치세요.";
                string error=Diversion(w,c,e,out route);
                if(error!=null)return error;
            }
            var me=w.Seats[c.Seat];
            if(me.Partner>=0)return "동반 작전을 먼저 해제하세요.";
            if(me.Defending>=0||me.Target>=0)return "기지전 진행 중에는 지원할 수 없습니다.";
            if((side==1?e.DefenseAid:e.AttackAid)!=0)return "이미 같은 편 지원대가 출발했습니다.";
            eta=route!=null?ResponseTime(route):AidTravel(w,c,e);
            if(w.Now+eta>=e.End)return "도착 전에 교전이 끝날 것으로 예상됩니다.";
            return null;
        }

        public static bool AidReady(WarFront w,WarCompany c,WarExpedition e,WarUnit unit)=>
            unit!=null&&!unit.Guard&&unit.Ready<=w.Now&&unit.Health>0&&!Away(c,unit.Id)&&
            (e.ContactWith==0?WarCombat.CanSupport(e.Mission,unit.Kind):
             unit.Kind!=4&&unit.Kind!=7&&(WarData.Domain(unit.Kind)==e.ContactDomain||WarData.Domain(unit.Kind)==2));

        static string DispatchAid(WarFront w,WarCompany c,WarCommand cmd,WarRun prior=null)
        {
            var e=w.Expeditions.Find(x=>x.Seat==cmd.A);
            if(e==null||e.Start.ToString()!=cmd.Text)return "선택한 교전이 종료되었습니다.";
            if(e.ContactDefender&&e.ContactWith>0)
            {
                int id=e.ContactWith-1;
                e=w.Expeditions.Find(x=>x.Seat==id&&x.ContactWith==cmd.A+1&&x.Start.ToString()==cmd.Text);
            }
            string error=CheckAid(w,c,e,out long eta,out var route);
            if(error!=null)return error;
            if(e.ContactWith>0&&c.ActiveRun!=null)
            {
                if(cmd.Ids is {Length:>0})return "행군 중인 원정대만 합류할 수 있습니다.";
                return Divert(w,c,e,route);
            }
            return SendVolunteers(w,c,e,cmd,eta,false,prior);
        }

        static string SendVolunteers(WarFront w,WarCompany c,WarExpedition e,WarCommand cmd,long eta,bool call,WarRun prior=null)
        {
            if(cmd.Ids==null||cmd.Ids.Length==0||cmd.Ids.Length>AidLimit)return "지원 병력 1~4기를 선택하세요.";
            var r=new WarRun{Mission=e.Mission,Site=e.Site,Target=e.Target,AidStart=call&&e.Phase==0?e.CallId:e.Start,AidSeat=e.Seat,
                CallId=call?e.CallId:0,AidDefender=call?DefendingCall(w,c,e):AidSide(w,c,e)==1,Start=w.Now,Day=w.Day,Duration=eta};
            foreach(int id in cmd.Ids)
            {
                var unit=DispatchUnit(c,id,prior);
                if(!AidReady(w,c,e,unit)||r.Squad.Exists(u=>u.Id==id))return "지원할 수 있는 병력을 다시 확인하세요.";
                r.Squad.Add(unit);
            }
            r.Original=r.Squad.Count;
            if(e.ContactWith>0)
            {
                bool air=r.Squad.TrueForAll(u=>WarData.Domain(u.Kind)==2);
                r.Path=BaseSupportRoute(w,c.Seat,e.Path,e.Position(w.Now),air?2:e.ContactDomain);
                if(r.Path.Count<2)return "교전 지점까지 이동할 수 없습니다.";
                StartContactAid(w,c,e,r);
                return null;
            }
            Plan(w,c,r);
            r.End=r.Start+r.Duration;
            r.Message="도착하면 즉시 전투에 합류합니다.\n합류 후에는 철수할 수 없습니다.";
            if(call)
            {
                if(r.AidDefender)
                {
                    e.DefenseSeat=c.Seat+1;e.DefenseColumn=c.CurrentColumn;
                    r.Message="방어 지원 출동 중입니다.\n먼저 도착하면 방어선에서 적을 기다립니다.";
                }
                else
                {
                    e.CallSeat=c.Seat+1;e.CallColumn=c.CurrentColumn;
                    r.Message="합동 공격 목표로 이동 중입니다.\n먼저 도착하면 요청 부대를 기다립니다.";
                }
            }
            if(!call||e.Phase==1)
            {
                if(r.AidDefender)e.DefenseAid=c.Seat+1;else e.AttackAid=c.Seat+1;
            }
            c.ActiveRun=r;c.Log=null;
            w.NextArrival=Math.Min(w.NextArrival,r.End);
            if(!r.AidDefender)w.RequestNpcDefense(e);
            return null;
        }

        static WarExpedition AidTarget(WarFront w,WarRun r)=>w.Expeditions.Find(e=>
            e.Seat==r.AidSeat&&e.Phase==1&&e.Record?.Start==r.AidStart);

        static void CancelAid(WarFront w,WarCompany c,WarRun r,string reason)
        {
            var e=r.CallId>0?CalledExpedition(w,r):AidTarget(w,r);
            if(e!=null)
            {
                if(r.CallId>0&&e.CallSeat==c.Seat+1){e.CallSeat=0;e.CallColumn=0;}
                if(r.CallId>0&&e.DefenseSeat==c.Seat+1){e.DefenseSeat=0;e.DefenseColumn=0;}
                if(r.CallId==0||e.ContactWith==0&&e.Phase==1)
                {
                    if(e.AttackAid==c.Seat+1)e.AttackAid=0;
                    if(e.DefenseAid==c.Seat+1)e.DefenseAid=0;
                }
            }
            Return(w,c,r,reason,w.Now);
        }

        static void AdvanceAid(WarFront w,WarCompany c,WarRun r)
        {
            var e=r.CallId>0?CalledExpedition(w,r):AidTarget(w,r);
            if(r.CallId>0&&r.Phase==0&&!AdvanceCall(w,c,r,e))return;
            if(r.Phase==0)
            {
                if(e?.Battle==null||e.Battle.Done||AidSide(w,c,e)!=(r.AidDefender?1:0))
                {
                    CancelAid(w,c,r,r.AidDetour?"교전 종료 · 기존 경로로 복귀":"합류 전 교전 종료 · 손실 없이 회군");
                    return;
                }
                Position(r,Math.Min(w.Now,r.End));
                if(w.Now<r.End)return;
                var wave=new WarAidWave{Seat=c.Seat,Tick=e.Battle.Ticks,Defender=r.AidDefender};
                foreach(var u in r.Squad)
                    wave.Units.Add(new WarUnit{Id=wave.Units.Count+1,Kind=u.Kind,Health=u.Health,XP=u.XP});
                r.Phase=2;r.Deployed=r.Squad.Count;r.Message="지원대 합류";
                r.Guards=e.Record.Guards;r.Defenses=e.Record.Defenses;
                w.JoinAid(e,wave);
            }

            // A restored front reconstructs one shared arena, even if each
            // participant had a serialized copy in their private report.
            if(e?.Battle==null)return;
            var b=r.Battle=e.Battle;
            r.End=e.End;r.Last=w.Now;
            if(!b.Done)return;
            w.FinishRelief(c,w.Now);
            SettleAid(w,c,r,e.Record);
        }

        internal static void SettleAid(WarFront w,WarCompany c,WarRun r,WarRecord record)
        {
            var b=r.Battle;
            r.Won=b.Win!=r.AidDefender;
            r.Pay=r.Won&&!r.AidOwn?AidPay:0;
            c.Gold+=r.Pay;
            for(int i=0;i<r.Squad.Count;i++)
            {
                var u=r.Squad[i];
                u.Health=b.SupportHealth(c.Seat,i,r.AidOwn?c.CurrentColumn:0);
                if(u.Health<=0){r.Dead.Add(u.Copy());r.Loss+=WarData.Prices[u.Kind];}
                Hurt(c,u,u.Health,w.Now+r.Duration);
            }
            r.Squad.RemoveAll(u=>u.Health<=0);
            c.ActiveSortie=new WarRecord{Start=record.Start,Mission=record.Mission,Site=record.Site,Defender=r.AidDefender,
                Squad=record.Squad,Guards=record.Guards,Defenses=record.Defenses,Aid=record.Aid,Ticks=b.Ticks,
                FieldCell=b.FieldCell,ForestSides=record.ForestSides};
            Return(w,c,r,(r.AidDefender?"방어":"공격")+(r.Won?" 지원 성공":" 지원 실패"),w.Now);
            if(r.Squad.Count==0)r.End=w.Now;
        }
    }

    public sealed partial class WarFront
    {
        internal void JoinAid(WarExpedition e,WarAidWave wave)
        {
            var record=e.Record;
            (record.Aid??=new List<WarAidWave>()).Add(wave);
            if(e.HomeRaid&&e.ContactWith==0)Player(e.Target).Defense.Aid=record.Aid;
            record.AdvanceTo(e.Battle,wave.Tick);
            // An intervention changes the expected end. Project on a separate
            // arena so timers, targets, shots and HP in the live fight survive.
            Schedule(e,NewDeadline(record));
            if(e.ContactWith>0)
                Schedule(Expeditions.Find(x=>x.Seat==e.ContactWith-1),e.End);
            foreach(var p in Profiles)
            for(int i=0;i<WarCompany.ColumnCount;i++)
                if(p.Company.RunAt(i) is {Phase:2} r&&!r.AidOwn&&r.AidStart==e.Start&&r.AidSeat==e.Seat)
                    r.End=e.End;
        }
    }
}
