Shader "Eurydice/Objective Beacon"
{
    Properties { _Stone ("Soul stone", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend One One
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Stone;
        CBUFFER_END
        struct Attributes { float3 position : POSITION; };
        struct Varyings { float4 clip : SV_POSITION; float3 uv : TEXCOORD0; };
        half3 Tint() { return lerp(half3(2.5,1.18,.21), half3(.20,2.05,1.73), _Stone); }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float2 uv = input.position.xy;
                float3 origin = TransformObjectToWorld(float3(0,0,0));
                float2 view = GetCameraPositionWS().xz - origin.xz;
                float2 side = float2(view.y,-view.x) * rsqrt(max(dot(view,view),0.0001));
                float width = lerp(.3384,.4536,_Stone) * lerp(1,.45,uv.y);
                width *= 1 + .7 * smoothstep(25,95,length(view));
                float3 world = origin + float3(side.x,0,side.y) * ((uv.x*2-1)*width);
                world.y += uv.y * lerp(30,40,_Stone);
                if (input.position.z > .5)
                    world = origin + float3(uv.x*2-1,.02,uv.y*2-1)*lerp(.8,1.05,_Stone);
                o.clip = TransformWorldToHClip(world);
                o.uv = input.position;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (i.uv.z > .5)
                {
                    float2 p = i.uv.xy*2-1;
                    float r = length(p);
                    float d = abs(r-.84);
                    if (_Stone > .5) d = min(d,abs(r-.66));
                    float aa = max(fwidth(r),.007);
                    float ring = 1-smoothstep(.012,.012+aa,d);
                    if (_Stone < .5) ring *= smoothstep(-.85,-.5,cos(atan2(p.y,p.x)*4));
                    return half4(Tint()*ring*.7,0);
                }
                float x = abs(i.uv.x*2-1);
                float y = i.uv.y;
                float core = exp2(-34*x*x);
                float veil = pow(saturate(1-x),1.6);
                float fade = (1-smoothstep(.70,1,y))*smoothstep(0,.04,y);
                float shimmer = .94 + .06*sin(12*y-_Time.y*2);
                return half4(Tint()*(.68*core+.38*veil)*fade*shimmer,0);
            }
            ENDHLSL
        }
    }
}
