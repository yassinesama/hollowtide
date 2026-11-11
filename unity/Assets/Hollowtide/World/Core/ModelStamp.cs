using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // A model drawn many times with no GameObject per copy: the model is made once (WorldKit.Model,
    // so it is measured and seated the same way), its meshes and their offsets are kept, the object
    // is thrown away, and each copy is one matrix per mesh in an instanced batch. For the thousands of
    // trees on the wooded maps (one draw per mesh per frame, whatever the count).
    public sealed class ModelStamp
    {
        readonly List<(InstancedBatch batch, Matrix4x4 local)> parts = new List<(InstancedBatch, Matrix4x4)>();

        public ModelStamp(string path, Texture tex, Color tint, float size, bool byHeight = false)
        {
            var temp = new GameObject("stamp");
            var go = WorldKit.Model(temp.transform, path, tex, tint, size, byHeight);
            var toRoot = temp.transform.worldToLocalMatrix;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || r == null) continue;
                var mat = new Material(r.sharedMaterial) { enableInstancing = true };
                parts.Add((new InstancedBatch(mf.sharedMesh, mat, true), toRoot * mf.transform.localToWorldMatrix));
            }
            Object.Destroy(temp);
        }

        // A season tint over every part (design, 10 Nov: orange leaves in autumn), multiplied with each part's own colour.
        readonly List<Color> baseColors = new List<Color>();
        public void Tint(Color by)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                var m = parts[i].batch.Material;
                if (baseColors.Count <= i) baseColors.Add(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColors[i] * by);
            }
        }

        public void Clear() { foreach (var p in parts) p.batch.Clear(); }
        public void Add(in Matrix4x4 at) { foreach (var p in parts) p.batch.Add(at * p.local); }
        public void Draw() { foreach (var p in parts) p.batch.Draw(); }
    }
}
