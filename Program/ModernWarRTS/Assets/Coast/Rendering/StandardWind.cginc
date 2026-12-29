#if defined(COAST_CLOTH) || defined(COAST_CAPE)
UNITY_INSTANCING_BUFFER_START(FlagWind)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Flutter)
UNITY_INSTANCING_BUFFER_END(FlagWind)
#endif

#ifdef COAST_CLOTH

// Local -X points downwind. Both the visible pass and the shadow caster use
// the same displacement, including the raised borders and two-sided crest.
void FlutterStandard(inout float4 vertex, inout float3 normal)
{
    float3 wind = UNITY_ACCESS_INSTANCED_PROP(FlagWind, _Flutter).xyz;
    float t = wind.x, speed = wind.y;
    float s = saturate(-vertex.x);
    float amplitude = .066 + .079*speed + .012*wind.z;
    float a = 7.1*s - t + .37*vertex.y + .42*sin(.5*t);
    float b = 13.7*s - 1.5*t - .63*vertex.y;
    float2 waves, slopes;
    sincos(float2(a,b),waves,slopes);
    float fold = waves.x + .23*waves.y;
    float stretch = .91 + .055*speed;
    vertex.x *= stretch;
    vertex.y += s*s*(.04*waves.y - .132 + .106*speed) + s*.034*waves.x;
    vertex.z += amplitude*s*fold;
    float dz = amplitude*(fold + s*dot(slopes,float2(7.1,3.151)));
    float twist = amplitude*s*dot(slopes,float2(.37,-.1449));
    normal = normal.z * normalize(float3(dz/stretch,-twist,1));
}
#endif

#ifdef COAST_CAPE
void FlutterCape(inout float4 vertex, inout float3 normal)
{
    float4 wind = UNITY_ACCESS_INSTANCED_PROP(FlagWind, _Flutter);
    float t = wind.x, speed = wind.y;
    // The shoulder seam stays at s=0. Air can lift the hem and push it
    // sideways, but a headwind cannot drive the fabric through the pack.
    float s = saturate(-vertex.y * 5);
    float side = vertex.z / (.087 + .034*s);
    float aft = saturate(wind.w);
    float lift = .21 + .17*wind.w + speed*(.24 + .58*aft);
    float2 wave, slope;
    sincos(float2(6.2*s-t+.95*side,11.4*s-1.5*t-1.73*side),wave,slope);
    float amplitude = .010 + .013*speed;
    float ripple = dot(wave,float2(1,.29));
    float bend = s*s*(.017 + amplitude*ripple);
    float sn, cs;
    sincos(lift,sn,cs);
    float2 along = float2(-sn,-cs);
    float2 outward = float2(-cs,sn);
    // Roll the pleats with the lifting hem while leaving the shoulder wrap fixed.
    float pleat = vertex.x * smoothstep(0,.25,s);
    vertex.xy += .2*s*along + outward*(bend-pleat) + float2(-pleat,.2*s);
    vertex.z += s*s*(wind.z*(.045+.096*speed) + (.008+.009*speed)*wave.y);

    // Rotate the pleat normals with the local tangent of the traveling wave.
    float db = 2*s*(.017 + amplitude*ripple) + s*s*amplitude*dot(slope,float2(6.2,3.306));
    float2 facing = normalize(outward - along*(5*db));
    normal.xy = -normal.x*facing + normal.y*float2(facing.y,-facing.x);
    normal.z += normal.x*s*s*amplitude*dot(slope,float2(.95,-.502)) / (.087+.034*s);
    normal = normalize(normal);
}
#endif
