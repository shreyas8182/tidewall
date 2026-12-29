#ifndef TIDEWALL_SKY_INCLUDED
#define TIDEWALL_SKY_INCLUDED

// Set once per frame by SkyLight.cs. The sky and the water reflections share these.
float3 _TwSunDirection;
float _TwDusk;

float TwHash(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 43758.5453); }

float TwNoise(float2 p)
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

    float3 zenith = lerp(float3(0.10, 0.20, 0.42), float3(0.09, 0.10, 0.27), _TwDusk);
    float3 mid = lerp(float3(0.42, 0.50, 0.62), float3(0.48, 0.30, 0.42), _TwDusk);
    float3 low = lerp(lerp(float3(0.62, 0.52, 0.50), float3(0.46, 0.27, 0.36), _TwDusk),
                      lerp(float3(1.30, 0.78, 0.40), float3(1.45, 0.52, 0.20), _TwDusk), pow(side, 2.5));
    float3 c = lerp(low, mid, smoothstep(0.0, 0.24, up));
    c = lerp(c, zenith, smoothstep(0.10, 0.75, up));

    float3 warm = lerp(float3(1.0, 0.62, 0.28), float3(1.0, 0.36, 0.12), _TwDusk);
    c += warm * (pow(towards, 6.0) * 0.20 + pow(towards, 40.0) * 0.32 + pow(towards, 400.0) * 1.1);
    return c;
}

float3 TwSkyClouds(float3 dir, float3 c, float time)
{
    float up = abs(dir.y);
    float2 p = dir.xz / (up + 0.12) * 0.95 + time * float2(0.004, 0.002);
    float n = TwFbm(p * float2(1.0, 2.1));
    float cover = smoothstep(0.50, 0.74, n) * smoothstep(0.03, 0.16, up) * 0.75;
    float lit = saturate((n - TwFbm((p + normalize(_TwSunDirection.xz) * 0.09) * float2(1.0, 2.1))) * 3.5 + 0.5);
    float towards = pow(saturate(dot(dir, _TwSunDirection)), 3.0);
    float3 shade = lerp(float3(0.50, 0.44, 0.50), float3(0.36, 0.22, 0.34), _TwDusk);
    float3 glow = lerp(float3(1.15, 0.84, 0.62), float3(1.35, 0.52, 0.30), _TwDusk) * (0.85 + towards * 0.9);
    return lerp(c, lerp(shade, glow, lit), cover);
}
#endif
