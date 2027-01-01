using System;

namespace Coast
{
    public sealed partial class WarCombat
    {
        int LevelOf(int kind)
        {
            foreach(var a in Actors)
                if(a.Enemy&&a.Building==kind&&a.Alive)return a.Level;
            return 0;
        }

        void UpdatePower()
        {
            if(!Raid)return;
            int generation=LevelOf(Generator);
            Power=(LevelOf(Command)>0?5:0)+(generation==0?0:3+2*generation);
            PowerDraw=0;
            foreach(var a in Actors)
                if(a.Building>=Turret)a.Powered=false;
            int priority=int.MinValue,last=0;
            while(true)
            {
                WarActor chosen=null;
                foreach(var a in Actors)
                {
                    if(!a.Alive||a.Building<Turret||a.Priority<priority||
                       a.Priority==priority&&a.Id<=last)continue;
                    if(chosen==null||a.Priority<chosen.Priority||
                       a.Priority==chosen.Priority&&a.Id<chosen.Id)chosen=a;
                }
                if(chosen==null)break;
                priority=chosen.Priority; last=chosen.Id;
                int load=WarData.Power(chosen.Building);
                if(PowerDraw+load>Power)continue;
                PowerDraw+=load;chosen.Powered=true;
            }
        }

        static bool Indirect(WarActor a)=>a.Kind==Artillery||a.Kind==Dreadnought||a.Building==Mortar;

        float MapX(float x)=>((FieldCell-1)%WarWater.Side+x-12)*WarWater.Step;
        float MapY(float y)=>((FieldCell-1)/WarWater.Side+y-(Raid?12:10))*WarWater.Step;
        internal bool HillAt(float x,float y)=>FieldCell!=0&&WarCover.At(MapX(x),MapY(y))==WarCover.Hill;
        bool InForest(WarActor a)=>FieldCell!=0&&a.Domain==0&&Soldier(a)&&
            WarCover.At(MapX(a.X),MapY(a.Y))==WarCover.Forest;
        const int HideTicks=WarSight.ExposureSeconds*Hz;
        const int CloseRange=WarSight.ForestRange/WarWater.Step;

        bool ObservedInWoods(WarActor unit)
        {
            var scouts=unit.Enemy?friends:foes;
            int count=unit.Enemy?friendCount:foeCount;
            for(int i=0;i<count;i++)
            {
                var s=scouts[i].Unit;
                if(!Soldier(s)&&s.Building!=Radar&&s.Building<Turret)continue;
                if(Distance(s,unit)<=CloseRange&&ClearView(s,unit))return true;
            }
            return false;
        }

        // Both sides choose their surprise shots before normal movements. Use
        // the regular projectile pipeline for travel, accuracy, armor and splash.
        void AmbushVolley()
        {
            foreach(var a in Actors)
            {
                if(!a.Alive||a.Domain!=0||!Soldier(a)||a.Cover||Retreat&&!a.Enemy)continue;
                if(!a.ForestApproach)
                {
                    if(!InForest(a))
                    {
                        a.AmbushUntil=0;
                        a.PassedForest=false;
                        continue;
                    }
                    if(!a.Ambushing)
                    {
                        if(a.PassedForest||Ticks-a.LastShot<HideTicks||Ticks<a.ExposedUntil||ObservedInWoods(a))continue;
                        a.AmbushUntil=a.Order==Hold?int.MaxValue:Ticks+3*Hz;
                    }
                }
                var target=InRange(a,false,out _,true);
                if(target==null)
                {
                    // A marching column still closes to weapon range. A local
                    // advance pauses once per forest, then resumes its orders.
                    if(!a.ForestApproach&&Ticks>=a.AmbushUntil)
                    {
                        a.AmbushUntil=0;
                        a.PassedForest=true;
                    }
                    continue;
                }
                if(Ticks<a.Ready)continue;
                a.Moving=false;
                Shoot(a,target,true);
                a.ForestApproach=false;
                a.AmbushUntil=0;
            }
        }

        bool ClearView(WarActor a,WarActor target)=>FieldCell==0||a.Domain==2||target.Domain==2||
            WarCover.ClearSight(MapX(a.X),MapY(a.Y),MapX(target.X),MapY(target.Y));

