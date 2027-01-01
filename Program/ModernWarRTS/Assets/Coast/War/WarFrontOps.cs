using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast
{
    [Serializable] public sealed class WarTeam
    {
        public int Nation, Code;
        public bool Leader;
        public long Until;
        public List<string> Names=new List<string>();
        public List<string> Owners=new List<string>();
        public WarTeam View(string owner)=>new WarTeam{Nation=Nation,Code=Code,Leader=Owners[0]==owner,Names=Names,Until=Until};
    }

    [Serializable] public sealed class WarReply
    {
        public WarFront Front;
        public WarCompany Company;
        public bool Joined, HasRun, HasBattle;
        public int ColumnCount;
        public string Error;
        public long Revision;
        public int Bracket, Threshold;
    }

    [Serializable] public sealed class WarInput
    {
        public int Season;
        public long Revision;
        public WarCommand Cmd;
    }

    public sealed partial class WarFront
    {
        string TeamOrder(string owner,WarCommand c)
        {
            var team=Teams.Find(t=>t.Owners.Contains(owner));
            if(c.Op=="teamleave")
            {
                if(team==null)return "참가 중인 팀이 없습니다.";
                int index=team.Owners.IndexOf(owner);
                team.Owners.RemoveAt(index);
                team.Names.RemoveAt(index);
                if(team.Names.Count==0)Teams.Remove(team);
                return null;
            }
            if(c.Op=="teamstart")
            {
                if(team==null||team.Owners[0]!=owner)return "팀장만 신청할 수 있습니다.";
                if(!CanJoin(team.Nation,team.Owners.Count))return "국가 인원 차이나 정원을 확인하세요.";
                if(Seats.Count(s=>s.Nation==team.Nation&&AvailableAi(s))<team.Owners.Count)return "AI 부대 귀환을 기다려 주세요.";
                if(Profiles.Exists(p=>team.Owners.Contains(p.Owner)))return "이미 계약한 인원이 있습니다.";
                string title=string.IsNullOrEmpty(c.Text)?"원정대 "+team.Code:c.Text.Trim();
                // A returning squad can restore its old identity only when all
                // participants actually belonged to it. A name alone grants nothing.
                var history=team.Owners.Select(o=>Honors.Find(h=>h.Owner==o)).ToArray();
                string lineage=history[0]?.GuildLineage;
                bool restore=!string.IsNullOrEmpty(lineage)&&history.All(h=>h?.GuildLineage==lineage)&&
                    string.Equals(history[0].Guild,title,StringComparison.OrdinalIgnoreCase);
                var previous=restore?Guilds.Find(g=>g.Lineage==lineage):null;
                if(previous!=null&&(previous.Leader/32!=team.Nation||previous.Members.Count+team.Owners.Count>8))
                    return "기존 길드의 국가와 남은 정원을 확인하세요.";
                if(!ValidName(title)||!restore&&Guilds.Exists(g=>string.Equals(g.Name,title,StringComparison.OrdinalIgnoreCase)))
                    return "다른 길드 이름을 선택하세요.";
                int guild=NextGuild;
                for(int i=0;i<team.Owners.Count;i++)
                {
                    Join(team.Owners[i],team.Nation,team.Names[i],i,true);
                    var p=Profiles[Profiles.Count-1];
                    if(restore)RestoreGuild(p,history[i]);
                    else if(i==0)
                    {
                        GuildOrder(p,new WarCommand{Op="guild",Text=title});
                        guild=Seats[p.Company.Seat].Guild;
                    }
                    else GuildOrder(p,new WarCommand{Op="guildjoin",A=guild});
                }
                Teams.Remove(team);
                return null;
            }
            if(!ValidName(c.Text)||team!=null)return "용병단 이름과 팀 상태를 확인하세요.";
            if(c.Op=="team")
            {
                if(c.A<0||c.A>2||Teams.Count>=96)return "국가와 모집 중인 팀 수를 확인하세요.";
                int code;
                do code=100000+((Guid.NewGuid().GetHashCode()&int.MaxValue)%900000);while(Teams.Exists(t=>t.Code==code));
                team=new WarTeam{Nation=c.A,Code=code,Until=Now+900000};
                Teams.Add(team);
            }
            else if(c.Op=="teamjoin")team=Teams.Find(t=>t.Code==c.B);
            if(team==null||team.Owners.Count>=8)return "동반 참가 번호와 정원을 확인하세요.";
            team.Owners.Add(owner);team.Names.Add(c.Text.Trim());
            return null;
        }

        bool Idle(int seat)=>seat>=0&&seat<Seats.Count&&!Seats[seat].AI&&
            Seats[seat].Defending<0&&Seats[seat].Target<0&&Player(seat)?.FirstRun()==null;

        public string Order(string owner,WarCommand cmd)
        {
            if(string.IsNullOrEmpty(owner)||cmd==null||string.IsNullOrEmpty(cmd.Op)||cmd.Op.Length>32||
               cmd.Text?.Length>128||cmd.Ids?.Length>128||Finished)return "처리할 수 없는 명령입니다.";
            var p=Profiles.Find(x=>x.Owner==owner);
            if(p==null)
            {
                if(Closing)return "시즌 종료 정산 중입니다.";
                if(cmd.Op.StartsWith("team",StringComparison.Ordinal))return TeamOrder(owner,cmd);
                if(Teams.Exists(t=>t.Owners.Contains(owner)))return "동반 참가를 먼저 완료하거나 취소하세요.";
                return cmd.Op=="join"?Join(owner,cmd.A,cmd.Text,cmd.B):"먼저 국가와 계약하세요.";
            }
            int me=p.Company.Seat;
            var s=Seats[me];
            if(cmd.Op.StartsWith("guild",StringComparison.Ordinal))return GuildOrder(p,cmd);
            switch(cmd.Op)
            {
                case "pvp":
                    if(cmd.A!=0&&(Phase<2||p.Company.Level(0)<2||s.Shield>Now))return "2구간, 지휘소 Lv.2, 보호 종료 후 참여할 수 있습니다.";
                    s.Pvp=cmd.A!=0;
                    return null;
                case "invite":
                    if(Closing||!Idle(me)||!Idle(cmd.A)||cmd.A==me||!Seats[cmd.A].Online||s.Partner>=0||Seats[cmd.A].Partner>=0)
                        return "온라인 대기 중인 용병단을 선택하세요.";
                    if(s.Nation!=cmd.A/32&&(Phase<2||Blocked(me,cmd.A)))return "현재 대항전에 참여할 수 없습니다.";
                    if(Seats[cmd.A].Invite>=0&&Seats[cmd.A].Invite!=me)return "이미 초대를 받은 용병단입니다.";
                    Seats[cmd.A].Invite=me;Profile(cmd.A).InviteUntil=Now+90000;
                    return null;
                case "accept":
                    int other=s.Invite;
                    if(!Idle(me)||!Idle(other)||!Seats[other].Online||s.Partner>=0||Seats[other].Partner>=0)return "초대를 다시 요청하세요.";
                    Seats[other].Partner=me;s.Partner=other;
                    foreach(var a in Seats)if(a.Invite==me||a.Invite==other)a.Invite=-1;
                    s.Invite=Seats[other].Invite=-1;
                    return null;
                case "decline":s.Invite=-1;return null;
                case "unpair":
                    if(s.Partner>=0&&(!Idle(s.Partner)||!Idle(me)))return "진행 중인 원정을 먼저 종료하세요.";
                    Unpair(me);return null;
                default:
                    string error=WarRules.Apply(this,p.Company,cmd);
                    s.Mission=p.Company.FirstRun()?.Mission??-1;
                    return error;
            }
        }

        void Unpair(int seat)
        {
            var s=Seats[seat];
            if(s.Partner>=0&&Seats[s.Partner].Partner==seat)Seats[s.Partner].Partner=-1;
            s.Partner=-1;
        }

        public string Reserve(int seat,int site,bool checkOnly=false)
        {
            if(Closing||site<0||site>=Sites.Count||site==21&&Phase<4)return "현재 출발할 수 없는 거점입니다.";
            var spot=Sites[site];
            var s=Seats[seat];
            bool paired=spot.Attacker>=0&&spot.Attacker==s.Partner;
            if(spot.Attacker>=0&&Seats[spot.Attacker].AI&&spot.Nation==s.Nation)
            {
                // A player defending an AI offensive takes over that encounter.
                // The old AI arrival cannot also change ownership.
                var intercepted=Expeditions.Find(e=>e.Seat==spot.Attacker&&e.Site==site);
                if(intercepted?.ContactWith>0||intercepted?.AssistStart>0)return "접근 중인 적 부대가 조우전에 참여하고 있습니다.";
                if(intercepted!=null&&(intercepted.AttackAid!=0||intercepted.DefenseAid!=0||intercepted.CallSeat!=0||intercepted.DefenseSeat!=0))
                    return "지원대가 투입된 전투입니다. 교전을 관전하고 방어를 지원하세요.";
                if(checkOnly)return null;
                spot.Counter=spot.Attacker;
                if(intercepted!=null)
                {
                    RecallNpcAllies(intercepted);
                    intercepted.DefenseCall=false;
                    intercepted.Record=null;
                    intercepted.Battle=null;
                    intercepted.SkippedBattle=default;
                }
                Seats[spot.Attacker].Site=-1;
                spot.Attacker=-1;
            }
            if(spot.Attacker>=0&&!paired)return "다른 부대가 작전 중입니다.";
            if(Phase==1&&spot.Nation>=0&&spot.Nation!=s.Nation)return "국경 분쟁은 2구간부터 열립니다.";
            if(spot.Until>Now&&spot.Nation!=s.Nation)return "점령 보호 중입니다.";
            if(checkOnly)return null;
            if(spot.Attacker<0)spot.Attacker=seat;
            s.Site=site;
            var p=Profile(seat);
            if(p!=null)p.SortieGuild=s.Guild;
            return null;
        }

        public void Release(int seat,WarRun run=null)
        {
            var s=Seats[seat];
            int site=run?.Site??s.Site;
            if(site>=0&&Sites[site].Attacker==seat)
            {
                var spot=Sites[site];
                spot.Attacker=-1;
                if(spot.Counter>=0)
                {
                    ResolveCounter(spot,run??Player(seat)?.ActiveRun);
                }
            }
            if(s.Partner>=0&&s.Partner/32!=s.Nation&&site>=0)
                Block(seat,s.Partner,Now+DayMs);
            if(s.Site==site)s.Site=Sites.FindIndex(x=>x.Attacker==seat);
            Unpair(seat);
        }

        bool Blocked(int id,int target)=>Profile(id)?.Opponents.Exists(x=>x.Seat==target&&x.Until>Now)==true;
        void Block(int id,int target,long until)
        {
            void Add(int a,int b)
            {
                var p=Profile(a);if(p==null)return;
                p.Opponents.RemoveAll(x=>x.Until<=Now||x.Seat==b);
                p.Opponents.Add(new WarPair{Seat=b,Until=until});
            }
            Add(id,target);Add(target,id);
        }

        public string Raid(int seat,int target,bool checkOnly=false)
        {
            if(Closing||Phase<2||target<0||target>=Seats.Count||seat/32==target/32)return "적국 기지를 선택하세요.";
            var a=Seats[seat];var b=Seats[target];
            if(!a.Pvp||!b.Pvp||a.AI||b.AI||a.Shield>Now||b.Shield>Now||a.Level<2||a.Level!=b.Level)return "동일 지휘소 레벨의 기지전 참여자를 선택하세요.";
            if(a.Target>=0||a.Defending>=0||b.Target>=0||b.Defending>=0||Blocked(seat,target))return "다른 습격이나 재대전 제한이 적용 중입니다.";
            if(checkOnly)return null;
            a.Target=target;b.Defending=seat;
            var c=Player(target);
            if(c!=null)c.Log=a.Name+"의 기지 습격이 시작됐습니다.";
            return null;
        }

        internal string RaidNpc(WarCompany c,int target,bool checkOnly=false)
        {
            var a=Seats[c.Seat];var b=Seats[target];
            if(Closing||Phase<2||!b.AI||a.Nation==b.Nation)return "2구간부터 적국 AI 기지를 습격할 수 있습니다.";
            var sight=new WarSight();
            sight.Refresh(this,c,Now);
            if(!sight.Sees(b.X,b.Y))return "아군 시야 안의 적 기지를 선택하세요.";
            if(b.Shield>Now||a.Target>=0||a.Defending>=0||b.Target>=0||b.Defending>=0||Blocked(c.Seat,target))
                return "다른 습격이나 기지 보호, 재대전 제한이 적용 중입니다.";
            if(checkOnly)return null;
            a.Target=target;b.Defending=c.Seat;
            return null;
        }

        public void EndRaid(int seat,bool fought)
        {
            var a=Seats[seat];
            if(a.Target<0)return;
            var b=Seats[a.Target];
            if(fought)b.Shield=Now+8*3600000L;
            Block(seat,a.Target,Now+(fought?DayMs:1800000));
            a.Target=-1;b.Defending=-1;
        }

        void Claim(int seat,WarSite spot)
        {
            var s=Seats[seat];
            if(spot.Nation==s.Nation)return;
            spot.Previous=spot.Nation;
            spot.Garrison=0;
            spot.Nation=s.Nation;
            spot.Taken=Now;
            spot.Until=Now+1800000;
            spot.Version++;
            Announce(s.Name+" · "+spot.Name+" 점령 ("+Nations[s.Nation]+")");
        }
        public void Score(int seat,int site,bool capture,int partner=-1)
        {
            if(site>=0&&site<Sites.Count&&capture)Claim(seat,Sites[site]);
            var p=Profile(seat);if(p==null)return;
            int day=p.Company.ActiveRun?.Day??Day;
            void Award(WarProfile x)
            {
                if(x.Day!=day){x.Day=day;x.Today=x.Bonus=0;}
                var s=Seats[x.Company.Seat];
                if(x.Today<3){x.Today++;s.Points++;}
                if(Phase==4&&site==21&&x.Bonus<3){x.Bonus++;s.Points++;}
            }
            Award(p);
            var q=Profile(partner);
            if(q==null||partner==seat||partner/32!=seat/32)return;
            Award(q);
            int g1=p.SortieGuild;
            if(g1<=0||q.SortieGuild!=g1)return;
            var guild=Guilds.Find(x=>x.Id==g1);
            if(guild==null)return;
            if(guild.Day!=day){guild.Day=day;guild.Today=0;}
            if(guild.Today<3){guild.Today++;guild.Points++;p.GuildCredit=q.GuildCredit=g1;}
        }
    }
}
