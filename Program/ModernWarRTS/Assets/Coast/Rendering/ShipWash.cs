using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    // Retain the actual positions of the propellers when the ship changes course.
    // Only visible actors contribute geometry. A lost contact takes its history with it.
    sealed class ShipTrail
    {
        struct Section
        {
            public Vector3 center,side;
            public float birth,beam,power;
            public bool begins;
        }
        readonly Section[] track=new Section[80];
        int head,count;
        bool stopped=true;

        public void Draw(ShipWash mesh,Vector3 prop,Vector3 side,float beam,float now,float speed,float life)
        {
            int capacity=track.Length;
            var last=track[head];
            float dt=now-last.birth;
            float step=(prop-last.center).magnitude;
            if(dt<0||dt>=life||step>1.15f)count=0;
            if(speed<=.08f)stopped=true;
            if(speed>.08f&&(count==0||dt>=life/76&&step>.023f))
            {
                head=(head+1)%capacity;
                track[head]=new Section{center=prop,side=side,beam=beam,birth=now,power=speed,begins=stopped};
                stopped=false;
                count=Min(count+1,capacity);
            }
            if(count==0)return;
            bool join=false;
            if(!stopped&&now>track[head].birth&&step>.002f)
            {
                mesh.Span(prop,side*beam,0,speed,false);
                join=true;
            }
            for(int i=0;i<count;i++)
            {
                var s=track[(head-i+capacity)%capacity];
                float age=(now-s.birth)/life;
                if(age>=1){count=i;break;}
                // Soften the bend where a hex route changes heading. Only blend
                // neighboring samples in the same continuous run.
                var center=s.center;
                var normal=s.side;
                if(i>0&&i+1<count&&!s.begins&&join)
                {
                    var newer=track[(head-i+1+capacity)%capacity];
                    var older=track[(head-i-1+capacity)%capacity];
                    center=(newer.center+2*center+older.center)*.25f;
                    normal=(newer.side+2*normal+older.side).normalized;
                }
                float width=s.beam*(1+age*2.8f)+age*.16f;
                float power=s.power;
                if(s.begins||i==0&&stopped)power=0;
                mesh.Span(center,normal*width,age,power,join);
                join=!s.begins;
            }
        }
    }

    // One dynamic ribbon batch for the fleet, drawn below tactical overlays.
    sealed class ShipWash : System.IDisposable
    {
        readonly Mesh mesh=new(){name="Propeller wakes",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        readonly Material material=new(Resources.Load<Shader>("ShipWash"));
        readonly List<Vector3> points=new(1024),profile=new(1024);
        readonly List<int> triangles=new(3072);

        public ShipWash(Transform parent)
        {
            var go=new GameObject("항적");
            go.transform.SetParent(parent,false);
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        public void Span(Vector3 point,Vector3 halfWidth,float age,float power,bool join)
        {
            int n=points.Count;
            points.Add(point-halfWidth);
            points.Add(point+halfWidth);
            profile.Add(new Vector3(-1,age,power));
            profile.Add(new Vector3(1,age,power));
            if(!join)return;
            triangles.Add(n-2);triangles.Add(n-1);triangles.Add(n);
            triangles.Add(n);triangles.Add(n-1);triangles.Add(n+1);
        }

        internal int VertexCount=>mesh.vertexCount;

        public void End()
        {
            if(mesh.vertexCount>0)mesh.Clear();
            if(triangles.Count!=0)
            {
                mesh.SetVertices(points);
                mesh.SetUVs(0,profile);
                mesh.SetTriangles(triangles,0);
            }
            points.Clear();
            profile.Clear();
            triangles.Clear();
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}