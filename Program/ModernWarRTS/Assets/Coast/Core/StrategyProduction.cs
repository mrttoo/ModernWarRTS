using System;
using System.Collections.Generic;

namespace Coast
{
    internal enum ProductionMode { One, PerBase, Five, Maximum }
    internal enum ProductionCancel { Single, Five, All }

    internal sealed class ProductionOrder
    {
        public const int Limit=5, BatchSize=5;
        public readonly int id;
        public readonly Kind kind;
        public readonly StrategyTile destination;
        public readonly StrategyUnit target;
        public int elapsed;
        public int Duration=>Rules.ProductionSeconds(kind)*Battle.Hz;
        public int Cost=>Rules.Get(kind).cost;
        public Action<StrategyBase,StrategyUnit> completed;
        internal StrategyBase payer;
        internal void SetPayer(StrategyBase site)
        {
            payer=site;
            site?.deposits.Add(this);
        }
        internal void ReleaseDeposit()
        {
            payer?.deposits.Remove(this);
            payer=null;
        }

        public ProductionOrder(int id,Kind kind,StrategyTile destination=null,StrategyUnit target=null)
        {
            this.id=id;
            this.kind=kind;
            this.destination=destination;
            this.target=target;
        }
    }

    internal sealed partial class StrategyMatch
    {
        internal bool AdvanceProductionEnabled=true;
        internal bool SkipTierWaitEnabled=true;
        internal bool AutoUpgradeProductionEnabled=true;
        internal bool AutoUpgradeTransferEnabled=true;
        public bool CanReserveTier(StrategyBase site,Kind kind)=>
            !TiersEnabled||Rules.Tier(kind)<=(AdvanceProductionEnabled?site.PlannedTier:site.tier);
        public bool WaitingForTier(StrategyBase site,Kind kind)=>TiersEnabled&&site.tier<Rules.Tier(kind);
        // New reservations and transfers can plan a tier. Canceling an upgrade
        // must check only the steps that have actually been paid for.
        public bool CanPlanProductionTier(StrategyBase site,Kind kind)=>CanReserveTier(site,kind)||
            AutoUpgradeProductionEnabled&&AdvanceProductionEnabled&&UpgradeQueuesEnabled;
        public int ProductionUpgradeCost(StrategyBase site,Kind kind)=>
            TiersEnabled&&CanPlanProductionTier(site,kind)?site.CostToTier(Rules.Tier(kind)):0;
        public int PlanUpgradeCost(List<StrategyBase> plan,Kind kind)
        {
            int total=0;
            for(int i=0;i<plan.Count;i++)
                if(plan.IndexOf(plan[i])==i)total+=ProductionUpgradeCost(plan[i],kind);
            return total;
        }

        // Only a tier prerequisite can be bypassed. A finished unit waiting for
        // spawn space still owns the line, and all skipped orders keep their place.
        public ProductionOrder ActiveProduction(StrategyBase site)
        {
            foreach(var job in site.production)
            {
                if(!WaitingForTier(site,job.kind))return job;
                if(!SkipTierWaitEnabled)break;
            }
            return null;
        }

        // Construction runs in parallel with training. A job has to wait only
        // for the portion of its prerequisite not covered by earlier jobs.
        int UnlockTicks(StrategyBase site,Kind kind)
        {
            if(!WaitingForTier(site,kind))return 0;
            int ticks=site.Upgrading?site.upgradeRemaining:site.UpgradeTicks;
            for(int from=site.tier+1;from<Rules.Tier(kind);from++)
                ticks+=StrategyBase.UpgradeSecondsAt(from)*Battle.Hz;
            return ticks;
        }

        // The common roster depends on facilities, not transient funds, population or queue space.
        public bool CommonProduction(List<StrategyBase> sites,Kind kind,int team)
        {
            if(sites==null||sites.Count==0||!Rules.Deployable(kind)||!Available(kind)||team<=0)return false;
            foreach(var site in sites)
                if(site==null||site.team!=team||!CanPlanProductionTier(site,kind)||
                   Rules.Sea(kind)&&!site.port)return false;
            return true;
        }

