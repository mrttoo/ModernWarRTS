Shader "Coast/ChartSea"
{
    Properties
    {
        _Title ("Horizon", Float) = 0
        _GlintStrength ("Sun reflection", Range(0,1)) = 1
        _Archipelago ("Strategic chart", Float) = 0
        _Shore ("Shallow water", 2D) = "black" {}
        _ShoreUV ("Coast coordinates", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "../Rendering/BattleLight.cginc"
            #include "../Rendering/WarFog.cginc"

            sampler2D _Shore;
            float _Title, _VesselCount;
            float4 _ShoreUV, _CoastVessels[16], _CoastCourses[16];
            #include "../Rendering/SeaWaves.cginc"

            struct Vertex { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct Surface
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float2 tile:TEXCOORD1;
                SHADOW_COORDS(2)
            };

            Surface vert(Vertex v)
            {
                Surface o;
                o.tile=v.uv;
                // UV.x distinguishes a navigable surface, offshore sheet and menu.
                if(v.uv.x<.5)
                {
                    float2 xz=mul(unity_ObjectToWorld,v.vertex).xz;
                    v.vertex.y+=waterLevel(xz);
                }
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.pos=UnityObjectToClipPos(v.vertex);
                TRANSFER_SHADOW(o);
                return o;
            }

            float hash(float2 p)
            {
                float3 h=frac(float3(p.xyx)*float3(.1031,.103,.0973));
                h+=dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }

            // Refract a short hull shadow, bow foam and turbulent propeller wash.
            float2 contact(float2 world,float2 distortion,float noise)
            {
                float shade=0,foam=0;
                [loop] for(int k=0;k<(int)_VesselCount;k++)
                {
                    float4 boat=_CoastVessels[k];
                    float4 course=_CoastCourses[k];
                    float2 d=world-boat.xy;
                    if(dot(d,d)>boat.z*boat.z*7)continue;
                    float2 f=course.xy;
                    float2 right=float2(-f.y,f.x);
                    d+=distortion*boat.w;
                    float2 local=float2(dot(d,f),dot(d,right))/max(boat.zw,float2(.08,.045));
                    float along=-local.x;
                    float radial=length(local);
                    float stern=saturate((along-.66)*2)*saturate(1.6-along*.66)*course.z;
                    float trail=1-smoothstep(.2,1.4+stern,abs(local.y));
                    float rim=1-smoothstep(.01,.34,abs(radial-1.06));
                    foam=max(foam,max(trail*stern,rim*.82)*smoothstep(.15,.89,noise));
                    local.y+=.29*f.x;
                    shade=max(shade,1-smoothstep(.63,1.62,length(local)));
                }
                return float2(shade,foam);
            }

            half _GlintStrength, _Archipelago;
            fixed4 frag(Surface i):SV_Target
            {
                float3 p=i.world;
                float t=_CoastTime;
                float3 c;
                if(_Title>.5 && p.z>7.5)
                {
                    float2 q=p.xy;
                    c=lerp(float3(1,.92,.68),float3(.11,.68,.99),saturate((q.y+.65)*.42));
                    float2 delta=q-float2(1.55,.67);
                    c+=float3(.57,.36,.12)*saturate(1-length(delta)*.49);
                    c=lerp(c,float3(1,.999,.85),smoothstep(.47,.45,length(delta)));
                    float2 cloud=q*float2(.64,1.95)+float2(t*.049,0);
                    float2 cell=floor(cloud);
                    float2 f=frac(cloud);
                    float r=hash(cell);
                    float crown=.22+min(.41,1.38*min(f.x,1-f.x));
                    if(r>.41 && f.y>.07 && f.y<crown && q.y<1.99)
                        c=lerp(c,float3(1,1,.96),f.y<.16?.32:.67);
                    return float4(WarFog(GammaToLinearSpace(saturate(c)),i.world),1);
                }

                float2 q=p.xz*_WaterScale;
                bool outer=i.tile.x>.5 && i.tile.x<1.5;
                float3 wave=swell(q,t);
                // Distant crests otherwise form a regular crosshatch at chart scale.
                if(_Archipelago>.5)wave*=lerp(1,.15,smoothstep(.04,.39,fwidth(q.x)));
                // Crosswind layers at different scales. Mips keep the tiny highlights
                // stable when a full campaign region fits on screen.
                float2 d0=float2(.82*q.x+.57*q.y,.82*q.y-.57*q.x);
                float2 d1=float2(.78*q.x-.626*q.y,.78*q.y+.626*q.x);
                float4 w0=tex2D(_CoastWind,d0*.084-t*float2(.061,.009))-.5;
                float4 w1=tex2D(_CoastWind,d1*.228-t*float2(.094,.015)+w0.xy*.051)-.5;
                float4 w2=tex2D(_CoastWind,q*.563-t*float2(.096,.067)+w1.xy*.044)-.5;
                float2 slope=wave.yz*1.55+float2(.82*w0.x-.57*w0.y,.57*w0.x+.82*w0.y)*.41
                           +float2(.78*w1.x+.626*w1.y,-.626*w1.x+.78*w1.y)*.32+w2.xy*.19;
                float3 ring=0;
                if(i.tile.x<.5&&_SeaHitCount>0)ring=impact(p.xz);
                slope+=ring.yz;
                float3 normal=normalize(float3(-slope.x,1,-slope.y));
                float3 eye=UNITY_MATRIX_V[2].xyz;
                float3 sun=normalize(float3(-.64,1,.57));
                float alignment=dot(normal.xz,sun.xz);
                float fresnel=1-saturate(dot(normal,eye));
                float glint=saturate(dot(normal,normalize(sun+eye)));
                float chop=1.25*w0.z+1.07*w1.z;
                float grain=saturate(.52+dot(float3(w0.w,w1.w,w2.w),float3(.59,.51,.36))+.42*w1.z);
                float crest=saturate(.46+wave.x*5.5+.53*w0.z+.27*w1.z);
                float sunward=saturate(.5+alignment*3.83);
                float depth=saturate(.47+.26*sin(q.x*.27+q.y*.17+sin(q.y*.47+t*.11))
                    +.18*cos(.23*q.x-.36*q.y+.16*t)+.11*sin(q.y*.86+q.x*.53));

                float coast=tex2D(_Shore,(p.xz-_ShoreUV.xy)*_ShoreUV.zw).r;
                // Break up the repeating depth bands on the 1,000-unit chart.
                // Broad, stationary shoals keep the narrow passages readable.
                if(_Archipelago>.5)
                {
                    float3 shelf=tex2D(_CoastWind,p.xz*.00081+w0.xy*.0014).xyz-.5;
                    depth=saturate(.39+.055*depth+.68*shelf.x+.54*shelf.z+.32*sqrt(coast));
                    sunward=lerp(.5,sunward,.64);
                }
                float shoal=saturate(coast+coast*(.04*sin(19*coast-2.31*t)+.08*w0.z));
                c=lerp(float3(.016,.174,.322),float3(.008,.414,.512),depth);
                c=lerp(c,float3(.062,.75,.692),shoal);
                c+=float3(.025,.178,.185)*(sunward-.5)+float3(.015,.096,.08)*(crest-.49);
                c=lerp(c,float3(.55,.82,.95),fresnel*fresnel*.63);
                float2 bed=q*4.1+w0.xy*.69+w1.xy*.4;
                float rays=abs(sin(bed.x+sin(bed.y+1.2*t))+cos(bed.y+.67*sin(bed.x-t)));
                c+=float3(.084,.135,.105)*shoal*shoal*(1-smoothstep(.02,.2,rays));
                float surf=1-smoothstep(.014,.103,abs(shoal-.85+.08*chop+.075*alignment));
                float foam=surf*(.23+.77*smoothstep(.13,.78,grain+.19*chop));
                float2 hull=0;
                if(!outer)hull=contact(p.xz,slope*.68+float2(chop*.13,w2.z*.29),grain);
                c=lerp(c,float3(.008,.083,.142),hull.x*.66);
                foam=max(max(foam,hull.y),saturate(ring.x*16)*(.55+.65*grain));

                float lit=SHADOW_ATTENUATION(i);
                float ridge=smoothstep(.67,.97,crest+1.41*alignment+.22*w2.z);
                float sparkle=pow(glint,135)*(.31+crest)+.056*pow(glint,35)
                    +ridge*ridge*smoothstep(.32,.86,grain+.48*w2.x)*(.043+.144*sunward);
                float3 color=GammaToLinearSpace(saturate(c));
                color*=lerp(float3(.22,.34,.48),1,lit);
                color+=float3(.86,.97,1)*sparkle*lit*(1-.78*hull.x)*_GlintStrength;
                color=lerp(color,float3(.69,.95,1),foam*(.63+.37*lit));
                if(outer)color*=float3(.65,.71,.79);
                if(i.tile.x<.5)
                {
                    float border=1-smoothstep(.003,.014+fwidth(i.tile.y),i.tile.y);
                    color=lerp(color,float3(.15,.67,.83),.37*border);
                }
                if(_Title>.5)
                {
                    float lane=exp2(-1.12*pow(abs(p.x-1.55+chop*.48),2));
                    color+=float3(1,.61,.21)*lane*(.12+.95*grain*crest);
                    color=lerp(color,float3(.36,.78,.93),smoothstep(3.8,7.2,p.z)*.31);
                }
                if(_CoastRain>0)
                {
                    float2 grid=mul(float2x2(2.1,1.2,-1.2,2.1),p.xz);
                    float seed=hash(floor(grid));
                    float cycle=seed+t*.91;
                    float age=frac(cycle)*2.6;
                    float offset=hash(floor(grid)+floor(cycle)*17);
                    float2 center=.5+.46*(float2(offset,frac(offset*43.7))-.5);
                    float delta=abs(length(frac(grid)-center)-age*.27);
                    float ripple=(1-smoothstep(.014,.07,delta))*saturate(1-age);
                    color+=half3(.32,.49,.63)*ripple*_CoastRain;
                }
                color=CoastAtmosphere(color,p)+BattleLight(p,normal)*(.21+.74*sunward);
                return float4(WarFog(color,i.world),1);
            }
            ENDCG
        }
        UsePass "Coast/Enamel/SHADOWCASTER"
    }
    Fallback Off
}
