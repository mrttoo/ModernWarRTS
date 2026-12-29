using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        void ChassisDetail(ModelGeometry m,bool heavy)
        {
            bool assault=kind is Kind.Destroyer or Kind.Raider;
            int panel=enemy?0x982935:0x315499;
            foreach(int s in Signs)
            {
                // Recessed modular panels held in cradles, with a different profile on assault vehicles.
                for(int i=0;i<3;i++)
                {
                    float x=-.224f+i*.223f,z=heavy&&i<2?.286f:.278f;
                    float h=assault?.076f:.059f;
                    m.Armor(x,.173f,s*z,.173f,h+.009f,.018f,Ink,.007f);
                    m.Armor(x,.173f,s*(z+.009f),.155f,h,.021f,heavy?paint:enemy?Steel:0xBCC9D6,.007f,.001f);
                    if(heavy&&i==0)Rank(m,x,.172f,s*(z+.022f),.046f);
                    else if(assault||heavy)
                    {
                        for(int k=-1;k<=1;k++)
                        {
                            float a=x+.049f*k;
                            m.Side(s*(z+.022f),.011f,heavy?shade:panel,(a-.022f,.151f),(a-.008f,.196f),(a+.023f,.196f),(a+.009f,.151f));
                        }
                    }
                    else
                    {
                        m.Box(x,.18f,s*(z+.021f),.123f,.012f,.005f,panel);
                        m.Box(x+.043f,.18f,s*(z+.024f),.033f,.012f,.004f,enemy?Lava:Gold);
                    }
                    var p=new Vector3(x,.231f,.264f*s);
                    m.Pipe(.006f,Steel,p-Vector3.right*.045f,p+new Vector3(-.036f,.018f,.01f*s),
                        p+new Vector3(.036f,.018f,.01f*s),p+Vector3.right*.045f);
                }
                // Fenders, front light guards and tow eyes.
                float lane=s*.19f;
                for(int k=0;k<2;k++)
                {
                    float x=-.274f+.17f*k;
                    m.Armor(x,.252f,lane,.158f,.047f,.116f,heavy?shade:paint,.015f,.006f);
                    m.Armor(x,.277f,lane,.133f,.017f,.094f,Steel,.008f);
                    for(int j=-2;j<=2;j++)
                        m.Box(x+j*.023f,.287f,lane,.012f,.008f,.077f,Ink);
                }
                m.Pipe(.007f,Steel,new(.39f,.152f,lane-.05f),new(.415f,.217f,lane-.05f),
                    new(.415f,.217f,lane+.05f),new(.39f,.152f,lane+.05f));
                m.Ring(new(.404f,.113f,.069f*s),new(.404f,.113f,.095f*s),.028f,.015f,Alloy);
                m.Ring(new(-.422f,.146f,s*.115f),new(-.427f,.146f,s*.115f),.032f,.023f,Steel);
                m.Pipe(.009f,Alloy,new(-.383f,.225f,lane),new(-.396f,.264f,lane),
                    new(-.365f,.288f,lane),new(-.299f,.288f,lane));
                for(int i=0;i<3;i++)m.Box(.274f+i*.019f,.269f,lane,.009f,.009f,.064f,Alloy);
                if(!assault)continue;
                m.Side(.139f*s,.229f,shade,(.398f,.031f),(.428f,.022f),(.472f,.123f),(.454f,.153f),(.418f,.13f));
                m.Side(.139f*s,.231f,Steel,(.423f,.02f),(.448f,.02f),(.479f,.116f),(.466f,.129f));
                m.Rod(new(.34f,.092f,.13f*s),new(.447f,.082f,.13f*s),.026f,Alloy);
                for(int i=0;i<3;i++)m.Rod(new(.433f,.046f,s*(.06f+.075f*i)),new(.46f,.046f,s*(.06f+.075f*i)),.012f,Ink,6);
            }
            m.Armor(-.359f,.255f,0,.09f,.037f,.221f,Steel,.011f);
            for(int j=-3;j<=3;j++)m.Box(-.357f,.276f,j*.027f,.066f,.01f,.016f,Ink);
            m.Box(.309f,.271f,0,.007f,.034f,.008f,Ink);
        }

        // Remote observation and weapon station, mounted on the traversing turret.
        void Commander(ModelGeometry m,float x,float y,float z,bool armed)
        {
            m.Drum(x,y,z,.079f,.027f,Ink,14,.072f);
            m.Ring(new(x,y+.01f,z),new(x,y+.026f,z),.073f,.052f,Alloy,24);
            m.Drum(x,y+.027f,z,.053f,.033f,shade,10);
            m.Armor(x,y+.068f,z,.118f,.064f,.108f,trim,.012f,.006f);
            Optic(m,new(x+.059f,y+.071f,z),.03f,glass,Steel);
            foreach(int s in Signs)
            {
                m.Box(x,y+.067f,z+.053f*s,.074f,.024f,.011f,Ink);
                m.Box(x+.017f,y+.067f,z+.06f*s,.031f,.014f,.005f,glass);
            }
            if(!armed)return;
            m.Armor(x+.015f,y+.114f,z,.21f,.045f,.06f,Steel,.01f);
            m.Armor(x-.008f,y+.094f,z+.066f,.11f,.077f,.067f,shade,.008f);
            m.Box(x-.008f,y+.131f,z+.067f,.112f,.012f,.069f,Alloy);
            m.Rod(new(x+.114f,y+.113f,z),new(x+.259f,y+.113f,z),.015f,Ink,8);
            m.Barrel(new(x+.223f,y+.113f,z),new(x+.282f,y+.113f,z),.019f,Steel,Alloy,8);
            for(int j=0;j<4;j++)m.Box(x+.019f*j,y+.14f,z,.009f,.012f,.049f,Ink);
        }

        void TurretDetail(ModelGeometry m)
        {
            bool big=kind==Kind.Heavy;
            Commander(m,-.112f,big?.318f:.268f,0,true);
            m.Armor(-.09f,big?.301f:.246f,0,.175f,.046f,.142f,shade,.013f);
            foreach(int s in Signs)
            {
                // Front cheek wedge and rear bustle storage basket.
                m.Plan(.104f,.122f,big?Garnet:shade,(.107f,.187f*s),(.152f,.224f*s),(.263f,.122f*s),(.214f,.061f*s));
                m.Plan(.169f,.014f,paint,(.12f,.185f*s),(.153f,.215f*s),(.249f,.125f*s),(.212f,.078f*s));
                m.Rod(new(.152f,.154f,.222f*s),new(.258f,.154f,.124f*s),.008f,Alloy,6);
                m.Armor(-.26f,.119f,.155f*s,.126f,.131f,.092f,paint,.01f,.005f);
                m.Armor(-.26f,.179f,.155f*s,.132f,.026f,.1f,trim,.008f);
                m.Box(-.26f,.148f,.204f*s,.029f,.039f,.013f,Steel);
                m.Box(-.26f,.15f,.213f*s,.019f,.017f,.007f,Gold);
                m.Pipe(.007f,Alloy,new(-.27f,.065f,.195f*s),new(-.332f,.065f,.195f*s),
                    new(-.332f,.158f,.195f*s),new(-.309f,.175f,.195f*s));
                m.Rod(new(-.332f,.124f,0),new(-.332f,.124f,.195f*s),.007f,Steel,6);
                m.Drum(-.256f,.212f,.16f*s,.026f,.053f,Ink,8);
                var tip=new Vector3(-.296f,.366f+.051f*s,.16f*s);
                m.Rod(new(-.256f,.228f,.16f*s),tip,.007f,Steel,6,.003f);
                m.Drum(tip.x,tip.y,tip.z,.005f,.018f,Gold,6);
                if(big)
                    for(int j=0;j<4;j++)m.Armor(-.217f+j*.078f,.267f,.224f*s,.069f,.054f,.099f,Steel,.011f,.005f);
            }
        }

        void CannonDetail(ModelGeometry m,bool heavy)
        {
            float r=heavy?.089f:.055f;
            for(int i=0;i<5;i++)
            {
                float x=.263f+i*.018f;
                m.Ring(new(x,.094f,0),new(x+.012f,.094f,0),r+.008f,r-.009f,i==4?Alloy:Steel,20);
            }
            float front=heavy?.82f:.724f;
            float width=heavy?.097f:enemy?.066f:.049f;
            for(int i=0;i<3;i++)
            {
                float x=front-.062f-.031f*i;
                m.Ring(new(x,.094f,0),new(x+.012f,.094f,0),width*1.08f,width*.92f,heavy?Ink:shade,20);
            }
            foreach(int s in Signs)
            {
                m.Rod(new(.198f,.095f,s*r),new(.387f,.095f,s*r),.015f,Steel,10);
                m.Rod(new(.356f,.095f,s*r),new(.451f,.095f,s*r*.84f),.009f,Alloy,8);
            }
        }

        void RecoilSystem(ModelGeometry m,Vector3 a,Vector3 b,float width,float r)
        {
            var axis=(b-a).normalized;
            foreach(int s in Signs)
            {
                var basePoint=a+Vector3.forward*(width*s);
                var top=b+Vector3.forward*(width*s*.78f);
                var joint=Vector3.Lerp(basePoint,top,.52f);
                m.Rod(basePoint,joint,r,shade,10);
                m.Rod(joint-axis*.016f,joint+axis*.019f,r*1.2f,Alloy,10);
                m.Rod(joint,top,r*.66f,Steel,10);
                m.Rod(b,top,r*1.12f,paint,8);
                m.Rod(a,basePoint,r*1.28f,Steel,8);
            }
        }

        void PodDetail(ModelGeometry m,Vector3 axis,Vector3 center,bool rack)
        {
            var up=new Vector3(-axis.y,axis.x,0);
            var side=Vector3.forward;
            RecoilSystem(m,center-axis*.19f-up*.097f,center+axis*.13f-up*.099f,rack?.237f:.129f,.026f);
            if(rack)
            {
                for(int z=-2;z<=2;z++)
                {
                    for(int j=-1;j<=1;j++)
                    {
                        var p=center+axis*.299f+side*z*.088f+up*j*.085f;
                        m.Ring(p,p+axis*.015f,.041f,.032f,Steel,12);
                        var back=p-axis*.529f;
                        m.Rod(back,back-axis*.017f,.037f,Ink,8);
                        m.Ring(back,back-axis*.02f,.038f,.029f,Alloy,12);
                    }
                    var line=center+side*z*.088f+up*.131f;
                    m.Rod(line-axis*.206f,line+axis*.28f,.009f,light,5);
                }
                for(int j=0;j<3;j++)
                {
                    var p=center+axis*(-.192f+j*.199f);
                    m.Rod(p-side*.225f+up*.137f,p+side*.225f+up*.137f,.017f,trim,4);
                    foreach(int s in Signs)
                    {
                        var k=p+side*.224f*s;
                        m.Rod(k-up*.126f,k+up*.142f,.018f,trim,4);
                        m.Rod(k,k+side*.025f*s,.024f,Steel,8);
                    }
                }
            }
            else
            {
                for(int j=0;j<7;j++)
                {
                    var p=center+axis*(.11f+.022f*j);
                    m.Ring(p,p+axis*.012f,.132f,.107f,j==6?Alloy:Ink,24);
                }
                m.Ring(center-axis*.07f,center-axis*.02f,.134f,.114f,Garnet,24);
                foreach(int s in Signs)
                    m.Pipe(.012f,Alloy,center-axis*.07f+side*s*.118f,center-axis*.04f+side*s*.146f,
                        center+axis*.067f+side*s*.146f,center+axis*.092f+side*s*.117f);
            }
        }

        void SensorPanel(ModelGeometry m)
        {
            for(int i=-2;i<=2;i++)
            {
                m.Box(-.043f,0,i*.072f,.022f,.159f,.024f,Steel);
                for(int j=-1;j<=1;j++)
                    m.Box(.059f,j*.052f+.012f,i*.073f,.005f,.006f,.052f,0x96F9FE);
            }
            foreach(int s in Signs)
            {
                m.Drum(0,.11f,s*.177f,.019f,.036f,Ink,8);
                m.Dome(0,.127f,s*.177f,.016f,.02f,.016f,s<0?Lava:glass);
                m.Rod(new(-.052f,.059f,s*.163f),new(-.022f,-.163f,0),.009f,Alloy,8);
                m.Armor(0,0,s*.215f,.086f,.184f,.028f,shade,.009f);
            }
        }
    }
}
