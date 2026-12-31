using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Coast
{
    // Explicit smoke test only. Four distinct game states communicate over TCP
    // bound to loopback, without opening the game's public LAN port.
    internal static class SurvivalLanTests
    {
        static void Check(bool ok,string step)
        {
            if(!ok)throw new InvalidOperationException("Survival LAN: "+step);
        }
        public static string Run()
        {
            using var host=SurvivalLan.Host(0);
            Check(!host.Closed&&!host.CanStart&&host.BoundPort>0,"loopback host");
            var peers=new List<SurvivalLan>{host};
            var cadence=Stopwatch.StartNew();
            void Wait(Func<bool> condition,string step)
            {
                // Bound the rate of accelerated test steps on fast machines. Each can
                // produce both a world update and a notice. Keep command bursts intact.
                if(host.Match!=null&&cadence.ElapsedMilliseconds<40)
                    Thread.Sleep(Math.Max(0,40-(int)cadence.ElapsedMilliseconds));
                cadence.Restart();
                var timeout=Stopwatch.StartNew();
                do
                {
                    foreach(var peer in peers)peer.Pump();
                    if(condition())return;
                    Thread.Sleep(1);
                }while(timeout.ElapsedMilliseconds<5000);
                throw new InvalidOperationException($"Survival LAN: timeout {step}, {host.Count} players");
            }
            SurvivalLan Join(int seat)
            {
                var peer=SurvivalLan.Join("127.0.0.1",host.BoundPort);
                peers.Add(peer);
                Wait(()=>peer.Connected&&peer.Team==seat,"seat "+seat);
                return peer;
            }
            try
            {
                var second=Join(2);
                var third=Join(3);
                var fourth=Join(4);
                var excess=SurvivalLan.Join("127.0.0.1",host.BoundPort);
                peers.Add(excess);
                Wait(()=>excess.Closed,"room full");
                Check(!host.CanStart,"start requires readiness");
                foreach(var peer in peers)peer.SetReady(true);
                Wait(()=>host.CanStart&&fourth.SeatReady(2),"ready");
                host.Start();
                Wait(()=>second.Match!=null&&third.Match!=null&&fourth.Match!=null,"start");
                var m=host.Match;
                var view=second.Match;
                Check(m.WeatherEnabled&&view.WeatherEnabled&&m.Conditions.Speed==view.Conditions.Speed&&
                    view.Conditions.Weather==WeatherMode.Rain,"shared weather");
                Check(view.LocalTeam==2&&view.PlayerCount==4&&view.Tiles.Length==1232,"match");
                Check(m.Units.Count==0&&view.Units.Count==0&&third.Match.Units.Count==0&&
                    fourth.Match.Units.Count==0,"No predeployed units on any seat");
                foreach(var peer in new[]{host,second,third,fourth})
                    Check(peer.Match.Owned(0)==12&&peer.Match.Owned(peer.Team)==1&&
                        peer.Match.Bases[(peer.Team-1)*2].team==peer.Team&&peer.Match.Bases[(peer.Team-1)*2].gold==100,"One port and 100 G per player");
                var port=view.Bases.Find(b=>b.team==2&&b.port);
                second.Recruit(port,Kind.Tank);
                Wait(()=>second.TakeNotice()!=null,"Insufficient starting funds");
                Check(port.gold==100&&m.Units.Count==0,"Rejected tank is free");
                m.Produce(m.Bases[0],Kind.Infantry,1);
                for(int i=0;i<40*Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks&&port.gold==300,"Save for armor and helicopter");
                Check(m.TestUpgrade(m.Bases[4],3)&&m.Produce(m.Bases[4],Kind.Heli,3)!=null,"Scout production");
                Check(second.SupportsRallyPoint,"rally point negotiation");
                second.SetRallyPoint(port,view.Bases[3].tile);
                Wait(()=>port.rallyPoint==view.Bases[3].tile,"remote base rally");
                Check(m.Bases[2].rallyPoint==m.Bases[3].tile&&third.Match.Bases[2].rallyPoint==null,"private rally");
                second.Recruit(port,Kind.Tank);
                Wait(()=>port.production.Count==1,"tank reservation");
                second.Recruit(port,Kind.Infantry);
                Wait(()=>port.production.Count==2,"multiple reservations");
                int deleted=port.production[1].id;
                Check(port.gold==20&&view.Population(2).used==6&&third.Match.Bases[2].production.Count==0,"private production");
                Check(second.SupportsAutoProduction&&second.SupportsProductionCycle,"Auto-production negotiation");
                second.SetAutoProduction(port,Kind.Tank,true);
                Wait(()=>port.autoProduction.Next==Kind.Tank,"Enable automatic tank production remotely");
                Check(second.SupportsAutoPause,"Pause negotiation");
                second.SetAutoProductionPaused(port,true);
                Wait(()=>port.autoProduction.Paused,"Pause a single default unit remotely");
                Check(m.Bases[2].autoProduction.Paused&&!third.Match.Bases[2].autoProduction.Paused,"Private pause state");
                Check(second.SupportsAutoQuantity,"Quantity negotiation");
                second.ChangeAutoQuantity(port,Kind.Tank,1);
                Wait(()=>port.autoProduction.Quantity(Kind.Tank)==2,"Single automatic tank batch");
                second.ChangeAutoQuantity(port,Kind.Tank,1);
                second.ChangeAutoQuantity(port,Kind.Tank,-1);
                second.SetAutoProduction(port,Kind.Infantry,true);
                Wait(()=>port.autoProduction.IndexOf(Kind.Infantry)==1,"Append infantry after tank remotely");
                Check(m.Bases[2].autoProduction.Next==Kind.Tank&&third.Match.Bases[2].autoProduction.Count==0&&
                    port.gold==20&&port.production.Count==2,"Private automatic order waits behind manual work");
                Check(second.SupportsCycleReorder,"Cycle reorder negotiation");
                second.ReorderCycle(port,Kind.Infantry,Kind.Tank);
                Wait(()=>port.autoProduction.Next==Kind.Infantry,"Remote reorder before tank");
                Check(port.autoProduction.Paused&&port.autoProduction.Quantity(Kind.Tank)==2,"Keep pause through edits");
                second.SetAutoProductionPaused(port,false);
                Wait(()=>!port.autoProduction.Paused,"Resume remote cycle");
                Check(m.Bases[2].autoProduction.IndexOf(Kind.Tank)==1&&port.autoProduction.Quantity(Kind.Tank)==2&&
                    third.Match.Bases[2].autoProduction.Count==0&&
                    port.gold==20&&port.production.Count==2,"Only the owner's future orders move");
                second.SetAutoProduction(port,Kind.Tank,false);
                Wait(()=>port.autoProduction.Next==Kind.Infantry&&port.autoProduction.Count==1,"Remove just the tank remotely");
                second.SetAutoProduction(port,Kind.Infantry,false);
                Wait(()=>port.autoProduction.Count==0,"Disable automatic production remotely");
                int tankId=port.production[0].id;
                m.Bases[2].production[0].elapsed=12;
                second.ReorderProduction(port,deleted,tankId);
                Wait(()=>port.production[0].id==deleted&&port.production[1].elapsed==12,"pause part-built tank over LAN");
                Check(port.gold==20&&view.Population(2).used==6&&m.Bases[2].production[1].id==tankId,"reorder without charge");
                second.ReorderProduction(port,tankId,deleted);
                Wait(()=>port.production[0].id==tankId&&port.production[0].elapsed==12,"resume tank over LAN");
                second.CancelProduction(port,deleted);
                Wait(()=>port.production.Count==1&&second.TakeNotice()?.Contains("환불")==true,"cancel pending");
                Check(port.gold==120&&view.Population(2).used==4,"full refund");
                second.CancelProduction(port,deleted);
                Wait(()=>second.TakeNotice()!=null,"old ID rejected");
                Check(m.Bases[2].production.Count==1&&m.Bases[2].gold==120,"no duplicate refund");
                m.FinishTestProduction(m.Bases[2]);
                Wait(()=>view.Units.Count>0&&third.Match.Units.Count>0,"first purchases");
                Check(m.Units.Count==3&&view.Units.Count==1&&view.Units[0].team==2,"private fog");
                var armor=view.Units.Find(u=>u.kind==Kind.Tank);
                var actual=m.Units.Find(u=>u.id==armor.id);
                Check(armor.goal==port.rallyPoint&&actual.goal==m.Bases[3].tile,"automatic movement on production");
                second.SetRallyPoint(port,port.tile);
                Wait(()=>port.rallyPoint==null,"clear remote rally");
                Check(armor.goal==view.Bases[3].tile,"retain previous route");
                var group=new List<StrategyUnit>{armor};
                second.Hold(group,true);
                Wait(()=>armor.holdFire,"ceasefire");
                Check(actual.holdFire&&view.Units.Contains(armor),"identity retained");
                var hq=view.Bases[3];
                Check(hq.team==0&&hq.gold==0,"Neutral inland base");
                second.Recruit(hq,Kind.Infantry);
                Wait(()=>second.TakeNotice()!=null,"Cannot produce from neutral base");
                second.Move(group,hq.tile,null,false);
                Wait(()=>armor.goal==hq.tile,"move");
                Check(actual.goal.id==hq.tile.id&&m.ActingTeam==1,"authoritative order");
                Check(second.SupportsOrderQueue,"queue negotiation");
                second.Move(group,port.tile,null,true,attackMove:true,append:true);
                second.Move(group,hq.tile,null,false,append:true);
                Wait(()=>armor.QueuedCount==2,"queued rally and move snapshot");
                Check(armor.pending.Peek().attackMove&&actual.QueuedCount==2&&actual.goal.id==hq.tile.id,"host preserves active order");
                Check(second.SupportsCancelLastUnitOrder,"unit order cancellation negotiated");
                second.CancelLastUnitOrder(group);
                Wait(()=>armor.QueuedCount==1&&armor.pending.Peek().attackMove,"undo last move only");
                Check(actual.QueuedCount==1&&actual.goal.id==hq.tile.id&&armor.goal==hq.tile,"active move preserved");
                second.TakeNotice();
                Check(second.SupportsClearUnitQueue,"clear unit queue negotiated");
                second.Patrol(group,port.tile,true);
                second.ClearUnitQueue(group);
                Wait(()=>armor.QueuedCount==0&&armor.goal==hq.tile,"clear pending move and patrol before next snapshot");
                Check(actual.goal.id==hq.tile.id&&actual.QueuedCount==0,"host preserves active order after Ctrl+S");
                second.TakeNotice();
                second.Halt(group);
                Wait(()=>armor.goal==null&&armor.QueuedCount==0,"clear queued orders");
                Check(second.SupportsPatrol,"patrol negotiation");
                second.Patrol(group,hq.tile,false);
                second.Patrol(group,port.tile,true);
                Wait(()=>armor.Patrolling&&armor.patrolRoute.Count==3,"patrol snapshot");
                Check(armor.goal==hq.tile&&armor.patrolRoute[0]==armor.tile&&armor.patrolRoute[2]==port.tile&&
                    actual.Patrolling&&actual.patrolIndex==1,"authoritative patrol circuit");
                second.Move(group,hq.tile,null,false,append:true);
                second.CancelLastUnitOrder(group);
                second.CancelLastUnitOrder(group);
                Wait(()=>armor.QueuedCount==0&&armor.Patrolling&&armor.patrolRoute.Count==2,"rapid queue and patrol cancellation");
                Check(actual.patrolRoute.Count==2&&actual.goal.id==hq.tile.id&&armor.goal==hq.tile,"keep active patrol");
                second.TakeNotice();
                second.Patrol(group,port.tile,true);
                second.Move(group,port.tile,null,false,append:true);
                Wait(()=>armor.patrolRoute.Count==3&&armor.QueuedCount==1,"patrol plus exit");
                second.ClearUnitQueue(group);
                Wait(()=>armor.QueuedCount==0&&armor.patrolRoute.Count==2&&armor.goal==hq.tile,"clear extensions and exit together");
                second.TakeNotice();
                Check(second.SupportsHoldPosition,"position hold negotiation");
                second.HoldPosition(group);
                Wait(()=>armor.HoldingPosition&&!armor.Patrolling&&armor.goal==null,"replace patrol with position hold");
                Check(actual.HoldingPosition&&actual.next==null&&!actual.holdFire,"authoritative position hold");
                second.Hold(group,true);
                Wait(()=>armor.HoldingPosition&&armor.holdFire,"ceasefire while holding position");
                second.Hold(group,false);
                Wait(()=>armor.HoldingPosition&&!armor.holdFire,"resume fire in place");
                second.Halt(group);
                Wait(()=>!armor.HoldingPosition&&armor.goal==null,"release position hold");
                second.Move(group,hq.tile,null,false);
                Wait(()=>armor.goal==hq.tile,"resume after stop");
                for(int i=0;i<25*Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks,"tank reaches neutral base");
                Check(actual.tile==m.Bases[3].tile&&hq.team==0&&hq.held==0,"armor cannot capture");
                Check(second.SupportsRallyLeader,"leader rally negotiation");
                Check(second.SupportsRallyRoute&&second.SupportsRallyAttackMove,"rally attack move negotiation");
                var stop=view.Tiles[view.Bases[2].tile.neighbors[0]];
                Check(second.SupportsRallyPatrol,"patrol rally negotiation");
                Check(second.SupportsRallyHold,"hold rally negotiation");
                second.SetRallyPoint(port,stop,hold:true);
                Wait(()=>port.rallyHold&&port.rallyPoint==stop,"remote hold point");
                Check(m.Bases[2].rallyHold&&!third.Match.Bases[2].rallyHold,"private hold point");
                second.SetRallyPoint(port,stop,patrol:true);
                Wait(()=>port.rallyPatrol&&port.rallyPoint==stop,"remote patrol waypoint");
                second.SetRallyPoint(port,hq.tile,append:true,attackMove:true);
                Wait(()=>port.rallyAttackMove&&port.RallyCount==2,"remote attack move waypoint");
                second.SetRallyLeader(port,armor,append:true);
                Wait(()=>port.RallyCount==3&&port.rallyLeader==armor,"two rally stops then escort");
                Check(port.rallyWaypoints[0]==(stop,false,true,false)&&port.rallyWaypoints[1]==(hq.tile,true,false,false)&&
                    m.Bases[2].RallyCount==3&&third.Match.Bases[2].RallyCount==0,"ordered private route");
                Check(second.SupportsCancelLastRally,"last rally negotiation");
                second.CancelLastRally(port);
                Wait(()=>port.RallyCount==2&&port.rallyAttackMove&&port.rallyPoint==hq.tile,"remove escort only");
                second.CancelLastRally(port);
                Wait(()=>port.RallyCount==1&&port.rallyPatrol&&port.rallyPoint==stop,"restore patrol");
                second.SetRallyPoint(port,hq.tile,append:true,hold:true);
                second.SetRallyLeader(port,armor,append:true);
                second.CancelLastRally(port);
                Wait(()=>port.RallyCount==2&&port.rallyHold&&port.rallyPoint==hq.tile,"undo before snapshot");
                second.CancelLastRally(port);
                second.CancelLastRally(port);
                Wait(()=>port.RallyCount==0&&m.Bases[2].RallyCount==0,"two rapid cancellations");
                Check(second.SupportsClearRallyQueue,"keep first rally negotiation");
                second.SetRallyPoint(port,stop,attackMove:true);
                second.SetRallyPoint(port,hq.tile,append:true,hold:true);
                second.SetRallyLeader(port,armor,append:true);
                second.ClearRallyQueue(port);
                Wait(()=>port.RallyCount==1&&port.rallyPoint==stop&&port.rallyAttackMove&&
                    m.Bases[2].RallyCount==1&&m.Bases[2].rallyAttackMove,"clear rally before snapshot");
                Check(third.Match.Bases[2].rallyPoint==null&&port.rallyLeader==null,"first rally stays private");
                second.SetRallyLeader(port,armor);
                second.ClearRallyQueue(port);
                Wait(()=>port.RallyCount==1&&port.rallyLeader==armor,"rally leader snapshot");
                Check(m.Bases[2].rallyLeader==actual&&third.Match.Bases[2].rallyPoint==null,"private rally leader");
                second.Recruit(port,Kind.Infantry);
                Wait(()=>port.production.Count==1,"reserved Infantry");
                m.FinishTestProduction(m.Tiles[port.tile.id].site);
                Wait(()=>view.Units.Exists(u=>u.kind==Kind.Infantry),"occupation squad");
                var foot=view.Units.Find(u=>u.kind==Kind.Infantry);
                Check(foot.Escorting&&foot.focus==armor,"remote automatic escort");
                second.SetRallyLeader(port,foot);
                Wait(()=>port.rallyLeader==foot,"replace remote rally leader");
                second.Move(new List<StrategyUnit>{foot},hq.tile,null,false,attackMove:true);
                Wait(()=>foot.AttackMoving&&foot.goal==hq.tile,"attack move snapshot");
                Check(m.Units.Find(u=>u.id==foot.id).AttackMoving,"authoritative attack move");
                Check(second.SupportsEscort,"escort negotiation");
                second.Escort(new(){armor,foot},foot);
                Wait(()=>armor.Escorting&&armor.focus==foot&&armor.goal==foot.Location,"remote escort");
                Check(actual.focus.id==foot.id&&foot.AttackMoving&&foot.goal==hq.tile,"leader keeps orders");
                second.Escort(new(){foot},armor);
                Wait(()=>second.TakeNotice()!=null,"reject circular escort");
                for(int i=0;i<100*Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks&&hq.team==2&&hq.gold>=360,"Capture and fund neutral base");
                second.Disband(new List<StrategyUnit>{foot});
                Wait(()=>!view.Units.Contains(foot),"release occupation squad");
                Check(port.rallyPoint==null&&m.Bases[2].rallyLeader==null,"release remote rally leader on disband");
                Check(!armor.Escorting&&armor.goal==null,"escort ends on disband");
                second.Halt(group);
                Wait(()=>armor.goal==null,"stop");
                var enemy=m.Units.Find(u=>u.team==1);
                second.Disband(new List<StrategyUnit>{enemy});
                Wait(()=>second.TakeNotice()!=null,"ownership validation");
                Check(m.Units.Contains(enemy),"foreign troops safe");
                StrategyUnit purchase=null;
                second.Recruited+=u=>purchase=u;
                int gold=hq.gold;
                second.Recruit(hq,Kind.Infantry);
                Wait(()=>hq.production.Count==1,"reserved Infantry");
                m.FinishTestProduction(m.Tiles[hq.tile.id].site);
                Wait(()=>purchase!=null,"purchase");
                Check(purchase.team==2&&hq.gold==gold-Rules.Get(Kind.Infantry).cost,"charge once");
                var rally=new List<StrategyUnit>{armor,purchase};
                second.Move(rally,hq.tile,null,true);
                Wait(()=>armor.goal==hq.tile&&purchase.goal==hq.tile,"rally");
                var patient=purchase;
                // A concealed unit cannot be ordered into ambush when spotted
                // by a third player. Only the observed status must cross the wire.
                var woods=Array.Find(m.Tiles,t=>t.terrain==GroundType.Forest&&t.col>14&&t.col<28);
                actual.tile=woods;
                m.Halt(actual);
                var scout=m.Units.Find(u=>u.team==3&&u.Air);
                var save=scout.tile;
                scout.tile=woods;
                int start=m.Ticks;
                void Advance(int until=0)
                {
                    // Run every simulation tick, but only transmit the snapshot under test.
                    // Pumping a whole accelerated game at 10 Hz in a burst can exhaust the
                    // connection's packet budget even on loopback.
                    do { m.Tick();m.Tick(); } while(m.Ticks<until);
                    Wait(()=>view.Ticks==m.Ticks&&third.Match.Ticks==m.Ticks,"snapshot");
                }
                Advance();
                Check(view.ObservedByEnemy(armor)&&!view.CanStartAmbush(armor),"third team detection");
                Check(second.SupportsAttackRally,"attack rally negotiation");
                second.SetAttackRally(port,view.Bases[4],null);
                Wait(()=>port.attackRally&&port.rallyPoint==view.Bases[4].tile,"hostile base rally");
                var scoutContact=view.Units.Find(u=>u.id==scout.id);
                Check(scoutContact!=null,"visible helicopter");
                second.SetAttackRally(port,null,scoutContact);
                Wait(()=>port.rallyUnit==scoutContact&&port.attackRally,"enemy rally snapshot");
                Check(m.Bases[2].rallyUnit==scout&&third.Match.Bases[2].rallyPoint==null,"private hostile target");
                scout.tile=save;
                Advance();
                Check(port.rallyPoint==null&&m.Bases[2].rallyPoint==null,"clear when enemy is hidden");
                second.SetAttackRally(port,null,scoutContact);
                Wait(()=>second.TakeNotice()!=null,"reject hidden rally target");
                Check(!view.ObservedByEnemy(armor)&&view.CanStartAmbush(armor),"concealment");
                Check(m.RepairsEnabled&&view.RepairsEnabled,"repair handshake");
                Check(m.TiersEnabled&&view.TiersEnabled&&hq.tier==1,"tier handshake");
                Check(m.TurretsEnabled&&view.TurretsEnabled,"turret handshake");
                second.Upgrade(view.Bases[0]);
                Wait(()=>second.TakeNotice()!=null,"refuse opposing upgrade");
                second.Recruit(hq,Kind.Fighter);
                Wait(()=>second.TakeNotice()?.Contains("G")==true,"refuse unfunded T3 production");
                Check(!hq.Upgrading&&hq.production.Count==0&&view.AutoUpgradeProductionEnabled,"atomic rejection");
                Check(m.BaseHealthEnabled&&view.BaseHealthEnabled&&hq.HP==200&&hq.MaxHP==200,"independent HP on capture");
                Check(m.TierSightEnabled&&view.TierSightEnabled,"tier sight handshake");
                var outside=Array.Find(m.Tiles,t=>!t.sea&&t.terrain==GroundType.Plain&&
                    hq.tile.Distance(t)==m.BaseSight(2)&&!m.Visible(t,2)&&m.ClearSight(hq.tile,t));
                Check(outside!=null,"unobserved edge of next tier");
                var oldTile=enemy.tile;
                enemy.tile=outside;
                Advance();
                Check(!view.Visible(view.Tiles[outside.id])&&!view.Units.Exists(u=>u.id==enemy.id),"T1 fog on peer");
                int funds=hq.gold;
                second.Upgrade(hq);
                second.Upgrade(hq);
                Wait(()=>hq.Upgrading&&second.TakeNotice()!=null,"only one tier per request");
                var hostSite=m.Bases[view.Bases.IndexOf(hq)];
                var hiddenSite=third.Match.Bases[view.Bases.IndexOf(hq)];
                Check(hq.tier==1&&hq.gold==funds-60&&hq.upgradeRemaining==hostSite.UpgradeTicks&&
                    !hiddenSite.Upgrading,"private upgrade timer and payment");
                second.CancelUpgrade(hq);
                second.CancelUpgrade(hq);
                Wait(()=>!hq.Upgrading&&hq.gold==funds&&second.TakeNotice()!=null,"cancel and refund once");
                var ownPort=m.Tiles[port.tile.id].site;
                int before=ownPort.gold;
                ownPort.gold=hostSite.gold=400;
                Advance();
                second.RecruitGroup(new(){port,hq},Kind.Repair,ProductionMode.PerBase);
                Wait(()=>port.Upgrading&&hq.Upgrading&&port.production.Count==1&&hq.production.Count==1,
                    "remote production starts both upgrades");
                Check(port.gold==140&&hq.gold==140&&port.production[0].elapsed==0&&hq.production[0].elapsed==0,
                    "private waiting jobs prepaid");
                Check(port.autoUpgradeMask==2&&hq.autoUpgradeMask==2&&hiddenSite.autoUpgradeMask==0,
                    "only owner receives automatic upgrade flags");
                var refundPlan=new List<(StrategyBase site,ProductionOrder job)>();
                view.PlanProductionCancellation(new(){port,hq},port,port.production[0].id,2,ProductionCancel.All,refundPlan);
                Check(view.ProductionUpgradeRefund(refundPlan)==120,"peer previews both construction refunds");
                second.CancelProductionGroup(new(){port,hq},port,port.production[0].id,ProductionCancel.All);
                Wait(()=>!port.Upgrading&&!hq.Upgrading&&port.production.Count==0&&hq.production.Count==0,
                    "cancel last dependents at both bases");
                Check(port.gold==400&&hq.gold==400&&ownPort.autoUpgradeMask==0&&hostSite.autoUpgradeMask==0,
                    "two full remote refunds");
                second.TakeNotice();
                Check(view.AutoUpgradeTransferEnabled,"transfer rules negotiated");
                second.Recruit(port,Kind.Artillery);
                Wait(()=>port.Upgrading&&port.production.Count==1,"reserve artillery at the port");
                int transferId=port.production[0].id;
                second.TransferProduction(port,hq,transferId,0);
                Wait(()=>!port.Upgrading&&port.production.Count==0&&hq.Upgrading&&hq.production.Count==1,
                    "transfer construction to HQ");
                Check(port.gold==180&&hq.gold==340&&hq.production[0].payer==port&&hq.production[0].id==transferId&&
                    hq.autoUpgradeMask==2&&hiddenSite.autoUpgradeMask==0,"private transfer costs and original payer");
                second.CancelProduction(hq,transferId);
                Wait(()=>!hq.Upgrading&&hq.production.Count==0&&port.gold==400&&hq.gold==400,"return both deposits");
                second.TakeNotice();
                second.RecruitGroup(new(){port,hq},Kind.Repair,ProductionMode.PerBase);
                Wait(()=>port.Upgrading&&hq.Upgrading&&port.production.Count==1&&hq.production.Count==1,"restart both");
                second.RecruitGroup(new(){port,hq},Kind.Infantry,ProductionMode.PerBase);
                Wait(()=>port.production.Count==2&&hq.production.Count==2,"remote ready orders");
                Advance();
                Check(port.production[0].elapsed==0&&hq.production[0].elapsed==0&&
                    port.production[1].elapsed>0&&hq.production[1].elapsed>0&&
                    view.ActiveProduction(port)==port.production[1]&&view.ActiveProduction(hq)==hq.production[1],
                    "remote progress skips tier waits at both bases");
                second.CancelProductionGroup(new(){port,hq},port,port.production[1].id,ProductionCancel.All);
                Wait(()=>port.production.Count==1&&hq.production.Count==1,"cancel both active orders");
                second.CancelUpgradeGroup(new(){port,hq});
                Wait(()=>!port.Upgrading&&!hq.Upgrading&&port.production.Count==0&&hq.production.Count==0,
                    "withdraw remote prerequisites");
                Check(port.gold==400&&hq.gold==400,"remote dependent jobs refunded");
                second.TakeNotice();
                ownPort.gold=200;
                hostSite.gold=400;
                Advance();
                int portGold=port.gold,baseGold=hq.gold;
                second.UpgradeGroup(new(){port,hq,view.Bases[0]});
                Wait(()=>port.Upgrading&&hq.Upgrading,"multi-base upgrade");
                Check(port.gold==portGold-60&&hq.gold==baseGold-60&&!m.Bases[0].Upgrading&&
                    ownPort.upgradeRemaining==hostSite.upgradeRemaining,"simultaneous host payment");
                second.UpgradeGroup(new(){port,hq});
                Wait(()=>port.PlannedTier==3&&hq.PlannedTier==3,"reserve T3 at both sites");
                Check(port.gold==portGold-180&&hq.gold==baseGold-180&&hiddenSite.queuedUpgrades==0&&
                    hostSite.upgradeRemaining==hostSite.UpgradeTicks,"private queue and unchanged clock");
                second.Upgrade(hq);
                Wait(()=>hq.PlannedTier==4&&hq.gold==baseGold-360,"reserve T4");
                second.CancelUpgrade(hq,UpgradeCancel.Last);
                Wait(()=>hq.PlannedTier==3&&hq.gold==baseGold-180,"undo T4");
                second.CancelUpgradeGroup(new(){port,hq},UpgradeCancel.Last);
                Wait(()=>port.PlannedTier==2&&hq.PlannedTier==2&&port.gold==portGold-60&&hq.gold==baseGold-60,
                    "undo last step at both bases");
                second.UpgradeGroup(new(){port,hq});
                Wait(()=>port.PlannedTier==3&&hq.PlannedTier==3,"requeue before full refund");
                second.TakeNotice();
                second.CancelUpgradeGroup(new(){port,hq,port,view.Bases[0]});
                Wait(()=>!port.Upgrading&&!hq.Upgrading&&second.TakeNotice()?.Contains("360 G")==true,
                    "one cancellation receipt for two remote upgrades");
                Check(port.gold==portGold&&hq.gold==baseGold&&ownPort.gold==portGold&&hostSite.gold==baseGold,
                    "each remote base gets its own refund");
                second.UpgradeGroup(new(){port,hq,view.Bases[0]},maximum:true);
                Wait(()=>port.PlannedTier==3&&hq.PlannedTier==4,"maximum across separate remote budgets");
                Check(ownPort.gold==portGold-180&&hostSite.gold==baseGold-360&&hiddenSite.queuedUpgrades==0,
                    "host maximum payment and queue privacy");
                int portLeft=ownPort.upgradeRemaining,hqLeft=hostSite.upgradeRemaining;
                second.CancelUpgradeGroup(new(){port,hq,port,view.Bases[0]},UpgradeCancel.Queued);
                Wait(()=>port.PlannedTier==2&&hq.PlannedTier==2&&second.TakeNotice()?.Contains("420 G")==true,
                    "queued-only cancellation in one packet");
                Check(port.gold==portGold-60&&hq.gold==baseGold-60&&ownPort.upgradeRemaining==portLeft&&
                    hostSite.upgradeRemaining==hqLeft,"preserve both active upgrades and return each deposit");
                second.CancelUpgradeGroup(new(){port,hq});
                Wait(()=>!port.Upgrading&&!hq.Upgrading,"refund maximum");
                second.Upgrade(hq,maximum:true);
                Wait(()=>hq.PlannedTier==4&&hq.gold==baseGold-360,"maximum single remote base");
                second.CancelUpgrade(hq,UpgradeCancel.Queued);
                Wait(()=>hq.PlannedTier==2&&hq.gold==baseGold-60&&hq.Upgrading,"clear single remote queue");
                second.CancelUpgrade(hq);
                Wait(()=>!hq.Upgrading&&hq.gold==baseGold,"refund maximum single remote base");
                second.UpgradeGroup(new(){port,hq});
                Wait(()=>port.Upgrading&&hq.Upgrading,"restart after bulk refund");
                second.CancelUpgrade(port);
                Wait(()=>!port.Upgrading&&port.gold==portGold&&hq.Upgrading,"refund one base in group");
                ownPort.gold=before;
                second.TakeNotice();
                // Keep the scouting fixture in place while construction progresses.
                while(hostSite.upgradeRemaining>2)m.TickUpgrade(hostSite);
                Advance();
                Check(!hq.Upgrading&&hq.tier==2&&hq.HP==300&&hiddenSite.tier==1,"tier completion and fog");
                Check(view.Visible(view.Tiles[outside.id])&&view.Units.Exists(u=>u.id==enemy.id)&&
                    !fourth.Match.Units.Exists(u=>u.id==enemy.id),"T2 immediately reveals only to observing peer");
                var contact=view.Units.Find(u=>u.id==enemy.id);
                second.Move(new(){patient},port.tile,null,false);
                second.Move(new(){patient},contact.tile,contact,false,append:true);
                Wait(()=>patient.QueuedCount==1&&patient.pending.Peek().focus==contact,"queued target identity");
                enemy.tile=oldTile;
                Advance();
                Check(patient.QueuedCount==1&&patient.pending.Peek().focus==null&&
                    patient.pending.Peek().dest.id==outside.id,"hidden queued contact cannot reveal movement");
                second.CancelLastUnitOrder(new(){patient});
                Wait(()=>patient.goal==port.tile&&patient.QueuedCount==0,"cancel hidden attack without stopping");
                second.TakeNotice();
                second.Halt(new(){patient});
                Wait(()=>patient.goal==null&&patient.QueuedCount==0,"stop after cancellation");
                second.Recruit(hq,Kind.Repair);
                Wait(()=>hq.production.Count==1,"reserved Repair");
                m.FinishTestProduction(m.Tiles[hq.tile.id].site);
                Wait(()=>purchase?.kind==Kind.Repair,"repair production");
                var service=m.Units.Find(u=>u.id==purchase.id);
                service.tile=actual.tile;
                actual.hp=150;
                second.Move(new(){purchase},armor.tile,armor,false);
                Wait(()=>purchase.focus==armor,"escort friendly unit");
                Advance(start+Battle.Hz);
                Check(armor.hp==165&&armor.repairedUntil>view.Ticks&&actual.hp==armor.hp,"remote repair and marker");
                Check(m.MedicsEnabled&&view.MedicsEnabled,"medic handshake");
                second.Recruit(port,Kind.Medic);
                Wait(()=>port.production.Count==1,"reserved Medic");
                m.FinishTestProduction(m.Tiles[port.tile.id].site);
                Wait(()=>purchase?.kind==Kind.Medic,"medic production");
                var injured=m.Units.Find(u=>u.id==patient.id);
                injured.hp=50;
                m.Units.Find(u=>u.id==purchase.id).tile=injured.tile;
                second.Move(new(){purchase},patient.tile,patient,false);
                Wait(()=>purchase.focus==patient,"follow wounded infantry");
                Advance(start+2*Battle.Hz);
                Check(patient.hp==65&&patient.repairedUntil>view.Ticks&&injured.hp==patient.hp,"synchronized treatment");
                second.Disband(new List<StrategyUnit>{patient});
                Wait(()=>patient.hp==0,"disband");
                second.Ambush(group,true,true);
                Wait(()=>armor.AutoAmbush,"auto ambush");
                Check(hq.Income==6&&hq.Capacity==500,"Tier income negotiated");
                for(int i=0;i<85*Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks&&hq.gold==500,"T2 balance above legacy ceiling");
                Check(third.Match.Bases[3].HP==1&&third.Match.Bases[view.Bases.IndexOf(hq)].gold==1,"Higher balance remains private");
                scout.tile=m.Bases[3].tile;
                scout.fireMode=FireMode.Hold;
                int beforeShot=scout.hp;
                Advance();
                bool miss=m.WeatherMiss(-1-hq.tile.id,hq.turretTick,scout.id);
                Check(hq.turretVictim?.id==scout.id&&hq.turretTick==m.Bases[3].turretTick&&
                    hq.turretMissed==miss&&hq.turretVictim.hp==beforeShot-(miss?0:StrategyBase.TurretDamage(2)),
                    "turret shot and damage under shared weather");
                Check(fourth.Match.Bases[3].turretVictim==null,"no hidden turret shot");
                // Remove higher-priority unit targets from the helicopter's range.
                foreach(var unit in m.Units)if(unit.team==2){m.Halt(unit);unit.tile=woods;}
                scout.fireMode=FireMode.Auto;
                scout.ready=0;
                // This check needs an actual hit to exercise recovery and repair below.
                while(m.WeatherMiss(scout.id,scout.shots+1,-1-hq.tile.id))scout.shots++;
                Advance();
                Check(hq.HP==300-scout.Spec.damage&&hq.gold==500&&third.Match.Bases[3].HP==hq.HP,
                    $"base HP defender {hq.HP}, attacker {third.Match.Bases[3].HP}, gold {hq.gold}, damage {scout.Spec.damage}");
                scout.fireMode=FireMode.Hold;
                scout.tile=save;
                int damaged=hq.HP;
                int firstHeal=((m.Bases[3].hitUntil+Battle.Hz-1)/Battle.Hz)*Battle.Hz;
                while(m.Ticks<firstHeal)m.Tick();
                Wait(()=>view.Ticks==m.Ticks,"first recovery snapshot");
                Check(hq.HP==damaged+6&&hq.RecoveryPerSecond==6&&hq.HP==m.Bases[3].HP,
                    "host and defender agree on T2 recovery");
                var remoteTruck=view.Units.Find(u=>u.id==service.id);
                service.tile=m.Tile(m.Bases[3].tile.col-2,m.Bases[3].tile.row);
                m.Bases[3].HP=100;
                m.Bases[3].hitUntil=m.Ticks+12*Battle.Hz;
                Advance();
                Check(view.BaseRepairsEnabled&&remoteTruck.RepairSite==hq&&remoteTruck.next!=null,
                    "remote automatic base repair approach");
                for(int i=0;i<6*Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks&&third.Match.Ticks==m.Ticks,"base repair snapshot");
                Check(hq.HP>100&&hq.HP==m.Bases[3].HP&&hq.repairedUntil>view.Ticks&&
                    third.Match.Bases[3].HP==1&&third.Match.Bases[3].repairedUntil==0,
                    "base repair HP and marker respect fog");
                m.Halt(service);
                service.tile=m.Tile(m.Bases[3].tile.col-5,m.Bases[3].tile.row);
                m.Bases[3].HP=60;
                m.Bases[3].hitUntil=m.Ticks+40*Battle.Hz;
                Advance();
                Check(view.PriorityRepairsEnabled&&remoteTruck.goal==null,"priority repair outside scan radius");
                second.Move(new(){remoteTruck},hq.tile,null,false);
                Wait(()=>remoteTruck.baseDuty&&remoteTruck.RepairSite==hq,"remote priority repair");
                for(int i=0;i<30*Battle.Hz&&m.Bases[3].HP==60;i+=2){m.Tick();m.Tick();}
                Wait(()=>hq.HP>60&&hq.HP==m.Bases[3].HP,"remote manual repair tick");
                Check(remoteTruck.baseDuty&&remoteTruck.tile.Distance(hq.tile)==1&&
                    third.Match.Bases[3].HP==1,"ordered repair reaches base in private fog");
                second.Halt(new(){remoteTruck});
                Wait(()=>!remoteTruck.baseDuty&&remoteTruck.goal==null,"cancel remote repair");
                m.Bases[3].HP=m.Bases[3].MaxHP;
                for(int i=0;i<2*Battle.Hz;i++)m.Tick();
                Wait(()=>hq.HP==hq.MaxHP&&view.Ticks==m.Ticks,"healthy base for standby");
                Check(view.StandbyRepairsEnabled,"standby support advertised");
                second.Move(new(){remoteTruck},hq.tile,null,false);
                Wait(()=>remoteTruck.baseDuty&&remoteTruck.RepairSite==hq,"remote standby at full HP");
                actual.tile=m.Bases[3].tile;
                actual.hp=90;
                for(int i=0;i<Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks&&third.Match.Ticks==m.Ticks,"standby service snapshot");
                Check(view.StandbyUnitRepairsEnabled&&armor.hp==105&&armor.repairedUntil>view.Ticks&&
                    remoteTruck.servicingUnitUntil>view.Ticks&&remoteTruck.RepairSite==hq&&
                    !third.Match.Units.Exists(u=>u.id==actual.id||u.id==service.id),
                    "stationed vehicle repair and private service state");
                m.Bases[3].HP-=50;
                Advance();
                Check(hq.HP==hq.MaxHP-35&&hq.repairedUntil>view.Ticks&&remoteTruck.baseDuty&&
                    remoteTruck.servicingUnitUntil==0&&armor.hp==105,"standby switches immediately to base");
                for(int i=0;i<4*Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks,"repaired to full");
                Check(hq.HP==hq.MaxHP&&remoteTruck.RepairSite==hq&&armor.hp>105,"resume unit repairs in place");
                second.Move(new(){remoteTruck},hq.tile,null,false,enterBase:true);
                Wait(()=>!remoteTruck.baseDuty&&remoteTruck.goal==hq.tile,"remote ordinary move into base");
                var localMedic=m.Units.Find(u=>u.team==2&&u.kind==Kind.Medic);
                m.Halt(localMedic);
                localMedic.tile=m.Tile(m.Bases[3].tile.col-4,m.Bases[3].tile.row);
                var remoteMedic=view.Units.Find(u=>u.id==localMedic.id);
                var casualty=m.Produce(m.Bases[3],Kind.Infantry,2);
                casualty.tile=m.Bases[3].tile;
                Advance();
                second.Move(new(){remoteMedic},hq.tile,null,false);
                Wait(()=>remoteMedic.SupportSite==hq&&remoteMedic.baseDuty,"remote medic assigned");
                for(int i=0;i<24*Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks,"arrival at aid post");
                Check(view.MedicStandbyEnabled&&remoteMedic.tile.Distance(hq.tile)==1&&
                    remoteMedic.next==null&&remoteMedic.baseDuty,"remote medic waits");
                casualty.hp=50;
                for(int i=0;i<Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks&&third.Match.Ticks==m.Ticks,"aid post snapshot");
                Check(casualty.hp==65&&view.Units.Exists(u=>u.id==casualty.id&&u.hp==65)&&
                    remoteMedic.servicingUnitUntil>view.Ticks&&remoteMedic.SupportSite==hq&&
                    !third.Match.Units.Exists(u=>u.id==localMedic.id),"private medic treatment");
                casualty.tile=m.Tile(m.Bases[3].tile.col-3,m.Bases[3].tile.row);
                casualty.hp=casualty.Spec.hp-45;
                var nextPatient=m.Produce(m.Bases[3],Kind.Infantry,2);
                nextPatient.tile=m.Bases[3].tile;
                nextPatient.hp-=30;
                for(int i=0;i<Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks&&third.Match.Ticks==m.Ticks,"dispatch snapshot");
                Check(view.BaseDispatchEnabled&&remoteMedic.SupportSite==hq&&remoteMedic.focus?.id==casualty.id&&
                    !third.Match.Units.Exists(u=>u.id==localMedic.id),"private assignment and patient");
                Check(nextPatient.hp==nextPatient.Spec.hp-30,"remote medic prioritizes lower health over distance");
                nextPatient.tile=casualty.tile;
                nextPatient.hp=casualty.hp-casualty.Spec.hp/10+1;
                Advance();
                Check(remoteMedic.next!=null&&remoteMedic.focus?.id==casualty.id,
                    "Remote medic holds course below ten points");
                int dispatchHP=--nextPatient.hp;
                int switchAllowed=m.Ticks+1+3*Battle.Hz;
                Advance();
                Check(remoteMedic.next!=null&&remoteMedic.focus?.id==nextPatient.id&&remoteMedic.SupportSite==hq&&
                    !third.Match.Units.Exists(u=>u.id==nextPatient.id),"private mid-hop switch on remote client");
                int previousHP=casualty.hp;
                casualty.hp=casualty.Spec.hp/5+1;
                Advance();
                Check(remoteMedic.focus?.id==nextPatient.id&&remoteMedic.SupportSite==hq,
                    "Remote medic holds the new target during cooldown");
                casualty.hp=previousHP;
                for(int i=0;i<20*Battle.Hz&&nextPatient.hp==dispatchHP;i+=2){m.Tick();m.Tick();}
                Check(nextPatient.hp==dispatchHP+StrategyMatch.RepairRate&&localMedic.focus==nextPatient&&localMedic.next==null,
                    "Medic has begun treatment");
                casualty.hp=nextPatient.hp-casualty.Spec.hp/10+1;
                Advance();
                Check(remoteMedic.focus?.id==nextPatient.id,"Remote medic holds just below ten points");
                casualty.hp--;
                Advance(switchAllowed);
                Check(remoteMedic.focus?.id==casualty.id&&remoteMedic.SupportSite==hq&&
                    !remoteMedic.returningToBase&&!third.Match.Units.Exists(u=>u.id==nextPatient.id),
                    "private switch during treatment without returning");
                nextPatient.hp=nextPatient.Spec.hp/5;
                Advance();
                Check(remoteMedic.focus?.id==nextPatient.id&&remoteMedic.SupportSite==hq&&
                    !third.Match.Units.Exists(u=>u.id==nextPatient.id),"Private emergency switch before cooldown expires");
                casualty.hp=casualty.Spec.hp/10+1;
                Advance();
                Check(remoteMedic.focus?.id==nextPatient.id,"Remote medic stays just above ten percent");
                casualty.hp--;
                Advance();
                Check(remoteMedic.focus?.id==casualty.id&&remoteMedic.SupportSite==hq&&
                    !third.Match.Units.Exists(u=>u.id==casualty.id),"Private immediate rescue at ten percent");
                nextPatient.hp=nextPatient.Spec.hp/10+1;
                casualty.hp=casualty.Spec.hp/2-1;
                Advance();
                Check(remoteMedic.focus?.id==casualty.id,"Remote medic stabilizes the new patient below half");
                casualty.hp++;
                Advance();
                Check(remoteMedic.focus?.id==nextPatient.id&&remoteMedic.SupportSite==hq,
                    "Remote medic re-evaluates at half health");
                for(int i=0;i<30*Battle.Hz&&!localMedic.returningToBase;i+=2){m.Tick();m.Tick();}
                Wait(()=>view.Ticks==m.Ticks,"remote return snapshot");
                Check(remoteMedic.returningToBase&&remoteMedic.SupportSite==hq&&remoteMedic.focus==null&&
                    casualty.hp==casualty.Spec.hp&&nextPatient.hp==nextPatient.Spec.hp,"remote medic returns after treatment");
                for(int i=0;i<15*Battle.Hz;i++)m.Tick();
                Wait(()=>view.Ticks==m.Ticks,"remote back on duty");
                Check(!remoteMedic.returningToBase&&remoteMedic.SupportSite==hq&&remoteMedic.next==null&&
                    remoteMedic.tile.Distance(hq.tile)<=1,"stationed again");
                second.Halt(new(){remoteMedic});
                Wait(()=>!remoteMedic.baseDuty&&remoteMedic.goal==null,"cancel remote medic standby");
                Check(view.FortificationsEnabled&&m.FortificationsEnabled,"cover negotiation");
                m.Halt(casualty);
                casualty.next=null;
                casualty.tile=Array.Find(m.Tiles,t=>t.Buildable&&t.Distance(m.Bases[3].tile)<=2&&
                    !m.Visible(t,3)&&t.fort==Fortification.None);
                Check(casualty.tile!=null,"available plain");
                Advance();
                var builder=view.Units.Find(u=>u.id==casualty.id);
                second.Fortify(builder,Fortification.Trench);
                Wait(()=>builder.building==Fortification.Trench,"remote construction");
                Check(builder.finishBuild==casualty.finishBuild&&m.ActingTeam==1,"host build time");
                Advance(casualty.finishBuild);
                Wait(()=>builder.Sheltered&&third.Match.Ticks==m.Ticks,"remote cover");
                Check(builder.tile.fort==Fortification.Trench&&third.Match.Tiles[builder.tile.id].fort==Fortification.None,"fog hides cover");
                Check(builder.tile.FortHP==90,"remote trench HP");
                casualty.tile.DamageFort(60);
                Advance();
                Check(builder.tile.FortHP==30&&third.Match.Tiles[builder.tile.id].FortHP==0,"damage respects fog");
                casualty.tile.DamageFort(60);
                Advance();
                Check(builder.tile.fort==Fortification.Crater&&builder.tile.FortHP==0,"remote crater after collapse");
                Check(m.StrikesEnabled&&view.StrikesEnabled,"missile negotiation");
                Check(second.SupportsAutoEvacuation&&!m.AutoEvacuation(2),"manual evacuation default");
                second.SetAutoEvacuation(true);
                Wait(()=>m.AutoEvacuation(2),"remote auto evacuation on");
                Check(!m.AutoEvacuation(1)&&!m.AutoEvacuation(3)&&!m.AutoEvacuation(4),"evacuation seat isolation");
                second.SetAutoEvacuation(false);
                Wait(()=>!m.AutoEvacuation(2),"remote auto evacuation off");
                var launcher=m.Bases[2];
                launcher.tier=4;launcher.gold=700;launcher.HP=launcher.MaxHP;
                Advance();
                second.Strike(port,port.tile,true);
                Wait(()=>view.strikes.Count==1&&third.Match.strikes.Count==1,"remote missile warning");
                Check(launcher.gold==100&&port.gold==100&&view.strikes[0].Impact==m.strikes[0].Impact&&
                    third.Match.strikes[0].target.id==port.tile.id,"authoritative strike cost and target");
                Advance(m.strikes[0].Impact);
                Check(launcher.HP==20&&port.HP==20&&view.StrikeWait(2)>0,"remote missile impact");
                Advance(m.Ticks+5*Battle.Hz);
                Check(third.Match.FalloutAt(third.Match.Tiles[port.tile.id])!=null,
                    "fallout remains public after the blast");
                foreach(var tile in m.Tiles)
                {
                    m.FalloutAt(tile,out int hostLevel);
                    third.Match.FalloutAt(third.Match.Tiles[tile.id],out int remoteLevel);
                    Check(hostLevel==remoteLevel,"wind and concentration match the host on each hex");
                }
                second.SetAutoEvacuation(true);
                Wait(()=>m.AutoEvacuation(2),"remote warning enabled");
                var gun=m.TestSpawn(casualty.tile,2,Kind.Artillery);
                m.strikes.Add(new MissileStrike(3,m.Bases[4].tile,gun.tile,true,m.Ticks));
                Advance();
                var remoteGun=view.Units.Find(u=>u.id==gun.id);
                int elapsed=gun.elapsed,evacStart=m.Ticks;
                Advance(evacStart+6);
                Check(gun.next!=null&&gun.elapsed==elapsed+m.Ticks-evacStart&&remoteGun.elapsed==gun.elapsed,
                    "host and client evacuate at ordinary speed");
                fourth.Dispose();
                Wait(()=>m.Eliminated(4)&&view.Eliminated(4),"disconnect forfeit");
                Check(!m.Finished&&m.Owned(4)==0,"continue after disconnect");
                foreach(var b in m.Bases)b.team=2;
                m.Tick();
                Wait(()=>view.Finished&&third.Match.Finished,"results");
                Check(view.Won&&view.Winner==2&&!third.Match.Won&&!m.Won,"same winner");
                return "PASS 4 TCP players, lobby, capacity, fog, remote orders, queued move/rally/attack-move/attack, hidden target, stop, tiered recovery, unit and automatic/priority/standby base repairs, standby unit service, continuous medicine, moving and treatment triage, switch cooldown, 10% emergency override, stabilization through 50%, ambush, disconnect and victory";
            }
            finally
            {
                foreach(var peer in peers)peer.Dispose();
            }
        }
    }
}
