Shader "Tidewall/Ocean"
{
    Properties { _Waves("Wave normals", 2D) = "bump" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "TidewallSky.hlsl"
            TEXTURE2D(_Waves); SAMPLER(sampler_Waves);
            float4 _TwPier; // half width, far edge

            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float fog : TEXCOORD1; };
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(vertex.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
            float2 Wave(float2 uv) { return SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uv).rg * 2.0 - 1.0; }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.world.xz;
                float3 toEye = _WorldSpaceCameraPos - i.world;
                float dist = length(toEye);
                float3 view = toEye / dist;

                float2 n = Wave(p * 0.021 + t * float2(0.012, 0.007)) * 0.55
                         + Wave(p.yx * 0.057 + t * float2(-0.017, 0.013)) * 0.45
                         + Wave(p * 0.171 + t * float2(0.021, -0.034)) * 0.35 / (1.0 + dist * 0.02);
                float2 swell = Wave(p * 0.0031 + t * float2(0.002, 0.0035));
                n = (n + swell * 0.4) * lerp(1.0, 0.16, smoothstep(10.0, 700.0, dist));
                float3 normal = normalize(float3(n.x * 0.62, 1.0, n.y * 0.62));

                float3 bounce = reflect(-view, normal);
                bounce.y = abs(bounce.y) + 0.02;
                float3 sky = TwSkyBase(normalize(bounce));
                sky = sky / (1.0 + dot(sky, 0.333) * 0.55) * 0.8;
                float fresnel = 0.03 + 0.97 * pow(1.0 - saturate(dot(normal, view)), 4.6) * 0.86;

                float3 deep = lerp(float3(0.010, 0.075, 0.095), float3(0.018, 0.035, 0.070), _TwDusk);
                float3 scatter = lerp(float3(0.03, 0.17, 0.17), float3(0.10, 0.07, 0.09), _TwDusk) * saturate(n.x + n.y + 0.45) * 0.8;
                float3 c = lerp(deep + scatter, sky, saturate(fresnel));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 h = normalize(view + _TwSunDirection);
                float glitter = pow(saturate(dot(normal, h)), 420.0) * 5.0 + pow(saturate(dot(normal, h)), 60.0) * 0.18;
                c += sun.color * glitter * sun.shadowAttenuation;

                // Foam where the water meets the pier's pilings, and on the odd crest.
                float2 edge = max(float2(abs(p.x) - _TwPier.x, _TwPier.y - p.y), 0.0);
                float shore = 1.0 - smoothstep(0.0, 2.4, length(edge) + n.x * 1.6 + sin(t * 1.4 + p.x * 0.7) * 0.25);
                float foam = shore * smoothstep(0.05, 0.5, n.y + n.x * 0.6 + 0.2);
                foam += smoothstep(0.62, 0.95, n.x * 0.8 + swell.y * 0.7) * 0.25 * (1.0 - smoothstep(30.0, 160.0, dist));
                c = lerp(c, sun.color * 0.35 + float3(0.12, 0.16, 0.2), clamp(foam, 0.0, 0.75));
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
