Shader "Tidewall/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TidewallSky.hlsl"

            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex.xyz);
                o.direction = vertex.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.direction);
                float3 c = TwSkyClouds(dir, TwSkyBase(dir), _Time.y);
                float disc = smoothstep(0.99955, 0.9998, dot(dir, _TwSunDirection));
                return half4(c + lerp(float3(9.0, 6.4, 3.6), float3(8.0, 3.4, 1.2), _TwDusk) * disc, 1);
            }
            ENDHLSL
        }
    }
}
