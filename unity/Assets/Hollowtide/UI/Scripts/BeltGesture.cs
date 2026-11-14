using System.Collections.Generic;

namespace Hollowtide.UI
{
    // A drawn belt, from the press to the line the ghost shows and the release sends (14 Nov, Yassine's belt reports). No
    // Unity and nothing outside System here: sim's HisBuilds suite links this file and PathPlan.cs and replays his gestures
    // against a real sim, so the game and the suite run the same code. Points are world metres; the game answers through
    // IBeltAnswers (PlacementTool maps it onto IUiGame, the suite onto the sim).

    public sealed class BeltCheck
    {
        public bool known, ok;
        public string reason;
        public List<((float x, float y) pos, string status)> tiles = new List<((float x, float y) pos, string status)>();
        public List<(float x, float y)> laid;
        public (float x, float y)? at;   // a refusal's one tile when the per tile list names none (the tree, cliff or building met)
        // "bridge" (over water) and "join" (the end tile, onto a belt or a building) lay fine, like "new" and "replace".
        public static bool Refused(string status) => status != null && status != "new" && status != "replace" && status != "bridge" && status != "join";
    }

    // A building's input or output: the belt tile just outside it, its side (0 north, 1 east, 2 south, 3 west), already fed.
    public struct BeltPort { public (float x, float y) tile; public int side; public bool taken; }

    public interface IBeltAnswers
    {
        BeltCheck Check(List<(float x, float y)> points, int pressedOn, int releasedOn);
        bool RouteIn((float x, float y) from, int building, int port, List<(float x, float y)> into, out string why);    // port -1: any free input
        bool RouteOut(int building, (float x, float y) to, int port, List<(float x, float y)> into, out string why);
        bool RouteBelt(int fromBuilding, int toBuilding, int outPort, int inPort, List<(float x, float y)> into, out string why);
        bool RoutePoints((float x, float y) a, (float x, float y) b, List<(float x, float y)> into, out string why);
        List<BeltPort> Inputs(int building);
        List<BeltPort> Outputs(int building);
        bool BeltOn((float x, float y) tile);
        // The building on that tile, 0 for none (the Hearthfire counts).
        int BuildingAt((float x, float y) at);
        // Anything built or blocking within metres of the point: a building, tower, router, belt, wall, tree, rock, cliff or water.
        bool Near((float x, float y) at, float metres);
    }

    public sealed class BeltLine
    {
        public List<(float x, float y)> points = new List<(float x, float y)>();
        public int pressedOn, releasedOn, inPort = -1, outPort = -1;
        public string how, refusal;
    }

    public sealed class BeltGesture
    {
        readonly float tile;
        readonly IBeltAnswers game;
        (float x, float y) origin, pointer;
        int pressedOn, overBuilding;
        PathPlan.Sketch sketch;
        bool leftBuilding;
        (int x, int y) lastInside;

        public BeltGesture(float tile, IBeltAnswers game) { this.tile = tile; this.game = game; }

        (int x, int y) Cell((float x, float y) p) => ((int)System.Math.Round((p.x - origin.x) / tile), (int)System.Math.Round((p.y - origin.y) / tile));
        (float x, float y) Centre((int x, int y) c) => (origin.x + c.x * tile, origin.y + c.y * tile);

        // at: the pressed tile's centre; pressedOn: the building under it, 0 for ground or a belt.
        public void Press((float x, float y) at, int pressedOn)
        {
            origin = at; pointer = at; this.pressedOn = pressedOn; overBuilding = pressedOn;
            sketch = new PathPlan.Sketch(0, 0); leftBuilding = false; lastInside = (0, 0);
        }

