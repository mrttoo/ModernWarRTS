using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        static readonly Vector3 JetGunTip=new(.59f,-.017f,-.115f);
        internal Vector3 AutocannonTip=>kind==Kind.Fighter?body.TransformPoint(JetGunTip):Muzzle;

        internal void AimChinGun(Vector3 target,bool locked)
        {
            var line=muzzle.parent.InverseTransformDirection(target-muzzle.position);
            float pitch=locked?Mathf.Atan2(line.y,Mathf.Max(.01f,line.x))*Mathf.Rad2Deg:-6;
            muzzle.localRotation=Quaternion.Euler(0,0,Mathf.Clamp(pitch,-72,10));
        }

        void Fighter()
        {
            Part(body,"Falcon",Vector3.zero,m =>
            {
                if(!m.Far)JetKit(m);
                if(m.Full)FalconDetail(m);
                m.Loft(shade,(-.527f,-.007f,.134f,.153f),(-.215f,.008f,.173f,.183f),(.187f,-.012f,.1f,.128f));
                // Broad wing roots, twin engines and swept ivory tips remain readable at thumbnail size.
                foreach (int s in Signs)
                {
                    m.Plan(0,.044f,Porcelain,(-.421f,.118f*s),(-.471f,.566f*s),(-.307f,.566f*s),(.312f,.111f*s));
                    m.Plan(.018f,.038f,paint,(-.413f,.11f*s),(-.448f,.547f*s),(-.349f,.547f*s),(.24f,.107f*s));
                    m.Plan(.041f,.01f,Gold,(-.354f,.55f*s),(-.303f,.55f*s),(.193f,.174f*s),(.139f,.174f*s));
                    m.Plan(.047f,.015f,Porcelain,(-.463f,.561f*s),(-.304f,.561f*s),(-.008f,.345f*s),(-.432f,.432f*s));
                    m.Plan(.051f,.012f,Azure,(-.301f,.155f*s),(-.142f,.296f*s),(.096f,.147f*s));
                    m.Plan(.062f,.014f,Porcelain,(-.112f,.174f*s),(-.036f,.241f*s),(.182f,.14f*s),(.109f,.119f*s));
                    m.Plan(.005f,.037f,paint,(-.557f,.098f*s),(-.598f,.333f*s),(-.478f,.333f*s),(-.224f,.1f*s));
                    m.Armor(-.375f,.038f,s*.563f,.209f,.041f,.036f,trim,.011f);
                    m.Box(-.381f,.063f,s*.564f,.13f,.014f,.044f,Steel);
                    m.Box(-.281f,.047f,s*.564f,.029f,.022f,.037f,s < 0 ? Scarlet : Cyan);
                    m.Armor(-.188f,.071f,s*.113f,.569f,.061f,.113f,paint,.025f,.009f);
                    m.Armor(-.049f,.102f,s*.122f,.177f,.029f,.084f,trim,.013f);
                    m.Armor(-.297f,.105f,s*.107f,.185f,.018f,.043f,light,.008f);
                    for (int i=0; i<3; i++)
                        m.Box(-.186f+i*.024f,.115f,.12f*s,.012f,.007f,.058f,Ink);
                    m.Side(.124f*s,.033f,Porcelain,(-.492f,.074f),(-.544f,.277f),(-.451f,.277f),(-.232f,.074f));
                    m.Side(.124f*s,.037f,paint,(-.474f,.088f),(-.519f,.251f),(-.476f,.251f),(-.303f,.088f));
                    for(int b=0;b<2;b++)
                    {
                        float y=.16f+b*.05f;
                        m.Side(.124f*s,.041f,Gold,(-.494f,y),(-.501f,y+.027f),(-.41f,y+.027f),(-.39f,y));
                    }
                    m.Box(-.487f,.273f,.124f*s,.116f,.021f,.046f,Porcelain);
                    m.Rod(new(-.449f,0,s*.113f),new(-.585f,0,s*.113f),.087f,Steel,10,.067f);
                    m.Rod(new(-.49f,0,s*.113f),new(-.516f,0,s*.113f),.088f,Alloy,12,.083f);
                    m.Rod(new(-.561f,0,s*.113f),new(-.588f,0,s*.113f),.073f,Ink,10);
                    m.Rod(new(-.591f,0,s*.113f),new(-.597f,0,s*.113f),.052f,Cyan,10);
                    float rack = .282f*s;
                    m.Rod(new(-.258f,-.05f,rack),new(.072f,-.05f,rack),.034f,Ink,6);
                    m.Rod(new(.069f,-.05f,rack),new(.144f,-.05f,rack),.035f,Gold,6,.004f);
                }
                m.Loft(trim,(-.489f,.019f,.109f,.158f),(-.176f,.039f,.185f,.26f),(.254f,.026f,.179f,.248f),
                    (.467f,.018f,.116f,.153f),(.624f,.01f,.02f,.02f));
                m.Loft(Porcelain,(.442f,.018f,.13f,.178f),(.712f,.008f,.009f,.014f));
                foreach(int s in Signs)m.Rod(new(-.44f,.105f,s*.082f),new(.165f,.124f,s*.133f),.009f,Gold,5);
                m.Loft(Ink,(-.016f,.098f,.075f,.174f),(.117f,.123f,.128f,.196f),(.315f,.093f,.064f,.155f),(.38f,.069f,.034f,.11f));
                m.Loft(0x06C8D6,(.007f,.117f,.051f,.144f),(.118f,.141f,.114f,.195f),(.304f,.114f,.065f,.142f),(.357f,.083f,.026f,.126f));
                m.Armor(.093f,.158f,0,.022f,.084f,.195f,shade,.009f);
                m.Rod(new(.136f,.196f,-.036f),new(.281f,.153f,-.029f),.007f,0xCBFFFF,6);
                m.Rod(new(.173f,.189f,-.02f),new(.214f,.177f,-.019f),.006f,Ice,6);
                m.Box(.459f,.084f,0,.014f,.017f,.086f,Alloy);
                for (int i = 1; i < level; i++) m.Box(-.086f - i*.049f,.137f,0,.026f,.012f,.103f,Gold);
            });
            Part(body,"Nose cannon",Vector3.zero,m=>{
                m.Rod(new(.248f,.012f,-.107f),new(.442f,-.005f,-.112f),.032f,Steel,7,.023f);
                m.Rod(new(.42f,-.004f,-.112f),JetGunTip,.017f,Rubber,7);
                m.Ring(JetGunTip-Vector3.right*.039f,JetGunTip,.021f,.013f,Alloy);
            });
            jet = Part(body,"Afterburners",new Vector3(-.594f,0,0),m =>
            {
                foreach (int s in Signs)
                {
                    m.Rod(new(0,0,s*.113f),new(-.174f,0,s*.113f),.047f,Cyan,8,.001f);
                    m.Rod(new(0,0,s*.113f),new(-.079f,0,s*.113f),.053f,Ice,8,.032f);
                }
            });
            muzzlePoint = new(.372f,-.054f,-.087f);
        }

        void Helicopter()
        {
            Part(body,"Gunship",Vector3.zero,m =>
            {
                if(!m.Far)RotorKit(m);
                if(m.Full)GunshipDetail(m);
                m.Loft(trim,(-.24f,.039f,.145f,.193f),(-.098f,.014f,.256f,.252f),(.244f,-.003f,.22f,.249f),
                    (.451f,-.054f,.114f,.171f),(.503f,-.057f,.092f,.096f));
                m.Loft(shade,(-.186f,-.072f,.109f,.176f),(.239f,-.086f,.118f,.213f),(.475f,-.079f,.092f,.118f));
                m.Loft(Ink,(.07f,.05f,.132f,.271f),(.208f,.06f,.153f,.252f),(.405f,-.003f,.14f,.208f),(.45f,-.053f,.056f,.155f));
                m.Loft(glass,(.106f,.067f,.101f,.275f),(.204f,.073f,.145f,.254f),(.396f,.006f,.118f,.215f),(.428f,-.034f,.053f,.18f));
                m.Armor(.209f,.059f,0,.024f,.168f,.264f,Ink,.006f);
                m.Armor(.112f,.125f,0,.203f,.049f,.224f,trim,.02f,.009f);
                m.Rod(new(.21f,.148f,0),new(.434f,.01f,0),.013f,paint,5);
                m.Loft(paint,(-.619f,.094f,.074f,.055f),(-.478f,.077f,.085f,.079f),(-.145f,.052f,.137f,.155f));
                m.Side(0,.044f,paint,(-.646f,-.011f),(-.717f,.241f),(-.645f,.241f),(-.509f,.062f),(-.568f,-.011f));
                m.Side(0,.043f,trim,(-.646f,.081f),(-.694f,-.057f),(-.632f,-.057f),(-.546f,.08f));
                m.Box(-.674f,.238f,0,.087f,.024f,.056f,trim);
                m.Armor(-.554f,.081f,0,.11f,.029f,.343f,trim,.02f);
                for (int i = 0; i < level; i++) m.Box(-.33f - i*.038f,.065f,0,.024f,.105f,.109f,enemy ? Steel : Gold);
                m.Drum(-.027f,.153f,0,.09f,.078f,shade,8,.059f);
                m.Drum(-.027f,.212f,0,.033f,.094f,Steel,8);
                m.Drum(-.027f,.28f,0,.064f,.047f,Ink,8,.053f);
                foreach (int s in Signs)
                {
                    m.Rod(new(-.248f,.083f,.095f*s),new(.06f,.083f,.095f*s),.068f,paint,8,.071f);
                    m.Rod(new(-.27f,.083f,.095f*s),new(-.234f,.083f,.095f*s),.056f,Ink,8);
                    m.Armor(-.01f,-.042f,.191f*s,.145f,.038f,.192f,paint,.019f);
                    m.Armor(.019f,-.091f,.254f*s,.248f,.121f,.114f,Rubber,.015f);
                    m.Armor(-.01f,-.063f,.26f*s,.167f,.092f,.116f,Steel,.014f);
                    m.Side(.141f*s,.018f,paint,(-.122f,-.047f),(-.045f,.065f),(.064f,.066f),(.124f,-.05f));
                    for(int j=0;j<2;j++){
                        float a=-.102f+j*.059f;
                        m.Side(s*.158f,.009f,enemy?Scarlet:Gold,(a,-.042f),(a+.047f,.08f),(a+.081f,.08f),(a+.035f,-.042f));
                    }
                    m.Rod(new(.226f,.134f,.062f*s),new(.353f,.072f,.046f*s),.006f,enemy ? Gold : Ice,6);
                    foreach(int h in Signs)
                        for(int j=0;j<3;j++)
                        {
                            Vector3 p = new(.094f-j*.066f,-.088f+h*.026f,.314f*s);
                            m.Rod(p,p+new Vector3(0,0,.012f*s),.021f,Ink,8);
                            m.Rod(p+new Vector3(0,0,.012f*s),p+new Vector3(0,0,.017f*s),.013f,Gold,8);
                        }
                    m.Box(.143f,-.09f,.254f*s,.018f,.118f,.113f,Rubber);
                    foreach (int h in Signs)
                        foreach (int k in Signs)
                        {
                            Vector3 start = new(.146f,-.091f+.026f*h,.254f*s+.025f*k);
                            m.Rod(start,start+Vector3.right*.072f,.024f,enemy?Steel:Porcelain,8);
                            m.Rod(start+Vector3.right*.072f,start+Vector3.right*.108f,.024f,enemy?Scarlet:Gold,8,.008f);
                        }
                    m.Rod(new(-.09f,-.098f,.06f*s),new(-.09f,-.176f,.108f*s),.014f,Steel,6);
                    m.Rod(new(.204f,-.1f,.06f*s),new(.204f,-.176f,.108f*s),.014f,Steel,6);
                    m.Rod(new(-.184f,-.18f,.108f*s),new(.283f,-.18f,.108f*s),.014f,Ink,6);
                    m.Rod(new(.283f,-.18f,.108f*s),new(.335f,-.163f,.108f*s),.014f,Ink,6);
                }
                m.Drum(.315f,-.134f,0,.052f,.052f,Steel,8);
            });
            muzzle=Part(body,"Chin cannon",new Vector3(.315f,-.146f,0),m=>{
                m.Rod(Vector3.zero,new(.196f,0,0),.016f,Rubber,6);
                m.Ring(new(.146f,0,0),new(.196f,0,0),.023f,.016f,Steel);
            });
            muzzle.localRotation=Quaternion.Euler(0,0,-6);
            rotor = Part(body,"Main rotor",new Vector3(-.027f,.251f,0),m =>
            {
                if(m.Full)RotorHead(m);
                foreach (int s in Signs)
                {
                    m.Plan(0,.014f,Steel,(0,-.018f),(.676f*s,-.061f),(.676f*s,.035f),(0,.018f));
                    m.Plan(0,.014f,Steel,(-.018f,0),(-.061f,.676f*s),(.035f,.676f*s),(.018f,0));
                    m.Box(.655f*s,.002f,-.014f,.055f,.017f,.095f,enemy?Scarlet:Gold);
                    m.Box(-.014f,.002f,.655f*s,.095f,.017f,.055f,enemy?Scarlet:Gold);
                    m.Box(.116f*s,0,0,.134f,.034f,.059f,Rubber);
                    m.Box(0,0,.116f*s,.059f,.034f,.134f,Rubber);
                }
                m.Drum(0,0,0,.085f,.025f,Ink,8);
            });
            tail = Part(body,"Tail rotor",new Vector3(-.654f,.154f,.042f),m =>
            {
                m.Box(0,0,0,.036f,.245f,.017f,Steel);
                m.Box(0,0,0,.245f,.036f,.017f,Steel);
                m.Rod(new(0,0,-.024f),new(0,0,.022f),.037f,Ink,6);
            });
            muzzlePoint = new(.196f,0,0);
        }
    }
}
