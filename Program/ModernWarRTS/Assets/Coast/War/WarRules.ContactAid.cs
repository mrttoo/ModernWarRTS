using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        internal static int TravelDomain(WarLeg mode)=>mode==WarLeg.Air?2:
            mode==WarLeg.Fleet||mode==WarLeg.Transport?1:0;
        internal static int MarchDomain(WarRun r,bool fleet)=>fleet?1:
            TravelDomain(r.Path[Math.Min(Math.Max(1,r.Leg),r.Path.Count-1)].Mode);

        internal static bool InSupportRange(WarPoint a,WarPoint b)
        {
            float x=a.X-b.X,y=a.Y-b.Y;
            return x*x+y*y<=WarFront.AssistRadius*WarFront.AssistRadius;
        }
        internal static long ResponseTime(List<WarPoint> route)=>
            MarchTimeMultiplier*Math.Max(1000,(long)Math.Ceiling(Length(route)*WarFront.MapScale/12*1000));

        static string Diversion(WarFront w,WarCompany c,WarExpedition e,out List<WarPoint> route)
            =>Diversion(w,c.ActiveRun,e.ContactDomain,e.Path,e.Position(w.Now),true,out route);

        static string Diversion(WarFront w,WarRun r,int targetDomain,List<WarPoint> target,
            WarPoint to,bool nearby,out List<WarPoint> route)
        {
            route=null;
            if(r.Phase!=0||r.AidStart>0||r.ContactWith!=0||r.Early||r.Practice||r.Mission==11||
               r.Partner>=0||r.Squad.Count==0||r.Path.Count<2)
                return "단독으로 출발한 일반 원정대가 필요합니다.";
            var p=r.MarchView();
            Position(p,w.Now);
            int domain=MarchDomain(p,false);
            bool fleet=domain!=targetDomain&&domain!=2&&targetDomain==1&&p.Fleet is {Count:>1};
            if(fleet)domain=1;
            if(domain!=targetDomain&&domain!=2)return "다른 이동 구역의 조우전입니다.";
            var from=fleet?new WarPoint(p.FleetX,p.FleetY):new WarPoint(p.X,p.Y);
            if(nearby&&!InSupportRange(from,to))return "원정대가 조우전에서 너무 멉니다.";
            route=SupportRoute(w,fleet?p.Fleet:p.Path,from,target,to,domain);
            if(route.Count<2)return "조우전까지 연결된 경로가 없습니다.";
            if(!r.Squad.Exists(u=>u.Kind!=4&&u.Kind!=7&&Joins(r,u,fleet)))return "합류할 전투 병력이 없습니다.";
            return null;
        }

        static bool Joins(WarRun r,WarUnit u,bool fleet)
        {
            if(r.Fleet==null||r.Fleet.Count<2)return true;
            bool ship=WarData.Domain(u.Kind)==1&&(u.Kind!=4||!r.Path.Exists(p=>p.Mode==WarLeg.Transport));
            return ship==fleet;
        }

        static string Divert(WarFront w,WarCompany c,WarExpedition e,List<WarPoint> route)
        {
            var prior=c.ActiveRun;
            Position(prior,w.Now);
            bool fleet=e.ContactDomain==1&&MarchDomain(prior,false)==0;
            var aid=new WarRun{Start=w.Now,Day=w.Day,Duration=ResponseTime(route),Path=route,
                AidDefender=AidSide(w,c,e)==1,AidStart=e.Start,AidSeat=e.Seat,AidDetour=true,AidPausedAt=w.Now};
            foreach(var u in prior.Squad)if(Joins(prior,u,fleet))aid.Squad.Add(u.Copy());
            aid.Original=aid.Squad.Count;
            c.PausedRun=prior;
            StartContactAid(w,c,e,aid);
            return null;
        }

        static void StartContactAid(WarFront w,WarCompany c,WarExpedition e,WarRun r)
        {
            r.Mission=14;r.Site=r.Target=-1;r.AidContact=true;
            r.AidAlly=r.AidDefender?e.ContactWith-1:e.Seat;
            r.End=r.Start+r.Duration;
            Position(r,w.Now);
            r.Message="자국 부대 조우전 지원 중";
            if(r.AidDefender)e.DefenseAid=c.Seat+1;else e.AttackAid=c.Seat+1;
            c.ActiveRun=r;c.Log=null;
            w.NextArrival=Math.Min(w.NextArrival,r.End);
        }

        static void FinishDiversion(WarFront w,WarCompany c,WarRun aid)
        {
            var prior=c.PausedRun;
            c.PausedRun=null;c.ActiveRun=prior;
            long pause=w.Now-aid.AidPausedAt;
            prior.Start+=pause;prior.End+=pause;
            prior.ClearUntil=w.Now+WarFront.BreakAwayMs;
            foreach(var dead in aid.Dead)
            {
                prior.Squad.RemoveAll(u=>u.Id==dead.Id);
                prior.Dead.Add(dead);
            }
            prior.Loss+=aid.Loss;
            foreach(var survivor in aid.Squad)
            {
                var original=prior.Squad.Find(u=>u.Id==survivor.Id);
                if(original!=null)original.Health=survivor.Health;
            }
            if(aid.Battle!=null)
            {
                Record(c,(aid.Won?"조우전 지원 성공":"조우전 지원 실패")+"  ·  +"+aid.Pay+" G  ·  손실 "+aid.Dead.Count);
                WarCombat.Recommend(prior);
            }
            // Reunite the detachment with any troops left on the original
            // route before retracing the march. Never duplicate the aid wave.
            if(aid.HomeCallId>0)
            {
                prior.HomeCallId=aid.HomeCallId;prior.HomeRaider=aid.HomeRaider;
                prior.ResumeAfterDefense=aid.ResumeAfterDefense&&!prior.AssaultOver;
                Return(w,c,prior,"조우전 지원 종료 · 기지 방어 복귀",w.Now);
                if(prior.Squad.Count==0)FinishLostColumn(w,c,prior);
                return;
            }
            if(aid.Battle!=null)
            {
                if(!aid.Won||prior.Squad.Count==0||ValidateAssault(c,prior)!=null)
                {
                    Return(w,c,prior,aid.Won?"필수 병력 손실로 회군":"조우전 지원 실패 · 회군",w.Now);
                    if(prior.Squad.Count==0)FinishLostColumn(w,c,prior);
                    return;
                }
            }
            if(prior.AssaultOver)
            {
                Return(w,c,prior,"합동 공격 종료 · 회군",w.Now);
                return;
            }
            prior.Message=aid.Won?"지원 성공 · 기존 임무 재개":"기존 임무 재개";
            Position(prior,w.Now);
        }
    }
}
