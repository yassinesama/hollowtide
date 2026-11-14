using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hollowtide.World
{
    // Draws a tree of ordinary objects in batches (14 Nov, Yassine: "go for that opti, draw by batch for all"; his day 5 save drew
    // about 2900 objects one by one, each its own draw call, and the frame was stuck at 33 ms). The objects stay where they are, so
    // the code that moves, scales, lifts or hides them keeps working; only their renderers stop drawing themselves. Every frame the
    // batcher reads where each one is and draws all the pieces sharing a mesh and a material in one call (two with the outline).
    // A renderer it cannot batch (a material without instancing, a per object colour block, a skinned body) keeps drawing itself.
    public sealed class RendererBatcher
    {
        sealed class Entry { public Renderer R; public Transform T; public Mesh Mesh; public GameObject Go; }
        sealed class Group { public Mesh Mesh; public int Sub; public RenderParams Rp; public readonly List<Matrix4x4> At = new List<Matrix4x4>(); }

        readonly List<Entry> entries = new List<Entry>();
        readonly Dictionary<(Mesh, int, Material, ShadowCastingMode, int), Group> groups = new Dictionary<(Mesh, int, Material, ShadowCastingMode, int), Group>();
        readonly List<Group> used = new List<Group>();
        readonly List<Material> mats = new List<Material>();
        static readonly Bounds Everywhere = new Bounds(Vector3.zero, new Vector3(2000, 200, 2000));
        static readonly bool Instancing = SystemInfo.supportsInstancing;

        public int Taken => entries.Count;
        public int GroupsDrawn { get; private set; }

        // Takes every renderer under root that can be batched: it stops drawing itself and is drawn by Draw from now on.
        public void Take(Transform root)
        {
            if (root == null || !Instancing) return;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.forceRenderingOff) continue;   // already taken, or hidden on purpose by its owner
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || r.HasPropertyBlock()) continue;
                r.GetSharedMaterials(mats);
                bool ok = mats.Count > 0;
                foreach (var m in mats) if (m == null || !m.enableInstancing) { ok = false; break; }
                if (!ok) continue;
                r.forceRenderingOff = true;
                entries.Add(new Entry { R = r, T = r.transform, Mesh = mf.sharedMesh, Go = r.gameObject });
            }
        }

        // Forgets everything taken (the tree is about to be destroyed or rebuilt).
        public void Clear() => entries.Clear();

        public void Draw()
        {
            if (!Instancing) return;
            foreach (var g in used) g.At.Clear();
            used.Clear();
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (e.R == null) { entries[i] = entries[entries.Count - 1]; entries.RemoveAt(entries.Count - 1); continue; }
                if (!e.R.enabled || !e.Go.activeInHierarchy) continue;
                e.R.GetSharedMaterials(mats);
                bool ok = true;
                foreach (var m in mats) if (m == null || !m.enableInstancing) { ok = false; break; }
                // A material swapped for one that cannot batch, or a colour block added later: it draws itself again.
                if (!ok || e.R.HasPropertyBlock())
                {
                    e.R.forceRenderingOff = false;
                    entries[i] = entries[entries.Count - 1]; entries.RemoveAt(entries.Count - 1);
                    continue;
                }
                var at = e.T.localToWorldMatrix;
                var shadows = e.R.shadowCastingMode;
                int layer = e.Go.layer;
                int subs = Mathf.Min(e.Mesh.subMeshCount, mats.Count);
                for (int sub = 0; sub < subs; sub++)
                {
                    var key = (e.Mesh, sub, mats[sub], shadows, layer);
                    if (!groups.TryGetValue(key, out var g))
                    {
                        g = new Group { Mesh = e.Mesh, Sub = sub, Rp = new RenderParams(mats[sub]) { shadowCastingMode = shadows, receiveShadows = e.R.receiveShadows, layer = layer, worldBounds = Everywhere } };
                        groups[key] = g;
                    }
                    if (g.At.Count == 0) used.Add(g);
                    g.At.Add(at);
                }
            }
            GroupsDrawn = used.Count;
            foreach (var g in used)
            {
                if (g.Rp.material == null) continue;
                for (int start = 0; start < g.At.Count; start += 1023)
                    Graphics.RenderMeshInstanced(g.Rp, g.Mesh, g.Sub, g.At, Mathf.Min(1023, g.At.Count - start), start);
                InstancedBatch.DrawnLastFrame += g.At.Count;
            }
        }
    }
}
