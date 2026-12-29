using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // Keep the last blade angles and bleed off RPM independently of the spin.
        internal void WindDown(float seconds)
        {
            if(jet)jet.gameObject.SetActive(false);
            if(rotor)rotor.Rotate(0,1025*seconds,0);
            if(tail)tail.Rotate(0,0,1530*seconds);
            if(props!=null)
                for(int i=0;i<props.Length;i++)props[i].Rotate(0,(i%2==0?1:-1)*1350*seconds,0);
        }
    }

    sealed partial class StageView
    {
        internal System.Action<Vector3,bool> CrashSound;
        readonly List<AirCrash> crashes=new();
        internal bool CrashInProgress=>crashes.Count!=0;

        sealed class AirCrash
        {
            internal Actor actor;
            internal Vector3 start,forward,side,engine,landing,correction;
            internal Quaternion heading;
            internal float birth,hand,radius,scale,rotorTime;
            internal float impact=-1;
            internal int seed,step,impactTick;
            internal float duration;
            internal readonly List<Vector3> smoke=new(64);

            // Local +X is the nose. Jets follow a tightening bank while rolling
            // around the fuselage. Rotorcraft spin about a much narrower path.
            internal void Pose(float t,out Vector3 position,out Quaternion attitude)
            {
                bool jet=actor.kind==Kind.Fighter, drone=actor.kind==Kind.Drone;
                float f=Clamp01(t/duration);
                float turn=t*(jet?1.86f+.52f*f:drone?4.7f:3.12f+1.44f*f);
                float r=radius*(1-(jet?.61f:drone?.56f:.71f)*f*f);
                float travel=r*Sin(turn)+(jet?0:.52f*actor.move*(1-Exp(-2*t)));
                position=start+forward*travel+side*(radius-r*Cos(turn))+correction*SmoothStep(0,1,f);
                position.y=Lerp(start.y,landing.y+correction.y,f*(.14f+.86f*f));
                float yaw=jet?turn*Rad2Deg:t*((drone?245:168)+t*(drone?78:112));
                float pitch=jet?-f*(19+51*f):(-14+9*Sin(6*t))*Min(1,t)-8*t;
                float roll=jet?f*(305+258*f):drone?230*t:(31+16*Sin(t*8))*Min(1,t*2);
                attitude=heading*Quaternion.AngleAxis(hand*yaw,Vector3.up)*
                    Quaternion.AngleAxis(pitch,Vector3.forward)*Quaternion.AngleAxis(-hand*roll,Vector3.right);
            }
        }

        void StartAirCrash(Actor actor,float birth,int seed,Vector3 landing,int impactTick=0)
        {
            if(actor.effectOwned)return;
            actor.effectOwned=true;
            var forward=actor.T.right;
            var side=Vector3.Cross(Vector3.up,forward);
            bool jet=actor.kind==Kind.Fighter;
            float hand=(seed&1)==0?1:-1;
            if(jet)hand=Sign(Vector3.Dot(landing-actor.T.position,side));
            var crash=new AirCrash{
                landing=landing,duration=Rules.CrashTicks(actor.kind)/(float)Battle.Hz,impactTick=impactTick,
                actor=actor,birth=birth,seed=seed,hand=hand,start=actor.T.position,heading=actor.T.rotation,
                forward=forward,side=side*hand,scale=actor.T.localScale.x,
                radius=jet?Lerp(1.28f,1.82f,actor.move):actor.kind==Kind.Drone?.28f:.55f,
                engine=jet?new Vector3(-.47f,.08f,0):actor.kind==Kind.Drone?
                    new Vector3(-.11f,.09f,0):new Vector3(-.16f,.13f,0)
            };
            // Steer from the displayed patrol position to the authoritative hex.
            // The lowest of the belly, nose and wing tips touches down first.
            crash.Pose(crash.duration,out var end,out var turn);
            var body=actor.model.Body;
            var delta=turn*Quaternion.Inverse(crash.heading);
            Vector3 Offset(Vector3 local)=>delta*(body.TransformPoint(local)-crash.start);
            var contact=Offset(new Vector3(0,-.15f,0));
            void Probe(Vector3 local)
            {
                var point=Offset(local);
                if(point.y<contact.y)contact=point;
            }
            Probe(new Vector3(jet?.7f:actor.kind==Kind.Drone?.25f:.49f,jet?0:-.08f,0));
            if(jet){Probe(new Vector3(-.38f,0,.56f));Probe(new Vector3(-.38f,0,-.56f));}
            crash.correction=landing-end-contact;
            crashes.Add(crash);
        }

        void ClearAirCrashes()
        {
            foreach(var c in crashes)
                if(c.impact<0)RemoveAircraft(c);
            crashes.Clear();
        }

        static void RemoveAircraft(AirCrash c)
        {
            var model=c.actor.model.Root;
            model.SetActive(false);
            Object.Destroy(model);
        }

        void StrikeSurface(AirCrash c,float now)
        {
            var point=c.landing;
            bool wet=point.y<0;
            bool aircraft=c.actor.kind is Kind.Heli or Kind.Fighter;
            if(wet&&!aircraft)point.y+=.39f*SeaWaves.Height(point,clock);
            c.impact=c.duration;
            float when=c.birth+c.duration;
            BreakMachine(c.actor,when,c.seed,wet&&aircraft);
            blasts.Add(new Blast{p=point+Vector3.up*.11f,birth=when,groundY=point.y,
                destroyed=c.actor.kind,seed=c.seed*1.37f,sea=wet,kill=true,surface=aircraft,snow=Snow});
            if(now-when<1.36f)CrashSound?.Invoke(point,wet);
            RemoveAircraft(c);
        }

        const float CrashStep=1f/60;
        void DrawAirCrashes(float now,StrategyMatch match)
        {
            for(int i=crashes.Count-1;i>=0;i--)
            {
                var c=crashes[i];
                float age=Max(0,now-c.birth);
                var a=c.actor;
                if(match!=null&&c.impact<0&&!match.Finished&&match.Ticks>0)
                {
                    // Synchronize with the first snapshot carrying damage.
                    if(match.Ticks>=c.impactTick)
                    {
                        age=c.duration+(match.Ticks-c.impactTick)/(float)Battle.Hz;
                        c.birth=now-age;
                    }
                    else age=Min(age,c.duration-CrashStep);
                }
                while(c.impact<0&&c.step*CrashStep<=Min(age,c.duration))
                {
                    c.Pose(c.step*CrashStep,out var p,out var q);
                    a.T.SetPositionAndRotation(p,q);
                    if(c.step++%3==0)c.smoke.Add(a.model.Body.TransformPoint(c.engine));
                }
                if(c.impact<0&&age+.00001f>=c.duration)
                {
                    c.Pose(c.duration,out var end,out var turn);
                    a.T.SetPositionAndRotation(end,turn);
                    StrikeSurface(c,now);
                }
                if(c.impact>=0&&age-c.impact>=1.4f){crashes.RemoveAt(i);continue;}
                bool far=projection.Level(c.impact<0?a.T.position:c.landing,1.25f*c.scale,1)==2;
                DrawCrashTrail(c,age,far);
                if(c.impact>=0)continue;
                c.Pose(age,out var position,out var rotation);
                a.T.SetPositionAndRotation(position,rotation);
                SelectLod(a,position,c.scale);
                float rotorTime=(1-Exp(-age*.89f))/.89f;
                a.model.WindDown(rotorTime-c.rotorTime);
                c.rotorTime=rotorTime;
                var engine=a.model.Body.TransformPoint(c.engine);
                float heat=SmoothStep(.43f,1,age/.23f);
                DrawFlames(engine,age,c.scale*(a.kind==Kind.Drone?.58f:a.kind==Kind.Fighter?1.03f:.91f),
                    c.seed*1.37f,true,far,heat);
                if(!far&&a.kind!=Kind.Drone)EngineFire(c,engine,age,heat);
            }
        }

        // Connect the engine to its earlier positions so the flame follows
        // the corkscrew even as the aircraft changes direction and rolls.
        void EngineFire(AirCrash c,Vector3 engine,float age,float heat)
        {
            var tail=engine;
            float size=c.scale;
            for(int i=c.smoke.Count-1;i>=0;i--)
            {
                float dt=age-i*CrashStep*3;
                float life=1-dt/.32f;
                if(life<=0)break;
                float phase=c.seed+i*2.4f;
                var point=c.smoke[i]+size*dt*(Vector3.up*1.32f+Radial(phase)*.29f);
                float width=size*life*(.095f+.024f*Sin(phase+age*24));
                pen.Wisp(tail,point,width,Hex(0xFF4C07,heat*life));
                pen.Ray(tail,point,width*.45f,Hex(0xFFDC51,heat*life));
                var ember=point+Radial(phase)*(size*dt*.93f);
                pen.Chip(ember,size*.024f*life,phase+age*12,Hex(0xFFB12A,heat*life));
                tail=point;
            }
        }

        void DrawCrashTrail(AirCrash c,float age,bool far)
        {
            const float spacing=CrashStep*3;
            int start=Max(0,FloorToInt((age-1.35f)/spacing));
            float size=c.scale*(c.actor.kind==Kind.Drone?.66f:c.actor.kind==Kind.Fighter?1.29f:1.13f);
            for(int j=start;j<c.smoke.Count;j++)
            {
                if(far&&j%3!=0)continue;
                float t=Clamp01((age-j*spacing)/1.35f);
                float spin=c.seed+j*2.4f+t;
                var point=c.smoke[j]+new Vector3(-.46f*t*t,1.16f*t,.10f*t*Sin(spin));
                float radius=size*(.095f+.205f*t)*(1+.13f*Sin(spin));
                var tint=Color.Lerp(Hex(0x100E13),Hex(0x48464D),t*t);
                tint.a=.94f*SmoothStep(1,0,(t-.17f)/.83f);
                if(far)pen.MapSmoke(point,radius*1.22f,tint);
                else pen.Puff(point,radius,spin,tint);
                if(t<.15f&&!far)
                    pen.Puff(point,radius*.87f,-spin,Hex(0xFF580C,.89f*(1-t/.15f)));
            }
        }
    }
}
