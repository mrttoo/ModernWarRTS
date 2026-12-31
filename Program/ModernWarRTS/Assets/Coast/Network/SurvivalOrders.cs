using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Coast
{
    internal sealed partial class SurvivalLan
    {
        enum Order:byte { Produce, Dispatch, Move, Rally, Merge, Stop, Hold, Ambush, Service, Disband, Upgrade, QueueMove, QueueRally, Patrol, HoldPosition, Escort, RallyPoint, RallyAttackMove, RallyPatrol, RallyHold, CancelLastRally, CancelLastUnitOrder, ClearUnitQueue, ClearRallyQueue, CancelWaypoint, CancelProduction, GroupProduction, Fortify, ReorderProduction, Strike, AutoEvacuation, Emergency, AutoEmergency, AutoProduction, ReorderCycle, AutoQuantity, PauseCycle }
        public void SetAutoEvacuation(bool enabled)
        {
            if(SupportsAutoEvacuation&&Match?.StrikesEnabled==true)
                SendOrder(Order.AutoEvacuation,null,flag:enabled);
        }
        public void Strike(StrategyBase site,StrategyTile target,bool tactical)
        {
            if(site!=null&&target!=null&&Match?.StrikesEnabled==true)
                SendOrder(Order.Strike,null,site.tile.id,target.id,flag:tactical);
        }
        public void Fortify(StrategyUnit builder,Fortification type)
        {
            if(Match?.FortificationsEnabled==true)
                SendOrder(Order.Fortify,new List<StrategyUnit>{builder},dest:builder.tile.id,flag:type==Fortification.Bunker);
        }
        public void CancelWaypoint(StrategyTile point,List<StrategyUnit> units,StrategyBase site=null,StrategyUnit focus=null)
        {
            if(!SupportsCancelWaypoint){notice="지점별 취소는 최신 버전의 호스트가 필요합니다.";return;}
            if(point!=null)SendOrder(Order.CancelWaypoint,units,site?.tile.id??-1,point.id,focus?.id??0);
        }
        public void SetAttackRally(StrategyBase b,StrategyBase site,StrategyUnit enemy,bool append=false)
        {
            if(!SupportsAttackRally){notice="공격 목표 지정은 최신 버전의 호스트가 필요합니다.";return;}
            if(b!=null)SendOrder(Order.RallyPoint,null,b.tile.id,site?.tile.id??-1,enemy?.id??0,flag:true,auto:append);
        }
        public void SetRallyLeader(StrategyBase b,StrategyUnit leader,bool append=false)
        {
            if(!SupportsRallyLeader){notice="호위 집결은 최신 버전의 호스트가 필요합니다.";return;}
            if(b!=null&&leader!=null)SendOrder(Order.RallyPoint,null,b.tile.id,target:leader.id,auto:append);
        }
        public void ClearRallyQueue(StrategyBase b)
        {
            if(!SupportsClearRallyQueue){notice="첫 집결지 유지는 최신 버전의 호스트가 필요합니다.";return;}
            if(b!=null)SendOrder(Order.ClearRallyQueue,null,b.tile.id);
        }
        public void CancelLastRally(StrategyBase b)
        {
            if(!SupportsCancelLastRally){notice="마지막 명령 취소는 최신 버전의 호스트가 필요합니다.";return;}
            if(b!=null)SendOrder(Order.CancelLastRally,null,b.tile.id);
        }
        public void SetRallyPoint(StrategyBase b,StrategyTile dest,bool append=false,bool attackMove=false,bool patrol=false,bool hold=false)
        {
            if(hold&&!SupportsRallyHold){notice="생산 부대 위치 고수는 최신 버전의 호스트가 필요합니다.";return;}
            if(patrol&&!SupportsRallyPatrol){notice="생산 부대 순찰은 최신 버전의 호스트가 필요합니다.";return;}
            if(attackMove&&!SupportsRallyAttackMove){notice="생산 부대 공격 이동은 최신 버전의 호스트가 필요합니다.";return;}
            if(!SupportsRallyPoint){notice="집결지 지정은 최신 버전의 호스트가 필요합니다.";return;}
            if(b!=null&&dest!=null)SendOrder(hold?Order.RallyHold:patrol?Order.RallyPatrol:attackMove?Order.RallyAttackMove:Order.RallyPoint,null,b.tile.id,dest.id,auto:append);
        }
        public void Upgrade(StrategyBase b,bool maximum=false)
        {
            if(b==null||Match?.TiersEnabled!=true)return;
            if(maximum&&upgradeQueueOrders&&!maximumUpgradeOrders)
            {
                // Version 31 accepts one step at a time with an expected queue tail.
                b.AffordableUpgrades(out int end);
                for(int tier=b.PlannedTier;tier<end;tier++)
                    SendOrder(Order.Upgrade,null,b.tile.id,target:tier);
                return;
            }
            SendOrder(Order.Upgrade,null,b.tile.id,target:b.PlannedTier,auto:maximum&&maximumUpgradeOrders);
        }
        const int ClearQueuedUpgrades=-1;
        public void CancelUpgrade(StrategyBase b,UpgradeCancel mode=UpgradeCancel.All)
        {
            if(b==null||!b.Upgrading)return;
            if(mode==UpgradeCancel.Queued)
            {
                CancelUpgradeGroup(new(){b},mode);
                return;
            }
            // A negative expected tier is a cancellation. Older hosts reject the
            // tier mismatch instead of accidentally purchasing another upgrade.
            bool lastOnly=mode==UpgradeCancel.Last;
            if(!lastOnly||b.queuedUpgrades>0)
                SendOrder(Order.Upgrade,null,b.tile.id,target:-(lastOnly?b.PlannedTier:b.tier),auto:lastOnly);
        }
        public void UpgradeGroup(List<StrategyBase> sites,bool maximum=false)
        {
            if(sites==null||sites.Count==0||Match?.TiersEnabled!=true)return;
            if(groupUpgradeOrders&&(!maximum||maximumUpgradeOrders))
                SendOrder(Order.Upgrade,null,sites:sites,auto:maximum);
            else foreach(var site in sites)if(Match.UpgradeCheck(site,Team)==null)Upgrade(site,maximum);
        }
        public void CancelUpgradeGroup(List<StrategyBase> sites,UpgradeCancel mode=UpgradeCancel.All)
        {
            if(sites==null||sites.Count==0||Match?.TiersEnabled!=true)return;
            var plan=new List<StrategyBase>(sites.Count);
            Match.PlanUpgrades(sites,Team,plan,mode);
            if(plan.Count==0)return;
            if(mode==UpgradeCancel.Queued&&!clearUpgradeQueueOrders)
            {
                // Older queue-aware hosts can pop one expected tail at a time.
                foreach(var b in plan)
                    for(int tail=b.PlannedTier;tail>b.tier+1;tail--)
                        SendOrder(Order.Upgrade,null,b.tile.id,target:-tail,auto:true);
                return;
            }
            if(groupUpgradeCancelOrders)SendOrder(Order.Upgrade,null,flag:true,auto:mode!=UpgradeCancel.All,
                target:mode==UpgradeCancel.Queued?ClearQueuedUpgrades:0,sites:plan);
            else foreach(var site in plan)CancelUpgrade(site,mode);
        }
        public void RecruitGroup(List<StrategyBase> sites,Kind kind,ProductionMode mode)
        {
            // Send only the mode. The host computes the quantity from current funds and supply.
            if(sites?.Count>0)SendOrder(Order.GroupProduction,null,kind:kind,
                flag:mode is ProductionMode.PerBase or ProductionMode.Maximum,
                auto:mode is ProductionMode.Five or ProductionMode.Maximum,sites:sites);
        }
        public void ReorderProduction(StrategyBase site,int sourceId,int targetId)
        {
            if(site!=null&&sourceId>0&&targetId>0)
                SendOrder(Order.ReorderProduction,null,site.tile.id,target:sourceId,dropId:targetId);
        }
        public void TransferProduction(StrategyBase source,StrategyBase destination,int sourceId,int anchor)
        {
            if(source!=null&&destination!=null&&source!=destination&&sourceId>0&&anchor>=0)
                SendOrder(Order.ReorderProduction,null,source.tile.id,destination.tile.id,sourceId,dropId:anchor);
        }
        public void CancelProductionGroup(List<StrategyBase> sites,StrategyBase clicked,int id,ProductionCancel mode)
        {
            if(mode==ProductionCancel.Single){CancelProduction(clicked,id);return;}
            if(sites?.Count>0&&clicked!=null&&id>0)
                SendOrder(Order.CancelProduction,null,clicked.tile.id,target:id,flag:mode==ProductionCancel.All,auto:true,sites:sites);
        }
        public void CancelProduction(StrategyBase b,int id)
        {
            if(b!=null&&id>0)SendOrder(Order.CancelProduction,null,b.tile.id,target:id);
        }
        public void SetAutoProduction(StrategyBase site,Kind kind,bool enabled)
        {
            if(SupportsAutoProduction)SendOrder(Order.AutoProduction,null,site.tile.id,kind:kind,flag:enabled,auto:SupportsProductionCycle);
        }
        public void SetAutoProductionPaused(StrategyBase site,bool paused)
        {
            if(SupportsAutoPause)SendOrder(Order.PauseCycle,null,site.tile.id,flag:paused);
        }
        public void ChangeAutoQuantity(StrategyBase site,Kind kind,int delta)
        {
            if(SupportsAutoQuantity)SendOrder(Order.AutoQuantity,null,site.tile.id,dest:delta,kind:kind);
        }
        public void ReorderCycle(StrategyBase site,Kind kind,Kind destination)
        {
            if(SupportsCycleReorder)SendOrder(Order.ReorderCycle,null,site.tile.id,dest:(int)destination,kind:kind);
        }
        public void Recruit(StrategyBase b,Kind k,StrategyTile dest=null,StrategyUnit enemy=null,bool select=true)
        {
            if(b==null)return;
            SendOrder(dest==null?Order.Produce:Order.Dispatch,null,b.tile.id,dest?.id??-1,enemy?.id??0,k,select);
        }
        public void Move(List<StrategyUnit> units,StrategyTile dest,StrategyUnit hit,bool rally,bool enterBase=false,bool attackMove=false,bool append=false)
        {
            if(dest==null)return;
            // Move and Rally reuse the optional mode bit. Never downgrade an
            // attack move to an ordinary move on an older host.
            if(attackMove&&!SupportsAttackMove){notice="공격 이동은 최신 버전의 호스트가 필요합니다.";return;}
            if(append&&!SupportsOrderQueue){notice="명령 예약은 최신 버전의 호스트가 필요합니다.";return;}
            var op=append?(rally?Order.QueueRally:Order.QueueMove):(rally?Order.Rally:Order.Move);
            SendOrder(op,units,dest:dest.id,target:hit?.id??0,flag:enterBase,auto:attackMove);
        }
        public void Patrol(List<StrategyUnit> units,StrategyTile dest,bool append)
        {
            if(!SupportsPatrol){notice="순찰은 최신 버전의 호스트가 필요합니다.";return;}
            if(dest!=null)SendOrder(Order.Patrol,units,dest:dest.id,flag:append);
        }
        public void JoinUnits(StrategyUnit from,StrategyUnit to)
        {
            if(from!=null&&to!=null)SendOrder(Order.Merge,new List<StrategyUnit>{from},target:to.id);
        }
        public void Escort(List<StrategyUnit> units,StrategyUnit leader,bool append=false)
        {
            if(!SupportsEscort){notice="호위는 최신 버전의 호스트가 필요합니다.";return;}
            if(leader!=null)SendOrder(Order.Escort,units,target:leader.id,flag:append);
        }
        public void HoldPosition(List<StrategyUnit> units)
        {
            if(!SupportsHoldPosition){notice="위치 고수는 최신 버전의 호스트가 필요합니다.";return;}
            SendOrder(Order.HoldPosition,units);
        }
        public void ClearUnitQueue(List<StrategyUnit> units)
        {
            if(!SupportsClearUnitQueue){notice="예약 전체 취소는 최신 버전의 호스트가 필요합니다.";return;}
            SendOrder(Order.ClearUnitQueue,units);
        }
        public void CancelLastUnitOrder(List<StrategyUnit> units)
        {
            if(!SupportsCancelLastUnitOrder){notice="부대 예약 취소는 최신 버전의 호스트가 필요합니다.";return;}
            SendOrder(Order.CancelLastUnitOrder,units);
        }
        public void Halt(List<StrategyUnit> units)=>SendOrder(Order.Stop,units);
        public void Hold(List<StrategyUnit> units,bool hold)=>SendOrder(Order.Hold,units,flag:hold);
        public void Ambush(List<StrategyUnit> units,bool enable,bool automatic=false)=>
            SendOrder(Order.Ambush,units,flag:enable,auto:automatic);
        public void Service(List<StrategyUnit> units,bool enter)=>SendOrder(Order.Service,units,flag:enter);
        public void Disband(List<StrategyUnit> units)=>SendOrder(Order.Disband,units);

        void SendOrder(Order op,List<StrategyUnit> units,int site=-1,int dest=-1,int target=0,
                       Kind kind=Kind.Infantry,bool flag=false,bool auto=false,List<StrategyBase> sites=null,int dropId=0)
        {
            if(!Connected||IsHost||Match==null||Match.Finished||Match.Eliminated(Team))return;
            if(op==Order.RallyPoint&&auto&&!SupportsRallyRoute){notice="집결 경로 예약은 최신 버전의 호스트가 필요합니다.";return;}
            if(units?.Count>2000){notice="한 번에 최대 2,000부대를 선택하세요.";return;}
            Submit(Frame(Packet.Command,w=>{
                w.Write((byte)op);
                w.Write((short)site);
                w.Write((short)dest);
                w.Write(target);
                w.Write((byte)kind);
                w.Write(flag);
                w.Write(auto);
                if(op==Order.ReorderProduction){w.Write((ushort)1);w.Write(dropId);return;}
                w.Write((ushort)(sites?.Count??units?.Count??0));
                if(sites!=null)foreach(var b in sites)
                {
                    if(op==Order.Upgrade)
                    {
                        // Append/remove at the expected queue tail. Full cancellation
                        // is tied to the active tier so it can't cancel a later step.
                        w.Write((short)b.tile.id);
                        int expected=flag&&!auto?b.tier:b.PlannedTier;
                        w.Write((short)(flag||Match.UpgradeCheck(b,Team)==null?expected:0));
                    }
                    else w.Write(b.tile.id);
                }
                if(units!=null)foreach(var u in units)w.Write(u.id);
            }));
        }

        // A player may only name their own units and currently observed targets.
        // Never accept a team, cost, path, destination reservation or damage value
        // from the wire. Re-run exactly the local campaign command checks.
        void HandleCommand(Link link,BinaryReader r)
        {
            var op=(Order)r.ReadByte();
            int site=r.ReadInt16(),dest=r.ReadInt16(),target=r.ReadInt32();
            var kind=(Kind)r.ReadByte();
            bool flag=r.ReadBoolean(),auto=r.ReadBoolean();
            int count=r.ReadUInt16();
            Require(count<=2000&&count*4==r.BaseStream.Length-r.BaseStream.Position);
            int team=link.seat;
            void Notify(string message)
            {
                var bytes=Encoding.UTF8.GetBytes(message);
                link.Enqueue(Frame(Packet.Notice,w=>{w.Write((ushort)bytes.Length);w.Write(bytes);}));
            }
            if(op==Order.AutoEvacuation||op==Order.AutoEmergency)
            {
                Require(count==0&&site==-1&&dest==-1&&target==0&&kind==Kind.Infantry&&!auto);
                if(op==Order.AutoEvacuation&&Match.StrikesEnabled&&!Match.Finished&&!Match.Eliminated(team))
                    Match.SetAutoEvacuation(team,flag);
                return;
            }
            if(op==Order.ReorderProduction)
            {
                Require(count==1&&!flag&&!auto);
                int dropId=r.ReadInt32();
                if(Match.Finished||Match.Eliminated(team))return;
                var source=(uint)site<Match.Tiles.Length?Match.Tiles[site].site:null;
                if(dest!=-1)
                {
                    var destination=(uint)dest<Match.Tiles.Length?Match.Tiles[dest].site:null;
                    if(Match.TransferProduction(source,destination,target,dropId,team))changed=true;
                    else Notify(Match.Error);
                    return;
                }
                if(Match.ReorderProduction(source,target,dropId,team))
                    changed=true;
                else Notify("예약이 이미 끝났거나 기지 선택이 변경되었습니다.");
                return;
            }
            if(op==Order.GroupProduction||(op==Order.CancelProduction||op==Order.Upgrade)&&count>0)
            {
                Require(count>0&&count<=Match.Bases.Count&&dest==-1);
                var selected=new List<StrategyBase>(count);
                for(int i=0;i<count;i++)
                {
                    int tile=op==Order.Upgrade?r.ReadInt16():r.ReadInt32();
                    var entry=(uint)tile<Match.Tiles.Length?Match.Tiles[tile].site:null;
                    if(op==Order.Upgrade&&r.ReadInt16()!=(flag&&!auto?entry?.tier:entry?.PlannedTier))entry=null;
                    selected.Add(entry);
                }
                if(Match.Finished||Match.Eliminated(team))return;
                if(op==Order.Upgrade)
                {
                    Require(site==-1&&(target==0||flag&&auto&&target==ClearQueuedUpgrades));
                    var cancelMode=target==ClearQueuedUpgrades?UpgradeCancel.Queued:
                        auto?UpgradeCancel.Last:UpgradeCancel.All;
                    string summary;
                    int affected=flag?Match.CancelUpgradeGroup(selected,team,out summary,cancelMode):
                        Match.UpgradeGroup(selected,team,out summary,maximum:auto);
                    if(affected>0)changed=true;
                    Notify(summary);
                    return;
                }
                if(op==Order.CancelProduction)
                {
                    if(!auto||target<=0||(uint)site>=Match.Tiles.Length)return;
                    var cancel=flag?ProductionCancel.All:ProductionCancel.Five;
                    if(Match.CancelProductionGroup(selected,Match.Tiles[site].site,target,team,cancel,out var receipt)>0)
                        changed=true;
                    Notify(receipt);
                    return;
                }
                Require(site==-1&&target==0);
                var mode=auto?(flag?ProductionMode.Maximum:ProductionMode.Five):
                    (flag?ProductionMode.PerBase:ProductionMode.One);
                // Resolve priority on the host, including earlier clicks still in flight.
                Action<StrategyBase,StrategyUnit> ready=null;
                if(auto&&count==1&&selected[0]?.team==team&&selected[0].rallyPoint==null)
                    ready=(finishedAt,unit)=>
                    {
                        changed=true;
                        link.Enqueue(Frame(Packet.Select,w=>{w.Write(unit.id);w.Write(finishedAt.tile.id);}));
                    };
                if(Match.QueueGroupProduction(selected,kind,team,mode,out var result,ready)>0)changed=true;
                Notify(result);
                return;
            }
            var units=new List<StrategyUnit>(count);
            var ids=new HashSet<int>();
            for(int i=0;i<count;i++)
            {
                int id=r.ReadInt32();
                Require(ids.Add(id));
                var u=Match.Units.Find(v=>v.id==id&&v.team==team&&v.hp>0);
                if(u!=null)units.Add(u);
            }
            if(Match.Finished||Match.Eliminated(team))return;
            var goal=(uint)dest<Match.Tiles.Length?Match.Tiles[dest]:null;
            var b=(uint)site<Match.Tiles.Length?Match.Tiles[site].site:null;
            var hit=op==Order.Upgrade||op==Order.CancelProduction||target==0?null:Match.Units.Find(v=>v.id==target&&Match.Spotted(v,team));
            void Reject(string error=null)=>Notify(error??"이 명령을 수행할 수 없습니다.");
            if(op==Order.PauseCycle)
            {
                if(count!=0||dest!=-1||target!=0||kind!=Kind.Infantry||auto||!Match.SetAutoProductionPaused(b,flag,team))
                {Reject();return;}
                changed=true;
                return;
            }
            if(op==Order.AutoQuantity)
            {
                if(count!=0||target!=0||flag||auto||!Match.ChangeAutoQuantity(b,kind,dest,team))
                {Reject();return;}
                changed=true;
                return;
            }
            if(op==Order.ReorderCycle)
            {
                if(count!=0||target!=0||flag||auto||!Match.ReorderAutoProduction(b,kind,(Kind)dest,team))
                {Reject();return;}
                changed=true;
                return;
            }
            if(op==Order.AutoProduction)
            {
                // Older clients only know how to replace a single automatic product.
                if(count!=0||dest!=-1||target!=0||
                   !Match.SetAutoProduction(b,kind,team,enabled:flag,replace:!auto)){Reject();return;}
                changed=true;
                return;
            }
            if(op==Order.Emergency)
            {
                Require(count>0&&site==-1&&dest==-1&&target==0&&!flag&&!auto&&kind==Kind.Infantry);
                // Ignore legacy sprint orders after validating the frame.
                return;
            }
            if(op==Order.Strike)
            {
                if(count!=0||target!=0||auto||!Match.StrikesEnabled){Reject();return;}
                if(Match.LaunchStrike(b,goal,team,flag))changed=true;
                else Reject(Match.Error);
                return;
            }
            if(op==Order.CancelProduction)
            {
                if(count!=0||dest!=-1||target<=0||flag||auto||b==null||b.team!=team){Reject();return;}
                int refund=Match.CancelProduction(b,target,team);
                if(refund==0){Reject("이미 완료되거나 취소된 생산입니다.");return;}
                Notify($"생산 취소   ·   {refund} G 환불");
                changed=true;
                return;
            }
            if(op==Order.CancelWaypoint&&site!=-1)
            {
                if(count!=0||goal==null||flag||auto||b==null||b.team!=team||
                    target!=0&&(hit==null||b.rallyUnit!=hit)){Reject();return;}
                if(Match.CancelRallyAt(b,hit?.Location??goal,team))changed=true;
                return;
            }
            if(op==Order.CancelLastRally||op==Order.ClearRallyQueue)
            {
                if(count!=0||dest!=-1||target!=0||flag||auto||b==null||b.team!=team){Reject();return;}
                // Use the host route even when the client hasn't seen the latest waypoint.
                if(op==Order.ClearRallyQueue?Match.ClearRallyQueue(b,team):Match.CancelLastRally(b,team))changed=true;
                return;
            }
            if(op==Order.RallyPoint||op==Order.RallyAttackMove||op==Order.RallyPatrol||op==Order.RallyHold)
            {
                bool attackMove=op==Order.RallyAttackMove;
                bool patrol=op==Order.RallyPatrol;
                bool hold=op==Order.RallyHold;
                if((attackMove||patrol||hold)&&(flag||target!=0)){Reject();return;}
                if(count!=0||target!=0&&(dest!=-1||hit==null)){Reject();return;}
                bool assigned=flag?Match.SetAttackRally(b,goal?.site,hit,team,append:auto):
                    target==0?Match.SetRallyPoint(b,goal,team,append:auto,attackMove:attackMove,patrol:patrol,hold:hold):Match.SetRallyLeader(b,hit,team,append:auto);
                if(!assigned)
                {
                    Reject(auto&&b?.team==team&&b.RallyCount>=StrategyUnit.QueueLimit?
                        $"집결 경로는 최대 {StrategyUnit.QueueLimit}개 지점까지 지정합니다.":null);
                    return;
                }
                changed=true;
                return;
            }
            if(op==Order.Upgrade)
            {
                // An outstanding request for the previous tier must never buy the next one.
                if(count!=0||dest!=-1||flag||b==null||b.team!=team){Reject();return;}
                if(target<0)
                {
                    int refund=target==-(auto?b.PlannedTier:b.tier)?
                        Match.CancelUpgrade(b,team,auto?UpgradeCancel.Last:UpgradeCancel.All):0;
                    if(refund==0){Reject();return;}
                    Notify($"업그레이드 취소   ·   {refund} G 환불");
                    changed=true;
                    return;
                }
                if(target!=b.PlannedTier){Reject();return;}
                if(!Match.Upgrade(b,team,maximum:auto)){Reject(Match.Error);return;}
                changed=true;
                return;
            }
            if(units.Count!=count||target!=0&&hit==null){Reject();return;}
            int previous=Match.ActingTeam;
            Match.ActingTeam=team;
            try
            {
                if(op==Order.Produce||op==Order.Dispatch)
                {
                    if(count!=0||auto||!Rules.Deployable(kind)||b==null||b.team!=team||
                        (op==Order.Dispatch?goal==null:dest!=-1||target!=0))
                    {Reject();return;}
                    var job=Match.QueueProduction(b,kind,team,goal,hit);
                    if(job==null){Reject(Match.Error);return;}
                    job.completed=(finishedAt,created)=>
                    {
                        changed=true;
                        if(flag)link.Enqueue(Frame(Packet.Select,w=>{w.Write(created.id);w.Write(finishedAt.tile.id);}));
                        if(op==Order.Produce&&finishedAt.attackRally&&created.goal==null)
                            Notify("생산 완료   ·   목표를 공격할 수 없어 출격 위치에서 대기합니다.");
                    };
                    changed=true;
                    return;
                }
                if(count==0){Reject();return;}
                var first=units[0];
                bool append=op==Order.QueueMove||op==Order.QueueRally;
                bool ok=true;
                switch(op)
                {
                    case Order.Fortify:
                        if(count!=1||goal!=first.tile||auto||target!=0||site!=-1||
                           !Match.BuildCover(first,flag?Fortification.Bunker:Fortification.Trench))
                        {Reject("해당 위치에는 건설할 수 없습니다.");return;}
                        break;
                    case Order.Patrol:
                        ok=target==0&&!auto&&Match.Patrol(units,goal,flag)>0;
                        break;
                    case Order.QueueMove:
                    case Order.Move:
                        ok=count==1&&goal!=null&&(!auto||hit==null)&&
                            Match.Order(first,goal,StrategyMatch.AttackTarget(first,goal,hit,append),direct:!flag,attackMove:auto,append:append);
                        break;
                    case Order.QueueRally:
                    case Order.Rally:
                        ok=false;
                        if(goal!=null&&(!auto||hit==null))
                            foreach(var item in Match.PlanRally(units,goal,hit,direct:!flag,append:append))
                                ok|=Match.Order(item.unit,item.dest,item.focus,direct:!flag&&item.dest==goal,attackMove:auto,append:append,waypoint:goal);
                        break;
                    case Order.Merge: ok=count==1&&hit?.team==team&&Match.Join(first,hit);break;
                    case Order.Escort:
                        ok=!auto&&hit?.team==team&&Match.Escort(units,hit,flag)>0;
                        break;
                    case Order.HoldPosition: foreach(var u in units)Match.HoldPosition(u);break;
                    case Order.CancelWaypoint:
                        if(goal==null||flag||auto){Reject();return;}
                        ok=false;
                        foreach(var u in units)
                        {
                            var point=hit?.Location??goal;
                            if(hit!=null&&Match.QueuedOrderAt(u,point,team).focus!=hit)continue;
                            ok|=Match.CancelOrderAt(u,point);
                        }
                        if(!ok){Notify("해당 지점에 예약된 명령이 없습니다.");return;}
                        break;
                    case Order.ClearUnitQueue:
                    case Order.CancelLastUnitOrder:
                        if(site!=-1||dest!=-1||target!=0||flag||auto){Reject();return;}
                        bool clearAll=op==Order.ClearUnitQueue;
                        int removed=0;
                        foreach(var u in units)
                            if(clearAll?Match.ClearQueuedOrders(u):Match.CancelLastOrder(u))removed++;
                        if(removed==0){Notify("취소할 예약 명령이 없습니다.");return;}
                        Notify(clearAll?$"{removed}개 부대의 예약을 모두 취소했습니다.":$"{removed}개 부대의 마지막 예약을 취소했습니다.");
                        break;
                    case Order.Stop: foreach(var u in units)Match.Halt(u);break;
                    case Order.Hold: foreach(var u in units)Match.SetHoldFire(u,flag);break;
                    case Order.Ambush:
                        ok=false;
                        foreach(var u in units)
                            if(flag||u.AutoAmbush==auto)ok|=Match.SetAmbush(u,flag,auto);
                        break;
                    case Order.Service: ok=Match.Service(units,flag);break;
                    case Order.Disband: Match.Disband(units);break;
                    default: throw new InvalidDataException();
                }
                if(ok)changed=true;
                else Reject();
            }
            finally{Match.ActingTeam=previous;}
        }
    }
}
