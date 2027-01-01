sampler2D _WarFogMap;
float _WarFogScale;

half3 WarFog(half3 color,float3 world)
{
    // Chart terrain uses negative Z toward the south. Portraits are rendered
    // near the origin, well below the strategic map.
    [branch] if(_WarFogScale>0 && world.y>90)
    {
        float2 uv=world.xz*_WarFogScale+float2(0,1);
        half fog=tex2D(_WarFogMap,uv).a;
        half luma=dot(color,half3(.2126,.7152,.0722));
        color=lerp(color,half3(.009,.025,.058)+luma*half3(.08,.14,.23),fog);
    }
    return color;
}
