using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    sealed partial class WarScreen
    {
        const int Slots=WarCompany.ColumnCount;
        readonly (long Start,long End,WarRun Formation,bool Half)[] deployments=new (long,long,WarRun,bool)[Slots];

        static bool OnField(Tab next)=>next is Tab.Map or Tab.Intel or Tab.Dispatch or Tab.Scout or Tab.Players;
        bool AvailableUnit(WarUnit u)=>!u.Guard&&u.Ready<=Now&&u.Health>0&&!WarRules.Away(C,u.Id);
        int UnitColumn(int id)
        {
            for(int i=0;i<Slots;i++)
            {
                if(C.RunAt(i) is not {Phase:<4} r)continue;
                foreach(var u in r.Squad)if(u.Id==id)return i;
                if(r.WaitingRefill&&(r.RefillJobIds.Contains(id)||r.RefillReserveIds?.Contains(id)==true))return i;
                if(r.AidDetour&&C.SuspendedAt(i) is {} paused)
                    foreach(var u in paused.Squad)if(u.Id==id)return i;
            }
            return -1;
        }

        bool AnyDeployment()
        {
            if(C!=null)for(int i=0;i<Slots;i++)if(C.RunAt(i) is {Phase:1 or 2})return true;
            return false;
        }
        bool AnyAid()
        {
            for(int i=0;i<Slots;i++)
                if(C.RunAt(i) is {AidStart:>0,Phase:0 or 2} r&&!WarRules.PreparingCall(W,r))return true;
            return false;
        }
        void ResetColumns()
        {
            homeRaid=null;
            homeRaidOpen=false;
            Array.Clear(deployments,0,Slots);
            Array.Clear(ownEstimates,0,Slots);
            chartOnly=baseOnly=false;
            column=0;
            CloseCalls();
            CloseAid();
            diversionEstimates.Clear();
        }

        void RestoreDraft(WarRun r)
        {
            var saved=deployments[column];
            formation=Draft(r);half=false;picked=0;undo.Clear();
            walkPlaced=walkCard=false;
            if(saved.Start!=r.Start||saved.End!=r.End||saved.Formation==null||
                saved.Formation.Mission!=formation.Mission||saved.Formation.Squad.Count!=r.Squad.Count)return;
            for(int i=0;i<r.Squad.Count;i++)if(r.Squad[i].Id!=saved.Formation.Squad[i].Id)return;
            formation.Squad=saved.Formation.Squad;
            half=saved.Half;
        }

        void OpenCompany()
        {
            int next=column;
            for(int i=0;i<Slots;i++)if(C.RunAt(i)==null){next=i;break;}
            SelectColumn(next);
            // With every slot deployed the base can still train and build.
            baseOnly=C.RunAt(next)!=null;
            oldPhase=-1;
            Change(Tab.Home);
        }

        void SelectColumn(int slot,bool map=false)
        {
            if(C==null||slot<0||slot>=Slots)return;
            if(oldPhase==1&&Run is {Phase:1} r&&formation!=null)
                deployments[column]=(r.Start,r.End,formation,half);
            CloseAid();
            baseOnly=false;
            column=slot;
            chartOnly=map&&Run is {Phase:1 or 2 or 4};
            oldPhase=Run==null?-1:-2;
            formation=preview=playback=null;
            Array.Clear(ownEstimates,0,Slots);
            button=confirm=null;pressed=addingStop=false;dragUnit=-1;
            squad.Clear();via.Clear();diversionEstimates.Clear();
            site=target=-1;mission=Math.Min(2,C.Stage);
            Change(Tab.Map);
            view.RefocusColumn();
        }

        static string ColumnState(WarRun r)=>r==null?"대기":r.Phase switch
        {
            0=>r.WaitingForNpc?"합류 대기":r.Redeployed?"재출진":r.CallId>0?(r.AidDefender?"방어 출진":"합동 출진"):r.AidStart>0?"지원 출동":r.Joint?"합동 출진":"이동 중",
            1=>r.WaitingAssault?"합류 대기":r.Ready?"대기 중":r.Joint?"선발 배치":"배치 필요",
            2=>r.CallId>0?(r.AidDefender?"방어 중":"합동 공격"):r.AidStart>0?"지원 중":r.ContactWith>0?"조우전":r.JoinedAssault?"합류 완료":r.Joint?"선발 전투":"전투 중",
            3=>r.WaitingRefill?"보충 생산":r.HomeFighting?"방어 중":r.HomeWaiting?"방어 대기":r.HomeCallId>0?"방어 복귀":r.AidDetour?"임무 복귀":"귀환 중",
            _=>"결과 확인"
        };

        void ColumnBar()
        {
            if(current==0)
            {
                bool deployed=false;
                for(int i=0;i<Slots;i++)deployed|=C.RunAt(i)!=null;
                if(!deployed)return;
            }
            float top=current==1?208:current==3?128:164;
            if(current==1&&(homeRaid!=null||Run==null&&HomeAlert))top+=56;
            if(current==2)
            {
                // Leave the entire deployment grid free for dragging.
                Btn(R(16,88,193,50),$"{column+1}부대  ·  작전 지도",()=>SelectColumn(column,true),1,19);
                if(!Run.Encounter)
                {
                    AssaultShortcut(144);
                    NpcAssaultPanel(202);
                }
                return;
            }
            for(int i=0;i<Slots;i++)
            {
                int slot=i;
                var r=C.RunAt(i);
                bool active=i==column&&current!=0&&observed==null;
                var box=R(16,top+i*68,192,64);
                bool encounter=r is {Phase:2,ContactWith:>0};
                var color=encounter||r?.WaitingRefill==true?Amber:r?.Phase is 1 or 4?Mint:r==null?Steel:Aqua;
                Btn(box,"",()=>{
                    if(active&&current==1&&r==null)return;
                    SelectParty(r);
                    if(active&&current==1&&Run is {Phase:0 or 3} move)
                    {ShowRegion(move.X,move.Y);return;}
                    SelectColumn(slot);
                },active?1:encounter?3:4);
                ui.Fill(R(box.x+10,box.y+13,4,38),WarView.ColumnTint(i));
                Text(R(box.x+19,box.y+5,68,29),$"{i+1}부대",20,White,true);
                Text(R(box.x+86,box.y+6,98,27),ColumnState(r),17,color);
                string detail=r==null?(active?"임무 선택":"새 부대 편성  ›"):
                    r.WaitingRefill?"재출진  "+Clock(r.End-Now):
                    RecalledHome(r)?(r.Phase!=3?"복귀 예약":r.ResumeAfterDefense?"방어 후 재출진":"내 기지 방어"):
                    r.AidOwn?$"{r.AidColumn+1}부대 지원":r.AidStart>0?AidTitle(r):
                    r.Joint&&r.Phase<3&&r.ContactWith==0?AssaultDetail(r):Operation(r.Mission,r.Site);
                Text(R(box.x+19,box.y+32,164,25),detail,16,Steel,true);
            }
            if(current==0||Run==null)return;
            float y=top+Slots*68;
            if(current==1)Btn(R(16,y,192,50),"기지 관리",OpenCompany,0,19);
            else Btn(R(16,y,192,50),"작전 지도",()=>SelectColumn(column,true),1,19);
            if((current==1||current==3)&&observed==null&&Run.ContactWith==0)AssaultShortcut(y+56);
            if(current==1&&observed==null&&Run.ContactWith==0)NpcAssaultPanel(y+112);
        }

        void ColumnMap(WarRun r)
        {
            if(r.Path.Count!=0)MapMarks(r);else ZoomControls();
            if(r.Phase==1&&r.WaitingAssault){WaitingPanel(r);return;}
            Head($"{column+1}부대  ·  "+ColumnState(r),r.AidStart>0?AidTitle(r):Operation(r.Mission,r.Site));
            int kind=r.Squad.Count>0?r.Squad[0].Kind:0;
            ui.Photo(R(X+49,144,320,215),view.Portrait(kind));
            Text(R(X+12,374,390,65),$"파견 병력   {r.Squad.Count}기",27,Mint);
            string message=r.Phase==1?"부대의 진형을 결정하세요.":r.Phase==4?"귀환 보고서가 도착했습니다.":
                r.ContactWith>0?"조우전이 진행 중입니다.\n전장에서 다른 부대를 보낼 수 있습니다.":"자동 전투가 진행 중입니다.";
            Text(R(X+14,448,385,99),message,20,Steel,false,true);
            Btn(R(X+12,601,388,65),"부대 위치",()=>ShowRegion(r.ContactFleet?r.FleetX:r.X,r.ContactFleet?r.FleetY:r.Y),1);
            Btn(R(X+12,677,388,65),"기지 관리",OpenCompany);
            Main(r.Phase==1?"전술 배치":r.Phase==4?"결과 확인":"전투 보기",()=>{
                // Opening a fight manually should resume this same pin when it ends.
                if(followingColumn&&Run?.Phase==2){chartOnly=false;lastTick=Run.Battle?.Ticks??0;}
                else SelectColumn(column);
            });
        }

        void ColumnRadar(float top)
        {
            for(int i=0;i<Slots;i++)
            {
                if(i==column||C.RunAt(i) is not {Phase:<4} r||r.WaitingRefill)continue;
                var p=current==1?view.MapColumn(i)??r:r;
                void Mark(float x,float y)
                {
                    ui.Panel(R(18+x*RadarScale,top+2+y*RadarScale,10,10),Skin.Disc,Deep);
                    ui.Panel(R(19.5f+x*RadarScale,top+3.5f+y*RadarScale,7,7),Skin.Disc,WarView.ColumnTint(i));
                }
                Mark(p.X,p.Y);
                if(p.Fleet is {Count:>0})Mark(p.FleetX,p.FleetY);
            }
        }

        void PinColumn(int slot,bool fleet)
        {
            if(C?.RunAt(slot) is not {Phase:<4}||addingStop||trackingRelief>=0)return;
            // Selecting another company from the chart must not implicitly
            // open its deployment screen or interrupt an ongoing battle.
            if(slot!=column||observed!=null||baseOnly)
            {
                // A single click pins the card, keeping the second click on
                // the same map position even when switching the active slot.
                var chart=(view.MapFocus,view.MapZoom);
                SelectColumn(slot,true);
                view.ResumeChart=chart;
            }
            PinMarch(fleet?MarchPin.Fleet:MarchPin.Main);
            SelectParty(view.MapColumn(slot)??C.RunAt(slot),fleet);
        }

        Rect routeLabel,routeLegend;
        readonly List<(Vector2 From,Vector2 To)> columnLines=new();
        readonly Rect[] columnLabels=new Rect[Slots];
        readonly Vector2[] columnAnchors=new Vector2[Slots];
        readonly bool[] columnFleet=new bool[Slots];
        readonly string[] columnGoals=new string[Slots];

        bool OnChart(Vector2 p)=>p.x>=0&&p.x<X-8&&p.y>=76&&p.y<ui.H-(Run==null?70:0);

        bool LabelFits(Rect tag)
        {
            tag=R(tag.x-3,tag.y-3,tag.width+6,tag.height+6);
            if(tag.y<80||tag.yMax>ui.H-147||tag.Overlaps(routeLabel)||ui.WarControlOverlaps(tag))return false;
            float radius=view.MapIconPixels*1.2f;
            for(int i=0;i<Slots;i++)
            {
                if(tag.Overlaps(columnLabels[i]))return false;
                var p=columnAnchors[i];
                if(OnChart(p)&&tag.Overlaps(R(p.x-radius,p.y-radius,2*radius,2*radius)))return false;
            }
            return true;
        }

        // Keep the plates clear of the routes even before hover, so the
        // hovered plate never jumps away from the mouse to reveal its line.
        void LabelRoute(List<WarPoint> path)
        {
            if(path==null||path.Count<2)return;
            var from=Screen(path[0].X,path[0].Y);
            for(int i=1;i<path.Count;i++)
            {
                var to=Screen(path[i].X,path[i].Y);
                if(from!=to)columnLines.Add((from,to));
                from=to;
            }
        }

        bool CoversMarch(Rect tag)
        {
            var area=new Bounds(tag.center,new Vector3(tag.width+16,tag.height+16,1));
            foreach(var (from,to) in columnLines)
            {
                var span=to-from;
                if(area.IntersectRay(new Ray(from,span),out float hit)&&hit<=span.magnitude)return true;
            }
            return false;
        }

        Rect PlaceColumnLabel(Vector2 p,float width,float height)
        {
            float gap=view.MapIconPixels*1.2f+12;
            Rect fallback=default;
            // Keep the pointer under the plate where possible. Try the free
            // space above the unit before flipping a label below the marker.
            for(int side=0;side<2;side++)
            for(int offset=0;offset<=5;offset++)
            {
                float shift=offset switch{1=>.36f,2=>-.36f,3=>.78f,4=>-.78f,_=>0};
                // Clear the column list if a group is moving along the left edge.
                float x=Mathf.Clamp(p.x+width*(shift-.5f),offset==5?216:8,X-width-14);
                for(int row=0;row<=Slots;row++)
                {
                    float distance=gap+row*(height+5);
                    var tag=R(x,side==0?p.y-distance-height:p.y+distance,width,height);
                    if(!LabelFits(tag))continue;
                    if(!CoversMarch(tag))return tag;
                    if(fallback.width==0)fallback=tag;
                }
            }
            return fallback;
        }

        void ColumnLabels()
        {
            bool passive=addingStop||trackingRelief>=0;
            columnLines.Clear();
            for(int i=0;i<Slots;i++)
            {
                columnLabels[i]=default;
                columnAnchors[i]=default;
                columnGoals[i]=null;
                var r=view.MapColumn(i);
                if(r==null)continue;
                LabelRoute(r.Path);
                LabelRoute(r.Fleet);
                columnFleet[i]=r.ContactFleet;
                var p=Screen(r.ContactFleet?r.FleetX:r.X,r.ContactFleet?r.FleetY:r.Y);
                if(!OnChart(p)&&r.Fleet is {Count:>1}&&WarView.TravelKind(r,WarLeg.Fleet)>=0)
                {
                    p=Screen(r.FleetX,r.FleetY);
                    columnFleet[i]=true;
                }
                if(!OnChart(p))continue;
                bool moving=r.Phase is (0 or 3)&&!r.WaitingForNpc;
                if(!moving&&(passive||observed!=null||routeLabel.width>0&&Run is {AidOwn:true,Phase:0} aid&&aid.AidColumn==i))continue;
                columnAnchors[i]=p;
                if(moving)columnGoals[i]=RouteDestination(r);
            }

            // Draw the leaders underneath every plate, including the selected one.
            for(int n=0;n<Slots;n++)
            {
                int i=(column+n)%Slots;
                var p=columnAnchors[i];
                if(!OnChart(p))continue;
                var goal=columnGoals[i];
                // Changing the selected slot changes the layout priority. Keep
                // the clicked plate in place until the double-click expires.
                var tag=i==column&&AwaitingMarchClick&&clickedLabel.width>0&&LabelFits(clickedLabel)?clickedLabel:
                    goal==null?PlaceColumnLabel(p,86,36):
                    PlaceColumnLabel(p,174+Mathf.Clamp(goal.Length*16,54,260),48);
                if(tag.width==0)continue;
                columnLabels[i]=tag;
                var tint=WarView.ColumnTint(i);
                bool above=tag.yMax<=p.y;
                float y=above?tag.yMax-2:tag.y+2;
                float end=p.y+(above?-1:1)*view.MapIconPixels*1.2f;
                float x=Mathf.Clamp(p.x,tag.x+14,tag.xMax-14);
                ui.Fill(R(Mathf.Min(p.x,x),y-1,Mathf.Abs(x-p.x),2),tint);
                ui.Fill(R(p.x-1,Mathf.Min(y,end),2,Mathf.Abs(end-y)),tint);
                ui.Panel(R(p.x-3,end-3,6,6),Skin.Disc,tint);
            }
            for(int i=0;i<Slots;i++)
            {
                var tag=columnLabels[i];
                if(tag.width==0)continue;
                int slot=i;
                bool fleet=columnFleet[i];
                var tint=WarView.ColumnTint(i);
                var goal=columnGoals[i];
                if(goal==null)
                {
                    Btn(tag,$"{i+1}부대",()=>ClickMarch(ui.pointer,slot,fleet,null),i==column?1:4,17,tint);
                    continue;
                }
                var r=view.MapColumn(i);
                if(!passive)ui.Hit(tag,()=>ClickMarch(ui.pointer,slot,fleet,null));
                Plate(tag,i==column||!passive&&tag.Contains(ui.pointer)?1:4);
                Text(R(tag.x+9,tag.y+3,49,34),$"{i+1}부대",17,tint);
                Text(R(tag.x+57,tag.y+2,15,34),"›",21,Steel);
                Text(R(tag.x+73,tag.y+3,tag.width-173,34),goal,18);
                bool ambush=r.Ambush&&r.Phase==0;
                if(ambush)Text(R(tag.xMax-96,tag.y+3,30,34),"약",17,Salmon);
                else Icon(Glyph.Time,R(tag.xMax-93,tag.y+9,23,23));
                var (left,progress)=MarchTiming(r);
                Text(R(tag.xMax-66,tag.y+3,54,34),Clock(left),19,ambush?Salmon:r.Phase==3?Amber:Mint);
                Bar(tag.x+16,tag.yMax-10,tag.width-32,progress,tint,3);
            }
        }

        void ColumnTooltip(int slot,bool fleet)
        {
            var r=view.MapColumn(slot);
            if(r==null)return;
            Array.Clear(expeditionCounts,0,expeditionCounts.Length);
            foreach(var unit in r.Squad)
                if(unit.Health>0)expeditionCounts[unit.Kind]++;

            bool moving=r.Phase is (0 or 3)&&!r.WaitingForNpc;
            bool ambushed=r.Encounter&&r.Phase is (1 or 2);
            bool paused=r.ContactWith>0||ambushed;
            var color=paused||r.Phase==3?Amber:Mint;
            if(moving||paused)
            {
                view.HighlightMarch(r,fleet,paused,color);
                ExpeditionRouteRadar(color);
            }
            var title=$"{slot+1}부대";
            if(r.Fleet is {Count:>1})title+=fleet?"  ·  함대":"  ·  본대";
            var box=MarchPlate(Me.Nation,WarView.ColumnTint(slot),title,paused?"조우전 · 이동 정지":ColumnState(r),
                color,RouteDestination(r));
            if(moving||paused)
            {
                // The battle clock must not eat into the remaining march.
                // Scripted ambushes have replaced Start/End with deployment times.
                var timing=ambushed?(r.Duration-r.CompletedLeg,r.CompletedLeg/(float)Math.Max(1,r.Duration)):
                    MarchTiming(r,paused?C.SortieAt(slot)?.Start:null);
                MarchTimer(box,timing,paused,color);
            }
            else MarchArrived(box,r.Phase==2?"도착 · 교전 중":"도착 완료",color);
            MarchRoster(box,WarView.ColumnTint(slot),false,r.Phase==2,
                r.Mission==11?"보급품 수송":"생존 병력 없음");
        }
    }
}
