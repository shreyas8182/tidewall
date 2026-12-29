// A tall column of drifting smoke on an upright card, far out at sea.
Shader "Tidewall/Smoke"
{
    Properties { _Color("Colour", Color) = (0.05, 0.045, 0.045, 0.9) _Seed("Seed", Float) = 0 _Lean("Lean", Float) = 0.3 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TidewallSky.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Seed, _Lean;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float h = i.uv.y, t = _Time.y;
                // Widens and leans with height, as if the wind is stronger up there.
                float centre = 0.22 + _Lean * h * h + (TwNoise(float2(h * 3.0 - t * 0.05, _Seed)) - 0.5) * 0.12 * h;
                float width = 0.035 + h * 0.20;
                float x = (i.uv.x - centre) / width;
                float2 p = float2(x * 1.3 + _Seed, h * 9.0 - t * 0.11);
                float n = TwFbm(p + TwNoise(p * 0.7) * 1.2);
                float body = 1.0 - smoothstep(0.25, 1.0, abs(x) + (0.5 - n) * 1.5);
                float alpha = body * smoothstep(0.0, 0.03, h) * (1.0 - smoothstep(0.35, 0.95, h)) * _Color.a;
                // Lit on the side that faces the sun.
                float3 glow = lerp(float3(0.42, 0.24, 0.12), float3(0.5, 0.15, 0.06), _TwDusk) * saturate(0.5 + x * 0.6) * n;
                return half4(_Color.rgb * (0.6 + n) + glow * 0.75, alpha);
            }
            ENDHLSL
        }
    }
}
