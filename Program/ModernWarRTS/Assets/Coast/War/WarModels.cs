using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // Use the same animated pivots and LOD cache as the regular army. In
        // War a unit may be recruited by either faction, including enemy kits.
        internal void WarLivery()
        {
            StrategyLivery(enemy?2:1,enemy?0:4);
            switch(kind)
            {
                case Kind.Infantry:
                case Kind.Medic:
                    // Slightly broader and taller helmets keep the silhouettes
                    // legible against grass and sand without widening the squad.
                    foreach(var waist in torsos)waist.localScale=new Vector3(1.1f,1.16f,1.1f);
                    break;
                case Kind.Tank:
                case Kind.Heavy:
                case Kind.Artillery:
                    turret.localScale=new Vector3(1.055f,1.1f,1.065f);
                    break;
                case Kind.Frigate:
                    body.localScale=new Vector3(1.34f,.95f,1.14f);
                    break;
            }
        }
    }

    // Every facility is one shared enamel mesh per skin + level. The local
    // origin is the centre of its foundation. Doorways face the south road.
    static class WarModels
    {
        const int Ink=0x17305c, Metal=0x657b9a, Sky=0x4fffff, Wall=0xfff6e2,
            Warm=0xdfcbb4, Snow=0xfffef6, Yellow=0xffc622, Black=0x17213a, Wood=0xd88c3f;

        internal static Mesh Facility(int kind,int level,int team)
        {
            // Repeated facilities share the compact bevel and cylinder policy.
            var g=new ModelGeometry(Kind.Tank);
            int blue=team switch {1=>0xf53426,2=>0x1eac69,3=>0x735dd8,_=>0x1565ee};
            int roof=team switch {1=>0xff7844,2=>0x7ce48c,3=>0xb795ff,_=>0x44a2ff};
            int trim=team switch {1=>0xad1e2a,2=>0x11644f,3=>0x483090,_=>0x123c9b};
            float w=kind switch {0 or 2=>3,4=>4,11=>1,_=>2};
            float d=kind switch {0=>3,11 or 12 or 17=>1,_=>2};
            void Box(float x,float y,float z,float l,float h,float b,int c)=>g.Box(x,y,z,l,h,b,c);
            void Stack(float x,float z,float start,float h,float r)
            {
                g.Drum(x,start+h*.5f,z,r,h,Wall,12);
                for(int j=0;j<3;j++)g.Drum(x,start+h*(.15f+.325f*j),z,r*1.045f,h*.14f,blue,12);
                g.Drum(x,start+h,z,r*1.09f,h*.055f,Metal);
                g.Drum(x,start+h*1.03f,z,r*.85f,.02f,Black);
                g.Drum(x,start+h*.942f,z,r*1.082f,h*.033f,Yellow,10);
                g.Drum(x,start+h*.095f,z,r*1.24f,h*.131f,Metal,10);
            }
            void Window(float x,float y,float z,float l,float h)
            {
                Box(x,y,z,l,h,.05f,Ink);
                Box(x,y+.006f,z-.017f,l*.83f,h*.76f,.03f,Sky);
                Box(x,y-.04f*h,z-.035f,.014f,h,.02f,Wall);
            }
            void Crest(float x,float y,float z,float size)
            {
                g.Side(z,.035f,trim,(x-size,y+size),(x+size,y+size),(x+size,y-.38f*size),
                    (x,y-1.22f*size),(x-size,y-.38f*size));
                for(int i=0;i<2;i++)
                {
                    float top=y+size*(.58f-.53f*i);
                    foreach(int sign in new[]{-1,1})
                        g.Rod(new(x,top,z-.023f),new(x+sign*.67f*size,top-size*.31f,z-.023f),
                            size*.104f,i==0?Snow:Yellow,5);
                }
            }
            void Signal(float x,float z,float y,float h)
            {
                g.Drum(x,y+h*.5f,z,.021f,h,Metal,6);
                g.Drum(x,y+h,z,.052f,.111f,Ink,6);
                g.Drum(x,y+h+.01f,z,.055f,.062f,Yellow,6);
            }
            void CurvedRoof(float x,float y,float z,float half)
            {
                // Vaulted hangar skin, with rolled seams and two pale end arches.
                for(int i=0;i<10;i++)
                {
                    var a=PI*i/10;var b=PI*(i+1)/10;
                    float x0=x-half*Cos(a),x1=x-half*Cos(b);
                    float y0=y+.45f*Sin(a),y1=y+.45f*Sin(b);
                    g.Side(z,1.444f,blue,
                        (x0,y-.02f),(x1,y-.02f),(x1,y1+.01f),(x0,y0+.01f));
                    g.Rod(new(x0,y0,z-.72f),new(x0,y0,z+.72f),.022f,roof,5);
                    foreach(int s in new[]{-1,1})
                        g.Rod(new(x0,y0,z+s*.727f),new(x1,y1,z+s*.727f),.054f,Wall,6);
                }
            }
            void Flag(float x,float y,float z,float h,float size=1)
            {
                g.Drum(x,y+h*.5f,z,.023f*size,h,Metal);
                g.Drum(x,y+h,z,.043f*size,.071f*size,Yellow);
                for(int i=0;i<9;i++)
                {
                    float dz=.043f*Sin(i*.83f)*size,dy=.031f*Cos(i*.78f)*size;
                    float center=x+(.042f+i*.081f)*size;
                    Box(center,y+h-.259f*size+dy,z+dz,.083f*size,.399f*size,.045f*size,blue);
                    Box(center,y+h-.057f*size+dy,z+dz,.083f*size,.023f*size,.05f*size,roof);
                    if(i>0 && i<8)
                        Box(center,y+h-(.154f+Abs(4-i)*.049f)*size+dy,z+dz,.083f*size,.079f*size,.056f*size,Snow);
                }
            }
            void Worklight(float x,float y,float z,float width,int light)
            {
                Box(x,y,z,width,.082f,.061f,Ink);
                Box(x,y+.007f,z-.031f,width*.8f,.057f,.046f,light);
                Box(x,y+.022f,z-.056f,width*.65f,.024f,.019f,Snow);
            }
            void Barrel(float x,float y,float z,float radius,int color)
            {
                g.Drum(x,y+radius*1.5f,z,radius,radius*3,color,8);
                for(int j=0;j<2;j++)g.Drum(x,y+radius*(.5f+1.85f*j),z,radius*1.04f,.217f*radius,Wall,8);
                g.Drum(x,y+radius*3,z,radius*.74f,radius*.1f,trim,8);
            }
            void Crate(float x,float z,float y,float s)
            {
                g.Armor(x,y+s*.5f,z,s,s,s,Wood,.01f);
                foreach(float sign in new[]{-1,1})
                {
                    Box(x+sign*s*.32f,y+s*.51f,z,.029f,s*1.03f,s*1.06f,Yellow);
                    Box(x,y+s*.51f,z+sign*s*.32f,s*1.05f,s*1.02f,.021f,0xe09f4c);
                }
            }
            void Crane(float x,float z,float y,float s)
            {
                foreach(int sign in new[]{-1,1})
                {
                    g.Rod(new(x+sign*.24f*s,y,z),new(x+sign*.125f*s,y+s,z),.082f*s,Yellow,5);
                    g.Rod(new(x+sign*.24f*s,y,z),new(x-sign*.125f*s,y+s,z),.027f*s,Metal,5);
                    Box(x+sign*.24f*s,y+.05f,z,.22f*s,.13f,.235f*s,Black);
                    Box(x+sign*.24f*s,y+.112f,z,.223f*s,.041f,.245f*s,Yellow);
                }
                Box(x,y+s,z,.52f*s,.13f*s,.24f*s,Metal);
                Box(x-.235f*s,y+1.14f*s,z,.358f*s,.264f*s,.306f*s,Yellow);
                Box(x-.225f*s,y+1.17f*s,z-.16f*s,.239f*s,.112f*s,.019f*s,Ink);
                Box(x-.224f*s,y+1.19f*s,z-.171f*s,.183f*s,.062f*s,.019f*s,Sky);
                Box(x+.25f*s,y+1.11f*s,z,1.35f*s,.053f*s,.135f*s,Ink);
                for(int j=0;j<2;j++) Box(x+.25f*s,y+s*(1.15f+j*.147f),z,1.35f*s,.074f*s,.198f*s,Yellow);
                for(int j=0;j<11;j++)
                    g.Rod(new(x+(-.4f+.12f*j)*s,y+1.15f*s,z),new(x+(-.28f+.12f*j)*s,y+1.297f*s,z),.026f*s,Yellow,5);
                Box(x+.25f*s,y+1.321f*s,z-.092f*s,1.34f*s,.035f*s,.042f*s,0xffe784);
                Box(x+.73f*s,y+1.093f*s,z,.157f*s,.121f*s,.261f*s,Metal);
                foreach(int sign in new[]{-1,1})
                    g.Rod(new(x+(.73f+sign*.093f)*s,y+.826f*s,z),new(x+(.73f+sign*.032f)*s,y+1.08f*s,z),.012f,Ink,5);
                Box(x+.73f*s,y+.795f*s,z,.247f*s,.096f,.11f,Yellow);
                Worklight(x+.73f*s,y+.75f*s,z-.014f,.181f*s,Sky);
            }

            g.Armor(0,.005f,0,w-.04f,.11f,d-.04f,0x818897,.09f);
            g.Armor(0,.073f,0,w-.13f,.046f,d-.13f,kind>10?0x97989c:0xd9d0b6,.065f);
            if(level==0)
            {
                for(int i=-2;i<=2;i++)
                {
                    Box(i*w*.18f,.154f,0,.068f,.133f,d*.87f,Wood);
                    Box(0,.115f,i*d*.185f,w*.87f,.059f,.066f,Warm);
                }
                Crane(-w*.2f,d*.15f,.09f,.94f);
                Crate(w*.24f,-d*.21f,.09f,.32f);
                Box(0,.25f,-d*.45f,w*.8f,.14f,.033f,Ink);
                for(int j=0;j<8;j++)Box((j-3.5f)*w*.098f,.25f,-d*.45f,.05f,.143f,.043f,Yellow);
            }
            else if(kind==0)
            {
                // Terraced command post, full width gallery and a satellite array.
                g.Armor(0,.49f,0,2.52f,.82f,2.27f,Wall,.34f,.18f,.08f);
                g.Armor(0,.86f,0,2.28f,.105f,2.01f,blue,.26f);
                foreach(int s in new[]{-1,1})
                {
                    g.Armor(s*.98f,.495f,-.85f,.49f,.8f,.655f,blue,.071f,.056f);
                    g.Armor(s*.98f,.92f,-.85f,.55f,.1f,.71f,Wall);
                    Window(s*.98f,.59f,-1.162f,.3f,.135f);
                    Box(s*.665f,.538f,-1.02f,.095f,.653f,.24f,Yellow);
                }
                Box(0,.376f,-1.125f,.934f,.59f,.102f,Ink);
                Box(0,.36f,-1.18f,.692f,.52f,.045f,Metal);
                Box(0,.34f,-1.215f,.026f,.55f,.045f,Ink);
                Box(0,.711f,-1.204f,1.045f,.104f,.286f,blue);
                for(int i=0;i<4;i++)
                    Box(0,.112f+i*.034f,-1.423f+.071f*i,.93f,.044f,.103f,i%2==1?Warm:Wall);
                foreach(int sign in new[]{-1,1})
                {
                    float side=sign*1.311f;
                    Box(side,.343f,0,.069f,.456f,1.861f,blue);
                    Box(side,.577f,0,.104f,.049f,1.933f,Wall);
                    for(int j=-2;j<=2;j++)
                    {
                        Box(side,.674f,j*.349f,.075f,.112f,.301f,Ink);
                        Box(side+sign*.036f,.676f,j*.349f,.029f,.078f,.272f,Sky);
                    }
                    g.Armor(.788f*sign,.955f,.633f,.314f,.371f,.388f,blue);
                    g.Drum(.785f*sign,1.362f,.633f,.021f,.668f,Ink,6);
                    g.Drum(.785f*sign,1.692f,.633f,.049f,.067f,Yellow,6);
                    g.Rod(new(.788f*sign,1.237f,.628f),new(1.074f*sign,1.513f,.634f),.021f,Metal);
                    g.Drum(sign*.714f,.226f,-1.245f,.107f,.239f,blue);
                    g.Drum(sign*.714f,.349f,-1.245f,.11f,.072f,Sky);
                    for(int j=0;j<4;j++)
                        g.Dome(sign*(.808f+.153f*j),.143f,-1.326f,.143f,.21f-.024f*j,.129f,
                            j%2==0?0x68941c:0x9ebd28,6,3);
                }
                float top=1.62f+.291f*level;
                g.Armor(0,(top+.89f)*.5f,.1f,1.64f,top-.89f,1.34f,Wall,.18f,.127f,.038f);
                g.Armor(0,top-.356f,.1f,1.61f,.104f,1.421f,Yellow,.18f);
                g.Armor(0,top-.18f,.1f,1.61f,.317f,1.4f,Ink,.2f);
                for(int i=-2;i<=2;i++) Window(i*.241f,top-.174f,-.605f,.235f,.282f);
                g.Armor(0,1.065f,.1f,1.728f,.124f,1.51f,blue,.163f);
                Box(0,1.216f,-.56f,.362f,.864f,.102f,trim);
                Box(0,1.366f,-.623f,.106f,.524f,.062f,Sky);
                Worklight(0,.703f,-1.348f,.711f,Yellow);
                foreach(int side in new[]{-1,1})
                {
                    for(int i=-1;i<=1;i++)Box(side*.81f,top-.175f,.1f+.302f*i,.033f,.196f,.251f,Sky);
                    g.Rod(new(side*.771f,.947f,-.406f),new(side*.593f,top-.377f,-.414f),.123f,blue,4);
                    g.Rod(new(side*.948f,.174f,-1.273f),new(side*.948f,.909f,-1.273f),.054f,trim,4);
                    g.Drum(side*.948f,.96f,-1.273f,.049f,.121f,Sky,6);
                    g.Drum(side*1.06f,.996f,.276f,.158f,.143f,Metal,8);
                    g.Drum(side*1.06f,1.08f,.276f,.124f,.039f,Yellow,8);
                    Box(.641f*side,.398f,-1.244f,.138f,.577f,.069f,trim);
                    Box(.641f*side,.433f,-1.288f,.057f,.385f,.032f,Yellow);
                    g.Armor(.987f*side,1.025f,-.808f,.462f,.162f,.488f,blue,.064f,.034f);
                    Worklight(.989f*side,1.022f,-1.052f,.225f,Sky);
                    for(int j=0;j<level;j++)Box(.403f*side,1.234f+.204f*j,-.603f,.229f,.073f,.056f,trim);
                }
                Crest(0,.967f,-1.19f,.203f);
                g.Armor(0,top,.1f,1.7f,.136f,1.53f,blue,.23f);
                g.Armor(0,top+.095f,.1f,1.69f,.083f,1.47f,Snow,.22f);
                g.Drum(-.25f,top+.293f,.05f,.147f,.426f,Metal);
                var mount=new Vector3(-.24f,top+.563f,.05f);
                var axis=new Vector3(-.63f,.48f,-.43f).normalized;
                g.Dish(mount,axis,.55f,Metal,Wall,Snow);
                g.Rod(mount,mount+axis*.594f,.029f,trim,7);
                g.Rod(mount+axis*.485f,mount+axis*.65f,.055f,blue,8);
                Flag(.709f,top+.106f,.296f,1.493f,1.478f);
                g.Drum(.709f,top+.287f,.296f,.106f,.293f,blue,8);
                if(level>1)Flag(-1.278f,.121f,-.955f,1.558f,.785f);
                g.Drum(-.25f,top+.09f,.05f,.523f,.098f,Warm,14);
                Worklight(0,top-.492f,-.621f,.828f,Sky);
            }
            else if(kind==17)
            {
                // Open counterpart of the armoured gate for the return march.
                Box(0,.119f,0,1.573f,.076f,.952f,Metal);
                for(int i=-4;i<=4;i++)
                    Box(.183f*i,.163f,-.278f,.083f,.018f,.345f,Snow);
                foreach(int s in new[]{-1,1})
                {
                    float x=.814f*s;
                    g.Armor(x,.549f,0,.292f,.911f,.582f,Wall,.046f);
                    g.Armor(x,.2f,0,.35f,.259f,.641f,Warm);
                    g.Armor(x,.836f,0,.334f,.205f,.635f,blue);
                    Box(x,.811f,-.334f,.19f,.089f,.058f,Yellow);
                    Box(x,.494f,-.309f,.142f,.372f,.035f,Metal);
                    Box(x,.611f,-.328f,.132f,.08f,.043f,Sky);
                    Box(x,.243f,-.319f,.277f,.183f,.067f,Ink);
                    for(int j=0;j<3;j++)
                        g.Side(-.358f,.016f,Yellow,(x-.127f+j*.083f,.165f),(x-.08f+j*.083f,.165f),
                            (x-.039f+j*.083f,.322f),(x-.086f+j*.083f,.322f));
                    g.Armor(x,.998f,0,.365f,.179f,.657f,Wall,.025f);
                    Box(x,.891f,-.328f,.341f,.051f,.089f,Yellow);
                    g.Drum(x,1.24f,.086f,.049f,.194f,Ink);
                    g.Drum(x,1.336f,.086f,.056f,.096f,Yellow);
                    if(s==1)Flag(x,1.211f,-.138f,.846f);
                }
                g.Armor(0,1.05f,0,1.929f,.257f,.622f,Wall,.049f);
                g.Armor(0,1.169f,0,2.013f,.087f,.721f,Warm,.053f);
                Box(0,1.045f,-.343f,1.392f,.124f,.098f,Ink);
                foreach(int sign in new[]{-1,1})
                {
                    Box(sign*.447f,1.068f,-.397f,.388f,.054f,.02f,Sky);
                    g.Rod(new(sign*.524f,.977f,-.199f),new(sign*.729f,.733f,-.199f),.048f,Metal,4);
                    g.Rod(new(sign*.524f,.977f,.195f),new(sign*.729f,.733f,.195f),.048f,Metal,4);
                }
                Crest(0,1.199f,-.439f,.231f);
            }
            else if(kind==11||kind==12)
            {
                if(kind==11)
                {
                    g.Armor(0,.363f,0,1,.6f,.4f,Warm,.026f,.02f);
                    Box(0,.423f,0,.632f,.434f,.429f,Wall);
                    Box(0,.172f,0,.71f,.146f,.483f,Metal);
                    g.Armor(0,.716f,0,1,.14f,.515f,Wall);
                    Box(0,.61f,0,1,.071f,.45f,blue);
                    Box(0,.795f,0,.65f,.024f,.221f,Warm);
                }
                else
                {
                    Box(0,.387f,0,1.53f,.64f,.16f,Metal);
                    foreach(int s in new[]{-1,1})
                    {
                        Box(s*.399f,.486f,-.126f,.646f,.127f,.059f,Yellow);
                        Box(s*.767f,.622f,-.261f,.181f,.196f,.063f,Sky);
                    }
                    for(int i=-3;i<=3;i++)Box(i*.185f,.42f,0,.024f,.638f,.2f,Ink);
                    Box(0,.81f,0,1.94f,.224f,.46f,blue);
                    Box(0,.768f,0,1.31f,.11f,.471f,Yellow);
                    g.Armor(0,.977f,0,1.934f,.161f,.567f,Wall,.043f);
                    g.Armor(0,1.072f,0,1.51f,.061f,.398f,blue,.039f);
                    g.Armor(0,1.13f,0,.985f,.064f,.341f,roof,.035f);
                    for(int i=-1;i<=1;i++)
                        Box(i*.33f,1.13f,0,.061f,.073f,.35f,Wall);
                    for(int i=-3;i<=3;i++)
                    {
                        float t=i*.16f;
                        g.Side(-.249f,.031f,Ink,(t-.08f,.712f),(t,.712f),(t+.064f,.827f),(t-.016f,.827f));
                    }
                    foreach(int s in new[]{-1,1})
                    {
                        g.Armor(s*.797f,.573f,0,.323f,1.047f,.649f,Wall,.035f);
                        Box(s*.797f,.644f,-.327f,.179f,.29f,.026f,trim);
                        Box(s*.797f,.714f,-.351f,.151f,.098f,.03f,Sky);
                        Box(s*.797f,1.122f,0,.364f,.102f,.682f,blue);
                        Signal(s*.811f,.167f,1.15f,.267f);
                        Worklight(s*.794f,.34f,-.329f,.189f,Yellow);
                    }
                }
                foreach(int s in new[]{-1,1})
                {
                    float x=(kind==11?.403f:.815f)*s;
                    g.Armor(x,.471f,0,.227f,.814f,.528f,Metal);
                    Box(x,.754f,0,.253f,.104f,.559f,blue);
                    Box(x,.898f,0,.232f,.086f,.511f,level>1?Yellow:blue);
                    Box(x,.158f,0,.251f,.115f,.566f,Yellow);
                    Box(x,.472f,0,.124f,.317f,.535f,Wall);
                }
            }
            else if(kind>=13)
            {
                g.Armor(0,.133f,0,1.8f,.099f,1.8f,Ink,.22f);
                g.Armor(0,.19f,0,1.667f,.108f,1.667f,Wall,.221f);
                g.Drum(0,.244f,0,.827f,.159f,Metal,14,.724f);
                for(int i=0;i<12;i++)
                {
                    var p=Quaternion.Euler(0,30*i,0)*Vector3.forward;
                    g.Rod(p*.641f+Vector3.up*.354f,p*.824f+Vector3.up*.254f,.043f,i%2==0?Yellow:Ink,5);
                }
                g.Drum(0,.336f,0,.715f,.061f,Yellow,16);
                g.Drum(0,.392f,0,.693f,.11f,Ink,16);
                g.Drum(0,.568f,0,.622f,.311f,blue,12,.529f);
                g.Armor(0,.764f,0,.968f,.285f,.827f,Wall,.117f,.061f);
                g.Armor(0,.677f,0,1.031f,.094f,.873f,Yellow,.091f);
                foreach(int sign in new[]{-1,1})
                {
                    Box(sign*.486f,.735f,.042f,.083f,.239f,.465f,blue);
                    for(int j=0;j<4;j++)Box(sign*.531f,.766f,-.094f+j*.092f,.037f,.117f,.038f,trim);
                    Box(sign*.367f,.775f,-.353f,.086f,.121f,.143f,Sky);
                    g.Drum(sign*.598f,.326f,.462f,.068f,.159f,Metal,6);
                    g.Drum(sign*.598f,.427f,.462f,.055f,.072f,Yellow,6);
                }
                g.Drum(.247f,1.092f,.267f,.017f,.386f,Metal);
                g.Drum(.247f,1.289f,.267f,.041f,.071f,Yellow);
                g.Armor(0,.919f,0,.727f,.099f,.738f,blue);
                g.Drum(-.177f,1.011f,.202f,.124f,.086f,Metal,8);
                Box(-.177f,1.066f,.202f,.16f,.056f,.136f,Sky);
                float rise=kind switch{14=>.87f,15=>.7f,_=>.2f};
                float reach=kind switch{14=>.481f,15=>.676f,16=>1.236f,_=>.968f};
                int n=kind==15?4:kind==16||level==3?2:1;
                for(int i=0;i<n;i++)
                {
                    var a=new Vector3((i-(n-1)*.5f)*(kind==15?.172f:.25f),.802f,-.198f);
                    var b=a+new Vector3(0,rise,-reach);
                    float r=kind switch{14=>.194f,15=>.076f,16=>.101f,_=>.084f};
                    g.Barrel(a,b,r,Metal,Ink);
                    g.Rod(Vector3.Lerp(a,b,.085f),Vector3.Lerp(a,b,.54f),r*1.165f,trim);
                    g.Rod(Vector3.Lerp(a,b,.81f),Vector3.Lerp(a,b,.91f),r*1.066f,Yellow);
                    if(kind==15)
                    {
                        g.Rod(Vector3.Lerp(a,b,.466f),Vector3.Lerp(a,b,.805f),r*1.102f,Wall,8);
                        g.Rod(b,b+(b-a)*.214f,r,roof,7,.008f);
                        g.Rod(Vector3.Lerp(a,b,.278f),Vector3.Lerp(a,b,.381f),r*1.226f,Yellow,6);
                    }
                }
                for(int i=0;i<level;i++) Box(.052f*i,.759f,.416f,.035f,.124f,.03f,Yellow);
            }
            else
            {
                float h=.78f+.094f*(level-1);
                bool hangar=kind is 2 or 4 or 8;
                float x=kind==4?-.63f:kind==2?.29f:0,z=.182f;
                float span=kind==4?2.29f:kind==2?1.97f:1.565f;
                if(kind==5) h+=.215f*level;
                if(kind==2) h+=.19f;
                if(kind==10)
                {
                    for(int i=0;i<4;i++)
                    {
                        var d0=Quaternion.Euler(0,90*i,0)*new Vector3(.535f,0,.535f);
                        var d1=Quaternion.Euler(0,90,0)*d0;
                        g.Rod(d0,d0*.452f+Vector3.up*1.231f,.055f,Metal);
                        g.Rod(d0,d1*.452f+Vector3.up*1.231f,.028f,Warm);
                    }
                    g.Drum(0,1.239f,0,.653f,.117f,blue);
                    g.Drum(0,1.343f,0,.664f,.073f,Wall);
                    g.Dome(0,1.557f,0,.49f,.475f,.481f,Snow,8,4,-.48f);
                    g.Drum(0,1.584f,0,.493f,.042f,Warm);
                    g.Drum(0,1.011f,0,.371f,.151f,Metal,8);
                    Signal(.543f,0,1.359f,.789f);
                }
                else
                {
                    g.Armor(x,.087f+h*.5f,z,span,h,1.235f,Wall,.059f,.018f,.031f);
                    g.Armor(x,.177f,z,span+.057f,.165f,1.264f,Warm);
                    if(kind is 4 or 8)CurvedRoof(x,h+.092f,z,span*.513f);
                    else if(kind is 1 or 5)
                    {
                        float e=span*.515f;
                        g.Side(z,1.264f,Wall,(x-e,h+.047f),(x,h+.45f),(x+e,h+.047f));
                        // Two closed planes preserve the ridge even when viewed through the gable.
                        foreach(int s in new[]{-1,1})
                            g.Side(z,1.369f,blue,(x+e*s,h+.05f),(x,h+.423f),(x,h+.488f),(x+e*s,h+.115f));
                        Box(x,h+.487f,z,.082f,.056f,1.398f,roof);
                        for(int j=-4;j<=4;j++)
                        {
                            float shift=j*.23f*e;
                            Box(x+shift,h+.287f+(1-Abs(shift)/e)*.354f-.165f,z,.029f,.026f,1.35f,roof);
                        }
                        for(int sign=-1;sign<=1;sign+=2)
                            g.Rod(new(x,h+.464f,z-.695f),new(x+e*sign,h+.095f,z-.695f),.043f,Snow,6);
                        Box(x,h+.228f,-.46f,.367f,.11f,.071f,trim);
                        Box(x,h+.229f,-.5f,.22f,.047f,.022f,Sky);
                        if(kind==5)
                            for(int j=0;j<level;j++)Box(x,.578f+.285f*j,z,span+.055f,.048f,1.29f,blue);
                    }
                    else
                    {
                        g.Armor(x,h+.106f,z,span+.057f,.106f,1.301f,blue,.055f);
                        g.Armor(x,h+.187f,z,span-.064f,.071f,1.167f,Snow,.061f);
                        for(int i=0;i<level;i++)
                        {
                            g.Armor(x-.416f+.307f*i,h+.288f,z+.147f,.26f,.15f,.341f,Metal);
                            for(int j=0;j<4;j++) Box(x-.417f+.307f*i,h+.367f,z+.068f+j*.061f,.2f,.018f,.026f,Black);
                        }
                    }
                    if(hangar)
                    {
                        Box(x,h*.5f+.069f,-.445f,span*.783f,h*.852f,.119f,Black);
                        Box(x,h*.893f,-.485f,span*.832f,.155f,.199f,Metal);
                        for(int j=-3;j<=3;j++)
                        {
                            float k=x+span*.099f*j;
                            g.Side(-.595f,.023f,Yellow,(k-.054f,h*.886f-.066f),(k+.024f,h*.886f-.066f),
                                (k+.1f,h*.886f+.066f),(k+.023f,h*.886f+.066f));
                        }
                        Box(x,.098f,-.681f,span*.718f,.023f,.526f,Metal);
                        foreach(int s in new[]{-1,1})
                        {
                            float jamb=x+span*s*.434f;
                            g.Armor(jamb,h*.51f+.069f,-.537f,.15f,h,.171f,Wall,.026f);
                            Box(jamb,h*.51f+.098f,-.63f,.101f,h*.622f,.042f,blue);
                            Box(jamb,h*.698f+.09f,-.655f,.083f,.123f,.023f,Sky);
                            Box(x+s*span*.34f,.115f,-.719f,.042f,.012f,.435f,Yellow);
                            Box(x+s*span*.295f,h*.746f,-.535f,.143f,.046f,.04f,Yellow);
                            for(int j=0;j<3;j++)Box(x+span*s*.348f,h*.698f-.046f*j,-.521f,.096f,.016f,.017f,Metal);
                        }
                    }
                    else
                    {
                        int rows=kind==5?1+level:1;
                        for(int r=0;r<rows;r++) for(int c=-2;c<=2;c++)
                            if(c!=0||r>0) Window(x+.285f*c,.436f+.316f*r,-.448f,.224f,.227f);
                        Box(x,.358f,-.478f,.264f,.525f,.098f,Ink);
                        Box(x,.639f,-.53f,.393f,.057f,.201f,blue);
                        for(int j=0;j<3;j++)Box(x,.120f+.024f*j,-.737f+.072f*j,.415f,.065f,.15f,Warm);
                    }
                    foreach(int side in new[]{-1,1})
                    {
                        for(int j=-1;j<=1;j++)
                        {
                            float xx=x+span*.5f*side;
                            Box(xx,.51f,z+.324f*j,.021f,.26f,.247f,trim);
                            Box(xx+side*.013f,.55f,z+.324f*j,.024f,.122f,.202f,Sky);
                            if(kind==5&&level>1)Box(xx,.881f,z+.324f*j,.029f,.188f,.217f,Ink);
                        }
                        Box(x+span*.5f*side,.36f,z,.047f,.073f,1.231f,blue);
                    }
                }
                switch(kind)
                {
                    case 1:
                        Flag(-.785f,.078f,-.698f,1.4f);
                        Box(0,.104f,-.734f,1.247f,.015f,.386f,0xb19473);
                        for(int i=0;i<4;i++)Box(.806f,.139f,-.803f+.106f*i,.182f,.154f,.094f,i%2==0?0x82a229:0x94b83d);
                        g.Armor(.542f,.391f,-.603f,.424f,.517f,.266f,Wall,.045f);
                        Box(.542f,.675f,-.603f,.456f,.069f,.321f,blue);
                        Window(.542f,.457f,-.735f,.338f,.19f);
                        Worklight(0,.647f,-.619f,.253f,Yellow);
                        break;
                    case 2:
                        Stack(-1.129f,.448f,.095f,1.542f,.143f);
                        Stack(-.802f,.448f,.095f,1.542f,.143f);
                        // Fuel vessel, feed pipes, access ladder and the pump enclosure.
                        g.Drum(-1.032f,.626f,-.246f,.262f,1.098f,blue);
                        g.Drum(-1.032f,1.091f,-.246f,.28f,.123f,Yellow);
                        g.Dome(-1.032f,1.146f,-.246f,.264f,.212f,.264f,Snow);
                        g.Drum(-1.032f,1.34f,-.246f,.086f,.07f,Metal,8);
                        g.Drum(-1.032f,.46f,-.246f,.267f,.165f,Wall,12);
                        g.Drum(-1.032f,.264f,-.246f,.277f,.256f,Metal,12);
                        for(int j=0;j<2;j++)
                        {
                            float dz=.04f+.146f*j;
                            var riser=new Vector3(-1.369f,.129f,dz);
                            var bend=riser+Vector3.up*(1.028f+.143f*j);
                            int c=j==0?Yellow:Metal;
                            g.Rod(riser,bend,.046f,c,7);
                            var next=bend+new Vector3(.079f,.082f,-.045f);
                            g.Rod(bend,next,.046f,c,7);
                            g.Rod(next,new(-1.04f,1.269f,-.259f),.046f,c,7);
                            g.Rod(riser+Vector3.up*.258f,riser+Vector3.up*.34f,.066f,Snow,7);
                        }
                        g.Armor(-1.323f,.332f,.545f,.19f,.44f,.536f,blue,.026f);
                        for(int j=0;j<4;j++)Box(-1.42f,.306f+.058f*j,.544f,.024f,.028f,.412f,Ink);
                        foreach(int s in new[]{-1,1})
                        {
                            var p=new Vector3(-1.032f+s*.196f,.146f,-.477f);
                            g.Rod(p,p+Vector3.up*.988f,.022f,Metal,6);
                            g.Rod(p+Vector3.up*.715f,p+Vector3.up*.782f,.031f,Yellow,6);
                        }
                        for(int j=0;j<6;j++)Box(-1.037f,.382f+.107f*j,-.526f,.213f,.023f,.029f,Wall);
                        // Raised skylight monitors, utility stacks and a jib over the work bay.
                        for(int j=0;j<2;j++)
                        {
                            float dz=.46f*j-.107f;
                            g.Armor(.421f,h+.312f,dz,1.235f,.174f,.335f,blue,.038f,.018f);
                            Box(.421f,h+.339f,dz-.168f,1.055f,.092f,.024f,Ink);
                            for(int a=-2;a<=2;a++)Box(.421f+a*.196f,h+.344f,dz-.189f,.153f,.065f,.03f,Sky);
                            g.Armor(.421f,h+.421f,dz,1.286f,.066f,.371f,blue,.038f);
                            Box(.421f,h+.462f,dz,1.186f,.023f,.22f,roof);
                            foreach(int sign in new[]{-1,1})Box(.421f+sign*.316f,h+.461f,dz,.042f,.023f,.334f,Wall);
                        }
                        Crate(1.247f,-.74f,.097f,.308f);
                        Crate(1.247f,-.74f,.409f,.237f);
                        Crate(-1.234f,-.738f,.097f,.288f);
                        Crate(-.975f,-.788f,.097f,.184f);
                        Barrel(-1.348f,.098f,-.409f,.095f,roof);
                        Barrel(-1.376f,.098f,-.173f,.092f,Yellow);
                        Barrel(1.01f,.098f,-.779f,.092f,blue);
                        g.Armor(1.355f,.499f,.32f,.194f,.792f,.796f,Metal,.024f);
                        Box(1.355f,.934f,.32f,.208f,.089f,.816f,Yellow);
                        for(int j=0;j<6;j++)Box(1.449f,.513f,.035f+j*.11f,.015f,.498f,.045f,Ink);
                        // The two assembly tracks extend from the shutter to the concrete apron.
                        for(int j=0;j<2;j++)
                        {
                            float track=.134f+j*.677f;
                            Box(track,.124f,-.686f,.076f,.019f,.528f,Yellow);
                            for(int a=0;a<4;a++)Box(track,.136f,-.852f+a*.104f,.043f,.009f,.047f,Black);
                            Worklight(x+(j==0?-.403f:.403f),h*.747f,-.517f,.263f,Yellow);
                        }
                        Crane(-.466f,-.723f,.104f,1.232f);
                        g.Armor(-.399f,.419f,-.89f,.184f,.435f,.096f,Metal,.021f);
                        Box(-.399f,.531f,-.942f,.154f,.123f,.018f,Ink);
                        Box(-.399f,.531f,-.952f,.111f,.079f,.022f,Sky);
                        Crest(-.531f,.753f,-.831f,.149f);
                        Signal(1.126f,.63f,h+.198f,.634f);
                        break;
                    case 3:
                        Crane(-.52f,-.622f,.081f,1.077f);
                        Flag(.524f,.108f,-.773f,1.42f);
                        g.Armor(.276f,h+.446f,.36f,.65f,.577f,.631f,Wall,.112f,.052f);
                        g.Armor(.276f,h+.684f,.36f,.727f,.178f,.688f,Ink,.061f);
                        g.Armor(.276f,h+.703f,.36f,.749f,.089f,.697f,Sky,.061f);
                        g.Armor(.276f,h+.829f,.36f,.792f,.077f,.744f,blue,.106f);
                        g.Dish(new(.31f,h+.964f,.37f),new Vector3(-.43f,.69f,-.63f).normalized,.244f,Metal,Snow,Wall);
                        for(int i=0;i<3;i++)
                        {
                            Box(.077f-.248f*i,.181f,-.836f,.227f,.157f,.15f,i==0?blue:Wood);
                            g.Drum(-.84f,.157f,-.696f+.326f*i,.053f,.129f,Metal,7);
                        }
                        break;
                    case 4:
                        Box(1.193f,.094f,0,1.218f,.034f,1.8f,Metal);
                        for(int i=-2;i<=2;i++)Box(1.193f,.122f,.342f*i,.05f,.018f,.24f,Snow);
                        foreach(int s in new[]{-1,1})Box(1.193f+s*.533f,.12f,0,.03f,.019f,1.741f,Yellow);
                        Box(.513f,.684f,.451f,.384f,1.214f,.418f,Warm);
                        Box(.513f,1.343f,.451f,.606f,.262f,.682f,trim);
                        Box(.513f,1.352f,.451f,.615f,.131f,.701f,Sky);
                        Box(.513f,1.532f,.451f,.684f,.122f,.73f,Wall);
                        Flag(.501f,1.598f,.47f,.557f);break;
                    case 6: for(int j=-2;j<=2;j++)Crate(j*.356f,-.672f,.098f,.336f);break;
                    case 7:
                        Box(0,h+.286f,-.434f,.582f,.568f,.137f,Metal);
                        Box(0,h+.286f,-.461f,.546f,.532f,.129f,Snow);
                        Box(0,h+.286f,-.532f,.453f,.161f,.026f,0x009b4a);
                        Box(0,h+.286f,-.533f,.16f,.45f,.025f,0x009b4a);
                        Box(.456f,h+.245f,.313f,.509f,.037f,.548f,Snow);
                        Box(.456f,h+.271f,.313f,.41f,.025f,.123f,0x009b4a);
                        Box(.456f,h+.272f,.313f,.123f,.025f,.413f,0x009b4a);
                        break;
                    case 8:
                        Crate(-.603f,-.657f,.097f,.316f);
                        Crate(.649f,-.672f,.097f,.316f);break;
                    case 9:
                        Stack(-.337f,.4f,h+.2f,.935f,.182f);Stack(.32f,.4f,h+.2f,.935f,.182f);
                        foreach(int s in new[]{-1,1})
                        {
                            for(int i=0;i<3;i++)
                            {
                                var a=new Vector3(.493f*s,.21f,-.527f-i*.108f);
                                g.Rod(a,a+Vector3.up*.46f,.048f,Yellow,6);
                                g.Rod(a+Vector3.up*.46f,a+new Vector3(0,.57f,.341f),.048f,Metal,6);
                            }
                        }
                        Box(0,.639f,-.523f,.595f,.716f,.124f,blue);
                        g.Rod(new(.085f,.97f,-.601f),new(-.139f,.632f,-.601f),.068f,Yellow);
                        g.Rod(new(-.103f,.622f,-.601f),new(.107f,.622f,-.601f),.062f,Yellow);
                        g.Rod(new(.139f,.626f,-.601f),new(-.071f,.306f,-.601f),.066f,Yellow);
                        break;
                }
            }
            return g.Build($"War facility {kind} L{level}");
        }

        internal static Mesh Equipment(int kind,bool enemy)
        {
            var g=new ModelGeometry(Kind.Tank);
            int paint=enemy?0xe92f21:0x154fcb;
            if(kind<0)
            {
                // Supply convoy's six-wheel field truck.
                g.Armor(0,.183f,0,1.284f,.136f,.508f,Metal);
                g.Armor(.37f,.359f,0,.477f,.428f,.531f,Wall,.033f,.045f);
                g.Armor(.372f,.459f,0,.496f,.154f,.535f,Ink,.03f,.026f);
                g.Box(.608f,.468f,0,.023f,.108f,.407f,Sky);
                g.Box(.628f,.311f,0,.078f,.091f,.507f,paint);
                g.Box(.624f,.351f,0,.044f,.136f,.249f,Ink);
                for(int j=-2;j<=2;j++)g.Box(.648f,.352f,j*.049f,.017f,.102f,.017f,Metal);
                g.Box(.388f,.591f,0,.382f,.042f,.505f,paint);
                g.Box(.322f,.639f,0,.093f,.061f,.241f,Yellow);
                g.Armor(-.271f,.404f,0,.764f,.41f,.545f,paint,.031f,.018f,.039f);
                for(int i=0;i<4;i++)g.Box(-.54f+i*.18f,.403f,0,.017f,.425f,.556f,Metal);
                foreach(int side in new[]{-1,1})
                {
                    g.Box(.373f,.463f,side*.263f,.265f,.103f,.015f,Sky);
                    g.Box(.671f,.298f,side*.202f,.027f,.055f,.091f,Yellow);
                    foreach(float x in new[]{-.493f,-.211f,.42f})
                    {
                        var v=new Vector3(x,.126f,side*.239f);
                        g.Rod(v-Vector3.forward*.057f,v+Vector3.forward*.057f,.126f,Black,10);
                        g.Rod(v-Vector3.forward*.069f,v+Vector3.forward*.069f,.062f,Metal);
                    }
                }
            }
            else if(kind==4)
            {
                // Well deck, stern wheelhouse, cargo ramp and stowed crates.
                g.Loft(Metal,(-.885f,.02f,.264f,.561f),(-.742f,.019f,.317f,.63f),(.795f,.018f,.313f,.612f),(.89f,.034f,.23f,.49f));
                g.Box(0,.18f,0,1.649f,.049f,.554f,Warm);
                foreach(int s in new[]{-1,1})
                {
                    g.Box(0,.27f,s*.257f,1.697f,.153f,.062f,paint);
                    g.Box(0,.348f,s*.261f,1.695f,.025f,.064f,Snow);
                    for(int i=0;i<6;i++)g.Box(-.695f+i*.278f,.214f,s*.293f,.032f,.259f,.034f,Wall);
                    for(int i=0;i<3;i++)
                    {
                        float x=-.29f+i*.295f,z=s*.107f;
                        g.Box(x,.302f,z,.261f,.18f,.198f,i==0?paint:i==1?Wood:Yellow);
                        g.Box(x-.066f,.306f,z,.024f,.191f,.205f,Wall);
                        g.Box(x+.066f,.306f,z,.024f,.191f,.205f,Wall);
                    }
                    g.Box(-.609f,.58f,s*.24f,.248f,.053f,.021f,Sky);
                    g.Box(.735f,.361f,s*.246f,.089f,.111f,.075f,Yellow);
                    g.Side(.304f*s,.018f,Wall,(-.6f,.092f),(-.457f,.097f),(-.363f,.212f),(-.508f,.214f));
                    g.Side(.304f*s,.018f,Yellow,(-.421f,.092f),(-.323f,.097f),(-.229f,.212f),(-.322f,.214f));
                }
                g.Armor(-.637f,.443f,0,.348f,.41f,.458f,Wall);
                g.Box(-.622f,.58f,0,.389f,.074f,.478f,Ink);
                g.Box(-.619f,.671f,0,.414f,.072f,.483f,paint);
                g.Drum(-.621f,.812f,0,.014f,.277f,Metal);
                g.Box(-.621f,.916f,0,.107f,.055f,.29f,Wall);
                g.Box(-.619f,.969f,0,.053f,.036f,.117f,Yellow);
                g.Box(.842f,.264f,0,.046f,.27f,.524f,Metal);
                for(int j=-2;j<=2;j++)g.Box(.871f,.293f,j*.081f,.017f,.19f,.037f,Yellow);
            }
            else if(kind is 6 or 7)
            {
                bool bomber=kind==6;
                g.Loft(Wall,(-.864f,.096f,.144f,.166f),(-.41f,.006f,.262f,.312f),(.421f,.003f,.271f,.335f),
                    (.694f,-.004f,.185f,.223f),(.8f,-.024f,.066f,.054f));
                g.Loft(Ink,(.297f,.124f,.035f,.21f),(.46f,.136f,.067f,.248f),(.634f,.079f,.045f,.139f));
                for(int s=-1;s<=1;s+=2)
                {
                    g.Plan(.043f,.05f,bomber?paint:Wall,(.384f,s*.067f),(-.71f,s*.143f),(-.448f,s*1.043f),(-.282f,s*1.072f));
                    g.Plan(.074f,.016f,bomber?Wall:paint,(.137f,s*.415f),(-.406f,s*.995f),(-.314f,s*1.021f));
                    g.Plan(.075f,.02f,Yellow,(-.159f,s*.879f),(-.477f,s*.879f),(-.456f,s*.956f),(-.205f,s*.956f));
                    g.Dome(-.376f,.053f,s*1.036f,.061f,.035f,.041f,s==1?0x18ef9f:0xff4415,7,2);
                    g.Plan(.1f,.032f,paint,(-.517f,s*.062f),(-.826f,s*.059f),(-.902f,s*.427f),(-.76f,s*.391f));
                    for(int j=0;j<2;j++)
                    {
                        var b=new Vector3(.026f-.159f*j,-.058f,s*(.337f+j*.261f));
                        g.Rod(b-Vector3.right*.218f,b+Vector3.right*.205f,.076f,Metal,12);
                        g.Rod(b+Vector3.right*.181f,b+Vector3.right*.232f,.084f,paint,12);
                        g.Rod(b+Vector3.right*.23f,b+Vector3.right*.243f,.057f,Black,8);
                        g.Rod(b-Vector3.right*.276f,b-Vector3.right*.184f,.055f,Ink,8,.066f);
                        g.Rod(b-Vector3.right*.28f,b-Vector3.right*.274f,.042f,Sky,7);
                    }
                    for(int j=0;j<6;j++)g.Box(-.285f+j*.096f,.053f,s*.153f,.042f,.038f,.026f,Sky);
                }
                g.Side(0,.046f,paint,(-.861f,.119f),(-.913f,.365f),(-.817f,.387f),(-.532f,.094f));
                g.Side(0,.05f,Yellow,(-.896f,.292f),(-.912f,.357f),(-.804f,.37f),(-.754f,.309f));
                g.Box(.459f,.258f,0,.065f,.029f,.179f,Sky);
            }
            else if(kind==3)
            {
                // A low stern battery and broad hull bands. The animated bow
                // turret remains unobstructed when it traverses across the deck.
                g.Armor(-.841f,.327f,0,.225f,.176f,.274f,Wall,.029f,.019f);
                g.Box(-.813f,.416f,0,.169f,.052f,.212f,paint);
                for(int j=-1;j<=1;j++)
                    g.Rod(new(-.877f,.357f,j*.067f),new(-1.148f,.42f,j*.067f),.026f,Metal,6);
                foreach(int side in new[]{-1,1})
                {
                    foreach(float x in new[]{-.62f,.231f})
                        g.Side(side*.246f,.013f,Yellow,(x,-.02f),(x+.084f,-.02f),(x+.248f,.163f),(x+.16f,.163f));
                    g.Box(.279f,.449f,side*.141f,.106f,.046f,.037f,Yellow);
                }
            }
            else if(kind==9)
            {
                g.Rod(new(-.226f,.324f,-.097f),new(.291f,.381f,-.097f),.039f,Metal,6);
                g.Rod(new(.134f,.363f,-.097f),new(.237f,.374f,-.097f),.043f,Yellow,6);
            }
            return g.Build("War equipment "+kind);
        }
    }
}
