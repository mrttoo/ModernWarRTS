using UnityEngine;
using UnityEngine.InputSystem;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class CoastGame
    {
        const float CommandBar=80,OrdersWidth=378;
        static readonly Color HoldInk=Hex(0x83F58A);
        float OrdersX=>ui.W-OrdersWidth;
        Rect CampaignArea=>briefing?R(Left+16,PanelY+232,956,461):R(0,CommandBar,OrdersX,ui.H-CommandBar);
        void OverviewMap()
        {
            if(view.ShipView)ToggleView();
            view.ZoomMap(.1f,CampaignArea.center,ui);
        }
        static readonly Kind[] Arsenal={
            Kind.Infantry,Kind.Tank,Kind.AA,Kind.Medic,
            Kind.Artillery,Kind.Heli,Kind.Repair,
            Kind.Fighter,Kind.Frigate,Kind.Hybrid,
            Kind.Destroyer,Kind.Rocket,Kind.Escort};
        string Specialty(Kind k)=>k switch
        {
            Kind.Medic=>GameText.F($"{StrategyMatch.SupportRadius}칸 이내 보병에게 이동 후 자동 치료"),
            Kind.Repair when strategy.BaseRepairsEnabled=>GameText.F($"{StrategyMatch.SupportRadius}칸 내 아군 기계 유닛과 기지 자동 수리"),
            Kind.Repair=>GameText.F($"{StrategyMatch.SupportRadius}칸 이내 기계 유닛에 이동 후 자동 수리"),
            Kind.Infantry=>GameText.T("지상전 · 기지 점령"),Kind.Tank=>GameText.T("기갑 돌파 · 지상과 함정 공격"),
            Kind.Artillery=>GameText.T("곡사 포격 · 주변 피해"),Kind.AA=>GameText.T("대공 전용 · 항공기 요격"),
            Kind.Rocket=>GameText.T("장거리 포격 · 주변 피해"),Kind.Hybrid=>GameText.T("지상과 공중 표적 공격"),
            Kind.Destroyer=>GameText.T("전차에 1.6배 피해"),Kind.Heli=>GameText.T("해상과 지상 표적 공격"),
            Kind.Fighter=>GameText.T("공중전 전용 · 항공기 요격"),Kind.Frigate=>GameText.T("함대전 · 해안 포격"),
            _=>GameText.T("함대 방공 · 항공기와 함정 공격")
        };
        Rect StrategyPauseKey=>R(ui.W-169,12,152,54);
        Rect StrategySpeedKey=>R(ui.W-268,12,90,54);
        Rect StrategyRunKey=>R(ui.W-444,12,167,54);
        Rect OverviewKey=>R(347,37,157,34);
        Rect ArmyKey=>R(OrdersX-425,94,171,54);
        Rect BasesKey=>R(OrdersX-247,94,171,54);
        Rect HelpKey=>R(OrdersX-69,94,54,54);
        Rect CameraKey=>R(OrdersX-591,94,159,54);
        // Keep the full ten control group shortcuts accessible on narrower screens.
        bool GroupInRow(float left,float right)
        {
            for(int n=0;n<10;n++)
            {
                var slot=GroupSlot(n);
                if(slot.xMax>left&&slot.x<right&&(controlGroups[n]?.Count>0||baseGroups[n]?.Count>0))return true;
            }
            return false;
        }
        Rect EvacuationKey
        {
            get
            {
                float x=CameraKey.x-235;
                return R(x,GroupInRow(x,x+228)?156:94,228,54);
            }
        }
        void EvacuationToggle(Rect r,string label,bool enabled,System.Action toggle)
        {
            ui.Button(r,"",toggle,enabled?Skin.Active:Skin.Card);
            ui.Label(R(r.x+8,r.y,148,r.height),label,18,White);
            var state=R(r.xMax-70,r.center.y-16,59,32);
            ui.Panel(state,Skin.Dark);
            ui.Label(state,GameText.T(enabled?"켜짐":"꺼짐"),17,enabled?HoldInk:Grey);
        }
        void EvacuationButton()
        {
            var r=EvacuationKey;
            MissileStrike next=null;
            foreach(var s in strategy.strikes)
                if(strategy.AutomaticNukeWarning(s,LocalSide)&&strategy.Ticks<s.Impact&&
                   (next==null||s.Impact<next.Impact))next=s;
            if(next!=null)
                ui.Button(r,GameText.T("전술핵 자동 대피 중"),()=>FocusIncomingNuke(next),Skin.Red,18);
            else EvacuationToggle(r,GameText.T("미사일 자동 대피"),strategy.AutoEvacuation(LocalSide),ToggleEvacuation);
        }
        Rect ShopSlot(int slot)=>R(OrdersX+16+slot%2*176,244+slot/2*64,168,60);
        Rect ProductionSlot(int index)=>R(OrdersX+16+index*70,729,64,60);
        Rect UpgradeKey=>R(OrdersX+16,190,344,50);
        Rect StrikeSlot(bool right)=>R(OrdersX+(right?200:16),190,right?160:178,50);
        string StrikeName(bool tactical)=>GameText.T(tactical?"전술핵":"탄도미사일");
        void StrikeButton(bool tactical)
        {
            bool ready=strategy.StrikeCheck(workshop,LocalSide,tactical)==null;
            int wait=strategy.StrikeWait(LocalSide);
            string detail=wait>0?$"{wait}s":$"{MissileStrike.Cost(tactical)} G";
            ui.Button(StrikeSlot(tactical||workshop.tier<4),StrikeName(tactical)+"  "+detail,
                ()=>ArmStrike(tactical),ready?Skin.Card:Skin.Dark,17,ready?tactical?Salmon:Amber:Grey);
        }
        Rect StrategyShopKey(int index)=>ShopSlot(index);
        readonly System.Collections.Generic.Dictionary<StrategyBase,Rect> tags=new();
        readonly System.Collections.Generic.Dictionary<StrategyTile,(float x,float y,int waiting,int fired,int exposure,bool enemyStrike)> forestFlags=new();
        Rect StrategyTag(StrategyBase site)=>tags.TryGetValue(site,out var r)?r:LayoutTag(site);
        Rect LayoutTag(StrategyBase site)
        {
            Vector2 pos=view.OnScreen(ui,site.tile.center);
            bool occupied=false,overflight=false;
            foreach(var u in strategy.Units)
                if(u.Location==site.tile&&strategy.Spotted(u))
                {
                    if(u.Air)overflight=true;else occupied=true;
                }
            // Keep the garrison, land unit and aircraft independently clickable.
            float scale=Clamp(view.ScaleAt(ui,site.tile.center)/70,.56f,1.25f);
            var below=Mid(pos.x,pos.y+45*scale,74,25);
            var above=Mid(pos.x-(overflight?35:0),pos.y-54*scale,74,25);
            if(occupied)
            {
                if(view.StackSize(site.tile)>1)above.y-=14;
                // Leave the raised observation deck and its insignia clear in close-up.
                if(!view.ShipView&&strategy.Visible(site.tile)&&site.tier>=3)
                    above.y=Min(above.y,pos.y-view.MapScale*.96f-above.height-4);
                return above;
            }
            foreach(var u in strategy.Units)
            {
                if(u.kind!=Kind.Fighter&&u.Location.Distance(site.tile)>1||!strategy.Spotted(u))continue;
                var p=view.OnScreen(ui,view.StrategyPosition(u)+Vector3.up*(view.Height(u.kind)*.38f));
                if(Abs(p.x-below.center.x)<50&&Abs(p.y-below.center.y)<21)return above;
            }
            return below;
        }
        void StrategyHud()
        {
            bool live=CanCommand;
            if(!live||strategy.strikes.Count==0)nukePanel=default;
            sound.NuclearWarning(strategy,(live||lan!=null&&!SurvivalOver)&&!ordersOnly&&!strategyPaused);
            float frame=testing&&Time.captureFramerate>0?Time.captureDeltaTime:Time.unscaledDeltaTime;
            float dt=(live||lan!=null&&!SurvivalOver)&&(!ordersOnly||strategy.Ticks==0)?frame*StrategyRate:0;
            // Finish any visible destruction sequence under the results panel.
            if((strategy.Finished||SurvivalOver)&&(view.SinkingCount>0||view.CrashInProgress||
                view.PostCollapsing||view.FortBreaking||view.ForestBurning||view.FallenCount>0)&&!strategyPaused)dt=frame;
            if(view.LostShip)TrackFleet();
            bool tracking=view.FollowingStrike;
            if(view.StrikeCamera(strategy,ui,live&&!ordersOnly,strategy.Finished||SurvivalOver,
                RemotePlayer,accumulator,StrategyRate,frame))
            {
                if(!tracking)CancelGesture();
                view.StrategyFrame(strategy,dt,null,null,null,null,null,false);
                ui.Begin();
                float age=view.ImpactAge;
                if(view.FollowingNuke&&age>=0&&age<.48f)
                {
                    // A single white pulse cools into amber as the fireball appears.
                    float fade=1-SmoothStep(0,1,InverseLerp(.045f,.48f,age));
                    var light=Color.Lerp(Hex(0xFFBA50),Hex(0xFFFEED),fade*fade);
                    light.a=.96f*fade*fade;
                    ui.Fill(R(0,0,ui.W,ui.H),light);
                }
                else if(age>=0&&age<.15f)ui.Fill(R(0,0,ui.W,ui.H),Hex(0xFFF4CD,.36f*(1-age/.15f)));
                if(live)DrawRecordCountdown();
                var bar=Mid(ui.W*.5f,ui.H-42,336,44);
                ui.Panel(bar,Skin.Dark);
                ui.Label(bar,StrikeName(view.FollowingNuke)+"    ·    Esc   ▶▶",18,view.FollowingNuke?Salmon:Amber);
                nukePanel=default;
                foreach(var s in strategy.strikes)
                    if(s.tactical&&s.team!=LocalSide&&strategy.Ticks<s.Impact)
                    {
                        StrikeWarnings(true);
                        DrawRadar(null,true);
                        break;
                    }
                ui.End();
                sound.UpdateMix(frame,strategy.Time);
                return;
            }
            view.StrategyCamera(ui,CampaignArea);
            if(briefing)
            {
                view.StrategyFrame(strategy,dt,null,null,null,null,null,false);
                ui.Begin();CampaignBriefing();ui.End();
                sound.UpdateMix(frame,0);
                return;
            }
            if(EnemySide(squad?.team)&&!strategy.Spotted(squad))ClearCommand();
            bool aiming=live&&pressed&&dragging&&!DrawingBox&&HasDragSource;
            StrategyUnit hit=null;
            var cell=live&&!DrawingBox&&(aiming||TargetingPoint||squad?.HoldingPosition!=true)?TargetAt(ui.pointer,out hit):null;
            if(TargetingStrike&&live&&showRadar&&RadarArea.Contains(ui.pointer))cell=RadarTargetAt(ui.pointer,out _);
            Kind? hovered=null;
            if(live&&ShowProduction&&!pressed)
                for(int i=0;i<Arsenal.Length;i++)
                    if(StrategyShopKey(i).Contains(ui.pointer))hovered=Arsenal[i];
            StrategyTile launch=null;
            if(hovered.HasValue)strategy.ProductionCheck(workshop,hovered.Value,LocalSide,out launch);
            var shown=DrawingBox?boxMembers:pickedUnits;
            view.StrategyFrame(strategy,dt,ShowProduction&&!DrawingBox?workshop:null,shown.Count==0?null:shown[0],
                cell,hit,launch,ordersOnly,shown,DrawingBox?null:pickedBases,aiming,
                live&&TargetingStrike?CurrentPoint==PointCommand.Tactical:(bool?)null);
            if(dt>0&&!ordersOnly&&!strategy.Finished&&!SurvivalOver)
                view.ArmyAudio(sound,strategyFast?2:1);
            ui.Begin();
            StrategyMarkers(shown);
            if(strategy.Story!=null)DrawGoals(strategy.Story);
            var rallyLeader=ShowProduction?workshop.rallyLeader:null;
            if(!aiming&&!DrawingBox&&ShowProduction&&workshop.RallyCount>1)
            {
                int number=1;
                foreach(var stop in workshop.rallyWaypoints)
                    RouteMarker(stop.tile,(number++).ToString(),stop.patrol?Hex(0xC79CFF):stop.attackMove?Amber:Aqua);
                RouteMarker(workshop.rallyPoint,number.ToString(),workshop.rallyHold?HoldInk:workshop.rallyPatrol?Hex(0xC79CFF):workshop.attackRally?Salmon:workshop.rallyAttackMove?Amber:Aqua);
            }
            if(!aiming&&!DrawingBox&&ShowProduction&&workshop.attackRally)
            {
                var target=workshop.rallyUnit;
                var p=target!=null?view.StrategyPoint(ui,target):view.OnScreen(ui,workshop.rallyPoint.center);
                p.y-=target!=null?46:58;
                if(OnBoard(p))
                {
                    ui.Panel(Mid(p.x,p.y,108,32),Skin.Dark);
                    ui.Panel(Mid(p.x-36,p.y,21,21),Skin.Aim,Salmon);
                    ui.Label(Mid(p.x+12,p.y,80,32),GameText.T("공격 목표"),16,Salmon);
                }
            }
            else if(!aiming&&!DrawingBox&&ShowProduction&&(workshop.rallyAttackMove||workshop.rallyPatrol||workshop.rallyHold))
            {
                var p=view.OnScreen(ui,workshop.rallyPoint.center);
                p.y-=40;
                if(OnBoard(p))
                {
                    ui.Panel(Mid(p.x,p.y,108,32),Skin.Dark);
                    var ink=workshop.rallyHold?HoldInk:workshop.rallyPatrol?Hex(0xC79CFF):Amber;
                    if(workshop.rallyHold)ui.Label(Mid(p.x-36,p.y,21,26),"H",19,ink);
                    else ui.Panel(Mid(p.x-36,p.y,21,21),Skin.Aim,ink);
                    ui.Label(Mid(p.x+12,p.y,80,32),workshop.rallyHold?GameText.T("위치 고수"):workshop.rallyPatrol?GameText.T("순찰 경로"):GameText.T("공격 이동"),16,ink);
                }
            }
            else if(!aiming&&!DrawingBox&&ShowProduction&&workshop.rallyPoint!=null&&rallyLeader==null)
            {
                var p=view.OnScreen(ui,workshop.rallyPoint.center);
                if(OnBoard(p))
                {
                    p.y-=38;
                    ui.Panel(Mid(p.x,p.y,88,30),Skin.Dark);
                    ui.Fill(R(p.x-31,p.y-8,2,17),Aqua);
                    ui.Fill(R(p.x-29,p.y-8,12,8),Aqua);
                    ui.Label(Mid(p.x+9,p.y,60,30),GameText.T("집결지"),16,Aqua);
                }
            }
            if(!aiming&&!DrawingBox&&(rallyLeader??shown.Find(u=>u.team==LocalSide&&u.Escorting)?.focus) is StrategyUnit leader)
            {
                var p=view.OnScreen(ui,view.StrategyPosition(leader)+Vector3.up*view.Height(leader.kind)*.6f);
                p.y-=38;
                if(OnBoard(p))
                {
                    var badge=Mid(p.x,p.y,102,30);
                    ui.Panel(badge,Skin.Dark);
                    ui.Panel(Mid(p.x-34,p.y,18,20),Skin.Shield,Aqua);
                    ui.Label(Mid(p.x+11,p.y,77,30),GameText.T("호위 대상"),16,Aqua);
                }
            }
            if(!aiming&&!DrawingBox&&strategy.QueueLeader(shown) is StrategyUnit lead)
                OrderMarkers(lead);
            if(DrawingBox)DrawSelectionBox(boxMembers.Count,CampaignArea);
            StrategyHeader();
            GroupStrip();
            CommandPanel(hovered);
            if(live&&queueMoving&&(ShowProduction||group==Selection.Bases))DrawQueueDrag();
            ui.Button(ArmyKey,GameText.T("전체부대 선택"),()=>PickGroup(false),group==Selection.Armies?Skin.Gold:Skin.Card,21);
            ui.Button(BasesKey,GameText.T("전체본부 선택"),()=>PickGroup(true),group==Selection.Bases?Skin.Gold:Skin.Card,21);
            ui.Button(HelpKey,"?",ToggleStrategyPause,Skin.Panel,30);
            ui.Button(CameraKey,view.ShipView?GameText.T("쿼터뷰  [C]"):GameText.T("함선뷰  [C]"),ToggleView,Skin.Cobalt,20);
            if(live&&CanSetEvacuation)EvacuationButton();
            var forecastCenter=live&&CurrentPoint==PointCommand.Tactical?cell:null;
            if(aiming&&cell!=null&&(dragBase!=null||group==Selection.Bases))DispatchPreview(cell,hit);
            if(live&&TargetingPoint)
            {
                var r=Mid(OrdersX*.5f,ui.H-47,590,53);
                if(forecastCenter!=null)FalloutLegend(forecastCenter,r);
                ui.Panel(r,Skin.Dark);
                ui.Label(r,TargetingStrike?(CurrentPoint==PointCommand.Tactical&&confirmedStrike!=null?
                    GameText.T("같은 칸을 다시 눌러 전술핵 발사  ·  Esc 취소"):
                    StrikeName(CurrentPoint==PointCommand.Tactical)+"   ·   "+GameText.T("시야 내 목표 선택  ·  아군 피해 주의  ·  Esc 취소")):
                    TargetingHold?GameText.T("생산 부대 위치 고수   ·   지면 클릭   /   Shift + 클릭 예약   /   Esc 취소"):
                    RallySelected&&TargetingPatrol?GameText.T("생산 부대 순찰   ·   지면 클릭   /   Shift + 클릭 추가   /   Esc 취소"):
                    RallySelected?GameText.T("생산 부대 공격 이동   ·   지면 클릭   /   Shift + 클릭 추가   /   Esc 취소"):
                    TargetingPatrol?GameText.T("순찰   ·   지면 클릭   /   Shift + 클릭 추가   /   Esc 취소"):
                    queuePoint?GameText.T("공격 이동 예약   ·   지면 클릭     /     우클릭·Esc 취소"):GameText.T("공격 이동   ·   지면 클릭   /   Shift + 클릭 예약   /   Esc 취소"),20,TargetingHold?HoldInk:Amber);
                if(OnBoard(ui.pointer)||showRadar&&RadarArea.Contains(ui.pointer))
                    ui.Panel(Mid(ui.pointer.x,ui.pointer.y,38,38),Skin.Aim,TargetingHold?HoldInk:Salmon);
            }
            else if(live&&!pressed&&!DrawingBox&&Keyboard.current?.shiftKey.isPressed==true&&
                (RallySelected||squad?.team==LocalSide)&&WaypointAt(ui.pointer,cell)!=null)
            {
                var r=Mid(OrdersX*.5f,ui.H-47,590,53);
                ui.Panel(r,Skin.Dark);
                ui.Label(r,GameText.T("Shift + 우클릭   ·   이 지점의 예약만 취소"),20,Salmon);
            }
            else if(!DrawingBox&&toast!=null&&Time.unscaledTime<toastUntil)
            {
                var r=Mid(OrdersX*.5f,ui.H-47,590,53);
                ui.Panel(r,Skin.Dark);
                ui.Label(r,toast,20,Amber);
            }
            else if(live&&!DrawingBox&&(!aiming||strategyDrag!=null))GroundReadout(cell??squad?.Location,hit);
            if(live)DrawRadar(forecastCenter);
            if(live)DrawRecordCountdown();
            if(live)StrikeWarnings();
            if(live&&!strategy.Survival)CampaignTutorial();
            if(strategy.Survival&&!live&&!confirmDisband)SurvivalDialog();
            else if(confirmDisband)DisbandDialog();
            else if(!live)StrategyDialog();
            if(audioOpen)AudioPanel();
            sound.UpdateMix(frame,strategy.Time);
            ui.End();
        }
        static string WindHeading(int q,int r)=>(q,r) switch {
            (1,0)=>"→ E",(1,-1)=>"↗ NE",(0,-1)=>"↖ NW",
            (-1,0)=>"← W",(-1,1)=>"↙ SW",_=>"↘ SE"
        };
        void FalloutLegend(StrategyTile center,Rect prompt)
        {
            var forecast=strategy.PredictFallout();
            var (q,r,speed)=strategy.WindAt(forecast.Impact);
            int allies=0;
            foreach(var u in strategy.Units)
                if(u.team==LocalSide&&u.hp>0&&forecast.Dose(center,u.Location)>0)allies++;
            var bar=R(prompt.x,prompt.y-45,prompt.width,42);
            ui.Panel(bar,Skin.Dark);
            ui.Label(R(bar.x+8,bar.y,110,42),GameText.T("폭발 범위"),17,strategy.Visible(center)?Amber:Salmon);
            ui.Label(R(bar.x+120,bar.y,161,42),GameText.F($"예상 오염 {MissileStrike.FalloutSeconds}초"),17,FalloutInk);
            ui.Label(R(bar.x+282,bar.y,192,42),GameText.F($"착탄 시 {WindHeading(q,r)} {speed} m/s"),17,Aqua);
            ui.Label(R(bar.x+476,bar.y,106,42),GameText.F($"아군 {allies}기"),17,allies>0?Salmon:White);
        }
        Rect nukePanel;
        const float NukeWarningHeight=104;
        Rect RiskSelectionKey=>R(nukePanel.x+112,nukePanel.yMax-44,184,42);

        void IncomingCard(MissileStrike strike,float y,string seconds)
        {
            var card=R(nukePanel.x,y,nukePanel.width,NukeWarningHeight-3);
            ui.Panel(card,Skin.Dark);
            var head=R(card.x,card.y,card.width,43);
            System.Action focus=()=>FocusIncomingNuke(strike);
            ui.Button(head,"",focus,Skin.Red);
            ui.Label(R(head.x+6,y,188,43),
                $"P{strike.team}  {StrikeName(true)}  [{strike.target.col},{strike.target.row}]  {seconds}",17,White);
            ui.Panel(R(head.xMax-100,y+6,92,31),Skin.Dark);
            ui.Label(R(head.xMax-98,y+6,88,31),GameText.T("착탄지 보기"),16,Amber);
            var (q,dr,wind)=strategy.WindAt(strike.Impact);
            ui.Label(R(card.x+5,y+43,111,28),GameText.T("폭발 범위"),16,Salmon);
            ui.Label(R(card.x+118,y+43,171,28),GameText.F($"예상 오염 {MissileStrike.FalloutSeconds}초"),16,FalloutInk);
            ui.Label(R(card.x,y+68,card.width,29),GameText.F($"착탄 시 {WindHeading(q,dr)} {wind} m/s"),17,Aqua);
            ui.Hit(R(card.x,head.yMax,card.width,card.height-head.height),focus);
        }

        void StrikeWarnings(bool cinematic=false)
        {
            int row=0;
            bool showWind=false;
            float top=GroupInRow(14,310)?154:94;
            int incomingCount=0;
            foreach(var s in strategy.strikes)if(strategy.IncomingNuke(s))incomingCount++;
            nukePanel=incomingCount==0?default:R(14,top,296,incomingCount*NukeWarningHeight+46);
            float cardY=top;
            if(incomingCount>0)
            {
                top=nukePanel.yMax+2;
                int count=view.LateEvacuationCount;
                var pick=RiskSelectionKey;
                ui.Panel(R(nukePanel.x,pick.y,110,pick.height),Skin.Dark);
                ui.Label(R(nukePanel.x+3,pick.y,104,pick.height),GameText.T("대피 경로"),16,StageView.EscapeInk);
                ui.Button(pick,GameText.F($"위험 부대 {count}기 선택"),count>0?PickAtRiskUnits:null,
                    count>0?Skin.Red:Skin.Dark,17,count>0?White:Grey);
            }
            foreach(var strike in strategy.strikes)
            {
                int left=strike.Impact-strategy.Ticks;
                bool fallout=strike.Radioactive(strategy.Ticks);
                if(left<=0&&!fallout)continue;
                bool incoming=strategy.IncomingNuke(strike);
                if(cinematic&&!incoming)continue;
                showWind|=strike.tactical&&!incoming;
                var color=fallout?FalloutInk:strike.team==LocalSide?Amber:Salmon;
                var p=view.OnScreen(ui,strike.target.center);
                string seconds=fallout?$"{FalloutRemaining(strike)}s":$"{left/(float)Battle.Hz:0.0}s";
                if(!cinematic&&OnBoard(p))
                {
                    float offset=fallout?Clamp(view.ScaleAt(ui,strike.target.center)*3.4f,96,160):44;
                    if(incoming)
                    {
                        // Keep the countdown clear of units and exit arrows around ground zero.
                        offset=Clamp(view.ScaleAt(ui,strike.target.center)*3.8f,80,240);
                        if(p.y-offset<CampaignArea.yMin+60)offset=-offset;
                    }
                    var label=Mid(p.x,Clamp(p.y-offset,CampaignArea.yMin+15,CampaignArea.yMax-15),fallout?158:84,28);
                    ui.Panel(label,Skin.Dark);
                    ui.Label(label,fallout?GameText.T("방사능")+"  "+seconds:seconds,18,color);
                }
                if(incoming)
                {
                    IncomingCard(strike,cardY,seconds);
                    cardY+=NukeWarningHeight;
                    continue;
                }
                var r=R(14,top+row++*36,296,34);
                ui.Panel(r,Skin.Dark);
                string name=fallout?GameText.T("방사능 오염"):StrikeName(strike.tactical);
                ui.Label(r,$"P{strike.team}   {name}   [{strike.target.col},{strike.target.row}]   {seconds}",17,color);
            }
            if(showWind)
            {
                var (q,r,speed)=strategy.WindAt(strategy.Ticks);
                string heading=WindHeading(q,r);
                var panel=R(14,top+row*36,296,34);
                ui.Panel(panel,Skin.Dark);
                ui.Label(panel,GameText.F($"바람   {heading}   {speed} m/s"),17,Aqua);
                row++;
            }
        }
        static readonly Color FalloutInk=Hex(0xD4FF38);
        int FalloutRemaining(MissileStrike s)=>(s.FalloutEnd-strategy.Ticks+Battle.Hz-1)/Battle.Hz;
        void GroundReadout(StrategyTile tile,StrategyUnit hit)
        {
            var conditions=strategy.Conditions;
            int roadSpeed=RoundToInt(1.35f*conditions.Speed);
            int directHit=RoundToInt((tile?.HitChance??100)*conditions.Accuracy*.01f);
            var type=tile?.terrain??GroundType.Plain;
            (string label,string effect,Color color)=type switch
            {
                GroundType.Forest when tile.Scorched&&strategy.Visible(tile)=>strategy.Woods.Hot(tile.id,strategy.Ticks)?
                    (GameText.T("산불"),GameText.T("초당 피해  보병 10 · 차량 6   /   엄폐·은폐 불가"),Salmon):
                    (GameText.T("불탄 숲"),GameText.F($"엄폐·은폐 불가   ·   직사 명중률 {directHit}%"),Amber),
                GroundType.Forest=>(GameText.T("숲"),GameText.F($"{StrategyMatch.ForestDetection}칸 이내 탐지   ·   사격 시 {StrategyMatch.ExposureSeconds}초 노출   ·   직사 명중률 {directHit}%"),Hex(0x85EA88)),
                GroundType.Hill=>(GameText.T("언덕"),GameText.F($"지상 시야 +{StrategyMatch.HillBonus}칸   ·   시야와 직사 차단   ·   직사 명중률 {directHit}%"),Hex(0xFFD07D)),
                GroundType.Road=>(GameText.T("도로"),GameText.F($"지상 부대 이동 속도 {roadSpeed}%    ·    엄폐 없음"),Grey),
                GroundType.Bridge=>(GameText.T("교량"),GameText.F($"지상 부대 이동 속도 {roadSpeed}%    ·    함선 통과 가능"),Amber),
                GroundType.Water=>(GameText.T("해역"),GameText.T("함선과 항공기만 이동 가능"),Aqua),
                GroundType.Plain when tile!=null&&tile.fort!=Fortification.None&&strategy.Visible(tile)=>
                    (tile.fort==Fortification.Crater?GameText.T("구덩이"):CoverName(tile.fort),
                        tile.FortHP>0?GameText.F($"내구도 {tile.FortHP}/{tile.FortMaxHP}   ·   정지한 보병 회피율 {tile.CoverPercent}%"):
                        GameText.F($"정지한 보병 회피율 {tile.CoverPercent}%   ·   아군과 적군 모두 사용"),Aqua),
                GroundType.Plain when strategy.BaseHealthEnabled&&tile?.site is StrategyBase site&&
                    site.team!=0&&hit==null&&strategy.Visible(tile)=>
                    (site.port?GameText.T("항구"):GameText.T("기지"),$"T{site.tier}  {GameText.T(site.name)}    ·    HP {site.HP} / {site.MaxHP}    ·    {BaseFundsText(site)}",EnemySide(site.team)?Salmon:Aqua),
                _=>(GameText.T("평지"),GameText.F($"지상 부대 이동 속도 {conditions.Speed}%    ·    엄폐 없음"),Hex(0xD6F787))
            };
            if(tile==null)
            {
                label=GameText.T("지형");
                effect=GameText.T("언덕 너머의 적은 항공기로 정찰하세요.");
                color=Aqua;
            }
            else if(pickedUnits.Count==1&&squad.team==LocalSide&&(EnemySide(hit?.team)||EnemySide(tile.site?.team))&&
                Rules.CanAttack(squad.kind,hit?.kind??Kind.HQ)&&squad.InRange(squad.Location.Distance(tile)))
            {
                if(!strategy.HasFireLine(squad,squad.Location,tile,hit?.Air==true))
                    (label,effect,color)=(GameText.T("직사 불가"),GameText.T("언덕에 막혀 있습니다. 사격 위치로 이동하세요."),Salmon);
                else if(Rules.Indirect(squad.kind)&&!strategy.ClearSight(squad.Location,tile))
                    (label,effect,color)=strategy.Visible(tile)
                        ?(GameText.T("곡사 가능"),GameText.T("아군이 발견한 표적을 언덕 너머로 포격합니다."),Aqua)
                        :(GameText.T("정찰 필요"),GameText.T("아군이 목표를 발견하면 포격할 수 있습니다."),Amber);
            }
            if(tile!=null&&strategy.FalloutAt(tile,out int level)!=null)
            {
                label=GameText.T("방사능");
                effect=GameText.F($"농도 {level}%   ·   초당 피해 {MissileStrike.DoseRate(level)}   ·   {strategy.ClearanceSeconds(tile)}초 후 해제");
                color=FalloutInk;
            }
            float y=ui.H-41;
            if(ui.pointer.y>ui.H-96)y=CommandBar+40;
            float x=OrdersX*.5f-302;
            if(y<200){x=18;if(strategy.Survival)y=187;}
            if(y>200)
            {
                var strip=R(x,y-63,604,36);
                ui.Panel(strip,Skin.Dark);
                ui.Label(R(x+8,y-62,196,33),CurrentSky,17,Aqua);
                ui.Label(R(x+206,y-62,388,33),ConditionStats,17,Amber);
            }
            ui.Panel(R(x,y-24,604,48),Skin.Dark);
            ui.Label(R(x+9,y-21,90,42),label,21,color);
            ui.Fill(R(x+102,y-12,2,24),color);
            ui.Label(R(x+112,y-21,479,42),effect,18);
            if(view.RouteTicks>0&&squad?.team==LocalSide&&pickedUnits.Count==1)
            {
                var eta=R(x+609,y-24,164,48);
                ui.Panel(eta,Skin.Dark);
                ui.Label(eta,GameText.F($"이동 약 {view.RouteTicks/(float)Battle.Hz:0.0}초"),18,Amber);
            }
        }
        void SelectionFrame(Rect r,Color ink)
        {
            ui.Fill(r,Hex(0x22B9FF,.17f));
            ui.Fill(R(r.x,r.y,r.width,2),ink);
            ui.Fill(R(r.x,r.yMax-2,r.width,2),ink);
            ui.Fill(R(r.x,r.y,2,r.height),ink);
            ui.Fill(R(r.xMax-2,r.y,2,r.height),ink);
        }
        void DrawSelectionBox(int count,Rect area)
        {
            var ink=boxMode==BoxMode.Add?Amber:Aqua;
            SelectionFrame(selectionBox,ink);
            // Keep the count outside the selected area even when dragging up and left.
            float x=Clamp(previousPoint.x+(previousPoint.x<press.x?-160:14),6,area.xMax-153);
            float y=Clamp(previousPoint.y+(previousPoint.y<press.y?-54:14),area.yMin+4,area.yMax-46);
            var badge=R(x,y,146,40);
            ui.Panel(badge,Skin.Dark);
            ui.Label(badge,GameText.F($"아군 {count}개 부대"),18,ink);
        }
        Rect JoinMarker(StrategyUnit u)
        {
            var p=view.OnScreen(ui,view.StrategyPosition(u)+Vector3.up*(view.Height(u.kind)*.38f));
            return Mid(p.x+Clamp(view.MapScale*.42f,14,32),p.y,26,26);
        }
        bool JoinTarget(StrategyUnit u)=>!DrawingBox&&pickedUnits.Count==1&&group==Selection.None&&strategy.CanJoin(squad,u);
        void RepairBadge(float x,float y)
        {
            float lift=5*Sin(PI*(strategy.Ticks%Battle.Hz)/Battle.Hz);
            var badge=Mid(x,y-lift,18,18);
            ui.Panel(badge,Skin.Disc,Hex(0x083933));
            ui.Fill(Mid(badge.center.x,badge.center.y,12,4),Hex(0x61FFA6));
            ui.Fill(Mid(badge.center.x,badge.center.y,4,12),Hex(0x61FFA6));
        }

        Vector2 RouteMarkerPoint(StrategyTile tile)
        {
            var p=view.OnScreen(ui,tile.center);
            p.x+=Clamp(view.ScaleAt(ui,tile.center)*.43f,10,32);
            p.y+=10;
            return p;
        }
        void RouteMarker(StrategyTile tile,string label,Color color)
        {
            var p=RouteMarkerPoint(tile);
            if(!OnBoard(p))return;
            ui.Panel(Mid(p.x,p.y,34,34),Skin.Disc,color);
            ui.Panel(Mid(p.x,p.y,28,28),Skin.Disc,Navy);
            ui.Label(Mid(p.x,p.y,31,31),label,18,color);
        }
        void OrderMarkers(StrategyUnit lead)
        {
            int index=0;
            void Mark(StrategyTile tile,StrategyUnit focus,bool attackMove,string label=null)
            {
                index++;
                var color=attackMove?Amber:focus!=null&&focus.team!=LocalSide?Salmon:Aqua;
                RouteMarker(tile,label??index.ToString(),color);
            }
            if(lead.Patrolling&&lead.QueuedCount==0)
            {
                for(int i=0;i<lead.patrolRoute.Count;i++)
                    Mark(lead.PatrolMarker(i),null,i==lead.patrolIndex,i==0?"P":i.ToString());
                return;
            }
            if(lead.Patrolling)
                for(int i=2;i<lead.patrolRoute.Count;i++)
                    if(i!=lead.patrolIndex)RouteMarker(lead.PatrolMarker(i),"P",Hex(0xC79CFF));
            Mark(lead.goal,lead.focus,lead.AttackMoving||lead.Patrolling);
            foreach(var order in lead.pending)
                Mark(strategy.Spotted(order.focus)?order.focus.Location:order.waypoint,order.focus,order.attackMove,order.rally==RallyStep.Hold?"H":order.patrol?"P":null);
        }

        void StrategyMarkers(System.Collections.Generic.List<StrategyUnit> shown)
        {
            tags.Clear();
            forestFlags.Clear();
            foreach(var b in strategy.Bases)tags[b]=LayoutTag(b);
            var bars=strategy.Units.Count>=64?ui.BeginArmyBars():null;
            int barCount=0;
            foreach(var u in strategy.Units)
            {
                if(!strategy.Spotted(u))continue;
                var position=view.StrategyPosition(u);
                Vector2 p=view.OnScreen(ui,position+Vector3.up*(view.Height(u.kind)*.60f));
                if(!CampaignArea.Contains(p))continue;
                float pixels=view.ScaleAt(ui,position);
                float size=Clamp(pixels/70,.58f,1);
                if(view.StackSize(u.Location,u.Air)>1)size=Min(size,Max(.38f,pixels/86));
                float y=Max(CommandBar+7,p.y-15*size);
                foreach(var tag in tags.Values)
                {
                    if(Abs(p.x-tag.center.x)<tag.width*.5f+27&&y>=tag.y-6&&y<=tag.yMax+7)
                        y=tag.yMax+8;
                }
                var rect=Mid(p.x,y,54*size,8);
                bool late=view.LateEvacuation(u);
                if(late)
                {
                    var alert=Mid(rect.xMax+11,y,19,19);
                    ui.Panel(alert,Skin.Disc,StageView.DangerInk);
                    ui.Label(alert,"!",16,White);
                }
                if(bars!=null)
                {
                    // Keep below uGUI's 65k vertex limit even for all-selected stacks.
                    if(barCount==5000){bars=ui.BeginArmyBars();barCount=0;}
                    barCount++;
                    bars.Add(rect,u.hp/(float)u.Spec.hp,late||EnemySide(u.team),shown.Contains(u));
                }
                else
                {
                    if(shown.Contains(u))ui.Fill(Mid(p.x,y,54*size+3,11),Amber);
                    ui.Meter(rect,u.hp/(float)u.Spec.hp,late||EnemySide(u.team));
                }
                if(u.team==LocalSide&&shown.Contains(u)&&BunkoonSteam.Army!=0)
                    Badge((Pack)(BunkoonSteam.Army-1),1,Mid(rect.x-13,y-4,27,27));
                if(u.team==LocalSide&&u.repairedUntil>strategy.Ticks)RepairBadge(rect.xMax+10,y);
                int exposure=strategy.ExposureLeft(u);
                bool waiting=u.team==LocalSide&&u.Ambushing;
                bool strike=u.ambushTick>=0&&strategy.Ticks-u.ambushTick<Battle.Hz;
                if(waiting||strike||exposure>0)
                {
                    if(!forestFlags.TryGetValue(u.Location,out var info)){info.x=p.x;info.y=y;}
                    else info.x=view.OnScreen(ui,u.Location.center).x;
                    info.y=Min(info.y,y);
                    if(waiting)info.waiting++;
                    if(strike){info.fired++;info.enemyStrike=EnemySide(u.team);}
                    info.exposure=Max(exposure,info.exposure);
                    forestFlags[u.Location]=info;
                }
                else if(u.team==LocalSide&&u.building!=Fortification.None)
                {
                    float progress=1-(u.finishBuild-strategy.Ticks)/(float)StrategyMatch.BuildTicks(u.building);
                    ui.Fill(Mid(p.x,y-12,54,7),Navy);
                    ui.Fill(R(p.x-26,y-14,52*Clamp01(progress),4),Amber);
                }
                else if(u.coveredUntil>strategy.Ticks)
                {
                    var flag=Mid(p.x,y-18,52,24);
                    ui.Fill(flag,Hex(0x093832,.94f));
                    ui.Label(flag,GameText.T("엄폐"),15,Hex(0xA0FFBE));
                }
                if(JoinTarget(u))
                {
                    var badge=JoinMarker(u);
                    ui.Panel(badge,Skin.Cobalt);
                    ui.Label(badge,"+",22,Aqua);
                }
            }
            foreach(var pair in forestFlags)
            {
                var info=pair.Value;
                bool hot=info.exposure>0||info.fired>0;
                string state=info.enemyStrike?GameText.T("적 기습"):info.fired>0?GameText.T("기습"):info.waiting>0?GameText.T("매복"):"";
                int count=info.fired>0?info.fired:info.waiting;
                if(count>1)state+=GameText.F($" {count}부대");
                if(info.exposure>0)
                    state+=(state.Length>0?"  ·  ":"")+GameText.F($"노출 {CeilToInt(info.exposure/(float)Battle.Hz)}초");
                float w=count>0&&info.exposure>0?(info.enemyStrike?184:162):count>1?94:72;
                float x=Clamp(info.x,w*.5f,OrdersX-w*.5f);
                var flag=Mid(x,Max(CommandBar+13,info.y-18),w,23);
                ui.Fill(flag,Hex(info.enemyStrike?0xA21D20:hot?0x47190B:0x07392D,.96f));
                ui.Label(flag,state,15,info.enemyStrike?White:hot?Amber:Hex(0x9EFFAD));
            }
            foreach(var b in strategy.Bases)
            {
                var tag=StrategyTag(b);
                if(!CampaignArea.Contains(tag.center))continue;
                var tint=b.team switch {1=>Hex(0x1764CC),2=>Hex(0xB12B27),3=>Hex(0x007351),4=>Hex(0x6638AE),_=>Hex(0x344560)};
                ui.Fill(R(tag.x-2,tag.y-2,tag.width+4,tag.height+4),!DrawingBox&&(ShowProduction&&b==workshop||pickedBases.Contains(b))?Amber:Hex(0x0C1937));
                ui.Fill(tag,tint);
                PostBadge(b,tag);
                if(!strategy.Visible(b.tile))
                    ui.Label(tag,b.team==0?(b.port?GameText.T("중립 항구"):GameText.T("중립 기지")):strategy.Survival?$"P{b.team} {(b.port?GameText.T("항구"):GameText.T("기지"))}":(b.port?GameText.T("적군 항구"):GameText.T("적군 기지")),15);
                else if(b.held>0)
                {
                    ui.Label(tag,GameText.F($"점령 {CeilToInt(b.capture*100)}%"),15);
                    ui.Meter(R(tag.x,tag.yMax,tag.width,11),b.capture,EnemySide(b.captor));
                }
                else if(b.team==0)ui.Label(tag,b.port?GameText.T("중립 항구"):GameText.T("중립 기지"),15);
                else
                {
                    if(strategy.TiersEnabled)ui.Label(R(tag.x,tag.y-1,24,25),$"T{b.tier}",14,Amber);
                    else ui.Panel(Mid(tag.x+13,tag.center.y,18,18),Skin.Coin);
                    ui.Label(R(tag.x+21,tag.y-1,52,25),BaseFundsText(b),16);
                    if(strategy.BaseHealthEnabled)
                        ui.Meter(R(tag.x-1,tag.yMax,tag.width+2,9),b.HP/(float)b.MaxHP,EnemySide(b.team));
                    else ui.Fill(R(tag.x,tag.yMax-3,tag.width*b.gold/b.Capacity,3),EnemySide(b.team)?Salmon:Aqua);
                    if(b.team==LocalSide&&b.Upgrading)
                    {
                        ui.Fill(R(tag.x,tag.y-5,tag.width,4),Hex(0x081527));
                        if(b.UpgradeProgress>0)ui.Fill(R(tag.x,tag.y-5,tag.width*b.UpgradeProgress,4),Amber);
                    }
                    if(b.team==LocalSide&&b.repairedUntil>strategy.Ticks)RepairBadge(tag.xMax+11,tag.center.y);
                }

            }
        }
        int BattleBestTicks=>clearTicks[(strategy.Survival?strategy.TrainingLevel:strategy.CampaignLevel)-1];
        int BattleElapsedTicks=>strategy.Survival?strategy.SurvivalTicks(LocalSide):strategy.Ticks;
        bool PastBestTime=>BattleBestTicks>0&&BattleElapsedTicks>BattleBestTicks;

        const int CountdownSeconds=10;
        int lastCountdownSecond;

        void DrawRecordCountdown()
        {
            if(lan!=null||ordersOnly&&strategy.Ticks==0)return;
            int left=BattleBestTicks-BattleElapsedTicks;
            if(left<=0||left>CountdownSeconds*Battle.Hz)return;

            // The same simulation tick drives the number, flash and cue, even at 2x.
            int seconds=(left+Battle.Hz-1)/Battle.Hz;
            if(!ordersOnly&&lastCountdownSecond!=seconds)
            {
                lastCountdownSecond=seconds;
                sound.RecordTick(seconds);
            }
            float phase=seconds-left/(float)Battle.Hz;
            float pulse=1-Ease(phase/.48f);
            bool urgent=seconds<=3;
            var ink=urgent?Amber:Aqua;
            float cx=OrdersX-136,cy=192;
            ui.Panel(Mid(cx,cy,248,74),Skin.Dark);
            ui.Fill(Mid(cx,cy+34,218,3),ink);
            float dial=cx-82;
            ui.Panel(Mid(dial,cy,56,56),Skin.Disc,urgent?Hex(0x673A12):Hex(0x0D455D));
            float ring=54+13*pulse;
            ui.Panel(Mid(dial,cy,ring,ring),Skin.Halo,ink);
            ui.Label(Mid(dial,cy-2,59,58),seconds.ToString(),RoundToInt(31+(urgent?14:10)*pulse),Color.Lerp(ink,White,pulse));
            ui.Label(Mid(cx+32,cy-10,153,32),GameText.T("최단 기록까지"),19,White);
            for(int i=0;i<CountdownSeconds;i++)
            {
                float x=cx-42+i*15;
                ui.Fill(R(x,cy+13,12,7),Hex(0x344D6B));
                float fill=Clamp01(left/(float)Battle.Hz-i);
                if(fill>0)ui.Fill(R(x,cy+13,12*fill,7),ink);
            }
            Shine(cx-42+15*left/Battle.Hz,cy+16,19+20*pulse,.6f+.4f*pulse);
        }

        void BattleClockHeader()
        {
            var pop=PopulationRect;
            bool late=PastBestTime;
            if(late)
            {
                ui.Fill(R(pop.x,28,pop.width,24),Hex(0x532437));
                ui.Fill(R(pop.x,28,3,24),Salmon);
            }
            void Line(float y,string title,string time,Color ink)
            {
                ui.Label(R(pop.x+6,y,46,24),title,16,ink,TextAnchor.MiddleLeft);
                ui.Label(R(pop.x+53,y,89,24),time,19,ink,TextAnchor.MiddleRight);
            }
            Line(27,GameText.T("경과"),ClearClock(BattleElapsedTicks),late?Salmon:White);
            Line(51,GameText.T("최단"),BestClock(BattleBestTicks),BattleBestTicks>0?Amber:Grey);
        }
        Rect GroupSlot(int number)=>R(14+((number+9)%10)*59,94,55,52);
        bool OverGroupSlot(Vector2 p)
        {
            if(p.y<94||p.y>=146||p.x<14||p.x>=604)return false;
            int number=(1+(int)((p.x-14)/59))%10;
            return (controlGroups[number]?.Count>0||baseGroups[number]?.Count>0)&&GroupSlot(number).Contains(p);
        }
        void GroupStrip()
        {
            for(int n=0;n<10;n++)
            {
                if(!(baseGroups[n]?.Count>0)&&!(controlGroups[n]?.Count>0))continue;
                PruneGroup(n);
                bool site=baseGroups[n]?.Count>0;
                int count=site?baseGroups[n].Count:controlGroups[n]?.Count??0;
                if(count==0)continue;
                int number=n;
                var r=GroupSlot(n);
                bool active=activeControlGroup==n;
                ui.Panel(r,active?Skin.Active:Skin.Dark);
                if(site)ui.Panel(R(r.x+23,r.y+5,26,26),Skin.Crest);
                else ui.Photo(R(r.x+19,r.y+6,35,23),view.TeamIcon(controlGroups[n][0].kind,LocalSide));
                ui.Label(R(r.x+2,r.y+2,21,29),n.ToString(),19,active?Amber:White);
                ui.Label(R(r.x+1,r.y+27,53,22),site?GameText.F($"기지 {count}"):GameText.F($"{count}기"),14,site?Amber:Aqua);
                ui.Hit(r,()=>RecallControlGroup(number));
            }
        }
        Rect PopulationRect=>strategy.Survival&&lan!=null?R(ui.W-601,4,148,31):R(ui.W-601,0,148,24);
        void PopulationHeader()
        {
            var pop=strategy.Population(LocalSide);
            var ink=pop.used>=pop.capacity?Salmon:pop.capacity-pop.used<6?Amber:Aqua;
            ui.Label(PopulationRect,GameText.F($"인구 {pop.used} / {pop.capacity}"),18,ink);
            float barY=PopulationRect.yMax;
            ui.Fill(R(ui.W-589,barY,124,3),Hex(0x324965));
            ui.Fill(R(ui.W-589,barY,124*Clamp01(pop.used/(float)Max(1,pop.capacity)),3),ink);
        }
        void StrategyHeader()
        {
            ui.Fill(R(0,0,ui.W,CommandBar),Hex(0x091B39,.98f));
            ui.Fill(R(0,CommandBar-3,ui.W,3),Hex(0x4683BE));
            PopulationHeader();
            if(!strategy.Survival||lan==null)BattleClockHeader();
            if(strategy.Survival){SurvivalHeader();return;}
            ui.Panel(Mid(52,39,62,62),Skin.Crest);
            ui.Label(R(94,2,163,42),GameText.T(strategy.Operation.name),26,White,TextAnchor.MiddleLeft);
            ui.Label(R(95,41,159,29),GameText.F($"{TheaterOperation.Regions[strategy.Region]}  ·  {strategy.CampaignLevel}단계"),17,Aqua,TextAnchor.MiddleLeft);
            ui.Fill(R(259,15,2,48),Hex(0x39516E));
            if(strategy.Story!=null)GoalHeader(strategy.Story);
            else ui.Label(R(270,4,329,32),GameText.T("적 기지를 모두 점령하세요"),19,Amber);
            ui.Button(R(285,37,56,34),"−",()=>view.ZoomMap(.75f,CampaignArea.center,ui),Skin.Card,21);
            ui.Button(OverviewKey,GameText.F($"전체 보기  {view.CameraZoom:0.0}×"),OverviewMap,Skin.Card,16);
            ui.Button(R(510,37,56,34),"+",()=>view.ZoomMap(1.33f,CampaignArea.center,ui),Skin.Card,21);
            float cx=ui.W*.5f;
            void CountBases(float x,bool red)
            {
                var plate=Mid(x,38,161,51);
                ui.Panel(plate,red?Skin.Red:Skin.Cobalt);
                ui.Label(Mid(x-22,38,100,41),red?GameText.T("적군 기지"):GameText.T("아군 기지"),21);
                ui.Label(Mid(x+51,37,43,45),strategy.Owned(red?2:1).ToString(),29);
            }
            CountBases(cx-101,false);CountBases(cx+101,true);
            ui.Label(Mid(cx,38,44,46),"VS",19,Grey);
            ui.Button(StrategyRunKey,ordersOnly?(strategy.Ticks==0?GameText.T("전투 시작"):GameText.T("전투 재개")):GameText.T("일시 정지"),ToggleOrders,
                ordersOnly?Skin.Gold:Skin.Card,23);
            ui.Button(StrategySpeedKey,strategyFast?"2×":"1×",()=>strategyFast=!strategyFast,
                strategyFast?Skin.Active:Skin.Card,25);
            ui.Button(StrategyPauseKey,GameText.T("작전 메뉴"),ToggleStrategyPause,Skin.Panel,21);
        }
        static string ReachText(Kind k,int? range=null)=>(Rules.Indirect(k)?"2~":"")+(range??StrategyUnit.Reach(k))+GameText.T("칸");
        Rect DialogAction(int column)=>strategy.Finished
            ?Mid(ui.W*.5f+240*column,ui.H*.5f+TimePanelHalf+(CanChangeCampaignLevel?235:194),column==0?218:213,67)
            :Mid(ui.W*.5f+350*column,ui.H*.5f+350,308,72);
        Rect StrategyHomeKey=>DialogAction(-1);
        Rect StrategyRetryKey=>DialogAction(0);
        Rect StrategyResumeKey=>DialogAction(1);
        Rect CampaignLevelRetryKey=>Mid(ui.W*.5f,ui.H*.5f+151+TimePanelHalf,693,67);
        static readonly string[] weatherNames={"자동","맑음","눈","비","폭우","천둥번개","안개"};
        static readonly string[] daylightNames={"자동","새벽","낮","노을","밤"};
        string WeatherLabel=>GameText.T("날씨")+"  ·  "+GameText.T(weatherNames[(int)strategy.Forecast]);
        string DaylightLabel=>GameText.T("시간대")+"  ·  "+GameText.T(daylightNames[(int)strategy.Lighting]);
        string CurrentSky=>GameText.T(weatherNames[(int)strategy.Conditions.Weather])+"  ·  "+
            GameText.T(daylightNames[(int)strategy.Conditions.TimeOfDay]);
        string ConditionStats
        {
            get
            {
                var c=strategy.Conditions;
                return GameText.F($"시야 변화 {-c.SightLoss}칸   ·   속도 {c.Speed}%   ·   기본 명중률 {c.Accuracy}%");
            }
        }
        void CycleWeather()
        {
            if(lan!=null)return;
            strategy.SetConditions((WeatherMode)(((int)strategy.Forecast+1)%weatherNames.Length),strategy.Lighting);
            if(!strategyPaused)Notice(WeatherLabel+"   ·   "+ConditionStats);
        }
        void CycleDaylight()
        {
            if(lan!=null)return;
            strategy.SetConditions(strategy.Forecast,(Daylight)(((int)strategy.Lighting+1)%daylightNames.Length));
            if(!strategyPaused)Notice(DaylightLabel+"   ·   "+ConditionStats);
        }
        void AtmosphereButtons(float cx,float y)
        {
            if(lan!=null)
            {
                ui.Panel(Mid(cx,y,810,43),Skin.Dark);
                ui.Label(Mid(cx,y,790,41),CurrentSky+"    ·    "+ConditionStats,18,Aqua);
                return;
            }
            ui.Button(Mid(cx-177,y,344,43),WeatherLabel+"  [F2]",CycleWeather,Skin.Cobalt,19);
            ui.Button(Mid(cx+177,y,344,43),DaylightLabel+"  [F3]",CycleDaylight,Skin.Cobalt,19);
        }
        void StrategyDialog()
        {
            ui.Block();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x030F24,.74f));
            float cx=ui.W*.5f,cy=ui.H*.5f;
            bool over=strategy.Finished;
            bool changeLevel=CanChangeCampaignLevel;
            ui.Panel(over?Mid(cx,cy,806,(changeLevel?608:526)+TimePanelHalf*2):Mid(cx,cy,1320,864),Skin.Panel);
            if(over)cy-=TimePanelHalf;
            if(changeLevel)cy-=41;
            string title=!over?GameText.T("작전 일시 정지"):!strategy.Won?GameText.T("작전 실패"):
                InStory?(chapter==StoryBook.Total?GameText.T("스토리 완료"):BunkoonSteam.Text("goal_success")):clearedMissions==(1<<TheaterOperation.All.Length)-1?GameText.T("캠페인 완료"):GameText.T("점령 성공");
            ui.Label(over?Mid(cx,cy-191,660,88):Mid(cx,cy-378,740,66),GameText.F($"{title}  ·  {strategy.CampaignLevel}단계"),46,over&&!strategy.Won?Salmon:Amber);
            if(over)
            {
                if(!strategy.Won)ui.Panel(Mid(cx,cy-64,139,139),Skin.Skull);
#if UNITY_EDITOR
                else if(PreviewAllStages)ui.Label(Mid(cx,cy-6,698,52),"전체 해금 테스트  ·  진행 기록 저장 안 함",24,Aqua);
#endif
                else DrawVictoryRecord(cx,cy-6,false);
                ui.Label(Mid(cx,cy+(strategy.Won?50:36),698,50),strategy.Story!=null?GoalResult(strategy.Story):strategy.Won?GameText.T("적의 마지막 기지를 점령했습니다."):GameText.T("모든 아군 기지를 잃었습니다."),27);
                ui.Label(Mid(cx,cy+98,710,48),GameText.F($"{ClearClock(strategy.Ticks)}     ·     확보한 기지 {strategy.Owned(1)}     ·     격파 {strategy.Kills}     ·     손실 {strategy.Losses}"),22,Grey);
                DrawClearTimes(cx,cy+157,720,strategy.CampaignLevel);
                if(changeLevel)
                {
                    string difficulty=strategy.Won?GameText.F($"다음 난이도 · {CampaignRetryLevel}단계"):
                        GameText.F($"난이도 낮추기 · {CampaignRetryLevel}단계");
                    string retry=InStory?GameText.T("같은 임무 재도전"):GameText.T("같은 작전 재도전");
                    ui.Button(CampaignLevelRetryKey,retry+"   ·   "+difficulty,RetryCampaignAtNewLevel,Skin.Cobalt,24);
                }
                if(InStory)
                {
                    ui.Button(StrategyHomeKey,BunkoonSteam.Text("story_play"),LeaveStrategy,Skin.Card);
                    ui.Button(StrategyRetryKey,GameText.T("다시 도전"),RepeatMission,Skin.Card);
                    bool advance=strategy.Won&&CanPlay(chapter+1);
                    ui.Button(StrategyResumeKey,advance?string.Format(BunkoonSteam.Text("story_next"),chapter+1):BunkoonSteam.Text(chapter==StoryBook.Total&&strategy.Won?"story_complete":chapter==StoryBook.Free&&!FullStoryAccess?"story_unlock":"story"),
                        advance?()=>BriefStory(chapter+1):LeaveStrategy,Skin.Gold,20);
                    return;
                }
                ui.Button(StrategyHomeKey,GameText.T("시작 화면"),LeaveStrategy,Skin.Card);
                ui.Button(StrategyRetryKey,GameText.T("작전 선택"),RepeatMission,Skin.Card);
                bool next=strategy.Won&&NextMission!=strategy.mission;
                ui.Button(StrategyResumeKey,next?GameText.T("다음 작전"):GameText.T("다시 도전"),()=>BriefMission(next?NextMission:strategy.mission),Skin.Gold);
                return;
            }
            void Line(int i,string key,string text)
            {
                float row=cy-251+i*41;
                ui.Label(Mid(cx-513,row,230,39),key,20,Aqua);
                ui.Label(Mid(cx+105,row,991,39),text,18,White,TextAnchor.MiddleLeft,true);
            }
            Line(0,GameText.T("전장 탐색"),GameText.T("미니맵 클릭·드래그로 이동, M으로 접기, Home으로 전체 보기, C로 시점 전환."));
            Line(1,GameText.T("빠른 선택"),GameText.T("유닛이나 기지를 Ctrl + 숫자로 지정합니다. 숫자로 선택하고 두 번 눌러 이동합니다."));
            Line(2,GameText.T("부대 생산"),GameText.T("기지마다 5개까지 예약합니다. 목록 클릭으로 취소 및 환불, 우클릭으로 집결지를 지정합니다."));
            Line(3,GameText.T("부대 선택"),GameText.T("Shift + 클릭으로 추가·제외, Ctrl + 클릭이나 더블클릭으로 같은 병종을 선택합니다."));
            Line(4,GameText.T("기지 점령"),strategy.BaseHealthEnabled?GameText.T("체력이 0인 기지에 보병이 3초간 머물러야 점령합니다."):GameText.T("구버전 대전에서는 자금이 0인 기지에 지상 부대가 3초 머물면 점령합니다."));
            Line(5,GameText.T("지상 엄폐"),GameText.T("직사 회피율은 숲 40%, 언덕 60%입니다. 평지 보병은 참호·벙커를 지을 수 있습니다."));
            Line(6,GameText.T("지상 기동"),GameText.T("언덕 진입 속도는 평지의 50%, 도로와 교량은 135%입니다."));
            Line(7,GameText.T("전장의 안개"),GameText.T("밝은 칸의 적만 보입니다. 하늘색 선은 선택한 부대나 기지의 시야입니다."));
            Line(8,GameText.T("자동 매복"),GameText.F($"숲에서 {StrategyMatch.AmbushRadius}칸 이내 기습({StrategyMatch.AmbushMultiplier}배) {StrategyMatch.ExposureSeconds}초 뒤 발각 시 사격, 은폐 시 재매복합니다."));
            Line(9,GameText.T("공격 이동"),GameText.T("A를 누르고 지면을 클릭하면 교전 후 목적지로 계속 이동합니다."));
            Line(10,GameText.T("명령 예약"),GameText.T("Shift + 우클릭으로 새 지점은 예약하고, 이미 예약된 지점은 해당 명령만 취소합니다. 기지에도 적용됩니다."));
            Line(11,GameText.T("순찰"),GameText.T("P 후 지면 클릭으로 왕복합니다. Shift + 클릭으로 순찰 지점을 추가합니다."));
            Line(12,GameText.T("위치 고수"),GameText.T("기지에서 H 후 지점을 클릭하면 새 부대가 도착해 고수합니다. 부대는 H로 즉시 고수하고 S로 해제합니다."));
            Line(13,GameText.T("호위"),GameText.T("아군을 우클릭하면 따라가며 교전하고, 전투가 끝나면 다시 합류합니다."));
            AtmosphereButtons(cx,cy-312);
            ui.Label(Mid(cx,cy-277,1080,25),CurrentSky+"    ·    "+ConditionStats,17,Amber);
            if(!InStory)ui.Button(Mid(cx+495,cy-378,242,48),GameText.T("튜토리얼 [F1]"),ToggleTutorial,Skin.Cobalt,18);
            ui.Button(PauseAudioKey,GameText.T("소리 설정"),OpenAudio,Skin.Cobalt,20);
            ui.Button(StrategyHomeKey,InStory?GameText.T("저장하고 나가기"):GameText.T("시작 화면"),LeaveStrategy,Skin.Card);
            ui.Button(StrategyRetryKey,InStory?GameText.T("처음부터"):GameText.T("작전 재선택"),RepeatMission,Skin.Card);
            ui.Button(StrategyResumeKey,GameText.T("계속하기"),ToggleStrategyPause,Skin.Gold);
        }
    }
}
