using System.Collections.Generic;

namespace Hollowtide.Bridge
{
    // Moved from Bridge/ISimSource.cs on 13 Nov (the film): the map's static parts, filled once per run, read by the terrain and
    // written in a film's header. Plain C#, no Unity.
    // The static parts of the map, for drawing the terrain.
    public sealed partial class MapView
    {
        // Whether a map point lies inside a polygon of map points.
        public static bool Inside(List<(float x, float y)> poly, float px, float py)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > py) != (poly[j].y > py) && px < (poly[j].x - poly[i].x) * (py - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }

        public string Name;
        /// <summary>19 Nov night (the Range): draw ground only (map "bare"); no day clock ("dayOnly"); no fire to lose ("fireCannotGoOut"); the counters on ("towerCounters").</summary>
        public bool Bare, DayOnly, NoFireLoss, TowerCounters, EndlessAmmo;
        /// <summary>19 Nov night (the Range): each lane's enemy kind index, where its lines come out (west) and where they leave (east).</summary>
        public readonly List<(string id, int kind, float fromX, float fromY, float toX, float toY, float width)> Lanes = new List<(string, int, float, float, float, float, float)>();
        public float Width, Height;
        public readonly List<NodeView> Nodes = new List<NodeView>();
        public readonly List<WaterView> Water = new List<WaterView>();
        // Rock ridges nobody walks through (bats fly over): each a polygon of map points.
        public readonly List<List<(float x, float y)>> Mountains = new List<List<(float, float)>>();
        // Dense forest nobody walks through (bats fly over): each a polygon.
        public readonly List<List<(float x, float y)>> Forest = new List<List<(float, float)>>();
        // Raised plateaus: the polygon, and the ramps (segments on its edge) where you can walk up.
        public readonly List<(List<(float x, float y)> polygon, List<(float ax, float ay, float bx, float by)> ramps)> Plateaus = new List<(List<(float, float)>, List<(float, float, float, float)>)>();
        public readonly List<(string id, float x, float y)> Rifts = new List<(string, float, float)>();
        // The sim's own blocking grid (CONTRACT.md section 5): one byte per cell, row by row from the
        // lower left: 0 ground, 1 water, 2 freezing water, 3 rock, 4 forest. Rock and forest are drawn
        // from these cells, never from the map's outlines, so what you see is exactly what blocks.
        public float GridOriginX, GridOriginY, GridCell;
        public int GridWidth, GridHeight;
        public byte[] GridTerrain = new byte[0];
        // Height (design, 11 Nov night "height, one rule set"): each cell's floor, 0 the low ground, n the plateau numbered n
        // (map.Plateaus[n - 1]), decided by whether the cell's centre is inside content's polygon; and the cells a body may
        // cross from one floor to the other (the sim's ramps). The world's ground height is built from these, never guessed.
        public byte[] GridLevel = new byte[0];
        public bool[] GridRamp = new bool[0];
        // Per ramp cell (sim 2eea63b): how far up its centre is, 0 at the foot RampRun metres out to 1 at the cliff edge and on
        // the top, and the uphill direction (a unit vector into the plateau; 0, 0 off ramps).
        public float[] GridRampRise = new float[0], GridRampUpX = new float[0], GridRampUpY = new float[0];
        public float GridRampRun = 9f;

        // ----- the height of the ground, the one place that works it out (target B4) -----

        // Not public fields: a film's header and the golden files hold the public ones; these are set by MapFill for a live game.
        float[] plateauHeight = new float[0], plateauRun = new float[0];
        int[] rampPlateau;   // per cell, for a ramp cell on the low ground: the plateau its slope climbs to (-1 none); made on first use

        /// <summary>Each plateau's height and the length of its slopes (foot to top), in metres, in the order of Plateaus. Set once by MapFill.</summary>
        public void SetPlateauHeights(float[] heights, float[] runs) { plateauHeight = heights ?? new float[0]; plateauRun = runs ?? new float[0]; rampPlateau = null; }

        /// <summary>The height of a plateau's top above the low ground, in metres (6 when its map gives none).</summary>
        public float PlateauHeight(int plateau) => plateau >= 0 && plateau < plateauHeight.Length && plateauHeight[plateau] > 0f ? plateauHeight[plateau] : Hollowtide.Game.MapRow.DefaultPlateauHeight;

        /// <summary>
        /// The height of the ground at a map point, in metres above the low ground: 0 on the low ground and off the map, a plateau's height
        /// on its top (a cliff edge is where two cells of different floors meet: the height steps there), and on a ramp the slope, smooth
        /// across cells, 0 at its foot to the plateau's height at the edge. Worked out from what the rules hold per cell (floor, ramp, how
        /// far up, which way is up) and each plateau's height and slope length. Water lies at the height of the ground it is on.
        /// </summary>
        public float HeightAt(float x, float y)
        {
            if (GridCell <= 0f || GridLevel.Length != GridWidth * GridHeight) return 0f;
            int cx = (int)System.Math.Floor((x - GridOriginX) / GridCell), cy = (int)System.Math.Floor((y - GridOriginY) / GridCell);
            if (cx < 0 || cy < 0 || cx >= GridWidth || cy >= GridHeight) return 0f;
            int c = cy * GridWidth + cx;
            if (GridLevel[c] > 0) return Hollowtide.Core.Grid.HeightOf(GridLevel[c], false, 0f, PlateauHeight(GridLevel[c] - 1), 0f);   // a plateau's cells carry its number plus one
            if (GridRamp.Length != GridLevel.Length || !GridRamp[c] || GridRampRise.Length != GridLevel.Length) return 0f;
            if (rampPlateau == null) FindRampPlateaus();
            int p = rampPlateau[c];
            float mx = GridOriginX + (cx + 0.5f) * GridCell, my = GridOriginY + (cy + 0.5f) * GridCell;
            float up = (x - mx) * GridRampUpX[c] + (y - my) * GridRampUpY[c];
            float run = PlateauRun(p);
            // the rules' one height rule (Grid.HeightOf), at this point of the tile: its rise plus how far up the slope the point is past the centre
            return Hollowtide.Core.Grid.HeightOf(0, true, GridRampRise[c] + up / System.Math.Max(0.01f, run), 0f, PlateauHeight(p));
        }

