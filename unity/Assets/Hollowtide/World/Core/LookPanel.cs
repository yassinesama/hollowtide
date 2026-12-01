using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hollowtide.World
{
    // The look panel (15 Nov, Yassine: "I want to see each level alone and combinations etc so I can compare cause I'm not understanding
    // 100% what we are talking about"). Each thing on screen is drawn up to four times a frame: a depth and facing picture for the soft
    // corner shading, the shadow picture as the sun sees it, the colour, and the black outline. Here he flips each one live in his own
    // game and sees the frame time move, or looks at one of them alone. shift-ui's F4 panel reaches it through Hollowtide.UI.LookHooks. Every switch comes back exactly as the project has it; nothing is saved.
    public sealed class LookPanel : MonoBehaviour
    {
        static LookPanel me;

        static readonly (string id, string label)[] SwitchList =
        {
            ("frame_cap", "Cap at 60 a second"),
            ("corner_shading", "Soft corner shading"),
            ("shadows", "All shadows"),
            ("enemy_shadows", "Enemy shadows"),
            ("outlines", "Black outlines"),
            ("edge_smoothing", "Smooth edges"),
            ("full_size", "Full size picture"),
        };
        static readonly (string id, string label, int code)[] ViewList =
        {
            ("normal", "The game", 0),
            ("depth", "How far (near is white)", 1),
            ("facing", "Which way faces point", 2),
            ("sun_view", "What the sun sees", 7),
            ("shadows_fall", "Where shadows fall", 3),
            ("colour", "Colour only", 4),
            ("outline", "Outlines only", 5),
            ("corner_shading", "Corner shading alone", 6),
        };
        static readonly HashSet<string> OutlinedShaders = new HashSet<string> { "Hollowtide/WorldToon", "Hollowtide/CrowdToon", "Hollowtide/EmergeToon", "Hollowtide/Toon" };
        static readonly int ViewId = Shader.PropertyToID("_HollowtideView"), OutlineOffId = Shader.PropertyToID("_HollowtideOutlineOff");

        // The project's own values, read once at start.
        int msaa, vsync, fps; float scale, reach;
        readonly Dictionary<string, bool> on = new Dictionary<string, bool>();
        readonly List<ScriptableRendererFeature> ssao = new List<ScriptableRendererFeature>();
        readonly Dictionary<Light, LightShadows> sunShadows = new Dictionary<Light, LightShadows>();
        string showing = "normal";
        Camera sunCam;
        float nextOutlineScan;
        Unity.Profiling.ProfilerRecorder drawCalls;
        readonly Queue<float> lastSecond = new Queue<float>(); float lastSecondSum;

        static UniversalRenderPipelineAsset Urp => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (me != null || Application.isBatchMode) return;
            var go = new GameObject("LookPanel");
            DontDestroyOnLoad(go);
            me = go.AddComponent<LookPanel>();
        }

        void Start()
        {
            var urp = Urp;
            if (urp != null) { msaa = urp.msaaSampleCount; scale = urp.renderScale; reach = urp.shadowDistance; }
            vsync = QualitySettings.vSyncCount; fps = Application.targetFrameRate;
            foreach (var data in Resources.FindObjectsOfTypeAll<ScriptableRendererData>())
                foreach (var f in data.rendererFeatures)
                    if (f != null && f.GetType().Name.Contains("AmbientOcclusion")) ssao.Add(f);
            foreach (var (id, _) in SwitchList) on[id] = true;
            on["corner_shading"] = ssao.Count > 0 && ssao.TrueForAll(f => f.isActive);
            try { drawCalls = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count", 15); } catch (Exception) { }
            on["enemy_shadows"] = CrowdVat.EnemyShadows;
            Shader.SetGlobalFloat(ViewId, 0f); Shader.SetGlobalFloat(OutlineOffId, 0f);
            Hook();
            // 30 Nov (his words: "Turn off by default the outline, not sure I prefer with that"): the game starts with no black outlines,
            // which also saves their drawing; the F4 switch still turns them on. 1 Dec (his ask for the downloaded games): the Mac and
            // Windows players start with them on; the web keeps them off, where they cost the most.
            Set("outlines", Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.WindowsPlayer);
            ShaderCheck();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "brightcheck=1") >= 0) StartCoroutine(Brightness());
        }

        // A shader that did not compile draws black and throws nothing (15 Nov, the whole world black). Every shader of ours that this
        // graphics chip cannot run is an error line the smoke catches ("Error" at the start of a line).
        static void ShaderCheck()
        {
            var bad = new List<string>(); int n = 0;
            foreach (var folder in new[] { "World", "Feel" })
                foreach (var sh in Resources.LoadAll<Shader>(folder))
                {
                    n++;
                    if (!sh.isSupported) bad.Add(sh.name);
                }
            if (bad.Count > 0) Debug.LogError("Error: shaders that did not compile, drawn black: " + string.Join(", ", bad));
            else Debug.Log($"shaders: all {n} of ours run on this graphics chip");
        }

        // brightcheck=1 (the smoke's windowed run): the middle of the picture after 8 s, average brightness 0 to 255, one line for the
        // smoke to compare with its floor (a black world measured 70 on 15 Nov, a day of ground about 158).
        System.Collections.IEnumerator Brightness()
        {
            yield return new WaitForSecondsRealtime(8f);
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            int w = tex.width, h = tex.height; double sum = 0; int count = 0;
            for (int y = (int)(h * 0.3f); y < (int)(h * 0.7f); y += 4)
                for (int x = (int)(w * 0.25f); x < (int)(w * 0.75f); x += 4)
                {
                    var c = tex.GetPixel(x, y);
                    sum += (0.299 * c.r + 0.587 * c.g + 0.114 * c.b) * 255.0; count++;
                }
            Destroy(tex);
            Debug.Log($"world brightness: {(count > 0 ? sum / count : 0):0}");
            yield return BaseDrawn();
        }

        // 16 Nov (the main base pass: the buildings were in the scene but never drew, and brightness did not see it): the game's own
        // camera is put on the main base's level shown, the screen is captured with the base on and with it off, and the share of the
        // middle of the picture that changes says the building is really drawn; the camera goes back after. (A camera of the check's own
        // rendered nothing in the player: 0% on 16 Nov 17:09.) One line for the smoke: "base drawn: N% of the picture changes (level)".
        System.Collections.IEnumerator BaseDrawn()
        {
            Transform level = null;
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name.StartsWith("base level ") && t.gameObject.activeInHierarchy) { level = t; break; }
            if (level == null) { Debug.Log("base drawn: no main base level shown"); yield break; }
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig == null) { Debug.Log("base drawn: no camera rig"); yield break; }
            var rs = level.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var focus = rig.Focus; float dist = rig.Distance, yaw = rig.Yaw; bool locked = rig.Locked;
            rig.Locked = false; rig.Jump(new Vector3(b.center.x, b.min.y, b.center.z), 16f);
            for (int f = 0; f < 15; f++) yield return null;
            Color[] Grab(out int w, out int h)
            {
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                w = tex.width; h = tex.height;
                var c = tex.GetPixels(); Destroy(tex); return c;
            }
            yield return new WaitForEndOfFrame();
            var on = Grab(out int ww, out int hh);
            level.gameObject.SetActive(false);
            yield return null;
            yield return new WaitForEndOfFrame();
            var off = Grab(out _, out _);
            level.gameObject.SetActive(true);
            int changed = 0, seen = 0;
            for (int y = (int)(hh * 0.2f); y < (int)(hh * 0.8f); y += 3)
                for (int x = (int)(ww * 0.2f); x < (int)(ww * 0.8f); x += 3)
                {
                    int i = y * ww + x; seen++;
                    if (i < off.Length && Mathf.Abs(on[i].r - off[i].r) + Mathf.Abs(on[i].g - off[i].g) + Mathf.Abs(on[i].b - off[i].b) > 0.1f) changed++;
                }
            rig.Yaw = yaw; rig.Jump(focus, dist); rig.Locked = locked;
            Debug.Log($"base drawn: {(seen > 0 ? 100f * changed / seen : 0f):0}% of the picture changes ({level.name})");
        }

        // Fills shift-ui's hooks (UI/Scripts/DrawPlan.cs), read by the F4 panel.
        void Hook()
        {
            Hollowtide.UI.LookHooks.Switches = Switches;
            Hollowtide.UI.LookHooks.Set = Set;
            Hollowtide.UI.LookHooks.Views = Views;
            Hollowtide.UI.LookHooks.Show = Show;
            Hollowtide.UI.LookHooks.Showing = () => showing;
            Hollowtide.UI.LookHooks.FrameMs = () => lastSecond.Count > 0 ? lastSecondSum / lastSecond.Count : 0f;
            Hollowtide.UI.LookHooks.Choices = Choices;
            Hollowtide.UI.LookHooks.Choose = Choose;
            Hollowtide.UI.LookHooks.DrawCalls = () =>
            {
                if (!drawCalls.Valid || drawCalls.Count == 0) return 0;
                var v = new List<long>();
                for (int i = 0; i < drawCalls.Count; i++) { long x = drawCalls.GetSample(i).Value; if (x > 0) v.Add(x); }
                if (v.Count == 0) return 0;
                v.Sort();
                return (int)v[v.Count / 2];   // the middle of the last frames: one odd frame never shows
            };
            Debug.Log("look panel: hooked to the F4 panel");
        }

        public static List<(string id, string label, bool on)> Switches()
        {
            var list = new List<(string, string, bool)>();
            if (me != null) foreach (var (id, label) in SwitchList) list.Add((id, label, me.on.TryGetValue(id, out bool v) && v));
            return list;
        }

        public static List<(string id, string label)> Views()
        {
            var list = new List<(string, string)>();
            foreach (var (id, label, _) in ViewList) list.Add((id, label));
            return list;
        }

        // A setting with a few values (one button each): how far from the camera shadows are drawn (the project has 30 m; he plays at
        // about 46 m, so at his zoom nothing in view gets a shadow).
        static readonly (string value, string label)[] Reaches = { ("30", "30 m (as today)"), ("50", "50 m"), ("70", "70 m") };

        public static List<(string id, string label, List<(string value, string label)> options, string current)> Choices()
        {
            var list = new List<(string, string, List<(string, string)>, string)>();
            var urp = Urp;
            if (urp == null) return list;
            list.Add(("shadow_reach", "How far shadows reach", new List<(string, string)>(Reaches), Mathf.RoundToInt(urp.shadowDistance).ToString()));
            return list;
        }

        public static void Choose(string id, string value)
        {
            var urp = Urp;
            if (urp == null || id != "shadow_reach" || !float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float m)) return;
            urp.shadowDistance = m;
            Debug.Log($"look panel: shadows reach {m} m");
        }

        // One switch, now.
        public static void Set(string id, bool value)
        {
            if (me == null || !me.on.ContainsKey(id)) return;
            var urp = Urp;
            me.on[id] = value;
            switch (id)
            {
                case "frame_cap":
                    QualitySettings.vSyncCount = value ? me.vsync : 0;
                    Application.targetFrameRate = value ? me.fps : -1;
                    break;
                case "corner_shading": foreach (var f in me.ssao) f.SetActive(value); break;
                case "shadows":
                    if (!value)
                    {
                        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                            if (l.shadows != LightShadows.None) { me.sunShadows[l] = l.shadows; l.shadows = LightShadows.None; }
                    }
                    else { foreach (var kv in me.sunShadows) if (kv.Key != null) kv.Key.shadows = kv.Value; me.sunShadows.Clear(); }
                    break;
                case "enemy_shadows": CrowdVat.EnemyShadows = value; break;
                case "outlines":
                    Shader.SetGlobalFloat(OutlineOffId, value ? 0f : 1f);
                    me.Outlines(value);
                    break;
                case "edge_smoothing": if (urp != null) urp.msaaSampleCount = value ? me.msaa : 1; break;
                case "full_size": if (urp != null) urp.renderScale = value ? me.scale : 0.75f; break;
            }
            Debug.Log($"look panel: {id} {(value ? "on" : "off")}");
        }

        // The outline pass itself not drawn at all (not only hidden), on every material that has one; new materials (a hit colour copy)
        // are caught by a scan every second while the switch is off.
        void Outlines(bool value)
        {
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                if (m != null && m.shader != null && OutlinedShaders.Contains(m.shader.name)) m.SetShaderPassEnabled("SRPDefaultUnlit", value);
        }

        public static void Show(string id)
        {
            if (me == null) return;
            int code = 0;
            foreach (var (vid, _, c) in ViewList) if (vid == id) code = c;
            me.showing = code == 0 ? "normal" : id;
            Shader.SetGlobalFloat(ViewId, code);
            if (code == 7) me.SunCamera(); else if (me.sunCam != null) { Destroy(me.sunCam.gameObject); me.sunCam = null; }
            Debug.Log($"look panel: showing {me.showing}");
        }

        // A camera where the sun is, looking the way it shines, over the spot the player looks at: the picture the shadows are made from.
        void SunCamera()
        {
            if (sunCam != null) return;
            var go = new GameObject("LookPanel sun camera");
            sunCam = go.AddComponent<Camera>();
            sunCam.orthographic = true;
            sunCam.orthographicSize = 35f;
            sunCam.clearFlags = CameraClearFlags.SolidColor;
            sunCam.backgroundColor = Color.black;
            sunCam.nearClipPlane = 1f; sunCam.farClipPlane = 300f;
            var main = Camera.main;
            if (main != null) { sunCam.depth = main.depth + 1; sunCam.cullingMask = main.cullingMask; }
            FollowSun();
        }

        void FollowSun()
        {
            var main = Camera.main;
            Light sun = RenderSettings.sun;
            if (sun == null) foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
            if (main == null || sun == null || sunCam == null) return;
            var ray = new Ray(main.transform.position, main.transform.forward);
            float t = Mathf.Abs(ray.direction.y) > 0.01f ? -ray.origin.y / ray.direction.y : 40f;
            var target = ray.GetPoint(Mathf.Clamp(t, 0f, 300f));
            sunCam.transform.rotation = sun.transform.rotation;
            sunCam.transform.position = target - sun.transform.forward * 100f;
        }

        void LateUpdate()
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            lastSecond.Enqueue(ms); lastSecondSum += ms;
            while (lastSecondSum > 1000f && lastSecond.Count > 1) lastSecondSum -= lastSecond.Dequeue();
            if (sunCam != null) FollowSun();
            if (on.TryGetValue("outlines", out bool o) && !o && Time.unscaledTime >= nextOutlineScan) { nextOutlineScan = Time.unscaledTime + 1f; Outlines(false); }
        }

        void OnDestroy()
        {
            drawCalls.Dispose();
            // Back to the project's values, so an editor play session never leaves the pipeline asset changed.
            var urp = Urp;
            if (urp != null) { urp.msaaSampleCount = msaa; urp.renderScale = scale; urp.shadowDistance = reach; }
            foreach (var f in ssao) if (f != null) f.SetActive(true);
            Shader.SetGlobalFloat(ViewId, 0f); Shader.SetGlobalFloat(OutlineOffId, 0f);
        }
    }
}
