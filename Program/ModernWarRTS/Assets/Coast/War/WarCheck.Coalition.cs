#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace Coast
{
    sealed partial class WarScreen
    {
        internal void CheckCoalition(Action<int> capture,string output)
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException($"Coalition {step}, tab {tab}, phase {Run?.Phase}, {note}, {game?.Error}");
            }
            void Tap(float x,float y)
            {
                var hit=ui.At(new Vector2(x,y));
                Check(hit!=null,$"missing control {x}, {y}");
                hit();Draw();
            }
            void Snap(int id){Draw();Draw();capture(id);}
            WarExpedition Force(int seat)=>W.Expeditions.Single(e=>e.Seat==seat);

            foreach(bool raid in new[]{false,true})
            {
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"join");
                Draw();C.Stage=2;C.Rep=35;C.Gold=2380;
                C.Buildings.Single(b=>b.Kind==0).Level=2;
                C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=2,Level=1,X=7,Y=4});
                foreach(int k in new[]{0,0,1,2,8,9})C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
                int gold=C.Gold,roster=C.Units.Count;
                Choose(2);Draw();
                W.Advance(W.Start+5000);
                W.NextOrders=W.End;
                foreach(var army in W.Expeditions)army.ClearUntil=W.End;
                view.Overview();Draw();

                // Use the ordinary AI dispatch for all three nations. Each
                // column moves independently but only the leader offers a slot.
                var orders=W.Expeditions.Where(e=>e.CallId>0).ToArray();
                Check(orders.Select(e=>W.Seats[e.Seat].Nation).Distinct().Count()==3&&
                    orders.All(e=>WarRules.NpcAttackAllies(W,e)==2),"both NPC volunteers for each order");
                var lead=orders.Single(e=>(e.Target>=0)==raid&&W.Seats[e.Seat].Nation==Me.Nation);
                int captain=lead.Seat;
                long arrival=lead.End;
                var allies=W.Expeditions.Where(e=>e.NpcJoint&&!e.ReliefDefender&&WarRules.NpcAttackLeader(W,e)==lead).ToArray();
                int defenders=WarRules.NpcDefenseAllies(W,lead);
                Check(defenders==(raid?2:0),"only defended enemy targets request allied support");
                int npcWaves=allies.Length+defenders;
                Check(allies.Length==2&&allies.All(e=>e.CallId==0&&W.Seats[e.Seat].Nation==Me.Nation&&
                    e.Path.Count>=2&&e.Path[0].X==W.Seats[e.Seat].X&&e.Path[0].Y==W.Seats[e.Seat].Y&&
                    e.Phase==0&&e.End<arrival&&!WarRules.HasAttackCall(W,C,e)),"separate allied departure routes");
                var homes=allies.ToDictionary(e=>e.Seat,e=>W.Seats[e.Seat].Strength+e.Count);
                Check(attackCalls.Count(e=>WarRules.HasAttackCall(W,C,e))==2&&attackCalls.Contains(lead)&&
                    attackCalls.Count(e=>WarRules.HasDefenseCall(W,C,e))==1,"one invitation per objective");

                if(!raid)
                {
                    W.Advance((Now+allies.Min(e=>e.End))/2);
                    var ally=allies[0];
                    var p=ally.Sample(Now);
                    view.Frame(p.X,p.Y,24);Draw();
                    var volunteer=ui.ScreenPoint(view.ExpeditionPixel(ally));
                    WorldClick(volunteer);Draw();
                    Check(observed==ally&&!followingNpc,"pin a moving volunteer before tracking");
                    WorldClick(volunteer);Snap(150);
                    Check(observed==ally&&followingNpc,"double-click a moving volunteer on the map");
                    Check(!NpcRosterHeader.Overlaps(AutoSpectateRect),"roster leaves watch controls visible");
                    Tap(301,NpcRosterHeader.yMax+28);
                    Check(observed==lead,"track the requesting commander from a support column");
                    Tap(301,NpcRosterHeader.yMax+28+2*55);
                    Check(observed!=lead&&WarRules.NpcAttackLeader(W,observed)==lead,"track a second volunteer");
                    Tap(X+210,383);Snap(151);
                }
                else
                {
                    // Enter via a supporting NPC. Spectating leaves the
                    // player slot open, including after the first shot.
                    Observe(allies[1]);Draw();
                    W.Advance(arrival+1500);Draw();
                    Check(lead.Battle.Raid&&lead.Battle.AidCount==npcWaves&&lead.Record.Aid.All(w=>w.Npc&&w.Tick==0)&&
                        lead.Record.Aid.Count(w=>w.Defender)==defenders&&
                        allies.All(e=>PublicBattle(e)==lead),"one NPC-only siege");
                    Snap(155);
                    Check(current==3&&npcBattle?.Battle==lead.Battle&&Run==null&&observed==allies[1],
                        "watch the leader's live arena while following a volunteer");
                    Tap(ui.W-390,ui.H-64);
                    Check(callsOpen&&callSeat==captain&&aidOpen&&Run==null,"open the invitation from the spectator HUD");
                    Back();Snap(156);
                    int row=attackCalls.FindIndex(e=>e.Seat==captain);
                    Check(callsOpen&&row>=0&&row<4,"live siege still accepting a player");
                    Tap(ui.W/2+285,ui.H/2-86+94*row);
                }
                Check(aidOpen&&callSeat==captain&&aidSelection.Count==WarRules.AidLimit&&Run==null,
                    "formation targets the leader without spending troops");
                int troops=aidSelection.Count;
                Tap(ui.W/2+100,ui.H-63);
                Check(Run is {Phase:0}&&Run.AidSeat==captain&&Run.CallId==lead.CallId&&
                    !WarRules.HasAttackCall(W,C,lead),"reserve the player slot");
                long join=Math.Max(arrival,Run.End);
                if(!raid)
                {
                    Check(Run.End<arrival,"early commitment");
                    W.Advance((Now+Run.End)/2);
                    view.FitPath(Run.Path,lead.Path);Snap(152);
                    W.Advance(arrival-1000);
                    game.CheckSave(output);Draw();
                    lead=Force(captain);
                    allies=homes.Keys.Select(Force).ToArray();
                    var goal=W.Sites[lead.Site];
                    view.Frame(goal.X,goal.Y,18);Snap(153);
                    Check(Run.WaitingForNpc&&lead.Phase==0&&goal.Attacker==captain&&
                        allies.All(e=>e.AssaultWaiting&&WarRules.NpcAttackLeader(W,e)==lead&&e.Battle==null),
                        "wait for one battle after a practice reload");
                }
                else
                {
                    W.Advance(join-1);
                    Check(lead.Battle.AidCount==npcWaves&&lead.Record.Aid.All(w=>w.Npc),"no player intervention before arrival");
                }

                W.Advance(join);Draw();
                var battle=lead.Battle;
                Check(current==3&&Run.Phase==2&&Run.Battle==battle&&battle.AidCount==npcWaves+1&&
                    allies.All(e=>!e.AssaultWaiting&&battle.Actors.Count(a=>a.Support==e.Seat+1&&a.NpcRelief&&!a.Enemy)==e.Count)&&
                    battle.Actors.Count(a=>a.Support==C.Seat+1&&!a.Enemy)==troops,"three supporting companies alongside the leader");
                var wave=lead.Record.Aid.Single(w=>!w.Npc);
                Check(wave.Seat==C.Seat&&wave.Tick==battle.Ticks&&(wave.Tick>0)==raid,"player arrival tick");
                W.Advance(Math.Min(lead.End-1,Now+5500));Snap(raid?157:154);
                W.Advance(lead.End);Draw();
                Check(battle.Done&&lead.Won==Run.Won&&lead.Phase==2&&
                    allies.All(e=>e.Phase==2&&e.Won==lead.Won&&e.Losses==battle.Actors.Count(a=>a.Support==e.Seat+1&&!a.Alive)),
                    "one settlement and separate casualties");
                W.Advance(Math.Max(Run.End,allies.Max(e=>e.End)));Draw();
                Check(Run.Phase==4&&C.Gold==gold+(Run.Won?WarRules.AidPay:0)&&C.Units.Count+Run.Dead.Count==roster&&
                    allies.All(e=>W.Seats[e.Seat].Arrival==0&&W.Seats[e.Seat].Strength==homes[e.Seat]-e.Losses),
                    "return survivors to their own bases");
                Debug.Log($"WarCheck coalition OK - raid {raid}, NPC {captain}, two volunteers, player tick {wave.Tick}, outcome {battle.Win}");
                game.Dispose();
            }
        }
    }
}
#endif
