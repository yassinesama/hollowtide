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
            if (now - r.KnockAt < 0.05f && r.KnockSize >= PierceShove * 0.35f) return;   // a ballista bolt's shove this moment: keep it
            var away = r.Anchor.position - from; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) return;
            float heavy = Traits(r).Heavy ? 0.4f : 1f;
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
            var hips = Get(r, "hips") ?? Get(r, "body");   // a kite has no hips: its body is what moves
            var space = hips != null && hips.T.parent != null ? hips.T.parent : r.Anchor;
            return space.InverseTransformDirection(r.KnockDir) * r.KnockSize * k;
        }

        // ---- a catapult rock coming down (11 Nov, so a catapult hit feels heavier than an arrow): a small shake and a
        // ring of dust thrown out round where it lands, as wide as its splash, at least 0.8 m. In sight only.

        void Landed(int shooter, string projectile, Vector3 at, float splash, float effectSeconds)
        {
            if (LookTable.ShotF(projectile, "shake", 0f) <= 0f || !FeelHooks.InSight(at.x, at.z)) return;   // a heavy landing ("shake" on its shots row)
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

        // 14 Nov (design's rule, nothing made or destroyed per event): the arrows and the raise rings are no objects, only
        // matrices drawn each frame in one instanced batch each; at most MostArrows arrows fly at once.
        const int MostArrows = 40, MostRings = 6, MostFallen = 8;
        sealed class Arrow { public Vector3 From, To; public float At, Seconds, Arc, NextEmber; }
        readonly List<Arrow> arrows = new List<Arrow>();
        static Material arrowGlow, ringDark;
        InstancedBatch arrowBatch, ringBatch;

        void FireArrow(int enemy, int building, Vector3 from, Vector3 to)
        {
            float dist = Vector3.Distance(from, to);
            if (arrows.Count < MostArrows)
                arrows.Add(new Arrow { From = from, To = to, At = now, Seconds = Mathf.Clamp(dist / 22f, 0.25f, 0.8f), Arc = dist * 0.12f });
            FeelClips.Event("fire_arrow");
            skinned.Shot(enemy, now);   // the held flaming bolt leaves
            if (rigs.TryGetValue(enemy, out var r)) Snap(r, "fire-arrow", 0.1f);
        }

        void Arrows()
        {
            if (arrowBatch == null)
            {
                arrowGlow ??= WorldKit.NoSnow(WorldKit.Toon(new Color(1f, 0.55f, 0.15f), null, 0f, new Color(2.2f, 1.1f, 0.3f)));   // a moving shot: no winter white top
                arrowBatch = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), arrowGlow, false);
            }
            arrowBatch.Clear();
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
                    arrows.RemoveAt(i);
                    continue;
                }
                var p = Vector3.Lerp(a.From, a.To, k) + Vector3.up * a.Arc * 4f * k * (1f - k);
                var ahead = Vector3.Lerp(a.From, a.To, k + 0.02f) + Vector3.up * a.Arc * 4f * (k + 0.02f) * (0.98f - k);
                bool seen = FeelHooks.InSight(p.x, p.z);
                if (!seen) continue;
                var turn = (ahead - p).sqrMagnitude > 1e-6f ? Quaternion.LookRotation(ahead - p) : Quaternion.identity;
                arrowBatch.Add(Matrix4x4.TRS(p, turn, new Vector3(0.07f, 0.07f, 0.6f)));
                if (now >= a.NextEmber) { embers.Spawn(p); a.NextEmber = now + 0.05f; }
            }
            arrowBatch.Draw();
        }

        // ---- the husk's shield burns away: it catches fire, comes off the arm, falls flat and lies a while

        // The fallen shield is no object either (14 Nov): the husk's own shield is only hidden (11 Nov: destroying the
        // real one left a dead renderer in CreatureLook's tint list), and its meshes are drawn where it falls each frame.
        sealed class Falling
        {
            public float At; public Vector3 From, Spin; public Quaternion R0; public Vector3 Size; public float NextFlame;
            public readonly List<(Mesh mesh, Material[] mats, Matrix4x4 local)> Parts = new List<(Mesh, Material[], Matrix4x4)>();
        }
        readonly List<Falling> fallen = new List<Falling>();
        const float ShieldBurns = 0.8f, ShieldFalls = 0.5f, ShieldLies = 4f;

        void ShieldBurnt(int enemy, Vector3 at)
        {
            if (!rigs.TryGetValue(enemy, out var r) || !Traits(r).Shield || r.ShieldGone) return;
            r.ShieldGone = true;
            FeelClips.Event("shield_burn");
            Snap(r, "shield-burnt", 0.4f);
            if (!r.P.TryGetValue("shield", out var shield) || shield.T == null) return;
            r.P.Remove("shield");
            var s = shield.T;
            if (fallen.Count < MostFallen)
            {
                var f = new Falling { At = now, From = s.position, R0 = s.rotation, Size = s.lossyScale, Spin = r.Anchor.right, NextFlame = now };
                // Each part's place inside the shield, without the shield's own scale (Size puts that back).
                var unscaled = Matrix4x4.TRS(s.position, s.rotation, s.lossyScale).inverse;
                foreach (var mf in s.GetComponentsInChildren<MeshFilter>())
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mf.sharedMesh == null || mr == null || !mr.enabled) continue;
                    f.Parts.Add((mf.sharedMesh, mr.sharedMaterials, unscaled * mf.transform.localToWorldMatrix));
                }
                fallen.Add(f);
            }
            s.gameObject.SetActive(false);
        }

        void Fallen()
        {
            for (int i = fallen.Count - 1; i >= 0; i--)
            {
                var f = fallen[i];
                float t = now - f.At;
                if (t > ShieldBurns + ShieldFalls + ShieldLies + 1f) { fallen.RemoveAt(i); continue; }
                var p = f.From; var turn = f.R0;
                if (t >= ShieldBurns)
                {
                    float k = Smooth((t - ShieldBurns) / ShieldFalls);
                    float ground = WorldKit.ToWorld(f.From.x, f.From.z).y + 0.05f;
                    p.y = Mathf.Lerp(f.From.y, ground, k * k);
                    turn = Quaternion.AngleAxis(-90f * k, f.Spin) * f.R0;
                    float gone = t - ShieldBurns - ShieldFalls - ShieldLies;
                    if (gone > 0f) p += Vector3.down * 0.3f * gone;   // sinks into the ground over a second
                }
                if (!FeelHooks.InSight(p.x, p.z)) continue;
                // Burning on the arm first, then still burning as it drops; smoke for a moment once it lies.
                if (t < ShieldBurns + ShieldFalls && now >= f.NextFlame) { fire.Spawn(p); f.NextFlame = now + 0.12f; }
                else if (t >= ShieldBurns + ShieldFalls && t - ShieldBurns - ShieldFalls < 0.6f && now >= f.NextFlame) { smoke.Spawn(p); f.NextFlame = now + 0.2f; }
                var place = Matrix4x4.TRS(p, turn, f.Size);
                foreach (var (mesh, mats, local) in f.Parts)
                    for (int sub = 0; sub < mesh.subMeshCount && sub < mats.Length; sub++)
                        if (mats[sub] != null) Graphics.RenderMesh(new RenderParams(mats[sub]), mesh, sub, place * local);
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

        sealed class RingFx { public Vector3 At; public float Start, Radius; }
        readonly List<RingFx> rings = new List<RingFx>();
        static Mesh ringMesh;

        void Ring(Vector3 at, float radius)
        {
            if (rings.Count < MostRings) rings.Add(new RingFx { At = at + Vector3.up * 0.06f, Start = now, Radius = radius });
        }

        void Rings()
        {
            if (ringBatch == null)
            {
                ringMesh ??= MakeRing(0.94f, 48);
                ringDark ??= WorldKit.NoSnow(WorldKit.Toon(new Color(0.18f, 0.05f, 0.26f), null, 0f, new Color(0.35f, 0.08f, 0.55f)));   // flat on the ground: snow would hide it
                ringBatch = new InstancedBatch(ringMesh, ringDark, false);
            }
            ringBatch.Clear();
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var g = rings[i];
                float t = now - g.Start;
                if (t > RaiseDown) { rings.RemoveAt(i); continue; }
                // Grows out to its reach over the arms' rise, holds, and thins away as the arms come down.
                float grow = Mathf.Lerp(0.15f, 1f, Smooth(t / RaiseUp));
                float thin = t < RaiseHold ? 1f : 1f - Smooth((t - RaiseHold) / (RaiseDown - RaiseHold));
                ringBatch.Add(Matrix4x4.TRS(g.At, Quaternion.identity, new Vector3(g.Radius * grow, Mathf.Max(0.01f, thin), g.Radius * grow)));
            }
            ringBatch.Draw();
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
