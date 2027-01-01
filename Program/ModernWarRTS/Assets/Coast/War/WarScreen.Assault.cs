using static Coast.Hud;

namespace Coast
{
    sealed partial class WarScreen
    {
        // The shortcut copies the objective, not the units, route or departure.
        // A different route can make this column arrive first.
        void AssaultShortcut(float y)
        {
            var order=WarRules.AssaultOrder(C,column);
            if(order==null||order.Partner>=0||W.Closing||order.AssaultOver)return;
            int free=0;
            while(free<Slots&&C.RunAt(free)!=null)free++;
            if(free==Slots)return;
            Btn(R(16,y,192,52),$"+ {free+1}부대 합동 출진",()=>{
                var active=WarRules.AssaultOrder(C,column);
                if(active==null||active.Site!=order.Site||active.Target!=order.Target||
                   active.Mission!=order.Mission||C.RunAt(free)!=null)
                {
                    Tell("작전 상황이 변경됐습니다. 목표를 다시 확인하세요.");
                    return;
                }
                SelectColumn(free);
                Choose(active.Mission,active.Site,active.Target);
            },2,19);
        }

        string AssaultName(WarRun r)=>r.Site>=0?W.Sites[r.Site].Name:WarText.Company(W.Seats[r.Target]);

        // Keep the command bound to the order drawn on screen, even when a
        // network snapshot changes the leading column between press and release.
        void RequestNpcAssault(int slot,string key)
        {
            if(C==null||game.Lost||column!=slot||game.Busy)return;
            if(WarRules.NpcAssaultKey(C,slot)!=key)
            {
                Tell("공격 목표가 변경됐습니다. 다시 확인하세요.");
                return;
            }
            var error=WarRules.NpcAssaultError(W,C,slot);
            if(error!=null){Tell(error);return;}
            if(Send("npcAssault",text:key))sound?.Brief();
        }

        void NpcAssaultPanel(float y)
        {
            int slot=column;
            if(Run==null||Run.Encounter||WarRules.AssaultOrder(C,slot)!=Run)return;
            int rows=0;
            foreach(var e in view.Sight.Forces)
            {
                if(!WarRules.OurNpcAssault(C,slot,e))continue;
                float top=y+rows++*59;
                bool map=current==1;
                var row=R(16,top,192,55);
                Btn(row,"",map?()=>Observe(e):null,4);
                Text(R(27,top+4,46,23),"NPC",15,Mint,true);
                Text(R(73,top+4,107,23),WarText.Company(W.Seats[e.Seat]),17,White,true);
                if(map)Text(R(179,top+6,21,38),"›",22,Mint);
                string status=e.Phase==0?"이동  "+Clock(e.End-game.ExpeditionTime):
                    e.AssaultWaiting?"도착 · 개전 대기":"합류 완료";
                Text(R(27,top+26,152,24),e.Count+"기  ·  "+status,16,e.Phase==0?Amber:Mint,true);
            }
            if(rows>0)return;
            string key=WarRules.NpcAssaultKey(C,slot);
            string error=WarRules.NpcAssaultError(W,C,slot);
            bool ready=error==null&&!game.Busy;
            Btn(R(16,y,192,54),"NPC 합동 공격 요청",ready?()=>RequestNpcAssault(slot,key):null,ready?1:0,18);
            Plate(R(16,y+58,192,55),4);
            Text(R(25,y+59,174,52),error??(game.Busy?"전선 응답 대기 중":"자국 용병단 최대 2개\n목표 도착 시 자동 합류"),
                16,error==null?Steel:Salmon,false,true);
        }

        string AssaultDetail(WarRun r)
        {
            if(r.Phase==0)return "도착까지  "+Clock(r.End-game.ExpeditionTime);
            if(r.WaitingAssault)return $"{r.LeadColumn+1}부대 배치 대기";
            if(r.Phase==2&&r.JoinedAssault)return $"{r.LeadColumn+1}부대와 합동 공격";
            return AssaultName(r);
        }

        void WaitingPanel(WarRun r)
        {
            int lead=r.LeadColumn;
            Head($"{column+1}부대 합류 대기",AssaultName(r)+"   ·   "+Operation(r.Mission,r.Site));
            if(r.Squad.Count>0)ui.Photo(R(X+47,147,320,211),view.Portrait(r.Squad[0].Kind));
            Plate(R(X+11,369,392,65),1);
            Text(R(X+18,369,377,65),$"{lead+1}부대 선착   ·   {r.Squad.Count}기 도착",24,Mint);
            Text(R(X+16,451,380,111),"선발대가 진형을 정하고 있습니다.\n전투가 시작되면 자동으로 합류합니다.",21,White,false,true);
            Btn(R(X+12,609,389,59),"부대 위치",()=>ShowRegion(r.X,r.Y));
            Btn(R(X+12,678,389,59),"이 부대만 회군",()=>Ask($"{column+1}부대만 기지로 회군할까요?",()=>Send("recall")),3);
            Main($"{lead+1}부대 배치",()=>SelectColumn(lead));
        }

        string AssaultSchedule(WarRun lead)
        {
            string result="";
            for(int i=0;i<Slots;i++)
            {
                if(i==column)continue;
                var ally=WarRules.AssaultOrder(C,i);
                if(ally==null||ally.Site!=lead.Site||ally.Target!=lead.Target)continue;
                string status=C.RunAt(i)?.AidDetour==true?"지원 중":ally.ContactWith>0?"조우전":
                    ally.Phase==0?Clock(ally.End-game.ExpeditionTime):ally.WaitingAssault?"도착":
                    ally.JoinedAssault?"합류":ally.Phase==1?"배치":"전투 중";
                if(result.Length>0)result+="   ·   ";
                result+=$"{i+1}부대 {status}";
            }
            return result.Length>0?result:"추가 출진 부대 없음";
        }

        string RaidRequirement(WarSeat enemy)
        {
            if(!view.Sight.Sees(enemy.X,enemy.Y))return "정찰로 기지를 시야에 확보하세요.";
            if(C.Stage<2||W.Phase<2)return "첫 두 임무 완료 후 2구간부터 습격 가능";
            if(enemy.Shield>Now)return "보호 종료까지 "+Clock(enemy.Shield-Now);
            if(enemy.Defending>=0||enemy.Target>=0||Me.Defending>=0||Me.Target>=0)
                return "이미 다른 기지전이 진행 중입니다.";
            return null;
        }
    }
}
