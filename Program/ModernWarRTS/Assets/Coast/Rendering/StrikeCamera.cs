using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        // The simulation owns the path and impact time. Both the lens and the
        // renderer sample this same curve, including between simulation ticks.
        readonly struct StrikePath
        {
            readonly Vector3 start,delta;
            readonly float lift;
            public readonly Vector3 end,forward;
            public StrikePath(MissileStrike strike)
            {
                start=strike.origin.center+Vector3.up*1.86f;
                end=strike.target.center+Vector3.up*.17f;
                delta=end-start;
                lift=4*Clamp(delta.magnitude*.35f,4,10);
                var course=new Vector3(delta.x,0,delta.z);
                forward=course.sqrMagnitude>0?course.normalized:Vector3.forward;
            }
            public Vector3 At(float p)=>start+delta*p+Vector3.up*(lift*p*(1-p));
            // A near-vertical launch turns through its apex very abruptly.
            // Limit the camera's angular speed there without changing the path.
            public float Pitch(float p)
            {
                float run=Max(6,Vector3.Dot(delta,forward));
                return Atan2(delta.y+lift*(1-2*p),run)*Rad2Deg;
            }
            public Vector3 Axis(float p)
            {
                var tangent=delta+Vector3.up*(lift*(1-2*p));
                return tangent.sqrMagnitude>.00001f?tangent.normalized:forward;
            }
        }

        int seenLaunch=-1;
        float strikeOffset,priorFov,priorFar;
        int remoteTick;
        public bool FollowingStrike {get;private set;}
        public bool FollowingNuke {get;private set;}
        public float ImpactAge {get;private set;}
        float strikeRate;
        bool strikeBattleOver;
        static float StrikeEase(float a,float b,float time)=>SmoothStep(0,1,InverseLerp(a,b,time));
        static float Aftermath(bool tactical)=>tactical?4:3;
        float StrikeTime(StrategyMatch match,MissileStrike s)
        {
            float elapsed=(match.Ticks-s.start)/(float)Battle.Hz+strikeOffset;
            // Never show a detonation until the damage tick has arrived.
            return match.Ticks<s.Impact?Min(elapsed,MissileStrike.Flight(s.tactical)-.001f):elapsed;
        }

        public void StopStrikeCamera()
        {
            if(!FollowingStrike)return;
            FollowingStrike=false;
            cam.fieldOfView=priorFov;
            cam.farClipPlane=priorFar;
            cam.orthographic=!ShipView;
        }

        void ResetStrikes()
        {
            StopStrikeCamera();
            seenLaunch=remoteTick=-1;
            HideUnusedMissiles(0);
            strikeOffset=strikeRate=0;
            strikeBattleOver=false;
            CombatAudio?.StopStrikes();
        }

        public bool StrikeCamera(StrategyMatch match,Hud ui,bool running,bool over,
            bool remote,float fraction,float rate,float frame)
        {
            strikeRate=running?rate:0;
            strikeBattleOver=over;
            if(over)
            {
                // A game-winning hit freezes the match clock. Let its plume
                // finish once before showing the result screen.
                strikeRate=1;
                strikeOffset=Min(StageAudio.NuclearTail,strikeOffset+frame);
            }
            else if(remote)
            {
                // Network snapshots replace the strike objects. Interpolate
                // against their launch tick without accumulating network drift.
                if(remoteTick!=match.Ticks)strikeOffset=Clamp(strikeOffset-(match.Ticks-remoteTick)/(float)Battle.Hz,0,.12f);
                remoteTick=match.Ticks;
                strikeOffset=Min(.12f,strikeOffset+frame*strikeRate);
            }
            else strikeOffset=Clamp(fraction,0,1f/Battle.Hz);

            foreach(var s in match.strikes)
            {
                if(s.team!=match.LocalTeam)continue;
                float time=StrikeTime(match,s);
                float age=time-MissileStrike.Flight(s.tactical);
                if((over&&match.Ticks<s.Impact)||(!running&&!over)||age>=Aftermath(s.tactical))break;
                if(!FollowingStrike)
                {
                    if(!running||over||s.start==seenLaunch||age>=0)break;
                    seenLaunch=s.start;
                    priorFov=cam.fieldOfView;
                    priorFar=cam.farClipPlane;
                    FollowingStrike=true;
                    FollowingNuke=s.tactical;
                }
                ImpactAge=age;
                ChaseMissile(s,ui,time,age);
                return true;
            }
            StopStrikeCamera();
            return false;
        }

        void ChaseMissile(MissileStrike s,Hud ui,float time,float age)
        {
            var path=new StrikePath(s);
            float p=Clamp01(time/MissileStrike.Flight(s.tactical));
            Vector3 axis=path.Axis(p);
            var course=Quaternion.LookRotation(path.forward);
            // Sit aft and above the fuselage, looking down its course. Keep
            // the horizon level even on a vertical same-hex shot.
            float pitch=Clamp(33-path.Pitch(p),2,76);
            float launch=StrikeEase(0,.95f,time);
            pitch=Lerp(Max(9,pitch),pitch,launch);
            float widen=StrikeEase(-.72f,.15f,age);
            pitch=Lerp(pitch,44,widen);
            var aim=path.At(p)-axis*.5f;
            aim=Vector3.Lerp(aim,path.end+Vector3.up*(s.tactical?1.21f:.53f),StrikeEase(-.42f,.04f,age));
            float distance=3.1f+.33f*(1-launch)+widen*(s.tactical?8.6f:4.65f);
            float fov=36;
            if(s.tactical)
            {
                // Retreat quickly with the pressure front, then follow the
                // slower climb of the cloud. Keep the ground in the lower third.
                float t=Max(0,age);
                float pullback=1-Exp(-1.6f*t);
                float settle=StrikeEase(1.55f,3.95f,age);
                pitch-=31*pullback;
                distance+=15.7f*pullback+3.4f*StrikeEase(.45f,3.8f,age);
                fov+=10*StrikeEase(-.15f,.68f,age)-8*settle;
                if(age>=0)aim.y+=.46f*(NuclearHeight(t)-NuclearHeight(0))+settle*1.23f;
                // Allow for the width of the cap on narrow displays.
                distance*=1+Max(0,1.15f/cam.aspect-1)*widen;
            }
            else
            {
                // A quick recoil opens enough ground for the fragment arcs.
                float kick=1-Exp(-4.6f*Max(0,age));
                float settle=StrikeEase(.96f,2.85f,age);
                pitch-=11*kick;
                distance+=kick*8.65f-settle*2.8f;
                distance*=1+Max(0,1.12f/cam.aspect-1)*widen;
                fov+=kick*6-settle*5;
                aim+=Vector3.up*(.46f*kick+.33f*settle);
            }
            if(age>=0)
            {
                float shake=s.tactical?.48f*Exp(-age*2.7f):.32f*Exp(-age*5.6f);
                aim+=course*new Vector3(Sin(93*age),Sin(124*age),0)*shake;
            }
            var rotation=course*Quaternion.Euler(pitch,0,0);
            var eye=aim-rotation*Vector3.forward*distance;
            cam.orthographic=false;
            cam.fieldOfView=fov;
            cam.farClipPlane=125;
            cam.transform.SetPositionAndRotation(eye,rotation*Quaternion.Euler(-3*(1-widen),0,0));
            MapScale=ui.H/(2*distance*Tan(fov*.5f*Deg2Rad));
            audioViewport=new Rect(0,0,1,1);
            PrepareLod();
            pen.Orient(cam.transform);
        }
    }
}
