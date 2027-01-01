using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class WarView
    {
        readonly Vector4[] flashes=new Vector4[4];
        int flashCount;
        Vector3 effectRight,effectForward;
        WarCombat recon;
        WarRun reconRun;
        int formation;
        float subFrame;
        int priorTick;
        bool wideBattle;
        public bool Defending;
        public int SelectedSlot=-1;

        // Sample jet exhaust by distance so turning aircraft trace a curved path
        // even while the practice time multiplier changes. Circular buffers are
        // reused across frames; gaps or a new battle reset the emitter.
        sealed class Slipstream
        {
            public const int Count=22;
            public readonly Vector3[] Centre=new Vector3[Count],Side=new Vector3[Count];
            public int Head,Valid,Frame;
        }
        readonly System.Collections.Generic.Dictionary<int,Slipstream> trails=new();

        void JetTrail(int id,Transform t,float scale,float half)
        {
            if(!trails.TryGetValue(id,out var history))trails.Add(id,history=new Slipstream());
            var origin=t.TransformPoint(-.415f,0,0);
            var wing=t.forward*(half*scale);
            int previous=history.Head;
            var distance=Vector3.Distance(history.Centre[previous],origin);
            float spacing=2.32f*scale/Slipstream.Count;
            var straight=t.right*spacing;
            if(history.Frame!=iteration-1||distance>scale*1.2f)history.Valid=0;
            history.Frame=iteration;
            if(history.Valid==0||distance>=spacing)
            {
                int count=history.Valid==0?1:Min(5,Max(1,RoundToInt(distance/spacing)));
                for(int j=1;j<=count;j++)
                {
                    float f=(float)j/count;
                    history.Head=(history.Head+1)%Slipstream.Count;
                    history.Centre[history.Head]=Vector3.Lerp(history.Centre[previous],origin,f);
                    history.Side[history.Head]=Vector3.Lerp(history.Side[previous],wing,f);
                    history.Valid=Min(history.Valid+1,Slipstream.Count);
                }
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                var near=origin+wing*sign;
                pen.Glow(near,.178f,Hex(0x96efff,.89f));
                for(int j=0;j<Slipstream.Count;j++)
                {
                    int current=(history.Head+Slipstream.Count-j)%Slipstream.Count;
                    float f=j/(float)Slipstream.Count;
                    var far=j<history.Valid?history.Centre[current]+history.Side[current]*sign:
                        near-straight;
                    pen.Line(near,far,.13f+f*.06f,Hex(0x93dfff,.32f*(1-f)),true);
                    pen.Line(near,far,.065f+f*.063f,Hex(0xf3ffff,.96f*(1-f)),true);
                    if(j%2==1)pen.BattleCloud(far,.046f+f*.074f,j,Hex(0xd3f6ff,.51f*(1-f)));
                    near=far;
                }
            }
        }

        static float UnitHeight(int k)=>k switch
        {
            3 or 4 or 12 or 13=>-.19f,
            5 or 6 or 7=>1.858f,
            14 or 15=>1.368f,
            _=>.056f
        };
        float UnitScale(int kind)
        {
            float scale=kind switch
            {
                0 or 8 or 9=>1.32f,3=>2.23f,4=>1.45f,6 or 7=>1.24f,
                12=>1.23f,13=>1.59f,14=>1.37f,5=>1.62f,11=>1.39f,_=>1.235f
            };
            if(mode==3)return kind switch{0 or 8 or 9=>scale*1.135f,1 or 2 or 11=>scale*1.24f,3=>scale*1.14f,_=>scale};
            if(mode!=2)return kind is 1 or 2 or 11?scale*1.13f:scale;
            if(WarData.Domain(kind)==1)return scale*.84f;
            if(raid)return scale*.86f;
            return WarData.Domain(kind)==0?scale*1.06f:scale*.89f;
        }
        Piece Unit(int id,int k,bool enemy,Vector3 position,float heading,float scale,float move=0,
                   float timeFromShot=100,float aim=0,bool hold=false,int level=1,
                   StageAudio motion=null,float flightSpeed=0,Vector3 mapLift=default)
        {
            var actor=ObjectAt(id,k,false,level,enemy?1:0);
            int domain=k<0?0:WarData.Domain(k);
            if(domain==1)position.y+=.036f*Sin(elapsed*1.67f+id);
            else if(domain==2)position.y+=.075f*Sin(elapsed*1.771f+id*1.91f);
            var t=actor.T;
            bool first=!actor.Placed;
            float speed=first?1:1-Exp(-21*dt);
            float steering=first?0:DeltaAngle(actor.Yaw,heading);
            float previousDistance=actor.Distance,previousAim=actor.Aim;
            actor.Yaw=first?heading:LerpAngle(actor.Yaw,heading,speed);
            actor.Aim=first?aim:LerpAngle(actor.Aim,aim,speed);
            // Map icons shift towards the camera on zoom, even when the
            // march hasn't advanced. Don't count that shift as a footstep.
            if(!first&&move>0&&(mode!=1||actor.Scale==scale))
            {
                var previous=t.position;
                if(mode==3&&(position-previous).sqrMagnitude<1.441f)
                    position=Vector3.Lerp(previous,position,speed);
                float step=Vector3.Distance(previous,position)/scale;
                actor.Distance+=Min(step,.25f);
            }
            actor.Placed=true;
            var rot=Quaternion.Euler(0,actor.Yaw,0);
            if(domain==1)rot*=Quaternion.Euler(2.461f*Sin(id+elapsed*2),0,1.722f*Cos(id+elapsed*2.31f));
            t.SetPositionAndRotation(position,rot);
            if(actor.Scale!=scale){t.localScale=Vector3.one*scale;actor.Scale=scale;}
            float bank=Clamp(steering*.054f,-1,1);
            if(k>=0&&motion!=null&&motion.MotionEnabled)
            {
                var kind=UnitSounds[k];
                if(kind==Kind.Infantry)
                {
                    if(move>0)motion.Listener.Footsteps(motion,actor.Model,position-mapLift,previousDistance,actor.Distance);
                }
                else
                {
                    float rate=first||dt<=0?0:DeltaAngle(previousAim,actor.Aim)/dt;
                    // Track the rendered hull through a pivot turn. The turret
                    // has a separate servo and can turn while the chassis rests.
                    float turn=domain==0&&dt>0?Clamp01(Abs(steering)*speed/(dt*180)):0;
                    float throttle=Max(move,.64f*turn);
                    if(throttle>.01f||Abs(rate)>6||domain==2&&mode==3)
                        motion.Listener.Vehicle(motion,kind,id,position-mapLift,t.right,throttle,rate,bank,flightSpeed);
                }
            }
            if(actor.Model!=null)
            {
                var model=actor.Model;
                if(mode==3)
                {
                    // Project each soldier, not the width of the entire squad.
                    // The same hysteresis as campaign LOD keeps zoom transitions stable.
                    float diameter=k switch{0 or 8 or 9=>.44f,3 or 12 or 13=>1.88f,5 or 15=>1.31f,14=>.85f,_=>1.06f};
                    model.SelectDetail(battleProjection.Level(position,diameter*scale,model.DetailTier));
                }
                else model.SelectDetail(pixels*scale>34f?0:pixels*scale>20?1:2);
                float elevation=k switch{1 or 11=>mode==2?5.6f:3.8f,2=>mode==2?-9:0,_=>0};
                model.Pose(elapsed+id*.526f,move,actor.Aim,hold,actor.Distance,bank,
                    bank,elevation,timeFromShot<.65f?1:0,timeFromShot,
                    UnitModel.Kick(timeFromShot,.364f,Source(k)));
            }
            if(domain==1)
            {
                if(mode==3&&!pen.VisibleEffect(position,scale*3))return actor;
                var fore=rot*Vector3.right;var across=rot*Vector3.forward;
                float beam=scale*(k==4?.301f:.232f);
                float length=scale*(k==12?.716f:.958f);
                var centre=position+Vector3.up*.061f;
                for(int j=0;j<36;j+=wideBattle?2:1)
                {
                    float a=(j+elapsed*.583f)*PI/18;
                    var p=centre+fore*(length*Cos(a))+across*(beam*Sin(a)*(1.13f+.09f*Sin(j+elapsed*4)));
                    pen.Wisp(p-fore*(.24f*scale),p,.062f,Hex(0x81eaff,.72f));
                    if(j%3!=0)pen.Wisp(p-fore*(.18f*scale),p+Vector3.up*.035f,.033f,Hex(0xeeffff,.98f));
                }
                if(move>.05f)
                    for(int i=-1;i<=1;i+=2)
                    {
                        var bow=centre+fore*length*.71f;
                        var stern=centre-fore*length*2.31f+i*across*beam*3.1f;
                        pen.Wisp(stern,bow,.177f,Hex(0x80ebff,.73f));
                        for(int j=0;j<12;j+=wideBattle?2:1)
                        {
                            float f=Repeat(j/12f+elapsed*.52f,1);
                            var foam=Vector3.Lerp(bow,stern,f)+across*(.08f*Sin(j*24+elapsed*4));
                            pen.Wisp(foam-fore*.43f,foam,.068f,Hex(0xfaffff,.97f*(1-f)));
                        }
                    }
            }
            else if(domain==2)
            {
                if(mode==3&&(k is 5 or 6 or 7)&&move>.1f)
                    JetTrail(id,t,scale,k==5?.164f:.412f);
                else if(k is 5 or 6 or 7 && move>.1f)
                {
                    for(int s=-1;s<=1;s+=2)
                    {
                        var trail=t.TransformPoint(-.415f,0,s*(k==5?.164f:.412f));
                        var end=trail-t.right*scale*2.45f;
                        pen.Wisp(end,trail,.086f,Hex(0xacddff,.57f));
                        pen.Wisp(end,trail,.046f,Hex(0xeeffff,.94f));
                        for(int j=0;j<11;j++)
                        {
                            float f=Repeat(elapsed*1.4f+j/11f,1);
                            var vapour=Vector3.Lerp(trail,end,f)+t.forward*.067f*Sin(j*18+elapsed*2)*f;
                            pen.Puff(vapour,.035f+f*.07f,j,Hex(0xe5f9ff,.69f*(1-f)));
                        }
                        pen.Glow(trail,.178f,Hex(0x96efff,.89f));
                    }
                }
            }
            else
            {
                if(mode==3&&!pen.VisibleEffect(position,2.36f))return actor;
                var foot=position+Vector3.up*.021f;
                pen.BattleShadow(foot,.442f*scale);
                if(mode==3&&move>.21f)
                {
                    bool footSoldier=k is 0 or 8 or 9;
                    var fore=rot*Vector3.right;var across=rot*Vector3.forward;
                    for(int j=0;j<6;j+=wideBattle?2:1)
                    {
                        float f=Repeat(elapsed*1.13f+j/6f,1);
                        float side=(wideBattle?j/2:j)%2==0?-.215f:.215f;
                        var q=foot-fore*(.311f+f*(footSoldier?.835f:1.33f))+across*side;
                        pen.BattleCloud(q+Vector3.up*(.319f*f),(.091f+f*.216f)*(footSoldier?.68f:1),j,Hex(0xffdda4,.85f*(1-f)));
                    }
                }
            }
            return actor;
        }

        WarCombat Preview(WarRun r)
        {
            int stamp=0;
            foreach(var u in r.Squad) stamp=unchecked(stamp*673+u.Id*23+u.Slot*103+u.Order);
            if(reconRun!=r||stamp!=formation||recon==null)
            {
                reconRun=r;formation=stamp;
                recon=WarCombat.Start(r.Encounter?new WarRun{Mission=14,Squad=r.Squad,X=r.X,Y=r.Y}:r,r.Defenses,r.Guards);
            }
            return recon;
        }

        void RidgeLines(WarCombat battle)
        {
            if(battle.FieldCell==0)return;
            var tint=Hex(0xffcf76,.81f);
            int first=battle.Raid?0:4,last=battle.Raid?23:19;
            for(int y=first;y<=last;y++)
            for(int x=0;x<24;x++)
            {
                bool high=battle.HillAt(x,y);
                if(x>0&&high!=battle.HillAt(x-1,y))
                    pen.Line(At(x-.5f,y-.5f,.11f),At(x-.5f,y+.5f,.11f),.052f,tint,true);
                if(y>first&&high!=battle.HillAt(x,y-1))
                    pen.Line(At(x-.5f,y-.5f,.11f),At(x+.5f,y-.5f,.11f),.052f,tint,true);
            }
        }

        static readonly Kind[] UnitSounds={Kind.Infantry,Kind.Tank,Kind.Artillery,Kind.Frigate,Kind.Boat,Kind.Fighter,Kind.Fighter,Kind.Fighter,
            Kind.Infantry,Kind.Infantry,Kind.Raider,Kind.Heavy,Kind.Boat,Kind.Escort,Kind.Drone,Kind.Heli};
        static Kind WeaponSound(WarActor a)=>a.Kind>=0?UnitSounds[a.Kind]:a.Building switch
        {
            14=>Kind.Mortar,15=>Kind.AA,16=>Kind.Artillery,_=>Kind.Tank
        };

        static Vector3 UnitCenter(Piece unit,int domain)=>
            unit.T.position+Vector3.up*(domain==2?0:domain==1?.47f:.322f);

        // Pick at the rendered position, including flight height and smoothing.
        // Resolve the nearest model before checking ownership so clicking an
        // enemy in a crowd cannot trigger a nearby friendly crew.
        internal int SelectCombatUnit(WarRun run,int seat,Vector2 pixel)
        {
            if(mode!=3||run?.Battle is not {Done:false} battle)return -1;
            WarActor hit=null;
            float best=float.MaxValue;
            float screenScale=Min(cam.pixelWidth/1600f,cam.pixelHeight/900f);
            foreach(var actor in battle.Actors)
            {
                if(!actor.Alive||actor.Kind<0||!pieces.TryGetValue(3000+actor.Id,out var piece))continue;
                Vector2 center=cam.WorldToScreenPoint(UnitCenter(piece,actor.Domain));
                float radius=Clamp(piece.Scale*(actor.Domain==1?.6f:.43f)*pixels,20,105)*screenScale;
                float dist=(pixel-center).sqrMagnitude;
                if(dist>=best||dist>radius*radius)continue;
                best=dist;hit=actor;
            }
            if(hit==null||hit.Cover||hit.NpcRelief)return -1;
            if(hit.Support!=0)
            {
                if(hit.Support!=seat+1)return -1;
            }
            else if(hit.Enemy!=Defending||!run.Squad.Exists(u=>u.Id==hit.UnitId))return -1;
            pieces[3000+hit.Id].SelectedUntil=elapsed+1.4f;
            return hit.Kind;
        }

        void Action(WarRun r,StageAudio sound,int lastTick)
        {
            var battle=mode==2?Preview(r):r.Battle;
            if(battle==null)return;
            bool hear=sound!=null&&battle.Ticks>lastTick;
            if(priorTick!=battle.Ticks)subFrame=0;
            else subFrame=Min(.049f,subFrame+dt);
            priorTick=battle.Ticks;
            flashCount=0;
            pen.BeginBattleEffects(cam);
            RidgeLines(battle);
            effectRight=shot*Vector3.right;effectForward=shot*Vector3.forward;
            if(mode==2)
            {
                Formation(r);
                if(!raid)
                {
                    Structure(930,0,1,0,At(.038f,6.578f),-28,.544f);
                }
            }
            if(WarCombat.Occupation(battle.Mission))
            {
                CaptureFlag(At(battle.GoalX,battle.GoalY,.149f),battle.Capture);
            }
            foreach(var a in battle.Actors)
            {
                int key=3000+a.Id;
                if(a.DiedTick>=0)
                {
                    if(hear&&!a.Cover&&a.DiedTick>lastTick)
                    {
                        var origin=At(a.X,a.Y,UnitHeight(a.Kind));
                        var weapon=WeaponSound(a);
                        if(a.LastShot>lastTick)sound.Fire(weapon,a.Id,origin);
                        // War wrecks explode immediately. There is no later crash callback.
                        if(a.Domain==2)sound.AircraftImpact(origin,false);
                        else sound.Hit(weapon,origin,true,true,a.Id);
                    }
                    Wreck(a,(battle.Ticks-a.DiedTick)*.05f+subFrame);continue;
                }
                if(!a.Active&&mode!=2)continue;
                float fired=(battle.Ticks-a.LastShot)*.05f+subFrame;
                float hit=(battle.Ticks-a.LastHit)*.05f+subFrame;
                var p=At(a.X,a.Y);
                if(mode==2&&!a.Enemy&&a.Slot>=0)p=StagingPoint(a.Slot,raid);
                if(mode!=2&&a.Ambushing&&a.Enemy==Defending)
                    pen.Ring(p+Vector3.up*.1f,.58f,.055f,Hex(0x65ff94),.12f,24);
                if(a.AmbushTick>0&&battle.Ticks-a.AmbushTick<WarCombat.Hz)
                {
                    float t=(battle.Ticks-a.AmbushTick)/(float)WarCombat.Hz;
                    pen.Ring(p+Vector3.up*.1f,.56f+t*.83f,.09f,Hex(0xffba38,1-t),0,24);
                }
                bool structure=a.Building>=0;
                float heading=Atan2(a.DirY,a.DirX)*Rad2Deg;
                if(mode==2&&!a.Enemy&&a.Slot>=0)
                    heading=(raid&&a.Domain==0?-90:0)+(a.Domain==1?10f:a.Domain==2?-4f:5f);
                float desired=heading;
                if(a.Target>0&&a.Target<=battle.Actors.Count)
                {
                    var goal=battle.Actors[a.Target-1];
                    desired=Atan2(goal.Y-a.Y,goal.X-a.X)*Rad2Deg;
                }
                Vector3 impact,barrel;
                if(structure)
                {
                    int kind=a.Building;
                    float yaw=kind>=13?desired-90:0;
                    if(kind<13&&battle.Raid)
                        foreach(var b in r.Defenses)
                            if(b.Kind==kind&&b.X==RoundToInt(a.X-(a.Width-1)*.5f)&&b.Y==RoundToInt(a.Y-(a.Height-1)*.5f))
                            {yaw=b.Rotation*90;break;}
                    float size=!raid&&a.Building==0?.845f:!raid&&a.Width==1?.693f:1;
                    var building=Structure(key,kind,a.Level,a.Cover?3:a.Enemy!=Defending?1:0,p,yaw,size);
                    if(!a.Powered)pen.Brackets(p+Vector3.up*.17f,Salmon,.906f);
                    impact=p+Vector3.up*.657f;
                    barrel=building.T.TransformPoint(0,kind==14?1.639f:kind==15?1.544f:1.024f,kind==14?-.691f:kind==16?-1.42f:-1.127f);
                }
                else
                {
                    float height=mode==2&&a.Domain==2&&!a.Enemy?StagingAltitude(raid):UnitHeight(a.Kind);
                    var unit=Unit(key,a.Kind,a.Enemy!=Defending,p+Vector3.up*height,heading,UnitScale(a.Kind),
                        a.Moving?1:0,fired,a.Domain==2?0:DeltaAngle(heading,desired),a.Order==1,a.XP>=10?3:a.XP>=3?2:1,
                        battle.Done||a.Cover?null:sound,a.Speed);
                    impact=UnitCenter(unit,a.Domain);
                    barrel=fired<.6f&&unit.Model!=null?unit.Model.AutocannonTip:impact;
                    if(a.Objective)pen.Ring(p+Vector3.up*.169f,.871f,.062f,Amber,.167f);
                    if(unit.SelectedUntil>elapsed)
                        pen.Ring(unit.T.position+Vector3.up*(a.Domain==1?.29f:.06f),unit.Scale*.64f,.056f,
                            Hex(0x65ff94,Clamp01((unit.SelectedUntil-elapsed)*4)),.1f,32);
                }

                bool rifle=a.Kind is 0 or 8;
                if(hear&&!a.Cover)
                {
                    if(a.LastShot>lastTick)sound.Fire(WeaponSound(a),a.Id,barrel);
                    if(a.LastHit>lastTick)sound.Hit(WeaponSound(a),impact,false,false,a.Id);
                }
                if(fired<.6f)Muzzle(a,barrel,desired,fired,rifle);
                if(hit<.54f)Impact(impact,hit,a.Id,structure?.7f:rifle?.35f:.55f);
                if(a.Hp<a.MaxHp*.48f&&a.Domain!=2&&!rifle)
                    Smoke(impact,structure?.88f:.59f,a.Id,a.Hp<a.MaxHp*.26f);
            }
            foreach(var shot in battle.Shots)Projectile(battle,shot);
            if(flashCount!=0)
            {
                for(int i=flashCount;i<4;i++)flashes[i]=Vector4.zero;
                Shader.SetGlobalFloat("_CoastLit",1);
                Shader.SetGlobalVectorArray("_CoastFlashes",flashes);
            }
        }

        void CaptureFlag(Vector3 p,int progress)
        {
            float phase=Repeat(elapsed*.74f,1);
            float radius=raid?1.23f:1.6f;
            pen.Ring(p,radius+.16f,.24f,Hex(0x00d9ff,.29f),.19f,56);
            pen.Ring(p,radius,.066f,Hex(0x76fff7),.13f,56);
            pen.Ring(p,radius+.46f*phase,.039f,Hex(0x44faff,.76f*(1-phase)),0,56);
            for(int j=0;j<24;j++)
            {
                float angle=PI*j/12;
                var d=new Vector3(Cos(angle),0,Sin(angle));
                pen.Line(p+d*(radius-.19f),p+d*(radius-.085f),.078f,
                    progress*24>j*100?Amber:Hex(0xb8ffff,.89f));
            }
            var top=p+Vector3.up*(raid?1.87f:2.28f);
            pen.Line(p,top,.077f,Hex(0x343653),true);
            pen.Line(p+effectRight*.016f,top+effectRight*.016f,.032f,White,true);
            pen.Puff(top,.084f,2,Amber);
            var mast=top-Vector3.up*.388f;
            var last=mast;
            bool blue=(progress>=100)!=Defending;
            for(int j=1;j<=8;j++)
            {
                float wave=j*.94f-elapsed*4;
                var end=mast+effectRight*(.128f*j)+Vector3.up*(.064f*Sin(wave)-j*.009f);
                pen.BattleCloth(last,end,.308f,blue?Hex(Cos(wave)>.25f?0x275ee4:0x123fa7):
                    Hex(Cos(wave)>.25f?0xf62920:0xbc0b22));
                last=end;
            }
            pen.Burst(mast+effectRight*.457f-Vector3.up*.034f,.229f,White,5,PI*.5f,.4f);
        }

        void Muzzle(WarActor a,Vector3 origin,float heading,float age,bool rifle)
        {
            if(!pen.VisibleEffect(origin,2.58f))return;
            bool naval=a.Domain==1;
            bool mortar=a.Kind==2||a.Building==14;
            var aim=Quaternion.Euler(0,heading,0)*Vector3.right;
            if(mortar||naval)aim=(aim+Vector3.up*(mortar?.78f:.26f)).normalized;
            float size=rifle?.256f:mortar?.665f:naval?.724f:a.Domain==2?.366f:.547f;
            float life=1-age/(rifle?.16f:.25f);
            if(life>0)
            {
                var tip=origin+aim*size*.3f;
                float r=size*Sqrt(life);
                pen.Glow(tip,r*2.48f,Hex(0xff7500,.9f));
                pen.BattleBurst(tip,r*1.1f,Hex(0xff8700),7,heading*.26f,.33f);
                pen.BattleBurst(tip,r*.83f,Hex(0xffdf31),7,heading*.26f,.4f);
                pen.BattleBurst(tip,r*.61f,Hex(0xfffdeb),6,heading*.26f,.41f);
                pen.Ray(tip+aim*r*1.35f,origin,r*.241f,Hex(0xffb600));
                Flash(origin,r*2.57f);
            }
            if(rifle||a.Domain==2)return;
            for(int j=0;j<4;j+=wideBattle?2:1)
            {
                float t=age/.6f-j*.089f;
                if(t<0)continue;
                var q=origin+aim*((.47f+t*.71f)*size)
                    +Vector3.up*(t*t*.56f)+effectRight*(.17f*Sin(j*13)*t);
                pen.BattleCloud(q,(.18f+.34f*t)*size,j+t,Hex(0xe2d1bc,.75f*(1-t)));
            }
        }
        void Impact(Vector3 p,float age,int id,float size)
        {
            if(!pen.VisibleEffect(p,2.8f))return;
            float t=age/.54f,fade=1-t;
            for(int j=0;j<3;j++)
            {
                var q=p+effectRight*(Sin(j*7.5f+id)*.33f*size)+Vector3.up*(age*(.66f+.35f*j));
                pen.BattleCloud(q,size*(.24f+t*.43f),t+j,Hex(j==1?0x443446:0x76645f,.81f*fade));
            }
            if(t<.64f)
            {
                float flash=1-t/.64f;
                Explosion(p,size*flash,age+id);
                Flash(p,size*flash*2.52f);
            }
            for(int j=0;j<(wideBattle?5:8);j++)
            {
                float angle=(j*2.4f+id*.43f);
                var d=new Vector3(Cos(angle),.42f+.46f*(j%4),Sin(angle))*size;
                var tip=p+(d-Vector3.up*(.86f*t))*t*1.82f;
                pen.Ray(tip-d*(.25f*fade),tip,.034f*fade,Hex(0xff9a02,fade));
                if(j%3==0)pen.Chip(tip,.047f*fade,angle+t*4,Hex(0x443542,fade));
            }
        }

        void Formation(WarRun r)
        {
            float pitch=raid?1:DeployPitch;
            foreach(var u in r.Squad)
            {
                if(u.Slot<0||u.Slot!=SelectedSlot)continue;
                var at=StagingPoint(u.Slot,raid)+Vector3.up*.15f;
                float range=WarCombat.Range(u.Kind);
                if(range>0)
                {
                    pen.Ring(at,range,.102f,Hex(0x00dfed,.23f),.055f,80);
                    pen.Ring(at,range,.041f,Hex(0x41fff9,.83f),0,80);
                }
                if(WarCombat.MinRange(u.Kind)>0)pen.Ring(at,WarCombat.MinRange(u.Kind),.023f,Amber,.12f,40);
                break;
            }
            var origin=StagingPoint(0,raid)+Vector3.up*.103f;
            // Both formations occupy the same four rows. Draw each shared line once.
            var corner=origin-Vector3.right*(.5f*pitch)+Vector3.forward*((raid?3.5f:.5f)*pitch);
            for(int i=0;i<=4;i++)
            {
                var start=corner+Vector3.right*(i*pitch);
                var other=corner-Vector3.forward*(i*pitch);
                float weight=i==0||i==4?.053f:.036f;
                var edge=Hex(0x5ffffb);
                var glow=Hex(0x00efff,.25f);
                pen.Line(start,start-Vector3.forward*(pitch*4),weight*3,glow);
                pen.Line(other,other+Vector3.right*(pitch*4),weight*3,glow);
                pen.Line(start,start-Vector3.forward*(pitch*4),weight,edge);
                pen.Line(other,other+Vector3.right*(pitch*4),weight,edge);
            }
            for(int i=0;i<24;i++)
            {
                var point=StagingPoint(i,raid)+Vector3.up*.103f;
                bool occupied=false;
                foreach(var u in r.Squad)if(u.Slot==i){occupied=true;break;}
                if(i<16)
                {
                    pen.Tile(point,pitch*.97f,pitch*.97f,Hex(0x03f7ea,occupied?.166f:.078f));
                    if(i==SelectedSlot)
                    {
                        pen.Tile(point,pitch*.96f,pitch*.96f,Hex(0xffdb27,.13f));
                        for(int sx=-1;sx<=1;sx+=2)for(int sy=-1;sy<=1;sy+=2)
                        {
                            var px=Vector3.right*(sx*pitch);
                            var py=Vector3.forward*(sy*pitch);
                            var tip=point+(px+py)*(.425f+.015f*Sin(elapsed*6));
                            var stroke=Hex(0x563000,.89f);
                            pen.Line(tip-.17f*px,tip+.03f*px,.106f,stroke);
                            pen.Line(tip-.17f*py,tip+.03f*py,.106f,stroke);
                            pen.Line(tip-.153f*px,tip+.018f*px,.068f,Amber);
                            pen.Line(tip-.153f*py,tip+.018f*py,.068f,Amber);
                        }
                    }
                }
                else
                {
                    // Air units are picked at their flying height. Draw their
                    // empty placement rings there too, directly above the pad.
                    var anchor=i>=20?StagingPoint(i,raid)+Vector3.up*StagingAltitude(raid):point;
                    pen.Ring(anchor,.54f,.031f,occupied?Amber:Hex(0x8cfbf8,.77f),.086f,36);
                    if(i>=20)
                    {
                        pen.Line(point,anchor,.021f,raid?Hex(0x5cfbff,.36f):Aqua,true);
                        pen.Ring(point,.129f,.022f,Aqua,.068f,12);
                    }
                }
            }
        }
        void Flash(Vector3 p,float intensity)
        {
            int index=flashCount;
            if(index==flashes.Length)
            {
                index=0;
                for(int i=1;i<flashes.Length;i++)if(flashes[i].w<flashes[index].w)index=i;
                if(flashes[index].w>=intensity)return;
            }
            else flashCount++;
            flashes[index]=new Vector4(p.x,p.y,p.z,intensity);
        }
        void Projectile(WarCombat battle,WarProjectile shot)
        {
            if(shot.Source<=0||shot.Target<=0||shot.Source>battle.Actors.Count||shot.Target>battle.Actors.Count)return;
            var a=battle.Actors[shot.Source-1];
            var b=battle.Actors[shot.Target-1];
            var from=At(shot.FromX,shot.FromY,a.Building>=0?.97f:UnitHeight(a.Kind)+.291f);
            var to=At(shot.ToX,shot.ToY,b.Building>=0?.637f:UnitHeight(b.Kind)+.238f);
            float progress=Clamp01((battle.Ticks-shot.StartTick+subFrame*20)/Max(1,shot.EndTick-shot.StartTick));
            if(pieces.TryGetValue(3000+a.Id,out var model)&&model.Model!=null)
            {
                // Keep the departure point stationary when the aircraft banks away.
                var muzzle=model.Model.AutocannonTip;
                var offset=muzzle-model.T.position;
                from+=offset-Vector3.up*.291f;
            }
            if(shot.Damage==0)
            {
                var lateral=Vector3.Cross(Vector3.up,to-from).normalized;
                to+=lateral*((shot.StartTick&1)==0?-.82f:.82f);
                if(b.Domain!=2)to.y=Altitude+.11f;
            }
            Vector3 Arc(float t)=>Vector3.Lerp(from,to,t)+Vector3.up*(shot.Arc?2.581f*4*t*(1-t):0);
            bool heavy=shot.Arc||a.Kind==9||a.Building==15;
            bool rifle=a.Kind is 0 or 8;
            var head=Arc(progress);var tail=Arc(Max(0,progress-(heavy?.113f:.277f)));
            float width=heavy?.091f:rifle?.036f:.062f;
            if(heavy)
                for(int j=0;j<13;j+=wideBattle?2:1)
                {
                    float f=progress-.023f*(j+1);
                    if(f<=0)break;
                    var p=Arc(f)+new Vector3(.018f*Sin(j*3+elapsed),j*.006f,0);
                    pen.BattleCloud(p,.047f+j*.008f,j,Hex(j<2?0xffbc47:0xffedd7,.89f-j*.064f));
                }
            pen.Wisp(tail,head,width*2.9f,Hex(0xff7000,.49f));
            pen.Ray(tail,head,width,Hex(0xff9810));
            pen.Glow(head,width*4.1f,Hex(0xffb828,.95f));
            pen.BattleBurst(head,width*1.57f,White,5);
            if(shot.Damage==0&&progress>.87f)
                Impact(to,(progress-.87f)*2,shot.Source,.224f);
        }
        // Keep individual firing/impact events. Thin overlapping layers only
        // at army scale, where adjacent particles cover the same few pixels.
        void Explosion(Vector3 p,float radius,float phase)
        {
            if(!wideBattle){pen.Pop(p,radius,phase);return;}
            pen.Glow(p,radius*1.96f,Hex(0xff870a,.56f));
            pen.BattleBurst(p,radius*1.17f,Hex(0xf85e0b),7,phase*.24f,.47f);
            pen.BattleBurst(p,radius,Hex(0xffac01),7,phase*.2f,.49f);
            pen.BattleBurst(p,radius*.61f,Hex(0xfffde5),7,-phase*.25f,.52f);
        }
        void Smoke(Vector3 p,float scale,int id,bool fire,float fade=1)
        {
            // Billows rise from a hot orange core and shear downwind. Draw the
            // upper layer first so the darker crown cannot cover the flames.
            if(!pen.VisibleEffect(p,scale*3.54f))return;
            float drift=raid?.86f:-.78f;
            for(int j=0;j<12;j+=wideBattle?2:1)
            {
                float age=Repeat(elapsed*.44f+j/12f+id*.79f,1);
                float roll=age*3+j*4.6f+id;
                var smoke=p+new Vector3(drift*age*(age+.29f)+(.08f+.14f*age)*Sin(roll),
                    2.37f*age+.075f,.21f*Cos(roll))*scale;
                int color=fire&&age<.18f?0x9e4921:j%3==0?0x302a3a:j%3==1?0x504550:0x49414d;
                float alpha=fade*Clamp01((1-age)*3.23f);
                pen.BattleCloud(smoke,scale*(.19f+.37f*age),age+j,Hex(color,alpha*.99f));
                if(j%(wideBattle?4:2)==0)pen.BattleCloud(smoke+effectRight*(scale*.21f),scale*(.13f+.27f*age),
                    roll,Hex(0x625563,alpha*.82f));
            }
            if(!fire)return;
            var hearth=p+Vector3.up*(scale*.21f)-effectForward*(.17f*scale);
            pen.Glow(hearth,.99f*scale,Hex(0xff5300,.68f*fade));
            for(int j=0;j<(wideBattle?4:7);j++)
            {
                float t=Repeat(elapsed*1.92f+j*.382f+id,1);
                var q=hearth+new Vector3(.27f*Sin(j*2.4f)+.13f*drift*t,t*(.57f+.2f*Cos(j)),.18f*Cos(j*5))*scale;
                float r=scale*(.253f-.17f*t);
                pen.BattleCloud(q,r,j+t,Hex(t>.6f?0xef4303:0xff8812,fade));
                pen.BattleCloud(q-effectForward*(.05f*scale),r*.61f,j,Hex(t>.6f?0xff8710:0xffdc30,fade));
                var spark=q+Vector3.up*(scale*t*.58f);
                pen.Ray(spark-Vector3.up*.121f,spark,.023f,Hex(0xffb70d,fade*(1-t)));
            }
            pen.Glow(hearth,.31f*scale,Hex(0xffeb50,.96f*fade));
            Flash(hearth,.615f*scale*fade*(.84f+.16f*Sin(elapsed*17+id)));
        }
        void Wreck(WarActor actor,float age)
        {
            bool foot=actor.Kind is 0 or 8 or 9;
            float size=actor.Building>=0?actor.Building==11?.827f:1.41f:foot?.551f:1.094f;
            bool sea=actor.Domain==1;
            var p=At(actor.X,actor.Y,sea?-.113f:.097f);
            if(!pen.VisibleEffect(p,4.99f))return;
            if(actor.Domain==2)
            {
                float height=Max(0,UnitHeight(actor.Kind)-age*age*3.8f);
                p+=Vector3.up*height;
                if(height>0)pen.BattleCloud(p+Vector3.up*.26f,.419f,age*6,Hex(0x2d2833));
            }
            if(age<.95f)
            {
                float life=1-age/.95f;
                Explosion(p+Vector3.up*.412f,size*life,age*4);
                if(actor.Domain!=2)pen.BattleWave(p,size*(.382f+age*1.89f),
                    Hex(sea?0xedffff:0xffc58d,life));
                Flash(p+Vector3.up*.382f,life*1.819f);
                for(int j=0;j<(wideBattle?7:12);j++)
                {
                    float a=j*2.39996f;
                    var d=new Vector3(Cos(a),0,Sin(a))*size;
                    var fragment=p+d*age*(1.128f+.338f*(j%4))+Vector3.up*(4*age*life*(.461f+.492f*(j%3)));
                    pen.Chip(fragment,.046f+j*.004f,4*age+j,Hex(j%3==1?0xff9c20:0x544b4e,life));
                    pen.Wisp(fragment-.226f*d,fragment,.033f,Hex(0xff9824,life));
                    if(sea)pen.BattleCloud(fragment,.18f*life,j+age,Hex(0xc6f9ff,life));
                }
            }
            if(sea)return;
            pen.BattleShadow(p,.569f*size,true);
            if(!foot)
            {
                for(int j=0;j<11;j+=wideBattle?2:1)
                {
                    var d=new Vector3(Cos(j*5),0,Sin(j*5))*size;
                    var rubble=p+d*(.153f+j*.052f);
                    pen.Chip(rubble,(.249f-j*.016f)*size,j,Hex(j%2==0?0x443e40:0x605a61));
                }
                if(age<23)Smoke(p+Vector3.up*.072f,size,actor.Id,age<14,Clamp01((23-age)*.46f));
            }
        }
    }

    sealed partial class Signals
    {
        // A single table of direction vectors is sufficient for both the
        // camera-facing flash fans and horizontal terrain markings.
        static class Polar
        {
            public static readonly Vector2[] Cloud=Loop(7), Star5=Loop(10), Star6=Loop(12),
                Crater=Loop(13), Star7=Loop(14), Shadow=Loop(16),
                Wave=Loop(32), LargeWave=Loop(64), CloseWave=Loop(96);
            // Angle-addition coefficients for the original seven-facet smoke.
            public static readonly Vector2[] Warp=new Vector2[8],Light=new Vector2[8];
            static Polar()
            {
                for(int i=1;i<=7;i++)
                {
                    float a=i*2*PI/7-.18f;
                    if(i!=7)Warp[i]=new Vector2(.14f*Cos(i*5),-.14f*Sin(i*5));
                    Light[i]=new Vector2(.175f*Sin(a)+.055f*Cos(i*4),.175f*Cos(a)-.055f*Sin(i*4));
                }
            }
            static Vector2[] Loop(int n)
            {
                var ring=new Vector2[n];
                for(int i=0;i<n;i++)ring[i]=new Vector2(Cos(2*PI*i/n),Sin(2*PI*i/n));
                return ring;
            }
        }

        Vector3 battleEye;
        float halfWidth,halfHeight,battleScale;
        internal void BeginBattleEffects(Camera camera)
        {
            battleEye=camera.transform.position;
            halfHeight=camera.orthographicSize;
            halfWidth=halfHeight*camera.aspect;
            battleScale=camera.pixelHeight/(2*halfHeight);
        }
        internal bool VisibleEffect(Vector3 p,float radius)
        {
            var v=p-battleEye;
            return Abs(Vector3.Dot(v,right))<=halfWidth+radius&&Abs(Vector3.Dot(v,up))<=halfHeight+radius;
        }
        void Fan(Vector3 p,Vector3 axisX,Vector3 axisY,Vector2[] ring,Color32 color,float inset=1)
        {
            // Every wedge shares the centre and its two edge vertices.
            int start=points.Count;
            points.Add(p);colors.Add(color);
            int prev=start+ring.Length;
            for(int i=0;i<ring.Length;i++)
            {
                var v=ring[i]*(i%2==1?inset:1);
                points.Add(p+axisX*v.x+axisY*v.y);colors.Add(color);
                triangles.Add(prev);triangles.Add(start+i+1);triangles.Add(start);
                prev=start+i+1;
            }
        }
        internal void BattleShadow(Vector3 p,float radius,bool wreck=false)
        {
            Fan(p,Vector3.right*radius,Vector3.forward*radius,wreck?Polar.Crater:Polar.Shadow,
                new Color(0,0,0,wreck?.395f:.125f));
        }
        internal void BattleBurst(Vector3 p,float radius,Color color,int arms,float phase=0,float ratio=.41f)
        {
            float c=Cos(phase)*radius,s=Sin(phase)*radius;
            Fan(p,right*c+up*s,up*c-right*s,arms==7?Polar.Star7:arms==6?Polar.Star6:Polar.Star5,color,ratio);
        }
        internal void BattleCloud(Vector3 p,float radius,float phase,Color color)
        {
            if(color.a<.002f||!VisibleEffect(p,radius*1.15f))return;
            float c=Cos(phase),s=Sin(phase);
            var pivot=p+up*(radius*.32f)+right*(radius*.19f);
            if(radius*battleScale>8)
            {
                // Rotate the original lit faces once per particle.
                var basis=new Vector2(c,s);
                var x=(right*c+up*s)*radius;
                var y=(up*c-right*s)*radius;
                var last=p+x;
                for(int i=1;i<=7;i++)
                {
                    var v=Polar.Cloud[i%7];
                    var next=p+(x*v.x+y*v.y)*(1+Vector2.Dot(basis,Polar.Warp[i]));
                    var face=color*(.91f+Vector2.Dot(basis,Polar.Light[i]));face.a=color.a;
                    Tri(last,next,pivot,face);
                    last=next;
                }
                return;
            }
            // Keep the seven-sided silhouette and a lighter upper face even on
            // sub-16px dust. Share edges instead of shading seven flat facets.
            int start=points.Count;
            points.Add(pivot);colors.Add(color);
            int prev=start+7;
            for(int j=0;j<7;j++)
            {
                var v=Polar.Cloud[j];
                float x=c*v.x-s*v.y,y=s*v.x+c*v.y;
                points.Add(p+(right*x+up*y)*(j%2==0?radius:radius*.89f));
                var tint=color*(.91f+.18f*y);tint.a=color.a;
                colors.Add(tint);
                triangles.Add(prev);triangles.Add(start+j+1);triangles.Add(start);
                prev=start+j+1;
            }
        }
        internal void BattleWave(Vector3 p,float radius,Color ridge)
        {
            // Adapt to projected circumference and retain all 96 segments
            // on close-ups. Both translucent skirts share one ridge.
            float size=(radius+.24f)*battleScale;
            var ring=size<165?Polar.Wave:size<800?Polar.LargeWave:Polar.CloseWave;
            float inner=Max(0,radius-.135f);
            Color32 peak=ridge,clear=peak; clear.a=0;
            int prev=points.Count+3*(ring.Length-1);
            foreach(var v in ring)
            {
                int j=points.Count;
                var d=new Vector3(v.x,0,v.y);
                points.Add(p+d*radius+Vector3.up*.137f);colors.Add(peak);
                points.Add(p+d*inner);colors.Add(clear);
                points.Add(p+d*(radius+.24f));colors.Add(clear);
                for(int k=1;k<=2;k++)
                {
                    triangles.Add(prev);triangles.Add(j);triangles.Add(j+k);
                    triangles.Add(j+k);triangles.Add(prev+k);triangles.Add(prev);
                }
                prev=j;
            }
        }

        internal void BattleCloth(Vector3 a,Vector3 b,float height,Color cloth)
        {
            var edge=up*height;
            Quad(a-edge,a+edge,b+edge,b-edge,cloth);
        }
    }
}
