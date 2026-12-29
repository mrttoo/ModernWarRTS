using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        void Waterfront()
        {
            if(stage!=10) Island(P(stage==8?4.62f:2.12f,8.31f,Sea),.878f);
            Island(P(13.08f,7.88f,Sea),1.25f);
            Island(P(-3.42f,5.18f,Sea),1.19f);

            if(stage==10)
            {
                Port();
                return;
            }
            Palm(P(-.58f,1.58f),1.39f);
            Palm(P(1.54f,1.98f),.80f);
            Palm(P(5.55f,1.86f),.49f);
            Palm(P(13.18f,1.76f),1.03f);
            Palm(P(12.71f,1.92f),.62f);
            RockGroup(P(-.77f,1.46f),.39f);
            RockGroup(P(5.92f,1.94f),.211f);
            RockGroup(P(13.59f,1.78f),.42f);
            RockGroup(P(2.52f,2.32f),.24f);
            RockGroup(P(9.54f,2.34f),.22f);
            Outcrop(P(-.45f,2.24f),.74f);
            Outcrop(P(13.5f,2.29f),.99f);
            for(int j=0;j<13;j++)
            {
                float x=R(-.95f,13.7f);
                float z=2.06f-.18f*Sin(x*1.26f-.34f)-.114f*Sin(x*2.78f);
                float r=R(.13f,.23f);
                RockGroup(P(x,z),r);
                Fern(P(x-r,z-.11f),r*1.12f);
                Fern(P(x+r,z-.12f),r);
            }
            for(int group=0;group<4;group++)
            {
                float x = new[]{2.48f,5.63f,9.45f,12.72f}[group];
                for(int j=0;j<6;j++) Bush(P(x+R(-.42f,.42f),R(1.98f,2.29f)),R(.065f,.18f));
            }
            for (int k=0;k<45;k++)
            {
                float x=R(-2,15),z=R(1.88f,2.08f);
                var r=R(.022f,.088f);
                Jewel(P(x,z),r,r*.48f,r*.83f,Stone(),5);
            }
            Palm(P(2.01f,-3.87f),1.07f);
            Palm(P(6.45f,-3.82f),1.31f);
            Palm(P(10.71f,-3.91f),1.22f);
            for(int j=0;j<21;j++)
            {
                float x=R(-1.5f,14.1f),z=R(-4.27f,-3.1f);
                if(j%2==0) RockGroup(P(x,z),R(.29f,.56f));
                Fern(P(x-.28f,z+.21f),R(.24f,.39f));
                Fern(P(x+.28f,z+.24f),R(.13f,.26f));
            }
            if(stage==6)
            {
                House(P(3.84f,-3.54f),.64f,.45f);
                Fence(P(3.75f,-2.71f),P(4.77f,-3.12f),true);
            }
            if(stage==7)
            {
                Sandbags(P(3.06f,-2.18f),.08f);
                Sandbags(P(2.22f,1.97f),.08f);
            }
            if(stage==9)
            {
                for(int j=0;j<2;j++)
                {
                    float x=j==0?-.91f:13.44f;
                    Box(P(x,3.29f,-.09f),.83f,.24f,3,0xa49889);
                    for(int k=0;k<5;k++)
                    {
                        Box(P(x-.39f,2.53f+k*.5f,.084f),.108f,.14f,.108f,0xe5b12e);
                        Box(P(x+.39f,2.53f+k*.5f,.084f),.108f,.14f,.108f,0xe5b12e);
                    }
                    Crane(P(x,2.36f),.65f,j==0?1:-1);
                }
                Cargo(P(3.05f,-3.75f),0xba3927);
                Cargo(P(4.31f,-3.75f),0x2259a7);
            }
        }

        void Island(Vector3 p,float r)
        {
            Tube(p-Up*.05f,p+Up*.022f,1.38f*r,1.18f*r,0xaeefec,11);
            Tube(p+Up*.025f,p+Up*.146f,1.22f*r,1.03f*r,0xf8d397,11,.1f);
            Tube(p+Up*.147f,p+Up*.216f,.93f*r,.81f*r,0x92c427,10);
            RockGroup(p+P(.61f*r,.011f,.17f),.53f*r);
            RockGroup(p+P(-.67f*r,.17f,.119f),.355f*r);
            RockGroup(p+P(.02f*r,-.9f*r,.035f),.34f*r);
            RockGroup(p+P(-.68f*r,-.74f*r,.032f),.31f*r);
            RockGroup(p+P(.89f*r,-.74f*r,.032f),.24f*r);
            Palm(p+P(-.3f,-.27f,.19f),1.22f*r);
            Palm(p+P(.12f,.22f,.19f),.82f*r);
            Bush(p+P(.36f,-.44f,.18f),.21f*r);
            Outcrop(p+P(.24f,-.21f,.07f),.78f*r);
            for(int i=0;i<7;i++)
                Fern(p+Axis(i*.83f)*.66f*r+Up*.18f,.28f*r);
        }

        void Outcrop(Vector3 p,float size)
        {
            float a=R(0,6);
            Tube(p-Up*.045f,p+Up*(size*.78f),size*.77f,size*.51f,0xb4aba2,9,a);
            Tube(p+Up*(size*.779f),p+Up*(size*.88f),size*.51f,size*.407f,0xc9c1b1,9,a);
            Tube(p+Up*(size*.879f),p+Up*(size*.93f),size*.417f,size*.386f,0x99bc36,9,a);
            for (int k=0;k<7;k++)
            {
                var q=p+Axis(k*PI*.31f)*(.62f*size);
                Jewel(q,size*.31f,size*R(.21f,.66f),size*.26f,Stone(),6);
                if(k>3) Fern(q+P(0,-.19f),size*.27f);
            }
        }

        static float Quay(float x) => 2.35f-.05f*(x-2);

        void Port()
        {
            // The mooring edge is a shallow diagonal, safely beyond the last vehicle row.
            var right=Axis(-.0499584f);
            var back=Vector3.Cross(right,Up);
            for(int i=-6;i<18;i++)
            {
                var edge=P(i+.5f,Quay(i+.5f)-.052f,.021f);
                Block(edge,right*.489f,Up*.042f,back*.081f,0xe5d6c2);
                Block(edge-back*.062f-Up*.024f,right*.496f,Up*.032f,back*.024f,0x776c66);
                if(i%2==0)
                {
                    Vector3 pt=edge-back*.155f-Up*.02f;
                    Contact(pt,.32f,.26f,.89f);
                    Box(pt+Up*.022f,.25f,.064f,.23f,0x373139,-.05f);
                    Tube(pt+Up*.05f,pt+Up*.081f,.097f,.097f,0x39323a,10);
                    Tube(pt+Up*.081f,pt+Up*.215f,.073f,.067f,0xdd8d11,10);
                    Tube(pt+Up*.215f,pt+Up*.246f,.109f,.109f,0xffba25,10);
                    for(int k=0;k<4;k++)
                        Tube(pt+Axis(.78f+k*PI*.5f)*.124f+Up*.051f,
                            pt+Axis(.78f+k*PI*.5f)*.124f+Up*.07f,.014f,.014f,0xcec3b3,6);
                }
                else
                {
                    Fender(edge+back*.22f);
                    var a=edge-right*.31f-back*.037f;
                    Block(a+right*.31f,right*.319f,Up*.048f,back*.088f,0x24202c);
                    for(int k=0;k<3;k++)
                    {
                        var p=a+right*(.209f*k+.019f);
                        var q=p+right*.109f;
                        scenery.Quad(p+Up*.051f-back*.089f,p+Up*.051f+back*.089f+right*.059f,
                            q+Up*.051f+back*.089f+right*.059f,q+Up*.051f-back*.089f,Tint(0xffc71d));
                        scenery.Quad(p-back*.09f+Up*.051f,q-back*.09f+Up*.051f,
                            q-back*.09f-Up*.024f+right*.04f,p-back*.09f-Up*.024f+right*.04f,Tint(0xe08c0f));
                    }
                }
            }
            floor.Finish=2;
            for(int j=-4;j<=16;j+=2)
            {
                Tile(j,j+.058f,-12,-1.08f,-.003f,0xefac32);
                Tile(j+.15f,j+.186f,-1.06f,-.72f,-.003f,0xf9cb65);
            }
            Tile(-6,20,-1.83f,-1.762f,-.002f,0xffbb2a);
            var lineStart=P(-6,Quay(-6)-.446f,-.003f);
            var lineEnd=P(20,Quay(20)-.446f,-.003f);
            floor.Quad(lineStart,lineStart+back*.028f,lineEnd+back*.028f,lineEnd,Tint(0xf7c34c));
            for(int k=-4;k<18;k++)
            {
                if(k==3 || k==4 || k==5 || k==9 || k==10 || k==14) continue;
                int color=Pick(0x2057a4,0x286fc2,0xb64127,0xd0532d,0x818b9c);
                Cargo(P(k*1.37f,-4.23f),color);
                if (rng.Next(2)==0) Cargo(P(k*1.37f,-4.23f,.57f),Pick(0x2760aa,0x9a3425,0xc58431));
            }
            Cargo(P(.26f,-3.52f),0xc34427);
            Cargo(P(1.71f,-3.33f),0x2f70be);
            Crate(P(2.67f,-3.04f),.38f,.33f);
            for (int k=0;k<10;k++)
            {
                var pt=P(5.65f+k*.64f,-3.19f+(k>4?(k-4)*.21f:0)+R(-.14f,.17f));
                RockGroup(pt,R(.49f,.84f));
                Bush(pt+P(.35f,.12f),R(.18f,.28f));
                Fern(pt-P(.32f,-.22f),R(.2f,.39f));
            }
            RockGroup(P(-1.24f,-1.84f),.66f);
            RockGroup(P(-.62f,-2.1f),.36f);
            Fern(P(-.36f,-2.21f),.27f);
            RockGroup(P(9.83f,-2.31f),.83f);
            RockGroup(P(10.44f,-2.28f),.84f);
            RockGroup(P(8.73f,-2.37f),.65f);
            Bush(P(9.21f,-2.52f),.37f);
            Bush(P(8.15f,-2.41f),.3f);
            Fern(P(9.41f,-2.15f),.39f);
            Fern(P(8.39f,-2.14f),.26f);
            Outcrop(P(-2.1f,4.61f),1.39f);
            Outcrop(P(-2.44f,6.38f),1.24f);
            Crane(P(-.94f,1.94f),1.04f,1);
            Crane(P(13.69f,1.74f),1.16f,-1);
        }

        void Fender(Vector3 p)
        {
            var centre=p+Up*.011f;
            for(int k=0;k<14;k++)
            {
                var a=Axis(k*PI/7)*.149f;
                var b=Axis((k+1)*PI/7)*.149f;
                Tube(centre+a,centre+b,.046f,.046f,k%2==0?0x222434:0x343444,8);
            }
            Beam(centre+Up*.04f,centre+Up*.104f-P(0,.177f),.032f,.027f,0x846C54);
        }

        void Cargo(Vector3 p,int color)
        {
            FreightLocks(p,color);
            Contact(p,1,.49f,.82f);
            Box(p+Up*.285f,1.28f,.56f,.63f,color);
            for(int j=0;j<13;j++)
            {
                var center=p+Vector3.right*((j-6)*.098f);
                Box(center+Up*.294f,.035f,.508f,.672f,color);
                Box(center+Up*.56f,.039f,.036f,.544f,color);
            }
            foreach(int d in new[]{-1,1})
            {
                Box(p+P(0,d*.324f,.557f),1.305f,.045f,.056f,color);
                Box(p+P(0,d*.324f,.042f),1.305f,.045f,.056f,color);
                Box(p+P(-.39f,d*.34f,.386f),.321f,.151f,.016f,0xF0EADB);
                for(int j=0;j<5;j++)
                    Box(p+P(-.498f+.051f*j,d*.351f,.387f),j%2==0?.021f:.038f,.086f,.009f,0x344359);
                for(int j=0;j<3;j++)
                    Box(p+P(.365f+.076f*j,d*.344f,.475f),.048f,.082f,.011f,0xFFCA41);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                var side=p+Vector3.right*.647f*sign;
                Box(side+Up*.29f,.033f,.57f,.672f,color);
                Box(side+P(0,.13f,.29f),.044f,.5f,.024f,0xb1afaa);
                Box(side+P(0,-.13f,.29f),.044f,.5f,.024f,0xb1afaa);
                for(int k=-1;k<=1;k+=2)
                {
                    Box(side+P(0,k*.218f,.29f),.046f,.5f,.024f,0xe6e8eb);
                    for(int j=0;j<2;j++){
                        Box(side+P(0,k*.17f,.206f+j*.128f),.058f,.024f,.192f,0xfff0dc);
                        Box(side+P(0,k*.301f,.026f+j*.525f),.067f,.062f,.072f,0x394262);
                    }
                }
            }
        }

        void Crane(Vector3 p,float s,int dir)
        {
            const int yellow=0xffb017;
            const int gold=0xd88212;
            const int iron=0x3a404a;
            Contact(p,.59f*s,.53f*s,.96f);
            GantryDetail(p,s,dir);
            Vector3 At(float x,float y,float z=0)=>p+P(dir*x,z,y)*s;
            Box(At(0,.054f),.65f*s,.12f*s,.57f*s,iron);
            for(int sign=-1;sign<=1;sign+=2)
            for(int k=-1;k<=1;k+=2)
                Beam(At(.24f*sign,.04f,.22f*k),At(.09f*sign,.92f,.08f*k),.084f*s,.089f*s,yellow);
            for(int d=-1;d<=1;d+=2)for(int k=-1;k<=1;k+=2){
                Box(At(d*.24f,.146f,k*.22f),.167f*s,.186f*s,.167f*s,iron);
                for(int i=0;i<2;i++)
                    Beam(At(d*.24f-.067f+i*.074f,.068f,k*.305f),At(d*.24f+i*.074f,.224f,k*.305f),.041f*s,.016f*s,yellow);
            }
            Box(At(0,.877f),.827f*s,.072f*s,.67f*s,iron);
            for(int j=-1;j<=1;j+=2){
                Beam(At(-.362f,.82f,j*.299f),At(-.362f,1.041f,j*.299f),.02f*s,.02f*s,yellow);
                Beam(At(.362f,.82f,j*.299f),At(.362f,1.041f,j*.299f),.02f*s,.02f*s,yellow);
                Beam(At(-.362f,1.041f,j*.299f),At(.362f,1.041f,j*.299f),.024f*s,.024f*s,yellow);
                Beam(At(-.233f+.064f*j,.084f,-.339f),At(-.233f+.064f*j,.96f,-.339f),.016f*s,.016f*s,yellow);
            }
            for(int i=0;i<9;i++)Beam(At(-.297f,.126f+i*.096f,-.339f),At(-.169f,.126f+i*.096f,-.339f),.012f*s,.014f*s,yellow);
            Tube(At(0,.86f),At(0,1.008f),.245f*s,.238f*s,gold,8);
            Box(At(-.048f,1.12f),.59f*s,.29f*s,.35f*s,yellow);
            Box(At(.084f,1.16f),.301f*s,.14f*s,.37f*s,0x239ABE);
            Box(At(.084f,1.16f,-.191f),.021f*s,.15f*s,.021f*s,0x26333e);
            Box(At(.075f,1.271f,-.055f),.396f*s,.035f*s,.318f*s,yellow);
            Box(At(-.239f,1.13f),.235f*s,.203f*s,.37f*s,0x585358);
            for(int side=-1;side<=1;side+=2)
            {
                for(int k=0;k<4;k++)
                    Box(At(-.314f+k*.047f,1.13f,side*.189f),s*.021f,s*.142f,s*.014f,iron);
                for(int k=0;k<3;k++)
                {
                    float y=.19f+k*.21f;
                    float r=.226f-k*.036f;
                    Beam(At(-r,y,r*side),At(r-.036f,y+.21f,(r-.036f)*side),.026f*s,.034f*s,gold);
                    Beam(At(r,y,r*side),At(-r+.036f,y+.21f,(r-.036f)*side),.026f*s,.034f*s,yellow);
                }
            }
            Beam(At(-.18f,1.26f),At(1.047f,1.68f),.162f*s,.117f*s,yellow);
            Beam(At(-.11f,1.55f),At(1.047f,1.73f),.042f*s,.041f*s,yellow);
            for(int k=0;k<6;k++)
            {
                float t=k/6f;
                Beam(At(-.08f+1.12f*t,1.55f+.18f*t),At(.085f+1.12f*t,1.36f+.33f*t),.048f*s,.035f*s,gold);
            }
            Beam(At(-.22f,1.22f),At(-.062f,1.79f),.063f*s,.058f*s,gold);
            Beam(At(-.062f,1.79f),At(1.047f,1.68f),.012f*s,.013f*s,iron);
            for(int k=-1;k<=1;k+=2)
            {
                Beam(At(1.047f,1.68f,.05f*k),At(1.047f,1.22f,.048f*k),.013f*s,.014f*s,iron);
                Beam(At(1.047f,1.22f),At(1.047f+.132f*k,1.05f),.014f*s,.014f*s,iron);
            }
            Box(At(1.047f,1.21f),.075f*s,.114f*s,.111f*s,yellow);
            Box(At(1.047f,.94f),.35f*s,.224f*s,.221f*s,0xc04427);
            for(int k=-3;k<=3;k++)
                Box(At(1.047f+.043f*k,.94f,-.114f),.021f*s,.2f*s,.013f*s,0x993523);
        }
    }
}
