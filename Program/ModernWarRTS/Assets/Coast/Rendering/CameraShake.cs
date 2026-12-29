using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        // Keep only the strongest shocks in a barrage. Coordinates are fractions
        // of frame height, so the apparent kick is independent of resolution.
        struct Shock
        {
            public Vector3 point;
            public float amplitude,age,duration;
            public float Envelope=>amplitude*Pow(1-age/duration,2);
        }
        readonly Shock[] shocks=new Shock[8];
        int shockCount;
        bool shakingEnabled,shifted;
        BattleListener shakeListener;
        internal const float ShakeLimit=.012f;
        internal Vector2 ShakeOffset {get;private set;}

        void ClearShake()
        {
            shockCount=0;
            ShakeOffset=Vector2.zero;
            shakingEnabled=false;
        }

        void BeginShake(float dt,BattleListener listener)
        {
            if(dt<=0){ClearShake();return;}
            shakeListener=listener;
            shakingEnabled=true;
            // Double-speed simulation still plays each impulse in real time.
            float step=Min(dt,Time.unscaledDeltaTime);
            for(int i=shockCount-1;i>=0;i--)
            {
                ref var s=ref shocks[i];
                s.age+=step;
                if(s.age>=s.duration)s=shocks[--shockCount];
            }
        }

        void Recoil(Kind kind,Vector3 muzzle,int damage)
        {
            if(kind is Kind.Tank or Kind.Heavy or Kind.Artillery or Kind.Mortar or Kind.Destroyer or Kind.Boss)
                AddShock(muzzle,damage,true);
        }

        void AddShock(Vector3 point,int power,bool recoil=false)
        {
            if(!shakingEnabled||power<35)return;
            float strength=Min(power,105)/90f;
            float amplitude=strength*(recoil?.0075f:.0115f);
            if(amplitude*shakeListener.Sample(point).gain<.00024f)return;
            int index=shockCount;
            if(index==shocks.Length)
            {
                index=0;
                for(int i=1;i<shockCount;i++)
                    if(shocks[i].Envelope<shocks[index].Envelope)index=i;
                if(shocks[index].Envelope>=amplitude)return;
            }
            else shockCount++;
            shocks[index]=new Shock{point=point,amplitude=amplitude,
                duration=(recoil?.14f:.21f)+.19f*strength};
        }

        void BlastShake(Blast blast)
        {
            int power=blast.power;
            if(blast.kill)
            {
                int wreck=blast.destroyed==Kind.Boss?105:2*Rules.BlastFor(blast.destroyed).Power;
                power=Max(power,wreck);
            }
            AddShock(blast.p,power);
        }

        void FinishShake()
        {
            Vector2 offset=Vector2.zero;
            for(int i=0;i<shockCount;i++)
            {
                var s=shocks[i];
                var (gain,pan)=shakeListener.Sample(s.point);
                // A short initial displacement away from the blast, followed
                // by two damped frequencies that settle exactly back to zero.
                float t=s.age*2*PI;
                var wave=new Vector2(-.68f*Cos(t*8.7f)*(pan>0?1:-1),.84f*Cos(t*11.1f+.32f));
                offset+=wave*(gain*s.Envelope);
            }
            ShakeOffset=Vector2.ClampMagnitude(offset,ShakeLimit);
        }

        // Shift only the rendered image. Input rays, HUD, portraits, spatial
        // sound and the next frame's camera controls all use the original view.
        void ApplyShake(Camera camera)
        {
            if(camera!=cam||shifted||ShakeOffset==Vector2.zero)return;
            var m=cam.projectionMatrix;
            m.SetRow(0,m.GetRow(0)+m.GetRow(3)*(2*ShakeOffset.x/cam.aspect));
            m.SetRow(1,m.GetRow(1)+m.GetRow(3)*(2*ShakeOffset.y));
            cam.projectionMatrix=m;
            shifted=true;
        }

        void RestoreProjection(Camera camera)
        {
            if(camera!=cam||!shifted)return;
            cam.ResetProjectionMatrix();
            shifted=false;
        }
    }
}
