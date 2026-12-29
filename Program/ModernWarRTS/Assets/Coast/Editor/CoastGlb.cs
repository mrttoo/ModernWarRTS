using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

// GLB 2.0. Reflect Z at the Unity boundary and reverse winding once.
// The exported graph retains every local pivot. Colors are linear RGB.
internal sealed class CoastGlb
{
    readonly MemoryStream buffer = new();
    readonly List<string> views = new(), access = new(), nodes = new(), meshes = new();
    readonly Dictionary<Mesh,int> existing = new();
    readonly BinaryWriter data;
    internal CoastGlb(){data = new BinaryWriter(buffer);}
    static string V(Vector3 v)=>FormattableString.Invariant($"[{v.x:R},{v.y:R},{v.z:R}]");
    static string Q(Quaternion q)=>FormattableString.Invariant($"[{-q.x:R},{-q.y:R},{q.z:R},{q.w:R}]");
    static Vector3 Flip(Vector3 v)=>new(v.x,v.y,-v.z);

    int Field(int count,string type,Action write,string bounds="")
    {
        long offset=buffer.Length;
        write();
        int id=views.Count;
        bool indices=type=="SCALAR";
        views.Add($"{{\"buffer\":0,\"byteOffset\":{offset},\"byteLength\":{buffer.Length-offset},\"target\":{(indices?34963:34962)}}}");
        access.Add($"{{\"bufferView\":{id},\"componentType\":{(indices?5125:5126)},\"count\":{count},\"type\":\"{type}\"{bounds}}}");
        return id;
    }
    void Write(Vector3 p){data.Write(p.x);data.Write(p.y);data.Write(p.z);}
    int Pack(Mesh m)
    {
        if(existing.TryGetValue(m,out int seen))return seen;
        int n=m.vertexCount;
        var b=m.bounds; b.center=Flip(b.center);
        int pos=Field(n,"VEC3",()=>{foreach(var p in m.vertices)Write(Flip(p));},
            $",\"min\":{V(b.min)},\"max\":{V(b.max)}");
        int normals=Field(n,"VEC3",()=>{
            foreach(var p in m.normals)Write(p.sqrMagnitude<.001f?Vector3.up:Flip(p.normalized));
        });
        int tint=Field(n,"VEC3",()=>{
            foreach(var c in m.colors32){
                Color v=((Color)c).linear;
                Write(new Vector3(v.r,v.g,v.b));
            }
        });
        // Ground props may close a tapered polygon with two coincident points.
        var ix=m.triangles;
        var v=m.vertices;
        var clean=new List<int>(ix.Length);
        for(int i=0;i<ix.Length;i+=3){
            Vector3 a=v[ix[i]],b1=v[ix[i+1]],c=v[ix[i+2]];
            if(Vector3.Cross(b1-a,c-a).sqrMagnitude<1e-18f)continue;
            clean.Add(ix[i]);clean.Add(ix[i+1]);clean.Add(ix[i+2]);
        }
        var tris=clean.ToArray();
        int indices=Field(tris.Length,"SCALAR",()=>{
            for(int i=0;i<tris.Length;i+=3){data.Write(tris[i]);data.Write(tris[i+2]);data.Write(tris[i+1]);}
        });
        existing[m]=meshes.Count;
        meshes.Add($"{{\"primitives\":[{{\"attributes\":{{\"POSITION\":{pos},\"NORMAL\":{normals},\"COLOR_0\":{tint}}},\"indices\":{indices},\"material\":0}}]}}");
        return meshes.Count-1;
    }
    int Node(Transform t)
    {
        int id=nodes.Count;
        nodes.Add("");
        var c=new List<int>();
        foreach(Transform child in t)if(child.gameObject.activeSelf)c.Add(Node(child));
        string children=c.Count==0?"":",\"children\":["+string.Join(",",c)+"]";
        var mf=t.GetComponent<MeshFilter>();
        string model=mf?",\"mesh\":"+Pack(mf.sharedMesh):"";
        nodes[id]=$"{{\"name\":\"{t.name}\",\"translation\":{V(Flip(t.localPosition))},\"rotation\":{Q(t.localRotation)},\"scale\":{V(t.localScale)}{model}{children}}}";
        return id;
    }
    internal void Save(GameObject root,string file)
    {
        Node(root.transform);
        string json="{\"asset\":{\"version\":\"2.0\",\"generator\":\"Coast Polyart\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}],"+
            "\"nodes\":["+string.Join(",",nodes)+"],\"meshes\":["+string.Join(",",meshes)+"],"+
            "\"materials\":[{\"doubleSided\":true,\"pbrMetallicRoughness\":{\"metallicFactor\":0,\"roughnessFactor\":0.79}}],"+
            "\"accessors\":["+string.Join(",",access)+"],\"bufferViews\":["+string.Join(",",views)+"],"+
            "\"buffers\":[{\"byteLength\":"+buffer.Length+"}]}";
        byte[] bytes=Encoding.UTF8.GetBytes(json);
        int n=(bytes.Length+3)&~3;
        using var output=new BinaryWriter(File.Create(file));
        output.Write(0x46546C67);output.Write(2);output.Write(28+n+(int)buffer.Length);
        output.Write(n);output.Write(0x4e4f534a);output.Write(bytes);
        for(int i=bytes.Length;i<n;i++)output.Write((byte)32);
        output.Write((int)buffer.Length);output.Write(0x004e4942);
        output.Write(buffer.ToArray());
        data.Dispose();
    }
}
