Shader "Eurydice/Character/Sky Light"
{
    Properties
    {
        [MainTexture] _BaseMap ("Character atlas", 2D) = "white" {}
        [MainColor] _BaseColor ("Fabric or atlas tint", Color) = (1,1,1,1)
        _AtlasSaturation ("Atlas saturation", Range(0,1.2)) = 1
        [NoScaleOffset] _SignatureMap ("Eyes (R), pendant (G), legwear (B), boots (A)", 2D) = "black" {}
        [Toggle] _UseLegwear ("Tint trousers and boots", Float) = 0
        _TrouserColor ("Trouser color", Color) = (0.36,0.44,0.55,1)
        _BootColor ("Boot color", Color) = (0.23,0.29,0.35,1)
        _SignatureGlow ("Eye and pendant glow", Range(0,2)) = 0
        _ShadeColor ("Twilight shadow tint", Color) = (0.78,0.83,0.98,1)
        _SunColor ("Sunlit tint", Color) = (1,0.95,0.86,1)
        _ThinTransmission ("Thin material transmission", Range(0,1)) = 0
        _ShadowFill ("Shadow fill", Range(0.1,1)) = 0.68
        _BandSoftness ("Light transition", Range(0.04,0.65)) = 0.32
        [HDR] _RimColor ("Edge light color", Color) = (1,0.88,0.68,1)
        _RimStrength ("Edge light strength", Range(0,1)) = 0.35
        _RimPower ("Edge light sharpness", Range(1,8)) = 3.6
        [HDR] _StitchColor ("Scarf stitch color", Color) = (1,0.74,0.36,1)
        _StitchGlow ("Scarf stitch glow", Range(0,2)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadeColor, _SunColor, _RimColor, _StitchColor;
            half _ThinTransmission;
            half _ShadowFill, _BandSoftness, _RimStrength, _RimPower, _StitchGlow, _Cull;
            half _AtlasSaturation, _SignatureGlow, _UseLegwear;
            half4 _TrouserColor, _BootColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "CharacterForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CharacterVertex
            #pragma fragment CharacterFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Environment/Shaders/MoonlitLowMist.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SignatureMap); SAMPLER(sampler_SignatureMap);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    half3 vertexLight : TEXCOORD4;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings CharacterVertex(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS);
                o.positionWS = pos.positionWS;
                o.positionCS = pos.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    o.vertexLight = VertexLighting(o.positionWS, o.normalWS);
                #endif
                return o;
            }

            half3 LocalDiffuse(Light light, half3 n)
            {
                half wrap = saturate(dot(n, light.direction) * 0.72h + 0.28h);
                return light.color * (wrap * min(light.distanceAttenuation, 1.5) * light.shadowAttenuation);
            }

            // The animated scarf strip has a continuous UV from knot to tip.
            float StitchMask(float2 uv)
            {
                float spacing = (uv.y - 0.47) / 0.155;
                float2 d = float2(abs(uv.x - 0.52) / 0.125, abs(frac(spacing + 0.5) - 0.5) / 0.205);
                float distanceToEdge = d.x + d.y;
                float aa = max(fwidth(distanceToEdge), 0.035);
                float diamonds = 1.0 - smoothstep(1.0-aa, 1.0+aa, distanceToEdge);
                return diamonds * step(0.40, uv.y) * step(uv.y, 0.86);
            }

            half4 CharacterFragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = NormalizeNormalPerPixel(i.normalWS) * IS_FRONT_VFACE(face, 1.0h, -1.0h);
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                albedo = lerp(Luminance(albedo).xxx, albedo, _AtlasSaturation);
                half4 marks = 0;
                if (_SignatureGlow > 0.0h || _UseLegwear > 0.5h)
                    marks = SAMPLE_TEXTURE2D(_SignatureMap, sampler_SignatureMap, i.uv);
                if (_UseLegwear > 0.5h)
                {
                    half3 fabric = lerp(_TrouserColor.rgb, _BootColor.rgb, marks.a);
                    half detail = lerp(0.68h, 1.12h, saturate(Luminance(albedo)));
                    albedo = lerp(albedo, fabric * detail * _BaseColor.rgb, marks.b);
                }
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = float4(GetNormalizedScreenSpaceUV(i.positionCS), 0, 1);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord, i.positionWS, half4(1,1,1,1));
                half sunEnergy = min(Max3(sun.color.r, sun.color.g, sun.color.b) * sun.distanceAttenuation, 1.0h);
                half facing = dot(n, sun.direction);
                half band = smoothstep(-0.10h - _BandSoftness, -0.10h + _BandSoftness, facing);
                half lit = lerp(saturate(facing * 0.5h + 0.5h), band, 0.55h);
                lit *= sun.shadowAttenuation * sunEnergy;

                half sky = saturate(n.y * 0.5h + 0.5h);
                half3 fill = _ShadeColor.rgb * (_ShadowFill + 0.12h * sky) + 0.12h * saturate(SampleSH(n));
                half3 daylight = _SunColor.rgb * (0.64h + 0.43h * min(sun.color, 2.0h));
                half3 color = albedo * lerp(fill, daylight, lit);
                half thin = _ThinTransmission * saturate((albedo.r - albedo.g) * 6);
                if (_EurydiceLowMist.w > 0)
                {
                    color = albedo * MoonIrradiance(n, sun);
                    color += ThinMoonLight(albedo, n, view, sun.direction, sun.color * sun.shadowAttenuation, thin);
                }
                half clothSheen = pow(saturate(dot(n, SafeNormalize(view + sun.direction))), 12.0h);
                color += lerp(albedo, _SunColor.rgb, 0.14h) * (0.085h * clothSheen * sunEnergy * sun.shadowAttenuation);

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    half3 local = 0;
                    #if USE_CLUSTER_LIGHT_LOOP
                        [loop] for (uint lightIndex=0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
                        {
                            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                            local += LocalDiffuse(GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1)), n);
                        }
                    #endif
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1));
                        local += LocalDiffuse(lamp, n);
                        if (_EurydiceLowMist.w > 0)
                            color += ThinMoonLight(albedo, n, view, lamp.direction, lamp.color * lamp.distanceAttenuation, thin);
                    LIGHT_LOOP_END
                    color += albedo * min(local, 2.0h) * 0.55h;
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    color += albedo * min(i.vertexLight, 2.0h) * 0.55h;
                #endif

                half edge = pow(1.0h - saturate(dot(n,view)), _RimPower);
                half backlight = saturate(-dot(view, sun.direction));
                half sunSide = saturate(dot(n,sun.direction) * 0.5h + 0.5h);
                half rim = edge * (0.14h * sky + sunEnergy * sun.shadowAttenuation * sunSide * (0.28h + 0.80h * backlight));
                color += _RimColor.rgb * (rim * _RimStrength);
                if (_SignatureGlow > 0.0h)
                {
                    color += (marks.r * half3(0.55h,0.47h,0.28h) + marks.g * half3(0.05h,0.12h,0.38h)) * _SignatureGlow;
                }
                if (_StitchGlow > 0.0h)
                    color += _StitchColor.rgb * (_StitchGlow * StitchMask(i.uv));
                return half4(MixFog(MoonlitLowMist(color, i.positionWS), i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
