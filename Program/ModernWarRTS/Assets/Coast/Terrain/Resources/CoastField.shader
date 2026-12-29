Shader "Coast/Field"
{
    Properties
    {
        _Grain ("Tileable grain", 2D) = "gray" {}
        _Footprints ("Contact shadows", 2D) = "black" {}
        _Excavation ("Crater cells", 2D) = "black" {}
        _Theater ("Stage", Float) = 1
        _ContactUV ("Contact bounds", Vector) = (4,10,.05,.05)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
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
            #include "../../Rendering/BattleLight.cginc"

            sampler2D _Grain, _Footprints;
            sampler2D _Excavation;
            float4 _Excavation_TexelSize;
            float _CoastTime, _Theater, _CoastPlanning;
            float4 _CoastVessels[16], _ContactUV;
            float _VesselCount;

            struct Vertex
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float2 battlefield : TEXCOORD1;
                float4 color : COLOR0;
            };

            struct Fragment
            {
                float4 pos : SV_POSITION;
                float2 world : TEXCOORD0;
                float finish : TEXCOORD1;
                float3 color : COLOR0;
                SHADOW_COORDS(2)
            };

            Fragment vert(Vertex v)
            {
                Fragment o;
                v.vertex.xz=lerp(v.battlefield,v.vertex.xz,_CoastPlanning);
                // All three ground meshes share the centre vertex of each odd-row hex.
                float row=-v.vertex.z/1.5;
                float2 cell=float2(v.vertex.x/1.7320508-frac(round(row)*0.5),row);
                float2 offset=cell-round(cell);
                if(dot(offset,offset)<0.00001)
                    v.vertex.y-=0.24*tex2Dlod(_Excavation,float4((round(cell)+0.5)*_Excavation_TexelSize.xy,0,0)).r;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xz;
                o.finish = v.uv.x;
                o.color = v.color.rgb;
                TRANSFER_SHADOW(o);
                return o;
            }

            // Measured in lattice points, so wave and grass sizes stay fixed on zoom.
            float3 grain(float2 p) { return tex2D(_Grain, p * (1.0 / 256.0)).rgb; }

            float3 ocean(float2 p, float depth, bool river)
            {
                float t = _CoastTime;
                float2 flow = river ? float2(0,1.7) : float2(.67,.47);
                float2 q = p + grain(p*2.8 + t*.4).rg*.067;
                float3 swell = grain(q * float2(3.2,5.9) + t * flow);
                float3 ripples = grain(p * float2(11,21) + swell.rg*1.5 - float2(t*.9,-t*1.4));
                float3 spray = grain(q * float2(42,57) + t * flow * 2);
                float strength = swell.x*.42 + ripples.y*.43 + spray.z*.15;
                float3 deep = river ? float3(.026,.51,.76) : float3(.018,.343,.525);
                float3 shallow = river ? float3(.23,.74,.88) : float3(.085,.745,.706);
                if (_Theater > 9.5 && _Theater < 10.5) { deep=float3(.011,.267,.399); shallow=float3(.013,.436,.49); }
                if (_Theater > 25.5) { deep=float3(.019,.267,.29); shallow=float3(.11,.752,.56); }
                else if (_Theater > 20.5) { deep=float3(.064,.212,.363); shallow=float3(.19,.655,.745); }
                else if (_Theater > 15.5) { deep=float3(.036,.234,.482); shallow=float3(.32,.864,.967); }
                float3 rgb = lerp(shallow, deep, smoothstep(.02, river ? .92 : 3.89, depth + .22*strength));
                rgb *= 1 + (strength-.5)*.56 + (spray.y-.5)*.042;
                float caustic = abs(ripples.z - .44) + abs(swell.z - .62)*.12;
                rgb += (1-smoothstep(.0,.12,caustic))*(river ? .166 : .056);
                float highlights = smoothstep(.65,.96,strength);
                rgb += highlights*float3(.32,.43,.54);

                // Narrow moving surf follows the shoreline instead of moving with the camera.
                float wave = depth + (ripples.z-.5)*.18 + sin(t*2.2+p.x*3)*.045;
                float foam = max(1-smoothstep(.032,.125,wave),
                    (1-smoothstep(.012,.041,abs(wave-.2)))*smoothstep(.12,.59,spray.x));
                float lace=smoothstep(.48,.81,spray.z*.4+ripples.r*.6);
                foam=max(foam,(1-smoothstep(.13,.38,wave))*lace*1.3);
                if(!river)
                {
                    // Distort a narrow submerged hull silhouette by the same wavelets
                    // as the foam. The ship wake mesh continues outside this waterline.
                    float hull=8;
                    [loop] for(int k=0;k<min((int)_VesselCount,16);++k)
                    {
                        float4 vessel=_CoastVessels[k];
                        float2 radius = max(vessel.zw,float2(.12,.08));
                        float2 rel=(p-vessel.xy+(swell.xy-.5)*.085)/radius;
                        hull=min(hull,(length(rel)-1)*radius.y);
                    }
                    rgb *= lerp(.51,1,smoothstep(-.17,.18,hull));
                    float breaks=abs(hull+(spray.r-.5)*.097+(ripples.z-.5)*.18);
                    foam=max(foam,(1-smoothstep(.013,.158,breaks))*(.37+lace*1.32));
                }
                if (_Theater > 9.5 && _Theater < 10.5)
                {
                    float glint = p.x - 3.65 + p.y*.12 + (swell.y-.5)*.93;
                    float beam = exp2(-glint*glint*.81) * smoothstep(.41,.78,strength);
                    rgb += float3(.81,.46,.15)*beam;
                    rgb = lerp(rgb, float3(1.5,1.25,.78), saturate(beam*beam*1.47));
                }
                return lerp(rgb, float3(.89,.975,1), saturate(foam));
            }

            fixed4 frag(Fragment i) : SV_Target
            {
                float2 p = i.world;
                float3 albedo = i.color;
                float3 grit = grain(p*76);
                float3 mottling = grain(p*13);
                float3 clouds = grain(p*.84);
                float contact=tex2D(_Footprints,(p+_ContactUV.xy)*_ContactUV.zw).a;
                [branch] if (i.finish < .5)
                {
                    // Layer fine streaks over broad patches of warm and cool turf.
                    float blades = tex2D(_Grain,(p*99+mottling.xy*1.1)/256).a;
                    float patches = (clouds.x - .5)*.85 + (mottling.y-.5)*.28;
                    albedo += patches*float3(.125,.09,.034);
                    albedo *= 1 + (grit.x-.5)*.047 + (blades-.46)*.293 + (mottling.z-.5)*.085;
                    if (_Theater > 20.5)
                    {
                        bool jungle = _Theater > 25.5;
                        float edge = abs(p.y)+.085*(mottling.y-.5);
                        float center = 1-smoothstep(.93,1.07,edge);
                        float zone = smoothstep(4.43,4.57,p.x)*(1-smoothstep(10.43,10.57,p.x));
                        float bank = p.y-2.27;
                        if (jungle)
                        {
                            bank+=.1*sin(p.x*2.36)+.09*(clouds.y-.5);
                            float marsh=zone*center;
                            albedo=lerp(float3(.44,.699,.196),float3(.513,.388,.213),marsh);
                            float pools=smoothstep(.48,.59,clouds.b+.1*(mottling.x-.5));
                            albedo=lerp(albedo,float3(.29,.54,.39),pools*marsh*.86);
                            albedo*=.79+.28*blades+.15*grit.y+.18*patches;
                            albedo=lerp(albedo,float3(.845,.722,.423),smoothstep(-.19,0,bank));
                        }
                        else
                        {
                            float2 slab=abs(frac(p*float2(1.1,1.8))-.5);
                            float seam=smoothstep(.477,.5,max(slab.x,slab.y));
                            albedo=lerp(float3(.64,.686,.726),float3(.70,.559,.416),zone*(1-center));
                            albedo*=.944+.11*grit.g+.17*patches-.11*seam;
                            if(bank>-.12)albedo=float3(.29,.35,.417);
                        }
                        if(bank>0)albedo=ocean(p,bank,false);
                    }
                    else if (_Theater > 10.5)
                    {
                        float bank = p.y-2.30 + .085*sin(2.9*p.x)+.09*(clouds.y-.5);
                        bool polar = _Theater > 15.5;
                        float drift = smoothstep(4.42,4.64,p.x)*(1-smoothstep(10.36,10.57,p.x))
                                      * smoothstep(-.06,.09,(polar?p.y:-p.y)+.05*sin(p.x*6));
                        float streak = sin(p.y*32+p.x*4+clouds.z*7+sin(p.x*3.9)*2.8);
                        float3 wind = grain(float2(p.x*.7+_CoastTime*.14,p.y*6));
                        albedo = polar ? lerp(float3(.67,.82,.92),float3(.94,.99,1),drift)
                                       : lerp(float3(.97,.74,.44),float3(.98,.60,.245),drift);
                        albedo *= .92+.075*clouds.r+.05*grit.g+.032*streak*(.35+drift)+.05*wind.z;
                        if(bank>-.115)albedo=polar?float3(.96,1,1):float3(1,.86,.55);
                        if(bank>0)albedo=ocean(p,bank,false);
                    }
                    else if (_Theater > 5.5)
                    {
                        float bank = p.y-2.26 + .18*sin(p.x*1.26-.34) + .114*sin(p.x*2.78) + (clouds.y-.5)*.21 + (mottling.x-.5)*.082;
                        float beach = smoothstep(-.55,-.42,bank + (grit.z-.5)*.082);
                        float3 sand = float3(.987,.833,.645) * (.93 + .1*grit.z + .065*clouds.z);
                        albedo = lerp(albedo,sand,beach);
                        if (bank > 0 || _Theater > 9.5)
                            albedo = ocean(p, _Theater > 9.5 ? max(0,p.y-2.35+.05*(p.x-2)) : bank, false);
                    }
                    else if(_CoastPlanning>0 && _Theater<3.5)
                    {
                        // The winding access road frames the assembly grid at close zoom.
                        float bend = 5.16+.165*cos(p.y*1.47)+.068*sin(p.y*3.04);
                        float curb=abs(p.x-bend);
                        float border=1-smoothstep(.321,.338,curb);
                        float3 lane=lerp(float3(.442,.427,.475),float3(.79,.743,.714),smoothstep(.279,.289,curb));
                        float dash=1-smoothstep(.014,.024,curb);
                        lane=lerp(lane,float3(.92,.9,.84),dash*step(.55,frac((p.y+.01)*2.9)));
                        lane*=.965+.053*grit.x;
                        albedo=lerp(albedo,lane,_CoastPlanning*border*smoothstep(-2.8,-2.51,p.y));
                    }
                }
                else if (i.finish < 1.5)
                {
                    float bank = .85 - abs(p.x-8-.25*sin(2.3*p.y)*saturate(abs(p.y)-1.15));
                    albedo = ocean(p.yx, bank, true);
                }
                else if (i.finish < 2.5)
                {
                    albedo *= 1 + .09*(grit.x-.5) + .064*(clouds.z-.5);
                }
                else if (i.finish < 3.5)
                {
                    // Sawn concrete panels, tar seams and mottling on the pier.
                    float2 slabs=float2(p.x+.08*p.y,p.y+.063*(p.x-2))*.89;
                    float2 edge = min(frac(slabs),1-frac(slabs));
                    float gap=min(edge.x,edge.y);
                    float seam = smoothstep(.001,.011,gap);
                    albedo *= (.875 + grit.r*.063 + clouds.x*.066 + mottling.r*.04 + grain(floor(slabs)+.5).x*.074)*lerp(.73,1,seam);
                    albedo+=.036*(1-smoothstep(.002,.009,abs(gap-.013)));
                }
                albedo*=lerp(1,float3(.57,.628,.652),contact);
                half shade = SHADOW_ATTENUATION(i);
                float3 light = float3(.26,.3,.43) + float3(.81,.77,.64)*shade;
                if (_Theater > 9.5 && _Theater < 10.5) light = float3(.231,.223,.395)+float3(1.012,.76,.444)*shade;
                #ifndef UNITY_COLORSPACE_GAMMA
                    albedo = GammaToLinearSpace(max(0,albedo));
                #else
                    light = sqrt(light);
                #endif
                half3 flash=BattleLight(float3(p.x,0,p.y),half3(0,1,0));
                half3 ground=albedo*light;
                ground=lerp(ground,ground*.78+half3(.04,.07,.1)*smoothstep(.42,.61,clouds.z),_CoastRain);
                return float4(CoastAtmosphere(ground,float3(p.x,0,p.y))+flash*(.48+albedo),1);
            }
            ENDCG
        }
        // A camera depth pass is required for the built-in screen-space shadow lookup.
        UsePass "Coast/Enamel/SHADOWCASTER"
    }
    Fallback Off
}
