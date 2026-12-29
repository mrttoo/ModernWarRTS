using System.Collections.Generic;
using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // The original command post and some weapons use fixed blue panels.
        // Cache their repainted parts alongside the originals, leaving portraits
        // and the campaign meshes untouched when a post changes hands.
        internal int Palette {get;private set;}=-1;
        internal void StrategyLivery(int team,int style=0)
        {
            bool post=kind==Kind.HQ;
            int palette=team+8*style;
            if(Palette==palette)return;
            Palette=palette;
            var (primary,shadow,roof,lamp)=team switch
            {
                1=>(Azure,Indigo,0x337DFF,Cyan),
                2=>(Scarlet,Garnet,0xFF4933,0xFF9C11),
                3=>(0x00815A,0x074538,0x13C983,0x5BFFE0),
                4=>(0x8027CC,0x391B71,0xC85CFF,0xFDA9FF),
                _=>(0x83828A,0x4B4A57,0xF3EAD5,0xFFEAAA)
            };
            (primary,shadow,roof,lamp)=style switch
            {
                1=>(0xA51C32,0x56132B,0xFFCC4B,0xFFF5B0),
                2=>(0xEBF8FF,0x5A779B,0x70DFFF,0x47E6FF),
                3=>(0x99512F,0x303946,0xF69453,0x27FFDF),
                4=>(0x1F5BD9,0x13274E,0xFFBE35,0x66E9FF),
                _=>(primary,shadow,roof,lamp)
            };
            Mesh Repaint(Mesh source)
            {
                if(!source)return null;
                if(paintedMeshes.TryGetValue((source,palette),out var saved))return saved;
                var colors=source.colors32;
                bool changed=false;
                for(int i=0;i<colors.Length;i++)
                {
                    var c=colors[i];
                    int rgb=c.r<<16|c.g<<8|c.b;
                    int paint=rgb switch
                    {
                        Scarlet when style!=0=>primary,Garnet when style!=0=>shadow,
                        Lava or 0xFF6741 when style!=0=>roof,0xFFAD00 when style!=0=>lamp,
                        Alloy or Cream when style==1=>roof,
                        Steel when style==2=>0x91ACBE,Alloy when style==2=>0xDCEBF3,
                        Cyan when style!=0=>lamp,
                        Azure=>primary, Indigo=>shadow, Sky=>roof,
                        Porcelain when post=>roof,
                        Cream when post=>primary,
                        Cyan or 0x29D6FF when post||team>2=>lamp,
                        _=>rgb
                    };
                    if(rgb==paint)continue;
                    changed=true;
                    colors[i]=new Color32((byte)(paint>>16),(byte)(paint>>8),(byte)paint,c.a);
                }
                var result=source;
                if(changed)
                {
                    result=Object.Instantiate(source);
                    result.colors32=colors;
                    detailMeshes.Add(result);
                }
                paintedMeshes[(source,palette)]=result;
                return result;
            }
            if(parts==null)
            {
                // Shop portraits only need the unabridged mesh.
                foreach(var part in Root.GetComponentsInChildren<MeshFilter>())
                    if(meshes.TryGetValue((kind,enemy,level,part.name),out var source))
                        part.sharedMesh=Repaint(source);
                return;
            }
            foreach(var part in parts)
            {
                var original=part.original;
                var key=(original[0],palette);
                if(!teamSets.TryGetValue(key,out var set))
                {
                    set=new[]{Repaint(original[0]),Repaint(original[1]),Repaint(original[2])};
                    teamSets.Add(key,set);
                }
                part.current=set;
                part.Apply(detailTier);
            }
        }
    }

    sealed partial class StageView
    {
        // Air formations have no tile capacity. Keep visible layers separate so
        // flying over a tile never resizes or shifts its garrison.
        List<StrategyUnit>[] formations=System.Array.Empty<List<StrategyUnit>>();
        int Layer(StrategyTile tile,bool air)=>tile.id+(air?formations.Length/2:0);
        public int StackSize(StrategyTile tile,bool air=false)=>formations[Layer(tile,air)]?.Count??0;
        void Track(StrategyTile tile,StrategyUnit unit)=>
            (formations[Layer(tile,unit.Air)]??=new List<StrategyUnit>(3)).Add(unit);
        void ClearFormations()
        {
            foreach(var formation in formations)formation?.Clear();
        }

        readonly Dictionary<int,float> strategyFired=new();
        readonly List<(Trail trail,float duration,float width,int tint,int follow,Blast hit)> strategyShots=new();

        void ClearStrategyActors()
        {
            ClearFormations();
            movingActors.Clear();
            nearby.Clear();

            strategyFired.Clear();
            foreach(var s in strategyShots)ReleasePath(s.trail);
            strategyShots.Clear();
            ClearActors();
        }

        public Vector3 StrategyHQ(StrategyBase b)=>actors.TryGetValue(-1-b.tile.id,out var a)?a.T.position:b.tile.center;
        public Vector3 StrategyPosition(StrategyUnit u)=>actors.TryGetValue(u.id,out var a)?a.T.position:StrategyAnchor(u);
        // Orders and range previews originate at the assigned hex. The model,
        // health bar, shots and pointer hit test follow the aircraft itself.
        Vector3 OrderPosition(StrategyUnit u)
        {
            if(!u.Air)return StrategyPosition(u);
            var p=StrategyAnchor(u);
            p.y=u.Position.y+.07f;
            return p;
        }

        internal bool HasStrategyActor(StrategyUnit unit)=>actors.ContainsKey(unit.id);

        // Project the air formation above its assigned hex in the tilted camera.
        Vector3 StrategyOffset(StrategyTile t,StrategyUnit u)
        {
            var formation=formations[Layer(t,u.Air)];
            int count=formation?.Count??0;
            int index=count<2?0:Max(0,formation.IndexOf(u));
            if(count==2)
            {
                var other=formation[1-index];
                if(u.Ground&&other.Ground&&t.site==null&&(u.next==null)!=(other.next==null))
                {
                    // Reserve side-by-side space when passing a stopped unit.
                    // Front-to-back slots would force the mover through its neighbor.
                    var mover=u.next!=null?u:other;
                    var side=Vector3.Cross(Vector3.up,mover.next.center-mover.tile.center).normalized;
                    return side*(u==mover?.99f:-.36f)+Vector3.up*.015f;
                }
                if(u.next!=null&&other.tile==u.next&&other.next==u.tile)
                {
                    // Opposing moves share both reservations. Ease into a right-hand
                    // lane instead of interpolating two conflicting parking slots.
                    var right=Vector3.Cross(Vector3.up,u.next.center-u.tile.center).normalized;
                    float lane=Sin(PI*u.progress)*(u.Air?.82f:Rules.Sea(u.kind)?.54f:.69f);
                    return right*lane+Vector3.up*(u.Air?(u.kind==Kind.Drone?1.92f:1.7f):.015f);
                }
            }
            if(u.Air)
            {
                int row=index/3,columns=Min(3,count-row*3);
                float side=columns<=1?(t.site!=null?.5f:0):(index%3-(columns-1)*.5f)*(columns==2?1.5f:.82f);
                float height=u.kind==Kind.Drone?1.92f:1.7f;
                float stagger=columns==3?(index%3==1?.82f:-.44f):0;
                return new Vector3(side,height+.94f*row,-.17f+stagger);
            }
            if(count<=1)return t.site!=null?new Vector3(.14f,.018f,-.44f):Vector3.up*.01f;
            bool post=t.site!=null;
            // Spread full-size hulls across the beam and vehicles in a triangle.
            // These offsets only affect presentation, never hex occupancy.
            if(Rules.Sea(u.kind)&&!post)
            {
                float lane=(index-(count-1)*.5f)*(count==2?.88f:.70f);
                return new Vector3(lane*.24f,.015f,lane);
            }
            float x=index==0?-.66f:index==1?.66f:post?.64f:0;
            float z=index==2?(post?.58f:.76f):post?-.65f:count==2?0:-.38f;
            return new Vector3(x,.015f,z-.013f);
        }
        // With the tilted camera a hovering helicopter can cover the next
        // row. Bias only its model toward the clear side, never its order marker.
        Vector3 HoverClearance(StrategyTile tile)
        {
            if(tile.row==0)return Vector3.zero;
            int left=tile.col+(tile.row&1)-1;
            int back=(tile.row-1)*strategyColumns+left;
            bool west=left>=0&&formations[back]?.Count>0;
            bool east=left+1<strategyColumns&&formations[back+1]?.Count>0;
            if(!west&&!east)return Vector3.zero;
            if(west&&east)return Vector3.up*.56f;
            return new Vector3(west?.53f:-.53f,.26f,0);
        }
        Vector3 StrategyAnchor(StrategyUnit u)
        {
            var delta=StrategyOffset(u.tile,u);
            if(u.next!=null)delta=Vector3.Lerp(delta,StrategyOffset(u.next,u),u.progress);
            if(u.Air)delta.y+=.035f*Sin(clock*3+u.id);
            if(u.Sheltered)
            {
                if(u.tile.fort==Fortification.Crater)delta.y-=.072f;
                else
                {
                    delta.y+=.04f;
                    if(u.tile.fort==Fortification.Bunker)delta.z-=.095f;
                }
            }
            return u.Position+delta;
        }

        public static Color SideLight(int team)=>Hex(team switch
        {
            1=>0x35DFFF,2=>0xFF543C,3=>0x43FFAD,4=>0xEA9DFF,_=>0xFFF7D6
        });

        void DrawStrategyActors(StrategyMatch match,float dt)
        {
            playTime=clock;
            DrawTracks(match);
            ClearFormations();
            foreach(var u in match.Units)
            {
                if(!match.Spotted(u))continue;
                Track(u.tile,u);
                if(u.next!=null)Track(u.next,u);
            }

            foreach(var b in match.Bases)
            {
                int count=StackSize(b.tile);
                Vector3 p=b.tile.center+(count>=2?new Vector3(-.35f,.013f,.31f):
                    count==1?new Vector3(-.19f,.013f,.19f):Vector3.up*.013f);
                // Match the network's fog mask even in offline games. Leave room for
                // the garrison on occupied hexes, including at the largest tier.
                int tier=b.team!=0&&match.Visible(b.tile)?b.tier:1;
                float size=(count>=2?.37f:count==1?.46f:.665f)*(.82f+.10f*(tier-1));
                int id=-1-b.tile.id;
                if(actors.TryGetValue(id,out var previous))
                {
                    float blend=1-Exp(-dt*15);
                    p=Vector3.Lerp(previous.T.position,p,blend);
                    if(previous.level==tier)size=Lerp(previous.T.localScale.x,size,blend);
                }
                int style=BunkoonSteam.PostStyle(match,b);
                var post=Draw(id,Kind.HQ,false,tier,p,false,true,39,null,100,dt,size,kit:style);
                post.model.StrategyLivery(b.team,style);
                UpdatePost(match,b,post,dt,id);
                var pad=b.tile.center+Vector3.up*.028f;
                pen.Ring(pad,.738f,.072f,Navy,0,24);
                pen.Ring(pad,.727f,.046f,SideLight(b.team),0,24);
            }
            movingActors.Clear();
            foreach(var u in match.Units)if(match.Spotted(u))PrepareStrategyUnit(match,u,dt);
            SpaceFormation(dt);
            foreach(var a in movingActors)DrawStrategyUnit(match,a,dt);

            // Aim at the rendered position, including helicopters and patrolling jets.
            foreach(var site in match.Bases)DrawDefense(match,site);

            // Finish() removes retired actors at the end of this frame. Their
            // last visible positions are still available for shells and debris.
            foreach(var pair in actors)
            {
                if(pair.Key<=0||present.Contains(pair.Key))continue;
                var a=pair.Value;
                strategyFired.Remove(pair.Key);
                // Leaving sight retires the model without a kill effect.
                if(a.campaignUnit==null||a.campaignUnit.hp>0||!match.LocationVisible(a.campaignUnit))continue;
                // Disbanding and returning to base also retire a model. Remote
                // snapshots carry team loss counts instead of a lethal attacker.
                var lost=a.campaignUnit;
                if(lost.lethalTeam==0&&(!match.Survival||lost.merge!=null||
                    seenLosses[lost.team]>=match.TeamLosses(lost.team)))continue;
                seenLosses[lost.team]++;
                if(lost.kind==Kind.Infantry)
                {
                    var weapon=lost.lethalTeam==0?a.lastIncoming:lost.lethalWeapon;
                    float delay=weapon==Kind.Count?0:StrategyFlightTime(weapon);
                    StartInfantryFall(a,clock+delay,lost.id+match.Ticks,lost.blastDeath||Rules.ExplosiveWeapon(weapon));
                    continue;
                }
                if(lost.Air)
                {
                    var crash=match.crashes.Find(c=>c.id==lost.id);
                    int duration=Rules.CrashTicks(lost.kind);
                    int tick=crash.tile==null?match.Ticks+duration:crash.tick;
                    float elapsed=(match.Ticks+duration-tick)/(float)Battle.Hz;
                    StartAirCrash(a,clock-elapsed,lost.id+tick-duration,(crash.tile??lost.Location).center,tick);
                    continue;
                }
                BreakMachine(a,clock,pair.Key+match.Ticks);
                blasts.Add(new Blast{p=a.T.position+Vector3.up*.14f,birth=clock,size=.56f,kill=true,
                    destroyed=a.kind,groundY=lost.Location.center.y,sea=Rules.Sea(a.kind),seed=pair.Key*1.37f});
            }
            if(match.Survival)
                for(int team=1;team<=match.PlayerCount;team++)seenLosses[team]=match.TeamLosses(team);
            PhaseEnded?.Invoke("actors");
            DrawAirCrashes(clock,match);
            DrawStrategyFire(match);
            DrawPostFailures(match);
            DrawForts(match);
            DrawForestFires(clock,match,null);
            DrawDebris(clock,match);
            PhaseEnded?.Invoke("effects");
        }

        void PrepareStrategyUnit(StrategyMatch match,StrategyUnit u,float dt)
        {
            bool moving=u.next!=null,air=Rules.Air(u.kind),enemy=u.team!=match.LocalTeam;
            bool jet=u.kind==Kind.Fighter;
            Vector3 p=StrategyAnchor(u);
            float scale=u.kind switch
            {
                Kind.Frigate or Kind.Escort=>.72f,Kind.Fighter or Kind.Heli=>.86f,
                Kind.Medic=>1.66f,Kind.Infantry=>u.team==2?1.55f:1.32f,Kind.Destroyer=>.99f,_=>1.13f
            };
            present.Add(u.id);
            int kit=enemy?0:BunkoonSteam.Army;
            if(!actors.TryGetValue(u.id,out var a)||a.model.Kit!=kit)
            {
                if(a!=null){a.model.Root.SetActive(false);Object.Destroy(a.model.Root);}
                float yaw=match.Survival?Heading(MapCenter-p):enemy?163:17;
                bool justRevealed=enemy&&match.ExposureLeft(u)>0&&u.lastShotTick==match.Ticks;
                actors[u.id]=a=new Actor{kind=u.kind,heading=yaw,aim=yaw,shot=justRevealed?u.shots-1:u.shots,campaignUnit=u,
                    model=new UnitModel(u.kind,u.team==2,1,paint,true,kit)};

                a.T.SetParent(root,false);
                a.T.position=p;
                a.T.localScale=Vector3.one*scale;
            }
            a.model.StrategyLivery(u.team,kit);
            a.campaignUnit=u;
            if(jet)
            {
                a.patrol.Advance(u.id,u.Position,moving,dt*Rules.MovementScale,match);
                p=a.patrol.Position;
            }
            else if(air)
            {
                var shift=HoverClearance(u.tile);
                if(moving)shift=Vector3.Lerp(shift,HoverClearance(u.next),u.progress);
                p+=shift;
            }
            PlanMotion(a,p,dt);
        }

        void DrawStrategyUnit(StrategyMatch match,Actor a,float dt)
        {
            var u=a.campaignUnit;
            bool moving=u.next!=null,air=u.Air,ship=Rules.Sea(u.kind),jet=u.kind==Kind.Fighter;
            float scale=a.T.localScale.x;
            float smooth=1-Exp(-dt*24);
            var oldPosition=a.motion.previous;
            var p=a.motion.position;
            bool fired=u.shots!=a.shot;
            if(fired)
            {
                a.shot=u.shots;
                strategyFired[u.id]=clock;
            }
            float age=strategyFired.TryGetValue(u.id,out float firedAt)?clock-firedAt:100;
            var target=fired?u.lastVictim:u.target;
            // Remote snapshots omit removed units from the target table.
            // Reconnect a visible shot to the last tracked squad on a confirmed loss.
            if(fired&&match.Survival&&target==null&&u.lastBase==null&&!u.missed&&
                a.previousTarget is {kind:Kind.Infantry,hp:0,merge:null} prior&&
                match.TeamLosses(prior.team)>seenLosses[prior.team]&&match.LocationVisible(prior)&&
                actors.TryGetValue(prior.id,out var fallen))
            {
                target=prior;
                fallen.lastIncoming=u.kind;
            }
            if(target!=null&&!match.LocationVisible(target))target=null;
            a.previousTarget=target;
            var post=fired?u.lastBase:u.targetBase;
            bool locked=target!=null||post!=null;
            var sight=target!=null?StrategyPosition(target)+Vector3.up*(Height(target.kind)*.36f):
                      post!=null?StrategyHQ(post)+Vector3.up*.38f:p;
            var displacement=p-oldPosition;
            displacement.y=0;
            bool adjusting=!jet&&dt>0&&displacement.sqrMagnitude>.015f*dt*dt;
            float previous=a.heading;
            bool steering=moving||a.motion.route.sqrMagnitude>0;
            float course=steering&&!jet&&dt>0?TravelHeading(ref a.motion,displacement,dt):previous;
            float aim=locked?Heading(sight-p):course;
            bool faceTarget=locked&&(air||u.kind==Kind.Infantry&&!moving);
            if(jet)a.heading=a.patrol.Heading;
            else if(dt>0)
            {
                if(steering||faceTarget)
                    a.heading=SmoothDampAngle(previous,faceTarget?aim:course,ref a.yawVelocity,
                        ship?.21f:air?.15f:.11f,ship?115:350,dt);
                else a.yawVelocity=0;
                if(!moving&&(faceTarget||Abs(DeltaAngle(a.heading,course))<.1f))
                    a.motion.route=Vector3.zero;
            }
            a.aim=jet?a.heading:fired?aim:MoveTowardsAngle(a.aim,locked?aim:a.heading,dt*540);
            float change=DeltaAngle(previous,a.heading);
            a.turn+=change*Deg2Rad;
            if(jet)a.bank=a.patrol.Bank;
            else if(dt>0)a.bank=Lerp(a.bank,Clamp(change/(dt*220),-1,1),smooth*.55f);
            a.previousDistance=a.distance;
            a.distance+=Vector3.Distance(oldPosition,p)/scale;
            a.move=jet?a.patrol.Throttle:Lerp(a.move,moving||adjusting?1:0,smooth*.6f);
            a.ready=Lerp(a.ready,locked?1:0,smooth);
            if(!a.deployed||change!=0||ship)a.T.rotation=Quaternion.Euler(0,a.heading,0);
            a.deployed=true;
            SelectLod(a,p,scale);
            float recoil=UnitModel.Kick(age,Rules.Indirect(u.kind)?.5f:.29f,u.kind);
            if(u.kind==Kind.Mortar)
            {
                float pitch=locked?MortarPitch(sight-p,scale):0;
                a.pitch=fired?pitch:MoveTowards(a.pitch,pitch,dt*135);
            }
            a.model.Pose(clock+u.id*.57f,a.move,DeltaAngle(a.heading,a.aim),!moving,a.distance,a.turn,
                         a.bank,a.pitch,a.ready,age,recoil);

            float radius=air?.26f:ship?.52f:u.kind is Kind.Infantry or Kind.Medic?.36f:.44f;
            var ring=air?OrderPosition(u):p;
            ring.y=u.Position.y+(jet?.049f:.034f);
            if(a.model.DetailTier==2)pen.MapMarker(ring,radius,SideLight(u.team));
            else
            {
                pen.Ring(ring,radius,.044f,Hex(0x061938,.77f),.18f,24);
                pen.Ring(ring,radius-.006f,.027f,SideLight(u.team),0,24);
            }
            if(ship)
            {
                Sail(a,.99f*scale,.235f*scale,clock,true);
                if(locked&&UnitModel.HasDeckGun(u.kind))a.model.AimDeckGun(sight);
                if(a.move>.08f)pen.Waterline(p,a.T.rotation,.99f*scale,.235f*scale,clock+u.id*.57f,a.move,false);
            }
            else if(!air&&adjusting)
                PrintJourney(a,oldPosition,previous,a.previousDistance,scale,match);
            a.model.FlyStandards(clock,dt,u.id,u);
            if(jet)
            {
                // A small swept-wing symbol keeps the station selectable while
                // its aircraft is making a pass over another unit.
                var tip=ring+Vector3.right*(radius*.63f);
                var tail=ring-Vector3.right*(radius*.56f);
                for(int sign=-1;sign<=1;sign+=2)
                    pen.Line(tip,tail+Vector3.forward*(sign*radius*.57f),.06f,SideLight(u.team));
                StrategyWake(a);
            }
            if(u.kind==Kind.Heli)a.model.AimChinGun(sight,locked);
            if(u.kind==Kind.AA&&locked)a.model.AimFlak(sight);
            if(u.kind==Kind.Hybrid&&locked)a.model.AimFlak(sight,fired?180:dt*155);
            if(fired)
            {
                CombatAudio?.Fire(u.kind,u.id+u.shots,u.kind==Kind.Rocket?a.model.Tube(0):a.model.Muzzle);
                Recoil(u.kind,a.model.Muzzle,u.Spec.damage);
                if(u.kind==Kind.Infantry)
                {
                    if(u.missed)sight+=new Vector3((u.shots%2==0?1:-1)*.62f,0,.25f);
                    RifleVolley(a,u.id,clock,locked,sight,target,u.missed);
                }
                else if(locked)StrategyFire(match,u,a,sight,target);
                else if(u.kind==Kind.Rocket)QueueSalvo(u.id,clock,null,Kind.Count,0);
            }
            if(UnitModel.HasDeckGun(u.kind)&&age<Discharge.Lifetime)
                DrawDeckGun(a,age,fired,match);
            else if((UnitModel.IsCannon(u.kind)||u.kind==Kind.Mortar)&&age<Discharge.Lifetime)
                DrawDischarge(a,age,fired,match);
            else if(u.kind!=Kind.Rocket&&IsMissile(u.kind)&&age<Discharge.Lifetime)
                DrawMissileLaunch(a,age,fired,match);
        }

        void StrategyWake(Actor a)
        {
            var body=a.model.Body;
            a.wake??=new Wake();
            var wake=a.wake;
            Vector3 center=body.TransformPoint(-.45f,.05f,0);
            Vector3 span=body.TransformVector(0,0,.56f);
            var current=new Sample{left=center-span,right=center+span,birth=clock};
            var previous=current;
            for(int i=1;i<=wake.count;i++)
            {
                var prior=wake.path[(wake.head-i+wake.path.Length)%wake.path.Length];
                float t=(clock-prior.birth)/.35f;
                if(t>=1)break;
                var color=Hex(0xE7FFFF,(1-t)*a.move*.82f);
                const float width=.022f;
                pen.Line(previous.left,prior.left,width,color,true);
                pen.Line(previous.right,prior.right,width,color,true);
                previous=prior;
            }
            if(a.move<.08f||clock-wake.last<.025f)return;
            wake.path[wake.head]=current;
            wake.head=(wake.head+1)%wake.path.Length;
            wake.count=Min(wake.count+1,wake.path.Length);
            wake.last=clock;
        }

        void DrawDefense(StrategyMatch match,StrategyBase site)
        {
            var a=actors[-1-site.tile.id];
            bool active=match.TurretsEnabled&&site.team!=0;
            var victim=site.turretVictim;
            bool firing=active&&victim!=null&&site.turretTick>0&&match.Ticks-site.turretTick<=3&&
                match.Visible(site.tile)&&match.LocationVisible(victim);
            Vector3? aim=firing?StrategyPosition(victim)+Vector3.up*(Height(victim.kind)*.36f):null;
            bool fresh=firing&&a.shot!=site.turretTick;
            if(fresh)
            {
                a.shot=site.turretTick;
                strategyFired[-1-site.tile.id]=clock;
            }
            float age=strategyFired.TryGetValue(-1-site.tile.id,out float firedAt)?clock-firedAt:100;
            a.model.AimDefense(active,aim,UnitModel.Kick(age,.31f));
            if(!fresh)return;
            CombatAudio?.Fire(Kind.AA,site.tile.id+site.turretTick,a.model.Muzzle);
            var end=aim.Value;
            if(site.turretMissed)end+=new Vector3(.56f,-Height(victim.kind)*.36f,.24f);
            Tracer(a.model.Muzzle,end,site.team,victim,site.turretMissed,site.tile.id+site.turretTick*.71f,
                site.tier<3?.036f:.055f,.18f,false,false,false);
        }

        static float StrategyFlightTime(Kind weapon)=>Rules.Indirect(weapon)?PodFlight:IsMissile(weapon)?.36f:BulletFlight;

        void StrategyFire(StrategyMatch match,StrategyUnit u,Actor a,Vector3 target,StrategyUnit contact)
        {
            Kind victim=contact?.kind??Kind.HQ;
            if(u.missed)target+=new Vector3((u.shots%2==0?1:-1)*.62f,-Height(victim)*.36f,.25f);
            if(u.kind is Kind.Heli or Kind.Fighter or Kind.AA or Kind.Hybrid)
            {
                StartAirBurst(a,u.id,clock,target,contact?.id??0,victim,u.missed,u.team==2);
                if(u.kind!=Kind.Fighter)return;
            }
            bool arc=Rules.Indirect(u.kind),missile=IsMissile(u.kind);
            bool light=Rules.Get(u.kind).damage<=20;
            float duration=StrategyFlightTime(u.kind);
            // The simulation resolves a volley instantly. Wait for a visible shell
            // to arrive before revealing its new crater on the ground.
            var impact=contact?.Location??u.lastBase?.tile;
            if(impact!=null&&(arc||u.kind is Kind.Frigate or Kind.Destroyer))
            {
                DelayCrater(impact,duration);
                if(arc)foreach(int id in impact.neighbors)DelayCrater(match.Tiles[id],duration);
            }
            if(u.kind==Kind.Rocket)
            {
                QueueSalvo(u.id,clock,target,victim,u.Spec.damage);
                return;
            }
            Tracer(a.model.Muzzle,target,u.team,contact,u.missed,u.id+u.shots*.71f,light?.027f:.053f,
                duration,light,arc,missile,u.kind==Kind.Fighter?a.T.right*2.1f+Vector3.up*.35f:Vector3.zero,
                u.Spec.damage,u.kind);
        }

        void Tracer(Vector3 start,Vector3 target,int team,StrategyUnit contact,bool missed,float seed,
                    float width,float duration,bool light,bool arc,bool missile,Vector3 launch=default,int power=0,Kind weapon=Kind.Count)
        {
            Kind victim=contact?.kind??Kind.HQ;
            bool cannon=UnitModel.IsCannon(weapon),mortar=weapon==Kind.Mortar;
            var trail=new Trail{start=start,goal=target,weapon=weapon,rocket=missile,last=clock,launch=launch,cannon=cannon,
                deck=UnitModel.HasDeckGun(weapon),mortar=mortar,loft=mortar?MortarLift(target-start):arc?1.32f:missile?.53f:0};
            var hit=new Blast{p=target,birth=clock+duration,weapon=weapon,power=power,size=light?.15f:arc?.36f:.25f,
                surface=(arc||missile||cannon)&&!Rules.Air(victim),
                target=missed&&!Rules.Sea(victim)?Kind.Infantry:victim,explosive=arc||missile||!light,
                seed=seed,sea=Rules.Sea(victim),air=Rules.Air(victim)};
            int follow=victim==Kind.Fighter&&!missed?contact.id:0;
            if(missile&&follow!=0)StartPath(ref trail);
            strategyShots.Add((trail,duration,width,team switch {2=>0xFF5613,3=>0x5DFFCA,4=>0xE4ACFF,_=>0xFFCE21},follow,hit));
            if(follow==0&&(missed||contact==null||!contact.Air||contact.hp>0))blasts.Add(hit);
        }

        void DrawStrategyFire(StrategyMatch match)
        {
            DrawSalvos(clock,match);
            DrawAirBursts(clock,match);
            DrawRifleRounds(clock,match);
            for(int i=strategyShots.Count-1;i>=0;i--)
            {
                var (trail,duration,width,tint,follow,hit)=strategyShots[i];
                float age=clock-trail.last;
                if(follow!=0)
                {
                    // Track only rendered contacts. A jet lost in fog must not
                    // reveal its next position through a tracer or impact.
                    if(present.Contains(follow))
                        hit.p=trail.goal=actors[follow].T.position+Vector3.up*(Height(Kind.Fighter)*.36f);
                    if(age>=duration){if(present.Contains(follow))blasts.Add(hit);follow=0;}
                    strategyShots[i]=(trail,duration,width,tint,follow,hit);
                }
                float t=Clamp01(age/duration);
                bool heavy=UnitModel.IsHeavyCannon(trail.weapon);
                if(age>duration+(trail.rocket?SmokeLife:trail.mortar?MortarFade:heavy?.29f:.18f))
                {
                    ReleasePath(trail);
                    strategyShots.RemoveAt(i);
                    continue;
                }
                bool distant=projection.Level(trail.start,1.12f,1)==2&&projection.Level(trail.goal,1.12f,1)==2;
                if(heavy)
                {
                    HeavyShell(trail,t,Clamp01(1-(age-duration)/.29f),distant);
                    continue;
                }
                if(trail.mortar)
                {
                    MortarTrail(trail,t,Clamp01(1-(age-duration)/MortarFade),distant);
                    if(t<1)MortarShell(trail,t,distant);
                    continue;
                }
                if(trail.rocket)
                {
                    if(trail.path!=null&&trail.progress<1)
                    {
                        RecordPath(ref trail,t);
                        strategyShots[i]=(trail,duration,width,tint,follow,hit);
                    }
                    MissileSmoke(trail,t,Clamp01(1-(age-duration)/SmokeLife),distant);
                    if(t<1)MissileMotor(trail,t,age,distant);
                    continue;
                }
                if(!trail.cannon&&!trail.deck&&age<.12f)
                {
                    float power=1-age/.12f;
                    if(distant)pen.MapFlash(trail.start,width*5.2f*power);
                    else pen.Pop(trail.start,width*3.6f*power,age);
                    Illuminate(trail.start,width*7*power);
                }
                if(trail.loft>0)
                {
                    float fade=Clamp01(1-(age-duration)/.18f);
                    if(distant)MapTrail(trail,t,fade);
                    else Vapour(trail,t,fade);
                }
                if(t>=1)continue;
                var tip=trail.At(t);
                var tail=trail.At(Max(0,t-(trail.loft>0?.12f:.36f)));
                pen.Ray(tail,tip,width,Hex(tint));
                if(distant){pen.MapFlash(tip,width*2.1f);continue;}
                pen.Glow(tip,width*3.8f,Hex(tint,.82f));
                pen.Burst(tip,width,White,5);
            }
            for(int i=blasts.Count-1;i>=0;i--)
            {
                var blast=blasts[i];
                float age=clock-blast.birth;
                if(age>blast.Lifetime)blasts.RemoveAt(i);
                else if(age>=0)
                {
                    // Emit once, at the point and time of the rendered impact.
                    // Interceptors may have followed the target since launch.
                    if(!blast.triggered)
                    {
                        // Resolve the actual landing hex, including shots deflected
                        // by cover. Air bursts and wrecks retain their own effects.
                        if(blast.AircraftCrash)blast.snow=match.Region==2;
                        else if(blast.surface)
                        {
                            var tile=TileBelow(blast.p,match);
                            if(tile!=null)
                            {
                                blast.sea=tile.terrain==GroundType.Water||
                                    tile.terrain==GroundType.Bridge&&Rules.Sea(blast.target);
                                blast.groundY=blast.sea?-.14f:tile.center.y;
                                if(tile.terrain==GroundType.Forest&&match.Visible(tile))
                                    StrikeTrees(blast,tile.id,match,null);
                            }
                            blast.snow=match.Region==2;
                        }
                        blast.triggered=true;
                        blasts[i]=blast;
                        if(age<.25f)
                        {
                            BlastShake(blast);
                            CombatAudio?.Hit(blast.kill?blast.destroyed:blast.target,blast.p,
                                blast.kill,blast.explosive,(int)blast.seed,blast.sea);
                        }
                    }
                    if((blast.surface||blast.bullet)&&!ShipView&&!mapFootprint.Contains(new Vector2(blast.p.x,blast.p.z)))continue;
                    if(projection.Level(blast.p,1.12f,1)==2)MapImpact(blast,age);
                    else ImpactFx(blast,age);
                }
            }
        }
    }
}
