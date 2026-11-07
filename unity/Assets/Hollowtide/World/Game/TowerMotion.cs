using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Each tower's one moving part on its roof (VFX brief 6), so a shot is seen even when the
    // projectile is not: two archers turning to the target, a flame nozzle that turns and smokes, a
    // frost crystal that charges then snaps back, a lightning ball that grows with sparks then goes
    // dark, a holy light that breathes and flares, a catapult arm pulled back over the reload and
    // snapped forward with a dip. Driven by FeelHooks.TowerFired (when, and toward what).
    public sealed class TowerMotion
    {
        sealed class Part
        {
            public Transform Root, Turn, Moving;
            public Material Glow;
            public string Kind;
            public float Roof, LastShot = -9f, Reload = 1f, HomeY;
            public Vector3 Aim = Vector3.forward;
            // A golden oak tower brings its own moving parts (Art/Models/oak): the bow, the catapult's arm,
            // the flame tower's fire and bellows, the frost tower's crystal. Then nothing is added on top.
            public bool Oak;
            public Transform Bow, Arm, Fire, Bellows, Crystal;
            public Quaternion ArmRot, CrystalRot;
            public Vector3 FireScale, BellowsScale, CrystalScale;
        }
        readonly Dictionary<int, Part> parts = new Dictionary<int, Part>();
        readonly List<int> gone = new List<int>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly GroundMarks marks;
        Transform container;

        readonly Transform parent;
        public TowerMotion(GroundMarks marks, Transform parent)
        {
            this.marks = marks;
            this.parent = parent;
            FeelHooks.TowerFired += (id, shot, left, target, at) =>
            {
                if (!parts.TryGetValue(id, out var p) || p.Root == null) return;
                p.LastShot = Time.time;
                var d = at - p.Root.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) p.Aim = d.normalized;
            };
        }

        public void Show(RenderSnapshot s, BuildingRenderer buildings, IReadOnlyList<string> kindNames)
        {
            seen.Clear();
            float t = Time.time, dt = Time.deltaTime;
            bool night = s.Phase != 0;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                int k = s.BuildingKind[i];
                string kind = k >= 0 && k < kindNames.Count ? kindNames[k] : null;
                if (kind == null || !IsTower(kind) || s.BuildingWrecked[i] || s.BuildingRising[i]) continue;   // a frame has no roof to measure yet
                int id = s.BuildingId[i];
                var root = buildings.Find(id);
                if (root == null) continue;
                seen.Add(id);
                if (!parts.TryGetValue(id, out var p) || p.Root != root || p.Kind != kind)
                {
                    if (p != null && p.Turn != null) Object.Destroy(p.Turn.gameObject);
                    p = Make(root, kind); parts[id] = p;
                }
                bool shown = root.gameObject.activeInHierarchy;
                if (p.Turn.gameObject.activeSelf != shown) p.Turn.gameObject.SetActive(shown);
                if (shown) Animate(p, t, dt, night, s.BuildingFed[i] > 0f || s.BuildingHopper[i] > 0);
            }
            gone.Clear();
            foreach (var id in parts.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { var p = parts[id]; if (p.Turn != null) Object.Destroy(p.Turn.gameObject); parts.Remove(id); }
        }

        public static bool IsTower(string k) => k == "arrow_tower" || k == "flame_tower" || k == "frost_tower" || k == "tesla_tower" || k == "holy_tower" || k == "catapult";

        // The roof of a tower that has been shown, 0 for anything else.
        public float RoofOf(int id) => parts.TryGetValue(id, out var p) ? p.Roof : 0f;

        Part Make(Transform root, string kind)
        {
            // The roof: the top of the model's drawn bounds.
            float top = 0f;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y - root.position.y);
            var p = new Part { Root = root, Kind = kind, Roof = top };
            // The parts live in their own container at plain scale (not under the tower, whose
            // hierarchy may be scaled), placed on the tower's roof and shown while the tower is.
            if (container == null)
            {
                container = new GameObject("tower motions").transform;
                container.SetParent(parent, false);
                var ls = parent != null ? parent.lossyScale : Vector3.one;
                container.localScale = new Vector3(1f / Mathf.Max(0.001f, ls.x), 1f / Mathf.Max(0.001f, ls.y), 1f / Mathf.Max(0.001f, ls.z));
            }
            var turn = new GameObject("motion").transform;
            turn.SetParent(container, false);
            turn.position = root.position + Vector3.up * (kind == "catapult" ? top * 0.55f : top - 0.05f);
            p.Turn = turn;
            p.HomeY = turn.position.y;
            var at = turn.position;
            if (FindOak(p, root, kind)) return p;
            switch (kind)
            {
                case "arrow_tower":
                {
                    var skin = WorldKit.Toon(new Color(0.85f, 0.75f, 0.6f), null, 2f);
                    var bow = WorldKit.Toon(new Color(0.45f, 0.28f, 0.12f), null, 1f);
                    for (int a = -1; a <= 1; a += 2)
                    {
                        var body = WorldKit.Box(turn, at + turn.right * 0.3f * a + Vector3.up * 0.3f, turn.rotation, new Vector3(0.14f, 0.15f, 0.14f), skin, PrimitiveType.Capsule).transform;
                        WorldKit.Box(turn, body.position + turn.forward * 0.2f + Vector3.up * 0.05f, turn.rotation, new Vector3(0.05f, 0.45f, 0.05f), bow);
                    }
                    break;
                }
                case "flame_tower":
                {
                    var iron = WorldKit.Toon(new Color(0.3f, 0.28f, 0.27f), null, 2f);
                    WorldKit.Box(turn, at + turn.forward * 0.35f + Vector3.up * 0.15f, turn.rotation * Quaternion.Euler(90, 0, 0), new Vector3(0.22f, 0.35f, 0.22f), iron, PrimitiveType.Cylinder);
                    p.Glow = WorldKit.Toon(new Color(1f, 0.4f, 0.1f), null, 0f, new Color(0.6f, 0.2f, 0.02f));
                    WorldKit.Box(turn, at + turn.forward * 0.72f + Vector3.up * 0.15f, turn.rotation * Quaternion.Euler(90, 0, 0), new Vector3(0.18f, 0.03f, 0.18f), p.Glow, PrimitiveType.Cylinder);
                    break;
                }
                case "frost_tower":
                {
                    p.Glow = WorldKit.Toon(new Color(0.7f, 0.92f, 1f), null, 1f, new Color(0.2f, 0.5f, 0.7f));
                    p.Moving = WorldKit.Box(turn, at + Vector3.up * 0.5f, Quaternion.Euler(45, 0, 45), Vector3.one * 0.4f, p.Glow).transform;
                    p.Reload = 1f;
                    break;
                }
                case "tesla_tower":
                {
                    var copper = WorldKit.Toon(new Color(0.75f, 0.45f, 0.2f), null, 2f);
                    WorldKit.Box(turn, at + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0.12f, 0.3f, 0.12f), copper, PrimitiveType.Cylinder);
                    p.Glow = WorldKit.Toon(new Color(1f, 0.95f, 0.6f), null, 0f, new Color(0.8f, 0.75f, 0.4f));
                    p.Moving = WorldKit.Box(turn, at + Vector3.up * 0.72f, Quaternion.identity, Vector3.one * 0.3f, p.Glow, PrimitiveType.Sphere).transform;
                    p.Reload = 1f;
                    break;
                }
                case "holy_tower":
                {
                    p.Glow = WorldKit.Toon(new Color(1f, 0.92f, 0.6f), null, 0f, new Color(0.7f, 0.6f, 0.3f));
                    p.Moving = WorldKit.Box(turn, at + Vector3.up * 0.35f, Quaternion.identity, Vector3.one * 0.35f, p.Glow, PrimitiveType.Sphere).transform;
                    break;
                }
                case "catapult":
                {
                    var wood = WorldKit.Toon(new Color(0.5f, 0.34f, 0.2f), null, 2f);
                    // The arm pivots at the turn point: a bar along the aim with a cup at its end.
                    var pivot = new GameObject("arm").transform;
                    pivot.SetParent(turn, false);
                    pivot.position = at;
                    WorldKit.Box(pivot, at + turn.forward * 0.7f, turn.rotation, new Vector3(0.14f, 0.14f, 1.4f), wood);
                    WorldKit.Box(pivot, at + turn.forward * 1.35f + Vector3.up * 0.08f, turn.rotation, new Vector3(0.35f, 0.12f, 0.35f), wood);
                    p.Moving = pivot;
                    p.Reload = 2f;
                    break;
                }
            }
            return p;
        }

        static bool FindOak(Part p, Transform root, string kind)
        {
            p.Bow = Oak.Find(root, kind + "_bow");
            p.Arm = Oak.Find(root, kind + "_arm");
            p.Fire = Oak.Find(root, kind + "_fire");
            p.Bellows = Oak.Find(root, kind + "_bellows");
            p.Crystal = Oak.Find(root, kind + "_crystal");
            p.Oak = p.Bow != null || p.Arm != null || p.Fire != null || p.Bellows != null || p.Crystal != null;
            if (p.Arm != null) p.ArmRot = p.Arm.localRotation;
            if (p.Fire != null) p.FireScale = p.Fire.localScale;
            if (p.Bellows != null) p.BellowsScale = p.Bellows.localScale;
            if (p.Crystal != null) { p.CrystalRot = p.Crystal.localRotation; p.CrystalScale = p.Crystal.localScale; }
            if (p.Kind == "catapult") p.Reload = 2f; else if (p.Kind == "frost_tower") p.Reload = 1f;
            return p.Oak;
        }

        // The oak parts: the bow turns to the target; the catapult's arm throws up to the top beam on the
        // shot and is wound back down over the reload (resting low, cocked); the fire breathes and flares
        // on a shot while the bellows press; the frost crystal turns and swells as it charges.
        void AnimateOak(Part p, float t, float dt, bool fed)
        {
            float since = t - p.LastShot;
            if (p.Bow != null) p.Bow.rotation = Quaternion.Slerp(p.Bow.rotation, Quaternion.LookRotation(p.Aim), 1f - Mathf.Exp(-12f * dt));
            if (p.Arm != null)
            {
                const float Throw = 0.12f, Top = 100f;
                float up = since < Throw ? since / Throw : 1f - Mathf.Clamp01((since - Throw) / Mathf.Max(0.1f, p.Reload * 0.7f));
                p.Arm.localRotation = p.ArmRot * Quaternion.AngleAxis(Top * up, Vector3.right);
            }
            if (p.Fire != null)
            {
                float flare = since < 0.4f ? 1f - since / 0.4f : 0f;
                float size = (fed ? 0.85f : 0.45f) + 0.1f * Mathf.Sin(t * 9f) + 0.05f * Mathf.Sin(t * 23f) + 0.5f * flare;
                p.Fire.localScale = p.FireScale * size;
                if (fed && since > 0.6f && Random.value < dt * 1.2f) marks.Spawn(GroundMarks.Kind.Smoke, p.Fire.position + Vector3.up * 0.3f, 0.3f, 0.9f, 1.4f, 1.4f, 0.8f, default, 0.9f);
            }
            if (p.Bellows != null)
            {
                float press = since < 0.3f ? Mathf.Sin(since / 0.3f * Mathf.PI) : 0f;
                p.Bellows.localScale = Vector3.Scale(p.BellowsScale, new Vector3(1f, 1f - 0.45f * press, 1f));
            }
            if (p.Crystal != null)
            {
                float charge = fed ? Mathf.Clamp01(since / p.Reload) : 0f;
                p.Crystal.localRotation = p.CrystalRot * Quaternion.Euler(0f, t * 40f, 0f);
                p.Crystal.localScale = p.CrystalScale * (0.85f + 0.3f * charge * charge);
                if (Random.value < dt * 0.8f) marks.Spawn(GroundMarks.Kind.Mist, p.Crystal.position, 0.4f, 0.9f, 1.2f, 1.2f, 0.7f, default, -0.2f);
            }
        }

        void Animate(Part p, float t, float dt, bool night, bool fed)
        {
            if (p.Oak) { AnimateOak(p, t, dt, fed); return; }
            float since = t - p.LastShot;
            // Turn toward the last target (the arm and the nozzle point where the shot went).
            if (p.Kind != "frost_tower" && p.Kind != "tesla_tower" && p.Kind != "holy_tower")
                p.Turn.rotation = Quaternion.Slerp(p.Turn.rotation, Quaternion.LookRotation(p.Aim), 1f - Mathf.Exp(-12f * dt));
            switch (p.Kind)
            {
                case "flame_tower":
                {
                    float hot = since < 0.4f ? 1f : 0.15f + 0.1f * Mathf.Sin(t * 3f);
                    p.Glow.SetColor("_EmissionColor", new Color(1f, 0.4f, 0.05f) * (0.3f + 0.9f * hot));
                    // Smoke from the roof between shots, while it has fuel.
                    if (fed && since > 0.6f && Random.value < dt * 1.2f) marks.Spawn(GroundMarks.Kind.Smoke, p.Turn.position + Vector3.up * 0.3f, 0.3f, 0.9f, 1.4f, 1.4f, 0.8f, default, 0.9f);
                    break;
                }
                case "frost_tower":
                {
                    // Charges over the reload (up and brighter), snaps back on the shot; mist leaks.
                    float charge = fed ? Mathf.Clamp01(since / p.Reload) : 0f;
                    p.Moving.localScale = Vector3.one * (0.3f + 0.2f * charge * charge);
                    p.Moving.Rotate(Vector3.up, 40f * dt, Space.World);
                    p.Glow.SetColor("_EmissionColor", new Color(0.3f, 0.65f, 0.9f) * (0.3f + 0.7f * charge * charge));
                    if (Random.value < dt * 0.8f) marks.Spawn(GroundMarks.Kind.Mist, p.Turn.position, 0.4f, 0.9f, 1.2f, 1.2f, 0.7f, default, -0.2f);
                    break;
                }
                case "tesla_tower":
                {
                    bool dark = since < 0.2f;
                    float charge = fed && !dark ? Mathf.Clamp01((since - 0.2f) / Mathf.Max(0.1f, p.Reload - 0.2f)) : 0f;
                    p.Moving.localScale = Vector3.one * (dark ? 0.2f : 0.25f + 0.2f * charge);
                    p.Glow.SetColor("_EmissionColor", dark ? Color.black : new Color(0.9f, 0.85f, 0.45f) * (0.3f + 0.6f * charge));
                    // Sparks climb the coil in the last part of the charge.
                    if (charge > 0.6f && Random.value < dt * 10f)
                        marks.Spawn(GroundMarks.Kind.Star, p.Turn.position + new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(0.1f, 0.6f), Random.Range(-0.1f, 0.1f)), 0.12f, 0.05f, 0.2f, 0.2f, 0.15f, Vector3.up * 1.5f);
                    break;
                }
                case "holy_tower":
                {
                    // Kept under the glow halo's threshold: a brighter ball blooms to three times its size.
                    float breathe = 0.4f + 0.2f * Mathf.Sin(t * 1.6f);
                    float flare = since < 0.5f ? 1.2f * (1f - since / 0.5f) : 0f;
                    p.Glow.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.45f) * (breathe + flare));
                    p.Moving.localScale = Vector3.one * (0.28f + 0.06f * flare);
                    if (night) marks.Now(GroundMarks.Kind.HolyShaft, p.Turn.position, 0.6f, 0.35f);   // 0.6 wide, 1.8 m: a faint shaft up from the light
                    break;
                }
                case "catapult":
                {
                    // Snap forward in 0.1 s on the shot, then pulled back 60 degrees over the reload.
                    float back = since < 0.1f ? 1f - since / 0.1f : Mathf.Clamp01((since - 0.1f) / Mathf.Max(0.1f, p.Reload - 0.1f));
                    if (!fed && since > p.Reload) back = 1f;
                    p.Moving.localRotation = Quaternion.Euler(-60f * back, 0, 0);
                    // The whole building dips 5 cm on the snap.
                    float dip = since < 0.15f ? -0.05f * (1f - since / 0.15f) : 0f;
                    var wp = p.Turn.position;
                    p.Turn.position = new Vector3(wp.x, p.HomeY + dip, wp.z);
                    break;
                }
            }
        }
    }
}
