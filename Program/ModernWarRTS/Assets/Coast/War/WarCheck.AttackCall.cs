#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace Coast
{
    sealed partial class WarScreen
    {
        internal void CheckAttackCall(Action<int> capture,string output)
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException($"Attack call {step}, tab {tab}, column {column}, phase {Run?.Phase}, {note}, {game?.Error}");
            }
            void Tap(float x,float y)
            {
                var hit=ui.At(new Vector2(x,y));
                Check(hit!=null,$"missing control {x}, {y}");
                hit();Draw();
            }
            void Snap(int id){Draw();Draw();capture(id);}
            WarExpedition Get(int id)=>W.Expeditions.Single(e=>e.Seat==id);
            void Inbox()
            {
                if(!callsOpen)Tap(400,245);
                Check(callsOpen&&attackCalls.Count>0&&attackCalls.All(e=>
                        WarRules.HasDefenseCall(W,C,e)||W.Seats[e.Seat].Nation==Me.Nation&&WarRules.HasAttackCall(W,C,e)),
                    "show only active allied requests");
            }
            void Answer(int id,bool accept)
            {
                Inbox();
                int row=attackCalls.FindIndex(e=>e.Seat==id);
                Check(row>=0&&row<4,"requested NPC in list");
                Tap(ui.W/2+(accept?285:170),ui.H/2-86+94*row);
            }
            for(int pass=0;pass<2;pass++)
            {
                bool raid=pass==1;
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"join");
                Draw();C.Stage=2;C.Rep=35;C.Gold=2380;
                C.Buildings.Single(b=>b.Kind==0).Level=2;
                C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=2,Level=1,X=7,Y=4});
                foreach(int k in new[]{0,0,1,2,8,9})C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
                int gold=C.Gold,roster=C.Units.Count;
                Choose(2);Draw();
                // Let the regular first NPC wave choose both targets. Isolate
                // these orders from further launches and roadside encounters.
                W.Advance(W.Start+5000);
                W.NextOrders=W.End;
                foreach(var army in W.Expeditions)army.ClearUntil=W.End;
                view.Overview();Draw();
                var offers=W.Expeditions.Where(e=>WarRules.HasAttackCall(W,C,e)).ToArray();
                Check(offers.Any(e=>e.Site>=0)&&offers.Any(e=>e.Target>=0),"automatic site and raid requests");
                int raider=offers.First(e=>e.Target>=0).Seat;
                int id=raid?raider:offers.First(e=>e.Site>=0).Seat;
                long npcArrival=Get(id).End;
                if(!raid)
                {
                    Snap(140);
                    Inbox();Snap(141);
                    Answer(raider,false);
                    Check(!WarRules.HasAttackCall(W,C,Get(raider))&&Run==null,"decline without mobilization");
                    game.CheckSave(output);Draw();
                    Check(!WarRules.HasAttackCall(W,C,Get(raider))&&WarRules.HasAttackCall(W,C,Get(id)),
                        "one dismissal survives reload");
                }
                else
                {
                    // With one second of the NPC march left, our departure
                    // must join an already running raid rather than start it.
                    W.Advance(npcArrival-1000);Draw();
                }
                Inbox();
                int slot=raid?0:1;
                if(slot!=column)Tap(ui.W/2-125+slot*184,ui.H/2-178);
                Answer(id,true);
                Check(aidOpen&&callSeat==id&&aidSelection.Count==WarRules.AidLimit&&C.RunAt(slot)==null,
                    "accept opens a draft without spending troops");
                if(!raid)Snap(142);
                var chosen=aidSelection.ToArray();
                Tap(ui.W/2+100,ui.H-63);
                var e=Get(id);
                int allies=WarRules.NpcAttackAllies(W,e)+WarRules.NpcDefenseAllies(W,e);
                Check(column==slot&&Run is {Phase:0,AidStart:>0}&&Run.CallId==e.CallId&&Run.AidSeat==id&&
                    Run.Site==e.Site&&Run.Target==e.Target&&Run.Path.Count>1&&
                    chosen.All(unit=>WarRules.Away(C,unit))&&!WarRules.HasAttackCall(W,C,e),
                    "dispatch the selected formation to the caller's objective");
                long arrival=Run.End;
                if(!raid)
                {
                    Check(arrival>Now&&arrival<npcArrival,"early arrival");
                    W.Advance((Now+arrival)/2);
                    view.FitPath(Run.Path,e.Path);Snap(143);
                    W.Advance(arrival);
                    Check(Run.WaitingForNpc&&e.Phase==0&&e.Battle==null,"no separate battle at the site");
                    game.CheckSave(output);e=Get(id);
                    var goal=W.Sites[e.Site];
                    view.Frame(goal.X,goal.Y,16);Snap(144);
                    Check(Run.WaitingForNpc&&Run.CallId==e.CallId,"rendezvous restored");
                }
                else
                {
                    Check(arrival>npcArrival,"late arrival");
                    W.Advance(arrival-1);
                    Check(e.Phase==1&&e.Battle!=null&&e.Battle.AidCount==allies&&e.Record.Aid.All(w=>w.Npc),"no early raid support");
                }
                W.Advance(Math.Max(arrival,npcArrival));Draw();
                var player=e.Record.Aid.Single(w=>!w.Npc);
                Check(current==3&&Run.Phase==2&&Run.Battle==e.Battle&&e.Record.Aid.Count==allies+1&&
                    (player.Tick>0)==raid&&player.Seat==C.Seat&&
                    Run.Battle.Actors.Count(a=>a.Support==C.Seat+1&&!a.Enemy)==chosen.Length,
                    "join the original NPC battle at the arrival tick");
                game.CheckSave(output);W.Advance(Now);e=Get(id);
                Check(e.Battle==Run.Battle&&e.Battle.AidCount==allies+1,"reload a single shared battle");
                W.Advance(Math.Min(e.End-1,Now+4500));Snap(raid?147:145);
                W.Advance(e.End);Draw();
                Check(Run.Phase>=3&&e.Phase==2&&Run.Won==e.Won,"shared settlement");
                W.Advance(Run.End);Draw();
                Check(current==4&&Run.Phase==4&&C.Gold==gold+(Run.Won?WarRules.AidPay:0)&&
                    C.Units.Count+Run.Dead.Count==roster&&chosen.All(unit=>!WarRules.Away(C,unit)),
                    "one support reward and one casualty ledger");
                if(!raid)Snap(146);
                var record=C.SortieAt(slot);
                var replay=record.Replay().Battle;
                record.Watch(replay,record.Ticks);
                Check(replay.Done&&replay.Win==Run.Won&&replay.AidCount==allies+1&&replay.Ticks==Run.Battle.Ticks,
                    "replay the same attack");
                Debug.Log($"WarCheck attack call OK - raid {raid}, NPC {id}, column {slot+1}, joined tick {player.Tick}, outcome {replay.Win}");
                game.Dispose();
            }
        }
    }
}
#endif
