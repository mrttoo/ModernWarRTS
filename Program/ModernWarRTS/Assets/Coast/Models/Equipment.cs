using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    // Built into the existing moving parts. No extra renderers per vehicle.
    public sealed partial class UnitModel
    {
        void FieldKit(ModelGeometry m)
        {
            // Helmet rail, torch, chin microphone and a strapped field radio.
            m.Armor(.088f,.339f,0,.037f,.042f,.064f,shade,.007f);
            m.Box(.109f,.34f,0,.009f,.016f,.039f,glass);
            m.Rod(new(-.02f,.252f,-.107f),new(.079f,.225f,-.084f),.005f,Ink,6);
            m.Armor(.08f,.226f,-.083f,.028f,.016f,.018f,Rubber,.004f);
            m.Armor(-.105f,.245f,.053f,.048f,.049f,.041f,Ink,.006f);
            m.Rod(new(-.102f,.267f,.054f),new(-.134f,.409f,.055f),.005f,Steel,6,.003f);
            m.Drum(-.134f,.408f,.055f,.005f,.012f,Gold,6);
            foreach(int s in Signs)
            {
                m.Rod(new(-.065f,.338f,.062f*s),new(.049f,.345f,.075f*s),.009f,shade,5);
                m.Box(-.137f,.186f,.047f*s,.012f,.123f,.017f,Ink);
                m.Box(-.143f,.2f,.047f*s,.009f,.019f,.019f,Alloy);
                m.Box(-.102f,.256f,.043f*s,.06f,.01f,.017f,Ink);
            }
        }

        void HullKit(ModelGeometry m,bool heavy)
        {
            // Segmented skirts with hinges and sunken locking pins.
            foreach(int s in Signs)
            {
                for(int i=0;i<3;i++)
                {
                    float x=-.224f+.223f*i;
                    float z=(heavy&&i<2?.288f:.279f)*s;
                    m.Box(x,.213f,z,.157f,.015f,.013f,shade);
                    foreach(int d in Signs)
                    {
                        float a=x+.068f*d;
                        m.Rod(new(a,.214f,z),new(a,.214f,z+.012f*s),.011f,Alloy,6);
                        m.Box(a,.146f,z,.023f,.016f,.009f,Steel);
                    }
                }
                m.Armor(-.373f,.19f,.143f*s,.053f,.094f,.091f,Ink,.008f);
                m.Box(-.402f,.21f,.143f*s,.011f,.027f,.068f,0xFA4318);
                m.Rod(new(-.313f,.132f,.115f*s),new(-.403f,.142f,.115f*s),.037f,Steel,10);
                m.Barrel(new(-.387f,.143f,.115f*s),new(-.425f,.146f,.115f*s),.03f,Ink,Alloy,8);
                m.Rod(new(.354f,.157f,.092f*s),new(.419f,.129f,.092f*s),.015f,Steel,7);
                m.Rod(new(.419f,.129f,.092f*s),new(.394f,.109f,.056f*s),.013f,Alloy,7);
                m.Box(-.313f,.272f,.082f*s,.108f,.014f,.012f,Alloy);
            }
            m.Box(-.381f,.196f,0,.022f,.081f,.17f,Ink);
            for(int j=-1;j<=1;j++)m.Box(-.397f,.196f+.022f*j,0,.015f,.009f,.142f,Steel);
        }

        void TankKit(ModelGeometry m)
        {
            // Stowage, paired smoke launchers and a raised commander's sight.
            m.Armor(-.247f,.112f,0,.102f,.096f,.253f,shade,.016f,.008f);
            m.Box(-.247f,.164f,0,.102f,.012f,.234f,trim);
            foreach(int s in Signs)
            {
                m.Box(-.254f,.118f,.078f*s,.104f,.112f,.018f,Steel);
                for(int i=0;i<3;i++)
                {
                    var point=new Vector3(.07f+i*.041f,.109f,.179f*s);
                    m.Rod(point,point+new Vector3(.017f,.06f,.034f*s),.018f,Steel,8);
                    m.Rod(point+new Vector3(.017f,.06f,.034f*s),point+new Vector3(.019f,.067f,.038f*s),.016f,Ink,8);
                }
            }
            m.Drum(.104f,.166f,-.092f,.043f,.037f,shade,12);
            m.Armor(.103f,.201f,-.092f,.086f,.057f,.081f,trim,.011f,.006f);
            m.Box(.145f,.204f,-.092f,.011f,.035f,.057f,Ink);
            m.Box(.152f,.205f,-.092f,.006f,.02f,.038f,glass);
        }

        void JetKit(ModelGeometry m)
        {
            foreach(int s in Signs)
            {
                // Inlet lips, panel breaks, flap hinges and fins on the wing stores.
                m.Side(.132f*s,.103f,shade,(-.218f,-.064f),(-.186f,.055f),(.096f,.033f),(.129f,-.034f));
                m.Rod(new(.07f,0,.128f*s),new(.115f,0,.128f*s),.052f,Alloy,10,.045f);
                m.Rod(new(.112f,0,.128f*s),new(.12f,0,.128f*s),.037f,Ink,12);
                m.Plan(.04f,.01f,shade,(-.417f,.20f*s),(-.438f,.426f*s),(-.383f,.412f*s),(-.343f,.205f*s));
                m.Rod(new(-.382f,.046f,.205f*s),new(-.405f,.046f,.422f*s),.005f,Alloy,5);
                m.Side(.282f*s,.015f,trim,(-.265f,-.117f),(-.239f,-.053f),(-.157f,-.053f));
                m.Plan(-.051f,.013f,trim,(-.272f,.202f*s),(-.23f,.28f*s),(-.147f,.28f*s));
                for(int i=0;i<12;i++)
                {
                    float a=i*PI/6;
                    var v=new Vector3(0,Cos(a),Sin(a));
                    var c=new Vector3(0,0,.113f*s);
                    m.Rod(c+v*.084f-Vector3.right*.508f,c+v*.072f-Vector3.right*.576f,.006f,i%2==0?Steel:Alloy,5);
                }
            }
        }

        void RotorKit(ModelGeometry m)
        {
            foreach(int s in Signs)
            {
                m.Barrel(new(-.231f,.084f,.096f*s),new(-.298f,.085f,.096f*s),.052f,Steel,Alloy);
                m.Rod(new(-.009f,.209f,s*.026f),new(.014f,.162f,s*.07f),.008f,Alloy,6);
                m.Rod(new(-.159f,.137f,s*.101f),new(-.015f,.139f,s*.101f),.014f,shade,7);
                for(int i=0;i<5;i++)
                    m.Box(-.174f+i*.028f,.105f,.159f*s,.012f,.038f,.01f,Ink);
                m.Armor(.307f,-.159f,.043f*s,.047f,.038f,.026f,trim,.008f);
            }
            m.Rod(new(.342f,-.128f,0),new(.365f,-.128f,0),.026f,Ink,12);
            m.Rod(new(.365f,-.128f,0),new(.371f,-.128f,0),.018f,glass,12);
        }

        void DeckKit(ModelGeometry m,bool patrol)
        {
            // Aft boarding ladder, mooring hardware, stern lights and guard wires.
            foreach(int s in Signs)
            {
                m.Box(-.778f,.122f,.045f*s,.012f,.145f,.011f,Alloy);
                m.Armor(-.77f,.136f,.112f*s,.026f,.043f,.072f,shade,.005f);
                m.Box(-.787f,.136f,.112f*s,.01f,.021f,.049f,s>0?0x2BFFBA:0xFF4024);
                m.Drum(-.734f,.25f,.118f*s,.016f,.044f,Steel,8);
                m.Drum(-.734f,.275f,.118f*s,.021f,.011f,Alloy,8);
                if(patrol)continue;
                for(int i=0;i<=10;i++)
                {
                    float x=-.658f+i*.102f;
                    m.Drum(x,.211f,.197f*s,.006f,.068f,Steel,5);
                }
                for(int i=0;i<2;i++)
                {
                    float y=.216f+.029f*i;
                    m.Rod(new(-.658f,y,.197f*s),new(.362f,y,.197f*s),.005f,Porcelain,5);
                    m.Rod(new(.362f,y,.197f*s),new(.65f,y+.035f,.114f*s),.005f,Porcelain,5);
                }
                m.Drum(.196f,.504f,.114f*s,.016f,.056f,Steel,8);
                m.Dome(.196f,.532f,.114f*s,.021f,.021f,.021f,s>0?0x2BFFBA:0xFF4122);
                m.Rod(new(.056f,.718f,.081f*s),new(.056f,.862f,0),.006f,Alloy,6);
                m.Rod(new(-.337f,.667f,.089f*s),new(.056f,.801f,.032f*s),.004f,Ink,5);
                // A life ring with four reflective bands on the aft bulwark.
                Vector3 Ring(int i)=>new(-.306f+.047f*Cos(i*PI/8),.27f+.047f*Sin(i*PI/8),s*.182f);
                for(int i=0;i<16;i++)m.Rod(Ring(i),Ring(i+1),.012f,i%4==0?Ice:0xFF5C12,6);
                for(int i=0;i<3;i++)m.Box(-.365f,.302f+.029f*i,.126f*s,.116f,.013f,.015f,Steel);
            }
            for(int i=0;i<5;i++)m.Box(-.785f,.065f+.029f*i,0,.011f,.009f,.099f,Porcelain);
            if(patrol)return;
            m.Drum(.056f,.888f,0,.015f,.027f,Gold,8);
            for(int i=0;i<4;i++)m.Box(-.424f,.297f+.038f*i,0,.025f,.018f,.12f,Ink);
        }
    }
}
