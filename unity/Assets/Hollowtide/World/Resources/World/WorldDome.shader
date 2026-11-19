// 19 Nov (Yassine: "a nice animation of a transparent dome maybe in light blue"): the shield husk's dome (sim rules 49). See through,
// unlit, brighter at its edge than its middle (a soap bubble), with faint bands drifting up; _Flash lights it for a moment when an
// arrow stops on it. Only its upper half shows (the ground hides the rest). World/Game/WorldGame.Domes.cs.
Shader "Hollowtide/WorldDome"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.55, 0.85, 1, 0.16)
        _EdgeColor ("Edge colour", Color) = (0.75, 0.95, 1, 0.7)
        _Flash ("Flash", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LookView.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half _Flash;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float heightOS : TEXCOORD2; };
            Varyings vert (Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewWS = GetWorldSpaceViewDir(ws);
                o.heightOS = i.positionOS.y;
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                if (LookOtherHidden()) discard;
                float edge = 1.0 - saturate(abs(dot(normalize(i.normalWS), normalize(i.viewWS))));
                edge = pow(edge, 2.2);
                float bands = 0.5 + 0.5 * sin(i.heightOS * 18.0 - _Time.y * 2.5);
                half4 c = lerp(_BaseColor, _EdgeColor, edge);
                c.a += bands * 0.05 + _Flash * 0.35;
                c.rgb += _Flash * 0.4;
                return c;
            }
            ENDHLSL
        }
    }
}
