// Zero sky is neutral for menus and portraits. Keep combat flashes outside the tint.
float4 _CoastSky, _CoastMist;
float _CoastRain;
sampler2D _CoastWind;
half3 CoastAtmosphere(half3 color,float3 world)
{
    color*=1+_CoastSky.rgb;
    [branch] if(_CoastSky.w>0)
    {
        float depth=-mul(UNITY_MATRIX_V,float4(world,1)).z;
        float farFog=unity_OrthoParams.w>.5
            ? saturate(.5+(depth-34)/max(6,unity_OrthoParams.y))
            : saturate((depth-1.5)/14);
        // Wind-driven banks drift over the terrain independently of camera movement.
        float2 uv=world.xz*float2(.008,.016)+_CoastMist.w*float2(.004,.001);
        half noise=tex2D(_CoastWind,uv).b*.67+tex2D(_CoastWind,uv*2.1-.003*_CoastMist.w).r*.33;
        half fog=saturate(.06+.46*farFog+.57*noise-.13*max(0,world.y));
        color=lerp(color,_CoastMist.rgb,fog*_CoastSky.w);
    }
    return color;
}

// xyz = flash centre, w = remaining energy. Only the four strongest
// flashes are sent per frame, shared by scenery, armour and water.
float4 _CoastFlashes[4];
float _CoastLit;
half3 BattleLight(float3 world,half3 normal)
{
    half energy=0;
    [branch] if(_CoastLit>0)
    {
        [unroll] for(int i=0;i<4;i++)
        {
            float3 d=_CoastFlashes[i].xyz-world;
            float dist2=dot(d,d);
            half f=saturate(1-dist2*.37);
            half angle=saturate(.25+.85*dot(normal,d)*rsqrt(.035+dist2));
            energy+=_CoastFlashes[i].w*f*f*angle;
        }
    }
    return half3(1,.32,.047)*min(1.6,energy);
}
