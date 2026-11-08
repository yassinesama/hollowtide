using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.World
{
    public sealed partial class WorldGame
    {
        // Mountains and forest, drawn from the sim's own blocking grid (MapView.GridTerrain, 2 m cells):
        // one rock per rock cell and one tree group per forest cell, each fitting its cell, nothing
        // beyond the cell's edge. What you see is exactly what blocks. A cell with rock on all four
        // sides gets a tall peak, an edge cell a low rock, so a ridge reads as a ridge from above.
        // The rocks are drawn instanced with no game object each, so a phone does not carry hundreds
        // of objects. Mountains are landmarks: always drawn, dimmed and over the fog sheet until seen,
        // so the valley's shape shows from the first second (Yassine).
        struct Rock { public int Look; public Matrix4x4 Place; public float X, Z; public bool Seen; }
        readonly List<Rock> rocks = new List<Rock>();
        readonly List<InstancedBatch> rockBatches = new List<InstancedBatch>();
        readonly List<Material> mountainMats = new List<Material>();
        int mountainSeason = -1, rockFog = -1;
        Material rockDim;
        const float RockDimming = 0.5f;
        const float OldTile = 2f;   // rocks and trees are laid on 2 m blocks, the tile before the grid was halved, so a 1 m grid does not draw four times as many
        const int AfterFog = 3060;   // WorldFog draws at Transparent+50 (3050)
        static readonly Color RockGrey = new Color(0.72f, 0.7f, 0.68f), Snowy = new Color(0.88f, 0.9f, 0.95f);

        static Mesh RockMesh(string file)
        {
            var prefab = ArtTable.Model(file) ?? Resources.Load<GameObject>("World/Hex/" + file) ?? Resources.Load<GameObject>("HexFull/" + file);
            var mesh = prefab != null ? prefab.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;
            if (mesh == null) Debug.LogWarning("missing rock model " + file);
            return mesh;
        }

        void BuildMountains(MapView map)
        {
            mountainMats.Clear(); mountainSeason = -1; rockFog = -1;
            rocks.Clear(); rockBatches.Clear();
            tall.Clear(); tallFog = -1;
            if (map.GridCell <= 0f) return;
            var mat = WorldKit.Toon(RockGrey, hexTex, 3f);
            mountainMats.Add(mat);
            rockDim = WorldKit.Toon(RockGrey * RockDimming, hexTex, 3f);
            rockDim.renderQueue = AfterFog;
            var files = new[] { "mountain_A", "mountain_C", "rock_single_D" };
            foreach (var file in files) rockBatches.Add(new InstancedBatch(RockMesh(file), mat, true));
            foreach (var batch in rockBatches.ToArray()) rockBatches.Add(new InstancedBatch(batch.Mesh, rockDim, false));
            var rng = new System.Random(7);
            int w = map.GridWidth, h = map.GridHeight;
            float c = map.GridCell;
            bool IsRock(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && map.GridTerrain[y * w + x] == 3;
            // How many cells to the nearest open ground, so a ridge climbs toward its spine.
            var depth = new int[w * h];
            for (int i = 0; i < w * h; i++) depth[i] = map.GridTerrain[i] == 3 ? int.MaxValue : 0;
            int rounds = Mathf.CeilToInt(12 * OldTile / c);   // 24 m of ridge, as on the 2 m grid
            for (int round = 1; round < rounds; round++)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (depth[y * w + x] != int.MaxValue) continue;
                        bool next = false;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx >= 0 && ny >= 0 && nx < w && ny < h && depth[ny * w + nx] != int.MaxValue && depth[ny * w + nx] < round) next = true;
                            }
                        if (next) depth[y * w + x] = round;
                    }
            // The rocks are laid on a 2 m block (OldTile), as before the grid was halved: a block that is all rock
            // gets one rock, a cell of a block that is only partly rock gets its own small rock.
            int step = Mathf.Max(1, Mathf.RoundToInt(OldTile / c));
            float bc = c * step;
            bool BlockRock(int bx, int by)
            {
                for (int yy = by; yy < by + step; yy++)
                    for (int xx = bx; xx < bx + step; xx++)
                        if (!IsRock(xx, yy)) return false;
                return true;
            }
            void Lay(int look, float size, float px, float py, Quaternion turn)
            {
                var mesh = rockBatches[look].Mesh;
                if (mesh == null) return;
                // Footprint = the cell (a little over, so neighbours touch with no gap of grass).
                var b = mesh.bounds;
                float fit = size * 1.05f / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
                // The small rocks keep their own shape, a little uneven: stretched, they read as columns.
                var scale = new Vector3(fit, fit * (1f + (float)rng.NextDouble() * 0.2f), fit);
                var at = WorldKit.ToWorld(px, py);
                var seat = turn * Vector3.Scale(scale, new Vector3(-b.center.x, -b.min.y, -b.center.z));
                rocks.Add(new Rock { Look = look, Place = Matrix4x4.TRS(at + seat, turn, scale), X = at.x, Z = at.z });
            }
            for (int y = 0; y < h; y += step)
                for (int x = 0; x < w; x += step)
                {
                    if (!BlockRock(x, y))
                    {
                        for (int yy = y; yy < y + step; yy++)
                            for (int xx = x; xx < x + step; xx++)
                                if (IsRock(xx, yy)) Lay(2, c, map.GridOriginX + (xx + 0.5f) * c, map.GridOriginY + (yy + 0.5f) * c, Quaternion.Euler(0, rng.Next(4) * 90f, 0));
                        continue;
                    }
                    bool inner = BlockRock(x - step, y) && BlockRock(x + step, y) && BlockRock(x, y - step) && BlockRock(x, y + step);
                    // Depth in old 2 m tiles, so the ridges climb as they did.
                    int deep = Mathf.Min(depth[y * w + x] == int.MaxValue ? 8 : Mathf.RoundToInt(depth[y * w + x] * c / OldTile), 8);
                    var turn = Quaternion.Euler(0, rng.Next(4) * 90f, 0);
                    int look = inner ? (rng.NextDouble() < 0.5 ? 0 : 1) : 2;
                    float px = map.GridOriginX + x * c + bc / 2f, py = map.GridOriginY + y * c + bc / 2f;
                    Lay(look, bc, px, py, turn);
                    var at = WorldKit.ToWorld(px, py);
                    // From just behind the valley's edge, one peak on a staggered grid of three blocks,
                    // climbing toward the spine. Its footprint stays inside the ridge: 1.5 blocks each way.
                    int gx = x / step, gy = y / step;
                    if (deep < 2 || (gx + gy / 3) % 3 != 0 || gy % 3 != 0) continue;
                    var peak = rockBatches[rng.NextDouble() < 0.5 ? 0 : 1];
                    if (peak.Mesh == null) continue;
                    var pb = peak.Mesh.bounds;
                    float wide = bc * 3f / Mathf.Max(0.001f, Mathf.Max(pb.size.x, pb.size.z));
                    var peakScale = new Vector3(wide, wide * (0.9f + deep * 0.15f + (float)rng.NextDouble() * 0.3f), wide);
                    var peakTurn = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                    var peakSeat = peakTurn * Vector3.Scale(peakScale, new Vector3(-pb.center.x, -pb.min.y, -pb.center.z));
                    rocks.Add(new Rock { Look = rockBatches.IndexOf(peak), Place = Matrix4x4.TRS(at + peakSeat, peakTurn, peakScale), X = at.x, Z = at.z });
                }
        }

        // Every frame: the rocks near the screen, normal once seen, dimmed over the fog before that.
        void DrawRocks(RenderSnapshot s)
        {
            if (rocks.Count == 0) return;
            if (s.FogVersion != rockFog)
            {
                rockFog = s.FogVersion;
                for (int i = 0; i < rocks.Count; i++)
                {
                    var r = rocks[i];
                    r.Seen = FogRenderer.Off || FogRenderer.Known(s, r.X, r.Z);
                    rocks[i] = r;
                }
            }
            var view = WorldKit.GroundRect(rig != null ? rig.Cam : null, 12f);
            foreach (var b in rockBatches) b.Clear();
            foreach (var r in rocks)
                if (view.Contains(new Vector2(r.X, r.Z))) rockBatches[r.Seen ? r.Look : r.Look + 3].Add(r.Place);
            foreach (var b in rockBatches) b.Draw();
        }

        void BuildForest(MapView map)
        {
            if (map.GridCell <= 0f) return;
            Transform parent = null;
            var rng = new System.Random(11);
            int w = map.GridWidth, h = map.GridHeight;
            float c = map.GridCell;
            string[] models = { "Hex/tree_single_A", "Hex/tree_single_B", "World/Hex/trees_B_large", "World/Hex/trees_A_medium" };
            // One clump of trees per 2 m block (OldTile) that is all forest, one small tree per forest cell of a block that is not.
            int step = Mathf.Max(1, Mathf.RoundToInt(OldTile / c));
            bool Forest(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && map.GridTerrain[y * w + x] == 4;
            void Plant(float px, float py, float size)
            {
                if (parent == null) { parent = new GameObject("forest").transform; parent.SetParent(transform, false); }
                var t = new GameObject("trees").transform;
                t.SetParent(parent, false);
                t.position = WorldKit.ToWorld(px, py);
                t.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                int k = rng.Next(models.Length);
                // Measured across, so the crown never spreads past the cell.
                WorldKit.Model(t, models[k], hexTex, new Color(0.75f, 0.85f, 0.75f), size * 1.05f);
                tall.Add(t);
            }
            for (int y = 0; y < h; y += step)
                for (int x = 0; x < w; x += step)
                {
                    bool full = true;
                    for (int yy = y; yy < y + step; yy++)
                        for (int xx = x; xx < x + step; xx++)
                            if (!Forest(xx, yy)) full = false;
                    if (full) { Plant(map.GridOriginX + x * c + c * step / 2f, map.GridOriginY + y * c + c * step / 2f, c * step); continue; }
                    for (int yy = y; yy < y + step; yy++)
                        for (int xx = x; xx < x + step; xx++)
                            if (Forest(xx, yy)) Plant(map.GridOriginX + (xx + 0.5f) * c, map.GridOriginY + (yy + 0.5f) * c, c);
                }
        }

        // Plateaus: the raised top (the polygon at PlateauHeight), a rock cliff down every edge
        // except the ramps, and a sloped ramp from each ramp segment out to the plain.
        void BuildPlateaus(MapView map)
        {
            if (map.Plateaus.Count == 0) return;
            var top = WorldKit.Toon(new Color(0.46f, 0.62f, 0.3f), null, 0f);
            var cliff = WorldKit.Toon(new Color(0.44f, 0.4f, 0.36f), null, 2f);
            var ramp = WorldKit.Toon(new Color(0.58f, 0.48f, 0.33f), null, 0f);
            float H = Ground.PlateauHeight;
            foreach (var (poly, ramps) in map.Plateaus)
            {
                if (poly.Count < 3) continue;
                // The top: the polygon cut into triangles (ear clipping, works for any simple shape).
                var verts = new List<Vector3>();
                foreach (var (x, y) in poly) verts.Add(new Vector3(x, H, y));
                AddMesh("plateau top", verts, Triangulate(poly), top);
                // The cliff: one wall per edge, from the top down to the plain, skipping ramp stretches.
                for (int i = 0; i < poly.Count; i++)
                {
                    var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                    if (OnRamp(ramps, a, b)) continue;
                    var wall = new List<Vector3> { new Vector3(a.x, H, a.y), new Vector3(b.x, H, b.y), new Vector3(b.x, -0.05f, b.y), new Vector3(a.x, -0.05f, a.y) };
                    AddMesh("cliff", wall, new List<int> { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, cliff);
                }
                foreach (var (ax, ay, bx, by) in ramps)
                {
                    var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
                    var along = (b - a).normalized;
                    var outward = new Vector2(-along.y, along.x);
                    var mid = (a + b) / 2f;
                    if (MapView.Inside(poly, mid.x + outward.x * 0.5f, mid.y + outward.y * 0.5f)) outward = -outward;
                    var a2 = a + outward * Ground.RampLength; var b2 = b + outward * Ground.RampLength;
                    var slope = new List<Vector3> { new Vector3(a.x, H + 0.02f, a.y), new Vector3(b.x, H + 0.02f, b.y), new Vector3(b2.x, 0.02f, b2.y), new Vector3(a2.x, 0.02f, a2.y) };
                    AddMesh("ramp", slope, new List<int> { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, ramp);
                }
            }
        }

        static bool OnRamp(List<(float ax, float ay, float bx, float by)> ramps, (float x, float y) a, (float x, float y) b)
        {
            // An edge is a ramp's when the ramp's middle lies on it.
            foreach (var (ax, ay, bx, by) in ramps)
            {
                var m = new Vector2((ax + bx) / 2f, (ay + by) / 2f);
                var p = new Vector2(a.x, a.y); var q = new Vector2(b.x, b.y);
                var d = q - p;
                float t = Mathf.Clamp01(Vector2.Dot(m - p, d) / Mathf.Max(0.0001f, d.sqrMagnitude));
                if (Vector2.Distance(p + d * t, m) < 0.5f) return true;
            }
            return false;
        }

        void AddMesh(string name, List<Vector3> verts, List<int> tris, Material mat)
        {
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // Ear clipping: triangles for a simple polygon, either winding, facing up.
        static List<int> Triangulate(List<(float x, float y)> poly)
        {
            var idx = new List<int>();
            for (int i = 0; i < poly.Count; i++) idx.Add(i);
            float area = 0;
            for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Count]; area += a.x * b.y - b.x * a.y; }
            bool ccw = area > 0;
            var tris = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count];
                    var a = poly[i0]; var b = poly[i1]; var c = poly[i2];
                    float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (ccw ? cross <= 0 : cross >= 0) continue;
                    bool ear = true;
                    foreach (int j in idx)
                    {
                        if (j == i0 || j == i1 || j == i2) continue;
                        if (InTriangle(poly[j], a, b, c)) { ear = false; break; }
                    }
                    if (!ear) continue;
                    // Facing up in Unity (x, height, y): clockwise seen from above.
                    if (ccw) { tris.Add(i0); tris.Add(i2); tris.Add(i1); } else { tris.Add(i0); tris.Add(i1); tris.Add(i2); }
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) { if (ccw) { tris.Add(idx[0]); tris.Add(idx[2]); tris.Add(idx[1]); } else { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); } }
            return tris;
        }

        static bool InTriangle((float x, float y) p, (float x, float y) a, (float x, float y) b, (float x, float y) c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        // Ridges and forest are taller than the fog sheet: each piece shows only once its spot is seen.
        readonly List<Transform> tall = new List<Transform>();
        int tallFog = -1;
        void ShowTall(RenderSnapshot s)
        {
            if (tall.Count == 0 || s.FogVersion == tallFog) return;
            tallFog = s.FogVersion;
            foreach (var t in tall)
            {
                bool seen = FogRenderer.Off || FogRenderer.Known(s, t.position.x, t.position.z);
                if (t.gameObject.activeSelf != seen) t.gameObject.SetActive(seen);
            }
        }

        void ShowMountains(RenderSnapshot s)
        {
            ShowTall(s);
            DrawRocks(s);
            if (mountainMats.Count == 0 || s.Season == mountainSeason) return;   // (tall pieces handled above)
            mountainSeason = s.Season;
            var c = s.Season == 1 ? Snowy : RockGrey;   // winter: snow over the ridges
            foreach (var m in mountainMats) if (m != null && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (rockDim != null) rockDim.SetColor("_BaseColor", c * RockDimming);
        }
    }
}
