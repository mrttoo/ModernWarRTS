using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Coast
{
    // One transparent batch for world-space markings, tracers and short-lived effects.
    sealed partial class Signals
    {
        readonly Mesh mesh;
        readonly Material mat;
        readonly List<int> triangles = new(12288);
        readonly List<Color32> colors = new(8192);
        readonly List<Vector3> points = new(8192);
        Vector3 up,right=Vector3.right;
        public void Orient(Transform camera){right=camera.right;up=camera.up;}
        public Signals(Transform parent, Vector3 cameraUp)
        {
            up=cameraUp;
            var go=new GameObject("World signals");
            go.transform.SetParent(parent);
            mesh=new Mesh{name="Dynamic markings",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            mat=new Material(Resources.Load<Shader>("CoastOverlay"));
            r.sharedMaterial=mat;
        }
        public void Dispose(){Object.Destroy(mat);Object.Destroy(mesh);}
        void Tri(Vector3 a,Vector3 b,Vector3 c,Color color)
        {
            int i=points.Count;
            points.Add(a);points.Add(b);points.Add(c);
            Color32 packed=color;
            colors.Add(packed);colors.Add(packed);colors.Add(packed);
            triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
        {
            int i=points.Count;
            Tri(a,b,c,color);
            points.Add(d);colors.Add(color);
            triangles.Add(i+2);triangles.Add(i+3);triangles.Add(i);
        }
        public void FogSector(Vector3 center,Vector3 a,Vector3 b,Color fill,Color left,Color right)
        {
            if(fill.a<=0&&left.a<=0&&right.a<=0)return;
            int i=points.Count;
            Tri(center,a,b,fill);
            colors[i+1]=left;
            colors[i+2]=right;
        }
        // Tapered, camera-facing streak with a soft trailing edge.
        public void Wisp(Vector3 tail,Vector3 tip,float halfWidth,Color ink)
        {
            var span=Vector3.Cross(Vector3.Cross(up,right),tip-tail).normalized*halfWidth;
            var mid=Vector3.Lerp(tail,tip,.74f);
            var clear=ink;
            clear.a=0;
            int i=points.Count;
            Quad(tail,mid-span,tip,mid+span,ink);
            colors[i]=clear;
        }
        public void Crystal(Vector3 p,Vector3 axis,float radius,float phase,float alpha)
        {
            var broad=Disc(phase)*radius;
            var ridge=Disc(phase+1.57f)*radius*.44f;
            var tip=p+axis;
            var foot=p-axis*.32f;
            var face=p+ridge;
            Tri(foot,p-broad,face,Hud.Hex(0x307AC6,alpha));
            Tri(foot,face,p+broad,Hud.Hex(0x92E7FF,alpha));
            Tri(p-broad,tip,face,Hud.Hex(0x64D9FF,alpha));
            Tri(face,tip,p+broad,Hud.Hex(0xE5FFFF,alpha));
        }
        public void Tile(Vector3 center,float w,float h,Color color)
        {
            Vector3 x=Vector3.right*(w*.5f),z=Vector3.forward*(h*.5f);
            Quad(center-x-z,center+x-z,center+x+z,center-x+z,color);
        }
        public void Line(Vector3 a,Vector3 b,float width,Color color,bool billboard=false)
        {
            Vector3 normal=billboard?Vector3.Cross(up,right):Vector3.up;
            Vector3 side=Vector3.Cross(normal,b-a).normalized*(width*.5f);
            Quad(a+side,b+side,b-side,a-side,color);
        }
        public void Brackets(Vector3 c,Color ink,float radius=.47f)
        {
            for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2)
            {
                Vector3 origin=c+new Vector3(x,0,y)*radius;
                Vector3 a=Vector3.right*x,b=Vector3.forward*y;
                Line(origin-a*.155f,origin+a*.018f,.045f,ink);
                Line(origin-b*.155f,origin+b*.018f,.045f,ink);
            }
        }
        static Vector3 Rad(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        public void Ring(Vector3 center,float radius,float width,Color ink,float fill=0,int steps=96)
        {
            Vector3 last=Vector3.right;
            var shade=ink;shade.a=fill;
            for(int i=1;i<=steps;i++)
            {
                var next=Rad(Mathf.PI*2*i/steps);
                Vector3 a=center+last*radius,b=center+next*radius;
                if(fill>0)Tri(a,b,center,shade);
                if(width>0)Quad(a,b,b-next*width,a-last*width,ink);
                last=next;
            }
        }
        // Raised leading edge with a transparent skirt trailing along the ground.
        public void PressureWave(Vector3 center,float radius,float width,float height,Color ridge)
        {
            var clear=ridge;
            clear.a=0;
            var last=Vector3.right;
            float inner=Mathf.Max(0,radius-width);
            for(int i=1;i<=96;i++)
            {
                var next=Rad(Mathf.PI*2*i/96);
                var a=center+last*radius+Vector3.up*height;
                var b=center+next*radius+Vector3.up*height;
                int j=points.Count;
                Quad(a,b,center+next*inner,center+last*inner,ridge);
                colors[j+2]=colors[j+3]=clear;
                Quad(a,b,center+next*(radius+.24f),center+last*(radius+.24f),ridge);
                colors[j+6]=colors[j+7]=clear;
                last=next;
            }
        }
        public void HexTile(Vector3 center,Color fill,Color rim,float width,float size=1)
        {
            for(int i=0;i<6;i++)
            {
                var a=Rad(Mathf.PI*(.5f-i/3f))*StageHex.Radius*size;
                var b=Rad(Mathf.PI*(.5f-(i+1)/3f))*StageHex.Radius*size;
                if(fill.a>0)Tri(center,center+a,center+b,fill);
                if(width>0)Line(center+a,center+b,width,rim);
            }
        }
        public void Reach(Vector2 cell,float radius,float minimum,int stage,Kind kind)
        {
            var board=Stages.Get(stage).board;
            for(int y=board.firstRow;y<=StageHex.LastRow;y++)
            for(int x=1;x<=StageHex.Width;x++)
            {
                int id=StageHex.Index(x,y);
                if(y>0&&board[id]==GroundType.Water)continue;
                var point=StageHex.Center(x,y);
                float d=StageHex.Distance(cell,point);
                if(d>radius+.0001f)continue;
                bool close=d<minimum||(!Rules.Air(kind)&&!Rules.Indirect(kind)&&kind!=Kind.AA&&!board.Clear(StageHex.Index(cell),id));
                int color=close?0xFF5741:0x54FFEA;
                HexTile(Field.At(point)+Vector3.up*(.038f+board.Height(id)),Hud.Hex(color,close?.21f:.15f),
                    Hud.Hex(color,.72f),.016f,.9f);
            }
        }
        public void Burst(Vector3 p,float r,Color col,int arms=7,float phase=0,float ratio=.41f)
        {
            var a=p+(right*Mathf.Cos(phase)+up*Mathf.Sin(phase))*r;
            for(int i=1;i<=arms*2;i++)
            {
                float k=phase+i*Mathf.PI/arms;
                var b=p+(right*Mathf.Cos(k)+up*Mathf.Sin(k))*(r*(i%2==1?ratio:1));
                Tri(a,b,p,col);
                a=b;
            }
        }
        Vector3 Disc(float angle)=>right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
        public void Glow(Vector3 p,float radius,Color light)
        {
            int baseIndex=points.Count;
            points.Add(p);colors.Add(light);
            light.a=0;
            for(int i=0;i<=12;i++)
            {
                points.Add(p+Disc(i*Mathf.PI/6)*radius);colors.Add(light);
                if(i==0)continue;
                triangles.Add(baseIndex);triangles.Add(baseIndex+i);triangles.Add(baseIndex+i+1);
            }
        }
        public void Ray(Vector3 tail,Vector3 head,float width,Color hot)
        {
            var side=Vector3.Cross(Vector3.Cross(up,right),head-tail).normalized*width;
            var core=Vector3.Lerp(tail,head,.75f);
            Quad(tail,core+side,head,core-side,hot);
            Quad(Vector3.Lerp(tail,head,.19f),core+side*.38f,head,core-side*.38f,Hud.Hex(0xFFFCEE,hot.a));
        }
        // Irregular polygon faces catch the light as individual clouds swell and fade.
        public void Puff(Vector3 p,float radius,float phase,Color paint)
        {
            float alpha=paint.a;
            Vector3 pivot=p+up*radius*.32f+right*radius*.19f;
            var prior=p+radius*Disc(phase);
            for(int i=1;i<=7;i++)
            {
                float angle=phase+i*(2*Mathf.PI/7);
                var next=p+Disc(angle)*radius*(i==7?1:1+.14f*Mathf.Cos(i*5+phase));
                Color face=paint*(.91f+.175f*Mathf.Sin(angle-.18f)+.055f*Mathf.Cos(i*4+phase));
                face.a=alpha;
                Tri(prior,next,pivot,face);
                prior=next;
            }
        }
        public void Chip(Vector3 p,float size,float phase,Color tint)
        {
            var x=Disc(phase)*size*1.38f;
            var y=Disc(phase+Mathf.PI*.5f)*size*.58f;
            var apex=p+Vector3.Cross(up,right)*size*.75f+x*.17f+y*.22f;
            var shadow=new Color(tint.r*.54f,tint.g*.51f,tint.b*.56f,tint.a);
            var light=Color.Lerp(tint,Color.white,.31f);light.a=tint.a;
            Tri(p-x-y,p+x-y,apex,shadow);
            Tri(p+x-y,p+x+y,apex,tint);
            Tri(p+x+y,p-x+y,apex,light);
            Tri(p-x+y,p-x-y,apex,shadow);
        }
        public void Pop(Vector3 p,float sz,float t)
        {
            Glow(p,sz*1.96f,Hud.Hex(0xFF870A,.56f));
            for(int i=0;i<9;i++)
            {
                float a=2.4f*i+t*.23f;
                var d=Disc(a)*sz;
                float extent=.92f+.47f*Mathf.Cos(i*3.9f);
                Ray(p+d*(extent+.5f),p+d*.3f,sz*.097f,Hud.Hex(0xFF8824));
            }
            Burst(p,sz*1.17f,Hud.Hex(0xF85E0B),8,t*.24f,.47f);
            Burst(p,sz,Hud.Hex(0xFFAC01),7,t*.2f,.49f);
            Burst(p,sz*.78f,Hud.Hex(0xFFDF27),7,t*.15f,.51f);
            Burst(p,sz*.55f,Hud.Hex(0xFFFDE5),7,-t*.25f,.52f);
        }
        public void Waterline(Vector3 p,Quaternion rotation,float length,float beam,float time,float speed,bool fort)
        {
            // Title, operation map and combat water sit at different heights.
            p.y=Mathf.Min(.021f,p.y+.019f);
            int count=fort?94:38;
            Vector3 prev=Vector3.zero;
            var foam=Hud.Hex(0xEBFFFF,.93f);
            for(int i=0;i<=count;i++)
            {
                float a=i*2*Mathf.PI/count;
                float crest=Mathf.Sin(a*9-time*3);
                float wave=Mathf.Cos(a*17+time*4.6f);
                Vector3 edge=rotation*new Vector3(length*Mathf.Cos(a),0,beam*Mathf.Sin(a));
                Vector3 tip=p+edge*(1+.057f*crest+.042f*wave);
                if(i>0)
                {
                    Line(prev,tip,.071f,Hud.Hex(0x89EAEF,.38f));
                    if(crest>-.32f||wave>0)Line(prev,tip,.022f+.013f*wave,foam);
                }
                prev=tip;
                float phase=Mathf.Repeat(i*.618f+time*.79f,1);
                Vector3 crestPoint=tip+edge.normalized*(phase*.14f);
                Ring(crestPoint,.016f+.029f*phase,0,foam,.89f*(1-phase),5);
                if(wave>.2f)
                    Line(crestPoint,crestPoint+Vector3.up*(.086f*wave)+edge.normalized*.074f,.015f,Hud.Hex(0xF4FEFF,.78f),true);
            }
            if(fort)return;
            if(speed>.04f)
            {
                Vector3 bow=p+rotation*Vector3.right*length*.88f;
                for(int s=-1;s<=1;s+=2)
                {
                    var side=rotation*Vector3.forward*s;
                    for(int n=0;n<11;n++)
                    {
                        float rise=Mathf.Repeat(time*1.94f+n*.618f,1);
                        var spray=bow+side*(beam*(.49f+rise*.89f))+rotation*Vector3.left*(rise*.49f)
                            +Vector3.up*(.69f*rise*(1-rise)*speed);
                        Puff(spray,.018f+.032f*(1-rise),n,Hud.Hex(0xC5FCFF,(1-rise)*speed));
                    }
                }
            }
        }
        public void End()
        {
            mesh.Clear();mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            points.Clear();colors.Clear();triangles.Clear();
        }
    }
}
