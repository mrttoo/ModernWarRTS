using System;
using System.Collections.Generic;
using UnityEngine;

namespace Coast
{
    // Each tree occupies contiguous triangles in each of the three scenery
    // meshes. Capture their bounds while the seeded landscape is emitted.
    internal sealed class ForestTree : IDisposable
    {
        public readonly int cell;
        public readonly Vector3 foot;
        public readonly float height;
        struct Span
        {
            public List<int> building;
            public int first,count;
            public Mesh mesh;
            public int[] saved;
        }
        readonly Span[] levels=new Span[3];
        public ForestTree(int cell,Vector3 foot,float height,List<int> near,List<int> mid,List<int> far)
        {
            this.cell=cell;
            this.foot=foot;
            this.height=height;
            levels[0].building=near;
            levels[1].building=mid;
            levels[2].building=far;
            for(int i=0;i<3;i++)levels[i].first=levels[i].building.Count;
        }
        public void Dispose()
        {
            for(int i=0;i<3;i++)
            {
                ref var s=ref levels[i];
                s.count=s.building.Count-s.first;
                s.building=null;
            }
        }
        public void Bind(Mesh near,Mesh mid,Mesh far)
        {
            levels[0].mesh=near;
            levels[1].mesh=mid;
            levels[2].mesh=far;
        }

        // Scratch buffers are shared by all trees. Only a newly struck or
        // recovering tree changes the sector, never the per-frame animation.
        static readonly List<int> indices=new();
        static readonly List<Vector3> positions=new();
        static readonly List<Color32> colors=new();

        public Mesh Detach()
        {
            var copy=new Mesh{name="Falling tree"};
            for(int i=0;i<3;i++)
            {
                ref var s=ref levels[i];
                if(s.count==0)continue;
                s.mesh.GetIndices(indices,0);
                s.saved=new int[s.count];
                indices.CopyTo(s.first,s.saved,0,s.count);
                if(i==0)
                {
                    int start=s.saved[0],last=start;
                    foreach(int index in s.saved)last=Mathf.Max(last,index);
                    int length=last-start+1;
                    s.mesh.GetVertices(positions);
                    s.mesh.GetColors(colors);
                    for(int j=start;j<start+length;j++)positions[j]-=foot;
                    copy.SetVertices(positions,start,length);
                    copy.SetColors(colors,start,length);
                    var triangles=new int[s.count];
                    for(int j=0;j<s.count;j++)triangles[j]=s.saved[j]-start;
                    copy.SetTriangles(triangles,0);
                    copy.RecalculateNormals();
                    copy.UploadMeshData(true);
                }
                for(int j=s.first;j<s.first+s.count;j++)indices[j]=0;
                s.mesh.SetTriangles(indices,0,false);
            }
            return copy;
        }
        public void Restore()
        {
            for(int i=0;i<3;i++)
            {
                ref var s=ref levels[i];
                if(s.saved==null||!s.mesh)continue;
                s.mesh.GetIndices(indices,0);
                for(int j=0;j<s.count;j++)indices[s.first+j]=s.saved[j];
                s.mesh.SetTriangles(indices,0,false);
                s.saved=null;
            }
        }
    }
}
