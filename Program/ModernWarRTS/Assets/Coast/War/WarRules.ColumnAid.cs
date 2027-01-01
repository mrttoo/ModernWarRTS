using System;
using System.Collections.Generic;

namespace Coast
{
    public static partial class WarRules
    {
        public static bool CanHelpColumn(WarCompany c,int source,int target)
        {
            if(c==null||source==target||(uint)source>=WarCompany.ColumnCount||
               c.RunAt(target) is not {Phase:2,ContactWith:>0}||c.SortieAt(target) is not {Start:>0})return false;
            var r=c.RunAt(source);
            return r==null||r.Phase==0&&r.AidStart==0&&r.ContactWith==0&&!r.Early&&!r.Practice&&
                   r.Mission!=11&&r.Partner<0&&r.Squad.Count>0&&r.Path.Count>1;
        }

        public static bool ColumnAidReady(WarFront w,WarCompany c,int target,WarUnit unit)
        {
            var lead=c.RunAt(target);
            return lead?.ContactWith>0&&unit!=null&&!unit.Guard&&unit.Ready<=w.Now&&unit.Health>0&&
                   unit.Kind!=4&&unit.Kind!=7&&!Away(c,unit.Id)&&
                   (WarData.Domain(unit.Kind)==lead.ContactDomain||WarData.Domain(unit.Kind)==2);
        }

        public static string ColumnAidError(WarFront w,WarCompany c,int source,int target,out long eta)
            =>ColumnRoute(w,c,source,target,out eta,out _);

        static string ColumnRoute(WarFront w,WarCompany c,int source,int target,out long eta,out List<WarPoint> route,WarRun resume=null)
        {
            eta=0;route=null;
            if(w.Closing)return "시즌 정산 중입니다.";
            if(!CanHelpColumn(c,source,target))return "대기 중이거나 임무로 이동 중인 다른 부대를 선택하세요.";
            var lead=c.RunAt(target);
            var r=c.RunAt(source);
            var point=lead.ContactFleet?new WarPoint(lead.FleetX,lead.FleetY):new WarPoint(lead.X,lead.Y);
            var path=lead.ContactFleet?lead.Fleet:lead.Path;
            if(r!=null)
            {
                string error=Diversion(w,r,lead.ContactDomain,path,point,false,out route);
                if(error!=null)return error;
            }
            else
            {
                if(resume==null&&!c.Units.Exists(u=>ColumnAidReady(w,c,target,u)))return "기지에 지원 가능한 병력이 없습니다.";
                route=BaseSupportRoute(w,c.Seat,path,point,lead.ContactDomain);
                if(route.Count<2)return "조우전까지 연결된 경로가 없습니다.";
            }
            // A company's own emergency response uses the mapped route at
            // forced-march speed so short encounters remain actionable.
            // Three base travel seconds (12 s on this front). Longer trips
            // exceed the lifetime of a normal field clash even at tick zero.
            eta=Math.Min(3000L*MarchTimeMultiplier,ResponseTime(route));
            if(w.Now+eta>=lead.ContactEnd)return "도착 전에 조우전이 끝날 것으로 예상됩니다.";
            return null;
        }

        static string DispatchColumnAid(WarFront w,WarCompany c,WarCommand cmd,WarRun resume=null)
        {
            int target=cmd.A;
            if(c.SortieAt(target)?.Start.ToString()!=cmd.Text||string.IsNullOrEmpty(cmd.Text))
                return "선택한 조우전이 종료되었습니다.";
            string error=ColumnRoute(w,c,cmd.Column,target,out long eta,out var path,resume);
            if(error!=null)return error;
            var lead=c.RunAt(target);
            var prior=c.ActiveRun;
            var aid=new WarRun{Start=w.Now,End=w.Now+eta,Duration=eta,Day=w.Day,Mission=14,Path=path,
                AidSeat=c.Seat,AidAlly=c.Seat,AidStart=c.SortieAt(target).Start,AidColumn=target,
                AidOwn=true,AidContact=true,AidDefender=lead.ContactDefender,
                Message=(target+1)+"부대 조우전 지원 중"};
            if(prior==null)
            {
                if(cmd.Ids==null||cmd.Ids.Length==0||cmd.Ids.Length>AidLimit)return "지원 병력 1~4기를 선택하세요.";
                foreach(int id in cmd.Ids)
                {
                    var u=DispatchUnit(c,id,resume);
                    if(!ColumnAidReady(w,c,target,u)||aid.Squad.Exists(x=>x.Id==id))return "지원 병력을 확인하세요.";
                    aid.Squad.Add(u);
                }
                if(lead.ContactDomain!=2&&aid.Squad.TrueForAll(u=>WarData.Domain(u.Kind)==2))
                {
                    var end=path[path.Count-1];
                    aid.Path=BaseSupportRoute(w,c.Seat,null,end,2);
                }
            }
            else
            {
                if(cmd.Ids is {Length:>0})return "행군 중에는 기존 편성으로 지원합니다.";
                Position(prior,w.Now);
                bool fleet=lead.ContactDomain==1&&MarchDomain(prior,false)==0;
                foreach(var u in prior.Squad)if(Joins(prior,u,fleet))aid.Squad.Add(u.Copy());
                aid.AidDetour=true;aid.AidPausedAt=w.Now;
                c.PausedRun=prior;
            }
            aid.Original=aid.Squad.Count;
            Position(aid,w.Now);
            c.ActiveRun=aid;c.Log=null;
            w.NextArrival=Math.Min(w.NextArrival,aid.End);
            return null;
        }

        internal static void MissedContact(WarFront w,WarCompany c,WarRun aid)
            =>Return(w,c,aid,aid.AidDetour?"교전 종료 · 기존 경로로 복귀":"교전 종료 · 기지로 귀환",w.Now);
    }

    public sealed partial class WarFront
    {
        // Called once per side after stepping the shared battle, before either
        // participant settles. Never restart the fight or grant a second bounty.
        void StepColumnAid(WarCompany commander,WarCompany side,WarRecord record,WarCombat battle)
        {
            int target=side.CurrentColumn;
            var lead=side.ActiveRun;
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var r=side.RunAt(i);
                if(r==null||!r.AidOwn||r.AidColumn!=target||r.AidStart!=record.Start||r.Phase>=3)continue;
                if(r.Phase==0)
                {
                    if(battle.Done)
                    {
                        using var slot=side.UseColumn(i);
                        WarRules.MissedContact(this,side,r);
                        continue;
                    }
                    if(Now<r.End)continue;
                    var wave=new WarAidWave{Seat=side.Seat,Column=i,Tick=battle.Ticks,Defender=r.AidDefender};
                    foreach(var u in r.Squad)
                        wave.Units.Add(new WarUnit{Id=wave.Units.Count+1,Kind=u.Kind,Health=u.Health,XP=u.XP});
                    JoinContact(commander,wave);
                    r.Phase=2;r.Deployed=r.Squad.Count;r.Message=(target+1)+"부대에 합류";
                    r.Guards=record.Guards;r.Defenses=record.Defenses;
                }
                r.Battle=battle;r.End=lead.ContactEnd;r.Last=Now;
                if(battle.Done)
                {
                    using var slot=side.UseColumn(i);
                    WarRules.SettleAid(this,side,r,record);
                }
            }
        }
    }
}
