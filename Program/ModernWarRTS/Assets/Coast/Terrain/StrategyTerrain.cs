using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal static class StrategyTerrain
    {
        public static GameObject Create(StrategyMatch match, Material paint) =>
            new Landscape(31+match.mission).StrategyBoard(match, paint);
    }

    internal sealed partial class Landscape
    {
        // The three batches share the coast's grass, moving chart water and model paints.
        // Only the playable sea is bright. The shelf below the board falls away into deep water.
        const float Shelf = -.46f;

        internal GameObject StrategyBoard(StrategyMatch match, Material paint)
        {
            var bounds = new Bounds(match.Tiles[0].center, Vector3.zero);
            var water = new Batch();
            EnableLod(water);
            var root = new GameObject(match.Survival?"서바이벌":match.Operation.name);
            if(match.Survival)
            {
                // Separate high-detail vegetation into local meshes. Unity can
                // cull unseen sectors, and we only stage one sector's data at a time.
                float width=(match.Columns-.5f)*1.7320508f,depth=(match.Rows-1)*1.5f;
                contactUV=new Vector4(2,depth+2,1/(width+4),1/(depth+4));
            }
            {
                int columns=match.Survival?8:5, rows=match.Survival?6:4;
                for(int y=0;y<match.Rows;y+=rows)
                for(int x=0;x<match.Columns;x+=columns)
                {
                    for(int row=y;row<Min(y+rows,match.Rows);row++)
                    for(int col=x;col<Min(x+columns,match.Columns);col++)
                    {
                        var tile=match.Tile(col,row);
                        bounds.Encapsulate(tile.center);
                        StrategyHex(match,tile,water);
                    }
                    AddSector(root,paint,scenery,$"지형 {x} · {y}");
                    scenery.Clear();
                }
            }
            Offshore(bounds);

            var assets = root.AddComponent<FieldResources>();
            var ground = new Material(Resources.Load<Shader>("CoastField")) { name = "캠페인 · 지형" };
            assets.Ground = ground;
            ground.SetFloat("_Theater", 4); // Turf without the campaign's continuous shore.
            assets.Noise = NoiseMap();
            ground.SetTexture("_Grain", assets.Noise);
            if(!match.Survival)
                for (int i = 0; i < MapSide; i++) occlusion[(i+1)*MapSide-1] = 0;
            assets.Occlusion = ContactMap(!match.Survival);
            ground.SetVector("_ContactUV",contactUV);
            ground.SetTexture("_Footprints", assets.Occlusion);
            assets.Surface = floor.AddTo(root, ground, false);
            assets.Props = scenery.AddTo(root, paint, true);

            BuildSea(root,water,1);
            return root;
        }

        void StrategyHex(StrategyMatch match, StrategyTile t, Batch water)
        {
            Vector3 p = t.terrain==GroundType.Bridge?t.center-Up*.14f:t.center;
            int turf = match.Region switch {
                1=>Pick(0xEFB961,0xF4C173,0xEAB662,0xFDBF68),
                2=>Pick(0xA9D8EC,0xBCDFF2,0xDBF4FC,0xC7EAF8),
                3=>Pick(0x53AF58,0x61BA51,0x6ABC44,0x65AF4B),
                _=>Pick(0x8EB93E, 0x98BE39, 0x9FC34B, 0x8EB948, 0xA8C448)};
            int rim=match.Region switch {1=>0xFFE3A7,2=>0xE9FFFF,3=>0x9BD57A,_=>0xBBDA61};
            bool forest=t.terrain==GroundType.Forest,hill=t.terrain==GroundType.Hill;
            if(forest)
            {
                turf=match.Region switch {1=>0x95AB48,2=>0x70A9AB,3=>0x28935F,_=>0x5D973F};
                rim=match.Region==2?0x98D8D8:0x8BBE51;
            }
            if(hill)
            {
                turf=match.Region switch {1=>0xD77C43,2=>0x9DABC6,3=>0xB59666,_=>0xC4A160};
                rim=match.Region==2?0xFCFFFF:0xFFDA87;
            }
            bool coastal = false;
            for (int side = 0; side < 6; side++)
            {
                // With unit circumradius, the sum of adjacent corners reaches the next centre.
                var a = Axis(PI/2 - side*PI/3);
                var b = Axis(PI/2 - (side+1)*PI/3);
                var step = a+b;
                bool outside = true, shore = false;
                foreach (int id in t.neighbors)
                {
                    var next = match.Tiles[id];
                    if (Vector3.Dot(next.center-p,step) < 2.9f) continue;
                    outside = false;
                    shore = t.sea != next.sea;
                    break;
                }

                void Rim(float inner,float y,float outer,float h,int color)
                {
                    var u = p + Up*y;
                    var v = p + Up*h;
                    scenery.Quad(u+a*inner, v+a*outer, v+b*outer, u+b*inner, Tint(color));
                }

                const float top = .947f, bevel = .976f;
                if (t.sea)
                {
                    water.WaveSector(p,a,b);
                    if(shore)Bank(p+a,p+b);
                }
                else
                {
                    if(outside)Bank(p+a,p+b);
                    floor.Finish = 0;
                    if (!shore)
                        GroundFacet(p,a*top,b*top,turf,R(.978f,1.02f),false);
                    else
                    {
                        var prev = a*top;
                        var prevEdge = prev;
                        for (int j = 1; j <= 5; j++)
                        {
                            var edge = Vector3.Lerp(a,b,j/5f);
                            var next = edge*(j==5 ? top : R(.74f,.86f));
                            GroundFacet(p,prev,next,turf,1,false);
                            floor.Finish = 2;
                            var sand = Tint(0xFFDC99,R(.95f,1));
                            if (j>1) floor.Tri(p+prev,p+prevEdge,p+edge*top,sand);
                            if (j<5) floor.Tri(p+prev,p+edge*top,p+next,sand);
                            floor.Finish = 0;
                            prev = next;
                            prevEdge = edge*top;
                        }
                        if (!coastal && t.site != null) StrategyPier(p,step.normalized);
                        if(t.site==null)
                        {
                            var strand=p+step.normalized*.749f;
                            Shingle(strand,.119f,match.Region==2?0xEFFCFF:0xE3BE86,0x9C8E7F);
                            if(match.Region!=2)LeafSpray(strand-step.normalized*.064f,.075f,p.x,0x99B64D,6);
                        }
                        coastal = true;
                    }
                    Rim(top,0,bevel,-.018f,shore&&match.Region!=2 ? 0xFFE6AB : rim);
                    if(outside||shore||hill)
                        BankFace(p,a*bevel,b*bevel,match.Region==2?0x73A6C2:hill?0x935535:0xBC8053,
                            match.Region==2?0xE9FFFF:shore?0xFFE0A5:rim,
                            outside?p.y-Shelf:hill?.33f:.204f,shore?.157f:.092f);
                }

                if(hill)
                {
                    Rim(bevel,-.018f,.986f,-.092f,match.Region==2?0x7188AA:0x9C6841);
                    Rim(.986f,-.092f,1,-.24f,match.Region==2?0x576983:0x80543C);
                    Rim(1,-.24f,1,outside?Shelf-p.y:-.43f,match.Region==2?0x435579:0x644737);
                }
                else if (outside)
                {
                    Rim(bevel,-.018f,bevel,-.077f,t.sea ? 0x1188B4 : 0x6D922A);
                    Rim(bevel,-.077f,bevel,-.159f,t.sea ? 0x10639A : 0xB57748);
                    Rim(bevel,-.159f,bevel,Shelf-p.y,t.sea ? 0x125078 : 0x7A483B);
                    Rim(bevel,Shelf-p.y+.004f,1.04f,Shelf-p.y+.003f,0x257091);
                }
                else if (!t.sea && shore)
                    Rim(bevel,-.018f,1,-.181f,0xDEA25C);
                else
                    Rim(bevel,-.018f,1,-.041f,t.sea ? 0x146C89 : 0x58712F);
            }
            if(t.roads!=null)StrategyRoad(t);
            if(t.site!=null)StrategyApron(p);
            else if(forest)StrategyForest(t.id,p,match.Region);
            else if(hill)StrategyRidge(p,match.Region);
            else if(!t.sea&&t.roads==null)StrategyPlain(p,coastal,match.Region);
        }

        void StrategyApron(Vector3 p)
        {
            floor.Finish = 2;
            for (int j = 0; j < 6; j++)
            {
                var a = Axis(PI/2-j*PI/3);
                var b = Axis(PI/2-(j+1)*PI/3);
                var pad = p+Up*.004f;
                if(j%2==0)
                {
                    var beacon=pad+Vector3.Lerp(a,b,.5f)*.819f;
                    Beacon(beacon,.173f);
                }
                floor.Tri(pad,pad+a*.71f,pad+b*.71f,Tint(0x766F68));
                floor.Quad(pad+a*.71f,pad+a*.77f,pad+b*.77f,pad+b*.71f,Tint(0xE3D3A7));
                for (int k = 0; k < 4; k++)
                {
                    var q = pad + Vector3.Lerp(a,b,.06f+k*.25f)*.65f;
                    Beam(q, q+(b-a)*.085f,.021f,.009f,0xFFDB79);
                }
            }
        }

        void StrategyPier(Vector3 p, Vector3 outwards)
        {
            var across = Vector3.Cross(outwards,Up);
            var deck = p+outwards*.934f;
            PierFixtures(deck,outwards,1);
            Block(deck-Up*.027f,outwards*.268f,Up*.036f,across*.164f,0x6F6261);
            for (int j = -4; j <= 4; j++)
                Block(deck+outwards*(.057f*j)+Up*.015f,outwards*.026f,Up*.009f,across*.152f,
                    j%2==0 ? 0xD6AB74 : 0xB88653);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var post = deck+outwards*.201f+across*(sign*.13f);
                Tube(post-Up*.19f,post+Up*.043f,.031f,.028f,0x4A4145,6);
                Tube(post+Up*.043f,post+Up*.096f,.032f,.032f,0xFFC12B,6);
            }
            Crane(deck+Up*.022f,.191f,outwards.x < 0 ? -1 : 1);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var end=deck+outwards*.239f+across*(sign*.088f);
                Tube(end-Up*.128f,end,.041f,.041f,0x213748,9);
                Tube(end-Up*.061f,end-Up*.037f,.043f,.043f,0xEC892C,9);
                var buoy=deck+outwards*.201f+across*(sign*.13f);
                Tube(buoy+Up*.091f,buoy+Up*.124f,.026f,.021f,0xFFF2B1,8);
            }
        }

        void StrategyRoad(StrategyTile tile)
        {
            var p=tile.center;
            if(tile.terrain==GroundType.Bridge)
            {
                Trestle(p,true);
                Box(p-Up*.059f,1.78f,.108f,.65f,0x434E61);
                for(int side=-1;side<=1;side+=2)
                {
                    var edge=p+P(0,side*.304f);
                    Box(edge+Up*.045f,1.78f,.08f,.066f,0xCAD3D6);
                    for(int i=-3;i<=3;i++)
                        Box(edge+P(i*.257f,0,.096f),.117f,.061f,.075f,i%2==0?0xF7A92D:0x344454);
                    for(int j=-1;j<=1;j+=2)
                        Box(edge+P(j*.61f,0,-.085f),.18f,.21f,.134f,0x75808F);
                }
            }
            foreach(var next in tile.roads)
            {
                var d=(next.center-p)*.5f;
                var start=tile.site!=null?p+d*.72f:p;
                var end=p+d;
                Beam(start-Up*.011f,end-Up*.011f,.46f,.036f,0xB9B6A2);
                Beam(start,end,.366f,.032f,0x636872);
                if(tile.site==null)LaneDetail(start+Up*.009f,end+Up*.009f,.366f,true);
                var verge=Vector3.Cross(d,Up).normalized*.173f;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var offset=sign*verge+Up*.018f;
                    Beam(start+offset+(end-start)*.25f,end+offset,.014f,.006f,0xE5D9BF);
                }
                if(tile.site==null)
                    Beam(p+d*.38f+Up*.02f,p+d*.72f+Up*.02f,.037f,.009f,0xFFE7AD);
            }
            if(tile.site==null)
            {
                Tube(p+Up*.005f,p+Up*.017f,.19f,.19f,0x636872,10);
                if(tile.terrain!=GroundType.Bridge&&rng.Next(3)==0)
                {
                    var q=p+P(.43f,-.49f);
                    Box(q+Up*.087f,.043f,.18f,.043f,0x494842);
                    Box(q+Up*.194f,.215f,.094f,.035f,0xFFE76E);
                }
            }
        }

        void StrategyForest(int cell,Vector3 p,int region)
        {
            // Keep the firing positions in the middle readable even with three occupants.
            float rotation=R(-.54f,.54f);
            int count=rng.Next(5,8);
            for(int i=0;i<count;i++)
            {
                float angle=rotation+.12f+i*2.89f/(count-1)+R(-.10f,.10f);
                var q=p+Axis(angle)*R(.57f,.75f);
                float h=R(.42f,.83f);
                using var tree=scenery.Tree(cell,q,h);
                if(region==2){FrostPine(q,h);continue;}
                if((region==1||region==3)&&i%3==1){Palm(q,h*.72f);continue;}
                if(region==0&&i%2==0)
                {
                    Fir(q,h,h*.328f,0x419849,false);
                }
                else
                {
                    Roots(q,h,0x67452A);
                    Tube(q,q+Up*h*.63f,.047f,.025f,0x67452A,7);
                    int leaf=region==1?Pick(0x68872F,0xA3A435):Pick(0x1F7639,0x3D9733,0x176047,0x519736);
                    Jewel(q+Up*h*.31f,h*.36f,h*.64f,h*.34f,leaf,6);
                    LeafSpray(q+Up*h*.892f,h*.221f,angle,leaf,8);
                    for(int j=0;j<3;j++)
                    {
                        var limb=q+h*(Up*(.36f+.114f*j)+Axis(angle+j*2.4f)*.222f);
                        Beam(q+Up*h*.213f,limb,h*.046f,h*.048f,0x6D5037);
                        LeafSpray(limb+Up*h*.241f,h*.139f,angle+j,0x76B348,6);
                        Jewel(limb,.222f*h,.32f*h,.231f*h,j==2?0x8CB844:leaf,6);
                    }
                }
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                var edge=p+P(sign*.632f,-.226f);
                if(region==2)Jewel(edge,.122f,.139f,.135f,0xEAFFFF);
                else Bush(edge,.123f);
            }
        }

        void StrategyRidge(Vector3 p,int region)
        {
            int rock=region switch {1=>0xA65839,2=>0x607696,3=>0x726356,_=>0x806957};
            int cap=region switch {1=>0xFFD28A,2=>0xFCFFFF,3=>0xD8C788,_=>0xE9C592};
            int sign=rng.Next(2)==0?1:-1;
            int peaks=rng.Next(2,5);
            for(int i=0;i<peaks;i++)
            {
                var q=p+P(sign*(.49f-i*.28f),i==0?R(.21f,.38f):R(.47f,.63f));
                float h=i==1?R(.46f,.76f):R(.18f,.43f);
                float radius=R(.09f,.165f);
                var peak=q+P(R(-.063f,.063f),0,h);
                OutcropLayers(q,.264f,.236f,h,i+radius*9,rock,cap,region==1);
                Scree(q,.218f,rock,cap);
                using var detail=scenery.Include(Batch.Near|Batch.Mid);
                for(int k=0;k<4;k++)
                {
                    var spur=q+Axis(1.57f*k+i)*.186f;
                    var top=Vector3.Lerp(spur,peak,.47f+.08f*(k%2));
                    Tube(spur,top,.116f,.052f,rock,6);
                    Tube(top,Vector3.Lerp(top,peak,.21f),.052f,.019f,cap,6);
                }
            }
            RockGroup(p+P(-sign*.61f,.05f),.155f);
            for(int i=0;i<rng.Next(2,5);i++)
                Jewel(p+P(sign*(.54f-i*.16f),R(-.52f,-.31f)),R(.043f,.10f),.069f,.071f,rock);
        }

        void StrategyPlain(Vector3 p,bool coastal,int region)
        {
            float side=rng.Next(2)==0?1:-1;
            var q=p+P(side*R(.45f,.63f),R(.22f,.41f));
            if(region==1||region==2)Drift(q,1.21f,region==2);
            if(region==2)
            {
                if(rng.Next(3)==0)Jewel(q,.114f,.13f,.107f,0x72ACD7);
                return;
            }
            if(rng.Next(5)==0)RockGroup(q,.11f);
            else if(region==1||coastal)Fern(q,.09f);
            else if(rng.Next(3)==0)Bush(q,.083f);
            for(int j=0;j<3;j++)
                Grass(q+P(R(-.1f,.1f),R(-.16f,-.035f)),R(.049f,.091f),false);
        }

        void Offshore(Bounds bounds)
        {
            var lo = bounds.min;
            var hi = bounds.max;
            for (int sign=-1; sign<=1; sign+=2)
            {
                float x = bounds.center.x+sign*(bounds.extents.x+1.75f);
                for (int j=0; j<4; j++)
                {
                    var p = P(x+R(-.22f,.22f),lo.z+(hi.z-lo.z)*(j+.5f)/4,Shelf);
                    RockGroup(p,R(.16f,.32f));
                    RockGroup(p+P(.16f,.29f),.118f);
                }
            }
        }
    }
}
