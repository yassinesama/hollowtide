using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (feel aeb42215): the bone drakeling, a small flying bone dragon that comes with the bats, drawn from feel's pose table
    // (pose_check: matches the part axes rule within 2 cm). Flying: the 8 fly poses over one 0.9 s beat, lifted DrakelingFlies metres
    // with a small rise on each beat. An attack (AttackWindup) runs feel's order: hovers 0.3 s, dives 0.35 s (dropping toward its
    // target), bites 0.12 s, back to flying 0.3 s. Glow parts lit blue (core, eyes, throat fire).
    public sealed partial class WorldGame
    {
        const string DrakelingKind = "bone_drakeling";
        const float DrakelingFlies = 3f, DrakelingBeat = 0.9f, DrakelingDiveDrop = 1.6f;
        PosedLook drakeLook; int drakeKind = -2; Material drakeBody, drakeGlow;
        sealed class Drake { public PosedLook.Body Body; public float Phase, AttackAt = -1f; public bool Seen; }
        readonly Dictionary<int, Drake> drakes = new Dictionary<int, Drake>();
        public int DrakelingsDrawn => drakes.Count;
        public static int DrakelingAttacks;
        static readonly string[] DrakeFly = { "fly_0.000", "fly_0.113", "fly_0.225", "fly_0.338", "fly_0.450", "fly_0.562", "fly_0.675", "fly_0.787" };

        bool DrakeReady()
        {
            if (drakeKind == -2)
            {
                drakeKind = -1;
                var names = runner.Sim.EnemyNames;
                for (int i = 0; i < names.Count; i++) if (names[i] == DrakelingKind) drakeKind = i;
                if (drakeKind >= 0)
                {
                    drakeLook = PosedLook.Load(DrakelingKind);
                    if (drakeLook == null) drakeKind = -1;
                    else
                    {
                        drakeBody = new Material(CreatureLook.FlippedPalette());
                        drakeGlow = WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f));
                        if (crowd != null) { crowd.SkipKinds ??= new HashSet<int>(); crowd.SkipKinds.Add(drakeKind); }
                    }
                }
            }
            return drakeKind >= 0;
        }

        void DrakelingEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (!DrakeReady() || !SimIds.IsEnemy(e.Id)) return;
            if (!drakes.TryGetValue(SimIds.Slot(e.Id), out var d)) return;
            if (e.Type == EventTypes.AttackWindup) { d.AttackAt = Time.time; DrakelingAttacks++; }
        }

        void ShowDrakelings(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            if (!DrakeReady()) return;
            foreach (var d in drakes.Values) d.Seen = false;
            var en = cur.Enemies;
            float t = Time.time;
            for (int s = 0; s < en.High; s++)
            {
                if (!en.Alive[s] || en.Kind[s] != drakeKind) continue;
                if (!drakes.TryGetValue(s, out var d)) { d = new Drake { Body = drakeLook.Make(transform, drakeBody, drakeGlow), Phase = (s * 0.37f) % 1f }; drakes[s] = d; }
                d.Seen = true;
                float x = en.X[s], y = en.Y[s];
                if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
                d.Phase = (d.Phase + Time.deltaTime / DrakelingBeat) % 1f;
                string a, b; float k; float drop = 0f;
                float v = d.AttackAt >= 0f ? t - d.AttackAt : 99f;
                if (v < 0.3f) { a = DrakeFly[0]; b = "attack_hovers"; k = v / 0.3f; }
                else if (v < 0.65f) { a = "attack_hovers"; b = "attack_dives"; k = (v - 0.3f) / 0.35f; drop = k; }
                else if (v < 0.77f) { a = "attack_dives"; b = "attack_bites"; k = (v - 0.65f) / 0.12f; drop = 1f; }
                else if (v < 1.07f) { a = "attack_bites"; b = DrakeFly[0]; k = (v - 0.77f) / 0.3f; drop = 1f - k; }
                else
                {
                    d.AttackAt = -1f;
                    float f = d.Phase * DrakeFly.Length; int i0 = Mathf.FloorToInt(f) % DrakeFly.Length;
                    a = DrakeFly[i0]; b = DrakeFly[(i0 + 1) % DrakeFly.Length]; k = f - Mathf.Floor(f);
                }
                // A small rise on each beat (the poses carry it too) and the dive's drop toward what it bites.
                float h = DrakelingFlies + 0.12f * Mathf.Sin(d.Phase * Mathf.PI * 2f) - DrakelingDiveDrop * drop;
                d.Body.Root.transform.SetPositionAndRotation(WorldKit.ToWorld(x, y, h), WorldKit.Facing(en.Facing[s]));
                d.Body.Root.transform.position += d.Body.Root.transform.rotation * drakeLook.TableOffset;
                d.Body.Root.SetActive(FogRenderer.Revealed(cur, x, y));
                drakeLook.Pose(d.Body, a, b, k);
            }
            List<int> gone = null;
            foreach (var kv in drakes) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null) foreach (var s in gone) { Destroy(drakes[s].Body.Root); drakes.Remove(s); }
        }
    }
}