        bool Spotted(WarActor gun,WarActor target,float distance)
        {
            bool blocked=!ClearView(gun,target);
            if(blocked&&!Indirect(gun))return false;
            // Defensive batteries still need their normal long-range fire control.
            bool needsObserver=Raid&&gun.Enemy&&gun.Building>=Turret&&distance>5;
            if(!blocked&&!needsObserver&&distance<=CloseRange)return true;
            bool forest=Ticks>=target.ExposedUntil&&InForest(target);
            if(!blocked&&!needsObserver&&!forest)return true;
            foreach(var spotter in Actors)
            {
                if(!spotter.Alive||spotter.Enemy!=gun.Enemy||spotter==gun||spotter.Cover)continue;
                float sight;
                if(spotter.Building==Radar)sight=3+2*spotter.Level;
                else if(Soldier(spotter))sight=needsObserver?6:
                    WarSight.UnitRange(spotter.Domain==2,spotter.Domain==0&&HillAt(spotter.X,spotter.Y))/WarWater.Step;
                else continue;
                if(forest)sight=Math.Min(sight,CloseRange);
                if(Distance(spotter,target)<=sight&&ClearView(spotter,target))return true;
            }
            return false;
        }

        // Keep a stable actor order per side. Movement changes positions during
        // the tick, so only reference identity and domain are cached here.
        readonly struct Contact
        {
            public readonly WarActor Unit;
            public readonly int Layer;
            public Contact(WarActor a){Unit=a;Layer=1<<a.Domain;}
        }
        [NonSerialized] Contact[] friends,foes;
        [NonSerialized] int friendCount,foeCount;
        void CollectTargets()
        {
            if(friends==null||friends.Length<Actors.Count)
            {
                int size=Actors.Capacity;
                friends=new Contact[size];foes=new Contact[size];
            }
            friendCount=foeCount=0;
            foreach(var a in Actors)
            {
                if(!a.Alive||a.Cover)continue;
                if(a.Enemy)foes[foeCount++]=new Contact(a);
                else friends[friendCount++]=new Contact(a);
            }
        }

        const int GroundTarget=1,SeaTarget=2,AirTarget=4;
        static int TargetMask(WarActor a)
        {
            if(a.Building==AntiAir)return AirTarget;
            if(a.Building==CoastGun)return SeaTarget;
            if(a.Building==Turret||a.Building==Mortar)return GroundTarget;
            if(a.Kind==Infantry)return GroundTarget|AirTarget;
            if(a.Kind==Sapper)return GroundTarget;
            if(a.Kind==Jet||a.Kind==Frigate||a.Kind==Heli||a.Kind==Carrier)
                return GroundTarget|SeaTarget|AirTarget;
            return GroundTarget|SeaTarget;
        }

        float Priority(WarActor a,WarActor b,float distance)
        {
            float score=distance;
            if(a.Building==Turret&&!Foot(b.Kind)&&b.Kind>=0)score-=6;
            if(a.Building==AntiAir&&b.Kind==Airlift)score-=8;
            if(a.Building==Mortar)
            {
                foreach(var other in Actors)
                    if(other!=b&&other.Alive&&other.Enemy==b.Enemy&&other.Domain==0&&
                       Distance(other,b)<1.2f)score-=2;
            }
            if(a.Kind==AT)score+=b.Kind>=0&&!Foot(b.Kind)?-7:1;
            if((a.Kind==Jet||a.Kind==Frigate)&&b.Domain==2)score-=12;
            if(a.Kind==Dreadnought&&b.Building==CoastGun)score-=9;
            if(a.Kind==Bomber&&b.Building>=Turret)score-=7;
            if(!a.Enemy&&b.Objective&&(Mission==16||Mission==15&&a.Order==Suppress))score-=14;
            if(a.Kind==Sapper&&b.Fort&&b.Building<=Gate)score-=5;
            if(a.Order==Escort && b.Target==a.Escort)score-=10;
            if(a.Enemy||FieldClash)
            {
                if(b.Objective)score+=1;
                if(b.Kind==Tank||b.Kind==Heavy)score-=.9f;
            }
            else if(Raid)
            {
                if(b.Building==Wall||b.Building==Gate)score+=4;
                if(b.Building>Command&&b.Building<Turret)score+=8;
                if(b.Building>=Turret&&b.Powered)score-=3;
                if(a.Order==Breach&&b.Building==Gate||a.Order==Suppress&&b.Building>=Turret||
                   a.Order==CutPower&&b.Building==Generator||a.Order==StrikeHQ&&b.Building==Command)score-=20;
            }
            return score;
        }