        // Predict when a new order at the tail can start. A skipped job may
        // unlock while an earlier assignment in this same batch is training.
        int StartDelay(StrategyBase site,Kind next,int assigned,int duration)
        {
            int ticks=0,ready=UnlockTicks(site,next);
            if(!SkipTierWaitEnabled||!site.Upgrading)
            {
                foreach(var job in site.production)
                    ticks=Math.Max(ticks,UnlockTicks(site,job.kind))+job.Duration-job.elapsed;
                return Math.Max(ticks,ready)+assigned*duration;
            }
            int done=0;
            while(true)
            {
                int earliest=ready,index=-1;
                for(int i=0;i<site.production.Count;i++)
                {
                    if((done&(1<<i))!=0)continue;
                    int unlock=UnlockTicks(site,site.production[i].kind);
                    if(unlock<=ticks){index=i;break;}
                    earliest=Math.Min(earliest,unlock);
                }
                if(index>=0)
                {
                    var job=site.production[index];
                    ticks+=job.Duration-job.elapsed;
                    done|=1<<index;
                }
                else if(ready>ticks)ticks=earliest;
                else if(assigned==0)return ticks;
                else {assigned--;ticks+=duration;}
            }
        }

        struct ProductionCapacity
        {
            public int slots,length,ticks;
        }

        // Simulate the entire click without charging for previews. Each assignment
        // changes both the length and the remaining work for the next comparison.
        public string PlanProduction(List<StrategyBase> sites,Kind kind,int team,ProductionMode mode,
            List<StrategyBase> plan,(int used,int capacity)? preview=null)
        {
            plan.Clear();
            if(sites==null||sites.Count>Bases.Count||!CommonProduction(sites,kind,team))
                return "선택한 기지에서 공통으로 생산할 수 없는 병종입니다.";
            var pop=preview??Population(team);
            int cost=Rules.Get(kind).cost, duration=Rules.ProductionSeconds(kind)*Battle.Hz;
            bool batch=mode is ProductionMode.Five or ProductionMode.Maximum;
            int request=mode switch
            {
                ProductionMode.Maximum=>sites.Count*ProductionOrder.Limit,
                ProductionMode.Five=>ProductionOrder.BatchSize,
                ProductionMode.PerBase=>sites.Count,
                _=>1
            };
            int limit=Math.Min(request,Math.Max(0,pop.capacity-pop.used)/Rules.PopulationCost(kind));
            Span<ProductionCapacity> capacity=stackalloc ProductionCapacity[sites.Count];
            string blocked=null;
            for(int i=0;i<sites.Count;i++)
            {
                var site=sites[i];
                if(!Bases.Contains(site)||sites.IndexOf(site)!=i)return "기지 선택을 다시 확인하세요.";
                var reason=ProductionCheck(site,kind,team,out _,pop);
                capacity[i]=default;
                if(reason!=null){blocked??=reason;continue;}
                int length=site.production.Count;
                capacity[i]=new ProductionCapacity{
                    slots=batch?Math.Min(ProductionOrder.Limit-length,(site.gold-ProductionUpgradeCost(site,kind))/cost):1,
                    length=length,ticks=StartDelay(site,kind,0,duration)
                };
            }
            while(plan.Count<limit)
            {
                int best=-1;
                for(int i=0;i<sites.Count;i++)
                {
                    var next=capacity[i];
                    if(next.slots==0)continue;
                    // Equal lengths and times keep the original selection order.
                    if(best<0||next.length<capacity[best].length||
                       next.length==capacity[best].length&&next.ticks<capacity[best].ticks)best=i;
                }
                if(best<0)break;
                plan.Add(sites[best]);
                capacity[best].slots--;
                capacity[best].length++;
                if(capacity[best].slots>0)
                    capacity[best].ticks=StartDelay(sites[best],kind,capacity[best].length-sites[best].production.Count,duration);
            }
            return plan.Count==0?blocked:null;
        }

