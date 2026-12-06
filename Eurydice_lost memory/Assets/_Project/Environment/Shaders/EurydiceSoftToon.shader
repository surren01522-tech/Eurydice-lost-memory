Shader "Eurydice/Soft Toon Lit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        _DaybreakGlaze ("Sky and sunlight glaze", Range(0,1)) = 0
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _PigmentSaturation ("Paint saturation", Range(0,1.25)) = 1
        _SkyBounce ("Cool reflected light", Range(0,0.15)) = 0
        _ShadeTint ("Shade Tint", Color) = (0.86, 0.94, 1.05, 1)
        _SunTint ("Sun Tint", Color) = (1.06, 0.98, 0.85, 1)
        _ThinTransmission ("Petal transmission", Range(0,1)) = 0
        _FillLight ("Shadow Fill", Range(0, 1)) = 0.77
        _BandCenter ("Light Band Center", Range(-0.2, 0.95)) = 0.18
        _BandSoftness ("Light Band Softness", Range(0.02, 0.45)) = 0.17
        _RimStrength ("Sky Rim Strength", Range(0, 0.3)) = 0.10
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _AlphaClip ("Alpha Clip", Float) = 0
        [HideInInspector] _Surface ("Surface", Float) = 0
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 0)
        _EmissionMap ("Emission Map", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardToon"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_local_fragment _ _EMISSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Environment/Shaders/MoonlitLowMist.hlsl"
            #include "DaybreakWash.hlsl"
            float _DaybreakGlaze;
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            // Match the UnityPerMaterial layout of the URP Lit passes used below.
            float _PigmentSaturation;
            float _SkyBounce;
            float4 _ShadeTint;
            float4 _SunTint;
            float _ThinTransmission;
            float _FillLight;
            float _RimStrength;
            float _BandCenter;
            float _BandSoftness;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    half3 vertexLight : TEXCOORD5;
                #endif
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 screenShadow : TEXCOORD4;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    output.vertexLight = VertexLighting(position.positionWS, output.normalWS);
                #endif
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    output.screenShadow = GetShadowCoord(position);
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(albedo.a - _Cutoff);
                #endif

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light key = GetMainLight(input.screenShadow);
                #else
                    Light key = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                #endif
                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                half facing = dot(normalWS, key.direction);
                half softness = lerp(_BandSoftness, max(_BandSoftness, 0.43h), _EurydiceStageSurfaceLight);
                half band = smoothstep(_BandCenter - softness, _BandCenter + softness, facing);
                band *= key.shadowAttenuation * key.distanceAttenuation;
                half3 ambient = saturate(SampleSH(normalWS));
                half skyFacing = saturate(normalWS.y * 0.5h + 0.5h);
                half3 fill = _FillLight + 0.10h * skyFacing + 0.06h * ambient;
                fill *= lerp(1.0h, lerp(0.71h, 1.06h, band), _EurydiceStageSurfaceLight);
                half3 tint = lerp(_ShadeTint.rgb, _SunTint.rgb, band);
                half3 sunlight = key.color * (0.34h * band);
                half luminance = Luminance(albedo.rgb);
                albedo.rgb = lerp(luminance.xxx, albedo.rgb, _PigmentSaturation);
                half3 color = albedo.rgb * tint * (fill + sunlight);
                color += sqrt(saturate(albedo.rgb)) * half3(0.50h, 0.77h, 1.0h) * (_SkyBounce * (1.0h - band));
                color = DaybreakWash(color, input.positionWS, band * saturate(Luminance(key.color)), _DaybreakGlaze);
                if (_EurydiceLowMist.w > 0)
                {
                    color = albedo.rgb * MoonIrradiance(normalWS, key);
                    half petal = saturate((albedo.r - albedo.g) * 5);
                    color += ThinMoonLight(albedo.rgb, normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS),
                        key.direction, key.color * key.shadowAttenuation, _ThinTransmission * petal);
                }
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light localLight = GetAdditionalLight(lightIndex, inputData.positionWS);
                        half facingLight = saturate(dot(normalWS, localLight.direction));
                        color += albedo.rgb * localLight.color * saturate(localLight.distanceAttenuation) * facingLight;
                    LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    color += albedo.rgb * input.vertexLight;
                #endif

                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half edge = 1.0h - saturate(dot(normalWS, viewDir));
                half rim = edge * edge * edge * skyFacing * _RimStrength;
                rim += _EurydiceStageSurfaceLight * pow(edge, 3.6h) * skyFacing * (0.025h + 0.12h * band);
                color += rim * lerp(half3(0.70h, 0.83h, 1.0h), albedo.rgb, 0.35h);
                #if defined(_EMISSION)
                    color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;
                #endif
                return half4(MixFog(MoonlitLowMist(color, input.positionWS), input.fogFactor), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
}
