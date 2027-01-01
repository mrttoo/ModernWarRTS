#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace Coast
{
    sealed partial class WarScreen
    {
        internal void CheckDefenseCall(Action<int> capture,string output)
        {
            void Check(bool ok,string why)
            {
                if(!ok)throw new InvalidOperationException($"Defense call {why}, tab {tab}, phase {Run?.Phase}, {note}, {game?.Error}");
            }
            void Tap(float x,float y)
            {
                var hit=ui.At(new Vector2(x,y));
                Check(hit!=null,$"missing control {x}, {y}");
                hit();Draw();
            }
            void Snap(int id){Draw();Draw();capture(id);}
            WarExpedition Force(int id)=>W.Expeditions.Single(e=>e.Seat==id);

            foreach(bool raid in new[]{true,false})
            {
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"join");
                Draw();C.Stage=2;C.Rep=35;C.Gold=2380;
                C.Buildings.Single(b=>b.Kind==0).Level=2;
                C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=2,Level=1,X=7,Y=4});
                foreach(int k in new[]{0,0,1,2,8,9})C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
                int gold=C.Gold,roster=C.Units.Count;
                Choose(2);Draw();
                if(!raid)
                {
                    // The first post attacked by nation 1 belongs to our
                    // country after the opening protection period.
                    W.NextOrders=W.NextEconomy=W.Start+4*WarFront.DayMs;
                    W.Sites[12].Nation=Me.Nation;
                    W.Sites[12].Garrison=1;
                }
                W.Advance(W.NextOrders+1000);
                W.NextOrders=W.End;
                foreach(var army in W.Expeditions)army.ClearUntil=W.End;
                view.Overview();Draw();

                var lead=W.Expeditions.Single(e=>(e.Target>=0)==raid&&WarRules.HasDefenseCall(W,C,e));
                int captain=lead.Seat;
                long arrival=lead.End;
                var relief=W.Expeditions.Where(e=>e.ReliefDefender&&WarRules.NpcAllyOf(e,lead)).ToArray();
                var homes=relief.ToDictionary(e=>e.Seat,e=>W.Seats[e.Seat].Strength+e.Count);
                Check(lead.DefenseCall&&W.Seats[captain].Nation!=Me.Nation&&
                    (raid?W.Seats[lead.Target].Nation:W.Sites[lead.Site].Nation)==Me.Nation&&
                    WarRules.NpcAttackAllies(W,lead)==2&&WarRules.NpcDefenseAllies(W,lead)==2&&
                    relief.Length==2&&relief.All(e=>e.Phase==0&&e.End<arrival&&W.Seats[e.Seat].Nation==Me.Nation&&
                        e.Path.Count>=2&&e.Path[0].X==W.Seats[e.Seat].X&&e.Path[0].Y==W.Seats[e.Seat].Y),
                    "two hostile columns and two allied defenders depart independently");
                Check(attackCalls.Count(e=>e.Seat==captain)==1&&WarRules.HasDefenseCall(W,C,attackCalls[0]),
                    "one prioritized request from the threatened objective");

                if(raid)
                {
                    W.Advance((Now+relief.Min(e=>e.End))/2);Draw();
                    Observe(relief[0]);Snap(160);
                    Check(observed==relief[0]&&followingNpc,"track an allied defender");
                    Tap(X+210,383);
                    Check(callsOpen&&aidOpen&&callSeat==captain,"offer from the defense column");
                    Back();Snap(161);
                    int row=attackCalls.FindIndex(e=>e.Seat==captain);
                    Check(callsOpen&&row>=0&&row<4,"defense request in the shared inbox");
                    Tap(ui.W/2+59,ui.H/2-178);
                    Tap(ui.W/2+285,ui.H/2-86+94*row);Snap(162);
                }
                else
                {
                    W.Advance(arrival+1500);Draw();
                    Check(lead.Battle.AidCount==4&&lead.Record.Aid.Count(w=>w.Npc&&w.Defender&&w.Tick==0)==2&&
                        relief.All(e=>PublicBattle(e)==lead),"defenders fight in the original post battle");
                    Observe(relief[1]);Snap(166);
                    Check(current==3&&npcBattle?.Battle==lead.Battle&&view.Defending&&Run==null,"spectate from our side");
                    Tap(ui.W-390,ui.H-64);
                }
                Check(aidOpen&&callSeat==captain&&aidSelection.Count==WarRules.AidLimit&&Run==null,
                    "choose defenders before committing");
                int troops=aidSelection.Count;
                Tap(ui.W/2+100,ui.H-63);
                Check(column==(raid?1:0)&&Run is {Phase:0,AidDefender:true}&&Run.AidSeat==captain&&Run.CallId==lead.CallId&&
                    lead.DefenseSeat==C.Seat+1&&lead.CallSeat==0&&!WarRules.HasDefenseCall(W,C,lead),
                    "reserve the defense slot without occupying the attack slot");
                long join=Math.Max(arrival,Run.End);
                if(raid)
                {
                    Check(Run.End<arrival,"reinforce before the attack");
                    W.Advance(arrival-1000);
                    game.CheckSave(output);Draw();
                    lead=Force(captain);
                    relief=homes.Keys.Select(Force).ToArray();
                    var home=W.Seats[lead.Target];
                    view.Frame(home.X,home.Y,18);Snap(163);
                    Check(Run.WaitingForNpc&&Run.AidDefender&&lead.Phase==0&&home.Defending==captain&&
                        relief.All(e=>e.AssaultWaiting&&e.Battle==null),"preserve the defending rendezvous on reload");
                }
                else
                {
                    W.Advance(join-1);
                    Check(lead.Battle.AidCount==4&&lead.Record.Aid.All(w=>w.Npc),"no early intervention");
                }
                W.Advance(join);Draw();
                var battle=lead.Battle;
                var wave=lead.Record.Aid.Single(w=>!w.Npc);
                Check(current==3&&Run.Phase==2&&view.Defending&&Run.Battle==battle&&battle.AidCount==5&&
                    wave.Defender&&wave.Seat==C.Seat&&wave.Tick==battle.Ticks&&(wave.Tick==0)==raid&&
                    battle.Actors.Count(a=>a.Support==C.Seat+1&&a.Enemy)==troops&&
                    relief.All(e=>battle.Actors.Count(a=>a.Support==e.Seat+1&&a.Enemy&&a.NpcRelief)==e.Count),
                    "all defenders join the same tactical field on arrival");
                W.Advance(Math.Min(lead.End-1,Now+6000));Snap(raid?164:167);
                W.Advance(lead.End);Draw();
                Check(battle.Done&&lead.Phase==2&&Run.Won!=lead.Won&&relief.All(e=>e.Phase==2&&e.Won==Run.Won&&
                    e.Losses==battle.Actors.Count(a=>a.Support==e.Seat+1&&!a.Alive)),"independent defensive losses");
                W.Advance(Math.Max(Run.End,relief.Max(e=>e.End))+1);Draw();
                Check(current==4&&Run.Phase==4&&C.Gold==gold+(Run.Won?WarRules.AidPay:0)&&
                    C.Units.Count+Run.Dead.Count==roster&&relief.All(e=>W.Seats[e.Seat].Arrival==0&&
                    W.Seats[e.Seat].Strength==homes[e.Seat]-e.Losses),"return survivors and settle once");
                if(raid)Snap(165);
                var record=C.SortieAt(column);
                var replay=record.Replay().Battle;
                record.Watch(replay,record.Ticks);
                Check(record.Defender&&replay.Done&&replay.Win!=Run.Won&&replay.Ticks==battle.Ticks&&replay.AidCount==5,
                    "replay the shared battle from the defender's perspective");
                Debug.Log($"WarCheck defense call OK - raid {raid}, attacker {captain}, defender joined tick {wave.Tick}, won {Run.Won}, casualties {Run.Dead.Count}");
                game.Dispose();
            }
        }
    }
}
#endif
