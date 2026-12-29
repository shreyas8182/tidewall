// Standard PBR with vertex colours, and Poly Haven's packed map (occlusion, roughness, metal).
Shader "Tidewall/Lit"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour", 2D) = "white" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _ArmMap("Occlusion, roughness, metal", 2D) = "white" {}
        _BumpScale("Normal strength", Float) = 1
        _Roughness("Roughness", Range(0, 1)) = 1
        _Metallic("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        float4 _TwFill; // set by SkyLight.cs
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_ArmMap); SAMPLER(sampler_ArmMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _EmissionColor;
            half _BumpScale, _Roughness, _Metallic, _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 tangent : TEXCOORD2;
                float3 color : TEXCOORD3; float2 uv : TEXCOORD4; float fog : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tangent = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w * GetOddNegativeScale());
                o.color = v.color.rgb;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 arm = SAMPLE_TEXTURE2D(_ArmMap, sampler_ArmMap, i.uv).rgb;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 n = normalize(i.normal) * (front ? 1 : -1);
                float3 b = i.tangent.w * cross(n, i.tangent.xyz);

                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.normalWS = normalize(mul(bump, float3x3(i.tangent.xyz, b, n)));
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                input.bakedGI = SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                input.shadowMask = 1;

                SurfaceData s = (SurfaceData)0;
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.color;
                s.occlusion = arm.r;
                s.smoothness = 1 - arm.g * _Roughness;
                s.metallic = arm.b * _Metallic;
                s.normalTS = bump;
                // Soft cool light from behind the player, so rivals read clearly against the low sun.
                float fill = saturate(dot(input.normalWS, normalize(float3(-0.35, 0.45, -0.82))) * 0.75 + 0.25);
                s.emission = _EmissionColor.rgb + s.albedo * (1 - s.metallic * 0.6) * _TwFill.rgb * fill * s.occlusion;
                s.alpha = 1;

                half4 c = UniversalFragmentPBR(input, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(float4 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(position.xyz);
                float4 clip = TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(normal), _LightDirection));
                return ApplyShadowClamping(clip);
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position.xyz); }
            half4 Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.normal = TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normal), 0); }
            ENDHLSL
        }
    }
}
