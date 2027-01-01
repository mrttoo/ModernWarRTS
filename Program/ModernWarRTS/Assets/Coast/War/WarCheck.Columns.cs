#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace Coast
{
    sealed partial class WarScreen
    {
        internal void CheckColumns(Action<int> capture,string output)
        {
            void Check(bool ok,string what)
            {
                if(!ok)throw new InvalidOperationException($"War columns {what}, selected {column}, {tab}, {note}, {game?.Error}");
            }
            void Tap(float x,float y)
            {
                var hit=ui.At(new Vector2(x,y));
                Check(hit!=null,$"missing HUD control {x} {y}");
                hit();Draw();
            }
            void Snap(int id){Draw();Draw();capture(id);}
            void Hover(int slot,int frame,bool label,Vector2? model=null)
            {
                int selected=column;
                var party=view.MapColumn(slot);
                ui.pointer=label?columnLabels[slot].center:model??Screen(party.X,party.Y);
                Array.Clear(expeditionCounts,0,expeditionCounts.Length);
                Snap(frame);
                Check(column==selected&&(ui.At(ui.pointer)!=null)==label,"hover preserves selection and click targets "+frame);
                CheckColumnInfo(party,frame);
                ui.pointer=Vector2.zero;Draw();
                Check(view.HoverRoute.Count==0,"clear column route on pointer exit");
            }
            void CheckColumnInfo(WarRun party,int frame)
            {
                var units=party.Squad.Where(u=>u.Health>0).ToArray();
                Check(units.Length>0&&expeditionCounts.Sum()==units.Length&&
                    units.GroupBy(u=>u.Kind).All(g=>expeditionCounts[g.Key]==g.Count()),"column composition "+frame);
                var route=view.HoverRoute;
                Check(route.Count>=2&&route[0]==new Vector2(party.X,party.Y),"route starts at marching unit "+frame);
                int index=1,step=party.Phase==3||party.ContactReturn?-1:1;
                for(int i=step<0?party.Leg-1:party.Leg;i>=0&&i<party.Path.Count;i+=step)
                {
                    var next=new Vector2(party.Path[i].X,party.Path[i].Y);
                    if(next==route[index-1])continue;
                    Check(index<route.Count&&route[index]==next,"follow remaining waypoint "+i+" in "+frame);
                    index++;
                }
                Check(index==route.Count,"stop at column destination "+frame);
            }
            void PinnedFrame(int frame)
            {
                ui.pointer=Vector2.zero;
                Array.Clear(expeditionCounts,0,expeditionCounts.Length);
                Snap(frame);
                Check(view.HoverRoute.Count>1,"pinned route survives pointer exit "+frame);
            }
            void FollowFrame(int frame,Vector2 prior)
            {
                PinnedFrame(frame);
                Check(view.MapFocus==view.HoverRoute[0]&&view.MapFocus!=prior,
                    "camera follows moving pinned force "+frame);
            }
            void Unpin()
            {
                for(int y=180;y<660;y+=80)
                for(int x=248;x<X-50;x+=96)
                {
                    var p=new Vector2(x,y);
                    if(ui.At(p)!=null||FormationAt(p)!=null||routeLabel.Contains(p)||
                        view.PlayerMarkers.Any(m=>Vector2.Distance(p,ui.ScreenPoint(m.Pixel))<=m.Radius))continue;
                    ui.pointer=p;WorldClick(p);
                    ui.pointer=Vector2.zero;Draw();
                    Check(view.HoverRoute.Count==0&&observed==null,"blank map click releases pinned route");
                    return;
                }
                Check(false,"free map point for unpin");
            }
            void Select(int slot)
            {
                Tap(100,(current==3?160:240)+slot*68);
                Check(column==slot&&Run==C.RunAt(slot),"select "+slot);
            }
            void Primary()=>Tap(X+188,ui.H-70);

            StartSession(WarOnline.Local(testing:true));
            Check(Send("join",0,text:title),"found");
            Draw();W.NextOrders=W.End;W.Advance(W.Start+8*WarFront.DayMs);
            C.Stage=2;C.Rep=40;C.Gold=2840;
            C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=2,Level=1,X=7,Y=4});
            C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=3,Level=1,X=11,Y=0});
            C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=5,Level=1,X=5,Y=9});
            C.Units.Clear();
            foreach(int k in new[]{0,1,2,1,3,12,1,2,0,0})
                C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
            int[] Roster(int skip,int count)=>C.Units.Skip(skip).Take(count).Select(u=>u.Id).ToArray();
            Choose(4);Draw();
            Check(Send("march",4,-1,-1,ids:Roster(4,2)),"naval escort");
            Draw();Select(1);
            Choose(2);Draw();
            Check(Send("march",2,-1,-1,ids:Roster(6,4)),"recapture");
            Draw();

            // Only the enemy patrol is staged. It travels the actual recapture
            // route in reverse, meeting the leading group before its objective.
            const int travel=118000;
            var enemy=new WarExpedition{Seat=32,Mission=3,Count=6,Kind=1,Start=Now,
                End=Now+travel,Travel=travel,Path=Run.Path.AsEnumerable().Reverse().ToList()};
            W.Seats[enemy.Seat].Arrival=enemy.End;W.Seats[enemy.Seat].Mission=enemy.Mission;
            W.NextArrival=Math.Min(W.NextArrival,enemy.End);
            W.Expeditions.Add(enemy);
            W.Advance(Now+18000);Draw();Select(2);
            Choose(3);Draw();
            Check(squad.OrderBy(id=>id).SequenceEqual(Roster(0,4).OrderBy(id=>id)),"auto pick excludes deployed units");
            Tap(X+165,610);
            Check(tab==Tab.Dispatch,"third roster");
            view.FitRoute(Preview());Snap(110);
            Primary();Primary();
            Check(Run?.Mission==3&&Run.Phase==0,"third dispatch");
            W.Advance(Now+16000);
            game.CheckSave(output);
            var groups=Enumerable.Range(0,WarCompany.ColumnCount).Select(i=>C.RunAt(i)).ToArray();
            Check(groups.All(r=>r?.Phase==0&&r.Battle==null)&&groups.Select(r=>r.Mission).SequenceEqual(new[]{4,2,3})&&
                groups.SelectMany(r=>r.Squad).Select(u=>u.Id).Distinct().Count()==10,"three saved missions");
            Draw();
            view.FitPath(groups.Select(r=>new WarPoint(r.X,r.Y)).ToList());
            view.Frame(view.MapFocus.x,view.MapFocus.y,view.MapZoom*.73f);Snap(111);
            for(int i=0;i<groups.Length;i++)
            {
                var tag=columnLabels[i];
                Check(columnGoals[i]==WarData.Missions[groups[i].Mission]&&MarchTiming(groups[i]).left==groups[i].End-Now&&tag.width>0&&
                    !tag.Overlaps(routeLabel)&&!columnLabels.Take(i).Any(other=>tag.Overlaps(other)),
                    "distinct marching label "+i);
            }
            Hover(0,230,true);
            Hover(1,231,true);
            var ambush=new WarRun{Start=Now-10000,End=Now+10000,Duration=40000,Ambush=true};
            Check(MarchTiming(ambush)==(30000L,.25f),"arrival includes the road after a scheduled encounter");
            var second=columnLabels[1].center;
            var focus=view.MapFocus;
            float zoom=view.MapZoom;
            ui.pointer=second;
            Tap(second.x,second.y);
            Check(column==1&&Run==C.RunAt(1),"select second column by its marching label");
            Check(view.MapFocus==focus&&view.MapZoom==zoom,"first label click keeps the chart still");
            ui.pointer=Vector2.zero;Draw();
            CheckColumnInfo(Run,240);
            var before=view.HoverRoute[0];
            // Repeat at the original screen position, not the new label center.
            ui.pointer=second;
            if(ui.At(second)==null){WorldClick(second);Draw();}
            else Tap(second.x,second.y);
            Check(followingColumn&&view.MapFocus==before,"double-click label centers the selected column");
            W.Advance(Now+1000);
            PinnedFrame(240);
            CheckColumnInfo(Run,240);
            Check(view.HoverRoute[0]!=before,"pinned player route advances");
            Check(view.MapFocus==view.HoverRoute[0],"player label tracking advances");
            StopFollowingMarch();view.Pan(90,-20,0);
            focus=view.MapFocus;
            Draw();
            Check(view.MapFocus==focus&&view.MapFocus!=view.HoverRoute[0],"manual pan detaches without clearing pin");
            Unpin();

            // The visible patrol is a new instance after each practice snapshot.
            // A pin must keep following the same force without retaining stale data.
            var patrol=ActiveForce(enemy.Seat);
            Check(patrol!=null,"visible patrol before interception");
            var at=patrol.Sample(Now);
            view.Frame(at.X+2,at.Y+2,16);Draw();
            focus=view.MapFocus;
            ui.pointer=ui.ScreenPoint(view.ExpeditionPixel(patrol));
            Check(ui.At(ui.pointer)==null&&FormationAt(ui.pointer)==patrol,"NPC map marker clickable");
            WorldClick(ui.pointer);Draw();
            Check(observed==patrol&&view.HoverRoute.Count>1&&view.MapFocus==focus&&view.MapZoom==16,
                "first NPC click pins without moving the chart");
            before=view.HoverRoute[0];
            WorldClick(ui.pointer);ui.pointer=Vector2.zero;Draw();
            Check(view.MapFocus==before&&observed==patrol,"double-click centers NPC");
            W.Advance(Now+1000);game.CheckSave(output);
            PinnedFrame(241);
            var tracked=ActiveForce(enemy.Seat);
            Check(tracked!=null&&tracked!=patrol&&observed==tracked,"NPC pin follows refreshed expedition");
            var position=tracked.Sample(Now);
            var goal=tracked.Path.Last();
            Check(view.HoverRoute[0]!=before&&view.HoverRoute[0]==new Vector2(position.X,position.Y)&&
                view.HoverRoute.Last()==new Vector2(goal.X,goal.Y),"pinned NPC route advances to the same objective");
            Check(expeditionCounts.Sum()==tracked.Count&&WarNpcTactics.Column(W,tracked)
                .GroupBy(u=>u.Kind).All(g=>expeditionCounts[g.Key]==g.Count()),"pinned NPC composition");
            W.Advance(Now+1000);
            FollowFrame(251,before);
            Check(observed==tracked,"follow survives refreshed NPC record");
            Unpin();
            focus=view.MapFocus;
            W.Advance(Now+1000);Draw();
            Check(view.MapFocus==focus,"blank click stops following NPC");
            for(int i=0;i<120&&Run.ContactWith==0;i++)W.Advance(Now+1000);
            W.Advance(Now+750);Draw();
            Check(current==3&&Run.ContactWith==enemy.Seat+1&&WarRules.CanHelpColumn(C,2,1),"second column intercepted");
            var error=WarRules.ColumnAidError(W,C,2,1,out long travelTime);
            Check(error==null,"support route "+error);
            Snap(112);
            Tap(100,360);
            Check(current==1&&Run.Phase==2,"return to chart during battle");
            var secondToggle=SpectateSwitchRect(WatchGroup.Column2).center;
            Tap(secondToggle.x,secondToggle.y);
            ClickMarch(Vector2.zero,column,false,null);Draw();
            ClickMarch(Vector2.zero,column,false,null);Draw();
            Check(WatchColumns(true,false,true)&&column==1&&current==1&&followingColumn,"follow the second column on the chart");
            Snap(279);
            Primary();Draw();
            Check(current==3&&followingColumn&&!AutoWatchColumn,"manual battle view keeps the pin and preference");
            Tap(100,360);
            Tap(secondToggle.x,secondToggle.y);
            Select(1);
            Check(current==3&&Run.ContactWith==enemy.Seat+1,"reopen same battle");
            Tap(ui.W-90,278);
            Check(C.RunAt(2).AidDetour&&C.SuspendedAt(2)?.Mission==3&&C.RunAt(2).Duration==travelTime,
                "divert third column");
            Select(2);
            game.CheckSave(output);
            Check(Run.AidDetour&&C.SuspendedAt(2)?.Mission==3&&C.RunAt(1).Battle?.FieldClash==true,"saved detour");
            W.Advance((Run.Start+Run.End)/2);Draw();
            Check(current==1&&Run.Phase==0&&C.RunAt(1).Battle.AidCount==0,"support still on road");
            view.Frame(Run.X,Run.Y,17);Snap(113);
            Check(columnGoals[2]=="2부대 합류 지점"&&columnLabels[2].width>0,"support destination");
            Hover(2,232,false);
            Hover(1,237,false); // Another column, stopped by the bridge encounter.
            var follower=view.PlayerMarkers.First(m=>m.Slot==2&&!m.Fleet);
            Hover(2,238,false,ui.ScreenPoint(follower.Pixel));
            ui.pointer=ui.ScreenPoint(follower.Pixel);
            WorldClick(ui.pointer);Draw();
            WorldClick(ui.pointer);ui.pointer=Vector2.zero;Draw();
            Check(followingColumn&&column==2&&current==1,"follow the relief column en route");
            zoom=view.MapZoom;
            Snap(270);
            var thirdToggle=SpectateSwitchRect(WatchGroup.Column3).center;
            Tap(thirdToggle.x,thirdToggle.y);
            LoadAutoSpectate();
            Check(WatchColumns(true,true,false)&&AutoSpectate(WatchGroup.AlliedNpc)&&AutoSpectate(WatchGroup.EnemyNpc)&&
                followingColumn&&view.MapZoom==zoom,"only the tracked reinforcement opts out, battle host stays enabled");
            W.Advance(Run.End+500);Draw();
            Check(current==1&&Run.Phase==2&&chartOnly&&followingColumn&&view.MapZoom==zoom,
                "combat continues on the chart until auto-watch is re-enabled");
            Snap(271);
            var npcsOff=SpectateActionRect(WatchScope.Npcs,false).center;
            var npcsOn=SpectateActionRect(WatchScope.Npcs,true).center;
            Tap(npcsOff.x,npcsOff.y);
            Check(current==1&&followingColumn&&WatchColumns(true,true,false)&&
                !AutoSpectate(WatchGroup.AlliedNpc)&&!AutoSpectate(WatchGroup.EnemyNpc),
                "NPC group settings do not change the tracked reinforcement's preference");
            Tap(npcsOn.x,npcsOn.y);
            Check(current==1&&followingColumn&&chartOnly,"enabling NPCs does not open a player battle");
            Tap(secondToggle.x,secondToggle.y);
            Check(current==1&&followingColumn&&WatchColumns(true,false,false),"changing the host does not open a fight");
            Tap(thirdToggle.x,thirdToggle.y);
            Check(current==3&&Run.Phase==2&&C.RunAt(1).Battle.AidCount==1&&Run.Battle.AidCount==1&&
                Run.Battle.Actors.Count(a=>a.Support==C.Seat+1&&a.SupportColumn==2)==4,"joined encounter");
            Snap(262);
            int tick=Run.Battle.Ticks;
            game.CheckSave(output);
            W.Advance(Math.Min(C.RunAt(1).ContactEnd-1,Now+1800));Draw();
            Check(Run.Battle.Ticks>tick&&Run.Battle.Ticks==C.RunAt(1).Battle.Ticks&&
                C.SortieAt(1).Aid.Count==1&&C.RunAt(0).Mission==4,"saved joint battle");
            Snap(114);
            long finish=C.RunAt(1).ContactEnd;
            W.Advance(finish+1);Draw();
            Check(C.RunAt(1).ContactWith==0&&C.RunAt(2).Phase==3,"separate results");
            Check(current==1&&column==2&&followingColumn&&marchPin==MarchPin.Main&&view.MapZoom==zoom,
                "battle restores the tracked relief column and chart zoom");
            focus=view.MapFocus;
            W.Advance((Now+Run.End)/2);
            FollowFrame(263,focus);
            CheckColumnInfo(Run,263);
            Unpin();
            Check(!followingColumn,"manual release after automatic return");
            Tap(secondToggle.x,secondToggle.y);
            Check(WatchSettings(true,true,true),"restore all switches after shared encounter");
            Debug.Log("WarCheck player battle follow OK - reinforcement, live arena, snapshot, return and release");
            Check(columnGoals[2]=="경로 복귀 지점","return to original route");
            Hover(2,233,false);
            ui.pointer=Screen(Run.X,Run.Y);
            WorldClick(ui.pointer);Draw();
            before=view.HoverRoute[0];
            WorldClick(ui.pointer);
            PinnedFrame(242);
            CheckColumnInfo(Run,242);
            W.Advance(Now+1000);
            FollowFrame(250,before);
            CheckColumnInfo(Run,250);
            Unpin();
            Debug.Log("WarCheck route pins OK - player label and model, NPC tracking, moving snapshots, return and release");
            Debug.Log("WarCheck double-click OK - player label, returning column, NPC snapshot, manual pan and blank click");
            W.Advance(C.RunAt(2).End+1);Draw();
            Check(C.SuspendedAt(2)==null&&C.RunAt(2).Mission==3&&C.RunAt(1).Mission==2&&C.RunAt(0).Mission==4,
                "return to independent missions");
            Debug.Log($"WarCheck columns OK - three unique missions, private column 2 encounter, column 3 joined by tick {tick}, save, return");
            game.Dispose();
        }
    }
}
#endif
