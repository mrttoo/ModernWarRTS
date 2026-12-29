using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        Transform[] props;
        void DeltaGun()
        {
            bool hunter=kind==Kind.Destroyer;
            Part(turret,"Sloped casemate",Vector3.zero,m=>{
                if(!m.Far)Commander(m,-.07f,.232f,0,!hunter);
                foreach(int side in Signs)
                {
                    var z=.139f*side;
                    m.Armor(-.186f,.142f,z,.126f,.126f,.112f,shade,.02f);
                    m.Armor(-.19f,.204f,z,.113f,.032f,.109f,trim,.011f);
                    for(int i=0;i<3;i++)m.Box(-.22f+i*.031f,.221f,z,.017f,.007f,.074f,Steel);
                    m.Armor(.154f,.127f,z,.134f,.087f,.104f,paint,.018f,.009f);
                    if(m.Full)Optic(m,new(.215f,.128f,z),.036f,glass,Ink);
                }
                m.Armor(-.025f,.068f,0,hunter?.54f:.34f,.179f,.377f,paint,.061f,.039f);
                m.Armor(-.055f,.165f,0,.284f,.055f,.297f,shade,.034f);
                m.Box(-.047f,.209f,0,.155f,.051f,.183f,Ink);
                m.Box(.032f,.21f,0,.011f,.033f,.148f,glass);
                m.Drum(.125f,.083f,0,.105f,.156f,Steel,8);
                foreach(int s in Signs)
                {
                    m.Armor(-.024f,.075f,s*.197f,.301f,.12f,.055f,hunter?Porcelain:Rubber,.022f);
                    m.Box(.069f,.076f,s*.228f,.044f,.1f,.018f,hunter?Sky:Lava);
                    if(hunter)Rank(m,-.055f,.074f,s*.23f,.066f);
                    else for(int i=0;i<3;i++)
                    {
                        var p=new Vector3(-.16f+i*.068f,.118f,s*.205f);
                        m.Rod(p,p+new Vector3(.029f,.09f,.028f*s),.029f,Gold,6);
                    }
                }
            });
            gun=Part(turret,"Recoil slide",Vector3.zero,m=>{
                if(m.Full)RecoilSystem(m,new(.176f,.094f,0),new(hunter?.536f:.34f,.094f,0),.073f,.02f);
                if(hunter)for(int i=0;i<5;i++)
                {
                    var p=new Vector3(.612f+i*.03f,.094f,0);
                    m.Ring(p,p+Vector3.right*.014f,.043f,.033f,Steel,20);
                }
                m.Rod(new(.13f,.094f,0),new(.33f,.094f,0),.075f,Steel,8,.058f);
                if(hunter)
                {
                    m.Rod(new(.29f,.094f,0),new(.86f,.094f,0),.041f,Ink,10,.033f);
                    for(int i=0;i<4;i++)m.Rod(new(.32f+i*.054f,.094f,0),new(.358f+i*.054f,.094f,0),.054f,i==3?Gold:Alloy,8);
                    m.Barrel(new(.781f,.094f,0),new(.934f,.094f,0),.058f,Porcelain,Azure,8);
                    m.Box(.835f,.094f,0,.073f,.055f,.131f,Steel);
                }
                else
                {
                    m.Barrel(new(.295f,.094f,0),new(.461f,.094f,0),.052f,Rubber,Lava,8);
                    m.Box(.287f,.156f,0,.12f,.051f,.088f,Scarlet);
                }
            });
            muzzlePoint=new(hunter?.934f:.461f,.094f,0);
        }

        void Quadcopter()
        {
            Part(body,"Drone fuselage",Vector3.zero,m=>{
                if(m.Full)DroneDetail(m);
                m.Armor(0,0,0,.421f,.132f,.223f,Scarlet,.061f,.029f);
                m.Armor(.12f,.032f,0,.204f,.106f,.194f,Ink,.031f);
                m.Box(.225f,.031f,0,.019f,.044f,.121f,Gold);
                foreach(int s in Signs)
                {
                    m.Rod(new(.231f,.031f,.033f*s),new(.244f,.031f,.033f*s),.024f,Steel,10);
                    m.Rod(new(.244f,.031f,.033f*s),new(.248f,.031f,.033f*s),.015f,0xFFF595,10);
                    for(int k=0;k<4;k++)m.Box(-.16f+.034f*k,.049f,.081f*s,.016f,.016f,.04f,Ink);
                }
                m.Box(-.11f,.076f,0,.127f,.032f,.081f,Lava);
                m.Drum(.084f,-.104f,0,.092f,.105f,Steel,8);
                m.Barrel(new(.08f,-.107f,0),new(.295f,-.107f,0),.032f,Ink,Gold);
                foreach(int x in Signs)foreach(int s in Signs)
                {
                    Vector3 tip=new(.227f*x,.071f,.265f*s);
                    m.Rod(new(.09f*x,0,.056f*s),tip,.041f,Steel,5);
                    m.Drum(tip.x,tip.y,tip.z,.058f,.082f,Scarlet,8);
                    m.Drum(tip.x,.095f,tip.z,.061f,.017f,Ink,12);
                    m.Drum(tip.x,.112f,tip.z,.041f,.018f,Alloy,12);
                }
            });
            props=new Transform[4];
            for(int i=0;i<4;i++)
                props[i]=Part(body,"Drone prop",new Vector3(i<2?.227f:-.227f,.128f,i%2==0?.265f:-.265f),m=>{
                    foreach(int s in Signs)
                    {
                        m.Plan(0,.012f,Ink,(0,-.015f*s),(.167f*s,-.046f*s),(.213f*s,-.021f*s),(.209f*s,.003f*s),(0,.021f*s));
                        m.Plan(.002f,.015f,Gold,(.165f*s,-.046f*s),(.191f*s,-.034f*s),(.173f*s,.008f*s),(.15f*s,.009f*s));
                    }
                    m.Drum(0,.006f,0,.029f,.032f,Alloy,6);
                });
            muzzlePoint=new(.295f,-.107f,0);
        }

        void EscortBattery()
        {
            Part(body,"Blue missile cells",Vector3.zero,m=>{
                foreach(int s in Signs)
                {
                    m.Armor(-.31f,.267f,.208f*s,.591f,.178f,.156f,Indigo,.026f);
                    m.Box(-.31f,.278f,.289f*s,.51f,.037f,.013f,Cyan);
                    for(int j=0;j<5;j++)
                    {
                        float x=-.532f+j*.112f;
                        m.Box(x,.359f,.208f*s,.083f,.016f,.098f,Alloy);
                        m.Box(x,.37f,.208f*s,.052f,.009f,.058f,Ink);
                        m.Ring(new(x,.37f,.208f*s),new(x,.381f,.208f*s),.034f,.025f,Steel);
                        m.Box(x,.38f,.208f*s,.033f,.014f,.008f,Gold);
                        m.Box(x,.278f,.297f*s,.013f,.137f,.014f,Alloy);
                        m.Box(x,.318f,.307f*s,.033f,.019f,.011f,Steel);
                    }
                }
            });
            Part(radar,"Long range array",Vector3.zero,m=>{
                m.Armor(0,.066f,0,.096f,.143f,.449f,Indigo,.022f);
                for(int j=-3;j<=3;j++)m.Box(.051f,.062f,j*.06f,.018f,.095f,.043f,Cyan);
                for(int j=-3;j<=3;j++)m.Box(-.051f,.063f,j*.06f,.015f,.11f,.018f,Steel);
                foreach(int s in Signs)m.Rod(new(-.055f,.116f,.193f*s),new(-.058f,0,0),.007f,Alloy,6);
            });
            gun=Part(turret,"Twin interceptors",Vector3.zero,m=>{
                foreach(int s in Signs)m.Barrel(new(.022f,.13f,.073f*s),new(.254f,.219f,.073f*s),.038f,Azure,Gold,8);
            });
            muzzlePoint=new(.254f,.219f,.073f);
        }

        void StormArray()
        {
            Part(radar,"Storm vanes",Vector3.zero,m=>{
                m.Drum(0,.39f,0,.366f,.173f,Ink,8,.203f);
                m.Drum(0,.506f,0,.161f,.112f,Gold,8,.125f);
                m.Drum(0,.693f,0,.093f,.32f,Steel,6,.019f);
                for(int i=0;i<6;i++)
                {
                    float a=i*Mathf.PI/3;
                    var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    m.Rod(d*.38f,d*.574f+Vector3.up*.61f,.102f,Steel,5,.054f);
                    m.Rod(d*.405f+Vector3.up*.03f,d*.61f+Vector3.up*.67f,.059f,Gold,5,.008f);
                }
            });
            Part(body,"Storm capacitors",Vector3.zero,m=>{
                for(int i=0;i<12;i++)
                {
                    float a=i*Mathf.PI/6;
                    var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    m.Rod(d*1.55f+Vector3.up*.12f,d*1.36f+Vector3.up*.396f,.10f,Ink,6);
                    m.Rod(d*1.61f+Vector3.up*.12f,d*1.43f+Vector3.up*.396f,.056f,Lava,6);
                }
            });
        }
    }
}
