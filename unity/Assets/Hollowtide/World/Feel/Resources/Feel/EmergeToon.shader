// The enemy crowd's look: a copy of World/WorldToon (keep the two alike) that also knows the portals.
// A gate is a vertical plane in the world. Whatever stands behind a gate's plane is not drawn. Over the
// first metres in front of it a body takes shape: it starts as torn scraps, with a violet burning edge,
// and goes from black to fully lit. It reads only the world position of each pixel, so every body in
// the crowd comes out by its own sim position, with no timer and no extra draw call. With no gate set
// it draws exactly like WorldToon. Emerge.cs fills the gates.
Shader "Hollowtide/EmergeToon"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _EmissionColor ("Glow", Color) = (0, 0, 0, 0)
        _OutlineColor ("Outline colour", Color) = (0.05, 0.04, 0.07, 1)
        _OutlineWidth ("Outline width in pixels", Float) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END
        half4 _HollowtideAmbient;
        // World's look panel (F4, 15 Nov): one global picks a "this pass alone" view; 0 is the game as it is.
        #include "../../../Resources/World/LookView.hlsl"

        #define EMERGE_MOST_GATES 4
        float _EmergeGateCount;
        float4 _EmergeGateAt[EMERGE_MOST_GATES];     // xz: the middle of the plane, w: half its width
        float4 _EmergeGateOut[EMERGE_MOST_GATES];    // xz: the way out, one metre long, w: how deep the hidden room behind it is

        static const float RevealMetres = 1.6;       // from nothing to a whole lit body
        static const float ScrapsUntil = 0.55;       // the part of that where it is still torn

        float EmergeNoise(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float2 lo = lerp(float2(frac(sin(dot(i, float3(12.9, 78.2, 37.7))) * 43758.5), frac(sin(dot(i + float3(0, 1, 0), float3(12.9, 78.2, 37.7))) * 43758.5)),
                             float2(frac(sin(dot(i + float3(1, 0, 0), float3(12.9, 78.2, 37.7))) * 43758.5), frac(sin(dot(i + float3(1, 1, 0), float3(12.9, 78.2, 37.7))) * 43758.5)), f.x);
            float2 hi = lerp(float2(frac(sin(dot(i + float3(0, 0, 1), float3(12.9, 78.2, 37.7))) * 43758.5), frac(sin(dot(i + float3(0, 1, 1), float3(12.9, 78.2, 37.7))) * 43758.5)),
                             float2(frac(sin(dot(i + float3(1, 0, 1), float3(12.9, 78.2, 37.7))) * 43758.5), frac(sin(dot(i + float3(1, 1, 1), float3(12.9, 78.2, 37.7))) * 43758.5)), f.x);
            float2 yz = lerp(lo, hi, f.z);
            return lerp(yz.x, yz.y, f.y);
        }

        // How far through the gate this point is, 0 at the plane, 1 once whole. Throws away what is
        // still hidden. A point outside every gate's room is simply whole.
        float EmergeReveal(float3 world)
        {
            float reveal = 1.0;
            for (int g = 0; g < (int)_EmergeGateCount; g++)
            {
                float2 from = world.xz - _EmergeGateAt[g].xz;
                float2 way = _EmergeGateOut[g].xz;
                float front = dot(from, way);
                float side = abs(dot(from, float2(way.y, -way.x)));
                if (side > _EmergeGateAt[g].w || front > RevealMetres || front < -_EmergeGateOut[g].w) continue;
                clip(front);
                reveal = min(reveal, front / RevealMetres);
            }
            if (reveal < ScrapsUntil) clip(reveal / ScrapsUntil - EmergeNoise(world * 5.0) * 0.9 - 0.05);
            return reveal;
        }
        ENDHLSL

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../../Resources/World/LookViewColour.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float reveal = EmergeReveal(i.positionWS);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 nrm = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS + nrm * 0.05));
                float facing = dot(nrm, sun.direction);
                float lit = step(0.05, facing) * step(0.5, sun.shadowAttenuation);
                half4 look; if (LookViewColour(i.positionWS, nrm, tex.rgb, sun.shadowAttenuation, i.positionCS, look)) return look;
                half3 extra = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    float d = saturate(dot(nrm, l.direction)) * l.distanceAttenuation;
                    extra += l.color * (step(0.02, d) * 0.5 + step(0.15, d) * 0.5);
                LIGHT_LOOP_END
                #endif
                half3 colour = tex.rgb * (_HollowtideAmbient.rgb + sun.color * lit + extra) + _EmissionColor.rgb;
                if (reveal < 1.0)
                {
                    // Black at the plane to lit, and a violet burn along the torn edge.
                    colour *= smoothstep(0.2, 1.0, reveal);
                    colour += half3(0.75, 0.25, 1.2) * (1.0 - smoothstep(0.0, ScrapsUntil, reveal));
                }
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                float4 clip = TransformObjectToHClip(i.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
                float2 dir = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
                float len = length(dir);
                if (len > 0.00001 && _OutlineWidth > 0)
                    clip.xy += (dir / len) * _OutlineWidth * 2.0 / _ScreenParams.xy * clip.w;
                o.positionCS = clip;
                return o;
            }

            half4 frag (Varyings i) : SV_Target { EmergeReveal(i.positionWS); if (LookOutlineHidden()) discard; return _OutlineColor; }
            ENDHLSL
        }

        // Its own shadow pass, not WorldToon's borrowed one: a hidden body must not throw a shadow.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                float4 clip = TransformWorldToHClip(ApplyShadowBias(o.positionWS, TransformObjectToWorldNormal(i.normalOS), _LightDirection));
                #if UNITY_REVERSED_Z
                clip.z = min(clip.z, clip.w * UNITY_NEAR_CLIP_VALUE);
                #else
                clip.z = max(clip.z, clip.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = clip;
                return o;
            }

            half4 frag (Varyings i) : SV_Target { EmergeReveal(i.positionWS); return 0; }
            ENDHLSL
        }
    }
}
