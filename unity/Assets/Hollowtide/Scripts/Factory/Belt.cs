using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Factory
{
    public class BeltItem
    {
        public Kind Kind;
        public GameObject Go;
        public float S;   // metres travelled along the lane
    }

    // One belt lane: a line of points (straight pieces with corners between them). Items ride it at
    // FactoryConfig.BeltSpeed, each at least FactoryConfig.ItemSpacing behind the one in front. When
    // the front item reaches the end, the lane asks TryTake (the building at the end) to take it; if
    // the building says no, the item waits and the ones behind queue up.
    public class Lane
    {
        public readonly List<Vector3> Points;
        readonly float[] cum;
        public readonly float Length;
        public readonly List<BeltItem> ItemsOnIt = new List<BeltItem>();
        public Func<BeltItem, bool> TryTake = _ => false;
        public bool ShrinkAtEnd;   // items shrink into the building at the end
        public bool GrowAtStart;   // items grow out of the building at the start

        public Lane(List<Vector3> points)
        {
            Points = points;
            cum = new float[points.Count];
            for (int i = 1; i < points.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            Length = cum[points.Count - 1];
        }

        public Vector3 At(float s, out Vector3 dir)
        {
            s = Mathf.Clamp(s, 0f, Length);
            for (int i = 1; i < Points.Count; i++)
            {
                if (s <= cum[i] || i == Points.Count - 1)
                {
                    float seg = cum[i] - cum[i - 1];
                    dir = (Points[i] - Points[i - 1]).normalized;
                    return Vector3.Lerp(Points[i - 1], Points[i], seg > 0 ? (s - cum[i - 1]) / seg : 0f);
                }
            }
            dir = Vector3.forward;
            return Points[0];
        }

        public bool HasRoom => ItemsOnIt.Count == 0 || ItemsOnIt[ItemsOnIt.Count - 1].S >= FactoryConfig.ItemSpacing;

        public void Add(BeltItem it) { it.S = 0f; ItemsOnIt.Add(it); Place(it); }

        public void Tick(float dt)
        {
            float step = FactoryConfig.BeltSpeed * dt;
            for (int i = 0; i < ItemsOnIt.Count; i++)
            {
                var it = ItemsOnIt[i];
                float limit = i == 0 ? Length : ItemsOnIt[i - 1].S - FactoryConfig.ItemSpacing;
                it.S = Mathf.Max(it.S, Mathf.Min(it.S + step, limit));
            }
            if (ItemsOnIt.Count > 0 && ItemsOnIt[0].S >= Length - 0.001f && TryTake(ItemsOnIt[0])) ItemsOnIt.RemoveAt(0);
            foreach (var it in ItemsOnIt) Place(it);
        }

        void Place(BeltItem it)
        {
            var p = At(it.S, out var dir);
            it.Go.transform.position = p + Vector3.up * Belt.Top;
            it.Go.transform.rotation = Quaternion.LookRotation(dir);
            float scale = 1f;
            if (ShrinkAtEnd) scale = Mathf.Min(scale, Mathf.Clamp01((Length - it.S) / 0.7f));
            if (GrowAtStart) scale = Mathf.Min(scale, Mathf.Clamp01(it.S / 0.7f));
            it.Go.transform.localScale = Vector3.one * Mathf.Max(scale, 0.001f);
        }
    }

    // The look of a belt: a dark frame under every piece, a moving striped surface on the straight
    // pieces (the stripes scroll at the belt speed, so it reads as a belt even when empty) and a
    // plain square on each corner.
    public static class Belt
    {
        public const float Top = 0.26f;      // height of the belt surface, items sit on it
        const float Width = 1.0f;
        const float StripesPerMetre = 2f;
        static Texture2D stripes;
        static readonly List<(Material m, float len)> moving = new List<(Material, float)>();

        public static void Build(Lane lane, Transform parent)
        {
            var pts = lane.Points;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1];
                var b = pts[i];
                var dir = (b - a).normalized;
                // Straight piece, shortened by half a belt width where a corner sits.
                var from = i - 1 > 0 ? a + dir * Width * 0.5f : a;
                var to = i < pts.Count - 1 ? b - dir * Width * 0.5f : b;
                Straight(from, to, parent);
            }
            for (int i = 1; i < pts.Count - 1; i++) Corner(pts[i], parent);
        }

        static void Straight(Vector3 a, Vector3 b, Transform parent)
        {
            var dir = (b - a).normalized;
            float len = Vector3.Distance(a, b);
            var mid = (a + b) / 2f;
            var rot = Quaternion.LookRotation(dir);
            var frame = Box(parent, mid + Vector3.up * (Top / 2f - 0.01f), rot, new Vector3(Width, Top - 0.02f, len), new Color(0.3f, 0.26f, 0.22f));
            frame.name = "belt frame";
            // Side rails, a bit higher than the surface.
            foreach (var side in new[] { -1f, 1f })
                Box(parent, mid + rot * new Vector3(side * (Width / 2f - 0.04f), Top + 0.02f, 0), rot, new Vector3(0.08f, 0.1f, len), new Color(0.42f, 0.37f, 0.3f));
            // The moving surface: a flat quad whose texture scrolls along the belt.
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(q.GetComponent<Collider>());
            q.name = "belt surface";
            q.transform.SetParent(parent, false);
            q.transform.position = mid + Vector3.up * (Top + 0.005f);
            q.transform.rotation = rot * Quaternion.Euler(90, 0, 0);
            q.transform.localScale = new Vector3(Width - 0.16f, len, 1f);
            var m = Items.Toon(Color.white, Stripes(), 0f);
            m.SetTextureScale("_BaseMap", new Vector2(1f, len * StripesPerMetre));
            q.GetComponent<Renderer>().sharedMaterial = m;
            moving.Add((m, len));
        }

        static void Corner(Vector3 at, Transform parent)
        {
            Box(parent, at + Vector3.up * (Top / 2f - 0.01f), Quaternion.identity, new Vector3(Width, Top - 0.02f, Width), new Color(0.3f, 0.26f, 0.22f));
            Box(parent, at + Vector3.up * (Top - 0.005f), Quaternion.identity, new Vector3(Width - 0.16f, 0.02f, Width - 0.16f), new Color(0.22f, 0.2f, 0.18f));
        }

        public static GameObject Box(Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Color c, float outline = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Items.Toon(c, null, outline);
            return go;
        }

        // Light and dark bands, two per metre.
        static Texture2D Stripes()
        {
            if (stripes != null) return stripes;
            stripes = new Texture2D(2, 8) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 2; x++)
                    stripes.SetPixel(x, y, y < 2 ? new Color(0.2f, 0.19f, 0.18f) : new Color(0.36f, 0.34f, 0.31f));
            stripes.Apply();
            return stripes;
        }

        // Called every frame: move the stripes forward at the belt speed.
        public static void Scroll(float time)
        {
            float offset = -(time * FactoryConfig.BeltSpeed * StripesPerMetre) % 1f;
            foreach (var (m, _) in moving) m.SetTextureOffset("_BaseMap", new Vector2(0f, offset));
        }
    }
}
