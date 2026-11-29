Shader "Eurydice/Character/Memory Spirit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Character atlas", 2D) = "white" {}
        _ShadowTint ("Spirit shadow tint", Color) = (0.22,0.35,0.56,1)
        _SpiritTint ("Spirit light tint", Color) = (0.68,0.88,0.99,1)
        [HDR] _RimTint ("Rim tint", Color) = (0.69,0.96,1.0,1)
        _RimStrength ("Rim glow", Range(0,2)) = 0.9
        _RimPower ("Rim sharpness", Range(0.6,6)) = 2.65
        _Opacity ("Body opacity", Range(0,1)) = 0.76
        _FootFade ("Foot fade", Range(0,1)) = 0.66
        _AtlasColor ("Original color", Range(0,1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _ShadowTint, _SpiritTint, _RimTint;
            half _RimStrength, _RimPower, _Opacity, _FootFade, _AtlasColor;
        CBUFFER_END
        ENDHLSL

        // Resolve the nearest surface before blending the atlas. Hair, hands and lyre
        // share a single imported mesh whose triangle order is not sorted by distance.
        Pass
        {
            Name "SpiritSilhouette"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            struct DepthInput
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct DepthOutput
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            DepthOutput DepthVertex(DepthInput input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                DepthOutput output = (DepthOutput)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetVertexPositionInputs(input.positionOS.xyz).positionCS;
                return output;
            }
            half4 DepthFragment(DepthOutput input) : SV_Target
            {
                clip(_Opacity - 0.0001h);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Spirit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite Off
            ZTest Equal
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SpiritVertex
            #pragma fragment SpiritFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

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
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half height : TEXCOORD3;
                half fog : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SpiritVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                float height = max(unity_RendererBounds_Max.y - unity_RendererBounds_Min.y, 0.0001);
                output.height = saturate((position.positionWS.y - unity_RendererBounds_Min.y) / height);
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 SpiritFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 atlas = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half value = Luminance(atlas.rgb);
                half3 normal = NormalizeNormalPerPixel(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half rim = pow(1.0h - saturate(dot(normal, view)), _RimPower);

                // A soft skylight gives the translucent face volume in unlit chapter scenes.
                half sky = saturate(normal.y * 0.5h + 0.5h);
                half tone = smoothstep(0.04h, 0.90h, sqrt(value)) * (0.79h + 0.21h * sky);
                half3 color = lerp(_ShadowTint.rgb, _SpiritTint.rgb, tone);
                color = max(0.0h, color + (atlas.rgb - value) * _AtlasColor);
                // The pale eyes and metallic ornaments pick up the color of the rim.
                color += _RimTint.rgb * (0.42h * smoothstep(0.36h, 0.78h, value));
                half shimmer = 0.94h + 0.06h * sin(_Time.y * 1.05h - input.height * 4.0h);
                color += _RimTint.rgb * (rim * _RimStrength * shimmer);
                half footMask = 1.0h - smoothstep(0.0h, 0.34h, input.height);
                half alpha = saturate(_Opacity * (1.0h + 0.26h * rim)) * (1.0h - _FootFade * footMask);
                return half4(MixFog(color, input.fog), alpha * atlas.a);
            }
            ENDHLSL
        }
    }
}
