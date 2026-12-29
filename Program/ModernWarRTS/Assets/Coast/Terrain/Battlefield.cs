using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Coast
{
    /// <summary>Builds a deterministic diorama with two draw batches, floor and props.</summary>
    public static class Battlefield
    {
        public static GameObject Create(int stage, Material mat)
        {
            return new Landscape(stage).Build(mat);
        }
    }

    internal sealed partial class Landscape
    {
        readonly int stage;
        readonly System.Random rng;
        Batch scenery = new Batch(true);
        readonly Batch floor = new Batch();
        static readonly Vector3 Up = Vector3.up;
        const float Land = -.009f;
        const float Sea = -.035f;
        internal const float StageWater = -.048f;
        const float River = -.38f;
        bool Coast => stage >= 6;
        bool Bridge => Stages.Get(stage).board.river!=0;
        bool Tropics => stage >= 5 && stage < 10;

        public Landscape(int stage)
        {
            this.stage = stage;
            rng = new System.Random(1703 + stage * 31);
        }

        void StageBoard(Batch water,GameObject root,Material paint)
        {
            var info=Stages.Get(stage);
            var bounds=new Bounds(Field.At(1,4),Vector3.zero);
            var board=info.board;
            int first=board.firstRow;
            floor.Finish=2;
            for(int row=first;row<=StageHex.LastRow;row++)
            for(int col=1;col<=StageHex.Width;col++)
            {
                var p=Field.At(col,row);
                bounds.Encapsulate(p);
                int id=StageHex.Index(col,row);
                var terrain=board[id];
                bool wet=terrain==GroundType.Water,bridge=terrain==GroundType.Bridge;
                bool hill=terrain==GroundType.Hill,forest=terrain==GroundType.Forest;
                bool slow=board.Speed(id)==.7f;
                p.y=board.Height(id);
                int tint=info.snow?(slow?0x98BDD9:0xD7ECF5):info.desert?(slow?0xD99149:0xF4C771):
                    info.jungle?(slow?0x578D51:0x75B54E):info.city?(slow?0xAF9177:0xA7B1B9):
                    stage==10?0x79A36F:Pick(0x9DC34E,0x94BB43,0xA5C854,0x99C34A);
                if(bridge)tint=0x766252;
                if(hill)tint=info.snow?0xB1BFD6:info.desert?0xD49061:0xB8B076;
                if(forest)tint=info.snow?0x8EC2C3:info.desert?0xA1AA56:0x53954B;
                if(terrain==GroundType.Road)tint=info.city?0x777F85:info.snow?0xADAAA3:0xE8BC77;
                int rim=wet?0x62D4EB:bridge?0xDDAB72:info.snow?0xE4F9FF:
                    info.city?0xD2D6CD:info.desert?0xFFDE90:info.jungle?0xA5CD6B:0xC5DD76;
                float value=R(.965f,1.034f);
                if(wet)p.y=StageWater;
                for(int side=0;side<6;side++)
                {
                    Vector3 a=Axis(PI/2-side*PI/3)*StageHex.Radius;
                    Vector3 b=Axis(PI/2-(side+1)*PI/3)*StageHex.Radius;
                    if(wet)water.WaveSector(p,a,b);
                    else
                    {
                        GroundFacet(p,a*.944f,b*.944f,tint,value*R(.985f,1.018f),info.city||bridge);
                        // Pointy-top hex edges run NE, E, SE, SW, W, NW.
                        int neighbor=StageHex.Neighbor(id,side switch {0=>2,1=>0,2=>4,3=>5,4=>1,_=>3});
                        if(neighbor<0||StageHex.Row(neighbor)<first||board[neighbor]==GroundType.Water)
                        {
                            Bank(p+a,p+b);
                            if(!bridge)BankFace(p,a*.98f,b*.98f,info.snow?0x70ACCB:info.city?0x6C7586:0xB08259,
                                info.snow?0xD8F5FF:info.city?0xA0B0BC:0xF7CC81,.44f+p.y,.114f);
                        }
                        else if(hill&&board[neighbor]!=GroundType.Hill)
                            BankFace(p,a*.98f,b*.98f,info.snow?0x7794AB:0x88654A,rim,.178f,.079f);
                    }
                    void Band(float r0,float y0,float r1,float y1,int color)
                    {
                        scenery.Quad(p+a*r0+Up*y0,p+a*r1+Up*y1,p+b*r1+Up*y1,p+b*r0+Up*y0,Tint(color));
                    }
                    if(!wet)Band(.944f,0,.98f,-.015f,rim);
                    Band(.98f,-.015f,1,-.045f,wet?0x107397:0x4B6438);
                    Band(1,-.045f,1,-.15f-p.y,wet?0x106099:info.snow?0x81AECA:0xA47045);
                    Band(1,-.15f-p.y,1,Shelf-p.y,wet?0x134775:info.snow?0x4D6A89:0x674535);
                    if(!wet&&Coast&&row==1&&(side==0||side==5))
                        Band(.84f,.001f,.946f,.001f,info.snow?0xFFFFFF:0xF8D593);
                }
                if(wet)continue;
                if(bridge)
                {
                    Trestle(p,false);
                    for(int j=-4;j<=4;j++)
                    {
                        float x=j*.102f;
                        Box(p+P(x,0,.004f),.092f,.018f,.93f-Abs(x)*.9f,Pick(0xC08A55,0xC89C67,0xD8A977));
                    for(int s=-1;s<=1;s+=2)
                    {
                        var q=p+P(x,s*(.417f-Abs(x)*.45f),.017f);
                        Tube(q,q+Up*.013f,.015f,.011f,0x4A423A,6);
                        if(j%4==0)Tube(q,q+Up*.087f,.026f,.022f,0x765033,7);
                    }
                    }
                    continue;
                }
                if(terrain==GroundType.Road)
                {
                    if(info.city&&col%4==0)
                    {
                        var post=p+P(.27f,.248f);
                        Beacon(post,.22f);
                    }
                    for(int side=0;side<6;side++)
                    {
                        int adj=StageHex.Neighbor(id,side);
                        if(adj<0||board[adj] is not (GroundType.Road or GroundType.Bridge))continue;
                        // At bends two adjacent rows share one column. Draw just the
                        // centerline through the bend, without a third diagonal shortcut.
                        if(StageHex.Row(adj)!=row&&adj%StageHex.Width+1!=col)continue;
                        var step=Field.At(StageHex.Center(adj))-p;
                        var start=p+Up*.007f;
                        Beam(start,start+step*.505f,.35f,.01f,info.city?0x424D53:0xAB7846);
                        LaneDetail(start,start+step*.505f,.35f,info.city);
                        Beam(start+step*.21f+Up*.009f,start+step*.39f+Up*.009f,.035f,.006f,0xFFE9B2);
                    }
                    continue;
                }
                if(forest)
                {
                    // Keep the center and the camera-facing edge clear for deployed units.
                    for(int j=-1;j<=1;j++)
                    {
                        var basePoint=p+P(j*.307f,j==0?.36f:.18f);
                        float h=R(.33f,.53f)+(j==0?.1f:0);
                        using var tree=scenery.Tree(id,basePoint,h);
                        int leaf=info.snow?0x427476:Pick(0x42873A,0x68A536,0x338854);
                        if(info.jungle)Canopy(basePoint,h*.83f);
                        else if(info.desert&&j==0)Palm(basePoint,h*.84f);
                        else Fir(basePoint,h,.159f,leaf,info.snow);
                        if(!info.snow)LeafSpray(basePoint+P(.049f,-.062f),.079f,h*13,info.desert?0x9EAC3D:0x88BC46,6);
                    }
                    continue;
                }
                if(hill)
                {
                    var peak=p+P(-.127f,.252f);
                    OutcropLayers(peak,.165f,.142f,.26f,p.x,info.snow?0x6986A8:info.desert?0xAE5334:0x726453,
                        info.snow?0xF5FCFF:info.desert?0xFFD682:0xC8B997,info.desert);
                    Scree(p+P(.169f,.187f),.182f,info.snow?0x98B9CD:0x766854,info.snow?0xFFFFFF:0xBEAB89);
                    for(int j=-1;j<=1;j++)
                        Jewel(p+P(j*.236f,j==0?.31f:.245f),.17f,j==0?.31f:.18f,.145f,
                            info.snow?0xECFBFF:info.desert?0xA85938:Pick(0x797865,0x989483,0xB2AB94),5);
                    continue;
                }
                var edge=p+Axis(R(0,6.28f))*.395f;
                if(info.city)
                {
                    Pavement(p,1,slow);
                    for(int j=-1;j<=1;j++)Box(p+P(j*.22f,0,.003f),.115f,.006f,.029f,slow?0xDEC693:0xE8EBEA);
                }
                else if(info.snow||info.desert||slow)
                {
                    if(info.snow||info.desert)Drift(p+P(.032f,.292f),1,info.snow);
                    for(int i=0;i<3;i++)Jewel(edge+P(i*.04f,0),.043f,R(.015f,.058f),.036f,info.snow?0xFFFFFF:info.desert?0xBA723F:0x556758);
                }
                else for(int j=-1;j<=1;j++)Grass(edge+P(j*.04f,0),R(.047f,.095f),false);
            }
            // Keep the two banks independent without changing the seeded placement order.
            var boardProps=scenery;
            var banks=new[]{new Batch(true),new Batch(true)};
            foreach(var bank in banks)bank.EnableLod();
            for(int i=0;i<117;i++)
            {
                scenery=banks[i%2];
                float x=R(-1.4f,StageHex.Width+1.5f);
                bool north=i%2==0;
                float z=north?bounds.max.z+R(1.35f,2.65f):bounds.min.z-R(1.35f,2.65f);
                if(Bridge&&Abs(x-board.river)<.87f)continue;
                float r=R(.4f,.83f);
                var q=P(x,z,Shelf);
                Islet(q,r*.76f);
                if(i%3==0)OutcropLayers(q,r*.94f,r*.95f,.532f,x,
                    info.snow?0x6A9FC5:info.desert?0xB55131:info.city?0x515E72:0x766D58,
                    info.snow?0xE9F7FF:info.desert?0xF6C478:info.city?0xA0A29D:0x8AAF4A,true);
                Jewel(q,r,.55f,r*.87f,info.snow?0xBAD9E9:info.desert?0xE6AF60:info.city?0x66767B:0x648F41);
                q.y=.03f;
                float h=R(.42f,.96f)*(north?1:.68f);
                if(info.snow)FrostPine(q,h);
                else if(info.desert)Mesa(q,h);
                else if(info.city)HighRise(q,.445f,h,Pick(0x326CAD,0xDF7637,0x05848D));
                else if(info.jungle||Coast)Palm(q,h);
                else Pine(q,h);
            }
            scenery=boardProps;
            for(int i=0;i<banks.Length;i++)
                AddSector(root,paint,banks[i],"해안 "+i);
            Offshore(bounds);
        }

        static void AddSector(GameObject root,Material paint,Batch batch,string label)
        {
            var sector=new GameObject(label);
            sector.transform.SetParent(root.transform,false);
            sector.AddComponent<FieldResources>().Props=batch.AddTo(sector,paint,true);
        }

        void EnableLod(Batch water)
        {
            scenery.EnableLod();
            floor.EnableLod();
            water.EnableLod();
        }

        public GameObject Build(Material propMaterial)
        {
            var water=new Batch();
            EnableLod(water);

            var root = new GameObject((Stages.Get(stage).operationName+" ") + stage.ToString("00"));
            var generated = root.AddComponent<FieldResources>();
            StageBoard(water,root,propMaterial);
            var shader = Resources.Load<Shader>("CoastField");
            var ground = new Material(shader) { name = "Coast • terrain" };
            ground.SetFloat("_Theater", stage);
            var noise = NoiseMap();
            ground.SetTexture("_Grain", noise);
            generated.Occlusion = ContactMap();
            ground.SetTexture("_Footprints", generated.Occlusion);
            generated.Noise = noise;
            generated.Ground = ground;
            generated.Surface = floor.AddTo(root, ground, false);
            generated.Props = scenery.AddTo(root, propMaterial, true);
            BuildSea(root,water,StageHex.Radius);
            return root;
        }

        // A small, seamless noise source for grass blades, sand, concrete and wavelets.
        // Trilinear mipmaps keep the textures stable when the tactical camera pulls back.
        Texture2D NoiseMap()
        {
            var noise = new Texture2D(256, 256, TextureFormat.RGBA32, true, true) {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear,
                name = "Coast • surface grain"
            };
            var pixels = new Color32[256 * 256];
            for (int i = 0; i < pixels.Length; ++i)
                pixels[i] = new Color32((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256), 124);
            // Each stroke is one narrow blade lit at the tip. Only the alpha channel
            // holds grass so the RGB noise can still be reused for water and concrete.
            for (int i=0;i<8300;i++)
            {
                int x=rng.Next(256), z=rng.Next(256), len=rng.Next(4,10);
                float bend=R(-.83f,.83f);
                byte light=(byte)rng.Next(148,246);
                for(int j=0;j<len;j++)
                {
                    int u=x+RoundToInt(j*bend*(.3f+.7f*j/len));
                    int row=((z+j)&255)*256;
                    pixels[row+(u&255)].a=(byte)(42+(light-42)*j/(len-1));
                    if(j<len/2) pixels[row+((u+1)&255)].a=(byte)(69+16*j);
                }
            }
            noise.SetPixels32(pixels);
            noise.Apply(true, true);
            return noise;
        }

        // Local occlusion grounds each prop even in the fill light. One compact
        // texture is baked per stage, without adding decals or individual renderers.
        const int MapSide=512;
        readonly byte[] occlusion = new byte[MapSide*MapSide];
        // World offset and reciprocal span shared with the ground shader.
        Vector4 contactUV=new(4,10,1f/20,1f/20);
        void Contact(Vector3 center, float radius, float depth, float weight)
        {
            float x=(center.x+contactUV.x)*MapSide*contactUV.z, z=(center.z+contactUV.y)*MapSide*contactUV.w;
            float w=Max(1,radius*MapSide*contactUV.z), h=Max(1,depth*MapSide*contactUV.w);
            int right=Min(MapSide,CeilToInt(x+w)), top=Min(MapSide,CeilToInt(z+h));
            int left=Max(0,FloorToInt(x-w)), bottom=Max(0,FloorToInt(z-h));
            for (int j=bottom;j<top;j++)
            for (int i=left;i<right;i++)
            {
                float dx=(i+.5f-x)/w, dz=(j+.5f-z)/h;
                float influence=Max(0,1-dx*dx-dz*dz);
                int index=j*MapSide+i;
                occlusion[index]+=(byte)((255-occlusion[index])*weight*influence*influence);
            }
        }
        Texture2D ContactMap(bool includeStageBase=true)
        {
            if(includeStageBase)Contact(P(-.33f,0),1.32f,1.16f,.95f);
            var map=new Texture2D(MapSide,MapSide,TextureFormat.Alpha8,true,true) {
                name="Coast • ambient occlusion", wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Trilinear
            };
            map.SetPixelData(occlusion,0);
            map.Apply(true, true);
            return map;
        }

        float R(float lo, float hi) => lo + (hi - lo) * (float)rng.NextDouble();
        int Pick(params int[] colors) => colors[rng.Next(colors.Length)];
        static Vector3 P(float x, float z, float y = 0) => new Vector3(x, y, z);
        static Vector3 Axis(float radians) => P(Cos(radians), Sin(radians));
        static Color32 Tint(int rgb, float amount = 1)
        {
            return new Color32(
                (byte)Min(255f, (rgb >> 16 & 255) * amount),
                (byte)Min(255f, (rgb >> 8 & 255) * amount),
                (byte)Min(255f, (rgb & 255) * amount), 255);
        }

        sealed class Batch
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int> indices = new List<int>();
            readonly List<Color32> colors = new List<Color32>();
            readonly List<Vector2> uv;
            readonly List<Vector2> fieldUv;
            Batch middle,distant;
            readonly List<ForestTree> trees=new();
            public ForestTree Tree(int cell,Vector3 foot,float height)
            {
                var tree=new ForestTree(cell,foot,height,indices,middle.indices,distant.indices);
                trees.Add(tree);
                return tree;
            }
            public bool HasLod=>middle!=null;
            public void EnableLod()
            {
                middle=new Batch(uv==null);
                distant=new Batch(uv==null);
            }

            // A single seeded pass emits shared silhouettes plus tier-specific geometry.
            public const int Near=1, Mid=2, Far=4;
            int mask=Near|Mid|Far;
            public readonly struct Scope : IDisposable
            {
                readonly Batch batch;
                readonly int saved;
                public Scope(Batch owner,int levels)
                {
                    batch=owner;
                    saved=owner.mask;
                    owner.mask&=levels;
                }
                public void Dispose()=>batch.mask=saved;
            }
            public Scope Include(int levels)=>new Scope(this,levels);

            // The vertex-painted prop material only needs positions, normals and colors.
            public Batch(bool props=false)
            {
                if(props)return;
                uv=new List<Vector2>();
                fieldUv=new List<Vector2>();
            }

            // The close-up staging view has an uninterrupted lawn. Its road joins
            // the battlefield alignment during the camera move before the first tick.
            public float Finish;
            public void Clear()
            {
                middle?.Clear();
                distant?.Clear();
                vertices.Clear();
                trees.Clear();
                indices.Clear();
                colors.Clear();
                uv?.Clear();
                fieldUv?.Clear();
                Finish=0;
            }
            public void AlignLastQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                if((mask&Mid)!=0)middle?.AlignLastQuad(a,b,c,d);
                if((mask&Far)!=0)distant?.AlignLastQuad(a,b,c,d);
                if((mask&Near)==0)return;
                int i=fieldUv.Count-4;
                fieldUv[i]=new Vector2(a.x,a.z);
                fieldUv[i+1]=new Vector2(b.x,b.z);
                fieldUv[i+2]=new Vector2(c.x,c.z);
                fieldUv[i+3]=new Vector2(d.x,d.z);
            }
            void Vertex(Vector3 v, Color32 color)
            {
                vertices.Add(v);
                colors.Add(color);
                if(uv==null)return;
                uv.Add(new Vector2(Finish, 0));
                fieldUv.Add(new Vector2(v.x,v.z));
            }

            // Share vertices within each fan. UV.y measures distance to the outer rim.
            public void WaveSector(Vector3 center,Vector3 a,Vector3 b,int divisions=10)
            {
                middle?.WaveSector(center,a,b,5);
                distant?.WaveSector(center,a,b,3);
                for(int r=0;r<=divisions;r++)
                {
                    int row=vertices.Count;
                    for(int j=0;j<=r;j++)
                    {
                        Vertex(center+(a*(r-j)+b*j)/divisions,new Color32(255,255,255,255));
                        uv[uv.Count-1]=new Vector2(0,1-r/(float)divisions);
                        if(j==r)continue;
                        int prev=row-r+j;
                        indices.Add(prev);indices.Add(row+j);indices.Add(row+j+1);
                        if(j+1<r){indices.Add(prev);indices.Add(row+j+1);indices.Add(prev+1);}
                    }
                }
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 color)
            {
                if(middle!=null&&(mask&Mid)!=0){middle.Finish=Finish;middle.Tri(a,b,c,color);}
                if(distant!=null&&(mask&Far)!=0){distant.Finish=Finish;distant.Tri(a,b,c,color);}
                if((mask&Near)==0)return;
                int i = vertices.Count;
                Vertex(a, color); Vertex(b, color); Vertex(c, color);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
            {
                if(middle!=null&&(mask&Mid)!=0){middle.Finish=Finish;middle.Quad(a,b,c,d,color);}
                if(distant!=null&&(mask&Far)!=0){distant.Finish=Finish;distant.Quad(a,b,c,d,color);}
                if((mask&Near)==0)return;
                int i = vertices.Count;
                Vertex(a, color); Vertex(b, color); Vertex(c, color); Vertex(d, color);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }

            Mesh BuildMesh(string label,bool readable=false)
            {
                var mesh = new Mesh {name = label};
                if (vertices.Count > 65534) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                if(uv!=null)mesh.SetUVs(0, uv);
                if(fieldUv!=null)mesh.SetUVs(1, fieldUv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(!readable);
                return mesh;
            }

            public Mesh AddTo(GameObject root, Material material, bool shadows, bool readable=false)
            {
                var label = shadows ? "Scenery" : "Ground and sea";
                bool wooded=trees.Count!=0;
                var mesh=BuildMesh(label,readable||wooded);
                var go = new GameObject(label);
                go.transform.SetParent(root.transform, false);
                var filter=go.AddComponent<MeshFilter>();
                filter.sharedMesh=mesh;
                if(HasLod)
                {
                    var field=root.GetComponent<FieldResources>();
                    var mid=middle.BuildMesh(label+" L1",wooded);
                    var far=distant.BuildMesh(label+" L2",wooded);
                    field.Register(filter,mid,far,shadows);
                    if(wooded)
                    {
                        field.Trees=trees.ToArray();
                        foreach(var tree in field.Trees)tree.Bind(mesh,mid,far);
                    }
                }
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                return mesh;
            }
        }

        // x,y,z are the three half-axes of an oriented cuboid.
        void Block(Vector3 p, Vector3 x, Vector3 y, Vector3 z, int color)
        {
            var c = Tint(color);
            Vector3 a = p-x-z, b = p-x+z, d = p+x-z, e = p+x+z;
            scenery.Quad(a+y, b+y, e+y, d+y, c);
            scenery.Quad(a-y, d-y, e-y, b-y, c);
            scenery.Quad(a-y, b-y, b+y, a+y, c);
            scenery.Quad(b-y, e-y, e+y, b+y, c);
            scenery.Quad(e-y, d-y, d+y, e+y, c);
            scenery.Quad(d-y, a-y, a+y, d+y, c);
        }

        void Box(Vector3 p, float w, float h, float d, int color, float yaw = 0)
        {
            Vector3 x = Axis(yaw);
            Block(p, x*(w*.5f), Up*(h*.5f), Vector3.Cross(x, Up)*(d*.5f), color);
        }

        void Beam(Vector3 a, Vector3 b, float w, float h, int color)
        {
            var x = b - a;
            var z = Vector3.Cross(x, Up);
            if (z.sqrMagnitude < 1e-8f) z = Vector3.forward;
            z.Normalize();
            Block((a+b)*.5f, x*.5f, Vector3.Cross(z, x).normalized*(h*.5f), z*(w*.5f), color);
        }

        void Tube(Vector3 bottom, Vector3 top, float r0, float r1, int color, int n = 7, float a = 0)
        {
            Vector3 last = Axis(a);
            for (int i = 1; i <= n; i++)
            {
                Vector3 next = Axis(a - i*2*PI/n);
                Vector3 b = bottom+last*r0, c = bottom+next*r0;
                if (r1 <= 0)
                    scenery.Tri(b, c, top, Tint(color));
                else
                {
                    Vector3 e = top+last*r1, d = top+next*r1;
                    scenery.Quad(b, c, d, e, Tint(color));
                    scenery.Tri(top, e, d, Tint(color));
                }
                last = next;
            }
        }

        // Irregular stone/foliage with a jagged equator and a bevelled crown.
        void Jewel(Vector3 p, float rx, float h, float rz, int color, int n = 7)
        {
            if (p.y<.1f) Contact(p,rx*1.74f,rz*1.79f,.93f);
            float a = R(0, 2*PI);
            if(scenery.HasLod&&Max(Max(rx,rz),h)>.077f)
            {
                using var coarse=scenery.Include(Batch.Mid|Batch.Far);
                float r=(rx+rz)*.5f;
                var edge=p+Up*(h*.52f);
                Tube(p,edge,r*.8f,r,color,5,a);
                Tube(edge,p+Up*h,r,0,color,5,a);
            }
            using var detail=scenery.Include(Batch.Near);
            var mid = new Vector3[n];
            var cap = new Vector3[n];
            for (int k = 0; k < n; ++k)
            {
                Vector3 radial = Vector3.Scale(Axis(a-2*PI*k/n), new Vector3(rx,1,rz));
                mid[k] = p+radial*R(.86f,1.15f)+Up*(h*R(.27f,.62f));
                cap[k] = p+radial*R(.4f,.72f)+Up*(h*R(.76f,.99f));
            }
            for (int k = 0; k < n; ++k)
            {
                int j = (k+1)%n;
                Vector3 a0 = p+(mid[k]-p)*.8f, b0 = p+(mid[j]-p)*.8f;
                a0.y = b0.y = p.y-.08f*h;
                if(rx>.12f && h>.1f)
                {
                    var crease=(a0+b0+mid[k]+mid[j])*.25f;
                    crease+=Vector3.ProjectOnPlane(crease-p,Up)*.133f;
                    scenery.Tri(a0,b0,crease,Tint(color,.69f));
                    scenery.Tri(b0,mid[j],crease,Tint(color,.84f));
                    scenery.Tri(mid[j],mid[k],crease,Tint(color,.95f));
                    scenery.Tri(mid[k],a0,crease,Tint(color,.78f));
                }
                else scenery.Quad(a0,b0,mid[j],mid[k],Tint(color,.82f));
                float low=R(.88f,.98f),high=R(.95f,1.04f);
                if(rx>.09f&&h>.069f)
                {
                    var shoulder=(mid[k]+mid[j]+cap[k]+cap[j])*.25f;
                    shoulder+=Vector3.ProjectOnPlane(shoulder-p,Up)*(.095f+.047f*Sin(a+k*3));
                    var tip=p+Up*h;
                    Vector3 Crown(int t)=>Vector3.Lerp(cap[t],tip,.49f)+Up*(h*(.026f+.031f*Sin(t*2.7f)));
                    var u=Crown(k);var v=Crown(j);
                    scenery.Tri(mid[k],mid[j],shoulder,Tint(color,low*.92f));
                    scenery.Tri(mid[j],cap[j],shoulder,Tint(color,low));
                    scenery.Tri(cap[j],cap[k],shoulder,Tint(color,high));
                    scenery.Tri(cap[k],mid[k],shoulder,Tint(color,low*1.06f));
                    scenery.Tri(cap[k],cap[j],u,Tint(color,high));
                    scenery.Tri(u,cap[j],v,Tint(color,1.04f));
                    scenery.Tri(u,v,tip,Tint(color,1.08f));
                }
                else
                {
                    scenery.Tri(mid[k],mid[j],cap[j],Tint(color,low));
                    scenery.Tri(mid[k],cap[j],cap[k],Tint(color,high));
                    scenery.Tri(p+Up*h,cap[k],cap[j],Tint(color));
                }
            }
        }
    }
}
