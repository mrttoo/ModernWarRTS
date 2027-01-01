Shader "Coast/Enamel"
{
    Properties
    {
        [HideInInspector] _WarFill("War map bounce",Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodynlightmap nodirlightmap novertexlight
            #pragma multi_compile_instancing
            #pragma multi_compile_local __ COAST_CLOTH COAST_CAPE
            #include "UnityCG.cginc"
            #include "../Rendering/StandardWind.cginc"
            #include "AutoLight.cginc"
            #include "../Rendering/BattleLight.cginc"
            #include "../Rendering/WarFog.cginc"
            struct vertex {
                float4 vertex:POSITION; float3 normal:NORMAL; fixed4 color:COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct varyings {
                float4 pos:SV_POSITION;
                half3 normal:TEXCOORD0;
                float3 world:TEXCOORD1;
                half3 paint:COLOR0;
                SHADOW_COORDS(2)
            };
            varyings vert(vertex v) {
                UNITY_SETUP_INSTANCE_ID(v);
                #ifdef COAST_CLOTH
                FlutterStandard(v.vertex,v.normal);
                #elif defined(COAST_CAPE)
                FlutterCape(v.vertex,v.normal);
                #endif
                varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.paint = GammaToLinearSpace(v.color.rgb);
                TRANSFER_SHADOW(o);
                return o;
            }
            half _Dusk, _WarFill;
            fixed4 frag(varyings i):SV_Target {
                half3 n=normalize(i.normal), l=normalize(_WorldSpaceLightPos0.xyz);
                half3 view=normalize(_WorldSpaceCameraPos.xyz-i.world);
                half s = SHADOW_ATTENUATION(i);
                half d = saturate(dot(n,l));
                half3 sun = lerp(half3(.82,.77,.68),half3(1.10,.66,.36),_Dusk);
                half3 fill = lerp(half3(.163,.175,.215),half3(.365,.412,.524), n.y*.5+.5);
                fill += _WarFill * (1-.82*saturate(n.y)) * half3(.89,.98,1.13);
                half floorBounce = 1-.31*saturate((.26-i.world.y)*4);
                half3 lit = i.paint * (fill*floorBounce+sun*d*s);
                half spec= saturate(dot(n,normalize(l+view)));
                half rim=pow(1-saturate(dot(n,view)),3.8);
                half3 sky=half3(.8,.91,1.0);
                half edgeLight=pow(saturate(dot(n,normalize(half3(-.68,.66,.42)))),6);
                lit+=sky*(.098*edgeLight+.107*rim)*(.27+i.paint*.73);
                lit+=sun*(pow(spec,48)*.22+pow(spec,9)*.026)*s;
                lit=CoastAtmosphere(lit,i.world)+BattleLight(i.world,n)*(.58+i.paint);
                // Preserve the enamel highlights instead of blowing white top faces out.
                half3 shoulder=max(0,lit-.78);
                lit=min(lit,.78)+shoulder/(1+shoulder*3.1);
                return half4(WarFog(lit,i.world),1);
            }
            ENDCG
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #pragma multi_compile_local __ COAST_CLOTH COAST_CAPE
            #include "UnityCG.cginc"
            #include "../Rendering/StandardWind.cginc"
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert(appdata_base v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                #ifdef COAST_CLOTH
                FlutterStandard(v.vertex,v.normal);
                #elif defined(COAST_CAPE)
                FlutterCape(v.vertex,v.normal);
                #endif
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
