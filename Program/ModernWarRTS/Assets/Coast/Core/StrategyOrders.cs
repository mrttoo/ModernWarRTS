using System;
using System.Collections.Generic;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        // Run the real route check before spending anything, including for each HQ in a group.
        public string DispatchCheck(StrategyBase site,Kind kind,StrategyTile goal,StrategyUnit enemy)
        {
            string problem=ProductionCheck(site,kind,ActingTeam,out var start);
            if(problem!=null)return problem;
            if(goal==null||goal==site.tile)return "다른 목적지를 지정하세요.";
            if(enemy?.team==ActingTeam)return "아군을 공격 목표로 지정할 수 없습니다.";
            var scout=new StrategyUnit{tile=start,team=ActingTeam,kind=kind,hp=Rules.Get(kind).hp,conditions=Conditions};
            return CheckOrder(scout,goal,enemy,null);
        }
        public static StrategyUnit AttackTarget(StrategyUnit unit,StrategyTile tile,StrategyUnit hit,bool append=false)=>
            unit.CanSupport(hit)?hit:hit==null||hit.team==unit.team||!append&&unit.Ground&&tile.site!=null&&tile.site.team!=unit.team?null:hit;

        // Markers are drawn in order. At an overlap, remove only the topmost stop.
        internal (int index,bool patrol,StrategyUnit focus) QueuedOrderAt(StrategyUnit u,StrategyTile point,int team)
        {
            if(u==null||point==null||u.team!=team||u.hp<=0)return (-1,false,null);
            int found=-1,index=0;
            StrategyUnit focus=null;
            if(u.QueuedCount>0)
            {
                foreach(var order in u.pending)
                {
                    var visible=Spotted(order.focus,team)?order.focus:null;
                    if((visible?.Location??order.waypoint)==point){found=index;focus=visible;}
                    index++;
                }
                if(found>=0)return (found,false,focus);
            }
            if(u.Patrolling)
                for(int i=u.patrolRoute.Count-1;i>=2;i--)
                    if(i!=u.patrolIndex&&u.PatrolMarker(i)==point)return (i,true,null);
            return (-1,false,null);
        }
        public bool CancelOrderAt(StrategyUnit u,StrategyTile point)
        {
            if(Finished||ActingTeam<=0)return false;
            var order=QueuedOrderAt(u,point,ActingTeam);
            if(order.index<0)return false;
            if(order.patrol)u.RemovePatrolPoint(order.index);
            else u.RemovePending(order.index);
            return true;
        }

        public StrategyUnit QueueLeader(List<StrategyUnit> selected)
        {
            if(selected!=null)
                foreach(var u in selected)
                    if(u.team==LocalTeam&&u.goal!=null&&(u.Patrolling||u.QueuedCount>0))return u;
            return null;
        }

        public const int EscortRadius=3;
        public int Escort(List<StrategyUnit> selected,StrategyUnit leader,bool append=false)
        {
            if(Finished||leader==null||leader.hp<=0||leader.team!=ActingTeam)return 0;
            int sent=0;
            foreach(var u in selected)
            {
                if(u==leader||u.team!=ActingTeam||u.hp<=0)continue;
                if(Order(u,leader.Location,leader,append:append))sent++;
            }
            return sent;
        }

        void FollowAlly(StrategyUnit u)
        {
            var leader=u.focus;
            int gap=u.tile.Distance(leader.Location);
            if(gap<=1&&u.QueuedCount>0){FinishOrder(u);return;}
            // Catch up with a moving column first. Ordinary fire still runs during a hop.
            if(!u.Support&&!u.holdFire&&gap<=EscortRadius&&(gap<=1||leader.next==null)&&
                EngageOnRoute(u,leader.Location))return;
            if(gap<=1||Ticks<u.nextEscortSearch)return;
            var step=Route(u,leader.Location,leader);
            if(step!=null&&step!=u.tile&&CanEnter(u,step))u.next=step;
            else u.nextEscortSearch=Ticks+Battle.Hz/2;
        }

        public int Patrol(List<StrategyUnit> selected,StrategyTile center,bool append)
        {
            if(center==null||selected.Count==0)return 0;
            if(selected.Count==1)
                return Order(selected[0],center,append:append,patrol:true)?1:0;
            int sent=0;
            foreach(var order in PlanRally(selected,center,null,direct:false))
                if(Order(order.unit,order.dest,append:append,patrol:true,waypoint:center))sent++;
            return sent;
        }

        // One plan drives both the drag preview and the orders issued on release.
        readonly List<(StrategyUnit unit,StrategyTile dest,StrategyUnit focus)> plan=new();
        readonly List<StrategyUnit> column=new();
        readonly int[] rallyLoad;
        readonly bool[] rejected;
        StrategyTile rallyCenter;
        int ArrivalPriority(StrategyUnit u)
        {
            return (u.next??u.tile).Distance(rallyCenter);
        }
        int CompareArrival(StrategyUnit a,StrategyUnit b)
        {
            // Reserve the centre of an assault for the troops that can raise the flag.
            if(rallyCenter.site!=null&&rallyCenter.site.team!=ActingTeam&&a.CanCapture!=b.CanCapture)
                return a.CanCapture?-1:1;
            int result=ArrivalPriority(a).CompareTo(ArrivalPriority(b));
            return result!=0?result:a.id.CompareTo(b.id);
        }
        public List<(StrategyUnit unit,StrategyTile dest,StrategyUnit focus)> PlanRally(
            List<StrategyUnit> selected,StrategyTile center,StrategyUnit hit,bool direct=true,bool append=false)
        {
            rallyCenter=center;
            plan.Clear();
            column.Clear();
            Array.Clear(rallyLoad,0,rallyLoad.Length);
            foreach(var u in Units)
            {
                if(!Spotted(u,ActingTeam))continue;
                if(u.team==ActingTeam&&selected.Contains(u))column.Add(u);
                else if(!u.Air)
                {
                    rallyLoad[u.tile.id]++;
                    if(u.next!=null)rallyLoad[u.next.id]++;
                }
            }
            column.Sort(CompareArrival);
            foreach(var u in column)
            {
                var focus=AttackTarget(u,center,hit,append);
                // A support unit assigned to the clicked base stops adjacent, outside the rally stack.
                if(direct&&focus==null&&CanAssignToBase(u,center))
                {
                    if(CheckOrder(u,center,null,null,station:true)==null)plan.Add((u,center,null));
                    continue;
                }
                if(focus!=null&&CheckOrder(u,center,focus,null)==null)
                {
                    plan.Add((u,center,focus));
                    continue;
                }
                if(append&&hit!=null&&hit.team!=u.team)continue;
                // A ship can lend fire support without taking a place on land.
                if(Rules.Sea(u.kind)&&center.site?.team>0&&center.site.team!=ActingTeam&&center.site.HP>0&&
                    CheckOrder(u,center,null,null)==null)
                {
                    plan.Add((u,center,null));
                    continue;
                }
                var dest=RallyPoint(u,center);
                if(dest==null)continue;
                if(!u.Air)rallyLoad[dest.id]++;
                plan.Add((u,dest,null));
            }
            return plan;
        }
        static bool EscortCycle(StrategyUnit unit,StrategyUnit leader)
        {
            for(var ally=leader;ally.Escorting;ally=ally.focus)
                if(ally.focus==unit)return true;
            return false;
        }
        bool StartRallyStep(StrategyUnit unit,RallyStep step,StrategyTile dest,StrategyUnit focus,bool attackMove,bool patrol)
        {
            // Resolve availability, contact and firing position on arrival at each stop.
            if(step==RallyStep.Move||step==RallyStep.Hold)
            {
                dest=ProductionDestination(unit,dest);
                if(dest==null||patrol&&dest==unit.Location)return false;
            }
            else if(step==RallyStep.Escort)
            {
                if(!Spotted(focus,unit.team)||focus.team!=unit.team||EscortCycle(unit,focus))return false;
                dest=focus.Location;
            }
            else
            {
                if(focus!=null)
                {
                    if(!Spotted(focus,unit.team)||focus.team==unit.team)return false;
                    dest=focus.Location;
                }
                else if(dest.site==null||dest.site.team==0||dest.site.team==unit.team)return false;
                if(!Rules.CanAttack(unit.kind,focus?.kind??Kind.HQ)||CheckOrder(unit,dest,focus,null)!=null)return false;
            }
            BeginOrder(unit,dest,focus,false,attackMove,patrol,hold:step==RallyStep.Hold);
            return true;
        }
        StrategyTile ProductionDestination(StrategyUnit recruit,StrategyTile goal)
        {
            // Count incoming recruits too, even if several were bought on the same tick.
            Array.Clear(rallyLoad,0,rallyLoad.Length);
            foreach(var other in Units)
            {
                if(other==recruit||other.Air||other.hp<=0||!Spotted(other,recruit.team))continue;
                var end=other.team==recruit.team?other.goal:null;
                rallyLoad[(end??other.tile).id]++;
            }
            return RallyPoint(recruit,goal,2);
        }
        StrategyTile RallyPoint(StrategyUnit u,StrategyTile goal,int radius=int.MaxValue)
        {
            if(u.Air)return CheckOrder(u,goal,null,null)==null?goal:null;
            var start=u.next??u.tile;
            Array.Clear(rejected,0,rejected.Length);
            while(true)
            {
                StrategyTile best=null;
                int score=int.MaxValue;
                foreach(var t in Tiles)
                {
                    int load=rallyLoad[t.id];
                    if(load>=TileCapacity||rejected[t.id]||!Traversable(u.kind,t))continue;
                    if(t!=goal&&t.site!=null&&t.site.team!=u.team)continue;
                    if(goal.Distance(t)>radius)continue;
                    // Fill the innermost ring first. Within it, finish a stack before
                    // starting another one and prefer short approaches to empty places.
                    int value=goal.Distance(t)*1000-load*100+start.Distance(t);
                    if(value>=score)continue;
                    score=value;
                    best=t;
                }
                if(best==null||CheckOrder(u,best,null,null)==null)return best;
                rejected[best.id]=true;
            }
        }

        static bool Busy(StrategyUnit u)=>u.target?.hp>0||u.targetBase?.HP>0;
        public bool CanJoin(StrategyUnit from,StrategyUnit to)
        {
            if(Finished||from==null||to==null||from==to||from==Story?.passenger||to==Story?.passenger||from.team!=ActingTeam||to.team!=ActingTeam||
               from.kind!=to.kind||from.hp<=0||to.hp<=0||to.hp>=to.Spec.hp||
               Busy(from)||Busy(to)||to.merge!=null)return false;
            foreach(var u in Units)if(u.merge==from)return false;
            return true;
        }
        public bool Join(StrategyUnit from,StrategyUnit to)
        {
            if(!CanJoin(from,to)||Route(from,to.Location,null,null,true)==null)return false;
            if(from.HasAmbushOrder||from.AttackMoving)from.fireMode=FireMode.Auto;
            from.CancelFireReturn();
            from.HoldingPosition=false;
            from.building=Fortification.None;
            from.HoldOnArrival=false;
            from.pending?.Clear();
            from.patrolRoute?.Clear();
            from.ResetPatrolMarkers();
            from.baseDuty=from.returningToBase=false;
            from.servicingUnitUntil=0;
            from.autoSupport=false;
            from.merge=to;
            from.focus=null;
            from.goal=to.Location;
            return true;
        }
        void ApproachAlly(StrategyUnit from)
        {
            var to=from.merge;
            if(to.hp<=0||to.hp>=to.Spec.hp||to.merge!=null){FinishOrder(from);return;}
            if(Busy(from)||Busy(to))return;
            from.goal=to.next??to.tile;
            if(to.next==null&&from.tile.Distance(to.tile)<=1)
            {
                int amount=Math.Min(from.hp,to.Spec.hp-to.hp);
                to.hp+=amount;
                from.hp-=amount;
                FinishOrder(from);
                return;
            }
            var step=Route(from,from.goal,null,null,true);
            if(step!=null&&step!=from.tile&&CanEnter(from,step))from.next=step;
        }
        static int ReturnValue(StrategyUnit u)=>u.Spec.cost*u.hp/u.Spec.hp;
        public StrategyBase ServiceBase(List<StrategyUnit> selection,out int cost,out int refund)
        {
            cost=refund=0;
            var b=selection.Count==0?null:selection[0].tile.site;
            if(Finished||b?.team!=ActingTeam||b.held>0)return null;
            foreach(var u in selection)
            {
                if(u.team!=ActingTeam||u.hp<=0||u.tile!=b.tile||u.next!=null||u.goal!=null||Busy(u))return null;
                foreach(var other in Units)if(other.merge==u||other.team!=ActingTeam&&other.Location==b.tile)return null;
                cost+=u.Spec.cost-ReturnValue(u);
                refund+=ReturnValue(u);
            }
            refund=Math.Min(refund,Math.Max(0,b.SpendableLimit-b.gold));
            return b;
        }
        public bool Service(List<StrategyUnit> selection,bool enter)
        {
            var b=ServiceBase(selection,out int cost,out int refund);
            if(b==null)return false;
            if(enter)
            {
                if(Story?.passenger!=null&&selection.Contains(Story.passenger))return false;
                b.gold+=refund;
                Disband(selection);
            }
            else
            {
                if(cost==0||b.Budget<cost)return false;
                if(!b.UnlimitedFunds)b.gold-=cost;
                foreach(var u in selection)u.hp=u.Spec.hp;
            }
            return true;
        }
        public void Disband(List<StrategyUnit> selection)
        {
            if(Finished)return;
            foreach(var u in selection)
                if(u.team==ActingTeam&&u!=Story?.passenger&&Units.Remove(u))u.hp=0;
            RefreshVision();
        }
    }
}
