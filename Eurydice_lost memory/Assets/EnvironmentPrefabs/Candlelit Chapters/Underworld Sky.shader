
Shader "Eurydice/Candlelit Chapters/Night Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (.06,.08,.18,1)
        _Horizon ("Distant haze", Color) = (.21,.27,.39,1)
        _Cloud ("Cloud banks", Color) = (.13,.16,.29,1)
        _Veil ("Ribbon of light", Color) = (.19,.40,.43,1)
        _Ribbon ("Ribbon strength", Range(0,1)) = 0
        _Stars ("Starlight", Range(0,1)) = .45
        _MoonDirection ("Direction to crescent", Vector) = (-.45,.35,.83,0)
        _Lyra ("Lyra constellation", Range(0,1)) = 0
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
            half4 _Zenith, _Horizon, _Cloud, _Veil;
            float4 _MoonDirection;
            half _Ribbon, _Stars, _Lyra;
            CBUFFER_END
            struct SkyRay { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            SkyRay Vert(float4 pos : POSITION)
            {
                SkyRay result;
                result.positionCS = TransformObjectToHClip(pos.xyz);
                result.direction = pos.xyz;
                return result;
            }
            float Hash(float3 cell)
            {
                cell = frac(cell * .1031);
                cell += dot(cell,cell.yzx + 33.33);
                return frac((cell.x + cell.y) * cell.z);
            }
            float Noise(float3 p)
            {
                float3 c = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                float4 bottom = float4(Hash(c),Hash(c+float3(1,0,0)),Hash(c+float3(0,0,1)),Hash(c+float3(1,0,1)));
                c.y += 1;
                float4 top = float4(Hash(c),Hash(c+float3(1,0,0)),Hash(c+float3(0,0,1)),Hash(c+float3(1,0,1)));
                float4 v = lerp(bottom,top,f.y);
                return lerp(lerp(v.x,v.y,f.x),lerp(v.z,v.w,f.x),f.z);
            }
            // Evaluate stars in direction space so there is no seam at the horizon or poles.
            float Stars(float3 dir,float frequency)
            {
                float3 p=dir*frequency, cell=floor(p);
                float3 center=.24+.52*float3(Hash(cell),Hash(cell+18),Hash(cell+33));
                float dist=length(frac(p)-center);
                float size=lerp(.038,.10,Hash(cell+7));
                float aa=max(fwidth(dist),.015);
                return (1-smoothstep(size-aa*.5,size+aa*.5,dist))*step(.58,Hash(cell+51));
            }
            float LyreEdge(float2 p,float2 a,float2 b)
            {
                float2 edge=b-a;
                float d=length(p-a-edge*saturate(dot(p-a,edge)/dot(edge,edge)));
                float node=length(p-a);
                return .08*(1-smoothstep(.0005,.0018,d))+.88*exp(-node*node/.000023);
            }
            half4 Frag(SkyRay i) : SV_Target
            {
                float3 ray=normalize(i.direction);
                float h=ray.y, latitude=smoothstep(-.045,.72,h);
                half3 color=lerp(_Horizon.rgb,_Zenith.rgb,latitude);
                float3 p=ray*float3(4,7,4)+float3(9,2,6);
                float cloud=.68*Noise(p)+.23*Noise(p*2.07)+.09*Noise(p*4.25);
                float bank=smoothstep(.42,.62,cloud-abs(h-.14)*.48)*smoothstep(-.05,.055,h);
                color=lerp(color,_Cloud.rgb,bank*.82);
                float band=h-.37-.15*ray.x+.09*sin(3.8*ray.z+ray.x);
                color+=_Veil.rgb*_Ribbon*exp(-abs(band)*14)*(.23+.65*Noise(p*.68));
                float star=Stars(ray,29)+.48*Stars(ray+.0,51);
                color+=float3(.75,.87,1)*star*_Stars*smoothstep(.015,.24,h)*(1-.77*bank);
                float3 moon=normalize(_MoonDirection.xyz);
                float d=length(ray-moon), offset=length(ray-normalize(moon+float3(.013,.009,0)));
                float crescent=(1-smoothstep(.027,.030,d))*smoothstep(.025,.028,offset);
                color+=float3(.84,.86,.78)*(crescent*.66+.04*exp(-19*d))*(1-.68*bank);
                if (_Lyra>.001 && ray.z>.45)
                {
                    float2 q=ray.xy/max(ray.z,.01)-float2(.18,.40);
                    float2 a=float2(-.09,.063), b=float2(-.039,.040), c=float2(.009,.049);
                    float2 d2=float2(.072,-.028), e=float2(.022,-.045);
                    color+=_Lyra*float3(.92,.85,.71)*(LyreEdge(q,a,b)+LyreEdge(q,b,c)+LyreEdge(q,c,d2)+LyreEdge(q,d2,e)+LyreEdge(q,e,b));
                }
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
