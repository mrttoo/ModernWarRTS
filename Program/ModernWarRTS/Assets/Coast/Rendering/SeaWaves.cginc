float4 _WaveX, _WaveZ, _WaveRate, _WaveHeight;
float _WaterScale, _CoastTime;
float4 _SeaHits[4];
float _SeaHitCount;

// The long waves are continuous across hexes, even while zooming.
float3 swell(float2 p,float t)
{
    float4 phase=p.x*_WaveX+p.y*_WaveZ-t*_WaveRate;
    float4 s,c;
    sincos(phase,s,c);
    return float3(dot(s,_WaveHeight),
                  dot(c,_WaveX*_WaveHeight),
                  dot(c,_WaveZ*_WaveHeight));
}

// Ring profile and radial slope of recent visible strikes on water.
float3 impact(float2 xz)
{
    float3 result=0;
    [loop] for(int j=0;j<(int)_SeaHitCount;j++)
    {
        float4 hit=_SeaHits[j];
        float2 delta=xz-hit.xy;
        float dist=max(.001,length(delta));
        float radius=hit.w*(.41+hit.z*2.9);
        float f=(dist-radius)/hit.w;
        float strength=exp2(-f*f*9)*(1-hit.z)*(1-hit.z);
        result+=float3(.14*hit.w,-1.73*f*delta/dist)*strength;
    }
    return result;
}

float waterLevel(float2 xz)
{
    float level=.39*swell(xz*_WaterScale,_CoastTime).x/_WaterScale;
    if(_SeaHitCount>0)level+=impact(xz).x;
    return level;
}