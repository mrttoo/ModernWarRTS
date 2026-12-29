Shader "Coast/ShipWash"
{
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../Rendering/SeaWaves.cginc"
            sampler2D _CoastWind;

            struct Section
            {
                float4 pos:SV_POSITION;
                float2 sea:TEXCOORD0;
                float3 shape:TEXCOORD1;
            };

            Section vert(float4 vertex:POSITION,float3 profile:TEXCOORD0)
            {
                Section o;
                float3 p=mul(unity_ObjectToWorld,vertex).xyz;
                p.y+=waterLevel(p.xz)+.009;
                o.pos=UnityWorldToClipPos(p);
                o.sea=p.xz*_WaterScale;
                o.shape=profile;
                return o;
            }

            half4 frag(Section i):SV_Target
            {
                float age=i.shape.y;
                float2 drift=float2(.053,.022)*_CoastTime;
                float4 churn=tex2D(_CoastWind,i.sea*.147-drift);
                float4 froth=tex2D(_CoastWind,i.sea*.46+drift.yx+churn.xy*.034);
                float u=abs(i.shape.x+(churn.x-.5)*.43+(froth.y-.5)*.22);
                float edge=1-smoothstep(.018,.285,abs(u-.61));
                float core=1-smoothstep(.05,.52,u);
                float grain=saturate(churn.z*.56+froth.w*.46+froth.z*.62-.34);
                float bubble=smoothstep(.17+age*.32,.69+age*.09,grain);
                float foam=edge*(.22+.83*bubble)+core*(.29+.64*bubble)*(1-.8*age);
                foam+=.115*(1-smoothstep(.45,.9,u))*bubble;
                float3 tint=lerp(float3(.14,.62,.78),float3(.97,1,1),saturate(foam*.78+bubble*.52));
                float fade=(1-smoothstep(.17,1,age))*i.shape.z;
                return half4(tint,saturate(foam*.87)*fade*(1-smoothstep(.72,1,abs(i.shape.x))));
            }
            ENDCG
        }
    }
    Fallback Off
}