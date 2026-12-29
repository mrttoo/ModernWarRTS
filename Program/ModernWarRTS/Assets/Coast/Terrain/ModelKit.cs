#if UNITY_EDITOR
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public static class SceneryKit
    {
        public static GameObject Create(string name, Material paint) =>
            new Landscape(name=="Pier"?10:name=="Beach"||name=="Palm"?8:3).Kit(name,paint);
    }
    internal sealed partial class Landscape
    {
        // Same prop builders as the live stage, assembled on small exportable terrain tiles.
        public GameObject Kit(string name,Material mat)
        {
            var root=new GameObject(name);
            var zero=Vector3.zero;
            switch(name)
            {
                case "House":House(zero,1,0);break;
                case "Crane":Crane(zero,1,1);break;
                case "Palm":Palm(zero,1.3f);break;
                case "Pine":Pine(zero,1.58f);break;
                case "Crate":Crate(zero,.5f,0);break;
                case "Container":Cargo(zero,0x215fa8);break;
                case "Sign":TrailSign(zero);break;
                case "Fence":Fence(P(-.8f,0),P(.8f,0),true);break;
                case "Rock":RockGroup(zero,.57f);break;
                case "Bridge":Viaduct();break;
                case "Meadow":Meadow();break;
                case "River":Ford();break;
                case "Beach":Beach();break;
                case "Pier":Pier();break;
                case "City":HighRise(zero,1,2.3f,0x2574BA);break;
                case "Canopy":Canopy(zero,1.55f);break;
                case "FrostPine":FrostPine(zero,1.65f);break;
                case "Mesa":Mesa(zero,1.45f);break;
            }
            var mesh=scenery.AddTo(root,mat,true,true);
            var c=mesh.bounds.center;
            root.transform.GetChild(0).localPosition=new Vector3(-c.x,-mesh.bounds.min.y,-c.z);
            return root;
        }
        void Patch(float x0,float x1,float z0,float z1,float y,int color)
        {
            scenery.Quad(P(x0,z0,y),P(x0,z1,y),P(x1,z1,y),P(x1,z0,y),Tint(color));
        }
        void Bed(float x,float z,float width,float depth,int color)
        {
            Box(P(x,z,-.204f),width,.35f,depth,0x965831);
            Box(P(x,z,-.037f),width+.016f,.072f,depth+.016f,color);
            for(int i=-1;i<=1;i+=2)
            {
                var front=P(x,z+depth*.5f*i);
                var flank=P(x+width*.5f*i,z);
                for(int k=0;k<3;k++)
                {
                    float y=-.098f-.108f*k;
                    int layer=k==0?0xC18550:k==1?0x9A5D38:0x704437;
                    for(int j=0;j<12;j++)
                    {
                        float t=(j+.5f)/12-.5f;
                        float d=.017f+.019f*Abs(Sin(3.7f*j+k));
                        Box(front+P(t*width,0,y),width*.082f,.102f,d,layer);
                        Box(flank+P(0,t*depth,y),d,.102f,depth*.082f,layer);
                    }
                }
            }
        }
        void Foam(float x,float z,float y,float r)
        {
            for(int i=0;i<96;i++)
            {
                var q=P(x+R(-r,r),z+R(-1.92f,1.92f),y+.007f);
                Box(q,R(.029f,.089f),.008f,R(.032f,.154f),i%3==0?0xdeffff:0x4adce8,R(-1,1));
            }
        }
        void Meadow()
        {
            Bed(0,0,4,4,0x8db52a);
            Vector3 Curve(float t,float w)=>P(.58f*Sin(t*1.34f)+w,t,.011f);
            for(int i=0;i<32;i++){
                float a=i*.125f-2,b=a+.125f;
                void Stripe(float p,float q,int rgb)=>scenery.Quad(Curve(a,p),Curve(b,p),Curve(b,q),Curve(a,q),Tint(rgb));
                Stripe(-.62f,-.57f,0xffedcd);Stripe(.57f,.62f,0xffedcd);
                Stripe(-.57f,-.023f,0x534e53);Stripe(.023f,.57f,0x534e53);
                Stripe(-.023f,.023f,i%4<2?0xfff2cf:0x534e53);
                if(i%4==0)Fence(Curve(a,-.83f),Curve(a+.5f,-.83f),true);
                for(int k=-1;k<=1;k+=2)
                {
                    Beam(Curve(a,.647f*k),Curve(b,.647f*k),.039f,.028f,i%2==0?0xB1A38C:0xCFBFA5);
                    if(i%2==0)Shingle(Curve(a,.758f*k),.139f,0xAAA486,0xC5B297);
                    LeafSpray(Curve(a,.95f*k),.139f,a,0x5E9429,6);
                }
                if(i%8==3)Beacon(Curve(a,.81f),.39f);
                int sign=i%2==0?1:-1;
                Grass(Curve(a,sign*.72f),.12f,true);
                if(i%3==2)Bush(P(sign*1.62f,a),R(.13f,.26f));
            }
            Pine(P(-1.59f,1.5f),1.7f); Pine(P(-1.18f,1.01f),1.26f); Pine(P(-1.67f,.59f),1.42f);
            Pine(P(1.46f,-.19f),1.06f);RockGroup(P(-1.4f,.06f),.41f);RockGroup(P(1.22f,-1.24f),.45f);
        }
        void Ford()
        {
            Bed(6.4f,0,1.44f,4,0x80ab2f);Bed(9.6f,0,1.44f,4,0x80ab2f);
            Box(P(8,0,-.327f),1.8f,.174f,4,0x0cc2d1);Foam(8,0,-.24f,.836f);
            Viaduct();
            Patch(5.68f,10.32f,-.69f,.69f,.016f,0x5e5958);
            for(int i=0;i<9;i++)Patch(5.74f+i*.51f,6.04f+i*.51f,-.027f,.027f,.02f,0xfff0cc);
            foreach(int side in new[]{1,-1}){
                for(int k=0;k<12;k++)
                {
                    var q=P(8+side*.899f,(k/6==0?1:-1)*(.872f+(k%6)*.189f));
                    LeafSpray(q,.182f,k,0x92AC2B,8);
                    Shingle(q,.159f,0xAF9774,0x77685D);
                    OutcropLayers(q-Up*.184f,.141f,.117f,.196f,k,0x9B8773,0xC3B79F);
                }
                Pine(P(8+side*1.8f,1.47f),1.46f);
                Bush(P(8+side*1.84f,-1.46f),.26f);
                Bush(P(8+side*1.62f,1.16f),.186f);
                for(int j=0;j<7;j++)Grass(P(8+side*(1.38f+.119f*j),-.94f-.14f*Sin(j)),.128f,true);
                for(int k=0;k<4;k++)
                {
                    var at=P(8+side*1.06f,(k<2?-1:1)*(1.09f+.57f*(k%2)));
                    RockGroup(at,.279f);Grass(at+P(.2f*side,0),.16f,true);
                }
            }
        }
        void Beach()
        {
            Bed(-.54f,0,2.92f,4,0xf8c276);
            Box(P(1.46f,0,-.225f),1.08f,.31f,4,0x16cec8);Foam(1.46f,0,-.07f,.51f);
            for(int i=0;i<37;i++){
                float z=i*.1f-1.79f;
                foreach(int s in new[]{-1,1}) Box(P(-.17f+.29f*Sin(z*2)+s*.21f,z,.009f),.129f,.009f,.068f,0xd9974b,.4f*Cos(z*2));
                if(i%2==0)Jewel(P(.948f,z,-.041f),.062f,.028f,.087f,0xe5ffff,5);
                if(i%2==0)Shingle(P(.746f+.064f*Sin(i),z),.131f,0xFFF0C1,0xCC965E);
                if(i%6==2)Drift(P(.302f,z),1.25f,false);
            }
            for(int i=0;i<4;i++){
                var p=P(-1.4f,i*.94f-1.43f);
                Palm(p,i%2==0?1.68f:.92f);RockGroup(p,.259f);Fern(p+P(.26f,-.11f),.38f);
                for(int j=0;j<4;j++)Jewel(p+P(.4f,j*.1f,.18f),.061f,.068f,.061f,0xff5631,6);
            }
            Palm(P(.62f,1.46f),1.15f);RockGroup(P(.81f,-1.42f),.33f);
        }
        void Pier()
        {
            Box(P(0,.4f,-.27f),4,.514f,3.2f,0x75695d);
            for(int x=0;x<8;x++)for(int z=0;z<6;z++)
                Box(P(-1.75f+x*.5f,-.915f+z*.53f,-.012f),.492f,.039f,.522f,0xcdb39c);
            Box(P(0,-1.6f,-.465f),4,.136f,.8f,0x1787a6);
            for(int j=0;j<54;j++)
                Box(P(R(-1.84f,1.84f),R(-1.94f,-1.36f),-.395f),R(.042f,.24f),.007f,.031f,
                    j%6==0?0x87e6ed:0x219fc0,R(-.28f,.28f));
            for(int i=0;i<22;i++)Box(P(-1.91f+i*.182f,-1.19f,-.012f),.18f,.1f,.121f,i%2==0?0x232532:0xffc233);
            for(int i=0;i<3;i++){
                float x=(i-1)*1.51f;
                Tube(P(x,-.979f),P(x,-.979f,.176f),.069f,.063f,0xdc840c,10);
                Tube(P(x,-.979f,.176f),P(x,-.979f,.238f),.112f,.095f,0xffc111,10);
                var centre=P(x,-1.287f,-.206f);
                for(int j=0;j<12;j++){
                    Vector3 Point(int k)=>centre+P(Cos(k*PI/6)*.155f,0,Sin(k*PI/6)*.155f);
                    Shaft(Point(j),Point(j+1),.048f,.048f,0x202230,7);
                }
                for(int k=-1;k<=1;k+=2)
                    Shaft(P(x+.09f*k,-1.27f,-.076f),P(x+.138f*k,-1.188f,.02f),.017f,.016f,0x879196,7);
                for(int k=0;k<8;k++)
                {
                    var point=P(x,-.979f,.01f)+Axis(k*PI/4)*.113f;
                    Tube(point,point+Up*.033f,.016f,.012f,0x536073,6);
                }
                Tube(P(x,-.979f,.008f),P(x,-.979f,.034f),.14f,.123f,0x536073,12);
            }
            for(int i=-1;i<=1;i+=2)
            {
                Beacon(P(i*1.832f,-.628f),.482f);
                for(int k=0;k<7;k++)
                    Box(P(i*(.271f+.178f*k),-.33f,.01f),.129f,.011f,.047f,0xF2E8C9);
                for(int j=0;j<6;j++)
                    Box(P(i*(.211f+.293f*j),-1.207f,-.202f),.159f,.262f,.044f,0x524F54);
            }
            Cargo(P(-.98f,1.31f),0x2159a8);Cargo(P(-1,.518f),0x297bdd);
            Cargo(P(.634f,1.24f),0xd03427);Crate(P(1.38f,.22f),.62f,.1f);Crate(P(.73f,.17f),.4f,0);
        }
    }
}
#endif
