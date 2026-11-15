using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hollowtide.World
{
    // Picture cost switches for measuring (14 Nov, design: day gpu 13 to 15 ms with 720 draw calls at 3456 x 2168, so the full screen
    // passes cost more than the drawing). Each one turns one pass off or down for this launch only, from the command line:
    //   -switch ssao=0           no ambient occlusion (the soft dark in corners), and so no depth and normals pre-pass for it
    //   -switch msaa=1           no edge smoothing (MSAA 2x by default)
    //   -switch renderscale=0.75 the 3D picture at 75 percent of the screen, stretched up (the UI stays sharp)
    //   -switch opaque=0         no copy of the picture after the opaque things (no shader of ours reads it)
    //   -switch depth=0          no copy of the depth (no shader of ours reads it; ssao makes its own)
    //   -switch enemyshadows=0   enemies cast no shadows
    // Nothing is saved: the pipeline asset is changed in memory, so the next launch starts from the project settings again.
    // Set and Reset do the same live, inside one launch (15 Nov, the perfswitches parade: one launch measures every switch in turn).
    public static class RenderSwitches
    {
        static bool applied, kept;
        static int msaa; static float scale; static bool opaque, depth, enemyShadows;
        static readonly List<ScriptableRendererFeature> ssaoOff = new List<ScriptableRendererFeature>();

        static UniversalRenderPipelineAsset Urp => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        public static void Apply()
        {
            if (applied) return;
            applied = true;
            foreach (var a in System.Environment.GetCommandLineArgs())
            {
                int eq = a.IndexOf('=');
                if (eq > 0) Set(a.Substring(0, eq), a.Substring(eq + 1));
            }
        }

        // The project's own values, kept once before the first change, so Reset can put them back.
        static void Keep(UniversalRenderPipelineAsset urp)
        {
            if (kept) return;
            kept = true;
            msaa = urp.msaaSampleCount; scale = urp.renderScale; opaque = urp.supportsCameraOpaqueTexture; depth = urp.supportsCameraDepthTexture;
            enemyShadows = CrowdVat.EnemyShadows;
        }

        // One switch, now. False when the key is not a switch of ours (other -switch words are read elsewhere).
        public static bool Set(string k, string v)
        {
            var urp = Urp;
            if (urp == null) return false;
            switch (k)
            {
                case "ssao" when v == "0":
                    Keep(urp);
                    foreach (var data in Resources.FindObjectsOfTypeAll<ScriptableRendererData>())
                        foreach (var f in data.rendererFeatures)
                            if (f != null && f.GetType().Name.Contains("AmbientOcclusion") && f.isActive) { f.SetActive(false); ssaoOff.Add(f); }
                    Debug.Log($"render switch: ssao off ({ssaoOff.Count} feature{(ssaoOff.Count == 1 ? "" : "s")})");
                    return true;
                case "msaa" when int.TryParse(v, out var samples):
                    Keep(urp);
                    urp.msaaSampleCount = samples;
                    Debug.Log($"render switch: msaa {urp.msaaSampleCount}");
                    return true;
                case "renderscale" when float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s):
                    Keep(urp);
                    urp.renderScale = Mathf.Clamp(s, 0.25f, 2f);
                    Debug.Log($"render switch: render scale {urp.renderScale}");
                    return true;
                case "opaque" when v == "0":
                    Keep(urp);
                    urp.supportsCameraOpaqueTexture = false;
                    Debug.Log("render switch: opaque copy off");
                    return true;
                case "depth" when v == "0":
                    Keep(urp);
                    urp.supportsCameraDepthTexture = false;
                    Debug.Log("render switch: depth copy off");
                    return true;
                case "enemyshadows" when v == "0":
                    Keep(urp);
                    CrowdVat.EnemyShadows = false;
                    Debug.Log("render switch: enemy shadows off");
                    return true;
            }
            return false;
        }

        // Every switch back to the project's values.
        public static void Reset()
        {
            var urp = Urp;
            if (urp == null || !kept) return;
            urp.msaaSampleCount = msaa; urp.renderScale = scale; urp.supportsCameraOpaqueTexture = opaque; urp.supportsCameraDepthTexture = depth;
            CrowdVat.EnemyShadows = enemyShadows;
            foreach (var f in ssaoOff) if (f != null) f.SetActive(true);
            ssaoOff.Clear();
            Debug.Log("render switch: all back to the project's values");
        }
    }
}
