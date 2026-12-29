using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        void FalconDetail(ModelGeometry m)
        {
            foreach(int s in Signs)
            {
                // Swept foreplanes, segmented flaps and contrast edging on the leading spars.
                m.Plan(.034f,.026f,shade,(.137f,.102f*s),(.087f,.285f*s),(.134f,.285f*s),(.329f,.105f*s));
                m.Plan(.049f,.011f,trim,(.157f,.109f*s),(.103f,.271f*s),(.13f,.271f*s),(.308f,.109f*s));
                m.Plan(.056f,.008f,paint,(.187f,.12f*s),(.122f,.243f*s),(.149f,.227f*s),(.273f,.12f*s));
                m.Rod(new(-.404f,.055f,.402f*s),new(-.161f,.055f,.293f*s),.005f,Steel,5);
                m.Plan(.059f,.009f,shade,(-.401f,.409f*s),(-.409f,.452f*s),(-.294f,.433f*s),(-.263f,.386f*s));
                m.Plan(.063f,.009f,paint,(-.391f,.418f*s),(-.402f,.446f*s),(-.298f,.429f*s),(-.279f,.393f*s));
                // Wing insignia and service access on the inner panels.
                m.Drum(-.254f,.049f,.298f*s,.064f,.01f,Porcelain,14);
                m.Drum(-.254f,.056f,.298f*s,.052f,.008f,shade,14);
                m.Plan(.062f,.006f,Gold,(-.283f,.264f*s),(-.219f,.298f*s),(-.283f,.332f*s),(-.268f,.298f*s));
                for(int j=0;j<3;j++)
                {
                    float x=-.393f+j*.047f;
                    m.Plan(.04f,.012f,light,(x,.15f*s),(x+.025f,.195f*s),(x+.052f,.195f*s),(x+.027f,.15f*s));
                }
                m.Pipe(.005f,Ink,new(.088f,.15f,s*.089f),new(.217f,.134f,s*.084f),
                    new(.329f,.107f,s*.068f),new(.382f,.085f,s*.036f));
                m.Pipe(.004f,Alloy,new(.215f,.174f,0),new(.214f,.165f,.063f*s),new(.216f,.136f,.083f*s));
                m.Side(.145f*s,.01f,Ink,(-.492f,.102f),(-.513f,.239f),(-.499f,.24f),(-.472f,.102f));
                // Recessed intakes with guide vanes and outer bands on each nozzle.
                float z=.128f*s;
                m.Ring(new(.112f,0,z),new(.14f,0,z),.05f,.039f,Alloy,24);
                for(int k=-1;k<=1;k++)m.Box(.129f,k*.015f,z,.013f,.005f,.062f,Steel);
                z=.113f*s;
                m.Ring(new(-.47f,0,z),new(-.499f,0,z),.091f,.078f,Ink,28);
                m.Ring(new(-.557f,0,z),new(-.569f,0,z),.08f,.07f,Alloy,28);
                m.Ring(new(-.582f,0,z),new(-.608f,0,z),.074f,.055f,Steel,28);
                for(int j=0;j<16;j++)
                {
                    var p=new Vector3(-.597f,.063f*Sin(j*PI/8),z+.063f*Cos(j*PI/8));
                    m.Rod(p,p-Vector3.right*.016f,.006f,j%2==0?Alloy:Ink,5);
                }
                // Outboard missiles, with attachment pylons and four tail fins.
                z=.463f*s;
                m.Armor(-.286f,-.043f,z,.196f,.058f,.046f,Steel,.01f);
                m.Rod(new(-.468f,-.079f,z),new(-.027f,-.079f,z),.029f,trim,10);
                m.Rod(new(-.029f,-.079f,z),new(.069f,-.079f,z),.029f,shade,10,.004f);
                m.Ring(new(-.098f,-.079f,z),new(-.069f,-.079f,z),.032f,.026f,Gold);
                m.Ring(new(-.45f,-.079f,z),new(-.474f,-.079f,z),.031f,.022f,Steel);
                foreach(int d in Signs)
                {
                    m.Side(z,.011f,paint,(-.47f,-.079f+.063f*d),(-.437f,-.079f+.063f*d),
                        (-.35f,-.079f),(-.451f,-.079f));
                    m.Plan(-.079f,.011f,paint,(-.47f,z+.063f*d),(-.437f,z+.063f*d),(-.35f,z),(-.451f,z));
                }
            }
            m.Armor(-.161f,.13f,0,.228f,.034f,.146f,shade,.026f,.009f);
            for(int j=0;j<5;j++)m.Box(-.236f+.038f*j,.15f,0,.017f,.009f,.102f,Steel);
            m.Rod(new(.628f,.011f,0),new(.753f,.008f,0),.012f,Steel,10,.003f);
        }

        void GunshipDetail(ModelGeometry m)
        {
            m.Ring(new(-.271f,.065f,0),new(-.284f,.065f,0),.071f,.057f,shade,14);
            foreach(int s in Signs)
            {
                float z=.112f*s;
                // Main turbine inlet and ribbed nacelle.
                m.Rod(new(-.193f,.091f,z),new(.052f,.091f,z),.071f,paint,12,.065f);
                m.Ring(new(.035f,.091f,z),new(.083f,.091f,z),.068f,.052f,Alloy,24);
                m.Rod(new(.047f,.091f,z),new(.064f,.091f,z),.056f,Ink,10);
                for(int j=0;j<9;j++)
                {
                    float a=j*PI*2/9;
                    m.Rod(new(.07f,.091f,z),new(.071f,.091f+.051f*Cos(a),z+.051f*Sin(a)),.005f,Steel,5);
                }
                m.Rod(new(.062f,.091f,z),new(.082f,.091f,z),.018f,Alloy,8,.011f);
                for(int j=0;j<3;j++)
                {
                    float x=-.171f+j*.071f;
                    m.Ring(new(x,.091f,z),new(x+.014f,.091f,z),.074f,.065f,j==1?shade:Steel,18);
                }
                m.Pipe(.006f,shade,new(.21f,.137f,.097f*s),new(.295f,.066f,.117f*s),
                    new(.312f,.006f,.119f*s),new(.317f,-.045f,.11f*s));
                m.Pipe(.005f,Alloy,new(.1f,-.016f,.14f*s),new(.116f,-.05f,.148f*s),new(.255f,-.067f,.137f*s));
                m.Rod(new(-.539f,.128f,.025f*s),new(-.206f,.138f,.057f*s),.008f,Steel,6);
                // Pod bands, skids and flared muzzle.
                for(int j=0;j<2;j++)
                {
                    float x=-.069f+j*.18f;
                    m.Armor(x,-.083f,s*.254f,.029f,.152f,.136f,trim,.008f);
                    m.Box(x,-.074f,s*.327f,.024f,.028f,.015f,shade);
                    m.Ring(new(x,-.18f,s*.108f),new(x+.036f,-.18f,s*.108f),.019f,.013f,Alloy);
                }
                m.Pipe(.008f,Steel,new(-.142f,-.029f,.103f*s),new(-.166f,-.056f,.214f*s),
                    new(-.131f,-.084f,.254f*s),new(-.083f,-.094f,.254f*s));
                m.Drum(-.568f,.104f,s*.155f,.013f,.034f,s<0?Lava:Cyan,8);
                m.Armor(.469f,-.057f,.042f*s,.101f,.07f,.074f,shade,.016f,.004f);
                Optic(m,new(.519f,-.058f,.04f*s),.032f,glass,Steel);
            }
            m.Drum(-.027f,.19f,0,.065f,.028f,Alloy,14);
            m.Drum(-.027f,.308f,0,.039f,.029f,paint,10);
        }

        static void RotorHead(ModelGeometry m)
        {
            for(int j=0;j<4;j++)
            {
                float a=j*PI/2;
                Vector3 n=new(Cos(a),0,Sin(a)),t=Vector3.Cross(n,Vector3.up);
                var pin=n*.132f;
                m.Rod(pin-t*.038f,pin+t*.038f,.021f,Steel,10);
                m.Drum(pin.x,.019f,pin.z,.018f,.019f,Alloy,8);
                m.Rod(n*.039f-Vector3.up*.052f,pin-t*.036f,.007f,Alloy,6);
                m.Rod(n*.186f+Vector3.up*.008f,n*.56f+Vector3.up*.008f,.004f,Alloy,5);
            }
        }

        void DroneDetail(ModelGeometry m)
        {
            m.Armor(.029f,.087f,0,.14f,.044f,.135f,Steel,.019f,.008f);
            m.Drum(.019f,.113f,0,.05f,.019f,Ink,12);
            m.Dome(.019f,.119f,0,.04f,.02f,.04f,Lava);
            m.Ring(new(.084f,-.15f,0),new(.084f,-.164f,0),.087f,.063f,Scarlet,24);
            m.Ring(new(.177f,-.107f,0),new(.22f,-.107f,0),.043f,.03f,Alloy);
            foreach(int s in Signs)
            {
                m.Pipe(.009f,Steel,new(-.146f,-.029f,.068f*s),new(-.192f,-.134f,.131f*s),
                    new(-.165f,-.167f,.143f*s),new(.119f,-.167f,.143f*s),new(.146f,-.056f,.083f*s));
                Optic(m,new(.241f,.031f,s*.033f),.028f,Gold,Steel);
                m.Rod(new(-.173f,.042f,.058f*s),new(-.218f,.201f,.082f*s),.006f,Ink,6,.003f);
                foreach(int d in Signs)
                {
                    var c=new Vector3(.227f*d,.071f,.265f*s);
                    m.Pipe(.008f,Lava,new(.091f*d,.04f,.084f*s),new(.116f*d,.066f,.157f*s),
                        new(.171f*d,.072f,.204f*s),c);
                    m.Ring(c-Vector3.up*.031f,c-Vector3.up*.046f,.064f,.048f,Steel,20);
                    for(int j=0;j<10;j++)
                    {
                        var n=new Vector3(Cos(j*.2f*PI),0,Sin(j*.2f*PI));
                        var p=c+n*.055f;
                        m.Rod(p-Vector3.up*.029f,p+Vector3.up*.014f,.007f,j%2==0?Garnet:Steel,6);
                    }
                    // Quarter guards are fixed to the motor, clear of the propeller disc.
                    Vector3 Arc(int k)=>c+new Vector3(.235f*d*Cos(k*PI/24),.056f,.235f*s*Sin(k*PI/24));
                    for(int j=0;j<12;j++)
                    {
                        m.Rod(Arc(j),Arc(j+1),.012f,j==5||j==6?Gold:Steel,6);
                        if(j==1||j==11)m.Pipe(.009f,Ink,c,c+(Arc(j)-c)*.8f-Vector3.up*.037f,Arc(j));
                    }
                }
            }
        }
    }
}