        // Select a firing target and fallback pursuit in one pass. Ties still
        // favour the earliest actor, including after loading a saved battle.
        WarActor InRange(WarActor a,bool pursue,out WarActor destination,bool ambush=false)
        {
            var weapon=Weapon(a);
            bool armed=weapon.Damage>0&&a.Powered;
            destination=null;
            if(!armed&&!pursue)return null;
            var contacts=a.Enemy?friends:foes;
            int count=a.Enemy?friendCount:foeCount,mask=TargetMask(a);
            bool ground=a.Domain==0,wing=FixedWing(a);
            // After an ambush, let retreating enemies leave. A long-range
            // follow-up would otherwise reset exposure before the gun can hide.
            bool closeOnly=a.Ambushing||a.AmbushTick>0&&!a.PassedForest&&InForest(a);
            bool sentry=a.Enemy?Raid:Mission==3||Mission==10;
            WarActor best=null;
            float value=float.MaxValue,chaseValue=float.MaxValue;
            for(int i=0;i<count;i++)
            {
                var contact=contacts[i];
                if((contact.Layer&mask)==0)continue;
                var b=contact.Unit;
                if(ambush&&!Soldier(b))continue;
                // A mobile battery in a coastal engagement can approach
                // the shore to fire at ships. Walk still clamps it to land.
                bool chase=pursue&&best==null&&(!ground||FieldClash||contact.Layer==GroundTarget);
                float dx=b.X-a.X,dy=b.Y-a.Y;
                float distance;
                if(b.Width==1&&b.Height==1)
                {
                    if(!chase&&(Math.Abs(dx)>weapon.Range||Math.Abs(dy)>weapon.Range))continue;
                    distance=Length(dx,dy);
                }
                else distance=Gap(a,b);
                bool fire=armed&&(!closeOnly||distance<=CloseRange)&&distance<=weapon.Range&&distance>=weapon.Min&&
                          (!wing||dx*a.DirX+dy*a.DirY>=distance*.47f);
                if(!fire&&!chase)continue;
                float priority=ambush?distance:Priority(a,b,distance);
                if(fire&&priority<value&&Spotted(a,b,distance)&&Blocker(a,b)==null)
                {
                    value=priority;best=b;
                }
                else if(chase&&(!sentry||distance<=7))
                {
                    if(a.Order==Rush&&b.Objective)priority-=30;
                    if(a.Kind==Drone&&b.Building>=Turret)priority-=4;
                    if(!a.Enemy&&Raid&&b.Building==Command)priority-=5;
                    if(priority<chaseValue){chaseValue=priority;destination=b;}
                }
            }
            return best;
        }

