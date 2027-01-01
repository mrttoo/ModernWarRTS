#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace Coast
{
    sealed partial class WarScreen
    {
        internal void CheckNpcAssault(Action<int> capture,string output)
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException($"NPC assault {step}, column {column}, phase {Run?.Phase}, {tab}, {note}, {game?.Error}");
            }
            void Tap(float x,float y)
            {
                var hit=ui.At(new Vector2(x,y));
                Check(hit!=null,$"missing control {x}, {y}");
                hit();Draw();
            }
            void MainAction()=>Tap(X+185,ui.H-70);
            void Snap(int id){Draw();Draw();capture(id);}
            void Setup(params int[] kinds)
            {
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"found company");
                Draw();W.NextOrders=W.End;W.Advance(W.Start+8*WarFront.DayMs);
                C.Stage=2;C.Rep=40;C.Gold=2840;
                C.Buildings.Single(b=>b.Kind==0).Level=2;
                C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=2,Level=1,X=7,Y=4});
                C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=5,Level=1,X=5,Y=9});
                C.Units.Clear();
                foreach(int k in kinds)C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
                foreach(var seat in W.Seats.Where(s=>s.AI&&s.Nation==Me.Nation))
                {
                    seat.Strength=5;seat.Treasury=1200;seat.Orders=2;
                }
                safe=false;
            }
            WarExpedition[] Allies()=>W.Expeditions.Where(e=>WarRules.OurNpcAssault(C,0,e)).ToArray();
            WarExpedition[] Request()
            {
                Tap(100,550);
                var allies=Allies();
                Check(allies.Length==2&&allies[0].Seat!=allies[1].Seat,"two companies dispatched");
                foreach(var e in allies)
                {
                    var seat=W.Seats[e.Seat];
                    Check(e.JointAttack&&e.Site==Run.Site&&e.Target==Run.Target&&e.Phase==0&&
                        seat.AI&&seat.Nation==Me.Nation&&seat.Strength==5-e.Count&&seat.Treasury<1200,
                        "reserve allied soldiers and supplies");
                    Check(e.Path.Count>=2&&e.Path[0].X==seat.X&&e.Path[0].Y==seat.Y&&e.End>Now,
                        "route from allied base");
                }
                return allies;
            }
            void Joined()
            {
                var allies=Allies();
                Check(allies.Length==2&&Run.Phase==2&&C.Sortie.Aid.Count(w=>w.Npc)==2,"two recorded waves");
                foreach(var e in allies)
                    Check(e.Phase==1&&!e.AssaultWaiting&&Run.Battle.Actors.Count(a=>
                        a.NpcRelief&&!a.Enemy&&a.Support==e.Seat+1)==e.Count,"allied units in the same arena");
            }

            // Both NPCs arrive before our lead column. The second player
            // column takes the same road and enters five seconds after combat starts.
            Setup(0,1,2,0,0,1,2,0);
            W.Sites[0].Nation=1;
            int gold=C.Gold;
            PickSite(0);Draw();MainAction();
            Check(Run is {Phase:0,Site:0,Mission:1},"first march");
            long arrival=Run.End;
            W.Advance(Now+5000);Draw();Tap(100,490);MainAction();
            Check(column==1&&Run.Joint&&Run.End==arrival+5000,"second player march");
            Tap(100,240);view.FitRoute(Run);Snap(130);
            var inbound=Request();
            long first=inbound.Min(e=>e.End),both=inbound.Max(e=>e.End);
            Check(both<arrival,"NPCs due before player");
            W.Advance((Now+first)/2);
            Check(inbound.All(e=>e.Phase==0&&e.Progress(Now)>0&&e.Progress(Now)<1),"march in progress");
            view.FitPath(inbound[0].Path,inbound[1].Path);Snap(131);
            Tap(100,550);Check(observed?.JointAttack==true,"follow allied march");Snap(132);
            MainAction();Check(observed==null,"resume own march");
            game.CheckSave(output);
            W.Advance(both);Draw();
            var waiting=Allies();
            Check(waiting.Length==2&&waiting.All(e=>e.Phase==1&&e.AssaultWaiting)&&
                Run.Phase==0&&W.Sites[0].Attacker==Me.Id&&W.Sites[0].Nation==1,"wait without a second battle");
            view.Frame(W.Sites[0].X,W.Sites[0].Y,16);Snap(133);
            game.CheckSave(output);
            W.Advance(arrival);Draw();MainAction();
            Joined();
            Check(Run.Battle.AidCount==2&&C.Sortie.Aid.All(w=>w.Tick==0),"deploy waiting NPCs at tick zero");
            W.Advance(arrival+8000);Snap(134);
            Check(C.RunAt(1).JoinedAssault&&Run.Battle.AidCount==3,"late player column in combined battle");
            game.CheckSave(output);
            var record=C.Sortie;
            var replay=record.Replay().Battle;
            record.AdvanceTo(replay,int.MaxValue);
            W.Advance(record.Start+replay.Ticks*(1000/WarCombat.Hz)+1);
            var returning=W.Expeditions.Where(e=>e.JointAttack).ToArray();
            Check(returning.Length==2&&returning.All(e=>e.Phase==2)&&replay.Win&&Run.Won&&
                Run.Battle.Ticks==replay.Ticks&&W.Sites[0].Nation==Me.Nation&&W.Sites[0].Attacker<0&&
                C.Gold==gold+Run.Pay+Run.Bonus,"one capture, payout and replay");
            W.Advance(Math.Max(returning.Max(e=>e.End),Math.Max(Run.End,C.RunAt(1).End))+1);
            Check(!W.Expeditions.Any(e=>e.JointAttack)&&returning.All(e=>W.Seats[e.Seat].Arrival==0&&
                W.Seats[e.Seat].Strength==5-e.Losses),"survivors returned to their own bases");
            Debug.Log("WarCheck NPC assault OK - allied march, staging, two player columns, replay and returns");
            game.Dispose();

            // A call just before arrival leaves both allies on the road
            // while the player opens the raid. Neither may fire before its ETA.
            const int enemy=40;
            Setup(0,1,2,8,1,0);
            W.Sites[1].Nation=Me.Nation;
            var defender=W.Seats[enemy];
            Me.Shield=defender.Shield=0;
            defender.Level=2;defender.Orders=3;defender.Strength=4;
            W.Advance(Now+1000);
            ShowSeat(enemy);Draw();Tap(X+160,715);
            Check(mission==13&&target==enemy,"enemy raid objective");
            MainAction();Check(confirm!=null,"confirm raid");
            Tap(ui.W/2+150,ui.H/2+90);
            Check(Run is {Phase:0,Mission:13}&&Run.Target==enemy,"raid dispatched");
            arrival=Run.End;
            W.Advance(arrival-1000);Draw();
            inbound=Request();
            first=inbound.Min(e=>e.End);both=inbound.Max(e=>e.End);
            Check(first>arrival,"late raid support");
            W.Advance(arrival);Draw();MainAction();
            Check(Run.Phase==2&&Run.Battle.Raid&&defender.Defending==Me.Id,"single siege");
            W.Advance(first-1);Snap(135);
            Check(Run.Battle.AidCount==0,"no early wave");
            W.Advance(both+3600);Snap(136);
            Joined();
            Check(C.Sortie.Aid.All(a=>a.Tick>0)&&Run.Battle.AidCount==2,"live siege reinforced");
            game.CheckSave(output);
            W.Advance(Now+240000);
            Check(Run.Phase>=3&&W.Seats[enemy].Defending<0&&Me.Target<0,"siege released");
            Debug.Log("WarCheck NPC assault base OK - late allied columns joined live siege");
            game.Dispose();

            // A player may decide to call for help after seeing the enemy
            // deployment, or after the first shot. Exercise both HUD controls.
            foreach(bool liveRequest in new[]{false,true})
            {
                Setup(0,1,2,0);
                W.Sites[0].Nation=1;
                PickSite(0);Draw();MainAction();
                W.Advance(Run.End);Draw();
                Check(current==2&&Run.Phase==1,"deployment control");
                if(liveRequest)
                {
                    MainAction();W.Advance(Now+500);Draw();
                    Check(Run.Phase==2,"active battle control");
                    Tap(ui.W-200,125);
                }
                else Tap(100,225);
                var summoned=Allies();
                Check(summoned.Length==2&&summoned.All(e=>e.Phase==0),"call from tactical HUD");
                W.Advance(summoned.Max(e=>e.End));Draw();
                if(!liveRequest)
                {
                    Check(summoned.All(e=>e.AssaultWaiting),"stage during deployment");
                    MainAction();
                }
                Joined();
                Check(C.Sortie.Aid.All(w=>(w.Tick>0)==liveRequest),"correct tactical arrival time");
                game.Dispose();
            }
            Debug.Log("WarCheck NPC assault HUD OK - deployment and live calls");
        }
    }
}
#endif
