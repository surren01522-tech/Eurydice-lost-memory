
Shader "Eurydice/Candlelit Chapters/Layered Stone"
{
    Properties { [MainColor] _BaseColor ("Stone pigment", Color) = (.38,.43,.54,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Environment/Shaders/MoonlitLowMist.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct Vertex {float4 p : POSITION; float3 n : NORMAL;};
            struct Surface {float4 p : SV_POSITION;float3 world : TEXCOORD0;half3 n : TEXCOORD1;half fog : TEXCOORD2;half3 lights : TEXCOORD3;};
            Surface Vert(Vertex v)
            {
                Surface o;
                o.world=TransformObjectToWorld(v.p.xyz);o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.n);o.fog=ComputeFogFactor(o.p.z);
                o.lights=0;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    o.lights=VertexLighting(o.world,o.n);
                #endif
                return o;
            }
            half4 Frag(Surface i) : SV_Target
            {
                half3 n=normalize(i.n);
                float2 xz=i.world.xz;
                float drift=.38*sin(dot(xz,float2(.14,.11)))+.16*sin(dot(xz,float2(.39,-.15)));
                float seam=frac(i.world.y*.37+drift+.045*sin(dot(xz,float2(.25,.56))));
                float edge=min(seam,1-seam);
                float rockFace=1-smoothstep(.58,.94,abs(n.y));
                float strata=1+rockFace*(.16*(seam-.5)-.16*(1-smoothstep(.02,.09,edge)));
                float paint=.046*sin(dot(xz,float2(.27,-.10))+drift)*sin(i.world.y*.45+xz.y*.08);
                half3 albedo=_BaseColor.rgb*(strata+paint);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half band=smoothstep(-.14,.58,dot(n,sun.direction));
                half3 illumination=.11+max(0,SampleSH(n))*.5+sun.color*(.17+.72*band)*lerp(.46,1,sun.shadowAttenuation)+i.lights;
                if (_EurydiceLowMist.w > 0) illumination = MoonIrradiance(n, sun) + i.lights;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light local=GetAdditionalLight(lightIndex,i.world);
                        illumination+=local.color*saturate(local.distanceAttenuation)*saturate(dot(n,local.direction));
                    LIGHT_LOOP_END
                #endif
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                half edgeLight = pow(1.0h - saturate(dot(n,view)), 3.6h);
                half3 skyFill = half3(.16h,.21h,.30h) * (.50h + .50h * saturate(n.y));
                half3 surface = albedo * illumination;
                surface += _EurydiceStageSurfaceLight * (albedo * skyFill * (_EurydiceLowMist.w > 0 ? 0 : 1) + edgeLight * (.025h + .09h * band * sun.shadowAttenuation) * half3(.77h,.86h,1));
                return half4(MixFog(MoonlitLowMist(surface, i.world),i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
