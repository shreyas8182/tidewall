Shader "Tidewall/Wake"
{
    Properties { _Strength("Strength", Float) = 0.7 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off Offset -2, -2
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TidewallSky.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex.xyz);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y, back = 1.0 - i.uv.x, y = abs(i.uv.y - 0.5) * 2.0;
                float arms = smoothstep(0.16, 0.0, abs(y - (0.12 + back * 0.8))) * (1.0 - back);
                float churn = smoothstep(0.3 + back * 0.15, 0.0, y) * pow(saturate(1.0 - back), 1.6);
                float n = TwNoise(float2(i.uv.x * 26.0 + t * 3.0, i.uv.y * 13.0)) * 0.6 + TwNoise(float2(i.uv.x * 60.0 + t * 6.0, i.uv.y * 34.0)) * 0.4;
                float a = (arms * 0.9 + churn * 1.3) * smoothstep(0.28, 0.72, n + churn * 0.3) * smoothstep(0.0, 0.03, back);
                return half4(lerp(float3(0.85, 0.77, 0.68), float3(0.70, 0.48, 0.44), _TwDusk), clamp(a * _Strength, 0.0, 0.9));
            }
            ENDHLSL
        }
    }
}