        public static float ShotHeight(float fromHeight, float toHeight, float distance, float arcPerMetre, float arcMax, float t) => Hollowtide.Core.World.ShotHeight(fromHeight, toHeight, distance, arcPerMetre, arcMax, t);   // 23 Nov, rules 112: an enemy arrow's height at t (0 bow, 1 mark) on the flight the rules check (numbers: Tables.ShotFromMetres, ShotAimMetres, ShotArcPerMetre, ShotArcMaxMetres); the drawing flies it on the same

        /// <summary>The highest ground under a square footprint (its centre and half side): what stands there stands on it, no corner buried on a slope or an edge.</summary>
        public float HeightUnder(float x, float y, float half) => HighestUnder(HeightAt, x, y, half);

        /// <summary>How far out of its middle, as a share of the half side, the ground under a footprint is read (HighestUnder): just inside the tile edge, which at a cliff reads the low ground. The plinth drawing reads this, never its own copy.</summary>
        public const float FootReach = 0.95f;

        /// <summary>
        /// 20 Nov: the highest of heightAt at the centre and eight points near the edge of a square footprint (its centre and half side).
        /// HeightUnder asks it with the rules' HeightAt; the screen's ground (Ground.Footprint) with its own, on a map with no rules grid.
        /// </summary>
        public static float HighestUnder(System.Func<float, float, float> heightAt, float x, float y, float half)
        {
            float m = heightAt(x, y);
            if (half <= 0f) return m;
            float r = half * FootReach;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (i != 0 || j != 0) m = System.Math.Max(m, heightAt(x + i * r, y + j * r));
            return m;
        }

        /// <summary>Per low ramp cell, the plateau whose ramp edge is nearest: the one its slope climbs to.</summary>
        void FindRampPlateaus()
        {
            rampPlateau = new int[GridLevel.Length];
            for (int c = 0; c < rampPlateau.Length; c++)
            {
                rampPlateau[c] = -1;
                if (!GridRamp[c] || GridLevel[c] > 0) continue;
                float x = GridOriginX + (c % GridWidth + 0.5f) * GridCell, y = GridOriginY + (c / GridWidth + 0.5f) * GridCell;
                float best = float.MaxValue;
                for (int pi = 0; pi < Plateaus.Count; pi++)
                    foreach (var (ax, ay, bx, by) in Plateaus[pi].ramps)
                    {
                        float dx = bx - ax, dy = by - ay;
                        float t = ((x - ax) * dx + (y - ay) * dy) / System.Math.Max(0.0001f, dx * dx + dy * dy);
                        t = t < 0f ? 0f : t > 1f ? 1f : t;
                        float ex = ax + dx * t - x, ey = ay + dy * t - y;
                        float dist = (float)System.Math.Sqrt(ex * ex + ey * ey);
                        if (dist < best) { best = dist; rampPlateau[c] = pi; }
                    }
            }
        }
        public byte TerrainAt(float x, float y)
        {
            if (GridCell <= 0f) return 0;
            int cx = (int)System.Math.Floor((x - GridOriginX) / GridCell), cy = (int)System.Math.Floor((y - GridOriginY) / GridCell);
            if (cx < 0 || cy < 0 || cx >= GridWidth || cy >= GridHeight) return 0;
            return GridTerrain[cy * GridWidth + cx];
        }
        public readonly List<(string id, float x, float y)> Ruins = new List<(string, float, float)>();
        // Map detail (content a98ba55, 10 Nov), read from the map file (the sim does not keep it), in map metres.
        // Ground zones in the file's order ("high", "floor", "shore", "rift"; a later one wins where they overlap).
        public readonly List<(string zone, List<(float x, float y)> polygon)> GroundZones = new List<(string, List<(float, float)>)>();
        // Cart tracks painted into the ground: the points and the width in metres.
        public readonly List<(List<(float x, float y)> points, float width)> Tracks = new List<(List<(float, float)>, float)>();
        // Detail props: the kinds (prop_<kind> in Art/Models/props) and each item: kind index, where, yaw in degrees, scale.
        public readonly List<string> PropKinds = new List<string>();
        public readonly List<(int kind, float x, float y, float yaw, float scale)> Props = new List<(int, float, float, float, float)>();
        // Where the nodes with "look": "dead" stand (blighted filler trees), drawn as dead trees.
        public readonly List<(float x, float y)> DeadNodes = new List<(float, float)>();
    }

    public sealed class NodeView
    {
        public int SimId;
        public string Id, Kind;
        public string Tree;   // 23 Nov (world: the map's per node "tree" never reached the drawing, keyed by map ids it cannot see): the map's "tree" word, null when none
        public float X, Y, Radius, Purity;
        public int Amount;
    }

    public sealed class WaterView
    {
        public string Id;
        public bool Freezes;
        public readonly List<(float x, float y)> Polygon = new List<(float, float)>();
        // A river's fords: the tile centres where walkers cross (content's "fords", in map metres).
        public readonly List<(float x, float y)> Fords = new List<(float, float)>();
    }
}
