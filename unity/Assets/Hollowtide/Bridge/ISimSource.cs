using System;
using System.Collections.Generic;

namespace Hollowtide.Bridge
{
    // What the runner needs from a sim. The stub sim implements it today; a small adapter over the
    // real Hollowtide.Game sim implements it the day shift-sim posts the API. Nothing in World sees it.
    public interface ISimSource
    {
        // Content is every file of content/ as text, keyed by its path inside content/ without the
        // extension, for example "buildings" or "maps/first".
        void Create(IReadOnlyDictionary<string, string> content, string map, ulong seed, Caps caps);

        // Runs one command, returns ok and a short reason ("not_enough_wood"). Called on the sim thread.
        bool Apply(object command, out string reason);

        // Advances 1/20 of a second. Events go into the list (cleared by the runner before each tick).
        void Tick(List<WorldEvent> events);

        // Would this command work now? Only safe between ticks (the web, or a paused desktop run).
        bool Check(object command, out string reason);

        // Copies what the screen needs into the snapshot. Called on the sim thread right after Tick.
        void Fill(RenderSnapshot s);

        // Names for the kind numbers in the snapshot and the events.
        IReadOnlyList<string> ItemNames { get; }
        IReadOnlyList<string> BuildingNames { get; }
        IReadOnlyList<string> EnemyNames { get; }
        // Per enemy kind, like EnemyNames: true for a kind that flies (content's "flies"). Null when unknown.
        IReadOnlyList<bool> EnemyFlying => null;
        IReadOnlyList<string> UnitNames { get; }
        IReadOnlyList<string> ProjectileNames { get; }
        IReadOnlyList<string> WallNames { get; }
        // The name of an event type number, as in the sim's EventType list (for the sound table).
        string EventName(int type);

        // The map as loaded, for the terrain: nodes, water, rifts. Does not change during a run.
        MapView Map { get; }
    }

    // The one door from the UI to the sim. The result comes back later on the main thread, because on
    // desktop the sim runs on its own thread and cannot answer at once.
    public interface ISender
    {
        void Send(object command, Action<bool, string> done = null);
    }

    // The static parts of the map, for drawing the terrain.
    public sealed class MapView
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
