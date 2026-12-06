Shader "Eurydice/Underworld/Local Moon Haze"
{
    Properties { _Scatter ("Scattering tint and density", Vector) = (.24,.39,.65,.20) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Front
            ZTest Always
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Scatter;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
            V Vert(float3 vertex:POSITION) { V o; o.world=TransformObjectToWorld(vertex); o.pos=TransformWorldToHClip(o.world); return o; }
            half4 Frag(V i):SV_Target
            {
                float3 eye=GetCameraPositionWS(), ray=normalize(i.world-eye);
                float3 o=TransformWorldToObject(eye), d=mul((float3x3)unity_WorldToObject,ray);
                float a=dot(d,d), b=dot(o,d), h=b*b-a*(dot(o,o)-.25);
                if(h<=0) discard;
                float start=max(0,(-b-sqrt(h))/a), end=(-b+sqrt(h))/a;
                float raw=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
                float sceneDepth=LinearEyeDepth(raw,_ZBufferParams)/max(.001,-TransformWorldToViewDir(ray).z);
                end=min(end,sceneDepth); if(end<=start) discard;
                float stepLength=(end-start)/6, depth=0;
                [unroll] for(int k=0;k<6;k++){
                    float t=start+(k+.5)*stepLength; float3 local=o+t*d;
                    float shape=saturate(1-4*dot(local,local));
                    float drift=.85+.15*sin(dot(local,float3(6,11,4))+_Time.y*.43);
                    float lit=1;
                    if (_Scatter.b>_Scatter.r) lit=lerp(.15,1,MainLightRealtimeShadow(TransformWorldToShadowCoord(eye+ray*t)));
                    depth+=shape*shape*drift*lit;
                }
                half alpha=(1-exp2(-depth*stepLength*_Scatter.a))*(1-smoothstep(23,52,start));
                return half4(_Scatter.rgb*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
