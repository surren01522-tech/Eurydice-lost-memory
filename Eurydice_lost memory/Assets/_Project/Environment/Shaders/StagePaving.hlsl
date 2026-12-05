#ifndef EURYDICE_STAGE_PAVING_INCLUDED
#define EURYDICE_STAGE_PAVING_INCLUDED
TEXTURE2D(_EurydicePavingMask);
SAMPLER(sampler_EurydicePavingMask);
float4 _EurydicePavingUV;

void ClipVegetationOnPaving(float2 worldXZ)
{
    if (_EurydicePavingUV.x <= 0.0) return;
    float2 uv = worldXZ * _EurydicePavingUV.xy + _EurydicePavingUV.zw;
    if (all(uv >= 0.0) && all(uv <= 1.0))
        clip(0.5h - SAMPLE_TEXTURE2D(_EurydicePavingMask, sampler_EurydicePavingMask, uv).r);
}
#endif
