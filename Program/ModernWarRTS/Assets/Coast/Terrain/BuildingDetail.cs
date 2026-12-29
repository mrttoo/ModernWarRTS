using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        // House details use the same pitched roof frame as the walls, at any chart rotation.
        void CottageDetail(Vector3 p,float s,float yaw,int roof)
        {
            using var lod=scenery.Include(Batch.Near);
            var x=Axis(yaw);var z=Vector3.Cross(x,Up);
            Vector3 At(float dx,float y,float dz)=>p+s*(x*dx+Up*y+z*dz);
            void Panel(float dx,float y,float dz,float w,float h,float d,int tint)
                =>Box(At(dx,y,dz),s*w,s*h,s*d,tint,yaw);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var slope=x*sign*.573f-Up*.366f;
                var normal=(x*sign*.366f+Up*.573f).normalized;
                var ridge=At(0,.98f,0);
                for(int row=0;row<5;row++)
                {
                    for(int col=-5;col<=5;col++)
                    {
                        float depth=col*.091f;
                        var center=ridge+s*(slope*(.1f+row*.2f)+normal*.07f+z*depth);
                        int tint=(row*7+col+5)%3==0?roof+0x0B1021:roof;
                        Block(center,slope*s*.098f,normal*s*.013f,z*(.044f*s*sign),tint);
                        var a=center+z*(s*.04f)+normal*.012f*s;
                        Shaft(a-slope*s*.097f,a+slope*s*.098f,s*.009f,s*.011f,tint,6);
                    }
                }
                // Fascia and exposed rafter ends, downpipe bends and corner quoins.
                Beam(At(0,1.054f,.519f*sign),At(.59f,.66f,.519f*sign),s*.034f,s*.051f,0xF6D8A4);
                Beam(At(0,1.054f,.519f*sign),At(-.59f,.66f,.519f*sign),s*.034f,s*.051f,0xF6D8A4);
                for(int i=-3;i<=3;i++)
                    Beam(At(.469f*sign,.594f,.128f*i),At(.574f*sign,.568f,.128f*i),.039f*s,.046f*s,0x674027);
                for(int j=0;j<5;j++)
                {
                    Panel(.48f*sign,.124f+j*.102f,-.418f,j%2==0?.076f:.106f,.085f,.059f,0xCEB493);
                }
                for(int k=-1;k<=1;k+=2)
                    Panel(.537f*sign,.369f,.21f*k,.021f,.014f,.162f,0x7194AC);
                for(int k=-1;k<=1;k+=2)
                    for(int j=0;j<5;j++)Panel(.301f*sign+.116f*k,.273f+j*.033f,-.476f,.047f,.012f,.015f,0x233F69);
                for(int j=-1;j<=1;j++)
                    Panel(.301f*sign+.075f*j,.211f,-.541f,.011f,.051f,.014f,0x693520);
                Panel(sign*.053f,.167f,-.484f,.073f,.156f,.011f,0x83543C);
                Panel(sign*.053f,.338f,-.485f,.071f,.105f,.012f,0xA47A52);
                Panel(sign*.053f,.34f,-.495f,.055f,.084f,.01f,0x40678C);
                Panel(sign*.157f,.084f,-.564f,.077f,.089f,.074f,0xA47748);
                Beam(At(.15f*sign,.411f,-.566f),At(.222f*sign,.512f,-.566f),.026f*s,.021f*s,0xA57343);
                Panel(.16f*sign,.464f,-.498f,.074f,.027f,.067f,0x423831);
                for(int j=-1;j<=1;j+=2)
                    Panel(.16f*sign+j*.019f,.403f,-.518f,.008f,.078f,.007f,0x5E4434);
                Panel(.15f*sign,.033f,-.667f,.055f,.063f,.144f,0xB7A590);
                for(int j=0;j<3;j++)
                    Panel(.523f*sign,.147f+.164f*j,.387f,.062f,.024f,.067f,0x4C5363);
                Shaft(At(.529f*sign,.089f,.386f),At(.59f*sign,.053f,.386f),s*.024f,s*.024f,0x52647A);
            }
            Panel(0,.03f,-.694f,.296f,.061f,.084f,0xE7D8BC);
            Panel(0,.752f,-.47f,.012f,.122f,.014f,0x413733);
            Panel(0,.752f,-.47f,.109f,.014f,.014f,0x413733);
            for(int j=0;j<5;j++)
            {
                Panel(-.27f,.836f+j*.044f,.32f,.145f,.035f,.168f,j%2==0?0xAB553C:0xD97B51);
                Panel(-.27f+(j%2==0?.021f:-.023f),.836f+j*.044f,.232f,.009f,.035f,.011f,0xE0BB98);
            }
            for(int j=-4;j<=4;j++)
                Shaft(At(0,1.047f,j*.114f-.056f),At(0,1.047f,j*.114f+.056f),.057f*s,.051f*s,roof,9);
        }

        void TowerDetail(Vector3 p,float w,float h,int floors,int stripe)
        {
            using var lod=scenery.Include(Batch.Near);
            float step=h/floors;
            var roof=p+Up*h;
            var trim=0xD6E7E9;
            var steel=0x344960;
            void Part(Vector3 origin,float x,float y,float z,float l,float height,float depth,int color)
                =>Box(origin+P(x,z,y)*w,w*l,w*height,w*depth,color);
            for(int s=-1;s<=1;s+=2)
            {
                Box(p+P(s*.495f,-.394f)*w+Up*h*.5f,.058f*w,h,.061f*w,steel);
                Box(p+P(s*.495f,.394f)*w+Up*h*.5f,.058f*w,h,.061f*w,trim);
                Box(p+P(s*.231f,.401f)*w+Up*h*.5f,.041f*w,h,.029f*w,stripe);
                Part(roof,.507f*s,.167f,0,.044f,.021f,.85f,trim);
                Part(roof,0,.167f,.408f*s,1.036f,.021f,.046f,trim);
                Part(p,.153f*s,.148f,-.46f,.027f,.297f,.03f,steel);
                Part(p,.078f*s,.123f,-.434f,.13f,.219f,.029f,0x4C98B4);
                Part(p,.033f*s,.111f,-.462f,.012f,.067f,.021f,trim);
            }
            Part(p,0,.017f,-.479f,.71f,.04f,.214f,0xACB6BC);
            Part(p,0,.27f,-.474f,.563f,.055f,.178f,stripe);
            Part(p,0,.244f,-.559f,.531f,.014f,.013f,0xBFFFFF);
            for(int i=0;i<floors;i++)
            {
                var q=p+Up*step*(i+.57f);
                Box(q+P(0,.404f*w),.914f*w,.31f*step,.021f*w,0x3C7794);
                for(int j=-1;j<=1;j++)
                {
                    Box(q+P(j*.29f*w,-.42f*w),.014f*w,step*.349f,.017f*w,steel);
                    Box(q+P(j*.29f*w,-.42f*w,step*.118f),.209f*w,.011f*w,.009f*w,0x9BCDDD);
                }
                if(i==0)continue;
                float sign=i%2==0?1:-1;
                var ledge=q+P(.544f*sign*w,0,-step*.184f);
                Part(ledge,0,0,0,.146f,.032f,.504f,trim);
                Part(ledge,.061f*sign,.087f,0,.018f,.04f,.494f,stripe);
                for(int j=-2;j<=2;j++)Part(ledge,.061f*sign,.043f,.118f*j,.012f,.072f,.015f,steel);
                if(i%2==1)Part(q,-.294f,.004f,-.449f,.219f,.069f,.064f,stripe);
            }
            // Rooftop water tank, pipes, condenser fans and safety rails.
            var tank=roof+P(-.183f,.122f,.28f)*w;
            Tube(tank,tank+Up*w*.161f,w*.115f,w*.109f,0x71889A,14);
            for(int i=0;i<2;i++)
            {
                var y=tank+Up*w*(.015f+.116f*i);
                Tube(y,y+Up*w*.018f,.121f*w,.121f*w,trim,14);
            }
            Tube(tank+Up*w*.161f,tank+Up*w*.193f,w*.111f,w*.039f,0xA4BDCB,14);
            for(int j=0;j<3;j++)
            {
                var fan=roof+P(.211f,.14f-j*.15f,.204f)*w;
                Tube(fan,fan+Up*w*.014f,w*.049f,w*.049f,steel,10);
                for(int i=-1;i<=1;i++)Part(fan,.023f*i,.017f,0,.011f,.01f,.077f,trim);
            }
            Part(roof,-.281f,.133f,-.232f,.077f,.093f,.294f,steel);
            Part(roof,-.104f,.133f,-.334f,.406f,.089f,.074f,0xA5BBC7);
            for(int j=0;j<4;j++)
                Part(roof,-.27f+j*.09f,.175f,-.333f,.02f,.025f,.087f,steel);
        }

        void GantryDetail(Vector3 p,float s,int dir)
        {
            using var lod=scenery.Include(Batch.Near);
            const int steel=0x2E3A51,gold=0xFFAA14;
            Vector3 At(float x,float y,float z=0)=>p+P(x*dir,z,y)*s;
            for(int sign=-1;sign<=1;sign+=2)
            {
                float z=.304f*sign;
                for(int j=0;j<5;j++)
                    Shaft(At(-.266f+j*.134f,.901f,z),At(-.266f+j*.134f,1.04f,z),s*.009f,s*.009f,steel,6);
                Beam(At(-.36f,.974f,z),At(.36f,.974f,z),.012f*s,.013f*s,gold);
                Beam(At(-.05f,1.318f,sign*.089f),At(1.048f,1.696f,sign*.089f),.028f*s,.031f*s,0xF6CC38);
                Beam(At(-.316f,1.257f,sign*.15f),At(-.065f,1.79f,0),.017f*s,.016f*s,steel);
                for(int i=0;i<5;i++)
                {
                    float a=i*.192f;
                    var left=At(a,1.33f+a*.34f,sign*.086f);
                    var right=At(a+.096f,1.556f+a*.156f,sign*.031f);
                    Beam(left,right,.017f*s,.021f*s,0xE27512);
                    Beam(right,left+P(.192f*dir,0,.064f)*s,.015f*s,.022f*s,gold);
                }
                for(int j=0;j<2;j++)
                {
                    var wheel=At(1.041f,1.69f,sign*.086f);
                    float r=s*(j==0?.068f:.032f);
                    Shaft(wheel,wheel+Vector3.forward*(sign*s*(.03f+.012f*j)),r,r,j==0?steel:gold,12);
                }
                Box(At(-.235f,1.298f,sign*.109f),.208f*s,.061f*s,.101f*s,steel);
                Box(At(.085f,1.24f,sign*.187f),.307f*s,.015f*s,.018f*s,steel);
                Box(At(.08f,1.159f,sign*.192f),.018f*s,.144f*s,.017f*s,steel);
                Box(At(.245f,1.164f,sign*.077f),.023f*s,.128f*s,.131f*s,0x285777);
                Box(At(1.047f,.942f,sign*.116f),.358f*s,.028f*s,.017f*s,gold);
                for(int k=-1;k<=1;k+=2)
                {
                    Beam(At(1.047f+.163f*k,1.058f,.107f*sign),At(1.047f,1.233f,.036f*sign),.012f*s,.011f*s,steel);
                    Box(At(1.047f+.16f*k,.944f,.114f*sign),.026f*s,.229f*s,.023f*s,steel);
                }
            }
            Tube(At(-.063f,1.765f),At(-.063f,1.827f),.037f*s,.029f*s,steel,10);
            Tube(At(-.063f,1.827f),At(-.063f,1.878f),.023f*s,.022f*s,0xFF4736,10);
            for(int j=0;j<12;j++)
            {
                float t=j*PI/6;
                var at=At(.246f*Cos(t),.942f,.246f*Sin(t));
                Tube(at,at+Up*.031f*s,.021f*s,.021f*s,steel,6);
            }
        }
    }
}
