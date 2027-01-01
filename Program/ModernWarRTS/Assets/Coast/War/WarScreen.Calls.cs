using System;
using System.Collections.Generic;
using static Coast.Hud;

namespace Coast
{
    sealed partial class WarScreen
    {
        const int CallsPerPage=4;
        readonly List<WarExpedition> attackCalls=new();
        bool callsOpen;
        int callPage,callSlot,callSeat=-1;
        long callId;

        void CloseCalls()
        {
            if(callSeat>=0)CloseAid();
            callsOpen=false;
            attackCalls.Clear();
        }

        void OpenCalls()
        {
            callSlot=AvailableCallSlot();
            callPage=0;
            callsOpen=true;
        }

        int AvailableCallSlot()
        {
            if(C.RunAt(column)!=null)
                for(int i=0;i<Slots;i++)if(C.RunAt(i)==null)return i;
            return column;
        }

        bool CanJoinNpcAttack(WarExpedition leader)=>WarRules.HasJointCall(W,C,leader)&&
            WarRules.AttackCallError(W,C,leader,AvailableCallSlot())==null;

        // A volunteer's map marker points to the original offer. Never create
        // an independent order for another company on the same operation.
        void JoinNpcAttack(int seat,long id)
        {
            if(callsOpen||game.Busy)return;
            var leader=CurrentCall(seat,id);
            if(leader==null){Tell("이미 종료된 지원 요청입니다.");return;}
            var error=WarRules.AttackCallError(W,C,leader,AvailableCallSlot());
            if(error!=null){Tell(error);return;}
            if(npcBattle!=null)LeaveNpcBattle();
            OpenCalls();
            AnswerCall(seat,id,true);
        }

        // The defense notice identifies our own base or outpost. Never
        // derive its label, camera target or route from a hidden attacker.
        string DefensePlace(WarExpedition e)=>e.Site>=0?W.Sites[e.Site].Name:WarText.Company(W.Seats[e.Target])+" 기지";

        string CallLabel(WarExpedition e,bool brief=false)
        {
            if(WarRules.DefendingCall(W,C,e))
            {
                string place=DefensePlace(e);
                int support=WarRules.NpcDefenseAllies(W,e);
                return brief?place+"  ·  "+(e.Phase==0?"적 접근 중":"교전 중"):
                    place+(support>0?$"  ·  지원 {support}개 용병단":"  ·  지원군 요청");
            }
            int allies=WarRules.NpcAttackAllies(W,e);
            string name=WarText.Company(W.Seats[e.Seat]);
            if(allies>0)name=brief?$"{allies+1}개 용병단":$"{name} 외 {allies}곳";
            return name+"  ›  "+ObjectiveName(e);
        }

        void NpcAttackHud(WarCombat battle,int seat,long start)
        {
            var leader=ActiveForce(seat);
            if(leader==null||leader.CallId<=0||leader.Start!=start||leader.Phase!=1||leader.ContactWith>0)return;
            int attackers=0,defenders=0;
            foreach(var e in view.Sight.Forces)
            {
                if(!WarRules.NpcAllyOf(e,leader))continue;
                bool defense=e.ReliefDefender;
                int id=e.Seat,alive=ReliefStrength(battle,id);
                string status=e.Phase==0?"이동 "+Clock(e.End-game.ExpeditionTime):
                    alive<0?"합류 중":alive==0?"전멸":$"{alive}/{e.Count}기";
                var tint=alive==0?Grey:defense==view.Defending?Mint:Salmon;
                int index=defense?defenders++:attackers++;
                string side=defense?"방어":"공격";
                Btn(R(396+index*260,defense?122:80,255,39),side+"   "+WarText.Company(W.Seats[id])+"   "+status,
                    alive>0?()=>ReliefStrength(battle,id,true):null,4,16,tint);
            }
        }

        // A snapshot can replace the expedition between the pointer press
        // and release. A later raid by that NPC is a different offer.
        WarExpedition CurrentCall(int seat,long id)
        {
            foreach(var e in WarRules.JointCalls(W,C))
                if(e.Seat==seat&&e.CallId==id)return e;
            return null;
        }

        void AnswerCall(int seat,long id,bool accept)
        {
            if(!callsOpen||game.Busy||callSeat>=0)return;
            var e=CurrentCall(seat,id);
            if(e==null){Tell("이미 종료된 지원 요청입니다.");return;}
            if(!accept){Send("declineCall",seat,text:id.ToString());return;}
            string error=WarRules.AttackCallError(W,C,e,callSlot);
            if(error!=null){Tell(error);return;}
            CloseAid();
            callSeat=seat;callId=id;aidOpen=true;
            RefreshAid(e);
            SuggestAid();
        }

        void DispatchCall()
        {
            if(!callsOpen||callSeat<0||!aidOpen||game.Busy)return;
            var e=CurrentCall(callSeat,callId);
            if(e==null){CloseAid();Tell("이미 종료된 지원 요청입니다.");return;}
            var error=WarRules.AttackCallError(W,C,e,callSlot);
            if(error!=null){Tell(error);return;}
            int count=aidSelection.Count;
            RefreshAid(e);
            if(count==0||count!=aidSelection.Count){Tell("출진할 병력을 다시 확인하세요.");return;}
            if(!Send("answerCall",callSeat,text:callId.ToString(),ids:aidSelection.ToArray(),source:callSlot))return;
            CloseCalls();
            SelectColumn(callSlot);
            sound?.Brief();
        }

