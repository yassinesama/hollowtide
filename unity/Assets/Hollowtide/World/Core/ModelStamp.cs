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
        readonly List<string> partNames = new List<string>();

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
                partNames.Add(mf.name);
            }
            Object.Destroy(temp);
        }

        // 23 Nov (Yassine's 19:17 screenshot: a gatherable pine drawn black and white): a part painted on a pale cell of its colour
        // sheet that gets its colour in the game (feel's pine needles) is given that colour here, kept under the season tint and blink.
        public ModelStamp Colour(string partNameHas, Color c)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (!partNames[i].Contains(partNameHas)) continue;
                var m = parts[i].batch.Material;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            }
            baseColors.Clear();
            return this;
        }

        // A part named so drawn from both sides with no outline (WorldToon _Cull 0): an open sheet, such as feel's pine needle tiers.
        public ModelStamp BothSides(string partNameHas)
        {
            for (int i = 0; i < parts.Count; i++)
                if (partNames[i].Contains(partNameHas) && parts[i].batch.Material.HasProperty("_Cull")) parts[i].batch.Material.SetFloat("_Cull", 0f);
            return this;
        }

        // The colour a part named so is drawn with now (white when none is named so): for the proof scene's check.
        public Color ColourOf(string partNameHas)
        {
            for (int i = 0; i < parts.Count; i++)
                if (partNames[i].Contains(partNameHas) && parts[i].batch.Material.HasProperty("_BaseColor")) return parts[i].batch.Material.GetColor("_BaseColor");
            return Color.white;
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
