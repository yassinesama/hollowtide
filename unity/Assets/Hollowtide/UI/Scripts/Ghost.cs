using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // See through boxes on the ground: the placement ghost, belt and wall lines while drawing,
    // the dismantle highlight, the socket arrows and the selection marker.
    //
    // 14 Nov (world's perf file, day 5: frames 34 to 38 ms, 4300 to 6600 draw calls, "SocketArrows/piece" 672 enabled,
    // Hollowtide/Glow materials 230 to 1094): no GameObject and no material per piece any more. Begin and End collect the
    // frame's pieces; RenderAll (once a frame, HollowtideUI.LateUpdate) draws the last finished list with one shared
    // material per shader and draw order, the colour passed per piece. A skipped Begin/End keeps the last list, as before,
    // but nothing piles up: the list is exactly what the last End had.
    public class Ghost
    {
        struct Piece { public Matrix4x4 m; public Color c; public bool ground; }

        static readonly List<Ghost> live = new List<Ghost>();
        static readonly Dictionary<(Shader, int), Material> materials = new Dictionary<(Shader, int), Material>();
        static Mesh cube;
        static MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), PlainColor = Shader.PropertyToID("_Color");

        readonly List<Piece> building = new List<Piece>(), shown = new List<Piece>();
        readonly Shader shader;
        readonly bool overAll;
        public readonly string Name;

        // Pieces drawn over everything, belts and buildings included: the ghost's arrows.
        public Ghost Over { get; private set; }

        public Ghost(string name) : this(name, "Hollowtide/Glow") { Over = new Ghost(name + "Over", "Hollowtide/GhostOver"); }

        // Every piece drawn over the world, cliffs included (11 Nov, the valley's 6 m walls): the
        // selection marks, so a selected unit at the foot of a cliff still shows its square.
        public static Ghost OnTop(string name) => new Ghost(name, "Hollowtide/GhostOver");

        Ghost(string name, string shaderName)
        {
            Name = name;
            overAll = shaderName == "Hollowtide/GhostOver";
            if (cube == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = tmp.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(tmp);
            }
            shader = Shader.Find(shaderName);
            if (shader == null) shader = Shader.Find("Hollowtide/Glow");
            if (shader == null) shader = Shader.Find("UI/Default");
            live.Add(this);
        }

        public void Begin() { building.Clear(); Over?.Begin(); Squares = 0; }

        // A body standing where it is put: center and size in Unity metres, yaw in Unity degrees around up. The stand in for a
        // building's model stands where the built one will (Foot, the highest ground under its footprint), so over a step or a
        // slope it is above the low side, as the built one is (22 Nov, design's call for ghostground). Anything meant to lie on the
        // ground (a footprint, a tile, an outline, a trap's base) is a Tile or a Bar, never a Box.
        public void Box(Vector3 center, Vector3 size, float yaw, Color color)
        {
            if (building.Count >= Cap) return;   // a cap: a runaway caller cannot pile up draws
            building.Add(new Piece { m = Matrix4x4.TRS(center, Quaternion.Euler(0, yaw, 0), size), c = color });
        }

        // A thin post standing on foot and leaning lean degrees towards dir (sim metres): a stake.
        public void Stake(Vector2 foot, Vector2 dir, float length, float thick, float lean, Color color)
        {
            var axis = (Vector3.up * Mathf.Cos(lean * Mathf.Deg2Rad) + new Vector3(dir.x, 0, dir.y).normalized * Mathf.Sin(lean * Mathf.Deg2Rad)).normalized;
            if (building.Count >= Cap) return;
            building.Add(new Piece { m = Matrix4x4.TRS(Ground(foot) + axis * (length / 2f), Quaternion.FromToRotation(Vector3.up, axis), new Vector3(thick, length, thick)), c = color });
        }

        // A bar on the ground from a to b (sim metres), lying on the ground the way a placed belt piece does (GroundTile). Longer
        // than a tile, it is laid as tile-long pieces (TilePlan.BarPieces), each on the ground under its own middle, so a
        // highlight side bends over the foot and the top of a ramp instead of floating across it (20 Nov, the belts' root cause).
        public void Bar(Vector2 a, Vector2 b, float width, float height, Color color)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) { Tile(a, 0, new Vector3(width, height, width), height / 2f, color); return; }
            float yaw = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            var dir = d / len;
            // Cut also where the ground bends (a ramp's foot or top), read along the bar, its end caps included.
            // 22 Nov (ghostground: a wall's cap lay flat over a 3 m step): the caps read the ground under them, not the line's end, and
            // a cap past a step is left out, so a line ends at a cliff's edge instead of poking over it.
            System.Func<float, float> along = HeightAt == null ? null : t => HeightAt(a + dir * t);
            float startH = HeightAt != null ? HeightAt(a) : 0f, endH = HeightAt != null ? HeightAt(b) : 0f;
            foreach (var (from, to) in TilePlan.BarPieces(len, width, PlacementTool.Tile, along))
            {
                float mid = (from + to) / 2f;
                if (along != null && to <= 0f && Mathf.Abs(along(mid) - startH) > TilePlan.StepRise) continue;
                if (along != null && from >= len && Mathf.Abs(along(mid) - endH) > TilePlan.StepRise) continue;
                Tile(a + dir * mid, yaw, new Vector3(to - from, height, width), height / 2f, color);
            }
        }

        // One shared placement with the built belts (19 Nov, his ramp shot: flat slabs floating over the low ground): set by the
        // world to WorldKit.GroundTile(at, yaw degrees, scale, lift), the unit cube's matrix for a piece lying on the ground under
        // its middle, tilted to the slope across its tile; lift is the centre's height over the ground. Unset: flat at HeightAt.
        public static System.Func<Vector2, float, Vector3, float, Matrix4x4> GroundTile;

        // A piece lying on the ground at at (sim metres), turned yaw, of this size, its centre lift over the ground. The one way a
        // ghost puts something on the ground: the world's GroundTile on the rules' ground (MapView.HeightAt through Ground.At).
        // 22 Nov (design's call for ghostground): always on the ground, a footprint's Floor no longer lifts it; a piece that spans
        // a step (TilePlan.SpansStep, measured at its own edges both ways) is left out, it could only hang in the air.
        public void Tile(Vector2 at, float yaw, Vector3 size, float lift, Color color)
        {
            if (building.Count >= Cap) return;
            if (OverStep(at, yaw, size)) return;
            var m = GroundTile != null ? GroundTile(at, yaw, size, lift) : Matrix4x4.TRS(new Vector3(at.x, (HeightAt != null ? HeightAt(at) : 0f) + lift, at.y), Quaternion.Euler(0, yaw, 0), size);
            building.Add(new Piece { m = m, c = color, ground = true });
        }

        static bool OverStep(Vector2 at, float yaw, Vector3 size)
        {
            if (HeightAt == null) return false;
            var q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 r3 = q * Vector3.right, f3 = q * Vector3.forward;
            var r = new Vector2(r3.x, r3.z) * (size.x * 0.49f);
            var f = new Vector2(f3.x, f3.z) * (size.z * 0.49f);
            // Its four corners, every pair: a piece turned across a step's line has the step under one corner only (22 Nov rerun:
            // the middles of its edges were all on the low ground).
            corners[0] = at - r - f; corners[1] = at + r - f; corners[2] = at + r + f; corners[3] = at - r + f;
            for (int i = 0; i < 4; i++) cornerH[i] = HeightAt(corners[i]);
            for (int i = 0; i < 4; i++)
                for (int j = i + 1; j < 4; j++)
                    if (TilePlan.SpansStep(cornerH[i], cornerH[j], (corners[i] - corners[j]).magnitude, SteepestGrade)) return true;
            return false;
        }
        static readonly Vector2[] corners = new Vector2[4];
        static readonly float[] cornerH = new float[4];

        // A square outline on the ground, for selection and dismantle.
        public void Square(Vector2 c, float side, Color color)
        {
            float h = side / 2f, w = 0.12f;
            Bar(c + new Vector2(-h, -h), c + new Vector2(h, -h), w, 0.06f, color);
            Bar(c + new Vector2(-h, h), c + new Vector2(h, h), w, 0.06f, color);
            Bar(c + new Vector2(-h, -h), c + new Vector2(-h, h), w, 0.06f, color);
            Bar(c + new Vector2(h, -h), c + new Vector2(h, h), w, 0.06f, color);
        }

        // FTT-374: a square outline held flat at one height (a selected building's base, FootHeight) so no corner follows the ground down a
        // cliff; the sides come from TilePlan.LevelSquare. Pieces are plain boxes, not ground tiles.
        public void SquareLevel(Vector2 c, float side, float baseHeight, Color color)
        {
            const float w = 0.12f, thick = 0.06f;
            foreach (var p in TilePlan.LevelSquare(c.x, c.y, side, w, baseHeight))
            {
                if (building.Count >= Cap) return;
                float y = p.y + thick / 2f;
                if (Squares == 0) { SquareLow = SquareHigh = y; } else { SquareLow = Mathf.Min(SquareLow, y); SquareHigh = Mathf.Max(SquareHigh, y); }
                Squares++;
                building.Add(new Piece { m = Matrix4x4.TRS(new Vector3(p.x, p.y + thick / 2f, p.z), Quaternion.Euler(0, p.yaw, 0), new Vector3(p.length, thick, w)), c = color });
            }
        }

        // A round outline on the ground: an attacked enemy (13 Nov).
        public void Ring(Vector2 c, float r, Color color)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(r * 2.5f), 24, 120);   // a tower's reach is big: short pieces so it reads round
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Bar(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, 0.12f, 0.06f, color);
            }
        }

        // A round outline around a building: every piece lies on the ground under its own middle (Tile, so it follows a slope and
        // is cut where a step spans it), and a piece whose ground is more than MaxFromFoot above or below the building's foot is left
        // out, so a ring by a plateau edge or over a rock heap stops at the tower's level instead of floating or falling away
        // (26 Nov, shot-night6: the flat ring held at the foot hung over the rocks; 25 Nov the plain Ring fell away over a drop).
        public const float MaxFromFoot = 1.5f;
        public void RingLevel(Vector2 c, float r, float footHeight, Color color)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(r * 2.5f), 24, 120);
            const float width = 0.12f, height = 0.06f;
            for (int i = 0; i < n; i++)
            {
                if (building.Count >= Cap) return;
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r;
                var p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                var d = p1 - p0;
                var mid = (p0 + p1) / 2f;
                if (HeightAt != null && Mathf.Abs(HeightAt(mid) - footHeight) > MaxFromFoot) continue;
                float yaw = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                Tile(mid, yaw, new Vector3(d.magnitude, height, width), height / 2f, color);
            }
        }

        // checks (FTT-374): the lowest and highest height of every level square drawn this frame (SquareLevel), for the scene that proves a selection holds one height; none drawn: both 0 and Squares 0.
        float SquareLow, SquareHigh; int Squares;
        public float ShownSquareLow, ShownSquareHigh; public int ShownSquares;   // the same, of the last finished frame

        public void End()
        {
            ShownSquares = Squares; ShownSquareLow = SquareLow; ShownSquareHigh = SquareHigh;
            Over?.End();
            shown.Clear();
            shown.AddRange(building);
        }

        public const int Cap = 3000;   // pieces per ghost and frame
        public int Shown => shown.Count;                       // shots and the perf file: pieces drawn each frame
        public static int MaterialCount => materials.Count;    // never more than one per shader and draw order

        // Draws every ghost's last finished list. Once a frame, after every Begin/End of the frame.
        // A clean picture of the world (19 Nov, world's menu backdrop): true draws no ghost, ring or mark of the UI at all, from the
        // same frame on.
        public static bool Hidden;

        // World's slope scene (19 Nov): the unit cube matrix of every drawn piece meant to sit on the ground, filled each frame by
        // RenderAll. That is every Tile and Bar of the plain ghosts (footprint cells, cell tiles, wall and belt pieces, trap tiles, the
        // flat arrows lying on a belt); left out are Boxes (a building's stand in, standing where the built one will, 22 Nov), stakes
        // (they stand up from their foot) and every piece of an Over or OnTop ghost (arrows over everything, bridge and crossing
        // marks, selection squares).
        public static readonly List<Matrix4x4> GroundBoxes = new List<Matrix4x4>();

        public static void RenderAll()
        {
            GroundBoxes.Clear();
            if (cube == null || Hidden) return;
            foreach (var g in live)
                if (!g.overAll)
                    foreach (var p in g.shown) if (p.ground) GroundBoxes.Add(p.m);
            block ??= new MaterialPropertyBlock();
            foreach (var g in live) g.Render();
        }

        // Over everything, pieces are drawn in call order (an arrow's dark edge, then the arrow): the order is kept in
        // 16 bands of render queue, so the materials stay few.
        const int Bands = 16;
        void Render()
        {
            for (int i = 0; i < shown.Count; i++)
            {
                int queue = overAll ? 4000 + (int)((long)i * Bands / System.Math.Max(1, shown.Count)) : 3100;
                block.SetColor(BaseColor, shown[i].c);
                block.SetColor(PlainColor, shown[i].c);
                // DrawMesh copies the block at the call, so one block serves every piece.
                Graphics.DrawMesh(cube, shown[i].m, MaterialFor(shader, queue), 0, null, 0, block, false, false);
            }
        }

        static Material MaterialFor(Shader shader, int queue)
        {
            if (materials.TryGetValue((shader, queue), out var m)) return m;
            m = new Material(shader) { renderQueue = queue };
            materials[(shader, queue)] = m;
            return m;
        }

        // The ground's height under a point (11 Nov, the valley's high ground is 3 m up): set by the
        // world (WorldKit), unset means flat ground at 0. Every ghost, mark, bar and float stands on it.
        public static System.Func<Vector2, float> HeightAt;
        // The steepest slope the rules allow, metres up per metre along (MapView.SteepestGrade, set by the world beside HeightAt); a rise
        // steeper than it is a cliff face. Unset: no rise counts as a step.
        public static float SteepestGrade = float.PositiveInfinity;
        public static Vector3 Ground(Vector2 p, float y = 0f)
        {
            float h = HeightAt != null ? HeightAt(p) : 0f;
            if (Floor.HasValue && Floor.Value > h) h = Floor.Value;
            return new Vector3(p.x, h + y, p.y);
        }

        // Where a footprint stands (19 Nov, his bug: on a ramp the uphill half of a ghost sank): set by the world to the rule
        // placed buildings use (Ground.Footprint, the highest of 9 points under it), from a centre and a half width. Unset: the
        // centre's height.
        public static System.Func<Vector2, float, float> FootAt;
        public static float FootHeight(Vector2 p, float half) => FootAt != null ? FootAt(p, half) : (HeightAt != null ? HeightAt(p) : 0f);
        public static Vector3 Foot(Vector2 p, float half, float y = 0f) => new Vector3(p.x, FootHeight(p, half) + y, p.y);
        // While a footprint's pieces are drawn: Ground() does not go below its foot, so its body (a Box) and the stakes stand where
        // the built one will. Tiles and Bars ignore it and lie on the ground (22 Nov).
        public static float? Floor;
    }
}
