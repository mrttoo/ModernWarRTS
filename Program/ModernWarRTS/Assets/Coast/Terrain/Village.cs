using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        void Village()
        {
            if (stage==4)
            {
                for (int k=0;k<3;k++) RockGroup(P(3.13f+k*.77f,3.46f),R(.48f,.87f));
                Mast(P(3.61f,2.75f));
            }
            else
            {
                House(P(3.18f,3.24f),.81f,.53f);
                House(P(4.08f,4.02f),.85f,.64f);
                Fence(P(2.51f,2.53f),P(3.91f,2.29f),false);
                Crate(P(3.88f,2.72f),.28f,.53f);
                Bush(P(2.35f,2.6f),.17f);
                Grass(P(2.17f,2.34f),.18f,false);
            }
            if (stage==2)
            {
                for(int i=0;i<4;i++)
                {
                    float x=5.84f+i*.66f;
                    Box(P(x,-3.17f,.2f),.62f,.44f,.5f,0xddaa40);
                    for(int sign=-1;sign<=1;sign+=2)
                        Box(P(x+.21f*sign,-3.17f,.2f),.04f,.45f,.51f,0x966025);
                }
            }
            if (stage!=1) House(P(10.48f,-3.43f),.86f,.32f);
            House(P(.23f,-3.15f),.69f,.48f);
            Crate(P(.94f,-3.16f),.23f,.51f);
            Fence(P(.98f,-3.04f),P(2.13f,-2.86f),false);
            Fence(P(5.87f,-3.3f),P(6.87f,-3.24f),true);
            Sandbags(P(4.22f,2.26f),-.57f);
            Sandbags(P(4.04f,-2.34f),.46f);
            Sandbags(P(10.8f,-2.07f),.08f);
        }

        void Fence(Vector3 start,Vector3 end,bool white)
        {
            int n=CeilToInt(Vector3.Distance(start,end)/.37f);
            int timber=white?0xf5e9d7:0xa86c37;
            for (int k=0;k<=n;k++)
            {
                var p=Vector3.Lerp(start,end,(float)k/n);
                Contact(p,.112f,.104f,.7f);
                Box(p+Up*.137f,.065f,.28f,.067f,white?0xf1ebd6:0xbd8244);
                Box(p+Up*.279f,.069f,.02f,.071f,white?0xfffdef:0xe8b27c);
                Box(p+Up*.024f,.084f,.052f,.084f,0x75685A);
                var normal=Vector3.Cross(end-start,Up).normalized;
                Tube(p+Up*.285f,p+Up*.312f,.048f,.022f,white?0xF4EEE7:0xAF7445,4,PI/4);
                Tube(p+Up*.048f,p+Up*.067f,.052f,.049f,0x5B6774,8);
                for(int j=0;j<2;j++)
                {
                    var bolt=p+Up*(.08f+j*.117f);
                    Shaft(bolt-normal*.046f,bolt+normal*.046f,.012f,.012f,0x6D6D70,7);
                }
                if(k<n)
                {
                    var next=Vector3.Lerp(start,end,(k+1f)/n);
                    Beam(p+Up*(k%2==0?.08f:.197f),next+Up*(k%2==0?.197f:.08f),.022f,.026f,white?0xCEBFAA:0x784C26);
                }
            }
            for(int k=0;k<2;k++)
            {
                var d=Up*(.08f+.117f*k);
                Beam(start+d,end+d,.042f,.052f,timber);
            }
        }

        void Crate(Vector3 p,float s,float a)
        {
            CrateBands(p,s,a);
            Contact(p,s*1.15f,s*.94f,.87f);
            var x=Axis(a)*s;
            var front=Vector3.Cross(Up,x);
            Box(p+Up*s*.5f,s,s,s,0xa46a35,a);
            for(int i=-1;i<=1;i++)
            {
                Box(p+x*(i*.221f)+Up*s*1.002f,s*.013f,s*.01f,s*.766f,0x6E442D,a);
                Box(p+front*.505f+Up*s*(.5f+i*.22f),s*.731f,s*.013f,s*.02f,0x69422E,a);
            }
            for(int k=-1;k<=1;k+=2)
            {
                Box(p+front*.49f+Up*s*.5f+x*(k*.42f),s*.13f,s,s*.15f,0xd29453,a);
                Box(p+front*.49f+Up*s*(.5f+.43f*k),s,s*.12f,s*.14f,0xd29453,a);
                Box(p+front*.421f*k+Up*s, s,s*.073f,s*.118f,0xe6aa6b,a);
                Box(p+x*.442f*k+Up*s,s*.108f,s*.072f,s*.99f,0xd9a05d,a);
            }
            Beam(p+front*.51f-x*.41f+Up*s*.1f,p+front*.51f+x*.41f+Up*s*.9f,s*.08f,s*.11f,0xd29453);
        }

        void House(Vector3 p,float s,float a)
        {
            Contact(p,s*1.08f,s*.95f,.97f);
            var x=Axis(a);
            var z=Vector3.Cross(x,Up);
            Vector3 Local(float dx,float y,float dz)=>p+s*(x*dx+Up*y+z*dz);
            int tile=stage==2?0xaf4736:0x375baa;
            CottageDetail(p,s,a,tile);
            Box(Local(0,.3f,0),s,.63f*s,.86f*s,0xf8e9ce,a);
            Box(Local(0,.045f,0),1.05f*s,.093f*s,.9f*s,0xc8b69d,a);
            for(int side=-1;side<=1;side+=2)
            {
                int k = side;
                scenery.Tri(Local(.5f*k,.606f,.43f*k), Local(0,.959f,.43f*k),Local(-.5f*k,.606f,.43f*k),Tint(0xf8e9ce));
                for (int i=0;i<2;i++)
                {
                    float window = .21f*(1-i*2);
                    Box(Local(k*.502f,.364f,window),s*.019f,s*.25f,s*.19f,0x443c3c,a);
                    Box(Local(k*.516f,.367f,window),s*.012f,s*.207f,s*.14f,0x2a4b72,a);
                    Box(Local(k*.517f,.367f,window),s*.023f,s*.216f,s*.014f,0x313343,a);
                    Box(Local(k*.525f,.242f,window),s*.068f,s*.027f,s*.219f,0xf4d7ae,a);
                }
                Vector3 slope=x*k*.573f-Up*.366f;
                Vector3 normal=(x*k*.366f+Up*.573f).normalized;
                var ridge=Local(0,.98f,0);
                Block(ridge+slope*(s*.5f),slope*(s*.5f),normal*(s*.045f),z*(s*.512f*k),0x233456);
                for (int u=0;u<4;u++)
                for (int v=0;v<5;v++)
                {
                    Vector3 pos=ridge+s*(slope*((u+.5f)*.25f)+ z*((v-2)*.204f) + normal*.046f);
                    Block(pos,slope*(s*.12f),normal*(s*.01f),z*(s*.099f*k),
                        rng.Next(2)==0?tile:tile+0x050912);
                }
            }
            Box(Local(0,.245f,-.438f),s*.25f,s*.49f,s*.04f,0x493f3b,a);
            Box(Local(0,.212f,-.466f),s*.21f,s*.432f,s*.03f,0x674431,a);
            Box(Local(0,.05f,-.56f),s*.349f,s*.087f,s*.23f,0xd2c4b1,a);
            Box(Local(.069f,.24f,-.488f),s*.019f,s*.029f,s*.019f,0xfbc471,a);
            Box(Local(0,.744f,-.437f),s*.134f,s*.145f,s*.022f,0x233456,a);
            Box(Local(0,.748f,-.452f),s*.108f,s*.122f,s*.019f,0x64c5e5,a);
            for(int k=-1;k<=1;k+=2)
            {
                float dx=k*.301f;
                Box(Local(dx,.364f,-.435f),s*.173f,s*.224f,s*.025f,0x24283a,a);
                Box(Local(dx,.364f,-.45f),s*.142f,s*.189f,s*.014f,0x69cde6,a);
                foreach(int sign in new[]{-1,1})
                {
                    Box(Local(dx+.116f*sign,.36f,-.45f),.056f*s,.231f*s,.043f*s,tile,a);
                    Box(Local(dx+.116f*sign,.43f,-.476f),.063f*s,.016f*s,.016f*s,0x19385A,a);
                }
                Box(Local(dx,.21f,-.491f),s*.237f,s*.061f,s*.091f,0x995326,a);
                for(int j=0;j<5;j++){
                    var bud=Local(dx+(j-2)*.045f,.258f,-.528f);
                    Jewel(bud,.038f*s,.038f*s,.043f*s,0x4EA333,5);
                    Jewel(bud+Up*(.034f*s),.027f*s,.03f*s,.029f*s,j%2==0?0xff608b:0xffb893,6);
                }
                Beam(Local(0,.741f,-.405f),Local(.198f*k,.585f,-.405f),.036f*s,.036f*s,0x654123);
                Beam(Local(.15f*k,.079f,-.562f),Local(.15f*k,.573f,-.562f),.044f*s,.05f*s,0x714629);
                var slope=x*k*.247f-Up*.146f;
                Block(Local(k*.123f,.587f,-.511f),slope*(s*.5f), (x*k*.146f+Up*.247f)*(.092f*s),z*(s*.15f*k),tile);
                Beam(Local(.446f*k,.605f,-.443f),Local(0,.939f,-.443f),.045f*s,.046f*s,0x674431);
                Box(Local(dx,.364f,-.461f),s*.014f,s*.201f,s*.013f,0x263248,a);
                Box(Local(dx,.372f,-.461f),s*.148f,s*.016f,s*.013f,0x263248,a);
                Box(Local(dx,.248f,-.465f),s*.18f,s*.025f,s*.072f,0xe7c8a1,a);
            }
            Box(Local(-.27f,.864f,.32f),s*.134f,s*.408f,s*.163f,0xcfa890,a);
            Box(Local(-.27f,1.082f,.32f),s*.174f,s*.087f,s*.182f,0x705c51,a);
            Box(Local(-.27f,1.127f,.32f),s*.106f,s*.008f,s*.109f,0x342E33,a);
            for(int i=-2;i<=2;i++)
                Beam(Local(0,1.027f,.207f*i-.098f),Local(0,1.027f,.207f*i+.098f),.103f*s,.056f*s,tile);
            for(int k=-1;k<=1;k+=2)
            {
                Beam(Local(k*.574f,.593f,-.51f),Local(k*.574f,.593f,.51f),.041f*s,.044f*s,0x536780);
                Beam(Local(k*.574f,.593f,.386f),Local(k*.529f,.08f,.386f),.036f*s,.032f*s,0x637B93);
                for(int i=-1;i<=1;i++)
                    Box(Local(k*.328f,.115f+.119f*i+.197f,.434f),.235f*s,.064f*s,.015f*s,0xDEC4A3,a);
                Box(Local(k*.16f,.403f,-.467f),.05f*s,.1f*s,.053f*s,0x4B3D35,a);
                Box(Local(k*.16f,.401f,-.497f),.042f*s,.071f*s,.03f*s,0xFFE16E,a);
            }
            Bush(Local(-.47f,0,-.56f),.161f*s);
        }

        void Sandbags(Vector3 p,float a)
        {
            Vector3 dir=Axis(a), side=Vector3.Cross(dir,Up);
            for(int level=0;level<=1;level++)
            for(int i=0;i<4-level;i++)
            {
                Vector3 center=p+dir*((i-1.5f+level*.5f)*.234f)+Up*(.06f+.105f*level);
                Contact(center,.219f,.16f,.83f);
                var color=Tint(level==0?Pick(0xc4a374,0xd3af79,0xae905d):Pick(0xebc88a,0xf5dcaa,0xdabe8c));
                var core=center;
                var low=center-Up*.061f;
                var top=center+Up*.056f;
                float Width(float v)=>Sign(v)*Pow(Abs(v),.55f);
                Vector3 Pt(int k) => dir*(.126f*Width(Cos(-k*PI/4)))+side*(.093f*Width(Sin(-k*PI/4)));
                for(int k=0;k<8;k++)
                {
                    Vector3 v=Pt(k),w=Pt(k+1);
                    scenery.Quad(low+v*.81f,low+w*.81f,core+w,core+v,color);
                    scenery.Quad(core+v,core+w,top+w*.72f,top+v*.72f,color);
                    scenery.Tri(top+Up*.012f,top+v*.72f,top+w*.72f,color);
                }
            }
        }

        void Mast(Vector3 p)
        {
            Tube(p,p+Up*.74f,.19f,.093f,0xdfebe4);
            for(int k=0;k<8;k++)
            {
                var a=p+Up*(.73f+.132f*k);
                Tube(a,a+Up*.132f,.07f-.005f*k,.065f-.005f*k,k%2==0?0xf6e7ce:0xe33626);
                if(k%2==1)Box(a,.33f,.037f,.036f,0xd4dded);
            }
            Box(p+Up*1.82f,.059f,.101f,.059f,0xff5218);
        }
    }
}
