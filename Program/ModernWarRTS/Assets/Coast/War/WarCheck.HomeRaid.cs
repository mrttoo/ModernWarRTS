#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace Coast
{
    sealed partial class WarScreen
    {
        internal void CheckHomeRaid(Action<int> capture,string output)
        {
            void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException($"Home raid {step}, column {column}, phase {Run?.Phase}, {note}, {game?.Error}");
            }
            void Tap(float x,float y)
            {
                var action=ui.At(new Vector2(x,y));
                Check(action!=null,$"missing control {x}, {y}");
                action();Draw();
            }
            void Snap(int id){Draw();Draw();capture(id);}
            WarExpedition Raid()=>WarRules.HomeRaid(W,C);
            float cx=ui.W*.5f,cy=ui.H*.5f;
            StartSession(WarOnline.Local(testing:true));
            Check(Send("join",0,text:title),"found company");
            Draw();
            // Advance past the tutorial and remove only this test company's
            // starting protection. The enemy still selects a target and marches.
            C.Stage=2;C.Rep=40;C.Gold=2840;
            C.Buildings.Single(b=>b.Kind==0).Level=2;
            void Building(int kind,int x,int y)=>C.Buildings.Add(new WarBuilding{
                Id=C.Next(),Kind=kind,Level=1,X=x,Y=y,Priority=C.Buildings.Count+1});
            Building(1,7,7);Building(2,15,6);Building(5,5,9);
            Building(9,8,4);Building(13,9,10);Building(13,14,10);
            Me.Shield=0;W.Profile(C.Seat).Seen=Now;
            foreach(int kind in new[]{0,1,0,2,9,0})C.Units.Add(new WarUnit{Id=C.Next(),Kind=kind});
            var guard=C.Units.Last();
            Check(Send("guard",guard.Id),"assign a garrison");
            int gold=C.Gold,roster=C.Units.Count;
            Check(Send("march",2,-1,-1,ids:C.Units.Take(2).Select(u=>u.Id).ToArray(),source:0),"first march");
            Check(Send("march",3,-1,-1,ids:C.Units.Skip(2).Take(2).Select(u=>u.Id).ToArray(),source:1),"second march");
            SelectColumn(2);Draw();
            W.Advance(W.Start+5000);W.NextOrders=W.End;
            foreach(var army in W.Expeditions)army.ClearUntil=W.End;
            var lead=Raid();
            Check(lead!=null&&lead.HomeRaid&&lead.Target==C.Seat&&Me.Defending==lead.Seat&&
                W.Seats[lead.Seat].Nation!=Me.Nation&&WarRules.NpcAttackAllies(W,lead)>0,"joint enemy attack");
            int attacker=lead.Seat;
            long call=lead.CallId,arrival=lead.End;
            W.Advance(Math.Min(W.Start+30000,Math.Min(C.RunAt(0).End,C.RunAt(1).End)-1000));
            Draw();view.FitPath(C.RunAt(0).Path,C.RunAt(1).Path);Snap(170);
            Tap(183,114);Snap(171);
            Check(homeRaidOpen&&!lead.HomeSupport&&WarRules.HomeSupportError(W,C)==null&&
                WarRules.NpcDefenseAllies(W,lead)==0,"request panel before dispatch");
            Tap(cx+248,cy-145);
            int defenders=WarRules.NpcDefenseAllies(W,lead);
            Check(lead.HomeSupport&&defenders>0&&WarRules.HomeSupportError(W,C)!=null,"dispatch allied NPCs once");
            for(int i=0;i<2;i++)
            {
                var r=C.RunAt(i);
                Check(r.Phase==0&&WarRules.HomeRecallError(W,C,i)==null,"recall enabled "+i);
                Tap(cx+248,cy+8+77*i);
                Check(r.HomeCallId==call&&r.HomeRaider==attacker&&r.Phase==3&&r.End>Now&&r.End<arrival,
                    "return by the original march "+i);
            }
            Snap(172);
            Back();Draw();
            W.Advance((Now+Math.Min(C.RunAt(0).End,C.RunAt(1).End))/2);
            Draw();view.FitPath(C.RunAt(0).Path,C.RunAt(1).Path);Snap(173);
            Check(Enumerable.Range(0,2).All(i=>columnGoals[i]=="내 기지"&&columnLabels[i].width>0)&&
                !columnLabels[0].Overlaps(columnLabels[1]),"separate return labels on a shared road");
            W.Advance(arrival-1000);
            game.CheckSave(output);Draw();
            lead=Raid();
            Check(lead!=null&&lead.Seat==attacker&&lead.CallId==call&&lead.Phase==0&&lead.HomeSupport&&
                Enumerable.Range(0,2).All(i=>C.RunAt(i).HomeWaiting&&!C.RunAt(i).HomeFighting)&&
                W.Expeditions.Count(e=>e.ReliefDefender&&WarRules.NpcAllyOf(e,lead)&&e.AssaultWaiting)==defenders,
                "both columns and allied volunteers wait after restoring their march");
            view.Frame(Me.X,Me.Y,18);Snap(174);
            Check(columnLabels[0].width==0&&columnLabels[1].width==0,"hide timers after arrival");
            W.Advance(arrival);Draw();
            var battle=lead.Battle;
            var record=C.Defense;
            Check(battle!=null&&battle.Raid&&record is {Defender:true,Ticks:0}&&record.Start==arrival&&
                record.Guards.Any(u=>u.Id==guard.Id)&&record.Defenses.Count==C.Buildings.Count&&
                record.Aid.Count(a=>a.Npc&&a.Defender)==defenders,"real base and garrison with requested allies");
            for(int i=0;i<2;i++)
            {
                var wave=record.Aid.Single(a=>!a.Npc&&a.Defender&&a.Seat==C.Seat&&a.Column==i);
                Check(C.RunAt(i).HomeFighting&&wave.Tick==0&&wave.Units.Count==2&&
                    battle.Actors.Count(a=>a.Enemy&&a.Support==C.Seat+1&&a.SupportColumn==i)==2,
                    "player column joins exactly once "+i);
            }
            Tap(183,114);
            Check(homeRaidOpen,"inspect the active siege");
            Tap(cx+240,cy+246);
            Check(live&&playback!=null&&view.Defending,"watch from our own defenses");
            W.Advance(Math.Min(lead.End-1,Now+4500));Snap(175);
            Tap(183,110);
            Check(homeRaidOpen&&live&&playback!=null,"check recalled troops from the live defense");
            Tap(cx+240,cy+246);
            Check(!homeRaidOpen&&live&&playback!=null,"resume the same live defense");
            W.Advance(Math.Min(lead.End-1,Now+6500));Snap(176);
            Check(playback.Battle.Ticks==battle.Ticks&&playback.Battle.AidCount==battle.AidCount,
                "live display follows the shared battle");
            W.Advance(lead.End);Draw();
            Check(battle.Done&&Raid()==null&&Me.Defending<0&&Me.Shield>Now&&C.Defense.Ticks==battle.Ticks&&
                Enumerable.Range(0,2).All(i=>C.RunAt(i) is {Phase:4,HomeWaiting:false,HomeFighting:false})&&
                C.Gold==gold&&C.Units.Count==roster-battle.Actors.Count(a=>a.Enemy&&a.Kind>=0&&a.Hp<=0&&
                    (a.Support==C.Seat+1||a.Support==0&&a.UnitId==guard.Id)),"settle and shield the defended base");
            game.CheckSave(output);Draw();
            Watch(C.Defense);
            recording.Watch(playback.Battle,recording.Ticks);Snap(177);
            Check(playback.Battle.Done&&playback.Battle.Win==battle.Win&&playback.Battle.Ticks==battle.Ticks&&
                playback.Battle.AidCount==battle.AidCount&&C.Gold==gold,"reload the defense replay without paying twice");
            Debug.Log($"WarCheck home raid OK - attacker {attacker}, {defenders} allied companies, two recalled columns, defense {!battle.Win}, losses {roster-C.Units.Count}");
            game.Dispose();

            void NewDefenseCompany()
            {
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"found automatic defense company");
                Draw();
                C.Stage=2;C.Rep=40;C.Gold=2840;C.Trained=6;
                C.Buildings.Single(b=>b.Kind==0).Level=2;
                Building(1,7,7);Building(2,15,6);Building(5,5,9);
                Building(9,8,4);Building(13,9,10);Building(13,14,10);
                foreach(int kind in new[]{0,1,0,2,0,1,9,0})C.Units.Add(new WarUnit{Id=C.Next(),Kind=kind});
                Check(Send("guard",C.Units.Last().Id),"assign automatic defense garrison");
                Check(!C.AutoHomeSupport&&!C.AutoHomeRecall&&Raid()==null,"both settings start disabled");
                Check(Enumerable.Range(0,Slots).All(C.AutoRefill),"columns wait for replacements by default");
            }
            void LaunchColumns()
            {
                int[] jobs={2,3,0};
                for(int i=0;i<Slots;i++)
                    Check(Send("march",jobs[i],-1,-1,ids:C.Units.Skip(2*i).Take(2).Select(u=>u.Id).ToArray(),source:i),
                        "launch automatic defense column "+i);
            }
            WarRun LaunchMixedColumns()
            {
                LaunchColumns();
                // Keep the second column on its original road during the siege.
                var task=C.RunAt(1);
                task.Duration=800000;
                task.End=task.Start+task.Duration;
                task.ClearUntil=W.End;
                return task;
            }
            WarExpedition StartRaid()
            {
                Me.Shield=0;
                W.NextOrders=Now+30000;
                W.Advance(W.NextOrders);W.NextOrders=W.End;
                foreach(var army in W.Expeditions)army.ClearUntil=W.End;
                return Raid();
            }

            // Exercise the standing orders from the base before a new raid
            // exists. No manual support or recall command follows the alarm.
            NewDefenseCompany();
            Snap(180);
            Tap(X+205,698);
            Check(homeRaidOpen,"open settings without an alarm");
            Tap(cx+373,cy-215);
            Check(C.AutoHomeSupport&&!C.AutoHomeRecall,"enable NPCs independently");
            Tap(cx+270,cy-142);
            Tap(cx+373,cy-215);
            Check(!C.AutoHomeSupport&&C.AutoHomeRecall,"disable NPCs independently");
            Tap(cx+373,cy-215);
            Check(C.AutoHomeSupport&&C.AutoHomeRecall,"enable both settings");
            Snap(181);
            Back();Draw();game.CheckSave(output);
            Check(!homeRaidOpen&&C.AutoHomeSupport&&C.AutoHomeRecall,"restore both automatic settings");
            LaunchColumns();
            SelectColumn(0);Draw();
            lead=StartRaid();
            Check(lead is {HomeSupport:true,Phase:0},"request automatic support without opening the panel");
            defenders=WarRules.NpcDefenseAllies(W,lead);
            arrival=lead.End;
            Check(defenders>0&&Enumerable.Range(0,Slots).All(i=>WarRules.HomeOrder(C.RunAt(i),lead)&&
                C.RunAt(i).Phase==3&&C.RunAt(i).End>Now),"all deployed columns turn back at the alarm");
            Draw();view.FitPath(C.RunAt(0).Path,C.RunAt(1).Path);Draw();
            Tap(183,114);Snap(182);
            Tap(cx-180,cy+307);Tap(cx+180,cy+307);
            Check(!C.AutoHomeSupport&&!C.AutoHomeRecall&&lead.HomeSupport&&
                Enumerable.Range(0,Slots).All(i=>WarRules.HomeOrder(C.RunAt(i),lead)),
                "disabling standing orders preserves relief and recalls already issued");
            Tap(cx-180,cy+307);Tap(cx+180,cy+307);
            Check(C.AutoHomeSupport&&C.AutoHomeRecall&&WarRules.NpcDefenseAllies(W,lead)==defenders,
                "re-enabling does not duplicate support");
            Back();Draw();
            W.Advance((Now+Enumerable.Range(0,Slots).Min(i=>C.RunAt(i).End))/2);
            Snap(183);
            W.Advance(arrival-1000);
            game.CheckSave(output);Draw();
            lead=Raid();
            Check(lead!=null&&lead.HomeSupport&&C.AutoHomeSupport&&C.AutoHomeRecall&&
                Enumerable.Range(0,Slots).All(i=>C.RunAt(i).HomeWaiting),"restore automatic defenders waiting at home");
            view.Frame(Me.X,Me.Y,18);Snap(184);
            W.Advance(arrival);Draw();
            Check(C.Defense.Aid.Count(a=>a.Defender&&a.Npc)==defenders&&Enumerable.Range(0,Slots).All(i=>
                C.RunAt(i).HomeFighting&&C.Defense.Aid.Count(a=>a.Defender&&!a.Npc&&a.Seat==C.Seat&&a.Column==i)==1),
                "automatic responders join the same battle exactly once");
            Tap(183,114);Tap(cx+240,cy+246);
            W.Advance(Math.Min(lead.End-1,Now+4500));Snap(185);
            Check(live&&view.Defending&&playback?.Battle.Ticks==lead.Battle.Ticks,
                "watch automatic defense in real time");
            Debug.Log($"WarCheck home raid automatic OK - {defenders} allied companies, {Slots} recalled columns");
            game.Dispose();

            NewDefenseCompany();
            // These troops stay at home until the siege has been settled.
            // The existing guard, other unit type and active marches are off limits.
            var reserves=new[]{0,1,0,1}.Select(kind=>new WarUnit{Id=C.Next(),Kind=kind}).ToArray();
            C.Units.AddRange(reserves);
            var missionRun=LaunchMixedColumns();
            long due=missionRun.End;
            var rosterIds=missionRun.Squad.Select(u=>u.Id).ToArray();
            bool Mixed()=>C.AutoRecall(0)&&!C.AutoRecall(1)&&C.AutoRecall(2);
            bool Continuing()=>C.RunAt(1) is {Phase:0,Mission:3,HomeCallId:0} task&&task.End==due&&
                task.Squad.Select(u=>u.Id).SequenceEqual(rosterIds);
            OpenCompany();Draw();
            Tap(X+205,698);
            Tap(cx+373,cy-215);
            Tap(cx+270,cy-142);
            Tap(cx+408,cy-142);
            Check(!Enumerable.Range(0,Slots).Any(C.AutoRecall)&&C.AutoHomeSupport,"disable all columns only");
            for(int i=0;i<Slots;i++)Tap(cx-105,cy-38+82*i);
            Tap(cx+35,cy-38+82);
            Check(Mixed()&&Continuing()&&C.AutoHomeSupport,"exclude the second deployed column");
            Snap(190);
            Back();SelectColumn(1);Draw();
            Tap(X+270,659);
            Check(C.AutoRecall(1)&&Continuing(),"change the marching column's preference");
            Tap(X+95,659);
            Check(!C.AutoRefill(1)&&C.AutoRefill(0)&&C.AutoRefill(2)&&Continuing(),
                "configure a future dispatch without starting or stopping the current operation");
            Tap(X+95,659);
            Check(C.AutoRefill(1)&&C.AutoRecall(1),"restore a moving column's production setting");
            Tap(X+270,659);
            game.CheckSave(output);Draw();
            Check(Mixed()&&Continuing()&&C.AutoHomeSupport,"restore independent standing orders");
            view.FitPath(C.RunAt(1).Path,C.RunAt(0).Path);Snap(191);
            var goals=Enumerable.Range(0,Slots).Select(i=>C.RunAt(i).Path.Last()).ToArray();
            lead=StartRaid();
            Check(lead is {HomeSupport:true}&&Continuing()&&WarRules.HomeOrder(C.RunAt(0),lead)&&
                WarRules.HomeOrder(C.RunAt(2),lead),"only selected columns turn at the alarm");
            arrival=lead.End;
            Draw();Tap(183,114);Snap(192);
            Tap(cx-52,cy+7);
            Check(!C.AutoRecall(0)&&!C.AutoRecall(1)&&C.AutoRecall(2)&&WarRules.HomeOrder(C.RunAt(0),lead),
                "changing a single standing order keeps an existing return");
            Tap(cx-52,cy+7);
            Check(Mixed()&&Continuing(),"the alert switch leaves other missions alone");
            Back();Draw();
            ClickMarch(Vector2.zero,0,false,null);Draw();
            ClickMarch(Vector2.zero,0,false,null);Draw();
            Check(followingColumn&&column==0,"track first column on its recall");
            float returnZoom=view.MapZoom;
            W.Advance(arrival-1000);
            game.CheckSave(output);Draw();
            Check(Mixed()&&Continuing()&&C.RunAt(0).HomeWaiting&&C.RunAt(2).HomeWaiting,
                "only the selected columns are waiting at home after a reload");
            Check(current==1&&followingColumn,"arrived column waits for the home battle");
            Snap(193);
            var firstToggle=SpectateSwitchRect(WatchGroup.Column1).center;
            Tap(firstToggle.x,firstToggle.y);
            Check(WatchColumns(false,true,true)&&followingColumn,"only disable the first column's auto-watch");
            W.Advance(arrival);Draw();
            lead=Raid();
            Check(lead!=null&&Continuing()&&C.Defense.Aid.Where(a=>a.Defender&&!a.Npc&&a.Seat==C.Seat)
                .Select(a=>a.Column).OrderBy(i=>i).SequenceEqual(new[]{0,2}),"only columns one and three defend");
            Check(current==1&&followingColumn&&!WatchingHome,"third column's preference cannot open the first column's defense");
            var allOn=SpectateActionRect(WatchScope.All,true).center;
            Tap(allOn.x,allOn.y);
            Check(WatchSettings(true,true,true)&&current==3&&WatchingHome,"enable all opens the tracked column's live defense");
            W.Advance(Math.Min(lead.End-1,Now+4500));Snap(194);
            Check(live&&playback?.Battle.Ticks==lead.Battle.Ticks&&Continuing(),"observe defense during an ongoing mission");
            var siege=lead.Battle;
            W.Advance(lead.End);
            Draw();
            Check(current==1&&playback==null&&followingColumn&&view.MapZoom==returnZoom&&column==0,
                "follow the same column as it redeploys from home");
            Check(Continuing()&&Mixed()&&Raid()==null,"the excluded mission survives settlement unchanged");
            Debug.Log("WarCheck home raid selective OK - columns 1 and 3 defend, column 2 continues");

            // Every soldier in these two ground columns fought in the defense.
            // Compare against the original waves, independently of the new run.
            int[] DeployedIds()=>Enumerable.Range(0,Slots).SelectMany(i=>C.RunAt(i).Squad.Select(u=>u.Id)).ToArray();
            var dispatched=DeployedIds();
            game.CheckSave(output);
            Check(dispatched.SequenceEqual(DeployedIds())&&dispatched.Distinct().Count()==dispatched.Length&&
                dispatched.All(id=>C.Units.Count(u=>u.Id==id&&!u.Guard)==1&&WarRules.Away(C,id)),
                "restore each deployed soldier once and leave garrison troops at home");
            int resumed=-1;
            foreach(int slot in new[]{0,2})
            {
                var wave=C.Defense.Aid.Single(a=>!a.Npc&&a.Defender&&a.Seat==C.Seat&&a.Column==slot);
                var outcome=wave.Units.Select((u,n)=>(u.Id,u.Kind,Health:siege.SupportHealth(C.Seat,n,slot))).ToArray();
                var survivors=outcome.Where(u=>u.Health>0).ToArray();
                var fallen=outcome.Where(u=>u.Health<=0).ToArray();
                var r=C.RunAt(slot);
                Check(r is {Phase:0,HomeCallId:0,HomeFighting:false,HomeWaiting:false,Retreat:false}&&
                    r.Mission==(slot==0?2:0)&&r.Start>=arrival&&r.End>Now&&r.Path.Count>1&&
                    r.Path[0].X==Me.X&&r.Path[0].Y==Me.Y&&
                    r.Path.Last().X==goals[slot].X&&r.Path.Last().Y==goals[slot].Y,
                    "restart the interrupted road from home "+slot);
                var replacements=r.Squad.Where(u=>reserves.Any(v=>v.Id==u.Id&&v.Kind==u.Kind&&v.Health==u.Health)).ToArray();
                Check(r.Squad.Count==wave.Units.Count&&survivors.All(s=>r.Squad.Any(u=>
                    u.Id==s.Id&&u.Kind==s.Kind&&u.Health==s.Health)),"preserve the survivors and their health "+slot);
                Check(fallen.All(s=>C.Units.All(u=>u.Id!=s.Id)&&r.Dead.Any(u=>u.Id==s.Id))&&
                    replacements.Select(u=>u.Kind).OrderBy(k=>k).SequenceEqual(fallen.Select(u=>u.Kind).OrderBy(k=>k)),
                    "replace each casualty with one idle soldier of the same type "+slot);
                if(replacements.Length>0)resumed=slot;
            }
            Check(resumed>=0&&Continuing(),"a column replenished from reserves resumes beside the uninterrupted mission");
            SelectColumn(resumed);Draw();
            view.FitRoute(Run);Snap(195);
            long deadline=Run.End;
            W.Advance(Now+Math.Min(30000,(Math.Min(deadline,due)-Now)/3));
            Check(Continuing()&&Run.Phase==0&&Run.End==deadline&&(Run.X!=Me.X||Run.Y!=Me.Y),
                "the resumed march progresses beside the uninterrupted column");
            view.FitPath(Run.Path,C.RunAt(1).Path);Snap(196);
            int added=Run.RefilledLossIds.Length;
            Check(added>0&&!string.IsNullOrEmpty(Run.RefillNotice),"show the reserve dispatch after reload");
            Run.ClearUntil=W.End;
            W.Advance(deadline);
            Check(Run.Phase==1&&Send("fight",ids:Run.Squad.SelectMany(u=>new[]{u.Slot,u.Order}).ToArray(),source:resumed),
                "enter the original battle with the new troops");
            W.Advance(Now+Run.Duration+300000);
            game.CheckSave(output);
            SelectColumn(resumed);Draw();
            Check(Run.Phase==4&&Run.Dead.Count+Run.Squad.Count==Run.Original+added&&
                Run.Squad.All(u=>!WarRules.Away(C,u.Id)),"account for replacements exactly once at final return");
            Snap(197);
            Debug.Log($"WarCheck home raid redeployment OK - column {resumed+1} moving, same-type reserves, survivor health, save and reload");
            game.Dispose();

            // Repeat the same defense without idle infantry. Let the
            // tactical simulation determine the casualties.
            WarRun StartTrainingDefense()
            {
                NewDefenseCompany();
                missionRun=LaunchMixedColumns();
                due=missionRun.End;
                rosterIds=missionRun.Squad.Select(u=>u.Id).ToArray();
                var original=C.RunAt(2);
                Check(Send("homeAuto",0,1)&&Send("homeAuto",1,1)&&Send("homeAutoColumn",0,source:1)&&Mixed(),
                    "prepare the same mixed orders with no matching reserves");
                return original;
            }
            bool ImmediateEscort()=>C.AutoRefill(0)&&C.AutoRefill(1)&&!C.AutoRefill(2)&&Mixed();
            void FinishTrainingDefense(bool checkModes=false)
            {
                game.CheckSave(output);
                lead=StartRaid();
                Check(lead is {HomeSupport:true}&&Continuing(),"new attack with the same defenders");
                if(checkModes)
                {
                    Check(ImmediateEscort(),"restore the third column's immediate preference before combat");
                    SelectColumn(2);Draw();Tap(183,114);
                    Tap(cx+134,cy+7+77*2);
                    Check(homeRaidOpen&&C.AutoRefill(2)&&Mixed(),"enable replacement training during an alarm");
                    Tap(cx+134,cy+7+77*2);
                    Check(ImmediateEscort()&&WarRules.HomeOrder(C.RunAt(2),lead)&&Continuing(),
                        "choose immediate redeployment without changing the return order");
                    Snap(203);Back();Draw();
                    Tap(X+305,659);
                    Check(C.AutoRefill(2)&&WarRules.HomeOrder(C.RunAt(2),lead),"switch while returning to base");
                    Tap(X+305,659);
                    Check(ImmediateEscort()&&Continuing(),"restore immediate departure from the returning column");
                }
                W.Advance(lead.End-1000);
                game.CheckSave(output);
                lead=Raid();
                W.Advance(lead.End);
                W.Advance(lead.End);
                SelectColumn(2);Draw();
            }
            var escort=StartTrainingDefense();
            var goal=escort.Path.Last();
            int fallenId=escort.Squad.Single(u=>u.Kind==0).Id;
            int survivorId=escort.Squad.Single(u=>u.Kind==1).Id;
            int funds=C.Gold;
            FinishTrainingDefense();
            Check(Raid()==null&&Continuing()&&Run is {Phase:3,WaitingRefill:true}&&
                Run.Dead.Any(u=>u.Id==fallenId)&&C.Units.All(u=>u.Id!=fallenId)&&
                Run.Squad.Single().Id==survivorId&&WarRules.Away(C,survivorId),
                "hold the surviving escort tank while replacing its infantry");
            var recruit=C.Jobs.Single(j=>j.RefillColumn==3);
            int paid=C.Jobs.Sum(j=>j.Price);
            Check(!recruit.Build&&recruit.Kind==0&&recruit.Price==WarData.Prices[0]&&
                C.Gold==funds-paid&&Run.RefillJobIds.Single()==recruit.Id&&
                recruit.Start==Now&&recruit.End-Now==WarRules.TrainTime(W,C,0)*1000L,
                "queue exactly one standard infantry order at normal price and duration");
            W.Advance((Now+recruit.End)/2);
            game.CheckSave(output);
            SelectColumn(2);Draw();
            Check(Run.WaitingRefill&&C.Jobs.Single(j=>j.RefillColumn==3).Id==recruit.Id&&C.Gold==funds-paid,
                "restore the pending order without charging twice");
            view.Frame(Me.X,Me.Y,18);Snap(198);
            Tap(X+308,724);
            Check(tab==Tab.Queue,"open the production queue from the waiting column");
            Snap(199);
            W.Advance(recruit.End-1);
            Check(C.RunAt(2).WaitingRefill&&C.Units.All(u=>u.Id!=recruit.Id),"no early redeployment");
            W.Advance(recruit.End);
            game.CheckSave(output);
            SelectColumn(2);Draw();
            Check(Continuing()&&Run is {Phase:0,Mission:0,Redeployed:true,WaitingRefill:false}&&
                Run.Start==recruit.End&&Run.Path.Last().X==goal.X&&Run.Path.Last().Y==goal.Y&&
                Run.Squad.Count==2&&Run.Squad.Any(u=>u.Id==survivorId)&&Run.Squad.Any(u=>u.Id==recruit.Id&&u.Kind==0)&&
                WarRules.Away(C,recruit.Id)&&C.Units.Count(u=>u.Id==recruit.Id)==1&&
                C.Jobs.All(j=>j.RefillColumn!=3)&&C.Gold==funds-paid,"resume the original mission with the trained unit");
            view.FitRoute(Run);Snap(200);
            Debug.Log($"WarCheck home raid training OK - column 3 waited {(recruit.End-recruit.Start)/1000}s, infantry {recruit.Price} G, saved and resumed");
            game.Dispose();

            StartTrainingDefense();
            FinishTrainingDefense();
            var cancelJob=C.Jobs.Single(j=>j.RefillColumn==3);
            int refund=C.Gold+cancelJob.Price;
            Tap(X+205,ui.H-73);
            Check(confirm!=null,"show confirmation from the waiting column");
            Snap(201);
            Tap(cx-160,cy+92);
            Check(confirm==null&&Run.WaitingRefill,"dismiss confirmation and keep training");
            Tap(X+308,724);
            Tap(X+200,165);
            Check(confirm!=null,"open refill confirmation from the production queue");
            Tap(cx+157,cy+92);
            W.Advance(cancelJob.End+1);
            game.CheckSave(output);
            Check(C.RunAt(2) is {Phase:4,WaitingRefill:false}&&Continuing()&&C.Gold==refund&&
                C.Units.All(u=>u.Id!=cancelJob.Id)&&C.Jobs.All(j=>j.RefillColumn!=3),
                "undo only the unfinished batch, release the column and refund once");
            Debug.Log("WarCheck home raid training cancel OK - confirmation, queue, refund, reload");
            game.Dispose();

            // Repeat this exact loss with immediate departure selected in advance.
            var quick=StartTrainingDefense();
            var destination=quick.Path.Last();
            int tankId=quick.Squad.Single(u=>u.Kind==1).Id;
            int infantryId=quick.Squad.Single(u=>u.Kind==0).Id;
            int before=C.Gold;
            OpenCompany();Draw();Tap(X+205,698);
            Tap(cx+385,cy-38+82*2);
            Check(ImmediateEscort()&&C.AutoHomeSupport,"choose immediate return to the escort mission only");
            Tap(cx+217,cy-38+82*2);
            Check(C.AutoRefill(2),"restore training from the company panel");
            Tap(cx+385,cy-38+82*2);
            Snap(202);Back();Draw();
            FinishTrainingDefense(true);
            Check(ImmediateEscort()&&Continuing()&&C.Gold==before&&C.Jobs.Count==0&&
                Run is {Phase:0,Mission:0,Redeployed:true,WaitingRefill:false}&&Run.Start==Now&&
                Run.Squad.Single().Id==tankId&&Run.Dead.Any(u=>u.Id==infantryId)&&
                Run.Path.Last().X==destination.X&&Run.Path.Last().Y==destination.Y,
                "send survivors to the original destination immediately without charging for infantry");
            game.CheckSave(output);
            Check(ImmediateEscort()&&WarRules.Away(C,tankId)&&C.Units.All(u=>u.Id!=infantryId),
                "restore the reduced escort and the separate column policies");
            SelectColumn(2);Draw();view.FitRoute(Run);Snap(204);
            game.Dispose();

            // Switching during production must dispatch, whereas cancelling a
            // batch with the previous control leaves the column at home.
            StartTrainingDefense();
            FinishTrainingDefense();
            var pending=C.Jobs.Single(j=>j.RefillColumn==3);
            int restoredGold=C.Gold+pending.Price;
            int waitingTank=Run.Squad.Single().Id;
            W.Advance((Now+pending.End)/2);Draw();
            Tap(X+205,659);
            Check(confirm!=null&&Run.WaitingRefill&&C.AutoRefill(2),"confirm changing an active production order");
            Snap(205);
            Tap(cx-160,cy+92);
            Check(confirm==null&&Run.WaitingRefill&&C.AutoRefill(2)&&C.Gold==restoredGold-pending.Price&&
                C.Jobs.Any(j=>j.Id==pending.Id),"declining a mode change leaves the entire order in place");
            Tap(X+205,659);
            Tap(cx+157,cy+92);
            Check(ImmediateEscort()&&Continuing()&&C.Gold==restoredGold&&C.Jobs.All(j=>j.Id!=pending.Id)&&
                Run is {Phase:0,Mission:0,Redeployed:true,WaitingRefill:false}&&Run.Start==Now&&
                Run.Squad.Single().Id==waitingTank,"refund and redeploy a waiting column with its survivor");
            game.CheckSave(output);
            W.Advance(pending.End+1);
            Check(ImmediateEscort()&&C.Gold==restoredGold&&C.Units.All(u=>u.Id!=pending.Id)&&
                WarRules.Away(C,waitingTank),"no production or extra refund after changing mode and reloading");
            Debug.Log("WarCheck home raid modes OK - per-column preferences, immediate escort, mid-production refund and reload");
            game.Dispose();
        }
    }
}
#endif
