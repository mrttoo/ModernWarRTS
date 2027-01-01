using System;
using System.Linq;
using UnityEngine;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{
    sealed partial class WarScreen
    {
        bool walking,walkCard,walkPlaced;
        Rect walkRecruit;
        Rect FrontRect(int i)=>R((ui.W-1080)*.5f+49+342*i,(ui.H-714)*.5f+544,297,77);
        Rect JoinRect=>R((ui.W-1080)*.5f+420,(ui.H-714)*.5f+584,620,88);
        Rect FacilityRect(int k)=>R(X+9,131+(k-1)*108,397,100);
        Rect AutoPickRect=>R(X+10,700,190,57);
        Rect RecommendRect=>R(X+210,568,192,53);
        Rect ReportRect=>R(ui.W-488,ui.H-154,466,137);

        void StartWalk()
        {
            walking=true;
            CloseGuide();
        }

        void EndWalk()
        {
            walking=false;
            PlayerPrefs.SetInt(BunkoonSteam.Key(GuideKey),1);
            PlayerPrefs.Save();
        }

        // Derive the next task from the same state that drives the controls.
        // A server acknowledgement, loaded save or alternative valid action can all advance it.
        void DrawWalk()
        {
            if(confirm!=null||callsOpen||homeRaidOpen||ownSource>=0||aidOpen||trackingRelief>=0||
                playback!=null||npcBattle!=null||observed!=null||game?.Lost==true)return;
            if(game==null)
            {
                Walk(1,"왼쪽의 14일 연습 전선을 시작하세요. 진행 상황은 이 PC에 저장됩니다.",FrontRect(0));
                return;
            }
            if(W==null||game.Busy)return;
            if(C==null)
            {
                if(tab==Tab.Team||W.Team!=null||W.Closing)return;
                if(string.IsNullOrWhiteSpace(title))
                    Walk(2,"용병단 이름을 입력하세요.",R(JoinRect.x-152,JoinRect.y-432,426,64));
                else if(!W.CanJoin(nation))
                {
                    int other=W.Recommend();
                    if(other>=0)Walk(2,"참가할 수 있는 국가를 선택하세요.",R(JoinRect.x-388+other*342,JoinRect.y-337,331,250));
                }
                else Walk(2,"이름과 국가를 확인하고 계약하세요. 이번 시즌에는 국가를 바꿀 수 없습니다.",JoinRect);
                return;
            }
            // A commander can leave the active column to look at the base or another column.
            for(int i=0;i<Slots;i++)
            {
                if(C.RunAt(i) is not {Early:true} run)continue;
                int slot=i;
                if(run!=Run)Walk(run.Mission==0?11:17,"출진한 부대로 돌아가세요.",resume:()=>SelectColumn(slot));
                else WalkSortie(run);
                return;
            }
            if(C.Stage>=2)
            {
                Walk(20,"호위와 점령을 완료했습니다. 이제 군수공장을 지어 전차를 생산할 수 있습니다.",
                    tab==Tab.Home&&current==0&&Run==null?FacilityRect(2):default);
                return;
            }
            if(Run is {Mission:11} relief)
            {
                if(relief.Phase==4)Walk(6,"보상과 피해를 확인하고 기지로 돌아가세요.",chartOnly?MainRect:ReportRect);
                else Walk(6,"후방 지원으로 보병 모집권을 받으세요.",status:Clock(relief.End-Now));
                return;
            }
            if(Run!=null)return;
            if(tab==Tab.Map&&mission==11&&WarRules.Relief(C)>0)
            {
                Walk(6,"후방 지원으로 보병 모집권을 받으세요.",MainRect);
                return;
            }
            if(kind==1&&move==0)
            {
                var plot=Suggest();
                if(plot==null)return;
                var p=ui.ScreenPoint(view.Point(plot.X,plot.Y));
                if(p.x>108&&p.x<X-48&&p.y>104&&p.y<ui.H-104&&ui.At(p)==null)
                {
                    view.Highlight(plot.X,plot.Y,Width(plot),Height(plot),Amber);
                    Walk(4,"화살표가 가리키는 땅을 클릭해 병영을 배치하세요. R로 회전할 수 있습니다.",R(p.x-17,p.y-17,34,34));
                }
                else Walk(4,"추천 위치에 병영을 배치하세요.",MainRect);
                return;
            }
            var barracks=C.Buildings.Find(b=>b.Kind==1);
            bool training=C.Jobs.Exists(j=>!j.Build&&j.Kind==0);
            bool ready=barracks!=null&&barracks.Level>0;
            int available=C.Units.Count(AvailableUnit);
            if(barracks!=null&&!ready)
            {
                var job=C.Jobs.Find(j=>j.Build&&j.Building==barracks.Id);
                Walk(5,"병영을 짓고 있습니다. 공사가 끝나면 모집할 수 있습니다.",status:job!=null&&job.End>Now?Clock(job.End-Now):null);
                return;
            }
            if(training&&(C.Trained<6||available==0))
            {
                Walk(8,"보병을 훈련 중입니다. 여섯 분대가 준비될 때까지 기다리세요.",status:C.Trained<6?C.Trained+" / 6":null);
                return;
            }
            if(ready&&tab==Tab.Detail&&Selected==barracks&&(C.Trained<6||available<2))
            {
                Walk(7,"보병을 모집하세요. 첫 여섯 분대는 한 분대당 5초가 걸립니다.",walkRecruit);
                return;
            }
            bool escort=C.Stage==0;
            if(ready&&C.Trained>=6&&available>0&&mission==C.Stage&&site<0&&target<0&&tab is Tab.Dispatch or Tab.Map)
            {
                if(squad.Count==0||squad.Count>4||!escort&&!squad.Any(id=>C.Units.Exists(u=>u.Id==id&&u.Kind==0)))
                {
                    if(tab==Tab.Dispatch)Walk(9,"추천 편성으로 출진할 분대를 선택하세요.",AutoPickRect);
                    else Walk(9,"추천 편성으로 출진할 분대를 선택하세요.",resume:()=>Change(Tab.Dispatch));
                }
                else if(tab==Tab.Dispatch)
                    Walk(escort?10:16,"편성된 분대를 확인하고 작전 지도를 여세요.",MainRect);
                else Walk(escort?11:17,escort?"보급차 호위 임무를 확인하고 출발하세요.":"풍차 초소로 출발하세요. 깃발을 점령하려면 일반 보병이 필요합니다.",MainRect);
                return;
            }
            if(ready&&C.Trained>=6&&available>0&&(tab==Tab.Home||tab==Tab.Queue)&&WarRules.Relief(C)==0)
            {
                Walk(escort?9:16,escort?"첫 원정대를 편성하세요. 보병 네 분대를 보내고 두 분대는 기지에 남깁니다.":
                    "다음 임무는 풍차 초소 점령입니다. 보병을 포함해 원정대를 편성하세요.",MainRect);
                return;
            }
            if(tab!=Tab.Home)
            {
                Walk(ready?6:3,"기지로 돌아가 실습을 이어가세요.",resume:OpenCompany);
                return;
            }
            if(barracks==null)Walk(3,"병영 건설을 누르세요. 병영에서 보병을 모집할 수 있습니다.",MainRect);
            else if(WarRules.Relief(C)>0)Walk(6,"후방 지원으로 보병 모집권을 받으세요.",MainRect);
            else Walk(6,"병영을 열어 보병을 모집하세요.",FacilityRect(1));
        }

        void WalkSortie(WarRun run)
        {
            bool escort=run.Mission==0;
            int step=escort?12:18;
            if(chartOnly)
            {
                Walk(step,"출진한 부대로 돌아가세요.",MainRect);
                return;
            }
            if(run.Phase is 0 or 3)
            {
                Walk(run.Phase==3?(escort?15:19):step,run.Phase==0?"부대가 이동 중입니다. 도착하면 전술 배치가 시작됩니다.":
                    "부대가 귀환 중입니다. 생존한 부대는 무료로 정비됩니다.",status:Clock(run.End-Now));
                return;
            }
            if(run.Phase==4)
            {
                Walk(escort?15:19,"보상과 피해를 확인하고 기지로 돌아가세요.",ReportRect);
                return;
            }
            if(run.Phase==2)
            {
                Walk(escort?14:18,escort?"자동 전투 중입니다. 보급차가 목적지에 도착할 때까지 지켜보세요.":
                    "보병이 깃발을 점령하는 동안 다른 분대가 적을 막습니다.");
                return;
            }
            if(current!=2||formation==null||formation.Squad.Count==0)return;
            if(formation.Squad.Exists(u=>u.Slot<0))
            {
                Walk(step,"추천 진형으로 분대들을 배치하세요.",RecommendRect);
                return;
            }
            if(escort&&!walkPlaced&&formation.Squad.Exists(u=>Domain(u.Kind)==0))
            {
                int first=formation.Squad.FindIndex(u=>Domain(u.Kind)==0);
                if(walkCard&&Domain(formation.Squad[picked].Kind)==0)
                {
                    for(int i=7;i<16;i+=4)
                    {
                        if(formation.Squad.Exists(u=>u.Slot==i))continue;
                        var p=ui.ScreenPoint(view.SlotPoint(i,false));
                        if(p.x<100||p.x>X-50||p.y<90||p.y>ui.H-115||ui.At(p)!=null)continue;
                        Walk(13,"표시된 빈칸을 클릭해 선택한 보병을 전방으로 옮기세요.",R(p.x-29,p.y-29,58,58));
                        return;
                    }
                }
                Walk(12,"보병 카드를 클릭해 위치를 바꿀 분대를 선택하세요.",Card(first));
                return;
            }
            Walk(escort?14:18,"전투를 시작하세요. 부대는 자동으로 싸우며 파괴된 부대는 돌아오지 않습니다.",MainRect);
        }

        void Walk(int step,string message,Rect target=default,Action resume=null,string status=null)
        {
            bool lobby=C==null;
            float x=lobby?(ui.W-1080)*.5f:224;
            float w=lobby?1080:Mathf.Min(900,X-260);
            // Leave the map's zoom and expedition controls accessible above the prompt.
            float y=lobby?ui.H-90:current==1?156:94;
            if(!lobby&&target.width>0&&target.yMin<y+105&&target.xMin<x+w+95)y=ui.H-248;
            var panel=R(x,y,w,86);
            ui.Hit(panel,()=>{});
            Plate(panel,4);
            float left=x+106,right=panel.xMax-178;
            Text(R(x+8,y+11,92,24),"실습",16,Steel);
            Text(R(x+8,y+35,92,34),step+" / 20",20,Aqua);
            if(status!=null)
            {
                right-=90;
                Text(R(right,y+6,90,70),status,19,Mint);
            }
            if(resume!=null)
            {
                right-=236;
                target=R(right+84,y+14,144,56);
                Btn(target,"실습 계속",resume,1,18);
            }
            Text(R(left,y+3,right-left-8,74),message,20,White,true,true);
            Btn(R(panel.xMax-165,y+14,150,56),step==20?"안내 마치기":"건너뛰기",EndWalk,step==20?2:0,18);
            ui.Fill(R(x+23,y+76,(w-46)*step/20f,3),Mint);
            if(target.width>0)WalkArrow(target);
        }

        void WalkArrow(Rect target)
        {
            float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*5);
            var rim=R(target.x-4,target.y-4,target.width+8,target.height+8);
            var edge=Color.Lerp(Amber,White,pulse*.7f);
            ui.Fill(R(rim.x,rim.y,rim.width,3),edge);
            ui.Fill(R(rim.x,rim.yMax-3,rim.width,3),edge);
            ui.Fill(R(rim.x,rim.y,3,rim.height),edge);
            ui.Fill(R(rim.xMax-3,rim.y,3,rim.height),edge);
            float tip=rim.x-3-10*pulse,cy=rim.center.y;
            void Arrow(float pad,Color color)
            {
                ui.Fill(R(tip-74-pad,cy-7-pad,46+pad*2,14+pad*2),color);
                ui.Panel(R(tip-39-pad,cy-26-pad,40+pad*2,52+pad*2),Skin.Play,color);
            }
            Arrow(4,Deep);
            Arrow(0,Amber);
        }
    }
}
