using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        void Delta()
        {
            if(stage<=25)CityQuay();
            else Rainforest();
        }

        void HighRise(Vector3 p,float width,float height,int stripe)
        {
            int wall=Pick(0xE1DDCB,0x99ACBD,0x627B99,0x8295AA);
            Box(p+Up*height*.5f,width,height,width*.79f,wall);
            int floors=Max(1,FloorToInt(height/(width*.32f)));
            TowerDetail(p,width,height,floors,stripe);
            for(int j=0;j<floors;j++)
            {
                var band=p+Up*(height*(j+.57f)/floors);
                Box(band,width*1.01f,height*.48f/floors,width*.80f,0x204865);
                using var windows=scenery.Include(Batch.Near|Batch.Mid);
                for(int s=-1;s<=1;s+=2)
                {
                    for(int j2=-1;j2<=1;j2++)
                        Box(band+P(.51f*width*s,.222f*width*j2),width*.023f,height*.316f/floors,width*.166f,
                            (j+j2+stage)%8==0?0xFFE68A:0x487898);
                    Box(band+P(0,.414f*s*width,-height*.23f/floors),width*1.03f,.017f*width,.052f*width,0xBBD3DB);
                }
                for(int i=-1;i<=1;i++)
                    Box(band+P(width*i*.29f,-width*.407f),width*.225f,height*.32f/floors,width*.02f,
                        (i+j+stage)%7==0?0xFFE590:0x4D98B7);
            }
            var roof=p+Up*height;
            RoofTools(roof,width,stripe);
            Box(roof,width*1.06f,width*.075f,width*.88f,0xDAE7EB);
            Box(roof+Up*width*.065f,width*.91f,width*.065f,width*.73f,0x536882);
            Box(roof+P(-.19f,.1f,.18f)*width,width*.42f,width*.19f,width*.38f,stripe);
            for(int k=0;k<3;k++)Box(roof+P(.21f,.14f-k*.15f,.14f)*width,width*.24f,width*.1f,width*.089f,0xCCDCE1);
            Box(p+P(width*.36f,-width*.43f,height*.58f),width*.089f,height*.84f,width*.056f,stripe);
            Contact(p,width*.86f,width*.71f,.96f);
        }

        void CityQuay()
        {
            int accent=stage switch{21=>0xFF9728,22=>0x28B5D9,23=>0x279685,24=>0xF75D34,_=>0xFFBB18};
            Road(t=>P(t*34-10,0),.898f,false);
            for(int x=-5;x<19;x++)
            {
                Box(P(x,2.27f,.047f),.99f,.13f,.15f,0x384764);
                for(int i=0;i<4;i++)Box(P(x+i*.25f-.375f,2.27f,.12f),.249f,.021f,.14f,i%2==0?0xFFBE22:0x222E43);
                Box(P(x,7.77f,.065f),1,.28f,1.78f,0x647B8C);
                HighRise(P(x,7.86f,.21f),R(.68f,.98f),R(.6f,2.61f),accent);
                if((x+stage)%5==0)Crane(P(x,6.99f,.21f),.47f,1);
                if(x%2==0)
                {
                    HighRise(P(x,-4.85f),1.41f,R(.78f,1.51f),accent);
                    Orchard(P(x+.95f,-3.57f),.81f);
                }
                else
                {
                    Box(P(x,-3.12f,.04f),1.68f,.12f,.53f,0xD2D6D5);
                    Box(P(x,-3.12f,.26f),1.41f,.35f,.43f,accent);
                    for(int i=-3;i<=3;i++)Box(P(x+i*.18f,-3.12f,.446f),.048f,.023f,.37f,0x584D4B);
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<42;i++)
                {
                    var pos=P(R(4.54f,10.48f),side*R(1.13f,1.97f));
                    Jewel(pos,R(.064f,.17f),R(.02f,.07f),.089f,Pick(0xAF8160,0x9E9A91,0x736E69),5);
                }
                for(int k=0;k<2;k++)
                {
                    float x=4.5f+k*6;
                    for(int j=0;j<5;j++)Box(P(x,side*(1.1f+.196f*j),.008f),.064f,.012f,.124f,0xFFAD15);
                    for(int j=0;j<4;j++)Box(P(x-.18f,side*(.16f+.196f*j),.019f),.33f,.009f,.101f,0xE7E9E4);
                }
                for(int i=0;i<24;i++)Box(P(i*.78f-3,.92f*side,.011f),.72f,.013f,.031f,0xFFE386);
            }
            if(stage==22||stage==24)
            {
                for(int x=-4;x<=16;x+=2)Box(P(x,6.92f,.47f),.18f,.84f,.23f,0x405065);
                Box(P(6,6.92f,.94f),22,.17f,.42f,0xADBCC8);
                for(int j=0;j<6;j++)Box(P(j*.94f,6.92f,1.1f),.91f,.23f,.25f,accent);
            }
        }

        void Canopy(Vector3 p,float size)
        {
            Tube(p,p+Up*size*.81f,size*.108f,size*.06f,0x6E4124,6);
            Roots(p,size,0x794027);
            Bark(p,size,0x80522B);
            for(int j=0;j<5;j++)
            {
                var crown=p+size*(Axis(j*2.4f)*.25f+Up*(.57f+.07f*j));
                Lianas(crown,size,j,j<2?0x238156:j<4?0x56AD44:0x9ED139);
                Shaft(p+Up*size*.32f,crown+Up*size*.1f,size*.069f,size*.027f,0x684129);
                Beam(p+Up*size*.34f,crown+Up*.074f*size,size*.076f,size*.08f,0x795132);
                Jewel(crown,.33f*size,.234f*size,.285f*size,
                    j<2?0x106042:j<4?0x248A46:0x75B534,7);
            }
        }

        void Rainforest()
        {
            for(int side=-1;side<=1;side+=2)
            {
                Road(t=>P(t*32-8,side*(1.54f+.058f*Sin(t*25+stage))),.35f,true);
                for(int i=0;i<32;i++)
                {
                    float x=R(-4,17);
                    var p=P(x,side>0?R(7.16f,8.92f):R(-5.32f,-3.91f));
                    Jewel(p,.8f,.248f,.69f,0x487C39);
                    float h=side>0?R(1.2f,2.67f):R(.68f,1.35f);
                    if(i%4==1)Palm(p,h);else Canopy(p,h);
                }
                for(int i=0;i<49;i++)
                {
                    var p=P(R(-3,16),side>0?R(6.76f,7.33f):R(-3.36f,-2.57f));
                    if(i%3==0)Bush(p,.46f);
                    else Fern(p,R(.34f,.64f));
                    if(i%5==0)Grass(p,.43f,true);
                }
                for(int i=0;i<22;i++)
                {
                    var p=P(R(4.55f,10.41f),R(.72f,.989f)*side);
                    Grass(p,R(.095f,.181f),false);
                }
                for(int i=0;i<5;i++)
                    Box(P(4.52f,side*(.12f+.19f*i),.007f),.059f,.013f,.128f,0xFFF3A2);
            }
            for(int i=0;i<6;i++)
            {
                var p=P(-1+2.85f*i,6.91f);
                Box(p,.77f,.29f,1,0x5A4838);
                if((i+stage)%3==0)House(p+Up*.14f,.56f,0);
                else Crate(p+Up*.14f,.41f,.2f*i);
            }
        }

        void DeltaRoute()
        {
            Shore(224,518,220,276,0x899BA0,true);
            Shore(525,276,198,165,0xACB1AE,true);
            Shore(585,631,159,144,0x5BAC41);
            Shore(891,605,201,197,0x419E53);
            Shore(900,275,157,137,0x88AD3A);
            Shore(1107,195,106,115,0x43764F,true);
            for(int j=0;j<6;j++)for(int i=0;i<4;i++)
            {
                HighRise(Chart(118+i*65,365+j*55),.44f,R(.24f,1.08f),0xFFA91A);
                if(j<4)HighRise(Chart(421+i*64,211+j*46),.39f,R(.34f,.99f),0x21ACC3);
            }
            for(int i=0;i<5;i++)Box(Chart(83+65*i,503,.023f),.63f,.021f,.22f,0x364C64);
            Crane(Chart(374,641),.55f,1);
            for(int i=0;i<79;i++)
            {
                var p=i<45?Chart(R(760,1035),R(487,730)):i<62?Chart(R(803,967),R(214,336)):Chart(R(502,664),R(555,682));
                if(i%3==0)Palm(p,.74f);
                else Canopy(p,R(.34f,.79f));
            }
        }
    }
}
