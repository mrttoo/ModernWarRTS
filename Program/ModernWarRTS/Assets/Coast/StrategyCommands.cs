using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Coast
{
    public sealed partial class CoastGame
    {
        enum Selection { None, Armies, Bases }
        enum BoxMode { None, Replace, Add }
        enum UnitClick { Normal, Toggle, SameKind }
        UnitClick unitClick;
        StrategyUnit modifiedPress;
        StrategyBase modifiedBase;
        BoxMode boxMode;
        bool DrawingBox=>boxMode!=BoxMode.None&&dragging;
        Rect selectionBox;
        readonly List<StrategyUnit> boxMembers=new();
        Selection group;
        readonly List<StrategyUnit> pickedUnits=new();
        readonly List<StrategyBase> pickedBases=new();
        // Saved selections are local to this player and this match. Network
        // snapshots retain unit identity and mark removed units with zero HP.
        readonly List<StrategyUnit>[] controlGroups=new List<StrategyUnit>[10];
        readonly List<StrategyBase>[] baseGroups=new List<StrategyBase>[10];
        int activeControlGroup=-1,lastRecall=-1;
        float lastRecallTime;
        const float GroupDoubleTap=.35f;

        // Keep the keyboard alternatives taught by this step, without letting
        // unrelated commands replace the selection or change the camera.
        bool LessonKeys(Keyboard kb)
        {
            if(kb.f1Key.wasPressedThisFrame){EndLesson();return true;}
            if(kb.escapeKey.wasPressedThisFrame){RepeatLessonHint();return true;}
            if(pressed||kb.altKey.isPressed)return false;
            bool ctrl=kb.ctrlKey.isPressed,shift=kb.shiftKey.isPressed;
            var step=LessonAction;
            for(int n=1;n<=9;n++)
            {
                if(!kb[Key.Digit1+(n-1)].wasPressedThisFrame&&!kb[Key.Numpad0+n].wasPressedThisFrame)continue;
                if(ctrl&&!shift&&(step==Drill.BindBase&&ShowProduction||
                    step==Drill.BindUnit&&squad?.kind==Kind.Infantry&&squad.team==LocalSide&&n!=lessonBaseKey))
                    AssignControlGroup(n);
                else if(!ctrl&&!shift&&(step==Drill.RecallBase&&n==lessonBaseKey||step==Drill.RecallUnit&&n==lessonUnitKey))
                    RecallControlGroup(n);
                else RepeatLessonHint();
                return true;
            }
            if(lessonInput!=LessonInput.Tap||ctrl)return false;
            if(shift)
            {
                if(step!=Drill.Undo||!kb.sKey.wasPressedThisFrame||workshop!=lessonHome||!ShowProduction)return false;
                UndoProductionRally();
            }
            else if(kb.spaceKey.wasPressedThisFrame&&lessonTarget==StrategyRunKey)ToggleOrders();
            else if(kb.cKey.wasPressedThisFrame&&lessonTarget==CameraKey)ToggleView();
            else if(kb.aKey.wasPressedThisFrame&&lessonTarget==AttackMoveKey)ArmAttackMove();
            else if(kb.hKey.wasPressedThisFrame&&lessonTarget==HoldPositionKey)HoldSquadPosition();
            else if(kb.pKey.wasPressedThisFrame&&lessonTarget==PatrolKey)ArmPatrol();
            else if(kb.homeKey.wasPressedThisFrame&&lessonTarget==OverviewKey)OverviewMap();
            else return false;
            return true;
        }

        void ResetControlGroups()
        {
            System.Array.Clear(controlGroups,0,controlGroups.Length);
            System.Array.Clear(baseGroups,0,baseGroups.Length);
            activeControlGroup=lastRecall=-1;
        }

        void ControlGroupInput(Keyboard keyboard)
        {
            if(pressed||pinching||keyboard.altKey.isPressed)return;
            for(int number=0;number<controlGroups.Length;number++)
            {
                var digit=number==0?Key.Digit0:Key.Digit1+(number-1);
                if(!keyboard[digit].wasPressedThisFrame&&!keyboard[Key.Numpad0+number].wasPressedThisFrame)continue;
                if(keyboard.ctrlKey.isPressed)AssignControlGroup(number);
                else if(keyboard.shiftKey.isPressed)AssignControlGroup(number,append:true);
                else RecallControlGroup(number);
                return;
            }
            if(keyboard.anyKey.wasPressedThisFrame)lastRecall=-1;
        }

        void PruneGroup(int number)
        {
            controlGroups[number]?.RemoveAll(u=>u.hp<=0||u.team!=LocalSide);
            baseGroups[number]?.RemoveAll(b=>b.team!=LocalSide);
        }
        void AssignControlGroup(int number,bool append=false)
        {
            lastRecall=-1;
            lastTap=null;
            PruneGroup(number);
            if(RallySelected)
            {
                if(append&&controlGroups[number]?.Count>0)
                {
                    Notice(GameText.F($"{number}번은 유닛 부대입니다. Ctrl + {number} 키로 기지를 대신 지정하세요."));
                    return;
                }
                var sites=baseGroups[number]??=new List<StrategyBase>();
                if(!append)sites.Clear();
                controlGroups[number]=null;
                int before=sites.Count;
                if(ShowProduction)
                {
                    if(!sites.Contains(workshop))sites.Add(workshop);
                }
                else foreach(var b in pickedBases)if(b.team==LocalSide&&!sites.Contains(b))sites.Add(b);
                if(sites.Count==(ShowProduction?1:pickedBases.Count))activeControlGroup=number;
                Notice(append&&before==sites.Count?GameText.F($"이미 {number}번에 지정한 기지입니다."):
                    sites.Count==1?GameText.F($"{number}번 지정   ·   {GameText.T(sites[0].name)}"):GameText.F($"{number}번 지정   ·   기지 {sites.Count}곳"));
                sound.SelectCard();
                return;
            }
            if(!pickedUnits.Exists(u=>u.team==LocalSide&&u.hp>0))
            {
                Notice(GameText.T("먼저 아군 유닛이나 기지를 선택하세요."));
                return;
            }
            if(append&&baseGroups[number]?.Count>0)
            {
                Notice(GameText.F($"{number}번은 기지입니다. Ctrl + {number} 키로 유닛을 대신 지정하세요."));
                return;
            }
            baseGroups[number]=null;
            var members=controlGroups[number]??=new List<StrategyUnit>();
            if(!append)members.Clear();
            int previous=members.Count;
            var existing=previous>0?new HashSet<StrategyUnit>(members):null;
            foreach(var u in pickedUnits)
                if(u.team==LocalSide&&u.hp>0&&(existing==null||existing.Add(u)))members.Add(u);
            // Appending edits the saved formation without expanding the live selection.
            if(members.Count==pickedUnits.Count)activeControlGroup=number;
            int added=members.Count-previous;
            Notice(!append?GameText.F($"{number}번 부대 지정   ·   {members.Count}개 유닛"):
                added==0?GameText.F($"이미 {number}번 부대에 포함된 유닛입니다."):
                GameText.F($"{number}번 부대에 {added}기 추가   ·   총 {members.Count}기"));
            sound.SelectCard();
        }

        void RecallControlGroup(int number)
        {
            PruneGroup(number);
            var members=controlGroups[number];
            var sites=baseGroups[number];
            if(!(members?.Count>0)&&!(sites?.Count>0))
            {
                lastRecall=-1;
                Notice(GameText.F($"{number}번이 비어 있습니다.   Ctrl + {number} 키로 지정하세요."));
                return;
            }
            float now=Time.unscaledTime;
            bool focus=lastRecall==number&&now-lastRecallTime<=GroupDoubleTap;
            ClearCommand();
            lastTap=null;
            if(sites?.Count==1)
            {
                workshop=sites[0];
                baseSelected=true;
            }
            else if(sites?.Count>1)
            {
                pickedBases.AddRange(sites);
                group=Selection.Bases;
            }
            else pickedUnits.AddRange(members);
            activeControlGroup=number;
            lastRecall=focus?-1:number;
            lastRecallTime=now;
            if(focus)CenterControlGroup();
            TutorialRecall(number);
            SelectionRadio();
            sound.SelectCard();
        }

        void CenterControlGroup()
        {
            if(view.ShipView)view.FollowShip(null);
            if(view.CampaignZoom<1.5f)view.ZoomMap(2.15f/view.CampaignZoom,CampaignArea.center,ui);
            if(RallySelected)
            {
                view.CenterMap((ShowProduction?workshop:pickedBases[0]).tile.center);
                return;
            }
            Vector3 center=Vector3.zero;
            foreach(var u in pickedUnits)center+=u.Position;
            center/=pickedUnits.Count;
            // Widely separated squads can have an empty midpoint. Keep at
            // least one of their members in the middle of the viewport.
            var nearest=squad.Position;
            foreach(var u in pickedUnits)
                if((u.Position-center).sqrMagnitude<(nearest-center).sqrMagnitude)nearest=u.Position;
            view.CenterMap((nearest-center).sqrMagnitude>16?nearest:center);
        }

        enum PointCommand { None, AttackMove, Patrol, Hold, Ballistic, Tactical }
        StrategyTile confirmedStrike;
        PointCommand CurrentPoint=>pressedPoint==PointCommand.None?armedPoint:pressedPoint;
        bool TargetingStrike=>CurrentPoint is PointCommand.Ballistic or PointCommand.Tactical;
        void ArmStrike(bool tactical)
        {
            if(!CanCommand||!ShowProduction)return;
            var error=strategy.StrikeCheck(workshop,LocalSide,tactical);
            if(error!=null){Notice(GameText.T(error));return;}
            confirmedStrike=null;
            ArmPoint(tactical?PointCommand.Tactical:PointCommand.Ballistic);
        }
        void AimStrike(PointCommand command,StrategyTile tile)
        {
            if(!ShowProduction)return;
            bool tactical=command==PointCommand.Tactical;
            if(!strategy.Visible(tile)){Notice(GameText.T("시야 안의 목표를 선택하세요."));return;}
            if(tactical&&tile!=confirmedStrike)
            {
                confirmedStrike=tile;
                ArmPoint(command);
                return;
            }
            if(RemotePlayer)lan.Strike(workshop,tile,tactical);
            else if(!strategy.LaunchStrike(workshop,tile,LocalSide,tactical))
            {
                Notice(GameText.T(strategy.Error));
                return;
            }
            sound.Beacon(true);
        }
        PointCommand armedPoint,pressedPoint,extendingRally;
        bool queuePoint,extendingPatrol;
        bool TargetingPoint=>armedPoint!=PointCommand.None||pressedPoint!=PointCommand.None;
        bool TargetingHold=>armedPoint==PointCommand.Hold||pressedPoint==PointCommand.Hold;
        bool TargetingPatrol=>armedPoint==PointCommand.Patrol||pressedPoint==PointCommand.Patrol;
        bool CanPatrol=>RallySelected||squad?.team==LocalSide;
        bool CanExtendPatrol=>squad?.team==LocalSide&&(extendingPatrol||pickedUnits.Exists(u=>u.Patrolling));
        bool RallySelected=>ShowProduction||group==Selection.Bases;
        PointCommand RallyExtension()
        {
            if(!RallySelected)return PointCommand.None;
            // Consecutive clicks can arrive before the host sends the first waypoint back.
            if(extendingRally!=PointCommand.None)return extendingRally;
            if(ShowProduction?workshop.rallyPatrol:pickedBases.TrueForAll(b=>b.rallyPatrol))return PointCommand.Patrol;
            if(ShowProduction?workshop.rallyAttackMove:pickedBases.TrueForAll(b=>b.rallyAttackMove))return PointCommand.AttackMove;
            return PointCommand.None;
        }
        bool CanAttackMove=>RallySelected||squad?.team==LocalSide&&pickedUnits.Exists(u=>u.hp>0&&!u.Support);
        void ArmPatrol()
        {
            if(!CanCommand||!CanPatrol)return;
            if(RallySelected&&RemotePlayer&&!lan.SupportsRallyPatrol){Notice(GameText.T("생산 부대 순찰은 최신 버전의 호스트가 필요합니다."));return;}
            if(RemotePlayer&&!lan.SupportsPatrol){Notice(GameText.T("순찰은 최신 버전의 호스트가 필요합니다."));return;}
            ArmPoint(PointCommand.Patrol);
        }
        void ArmAttackMove()
        {
            if(!CanCommand||!CanAttackMove)return;
            if(RallySelected&&RemotePlayer&&!lan.SupportsRallyAttackMove){Notice(GameText.T("생산 부대 공격 이동은 최신 버전의 호스트가 필요합니다."));return;}
            if(RemotePlayer&&!lan.SupportsAttackMove){Notice(GameText.T("공격 이동은 최신 버전의 호스트가 필요합니다."));return;}
            ArmPoint(PointCommand.AttackMove);
        }
        void ArmPoint(PointCommand command)
        {
            armedPoint=command;
            queuePoint=Keyboard.current?.shiftKey.isPressed==true;
            lastTap=null;
            toast=null;
            sound.SelectCard();
        }
        bool groupButton,boardPress,pinching,confirmDisband,baseSelected;
        Vector2 previousPoint,pinchCenter;
        float pinchDistance,lastTapTime;
        // Compare unit identity, even when it moves to another hex between clicks.
        object lastTap;
        bool lastTouch;
        bool CanCommand=>!SurvivalOver&&!briefing&&!strategyPaused&&!strategy.Finished&&!confirmDisband;
        bool ShowProduction=>baseSelected&&workshop?.team==LocalSide;
        bool OverEvacuation(Vector2 p)=>CanSetEvacuation&&EvacuationKey.Contains(p);
        bool OnBoard(Vector2 p)=>!radarPress&&CampaignArea.Contains(p)&&!ArmyKey.Contains(p)&&!BasesKey.Contains(p)&&!HelpKey.Contains(p)&&!CameraKey.Contains(p)&&!OverEvacuation(p)&&!nukePanel.Contains(p)&&!OverRadar(p)&&!OverGroupSlot(p)&&!(tutorialActive&&TutorialRect.Contains(p));

        void FocusIncomingNuke(MissileStrike warning)
        {
            if(!CanCommand)return;
            // A LAN update can replace the strike between press and release.
            foreach(var s in strategy.strikes)
            {
                if(s.team!=warning.team||s.start!=warning.start||!strategy.IncomingNuke(s))continue;
                CancelGesture();
                view.StopStrikeCamera();
                view.FollowShip(null);
                if(view.CampaignZoom<2.15f)view.ZoomMap(2.15f/view.CampaignZoom,CampaignArea.center,ui);
                view.CenterMap(s.target.center);
                return;
            }
        }

        void PickAtRiskUnits()
        {
            if(!CanCommand)return;
            // Recheck the live forecast in case a unit reached safety while the button was held.
            view.RefreshEvacuations(strategy);
            bool first=true;
            foreach(var u in strategy.Units)
            {
                if(u.hp<=0||u.team!=LocalSide||!view.LateEvacuation(u))continue;
                if(first)
                {
                    CancelGesture();
                    view.StopStrikeCamera();
                    ClearCommand();
                    first=false;
                }
                pickedUnits.Add(u);
            }
            if(!first){SelectionRadio();sound.SelectCard();}
        }
        void ClearCommand()=>ResetCommand(keepUnits:false);
        void ResetCommand(bool keepUnits)
        {
            activeControlGroup=lastRecall=-1;
            armedPoint=pressedPoint=PointCommand.None;
            extendingRally=PointCommand.None;
            extendingPatrol=false;
            if(!keepUnits)pickedUnits.Clear();
            stackPage=0;
            pickedBases.Clear();
            group=Selection.None;
            baseSelected=false;
            confirmDisband=false;
            toast=null;
        }
        void PickUnit(StrategyUnit unit)
        {
            if(unit==null||unit.hp<=0)return;
            ClearCommand();
            pickedUnits.Add(unit);
            if(view.ShipView&&FriendlyShip(unit))view.FollowShip(unit);
            SelectionRadio();
            sound.SelectCard();
        }
        void ClickUnit(StrategyUnit unit)
        {
            if(unit?.team!=LocalSide||unit.hp<=0)return;
            if(unitClick==UnitClick.Normal){PickUnit(unit);return;}
            lastTap=null;
            if(unitClick==UnitClick.SameKind){PickVisibleKind(unit);return;}
            // Edit only the live selection, never a saved control group.
            ResetCommand(keepUnits:squad?.team==LocalSide);
            if(!pickedUnits.Remove(unit))pickedUnits.Add(unit);
            SelectionRadio();
            sound.SelectCard();
        }
        void PickVisibleKind(StrategyUnit clicked)
        {
            ClearCommand();
            foreach(var u in strategy.Units)
            {
                if(u.team!=LocalSide||u.kind!=clicked.kind||u.hp<=0)continue;
                // Aircraft can be far from the hex marking their assigned patrol.
                if(!view.HasStrategyActor(u)||!OnBoard(view.StrategyPoint(ui,u)))continue;
                if(u==clicked)pickedUnits.Insert(0,u);
                else pickedUnits.Add(u);
            }
            if(pickedUnits.Count==0){Notice(GameText.T("화면에 보이는 아군 유닛이 없습니다."));return;}
            Notice(GameText.F($"{GameText.T(Rules.Name(clicked.kind))}   ·   화면 내 {pickedUnits.Count}기 선택"));
            SelectionRadio();
            sound.SelectCard();
        }
        void PickStack(StrategyTile tile)
        {
            ClearCommand();
            foreach(var u in strategy.Units)if(u.team==LocalSide&&u.Location==tile)pickedUnits.Add(u);
            if(squad==null&&tile.site?.team==LocalSide)SelectBase(tile.site);
            else {SelectionRadio();sound.SelectCard();}
        }
        void ToggleBaseSelection(StrategyBase site)
        {
            if(site?.team!=LocalSide)return;
            if(!RallySelected){SelectBase(site);return;}
            if(ShowProduction)
            {
                var first=workshop;
                ClearCommand();
                if(first==site)return;
                pickedBases.Add(first);
                group=Selection.Bases;
            }
            if(!pickedBases.Remove(site))pickedBases.Add(site);
            activeControlGroup=lastRecall=-1;
            if(pickedBases.Count==0)ClearCommand();
            else if(pickedBases.Count==1)SelectBase(pickedBases[0]);
            else sound.SelectCard();
        }
        void PickGroup(bool bases)
        {
            ClearCommand();
            if(bases)
            {
                foreach(var b in strategy.Bases)if(b.team==LocalSide)pickedBases.Add(b);
                if(pickedBases.Count>0)group=Selection.Bases;
            }
            else
            {
                foreach(var u in strategy.Units)if(u.team==LocalSide)pickedUnits.Add(u);
                if(squad!=null)group=Selection.Armies;
            }
            if(group==Selection.None)Notice(GameText.T("명령할 수 있는 부대가 없습니다."));
            else {SelectionRadio();sound.SelectCard();}
        }

        bool HandlePinch()
        {
            var screen=Touchscreen.current;
            if(screen==null)return false;
            int count=0;
            Vector2 a=default,b=default;
            foreach(var t in screen.touches)
            {
                if(!t.press.isPressed)continue;
                if(count++==0)a=ui.ScreenPoint(t.position.ReadValue());
                else {b=ui.ScreenPoint(t.position.ReadValue());break;}
            }
            if(count<2)
            {
                if(!pinching)return false;
                if(count==0)pinching=false;
                return true;
            }
            CancelGesture();
            ui.down=false;
            float distance=Vector2.Distance(a,b);
            Vector2 center=(a+b)*.5f;
            if(pinching&&CanCommand&&pinchDistance>1&&CampaignArea.Contains(center))
            {
                view.ZoomMap(distance/pinchDistance,pinchCenter,ui);
                view.PanMap(pinchCenter-center);
            }
            pinchCenter=center;pinchDistance=distance;pinching=true;
            return true;
        }

        StrategyTile TargetAt(Vector2 p,out StrategyUnit hit)
        {
            hit=null;
            if(!OnBoard(p))return null;
            foreach(var b in strategy.Bases)
                if(StrategyTag(b).Contains(p))return b.tile;
            foreach(var u in strategy.Units)
                if(JoinTarget(u)&&JoinMarker(u).Contains(p)){hit=u;return u.Location;}
            hit=view.StrategyPick(strategy,ui,p);
            if(hit!=null)return hit.Location;
            // The raised model and the hex underneath both accept a pointer.
            foreach(var b in strategy.Bases)
            {
                var d=(p-view.OnScreen(ui,b.tile.center))/view.ScaleAt(ui,b.tile.center);
                if(Mathf.Abs(d.x)<.62f&&d.y>-.89f&&d.y<.25f)return b.tile;
            }
            var tile=view.StrategyCell(strategy,ui,p);
            if(tile!=null&&tile.site==null)
                foreach(var u in strategy.Units)
                    if(u.team==LocalSide&&u.Location==tile){hit=u;break;}
            return tile;
        }
        void StrategyPress(Vector2 p,BoxMode box)
        {
            lastRecall=-1;
            previousPoint=p;
            boxMode=BoxMode.None;
            strategyDrag=null;dragBase=null;
            boardPress=groupButton=radarPress=false;
            if(!CanCommand)return;
            if(OverEvacuation(p)||nukePanel.Contains(p)){lastTap=null;return;}
            bool radar=showRadar&&RadarArea.Contains(p);
            pressedPoint=OnBoard(p)||radar?armedPoint:PointCommand.None;
            armedPoint=PointCommand.None;
            modifiedBase=null;
            if(pressedPoint==PointCommand.None&&box==BoxMode.Add&&(OnBoard(p)||radar))
            {
                if(!radar&&squad==null)
                {
                    var candidate=TargetAt(p,out var occupant);
                    if(occupant==null&&candidate?.site?.team==LocalSide)modifiedBase=candidate.site;
                }
                if(modifiedBase==null)pressedPoint=RallyExtension();
            }
            extendingRally=PointCommand.None;
            if(pressedPoint==PointCommand.None&&radar&&box==BoxMode.Add&&CanExtendPatrol)
                pressedPoint=PointCommand.Patrol;
            if(pressedPoint!=PointCommand.None){queuePoint|=box==BoxMode.Add;button=null;return;}
            // Capture the entire gesture, even if the pointer leaves the minimap.
            if(showRadar&&RadarFrame.Contains(p))
            {
                button=null;
                lastTap=null;
                radarPress=true;
                if(view.ShipView)view.FollowShip(null);
                if(view.CampaignZoom<1.5f)view.ZoomMap(2.15f/view.CampaignZoom,CampaignArea.center,ui);
                sound.Click();
                return;
            }
            if(ArmyKey.Contains(p)||BasesKey.Contains(p))
            {
                lastTap=null;
                button=null;
                groupButton=true;
                PickGroup(BasesKey.Contains(p));
                return;
            }
            if(button!=null||!OnBoard(p)){lastTap=null;return;}
            boardPress=true;
            if(unitClick!=UnitClick.Normal)
            {
                // Wait for release to distinguish a click from a selection box.
                // Keep the pressed unit even if it moves under the pointer.
                lastTap=null;
                boxMode=box;
                TargetAt(p,out modifiedPress);
                return;
            }
            if(group!=Selection.None)return;
            var tile=TargetAt(p,out var hit);
            if(hit?.team==LocalSide)strategyDrag=hit;
            else if(tile?.site?.team==LocalSide)dragBase=tile.site;
            else boxMode=box;
        }
        void SetBoxBounds(Vector2 p,Rect area)
        {
            var end=Vector2.Max(area.min,Vector2.Min(area.max,p));
            var lo=Vector2.Min(press,end);
            var hi=Vector2.Max(press,end);
            selectionBox=Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }
        void UpdateSelectionBox(Vector2 p)
        {
            SetBoxBounds(p,CampaignArea);
            boxMembers.Clear();
            foreach(var u in strategy.Units)
            {
                if(u.team!=LocalSide||u.hp<=0)continue;
                var center=view.StrategyPoint(ui,u);
                bool inside=selectionBox.Contains(center)&&OnBoard(center);
                if(!inside&&u.Air)
                {
                    var station=view.StationPoint(ui,u);
                    inside=selectionBox.Contains(station)&&OnBoard(station);
                }
                if(inside||boxMode==BoxMode.Add&&pickedUnits.Contains(u))boxMembers.Add(u);
            }
        }
        bool HasDragSource=>group!=Selection.None||strategyDrag!=null||dragBase!=null;
        void StrategyMove(Vector2 p)
        {
            if(!CanCommand||GuidedPlay&&lessonInput!=LessonInput.Drag)return;
            if(radarPress){view.CenterMap(RadarPosition(p));return;}
            if(!boardPress&&!groupButton)return;
            if(!dragging)
            {
                if((p-press).sqrMagnitude<100)return;
                dragging=true;
                lastTap=null;
                if(strategyDrag?.hp>0&&!pickedUnits.Contains(strategyDrag))PickUnit(strategyDrag);
                if(dragBase?.team==LocalSide)SelectBase(dragBase);
            }
            if(DrawingBox)UpdateSelectionBox(p);
            else if(!HasDragSource&&!groupButton)view.PanMap(previousPoint-p);
            previousPoint=p;
        }
        void StrategyRelease(Vector2 p)
        {
            if(pressedPoint!=PointCommand.None)
            {
                var command=pressedPoint;
                pressedPoint=PointCommand.None;
                bool minimap=showRadar&&RadarArea.Contains(p);
                if(!CanCommand||!minimap&&!OnBoard(p))return;
                if(command is PointCommand.Ballistic or PointCommand.Tactical)
                {
                    AimStrike(command,minimap?RadarTargetAt(p,out _):TargetAt(p,out _));
                    return;
                }
                if(RallySelected)
                {
                    var destination=minimap?RadarTargetAt(p,out _):TargetAt(p,out _);
                    SetProductionRally(destination,null,queuePoint,attackMove:command==PointCommand.AttackMove,
                        patrol:command==PointCommand.Patrol,hold:command==PointCommand.Hold);
                }
                else if(command==PointCommand.Patrol&&CanPatrol)DropPatrol(p,minimap,queuePoint);
                else if(command==PointCommand.AttackMove&&CanAttackMove)DropOrder(p,minimap,true,append:queuePoint);
                return;
            }
            if(!CanCommand||!boardPress&&!groupButton)return;
            if(DrawingBox)
            {
                ClearCommand();
                pickedUnits.AddRange(boxMembers);
                if(squad!=null){SelectionRadio();sound.SelectCard();}
                return;
            }
            if(dragging)
            {
                if(HasDragSource&&OnBoard(p)&&strategyDrag?.hp!=0)DropOrder(p);
                return;
            }
            if(groupButton||!OnBoard(p))return;
            if(unitClick==UnitClick.Toggle&&modifiedBase!=null)
            {
                ToggleBaseSelection(modifiedBase);
                return;
            }
            if(unitClick==UnitClick.Toggle&&modifiedPress==null&&CanExtendPatrol)
            {
                DropPatrol(p,false,true);
                return;
            }
            if(unitClick!=UnitClick.Normal){ClickUnit(modifiedPress);return;}
            var tile=TargetAt(p,out var hit);
            bool touch=Pointer.current is Touchscreen;
            if(group==Selection.Armies&&tile!=null){lastTap=null;DropOrder(p);return;}
            // A flying target can cross the pointer between press and release.
            if(strategyDrag?.kind==Kind.Fighter&&strategyDrag.hp>0)hit=strategyDrag;
            object tapped=hit?.team==LocalSide?hit:hit==null&&tile?.site?.team==LocalSide?tile.site:null;
            if(tapped!=null&&tapped==lastTap&&touch==lastTouch&&Time.unscaledTime-lastTapTime<=GroupDoubleTap)
            {
                lastTap=null;
                if(hit!=null)PickVisibleKind(hit);
                else PickStack(tile);
                return;
            }
            lastTap=tapped;lastTapTime=Time.unscaledTime;lastTouch=touch;
            if(hit?.team==LocalSide){PickUnit(hit);return;}
            if(tile?.site?.team==LocalSide&&hit==null){SelectBase(tile.site);return;}
            if(tile!=null&&(group==Selection.Bases||squad?.team==LocalSide)){DropOrder(p);return;}
            if(hit!=null)PickUnit(hit);else ClearCommand();
        }

        Kind DispatchKind(StrategyTile tile,StrategyUnit enemy)=>
            enemy?.Air==true?Kind.AA:tile.terrain==GroundType.Water?Kind.Frigate:Kind.Infantry;
        void DropPatrol(Vector2 point,bool minimap,bool append)
        {
            var tile=minimap?RadarTargetAt(point,out _):TargetAt(point,out _);
            if(tile==null)return;
            if(RemotePlayer)
            {
                if(!lan.SupportsPatrol){Notice(GameText.T("순찰은 최신 버전의 호스트가 필요합니다."));return;}
                lan.Patrol(pickedUnits,tile,append);
            }
            else if(strategy.Patrol(pickedUnits,tile,append)==0)
            {
                Notice(pickedUnits.Count==1?strategy.Error:GameText.T("순찰할 수 있는 지점을 선택하세요."));
                sound.Beacon(true);
                return;
            }
            extendingPatrol=true;
            if(append)OrderRadio("Waypoint");
            else OrderRadio("Patrol",2);
            if(minimap)
            {
                radarAttack=false;
                radarDestination=tile;
                radarMarkUntil=Time.unscaledTime+1.2f;
            }
            Notice(append?GameText.T("순찰 지점 추가   ·   Shift+S로 마지막 예약 취소"):GameText.T("순찰   ·   Shift + 지면 클릭으로 지점 추가"));
            sound.Place(view.Pan(tile.center));
        }
        void DropOrder(Vector2 point,bool minimap=false,bool attackMove=false,bool append=false,bool rightClick=false)
        {
            StrategyUnit hit;
            var tile=minimap?RadarTargetAt(point,out hit):TargetAt(point,out hit);
            if(tile==null)return;
            if(attackMove&&append&&EnemySide(hit?.team))attackMove=false;
            if(attackMove)hit=null;
            bool attack=minimap&&!attackMove&&(hit!=null||EnemySide(tile.site?.team));
            if(rightClick&&minimap&&hit==null&&tile.site==null)
            {
                // Enemy dots and base icons retain their usual priority.
                for(int i=strategy.Units.Count-1;i>=0;i--)
                {
                    var ally=strategy.Units[i];
                    if(ally.team==LocalSide&&ally.Location==tile&&!pickedUnits.Contains(ally)){hit=ally;break;}
                }
            }
            confirmDisband=false;
            bool dispatching=group==Selection.Bases||dragBase!=null;
            int sent=0,total=0;
            string issue=null;
            if(dispatching)
            {
                var enemy=EnemySide(hit?.team)?hit:null;
                var kind=DispatchKind(tile,enemy);
                void Dispatch(StrategyBase b)
                {
                    total++;
                    if(RemotePlayer)
                    {
                        lan.Recruit(b,kind,tile,enemy,group==Selection.None);
                        sent++;
                        return;
                    }
                    var job=strategy.QueueProduction(b,kind,LocalSide,tile,enemy);
                    if(job==null){issue=strategy.Error;return;}
                    if(group==Selection.None)
                    {
                        SelectBase(b);
                        job.completed=ProductionReady;
                    }
                    else job.completed=(_,unit)=>ProductionRadio(unit);
                    sent++;
                }
                if(group==Selection.Bases)foreach(var b in pickedBases)Dispatch(b);
                else Dispatch(dragBase);
                if(sent>0)sound.Purchase();
            }
            else if(squad?.team==LocalSide)
            {
                if(append&&RemotePlayer&&!lan.SupportsOrderQueue){Notice(GameText.T("명령 예약은 최신 버전의 호스트가 필요합니다."));return;}
                if(!minimap&&!append&&group==Selection.None&&pickedUnits.Count==1&&strategy.CanJoin(squad,hit)&&JoinMarker(hit).Contains(point))
                {
                    if(RemotePlayer){lan.JoinUnits(squad,hit);UnitRadio("Join");return;}
                    if(strategy.Join(squad,hit)){UnitRadio("Join");Notice(GameText.T("합류를 위해 이동합니다."));sound.Place(view.Pan(tile.center));}
                    else Notice(GameText.T("합류할 경로가 없습니다."));
                    return;
                }
                if(rightClick&&hit?.team==LocalSide&&pickedUnits.Exists(u=>!u.Support))
                {
                    if(pickedUnits.Count==1&&squad==hit)return;
                    if(RemotePlayer)
                    {
                        if(!lan.SupportsEscort){Notice(GameText.T("호위는 최신 버전의 호스트가 필요합니다."));return;}
                        lan.Escort(pickedUnits,hit,append);
                    }
                    else if(strategy.Escort(pickedUnits,hit,append)==0)
                    {
                        Notice(strategy.Error??GameText.T("이 부대는 호위할 수 없습니다."));
                        sound.Beacon(true);
                        return;
                    }
                    extendingPatrol=false;
                    OrderRadio("Escort",2);
                    Notice(GameText.T(Rules.Name(hit.kind))+(append?GameText.T(" 호위 예약"):GameText.T(" 호위   ·   적과 교전 후 복귀합니다.")));
                    sound.Place(view.Pan(tile.center));
                    return;
                }
                var recipients=pickedUnits;
                if((attack&&(hit!=null||tile.site.HP>0))||(append&&EnemySide(hit?.team)))
                {
                    var targetKind=hit?.kind??Kind.HQ;
                    recipients=pickedUnits.FindAll(u=>Rules.CanAttack(u.kind,targetKind));
                    if(recipients.Count==0)
                    {
                        Notice(GameText.T("선택한 부대로는 이 목표를 공격할 수 없습니다."));
                        sound.Beacon(true);
                        return;
                    }
                }
                total=recipients.Count;
                bool enter=dragging&&strategy.MoveIntoBase(tile);
                if(RemotePlayer)
                {
                    lan.Move(recipients,tile,hit,total>1||group==Selection.Armies,enter,attackMove,append);
                    sent=total;
                }
                else if(total>1||group==Selection.Armies)
                {
                    foreach(var order in strategy.PlanRally(recipients,tile,hit,direct:!enter,append:append))
                        if(strategy.Order(order.unit,order.dest,order.focus,direct:!enter&&order.dest==tile,attackMove:attackMove,append:append,waypoint:tile))sent++;
                }
                else if(strategy.Order(recipients[0],tile,StrategyMatch.AttackTarget(recipients[0],tile,hit,append),direct:!enter,attackMove:attackMove,append:append))sent++;
                else issue=strategy.Error;
            }
            if(sent==0){Notice(issue??GameText.T("명령을 수행할 수 없습니다."));sound.Beacon(true);OrderRadio("Denied");return;}
            extendingPatrol=false;
            if(minimap)
            {
                radarAttack=attackMove||attack;
                radarDestination=tile;
                radarMarkUntil=Time.unscaledTime+1.2f;
            }
            bool needInfantry=!dispatching&&!(append&&EnemySide(hit?.team))&&tile.site!=null&&tile.site.team!=LocalSide&&!pickedUnits.Exists(u=>u.CanCapture);
            if(dispatching)OrderRadio(RemotePlayer?"Received":"Queue");
            else if(needInfantry)OrderRadio("NeedInfantry");
            else if(append)OrderRadio("Waypoint");
            else if(attackMove)OrderRadio("Advance",2);
            else if(squad.Support)UnitRadio(hit?.team==LocalSide?"Attack":"Move");
            else UnitRadio(EnemySide(hit?.team)||EnemySide(tile.site?.team)?"Attack":"Move");
            if(group!=Selection.None&&!attackMove&&(!append||dispatching))ClearCommand();
            toast=null;
            if(needInfantry)Notice(GameText.T("기지를 점령하려면 보병을 보내세요."));
            else if(append&&!dispatching)
            {
                string action=attackMove?GameText.T("공격 이동"):EnemySide(hit?.team)?GameText.T("공격"):GameText.T("이동");
                Notice(GameText.F($"{action} 예약   ·   {sent}개 부대"));
            }
            else if(attackMove)Notice(GameText.F($"공격 이동   ·   {sent}개 부대"));
            else if(dispatching)Notice(GameText.F($"생산 후 출격 예약   ·   {sent} / {total}개 기지"));
            else if(total>1&&!RemotePlayer)Notice(GameText.F($"{total}개 부대 중 {sent}개 부대에 명령을 전달했습니다."));
            sound.Place(view.Pan(tile.center));
        }
    }
}
