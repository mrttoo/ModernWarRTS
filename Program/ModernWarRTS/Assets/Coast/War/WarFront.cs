using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast
{
    [Serializable] public sealed class WarSeat
    {
        public int Id, Nation, Guild, Level=1, Points;
        public string Name;
        public float X,Y;
        public bool AI=true, Online, Pvp;
        public WarSeat Copy()=>(WarSeat)MemberwiseClone();
        public long Shield;
        public int Target=-1, Site=-1, Partner=-1, Invite=-1;
        public int Orders, Strength, Treasury, Emblem, Mission=-1, Defending=-1, Offer;
        public long Arrival;
        public List<WarBuilding> Layout=new List<WarBuilding>();
    }

    [Serializable] public sealed class WarSite
    {
        internal WarSite Copy()=>(WarSite)MemberwiseClone();
        public int Id, Nation=-1, Kind, Attacker=-1, Previous=-1, Version;
        public int Counter=-1, Garrison;
        public string Name;
        public float X,Y;
        public long Until, Taken;
    }

    [Serializable] public sealed class WarGuild
    {
        public int Id, Leader, Deputy=-1, Site=-1, Points;
        // Id is used by this season's commands. Lineage only joins records
        // across seasons. A display name, guild number or seat can be reused.
        public string Lineage;
        public int Day, Today;
        public bool Private;
        public List<int> Applicants=new List<int>();
        public string Name;
        public List<int> Members=new List<int>();
        public WarGuild View(int seat)
        {
            var copy=(WarGuild)MemberwiseClone();
            copy.Lineage=null;
            if(!Members.Contains(seat))copy.Site=-1;
            if(seat<0||Leader!=seat&&Deputy!=seat)
                copy.Applicants=Applicants.FindAll(id=>id==seat);
            return copy;
        }
    }

    [Serializable] public sealed class WarProfile
    {
        public string Owner;
        public WarCompany Company;
        public long Seen, InviteUntil;
        public int Day, Today, Bonus, Bracket, Threshold;
        public int GuildCredit, SortieGuild;
        public long Revision;
        public bool HasRun, HasBattle;
        public List<WarPair> Opponents=new List<WarPair>();
    }

    [Serializable] public sealed class WarPair { public int Seat; public long Until; }

    [Serializable] public sealed class WarHonor
    {
        public string Owner, Name, Guild;
        public int Number, Points, Rank, GuildRank, NationalRank,Emblem;
        public bool Leader, Deputy, Private;
        public string GuildLineage;
        public List<WarBuilding> Blueprint=new List<WarBuilding>();
        public List<WarUnit> Formation=new List<WarUnit>();
    }

    // Only player commands are accepted over the wire. Profiles (ownership, treasury,
    // formation, timers and inventories) are never included in another player's snapshot.
    [Serializable] public sealed partial class WarFront
    {
        public const long DayMs=86400000L;
        public const int MapScale=10, MapSize=100*MapScale, MapCenter=MapSize/2;
        // A missing field in old saves and server snapshots must deserialize to zero.
        public int MapVersion,MarchVersion;
        const int CurrentMarchVersion=1;
        public static readonly string[] Nations=WarData.Countries;
        public static readonly string[] Kinds={"산업 도시","유전","군항","공군기지","레이더 기지","교량","요새","중앙 수도"};
        public int Season=1, Number=1, Duration=14, Phase=1;
        public long Start, Now, NextOrders, LastScore;
        public long NextEconomy;
        public List<WarExpedition> Expeditions=new List<WarExpedition>();
        // Client-only notices do not participate in scouting, routing or combat.
        public List<WarExpedition> DefenseNotices=new();
        public List<WarFireSignal> FireSignals=new();
        [NonSerialized] internal WarRules.NpcRoads Roads;
        public double[] Scores=new double[3];
        public int[] AiClaims=new int[3];
        public List<WarSeat> Seats=new List<WarSeat>();
        public List<WarSite> Sites=new List<WarSite>();
        public List<WarGuild> Guilds=new List<WarGuild>();
        public List<WarProfile> Profiles=new List<WarProfile>();
        public List<WarHonor> Honors=new List<WarHonor>();
        public List<WarTeam> Teams=new List<WarTeam>();
        public WarTeam Team;
        public List<string> News=new List<string>();
        public int NextGuild=1;
        public long End=>Start+Duration*DayMs;
        public int Day=>Math.Min(Duration,1+(int)((Now-Start)/DayMs));
        public bool Closing=>Now>=End-600000;
        public bool Finished=>Now>=End;

        static readonly string[] Codes={"백호","거북","바다매","북극성","철벽","청파","해오름","번개"};
        static readonly string[] Borders={"안개","황금","푸른"};
        public const int CurrentMapVersion=2;

        // Stable seat IDs follow companies across map upgrades. Each country
        // has two frontier roads (+8, +23), a port (+1) and an inland exit (+6).
        static readonly (int X,int Y)[] Homes={
            (601,776),(573,721),(664,751),(719,779),(750,848),(692,879),(406,739),(650,825),
            (799,742),(809,820),(839,879),(746,935),(627,904),(562,861),(516,799),(455,824),
            (384,810),(306,832),(249,788),(174,837),(239,864),(176,916),(302,751),(212,733),
            (83,870),(306,925),(372,876),(451,911),(409,962),(503,947),(578,956),(677,955),
            (274,386),(320,345),(250,312),(183,347),(194,410),(124,392),(395,287),(292,211),
            (204,561),(79,531),(70,455),(227,497),(86,304),(155,268),(225,236),(64,217),
            (128,190),(182,148),(251,164),(317,122),(366,169),(349,247),(355,60),(399,107),
            (303,49),(230,89),(166,75),(79,133),(138,597),(142,493),(67,599),(101,665),
            (745,320),(708,372),(788,391),(807,308),(877,329),(939,288),(685,263),(768,233),
            (623,159),(641,82),(710,129),(763,62),(791,155),(846,91),(913,136),(861,212),
            (942,211),(851,401),(906,441),(956,388),(946,511),(888,555),(803,501),(827,577),
            (782,448),(742,524),(672,489),(934,618),(889,669),(944,718),(866,477),(706,198),
        };
        // West channel, northern divide, eastern reaches. Site 21 is the capital.
        static readonly (int X,int Y)[] BorderPosts={
            (179,665),(237,610),(277,688),(311,556),(352,638),(411,570),(425,654),
            (453,123),(569,96),(421,209),(529,177),(504,271),(547,329),(493,384),
            (796,634),(733,683),(723,593),(648,643),(644,537),(586,569),(613,462),
        };
        static readonly (int X,int Y)[] Destinations={
            (375,686),(490,607),(602,676),(539,605),(521,680),(461,701),(515,554),
            (387,349),(392,456),(334,424),(355,505),(281,482),(448,362),(450,418),
            (612,213),(579,398),(648,320),(657,442),(640,390),(607,283),(558,444),
        };
        public static (float X,float Y) ContractPoint(int nation,int mission)
            =>Destinations[nation*7+mission-2];

        static WarPoint Polar(double degrees,double radius)
        {
            double angle=degrees*Math.PI/180;
            return new WarPoint(MapCenter+(float)(Math.Cos(angle)*radius),MapCenter+(float)(Math.Sin(angle)*radius));
        }

        // Old polar layout is only used when identifying saved waypoints.
        static readonly (int Angle,int Radius)[] ContractLayout=
            {(31,201),(1,105),(-12,151),(-31,106),(-31,200),(14,164),(30,88)};
        static readonly WarPoint[] Contracts=MakeContracts();
        static WarPoint[] MakeContracts()
        {
            var result=new WarPoint[3*ContractLayout.Length];
            for(int n=0;n<3;n++)
            for(int i=0;i<ContractLayout.Length;i++)
            {
                var point=ContractLayout[i];
                result[n*ContractLayout.Length+i]=Polar(n*120+90+point.Angle,point.Radius);
            }
            return result;
        }
        internal static (float X,float Y) LegacyContractPoint(int nation,int mission)
        {
            var p=Contracts[nation*ContractLayout.Length+mission-2];
            return (p.X,p.Y);
        }

        public static WarFront Create(long now,int days=14,int number=1,int season=1)
        {
            var w=new WarFront{MapVersion=CurrentMapVersion,MarchVersion=CurrentMarchVersion,
                Start=now,Now=now,LastScore=now,Duration=days==28?28:14,Number=number,Season=season,NextOrders=now+4000,NextEconomy=now+4000};
            for(int i=0;i<96;i++)
            {
                int country=i/32;
                var p=Homes[i];
                w.Seats.Add(new WarSeat{Id=i,Nation=country,X=p.X,Y=p.Y,
                    Name=Codes[(i*5)%8]+" "+(100+i),Treasury=1200,Emblem=i%8});
            }
            for(int f=0;f<3;f++)
            for(int k=0;k<7;k++)
            {
                var p=BorderPosts[f*7+k];
                w.Sites.Add(new WarSite{Id=w.Sites.Count,Kind=k,X=p.X,Y=p.Y,Name=Borders[f]+" "+Kinds[k]});
            }
            w.Sites.Add(new WarSite{Id=21,Kind=7,X=MapCenter,Y=MapCenter,Name=Kinds[7]});
            w.News.Add("제"+season+"시즌 개전 · 세 국가의 본토가 열렸습니다.");
            return w;
        }

        public bool TryUpgradeMap(bool restoreBattles=true)
        {
            Expeditions??=new List<WarExpedition>();
            if(MapVersion>=CurrentMapVersion)return restoreBattles&&UpgradeExpeditions();
            // Only borrow coordinates. Owners, captures, upgrades, orders and clocks
            // belong to the existing season, even when a convoy is already underway.
            var layout=Create(Start,Duration,Number,Season);
            WarRules.RemapRoutes(this,layout);
            foreach(var s in Seats){var next=layout.Seats[s.Id];s.X=next.X;s.Y=next.Y;}
            foreach(var s in Sites){var next=layout.Sites[s.Id];s.X=next.X;s.Y=next.Y;}
            MapVersion=layout.MapVersion;
            Roads=layout.Roads;
            if(restoreBattles)UpgradeExpeditions();
            return true;
        }

        public WarCompany Player(int seat)=>Profile(seat)?.Company;
        public WarProfile Profile(int seat)=>Profiles.Find(p=>p.Company.Seat==seat);
        public WarGuild Guild(int seat)=>seat>=0&&seat<Seats.Count?Guilds.Find(g=>g.Id==Seats[seat].Guild):null;
        public bool Has(int nation,int kind)=>nation>=0&&Sites.Exists(s=>s.Nation==nation&&s.Kind==kind);
        public int Humans(int nation)=>Seats.Count(s=>!s.AI&&s.Nation==nation);
        static readonly float[] Catchup={1f,1f,1.5f,2f,3f};
        static readonly float[] Extra={1f,1f,1.5f,2f,2.5f};
        public float Speed(int seat)=>Catchup[Bracket(seat)];
        public float Reward(int seat)=>Extra[Bracket(seat)];
        static int Investment(WarCompany c)=>c.Built;
        int Bracket(int seat)
        {
            var p=Profile(seat);
            if(p==null||p.Bracket==0)return 0;
            if(Investment(p.Company)>=p.Threshold)p.Bracket=0;
            return p.Bracket;
        }

        WarFront PublicView(string owner)
        {
            var view=(WarFront)MemberwiseClone();
            var company=Profiles.Find(p=>p.Owner==owner)?.Company;
            int viewer=company?.Seat??-1;
            var sight=new WarSight();
            sight.Refresh(this,company,Now);
            view.Expeditions=sight.Forces;
            for(int i=0;i<view.Expeditions.Count;i++)
                view.Expeditions[i]=view.Expeditions[i].VisibleColumn(this,viewer);
            view.DefenseNotices=new();
            if(company!=null)
            foreach(var e in Expeditions)
            {
                // Defenders know the threatened objective and ETA, not the
                // march, composition or contact history of an unspotted enemy.
                if(sight.Tracked(e.Seat))continue;
                if(e.HomeRaid&&e.Target==viewer&&e.Phase<2)
                {
                    view.DefenseNotices.Add(new WarExpedition{Seat=e.Seat,CallId=e.CallId,Mission=13,
                        HomeRaid=true,HomeSupport=e.HomeSupport,Target=viewer,
                        End=e.ContactWith!=0?e.End+e.MarchEnd-e.Start:e.End});
                    continue;
                }
                if(e.Phase!=0||e.ContactWith!=0||!WarRules.DefendingCall(this,company,e))continue;
                view.DefenseNotices.Add(new WarExpedition{Seat=e.Seat,CallId=e.CallId,Mission=e.Mission,
                    Site=e.Site,Target=e.Target,End=e.End,DefenseCall=true,DefenseSeat=e.DefenseSeat});
            }
            view.FireSignals=sight.Signals;
            view.Sites=new List<WarSite>(Sites.Count);
            foreach(var site in Sites)
            {
                var spot=site.Copy();
                if(!sight.Tracked(spot.Attacker))spot.Attacker=-1;
                if(!sight.Tracked(spot.Counter))spot.Counter=-1;
                if(!sight.Sees(spot.X,spot.Y))spot.Garrison=0;
                view.Sites.Add(spot);
            }
            view.Guilds=new List<WarGuild>();
            foreach(var guild in Guilds)view.Guilds.Add(guild.View(viewer));
            view.Seats=new List<WarSeat>(Seats.Count);
            foreach(var s in Seats)
            {
                var summary=s.Copy();
                if(!sight.Tracked(s.Id))
                {
                    summary.Mission=summary.Site=summary.Target=-1;
                    summary.Arrival=0;
                }
                if(!sight.Tracked(s.Defending)&&(s.Id!=viewer||!view.DefenseNotices.Exists(e=>e.HomeRaid)))summary.Defending=-1;
                bool seen=sight.Sees(s.X,s.Y);
                if(!seen)
                {
                    summary.Strength=summary.Orders=summary.Treasury=0;
                    summary.Layout=new List<WarBuilding>();
                }
                if(s.AI){view.Seats.Add(summary);continue;}
                if(viewer!=s.Id)
                {
                    summary.Invite=-1;summary.Offer=0;
                    if(summary.Partner!=viewer)
                    {
                        summary.Partner=-1;
                        summary.Mission=-1;
                    }
                }
                if(s.Pvp&&seen)summary.Layout=Player(s.Id).Buildings.Where(b=>b.Level>0).Select(b=>b.Copy()).ToList();
                view.Seats.Add(summary);
            }
            view.Profiles=new List<WarProfile>();
            view.Teams=new List<WarTeam>();
            var team=Teams.Find(t=>t.Owners.Contains(owner));
            view.Team=team==null?null:team.View(owner);
            view.Honors=new List<WarHonor>();
            foreach(var h in Honors)if(h.Owner==owner)
            {
                view.Honors.Add(new WarHonor{Name=h.Name,Emblem=h.Emblem,Guild=h.Guild,Points=h.Points,Rank=h.Rank,GuildRank=h.GuildRank,
                    NationalRank=h.NationalRank,Number=h.Number,Leader=h.Leader});
            }
            return view;
        }

        public WarReply View(string owner,string error=null)
        {
            var p=Profiles.Find(x=>x.Owner==owner);
            p?.Company.PrepareColumns();
            return new WarReply{Front=PublicView(owner),Company=p?.Company,Error=error??"",Joined=p!=null,
                ColumnCount=WarCompany.ColumnCount,
                Revision=p?.Revision??0,HasRun=p?.Company.Run!=null,HasBattle=p?.Company.Run?.Battle!=null,
                Bracket=p?.Bracket??0,Threshold=p?.Threshold??0};
        }
        public void Announce(string message)
        {
            News.Insert(0,Day+"일 · "+message);
            if(News.Count>12)News.RemoveAt(12);
        }

        public bool CanJoin(int nation,int size=1)
        {
            if(Closing||nation<0||nation>2||size<1||size>8)return false;
            int count=Humans(nation)+size;
            return count<=32&&count<=Math.Min(Humans((nation+1)%3),Humans((nation+2)%3))+Math.Max(4,size);
        }
        public int Recommend()
        {
            return Enumerable.Range(0,3).Where(n=>CanJoin(n)).OrderBy(n=>Humans(n))
                .ThenBy(n=>Profiles.Where(p=>p.Company.Seat/32==n).Sum(p=>Investment(p.Company))).DefaultIfEmpty(-1).First();
        }
        static bool ValidName(string s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=16&&!s.Any(c=>char.IsControl(c)||char.IsSurrogate(c)||c=='<'||c=='>');

        string Join(string owner,int nation,string name,int emblem,bool team=false)
        {
            if(!ValidName(name))return "용병단 이름을 1~16자로 입력하세요.";
            if(Profiles.Exists(p=>p.Owner==owner))return "이미 이 전선에 참여했습니다.";
            if(!team&&!CanJoin(nation))return "국가 인원 차이가 큽니다. 추천 국가를 선택하세요.";
            var seat=Seats.Find(x=>x.Nation==nation&&AvailableAi(x));
            if(seat==null)return "AI 부대가 귀환 중입니다. 잠시 후 다시 신청하세요.";
            var paid=Profiles.Where(p=>p.Company.LastContract>0&&Now-p.Company.LastContract<=2*DayMs)
                .Select(p=>Investment(p.Company)).OrderBy(v=>v).ToArray();
            seat.AI=false;seat.Name=name.Trim();seat.Level=1;seat.Emblem=Math.Max(0,Math.Min(7,emblem));
            seat.Shield=Now+(Duration==14?36:72)*3600000L;
            seat.Strength=seat.Orders=seat.Treasury=0;
            seat.Mission=-1;
            int median=paid.Length==0?0:(paid[(paid.Length-1)/2]+paid[paid.Length/2])/2;
            var profile=new WarProfile{Owner=owner,Seen=Now,Bracket=Phase,Threshold=median};
            profile.Company=WarRules.Create(this,seat.Id,seat.Name);
            Profiles.Add(profile);
            var previous=Honors.Find(h=>h.Owner==owner);
            if(previous!=null)
            {
                profile.Company.Blueprint=previous.Blueprint;
                profile.Company.Formation=previous.Formation;
                if(!team)RestoreGuild(profile,previous);
            }
            Announce(seat.Name+" · "+Nations[nation]+" 계약");
            return null;
        }

        void RestoreGuild(WarProfile player,WarHonor honor)
        {
            // Legacy name-only records are never proof of membership.
            if(string.IsNullOrEmpty(honor.GuildLineage)||!ValidName(honor.Guild))return;
            int id=player.Company.Seat;
            var g=Guilds.Find(x=>x.Lineage==honor.GuildLineage);
            if(g==null)
            {
                string title=honor.Guild;
                for(int i=2;Guilds.Exists(x=>string.Equals(x.Name,title,StringComparison.OrdinalIgnoreCase));i++)
                {
                    string suffix=" · "+i;
                    title=honor.Guild.Substring(0,Math.Min(16-suffix.Length,honor.Guild.Length))+suffix;
                }
                g=new WarGuild{Id=NextGuild++,Lineage=honor.GuildLineage,Name=title,Leader=id,Private=honor.Private};
                Guilds.Add(g);
            }
            if(g.Leader/32!=id/32||g.Members.Count>=8)return;
            g.Members.Add(id);
            Seats[id].Guild=g.Id;
            // The first returning member acts as leader until the previous
            // leader returns. A deputy may have been that interim leader.
            if(honor.Leader)
            {
                var interim=Profile(g.Leader);
                if(g.Deputy<0&&g.Leader!=id&&interim!=null&&Honors.Exists(h=>h.Owner==interim.Owner&&
                    h.GuildLineage==g.Lineage&&h.Deputy))g.Deputy=g.Leader;
                g.Leader=id;
            }
            if(honor.Deputy&&g.Leader!=id)g.Deputy=id;
        }

        string GuildOrder(WarProfile p,WarCommand cmd)
        {
            int id=p.Company.Seat;
            var seat=Seats[id];
            var g=Guild(id);
            switch(cmd.Op)
            {
                case "guild":
                    if(g!=null)return "이미 길드에 소속되어 있습니다.";
                    if(!ValidName(cmd.Text))return "길드 이름은 1~16자로 입력하세요.";
                    if(Guilds.Exists(a=>string.Equals(a.Name,cmd.Text.Trim(),StringComparison.OrdinalIgnoreCase)))return "이미 사용 중인 이름입니다.";
                    g=new WarGuild{Leader=id,Name=cmd.Text.Trim(),Id=NextGuild++,Lineage=Guid.NewGuid().ToString("N")};
                    Guilds.Add(g);
                    goto add;
                case "guildjoin":
                    if(g!=null)return "먼저 현재 길드를 탈퇴하세요.";
                    g=Guilds.Find(a=>a.Id==cmd.A);
                    if(g==null||g.Leader/32!=seat.Nation)return "같은 국가 길드만 가입할 수 있습니다.";
                    if(g.Members.Count>=8)return "길드 정원이 가득 찼습니다.";
                    if(g.Private&&seat.Offer!=g.Id)
                    {
                        if(g.Applicants.Contains(id))return "가입 승인 대기 중입니다.";
                        g.Applicants.Add(id);
                        return null;
                    }
                    add:
                    foreach(var candidate in Guilds)candidate.Applicants.Remove(id);
                    seat.Offer=0;
                    g.Members.Add(id);seat.Guild=g.Id;
                    Announce(seat.Name+" · "+g.Name+" 합류");
                    return null;
                case "guildprivate":
                    if(g==null||g.Leader!=id)return "길드장만 가입 방식을 변경할 수 있습니다.";
                    g.Private=cmd.A==1;return null;
                case "guildinvite":case "guildapprove":case "guilddeny":
                    if(g==null||g.Leader!=id&&g.Deputy!=id)return "모집 권한을 확인하세요.";
                    if(cmd.A<0||cmd.A>=Seats.Count||cmd.A/32!=seat.Nation||Seats[cmd.A].AI||Seats[cmd.A].Guild!=0)
                        return "같은 국가의 개인 용병단만 모집할 수 있습니다.";
                    if(cmd.Op=="guilddeny"){g.Applicants.Remove(cmd.A);return null;}
                    if(g.Members.Count>=8)return "길드 정원이 가득 찼습니다.";
                    if(cmd.Op=="guildapprove"&&!g.Applicants.Contains(cmd.A))return "가입 신청을 확인하세요.";
                    Seats[cmd.A].Offer=g.Id;
                    return cmd.Op=="guildinvite"?null:GuildOrder(Profile(cmd.A),new WarCommand{Op="guildjoin",A=g.Id});
                case "guilddecline":seat.Offer=0;return null;
                case "guildmark":
                    if(g==null||g.Leader!=id&&g.Deputy!=id)return "길드장이나 부길드장만 작전을 등록할 수 있습니다.";
                    if(cmd.A<0||cmd.A>=Sites.Count||cmd.A==21&&Phase<4)return "열린 작전 목표를 선택하세요.";
                    g.Site=cmd.A;
                    return null;
                case "guildlead": case "guilddeputy":
                    if(g==null||g.Leader!=id||!g.Members.Contains(cmd.A)||cmd.A==id)return "위임할 길드원을 선택하세요.";
                    if(cmd.Op=="guildlead"){g.Leader=cmd.A;if(g.Deputy==cmd.A)g.Deputy=-1;}
                    else g.Deputy=cmd.A;
                    return null;
                case "guildleave":case "guildkick":
                    int remove=cmd.Op=="guildleave"?id:cmd.A;
                    if(g==null||remove!=id&&g.Leader!=id||!g.Members.Contains(remove))return "길드원을 확인하세요.";
                    if(remove==g.Leader&&g.Members.Count>1)return "길드장을 위임한 후 탈퇴하세요.";
                    Seats[remove].Guild=0;g.Members.Remove(remove);
                    if(g.Deputy==remove)g.Deputy=-1;
                    if(g.Members.Count==0)
                    {
                        Guilds.Remove(g);
                        foreach(var invited in Seats)if(invited.Offer==g.Id)invited.Offer=0;
                    }
                    return null;
            }
            return "지원하지 않는 길드 명령입니다.";
        }
    }
}
