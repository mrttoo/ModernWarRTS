using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        void Ship()
        {
            bool patrol = kind == Kind.Boat;
            Part(body,"Hull",Vector3.zero,m =>
            {
                if(!m.Far)DeckKit(m,patrol);
                if(m.Full)HullDetail(m,patrol);
                m.Loft(enemy ? 0x292E3D : Azure,(-.771f,.055f,.219f,.352f),(-.657f,.055f,.24f,.403f),
                    (.36f,.055f,.24f,.418f),(.646f,.095f,.242f,.251f),(.858f,.166f,.127f,.019f));
                m.Loft(patrol?Steel:Indigo,(-.769f,-.018f,.139f,.36f),(-.651f,-.017f,.144f,.4f),(.33f,-.017f,.144f,.417f),(.815f,.08f,.112f,.03f));
                if(patrol)
                {
                    m.Loft(Scarlet,(.585f,.103f,.24f,.31f),(.68f,.112f,.248f,.239f),(.873f,.16f,.161f,.026f));
                    m.Loft(Ink,(-.67f,.211f,.082f,.368f),(.11f,.205f,.156f,.41f),(.496f,.203f,.088f,.255f));
                    m.Loft(Scarlet,(-.21f,.333f,.196f,.23f),(.137f,.342f,.207f,.236f),(.363f,.26f,.047f,.198f));
                    m.Loft(0xFF9C0A,(-.044f,.382f,.153f,.246f),(.123f,.389f,.158f,.252f),(.348f,.286f,.049f,.195f));
                    foreach(int s in Signs)
                    {
                        m.Armor(-.271f,.302f,.178f*s,.495f,.195f,.156f,Rubber,.021f);
                        for(int a=0;a<2;a++)for(int b=0;b<2;b++)
                        {
                            Vector3 q=new(-.032f,.256f+b*.084f,s*(.138f+a*.076f));
                            m.Rod(q,q+Vector3.right*.088f,.036f,Scarlet,8,.017f);
                        }
                        m.Drum(-.38f,.45f,.104f*s,.012f,.56f,Steel,6,.006f);
                        m.Side(.207f*s,.02f,Scarlet,(-.27f,-.01f),(-.128f,.171f),(-.04f,.171f),(-.176f,-.01f));
                        m.Rod(new(-.24f,.4f,.09f*s),new(-.21f,.55f,.087f*s),.016f,paint,5);
                        m.Rod(new(.02f,.405f,.09f*s),new(-.04f,.55f,.087f*s),.016f,paint,5);
                    }
                    m.Armor(-.121f,.557f,0,.257f,.032f,.237f,Scarlet);
                    m.Drum(-.118f,.613f,0,.024f,.115f,Ink,6);
                    m.Box(-.118f,.688f,0,.053f,.087f,.139f,Steel);
                    // Armoured windscreen ribs, cooling louvers and launch pod clasps.
                    m.Rod(new(.116f,.464f,0),new(.35f,.308f,0),.009f,Rubber,6);
                    m.Rod(new(.093f,.467f,-.115f),new(.093f,.467f,.115f),.011f,Ink,6);
                    foreach(int sign in Signs)
                    {
                        m.Rod(new(.106f,.45f,sign*.108f),new(.335f,.301f,sign*.092f),.012f,Garnet,6);
                        m.Box(-.272f,.31f,sign*.257f,.402f,.105f,.012f,Steel);
                        for(int i=0;i<7;i++)
                            m.Box(-.433f+.038f*i,.31f,sign*.266f,.019f,.082f,.014f,Ink);
                        for(int i=0;i<2;i++)
                        {
                            float x=-.463f+i*.354f;
                            m.Box(x,.399f,sign*.181f,.038f,.021f,.147f,Scarlet);
                            m.Box(x,.308f,sign*.264f,.034f,.185f,.015f,Scarlet);
                            m.Box(x,.339f,sign*.276f,.032f,.028f,.011f,Gold);
                        }
                        m.Box(-.11f,.687f,sign*.075f,.037f,.05f,.019f,Lava);
                        m.Armor(.472f,.252f,sign*.093f,.1f,.048f,.069f,Steel,.011f,.005f);
                        m.Box(.523f,.255f,sign*.093f,.016f,.029f,.046f,Gold);
                    }
                    return;
                }
                m.Plan(.171f,.029f,trim,(-.76f,-.158f),(-.651f,-.192f),(.38f,-.194f),(.638f,-.124f),
                    (.819f,0),(.638f,.124f),(.38f,.194f),(-.651f,.192f),(-.76f,.158f));
                foreach (int s in Signs)
                {
                    m.Side(s*.199f,.025f,paint,(-.662f,.11f),(-.662f,.173f),(.399f,.173f),(.389f,.11f));
                    m.Rod(new(.353f,.168f,.186f*s),new(.651f,.21f,.109f*s),.021f,trim,5);
                    m.Rod(new(.644f,.209f,.109f*s),new(.854f,.233f,0),.017f,trim,5);
                    m.Box(-.11f,.086f,.213f*s,1.078f,.048f,.014f,Porcelain);
                    m.Box(-.141f,.172f,.202f*s,1.01f,.015f,.021f,enemy ? Scarlet : Cream);
                    m.Rod(new(.66f,.141f,.112f*s),new(.66f,.141f,.133f*s),.021f,Ink,6);
                    m.Armor(-.728f,.214f,.108f*s,.055f,.046f,.081f,shade,.009f);
                    for (int j = 0; j < 2; j++)
                    {
                        float x = -.071f+j*.116f;
                        m.Side(s*.222f,.012f,Gold,(x,-.042f),(x+.118f,.178f),(x+.195f,.178f),(x+.077f,-.042f));
                    }
                    m.Armor(-.631f,.21f,.098f*s,.156f,.079f,.106f,trim,.017f,.014f);
                }
                m.Armor(-.061f,.231f,0,.692f,.126f,.334f,paint,.043f,.02f,.011f);
                m.Armor(.087f,.309f,0,.359f,.17f,.301f,trim,.037f,.024f,.011f,-.028f);
                m.Armor(.085f,.381f,0,.315f,.123f,.299f,Ink,.041f,-.008f);
                m.Armor(.144f,.389f,0,.221f,.072f,.315f,glass,.022f,-.003f);
                m.Armor(.08f,.447f,0,.352f,.047f,.331f,trim,.033f,.007f);
                m.Armor(.058f,.476f,0,.29f,.029f,.281f,paint,.021f);
                foreach (int s in Signs)
                {
                    m.Box(.131f,.391f,s*.159f,.018f,.09f,.014f,Ink);
                    m.Box(.257f,.391f,s*.068f,.014f,.08f,.015f,Ink);
                    m.Side(.141f*s,.031f,trim,(-.29f,.198f),(-.243f,.312f),(.029f,.317f),(.086f,.205f));
                    m.Side(.144f*s,.033f,trim,(.086f,.199f),(.178f,.318f),(.246f,.318f),(.319f,.199f));
                    m.Side(.16f*s,.022f,Ink,(-.202f,.249f),(-.181f,.295f),(-.02f,.295f),(-.012f,.249f));
                    m.Box(-.147f,.273f,s*.174f,.051f,.033f,.011f,0x245585);
                    m.Box(-.083f,.273f,s*.174f,.044f,.033f,.011f,0x4286B9);
                    m.Box(.036f,.338f,.154f*s,.121f,.021f,.015f,Steel);
                }
                m.Armor(-.219f,.326f,0,.156f,.136f,.202f,shade,.025f,.024f);
                m.Armor(-.231f,.399f,0,.131f,.035f,.182f,trim,.024f);
                m.Armor(-.231f,.42f,0,.08f,.015f,.127f,Rubber,.017f);
                m.Drum(-.22f,.497f,0,.044f,.156f,Ink,8);
                m.Dome(-.22f,.583f,0,.09f,.096f,.096f,Porcelain,10,5,-1.48f);
                m.Drum(.056f,.595f,0,.054f,.232f,Azure,6,.022f);
                m.Drum(.056f,.783f,0,.016f,.193f,Indigo,6,.009f);
                for(int k=0;k<2;k++)m.Box(.056f,.624f+k*.102f,0,.112f,.022f,.258f-k*.052f,Porcelain);
                foreach(int s in Signs)
                {
                    var q=new Vector3(-.553f,.249f,.093f*s);
                    m.Rod(q,q+new Vector3(.1f,.175f,0),.079f,Porcelain,4);
                    m.Rod(q,q+new Vector3(-.031f,-.055f,0),.072f,Ink,4);
                }
                m.Armor(-.353f,.324f,0,.18f,.231f,.266f,trim,.03f,.025f);
                m.Armor(-.339f,.438f,0,.174f,.043f,.235f,Azure,.019f);
                m.Drum(.073f,.502f,0,.068f,.026f,Ink,10);
                m.Drum(.073f,.531f,0,.032f,.052f,Steel,8);
                m.Side(0,.085f,Porcelain,(-.013f,.546f),(.156f,.546f),(.145f,.587f),(-.013f,.623f));
                m.Box(.154f,.566f,0,.015f,.033f,.072f,Azure);
                m.Box(.006f,.599f,0,.026f,.015f,.091f,Alloy);
                m.Drum(-.339f,.485f,0,.087f,.176f,Steel,6,.052f);
                m.Armor(-.34f,.582f,0,.159f,.025f,.295f,Porcelain);
                m.Drum(-.34f,.625f,0,.031f,.21f,Ink,8);
                m.Drum(-.341f,.759f,0,.009f,.12f,Steel,6,.006f);
                foreach (int s in Signs)
                {
                    m.Drum(-.34f,.617f,s*.125f,.016f,.087f,Steel,6);
                    m.Drum(-.34f,.662f,s*.125f,.016f,.021f,s < 0 ? Cyan : Scarlet,6);
                    m.Rod(new(-.339f,.477f,0),new(-.339f,.573f,.123f*s),.012f,Ink,6);
                    m.Side(.126f*s,.082f,Azure,(-.555f,.19f),(-.493f,.369f),(-.395f,.369f),(-.395f,.19f));
                    m.Armor(-.453f,.386f,.124f*s,.091f,.054f,.081f,Cream,.012f);
                    m.Box(-.454f,.255f,s*.167f,.061f,.091f,.014f,Ink);
                    m.Box(-.454f,.254f,s*.175f,.04f,.047f,.009f,Steel);
                    m.Armor(-.372f,.21f,s*.172f,.101f,.041f,.045f,trim,.009f);
                }
                m.Armor(-.65f,.211f,0,.176f,.072f,.126f,Azure,.013f);
                m.Drum(-.644f,.259f,0,.042f,.056f,Steel,8);
                m.Drum(-.644f,.321f,0,.014f,.119f,Porcelain,6);
                m.Drum(.724f,.266f,0,.012f,.113f,Steel,6);
                m.Drum(.724f,.316f,0,.013f,.029f,Cream,6);
                m.Armor(.587f,.213f,0,.076f,.051f,.113f,Alloy,.012f,.01f);
                m.Box(.589f,.239f,0,.032f,.008f,.079f,Ink);
                for (int j = 0; j < level; j++) m.Box(-.68f+.032f*j,.255f,0,.02f,.035f,.16f,Gold);
            });
            if (!patrol)
                radar = Part(body,"Search mast",new(-.34f,.703f,0),m =>
                {
                    m.Armor(0,0,0,.078f,.082f,.225f,trim,.015f,.009f);
                    m.Box(.04f,0,0,.014f,.043f,.169f,Ink);
                    for(int j=-3;j<=3;j++)m.Box(.049f,0,.024f*j,.008f,.031f,.013f,Cyan);
                });
            turret=Pivot(body,"Deck mount",patrol?new(.523f,.256f,0):new(.447f,.197f,0));
            if(patrol)turret.localScale=Vector3.one*.82f;
            Part(turret,"Barbette",Vector3.zero,m=>{
                if(m.Full)NavalMount(m);
                m.Drum(0,.019f,0,.11f,.055f,Porcelain,10,.091f);
                m.Armor(0,.087f,0,.184f,.115f,.161f,patrol?Scarlet:Azure,.024f,.013f);
            });
            if(kind==Kind.Escort)EscortBattery();
            else
            {
                gun=Part(turret,"Deck gun",Vector3.zero,m=>{
                    m.Ring(new(.099f,.102f,0),new(.136f,.108f,0),.029f,.021f,Steel);
                    m.Ring(new(.165f,.112f,0),new(.18f,.114f,0),.023f,.016f,Alloy);
                    m.Rod(new(.073f,.098f,0),new(.272f,.127f,0),.023f,patrol?Steel:Indigo,8,.014f);
                    m.Barrel(new(.248f,.124f,0),new(.336f,.137f,0),.019f,Porcelain,Alloy,8);
                });
                muzzlePoint=new(.336f,.137f,0);
            }
            muzzle=gun;
            body.localScale=patrol?new Vector3(.689f,.668f,.806f):new Vector3(1.22f,.95f,1.02f);
        }

        void Fortress()
        {
            Part(body,"Citadel",Vector3.zero,m =>
            {
                m.Drum(0,.064f,0,1.439f,.244f,Rubber,12,1.5f);
                m.Drum(0,.209f,0,1.506f,.179f,0x34394C,12,1.439f);
                m.Drum(0,.295f,0,1.455f,.061f,0x242634,12,1.432f);
                m.Drum(0,.358f,0,1.442f,.116f,Steel,12,1.316f);
                m.Drum(0,.419f,0,1.33f,.026f,Ink,12);
                m.Drum(0,.434f,0,1.301f,.027f,0x535667,12);
                // Raised perimeter walkway and lamps between the batteries.
                for(int i=0;i<48;i++)
                {
                    float a=i*Mathf.PI/24;
                    var n=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var end=new Vector3(Mathf.Cos(a+Mathf.PI/24),0,Mathf.Sin(a+Mathf.PI/24));
                    if(i%12 is 0 or 1 or 2 or 10 or 11)
                    {
                        var p=n*1.343f;
                        m.Drum(p.x,.517f,p.z,.014f,.144f,Steel,6);
                        if(i%12!=2)m.Rod(p+Vector3.up*.589f,end*1.343f+Vector3.up*.589f,.014f,Alloy,6);
                        if(i%2==0)m.Drum(p.x,.609f,p.z,.026f,.039f,Lava,8);
                    }
                }
                // Reinforced buttresses in the gaps between the four batteries.
                for (int k = 0; k < 8; ++k)
                {
                    float a = (k+.5f)*Mathf.PI/4;
                    var n = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    Vector3 point = n * 1.495f + Vector3.up*.043f;
                    Vector3 top = n * 1.231f + Vector3.up*.485f;
                    m.Rod(point,top,.141f,0x252938,6,.124f);
                    m.Rod(point+n*.034f,top+n*.039f,.125f,Steel,6,.101f);
                    m.Rod(point+n*.046f,Vector3.Lerp(point,top,.4f)+n*.061f,.12f,0xA13433,6,.115f);
                    m.Rod(top,top+Vector3.up*.019f,.074f,Alloy,6,.059f);
                    m.Rod(point+n*.112f,top+n*.106f,.122f,Scarlet,5,.081f);
                    if(k%2==0)
                    {
                        Vector3 post=n*1.02f;
                        m.Drum(post.x,.788f,post.z,.026f,.75f,Steel,8,.015f);
                        m.Drum(post.x,.906f,post.z,.031f,.102f,Scarlet,8);
                        m.Drum(post.x,1.171f,post.z,.02f,.043f,Gold,8);
                    }
                }
                foreach (int s in Signs)
                {
                    foreach (int d in Signs)
                    {
                        m.Armor(.751f*s,.403f,.713f*d,.811f,.216f,.806f,0x313548,.147f,.073f,.026f);
                        m.Armor(.751f*s,.502f,.713f*d,.662f,.06f,.666f,Alloy,.11f,.023f);
                        m.Armor(.751f*s,.547f,.713f*d,.62f,.07f,.628f,Steel,.107f,.019f);
                        m.Armor(.954f*s,.216f,.96f*d,.335f,.323f,.343f,0x414456,.04f,.037f,.018f);
                        m.Armor(.965f*s,.362f,.965f*d,.278f,.081f,.29f,Garnet,.046f,.02f);
                        m.Armor(.91f*s,.259f,.91f*d,.533f,.304f,.541f,0x3B3E4F,.097f,.047f,.017f);
                        m.Armor(.919f*s,.412f,.91f*d,.439f,.024f,.446f,Alloy,.068f);
                        m.Armor(.785f*s,.451f,.307f*d,.224f,.031f,.123f,Ink,.015f);
                        m.Box(.785f*s,.47f,.307f*d,.148f,.013f,.036f,Gold);
                        m.Armor(.358f*s,.451f,.846f*d,.086f,.041f,.349f,Alloy,.018f);
                        m.Armor(.486f*s,.272f,1.263f*d,.244f,.349f,.306f,Steel,.053f,.042f,.019f);
                        m.Armor(.486f*s,.337f,1.31f*d,.132f,.219f,.245f,Garnet,.027f,.018f);
                    }
                    m.Armor(0,.293f,1.263f*s,.689f,.296f,.46f,Ink,.094f,.075f,.021f);
                    m.Armor(0,.446f,1.252f*s,.658f,.089f,.392f,Scarlet,.051f,.017f,.013f);
                    m.Armor(1.267f*s,.289f,0,.46f,.296f,.704f,Ink,.083f,.075f,.026f);
                    m.Armor(1.261f*s,.433f,0,.402f,.086f,.68f,Scarlet,.055f,.014f,.013f);
                    m.Armor(0,.49f,1.153f*s,.515f,.031f,.099f,Garnet,.014f);
                    m.Armor(1.153f*s,.478f,0,.099f,.031f,.519f,Garnet,.014f);
                    foreach (int d in Signs)
                    {
                        m.Box(.22f*d,.491f,1.274f*s,.012f,.01f,.19f,0x8E292B);
                        m.Box(1.27f*s,.478f,.22f*d,.19f,.01f,.012f,0x8E292B);
                    }
                    m.Armor(0,.455f,.847f*s,.401f,.044f,.251f,Ink,.023f);
                    m.Armor(.847f*s,.455f,0,.251f,.044f,.401f,Ink,.023f);
                    for (int j = -2; j <= 2; j++)
                    {
                        m.Box(.07f*j,.478f,.847f*s,.039f,.02f,.182f,Steel);
                        m.Box(.847f*s,.478f,.07f*j,.182f,.02f,.039f,Steel);
                    }
                    for (int j = 0; j < 3; j++)
                    {
                        m.Box(0,.179f+j*.061f,s*(1.498f-j*.014f),.393f,.028f,.028f,Lava);
                        m.Box(s*(1.498f-j*.014f),.179f+j*.061f,0,.028f,.028f,.397f,Lava);
                    }
                    m.Armor(-.704f,.679f,.315f*s,.194f,.495f,.177f,Ink,.027f,.022f);
                    m.Armor(-.704f,.912f,.315f*s,.174f,.096f,.169f,Steel,.021f);
                    m.Drum(-.704f,1.032f,.315f*s,.05f,.205f,Steel,8);
                    m.Drum(-.704f,1.164f,.315f*s,.023f,.182f,Ink,6);
                    m.Drum(-.704f,1.27f,.315f*s,.024f,.095f,Scarlet,6);
                    m.Drum(-.774f,1.014f,.254f*s,.019f,.237f,Alloy,6);
                    m.Drum(-.774f,1.138f,.254f*s,.021f,.046f,Lava,6);
                }
                m.Drum(0,.517f,0,.657f,.191f,0x353A4E,10,.557f);
                m.Drum(0,.599f,0,.591f,.039f,Ink,12,.567f);
                m.Drum(0,.633f,0,.569f,.066f,0x686B7B,12,.512f);
                m.Drum(0,.706f,0,.505f,.137f,0xFF6A0D,12,.476f);
                m.Drum(0,.71f,0,.501f,.061f,0xFFD42D,12,.49f);
                m.Drum(0,.785f,0,.497f,.065f,Ink,12,.473f);
                m.Drum(0,.808f,0,.479f,.023f,0x7E7E8A,12,.451f);
                m.Drum(0,.838f,0,.405f,.083f,Rubber,12);
                for (int j = 0; j < 8; j++)
                {
                    float a = j*Mathf.PI/4;
                    m.Drum(.486f*Mathf.Cos(a),.705f,.486f*Mathf.Sin(a),.049f,.151f,Ink,6);
                    m.Drum(.579f*Mathf.Cos(a),.531f,.579f*Mathf.Sin(a),.076f,.197f,Steel,6,.049f);
                    m.Drum(.393f*Mathf.Cos(a),.848f,.393f*Mathf.Sin(a),.027f,.046f,Lava,6);
                }
            });
            radar = Part(body,"Crimson radome",new(0,1.092f,0),m =>
            {
                if(level!=2)m.Radome(.415f);
                else
                {
                    m.Dome(0,0,0,.44f,.54f,.44f,0x4E9FCC,12,5);
                    m.Drum(0,.113f,0,.469f,.071f,Ice,12);
                    m.Drum(0,.245f,0,.418f,.046f,Cyan,12);
                    m.Drum(0,.535f,0,.16f,.32f,Steel,8,.047f);
                    m.Drum(0,.719f,0,.054f,.07f,Lava,6);
                }
            });
            if(level==3)StormArray();
            if(level==2)Part(body,"Icebreakers",Vector3.zero,m=>{
                foreach(int s in Signs)
                {
                    m.Armor(0,.41f,s*1.026f,.99f,.33f,.19f,Ice,.07f,.05f);
                    m.Box(0,.445f,s*1.126f,.68f,.076f,.023f,Scarlet);
                    foreach(int end in Signs)
                    {
                        float x=end*.42f;
                        m.Drum(x,.90f,.41f*s,.119f,.84f,Steel,6,.086f);
                        m.Drum(x,1.34f,.41f*s,.092f,.153f,Porcelain,6,.024f);
                        m.Drum(x,1.22f,.41f*s,.109f,.07f,Lava,6);
                    }
                }
            });
            towers = new Transform[4];
            cannons = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                bool missiles = i >= 2;
                towers[i] = Pivot(body,"Battery",new(missiles ? -.751f : .751f,.579f,(i%2 == 0 ? 1 : -1)*.713f));
                Part(towers[i],"Mount",Vector3.zero,m =>
                {
                    m.Drum(0,.028f,0,.287f,.072f,Ink,10,.258f);
                    m.Armor(-.033f,.156f,0,.393f,.214f,.503f,Steel,.079f,.049f,.023f);
                });
                cannons[i] = Part(towers[i],missiles ? "Rocket pod" : "Heavy turret",Vector3.zero,m =>
                {
                    if(m.Full)BatteryDetail(m,missiles);
                    m.Armor(-.034f,.219f,0,.563f,.31f,.61f,Scarlet,.065f,.055f,.021f,-.058f);
                    m.Armor(-.164f,.368f,0,.204f,.055f,.43f,Ink,.027f,.018f);
                    m.Armor(-.169f,.398f,0,.112f,.022f,.339f,Steel,.018f);
                    m.Armor(.197f,.225f,0,.227f,.283f,.548f,Rubber,.045f,.014f);
                    m.Armor(.073f,.368f,0,.143f,.023f,.439f,0xC33630,.027f);
                    foreach (int s in Signs)
                    {
                        m.Side(.276f*s,.099f,0xCA342B,(-.216f,.126f),(-.166f,.329f),(.081f,.329f),(.203f,.114f));
                        m.Side(.278f*s,.104f,0xFF6642,(.073f,.328f),(.086f,.339f),(.212f,.117f),(.192f,.107f));
                        m.Box(-.041f,.199f,.317f*s,.159f,.067f,.039f,Garnet);
                        m.Box(-.048f,.205f,.338f*s,.089f,.028f,.016f,Lava);
                    }
                    if (missiles)
                    {
                        foreach (int h in Signs)
                            for (int j = -1; j <= 1; j++)
                            {
                                var p = new Vector3(.27f,.224f+h*.075f,j*.16f);
                                m.Rod(p,p+Vector3.right*.075f,.078f,Steel,8);
                                m.Rod(p+Vector3.right*.075f,p+Vector3.right*.083f,.069f,0x8E2417,10);
                                m.Rod(p+Vector3.right*.083f,p+Vector3.right*.09f,.059f,Lava,10);
                                m.Rod(p+Vector3.right*.09f,p+Vector3.right*.099f,.043f,Gold,10);
                            }
                        return;
                    }
                    foreach (int s in Signs)
                    {
                        float z = .143f*s;
                        m.Rod(new(.237f,.224f,z),new(.42f,.234f,z),.117f,Steel,8);
                        m.Rod(new(.411f,.234f,z),new(.498f,.244f,z),.105f,Rubber,8);
                        m.Rod(new(.493f,.241f,z),new(.636f,.253f,z),.089f,0x6B6D7E,8);
                        m.Rod(new(.584f,.248f,z),new(.62f,.252f,z),.098f,Ink,8);
                        m.Barrel(new(.618f,.252f,z),new(.979f,.282f,z),.11f,0x838291,0xFFA423,8);
                    }
                });
            }
            muzzle = cannons[0];
            muzzlePoint = new(.979f,.282f,.143f);
        }
    }
}
