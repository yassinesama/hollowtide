using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // 18 Nov (the encyclopedia, ui's book): an animated portrait of any enemy or building by its content name, rendered off screen
    // into a texture ui shows in a panel. One portrait at a time: a stage 1 km under the world with its own camera, a plain
    // background, the model turning slowly. An enemy plays its moves in turn (its clips: walk, attack, then the rest it has);
    // a building stands as the game draws it at level 1. Portrait(kind) starts or switches it and returns the texture;
    // EndPortrait() clears the stage. Null when the kind has nothing to show.
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunPortrait = PerRun(w => { w.stage = null; w.subject = null; w.stageCam = null; w.stageKind = null; });

        static readonly Vector3 StageAt = new Vector3(0f, -1000f, 0f);
        Transform stage, subject; Camera stageCam; RenderTexture stageTex; Light stageLight;
        string stageKind; Animation stageAnim; readonly List<string> stageClips = new List<string>(); int stageClip; float clipEnds;
        const int PortraitLayer = 30;   // the stage's own layer: its lights and camera touch nothing else
        public static readonly Color PortraitBackground = new Color(0.32f, 0.27f, 0.2f, 1f);

        public RenderTexture Portrait(string kind, int size = 384)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            if (stage == null)
            {
                stage = new GameObject("portrait stage").transform; stage.SetParent(transform, false); stage.position = StageAt;
                stageTex = new RenderTexture(size, size, 24) { name = "portrait", antiAliasing = 4 };
                var cg = new GameObject("portrait camera"); cg.transform.SetParent(stage, false);
                stageCam = cg.AddComponent<Camera>();
                stageCam.clearFlags = CameraClearFlags.SolidColor; stageCam.backgroundColor = PortraitBackground;
                stageCam.targetTexture = stageTex; stageCam.nearClipPlane = 0.1f; stageCam.farClipPlane = 60f; stageCam.fieldOfView = 30f;
                stageCam.depth = -10; stageCam.enabled = false; stageCam.cullingMask = 1 << PortraitLayer;
                // 18 Nov (the 19:16 book: still dark): the world's toon shader lights by the sun alone, so for the portrait camera's
                // own render the sun turns to light the model from the front at full day strength, and is put back right after.
                UnhookPortrait();   // once, also after a new run made the stage again
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += PortraitSunOn;
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += PortraitSunOff;
                var lg = new GameObject("portrait light"); lg.transform.SetParent(stage, false);
                stageLight = lg.AddComponent<Light>(); stageLight.type = LightType.Directional; stageLight.intensity = 1.6f; stageLight.cullingMask = 1 << PortraitLayer;
                lg.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
                // 18 Nov (the 19:11 book: the ox nearly black): a fill from the front and a rim from behind, so any model reads at night too.
                foreach (var (rot, power) in new[] { (Quaternion.Euler(15f, 160f, 0f), 0.9f), (Quaternion.Euler(20f, 20f, 0f), 0.7f) })
                {
                    var fl = new GameObject("portrait fill"); fl.transform.SetParent(stage, false); fl.transform.rotation = rot;
                    var l2 = fl.AddComponent<Light>(); l2.type = LightType.Directional; l2.intensity = power; l2.color = new Color(1f, 0.95f, 0.88f); l2.cullingMask = 1 << PortraitLayer;
                }
            }
            if (kind == stageKind && subject != null) { stageCam.enabled = true; return stageTex; }
            ClearSubject();
            stageKind = kind;
            subject = new GameObject("portrait " + kind).transform; subject.SetParent(stage, false); subject.localPosition = Vector3.zero;
            GameObject model = null;
            // Not the main base: its maker rebinds the game's live hearth look (the main base gets its own portrait with feel's new model).
            if (buildings != null && !LookTable.BuildingIs(kind, "fire") && buildings.HasModel(kind)) model = buildings.Make(kind, subject);
            if (model == null) model = EnemyModel(kind, subject);
            if (model == null) { ClearSubject(); stageKind = null; stageCam.enabled = false; return null; }
            foreach (var c in subject.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var tr in subject.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = PortraitLayer;
            // Frame it: the camera back far enough to hold its whole height and width, a little from above.
            var b = WorldKit.Bounds(subject);
            float span = Mathf.Max(b.size.y, Mathf.Max(b.size.x, b.size.z), 0.5f);
            float dist = span * 0.5f / Mathf.Tan(stageCam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.35f;
            var look = b.center;
            stageCam.transform.position = look + Quaternion.Euler(18f, 0f, 0f) * new Vector3(0f, 0f, -dist);
            stageCam.transform.LookAt(look);
            stageCam.enabled = true;
            // 18 Nov (the portrait stayed dark twice): what it is drawn with, said once a kind, for the log.
            var shaders = new HashSet<string>();
            foreach (var r in subject.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) shaders.Add(m == null ? "none" : m.shader.name + (m.mainTexture != null ? " +picture" : ""));
            Debug.Log($"portrait: {kind} on layer {PortraitLayer}, {subject.GetComponentsInChildren<Renderer>(true).Length} renderers, shaders {string.Join(", ", shaders)}, camera at {dist:F1} m, renders so far {portraitRenders}");
            return stageTex;
        }

        float sunI; Color sunC; Quaternion sunR; bool sunHeld; int portraitRenders;
        void PortraitSunOn(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam != stageCam || sun == null) return;
            if (portraitRenders++ == 3) Debug.Log($"portrait: render hook seen, sun was {sun.intensity:F2} {sun.color}, night {Shader.GetGlobalFloat("_HollowtideNight"):F2}, ambient {Shader.GetGlobalColor("_HollowtideAmbient")}, fog {RenderSettings.fog} {RenderSettings.fogColor}");
            sunI = sun.intensity; sunC = sun.color; sunR = sun.transform.rotation; sunHeld = true;
            sun.intensity = 1.2f; sun.color = new Color(1f, 0.96f, 0.9f); sun.transform.rotation = Quaternion.Euler(35f, -25f, 0f);
        }
        void PortraitSunOff(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
        {
            if (cam != stageCam || sun == null || !sunHeld) return;
            sun.intensity = sunI; sun.color = sunC; sun.transform.rotation = sunR; sunHeld = false;
        }
        void UnhookPortrait()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= PortraitSunOn;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= PortraitSunOff;
        }

        public void EndPortrait() { ClearSubject(); stageKind = null; if (stageCam != null) stageCam.enabled = false; }

        void ClearSubject()
        {
            if (subject != null) Destroy(subject.gameObject);
            subject = null; stageAnim = null; stageClips.Clear(); stageClip = 0; clipEnds = 0f;
        }

        // An enemy's model as the game draws it: content's own creature or boss file, a boss's borrowed file, or the crowd's
        // pack skeleton with its picture. Its legacy Animation clips are played in turn (walk and attack first).
        GameObject EnemyModel(string kind, Transform parent)
        {
            GameObject prefab = CreatureLook.PortraitSource(kind) ?? ArtTable.Model(kind);
            if (prefab == null && BossLook.BorrowedFile(kind) is string bf) prefab = ArtTable.Model(bf);
            CrowdRenderer.KindLook crowdLook = null;
            if (prefab == null && runner != null && crowd != null)
            {
                int k = -1; var names = runner.Sim.EnemyNames;
                for (int i = 0; i < names.Count; i++) if (names[i] == kind) k = i;
                if (k >= 0 && k < crowd.Looks.Count) crowdLook = crowd.Looks[k];
                if (crowdLook != null && crowdLook.Source != null) prefab = Resources.Load<GameObject>(crowdLook.Source);
            }
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // facing the camera
            if (crowdLook != null && crowdLook.SourceTex != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = WorldKit.Toon(crowdLook.SourceTint, crowdLook.SourceTex, 3f);
            else if (CreatureLook.SkinnedSource(kind).model != null) CreatureLook.DressSkinned(go, kind);   // its own picture and repaint, as in the game (two archers, 23 Nov)
            else Dress(go);
            stageAnim = go.GetComponentInChildren<Animation>(true);
            if (stageAnim != null)
            {
                stageAnim.playAutomatically = false; stageAnim.cullingType = AnimationCullingType.AlwaysAnimate;
                var all = new List<string>();
                foreach (AnimationState st in stageAnim) all.Add(st.name);
                // Its moves: walk and attack first (the crowd's own clip names when known), then the rest, never death or a T pose.
                if (crowdLook?.Clips != null) foreach (var c in crowdLook.Clips) if (c != null && all.Contains(c) && !c.ToLower().Contains("death")) stageClips.Add(c);
                foreach (var w in new[] { "walk", "run", "gallop", "attack", "headbutt", "spell", "shoot", "idle" })
                    foreach (var c in all) if (c.ToLower().Contains(w) && !stageClips.Contains(c) && !c.ToLower().Contains("death")) stageClips.Add(c);
                if (stageClips.Count > 6) stageClips.RemoveRange(6, stageClips.Count - 6);
            }
            return go;
        }

        // 18 Nov (the 19:28 book: the ox still dark): a model file's own materials (glTF) are not what the game draws with; like
        // BossLook.Dress, every material becomes our toon with its picture (baseColorTexture or its main texture), a glow part bright.
        static void Dress(GameObject go)
        {
            var glowMat = WorldKit.Toon(new Color(0.45f, 0.8f, 1f), null, 0f, new Color(0.4f, 0.75f, 1.4f));
            var made = new Dictionary<Texture, Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m != null && m.shader != null && m.shader.name.StartsWith("Hollowtide/")) continue;   // already ours
                    if (r.name.EndsWith("_glow") || (m != null && m.name.Contains("glow"))) { mats[i] = glowMat; continue; }
                    Texture tex = m == null ? null : m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture") : m.mainTexture;
                    if (tex != null) tex.filterMode = FilterMode.Point;
                    var key = tex ?? Texture2D.whiteTexture;
                    if (!made.TryGetValue(key, out var toon)) made[key] = toon = WorldKit.Toon(Color.white, tex, 3f);
                    mats[i] = toon;
                }
                r.sharedMaterials = mats;
            }
        }

        // Every frame while a portrait shows: the model turns slowly and its clips play one after another.
        void PortraitStep()
        {
            if (subject == null || stageCam == null || !stageCam.enabled) return;
            subject.localRotation = Quaternion.Euler(0f, Time.unscaledTime * 20f, 0f);
            if (stageAnim != null && stageClips.Count > 0 && Time.unscaledTime >= clipEnds)
            {
                string c = stageClips[stageClip % stageClips.Count]; stageClip++;
                var st = stageAnim[c];
                if (st != null) { st.wrapMode = WrapMode.Loop; stageAnim.Play(c); clipEnds = Time.unscaledTime + Mathf.Clamp(st.length * 2f, 1.2f, 4f); }
            }
        }
    }
}
