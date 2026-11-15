// The enemies' road (World/Core/EnemyRoad.cs): bare earth laid over the ground, lit the way WorldToon
// lights the ground so it follows day, night, shadows and lamps. The mesh's vertex alpha makes the soft
// edge, its vertex colour a darker shade. See through, drawn after everything solid (so buildings and belts stand on it) and before the
// ground marks and the fog.
Shader "Hollowtide/WorldRoad"
{
    Properties
    {
        _BaseColor ("Earth", Color) = (0.31, 0.24, 0.14, 0.8)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Name "Road"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LookViewColour.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            half4 _HollowtideAmbient;

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 color : TEXCOORD1; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = i.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 up = float3(0, 1, 0);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS + up * 0.05));
                float lit = step(0.05, dot(up, sun.direction)) * step(0.5, sun.shadowAttenuation);
                half4 look;
                if (LookViewColour(i.positionWS, up, _BaseColor.rgb * i.color.rgb, sun.shadowAttenuation, i.positionCS, look)) return look;
                half3 extra = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    float d = saturate(dot(up, l.direction)) * l.distanceAttenuation;
                    extra += l.color * (step(0.02, d) * 0.5 + step(0.15, d) * 0.5);
                LIGHT_LOOP_END
                #endif
                // A little unevenness, so it reads as trodden earth and not as paint.
                half worn = 0.93 + 0.07 * sin(i.positionWS.x * 3.1) * sin(i.positionWS.z * 2.7);
                half3 colour = _BaseColor.rgb * i.color.rgb * worn * (_HollowtideAmbient.rgb + sun.color * lit + extra);
                return half4(colour, _BaseColor.a * i.color.a);
            }
            ENDHLSL
        }
    }
}
