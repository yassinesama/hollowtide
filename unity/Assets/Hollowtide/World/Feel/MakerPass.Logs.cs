using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The saw's log: cut in two half logs at the blade, then the two plank stacks it makes.
    // Split out of MakerPass.cs (FTT-413, docs/design/file-split-scheme.md): no behaviour change.
    public sealed partial class MakerPass
    {
        // The bundle at the blade is cut once the sim's work is CutAt done (Yassine, 8 Nov: "cut in two and bam, planks
        // at the end"): it becomes two half logs, split faces inward, round bark outside, as long as the log, which
        // then part (Place) as the work goes on. Never two smaller bundles.
        void Cut(Maker m, float spot)
        {
            if (m.Progress < CutAt) return;
            foreach (var p in m.Pieces)
            {
                if (p.Made || p.Split || spot - p.Along > 0.05f) continue;
                var a = HalfLog(p.Item, false); var b = HalfLog(p.Item, true);
                if (a == null || b == null) { Give(a); Give(b); return; }   // the pool is full: the bundle stays whole
                Give(p.A);
                p.A = a; p.B = b; p.Split = true;
                return;   // one bundle at the blade at a time
            }
        }

        // A half log: a half round of bark along local z, its flat split face at x = 0 facing -x (right) or +x
        // (left), standing on y = 0. As wide together as the wood bundle, as long as it.
        // Made once per item the saw cuts (its input, from the piece at the blade; 21 Nov: "wood" was typed here).
        static readonly Dictionary<string, (Mesh right, Mesh left)> halves = new Dictionary<string, (Mesh, Mesh)>();
        static Material bark, cutFace;
        Transform HalfLog(string item, bool right)
        {
            if (!halves.TryGetValue(item, out var pair))
            {
                var look = FeelHooks.Item(item);
                var size = look.HasValue && look.Value.Mesh != null ? Vector3.Scale(look.Value.Mesh.bounds.size, look.Value.Scale) : new Vector3(0.4f, 0.3f, 0.6f);
                float r = Mathf.Max(0.05f, LogWidth(item) / 2f), length = Mathf.Max(0.2f, size.z);
                pair = (HalfLogMesh(r, length, 1f), HalfLogMesh(r, length, -1f));
                halves[item] = pair;
            }
            if (bark == null)
            {
                bark = WorldKit.Toon(new Color(0.45f, 0.29f, 0.16f), null, 2f);
                cutFace = WorldKit.Toon(new Color(0.93f, 0.79f, 0.55f), null, 2f);
            }
            return Take(right ? pair.right : pair.left, bark, cutFace, Vector3.one);
        }

        // side 1: the round side toward +x; -1: toward -x. Submesh 0 the bark, 1 the split face and the two ends.
        static Mesh HalfLogMesh(float r, float length, float side)
        {
            const int Steps = 8;
            var v = new List<Vector3>();
            var barkTris = new List<int>();
            var cutTris = new List<int>();
            float z0 = -length / 2f, z1 = length / 2f;
            // The bark: the half round from the top of the split face over to its bottom, both ends.
            for (int k = 0; k <= Steps; k++)
            {
                float a = Mathf.PI * k / Steps;   // 0 top, pi bottom
                var p = new Vector3(side * Mathf.Sin(a) * r, r + Mathf.Cos(a) * r, 0f);
                v.Add(new Vector3(p.x, p.y, z0)); v.Add(new Vector3(p.x, p.y, z1));
            }
            for (int k = 0; k < Steps; k++)
            {
                int a = 2 * k, b = a + 2;
                if (side > 0f) { barkTris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
                else { barkTris.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); }
            }
            // The split face: a flat rectangle at x = 0, facing away from the bark.
            int f = v.Count;
            v.Add(new Vector3(0f, 2f * r, z0)); v.Add(new Vector3(0f, 2f * r, z1)); v.Add(new Vector3(0f, 0f, z0)); v.Add(new Vector3(0f, 0f, z1));
            if (side > 0f) cutTris.AddRange(new[] { f, f + 2, f + 1, f + 1, f + 2, f + 3 });
            else cutTris.AddRange(new[] { f, f + 1, f + 2, f + 1, f + 3, f + 2 });
            // The two ends: half discs, the cut wood colour.
            foreach (var (z, front) in new[] { (z0, false), (z1, true) })
            {
                int c = v.Count;
                v.Add(new Vector3(0f, r, z));
                for (int k = 0; k <= Steps; k++)
                {
                    float a = Mathf.PI * k / Steps;
                    v.Add(new Vector3(side * Mathf.Sin(a) * r, r + Mathf.Cos(a) * r, z));
                }
                for (int k = 0; k < Steps; k++)
                {
                    // Unity draws the face whose corners run clockwise as seen: worked out by hand per end and side.
                    bool flip = front ^ (side < 0f);
                    if (flip) cutTris.AddRange(new[] { c, c + 2 + k, c + 1 + k });
                    else cutTris.AddRange(new[] { c, c + 1 + k, c + 2 + k });
                }
            }
            var mesh = new Mesh { name = side > 0f ? "half log right" : "half log left" };
            mesh.SetVertices(v);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(barkTris, 0);
            mesh.SetTriangles(cutTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // The width of one bundle of an item across the belt, from its own mesh (0.4 when it has none).
        static readonly Dictionary<string, float> logWidths = new Dictionary<string, float>();
        static float LogWidth(string item)
        {
            if (item != null && logWidths.TryGetValue(item, out var w)) return w;
            var look = item != null ? FeelHooks.Item(item) : null;
            w = look.HasValue && look.Value.Mesh != null ? look.Value.Mesh.bounds.size.x * look.Value.Scale.x : 0.4f;
            if (w <= 0.01f) w = 0.4f;
            if (item != null) logWidths[item] = w;
            return w;
        }

        // The saw as world drew it: the bundles at the blade leave as two stacks of what it made (made: the sim's item,
        // planks today), the halves of a cut bundle turning into them where they are.
        void Saw(Maker m, string made)
        {
            int cut = 0;
            foreach (var p in m.Pieces)
            {
                if (p.Made || cut >= 2) continue;
                p.Made = true;
                p.Along = Mathf.Max(p.Along, m.Half - 0.05f * cut);
                p.MadeAt = p.Along;
                p.Held = outSeen;   // with ItemOut, the planks wait at the blade until they really leave
                if (!p.Held) p.OutSpeed = (m.Half * 2f - p.Along) / OutSeconds;
                var plank = Make(made, 1f);
                if (p.Split)
                {
                    // Bam: the half logs pop into plank stacks with a puff of sawdust at the blade.
                    p.PoppedAt = Time.time;
                    var at = m.Root.position + Vector3.up * 0.5f;
                    if (FeelHooks.InSight(at.x, at.z)) { dust.Spawn(at); dust.Spawn(at + m.OutDir * 0.2f); }
                }
                if (plank != null)
                {
                    Give(p.A); Give(p.B);
                    p.From = p.Item; p.A = plank; p.Item = made; p.B = Make(made, 1f);
                }
                else if (p.B == null) p.B = Make(p.Item, 0.5f);
                cut++;
            }
        }
    }
}
