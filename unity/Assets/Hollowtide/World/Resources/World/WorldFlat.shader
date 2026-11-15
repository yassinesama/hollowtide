// Flat unlit colour with GPU instancing: health bars, sparks, rings. Normal see through blending.
Shader "Hollowtide/WorldFlat"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        // 4 (less or equal) as usual; 8 (always) for what must show over a cliff: the hero's ring, health bars (11 Nov).
        _ZTest ("Depth test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LookView.hlsl"   // hidden in the look panel's pass views
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { if (LookOtherHidden()) discard; return _BaseColor; }
            ENDHLSL
        }
    }
}