        // Every frame of the drag: the tile centre under the pointer and the building on it (0 for none). rested: the pointer
        // has stayed on this tile a quarter of a second. A turn locks after 1 tile when rested or when anything is within 2
        // tiles of the pointer or the last corner (PathPlan.Sketch.Move), after 2 in open ground.
        public const float NearTiles = 2f, RestSeconds = 0.25f;
        public const float StepIntent = 0.85f;   // tiles off the line before a 1 tile step counts near buildings
        public void Move((float x, float y) at, int overBuilding, bool rested = false)
        {
            pointer = at; this.overBuilding = overBuilding;
            var c = Cell(at);
            if (pressedOn != 0)
            {
                // Still on the pressed building: wait. Leaving it: start at its edge with the first tile outside kept.
                bool onIt = overBuilding == pressedOn;
                if (onIt) { leftBuilding = false; lastInside = c; sketch = new PathPlan.Sketch(c.x, c.y); }
                else if (!leftBuilding) { leftBuilding = true; sketch = PathPlan.Sketch.OutOf(lastInside, c); }
            }
            bool precise = rested || game.Near(at, NearTiles * tile) || game.Near(Centre(sketch.LastCorner), NearTiles * tile);
            // Near buildings a 1 tile step needs intent (14 Nov, case 26: a long straight drag beside buildings came out with
            // four 1 tile jogs): the pointer must be most of a tile off the line, not just over the tile edge. A hand drifting
            // half a tile stays on the line; resting on the side tile still locks it.
            if (precise && !rested && sketch.LiveAxis(out int ax, out var from))
            {
                var fc = Centre(from);
                float off = ax == 0 ? (at.y - fc.y) / tile : (at.x - fc.x) / tile;
                int across = ax == 0 ? c.y - from.y : c.x - from.x;
                if (System.Math.Abs(across) == 1 && System.Math.Abs(off) < StepIntent) c = ax == 0 ? (c.x, from.y) : (from.x, c.y);
            }
            sketch.Move(c.x, c.y, precise);
        }

        // A right click while drawing: a corner that going back keeps.
        public void Bend((float x, float y) at) => sketch.Hard(Cell(at).x, Cell(at).y);

        // The tiles of the last Line(), in tile steps from the press (the ghost's crossed tiles, shots).
        public List<(int x, int y)> LastCells { get; private set; } = new List<(int x, int y)>();
        public bool Pressed => sketch != null;

        // The last corner, for the "is anything near" test.
        public (float x, float y) LastCorner => Centre(sketch.LastCorner);

        int ReleasedOn =>overBuilding != pressedOn ? overBuilding : 0;

