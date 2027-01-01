using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        internal const float ChartSeaRadius=3.4f;

        internal Mesh WarGrove(GameObject parent,Material paint,int variant)
        {
            if(variant==0)Palm(Vector3.zero,1.388f);
            else if(variant==1)
            {
                Jewel(P(-.191f,.27f),.6f,.886f,.511f,Stone());
                Jewel(P(.408f,-.19f),.261f,.357f,.331f,Stone());
            }
            else Orchard(P(-.23f,.119f),.811f);
            Bush(P(.133f,-.134f),.363f);
            Fern(P(-.241f,-.255f),.314f);
            Grass(P(.372f,-.325f),.164f,true);
            return scenery.AddTo(parent,paint,true);
        }

        // The same shoreline mask, wind texture and wave shader as the campaign.
        // Coordinates are cell centres, positive row towards the camera.
        public GameObject WarShore(Material paint,WarGeography front,int scene)
        {
            var island=new GameObject("청람 제도");
            bool chart=scene==1&&front!=null;
            if(chart)WarIslands(front,island,paint);
            else
            {
                if(scene==4)WarPier();
                else WarIsland(scene==2,scene==3);
                island.AddComponent<FieldResources>().Props=scenery.AddTo(island,paint,true);
            }
            var sea=new GameObject("연안 파도");
            sea.transform.SetParent(island.transform,false);
            var water=sea.AddComponent<FieldResources>();
            // Shore distance is baked at regional scale; the animated crests
            // remain small enough not to overtop ports, beaches or bridges.
            SeaMaterial(water,chart?9f:1.15f);
            if(chart)
            {
                SeaWaves.Configure(ChartSeaRadius);
                water.Ground.SetFloat("_GlintStrength",.19f);
                water.Ground.SetFloat("_Archipelago",1);
            }
            var surface=new Batch();
            // Bounded grid: 96 cells cover the islands and a coarse exterior
            // band extends well beyond the widest rotated overview.
            int start=chart?-62:-38,stop=chart?62:53;
            float Edge(int n)
            {
                if(!chart)return n;
                float half=WarFront.MapCenter*WarView.ChartScale;
                int d=Abs(n);
                return Sign(n)*(Min(48,d)*(half+32)/48+Max(0,d-48)*100);
            }
            var offset=chart?P(1,-1)*(WarFront.MapCenter*WarView.ChartScale):Vector3.zero;
            for(int x=start;x<stop;x++)for(int z=start;z<stop;z++)
            {
                float l=Edge(x),r=Edge(x+1),f=Edge(z),b=Edge(z+1);
                surface.Quad(offset+P(l,f,-.216f),offset+P(l,b,-.216f),
                    offset+P(r,b,-.216f),offset+P(r,f,-.216f),Tint(0xffffff));
            }
            // ChartSea uses UV.y=0 for the bright rim around individual campaign
            // hexes. This sea is continuous; keep refraction and waves, omit the rim.
            water.Surface=surface.AddTo(sea,water.Ground,false,true);
            var uv=water.Surface.uv;
            for(int i=0;i<uv.Length;i++)uv[i].y=1;
            water.Surface.uv=uv;
            water.Surface.UploadMeshData(true);
            return island;
        }

        // Simple broad faces survive chart zoom. These clusters stay in the
        // island draw call rather than creating a renderer for every sapling.
        void WarCrown(Vector3 p,float w,float h,int color)
        {
            var tip=p+Up*h;
            var angle=R(0,6);
            var low=p+Axis(angle)*w*.72f;
            var mid=p+Axis(angle)*w+Up*.43f*h;
            var shoulder=p+Axis(angle)*w*.62f+Up*.76f*h;
            for(int j=1;j<=6;j++)
            {
                var d=Axis(angle-j*PI/3)*w;
                var a=p+d*.72f;var b=p+d+Up*R(.31f,.59f)*h;var c=p+d*.62f+Up*R(.69f,.86f)*h;
                scenery.Quad(low,a,b,mid,Tint(color,.65f));
                scenery.Quad(mid,b,c,shoulder,Tint(color,R(.83f,1)));
                scenery.Tri(shoulder,c,tip,Tint(color,1.14f));
                low=a;mid=b;shoulder=c;
            }
        }

        void WarCopse(Vector3 p,float size,int count)
        {
            for(int i=0;i<count;i++)
            {
                var root=p+Axis(2.4f*i)*Sqrt(i)*size*.39f;
                var r=R(.25f,.49f)*size;
                var crown=root+Up*(i==0?.47f:.23f)*r;
                Tube(root,crown+Up*r*.43f,.153f*r,.117f*r,0x654134,5);
                if(i%4==1)
                {
                    for(int j=0;j<3;j++)
                    {
                        var tip=crown+Up*r*(j*.68f);
                        Tube(tip,tip+Up*r*1.58f,r*(1-j*.16f),0,j==0?0x1c582f:j==1?0x3c8d27:0x78b81a,6);
                    }
                }
                else
                {
                    int leaf=i%4==2?0x4e9d26:i%5==3?0xdb9c23:i%5==4?0x84b616:0x78b02b;
                    WarCrown(crown,r,r*R(1.54f,2.1f),leaf);
                    WarCrown(root+P(.44f,-.65f)*r,.57f*r,1.03f*r,0x9bca23);
                }
            }
        }

        void WarQuay(float left,float right,float z,int side)
        {
            int sections=RoundToInt(right-left);
            for(int j=0;j<sections;j++)
            {
                float x=left+j+.5f;
                var p=P(x,z);
                Box(p,.996f,.306f,1.936f,0xb8ac9e);
                Box(p+P(0,.946f*side,.081f),.992f,.182f,.164f,MetalBlue);
                Box(p+P(0,.847f*side,.162f),.945f,.018f,.058f,0xffe9ad);
                for(int k=0;k<3;k++)
                    Box(p+P((k-1)*.284f,.94f*side,.191f),.168f,.031f,.127f,0xffb314,.32f);
                var rubber=p+P(.29f,1.043f*side,-.054f);
                Box(rubber,.176f,.452f,.143f,0x28364a);
                Tube(rubber+Up*.218f,rubber+Up*.322f,.073f,.054f,0x364051);
                Tube(rubber+Up*.322f,rubber+Up*.367f,.077f,.093f,0xffc12d);
                if(j%3==0)
                {
                    var lamp=p+P(-.367f,.752f*side,.163f);
                    Box(lamp+Up*.39f,.053f,.78f,.053f,0x364155);
                    Box(lamp+Up*.792f,.111f,.188f,.111f,0xffdb73);
                    Box(lamp+Up*.906f,.153f,.054f,.142f,0x263756);
                }
            }
            Bank(P(left,z+side*1.027f),P(right,z+side*1.027f));
        }

        void WarPier()
        {
            // Keep the approach clear so the survivors actually march out of the gate.
            Box(P(13.7f,-26,-.247f),9.4f,.49f,36,0x8fab48);
            Box(P(8.96f,-26,-.185f),.303f,.47f,36,0xc4afa2);
            Bank(P(8.83f,-8),P(8.83f,-44));
            Bank(P(9,-8),P(17,-8));
            WarHighway(P(11.52f,-8),P(11.52f,-44),3.17f,false,false);
            for(int n=0;n<12;n++)
            {
                Box(P(13.176f,-10-n,.087f),.154f,.172f,.967f,n%2==1?0xf2c053:0x485065);
                Box(P(9.947f,-10-n,.051f),.092f,.032f,.821f,0xffbf36);
                if(n%2==1)Box(P(11.524f,-10-n,.039f),.075f,.022f,.907f,0xffefcc);
            }
            WarQuay(6,10,-9.27f,-1);
            Cargo(P(7.44f,-9.16f,.154f),0xdf9623);
            Crane(P(6.55f,-9.17f,.154f),.914f,1);
            // Keep the strip nearest the low return camera free of tall silhouettes.
            for(int i=0;i<13;i++)
            {
                var a=P(8.9f,-8.3f-i,-.16f);
                Jewel(a,.46f,.57f,.561f,Stone());
                Bush(a+P(.37f,-.138f,.16f),.376f);
                var b=P(14.65f,-8.3f-i);
                if(i<8&&i%4==0)Palm(b+P(1.246f,0),1.923f);
                if(i%3==0)
                {
                    var ridge=b+P(1.384f,.161f);
                    RockGroup(ridge,1.058f);
                    Bush(ridge+P(.614f,.341f),.867f);
                }
                Jewel(b,.532f,.466f,.54f,Stone());
                Fern(b+P(-.485f,-.138f),.346f);
                Box(b+P(-1.32f,0,.122f),.145f,.218f,1f,0xc6bca5);
                if(i%2==1)continue;
                Box(a+P(.76f,0,.398f),.152f,1.096f,.155f,0xe2d7cb);
                Box(a+P(.76f,0,.891f),.192f,.18f,.183f,0xffcb52);
                Box(a+P(.76f,-1,.642f),.086f,.115f,2.02f,0xf6e4bd);
                Box(a+P(.76f,-1,.364f),.07f,.104f,2.02f,MetalBlue);
                Box(a+P(.76f,-1,.211f),.38f,.244f,2.02f,0xa8a19a);
                if(i<8&&i%4==2)WarCopse(b+P(.135f,.433f),.896f,5);
            }
            Palm(P(9.526f,-9.67f),1.836f);
        }

        // Cut the same signed shore used by the radar through a regular
        // triangulation. Adjacent regions share the exact waterline vertices.
        void WarIslands(WarGeography map,GameObject parent,Material paint)
        {
            const float scale=WarView.ChartScale;
            Vector3 Place(Vector2 p)=>P(p.x*scale,-p.y*scale);
            void Region(string name)
            {
                var region=new GameObject(name);
                region.transform.SetParent(parent.transform,false);
                region.AddComponent<FieldResources>().Props=scenery.AddTo(region,paint,true);
                scenery.Clear();
            }
            void Patch(Vector3 a,Vector3 b,Vector3 c,float da,float db,float dc,Color32 grass)
            {
                if(da>=0&&db>=0&&dc>=0){scenery.Tri(a,b,c,grass);return;}
                if(Max(da,Max(db,dc))<-5)return;
                var sand=Tint(0xf5d38a,R(.95f,1.04f));
                if(da<0&&db<0&&dc<0){scenery.Tri(a,b,c,sand);return;}
                // Rotate so the lone corner is A. Its two incident edges
                // intersect sea level. Keep the winding of both polygons.
                if((da>=0)==(db>=0)){(a,b,c)=(c,a,b);(da,db,dc)=(dc,da,db);}
                else if((da>=0)==(dc>=0)){(a,b,c)=(b,c,a);(da,db,dc)=(db,dc,da);}
                Vector3 Cut(Vector3 other,float d)
                {
                    var p=Vector3.Lerp(a,other,da/(da-d));
                    p.y=0;
                    return p;
                }
                var l=Cut(b,db);var r=Cut(c,dc);
                scenery.Tri(a,l,r,da>=0?grass:sand);
                scenery.Quad(l,b,c,r,da>=0?sand:grass);
                if((l-r).sqrMagnitude<.001f)return;
                Bank(l,r);
                var mid=(l+r)*.5f;
                if(map.Clearance(mid.x/scale,-mid.z/scale)<2)return;
                float cliff=PerlinNoise(mid.x*.068f+3,mid.z*.068f);
                if(cliff>.56f)
                {
                    float radius=Min(1.77f,(r-l).magnitude*R(1,1.52f));
                    if(radius>.6f)WarCrown(mid-Up*.2f,radius,radius*R(1.19f,2.35f),0x928679);
                    return;
                }
                if(rng.Next(4)!=0)return;
                float width=R(.36f,1.21f);
                Jewel(mid-Up*.16f,width,R(.35f,1.26f)*width,width*.79f,Stone(),6);
            }
            // One mesh per local region for frustum culling on inspection.
            const int chunk=28;
            for(int v=0;v<WarGeography.Cells;v+=chunk)
            for(int u=0;u<WarGeography.Cells;u+=chunk)
            {
                int x0=WarGeography.Map(u),y0=WarGeography.Map(v);
                int right=WarGeography.Map(u+chunk),bottom=WarGeography.Map(v+chunk);
                bool empty=true;
                const int step=WarGeography.Step;
                Vector3 Vertex(int x,int y,float d)
                {
                    // Break up the visible grid inland. Keep coastal samples
                    // fixed so the radar outline and port alignment stay exact.
                    float drift=Clamp01((d-4)*.2f);
                    float dx=Sin(x*2.63f+y*1.43f)*drift;
                    float dy=Cos(y*4.73f-x*3.52f)*drift;
                    return P((x+dx)*scale,-(y+dy)*scale,Min(0,d)*.068f);
                }
                for(int y=y0;y<bottom;y+=step)
                for(int x=x0;x<right;x+=step)
                {
                    float da=map.Shore(x,y),db=map.Shore(x+step,y);
                    float dc=map.Shore(x+step,y+step),dd=map.Shore(x,y+step);
                    if(Max(Max(da,db),Max(dc,dd))<-5)continue;
                    empty=false;
                    var a=Vertex(x,y,da);var b=Vertex(x+step,y,db);
                    var c=Vertex(x+step,y+step,dc);var d=Vertex(x,y+step,dd);
                    float moisture=PerlinNoise(x*.012f+17,y*.012f+19);
                    float light=.944f+.128f*PerlinNoise(x*.051f,y*.051f);
                    float zone=moisture*116;
                    Color wash=Color.Lerp(Tint(0x90ad3b,light),Tint(0x61af49,light),SmoothStep(0,1,(x+zone-410)/215));
                    wash=Color.Lerp(wash,Tint(0xa5bd42,light),SmoothStep(0,1,(y-zone-566)/171));
                    wash=Color.Lerp(wash,Tint(0x578334),SmoothStep(0,.74f,(map.Ridge(x,y)+12)*.04f));
                    Color tone=Color.Lerp(wash,Tint(0x367c3c),SmoothStep(0,.64f,(moisture-.38f)*2.27f));
                    var other=tone*R(.967f,1.039f);other.a=1;
                    if(((x^y)&step)==0){Patch(a,b,c,da,db,dc,tone);Patch(a,c,d,da,dc,dd,other);}
                    else {Patch(a,b,d,da,db,dd,tone);Patch(b,c,d,db,dc,dd,other);}
                }
                if(empty)continue;
                // Position groves, crags and farms in continuous belts, away
                // from the centre of each building and its transport lanes.
                var farms=new System.Collections.Generic.List<Vector3>();
                for(int i=0;i<165;i++)
                {
                    float x=R(x0,right),y=R(y0,bottom);
                    float shore=map.Shore(x,y);
                    if(shore<2)continue;
                    float room=map.Clearance(x,y);
                    if(room<2.3f)continue;
                    var foot=P(x*scale,-y*scale);
                    float wood=WarGeography.Wood(x,y);
                    float height=map.Ridge(x,y);
                    if(((height>0&&i%5!=0)||(shore<6&&wood>.55f))&&room>5)
                    {
                        float size=Min(Min(room*.42f,shore*.44f),R(2.2f,4.36f));
                        WarPeak(foot,size,size*R(1.12f,1.73f)*(1+.75f*Clamp01(height/27)),y<350);
                    }
                    else if(wood>.45f||shore<7&&wood>.3f||height>0)
                    {
                        float size=Min(Min(room*.36f,shore*.4f),R(1.66f,3.32f));
                        if(size>1)WarCopse(foot,size,wood>.63f?5:3);
                    }
                    else if(wood<.34f&&room>10&&shore>11&&i%4==0)
                    {
                        bool open=true;
                        foreach(var farm in farms)if((farm-foot).sqrMagnitude<68){open=false;break;}
                        if(open){WarFields(foot,Axis(4*wood+.002f*x+.66f*Sin(.18f*y)),y>710?1:0);farms.Add(foot);}
                    }
                    else if(i%4==0)WarCrown(foot,R(.48f,1.08f),R(.84f,1.62f),0x81ad32);
                }
                Region("전략 지형");
            }

            int count=0;
            foreach(var (line,bridge) in map.Roads)
            {
                for(int leg=1;leg<line.Length;leg++)
                {
                    var a=line[leg-1];var b=line[leg];
                    bool crossing=bridge;
                    int steps=CeilToInt(Vector2.Distance(a,b)/3);
                    for(int i=0;i<=steps&&!crossing;i++)
                    {
                        var p=Vector2.Lerp(a,b,i/(float)steps);
                        if(map.Shore(p.x,p.y)<0)crossing=true;
                    }
                    // Overlap the deck ends at bends so there are no seams.
                    var lap=(b-a).normalized*.24f;
                    WarHighway(Place(a-lap),Place(b+lap),crossing?1.36f:1.16f,crossing,spacing:3.8f);
                }
                if(++count%16==0)Region("도로와 교량");
            }
            void Dock(Vector2 point,bool large)
            {
                var p=Place(point);
                float width=large?7:5,depth=scale*(large?21:18);
                WarQuay(p.x-width,p.x+width,p.z-depth,-1);
                Crane(p+P(-width*.61f,-depth,.155f),large?2.4f:1.75f,1);
                Cargo(p+P(1.7f,-depth,.155f),0xe77f27);
                Cargo(p+P(3.5f,-depth,.155f),0x2365a4);
                WarHighway(p,p+P(0,-depth),1.73f,false);
            }
            foreach(var p in map.Ports)Dock(p,false);
            foreach(var p in map.Harbours)Dock(p,true);
            // Link the last road junction to the ferry. Stop the pier just
            // past the sampled waterline, leaving the anchorage clear.
            foreach(var (beach,berth) in map.Approaches)
            {
                Vector2 dry=beach,wet=berth;
                for(int i=0;i<9;i++)
                {
                    var mid=(dry+wet)*.5f;
                    if(map.Shore(mid.x,mid.y)>0)dry=mid;
                    else wet=mid;
                }
                var edge=Place(dry);
                var dir=(Place(berth)-edge).normalized;
                var side=Vector3.Cross(dir,Up);
                var begin=edge-dir*.85f;
                var end=edge+dir*Min(2.35f,Vector3.Distance(Place(berth),edge)*.65f);
                WarHighway(Place(beach),begin,1.22f,false,spacing:3.8f);
                Beam(begin,end,1.88f,.18f,0x805335);
                for(int i=0;i<10;i++)
                {
                    var q=Vector3.Lerp(begin,end,(i+.5f)*.1f)+Up*.104f;
                    Beam(q-side*.94f,q+side*.94f,Vector3.Distance(begin,end)*.092f,.04f,i%3==0?0xe0b172:0xc88a55);
                }
                for(int i=0;i<6;i++)
                {
                    var q=Vector3.Lerp(begin,end,i/2*.5f)+side*(i%2==0?-.89f:.89f);
                    Tube(q-Up*.8f,q+Up*.31f,.095f,.085f,0x33465b,6);
                    Tube(q+Up*.31f,q+Up*.381f,.11f,.11f,0xffc12d,6);
                }
            }
            Region("군항과 부두");
        }

        void WarPeak(Vector3 foot,float radius,float height,bool highlands)
        {
            // Off-axis peaks and a broken snowline keep the silhouettes distinct.
            float angle=R(0,2*PI);
            var crest=foot+Axis(angle)*radius*.36f+Up*height;
            bool snow=highlands&&height>6.35f;
            var a=foot+Axis(angle)*radius;
            var b=Vector3.Lerp(a,crest,.47f);
            var c=Vector3.Lerp(a,crest,.79f);
            for(int i=1;i<=7;i++)
            {
                var u=foot+Axis(angle-i*2*PI/7)*radius*(i==7?1:R(.74f,1.19f));
                var v=Vector3.Lerp(u,crest,i==7?.47f:R(.3f,.56f));
                var w=Vector3.Lerp(u,crest,i==7?.79f:R(.64f,.89f));
                scenery.Quad(a,u,v,b,Tint(0x626554,R(.82f,1.07f)));
                scenery.Quad(b,v,w,c,Tint(highlands?0x86868a:0x958575,R(.83f,1.1f)));
                scenery.Tri(c,w,crest,Tint(snow?0xf6faff:0xc0af94,R(.84f,1.08f)));
                a=u;b=v;c=w;
            }
        }

        void WarFields(Vector3 p,Vector3 axis,int country)
        {
            var row=Vector3.Cross(axis,Up);
            void Strip(float left,float right,float height,int color)
            {
                var a=p+axis*left+Up*height;
                var b=p+axis*right+Up*height;
                scenery.Quad(a-row,a+row,b+row,b-row,Tint(color));
            }
            Strip(-2.82f,2.82f,.01f,0x926736);
            int crop=country==1?0xeebe48:0xb6d561;
            for(int i=-4;i<=4;i++)Strip(i*.62f-.243f,i*.62f+.243f,.032f,i%3==0?0xe2cb65:crop);
            var shed=p+axis*3.28f;
            Box(shed+Up*.464f,1.273f,.927f,1.312f,0xead7a8);
            Box(shed+Up*.965f,1.394f,.19f,1.433f,0xb65537);
        }

        void WarCay(Vector3 p,float size,int index)
        {
            float r=size;
            for(int j=0;j<16;j++)
            {
                float t=-j*PI/8;
                var a=p+Axis(t)*r;
                r=j==15?size:R(.85f,1.074f)*size;
                var b=p+Axis(t-PI/8)*r;
                scenery.Tri(p,a,b,Tint(0x8db647,R(.86f,1.075f)));
                var tide=a+(a-p)*.12f-Up*.33f;
                var sand=b+(b-p)*.12f-Up*.33f;
                scenery.Quad(a,tide,sand,b,Tint(0xf8d594));
                Bank(a,b);
                if(j%4==1)Jewel(a-Up*.133f,.359f,R(.331f,.671f),.317f,Stone());
                if(j==3||j==7||j==12)WarCopse(Vector3.Lerp(a,p,.141f),.756f,3);
                if(j==14&&index%2==0)WarCrown(a,.513f,.827f,0x8d897d);
            }
        }

        void WarIsland(bool front,bool raid)
        {
            float start=front?3.64f:-.55f;
            float end=raid?24.4f:20.18f;
            // A tessellated meadow and wet sand apron with broken granite around
            // the perimeter. Only visual decoration is outside the build bounds.
            for(int x=-2;x<26;x++)for(float y=start;y<end;y+=1f)
            {
                var a=P(x,-y); var b=a+Vector3.right;
                var c=a-Vector3.forward;var d=b-Vector3.forward;
                int ground=front&&x>=15&&y<11?0xb8aa91:0x93be2f;
                float value=.719f+.435f*PerlinNoise(x*.251f,y*.286f);
                scenery.Tri(a,b,c,Tint(ground,R(.975f,1.02f)*value));
                scenery.Tri(b,d,c,Tint(ground,R(.978f,1.03f)*value));
                // Fine meadow mottling is batched with the island mesh, below
                // pavement and placement markers. Keep the terrain seed stable.
                if(ground==0x93be2f)
                {
                    for(int i=0;i<6;i++)
                    {
                        float seed=x*187.2f+y*13.59f+i*126.761f;
                        var v=a+P(.49f+.44f*Sin(seed),-.492f+.432f*Cos(seed*2.31f),.003f);
                        var tangent=Axis(seed)*(.022f+.018f*(i%3));
                        scenery.Tri(v+tangent,v-tangent,v+Vector3.Cross(tangent,Up)*.75f,
                            Tint(i%3==0?0xc7d74f:0x74a539,value));
                    }
                }
                if(rng.Next(2)==0)Grass(a+P(R(0,1),R(-1,0)),R(.088f,.139f),false);
            }
            float south=start+Ceil(end-start);
            void Edge(Vector3 a,Vector3 b,Vector3 offset,int count)
            {
                var prev=a;
                var outer=prev+offset-Up*.347f;
                for(int j=1;j<=count;j++)
                {
                    var next=Vector3.Lerp(a,b,(float)j/count);
                    var beach=next+offset*R(.626f,1.447f)-Up*.347f;
                    scenery.Quad(prev,outer,beach,next,Tint(0xeec38a,R(.932f,1.072f)));
                    scenery.Quad(next,beach,outer,prev,Tint(0xeec38a));
                    Bank(prev+offset*.54f,next+offset*.54f);
                    bool port=prev.z>=-start-.1f&&prev.x>1&&prev.x<22||
                        !front&&!raid&&prev.z<=-south+.1f&&prev.x>=2&&prev.x<=14;
                    if(!port)
                    {
                        var rock=prev+offset*.487f-Up*.211f;
                        float scale=R(.58f,1.18f);
                        Jewel(rock,scale,scale*R(.897f,1.836f),scale*.912f,Pick(0x928b80,0x827476,0xaba692));
                        Jewel(outer,.315f,.438f,.268f,0xb4aba4,6);
                        WarCopse(prev-offset*.261f,.814f,j%3+2);
                        if(j%3==0)
                        {
                            var surf=prev+offset*R(1.4f,1.9f)-Up*.276f;
                            WarCrown(surf,.431f,.656f,Stone());
                            Islet(surf,.287f);
                        }
                        if(j%5==1) Palm(prev-offset*.224f,R(1.23f,2.356f));
                        if(j%3==0) Fern(prev-offset*.316f,.641f);
                        if(j%8==2) Bush(prev-offset*.338f,.514f);
                    }
                    prev=next;outer=beach;
                }
            }
            Edge(P(-2,-start),P(26,-start),Vector3.forward,28);
            Edge(P(26,-south),P(-2,-south),Vector3.back,28);
            Edge(P(-2,-south),P(-2,-start),Vector3.left,20);
            Edge(P(26,-start),P(26,-south),Vector3.right,20);
            if(front)
            {
                // A wide S bend leaves the formation lawn and climbs to the port.
                Vector3 Path(float t)=>P(-2+28*t,-14.12f+4.643f*SmoothStep(0,1,(t-.244f)*2.36f)+.942f*Sin(11*t));
                WarBoulevard(Path);
                // Turn inland at the assembly lawn and follow the headland
                // to the capture point. Clearance leaves the entire 4x4 grid visible.
                Vector3 Turn(float t)=>P(7.93f+1.426f*Sin(t*5.69f)+1.978f*t,-13.77f+10.003f*t);
                WarBoulevard(Turn,.028f);
                for(int j=0;j<11;j++)
                {
                    var edge=P(-1.122f+1.251f*j,-4.38f+R(-.461f,.082f));
                    if(j>=1&&j<5){WarCopse(edge,.391f,2);continue;}
                    if(j==6||j==7)continue;
                    if(j==0)Palm(edge,1.421f);
                    else if(j==5)Palm(edge+P(-4.238f,.04f),1.159f);
                    else Jewel(edge,.725f,R(.53f,.924f),.57f,Stone());
                    WarCopse(edge+P(.57f,.117f),.823f,3);
                    if(j==9)continue;
                    Bush(edge-P(.226f,.338f),R(.265f,.541f));
                    Fern(edge-P(.543f,.667f),.464f);
                }
                for(int j=0;j<9;j++)
                {
                    var lip=P(R(10.81f,12.47f),-R(5.73f,7.08f));
                    if(j%4==0)Jewel(lip,.34f,.568f,.463f,Stone());
                    Fern(lip,.257f);
                }
                WarQuay(14,24,-4.084f,1);
                for(int x=15;x<=23;x++)
                {
                    Box(P(x,-6.54f,.019f),.952f,.038f,2.9f,0x9b9c97);
                    Box(P(x,-7.827f,.041f),.79f,.013f,.076f,0xffdf80);
                    Box(P(x,-6.578f,.041f),.038f,.013f,2.44f,0xe9d29e);
                }
                Crane(P(21,-4.2f,.153f),1.783f,-1);
                Cargo(P(22.19f,-4.1f,.153f),0xd53126);
                Cargo(P(22.5f,-4.25f,.716f),0x285bb8);
                Cargo(P(15.13f,-4.217f,.153f),0x215b9e);
                Cargo(P(16.59f,-4.221f,.153f),0xdcb740);
                Cargo(P(15.36f,-4.214f,.716f),0x972f2b);
                WarQuay(9,13,-3.224f,1);
                Crane(P(11.89f,-3.26f,.154f),1.01f,-1);
                Cargo(P(9.815f,-3.044f,.154f),0x9a382c);
                for(int i=0;i<11;i++)WarCopse(P(13.7f+i,-R(12.7f,13.83f)),1.12f,4);
                for(int i=0;i<24;i++)
                {
                    var point=P(R(1,23),-R(14.5f,19));
                    Jewel(point,.781f,R(.68f,1.259f),.78f,Stone());
                    Bush(point+P(-.64f,.112f),R(.439f,.71f));
                    Fern(point+P(.386f,.777f),R(.41f,.654f));
                    if(i%5==0)Palm(point+P(.68f,point.x<8?-3.2f:0),1.936f);
                    if(i%3==0)Fern(point+P(.357f,.58f),.721f);
                }
                for(int i=0;i<7;i++)WarCay(P(-8+7*i,6+R(0,3)),R(1.748f,3.306f),i);
            }
            else
            {
                WarHighway(P(11.5f,-3.217f),P(11.5f,-16.5f),1.33f,false);
                Vector3 Entry(float t)=>P(11.5f-SmoothStep(0,1,t)*(raid?3.5f:1.72f),-16.48f-t*(raid?8.58f:4.23f));
                WarBoulevard(Entry);
                WarHighway(P(1,-11.09f),P(23,-11.09f),1.131f,false);
                WarHighway(P(1,-16.49f),P(23,-16.49f),.94f,false);
                WarHighway(P(5.58f,-2.714f),P(5.58f,-16.49f),.888f,false);
                WarHighway(P(17.49f,-2.714f),P(17.49f,-16.49f),.89f,false);
                WarHighway(P(5.58f,-2.714f),P(17.49f,-2.714f),.862f,false);
                for(int i=0;i<7;i++)
                {
                    var west=P(-1.44f,-2.58f*i-2);
                    var east=P(24.92f,-2.83f*i-1);
                    WarCrown(west,1.32f,R(1.57f,3.48f),0x80777b);
                    WarCrown(east,1.29f,R(1.17f,2.95f),0x83777a);
                    WarCopse(west+P(.492f,-.77f),1.34f,7);
                    WarCopse(east+P(-.56f,-.8f),1.21f,6);
                }
                if(!raid)
                {
                    for(int j=0;j<18;j++)
                    {
                        var p=P(R(-2,26),R(6.793f,10.531f),-.32f);
                        Jewel(p,1.9f,R(1.35f,3.089f),1.364f,Stone());
                        WarCopse(p+P(0,-1f,.4f),1.817f,7);
                    }
                    WarQuay(5,19,1.294f,1);
                    Crane(P(7,1.246f,.154f),1.61f,1);
                    Cargo(P(16,1.259f,.154f),0x1859a7);
                    Cargo(P(17.531f,1.259f,.154f),0xcf7628);
                    // Secondary freight pier south of the construction boundary.
                    WarQuay(2,14,-20.72f,-1);
                    Crane(P(6,-20.685f,.154f),1.47f,1);
                    Cargo(P(3.31f,-20.67f,.154f),0x1b519e);
                    Cargo(P(4.76f,-20.694f,.154f),0xee9b0b);
                    Cargo(P(4.15f,-20.69f,.712f),0x264a93);
                    Cargo(P(12.38f,-20.796f,.154f),0xc15924);
                    WarCopse(P(1.47f,-19.83f),1,5);
                    WarCopse(P(14.8f,-19.83f),1.17f,7);
                    for(int i=0;i<5;i++) WarCay(P(i*7.3f-3,-R(26,29)),R(1.556f,2.772f),i);
                }
                else
                {
                    for(int i=0;i<34;i++)
                    {
                        var pos=P(R(0,6)+(i%2==0?17.7f:0),-R(20.39f,23.985f));
                        RockGroup(pos,R(.392f,.824f));
                        Bush(pos+P(.326f,.527f),.372f);
                        if(i%4==1)Palm(pos,1.412f);
                    }
                    Crane(P(1.75f,.723f,.1f),1.041f,-1);
                    Box(P(1.5f,.823f,-.052f),3.261f,.346f,1.655f,0xb6ab98);
                    Cargo(P(.711f,.771f,.107f),0xba3d21);
                }
                for(int i=0;i<18;i++)
                {
                    var at=P(i%2==0?-.666f:24.275f,-1-i*.977f);
                    if(i%4==0)Palm(at,1.527f);
                    else Bush(at,.408f);
                }
            }
        }

        void WarBoulevard(Func<float,Vector3> path,float lift=0)
        {
            Vector3 Edge(float t,float w)=>path(t)+Up*lift+Vector3.Cross((path(t+.001f)-path(t-.001f)).normalized,Up)*w;
            for(int i=0;i<44;i++)
            {
                float a=i/44f,b=(i+1)/44f;
                void Paint(float l,float r,float h,int color)=>scenery.Quad(Edge(a,l)+Up*h,Edge(a,r)+Up*h,Edge(b,r)+Up*h,Edge(b,l)+Up*h,Tint(color));
                Paint(-1.151f,1.151f,.012f,0xcaba97);
                Paint(-1.041f,1.041f,.022f,0x655966);
                Paint(.922f,.97f,.033f,0xfff8df);
                Paint(-.97f,-.922f,.033f,0xfff8df);
                if(i%2==1)Paint(-.029f,.029f,.031f,0xf7f2da);
                if(i%3!=1||i>10&&i<33||lift>0&&i<32)continue;
                var p=Edge(a,1.117f);
                var q=Edge(b+.029f,1.117f);
                Box(p+Up*.111f,.097f,.222f,.097f,MetalBlue);
                Box(q+Up*.111f,.097f,.222f,.097f,MetalBlue);
                Beam(p+Up*.191f,q+Up*.191f,.086f,.126f,0xfff8db);
                Box(p+Up*.256f,.122f,.082f,.121f,0xffac15);
                WarCopse(p+P(.252f,.39f),.432f,2);
            }
        }

        const int MetalBlue=0x59657a;
        void WarHighway(Vector3 a,Vector3 b,float width,bool bridge,bool bars=true,float spacing=.715f)
        {
            var across=Vector3.Cross((b-a).normalized,Up);
            float len=Vector3.Distance(a,b);
            int n=Max(1,RoundToInt(len/Max(width,spacing)));
            float h=.02f+(Abs(across.x)>Abs(across.z)?.01f:0);
            var rise=Up*h;
            Beam(a+rise-Up*.07f,b+rise-Up*.07f,width+.072f,.135f,0x6e686e);
            foreach(int dir in new[]{-1,1})
            {
                var p=rise+across*(width*.466f*dir);
                Beam(a+p,b+p,width*.043f,.016f,0xfff5d2);
                if(bridge)
                {
                    Beam(a+p+Up*.112f,b+p+Up*.112f,.058f,.087f,0xe4dcc8);
                    Beam(a+p-Up*.097f,b+p-Up*.097f,.098f,.062f,0x30405a);
                    if(len>4f)
                    {
                        // Twin pylons and suspension stays on the long island links.
                        Vector3 Post(float t)=>Vector3.Lerp(a,b,t)+p;
                        for(int k=0;k<2;k++)
                        {
                            var foot=Post(k==0?.274f:.726f);
                            float mast=Clamp(len*.09f,1,4.6f);
                            var top=foot+Up*mast;
                            Box(foot+Up*(mast*.5f-.18f),.194f,mast+.36f,.194f,0xe0d0bc);
                            Box(top,.232f,.26f,.232f,0x2755a9);
                            Box(top+Up*.249f,.14f,.238f,.14f,0xffbf24);
                            Beam(top,Post(k==0?.061f:.939f)+Up*.131f,.085f,.085f,0xffe09b);
                            Beam(top,Post(.5f)+Up*.217f,.085f,.085f,0xffe09b);
                        }
                    }
                }
            }
            for(int i=0;i<n;i++)
            {
                var mid=Vector3.Lerp(a,b,(i+.5f)/n);
                var line=(b-a)*(.23f/n);
                Beam(mid+rise-line,mid+rise+line,width*.032f,.014f,0xfef5de);
                if(bridge)
                {
                    Tube(mid-Up*.724f,mid,.118f,.078f,0xa39789,6);
                    foreach(int dir in new[]{-1,1})
                        Box(mid+across*(width*.47f*dir)+Up*.07f,.038f,.187f,.038f,0xfcf4d9);
                }
                else if(bars && i%3==1 && width>.7f)
                {
                    var lip=mid+across*((i%2==1?1:-1)*(width*.5f+.151f));
                    Box(lip+Up*.163f,.065f,.32f,.065f,MetalBlue);
                    Box(lip+Up*.36f,.082f,.094f,.082f,0xffcf59);
                }
            }
        }
    }
}
