using System;
using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    sealed partial class WarScreen
    {
        WarExpedition homeRaid;
        bool homeRaidOpen;
        bool HomeAlert=>homeRaid!=null||Me.Invite>=0||C.Defense is {Start:>0,Ticks:0};
        bool HomeUnderFire=>C?.Defense is {Start:>0,Ticks:0} defense&&
            (homeRaid==null||homeRaid is {Phase:1,ContactWith:0}&&defense.Start==homeRaid.Start);
        bool WatchingHome=>playback!=null&&HomeUnderFire&&recording?.Start==C.Defense.Start&&recording.Defender;

        // Use the destination and ETA only. A notice received before the
        // hostile column is visible has no route, formation or battle.
        void SyncHomeRaid()
        {
            var currentRaid=C==null||game.Lost?null:WarRules.HomeRaid(W,C);
            if(homeRaidOpen&&homeRaid!=null&&(currentRaid==null||currentRaid.CallId!=homeRaid.CallId||currentRaid.Seat!=homeRaid.Seat))
            {
                homeRaidOpen=false;
                if(C!=null)Tell(WarText.Report(C.Log)??"기지 방어가 종료되었습니다.");
            }
            homeRaid=currentRaid;
        }

        bool RecalledHome(WarRun r)=>r!=null&&r.HomeCallId>0&&
            (homeRaid!=null?WarRules.HomeOrder(r,homeRaid):HomeUnderFire&&r.HomeCallId==C.Defense.Start);
        string HomeTiming()=>HomeUnderFire?"방어전 진행 중":homeRaid.ContactWith>0?"적 행군 중단":
            "적 도착  "+Clock(homeRaid.End-game.ExpeditionTime);

        void ViewHomeDefense()
        {
            if(!HomeUnderFire)return;
            homeRaidOpen=false;
            if(WatchingHome)return;
            if(npcBattle!=null)LeaveNpcBattle(false);
            StopObserving(false);
            Watch(C.Defense);
        }

        void AutoSupportSwitch(Rect box,string caption=null)
        {
            bool enabled=C.AutoHomeSupport;
            Btn(box,"",game.Busy?null:()=>Send("homeAuto",0,enabled?0:1),enabled?1:0);
            float left=box.x+16;
            if(caption!=null)
            {
                Text(R(left,box.y,box.width-175,box.height),caption,20,White,true);
                left=box.xMax-148;
            }
            float y=box.center.y;
            ui.Fill(R(left,y-10,50,20),enabled?Mint:Steel);
            ui.Fill(R(left+(enabled?25:3),y-7,22,14),Deep);
            Text(R(left+53,box.y,76,box.height),enabled?"켜짐":"꺼짐",21,enabled?Mint:Steel);
        }

        int AutoRecallCount()
        {
            int count=0;
            for(int i=0;i<Slots;i++)if(C.AutoRecall(i))count++;
            return count;
        }

        void ColumnRecallSwitch(Rect box,int slot,bool marching=false)
        {
            bool enabled=C.AutoRecall(slot);
            Btn(box,"",game.Busy?null:()=>Send("homeAutoColumn",enabled?0:1,source:slot),enabled?1:0);
            float x=box.x+15,y=box.center.y;
            ui.Fill(R(x,y-10,46,20),enabled?Mint:Steel);
            ui.Fill(R(x+(enabled?23:3),y-7,20,14),Deep);
            string mode=enabled?"자동 복귀":"임무 유지";
            Text(R(x+49,box.y,box.width-72,box.height),marching?"피습 시   "+mode:mode,19,enabled?Mint:Amber);
        }

        void ChooseRefill(int slot,bool train)
        {
            var r=C.RunAt(slot);
            int batch=r?.WaitingRefill==true?r.RefillJobIds[0]:0;
            void ApplyMode()=>Send("homeRefillColumn",train?1:0,text:"refill:"+batch,source:slot);
            if(!train&&batch!=0)
                Ask($"{slot+1}부대를 즉시 출진으로 바꿀까요?\n미완료 보충 생산을 취소하고 비용을 돌려줍니다.\n확보한 병력으로 임무를 재개하며,\n출진 조건이 부족하면 기지에 남습니다.",ApplyMode);
            else ApplyMode();
        }

        void RefillSwitch(Rect box,int slot,bool showHeading=false)
        {
            bool train=C.AutoRefill(slot);
            Btn(box,"",game.Busy?null:()=>ChooseRefill(slot,!train),train?1:0);
            if(showHeading)
            {
                Text(R(box.x,box.y+3,box.width,23),"방어 후 재출진",16,Steel);
                box.yMin+=18;
            }
            Text(box,train?"생산 후 출진   ›":"즉시 출진   ›",19,train?Mint:Amber);
        }

        void HomeAutoColumn(float x,float y,int slot)
        {
            var r=C.RunAt(slot);
            bool enabled=C.AutoRecall(slot);
            bool train=C.AutoRefill(slot);
            Plate(R(x,y,960,76));
            ui.Fill(R(x+15,y+14,5,48),WarView.ColumnTint(slot));
            Text(R(x+31,y,84,76),$"{slot+1}부대",23,White,true);
            Text(R(x+115,y+5,188,33),ColumnState(r)+(r!=null&&r.Phase!=4?"  ·  "+r.Squad.Count+"기":""),19,White,true);
            string mission=r==null||r.Phase==4?"다음 출진부터 적용":r.AidStart>0?AidTitle(r):Operation(r.Mission,r.Site);
            Text(R(x+115,y+38,188,31),mission,17,Steel,true);
            Btn(R(x+308,y+10,134,56),"자동 복귀",game.Busy||enabled?null:()=>Send("homeAutoColumn",1,source:slot),
                enabled?1:0,20,enabled?Mint:Steel);
            Btn(R(x+448,y+10,134,56),"임무 유지",game.Busy||!enabled?null:()=>Send("homeAutoColumn",0,source:slot),
                enabled?0:1,20,enabled?Steel:Amber);
            ui.Fill(R(x+598,y+15,2,46),Steel);
            Btn(R(x+616,y+10,162,56),"생산 후 출진",game.Busy||train?null:()=>ChooseRefill(slot,true),
                train?1:0,20,train?Mint:Steel);
            Btn(R(x+784,y+10,162,56),"즉시 출진",game.Busy||!train?null:()=>ChooseRefill(slot,false),
                train?0:1,20,train?Steel:Amber);
        }

        void HomeAutoPanel()
        {
            float x=ui.W/2-500,y=ui.H/2-336;
            Plate(R(x,y,1000,672),4);
            Icon(Glyph.Fort,R(x+20,y+12,70,66));
            Text(R(x+103,y+8,550,68),"기지 자동 방어",32,White,true);
            Btn(R(x+870,y+18,102,50),"닫기",()=>homeRaidOpen=false,0,20);
            Plate(R(x+20,y+78,960,86));
            Icon(Glyph.Eagle,R(x+38,y+87,68,68));
            Text(R(x+121,y+82,620,40),"NPC 방어 지원 자동 요청",24,Mint,true);
            Text(R(x+121,y+121,620,34),"가까운 자국 용병단 최대 두 곳에 지원을 요청합니다.",18,Steel,true);
            AutoSupportSwitch(R(x+783,y+90,180,62));
            Text(R(x+37,y+167,540,54),$"출진 부대 자동 복귀    {AutoRecallCount()} / {Slots}",23,White,true);
            Btn(R(x+704,y+171,132,46),"전체 켜기",game.Busy?null:()=>Send("homeAuto",1,1),0,19);
            Btn(R(x+842,y+171,132,46),"전체 끄기",game.Busy?null:()=>Send("homeAuto",1,0),0,19);
            Text(R(x+52,y+220,260,38),"부대 · 임무",18,Steel,true);
            Text(R(x+328,y+220,274,38),"피습 시 행동",18,Steel);
            Text(R(x+636,y+220,330,38),"방어 후 재출진 방식",18,Steel);
            for(int i=0;i<Slots;i++)HomeAutoColumn(x+20,y+260+82*i,i);
            Text(R(x+28,y+505,944,39),"자동 복귀한 부대는 기지에서 같은 병종의 예비 병력을 먼저 보충합니다.",19,White);
            Text(R(x+28,y+544,944,36),"생산 후 출진   ·   부족한 병력을 일반 비용으로 생산한 뒤 출발합니다.",18,Mint);
            Text(R(x+28,y+580,944,36),"즉시 출진   ·   생산 예약 없이 확보한 병력으로 바로 출발합니다.",18,Amber);
            Text(R(x+28,y+619,944,36),HomeUnderFire?"지금 변경하면 이번 방어전에 적용됩니다. 이미 내린 복귀 명령은 유지됩니다.":
                "임무 유지 부대는 기존 작전을 계속합니다. 부대별 설정은 다음 출진에도 유지됩니다.",17,Steel);
        }

        void HomeRaidOverlay()
        {
            if(callsOpen||aidOpen||ownSource>=0||confirm!=null||trackingRelief>=0)return;
            if(!homeRaidOpen)
            {
                if(homeRaid==null)
                {
                    if(WatchingHome)Btn(R(16,81,220,43),"자동 방어 설정",()=>homeRaidOpen=true,1,19);
                    return;
                }
                bool compact=current==3;
                float left=current==2?220:current==4?443:16;
                float top=compact?81:current==2&&Run.Joint&&!Run.Encounter?142:88;
                float height=compact?43:58;
                Btn(R(left,top,365,height),"",()=>homeRaidOpen=true,3);
                Icon(Glyph.Fort,R(left+10,top+3,height-6,height-6));
                Text(R(left+height+4,top,350-height,height),"내 기지 방어   ·   "+HomeTiming()+"   ›",20,White);
                return;
            }
            ui.Block();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x031128,.68f));
            if(homeRaid==null){HomeAutoPanel();return;}
            float x=ui.W/2-480,y=ui.H/2-300;
            Plate(R(x,y,960,682),4);
            Icon(Glyph.Fort,R(x+20,y+10,70,66));
            Text(R(x+101,y+8,325,68),"내 기지 합동 습격",32,White,true);
            Plate(R(x+605,y+16,242,50),3);
            Text(R(x+607,y+16,238,50),HomeTiming(),22,White);
            Btn(R(x+862,y+16,78,50),"닫기",()=>homeRaidOpen=false,0,18);

            int seat=homeRaid.Seat;
            string order=homeRaid.CallId.ToString();
            int total=WarRules.NpcDefenseAllies(W,homeRaid);
            Plate(R(x+18,y+84,924,130),0);
            Text(R(x+41,y+91,454,42),"자국 NPC 지원군"+(total>0?"   ·   "+total+"개 용병단":""),23,Mint,true);
            string error=WarRules.HomeSupportError(W,C);
            if(homeRaid.HomeSupport)
            {
                int row=0;
                foreach(var ally in W.Expeditions)
                {
                    if(!ally.ReliefDefender||!WarRules.NpcAllyOf(ally,homeRaid))continue;
                    string state=ally.Phase==0?"도착까지 "+Clock(ally.End-game.ExpeditionTime):
                        ally.AssaultWaiting?"방어선 대기":"교전 중";
                    Text(R(x+43,y+131+row++*34,456,34),WarText.Company(W.Seats[ally.Seat])+"   ·   "+ally.Count+"기   ·   "+state,18,White,true);
                }
                if(row==0)Text(R(x+43,y+132,454,64),"방어 지원 요청을 전달했습니다.",18,Steel,true);
            }
            else
            {
                bool pending=C.AutoHomeSupport&&(!HomeUnderFire||homeRaid.End-Now>4000);
                string info=pending?"출동할 수 있는 지원군을 기다리고 있습니다.\n자국 용병단이 귀환하면 다시 요청합니다.":
                    error??"가까운 자국 용병단 최대 두 곳이 출진합니다.\n도착한 지원군은 기지에서 함께 싸웁니다.";
                Text(R(x+43,y+131,460,68),info,18,pending?Amber:error==null?Steel:Salmon,true,true);
            }
            bool ready=!homeRaid.HomeSupport&&error==null&&!game.Busy;
            Btn(R(x+667,y+119,255,72),homeRaid.HomeSupport?"지원 요청 완료":"NPC 방어 요청",
                ready?()=>Send("homeSupport",seat,text:order):null,ready?2:1,23,homeRaid.HomeSupport?Mint:null);

            Text(R(x+48,y+218,285,46),"출진 부대",23,White,true);
            Text(R(x+340,y+218,172,46),"피습 시 행동",18,Steel);
            Text(R(x+522,y+218,184,46),"방어 후 재출진",18,Steel);
            Text(R(x+711,y+218,215,46),"수동 복귀 명령",18,Steel);
            for(int i=0;i<Slots;i++)HomeColumn(x+18,y+271+77*i,i,seat,order);
            Text(R(x+38,y+510,610,76),HomeUnderFire?"교전이 끝나기 전에 도착해야 참전합니다.\n파괴된 병력은 영구적으로 소실됩니다.":
                "자동 복귀 부대는 선택한 방식으로 기존 임무를 재개합니다.\n수동 복귀 부대는 방어가 끝나면 기지에 남습니다.",17,Steel,true,true);
            Btn(R(x+667,y+512,255,68),WatchingHome?"전투로 복귀":HomeUnderFire?"방어전 보기":"닫기",
                HomeUnderFire?ViewHomeDefense:()=>homeRaidOpen=false,HomeUnderFire?2:1,24);
            AutoSupportSwitch(R(x+18,y+587,458,55),"NPC 자동 요청");
            bool all=C.AutoHomeRecall;
            Btn(R(x+484,y+587,458,55),$"자동 복귀  {AutoRecallCount()} / {Slots}      "+(all?"전체 끄기":"전체 켜기"),
                game.Busy?null:()=>Send("homeAuto",1,all?0:1),0,19);
            Text(R(x+24,y+643,912,30),"지금 켜면 이번 습격에도 적용됩니다. 꺼도 이미 내린 명령은 유지됩니다.",16,Steel);
        }

        void HomeColumn(float x,float y,int slot,int seat,string order)
        {
            var r=C.RunAt(slot);
            bool assigned=RecalledHome(r);
            string error=assigned?null:WarRules.HomeRecallError(W,C,slot);
            bool queue=r is {Phase:2}||r!=null&&r.ContactWith!=0;
            long eta=queue||error!=null?0:WarRules.HomeRecallEta(W,C,slot);
            string label=assigned?(r.HomeFighting?"방어 중":r.HomeWaiting?"방어선 대기":queue?"복귀 예약":"복귀 중"):ColumnState(r);
            string detail=assigned?(r.HomeFighting?"아군 기지 방어에 합류":r.HomeWaiting?"적 도착 대기 중":
                queue?"교전 후 기지로 복귀":"도착까지 "+Clock(eta)):
                r==null?"출진하지 않은 부대":error??(queue?"교전 종료 후 복귀":"예상 복귀 시간  "+Clock(eta));
            if(assigned&&r.ResumeAfterDefense)detail+=" · 재출진 예정";
            bool ready=!assigned&&error==null&&!game.Busy;
            Plate(R(x,y,924,71),assigned?1:0);
            ui.Fill(R(x+17,y+14,5,43),WarView.ColumnTint(slot));
            Text(R(x+32,y+3,280,31),$"{slot+1}부대    "+label+(r!=null&&r.Phase!=4?"   ·   "+r.Squad.Count+"기":""),19,assigned?Mint:White,true);
            Text(R(x+32,y+33,284,37),detail,detail.Length>18?15:17,error!=null&&r!=null?Salmon:Steel,true,true);
            ColumnRecallSwitch(R(x+322,y+7,172,56),slot);
            RefillSwitch(R(x+504,y+7,184,56),slot);
            Btn(R(x+693,y+7,215,56),assigned?label:queue?"복귀 예약":"기지로 복귀",
                ready?()=>Send("homeRecall",seat,text:order,source:slot):null,ready?2:4,21,assigned?Mint:null);
        }

        void HomeBattleHud(WarCombat battle)
        {
            NpcAttackHud(battle,homeRaid.Seat,homeRaid.Start);
            float x=ui.W-340;
            Plate(R(x,88,320,56),4);
            Text(R(x+4,88,312,56),"기지 방어   ·   부대 복귀",20,Mint);
            ui.Hit(R(x,88,320,56),()=>homeRaidOpen=true);
            int row=0;
            for(int i=0;i<Slots;i++)
            {
                var r=C.RunAt(i);
                if(!RecalledHome(r))continue;
                int alive=0;
                if(r.HomeFighting)
                    foreach(var a in battle.Actors)
                        if(a.Support==C.Seat+1&&a.SupportColumn==i&&a.Alive)alive++;
                string state=r.HomeFighting?"생존 "+alive+"기":r.Phase==3?"복귀 "+Clock(WarRules.HomeRecallEta(W,C,i)):"복귀 예약";
                Btn(R(x,150+row++*48,320,45),$"{i+1}부대   ·   "+state,()=>homeRaidOpen=true,1,19,Mint);
            }
        }
    }
}
