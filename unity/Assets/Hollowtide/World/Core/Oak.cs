using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // shift-content's golden oak models (Art/Models/oak, built by script, README there). They are made to
    // the game's own measures: Y up, scale 1, origin at the tile centre on the ground, a tile 2 units
    // wide, so they go in as they are, never resized. Everything takes one toon material over the
    // palette picture; the belt treads take the slats picture, which scrolls like the old stripes.
    public static class Oak
    {
        static Material palette;
        static readonly Dictionary<Color, Material> tinted = new Dictionary<Color, Material>();

        // Is this oak file in the art table?
        public static bool Has(string file) => ArtTable.Model(file) != null;

        // The palette picture: flat colours in 16 pixel cells, every point's uv in a cell's middle. Point
        // filter, and the sharpest picture kept to the distance, so no cell bleeds into the next.
        public static Texture2D Picture(string name)
        {
            var t = ArtTable.Texture(name);
            if (t == null) return null;
            t.filterMode = FilterMode.Point;
            t.mipMapBias = -2f;
            return t;
        }

        // The one material of every oak model; tint multiplies it (an arrow's head and feathers).
        public static Material Palette(Color tint = default)
        {
            if (tint == default) tint = Color.white;
            if (tint == Color.white && palette != null) return palette;
            if (tint != Color.white && tinted.TryGetValue(tint, out var m)) return m;
            m = WorldKit.Toon(tint, Picture("oak_palette"), 2f);
            if (tint == Color.white) palette = m; else tinted[tint] = m;
            return m;
        }

        static Material glow;
        public static Material Glow()
        {
            if (glow == null) glow = WorldKit.Toon(Color.white, Picture("oak_palette"), 0f, new Color(1.9f, 1.25f, 0.6f));
            return glow;
        }

        // A tread material: the slats picture, repeating along the belt.
        public static Material Tread(string band = null)
        {
            var tex = (band != null ? Picture(band) : null) ?? Picture("belt_band") ?? Picture("oak_slats");   // 18 Nov (feel 4f525684): 4 slats and a chevron a tile, along V
            if (tex != null) tex.wrapMode = TextureWrapMode.Repeat;
            var m = WorldKit.Toon(Color.white, tex, 0f);
            m.SetFloat("_NoSnow", 1f);   // 18 Nov (Yassine: belts too white in winter): the moving boards stay wood coloured
            return m;
        }

        // An oak model under parent, at the parent's place and turn, every mesh in the palette material
        // (a tread mesh takes tread, when given). Null when the file is missing.
        // 26 Nov (build 3 reds, FTT-320: bright magenta and a checker of palette cells on the sawmill's and the fletcher's beds): a model's own
        // _tread part (the machines' bed_tread) was drawn in the palette, whose picture its tread UVs miss. With no tread asked for, a _tread
        // part now takes the one shared plain belt tread.
        static Material plainTread;
        public static GameObject Make(Transform parent, string file, Material tread = null)
        {
            var prefab = ArtTable.Model(file);
            if (prefab == null) return null;
            if (tread == null) tread = plainTread != null ? plainTread : (plainTread = Tread());
            var go = Object.Instantiate(prefab, parent, false);
            go.name = file;
            var t = go.transform;
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            var mat = Palette();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                // A tread: named _tread, or made in content's tread material (the junction's _in and _out arms).
                bool isTread = tread != null && (r.name.EndsWith("_tread") || (r.name.Contains("_arm_") && (r.name.EndsWith("_in") || r.name.EndsWith("_out"))) || (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("oak_tread")));
                var src = r.sharedMaterials;
                var mats = new Material[src.Length];
                // 18 Nov (feel 27daa225): faces made in feel's "glow" material (flames, lit windows, lanterns) take the glow, warm and
                // brighter than 1, so the look pass's bloom catches them.
                for (int i = 0; i < mats.Length; i++) mats[i] = isTread ? tread : src[i] != null && src[i].name.StartsWith("glow") ? Glow() : mat;
                r.sharedMaterials = mats;
            }
            return go;
        }

        // The mesh of one named node in an oak file, for drawing in batches. Null when missing.
        public static Mesh Mesh(string file, string node)
        {
            var prefab = ArtTable.Model(file);
            var part = prefab != null ? Find(prefab.transform, node) : null;
            var mf = part != null ? part.GetComponent<MeshFilter>() : null;
            return mf != null ? mf.sharedMesh : null;
        }

        // A named node anywhere under root, or null.
        // FTT-367: a part by its row word, in any step of the model: "lumber_camp_axe" is found as lumber_camp_axe, lumber_camp_plank_axe, lumber_camp_stone_axe (the four steps of a model each carry their own file name in front of the same part word).
        public static Transform FindPart(Transform root, string word)
        {
            var exact = Find(root, word);
            if (exact != null || root == null) return exact;
            int cut = word.LastIndexOf('_');
            string model = word.Substring(0, System.Math.Max(0, cut)), end = word.Substring(cut + 1);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(model) && t.name.EndsWith("_" + end)) return t;
            return null;
        }
        public static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = Find(root.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }
    }
}
