using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        // The chart and its markers share a 1600 x 900 orthographic frame.
        internal const float ChartAngle=56;
        static Vector3 Chart(float x,float y,float height=0)=>
            P((x-800)*.01f,(450-y)*.01f/Sin(ChartAngle*Deg2Rad),height);

        public GameObject Front(Material paint,bool title)
        {
            var go=new GameObject(title?"해안 선봉":"청람 해안 작전도");
            var assets=go.AddComponent<FieldResources>();
            floor.Finish=2;
            float y=title?-.39f:-.19f;
            float far=title?7.1f:35;
            floor.Quad(P(-42,-35,y),P(-42,far,y),P(42,far,y),P(42,-35,y),Tint(0xFFFFFF));
            if(title)
            {
                floor.Quad(P(-42,8,-2),P(-42,8,32),P(42,8,32),P(42,8,-2),Tint(0xFFFFFF));
                Vanguard();
            }
            else if(stage==30) DeltaRoute();
            else if(stage==20) PolarRoute();
            else Archipelago();
            if(title)Bank(P(-14,-2),P(14,-2));
            SeaMaterial(assets,title?1.05f:.62f,title);
            assets.Surface=floor.AddTo(go,assets.Ground,false);
            assets.Props=scenery.AddTo(go,paint,true);
            return go;
        }

        void Vanguard()
        {
            // Coastal road cut into a bluff. Leave the upper half clear for the flight.
            Box(P(0,-14,-.52f),53,1,24,0xA08058);
            Box(P(0,-6.76f,-.02f),53,.04f,9.27f,0xDCA761);
            for(int i=0;i<150;i++)
            {
                float x=R(-13,13),z=R(-11.35f,-2.3f);
                Box(P(x,z,.001f),R(.16f,1.14f),.004f,R(.023f,.14f),i%2==0?0xE7B977:0xC7924C,.06f);
            }
            for(int i=0;i<47;i++)
            {
                var p=P(R(-11,12),R(-2.37f,-1.92f));
                RockGroup(p,R(.15f,.54f));
                if(i%3==0)Bush(p,R(.22f,.52f));
            }
            for(int i=0;i<52;i++)
            {
                var p=P(R(-12,12),R(-12.75f,-11.55f));
                Bush(p,R(.25f,.72f));
                Grass(p,.35f,true);
            }
            for(int i=0;i<88;i++)
            {
                var p=P(R(-12,12),R(-17.9f,-13.05f));
                if(i%3==0)RockGroup(p,R(.32f,.72f));
                else Bush(p,R(.28f,.76f));
                if(i%4==0)Fern(p,.51f);
            }
            Palm(P(9.5f,-3.15f),4.72f);
            Palm(P(10.39f,-3.72f),3.6f);
            for(int i=0;i<14;i++)
            {
                float x=R(-12,13);
                if(x>-1.8f&&x<7.9f)continue;
                Jewel(P(x,6.6f,-.52f),R(1,2.15f),R(.61f,1.57f),1.2f,0x64939F,8);
            }
        }

        void Shore(float x,float y,float rx,float ry,int grass,bool port=false)
        {
            const int n=32;
            var p=Chart(x,y);
            float phase=R(0,6);
            Vector3[] radii=new Vector3[n];
            for(int j=0;j<n;j++)
            {
                float a=j*2*PI/n;
                float r=1+.052f*Sin(5*a+phase)+.054f*Sin(3*a)+R(-.043f,.043f);
                radii[j]=(Chart(x+Cos(a)*rx,y-Sin(a)*ry)-p)*r;
            }
            for(int j=0;j<n;j++)
            {
                Vector3 a=radii[j],b=radii[(j+1)%n];
                scenery.Tri(p,p+b,p+a,Tint(grass,R(.95f,1.04f)));
                void Ring(float r0,float h0,float r1,float h1,int color)
                {
                    var u=p+Up*h0;var v=p+Up*h1;
                    scenery.Quad(u+a*r0,u+b*r0,v+b*r1,v+a*r1,Tint(color,R(.91f,1.04f)));
                }
                Ring(1,0,1.035f,-.047f,port?0xD0C3B3:0xACCE4F);
                Ring(1.035f,-.047f,1.05f,-.117f,port?0x565062:0xA1663C);
                Ring(1.05f,-.117f,1.12f,-.166f,port?0x89786A:0xFFDA8A);
                Ring(1.12f,-.166f,1.16f,-.2f,0xE9D4A1);
                Bank(p+a*1.15f,p+b*1.15f);
            }
        }

        void PolarRoute()
        {
            Shore(229,520,210,278,0xF7B959,true);
            Shore(539,282,211,150,0xF29D48,true);
            Shore(590,639,130,127,0xD2F0FB,true);
            Shore(881,604,202,189,0xC7E7FD,true);
            Shore(906,288,158,109,0xF5FCFF,true);
            Shore(1100,202,106,120,0xAFDEF3,true);
            for(int i=0;i<64;i++)
            {
                float x=R(60,395),y=R(346,680);
                if(i%3==0)Palm(Chart(x,y),R(.32f,.7f));
                else Mesa(Chart(x,y),R(.18f,.65f));
            }
            for(int i=0;i<15;i++)
            {
                Mesa(Chart(R(402,658),R(217,367)),R(.32f,.92f));
                if(i%4==0)Derrick(Chart(425+15*i,325),.46f);
            }
            for(int i=0;i<68;i++)
            {
                float x=R(715,1043);
                FrostPine(Chart(x,i%2==0?R(490,705):R(222,330)),R(.34f,.91f));
            }
            for(int i=0;i<22;i++)
                Jewel(Chart(R(479,1160),R(366,490),-.21f),.17f,.11f,.12f,0xBCEFFF);
            for(int i=0;i<9;i++)FrostPine(Chart(512+i*21,679+14*Sin(i)),.67f);
            Crane(Chart(981,223),.44f,1);
        }

        void Archipelago()
        {
            Shore(237,522,212,287,0x93C534);
            Shore(554,309,186,182,0xA4C636);
            Shore(583,633,114,129,0x9BC833);
            Shore(908,597,188,193,0xACCE49);
            Shore(911,291,111,95,0xCCAE7D,true);
            Shore(1099,190,92,89,0xBB8060,true);
            Shore(74,172,68,53,0x96C530);
            Shore(708,805,49,31,0xA6CA37);
            Shore(1145,409,51,44,0xA4C638);
            Shore(334,862,61,37,0xA4C638);
            Shore(-24,762,57,62,0xA4C638);
            void Grove(float x,float y,float radius,int count,bool palm=false)
            {
                for(int j=0;j<count;j++)
                {
                    float angle=j*2.4f,d=radius*Sqrt((j+.3f)/count);
                    var p=Chart(x+d*Cos(angle),y+d*Sin(angle)*.74f);
                    if(palm)Palm(p,R(.39f,.7f));
                    else Pine(p,R(.32f,.82f));
                    if(j%2==0)Bush(p,R(.062f,.14f));
                    else RockGroup(p,.094f);
                }
            }
            Grove(101,530,53,13);Grove(190,744,44,9);Grove(280,657,32,6);
            Grove(315,385,41,10);Grove(177,454,41,10);Grove(111,392,27,4);
            Grove(70,182,31,6);Grove(480,321,41,6);Grove(604,207,46,7);
            Grove(593,748,24,3,true);Grove(532,591,30,3,true);
            Grove(846,517,48,6,true);Grove(1006,672,47,5,true);
            Grove(1143,415,18,2,true);Grove(703,806,13,2,true);
            Grove(327,867,26,4);
            for(int i=0;i<8;i++)
            {
                var p=Chart(505+i*22,195+25*Sin(i*.8f));
                float h=R(.58f,1.07f);
                Tube(p,p+Up*h,.43f,.06f,0x7A7B72,7);
                Tube(p+Up*h*.73f,p+Up*h*1.07f,.17f,.031f,0xFFF8E0,7);
            }
            for(int i=0;i<4;i++)
            {
                House(Chart(278+i*30,726-i*13),.27f,.43f);
                House(Chart(473+i*33,397+i%2*30),.3f,-.14f);
                House(Chart(848+i*33,643+i%2*34),.35f,.14f);
            }
            void Crossing(float x1,float y1,float x2,float y2)
            {
                Vector3 a=Chart(x1,y1,.037f),b=Chart(x2,y2,.037f);
                Beam(a,b,.29f,.09f,0x5E5553);
                for(int i=0;i<=8;i++)
                {
                    var p=Vector3.Lerp(a,b,i/8f);
                    Box(p-Up*.13f,.154f,.26f,.155f,0x957052);
                    if(i<8)Beam(p+Up*.049f,p+Up*.049f+(b-a)*.08f,.034f,.01f,0xFFEDBF);
                }
                Vector3 rail=Vector3.Cross(b-a,Up).normalized*.138f;
                foreach(int side in new[]{-1,1})
                {
                    Vector3 off=rail*side+Up*.07f;
                    Beam(a+off,b+off,.04f,.06f,0xF0D49B);
                }
            }
            Crossing(318,322,428,265);Crossing(583,455,568,544);
            Crossing(674,644,757,675);Crossing(896,454,902,361);
            foreach(var pos in new[]{Chart(662,605),Chart(932,356),Chart(1018,225),Chart(963,251)})
            {
                Box(pos,.52f,.055f,.52f,0xABA19A);
                Crane(pos,.48f,1);
            }
            for(int i=0;i<34;i++)
            {
                float x=R(-75,1280),y=R(62,936);
                if(i%2==0)RockGroup(Chart(x,y,-.205f),R(.12f,.29f));
                else Jewel(Chart(x,y,-.24f),.23f,.17f,.21f,0x897C62,6);
            }
        }
    }
}
