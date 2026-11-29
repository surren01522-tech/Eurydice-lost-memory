Shader "Eurydice/Drifting Cloud Sea"
{
    Properties
    {
        _DeepColor ("Cloud shadow", Color) = (0.48, 0.68, 0.84, 1)
        _LightColor ("Sunlit cloud", Color) = (1.0, 0.955, 0.84, 1)
        _Drift ("Wind speed (m/s)", Range(0, 2)) = 0.46
        _Opacity ("Density", Range(0, 1)) = 0.94
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Name "Clouds"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor, _LightColor;
                float _Drift, _Opacity;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };

            float Hash(float2 p)
            {
                float3 h = frac(p.xyx * float3(0.1031, 0.11369, 0.13787));
                h += dot(h, h.yzx + 19.19);
                return frac((h.x + h.y) * h.z);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x),
                            lerp(Hash(i + float2(0,1)), Hash(i + 1.0), f.x), f.y);
            }
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.local = v.positionOS;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 wind = _Time.y * _Drift * float2(1.0, 0.26);
                float2 p = (i.local.xz - wind) * 0.105;
                float broad = Noise(p * 0.47);
                float billow = broad * 0.59 + Noise(p + broad) * 0.30 + Noise(p * 2.37 - wind * 0.012) * 0.11;
                half facing = dot(normalize(i.normalWS), normalize(float3(-0.4, 0.8, -0.35)));
                half light = smoothstep(0.21, 0.91, billow * 0.75 + facing * 0.32);
                half3 color = lerp(_DeepColor.rgb, _LightColor.rgb, light);
                float edge = i.uv.x + (billow - 0.5) * 0.12;
                half opacity = smoothstep(0.02, 0.18, edge) * (1.0 - smoothstep(0.78, 0.99, edge)) * _Opacity;
                return half4(MixFog(color, i.fog), opacity);
            }
            ENDHLSL
        }
    }
}
