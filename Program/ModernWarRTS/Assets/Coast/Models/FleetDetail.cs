using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // Stencilled hull numbers are raised just clear of the curved plating.
        static void HullDigit(ModelGeometry m,int digit,float x,float y,float z,float h)
        {
            int mask=digit switch { 0=>119,1=>36,2=>93,7=>37,_=>127 };
            for(int j=0;j<3;j++)
            {
                float row=y+h*(1-j)*.44f;
                if((mask&(1<<(j*3)))!=0)m.Box(x,row,z,.52f*h,.12f*h,.004f,Ice);
                if(j==2)break;
                for(int i=0;i<2;i++)
                    if((mask&(2<<(j*3+i)))!=0)
                        m.Box(x-Sign(z)*(i-.5f)*h*.42f,row-.22f*h,z,.105f*h,.41f*h,.004f,Ice);
            }
        }

        void HullDetail(ModelGeometry m,bool patrol)
        {
            bool escort=kind==Kind.Escort;
            foreach(int s in Signs)
            {
                // Cooling grilles, mooring winches, and the dark exhausts below the transom.
                float z=.102f*s;
                m.Rod(new(-.74f,.069f,z),new(-.783f,.069f,z),.038f,Ink,10);
                m.Ring(new(-.774f,.069f,z),new(-.793f,.069f,z),.041f,.029f,Steel,20);
                m.Rod(new(-.785f,.069f,z),new(-.791f,.069f,z),.017f,Rubber,10);
                m.Rod(new(-.634f,.268f,z-.046f),new(-.634f,.268f,z+.046f),.033f,Steel,10);
                for(int j=-2;j<=2;j++)
                    m.Ring(new(-.634f,.268f,z+j*.017f-.007f),new(-.634f,.268f,z+j*.017f+.007f),
                        Abs(j)==2?.042f:.035f,.029f,Abs(j)==2?shade:0xD7A351);
                for(int j=0;j<5;j++)
                {
                    float x=-.611f+j*.086f;
                    m.Rod(new(x,.136f,s*.207f),new(x,.136f,s*.219f),.018f,Steel,8);
                    m.Rod(new(x,.136f,s*.217f),new(x,.136f,s*.224f),.013f,Ink,10);
                }
                // Forward anchor hawse, chain and tapering bow rail.
                var port=new Vector3(.656f,.146f,.124f*s);
                m.Ring(port,port+Vector3.forward*.017f*s,.036f,.02f,Alloy,18);
                m.Pipe(.008f,Steel,port+new Vector3(0,.003f,.021f*s),new(.633f,.207f,.129f*s),
                    new(.613f,.232f,.087f*s),new(.574f,.255f,.057f*s));
                m.Pipe(.006f,trim,new(.649f,.28f,.114f*s),new(.742f,.286f,.063f*s),new(.83f,.288f,0));
                for(int j=0;j<4;j++)
                {
                    float t=j/3f;
                    m.Drum(.373f+.276f*t,.214f+.031f*t,(.19f-.076f*t)*s,.005f,.071f,Alloy,6);
                }
                m.Drum(.742f,.254f,s*.063f,.006f,.069f,Steel,6);
                m.Drum(.574f,.25f,.057f*s,.021f,.042f,Steel,10);
                if(patrol)
                {
                    m.Rod(new(.382f,.249f,.189f*s),new(.649f,.28f,.114f*s),.006f,Alloy,6);
                    m.Ring(new(-.51f,.306f,.176f*s),new(-.55f,.306f,.176f*s),.064f,.047f,Steel,20);
                    m.Rod(new(-.512f,.306f,.176f*s),new(-.537f,.306f,.176f*s),.049f,Ink,10);
                    m.Armor(-.276f,.407f,.186f*s,.288f,.032f,.112f,Steel,.012f);
                    for(int j=0;j<7;j++)m.Box(-.385f+j*.036f,.425f,.187f*s,.018f,.012f,.089f,Ink);
                    m.Pipe(.008f,Scarlet,new(-.398f,.421f,.243f*s),new(-.361f,.448f,.243f*s),
                        new(-.184f,.448f,.243f*s),new(-.158f,.421f,.243f*s));
                    m.Rod(new(.049f,.454f,.112f*s),new(.052f,.307f,.124f*s),.009f,Garnet,6);
                    m.Rod(new(.15f,.446f,.067f*s),new(.261f,.374f,.057f*s),.005f,Ice,5);
                    m.Drum(-.38f,.734f,.104f*s,.01f,.031f,Lava,8);
                    m.Drum(-.211f,.588f,.079f*s,.021f,.037f,Steel,8);
                    m.Dome(-.211f,.606f,.079f*s,.018f,.021f,.018f,s<0?Lava:Cyan);
                    continue;
                }
                for(int k=0;k<2;k++)
                {
                    float x=.267f-(k-.5f)*.065f*s;
                    HullDigit(m,escort?k+1:k*7,x,.138f,.216f*s,.075f);
                }
                // Glazing, bridge wings, signal lights and laced rigging.
                m.Armor(.092f,.325f,.17f*s,.249f,.033f,.077f,shade,.01f);
                for(int j=0;j<4;j++)
                {
                    float x=-.011f+.067f*j;
                    m.Drum(x,.354f,.204f*s,.004f,.061f,Steel,6);
                    if(j>0)m.Box(x,.403f,.161f*s,.038f,.007f,.005f,Ice);
                }
                m.Box(.09f,.384f,.205f*s,.211f,.008f,.009f,trim);
                m.Box(.259f,.39f,.025f*s,.011f,.078f,.009f,Ink);
                m.Box(.112f,.455f,.165f*s,.204f,.009f,.009f,Alloy);
                m.Pipe(.006f,Steel,new(.003f,.489f,.119f*s),new(-.006f,.548f,.119f*s),
                    new(.14f,.548f,.119f*s),new(.145f,.488f,.119f*s));
                for(int k=0;k<3;k++)
                {
                    float y=.545f+k*.088f;
                    m.Rod(new(.043f,y,.072f*s),new(.043f,y+.081f,.024f*s),.007f,Steel,6);
                    m.Rod(new(.043f,y,.024f*s),new(.043f,y+.081f,.072f*s),.006f,Alloy,6);
                }
                m.Drum(.056f,.645f,.113f*s,.013f,.026f,shade,8);
                m.Drum(.056f,.725f,.113f*s,.005f,.142f,Steel,6);
                m.Drum(.056f,.795f,.113f*s,.008f,.016f,Lava,8);
                m.Drum(-.419f,.499f,.084f*s,.02f,.097f,Ink,8);
                m.Dome(-.419f,.543f,.084f*s,.024f,.029f,.024f,trim);
                var tube=new Vector3(-.553f,.249f,.093f*s);
                var d=new Vector3(.1f,.175f,0);
                for(int j=0;j<2;j++)
                    m.Rod(tube+d*(.33f+j*.47f),tube+d*(.44f+j*.47f),.086f,Steel,4);
                m.Rod(tube+d,tube+d*1.09f,.051f,shade,8);
                m.Ring(tube+d*1.06f,tube+d*1.11f,.047f,.034f,Alloy);
            }
            m.Drum(.826f,.254f,0,.006f,.068f,Steel,6);
            if(patrol)
            {
                m.Armor(.475f,.258f,0,.187f,.046f,.108f,Garnet,.012f,.005f);
                for(int j=0;j<4;j++)m.Box(.427f+.031f*j,.282f,0,.015f,.01f,.082f,Rubber);
                m.Ring(new(-.106f,.689f,0),new(-.068f,.689f,0),.037f,.026f,Ink);
                Optic(m,new(-.08f,.689f,0),.027f,Gold,Steel);
                return;
            }
            // Aft close-in defence mount, facing the camera in pursuit view.
            m.Drum(-.657f,.311f,0,.064f,.09f,Ink,12,.057f);
            m.Armor(-.658f,.37f,0,.128f,.088f,.119f,trim,.02f,.009f);
            m.Dome(-.644f,.412f,0,.052f,.052f,.052f,trim);
            m.Box(-.723f,.379f,0,.013f,.034f,.083f,shade);
            m.Box(-.731f,.38f,0,.007f,.014f,.056f,glass);
            for(int i=0;i<5;i++)
            {
                var p=new Vector3(-.707f,.345f+.014f*Sin(i*PI*.4f),.014f*Cos(i*PI*.4f));
                m.Rod(p,p-new Vector3(.125f,-.016f,0),.006f,Steel,8);
            }
            m.Ring(new(-.802f,.357f,0),new(-.817f,.359f,0),.024f,.018f,Ink);
            m.Ring(new(-.22f,.574f,0),new(-.22f,.582f,0),.099f,.085f,Alloy,28);
            m.Drum(-.22f,.491f,0,.067f,.047f,shade,12);
            for(int j=-2;j<=2;j++)m.Box(-.431f,.381f,j*.032f,.013f,.081f,.014f,Steel);
        }

        void NavalMount(ModelGeometry m)
        {
            m.Ring(new(0,.04f,0),new(0,.055f,0),.106f,.077f,Steel,24);
            m.Armor(-.022f,.149f,0,.107f,.032f,.126f,trim,.013f);
            foreach(int s in Signs)
            {
                float z=.081f*s;
                m.Rod(new(.031f,.101f,z),new(.031f,.101f,z+s*.022f),.044f,shade,10);
                m.Ring(new(.031f,.101f,z+s*.02f),new(.031f,.101f,z+s*.026f),.037f,.024f,Alloy);
                Optic(m,new(.031f,.157f,.03f*s),.018f,glass,Steel);
            }
        }

        void BatteryDetail(ModelGeometry m,bool missile)
        {
            foreach(int s in Signs)
            {
                float z=.316f*s;
                m.Rod(new(-.104f,.219f,z),new(-.104f,.219f,z+.041f*s),.106f,Garnet,12);
                m.Ring(new(-.104f,.219f,.35f*s),new(-.104f,.219f,.371f*s),.091f,.057f,Steel,20);
                m.Rod(new(-.104f,.219f,.359f*s),new(-.104f,.219f,.383f*s),.05f,Lava,6);
                m.Pipe(.012f,Steel,new(-.199f,.362f,.215f*s),new(-.16f,.425f,.219f*s),
                    new(.036f,.425f,.219f*s),new(.081f,.362f,.215f*s));
                m.Armor(.041f,.403f,.123f*s,.158f,.075f,.132f,Ink,.019f);
                Optic(m,new(.119f,.402f,.123f*s),.047f,Gold,Alloy);
                if(!missile)
                {
                    for(int j=0;j<4;j++)
                    {
                        var p=new Vector3(.659f+j*.061f,.255f+.005f*j,.143f*s);
                        m.Ring(p,p+new Vector3(.028f,.002f,0),.122f,.103f,j==3?Garnet:Steel,24);
                    }
                }
            }
            for(int j=-2;j<=2;j++)m.Box(-.169f,.414f,j*.061f,.094f,.019f,.034f,Ink);
        }
    }
}
