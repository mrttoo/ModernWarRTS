using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{
    sealed partial class WarScreen
    {
        int rosterCountry=-1, rankingPage, logPage, memberPage, operationFilter;
        static readonly int[] NationalMissions={-1,0,5,6,7};
        static readonly string[] CountryTags={"연방","제국","공화국"};

        void Social()
        {
            switch(tab)
            {
                case Tab.Guild: GuildPanel();break;
                case Tab.Captains: MemberPanel();break;
                case Tab.Players: PlayersPanel();break;
                case Tab.Scout: ScoutPanel();break;
                case Tab.Board: BoardPanel();break;
                case Tab.Ranks: RankingPanel();break;
                case Tab.Logs: LogsPanel();break;
            }
        }

        void SocialTabs(int index,Action<int> select,string[] names)
        {
            float width=399f/names.Length;
            for(int i=0;i<names.Length;i++)
            {
                int k=i;
                Btn(R(X+9+width*i,128,width-3,54),names[i],()=>{page=0;select(k);},i==index?1:0,20);
            }
        }

        void ShowSeat(int id)
        {
            person=id;
            Change(Tab.Scout);
        }

        void OrderMap(int number,int destination,int opponent=-1)
        {
            Choose(number,destination,opponent);
        }

        void SeatRow(float y,WarSeat s,string badge)
        {
            int id=s.Id;
            var rect=R(X+9,y,396,60);
            Plate(rect,rect.Contains(ui.pointer)?1:0);
            ui.Hit(rect,()=>ShowSeat(id));
            ui.Fill(R(X+16,y+12,4,36),Flag(s.Nation));
            Text(R(X+29,y+3,208,30),WarText.Company(s),21,White,true);
            string status=s.AI?"AI":s.Online?"접속 중":"오프라인";
            Text(R(X+29,y+31,220,24),CountryTags[s.Nation]+"   Lv."+s.Level+"   "+status,16,s.Online?Mint:Steel,true);
            Text(R(X+248,y+5,148,50),badge,18,s.Pvp?Salmon:Amber);
        }

        void GuildPanel()
        {
            var g=Guild;
            if(g==null)
            {
                Head("길드 사령부",Countries[Me.Nation]+"  ·  최대 8명");
                Field(R(X+10,138,394,62),2,guildName);
                Btn(R(X+10,209,394,65),"새 길드 창설",()=>Send("guild",text:guildName),1,24);
                var offered=W.Guilds.Find(a=>a.Id==Me.Offer);
                if(offered!=null)
                {
                    Btn(R(X+10,278,279,48),WarText.User(offered.Name)+" 초대 수락",()=>Send("guildjoin",offered.Id),2,19);
                    Btn(R(X+294,278,110,48),"거절",()=>Send("guilddecline"),0,19);
                }
                else Text(R(X+12,288,391,40),"모집 중인 자국 길드",20,Steel,true);
                var list=W.Guilds.Where(a=>a.Leader/32==Me.Nation&&a.Members.Count<8).ToList();
                Paging(list.Count,5,690);
                if(list.Count==0)Text(R(X+24,350,359,200),game.Offline?
                    "개인 연습 전선입니다.\n온라인 전선에서 다른 플레이어와\n함께 길드 작전을 수행할 수 있습니다.":
                    "모집 중인 길드가 없습니다.\n새 길드를 만들어 동료를 모집하세요.",21,Grey,false,true);
                for(int i=0;i<5&&page*5+i<list.Count;i++)
                {
                    var a=list[page*5+i];
                    bool applied=a.Applicants.Contains(C.Seat);
                    string action=applied?"승인 대기":a.Private?"신청":"가입";
                    Btn(R(X+10,332+i*68,394,60),WarText.User(a.Name)+"   "+a.Members.Count+" / 8   "+action,
                        applied?null:()=>Ask(WarText.User(a.Name)+" 길드에 가입을 신청할까요?",()=>Send("guildjoin",a.Id)));
                }
                Main("작전 게시판",()=>Change(Tab.Board));
                return;
            }
            Head(WarText.User(g.Name),Countries[Me.Nation]+"   ·   "+g.Members.Count+" / 8 명");
            Plate(R(X+10,133,395,148),1);
            Text(R(X+24,144,367,36),"이번 시즌 길드 전과",21,Steel);
            Text(R(X+24,180,367,55),g.Points+" 점",36,Amber);
            Text(R(X+24,235,367,35),"오늘 공동 작전  "+(g.Day==W.Day?g.Today:0)+" / 3",19);
            Text(R(X+18,299,380,38),"공동 목표",20,Grey,true);
            Btn(R(X+10,343,395,67),g.Site<0?"작전 목표 선택":W.Sites[g.Site].Name,()=>Change(Tab.Board),1);
            Btn(R(X+10,426,395,68),"길드원 및 권한"+(g.Applicants.Count>0?"  ·  신청 "+g.Applicants.Count:""),()=>{memberPage=0;Change(Tab.Captains);});
            Btn(R(X+10,505,395,68),"동반 작전 초대",()=>{rosterCountry=Me.Nation;Change(Tab.Players);});
            Btn(R(X+10,584,193,59),g.Private?"승인제":"공개 모집",g.Leader==C.Seat?()=>Send("guildprivate",g.Private?0:1):null,0,20);
            Btn(R(X+212,584,193,59),"길드 탈퇴",()=>Ask("길드를 탈퇴할까요?\n이미 적립한 길드 점수와 국가 계약은 유지됩니다.",()=>Send("guildleave")),3,21);
            Text(R(X+18,658,378,78),"같은 길드원 두 명이 국가 임무에 함께 출진해 성공하면 길드 전과 1점을 얻습니다.",18,Grey,false,true);
            Main("작전 게시판",()=>Change(Tab.Board));
        }

        void MemberPanel()
        {
            var g=Guild;
            if(g==null){GuildPanel();return;}
            Head("길드원 명부",WarText.User(g.Name)+"    "+g.Members.Count+" / 8");
            bool officer=g.Leader==C.Seat||g.Deputy==C.Seat;
            if(officer)SocialTabs(memberPage,i=>memberPage=i,new[]{"길드원","가입 신청  "+g.Applicants.Count});
            if(officer&&memberPage==1)
            {
                Paging(g.Applicants.Count,6,686);
                if(g.Applicants.Count==0)Text(R(X+10,344,395,100),"대기 중인 신청이 없습니다.",21,Grey);
                for(int i=0;i<6&&page*6+i<g.Applicants.Count;i++)
                {
                    int id=g.Applicants[page*6+i];
                    float y=200+i*76;
                    Text(R(X+12,y,192,66),WarText.Company(W.Seats[id]),21,Steel,true);
                    Btn(R(X+209,y,93,63),"승인",()=>Send("guildapprove",id),1,18);
                    Btn(R(X+307,y,98,63),"거절",()=>Send("guilddeny",id),3,18);
                }
                Main("길드 사령부",()=>Change(Tab.Guild));return;
            }
            int row=0;
            foreach(int id in g.Members)
            {
                string role=g.Leader==id?"길드장":g.Deputy==id?"부길드장":"길드원";
                SeatRow((officer?192:132)+row++*63,W.Seats[id],role+(id==C.Seat?" · 나":""));
            }
            Text(R(X+20,700,374,48),"이름을 선택하면 동반 작전이나 직책을 관리합니다.",18,Grey,false,true);
            Main("길드 사령부",()=>Change(Tab.Guild));
        }

        void PairAction(float y)
        {
            if(Me.Invite>=0)
            {
                var from=W.Seats[Me.Invite];
                bool duel=from.Nation!=Me.Nation;
                Text(R(X+12,y-34,398,33),WarText.Company(from)+"   ·   "+(duel?"영토 대항전":"동반 작전")+" 초대",18,duel?Salmon:Mint);
                Btn(R(X+10,y,193,54),"거절",()=>Send("decline"));
                Btn(R(X+212,y,193,54),"수락",()=>Ask(duel?"적국과 영토 대항전을 준비할까요?\n출진한 병력은 전멸하면 사라집니다.":"같은 임무에 각자 최대 4개 유닛을 출진할까요?",()=>Send("accept")),1);
            }
            else if(Me.Partner>=0)
            {
                var partner=W.Seats[Me.Partner];
                bool duel=partner.Nation!=Me.Nation;
                Text(R(X+10,y-34,395,33),WarText.Company(partner)+"  ·  "+(duel?"대항전":"동반 작전"),18,duel?Salmon:Mint);
                Btn(R(X+10,y,127,54),"연결 해제",()=>Send("unpair"),0,18);
                Btn(R(X+145,y,260,54),partner.Mission>=0?"같은 임무 합류":"작전 선택",()=>{
                    if(partner.Mission>=0)OrderMap(partner.Mission,partner.Site);
                    else Change(Tab.Board);
                },1,21);
            }
            else Btn(R(X+10,y,395,54),"작전 게시판",()=>Change(Tab.Board),1);
        }

        void PlayersPanel()
        {
            int n=rosterCountry<0?Me.Nation:rosterCountry;
            Head("전선 용병단","플레이어 "+W.Humans(n)+"   ·   AI "+(32-W.Humans(n))+"   ·   총 32");
            SocialTabs(n,i=>rosterCountry=i,CountryTags);
            var list=W.Seats.Where(s=>s.Nation==n).OrderByDescending(s=>s.Online).ThenBy(s=>s.AI).ThenBy(s=>s.Id).ToList();
            Paging(list.Count,6,592);
            for(int i=0;i<6&&page*6+i<list.Count;i++)
            {
                var s=list[page*6+i];
                bool enemy=s.Nation!=Me.Nation;
                SeatRow(193+i*65,s,s.Id==Me.Id?"내 용병단":enemy&&WarRules.AssaultColumn(C,-1,s.Id)>=0?"합동 출진":
                    enemy&&s.AI&&RaidRequirement(s)==null?"습격 가능":s.Pvp?"기지전 참여":
                    view.Sight.Tracked(s.Id)&&(s.Mission>=0||s.Site>=0)?"원정 중":WarText.User(W.Guild(s.Id)?.Name)??"개인");
            }
            PairAction(689);
            Main(Me.Pvp?"기지전 참여 중":"기지전 켜기",()=>Ask(Me.Pvp?
                "새로운 기지전과 플레이어 조우전을 중지할까요?\n진행 중인 전투는 계속됩니다.":
                "로그아웃 중에도 기지 습격을 받을 수 있습니다.\n이동 중 적국 참여자와 만나면 자동 교전하며\n파괴된 병력은 영구 손실됩니다. 참여할까요?",()=>Send("pvp",Me.Pvp?0:1)),Me.Pvp?3:2);
        }

        void ScoutPanel()
        {
            if(person<0||person>=W.Seats.Count){PlayersPanel();return;}
            var s=W.Seats[person];
            var sortie=s.AI?ActiveForce(s.Id):null;
            var incoming=s.AI&&s.Defending>=0?ActiveForce(s.Defending):null;
            bool ally=Me.Nation==s.Nation, me=s.Id==Me.Id;
            int assault=!ally?WarRules.AssaultColumn(C,-1,s.Id):-1;
            var g=W.Guild(s.Id);
            Head(WarText.Company(s),Countries[s.Nation]+"   ·   Lv."+s.Level+"   ·   "+(s.AI?"AI":s.Online?"접속 중":"오프라인"));
            Plate(R(X+9,135,395,294),4);
            bool seen=view.Sight.Sees(s.X,s.Y);
            if(seen&&s.Layout.Count>0)
            {
                for(int i=0;i<=24;i++)ui.Fill(R(X+53+i*13,150,1,260),Hex(0x1B3960));
                for(int i=0;i<=20;i++)ui.Fill(R(X+53,150+i*13,312,1),Hex(0x1B3960));
                foreach(var b in s.Layout)
                {
                    var rc=R(X+54+b.X*13,151+b.Y*13,Width(b)*13-2,Height(b)*13-2);
                    ui.Fill(rc,b.Kind==0?Amber:b.Kind>=13?Salmon:b.Kind>=11?Grey:b.Kind==9?Mint:Flag(s.Nation));
                    if(b.Kind<11||b.Kind>=13)Text(rc,b.Kind==0?"HQ":b.Level.ToString(),16,Navy);
                }
            }
            else
            {
                ui.Panel(R(X+165,159,87,87),Skin.Shield,Flag(s.Nation));
                Text(R(X+22,256,373,65),WarText.User(g?.Name)??(s.AI?"국가 직속 AI 부대":"독립 용병단"),26,Flag(s.Nation));
                string ai=sortie!=null?TaskName(sortie)+"   ·   "+PhaseName(sortie)+"\n"+ObjectiveName(sortie):
                    incoming!=null?"적 NPC 습격 대응 중\n"+WarText.Company(W.Seats[incoming.Seat]):assault>=0?$"{assault+1}부대 공격 목표":"출진 대기 중";
                Text(R(X+22,322,373,74),!seen&&sortie==null?"아군 시야 밖":s.AI?ai:me?"내 용병단":s.Shield>Now?"기지 보호  "+Clock(s.Shield-Now):"비공개 방어 배치",19,Grey,false,true);
            }
            if(sortie!=null||incoming!=null)
                Btn(R(X+10,497,395,69),sortie!=null?"출진 부대 관전":"기지 방어 관전",()=>Observe(sortie??incoming),1,23);
            Text(R(X+14,437,392,40),seen&&s.Layout.Count>0?"노랑  지휘소     빨강  포대     초록  발전소":"개인 전과   "+s.Points+" 점",19,Steel);
            if(!s.AI&&!me)
            {
                bool officer=Guild!=null&&Guild==g&&g.Leader==C.Seat;
                if(officer)
                {
                    Btn(R(X+10,478,126,57),"부길드장",()=>Send("guilddeputy",s.Id),0,18);
                    Btn(R(X+141,478,131,57),"위임",()=>Ask("길드장 권한을 위임할까요?",()=>Send("guildlead",s.Id)),0,19);
                    Btn(R(X+277,478,128,57),"추방",()=>Ask(WarText.Company(s)+" 님을 길드에서 내보낼까요?",()=>Send("guildkick",s.Id)),3,19);
                }
                else if(ally&&g==null&&Guild!=null&&(Guild.Leader==C.Seat||Guild.Deputy==C.Seat))
                    Btn(R(X+10,478,395,57),"길드로 초대",()=>{if(Send("guildinvite",s.Id))Tell("길드 초대를 보냈습니다.");},0,21);
                else
                    Text(R(X+15,475,386,59),ally?"같은 국가의 용병단과 공동 작전 가능":s.Shield>Now?"보호 종료까지 "+Clock(s.Shield-Now):"양측이 참여한 경우에만 기지 습격 가능",18,Grey);
                if(Me.Partner<0&&Me.Invite<0)
                    Btn(R(X+10,550,395,73),s.Online?(ally?"동반 작전 초대":"영토 대항전 요청"):"접속을 기다리는 중",
                        s.Online?()=>{if(Send("invite",s.Id))Tell("90초 동안 응답을 기다립니다.");}:null,1,23);
            }
            if(!ally&&(s.AI||s.Pvp||assault>=0)&&Me.Partner<0&&Me.Invite<0)
            {
                string block=s.AI&&assault<0?RaidRequirement(s):null;
                Text(R(X+12,602,391,74),block??(assault>=0?$"{assault+1}부대와 같은 기지를 공격합니다.\n후속 부대는 도착하면 자동으로 합류합니다.":
                    s.AI?"AI 기지를 습격해 지휘소를 점령하세요.":""),18,block!=null?Steel:Mint,false,true);
                Btn(R(X+10,689,395,55),assault>=0?"합동 습격 준비":"기지 습격 준비",
                    block==null?()=>OrderMap(13,-1,s.Id):null,block!=null?0:assault>=0?2:3,22);
            }
            if(Me.Invite>=0||Me.Partner>=0)PairAction(689);
            Main("명부로 돌아가기",()=>Change(Tab.Players));
        }

        void BoardPanel()
        {
            var g=Guild;
            bool admin=g!=null&&(g.Leader==C.Seat||g.Deputy==C.Seat);
            Head("국가 작전판",admin?"집결 표시로 길드원에게 목표를 전파합니다.":"거점을 선택해 출진을 준비하세요.");
            SocialTabs(operationFilter,i=>operationFilter=i,new[]{"거점","호위","상륙","공중","차단"});
            int selectedMission=NationalMissions[operationFilter];
            bool Eligible(WarSite spot)
            {
                if(spot.Id==21)return W.Phase==4&&selectedMission<0;
                if(selectedMission<0)return true;
                if(selectedMission==0)return spot.Nation==Me.Nation;
                if(spot.Nation==Me.Nation)return false;
                return selectedMission!=5||spot.Kind==2;
            }
            var sites=W.Sites.Where(Eligible)
                .OrderByDescending(x=>g?.Site==x.Id).ThenByDescending(x=>x.Id==21).ThenBy(x=>x.Id).ToList();
            Paging(sites.Count,5,576);
            if(sites.Count==0)Text(R(X+22,270,365,159),selectedMission==0?"호위할 보급로가 없습니다.\n먼저 중립 거점을 점령하세요.":"지금은 해당 작전 목표가 없습니다.",20,Grey,false,true);
            for(int i=0;i<5&&page*5+i<sites.Count;i++)
            {
                var spot=sites[page*5+i];
                bool mine=spot.Nation==Me.Nation;
                var banner=spot.Nation<0?"중립":CountryTags[spot.Nation];
                int assault=WarRules.AssaultColumn(C,spot.Id,-1);
                string status=assault>=0?"합동 출진":view.Sight.Tracked(spot.Attacker)?(ActiveForce(spot.Attacker)?.Phase==0?"접근 중":"교전"):mine?"방어":spot.Until>Now?"보호":"공격";
                bool mark=g?.Site==spot.Id;
                float y=192+i*76;
                Btn(R(X+9,y,admin?301:397,66),(mark?"◆ ":"")+spot.Name+"   ·   "+banner+"   "+status,()=>{
                    var other=Me.Partner<0?null:W.Seats[Me.Partner];
                    if(other?.Mission>=0){OrderMap(other.Mission,other.Site);return;}
                    OrderMap(selectedMission>=0?selectedMission:mine?3:spot.Id==21?12:spot.Previous==Me.Nation&&C.Level(2)>0?2:1,spot.Id);
                },assault>=0?2:mark?1:0,18,assault>=0?Navy:Flag(spot.Nation));
                if(admin)Btn(R(X+316,y,89,66),"집결",()=>Send("guildmark",spot.Id),mark?2:0,18);
            }
            if(Me.Partner>=0||Me.Invite>=0)PairAction(690);
            else Text(R(X+16,638,386,106),"같은 공격 목표에 최대 3부대를 보낼 수 있습니다.\n선발대가 전투를 시작하면 후속 부대가 합류합니다.",17,Grey,false,true);
            Main("용병단 찾기",()=>Change(Tab.Players));
        }

        void RankingPanel()
        {
            Head("전선 순위","제"+W.Season+"시즌   ·   "+Areas[W.Phase-1]);
            SocialTabs(rankingPage,i=>rankingPage=i,new[]{"국가","길드","개인"});
            if(rankingPage==0)
            {
                int row=0;
                foreach(int n in Enumerable.Range(0,3).OrderByDescending(a=>W.Scores[a]))
                {
                    float y=204+row++*128;
                    int sites=W.Sites.Count(s=>s.Nation==n);
                    int rank=1+W.Scores.Count(v=>v>W.Scores[n]+1e-8);
                    Plate(R(X+9,y,395,119),n==Me.Nation?1:0);
                    Text(R(X+22,y+9,362,37),rank+"위   "+Countries[n],25,Flag(n),true);
                    int rate=sites+(W.Has(n,7)?2:0);
                    Text(R(X+22,y+49,362,31),WarText.Format($"거점 {sites}개    {W.Scores[n]:F2} 점    +{rate} / 시"),19,Steel,true);
                    Bar(X+27,y+91,356,sites/22f,Flag(n));
                }
                Text(R(X+15,594,386,88),SeasonTime()+"\n결전 중 일반 거점은 시간당 1점, 수도는 3점",17,Steel,false,true);
            }
            else if(rankingPage==1)
            {
                var groups=W.Guilds.OrderByDescending(g=>g.Points).ToList();
                Paging(groups.Count,7,681);
                for(int i=0;i<7&&page*7+i<groups.Count;i++)
                {
                    var group=groups[page*7+i];
                    int rank=1+groups.Count(g=>g.Points>group.Points);
                    Btn(R(X+9,202+i*66,396,58),rank+"위   "+WarText.User(group.Name)+"    "+group.Members.Count+"명   "+group.Points+" 점",
                        ()=>ShowSeat(group.Leader),group.Id==Me.Guild?1:0,20,Flag(group.Leader/32));
                }
                if(groups.Count==0)Text(R(X+20,312,372,88),"아직 창설된 길드가 없습니다.",20,Grey);
            }
            else
            {
                var list=W.Seats.Where(s=>!s.AI).OrderByDescending(s=>s.Points).ToList();
                Paging(list.Count,7,681);
                for(int i=0;i<7&&page*7+i<list.Count;i++)
                {
                    var s=list[page*7+i];
                    int rank=1+list.Count(a=>a.Points>s.Points);
                    SeatRow(199+i*66,s,rank+"위   "+s.Points+"점");
                }
            }
            if(W.Honors.Count>0&&rankingPage==0)
            {
                var h=W.Honors[0];
                ui.Panel(R(X+11,694,58,58),h.NationalRank==1?Skin.Medal:Skin.Crest,h.NationalRank==1?Amber:Aqua);
                string title=h.Rank==1?"최고 지휘관":h.Rank>0&&h.Rank<=10?"정예 지휘관":"전선 참전";
                Text(R(X+70,683,330,75),"제"+h.Number+"시즌   "+title+"   "+h.Points+"점\n"+
                    "국가 "+RankText(h.NationalRank)+"   길드 "+RankText(h.GuildRank)+"   개인 "+RankText(h.Rank),17,Amber,false,true);
                string RankText(int rank)=>rank>0?rank+"위":"–";
            }
            Main("국가 작전판",()=>Change(Tab.Board));
        }

        void LogsPanel()
        {
            Head("작전 기록","최근 12건    ·    "+WarText.User(C.Name));
            SocialTabs(logPage,i=>logPage=i,new[]{"용병단 보고","전선 소식"});
            var history=logPage==0?C.History:W.News;
            Paging(history.Count,6,684);
            for(int i=0;i<6&&page*6+i<history.Count;i++)
            {
                float y=198+78*i;
                Plate(R(X+10,y,395,70));
                Text(R(X+24,y+4,366,60),WarText.Report(history[page*6+i]),19,i==0&&page==0?Mint:White,true,true);
            }
            if(history.Count==0)
                Text(R(X+20,322,376,148),"첫 임무를 마치면 이곳에서\n보수와 병력 손실을 확인할 수 있습니다.",20,Grey,false,true);
            WarRecord latest=null;
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var record=C.SortieAt(i);
                if(record?.Start>(latest?.Start??0))latest=record;
            }
            Btn(R(X+10,ui.H-119,194,95),"최근 출전",latest!=null?()=>Watch(latest):null,1);
            Btn(R(X+210,ui.H-119,195,95),"최근 방어",C.Defense?.Start>0?()=>Watch(C.Defense):null,1);
        }
    }
}
