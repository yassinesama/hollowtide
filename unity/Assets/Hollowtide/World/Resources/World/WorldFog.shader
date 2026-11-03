// Fog of war: a big flat sheet over the map. The fog texture holds one pixel per fog cell, white
// where the cell is revealed. Smooth filtering softens the cell edges; dark cells cover what is under.
Shader "Hollowtide/WorldFog"
{
    Properties
    {
        _FogTex ("Revealed cells", 2D) = "white" {}
        _Color ("Fog colour", Color) = (0.06, 0.07, 0.1, 0.92)
        _MapRect ("Map rect (x, y, width, height)", Vector) = (-100, -70, 200, 140)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_FogTex);
            SAMPLER(sampler_FogTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _MapRect;
                float4 _FogTex_ST;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float2 uv = (i.positionWS.xz - _MapRect.xy) / _MapRect.zw;
                half seen = SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv).r;
                half outside = any(uv < 0) || any(uv > 1) ? 1 : 0;
                half a = _Color.a * saturate(1 - seen + outside);
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
