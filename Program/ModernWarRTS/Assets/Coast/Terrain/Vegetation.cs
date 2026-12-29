using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        int Stone() => stage == 4
            ? Pick(0x88919b,0x959aa8,0xa9a6a4)
            : Pick(0xb1a8a4,0xbba99c,0xa49ba0,0xd0c2b6);

        void RockGroup(Vector3 p,float size)
        {
            Scree(p,size,0x736D67,0xBAAFA2);
            OutcropLayers(p+P(-.44f,.32f)*size,.68f*size,.57f*size,.89f*size,p.x,0x948878,0xC2B7A5);
            Jewel(p, size, size*R(.78f,1.3f), size*.76f, Stone());
            Jewel(p+P(.79f,-.48f)*size,size*.55f,size*.53f,size*.56f,Stone(),6);
            Jewel(p+P(-.72f,-.59f)*size,size*.42f,size*.34f,size*.38f,Stone(),5);
        }

        void Bush(Vector3 p,float size)
        {
            using var lod=scenery.Include(Batch.Near|Batch.Mid);
            for(int j=0;j<6;j++)
            {
                var stem=p+size*(Axis(j*2.4f)*.78f+Up*.58f);
                LeafSpray(stem,.48f*size,j*1.41f,j%2==0?0x67A123:0xA4C635,5);
            }
            LeafSpray(p+Up*1.13f*size,.54f*size,p.x,0xACD339,6);
            Jewel(p,size,size*1.09f,size,Pick(0x508215,0x509725,0x7f9f20,0x6ca31d),7);
            for(int k=0;k<6;k++)
            {
                var offset=Axis(k*2.4f)*size*.68f;
                Jewel(p+offset+Up*(size*R(.03f,.29f)),size*.49f,size*R(.46f,.86f),size*.48f,
                    Pick(0x95b72e,0x6d9e20,0x86b528,0x649817),5);
            }
            Jewel(p+Up*.73f*size,size*.65f,size*.59f,size*.63f,0x91bf23,5);
        }

        // Broad articulated leaves are legible against the sand at battle zoom.
        void Fern(Vector3 p, float radius)
        {
            using var lod=scenery.Include(Batch.Near|Batch.Mid);
            Contact(p,radius*1.35f,radius*1.21f,.77f);
            var phase=R(0,6);
            for(int i=0;i<12;i++)
            {
                float r=radius*R(.78f,1.06f);
                var dir=Axis(phase+i*2.4f);
                var spine=dir*r*.48f+Up*r*(i<7?.56f:.83f);
                var flank=Vector3.Cross(dir,Up)*(.19f*r);
                var tip=p+dir*r*(i<7?1:.68f)+Up*r*(i<7?.17f:.76f);
                var center=p+spine;
                var left=center+flank-Up*.1f*r;
                var right=center-flank-Up*.1f*r;
                int tint=i<7?Pick(0x4d8118,0x6f9b17,0x678c1d):Pick(0xb1c924,0x92b323,0x9ec721);
                scenery.Tri(p,left,center,Tint(tint,.65f));
                scenery.Tri(p,center,right,Tint(tint,.88f));
                scenery.Tri(left,tip,center,Tint(tint,.91f));
                scenery.Tri(center,tip,right,Tint(tint,1.12f));
            }
        }

        void Grass(Vector3 p, float size, bool flowers)
        {
            using var lod=scenery.Include(Batch.Near);
            Contact(p,size*1.23f,size,.69f);
            float angle=R(0,6);
            for(int k=0; k<7; ++k)
            {
                Vector3 v=Axis(angle+k*2.4f), tip=v*(size*R(.35f,.82f))+Up*(size*R(.45f,1.39f));
                Vector3 w=Vector3.Cross(v,Up)*(.23f*size);
                Vector3 root=p+v*.2f*size, mid=root+tip*.58f+Up*size*.13f, top=root+tip;
                int shade=Pick(0x649215,0x729d1c,0x99bc22,0xb1d638,0xb8d832);
                Color32 blade=Tint(shade,.78f);
                scenery.Quad(root-w*.62f, root+w*.62f, mid+w,mid-w,blade);
                scenery.Quad(root+w*.62f, root-w*.62f, mid-w,mid+w,blade);
                scenery.Tri(mid-w,mid+w,top,Tint(shade,1.08f));
                scenery.Tri(mid+w,mid-w,top,Tint(shade,1.08f));
                if (flowers && k%3==0)
                {
                    var center=top+Up*.016f;
                    for(int petal=0;petal<5;petal++)
                    {
                        var head=center+Axis(1.257f*petal)*(.136f*size);
                        Tube(head-Up*.016f,head,.061f*size,.113f*size,0xfffcf5,5);
                    }
                    Tube(center,center+Up*.018f,size*.101f,0,0xffbc19,5);
                }
            }
        }

        void Pine(Vector3 p, float height)
        {
            Contact(p,height*.36f,height*.36f,.97f);
            float a = R(0,6);
            Roots(p,height,0x754327);
            Bark(p,height,0x774326);
            Tube(p,p+Up*height*.43f,height*.074f,height*.052f,0x895131,6);
            var spruce = stage == 4 || rng.Next(4)==0;
            for (int i=0;i<3;i++)
            {
                float r=(.29f-i*.038f)*height;
                var baseOfRing=p+Up*height*(.285f+.194f*i);
                Tube(baseOfRing-Up*height*.048f,baseOfRing,r*.23f,r,0x254017,7,a);
                int color = spruce
                    ? new[]{0x183e2b,0x296334,0x428a36}[i]
                    : new[]{0x28581b,0x50861f,0x81b42a}[i];
                Boughs(baseOfRing,r*1.094f,height*.335f,a,color,10);
                PineSprays(baseOfRing,r,height*.335f,a+.246f,color,false);
                using var needles=scenery.Include(Batch.Near);
                for(int b=0;b<7;b++){
                    var outDir=Axis(a+(b+.5f)*.898f);
                    var end=baseOfRing+outDir*r*.78f;
                    Tube(end-Up*.034f*height,end-outDir*r*.63f+Up*.191f*height,r*.234f,0,color,5,a);
                }
                a+=.51f;
            }
        }

        void Orchard(Vector3 p,float h)
        {
            Tube(p,p+Up*.52f*h,.067f*h,.04f*h,0x935632);
            for(int k=0;k<5;k++)
            {
                var p0=p+h*(Axis(k*1.257f)*.215f+Up*R(.3f,.49f));
                Jewel(p0,h*.23f,h*.4f,h*.24f,Pick(0x629629,0x70a41f,0x70b347),6);
            }
            Jewel(p+Up*h*.63f,h*.31f,h*.42f,h*.33f,0x9fc832,7);
        }

        void Palm(Vector3 p,float h)
        {
            Contact(p,h*.31f,h*.28f,.96f);
            var drift = Axis(R(0,6))*.15f*h;
            Roots(p,h,0x9D6829);
            Bark(p,h,0xBF7132);
            var crown=p+Up*h+drift;
            if(scenery.HasLod)
            {
                using var trunk=scenery.Include(Batch.Mid|Batch.Far);
                var bend=p+Up*(h*.5f)+drift*.25f;
                Tube(p,bend,h*.075f,h*.063f,0xA56835,6);
                Tube(bend,crown,h*.063f,h*.045f,0xC2884B,6);
            }
            using(scenery.Include(Batch.Near))
            {
            for(int fruit=0;fruit<5;fruit++)
            {
                var stem=crown+Axis(fruit*1.257f)*(.129f*h)-Up*(.213f*h);
                Tube(crown,stem+Up*(.06f*h),.019f*h,.014f*h,0x815620,5);
                Jewel(stem,.079f*h,.138f*h,.079f*h,fruit%2==0?0xF4A12D:0xC86519,7);
            }
            Vector3 b=p;
            for(int k=1; k<=8;k++)
            {
                float t=k*.125f;
                Vector3 next=p+Up*h*t+drift*(t*t);
                float r=h*(.069f-.026f*t);
                Tube(b,next,r*.97f,r*1.19f,k%2==0?0xb57a3c:0x925626,11);
                Tube(Vector3.Lerp(b,next,.84f),next,r*1.16f,r*1.26f,0xD89E57,11);
                b=next;
            }
            }
            float offset=R(0,6);
            for(int i=0;i<10;i++)
            {
                var dir=Axis(offset+i*2.4f);
                var side=Vector3.Cross(dir,Up);
                float len=h*R(.48f,.67f);
                int color = i%2==0?Pick(0x4c7711,0x6da40d):Pick(0xb5da12,0x87c810);
                if(scenery.HasLod)
                {
                    using var frond=scenery.Include(Batch.Mid|Batch.Far);
                    var mid=crown+len*(dir*.5f+Up*(i%2==0?.2f:.39f));
                    var end=crown+len*(dir+Up*(i%2==0?-.6f:.17f));
                    Leaf(crown,mid,end,side*(len*.18f),color);
                }
                using var detail=scenery.Include(Batch.Near);
                Vector3 left=crown,right=crown,centre=crown;
                for(int j=1;j<=10;j++)
                {
                    float t=j/10f;
                    Vector3 tip=crown+len*(dir*t + Up*(1.4f*t-(i%2==0?2:1.23f)*t*t));
                    float width=Max(0,Sin(PI*t))*len*.118f;
                    Vector3 l=tip+(side-Up*.46f)*width, r=tip+(-side-Up*.46f)*width;
                    scenery.Quad(left,l,tip,centre,Tint(color,.82f));
                    scenery.Quad(centre,tip,r,right,Tint(color,1.02f));
                    scenery.Quad(centre,tip,l,left,Tint(color,.65f));
                    scenery.Quad(right,r,tip,centre,Tint(color,.74f));
                    if(j>1&&j<10)
                    {
                        var root=Vector3.Lerp(centre,tip,.31f);
                        var along=dir+Up*(1.4f-2*(i%2==0?2:1.23f)*t);
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            var bend=tip+side*(width*sign)-Up*width*.24f;
                            var reach=sign*side*width*(1.85f+.17f*Sin(j*2.4f));
                            Leaf(root,bend,tip+reach+along*(len*.14f)-Up*width*1.17f,
                                (side*.34f-sign*along)*(.054f*len),color);
                        }
                    }
                    var vein=side*len*.012f*(1-t*.76f);
                    scenery.Quad(centre+Up*.009f*len-vein,centre+Up*.009f*len+vein,
                        tip+Up*.009f*len+vein,tip+Up*.009f*len-vein,Tint(0xC8DA4D));
                    left=l; right=r; centre=tip;
                }
            }
        }

        void Vegetation()
        {
            bool RiverGap(float x,float z) => Bridge && Abs(x-StreamX(z)) < 1.25f;
            if(stage==10) return;

            for(int j=0; j<3;j++)
            {
                foreach(int side in new[]{-1,1})
                {
                    if(Coast && side>0) continue;
                    for(float x=-5;x<18;x+=side<0?R(.84f,1.48f):R(.64f,1.03f))
                    {
                        float h=j==0?R(.86f,1.55f):R(1.2f,2.12f);
                        float z = (j*.95f+R(0,.63f)+(side>0?3.64f:4.84f))*side;
                        if(side<0) h*=.87f;
                        if (RiverGap(x,z) || Roadside(x,z,.43f) ||
                            (x<4.93f && x>2.65f && side>0 && j==0)) continue;
                        if (side>0 && x>10 && Abs(x-(9.5f+z))<1.2f) continue;
                        if (side<0 && stage==9 && x<5 && j==0) continue;
                        if (stage==4 && j>0)
                            RockGroup(P(x,z),h*1.11f);
                        else if (Tropics && rng.Next(4)==0) Palm(P(x,z),h);
                        else if (stage==2 || Tropics || rng.Next(6)==1) Orchard(P(x,z),h*.82f);
                        else Pine(P(x,z),h);
                    }
                }
            }
            for(int j=0;j<130;j++)
            {
                float x=R(-2.7f,14);
                float z=Coast || j%2==0?R(-4.8f,-3.06f):R(2.45f,4.8f);
                if(RiverGap(x,z) || Roadside(x,z,.46f) || (x>2.37f && x<4.99f && z>0)) continue;
                if(z<0 && (x<1.45f || (x>9.83f && x<11.29f))) continue;
                if(Abs(z)<3.8f && x>2.5f && x<4.8f && z<0) continue;
                if(j%4==0) RockGroup(P(x,z),R(.18f,.5f));
                else Bush(P(x,z),R(.098f,.38f));
            }

            if(!Coast)
            {
                Pine(P(-1.15f,1.4f),1.61f);
                Pine(P(-.84f,2.21f),1.19f);
                Pine(P(-.72f,-1.91f),1.24f);
                Pine(P(-1.23f,-2.55f),1.67f);
                RockGroup(P(-.46f,-1.47f),.24f);
                RockGroup(P(.08f,-1.82f),.17f);
                Bush(P(-.33f,-1.73f),.2f);
                Grass(P(.11f,-1.66f),.152f,true);
                Pine(P(-.22f,2.27f),1.38f);
                Pine(P(.58f,2.58f),1.03f);
                Pine(P(1.25f,2.95f),1.6f);
                RockGroup(P(.64f,2.26f),.19f);
                RockGroup(P(1.97f,2.49f),.26f);
                Pine(P(1.61f,-3.13f),.95f);
                Pine(P(3.52f,-3.25f),.98f);
                RockGroup(P(6.52f,3.21f),.52f);
                RockGroup(P(6.08f,-2.24f),.412f);
                Bush(P(6.42f,-2.31f),.19f);
                Bush(P(4.94f,-2.89f),.15f);
                for (int j=0;j<27;j++)
                {
                    float x=R(-1.5f,14.5f), z=j%2==0?-R(5.4f,7.7f):R(5.9f,8.3f);
                    if(!RiverGap(x,z) && !Roadside(x,z,.43f))
                        Pine(P(x,z),R(1.22f,2.08f));
                }
            }
            RockGroup(P(.35f,-2.38f),.22f);
            RockGroup(P(2.54f,-3.15f),.35f);
            if(!Tropics) Pine(P(-.42f,-2.53f),1.02f);

            for(int k=0;k<390;k++)
            {
                float x=R(-2.8f,14),z=R(-5,Coast?1.78f:4.64f);
                if(RiverGap(x,z) || Roadside(x,z,.10f)) continue;
                bool border=Abs(z)>2;
                if(!border && rng.Next(4)!=0) continue;
                if(!border && x>4.68f && Abs(z)<1.3f) continue;
                if(z<0 && x>1.75f && x<4.96f && z>-4.53f && z<-2.75f && !Coast) continue;
                Grass(P(x,z),R(.055f,border?.18f:.085f),border && k%6==0);
            }
            for(int k=0;k<80;k++)
            {
                float x=R(-1.5f,13.6f), z=R(2.04f,2.78f)*(k%2==0 || Coast?-1:1);
                if(RiverGap(x,z) || Roadside(x,z,.15f)) continue;
                if(k%3==0) Bush(P(x,z),R(.088f,.152f));
                Grass(P(x,z),R(.11f,.18f),k%4==1);
            }
        }
    }
}
