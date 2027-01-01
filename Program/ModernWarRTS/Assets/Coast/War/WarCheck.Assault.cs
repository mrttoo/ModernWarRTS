#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace Coast
{
    sealed partial class WarScreen
    {
        internal void CheckAssault(Action<int> capture,string output)
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException($"War assault {step}, column {column}, phase {Run?.Phase}, {tab}, {note}, {game?.Error}");
            }
            void Tap(float x,float y)
            {
                var hit=ui.At(new Vector2(x,y));
                Check(hit!=null,$"missing control {x}, {y}");
                hit();Draw();
            }
            void MainAction()=>Tap(X+185,ui.H-70);
            void Snap(int id){Draw();Draw();capture(id);}
            void JointOrder(int slot)
            {
                Tap(100,490);
                Check(tab==Tab.Map&&column==slot&&site==0&&mission==1&&squad.Count==4,"copy assault objective "+slot);
                if(slot==2){view.FitRoute(Preview());Snap(120);}
                MainAction();
                Check(Run is {Phase:0,Site:0,Joint:true},"dispatch "+slot);
            }

            StartSession(WarOnline.Local(testing:true));
            Check(Send("join",0,text:title),"found company");
            Draw();W.NextOrders=W.End;W.Advance(W.Start+8*WarFront.DayMs);
            C.Stage=2;C.Rep=40;C.Gold=2840;
            C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=2,Level=1,X=7,Y=4});
            C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=5,Level=1,X=5,Y=9});
            C.Units.Clear();
            for(int i=0;i<3;i++)
                foreach(int k in new[]{0,1,2,0})C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
            W.Sites[0].Nation=1;
            int gold=C.Gold;
            safe=false;
            PickSite(0);Draw();MainAction();
            Check(Run is {Phase:0,Site:0,Mission:1},"first march");
            long start=Now,arrival=Run.End;
            W.Advance(start+2000);Draw();JointOrder(1);
            W.Advance(start+8200);Draw();JointOrder(2);
            long second=C.RunAt(1).End,third=C.RunAt(2).End;
            Check(second==arrival+2000&&third==arrival+8200&&W.Sites[0].Attacker==C.Seat,"independent ETAs");
            W.Advance(arrival-18000);
            game.CheckSave(output);
            Check(Enumerable.Range(0,3).SelectMany(i=>C.RunAt(i).Squad).Select(u=>u.Id).Distinct().Count()==12,
                "disjoint rosters after restore");
            Draw();Tap(100,240);
            Check(column==0&&current==1,"focus first arrival");
            view.Frame(Run.X,Run.Y,18);Snap(121);
            ClickMarch(Vector2.zero,column,false,null);Draw();
            ClickMarch(Vector2.zero,column,false,null);Draw();

            W.Advance(arrival);Draw();
            Check(current==2&&Run.Phase==1&&followingColumn,"tracking preserves manual deployment");
            MainAction();
            Check(current==3&&Run.Phase==2&&Run.Battle.AidCount==0&&followingColumn,"start one tracked battle");
            W.Advance(second-1);
            Check(C.RunAt(1).Phase==0&&Run.Battle.AidCount==0,"no early reinforcement");
            W.Advance(second+1000);Draw();
            Check(Run.Battle.AidCount==1&&C.RunAt(1).JoinedAssault&&C.RunAt(2).Phase==0,"first reinforcement");
            Snap(122);
            int tick=Run.Battle.Ticks;
            game.CheckSave(output);
            W.Advance(third+1000);Draw();
            Check(current==3&&Run.Battle.Ticks>tick&&Run.Battle.AidCount==2,"resume and receive last reinforcement");
            var record=C.SortieAt(0);
            Check(record.Aid.Count==2&&record.Aid[0].Column==1&&record.Aid[1].Column==2&&
                  record.Aid[0].Tick<record.Aid[1].Tick,"ordered waves");
            for(int i=1;i<=2;i++)
            {
                var wing=C.RunAt(i);
                Check(wing.JoinedAssault&&wing.Battle.Ticks==Run.Battle.Ticks&&
                      Run.Battle.Actors.Count(a=>a.Support==C.Seat+1&&a.SupportColumn==i)==4,"shared arena "+i);
            }
            Tap(100,160+2*68);
            Check(column==2&&current==3&&Run.Battle.Ticks==C.RunAt(0).Battle.Ticks,"switch to arriving column");
            Check(!followingColumn&&marchPin==MarchPin.None,"manual column change cancels the suspended camera");
            Snap(123);
            Tap(100,160);
            Check(column==0&&current==3,"switch to leader");
            var replay=record.Replay().Battle;
            record.AdvanceTo(replay,int.MaxValue);
            W.Advance(record.Start+replay.Ticks*(1000/WarCombat.Hz)+1);Draw();
            Check(Run.Phase==3&&Run.Won==replay.Win&&Run.Battle.Ticks==replay.Ticks,"one replayable result");
            W.Advance(Enumerable.Range(0,3).Max(i=>C.RunAt(i).End)+1);Draw();
            Check(current==4&&Enumerable.Range(0,3).All(i=>C.RunAt(i).Phase==4)&&W.Sites[0].Attacker<0,
                "three independent returns");
            Check(Run.Won&&W.Sites[0].Nation==Me.Nation&&C.Gold==gold+Run.Pay+Run.Bonus&&
                  C.Units.Count+Enumerable.Range(0,3).Sum(i=>C.RunAt(i).Dead.Count)==12,"single payout and casualties");
            Snap(124);
            Debug.Log($"WarCheck assault OK - three columns, waves at ticks {record.Aid[0].Tick}/{record.Aid[1].Tick}, restored, captured once");
            game.Dispose();

            // Allied control of the oilfield reveals this enemy base across
            // the channel. Use the real sight, road network and scouting UI.
            const int enemy=40;
            StartSession(WarOnline.Local(testing:true));
            Check(Send("join",0,text:title),"raid company");
            Draw();W.NextOrders=W.End;W.Advance(W.Start+8*WarFront.DayMs);
            C.Stage=2;C.Rep=40;C.Gold=2840;
            C.Buildings.Single(b=>b.Kind==0).Level=2;
            C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=2,Level=1,X=7,Y=4});
            C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=5,Level=1,X=5,Y=9});
            C.Units.Clear();
            for(int i=0;i<2;i++)
                foreach(int k in new[]{0,1,2,8,1,0})C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
            W.Sites[1].Nation=Me.Nation;
            var baseSeat=W.Seats[enemy];
            Me.Shield=baseSeat.Shield=0;
            baseSeat.Level=2;baseSeat.Orders=3;baseSeat.Strength=4;
            W.Advance(Now+1000);
            ShowSeat(enemy);Draw();view.Region(baseSeat.X,baseSeat.Y);Snap(125);
            Check(baseSeat.AI&&view.Sight.Sees(baseSeat.X,baseSeat.Y),"scout AI base");
            Tap(X+160,715);
            void DispatchRaid(int slot)
            {
                Check(column==slot&&mission==13&&target==enemy,"raid objective "+slot);
                squad.Clear();squad.AddRange(C.Units.Skip(slot*6).Take(6).Select(u=>u.Id));
                preview=null;Draw();MainAction();
                Check(confirm!=null,"confirm raid "+slot);
                Tap(ui.W/2+150,ui.H/2+90);
                Check(Run is {Phase:0,Mission:13}&&Run.Target==enemy,"raid dispatch "+slot);
            }
            DispatchRaid(0);
            arrival=Run.End;
            W.Advance(Now+3600);Draw();Tap(100,490);DispatchRaid(1);
            second=Run.End;
            Check(second==arrival+3600&&baseSeat.Defending==Me.Id,"one raid reservation");
            Tap(100,240);W.Advance(arrival);Draw();MainAction();
            Check(current==3&&Run.Battle.Raid&&Run.Battle.AidCount==0,"raid starts");
            W.Advance(second+3400);Snap(126);
            Check(Run.Phase==2&&C.RunAt(1).JoinedAssault&&Run.Battle.AidCount==1&&
                  C.RunAt(1).Battle.Ticks==Run.Battle.Ticks,"raid wave joined");
            game.CheckSave(output);
            W.Advance(Now+240000);
            Check(C.RunAt(0).Phase>=3&&C.RunAt(1).Phase>=3&&W.Seats[enemy].Defending<0&&Me.Target<0,
                "AI raid settled and reservations released");
            Debug.Log("WarCheck assault base OK - two columns, AI stronghold, shared raid and recovery");
            game.Dispose();
        }
    }
}
#endif
