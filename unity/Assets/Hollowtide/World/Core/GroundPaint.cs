using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The ground as one painted picture over the whole map (design, 10 Nov "Ground texture and map detail"), from
    // content's ground zones: grass on the high ground, a darker and cooler valley floor, mud at the lake shores, and
    // the blight round each rift (dark cracked soil with a purple tinge, a ragged edge into the grass). The ground
    // nearest the Hearthfire is the greenest ("we are the nature side"). Cart tracks are worn dirt. Depth: a soft
    // shadow line on the floor under every cliff and a light rim along the cliff tops.
    // The idea is the one Tandem's board uses: each terrain's base colour times a smooth, patchy noise, so a wide
    // field never reads as one flat colour. Built once per map, a few hundred thousand pixels, no art files.
    // Winter is not painted: the toon shader's snow whitens every face that looks up, the ground included.
    public static class GroundPaint
    {
        // Half a metre a pixel, never more than MaxSide pixels a side (the phone keeps it smaller).
        const float MetresPerPixel = 0.5f;
        const int MaxSide = 1024, MaxSideWeb = 512;
        // Scree: content's sand and stones zone along the cliff feet (11 Nov canyon), the same sand as the drawn scree strip.
        static readonly Color Scree = new Color(0.55f, 0.45f, 0.31f);
        static readonly Color High = new Color(0.42f, 0.62f, 0.28f), Floor = new Color(0.24f, 0.38f, 0.27f),
            Shore = new Color(0.43f, 0.37f, 0.26f), Blight = new Color(0.27f, 0.22f, 0.24f), DeepBlight = new Color(0.13f, 0.08f, 0.15f), Crack = new Color(0.08f, 0.05f, 0.1f),
            Dirt = new Color(0.5f, 0.41f, 0.28f), Lush = new Color(0.36f, 0.7f, 0.24f);
        const float EdgeJitter = 2.5f, HearthGreen = 30f, ShadowReach = 2.5f, ShadowDark = 0.35f, RimReach = 0.8f, RimLight = 0.15f;

        // The map's left, bottom, width and height in metres, for the uv of every ground mesh (UvOf).
        public static Rect Bounds { get; private set; }
        public static Vector2 UvOf(float x, float y) => new Vector2((x - Bounds.x) / Bounds.width, (y - Bounds.y) / Bounds.height);

        // Null when the map has no ground zones (the old flat ground stays).
        public static Texture2D Paint(MapView map, Vector2 hearth)
        {
            if (map.GroundZones.Count == 0 || map.Width <= 0f || map.Height <= 0f) return null;
            Bounds = new Rect(-map.Width / 2f, -map.Height / 2f, map.Width, map.Height);
            int side = Application.platform == RuntimePlatform.WebGLPlayer ? MaxSideWeb : MaxSide;
            float mpp = Mathf.Max(MetresPerPixel, Mathf.Max(map.Width, map.Height) / side);
            int w = Mathf.CeilToInt(map.Width / mpp), h = Mathf.CeilToInt(map.Height / mpp);
            var px = new Color[w * h];
            var zoneColour = new Dictionary<string, Color> { { "high", High }, { "floor", Floor }, { "shore", Shore }, { "rift", Blight }, { "scree", Scree } };
            var isRift = new bool[w * h];

            for (int py = 0; py < h; py++)
                for (int qx = 0; qx < w; qx++)
                {
                    float x = Bounds.x + (qx + 0.5f) * mpp, y = Bounds.y + (py + 0.5f) * mpp;
                    // A jittered point for the zone test, so every edge is ragged, not ruled.
                    float jx = x + (Fractal(x * 0.15f, y * 0.15f, 3) - 0.5f) * 2f * EdgeJitter;
                    float jy = y + (Fractal(x * 0.15f + 17f, y * 0.15f + 5f, 3) - 0.5f) * 2f * EdgeJitter;
                    var c = High; bool rift = false;
                    foreach (var (zone, poly) in map.GroundZones)
                        if (zone != "rift" && MapView.Inside(poly, jx, jy) && zoneColour.TryGetValue(zone, out var zc)) c = zc;
                    px[py * w + qx] = c;
                    isRift[py * w + qx] = rift;
                }

            Blur(px, w, h, Mathf.Max(1, Mathf.RoundToInt(1.5f / mpp)));
            // The blight as a gradient from each rift (Yassine, 10 Nov: "a gradient from the rift to outside"): each
            // rift zone's reach is its mean distance to its own outline; darkest at the rift, full blight to two
            // thirds of the reach, then a ragged fade (the outer third) into the grass.
            var blights = new List<(Vector2 at, float reach)>();
            foreach (var (zone, poly) in map.GroundZones)
            {
                if (zone != "rift") continue;
                Vector2 mid = default; foreach (var (vx, vy) in poly) mid += new Vector2(vx, vy); mid /= poly.Count;
                var at = mid; float bd = float.MaxValue;
                foreach (var (_, rx, ry) in map.Rifts) { float d = Vector2.Distance(new Vector2(rx, ry), mid); if (d < bd) { bd = d; at = new Vector2(rx, ry); } }
                float reach = 0f; foreach (var (vx, vy) in poly) reach += Vector2.Distance(new Vector2(vx, vy), at); reach /= poly.Count;
                if (reach > 1f) blights.Add((at, reach));
            }
            // Worked out once: each track's box (most pixels skip it), each plateau's cliff edges (ramps left out).
            var trackBox = new List<Rect>();
            foreach (var (pts, width) in map.Tracks)
            {
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var (tx, ty) in pts) { x0 = Mathf.Min(x0, tx); y0 = Mathf.Min(y0, ty); x1 = Mathf.Max(x1, tx); y1 = Mathf.Max(y1, ty); }
                float m = width + 1f;
                trackBox.Add(Rect.MinMaxRect(x0 - m, y0 - m, x1 + m, y1 + m));
            }
            var cliffs = new List<List<((float x, float y) a, (float x, float y) b)>>();
            foreach (var (poly, ramps) in map.Plateaus) cliffs.Add(CliffEdges(poly, ramps));

            for (int py = 0; py < h; py++)
                for (int qx = 0; qx < w; qx++)
                {
                    int i = py * w + qx;
                    float x = Bounds.x + (qx + 0.5f) * mpp, y = Bounds.y + (py + 0.5f) * mpp;
                    var c = px[i];
                    float blight = 0f, deep = 0f;
                    foreach (var (at, reach) in blights)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), at) + (Fractal(x * 0.18f + 71f, y * 0.18f, 3) - 0.5f) * reach * 0.35f;
                        float k = Mathf.Clamp01((reach - d) / (reach / 3f));
                        if (k > blight) { blight = k * k * (3f - 2f * k); deep = Mathf.Clamp01(1f - d / (reach * 0.6f)); }
                    }
                    isRift[i] = blight > 0.3f;
                    if (blight > 0f) c = Color.Lerp(c, Color.Lerp(Blight, DeepBlight, deep), blight);
                    // The greenest ground round the fire.
                    float dh = Vector2.Distance(new Vector2(x, y), hearth);
                    if (dh < HearthGreen && !isRift[i]) { float k = 1f - dh / HearthGreen; c = Color.Lerp(c, Lush, k * k * 0.6f); }
                    // Blight: cracks, darker and a little purple.
                    if (blight > 0.2f)
                    {
                        float r = Mathf.Abs(Fractal(x * 0.35f + 40f, y * 0.35f, 2) - 0.5f);
                        if (r < 0.035f) c = Color.Lerp(c, Crack, (1f - r / 0.035f) * blight);
                    }
                    // Worn cart tracks.
                    for (int t = 0; t < map.Tracks.Count; t++)
                    {
                        if (!trackBox[t].Contains(new Vector2(x, y))) continue;
                        var (pts, width) = map.Tracks[t];
                        float d = DistanceToLine(pts, x, y);
                        float half = width * 0.5f;
                        if (d < half + 0.6f) c = Color.Lerp(c, Dirt, Mathf.Clamp01((half + 0.6f - d) / 0.6f) * 0.85f);
                    }
                    // Depth at the cliffs.
                    for (int pl = 0; pl < map.Plateaus.Count; pl++)
                    {
                        var poly = map.Plateaus[pl].polygon;
                        float d = float.MaxValue;
                        foreach (var (a, b) in cliffs[pl]) d = Mathf.Min(d, Segment(a, b, x, y));
                        if (d > ShadowReach) continue;
                        if (MapView.Inside(poly, x, y)) { if (d < RimReach) c = Color.Lerp(c, Color.white, RimLight * (1f - d / RimReach)); }
                        else c *= 1f - ShadowDark * (1f - d / ShadowReach);
                    }
                    // Tandem's idea: a smooth patchy blotch (about 8 m) and a fine grain, so no field is one flat colour.
                    // Stronger after Yassine's "the exact same color everywhere": wide soft swells (about 25 m), patches
                    // (about 8 m), a fine grain, and a slow drift between yellow-green and blue-green.
                    float swell = 0.82f + 0.36f * Fractal(x * 0.04f + 3f, y * 0.04f + 11f, 2);
                    float blotch = 0.88f + 0.24f * Fractal(x * 0.12f, y * 0.12f, 3);
                    float grain = 0.95f + 0.1f * Fractal(x * 1.1f + 9f, y * 1.1f + 3f, 1);
                    float hue = Fractal(x * 0.03f + 50f, y * 0.03f + 20f, 2) - 0.5f;
                    c *= swell * blotch * grain;
                    c.r *= 1f + 0.24f * hue; c.b *= 1f - 0.3f * hue;
                    c.a = 1f;
                    px[i] = c;
                }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "ground paint", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        // A box blur, across then down, radius r pixels.
        static void Blur(Color[] px, int w, int h, int r)
        {
            var tmp = new Color[px.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color s = default; int n = 0;
                    for (int k = -r; k <= r; k++) { int xx = x + k; if (xx < 0 || xx >= w) continue; s += px[y * w + xx]; n++; }
                    tmp[y * w + x] = s / n;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color s = default; int n = 0;
                    for (int k = -r; k <= r; k++) { int yy = y + k; if (yy < 0 || yy >= h) continue; s += tmp[yy * w + x]; n++; }
                    px[y * w + x] = s / n;
                }
        }

        static float DistanceToLine(List<(float x, float y)> pts, float x, float y)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < pts.Count; i++) best = Mathf.Min(best, Segment(pts[i], pts[i + 1], x, y));
            return best;
        }

        // A plateau's cliff edges: every edge but the ones a ramp sits on.
        static List<((float x, float y) a, (float x, float y) b)> CliffEdges(List<(float x, float y)> poly, List<(float ax, float ay, float bx, float by)> ramps)
        {
            var l = new List<((float, float), (float, float))>();
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                bool ramp = false;
                foreach (var (ax, ay, bx, by) in ramps)
                    if (Segment(a, b, (ax + bx) / 2f, (ay + by) / 2f) < 0.5f) { ramp = true; break; }
                if (!ramp) l.Add((a, b));
            }
            return l;
        }

        static float Segment((float x, float y) a, (float x, float y) b, float x, float y)
        {
            float vx = b.x - a.x, vy = b.y - a.y, len2 = vx * vx + vy * vy;
            float t = len2 > 0f ? Mathf.Clamp01(((x - a.x) * vx + (y - a.y) * vy) / len2) : 0f;
            float dx = a.x + vx * t - x, dy = a.y + vy * t - y;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // Smooth value noise, 0 to 1, summed over octaves.
        static float Fractal(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (int o = 0; o < octaves; o++) { sum += Value(x, y) * amp; total += amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
            return sum / total;
        }

        static float Value(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }
    }
}
