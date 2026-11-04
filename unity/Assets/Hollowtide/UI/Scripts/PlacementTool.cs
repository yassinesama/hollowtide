using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // What sits under the mouse on the ground, found from the state (no colliders needed).
    public struct Picked
    {
        public enum Kind { None, Building, Belt, Wall, Unit, Node, Hearthfire, Gap }
        public Kind kind;
        public int id;
        public Vector2 pos;
        public float size;
        public UiBuilding building;
        public UiNode node;
        public Vector2 from, to;   // belts and walls

        public static Picked At(UiState s, Vector2 p, UiCatalog catalog, bool withUnits)
        {
            var best = new Picked();
            if (withUnits)
                for (int i = 0; i < s.unitCount; i++)
                    if ((s.units[i].pos - p).sqrMagnitude < 0.8f * 0.8f)
                        return new Picked { kind = Kind.Unit, id = s.units[i].id, pos = s.units[i].pos, size = 1f };
            if ((s.hearthfire.pos - p).sqrMagnitude < 2.2f * 2.2f)
                return new Picked { kind = Kind.Hearthfire, id = s.hearthfire.id, pos = s.hearthfire.pos, size = 4f };
            foreach (var b in s.buildings)
            {
                var row = catalog.Row(b.kind);
                float half = (row != null ? row.size : 2f) / 2f + 0.15f;
                if (Mathf.Abs(p.x - b.pos.x) <= half && Mathf.Abs(p.y - b.pos.y) <= half)
                    return new Picked { kind = Kind.Building, id = b.id, pos = b.pos, size = half * 2f, building = b };
            }
            float bestD = 0.55f;
            foreach (var g in s.beltGaps)
            {
                float d = DistToSegment(p, g.from, g.to);
                if (d < 0.8f) return new Picked { kind = Kind.Gap, from = g.from, to = g.to, pos = (g.from + g.to) / 2f };
            }
            foreach (var w in s.walls)
            {
                float d = DistToSegment(p, w.from, w.to);
                if (d < bestD) { bestD = d; best = new Picked { kind = Kind.Wall, id = w.id, from = w.from, to = w.to, pos = (w.from + w.to) / 2f }; }
            }
            foreach (var b in s.belts)
            {
                float d = DistToSegment(p, b.from, b.to);
                if (d < bestD) { bestD = d; best = new Picked { kind = Kind.Belt, id = b.id, from = b.from, to = b.to, pos = (b.from + b.to) / 2f }; }
            }
            if (best.kind != Kind.None) return best;
            foreach (var n in s.nodes)
                if ((n.pos - p).magnitude <= n.radius)
                    return new Picked { kind = Kind.Node, id = n.id, pos = n.pos, size = n.radius * 2f, node = n };
            return best;
        }

        public static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (a + ab * t - p).magnitude;
        }
    }

    // Turns a bar button and the mouse into commands. A ghost follows the mouse, green when the
    // game says yes and red with the game's reason when it says no. Click places, right click or
    // Escape cancels, R rotates. Belts and walls are drawn by dragging, snapped to straight lines
    // and 90 degree corners. This class never decides what is allowed: it asks game.Check.
    public class PlacementTool
    {
        // The sim's invisible grid: every spot the UI sends sits on whole metres, so a placement
        // never fails on rounding.
        public const float Snap = 1f;
        static readonly Color GreenGhost = new Color(0.35f, 0.95f, 0.35f, 0.45f);
        static readonly Color RedGhost = new Color(1f, 0.2f, 0.15f, 0.5f);
        static readonly Color PlainGhost = new Color(0.95f, 0.95f, 0.85f, 0.4f);
        static readonly Color PendingGhost = new Color(1f, 0.85f, 0.3f, 0.35f);

        // Sent but not answered yet: drawn as a faint yellow shape so the click feels instant.
        // When the answer comes back it disappears; a refusal floats the reason over the spot.
        class Pending { public Vector2 a; public readonly List<Vector2> pts = new List<Vector2>(); public float size, height; public bool line; }
        readonly List<Pending> pending = new List<Pending>();

        readonly UiCatalog catalog;
        readonly Ghost ghost = new Ghost("PlacementGhost");
        public BarRow Row { get; private set; }
        public int Rotation { get; private set; }
        public bool Dragging { get; private set; }
        bool cornerFlip;

        // What the cursor label should say this frame, and in which colour.
        public string CursorText { get; private set; }
        public Color CursorColor { get; private set; }

        // Set when a click went through: the bridge or the HUD can show it.
        public System.Action<UiCommand, UiResult, Vector2> OnApplied;

        public PlacementTool(UiCatalog catalog) { this.catalog = catalog; }

        public bool Active => Row != null;

        public void Pick(BarRow row)
        {
            if (Row == row) { Cancel(); return; }
            Row = row; Dragging = false;
        }

        public void Cancel() { Row = null; Dragging = false; linePending = false; confirmRequested = false; routeFrom = 0; routeAskTo = 0; routed = false; routeNote = null; usingRoad = false; roadReason = null; pressing = false; placedSome = false; CursorText = null; ghost.Begin(); DrawPending(); ghost.End(); }

        // The Rotate button (R with a keyboard): a building turns a quarter, a line swaps its corner.
        public void Rotate()
        {
            if (Row == null) return;
            if (Row.mode == PlaceMode.Belt && !linePending) Rotation = (Rotation + 90) % 360;
            else if (Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall)
            {
                cornerFlip = !cornerFlip;
                if (linePending && !routed && !usingRoad && pts.Count >= 2) { BeltPoints(pts[0], dragFrom.side, pts[pts.Count - 1], dragTo.side, cornerFlip, pts); BuildLineCommands(); }
            }
            else Rotation = (Rotation + 90) % 360;
        }

        // Something was placed with this tool: the Cancel button then reads Done.
        public bool placedSome;

        // Touch screens: nothing is built on the tap itself. A line stays drawn after the finger
        // lifts, a building ghost stays where it was dragged, and the Place button calls Confirm.
        public bool ConfirmMode;
        bool linePending, confirmRequested;
        public void Confirm() => confirmRequested = true;
        // Is there a line or a ghost waiting for Place?
        public bool WaitingForPlace => Row != null && (Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall ? linePending : true);

        // Asks the game at once if it can; known is false when the game cannot say yet.
        static UiResult Ask(IUiGame game, UiCommand cmd, out bool known)
        {
            known = game.TryCheck(cmd, out var r);
            if (known && r.reason == "unchecked") known = false;
            return known ? r : UiResult.Ok;
        }

        void DrawPending()
        {
            foreach (var p in pending)
                if (p.line) { for (int i = 1; i < p.pts.Count; i++) ghost.Bar(p.pts[i - 1], p.pts[i], p.size, p.height, PendingGhost); }
                else ghost.Box(Ghost.Ground(p.a, p.height / 2f), new Vector3(p.size, p.height, p.size), 0, PendingGhost);
        }

        // Sends one command without waiting. The shape stays drawn until the answer arrives.
        void SendNow(IUiGame game, UiCommand cmd, Vector2 at, Pending shape)
        {
            pending.Add(shape);
            game.Send(cmd, r =>
            {
                pending.Remove(shape);
                if (r.ok && !(cmd is Remove)) placedSome = true;
                OnApplied?.Invoke(cmd, r, at);
            });
        }

        // The bridge sets these to Sim.SnapPoint and Sim.SnapBuilding so the ghost lands exactly
        // where the sim will put it. The defaults follow the same rule: belt points on whole
        // metres, a building's lower left corner on whole metres.
        public static System.Func<Vector2, Vector2> SnapPointRule;
        public static System.Func<Vector2, float, Vector2> SnapBuildingRule;

        public static Vector2 SnapPoint(Vector2 p) => SnapPointRule != null ? SnapPointRule(p) : new Vector2(Mathf.Round(p.x / Snap) * Snap, Mathf.Round(p.y / Snap) * Snap);

        public static Vector2 SnapBuilding(Vector2 p, float size)
        {
            if (SnapBuildingRule != null) return SnapBuildingRule(p, size);
            var corner = new Vector2(Mathf.Round(p.x - size / 2f), Mathf.Round(p.y - size / 2f));
            return corner + new Vector2(size / 2f, size / 2f);
        }

        // Start, optional corner, end. The longer side goes first unless R flipped it.
        public static List<Vector2> LinePoints(Vector2 a, Vector2 b, bool flip, List<Vector2> into)
        {
            into.Clear();
            into.Add(a);
            var d = b - a;
            bool straightX = Mathf.Abs(d.y) < Snap * 0.5f, straightY = Mathf.Abs(d.x) < Snap * 0.5f;
            if (straightX) { into.Add(new Vector2(b.x, a.y)); return into; }
            if (straightY) { into.Add(new Vector2(a.x, b.y)); return into; }
            bool xFirst = Mathf.Abs(d.x) >= Mathf.Abs(d.y);
            if (flip) xFirst = !xFirst;
            into.Add(xFirst ? new Vector2(b.x, a.y) : new Vector2(a.x, b.y));
            into.Add(b);
            return into;
        }

        static float Length(List<Vector2> pts)
        {
            float l = 0; for (int i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).magnitude; return l;
        }

        readonly List<Vector2> pts = new List<Vector2>();
        readonly List<UiCommand> cmds = new List<UiCommand>();

        // One frame. ground is where the mouse ray meets the ground, null when it misses.
        public void Update(UiInput input, Vector2? ground, IUiGame game)
        {
            ghost.Begin();
            DrawPending();
            CursorText = null;
            if (Row == null) { ghost.End(); return; }
            if (input.cancel || (input.rightDown && !input.overUi)) { Cancel(); return; }
            if (input.rotate) Rotate();
            if (ground == null) { ghost.End(); return; }
            var p = SnapPoint(ground.Value);
            var state = game.State;

            if (Row.mode == PlaceMode.Dismantle) { DismantleFrame(input, ground.Value, game); ghost.End(); return; }

            bool isLine = Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall;
            if (isLine)
            {
                LineFrame(input, ground.Value, p, game);
                ghost.End();
                return;
            }

            if (Row.mode == PlaceMode.Point || Row.mode == PlaceMode.Splitter) p = SnapBuilding(ground.Value, Row.size);
            UiCommand cmd = PointCommand(p);
            var check = Ask(game, cmd, out bool sure);
            DrawPointGhost(p, !sure ? PlainGhost : check.ok ? GreenGhost : RedGhost);
            // Say which way it faces, so a turn shows even on a building that looks the same all round.
            string facing = Row.mode == PlaceMode.Gate ? "" : ", facing " + Facing(Rotation);
            CursorText = check.ok ? Row.label + facing + (ConfirmMode ? "" : ". R turns it") : catalog.ReasonText(check.reason);
            CursorColor = check.ok ? UiKit.Text : UiKit.Bad;
            bool place = ConfirmMode ? confirmRequested : input.leftDown && !input.overUi;
            confirmRequested = false;
            if (place)
            {
                if (cmd is PlaceWall gw) { var g = new Pending { line = true, size = 0.6f, height = 1.6f }; g.pts.Add(gw.from); g.pts.Add(gw.to); SendNow(game, cmd, p, g); }
                else SendNow(game, cmd, p, new Pending { a = p, size = Row.size, height = Row.height * 0.6f });
            }
            ghost.End();
        }

        // ----- belts and walls -----
        // A drag draws by hand (snapped to straight lines and right angles). With the belt, two taps
        // (a building that gives, then one that takes) ask the game for the shortest route instead.
        // A drawn or proposed line waits for Place on touch; with a mouse a drawn line is built on
        // release, a proposed one with a click on it or Enter.
        bool pressing, drawn;
        Vector2 pressScreen, pressGround;
        int routeFrom;                 // building id picked first, 0 when none
        bool routed;                   // pts hold a route the game proposed
        string routeNote;              // the game's reason when it could not route
        readonly List<UiSocket> sockets = new List<UiSocket>();
        public bool Proposed => routed && linePending;
        int routeAskTo;                // the second building, while the game is still planning the route
        float routeAskSince;

        void LineFrame(UiInput input, Vector2 groundRaw, Vector2 p, IUiGame game)
        {
            var state = game.State;
            if (input.leftDown && !input.overUi) { pressing = true; drawn = false; pressScreen = input.mouse; pressGround = p; pressRaw = groundRaw; }
            // The finger or mouse has to move a little before it counts as drawing.
            if (pressing && !drawn && input.leftHeld && (input.mouse - pressScreen).magnitude > 12f)
            {
                drawn = true; Dragging = true; dragFrom = EndAt(pressRaw, pressGround, game, true); linePending = false; routed = false; routeFrom = 0; routeNote = null;
                trail.Clear(); trail.Add(dragFrom.on ? SnapPoint(dragFrom.side >= 0 ? dragFrom.p + Dir(dragFrom.side) * Snap : dragFrom.p) : dragFrom.p);
            }
            if (pressing && (input.leftUp || !input.leftHeld))
            {
                pressing = false;
                if (!drawn) Tap(groundRaw, game);
                else
                {
                    Dragging = false;
                    dragTo = EndAt(groundRaw, p, game, false);
                    Grow(groundRaw);
                    FillLine(game);
                    if (Length(pts) >= Snap) { if (ConfirmMode) linePending = true; else ApplyAll(game, p); }
                }
            }

            if (Dragging)
            {
                dragTo = EndAt(groundRaw, p, game, false);
                Grow(groundRaw);
                FillLine(game);
                // The socket or fork the end has glued to: a green notch on it.
                if (dragTo.on) { if (dragTo.side >= 0) DrawSocketOn(ghost, dragTo.p - Dir(dragTo.side) * 0.5f, 1f, dragTo.side, true); else ghost.Square(dragTo.p, 0.8f, InColor); }
                if (dragFrom.on && dragFrom.side >= 0) DrawSocketOn(ghost, dragFrom.p - Dir(dragFrom.side) * 0.5f, 1f, dragFrom.side, false);
                ShowLine(game, "");
                RoadWords();
                return;
            }

            // The building picked first: outlined, its free output sockets glowing.
            if (routeAskTo != 0) { AskRoute(game); if (routeAskTo != 0) return; }
            // Hovering a building with the belt: ask for its sockets, the world draws them.
            if (Row.mode == PlaceMode.Belt && !Dragging)
            {
                var over = Picked.At(state, groundRaw, catalog, false);
                if (over.kind == Picked.Kind.Building) game.TrySockets(over.id, sockets);
            }
            if (routeFrom != 0)
            {
                var from = state.buildings.Find(x => x.id == routeFrom);
                if (from == null) routeFrom = 0;
                else
                {
                    var fr = catalog.Row(from.kind);
                    float sz = fr != null ? fr.size : 2f;
                    ghost.Square(from.pos, sz + 0.5f, OutColor);
                    // When the game answers, the world draws the real sockets (it shows them for a moment
                    // after each ask); otherwise the catalog's sides are drawn here.
                    if (game.TrySockets(from.id, sockets)) { }
                    else if (fr != null) foreach (var side in fr.outputs) DrawSocketOn(ghost, from.pos, sz, BarRow.Turned(side, from.rotation), false);
                    CursorText = "Now tap where it should go";
                    CursorColor = UiKit.Text;
                }
            }

            if (linePending)
            {
                if (!routed && !usingRoad) FillLine(game);
                ShowLine(game, routed ? (ConfirmMode ? ". Tap Place" : ". Click it or press Enter") : (ConfirmMode ? ". Tap Place" : ""));
                if (!routed) RoadWords();
                bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                bool clickOnIt = !ConfirmMode && routed && input.leftUp && !drawn && OnLine(groundRaw);
                if (confirmRequested || (!ConfirmMode && (enter || clickOnIt)))
                {
                    confirmRequested = false; linePending = false; routed = false;
                    ApplyAll(game, pts[pts.Count - 1]);
                }
                return;
            }

            if (routeNote != null) { CursorText = routeNote; CursorColor = UiKit.Bad; }
            if (routeFrom == 0 && routeNote == null && Row.mode == PlaceMode.Belt)
            {
                // Before anything: the one piece a click would lay here, green or red.
                var over = Picked.At(state, groundRaw, catalog, false);
                if (over.kind == Picked.Kind.Building || over.kind == Picked.Kind.Hearthfire)
                {
                    CursorText = ConfirmMode ? "Tap this building to start a belt from it, then the one it goes to" : "Click this building to start a belt from it, then click the one it goes to";
                    CursorColor = UiKit.Text;
                    return;
                }
                PiecePoints(SnapPoint(groundRaw), game, pts);
                BuildLineCommands();
                ShowLine(game, "");
                if (CursorColor != UiKit.Bad) CursorText = (ConfirmMode ? "Tap: one belt piece. Drag: draw a run" : "Click: one belt piece (R turns it). Drag: draw a run") + ". " + CursorText;
                return;
            }
            if (routeFrom == 0 && routeNote == null)
            {
                // Before anything: a small square where a hand drawn line would start.
                ghost.Box(Ghost.Ground(p, 0.15f), new Vector3(Row.size + 0.2f, 0.3f, Row.size + 0.2f), 0, GreenGhost);
                CursorText = Row.mode == PlaceMode.Belt
                    ? (ConfirmMode ? "Tap a building with an orange side to start, then one with a green side. Or drag to draw"
                                   : "Click a building with an orange side to start, then one with a green side. Or drag to draw")
                    : (ConfirmMode ? "Drag a finger to draw a " : "Click and drag to draw a ") + Row.label.ToLower();
                CursorColor = UiKit.Text;
            }
        }

        readonly List<UiSocket> near = new List<UiSocket>();

        // Where a line end should land near buildings. A wall end within 1 m of a building hugs its
        // edge. A belt start within 1.5 m of a free orange (output) socket starts just outside it, a
        // belt end within 1.5 m of a free green (input) socket ends just outside it.
        Vector2 SnapEnd(Vector2 p, IUiGame game, bool isStart)
        {
            var s = game.State;
            if (Row.mode == PlaceMode.Wall)
            {
                foreach (var b in s.buildings)
                {
                    if (b.kind == "splitter") continue;
                    var row = catalog.Row(b.kind); float half = (row != null ? row.size : 2f) / 2f;
                    var d = p - b.pos;
                    if (Mathf.Abs(d.x) > half + 1f || Mathf.Abs(d.y) > half + 1f) continue;
                    // Push out to the nearest side, one whole metre clear of the building.
                    float hug = Mathf.Ceil(half + 0.5f);   // half a metre or more of room, on whole metres
                    var q = p;
                    if (Mathf.Abs(d.x) >= Mathf.Abs(d.y)) q.x = b.pos.x + (d.x < 0 ? -hug : hug);
                    else q.y = b.pos.y + (d.y < 0 ? -hug : hug);
                    return SnapPoint(q);
                }
                return p;
            }
            return p;
        }

        // One end of a hand drawn line. on: it glued to a socket (side is the side's angle, the
        // last piece runs straight into it) or to a fork (side -1); id is that building.
        struct End { public Vector2 p; public int id; public int side; public bool on; }
        End dragFrom, dragTo;
        Vector2 pressRaw;
        readonly List<End> cands = new List<End>();
        readonly List<Vector2> roadBuf = new List<Vector2>();
        bool usingRoad;          // pts hold the road the game found round something in the way
        string roadReason;       // why the game found no road, when the hand line is refused

        End EndAt(Vector2 raw, Vector2 snapped, IUiGame game, bool isStart)
        {
            var plain = new End { p = SnapEnd(snapped, game, isStart), side = -1 };
            return Row.mode == PlaceMode.Belt ? BeltEnd(raw, plain, game, isStart) : plain;
        }

        // A belt end glues to the free socket (or fork) nearest the cursor: the end is the socket
        // itself, on the building's edge, so the belt always touches it. Each candidate reaches
        // 1.5 m, and only half way to the nearest one on another building, so two forks side by
        // side are both reachable.
        End BeltEnd(Vector2 raw, End plain, IUiGame game, bool isStart)
        {
            var s = game.State;
            cands.Clear();
            foreach (var b in s.buildings)
            {
                if ((b.pos - raw).sqrMagnitude > 36f) continue;
                if (b.kind == "splitter") { cands.Add(new End { p = b.pos, id = b.id, side = -1, on = true }); continue; }
                SocketsInto(b.id, b.pos, catalog.Row(b.kind), b.rotation, game, isStart);
            }
            if (s.hearthfire != null && s.hearthfire.id != 0 && (s.hearthfire.pos - raw).sqrMagnitude <= 36f)
                SocketsInto(s.hearthfire.id, s.hearthfire.pos, null, 0, game, isStart);
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < cands.Count; i++) { float d = (cands[i].p - raw).magnitude; if (d < bd) { bd = d; best = i; } }
            if (best < 0) return plain;
            float reach = 1.5f;
            for (int j = 0; j < cands.Count; j++)
            {
                // Only a neighbour on another building or fork narrows the reach; one building's own
                // sides are told apart by the nearest one alone.
                if (j == best || cands[j].id == cands[best].id) continue;
                float gap = (cands[j].p - cands[best].p).magnitude;
                if (gap > 0.01f) reach = Mathf.Min(reach, gap / 2f);
            }
            return bd <= reach ? cands[best] : plain;
        }

        void SocketsInto(int id, Vector2 pos, BarRow row, int rotation, IUiGame game, bool isStart)
        {
            if (game.TrySockets(id, near))
            {
                foreach (var so in near) if (so.input != isStart && so.free) cands.Add(new End { p = so.pos, id = id, side = so.side, on = true });
                return;
            }
            if (row == null) return;
            // Before the game answers: the catalog's sides.
            float half = row.size / 2f;
            foreach (var side in isStart ? row.outputs : row.inputs)
            {
                int a = BarRow.Turned(side, rotation);
                cands.Add(new End { p = pos + Dir(a) * half, id = id, side = a, on = true });
            }
        }

        // ----- belts piece by piece -----
        // A drag leaves a trail of whole metre points, one step at a time along north, south, east
        // or west (a diagonal move becomes two steps); going back over the last step takes it off.
        // So an S, a U turn or a road round a tower comes out the way the finger drew it.
        // trail: where the cursor went during the drag (unsnapped, a sample every quarter metre),
        // the first sample being where the belt starts.
        readonly List<Vector2> trail = new List<Vector2>();

        void Grow(Vector2 raw)
        {
            if (Row.mode != PlaceMode.Belt || trail.Count == 0) return;
            if ((trail[trail.Count - 1] - raw).sqrMagnitude > 0.0625f) trail.Add(raw);
        }

        // What the drag meant, as straight legs on whole metres. A part of the drag that runs
        // roughly straight (within 1 m of the line between its ends) is one L: a diagonal swipe means
        // "go there", not a staircase. A part that strays further is an L if it hugs one (an
        // obstacle gone round), else it is split at the point that strays most and each half is read
        // again. So an S, a U turn and a road round a tower keep their turns.
        const float FitTolerance = 1f;
        readonly List<Vector2> fitOut = new List<Vector2>();

        void Fit(List<Vector2> r, int i, int j, int depth, bool? firstAcrossHint)
        {
            var a = SnapPoint(r[i]); var b = SnapPoint(r[j]);
            Vector2 c1 = new Vector2(b.x, a.y), c2 = new Vector2(a.x, b.y);   // c1: east or west first
            float straight = 0f, e1 = 0f, e2 = 0f; int far = i;
            for (int k = i + 1; k < j; k++)
            {
                float ds = Picked.DistToSegment(r[k], a, b);
                if (ds > straight) { straight = ds; far = k; }
                e1 = Mathf.Max(e1, Mathf.Min(Picked.DistToSegment(r[k], a, c1), Picked.DistToSegment(r[k], c1, b)));
                e2 = Mathf.Max(e2, Mathf.Min(Picked.DistToSegment(r[k], a, c2), Picked.DistToSegment(r[k], c2, b)));
            }
            bool done = straight <= FitTolerance || Mathf.Min(e1, e2) <= FitTolerance || j - i < 3 || depth > 12;
            if (done)
            {
                bool across;
                if (Mathf.Min(e1, e2) <= FitTolerance && Mathf.Abs(e1 - e2) > 0.3f) across = e1 < e2;
                else if (firstAcrossHint.HasValue) across = firstAcrossHint.Value;
                else across = Mathf.Abs(b.x - a.x) >= Mathf.Abs(b.y - a.y);
                if (fitOut.Count == 0) fitOut.Add(a);
                fitOut.Add(across ? c1 : c2);
                fitOut.Add(b);
                return;
            }
            Fit(r, i, far, depth + 1, firstAcrossHint);
            Fit(r, far, j, depth + 1, null);
        }

        // The trail as the belt's points: the glued socket at each end, every leg straight (a
        // half metre step to a socket gets its own corner), and only the corners kept.
        void TrailPoints(List<Vector2> into)
        {
            // The samples, the last one moved to the cell just outside a glued socket (the cursor may
            // be inside the building), read as legs, then the sockets themselves at both ends.
            samples.Clear(); samples.AddRange(trail);
            if (dragTo.on)
            {
                var outside = SnapPoint(dragTo.side >= 0 ? dragTo.p + Dir(dragTo.side) * Snap : dragTo.p);
                int cut = samples.Count - 1; float bd = float.MaxValue;
                for (int i = 0; i < samples.Count; i++) { float d = (samples[i] - outside).sqrMagnitude; if (d <= bd) { bd = d; cut = i; } }
                if (cut + 1 < samples.Count) samples.RemoveRange(cut + 1, samples.Count - cut - 1);
                samples.Add(outside);
            }
            if (samples.Count < 2) samples.Add(samples[0]);
            fitOut.Clear();
            bool? hint = dragFrom.on && dragFrom.side >= 0 ? Across(dragFrom.side) : (bool?)null;
            if (dragTo.on && dragTo.side >= 0 && hint == null) hint = !Across(dragTo.side);
            Fit(samples, 0, samples.Count - 1, 0, hint);
            raw.Clear();
            if (dragFrom.on) raw.Add(dragFrom.p);
            raw.AddRange(fitOut);
            if (dragTo.on) raw.Add(dragTo.p);
            into.Clear();
            for (int i = 0; i < raw.Count; i++)
            {
                var b = raw[i];
                if (into.Count > 0)
                {
                    var a = into[into.Count - 1];
                    if (Mathf.Abs(a.x - b.x) > 0.01f && Mathf.Abs(a.y - b.y) > 0.01f)
                    {
                        bool firstAcross = i == raw.Count - 1 && dragTo.on && dragTo.side >= 0 ? !Across(dragTo.side)
                            : i == 1 && dragFrom.on && dragFrom.side >= 0 ? Across(dragFrom.side) : true;
                        into.Add(firstAcross ? new Vector2(b.x, a.y) : new Vector2(a.x, b.y));
                    }
                }
                into.Add(b);
            }
            Straighten(into);
        }

        readonly List<Vector2> raw = new List<Vector2>(), samples = new List<Vector2>();

        // Drops repeated points and the middle of three in a row on one line.
        public static void Straighten(List<Vector2> pts)
        {
            for (int i = pts.Count - 1; i > 0; i--) if ((pts[i] - pts[i - 1]).sqrMagnitude < 0.0025f) pts.RemoveAt(i);
            for (int i = pts.Count - 2; i > 0; i--)
            {
                var a = pts[i - 1]; var m = pts[i]; var b = pts[i + 1];
                bool sameX = Mathf.Abs(a.x - m.x) < 0.01f && Mathf.Abs(m.x - b.x) < 0.01f, sameY = Mathf.Abs(a.y - m.y) < 0.01f && Mathf.Abs(m.y - b.y) < 0.01f;
                if ((sameX || sameY) && Vector2.Dot(m - a, b - m) > 0f) pts.RemoveAt(i);
            }
        }

        // One click, one piece, one metre long. Against an open belt end it carries on from that end
        // towards the click (straight on or a quarter turn); against a belt's open start it feeds into
        // it; next to a free output it starts there. Otherwise it points the way R turned it. A piece
        // that ends next to a free input or a fork also reaches into it.
        void PiecePoints(Vector2 q, IUiGame game, List<Vector2> into)
        {
            var s = game.State;
            into.Clear();
            Vector2 a = q, b = q + Facing2(Rotation);
            bool found = false;
            foreach (var bl in s.belts)
            {
                if (!bl.deadEnd || !OneStep(bl.to, q)) continue;
                a = bl.to; b = q; found = true; break;
            }
            if (!found)
                foreach (var bl in s.belts)
                {
                    if (!OneStep(bl.from, q) || s.belts.Exists(o => (o.to - bl.from).sqrMagnitude < 0.01f)) continue;
                    a = q; b = bl.from; found = true; break;
                }
            if (!found)
            {
                var start = BeltEnd(q, new End { p = q, side = -1 }, game, true);
                if (start.on && start.side >= 0 && (SnapPoint(start.p + Dir(start.side) * Snap) - q).sqrMagnitude < 0.01f) { into.Add(start.p); a = q; b = q + Dir(start.side); found = true; }
            }
            into.Add(a); into.Add(b);
            var end = BeltEnd(b, new End { p = b, side = -1 }, game, false);
            if (end.on && (end.side < 0 || (SnapPoint(end.p + Dir(end.side) * Snap) - b).sqrMagnitude < 0.01f)) into.Add(end.p);
            Straighten(into);
        }

        static bool OneStep(Vector2 a, Vector2 b) { var d = b - a; return Mathf.Abs(d.magnitude - Snap) < 0.05f && (Mathf.Abs(d.x) < 0.05f || Mathf.Abs(d.y) < 0.05f); }

        // Rotation 0 faces north and turns clockwise: 90 is east.
        static Vector2 Facing2(int rotation) => new Vector2(Mathf.Round(Mathf.Sin(rotation * Mathf.Deg2Rad)), Mathf.Round(Mathf.Cos(rotation * Mathf.Deg2Rad))) * Snap;

        // For the -uishot log: the line's points, which ends glued to what, and whether it is the game's road.
        public string LineInfo
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (var q in pts) sb.Append('(').Append(q.x.ToString("0.##")).Append(',').Append(q.y.ToString("0.##")).Append(") ");
                sb.Append("start glued ").Append(dragFrom.on ? dragFrom.id + " side " + dragFrom.side : "no");
                sb.Append(", end glued ").Append(dragTo.on ? dragTo.id + " side " + dragTo.side : "no");
                sb.Append(usingRoad ? ", the game's road" : ", hand drawn").Append(roadReason != null ? ", no road: " + roadReason : "");
                return sb.ToString();
            }
        }

        static bool Across(int side) => side == 0 || side == 180;   // east or west: the piece runs left to right

        // Start, corners, end. A glued end makes its piece run straight into the socket's side;
        // two ends on facing kinds of side need two corners. Without sockets, LinePoints.
        public static List<Vector2> BeltPoints(Vector2 a, int sa, Vector2 b, int sb, bool flip, List<Vector2> into)
        {
            if (sa < 0 && sb < 0) return LinePoints(a, b, flip, into);
            into.Clear();
            into.Add(a);
            var d = b - a;
            if (Mathf.Abs(d.x) > 0.05f && Mathf.Abs(d.y) > 0.05f)
            {
                if (sa >= 0 && sb >= 0 && Across(sa) == Across(sb))
                {
                    if (Across(sa)) { float m = Mathf.Round((a.x + b.x) / 2f); into.Add(new Vector2(m, a.y)); into.Add(new Vector2(m, b.y)); }
                    else { float m = Mathf.Round((a.y + b.y) / 2f); into.Add(new Vector2(a.x, m)); into.Add(new Vector2(b.x, m)); }
                }
                else
                {
                    bool firstAcross = sa >= 0 ? Across(sa) : !Across(sb);
                    into.Add(firstAcross ? new Vector2(b.x, a.y) : new Vector2(a.x, b.y));
                }
            }
            into.Add(b);
            for (int i = into.Count - 1; i > 0; i--) if ((into[i] - into[i - 1]).sqrMagnitude < 0.0025f) into.RemoveAt(i);
            return into;
        }

        // The hand line from the two ends. When the game refuses it and both ends are glued to
        // buildings, the game is asked for a road round whatever is in the way, and that road
        // (any number of bends) is drawn instead.
        void FillLine(IUiGame game)
        {
            if (Row.mode == PlaceMode.Belt && trail.Count > 0) TrailPoints(pts);
            else BeltPoints(dragFrom.p, dragFrom.side, dragTo.p, dragTo.side, cornerFlip, pts);
            BuildLineCommands();
            usingRoad = false; roadReason = null;
            if (Row.mode != PlaceMode.Belt || dragFrom.id == 0 || dragTo.id == 0 || dragFrom.id == dragTo.id || cmds.Count == 0) return;
            var r = Ask(game, cmds[0], out bool known);
            if (!known || r.ok) return;
            if (game.TryRouteBelt(dragFrom.id, dragTo.id, roadBuf, out roadReason) && roadBuf.Count >= 2)
            {
                pts.Clear(); pts.AddRange(roadBuf); BuildLineCommands(); usingRoad = true; roadReason = null;
            }
        }

        // When the game found no road either, its reason replaces the hand line's.
        void RoadWords()
        {
            if (usingRoad || roadReason == null || roadReason == "unchecked") return;
            CursorText = roadReason == "no_route" ? "No way through, even round the obstacles" : catalog.ReasonText(roadReason);
            CursorColor = UiKit.Bad;
        }

        bool OnLine(Vector2 g)
        {
            for (int i = 1; i < pts.Count; i++) if (Picked.DistToSegment(g, pts[i - 1], pts[i]) < 1f) return true;
            return false;
        }

        static readonly Color GateGhost = new Color(0.3f, 0.75f, 1f, 0.6f);
        static readonly Color SkipGhost = new Color(1f, 1f, 1f, 0.35f);

        // A wall line, piece by piece as the game plans it: green where wall goes, blue for a gate
        // (where it crosses a belt), dotted white where it goes round a building, red only for the
        // piece that stops the line. One red piece means nothing is laid; the hint says why.
        bool ShowWallPlan(IUiGame game, string tail)
        {
            bool any = false, blocked = false; string firstReason = null;
            var total = new Dictionary<string, int>();
            foreach (var c in cmds)
            {
                if (!game.TryCheck(c, out var r) || r.plan == null || r.plan.Count == 0) return false;
                any = true;
                foreach (var w in r.plan)
                {
                    if (w.status == "skipped")
                    {
                        var d = w.to - w.from; float len = d.magnitude; int n = Mathf.Max(1, Mathf.FloorToInt(len / 0.5f));
                        for (int i = 0; i < n; i += 2) ghost.Bar(w.from + d * (i / (float)n), w.from + d * (Mathf.Min(i + 1, n) / (float)n), 0.25f, 0.08f, SkipGhost);
                    }
                    else if (w.status == "blocked") { blocked = true; firstReason ??= w.reason; ghost.Bar(w.from, w.to, Row.size, 1.3f, RedGhost); }
                    else ghost.Bar(w.from, w.to, w.gate ? 0.9f : Row.size, w.gate ? 1.6f : 1.2f, w.gate ? GateGhost : GreenGhost);
                }
                if (r.cost != null) foreach (var kv in r.cost) total[kv.Key] = (total.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value;
                if (!r.ok && firstReason == null) firstReason = r.reason;
            }
            if (!any) return false;
            // Both legs of an L must be paid together, or nothing is built (no half walls).
            if (!blocked && firstReason == null)
                foreach (var kv in total)
                    if (game.State.Pile(kv.Key) < kv.Value)
                    {
                        CursorText = "Not enough " + catalog.ItemName(kv.Key) + " for the whole wall: you have " + game.State.Pile(kv.Key) + ", need " + kv.Value;
                        CursorColor = UiKit.Bad;
                        return true;
                    }
            if (blocked || firstReason != null)
            {
                CursorText = "Nothing is laid: " + BlockText(firstReason) + " (the red piece)";
                CursorColor = UiKit.Bad;
                return true;
            }
            var sb = new System.Text.StringBuilder();
            sb.Append(Mathf.RoundToInt(Length(pts))).Append(" m");
            foreach (var kv in total) sb.Append(", ").Append(kv.Value).Append(' ').Append(catalog.ItemName(kv.Key));
            CursorText = sb + tail;
            CursorColor = UiKit.Text;
            return true;
        }

        string BlockText(string reason) => reason != null && reason.StartsWith("not_enough_") ? "not enough " + catalog.ItemName(reason.Substring(11)) + " for the whole wall"
            : reason == "out_of_fog" ? "you cannot see that part yet"
            : reason == "bad_shape" ? "walls run north, south, east or west only"
            : reason == "blocked" || reason == null ? "something is already there, like water or another wall"
            : catalog.ReasonText(reason).ToLower();

        void ShowLine(IUiGame game, string tail)
        {
            if (Row.mode == PlaceMode.Wall && ShowWallPlan(game, tail)) return;
            var res = CheckAll(game, out bool known);
            var col = !known ? PlainGhost : res.ok ? GreenGhost : RedGhost;
            float h = Row.mode == PlaceMode.Wall ? 1.2f : 0.25f;
            for (int i = 1; i < pts.Count; i++) ghost.Bar(pts[i - 1], pts[i], Row.size, h, col);
            CursorText = res.ok ? LineCostText(Length(pts)) + tail : catalog.ReasonText(res.reason);
            CursorColor = res.ok ? UiKit.Text : UiKit.Bad;
        }

        // A tap with the belt: first a building that gives, then one that takes.
        void Tap(Vector2 g, IUiGame game)
        {
            if (Row.mode != PlaceMode.Belt) return;
            var s = game.State;
            var hit = Picked.At(s, g, catalog, false);
            routeNote = null;
            if (hit.kind != Picked.Kind.Building && hit.kind != Picked.Kind.Hearthfire)
            {
                bool wasRouting = routeFrom != 0;
                routeFrom = 0; linePending = false; routed = false;
                if (wasRouting) return;
                // One belt piece where the click is, joined to the belt end it touches.
                PiecePoints(SnapPoint(g), game, pts);
                BuildLineCommands();
                dragFrom = new End { p = pts[0], side = -1 }; dragTo = new End { p = pts[pts.Count - 1], side = -1 }; usingRoad = false; roadReason = null;
                if (ConfirmMode) linePending = true; else ApplyAll(game, pts[pts.Count - 1]);
                return;
            }
            string Name(Picked h) => h.kind == Picked.Kind.Hearthfire ? "Hearthfire" : (catalog.Row(h.building.kind)?.label ?? h.building.kind);
            if (routeFrom == 0 || linePending)
            {
                var row = hit.kind == Picked.Kind.Building ? catalog.Row(hit.building.kind) : null;
                bool gives = row != null && row.Gives;
                if (game.TrySockets(hit.id, sockets)) { gives = false; foreach (var so in sockets) if (!so.input) gives = true; }
                if (!gives) { routeNote = "The " + Name(hit).ToLower() + " gives nothing out. Tap one that does"; return; }
                routeFrom = hit.id; linePending = false; routed = false;
                return;
            }
            if (hit.id == routeFrom) { routeFrom = 0; return; }
            routeAskTo = hit.id; routeAskSince = Time.unscaledTime;
            AskRoute(game);
        }

        // The game answers a route a frame or two later ("unchecked" until then): keep asking for
        // up to two seconds, then say why it failed in words.
        void AskRoute(IUiGame game)
        {
            var s = game.State;
            var fromB = s.buildings.Find(x => x.id == routeFrom);
            string fromName = fromB != null ? (catalog.Row(fromB.kind)?.label ?? fromB.kind) : "building";
            var toB = s.buildings.Find(x => x.id == routeAskTo);
            string toName = routeAskTo == s.hearthfire.id ? "Hearthfire" : toB != null ? (catalog.Row(toB.kind)?.label ?? toB.kind) : "building";
            if (game.TryRouteBelt(routeFrom, routeAskTo, pts, out string reason) && pts.Count >= 2)
            {
                BuildLineCommands();
                routed = true; linePending = true; routeFrom = 0; routeAskTo = 0;
                return;
            }
            if (reason == "unchecked" && Time.unscaledTime - routeAskSince < 2f) { CursorText = "Planning the belt..."; CursorColor = UiKit.Text; return; }
            routeAskTo = 0;
            routeNote = reason == "no_input" ? "No free input on the " + toName.ToLower()
                : reason == "no_output" ? "No free output on the " + fromName.ToLower()
                : reason == "no_route" ? "No way through from the " + fromName.ToLower() + " to the " + toName.ToLower()
                : reason == "unchecked" ? "The game cannot plan a belt here yet. Draw it by hand"
                : catalog.ReasonText(reason);
            routeFrom = 0;
        }

        string LineCostText(float len)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(Mathf.RoundToInt(len)).Append(" m");
            foreach (var kv in Row.cost) sb.Append(", ").Append(Row.LineCost(kv.Key, len)).Append(' ').Append(catalog.ItemName(kv.Key));
            return sb.ToString();
        }

        UiCommand PointCommand(Vector2 p)
        {
            switch (Row.mode)
            {
                case PlaceMode.Splitter: return new PlaceSplitter { pos = p, rotation = Rotation };
                case PlaceMode.Gate:
                    var dir = Dir(Rotation + 90) * (Row.size / 2f);
                    return new PlaceWall { from = p - dir, to = p + dir, kind = Row.kind };
                default: return new PlaceBuilding { kind = Row.kind, pos = p, rotation = Rotation };
            }
        }

        void BuildLineCommands()
        {
            cmds.Clear();
            if (Row.mode == PlaceMode.Belt)
            {
                var belt = new PlaceBelt();
                belt.points.AddRange(pts);
                cmds.Add(belt);
            }
            else
            {
                // One command for the whole line, corners included: the game plans, pays and lays it
                // as one, so an L is never half built.
                var wall = new PlaceWall { kind = Row.kind };
                for (int i = 0; i < pts.Count; i++)
                    if (i == 0 || (pts[i] - pts[i - 1]).sqrMagnitude > 0.01f) wall.points.Add(pts[i]);
                if (wall.points.Count >= 2) { wall.from = wall.points[0]; wall.to = wall.points[wall.points.Count - 1]; cmds.Add(wall); }
            }
        }

        UiResult CheckAll(IUiGame game, out bool known)
        {
            known = true;
            if (cmds.Count == 0) return UiResult.No("too_short");
            foreach (var c in cmds)
            {
                var r = Ask(game, c, out bool k);
                if (!k) known = false;
                if (!r.ok) return r;
            }
            return UiResult.Ok;
        }

        // Each command goes out at once. A wall with a corner is two commands; if the game refuses
        // one, the other may still stand, and the refusal floats over the spot.
        void ApplyAll(IUiGame game, Vector2 at)
        {

            float h = Row.mode == PlaceMode.Wall ? 1.2f : 0.25f;
            foreach (var c in cmds)
            {
                var shape = new Pending { line = true, size = Row.size, height = h };
                if (c is PlaceBelt b) shape.pts.AddRange(b.points);
                else if (c is PlaceWall w) { if (w.points.Count >= 2) shape.pts.AddRange(w.points); else { shape.pts.Add(w.from); shape.pts.Add(w.to); } }
                SendNow(game, c, at, shape);
            }
        }

        // Rotation 0 faces north and turns clockwise, as in the sim.
        public static string Facing(int rotation) => ((rotation % 360) + 360) % 360 == 90 ? "east" : rotation % 360 == 180 ? "south" : rotation % 360 == 270 ? "west" : "north";

        static Vector2 Dir(int deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        void DrawPointGhost(Vector2 p, Color col)
        {
            float s = Row.size;
            if (Row.mode == PlaceMode.Gate)
            {
                var d = Dir(Rotation + 90) * (s / 2f);
                ghost.Bar(p - d, p + d, 0.6f, 1.6f, col);
                return;
            }
            // Unity's positive turn is clockwise from above, the same as the sim's rotation.
            ghost.Box(Ghost.Ground(p, 0.05f), new Vector3(s, 0.1f, s), Rotation, col);
            // Towers are drawn at 70 percent in the world, so their ghost body matches.
            float k = Row.isTower ? 0.7f : 1f;
            ghost.Box(Ghost.Ground(p, Row.height * 0.3f * k), new Vector3(s * 0.75f * k, Row.height * 0.6f * k, s * 0.75f * k), Rotation, col);
            // Sockets: a green notch with an arrow going in where items enter, an orange notch with an
            // arrow going out where they leave, turned with the building. Without sides, a white
            // arrow shows which way it faces.
            foreach (var side in Row.inputs) DrawSocket(p, s, RowSide(side), true);
            foreach (var side in Row.outputs) DrawSocket(p, s, RowSide(side), false);
            if (Row.inputs.Count == 0 && Row.outputs.Count == 0)
            {
                var f = Dir(Rotation);
                ghost.Bar(p + f * (s * 0.5f), p + f * (s * 0.5f + 0.8f), 0.25f, 0.12f, new Color(1f, 1f, 1f, 0.8f));
            }
        }

        public static readonly Color InColor = new Color(0.3f, 1f, 0.35f, 0.95f), OutColor = new Color(1f, 0.6f, 0.15f, 0.95f);

        int RowSide(string side) => BarRow.Turned(side, Rotation);

        // One socket at the middle of a side: a notch on the edge and an arrow (in or out).
        public void DrawSocket(Vector2 centre, float size, int angle, bool input) => DrawSocketOn(ghost, centre, size, angle, input);

        public static void DrawSocketOn(Ghost g, Vector2 centre, float size, int angle, bool input)
        {
            var d = Dir(angle);
            var edge = centre + d * (size / 2f);
            var col = input ? InColor : OutColor;
            g.Box(Ghost.Ground(edge, 0.3f), new Vector3(0.7f, 0.6f, 0.7f), -angle, col);
            // The shaft from outside towards the edge (in) or from the edge outward (out), with a head.
            var far = edge + d * 1.6f;
            g.Bar(edge, far, 0.26f, 0.14f, col);
            var tip = input ? edge + d * 0.15f : far;
            var back = input ? d * 0.6f : -d * 0.6f;
            var side = new Vector2(-d.y, d.x) * 0.45f;
            g.Bar(tip, tip + back + side, 0.22f, 0.14f, col);
            g.Bar(tip, tip + back - side, 0.22f, 0.14f, col);
        }

        // Take down. On a belt piece it offers this piece or the whole run: every piece joined to it
        // end to end (a run stops at a building, a splitter or an open end). With a mouse, a click
        // takes the piece and Shift click the run; on touch, Place takes the piece and Whole run the run.
        readonly List<UiBelt> run = new List<UiBelt>();
        bool runRequested;
        public bool TargetIsBelt { get; private set; }
        public int RunCount => run.Count;
        public void ConfirmRun() { runRequested = true; confirmRequested = true; }

        void FindRun(UiState s, UiBelt start)
        {
            run.Clear();
            run.Add(start);
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var b in s.belts)
                {
                    if (run.Contains(b)) continue;
                    foreach (var r in run)
                        if ((b.from - r.to).sqrMagnitude < 0.01f || (b.to - r.from).sqrMagnitude < 0.01f) { run.Add(b); grew = true; break; }
                }
            }
        }

        void DismantleFrame(UiInput input, Vector2 g, IUiGame game)
        {
            var state = game.State;
            var hit = Picked.At(state, g, catalog, false);
            TargetIsBelt = false;
            if (hit.kind == Picked.Kind.None || hit.kind == Picked.Kind.Node || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Gap)
            {
                CursorText = ConfirmMode ? "Tap a building, a belt or a wall" : "Click a building, a belt or a wall"; CursorColor = UiKit.Text;
                runRequested = false;
                return;
            }
            var red = new Color(1f, 0.25f, 0.2f, 0.55f);
            var pale = new Color(1f, 0.45f, 0.35f, 0.3f);
            bool isBelt = hit.kind == Picked.Kind.Belt;
            if (isBelt)
            {
                var piece = state.belts.Find(b => b.id == hit.id);
                if (piece != null) FindRun(state, piece); else run.Clear();
                TargetIsBelt = run.Count > 1;
                foreach (var b in run) if (b != piece) ghost.Bar(b.from, b.to, 0.7f, 0.4f, pale);
            }
            if (hit.kind == Picked.Kind.Building) ghost.Box(Ghost.Ground(hit.pos, 0.6f), new Vector3(hit.size, 1.2f, hit.size), 0, red);
            else ghost.Bar(hit.from, hit.to, 0.8f, 0.6f, red);
            var check = Ask(game, new Remove { id = hit.id }, out _);
            // One straight drawn in one drag is a single piece, so "this straight", not "this piece".
            string name = hit.kind == Picked.Kind.Building ? (catalog.Row(hit.building.kind)?.label ?? hit.building.kind) : isBelt ? "belt straight" : "wall";
            if (!check.ok) { CursorText = catalog.ReasonText(check.reason); CursorColor = UiKit.Bad; }
            else if (TargetIsBelt)
            {
                CursorText = ConfirmMode
                    ? "Take down this straight, or the whole run (" + run.Count + " straights)"
                    : "Click: this straight. Shift click: the whole run (" + run.Count + " straights)";
                CursorColor = UiKit.Text;
            }
            else { CursorText = "Take down the " + name.ToLower(); CursorColor = UiKit.Text; }

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool take = ConfirmMode ? confirmRequested : input.leftDown && !input.overUi;
            bool whole = TargetIsBelt && (ConfirmMode ? runRequested : shift);
            confirmRequested = false; runRequested = false;
            if (!take) return;
            if (whole)
            {
                var shape = new Pending { line = true, size = 0.8f, height = 0.1f };
                foreach (var b in run) { shape.pts.Add(b.from); shape.pts.Add(b.to); }
                SendNow(game, new RemoveBeltRun { id = hit.id }, hit.pos, shape);
            }
            else
                SendNow(game, new Remove { id = hit.id }, hit.pos, new Pending { a = hit.pos, size = 0.5f, height = 0.1f });
        }
    }
}
