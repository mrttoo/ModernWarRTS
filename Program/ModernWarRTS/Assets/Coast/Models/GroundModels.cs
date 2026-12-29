using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        static void Rank(ModelGeometry m,float x,float y,float z,float size)
        {
            for(int k=0;k<2;k++)
            {
                float a=x+(k-.5f)*size*.8f;
                foreach(int s in Signs)
                    m.Side(z,.008f,Gold,(a-size*.44f,y+s*size*.53f),(a-size*.03f,y+s*size*.53f),
                        (a+size*.45f,y),(a+size*.06f,y));
            }
        }

        const int MedicalGreen=0x00845E;
        void MedicUniform(ModelGeometry m)
        {
            m.Armor(0,.166f,0,.139f,.153f,.158f,paint,.018f);
            m.Armor(0,.114f,0,.144f,.04f,.169f,shade,.014f);
            m.Armor(-.108f,.187f,0,.105f,.151f,.17f,MedicalGreen,.014f);
            m.Box(-.164f,.189f,0,.009f,.093f,.03f,Ice);
            m.Box(-.164f,.189f,0,.009f,.03f,.093f,Ice);
            m.Armor(.01f,.261f,0,.158f,.094f,.156f,Ink,.03f);
            m.Armor(.057f,.27f,0,.107f,.046f,.157f,glass,.019f);
            m.Dome(0,.31f,0,.113f,.081f,.109f,Ice,12,4);
            m.Drum(0,.309f,0,.117f,.028f,paint,12);
            m.Armor(.081f,.31f,0,.102f,.019f,.17f,Ice,.018f);
            m.Drum(0,.383f,0,.077f,.018f,Ice,10);
            m.Box(0,.394f,0,.124f,.009f,.038f,MedicalGreen);
            m.Box(0,.394f,0,.038f,.009f,.124f,MedicalGreen);
            foreach(int s in Signs)
            {
                m.Box(.01f,.347f,s*.102f,.065f,.019f,.01f,MedicalGreen);
                m.Box(.01f,.347f,s*.102f,.019f,.054f,.01f,MedicalGreen);
                if(m.Far)continue;
                m.Box(.07f,.182f,s*.047f,.014f,.111f,.024f,Ice);
                m.Armor(-.11f,.244f,s*.044f,.109f,.042f,.076f,trim,.01f);
                m.Rod(new(-.016f,.266f,s*.073f),new(-.016f,.266f,s*.098f),.032f,Steel,8);
                m.Box(-.11f,.171f,s*.087f,.051f,.073f,.008f,shade);
            }
        }

        void FirstAidKit(ModelGeometry m)
        {
            m.Armor(.139f,-.039f,0,.088f,.119f,.172f,Ice,.013f);
            m.Box(.187f,-.039f,0,.01f,.084f,.027f,MedicalGreen);
            m.Box(.187f,-.039f,0,.01f,.027f,.084f,MedicalGreen);
            m.Box(.139f,.026f,0,.04f,.02f,.077f,Steel);
            foreach(int s in Signs)
            {
                m.Rod(new(0,.002f,s*.073f),new(.025f,-.062f,s*.123f),.039f,paint,7);
                m.Rod(new(.025f,-.062f,s*.123f),new(.121f,-.049f,s*.096f),.03f,trim,7);
                m.Armor(.12f,-.05f,s*.091f,.044f,.044f,.038f,Ink,.009f);
            }
        }

        void RiflemanVest(ModelGeometry m,bool fallen=false)
        {
            m.Armor(0,.167f,0,.11f,.115f,.13f,shade,.02f,-.008f);
            m.Armor(.014f,.19f,0,.111f,.061f,.147f,paint,.021f,.004f);
            if(!fallen)FieldKit(m);
            if(!fallen&&m.Full)InfantryRig(m);
            int pack=enemy?Rubber:0xAC7435;
            m.Armor(-.087f,.18f,0,.084f,.14f,.148f,pack,.017f,.005f);
            m.Armor(-.096f,.225f,0,.081f,.058f,.158f,enemy?Steel:0xD4A159,.013f,.006f);
            m.Armor(-.125f,.172f,0,.026f,.07f,.102f,pack,.009f);
            m.Armor(0,.117f,0,.119f,.034f,.149f,Ink,.013f);
            m.Box(.061f,.121f,0,.012f,.022f,.031f,Gold);
            foreach (int s in Signs)
            {
                for(int i=0;i<2;i++){
                    m.Armor(-.031f+i*.063f,.107f,s*.078f,.056f,.065f,.036f,pack,.006f);
                    m.Armor(-.031f+i*.063f,.124f,s*.081f,.058f,.031f,.039f,enemy?Steel:0xD8AA63,.005f);
                }
                m.Box(.03f,.146f,s*.073f,.014f,.063f,.012f,Ink);
            }

            // Tucked chin and a light-catching visor under the brim.
            m.Armor(.012f,.259f,0,.145f,.09f,.15f,Ink,.031f);
            m.Armor(.056f,.241f,0,.086f,.041f,.118f,enemy ? 0xAE542F : 0xFFD48B,.019f);
            m.Armor(.06f,.272f,0,.107f,.048f,.163f,enemy ? Garnet : 0x0D758E,.024f);
            m.Armor(.069f,.277f,0,.106f,.036f,.163f,glass,.022f);
            m.Box(.122f,.287f,-.02f,.004f,.007f,.076f,enemy ? Ice : 0xCFFFFF);
            if(fallen)m.Dome(.004f,.293f,0,.079f,.057f,.078f,Ink,10,3);
        }

        void RiflemanHelmet(ModelGeometry m)
        {
            int shell = level >= 3 ? trim : paint;
            m.Dome(.002f,.301f,0,.103f,.083f,.097f,shell,12,4);
            m.Drum(.002f,.306f,0,.109f,.028f,enemy?Scarlet:Porcelain,12,.104f);
            m.Armor(.075f,.301f,0,.095f,.019f,.163f,enemy?Scarlet:Porcelain,.016f);
            if(enemy)m.Side(0,.046f,Rubber,(-.102f,.311f),(-.073f,.366f),(-.021f,.386f),
                (.041f,.383f),(.087f,.351f),(.112f,.31f),(.07f,.309f),(-.062f,.309f));
            foreach (int s in Signs)
            {
                m.Armor(-.032f,.269f,s*.083f,.089f,.076f,.03f,shell,.01f);
                m.Armor(-.025f,.264f,s*.098f,.047f,.043f,.014f,shade,.006f);
                m.Box(-.026f,.265f,s*.105f,.022f,.024f,.006f,Steel);
            }
        }

        void RifleBody(ModelGeometry m)
        {
            m.Armor(.135f,.006f,-.029f,.185f,.043f,.044f,Rubber,.007f);
            m.Box(.131f,-.027f,-.029f,.032f,.049f,.03f,Steel);
            m.Box(.143f,.028f,-.029f,.101f,.009f,.033f,Steel);
            m.Rod(new(.104f,.039f,-.029f),new(.156f,.039f,-.029f),.014f,Ink,8);
            m.Rod(new(.154f,.039f,-.029f),new(.16f,.039f,-.029f),.009f,glass,8);
            m.Rod(new(.175f,.007f,-.029f),new(.291f,.007f,-.029f),.011f,Steel,6);
            m.Box(.233f,.02f,-.029f,.009f,.029f,.012f,Ink);
            m.Box(.189f,-.023f,-.029f,.019f,.037f,.024f,Ink);
            for(int k=0;k<4;k++)m.Box(.18f+.012f*k,.03f,-.029f,.006f,.009f,.034f,Alloy);
        }

        void Squad()
        {
            bool medic=kind==Kind.Medic;
            int count = enemy||medic ? 1 : 3;
            soldiers = new Transform[count];
            legs = new Transform[count * 2];
            rifles = new Transform[count];
            torsos = new Transform[count];
            shins = new Transform[count*2];
            boots = new Transform[count*2];
            for (int i = 0; i < count; i++)
            {
                var location = count == 1 ? Vector3.zero : i == 0 ? new Vector3(.17f,0,-.106f) :
                    i == 1 ? new Vector3(-.198f,0,-.176f) : new Vector3(-.036f,0,.19f);
                var person = soldiers[i] = Pivot(body, medic?"Medic":"Rifleman", location);
                var chest = torsos[i] = Pivot(person,"Waist",Vector3.up*.15f);
                Part(chest, "Helmet and vest", new Vector3(0,-.111f,0), m =>
                {
                    if(medic){MedicUniform(m);return;}
                    if(m.Far){MapSoldier(m);return;}
                    RiflemanVest(m);
                    RiflemanHelmet(m);
                });
                foreach (int s in Signs)
                {
                    int leg = 2*i + (s > 0 ? 1 : 0);
                    legs[leg] = Part(person,"Thigh",new Vector3(0,.15f,s*.045f),m =>
                    {
                        if(m.Far)
                        {
                            m.Box(0,-Bone,0,.069f,Bone*2,.071f,shade);
                            m.Box(.014f,-Bone*2,0,.093f,.048f,.072f,Ink);
                            return;
                        }
                        m.Rod(Vector3.zero,Vector3.down*Bone,.037f,enemy ? Steel : shade,10,.034f);
                        m.Drum(0,-.043f,0,.039f,.014f,Ink,8);
                        m.Armor(.024f,-.036f,0,.029f,.035f,.058f,paint,.008f);
                    });
                    shins[leg] = Part(legs[leg],"Shin",Vector3.down*Bone,m =>
                    {
                        if(m.Far)return;
                        m.Rod(Vector3.zero,Vector3.down*Bone,.034f,trim,7,.026f);
                        m.Armor(.023f,0,0,.035f,.047f,.064f,paint,.011f,.004f);
                        m.Armor(.037f,-.003f,0,.019f,.032f,.047f,shade,.006f);
                        m.Drum(0,-.035f,0,.034f,.012f,Ink,8);
                        foreach(int d in Signs)m.Rod(new(.014f,0,d*.03f),new(.014f,0,d*.038f),.011f,Alloy,8);
                    });
                    boots[leg] = Part(shins[leg],"Boot",Vector3.down*Bone,m =>
                    {
                        if(m.Far)return;
                        m.Armor(0,.004f,0,.064f,.046f,.069f,Ink,.011f);
                        m.Armor(.014f,-.014f,0,.092f,.033f,.07f,Rubber,.011f);
                        m.Armor(.041f,-.004f,0,.042f,.024f,.067f,Steel,.009f,.003f);
                        for(int j=0;j<4;j++)m.Box(-.019f+j*.022f,-.025f,0,.013f,.012f,.075f,0x343950);
                    });
                }
                rifles[i] = Part(chest,medic?"First aid kit":"Carbine",new Vector3(0,.083f,0),m =>
                {
                    if(medic){FirstAidKit(m);return;}
                    if(m.Far)
                    {
                        m.Box(.144f,.006f,-.029f,.218f,.048f,.046f,Rubber);
                        m.Rod(new(.185f,.007f,-.029f),new(.302f,.007f,-.029f),.017f,Steel,5);
                        foreach(int side in Signs)
                            m.Rod(new(0,0,.089f*side),new(.149f,-.024f,-.02f),.041f,paint,5,.028f);
                        return;
                    }
                    if(m.Full)CarbineDetail(m);
                    else m.Rod(new(.255f,.007f,-.029f),new(.302f,.007f,-.029f),.014f,Ink,6);
                    foreach (int s in Signs)
                    {
                        Vector3 joint = new(.031f,-.037f,s*.096f);
                        var wrist = new Vector3(.133f+s*.041f,-.012f,-.023f);
                        m.Rod(new(-.008f,.008f,s*.079f),joint,.036f,trim,8,.032f);
                        m.Armor(0,.002f,s*.088f,.082f,.079f,.066f,paint,.015f,.006f);
                        m.Rod(joint,wrist,.03f,trim,7,.025f);
                        m.Rod(Vector3.Lerp(joint,wrist,.66f),wrist,.028f,Ink,6);
                        m.Armor(wrist.x,-.012f,-.023f,.047f,.049f,.053f,Rubber,.009f);
                    }
                    RifleBody(m);
                });
            }
            muzzle = rifles[0];
            muzzlePoint = new Vector3(.302f,.007f,-.029f);
        }

        void TrackedVehicle()
        {
            bool howitzer = Rules.Indirect(kind);
            bool aa = kind == Kind.AA || kind == Kind.Hybrid;
            float pivotX = howitzer ? -.074f : aa ? -.045f : -.023f;
            bool heavy = kind == Kind.Heavy || kind == Kind.Tank && level >= 2;
            suspension = Pivot(body,"Suspension",Vector3.zero);
            wheels = new MeshFilter[2];
            for(int i=0;i<2;i++)
            {
                float sign=i*2-1;
                var t=MeshPart(body,i==0?"Port tracks":"Starboard tracks",new(0,.042f,TrackOffset*sign),TrackFrame(0));
                wheels[i]=t.GetComponent<MeshFilter>();
                // The same geometry serves both sides, with the hubs facing outward.
                if(i==0)t.localScale=new Vector3(1,1,-1);
            }
            Part(suspension, "Armored hull", new(0,.042f,0), m =>
            {
                if(m.Far){MapHull(m,heavy);return;}
                if(m.Full)HullKit(m,heavy);
                if(m.Full)ChassisDetail(m,heavy);
                m.Armor(0,.143f,0,.71f,.143f,.338f,shade,.05f,-.021f);
                m.Armor(.004f,.193f,0,.787f,.128f,.421f,enemy ? Steel : paint,.045f,.022f,.01f,-.029f);
                m.Armor(-.026f,.26f,0,.59f,.034f,.34f,enemy ? Rubber : shade,.06f,.01f);
                m.Drum(pivotX,.276f,0,.206f,.031f,Ink,12,.193f);
                m.Armor(.256f,.266f,0,.084f,.051f,.166f,shade,.016f,.009f,.007f);
                m.Box(.293f,.271f,0,.017f,.029f,.133f,Ink);
                m.Box(.301f,.273f,0,.015f,.019f,.112f,glass);
                m.Side(0,.218f,enemy ? Steel : Azure,(.273f,.241f),(.304f,.263f),(.417f,.137f),(.398f,.1f));
                if (!enemy)
                {
                    // The allied hull carries the rank on the sloping glacis as well as the skirt.
                    foreach (int s in Signs)
                        for (int i = 0; i < 2; ++i)
                        {
                            var tip = new Vector3(.401f-.04f*i,.17f+.045f*i,0);
                            m.Rod(tip,tip+new Vector3(-.035f,.039f,.068f*s),.018f,Gold,5);
                        }
                }
                for (int i = 0; i < 5; i++)
                    m.Box(-.325f + i*.021f,.258f,0,.011f,.016f,.168f,Ink);
                foreach (int s in Signs)
                {
                    float z = s*.192f;
                    m.Armor(-.017f,.134f,z,.698f,.047f,.145f,Ink,.021f,.002f);
                    m.Side(z,.135f,paint,(-.392f,.145f),(-.359f,.235f),(.314f,.235f),(.388f,.152f),(.326f,.124f),(-.343f,.124f));
                    m.Side(z,.142f,trim,(.246f,.132f),(.205f,.242f),(.328f,.242f),(.407f,.156f),(.38f,.132f));
                    m.Side(z,.142f,trim,(-.396f,.151f),(-.361f,.241f),(-.301f,.241f),(-.26f,.131f),(-.379f,.131f));
                    m.Side(z,.146f,enemy ? Garnet : Gold,(-.209f,.128f),(-.255f,.242f),(-.181f,.242f),(-.136f,.128f));
                    m.Armor(.256f,.251f,z,.142f,.028f,.141f,trim,.013f,.006f,.004f);
                    m.Armor(.385f,.178f,z,.04f,.043f,.098f,Steel,.008f);
                    m.Box(.407f,.182f,z,.013f,.033f,.083f,enemy ? 0xFFAB12 : 0x109BAA);
                    foreach(int t in Signs)m.Box(.415f,.183f,z+.019f*t,.007f,.025f,.031f,enemy?Gold:0x86FFFF);
                    m.Box(.292f,.266f,z,.027f,.009f,.058f,enemy ? Scarlet : Cream);
                    if (heavy)
                    {
                        m.Armor(-.294f,.249f,z,.12f,.052f,.144f,trim,.019f,.012f);
                        m.Armor(-.238f,.192f,.241f*s,.149f,.132f,.084f,trim,.016f,.013f,.009f);
                        m.Armor(-.082f,.19f,.241f*s,.154f,.131f,.084f,trim,.016f,.012f,.008f);
                        m.Box(-.245f,.203f,.284f*s,.059f,.01f,.005f,Cream);
                    }
                    for(int band=0;band<3;band++)
                    {
                        float a=-.33f+band*.223f;
                        m.Side(.263f*s,.027f,enemy?Scarlet:Porcelain,
                            (a,.123f),(a+.029f,.232f),(a+.2f,.232f),(a+.217f,.123f));
                    }
                    if (level == 4) m.Armor(.006f,.245f,s*.189f,.4f,.024f,.056f,Gold);
                }
                if (!aa)
                {
                    m.Drum(-.313f,.283f,.121f,.039f,.087f,Ink,8);
                    m.Drum(-.313f,.427f,.121f,.012f,.235f,Steel,6,.006f);
                    m.Drum(-.313f,.551f,.121f,.009f,.019f,Gold,6);
                }
            });
            if(kind==Kind.Repair){RecoveryRig();return;}
            turret = Pivot(suspension,"Traverse",new Vector3(pivotX,.314f,0));
            if (kind == Kind.Destroyer || kind == Kind.Raider) DeltaGun();
            else if (kind == Kind.Rocket || kind == Kind.Mortar) PodBattery();
            else if (aa) AntiAir();
            else if (howitzer) Howitzer();
            else MainGun();
            if (kind == Kind.Heavy || kind == Kind.Hybrid) ReinforcedMount();
            muzzle = slides==null?gun:slides[0];
        }

        // A short service cab and folded yellow recovery boom replace the gun mount.
        void RecoveryRig()
        {
            Part(suspension,"Recovery crane",Vector3.zero,m=>
            {
                const int mint=0x42EEAD;
                m.Armor(.136f,.38f,0,.329f,.166f,.403f,paint,.035f,.019f);
                m.Armor(.154f,.43f,0,.312f,.095f,.399f,Ink,.031f,.022f);
                m.Armor(.153f,.437f,0,.316f,.066f,.406f,glass,.031f,.022f);
                m.Armor(.135f,.498f,0,.327f,.044f,.426f,trim,.032f);
                m.Box(.13f,.524f,0,.202f,.015f,.061f,0x07815B);
                m.Box(.13f,.524f,0,.062f,.015f,.22f,0x07815B);
                m.Drum(-.154f,.342f,0,.151f,.077f,Steel,10);
                m.Drum(-.154f,.392f,0,.127f,.042f,Gold,10);
                m.Side(0,.099f,Gold,(-.22f,.4f),(-.111f,.4f),(-.225f,.66f),(-.31f,.64f));
                m.Side(0,.108f,Gold,(-.244f,.667f),(-.267f,.577f),(-.509f,.525f),(-.527f,.585f));
                m.Rod(new(-.504f,.548f,0),new(-.504f,.378f,0),.013f,Ink,6);
                m.Rod(new(-.504f,.38f,0),new(-.474f,.356f,0),.021f,Gold,6);
                m.Rod(new(-.474f,.356f,0),new(-.45f,.391f,0),.017f,Gold,6);
                foreach(int s in Signs)
                {
                    m.Armor(-.185f,.351f,.189f*s,.292f,.139f,.112f,shade,.016f);
                    m.Box(-.185f,.351f,.248f*s,.106f,.029f,.009f,mint);
                    m.Box(-.185f,.351f,.248f*s,.032f,.101f,.01f,mint);
                    m.Box(.13f,.434f,s*.206f,.021f,.096f,.012f,paint);
                    if(m.Far)continue;
                    m.Drum(.006f,.542f,.164f*s,.032f,.054f,Lava,8,.025f);
                    m.Rod(new(-.26f,.618f,0),new(-.26f,.618f,.067f*s),.032f,Steel,8);
                    m.Rod(new(-.075f,.4f,.059f*s),new(-.223f,.593f,.059f*s),.018f,Alloy,6);
                    for(int i=0;i<3;i++)m.Box(-.44f+i*.039f,.576f+i*.011f,.056f*s,.018f,.057f,.007f,Ink);
                }
            });
        }

        void PodBattery()
        {
            bool rockets=kind==Kind.Rocket;
            Part(turret,"Launch cradle",Vector3.zero,m=>{
                m.Armor(0,.06f,0,.39f,.14f,.37f,shade,.06f);
                foreach(int s in Signs)
                {
                    m.Armor(0,.137f,.17f*s,.18f,.19f,.047f,paint,.016f);
                    m.Box(.025f,.155f,.197f*s,.085f,.035f,.01f,rockets?Gold:Lava);
                    m.Rod(new(0,.151f,.19f*s),new(0,.151f,.213f*s),.067f,Steel,12);
                    m.Ring(new(0,.151f,.21f*s),new(0,.151f,.221f*s),.063f,.041f,trim);
                    m.Rod(new(0,.151f,.212f*s),new(0,.151f,.225f*s),.03f,shade,6);
                }
            });
            var axis=new Vector3(1,.89f,0).normalized;
            var top=new Vector3(-axis.y,axis.x,0);
            var center=new Vector3(0,.26f,0);
            gun=Part(turret,"Launch tubes",Vector3.zero,m=>{
                if(m.Full)PodDetail(m,axis,center,rockets);
                if(rockets)
                {
                    for(int z=-2;z<=2;z++)
                    for(int j=-1;j<=1;j++)
                    {
                        var p=center+Vector3.forward*z*.088f+top*j*.085f;
                        m.Rod(p-axis*.23f,p+axis*.30f,.06f,j==1?Sky:Azure,4);
                        m.Rod(p+axis*.21f,p+axis*.25f,.061f,level>=2?Gold:Porcelain,4);
                        m.Rod(p+axis*.30f,p+axis*.31f,.038f,Ink,8);
                        m.Rod(p+axis*.311f,p+axis*.326f,.022f,Lava,6,.009f);
                    }
                }
                else
                {
                    m.Drum(-.16f,.16f,0,.103f,.135f,Scarlet,8);
                    m.Rod(center-axis*.21f,center+axis*.32f,.119f,Steel,10);
                    m.Rod(center,center+axis*.11f,.121f,Scarlet,10);
                    m.Barrel(center+axis*.27f,center+axis*.42f,.138f,Rubber,Gold,10);
                }
            });
            muzzlePoint=center+axis*(rockets?.326f:.42f);
        }

        void ReinforcedMount()
        {
            bool hybrid=kind==Kind.Hybrid;
            Part(turret,"Side pods",Vector3.zero,m=>{
                foreach(int s in Signs)
                {
                    float z=s*.224f;
                    m.Armor(-.095f,.171f,z,.36f,.19f,.113f,hybrid?Porcelain:Scarlet,.03f,.022f);
                    m.Box(-.092f,.18f,z+.06f*s,.213f,.063f,.01f,hybrid?Azure:Ink);
                    if(hybrid)
                    {
                        for(int j=-2;j<=2;j++)
                        {
                            float x=-.093f+j*.042f;
                            m.Box(x,.181f,z+s*.067f,.027f,.047f,.011f,shade);
                            m.Box(x,.184f,z+s*.074f,.019f,.029f,.007f,Cyan);
                            m.Box(x,.267f,z,.021f,.019f,.067f,Steel);
                        }
                        for(int i=0;i<3;i++)
                        {
                            var a=new Vector3(.073f,.128f+i*.048f,z);
                            m.Rod(a,a+Vector3.right*.024f,.024f,Ink,6);
                            m.Rod(a+Vector3.right*.023f,a+Vector3.right*.039f,.016f,Gold,6,.004f);
                        }
                    }
                    else m.Box(-.09f,.18f,z+.07f*s,.146f,.024f,.013f,Lava);
                }
                if(!hybrid)m.Armor(-.08f,.277f,0,.28f,.078f,.276f,Scarlet,.035f);
            });
            if(!hybrid)
            {
                Part(gun,"Siege cannon",Vector3.zero,m=>{
                    m.Rod(new(.18f,.094f,0),new(.559f,.094f,0),.088f,Garnet,12);
                    m.Ring(new(.497f,.094f,0),new(.555f,.094f,0),.102f,.083f,Alloy,24);
                    m.Ring(new(.405f,.094f,0),new(.457f,.094f,0),.094f,.082f,Steel,24);
                    m.Barrel(new(.54f,.094f,0),new(.82f,.094f,0),.097f,Steel,Scarlet,8);
                });
                muzzlePoint=new Vector3(.82f,.094f,0);
            }
        }

        void MainGun()
        {
            Part(turret,"Mantlet",Vector3.zero,m =>
            {
                if(!m.Far)TankKit(m);
                if(m.Full)TurretDetail(m);
                else if(!m.Far)
                {
                    m.Armor(-.114f,.314f,0,.109f,.078f,.092f,trim,.012f);
                    m.Rod(new(-.15f,.365f,0),new(.157f,.365f,0),.019f,Steel,6);
                }
                m.Armor(0,.045f,0,.464f,.076f,.374f,enemy ? Rubber : shade,.083f,-.004f);
                m.Armor(-.008f,.097f,0,.492f,.143f,.386f,enemy ? 0x3C3C47 : paint,.078f,.044f,.012f,-.01f);
                foreach (int s in Signs)
                {
                    m.Side(s*.16f,.062f,enemy ? Scarlet : trim,(.004f,.037f),(-.056f,.155f),(.082f,.155f),(.147f,.037f));
                    m.Box(-.105f,.104f,.174f*s,.056f,.012f,.011f,enemy ? Rubber : shade);
                    if (!enemy)
                    {
                        m.Armor(-.025f,.096f,s*.177f,.28f,.122f,.051f,Azure,.012f,.003f);
                        Rank(m,-.026f,.096f,.204f*s,.081f);
                    }
                    if (level >= 2) m.Side(s*.162f,.068f,Gold,(-.021f,.038f),(-.081f,.153f),(-.063f,.153f),(-.003f,.038f));
                }
                if (level == 1)
                {
                    m.Drum(-.061f,.181f,0,.1f,.03f,Rubber,10);
                    m.Armor(-.058f,.227f,0,.145f,.086f,.133f,enemy?Steel:Porcelain,.022f,.009f);
                    m.Armor(.014f,.227f,0,.029f,.071f,.111f,Ink,.01f);
                    m.Box(.03f,.227f,0,.009f,.04f,.068f,glass);
                }
                else
                {
                    m.Armor(-.045f,.205f,0,.218f,.089f,.245f,Azure,.039f,.02f,.009f);
                    m.Armor(-.076f,.259f,0,.101f,.025f,.114f,shade,.013f);
                    m.Box(.055f,.207f,0,.02f,.069f,.18f,Ink);
                    m.Box(.068f,.208f,0,.011f,.048f,.15f,Cyan);
                    foreach (int s in Signs)
                    {
                        m.Armor(-.15f,.109f,s*.161f,.145f,.108f,.096f,trim,.017f,.009f);
                        m.Box(-.134f,.11f,.208f*s,.052f,.017f,.009f,Cream);
                        m.Armor(-.075f,.195f,.111f*s,.117f,.049f,.04f,trim,.007f);
                    }
                }
                m.Armor(.193f,.1f,0,.14f,.145f,.172f,level>=2 ? trim : enemy ? Steel : shade,.028f,.016f,.008f,-.018f);
            });
            gun = Part(turret,"Cannon",Vector3.zero,m =>
            {
                if(m.Full)CannonDetail(m,kind==Kind.Heavy);
                if(kind==Kind.Heavy)return;
                m.Rod(new(.21f,.094f,0),new(.354f,.094f,0),.061f,enemy ? Steel : Azure,12,.048f);
                m.Rod(new(.33f,.094f,0),new(.369f,.094f,0),.049f,Alloy,12);
                m.Rod(new(.365f,.094f,0),new(.594f,.094f,0),.042f,enemy?Rubber:Indigo,12,.039f);
                m.Rod(new(.456f,.094f,0),new(.558f,.094f,0),.048f,enemy?Scarlet:Porcelain,12);
                m.Barrel(new(.575f,.094f,0),new(.724f,.094f,0),enemy?.066f:.049f,enemy?Steel:Azure,enemy?Alloy:Gold,enemy?8:12);
            });
            muzzlePoint = new Vector3(.724f,.094f,0);
        }

        void Howitzer()
        {
            stabilizers = Part(body,"Outriggers",Vector3.zero,m =>
            {
                foreach (int s in Signs)
                    foreach (int d in Signs)
                    {
                        Vector3 knee = new(.307f*s,.184f,.246f*d);
                        Vector3 foot = new(.39f*s,.039f,.371f*d);
                        m.Rod(new(.263f*s,.22f,.194f*d),knee,.049f,trim,6);
                        m.Rod(knee,foot,.03f,Alloy,6);
                        m.Rod(knee,Vector3.Lerp(knee,foot,.4f),.044f,trim,6);
                        m.Drum(foot.x,.058f,foot.z,.043f,.025f,Steel,8);
                        m.Armor(foot.x,.029f,foot.z,.119f,.051f,.099f,Gold,.017f,.008f);
                    }
            });
            Part(turret,"Cradle",Vector3.zero,m =>
            {
                if(!m.Far)Commander(m,-.089f,.247f,0,false);
                foreach(int side in Signs)
                {
                    m.Armor(-.224f,.138f,.112f*side,.108f,.182f,.149f,shade,.017f);
                    for(int k=0;k<2;k++)
                    {
                        float z=(.079f+k*.067f)*side;
                        m.Drum(-.225f,.229f,z,.03f,.077f,Steel,10);
                        m.Drum(-.225f,.272f,z,.031f,.019f,Gold,10);
                    }
                }
                m.Armor(-.012f,.06f,0,.439f,.119f,.412f,paint,.058f,.021f);
                m.Armor(-.012f,.136f,0,.337f,.156f,.359f,paint,.044f,.027f,.011f,-.032f);
                m.Armor(-.063f,.217f,0,.142f,.03f,.164f,trim,.025f);
                m.Armor(-.08f,.239f,0,.08f,.017f,.111f,light,.012f);
                m.Drum(-.186f,.195f,.093f,.027f,.054f,Ink,8);
                m.Drum(-.186f,.325f,.093f,.009f,.228f,Steel,6,.005f);
                foreach (int s in Signs)
                {
                    m.Side(.171f*s,.084f,trim,(-.197f,.021f),(-.157f,.181f),(-.011f,.181f),(.034f,.021f));
                    m.Armor(-.087f,.105f,.214f*s,.188f,.136f,.023f,Azure,.01f);
                    Rank(m,-.091f,.105f,.227f*s,.079f);
                    m.Rod(new(.079f,.11f,.124f*s),new(.079f,.11f,.194f*s),.062f,shade,8);
                    m.Rod(new(.079f,.11f,.194f*s),new(.079f,.11f,.203f*s),.04f,Alloy,8);
                    m.Rod(new(.079f,.11f,.203f*s),new(.079f,.11f,.208f*s),.022f,Steel,6);
                }
            });
            gun = Part(turret,"Siege gun",Vector3.zero,m =>
            {
                if(m.Full)RecoilSystem(m,new(.096f,.139f,0),new(.324f,.346f,0),.099f,.029f);
                for(int j=0;j<4;j++)
                {
                    var p=new Vector3(.479f,.481f,0)+new Vector3(.019f,.017f,0)*j;
                    m.Ring(p,p+new Vector3(.011f,.01f,0),.057f,.044f,Steel,24);
                }
                m.Rod(new(.052f,.103f,0),new(.22f,.252f,0),.099f,Ink,10,.084f);
                m.Rod(new(.168f,.206f,0),new(.305f,.327f,0),.068f,paint,10,.055f);
                m.Rod(new(.291f,.315f,0),new(.51f,.508f,0),.052f,Porcelain,10,.044f);
                m.Rod(new(.462f,.466f,0),new(.593f,.581f,0),.05f,paint,10);
                m.Rod(new(.354f,.368f,0),new(.434f,.442f,0),.054f,Azure,10);
                m.Barrel(new(.551f,.546f,0),new(.695f,.675f,0),.073f,Steel,Alloy,8);
                foreach (int s in Signs)
                    for (int i = 0; i < 2; i++)
                    {
                        float x = .582f+.046f*i, y = .574f+.041f*i;
                        m.Side(.061f*s,.011f,Rubber,(x-.018f,y+.012f),(x+.008f,y-.019f),(x+.027f,y-.003f),(x+.002f,y+.028f));
                    }
            });
            muzzlePoint = new Vector3(.695f,.675f,0);
        }

        void AntiAir()
        {
            Part(turret,"Air search",Vector3.zero,m =>
            {
                m.Armor(0,.069f,0,.29f,.151f,.294f,paint,.048f,.024f);
                m.Drum(-.118f,.193f,0,.046f,.118f,Ink,8);
                m.Rod(new(.038f,.116f,-.2f),new(.038f,.116f,.2f),.088f,Steel,10);
            });
            radar = Part(turret,"Search array",new Vector3(-.118f,.334f,0),m =>
            {
                if(m.Full)SensorPanel(m);
                m.Drum(0,-.108f,0,.037f,.146f,Steel,8);
                m.Armor(0,0,0,.078f,.193f,.416f,trim,.022f);
                m.Box(.04f,0,0,.012f,.165f,.38f,Ink);
                for(int i=-2;i<=2;i++)for(int j=-1;j<=1;j++)
                    m.Box(.051f,j*.052f,i*.073f,.015f,.046f,.066f,j==0?Cyan:0x008FA1);
            });
            // Independent slides allow the second breech to recoil after the first.
            gun=Pivot(turret,"Twin autocannons",Vector3.zero);
            slides=new Transform[2];
            foreach(int s in Signs)
            {
                slides[s<0?0:1]=Part(gun,s<0?"Left slide":"Right slide",Vector3.zero,m=>
                {
                    float z=.159f*s;
                    if(m.Full)RecoilSystem(m,new(.158f,.17f,z),new(.351f,.277f,z),.053f,.015f);
                    for(int j=0;j<4;j++)
                    {
                        var p=new Vector3(.344f,.272f,z)+new Vector3(.026f,.014f,0)*j;
                        m.Ring(p,p+new Vector3(.013f,.007f,0),.032f,.022f,Alloy);
                    }
                    m.Pipe(.016f,Steel,new(-.13f,.059f,z),new(-.203f,.058f,z),new(-.225f,.122f,z),new(-.146f,.14f,z));
                    m.Armor(0,.089f,z,.334f,.163f,.152f,Porcelain,.042f,.011f);
                    m.Armor(-.024f,.087f,s*.231f,.208f,.133f,.034f,paint,.016f);
                    Rank(m,-.024f,.086f,s*.251f,.082f);
                    m.Rod(new(.078f,.126f,z),new(.261f,.225f,z),.062f,Indigo,8,.052f);
                    m.Rod(new(.198f,.193f,z),new(.273f,.235f,z),.057f,Porcelain,8);
                    m.Rod(new(.27f,.232f,z),new(.529f,.37f,z),.024f,Steel);
                    m.Barrel(new(.454f,.33f,z),new(.555f,.384f,z),.041f,Steel,Alloy,8);
                });
            }
            muzzlePoint=new Vector3(.555f,.384f,-.159f);
        }
    }
}