        // The free input of the building nearest the pointer (Yassine: "by moving my cursor I should see it moving around").
        public int NearestFree(List<BeltPort> ports)
        {
            int best = -1; float bestD = float.MaxValue;
            if (ports == null) return -1;
            for (int i = 0; i < ports.Count; i++)
            {
                if (ports[i].taken) continue;
                float dx = ports[i].tile.x - pointer.x, dy = ports[i].tile.y - pointer.y, d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        public BeltLine Line()
        {
            var line = new BeltLine { pressedOn = pressedOn, releasedOn = ReleasedOn };
            StoppedBefore = null;
            if (line.releasedOn != 0) line.inPort = NearestFree(game.Inputs(line.releasedOn));
            var cells = sketch.Cells();
            LastCells = cells;
            bool reached = line.releasedOn == 0 && game.BeltOn(Centre(Cell(pointer))) && PathPlan.ReachBelt(cells, Cell(pointer));
            if (cells.Count < 2) { line.points.Add(Centre(cells[0])); line.how = "one tile"; return line; }
            // A straight flick from a building onto another: the game's route between them.
            if (PathPlan.IsFlick(cells) && pressedOn != 0 && line.releasedOn != 0)
            {
                if (game.RouteBelt(pressedOn, line.releasedOn, line.outPort, line.inPort, line.points, out string why) && line.points.Count >= 2) { line.how = "a flick from building to building: the game's route"; return line; }
                line.refusal = why;
            }
            else if (line.releasedOn != 0 && IntoPort(cells, line)) return line;
            else if (Follow(cells, line)) { if (line.how != null) return line; line.how = "followed the drag (" + PathPlan.Corners(cells).Count + " points drawn" + (reached ? ", on into the belt under the pointer" : "") + ")"; return line; }
            Route(line);
            return line;
        }

        // Let go on a building (14 Nov, case 5: "select the end where it would enter ... by moving my cursor I should see it
        // moving around"): his path up to the building's edge, then the game's belt into the free input nearest the pointer.
        // Pressed on a building and never out of it: the game's belt between the two, from and to the chosen ports.
        // False: nothing usable (the old ways then try).
        bool IntoPort(List<(int x, int y)> cells, BeltLine line)
        {
            int k = cells.FindIndex(c => game.BuildingAt(Centre(c)) == line.releasedOn);
            var outside = cells.GetRange(0, k < 0 ? cells.Count : k);
            // The tiles still on the pressed building do not count as his path out.
            int own = 0;
            while (pressedOn != 0 && own < outside.Count && game.BuildingAt(Centre(outside[own])) == pressedOn) own++;
            var leg = new List<(float x, float y)>();
            string why;
            if (outside.Count - own < 1)
            {
                if (pressedOn == 0) return false;
                if (!game.RouteBelt(pressedOn, line.releasedOn, line.outPort, line.inPort, leg, out why) || leg.Count < 2) { line.refusal = why; return false; }
                line.points.AddRange(leg);
                Straighten(line.points);
                line.how = "from building to building, into the input nearest the pointer";
                return true;
            }
            var from = Centre(outside[outside.Count - 1]);
            if (!game.RouteIn(from, line.releasedOn, line.inPort, leg, out why) || leg.Count < 2)
            {
                // The game answers a frame or two later (world asks on the sim thread): meanwhile the last good line into
                // this building stands, so a quick release never falls back to a line that links nothing.
                if (why == "unchecked")
                {
                    // Only the same port's last line: an older line into another port would take the wrong entry (14 Nov,
                    // case 5 on the 18:35 build: port 8 W kept while the pointer was on port 12 N).
                    if (lastInto != null && lastIntoBuilding == line.releasedOn && lastIntoPort == line.inPort && line.inPort >= 0)
                    {
                        line.points.AddRange(lastInto);
                        line.how = "his path, then into the input nearest the pointer (last answer)";
                        return true;
                    }
                    // A port is chosen but its route is not answered yet: his path, then one bend to that port's tile, the
                    // side that does not cross the building. The game checks it when it is sent.
                    if (line.inPort >= 0 && Provisional(outside, from, line)) return true;
                }
                line.refusal = why; return false;
            }
            if (D2(leg[leg.Count - 1], from) < D2(leg[0], from)) leg.Reverse();
            foreach (var c in PathPlan.Corners(outside)) line.points.Add(Centre(c));
            line.points.AddRange(leg);
            Straighten(line.points);
            // Never over itself, never over a tile the game refuses: then the other ways.
            var check = game.Check(line.points, pressedOn, line.releasedOn);
            var refused = new HashSet<(int x, int y)>();
            if (check.known && !check.ok && check.tiles != null) foreach (var t in check.tiles) if (BeltCheck.Refused(t.status)) refused.Add(Cell(t.pos));
            if (Revisits(line.points) || Passes(line.points, refused)) { line.points.Clear(); return false; }
            line.how = "his path, then into the input nearest the pointer";
            lastInto = new List<(float x, float y)>(line.points); lastIntoBuilding = line.releasedOn; lastIntoPort = line.inPort;
            return true;
        }
        List<(float x, float y)> lastInto; int lastIntoBuilding, lastIntoPort = -1;

        bool Provisional(List<(int x, int y)> outside, (float x, float y) from, BeltLine line)
        {
            var ports = game.Inputs(line.releasedOn);
            if (line.inPort >= ports.Count) return false;
            var to = ports[line.inPort].tile;
            foreach (var mid in new[] { (to.x, from.y), (from.x, to.y) })
            {
                var pts = new List<(float x, float y)>();
                foreach (var c in PathPlan.Corners(outside)) pts.Add(Centre(c));
                pts.Add(from); pts.Add(mid); pts.Add(to);
                Straighten(pts);
                if (Revisits(pts) || CrossesBuilding(pts, line.releasedOn)) continue;
                line.points.AddRange(pts);
                line.how = "his path, then into the input nearest the pointer (route not answered yet)";
                return true;
            }
            return false;
        }

        // True when the line steps on the building anywhere but its last tile.
        bool CrossesBuilding(List<(float x, float y)> pts, int building)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                int n = (int)System.Math.Round(System.Math.Sqrt(D2(a, b)) / tile);
                for (int s = 1; s <= n; s++)
                {
                    float t = s / (float)n;
                    var q = (a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
                    if (game.BuildingAt(q) == building) return true;
                }
            }
            return false;
        }

        // His path as drawn, or with the refused stretches mended. False: the game's route instead.
        bool Follow(List<(int x, int y)> cells, BeltLine line)
        {
            var drawn = new List<(float x, float y)>();
            foreach (var c in PathPlan.Corners(cells)) drawn.Add(Centre(c));
            var check = game.Check(drawn, pressedOn, line.releasedOn);
            var blocked = new HashSet<(int x, int y)>();
            var blockedWhy = new Dictionary<(int x, int y), string>();
            if (check.known && !check.ok && check.tiles != null)
                foreach (var t in check.tiles) if (BeltCheck.Refused(t.status) && cells.Contains(Cell(t.pos))) { blocked.Add(Cell(t.pos)); blockedWhy[Cell(t.pos)] = t.status; }
            if (blocked.Count == 0 && check.known && !check.ok && check.at.HasValue && cells.Contains(Cell(check.at.Value))) blocked.Add(Cell(check.at.Value));
            bool endOnBuilding = pressedOn != 0 || line.releasedOn != 0;
            if (blocked.Count == 0)
            {
                if (check.known && !check.ok && endOnBuilding) { line.refusal = check.reason; return false; }
                line.points.AddRange(drawn); return true;
            }
            // Released on a building: his path up to the first refused tile, then the game's belt into the chosen input.
            if (line.releasedOn != 0)
            {
                int first = cells.FindIndex(c => blocked.Contains(c));
                if (first >= 1 && !(first == 1 && pressedOn != 0))
                {
                    var good = cells.GetRange(0, first);
                    var from = Centre(good[good.Count - 1]);
                    var leg = new List<(float x, float y)>();
                    if (game.RouteIn(from, line.releasedOn, line.inPort, leg, out string why) && leg.Count >= 2)
                    {
                        if (D2(leg[leg.Count - 1], from) < D2(leg[0], from)) leg.Reverse();
                        foreach (var c in PathPlan.Corners(good)) line.points.Add(Centre(c));
                        line.points.AddRange(leg);
                        Straighten(line.points);
                        if (!Revisits(line.points) && !Passes(line.points, blocked)) return true;
                    }
                    else line.refusal = why;
                }
                line.points.Clear(); return false;
            }
            // Open ground at both ends: each refused stretch rerouted between the good tiles either side of it.
            foreach (var part in PathPlan.Legs(cells, (x, y) => blocked.Contains((x, y))))
            {
                if (!part.reroute) { foreach (var c in PathPlan.Corners(part.cells)) line.points.Add(Centre(c)); continue; }
                var a = Centre(part.cells[0]); var b = Centre(part.cells[1]);
                var leg = new List<(float x, float y)>();
                if (game.RoutePoints(a, b, leg, out string why) && leg.Count >= 2)
                {
                    if (D2(leg[leg.Count - 1], a) < D2(leg[0], a)) leg.Reverse();
                    line.points.AddRange(leg);
                }
                else { line.refusal ??= why; line.points.Add(a); line.points.Add((b.x, a.y)); line.points.Add(b); }
            }
            Straighten(line.points);
            if (Revisits(line.points)) { line.points.Clear(); return false; }
            // A mended line must never lay over a refused tile (14 Nov, case 21: the reroute ran back through the head of his
            // belt and replaced it). Then it stops before the first refused tile of his path, and says why.
            if (Passes(line.points, blocked))
            {
                int first = cells.FindIndex(c => blocked.Contains(c));
                line.points.Clear();
                if (first < 2) { line.refusal = blockedWhy.TryGetValue(cells[System.Math.Max(0, first)], out var w0) ? w0 : check.reason; return false; }
                foreach (var c in PathPlan.Corners(cells.GetRange(0, first))) line.points.Add(Centre(c));
                line.refusal = blockedWhy.TryGetValue(cells[first], out var w) ? w : check.reason;
                line.how = "stopped before a refused tile";
                StoppedBefore = Centre(cells[first]);
            }
            return true;
        }

        // Where the last Line() stopped short of a refused tile on his path, for the ghost's words; null when it did not.
        public (float x, float y)? StoppedBefore { get; private set; }

        // True when the line, tile by tile, steps on any of these tiles.
        bool Passes(List<(float x, float y)> pts, HashSet<(int x, int y)> tiles)
        {
            if (tiles.Count == 0 || pts.Count == 0) return false;
            if (tiles.Contains(Cell(pts[0]))) return true;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                int n = (int)System.Math.Round(System.Math.Sqrt(D2(a, b)) / tile);
                for (int s = 1; s <= n; s++)
                {
                    float t = s / (float)n;
                    if (tiles.Contains(Cell((a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t)))) return true;
                }
            }
            return false;
        }

