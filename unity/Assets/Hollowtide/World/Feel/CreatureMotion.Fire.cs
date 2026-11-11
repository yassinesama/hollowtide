using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Design, 10 Nov (enemy archers, the shield husk, the necromancer; shift-feel): the enemy archer's fire arrow, the
    // husk's shield burning away, and the necromancer's raise (FeelHooks.FireArrow, ShieldBurnt, BossSpecial, EnemyRaised).
    // The bodies on the ground are world's: the real model held on its death frame for the sim's corpse lifetime.
    public sealed partial class CreatureMotion
    {
        // ---- a blow landing on a live creature: it is pushed back away from the blow and comes back. The crowd's
        // own flash and flinch are world's (CrowdRenderer.Hit), the live creatures' white flash too (CreatureLook).
        // The push grows with the damage, a tenth of a metre for a light hit up to a quarter for a heavy one, and
        // the bigger the creature the less it moves.

        const float KnockSeconds = 0.25f;

        void Hit(int enemy, Vector3 from, float damage)
        {
            skinned.Struck(enemy, now);
            if (!rigs.TryGetValue(enemy, out var r) || r.DiedAt >= 0f) return;
            var away = r.Anchor.position - from; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) return;
            float heavy = r.Kind == "golem" || r.Kind == "necromancer" ? 0.4f : 1f;
            r.KnockDir = away.normalized;
            r.KnockSize = Mathf.Lerp(0.1f, 0.25f, Mathf.Clamp01(damage / 60f)) * heavy;
            r.KnockAt = now;
        }

        // The push, in the hips' parent's space: out fast, back slower.
        Vector3 Knock(Rig r)
        {
            float t = (now - r.KnockAt) / KnockSeconds;
            if (t < 0f || t >= 1f) return Vector3.zero;
            float k = t < 0.25f ? t / 0.25f : 1f - Smooth((t - 0.25f) / 0.75f);
            var hips = Get(r, "hips");
            var space = hips != null && hips.T.parent != null ? hips.T.parent : r.Anchor;
            return space.InverseTransformDirection(r.KnockDir) * r.KnockSize * k;
        }

        // ---- a catapult rock coming down (11 Nov, so a catapult hit feels heavier than an arrow): a small shake and a
        // ring of dust thrown out round where it lands, as wide as its splash, at least 0.8 m. In sight only.

        void Landed(int shooter, string projectile, Vector3 at, float splash, float effectSeconds)
        {
            if (projectile != "rock" || !FeelHooks.InSight(at.x, at.z)) return;
            FeelHooks.Shake(0.06f);
            float radius = Mathf.Max(0.8f, splash);
            for (int n = 0; n < 10; n++)
            {
                float a = n * Mathf.PI * 2f / 10f;
                dust.Spawn(new Vector3(at.x + Mathf.Cos(a) * radius, at.y + 0.1f, at.z + Mathf.Sin(a) * radius));
            }
            dust.Spawn(new Vector3(at.x, at.y + 0.1f, at.z));
            FeelClips.Event("catapult_hit");
        }

        // ---- the fire arrow: a glowing shot on a low arc, embers behind it, a burst of flame and smoke on the building

        sealed class Arrow { public GameObject Go; public Vector3 From, To; public float At, Seconds, Arc, NextEmber; }
        readonly List<Arrow> arrows = new List<Arrow>();
        static Material arrowGlow, ringDark;

        void FireArrow(int enemy, int building, Vector3 from, Vector3 to)
        {
            float dist = Vector3.Distance(from, to);
            arrowGlow ??= WorldKit.NoSnow(WorldKit.Toon(new Color(1f, 0.55f, 0.15f), null, 0f, new Color(2.2f, 1.1f, 0.3f)));   // a moving shot: no winter white top
            var go = new GameObject("feel: fire arrow");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = WorldKit.Primitive(PrimitiveType.Cube);
            go.AddComponent<MeshRenderer>().sharedMaterial = arrowGlow;
            go.transform.localScale = new Vector3(0.07f, 0.07f, 0.6f);
            arrows.Add(new Arrow { Go = go, From = from, To = to, At = now, Seconds = Mathf.Clamp(dist / 22f, 0.25f, 0.8f), Arc = dist * 0.12f });
            FeelClips.Event("fire_arrow");
            skinned.Shot(enemy, now);   // the held flaming bolt leaves
            if (rigs.TryGetValue(enemy, out var r)) Snap(r, "fire-arrow", 0.1f);
        }

        void Arrows()
        {
            for (int i = arrows.Count - 1; i >= 0; i--)
            {
                var a = arrows[i];
                float k = (now - a.At) / a.Seconds;
                if (k >= 1f)
                {
                    if (FeelHooks.InSight(a.To.x, a.To.z))
                        for (int n = 0; n < 4; n++)
                        {
                            var spot = a.To + new Vector3(Random.Range(-0.5f, 0.5f), 0.4f + n * 0.25f, Random.Range(-0.5f, 0.5f));
                            fire.Spawn(spot);
                            smoke.Spawn(spot + Vector3.up * 0.4f);
                        }
                    Object.Destroy(a.Go);
                    arrows.RemoveAt(i);
                    continue;
                }
                var p = Vector3.Lerp(a.From, a.To, k) + Vector3.up * a.Arc * 4f * k * (1f - k);
                var ahead = Vector3.Lerp(a.From, a.To, k + 0.02f) + Vector3.up * a.Arc * 4f * (k + 0.02f) * (0.98f - k);
                a.Go.transform.position = p;
                if ((ahead - p).sqrMagnitude > 1e-6f) a.Go.transform.rotation = Quaternion.LookRotation(ahead - p);
                bool seen = FeelHooks.InSight(p.x, p.z);
                if (a.Go.activeSelf != seen) a.Go.SetActive(seen);
                if (seen && now >= a.NextEmber) { embers.Spawn(p); a.NextEmber = now + 0.05f; }
            }
        }

        // ---- the husk's shield burns away: it catches fire, comes off the arm, falls flat and lies a while

        sealed class Falling { public Transform T; public float At; public Vector3 From, Spin; public Quaternion R0; public float NextFlame; }
        readonly List<Falling> fallen = new List<Falling>();
        const float ShieldBurns = 0.8f, ShieldFalls = 0.5f, ShieldLies = 4f;

        void ShieldBurnt(int enemy, Vector3 at)
        {
            if (!rigs.TryGetValue(enemy, out var r) || r.Kind != "shield_husk" || r.ShieldGone) return;
            r.ShieldGone = true;
            FeelClips.Event("shield_burn");
            Snap(r, "shield-burnt", 0.4f);
            if (!r.P.TryGetValue("shield", out var shield) || shield.T == null) return;
            r.P.Remove("shield");
            // A copy falls, the husk's own shield is only hidden (11 Nov: destroying the real one later left a dead
            // renderer in CreatureLook's tint list and the creatures went invisible). The copy is ours to destroy.
            var t = Object.Instantiate(shield.T.gameObject, shield.T.position, shield.T.rotation, parent).transform;
            t.localScale = shield.T.lossyScale;
            t.name = "feel: fallen shield";
            shield.T.gameObject.SetActive(false);
            fallen.Add(new Falling { T = t, At = now, From = t.position, R0 = t.rotation, Spin = r.Anchor.right, NextFlame = now });
        }

        void Fallen()
        {
            for (int i = fallen.Count - 1; i >= 0; i--)
            {
                var f = fallen[i];
                if (f.T == null) { fallen.RemoveAt(i); continue; }
                float t = now - f.At;
                bool seen = FeelHooks.InSight(f.T.position.x, f.T.position.z);
                // Burning on the arm first, then still burning as it drops.
                if (t < ShieldBurns + ShieldFalls && now >= f.NextFlame && seen) { fire.Spawn(f.T.position); f.NextFlame = now + 0.12f; }
                if (t < ShieldBurns) continue;
                float k = Smooth((t - ShieldBurns) / ShieldFalls);
                float ground = WorldKit.ToWorld(f.From.x, f.From.z).y + 0.05f;
                var p = f.From; p.y = Mathf.Lerp(f.From.y, ground, k * k);
                f.T.position = p;
                f.T.rotation = Quaternion.AngleAxis(-90f * k, f.Spin) * f.R0;
                float gone = t - ShieldBurns - ShieldFalls - ShieldLies;
                if (gone > 0f)
                {
                    if (t > ShieldBurns + ShieldFalls + ShieldLies + 1f) { Object.Destroy(f.T.gameObject); fallen.RemoveAt(i); continue; }
                    f.T.position = p + Vector3.down * 0.3f * gone;   // sinks into the ground over a second
                }
                if (seen && t - ShieldBurns - ShieldFalls < 0.6f && now >= f.NextFlame) { smoke.Spawn(f.T.position); f.NextFlame = now + 0.2f; }
            }
        }

        // ---- the necromancer's raise: arms and staff up, a dark ring on the ground at its reach, the bodies stand up

        const float RaiseUp = 0.35f, RaiseHold = 1.4f, RaiseDown = 1.9f;

        void BossSpecial(int enemy, string move, Vector3 at, float radius)
        {
            if (move != "raise") return;
            FeelClips.Event("necro_raise");
            skinned.Raise(enemy, now);
            if (rigs.TryGetValue(enemy, out var r)) { r.RaiseAt = now; Snap(r, "raise", 0.5f); }
            if (!FeelHooks.InSight(at.x, at.z)) return;
            FeelHooks.Shake(0.15f);
            Ring(at, radius);
            for (int n = 0; n < 12; n++)
            {
                float a = n * Mathf.PI * 2f / 12f;
                gloom.Spawn(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius + Vector3.up * 0.1f);
            }
        }

        // A body stands back up where it fell: dark smoke rising round it.
        void Raised(int id, string kind, Vector3 at, int raiser)
        {
            if (!FeelHooks.InSight(at.x, at.z)) return;
            gloom.Spawn(at + Vector3.up * 0.1f);
            gloom.Spawn(at + Vector3.up * 0.6f);
        }

        // (0 to 1) how far into its raise pose the necromancer is: up over RaiseUp, held, down by RaiseDown.
        float RaiseWeight(Rig r)
        {
            float t = now - r.RaiseAt;
            if (t < 0f || t > RaiseDown) return 0f;
            if (t < RaiseUp) return Smooth(t / RaiseUp);
            if (t < RaiseHold) return 1f;
            return 1f - Smooth((t - RaiseHold) / (RaiseDown - RaiseHold));
        }

        // Content's raise pose: both arms up (-165) and 18 degrees out, forearms -10, torso -10, head -15, staff +170 so
        // its head stays up. Walk calls this after the attack: the raise wins over the walk and the melee.
        void RaisePose(Rig r, Dictionary<string, float> pose)
        {
            float k = RaiseWeight(r);
            if (k <= 0f) return;
            keys.Clear(); keys.AddRange(pose.Keys);
            foreach (var key in keys) pose[key] *= 1f - k;
            void Add(string part, float rx) => pose[part] = (pose.TryGetValue(part, out var v) ? v : 0f) + rx * k;
            Add("arm_l", -165f); Add("arm_r", -165f); Add("forearm_l", -10f); Add("forearm_r", -10f);
            Add("torso", -10f); Add("head", -15f); Add("staff", 170f);
        }

        // The arms' outward turn, after Walk has set them about x.
        void RaiseArms(Rig r)
        {
            float k = RaiseWeight(r);
            if (k <= 0f) return;
            var l = Get(r, "arm_l"); var rr = Get(r, "arm_r");
            if (l != null) l.T.localRotation *= Rz(18f * k);
            if (rr != null) rr.T.localRotation *= Rz(-18f * k);
        }

        sealed class RingFx { public GameObject Go; public float At, Radius; }
        readonly List<RingFx> rings = new List<RingFx>();
        static Mesh ringMesh;

        void Ring(Vector3 at, float radius)
        {
            ringMesh ??= MakeRing(0.94f, 48);
            ringDark ??= WorldKit.NoSnow(WorldKit.Toon(new Color(0.18f, 0.05f, 0.26f), null, 0f, new Color(0.35f, 0.08f, 0.55f)));   // flat on the ground: snow would hide it
            var go = new GameObject("feel: raise ring");
            go.transform.SetParent(parent, false);
            go.transform.position = at + Vector3.up * 0.06f;
            go.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = ringDark;
            rings.Add(new RingFx { Go = go, At = now, Radius = radius });
        }

        void Rings()
        {
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var g = rings[i];
                float t = now - g.At;
                if (t > RaiseDown) { Object.Destroy(g.Go); rings.RemoveAt(i); continue; }
                // Grows out to its reach over the arms' rise, holds, and thins away as the arms come down.
                float grow = Mathf.Lerp(0.15f, 1f, Smooth(t / RaiseUp));
                float thin = t < RaiseHold ? 1f : 1f - Smooth((t - RaiseHold) / (RaiseDown - RaiseHold));
                g.Go.transform.localScale = new Vector3(g.Radius * grow, Mathf.Max(0.01f, thin), g.Radius * grow);
            }
        }

        // A flat ring of radius 1 and inner radius inner, facing up.
        static Mesh MakeRing(float inner, int sides)
        {
            var v = new Vector3[sides * 2];
            var tri = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d; v[i * 2 + 1] = d * inner;
                int j = (i + 1) % sides, o = i * 6;
                tri[o] = i * 2; tri[o + 1] = i * 2 + 1; tri[o + 2] = j * 2;
                tri[o + 3] = j * 2; tri[o + 4] = i * 2 + 1; tri[o + 5] = j * 2 + 1;
            }
            var m = new Mesh { name = "feel ring", vertices = v, triangles = tri };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
