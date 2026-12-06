Shader "Eurydice/Soul Stone/Faceted Glass"
{
    Properties
    {
        _Deep ("Deep glass", Color) = (.14,.53,.62,1)
        _Pale ("Sunlit glass", Color) = (.80,1,.96,1)
        [HDR] _Gleam ("Facet gleam", Color) = (1,1.3,1.18,1)
        _Opacity ("Glass opacity", Range(0,1)) = .19
        _Edge ("Edge light", Range(0,1)) = .58
        _Bend ("Refraction at 1080p (pixels)", Range(0,8)) = 3.2
        _Heart ("Inner glow", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Visible faces",Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Crystal"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Environment/Shaders/MoonlitLowMist.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Pale, _Gleam;
                half _Opacity, _Edge, _Bend, _Heart, _Cull;
            CBUFFER_END
            struct A { float3 p:POSITION; float3 n:NORMAL; float3 bary:TEXCOORD0; float3 bevel:TEXCOORD1; };
            struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; float3 edge:TEXCOORD2; half h:TEXCOORD3; half fog:TEXCOORD4; };
            V Vert(A a)
            {
                V o;
                o.world=TransformObjectToWorld(a.p);
                o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(a.n);
                o.edge=a.bary+1.0-a.bevel;
                o.h=saturate(a.p.y+.51);
                o.fog=ComputeFogFactor(o.p.z);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                float3 n=normalize(i.n);
                if(dot(n,eye)<0)n=-n;
                float fresnel=pow(1-saturate(dot(n,eye)),2.9);
                float3 r=reflect(-eye,n);
                Light sun=GetMainLight();
                float glint=pow(saturate(dot(r,sun.direction)),19);
                float sky=smoothstep(-.28,.79,r.y);
                float ribbon=1-smoothstep(.04,.28,abs(dot(r,normalize(float3(-.58,.73,.36)))-.43));
                float3 dist=i.edge/max(fwidth(i.edge),.0001);
                float bevel=1-smoothstep(.28,1.20,min(dist.x,min(dist.y,dist.z)));
                float edge=bevel*(.18+.55*sky+.27*glint)*_Edge;
                float daylight=saturate(.50+.50*dot(n,sun.direction));
                float facet=smoothstep(.22,.78,daylight);
                half3 jewel=lerp(_Deep.rgb,_Pale.rgb,saturate(.04+.31*sky+.15*i.h+.15*ribbon+.23*facet));
                jewel*=lerp(half3(.40,.72,.84),half3(1,1,1),facet);
                jewel+=_Gleam.rgb*(.27*ribbon*sky+.92*glint+edge*.65);
                jewel=lerp(jewel,_Gleam.rgb*(.64+.32*i.h+.20*sin(_Time.y*1.5+i.h*2)),_Heart);
                half alpha=saturate(_Opacity+(1-facet)*(.11+.09*(1-i.h))+_Edge*(.32*fresnel+.11*ribbon+.17*glint)+edge*.40);
                if (_EurydiceLowMist.w > 0)
                {
                    half glimmer = 0.38h + 1.65h * saturate(edge + ribbon * sky + fresnel);
                    jewel = lerp(jewel * 0.35h, jewel + _Gleam.rgb * glimmer, NearlightWeight(i.world));
                }
                half3 contribution=MixFog(jewel,i.fog)*alpha;
                // Offset the transmitted opaque scene slightly while retaining transparent objects behind the shell.
                if(_Bend>0 && _CameraOpaqueTexture_TexelSize.z>8)
                {
                    float2 uv=GetNormalizedScreenSpaceUV(i.p);
                    float2 offset=TransformWorldToViewDir(n).xy*(_Bend/1080.0)*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1);
                    half3 shifted=SampleSceneColor(saturate(uv+offset));
                    contribution+=(shifted-SampleSceneColor(uv))*(1-alpha)*.40h;
                }
                return half4(contribution,alpha);
            }
            ENDHLSL
        }
    }
}

