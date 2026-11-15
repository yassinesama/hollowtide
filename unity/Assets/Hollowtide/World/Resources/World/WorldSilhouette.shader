// What a cliff hides stays seen (design, 11 Nov, after the hero was lost at the foot of a 6 m rim): the hero, units
// and enemies are drawn again as a flat colour only where something is in front of them (depth test Greater) and
// that something is terrain (the stencil the ground, plateaus and cliffs write with WorldToon's _StencilRef 1).
// Trees, buildings and the body's own parts never cause it. Drawn after every opaque thing.
Shader "Hollowtide/WorldSilhouette"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 0.8, 0.2, 0.75)
        _Margin ("Only when hidden by more than (m)", Float) = 1.0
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
                float _Margin;
            CBUFFER_END
            #include "CrowdVat.hlsl"
            #include "LookView.hlsl"

            struct Attributes { float4 positionOS : POSITION; uint vid : SV_VertexID; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                // Pulled _Margin metres toward the camera before the depth test (Yassine, 11 Nov: a crowd on a slope stood
                // a little in the ground and showed red legs in plain view). Only a body hidden by more than that, behind a
                // rim or a cliff, gets its colour; feet in the grass and the ground right under them never do.
                // A crowd body in its pose (CrowdVat, 14 Nov); any other body as it is.
                float3 pos = i.positionOS.xyz, nrm = float3(0, 1, 0);
                CrowdVatPose(i.vid, pos, nrm);
                float3 ws = TransformObjectToWorld(pos);
                ws += GetWorldSpaceNormalizeViewDir(ws) * _Margin;   // toward the camera, perspective or flat
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            half4 frag (Varyings i) : SV_Target { if (LookOtherHidden()) discard; return _BaseColor; }
            ENDHLSL
        }
    }
}
