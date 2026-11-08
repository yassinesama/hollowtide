using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The ground of the map: one plane the size of the map, water polygons that switch to an ice
    // look when the snapshot says the lakes are frozen, and a disc for every resource node with a
    // ring whose width shows its purity. What stands on a node (trees, rocks) comes from Decorate,
    // which the game layer fills.
    public sealed class TerrainRenderer : MonoBehaviour
    {
        public Material Ground;
        public Color WaterColor = new Color(0.22f, 0.45f, 0.75f);
        public Color IceColor = new Color(0.78f, 0.88f, 0.95f);
        public Func<string, Color> NodeColor = _ => new Color(0.4f, 0.3f, 0.2f);
        public Action<NodeView, Transform> Decorate;

        readonly List<Material> water = new List<Material>();
        bool frozen;

        public void Build(MapView map)
        {
            var g = WorldKit.Box(transform, new Vector3(0, -0.05f, 0), Quaternion.identity, new Vector3(map.Width, 0.1f, map.Height), Ground);
            g.name = "ground";
            foreach (var w in map.Water) BuildWater(w);
            foreach (var n in map.Nodes) BuildNode(n);
        }

        void BuildWater(WaterView w)
        {
            // A fan from the middle point: fine for the rounded lakes of the maps.
            var verts = new List<Vector3>();
            float cx = 0, cy = 0;
            foreach (var (x, y) in w.Polygon) { cx += x; cy += y; }
            cx /= w.Polygon.Count; cy /= w.Polygon.Count;
            verts.Add(new Vector3(cx, 0.02f, cy));
            foreach (var (x, y) in w.Polygon) verts.Add(new Vector3(x, 0.02f, y));
            var tris = new List<int>();
            int n = w.Polygon.Count;
            // Wind so the faces look up whichever way the polygon was listed.
            float area = 0;
            for (int i = 0; i < n; i++) { var a = w.Polygon[i]; var b = w.Polygon[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
            for (int i = 0; i < n; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % n;
                if (area > 0) { tris.Add(0); tris.Add(b); tris.Add(a); } else { tris.Add(0); tris.Add(a); tris.Add(b); }
            }
            var mesh = new Mesh { name = w.Id };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            var go = new GameObject("water " + w.Id);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var m = WorldKit.Toon(WaterColor, null, 0f);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            if (w.Freezes) water.Add(m);
            foreach (var (fx, fy) in w.Fords) BuildFord(go.transform, fx, fy);
        }

        // A ford tile: sandy shallows just over the water, and a few flat stepping stones across it, so the
        // one crossing of a river reads from the usual camera height.
        static Material shallows, stepStone;
        static void BuildFord(Transform parent, float x, float y)
        {
            shallows ??= WorldKit.Toon(new Color(0.62f, 0.56f, 0.40f), null, 0f);
            stepStone ??= WorldKit.Toon(new Color(0.55f, 0.55f, 0.52f), null, 1f);
            var sand = WorldKit.Box(parent, new Vector3(x, 0.03f, y), Quaternion.identity, new Vector3(1f, 0.02f, 1f), shallows);
            sand.name = "ford";
            // Four stones in a staggered line, the same on every ford tile (no random: the map looks the same each run).
            for (int i = 0; i < 4; i++)
            {
                float u = -0.36f + i * 0.24f, v = (i % 2 == 0 ? 0.1f : -0.1f);
                var st = WorldKit.Box(parent, new Vector3(x + u, 0.07f, y + v), Quaternion.Euler(0f, 20f * i, 0f), new Vector3(0.2f, 0.07f, 0.16f), stepStone);
                st.name = "ford stone";
            }
        }

        // A node that came up during the run: same path as the ones the map started with.
        public void AddNode(NodeView n) => BuildNode(n);

        void BuildNode(NodeView n)
        {
            var root = new GameObject("node " + n.Id).transform;
            root.SetParent(transform, false);
            root.position = WorldKit.ToWorld(n.X, n.Y);
            // No disc and no halo: the game layer puts a small cluster of trees or rocks here.
            Decorate?.Invoke(n, root);
        }

        // Called every frame with the current snapshot.
        public void Show(RenderSnapshot s)
        {
            if (s.LakesFrozen == frozen) return;
            frozen = s.LakesFrozen;
            foreach (var m in water) m.SetColor("_BaseColor", frozen ? IceColor : WaterColor);
        }
    }

    // Fog of war: a sheet over the map, dark where the fog bytes say the cell is not revealed yet.
    public sealed class FogRenderer : MonoBehaviour
    {
        public Color FogColor = new Color(0.05f, 0.06f, 0.09f, 0.6f);   // the seen-before veil; never seen is solid black
        public const float Height = 3.5f;
        Texture2D tex;
        Material mat;
        int version = -1;
        Color32[] pixels;
        public static bool Off;   // set from the page address (nofog=1), for checking what is under

        public void Show(RenderSnapshot s)
        {
            if (Off || s.FogWidth == 0 || s.FogVersion == version) return;
            version = s.FogVersion;
            if (tex == null || tex.width != s.FogWidth || tex.height != s.FogHeight)
            {
                // A plain colour texture: the one channel formats are not safe on every web browser.
                tex = new Texture2D(s.FogWidth, s.FogHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                pixels = new Color32[s.FogWidth * s.FogHeight];
                mat = new Material(Resources.Load<Shader>("World/WorldFog"));
                mat.SetTexture("_FogTex", tex);
                mat.SetColor("_Color", FogColor);
                float w = s.FogWidth * s.FogCell, h = s.FogHeight * s.FogCell;
                mat.SetVector("_MapRect", new Vector4(s.FogOriginX, s.FogOriginY, w, h));
                var sheet = WorldKit.Box(transform, new Vector3(s.FogOriginX + w / 2, Height, s.FogOriginY + h / 2), Quaternion.Euler(90, 0, 0), new Vector3(w + 400, h + 400, 1), mat, PrimitiveType.Quad);
                sheet.name = "fog";
            }
            // 0 never seen: black; 1 seen before: half; 2 in sight: clear (the shader turns these into
            // solid black, a dim veil and nothing).
            for (int i = 0; i < pixels.Length && i < s.Fog.Length; i++) { byte f = s.Fog[i]; byte v = f >= 2 ? (byte)255 : f == 1 ? (byte)128 : (byte)0; pixels[i] = new Color32(v, v, v, 255); }
            tex.SetPixels32(pixels);
            tex.Apply(false);
        }

        // Is this sim point revealed? Renderers skip enemies standing in the dark.
        // In sight now: enemies, shots, moving things and their sounds.
        public static bool Revealed(RenderSnapshot s, float x, float y) => s.Visible(x, y);
        // Seen at least once: the ground, nodes, ruins, rifts and anything tall drawn over the fog.
        public static bool Known(RenderSnapshot s, float x, float y) => s.Known(x, y);
    }
}
