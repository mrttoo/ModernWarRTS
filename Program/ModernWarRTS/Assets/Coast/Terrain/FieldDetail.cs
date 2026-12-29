using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        void Beacon(Vector3 p,float h)
        {
            using var lod=scenery.Include(Batch.Near|Batch.Mid);
            Tube(p,p+Up*h*.16f,.125f*h,.105f*h,0x324158,8);
            Tube(p+Up*h*.15f,p+Up*h*.86f,.047f*h,.036f*h,0x505F71,8);
            Tube(p+Up*h*.85f,p+Up*h*.89f,.097f*h,.099f*h,0x2C374B,8);
            Tube(p+Up*h*.89f,p+Up*h*1.08f,.077f*h,.087f*h,0xFFF4B4,8);
            Tube(p+Up*h*1.08f,p+Up*h*1.17f,.12f*h,.039f*h,0x355379,8);
        }

        void Shingle(Vector3 p,float size,int sand,int rock)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int k=0;k<6;k++)
            {
                var q=p+Axis(k*2.4f+p.z)*size*(.19f+.09f*k);
                float r=size*(.075f+.037f*(k%4));
                Tube(q,q+Up*r*.73f,r,r*.79f,k%2==0?sand:rock,6,k);
                Tube(q+Up*r*.73f,q+Up*r,r*.79f,r*.31f,k%2==0?sand:rock,6,k);
            }
        }
        // All seams are at the board's nominal height. Only the middle of
        // the outer strip varies in elevation, leaving the unit pads level.
        void GroundFacet(Vector3 p,Vector3 a,Vector3 b,int tint,float gain,bool paved)
        {
            using(floor.Include(Batch.Mid|Batch.Far))floor.Tri(p,p+a,p+b,Tint(tint,gain));
            using var lod=floor.Include(Batch.Near);
            var innerA=p+a*.55f;var innerB=p+b*.55f;
            float seed=p.x*17.73f+p.z*13.65f+a.x*15.3f+a.z*7.8f;
            float variation=paved?.012f:.045f;
            floor.Tri(p,innerA,innerB,Tint(tint,gain));
            for(int i=0;i<3;i++)
            {
                var l=Vector3.Lerp(innerA,innerB,i/3f);var r=Vector3.Lerp(innerA,innerB,(i+1)/3f);
                var left=p+Vector3.Lerp(a,b,i/3f);var right=p+Vector3.Lerp(a,b,(i+1)/3f);
                var facet=Vector3.Lerp((left+right)*.5f,(l+r)*.5f,.41f+.16f*Cos(seed+i));
                if(!paved)facet-=Up*(.002f+.003f*Abs(Sin(seed+i)));
                float value=gain*(1+variation*Sin(seed*3.9f+i*6.7f));
                floor.Tri(l,left,facet,Tint(tint,value));
                floor.Tri(left,right,facet,Tint(tint,value*(1-variation*.65f)));
                floor.Tri(right,r,facet,Tint(tint,gain*(1+variation*Cos(seed+i))));
                floor.Tri(r,l,facet,Tint(tint,gain));
            }
        }

        // Faceted shoulders run slightly outside the exposed shoreline and blend
        // into both ends of a hex edge. They never replace the underlying water.
        void BankFace(Vector3 p,Vector3 a,Vector3 b,int rock,int cap,float depth,float spread)
        {
            using var lod=scenery.Include(Batch.Near|Batch.Mid);
            var n=(a+b).normalized;
            Vector3 Point(int j,int tier)
            {
                float t=j*.125f;
                var basePoint=p+Vector3.Lerp(a,b,t);
                float v=.5f+.5f*Sin(basePoint.x*35+basePoint.z*17);
                float reach=tier switch {0=>0,1=>.33f,2=>.57f,_=>1};
                float y=tier switch {0=>-.015f,1=>-depth*(.13f+.1f*v),2=>-depth*(.48f+.14f*v),_=>-depth};
                return basePoint+n*(spread*reach*(.36f+.64f*v)*Sin(PI*t))+Up*y;
            }
            for(int j=0;j<8;j++)
            {
                var a0=Point(j,0);var b0=Point(j+1,0);
                for(int tier=1;tier<=3;tier++)
                {
                    var a1=Point(j,tier);var b1=Point(j+1,tier);
                    int color=tier==1?cap:rock;
                    float shade=1.1f-tier*.115f+.079f*Sin(j*7.9f+p.x);
                    scenery.Tri(a0,a1,b1,Tint(color,shade));
                    scenery.Tri(a0,b1,b0,Tint(color,shade+.071f));
                    a0=a1;b0=b1;
                }
            }
        }

        void Pavement(Vector3 p,float s,bool worn)
        {
            using var lod=scenery.Include(Batch.Near);
            int frame=worn?0x826A56:0x667886;
            for(int i=-1;i<=1;i+=2)
            {
                var q=p+P(.219f*i,0,.003f)*s;
                Box(q,.009f*s,.005f*s,.72f*s,frame);
                Box(p+P(0,.283f*i,.003f)*s,.586f*s,.005f*s,.009f*s,frame);
                for(int j=-1;j<=1;j+=2)
                    Box(q+P(.042f*j,.306f*i,.003f)*s,.025f*s,.006f*s,.025f*s,0xCED4D1);
            }
            if(Sin(p.x*7+p.z)>.25f)
            {
                var q=p+P(.083f,.351f,.006f)*s;
                Box(q,.19f*s,.012f*s,.086f*s,frame);
                for(int j=-2;j<=2;j++)
                    Box(q+P(.032f*j,0,.007f)*s,.018f*s,.006f*s,.064f*s,0x2F3E47);
            }
        }

        void Drift(Vector3 p,float size,bool snow)
        {
            using var lod=scenery.Include(Batch.Near|Batch.Mid);
            var d=Axis(.27f*Sin(p.x*3.7f));var side=Vector3.Cross(d,Up);
            int crest=snow?0xF6FCFF:0xFFE198;
            int shade=snow?0xB3D6EE:0xD39955;
            for(int row=0;row<3;row++)
            {
                var q=p+size*side*(row-1)*.067f;
                Vector3 Edge(int i,int offset)
                {
                    float u=i/6f,profile=Sin(PI*u);
                    return q+size*(d*((u-.5f)*(.46f-row*.074f))+side*(profile*(.044f+.03f*offset))
                        +Up*(offset==0?.003f+.019f*profile:.001f));
                }
                for(int j=0;j<6;j++)
                {
                    var a=Edge(j,0);var b=Edge(j+1,0);
                    scenery.Quad(Edge(j,-1),a,b,Edge(j+1,-1),Tint(shade));
                    scenery.Quad(a,Edge(j,1),Edge(j+1,1),b,Tint(crest));
                }
            }
        }

        void LaneDetail(Vector3 a,Vector3 b,float width,bool city)
        {
            using var lod=scenery.Include(Batch.Near);
            var verge=Vector3.Cross(b-a,Up).normalized;
            for(int s=-1;s<=1;s+=2)
            {
                var lane=verge*(width*s);
                var offset=lane*.325f+Up*.013f;
                Beam(Vector3.Lerp(a,b,.27f)+offset,b+offset,.021f,.003f,city?0x394750:0x986736);
                for(int j=0;j<4;j++)
                {
                    var start=Vector3.Lerp(a,b,.23f+j*.19f);
                    var end=Vector3.Lerp(a,b,.41f+j*.19f);
                    var edge=lane*.507f+Up*.012f;
                    Beam(start+edge,end+edge,.027f,.019f,city?j==2?0xF3AF25:0xA7B1B5:j==2?0xB98C53:0xD4AE74);
                }
            }
        }

        void Trestle(Vector3 p,bool strategy)
        {
            using var lod=scenery.Include(Batch.Near|Batch.Mid);
            for(int s=-1;s<=1;s+=2)
            {
                int count=strategy?8:4;
                Vector3 Rail(int j)
                {
                    float t=(j/(float)count-.5f)*(strategy?1.72f:.828f);
                    return p+P(t,s*(strategy?.31f:.417f-.45f*Abs(t)));
                }
                for(int j=0;j<=count;j++)
                {
                    var basePoint=Rail(j);
                    float h=strategy?.179f:.093f;
                    Tube(basePoint-Up*.102f,basePoint+Up*h,.019f,.019f,strategy?0x63788D:0x73462D,7);
                    Tube(basePoint+Up*h,basePoint+Up*(h+.016f),.023f,.019f,0xFFBB33,8);
                    if(j==count)continue;
                    var next=Rail(j+1);
                    Beam(basePoint+Up*h,next+Up*h,.024f,.021f,strategy?0xD4DFE1:0xE2B16E);
                    Beam(basePoint-Up*.089f,next-Up*.018f,.032f,.031f,0x625140);
                    if(strategy)Beam(basePoint+Up*.138f,next+Up*.138f,.013f,.014f,0x5E777C);
                }
            }
        }
    }
}