        public int QueueGroupProduction(List<StrategyBase> sites,Kind kind,int team,ProductionMode mode,out string message,
            Action<StrategyBase,StrategyUnit> completed=null)
        {
            var plan=new List<StrategyBase>();
            message=PlanProduction(sites,kind,team,mode,plan);
            if(message!=null)return 0;
            int upgrade=PlanUpgradeCost(plan,kind);
            foreach(var site in plan)ReserveProduction(site,kind,null,null).completed=completed;
            string name=Rules.Name(kind);
            int total=plan.Count*Rules.Get(kind).cost+upgrade;
            message=mode switch
            {
                ProductionMode.Maximum=>$"{name}  {plan.Count}기 최대 예약   ·   총 {total} G",
                ProductionMode.Five=>$"{name}  {plan.Count}/{ProductionOrder.BatchSize}기 예약   ·   총 {total} G",
                ProductionMode.PerBase=>$"{name} 예약   ·   {plan.Count} / {sites.Count}곳   ·   총 {total} G",
                _ when upgrade>0=>$"{name} 예약   ·   1 / {sites.Count}곳   ·   총 {total} G",
                _=>$"{plan[0].name}   ·   {name} 1기 예약"
            };
            return plan.Count;
        }

        int productionId;
        public ProductionOrder QueueProduction(StrategyBase site,Kind kind,int team,StrategyTile destination=null,StrategyUnit target=null)
        {
            Error=destination==null?ProductionCheck(site,kind,team,out _):
                team!=ActingTeam?"아군 기지를 선택하세요.":DispatchCheck(site,kind,destination,target);
            if(Error!=null)return null;
            return ReserveProduction(site,kind,destination,target);
        }
        ProductionOrder ReserveProduction(StrategyBase site,Kind kind,StrategyTile destination,StrategyUnit target)
        {
            if(TiersEnabled&&Rules.Tier(kind)>site.PlannedTier)ReserveUpgrades(site,Rules.Tier(kind),automatic:true);
            var job=new ProductionOrder(++productionId,kind,destination,target);
            site.gold-=job.Cost;
            job.SetPayer(site);
            site.production.Add(job);
            return job;
        }

        // Resolve the clicked purchase by ID before matching its kind. Stale clicks
        // cannot remove a replacement order or trigger another round of refunds.
        public void PlanProductionCancellation(List<StrategyBase> sites,StrategyBase clicked,int id,int team,
            ProductionCancel mode,List<(StrategyBase site,ProductionOrder job)> plan)
        {
            plan.Clear();
            if(Finished||team<=0||id<=0||sites==null||sites.Count>Bases.Count||clicked==null||
                !sites.Contains(clicked))return;
            for(int i=0;i<sites.Count;i++)
            {
                var site=sites[i];
                if(site==null||site.team!=team||!Bases.Contains(site)||sites.IndexOf(site)!=i)return;
            }
            ProductionOrder anchor=null;
            foreach(var job in clicked.production)if(job.id==id){anchor=job;break;}
            if(anchor==null)return;
            if(mode==ProductionCancel.Single){plan.Add((clicked,anchor));return;}
            foreach(var site in sites)
                foreach(var job in site.production)
                    if(job!=anchor&&job.kind==anchor.kind)plan.Add((site,job));
            if(mode==ProductionCancel.Five)
            {
                // Preserve invested work. Prefer waiting orders, newest first, then
                // active production with the least progress. The clicked item always counts.
                plan.Sort((a,b)=>
                {
                    int order=(ActiveProduction(a.site)==a.job).CompareTo(ActiveProduction(b.site)==b.job);
                    if(order==0)order=a.job.elapsed.CompareTo(b.job.elapsed);
                    return order!=0?order:b.job.id.CompareTo(a.job.id);
                });
                int extra=ProductionOrder.BatchSize-1;
                if(plan.Count>extra)plan.RemoveRange(extra,plan.Count-extra);
            }
            plan.Insert(0,(clicked,anchor));
        }

