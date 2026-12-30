#ifndef TIDEWALL_SKY_INCLUDED
#define TIDEWALL_SKY_INCLUDED

// Set once per frame by SkyLight.cs. The sky and the water reflections share these.
float3 _TwSunDirection;
float _TwDusk;

TEXTURE2D(_TwNoiseMap); SAMPLER(sampler_TwNoiseMap); // 256 random values a side, made by SkyLight.cs

float TwHash(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 43758.5453); }

// Smooth noise from one texture read. Working it out by hand cost sixty sines a pixel in the sky alone.
float TwNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return SAMPLE_TEXTURE2D_LOD(_TwNoiseMap, sampler_TwNoiseMap, (i + f + 0.5) / 256.0, 0).r;
}

// The slow way, for heights whose slope is used: a texture read is too coarse to take the slope of.
float TwNoiseExact(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(TwHash(i), TwHash(i + float2(1, 0)), f.x), lerp(TwHash(i + float2(0, 1)), TwHash(i + 1.0), f.x), f.y);
}

float TwFbm(float2 p)
{
    float sum = 0.0, amp = 0.5;
    for (int i = 0; i < 5; i++) { sum += TwNoise(p) * amp; p = p * 2.03 + 17.1; amp *= 0.5; }
    return sum;
}

// Clear sky with a warm horizon and a glow round the sun. Mirrored below the horizon.
float3 TwSkyBase(float3 dir)
{
    float up = abs(dir.y);
    float towards = saturate(dot(dir, _TwSunDirection));
    float side = dot(normalize(dir.xz + 1e-5), normalize(_TwSunDirection.xz)) * 0.5 + 0.5;

    float3 zenith = lerp(float3(0.07, 0.13, 0.25), float3(0.06, 0.06, 0.16), _TwDusk);
    float3 mid = lerp(float3(0.19, 0.24, 0.32), float3(0.23, 0.14, 0.21), _TwDusk);
    float3 low = lerp(lerp(float3(0.46, 0.38, 0.35), float3(0.36, 0.20, 0.25), _TwDusk),
                      lerp(float3(1.25, 0.70, 0.32), float3(1.40, 0.44, 0.14), _TwDusk), pow(side, 2.5));
    float3 c = lerp(low, mid, smoothstep(0.0, 0.24, up));
    c = lerp(c, zenith, smoothstep(0.10, 0.75, up));

    float3 warm = lerp(float3(1.0, 0.62, 0.28), float3(1.0, 0.36, 0.12), _TwDusk);
    c += warm * (pow(towards, 6.0) * 0.20 + pow(towards, 40.0) * 0.32 + pow(towards, 400.0) * 1.1);
    return c;
}

float3 TwSkyClouds(float3 dir, float3 c, float time, out float cover)
{
    float up = abs(dir.y);
    float2 p = dir.xz / (up + 0.15) * 1.15 + time * float2(0.004, 0.002);
    p += (float2(TwNoise(p * 1.1 + 3.0), TwNoise(p * 1.1 + 8.3)) - 0.5) * 0.30;
    float n = TwFbm(p * float2(1.0, 1.5)) + (TwNoise(p * 7.0) + 0.6 * TwNoise(p * 15.0) - 0.8) * 0.10; // torn edges
    // Heavy, torn cloud with thin gaps. The sun stays in a clearer band near the horizon.
    cover = smoothstep(0.30, 0.55, n + TwNoise(p * 0.45 + 9.0) * 0.22 - 0.05) * smoothstep(0.05, 0.24, up) * 0.94;
    float lit = saturate((n - TwFbm((p + normalize(_TwSunDirection.xz) * 0.09) * float2(1.0, 1.5))) * 3.5 + 0.5);
    float towards = pow(saturate(dot(dir, _TwSunDirection)), 3.0);
    float3 shade = lerp(float3(0.080, 0.082, 0.100), float3(0.070, 0.045, 0.070), _TwDusk);
    float3 glow = lerp(float3(0.56, 0.38, 0.25), float3(0.78, 0.25, 0.12), _TwDusk) * (0.34 + towards * 2.0);
    return lerp(c, lerp(shade, glow, lit), cover);
}
#endif
