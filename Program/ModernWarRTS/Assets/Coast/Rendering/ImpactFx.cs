using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        readonly Vector4[] flashes=new Vector4[4], seaHits=new Vector4[4];
        int seaHitCount;
        void Illuminate(Vector3 point,float energy)
        {
            int dimmest=0;
            for(int i=1;i<flashes.Length;i++)
                if(flashes[i].w<flashes[dimmest].w)dimmest=i;
            if(energy>flashes[dimmest].w)
                flashes[dimmest]=new Vector4(point.x,point.y,point.z,energy);
        }
        static Vector3 Radial(float angle)=>new(Cos(angle),0,Sin(angle));

        void ImpactFx(Blast e,float t)
        {
            if(e.bullet){RifleImpact(e,t,false);return;}
            if(e.surface){SurfaceImpact(e,t,false);return;}
            e.Dimensions(stage==StrategyScene?1.7320508f:1,out float r,out float reach);
            Vector3 p=e.p;
            bool small=r<.2f;
            if(!small)
            {
                if(t<.35f)Illuminate(p+Vector3.up*.18f,r*2.2f*Pow(1-t/.35f,2));
                if(e.sea&&t>=0&&t<1&&seaHitCount<seaHits.Length)
                    seaHits[seaHitCount++]=new Vector4(p.x,p.z,t,r);
                Vector3 ground=new(p.x,e.sea?(stage==StrategyScene?-.105f:-.012f):e.groundY+.046f,p.z);
                if(!e.air&&t<.54f)
                {
                    float f=t/.54f;
                    if(reach==0)reach=r*2.27f;
                    float wave=Lerp(r*.36f,reach,1-Pow(1-f,3));
                    pen.Ring(ground,wave,r*(.17f-.16f*f),
                        Hex(e.sea?0xD9FFFF:0xFFDE77,.79f*(1-f)),.096f*(1-f),21);
                    pen.Ring(ground,wave*.8f,.021f,Hex(e.sea?0x75F7FF:0xFFF6C9,.46f*(1-f)),0,18);
                }
                if(e.sea)Splash(ground,r,e.seed,t);
                float smoke=t/(e.kill?1.36f:1.04f);
                // Dark, expanding outer lobes give way to lighter rising smoke.
                for(int i=0;i<10;i++)
                {
                    float a=e.seed+2.4f*i;
                    float rise=.72f+.31f*Sin(a*5);
                    float grow=1-Exp(-smoke*6);
                    Vector3 q=p+r*(Radial(a)*grow*(.46f+.31f*Cos(a*3))+
                        Vector3.up*(smoke*2.37f*rise+grow*.21f)-Vector3.right*(smoke*smoke*.88f));
                    float alpha=SmoothStep(0,1,t*12)*SmoothStep(1,0,(smoke-.19f)/.81f);
                    var soot=Color.Lerp(Hex(i%2==0?0x412D3A:0x6B4641),Hex(0xADA499),smoke);
                    soot.a=alpha*.93f;
                    pen.Puff(q,r*grow*(.33f+smoke*.33f+.12f*Cos(i*7)),a+smoke*.68f,soot);
                }
                // Hot core and rolling facets cool independently of the debris.
                for(int j=0;j<8;j++)
                {
                    float life=t/(.32f+.16f*Abs(Sin(j*11+e.seed)));
                    if(life>=1)continue;
                    float a=j*2.4f+e.seed;
                    var dir=Radial(a)+Vector3.up*(.51f+.46f*Sin(a*7));
                    var q=p+dir*(r*(.19f+.78f*life));
                    float sz=r*(.33f+.14f*Cos(a*3))*Sin(PI*(.15f+.85f*life));
                    pen.Puff(q,sz,a+life,Hex(0xFA4211,1-life*life));
                    pen.Puff(q-Vector3.up*(sz*.14f),sz*.75f,-a-life,
                        Hex(life>.52f?0xFF8214:0xFFCC19,1-life*life));
                }
            }
            float duration=small?.157f:.298f;
            if(t<duration)
            {
                float k=t/duration;
                pen.Glow(p,r*(2.44f+k),Hex(0xFF8511,.64f*(1-k)));
                pen.Pop(p,r*(.69f+.23f*Sin(PI*k))*(1-k*k),k);
            }
            int count=small?4:e.kill?20:12;
            for(int j=0;j<count;j++)
            {
                float a=e.seed+j*2.4f;
                float life=t/(small?.19f:(.51f+.28f*Cos(a*4)));
                if(life>=1)continue;
                var radial=Radial(a);
                Vector3 v=radial*(1.42f+.62f*Sin(j*7))+Vector3.up*(1.23f+.87f*Cos(a*3));
                var q=p+r*(v*life*1.75f-Vector3.up*(3.2f*life*life));
                if(q.y<.025f)continue;
                var tangent=v*1.75f-Vector3.up*(6.4f*life);
                if(!small&&j%3==0)
                    pen.Chip(q,r*.098f*(1-life*.51f),a+life*9,Hex(0x443942,1-life*life));
                else
                {
                    pen.Ray(q-tangent.normalized*(r*(.61f-.49f*life)),q,r*.048f,Hex(0xFF9310,1-life));
                    pen.Glow(q,r*.17f,Hex(0xFFC12D,.73f*(1-life)));
                }
            }
        }
        void Splash(Vector3 ground,float r,float seed,float t)
        {
            float f=t/.79f;
            if(f>=1)return;
            for(int i=0;i<15;i++)
            {
                float a=seed+i*2.4f;
                var dir=Radial(a);
                var basePoint=ground+dir*r*(.41f+f*1.23f);
                float h=r*(1.24f+.69f*Sin(a*7))*4*f*(1-f);
                var tip=basePoint+(Vector3.up+dir*.31f)*h;
                pen.Ray(basePoint,tip,r*.105f*(1-f),Hex(0x76E7FF,.84f*(1-f)));
                pen.Puff(tip,r*.067f,a,Hex(0xE6FFFF,1-f*f));
                pen.Puff(basePoint,r*(.11f+.12f*f),a-f,Hex(0xC2FAFF,1-f));
            }
        }
    }
}