        public int CancelProductionGroup(List<StrategyBase> sites,StrategyBase clicked,int id,int team,
            ProductionCancel mode,out string message)
        {
            var plan=new List<(StrategyBase site,ProductionOrder job)>();
            PlanProductionCancellation(sites,clicked,id,team,mode,plan);
            if(plan.Count==0)
            {
                message="예약이 이미 끝났거나 기지 선택이 변경되었습니다.";
                return 0;
            }
            int refund=ApplyProductionCancellation(plan);
            message=$"{Rules.Name(plan[0].job.kind)} {plan.Count}기 취소   ·   {refund} G 환불";
            return plan.Count;
        }

        // The two IDs must still name jobs in this queue when the host receives the drop.
        // Moving the order itself preserves partial work, dispatch targets and callbacks.
        public bool ReorderProduction(StrategyBase site,int sourceId,int targetId,int team)
        {
            if(Finished||team<=0||site==null||site.team!=team||!Bases.Contains(site)||
               sourceId<=0||targetId<=0||sourceId==targetId)return false;
            var jobs=site.production;
            int from=jobs.FindIndex(job=>job.id==sourceId);
            int to=jobs.FindIndex(job=>job.id==targetId);
            if(from<0||to<0)return false;
            var moved=jobs[from];
            jobs.RemoveAt(from);
            jobs.Insert(to,moved);
            return true;
        }

        // A positive anchor inserts before that exact order. Zero appends, including to an empty base.
        public string TransferCheck(StrategyBase source,StrategyBase destination,int id,int anchor,int team,
            out ProductionOrder job,out int index)
        {
            job=null;
            index=-1;
            const string stale="예약이 이미 끝났거나 기지 선택이 변경되었습니다.";
            if(Finished||team<=0||source==null||destination==null||source==destination||
               source.team!=team||destination.team!=team||!Bases.Contains(source)||!Bases.Contains(destination)||
               id<=0||anchor<0)return stale;
            foreach(var candidate in source.production)if(candidate.id==id){job=candidate;break;}
            if(job==null)return stale;
            if(source.held>0)return "점령 중인 기지에서는 생산할 수 없습니다.";
            var blocked=FacilityCheck(destination,job.kind,allowUpgrade:AutoUpgradeTransferEnabled);
            if(blocked!=null)return blocked;
            var queue=destination.production;
            if(anchor==0)index=queue.Count;
            else for(int i=0;i<queue.Count;i++)if(queue[i].id==anchor){index=i;break;}
            if(index<0)return stale;
            // The unit and population are already reserved. The receiving treasury
            // must cover its own missing steps without using the source refund.
            int price=ProductionUpgradeCost(destination,job.kind);
            return price>destination.gold?$"{destination.name}에 {price-destination.gold} G가 더 필요합니다.":null;
        }

        public int TransferUpgradeRefund(StrategyBase source,ProductionOrder moving,out int keep)
        {
            keep=source.PlannedTier;
            if(!AutoUpgradeTransferEnabled||source.autoUpgradeMask==0||Rules.Tier(moving.kind)<keep)return 0;
            int required=source.tier;
            foreach(var job in source.production)
                if(job!=moving)required=Math.Max(required,Rules.Tier(job.kind));
            return RefundableSteps(source,required,out keep);
        }

