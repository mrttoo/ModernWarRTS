using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        // The first impact retains the simulation's timing and damage. The
        // two flanking rockets extend the visual barrage past that tick.
        struct PodRound
        {
            public int shooter,tube,power;
            public float time,duration;
            public Shot shot;
            public Kind victim;
            public Discharge ignition;
            public Trail trail;
            public bool landed;
        }
        readonly List<PodRound> podRounds=new(24);
        const int PodCount=3;
        const float PodFlight=.52f;

        void QueueSalvo(int shooter,float now,Vector3? target,Kind victim,int power,Shot shot=null)
        {
            for(int i=0;i<PodCount;i++)
                podRounds.Add(new PodRound
                {
                    shooter=shooter,tube=i,shot=shot,victim=victim,power=power,
                    time=now+i*UnitModel.PodDelay,duration=(shot==null?PodFlight:16f/Battle.Hz)+.03f*i,
                    trail=new Trail{goal=target.GetValueOrDefault(),rocket=target.HasValue}
                });
        }

        bool SalvoVisible(int id)
        {
            foreach(var r in podRounds)
                if(r.shooter==id&&r.shot!=null&&!r.shot.concealed&&!r.landed)return true;
            return false;
        }

        void LaunchPod(ref PodRound r,Actor a,StrategyMatch match,float age)
        {
            CaptureDischarge(a,match,1,true);
            ref var s=ref a.discharge;
            s.muzzle=a.model.Tube(r.tube);
            s.seed=r.shooter*1.73f+r.time*3+r.tube*2.4f;
            r.ignition=s;
            if(r.tube!=0&&age<.14f)CombatAudio?.SalvoFollowUp(s.muzzle,r.tube);
            ref var path=ref r.trail;
            if(!path.rocket)return;
            path.start=s.muzzle;
            var run=path.goal-path.start;
            run.y=0;
            var forward=run.normalized;
            var side=Vector3.Cross(forward,Vector3.up);
            float lane=r.tube==0?0:r.tube==1?-1:1;
            float span=match==null?.66f:1;
            if(lane!=0)
            {
                path.goal+=(forward*.79f+side*.51f)*(lane*span);
                path.goal.y=GroundBelow(path.goal,match)+.12f;
            }
            // Trail.At evaluates a quadratic Bezier. Offset its control point
            // in the local firing plane, so north/south salvos spread too.
            float loft=Clamp(run.magnitude*.205f,1.14f,2.02f)+lane*.39f;
            path.launch=(path.goal-path.start)*.5f+
                2*(Vector3.up*loft+side*(lane*.71f*span));
        }

        void PodImpact(in PodRound r,StrategyMatch match,float lag)
        {
            var p=r.trail.goal;
            float ground=GroundBelow(p,match);
            bool sea=ground<0;
            float seed=r.ignition.seed;
            blasts.Add(new Blast{p=p,birth=r.time+r.duration,seed=seed,size=.36f,target=r.victim,
                surface=true,explosive=true,weapon=Kind.Rocket,groundY=ground,sea=sea,snow=match==null?Snow:match.Region==2,
                power=r.tube==0?r.power:RoundToInt(.57f*r.power)});
            // Strategy impacts are mixed by DrawStrategyFire. In a stage the
            // simulation already owns the sound of the first hit.
            if(match==null&&r.tube!=0&&lag<.25f)
                CombatAudio?.Hit(r.victim,p,false,true,(int)seed,sea);
        }

        void DrawSalvos(float now,StrategyMatch match)
        {
            for(int i=podRounds.Count-1;i>=0;i--)
            {
                var r=podRounds[i];
                float age=now-r.time;
                if(age<0)continue;
                bool pending=r.ignition.scale==0;
                float lag=age-r.duration;
                if(r.shot?.concealed==true||pending&&!present.Contains(r.shooter)||
                   age>=Discharge.Lifetime&&lag>=SmokeLife)
                {
                    podRounds[i]=podRounds[podRounds.Count-1];
                    podRounds.RemoveAt(podRounds.Count-1);
                    continue;
                }
                if(pending)LaunchPod(ref r,actors[r.shooter],match,age);
                bool far=projection.Level(r.ignition.muzzle,1.12f,1)==2;
                if(age<Discharge.Lifetime)
                    MissileFlash(r.ignition,age,Kind.Rocket,match,far);
                if(r.trail.rocket)
                {
                    float t=Clamp01(age/r.duration);
                    far=far&&projection.Level(r.trail.goal,1.12f,1)==2;
                    MissileSmoke(r.trail,t,Clamp01(1-lag/SmokeLife),far);
                    if(lag<0)MissileMotor(r.trail,t,age,far);
                    else if(!r.landed)
                    {
                        PodImpact(r,match,lag);
                        r.landed=true;
                    }
                }
                podRounds[i]=r;
            }
        }
    }
}
