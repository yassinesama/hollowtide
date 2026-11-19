using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The enemies' road and the bare earth round each rift, worn into the ground: a strip of bare earth about a tile wide from each
    // rift to the core, there at all times (Yassine, 2026-11-06). It lies under the fog, so it dims with
    // the ground and never shows what has not been seen. One mesh holds every road, one draw on the
    // phone, rebuilt only when a road changes. Each cross section has four points: the two outer ones
    // are see through, which makes the soft edge. A rift's disc has a see through outer ring the same way.
    public sealed class EnemyRoad : MonoBehaviour
    {
        const float HalfWidth = 1.1f, Inner = 0.5f, Lift = 0.03f;
        const float OnRoad = 1f;   // half a tile from the middle of the road
        const int Smoothing = 3;   // passes that round the stairs of a diagonal made of tile centres
        const int FadeEnds = 2;    // points at each end that fade in
        const float DiscRadius = 6f;    // three tiles
        const int DiscPoints = 28;
        const byte DiscShade = 215;     // a shade darker than the road
        static readonly Color Earth = new Color(0.31f, 0.24f, 0.14f, 0.8f);

        // Set once by the world: where the rifts stand.
        public readonly List<Vector2> Rifts = new List<Vector2>();

        Mesh mesh;
        IReadOnlyList<IReadOnlyList<Hollowtide.Core.Vec2>> shown;
        readonly List<Vector3> corners = new List<Vector3>();
        readonly List<Color32> strength = new List<Color32>();
        readonly List<int> triangles = new List<int>();
        readonly List<Vector2[]> lines = new List<Vector2[]>();

        // roads: one list of tile centres per rift, in order, a new object when they change.
        // Whether a spot is the corridor's open ground (same floor as the road point, not rock nor water); set by WorldGame.
        public static System.Func<Vector2, Vector2, bool> Open;
        public static readonly List<Vector2[]> Centred = new List<Vector2[]>();   // checks: the drawn centre lines
        // 19 Nov (content 1ab76688: the map's "tracks" are painted into the ground down each corridor's middle): a map with its own tracks
        // gets no second band along the monsters' path; only the rift marks are drawn here, and the tracks are the road the checks read.
        public static List<Vector2[]> PaintedTracks;
        public void Show(IReadOnlyList<IReadOnlyList<Hollowtide.Core.Vec2>> roads)
        {
            if (roads == null || ReferenceEquals(roads, shown)) return;
            shown = roads;
            if (mesh == null) Make();
            corners.Clear(); strength.Clear(); triangles.Clear(); lines.Clear(); Centred.Clear();
            // The road's tile centres as the sim gives them (Vec2, since the snapshot moved to sim/View on 13 Nov).
            if (PaintedTracks != null && PaintedTracks.Count > 0) Centred.AddRange(PaintedTracks);
            else foreach (var tiles in roads) { var pts = new List<Vector2>(tiles.Count); foreach (var p in tiles) pts.Add(new Vector2(p.x, p.y)); AddStrip(pts); }
            foreach (var rift in Rifts) AddDisc(rift);
            mesh.Clear();
            mesh.SetVertices(corners);
            mesh.SetColors(strength);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        void Make()
        {
            mesh = new Mesh { name = "enemy road", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = gameObject.AddComponent<MeshRenderer>();
            look.sharedMaterial = new Material(Resources.Load<Shader>("World/WorldRoad"));
            look.sharedMaterial.SetColor("_BaseColor", Earth);
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void AddStrip(IReadOnlyList<Vector2> tiles)
        {
            int n = tiles.Count;
            if (n < 2) return;
            var line = new Vector2[n];
            for (int i = 0; i < n; i++) line[i] = tiles[i];
            // 19 Nov (Yassine: "the trace of the path should be right in the middle of the path, not traced to what the monsters are going
            // to go for"): each point moved to the middle of the open corridor across it (open ground on its own floor, out to 15 m each
            // side), then smoothed harder, so the dirt band runs down the corridor's centre whatever the monsters do.
            if (Open != null)
            {
                var centred = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    var d = line[Mathf.Min(n - 1, i + 1)] - line[Mathf.Max(0, i - 1)];
                    if (d.sqrMagnitude < 1e-4f) { centred[i] = line[i]; continue; }
                    var across = new Vector2(-d.y, d.x).normalized;
                    float a = 0f, b = 0f; bool ha = false, hb = false;
                    for (float s = 0.5f; s <= 15f && !(ha && hb); s += 0.5f)
                    {
                        if (!ha && !Open(line[i] - across * s, line[i])) { a = s; ha = true; }
                        if (!hb && !Open(line[i] + across * s, line[i])) { b = s; hb = true; }
                    }
                    centred[i] = ha && hb ? line[i] + across * ((b - a) * 0.5f) : line[i];
                }
                line = centred;
                for (int pass = 0; pass < Smoothing * 2; pass++) for (int i = 1; i + 1 < n; i++) line[i] = (line[i - 1] + line[i] * 2f + line[i + 1]) / 4f;
            }
            for (int pass = 0; pass < Smoothing; pass++)
            {
                var before = line[0];
                for (int i = 1; i + 1 < n; i++)
                {
                    var here = line[i];
                    line[i] = (before + here * 2f + line[i + 1]) / 4f;
                    before = here;
                }
            }
            lines.Add(line); Centred.Add(line);
            int first = corners.Count;
            for (int i = 0; i < n; i++)
            {
                var along = (line[Mathf.Min(i + 1, n - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                var side = new Vector2(-along.y, along.x);
                // The same small wander every time, so the edge is not ruled with a ruler.
                float half = HalfWidth * (1f + 0.08f * Mathf.Sin(i * 1.3f) + 0.05f * Mathf.Sin(i * 2.9f + 1f));
                byte full = (byte)(255 * Mathf.Clamp01(Mathf.Min(i, n - 1 - i) / (float)FadeEnds));
                Corner(line[i] - side * half, 0);
                Corner(line[i] - side * half * Inner, full);
                Corner(line[i] + side * half * Inner, full);
                Corner(line[i] + side * half, 0);
            }
            for (int i = 0; i + 1 < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    int a = first + i * 4 + k, b = a + 1, c = a + 4, d = c + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
        }

        // Bare earth round a rift: a middle point, a solid ring, and a see through ring outside it.
        void AddDisc(Vector2 at)
        {
            int middle = corners.Count;
            Corner(at, 255, DiscShade);
            for (int i = 0; i < DiscPoints; i++)
            {
                float a = i * Mathf.PI * 2f / DiscPoints;
                var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float edge = DiscRadius * (1f + 0.06f * Mathf.Sin(a * 3f + at.x) + 0.04f * Mathf.Sin(a * 7f + at.y));
                Corner(at + way * edge * 0.72f, 255, DiscShade);
                Corner(at + way * edge, 0, DiscShade);
                int inner = middle + 1 + i * 2, outer = inner + 1;
                int nextInner = middle + 1 + (i + 1) % DiscPoints * 2, nextOuter = nextInner + 1;
                triangles.Add(middle); triangles.Add(nextInner); triangles.Add(inner);
                triangles.Add(inner); triangles.Add(nextInner); triangles.Add(outer);
                triangles.Add(outer); triangles.Add(nextInner); triangles.Add(nextOuter);
            }
        }

        void Corner(Vector2 p, byte alpha, byte shade = 255)
        {
            corners.Add(WorldKit.ToWorld(p.x, p.y, Lift));
            strength.Add(new Color32(shade, shade, shade, alpha));
        }

        // What the hero walks on: on the visible road, in a rift's bare earth, or grass.
        public string GroundAt(Vector2 p)
        {
            foreach (var line in lines)
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    var a = line[i];
                    var along = line[i + 1] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, along) / Mathf.Max(0.0001f, along.sqrMagnitude));
                    if ((a + along * t - p).sqrMagnitude <= OnRoad * OnRoad) return "road";
                }
            foreach (var rift in Rifts)
                if ((rift - p).sqrMagnitude <= DiscRadius * DiscRadius) return "earth";
            return "grass";
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
