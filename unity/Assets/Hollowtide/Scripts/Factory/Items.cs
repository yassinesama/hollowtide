using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Factory
{
    public enum Kind { Wood, Stone, IronOre, IronBar, Coal, Copper, Lapis, Silver, Arrows, IronArrows }

    // What each item looks like on a belt or on the hero's back. One prototype per kind, built once
    // and copied, so every copy shares its materials. KayKit pieces where one exists, simple shapes
    // with the outline where none does (marked "placeholder" in the README).
    public static class Items
    {
        static readonly Dictionary<Kind, GameObject> protos = new Dictionary<Kind, GameObject>();
        static Shader toon;
        static Transform shelf;

        // How tall one item is when stacked on the hero's back.
        public const float StackStep = 0.3f;

        public static readonly Kind[] All = (Kind[])System.Enum.GetValues(typeof(Kind));

        public static void Init(Shader toonShader) { toon = toonShader; }

        public static GameObject Make(Kind k, Vector3 at)
        {
            if (!protos.TryGetValue(k, out var p)) { p = Build(k); protos[k] = p; }
            var go = Object.Instantiate(p, at, Quaternion.identity, null);
            go.SetActive(true);
            go.name = k.ToString();
            return go;
        }

        public static Material Toon(Color c, Texture tex = null, float outline = 3f, Color glow = default)
        {
            var m = new Material(toon);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_OutlineWidth", outline);
            m.SetColor("_EmissionColor", glow);
            return m;
        }

        static GameObject Build(Kind k)
        {
            // Prototypes are built far below the map while active (sizes can only be measured on
            // active objects), then switched off.
            if (shelf == null) { shelf = new GameObject("ItemPrototypes").transform; shelf.position = new Vector3(0, -500, 0); }
            var root = new GameObject(k + "Proto");
            root.transform.SetParent(shelf, false);
            BuildLook(k, root);
            root.SetActive(false);
            return root;
        }

        static void BuildLook(Kind k, GameObject root)
        {
            var hexTex = Resources.Load<Texture2D>("HexFull/hexagons_medieval");
            var advTex = Resources.Load<Texture2D>("Characters/rogue_texture");
            switch (k)
            {
                case Kind.Wood: Piece(root, "HexFull/resource_lumber", hexTex, Color.white, 0.8f); break;
                case Kind.Stone: Piece(root, "HexFull/rock_single_C", hexTex, Color.white, 0.62f); break;
                case Kind.IronOre: Piece(root, "HexFull/rock_single_E", hexTex, new Color(0.75f, 0.42f, 0.3f), 0.62f); break;
                case Kind.Coal: Piece(root, "HexFull/rock_single_C", hexTex, new Color(0.18f, 0.18f, 0.2f), 0.6f); break;
                case Kind.Copper: Piece(root, "HexFull/rock_single_E", hexTex, new Color(1f, 0.55f, 0.25f), 0.6f); break;
                case Kind.IronBar: Bar(root, new Color(0.33f, 0.37f, 0.45f)); break;
                case Kind.Silver: Bar(root, new Color(0.85f, 0.87f, 0.9f)); break;
                case Kind.Lapis: Crystal(root); break;
                case Kind.Arrows: Piece(root, "Props/arrow_bundle", advTex, Color.white, 0.8f, new Vector3(90, 0, 0)); break;
                case Kind.IronArrows: Piece(root, "Props/arrow_bundle", advTex, new Color(0.55f, 0.6f, 0.7f), 0.8f, new Vector3(90, 0, 0)); break;
            }
        }

        // A model scaled so its biggest side is "size" metres, sitting on the ground point, retextured toon.
        public static GameObject Piece(GameObject root, string path, Texture tex, Color tint, float size, Vector3 rot = default)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("missing piece " + path); return root; }
            var go = Object.Instantiate(prefab, root.transform);
            go.transform.localRotation = Quaternion.Euler(rot);
            Fit(go.transform, size);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = Toon(tint, tex, 2.5f);
                r.sharedMaterials = mats;
            }
            return go;
        }

        // Scale a model so its largest side is "size" and its bottom sits at the parent's origin.
        public static void Fit(Transform t, float size)
        {
            t.localPosition = Vector3.zero;
            t.localScale = Vector3.one;
            var b = Bounds(t);
            float biggest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (biggest < 0.0001f) return;
            float s = size / biggest;
            t.localScale = Vector3.one * s;
            b = Bounds(t);
            var parent = t.parent != null ? t.parent.position : Vector3.zero;
            t.position += new Vector3(parent.x - b.center.x, parent.y - b.min.y, parent.z - b.center.z);
        }

        public static Bounds Bounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void Bar(GameObject root, Color c)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(root.transform, false);
            bar.transform.localScale = new Vector3(0.36f, 0.2f, 0.7f);
            bar.transform.localPosition = new Vector3(0, 0.1f, 0);
            bar.GetComponent<Renderer>().sharedMaterial = Toon(c);
        }

        static void Crystal(GameObject root)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(root.transform, false);
            c.transform.localScale = new Vector3(0.3f, 0.55f, 0.3f);
            c.transform.localRotation = Quaternion.Euler(0, 45, 20);
            c.transform.localPosition = new Vector3(0, 0.3f, 0);
            c.GetComponent<Renderer>().sharedMaterial = Toon(new Color(0.2f, 0.4f, 1f), null, 3f, new Color(0.05f, 0.12f, 0.35f));
        }
    }
}
