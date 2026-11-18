using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hollowtide.World
{
    // 18 Nov (Yassine's reference pictures: soft warm light, gentle colour grading, a little bloom on fire and lanterns): the finishing
    // pass, one global post volume made at start. Neutral tonemapping, a touch warmer white balance, a little more saturation and
    // contrast, slight lift of the exposure, and bloom only above 1.1 brightness (the fire, lanterns and glowing crystals, not the
    // grass). Soft shadows and ambient occlusion were already on (PC_RPAsset, the SSAO feature). -switch look=0 starts without it;
    // On toggles it live (the looks scene pictures the same view off then on).
    public static class LookGrade
    {
        static Volume volume;
        public static bool On => volume != null && volume.weight > 0.5f;

        public static void Make(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
            if (volume != null) return;
            var go = new GameObject("look grade");
            Object.DontDestroyOnLoad(go);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 10f;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = p.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
            var wb = p.Add<WhiteBalance>(true); wb.temperature.Override(6f); wb.tint.Override(1f);
            var ca = p.Add<ColorAdjustments>(true); ca.postExposure.Override(0.1f); ca.contrast.Override(8f); ca.saturation.Override(4f);   // 19:59 pictures: +12 went neon
            var bloom = p.Add<Bloom>(true); bloom.threshold.Override(0.95f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.6f); bloom.tint.Override(new Color(1f, 0.85f, 0.65f));
            var vig = p.Add<Vignette>(true); vig.intensity.Override(0.16f); vig.smoothness.Override(0.5f);
            volume.sharedProfile = p;
            bool off = false;
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "look=0") off = true;
            volume.weight = off ? 0f : 1f;
            Debug.Log($"look grade: {(off ? "off (switch)" : "on")}");
        }

        public static void Set(bool on) { if (volume != null) volume.weight = on ? 1f : 0f; }
    }
}
