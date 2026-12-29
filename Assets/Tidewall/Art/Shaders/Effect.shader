// Unlit and see-through, tinted by vertex or particle colour. Used for paint, glints, spray and wakes.
Shader "Tidewall/Effect"
{
    Properties
    {
        [MainTexture] _BaseMap("Shape", 2D) = "white" {}
        _Tint("Tint", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.BlendMode)] _Src("Source", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst("Destination", Float) = 10
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test", Float) = 4
        [Toggle(_LIT)] _Lit("Lit by the sun", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend [_Src] [_Dst]
        ZWrite Off Cull Off ZTest [_ZTest] Offset -2, -2
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _LIT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Tint;
                half _Src, _Dst, _Lit, _ZTest;
            CBUFFER_END
            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = v.uv;
                o.color = v.color * _Tint;
                #if _LIT
                float3 n = TransformObjectToWorldNormal(v.normal);
                Light sun = GetMainLight();
                o.color.rgb *= SampleSH(n) * 1.1 + sun.color * (0.18 + 0.3 * saturate(dot(n, sun.direction)));
                #endif
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.color; }
            ENDHLSL
        }
    }
}
