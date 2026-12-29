using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        // Keep obstacles outside the four playable rows and the navigable channel.
        void Frontier()
        {
            bool snow=stage>=16;
            Road(t=>P(t*32-8,(snow?-.9f:.92f)+.11f*Sin(18*t+stage)),.39f,false);
            for(int i=0;i<68;i++)
            {
                float x=R(-5,20),z=R(-7,-2.65f);
                float scale=Min(1,(-z-2.1f)*.47f);
                var p=P(x,z);
                if(snow)
                {
                    Jewel(p,R(.24f,.91f),R(.23f,1.24f)*scale,.64f,Pick(0x86ACD2,0xB1DBEE,0xDEEFFF));
                    if(i%2==0)FrostPine(p,R(.8f,2.15f)*scale);
                }
                else
                {
                    Jewel(p,R(.6f,1.52f),R(.14f,.68f)*scale,.55f,Pick(0xFFBF5A,0xF3A04A,0xFADB87));
                    if(i%4==0)Mesa(p,R(.61f,1.33f)*scale);
                    if(i%6==0)Palm(p,R(.82f,1.52f)*scale);
                }
            }
            for(int i=0;i<33;i++)
            {
                var p=P(R(-5,19),R(7.65f,9.1f),Sea);
                float h=R(.48f,1.96f);
                if(snow)
                {
                    Jewel(p,.86f,.18f,.58f,0xDEFAFF);
                    if(i%3==1)
                    {
                        Tube(p,p+P(.26f,0,h),.51f,.09f,0x56AADB,5);
                        Tube(p+P(.14f,0,h*.63f),p+P(.29f,0,h*1.08f),.278f,0,0xF4FFFF,5);
                    }
                }
                else
                {
                    Jewel(p,.91f,.32f,.7f,0xEAB154);
                    if(i%4==0)Palm(p+Up*.25f,h);
                    else Mesa(p,h*.79f);
                }
            }
            for(int i=0;i<54;i++)
            {
                var p=P(R(-3,17),R(-2.67f,-2.18f));
                if(snow&&i%6==1)FrostPine(p,R(.56f,.88f));
                else Jewel(p,R(.07f,.28f),R(.07f,.22f),.17f,snow?0xF6FFFF:Pick(0xBA6137,0xE98F40,0xFFDE83));
            }
            for(int i=0;i<14;i++)
            {
                var p=P(i*1.36f-2,2.12f);
                Box(p+Up*.09f,.044f,.21f,.044f,0x283656);
                Box(p+Up*.17f,.055f,.07f,.055f,snow?0xF54C28:0xFFEFAC);
            }
            for(int i=0;i<3;i++)
            {
                float x=1.45f+5.4f*i+.34f*(stage%4);
                var p=P(x,7.65f);
                Box(p,.96f,.33f,1.36f,snow?0xA3DDF3:0xBD8346);
                if(snow){FrostPine(p+Up*.15f,1.6f);FrostPine(p+P(.5f,-.21f,.1f),.96f);}
                else Derrick(p+Up*.14f,stage==12?1.4f:1);
            }
            // Segmented boundary flags mark the two ends of the slow zone.
            foreach(float x in new[]{4.5f,10.5f})
            {
                float z=snow?1.86f:-1.86f;
                for(int i=0;i<5;i++)
                    Box(P(x,z*(1-i*.19f),.003f),.048f,.008f,.16f,snow?0x2788B9:0xBB6429);
            }
        }

        void Mesa(Vector3 p,float h)
        {
            OutcropLayers(p,h*.52f,h*.497f,h,p.x,0xCC6031,0xFFD47E,true);
            Scree(p,h*.545f,0xA1462B,0xEF9A4E);
            for(int i=0;i<5;i++)
            {
                var axis=Axis(p.x+i*1.257f);
                var foot=p+axis*(h*.45f);
                var crown=foot+(Up*(.29f+.11f*(i%3))-axis*.158f)*h;
                OutcropLayers(foot,h*.183f,h*.162f,crown.y-foot.y,p.x+i*.7f,
                    i%2==0?0x97412B:0xC46234,0xF6AC56,true);
            }
        }

        void FrostPine(Vector3 p,float h)
        {
            Fir(p,h,h*.254f,0x156176,true);
            Contact(p,h*.31f,h*.32f,.65f);
        }

        void Derrick(Vector3 p,float h)
        {
            for(int i=0;i<4;i++)
            {
                Vector3 corner=Axis(i*PI*.5f+.79f)*.41f*h;
                var head=p+Up*h*1.34f+corner*.27f;
                Beam(p+corner,head,.065f*h,.06f*h,0x453844);
                Beam(p+corner,head-corner*.54f,.033f*h,.033f*h,0x923D24);
            }
            for(int j=0;j<4;j++)
                Box(p+Up*(j*.36f+.16f)*h,(.6f-j*.11f)*h,.051f*h,(.6f-j*.11f)*h,0xF27226);
            Box(p+Up*h*1.355f,.29f*h,.12f*h,.29f*h,0xFFE4A0);
            Box(p+Up*h*1.47f,.09f,.12f,.09f,0xED3018);
        }

        float StreamX(float z) => 8 + .25f*Sin(2.3f*z)*Clamp01(Abs(z)-1.15f);

        void Ground()
        {
            int color = stage switch
            {
                1 => 0x94b334,
                2 => 0xa6b743,
                3 => 0x94ad34,
                4 => 0x7ba148,
                5 => 0x86b948,
                6 => 0x9bbd4a,
                8 => 0x97b939,
                _ => 0x91ae3e
            };
            if (Bridge)
            {
                for (int i = -80; i < 80; ++i)
                {
                    float z = i*.25f, z2 = z+.25f;
                    float a = StreamX(z), b = StreamX(z2);
                    floor.Finish = 0;
                    floor.Quad(P(-44,z,Land), P(-44,z2,Land), P(b-.85f,z2,Land), P(a-.85f,z,Land), Tint(color));
                    floor.Quad(P(a+.85f,z,Land), P(b+.85f,z2,Land), P(44,z2,Land), P(44,z,Land), Tint(color));
                    foreach (int side in new[]{-1,1})
                    {
                        var lo = P(a+.85f*side,z,Land);
                        var hi = P(b+.85f*side,z2,Land);
                        if (side>0) (hi,lo)=(lo,hi);
                        scenery.Quad(lo, hi, hi-Up*.46f, lo-Up*.46f, Tint(Pick(0x9f7857,0xaf8f60,0xb6906c)));
                        if (Abs(z)>1.2f && Abs(z)<8)
                        {
                            float size = R(.14f,.32f);
                            Jewel(P(a+side*.81f,z,River), size, R(.39f,.59f), size, Stone());
                            if (rng.Next(3)==0) Bush(P(a+side*1.13f,z),.13f);
                            if (Abs(z)>2f && rng.Next(6)==0)
                            {
                                float outcrop=R(.18f,.41f);
                                RockGroup(P(a+side*R(.48f,.68f),z,River),outcrop);
                            }
                        }
                    }
                }
                floor.Finish = 1;
                Tile(6,10,-22,22,River,0xffffff);
            }
            else
            {
                floor.Finish = 0;
                Tile(-44,44,-22,22,Coast?Sea:Land,color);
                if (Coast && stage!=10)
                {
                    // Raise the playable beach to the base of the tracks and boots.
                    Tile(-44,44,-22,2.84f,Land,color);
                }
            }
            if (stage==10)
            {
                floor.Finish = 3;
                floor.Quad(P(-44,-22,Land),P(-44,Quay(-44),Land),
                    P(44,Quay(44),Land),P(44,-22,Land),Tint(0xbca399));
            }
        }

        void Tile(float x0,float x1,float z0,float z1,float y,int color)
        {
            floor.Quad(P(x0,z0,y),P(x0,z1,y),P(x1,z1,y),P(x1,z0,y),Tint(color));
        }

        // A path is sampled into shared cross sections, including its shoulders and median.
        void Thoroughfares()
        {
            if (stage==10) return;
            if (Coast)
            {
                Road(t=> P(-8+32*t, -.27f + Sin(t*12f-3.6f)*.46f), stage==9?.65f:1.11f, stage!=9);
                return;
            }

            // Keep the deployment lawn clear while the road curls around it.
            Vector3 Main(float t)
            {
                float x = -6 + t*24;
                float rise = SmoothStep(-4.25f,0,InverseLerp(3.35f,7.24f,x));
                float turn = SmoothStep(0,3.8f,InverseLerp(9.14f,14,x));
                if (stage==1 || stage==4)
                    turn = 1.08f*Sin(.74f*(x-8))*SmoothStep(0,1,InverseLerp(7,8,x));
                return P(x, rise+turn);
            }
            Vector3 BattleRoad(float t)
            {
                var p=Main(t);
                if(p.x < 7.24f)
                    p.z=SmoothStep(-2.41f,0,InverseLerp(-2.9f,7.24f,p.x));
                return p;
            }
            Road(Main,.56f,stage==4 || stage==5,BattleRoad);
            if (stage<=2 || stage==4)
            {
                Road(t=>P(7.65f+(stage==2?6:-2.45f)*t, .04f+7.8f*t),.39f,stage!=2);
            }
            if (stage==2)
                Road(t=>P(7.15f+8*t,-.13f-2.88f*t),.45f,true);
        }

        // Reject roadside decoration against the sampled curve, including its shoulder.
        readonly System.Collections.Generic.List<Vector3> roads = new System.Collections.Generic.List<Vector3>();
        bool Roadside(float x, float z, float extent)
        {
            if(stage<=3 && z>-.8f && z<4f && Abs(x-5.07f)<.54f+extent) return true;
            foreach(var c in roads)
            {
                float reach = extent + c.y;
                float dx = c.x-x, dz = c.z-z;
                if(dx*dx + dz*dz < reach*reach) return true;
            }
            return false;
        }

        void Road(System.Func<float,Vector3> path, float halfWidth, bool dirt,
            System.Func<float,Vector3> battlePath=null)
        {
            floor.Finish = 2;
            int pieces = CeilToInt(Vector3.Distance(path(0), path(1))/.105f);
            float travel = 0;
            Vector3 pos = path(0), n = Vector3.Cross((path(.001f)-pos).normalized, Up);
            float roughness = 0;
            int color = dirt ? (Coast?0xe7bd8d:0xc09c70) : 0x77717a;
            var elevation = roads.Count>0 ? .0005f : 0;
            for (int i=1; i<=pieces; ++i)
            {
                float t = (float)i/pieces;
                var next = path(t);
                if(i%2==0) roads.Add(next+Up*(halfWidth+.074f));
                var nextN = Vector3.Cross((path(t+.001f)-path(t-.001f)).normalized, Up);
                Vector3 b0=pos,b1=next,n0=n,n1=nextN;
                if(battlePath!=null)
                {
                    float t0=(i-1f)/pieces;
                    b0=battlePath(t0);
                    b1=battlePath(t);
                    n0=Vector3.Cross((battlePath(t0+.001f)-battlePath(t0-.001f)).normalized,Up);
                    n1=Vector3.Cross((battlePath(t+.001f)-battlePath(t-.001f)).normalized,Up);
                    if(i%2==0) roads.Add(b1+Up*(halfWidth+.074f));
                }
                // Keep matching segment endpoints exactly coincident through bends.
                void Strip(float w0,float w1,float w2,float w3,float y,Color32 c)
                {
                    var lift=Up*(y+elevation);
                    floor.Quad(pos+n*w0+lift,pos+n*w1+lift,next+nextN*w2+lift,next+nextN*w3+lift,c);
                    if(battlePath!=null)
                        floor.AlignLastQuad(b0+n0*w0,b0+n0*w1,b1+n1*w2,b1+n1*w3);
                }
                float jitter = dirt?R(-.039f,.039f):0;
                float half = halfWidth+roughness, end = halfWidth+jitter;
                Strip(-half,half,end,-end,-.005f,Tint(color));
                foreach (var sign in new[]{-1,1})
                {
                    float a=half*sign,b=end*sign,w=dirt?.064f:.063f;
                    Strip(a-w,a+w,b+w,b-w,-.006f,
                        Tint(dirt ? 0xd7af79 : 0xc7bfb8, (i%4==0)?.9f:1));
                    if (dirt)
                    {
                        for(int lane=0;lane<(Coast?2:1);lane++)
                        {
                            float r = sign*(lane==0?.65f:.28f)*halfWidth;
                            float width=Coast?.082f:.049f;
                            Strip(r-width,r+width,r+width,r-width,-.002f,
                                Tint(0xd6ac7e,i%6==0?1.035f:1));
                        }
                    }
                }
                travel += Vector3.Distance(b0,b1);
                if (!dirt && travel%.44f<.21f)
                    Strip(-.019f,.019f,.019f,-.019f,-.001f,Tint(0xfff3df));
                pos=next; n=nextN; roughness=jitter;
            }
        }

        void TrailSign(Vector3 p)
        {
            SignDetail(p);
            Box(p+Up*.27f,.065f,.54f,.061f,0x704226);
            Tube(p,p+Up*.097f,.073f,.058f,0x5E5450,8);
            Tube(p+Up*.536f,p+Up*.571f,.051f,.034f,0xDA9737,8);
            for(int j=0;j<2;j++)
            {
                var q=p+Up*(.286f+.158f*j);
                Box(q,.55f,.129f,.053f,0xbc702d);
                Box(q+Vector3.right*.273f,.094f,.094f,.052f,0xde913c);
                Box(q+P(.154f,-.031f),.154f,.018f,.011f,0xFFF1AF);
                for(int s=-1;s<=1;s+=2)
                    Beam(q+P(.19f,-.031f,s*.039f),q+P(.245f,-.031f),.011f,.016f,0xFFF1AF);
                Jewel(q+P(0,-.035f),.019f,.019f,.019f,0xd9dad0,6);
            }
        }

        void Viaduct()
        {
            TrailSign(P(9.43f,-1.04f));
            // The near face is a real arch; the water below it is recessed.
            Box(P(8,0,-.067f), 2.22f,.113f,1.55f,0x9a958e);
            floor.Finish=2;
            Tile(6.91f,9.09f,-.76f,.76f,-.008f,0xb7b0a1);
            for(int side=-1; side<=1; side+=2)
            {
                float edge = .774f*side;
                for(int k=0;k<13;k++)
                {
                    float angle = PI*(k+.5f)/13;
                    var p = P(8+.934f*Cos(angle),edge,-.441f+.357f*Sin(angle));
                    var along = P(Sin(angle)*.12f,0,-Cos(angle)*.045f);
                    var normal = P(Cos(angle)*.11f,0,Sin(angle)*.088f);
                    Block(p,along,normal,Vector3.forward*.074f,Pick(0xd3c9b8,0xbeb6ae,0xd7cebf));
                    Box(P(p.x,edge*.94f,p.y*.5f),.252f,-p.y,.1f,0x87888d);
                }
                for (int i=0;i<8;i++)
                {
                    float x=6.97f+i*.295f;
                    Box(P(x,edge,.055f),.085f,.14f,.1f,0xdfd2bd);
                    if(i==0 || i==7)
                    {
                        BridgeDetail(x,side);
                        Box(P(x,edge,.021f),.189f,.38f,.173f,0xcac3b7);
                        Box(P(x,edge,.214f),.214f,.056f,.21f,0xf1e9d9);
                        Box(P(x,edge,.258f),.105f,.045f,.112f,0x464D5C);
                        Tube(P(x,edge,.28f),P(x,edge,.391f),.05f,.045f,0xFFE58B,8);
                        Tube(P(x,edge,.39f),P(x,edge,.456f),.083f,.016f,0x465F78,8);
                    }
                    if(i==7) continue;
                    for(int k=0;k<3;k++)
                    {
                        float u=x+.079f+k*.069f;
                        Box(P(u,edge+.067f*side,.056f),.018f,.114f,.022f,0xEDDBBF);
                    }
                    Box(P(x+.147f,edge,.169f),.271f,.017f,.089f,0xFFF3DA);
                    Box(P(x+.147f,edge,.138f),.286f,.063f,.113f,0xebdfc8);
                    Box(P(x+.147f,edge,.041f),.288f,.117f,.119f,0xc3bab0);
                    Box(P(x+.147f,edge+.063f*side,.046f),.154f,.043f,.014f,0x968F87);
                }
            }
        }
    }
}
