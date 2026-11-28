using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Buildings from the snapshot. A table (filled by the game layer) maps a building kind name to a
    // function that builds its model; this renderer keeps one model per building id, adds new ones,
    // removes gone ones, swaps a building to its wreck model when the snapshot says it was destroyed,
    // and shakes a building for a moment when it takes damage.
    public sealed class BuildingRenderer : MonoBehaviour
    {
        public readonly Dictionary<string, Func<Transform, GameObject>> Makers = new Dictionary<string, Func<Transform, GameObject>>();
        public Func<Transform, GameObject> Fallback;

        // Looks that win over Makers, by kind. They last across runs, so fill this once.
        public static readonly Dictionary<string, Func<Transform, GameObject>> LooksFirst = new Dictionary<string, Func<Transform, GameObject>>();

        // A building's look: LooksFirst, then Makers. Null if neither has it.
        // Whether a kind has a model of its own, without making one (making some, the Hearthfire, rebinds a live look; parade, 13 Nov).
        public bool HasModel(string kind) => kind != null && (LooksFirst.ContainsKey(kind) || Makers.ContainsKey(kind));

        public GameObject Make(string kind, Transform root, bool stone = false, int level = 0, string tierModel = null, int tier = 0)
        {
            if (kind == null) return null;
            if (!LooksFirst.TryGetValue(kind, out var make) && !Makers.TryGetValue(kind, out make)) return null;
            MakingStone = stone; MakingLevel = LevelOf(stone, level); MakingTierModel = tierModel; MakingTier = tier;
            try { var go = make(root); LightSnow(go); return go; } finally { MakingStone = false; MakingLevel = 1; MakingTierModel = null; MakingTier = 0; }
        }
        // The level a building is made at: its own, or 2 for a stone one, else the wooden 1. The model and the plinth both read it.
        static int LevelOf(bool stone, int level) => level > 0 ? level : stone ? 2 : 1;
        // 19 Nov (sim 0996268c, tower tiers from content: wood, plank, stone, iron): the model key of the tier being made, "" or null its own.
        public string MakingTierModel;
        public int MakingTier;   // FTT-372: the plank steps taken (the snapshot's BuildingTier), for a kind whose plank step is a file of its own (<file>_plank)

        // Winter on a building is patches of snow on its up faces, never a cap or a coat (13 Nov, Yassine: "why during the winter
        // all building have a roof", then "some snow residuals on them to show it's winter"): WorldKit.SnowPatches.
        static void LightSnow(GameObject go) => WorldKit.SnowPatches(go);

        public Func<Transform, GameObject> Wreck;
        readonly HashSet<string> boxed = new HashSet<string>();
        public IReadOnlyCollection<string> Boxed => boxed;   // kinds drawn as the stand-in box this run (the stand-in gate)
        public IReadOnlyList<string> KindNames;

        sealed class Entry { public Transform Root, Model; public bool Wrecked, Stone; public int Level, Tier; public string TierModel; public Vector3 Home; public float Shake; public GameObject Frame; public float FrameTop; public bool OnSite, Mending; public Transform Hammer; public int SiteStamp; public bool Measured; public float Top; public Vector3 Mid; public Plinth Base; }
        // Set while a maker runs: the building being made is stone (level 2), not the wooden level 1.
        public bool MakingStone;
        // 18 Nov (feel cf2dc17c): the level being made, 1 wood, 2 stone, 3 iron (RenderSnapshot.BuildingLevel).
        public int MakingLevel = 1;
        // The footprint's width in world units (tiles times the tile size) of the building whose model is
        // being made, for the wreck and the plain block; one tile when unknown.
        public float MakingWidth = RenderSnapshot.TileSize;
        // Called when a standing building turns from wood to stone (the upgrade): where it stands.
        public System.Action<Vector3> Upgraded;
        readonly Dictionary<int, Entry> byId = new Dictionary<int, Entry>();
        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<int> gone = new List<int>();
        int version = -1;
        // The buildings drawn in batches (14 Nov, batching step 2: about 14 parts a building, each its own draw call). What the feel and
        // game layers add to a building later (moving parts, racks, lamps) is taken at the next look round, every RescanEvery frames.
        readonly RendererBatcher batcher = new RendererBatcher();
        const int RescanEvery = 30;
        int rescan;
        public int BatchedRenderers => batcher.Taken;
        public int BatchGroups => batcher.GroupsDrawn;

        // Draws the batched buildings, after every layer moved this frame's parts.
        public void DrawBatched()
        {
            if (++rescan >= RescanEvery) { rescan = 0; batcher.Take(transform); }
            batcher.Draw();
        }

        // The model root of a building id, or null. The game layer uses it for effects on top.
        public Transform Find(int id) => byId.TryGetValue(id, out var e) ? e.Root : null;

        // How high the scaffold round this building reaches, or 0 when it has none.
        /// <summary>How high a building is drawn, 1 standing whole (a frame or a thing coming down is lower). 0 when it is not drawn.</summary>
        public float ShownHeight(int id) => byId.TryGetValue(id, out var e) && e.Root != null ? e.Root.localScale.y : 0f;
        public float FrameTop(int id) => byId.TryGetValue(id, out var e) && e.Frame != null ? e.FrameTop : 0f;

        // Where a standing building's roof is, for its lantern: the middle and top of its solid parts,
        // measured the first time it is asked once the building stands, so smoke and sparks do not lift
        // it. False for a ruin, a frame, a building coming down or an unknown id.
        public bool Roof(int id, out Vector3 mid, out float top, out Quaternion turn)
        {
            mid = default; top = 0f; turn = Quaternion.identity;
            if (!byId.TryGetValue(id, out var e) || e.Wrecked || e.OnSite || e.Root == null) return false;
            if (!e.Measured)
            {
                var rs = e.Root.GetComponentsInChildren<MeshRenderer>();
                if (rs.Length == 0) return false;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                e.Mid = b.center; e.Top = b.max.y; e.Measured = true;
            }
            mid = e.Mid; top = e.Top; turn = e.Root.rotation;
            return true;
        }

        // 17 Nov (Yassine: "why doesn't it automatically use the size of the building?"): how wide a building is drawn on the ground,
        // the larger side of its solid parts' box, in metres; measured from the model itself, so every building and every level of the
        // main base has its own with no number kept anywhere. Measured on every ask (only the marked buildings are asked, and the main
        // base changes its parts inside the same model when it levels up); 0 for an unknown id or a ruin. Centre is the box's middle on
        // the ground (a model need not sit on its pos).
        public float Footprint(int id, out Vector3 centre)
        {
            centre = default;
            if (!byId.TryGetValue(id, out var e) || e.Wrecked || e.Root == null) return 0f;
            var rs = (e.Model != null ? e.Model : e.Root).GetComponentsInChildren<MeshRenderer>(true);
            if (rs.Length == 0) return 0f;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            centre = new Vector3(b.center.x, 0f, b.center.z);
            return Mathf.Max(b.size.x, b.size.z);
        }

        // 20 Nov (rules 92: a building may stand on a ramp; its floor is the highest ground under its footprint, Ground.Footprint): where
        // the ground under the footprint is lower than the floor, a plinth fills the space: the footprint's four walls and its top, from
        // the floor down to the ground (Ground.At, the rules' height), sunk 10 cm, so no edge shows a gap and no corner floats, on any slope.
        // Made once when the building is placed or made again, never per frame.
        // 20 Nov, his review: "it reads dark brown, not stone": always stone (buildings on ramps are stone, from level 2), in the stone
        // wall's own look: the oak palette at the stone colour the wall marked "plinth" in the look table is made of (StoneLook).
        public sealed class Plinth { public GameObject Body; public float Floor; public Vector2[] Corners; public readonly List<Vector3> Bottom = new List<Vector3>(); public int PerEdge; }
        public const float PlinthSink = 0.1f;
        // how far out of its middle the rules read the ground under a footprint: MapView.FootReach (core 0f220e99), the one number
        const float PlinthStep = 0.25f;   // metres between two points of the bottom edge: at 1 in 1 the ground can dip at most a quarter of it between them, under the sink

        /// <summary>The plinth under a building, or null when it stands on flat ground (the ramp check reads it).</summary>
        public Plinth PlinthOf(int id) => byId.TryGetValue(id, out var e) ? e.Base : null;

        /// <summary>A plinth's shape on some ground (heightAt: Ground.At in the game, a made up slope in the proof): its floor, corners and
        /// bottom edge, or null on flat ground. MakePlinth draws this; rampcheck measures it on any slope.</summary>
        public static Plinth PlanPlinth(Func<float, float, float> heightAt, float x, float y, float half, float floor)
        {
            var corners = new[] { new Vector2(x - half, y - half), new Vector2(x + half, y - half), new Vector2(x + half, y + half), new Vector2(x - half, y + half) };
            int steps = Mathf.Max(2, Mathf.CeilToInt(2f * half / PlinthStep));
            var p = new Plinth { Floor = floor, Corners = corners, PerEdge = steps + 1 };
            float lowest = floor;
            for (int c = 0; c < 4; c++)
                for (int k = 0; k <= steps; k++)
                {
                    var at = Vector2.Lerp(corners[c], corners[(c + 1) % 4], k / (float)steps);
                    // 26 Nov (his shot: towers at a cliff top on a wall pillar down the cliff): the ground is asked where the rules ask it
                    // (MapView.HighestUnder, 0.95 of the half width), not on the tile's very edge, which at a cliff reads the low ground
                    // across the border. The plinth then reaches only ground the footprint stands on, so a ramp, never a cliff face.
                    float g = heightAt(x + Mathf.Clamp(at.x - x, -half * MapView.FootReach, half * MapView.FootReach), y + Mathf.Clamp(at.y - y, -half * MapView.FootReach, half * MapView.FootReach));
                    lowest = Mathf.Min(lowest, g);
                    p.Bottom.Add(new Vector3(at.x, g - PlinthSink, at.y));
                }
            return floor - lowest < 0.03f ? null : p;
        }

        static Material stoneLook;
        static Vector2 stoneUv;
        // The stone wall model as one mesh in its own frame (points, normals, palette cells, triangles), and its box: the stones the
        // plinth's sides are made of.
        static Vector3[] wallPoints, wallNormals; static Vector2[] wallUv; static int[] wallTris; static Bounds wallBox;
        // The stone wall's look, once: the palette material and the colour cell most of its model's points use.
        static bool StoneLook(out Material mat, out Vector2 uv)
        {
            if (stoneLook == null)
            {
                string wall = null;
                foreach (var k in LookTable.KindsOf("walls")) if (LookTable.Is(LookTable.Wall(k), "plinth")) { wall = LookTable.S(LookTable.Wall(k), "oak"); break; }
                var model = wall != null ? ArtTable.Model(wall) : null;
                var count = new Dictionary<Vector2, int>();
                if (model != null)
                    foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null) foreach (var u in mf.sharedMesh.uv) count[u] = (count.TryGetValue(u, out int n) ? n : 0) + 1;
                int most = 0;
                foreach (var kv in count) if (kv.Value > most) { most = kv.Value; stoneUv = kv.Key; }
                if (model != null)
                {
                    var pts = new List<Vector3>(); var nrm = new List<Vector3>(); var uvl = new List<Vector2>(); var tri = new List<int>();
                    foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var mesh = mf.sharedMesh; if (mesh == null) continue;
                        int at = pts.Count;
                        var v = mesh.vertices; var n = mesh.normals; var u = mesh.uv;
                        for (int i = 0; i < v.Length; i++)
                        {
                            pts.Add(model.transform.InverseTransformPoint(mf.transform.TransformPoint(v[i])));
                            nrm.Add(i < n.Length ? model.transform.InverseTransformDirection(mf.transform.TransformDirection(n[i])) : Vector3.up);
                            uvl.Add(i < u.Length ? u[i] : stoneUv);
                        }
                        foreach (int t in mesh.triangles) tri.Add(at + t);
                    }
                    if (pts.Count > 0)
                    {
                        wallPoints = pts.ToArray(); wallNormals = nrm.ToArray(); wallUv = uvl.ToArray(); wallTris = tri.ToArray();
                        wallBox = new Bounds(wallPoints[0], Vector3.zero); foreach (var q in wallPoints) wallBox.Encapsulate(q);
                    }
                }
                if (most == 0) { Debug.LogError("plinth: no wall in the look table marked \"plinth\" with a model to take its stone from"); mat = null; uv = default; return false; }
                // 20 Nov, his pick (B): the base takes a lamp's glow as the stone walls beside it do: the wall's own material object.
                stoneLook = Oak.Palette();
                Debug.Log($"plinth: the stone of {wall}, palette cell ({stoneUv.x:0.000}, {stoneUv.y:0.000}), {most} of its points");
            }
            mat = stoneLook; uv = stoneUv;
            return true;
        }

        // 26 Nov (his words: "the wall texture on the base is not done well", "small stone bricks with relief or clear mortar lines"): the
        // colour grid laid over a flat face read as blotches. Each side of the plinth is now made of the stone wall's own model: its lower
        // part (BrickTop: under the battlements' gaps, where the wall is a full course of bricks) copied along the side and stacked down
        // from the floor to the ground, outer face just proud of the footprint's edge, so the bricks and their mortar joints show in relief
        // exactly as on the wall. Same material object as the wall (Oak.Palette), no new texture.
        static float brickTop;   // the height in the wall's own frame above which its courses are broken by battlements
        static void FindBrickTop()
        {
            if (brickTop > 0f || wallPoints == null) return;
            var box = wallBox;
            bool alongX = box.size.x >= box.size.z;
            int rows = Mathf.Max(1, Mathf.RoundToInt(box.size.y / PaintRow));
            float len = alongX ? box.size.x : box.size.z;
            // How much of the wall's length each 5 cm row has geometry facing out of its front or back across: a full course is covered all along.
            var seen = new bool[rows, Mathf.Max(1, Mathf.RoundToInt(len / PaintRow))];
            int cols = seen.GetLength(1);
            for (int t = 0; t + 2 < wallTris.Length; t += 3)
            {
                Vector3 p0 = wallPoints[wallTris[t]], p1 = wallPoints[wallTris[t + 1]], p2 = wallPoints[wallTris[t + 2]];
                var n = Vector3.Cross(p1 - p0, p2 - p0);
                if (n.sqrMagnitude < 1e-10f || Mathf.Abs((alongX ? n.normalized.z : n.normalized.x)) < 0.5f) continue;
                float a0 = alongX ? p0.x : p0.z, a1 = alongX ? p1.x : p1.z, a2 = alongX ? p2.x : p2.z;
                int c0 = Mathf.Clamp((int)((Mathf.Min(a0, Mathf.Min(a1, a2)) - (alongX ? box.min.x : box.min.z)) / PaintRow), 0, cols - 1), c1 = Mathf.Clamp((int)((Mathf.Max(a0, Mathf.Max(a1, a2)) - (alongX ? box.min.x : box.min.z)) / PaintRow), 0, cols - 1);
                int r0 = Mathf.Clamp((int)((box.max.y - Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y))) / PaintRow), 0, rows - 1), r1 = Mathf.Clamp((int)((box.max.y - Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y))) / PaintRow), 0, rows - 1);
                for (int r = r0; r <= r1; r++) for (int c = c0; c <= c1; c++) seen[r, c] = true;
            }
            int start = 0;
            for (int r = 0; r < rows; r++) { int n = 0; for (int c = 0; c < cols; c++) if (seen[r, c]) n++; if (n >= cols * 0.9f) { start = r; break; } }
            brickTop = box.max.y - start * PaintRow;
            Debug.Log($"plinth: the stone wall's bricks, full courses from {brickTop:0.00} m of its {box.size.y:0.00} down (row {start} of {rows}), {wallTris.Length / 3} triangles, long along {(alongX ? "x" : "z")}");
        }
        const float PaintRow = 0.05f;


        // A quad's two triangles wound to face along n only. 20 Nov (rampcheck: a base face read 12 10 16, nearly black): both windings
        // were laid so the shader's back face culling could not hide a face, but the outline pass draws back faces pushed outward, so
        // the second winding put a dark shell over the face from some sides. One winding, the right one, as every model has.
        static void OneFace(List<int> tris, int i0, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            bool along = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f;   // Unity: a face is seen from the side its (b - a) x (c - a) points to
            foreach (int t in along ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 }) tris.Add(i0 + t);
        }

        // One side of a plinth: the wall's lower part, copied along a to b (stretched a little so a whole number of copies fits) and
        // stacked down from the floor to the ground (sunk), its outer face 1 cm proud of the footprint's edge, facing outward.
        static void BrickSide(Vector2 a, Vector2 b, Vector3 outward, float floor, float lowest, Transform root, List<Vector3> points, List<Vector3> normals, List<Vector2> uvs, List<int> tris)
        {
            FindBrickTop();
            if (wallPoints == null || brickTop <= 0f) return;
            var box = wallBox;
            bool alongX = box.size.x >= box.size.z;
            float len = alongX ? box.size.x : box.size.z, deep = alongX ? box.size.z : box.size.x, course = brickTop - box.min.y;
            float side = Vector2.Distance(a, b);
            int copies = Mathf.Max(1, Mathf.RoundToInt(side / len));
            var dir = new Vector3(b.x - a.x, 0f, b.y - a.y) / side;
            // 26 Nov (FTT-246 brick sides: his cliff top building grew bricks down the cliff): "lowest" is the plinth's own bottom edge
            // for this side (PlanPlinth, the ground read where the rules read it, never on the tile's very edge), so the bricks
            // stop where the plain skin stops.
            // The wall's own handedness against the one its copy has here: a mirrored copy flips its triangles.
            Vector3 wl = alongX ? Vector3.right : Vector3.forward, wd = alongX ? Vector3.forward : Vector3.right;
            bool flip = Mathf.Sign(Vector3.Dot(Vector3.Cross(wl, Vector3.up), wd)) != Mathf.Sign(Vector3.Dot(Vector3.Cross(dir, Vector3.up), outward));
            var keep = new List<int>();
            var map = new int[wallPoints.Length];
            for (int t = 0; t + 2 < wallTris.Length; t += 3)
                if (wallPoints[wallTris[t]].y <= brickTop + 1e-4f && wallPoints[wallTris[t + 1]].y <= brickTop + 1e-4f && wallPoints[wallTris[t + 2]].y <= brickTop + 1e-4f)
                { keep.Add(wallTris[t]); keep.Add(wallTris[t + 1]); keep.Add(wallTris[t + 2]); }
            if (keep.Count == 0) return;
            float stretch = side / (copies * len);
            for (int row = 0; ; row++)
            {
                float rowBottom = floor - (row + 1) * course;
                if (floor - row * course <= lowest) break;
                for (int k = 0; k < copies; k++)
                {
                    for (int i = 0; i < map.Length; i++) map[i] = -1;
                    int i0 = points.Count;
                    foreach (int vi in keep)
                    {
                        if (map[vi] >= 0) continue;
                        map[vi] = points.Count - i0;
                        var p = wallPoints[vi]; var n = wallNormals[vi];
                        float along = ((alongX ? p.x : p.z) - (alongX ? box.min.x : box.min.z)) * stretch + k * len * stretch;
                        float across = (alongX ? p.z : p.x) - (alongX ? box.center.z : box.center.x) - deep * 0.5f;   // 0 at the outer face, minus inward
                        var w = new Vector3(a.x, rowBottom + (p.y - box.min.y), a.y) + dir * along + outward * (across + 0.01f);
                        float nl = alongX ? n.x : n.z, nd = alongX ? n.z : n.x;
                        var wn = (dir * nl + Vector3.up * n.y + outward * nd).normalized;
                        points.Add(root.InverseTransformPoint(w)); normals.Add(root.InverseTransformDirection(wn)); uvs.Add(wallUv[vi]);
                    }
                    for (int t = 0; t + 2 < keep.Count; t += 3)
                    {
                        int ia = i0 + map[keep[t]], ib = i0 + map[keep[t + 1]], ic = i0 + map[keep[t + 2]];
                        if (flip) { tris.Add(ia); tris.Add(ic); tris.Add(ib); } else { tris.Add(ia); tris.Add(ib); tris.Add(ic); }
                    }
                }
            }
        }

        /// <summary>The lowest point the bricks of one side of a plinth reach: its own bottom edge, so they stop where the plain skin stops
        /// (rampcheck proves a cliff top building gets none down the cliff).</summary>
        public static float SideLowest(Plinth p, int side)
        {
            float lowest = float.MaxValue;
            for (int k = 0; k < p.PerEdge; k++) lowest = Mathf.Min(lowest, p.Bottom[side * p.PerEdge + k].y);
            return lowest;
        }

        Plinth MakePlinth(Transform root, float x, float y, float half)
        {
            var p = PlanPlinth(Ground.At, x, y, half, root.position.y);
            if (p == null || !StoneLook(out var mat, out var uv)) return null;
            float floor = p.Floor; var corners = p.Corners;
            var points = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            const float Backing = 0f;   // the plain skin, the painted squares just outside it
            void Quad(Vector3 a, Vector3 b, Vector3 c2, Vector3 d, Vector3 n)
            {
                int i0 = points.Count;
                foreach (var v in new[] { a, b, c2, d }) { points.Add(root.InverseTransformPoint(v)); normals.Add(root.InverseTransformDirection(n)); uvs.Add(uv); }
                OneFace(tris, i0, a, b, c2, n);
            }
            for (int c = 0; c < 4; c++)
            {
                var along = corners[(c + 1) % 4] - corners[c];
                var outward = new Vector3(along.y, 0f, -along.x).normalized;
                if (Vector3.Dot(outward, new Vector3(corners[c].x - x, 0f, corners[c].y - y)) < 0f) outward = -outward;
                for (int k = 0; k + 1 < p.PerEdge; k++)
                {
                    var b0 = p.Bottom[c * p.PerEdge + k] - outward * Backing; var b1 = p.Bottom[c * p.PerEdge + k + 1] - outward * Backing;
                    Quad(b0, b1, new Vector3(b1.x, floor, b1.z), new Vector3(b0.x, floor, b0.z), outward);
                }
                BrickSide(corners[c], corners[(c + 1) % 4], outward, floor, SideLowest(p, c), root, points, normals, uvs, tris);
            }
            Quad(new Vector3(corners[0].x, floor, corners[0].y), new Vector3(corners[1].x, floor, corners[1].y), new Vector3(corners[2].x, floor, corners[2].y), new Vector3(corners[3].x, floor, corners[3].y), Vector3.up);
            var mesh = new Mesh { name = "plinth", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            var go = new GameObject("plinth");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            p.Body = go;
            return p;
        }

        // A building gone or made again: its objects, and its plinth's own mesh (made for it alone, so not freed with the objects).
        static void Drop(Entry e)
        {
            if (e.Base != null && e.Base.Body != null) Destroy(e.Base.Body.GetComponent<MeshFilter>().sharedMesh);
            Destroy(e.Root.gameObject);
        }

        // A short shake, for a hit.
        public void Shake(int id) { if (byId.TryGetValue(id, out var e) && !e.Wrecked) e.Shake = 0.35f; }

        public void Show(RenderSnapshot s)
        {
            if (s.BuildingVersion != version)
            {
                version = s.BuildingVersion;
                seen.Clear();
                for (int i = 0; i < s.BuildingCount; i++)
                {
                    int id = s.BuildingId[i];
                    bool wrecked = s.BuildingWrecked[i];
                    seen.Add(id);
                    if (byId.TryGetValue(id, out var have))
                    {
                        // Same state and same place: keep it. Fell, or moved (the sim's MoveBuilding):
                        // made again where the snapshot says, so nothing about it is remembered by id.
                        var at = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                        bool moved = (new Vector2(have.Root.position.x, have.Root.position.z) - new Vector2(at.x, at.z)).sqrMagnitude > 0.0001f
                            || Mathf.Abs(Mathf.DeltaAngle(have.Root.eulerAngles.y, s.BuildingRotation[i])) > 0.5f;
                        bool stoneNow = s.BuildingStone[i];
                        int levelNow = Mathf.Max(1, s.BuildingLevel[i]);
                        int tierNow = s.BuildingTier[i]; string tierModelNow = s.BuildingTierModel[i] ?? "";
                        if (have.Wrecked == wrecked && !moved && have.Stone == stoneNow && have.Level == levelNow && have.Tier == tierNow && have.TierModel == tierModelNow) continue;
                        if (!have.Wrecked && !wrecked && ((levelNow > have.Level && have.Level > 0) || tierNow > have.Tier)) Upgraded?.Invoke(at);   // the build puff, the model swapped in place
                        batcher.Drop(have.Root);
                        Drop(have);
                        byId.Remove(id);
                    }
                    var root = new GameObject("building " + id).transform;
                    root.SetParent(transform, false);
                    var foot = WorldKit.FootHalf(s, i);
                    float halfNow = Mathf.Max(foot.x, foot.y);   // the highest ground under the larger half: a 2 by 1 is not a square
                    root.position = new Vector3(s.BuildingX[i], Ground.Footprint(s.BuildingX[i], s.BuildingY[i], halfNow), s.BuildingY[i]);   // the highest ground under it (19 Nov)
                    root.rotation = Quaternion.Euler(0, s.BuildingRotation[i], 0);   // sim: 90 turns north to east, clockwise from above, as in Unity
                    string kind = KindNames != null && s.BuildingKind[i] >= 0 && s.BuildingKind[i] < KindNames.Count ? KindNames[s.BuildingKind[i]] : null;
                    GameObject model;
                    MakingWidth = Mathf.Min(foot.x, foot.y) * 2f;   // the width across its short side (a square: its side)
                    if (wrecked && Wreck != null) model = Wreck(root);
                    else
                    {
                        model = Make(kind, root, s.BuildingStone[i], s.BuildingLevel[i], s.BuildingTierModel[i], s.BuildingTier[i]);
                        // The row word "turnModel" (degrees): a model whose own flow runs the other way from the game's makers (in at +z, out at -z) is turned.
                        float turnModel = LookTable.F(LookTable.Building(kind), "turnModel", 0f);
                        if (model != null && turnModel != 0f) model.transform.localRotation = Quaternion.Euler(0f, turnModel, 0f);
                        // No model for this kind: a plain box, said once in the log so the smoke and the parade see it (sweep, 12 Nov).
                        if (model == null) { model = Fallback?.Invoke(root); if (boxed.Add(kind ?? "?")) Debug.LogError($"building drawn as a box: {kind ?? "unknown kind " + s.BuildingKind[i]} has no model"); }
                    }
                    var plinth = MakePlinth(root, s.BuildingX[i], s.BuildingY[i], halfNow);
                    batcher.Take(root);
                    byId[id] = new Entry { Base = plinth, Root = root, Model = model != null ? model.transform : root, Wrecked = wrecked, Stone = s.BuildingStone[i], Level = Mathf.Max(1, s.BuildingLevel[i]), Tier = s.BuildingTier[i], TierModel = s.BuildingTierModel[i] ?? "", Home = model != null ? model.transform.localPosition : Vector3.zero };
                }
                gone.Clear();
                foreach (var id in byId.Keys) if (!seen.Contains(id)) gone.Add(id);
                foreach (var id in gone) { batcher.Drop(byId[id].Root); Drop(byId[id]); byId.Remove(id); }
            }

            ShowSites(s);
            float dt = Time.deltaTime;
            foreach (var e in byId.Values)
            {
                if (e.Shake <= 0f) continue;
                e.Shake = Mathf.Max(0f, e.Shake - dt);
                float k = e.Shake / 0.35f;
                e.Model.localPosition = e.Home + new Vector3(Mathf.Sin(Time.time * 70f) * 0.12f * k, 0, Mathf.Cos(Time.time * 55f) * 0.08f * k);
                if (e.Shake == 0f) e.Model.localPosition = e.Home;
            }
        }

        // On the clock: the whole building, its roof parts and signs too, stands as high as the progress
        // says inside a grey scaffold; coming down runs the same backwards. Nothing is remade for it.
        readonly List<Entry> onSite = new List<Entry>();
        int siteStamp;
        Material frameMat, frameFloorMat;

        void ShowSites(RenderSnapshot s)
        {
            siteStamp++;
            for (int i = 0; i < s.SiteCount; i++)
            {
                if (!byId.TryGetValue(s.SiteId[i], out var e)) continue;
                bool mend = s.SiteMend[i];
                if (e.Frame != null && e.Mending != mend) DropFrame(e);
                if (e.Frame == null) { if (mend) MakeMend(e); else MakeFrame(e); e.Mending = mend; }
                e.SiteStamp = siteStamp;
                if (!e.OnSite) { e.OnSite = true; onSite.Add(e); }
                if (mend) { e.Root.localScale = Vector3.one; WorldKit.MendTap(e.Hammer, s.SiteId[i]); MendsDrawn++; continue; }
                float high = s.SiteDown[i] ? 1f - s.SiteProgress[i] : s.SiteProgress[i];
                e.Root.localScale = new Vector3(1f, Mathf.Max(0.03f, high), 1f);
            }
            for (int i = onSite.Count - 1; i >= 0; i--)
            {
                var e = onSite[i];
                if (e.SiteStamp == siteStamp) continue;
                DropFrame(e);
                e.OnSite = false;
                if (e.Root != null) e.Root.localScale = Vector3.one;
                onSite.RemoveAt(i);
            }
        }

        void DropFrame(Entry e)
        {
            if (e.Frame != null) { if (!e.Mending) batcher.Drop(e.Frame.transform); Destroy(e.Frame); }
            e.Frame = null; e.Hammer = null; e.Mending = false;
        }

        /// <summary>Mend sites drawn this frame, summed since the scene began (the nightmend proof reads it).</summary>
        public int MendsDrawn { get; private set; }

        // Rules 101 (night repair): a building mended at night stands whole the whole time. One side gets a short scaffold, two poles
        // and a plank at half height, with a hammer on the plank that taps the wall; the bar above fills as the health comes back.
        // Measured like the frame, so the bar sits at the same place.
        void MakeMend(Entry e)
        {
            frameMat ??= WorldKit.Toon(new Color(0.58f, 0.58f, 0.6f), null, 0f);
            plankMat ??= WorldKit.Toon(new Color(0.55f, 0.38f, 0.2f), null, 0f);
                        var bb = WorldKit.Bounds(e.Root);
            float halfX = Mathf.Max(bb.size.x, 0.8f) / 2f, halfZ = Mathf.Max(bb.size.z, 0.8f) / 2f + 0.35f;
            float tall = Mathf.Clamp(bb.size.y, 1.2f, 6f), ground = e.Root.position.y, deck = Mathf.Min(tall * 0.5f, 2.2f);
            var mid = new Vector3(bb.center.x, ground, bb.center.z);
            var root = new GameObject("mend").transform;
            root.SetParent(transform, false);
            void Bar(Vector3 at, Vector3 size, Material m) => WorldKit.Box(root, mid + at, Quaternion.identity, size, m);
            float span = Mathf.Min(halfX, 1.2f);
            foreach (float x in new[] { -span, span }) Bar(new Vector3(x, (deck + 0.5f) / 2f, -halfZ - 0.25f), new Vector3(0.12f, deck + 0.5f, 0.12f), frameMat);
            Bar(new Vector3(0f, deck, -halfZ - 0.12f), new Vector3(span * 2f + 0.2f, 0.08f, 0.45f), plankMat);
            Bar(new Vector3(0f, deck + 0.45f, -halfZ - 0.25f), new Vector3(span * 2f, 0.07f, 0.07f), frameMat);
            var pivot = WorldKit.MendHammer(root);
            pivot.position = mid + new Vector3(0f, deck + 0.35f, -halfZ - 0.2f);
            e.Frame = root.gameObject;
            e.Hammer = pivot;
            e.FrameTop = ground + tall + 0.2f;
        }
        Material plankMat;

        // Measured from the model at full height: four poles, two rings of rails and a grey floor, beside
        // the building's root and not in it, so it does not shrink with the building.
        void MakeFrame(Entry e)
        {
            frameMat ??= WorldKit.Toon(new Color(0.58f, 0.58f, 0.6f), null, 0f);
            frameFloorMat ??= WorldKit.Toon(new Color(0.42f, 0.42f, 0.44f), null, 0f);
            var bb = WorldKit.Bounds(e.Root);
            float halfX = Mathf.Max(bb.size.x, 0.8f) / 2f + 0.1f, halfZ = Mathf.Max(bb.size.z, 0.8f) / 2f + 0.1f;
            float high = Mathf.Clamp(bb.size.y, 1.2f, 6f) + 0.2f, ground = e.Root.position.y;
            var mid = new Vector3(bb.center.x, ground, bb.center.z);
            var root = new GameObject("frame").transform;
            root.SetParent(transform, false);
            void Bar(Vector3 at, Vector3 size, Material m) => WorldKit.Box(root, mid + at, Quaternion.identity, size, m);
            Bar(Vector3.up * 0.04f, new Vector3(halfX * 2f, 0.08f, halfZ * 2f), frameFloorMat);
            foreach (float x in new[] { -halfX, halfX })
                foreach (float z in new[] { -halfZ, halfZ })
                    Bar(new Vector3(x, high / 2f, z), new Vector3(0.14f, high, 0.14f), frameMat);
            foreach (float y in new[] { high * 0.5f, high })
            {
                foreach (float z in new[] { -halfZ, halfZ }) Bar(new Vector3(0f, y, z), new Vector3(halfX * 2f, 0.1f, 0.1f), frameMat);
                foreach (float x in new[] { -halfX, halfX }) Bar(new Vector3(x, y, 0f), new Vector3(0.1f, 0.1f, halfZ * 2f), frameMat);
            }
            e.Frame = root.gameObject;
            e.FrameTop = ground + high;
        }
    }
}
