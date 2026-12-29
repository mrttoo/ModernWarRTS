using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        static float ImpactSize(in Blast hit)
        {
            if(hit.AircraftCrash)return hit.destroyed==Kind.Fighter?1.54f:1.35f;
            float standard=Clamp(.54f+.0075f*hit.power,.79f,1.3f);
            return hit.weapon switch
            {
                Kind.Heavy=>Max(1.26f,standard),
                Kind.Destroyer=>Max(1.37f,standard),
                _=>standard
            };
        }

        void SurfaceImpact(in Blast hit,float age,bool far)
        {
            if(age<0||age>=hit.Lifetime)return;
            float size=ImpactSize(hit);
            if(stage!=StrategyScene)size*=.83f;
            var p=hit.p;
            p.y=hit.groundY+.042f;
            if(hit.sea)
            {
                p.y+=.39f*SeaWaves.Height(p,clock);
                WaterImpact(p,size,hit.seed,age,far);
                return;
            }
            if(age<.76f)
            {
                var dust=new Discharge{ground=p,scale=size*1.35f,seed=hit.seed};
                BlastDust(dust,age/.76f,hit.snow,far);
            }
            // Keep the fire visible above a direct hit on a vehicle, while
            // dust and debris always start at the terrain under the shell.
            var core=p+Vector3.up*Clamp(hit.p.y-p.y,.1f*size,.39f*size);
            ImpactSmoke(core,size,hit.seed,age,hit.Lifetime,far);
            if(age<.69f)Fireball(core,size,hit.seed,age,far);
            if(age<1.12f)Stones(p,size,hit.seed,age,far);
            if((hit.AircraftCrash||UnitModel.IsHeavyCannon(hit.weapon))&&age<.83f)
                HeavyImpact(p,core,size,age,hit.seed,hit.snow,far);
        }

        void ImpactSmoke(Vector3 p,float size,float seed,float age,float duration,bool far)
        {
            int count=far?5:15;
            for(int i=0;i<count;i++)
            {
                float phase=seed+i*2.4f;
                float delay=(far?.136f:.056f)*i;
                float t=(age-delay)/(duration-delay);
                if(t<=0||t>=1)continue;
                float spread=1-Pow(1-t,6);
                float height=t*(1.88f+.5f*Cos(phase))+.23f*spread;
                var center=p+size*(Radial(phase)*spread*(.36f+.17f*Sin(phase*7))+
                    Vector3.up*height-Vector3.right*(t*t*.61f));
                float radius=size*(.115f+spread*.187f+t*.14f)*(1+.24f*Sin(phase*3));
                var soot=Color.Lerp(Hex(i%3==0?0x3D3B41:0x15161A),Hex(0x696871),t*t);
                soot.a=.77f*SmoothStep(0,1,t*12)*SmoothStep(1,0,(t-.25f)/.75f);
                if(far)pen.MapSmoke(center,radius,soot);
                else
                {
                    pen.Glow(center,radius*1.36f,soot);
                    pen.Puff(center,radius,phase+t*.94f,soot);
                    soot.a*=.62f;
                    pen.Puff(center+Radial(phase+t*3)*radius,radius*.53f,phase-t,soot);
                }
            }
        }

        void Fireball(Vector3 p,float size,float seed,float age,bool far)
        {
            float flash=Clamp01(1-age/.32f);
            float grow=1-Exp(-age*14);
            if(flash>0)Illuminate(p,size*1.3f*flash*flash);
            if(!far)pen.Glow(p,size*(.76f+grow*.63f),Hex(0xFF7413,.67f*(1-age/.69f)));
            for(int i=0;i<(far?4:9);i++)
            {
                float a=seed+i*2.4f;
                float f=age/(.54f+.145f*Sin(a*7));
                if(f>=1)continue;
                float heat=1-f*f;
                float rise=Sin(PI*f)*(.41f+.18f*Cos(a*3));
                var q=p+size*(Radial(a)*(.32f*grow)+Vector3.up*rise);
                float r=size*(.17f+.14f*grow)*heat;
                if(!far)
                {
                    pen.Puff(q,r,a+2*f,Hex(0xFB4106,heat));
                    pen.Puff(q-Vector3.up*(r*.27f),r*.71f,-a,Hex(0xFFA20C,heat));
                }
                pen.Flame(q,r*.85f,r*(1.55f+.63f*Sin(a*5+age*19)),r*.63f*Cos(a+age*11),heat);
            }
            if(flash<=0)return;
            float hot=size*(.39f+.27f*grow)*flash;
            if(far)pen.MapFlash(p,hot);
            else pen.Pop(p,hot,age*4);
        }

        void Stones(Vector3 p,float size,float seed,float age,bool far)
        {
            for(int i=0;i<(far?6:19);i++)
            {
                float a=seed+2.4f*i;
                float flight=.58f+.24f*Sin(a*7);
                float f=age/flight;
                if(f>=1.36f)continue;
                // One low bounce with reduced horizontal speed.
                float arc=f<1?f*(1-f):(f-1)*(1.36f-f);
                float travel=Min(1,f)+Max(0,f-1)*.48f;
                float radius=size*(.045f+.021f*Cos(a*3));
                var q=p+size*(Radial(a)*travel*(1.42f+.47f*Sin(a*4))+
                    Vector3.up*(7.9f*flight*flight*arc));
                q.y+=radius;
                float fade=SmoothStep(1,0,(f-1)/.36f);
                if(!far&&f<.44f)
                    pen.Wisp(Vector3.Lerp(p,q,.51f),q,radius*.72f,Hex(0xE3AD67,.76f*(1-f*2)));
                pen.Chip(q,radius,a+age*(8+i),Hex(i%3==0?0x83766A:0x4F463F,fade));
            }
        }

        void WaterImpact(Vector3 p,float size,float seed,float age,bool far)
        {
            if(age<1&&seaHitCount<seaHits.Length)
                seaHits[seaHitCount++]=new Vector4(p.x,p.z,age,size*.55f);
            float f=age/1.44f;
            float radius=size*(.16f+1.69f*(1-Pow(1-f,2)));
            float wash=1-f*f;
            pen.Ring(p,radius,.056f*size*wash,Hex(0xCEFCFF,.85f*wash),.084f*wash,far?12:38);
            if(!far)pen.Ring(p,radius*.81f,.034f*size*wash,Hex(0x76E6F8,.63f*wash),0,28);
            // Foam stays on the moving surface as the jet collapses.
            int count=far?10:32;
            for(int i=0;i<count;i++)
            {
                float a=seed+i*(PI*2/count);
                var dir=Radial(a);
                var q=p+dir*radius*(.88f+.11f*Sin(a*7));
                q.y+=.028f;
                float r=size*(.09f+.12f*Sin(PI*f))*(1+.44f*Cos(a*5));
                var foam=Hex(i%2==0?0xF3FFFF:0x94ECFA,.72f*wash);
                var tangent=Vector3.Cross(dir,Vector3.up)*r;
                pen.Line(q-tangent,q+tangent+dir*r*.24f,r*.58f,foam);
                if(!far)
                {
                    pen.Wisp(q-dir*r*2,q,r*.68f,foam);
                    pen.Glow(q,r*1.65f,Hex(0xBBFFFF,.36f*wash));
                }
            }
            if(age>1.23f)return;
            for(int i=0;i<(far?4:10);i++)
            {
                float a=seed+i*2.4f;
                float t=age/(i==0?1.07f:.75f+.19f*Sin(a*5));
                if(t>=1)continue;
                float lift=(1-Exp(-11*t))*(1-t*t);
                float height=size*lift*(i==0?2.55f:1.62f+.64f*Cos(a*3));
                var dir=Radial(a);
                var root=p+dir*size*(i==0?0:.16f+.28f*t);
                var spread=dir*size*lift*(i==0?.09f:.32f+.72f*t);
                var top=root+Vector3.up*height+spread;
                float width=size*(i==0?.36f:.19f)*(1-t*.56f);
                pen.WaterJet(root,top,spread,width,1-t*t);
                if(far)continue;
                for(int j=0;j<6;j++)
                {
                    float phase=a+j*2.4f;
                    float u=Repeat(t*1.74f+j*.173f,1);
                    var edge=Vector3.Lerp(root,top,.36f+.64f*u)-spread*(u*(1-u)*.72f);
                    var wave=Radial(phase)*width*(.38f+.7f*u);
                    var drop=edge+wave+Vector3.up*(u*u*width*1.74f);
                    pen.Wisp(edge-wave*.44f-Vector3.up*(height*.23f),drop,width*.24f,
                        Hex(0xE3FDFF,.8f*(1-t*t)));
                    pen.Puff(drop,width*(.36f-.25f*u),phase+t,Hex(0xF2FFFF,.84f*(1-t*t)));
                }
            }
            for(int i=0;i<(far?8:30);i++)
            {
                float a=seed+i*2.4f;
                float t=age/(.9f+.32f*Cos(a*3));
                if(t>=1)continue;
                var velocity=Radial(a)*(1.59f+.56f*Sin(a*4));
                float arc=4.3f+2.35f*Cos(a*3);
                var q=p+size*t*(velocity+Vector3.up*(arc*(1-t)));
                var tangent=velocity+Vector3.up*(arc*(1-2*t));
                float r=size*(.025f+.021f*(1-t));
                pen.Wisp(q-size*tangent*.087f,q,r,Hex(0xB7F5FF,1-t*t));
                pen.Puff(q,r,a+t,Hex(0xFFFFFF,1-t*t));
            }
        }
    }

    sealed partial class Signals
    {
        // The base stays upright while the outer sheets peel away at the crest.
        internal void WaterJet(Vector3 root,Vector3 crest,Vector3 spread,float width,float alpha)
        {
            var span=right*width;
            var neck=Vector3.Lerp(root,crest,.56f)-spread*.21f;
            var left=neck-span*.64f;
            var rim=neck+span*.55f;
            Quad(root-span,root+span,rim,left,Hex(0x43BDE6,.59f*alpha));
            Tri(root+span,left,root-span,Hex(0x9EEBFF,.54f*alpha));
            Tri(left,rim,crest+span*.31f,Hex(0x8AE9FF,.71f*alpha));
            Wisp(root,crest-span*.47f,width*.66f,Hex(0xCEF9FF,.82f*alpha));
            Wisp(root+span*.45f,crest+span*.12f,width*.4f,Hex(0xF0FFFF,.88f*alpha));
            Glow(crest,1.44f*width,Hex(0xCBFAFF,.53f*alpha));
        }
    }
}
