// The tear inside a rift's portal (World/Core/PortalLook.cs): dark and slowly turning, a violet rim where
// it meets the stone. Needs no light, so it stays the same by day and by night. Drawn after everything
// solid and seen from both sides, under the fog.
Shader "Hollowtide/WorldPortal"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.03, 0.01, 0.07, 1)
        _Turn ("Turning", Color) = (0.34, 0.1, 0.6, 1)
        _Rim ("Rim", Color) = (0.72, 0.38, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LookView.hlsl"   // hidden in the look panel's pass views

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _Turn;
                half4 _Rim;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                if (LookOtherHidden()) discard;
                float2 p = float2(i.uv.x * 2.0 - 1.0, i.uv.y);
                float r = length(p);
                float turn = sin(atan2(p.y, p.x) * 5.0 + r * 9.0 - _Time.y * 1.4) * 0.5 + 0.5;
                half3 colour = lerp(_Deep.rgb, _Turn.rgb, turn * r * r);
                colour = lerp(colour, _Rim.rgb, smoothstep(0.82, 1.0, r));
                return half4(colour, 0.93 * (1.0 - smoothstep(0.97, 1.02, r)));
            }
            ENDHLSL
        }
    }
}
