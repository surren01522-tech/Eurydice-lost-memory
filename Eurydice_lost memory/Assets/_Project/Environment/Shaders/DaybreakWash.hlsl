#ifndef EURYDICE_DAYBREAK_WASH_INCLUDED
#define EURYDICE_DAYBREAK_WASH_INCLUDED
// Project the same broad moving cloud shapes onto the ground and the props it supports.
half3 DaybreakWash(half3 color, float3 world, half sunFacing, half strength)
{
    if (strength <= 0.0h) return color;
    float2 p = world.xz + world.y * float2(.62,-.52);
    p += float2(_Time.y*.065, _Time.y*.019);
    float cloud = sin(dot(p,float2(.19,.091)) + .92*sin(dot(p,float2(-.08,.14))))
                + .69*sin(dot(p,float2(-.094,.22))+.8);
    half clearSky = smoothstep(-.64, .75, cloud);
    half light = saturate(sunFacing)*(.16h + .84h*clearSky);
    half3 shade = color * half3(.70h,.84h,1.08h) + half3(.005h,.011h,.024h);
    half3 sun = color * half3(1.11h,1.056h,.95h) + half3(.026h,.014h,.002h);
    return lerp(color,lerp(shade,sun,light),strength);
}
#endif