        // Same seed, actor iteration order and integer cadence on server, client,
        // and after restoring the last fully committed tick.
        int Roll()
        {
            Seed=unchecked(1664525*Seed+1013904223);
            return (int)(((uint)Seed>>12)%100);
        }
        void Shoot(WarActor a,WarActor target,bool ambush=false)
        {
            // Escorts and capturing infantry can move after choosing a target.
            if(FieldCell!=0&&a.Moving&&!Spotted(a,target,Gap(a,target)))return;
            float dx=target.X-a.X,dy=target.Y-a.Y;
            if(a.Domain!=2&&!a.Moving)Face(a,dx,dy);
            a.Target=target.Id;
            if(a.Ready>Ticks)return;
            Profile spec=Weapon(a);
            int supply=a.Enemy && a.Kind>=0?LevelOf(Stores):0;
            a.Ready=Ticks+(spec.Cooldown*(100-5*supply)+99)/100;
            a.LastShot=Ticks;a.Shots++;
            if(InForest(a)||ambush)a.ExposedUntil=Ticks+HideTicks;
            int damage=spec.Damage;
            if(a.Building>=Turret)
            {
                int step=a.Building==Turret?15:a.Building==Mortar?25:a.Building==AntiAir?20:40;
                damage+=step*(a.Level-1);
            }
            bool arc=Indirect(a);
            float velocity=arc?9f:a.Kind==Infantry?22f:15f;
            int travel=Math.Max(2,(int)Math.Ceiling(Length(dx,dy)*Hz/velocity));
            int accuracy=(a.Enemy&&!Duel&&!Raid?87:94)+(a.XP>=10?4:a.XP>=3?2:0);
            if(target.Building>=0)accuracy=100;
            if(a.Kind==Sapper&&(target.Building==Wall||target.Building==Gate))damage*=3;
            if(a.Kind==AT&&(target.Kind<0||Foot(target.Kind)))damage=damage/2;
            if(a.Kind==Jet&&target.Domain!=2)damage=damage*2/3;
            if(a.Kind==Infantry&&target.Domain==2)damage=damage/2;
            if(ambush){a.AmbushTick=Ticks;damage*=2;}
            Shots.Add(new WarProjectile
            {
                Source=a.Id,Target=target.Id,StartTick=Ticks,EndTick=Ticks+travel,
                FromX=a.X,FromY=a.Y,ToX=target.X,ToY=target.Y,Arc=arc,
                Radius=spec.Splash,Damage=Roll()<accuracy?damage:0
            });
        }

        void Impacts()
        {
            for(int i=Shots.Count-1;i>=0;i--)
            {
                var shot=Shots[i];
                var target=Actor(shot.Target);
                if(!shot.Arc&&target.Alive)
                {
                    shot.ToX=target.X;shot.ToY=target.Y;
                }
                if(shot.EndTick>Ticks)continue;
                Shots.RemoveAt(i);
                if(shot.Damage<=0)continue;
                var source=Actor(shot.Source);
                bool direct=!shot.Arc||Length(target.X-shot.ToX,target.Y-shot.ToY)<Math.Max(.82f,shot.Radius);
                if(direct&&target.Alive)Hit(source,target,shot.Damage);
                if(shot.Radius<=0)continue;
                foreach(var other in Actors)
                {
                    if(other==target||!other.Alive||other.Cover||other.Enemy==source.Enemy||
                       other.Domain!=target.Domain)continue;
                    float gap=Length(other.X-shot.ToX,other.Y-shot.ToY);
                    if(gap<=shot.Radius)Hit(source,other,shot.Damage/2);
                }
            }
        }

        void Hit(WarActor source,WarActor victim,int raw)
        {
            int armor=Weapon(victim).Armor;
            int damage=Math.Max(raw/6,raw-armor);
            damage=Math.Min(victim.Hp,Math.Max(1,damage));
            victim.Hp-=damage; victim.LastHit=Ticks;
            source.DamageDealt+=damage;
            if(victim.Hp<=0)Destroy(source,victim);
            else if(victim.Enemy&&victim.Kind>=0&&!victim.Healed&&2*victim.Hp<=victim.MaxHp)
            {
                int type=Foot(victim.Kind)?Hospital:Workshop;
                foreach(var facility in Actors)
                {
                    if(facility.Building!=type||!facility.Alive||Distance(victim,facility)>3)continue;
                    victim.Healed=true;
                    victim.Hp+=victim.MaxHp*(5+facility.Level*5)/100;
                    break;
                }
            }
        }
        void Destroy(WarActor source,WarActor victim)
        {
            victim.Hp=0;victim.DiedTick=Ticks;victim.Killer=source.Id;
            victim.Moving=false;victim.Active=false;source.Kills++;
            if(victim.Building>=0)
            {
                terrainTick=-1;
                UpdatePower();
            }
            // A destroyed transport only takes passengers that are still aboard.
            if(victim.Kind==Transport||victim.Kind==Airlift)
                foreach(var p in Actors)
                    if(p.Carrier==victim.Id&&p.Hp>0)
                    {
                        p.X=victim.X;p.Y=victim.Y;
                        Destroy(source,p);
                    }
        }
    }
}
