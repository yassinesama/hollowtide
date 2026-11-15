// The look panel's colour views (see LookView.hlsl); include after Lighting.hlsl.
#ifndef HOLLOWTIDE_LOOKVIEW_COLOUR
#define HOLLOWTIDE_LOOKVIEW_COLOUR
#include "LookView.hlsl"
// True when a view replaces the pixel; c is then what to draw.
bool LookViewColour(float3 positionWS, float3 normalWS, half3 albedo, half shadowAtten, float4 positionCS, out half4 c)
{
    c = half4(0, 0, 0, 1);
    int v = LookViewNow();
    if (v == 0) return false;
    float d = length(positionWS - _WorldSpaceCameraPos);
    if (v == 1) { half g = 1.0 - saturate((d - 15.0) / 75.0); c = half4(g, g, g, 1); }
    else if (v == 7) { half g = 1.0 - saturate((d - 75.0) / 50.0); c = half4(g, g, g, 1); }
    else if (v == 2) c = half4(normalWS * 0.5 + 0.5, 1);
    else if (v == 3) c = shadowAtten > 0.5 ? half4(1, 1, 1, 1) : half4(0, 0, 0, 1);
    else if (v == 4) c = half4(albedo, 1);
    else if (v == 5) c = half4(0.9, 0.9, 0.9, 1);
    else if (v == 6) { half ao = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(positionCS)); c = half4(ao, ao, ao, 1); }
    return true;
}
#endif
