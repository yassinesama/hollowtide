#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>
    /// The invisible map grid used for pathing and for "what is on this spot". Cells are square (2 m by default).
    /// The map's lower left corner is Origin; a position turns into a cell by subtracting Origin and dividing by CellSize.
    /// </summary>
    public sealed partial class Grid
    {
        public const byte Ground = 0;
        public const byte Water = 1;          // never walkable
        public const byte FreezingWater = 2;  // walkable while the world says lakes are frozen
        public const byte Mountain = 3;       // solid rock: nobody walks it, nothing is built on it, it never freezes; flyers pass over
        public const byte Forest = 4;         // thick woods: solid like rock for walking, building and belts; flyers pass over

        /// <summary>Terrain no one on foot may enter: water (unless frozen), rock, thick woods.</summary>
        public static bool SolidTerrain(byte t, bool lakesFrozen) => t == Water || t == Mountain || t == Forest || (t == FreezingWater && !lakesFrozen);

        /// <summary>
        /// Per cell: which raised plateau it is on (0 for the low ground), and whether it is part of a ramp. Stepping between two cells of
        /// different levels crosses a cliff, which only climbers can do, unless one of the two cells is a ramp.
        /// </summary>
        public readonly byte[] level;
        public readonly bool[] ramp;
        /// <summary>10 Nov, the valley floor: belts, bridges and junctions only; no other building (World.CheckBuilding answers belt_only).</summary>
        public readonly bool[] beltOnly;
        /// <summary>10 Nov, the dead soil round a spawn point: an enemy standing on it is spared by daylight.</summary>
        public readonly bool[] deadSoil;

        public bool CliffBetween(int a, int b)
        {
            if (!Shut(a, b)) return false;
            // 22 Nov, rules 102 (Yassine: "It can step off a ramp side if close enough so it's not too high. Make it respect normal
            // physics"): a step between a slope tile and a tile off the slope, shut above, is open where the ground's heights differ by at
            // most SideStep metres. Up and down the slope itself is decided above, as before.
            if (SideByHeight && ramp[a] != ramp[b] && (Sloped(a) || Sloped(b))) return Math.Abs(GroundHeight(a) - GroundHeight(b)) > SideStep + 1e-3f;
            return true;
        }

        /// <summary>The floor rule before rules 102: another level is a cliff unless the step is on a ramp; rules 20 shuts the slope's sides.</summary>
        bool Shut(int a, int b)
        {
            if (level[a] != level[b]) return RampBothEnds ? !(ramp[a] && ramp[b]) : !ramp[a] && !ramp[b];
            if (!RampAxisOnly || ramp[a] == ramp[b]) return false;
            // 16 Nov, rules 20 (Yassine: "Never in the game can a unit go from floor 0 to floor 1 without the ramp ... it should act like a wall"):
            // onto or off the slope only along its axis (from the foot or up to the top), never over its sides.
            int r = ramp[a] ? a : b, o = ramp[a] ? b : a;
            if (RampRise[r] >= 1f || (RampUpX[r] == 0 && RampUpY[r] == 0)) return false;   // the top, on the plateau, or a short ramp: no sides
            float dx = o % Width - r % Width, dy = o / Width - r / Width;
            float along = Math.Abs(dx * RampUpX[r] + dy * RampUpY[r]) / (float)Math.Sqrt(dx * dx + dy * dy);
            return along < (RampAxisStrict ? 0.75f : 0.7f);   // rules 84: a diagonal step (0.707) onto the slope is over its side, a wall
        }

        /// <summary>Rules 102: steps off a slope's side are judged by height (CliffBetween). World keeps it in step with its Rules and the content.</summary>
        [SaveAdded(28)] public bool SideByHeight;
        /// <summary>Rules 102: the highest step, in metres, a walker or a belt takes off a slope's side (limits "rampSideStepMetres").</summary>
        [SaveAdded(28)] public float SideStep;
        /// <summary>A plateau's height when its map gives none, in metres (the maps' own default).</summary>
        public const float DefaultLevelHeight = 6f;
        /// <summary>Rules 102: per level, the height of its top in metres (MarkPlateau); level 0 is the low ground.</summary>
        [SaveAdded(28)] public readonly float[] LevelHeight = DefaultHeights();
        /// <summary>Rules 102: per slope tile on the low ground, the level its slope climbs to (0 off slopes).</summary>
        [SaveAdded(28)] public readonly byte[] rampTop;

        static float[] DefaultHeights()
        {
            var h = new float[256];
            for (int i = 1; i < h.Length; i++) h[i] = DefaultLevelHeight;
            return h;
        }

        /// <summary>A ramp cell with a slope drawn (an uphill way).</summary>
        /// <summary>A ramp tile that leans (it has an uphill way): from rules 127 no building stands on one (World.SlopeReason).</summary>
        public bool Sloped(int c) => ramp[c] && (RampUpX[c] != 0 || RampUpY[c] != 0);

        /// <summary>26 Nov, rules 129: a sloped tile whose centre is below the slope's top (rise under 1). A rise 1 tile lies past the top line, level with the plateau.</summary>
        public bool Leans(int c) => Sloped(c) && RampRise[c] < 1f;

        /// <summary>
        /// 26 Nov: the steepest a slope may lean, metres up per metre along (2 up for 1 along). A map whose slope is steeper is refused at
        /// load (TooSteep), so the drawing may take anything steeper for a cliff face (MapView.SteepestGrade hands it on).
        /// </summary>
        public const float SteepestGrade = 2f;

        /// <summary>A slope climbing this many metres over this run (0: RampRunMetres) leans more than SteepestGrade.</summary>
        public static bool TooSteep(float height, float run) => height > SteepestGrade * (run > 0 ? run : RampRunMetres) + 1e-4f;

        /// <summary>
        /// Rules 102: the ground's height at a cell in metres: its level's height on a plateau, how far up times the plateau's height on a
        /// slope, 0 on the low ground. The rules' own copy of what MapView.HeightAt works out per point for the drawing.
        /// </summary>
        public float GroundHeight(int c) => HeightOf(level[c], ramp[c], RampRise[c], LevelHeight[level[c]], rampTop[c] > 0 ? LevelHeight[rampTop[c]] : 0f);

        /// <summary>
        /// The one ground height rule (rules and drawing alike; MapView.HeightAt reads it per point): on a plateau (level above 0) its top's
        /// height; on a slope tile below, how far up it is (0 at the foot to 1 at the edge, clamped) times the height of the plateau it
        /// climbs to; 0 on the low ground.
        /// </summary>
        public static float HeightOf(int level, bool ramp, float rise, float levelHeight, float topHeight)
            => level > 0 ? levelHeight : ramp ? topHeight * (rise < 0f ? 0f : rise > 1f ? 1f : rise) : 0f;

        /// <summary>16 Nov, rules 20: the slope's sides are walls too (see CliffBetween). World keeps it in step with its Rules.</summary>
        [SaveAdded(8)] public bool RampAxisOnly;
        /// <summary>19 Nov night, rules 84: onto or off a slope straight along its axis only (a diagonal step from its side is a wall too). World keeps it in step with its Rules.</summary>
        [SaveAdded(26)] public bool RampAxisStrict;

        /// <summary>
        /// 16 Nov, rules level 15 (his case 15: runners up the cliff beside the ramp): a step changes level only from a ramp cell to a ramp cell. Before,
        /// one ramp cell at either end was enough, so the corners beside a ramp were a way up and down. World keeps it in step with its Rules.
        /// </summary>
        [SaveAdded(5)] public bool RampBothEnds;

        /// <summary>
        /// 11 Nov night, height (DESIGN.md "height, one rule set"): can something standing on cell a touch something on cell b? The same floor,
        /// or both on a ramp. A melee blow, a splash, an aura, a landing spot all ask this; walking keeps CliffBetween; arrows ignore it.
        /// </summary>
        public bool Joined(int a, int b) => (level[a] == level[b] || (ramp[a] && ramp[b])) && (!JoinByRise || ShortRamp(a) || ShortRamp(b) || Math.Abs(Rise(a) - Rise(b)) <= JoinStep);

        /// <summary>
        /// 22 Nov, rules 100 (Yassine: "The ox manages to charge turret that are way higher ... a general thing for mele attacking higher
        /// points"): Joined also asks that the two spots stand at about the same height. A slope's low cells are on the low floor, so before,
        /// a tower on a slope's top (rules 92) was in reach from the plain ground at the cliff's foot beside the slope. World keeps it in step with its Rules.
        /// </summary>
        [SaveAdded(28)] public bool JoinByRise;
        /// <summary>Rules 100: the most two spots' heights may differ, as a share of a plateau's height, for a blow from one to land on the other.</summary>
        public const float JoinStep = 0.5f;

        /// <summary>
        /// Rules 100: how high a cell's ground is, as a share of a plateau's height: 1 on a plateau, how far up the slope on a slope's low cells,
        /// 0 on the low ground.
        /// </summary>
        public float Rise(int c) => level[c] > 0 ? 1f : ramp[c] ? RampRise[c] : 0f;

        /// <summary>Rules 100: a ramp cell with no slope drawn (no uphill way, no rise): it joins its two floors as before, whatever their heights.</summary>
        bool ShortRamp(int c) => ramp[c] && RampUpX[c] == 0 && RampUpY[c] == 0;

        /// <summary>How far a drawn ramp runs out from the cliff edge on the low side, in metres (shift-world draws the slope this long).</summary>
        public const float RampRunMetres = 9f;
        /// <summary>Per ramp cell: how far up the slope its centre is, 0 at the foot (RampRunMetres out) to 1 at the cliff edge and on the top. 0 off ramps.</summary>
        public readonly float[] RampRise;
        /// <summary>Per ramp cell: the uphill direction (a unit vector into the plateau). 0, 0 off ramps.</summary>
        public readonly float[] RampUpX, RampUpY;

        /// <summary>Per cell: a standing tree (a blocking node with wood left). Solid for walkers, units and climbers; fliers pass over.</summary>
        public readonly bool[] tree;

        /// <summary>Nobody walks here: water (unless frozen, or a belt laid over a river), rock, forest or a standing tree.</summary>
        public bool Solid(int cell, bool lakesFrozen) => SolidGround(cell, lakesFrozen) || tree[cell];

        /// <summary>The terrain alone stops walkers here: water, rock or thick woods, but not a river tile with a belt over it.</summary>
        public bool SolidGround(int cell, bool lakesFrozen) => SolidTerrain(terrain[cell], lakesFrozen) && !walkway[cell];

        /// <summary>
        /// Per cell (the second wave, 8 Nov): part of a river (its water and its fords), and a belt laid over river water, which walkers cross like a
        /// footbridge. A ford is ground that is also river: walked and swum.
        /// </summary>
        public readonly bool[] river, walkway;

        /// <summary>Water a swimmer swims in: a lake or river tile (frozen or not, a swimmer goes under the ice) or a ford.</summary>
        public bool Swimmable(int cell) => terrain[cell] == Water || terrain[cell] == FreezingWater || river[cell];

        /// <summary>A tile of land beside water (four ways): where a shore building may stand and where a swimmer comes ashore.</summary>
        public bool Shore(int cell)
        {
            if (Swimmable(cell) && terrain[cell] != Ground) return false;
            int x = cell % Width, y = cell / Width;
            return (x > 0 && Swimmable(cell - 1) && terrain[cell - 1] != Ground) || (x < Width - 1 && Swimmable(cell + 1) && terrain[cell + 1] != Ground)
                || (y > 0 && Swimmable(cell - Width) && terrain[cell - Width] != Ground) || (y < Height - 1 && Swimmable(cell + Width) && terrain[cell + Width] != Ground);
        }

        public readonly Vec2 Origin;
        public readonly float CellSize;
        public readonly int Width;   // in cells
        public readonly int Height;  // in cells
        public readonly float WorldWidth;
        public readonly float WorldHeight;

        internal readonly byte[] terrain;
        /// <summary>25 Nov, rules 122: counts every change of the terrain, so what is worked out from it (the rock tiles' heights) is worked out again.</summary>
        [NotSaved] public int TerrainVersion;
        /// <summary>The id of the wall or building standing on each cell, 0 when free.</summary>
        internal readonly int[] blocker;
        /// <summary>Hit points of what stands on each cell (a field turns them into the time to break it).</summary>
        internal readonly int[] blockerCost;
        /// <summary>True where the blocker is a gate: your own units walk through, enemies must break it.</summary>
        internal readonly bool[] gate;

        /// <summary>Walls stand on the edges between tiles: per cell, the wall on its north edge and on its east edge, 0 when none.</summary>
        internal readonly int[] edgeNorth, edgeEast;
        /// <summary>Hit points of those walls (a field turns them into the time to break them).</summary>
        internal readonly int[] edgeNorthCost, edgeEastCost;
        /// <summary>True where that wall is a gate: your own units and belts pass, enemies must break it.</summary>
        internal readonly bool[] edgeNorthGate, edgeEastGate;

        public Grid(Vec2 origin, float worldWidth, float worldHeight, float cellSize)
        {
            Origin = origin;
            CellSize = cellSize;
            WorldWidth = worldWidth;
            WorldHeight = worldHeight;
            Width = Math.Max(1, (int)Math.Ceiling(worldWidth / cellSize));
            Height = Math.Max(1, (int)Math.Ceiling(worldHeight / cellSize));
            terrain = new byte[Width * Height];
            level = new byte[Width * Height];
            rampTop = new byte[Width * Height];
            ramp = new bool[Width * Height];
            RampRise = new float[Width * Height];
            RampUpX = new float[Width * Height];
            RampUpY = new float[Width * Height];
            beltOnly = new bool[Width * Height];
            deadSoil = new bool[Width * Height];
            tree = new bool[Width * Height];
            river = new bool[Width * Height]; walkway = new bool[Width * Height];
            blocker = new int[Width * Height];
            blockerCost = new int[Width * Height];
            gate = new bool[Width * Height];
            edgeNorth = new int[Width * Height]; edgeEast = new int[Width * Height];
            edgeNorthCost = new int[Width * Height]; edgeEastCost = new int[Width * Height];
            edgeNorthGate = new bool[Width * Height]; edgeEastGate = new bool[Width * Height];
        }

        public int CellCount => Width * Height;
        public ReadOnlySpan<byte> Terrain => terrain;

        public bool InMap(Vec2 p) => p.x >= Origin.x && p.y >= Origin.y && p.x <= Origin.x + WorldWidth && p.y <= Origin.y + WorldHeight;

        public int CellX(float x) { int c = (int)Math.Floor((x - Origin.x) / CellSize); return c < 0 ? 0 : (c >= Width ? Width - 1 : c); }
        public int CellY(float y) { int c = (int)Math.Floor((y - Origin.y) / CellSize); return c < 0 ? 0 : (c >= Height ? Height - 1 : c); }
        public int CellOf(Vec2 p) => CellY(p.y) * Width + CellX(p.x);
        public int CellOf(float x, float y) => CellY(y) * Width + CellX(x);

        public Vec2 CellCentre(int cell)
        {
            int cx = cell % Width, cy = cell / Width;
            return new Vec2(Origin.x + (cx + 0.5f) * CellSize, Origin.y + (cy + 0.5f) * CellSize);
        }

        public byte TerrainAt(Vec2 p) => terrain[CellOf(p)];
        public int BlockerAt(int cell) => blocker[cell];

        /// <summary>Marks every cell whose centre is inside the polygon as water (and as river, for a river).</summary>
        public void MarkWater(Vec2[] polygon, bool freezes, bool isRiver = false)
        {
            byte t = freezes ? FreezingWater : Water;
            foreach (int c in CellsInside(polygon)) { terrain[c] = t; river[c] |= isRiver; }
            TerrainVersion++;
        }

        /// <summary>A ford: the river tile at p becomes ground everyone walks, and stays river for swimmers.</summary>
        public void MarkFord(Vec2 p)
        {
            int c = CellOf(p);
            terrain[c] = Ground;
            river[c] = true;
            TerrainVersion++;
        }

        /// <summary>Marks every cell whose centre is inside the polygon as thick forest.</summary>
        public void MarkForest(Vec2[] polygon)
        {
            foreach (int c in CellsInside(polygon)) terrain[c] = Forest;
            TerrainVersion++;
        }

        /// <summary>Raises every cell whose centre is inside the polygon to this plateau (1 to 255).</summary>
        public void MarkPlateau(Vec2[] polygon, byte id)
        {
            foreach (int c in CellsInside(polygon)) level[c] = id;
        }

        /// <summary>The same with its top's height in metres (rules 102 measures steps off a slope's side with it).</summary>
        public void MarkPlateau(Vec2[] polygon, byte id, float height)
        {
            MarkPlateau(polygon, id);
            LevelHeight[id] = height > 0 ? height : DefaultLevelHeight;
        }

        /// <summary>A ramp: the cells on both sides of this stretch of cliff (centres within 1.5 m of it) can be walked up and down.</summary>
        public void MarkRamp(Vec2 a, Vec2 b) => MarkRamp(a, b, null);

        /// <summary>
        /// A ramp on the edge of this plateau (11 Nov night): as above, and on the low side the whole drawn slope too, RampRunMetres out along the
        /// segment's length, with each cell's rise (0 at the foot, 1 at the edge) and the uphill direction. polygon null: the short ramp only.
        /// </summary>
        public void MarkRamp(Vec2 a, Vec2 b, Vec2[]? polygon) => MarkRamp(a, b, polygon, RampRunMetres);

        /// <summary>The same with the slope's own length (16 Nov: the map's plateau "slope", foot to top; the abbey's is 5 m).</summary>
        public void MarkRamp(Vec2 a, Vec2 b, Vec2[]? polygon, float run) => MarkRamp(a, b, polygon, run, false);

        /// <summary>
        /// 19 Nov night, rules 84 (Yassine: "why isn't it plane anymore? the path of the monsters is curved somehow"): footprintOnly marks a
        /// slope ramp on its own footprint only: the cells from the foot line (rise 0) to the top line (rise 1) across the segment's width, and
        /// the one plateau row along the top line (rise 1, the plateau's own height) that the slope's top steps onto. No band round the segment,
        /// nothing past its ends: open ground and roads next to a ramp stay flat.
        /// </summary>
        public void MarkRamp(Vec2 a, Vec2 b, Vec2[]? polygon, float run, bool footprintOnly)
        {
            if (run <= 0) run = RampRunMetres;
            var ab = b - a;
            float len = (float)Math.Sqrt(ab.LengthSq);
            // Uphill: the segment's normal that points into the plateau (tested a little inside from the middle).
            var n = len < 1e-3f ? new Vec2(0, 0) : new Vec2(-ab.y / len, ab.x / len);
            if (polygon != null && len >= 1e-3f && !PointInPolygon((a + b) * 0.5f + n * 0.5f, polygon)) n = new Vec2(-n.x, -n.y);
            int topCell = CellOf((a + b) * 0.5f + n * (CellSize * 0.5f));
            byte top = topCell >= 0 ? level[topCell] : (byte)0;   // rules 102: the level this slope climbs to
            // 20 Nov (the Range took 2.2 s to start in the app: 60 ramps, each walking all 463,000 cells): only the cells a ramp can
            // mark are walked. A marked cell's centre lies within 1.5 m of the stretch, or within the slope's run of it on the low side,
            // or within a cell of it on the top: so inside the stretch's box grown by the largest of those (and one cell more).
            float grow = Math.Max(1.5f, Math.Max(run, CellSize));
            int x0 = Math.Max(0, (int)Math.Floor((Math.Min(a.x, b.x) - grow - Origin.x) / CellSize) - 1), x1 = Math.Min(Width - 1, (int)Math.Ceiling((Math.Max(a.x, b.x) + grow - Origin.x) / CellSize) + 1);
            int y0 = Math.Max(0, (int)Math.Floor((Math.Min(a.y, b.y) - grow - Origin.y) / CellSize) - 1), y1 = Math.Min(Height - 1, (int)Math.Ceiling((Math.Max(a.y, b.y) + grow - Origin.y) / CellSize) + 1);
            for (int cy = y0; cy <= y1; cy++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    int cell = cy * Width + cx;
                    var c = new Vec2(Origin.x + (cx + 0.5f) * CellSize, Origin.y + (cy + 0.5f) * CellSize);
                    float raw = ab.LengthSq < 1e-6f ? 0 : ((c.x - a.x) * ab.x + (c.y - a.y) * ab.y) / ab.LengthSq;
                    float t = Math.Max(0, Math.Min(1, raw));
                    bool near = Vec2.Dist(c, a + ab * t) <= 1.5f;
                    float into = (c.x - a.x) * n.x + (c.y - a.y) * n.y;           // metres into the plateau, negative out on the low side
                    bool slope = polygon != null && raw >= 0 && raw <= 1 && into < 0 && -into <= run;
                    if (footprintOnly && polygon != null) near = raw >= 0 && raw <= 1 && into >= 0 && into < CellSize;   // the top row only
                    if (!near && !slope) continue;
                    ramp[cell] = true;
                    if (polygon == null) continue;
                    float rise = into >= 0 ? 1f : Math.Max(0f, 1f + into / run);
                    if (rise >= RampRise[cell]) { RampRise[cell] = rise; RampUpX[cell] = n.x; RampUpY[cell] = n.y; rampTop[cell] = top; }
                }
        }

        /// <summary>Marks every cell whose centre is inside the polygon as dead soil.</summary>
        public void MarkDeadSoil(Vec2[] polygon)
        {
            foreach (int c in CellsInside(polygon)) deadSoil[c] = true;
        }

        /// <summary>Marks every cell whose centre is inside the polygon as belt only (the map's "beltOnly" zones).</summary>
        public void MarkBeltOnly(Vec2[] polygon)
        {
            foreach (int c in CellsInside(polygon)) beltOnly[c] = true;
        }

        /// <summary>Marks every cell whose centre is inside the polygon as mountain.</summary>
        public void MarkMountain(Vec2[] polygon)
        {
            foreach (int c in CellsInside(polygon)) terrain[c] = Mountain;
            TerrainVersion++;
        }

        /// <summary>
        /// The cells whose centre lies inside the polygon, in rows from the bottom. Only the cells under its outline are tested
        /// (19 Nov night, world: the Range took 2.5 s to start when every outline tested every cell).
        /// </summary>
        IEnumerable<int> CellsInside(Vec2[] polygon)
        {
            Box(polygon, out int bx0, out int bx1, out int by0, out int by1);
            for (int cy = by0; cy <= by1; cy++)
                for (int cx = bx0; cx <= bx1; cx++)
                    if (PointInPolygon(new Vec2(Origin.x + (cx + 0.5f) * CellSize, Origin.y + (cy + 0.5f) * CellSize), polygon)) yield return cy * Width + cx;
        }

        /// <summary>The cells a polygon's bounding box covers, clipped to the grid (an empty range when it lies off it).</summary>
        void Box(Vec2[] poly, out int x0, out int x1, out int y0, out int y1)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var v in poly) { minX = Math.Min(minX, v.x); maxX = Math.Max(maxX, v.x); minY = Math.Min(minY, v.y); maxY = Math.Max(maxY, v.y); }
            x0 = Math.Max(0, (int)Math.Floor((minX - Origin.x) / CellSize) - 1); x1 = Math.Min(Width - 1, (int)Math.Ceiling((maxX - Origin.x) / CellSize) + 1);
            y0 = Math.Max(0, (int)Math.Floor((minY - Origin.y) / CellSize) - 1); y1 = Math.Min(Height - 1, (int)Math.Ceiling((maxY - Origin.y) / CellSize) + 1);
        }

        public static bool PointInPolygon(Vec2 p, Vec2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        internal void ClearBlockers()
        {
            Array.Clear(blocker, 0, blocker.Length);
            Array.Clear(blockerCost, 0, blockerCost.Length);
            Array.Clear(gate, 0, gate.Length);
            Array.Clear(edgeNorth, 0, edgeNorth.Length); Array.Clear(edgeEast, 0, edgeEast.Length);
            Array.Clear(edgeNorthCost, 0, edgeNorthCost.Length); Array.Clear(edgeEastCost, 0, edgeEastCost.Length);
            Array.Clear(edgeNorthGate, 0, edgeNorthGate.Length); Array.Clear(edgeEastGate, 0, edgeEastGate.Length);
        }

        /// <summary>The nearest point where tile corners meet: where a wall starts and ends.</summary>
        public Vec2 SnapCorner(Vec2 p) => new Vec2(Origin.x + (float)Math.Round((p.x - Origin.x) / CellSize) * CellSize, Origin.y + (float)Math.Round((p.y - Origin.y) / CellSize) * CellSize);

        /// <summary>
        /// The tile edge from a to b, one tile long on the corner lattice: the cell south or west of it, and whether that is the cell's north
        /// edge (otherwise its east edge). False for anything else, and for the map's border, which has a tile on one side only.
        /// </summary>
        public bool EdgeAt(Vec2 a, Vec2 b, out int cell, out bool north)
        {
            cell = -1; north = false;
            float h = CellSize * 0.5f, mx = (a.x + b.x) * 0.5f, my = (a.y + b.y) * 0.5f;
            bool flat = Math.Abs(a.y - b.y) < 0.01f;
            if (flat == (Math.Abs(a.x - b.x) < 0.01f)) return false;
            var one = flat ? new Vec2(mx, my - h) : new Vec2(mx - h, my);
            var two = flat ? new Vec2(mx, my + h) : new Vec2(mx + h, my);
            if (!InMap(one) || !InMap(two)) return false;
            cell = CellOf(one); north = flat;
            return true;
        }

        internal void StampEdge(int cell, bool north, int id, int cost, bool isGate)
        {
            if (north) { edgeNorth[cell] = id; edgeNorthCost[cell] = cost; edgeNorthGate[cell] = isGate; }
            else { edgeEast[cell] = id; edgeEastCost[cell] = cost; edgeEastGate[cell] = isGate; }
        }

        /// <summary>The two touching cells' edge as (cell, north), false when they do not touch by an edge.</summary>
        bool EdgeBetween(int a, int b, out int cell, out bool north)
        {
            north = Math.Abs(a - b) == Width;
            cell = Math.Min(a, b);
            return north || (Math.Abs(a - b) == 1 && a / Width == b / Width);
        }

        /// <summary>The wall on the edge between two touching cells, 0 when none (or when they do not touch by an edge).</summary>
        public int EdgeWall(int a, int b) => EdgeBetween(a, b, out int c, out bool n) ? (n ? edgeNorth[c] : edgeEast[c]) : 0;

        public bool EdgeIsGate(int a, int b) => EdgeBetween(a, b, out int c, out bool n) && (n ? edgeNorthGate[c] : edgeEastGate[c]);

        int EdgeCost(int a, int b) => EdgeBetween(a, b, out int c, out bool n) ? (n ? edgeNorthCost[c] : edgeEastCost[c]) : 0;

        /// <summary>A wall in the way of a step between two touching cells, by an edge or across a corner, gates included: the id, or 0.</summary>
        public int WallBetween(int a, int b)
        {
            if (a == b) return 0;
            int ax = a % Width, ay = a / Width, bx = b % Width, by = b / Width;
            if (ax == bx || ay == by) return EdgeWall(a, b);
            int s1 = ay * Width + bx, s2 = by * Width + ax;
            int w = EdgeWall(a, s1);
            if (w == 0) w = EdgeWall(s1, b);
            if (w == 0) w = EdgeWall(a, s2);
            if (w == 0) w = EdgeWall(s2, b);
            return w;
        }

        /// <summary>A wall stops one of your own between these touching cells: a gate lets them through an edge, never across a corner.</summary>
        public bool WallStopsUnits(int a, int b)
        {
            int w = WallBetween(a, b);
            return w != 0 && !(EdgeWall(a, b) == w && EdgeIsGate(a, b));
        }

        /// <summary>The cost of the wall on this step, for a field: its hit points, or -1 when the step cannot be taken at all.</summary>
        internal int StepWallCost(int a, int b, bool solid)
        {
            int w = WallBetween(a, b);
            if (w == 0) return 0;
            if (solid) return WallStopsUnits(a, b) ? -1 : 0;
            return EdgeWall(a, b) == w ? EdgeCost(a, b) : -1; // walkers break a wall square on, never a corner
        }

        /// <summary>Puts a blocker on every cell a rectangle touches.</summary>
        internal void StampRect(Vec2 min, Vec2 max, int id, int cost)
        {
            int x0 = CellX(min.x + 0.01f), x1 = CellX(max.x - 0.01f);
            int y0 = CellY(min.y + 0.01f), y1 = CellY(max.y - 0.01f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Width + x;
                    blocker[c] = id;
                    blockerCost[c] = cost;
                }
        }

        /// <summary>Puts a blocker on every cell a line passes through.</summary>
        internal void StampSegment(Vec2 a, Vec2 b, int id, int cost, bool isGate = false)
        {
            float len = Vec2.Dist(a, b);
            int steps = Math.Max(1, (int)Math.Ceiling(len / (CellSize * 0.25f)));
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                int c = CellOf(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
                blocker[c] = id;
                blockerCost[c] = cost;
                gate[c] = isGate;
            }
        }

        /// <summary>Can one of your own units stand here? Ground (or ice), and no wall or building unless it is a gate or the given exception.</summary>
        internal bool OpenForUnits(int cell, bool lakesFrozen, int exceptId)
        {
            if (SolidGround(cell, lakesFrozen) || tree[cell]) return false;
            int b = blocker[cell];
            return b == 0 || b == exceptId || gate[cell];
        }
    }

    /// <summary>
    /// For every cell, the cheapest cost to reach the goal and which neighbour to step to.
    /// Computed once for everyone (Dijkstra from the goal outward), read by every walker.
    /// Walls and buildings are not blocked, they are expensive: the cost is the time it takes to break them,
    /// so walkers go around when the detour is cheaper and break through when it is not.
    /// </summary>
    public sealed class FlowField
    {
        public const byte NoDirection = 255;
        public const int Unreachable = int.MaxValue;
        public const int StraightCost = 10;
        public const int DiagonalCost = 14;

        // The 8 neighbours: east, north east, north, north west, west, south west, south, south east.
        internal static readonly int[] DX = { 1, 1, 0, -1, -1, -1, 0, 1 };
        internal static readonly int[] DY = { 0, 1, 1, 1, 0, -1, -1, -1 };
        static readonly float Inv2 = 0.70710678f;
        internal static readonly float[] DirX = { 1, Inv2, 0, -Inv2, -1, -Inv2, 0, Inv2 };
        internal static readonly float[] DirY = { 0, Inv2, 1, Inv2, 0, -Inv2, -1, -Inv2 };

        readonly Grid grid;
        internal readonly int[] dist;
        internal readonly byte[] dir;
        // A binary heap of (cost, cell), pre-made so a refresh allocates nothing.
        readonly int[] heapCost;
        readonly int[] heapCell;
        int heapCount;

        public int Refreshes { get; private set; }

        public FlowField(Grid grid)
        {
            this.grid = grid;
            int n = grid.CellCount;
            dist = new int[n];
            dir = new byte[n];
            heapCost = new int[n * 8 + 16];
            heapCell = new int[n * 8 + 16];
            open = new bool[n];
            walled = new bool[n];
            levelEdge = new bool[n];
        }

        /// <summary>Per build: the cell can be walked by this field's kind; a wall stands on one of its four edges.</summary>
        readonly bool[] open, walled, levelEdge;

        /// <summary>The cells a walker steps through from one point to the goal, as cell centres, in order. Empty when no way leads there or before the first Build.</summary>
        public void Trace(Vec2 from, List<Vec2> into)
        {
            into.Clear();
            if (Refreshes == 0) return;
            int w = grid.Width, c = grid.CellOf(from.x, from.y);
            for (int i = 0; i < dist.Length; i++)
            {
                if (dist[c] == Unreachable) break;
                into.Add(grid.CellCentre(c));
                if (dist[c] == 0) return;
                byte d = dir[c];
                if (d == NoDirection) break;
                c = (c / w + DY[d]) * w + c % w + DX[d];
            }
            into.Clear();
        }

        public ReadOnlySpan<int> Distance => dist;
        public ReadOnlySpan<byte> Direction => dir;

        bool solidMode;
        int ignoreId;
        /// <summary>For the next Build: walkers who climb cross cliffs anywhere (not rock or woods).</summary>
        public bool Climbs;

        bool Cliff(int a, int b) => !Climbs && grid.CliffBetween(a, b);

        bool Walkable(int cell, bool lakesFrozen)
        {
            if (solidMode) return grid.OpenForUnits(cell, lakesFrozen, ignoreId);
            if (Swim != 0) return grid.Swimmable(cell) || Ground(cell, lakesFrozen);
            if (wide != null) return wide[cell];
            return Ground(cell, lakesFrozen);
        }

        bool Ground(int cell, bool lakesFrozen)
        {
            byte t = grid.terrain[cell];
            return (t == Grid.Ground || (t == Grid.FreezingWater && lakesFrozen) || grid.walkway[cell]) && (IgnoreTrees || !grid.tree[cell]);
        }

        /// <summary>For the next Build: a field for swimmers (EnemyKind.Swims). 1: water and land cost the same. 2: a land step costs LandStepScale times a water step.</summary>
        public byte Swim;
        public const int LandStepScale = 8;

        /// <summary>A wide field for a walker that treads trees down (size 4 or more): trees do not close its road, only rock, water and the edge.</summary>
        public bool IgnoreTrees;

        /// <summary>
        /// For a walker wider than a tile: its body's half width in cells. A cell is open to it only when every cell whose centre lies within that
        /// distance is ground (water, rock, woods and the map's edge count as closed; walls and buildings stay things to break). 0 for a point walker.
        /// </summary>
        public float ClearRadius;
        /// <summary>The point walker's field to use where this wide field has no road (a wide body is never stuck).</summary>
        public FlowField? Fallback;
        bool[]? wide;

        void MarkWide(bool lakesFrozen)
        {
            int w = grid.Width, h = grid.Height, r = (int)Math.Floor(ClearRadius);
            if (wide == null) wide = new bool[grid.CellCount];
            float r2 = ClearRadius * ClearRadius;
            for (int cy = 0; cy < h; cy++)
                for (int cx = 0; cx < w; cx++)
                {
                    bool ok = true;
                    for (int dy = -r; dy <= r && ok; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            if (dx * dx + dy * dy > r2) continue;
                            int x = cx + dx, y = cy + dy;
                            if (x < 0 || y < 0 || x >= w || y >= h || !Ground(y * w + x, lakesFrozen)) { ok = false; break; }
                            if (WideWalls && (grid.edgeEast[y * w + x] != 0 || grid.edgeNorth[y * w + x] != 0)) { ok = false; break; }   // rules 117
                        }
                    wide[cy * w + cx] = ok;
                }
        }

        /// <summary>
        /// A field for your own units toward one cell: walls and buildings are solid (they never break them), gates are open.
        /// </summary>
        public void BuildForUnits(int goalCell, bool lakesFrozen)
        {
            var c = grid.CellCentre(goalCell);
            float h = grid.CellSize * 0.5f;
            solidMode = true;
            Build(new Vec2(c.x - h, c.y - h), new Vec2(c.x + h, c.y + h), 0, lakesFrozen);
            solidMode = false;
        }

        /// <summary>Recomputes the field toward every cell in the goal rectangle. ignoreBlockerId is the goal itself.</summary>
        /// <summary>The path cost added per hit point of a wall or building in the way, for the next Build.</summary>
        public float CostPerHp = 2f;
        /// <summary>The same for a wall or a building on the way. 0: they are not there as far as the road goes, the walker just breaks what it meets.</summary>
        public float WallCostPerHp = 0f;
        /// <summary>18 Nov, rules 46: a multiplier on one wall's cost by its id (null: 1). The shooters' road makes walls their arrows cannot burn dear.</summary>
        [NotSaved] public Func<int, float>? WallScale;

        /// <summary>19 Nov night, rules 63: a wall on this road costs at least this (a detour this long is taken before a wall is broken); 0 none.</summary>
        [NotSaved] public int WallMinCost;   // set at every build of the road (World.BuildClass)

        /// <summary>24 Nov, rules 117: a wide body's road keeps its whole body off wall lines, so a hole narrower than it is no way for it (World.BuildClass sets it).</summary>
        [NotSaved] public bool WideWalls;

        /// <summary>24 Nov, rules 117: added to every wall crossing on top of its strength's cost (any open way first; among walls, the weakest still costs least). 0 none.</summary>
        [NotSaved] public int WallAddCost;

        int WallStep(int a, int b, int wallHp)
        {
            if (wallHp <= 0) return 0;
            int cost = WallScale == null ? (int)(wallHp * WallCostPerHp) : (int)(wallHp * WallCostPerHp * WallScale(grid.WallBetween(a, b)));
            if (WallCostPerHp > 0 && WallAddCost > 0) return WallAddCost + cost;   // rules 117
            return WallCostPerHp > 0 && cost < WallMinCost ? WallMinCost : cost;
        }

        public void Build(Vec2 goalMin, Vec2 goalMax, int ignoreBlockerId, bool lakesFrozen)
        {
            Refreshes++;
            ignoreId = ignoreBlockerId;
            if (ClearRadius >= 1f && !solidMode) MarkWide(lakesFrozen);
            for (int i = 0; i < dist.Length; i++) { dist[i] = Unreachable; dir[i] = NoDirection; }
            heapCount = 0;
            MarkCells(lakesFrozen);
            SeedGoal(goalMin, goalMax);
            Spread(ignoreBlockerId, lakesFrozen);
            PointCells(ignoreBlockerId);
        }

        /// <summary>
        /// Build, first: what each cell is (open, beside a wall, beside another level), worked out once per build instead of at every one
        /// of its eight steps (12 Nov, speed; same answers).
        /// </summary>
        void MarkCells(bool lakesFrozen)
        {
            int w = grid.Width, h = grid.Height;
            int[] eEast = grid.edgeEast, eNorth = grid.edgeNorth;
            for (int c = 0; c < open.Length; c++)
            {
                open[c] = Walkable(c, lakesFrozen);
                int x = c % w;
                walled[c] = eEast[c] != 0 || eNorth[c] != 0 || (x > 0 && eEast[c - 1] != 0) || (c >= w && eNorth[c - w] != 0);
                // Next to a cell of another level (a cliff may be crossed in its steps); elsewhere every step round it is on one level.
                bool edge = false;
                if (!Climbs)
                {
                    byte lv = grid.level[c];
                    int y = c / w;
                    for (int d = 0; d < 8 && !edge; d++)
                    {
                        int nx = x + DX[d], ny = y + DY[d];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        if (grid.level[ny * w + nx] != lv) edge = true;
                        else if (grid.RampAxisStrict && grid.ramp[ny * w + nx] != grid.ramp[c]) edge = true;   // rules 84: a slope's side is a wall on one level
                    }
                }
                levelEdge[c] = edge;
            }
        }

        /// <summary>Build: every cell of the goal rectangle costs 0 and starts the spread.</summary>
        void SeedGoal(Vec2 goalMin, Vec2 goalMax)
        {
            int w = grid.Width;
            int gx0 = grid.CellX(goalMin.x + 0.01f), gx1 = grid.CellX(goalMax.x - 0.01f);
            int gy0 = grid.CellY(goalMin.y + 0.01f), gy1 = grid.CellY(goalMax.y - 0.01f);
            for (int y = gy0; y <= gy1; y++)
                for (int x = gx0; x <= gx1; x++)
                {
                    int c = y * w + x;
                    dist[c] = 0;
                    Push(0, c);
                }
        }

        /// <summary>Build: the cheapest cost from every cell to the goal, spread outward from it (cheapest first).</summary>
        void Spread(int ignoreBlockerId, bool lakesFrozen)
        {
            int w = grid.Width;
            int[] blk = grid.blocker;
            int[] blkCost = grid.blockerCost;
            while (heapCount > 0)
            {
                Pop(out int cost, out int cell);
                if (cost != dist[cell]) continue; // an old, stale entry
                int cx = cell % w, cy = cell / w;
                bool cliffs = levelEdge[cell];
                for (int d = 0; d < 8; d++)
                {
                    int nc = Step8(cx, cy, d);
                    if (nc < 0 || !open[nc]) continue;
                    if (cliffs && Cliff(cell, nc)) continue;
                    int wallHp = walled[nc] || walled[cell] ? grid.StepWallCost(nc, cell, solidMode) : 0;
                    if (wallHp < 0) continue;
                    bool diagonal = (d & 1) == 1;
                    if (diagonal)
                    {
                        // No cutting corners: both side cells must be free plain ground, on the same level.
                        int s1 = cy * w + cx + DX[d], s2 = (cy + DY[d]) * w + cx;
                        if (!open[s1] || !open[s2]) continue;
                        if (CornerCut(cell, s1, s2, nc, ignoreBlockerId)) continue;
                    }
                    int step = diagonal ? DiagonalCost : StraightCost;
                    if (Swim == 2 && !grid.Swimmable(nc)) step *= LandStepScale; // an eel keeps to the water
                    else if (!solidMode && grid.TrackStepPct != 100 && grid.RoadStep(nc, lakesFrozen)) step = step * grid.TrackStepPct / 100;   // 20 Nov: walkers keep to the drawn roads, and to frozen lakes while frozen
                    // The cost of leaving the neighbour into this cell is paid on the neighbour's own blocker.
                    if (!solidMode && blk[nc] != 0 && blk[nc] != ignoreBlockerId) step += (int)(blkCost[nc] * (Ids.Kind(blk[nc]) == Ids.KindBuilding ? WallCostPerHp : CostPerHp));
                    step += WallStep(nc, cell, wallHp);
                    int nd = cost + step;
                    if (nd < dist[nc])
                    {
                        dist[nc] = nd;
                        Push(nd, nc);
                    }
                }
            }
        }

        /// <summary>The cell one step d (of the eight) from cell (cx, cy), or -1 off the map.</summary>
        int Step8(int cx, int cy, int d)
        {
            int nx = cx + DX[d], ny = cy + DY[d];
            return nx < 0 || ny < 0 || nx >= grid.Width || ny >= grid.Height ? -1 : ny * grid.Width + nx;
        }

        /// <summary>
        /// No cutting corners: a diagonal step from cell to nc past its side cells s1 and s2 is refused across a level edge, or (outside
        /// solid mode) past a blocker other than the goal's.
        /// </summary>
        bool CornerCut(int cell, int s1, int s2, int nc, int ignoreBlockerId)
        {
            if (levelEdge[cell] && (Cliff(cell, s1) || Cliff(cell, s2) || Cliff(s1, nc) || Cliff(s2, nc))) return true;
            int[] blk = grid.blocker;
            return !solidMode && ((blk[s1] != 0 && blk[s1] != ignoreBlockerId) || (blk[s2] != 0 && blk[s2] != ignoreBlockerId));
        }

        /// <summary>Build, last: each cell points at its cheapest neighbour.</summary>
        void PointCells(int ignoreBlockerId)
        {
            int w = grid.Width, h = grid.Height;
            for (int cy = 0; cy < h; cy++)
                for (int cx = 0; cx < w; cx++)
                {
                    int c = cy * w + cx;
                    if (dist[c] == 0 || dist[c] == Unreachable) continue;
                    int best = dist[c];
                    byte bestDir = NoDirection;
                    for (int d = 0; d < 8; d++)
                    {
                        int nc = Step8(cx, cy, d);
                        if (nc < 0 || dist[nc] == Unreachable) continue;
                        int wallHp = walled[c] || walled[nc] ? grid.StepWallCost(c, nc, solidMode) : 0;
                        if (wallHp < 0) continue;
                        int via = dist[nc] + WallStep(c, nc, wallHp); // for a kind that weighs walls, one on the way counts as the time to break it
                        if (via >= best) continue;
                        if (levelEdge[c] && Cliff(c, nc)) continue;
                        if ((d & 1) == 1)
                        {
                            int s1 = cy * w + cx + DX[d], s2 = (cy + DY[d]) * w + cx;
                            if (dist[s1] == Unreachable || dist[s2] == Unreachable) continue;
                            if (CornerCut(c, s1, s2, nc, ignoreBlockerId)) continue;
                        }
                        best = via;
                        bestDir = (byte)d;
                    }
                    dir[c] = bestDir;
                }
        }


        /// <summary>The cell a walker standing in this cell steps into next, or -1.</summary>
        public int NextCell(int cell)
        {
            byte d = dir[cell];
            if (d == NoDirection) return -1;
            int w = grid.Width;
            return (cell / w + DY[d]) * w + (cell % w + DX[d]);
        }

        void Push(int cost, int cell)
        {
            int i = heapCount++;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (heapCost[parent] <= cost) break;
                heapCost[i] = heapCost[parent];
                heapCell[i] = heapCell[parent];
                i = parent;
            }
            heapCost[i] = cost;
            heapCell[i] = cell;
        }

        void Pop(out int cost, out int cell)
        {
            cost = heapCost[0];
            cell = heapCell[0];
            heapCount--;
            if (heapCount == 0) return;
            int lastCost = heapCost[heapCount], lastCell = heapCell[heapCount];
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1;
                if (l >= heapCount) break;
                int r = l + 1;
                int m = (r < heapCount && heapCost[r] < heapCost[l]) ? r : l;
                if (heapCost[m] >= lastCost) break;
                heapCost[i] = heapCost[m];
                heapCell[i] = heapCell[m];
                i = m;
            }
            heapCost[i] = lastCost;
            heapCell[i] = lastCell;
        }
    }

    /// <summary>
    /// The map cut into squares (4 m by default), each holding the slots of the things inside it, rebuilt every tick
    /// by counting sort (two sweeps, no lists). "Who is within 9 m of this tower" becomes "look in the squares around it".
    /// </summary>
    public sealed class Buckets
    {
        readonly Vec2 origin;
        readonly float cellSize;
        readonly int w, h;
        readonly int[] start;     // per cell, where its slots begin in sorted
        readonly int[] count;     // per cell
        readonly int[] sorted;    // slots, grouped by cell
        readonly int[] itemCell;  // per slot, its cell this tick

        public Buckets(Vec2 origin, float worldWidth, float worldHeight, float cellSize, int capacity)
        {
            this.origin = origin;
            this.cellSize = cellSize;
            w = Math.Max(1, (int)Math.Ceiling(worldWidth / cellSize));
            h = Math.Max(1, (int)Math.Ceiling(worldHeight / cellSize));
            start = new int[w * h + 1];
            count = new int[w * h];
            sorted = new int[capacity];
            itemCell = new int[capacity];
        }

        int Cx(float x) { int c = (int)Math.Floor((x - origin.x) / cellSize); return c < 0 ? 0 : (c >= w ? w - 1 : c); }
        int Cy(float y) { int c = (int)Math.Floor((y - origin.y) / cellSize); return c < 0 ? 0 : (c >= h ? h - 1 : c); }

        public void Build(SlotAllocator slots, float[] xs, float[] ys)
        {
            Array.Clear(count, 0, count.Length);
            int high = slots.High;
            for (int s = 0; s < high; s++)
            {
                if (!slots.IsAlive(s)) { itemCell[s] = -1; continue; }
                int c = Cy(ys[s]) * w + Cx(xs[s]);
                itemCell[s] = c;
                count[c]++;
            }
            int sum = 0;
            for (int c = 0; c < count.Length; c++) { start[c] = sum; sum += count[c]; count[c] = 0; }
            start[count.Length] = sum;
            for (int s = 0; s < high; s++)
            {
                int c = itemCell[s];
                if (c < 0) continue;
                sorted[start[c] + count[c]++] = s;
            }
        }

        /// <summary>Writes into result up to max slots really inside the circle, from every square it touches, and returns how many. A pile stops the search early, so it stays cheap.</summary>
        public int QueryNear(Vec2 centre, float radius, float[] xs, float[] ys, int[] result, int max) => Collect(centre, radius, xs, ys, result, max);

        /// <summary>Writes into result every slot in the squares the circle touches (a few extra, so check the distance) and returns how many.</summary>
        public int Query(Vec2 centre, float radius, int[] result) => Collect(centre, radius, null, null, result, result.Length);

        /// <summary>The two queries' one walk: the squares the circle touches, in rows; with positions (xs, ys) only the slots really inside it. Stops at max or a full result.</summary>
        int Collect(Vec2 centre, float radius, float[]? xs, float[]? ys, int[] result, int max)
        {
            int x0 = Cx(centre.x - radius), x1 = Cx(centre.x + radius);
            int y0 = Cy(centre.y - radius), y1 = Cy(centre.y + radius);
            float r2 = radius * radius;
            int n = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * w + x;
                    int s = start[c], e = s + count[c];
                    for (int i = s; i < e; i++)
                    {
                        if (n >= max || n >= result.Length) return n;
                        int slot = sorted[i];
                        if (xs != null && ys != null)
                        {
                            float dx = xs[slot] - centre.x, dy = ys[slot] - centre.y;
                            if (dx * dx + dy * dy > r2) continue;
                        }
                        result[n++] = slot;
                    }
                }
            return n;
        }
    }

    /// <summary>
    /// What the player knows of the map, one byte per cell: 0 never seen (nothing there may be shown), 1 seen before but out of sight now
    /// (the ground is known, nothing that moves), 2 in sight now. Sight is recomputed from scratch by BeginSight, AddSight for each thing
    /// that sees, then EndSight; a place everyone left goes back to 1. Reveal marks cells seen before without putting them in sight.
    /// </summary>
    public sealed class Fog
    {
        public const byte NeverSeen = 0, SeenBefore = 1, InSightNow = 2;

        public readonly Vec2 Origin;
        public readonly float CellSize;
        public readonly int Width;
        public readonly int Height;
        internal readonly byte[] revealed;
        readonly byte[] next;
        bool building;

        public Fog(Vec2 origin, float worldWidth, float worldHeight, float cellSize)
        {
            Origin = origin;
            CellSize = cellSize;
            Width = Math.Max(1, (int)Math.Ceiling(worldWidth / cellSize));
            Height = Math.Max(1, (int)Math.Ceiling(worldHeight / cellSize));
            revealed = new byte[Width * Height];
            next = new byte[Width * Height];
        }

        /// <summary>Per cell, row by row from the lower left corner: 0 never seen, 1 seen before, 2 in sight now. Nonzero means revealed.</summary>
        public ReadOnlySpan<byte> Revealed => revealed;
        /// <summary>The same bytes as Revealed, named for the three states.</summary>
        public ReadOnlySpan<byte> States => revealed;

        /// <summary>Counts up whenever any cell changes state (newly seen, or in or out of sight), so the screen redraws the fog only then.</summary>
        public int Version { get; private set; }

        /// <summary>While on, every cell is in sight (the debug reveal and tools that ignore the fog).</summary>
        public bool AllInSight { get; private set; }

        int CellIndex(Vec2 p)
        {
            int cx = (int)Math.Floor((p.x - Origin.x) / CellSize), cy = (int)Math.Floor((p.y - Origin.y) / CellSize);
            if (cx < 0 || cy < 0 || cx >= Width || cy >= Height) return -1;
            return cy * Width + cx;
        }

        /// <summary>The state of the cell under p (0 outside the map).</summary>
        public byte StateAt(Vec2 p) { int i = CellIndex(p); return i < 0 ? NeverSeen : revealed[i]; }

        /// <summary>Seen at least once (state 1 or 2).</summary>
        public bool IsRevealed(Vec2 p) => StateAt(p) != NeverSeen;

        /// <summary>In someone's sight right now (state 2).</summary>
        public bool InSight(Vec2 p) => StateAt(p) == InSightNow;

        /// <summary>Marks the circle as seen before (cells already in sight stay in sight).</summary>
        public void Reveal(Vec2 centre, float radius)
        {
            bool changed = false;
            Stamp(revealed, centre, radius, SeenBefore, ref changed);
            if (changed) Version++;
        }

        /// <summary>Every cell in sight until SetAllInSight(false).</summary>
        public void RevealAll() => SetAllInSight(true);

        public void SetAllInSight(bool on)
        {
            AllInSight = on;
            if (on) { for (int i = 0; i < revealed.Length; i++) revealed[i] = InSightNow; Version++; }
        }

        /// <summary>Starts a new sight pass: everything in sight drops back to seen before, in a scratch copy.</summary>
        public void BeginSight()
        {
            building = true;
            for (int i = 0; i < revealed.Length; i++) next[i] = revealed[i] == NeverSeen ? NeverSeen : SeenBefore;
        }

        /// <summary>One thing that sees: the circle is in sight in this pass.</summary>
        public void AddSight(Vec2 centre, float radius)
        {
            if (!building || radius <= 0) return;
            bool unused = false;
            Stamp(next, centre, radius, InSightNow, ref unused);
        }

        /// <summary>Ends the pass: the new states replace the old, and Version goes up when any cell changed.</summary>
        public void EndSight()
        {
            building = false;
            if (AllInSight) return;
            bool changed = false;
            for (int i = 0; i < revealed.Length; i++)
                if (revealed[i] != next[i]) { revealed[i] = next[i]; changed = true; }
            if (changed) Version++;
        }

        /// <summary>Copies a saved state back (the debug reveal turned off) and drops everything to seen before until the next sight pass.</summary>
        public void Restore(byte[] saved)
        {
            AllInSight = false;
            for (int i = 0; i < revealed.Length && i < saved.Length; i++) revealed[i] = saved[i] == NeverSeen ? NeverSeen : SeenBefore;
            Version++;
        }

        void Stamp(byte[] into, Vec2 centre, float radius, byte value, ref bool changed)
        {
            int x0 = Math.Max(0, (int)Math.Floor((centre.x - radius - Origin.x) / CellSize));
            int x1 = Math.Min(Width - 1, (int)Math.Floor((centre.x + radius - Origin.x) / CellSize));
            int y0 = Math.Max(0, (int)Math.Floor((centre.y - radius - Origin.y) / CellSize));
            int y1 = Math.Min(Height - 1, (int)Math.Floor((centre.y + radius - Origin.y) / CellSize));
            float r2 = radius * radius;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * Width + x;
                    if (into[i] >= value) continue;
                    float cx = Origin.x + (x + 0.5f) * CellSize - centre.x, cy = Origin.y + (y + 0.5f) * CellSize - centre.y;
                    if (cx * cx + cy * cy <= r2) { into[i] = value; changed = true; }
                }
        }
    }
}
