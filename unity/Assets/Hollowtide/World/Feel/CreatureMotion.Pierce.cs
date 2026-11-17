using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The great ballista's bolt going through flyers (17 Nov, Yassine: "a big arrow ... that pierce and have some animation
    // of piercing"; world's FeelHooks.Pierced and BoltRest on sim's chain). On each body: a jolt, a live creature shoved
    // 0.45 m along the bolt's line and back (the knock), a burst of pale wood splinters thrown on along the line, a puff of
    // dust; where the bolt comes to rest, a puff on the ground. The bolt itself, flying on through and stuck in the ground,
    // is world's. The crowd's bats are world's bodies: they are shoved through FeelHooks.CrowdShove (world's curve), their
    // drop is their death.
    // Design's rule (14 Nov): no objects per event. Splinters are points in one instanced batch, the dust is the pooled puffs.
    public sealed partial class CreatureMotion
    {
        const float PierceShove = 0.45f, ChipLife = 0.35f, BoltHeight = 2.9f;
        const int ChipsPerBody = 7, MostChips = 70;
        struct Chip { public Vector3 Pos, Vel, Spin; public float At; }
        readonly List<Chip> chips = new List<Chip>(MostChips);
        readonly Dictionary<int, Vector3> lastPierce = new Dictionary<int, Vector3>();   // shooter: the last body this bolt went through
        InstancedBatch chipBatch;
        static Material chipMat;

        // The bolt's line into this body: from the body before it in the chain, else from the tower's bow.
        Vector3 BoltLine(int place, int shooter, Vector3 hit)
        {
            Vector3 from;
            if (place > 0 && lastPierce.TryGetValue(shooter, out var prev)) from = prev;
            else
            {
                var tower = FeelHooks.Building(shooter);
                from = tower != null ? tower.position + Vector3.up * BoltHeight : hit + Vector3.back;
            }
            lastPierce[shooter] = hit;
            var d = hit - from;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }

        void Pierced(int enemy, int place, int shooter, Vector3 hit)
        {
            var dir = BoltLine(place, shooter, hit);
            if (rigs.TryGetValue(enemy, out var r) && r.DiedAt < 0f)
            {
                float heavy = r.Kind == "golem" || r.Kind == "necromancer" ? 0.4f : 1f;
                r.KnockDir = dir; r.KnockSize = PierceShove * heavy; r.KnockAt = now;
            }
            else FeelHooks.CrowdShove(enemy, dir, PierceShove, KnockSeconds);   // a crowd body (a bat): world's curve, out and back
            if (!FeelHooks.InSight(hit.x, hit.z)) return;
            if (chipBatch == null)
            {
                chipMat ??= WorldKit.Toon(new Color(0.93f, 0.78f, 0.5f), null, 0f, new Color(0.3f, 0.22f, 0.1f));
                chipBatch = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), chipMat, false);
            }
            var side = Vector3.Cross(dir, Vector3.up);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
            var up = Vector3.Cross(side, dir);
            for (int i = 0; i < ChipsPerBody && chips.Count < MostChips; i++)
            {
                var vel = dir * Random.Range(2f, 4.5f) + side * Random.Range(-1.6f, 1.6f) + up * Random.Range(-0.5f, 2f);
                chips.Add(new Chip { Pos = hit, Vel = vel, Spin = Random.insideUnitSphere * 900f, At = now });
            }
            dust.Spawn(hit);
            FeelClips.Event("ballista_pierce");
        }

        void BoltRest(int shooter, Vector3 ground, bool flyerWasLast)
        {
            lastPierce.Remove(shooter);
            if (FeelHooks.InSight(ground.x, ground.z)) dust.Spawn(ground + Vector3.up * 0.05f);
        }

        // Splinters fly on, fall and spin, shrinking a little; drawn in one batch.
        void Chips(float dt)
        {
            if (chipBatch == null) return;
            chipBatch.Clear();
            for (int i = chips.Count - 1; i >= 0; i--)
            {
                var c = chips[i];
                float t = now - c.At;
                if (t > ChipLife || t < 0f) { chips.RemoveAt(i); continue; }
                c.Vel += Vector3.down * 9f * dt;
                c.Pos += c.Vel * dt;
                chips[i] = c;
                chipBatch.Add(Matrix4x4.TRS(c.Pos, Quaternion.Euler(c.Spin * t), new Vector3(0.035f, 0.035f, 0.13f) * (1f - 0.5f * t / ChipLife)));
            }
            chipBatch.Draw();
        }
    }
}
