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
    // Nothing is saved: the pipeline asset is changed in memory, so the next launch starts from the project settings again.
    public static class RenderSwitches
    {
        static bool applied;

        public static void Apply()
        {
            if (applied) return;
            applied = true;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            foreach (var a in System.Environment.GetCommandLineArgs())
            {
                int eq = a.IndexOf('=');
                if (eq <= 0) continue;
                string k = a.Substring(0, eq), v = a.Substring(eq + 1);
                switch (k)
                {
                    case "ssao" when v == "0":
                        int off = 0;
                        foreach (var data in Resources.FindObjectsOfTypeAll<ScriptableRendererData>())
                            foreach (var f in data.rendererFeatures)
                                if (f != null && f.GetType().Name.Contains("AmbientOcclusion") && f.isActive) { f.SetActive(false); off++; }
                        Debug.Log($"render switch: ssao off ({off} feature{(off == 1 ? "" : "s")})");
                        break;
                    case "msaa" when int.TryParse(v, out var samples):
                        urp.msaaSampleCount = samples;
                        Debug.Log($"render switch: msaa {urp.msaaSampleCount}");
                        break;
                    case "renderscale" when float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var scale):
                        urp.renderScale = Mathf.Clamp(scale, 0.25f, 2f);
                        Debug.Log($"render switch: render scale {urp.renderScale}");
                        break;
                    case "opaque" when v == "0":
                        urp.supportsCameraOpaqueTexture = false;
                        Debug.Log("render switch: opaque copy off");
                        break;
                    case "depth" when v == "0":
                        urp.supportsCameraDepthTexture = false;
                        Debug.Log("render switch: depth copy off");
                        break;
                }
            }
        }
    }
}
