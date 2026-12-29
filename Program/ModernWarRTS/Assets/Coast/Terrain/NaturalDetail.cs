using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        // Cylinders oriented along the actual branch, pipe or axle, including end caps.
        void Shaft(Vector3 a,Vector3 b,float r,float end,int color,int sides=8)
        {
            var d=(b-a).normalized;
            var u=Vector3.Cross(d,Abs(d.y)>.97f?Vector3.forward:Up).normalized;
            var v=Vector3.Cross(d,u);
            var prev=u;
            for(int i=1;i<=sides;i++)
            {
                float t=i*2*PI/sides;
                var n=u*Cos(t)+v*Sin(t);
                var lo=a+prev*r;var hi=a+n*r;
                var left=b+prev*end;var right=b+n*end;
                scenery.Quad(lo,hi,right,left,Tint(color));
                scenery.Tri(a,hi,lo,Tint(color,.75f));
                scenery.Tri(b,left,right,Tint(color,1.08f));
                prev=n;
            }
        }

        // A continuous rock face, with uneven strata, overhangs and a low sunlit crown.
        // Parameters are local so adding small features leaves the board RNG unchanged.
        void OutcropLayers(Vector3 p,float rx,float rz,float h,float phase,int rock,int crest,bool sandstone=false)
        {
            if(scenery.HasLod)
            {
                using var coarse=scenery.Include(Batch.Mid|Batch.Far);
                float r=(rx+rz)*.5f,topRadius=r*(sandstone?.68f:.35f);
                var lip=p+Up*(h*.86f);
                Tube(p,lip,r,topRadius,rock,7,phase);
                Tube(lip,p+Up*h,topRadius,topRadius*.67f,crest,7,phase);
            }
            using var lod=scenery.Include(Batch.Near);
            const int n=11;
            Vector3 Point(int i,int band)
            {
                float angle=phase-i*2*PI/n;
                float r=band switch {0=>1,1=>.94f,2=>.84f,3=>.87f,4=>.725f,5=>.77f,6=>.69f,_=>.47f};
                float y=band switch {0=>-.04f,1=>.19f,2=>.36f,3=>.415f,4=>.666f,5=>.735f,6=>.93f,_=>.986f};
                r*=1+.084f*Sin(angle*4+phase)+.07f*Cos(angle*3+band*.61f);
                if(!sandstone)r*=1-.53f*y*y;
                if(band>0)y+=(.061f*Sin(angle+phase)+.03f*Cos(angle*3))*(band>=6?.42f:1);
                return p+P(rx*(Cos(angle)*r+.11f*y),rz*Sin(angle)*r,h*y);
            }
            for(int k=0;k<n;k++)
            {
                int next=(k+1)%n;
                var a=Point(k,0);var b=Point(next,0);
                for(int j=1;j<=7;j++)
                {
                    var c=Point(next,j);var d=Point(k,j);
                    float tone=j switch {1=>.71f,2=>.93f,3=>.78f,4=>1.04f,5=>.88f,6=>.95f,_=>1.04f};
                    tone+=.064f*Sin(k*2.1f+j*.42f);
                    int tint=j>=7 || (sandstone&&j==5)?crest:rock;
                    scenery.Tri(a,b,c,Tint(tint,tone));
                    scenery.Tri(a,c,d,Tint(tint,tone+.055f));
                    a=d;b=c;
                }
                scenery.Tri(a,b,p+Up*h,Tint(crest,1+.045f*Sin(k*2f)));
            }
        }

        void Scree(Vector3 p,float r,int rock,int crest)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int j=0;j<5;j++)
            {
                float t=j*2.4f+p.x;
                float k=r*(.078f+.034f*(j%3));
                var q=p+Axis(t)*r*(.84f+.063f*j);
                Tube(q,q+Up*k*.72f,k,k*.75f,rock,6,t);
                Tube(q+Up*k*.72f,q+Up*k,k*.75f,k*.37f,crest,6,t);
            }
        }

        // Creased fronds are solid above and below, readable from a low ship camera.
        void Leaf(Vector3 stem,Vector3 mid,Vector3 tip,Vector3 side,int color)
        {
            var l=mid+side;var r=mid-side;
            var fold=mid+Up*(side.magnitude*.44f);
            var underside=mid-Up*(side.magnitude*.26f);
            scenery.Tri(stem,l,fold,Tint(color,.92f));
            scenery.Tri(fold,l,tip,Tint(color,1.14f));
            scenery.Tri(stem,fold,r,Tint(color,.81f));
            scenery.Tri(fold,tip,r,Tint(color));
            scenery.Tri(stem,underside,l,Tint(color,.63f));
            scenery.Tri(underside,tip,l,Tint(color,.74f));
            scenery.Tri(stem,r,underside,Tint(color,.59f));
            scenery.Tri(underside,r,tip,Tint(color,.67f));
        }

        void LeafSpray(Vector3 p,float size,float yaw,int color,int count)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int i=0;i<count;i++)
            {
                var axis=Axis(yaw+i*2.4f);
                var lateral=Vector3.Cross(axis,Up)*size;
                float rise=.24f+.19f*(i%3);
                Leaf(p,p+size*(axis*.52f+Up*(rise+.21f)),p+size*(axis+Up*rise),lateral*.22f,color);
            }
        }

        void PineSprays(Vector3 p,float radius,float h,float angle,int color,bool snowy)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int j=0;j<9;j++)
            {
                var d=Axis(angle-j*PI*2/9);
                var flank=Vector3.Cross(d,Up);
                var root=p+Up*(h*.59f)+d*(.19f*radius);
                var elbow=p+Up*(h*.24f)+d*(.71f*radius);
                var drop=p+d*(radius*(1.07f+.09f*Sin(angle+j*4)))-Up*h*.19f;
                Leaf(root,elbow,drop,flank*.253f*radius,color);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var dir=(d+flank*(.41f*sign)).normalized;
                    Leaf(Vector3.Lerp(root,elbow,.32f),elbow+flank*(radius*.176f*sign),
                        p+dir*.98f*radius-Up*.053f*h,flank*.162f*radius,color);
                }
                if(snowy)
                    Leaf(root+Up*h*.113f,elbow+Up*h*.102f,Vector3.Lerp(drop,elbow,.23f)+Up*.076f*h,
                        flank*.23f*radius,0xF1FBFF);
            }
        }

        void Bark(Vector3 p,float h,int color)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int i=0;i<7;i++)
            {
                var axis=Axis(i*2*PI/7+p.x);
                var foot=p+axis*h*.071f;
                var bend=p+axis*h*.055f+Up*h*.157f;
                var tip=p+axis*h*.046f+Up*h*(.267f+.043f*(i%3));
                var width=Vector3.Cross(axis,Up)*h*.021f;
                scenery.Tri(foot+width,foot-width,bend+axis*.019f*h,Tint(color,.77f));
                scenery.Tri(foot+width,bend+axis*.019f*h,tip,Tint(color,1.13f));
                scenery.Tri(foot-width,tip,bend+axis*.019f*h,Tint(color,.89f));
                if(i%2==0)LeafSpray(p+axis*.121f*h,h*.087f,i,0x72A92B,4);
            }
        }

        void Lianas(Vector3 p,float size,int index,int leaf)
        {
            using var lod=scenery.Include(Batch.Near);
            float a=index*2.4f;
            for(int i=0;i<3;i++)
            {
                var end=p+Axis(a+i*1.76f)*size*.218f+Up*(size*.152f);
                LeafSpray(end,size*.173f,a+1,leaf,6);
            }
            var outwards=Axis(a);
            var start=p+outwards*.252f*size+Up*.113f*size;
            var endPoint=start-Up*size*(.291f+.063f*(index%3));
            var elbow=endPoint-outwards*.057f*size+Up*.141f*size;
            Shaft(start,elbow,.009f*size,.008f*size,0x4C7121,5);
            Shaft(elbow,endPoint,.008f*size,.006f*size,0x658938,5);
            LeafSpray(elbow,size*.066f,a,0xA3C835,4);
            LeafSpray(endPoint,size*.072f,a,0x6AA82C,3);
        }
    }
}
