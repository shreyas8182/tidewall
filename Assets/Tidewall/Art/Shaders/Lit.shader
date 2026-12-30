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
        _Camo("Camouflage", Range(0, 1)) = 0
        _Wet("Standing water", Range(0, 1)) = 0
        _Grime("Dirt and rain streaks", Range(0, 1)) = 0
        _Fade("Sun bleaching", Range(0, 1)) = 0
        _Relief("Distant hill", Range(0, 1)) = 0
        _Glass("Goggle glass", Range(0, 1)) = 0
        _Team("Uniform dye (alpha: on)", Color) = (1, 1, 1, 0)
        _Band("Armband (alpha: on)", Color) = (1, 1, 1, 0)
        _Shoulder("Shoulder joint", Vector) = (0.18, 1.43, 0, 0)
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "TidewallShadow.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "TidewallSky.hlsl"
        float4 _TwFill; // set by SkyLight.cs
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_ArmMap); SAMPLER(sampler_ArmMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _EmissionColor, _Team, _Band;
            float4 _Shoulder;
            half _BumpScale, _Roughness, _Metallic, _Cull, _Camo, _Wet, _Grime, _Fade, _Relief, _Glass;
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

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float4 color : COLOR; float2 uv : TEXCOORD0; float3 rest : TEXCOORD1; };
            struct Varyings
            {
                float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 tangent : TEXCOORD2;
                float3 color : TEXCOORD3; float2 uv : TEXCOORD4; float fog : TEXCOORD5; float3 rest : TEXCOORD6;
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
                o.rest = _Camo > 0.5 || _Band.a > 0.5 ? v.rest : v.position.xyz;
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 arm = SAMPLE_TEXTURE2D(_ArmMap, sampler_ArmMap, i.uv).rgb;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 n = normalize(i.normal) * (front ? 1 : -1);
                float3 b = i.tangent.w * cross(n, i.tangent.xyz);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.color;
                half rough = arm.g * _Roughness;
                // Uniforms are grey-green; skin and boots are not, so dye only what has little colour of its own.
                half high = max(albedo.r, max(albedo.g, albedo.b)), low = min(albedo.r, min(albedo.g, albedo.b));
                half dyed = (1.0 - smoothstep(0.35, 0.55, (high - low) / max(high, 0.02))) * _Team.a;
                dyed = max(dyed, step(0.2, _Glass)); // the frame uses 0.3: dyed, but no mirror
                albedo = lerp(albedo, dot(albedo, half3(0.3, 0.5, 0.2)) * _Team.rgb * 1.15, dyed);
                // A strip of coloured tape round each upper arm, so the sides are easy to tell apart.
                float2 arm2 = float2(abs(i.rest.x), i.rest.y) - _Shoulder.xy;
                float down = dot(arm2, float2(0.5, -0.866)), off = dot(arm2, float2(0.866, 0.5));
                half tape = step(0.085, down) * step(down, 0.145) * step(-0.078, off) * _Band.a;
                albedo = lerp(albedo, _Band.rgb * (0.35 + 1.1 * high), tape);
                // Printed on the cloth, so it follows the resting body and not the pose.
                UNITY_BRANCH if (_Camo > 0.01)
                {
                float2 cloth = i.rest.xy * 12.0 + i.rest.z * float2(7.0, 4.0);
                float blobs = TwNoise(cloth) * 0.60 + TwNoise(cloth * 2.3 + 4.7) * 0.32 + TwNoise(cloth * 9.0) * 0.08;
                float soft = fwidth(blobs) + 0.012;
                float3 step3 = smoothstep(float3(0.36, 0.47, 0.60) - soft, float3(0.36, 0.47, 0.60) + soft, blobs);
                half3 pattern = albedo * (0.4 + dot(step3, float3(0.3, 0.3, 0.4))) + 0.008 + half3(0.026, 0.028, 0.016) * step3.y + half3(0.051, 0.038, 0.024) * step3.z;
                pattern = lerp(pattern, dot(pattern, half3(0.3, 0.5, 0.2)), 0.5);
                pattern *= rcp(1.0 + 3.0 * dot(pattern, half3(0.3, 0.5, 0.2))) * (0.62 + 0.22 * TwNoise(i.rest.xy * 5.0 + i.rest.z * 3.0));
                albedo = lerp(albedo, pattern, _Camo);
                // Folds in the cloth, from the slope of a height drawn on the resting body.
                float folds = (TwNoiseExact(float2(i.rest.x * 13.0 + i.rest.z * 11.0, i.rest.y * 30.0 + TwNoiseExact(cloth) * 2.0)) + 0.5 * TwNoiseExact(float2(i.rest.x * 31.0 - i.rest.z * 23.0, i.rest.y * 47.0))) * 0.0075 * _Camo;
                float3 px = ddx(i.world), py = ddy(i.world), r1 = cross(py, n), r2 = cross(n, px);
                float area = dot(px, r1);
                float3 folded = abs(area) * n - sign(area) * (ddx(folds) * r1 + ddy(folds) * r2);
                n = _Camo > 0.5 ? normalize(folded + n * 1e-9) : n;
                }
                // Weather: blotches of dirt, and streaks running down the sides.
                albedo = lerp(albedo, dot(albedo, half3(0.3, 0.55, 0.15)) * half3(1.14, 0.98, 0.80), _Fade) * (1.0 - 0.25 * _Fade);
                float dirt = 0;
                UNITY_BRANCH if (_Grime > 0.01)
                {
                float blotch = TwNoise(i.rest.xz * 0.9 + i.rest.y * 0.7) * 0.6 + TwNoise(i.rest.xz * 3.7 + i.rest.y * 3.1) * 0.4;
                float streak = TwNoise(float2((i.rest.x + i.rest.z) * 6.0, i.rest.y * 0.8)) * 0.6 + TwNoise(float2((i.rest.x + i.rest.z) * 17.0, i.rest.y * 1.6)) * 0.4;
                dirt = saturate(smoothstep(0.42, 0.75, blotch) * 0.6 + smoothstep(0.50, 0.80, streak) * (1.0 - abs(n.y)) * 0.8) * _Grime;
                albedo = lerp(albedo, albedo * half3(0.40, 0.31, 0.23) + half3(0.012, 0.008, 0.005), dirt * 0.8);
                rough = lerp(rough, 0.9, dirt * 0.7);
                }
                // Puddles: darker, smoother and flat, so they mirror the sky.
                UNITY_BRANCH if (_Wet > 0.01)
                {
                float pool = smoothstep(0.50, 0.60, TwNoise(i.world.xz * 0.55) * 0.7 + TwNoise(i.world.xz * 1.9 + 3.0) * 0.3) * step(0.9, n.y) * _Wet;
                albedo *= lerp(1.0 - 0.28 * _Wet, 0.42, pool);
                rough = lerp(rough * (1.0 - 0.25 * _Wet), 0.07, pool);
                bump = normalize(lerp(bump, half3(0, 0, 1), pool * 0.93));
                }

                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.normalWS = normalize(mul(bump, float3x3(i.tangent.xyz, b, n)));
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                input.bakedGI = SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                input.shadowMask = 1;

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.occlusion = arm.r;
                s.smoothness = 1 - rough;
                s.metallic = arm.b * _Metallic * (1.0 - dirt * 0.8);
                s.normalTS = bump;
                // Soft cool light from behind the player, so rivals read clearly against the low sun.
                float fill = saturate(dot(input.normalWS, normalize(float3(-0.35, 0.45, -0.82))) * 0.75 + 0.25);
                half contact = GetScreenSpaceAmbientOcclusion(input.normalizedScreenSpaceUV).indirectAmbientOcclusion;
                s.emission = _EmissionColor.rgb + s.albedo * (1 - s.metallic * 0.6) * _TwFill.rgb * fill * s.occlusion * contact;
                s.alpha = 1;

                half4 c = UniversalFragmentPBR(input, s);
                if (_Glass > 0.5)
                {
                    // Goggle glass: a curved mirror of the sky above and the dark deck below. _Shoulder holds its middle and size.
                    float2 bend = (i.rest.xy - _Shoulder.xy) * _Shoulder.zw;
                    float3 side = normalize(cross(float3(0, 1, 0), n));
                    float3 seen = reflect(-input.viewDirectionWS, normalize(n + float3(0, 0.55, 0) * bend.y + side * bend.x * 0.6));
                    float3 mirror = seen.y > 0 ? TwSkyBase(seen) : float3(0.05, 0.038, 0.030);
                    mirror = lerp(float3(0.05, 0.038, 0.030), mirror, smoothstep(-0.04, 0.05, seen.y));
                    float edge = pow(1.0 - saturate(dot(n, input.viewDirectionWS)), 3.0);
                    c.rgb = c.rgb * 0.35 + mirror * lerp(_Team.rgb * 1.3, 1.0, 0.12 + 0.5 * edge) + _EmissionColor.rgb;
                }
                c.rgb = MixFog(c.rgb, i.fog);
                if (_Relief > 0)
                {
                    // Hills kilometres away: ridges and gullies seen through haze that thickens towards the water.
                    float2 hill = float2(i.world.x + i.world.z * 0.4, i.world.y);
                    float ridge = TwFbm(float2(hill.x * 0.022 + hill.y * 0.030, hill.y * 0.045 - hill.x * 0.006));
                    float3 ground = unity_FogColor.rgb * lerp(0.42, 0.95, smoothstep(0.30, 0.66, ridge));
                    float3 away = normalize(i.world - GetCameraPositionWS());
                    c.rgb = lerp(ground, TwSkyBase(away), saturate(0.18 + 0.55 * exp(-max(0, i.world.y) / 22.0)));
                }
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
