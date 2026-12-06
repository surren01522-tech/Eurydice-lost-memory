
Shader "Eurydice/Candlelit Chapters/Candle"
{
    Properties
    {
        _BaseColor ("Wax", Color) = (.87,.76,.65,1)
        _Heat ("Light through wax", Range(0,1)) = 0
        [Toggle] _Flame ("Flame mesh", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Environment/Shaders/MoonlitLowMist.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Heat,_Flame;
            CBUFFER_END
            struct Vertex {float4 p : POSITION; float3 n : NORMAL;};
            struct Surface {float4 p : SV_POSITION;float3 world : TEXCOORD0;half3 n : TEXCOORD1;half height : TEXCOORD2;half fog : TEXCOORD3;half3 vertexLight : TEXCOORD4;};
            Surface Vert(Vertex v)
            {
                Surface o;
                float phase=dot(TransformObjectToWorld(float3(0,0,0)).xz,float2(1.74,.87));
                float tip=saturate(v.p.y/.215);
                v.p.x+=_Flame*tip*tip*(.016*sin(_Time.y*3.1+phase)+.006*sin(_Time.y*7.6+phase));
                v.p.z+=_Flame*tip*tip*.011*cos(_Time.y*4.3+phase);
                o.world=TransformObjectToWorld(v.p.xyz);o.p=TransformWorldToHClip(o.world);o.n=TransformObjectToWorldNormal(v.n);
                o.height=v.p.y;o.fog=ComputeFogFactor(o.p.z);o.vertexLight=0;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    o.vertexLight=VertexLighting(o.world,o.n);
                #endif
                return o;
            }
            half4 Frag(Surface i) : SV_Target
            {
                half3 normal=normalize(i.n);
                if(_Flame>.5)
                {
                    half core=saturate(dot(normal,GetWorldSpaceNormalizeViewDir(i.world)))*saturate(1.25-i.height*3);
                    half3 emission=lerp(half3(1.6,.48,.075),half3(3.2,2.27,1.12),smoothstep(.03,.68,core));
                    if (_EurydiceLowMist.w > 0)
                        emission *= lerp(0.14h, 2.15h, NearlightWeight(i.world));
                    return half4(MixFog(emission,i.fog),1);
                }
                Light moon=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 direct=i.vertexLight;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp=GetAdditionalLight(lightIndex,i.world);
                        direct+=lamp.color*saturate(lamp.distanceAttenuation)*saturate(dot(normal,lamp.direction));
                    LIGHT_LOOP_END
                #endif
                half3 diffuse=.09+max(0,SampleSH(normal))*.52+moon.color*(.14+.50*saturate(dot(normal,moon.direction)))*moon.shadowAttenuation;
                diffuse+=direct/(1+direct)*.70;
                half warm=smoothstep(.32,.79,i.height);
                half3 color=_BaseColor.rgb*diffuse+_Heat*(.10+warm*warm)*half3(.54,.205,.043);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
