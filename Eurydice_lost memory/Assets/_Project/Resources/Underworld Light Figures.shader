Shader "Eurydice/Underworld/Light Figures"
{
    Properties { _Chapter ("Chapter", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Chapter;
            CBUFFER_END
            struct A { float3 p:POSITION; float2 uv:TEXCOORD0; half4 c:COLOR; };
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; half4 c:COLOR; };
            V Vert(A i)
            {
                V o; float3 world=TransformObjectToWorld(i.p);
                o.p=TransformWorldToHClip(world); o.uv=i.uv; o.c=i.c;
                o.c.a*=1-smoothstep(12,30,distance(world,GetCameraPositionWS())); return o;
            }
            float segment(float2 p,float2 a,float2 b)
            {
                float2 d=b-a; return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv*2-1;
                float d=length(p);
                if (_Chapter < .5) d=min(d,length(float2(p.x*2.4,p.y)));
                else if (_Chapter < 1.5) {
                    float along = p.y + .08;
                    float taper = saturate(1 - abs(along) * 1.85);
                    float vein = p.x - .21 * sin(along * 3.6);
                    d = length(float2(vein * 2.3, max(0,abs(along)-.41)));
                    d += (1-taper)*.08;
                } else if (_Chapter < 2.5) {
                    d=min(segment(p,float2(-.42,-.30),float2(-.02,.32)),segment(p,float2(-.02,.32),float2(.23,.08)));
                } else if (_Chapter < 3.5) {
                    d=segment(float2(abs(p.x),p.y),float2(0,-.12),float2(.66,.22));
                } else {
                    float2 a=float2(-.46,-.2),b=float2(.05,.32),c=float2(.40,-.05);
                    d=min(length(p-a),min(length(p-b),length(p-c)));
                    d=min(d,min(segment(p,a,b),segment(p,b,c))*1.8+.05);
                }
                float core=1-smoothstep(.016,.055+fwidth(d),d);
                float glow=exp2(-13*d);
                float edge=1-smoothstep(.77,.99,max(abs(p.x),abs(p.y)));
                return half4((i.c.rgb*(.40*glow+2.8*core)+.48*core)*i.c.a*edge,0);
            }
            ENDHLSL
        }
    }
}
