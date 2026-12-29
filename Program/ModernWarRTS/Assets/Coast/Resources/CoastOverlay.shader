Shader "Coast/Signals" {
    SubShader {
        Tags {"Queue"="Transparent+40" "IgnoreProjector"="True" "RenderType"="Transparent"}
        Pass {
            ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct vIn {float4 vertex:POSITION; float4 color:COLOR;};
            struct vOut {float4 pos:SV_POSITION; half4 color:COLOR;};
            vOut vert(vIn v){
                vOut o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=half4(GammaToLinearSpace(v.color.rgb),v.color.a);
                return o;
            }
            fixed4 frag(vOut i):SV_Target {return i.color;}
            ENDCG
        }
    }
}
