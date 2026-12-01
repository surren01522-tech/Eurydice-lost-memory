Shader "Eurydice/Painted Morning Sky"
{
    Properties
    {
        _Daylight ("Directional sunlight", Range(0,1)) = 0
        _SunDirection ("Direction to the sun", Vector) = (0.453,0.588,-0.67,0)
        _Horizon ("Horizon haze", Color) = (.84,.88,.86,1)
        _Zenith ("High sky", Color) = (.43,.67,.84,1)
        _CloudShade ("Cloud shade", Color) = (.70,.79,.85,1)
        _CloudLight ("Cloud sunlight", Color) = (1,.97,.90,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _SunDirection;
            half _Daylight;
            half4 _Horizon, _Zenith, _CloudShade, _CloudLight;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(vertex.xyz);
                o.ray=vertex.xyz;
                return o;
            }
            float Hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float Noise(float3 p)
            {
                float3 i=floor(p), f=frac(p);
                f=f*f*(3.-2.*f);
                float2 xz=float2(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x));
                i.y+=1.;
                float2 top=float2(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x));
                return lerp(lerp(xz.x,xz.y,f.z),lerp(top.x,top.y,f.z),f.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 ray=normalize(i.ray);
                float h=ray.y;
                half3 sky=lerp(_Horizon.rgb,_Zenith.rgb,smoothstep(-.06,.80,h));
                float3 p=ray*float3(3.8,4.6,3.8)+float3(12,2,8);
                float cloud=Noise(p)*.66+Noise(p*2.15)*.25+Noise(p*4.1)*.09;
                float edge=cloud-abs(h-.23)*.40;
                float shape=smoothstep(.44,.54,edge)*smoothstep(-.10,.02,h);
                float sunward=saturate(.48+.48*h+.24*ray.x);
                half3 puff=lerp(_CloudShade.rgb,_CloudLight.rgb,saturate((edge-.43)*2.4+sunward));
                half3 result=lerp(sky,puff,shape*.87);
                float alignment=saturate(dot(ray,normalize(_SunDirection.xyz)));
                float atmospheric=pow(alignment,7.0);
                float halo=pow(alignment,85.0);
                float rim=smoothstep(.42,.48,edge)*(1-smoothstep(.49,.60,edge));
                result+=_Daylight*(atmospheric*half3(.155,.081,.021)+halo*half3(.34,.22,.09)
                    +rim*atmospheric*half3(.16,.12,.065)+smoothstep(.9986,.99975,alignment)*half3(.62,.5,.30));
                return half4(result,1);
            }
            ENDHLSL
        }
    }
}
