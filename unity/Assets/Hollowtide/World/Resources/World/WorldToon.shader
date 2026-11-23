// The Main scene's look: the showcase toon (light on or off, sun shadows, flat ambient set by the
// day and night code, two hard bands for lamps and fireballs, an optional glow, a dark outline as a
// second pass), with GPU instancing switched on so belt items, projectiles and the enemy crowd can
// be drawn thousands at a time in a few calls.
Shader "Hollowtide/WorldToon"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _EmissionColor ("Glow", Color) = (0, 0, 0, 0)
        _OutlineColor ("Outline colour", Color) = (0.05, 0.04, 0.07, 1)
        _OutlineWidth ("Outline width in pixels", Float) = 4
        _NoSnow ("No winter snow (glows, shots)", Float) = 0
        // Winter as patches, not a coat (13 Nov, Yassine: "all the buildings and unit with some snow residuals on them"):
        // 0 the full snow (ground, trees, rocks), 1 patches placed in world space (buildings, walls), 2 patches placed in the
        // body's own space so they ride with it (hero, units, enemies, the instanced crowd).
        _SnowPatch ("Snow as patches", Float) = 0
        // 1 on terrain (ground, plateaus, cliffs): what it hides gets a silhouette (WorldSilhouette, 11 Nov); 0 on the rest.
        _StencilRef ("Terrain stencil", Float) = 0
        // 1 on moving bodies (hero, units, enemies): a cool rim light so they stand out from the ground, stronger at night (11 Nov).
        _Rim ("Rim light", Float) = 0
        // 18 Nov (design, Yassine could not see behind the main base): above this world height the body turns see through, a sparse
        // dotted ghost of itself, by _SeeThrough (0 solid, 1 fully faded). Set per renderer (SeeThrough.cs), off by default.
        _CutAbove ("See through above (world y)", Float) = 100000
        _SeeThrough ("See through amount", Float) = 0
        // 23 Nov (Yassine's white and black pine): 2 draws the front faces only (closed bodies), 0 both sides, for open sheets such as
        // feel's pine needle tiers, whose undersides the outline pass (back faces, in black) showed as black; 0 also drops that outline.
        // The shadow pass (URP Lit's) reads the same _Cull.
        _Cull ("Faces drawn: 2 front, 0 both", Float) = 2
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
            float _NoSnow;
            float _SnowPatch;
            float _Rim;
            float _CutAbove;
            float _SeeThrough;
            float _Cull;
        CBUFFER_END
        half4 _HollowtideAmbient;
        // Winter (design, 10 Nov): 0 to 1, set by the world's light code as the season turns. Faces that look up
        // (roofs, tree tops, wall tops, rock tops, props) go white; sides keep their colour, with a little speckle.
        float _HollowtideSnow;
        // The patches' three numbers, set by WorldGame (WinterPatches): the share of up faces covered, how much a face must
        // look up (normal y), and the patch size in metres.
        float _HollowtidePatchCover, _HollowtidePatchUp, _HollowtidePatchSize;
        // 0 by day, 1 at full night (WorldGame's light code).
        float _HollowtideNight;
        #include "LookView.hlsl"
        // The see through cut: above _CutAbove, keep only a sparse 4 x 4 screen pattern of the pixels (more gone as _SeeThrough rises).
        void SeeThroughClip(float worldY, float4 positionCS)
        {
            if (_SeeThrough <= 0.001 || worldY < _CutAbove) return;
            uint2 p = uint2(positionCS.xy) & 3;
            const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float keep = 1.0 - 0.94 * _SeeThrough;   // 18 Nov pass: to a faint ghost (1 pixel in 16 kept), its outline kept
            if ((bayer[p.y * 4 + p.x] + 0.5) / 16.0 > keep) discard;
        }
        ENDHLSL

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            Stencil { Ref [_StencilRef] Comp Always Pass Replace }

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

            // Smooth value noise, 0 to 1 (the snow patches).
            float SnowHash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float SnowNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = SnowHash(i), b = SnowHash(i + float2(1, 0)), c = SnowHash(i + float2(0, 1)), d = SnowHash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float3 positionOS : TEXCOORD3; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionOS = i.positionOS.xyz;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                SeeThroughClip(i.positionWS.y, i.positionCS);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 nrm = normalize(i.normalWS);
                // Snow (10 Nov, after the first winter picture blew out flat white): an off white with a blue-grey
                // cast in soft patches (about 6 m and 1.5 m), thinner on steep faces so pine tops catch some, and
                // thin enough in places that the ground shows through.
                float2 sp = i.positionWS.xz;
                float n1 = SnowNoise(sp * 0.17), n2 = SnowNoise(sp * 0.7 + 13.1);
                float cover = saturate((nrm.y - 0.25) / 0.35) * saturate(0.35 + 0.6 * n1 + 0.25 * n2);   // 11 Nov: thinner, so ground and tracks show between patches
                float snow = _HollowtideSnow * (1.0 - _NoSnow) * cover;
                // 11 Nov: still near pure white by day (sun plus ambient lift about 1.6 times), so a light grey-blue here
                // that lands near 0.6 to 0.7 lit, like the night winter picture's contrast.
                half3 snowCol = lerp(half3(0.31, 0.35, 0.43), half3(0.40, 0.43, 0.50),
                     saturate(n1 * 0.7 + n2 * 0.3));
                if (_SnowPatch > 0.5)
                {
                    // Patches: only on faces that look up (roofs, ledges, tower tops, shoulders, heads) and only where a
                    // noise passes its mark, about _HollowtidePatchCover of them; clean white with a slightly blue edge,
                    // the model's own colours between them and on every side face.
                    float3 q3 = (_SnowPatch > 1.5 ? i.positionOS : i.positionWS) / max(0.05, _HollowtidePatchSize);
                    float2 q = q3.xz + q3.y * float2(0.37, 0.61);
                    float pn = SnowNoise(q) * 0.7 + SnowNoise(q * 2.7 + 5.3) * 0.3;
                    float mark = 0.5 + (0.5 - saturate(_HollowtidePatchCover)) * 0.45;
                    float clump = smoothstep(mark - 0.025, mark + 0.025, pn);
                    float up = saturate((nrm.y - _HollowtidePatchUp) / 0.08);
                    snow = _HollowtideSnow * (1.0 - _NoSnow) * clump * up;
                    // lit about 1.6 times by day: 0.62 lands near white, the edge a light blue
                    half3 white = half3(0.62, 0.64, 0.67), edge = half3(0.47, 0.53, 0.66);
                    snowCol = lerp(edge, white, smoothstep(mark + 0.005, mark + 0.04, pn));
                }
                tex.rgb = lerp(tex.rgb, snowCol, snow);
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
                // The rim: the edges turned away from the camera catch a cool light, so a body reads against the ground.
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float edge = pow(1.0 - saturate(dot(nrm, viewDir)), 3.0);
                colour += half3(0.55, 0.7, 1.0) * edge * _Rim * (0.25 + 0.55 * _HollowtideNight);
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float worldY : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                float4 clip = TransformObjectToHClip(i.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
                float2 dir = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
                float len = length(dir);
                if (len > 0.00001 && _OutlineWidth > 0)
                    clip.xy += (dir / len) * _OutlineWidth * 2.0 / _ScreenParams.xy * clip.w;
                o.positionCS = clip;
                o.worldY = TransformObjectToWorld(i.positionOS.xyz).y;
                return o;
            }

            half4 frag (Varyings i) : SV_Target { if (LookOutlineHidden() || _Cull < 0.5) discard; SeeThroughClip(i.worldY, i.positionCS); return _OutlineColor; }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
