using UnityEngine;

namespace Coast
{
    sealed partial class WarView
    {
        internal readonly WarSight Sight=new();
        const int FogSize=256;
        const byte FogOpacity=173;
        readonly Color32[] fogPixels=new Color32[FogSize*FogSize];
        readonly bool[] forest=new bool[FogSize*FogSize];
        internal Texture2D FogMap {get;private set;}
        float redrawFog;
        int fogSeat=-1;

        void UpdateFog(bool chart,WarCompany company)
        {
            // A single north-up mask drives both the chart shaders and the radar.
            Shader.SetGlobalFloat("_WarFogScale",chart&&company!=null?1f/(WarFront.MapSize*ChartScale):0);
            if(company==null){fogSeat=-1;return;}
            if(!chart&&mode!=0)return;
            const float scale=FogSize/(float)WarFront.MapSize;
            if(!FogMap)
            {
                FogMap=new Texture2D(FogSize,FogSize,TextureFormat.RGBA32,false,true)
                {
                    name="War sight",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
                };
                for(int y=0;y<FogSize;y++)
                for(int x=0;x<FogSize;x++)
                    forest[y*FogSize+x]=WarCover.At((x+.5f)/scale,(FogSize-y-.5f)/scale)==WarCover.Forest;
            }
            Shader.SetGlobalTexture("_WarFogMap",FogMap);
            if(fogSeat==company.Seat&&Time.unscaledTime<redrawFog)return;
            fogSeat=company.Seat;
            redrawFog=Time.unscaledTime+.08f;
            const float near=WarSight.ForestRange*scale;
            var shadow=new Color32(3,15,35,FogOpacity);
            System.Array.Fill(fogPixels,shadow);
            foreach(var s in Sight.Sources)
            {
                float cx=s.x*scale-.5f,cy=(WarFront.MapSize-s.y)*scale-.5f;
                float radius=s.radius*scale;
                float inner=radius*.86f,outer=radius*1.08f;
                float gradient=1/(outer*outer-inner*inner);
                int x0=Mathf.Max(0,Mathf.FloorToInt(cx-outer)),x1=Mathf.Min(FogSize-1,Mathf.CeilToInt(cx+outer));
                int y0=Mathf.Max(0,Mathf.FloorToInt(cy-outer)),y1=Mathf.Min(FogSize-1,Mathf.CeilToInt(cy+outer));
                for(int y=y0;y<=y1;y++)
                {
                    float row=(y-cy)*(y-cy);
                    float mapY=(FogSize-y-.5f)/scale;
                    for(int x=x0;x<=x1;x++)
                    {
                        int i=y*FogSize+x;
                        if(fogPixels[i].a==0)continue;
                        float distance2=(x-cx)*(x-cx)+row;
                        float t=Mathf.Clamp01((distance2-inner*inner)*gradient);
                        byte a=(byte)(FogOpacity*t*t*(3-2*t));
                        // Distant woods are visible, but may still conceal ground troops.
                        if(forest[i])
                        {
                            float shade=Mathf.Clamp01((distance2-near*near*.81f)/(.4f*near*near));
                            a=(byte)Mathf.Max(a,84*shade);
                        }
                        if(a>=fogPixels[i].a)continue;
                        if(!s.airborne&&!WarCover.ClearSight(s.x,s.y,(x+.5f)/scale,mapY))continue;
                        fogPixels[i].a=a;
                    }
                }
            }
            FogMap.SetPixels32(fogPixels);
            FogMap.Apply(false);
        }
    }
}
