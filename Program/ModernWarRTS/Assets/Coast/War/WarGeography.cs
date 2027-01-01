using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    // Signed distance in strategic coordinates. One sampled coastline drives
    // the terrain, the radar and land/sea transitions for marching columns.
    internal sealed class WarGeography
    {
        public const int Step=4, Margin=60, Cells=(WarFront.MapSize+2*Margin)/Step;
        public readonly int Version;
        public readonly List<(Vector2[] Line,bool Bridge)> Roads=new();
        public readonly List<Vector2> Ports=new();
        public readonly List<Vector2> Harbours=new();
        public readonly List<(Vector2 Beach,Vector2 Berth)> Approaches=new();
        // Long and short axes of the local patrol loops, in navigable water.
        static readonly (Vector2 Center,Vector2 Axis)[] patrols={
            (new(58,730),new(44,11)),(new(515,79),new(-10,49)),
            (new(617,343),new(18,-7)),(new(339,566),new(17,-14)),
            (new(986,463),new(36,8)),(new(880,847),new(19,23))
        };
        public static int Patrols=>patrols.Length;
        public static Vector2 Patrol(int i,float angle,out Vector2 course)
        {
            var (center,axis)=patrols[i];
            var side=Vector2.Perpendicular(axis)*.23f;
            course=side*Cos(angle)-axis*Sin(angle);
            return center+axis*Cos(angle)+side*Sin(angle);
        }
        readonly float[,] land=Grid(),clear=Grid(),ridge=Grid();
        public static int Map(int grid)=>grid*Step-Margin;
        public float Shore(float x,float y)=>At(land,x,y);
        public float Clearance(float x,float y)=>-At(clear,x,y);
        public float Ridge(float x,float y)=>At(ridge,x,y);
        public static float Wood(float x,float y)=>PerlinNoise(x*.022f+2.13f,y*.022f);

        static float[,] Grid()
        {
            var values=new float[Cells+1,Cells+1];
            for(int j=0;j<=Cells;j++)
            for(int i=0;i<=Cells;i++)values[i,j]=-80;
            return values;
        }
        static float At(float[,] grid,float x,float y)
        {
            x=Clamp((x+Margin)/Step,0,Cells);y=Clamp((y+Margin)/Step,0,Cells);
            int i=Min(Cells-1,(int)x),j=Min(Cells-1,(int)y);
            return Lerp(Lerp(grid[i,j],grid[i+1,j],x-i),Lerp(grid[i,j+1],grid[i+1,j+1],x-i),y-j);
        }

        // Rasterise a tapered spine only inside its bounds. Cuts open bays
        // and river mouths. Clearance uses the same brush for roads and lots.
        static void Brush(float[,] field,Vector2 a,float radius,Vector2 b,float end,bool cut=false)
        {
            float pad=Max(radius,end)+24;
            int Low(float v)=>Max(0,FloorToInt((v-pad+Margin)/Step));
            int High(float v)=>Min(Cells,CeilToInt((v+pad+Margin)/Step));
            int x1=High(Max(a.x,b.x)),y1=High(Max(a.y,b.y)),x0=Low(Min(a.x,b.x));
            var dir=b-a;
            float inv=1/Max(.001f,dir.sqrMagnitude);
            for(int j=Low(Min(a.y,b.y));j<=y1;j++)
            for(int i=x0;i<=x1;i++)
            {
                var delta=new Vector2(Map(i),Map(j))-a;
                float t=Clamp01(Vector2.Dot(delta,dir)*inv);
                float d=Lerp(radius,end,t)-(delta-dir*t).magnitude;
                field[i,j]=cut?Min(field[i,j],-d):Max(field[i,j],d);
            }
        }
        static void Range(float[,] field,bool cut,params (int X,int Y,int Radius)[] anchors)
        {
            for(int i=1;i<anchors.Length;i++)
            {
                var a=anchors[i-1];var b=anchors[i];
                Brush(field,new Vector2(a.X,a.Y),a.Radius,new Vector2(b.X,b.Y),b.Radius,cut);
            }
        }

        public WarGeography(WarFront world)
        {
            Version=world.MapVersion;
            // The southern lowlands have two deep estuaries and a long spit.
            var shape=Grid();
            Range(shape,false,(35,890,14),(188,855,103),(286,816,101),(412,857,123),
                (537,903,96),(661,858,136),(807,833,72),(918,909,12));
            Range(shape,false,(140,714,10),(218,762,65),(318,794,65),(420,734,49));
            Range(shape,false,(569,725,27),(627,797,96),(766,803,66),(817,708,21));
            Range(shape,true,(371,981,39),(335,897,17),(360,839,7),(347,786,4));
            Range(shape,true,(493,691,46),(479,759,18),(497,840,5));
            Range(shape,true,(689,694,43),(695,773,9),(720,804,5));
            // Western folded highlands, with a rocky cape above a sheltered sound.
            Range(shape,false,(411,97,30),(335,126,84),(185,172,129),(140,305,119),
                (170,450,98),(98,569,66),(106,664,35),(62,733,9));
            Range(shape,false,(143,210,104),(286,297,94),(399,279,32));
            Range(shape,false,(225,325,100),(268,404,37),(253,442,12));
            Range(shape,false,(103,526,60),(204,539,56),(239,590,9));
            Range(shape,false,(306,56,49),(222,92,60),(79,124,48),(18,109,10));
            Range(shape,true,(5,370,58),(98,352,18),(138,330,7));
            Range(shape,true,(442,171,38),(343,194,10),(261,155,5));
            Range(shape,true,(0,484,24),(155,463,8),(163,429,6));
            // Broken eastern peninsula and outer fjords.
            Range(shape,false,(589,40,9),(653,128,64),(777,165,121),(893,206,94),
                (897,367,95),(851,488,102),(932,600,51),(911,675,43),(970,778,8));
            Range(shape,false,(686,143,57),(731,298,100),(824,334,82));
            Range(shape,false,(653,519,12),(729,496,48),(830,507,61));
            Range(shape,true,(1010,313,47),(922,337,20),(866,287,9),(826,288,6));
            Range(shape,true,(1000,550,37),(894,489,13),(882,423,7));
            Range(shape,true,(708,405,28),(789,437,10),(826,414,6));
            // Reefs, volcanic island chains and sheltered headlands continue
            // beyond the playable border, without encircling the map.
            Range(shape,false,(146,683,8),(185,669,28),(207,678,14));
            Range(shape,false,(212,615,27),(269,643,10),(299,687,19));
            Range(shape,false,(266,581,10),(320,563,33),(371,589,13));
            Range(shape,false,(331,607,8),(348,637,31),(397,660,10));
            Range(shape,false,(403,639,13),(437,663,24),(468,701,13));
            Range(shape,false,(479,27,8),(445,99,19),(473,162,6));
            Range(shape,false,(540,61,12),(565,118,25),(532,186,18),(539,223,7));
            Range(shape,false,(434,229,13),(471,255,14),(503,286,31),(536,316,11));
            Range(shape,false,(447,300,10),(427,335,15),(499,379,27),(531,383,9));
            Range(shape,false,(427,511,9),(496,502,40),(550,540,13));
            Range(shape,false,(840,687,13),(785,650,26),(733,664,16),(693,643,7));
            Range(shape,false,(739,568,10),(689,607,22),(672,658,17),(621,667,6));
            Range(shape,false,(600,530,9),(650,529,28),(691,562,10));
            Range(shape,false,(579,554,24),(565,601,14),(549,625,6));
            Range(shape,false,(44,61,11),(95,29,21),(119,28,7));
            Range(shape,false,(13,747,16),(45,773,10));
            Range(shape,false,(64,956,6),(133,994,21),(185,986,9));
            Range(shape,false,(811,1014,8),(875,981,19),(947,992,7));
            Range(shape,false,(972,76,22),(910,29,7));
            Range(shape,false,(865,744,9),(898,794,18),(940,826,7));

            Vector2 Seat(int id)=>new(world.Seats[id].X,world.Seats[id].Y);
            Vector2 Site(int id)=>new(world.Sites[id].X,world.Sites[id].Y);
            void Road(Vector2[] line,bool bridge)
            {
                Roads.Add((line,bridge));
                for(int i=1;i<line.Length;i++)Brush(clear,line[i-1],3,line[i],3);
            }
            world.Roads??=new WarRules.NpcRoads(world);
            foreach(var (points,bridge) in world.Roads.Links)
            {
                var line=new Vector2[points.Length];
                for(int i=0;i<points.Length;i++)line[i]=new Vector2(points[i].X,points[i].Y);
                Road(line,bridge);
            }
            for(int n=0;n<3;n++)
            {
                int border=n*7;
                Road(new[]{Site(border+5),Site(21)},true);
                Road(new[]{Site(border+6),Site(21)},true);
                Ports.Add(Site(border+2));Harbours.Add(Contract(n,6));
            }
            for(int i=0;i<world.Sites.Count;i++)
            {
                var p=Site(i);
                float r=i==21?39:i%7==2?19:23+i*17%11;
                Brush(shape,p,r,p,r);
            }
            for(int n=0;n<3;n++)
            for(int m=2;m<=8;m++)
            {
                if(m==4)continue;
                var p=Contract(n,m);
                var axis=new Vector2(Cos(m*5+n),Sin(m*5+n));
                Brush(shape,p,m==6?23:19,p+axis*(14+m),9);
            }
            // Mountain chains, kept clear of the road network below.
            Range(ridge,false,(46,242,17),(190,90,34),(276,129,36),(373,87,13));
            Range(ridge,false,(108,576,17),(135,414,34),(227,321,27),(276,220,12));
            Range(ridge,false,(620,146,11),(764,184,29),(878,113,32),(954,243,13));
            Range(ridge,false,(822,337,12),(856,475,37),(936,546,18),(941,668,12));
            Range(ridge,false,(127,854,13),(232,804,25),(298,889,18));
            Range(ridge,false,(385,920,10),(519,878,23),(634,928,20),(784,887,13));
            for(int j=0;j<=Cells;j++)
            for(int i=0;i<=Cells;i++)
            {
                float x=Map(i),y=Map(j);
                float Bend(float seed)=>47*(PerlinNoise(x*.014f+seed,y*.014f)-.5f)
                    +19*(PerlinNoise(x*.043f,y*.043f+seed)-.5f);
                float fine=8*(PerlinNoise(x*.091f+7,y*.091f+9)-.5f);
                float d=At(shape,x+Bend(13),y+Bend(41))+fine;
                land[i,j]=Min(d,WarFront.MapCenter+37-Max(Abs(x-WarFront.MapCenter),Abs(y-WarFront.MapCenter)));
                ridge[i,j]+=Bend(27);
            }
            // Connect the three convoy lanes to the open sea. Erode both
            // banks of the eastern peninsula, leaving two large offshore isles.
            Range(land,true,(1,715,49),(106,742,28),(153,744,17),(177,706,9),
                (233,675,11),(278,636,15),(312,588,15),(366,544,16),(399,490,14),
                (359,462,11),(337,425,23),(318,390,11),(312,366,6));
            Range(land,true,(198,694,12),(230,690,14),(245,712,13),(275,719,13),(312,709,11),(329,682,9));
            Range(land,true,(537,-5,26),(515,90,27),(496,155,19),(484,209,18),
                (506,231,11),(552,246,15),(571,277,10),(573,314,10),(598,348,15),
                (652,325,21),(673,291,15),(641,258,12),(638,230,9));
            Range(land,true,(596,350,16),(537,372,7),(525,441,14),(492,451,15),
                (469,470,10),(426,464,13),(397,491,12));
            Range(land,true,(568,613,9),(600,664,18),(638,690,14),(682,675,7),
                (708,635,12),(739,619,8),(789,598,11),(802,583,7),(830,538,16),
                (866,514,9),(923,489,12),(970,449,19),(1037,472,45));
            Range(land,true,(976,886,34),(871,840,29),(858,782,22),(834,747,13),
                (850,695,17),(819,667,12),(849,620,15),(923,584,9),(993,592,30));
            Range(land,true,(41,50,37),(137,115,11),(175,120,5),(228,143,10),(286,107,7));
            Range(land,true,(833,35,41),(854,155,17),(813,192,13),(781,181,6));
            Range(land,true,(629,330,12),(617,343,12),(587,351,10));
            Range(land,true,(650,445,6),(635,422,10),(619,402,6),(601,364,9));
            Range(land,true,(691,460,11),(668,470,10),(694,511,9),(728,555,7),(748,614,9));
            Range(land,true,(456,497,10),(423,517,8),(452,573,14),(463,630,13),
                (491,662,10),(546,649,14),(586,659,12));
            // Preserve foundations, wet convoy destinations and dock approaches
            // even where the noisy shore would otherwise run through them.
            void Lot(Vector2 p,float width)
            {
                Brush(land,p,width,p,width);
                Brush(clear,p,width*.8f,p,width*.8f);
            }
            for(int n=0;n<3;n++)
            {
                var convoy=Contract(n,4);
                Brush(land,convoy,17,convoy,17,true);
                var pier=Contract(n,6);
                Channel(Seat(n*32+1),pier);Channel(pier,Contract(n,5));
                Approach(Seat(n*32+1),WarRules.Berth(world,n));
                var beach=Contract(n,5);
                Approach(beach,WarSea.Main.Anchorage(beach.x,beach.y));
                for(int m=2;m<=8;m++)if(m!=4)Lot(Contract(n,m),13);
            }
            foreach(var p in Ports)Dock(p,18);
            foreach(var p in Harbours)Dock(p,21);
            foreach(var s in world.Sites)Lot(Site(s.Id),s.Id==21?27:14);
            foreach(var s in world.Seats)Lot(Seat(s.Id),17);
            void Approach(Vector2 beach,WarPoint berth)
            {
                var wet=new Vector2(berth.X,berth.Y);
                Approaches.Add((beach,wet));
                Brush(clear,beach,3,wet,5);
            }
            void Channel(Vector2 a,Vector2 b)
            {
                var v=(b-a).normalized;
                Brush(land,a+v*25,11,b-v*21,9,true);
            }
            void Dock(Vector2 p,float depth)
            {
                var center=p+Vector2.up*depth;
                var side=Vector2.right*12;
                Brush(land,center-side-Vector2.up*5,6,center+side-Vector2.up*5,6);
                Brush(land,center-side+Vector2.up*11,11,center+side+Vector2.up*11,11,true);
                Brush(clear,p,6,center,14);
            }
        }

        public static Vector2 Contract(int nation,int mission)
        {
            var p=WarFront.ContractPoint(nation,mission);
            return new Vector2(p.X,p.Y);
        }
    }
}
