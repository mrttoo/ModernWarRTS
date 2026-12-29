using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        // One periodic slope field shared by all seas, including the operation map.
        // Integer wave numbers let both the height and its gradient wrap cleanly.
        internal static Texture2D WindMap()
        {
            const int size=128;
            var wind=new Texture2D(size,size,TextureFormat.RGBA32,true,true) {
                name="Coast • wind spectrum",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat
            };
            var noise=new System.Random(8429);
            var field=new Vector3[size*size];
            var phases=new Vector2[size];
            for(int i=0;i<size;i++)
            {
                float a=i*(2*PI/size);
                phases[i]=new Vector2(Cos(a),Sin(a));
            }
            for(int band=0;band<26;band++)
            {
                int u=noise.Next(4,19),v=noise.Next(-11,12),start=noise.Next(size);
                var dir=new Vector2(u,v).normalized;
                float energy=.057f*Lerp(1.3f,.77f,u/19f);
                for(int j=0;j<size;j++)
                for(int i=0;i<size;i++)
                {
                    var p=phases[(start+i*u+j*v)&(size-1)];
                    field[j*size+i]+=new Vector3(p.x*dir.x,p.x*dir.y,p.y)*energy;
                }
            }
            var pixels=new Color32[field.Length];
            for(int i=0;i<pixels.Length;i++)
            {
                Vector3 d=field[i];
                pixels[i]=new Color(.5f+d.x,.5f+d.y,.5f+d.z,(float)noise.NextDouble());
            }
            wind.SetPixels32(pixels);
            wind.Apply(true,true);
            return wind;
        }

        // Store distance to actual coast segments, never the borders between two sea cells.
        readonly List<(Vector2 a,Vector2 b,float radius)> banks=new();
        void Bank(Vector3 a,Vector3 b)=>banks.Add((new Vector2(a.x,a.z),new Vector2(b.x,b.z),0));

        void Islet(Vector3 center,float radius)
        {
            var point=new Vector2(center.x,center.z);
            banks.Add((point,point,radius));
        }

        void SeaMaterial(FieldResources owner,float radius,bool title=false)
        {
            var mat=owner.Ground=new Material(Resources.Load<Shader>("ChartSea")) { name="Coast • moving sea" };
            mat.SetFloat("_Title",title?1:0);
            SeaWaves.Configure(radius);
            if(banks.Count==0)return;
            float reach=1.38f*radius;
            float density=20f/radius;
            var lo=banks[0].a;
            var hi=lo;
            foreach(var (a,b,r) in banks)
            {
                lo=Vector2.Min(lo,Vector2.Min(a,b)-Vector2.one*r);
                hi=Vector2.Max(hi,Vector2.Max(a,b)+Vector2.one*r);
            }
            lo-=Vector2.one*(reach+2/density);
            hi+=Vector2.one*(reach+2/density);
            int w=CeilToInt((hi.x-lo.x)*density),h=CeilToInt((hi.y-lo.y)*density);
            var mask=new byte[w*h];
            float span=reach*density;
            foreach(var bank in banks)
            {
                Vector2 a=(bank.a-lo)*density,b=(bank.b-lo)*density;
                Vector2 delta=b-a;
                float inv=1/Max(.00001f,delta.sqrMagnitude);
                float radiusPx=bank.radius*density;
                float pad=span+radiusPx;
                int x0=FloorToInt(Min(a.x,b.x)-pad),x1=CeilToInt(Max(a.x,b.x)+pad);
                int y0=FloorToInt(Min(a.y,b.y)-pad),y1=CeilToInt(Max(a.y,b.y)+pad);
                for(int y=y0;y<=y1;y++)
                for(int x=x0;x<=x1;x++)
                {
                    float dx=x+.5f-a.x,dy=y+.5f-a.y;
                    float t=Clamp01((dx*delta.x+dy*delta.y)*inv);
                    dx-=delta.x*t;dy-=delta.y*t;
                    float d=Max(0,Sqrt(dx*dx+dy*dy)-radiusPx);
                    int k=y*w+x;
                    mask[k]=(byte)Max(mask[k],RoundToInt(255*(1-d/span)));
                }
            }
            owner.Occlusion=new Texture2D(w,h,TextureFormat.R8,false,true) {
                name="Coast • shore distance",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            owner.Occlusion.SetPixelData(mask,0);
            owner.Occlusion.Apply(false,true);
            mat.SetTexture("_Shore",owner.Occlusion);
            mat.SetVector("_ShoreUV",new Vector4(lo.x,lo.y,density/w,density/h));
        }

        void BuildSea(GameObject root,Batch water,float radius)
        {
            var go=new GameObject("해역");
            go.transform.SetParent(root.transform,false);
            var waves=go.AddComponent<FieldResources>();
            SeaMaterial(waves,radius);
            // The low offshore sheet is in the same draw call as the navigable surface.
            water.Finish=1;
            water.Quad(P(-80,-80,Shelf),P(-80,80,Shelf),P(110,80,Shelf),P(110,-80,Shelf),Tint(0xFFFFFF));
            waves.Surface=water.AddTo(go,waves.Ground,false);
        }
    }
}