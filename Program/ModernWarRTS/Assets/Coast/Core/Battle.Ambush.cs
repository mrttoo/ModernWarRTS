using System;

namespace Coast
{
    public sealed partial class Battle
    {
        internal const int RehideTicks=StrategyMatch.ExposureSeconds*Hz;
        // Advance is still an order to close with the enemy. Hold guards the woods indefinitely.
        internal const int ForestPause=3*Hz;

        bool CloseObserver(FighterUnit u)
        {
            foreach(var scout in Units)
            {
                if(!scout.alive||scout.enemy==u.enemy)continue;
                if(Survey(scout,scout.Location,u.Location)==Visibility.Clear)return true;
            }
            return false;
        }

        void PrepareAmbushes()
        {
            foreach(var u in Units)
            {
                if(!u.alive||Rules.Air(u.kind)||Rules.Sea(u.kind))continue;
                if(u.nextCell>=0||!ForestCover(u.originCell))
                {
                    u.fireMode=FireMode.Auto;
                    u.passedForest=false;
                    continue;
                }
                if(u.ambushAfterFire)
                {
                    // A second patch of woods on the escape route is not the original post.
                    if(u.originCell!=u.fireOrigin||wreckFires.Burning(u.originCell,Ticks))continue;
                    if(u.spotted||Ticks-u.lastShotTick<RehideTicks)continue;
                    u.ambushAfterFire=false;
                    u.fireOrigin=-1;
                    u.passedForest=false;
                }
                // An approaching scout can reveal an already armed guard. Do not
                // cancel the ambush before it has had the opportunity to fire.
                if(u.Ambushing)continue;
                if(u.AfterAmbush)
                {
                    if(Ticks-u.ambushTick>=RehideTicks&&CloseObserver(u))
                    {
                        u.fireMode=FireMode.AmbushCombat;
                        continue;
                    }
                    u.fireMode=FireMode.Rearming;
                    if(Ticks-u.ambushTick>=Hz/3)u.target=null;
                    u.status=Ticks==u.ambushTick?"기습":"재은폐 대기";
                }
                if(u.passedForest||u.spotted||Ticks-u.lastShotTick<RehideTicks)continue;
                u.fireMode=FireMode.AutoAmbush;
                u.guardUntil=Ticks+ForestPause;
                u.target=null;
                u.status="자동 매복";
            }
        }

        FighterUnit AmbushContact(FighterUnit u)
        {
            FighterUnit nearest=null;
            float best=StrategyMatch.AmbushRadius;
            foreach(var target in Units)
            {
                if(!target.alive||!target.spotted||target.enemy==u.enemy||!CanTarget(u,target))continue;
                var point=Rules.Air(target.kind)?target.pos:StageHex.Center(target.Location);
                float distance=StageHex.Distance(u.pos,point);
                if(distance>best||distance<u.min||!FireLane(u,u.Location,target))continue;
                if(distance==best&&nearest!=null&&Math.Abs(target.id)>=Math.Abs(nearest.id))continue;
                nearest=target;
                best=distance;
            }
            return nearest;
        }

        void AmbushVolley()
        {
            int firstShot=Shots.Count;
            foreach(var u in Units)
            {
                if(!u.alive||!u.Ambushing)continue;
                var contact=AmbushContact(u);
                if(contact==null)
                {
                    if(!u.hold&&Ticks>=u.guardUntil)
                    {
                        u.fireMode=FireMode.Auto;
                        u.passedForest=true;
                    }
                    continue;
                }
                if(Ticks<u.readyTick)continue;
                u.target=contact;
                u.dir=(contact.pos-u.pos).normalized;
                u.aimTick=Ticks;
                TryFire(u,contact);
                u.ambushTick=Ticks;
                u.fireMode=FireMode.Rearming;
                u.status="기습";
            }
            if(Shots.Count==firstShot)return;
            // Resolve the entire volley from a single sight picture before normal
            // fire. A destroyed unit cannot retaliate, even if it was first in Units.
            for(int i=firstShot;i<Shots.Count;i++)ResolveShot(Shots[i]);
            ResolveHits();
            RefreshSight();
        }
    }
}
