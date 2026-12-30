#ifndef TIDEWALL_SHADOW_INCLUDED
#define TIDEWALL_SHADOW_INCLUDED

// Include this before Lighting.hlsl. It swaps Unity's sun shadow filter for one that gives the same soft edge without
// arrays. In browsers Unity's version took about three quarters of the whole frame, at every quality setting.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#define MainLightShadow UnityMainLightShadow
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#undef MainLightShadow

float TwLit(float2 uv, float z) { return SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(uv, z)); }

// Four samples along one row of the shadow map.
float TwRow(float4 u, float4 weight, float v, float z)
{
    return dot(weight, float4(TwLit(float2(u.x, v), z), TwLit(float2(u.y, v), z), TwLit(float2(u.z, v), z), TwLit(float2(u.w, v), z)));
}

// A 7x7 tent from 16 filtered samples: the same weights and places as Unity's high quality.
float TwSoft(float3 at)
{
    float4 size = _MainLightShadowmapSize; // x, y: one texel; z, w: texels a side
    float2 centre = at.xy * size.zw, middle = floor(centre + 0.5), off = centre - middle;
    float4 ua, ub, va, vb;
    SampleShadow_GetTexelWeights_Tent_7x7(off.x, ua, ub);
    SampleShadow_GetTexelWeights_Tent_7x7(off.y, va, vb);
    float4 wu = float4(ua.xz, ub.xz) + float4(ua.yw, ub.yw), wv = float4(va.xz, vb.xz) + float4(va.yw, vb.yw);
    float4 u = (float4(ua.yw, ub.yw) / wu + float4(-3.5, -1.5, 0.5, 2.5) + middle.x) * size.x;
    float4 v = (float4(va.yw, vb.yw) / wv + float4(-3.5, -1.5, 0.5, 2.5) + middle.y) * size.y;
    return dot(wv, float4(TwRow(u, wu, v.x, at.z), TwRow(u, wu, v.y, at.z), TwRow(u, wu, v.z, at.z), TwRow(u, wu, v.w, at.z)));
}

// Four samples in all, for slower computers.
float TwSoftish(float3 at)
{
    float2 d = _MainLightShadowmapSize.xy * 1.1;
    return 0.25 * (TwLit(at.xy + float2(-d.x, -d.y), at.z) + TwLit(at.xy + float2(d.x, -d.y), at.z) + TwLit(at.xy + float2(-d.x, d.y), at.z) + TwLit(at.xy + d, at.z));
}

half MainLightShadow(float4 shadowCoord, float3 positionWS, half4 shadowMask, half4 occlusionProbeChannels)
{
    #if !defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    return 1;
    #else
    half4 params = GetMainLightShadowParams();
    float lit;
    #if defined(_SHADOWS_SOFT)
    UNITY_BRANCH if (params.y > 2.5) lit = TwSoft(shadowCoord.xyz); else lit = TwSoftish(shadowCoord.xyz);
    #else
    lit = TwLit(shadowCoord.xy, shadowCoord.z);
    #endif
    lit = shadowCoord.z <= 0.0 || shadowCoord.z >= 1.0 ? 1.0 : lerp(1.0, lit, params.x);
    return lerp(lit, 1.0, GetMainLightShadowFade(positionWS));
    #endif
}
#endif
