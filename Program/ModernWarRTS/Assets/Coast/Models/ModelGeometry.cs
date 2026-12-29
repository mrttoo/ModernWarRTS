using System.Collections.Generic;
using UnityEngine;

namespace Coast
{
    // One flat-shaded mesh per moving piece. Geometry is built once per variant.
    internal sealed partial class ModelGeometry
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Color32> colors = new();
        readonly List<int> indices = new();
        readonly bool compact, repeated;
        public readonly int Detail;
        public bool Full=>Detail==0;
        public bool Far=>Detail==2;
        public bool Empty=>indices.Count==0;

        public ModelGeometry(Kind unit=Kind.Count,bool enemy=false,int detail=0)
        {
            Detail=detail;
            // Budget the entire assembled unit, including all three riflemen
            // and the four independent weapon stations on a fortress.
            repeated=unit==Kind.Boss || (unit==Kind.Infantry&&!enemy);
            compact=detail>0 || repeated || unit is Kind.Tank or Kind.Artillery or Kind.AA or Kind.Heavy
                or Kind.Hybrid or Kind.Mortar or Kind.Rocket or Kind.Raider or Kind.Destroyer
                or Kind.Escort or Kind.Frigate or Kind.Repair;
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if(vertices.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            // Portrait framing reads the shared vertices in camera space.
            return mesh;
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, int color, Vector3? last = null)
        {
            int i = vertices.Count;
            var n = Vector3.Cross(b - a, c - a);
            float magnitude = n.magnitude;
            if (magnitude < .00000001f) return;
            n /= magnitude;
            bool flip = Vector3.Dot(a - inside, n) < 0;
            if (flip) n = -n;
            var tint = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            if (last.HasValue) vertices.Add(last.Value);
            for (int j = i; j < vertices.Count; j++)
            {
                colors.Add(tint);
                normals.Add(n);
            }
            indices.Add(i);
            indices.Add(flip ? i + 2 : i + 1);
            indices.Add(flip ? i + 1 : i + 2);
            if (!last.HasValue) return;
            indices.Add(i);
            indices.Add(flip ? i + 3 : i + 2);
            indices.Add(flip ? i + 2 : i + 3);
        }

        static Vector3 Mean(Vector3[] points)
        {
            var sum = Vector3.zero;
            foreach (Vector3 point in points) sum += point;
            return sum / points.Length;
        }

        void Join(Vector3[] a, Vector3[] b, int color, bool capA = true, bool capB = true, int roof = -1)
        {
            var inside = (Mean(a) + Mean(b)) * .5f;
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i + 1) % a.Length;
                Face(a[i], a[j], b[j], inside, color, b[i]);
            }
            for (int i = 2; i < a.Length; i++)
            {
                if (capA) Face(a[0], a[i - 1], a[i], inside, color);
                if (capB) Face(b[0], b[i - 1], b[i], inside, roof < 0 ? color : roof);
            }
        }

        static Vector3[] Rect(float x, float y, float z, float l, float w, float cut)
        {
            float x0 = x - l / 2, x1 = x + l / 2, z0 = z - w / 2, z1 = z + w / 2;
            if (cut <= 0)
                return new Vector3[] { new(x0,y,z0), new(x1,y,z0), new(x1,y,z1), new(x0,y,z1) };
            float k = Mathf.Min(cut, .43f * Mathf.Min(l, w));
            return new Vector3[] {
                new(x0+k,y,z0), new(x1-k,y,z0), new(x1,y,z0+k), new(x1,y,z1-k),
                new(x1-k,y,z1), new(x0+k,y,z1), new(x0,y,z1-k), new(x0,y,z0+k)
            };
        }

        // Armored slab with clipped corners, sloping walls and a narrow highlight bevel.
        public void Armor(float x, float y, float z, float l, float h, float w, int color,
            float cut = .018f, float taper = 0f, float bevel = .006f, float shift = 0f)
        {
            float roof = y + h/2;
            if(!Full)
            {
                float thin=Far?.036f:.012f;
                if(Mathf.Max(l,Mathf.Max(h,w))<thin*1.55f)return;
                if((w<thin && (l<thin||h<thin))||(l<thin&&h<thin))return;
                bevel=0;
                if(Mathf.Min(l,w)<(Far?.21f:.092f))cut=0;
            }
            if(compact)
            {
                bool small=Mathf.Min(l,w)<(repeated?.055f:.035f);
                if(small)cut=0;
                if(repeated||small||h<.06f)bevel=0;
            }
            float edge = Mathf.Min(bevel, .25f * h, .2f * (Mathf.Min(l, w) - 2*taper));
            float foot = compact?0:Mathf.Min(edge*.68f,Mathf.Min(l,w)*.1f);
            var lower = Rect(x, y - h/2 + foot, z, l, w, cut);
            if(foot>0)Join(Rect(x,y-h/2,z,l-2*foot,w-2*foot,cut),lower,Tone(color,.77f),true,false);
            var upper = Rect(x + shift, roof - edge, z, l - taper*2, w - taper*2, cut);
            Join(lower, upper, color, foot<=0, edge <= 0);
            if (edge > 0)
            {
                // A narrow enamel edge reads as a highlight even at portrait scale.
                int lip = color + ((0xFFFFFF - color) & 0xF8F8F8) / 8;
                if(compact)
                {
                    Join(upper,Rect(x+shift,roof,z,l-2*(taper+edge),w-2*(taper+edge),cut),lip,false,true,color);
                    return;
                }
                var crown=Rect(x+shift,roof-edge*.28f,z,l-2*(taper+edge*.32f),w-2*(taper+edge*.32f),cut);
                Join(upper,crown,lip,false,false);
                Join(crown,Rect(x + shift, roof, z, l - 2*(taper+edge), w - 2*(taper+edge), cut),Tone(lip,1.08f),false,true,color);
            }
        }

        public void Box(float x, float y, float z, float l, float h, float w, int color) =>
            Armor(x, y, z, l, h, w, color, 0, 0, 0);

        // Convex profiles in the X/Y or X/Z planes.
        public void Side(float z, float depth, int color, params (float x, float y)[] points)
        {
            var a = new Vector3[points.Length];
            var b = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                a[i] = new Vector3(points[i].x, points[i].y, z - depth/2);
                b[i] = new Vector3(points[i].x, points[i].y, z + depth/2);
            }
            Join(a,b,color);
        }

        public void Plan(float y, float height, int color, params (float x, float z)[] points)
        {
            var a = new Vector3[points.Length];
            var b = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                a[i] = new Vector3(points[i].x, y - height/2, points[i].z);
                b[i] = new Vector3(points[i].x, y + height/2, points[i].z);
            }
            Join(a,b,color);
        }

        static Vector3[] Circle(Vector3 center, Vector3 u, Vector3 v, float r, int sides, float offset)
        {
            var pts = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = (i + offset) * Mathf.PI * 2 / sides;
                pts[i] = center + (Mathf.Cos(angle) * u + Mathf.Sin(angle) * v) * r;
            }
            return pts;
        }

        static int Tone(int rgb,float factor)
        {
            int Channel(int shift)=>Mathf.Min(255,Mathf.RoundToInt(((rgb>>shift)&255)*factor));
            return Channel(16)<<16 | Channel(8)<<8 | Channel(0);
        }

        // Open-centred rings. The four surfaces have independent winding, including
        // the inside of the lip, so light reaches the ends of recessed optics.
        public void Ring(Vector3 a,Vector3 b,float outer,float inner,int color,int sides=16)
        {
            if(Far||(!Full&&outer<.039f))return;
            if(!Full)sides=8;
            if(compact)sides=Mathf.Min(sides,repeated?8:outer<.035f?10:14);
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.95f?Vector3.forward:Vector3.up).normalized;
            var v=Vector3.Cross(axis,u);
            var lo=Circle(a,u,v,outer,sides,.5f);
            var hi=Circle(b,u,v,outer,sides,.5f);
            var near=Circle(a,u,v,inner,sides,.5f);
            var far=Circle(b,u,v,inner,sides,.5f);
            int shadow=Tone(color,.58f),edge=Tone(color,1.15f);
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                Face(lo[i],lo[j],hi[j],a,color,hi[i]);
                Face(near[i],near[j],far[j],lo[i],shadow,far[i]);
                Face(lo[i],lo[j],near[j],b,color,near[i]);
                Face(hi[i],hi[j],far[j],a,edge,far[i]);
            }
        }

        // Bend a continuous tube through the control points, with a shared
        // cross-section on each bend so there are no gaps on the outside.
        public void Pipe(float radius,int color,params Vector3[] points)
        {
            if(!Full)return;
            Vector3[] previous=null;
            var guide=Vector3.up;
            for(int i=0;i<points.Length;i++)
            {
                var d=(points[Mathf.Min(i+1,points.Length-1)]-points[Mathf.Max(0,i-1)]).normalized;
                if(Mathf.Abs(Vector3.Dot(guide,d))>.96f)
                    guide=Mathf.Abs(d.z)<.85f?Vector3.forward:Vector3.right;
                var u=Vector3.Cross(d,guide).normalized;
                guide=Vector3.Cross(u,d);
                var section=Circle(points[i],u,guide,radius,compact?5:8,0);
                if(previous!=null)Join(previous,section,color,i==1,i==points.Length-1);
                previous=section;
            }
        }

        public void Rod(Vector3 a, Vector3 b, float radius, int color, int sides = 8, float end = -1)
        {
            // Keep square launch tubes, hex bolts and octagonal structures angular.
            if(!Full)
            {
                if(radius<(Far?.017f:.008f) && (b-a).sqrMagnitude<(Far?.092f:.022f))return;
                sides=Mathf.Min(sides,radius>.24f?10:Far?5:7);
            }
            if(compact)sides=Mathf.Min(sides,radius>.24f?16:repeated?7:radius<.021f?7:12);
            else if(sides>=10 && radius>=.022f)sides*=2;
            else if(sides==8 && radius>=.014f && radius<.26f)sides=12;
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .95f ? Vector3.forward : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            if(end<0)end=radius;
            if(!compact && sides>=12 && Mathf.Min(radius,end)>.012f)
            {
                float r=Mathf.Min((b-a).magnitude*.2f,Mathf.Min(radius,end)*.09f);
                var lower=Circle(a+axis*r,u,v,radius,sides,.5f);
                var upper=Circle(b-axis*r,u,v,end,sides,.5f);
                Join(Circle(a,u,v,radius-r,sides,.5f),lower,Tone(color,.8f),true,false);
                Join(lower,upper,color,false,false);
                Join(upper,Circle(b,u,v,end-r,sides,.5f),Tone(color,1.16f),false,true);
            }
            else Join(Circle(a,u,v,radius,sides,.5f), Circle(b,u,v,end,sides,.5f),color);
        }

        public void Drum(float x, float y, float z, float r, float h, int color, int sides = 10, float end = -1) =>
            Rod(new(x, y - h/2, z), new(x, y + h/2, z), r, color, sides, end);

        // A hollow tube with a bright milled rim, dark internal wall and recessed bore.
        public void Barrel(Vector3 a, Vector3 b, float r, int casing, int lip, int sides = 12)
        {
            if(!Full)
            {
                var direction=(b-a).normalized;
                int n=Far?6:8;
                Rod(a,b,r,casing,n);
                Rod(b-direction*r*.28f,b+direction*r*.025f,r*1.05f,lip,n);
                Rod(b,b+direction*r*.06f,r*.72f,0x141827,n);
                return;
            }
            sides=compact?(repeated?10:16):sides*3;
            var axis = (b-a).normalized;
            var u = Vector3.Cross(axis,Vector3.up).normalized;
            var v = Vector3.Cross(axis,u);
            var heel = Circle(a,u,v,r,sides,.5f);
            var edge = Circle(b-axis*r*.13f,u,v,r,sides,.5f);
            var rim = Circle(b,u,v,r*.93f,sides,.5f);
            var mouth = Circle(b,u,v,r*.72f,sides,.5f);
            var back = Circle(a,u,v,r*.64f,sides,.5f);
            Join(heel,edge,casing,true,false);
            Join(edge,rim,lip,false,false);
            // Retaining collar with a rolled edge, behind the recessed muzzle.
            var collar=b-axis*(r*.56f);
            var start=Circle(collar-axis*r*.19f,u,v,r*1.005f,sides,.5f);
            var ridge=Circle(collar-axis*r*.11f,u,v,r*1.08f,sides,.5f);
            var cap=Circle(collar+axis*r*.07f,u,v,r*1.08f,sides,.5f);
            Join(start,ridge,casing,false,false);
            Join(ridge,cap,lip,false,false);
            Join(cap,Circle(collar+axis*r*.13f,u,v,r,sides,.5f),casing,false,false);
            for (int i = 0; i < sides; ++i)
            {
                int j = (i+1)%sides;
                Face(rim[i],rim[j],mouth[j],a,lip,mouth[i]);
                Face(mouth[i],mouth[j],back[j],rim[i],0x211E2B,back[i]);
                Face(back[i],back[j],a,a-axis,0x090C16);
            }
        }

        // Open-backed surface of revolution, seated in the track body. Each
        // concentric step shares a boundary with the next instead of stacking caps.
        public void Wheel(float x,float y,float phase)
        {
            var center=new Vector3(x,y,.07f);
            Vector3 Radial(int j,int count)=>new(Mathf.Cos(j*2*Mathf.PI/count),Mathf.Sin(j*2*Mathf.PI/count),0);
            Vector3 Point(int j,float r,float z)=>center+Radial(j,14)*r+Vector3.forward*z;
            for(int i=0;i<14;i++)
            {
                var a=Point(i,.068f,0);var b=Point(i+1,.068f,0);
                void Step(float r,float z,int color)
                {
                    var c=Point(i+1,r,z);var d=Point(i,r,z);
                    Face(a,b,c,center-Vector3.forward*.1f,color,d);
                    a=d;b=c;
                }
                Step(.066f,.015f,0x161A27);
                Step(.057f,.019f,0x474F64);
                Step(.048f,.024f,0x9BA7BE);
                Step(.043f,.021f,0x566078);
                Step(.022f,.021f,0x31384D);
                Step(.019f,.029f,0x7284A1);
                Face(a,b,center+Vector3.forward*.031f,center,0xAAB6CC);
            }
            for(int i=0;i<6;i++)
            {
                float t=(i-phase)*Mathf.PI/3;
                var d=new Vector3(Mathf.Cos(t),Mathf.Sin(t),0);
                var w=new Vector3(-d.y,d.x,0);
                var p=center+Vector3.forward*.022f;
                var a=p+d*.021f;var b=p+d*.045f;
                Face(a-w*.008f,b-w*.005f,b+w*.005f,center,0x8793AB,a+w*.008f);
                var lug=p+d*.035f+Vector3.forward*.001f;
                Face(lug-d*.005f,lug-w*.005f,lug+d*.005f,center,0xE5DFD3,lug+w*.005f);
            }
        }

        public void TrackShoe(Vector2 c,Vector2 along,Vector2 outward,int color)
        {
            Vector3 At(float x,float y,float z)
            {
                var p=c+x*along+y*outward;
                return new Vector3(p.x,p.y,z);
            }
            var inside=At(0,0,0);
            var a=At(-1,-1,.083f);var b=At(1,-1,.083f);
            var d=At(-1,1,.083f);var e=At(1,1,.083f);
            var width=Vector3.forward*.166f;
            Face(a,b,e,inside,color,d);
            Face(a-width,b-width,e-width,inside,color,d-width);
            Face(a,d,d-width,inside,color,a-width);
            Face(b,e,e-width,inside,color,b-width);
            Face(d,e,e-width,inside,color,d-width);
            Face(At(-.75f,1.16f,-.05f),At(.75f,1.16f,-.05f),At(.75f,1.16f,.05f),inside,0x161A27,At(-.75f,1.16f,.05f));
            for(int sign=-1;sign<=1;sign+=2)
            {
                float z=.066f*sign;
                Face(At(-.52f,1.18f,z-.009f),At(.52f,1.18f,z-.009f),At(.52f,1.18f,z+.009f),inside,0x8793AB,At(-.52f,1.18f,z+.009f));
            }
            Face(At(-.33f,0,.084f),At(0, .78f,.084f),At(.33f,0,.084f),inside,0x9AAAC1,At(0,-.78f,.084f));
        }

        public void Dish(Vector3 basePoint, Vector3 axis, float radius, int shell, int lining, int lip)
        {
            Vector3 u = Vector3.Cross(axis, Vector3.forward).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            var rim = basePoint + axis * (.46f * radius);
            int segments=Full?32:Far?8:16;
            var back = Circle(basePoint, u, v, .29f * radius, segments, 0);
            var shoulder=Circle(basePoint+axis*(.18f*radius),u,v,.71f*radius,segments,0);
            var outside = Circle(rim, u, v, radius, segments, 0);
            var edge = Circle(rim + axis * (.09f * radius), u, v, radius, segments, 0);
            var inner = Circle(rim + axis * (.09f * radius), u, v, .91f * radius, segments, 0);
            var bowl=Circle(basePoint+axis*(.24f*radius),u,v,.52f*radius,segments,0);
            Join(back, shoulder, shell, true, false);
            Join(shoulder, outside, shell, false, false);
            Join(outside, edge, lip, false, false);
            for (int i = 0; i < segments; i++)
            {
                int j = (i+1)%segments;
                Face(edge[i],edge[j],inner[j],basePoint,lip,inner[i]);
                Face(inner[i],inner[j],bowl[j],basePoint-axis,lining,bowl[i]);
                Face(bowl[i],bowl[j],basePoint+axis*(.11f*radius),basePoint-axis,lining);
                if(Full&&i%4==0)
                {
                    Rod(back[i],shoulder[i],radius*.025f,lip,5);
                    Rod(shoulder[i],outside[i],radius*.025f,lip,5);
                }
            }
        }

        public void Dome(float x, float y, float z, float rx, float ry, float rz, int color, int sides = 10, int rings = 3, float lower = 0)
        {
            var center = new Vector3(x,y,z);
            if(!Full){sides=Far?6:9;rings=Far?2:3;}
            if(!compact){sides*=2;rings+=5;}
            Vector3[] prev = null;
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.Lerp(lower, 1.45f, i / (float)rings);
                var pts = Circle(center + Vector3.up * (Mathf.Sin(a) * ry), Vector3.right * rx, Vector3.forward * rz, Mathf.Cos(a), sides, 0);
                if (prev != null) Join(prev, pts, color, i == 1, i == rings);
                prev = pts;
            }
        }

        // Alternating seams make a triangulated shell for the fortress radar.
        public void Radome(float radius)
        {
            Vector3[] previous = null;
            for (int row = 0; row < 5; row++)
            {
                float a = -.79f + row*.492f;
                var ring = Circle(Vector3.up*(radius*Mathf.Sin(a)),Vector3.right,Vector3.forward,
                    radius*Mathf.Cos(a),9,(row%2)*.5f);
                for (int i = 0; i < ring.Length; i++)
                {
                    int next = (i+1)%ring.Length;
                    if (previous != null)
                    {
                        var apex = row%2 == 1 ? ring[i] : ring[next];
                        var foot = row%2 == 1 ? previous[next] : previous[i];
                        Face(previous[i],previous[next],apex,Vector3.zero,i%3 == 0 ? 0xC12B25 : 0xDF3028);
                        Face(ring[i],ring[next],foot,Vector3.zero,i%3 == 1 ? 0xEF422D : 0xE53829);
                    }
                    if (row == 4) Face(ring[i],ring[next],Vector3.up*radius,Vector3.zero,0xF34A34);
                }
                previous = ring;
            }
        }

        // Lengthwise sections for ship hulls, noses and canopies.
        public void Loft(int color, params (float x, float y, float height, float width)[] sections)
        {
            Vector3[] prev = null;
            for (int i = 0; i < sections.Length; i++)
            {
                var (x,y,h,w) = sections[i];
                Vector3[] pts = Far?new Vector3[]{
                    new(x,y-.5f*h,-.37f*w),new(x,y-.5f*h,.37f*w),
                    new(x,y,.5f*w),new(x,y+.5f*h,.37f*w),
                    new(x,y+.5f*h,-.37f*w),new(x,y,-.5f*w)
                }:new Vector3[]{
                    new(x, y - .5f*h, -.30f*w), new(x, y - .5f*h, .30f*w),
                    new(x, y - .34f*h, .42f*w), new(x, y - .1f*h, .5f*w),
                    new(x, y + .23f*h, .5f*w), new(x, y + .404f*h, .44f*w),
                    new(x, y + .5f*h, .34f*w), new(x, y + .5f*h, -.34f*w),
                    new(x, y + .404f*h, -.44f*w), new(x, y + .23f*h, -.5f*w),
                    new(x, y - .1f*h, -.5f*w), new(x, y - .34f*h, -.42f*w)
                };
                if (prev != null) Join(prev, pts, color, i == 1, i == sections.Length - 1);
                prev = pts;
            }
        }
    }
}
