using System;
using System.Collections.Generic;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{
    sealed partial class WarScreen
    {
        // Separate from the map's contract draft. Company snapshots can be
        // replaced several times while the player is choosing reinforcements.
        bool aidOpen;
        int aidPage;
        readonly List<int> aidSelection=new(), aidKinds=new();
        readonly List<WarUnit> aidRoster=new();
        const int AidRows=5;

        // The chart badges and the spectator HUD ask the same pathfinding
        // question. Reuse short-lived estimates, never a command decision.
        readonly Dictionary<int,(long Start,long End,long March,long Checked,long Eta,string Error)> diversionEstimates=new();
        string AidEstimate(WarExpedition e,out long eta)
        {
            using var context=C.UseColumn(column);
            var r=Run;
            if(e.ContactWith<=0||r==null||r.Phase!=0||r.AidStart>0||e.AttackAid!=0||e.DefenseAid!=0)
                return WarRules.AidError(W,C,e,out eta);
            if(diversionEstimates.TryGetValue(e.Seat,out var last)&&last.Start==e.Start&&last.End==e.End&&
               last.March==r.Start&&Now>=last.Checked&&Now-last.Checked<200)
            {
                eta=last.Eta;
                return last.Error;
            }
            string error=WarRules.AidError(W,C,e,out eta);
            diversionEstimates[e.Seat]=(e.Start,e.End,r.Start,Now,eta,error);
            return error;
        }

        void CloseAid()
        {
            callSeat=-1;
            ownSource=-1;
            aidOpen=false;
            aidPage=0;
            aidSelection.Clear();
            aidKinds.Clear();
            aidRoster.Clear();
        }

        void RefreshAid(WarExpedition e)
        {
            aidRoster.Clear();
            aidKinds.Clear();
            foreach(var u in C.Units)
            {
                bool ready=ownSource>=0?WarRules.ColumnAidReady(W,C,column,u):WarRules.AidReady(W,C,e,u);
                if(!ready)continue;
                aidRoster.Add(u);
                if(!aidKinds.Contains(u.Kind))aidKinds.Add(u.Kind);
            }
            aidKinds.Sort();
            aidRoster.Sort((a,b)=>a.XP!=b.XP?b.XP.CompareTo(a.XP):a.Id.CompareTo(b.Id));
            for(int i=aidSelection.Count-1;i>=0;i--)
            {
                bool ready=false;
                foreach(var u in aidRoster)if(u.Id==aidSelection[i]){ready=true;break;}
                if(!ready)aidSelection.RemoveAt(i);
            }
        }

        void AdjustAid(int type,bool add,bool manual=true)
        {
            if(add&&aidSelection.Count>=WarRules.AidLimit)return;
            for(int i=0;i<aidRoster.Count;i++)
            {
                var u=aidRoster[add?i:aidRoster.Count-1-i];
                if(u.Kind!=type)continue;
                if(add)
                {
                    if(aidSelection.Contains(u.Id))continue;
                    aidSelection.Add(u.Id);
                    if(manual)Reply(u.Kind,"Select");
                }
                else if(!aidSelection.Remove(u.Id))continue;
                return;
            }
        }

        void SuggestAid()
        {
            aidSelection.Clear();
            // Bring an infantry squad for the flag, then varied weapons.
            foreach(int type in aidKinds)AdjustAid(type,true,false);
            foreach(var u in aidRoster)
            {
                if(aidSelection.Count>=WarRules.AidLimit)break;
                if(!aidSelection.Contains(u.Id))aidSelection.Add(u.Id);
            }
        }

        void SendAid()
        {
            if(!aidOpen||npcBattle==null||npcResult!=null)return;
            var e=ActiveForce(battleSeat);
            if(!CanSpectate(e)||e.Start!=battleStart){CloseAid();return;}
            string error;
            using(C.UseColumn(column))error=WarRules.AidError(W,C,e);
            if(error!=null){Tell(error);return;}
            int count=aidSelection.Count;
            RefreshAid(e);
            if(count==0||count!=aidSelection.Count){Tell("지원할 병력을 다시 선택하세요.");return;}
            if(!Send("aid",battleSeat,text:battleStart.ToString(),ids:aidSelection.ToArray()))return;
            CloseAid();
            sound?.Brief();
        }

        void DivertMarch()
        {
            // The selected battle or our own movement can change between
            // pointer press and release, especially across online snapshots.
            if(Run==null||npcBattle==null||npcResult!=null||watchedContact==null||game.Busy)return;
            var e=ActiveForce(battleSeat);
            if(!CanSpectate(e)||e.Start!=battleStart||e.ContactWith!=npcBattle.ContactWith)return;
            string error;
            using(C.UseColumn(column))error=WarRules.AidError(W,C,e);
            if(error!=null){Tell(error);return;}
            if(!Send("aid",battleSeat,text:battleStart.ToString()))return;
            LeaveNpcBattle(false);
            sound?.Brief();
        }

        // Each side can have both incoming columns and soldiers already
        // fighting. Count the latter from the live arena, including replays.
        void ContactAidHud(WarRun r,WarCombat b,bool defender)
        {
            var lead=r.AidOwn?C.RunAt(r.AidColumn):r;
            bool npc=npcBattle!=null||r.AidContact&&!r.AidOwn;
            int primary=npcBattle!=null?battleSeat:npc?r.AidSeat:lead?.ContactDefender==true?lead.ContactWith-1:C.Seat;
            int leaderSlot=npc?0:lead?.ContactDefender==true?lead.ContactColumn:r.AidOwn?r.AidColumn:column;
            long start=npcBattle!=null?battleStart:r.AidContact?r.AidStart:C.SortieAt(column)?.Start??0;
            for(int side=0;side<2;side++)
            {
                bool enemy=side==0?defender:!defender;
                int coming=0,alive=0,joined=0;
                long next=long.MaxValue;
                foreach(var e in view.Sight.Forces)
                {
                    if(e.AssistStart<=0||e.AssistStart!=start||e.AssistFor!=primary||e.AssistColumn!=leaderSlot||
                        e.AssistDefender!=enemy||e.Phase!=0)continue;
                    coming+=e.Count;
                    next=Math.Min(next,e.End);
                }
                foreach(var a in b.Actors)
                {
                    if(!a.NpcRelief||a.Enemy!=enemy)continue;
                    joined++;
                    if(a.Alive)alive++;
                }
                if(coming+joined==0)continue;
                string team=npcBattle!=null?(enemy?"방어":"공격"):(side==0?"아군":"적군");
                string status=team+" 증원";
                if(joined>0)status+=$"   {alive}/{joined}기";
                if(coming>0)status+=$"   +{coming}기  "+Clock(next-game.ExpeditionTime);
                var box=R(396+side*260,80,255,39);
                Plate(box,4);
                Text(box,status,17,side==0?Mint:Salmon);
            }
        }

        void AidStatus(WarExpedition e,WarCombat battle,int support,bool defender)
        {
            if(support<=0)return;
            int seat=support-1;
            string name=seat==C.Seat?"내 부대":WarText.Company(W.Seats[seat]);
            string status=seat==C.Seat&&Run?.AidStart==battleStart?"합류까지 "+Clock(Run.End-game.ExpeditionTime):"지원군 이동 중";
            if(e.Record.Aid!=null)
            foreach(var wave in e.Record.Aid)
            {
                if(wave.Seat!=seat)continue;
                int alive=0;
                foreach(var actor in battle.Actors)
                    if(actor.Support==support&&actor.Hp>0)alive++;
                status=$"지원 {alive}/{wave.Units.Count}";
                break;
            }
            var box=R(ui.W-(defender?423:675),80,246,39);
            Plate(box,4);
            Text(box,$"{name}  ·  {status}",17,defender!=watchingDefense?Salmon:Aqua);
        }

        void AidHud(WarCombat battle)
        {
            var e=ActiveForce(battleSeat);
            if(!CanSpectate(e)||e.Start!=battleStart){CloseAid();return;}
            AidStatus(e,battle,e.AttackAid,false);
            AidStatus(e,battle,e.DefenseAid,true);
            int side=WarRules.AidSide(W,C,e);
            if(side<0||(side==1?e.DefenseAid:e.AttackAid)!=0)
            {
                if(aidOpen)CloseAid();
                return;
            }
            bool divert=e.ContactWith>0&&Run!=null;
            if(divert&&aidOpen)CloseAid();
            string ally=side==0?attackingCompany+"  ·  공격 지원":defendingCompany+"  ·  방어 지원";
            string error=AidEstimate(e,out long eta);
            long left=e.End-game.ExpeditionTime;
            string times="이동 "+Clock(eta)+"    /    예상 잔여 "+Clock(left);
            if(error==null&&eta>=left)error="도착 전에 교전이 끝날 예정입니다.";
            if(!aidOpen)
            {
                // Use the coordinated march for a coalition, including when
                // only a different idle column can reach the battle in time.
                bool canAnswer=CanJoinNpcAttack(e)&&(side==1||error!=null||WarRules.NpcAttackAllies(W,e)>0);
                if(canAnswer)
                {
                    ally=CallLabel(e);
                    times=CallTiming(e);
                }
                Plate(R(ui.W-920,ui.H-104,398,81),4);
                Text(R(ui.W-909,ui.H-99,376,36),ally,21,Mint);
                Text(R(ui.W-909,ui.H-64,376,33),canAnswer?times:error??times,18,error==null||canAnswer?Steel:Salmon);
                if(canAnswer)
                {
                    int id=e.Seat;
                    long order=e.CallId;
                    Btn(R(ui.W-512,ui.H-104,244,81),side==1?"방어전 참여":"합동 공격 참여",game.Busy?null:()=>JoinNpcAttack(id,order),2,26);
                    return;
                }
                if(divert)
                {
                    bool ready=error==null&&!game.Busy;
                    if(error==null)
                    {
                        var warning=R(ui.W-920,ui.H-148,652,39);
                        Plate(warning,4);
                        Text(warning,"승리 시 기존 임무 재개   ·   패배 시 회군   ·   파괴된 병력은 영구 손실",18,Amber);
                    }
                    Btn(R(ui.W-512,ui.H-104,244,81),"원정대 합류",ready?DivertMarch:null,ready?2:0,28);
                    return;
                }
                Btn(R(ui.W-512,ui.H-104,244,81),"지원군 편성",error==null?()=>{
                    aidOpen=true;
                    RefreshAid(e);
                    SuggestAid();
                }:null,error==null?2:0,28);
                return;
            }
            RefreshAid(e);
            AidPanel(ally,times,error);
        }

        void AidPanel(string ally,string times,string error,bool defend=false)
        {
            int count=aidSelection.Count;
            int pages=Math.Max(1,(aidKinds.Count+AidRows-1)/AidRows);
            aidPage=Math.Min(aidPage,pages-1);
            int rows=Math.Min(AidRows,aidKinds.Count-aidPage*AidRows);
            bool responding=callSeat>=0;
            float x=responding?ui.W*.5f-244:ui.W-512,y=ui.H-242-Math.Min(AidRows,aidKinds.Count)*76;
            var panel=R(x,y-138,488,ui.H-11-(y-138));
            Plate(panel,4);
            ui.Hit(panel,()=>{});
            string title=defend?"방어 지원":"합동 공격";
            Text(R(x+22,y-127,283,44),responding?$"{callSlot+1}부대 "+title:"지원군 편성",29,White,true);
            Text(R(x+313,y-127,153,44),$"파견  {count} / {WarRules.AidLimit}",23,Amber);
            Text(R(x+20,y-82,448,37),ally,23,Mint);
            Text(R(x+20,y-45,448,37),times,20,Steel);
            for(int i=0;i<rows;i++)
            {
                int type=aidKinds[aidPage*AidRows+i],ready=0,pickedCount=0;
                foreach(var u in aidRoster)if(u.Kind==type)
                {
                    ready++;
                    if(aidSelection.Contains(u.Id))pickedCount++;
                }
                float top=y+i*76;
                Plate(R(x+12,top,464,72),pickedCount>0?1:0);
                ui.Photo(R(x+18,top+3,94,66),view.Portrait(type));
                Text(R(x+116,top+6,138,32),Units[type],21,White,true);
                Text(R(x+116,top+37,138,26),"대기  "+ready+"기",17,Steel,true);
                Btn(R(x+266,top+10,56,52),"−",pickedCount>0?()=>AdjustAid(type,false):null,0,26);
                Text(R(x+326,top,80,72),pickedCount.ToString(),27,pickedCount>0?Mint:Grey);
                Btn(R(x+409,top+10,56,52),"+",pickedCount<ready&&count<WarRules.AidLimit?()=>AdjustAid(type,true):null,0,26);
            }
            float nav=ui.H-236;
            if(rows==0)Text(R(x+14,nav,460,50),"참전 가능한 대기 병력이 없습니다.",20,Salmon);
            else
            {
                Btn(R(x+12,nav,142,50),"추천 편성",SuggestAid,5,19);
                Btn(R(x+160,nav,114,50),"비우기",aidSelection.Clear,0,18);
                if(pages>1)
                {
                    Btn(R(x+285,nav,55,50),"‹",()=>aidPage=(aidPage+pages-1)%pages);
                    Text(R(x+342,nav,77,50),$"{aidPage+1}/{pages}",18);
                    Btn(R(x+421,nav,55,50),"›",()=>aidPage=(aidPage+1)%pages);
                }
                else Text(R(x+278,nav,194,50),"숙련 병력 우선",17,Steel);
            }
            Text(R(x+10,ui.H-181,468,32),error??(ownSource>=0?"도착 시 자동 합류   ·   교전 종료 후 기지 귀환":
                (responding?"목표에서 자동 합류":"도착 시 자동 합류")+$"   ·   승리 시 +{WarRules.AidPay} G"),18,error==null?Amber:Salmon);
            Text(R(x+10,ui.H-149,468,32),"합류 후 철수 불가   ·   파괴된 병력은 영구 소실",18,Salmon);
            Btn(R(x+12,ui.H-104,174,81),responding?"목록으로":"취소",CloseAid,0,25);
            bool canSend=count>0&&error==null&&!game.Busy;
            Btn(R(x+194,ui.H-104,282,81),defend?$"{count}기 방어 출진":responding?$"{count}기 합동 출진":$"{count}기 지원 출발",canSend?()=>{
                if(responding)DispatchCall();else if(ownSource>=0)SendColumnAid(ownSource);else SendAid();
            }:null,canSend?2:0,27);
        }

        int ownSource=-1;
        long ownStart;
        readonly (long Start,long March,long Time,long Eta,string Error)[] ownEstimates=new (long,long,long,long,string)[Slots];

        string ColumnEstimate(int source,long start,out long eta)
        {
            long march=C.RunAt(source)?.Start??-1;
            var last=ownEstimates[source];
            if(last.Start==start&&last.March==march&&Now>=last.Time&&Now-last.Time<250)
            {
                eta=last.Eta;
                return last.Error;
            }
            var error=WarRules.ColumnAidError(W,C,source,column,out eta);
            ownEstimates[source]=(start,march,Now,eta,error);
            return error;
        }

        void SendColumnAid(int source,long expected=0)
        {
            if(game.Busy||C==null||Run is not {Phase:2,ContactWith:>0})return;
            long start=C.SortieAt(column)?.Start??0;
            if(start<=0||expected>0&&start!=expected||ownSource>=0&&start!=ownStart){CloseAid();return;}
            var error=WarRules.ColumnAidError(W,C,source,column,out _);
            if(error!=null){Tell(error);return;}
            int[] ids=null;
            if(ownSource>=0)
            {
                if(ownSource!=source||C.RunAt(source)!=null){CloseAid();return;}
                int count=aidSelection.Count;
                RefreshAid(null);
                if(count==0||count!=aidSelection.Count){Tell("지원할 병력을 다시 선택하세요.");return;}
                ids=aidSelection.ToArray();
            }
            else if(C.RunAt(source)==null)
            {
                ownSource=source;ownStart=start;aidOpen=true;
                RefreshAid(null);SuggestAid();
                return;
            }
            if(!Send("columnAid",column,text:start.ToString(),ids:ids,source:source))return;
            CloseAid();sound?.Brief();
        }

        void OwnAidHud(WarRun r)
        {
            if(ownSource>=0||r.ContactWith<=0)return;
            var start=C.SortieAt(column)?.Start??0;
            float x=ui.W-395;
            Plate(R(x,120,371,253),4);
            Text(R(x+12,127,347,38),$"{column+1}부대 조우전  ·  지원 파견",22,Amber);
            int row=0;
            for(int i=0;i<Slots;i++)
            {
                if(i==column)continue;
                int slot=i;
                float y=167+row++*76;
                var other=C.RunAt(slot);
                bool sent=other is {AidOwn:true,Phase:0 or 2}&&other.AidColumn==column&&other.AidStart==start;
                long eta=0;
                string error=sent?null:!WarRules.CanHelpColumn(C,slot,column)?"지원 불가":ColumnEstimate(slot,start,out eta);
                bool ready=error==null&&!game.Busy;
                string status=sent?other.Phase==2?"전투 합류":$"합류까지 {Clock(other.End-game.ExpeditionTime)}":
                    error??("도착까지 "+Clock(eta));
                string missionName=other==null?"기지 대기":sent?other.Squad.Count+"기":
                    other.Phase==0&&other.AidStart==0?Operation(other.Mission,other.Site):ColumnState(other);
                Plate(R(x+9,y,353,71),sent?1:0);
                Text(R(x+23,y+4,205,30),$"{slot+1}부대  ·  "+missionName,18,White,true);
                Text(R(x+23,y+33,207,33),status,16,error!=null?Steel:Mint,true,true);
                Btn(R(x+238,y+8,114,55),sent?"보기":other==null?"편성":"지원",sent?()=>SelectColumn(slot):
                    ready?()=>SendColumnAid(slot,start):null,sent?1:ready?2:0,21);
            }
            Text(R(x+10,320,351,42),"행군 중 지원 시 승리하면 원래 임무로 복귀",16,Steel);
        }

        void OwnAidPicker()
        {
            if(current!=3||Run?.ContactWith<=0||C.SortieAt(column)?.Start!=ownStart||
                C.RunAt(ownSource)!=null){CloseAid();return;}
            ui.Block();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x031128,.46f));
            var error=ColumnEstimate(ownSource,ownStart,out long eta);
            RefreshAid(null);
            AidPanel($"{ownSource+1}부대  ›  {column+1}부대 조우전 지원",
                $"이동 {Clock(eta)}    /    예상 잔여 {Clock(Run.ContactEnd-game.ExpeditionTime)}",error);
        }
    }
}
