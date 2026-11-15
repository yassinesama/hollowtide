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
            #include "LookView.hlsl"   // hidden in the look panel's pass views
            TEXTURE2D(_FogTex);
            SAMPLER(sampler_FogTex);
            float4 _FogTex_TexelSize;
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
                if (LookOtherHidden()) discard;
                float2 uv = (i.positionWS.xz - _MapRect.xy) / _MapRect.zw;
                // Nine taps a cell apart, weighted to the middle (10 Nov: one bilinear tap showed the fog cells as a
                // jagged staircase along a lake shore at night): a soft edge about a cell and a half wide.
                float2 t = _FogTex_TexelSize.xy;
                half seen = SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv).r * 4;
                seen += SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv + float2(t.x, 0)).r * 2;
                seen += SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv - float2(t.x, 0)).r * 2;
                seen += SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv + float2(0, t.y)).r * 2;
                seen += SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv - float2(0, t.y)).r * 2;
                seen += SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv + t).r;
                seen += SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv - t).r;
                seen += SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv + float2(t.x, -t.y)).r;
                seen += SAMPLE_TEXTURE2D(_FogTex, sampler_FogTex, uv + float2(-t.x, t.y)).r;
                seen /= 16;
                half outside = any(uv < 0) || any(uv > 1) ? 1 : 0;
                // seen: 0 never seen (solid black, nothing shows through), 0.5 seen before (the dim veil
                // in _Color), 1 in sight (clear). Soft edges come from the texture's filtering.
                // Past the map's edge there is nothing to discover: no fog at all, the land beyond (WorldGame's skirt) shows (14 Nov:
                // the sheet reaches 200 m past every edge and painted it solid black, his black band at the valley's north end).
                if (outside > 0) return half4(0, 0, 0, 0);
                half veil = saturate(seen * 2);            // 0 at never seen, 1 from seen before up
                half clear = saturate(seen * 2 - 1);       // 0 up to seen before, 1 in sight
                half a = lerp(1, _Color.a, veil) * (1 - clear);
                half3 rgb = lerp(half3(0, 0, 0), _Color.rgb, veil);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
