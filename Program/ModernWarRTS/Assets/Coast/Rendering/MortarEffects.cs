using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        const float MortarFade=.36f;

        static float MortarLift(Vector3 delta)=>
            Clamp(1.29f+.215f*Sqrt(delta.x*delta.x+delta.z*delta.z),1.62f,3.16f);

        static float MortarPitch(Vector3 delta,float scale)
        {
            // Match the initial slope of the parabola to the tube, measured
            // from the trunnion on the .314-high mount and its .26-high cradle.
            float run=Sqrt(delta.x*delta.x+delta.z*delta.z);
            float rise=delta.y-.574f*scale+4*MortarLift(delta);
            return Clamp((Atan2(rise,run)-Atan(.89f))*Rad2Deg,4,39);
        }

        void MortarTrail(in Trail trail,float progress,float visibility,bool far)
        {
            if(progress<=0||visibility<=0)return;
            int steps=far?19:46;
            var last=trail.start;
            for(int i=1;i<=CeilToInt(steps*progress);i++)
            {
                float u=Min(progress,i/(float)steps);
                var point=trail.At(u);
                float behind=progress-u;
                float fade=visibility*(.34f+.66f*Exp(-3.5f*behind));
                pen.Line(last,point,far?.073f:.052f,Hex(0xFF7B12,.67f*fade),true);
                pen.Line(last,point,far?.038f:.022f,Hex(0xFFE782,fade),true);
                if(!far)
                {
                    pen.Line(last,point,.011f,Hex(0xFFFEE1,fade),true);
                    if(i%2==0)
                    {
                        float phase=i*2.4f+trail.start.x;
                        float drift=behind+1-visibility;
                        var smoke=point+drift*new Vector3(-.068f,.14f+.043f*Sin(phase),.046f*Cos(phase));
                        pen.Puff(smoke,(.018f+.063f*drift)*(1+.22f*Sin(phase*3)),
                            phase+drift,Hex(0xEEE9DD,.48f*fade));
                    }
                }
                last=point;
            }
        }

        void MortarShell(in Trail trail,float progress,bool far)
        {
            var tip=trail.At(progress);
            if(far){pen.MapFlash(tip,.117f);return;}
            // Differentiate Trail.At to orient the fuse through the apex.
            var tangent=trail.goal-trail.start+Vector3.up*(4*trail.loft*(1-2*progress));
            var axis=tangent.normalized;
            float size=Min(1,(tip-trail.start).magnitude*4);
            if(size<.001f)return;
            var tail=tip-axis*(.25f*size);
            pen.Glow(tail,.17f*size,Hex(0xFF981E,.83f));
            pen.Wisp(tail-axis*(.23f*size),tail,.052f*size,Hex(0xFFBE36,.92f));
            pen.MortarBody(tail,tip,size);
        }
    }

    sealed partial class Signals
    {
        internal void MortarBody(Vector3 tail,Vector3 tip,float size)
        {
            var axis=tip-tail;
            var side=Vector3.Cross(Vector3.Cross(up,right),axis).normalized;
            if(side.sqrMagnitude<.01f){Puff(tip,size*.053f,0,Hex(0xFFBC32));return;}
            if(Vector3.Dot(side,up)<0)side=-side;
            var edge=side*(.055f*size);
            var neck=tail+axis*.32f;
            var shoulder=tail+axis*.73f;
            var fuse=tail+axis*.91f;
            Tri(tail-edge*1.31f,tail+edge*1.31f,neck,Hex(0x293249));
            Quad(tail-edge*.35f,tail+edge*.35f,neck+edge,neck-edge,Hex(0x47536A));
            Quad(neck-edge,neck+edge,shoulder+edge,shoulder-edge,Hex(0x192338));
            Quad(neck,neck+edge*.92f,shoulder+edge*.92f,shoulder,Hex(0x748397));
            Quad(shoulder-edge,shoulder+edge,fuse+edge*.66f,fuse-edge*.66f,Hex(0xFF5520));
            Tri(fuse-edge*.66f,fuse+edge*.66f,tip,Hex(0xFFE37E));
        }
    }
}
