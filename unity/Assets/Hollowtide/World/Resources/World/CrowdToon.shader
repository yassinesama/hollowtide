// The enemy crowd drawn one call per kind (14 Nov, batching step 4): feel's EmergeToon (the portals' emerging bodies, keep the
// two alike), each body's pose read from its kind's pose texture (CrowdVat.hlsl) and its hit, burn or frost colour given per body.
// _TintMe is 1 on a kind's body and 0 on its extra parts (the glowing eyes), which never took the hit colour.
Shader "Hollowtide/CrowdToon"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _EmissionColor ("Glow", Color) = (0, 0, 0, 0)
        _OutlineColor ("Outline colour", Color) = (0.05, 0.04, 0.07, 1)
        _OutlineWidth ("Outline width in pixels", Float) = 4
        _TintMe ("Takes the per body colour", Float) = 1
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
            float _TintMe;
        CBUFFER_END
        half4 _HollowtideAmbient;
        #include "CrowdVat.hlsl"
        #include "LookView.hlsl"

        #define EMERGE_MOST_GATES 4
        float _EmergeGateCount;
        float4 _EmergeGateAt[EMERGE_MOST_GATES];
        float4 _EmergeGateOut[EMERGE_MOST_GATES];

        static const float RevealMetres = 1.6;
        static const float ScrapsUntil = 0.55;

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
            #include "LookViewColour.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; uint vid : SV_VertexID; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; half4 tint : TEXCOORD3; float form : TEXCOORD4; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                float3 pos = i.positionOS.xyz, nrm = i.normalOS;
                CrowdVatPose(i.vid, pos, nrm);
                o.positionWS = TransformObjectToWorld(pos);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(nrm);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.tint = lerp(half4(1, 1, 1, 1), CrowdVatTint(), (half)_TintMe);
                o.form = CrowdVatForm();
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float reveal = EmergeReveal(i.positionWS);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor * i.tint;
                float3 nrm = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS + nrm * 0.05));
                float facing = dot(nrm, sun.direction);
                float lit = step(0.05, facing) * step(0.5, sun.shadowAttenuation);
                half4 look;
                if (LookViewColour(i.positionWS, nrm, tex.rgb, sun.shadowAttenuation, i.positionCS, look)) return look;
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
                // 16 Nov, the forms. The eyes (the parts with _TintMe 0) glow ice blue at night and under a full moon, blood red on a
                // blood moon; a blood moon body gets a red rim, a full moon one a faint blue rim, so a blood moon reads at a glance.
                int form = (int)(i.form + 0.5);
                if (form > 0)
                {
                    half3 eye = form == 3 ? half3(2.2, 0.15, 0.1) : half3(0.35, 0.8, 1.8);
                    if (_TintMe < 0.5) colour = lerp(colour, eye, form == 1 ? 0.6 : 0.9);
                    else
                    {
                        // A kind baked as one material (the runner and the stand-ins) has no eye part: its eye sockets are the
                        // near-black texels of its picture, lit the same way (16 Nov, design: "eyes that really glow").
                        half3 raw = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                        if (dot(raw, half3(0.299, 0.587, 0.114)) < 0.07) colour = lerp(colour, eye, form == 1 ? 0.7 : 0.95);
                        float3 toEye = normalize(GetCameraPositionWS() - i.positionWS);
                        float rim = pow(saturate(1.0 - dot(nrm, toEye)), 2.5);
                        // From above (his play height) the rim is thin, so the tops and shoulders (the faces turned up) take the
                        // colour too: a red mantle on a blood moon, a pale blue one on a full moon.
                        float up = saturate(nrm.y);
                        if (form == 3) colour = lerp(colour, half3(1.0, 0.12, 0.08), up * 0.45) + half3(1.4, 0.08, 0.05) * rim;
                        else if (form == 2) colour = lerp(colour, half3(0.55, 0.75, 1.0), up * 0.25) + half3(0.2, 0.45, 0.9) * rim * 0.5;
                    }
                }
                if (reveal < 1.0)
                {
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; uint vid : SV_VertexID; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                float3 pos = i.positionOS.xyz, nrm = i.normalOS;
                CrowdVatPose(i.vid, pos, nrm);
                o.positionWS = TransformObjectToWorld(pos);
                float4 clip = TransformObjectToHClip(pos);
                float3 normalWS = TransformObjectToWorldNormal(nrm);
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; uint vid : SV_VertexID; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                float3 pos = i.positionOS.xyz, nrm = i.normalOS;
                CrowdVatPose(i.vid, pos, nrm);
                o.positionWS = TransformObjectToWorld(pos);
                float4 clip = TransformWorldToHClip(ApplyShadowBias(o.positionWS, TransformObjectToWorldNormal(nrm), _LightDirection));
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
