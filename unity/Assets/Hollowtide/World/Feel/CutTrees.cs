using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Trees that took a hit, drawn here instead of by the world (FeelHooks.NodesDrawnByFeel). After the
    // first hit the tree is in two: a stump and its top half lying beside it, inside the tree's tile.
    // Each hit shortens the fallen half, and when the tree is dry only the stump is left. Left alone, a
    // sapling grows from the stump while the fallen half goes, and at full size the world's whole tree
    // comes back. Only touched trees are here; they are drawn instanced, no object per tree.
    // 18 Nov (design, world): when feel's tree set is in the art table, a tree falls as the model it stood as. A pine
    // (WorldGame.IsPine) falls as tree_conifer, a leafy one as the same leafy shape (LeafyStamp picks it from the node id, as
    // the world does) in the same season colours. The stump is tree_stump, and the sapling regrows as that same tree.
    public sealed class CutTrees
    {
        // The leaves now, as the world draws the standing trees: autumn progress, autumn, winter. World sets it; without it,
        // the season's name alone (half way through autumn).
        public static System.Func<(float p, bool autumn, bool winter)> LeafNow;
        // feel's set: the lying tree's length when whole, the standing sizes the world uses (pine 3.8, leafy 3.4, stump 0.6).
        const float LyingLength = 1.3f, PineHeight = 3.8f, LeafyHeight = 3.4f, StumpModel = 0.6f;
        // The stump is the trunk's width and knee high on the worker.
        const float StumpRadius = 0.14f, StumpHeight = 0.42f;
        // The fallen half: a log as thick as the stump with a little green crown at its far end.
        const float LogLength = 0.9f, CrownLength = 0.65f, LogRadius = 0.15f;
        // How far behind the stump the fallen half starts, and how far beside it, so it stays in the tile.
        const float FallenBack = 0.3f, FallenSide = 0.35f;
        const float SmallestFallen = 0.3f;
        // The crown is taken first: it is gone once this share of the tree is left.
        const float CrownGoneAt = 0.35f;
        // Seconds without a hit before a tree counts as left alone.
        const float LeftAlone = 3f;

        sealed class Cut { public Vector3 At, Fall; public float Low = 1f, WorkedAt; public bool Dry; }
        readonly Dictionary<int, Cut> cuts = new Dictionary<int, Cut>();
        readonly List<int> done = new List<int>();
        ModelStamp fallen, sapling;
        InstancedBatch bark, top;
        bool feelSet;
        ModelStamp pineLying, pineSapling, stumpModel;
        LeafyStamp leafyLying, leafySapling;

        // A hit from a spot (the camp or the hero): the half falls along a tile diagonal, the only
        // direction with room for it, sideways away from that spot and always north, away from the
        // usual camera, so it never lies between the camera and the worker.
        public void Hit(int node, Vector3 from)
        {
            if (cuts.TryGetValue(node, out var known)) { known.WorkedAt = Time.time; known.Dry = false; return; }
            if (!LookTable.NodeIs(FeelHooks.NodeKind(node), "trees")) return;
            var root = FeelHooks.Node(node);
            if (root == null) return;
            var away = root.position - from;
            var fall = new Vector3(away.x >= 0f ? 1f : -1f, 0f, 1f).normalized;
            cuts[node] = new Cut { At = root.position, Fall = fall, WorkedAt = Time.time };
            FeelHooks.NodesDrawnByFeel.Add(node);
        }

        // A new run: every id is stale. The world already emptied NodesDrawnByFeel.
        public void Clear() => cuts.Clear();

        public void Worked(int node) { if (cuts.TryGetValue(node, out var c)) c.WorkedAt = Time.time; }

        public void Dried(int node) { if (cuts.TryGetValue(node, out var c)) { c.Dry = true; c.Low = 0f; } }

        void Make()
        {
            var tex = ArtTable.Texture("hexagons_medieval");
            fallen = new ModelStamp("Hex/tree_single_A", tex, Color.white, CrownLength, true);
            sapling = new ModelStamp("Hex/tree_single_A", tex, Color.white, 3.6f, true);
            var cylinder = WorldKit.Primitive(PrimitiveType.Cylinder);
            bark = new InstancedBatch(cylinder, WorldKit.Toon(new Color(0.42f, 0.28f, 0.17f), null, 2f), true);
            top = new InstancedBatch(cylinder, WorldKit.Toon(new Color(0.86f, 0.7f, 0.48f), null, 2f), false);
            feelSet = Oak.Has("tree_conifer") && Oak.Has("tree_leafy") && Oak.Has("tree_stump");
            if (!feelSet) return;
            var pal = Oak.Picture("oak_palette");
            pineLying = new ModelStamp("tree_conifer", pal, Color.white, LyingLength, true);
            pineSapling = new ModelStamp("tree_conifer", pal, Color.white, PineHeight, true);
            stumpModel = new ModelStamp("tree_stump", pal, Color.white, StumpModel, true);
            leafyLying = new LeafyStamp(LyingLength);
            leafySapling = new LeafyStamp(LeafyHeight);
            if (!leafyLying.Ready || !leafySapling.Ready) feelSet = false;
        }

        static (float p, bool autumn, bool winter) Leaves()
        {
            if (LeafNow != null) return LeafNow();
            string season = FeelHooks.Season ?? "";
            bool autumn = season.Equals("autumn", System.StringComparison.OrdinalIgnoreCase) || season.Equals("fall", System.StringComparison.OrdinalIgnoreCase);
            return (0.5f, autumn, season.Equals("winter", System.StringComparison.OrdinalIgnoreCase));
        }

        public void Show(Rect view)
        {
            if (cuts.Count == 0) return;
            if (fallen == null) Make();
            fallen.Clear(); sapling.Clear(); bark.Clear(); top.Clear();
            if (feelSet) { pineLying.Clear(); pineSapling.Clear(); stumpModel.Clear(); leafyLying.Clear(); leafySapling.Clear(); }
            var leaves = feelSet ? Leaves() : default;
            done.Clear();
            foreach (var pair in cuts)
            {
                var c = pair.Value;
                if (FeelHooks.Node(pair.Key) == null) { done.Add(pair.Key); continue; }
                float left = FeelHooks.NodeLeft(pair.Key);
                bool worked = Time.time - c.WorkedAt < LeftAlone;
                if (worked) c.Low = Mathf.Min(c.Low, left);
                if (!worked && left >= 0.999f) { FeelHooks.NodesDrawnByFeel.Remove(pair.Key); done.Add(pair.Key); continue; }
                if (!view.Contains(new Vector2(c.At.x, c.At.z))) continue;

                float growth = worked || c.Low >= 0.999f ? 0f : Mathf.Clamp01((left - c.Low) / (1f - c.Low));
                float keep = c.Dry ? 0f : (worked ? left : c.Low) * (1f - growth);

                var side = new Vector3(c.Fall.z, 0f, -c.Fall.x);
                if (feelSet) { ShowFeel(pair.Key, c, keep, growth, side, leaves); continue; }

                var stump = new Vector3(2f * StumpRadius, StumpHeight / 2f, 2f * StumpRadius);
                bark.Add(Matrix4x4.TRS(c.At + Vector3.up * StumpHeight / 2f, Quaternion.identity, stump));
                top.Add(Matrix4x4.TRS(c.At + Vector3.up * (StumpHeight + 0.01f), Quaternion.identity, new Vector3(1.8f * StumpRadius, 0.01f, 1.8f * StumpRadius)));

                if (keep > 0.03f)
                {
                    float length = LogLength * Mathf.Lerp(SmallestFallen, 1f, keep);
                    var along = Quaternion.FromToRotation(Vector3.up, c.Fall);
                    var start = c.At - c.Fall * FallenBack + side * FallenSide + Vector3.up * LogRadius;
                    bark.Add(Matrix4x4.TRS(start + c.Fall * length / 2f, along, new Vector3(2f * LogRadius, length / 2f, 2f * LogRadius)));
                    top.Add(Matrix4x4.TRS(start - c.Fall * 0.01f, along, new Vector3(1.8f * LogRadius, 0.01f, 1.8f * LogRadius)));
                    float crown = Mathf.Clamp01((keep - CrownGoneAt) / (1f - CrownGoneAt));
                    if (crown > 0f) fallen.Add(Matrix4x4.TRS(start + c.Fall * (length - 0.08f), along, Vector3.one * crown));
                }
                if (growth > 0f)
                    sapling.Add(Matrix4x4.TRS(c.At - side * FallenSide, Quaternion.identity, Vector3.one * Mathf.Lerp(0.12f, 1f, growth)));
            }
            foreach (var id in done) cuts.Remove(id);
            fallen.Draw(); sapling.Draw(); bark.Draw(); top.Draw();
            if (feelSet) { pineLying.Draw(); pineSapling.Draw(); stumpModel.Draw(); leafyLying.Draw(); leafySapling.Draw(); }
        }

        // feel's set: the stump model; the same tree lying along the fall, shorter with each hit, a bare log once its crown is
        // taken; the same tree growing back beside the stump.
        void ShowFeel(int node, Cut c, float keep, float growth, Vector3 side, (float p, bool autumn, bool winter) leaves)
        {
            bool pine = WorldGame.IsPine(node);
            stumpModel.Add(Matrix4x4.TRS(c.At, Quaternion.identity, Vector3.one));
            if (keep > 0.03f)
            {
                float k = Mathf.Lerp(SmallestFallen, 1f, keep);
                var along = Quaternion.FromToRotation(Vector3.up, c.Fall);
                var start = c.At - c.Fall * FallenBack + side * FallenSide;
                if (keep > CrownGoneAt)
                {
                    // lifted so the crown rests on the ground instead of sinking into it
                    var at = Matrix4x4.TRS(start + Vector3.up * (pine ? 0.2f : 0.3f) * k, along, Vector3.one * k);
                    if (pine) pineLying.Add(at);
                    else leafyLying.Add(at, node, leaves.p, leaves.autumn, leaves.winter);
                }
                else
                {
                    float length = LogLength * k;
                    var log = start + Vector3.up * LogRadius;
                    bark.Add(Matrix4x4.TRS(log + c.Fall * length / 2f, along, new Vector3(2f * LogRadius, length / 2f, 2f * LogRadius)));
                    top.Add(Matrix4x4.TRS(log - c.Fall * 0.01f, along, new Vector3(1.8f * LogRadius, 0.01f, 1.8f * LogRadius)));
                }
            }
            if (growth > 0f)
            {
                var at = Matrix4x4.TRS(c.At - side * FallenSide, Quaternion.identity, Vector3.one * Mathf.Lerp(0.12f, 1f, growth));
                if (pine) pineSapling.Add(at);
                else leafySapling.Add(at, node, leaves.p, leaves.autumn, leaves.winter);
            }
        }
    }
}