        // The game's route between the press and the release, into or out of the buildings at either end.
        void Route(BeltLine line)
        {
            line.points.Clear();
            string why; bool ok;
            if (pressedOn != 0 && line.releasedOn != 0) ok = game.RouteBelt(pressedOn, line.releasedOn, line.outPort, line.inPort, line.points, out why);
            else if (line.releasedOn != 0) ok = game.RouteIn(origin, line.releasedOn, line.inPort, line.points, out why);
            else if (pressedOn != 0) ok = game.RouteOut(pressedOn, pointer, line.outPort, line.points, out why);
            else ok = game.RoutePoints(origin, pointer, line.points, out why);
            line.how = "the game's route";
            if (!ok || line.points.Count < 2) { line.refusal ??= why; line.points.Clear(); line.points.Add(origin); line.points.Add((pointer.x, origin.y)); line.points.Add(pointer); line.how = "no route: one bend"; }
            Straighten(line.points);
        }

        static float D2((float x, float y) a, (float x, float y) b) => (a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y);

        // Drops repeated points and the middle of three in a row on one line.
        public static void Straighten(List<(float x, float y)> pts)
        {
            for (int i = pts.Count - 1; i > 0; i--) if (D2(pts[i], pts[i - 1]) < 0.0025f) pts.RemoveAt(i);
            for (int i = pts.Count - 2; i > 0; i--)
            {
                var a = pts[i - 1]; var m = pts[i]; var b = pts[i + 1];
                bool sameX = System.Math.Abs(a.x - m.x) < 0.01f && System.Math.Abs(m.x - b.x) < 0.01f;
                bool sameY = System.Math.Abs(a.y - m.y) < 0.01f && System.Math.Abs(m.y - b.y) < 0.01f;
                float dot = (m.x - a.x) * (b.x - m.x) + (m.y - a.y) * (b.y - m.y);
                if ((sameX || sameY) && dot > 0f) pts.RemoveAt(i);
            }
        }

        // True when the line passes the same tile twice.
        public bool Revisits(List<(float x, float y)> pts)
        {
            if (pts.Count == 0) return false;
            var seen = new HashSet<(int, int)>();
            (int, int) Key((float x, float y) q) => ((int)System.Math.Round(q.x / tile * 2f), (int)System.Math.Round(q.y / tile * 2f));
            seen.Add(Key(pts[0]));
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                int n = (int)System.Math.Round(System.Math.Sqrt(D2(a, b)) / tile);
                for (int s = 1; s <= n; s++)
                {
                    float t = s / (float)n;
                    if (!seen.Add(Key((a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t)))) return true;
                }
            }
            return false;
        }
    }
}
