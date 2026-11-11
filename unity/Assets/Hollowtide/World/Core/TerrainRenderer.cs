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
        // The ground material carries GroundPaint's picture: draw a quad with the map's uv instead of the plain box.
        public bool Painted;
        public Color WaterColor = new Color(0.22f, 0.45f, 0.75f);
        public Color IceColor = new Color(0.78f, 0.88f, 0.95f);
        public Func<string, Color> NodeColor = _ => new Color(0.4f, 0.3f, 0.2f);
        public Action<NodeView, Transform> Decorate;

        readonly List<Material> water = new List<Material>();
        bool frozen;

        public void Build(MapView map)
        {
            if (Painted)
            {
                // The painted ground (GroundPaint): one quad over the map whose uv is the map's own place.
                var b = GroundPaint.Bounds;
                var mesh = new Mesh { name = "ground" };
                mesh.SetVertices(new List<Vector3> { new Vector3(b.xMin, 0f, b.yMin), new Vector3(b.xMax, 0f, b.yMin), new Vector3(b.xMax, 0f, b.yMax), new Vector3(b.xMin, 0f, b.yMax) });
                mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject("ground");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = Ground;
            }
            else
            {
                var g = WorldKit.Box(transform, new Vector3(0, -0.05f, 0), Quaternion.identity, new Vector3(map.Width, 0.1f, map.Height), Ground);
                g.name = "ground";
            }
            foreach (var w in map.Water) BuildWater(w);
            foreach (var n in map.Nodes) BuildNode(n);
        }

        const float ShoreWander = 1.2f, ShoreStep = 1.2f;

        static List<Vector2> WanderingShore(List<(float x, float y)> poly)
        {
            var pts = new List<Vector2>();
            int n = poly.Count;
            if (n < 3) { foreach (var (x, y) in poly) pts.Add(new Vector2(x, y)); return pts; }
            float area = 0f;
            for (int i = 0; i < n; i++) { var a = poly[i]; var b = poly[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
            for (int i = 0; i < n; i++)
            {
                var a = new Vector2(poly[i].x, poly[i].y); var b = new Vector2(poly[(i + 1) % n].x, poly[(i + 1) % n].y);
                var d = (b - a).normalized;
                var outward = area > 0f ? new Vector2(d.y, -d.x) : new Vector2(-d.y, d.x);
                int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / ShoreStep));
                for (int k = 0; k < pieces; k++)
                {
                    var p = Vector2.Lerp(a, b, k / (float)pieces);
                    pts.Add(k == 0 ? p : p + outward * ShoreWander * CliffShape.Wobble(p.x + 40f, p.y - 25f));
                }
            }
            return pts;
        }

        void BuildWater(WaterView w)
        {
            // A fan from the middle point: fine for the rounded lakes of the maps. The shore is cut into short pieces and
            // pushed in and out by up to ShoreWander metres (design, 11 Nov: no ruler edges), drawing only: the sim's water
            // edge is unchanged.
            var shore = WanderingShore(w.Polygon);
            var verts = new List<Vector3>();
            float cx = 0, cy = 0;
            foreach (var (x, y) in w.Polygon) { cx += x; cy += y; }
            cx /= w.Polygon.Count; cy /= w.Polygon.Count;
            verts.Add(new Vector3(cx, 0.02f, cy));
            foreach (var p in shore) verts.Add(new Vector3(p.x, 0.02f, p.y));
            var tris = new List<int>();
            int n = shore.Count;
            // Wind so the faces look up whichever way the polygon was listed.
            float area = 0;
            for (int i = 0; i < n; i++) { var a = shore[i]; var b = shore[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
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
            // The frozen sheen (feel, 10 Nov: World's half of seasons you see): ice breathes a faint cold light, so a
            // frozen lake reads as ice you can walk on, not as pale water.
            if (frozen)
            {
                float sheen = 0.14f + 0.07f * Mathf.Sin(Time.time * 0.9f);
                foreach (var m in water) if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.55f, 0.75f, 0.95f) * sheen);
            }
            if (s.LakesFrozen == frozen) return;
            frozen = s.LakesFrozen;
            foreach (var m in water) m.SetColor("_BaseColor", frozen ? IceColor : WaterColor);
            if (!frozen) foreach (var m in water) if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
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

        // Darker at night (design, 10 Nov): the seen-before veil thickens with the night mood, so the dark beyond the
        // walls feels dangerous. NightVeil is its alpha at full night.
        public float NightVeil = 0.7f;   // 11 Nov: was 0.85, the night must stay readable
        public void Show(RenderSnapshot s)
        {
            if (mat != null) { var c = FogColor; c.a = Mathf.Lerp(FogColor.a, NightVeil, NightMood.Amount); mat.SetColor("_Color", c); }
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
