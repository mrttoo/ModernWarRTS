using System;

namespace Coast
{
    public sealed partial class WarCombat
    {
        public void Step()
        {
            if(Done)return;
            Ticks++;
            if(Retreat && RetireTicks==0)RetireTicks=5*Hz;
            Reinforce();
            Refresh();
            WakeAircraft();
            CollectTargets();
            if(FieldCell!=0)AmbushVolley();
            foreach(var a in Actors)
            {
                a.Moving=false;
                if(!a.Alive||a.Cover)continue;
                if(a.Objective&&a.Building<Turret)
                {
                    if(a.Building<0)MoveConvoy(a);
                    continue;
                }
                if(a.Building>=0)
                {
                    if(a.Building>=Turret&&a.Ready<=Ticks)
                    {
                        var target=InRange(a,false,out _);
                        if(target!=null)Shoot(a,target);
                    }
                    continue;
                }
                if(a.AmbushTick==Ticks)continue;
                a.Target=0;
                if(Retreat&&!a.Enemy)
                {
                    Move(a,a.HomeX,a.HomeY);
                    continue;
                }
                if(a.Kind==Transport||a.Kind==Airlift){Land(a);continue;}
                if(a.AmbushUntil>0||a.AmbushTick>0&&Ticks-a.AmbushTick<HideTicks&&InForest(a))continue;
                Engage(a);
            }
            Separate();
            Impacts();
            Resolve();
        }

        void WakeAircraft()
        {
            foreach(var a in Actors)
            {
                if(!a.DelayAir||a.Hp==0||a.Active)continue;
                if(a.Enemy)
                {
                    if(LevelOf(Airfield)==0||a.Ready>Ticks)continue;
                }
                else
                {
                    if(Ticks>30*Hz)continue;
                    bool safe=true;
                    foreach(var post in Actors)
                        if(post.Alive&&post.Powered&&post.Building==AntiAir){safe=false;break;}
                    if(!safe)continue;
                }
                a.Active=true;a.DelayAir=false;
            }
        }

        void MoveConvoy(WarActor a)
        {
            if(Retreat||Length(a.X-GoalX,a.Y-GoalY)<.15f)return;
            if(Mission==16)
            {
                Walk(a,GoalX,GoalY,.46f);return;
            }
            if(Mission==4)
            {
                Sail(a,GoalX,GoalY);return;
            }
            if(Mission==7&&!Unloaded())return;
            // The driver waits if left without nearby protection.
            foreach(var u in Actors)
            {
                if(u.Alive&&Soldier(u)&&!u.Enemy&&u.Domain==0&&Distance(a,u)<4)
                {
                    Walk(a,GoalX,GoalY,.56f);return;
                }
            }
        }

        void Land(WarActor carrier)
        {
            bool full=false;
            foreach(var a in Actors)if(a.Carrier==carrier.Id){full=true;break;}
            if(!full)
            {
                if(carrier.Domain==2)Fly(carrier,carrier.HomeX,carrier.HomeY,true);
                else Sail(carrier,carrier.HomeX,carrier.HomeY);
                return;
            }
            float x=Mission==7?6:9, y=Mission==7?9:3;
            Move(carrier,x,y);
            if(Length(x-carrier.X,y-carrier.Y)>.75f)return;
            foreach(var a in Actors)
            {
                if(a.Carrier!=carrier.Id||a.Hp==0)continue;
                int gx=(int)x+(a.Slot%4)-2, gy=(Mission==7?7:4)+a.Slot/4;
                FindSpace(ref gx,ref gy);
                a.X=a.HomeX=gx;a.Y=a.HomeY=gy;
                a.Active=true;a.Carrier=0;
            }
            // Landed infantry are eligible for the rest of this same tick.
            CollectTargets();
        }
        bool Unloaded()
        {
            foreach(var a in Actors)
                if(!a.Enemy&&a.Alive&&Soldier(a)&&a.Domain==0)return true;
            return false;
        }

        bool OpenFlag()=>GoalActor==0||Actor(GoalActor).Hp<=0;
        WarActor NearbyFriend(WarActor a)
        {
            var buddy=Actor(a.Escort);
            if(buddy!=null&&buddy.Alive)return buddy;
            float nearest=float.MaxValue;
            buddy=null;
            foreach(var u in Actors)
            {
                if(!u.Alive||u.Enemy!=a.Enemy||u==a||u.Kind!=Infantry)continue;
                float d=Distance(a,u);
                if(d<nearest){nearest=d;buddy=u;}
            }
            return buddy;
        }

        void Engage(WarActor a)
        {
            bool held=a.Order==Hold;
            var friend=a.Order==Escort?NearbyFriend(a):null;
            bool capturing=!a.Enemy&&a.Kind==Infantry&&Occupation(Mission)&&OpenFlag()&&!held&&
                           (friend==null||friend.Kind!=Infantry);
            var enemy=InRange(a,!held&&friend==null&&!capturing,out var destination);
            if(a.Domain==2)
            {
                var chase=held||friend!=null?null:enemy??destination;
                Fly(a,held?a.HomeX:friend?.X??chase?.X??GoalX,
                    held?a.HomeY:friend?.Y??chase?.Y??GoalY,held||chase==null);
                if(enemy!=null)Shoot(a,enemy);
                return;
            }
            if(capturing)
            {
                if(Length(a.X-GoalX,a.Y-GoalY)>.38f)
                    Move(a,GoalX,GoalY);
            }
            else if(!held&&friend!=null)
            {
                float separation=friend.Objective?.8f:1.5f;
                if(Distance(a,friend)>separation)
                    Move(a,friend.X,friend.Y);
            }
            else if(!held&&enemy==null)
            {
                if(destination!=null)Move(a,destination.X,destination.Y);
                else if(!a.Enemy && (Mission==3||Mission==10))Move(a,GoalX+2,GoalY+a.Id%3-1);
                else if(!a.Enemy && Occupation(Mission) && a.Kind!=Infantry)
                {
                    // Leave the flag to infantry. Tanks screen the approach.
                    if(Length(a.X-GoalX,a.Y-GoalY)>2)Move(a,GoalX,GoalY);
                }
                else if(!a.Enemy||!Raid)Move(a,GoalX,GoalY);
            }
            else a.HasWaypoint=false;
            if(enemy!=null&&!a.Ambushing)Shoot(a,enemy);
        }

