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
        static readonly string[] Uses={
            "수비대와 무장 시설의 한도를 높입니다.","보병 · 공병 · 대전차 보병","전차 · 자주포 · 장갑차 · 중전차",
            "전함 · 수송선 · 고속정 · 방공함","전투기 · 폭격기 · 수송기 · 무인기 · 헬기","보유 정원 16 / 24 / 32 · 수비대 이동 강화",
            "수비대 재장전 시간 5 / 10 / 15% 단축","보병 정비 단축 · 인근 수비대 응급치료","장비 정비 단축 · 인근 차량 수리",
            "추가 전력 5 / 7 / 9 공급","방어 탐지 반경 5 / 7 / 9칸","침입 경로와 직사 화력을 차단합니다.",
            "아군 병력만 지날 수 있는 출입구입니다.","지상 단일 표적 · 사거리 5","곡사 범위 공격 · 사거리 3~8",
            "항공기 요격 · 사거리 7","해안 전용 · 사거리 9"};
        static float Radius(int k)=>k switch{7 or 8=>3,10 or 13=>5,14=>8,15=>7,16=>9,_=>0};
        WarBuilding Selected=>C.Buildings.Find(b=>b.Id==selected);
        Vector2 Screen(float x,float y)=>ui.ScreenPoint(view.Point(x,y));
        void Focus(WarBuilding b)
        {
            selected=b.Id;Change(Tab.Detail);
            view.Frame(b.X+(Width(b)-1)*.5f,b.Y+(Height(b)-1)*.5f,b.Kind==0?2.72f:3.6f);
        }
        void Prepare(int k,int id=0)
        {
            Change(Tab.Build);kind=k;move=id;
            turn=C.Buildings.Find(x=>x.Id==id)?.Rotation??0;
            view.Frame(11.5f,10);
        }
        WarBuilding Candidate(int x,int y)
        {
            var b=new WarBuilding{Kind=kind,Rotation=turn,X=x,Y=y,Id=move};
            b.X=Mathf.Clamp(x,0,24-Width(b));
            b.Y=kind==3||kind==16?0:Mathf.Clamp(y,0,20-Height(b));return b;
        }
        bool Valid(WarBuilding b)
        {
            var layout=C.Buildings.FindAll(x=>x.Id!=b.Id);
            layout.Add(b);return WarRules.CheckLayout(layout)==null;
        }
        WarBuilding Suggest()
        {
            int[] x={11,6,16,6,15,7,12,3,18,4,15,9,11,7,14,18,14};
            int[] y={7,10,5,0,13,5,3,7,10,4,10,13,13,13,12,3,0};
            for(int i=0;i<481;i++)
            {
                var b=Candidate(i==0?x[kind]:(i-1)%24,i==0?y[kind]:(i-1)/24);
                if(Valid(b))return b;
            }
            return null;
        }
        void Construct(WarBuilding b)
        {
            if(b==null){Tell("빈 부지를 찾을 수 없습니다.");return;}
            if(!Send(move>0?"move":"build",move>0?move:kind,b.X,b.Y,ids:new[]{turn}))return;
            attackRoutes=null;
            sound?.Place(0);
            if(kind==11&&move==0)return;
            Change(Tab.Home);view.Frame(11.5f,10);
        }
        bool WallLine(WarBuilding end,out WarBuilding start)
        {
            start=end;
            if(!dragging||kind!=11||move!=0||press.x>=InteractiveWidth)return false;
            var origin=view.Pick(ui.Pixel(press));
            start=Candidate(Mathf.RoundToInt(origin.x),Mathf.RoundToInt(origin.y));
            if(Math.Abs(end.X-start.X)>=Math.Abs(end.Y-start.Y))end.Y=start.Y;
            else end.X=start.X;
            return start.X!=end.X||start.Y!=end.Y;
        }
        (int Slot,bool Fleet,WarExpedition Force)? pressedMarch;
        void WorldClick(Vector2 p,(int Slot,bool Fleet,WarExpedition Force)? pressTarget=null)
        {
            if(C==null||trackingRelief>=0)return;
            if(current==3)
            {
                if(playback==null&&npcBattle==null)
                    Reply(view.SelectCombatUnit(Run,C.Seat,ui.Pixel(p)),"Select");
                return;
            }
            var v=view.Pick(ui.Pixel(p));
            if(current==2)
            {
                int slot=Slot(p);if(slot>=0)Place(picked,slot);return;
            }
            if(current==1)
            {
                if(!addingStop)
                {
                    var (slot,fleet,force)=pressTarget??MarchAt(p);
                    if(ClickMarch(p,slot,fleet,force))return;
                    if(marchPin!=MarchPin.None)DismissMarch();
                }
                if(Run==null)PickMap(p);
                return;
            }
            if(current!=0)return;
            if(kind>=0)
            {
                if(v.x>=-.5f&&v.x<23.5f&&v.y>=-.5f&&v.y<19.5f)
                {
                    var end=Candidate(Mathf.RoundToInt(v.x),Mathf.RoundToInt(v.y));
                    if(!WallLine(end,out var start))Construct(end);
                    else if(Send("walls",start.X,start.Y,end.X,ids:new[]{end.Y})){attackRoutes=null;sound?.Place(0);}
                }
                return;
            }
            var b=C.Buildings.Find(t=>v.x>=t.X-.5f&&v.y>=t.Y-.5f&&v.x<t.X+Width(t)-.5f&&v.y<t.Y+Height(t)-.5f);
            if(b!=null)Focus(b);
            else if(tab==Tab.Detail){Change(Tab.Home);view.Frame(11.5f,10);}
        }

        void BasePanel()
        {
            if(kind>=0)
            {
                var point=view.Pick(ui.Pixel(ui.pointer));
                ghost=Candidate(Mathf.RoundToInt(point.x),Mathf.RoundToInt(point.y));
                view.Grid(true);
                if(ui.pointer.x<InteractiveWidth&&(!DefenseEdit||ui.pointer.y>90&&ui.pointer.y<ui.H-140))
                {
                    if(pressed&&button==null&&WallLine(ghost,out var start))
                    {
                        int x=Math.Min(ghost.X,start.X),y=Math.Min(ghost.Y,start.Y);
                        int w=1+Math.Abs(ghost.X-start.X),h=1+Math.Abs(ghost.Y-start.Y);
                        var probe=new WarCompany{Gold=C.Gold,Buildings=new List<WarBuilding>(C.Buildings)};
                        string err=WarRules.Apply(W,probe,new WarCommand{Op="walls",A=x,B=y,C=x+w-1,Ids=new[]{y+h-1}});
                        view.Highlight(x,y,w,h,err==null?Mint:Salmon);
                        Plate(R(225,ui.H-167,X-430,58));
                        Text(R(230,ui.H-167,X-440,58),err??("방벽 "+w*h+"칸   /   "+w*h*Cost[11]+" G"),21,err==null?Mint:Salmon);
                    }
                    else
                    {
                        bool ok=Valid(ghost);
                        view.Highlight(ghost.X,ghost.Y,Width(ghost),Height(ghost),ok?Mint:Salmon,Radius(kind));
                        if(move==0&&ok)view.Ghost(ghost);
                    }
                }
                if(DefenseEdit){DefenseDeck();return;}
            }
            else
            {
                foreach(var b in C.Buildings)
                {
                    if(b.Kind==11||b.Kind==12)continue;
                    float x=b.X+(Width(b)-1)*.5f,y=b.Y+(Height(b)-1)*.5f;
                    var p=Screen(x,y);
                    var job=C.Jobs.Find(j=>j.Building==b.Id&&j.End>0);
                    if(tab==Tab.Detail&&selected==b.Id)view.Highlight(b.X,b.Y,Width(b),Height(b),Aqua,Radius(b.Kind));
                    if(p.x<58||p.x>X-77||p.y<155||p.y>ui.H-78)continue;
                    var label=R(p.x-84,p.y-106,168,49);
                    if(tab==Tab.Detail&&selected==b.Id)continue;
                    if(Vector2.Distance(p,ui.pointer)<75||label.Contains(ui.pointer))
                    {
                        Btn(label,Buildings[b.Kind]+"   Lv."+b.Level,()=>Focus(b),1,20);
                    }
                    else if(tab==Tab.Home&&b.Kind<=4)
                    {
                        var chip=R(p.x-29-(b.Kind==0?67:0),p.y-(b.Kind==0?174:107),58,55);
                        if(chip.y<80)continue;
                        if(b.Kind==0)Crest(chip,Me.Emblem);
                        else
                        {
                            Plate(chip);
                            Icon(b.Kind switch{1=>Glyph.Helmet,2=>Glyph.Gear,3=>Glyph.Port,_=>Glyph.Jet},R(chip.x+7,chip.y+6,44,42));
                        }
                        ui.Hit(chip,()=>Focus(b));
                    }
                    if(job!=null&&tab!=Tab.Detail)Bar(p.x-51,p.y+13,102,1-(job.End-Now)/(float)(job.End-job.Start),Mint,8);
                }
            }
            switch(tab)
            {
                case Tab.Home:Home();break;
                case Tab.Detail:Detail();break;
                case Tab.Build:BuildMenu();break;
                case Tab.Army:case Tab.Guard:Army(false);break;
                case Tab.Queue:Queue();break;
                default:Social();break;
            }
        }
        void BuildingCard(Rect r,int k,string small,Action action,bool selected=false)
        {
            Btn(r,"",action,selected?1:0);
            ui.Photo(R(r.x+6,r.y+4,145,r.height-8),view.BuildingPortrait(k));
            Text(R(r.x+155,r.y+5,r.width-166,r.height*.55f),Buildings[k],32,White,true);
            Text(R(r.x+155,r.y+r.height*.54f,r.width-165,r.height*.38f),small,19,selected?Mint:Steel,true);
        }
        void Home()
        {
            Head("용병단 기지",Countries[C.Seat/32]+"   ·   지휘소 Lv."+C.Level(0));
            for(int i=0;i<4;i++)
            {
                int k=i+1;var b=C.Buildings.Find(x=>x.Kind==k);
                var j=b==null?null:C.Jobs.Find(z=>z.Building==b.Id&&z.End>0);
                string need=WarRules.Requirement(W,C,k,1);
                string sub=b==null?need??("건설   "+Cost[k].ToString("N0")+" G"):j==null?"Lv."+b.Level+"    생산  /  증축":(j.Build?"공사":Units[j.Kind])+"   "+Clock(j.End-Now);
                if(j is {RefillColumn:>0})sub=$"{j.RefillColumn}부대 보충   {Units[j.Kind]}   "+Clock(j.End-Now);
                BuildingCard(FacilityRect(k),k,sub,()=>{
                    if(b!=null)Focus(b);else if(need!=null)Tell(need);else Prepare(k);
                },j!=null||k==1&&C.Trained<6||k==2&&C.Stage>=2&&b==null);
            }
            var job=C.Jobs.Find(j=>j.End>0);
            Btn(R(X+9,573,397,82),"",()=>Change(Tab.Queue),4);
            if(job==null)Text(R(X+15,581,383,65),"생산 · 건설 대기열    ›",23,Steel);
            else
            {
                ui.Photo(R(X+12,576,111,74),job.Build?view.BuildingPortrait(job.Kind):view.Portrait(job.Kind));
                string title=job.RefillColumn>0?$"{job.RefillColumn}부대 보충":job.Build?Buildings[job.Kind]:Units[job.Kind];
                Text(R(X+120,578,266,41),title+"   "+Clock(job.End-Now)+"    ›",25);
                Bar(X+128,625,245,1-(job.End-Now)/(float)(job.End-job.Start),Aqua,15);
            }
            Btn(R(X+9,667,129,63),"방어 배치",()=>Prepare(13),5,20);
            Btn(R(X+143,667,129,63),"자동 방어",()=>homeRaidOpen=true,C.AutoHomeSupport||C.AutoRecallMask()!=0?1:0,20);
            Btn(R(X+277,667,129,63),"건물 관리",()=>Focus(C.Buildings[0]),0,20);
            bool ready=C.Level(1)>0;
            bool shortFoot=WarRules.Relief(C)>0;
            int readyCount=C.Units.Count(AvailableUnit);
            string hint=!ready?"병영을 건설하세요. 첫 공사 15초":C.Trained<6?"병영에서 보병 6개 분대를 모집하세요.":shortFoot?"후방 지원을 통해 보병을 다시 모집하세요.":C.Stage==0?"보병 4개 분대를 편성해 첫 보급로를 지키세요.":C.Stage==1?"풍차 초소에 보병을 보내 깃발을 확보하세요.":C.Level(2)<1?"군수공장을 건설해 전차를 생산하세요.":WarText.Report(C.Log)??"드래그로 카메라 이동   ·   휠로 확대";
            if(!walking&&(C.Level(2)<1||shortFoot||!string.IsNullOrEmpty(C.Log)))
            {Plate(R(197,ui.H-145,X-225,52),4);Text(R(206,ui.H-145,X-243,52),hint,21,Amber);}
            if(!C.Buildings.Exists(b=>b.Kind==1))Main("병영 건설",()=>Prepare(1));
            else if(shortFoot)Main("후방 지원",()=>Choose(11),1);
            else if(C.Trained<6)Main(ready?"보병 모집":"공사 확인",()=>Focus(C.Buildings.Find(b=>b.Kind==1)??C.Buildings[0]));
            else Main("부대 편성",()=>{
                if(readyCount==0){Tell("출진 중인 부대와 수비대, 정비 중인 병력을 확인하세요.");return;}
                mission=C.Stage>=2&&C.Level(2)==0?1:Math.Min(2,C.Stage);
                site=target=-1;squad.Clear();AutoPick();Change(Tab.Dispatch);
            });
        }
        static readonly int[] Defenses={11,13,14,15,9,12,16};
        List<Vector2>[] attackRoutes;
        void PreviewAssault()
        {
            if(attackRoutes!=null){attackRoutes=null;return;}
            // Use a private raid against completed buildings. It runs the real
            // pathfinder, power and guard rules without creating a sortie.
            var sample=new WarRun{Mission=9,Practice=true};
            for(int i=0;i<4;i++)sample.Squad.Add(new WarUnit{Id=i+1,Kind=i is 0 or 3?0:1,Slot=i*4+3});
            var sim=WarCombat.Start(sample,C.Buildings.Select(b=>b.Copy()).ToList(),
                C.Units.Where(u=>u.Guard&&u.Ready<=Now).Select(u=>u.Copy()).ToList());
            attackRoutes=new List<Vector2>[4];
            for(int i=0;i<4;i++)attackRoutes[i]=new List<Vector2>();
            for(int tick=0;tick<30*WarCombat.Hz&&!sim.Done;tick++)
            {
                if(tick%5==0)
                {
                    foreach(var a in sim.Actors)
                    {
                        if(!a.Alive||a.Enemy||a.UnitId<1||a.UnitId>4)continue;
                        var trail=attackRoutes[a.UnitId-1];
                        var p=new Vector2(a.X,a.Y);
                        if(trail.Count==0||(p-trail[trail.Count-1]).sqrMagnitude>.12f)trail.Add(p);
                    }
                }
                sim.Step();
            }
        }
        void DefenseDeck()
        {
            float y=ui.H-126,w=(ui.W-276)/Defenses.Length;
            Plate(R(-14,y-7,ui.W+28,148),4);
            ui.Hit(R(0,y-7,ui.W,133),()=>{});
            for(int i=0;i<Defenses.Length;i++)
            {
                int k=Defenses[i];
                float x=6+i*w;
                Btn(R(x,y,w-3,116),"",()=>kind=k,kind==k?1:0);
                ui.Photo(R(x+8,y+14,w*.55f,83),view.BuildingPortrait(k));
                Text(R(x+w*.5f,y+14,w*.46f,52),Buildings[k],24);
                Text(R(x+w*.5f,y+65,w*.46f,31),Cost[k]+" G",17,Amber);
            }
            Btn(R(ui.W-264,y,254,116),"배치 저장",()=>{if(Send("saveplan")){Tell("기지 배치도를 저장했습니다.");Change(Tab.Home);}},2,37);
            Btn(R(ui.W-256,12,240,62),"방어 모의전",TestRaid,0,25);
            Btn(R(ui.W-463,12,198,62),"시설 목록",()=>Change(Tab.Build),0,23);
            Btn(R(ui.W-696,12,224,62),attackRoutes==null?"     공격 경로":"     경로 닫기",PreviewAssault,attackRoutes==null?0:1,24);
            Icon(Glyph.Route,R(ui.W-681,21,48,43));
            if(attackRoutes!=null)
            {
                foreach(var trail in attackRoutes)view.AssaultRoute(trail);
                Plate(R(ui.W-539,85,519,50),4);
                Text(R(ui.W-533,85,506,50),"완공 시설 기준   ·   보병 2, 전차 2의 첫 30초 모의 경로",18,Amber);
            }
            string need=WarRules.Requirement(W,C,kind,1);
            if(need!=null)
            {
                Plate(R(ui.W*.5f-218,y-70,436,56),4);
                Text(R(ui.W*.5f-212,y-70,424,56),need,21,Salmon);
            }
        }
        void BuildMenu()
        {
            if(kind>=0)
            {
                Head(move>0?"건물 이동":"시설 건설",move==0&&kind==11?"가로 또는 세로로 끌어 연속 배치하세요.":"빈 부지를 클릭해 배치하세요.");
                ui.Photo(R(X+40,150,331,228),view.BuildingPortrait(kind));
                Text(R(X+12,385,390,56),Buildings[kind],34);
                Text(R(X+19,449,378,60),Uses[kind],20,Mint,false,true);
                Text(R(X+12,515,390,48),move>0?"무료 재배치":Cost[kind].ToString("N0")+" G    /    "+Clock(1000L*WarRules.BuildTime(W,C,kind,1)),26,Amber);
                Text(R(X+12,565,390,48),kind==3||kind==16?"북쪽 해안에 자동으로 정렬됩니다.":"초록색 부지에 건설할 수 있습니다.",19,Steel);
                Btn(R(X+10,650,194,75),"회전   R",()=>turn=(turn+1)%4);
                Btn(R(X+210,650,192,75),"취소",()=>Change(Tab.Build));
                Main("추천 위치 배치",()=>Construct(Suggest()));return;
            }
            Head("건설 · 방어 시설","건설반 1개    /    대기 3건");
            Paging(16,6,705);
            for(int i=0;i<6;i++)
            {
                int k=1+6*page+i;if(k>=17)break;
                string need=WarRules.Requirement(W,C,k,1);
                var existing=C.Buildings.Find(b=>b.Kind==k);
                BuildingCard(R(X+9,130+94*i,397,87),k,need!=null&&existing!=null?"건물 선택  ›":need??(Cost[k]+" G    "+Clock(WarRules.BuildTime(W,C,k,1)*1000L)),()=>{
                    if(need==null)Prepare(k);else if(existing!=null)Focus(existing);else Tell(need);
                });
            }
            Main("배치 저장",()=>{if(Send("saveplan"))Tell("기지 배치도를 저장했습니다.");});
        }
        void Detail()
        {
            var b=Selected;if(b==null){Change(Tab.Home);return;}
            int k=b.Kind,next=b.Level+1;
            var job=C.Jobs.Find(x=>x.Build&&x.Building==b.Id);
            int unlock=-1;
            for(int i=0;i<Facility.Length;i++)if(Facility[i]==k&&Level(i)==next){unlock=i;break;}
            bool showcase=unlock>=0&&next==3;
            Head(Buildings[k],showcase?null:b.Level==3?"최고 레벨  ·  Lv.3":"Lv."+b.Level+"     ▶     Lv."+next);
            if(showcase)
            {
                Plate(R(X+9,92,396,62));
                Text(R(X+24,92,126,61),"Lv."+b.Level,34);
                Text(R(X+151,92,104,61),"→",39);
                Text(R(X+254,92,124,61),"Lv."+next,34,Mint);
                Plate(R(X+10,160,394,217),1);
                ui.Photo(R(X+40,164,336,174),view.Portrait(unlock));
                Plate(R(X+16,166,116,42),1);
                Text(R(X+16,166,116,42),"신규 병종",20,Aqua);
                Text(R(X+10,329,394,47),Units[unlock],29);
                Info(R(X+10,383,394,50),Glyph.Fort,"내구도",WarCombat.Durability(k,b.Level).ToString("N0")+" → "+WarCombat.Durability(k,next).ToString("N0"),Mint);
                Info(R(X+10,435,394,50),Glyph.Time,"공사 시간",Clock(WarRules.BuildTime(W,C,k,next)*1000L));
                Plate(R(X+10,487,394,50));ui.Panel(R(X+20,491,44,42),Skin.Coin);
                Text(R(X+71,487,136,50),"증축 비용",25,White,true);
                ui.Label(R(X+181,487,201,50),Price(k,next).ToString("N0")+" G",28,Amber,TextAnchor.MiddleRight);
            }
            else if(unlock>=0&&next>1)
            {
                Plate(R(X+10,124,394,171),1);
                ui.Photo(R(X+84,125,247,140),view.Portrait(unlock));
                Text(R(X+20,248,375,42),"신규 병종    "+Units[unlock],22,Amber);
            }
            else ui.Photo(R(X+44,119,325,177),view.BuildingPortrait(k));
            if(!showcase)
            {
                Text(R(X+15,295,387,40),Uses[k],19,Mint,false,true);
                Text(R(X+14,338,390,36),"내구도    "+(b.Level>0?WarCombat.Durability(k,b.Level):0)+(next<=3?"     ›     "+WarCombat.Durability(k,next):""),21);
            }
            int row=0;
            string tip=null;
            if(k>=1&&k<=4)
            {
                float width=396f/Facility.Count(f=>f==k);
                for(int u=0;u<16;u++)if(Facility[u]==k)
                {
                    int unit=u;int l=Level(unit);bool ready=l<=b.Level;
                    int count=k==1&&unit==0?Math.Max(1,6-C.Trained-C.Jobs.Count(j=>!j.Build&&j.Kind==0)):1;
                    if(unit==0)count=Math.Max(1,Math.Min(Math.Min(count,C.Capacity-C.Count),(C.Gold+C.Tickets)/Prices[0]));
                    var rect=showcase?R(X+10+row*width,546,width-3,112):R(X+10,380+row*56,394,53);row++;
                    if(unit==0&&ready)walkRecruit=rect;
                    Btn(rect,"",()=>{if(!ready){Tell("Lv."+l+" 시설에서 생산할 수 있습니다.");return;}
                        if(Send("train",unit,count)){sound?.Purchase();Change(Tab.Queue);}},ready?1:0);
                    int paid=Prices[u]*count-(unit==0?Math.Min(C.Tickets,Prices[u]*count):0);
                    if(showcase)
                    {
                        ui.Photo(R(rect.x+4,549,rect.width-8,55),view.Portrait(u),ready?1:.55f);
                        Text(R(rect.x+3,601,rect.width-6,26),Units[u],17,ready?White:Grey);
                        Text(R(rect.x+3,625,rect.width-6,25),ready?paid+" G":"Lv."+l,16,ready?Amber:Steel);
                        if(rect.Contains(ui.pointer))tip=ready?Units[u]+(count>1?" ×"+count:"")+"   "+paid+" G   "+Clock(WarRules.TrainTime(W,C,u)*count*1000L):"Lv."+l+" 해금   ·   "+Units[u];
                        continue;
                    }
                    ui.Photo(R(rect.x+7,rect.y,78,52),view.Portrait(unit));
                    Text(R(rect.x+88,rect.y,133,52),WarText.Display(Units[u])+(count>1?" ×"+count:""),19,ready?White:Grey,true);
                    Text(R(rect.x+218,rect.y,163,52),ready?(paid+" G   "+Clock(WarRules.TrainTime(W,C,u)*count*1000L)):"Lv."+l+" 해금",18,ready?Amber:Steel);
                }
            }
            else
            {
                Btn(R(X+14,392,386,66),"수비대 편성",()=>Change(Tab.Guard));
                Btn(R(X+14,466,386,66),k>=13?"전력 우선순위 1위로":"방어 모의전",()=>{
                    if(k>=13)Send("priority",b.Id);else TestRaid();
                });
                Btn(R(X+14,540,386,66),"저장 배치 불러오기",()=>Send("loadplan"));
            }
            Btn(R(X+11,670,190,57),"건물 이동",()=>Prepare(k,b.Id));
            Btn(R(X+210,670,194,57),"대기열",()=>Change(Tab.Queue));
            if(job!=null)
            {
                Text(R(X+12,735,388,33),job.End>0?"완공까지 "+Clock(job.End-Now):"건설 대기 중",19,Mint);
                Main("공사 취소",()=>Cancel(job),3);
            }
            else if(next<=3)
            {
                string need=WarRules.Requirement(W,C,k,next);
                Text(R(X+9,733,396,35),tip??need??(showcase?"생산할 병종을 선택하거나 시설을 증축하세요.":Price(k,next)+" G   /   "+Clock(WarRules.BuildTime(W,C,k,next)*1000L)),18,need!=null?Amber:Steel);
                Main("업그레이드",()=>{if(Send("upgrade",b.Id))sound?.Purchase();});
            }
            else Main("기지로",()=>{Change(Tab.Home);view.Frame(11.5f,10);});
        }
        void Cancel(WarJob job)
        {
            if(job.RefillColumn>0)
            {
                int slot=job.RefillColumn-1;
                if(C.RunAt(slot) is {WaitingRefill:true} run&&run.RefillJobIds.Contains(job.Id))
                    CancelRefill(slot,run.RefillJobIds[0]);
                return;
            }
            Ask("예약을 취소할까요?\n"+job.Price+" G"+(job.Ticket>0?" · 모집권 "+job.Ticket+" G":"")+" 반환",()=>Send("cancel",job.Id));
        }

        void CancelRefill(int slot,int order)
        {
            Ask($"{slot+1}부대의 재출진을 취소할까요?\n이 부대의 미완료 보충 생산을 모두 취소하고\n비용을 돌려받습니다.\n완성된 병력은 기지에 남습니다.",
                ()=>Send("recall",text:"refill:"+order,source:slot));
        }
        void Queue()
        {
            Head("생산 · 공사","취소하면 지불한 비용이 반환됩니다.");
            var list=C.Jobs.OrderBy(j=>j.End==0).ToList();
            if(list.Count==0)Text(R(X+15,240,386,247),"모든 작업이 완료되었습니다.",23,Mint);
            Paging(list.Count,7,704);
            for(int i=0;i<7&&page*7+i<list.Count;i++)
            {
                var j=list[page*7+i];var r=R(X+9,128+i*81,396,76);
                Btn(r,"",()=>Cancel(j),j.RefillColumn>0?1:0);
                ui.Photo(R(r.x+4,r.y+3,82,65),j.Build?view.BuildingPortrait(j.Kind):view.Portrait(j.Kind));
                if(j.RefillColumn>0)
                {
                    ui.Fill(R(r.x+10,r.y+10,4,54),WarView.ColumnTint(j.RefillColumn-1));
                    Text(R(r.x+90,r.y+2,162,29),Units[j.Kind],19,White,true);
                    Text(R(r.x+90,r.y+30,162,25),$"{j.RefillColumn}부대 자동 보충",16,Mint,true);
                }
                else Text(R(r.x+90,r.y+2,162,54),j.Build?Buildings[j.Kind]+" Lv."+j.Level:Units[j.Kind],19,White,true);
                Text(R(r.x+250,r.y+2,134,54),(j.End>0?Clock(j.End-Now):j.Remaining>0?"일시 정지":"예약")+"   ×",19,Amber);
                if(j.End>0)Bar(r.x+88,r.y+57,285,1-(j.End-Now)/(float)(j.End-j.Start),Aqua,7);
            }
            if(C.Trained>=4&&C.Stage<2)Main("첫 작전 준비",()=>{mission=C.Stage;site=target=-1;AutoPick();Change(Tab.Dispatch);});
            else Main("기지로",()=>{Change(Tab.Home);view.Frame(11.5f,10);});
        }

        void TestRaid(){site=target=-1;mission=9;AutoPick();Change(Tab.Dispatch);}
        void Army(bool dispatch)
        {
            bool guard=tab==Tab.Guard;
            Head(dispatch?GameText.F($"{column+1}부대 편성"):guard?"수비대 편성":"기지 병력",dispatch?GameText.T(Operation(mission,site))+"   ·   "+squad.Count+" / 8":
                "수비대 "+C.Units.Count(u=>u.Guard)+" / "+C.Level(0)+"   ·   병력 "+C.Count+" / "+C.Capacity);
            Paging(C.Units.Count,7,645);
            for(int i=0;i<7&&i+7*page<C.Units.Count;i++)
            {
                var u=C.Units[i+7*page];
                var r=R(X+11,125+i*74,392,70);
                bool marked=dispatch?squad.Contains(u.Id):u.Guard;
                int away=UnitColumn(u.Id);
                string state=away>=0?$"{away+1}부대":u.Ready>Now?Clock(u.Ready-Now):u.Guard?"수비대":marked?"파견":"준비";
                Btn(r,"",away>=0?null:()=>{
                    if(!dispatch){Send("guard",u.Id);return;}
                    if(squad.Remove(u.Id))return;
                    if(u.Ready>Now||u.Guard){Tell("정비를 마친 대기 병력을 선택하세요.");return;}
                    if(squad.Count<8){squad.Add(u.Id);Reply(u.Kind,"Select");}
                    else Tell("원정대는 최대 8개입니다.");
                },marked?1:0);
                ui.Photo(R(r.x+9,r.y,90,69),view.Portrait(u.Kind));
                Text(R(r.x+101,r.y+5,182,33),Units[u.Kind]+"  "+(u.Id%100000).ToString("00"),20,White,true);
                Text(R(r.x+101,r.y+34,176,28),(u.XP>=10?"정예":u.XP>=3?"숙련":"신병")+"  ·  생환 "+u.XP,16,Grey,true);
                Text(R(r.x+286,r.y,98,70),state,19,away>=0?Amber:marked?Mint:Steel);
            }
            if(C.Units.Count==0)Text(R(X+14,260,385,80),"병영에서 보병을 모집하세요.",24,White);
            if(dispatch)
            {
                Btn(AutoPickRect,"추천 편성",AutoPick);
                Btn(R(X+210,700,192,57),"선택 해제",()=>squad.Clear());
                Main("작전 지도",()=>{preview=null;Change(Tab.Map);});
            }
            else
            {
                Btn(R(X+10,700,190,57),"방어 모의전",TestRaid);
                Btn(R(X+210,700,192,57),"배치 저장",()=>{if(Send("saveplan"))Tell("현재 기지 배치를 저장했습니다.");});
                Main("원정대 편성",()=>{mission=Math.Min(2,C.Stage);site=target=-1;AutoPick();Change(Tab.Dispatch);});
            }
        }
    }
}
