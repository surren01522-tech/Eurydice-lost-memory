#ifndef EURYDICE_MOONLIT_LOW_MIST
#define EURYDICE_MOONLIT_LOW_MIST

float _EurydiceStageSurfaceLight;
float4 _EurydiceLowMist;
float4 _EurydiceWaveOrigin;
half4 _EurydiceWaveTint;

// All large-stage surfaces share a sky-facing hemisphere and a shadowed base.
half3 MoonIrradiance(half3 n, Light moon)
{
    half up = saturate(.48h + .52h * n.y);
    half facing = smoothstep(-.32h,.76h,dot(n,moon.direction));
    half shadow = saturate(moon.shadowAttenuation * moon.distanceAttenuation);
    half3 fill = lerp(half3(.065h,.075h,.14h), half3(.28h,.29h,.47h), up);
    return fill * lerp(.66h,1.0h,shadow) + moon.color * half3(.85h,.95h,1.12h) * facing * shadow;
}

half3 ThinMoonLight(half3 dye, half3 n, half3 view, half3 lightDir, half3 lightColor, half amount)
{
    half through = saturate(dot(-view,lightDir));
    half edge = 1 - saturate(abs(dot(n,view)));
    return dye * lightColor * amount * through * through * (.14h + .86h * edge * edge);
}

// Game cameras sit behind the traveller. Keep nearby sources bright, then fade their HDR gain into the fog.
half NearlightWeight(float3 world)
{
    return 1.0h - smoothstep(12.0, 30.0, distance(world, GetCameraPositionWS()));
}

// Approximate how much low-lying mist lies along the viewing ray.
half3 MoonlitLowMist(half3 color, float3 world)
{
    if (_EurydiceLowMist.w > 0)
    {
        float3 eye = GetCameraPositionWS();
        float depth = length(world - eye);
        float layer = 4.5 + 1.6 * sin(world.x * 0.054 + world.z * 0.032);
        float nearDensity = exp2(-0.17 * max(0.0, eye.y - layer));
        float farDensity = exp2(-0.17 * max(0.0, world.y - layer));
        float midDensity = exp2(-0.17 * max(0.0, (eye.y + world.y) * 0.5 - layer));
        float opticalDepth = max(0.0, depth - 5.0) * (nearDensity + 4.0 * midDensity + farDensity) / 6.0;
        half haze = (1.0 - exp2(-2.45 * _EurydiceLowMist.w * opticalDepth)) * _EurydiceStageSurfaceLight;
        half3 moonMist = _EurydiceLowMist.rgb * 1.45h + half3(0.006h, 0.012h, 0.023h);
        color *= lerp(half3(1,1,1), half3(.62h,.71h,.86h), _EurydiceStageSurfaceLight);
        float age = _Time.y - _EurydiceWaveOrigin.w;
        if (_EurydiceWaveTint.a > 0 && age >= 0 && age < 2.8)
        {
            float3 offset = world - _EurydiceWaveOrigin.xyz;
            float radius = length(offset.xz);
            float front = abs(radius - age * 3.45);
            half arc = saturate(.55 + .58 * sin(offset.x * 2.4 + offset.z * .85));
            half echo = exp2(-6.0 * front - 1.8 * abs(offset.y + .55));
            color += _EurydiceWaveTint.rgb * echo * arc * saturate(1-age/2.8) * 1.35h;
        }
        color = lerp(color, moonMist, haze);
    }
    return color;
}
#endif
