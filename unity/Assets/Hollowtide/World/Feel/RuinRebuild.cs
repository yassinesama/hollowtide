using UnityEngine;

namespace Hollowtide.World
{
    // 18 Nov (design): a wall ruin built up again (sim RuinRestored, through FeelHooks.RuinRestored) gets a small puff of dust
    // where the piece rose, a ring of dust on the ground, and a few stones or wood chips flying in toward it, the break played
    // backwards. Small: walls are rebuilt in runs, and a run of puffs must not cover the field.
    public sealed class RuinRebuild
    {
        readonly HitEffects dust;
        const float ChipFly = 1.6f;

        public RuinRebuild(Transform parent)
        {
            var go = new GameObject("feel: rebuild dust");
            go.transform.SetParent(parent, false);
            dust = go.AddComponent<HitEffects>();
            dust.Color = new Color(0.72f, 0.66f, 0.56f, 0.8f); dust.Size = 0.28f; dust.Reach = 1.1f; dust.Fall = 0.6f; dust.Life = 0.55f;
        }

        public void Restored(int id, string kind, Vector3 at)
        {
            if (!FeelHooks.InSight(at.x, at.z)) return;
            dust.Spawn(at + Vector3.up * 0.35f);
            var marks = FeelHooks.Marks;
            if (marks == null) return;
            marks.Spawn(GroundMarks.Kind.DustRing, at + Vector3.up * 0.02f, 0.4f, 1.3f, 0.5f, 0f, 0.4f);
            bool wood = kind == "palisade" || kind == "plank" || (kind != null && kind.StartsWith("gate") && kind != "gate_stone" && kind != "gate_reinforced");
            for (int k = 0; k < 5; k++)
            {
                float a = k * Mathf.PI * 2f / 5f + Random.Range(-0.3f, 0.3f);
                var from = at + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * 0.9f;
                var fly = (at - from).normalized * ChipFly + Vector3.up * 1.4f;     // in toward the piece and up, as if it gathered them
                marks.Spawn(wood ? GroundMarks.Kind.Bone : GroundMarks.Kind.Chip, from, 0.12f, 0.08f, 0.45f, 0f, 0.25f, fly);
            }
        }
    }
}
