using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hollowtide.World
{
    // Draws a tree of ordinary objects in batches (14 Nov, Yassine: "go for that opti, draw by batch for all"; his day 5 save drew
    // about 2900 objects one by one, each its own draw call, and the frame was stuck at 33 ms). The objects stay where they are, so
    // the code that moves, scales, lifts, shakes or hides them keeps working; only their renderers stop drawing themselves. Every
    // frame the batcher reads where each one is and draws all the pieces sharing a mesh and a material in one call (two with the
    // outline). A renderer it cannot batch (a material without instancing, a per object colour block, a skinned body) keeps
    // drawing itself, and one that becomes unbatchable later (a colour block added, a material swapped) is handed back.
    public sealed class RendererBatcher
    {
        sealed class Entry { public Renderer R; public Transform T; public Mesh Mesh; public GameObject Go; public Group[] Groups; public int Check; }
        sealed class Group { public Mesh Mesh; public int Sub; public RenderParams Rp; public readonly List<Matrix4x4> At = new List<Matrix4x4>(); }

        readonly List<Entry> entries = new List<Entry>();
        readonly Dictionary<(Mesh, int, Material, ShadowCastingMode, int), Group> groups = new Dictionary<(Mesh, int, Material, ShadowCastingMode, int), Group>();
        readonly List<Group> used = new List<Group>();
        readonly List<Material> mats = new List<Material>();
        readonly List<MeshRenderer> found = new List<MeshRenderer>();
        static readonly Bounds Everywhere = new Bounds(Vector3.zero, new Vector3(2000, 200, 2000));
        static readonly bool Instancing = SystemInfo.supportsInstancing;
        // Each renderer's materials and colour block are looked at again once every this many frames, spread over the frames (1: every
        // frame, for objects whose material changes for a moment, the creatures' hit flash).
        readonly int CheckEvery;
        int frame;

        public RendererBatcher(int checkEvery = 30) { CheckEvery = Mathf.Max(1, checkEvery); }

        // False: drawn without casting shadows whatever the renderers say (the creatures under the enemy shadows switch).
        public bool Shadows = true;

        public int Taken => entries.Count;
        public int GroupsDrawn { get; private set; }

        static bool Batchable(Renderer r, List<Material> ms)
        {
            if (r.HasPropertyBlock()) return false;
            r.GetSharedMaterials(ms);
            if (ms.Count == 0) return false;
            foreach (var m in ms) if (m == null || !m.enableInstancing) return false;
            return true;
        }

        // Takes every renderer under root that can be batched: it stops drawing itself and is drawn by Draw from now on.
        // Taking the same tree again takes only what was added to it since.
        public void Take(Transform root)
        {
            if (root == null || !Instancing) return;
            root.GetComponentsInChildren(true, found);
            foreach (var r in found)
            {
                if (r.forceRenderingOff) continue;   // already taken
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !Batchable(r, mats)) continue;
                r.forceRenderingOff = true;
                var e = new Entry { R = r, T = r.transform, Mesh = mf.sharedMesh, Go = r.gameObject, Check = entries.Count % CheckEvery };
                Regroup(e);
                entries.Add(e);
            }
            found.Clear();
        }

        // Hands back everything under root (about to be destroyed or replaced), so it is not drawn once more this frame.
        public void Drop(Transform root)
        {
            if (root == null) return;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (e.R != null && !e.T.IsChildOf(root)) continue;
                if (e.R != null) e.R.forceRenderingOff = false;
                RemoveAt(i);
            }
        }

        // Forgets everything taken (the tree is about to be destroyed or rebuilt).
        public void Clear() => entries.Clear();

        void RemoveAt(int i) { entries[i] = entries[entries.Count - 1]; entries.RemoveAt(entries.Count - 1); }

        // The groups an entry draws into, from its renderer's materials now (mats holds them).
        void Regroup(Entry e)
        {
            var shadows = e.R.shadowCastingMode;
            int layer = e.Go.layer;
            int subs = Mathf.Min(e.Mesh.subMeshCount, mats.Count);
            if (e.Groups == null || e.Groups.Length != subs) e.Groups = new Group[subs];
            for (int sub = 0; sub < subs; sub++)
            {
                var key = (e.Mesh, sub, mats[sub], shadows, layer);
                if (!groups.TryGetValue(key, out var g))
                {
                    g = new Group { Mesh = e.Mesh, Sub = sub, Rp = new RenderParams(mats[sub]) { shadowCastingMode = shadows, receiveShadows = e.R.receiveShadows, layer = layer, worldBounds = Everywhere } };
                    groups[key] = g;
                }
                e.Groups[sub] = g;
            }
        }

        public void Draw()
        {
            if (!Instancing) return;
            foreach (var g in used) g.At.Clear();
            used.Clear();
            int slot = frame++ % CheckEvery;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (e.R == null) { RemoveAt(i); continue; }
                if (!e.R.enabled || !e.Go.activeInHierarchy) continue;
                if (e.Check == slot)
                {
                    // A colour block added or a material that cannot batch: it draws itself again. Otherwise its groups follow its materials.
                    if (!Batchable(e.R, mats)) { e.R.forceRenderingOff = false; RemoveAt(i); continue; }
                    bool same = mats.Count == e.Groups.Length;
                    for (int s = 0; same && s < mats.Count; s++) same = e.Groups[s].Rp.material == mats[s];
                    if (!same) Regroup(e);
                }
                var at = e.T.localToWorldMatrix;
                foreach (var g in e.Groups)
                {
                    if (g.At.Count == 0) used.Add(g);
                    g.At.Add(at);
                }
            }
            GroupsDrawn = used.Count;
            foreach (var g in used)
            {
                if (g.Rp.material == null) continue;
                var rp = g.Rp;
                if (!Shadows) rp.shadowCastingMode = ShadowCastingMode.Off;
                for (int start = 0; start < g.At.Count; start += 1023)
                    Graphics.RenderMeshInstanced(rp, g.Mesh, g.Sub, g.At, Mathf.Min(1023, g.At.Count - start), start);
                InstancedBatch.DrawnLastFrame += g.At.Count;
            }
        }
    }
}