        public bool TransferProduction(StrategyBase source,StrategyBase destination,int id,int anchor,int team)
        {
            Error=TransferCheck(source,destination,id,anchor,team,out var job,out int index);
            if(Error!=null)return false;
            int refund=TransferUpgradeRefund(source,job,out int keep);
            if(ProductionUpgradeCost(destination,job.kind)>0)
                ReserveUpgrades(destination,Rules.Tier(job.kind),automatic:true);
            if(refund>0)
            {
                source.KeepUpgradesThrough(keep);
                source.gold+=refund;
            }
            // Move the paid order itself, including partial work and its original payer.
            source.production.Remove(job);
            destination.production.Insert(index,job);
            return true;
        }

        static int RefundableSteps(StrategyBase site,int required,out int keep)
        {
            keep=site.PlannedTier;
            int amount=0;
            while(keep>required&&(site.autoUpgradeMask&(1<<(keep-1)))!=0)
                amount+=StrategyBase.StepCost(--keep);
            return amount;
        }

        // Evaluate the whole click before removing orders. A manual step keeps
        // its prerequisites, so only a contiguous automatic suffix is refundable.
        public int ProductionUpgradeRefund(List<(StrategyBase site,ProductionOrder job)> plan)=>
            ReclaimProductionUpgrades(plan,false);

        int ReclaimProductionUpgrades(List<(StrategyBase site,ProductionOrder job)> plan,bool commit)
        {
            if(plan.Count==0)return 0;
            int refund=0;
            foreach(var site in Bases)
            {
                if(site.autoUpgradeMask==0||site.team!=plan[0].site.team)continue;
                // A transferred unit can have initiated construction at its paying base.
                int removedTier=0;
                foreach(var entry in plan)
                    if(entry.site==site||entry.job.payer==site)
                        removedTier=Math.Max(removedTier,Rules.Tier(entry.job.kind));
                if(removedTier<site.PlannedTier)continue;
                int required=site.tier;
                foreach(var job in site.production)
                    if(!plan.Contains((site,job)))required=Math.Max(required,Rules.Tier(job.kind));
                int amount=RefundableSteps(site,required,out int keep);
                if(commit&&amount>0)
                {
                    site.KeepUpgradesThrough(keep);
                    site.gold+=amount;
                }
                refund+=amount;
            }
            return refund;
        }

        static int RefundOrder(StrategyBase site,ProductionOrder job)
        {
            site.production.Remove(job);
            var payer=job.payer?.team==site.team?job.payer:site;
            job.ReleaseDeposit();
            payer.gold+=job.Cost;
            return job.Cost;
        }

        int ApplyProductionCancellation(List<(StrategyBase site,ProductionOrder job)> plan)
        {
            int refund=ReclaimProductionUpgrades(plan,true);
            foreach(var entry in plan)refund+=RefundOrder(entry.site,entry.job);
            return refund;
        }

        // An index can refer to a different purchase by the time a client click arrives.
        public int CancelProduction(StrategyBase site,int id,int team)
        {
            if(Finished||team<=0||site==null||site.team!=team||!Bases.Contains(site))return 0;
            for(int i=0;i<site.production.Count;i++)
            {
                var job=site.production[i];
                if(job.id!=id)continue;
                return ApplyProductionCancellation(new(){(site,job)});
            }
            return 0;
        }

        internal void TickProduction(StrategyBase site)
        {
            if(site.production.Count==0||site.held>0)return;
            var job=ActiveProduction(site);
            if(job==null)return;
            if(job.elapsed<job.Duration&&++job.elapsed<job.Duration)return;
            // At 100% retain the reservation until a legal spawn becomes available.
            var start=Deployment(site,job.kind);
            if(start==null)return;
            site.production.Remove(job);
            job.ReleaseDeposit();
            var unit=Launch(site,job.kind,site.team,start,job.destination==null);
            if(job.destination!=null)
            {
                var enemy=job.target;
                if(enemy!=null&&enemy.hp>0&&Spotted(enemy,site.team))unit.focus=enemy;
                unit.goal=unit.focus?.Location??job.destination;
            }
            job.completed?.Invoke(site,unit);
        }
    }
}
