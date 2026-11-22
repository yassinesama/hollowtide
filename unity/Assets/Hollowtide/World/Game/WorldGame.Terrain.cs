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
            rocks.Clear(); rockBatches.Clear(); PartialRockCells = 0;
            tall.Clear(); tallFog = -1; treeTints.Clear(); treeBase.Clear(); treeAutumnShown = -1f;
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
            void Lay(int look, float size, float px, float py, Quaternion turn, float tall = 0f)
            {
                var mesh = rockBatches[look].Mesh;
                if (mesh == null) return;
                // Footprint = the cell (a little over, so neighbours touch with no gap of grass).
                var b = mesh.bounds;
                float fit = size * 1.05f / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
                // The small rocks keep their own shape, a little uneven: stretched, they read as columns.
                var scale = new Vector3(fit, fit * (1f + (float)rng.NextDouble() * 0.2f), fit);
                if (tall > 0f) scale.y = tall / Mathf.Max(0.001f, mesh.bounds.size.y) * (0.85f + (float)rng.NextDouble() * 0.3f);   // a low step of the same rock
                var at = WorldKit.ToWorld(px, py);
                var seat = turn * Vector3.Scale(scale, new Vector3(-b.center.x, -b.min.y, -b.center.z));
                rocks.Add(new Rock { Look = look, Place = Matrix4x4.TRS(at + seat, turn, scale), X = at.x, Z = at.z });
            }
            for (int y = 0; y < h; y += step)
                for (int x = 0; x < w; x += step)
                {
                    // 19 Nov (Yassine: "I also don't like the small rocks ... around the mountain. Just take them off and make extra space"):
                    // a block only partly rock gets no small rocks any more; content opens those cells as ground (PartialRockCells).
                    if (!BlockRock(x, y))
                    {
                        for (int yy = y; yy < y + step; yy++)
                            for (int xx = x; xx < x + step; xx++)
                                if (IsRock(xx, yy)) PartialRockCells++;
                        continue;
                    }
                    bool inner = BlockRock(x - step, y) && BlockRock(x + step, y) && BlockRock(x, y - step) && BlockRock(x, y + step);
                    // Depth in old 2 m tiles, so the ridges climb as they did.
                    int deep = Mathf.Min(depth[y * w + x] == int.MaxValue ? 8 : Mathf.RoundToInt(depth[y * w + x] * c / OldTile), 8);
                    var turn = Quaternion.Euler(0, rng.Next(4) * 90f, 0);
                    float px = map.GridOriginX + x * c + bc / 2f, py = map.GridOriginY + y * c + bc / 2f;
                    // 19 Nov (design, from his own shots of the morning: the big faceted masses are what he accepts; only the skirt of
                    // small columns and the firs go): the mountain's body is this morning's, a mountain block on every inner block and the
                    // peaks; an edge block draws nothing of its own, the low apron under it covers its cells (no ring, no columns).
                    // design 17:05 (the flat apron read as a grey rectangle on the grass): an edge block is a low step of the mountain's own
                    // faceted rock, about a metre tall, so the foot climbs in steps to the body; no columns, no rectangle.
                    // 19 Nov 19:20 (design, from the road picture: "a ring of small rounded grey lumps ... the rubble he asked three
                    // times to remove"): no block model of its own, inner or edge; the flat rock floor covers every rock cell and only the
                    // big peaks (6 m and up) stand on it. Nothing grey under 4 m.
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
            // 19 Nov night (the rock cells check: 68 sim rock cells along the mountain edges showed grass, one cell past the drawn edge):
            // every rock cell at the edge (an open cell beside it) inside a whole block gets its own small rock as well, so the drawn
            // rock reaches exactly as far as the cells nobody walks. The rules and his saves are untouched.
            int edgeRocks = 0;
            for (int y = 0; y < h && SmallEdgeRocks; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!IsRock(x, y)) continue;
                    int bx = x - x % step, by = y - y % step;
                    if (!BlockRock(bx, by)) continue;   // a partial block already laid one per rock cell
                    // Diagonal neighbours too (02:58 run: 34 cells left, in pairs at the ridges' corners).
                    bool edge = !IsRock(x - 1, y) || !IsRock(x + 1, y) || !IsRock(x, y - 1) || !IsRock(x, y + 1)
                             || !IsRock(x - 1, y - 1) || !IsRock(x + 1, y - 1) || !IsRock(x - 1, y + 1) || !IsRock(x + 1, y + 1);
                    if (!edge) continue;
                    Lay(2, c, map.GridOriginX + (x + 0.5f) * c, map.GridOriginY + (y + 0.5f) * c, Quaternion.Euler(0, rng.Next(4) * 90f, 0));
                    edgeRocks++;
                }
            Blocked = (cx, cy) => BlockRock(cx - cx % step, cy - cy % step);
            BuildRockMass(map, mat);
            SmallRocksDrawn = 0;
            // Every rock model counted by its drawn footprint (19:20: the 1.1 m steps passed a check that only counted the boulder model).
            foreach (var r in rocks) { var b = rockBatches[r.Look].Mesh != null ? rockBatches[r.Look].Mesh.bounds.size : Vector3.zero; var s = r.Place.lossyScale; if (Mathf.Max(Mathf.Abs(b.x * s.x), Mathf.Abs(b.z * s.z)) < 4f) SmallRocksDrawn++; }   // the small boulder model (19 Nov: the mountain's own 2 m blocks are its accepted body)
            Debug.Log($"rocks: {rocks.Count} laid, {edgeRocks} small edge rocks, {PartialRockCells} rock cells in partial blocks left undrawn (for content to open)");
            BuildRockTops(map);
        }

        // Every frame: the rocks near the screen, normal once seen, dimmed over the fog before that.
        // 17 Nov (design: flyers never inside rock): the top of the drawn rocks on a 1 m grid, from each rock's placed bounds, so a
        // flyer can be lifted over a ridge it crosses. Conservative: a rock's highest point counts over its whole footprint.
        static float[] rockTop; static int rockTopW, rockTopH; static float rockTopX, rockTopZ;
        // 19 Nov (Yassine: no small rocks around the mountains; design: a mountain is a few big masses with a clean foot): every rock cell
        // under one solid mass MassHeight tall, its face straight up from the grass on the cells' own edge, the big peaks on top.
        public const float MassHeight = 0.5f;   // a low flat apron, not a wall (19 Nov: 3.5 m read as a block)
        public int RocksLaid => rocks.Count;   // checks: rock models placed (0 on a bare map)
        public static int SmallRocksDrawn;   // checks: rock meshes under 4 m across (none since the rock mass)
        MapView massMap;
        System.Func<int, int, bool> Blocked;   // a rock cell inside a whole block (drawn by the block's rock)
        void BuildRockMass(MapView map, Material mat)
        {
            massMap = map;
            var v = new List<Vector3>(); var t = new List<int>();
            int w = map.GridWidth, h = map.GridHeight; float c = map.GridCell;
            bool Rock(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && map.GridTerrain[y * w + x] == 3;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!Rock(x, y)) continue;

                    float x0 = map.GridOriginX + x * c, y0 = map.GridOriginY + y * c, x1 = x0 + c, y1 = y0 + c;
                    // On its own cell's ground (16:58 rockcells: in a low hollow the apron at height 0 was under the ground).
                    float g = Ground.SimHeight(map, x0 + c * 0.5f, y0 + c * 0.5f), H = g + MassHeight;
                    Quad(v, t, new Vector3(x0, H, y0), new Vector3(x0, H, y1), new Vector3(x1, H, y1), new Vector3(x1, H, y0), Vector3.up);
                    if (!Rock(x - 1, y)) Quad(v, t, new Vector3(x0, H, y0), new Vector3(x0, H, y1), new Vector3(x0, g - 0.3f, y1), new Vector3(x0, g - 0.3f, y0), Vector3.left);
                    if (!Rock(x + 1, y)) Quad(v, t, new Vector3(x1, H, y0), new Vector3(x1, H, y1), new Vector3(x1, g - 0.3f, y1), new Vector3(x1, g - 0.3f, y0), Vector3.right);
                    if (!Rock(x, y - 1)) Quad(v, t, new Vector3(x0, H, y0), new Vector3(x1, H, y0), new Vector3(x1, g - 0.3f, y0), new Vector3(x0, g - 0.3f, y0), Vector3.back);
                    if (!Rock(x, y + 1)) Quad(v, t, new Vector3(x0, H, y1), new Vector3(x1, H, y1), new Vector3(x1, g - 0.3f, y1), new Vector3(x0, g - 0.3f, y1), Vector3.forward);
                }
            // Its own plain grey (16:47 run: drawn with the painted map's uv over the rock's palette it came out in blue, red, orange
            // and green slabs).
            if (v.Count > 0) AddMesh("rock mass", v, t, WorldKit.Toon(new Color(0.46f, 0.46f, 0.5f), null, 0f));
        }

        void BuildRockTops(MapView map)
        {
            rockTopX = map.GridOriginX; rockTopZ = map.GridOriginY;
            rockTopW = Mathf.CeilToInt(map.GridWidth * map.GridCell) + 1; rockTopH = Mathf.CeilToInt(map.GridHeight * map.GridCell) + 1;
            rockTop = new float[rockTopW * rockTopH];
            CrowdRenderer.RockTop = RockTopAt; EnemyPresence.RockTop = RockTopAt;
            // The rock mass: every 1 m point over a rock cell is at least its height.
            for (int z = 0; z < rockTopH; z++) for (int x = 0; x < rockTopW; x++)
            {
                int cx = Mathf.FloorToInt(x / map.GridCell), cy = Mathf.FloorToInt(z / map.GridCell);
                if (cx < map.GridWidth && cy < map.GridHeight && map.GridTerrain[cy * map.GridWidth + cx] == 3) rockTop[z * rockTopW + x] = Mathf.Max(rockTop[z * rockTopW + x], Ground.At(x + rockTopX, z + rockTopZ) + MassHeight);
            }
            foreach (var r in rocks)
            {
                var mesh = rockBatches[r.Look].Mesh;
                if (mesh == null) continue;
                var b = mesh.bounds; Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                for (int c = 0; c < 8; c++)
                {
                    var p = r.Place.MultiplyPoint3x4(new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z));
                    lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                }
                // A peak is a cone: its top only over its middle half, the rest at half its height.
                float mx = (lo.x + hi.x) * 0.5f, mz = (lo.z + hi.z) * 0.5f, rx = (hi.x - lo.x) * 0.5f, rz = (hi.z - lo.z) * 0.5f;
                for (int z = Mathf.FloorToInt(lo.z - rockTopZ); z <= Mathf.CeilToInt(hi.z - rockTopZ); z++)
                    for (int x = Mathf.FloorToInt(lo.x - rockTopX); x <= Mathf.CeilToInt(hi.x - rockTopX); x++)
                    {
                        if (x < 0 || z < 0 || x >= rockTopW || z >= rockTopH) continue;
                        float dx = Mathf.Abs(x + rockTopX - mx) / Mathf.Max(0.5f, rx), dz = Mathf.Abs(z + rockTopZ - mz) / Mathf.Max(0.5f, rz);
                        float h = Mathf.Lerp(hi.y, lo.y + (hi.y - lo.y) * 0.5f, Mathf.Clamp01(Mathf.Max(dx, dz) * 2f - 1f));
                        if (h > rockTop[z * rockTopW + x]) rockTop[z * rockTopW + x] = h;
                    }
            }
        }

        // The top of the drawn rock at a ground point (x, z in world metres), 0 where there is none.
        // 19 Nov night (the rock cells check): the rocks' real shapes as colliders, made once for a check, so a straight look down tells
        // whether drawn rock stands over a point (the boxes of RockTopAt are too generous for that).
        Transform rockShapes;
        public bool RockCoveredExact(float x, float z, float above)
        {
            if (massMap != null && Ground.SimHeight(massMap, x, z) + MassHeight > above)   // 17:02: the apron stands on its own ground, not on 0
            {
                int cx = Mathf.FloorToInt((x - massMap.GridOriginX) / massMap.GridCell), cy = Mathf.FloorToInt((z - massMap.GridOriginY) / massMap.GridCell);
                if (cx >= 0 && cy >= 0 && cx < massMap.GridWidth && cy < massMap.GridHeight && massMap.GridTerrain[cy * massMap.GridWidth + cx] == 3) return true;
            }
            if (rockShapes == null)
            {
                rockShapes = new GameObject("rock shapes (check)").transform; rockShapes.SetParent(transform, false);
                foreach (var r in rocks)
                {
                    if (r.Look < 0 || r.Look >= rockBatches.Count || rockBatches[r.Look].Mesh == null) continue;
                    var go = new GameObject("rock"); go.transform.SetParent(rockShapes, false);
                    go.transform.position = r.Place.GetColumn(3); go.transform.rotation = r.Place.rotation; go.transform.localScale = r.Place.lossyScale;
                    go.AddComponent<MeshCollider>().sharedMesh = rockBatches[r.Look].Mesh;
                }
                Physics.SyncTransforms();
            }
            var from = new Vector3(x, 400f, z);
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 800f))
                if (hit.collider != null && hit.collider.transform.parent == rockShapes && hit.point.y > above) return true;
            return false;
        }

        public static float RockTopAt(float x, float z)
        {
            if (rockTop == null) return 0f;
            int ix = Mathf.RoundToInt(x - rockTopX), iz = Mathf.RoundToInt(z - rockTopZ);
            return ix < 0 || iz < 0 || ix >= rockTopW || iz >= rockTopH ? 0f : rockTop[iz * rockTopW + ix];
        }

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
                // 18 Nov: feel's own trees (tree_conifer, tree_leafy) with leaves that turn by season, when they are in the art table.
                if (FeelTree(t, size * 1.05f, rng) != null) { tall.Add(t); return; }
                int k = rng.Next(models.Length);
                // Measured across, so the crown never spreads past the cell.
                var tree = WorldKit.Model(t, models[k], hexTex, new Color(0.75f, 0.85f, 0.75f), size * 1.05f);
                foreach (var r in tree.GetComponentsInChildren<Renderer>()) foreach (var m in r.sharedMaterials) if (m != null && m.HasProperty("_BaseColor") && treeTints.Add(m)) treeBase[m] = m.GetColor("_BaseColor");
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

        // Plateaus as a canyon (design, 11 Nov "The valley as a canyon", after Yassine's "a low straight flat grey band"; the
        // Algarve cliffs): the top out to the wandering rim (CliffShape, the same shape Ground stands things on), a sandstone
        // wall down every edge but the ramps, in horizontal bands (cream top, rust and ochre strata, a darker foot) that
        // wave a little, pushed in and out by up to 1.5 m in buttresses and gullies and flaring at the foot, a grass lip
        // over the top edge, a scree and sand strip at the foot, and the ramps down to the floor.
        const int WallRows = 8;
        // 19 Nov (groundmatch: the lip 0.45 m out plus the rim's bump reached the middle of the floor cell below, drawn 2.7 m over a
        // cell the sim has at 0, so a ghost or a body at a cliff's foot sat under it): the lip only just over the edge.
        const float LipOut = 0f, LipDrop = 0.3f, ScreeWide = 2.5f;   // 19 Nov (Yassine): nothing green past the cliff face

        // 19 Nov (design, from the abbey's new raised ground: its edge drawn as square steps, tile by tile): a small rock at the foot of
        // every outer corner of a raised ground's rim (not on a ramp), so the staircase breaks up; cells and heights unchanged.
        public static int CornerRocks, PartialRockCells;
        public static bool SmallEdgeRocks = false, CornerRocksOn = false;   // 19 Nov (Yassine): off, the small rocks are gone
        void AddCornerRocks()
        {
            CornerRocks = 0;
            if (!CornerRocksOn) return;
            if (rockBatches.Count < 3) return;
            var rng = new System.Random(11);
            int look = 2;   // rock_single_D
            var mesh = rockBatches[look].Mesh;
            if (mesh == null) return;
            var b = mesh.bounds;
            foreach (var rim in Ground.Rims)
            {
                int n = rim.Points.Count;
                if (n < 4) continue;
                for (int j = 0; j < n; j++)
                {
                    var p0 = rim.Points[(j - 1 + n) % n]; var p1 = rim.Points[j]; var p2 = rim.Points[(j + 1) % n];
                    if (rim.RampAfter[j] || rim.RampAfter[(j - 1 + n) % n]) continue;
                    Vector2 d1 = p1 - p0, d2 = p2 - p1;
                    if (d1.sqrMagnitude < 0.01f || d2.sqrMagnitude < 0.01f) continue;
                    float cross = d1.x * d2.y - d1.y * d2.x, turn = Vector2.Angle(d1, d2);
                    if (turn < 60f || cross <= 0f) continue;   // only a real outer corner (the top on the left: a left turn)
                    float size = 0.9f + (float)rng.NextDouble() * 0.7f;
                    float fit = size / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
                    var scale = new Vector3(fit, fit * (0.8f + (float)rng.NextDouble() * 0.5f), fit);
                    var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    var spot = p1 + rim.Outward[j] * 0.35f;
                    var at = new Vector3(spot.x, Ground.At(spot.x + rim.Outward[j].x, spot.y + rim.Outward[j].y), spot.y);
                    var seat = rot * Vector3.Scale(scale, new Vector3(-b.center.x, -b.min.y, -b.center.z));
                    rocks.Add(new Rock { Look = look, Place = Matrix4x4.TRS(at + seat, rot, scale), X = at.x, Z = at.z });
                    CornerRocks++;
                }
            }
        }

        void BuildPlateaus(MapView map)
        {
            if (map.Plateaus.Count == 0) return;
            AddCornerRocks();
            // On a painted map the top, the lip and the ramps wear the ground's picture (their uv is their map place).
            // All terrain: what they hide gets a silhouette (WorldSilhouette, 11 Nov).
            var top = groundPainted ? ground : WorldKit.Terrain(WorldKit.Toon(new Color(0.46f, 0.62f, 0.3f), null, 0f));
            var wallMat = WorldKit.Terrain(WorldKit.Toon(Color.white, StrataTexture(), 0f));
            var sand = WorldKit.Terrain(WorldKit.Toon(new Color(0.55f, 0.45f, 0.31f), null, 0f));
            var ramp = groundPainted ? ground : WorldKit.Terrain(WorldKit.Toon(new Color(0.58f, 0.48f, 0.33f), null, 0f));
            float H = Ground.PlateauHeight;   // set per plateau below
            bool simRamps = map.GridRampRise.Length == map.GridLevel.Length && map.GridLevel.Length > 0;
            // 16 Nov, design after the rampcheck pictures: the ramp's sides were grass, a green wall down to the floor; they wear
            // the cliff rocks' grey now, so the ramp reads as a stone causeway up to the pad.
            var rampSide = WorldKit.Terrain(WorldKit.Toon(new Color(0.42f, 0.42f, 0.46f), null, 0f));
            // 16:58 lookaround: the cliff's strata material on the ramp sides took the map's paint uv (stray stripes); a plain dirt.
            if (simRamps) BuildRamps(map, ramp, WorldKit.Terrain(WorldKit.Toon(new Color(0.47f, 0.31f, 0.18f), null, 0f)));   // 19 Nov (his 15:54 shots: a dark grey wedge): the ramp's sides are the cliff's dirt
            for (int pi = 0; pi < map.Plateaus.Count; pi++)
            {
                var (poly, ramps) = map.Plateaus[pi];
                if (poly.Count < 3) continue;
                H = Ground.HeightOf(pi);   // 17 Nov: each plateau as high as its map says
                // The top: one square per cell of this plateau at its height (19 Nov, his 13:11 shot: the top cut into triangles from a
                // jagged cell outline spanned a notch and lay flat over ramp cells, a dark wedge where the sim had a slope).
                if (map.GridCell > 0f && map.GridLevel.Length == map.GridWidth * map.GridHeight)
                {
                    var tv = new List<Vector3>(); var tt = new List<int>();
                    float gc = map.GridCell;
                    for (int cy = 0; cy < map.GridHeight; cy++)
                        for (int cx = 0; cx < map.GridWidth; cx++)
                        {
                            int ci = cy * map.GridWidth + cx;
                            if (map.GridLevel[ci] != pi + 1) continue;   // a raised cell flagged ramp (its run's top) is flat at the top too (13:40 groundmatch: 20 holes)
                            float x0 = map.GridOriginX + cx * gc, y0 = map.GridOriginY + cy * gc;
                            int b0 = tv.Count;
                            tv.Add(new Vector3(x0, H, y0)); tv.Add(new Vector3(x0, H, y0 + gc)); tv.Add(new Vector3(x0 + gc, H, y0 + gc)); tv.Add(new Vector3(x0 + gc, H, y0));
                            tt.Add(b0); tt.Add(b0 + 1); tt.Add(b0 + 2); tt.Add(b0); tt.Add(b0 + 2); tt.Add(b0 + 3);
                        }
                    if (tv.Count > 0) AddMesh("plateau top", tv, tt, top);
                }
                foreach (var rim in Ground.Rims)
                {
                if (rim.Plateau != pi) continue;
                int n = rim.Points.Count;
                if (n < 3) continue;

                // The wall: one column of WallRows + 1 points under each rim point, pushed out and in.
                var wv = new List<Vector3>(); var wuv = new List<Vector2>(); var wt = new List<int>();
                var lv = new List<Vector3>(); var lt = new List<int>();
                var gv = new List<Vector3>(); var gt = new List<int>();
                var columns = new int[n];
                for (int j = 0; j < n; j++)
                {
                    columns[j] = wv.Count;
                    float s = rim.Along[j];
                    for (int r = 0; r <= WallRows; r++)
                    {
                        float y = H * (1f - r / (float)WallRows);
                        var at = rim.Points[j] + rim.Outward[j] * Push(s, y, H);
                        wv.Add(new Vector3(at.x, r == WallRows ? -0.05f : y, at.y));
                        float wave = 0.5f * (CliffShape.Noise(s * 0.05f, 3.3f) * 2f - 1f);
                        wuv.Add(new Vector2(s / 6f, Mathf.Clamp01((y + wave) / H)));
                    }
                }
                for (int j = 0; j < n; j++)
                {
                    if (rim.RampAfter[j]) continue;
                    int k = (j + 1) % n;
                    var outward = ((rim.Outward[j] + rim.Outward[k]) * 0.5f).normalized;
                    for (int r = 0; r < WallRows; r++)
                        QuadIdx(wv, wt, columns[j] + r, columns[k] + r, columns[k] + r + 1, columns[j] + r + 1, new Vector3(outward.x, 0f, outward.y));
                    // The grass lip: out over the top of the wall and a little down.
                    var a = rim.Points[j]; var b = rim.Points[k];
                    var ao = a + rim.Outward[j] * LipOut; var bo = b + rim.Outward[k] * LipOut;
                    Quad(lv, lt, new Vector3(a.x, H + 0.01f, a.y), new Vector3(b.x, H + 0.01f, b.y), new Vector3(bo.x, H - LipDrop, bo.y), new Vector3(ao.x, H - LipDrop, ao.y), new Vector3(outward.x, 1f, outward.y));
                    // The scree: sand and stones from the foot out about ScreeWide metres, a ragged outer edge.
                    var fa = new Vector2(wv[columns[j] + WallRows].x, wv[columns[j] + WallRows].z);
                    var fb = new Vector2(wv[columns[k] + WallRows].x, wv[columns[k] + WallRows].z);
                    float wa = ScreeWide * (0.6f + 0.8f * CliffShape.Noise(rim.Along[j] * 0.4f, 9f));
                    float wb = ScreeWide * (0.6f + 0.8f * CliffShape.Noise(rim.Along[k] * 0.4f, 9f));
                    var fa2 = fa + rim.Outward[j] * wa; var fb2 = fb + rim.Outward[k] * wb;
                    Quad(gv, gt, new Vector3(fa.x, 0.05f, fa.y), new Vector3(fb.x, 0.05f, fb.y), new Vector3(fb2.x, 0.03f, fb2.y), new Vector3(fa2.x, 0.03f, fa2.y), Vector3.up);
                }
                AddMeshUv("cliff", wv, wuv, wt, wallMat);
                AddMesh("cliff lip", lv, lt, top);
                AddMesh("cliff scree", gv, gt, sand);
                }

                if (simRamps) continue;   // drawn once below from the sim's ramp cells
                foreach (var (ax, ay, bx, by) in ramps)
                {
                    var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
                    var along = (b - a).normalized;
                    var outward = new Vector2(-along.y, along.x);
                    var mid = (a + b) / 2f;
                    if (MapView.Inside(poly, mid.x + outward.x * 0.5f, mid.y + outward.y * 0.5f)) outward = -outward;
                    var a2 = a + outward * Ground.RampLength; var b2 = b + outward * Ground.RampLength;
                    var rv = new List<Vector3>(); var rt = new List<int>();
                    Quad(rv, rt, new Vector3(a.x, H + 0.02f, a.y), new Vector3(b.x, H + 0.02f, b.y), new Vector3(b2.x, 0.02f, b2.y), new Vector3(a2.x, 0.02f, a2.y), Vector3.up);
                    AddMesh("ramp", rv, rt, ramp);
                }
            }
        }

        // The ramps from the sim's own ramp cells (11 Nov night, sim 2eea63b): every low ramp cell is a small grid whose
        // heights are Ground.SimHeight, the same numbers bodies stand on, and a skirt down to the floor along every side
        // that meets plain floor, so a ramp never floats.
        void BuildRamps(MapView map, Material mat, Material sideMat)
        {
            const int Sub = 4;
            float c = map.GridCell, step = c / Sub;
            var v = new List<Vector3>(); var t = new List<int>();
            var sv = new List<Vector3>(); var st = new List<int>();
            bool LowRamp(int cx, int cy)
            {
                if (cx < 0 || cy < 0 || cx >= map.GridWidth || cy >= map.GridHeight) return false;
                int i = cy * map.GridWidth + cx;
                return map.GridLevel[i] == 0 && map.GridRamp[i];
            }
            bool Floor(int cx, int cy) => cx >= 0 && cy >= 0 && cx < map.GridWidth && cy < map.GridHeight && map.GridLevel[cy * map.GridWidth + cx] == 0 && !LowRamp(cx, cy);
            // 22 Nov (screens' ghostground: the abbey ramp's west side drawn up to 1.5 m under the rules' ground): a point on a cell's
            // edge is the NEXT cell's ground, so a ramp cell's north and east edges sank to the floor beside it. Each cell is drawn from its
            // own ground, read just inside its edges (along the slope the next ramp cell has the same height there; beside it the
            // skirt covers the drop to the floor).
            float cellX = 0f, cellY = 0f;
            const float In = 0.001f;
            Vector3 At(float x, float y) => new Vector3(x, Ground.SimHeight(map, Mathf.Clamp(x, cellX + In, cellX + c - In), Mathf.Clamp(y, cellY + In, cellY + c - In)) + 0.02f, y);
            void Flush()
            {
                if (v.Count > 0) { AddMesh("ramp", v, t, mat); v = new List<Vector3>(); t = new List<int>(); }
            }
            for (int cy = 0; cy < map.GridHeight; cy++)
                for (int cx = 0; cx < map.GridWidth; cx++)
                {
                    if (!LowRamp(cx, cy)) continue;
                    float x0 = map.GridOriginX + cx * c, y0 = map.GridOriginY + cy * c;
                    cellX = x0; cellY = y0;
                    // Inside a cell the slope is one plane.
                    for (int j = 0; j < Sub; j++)
                        for (int i = 0; i < Sub; i++)
                        {
                            float xa = x0 + i * step, ya = y0 + j * step;
                            Quad(v, t, At(xa, ya), At(xa + step, ya), At(xa + step, ya + step), At(xa, ya + step), Vector3.up);
                        }
                    if (v.Count > 60000) Flush();
                    // Skirts on the sides that meet plain floor.
                    if (Floor(cx, cy - 1)) Skirt(sv, st, map, x0, y0, x0 + c, y0, new Vector3(0, 0, -1));
                    if (Floor(cx + 1, cy)) Skirt(sv, st, map, x0 + c, y0, x0 + c, y0 + c, new Vector3(1, 0, 0));
                    if (Floor(cx, cy + 1)) Skirt(sv, st, map, x0 + c, y0 + c, x0, y0 + c, new Vector3(0, 0, 1));
                    if (Floor(cx - 1, cy)) Skirt(sv, st, map, x0, y0 + c, x0, y0, new Vector3(-1, 0, 0));
                }
            Flush();
            if (sv.Count > 0) AddMesh("ramp side", sv, st, sideMat);
        }

        static void Skirt(List<Vector3> v, List<int> t, MapView map, float ax, float ay, float bx, float by, Vector3 facing)
        {
            // Just inside the cell, so the height is this cell's, not the floor cell's next to it.
            var inward = -facing * 0.001f;
            float ha = Ground.SimHeight(map, ax + inward.x, ay + inward.z), hb = Ground.SimHeight(map, bx + inward.x, by + inward.z);
            if (ha < 0.03f && hb < 0.03f) return;
            Quad(v, t, new Vector3(ax, ha + 0.02f, ay), new Vector3(bx, hb + 0.02f, by), new Vector3(bx, 0f, by), new Vector3(ax, 0f, ay), facing);
            // And its back (his 15:54 shot: a black gap where a side faced away from the camera): seen from either side.
            Quad(v, t, new Vector3(ax, ha + 0.02f, ay), new Vector3(bx, hb + 0.02f, by), new Vector3(bx, 0f, by), new Vector3(ax, 0f, ay), -facing);
        }

        // How far the wall stands out (+) or in (-) from the rim at this height: buttresses and gullies along the rim,
        // a little rough per row, nothing at the very top (it meets the rim and its lip), and flaring out at the foot.
        static float Push(float s, float y, float h)
        {
            float bn = CliffShape.Noise(s * 0.3f, 1.7f) * 2f - 1f;
            float buttress = Mathf.Sign(bn) * Mathf.Pow(Mathf.Abs(bn), 0.6f);
            float rough = CliffShape.Noise(s * 0.9f, y * 0.7f + 20f) * 2f - 1f;
            float fromTop = Mathf.Clamp01((h - y) / 1.2f);
            float foot = 1f - y / h;
            // Never out past the rim (11 Nov night): the rim's own bumps are already the CliffShape.Bump allowed onto the floor
            // cells bodies walk on, so buttresses and the foot only go in.
            // 19 Nov (his 15:54 shot: a sawtooth of teeth along a straight rim; design: straight rim, straight cliff face): no buttress,
            // gully or foot flare any more, the face stands on the rim.
            return 0f * Mathf.Clamp(fromTop * (1.1f * buttress + 0.35f * rough) + 1.2f * foot * foot * foot, -1.5f, 0f);
        }

        // A quad whose face looks toward facing (its winding picked so), added to the lists.
        static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            AddQuad(t, v, i, i + 1, i + 2, i + 3, facing);
        }

        static void QuadIdx(List<Vector3> v, List<int> t, int a, int b, int c, int d, Vector3 facing) => AddQuad(t, v, a, b, c, d, facing);

        static void AddQuad(List<int> t, List<Vector3> v, int a, int b, int c, int d, Vector3 facing)
        {
            // Unity's front face is clockwise seen from the front: cross(b - a, c - a) points to the front.
            bool flip = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), facing) < 0f;
            if (!flip) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
            else { t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c); }
        }

        // The sandstone's bands, foot (v 0) to top (v 1): a darker foot, rust and ochre strata, a cream top.
        static Texture2D StrataTexture()
        {
            var bands = new (float upTo, Color c)[]
            {
                (0.12f, new Color(0.24f, 0.17f, 0.12f)), (0.30f, new Color(0.42f, 0.23f, 0.13f)), (0.38f, new Color(0.53f, 0.39f, 0.2f)),
                (0.48f, new Color(0.47f, 0.29f, 0.17f)), (0.66f, new Color(0.56f, 0.42f, 0.23f)), (0.72f, new Color(0.43f, 0.25f, 0.15f)),
                (0.88f, new Color(0.6f, 0.49f, 0.31f)), (1.01f, new Color(0.65f, 0.6f, 0.47f)),
            };
            const int Tall = 128;
            var tex = new Texture2D(1, Tall, TextureFormat.RGBA32, false) { name = "cliff strata", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < Tall; i++)
            {
                float v = (i + 0.5f) / Tall;
                var c = bands[bands.Length - 1].c;
                foreach (var (upTo, col) in bands) if (v < upTo) { c = col; break; }
                tex.SetPixel(0, i, c);
            }
            tex.Apply();
            return tex;
        }

        // One mesh under the world: its points, its texture coordinates (none: the map's paint ones when the ground is painted), its
        // triangles, its material. The one place a terrain mesh is made (20 Nov: two copies of these lines stood here).
        void AddMeshUv(string name, List<Vector3> verts, List<Vector2> uv, List<int> tris, Material mat)
        {
            var mesh = new Mesh { indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            if (uv != null) mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        public static readonly List<string> WrongPaint = new List<string>();
        void AddMesh(string name, List<Vector3> verts, List<int> tris, Material mat)
        {
            List<Vector2> uv = null;
            if (groundPainted) { uv = new List<Vector2>(verts.Count); foreach (var v in verts) uv.Add(GroundPaint.UvOf(v.x, v.z)); }
            // Checks (16:47 run: the rock apron took the map's paint uv over the rock palette and came out in random colours): a surface
            // given the map's uv must wear the map's own picture, or no picture at all.
            if (groundPainted && mat != null && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null && mat.GetTexture("_BaseMap") != ground.GetTexture("_BaseMap")) WrongPaint.Add(name);
            AddMeshUv(name, verts, uv, tris, mat);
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
            var c = s.Winter ? Snowy : RockGrey;   // winter: snow over the ridges
            foreach (var m in mountainMats) if (m != null && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (rockDim != null) rockDim.SetColor("_BaseColor", c * RockDimming);
        }
    }
}
