using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        static readonly Dictionary<Mesh,Mesh[]> fractures=new();

        // Freeze the actual traverse, elevation and recoil into two rigid bodies.
        // Each pooled fragment owns its snapshot, never the live unit's mesh.
        internal Transform TurretPivot=>turret;
        internal void WreckMesh(Mesh snapshot,bool upper,List<Color32> colors)
        {
            var frame=upper?turret:body;
            var toLocal=frame.worldToLocalMatrix;
            var pieces=new List<CombineInstance>(4);
            foreach(var part in parts)
            {
                var pivot=part.filter.transform;
                if(pivot.IsChildOf(turret)!=upper||!part.current[1]||!pivot.gameObject.activeSelf)continue;
                pieces.Add(new CombineInstance{mesh=part.current[1],transform=toLocal*pivot.localToWorldMatrix});
            }
            if(!upper)
                foreach(var belt in wheels)
                    pieces.Add(new CombineInstance{mesh=TrackFrame(0,true),
                        transform=Matrix4x4.TRS(belt.transform.localPosition,
                            Quaternion.Euler(0,belt.transform.localScale.z<0?180:0,0),Vector3.one)});
            snapshot.Clear();
            snapshot.CombineMeshes(pieces.ToArray());
            snapshot.GetColors(colors);
            for(int i=0;i<colors.Count;i++)
            {
                var c=colors[i];
                int ash=(c.r+c.g+c.b)/14;
                colors[i]=new Color32((byte)(20+ash+c.r/5),(byte)(17+ash+c.g/5),(byte)(21+ash+c.b/5),255);
            }
            snapshot.SetColors(colors);
        }

        // Keep the live pose and livery, but use the cheaper world meshes. A turret
        // or a gun comes off whole. Cut the larger structures across their long axis.
        internal void BreakApart(StageView view,float birth,int seed,bool distant)
        {
            int index=0;
            void Detach(Transform pivot,Mesh mesh,bool cut)
            {
                if(!mesh)return;
                if(!cut){view.ThrowPiece(pivot,mesh,birth,seed,index++,distant);return;}
                if(!fractures.TryGetValue(mesh,out var chunks))
                {
                    var size=mesh.bounds.size;
                    int axis=size.z>size.x||kind==Kind.Fighter?2:0;
                    int count=Clamp(CeilToInt(size[axis]/.33f),2,6);
                    chunks=ModelGeometry.Split(mesh,axis,count);
                    foreach(var chunk in chunks)if(chunk)detailMeshes.Add(chunk);
                    fractures.Add(mesh,chunks);
                }
                foreach(var chunk in chunks)
                    if(chunk)view.ThrowPiece(pivot,chunk,birth,seed,index++,distant);
            }

            foreach(var part in parts)
            {
                var pivot=part.filter.transform;
                if(pivot==jet||!pivot.gameObject.activeInHierarchy)continue;
                var mesh=part.current[1];
                if(!mesh)continue;
                bool large=pivot.parent==body||pivot.parent==suspension;
                if(distant&&!large&&index>=4)continue;
                Detach(pivot,mesh,large&&mesh.bounds.size.sqrMagnitude>.5f);
            }
            if(wheels!=null&&!distant)
                foreach(var belt in wheels)Detach(belt.transform,TrackFrame(0,true),true);
        }
    }

    internal sealed partial class ModelGeometry
    {
        // Clip flat-shaded triangles in model space once per shared mesh, preserving
        // the original enamel. Dark cut faces expose metal inside the hull.
        internal static Mesh[] Split(Mesh source,int axis,int count)
        {
            var points=source.vertices;
            var colors=source.colors32;
            var faces=source.triangles;
            var bounds=source.bounds;
            var chunks=new Mesh[count];
            var a=new Vector3[6];
            var b=new Vector3[6];
            float step=bounds.size[axis]/count;
            for(int section=0;section<count;section++)
            {
                var g=new ModelGeometry();
                float lo=bounds.min[axis]+step*section,hi=lo+step;
                for(int i=0;i<faces.Length;i+=3)
                {
                    int start=faces[i];
                    a[0]=points[start];a[1]=points[faces[i+1]];a[2]=points[faces[i+2]];
                    var n=Vector3.Cross(a[1]-a[0],a[2]-a[0]).normalized;
                    var c=colors[start];
                    int rgb=c.r<<16|c.g<<8|c.b;
                    int length=Clip(a,3,b,lo,1,section>0);
                    if(length<3)continue;
                    length=Clip(b,length,a,hi,-1,section<count-1);
                    for(int j=2;j<length;j++)g.Face(a[0],a[j-1],a[j],a[0]-n,rgb);
                }
                if(!g.Empty)chunks[section]=g.Build(GameText.T(source.name)+" fragment "+section);

                int Clip(Vector3[] input,int length,Vector3[] output,float plane,int side,bool cut)
                {
                    if(!cut){System.Array.Copy(input,output,length);return length;}
                    int written=0,crossings=0;
                    Vector3 first=default;
                    var prev=input[length-1];
                    float from=(prev[axis]-plane)*side;
                    for(int j=0;j<length;j++)
                    {
                        var next=input[j];
                        float to=(next[axis]-plane)*side;
                        if((from<0)!=(to<0))
                        {
                            var edge=Vector3.LerpUnclamped(prev,next,from/(from-to));
                            output[written++]=edge;
                            if(crossings++==0)first=edge;
                            else
                            {
                                var center=bounds.center;
                                center[axis]=plane;
                                var inside=center;
                                inside[axis]+=side;
                                // Recess the broken surface behind a bright torn rim.
                                center[axis]+=side*Min(.042f,step*.18f);
                                var left=Vector3.Lerp(first,center,.10f);
                                var right=Vector3.Lerp(edge,center,.10f);
                                g.Face(first,edge,right,inside,0x9195A2,left);
                                g.Face(left,right,center,inside,0x494450);
                            }
                        }
                        if(to>=0)output[written++]=next;
                        prev=next;from=to;
                    }
                    return written;
                }
            }
            return chunks;
        }
    }
}
