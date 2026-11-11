// What a cliff hides stays seen (design, 11 Nov, after the hero was lost at the foot of a 6 m rim): the hero, units
// and enemies are drawn again as a flat colour only where something is in front of them (depth test Greater) and
// that something is terrain (the stencil the ground, plateaus and cliffs write with WorldToon's _StencilRef 1).
// Trees, buildings and the body's own parts never cause it. Drawn after every opaque thing.
Shader "Hollowtide/WorldSilhouette"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 0.8, 0.2, 0.75)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Geometry+450" }

        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Greater
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 1 Comp Equal Pass Keep }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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

            half4 frag (Varyings i) : SV_Target { return _BaseColor; }
            ENDHLSL
        }
    }
}
