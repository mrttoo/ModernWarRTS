using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{

    sealed partial class WarScreen
    {
        static readonly Skin[] Marks={Skin.Crest,Skin.Shield,Skin.Wings,Skin.Medal,Skin.Aim,Skin.Skull,Skin.Rank,Skin.Advance};
        string SeasonTime()
        {
            if(W.Finished)return "결산 중   ·   다음 시즌까지 "+Clock(W.End+3600000-game.ClockTime);
            if(W.Phase==4)return "수도 결전   ·   시즌 종료까지 "+Clock(W.End-Now);
            return Areas[W.Phase]+"까지 "+Clock(W.Start+W.Duration*WarFront.DayMs*W.Phase/4-Now)+"    ·    종료까지 "+Clock(W.End-Now);
        }
        void Lobby()
        {
            ui.Block();
            float x=(ui.W-1080)*.5f,y=(ui.H-714)*.5f;
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x001232,.32f));
            Plate(R(x,y,1080,714),4);
            ui.Panel(R(x+41,y+32,86,88),Skin.Crest);
            Text(R(x+151,y+23,635,63),game==null?"전쟁 모드":W==null?"전선 연결":"국가 고용 계약",44,White,true);
            Text(R(x+151,y+84,635,35),game==null?"3개 국가    /    96개 용병단    /    시즌제 영토전":
                W==null?"전쟁 서버":(game.Offline?"개인 연습 전선":"공용 전선 "+W.Number)+"   ·   시즌 "+W.Season+"   /   "+W.Day+"일 차   ·   "+Areas[W.Phase-1],22,Aqua,true);
            Btn(R(x+797,y+42,146,59),"가이드",OpenGuide,1,21);
            Btn(R(x+953,y+42,87,59),"‹ 뒤로",Back,0,19);
            if(game==null)
            {
                string[] names={"연습 전선","공용 전선","정식 기간 연습"};
                string[] hints={"14일   ·   속도 조절","온라인   ·   국가와 길드","28일   ·   속도 조절"};
                string[] info={"AI와 함께 첫 기지를 지으세요.\n이 PC에 자동으로 저장됩니다.","같은 서버의 플레이어와\n국경과 수도를 두고 싸웁니다.","더 긴 성장 일정에 맞춰\n육해공 부대를 편성하세요."};
                int[] unit={1,3,5};
                for(int i=0;i<3;i++)
                {
                    int k=i;float xx=x+32+342*i;
                    Plate(R(xx,y+156,331,484),i==0?1:0);
                    ui.Photo(R(xx+48,y+169,235,191),view.Portrait(unit[i]));
                    Text(R(xx+6,y+354,319,50),names[i],31);
                    Text(R(xx+6,y+407,319,35),hints[i],19,Mint);
                    Text(R(xx+14,y+449,303,75),info[i],19,Steel,false,true);
                    Btn(FrontRect(i),i==1?"서버 접속":"시작 / 이어하기",
                        ()=>StartSession(k==1?connect():WarOnline.Local(k==0?14:28)),i==0?2:5,26);
                }
                Text(R(x+25,y+655,1030,37),"전투에서 파괴된 병력은 영구 소실됩니다.   ·   다음 시즌에는 새 기지에서 시작합니다.",19,Steel);
                return;
            }
            if(game.Lost||W==null)
            {
                Text(R(x+100,y+243,880,130),game.Lost?game.Error:"작전 전선에 접속하고 있습니다…",29,White,false,true);
                Btn(R(x+321,y+458,438,88),"전선 선택으로",()=>StartSession(null),2,28);return;
            }
            if(nation<0)
            {
                nation=Math.Max(0,W.Recommend());
                if(W.Honors.Count>0){title=W.Honors[0].Name;emblem=W.Honors[0].Emblem;}
            }
            if(tab==Tab.Team||W.Team!=null)
            {
                var t=W.Team;
                if(t==null)
                {
                    Text(R(x+45,y+170,990,55),Countries[nation]+"   ·   최대 8명 동반 참가",29);
                    Field(R(x+300,y+255,480,64),1,title);
                    Btn(R(x+300,y+331,480,80),"팀 만들기",()=>Send("team",nation,text:title),2,28);
                    Field(R(x+300,y+480,256,70),3,code);
                    Btn(R(x+564,y+480,216,70),"번호로 합류",()=>{if(int.TryParse(code,out int n))Send("teamjoin",b:n,text:title);},5);
                    Btn(R(x+300,y+600,480,68),"혼자 참가",()=>Change(Tab.Home));
                }
                else
                {
                    Text(R(x+64,y+165,950,62),"동반 참가 번호   "+t.Code,34,Amber);
                    Text(R(x+64,y+240,950,72),string.Join("    ·    ",t.Names.Select(WarText.User)),23,White,false,true);
                    if(t.Leader)
                    {
                        Field(R(x+280,y+352,520,68),2,guildName);
                        Btn(R(x+280,y+434,520,84),"길드 창설 및 계약",()=>Send("teamstart",text:guildName),2,29);
                    }
                    else Text(R(x+100,y+364,880,78),"팀장이 국가 계약을 확정할 때까지 기다려 주세요.",24);
                    Btn(R(x+280,y+574,520,67),"동반 신청 취소",()=>{Send("teamleave");Change(Tab.Home);});
                }
                return;
            }
            Text(R(x+32,y+152,233,64),"용병단 이름",23);
            Field(R(x+268,y+152,426,64),1,title);
            Btn(R(x+706,y+152,336,64),"문장   ◀   "+(emblem+1)+"   ▶",()=>emblem=(emblem+1)%8);
            Crest(R(x+721,y+159,50,50),emblem);
            for(int i=0;i<3;i++)
            {
                int k=i;float xx=x+32+342*i;
                int count=W.Humans(i);
                Btn(R(xx,y+247,331,250),"",()=>nation=k,nation==i?1:0);
                ui.Panel(R(xx+119,y+268,94,91),i==0?Skin.Crest:i==1?Skin.Shield:Skin.Wings,Flag(i));
                Text(R(xx+5,y+365,321,55),Countries[i],28,Flag(i));
                Text(R(xx+5,y+425,321,38),"플레이어 "+count+"   /   AI "+(32-count),21);
            }
            Text(R(x+24,y+502,1032,33),SeasonTime(),19,Aqua);
            Text(R(x+24,y+535,1032,35),W.CanJoin(nation)?"시즌 종료까지 국가가 유지됩니다.  길드 없이도 모든 국가 임무에 참여할 수 있습니다.":
                W.Closing?"시즌 결산을 위해 신규 계약을 마감했습니다.":"해당 국가는 정원 또는 인원 차이로 인해 현재 참가할 수 없습니다.",19,Steel);
            if(!game.Offline)Btn(R(x+38,y+584,365,88),"길드 동반 참가",()=>Change(Tab.Team));
            Btn(JoinRect,game.Busy?"계약 중…":"계약하고 기지로",W.CanJoin(nation)?()=>Send("join",nation,emblem,text:title):null,2,34);
        }

        void Top()
        {
            Btn(R(12,12,66,60),"‹",Back,0,36);
            string heading=DefenseEdit?"방어 배치":playback!=null?live?"방어 관전":
                playback==followPlayback?"NPC 실시간 관전":"전투 다시보기":
                current switch{2 or 3=>Run.ContactWith>0?"조우전":Run.Encounter?"매복 돌파":Run.AidStart>0?AidTitle(Run):Operation(Run.Mission,Run.Site),_=>WarText.User(C.Name)};
            Plate(R(83,9,198,67));Crest(R(86,14,54,54),Me.Emblem);
            Text(R(141,9,131,65),heading,24);
            Btn(R(285,12,99,60),"가이드",OpenGuide,1,18);
            if(DefenseEdit)
            {
                Plate(R(392,9,241,67));Icon(Glyph.Energy,R(405,13,50,55));
                Text(R(454,9,166,65),"전력  "+WarRules.Load(C)+" / "+WarRules.Supply(C),25,White);
                Plate(R(641,12,196,60));Text(R(641,12,196,60),C.Gold.ToString("N0")+" G",26,Amber);
                return;
            }
            if(current<=1)
            {
                Plate(R(392,9,212,67));
                ui.Panel(R(404,16,55,52),Skin.Coin);
                Text(R(459,9,132,65),C.Gold.ToString("N0")+" G",28,White);
                Plate(R(613,9,348,67));
                // Keep the map's auto-watch switches clear during the final ten minutes.
                if(current==1&&W.Closing)Text(R(620,14,334,27),SeasonTime(),18,Amber);
                else Text(R(620,14,334,27),"시즌 "+W.Season+"    "+W.Day+" / "+W.Duration+"일   ·   "+Areas[W.Phase-1],18,White);
                Text(R(620,41,334,24),"병력 "+C.Count+" / "+C.Capacity+"    평판 "+C.Rep+"    전력 "+WarRules.Load(C)+" / "+WarRules.Supply(C),16,Mint);
                if(Run==null)ui.Hit(R(613,9,348,67),()=>{rankingPage=0;Change(Tab.Ranks);});
                if(current!=1&&W.Closing){Plate(R(450,81,495,45),4);Text(R(451,81,493,45),SeasonTime(),19,Amber);}
            }
            if(game.Offline&&AnyAid()&&playback==null)
            {
                float x=current==3?ui.W-162:X-154;
                Plate(R(x,12,138,60));
                Text(R(x,12,138,60),"실시간 ×1",20,Mint);
            }
            else if(game.Offline&&current!=4&&playback==null)
            {
                float x=current==3?ui.W-162:X-154;
                Btn(R(x,12,138,60),"연습  ×"+game.Speed,()=>{
                    int[] speeds=current==2||current==3||AnyDeployment()?new[]{1,2,4}:new[]{1,4,15,60,600,3600};
                    game.Speed=speeds[(Array.IndexOf(speeds,game.Speed)+1)%speeds.Length];
                    Tell("연습 전선   ×"+game.Speed+"   ·   전술 배치 시 고속 진행 해제");
                },1,20);
            }
            if(!game.Offline&&game.Busy)
                Text(R(X-167,14,150,52),"응답 대기",18,Amber);
            if(homeRaid!=null)return;
            if(playback==null&&HomeUnderFire&&(Run==null||current==1&&RecalledHome(Run)))
                Btn(R(25,88,365,58),"기지 습격 중   ·   방어 관전",()=>Watch(C.Defense),3);
            else if(playback==null&&Me.Invite>=0&&Run==null)
                Btn(R(25,88,365,58),WarText.Company(W.Seats[Me.Invite])+"   ·   초대 확인",()=>Change(Tab.Board),2);
        }
        void Dock()
        {
            Tab[] tabs={Tab.Home,Tab.Build,Tab.Army,Tab.Map,Tab.Players,Tab.Guild,Tab.Ranks,Tab.Logs};
            string[] names={"기지","건설","병력","작전 지도","용병단","길드","순위","기록"};
            float size=(X-40)/8;
            for(int i=0;i<tabs.Length;i++)
            {
                var next=tabs[i];
                Btn(R(10+i*size,ui.H-70,size-4,62),names[i],()=>{
                    Change(next);
                    if(next==Tab.Map){site=target=-1;mission=Math.Min(2,C.Stage);preview=null;via.Clear();addingStop=false;}
                },tab==next?1:0,22);
            }
            if(Me.Partner>=0)Btn(R(20,ui.H-151,360,52),"동반 작전   /   "+WarText.Company(W.Seats[Me.Partner]),()=>Change(Tab.Board),1,18);
        }
    }
}
