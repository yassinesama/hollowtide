using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // 18 Nov (Yassine: not all leaves at once; feel 928bb145): feel's leafy trees drawn instanced, clump by clump. Per shape
    // (tree_leafy, _b, _c): the trunk, and for each of its 16 clumps three batches (green, yellow, orange). A tree is added with a
    // seed off its place and the autumn progress p (feel's rule): it starts turning at hash × 0.55; its turned share grows to all
    // by 85 percent, its fallen share after; each clump has its own rank (turned if rank < turned share, gone if rank < fallen share)
    // and colour (orange if a second hash < 0.3 + 0.6 p, else yellow). Winter: all gone. The fallen patch scales with the fallen share.
    public sealed class LeafyStamp
    {
        sealed class Shape { public readonly List<(InstancedBatch b, Matrix4x4 local)> Trunk = new List<(InstancedBatch, Matrix4x4)>(); public readonly List<(InstancedBatch[] by, Matrix4x4 local)> Clumps = new List<(InstancedBatch[], Matrix4x4)>(); }
        readonly List<Shape> shapes = new List<Shape>();
        readonly List<(InstancedBatch b, Matrix4x4 local)> patch = new List<(InstancedBatch, Matrix4x4)>();
        public static readonly Color Green = new Color(0.30f, 0.68f, 0.20f), Yellow = new Color(0.95f, 0.82f, 0.30f), Orange = new Color(0.98f, 0.52f, 0.16f);
        public bool Ready => shapes.Count > 0;
        // feel's pine, the one way it is stamped: its needles sit on a pale cell of the colour sheet (cream and white, measured
        // 23 Nov), so drawn plain they came out white; they take the summer green, all year (pines keep them). The tiers are open sheets whose
        // undersides the toon outline drew black (the 19:58 pictures): drawn from both sides, no outline.
        public static ModelStamp Pine(float height) => new ModelStamp("tree_conifer", Oak.Picture("oak_palette"), Color.white, height, true).Colour("_leaves", Green).BothSides("_leaves");
        public int ClumpsTurned, ClumpsFallen, TreesAdded;   // last frame: the seasons scene and the autumn rustle (sound's "near": "trees")

        public LeafyStamp(float height)
        {
            leafMats = new[] { Tinted(Green), Tinted(Yellow), Tinted(Orange) };
            foreach (var file in new[] { "tree_leafy", "tree_leafy_b", "tree_leafy_c" })
            {
                if (!Oak.Has(file)) continue;
                var temp = new GameObject("leafy stamp");
                var go = Oak.Make(temp.transform, file);
                var b = WorldKit.Bounds(go.transform);
                float s = b.size.y > 0.01f ? height / b.size.y : 1f;
                go.transform.localScale = Vector3.one * s;
                var toRoot = temp.transform.worldToLocalMatrix;
                var sh = new Shape();
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<MeshRenderer>(); if (mf.sharedMesh == null || r == null) continue;
                    var local = toRoot * mf.transform.localToWorldMatrix;
                    if (mf.name.Contains("_clump_"))
                        sh.Clumps.Add((new[] { new InstancedBatch(mf.sharedMesh, leafMats[0], true), new InstancedBatch(mf.sharedMesh, leafMats[1], true), new InstancedBatch(mf.sharedMesh, leafMats[2], true) }, local));
                    else { var tm = new Material(r.sharedMaterial) { enableInstancing = true }; trunkMats.Add(tm); sh.Trunk.Add((new InstancedBatch(mf.sharedMesh, tm, true), local)); }
                }
                Object.Destroy(temp);
                if (sh.Clumps.Count > 0) shapes.Add(sh);
            }
            if (Oak.Has("tree_leaves_ground"))
            {
                var temp = new GameObject("leaf patch stamp");
                var go = Oak.Make(temp.transform, "tree_leaves_ground");
                var toRoot = temp.transform.worldToLocalMatrix;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null) patch.Add((new InstancedBatch(mf.sharedMesh, leafMats[2], true), toRoot * mf.transform.localToWorldMatrix));
                Object.Destroy(temp);
            }
        }

        readonly Material[] leafMats;
        readonly List<Material> trunkMats = new List<Material>();
        // A brightness over the whole tree (the reach blink of a held lumber camp): 1 as made.
        public void Brighten(float k)
        {
            var cols = new[] { Green, Yellow, Orange };
            for (int i = 0; i < 3; i++) leafMats[i].SetColor("_BaseColor", cols[i] * k);
            foreach (var m in trunkMats) m.SetColor("_BaseColor", Color.white * k);
        }

        static Material Tinted(Color c) { var m = new Material(Oak.Palette()) { enableInstancing = true, name = "leafy " + c }; m.SetColor("_BaseColor", c); return m; }

        static float Hash(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return (h ^ (h >> 16)) / (float)uint.MaxValue; } }

        public void Clear()
        {
            ClumpsTurned = ClumpsFallen = TreesAdded = 0;
            foreach (var sh in shapes) { foreach (var t in sh.Trunk) t.b.Clear(); foreach (var c in sh.Clumps) foreach (var b in c.by) b.Clear(); }
            foreach (var p in patch) p.b.Clear();
        }

        // One tree: at its place and turn (size in `at`), autumn progress p (or winter: bare).
        public void Add(in Matrix4x4 at, int seed, float p, bool autumn, bool winter)
        {
            TreesAdded++;
            var sh = shapes[(int)(Hash(seed, 7) * shapes.Count) % shapes.Count];
            foreach (var t in sh.Trunk) t.b.Add(at * t.local);
            float start = Hash(seed, 1) * 0.55f;
            float turned = autumn ? Mathf.Pow(Mathf.Clamp01((p - start) / Mathf.Max(0.01f, 0.85f - start)), 1.4f) : winter ? 1f : 0f;
            float fallen = winter ? 1f : autumn ? Mathf.Clamp01((p - 0.55f - 0.3f * start) / 0.42f) : 0f;
            for (int k = 0; k < sh.Clumps.Count; k++)
            {
                float rank = Hash(seed, 100 + k);
                if (rank < fallen) { ClumpsFallen++; continue; }
                int colour = 0;
                if (rank < turned) { colour = Hash(seed, 200 + k) < 0.3f + 0.6f * p ? 2 : 1; ClumpsTurned++; }
                sh.Clumps[k].by[colour].Add(at * sh.Clumps[k].local);
            }
            if (fallen > 0.01f && patch.Count > 0)
            {
                float g = 0.35f + 0.65f * fallen;
                var patchAt = at * Matrix4x4.Scale(new Vector3(g, 1f, g));
                foreach (var pt in patch) pt.b.Add(patchAt * pt.local);
            }
        }

        public void Draw()
        {
            foreach (var sh in shapes) { foreach (var t in sh.Trunk) t.b.Draw(); foreach (var c in sh.Clumps) foreach (var b in c.by) b.Draw(); }
            foreach (var pt in patch) pt.b.Draw();
        }
    }
}
