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
                float half = (row != null ? row.size : 2f) / 2f + (PlacementTool.OneTile ? 0f : 0.15f);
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
            var tile = PlacementTool.OneTile ? PlacementTool.SnapPoint(p) : p;
            foreach (var b in s.belts)
            {
                // A belt tile is picked anywhere on its tile, corners too.
                float d = PlacementTool.OneTile ? (PlacementTool.OnTile(b, tile) ? 0f : 1f) : DistToSegment(p, b.from, b.to);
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
    public partial class PlacementTool
    {
        // One tile in world units. 1 until the bridge moves to the tile sim (then 2): the old sim's
        // 1 m belt tiles fit the same code. Everything OneTile guards goes when the old sim goes.
        public static float Tile = 1f;
        public static bool OneTile => Tile > 1f;
        public const float WorldPerTile = 2f;   // for distances in words: one tile is two world units
        static float Snap => Tile;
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
        // The rotation the ghost shows and sends: the player's, except a merge on a belt, which the
        // sim turns so its giving side points downstream (fitRot, -1 when not overriding).
        int fitRot = -1;
        int Rot => fitRot >= 0 ? fitRot : Rotation;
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
            if (BarMap<BarRow>.ToolAfter(Row, row) == null) { Cancel(); return; }
            Row = row; Dragging = false; pressing = false; rowPending = false;
        }

        // Edit mode: the building with this id is in hand as a ghost; a click drops it there.
        public int MovingId { get; private set; }
        public void PickUp(UiBuilding b)
        {
            var row = catalog.Row(b.kind);
            if (row == null) return;
            Cancel();
            Row = row; Rotation = b.rotation; MovingId = b.id;
        }

        public void Cancel() { Stamp = null; boxing = false; pendingPiece = null; rowPending = false; MovingId = 0; waypoints.Clear(); Row = null; Dragging = false; linePending = false; confirmRequested = false; routeFrom = 0; routeAskTo = 0; routed = false; routeNote = null; usingRoad = false; roadReason = null; pressing = false; placedSome = false; CursorText = null; ghost.Begin(); DrawPending(); ghost.End(); }

        // The Rotate button (R with a keyboard): a building turns a quarter, a line swaps its corner.
        public void Rotate()
        {
            if (Row == null) return;
            if (Row.mode == PlaceMode.Stamp) { TurnStamp(); return; }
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
        public bool WaitingForPlace => Row != null && (DrawsRow ? rowPending : Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall ? linePending : true);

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
            SendTracked(game, cmd, at, shape, rowEntry);
        }

        // The bridge sets these to Sim.SnapPoint and Sim.SnapBuilding so the ghost lands exactly
        // where the sim will put it. The defaults follow the same rule: belt points on whole
        // metres, a building's lower left corner on whole metres.
        public static System.Func<Vector2, Vector2> SnapPointRule;
        public static System.Func<Vector2, float, Vector2> SnapBuildingRule;

        // A wall end sits where tile corners meet, the same spot a 2 by 2 building centres on.
        static Vector2 SnapWall(Vector2 p) => OneTile ? SnapBuilding(p, Tile * 2f) : SnapPoint(p);

        // A gate is one tile edge: the middle of the edge nearest p, north to south at rotation 0 and
        // 180, east to west at 90 and 270, so both its ends land on tile corners.
        // On a wall it takes that wall's edge and runs along it, whichever way R turned it.
        Vector2 GateSpot(Vector2 p, UiState s)
        {
            gateRot = -1;
            gateEdges.Clear();
            foreach (var w in s.walls) if (w.kind != "gate") gateEdges.Add((w.from.x, w.from.y, w.to.x, w.to.y));
            int on = TilePlan.EdgeUnder(p.x, p.y, gateEdges, GateReach);
            if (on >= 0)
            {
                var e = gateEdges[on];
                gateRot = System.Math.Abs(e.bx - e.ax) > System.Math.Abs(e.by - e.ay) ? 90 : 0;
                return new Vector2((e.ax + e.bx) / 2f, (e.ay + e.by) / 2f);
            }
            var corner = SnapWall(p); var centre = SnapPoint(p);
            return Rotation % 180 == 0 ? new Vector2(corner.x, centre.y) : new Vector2(centre.x, corner.y);
        }

        const float GateReach = 0.7f;   // world units: near the wall, so the next edge over stays free
        readonly List<(float ax, float ay, float bx, float by)> gateEdges = new List<(float, float, float, float)>();
        int gateRot = -1;               // the wall under the gate says which way it runs; -1 when none
        int GateRot => gateRot >= 0 ? gateRot : Rotation;

        public static Vector2 SnapPoint(Vector2 p) => SnapPointRule != null ? SnapPointRule(p)
            : OneTile ? new Vector2(TilePlan.Centre(p.x, Tile), TilePlan.Centre(p.y, Tile))
            : new Vector2(Mathf.Round(p.x / Snap) * Snap, Mathf.Round(p.y / Snap) * Snap);

        public static Vector2 SnapBuilding(Vector2 p, float size)
        {
            if (SnapBuildingRule != null) return SnapBuildingRule(p, size);
            if (OneTile) return Mathf.RoundToInt(size / Tile) % 2 == 1 ? SnapPoint(p) : new Vector2(TilePlan.Corner(p.x, Tile), TilePlan.Corner(p.y, Tile));
            var corner = new Vector2(Mathf.Round(p.x - size / 2f), Mathf.Round(p.y - size / 2f));
            return corner + new Vector2(size / 2f, size / 2f);
        }

        // Start, optional corner, end. The longer side goes first unless R flipped it.
        public static List<Vector2> LinePoints(Vector2 a, Vector2 b, bool flip, List<Vector2> into)
        {
            into.Clear();
            foreach (var (x, y) in TilePlan.Line(a.x, a.y, b.x, b.y, flip, Snap)) into.Add(new Vector2(x, y));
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
            if (input.rightDown && Dragging && Row.mode == PlaceMode.Belt && ground != null) { AddWaypoint(ground.Value); input.rightDown = false; }
            if (input.cancel || (input.rightDown && !input.overUi)) { Cancel(); return; }
            if (input.rotate) Rotate();
            if (ground == null) { ghost.End(); return; }
            var p = Row.mode == PlaceMode.Wall ? SnapWall(ground.Value) : SnapPoint(ground.Value);
            var state = game.State;

            if (Row.mode == PlaceMode.Dismantle) { DismantleFrame(input, ground.Value, game); ghost.End(); return; }
            if (Row.mode == PlaceMode.Stamp) { StampFrame(input, ground.Value, game); ghost.End(); return; }

            bool isLine = Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall;
            if (isLine)
            {
                LineFrame(input, ground.Value, p, game);
                ghost.End();
                return;
            }

            // Forks and towers: a click lays one, a drag lays a row, both on release.
            if (DrawsRow) { RowFrame(input, ground.Value, game); ghost.End(); return; }

            p = PointSpot(ground.Value, game);
            UiCommand cmd = PointCommand(p);
            ShowSpot(p, cmd, game);
            bool place = ConfirmMode ? confirmRequested : input.leftDown && !input.overUi;
            confirmRequested = false;
            if (place)
            {
                if (cmd is PlaceWall gw) { var g = new Pending { line = true, size = 0.6f, height = 1.6f }; g.pts.Add(gw.from); g.pts.Add(gw.to); SendNow(game, cmd, p, g); }
                else SendNow(game, cmd, p, new Pending { a = p, size = Row.size, height = Row.height * 0.6f });
                if (MovingId != 0) Cancel();   // one move, then hands free
            }
            ghost.End();
        }

        // Where a point tool lands for this spot on the ground (fills forkOn and the other snap facts
        // the ghost draws from).
        Vector2 PointSpot(Vector2 ground, IUiGame game)
        {
            var p = SnapPoint(ground);
            forkOn = -1;
            entrySide = -1; fitRot = -1; entryWrongSide = false; forkSocketSide = -1;
            if (OneTile) return TileSpot(ground, game);
            // The fork is a point: a belt point within 0.5 m, else any free socket point of a building
            // within 0.5 m (it feeds an entrance or takes from an exit), else the whole metre.
            if (Row.mode == PlaceMode.Splitter) p = ForkSnap(game.State, ground, out forkOn) ?? SocketPointSnap(game, ground) ?? SnapPoint(ground);
            // The belt merge sits on the belt's own point like the fork (the sim centres a 1 m building
            // on a whole metre, on the belt line); off a belt it takes the nearest whole metre.
            else if (Row.kind == "belt_merge")
            {
                var onBelt = ForkSnap(game.State, ground, out forkOn);
                if (onBelt != null)
                {
                    // Like the sim: on a belt it turns so its giving side points the way the belt runs.
                    p = onBelt.Value;
                    var down = forkBelt.to - forkBelt.from;
                    int want = Mathf.Abs(down.x) >= Mathf.Abs(down.y) ? (down.x >= 0 ? 0 : 180) : (down.y >= 0 ? 90 : 270);
                    for (int r = 0; r < 360 && fitRot < 0; r += 90)
                        foreach (var side in Row.outputs) if (BarRow.Turned(side, r) == want) fitRot = r;
                }
                else p = EntrySnap(game, ground) ?? SnapPoint(ground);
            }
            else if (Row.mode == PlaceMode.Point) p = SnapBuilding(ground, Row.size);
            return p;
        }

        // With tiles nothing is pulled anywhere: everything lands on the tile under the cursor. A fork or
        // merge only notes what stands there, for its arrows until the game answers.
        Vector2 TileSpot(Vector2 ground, IUiGame game)
        {
            if (Row.mode == PlaceMode.Gate) return GateSpot(ground, game.State);
            var q = SnapBuilding(ground, Row.size);
            if (Row.mode != PlaceMode.Splitter && Row.kind != "belt_merge") return q;
            forkBelt = BeltOnTile(game.State, q);
            if (forkBelt != null)
            {
                forkOn = forkBelt.id;
                return q;   // the player's rotation goes as it is: R wins whenever it fits
            }
            SideBeside(game, q);
            return q;
        }

        static int Angle(Vector2 d) => Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? (d.x >= 0 ? 0 : 180) : (d.y >= 0 ? 90 : 270);

        // The way a belt tile's items leave it, a corner tile too.
        static Vector2 BeltRun(UiBelt b) => OneTile ? b.to - SnapPoint((b.from + b.to) / 2f) : b.to - b.from;

        // Is q (a tile's centre, or anywhere on it) on this belt tile? The middle of from and to lies
        // inside the tile even on a corner.
        public static bool OnTile(UiBelt b, Vector2 q)
        {
            var m = (b.from + b.to) / 2f;
            return Mathf.Abs(m.x - q.x) < Tile / 2f && Mathf.Abs(m.y - q.y) < Tile / 2f;
        }

        // One belt piece on the ground. A corner tile runs from, its middle, to: a single bar would cut
        // the corner on the diagonal.
        public static void BeltBars(Ghost g, UiBelt b, float width, float height, Color col)
        {
            if (!OneTile) { g.Bar(b.from, b.to, width, height, col); return; }
            var c = SnapPoint((b.from + b.to) / 2f);
            g.Bar(b.from, c, width, height, col);
            g.Bar(c, b.to, width, height, col);
        }

        public static UiBelt BeltOnTile(UiState s, Vector2 q)
        {
            foreach (var b in s.belts) if (OnTile(b, q)) return b;
            return null;
        }

        // A building's free side touching this tile: fills forkSocketSide and forkSocketFeeds.
        void SideBeside(IUiGame game, Vector2 q)
        {
            foreach (var b in game.State.buildings)
            {
                if ((b.pos - q).sqrMagnitude > 25f || b.kind == "splitter") continue;
                if (!game.TrySockets(b.id, entrySockets)) continue;
                foreach (var so in entrySockets)
                    if (so.free && (so.pos + Dir(so.side) * (Tile / 2f) - q).sqrMagnitude < 0.01f) { forkSocketSide = so.side; forkSocketFeeds = so.input; return; }
            }
        }

        // Asks the game about this spot and fills planLinks with the answer.
        UiResult AskSpot(UiCommand cmd, IUiGame game, out bool sure)
        {
            var check = Ask(game, cmd, out sure);
            linksKnown = sure && check.links != null && (Row.mode == PlaceMode.Splitter || Row.kind == "belt_merge");
            planLinks.Clear(); planKinds.Clear();
            if (linksKnown) foreach (var l in check.links) { planLinks.Add(new PlanLink(l.side, l.outFlow)); planKinds.Add(l.otherKind); }
            return check;
        }

        Color SpotColor(bool sure, bool yes)
        {
            return !sure ? PlainGhost : yes ? GreenGhost : RedGhost;
        }

        // One spot on its own: the ghost, the words under the cursor, the circles.
        void ShowSpot(Vector2 p, UiCommand cmd, IUiGame game)
        {
            var check = AskSpot(cmd, game, out bool sure);
            // The player's rotation was sent; the ghost shows the one the game will really use.
            if (OneTile && check.rotation is int landed && landed >= 0) fitRot = landed;
            bool linking = Row.mode == PlaceMode.Splitter || Row.kind == "belt_merge";
            // An answer on its way for this same spot: the last one stays until the new one lands.
            if (linksKnown) { heldAt = p; heldLinks.Clear(); heldLinks.AddRange(planLinks); heldKinds.Clear(); heldKinds.AddRange(planKinds); }
            else if (!sure && linking && heldLinks.Count > 0 && (heldAt - p).sqrMagnitude < 0.01f) { linksKnown = true; planLinks.AddRange(heldLinks); planKinds.AddRange(heldKinds); }
            DrawPointGhost(p, SpotColor(sure, check.ok));
            // Say which way it faces, so a turn shows even on a building that looks the same all round.
            // A fork has no sides, so it faces nothing and R does nothing for it.
            bool sided = Row.mode != PlaceMode.Splitter;
            string facing = Row.mode == PlaceMode.Gate || !sided ? "" : ", facing " + Facing(Rot);
            CursorText = check.ok ? (MovingId != 0 ? "Move the " + Row.label.ToLower() + " here" : Row.label) + facing + (ConfirmMode ? "" : MovingId != 0 ? (sided ? ". R turns it, Escape puts it back" : ". Escape puts it back") : sided ? ". R turns it" : "") : catalog.ReasonText(check.reason);
            CursorColor = check.ok ? UiKit.Text : UiKit.Bad;
            // A gate's price is the game's own answer: on a wall it knows what that wall gives back.
            if (Row.mode == PlaceMode.Gate && check.ok) CursorText += Priced(sure && check.cost != null ? check.cost : Row.cost);
            // The same circles placing and moving: what it works, how far it shoots, what it shows.
            // A fork or merge says what it will link, in words; once the game answered, "Links nothing yet" too.
            if (linking && sure && MovingId == 0) CursorText += ". " + GhostArrows.Words(linksKnown ? planLinks : null, planKinds, LinkName);
            // At a building's entrance: say when no out side faces it yet, so R is the fix.
            if (entryWrongSide && entrySide < 0) CursorText += ". R until a blue arrow points into the building to feed it directly";
            if (check.turned) CursorText += ". Turned to follow the belt";
            if (Row.workRadius > 0f) WorkCircle(game.State, p, check, sure);   // its circle and the count replace the hint
            if (Row.range > 0f) { Ring(p, Row.range, new Color(1f, 0.55f, 0.2f, 0.55f)); if (Row.minRange > 0f) Ring(p, Row.minRange, new Color(1f, 0.25f, 0.2f, 0.45f)); }
            if (Row.sight > 0f) Ring(p, Row.sight, new Color(0.6f, 0.85f, 1f, 0.5f));
        }

        string Priced(Dictionary<string, int> cost)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in cost) if (kv.Value > 0) sb.Append(", ").Append(kv.Value).Append(' ').Append(catalog.ItemName(kv.Key));
            return sb.Length > 0 ? sb.ToString() : ", free";
        }

        // ----- drag to lay a row, one per tile -----
        // Same gesture as the belt: press, drag, and nothing is laid before the button or finger
        // lifts (on touch, before Place). The ghosts show every spot, red where the game refuses it
        // or the pile runs out; those are skipped and the rest are laid. A click with no drag lays one.
        public bool DrawsRow => Row != null && MovingId == 0 && (Row.mode == PlaceMode.Splitter || (Row.mode == PlaceMode.Point && Row.isTower));
        bool rowPending, inRow;
        Vector2 rowFrom, rowTo;
        readonly Dictionary<string, int> rowSpent = new Dictionary<string, int>();
        readonly List<(UiCommand cmd, Vector2 p)> rowLay = new List<(UiCommand, Vector2)>();
        readonly List<PlanLink> rowLinks = new List<PlanLink>();

        void RowFrame(UiInput input, Vector2 g, IUiGame game)
        {
            if (input.leftDown && !input.overUi) { pressing = true; drawn = false; pressScreen = input.mouse; rowFrom = g; rowPending = false; }
            if (pressing && !drawn && input.leftHeld && (input.mouse - pressScreen).magnitude > 12f) { drawn = true; Dragging = true; }
            if (pressing) rowTo = g;
            bool released = pressing && (input.leftUp || !input.leftHeld);
            bool held = pressing || rowPending;
            if (!held && ConfirmMode)
            {
                CursorText = "Tap to place one, drag to lay a row"; CursorColor = UiKit.Text;
                confirmRequested = false;
                return;
            }
            var from = held ? rowFrom : g;
            PlanRow(from, held && drawn ? rowTo : from, game, !held);
            if (released)
            {
                pressing = false; Dragging = false;
                if (ConfirmMode) rowPending = true; else LayRow(game);
            }
            if (rowPending && CursorColor != UiKit.Bad) CursorText += ". Tap Place";
            if (confirmRequested) { confirmRequested = false; if (rowPending) { rowPending = false; LayRow(game); } }
        }

        // Draws every spot from a to b and notes in rowLay what would be laid.
        void PlanRow(Vector2 a, Vector2 b, IUiGame game, bool hovering)
        {
            rowLay.Clear(); rowSpent.Clear();
            var first = PointSpot(a, game);
            float step = Row.isTower ? Mathf.Max(Tile, 2f) : Tile;
            var spots = RowPlan.Dragged(first.x, first.y, a.x, a.y, b.x, b.y, step);
            if (spots.Count == 1)
            {
                var one = PointCommand(first);
                ShowSpot(first, one, game);
                if (Ask(game, one, out bool known).ok || !known) rowLay.Add((one, first));
                if (hovering && CursorColor != UiKit.Bad) CursorText += ". Drag for a row";
                return;
            }
            var cost = new Dictionary<string, int>(Row.cost);
            var pile = game.State;
            string skipWhy = null; int skipped = 0;
            Vector2 before = first, lastLaid = first; bool any = false, seen = false, lastFed = false;
            inRow = true;
            int spotIndex = -1;
            foreach (var (x, y) in spots)
            {
                spotIndex++;
                var q = PointSpot(new Vector2(x, y), game);
                if (seen && (q - before).sqrMagnitude < 0.01f) continue;   // two spots snapped to one point
                before = q; seen = true;
                var cmd = PointCommand(q);
                var check = AskSpot(cmd, game, out bool sure);
                bool yes = !sure || check.ok;
                if (!yes) skipWhy ??= catalog.ReasonText(check.reason).ToLower();
                if (yes && !RowPlan.Pay(rowSpent, cost, k => pile.Pile(k), out string missing))
                {
                    yes = false;
                    skipWhy ??= "not enough " + catalog.ItemName(missing);
                }
                if (yes)
                {
                    if (linksKnown && Row.mode == PlaceMode.Splitter)
                    {
                        // Within the sim's reach of the last fork of this row: the link the game cannot see yet.
                        bool near = any && (q - lastLaid).magnitude <= (OneTile ? Tile : 2f) + 0.05f;
                        int side = near ? RowPlan.SideToward(q.x, q.y, lastLaid.x, lastLaid.y) : -1;
                        rowLinks.Clear(); rowLinks.AddRange(RowPlan.ForkInRow(planLinks, side, lastFed, out lastFed));
                        // Arrows longer than the gap between forks pile into one spine, so the link along
                        // the row shows at its last fork only; links to the world show at every fork.
                        if (spotIndex == spots.Count - 1) { planLinks.Clear(); planLinks.AddRange(rowLinks); }
                    }
                    rowLay.Add((cmd, q)); lastLaid = q; any = true;
                }
                else skipped++;
                DrawPointGhost(q, SpotColor(sure, yes));
            }
            inRow = false;
            var sb = new System.Text.StringBuilder();
            sb.Append(rowLay.Count).Append(' ').Append(Row.label.ToLower()).Append(rowLay.Count == 1 ? "" : "s");
            foreach (var kv in rowSpent) sb.Append(", ").Append(kv.Value).Append(' ').Append(catalog.ItemName(kv.Key));
            if (skipped > 0) sb.Append(", ").Append(skipped).Append(" skipped: ").Append(skipWhy);
            CursorText = sb.ToString();
            CursorColor = rowLay.Count > 0 ? UiKit.Text : UiKit.Bad;
        }

        void LayRow(IUiGame game)
        {
            rowEntry = new UndoEntry();   // the whole row comes back with one undo
            undo.Add(rowEntry);
            foreach (var (cmd, q) in rowLay) SendNow(game, cmd, q, new Pending { a = q, size = Row.size, height = Row.height * 0.6f });
            rowEntry = null;
            rowLay.Clear();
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
                waypoints.Clear();
            }
            if (pressing && (input.leftUp || !input.leftHeld))
            {
                pressing = false;
                if (!drawn) Tap(groundRaw, game);
                else
                {
                    Dragging = false;
                    dragTo = EndAt(groundRaw, p, game, false);
                    if (SameTile) { Tap(groundRaw, game); return; }
                    FillLine(game);
                    if (Length(pts) >= Snap) { if (ConfirmMode) linePending = true; else ApplyAll(game, p); }
                }
            }

            if (Dragging)
            {
                dragTo = EndAt(groundRaw, p, game, false);
                if (SameTile)
                {
                    // Still on the first tile: what a click there would do.
                    if (dragFrom.id == 0) ShowPiece(game, PieceAt(dragFrom.p, game));
                    else { CursorText = "Drag to the tile it should reach"; CursorColor = UiKit.Text; }
                    return;
                }
                FillLine(game);
                foreach (var w in waypoints) ghost.Square(w, 0.7f, new Color(1f, 1f, 1f, 0.7f));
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

            if (linePending && pendingPiece != null)
            {
                ShowPiece(game, pendingPiece);
                if (CursorColor != UiKit.Bad) CursorText = "One belt piece. Tap Place";
                if (confirmRequested) { confirmRequested = false; linePending = false; SendPiece(game, pendingPiece); pendingPiece = null; }
                return;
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
                ShowPiece(game, PieceAt(SnapPoint(groundRaw), game));
                if (CursorColor != UiKit.Bad) CursorText = (ConfirmMode ? "Tap: one belt piece. Drag: draw a run, a second finger adds a bend point" : "Click: one belt piece (R turns it). Drag: draw a run, right click adds a bend point") + ". " + CursorText;
                return;
            }
            if (routeFrom == 0 && routeNote == null)
            {
                // Before anything: a small square where a hand drawn line would start.
                ghost.Box(Ghost.Ground(p, 0.15f), new Vector3(Row.size + 0.2f, 0.3f, Row.size + 0.2f), 0, GreenGhost);
                CursorText = Row.mode == PlaceMode.Belt
                    ? (ConfirmMode ? "Tap a building with a blue arrow to start, then one with a red arrow. Or drag to draw"
                                   : "Click a building with a blue arrow to start, then one with a red arrow. Or drag to draw")
                    : (ConfirmMode ? "Drag a finger to draw a " : "Click and drag to draw a ") + Row.label.ToLower() + StoneSoon();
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
            if (Row.mode == PlaceMode.Wall && !OneTile)   // on tile edges a wall may run along a building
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
                    return SnapWall(q);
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
            if (OneTile && Row.mode == PlaceMode.Belt) return TileEnd(raw, game);
            var plain = new End { p = SnapEnd(snapped, game, isStart), side = -1 };
            return Row.mode == PlaceMode.Belt ? BeltEnd(raw, plain, game, isStart) : plain;
        }

        // With tiles a belt end is the tile under the cursor, and nothing glues: the game works out
        // what the tile holds. id is the building there, for the words.
        End TileEnd(Vector2 raw, IUiGame game)
        {
            var q = SnapPoint(raw);
            var hit = Picked.At(game.State, q, catalog, false);
            return new End { p = q, side = -1, id = hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire ? hit.id : 0 };
        }

        bool SameTile => OneTile && Row.mode == PlaceMode.Belt && (dragFrom.p - dragTo.p).sqrMagnitude < 0.01f;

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

        // ----- belts: a drag is a start and an end -----
        // The ghost is the game's road between them (RouteBeltPoints: fewest bends, the ends on a
        // socket or fork within 1 m), never the finger's path. A right click while dragging (on a
        // phone, a second finger) drops a waypoint for a deliberate detour: the road goes start,
        // waypoint, end. Moving back shortens the road, and nothing is laid before the button or
        // finger lifts. Until the game answers, an L that enters the socket square stands in.
        readonly List<Vector2> waypoints = new List<Vector2>();
        readonly List<Vector2> leg = new List<Vector2>();
        bool roadKnown;          // every leg came from the game
        bool roadTurned;         // the game's road runs against the drag
        string roadRefusal;      // the game's reason when a leg has no road

        public void AddWaypoint(Vector2 ground) { var w = SnapPoint(ground); if (waypoints.Count == 0 || (waypoints[waypoints.Count - 1] - w).sqrMagnitude > 0.01f) waypoints.Add(w); }
        public int WaypointCount => waypoints.Count;

        void RoadPoints(IUiGame game, List<Vector2> into)
        {
            into.Clear(); roadKnown = true; roadRefusal = null; roadTurned = false;
            stops.Clear(); stops.Add(dragFrom.p); stops.AddRange(waypoints); stops.Add(dragTo.p);
            for (int i = 1; i < stops.Count; i++)
            {
                if (game.TryRoutePoints(stops[i - 1], stops[i], leg, out string reason, out bool legTurned) && leg.Count >= 2)
                {
                    // The game's road runs the way items will flow, which may be against the drag.
                    // The legs join in drag order here; PlaceBelt settles the flow of the whole line.
                    if (legTurned) roadTurned = true;
                    if ((leg[leg.Count - 1] - stops[i - 1]).sqrMagnitude < (leg[0] - stops[i - 1]).sqrMagnitude) { leg.Reverse(); roadTurned = true; }
                    // After a waypoint the road must carry on, not run back over the last piece: when
                    // the game's road starts backwards, the other L (turning first) is used instead.
                    if (into.Count >= 2)
                    {
                        var before = into[into.Count - 1] - into[into.Count - 2];
                        var first = leg[1] - leg[0];
                        if (Vector2.Dot(before, first) < -0.01f)
                        {
                            var a0 = leg[0]; var b0 = leg[leg.Count - 1];
                            bool wasAcross = Mathf.Abs(before.x) > Mathf.Abs(before.y);
                            leg.Clear(); leg.Add(a0);
                            leg.Add(wasAcross ? new Vector2(a0.x, b0.y) : new Vector2(b0.x, a0.y));
                            leg.Add(b0);
                        }
                    }
                    foreach (var q in leg) into.Add(q);
                    continue;
                }
                if (reason != "unchecked") { roadRefusal ??= reason; }
                roadKnown = false;
                // Stand-in: one bend, square into a glued socket at either end.
                BeltPoints(stops[i - 1], i == 1 ? dragFrom.side : -1, stops[i], i == stops.Count - 1 ? dragTo.side : -1, cornerFlip, leg);
                foreach (var q in leg) into.Add(q);
            }
            Straighten(into);
        }

        readonly List<Vector2> stops = new List<Vector2>();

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

        // ----- one belt tile at a time (PlaceBeltPiece) -----
        PlaceBeltPiece pendingPiece;   // on touch: the piece waiting for Place

        static int SideOf(Vector2 d) => Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? (d.x >= 0 ? 1 : 3) : (d.y >= 0 ? 0 : 2);
        public static Vector2 SideVec(int side) => side == 0 ? Vector2.up : side == 1 ? Vector2.right : side == 2 ? Vector2.down : Vector2.left;

        // Where the click's piece starts and which way it runs, from the same rules as before: carry
        // on from the open belt end it touches, feed into a belt's open start, leave a free output
        // socket it stands at, or point the way R turned it.
        PlaceBeltPiece PieceAt(Vector2 q, IUiGame game)
        {
            if (OneTile) return new PlaceBeltPiece { pos = q, toSide = TilePlan.PieceSide(Around(q, game), SideOf(Facing2(Rotation))) };
            PiecePoints(q, game, pts);
            // pts is [socket?] a b [socket?]; the tile starts at the first point that is not a socket end
            // unless the piece leaves a socket, in which case it starts on the socket.
            var a = pts[0]; var b = pts.Count > 1 ? pts[1] : pts[0] + Facing2(Rotation);
            return new PlaceBeltPiece { pos = a, toSide = SideOf(b - a) };
        }

        readonly TileAround[] around = new TileAround[4];

        // What stands on the four tiles touching q.
        TileAround[] Around(Vector2 q, IUiGame game)
        {
            var s = game.State;
            for (int side = 0; side < 4; side++) around[side] = TileAround.Empty;
            foreach (var bl in s.belts)
                for (int side = 0; side < 4; side++)
                {
                    if (!OnTile(bl, q + SideVec(side) * Tile)) continue;
                    if (bl.deadEnd) around[side].openEndOut = SideOf(BeltRun(bl));
                    if (!s.belts.Exists(o => (o.to - bl.from).sqrMagnitude < 0.01f)) around[side].openStart = true;
                }
            foreach (var b in s.buildings)
            {
                if ((b.pos - q).sqrMagnitude > 25f || b.kind == "splitter") continue;
                if (!game.TrySockets(b.id, entrySockets)) continue;
                foreach (var so in entrySockets)
                {
                    if (!so.free || (so.pos + Dir(so.side) * (Tile / 2f) - q).sqrMagnitude >= 0.01f) continue;
                    int side = GhostArrows.AngleToSimSide(so.side + 180);
                    if (so.input) around[side].takes = true; else around[side].gives = true;
                }
            }
            return around;
        }

        float lastPieceAt = -10f, lastPieceX, lastPieceY;
        int lastPieceSide;

        void SendPiece(IUiGame game, PlaceBeltPiece piece)
        {
            float now = Time.unscaledTime;
            if (TilePlan.SameClick(lastPieceX, lastPieceY, lastPieceSide, lastPieceAt, piece.pos.x, piece.pos.y, piece.toSide, now)) return;
            lastPieceAt = now; lastPieceX = piece.pos.x; lastPieceY = piece.pos.y; lastPieceSide = piece.toSide;
            // Beside an open end that points elsewhere: a two tile belt from that end, which turns it
            // to carry on into this tile.
            if (OneTile)
            {
                TilePlan.PieceSide(Around(piece.pos, game), piece.toSide, out int endSide);
                if (endSide >= 0)
                {
                    var turn = new PlaceBelt();
                    turn.points.Add(piece.pos + SideVec(endSide) * Tile); turn.points.Add(piece.pos);
                    var line = new Pending { line = true, size = Row.size, height = 0.25f };
                    line.pts.AddRange(turn.points);
                    SendNow(game, turn, piece.pos, line);
                    return;
                }
            }
            var shape = new Pending { line = true, size = Row.size, height = 0.25f };
            shape.pts.Add(piece.pos - SideVec(piece.toSide) * (Snap / 2f)); shape.pts.Add(piece.pos + SideVec(piece.toSide) * (Snap / 2f));
            SendNow(game, piece, piece.pos, shape);
        }

        static readonly Color ChangedGhost = new Color(0.75f, 1f, 0.75f, 0.4f);

        // The piece as the game will draw it: every tile it adds (green, red when refused) and every
        // old tile whose look changes (pale), each in its final shape, straight, curved or capped.
        void ShowPiece(IUiGame game, PlaceBeltPiece piece)
        {
            var r = Ask(game, piece, out bool known);
            var col = !known ? PlainGhost : r.ok ? GreenGhost : RedGhost;
            if (known && r.tiles != null && r.tiles.Count > 0)
                foreach (var tile in r.tiles) DrawTile(ghost, tile, Row.size, 0.25f, tile.isNew ? col : (r.ok ? ChangedGhost : col));
            else
                DrawTile(ghost, new UiTile { pos = piece.pos, fromSide = (piece.toSide + 2) % 4, toSide = piece.toSide, isNew = true }, Row.size, 0.25f, col);
            // The arrow head on the last new tile, the way its items leave it.
            var head = new UiTile { pos = piece.pos, toSide = piece.toSide };
            if (known && r.tiles != null) foreach (var tile in r.tiles) if (tile.isNew) head = tile;
            FlowHead(head.pos + SideVec(head.toSide) * (Tile / 2f), head.pos);
            CursorText = r.ok ? LineCostText(1f, 1f) : catalog.ReasonText(r.reason);
            CursorColor = r.ok ? UiKit.Text : UiKit.Bad;
        }

        // A tile centred on its point: from the middle of the side items come in to the middle of
        // the side they leave by, a quarter circle when those sides are not opposite, a half tile
        // with a small cap at an open end.
        public static void DrawTile(Ghost g, UiTile t, float width, float height, Color col)
        {
            var vin = SideVec(t.fromSide); var vout = SideVec(t.toSide);
            float half = Tile / 2f;
            var inP = t.pos + vin * half; var outP = t.pos + vout * half;
            if (t.openEnd && !OneTile)
            {
                g.Bar(inP, t.pos, width, height, col);
                g.Box(Ghost.Ground(t.pos, height * 0.75f), new Vector3(width + 0.1f, height * 1.5f, width + 0.1f), 0, col);
                return;
            }
            // With tiles an open end is a whole tile with a small cap near its far edge.
            if (t.openEnd) g.Box(Ghost.Ground(t.pos + vout * (half * 0.8f), height * 0.75f), new Vector3(width + 0.1f, height * 1.5f, width + 0.1f), 0, col);
            if (!t.IsCorner) { g.Bar(inP, outP, width, height, col); return; }
            var centre = t.pos + (vin + vout) * half;
            var prev = inP;
            for (int k = 1; k <= 5; k++)
            {
                float a = k / 5f * Mathf.PI / 2f;
                var q = centre + (-vout * Mathf.Cos(a) - vin * Mathf.Sin(a)) * half;
                g.Bar(prev, q, width, height, col);
                prev = q;
            }
        }

        // ----- lumber camp and mine: the circle they work -----
        // A thin ring on the ground at the work radius, and "7 trees in reach" (the game's own count
        // once it answers, which is the number behind its no_node refusal; a count from the nodes the
        // UI sees until then).
        void WorkCircle(UiState s, Vector2 p, UiResult check, bool sure)
        {
            float r = Row.workRadius;
            Ring(p, r, !sure ? PlainGhost : check.ok ? GreenGhost : RedGhost);
            bool trees = BarRow.WorksTrees(Row);
            int n = check.inReach ?? CountInReach(s, p, r, trees);
            string what = trees ? (n == 1 ? "tree" : "trees") : (n == 1 ? "rock" : "rocks");
            if (n == 0 || check.reason == "no_node") { CursorText = "No " + (trees ? "trees" : "rocks") + " in reach: move it closer"; CursorColor = UiKit.Bad; return; }
            CursorText = check.ok || !sure ? n + " " + what + " in reach" + (ConfirmMode ? "" : ". Click to build") : catalog.ReasonText(check.reason);
            CursorColor = check.ok || !sure ? UiKit.Text : UiKit.Bad;
        }

        // A thin ring on the ground.
        void Ring(Vector2 p, float r, Color col)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(r * 4f), 32, 128);
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                ghost.Bar(p + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, p + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, 0.12f, 0.06f, col);
            }
        }

        static int CountInReach(UiState s, Vector2 p, float r, bool trees)
        {
            int n = 0;
            foreach (var nd in s.nodes)
                if ((nd.kind == "woods") == trees && nd.remaining > 0 && (nd.pos - p).magnitude <= r + nd.radius) n++;   // the circle reaches its edge, like the sim
            return n;
        }

        // A fork or merge dropped at a building's entrance: its centre half a metre outside a free
        // input socket, on that socket's line, so its out side sits on the socket point (half metres
        // included). Only within 0.75 m of that spot; entrySide is the socket's side, -1 when none.
        int entrySide = -1;
        bool entryWrongSide;   // near a building's entrance, but no giving side points into it
        readonly List<UiSocket> entrySockets = new List<UiSocket>();
        Vector2? EntrySnap(IUiGame game, Vector2 g)
        {
            var s = game.State; float best = 0.75f; Vector2? at = null;
            foreach (var b in s.buildings)
            {
                if ((b.pos - g).sqrMagnitude > 25f || b.kind == "splitter" || b.kind == "belt_merge") continue;
                if (!game.TrySockets(b.id, entrySockets)) continue;
                foreach (var so in entrySockets)
                {
                    if (!so.input || !so.free) continue;
                    var c = so.pos + Dir(so.side) * 0.5f;
                    float d = (c - g).magnitude;
                    if (d >= best) continue;
                    // Like the sim: only when a giving side, at the player's rotation, points into the socket.
                    bool faces = false;
                    foreach (var side in Row.outputs) if (((RowSide(side) - so.side) % 360 + 360) % 360 == 180) faces = true;
                    if (!faces) { entryWrongSide = true; continue; }
                    best = d; at = c; entrySide = so.side;
                }
            }
            return at;
        }

        // ----- the links a fork or merge will make (the game's Check answer) -----
        bool linksKnown;
        static readonly Color ArrowEdge = new Color(0.05f, 0.05f, 0.08f, 1f);
        static readonly Color DimArrow = new Color(0.78f, 0.78f, 0.8f, 0.55f);

        readonly List<PlanLink> planLinks = new List<PlanLink>();
        readonly List<string> planKinds = new List<string>();
        Vector2 heldAt;
        readonly List<PlanLink> heldLinks = new List<PlanLink>();
        readonly List<string> heldKinds = new List<string>();

        // One planned arrow (GhostArrows, tested by make ui-check): red in, blue out, green for a link.
        // Red in and blue out, the socket arrows' own size and colours: green on grass could not be
        // seen (Mac shot, 5 Nov). A fork's arrows and any side that links get a dark edge.
        void DrawArrow(Vector2 p, float size, GhostArrow a)
        {
            if (a.color == ArrowColor.Dim) { DrawSocketOn(ghost.Over, p, size, a.angle, false, DimArrow); return; }
            var col = a.inward ? InColor : OutColor;
            if (a.color == ArrowColor.Link || Row.mode == PlaceMode.Splitter) DrawSocketOn(ghost.Over, p, size, a.angle, a.inward, ArrowEdge, 1f, 0.2f);
            DrawSocketOn(ghost.Over, p, size, a.angle, a.inward, new Color(col.r, col.g, col.b, 1f));
        }

        string LinkName(string kind, int side)
        {
            string where = side == 0 ? " above" : side == 2 ? " below" : side == 1 ? " to the right" : " to the left";
            if (kind == "belt") return "the belt";
            if (kind == "fork") return "the fork" + where;
            var row = catalog.Row(kind);
            return "the " + (row != null ? row.label.ToLower() : kind.Replace('_', ' ')) + (kind == "belt_merge" ? where : "");
        }

        int forkSocketSide = -1;      // the side of the socket the fork sits on, -1 when none
        bool forkSocketFeeds;         // true when that socket is an entrance (the fork feeds it)
        Vector2? SocketPointSnap(IUiGame game, Vector2 g)
        {
            // Within 1 m of the socket point, like a belt end. Along a dragged row only half a metre,
            // or a spot beside a tower would jump off the row's line.
            float best = inRow ? 0.5f : 1f; Vector2? at = null;
            foreach (var b in game.State.buildings)
            {
                if ((b.pos - g).sqrMagnitude > 25f || b.kind == "splitter") continue;
                if (!game.TrySockets(b.id, entrySockets)) continue;
                foreach (var so in entrySockets)
                {
                    if (!so.free) continue;
                    float d = (so.pos - g).magnitude;
                    if (d < best) { best = d; at = so.pos; forkSocketSide = so.side; forkSocketFeeds = so.input; }
                }
            }
            return at;
        }

        // ----- the belt fork -----
        int forkOn;          // the belt piece the fork sits on this frame, -1 when none
        UiBelt forkBelt;

        // The nearest whole metre point of any belt within 1 m (its corners and the points next to
        // sockets included), so a fork always lands on the belt and cuts it there.
        Vector2? ForkSnap(UiState s, Vector2 g, out int pieceId)
        {
            // Only within half a metre of a belt point: anywhere else the fork or merge goes exactly
            // on the grid point under the cursor (Yassine: no correction beyond the grid snap).
            pieceId = -1; float best = 0.5f; Vector2? at = null;
            foreach (var b in s.belts)
            {
                var d = b.to - b.from; float len = d.magnitude; if (len < 0.01f) continue;
                // Like the sim: every whole metre along the piece from its start, and its end.
                var dir = d / len;
                int n = Mathf.FloorToInt(len / Snap + 0.001f);
                for (int k = 0; k <= n + 1; k++)
                {
                    var q = k <= n ? b.from + dir * (k * Snap) : b.to;
                    float dist = (q - g).magnitude;
                    if (dist < best) { best = dist; at = q; pieceId = b.id; forkBelt = b; }
                }
            }
            return at;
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
                sb.Append(waypoints.Count > 0 ? ", " + waypoints.Count + " waypoints" : "");
                sb.Append(usingRoad ? ", the game's road" : ", stand-in L").Append(roadReason != null ? ", no road: " + roadReason : "");
                return sb.ToString();
            }
        }

        static bool Across(int side) => side == 0 || side == 180;   // east or west: the piece runs left to right

        static float Elbow(float a, float b) => OneTile ? TilePlan.Elbow(a, b, Tile) : Mathf.Round((a + b) / 2f);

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
                    if (Across(sa)) { float m = Elbow(a.x, b.x); into.Add(new Vector2(m, a.y)); into.Add(new Vector2(m, b.y)); }
                    else { float m = Elbow(a.y, b.y); into.Add(new Vector2(a.x, m)); into.Add(new Vector2(b.x, m)); }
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
            if (Row.mode == PlaceMode.Belt) RoadPoints(game, pts);
            else BeltPoints(dragFrom.p, dragFrom.side, dragTo.p, dragTo.side, cornerFlip, pts);
            BuildLineCommands();
            usingRoad = Row.mode == PlaceMode.Belt && roadKnown; roadReason = Row.mode == PlaceMode.Belt ? roadRefusal : null;
            if (Row.mode == PlaceMode.Belt) return;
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

        // A wall line, edge by edge as the game plans it: green where wall goes, blue for a gate
        // (where it crosses a belt), dotted white where a wall stands already, red where it cannot go.
        // The red edges are skipped and the rest is laid, like a dragged row; the hint says why.
        bool ShowWallPlan(IUiGame game, string tail)
        {
            bool any = false; int laid = 0, skipped = 0; string firstReason = null;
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
                    else if (w.status == "blocked") { skipped++; firstReason ??= w.reason; ghost.Bar(w.from, w.to, Row.size, 1.3f, RedGhost); }
                    else { laid++; ghost.Bar(w.from, w.to, w.gate ? 0.9f : Row.size, w.gate ? 1.6f : 1.2f, w.gate ? GateGhost : GreenGhost); }
                }
                if (r.ok && r.cost != null) foreach (var kv in r.cost) total[kv.Key] = (total.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value;
                if (!r.ok && firstReason == null) firstReason = r.reason;
            }
            if (!any) return false;
            if (laid == 0)
            {
                CursorText = "Nothing is laid: " + BlockText(firstReason);
                CursorColor = UiKit.Bad;
                return true;
            }
            // The game prices a line it fully accepts; for the rest, the laid edges at the row's price.
            if (total.Count == 0) foreach (var kv in Row.cost) total[kv.Key] = Row.LineCost(kv.Key, laid);
            // The row rule: what can stand is laid, the red edges are skipped, the price is the laid edges.
            var sb = new System.Text.StringBuilder();
            sb.Append(TileWords(laid));
            foreach (var kv in total) sb.Append(", ").Append(kv.Value).Append(' ').Append(catalog.ItemName(kv.Key));
            if (skipped > 0) sb.Append(", ").Append(skipped).Append(" skipped: ").Append(BlockText(firstReason));
            CursorText = sb + StoneSoon() + tail;
            CursorColor = UiKit.Text;
            return true;
        }

        // A level 1 core has no stone wall button at all, so the wooden wall tool says when it comes.
        string StoneSoon()
        {
            if (Row.kind != "palisade") return "";
            var stone = catalog.Row("stone");
            return stone != null && catalog.InRun(stone) && stone.level > catalog.coreLevel ? ". " + stone.label + " opens at core level " + stone.level : "";
        }

        string BlockText(string reason) => reason != null && reason.StartsWith("not_enough_") ? "not enough " + catalog.ItemName(reason.Substring(11))
            : reason == "out_of_fog" ? "you cannot see that part yet"
            : reason == "bad_shape" ? "walls run straight: north, south, east or west"
            : reason == "blocked" || reason == null ? "something is already there, like water or another wall"
            : catalog.ReasonText(reason).ToLower();

        static readonly Color CrossingGhost = new Color(1f, 0.1f, 0.05f, 0.9f);

        // The game names no tile when a belt crosses another, so find it on the line and light it up
        // over everything, the belt under it included.
        void MarkCrossing(IUiGame game)
        {
            var line = new List<(float x, float y)>(pts.Count);
            foreach (var q in pts) line.Add((q.x, q.y));
            var tiles = TilePlan.Walk(line, Tile);
            var belts = game.State.belts;
            int at = TilePlan.Crossing(tiles.Count, i => { var q = new Vector2(tiles[i].x, tiles[i].y); return belts.Exists(b => OnTile(b, q)); });
            if (at < 0) return;
            ghost.Over.Box(Ghost.Ground(new Vector2(tiles[at].x, tiles[at].y), 0.3f), new Vector3(Tile, 0.25f, Tile), 0f, CrossingGhost);
        }

        void ShowLine(IUiGame game, string tail)
        {
            if (Row.mode == PlaceMode.Wall && ShowWallPlan(game, tail)) return;
            var res = CheckAll(game, out bool known);
            var col = !known ? PlainGhost : res.ok ? GreenGhost : RedGhost;
            float h = Row.mode == PlaceMode.Wall ? 1.2f : 0.25f;
            if (Row.mode == PlaceMode.Belt) CurvedPath(ghost, pts, Row.size, h, col);
            else for (int i = 1; i < pts.Count; i++) ghost.Bar(pts[i - 1], pts[i], Row.size, h, col);
            CursorText = res.ok ? DrawnCost(game) + tail : catalog.ReasonText(res.reason);
            CursorColor = res.ok ? UiKit.Text : UiKit.Bad;
            if (!res.ok && res.reason == "belt_crossing") MarkCrossing(game);
            if (Row.mode == PlaceMode.Belt && cmds.Count > 0 && pts.Count >= 2)
            {
                // The way items will flow: the game's answer once it has one, the road's until then.
                var flow = Ask(game, cmds[0], out bool answered);
                bool back = answered && flow.points != null ? flow.reversed : roadTurned;
                var line = answered && flow.points != null && flow.points.Count >= 2 ? flow.points : pts;
                bool lineInFlowOrder = line != pts;
                var last = line[lineInFlowOrder || !back ? line.Count - 1 : 0];
                var before = line[lineInFlowOrder || !back ? line.Count - 2 : 1];
                FlowHead(last, before);
                if (back && res.ok) CursorText += ". " + RunsToward(dragFrom, game);
                // Against another belt's side it stops: items wait there until a merge joins them.
                if (answered && flow.endsBesideBelt && res.ok)
                {
                    var post = last + (last - before).normalized * (Tile / 2f - 0.15f);   // at the tile's far edge, clear of the arrow head
                    ghost.Over.Box(Ghost.Ground(post, 0.5f), new Vector3(0.35f, 1f, 0.35f), 0, new Color(1f, 0.8f, 0.2f, 1f));
                    CursorText += ". Ends here. Drop a belt merge on the other belt to join";
                }
            }
        }

        // One arrow head on the last tile, pointing the way items flow.
        void FlowHead(Vector2 last, Vector2 before)
        {
            var dir = (last - before).normalized;
            var tip = last - dir * 0.1f;
            var back = -dir * 0.6f; var side = new Vector2(-dir.y, dir.x) * 0.45f;
            foreach (var wing in new[] { side, -side }) ghost.Over.Bar(tip, tip + back + wing, 0.46f, 0.3f, ArrowEdge);
            var bright = new Color(OutColor.r, OutColor.g, OutColor.b, 1f);
            foreach (var wing in new[] { side, -side }) ghost.Over.Bar(tip, tip + back + wing, 0.26f, 0.3f, bright);
        }

        // Words for a belt the game turned round: it ends where the drag began.
        string RunsToward(End taker, IUiGame game)
        {
            var s = game.State;
            if (taker.id == 0) return "Runs back to where you started";
            if (taker.id == s.hearthfire.id) return "Runs toward the core";
            var b = s.buildings.Find(x => x.id == taker.id);
            var row = b != null ? catalog.Row(b.kind) : null;
            return row != null ? "Runs toward the " + row.label.ToLower() : "Runs back to where you started";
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
                var piece = PieceAt(SnapPoint(g), game);
                if (ConfirmMode) { pendingPiece = piece; linePending = true; return; }
                SendPiece(game, piece);
                return;
            }
            string Name(Picked h) => h.kind == Picked.Kind.Hearthfire ? "Core" : (catalog.Row(h.building.kind)?.label ?? h.building.kind);
            if (routeFrom == 0 || linePending)
            {
                var row = hit.kind == Picked.Kind.Building ? catalog.Row(hit.building.kind) : null;
                bool gives = row != null && row.Gives;
                // The game lists no sockets for a fork, yet a route may start from one.
                bool fork = hit.kind == Picked.Kind.Building && hit.building.kind == "splitter";
                if (fork) gives = true;
                else if (game.TrySockets(hit.id, sockets)) { gives = false; foreach (var so in sockets) if (!so.input) gives = true; }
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
            string toName = routeAskTo == s.hearthfire.id ? "Core" : toB != null ? (catalog.Row(toB.kind)?.label ?? toB.kind) : "building";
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

        static string TileWords(float tiles)
        {
            int n = Mathf.RoundToInt(tiles);
            return n + (n == 1 ? " tile" : " tiles");
        }

        // tiles is what the words say; priced is what the price counts.
        string LineCostText(float tiles, float priced)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(TileWords(tiles));
            foreach (var kv in Row.cost) sb.Append(", ").Append(Row.LineCost(kv.Key, priced)).Append(' ').Append(catalog.ItemName(kv.Key));
            return sb.ToString();
        }

        // The line drawn now, in words. A belt counts the tiles it will lay, without an end that already
        // holds something; a wall counts its edges, until the game's own plan arrives (ShowWallPlan).
        string DrawnCost(IUiGame game)
        {
            float len = Length(pts);
            if (!OneTile || Row.mode != PlaceMode.Belt || pts.Count < 2) return LineCostText(len / Tile, len / Tile);
            int n = TilePlan.NewTiles(len / Tile, Taken(pts[0], game), Taken(pts[pts.Count - 1], game));
            return LineCostText(n, n);
        }

        bool Taken(Vector2 q, IUiGame game)
        {
            var hit = Picked.At(game.State, q, catalog, false);
            return hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Belt;
        }

        UiCommand PointCommand(Vector2 p)
        {
            if (MovingId != 0) return new MoveBuilding { id = MovingId, pos = p, rotation = Rotation };
            switch (Row.mode)
            {
                case PlaceMode.Splitter: return new PlaceSplitter { pos = p, rotation = Rot };
                case PlaceMode.Gate:
                    var dir = Dir(GateRot + 90) * (Row.size / 2f);
                    return new PlaceWall { from = p - dir, to = p + dir, kind = Row.kind };
                default: return new PlaceBuilding { kind = Row.kind, pos = p, rotation = Rot };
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

        // A belt ghost the way the world draws placed belts: straight runs, and a quarter circle of
        // half a tile at every corner, so nothing looks different after the click.
        public static void CurvedPath(Ghost g, List<Vector2> pts, float width, float height, Color col)
        {
            float R = Tile / 2f; const int Steps = 5;
            Vector2 start = pts.Count > 0 ? pts[0] : Vector2.zero;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                var d = (b - a); float len = d.magnitude; if (len < 0.001f) continue; d /= len;
                bool corner = i + 1 < pts.Count && Mathf.Abs(Vector2.Dot(d, (pts[i + 1] - b).normalized)) < 0.1f;
                var end = corner ? b - d * Mathf.Min(R, len / 2f) : b;
                if ((end - start).sqrMagnitude > 0.0001f) g.Bar(start, end, width, height, col);
                if (corner)
                {
                    var d2 = (pts[i + 1] - b).normalized;
                    float r = Mathf.Min(R, len / 2f, (pts[i + 1] - b).magnitude / 2f);
                    var centre = b - d * r + d2 * r;
                    Vector2 prev = end;
                    for (int k = 1; k <= Steps; k++)
                    {
                        float t = k / (float)Steps * Mathf.PI / 2f;
                        var q = centre + (-d2 * Mathf.Cos(t) + d * Mathf.Sin(t)) * r;
                        g.Bar(prev, q, width, height, col);
                        prev = q;
                    }
                    start = prev;
                }
                else start = b;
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
                var d = Dir(GateRot + 90) * (s / 2f);
                ghost.Bar(p - d, p + d, 0.6f, 1.6f, col);
                return;
            }
            if (Row.mode == PlaceMode.Splitter)
            {
                // The placed fork's own shape, a whole tile across and low, with a dark outline so it
                // shows on grass.
                ghost.Box(Ghost.Ground(p, 0.275f), new Vector3(s, 0.55f, s), 0, col);
                ghost.Over.Square(p, s, ArrowEdge);
                // A fork has no sides of its own: it links to whatever meets it. On a building's
                // socket point, one arrow: blue into an entrance, red out of an exit.
                int beltDown = -1;
                if (forkOn >= 0) beltDown = Angle(BeltRun(forkBelt));
                // With no answer, or an empty one, the planner's own knowledge of the spot stands in.
                var forkArrows = GhostArrows.ForFork(linksKnown && planLinks.Count > 0 ? planLinks : null, beltDown, forkSocketSide, forkSocketFeeds);
                // One fork on its own shows the sides it could use; along a row they would pile up.
                foreach (var a in inRow ? forkArrows : GhostArrows.WithFreeSides(forkArrows)) DrawArrow(p, s, a);
                return;
            }
            // Unity's positive turn is clockwise from above, the same as the sim's rotation.
            ghost.Box(Ghost.Ground(p, 0.05f), new Vector3(s, 0.1f, s), Rot, col);
            // Towers are drawn at 70 percent in the world, so their ghost body matches; the belt merge
            // is a full tile so it always covers the belt under it.
            float k = Row.isTower ? 0.7f : Row.kind == "belt_merge" ? 1.34f : 1f;
            ghost.Box(Ghost.Ground(p, Row.height * 0.3f * k), new Vector3(s * 0.75f * k, Row.height * 0.6f * k, s * 0.75f * k), Rot, col);
            // Sockets: a green notch with an arrow going in where items enter, an orange notch with an
            // arrow going out where they leave, turned with the building. Without sides, a white
            // arrow shows which way it faces.
            foreach (var a in GhostArrows.ForBuilding(Row.inputs, Row.outputs, Rot, linksKnown ? planLinks : null)) DrawArrow(p, s, a);
            if (Row.inputs.Count == 0 && Row.outputs.Count == 0)
            {
                var f = Dir(Rot);
                ghost.Bar(p + f * (s * 0.5f), p + f * (s * 0.5f + 0.8f), 0.25f, 0.12f, new Color(1f, 1f, 1f, 0.8f));
            }
        }

        // A red arrow points in on every side that takes, a blue arrow points out on every side that gives.
        public static readonly Color InColor = new Color(0.92f, 0.18f, 0.15f, 0.95f), OutColor = new Color(0.2f, 0.45f, 1f, 0.95f);

        int RowSide(string side) => BarRow.Turned(side, Rot);

        // One socket at the middle of a side: a notch on the edge and an arrow (in or out).
        public void DrawSocket(Vector2 centre, float size, int angle, bool input) => DrawSocketOn(ghost, centre, size, angle, input);

        public static void DrawSocketOn(Ghost g, Vector2 centre, float size, int angle, bool input) => DrawSocketOn(g, centre, size, angle, input, input ? InColor : OutColor);

        // scale makes the whole arrow bigger; fat widens only its bars (the dark edge under an arrow).
        public static void DrawSocketOn(Ghost g, Vector2 centre, float size, int angle, bool input, Color col, float scale = 1f, float fat = 0f)
        {
            var d = Dir(angle);
            var edge = centre + d * (size / 2f);
            // The shaft from outside towards the edge (in) or from the edge outward (out), with a head.
            var far = edge + d * 1.6f * scale;
            g.Bar(edge, far, 0.3f * scale + fat, 0.3f, col);
            var tip = input ? edge + d * 0.15f : far;
            var back = (input ? d * 0.6f : -d * 0.6f) * scale;
            var side = new Vector2(-d.y, d.x) * 0.45f * scale;
            g.Bar(tip, tip + back + side, 0.26f * scale + fat, 0.3f, col);
            g.Bar(tip, tip + back - side, 0.26f * scale + fat, 0.3f, col);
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
                foreach (var b in run) if (b != piece) BeltBars(ghost, b, 0.7f, 0.4f, pale);
            }
            if (hit.kind == Picked.Kind.Building) ghost.Box(Ghost.Ground(hit.pos, 0.6f), new Vector3(hit.size, 1.2f, hit.size), 0, red);
            else if (isBelt && OneTile) BeltBars(ghost, new UiBelt { from = hit.from, to = hit.to }, 0.8f, 0.6f, red);
            else ghost.Bar(hit.from, hit.to, 0.8f, 0.6f, red);
            var check = Ask(game, new Remove { id = hit.id }, out _);
            string unit = OneTile ? "tile" : "straight";
            string name = hit.kind == Picked.Kind.Building ? (catalog.Row(hit.building.kind)?.label ?? hit.building.kind) : isBelt ? "belt " + unit : "wall";
            if (!check.ok) { CursorText = catalog.ReasonText(check.reason); CursorColor = UiKit.Bad; }
            else if (TargetIsBelt)
            {
                CursorText = ConfirmMode
                    ? "Take down this " + unit + ", or the whole run (" + run.Count + " " + unit + "s)"
                    : "Click: this " + unit + ". Shift click: the whole run (" + run.Count + " " + unit + "s)";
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