        // Logistics can be destroyed in transit, but cannot win an otherwise
        // undecided battle by hull strength alone.
        public int ContactStrength(bool enemy)
        {
            int hp=0;
            foreach(var a in Actors)
                if(a.Enemy==enemy&&a.Alive&&Soldier(a)&&Weapon(a).Damage>0)hp+=a.Hp;
            return hp;
        }

        // Do not spend the full battle timer circling when only transports
        // remain, or neither side has weapons that can engage the other.
        bool CanContinueContact()
        {
            int friendly=0,hostile=0,ours=0,theirs=0;
            foreach(var a in Actors)
            {
                if(!a.Alive||!Soldier(a))continue;
                int targets=Weapon(a).Damage>0?TargetMask(a):0;
                if(a.Enemy){hostile|=1<<a.Domain;theirs|=targets;}
                else {friendly|=1<<a.Domain;ours|=targets;}
            }
            return (ours&hostile)!=0||(theirs&friendly)!=0;
        }

        void Resolve()
        {
            int living=0,infantry=0,enemy=0,durability=0,remaining=0;
            bool present=false,contested=false,escort=false;
            foreach(var a in Actors)
            {
                if(Raid&&a.Building>=0&&a.Building!=Wall&&a.Building!=Gate)
                {
                    durability+=a.MaxHp;remaining+=a.Hp;
                }
                if(!Soldier(a)||a.Hp==0)continue;
                if(a.Enemy)
                {
                    if(a.Active)
                    {
                        enemy++;
                        if(a.Domain==0&&Length(a.X-GoalX,a.Y-GoalY)<=.68f)contested=true;
                    }
                    continue;
                }
                living++;
                if(a.Kind==Infantry)
                {
                    infantry++;
                    if(a.Active&&!a.Moving&&Length(a.X-GoalX,a.Y-GoalY)<=.5f)present=true;
                }
                if(a.Active&&a.Domain==0&&Length(a.X-GoalX,a.Y-GoalY)<=1f)escort=true;
            }
            if(durability>0)Damage=100*(durability-remaining)/durability;
            if(Retreat)
            {
                Capture=CaptureTicks=0;
                if(--RetireTicks<=0||living==0)End(false,"철수 완료");
                return;
            }
            bool timeout=Ticks>=Limit*Hz;
            if(FieldClash)
            {
                if(enemy==0||living==0)End(living>0,"이동 중 교전 종료");
                else if(timeout||Ticks>=6*Hz&&Ticks%Hz==0&&Shots.Count==0&&!CanContinueContact())
                    End(ContactStrength(false)>ContactStrength(true),"잔여 전력 판정");
                return;
            }
            var objective=Actor(GoalActor);
            if(Occupation(Mission))
            {
                CaptureTicks=present&&!contested&&OpenFlag()?CaptureTicks+1:0;
                Capture=100*CaptureTicks/(Hz*3);
                if(Capture>=100){End(true,"거점 점령 완료");return;}
                if(infantry==0&&Ticks>InfantryUntil){End(false,"점령 보병 전멸");return;}
            }
            else if(Mission==3||Mission==10)
            {
                if(!objective.Alive){End(false,"방어 목표 파괴");return;}
                if(timeout&&living>0){End(true,"방어 성공");return;}
            }
            else if(Mission==0||Mission==4||Mission==7)
            {
                if(!objective.Alive){End(false,Mission==4?"수송선 침몰":"수송 차량 파괴");return;}
                if(Mission==7&&!Unloaded()&&!InTransit()){End(false,"공수 부대 전멸");return;}
                if(Length(objective.X-GoalX,objective.Y-GoalY)<.2f&&(Mission==4||escort))
                {End(true,"수송대 호위 완료");return;}
            }
            else if(Mission==15)
            {
                int remainingGuns=0;
                foreach(var a in Actors)
                    if(a.Objective&&a.Enemy&&a.Alive)remainingGuns++;
                Damage=50*(2-remainingGuns);
                if(remainingGuns==0){End(true,"적 방공망과 포대 제압");return;}
            }
            else if(Mission==16)
            {
                Damage=100*(objective.MaxHp-objective.Hp)/objective.MaxHp;
                if(!objective.Alive){End(true,"적 보급로 차단");return;}
                if(Length(objective.X-GoalX,objective.Y-GoalY)<.2f){End(false,"적 보급 차량 도착");return;}
            }
            else if(Mission==14&&enemy==0&&living>0){End(true,"매복 돌파");return;}
            if(living==0){End(false,"출진 병력 전멸");return;}
            if(timeout){End(false,"제한 시간 초과");return;}
            if(AutoRetreat&&living*2<=Deployed)
            {
                Retreat=true;
                RetireTicks=5*Hz;
            }
        }
        bool InTransit()
        {
            foreach(var a in Actors)if(a.Carrier>0&&a.Hp>0)return true;
            return false;
        }
        void End(bool win,string reason)
        {
            Done=true;Win=win;Reason=reason;
        }
    }
}
