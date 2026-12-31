using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class CoastGame
    {
        Rect RefillKey=>R(OrdersX+17,268,121,56);
        Rect EnterBaseKey=>R(OrdersX+144,268,121,56);
        Rect DisbandKey=>R(OrdersX+271,268,89,56);
        Rect FireControlKey=>R(OrdersX+17,373,110,51);
        Rect HoldPositionKey=>R(OrdersX+82,ui.H-85,61,62);
        Rect AttackMoveKey=>R(OrdersX+147,ui.H-85,85,62);
        Rect PatrolKey=>R(OrdersX+236,ui.H-85,63,62);
        Rect AmbushKey=>R(OrdersX+134,373,109,51);
        Rect AutoAmbushKey=>R(OrdersX+250,373,110,51);
        void AmbushButtons()
        {
            bool enable=false,armed=false,detected=false,combat=false;
            bool canAuto=false,auto=false;
            int wait=int.MaxValue;
            foreach(var u in pickedUnits)
            {
                if(u.AutoAmbush)auto=true;
                if(strategy.CanStartAmbush(u,automatic:true))canAuto=true;
                if(u.fireMode==FireMode.Ambush){armed=true;continue;}
                if(u.AmbushCombat){combat=true;continue;}
                if(u.Ambushing)continue;
                if(!u.StationaryInForest)continue;
                if(strategy.CanStartAmbush(u)){enable=true;continue;}
                int ticks=strategy.AmbushWait(u);
                if(ticks>0)wait=Min(wait,ticks);
                else if(strategy.ObservedByEnemy(u))detected=true;
            }
            bool cancel=armed&&!enable;
            string label=enable?GameText.T("매복"):cancel?GameText.T("매복 해제"):combat?GameText.T("발각 중"):
                wait!=int.MaxValue?GameText.F($"매복 {CeilToInt(wait/(float)Battle.Hz)}초"):detected?GameText.T("발각 중"):GameText.T("매복");
            ui.Button(AmbushKey,label,enable||cancel?()=>OrderAmbush(enable,false):null,
                cancel?Skin.Gold:enable?Skin.Cobalt:Skin.Dark,18,cancel?Navy:enable?White:Grey);
            bool cancelAuto=auto&&!canAuto;
            ui.Button(AutoAmbushKey,cancelAuto?GameText.T("자동 해제"):GameText.T("자동 매복"),
                canAuto||cancelAuto?()=>OrderAmbush(canAuto,true):null,
                cancelAuto?Skin.Gold:canAuto?Skin.Cobalt:Skin.Dark,18,cancelAuto?Navy:canAuto?White:Grey);
        }
        void OrderAmbush(bool enable,bool automatic)
        {
            if(RemotePlayer){lan.Ambush(pickedUnits,enable,automatic);sound.Beacon(enable);OrderRadio(enable?"Ambush":"Reveal");return;}
            int count=0;
            foreach(var u in pickedUnits)
            {
                if(!enable&&u.AutoAmbush!=automatic)continue;
                if(strategy.SetAmbush(u,enable,automatic))count++;
            }
            if(count==0)return;
            string mode=automatic?GameText.T("자동 매복"):GameText.T("매복");
            string effect=automatic?GameText.F($"{StrategyMatch.ExposureSeconds}초 뒤 발각 시 사격, 은폐 시 재매복"):
                GameText.F($"{StrategyMatch.AmbushRadius}칸 이내 기습   ·   첫 발 피해 {StrategyMatch.AmbushMultiplier}배");
            Notice(enable?GameText.F($"{count}개 부대 {mode}   ·   {effect}"):GameText.F($"{count}개 부대 {mode} 해제   ·   자동 사격을 재개합니다."));
            sound.Beacon(enable);
            OrderRadio(enable?"Ambush":"Reveal");
        }
        void ToggleFireControl()
        {
            bool hold=pickedUnits.Exists(u=>!u.Support&&!u.holdFire);
            if(RemotePlayer)lan.Hold(pickedUnits,hold);
            else foreach(var u in pickedUnits)strategy.SetHoldFire(u,hold);
            sound.Beacon(!hold);
            OrderRadio(hold?"HoldFire":"FreeFire");
        }
        void CommandPanel(Kind? hover)
        {
            float x=OrdersX;
            ui.Fill(R(x,CommandBar,OrdersWidth,ui.H-CommandBar),Hex(0x091B35));
            ui.Fill(R(x,CommandBar,3,ui.H-CommandBar),Hex(0x456E9D));
            if(DrawingBox)
            {
                ui.Panel(Mid(x+189,166,97,97),Skin.Aim);
                ui.Label(R(x+15,232,348,46),boxMode==BoxMode.Add?GameText.T("추가 선택 중"):GameText.T("범위 선택 중"),23,Aqua);
                ui.Label(R(x+15,283,348,58),GameText.F($"아군 {boxMembers.Count}개 부대"),30,Amber);
                ui.Label(R(x+15,354,348,43),GameText.T("버튼을 놓고 목적지를 우클릭하세요."),18);
                ui.Label(R(x+15,399,348,39),GameText.T("Esc   선택 취소"),17,Grey);
                UnitRoster(boxMembers);
            }
            else if(ShowProduction)ProductionPanel(hover);
            else if(group==Selection.Bases)HeadquartersPanel();
            else if(squad!=null)UnitPanel();
            else
            {
                ui.Panel(Mid(x+189,198,110,110),Skin.Crest);
                ui.Label(R(x+14,272,350,53),GameText.T("부대를 선택하세요"),26);
                ui.Label(R(x+15,337,348,44),GameText.T("부대나 기지를 목적지로 끌어 놓으세요."),18,Grey);
                ui.Label(R(x+15,382,348,44),GameText.T("빈 곳에서 왼쪽 드래그로 여러 부대를 고르세요."),17,Aqua);
                ui.Button(R(x+19,474,340,62),GameText.T("아군 기지 보기"),()=>SelectBase(workshop),Skin.Card,21);
            }
        }
        string BatchHint(Kind kind,ProductionMode mode,int upgrade)
        {
            int n=productionPlan.Count;
            string quantity=mode==ProductionMode.Maximum?GameText.F($"Ctrl  최대 {n}기"):GameText.F($"Shift  {n}/{ProductionOrder.BatchSize}기");
            return GameText.F($"{quantity}   ·   {n*Rules.Get(kind).cost+upgrade} G   ·   인구 {n*Rules.PopulationCost(kind)}");
        }
        int PlannedAt(StrategyBase site)
        {
            int count=0;
            foreach(var planned in productionPlan)if(planned==site)count++;
            return count;
        }
        void PreviewReservation(Rect slot,Kind kind)
        {
            ui.Panel(slot,Skin.Active);
            float w=Min(slot.width-4,(slot.height-3)*1.6f);
            ui.Photo(Mid(slot.center.x,slot.center.y,w,w*.58f),view.TeamIcon(kind,LocalSide),.45f);
            ui.Label(slot,"+",19,Aqua);
        }
        readonly System.Collections.Generic.List<(StrategyBase site,ProductionOrder job)> cancelPlan=new();
        int cancelUpgradeRefund;
        // Keep the ID that was actually rendered, even if a snapshot arrives before input.
        readonly System.Collections.Generic.List<(System.Action click,StrategyBase site,int id,Rect slot)> queueCards=new();
        StrategyBase queueSite;
        int queueId;
        Rect queueOrigin;
        bool queueMoving;
        readonly System.Action[] shopClicks=new System.Action[Arsenal.Length];
        StrategyBase cycleSite;
        int cycleCard;
        bool cycleMoving;
        void MoveCycleCard(Vector2 point)
        {
            if((press-point).sqrMagnitude>=100||!StrategyShopKey(cycleCard).Contains(point))cycleMoving=true;
        }
        int CycleDrop(Vector2 point,out int from,out int to)
        {
            from=to=-1;
            if(!cycleMoving||!CanCommand||!ShowProduction||workshop!=cycleSite)return -1;
            var cycle=cycleSite.autoProduction;
            from=cycle.IndexOf(Arsenal[cycleCard]);
            if(from<0)return -1;
            for(int i=0;i<Arsenal.Length;i++)
            {
                if(i==cycleCard||!StrategyShopKey(i).Contains(point))continue;
                to=cycle.IndexOf(Arsenal[i]);
                return to>=0?i:-1;
            }
            return -1;
        }
        void DropCycleCard(Vector2 point)
        {
            int target=CycleDrop(point,out _,out _);
            var site=cycleSite;
            var source=Arsenal[cycleCard];
            CancelGesture();
            if(target<0)return;
            if(RemotePlayer)
            {
                if(!lan.SupportsCycleReorder){Notice(GameText.T("서버와 모든 참가자에게 최신 버전이 필요합니다."));return;}
                lan.ReorderCycle(site,source,Arsenal[target]);
            }
            else if(!strategy.ReorderAutoProduction(site,source,Arsenal[target],LocalSide))return;
            sound.Click();
        }
        void QueueCard(Rect slot,StrategyBase site,ProductionOrder item)
        {
            System.Action click=()=>CancelProduction(site,item.id);
            queueCards.Add((click,site,item.id,slot));
            ui.Hit(slot,click);
            if(item.elapsed>0)
                ui.Fill(R(slot.x+3,slot.yMax-4,(slot.width-6)*item.elapsed/item.Duration,3),Aqua);
        }
        void PressQueueCard()
        {
            queueSite=null;
            queueMoving=false;
            cycleSite=null;
            cycleMoving=false;
            if(button==null||!CanCommand)return;
            if(ShowProduction)
            {
                cycleCard=System.Array.IndexOf(shopClicks,button);
                if(cycleCard>=0&&workshop.autoProduction.IndexOf(Arsenal[cycleCard])>=0)
                {
                    cycleSite=workshop;
                    return;
                }
            }
            foreach(var card in queueCards)
                if(ReferenceEquals(button,card.click))
                {
                    queueSite=card.site;
                    queueId=card.id;
                    queueOrigin=card.slot;
                    return;
                }
        }
        void MoveQueueCard(Vector2 p)
        {
            if((press-p).sqrMagnitude>=100||!queueOrigin.Contains(p))queueMoving=true;
        }
        int DropSlot(Vector2 p,out int from,out StrategyBase destination,out string reason)
        {
            from=-1;
            destination=null;
            reason=null;
            if(!CanCommand||queueSite?.team!=LocalSide)return -1;
            if(ShowProduction?workshop!=queueSite:group!=Selection.Bases||!pickedBases.Contains(queueSite))return -1;
            var jobs=queueSite.production;
            for(int i=0;i<jobs.Count;i++)if(jobs[i].id==queueId){from=i;break;}
            if(from<0)return -1;
            int row=0;
            if(!ShowProduction)
            {
                while(row<pickedBases.Count&&!BaseQueueRow(row).Contains(p))row++;
                if(row==pickedBases.Count)return -1;
            }
            for(int i=0;i<ProductionOrder.Limit;i++)
            {
                var r=ShowProduction?ProductionSlot(i):GroupJobKey(row,i);
                float gap=ShowProduction?3:r.width>40?2:1;
                r.xMin-=gap;
                r.xMax+=gap;
                if(!r.Contains(p))continue;
                destination=ShowProduction?queueSite:pickedBases[row];
                if(destination==queueSite)return Min(i,jobs.Count-1);
                int anchor=i<destination.production.Count?destination.production[i].id:0;
                reason=strategy.TransferCheck(queueSite,destination,queueId,anchor,LocalSide,out _,out int index);
                return reason==null?index:-1;
            }
            return -1;
        }
        void DropQueueCard(Vector2 p)
        {
            int to=DropSlot(p,out int from,out var destination,out var reason);
            var site=queueSite;
            int source=queueId;
            CancelGesture();
            if(to<0)
            {
                if(reason!=null){Notice(reason);sound.Beacon(true);}
                return;
            }
            int anchor=to<destination.production.Count?destination.production[to].id:0;
            if(site!=destination)
            {
                if(RemotePlayer)lan.TransferProduction(site,destination,source,anchor);
                else if(!strategy.TransferProduction(site,destination,source,anchor,LocalSide))
                {Notice(strategy.Error);sound.Beacon(true);return;}
            }
            else
            {
                if(to==from)return;
                if(RemotePlayer)lan.ReorderProduction(site,source,anchor);
                else if(!strategy.ReorderProduction(site,source,anchor,LocalSide))return;
            }
            sound.Click();
        }

        // Remove the source in the preview, then insert it at its final position.
        int moveFrom,moveTo,moveRefund,moveCharge,moveRetainedTier;
        StrategyBase moveSite;
        string moveError;
        ProductionOrder VisibleJob(StrategyBase site,int slot)
        {
            int index=slot;
            if(queueMoving&&moveTo>=0)
            {
                if(site==moveSite)
                {
                    if(slot==moveTo)return queueSite.production[moveFrom];
                    if(slot>moveTo)index--;
                }
                if(site==queueSite&&index>=moveFrom)index++;
            }
            return index<site.production.Count?site.production[index]:null;
        }
        ProductionOrder VisibleActiveJob(StrategyBase site)
        {
            if(!queueMoving||moveTo<0||site!=queueSite&&site!=moveSite)return strategy.ActiveProduction(site);
            // Preview the line after the drop, using the destination's current tier.
            for(int i=0;i<ProductionOrder.Limit;i++)
            {
                var job=VisibleJob(site,i);
                if(job==null||!strategy.WaitingForTier(site,job.kind))return job;
                if(!strategy.SkipTierWaitEnabled)break;
            }
            return null;
        }
        void DrawQueueDrag()
        {
            if(!queueMoving||moveFrom<0||moveFrom>=queueSite.production.Count)return;
            var item=queueSite.production[moveFrom];
            bool valid=moveTo>=0;
            string route=valid?$"{moveFrom+1}  →  {moveTo+1}":"×";
            DragBadge(item.kind,route,valid);
        }
        void DragBadge(Kind kind,string route,bool valid)
        {
            // Keep the row, progress and price visible while hovering over a slot.
            var badge=Mid(Clamp(ui.pointer.x-115,100,OrdersX-106),Clamp(ui.pointer.y,26,ui.H-26),194,46);
            ui.Panel(badge,valid?Skin.Active:Skin.Red);
            ui.Photo(R(badge.x+5,badge.y+5,60,35),view.TeamIcon(kind,LocalSide));
            ui.Label(R(badge.x+64,badge.y,125,46),route,22,White);
        }
        const string QueueHelp="드래그로 순서 변경  ·  클릭 시 전액 환불";
        string MoveHint()
        {
            if(moveTo<0)return GameText.Display(moveError)??GameText.T("생산 예약 칸에 놓으세요");
            var moved=queueSite.production[moveFrom];
            if(moveSite!=queueSite)
            {
                string route=$"{GameText.T(queueSite.name)} → {GameText.T(moveSite.name)}   ·   {100*moved.elapsed/moved.Duration}%";
                if(moveRefund==0&&moveCharge==0)return route;
                string from=$"T{moveRetainedTier}"+(moveRefund>0?$"  +{moveRefund} G":"");
                string to=moveCharge>0?$"T{Rules.Tier(moved.kind)}  -{moveCharge} G":$"T{moveSite.PlannedTier}";
                return route+$"\n{from}    →    {to}";
            }
            return GameText.F($"{GameText.T(Rules.Name(moved.kind))}  ·  {moveFrom+1}번 → {moveTo+1}번");
        }
        void PreviewCancellation(System.Collections.Generic.List<StrategyBase> sites,bool single)
        {
            queueCards.Clear();
            cancelPlan.Clear();
            cancelUpgradeRefund=0;
            moveRefund=moveCharge=0;
            if(queueMoving)
            {
                moveTo=DropSlot(ui.pointer,out moveFrom,out moveSite,out moveError);
                if(moveTo>=0&&moveSite!=queueSite)
                {
                    var moving=queueSite.production[moveFrom];
                    moveRefund=strategy.TransferUpgradeRefund(queueSite,moving,out moveRetainedTier);
                    moveCharge=strategy.ProductionUpgradeCost(moveSite,moving.kind);
                }
                return;
            }
            if(!CanCommand||ui.pointer.x<OrdersX)return;
            for(int i=0;i<sites.Count;i++)
            {
                var site=sites[i];
                for(int j=0;j<site.production.Count;j++)
                {
                    var slot=single?ProductionSlot(j):GroupJobKey(i,j);
                    if(!slot.Contains(ui.pointer))continue;
                    strategy.PlanProductionCancellation(sites,site,site.production[j].id,LocalSide,
                        CancellationFor(PreviewMode),cancelPlan);
                    cancelUpgradeRefund=strategy.ProductionUpgradeRefund(cancelPlan);
                    return;
                }
            }
        }
        bool MarkedForCancellation(ProductionOrder job)
        {
            foreach(var entry in cancelPlan)if(entry.job==job)return true;
            return false;
        }
        string CancelHint()
        {
            var job=cancelPlan[0].job;
            int n=cancelPlan.Count;
            string key=PreviewMode==ProductionMode.Maximum?"Ctrl  ":PreviewMode==ProductionMode.Five?"Shift  ":"";
            int refund=cancelUpgradeRefund;
            foreach(var entry in cancelPlan)refund+=entry.job.Cost;
            return GameText.F($"{key}{GameText.T(Rules.Name(job.kind))} {n}기 취소   +{refund} G");
        }
        string UpgradeRefundDetail=>GameText.F($"자동 업그레이드 환불 {cancelUpgradeRefund} G 포함");
        const string CancelHelp="같은 병종 취소   ·   Shift 최대 5기   ·   Ctrl 전체";
        string TierWaitLabel(Kind kind)=>GameText.F($"T{Rules.Tier(kind)} 대기");
        string AdvanceOrderHint(Kind kind)=>GameText.F($"T{Rules.Tier(kind)} 완료 후 생산   ·   지금 예약 가능");
        string AutoUpgradeHint(Kind kind,int cost)=>GameText.F($"T{Rules.Tier(kind)} 자동 업그레이드 {cost} G 포함");
        string CapacityHint=>GameText.T("보유 한도 초과 · 기지를 먼저 업그레이드하세요.");
        static string BaseFundsText(StrategyBase site,int change=0)=>site.UnlimitedFunds?"∞ G":$"{site.gold+change} G";
        bool ExceedsTreasury(StrategyBase site,Kind kind)=>!site.UnlimitedFunds&&!site.Upgrading&&
            (site.port||!Rules.Sea(kind))&&strategy.Available(kind)&&
            Rules.Get(kind).cost+strategy.ProductionUpgradeCost(site,kind)>Max(site.gold,site.Capacity);
        void ProductionQueue(StrategyBase site,Kind? preview)
        {
            float x=OrdersX+16;
            var jobs=site.production;
            var activeJob=strategy.ActiveProduction(site);
            var current=activeJob??(jobs.Count>0?jobs[0]:null);
            float progress=current==null?0:current.elapsed/(float)current.Duration;
            string status=GameText.T("우클릭 자동생산  ·  Shift 5기  ·  Ctrl 최대");
            Color ink=Aqua;
            if(current==null&&site.autoProduction.Next is Kind repeat)
            {
                int need=Rules.Get(repeat).cost+strategy.ProductionUpgradeCost(site,repeat)-site.Budget;
                status=GameText.T(Rules.Name(repeat))+"  ·  "+(need>0?GameText.F($"{need} G 부족"):
                    GameText.Display(strategy.ProductionCheck(site,repeat,LocalSide,out _))??GameText.T("자동생산 켜짐"));
                if(ExceedsTreasury(site,repeat))status=CapacityHint;
                if(site.autoProduction.Paused)
                    status=GameText.T("자동생산 일시정지 중")+"  ·  "+GameText.T(Rules.Name(repeat));
                ink=Amber;
            }
            if(current!=null)
            {
                status=GameText.T(Rules.Name(current.kind))+$"  {FloorToInt(100*progress)}%";
                if(site.held>0)status+=GameText.T("  점령 중");
                else if(strategy.WaitingForTier(site,current.kind))
                {
                    status+="   ·   "+TierWaitLabel(current.kind);
                    ink=Amber;
                }
                else if(current.elapsed==current.Duration)status+=GameText.T("  출격 대기");
                else if(ordersOnly)status+=strategy.Ticks==0?GameText.T("  전투 시작 후 생산"):GameText.T("  일시 정지");
                else status+=GameText.F($"  {(current.Duration-current.elapsed)/(float)Battle.Hz:0.0}초");
            }
            PreviewCancellation(SingleProductionSite(site),true);
            if(queueMoving){status=MoveHint();ink=moveTo>=0?Amber:Salmon;}
            else if(cancelPlan.Count>0){status=CancelHint();ink=Amber;}
            for(int i=0;i<ProductionOrder.Limit;i++)
            {
                Rect r=ProductionSlot(i);
                if(i>=jobs.Count)
                {
                    if(preview.HasValue&&i<jobs.Count+productionPlan.Count)
                    {
                        PreviewReservation(r,preview.Value);
                        continue;
                    }
                    ui.Panel(r,Skin.Dark);
                    ui.Label(r,(i+1).ToString(),17,Grey);
                    continue;
                }
                var item=VisibleJob(site,i);
                bool cancel=MarkedForCancellation(item);
                ui.Panel(r,queueMoving&&i==moveTo?Skin.Gold:cancel?Skin.Red:item==activeJob?Skin.Card:Skin.Panel);
                ui.Photo(Mid(r.center.x,r.y+20,52,30),view.TeamIcon(item.kind,LocalSide));
                bool waiting=strategy.WaitingForTier(site,item.kind);
                ui.Label(R(r.x,r.y+35,64,22),queueMoving?(i+1).ToString():cancel?GameText.T("취소"):
                    waiting?TierWaitLabel(item.kind):item==activeJob?GameText.T("생산 중"):GameText.F($"대기 {i}"),14,
                    queueMoving&&i==moveTo?Navy:cancel?White:waiting?Amber:item==activeJob?Aqua:Grey);
                QueueCard(r,site,item);
            }
            ui.Label(R(x+3,690,278,28),status,17,ink,TextAnchor.MiddleLeft);
            ui.Label(R(x+280,690,64,28),$"{jobs.Count} / {ProductionOrder.Limit}",17,Amber);
            ui.Meter(R(x,716,344,10),progress);
        }
        Rect AutoPauseKey
        {
            get {var slot=ShopSlot(13);return R(slot.x,slot.y,slot.width,30);}
        }
        void ProductionControls(StrategyBase site)
        {
            var next=ShopSlot(13);
            if(site.autoProduction.Count>0&&(!RemotePlayer||lan.SupportsAutoPause))
            {
                bool paused=site.autoProduction.Paused;
                ui.Button(AutoPauseKey,GameText.T(paused?"자동생산 재개":"자동생산 일시정지"),()=>
                {
                    if(!CanCommand||!ShowProduction||workshop!=site||site.autoProduction.Count==0)return;
                    bool pause=!site.autoProduction.Paused;
                    if(RemotePlayer)lan.SetAutoProductionPaused(site,pause);
                    else strategy.SetAutoProductionPaused(site,pause,LocalSide);
                },paused?Skin.Gold:Skin.Card,16);
                next.yMin=AutoPauseKey.yMax+2;
            }
            ui.Button(next,GameText.T("다음 기지  [Tab]"),NextBase,Skin.Panel,next.height<40?16:18);
        }
        static Rect QuantityKey(Rect card,int delta)=>R(card.x+(delta<0?4:51),card.y+31,23,25);
        void QuantityControl(Rect card,StrategyBase site,Kind kind,int order)
        {
            var cycle=site.autoProduction;
            bool next=cycle.NextIndex==order;
            int amount=cycle.Quantity(kind);
            var badge=R(card.x+5,card.y+5,32,23);
            ui.Fill(badge,next?Amber:Aqua);
            ui.Label(badge,(next?(cycle.Paused?"Ⅱ":"▶"):"")+(order+1),15,Navy);
            var display=R(card.x+27,card.y+31,24,25);
            ui.Fill(display,Navy);
            ui.Label(display,amount.ToString(),17,White);
            // A partial bar tracks reservations, not training time.
            if(cycle.Issued(kind)>0)
                ui.Fill(R(display.x,display.yMax-2,display.width*cycle.Issued(kind)/amount,2),Amber);
            void Step(int delta)
            {
                var key=QuantityKey(card,delta);
                bool enabled=(delta<0?amount>1:amount<ProductionCycle.MaxQuantity)&&
                    (!RemotePlayer||lan.SupportsAutoQuantity);
                ui.Fill(key,!enabled?Hex(0x253C61):key.Contains(ui.pointer)?Amber:Aqua);
                var ink=enabled?Navy:Grey;
                ui.Fill(Mid(key.center.x,key.center.y,11,2),ink);
                if(delta>0)ui.Fill(Mid(key.center.x,key.center.y,2,11),ink);
                if(GuidedPlay&&LessonAction==Drill.AutoMove)return;
                ui.Hit(key,()=>
                {
                    if(!CanCommand||!ShowProduction||workshop!=site)return;
                    if(RemotePlayer)lan.ChangeAutoQuantity(site,kind,delta);
                    else strategy.ChangeAutoQuantity(site,kind,delta,LocalSide);
                });
            }
            Step(-1);
            Step(1);
        }
        void ProductionPanel(Kind? hover)
        {
            float x=OrdersX;
            ui.Panel(R(x+16,98,345,90),Skin.Panel);
            int post=BunkoonSteam.PostStyle(strategy,workshop);
            if(post==0)ui.Panel(Mid(x+61,142,58,58),Skin.Crest);
            else Badge((Pack)post,PostArt(workshop),Mid(x+60,142,78,78));
            bool health=strategy.BaseHealthEnabled,tiers=strategy.TiersEnabled;
            string facility=workshop.port?GameText.T("항구"):GameText.T("내륙");
            ui.Label(R(x+100,103,151,health?30:41),GameText.T(workshop.name),health?22:26,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+242,104,106,health?28:38),tiers?$"T{workshop.tier}  {facility}":facility+GameText.T(" 기지"),19,Aqua);
            float fundsY=health?144:160;
            ui.Panel(Mid(x+111,fundsY,23,23),Skin.Coin);
            ui.Label(R(x+130,fundsY-14,146,28),workshop.UnlimitedFunds?"∞ G":$"{workshop.gold} / {workshop.Capacity} G",20,Amber,TextAnchor.MiddleLeft);
            ui.Label(R(x+270,fundsY-14,79,28),workshop.held>0?GameText.T("점령 중"):workshop.UnlimitedFunds?"":workshop.gold>=workshop.SpendableLimit?GameText.T("한도 도달"):GameText.F($"초당 +{workshop.Income}"),17,Grey);
            if(health)
            {
                ui.Label(R(x+100,155,111,25),$"HP {workshop.HP} / {workshop.MaxHP}",17,
                    workshop.HP*4<=workshop.MaxHP?Salmon:Aqua,TextAnchor.MiddleLeft);
                ui.Meter(R(x+211,162,57,12),workshop.HP/(float)workshop.MaxHP);
                ui.Label(R(x+270,155,79,25),GameText.F($"회복 {workshop.RecoveryPerSecond}/초"),16,Aqua);
            }
            bool max=workshop.tier==StrategyBase.MaxTier;
            bool canUpgrade=strategy.UpgradeCheck(workshop,LocalSide)==null;
            bool maxOrder=canUpgrade&&strategy.UpgradeQueuesEnabled&&PreviewMode==ProductionMode.Maximum;
            int targetTier=workshop.PlannedTier+1;
            int upgradePrice=maxOrder?workshop.AffordableUpgrades(out targetTier):workshop.NextUpgradeCost;
            int secondsAdded=0;
            for(int from=workshop.PlannedTier;from<targetTier;from++)secondsAdded+=StrategyBase.UpgradeSecondsAt(from);
            var pop=strategy.Population(LocalSide);
            int gain=Min(StrategyBase.SupplyPerUpgrade*(targetTier-workshop.tier),StrategyMatch.PopulationLimit-pop.capacity);
            string upgrade=!tiers?GameText.T("구버전 대전   ·   티어 제한 없음"):max?GameText.F($"T4   ·   최고 단계   ·   인구 {workshop.Supply} 제공"):
                GameText.F($"T{targetTier} 업그레이드   {upgradePrice} G")+(gain>0?GameText.F($"   인구 +{gain}"):"");
            bool missiles=tiers&&strategy.StrikesEnabled&&workshop.tier>=MissileStrike.Tier(false);
            var upgradeRect=missiles?StrikeSlot(false):UpgradeKey;
            bool queueKeys=workshop.Upgrading&&strategy.UpgradeQueuesEnabled&&workshop.tier+1<StrategyBase.MaxTier;
            if(workshop.Upgrading)
            {
                var site=workshop;
                var cancel=UpgradeCancelKey(upgradeRect);
                upgradeRect.xMax=(queueKeys?QueueUpgradeKey.x:cancel.x)-4;
                float progress=workshop.UpgradeProgress;
                string remaining=GameText.F($"  {CeilToInt(workshop.upgradeRemaining*10f/Battle.Hz)/10f:0.0}초");
                ui.Panel(upgradeRect,Skin.Dark);
                string path=$"T{site.tier+1}";
                for(int level=site.tier+2;level<=site.PlannedTier;level++)path+=$" → T{level}";
                string state=site.held>0?GameText.T("점령 중"):$"{FloorToInt(progress*100)}%{remaining}";
                ui.Label(R(upgradeRect.x+2,upgradeRect.y,upgradeRect.width-4,39),path+"\n"+state,15,Amber);
                var meter=R(upgradeRect.x+7,upgradeRect.yMax-10,upgradeRect.width-14,5);
                ui.Fill(meter,Hex(0x081527));
                if(progress>0)ui.Fill(R(meter.x,meter.y,meter.width*progress,meter.height),Amber);
                if(queueKeys)
                {
                    string append=site.PlannedTier<StrategyBase.MaxTier?
                        GameText.F($"T{targetTier} 예약")+$"\n{upgradePrice} G":"T4 ✓";
                    ui.Button(QueueUpgradeKey,append,canUpgrade?UpgradeBase:null,
                        canUpgrade?Skin.Gold:Skin.Dark,15,canUpgrade?Navy:Grey);
                    bool undo=site.queuedUpgrades>0;
                    ui.Button(UndoUpgradeKey,UpgradeUndoLabel+(undo?$"\n+{strategy.UpgradeCancelTotal(site,PreviewUpgradeUndo)} G":""),
                        undo?()=>CancelBaseUpgrade(site,UpgradeUndoMode):null,undo?Skin.Card:Skin.Dark,15,undo?Amber:Grey);
                }
                ui.Button(cancel,missiles?GameText.T("취소"):GameText.T("전체 취소")+$"\n+{strategy.UpgradeCancelTotal(site,UpgradeCancel.All)} G",
                    ()=>CancelBaseUpgrade(site),Skin.Red,15);
            }
            else if(missiles&&max)StrikeButton(false);
            else
            {
                if(missiles)upgrade="T4 ↑  "+GameText.F($"{workshop.UpgradeCost}G  {workshop.UpgradeSeconds}초");
                else if(tiers&&!max)
                {
                    upgrade+=GameText.F($"  {secondsAdded:0.0}초");
                    if(strategy.UpgradeQueuesEnabled&&workshop.tier+1<StrategyBase.MaxTier)
                        upgrade+="\n"+GameText.T("Ctrl + 클릭   ·   가능한 최고 단계까지 예약");
                }
                ui.Button(upgradeRect,upgrade,tiers&&!max?UpgradeBase:null,
                    canUpgrade?Skin.Gold:Skin.Dark,missiles?17:18,canUpgrade?Navy:max?Aqua:Grey);
            }
            if(missiles)StrikeButton(max);
            ProductionControls(workshop);
            int drop=CycleDrop(ui.pointer,out int sourceOrder,out int targetOrder);
            for(int i=0;i<Arsenal.Length;i++)
            {
                Kind k=Arsenal[i];
                var r=StrategyShopKey(i);
                bool port=Rules.Sea(k)&&!workshop.port;
                bool unsupported=!strategy.Available(k);
                int tier=Rules.Tier(k);
                bool locked=!strategy.CanPlanProductionTier(workshop,k);
                bool advance=!locked&&strategy.WaitingForTier(workshop,k)&&!port&&!unsupported;
                int cost=Rules.Get(k).cost+strategy.ProductionUpgradeCost(workshop,k);
                int need=Rules.PopulationCost(k);
                bool active=strategy.ProductionCheck(workshop,k,LocalSide,out _,pop)==null;
                int order=ProductionCycle.PreviewIndex(workshop.autoProduction.IndexOf(k),sourceOrder,targetOrder);
                bool repeat=order>=0;
                if(i==drop||cycleMoving&&i==cycleCard)
                    ui.Fill(R(r.x-2,r.y-2,r.width+4,r.height+4),i==drop?Amber:Aqua);
                ui.Panel(r,hover==k?Skin.Active:repeat?Skin.Cobalt:active?Skin.Card:Skin.Dark);
                ui.Photo(repeat?Mid(r.x+56,r.y+17,39,25):Mid(r.x+41,r.center.y+7,65,36),view.TeamIcon(k,LocalSide),active||repeat?1:.48f);
                if(!repeat)
                {
                    if(tiers)ui.Label(R(r.x+6,r.y+2,27,22),$"T{tier}",15,locked?Grey:advance?Amber:Aqua);
                    ui.Label(R(r.x+30,r.y+2,46,22),GameText.F($"인구 {need}"),14,pop.used+need>pop.capacity?Salmon:Grey);
                }
                ui.Label(R(r.x+75,r.y+2,88,28),GameText.T(Rules.Name(k)),18,repeat?White:active?(advance?Amber:White):Grey);
                ui.Label(R(r.x+71,r.y+29,94,26),unsupported?GameText.T("버전 제한"):port?GameText.T("항구 필요"):GameText.F($"{cost}G  {Rules.ProductionSeconds(k)}초"),16,active||repeat?Amber:Grey);
                shopClicks[i]=()=>Recruit(k);
                ui.Hit(r,shopClicks[i]);
                if(repeat)QuantityControl(r,workshop,k,order);
            }
            if(cycleMoving&&sourceOrder>=0)
                DragBadge(Arsenal[cycleCard],drop>=0?$"{sourceOrder+1}  →  {targetOrder+1}":"×",drop>=0);
            var mode=PreviewMode;
            bool batch=hover.HasValue&&(mode is ProductionMode.Five or ProductionMode.Maximum);
            string blocked=null;
            if(batch)
            {
                var kind=hover.Value;
                blocked=strategy.ProductionCheck(workshop,kind,LocalSide,out _,pop)??
                    strategy.PlanProduction(SingleProductionSite(workshop),kind,LocalSide,mode,productionPlan,pop);
                if(blocked!=null&&ExceedsTreasury(workshop,kind))blocked=CapacityHint;
            }
            ProductionQueue(workshop,batch&&blocked==null?hover:null);
            ui.Fill(R(x+18,795,342,2),Hex(0x34537B));
            if(cycleMoving)
                ui.Label(R(x+16,805,346,63),GameText.T("순서를 바꿀 자동생산 카드에 놓으세요"),18,Aqua,TextAnchor.MiddleCenter,true);
            else if(cancelPlan.Count>0)
            {
                ui.Label(R(x+16,804,346,36),cancelUpgradeRefund>0?UpgradeRefundDetail:
                    PreviewMode is ProductionMode.Maximum or ProductionMode.Five?CancelHelp:QueueHelp,17,White);
                ui.Label(R(x+16,844,346,36),GameText.F($"전액 환불   ·   인구 {cancelPlan.Count*Rules.PopulationCost(cancelPlan[0].job.kind)} 반환"),17,Aqua);
            }
            else if(batch)
            {
                int autoCost=strategy.ProductionUpgradeCost(workshop,hover.Value);
                ui.Label(R(x+16,801,346,43),blocked??BatchHint(hover.Value,mode,autoCost),18,blocked==null?Amber:Salmon,TextAnchor.MiddleCenter,true);
                ui.Label(R(x+16,846,346,34),autoCost>0&&(workshop.port||!Rules.Sea(hover.Value))?AutoUpgradeHint(hover.Value,autoCost):
                    blocked==null&&strategy.WaitingForTier(workshop,hover.Value)?
                    AdvanceOrderHint(hover.Value):mode==ProductionMode.Maximum?
                    GameText.T("Ctrl + 클릭   ·   가능한 수량 모두 예약"):GameText.T("Shift + 클릭   ·   최대 5기 연속 예약"),17,Aqua);
            }
            else if(hover.HasValue)
            {
                Kind k=hover.Value;
                var spec=Rules.Get(k);
                bool locked=!strategy.CanPlanProductionTier(workshop,k);
                bool advance=!locked&&strategy.WaitingForTier(workshop,k);
                int autoCost=(workshop.port||!Rules.Sea(k))&&strategy.Available(k)?strategy.ProductionUpgradeCost(workshop,k):0;
                bool incompatible=workshop.attackRally&&!Rules.CanAttack(k,workshop.rallyUnit?.kind??Kind.HQ);
                int missing=pop.used+Rules.PopulationCost(k)-pop.capacity;
                string toggle=workshop.autoProduction.IndexOf(k)>=0?
                    "+/− 수량  ·  드래그 순서 변경  ·  우클릭 해제":
                    workshop.autoProduction.Count>0?"우클릭으로 자동생산 순서에 추가":"우클릭으로 자동생산 설정";
                ui.Label(R(x+16,798,346,29),locked?GameText.F($"T{Rules.Tier(k)} 해금   ·   {GameText.T(Rules.Name(k))}   {spec.cost} G"):
                    advance&&ExceedsTreasury(workshop,k)?CapacityHint:
                    advance?GameText.Display(strategy.ProductionCheck(workshop,k,LocalSide,out _,pop))??AdvanceOrderHint(k):
                    missing>0?GameText.F($"인구 {missing} 부족  ·  ")+(pop.capacity==StrategyMatch.PopulationLimit?GameText.T("부대를 해산하세요"):GameText.T("기지 점령 또는 업그레이드")):
                    incompatible?(workshop.RallyCount>1?GameText.T("경유지만 이동   ·   지정 목표 공격 불가"):GameText.T("지정 목표 공격 불가   ·   생산 후 대기")):Specialty(k),18,locked||advance?Amber:incompatible||missing>0?Salmon:Aqua);
                if(!locked&&strategy.Available(k)&&(!Rules.Sea(k)||workshop.port)&&(!RemotePlayer||lan.SupportsAutoProduction))
                    ui.Label(R(x+16,855,346,28),GameText.T(toggle),17,Amber);
                ui.Label(R(x+16,826,346,29),autoCost>0?AutoUpgradeHint(k,autoCost):Rules.Support(k)?
                    (strategy.Available(k)?GameText.F($"HP {spec.hp}   {(k==Kind.Medic?GameText.T("치료"):GameText.T("수리"))} +{StrategyMatch.RepairRate} HP/초   범위 1칸"):GameText.T("서버와 참가자 모두 최신 버전이 필요합니다.")):GameText.F($"HP {spec.hp}   공격 {spec.damage}   사거리 {ReachText(k)}   시야 {strategy.Conditions.Sight(StrategyMatch.Sight(k))}칸"),17,Grey);
            }
            else
            {
                if(workshop.autoProduction.Count>0&&(!RemotePlayer||lan.SupportsAutoPause)&&AutoPauseKey.Contains(ui.pointer))
                {
                    string tip=workshop.autoProduction.Paused?"저장된 순서와 남은 수량대로 이 기지의 자동생산을 재개합니다.":
                        "이 기지의 자동생산만 멈춥니다. 이미 예약한 유닛은 계속 생산합니다.";
                    ui.Label(R(x+16,806,346,70),GameText.T(tip),17,Aqua,TextAnchor.MiddleCenter,true);
                    return;
                }
                if(workshop.Upgrading&&UpgradeCancelKey(missiles?StrikeSlot(false):UpgradeKey).Contains(ui.pointer))
                {
                    ui.Label(R(x+16,806,346,70),UpgradeRefundHint(workshop),17,Amber,TextAnchor.MiddleCenter,true);
                    return;
                }
                if(queueKeys&&(QueueUpgradeKey.Contains(ui.pointer)||UndoUpgradeKey.Contains(ui.pointer)))
                {
                    string tip=UndoUpgradeKey.Contains(ui.pointer)?UpgradeUndoHint:
                        strategy.UpgradeCheck(workshop,LocalSide)??GameText.F($"T{targetTier} 업그레이드   {upgradePrice} G")+
                        GameText.F($"  {secondsAdded:0.0}초")+"\n"+GameText.T("Ctrl + 클릭   ·   가능한 최고 단계까지 예약");
                    if(UndoUpgradeKey.Contains(ui.pointer)&&RefundsProduction(workshop,PreviewUpgradeUndo))
                        tip+="\n"+GameText.T(DependentRefundHint);
                    ui.Label(R(x+16,806,346,70),GameText.Display(tip),17,Amber,TextAnchor.MiddleCenter,true);
                    return;
                }
                bool preview=tiers&&!max&&upgradeRect.Contains(ui.pointer);
                if(missiles&&(TargetingStrike||StrikeSlot(true).Contains(ui.pointer)||max&&StrikeSlot(false).Contains(ui.pointer)))
                {
                    bool tactical=TargetingStrike?CurrentPoint==PointCommand.Tactical:max&&StrikeSlot(true).Contains(ui.pointer);
                    ui.Label(R(x+16,798,346,28),StrikeName(tactical)+"   ·   "+MissileStrike.Cost(tactical)+" G",18,tactical?Salmon:Amber);
                    ui.Label(R(x+16,825,346,26),GameText.F($"반경 {MissileStrike.Radius(tactical)}칸  ·  도달 {MissileStrike.Flight(tactical)}초  ·  재장전 {MissileStrike.Cooldown(tactical)}초"),17,Aqua);
                    ui.Label(R(x+16,852,346,26),GameText.T("지상·해상 표적  ·  아군 피해 주의"),16,Salmon);
                    return;
                }
                string unlock="";
                int tier=preview?workshop.Upgrading?workshop.tier+1:targetTier:workshop.tier;
                if(preview)foreach(var kind in Arsenal)
                    if(Rules.Tier(kind)==tier&&(workshop.port||!Rules.Sea(kind)))
                        unlock+=(unlock.Length==0?"":" · ")+GameText.T(Rules.Name(kind));
                bool defense=strategy.TurretsEnabled;
                if(defense)
                {
                    string stats=preview&&health
                        ?GameText.F($"HP {StrategyBase.HealthAt(tier)} (+{workshop.RecoveryAt(tier)}/초)  ·  포탑 {StrategyBase.TurretDamage(tier)}  ·  사거리 {StrategyBase.TurretRange(tier)}칸")
                        :GameText.F($"{(preview?GameText.T("업그레이드 후 "):"")}포탑 공격 {StrategyBase.TurretDamage(tier)}   ·   사거리 {StrategyBase.TurretRange(tier)}칸");
                    ui.Label(R(x+16,798,346,30),stats,17,Amber);
                }
                int sight=strategy.BaseSight(tier);
                ui.Label(R(x+16,defense?823:807,346,defense?30:36),preview?
                    GameText.F($"T{tier}   시야 {sight}칸   +{workshop.IncomeAt(tier)} G/초   한도 {workshop.CapacityAt(tier)} G"):
                    workshop.production.Count>0?GameText.F($"예약금 {workshop.Capacity-workshop.SpendableLimit} G  ·  드래그로 순서 변경"):
                    GameText.F($"생산 가능   ·   {(tiers?GameText.F($"T{tier} 이하"):GameText.T("모든 티어"))}   ·   시야 {sight}칸"),18,Aqua);
                string action=workshop.rallyHold?GameText.T("고수"):workshop.rallyPatrol?GameText.T("순찰"):workshop.rallyAttackMove?GameText.T("공격 이동"):
                    workshop.attackRally?GameText.T(workshop.RallyTargetName)+GameText.T(" 공격"):workshop.rallyLeader!=null?GameText.T(workshop.RallyTargetName)+GameText.T(" 호위"):GameText.T("집결");
                ui.Label(R(x+16,defense?849:843,346,defense?30:36),preview?unlock:
                    workshop.rallyPoint==null?GameText.T("우클릭 집결  ·  A 공격 이동  ·  P 순찰  ·  H 고수"):
                    workshop.RallyCount>1?GameText.F($"{workshop.RallyCount}번 {action}  ·  Ctrl+S 첫 지점 유지"):
                    GameText.F($"1번 {action}  ·  Shift+S 마지막 취소  ·  S 전체 해제"),16,
                    !preview&&workshop.rallyPoint!=null?(workshop.rallyHold?HoldInk:workshop.rallyPatrol?Hex(0xC79CFF):workshop.attackRally?Salmon:workshop.rallyAttackMove?Amber:Aqua):Grey);
            }
        }
        void NextBase()
        {
            int start=strategy.Bases.IndexOf(workshop);
            for(int i=1;i<=strategy.Bases.Count;i++)
            {
                var b=strategy.Bases[(start+i)%strategy.Bases.Count];
                if(b.team==LocalSide){SelectBase(b);return;}
            }
        }
        readonly System.Collections.Generic.List<Kind> commonRoster=new();
        readonly System.Collections.Generic.List<StrategyBase> productionPlan=new();
        Rect GroupModeKey(bool all)=>R(OrdersX+(all?16:191),130,169,44);
        Rect UpgradeCancelKey(Rect r)
        {
            float width=r.width>200?74:48;
            return R(r.xMax-width,r.y,width,r.height);
        }
        Rect QueueUpgradeKey=>R(UpgradeKey.x+114,UpgradeKey.y,72,UpgradeKey.height);
        Rect UndoUpgradeKey=>R(UpgradeKey.x+190,UpgradeKey.y,76,UpgradeKey.height);
        UpgradeCancel PreviewUpgradeUndo=>PreviewMode==ProductionMode.Maximum?UpgradeCancel.Queued:UpgradeCancel.Last;
        string UpgradeUndoLabel=>GameText.T(PreviewUpgradeUndo==UpgradeCancel.Queued?"예약 비우기":"예약 취소");
        string UpgradeUndoHint=>GameText.T(PreviewUpgradeUndo==UpgradeCancel.Queued?
            "진행 중인 단계는 유지하고 대기 중인 예약만 모두 환불합니다.":
            "클릭 마지막 예약 취소   ·   Ctrl + 클릭 대기 예약 모두 취소");
        const string DependentRefundHint="해금되지 않는 유닛 예약도 취소하고 환불합니다.";
        bool RefundsProduction(StrategyBase site,UpgradeCancel mode)=>
            strategy.UpgradeCancelTotal(site,mode)>site.UpgradeRefund(mode);
        string UpgradeRefundHint(StrategyBase site)=>
            GameText.F($"업그레이드 취소   ·   {strategy.UpgradeCancelTotal(site,UpgradeCancel.All)} G 환불")+
            (RefundsProduction(site,UpgradeCancel.All)?"\n"+GameText.T(DependentRefundHint):"");
        Rect GroupUpgradeKey=>R(OrdersX+16,180,112,46);
        Rect UndoSelectedUpgradesKey=>R(OrdersX+132,180,112,46);
        Rect CancelSelectedUpgradesKey=>R(OrdersX+248,180,112,46);
        Rect GroupUpgradeCancelKey(Rect row)=>row.height>=88?
            R(row.xMax-38,row.y+1,35,29):R(row.x+108,row.y+1,32,row.height-5);
        int RosterColumns=>pickedBases.Count>8||commonRoster.Count>9?4:commonRoster.Count>6?3:2;
        int RosterPitch=>pickedBases.Count>8?54:RosterColumns==4?65:74;
        Rect GroupShopKey(int i)
        {
            int columns=RosterColumns;
            float width=350f/columns;
            return R(OrdersX+16+i%columns*width,GroupUpgradeKey.yMax+6+i/columns*RosterPitch,width-6,RosterPitch-5);
        }
        float BaseRowsTop=>GroupUpgradeKey.yMax+6+(commonRoster.Count+RosterColumns-1)/RosterColumns*RosterPitch+39;
        Rect BaseQueueRow(int index)
        {
            float top=BaseRowsTop;
            float step=Min(108,(ui.H-96-top)/Max(1,pickedBases.Count));
            return R(OrdersX+16,top+index*step,344,step-(step>60?6:2));
        }
        Rect GroupJobKey(int index,int job)
        {
            var r=BaseQueueRow(index);
            if(r.height>=88)return R(r.x+7+job*66,r.y+40,62,r.height-47);
            return R(r.x+142+job*40,r.y+1,38,r.height-3);
        }
        void HeadquartersPanel()
        {
            float x=OrdersX;
            int count=pickedBases.Count;
            if(count==0)return;
            commonRoster.Clear();
            foreach(var k in Arsenal)
                if(strategy.CommonProduction(pickedBases,k,LocalSide))commonRoster.Add(k);
            var pop=strategy.Population(LocalSide);
            string title=activeControlGroup>=0?GameText.F($"{activeControlGroup}번 기지"):GameText.T("선택 기지");
            ui.Label(R(x+16,87,205,39),GameText.F($"{title}  {count}곳"),23,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+204,90,155,35),GameText.F($"공통 병종  {commonRoster.Count}종"),17,Aqua,TextAnchor.MiddleRight);
            ui.Button(GroupModeKey(true),GameText.T("전체 생산"),()=>produceAll=true,produceAll?Skin.Gold:Skin.Card,19);
            ui.Button(GroupModeKey(false),GameText.T("자동 분배"),()=>produceAll=false,!produceAll?Skin.Gold:Skin.Card,19);
            var mode=PreviewMode;
            bool maxOrder=strategy.UpgradeQueuesEnabled&&mode==ProductionMode.Maximum;
            int cost=strategy.PlanUpgrades(pickedBases,LocalSide,upgradePlan,maximum:maxOrder);
            int readyCount=upgradePlan.Count;
            int refund=strategy.PlanUpgrades(pickedBases,LocalSide,upgradePlan,UpgradeCancel.All);
            int cancelCount=upgradePlan.Count;
            int undoRefund=strategy.PlanUpgrades(pickedBases,LocalSide,upgradePlan,PreviewUpgradeUndo);
            int undoCount=upgradePlan.Count;
            ui.Button(GroupUpgradeKey,GameText.T(maxOrder?"최대 업그레이드":"기지 업그레이드")+$"\n{readyCount}/{count} · {cost} G",
                readyCount>0?UpgradeSelectedBases:null,readyCount>0?Skin.Gold:Skin.Dark,15,readyCount>0?Navy:Grey);
            ui.Button(UndoSelectedUpgradesKey,UpgradeUndoLabel+$"\n{undoCount}/{count} · +{undoRefund} G",
                undoCount>0?()=>CancelSelectedUpgrades(UpgradeUndoMode):null,undoCount>0?Skin.Card:Skin.Dark,15,undoCount>0?Amber:Grey);
            ui.Button(CancelSelectedUpgradesKey,GameText.T("전체 취소")+$"\n{cancelCount}/{count} · +{refund} G",
                cancelCount>0?()=>CancelSelectedUpgrades():null,cancelCount>0?Skin.Red:Skin.Dark,15,cancelCount>0?White:Grey);
            bool batch=mode is ProductionMode.Five or ProductionMode.Maximum;
            Kind? preview=null;
            string hint=mode==ProductionMode.Maximum?GameText.T("Ctrl + 클릭   ·   최대 수량 자동 분배"):
                batch?GameText.T("Shift + 클릭   ·   총 5기 자동 분배"):produceAll?
                GameText.T("기지별 1기   ·   Shift 5기   ·   Ctrl 최대"):GameText.T("최단 대기열 1기   ·   Shift 5기   ·   Ctrl 최대");
            Color ink=Aqua;
            if(GroupUpgradeKey.Contains(ui.pointer))
            {
                hint=strategy.UpgradeQueuesEnabled?GameText.T("클릭 한 단계   ·   Ctrl + 클릭 기지별 최대 예약"):
                    GameText.T("기지마다 다음 한 단계를 시작하거나 예약합니다.");
                ink=Amber;
            }
            else if(UndoSelectedUpgradesKey.Contains(ui.pointer))
            {
                hint=pickedBases.Exists(b=>RefundsProduction(b,PreviewUpgradeUndo))?GameText.T(DependentRefundHint):UpgradeUndoHint;
                ink=Amber;
            }
            else if(CancelSelectedUpgradesKey.Contains(ui.pointer))
            {
                hint=pickedBases.Exists(b=>RefundsProduction(b,UpgradeCancel.All))?GameText.T(DependentRefundHint):
                    GameText.T("선택한 기지의 업그레이드 비용을 각각 전액 환불합니다.");
                ink=Amber;
            }
            Kind? autoPreview=null;
            for(int i=0;i<commonRoster.Count;i++)
            {
                Kind k=commonRoster[i];
                var r=GroupShopKey(i);
                bool hover=r.Contains(ui.pointer);
                // Only the hovered card needs the exact ranking and total cost.
                bool ready=false;
                string reason=null;
                if(hover)
                {
                    reason=strategy.PlanProduction(pickedBases,k,LocalSide,mode,productionPlan,pop);
                    ready=productionPlan.Count>0;
                    if(!ready&&pickedBases.TrueForAll(site=>ExceedsTreasury(site,k)))reason=CapacityHint;
                }
                else foreach(var site in pickedBases)
                    if(strategy.ProductionCheck(site,k,LocalSide,out _,pop)==null){ready=true;break;}
                int price=Rules.Get(k).cost,seconds=Rules.ProductionSeconds(k);
                bool advance=false;
                int low=int.MaxValue,high=0;
                foreach(var site in pickedBases)
                {
                    advance|=strategy.WaitingForTier(site,k);
                    int combined=price+strategy.ProductionUpgradeCost(site,k);
                    low=Min(low,combined);
                    high=Max(high,combined);
                }
                string range=low==high?null:$"{low}–{high} G";
                string name=(advance?$"T{Rules.Tier(k)} ":"")+GameText.T(Rules.Name(k));
                ui.Panel(r,hover?Skin.Active:ready?Skin.Card:Skin.Dark);
                if(RosterColumns==2)
                {
                    ui.Photo(Mid(r.x+38,r.center.y,62,40),view.TeamIcon(k,LocalSide),ready?1:.48f);
                    ui.Label(R(r.x+67,r.y+6,97,28),name,18,ready?(advance?Amber:White):Grey);
                    ui.Label(R(r.x+67,r.y+33,97,26),range??GameText.F($"{low}G  {seconds}초"),16,ready?Amber:Grey);
                }
                else
                {
                    float h=(r.height-4)/2;
                    ui.Label(R(r.x+3,r.y+2,r.width-6,h),name,17,ready?(advance?Amber:White):Grey);
                    ui.Label(R(r.x+3,r.y+2+h,r.width-6,h),range??GameText.F($"{low}G {seconds}초"),15,ready?Amber:Grey);
                }
                if(hover)
                {
                    int n=productionPlan.Count;
                    if(batch&&ready)preview=k;
                    int upgrade=strategy.PlanUpgradeCost(productionPlan,k);
                    hint=!ready?reason:batch?BatchHint(k,mode,upgrade):produceAll?
                        GameText.F($"{n}/{count}곳   ·   총 {price*n+upgrade} G   ·   인구 {Rules.PopulationCost(k)*n}"):
                        GameText.F($"{GameText.T(productionPlan[0].name)}   ·   {price+upgrade} G   ·   인구 {Rules.PopulationCost(k)}");
                    if(upgrade>0)
                    {
                        autoPreview=k;
                        hint+="\n"+AutoUpgradeHint(k,upgrade);
                    }
                    else if(advance&&ready&&productionPlan.Exists(site=>strategy.WaitingForTier(site,k)))
                        hint+="\n"+GameText.F($"기지별로 T{Rules.Tier(k)} 완료 후 생산합니다.");
                    ink=!ready?Salmon:Amber;
                }
                ui.Hit(r,()=>RecruitGroup(k));
            }
            PreviewCancellation(pickedBases,false);
            if(queueMoving){hint=MoveHint();ink=moveTo>=0?Amber:Salmon;}
            else if(cancelPlan.Count>0)
            {
                hint=CancelHint();
                if(cancelUpgradeRefund>0)hint+="\n"+UpgradeRefundDetail;
                ink=Amber;
            }
            int total=0;
            for(int i=0;i<count;i++)
            {
                var site=pickedBases[i];
                total+=site.production.Count;
                var row=BaseQueueRow(i);
                bool large=row.height>=88,small=row.height<47;
                var activeJob=VisibleActiveJob(site);
                var first=activeJob??VisibleJob(site,0);
                float progress=first==null?0:first.elapsed/(float)first.Duration;
                bool waiting=first!=null&&strategy.WaitingForTier(site,first.kind);
                string state=site.held>0?GameText.T("점령 중"):first==null?GameText.T("대기"):
                    waiting?TierWaitLabel(first.kind):progress>=1?GameText.T("출격 대기"):$"{FloorToInt(progress*100)}%";
                if(large&&first!=null&&!waiting&&progress<1&&site.held==0)
                    state+=GameText.F($"  {(first.Duration-first.elapsed)/(float)Battle.Hz:0.0}초");
                ui.Panel(row,queueMoving&&moveSite==site&&site!=queueSite?(moveTo<0?Skin.Red:Skin.Active):Skin.Panel);
                float left=row.x+7;
                string tierText=site.Upgrading?$"T{site.tier}→{site.PlannedTier}":$"T{site.tier}";
                int change=site==queueSite?moveRefund:site==moveSite?-moveCharge:0;
                if(change!=0)
                {
                    int target=change>0?moveRetainedTier:Rules.Tier(queueSite.production[moveFrom].kind);
                    tierText=target==site.tier?$"T{target}":$"T{site.tier}→{target}";
                }
                if(autoPreview is Kind order&&productionPlan.Contains(site)&&strategy.ProductionUpgradeCost(site,order)>0)
                    tierText=$"T{site.tier}→T{Rules.Tier(order)}";
                if(maxOrder&&GroupUpgradeKey.Contains(ui.pointer)&&strategy.UpgradeCheck(site,LocalSide)==null)
                {
                    site.AffordableUpgrades(out int goal);
                    tierText=$"T{site.tier}→{goal}";
                }
                if(large)
                {
                    ui.Label(R(left,row.y+2,135,30),$"{tierText}  {GameText.T(site.name)}",17,White,TextAnchor.MiddleLeft);
                    ui.Label(R(left+135,row.y+2,77,30),site.Upgrading&&change==0?$"↑ {FloorToInt(site.UpgradeProgress*100)}%":
                        BaseFundsText(site,change),16,Amber);
                    ui.Label(R(left+209,row.y+2,site.Upgrading?87:119,30),state,16,Aqua,TextAnchor.MiddleRight);
                }
                else if(!small)
                {
                    float width=site.Upgrading?100:130;
                    ui.Label(R(left,row.y+1,width,22),$"{tierText}  {GameText.T(site.name)}",16,White,TextAnchor.MiddleLeft);
                    ui.Label(R(left,row.y+21,width,20),$"{BaseFundsText(site,change)}   {state}",15,first==null?Grey:Aqua,TextAnchor.MiddleLeft);
                }
                else
                {
                    float width=site.Upgrading?60:85;
                    ui.Label(R(left,row.y,width,row.height-3),GameText.T(site.name),14,White,TextAnchor.MiddleLeft);
                    ui.Label(R(left+width,row.y,site.Upgrading?40:49,row.height-3),state,14,Aqua);
                }
                float meterY=large?row.y+31:row.yMax-(small?4:7);
                float meterWidth=large?329:site.Upgrading?100:130;
                ui.Fill(R(left,meterY,meterWidth,small?2:5),Hex(0x081527));
                if(progress>0)ui.Fill(R(left,meterY,meterWidth*progress,small?2:5),Aqua);
                if(site.Upgrading&&!(change>0&&moveRetainedTier==site.tier))
                {
                    float width=large?130:100;
                    ui.Fill(R(left,row.y,width,3),Hex(0x081527));
                    if(site.UpgradeProgress>0)ui.Fill(R(left,row.y,width*site.UpgradeProgress,3),Amber);
                }
                var nameKey=R(row.x,row.y,large?row.width:141,large?39:row.height);
                if(!queueMoving&&nameKey.Contains(ui.pointer))
                {
                    hint=$"{tierText}  {GameText.T(site.name)}   ·   HP {site.HP}   ·   {BaseFundsText(site)}   ·   {site.production.Count}/5";
                    ink=Amber;
                }
                ui.Hit(nameKey,()=>SelectBase(site));
                if(site.Upgrading)
                {
                    var cancelKey=GroupUpgradeCancelKey(row);
                    if(!queueMoving&&cancelKey.Contains(ui.pointer))hint=UpgradeRefundHint(site);
                    ui.Button(cancelKey,"×",()=>CancelBaseUpgrade(site),Skin.Red,19);
                }
                int planned=preview.HasValue?PlannedAt(site):0;
                for(int j=0;j<ProductionOrder.Limit;j++)
                {
                    var slot=GroupJobKey(i,j);
                    var item=VisibleJob(site,j);
                    if(item==null)
                    {
                        if(!queueMoving&&preview is Kind plannedKind&&j<site.production.Count+planned)
                        {
                            PreviewReservation(slot,plannedKind);
                            continue;
                        }
                        ui.Panel(slot,Skin.Dark);
                        if(large)ui.Label(slot,(j+1).ToString(),15,Grey);
                        continue;
                    }
                    bool destination=queueMoving&&site==moveSite&&j==moveTo;
                    bool cancel=MarkedForCancellation(item);
                    ui.Panel(slot,destination?Skin.Gold:cancel?Skin.Red:item==activeJob?Skin.Card:Skin.Dark);
                    float w=Min(slot.width-3,(slot.height-(large?20:2))*1.7f);
                    ui.Photo(Mid(slot.center.x,slot.center.y-(large?9:0),w,w*.58f),view.TeamIcon(item.kind,LocalSide));
                    bool pendingTier=strategy.WaitingForTier(site,item.kind);
                    if(large)ui.Label(R(slot.x,slot.yMax-22,slot.width,20),cancel?GameText.T("취소"):
                        pendingTier?TierWaitLabel(item.kind):GameText.T(Rules.Name(item.kind)),14,
                        destination?Navy:cancel?White:pendingTier?Amber:item==activeJob?Aqua:White);
                    else if(pendingTier&&!cancel)ui.Fill(R(slot.x+2,slot.yMax-3,slot.width-4,2),Amber);
                    if(item==activeJob&&!cancel&&!queueMoving)ui.Fill(R(slot.x+2,slot.yMax-3,slot.width-4,2),Aqua);
                    QueueCard(slot,site,item);
                }
            }
            ui.Label(R(x+16,BaseRowsTop-40,344,37),hint,17,ink,TextAnchor.MiddleCenter,true);
            float foot=BaseQueueRow(count-1).yMax+4;
            if(foot+30<ui.H-88)
            {
                string help=cancelPlan.Count==0?GameText.F($"총 {total}기 예약  ·  드래그로 순서 변경"):
                    PreviewMode is ProductionMode.Maximum or ProductionMode.Five?CancelHelp:QueueHelp;
                ui.Label(R(x+16,foot,344,30),help,16,Aqua);
                if(foot+60<ui.H-88)
                    ui.Label(R(x+16,foot+30,344,30),total>0&&count>1?GameText.T("다른 기지로 드래그  ·  진행률 유지"):GameText.T("Shift + 기지 클릭으로 추가 또는 제외"),16,Grey);
                if(foot+90<ui.H-88)
                    ui.Label(R(x+16,foot+60,344,30),ordersOnly?GameText.T("전투를 시작하면 생산이 진행됩니다."):GameText.T("우클릭 집결   ·   A 공격 이동   ·   P 순찰   ·   H 고수"),16,Amber);
            }
            ui.Button(R(x+17,ui.H-86,83,64),GameText.T("첫 지점만\n[Ctrl+S]"),KeepFirstRally,Skin.Card,15);
            ui.Button(R(x+104,ui.H-86,83,64),GameText.T("마지막 취소\n[Shift+S]"),UndoProductionRally,Skin.Card,15);
            ui.Button(R(x+191,ui.H-86,83,64),GameText.T("집결 해제\n[S]"),ClearProductionRally,Skin.Card,15);
            ui.Button(R(x+278,ui.H-86,83,64),GameText.T("선택 해제\n[Esc]"),ClearCommand,Skin.Panel,15);
        }
        int stackPage;
        Rect StackNext=>R(OrdersX+312,451,48,44);
        Rect StackAllKey=>R(OrdersX+17,719,343,60);
        Rect StackCard(int index)=>R(OrdersX+17+index*116,548,110,149);
        void StackPanel(StrategyTile tile,int count)
        {
            float x=OrdersX;
            int surface=0;
            foreach(var member in strategy.Units)
                if(member.team==LocalSide&&member.Location==tile&&!member.Air)surface++;
            int pages=(count+2)/3;
            stackPage=Clamp(stackPage,0,pages-1);
            string load=GameText.F($"지상·수상 {surface}/{StrategyMatch.TileCapacity}   공중 {count-surface}");
            if(pages>1)
            {
                ui.Button(R(x+17,451,48,44),"◀",()=>stackPage=(stackPage+pages-1)%pages,Skin.Card,17);
                ui.Button(StackNext,"▶",()=>stackPage=(stackPage+1)%pages,Skin.Card,17);
                ui.Label(R(x+65,452,247,44),$"{load}    {stackPage+1}/{pages}",17,Aqua);
            }
            else ui.Label(R(x+17,452,343,48),load,22,Aqua);
            bool waiting=pickedUnits.Exists(u=>u.Ambushing);
            bool rearming=pickedUnits.Exists(u=>u.Rearming);
            ui.Label(R(x+17,497,343,37),pickedUnits.Exists(u=>u.AmbushCombat&&u.kind==Kind.Infantry)?
                GameText.F($"발각 중   ·   보병도 {StrategyMatch.AmbushRadius}칸까지 자동 사격"):
                pickedUnits.Exists(u=>u.AmbushCombat)?GameText.T("발각 중   ·   사거리 안의 적에게 자동 사격"):
                rearming?GameText.T("발각 시 사격 재개   ·   은폐 시 재매복"):
                waiting?GameText.F($"{StrategyMatch.AmbushRadius}칸 이내 기습   ·   첫 발 피해 {StrategyMatch.AmbushMultiplier}배"):
                pickedUnits.Count==1?GameText.F($"{GameText.T(Rules.Name(squad.kind))}   ·   시야 {StrategyMatch.Sight(squad)}칸"):GameText.T("아래에서 지휘할 부대를 고르세요."),17,waiting?Aqua:Grey);
            int index=0;
            foreach(var member in strategy.Units)
            {
                if(member.team!=LocalSide||member.Location!=tile)continue;
                int card=index++-stackPage*3;
                if(card<0||card>=3)continue;
                var r=StackCard(card);
                bool selected=pickedUnits.Contains(member);
                ui.Panel(r,selected?Skin.Active:Skin.Card);
                ui.Label(R(r.x+5,r.y+6,100,29),GameText.T(Rules.Name(member.kind)),17,selected?Amber:White);
                ui.Photo(Mid(r.center.x,r.y+67,99,56),view.TeamIcon(member.kind,member.team));
                string state=member.AmbushCombat?GameText.T("자동 사격"):member.Rearming?GameText.T("재매복 대기"):member.AutoAmbush?GameText.T("자동 매복"):
                    member.Ambushing?GameText.T("매복 중"):member.Escorting?GameText.T("호위 중"):$"{member.hp}/{member.Spec.hp}";
                ui.Label(R(r.x+4,r.y+95,102,28),state,16,member.HasAmbushOrder?selected?Navy:Aqua:White);
                ui.Meter(R(r.x+10,r.y+125,90,12),member.hp/(float)member.Spec.hp);
                ui.Hit(r,()=>{int page=stackPage;ClickUnit(member);stackPage=page;});
            }
            ui.Button(StackAllKey,GameText.T("이 칸 전체 선택"),()=>PickStack(tile),Skin.Card,19);
        }
        void UnitPanel()
        {
            float x=OrdersX;
            var u=squad;
            bool own=u.team==LocalSide,many=pickedUnits.Count>1;
            int hp=0,max=0;
            foreach(var v in pickedUnits){hp+=v.hp;max+=v.Spec.hp;}
            ui.Panel(R(x+17,97,343,149),Skin.Panel);
            ui.Photo(Mid(x+91,170,137,82),view.TeamIcon(u.kind,u.team));
            if(own&&BunkoonSteam.Army!=0)Badge((Pack)(BunkoonSteam.Army-1),1,Mid(x+53,132,53,53));
            string title=!own?GameText.T("적군 부대"):activeControlGroup>=0?
                GameText.F($"{activeControlGroup}번 부대  ·  {pickedUnits.Count}기"):GameText.F($"{pickedUnits.Count}개 부대 선택");
            ui.Label(R(x+164,108,186,38),title,23,own?Amber:Salmon);
            ui.Label(R(x+164,148,186,33),many?GameText.T("합동 부대"):GameText.T(Rules.Name(u.kind)),20);
            ui.Label(R(x+164,181,186,29),$"{hp} / {max} HP",17,Grey);
            ui.Meter(R(x+172,214,167,15),hp/(float)max,!own);
            if(own)
            {
                var b=strategy.ServiceBase(pickedUnits,out int cost,out int refund);
                if(b==null&&strategy.FortificationsEnabled&&pickedUnits.Exists(v=>v.kind==Kind.Infantry))
                    FortificationPanel();
                else
                {
                    bool refill=b!=null&&cost>0&&b.Budget>=cost;
                    ui.Button(RefillKey,GameText.T("병력 보충"),refill?()=>BaseAction(false):null,refill?Skin.Gold:Skin.Dark,21,refill?Navy:Grey);
                    ui.Button(EnterBaseKey,GameText.T("기지 진입"),b!=null?()=>BaseAction(true):null,b!=null?Skin.Card:Skin.Dark,21,b!=null?White:Grey);
                    string hint=b==null?GameText.T("아군 기지에 정차하면 이용할 수 있습니다."):
                        (cost==0?GameText.T("보충 완료"):GameText.F($"보충 {cost} G"))+GameText.F($"   ·   진입 시 +{refund} G");
                    ui.Label(R(x+15,326,347,43),hint,17,Grey);
                }
                if(pickedUnits.TrueForAll(v=>v.Support))
                    ui.Label(R(x+16,373,345,51),GameText.F($"자동 {(many?GameText.T("지원"):u.kind==Kind.Medic?GameText.T("치료"):GameText.T("수리"))}   ·   초당 +{StrategyMatch.RepairRate} HP"),19,Aqua);
                else
                {
                    bool holding=pickedUnits.TrueForAll(v=>v.Support||v.holdFire);
                    ui.Button(FireControlKey,holding?GameText.T("사격 재개"):GameText.T("사격 중지"),ToggleFireControl,
                        holding?Skin.Gold:Skin.Card,18,holding?Navy:White);
                    AmbushButtons();
                }
                ui.Button(DisbandKey,GameText.T("해산"),()=>confirmDisband=true,Skin.Panel,20);
                bool aimingAttack=TargetingPoint&&!TargetingPatrol;
                bool stationed=pickedUnits.TrueForAll(v=>v.HoldingPosition);
                ui.Button(R(x+17,ui.H-85,61,62),GameText.T("정지\n[S]"),HaltSquad,Skin.Card,16);
                ui.Button(HoldPositionKey,GameText.T("고수\n[H]"),HoldSquadPosition,stationed?Skin.Gold:Skin.Cobalt,16,stationed?Navy:White);
                ui.Button(AttackMoveKey,GameText.T("공격 이동\n[A]"),CanAttackMove?ArmAttackMove:null,
                    !CanAttackMove?Skin.Dark:aimingAttack?Skin.Gold:Skin.Cobalt,16,!CanAttackMove?Grey:aimingAttack?Navy:White);
                ui.Button(PatrolKey,GameText.T("순찰\n[P]"),ArmPatrol,
                    TargetingPatrol?Skin.Gold:pickedUnits.Exists(v=>v.Patrolling)?Skin.Active:Skin.Cobalt,16,TargetingPatrol?Navy:White);
                ui.Button(R(x+303,ui.H-85,57,62),GameText.T("해제\n[Esc]"),ClearCommand,Skin.Card,16);
            }
            else ui.Button(R(x+17,ui.H-85,343,62),GameText.T("닫기"),ClearCommand);
            if(own&&group==Selection.None&&pickedUnits.TrueForAll(v=>v.Location==u.Location))
            {
                int count=0;
                foreach(var member in strategy.Units)if(member.team==LocalSide&&member.Location==u.Location)count++;
                if(count>1){StackPanel(u.Location,count);return;}
            }
            if(many)
            {
                UnitRoster(pickedUnits);
                return;
            }
            float y=own?452:286;
            bool medic=u.kind==Kind.Medic;
            var post=u.SupportSite;
            bool approaching=post!=null&&(u.next!=null||u.tile.Distance(u.goal)>1);
            bool dispatch=own&&u.baseDuty&&strategy.BaseDispatchEnabled;
            var status=own&&u.building!=Fortification.None?GameText.T("건설 중   ·   사격 중지"):
                own&&u.HoldingPosition?(u.holdFire?GameText.T("위치 고수 · 사격 중지"):
                u.target!=null||u.targetBase!=null?GameText.T("위치 고수 · 교전 중"):GameText.T("위치 고수 중")):
                own&&u.HoldOnArrival?GameText.T("고수 지점으로 이동 중"):
                own&&u.Escorting?GameText.T(Rules.Name(u.focus.kind))+GameText.T(" 호위")+(u.holdFire?GameText.T(" · 사격 중지"):
                    u.target!=null||u.targetBase!=null?GameText.T(" · 교전 중"):u.Location.Distance(u.focus.Location)>1?GameText.T(" · 이동 중"):GameText.T(" 중")):
                dispatch&&u.returningToBase?GameText.T("기지 복귀 중"):
                dispatch&&u.focus!=null?(u.next!=null||u.tile.Distance(u.focus.Location)>1?
                    (medic?GameText.T("치료 출동 중"):GameText.T("수리 출동 중")):(medic?GameText.T("보병 치료 중"):GameText.T("부대 수리 중"))):
                own&&post!=null&&approaching?GameText.T("기지로 이동 중"):
                own&&post!=null&&medic?(u.servicingUnitUntil>strategy.Ticks?GameText.T("주변 보병 치료 중"):GameText.T("기지 의무 대기")):
                own&&post!=null&&post.HP==post.MaxHP&&u.baseDuty&&u.servicingUnitUntil>strategy.Ticks?GameText.T("주변 부대 수리 중"):
                own&&post!=null&&u.baseDuty&&(post.HP==post.MaxHP||post.HP==0)?GameText.T("기지 정비 대기"):
                own&&post!=null?(u.baseDuty?GameText.T("기지 우선 수리 중"):GameText.T("기지 수리 중")):
                u.Support&&u.focus!=null?GameText.T(Rules.Name(u.focus.kind))+"  ·  "+(u.next!=null?GameText.T("따라가는 중"):medic?GameText.T("우선 치료"):GameText.T("우선 정비")):
                own&&u.AmbushCombat?GameText.T("자동 매복   ·   사격 재개"):
                own&&u.Rearming?GameText.T("자동 매복   ·   사격 중지"):own&&u.AutoAmbush?GameText.T("자동 매복 중"):
                own&&u.Ambushing?GameText.T("매복 중"):u.merge!=null?GameText.T("합류 중"):u.CanCapture&&u.next==null&&u.tile.site?.captor==u.team?GameText.T("점령 중"):
                own&&u.Patrolling?(u.holdFire?GameText.T("순찰 · 사격 보류"):u.target!=null||u.targetBase!=null?GameText.T("순찰 · 교전 중"):
                    u.patrolIndex==0?GameText.T("순찰 · 출발지 복귀"):GameText.F($"순찰 중   {u.patrolIndex} / {u.patrolRoute.Count-1}")):
                own&&u.AttackMoving?(u.target!=null||u.targetBase!=null?GameText.T("공격 이동 · 교전 중"):GameText.T("공격 이동 중")):!u.AutoAmbush&&u.holdFire?GameText.T("사격 보류"):u.target!=null?GameText.T("교전 중"):
                u.targetBase!=null?GameText.T("기지 공격"):u.next!=null?GameText.T("이동 중"):u.goal==null?(u.kind==Kind.Fighter?GameText.T("초계 비행"):GameText.T("대기")):ordersOnly?GameText.T("명령 대기"):GameText.T("이동 준비");
            ui.Label(R(x+18,y,342,48),status+(own&&u.QueuedCount>0?GameText.F($"   ·   예약 {u.QueuedCount}건"):own&&u.goal?.site!=null?"   ›   "+GameText.T(u.goal.site.name):""),23,Aqua);
            ui.Label(R(x+18,y+54,342,42),dispatch?GameText.T("기지 반경 3칸 · 남은 체력 비율이 낮은 순"):
                own&&medic&&u.baseDuty?GameText.T("기지에서 대기하며 인접 보병을 치료합니다."):Specialty(u.kind),19);
            if(u.Support)
            {
                ui.Label(R(x+18,y+97,342,42),GameText.F($"비무장    {(medic?GameText.T("치료"):GameText.T("수리"))} 범위 1칸    시야 {StrategyMatch.Sight(u)}칸"),18,Grey);
                if(!own)return;
                ui.Fill(R(x+20,y+163,338,2),Hex(0x355782));
                ui.Label(R(x+14,y+187,350,41),dispatch&&u.focus!=null?
                    GameText.F($"일반 전환 · {StrategyMatch.SupportSwitchPoints}%p 이상 차이 · {StrategyMatch.SupportSwitchSeconds}초 대기"):
                    medic?GameText.T("보병을 우클릭하면 따라가며 우선 치료합니다."):GameText.T("기계 유닛을 우클릭하면 따라가며 수리합니다."),17,Aqua);
                string tip=u.HoldingPosition?GameText.T("제자리에서 인접한 아군만 지원합니다."):
                    dispatch&&u.focus!=null?GameText.F($"체력 {StrategyMatch.CriticalHealthPercent}% 이하 긴급 지원 · {StrategyMatch.StableHealthPercent}%까지 유지"):
                    dispatch?(medic?GameText.T("반경 안의 부상 보병을 치료한 뒤 복귀합니다."):GameText.T("기지가 피해를 입으면 복귀해 먼저 수리합니다.")):
                    medic&&strategy.MedicStandbyEnabled?GameText.T("아군 기지를 우클릭하면 대기하며 치료합니다."):
                    medic?GameText.T("가까운 아군 보병을 한 부대씩 치료합니다."):
                    u.baseDuty&&strategy.StandbyUnitRepairsEnabled?GameText.T("기지 체력이 가득 차면 주변 기계 유닛을 수리합니다."):
                    strategy.StandbyRepairsEnabled?GameText.T("아군 기지를 우클릭하면 대기하며 수리합니다."):
                    strategy.PriorityRepairsEnabled?GameText.T("손상된 아군 기지를 우클릭하면 우선 수리합니다."):
                    strategy.BaseRepairsEnabled?GameText.T("기지와 기계 유닛 중 하나씩 수리합니다."):GameText.T("차량 · 항공기 · 함선 중 한 부대씩 수리합니다.");
                ui.Label(R(x+14,y+230,350,40),tip,17);
                string hint=u.HoldingPosition?GameText.T("정지 [S]로 자동 지원 이동을 재개합니다."):dispatch&&u.focus!=null?
                    GameText.F($"체력 {StrategyMatch.RescueHealthPercent}% 이하인 더 위급한 아군은 즉시 지원"):
                    dispatch?GameText.T("정지 [S]로 기지 대기를 해제합니다."):
                    medic&&u.baseDuty?GameText.T("치료 범위 1칸   ·   정지 [S]로 대기 해제"):
                    medic?GameText.T("정지 [S]로 호위를 해제하고 자동 지원합니다."):
                    u.baseDuty&&strategy.StandbyUnitRepairsEnabled?GameText.T("기지 우선 수리   ·   정지 [S]로 대기 해제"):
                    u.baseDuty&&strategy.StandbyRepairsEnabled?GameText.T("수리 후에도 대기합니다. 정지 [S]로 해제합니다."):
                    u.baseDuty?GameText.T("완료 또는 정지 [S] 후 자동 수리로 돌아갑니다."):GameText.T("보병·의무병·자기 자신은 수리할 수 없습니다.");
                ui.Label(R(x+14,y+273,350,42),u.CanCancelLastOrder?QueueKeys:hint,16,u.CanCancelLastOrder?Aqua:Grey);
                return;
            }
            ui.Label(R(x+18,y+97,342,42),GameText.F($"공격 {u.Spec.damage}    사거리 {ReachText(u.kind,u.Range)}    시야 {StrategyMatch.Sight(u)}칸"),18,Grey);
            if(!own)return;
            ui.Fill(R(x+20,y+163,338,2),Hex(0x355782));
            int wait=u.InForest?strategy.AmbushWait(u):0;
            bool detected=u.InForest&&strategy.ObservedByEnemy(u);
            var terrainHint=u.Sheltered?GameText.T("엄폐 중   ·   이동하면 보호 해제"):
                u.AmbushCombat?GameText.T("발각 중   ·   사거리 안의 적에게 자동 사격"):
                wait>0?GameText.F($"매복 대기   ·   {CeilToInt(wait*10f/Battle.Hz)/10f:0.0}초 남음"):
                detected?GameText.T("발각 중   ·   적이 숲을 관측하고 있습니다."):
                u.Ground&&u.Location.terrain==GroundType.Hill?GameText.F($"언덕 위   ·   시야 +{StrategyMatch.HillBonus}칸"):
                u.InForest?GameText.F($"숲 은폐   ·   사격 시 {StrategyMatch.ExposureSeconds}초간 노출"):
                strategy.FortificationsEnabled&&u.kind==Kind.Infantry&&u.tile.Buildable?GameText.T("강한 포격이 남긴 구덩이도 참호로 사용"):
                u.kind==Kind.Fighter?GameText.T("지정한 칸을 중심으로 선회합니다."):
                GameText.T("부대를 목적지나 적에게 끌어 놓으세요.");
            ui.Label(R(x+15,y+187,348,41),terrainHint,18,wait>0||detected?Amber:White);
            ui.Label(R(x+15,y+231,348,40),u.Escorting?GameText.T("교전이 끝나면 호위 대상에게 복귀합니다."):
                u.HoldingPosition?GameText.T("사거리를 벗어난 적은 추격하지 않습니다."):
                u.AmbushCombat?GameText.T("적이 물러나면 다시 은폐를 기다립니다."):
                u.AutoAmbush?GameText.F($"기습 {StrategyMatch.ExposureSeconds}초 뒤 발각 시 사격, 은폐 시 재매복"):
                u.Ambushing?GameText.F($"{StrategyMatch.AmbushRadius}칸 이내 기습   ·   첫 발 피해 {StrategyMatch.AmbushMultiplier}배"):
                wait>0||detected?GameText.F($"사격을 {StrategyMatch.ExposureSeconds}초 멈추고 은폐해야 매복합니다."):
                u.kind==Kind.Fighter?GameText.T("기체나 초계 지점을 눌러 선택하세요."):
                strategy.CanStartAmbush(u)?GameText.T("매복하면 사격을 멈추고 적을 기다립니다."):GameText.T("Ctrl + 클릭 또는 더블클릭   같은 병종 선택"),17,u.Ambushing?Aqua:Grey);
            ui.Label(R(x+15,y+273,348,42),u.CanCancelLastOrder?QueueKeys:
                u.Patrolling?GameText.T("Shift + 지면 클릭   지점 추가     S   정지"):
                u.Escorting?GameText.T("정지 [S]로 호위를 해제합니다."):GameText.T("아군 우클릭   호위     같은 병종의 +   합류"),16,own&&(u.Escorting||u.Patrolling||u.QueuedCount>0)?Aqua:Grey);
        }
        const string QueueKeys="Ctrl+S  예약 전체 취소   ·   Shift+S  마지막 취소";
        void UnitRoster(System.Collections.Generic.List<StrategyUnit> units)
        {
            int i=0;
            foreach(var k in Arsenal)
            {
                int count=0;
                foreach(var v in units)if(v.kind==k)count++;
                if(count==0)continue;
                var r=R(OrdersX+17+i%2*174,443+i/2*51,169,47);
                ui.Panel(r,Skin.Dark);
                ui.Photo(Mid(r.x+38,r.center.y,68,40),view.TeamIcon(k,LocalSide));
                ui.Label(R(r.x+74,r.y,89,52),GameText.T(Rules.Name(k))+" ×"+count,17);
                if(!DrawingBox)ui.Hit(r,()=>PickUnit(pickedUnits.Find(v=>v.kind==k)));
                i++;
            }
            if(!DrawingBox&&i<=8)
            {
                ui.Label(R(OrdersX+17,656,343,40),GameText.T("Shift + 클릭   추가·제외     Ctrl + 클릭   같은 병종"),16,Grey);
                ui.Label(R(OrdersX+17,697,343,40),GameText.T("Ctrl + 숫자   지정     Shift + 숫자   추가"),17,Aqua);
                ui.Label(R(OrdersX+17,741,343,40),pickedUnits.Exists(u=>u.CanCancelLastOrder)?
                    QueueKeys:GameText.T("숫자   선택     두 번 누르면 카메라 이동"),16,Grey);
            }
        }
        void BaseAction(bool enter)
        {
            if(RemotePlayer){lan.Service(pickedUnits,enter);if(enter)SelectBase(squad.tile.site);return;}
            if(!strategy.Service(pickedUnits,enter))return;
            if(enter)SelectBase(squad.tile.site);
            else {confirmDisband=false;sound.Purchase();}
        }
        Rect CancelDisbandKey=>Mid(ui.W*.5f-117,ui.H*.5f+67,210,66);
        Rect ConfirmDisbandKey=>Mid(ui.W*.5f+117,ui.H*.5f+67,210,66);
        void DisbandDialog()
        {
            ui.Block();
            float cx=ui.W*.5f,cy=ui.H*.5f;
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x030F24,.74f));
            ui.Panel(Mid(cx,cy,544,280),Skin.Panel);
            ui.Label(Mid(cx,cy-69,488,52),GameText.F($"{pickedUnits.Count}개 부대를 해산하시겠습니까?"),27,Amber);
            ui.Label(Mid(cx,cy-15,484,40),GameText.T("해산하면 기지 자금이 돌아오지 않습니다."),19,Grey);
            ui.Button(CancelDisbandKey,GameText.T("아니요"),()=>confirmDisband=false,Skin.Card);
            ui.Button(ConfirmDisbandKey,GameText.T("예"),()=>{if(RemotePlayer)lan.Disband(pickedUnits);else strategy.Disband(pickedUnits);ClearCommand();},Skin.Red);
        }
        void DispatchPreview(StrategyTile target,StrategyUnit hit)
        {
            int sent=0,price=0;
            string reason=null;
            var enemy=EnemySide(hit?.team)?hit:null;
            Kind kind=DispatchKind(target,enemy);
            void Check(StrategyBase b)
            {
                var error=strategy.DispatchCheck(b,kind,target,enemy);
                if(error==null)
                {
                    sent++;
                    price+=Rules.Get(kind).cost+strategy.ProductionUpgradeCost(b,kind);
                }
                else reason=error;
            }
            if(group==Selection.Bases)foreach(var b in pickedBases)Check(b);
            else Check(dragBase);
            float x=Clamp(ui.pointer.x+18,8,OrdersX-296);
            float y=ui.pointer.y-119;
            if(y<CommandBar+8)y=ui.pointer.y+26;
            ui.Panel(R(x,y,287,98),Skin.Dark);
            ui.Fill(R(x+3,y+9,4,80),sent>0?Amber:Salmon);
            ui.Photo(Mid(x+58,y+49,92,56),view.Icon(kind));
            ui.Label(R(x+109,y+9,168,38),$"{GameText.T(Rules.Name(kind))}  × {sent}",21);
            ui.Label(R(x+104,y+45,176,45),sent>0?GameText.F($"예약 {price} G  ·  {Rules.ProductionSeconds(kind)}초"):reason,18,sent>0?Amber:Salmon,TextAnchor.MiddleCenter,true);
        }
    }
}
