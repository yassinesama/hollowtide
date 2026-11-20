// The building ghost in hand (20 Nov, his ask; 20 Nov afternoon, ghostslope 9: at 0.6 see through and 0.35 lighter the sawmill
// read as a pale smear under its arrows, so 0.8 and 0.18): the building's own model in its own colours, lighter and see through with a
// soft pulse, instead of the green tint; turned red only when the game says it cannot be built. One copy of the model's
// material per source material (Ghost look, WallLooks.Building), its texture and tint copied over; _Refused is set per
// renderer through a property block. Two passes: the first writes depth only, so the model's own back parts never show
// through its front, the second draws the colour over it.
Shader "Hollowtide/GhostLook"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Refused ("Refused (0 own colours, 1 red)", Float) = 0
        _Lighten ("Lighter by", Range(0, 1)) = 0.18
        _Alpha ("See through", Range(0, 1)) = 0.8
        _Pulse ("Pulse depth", Range(0, 0.5)) = 0.1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Refused, _Lighten, _Alpha, _Pulse;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                half3 own = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor).rgb;
                // A little light from above so the shape reads, then lighter toward white.
                half lit = 0.75h + 0.25h * saturate(normalize(i.normalWS).y);
                half3 col = lerp(own * lit, half3(1, 1, 1), _Lighten);
                col = lerp(col, half3(1, 0.22h, 0.16h), saturate(_Refused) * 0.75h);
                half pulse = 1 - _Pulse + _Pulse * sin(_Time.y * 3.0);
                return half4(col, _Alpha * pulse);
            }
            ENDHLSL
        }
    }
}
