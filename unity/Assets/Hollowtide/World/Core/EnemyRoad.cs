using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The enemies' road, worn into the ground: a strip of bare earth about a tile wide from each known
    // rift to the core, there at all times (Yassine, 2026-11-06). It lies under the fog, so it dims with
    // the ground and never shows what has not been seen. One mesh holds every road, one draw on the
    // phone, rebuilt only when a road changes. Each cross section has four points: the two outer ones
    // are see through, which makes the soft edge.
    public sealed class EnemyRoad : MonoBehaviour
    {
        const float HalfWidth = 1.1f, Inner = 0.5f, Lift = 0.03f;
        const int Smoothing = 3;   // passes that round the stairs of a diagonal made of tile centres
        const int FadeEnds = 2;    // points at each end that fade in
        static readonly Color Earth = new Color(0.31f, 0.24f, 0.14f, 0.8f);

        Mesh mesh;
        IReadOnlyList<IReadOnlyList<Vector2>> shown;
        readonly List<Vector3> corners = new List<Vector3>();
        readonly List<Color32> strength = new List<Color32>();
        readonly List<int> triangles = new List<int>();

        // roads: one list of tile centres per known rift, in order, a new object when they change.
        public void Show(IReadOnlyList<IReadOnlyList<Vector2>> roads)
        {
            if (roads == null || ReferenceEquals(roads, shown)) return;
            shown = roads;
            if (mesh == null) Make();
            corners.Clear(); strength.Clear(); triangles.Clear();
            foreach (var tiles in roads) AddStrip(tiles);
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

        void Corner(Vector2 p, byte alpha)
        {
            corners.Add(WorldKit.ToWorld(p.x, p.y, Lift));
            strength.Add(new Color32(255, 255, 255, alpha));
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
