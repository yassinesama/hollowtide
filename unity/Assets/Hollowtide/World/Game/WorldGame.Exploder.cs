using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (feel b11895b2, sim rules 54, Yassine: a walking bomb that laughs before it blows): the exploder runs on the ground in the
    // crowd as the bat's body; here its TNT belt rides on it (feel's exploder_tnt, made in the rig's root space, its spark part
    // exploder_tnt_glow flickering). FuseLit (Amount the fuse in seconds): the laugh, drawn as the body shaking and leaning back with
    // the spark racing, over the fuse. Exploded (Amount the blast radius): a fire ball sized to the radius, pale smoke over it and
    // splinters thrown out, the camera shaken; the body is gone the same tick.
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunExploder = PerRun(w => { w.exploderKind = -2; w.bombs.Clear(); });

        int exploderKind = -2;   // the crowd kind whose look row names a "prop" (the TNT belt), found once a run; no kind is named here
        GameObject tntSource;
        sealed class Bomb { public GameObject Tnt; public Transform Glow; public float FuseAt = -1f, FuseLen = 0.9f; public bool Seen; }
        readonly Dictionary<int, Bomb> bombs = new Dictionary<int, Bomb>();
        public static int ExploderBlasts, ExploderFuses;   // checks
        public int ExplodersDrawn => bombs.Count;

        // feel (docs/art/enemies/poses/exploder.json "laugh"): Cheer (arms up) with the head thrown back 28 degrees about the body's right
        // axis, turned side to side 9 degrees about its up axis (12 swings over the clip, feel: 6 a second over Cheer's 2.1 s, a cackle not a sway), and the
        // chest back 10 degrees; baked into the crowd body as its attack clip, played over the fuse.
        // The attack poses a crowd look row may name ("attackPose"): a change laid over the attack clip when the body is baked.
        static readonly Dictionary<string, System.Action<Transform, float>> AttackPoses = new Dictionary<string, System.Action<Transform, float>> { ["laugh"] = LaughPose };

        static void LaughPose(Transform root, float t)
        {
            Transform head = null, chest = null;
            foreach (var b in root.GetComponentsInChildren<Transform>(true))
            {
                var n = b.name.ToLowerInvariant();
                if (head == null && (n == "head" || n.EndsWith(":head") || n.EndsWith("_head"))) head = b;
                if (chest == null && (n == "chest" || n.EndsWith(":chest") || n.EndsWith("_chest") || n == "spine2" || n == "upperchest")) chest = b;
            }
            var right = root.right; var up = root.up;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(-10f, right) * chest.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 12f * 2f * Mathf.PI) * 9f, up) * Quaternion.AngleAxis(-28f, right) * head.rotation;
            if (head == null && t == 0f) Debug.LogWarning("laugh pose: no head bone found, baked as the plain clip");
        }

        // One shake for any big hit: strongest when it happens near the middle of the view, fading toward the edges, nothing when it
        // is well off screen; several add up to the camera's cap. The exploder's blast uses 0.45 over 0.4 s; the ox's charge hit and
        // the ram's blow can use a smaller one.
        public void ShakeAt(Vector3 at, float strength, float seconds)
        {
            var cam = rig != null ? rig.Cam : null;
            if (cam == null) return;
            var v = cam.WorldToViewportPoint(at);
            if (v.z < 0f) return;
            float off = Mathf.Max(Mathf.Abs(v.x - 0.5f), Mathf.Abs(v.y - 0.5f));   // 0 in the middle, 0.5 at the screen's edge
            float k = Mathf.Clamp01(1f - Mathf.Max(0f, off - 0.15f) / 0.6f);      // full in the middle, none a good way off screen
            if (k <= 0f) return;
            rig.AddShake(strength * k, seconds);
        }

        bool ExploderReady()
        {
            if (exploderKind == -2)
            {
                exploderKind = -1;
                var names = runner.Sim.EnemyNames;
                string prop = null;
                for (int i = 0; i < names.Count; i++) if (LookTable.Row(names[i])?["prop"] != null) { exploderKind = i; prop = (string)LookTable.Row(names[i])["prop"]; }
                tntSource = prop != null ? ArtTable.Model(prop) : null;
                if (exploderKind >= 0 && tntSource == null) Debug.LogWarning("exploder: no " + prop + " model in the art table, drawn without its prop");
            }
            return exploderKind >= 0;
        }

        void ExploderEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (!ExploderReady() || !SimIds.IsEnemy(e.Id)) return;
            int s = SimIds.Slot(e.Id);
            if (e.Type == (int)Hollowtide.Game.EventType.FuseLit)
            {
                ExploderFuses++;
                if (bombs.TryGetValue(s, out var b)) { b.FuseAt = Time.time; b.FuseLen = Mathf.Max(0.3f, e.Amount); }
            }
            else
            {
                ExploderBlasts++;
                if (bombs.TryGetValue(s, out var b)) { if (b.Tnt != null) Destroy(b.Tnt); bombs.Remove(s); }
                if (!FogRenderer.Revealed(cur, e.X, e.Y)) return;
                // 01:34 run: next to feel's picture the blast read as a small puff; a fire ball about twice its radius, flying stones.
                float r = Mathf.Max(1.2f, e.Amount) * 2f;
                var at = WorldKit.ToWorld(e.X, e.Y, 0.3f);
                marks.Spawn(GroundMarks.Kind.Fireball, at + Vector3.up * 0.4f, r * 0.5f, r * 1.1f, 0.45f, 1f, 0.5f);
                marks.Spawn(GroundMarks.Kind.FireBurst, WorldKit.ToWorld(e.X, e.Y, 0.05f), r * 0.6f, r * 1.4f, 0.5f, 1f, 0.5f);
                marks.Spawn(GroundMarks.Kind.Scorch, WorldKit.ToWorld(e.X, e.Y, 0.03f), r * 0.9f, r * 0.9f, 6f, 0f, 0.3f);
                for (int i = 0; i < 3; i++) marks.Spawn(GroundMarks.Kind.Smoke, at + Vector3.up * (0.8f + 0.3f * i), r * 0.4f, r * 1.0f, 1.4f, 0.8f, 0.6f, default, 0.9f);
                for (int i = 0; i < 10; i++)
                {
                    float ang = i * 36f + Random.Range(-12f, 12f);
                    var fly = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * Random.Range(2.5f, 4.5f) + Vector3.up * Random.Range(2f, 4f);
                    marks.Spawn(i % 3 == 0 ? GroundMarks.Kind.Bone : GroundMarks.Kind.Chip, at + Vector3.up * 0.4f, 0.32f, 0.2f, 0.9f, 0f, 0.3f, fly);
                }
                // design: the loudest thing on screen. A white-yellow core, a flash on the ground and the walls round it, a harder shake.
                marks.Spawn(GroundMarks.Kind.WarmGlow, at + Vector3.up * 0.6f, r * 0.6f, r * 0.2f, 0.18f, 0f, 0.5f);
                marks.Spawn(GroundMarks.Kind.WarmGlow, WorldKit.ToWorld(e.X, e.Y, 0.08f), r * 2.2f, r * 2.6f, 0.35f, 0f, 0.5f);
                ShakeAt(at, 0.45f, 0.4f);
            }
        }

        void ShowExploders(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            if (!ExploderReady()) return;
            foreach (var b in bombs.Values) b.Seen = false;
            var en = cur.Enemies;
            for (int s = 0; s < en.High; s++)
            {
                if (!en.Alive[s] || en.Kind[s] != exploderKind) continue;
                if (!bombs.TryGetValue(s, out var b))
                {
                    b = new Bomb();
                    if (tntSource != null)
                    {
                        b.Tnt = Instantiate(tntSource, transform, false);
                        b.Tnt.name = "exploder tnt";
                        foreach (var r in b.Tnt.GetComponentsInChildren<Renderer>(true))
                        {
                            var mats = new Material[r.sharedMaterials.Length];
                            bool glow = r.name.EndsWith("_glow");
                            for (int i = 0; i < mats.Length; i++) mats[i] = glow ? WorldKit.Toon(new Color(1f, 0.8f, 0.3f), null, 0f, new Color(2f, 1.3f, 0.4f)) : CreatureLook.FlippedPalette();
                            r.sharedMaterials = mats;
                            if (glow) b.Glow = r.transform;
                        }
                        // The prop is in the rig's own unscaled measures (hood top 2.31); the body is drawn at 0.6 of the crowd's size.
                        // design: the red belt must read from the game camera; drawn half again as big as the body's own.
                        b.Tnt.transform.localScale = Vector3.one * CrowdScale * 0.6f * 1.15f;   // 1.5 (01:58 close-up) made a ring wider than the body
                    }
                    bombs[s] = b;
                }
                b.Seen = true;
                if (b.Tnt == null) continue;
                float x = en.X[s], y = en.Y[s];
                if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
                var facing = WorldKit.Facing(en.Facing[s]);
                var pos = WorldKit.ToWorld(x, y);
                float t = Time.time, bob = 0.03f * Mathf.Abs(Mathf.Sin(t * 9f + s));   // the run's bounce
                var rot = facing;
                if (b.FuseAt >= 0f)
                {
                    // The laugh: leaning back and shaking side to side over the fuse, faster as it burns.
                    float u = Mathf.Clamp01((t - b.FuseAt) / b.FuseLen);
                    rot = facing * Quaternion.Euler(-10f * Mathf.Min(1f, u * 4f), 9f * Mathf.Sin(t * 6f * Mathf.PI * 2f * 0.5f), 0f);
                    bob = 0.04f * Mathf.Abs(Mathf.Sin(t * 20f));
                }
                b.Tnt.transform.SetPositionAndRotation(pos + Vector3.up * bob, rot);
                b.Tnt.SetActive(FogRenderer.Revealed(cur, x, y));
                if (b.Glow != null)
                {
                    float speed = b.FuseAt >= 0f ? 30f : 12f;
                    b.Glow.localScale = Vector3.one * (1.6f + 0.8f * Mathf.Abs(Mathf.Sin(t * speed + s)));   // a bigger spark (design)
                }
            }
            List<int> gone = null;
            foreach (var kv in bombs) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null) foreach (var s in gone) { if (bombs[s].Tnt != null) Destroy(bombs[s].Tnt); bombs.Remove(s); }
        }
    }
}
