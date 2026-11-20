using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A stamp: built tiles copied as pieces, worked out with no Unity in it so a plain dotnet test can
    // check it against the real sim (make ui-check). Everything counts in tiles from the block's lower
    // left tile. Sides are the sim's: 0 north, 1 east, 2 south, 3 west. A turn is a quarter clockwise, like R.
    public enum BpKind { Building, Fork, Merge, Belt, Wall }   // Fork is the junction now; Merge only in stamps saved before it

    [Serializable]
    public struct BpPiece
    {
        public BpKind kind;
        public string name;      // the building or wall kind
        public int x, y;         // the tile, a big building's lower left tile; a wall: its first tile corner
        public int x2, y2;       // a wall: its second tile corner
        public int rotation;     // a building, 0, 90, 180 or 270
        public int outSide;      // a belt tile: the side its items leave by
        public int size;         // a building: tiles a side (2, 3, 4 on the halved grid); 0 in stamps saved before, read as 1
        public int Side => size > 1 ? size : 1;
        // What it places: a stamp saved before the junction holds forks ("splitter") and merges, both come back as junctions.
        // The junction's kind is the bar's (the catalog sets it when the bar loads); a new stamp's fork already carries it as its name.
        public static string JunctionKind;
        public string Kind => kind == BpKind.Fork || kind == BpKind.Merge ? JunctionKind ?? name : name;
    }

    // One command of a stamp, still in tiles from the block's corner. points holds a belt run, in order.
    public struct BpStep
    {
        public BpPiece piece;
        public List<(int x, int y)> points;
    }

    [Serializable]
    public class Blueprint
    {
        public const int MaxPieces = 200;   // every piece asks the game when the stamp moves

        public string name;
        public int width, height;
        public int turns;        // the quarter turns it was last used at, kept with the stamp
        public List<BpPiece> pieces = new List<BpPiece>();

        // A stamp from pieces in map tiles: cropped to what is built, so a sloppy box is fine.
        public static Blueprint From(string name, List<BpPiece> found)
        {
            var b = new Blueprint { name = name };
            if (found.Count == 0) return b;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            foreach (var p in found)
            {
                bool wall = p.kind == BpKind.Wall;
                x0 = Math.Min(x0, wall ? Math.Min(p.x, p.x2) : p.x); y0 = Math.Min(y0, wall ? Math.Min(p.y, p.y2) : p.y);
                x1 = Math.Max(x1, wall ? Math.Max(p.x, p.x2) : p.x + p.Side); y1 = Math.Max(y1, wall ? Math.Max(p.y, p.y2) : p.y + p.Side);
            }
            b.width = x1 - x0; b.height = y1 - y0;
            foreach (var p in found)
            {
                var q = p;
                q.x -= x0; q.y -= y0;
                if (p.kind == BpKind.Wall) { q.x2 -= x0; q.y2 -= y0; }
                b.pieces.Add(q);
            }
            return b;
        }

        // A quarter turn clockwise: the tile at (x, y) goes to (y, width - 1 - x), a tile corner at
        // (x, y) goes to (y, width - x), and the block's two sides swap. A building n tiles square
        // keeps its lower left tile: (y, width - n - x).
        public Blueprint Turned()
        {
            var t = new Blueprint { name = name, width = height, height = width, turns = (turns + 1) % 4 };
            foreach (var p in pieces)
            {
                var q = p;
                if (p.kind == BpKind.Wall) { q.x = p.y; q.y = width - p.x; q.x2 = p.y2; q.y2 = width - p.x2; }
                else { q.x = p.y; q.y = width - p.Side - p.x; }
                q.rotation = (p.rotation + 90) % 360;
                q.outSide = (p.outSide + 1) % 4;
                t.pieces.Add(q);
            }
            return t;
        }

        // The block's lower left tile when the cursor is on tile (cx, cy): the block's middle on the
        // cursor, by whole tiles, so an even width always leans the same way.
        public (int x, int y) Corner(int cx, int cy) => (cx - width / 2, cy - height / 2);

        static (int x, int y) Step((int x, int y) a, int side) { var d = SideMath.Step(side); return (a.x + d.x, a.y + d.y); }

        // How many of each piece, the first half of the bill: the belt 6, the junction 2.
        public Dictionary<string, int> Counts()
        {
            var counts = new Dictionary<string, int>();
            foreach (var p in pieces) counts[p.Kind] = (counts.TryGetValue(p.Kind, out var n) ? n : 0) + 1;
            return counts;
        }

        // The commands of a stamp in a sane order: buildings, forks and merges, belts, walls. skip holds
        // the indexes of pieces left out (red on the ghost, or already there). Belt tiles join into runs
        // that follow their out sides, so a run is one PlaceBelt and flows the way it was copied; a red
        // tile cuts a run in two. A run reaching a stamped building or fork goes on to its tile, which
        // PlaceBelt does not lay over.
        public List<BpStep> Steps(ISet<int> skip = null)
        {
            var steps = new List<BpStep>();
            bool In(int i) => skip == null || !skip.Contains(i);
            for (int i = 0; i < pieces.Count; i++) if (In(i) && pieces[i].kind == BpKind.Building) steps.Add(new BpStep { piece = pieces[i] });
            for (int i = 0; i < pieces.Count; i++) if (In(i) && (pieces[i].kind == BpKind.Fork || pieces[i].kind == BpKind.Merge)) steps.Add(new BpStep { piece = pieces[i] });
            AddRuns(steps, In);
            for (int i = 0; i < pieces.Count; i++) if (In(i) && pieces[i].kind == BpKind.Wall) steps.Add(new BpStep { piece = pieces[i] });
            return steps;
        }

        void AddRuns(List<BpStep> steps, Func<int, bool> kept)
        {
            var belts = new Dictionary<(int, int), BpPiece>();
            var solid = new HashSet<(int, int)>();
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                if (!kept(i)) continue;
                if (p.kind == BpKind.Belt) belts[(p.x, p.y)] = p;
                else if (p.kind != BpKind.Wall)
                    for (int dx = 0; dx < p.Side; dx++) for (int dy = 0; dy < p.Side; dy++) solid.Add((p.x + dx, p.y + dy));
            }
            var fed = new HashSet<(int, int)>();
            foreach (var kv in belts)
            {
                var next = Step(kv.Key, kv.Value.outSide);
                if (belts.TryGetValue(next, out var n) && n.outSide != (kv.Value.outSide + 2) % 4) fed.Add(next);
            }
            var done = new HashSet<(int, int)>();
            void Run((int, int) start)
            {
                var run = new List<(int x, int y)>();
                var at = start;
                while (belts.ContainsKey(at) && done.Add(at))
                {
                    run.Add(at);
                    at = Step(at, belts[at].outSide);
                }
                if (solid.Contains(at)) run.Add(at);
                else if (run.Count >= 2)
                {
                    // An open last tile turned away from its run: PlaceBelt would point it along the
                    // last leg, so it goes down on its own.
                    var last = run[run.Count - 1]; var before = run[run.Count - 2];
                    if (Step(before, belts[before].outSide) == last && Step(last, belts[before].outSide) != at)
                    {
                        run.RemoveAt(run.Count - 1);
                        AddRun(steps, belts, run);
                        steps.Add(new BpStep { piece = belts[last] });
                        return;
                    }
                }
                AddRun(steps, belts, run);
            }
            foreach (var kv in belts) if (!fed.Contains(kv.Key)) Run(kv.Key);
            foreach (var kv in belts) if (!done.Contains(kv.Key)) Run(kv.Key);   // a loop has no first tile
        }

        static void AddRun(List<BpStep> steps, Dictionary<(int, int), BpPiece> belts, List<(int x, int y)> run)
        {
            var first = belts[(run[0].x, run[0].y)];
            if (run.Count == 1) steps.Add(new BpStep { piece = first });
            else steps.Add(new BpStep { piece = first, points = Corners(run) });
        }

        // Only the ends and the corners, as PlaceBelt wants its legs.
        static List<(int x, int y)> Corners(List<(int x, int y)> run)
        {
            var c = new List<(int x, int y)> { run[0] };
            for (int i = 1; i + 1 < run.Count; i++)
                if ((run[i].x - run[i - 1].x, run[i].y - run[i - 1].y) != (run[i + 1].x - run[i].x, run[i + 1].y - run[i].y)) c.Add(run[i]);
            c.Add(run[run.Count - 1]);
            return c;
        }
    }

    // The bill of a stamp: each piece's price added up in exact amounts (a belt tile is half a wood),
    // pieces the pile cannot cover any more marked, the total rounded up once for the words.
    public class StampBill
    {
        readonly Dictionary<string, float> spent = new Dictionary<string, float>();
        public IEnumerable<KeyValuePair<string, float>> Items => spent;
        public static int Shown(float amount) => (int)Math.Ceiling(amount - 0.0001f);

        // Adds a piece when the pile still covers it; missing names the item that ran out.
        public bool Pay(IEnumerable<KeyValuePair<string, float>> cost, Func<string, int> pile, out string missing)
        {
            // Blocks stand in for stone (WoodPay).
            var total = new Dictionary<string, double>();
            foreach (var kv in spent) total[kv.Key] = kv.Value;
            foreach (var kv in cost) total[kv.Key] = (total.TryGetValue(kv.Key, out var t) ? t : 0) + kv.Value;
            missing = WoodPay.FirstShort(total, pile);
            if (missing != null) return false;
            foreach (var kv in cost) spent[kv.Key] = (spent.TryGetValue(kv.Key, out var v) ? v : 0f) + kv.Value;
            return true;
        }
    }

    // Undo: the last five placements, newest first out. Anything that holds nothing (all of it was
    // refused) is passed over.
    public class UndoPlan<T> where T : class
    {
        public const int Depth = 5;
        readonly List<T> entries = new List<T>();
        public int Count => entries.Count;
        public T Last => entries.Count > 0 ? entries[entries.Count - 1] : null;
        public void Add(T entry) { entries.Add(entry); if (entries.Count > Depth) entries.RemoveAt(0); }
        public T Take(Func<T, bool> holdsSomething)
        {
            while (entries.Count > 0)
            {
                var e = entries[entries.Count - 1];
                entries.RemoveAt(entries.Count - 1);
                if (holdsSomething(e)) return e;
            }
            return null;
        }
    }
}
