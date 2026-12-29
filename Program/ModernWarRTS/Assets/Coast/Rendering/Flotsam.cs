using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        // Keep only water-space coordinates when the original ship is removed.
        struct DriftField
        {
            internal Vector3 center,along,across;
            internal float birth,scale,plunge,phase;
        }
        const float FloatSeconds=10;
        readonly List<DriftField> flotsam=new(32);

        void StartFlotsam(SinkingShip ship)
        {
            if(flotsam.Count==32)flotsam.RemoveAt(0);
            var center=ship.origin+ship.drift;
            center.y=ship.water;
            flotsam.Add(new DriftField{
                center=center,along=ship.heading*Vector3.right,across=ship.heading*Vector3.forward,
                scale=ship.actor.T.localScale.x,birth=ship.birth,phase=ship.seed*1.37f,
                plunge=ship.fireSeconds+FinalPlungeSeconds
            });
        }

        void DrawFlotsam(float now,StrategyMatch match)
        {
            for(int i=flotsam.Count-1;i>=0;i--)
            {
                var field=flotsam[i];
                float age=now-field.birth;
                float left=field.plunge+FloatSeconds-age;
                if(left<=0){flotsam.RemoveAt(i);continue;}
                var screen=cam.WorldToViewportPoint(field.center);
                if(screen.z<0||screen.x<-.4f||screen.x>1.4f||screen.y<-.55f||screen.y>1.55f)continue;
                bool far=projection.Level(field.center,1.35f*field.scale,1)==2;
                for(int j=0;j<(far?5:10);j++)
                {
                    float phase=field.phase+j*2.4f;
                    float release=j<3?.96f+j*1.06f:field.plunge-3.6f+(j-3)*.46f;
                    float t=age-release;
                    if(t<=0)continue;
                    float fade=SmoothStep(0,1,t/.48f)*SmoothStep(0,1,(left-j*.18f)/1.52f);
                    if(fade<=0)continue;
                    var direction=field.along*Cos(phase)+field.across*Sin(phase);
                    float spread=.43f+.58f*(1-Exp(-t*.74f))+.016f*t+.17f*Sin(phase*4);
                    var p=field.center+field.scale*(direction*spread-field.along*(.022f*t)+
                        field.across*(.065f*Sin(phase+t*.83f)));
                    if(GroundBelow(p,match)>=0)continue;
                    p.y+=.026f+.39f*SeaWaves.Height(p,clock);
                    float size=field.scale*(.94f+.24f*Cos(phase*7));
                    float angle=phase+Sin(t*.81f+phase)*.23f+t*.087f;
                    float pulse=Repeat(t*.61f+j*.38f,1);
                    if(!far)pen.Ring(p,(.076f+.17f*pulse)*size,.012f*size,
                        Hex(0xE8FCFF,.57f*(1-pulse)*fade),0,12);
                    pen.FloatingScrap(p,angle,size,fade,j%4,far);
                }
            }
        }
    }

    sealed partial class Signals
    {
        internal void FloatingScrap(Vector3 p,float angle,float size,float fade,int variant,bool far)
        {
            var axis=new Vector3(Cos(angle),0,Sin(angle));
            var normal=Vector3.Cross(axis,Vector3.up);
            float length=variant==0?.17f:variant==2?.115f:.134f;
            var x=axis*(length*size);
            var z=normal*((variant==0?.038f:.068f)*size);
            var rise=Vector3.up*(.026f*size);
            var edge=Hex(0x192637,fade);
            if(variant==3&&!far)
            {
                Ring(p,.087f*size,.047f*size,Hex(0xFF6826,fade),0,14);
                for(int j=0;j<4;j++)
                {
                    var spoke=j%2==0?axis:normal;
                    spoke*=j<2?size:-size;
                    Line(p+spoke*.045f,p+spoke*.088f,.033f*size,Hex(0xFFEDCC,fade));
                }
                return;
            }
            var a=p-x-z;
            var b=p+x-z;
            var c=p+x*.68f+z;
            var d=p-x+z;
            Quad(a,b,c,d,edge);
            if(far)return;
            Quad(a,b,b+rise,a+rise,edge);
            Quad(d,c,c+rise,d+rise,edge);
            Quad(a+rise,b+rise,c+rise,d+rise,Hex(variant==0?0x947053:variant==1?0x48536A:0x8896A5,fade));
            Quad(a+rise,b+rise,b+rise+z*.23f,a+rise+z*.23f,Hex(0xBCC7CB,fade));
            Line(p-x*.48f-z+rise,p-x*.48f+z+rise,.029f*size,Hex(variant==2?0xF3BC54:0x2D3644,fade));
        }
    }
}
