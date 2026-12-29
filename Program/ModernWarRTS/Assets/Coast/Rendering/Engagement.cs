using System.Collections.Generic;
using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        struct Blast
        {
            internal Vector3 p;
            internal float birth,size,seed,groundY;
            internal bool sea,air,kill,triggered,explosive;
            internal bool surface,snow,bullet;
            internal bool AircraftCrash=>kill&&destroyed is Kind.Heli or Kind.Fighter;
            internal float incoming;
            internal float Lifetime=>bullet?.47f:surface?(sea?1.44f:1.92f):kill?1.36f:1.04f;
            internal int power;
            internal Kind destroyed,target,weapon;

            // Keep the detailed and overview effects in sync with the same hex radius.
            internal void Dimensions(float pitch,out float fireball,out float reach)
            {
                var profile=Rules.BlastFor(destroyed);
                fireball=profile.Power>0?.32f+.012f*profile.Power:size;
                reach=profile.Radius>0?(profile.Radius+.32f)*pitch:0;
            }
        }
        readonly List<Blast> blasts=new();
        struct Trail
        {
            internal Vector3 start,goal;
            internal float last,loft,bend,progress;
            internal bool rocket,cannon,deck,mortar;
            internal Kind weapon;
            internal Vector3[] path;
            internal Vector3 launch;
            internal Vector3 At(float t)
            {
                // Campaign interceptors fire along the nose before the missile
                // curves toward the target, including during a banking turn.
                if(launch.sqrMagnitude>0)
                    return Vector3.Lerp(start,goal,t*t)+launch*(2*t*(1-t));
                return Vector3.Lerp(start,goal,t)+new Vector3(0,loft,bend)*(4*t*(1-t));
            }
        }
        readonly Dictionary<int,Vector3> muzzles=new();
        readonly Dictionary<int,Trail> longShots=new();
        readonly List<int> ended=new();
        Vector3 warningAt;
        float lastWarning,subframe;

        internal Vector3 FiringPoint(Shot shot)=>actors.TryGetValue(shot.source.id,out var shooter)?
            shooter.model.Muzzle:Field.At(shot.origin);
        internal Vector3 ImpactPoint(Impact hit)=>hit.target!=null&&actors.TryGetValue(hit.target.id,out var victim)?
            victim.T.position+Vector3.up*(Height(hit.target.kind)*.44f):Field.At(hit.pos);

        public void AfterTick(Battle b)
        {
            if(b.Stage==20)TickIce(b);
            foreach(var shot in b.Landings)ForestLanding(b,shot);
            foreach(var hit in b.Impacts)
            {
                if(hit.damage==0&&!hit.explosion)continue;
                var victim=hit.target;
                if(victim!=null&&!victim.InSight)continue;
                if(!hit.kill&&hit.source?.kind is Kind.Heli or Kind.AA or Kind.Hybrid)continue;
                if(!hit.kill&&hit.source?.kind==Kind.Rocket&&SalvoVisible(hit.source.id))continue;
                bool sea=victim!=null&&Rules.Sea(victim.kind);
                bool air=victim!=null&&Rules.Air(victim.kind);
                Vector3 anchor=Field.At(hit.pos)+Vector3.up*.16f;
                if(victim!=null)
                {
                    anchor=Anchor(b,victim)+Vector3.up*Flight(victim.kind);
                    actors.TryGetValue(victim.id,out var actor);
                    if(victim.kind==Kind.Infantry&&hit.kill)
                    {
                        bool shell=hit.explosion&&Rules.ExplosiveWeapon(hit.source?.kind??Kind.Count);
                        if(actor!=null)StartInfantryFall(actor,b.Time,victim.id+b.Ticks,hit.detonation||shell);
                        // The shock wave from a destroyed vehicle already has a
                        // blast. A bullet or a burn must not detonate a squad.
                        if(hit.detonation||!shell)continue;
                    }
                    if(air&&hit.kill)
                    {
                        // A fast-forward tick can spawn and shoot down an aircraft
                        // before its first render. Start at its last visible position.
                        if(actor==null)
                        {
                            actor=new Actor{kind=victim.kind,model=new UnitModel(victim.kind,victim.enemy,victim.level,paint,true)};
                            actor.T.SetParent(root,false);
                            actor.T.SetPositionAndRotation(anchor,Quaternion.Euler(0,victim.enemy?180:0,0));
                        }
                        int cell=b.CrashCell(victim);
                        var board=Stages.Get(b.Stage).board;
                        var landing=Field.At(StageHex.Center(cell));
                        landing.y=board[cell]==GroundType.Water?Landscape.StageWater:board.Height(cell);
                        StartAirCrash(actor,b.Time,victim.id+b.Ticks,landing);
                        continue;
                    }
                    if(actor!=null&&(actor.T.position-anchor).sqrMagnitude<6.25f)
                    {
                        anchor=actor.T.position;
                        if(hit.kill)BreakMachine(actor,b.Time,victim.id+b.Ticks);
                    }
                    anchor+=Vector3.up*(air?.06f:Height(victim.kind)*.44f);
                    if(victim.kind==Kind.Boss)anchor+=new Vector3(-1.63f,0,-1.01f+Mathf.Sin(b.Ticks)*.32f);
                }
                bool machineKill=hit.kill&&victim?.kind!=Kind.Infantry;
                float size=machineKill?.63f:hit.explosion?.43f:hit.damage>20?.32f:.157f;
                bool surface=!air&&hit.explosion&&hit.source!=null&&
                    (UnitModel.IsCannon(hit.source.kind)||Rules.Indirect(hit.source.kind)||IsMissile(hit.source.kind));
                float ground=GroundBelow(anchor,null);
                if(surface)sea=ground<0||sea;
                blasts.Add(new Blast{p=anchor,birth=b.Time,size=size,sea=sea,air=air,kill=machineKill,
                    surface=surface,snow=Snow,weapon=hit.source?.kind??Kind.Count,
                    bullet=!hit.kill&&hit.source?.kind==Kind.Infantry,target=victim?.kind??Kind.HQ,
                    incoming=hit.source==null?0:Mathf.Atan2(hit.source.pos.y-hit.pos.y,hit.pos.x-hit.source.pos.x),
                    power=hit.explosion&&hit.source?.spec.damage>=35?hit.damage:0,
                    destroyed=hit.kill&&victim!=null?victim.kind:Kind.Count,
                    groundY=sea?Landscape.StageWater:ground,
                    seed=b.Ticks*.63f+(victim?.id??0)*1.359f});
            }
        }
        // Keep collocated models distinct without offsetting range, vision or damage checks.
        static Vector3 FormationOffset(Battle b,FighterUnit unit,out float size)
        {
            size=1;
            if(unit.enemy)return Vector3.zero;
            int count=1,slot=0;
            float overlap=0;
            foreach(var other in b.Units)
            {
                if(other==unit||other.enemy||!other.alive||other.start!=unit.start||
                    Rules.Air(other.kind)!=Rules.Air(unit.kind))continue;
                float weight=Mathf.Clamp01(1-(unit.pos-other.pos).magnitude);
                if(weight<=0)continue;
                if(other.id<unit.id)slot++;
                count++;
                overlap=Mathf.Max(overlap,weight);
            }
            if(count==1)return Vector3.zero;
            size=Mathf.Lerp(1,count==2?.48f:.405f,overlap);
            return SlotOffset(count,slot)*overlap;
        }

        // Match shots, movement and selection to the same hex centers.
        static Vector3 Anchor(Battle b,FighterUnit u)=>Anchor(b,u,out _);
        static Vector3 Anchor(Battle b,FighterUnit u,out float size)
        {
            var p=Field.At(u.pos);
            if(!Rules.Air(u.kind))
            {
                var board=Stages.Get(b.Stage).board;
                p.y=u.nextCell<0?board.Height(u.originCell):
                    Mathf.Lerp(board.Height(u.originCell),board.Height(u.nextCell),u.hop);
            }
            if(u.kind==Kind.Boss)p+=new Vector3(.38f,0,.72f);
            if(u.kind==Kind.Heli)p.y+=.23f;
            if(Rules.Sea(u.kind)&&u.kind!=Kind.Boss)p.y-=.04f;
            return p+FormationOffset(b,u,out size);
        }
        public void Fight(Battle battle,FighterUnit inspect,StageAudio sound,float fraction,float bossAt,float aftermath)
        {
            playTime=battle.Time+fraction;
            subframe=Mathf.Clamp01(fraction*Battle.Hz);
            float dt=lastFrame<0?1:Mathf.Max(0,playTime-lastFrame);
            lastFrame=playTime;
            Weather(false,stage==20&&surgeAt>=0,aftermath);
            DrawStageFog(battle);
            DrawTracks();
            sound.Listener=Listener();
            BeginShake(aftermath>0?Time.unscaledDeltaTime:dt,sound.Listener);
            foreach(var u in battle.Units)
            {
                if(!u.Visible)continue;
                bool boss=u.kind==Kind.Boss,air=Rules.Air(u.kind),ship=Rules.Sea(u.kind);
                float idle=u.enemy?171:7;
                Vector3 p=Anchor(battle,u,out float formationScale);
                Vector3 travel=Field.At(u.pos+u.dir*.05f)-Field.At(u.pos);
                var sight=p+travel;
                var mark=u.VisibleTarget;
                if(mark!=null)
                {
                    sight=Anchor(battle,mark);
                    sight.y+=Flight(mark.kind)+Height(mark.kind)*.48f;
                    if(mark.kind==Kind.Boss)sight+=new Vector3(-1.65f,-.15f,-1.03f);
                    if(Rules.Air(mark.kind)&&dt<.32f&&actors.TryGetValue(mark.id,out var aircraft))
                        sight=aircraft.T.position+Vector3.up*.07f;
                }
                float turret=mark!=null?Heading(sight-p):u.moving?Heading(travel):idle;
                float yaw=boss?176:u.moving?Heading(travel):idle;
                if(u.moving)
                {
                    float speed=u.kind==Kind.Fighter?u.airspeed:u.spec.speed;
                    if(!air)speed*=u.nextCell<0?0:Battle.TravelScale*Stages.Get(stage).board.Speed(u.nextCell);
                    p+=travel*(fraction*20*speed);
                }
                if(u.kind==Kind.Fighter)
                {
                    // The flight solver owns both direction and position, even during lock-on.
                    yaw=turret=Heading(travel)+u.turnRate*fraction;
                    p.y+=(Field.Sea?.26f:0)+.18f*Mathf.Abs(u.turnRate/Battle.JetTurn);
                }
                float age=playTime-u.lastShotTick*.05f;
                float scale=u.kind switch{
                    Kind.Boss=>1.13f,Kind.Frigate or Kind.Escort=>.68f,Kind.Boat=>.84f,
                    Kind.Fighter=>1.12f,Kind.Heli=>.95f,Kind.Infantry=>1.2f,
                    Kind.Heavy=>1.16f,_=>1.04f
                };
                scale*=formationScale;
                if(boss&&playTime-bossAt<1.05f)
                {
                    float f=Mathf.Clamp01((playTime-bossAt)/1.05f);
                    for(int i=0;i<32;i++)
                    {
                        float t=Mathf.Clamp01(f*1.4f-i%5*.09f);
                        if(t<=0||t>=1)continue;
                        var d=new Vector3(Mathf.Cos(i*2.4f),0,Mathf.Sin(i*2.4f));
                        var q=p+d*(.82f+t*1.18f);
                        q.y+=(.34f+i%4*.09f)*4*t*(1-t);
                        pen.Ray(q,q+(d+Vector3.up*(1-2*t))*.22f,.085f*(1-t),Hex(0xD0F9FF,1-t));
                    }
                    p.y-=.78f*(1-Mathf.SmoothStep(0,1,f*1.43f));
                }
                var a=Draw(u.id,u.kind,u.enemy,boss?stage/10:u.level,p,u.moving,u.hold,yaw,
                    u.moving&&!air?(float?)null:turret,age,dt,scale,u,sight);
                if(u.kind==Kind.Heli)a.model.AimChinGun(sight,mark!=null);
                if(u.kind==Kind.AA&&mark!=null)a.model.AimFlak(sight);
                if(u.kind==Kind.Hybrid&&mark!=null)a.model.AimFlak(sight,age<.062f?180:dt*155);
                if(mark!=null&&UnitModel.HasDeckGun(u.kind))a.model.AimDeckGun(sight);
                if(boss&&stage==20)IceBattery(a,battle,bossAt);
                if(sound.MotionEnabled&&dt>0)
                    Hear(sound,a,u.id,u.moving,a.move,u.airspeed);
                if(air)Slipstream(a,u);
                Stroke(a,u,age+aftermath);
                float surpriseAge=playTime-u.ambushTick/(float)Battle.Hz;
                if(surpriseAge>=0&&surpriseAge<.42f)
                {
                    float pulse=surpriseAge/.42f;
                    pen.HexTile(p+Vector3.up*.052f,Hex(0xFFB32A,.24f*(1-pulse)),
                        Hex(0xFFE160,1-pulse),.046f,.72f+pulse*.62f);
                    if(mark!=null&&surpriseAge<.14f)
                        pen.Ray(a.model.Muzzle,sight,.046f,Hex(0xFFDD52,1-surpriseAge/.14f));
                }
                if(u==inspect)
                {
                    Range(u.pos,u.range,u.min,u.kind);
                    pen.Ring(p+Vector3.up*.036f,.54f,.04f,Gold);
                    if(mark!=null)pen.Line(a.T.position+Vector3.up*.18f,Anchor(battle,mark)+Vector3.up*.18f,.018f,Gold,true);
                }
            }
            if(battle.WarningTime>0)
            {
                // The impact point stays fixed once telegraphed. Small markers
                // identify threatened units even when aircraft fly above the ring.
                bool begin=lastWarning==0||battle.WarningTime>lastWarning;
                if(begin)warningAt=Field.At(battle.WarningPos);
                foreach(var u in battle.Units)
                {
                    if(u.enemy||!u.alive||StageHex.Distance(u.pos,battle.WarningPos)>1.2f)continue;
                    Vector3 ground=Position(u.id);ground.y=.075f;
                    if(begin&&u.pos==battle.WarningPos)warningAt=ground;
                    pen.Brackets(ground,Red,.44f);
                    if(Rules.Air(u.kind))
                    {
                        Vector3 above=Position(u.id);
                        pen.Line(ground,above,.022f,Hex(0xFF4038,.78f),true);
                        pen.Glow(above,.53f,Hex(0xFF471C,.34f));
                    }
                }
                warningAt.y=.073f;
                pen.Ring(warningAt,1.2f,.046f,Red,.18f+.13f*Mathf.Sin(playTime*23));
                pen.Ring(warningAt,1.2f*battle.WarningTime/1.5f,.035f,Red);
            }
            if(battle.Boss?.InSight==true)
            {
                if(stage==30)StormFx(battle,aftermath);
                if(stage==20)FortressFx(battle,aftermath);
            }
            lastWarning=battle.WarningTime;
            if(aftermath==0)
                foreach(var shot in battle.Shots)
                {
                    if(shot.ambush)continue;
                    if(shot.Visible)DrawShot(shot);
                    else
                    {
                        longShots.Remove(shot.id);
                    }
                }
            ended.Clear();
            foreach(var kv in muzzles)
            {
                bool live=false;
                foreach(var s in battle.Shots)if(s.id==kv.Key){live=true;break;}
                if(!live)ended.Add(kv.Key);
            }
            foreach(int id in ended)muzzles.Remove(id);
            ended.Clear();
            foreach(var pair in longShots)
            {
                float elapsed=playTime+aftermath-pair.Value.last;
                if(elapsed<=0)continue;
                float fade=elapsed/(pair.Value.rocket?SmokeLife:pair.Value.mortar?MortarFade:.29f);
                if(fade>=1)ended.Add(pair.Key);
                else Vapour(pair.Value,aftermath>0?pair.Value.progress:1,1-fade);
            }
            foreach(int id in ended)longShots.Remove(id);
            DrawSalvos(playTime+aftermath,null);
            DrawAirBursts(playTime+aftermath,null);
            DrawRifleRounds(playTime+aftermath,null);
            DrawAirCrashes(playTime+aftermath,null);
            for(int i=blasts.Count-1;i>=0;i--)
            {
                var e=blasts[i];float t=playTime+aftermath-e.birth;
                if(t>e.Lifetime){blasts.RemoveAt(i);continue;}
                if(!e.triggered&&t>=0)
                {
                    e.triggered=true;
                    blasts[i]=e;
                    // The three rendered rockets can land in different cells.
                    if(e.surface&&e.explosive&&e.weapon==Kind.Rocket&&!e.sea)
                    {
                        var (col,row)=Field.Pick(e.p,true);
                        int cell=StageHex.Index(col,row);
                        if(cell>=0&&Stages.Get(stage).board[cell]==GroundType.Forest)
                            StrikeTrees(e,cell,null,battle.PlayerVision());
                    }
                    if(t<.25f)BlastShake(e);
                }
                ImpactFx(e,t);
            }
            DrawForestFires(playTime+aftermath,null,battle.PlayerVision(),battle);
            DrawDebris(playTime+aftermath);
            FinishShake();
            Finish();
        }
        void Stroke(Actor a,FighterUnit u,float age)
        {
            var m=a.model;
            if(u.kind is Kind.Heli or Kind.AA or Kind.Hybrid or Kind.Rocket)return;
            if(UnitModel.HasDeckGun(u.kind))
            {
                if(age<0||age>=Discharge.Lifetime)return;
                bool fresh=a.shot!=u.lastShotTick;
                a.shot=u.lastShotTick;
                DrawDeckGun(a,age,fresh,null);
                return;
            }
            if(u.kind==Kind.Fighter)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 q=m.Body.TransformPoint(-.60f,0,.113f*side);
                    Vector3 jet=-m.Body.right*(.19f+.4f*a.move+Mathf.Sin(playTime*52)*.04f);
                    pen.Glow(q+jet*.35f,.215f,Hex(0x248BFF,.78f));
                    pen.Ray(q+jet*1.22f,q,.088f,Hex(0x0056FF,.74f));
                    pen.Ray(q+jet*.75f,q,.061f,Hex(0x28CEFF));
                }
            }
            if(UnitModel.IsCannon(u.kind)||u.kind==Kind.Mortar)
            {
                if(age>=Discharge.Lifetime)return;
                bool fresh=a.shot!=u.lastShotTick;
                a.shot=u.lastShotTick;
                if(fresh&&age<.12f)Recoil(u.kind,m.Muzzle,u.damage);
                DrawDischarge(a,age,fresh,null);
                return;
            }
            if(IsMissile(u.kind))
            {
                if(age>=Discharge.Lifetime)return;
                bool fresh=a.shot!=u.lastShotTick;
                a.shot=u.lastShotTick;
                DrawMissileLaunch(a,age,fresh,null);
                return;
            }
            if(u.kind==Kind.Infantry)
            {
                if(age<.62f&&a.shot!=u.lastShotTick)
                {
                    a.shot=u.lastShotTick;
                    RifleVolley(a,u.id,u.lastShotTick/(float)Battle.Hz);
                }
                return;
            }
            if(age>.62f)return;
            if(u.kind==Kind.Boss&&stage==20){IceSalute(m,age);return;}
            float size=u.kind==Kind.Boss?.41f:.18f;
            float t=age;
            Vector3 source=m.Muzzle;
            Vector3 dir=m.Bore(0);
            var lateral=Vector3.Cross(dir,Vector3.up).normalized;
            if(t<.158f)
            {
                float power=1-t/.158f;
                Vector3 tip=source+dir*size*.63f;
                pen.Pop(tip,size*(.17f+.72f*power),t*3);
                pen.Ray(tip+dir*size*2.1f*power,source,size*.39f,Hex(0xFF9D10,power));
                Illuminate(source,size*1.65f*power);
                pen.Glow(source,size*2,Hex(0xFFB522,.34f*power));
            }
            if(size<.21f)return;
            if(a.shot!=u.lastShotTick)
            {
                a.shot=u.lastShotTick;
                if(t<.12f)Recoil(u.kind,source,u.damage);
                a.exit=source;
                a.direction=dir;
            }
            for(int j=0;j<7;j++)
            {
                float f=t/.62f;
                var pos=a.exit+a.direction*(t*(j+1)*.247f)+Vector3.up*(t*.63f+Mathf.Sin(j*5)*.045f)
                    +lateral*(Mathf.Sin(j*7)*t*.52f);
                pen.Puff(pos,.046f+f*.152f,j+f,Hex(0xD5C7B3,.56f*(1-f)));
            }
        }
        void DrawShot(Shot s)
        {
            bool fresh=!muzzles.TryGetValue(s.id,out var p);
            if(fresh)
                muzzles[s.id]=p=actors.TryGetValue(s.source.id,out var src)?src.model.Muzzle:Field.At(s.origin)+Vector3.up*.24f;
            bool missile=IsMissile(s.source.kind);
            Vector3 target=Field.At(s.dest)+Vector3.up*.23f;
            bool mortar=s.source.kind==Kind.Mortar;
            if(mortar)
                target.y=GroundBelow(target,null)+.12f;
            else if(s.target!=null && actors.TryGetValue(s.target.id,out var a) && (!s.arc||Rules.Sea(a.kind)))
            {
                target=a.T.position+Vector3.up*(Height(a.kind)*.5f);
                if(a.kind==Kind.Boss)target+=new Vector3(-1.68f,-.14f,-1.03f);
            }
            float elapsed=playTime-s.fired/(float)Battle.Hz;
            if(s.source.kind is Kind.Heli or Kind.Fighter or Kind.AA or Kind.Hybrid)
            {
                if(fresh&&actors.TryGetValue(s.source.id,out var shooter))
                    StartAirBurst(shooter,s.source.id,s.source.kind is Kind.AA or Kind.Hybrid?s.fired/(float)Battle.Hz:playTime,
                        target,s.target?.id??0,s.target?.kind??Kind.HQ,false,s.source.enemy);
                if(s.source.kind!=Kind.Fighter)return;
            }
            if(s.source.kind==Kind.Rocket)
            {
                if(fresh)
                {
                    var point=Field.At(s.dest);
                    point.y=GroundBelow(point,null)+.12f;
                    QueueSalvo(s.source.id,s.fired/(float)Battle.Hz,point,s.target?.kind??Kind.HQ,s.source.damage,s);
                }
                return;
            }
            var trace=new Trail{start=p,goal=target,weapon=s.source.kind,rocket=missile,deck=UnitModel.HasDeckGun(s.source.kind),
                mortar=mortar,loft=mortar?MortarLift(target-p):s.arc?1.69f:missile?.58f:0,last=playTime};
            float remaining=(s.dest-s.pos).magnitude;
            float next=(s.source.kind==Kind.Frigate?8:12)/(float)Battle.Hz;
            float sub=subframe;
            float progress=s.arc?Mathf.Clamp01(elapsed/.8f):
                Mathf.Clamp01(s.progress+(1-s.progress)*Mathf.Clamp01(sub)*Mathf.Min(1,next/Mathf.Max(.001f,remaining)));
            Vector3 tip=trace.At(progress);
            if(UnitModel.IsHeavyCannon(trace.weapon))
            {
                trace.progress=progress;
                longShots[s.id]=trace;
                HeavyShell(trace,progress,1,false);
                return;
            }
            if(missile||s.arc)
            {
                trace.progress=progress;
                longShots[s.id]=trace;
                Vapour(trace,progress,1);
            }
            Vector3 tail=trace.At(Mathf.Max(0,progress-.68f/Mathf.Max(.5f,Vector3.Distance(target,p))));
            if(mortar)MortarShell(trace,progress,false);
            else if(missile)
            {
                MissileMotor(trace,progress,elapsed,false);
            }
            else if(s.source.kind==Kind.Infantry)BulletStreak(p,tip,s.source.enemy,false);
            else
            {
                bool flak=s.source.kind==Kind.Escort;
                int tint=flak?0x24E6FF:s.source.enemy?0xFF5014:0xFFAA09;
                float width=s.source.kind==Kind.Boss&&stage==20?.099f:s.arc?.064f:.047f;
                if(s.source.kind==Kind.Boss&&stage==20)
                {
                    tint=0x38E9FF;
                    pen.Glow(tip,.39f,Hex(0x17BFFF,.76f));
                    pen.Burst(tip,.126f,Hex(0xD6FFFF),5,elapsed*11);
                }
                pen.Line(tail,tip,width*2.48f,Hex(tint,.22f),true);
                pen.Ray(tail,tip,width,Hex(tint));
                pen.Glow(tip,width*3.5f,Hex(tint,.77f));
                pen.Burst(tip,.032f,White,6,0,.78f);
            }
        }
        void Vapour(Trail trail,float progress,float visibility)
        {
            if(UnitModel.IsHeavyCannon(trail.weapon)){HeavyShell(trail,progress,visibility,false);return;}
            if(trail.rocket){MissileSmoke(trail,progress,visibility,false);return;}
            if(trail.mortar){MortarTrail(trail,progress,visibility,false);return;}
            const int steps=38;
            int count=Mathf.Max(1,Mathf.CeilToInt(steps*progress));
            Vector3 prev=trail.start;
            for(int i=1;i<=count;i++)
            {
                float t=Mathf.Min(progress,i/(float)steps);
                float intensity=visibility*Mathf.Clamp01(.53f+t*.67f);
                Vector3 q=trail.At(t);
                pen.Line(prev,q,.064f,Hex(0xFF8413,.44f*intensity),true);
                pen.Line(prev,q,.032f,Hex(0xFFCA55,intensity),true);
                pen.Line(prev,q,.016f,Hex(0xFFF9DC,intensity),true);
                prev=q;
            }
        }
    }
}
