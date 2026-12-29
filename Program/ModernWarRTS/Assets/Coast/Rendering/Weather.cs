using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        // Keep the deployment phase continuous when the battle clock starts.
        float weatherStart;
        static readonly float[] windStrength={.55f,.68f,1,.79f,.91f,.57f,.73f,.95f,.84f,1};
        bool Snow=>stage>=16&&stage<=20;
        float WindSign=>stage is 12 or 14 or 17 or 19?1:-1;
        void Weather(bool planning,bool surge=false,float after=0)
        {
            if(stage<11||stage>20)return;
            bool snow=Snow;
            if(planning)weatherStart=clock;
            float t=(planning?clock:weatherStart+playTime+after)+stage*3.71f;
            float peak=windStrength[stage-11];
            float swell=.5f+.5f*Sin(t*1.53f);
            float power=(.55f+.45f*swell)*peak;
            float opacity=(planning?.52f:1)*(.55f+.45f*power);
            float sign=WindSign;
            // Integral of the wind speed keeps existing flakes continuous as a gust passes.
            float drift=sign*((1.75f+peak*1.46f)*t-.51f*peak*Cos(1.53f*t));
            int count=RoundToInt((snow?505:312)*(.52f+.48f*peak));
            for(int i=0;i<count;i++)
            {
                float seed=i*2.39996f;
                float layer=Repeat(.39117f*i,1);
                float size=.012f+.03f*layer*layer;
                float speed=.58f+.54f*layer;
                float x=Repeat(i*8.8323f+drift*speed+.16f*Sin(seed+t*2),21)-5;
                float z=Repeat(i*6.73211f+.37f*Cos(seed+t),19)-9;
                float f=Repeat(i*.754877f-t*(.14f+.138f*layer),1);
                float h=snow?f*5.3f:.08f+layer*layer*2.4f+.24f*Sin(t*3+seed);
                if(h<.015f)continue;
                var p=new Vector3(x,h,z);
                float fade=opacity*(snow?Clamp01(Min(f,1-f)*9):.85f);
                if(snow&&i%3==0)
                {
                    pen.Burst(p,size*1.16f,Hex(0xF6FDFF,fade),3,t*2+seed,.66f);
                    if(i%15==0)pen.Glow(p,size*3,Hex(0xCAF4FF,fade*.36f));
                }
                else
                {
                    float span=size*(snow?3.8f:8)*(1+power);
                    var trail=new Vector3(sign,snow?-.54f:.12f*Cos(t*3+seed),0)*span;
                    pen.Wisp(p-trail,p,size*.61f,Hex(snow?0xF3FDFF:i%4==0?0xB6712F:0xFFE3A1,fade));
                }
            }

            // Close flakes and grains cross the upper air in front of the units.
            // Project them at several depths, behind HUD labels and fire trails.
            var lens=cam.transform;
            float half=Tan(cam.fieldOfView*Deg2Rad*.5f);
            int near=RoundToInt((snow?146:92)*(.61f+.39f*peak));
            for(int i=0;i<near;i++)
            {
                float layer=Repeat(i*.416953f,1);
                float a=i*2.4f;
                float f=Repeat(i*.67137f+drift*(.079f+layer*.051f),1);
                float v=Repeat(i*.39017f-(snow?t*(.162f+layer*.158f):.037f*Sin(t*2+a)),1);
                float fade=opacity*Clamp01(17*Min(Min(v,1-v),Min(f,1-f)));
                float depth=(planning?12:25)*(1-layer*.3f);
                float height=depth*half*2;
                var q=lens.position+lens.forward*depth+
                    (lens.right*((f-.5f)*cam.aspect)+lens.up*(v-.5f))*height;
                float r=height*(.00125f+.00345f*layer*layer);
                if(snow&&i%3!=1)
                {
                    pen.Glow(q,r*3,Hex(0x89CFFF,.42f*fade));
                    pen.Burst(q,r,Hex(0xFFFFFF,fade),3,t*2+a,.63f);
                    if(i%7==0)pen.Burst(q,r*2.1f,Hex(0xEDFFFF,fade*.92f),4,a+t*.64f,.17f);
                }
                else
                {
                    float dy=snow?-.42f:.14f*Sin(a+t*2);
                    var along=(lens.right*sign+lens.up*dy)*r*(snow?6:11)*(1+power);
                    pen.Wisp(q-along,q,r*.63f,Hex(snow?0xF9FFFF:0xFFE3A0,.83f*fade));
                    if(!snow&&i%3==0)pen.Chip(q,r*.8f,t*4+a,Hex(0xD18D36,.87f*fade));
                }
            }

            // Low ribbons of sand or powder peel off the ground in layers.
            // Keep the dense part of each bank at the edges of the playing field.
            for(int i=0;i<15;i++)
            {
                float phase=i*2.4f;
                float u=Repeat(i*.618f+sign*t*(.128f+.021f*(i%4)),1);
                float z=i%3==0?6.2f+Sin(phase)*1.4f:i%3==1?-3.8f+Sin(phase)*1.3f:Sin(phase)*2;
                float alpha=opacity*Clamp01(5*Min(u,1-u))*(i%3==2?.57f:1);
                var head=new Vector3(u*22-5,.23f+.17f*Cos(phase+t*2),z);
                var previous=head;
                for(int j=1;j<=12;j++)
                {
                    float k=j/12f;
                    var q=head+new Vector3(-sign*k*(2+2.6f*peak),
                        k*(.14f+.21f*Sin(phase+5*k+t)),k*.55f*Cos(phase+k*4+t));
                    float shape=Sin(k*PI);
                    pen.Line(previous,q,.042f*shape,Hex(snow?0xF4FFFF:0xFFECB4,.67f*alpha*shape),true);
                    if(j%2==0)
                    {
                        var c=q+Vector3.up*.105f;
                        pen.Puff(c,(.19f+.36f*shape)*(i%3==2?.65f:1),phase+k+t*.61f,
                            Hex(snow?0xD4F5FF:0xFFC366,alpha*shape*(snow?.17f:.3f)));
                        pen.Glow(c,.77f*shape,Hex(snow?0xE1F7FF:0xFFA832,.15f*alpha));
                    }
                    previous=q;
                }
            }
            if(!snow)
            {
                // A curling front lifts sand from the hot foreground rocks.
                for(int i=0;i<6;i++)
                {
                    float f=Repeat(i*.618f+t*.185f,1);
                    float alpha=opacity*Sin(PI*f);
                    var p=new Vector3(5.5f+sign*(f-.5f)*19,.19f+.2f*Sin(PI*f),-3.46f+1.28f*Sin(i*4.53f));
                    for(int j=0;j<10;j++)
                    {
                        float k=j*.1f;
                        var center=p+new Vector3(-sign*k*2.14f,.29f*Sin(k*PI)+.12f*Sin(j*4+t*3),.19f*Cos(j));
                        float w=Sin(PI*k)*alpha;
                        pen.Puff(center,.22f+.32f*Sin(PI*k),t+j,Hex(j%2==0?0xE38733:0xFFC15A,.39f*w));
                        pen.Wisp(center-Vector3.right*sign*.93f,center,.032f,Hex(0xFFF0B9,w));
                    }
                }
            }
            if(!surge)return;
            for(int i=0;i<68;i++)
            {
                float f=Repeat(i*.618f+t*.81f,1);
                var q=new Vector3(15-21*f,3.6f-3*f,Repeat(i*5.213f,15)-7);
                pen.Wisp(q+new Vector3(.55f,.13f,0),q,.018f,Hex(0xBDFAFF,.84f*Sin(PI*f)));
            }
        }
    }
}