        string CallTiming(WarExpedition e)
        {
            string stage=e.Phase==0?(WarRules.DefendingCall(W,C,e)?"적 도착 예상 ":"목표 도착까지 "):"전투 종료 예상 ";
            return stage+Clock(e.End-game.ExpeditionTime)+"   ·   내 부대 이동 "+Clock(WarRules.AttackCallEta(W,C,e));
        }

        void AttackCallOverlay()
        {
            attackCalls.Clear();
            int defenseCount=0;
            foreach(var e in WarRules.JointCalls(W,C))
            {
                attackCalls.Add(e);
                if(WarRules.DefendingCall(W,C,e))defenseCount++;
            }
            if(attackCalls.Count==0)
            {
                if(callsOpen){CloseCalls();Tell("현재 진행 중인 지원 요청이 없습니다.");}
                return;
            }
            attackCalls.Sort((a,b)=>{
                bool guard=WarRules.DefendingCall(W,C,a);
                if(guard!=WarRules.DefendingCall(W,C,b))return guard?-1:1;
                if(guard&&a.End!=b.End)return a.End.CompareTo(b.End);
                return a.Seat.CompareTo(b.Seat);
            });
            if(!callsOpen)
            {
                var first=attackCalls[0];
                float y=HomeAlert?265:211;
                bool danger=defenseCount>0;
                int attacks=attackCalls.Count-defenseCount;
                string label=danger?"방어 요청 "+defenseCount+"건"+(attacks>0?"  ·  공격 "+attacks+"건":""):$"NPC 합동 공격 요청   {attacks}건";
                Btn(R(223,y,354,66),"",OpenCalls,danger?3:1);
                Icon(danger?Glyph.Fort:Glyph.Eagle,R(232,y+5,55,55));
                Text(R(292,y+3,260,32),label,20,Amber,true);
                Text(R(292,y+33,260,26),CallLabel(first,true),16,White,true);
                Text(R(543,y+6,26,52),"›",28,Mint);
                return;
            }
            ui.Block();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x031128,.66f));
            if(callSeat>=0)
            {
                var e=CurrentCall(callSeat,callId);
                if(e!=null)
                {
                    RefreshAid(e);
                    AidPanel(CallLabel(e),CallTiming(e),
                        WarRules.AttackCallError(W,C,e,callSlot),WarRules.DefendingCall(W,C,e));
                    return;
                }
                CloseAid();
                Tell("선택한 요청이 종료되었습니다.");
            }
            AttackCallList(defenseCount);
        }

        void AttackCallList(int defenseCount)
        {
            int pages=(attackCalls.Count+CallsPerPage-1)/CallsPerPage;
            callPage=Math.Min(callPage,pages-1);
            int start=callPage*CallsPerPage,n=Math.Min(CallsPerPage,attackCalls.Count-start);
            float x=ui.W*.5f-384,y=ui.H*.5f-306;
            float bottom=y+176+n*94;
            Plate(R(x,y,768,bottom-y+76),4);
            Icon(Glyph.Eagle,R(x+22,y+9,65,65));
            Text(R(x+99,y+9,375,65),defenseCount>0?"자국 용병단 지원 요청":"NPC 합동 공격 요청",32,White,true);
            Text(R(x+465,y+20,198,44),defenseCount>0?$"방어 {defenseCount}  ·  공격 {attackCalls.Count-defenseCount}":"참여 요청  "+attackCalls.Count+"건",19,Mint);
            Btn(R(x+675,y+16,69,52),"닫기",CloseCalls,0,18);
            Text(R(x+28,y+97,127,58),"출진 부대",21,Steel,true);
            for(int i=0;i<Slots;i++)
            {
                int slot=i;
                var run=C.RunAt(slot);
                Btn(R(x+169+slot*184,y+99,177,58),$"{slot+1}부대  "+ColumnState(run),
                    run==null?()=>callSlot=slot:null,callSlot==slot&&run==null?1:0,18);
            }
            for(int i=0;i<n;i++)
            {
                var e=attackCalls[start+i];
                int seat=e.Seat;
                long id=e.CallId;
                float top=y+176+i*94;
                string error=WarRules.AttackCallError(W,C,e,callSlot);
                bool ready=error==null&&!game.Busy;
                bool guard=WarRules.DefendingCall(W,C,e);
                Plate(R(x+16,top,736,87),0);
                Icon(e.Site>=0?Glyph.Flag:Glyph.Fort,R(x+34,top+7,42,42));
                Text(R(x+22,top+49,66,31),guard?"방어":"공격",17,guard?Salmon:Aqua);
                Text(R(x+91,top+5,400,40),CallLabel(e),21,White,true);
                Text(R(x+91,top+43,400,37),error??CallTiming(e),17,error!=null?Salmon:e.Phase==0?Steel:Amber,true);
                Btn(R(x+509,top+13,89,61),"거절",game.Busy?null:()=>AnswerCall(seat,id,false),0,19);
                Btn(R(x+605,top+13,132,61),guard?"방어 편성":"수락 · 편성",ready?()=>AnswerCall(seat,id,true):null,ready?2:0,19);
            }
            Text(R(x+26,bottom+4,475,53),"수락 후 병력 1~4기를 편성하고 출진을 결정하세요.",18,Steel,true);
            if(pages<=1)return;
            Btn(R(x+525,bottom+4,56,49),"‹",()=>callPage=(callPage+pages-1)%pages);
            Text(R(x+582,bottom+4,102,49),$"{callPage+1} / {pages}",18);
            Btn(R(x+685,bottom+4,56,49),"›",()=>callPage=(callPage+1)%pages);
        }
    }
}
