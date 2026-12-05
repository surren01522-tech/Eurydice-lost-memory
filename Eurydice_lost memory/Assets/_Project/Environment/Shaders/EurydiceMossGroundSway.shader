Shader "Eurydice/URP Moss Ground Sway"
{
    Properties
    {
        _MossDark ("Moss Dark", Color) = (0.10, 0.30, 0.055, 1)
        _MossLight ("Moss Light", Color) = (0.38, 0.63, 0.16, 1)
        _LightInfluence ("Light Influence", Range(0, 1)) = 0.85
        _NoiseScale ("Moss Noise Scale", Range(0.05, 4)) = 0.65
        _WindStrength ("Short Grass Wind", Range(0, 0.2)) = 0.035
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1.1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                half3 normalWS : TEXCOORD3;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    half3 vertexLight : TEXCOORD4;
                #endif
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 screenShadow : TEXCOORD5;
                #endif
                half grassMask : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _MossDark;
                half4 _MossLight;
                half _LightInfluence;
                float _NoiseScale;
                float _WindStrength;
                float _WindSpeed;
            CBUFFER_END

            float4 _GrassInteractorPosition;
            float4 _GrassInteractionParams;

            float MossNoise(float2 p)
            {
                float a = sin(p.x * 1.37 + sin(p.y * 0.91));
                float b = sin(p.y * 2.11 + p.x * 0.63);
                float c = sin((p.x + p.y) * 3.17) * 0.35;
                return saturate((a + b + c) * 0.22 + 0.5);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float tip = saturate(input.color.a);
                float phase = dot(world.xz, float2(0.72, 1.19)) * 0.8 + _Time.y * _WindSpeed;
                world.xz += float2(sin(phase), cos(phase * 0.71)) * _WindStrength * tip;

                float2 playerDelta = world.xz - _GrassInteractorPosition.xz;
                float playerDistance = length(playerDelta);
                float interactionRadius = max(_GrassInteractionParams.x, 0.001);
                float interaction = 1.0 - smoothstep(interactionRadius * 0.2, interactionRadius, playerDistance);
                float2 pushDirection = playerDelta / max(playerDistance, 0.001);
                float ripple = sin(playerDistance * 8.0 - _Time.y * _GrassInteractionParams.w);
                float pushAmount = (_GrassInteractionParams.y + ripple * _GrassInteractionParams.z) * interaction;
                world.xz += pushDirection * pushAmount * tip;

                output.positionCS = TransformWorldToHClip(world);
                output.worldPos = world;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    output.vertexLight = VertexLighting(world, output.normalWS);
                #endif
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    output.screenShadow = ComputeScreenPos(output.positionCS);
                #endif
                output.grassMask = tip;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            #include "StagePaving.hlsl"

            half4 frag(Varyings input) : SV_Target
            {
                ClipVegetationOnPaving(input.worldPos.xz);
                float broad = MossNoise(input.worldPos.xz * _NoiseScale);
                float fine = MossNoise(input.worldPos.xz * (_NoiseScale * 5.3));
                half shade = saturate(broad * 0.62h + fine * 0.12h + input.grassMask * 0.21h);
                half3 albedo = lerp(_MossDark.rgb, _MossLight.rgb, shade);

                InputData lighting = (InputData)0;
                lighting.positionWS = input.worldPos;
                lighting.normalWS = NormalizeNormalPerPixel(input.normalWS);
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.worldPos);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.bakedGI = SampleSH(lighting.normalWS);
                lighting.shadowMask = half4(1, 1, 1, 1);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    lighting.shadowCoord = input.screenShadow;
                #else
                    lighting.shadowCoord = TransformWorldToShadowCoord(input.worldPos);
                #endif
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    lighting.vertexLighting = input.vertexLight;
                #endif

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.occlusion = 1;
                surface.alpha = 1;
                half3 lit = UniversalFragmentBlinnPhong(lighting, surface).rgb;
                half3 color = lerp(albedo, lit, _LightInfluence);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}


