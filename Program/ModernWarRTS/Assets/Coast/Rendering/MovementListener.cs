using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        internal StageAudio CombatAudio;
        Rect audioViewport=new Rect(0,0,1,1);
        internal BattleListener Listener()=>new BattleListener(cam,stage==StrategyScene?audioViewport:new Rect(0,0,1,1),ShipView||FollowingStrike);

        // Finish() has already retired actors hidden by fog. Use their rendered
        // positions, including formation spacing, hovering and jet patrols.
        internal void ArmyAudio(StageAudio sound,float rate)
        {
            if(!sound.MotionEnabled)return;
            foreach(var pair in actors)
            {
                var a=pair.Value;
                var u=a.campaignUnit;
                if(u==null||u.hp<=0)continue;
                bool moving=u.next!=null;
                float speed=a.move;
                if(moving&&!u.Air)
                    speed*=Clamp(3f*Battle.Hz/u.Duration,.55f,1.13f);
                Hear(sound,a,pair.Key,moving,speed,4.6f*a.move*Rules.MovementScale*rate);
            }
        }

        internal readonly struct BattleListener
        {
            readonly Camera camera;
            readonly Vector2 center,half;
            internal readonly Vector3 focus;
            readonly bool stern;
            readonly float halfHeight;

            internal BattleListener(Camera cam,Rect viewport,bool shipView)
            {
                camera=cam;
                center=viewport.center;
                half=viewport.size*.5f;
                stern=shipView;
                var ray=cam.ViewportPointToRay(center);
                focus=stern?cam.transform.position:ray.GetPoint(ray.origin.y/Max(.01f,-ray.direction.y));
                // Map zoom changes the visible span, not the camera's altitude.
                halfHeight=viewport.height*(cam.orthographic?cam.orthographicSize:
                    Vector3.Distance(cam.transform.position,focus)*Tan(cam.fieldOfView*.5f*Deg2Rad));
            }

            internal (float gain,float pan) Sample(Vector3 p)
            {
                if(!camera)return default;
                var screen=camera.WorldToViewportPoint(p);
                if(screen.z<=0)return default;
                float x=(screen.x-center.x)/half.x,y=(screen.y-center.y)/half.y;
                float edge=Max(Abs(x),Abs(y));
                if(edge>=1.6f)return default;
                float range=stern?(p-focus).sqrMagnitude:
                    halfHeight*halfHeight+1.8f*(p-focus).sqrMagnitude;
                float gain=(1-SmoothStep(0,1,(edge-.83f)/.77f))*Min(1.1f,1.32f/(1+.024f*range));
                return (gain,Clamp(.9f*x,-.95f,.95f));
            }
        }

        void Hear(StageAudio sound,Actor a,int id,bool moving,float speed,float flightSpeed)
        {
            bool boot=a.kind is Kind.Infantry or Kind.Medic;
            if(boot&&(!moving||a.distance<=a.previousDistance))return;
            if(!moving&&speed<.01f&&!Rules.Air(a.kind)&&Abs(a.turretRate)<6)return;

            var p=a.T.position;
            var (gain,pan)=sound.Listener.Sample(p);
            if(gain<.003f)return;
            var delta=p-sound.Listener.focus;
            if(boot)
            {
                for(int i=0;i<a.model.Marchers;i++)
                {
                    float phase=i*UnitModel.MarchOffset;
                    int step=FloorToInt(2*(a.distance/UnitModel.Stride+phase));
                    if(step!=FloorToInt(2*(a.previousDistance/UnitModel.Stride+phase)))
                        sound.MarchContact(gain,pan,step,i);
                }
                return;
            }

            delta.y=0;
            var forward=a.T.right;
            float closing=-Vector3.Dot(delta,forward);
            float approach=closing/Max(.6f,delta.magnitude);
            sound.Motion(a.kind,pan,gain,speed,a.turretRate,a.bank,approach);
            if(a.kind==Kind.Fighter)
            {
                // An orbit can be tangent to the listener at the outer
                // turn. Time lateral passes to the camera's centreline,
                // reserving closest-approach timing for head-on flights.
                var right=cam.transform.right;
                float lateral=Vector3.Dot(forward,right);
                float lead=Abs(lateral)>.55f?-Vector3.Dot(delta,right)/lateral:
                    approach>.72f?closing:-1;
                float eta=lead/Max(.1f,flightSpeed);
                float missSquared=Max(0,delta.sqrMagnitude-closing*closing);
                sound.FighterPass(id,gain,pan,approach,eta,missSquared);
            }
        }
    }
}
