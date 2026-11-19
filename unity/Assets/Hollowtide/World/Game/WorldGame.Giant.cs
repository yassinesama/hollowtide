using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov night (feel 903dc2a3, Yassine: the shield husk as a 3.8 m bone giant with the shield raised overhead in one hand and a bone
    // club that smashes walls): drawn from feel's pose table. Walking: 8 poses over 2.2 s paced by the ground covered, the club on the
    // shoulder. DomeUp: plants the club and lifts the shield (0.35 + 0.35 s) and holds it high while the dome stands; DomeDown: lowers it
    // (0.4 s). A blow (AttackWindup over the sim's wind up, EnemyStruck at contact): wind up, over the head, lands on the wall (a spark at
    // the club's skull face), recovers; under the dome the left arm and shield stay high (feel's mix). The shield face glows brighter
    // while the dome stands; a burnt shield (ShieldGone) is hidden.
    public sealed partial class WorldGame
    {
        const string GiantKind = "shield_husk";
        // 19 Nov night (design, batch 24): the giant's posing is not proven yet (unity/tools/pose_check.py must match feel's points
        // first). Until then it is drawn in feel's rest pose, the shield and club where the model holds them, walking with a bob and
        // leaning into its blow; the dome, the shield glow and the burnt shield still work. Set true once pose_check passes.
        // 19 Nov night: pose_check matches feel's points within 1 cm on part axes (cc50836d, the real grip), so posed again.
        const bool GiantPosed = true;
        PosedLook giantLook; int giantKind = -2; Material giantBody;
        sealed class Giant
        {
            public PosedLook.Body Body; public Transform Shield; public Renderer ShieldGlow; public Material GlowMat;
            public float WalkPhase; public Vector2 Last; public bool Seen;
            public float DomeAt = -1f, DomeDownAt = -1f; public bool DomeUp;
            public float WindAt = -1f, WindLen = 1f, StruckAt = -1f; public float Lift;
        }
        readonly Dictionary<int, Giant> giants = new Dictionary<int, Giant>();
        public int GiantsDrawn => giants.Count;
        // Where one of the first drawn giant's parts is now (its joint: for shield and club, the wrist, the fist round the grip).
        public Vector3? GiantPartAt(string part)
        {
            foreach (var g in giants.Values) { var t = giantLook.Part(g.Body, "shield_husk_" + part); if (t != null) return t.position; }
            return null;
        }
        public static int GiantSmashes, GiantRaises;   // checks
        static readonly string[] GiantWalk = { "walk_0.000", "walk_0.275", "walk_0.550", "walk_0.825", "walk_1.100", "walk_1.375", "walk_1.650", "walk_1.925" };
        static bool LeftSide(string part) => part.EndsWith("_arm_l") || part.EndsWith("_forearm_l") || part.EndsWith("_shield") || part.EndsWith("_shield_glow");

        bool GiantReady()
        {
            if (giantKind == -2)
            {
                giantKind = -1;
                var names = runner.Sim.EnemyNames;
                for (int i = 0; i < names.Count; i++) if (names[i] == GiantKind) giantKind = i;
                if (giantKind >= 0)
                {
                    giantLook = PosedLook.Load(GiantKind);
                    if (giantLook == null) giantKind = -1;
                    else
                    {
                        giantBody = WorldKit.Toon(Color.white, Oak.Picture("creature_palette"), 2f);
                        if (crowd != null) { crowd.SkipKinds ??= new HashSet<int>(); crowd.SkipKinds.Add(giantKind); }
                    }
                }
            }
            return giantKind >= 0;
        }

        void GiantEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (!GiantReady() || !SimIds.IsEnemy(e.Id)) return;
            int s = SimIds.Slot(e.Id);
            if (s < 0 || s >= cur.Enemies.High || cur.Enemies.Kind[s] != giantKind || !giants.TryGetValue(s, out var g)) return;
            if (e.Type == 68) { g.DomeUp = true; g.DomeAt = Time.time; GiantRaises++; }
            else if (e.Type == 69) { g.DomeUp = false; g.DomeDownAt = Time.time; }
            else if (e.Type == EventTypes.AttackWindup) { g.WindAt = Time.time; g.WindLen = Mathf.Max(0.3f, e.Other / 20f); g.StruckAt = -1f; }
            else if (e.Type == Hollowtide.Core.CoreEvents.EnemyStruck)
            {
                g.StruckAt = Time.time; GiantSmashes++;
                var club = giantLook.Part(g.Body, "shield_husk_club");
                if (club != null && FogRenderer.Revealed(cur, e.X, e.Y))
                {
                    var face = club.TransformPoint(new Vector3(0f, 1.90f, 0.45f));
                    marks.Spawn(GroundMarks.Kind.Spark, face, 0.9f, 1.2f, 0.9f, 0.5f, 0.25f);
                    dusts?.Spawn(face);
                    ShakeAt(face, 0.12f, 0.25f);
                }
            }
        }

        void ShowGiants(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            if (!GiantReady()) return;
            foreach (var g in giants.Values) g.Seen = false;
            var en = cur.Enemies;
            for (int s = 0; s < en.High; s++)
            {
                if (!en.Alive[s] || en.Kind[s] != giantKind) continue;
                if (!giants.TryGetValue(s, out var g))
                {
                    g = new Giant { Body = giantLook.Make(transform, giantBody, WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f))), Last = new Vector2(en.X[s], en.Y[s]) };
                    g.Shield = giantLook.Part(g.Body, "shield_husk_shield");
                    // Feet on the ground whatever the model's own root (the table measures from the feet, the model may not).
                    { float low = float.MaxValue; var r0 = g.Body.Root.transform.position.y; foreach (var r in g.Body.Root.GetComponentsInChildren<Renderer>(true)) low = Mathf.Min(low, r.bounds.min.y); if (low < float.MaxValue) g.Lift = r0 - low; }
                    Debug.Log($"giant: lifted {g.Lift:0.00} m to stand on the ground, posed {GiantPosed}");
                    foreach (var r in g.Body.Root.GetComponentsInChildren<Renderer>(true))
                        if (r.name.EndsWith("shield_glow")) { g.ShieldGlow = r; g.GlowMat = new Material(r.sharedMaterial); r.sharedMaterial = g.GlowMat; }
                    giants[s] = g;
                }
                g.Seen = true;
                float x = en.X[s], y = en.Y[s];
                if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
                var now2 = new Vector2(x, y); float moved = Vector2.Distance(now2, g.Last); g.Last = now2;
                float t = Time.time;
                // The shield arm: raised over the dome's life, else carried.
                string la, lb; float lk;
                if (g.DomeUp)
                {
                    float u = t - g.DomeAt;
                    if (u < 0.35f) { la = "walk_0.000"; lb = "raise_plants_lifts"; lk = u / 0.35f; }
                    else if (u < 0.7f) { la = "raise_plants_lifts"; lb = "raise_held_high"; lk = (u - 0.35f) / 0.35f; }
                    else { la = "raise_held_high"; lb = null; lk = 0f; }
                }
                else if (g.DomeDownAt >= 0f && t - g.DomeDownAt < 0.8f)
                {
                    float u = t - g.DomeDownAt;
                    if (u < 0.4f) { la = "raise_held_high"; lb = "raise_lowers"; lk = u / 0.4f; } else { la = "raise_lowers"; lb = "walk_0.000"; lk = (u - 0.4f) / 0.4f; }
                }
                else { la = null; lb = null; lk = 0f; }
                // The body and club arm: a blow, the raise (both hands busy only while lifting), or the walk.
                string a, b; float k;
                if (g.WindAt >= 0f && (g.StruckAt < 0f || t - g.StruckAt < 0.5f + 0.4f))
                {
                    if (g.StruckAt < 0f)
                    {
                        float u = (t - g.WindAt) / g.WindLen;
                        if (u < 0.75f) { a = "walk_0.000"; b = "smash_wind_up"; k = u / 0.75f; } else { a = "smash_wind_up"; b = "smash_over_the_head"; k = Mathf.Clamp01((u - 0.75f) / 0.25f); }
                    }
                    else
                    {
                        float v = t - g.StruckAt;
                        if (v < 0.12f) { a = "smash_over_the_head"; b = "smash_lands_on_the_wall"; k = v / 0.12f; }
                        else if (v < 0.5f) { a = "smash_lands_on_the_wall"; b = "smash_recovers"; k = (v - 0.12f) / 0.38f; }
                        else { a = "smash_recovers"; b = "walk_0.000"; k = Mathf.Clamp01((v - 0.5f) / 0.4f); }
                    }
                }
                else if (la != null && la.StartsWith("raise") && !g.DomeUp == false && t - g.DomeAt < 0.7f) { a = la; b = lb; k = lk; }
                else
                {
                    g.WindAt = -1f;
                    g.WalkPhase = (g.WalkPhase + moved / 1.2f / 2.2f) % 1f;
                    float f = g.WalkPhase * GiantWalk.Length; int i0 = Mathf.FloorToInt(f) % GiantWalk.Length;
                    a = GiantWalk[i0]; b = GiantWalk[(i0 + 1) % GiantWalk.Length]; k = f - Mathf.Floor(f);
                }
                k = k * k * (3f - 2f * k); lk = lk * lk * (3f - 2f * lk);
                g.Body.Root.transform.SetPositionAndRotation(WorldKit.ToWorld(x, y), WorldKit.Facing(en.Facing[s]));
                g.Body.Root.SetActive(FogRenderer.Revealed(cur, x, y));
                EnemyPresence.Show(s, g.Body.Root);
                if (GiantPosed)
                {
                    g.Body.Root.transform.position += giantLook.TableOffset;   // the table's frame stands on the ground; the model's root sits at the hips
                    if (la != null) giantLook.PoseMix(g.Body, a, b, k, LeftSide, la, lb, lk);
                    else giantLook.Pose(g.Body, a, b, k);
                }
                else
                {
                    // Rest pose: a heavy bob twice per stride, a sway, and a lean forward into the blow (0 to 18 degrees).
                    float lean = 0f;
                    if (g.WindAt >= 0f) lean = g.StruckAt < 0f ? -8f * Mathf.Clamp01((t - g.WindAt) / g.WindLen) : 18f * Mathf.Clamp01(1f - (t - g.StruckAt) / 0.9f);
                    float bob = 0.08f * Mathf.Abs(Mathf.Sin(g.WalkPhase * Mathf.PI * 2f)), sway = 3f * Mathf.Sin(g.WalkPhase * Mathf.PI * 2f);
                    var root = g.Body.Root.transform;
                    root.position += Vector3.up * (g.Lift + bob);
                    root.rotation = root.rotation * Quaternion.Euler(lean, 0f, sway);
                }
                bool shieldGone = en.ShieldGone != null && s < en.ShieldGone.Length && en.ShieldGone[s];
                if (g.Shield != null && g.Shield.gameObject.activeSelf == shieldGone) g.Shield.gameObject.SetActive(!shieldGone);
                if (g.GlowMat != null) g.GlowMat.SetColor("_EmissionColor", new Color(0.4f, 0.8f, 1.3f) * (g.DomeUp ? 2.6f : 1f));
            }
            List<int> gone = null;
            foreach (var kv in giants) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null) foreach (var s in gone) { EnemyPresence.Release(s, giants[s].Body.Root); giants.Remove(s); }
        }
    }
}
