Shader "Eurydice/Environment/Daybreak Veil"
{
    Properties
    {
        [Enum(Sunshaft,0,Mist,1,Halo,2,Sunpatch,3)] _Form ("Shape", Float) = 0
        [HDR] _Tint ("Light color", Color) = (1,0.87,0.62,1)
        _Opacity ("Strength", Range(0,1)) = 0.30
        _Drift ("Drift speed", Range(0,2)) = 0.42
        _Seed ("Pattern offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Name "Airlight"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Form, _Opacity, _Drift, _Seed;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 fadePhase : TEXCOORD1; };
            Varyings Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 center = TransformObjectToWorld(float3(0,0,0));
                float3 ws = TransformObjectToWorld(pos);
                float3 toView = GetWorldSpaceNormalizeViewDir(center);
                float3 vertical = TransformObjectToWorldDir(float3(0,1,0));
                float3 side = cross(vertical, toView);
                float sideLength = length(side);
                float width = length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                float height = length(mul((float3x3)unity_ObjectToWorld,float3(0,1,0)));
                if (_Form < 1.5)
                {
                    side /= max(sideLength,0.0001);
                    ws = center + pos.y * vertical * height + pos.x * side * width;
                }
                else if (_Form < 2.5)
                {
                    ws = center + pos.x * width * UNITY_MATRIX_V[0].xyz + pos.y * height * UNITY_MATRIX_V[1].xyz;
                }
                float dist = distance(center,_WorldSpaceCameraPos);
                o.fadePhase.x = _Form < 1.5 ? smoothstep(.08,.40,sideLength) * smoothstep(.4,3.8,dist) : 1.0;
                o.fadePhase.y = dot(center.xz,float2(.32,.61)) + _Seed;
                o.pos = TransformWorldToHClip(ws); o.uv=uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = 2*i.uv-1;
                float time = _Time.y * _Drift;
                float ph = i.fadePhase.y;
                float shape;
                if (_Form < .5)
                {
                    float x = p.x * lerp(.85,1.38,i.uv.y) + .055*sin(3*i.uv.y+ph+time*.4);
                    float broad = exp2(-6*x*x);
                    float streaks = .70 + .17*cos(10*x+ph+time*.21) + .08*cos(19*x+ph*.7-time*.13);
                    shape = broad * streaks * smoothstep(0,.24,i.uv.y) * smoothstep(0,.30,1-i.uv.y);
                }
                else if (_Form < 1.5)
                {
                    float wave = .18*sin(3.4*p.x+ph+time*.3) + .06*cos(7*p.x-time*.13);
                    float h = p.y-wave;
                    shape = exp2(-4.0*p.x*p.x-6.5*h*h) * (.79+.15*cos(4*p.x+ph));
                }
                else if (_Form < 2.5)
                {
                    float r = dot(p,p);
                    shape = exp2(-6.8*r) * (.32+.68*exp2(-13*r));
                }
                else
                {
                    float2 q = p + .10*float2(sin(p.y*4+ph+time*.15),cos(p.x*3+ph));
                    float dapples = .65+.20*cos(7*q.x-4*q.y+ph+time*.24)+.13*sin(8*q.y+time*.19);
                    shape = exp2(-3.8*dot(q,q))*dapples;
                }
                float2 border = smoothstep(0,.13,1-abs(p));
                half a = saturate(shape*border.x*border.y*_Opacity*i.fadePhase.x);
                return half4(_Tint.rgb*a,a);
            }
            ENDHLSL
        }
    }
}

