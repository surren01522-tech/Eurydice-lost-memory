Shader "Eurydice/Sunlit Meadow"
{
    Properties
    {
        _DaybreakGlaze ("Sky and sunlight glaze", Range(0,1)) = 0
        [MainColor] _BaseColor ("Clover green", Color) = (0.28, 0.56, 0.40, 1)
        _SpecColor ("Sunlit grass", Color) = (0.68, 0.80, 0.42, 1)
        _EmissionColor ("Slate rock", Color) = (0.39, 0.49, 0.56, 1)
        [HideInInspector] _BaseMap ("Base Map", 2D) = "white" {}
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Surface ("Surface", Float) = 0
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Meadow"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "DaybreakWash.hlsl"
            float _DaybreakGlaze;
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normalWS : TEXCOORD1; float4 shadow : TEXCOORD2; half fog : TEXCOORD3; half3 vertexLight : TEXCOORD4; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS);
                o.positionCS = pos.positionCS;
                o.world = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.shadow = GetShadowCoord(pos);
                o.fog = ComputeFogFactor(pos.positionCS.z);
                o.vertexLight = VertexLighting(pos.positionWS, o.normalWS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                float2 p = i.world.xz;
                float rolls = sin(p.x * 0.13 + 0.85 * sin(p.y * 0.23)) + sin(p.y * 0.23 + p.x * 0.12);
                float brush = sin(dot(p, float2(0.72, 1.46)) + 2.2 * sin(p.x * 0.43));
                half patch = smoothstep(-1.45, 1.65, rolls + brush * 0.20);
                half3 grass = lerp(_BaseColor.rgb, _SpecColor.rgb, patch * 0.64);
                half3 rock = _EmissionColor.rgb * (0.90 + 0.10 * sin(i.world.y * 1.9 + rolls));
                half3 albedo = lerp(rock, grass, smoothstep(0.43, 0.85, n.y));
                InputData lighting = (InputData)0;
                lighting.positionWS = i.world;
                lighting.normalWS = n;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    lighting.shadowCoord = i.shadow;
                #else
                    lighting.shadowCoord = TransformWorldToShadowCoord(i.world);
                #endif
                lighting.bakedGI = SampleSH(n);
                lighting.vertexLighting = i.vertexLight;
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                lighting.shadowMask = half4(1,1,1,1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.emission = albedo * 0.24;
                surface.occlusion = 1;
                surface.alpha = 1;
                half3 shaded = UniversalFragmentBlinnPhong(lighting, surface).rgb;
                Light sun = GetMainLight(lighting.shadowCoord);
                half lit = saturate(dot(n,sun.direction)*1.6h) * sun.shadowAttenuation * saturate(Luminance(sun.color));
                shaded = DaybreakWash(shaded, i.world, lit, _DaybreakGlaze);
                return half4(MixFog(shaded, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Simple Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Simple Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Simple Lit/DepthNormals"
    }
}
