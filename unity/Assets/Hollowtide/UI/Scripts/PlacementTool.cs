using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // What sits under the mouse on the ground, found from the state (no colliders needed).
    public struct Picked
    {
        public enum Kind { None, Building, Belt, Wall, Unit, Node, Hearthfire, Gap, Ruin, Trap }
        public Kind kind;
        public int id;
        public Vector2 pos;
        public float size;
        public UiBuilding building;
        public UiNode node;
        public Vector2 from, to;   // belts and walls

        // Extra reach in metres for a finger: a belt is one metre wide on the halved grid, too thin to
        // tap dead on, so on a phone a tap beside it still takes it. 0 with a mouse.
        public static float Reach;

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
                float half = (row != null ? row.size : PlacementTool.Tile) / 2f;
                if (Mathf.Abs(p.x - b.pos.x) <= half && Mathf.Abs(p.y - b.pos.y) <= half)
                    return new Picked { kind = Kind.Building, id = b.id, pos = b.pos, size = half * 2f, building = b };
            }
            float bestD = 0.55f + Reach;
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
            // A laid trap row (18 Nov): picked anywhere along its tiles.
            foreach (var tr in s.traps)
            {
                float d = Mathf.Max(0.01f, DistToSegment(p, tr.from, tr.to) - PlacementTool.Tile / 2f);
                if (d < bestD) { bestD = d; best = new Picked { kind = Kind.Trap, id = tr.id, from = tr.from, to = tr.to, pos = (tr.from + tr.to) / 2f }; }
            }
            // A wall ruin (sim rules 40): picked like a wall; a standing wall on the same edge wins.
            foreach (var r in s.wallRuins)
            {
                float d = DistToSegment(p, r.from, r.to) + 0.01f;
                if (d < bestD) { bestD = d; best = new Picked { kind = Kind.Ruin, id = r.id, from = r.from, to = r.to, pos = (r.from + r.to) / 2f }; }
            }
            var tile = PlacementTool.SnapPoint(p);
            foreach (var b in s.belts)
            {
                // A belt tile is picked anywhere on its tile, corners too.
                float d = PlacementTool.OnTile(b, tile) ? 0f
                    : Reach > 0f ? Mathf.Max(0.01f, DistToSegment(p, b.from, b.to) - PlacementTool.BeltWidth / 2f) : 1f;
                // A crossed tile holds two belts: the bridge is the one on top.
                if (d < bestD || (d == 0f && b.bridge)) { bestD = d; best = new Picked { kind = Kind.Belt, id = b.id, from = b.from, to = b.to, pos = (b.from + b.to) / 2f }; }
            }
            if (best.kind != Kind.None) return best;
            // Last, the drawn model when bigger than its footprint (17 Nov: what he sees is what he clicks): only a click that hit
            // no footprint, belt, wall or gap (Yassine could not take down a belt beside the base, 432c752 picked the base).
            if (BuildingBox.Drawn != null)
                foreach (var b in s.buildings)
                {
                    var row = catalog.Row(b.kind);
                    var box = BuildingBox.Of(b.id, b.pos, row != null ? row.size : PlacementTool.Tile);
                    if (BuildingBox.Holds(box.centre, box.side, p))
                        return b.id == s.hearthfire.id
                            ? new Picked { kind = Kind.Hearthfire, id = b.id, pos = b.pos, size = box.side }
                            : new Picked { kind = Kind.Building, id = b.id, pos = b.pos, size = box.side, building = b };
                }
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
        // One tile in world units, the sim's GameContent.TileSize. The UI cannot see the sim, so the
        // bridge sets it (like SnapPointRule) and the fake game sets one metre. 2 until the sim's grid is halved.
        public static float Tile = 2f;
        public static float WorldPerTile => Tile;   // for distances in words
        public const float BeltWidth = 0.9f;    // as the world draws a belt, in metres: one small tile wide
        public const float ForkSize = 1f;       // the square of a fork or merge, the world's BeltRenderer.ForkSize
        static Color Tint((float r, float g, float b, float a) t) => new Color(t.r, t.g, t.b, t.a);
        static readonly Color GreenGhost = Tint(GhostTint.Belt);
        // A water belt where the game says yes: blue, so "over water" reads at a glance (8 Nov).
        static readonly Color WaterGhost = new Color(0.3f, 0.6f, 1f, 0.55f);
        // The kind a belt command carries: null for the plain belt, the row's kind for any other (belt_water).
        string BeltKind => Row != null && Row.mode == PlaceMode.Belt && !Row.Traits.PlainBelt ? Row.kind : null;
        Color YesGhost => BeltKind != null ? WaterGhost : GreenGhost;
        static readonly Color RedGhost = Tint(GhostTint.Refused);
        static readonly Color BridgeGhost = Tint(GhostTint.Bridge);
        static readonly Color ElevatorGhost = Tint(GhostTint.Elevator);
        static readonly Color PlainGhost = new Color(0.95f, 0.95f, 0.85f, 0.4f);
        static readonly Color PendingGhost = new Color(1f, 0.85f, 0.3f, 0.35f);

        // Sent but not answered yet: drawn as a faint yellow shape so the click feels instant.
        // When the answer comes back it disappears; a refusal floats the reason over the spot.
        class Pending { public Vector2 a; public readonly List<Vector2> pts = new List<Vector2>(); public float size, height; public bool line; }
        readonly List<Pending> pending = new List<Pending>();

        readonly UiCatalog catalog;
        readonly Ghost ghost = new Ghost("PlacementGhost");
        // The real wall pieces under the wall ghost and the upgrade preview (HollowtideUI.MakeWallLook).
        public readonly WallLooks WallLooks = new WallLooks();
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
        // The price under the cursor as pictures and "have/need" (11 Nov): the building's cost, or the
        // line's bill. Empty when the tool in hand costs nothing.
        public readonly Dictionary<string, int> CursorBill = new Dictionary<string, int>();
        public Color CursorColor { get; private set; }
        // The spot in hand stands on a ramp (rules c67de2c5): the extra stone the ramp adds, null on the flat or before the game
        // answers. Already inside CursorBill. The bar's card and the price over the ghost show it as its own line.
        public Dictionary<string, int> SlopeExtra { get; private set; }
        // The top of the one building ghost in hand (world point): where its price floats. Null for a line, a row or no ghost.
        public Vector3? GhostTop { get; private set; }

        // Set when a click went through: the bridge or the HUD can show it.
        public System.Action<UiCommand, UiResult, Vector2> OnApplied;

        public PlacementTool(UiCatalog catalog) { this.catalog = catalog; }

        public bool Active => Row != null;

        public void Pick(BarRow row)
        {
            if (BarKeyMap.ToolAfter(Row, row) == null) { Cancel(); return; }
            Row = row; Dragging = false; pressing = false;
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

        public void Cancel() { gesture = null; lastSureText = null; Stamp = null; moveGroup = null; boxing = false; MovingId = 0; waypoints.Clear(); Row = null; Dragging = false; linePending = false; confirmRequested = false; routeFrom = 0; routeAskTo = 0; routed = false; routeNote = null; routeMark = null; usingRoad = false; roadReason = null; pressing = false; placedSome = false; CursorText = null; sweeping = false; PlaceHeld = false; heldLast = false; actedThisHold = false; ghost.Begin(); WallLooks.Begin(); DrawPending(); ghost.End(); WallLooks.End(); }

        // The Rotate button (R with a keyboard): a building turns a quarter, a line swaps its corner.
        public void Rotate()
        {
            if (Row == null) return;
            if (Row.mode == PlaceMode.Stamp) { TurnStamp(); return; }
            if (Row.mode == PlaceMode.Trap) { TrapFacingSet = ((TrapFacingSet >= 0 ? TrapFacingSet : TrapFacingShown) + 1) % 4; return; }   // clockwise from what shows
            if (Row.mode == PlaceMode.Belt && !linePending && !(ConfirmMode && Dragging)) Rotation = (Rotation + 90) % 360;
            else if (Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall)
            {
                cornerFlip = !cornerFlip;
                if (linePending && !routed && !usingRoad && pts.Count >= 2) { LinePoints(pts[0], pts[pts.Count - 1], cornerFlip, pts); TrimInside(lastState); BuildLineCommands(); }
            }
            else
            {
                // Over a belt the ghost had turned itself: R carries on from the turn it shows.
                if (fitRot >= 0 && Row.mode == PlaceMode.Point) { Rotation = fitRot; spliceByHand = true; }
                Rotation = (Rotation + 90) % 360;
            }
        }

        // Something was placed with this tool: the Cancel button then reads Done.
        public bool placedSome;

        // Touch screens: the tool aims at the middle of the screen, the finger only slides the map, and
        // the Place button calls Confirm. A line or a copy box takes two Places, one for each end.
        public bool ConfirmMode;
        bool linePending, confirmRequested;
        public void Confirm() => confirmRequested = true;
        // The Cancel button: a line or box with its first end fixed lets that end go, then the tool goes.
        public void CancelStep()
        {
            if (Dragging) { Dragging = false; boxing = false; waypoints.Clear(); return; }
            Cancel();
        }

        // Asks the game at once if it can; known is false when the game cannot say yet.
        static UiResult Ask(IUiGame game, UiCommand cmd, out bool known)
        {
            known = CheckMemo.TryCheck(game, cmd, out var r);   // the last answer for the same command while the game has none (15 Nov)
            return known ? r : UiResult.Ok;
        }

        void DrawPending()
        {
            foreach (var p in pending)
                if (p.line) { for (int i = 1; i < p.pts.Count; i++) ghost.Bar(p.pts[i - 1], p.pts[i], p.size, p.height, PendingGhost); }
                else ghost.Box(Ghost.Foot(p.a, p.size / 2f, p.height / 2f), new Vector3(p.size, p.height, p.size), 0, PendingGhost);
        }

        // Sends one command without waiting. The shape stays drawn until the answer arrives.
        // A click this tool keeps back (nothing goes to the game): noted once, with the words the player saw (13 Nov).
        // A red ghost of one building, a take down or a mend still goes out and the game's own refusal is logged there.
        public System.Action<string, Vector2?> OnRefused;   // a click blocked on screen: the refusal sound (14 Nov)
        void Blocked(IUiGame game, string tried, Vector2? at, string reason, string words)
        {
            game.NoteBlocked(tried, Row?.kind, at, string.IsNullOrEmpty(reason) ? "no_reason" : reason, words);
            OnRefused?.Invoke(reason, at);
        }

        string LineTool => Row != null && Row.mode == PlaceMode.Wall ? "PlaceWall" : "PlaceBelt";

        void SendNow(IUiGame game, UiCommand cmd, Vector2 at, Pending shape)
        {
            SendTracked(game, cmd, at, shape, rowEntry);
        }

        // The bridge sets these to Sim.SnapPoint and Sim.SnapBuilding so the ghost lands exactly
        // where the sim will put it. The defaults follow the same rule: a point on its tile's
        // centre, a building with an even number of tiles on a tile corner.
        public static System.Func<Vector2, Vector2> SnapPointRule;
        public static System.Func<Vector2, float, Vector2> SnapBuildingRule;

        // A wall end sits where tile corners meet, the same spot a 2 by 2 building centres on.
        static Vector2 SnapWall(Vector2 p) => SnapBuilding(p, Tile * 2f);

        // A gate is one tile edge: the middle of the edge nearest p, north to south at rotation 0 and
        // 180, east to west at 90 and 270, so both its ends land on tile corners.
        // On a wall it takes that wall's edge and runs along it, whichever way R turned it.
        Vector2 GateSpot(Vector2 p, UiState s)
        {
            gateRot = -1;
            gateEdges.Clear();
            foreach (var w in s.walls) if (!w.kind.StartsWith("gate")) gateEdges.Add((w.from.x, w.from.y, w.to.x, w.to.y));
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
            : new Vector2(TilePlan.Centre(p.x, Tile), TilePlan.Centre(p.y, Tile));

        public static Vector2 SnapBuilding(Vector2 p, float size)
        {
            if (SnapBuildingRule != null) return SnapBuildingRule(p, size);
            return Mathf.RoundToInt(size / Tile) % 2 == 1 ? SnapPoint(p) : new Vector2(TilePlan.Corner(p.x, Tile), TilePlan.Corner(p.y, Tile));
        }

        // Start, optional corner, end. The longer side goes first unless R flipped it.
        public static List<Vector2> LinePoints(Vector2 a, Vector2 b, bool flip, List<Vector2> into)
        {
            into.Clear();
            foreach (var (x, y) in TilePlan.Line(a.x, a.y, b.x, b.y, flip, Tile)) into.Add(new Vector2(x, y));
            return into;
        }

        static float Length(List<Vector2> pts)
        {
            float l = 0; for (int i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).magnitude; return l;
        }

        readonly List<Vector2> pts = new List<Vector2>();
        readonly List<UiCommand> cmds = new List<UiCommand>();

        // One frame. ground is where the mouse ray meets the ground, null when it misses.
        UiState lastState;   // for a corner swap between frames

        // The pile as last seen, for cost words that say when blocks fill in for stone.
        int PileNow(string item) => lastState != null ? lastState.Pile(item) : 0;

        // No tool in hand (14 Nov, shots 08p: the dusk shrink never showed, Update only runs with a tool): the build circle's
        // slide and its words still play, and what was sent still draws until the game answers.
        public void IdleFrame(IUiGame game)
        {
            lastState = game.State;
            ghost.Begin(); WallLooks.Begin(); WorksAt = null;   // FTT-509: the line to the node is drawn again each frame
            DrawPending();
            WatchReach(game.State);
            if (ReachShowing && game.State.buildCircles.Count > 0) Ring(game.State.buildCircles[0].pos, ShownReach, ReachChangeColor);
            ghost.End(); WallLooks.End();
        }

        public void Update(UiInput input, Vector2? ground, IUiGame game)
        {
            lastState = game.State;
            ghost.Begin(); WallLooks.Begin(); WorksAt = null;   // FTT-509: the line to the node is drawn again each frame
            DrawPending();
            CursorText = null;
            CursorBill.Clear();
            SlopeExtra = null; GhostTop = null;
            StartLit = 0; EndLit = 0;
            WatchReach(game.State);
            if (Row == null)
            {
                // The shrink at dusk and the growth at dawn show even with no tool in hand.
                if (ReachShowing && game.State.buildCircles.Count > 0) Ring(game.State.buildCircles[0].pos, ShownReach, ReachChangeColor);
                ghost.End(); WallLooks.End(); return;
            }
            if ((Row.mode == PlaceMode.Point || Row.mode == PlaceMode.Gate) && !Row.costIsPerMetre)
                foreach (var kv in Row.cost) CursorBill[kv.Key] = kv.Value;
            if (input.rightDown && Dragging && Row.mode == PlaceMode.Belt && ground != null) { AddWaypoint(ground.Value); input.rightDown = false; }
            if (input.cancel || (input.rightDown && !input.overUi)) { Cancel(); return; }
            if (input.rotate) Rotate();
            DrawBuildCircles(game.State);
            if (ground == null) { ghost.End(); WallLooks.End(); return; }
            var p = Row.mode == PlaceMode.Wall ? SnapWall(ground.Value) : SnapPoint(ground.Value);
            var state = game.State;

            if (Row.mode == PlaceMode.Dismantle) { DismantleFrame(input, ground.Value, game); ghost.End(); WallLooks.End(); return; }
            if (Row.mode == PlaceMode.Repair) { RepairFrame(input, ground.Value, game); ghost.End(); WallLooks.End(); return; }
            if (Row.mode == PlaceMode.UpgradeBelts) { UpgradeBeltsFrame(input, ground.Value, game); ghost.End(); WallLooks.End(); return; }
            if (Row.mode == PlaceMode.Stamp) { StampFrame(input, ground.Value, game); ghost.End(); WallLooks.End(); return; }

            if (Row.mode == PlaceMode.Trap) { TrapFrame(input, ground.Value, game); ghost.End(); WallLooks.End(); return; }

            bool isLine = Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall;
            if (isLine)
            {
                LineFrame(input, ground.Value, p, game);
                ghost.End(); WallLooks.End();
                return;
            }

            // Forks and towers: a click lays one, a drag lays a row, both on release.
            if (DrawsRow) { RowFrame(input, ground.Value, game); ghost.End(); WallLooks.End(); return; }

            PointFrame(input, ground.Value, game);
            ghost.End(); WallLooks.End();
        }

        // One building on one spot: its ghost and words, and a click sends it.
        void PointFrame(UiInput input, Vector2 g, IUiGame game)
        {
            var p = PointSpot(g, game);
            UiCommand cmd = PointCommand(p);
            bool place = ConfirmMode ? confirmRequested : input.leftDown && !input.overUi;
            confirmRequested = false;
            if (CapFrame(p, place, game)) return;
            ShowSpot(p, cmd, game); MarkGatherSpots(p, game);
            if (!place) return;
            if (cmd is PlaceWall gw) { var w = new Pending { line = true, size = 0.6f, height = 1.6f }; w.pts.Add(gw.from); w.pts.Add(gw.to); SendNow(game, cmd, p, w); }
            else SendNow(game, cmd, p, new Pending { a = p, size = Row.size, height = Row.height * 0.6f });
            if (MovingId != 0) Cancel();   // one move, then hands free
        }

        // At its cap (rules 109; 23 Nov, camp-cap: "red the whole time and say 4/4"): no question to the game, a click places nothing.
        // True when the kind is at its cap and this frame is done.
        bool CapFrame(Vector2 p, bool place, IUiGame game)
        {
            if (MovingId != 0 || !game.State.buildCaps.TryGetValue(Row.kind, out var cap) || !cap.Full) return false;
            DrawPointGhost(p, RedGhost);
            GhostTop = Ghost.Foot(p, Row.size / 2f, Row.height + 0.4f);
            CursorText = ReasonWords.CapGhost(Row.label, cap.have, cap.cap, cap.next); CursorColor = UiKit.Bad;
            if (place) OnCapRefused?.Invoke(Row.kind, ReasonWords.CapFull(cap.have, cap.cap, cap.next));
            return true;
        }

        // A click with a kind at its cap: its kind and the words ("4 of 4 built, grow the fire for more"). HollowtideUI says them.
        public static System.Action<string, string> OnCapRefused;

        // ----- drag to lay a row, one per tile -----
        // Same gesture as the belt: press, drag, and nothing is laid before the button lifts. The
        // ghosts show every spot, red where the game refuses it
        // or the pile runs out; those are skipped and the rest are laid. A click with no drag lays one.
        public bool DrawsRow => Row != null && MovingId == 0 && !ConfirmMode && (Row.mode == PlaceMode.Junction || (Row.mode == PlaceMode.Point && Row.isTower));
        bool inRow;
        string rowWhy;   // the game's code for the first spot it refused, for a blocked click's note
        Vector2 rowFrom, rowTo;
        readonly Dictionary<string, int> rowSpent = new Dictionary<string, int>();
        readonly List<(UiCommand cmd, Vector2 p)> rowLay = new List<(UiCommand, Vector2)>();

        void RowFrame(UiInput input, Vector2 g, IUiGame game)
        {
            if (input.leftDown && !input.overUi) { pressing = true; drawn = false; pressScreen = input.mouse; rowFrom = g; }
            if (pressing && !drawn && input.leftHeld && (input.mouse - pressScreen).magnitude > 12f) { drawn = true; Dragging = true; }
            if (pressing) rowTo = g;
            bool released = pressing && (input.leftUp || !input.leftHeld);
            bool held = pressing;
            var from = held ? rowFrom : g;
            PlanRow(from, held && drawn ? rowTo : from, game, !held);
            if (released)
            {
                pressing = false; Dragging = false;
                if (rowLay.Count == 0) Blocked(game, "PlaceBuilding", SnapBuilding(rowFrom, Row.size), rowWhy, CursorText);
                LayRow(game);
            }
        }

        // Draws every spot from a to b and notes in rowLay what would be laid.
        void PlanRow(Vector2 a, Vector2 b, IUiGame game, bool hovering)
        {
            rowLay.Clear(); rowSpent.Clear(); rowWhy = null;
            var first = PointSpot(a, game);
            float step = Mathf.Max(Tile, Row.size);   // a row of 2 by 2 towers steps two tiles
            var spots = RowPlan.Dragged(first.x, first.y, a.x, a.y, b.x, b.y, step);
            if (spots.Count == 1)
            {
                var one = PointCommand(first);
                ShowSpot(first, one, game);
                var oneCheck = Ask(game, one, out bool known);
                if (oneCheck.ok || !known) rowLay.Add((one, first));
                else rowWhy = oneCheck.reason;
                if (hovering && CursorColor != UiKit.Bad) CursorText += ". Drag for a row";
                return;
            }
            var cost = new Dictionary<string, int>(Row.cost);
            var pile = game.State;
            string skipWhy = null; int skipped = 0;
            Vector2 before = first; bool seen = false;
            inRow = true;
            foreach (var (x, y) in spots)
            {
                var q = PointSpot(new Vector2(x, y), game);
                if (seen && (q - before).sqrMagnitude < 0.01f) continue;   // two spots snapped to one point
                before = q; seen = true;
                var cmd = PointCommand(q);
                var check = AskSpot(cmd, game, out bool sure);
                bool yes = !sure || check.ok;
                if (!yes) { skipWhy ??= catalog.ReasonText(check.reason).ToLower(); rowWhy ??= check.reason; }
                if (yes && !RowPlan.Pay(rowSpent, cost, k => pile.Pile(k), out string missing))
                {
                    yes = false;
                    skipWhy ??= "not enough " + catalog.ItemName(missing);
                    rowWhy ??= "not_enough_" + missing;
                }
                if (yes) rowLay.Add((cmd, q));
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

        // ----- a trap row (stake trap, 17 Nov) -----
        // Press on a tile and drag: a straight row of up to 4 tiles, the way the drag went furthest. One PlaceTrap goes on
        // release from the first tile to the last; the game's Check colours the whole row and its reason says why not.
        // The drag's own reach (18 Nov, Yassine: drop a whole line, not only 4 tiles). The game says how long a row may be:
        // a longer one comes back too_long and the ghost turns red with its words.
        public const int TrapMaxTiles = 64;
        Vector2 trapPressed;
        // The way he set with R (-1: not yet, the default away from the base applies), and the way the ghost shows now.
        public int TrapFacingSet { get; private set; } = -1;
        public int TrapFacingShown { get; private set; }
        readonly List<string> skipWords = new List<string>();
        readonly List<Vector2> trapTiles = new List<Vector2>();

        void TrapFrame(UiInput input, Vector2 g, IUiGame game)
        {
            if (input.leftDown && !input.overUi) { pressing = true; trapPressed = g; }
            var first = SnapPoint(pressing ? trapPressed : g);
            var last = pressing ? g + first - trapPressed : first;
            trapTiles.Clear();
            foreach (var (x, y) in RowPlan.Spots(first.x, first.y, last.x, last.y, Tile, TrapMaxTiles)) trapTiles.Add(new Vector2(x, y));
            // Away from the base square to the row by default (sim TrapFacingAway); R turns it a quarter from there.
            var hf = game.State.hearthfire.pos;
            // Once he has turned it with R, his way is kept for the whole drag and the next traps, whatever the row's direction
            // (18 Nov evening, Yassine: it changed by itself on a long drag); only before any R does the default apply.
            int facing = TrapFacingSet >= 0 ? TrapFacingSet : SideMath.TrapAway(trapTiles[0].x, trapTiles[0].y, trapTiles[trapTiles.Count - 1].x, trapTiles[trapTiles.Count - 1].y, hf.x, hf.y);
            TrapFacingShown = facing;
            var cmd = new PlaceTrap { kind = Row.kind, from = trapTiles[0], to = trapTiles[trapTiles.Count - 1], facing = facing };
            var check = Ask(game, cmd, out bool sure);
            var col = SpotColor(sure, check.ok);
            // A low base and stakes leaning the way they point (18 Nov, Yassine: R turns them, four ways, as for belts).
            // Each tile its own colour (sim LineTiles): the free ones lay, the skipped ones red with their reason in the words.
            skipWords.Clear();
            int skippedN = 0;
            for (int i = 0; i < trapTiles.Count; i++)
            {
                var t = trapTiles[i];
                bool skipped = check.lineTiles != null && i < check.lineTiles.Count && check.lineTiles[i].Blocked;
                string st = skipped ? check.lineTiles[i].status : null;
                var tc = skipped ? SpotColor(true, false) : col;
                if (skipped) { skippedN++; if (!skipWords.Contains(st)) skipWords.Add(st); }
                // The base lies on the ground like a belt tile, on a ramp too (22 Nov, ghostground: flat at the tile's highest point, 36 cm up).
                ghost.Tile(t, 0, new Vector3(Tile * 0.9f, 0.16f, Tile * 0.9f), 0.08f, tc); Stakes(ghost, t, facing, tc);
            }
            var mid = (trapTiles[0] + trapTiles[trapTiles.Count - 1]) / 2f;
            DrawSocketOn(ghost.Over, mid, Tile, SideMath.SimToAngle(facing), false, NeutralMark, 0.9f);
            if (!sure) { CursorText = "Checking..."; CursorColor = UiKit.TextDim; }
            else if (check.ok)
            {
                int laid = trapTiles.Count - skippedN;
                CursorText = laid + " tile" + (laid == 1 ? "" : "s") + " of " + Row.label.ToLower() + Priced(check.cost ?? TrapCost(laid)) + TrapPlan.Skipped(trapTiles.Count - laid, skipWords.ConvertAll(catalog.ReasonText)) + (pressing ? "" : ". Drag for a line");
                CursorColor = UiKit.Text;
            }
            else { CursorText = catalog.ReasonText(check.reason); CursorColor = UiKit.Bad; }
            if (pressing && (input.leftUp || !input.leftHeld))
            {
                pressing = false;
                if (sure && !check.ok) { Blocked(game, "PlaceTrap", trapTiles[0], check.reason, CursorText); return; }
                var shape = new Pending { a = trapTiles[0], size = Tile * 0.9f, height = Row.height, line = trapTiles.Count > 1 };
                shape.pts.AddRange(trapTiles);
                SendNow(game, cmd, trapTiles[0], shape);
            }
        }

        // Three stakes on a tile, leaning towards side facing, for the ghost and a laid trap's arrow.
        public static void Stakes(Ghost g, Vector2 tile, int facing, Color col)
        {
            var a = SideMath.SimToAngle(facing) * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var across = new Vector2(-d.y, d.x);
            for (int i = -1; i <= 1; i++) g.Stake(tile + across * (i * Tile * 0.28f) - d * (Tile * 0.2f), d, 1.1f, 0.14f, 40f, col);
        }

        // The price of n tiles from the bar row's per tile cost, while the game's answer has none.
        Dictionary<string, int> TrapCost(int n)
        {
            var d = new Dictionary<string, int>();
            foreach (var kv in Row.cost) d[kv.Key] = kv.Value * n;
            return d;
        }

        // ----- belts and walls -----
        // A drag draws by hand (snapped to straight lines and right angles). With the belt, two taps
        // (a building that gives, then one that takes) ask the game for the shortest route instead.
        // With a mouse a drawn line is built on release, a proposed one with a click on it or Enter.
        // On touch Place fixes the start at the middle of the screen, the finger slides the map, and
        // Place again fixes the end; the same tile twice is one belt piece.
        bool pressing, drawn;
        Vector2 pressScreen, pressGround;
        int routeFrom;                 // building id picked first, 0 when none
        bool routed;                   // pts hold a route the game proposed
        string routeNote;              // the game's reason when it could not route
        Vector2? routeMark;            // where the taken output's belt is, for "put a junction on its belt"
        readonly List<UiSocket> sockets = new List<UiSocket>();
        public bool Proposed => routed && linePending;
        int routeAskTo;                // the second building, while the game is still planning the route
        int routedFrom, routedTo;      // the two buildings of the proposed route, kept green until it is laid or cancelled
        float routeAskSince;

        // The belt's start building, filled bright green over its whole footprint and ringed, so it reads apart from
        // the blue output outline and the pale ghosts (13 Nov, Yassine). Shots read StartLit.
        public static readonly Color StartGreen = new Color(0.25f, 1f, 0.35f, 0.6f);
        public int StartLit { get; private set; }
        public int EndLit { get; private set; }   // the same green on the building under the pointer while dragging: the belt goes into it
        void LightStart(UiState s, int id) { StartLit = id; LightGreen(s, id); }
        void LightGreen(UiState s, int id)
        {
            Vector2 at; float size;
            if (id == s.hearthfire.id) { at = s.hearthfire.pos; size = 4f; }   // Picked's Hearthfire size
            else
            {
                var b = s.buildings.Find(x => x.id == id);
                if (b == null) return;
                var row = catalog.Row(b.kind);
                at = b.pos; size = row != null ? row.size : Tile;
            }
            Ghost.Floor = Ghost.FootHeight(at, size / 2f);
            ghost.Over.Box(Ghost.Ground(at, 0.35f), new Vector3(size + 0.3f, 0.5f, size + 0.3f), 0f, StartGreen);
            ghost.Square(at, size + 0.7f, StartGreen);
            Ghost.Floor = null;
        }

        // One end of a hand drawn line. id is the building on its tile, 0 when none.
        struct End { public Vector2 p; public int id; }
        End dragFrom, dragTo;
        Vector2 pressRaw;
        readonly List<Vector2> roadBuf = new List<Vector2>();
        bool usingRoad;          // pts hold the road the game found round something in the way
        string roadReason;       // why the game found no road, when the hand line is refused

        End EndAt(Vector2 raw, Vector2 snapped, IUiGame game) => Row.mode == PlaceMode.Belt ? TileEnd(raw, game) : new End { p = snapped };

        // A belt end is the tile under the cursor, and nothing glues: the game works out
        // what the tile holds. id is the building there, for the words.
        End TileEnd(Vector2 raw, IUiGame game)
        {
            var s = game.State;
            var q = SnapPoint(raw);
            var hit = Picked.At(s, q, catalog, false);
            int id = hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire ? hit.id : 0;
            q = ToDoor(q, raw, id, s);
            return new End { p = q, id = id };
        }

        // The line that follows the mouse ends where the pointer is; when that end moved to a door (ToDoor), the line ends there
        // too (19 Nov, shots 08m: it still ended on the wall tile), its last leg going straight in through the door.
        void EndOnDoor()
        {
            if (!snapDoor.HasValue || pts.Count < 2) return;
            var end = dragTo.p;
            if ((pts[pts.Count - 1] - end).sqrMagnitude < 0.01f) return;
            var prev = pts[pts.Count - 2];
            pts[pts.Count - 1] = end;
            bool upDown = Mathf.Abs(end.x - snapDoor.Value.x) < 0.01f;   // a north or south door: come in along y
            var corner = upDown ? new Vector2(end.x, prev.y) : new Vector2(prev.x, end.y);
            if ((corner - prev).sqrMagnitude > 0.01f && (corner - end).sqrMagnitude > 0.01f) pts.Insert(pts.Count - 1, corner);
        }

        // The base's doors are friendly, not a trap (18 Nov, sim no_door): a belt end on a wall tile of a building with doors, or on
        // the tile just outside one, moves to the nearest door of it (inside or outside as it was), and that door is drawn big.
        Vector2? snapDoor;
        static Vector2 DoorDir(int side) => side == 0 ? Vector2.up : side == 1 ? Vector2.right : side == 2 ? Vector2.down : Vector2.left;
        Vector2 ToDoor(Vector2 q, Vector2 raw, int id, UiState s)
        {
            snapDoor = null;
            if (s.doors == null || s.doors.Count == 0) return q;
            int near = id; bool outside = false;
            if (near != 0 && !s.doors.Exists(d => d.building == near)) near = 0;   // a building with no doors: look beside it
            if (near == 0)
                foreach (var d4 in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left })
                {
                    var h4 = Picked.At(s, q + d4 * Tile, catalog, false);
                    if ((h4.kind == Picked.Kind.Building || h4.kind == Picked.Kind.Hearthfire) && s.doors.Exists(d => d.building == h4.id)) { near = h4.id; outside = true; break; }
                }
            if (near == 0) return q;
            UiDoor best = null; float bd = float.MaxValue;
            foreach (var d in s.doors)
            {
                if (d.building != near) continue;
                var at = d.pos + DoorDir(d.side) * (outside ? Tile / 2f : -Tile / 2f);
                if ((at - q).sqrMagnitude < 0.01f) { snapDoor = d.pos; return q; }   // already on a door
                float dd = (at - raw).sqrMagnitude;
                if (dd < bd) { bd = dd; best = d; }
            }
            if (best == null) return q;
            snapDoor = best.pos;
            return best.pos + DoorDir(best.side) * (outside ? Tile / 2f : -Tile / 2f);
        }

        bool SameTile => Row.mode == PlaceMode.Belt && (dragFrom.p - dragTo.p).sqrMagnitude < 0.01f;

        // ----- belts: a drag is a start and an end -----
        // The ghost is the game's road between them (RouteBeltPoints: fewest bends), never the
        // finger's path. A right click while dragging (on a
        // phone, a second finger) drops a waypoint for a deliberate detour: the road goes start,
        // waypoint, end. Moving back shortens the road, and nothing is laid before the button or
        // finger lifts. Until the game answers, an L stands in.
        readonly List<Vector2> waypoints = new List<Vector2>();
        readonly List<Vector2> leg = new List<Vector2>();
        bool roadKnown;          // every leg came from the game
        bool roadTurned;         // the game's road runs against the drag
        string roadRefusal;      // the game's reason when a leg has no road

        // A line shorter than one tile lays nothing: said, and noted as a blocked click.
        void ShortLine(IUiGame game, Vector2 at)
        {
            const string words = "Nothing laid: the line is shorter than a tile";   // never a silent no (9 Nov)
            OnStampDone?.Invoke(words);
            Blocked(game, LineTool, at, "too_short", words);
        }

        public void AddWaypoint(Vector2 ground)
        {
            var w = SnapPoint(ground);
            // A mouse drag: a hard corner in the sketch, kept when going back (13 Nov).
            if (!ConfirmMode && gesture != null && Row != null && Row.mode == PlaceMode.Belt) { gesture.Bend((w.x, w.y)); return; }
            if (waypoints.Count == 0 || (waypoints[waypoints.Count - 1] - w).sqrMagnitude > 0.01f) waypoints.Add(w);
        }
        public int WaypointCount => waypoints.Count;

        void RoadPoints(IUiGame game, List<Vector2> into)
        {
            into.Clear(); roadKnown = true; roadRefusal = null; roadTurned = false;
            // Guided steps are free since 12 Nov (Yassine: "let me build whatever I want"): a belt step shows the
            // normal route ghost, no fixed line.
            // A mouse drag: BeltGesture makes the line, the same code the HisBuilds suite runs (14 Nov).
            if (Row.mode == PlaceMode.Belt && gesture != null && gesture.Pressed)
            {
                var line = gesture.Line();
                crossed.Clear(); crossed.AddRange(gesture.LastCells);
                foreach (var q in line.points) into.Add(new Vector2(q.x, q.y));
                roadWay = line.how;
                if (line.refusal != null && line.refusal != "unchecked" && line.refusal != "not_mapped") roadRefusal = line.refusal;
                if (line.how == "no route: one bend") roadKnown = false;
                Straighten(into);
                return;
            }
            roadWay = Row.mode != PlaceMode.Belt ? "line" : ConfirmMode ? "touch: start and end" : "no drawn tiles";
            stops.Clear(); stops.Add(dragFrom.p); stops.AddRange(waypoints); stops.Add(dragTo.p);
            bool intoBuilding = Row.mode == PlaceMode.Belt && dragTo.id != 0 && dragTo.id != dragFrom.id;
            // Building to building with no bend points (13 Nov): the game's route between the two, out of a free output into a free input.
            if (intoBuilding && dragFrom.id != 0 && waypoints.Count == 0)
            {
                if (game.TryRouteBelt(dragFrom.id, dragTo.id, leg, out string bothWhy) && leg.Count >= 2) { into.AddRange(leg); Straighten(into); return; }
                if (bothWhy != "unchecked") roadRefusal ??= bothWhy;
                roadKnown = false;
                LinePoints(stops[0], stops[1], cornerFlip, leg); into.AddRange(leg); Straighten(into);
                return;
            }
            for (int i = 1; i < stops.Count; i++)
            {
                // The last leg ends ON a building: the game's belt into it (not mapped yet: the point to point road).
                if (i == stops.Count - 1 && intoBuilding && !(i == 1 && dragFrom.id != 0))
                {
                    bool inOk = game.TryRouteIn(stops[i - 1], dragTo.id, leg, out string inWhy) && leg.Count >= 2;
                    if (inOk) { foreach (var q in leg) into.Add(q); continue; }
                    if (inWhy != "not_mapped")
                    {
                        if (inWhy != "unchecked") roadRefusal ??= inWhy;
                        roadKnown = false;
                        LinePoints(stops[i - 1], stops[i], cornerFlip, leg);
                        foreach (var q in leg) into.Add(q);
                        continue;
                    }
                }
                // Pressed ON a building (13 Nov, Yassine): the first leg is the game's belt out of it, to wherever the drag
                // ends, joining a belt there. Not mapped yet: the point to point road as before.
                if (i == 1 && dragFrom.id != 0 && Row.mode == PlaceMode.Belt)
                {
                    bool outOk = game.TryRouteOut(dragFrom.id, stops[1], leg, out string outWhy) && leg.Count >= 2;
                    if (outOk) { foreach (var q in leg) into.Add(q); continue; }
                    if (outWhy != "not_mapped")
                    {
                        if (outWhy != "unchecked") roadRefusal ??= outWhy;
                        roadKnown = false;
                        LinePoints(stops[0], stops[1], cornerFlip, leg);
                        foreach (var q in leg) into.Add(q);
                        continue;
                    }
                }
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
                // Stand-in: one bend.
                LinePoints(stops[i - 1], stops[i], cornerFlip, leg);
                foreach (var q in leg) into.Add(q);
            }
            Straighten(into);
        }

        readonly List<Vector2> stops = new List<Vector2>();

        // ----- a belt that follows the mouse (13 Nov, Yassine) -----
        // The tiles the pointer crossed, in tile steps from the press. The belt is that path with its bends; only the tiles
        // the game refuses (its per tile answer, else the one tile it names) are rerouted, each run between the good tiles
        // on either side (PathPlan.Legs). A straight flick from a building onto another is routed whole (TryRouteBelt).
        readonly List<(int x, int y)> crossed = new List<(int x, int y)>();   // the sketch's tiles now
        string roadWay;   // how the last belt line was made, for the log line when it is sent (13 Nov: his corners went missing)
        public string lastCutWords;   // the last "Laid N of M tiles" toast, for shots
        BeltGesture gesture;   // the drawn belt of this drag (null on touch and for walls)
        (int x, int y) restCell; float restSince;       // the tile the pointer rests on, and since when
        Vector2 crossOrigin;
        (int x, int y) CellOf(Vector2 q) => (Mathf.RoundToInt((q.x - crossOrigin.x) / Tile), Mathf.RoundToInt((q.y - crossOrigin.y) / Tile));
        Vector2 CentreOf((int x, int y) c) => crossOrigin + new Vector2(c.x, c.y) * Tile;
        public int CrossedCount => crossed.Count;   // shots

        // A drawn belt says which building it was pressed and released on, 0 for open ground or a belt (13 Nov, sim
        // PressedOn and ReleasedOn): a press beside a building then never joins it. The two-tap route leaves them null.
        void MarkEnds(PlaceBelt belt)
        {
            if (belt == null || Row == null || Row.mode != PlaceMode.Belt) return;
            belt.pressedOn = dragFrom.id;
            belt.releasedOn = dragTo.id;
        }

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

        // ----- one belt tile at a time (PlaceBeltPiece) -----
        static int SideOf(Vector2 d) => SideMath.SideOf(d.x, d.y);
        public static Vector2 SideVec(int side) { var d = SideMath.Step(side); return new Vector2(d.x, d.y); }

        // Where the click's piece starts and which way it runs, from the same rules as before: carry
        // on from the open belt end it touches, feed into a belt's open start, leave a free output
        // socket it stands at, or point the way R turned it.
        PlaceBeltPiece PieceAt(Vector2 q, IUiGame game)
        {
            return new PlaceBeltPiece { pos = q, toSide = TilePlan.PieceSide(Around(q, game), SideOf(Facing2(Rotation))), kind = BeltKind };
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
                if ((b.pos - q).sqrMagnitude > 25f || ContentData.Traits(b.kind).FreeJunction) continue;
                if (!game.TrySockets(b.id, entrySockets)) continue;
                foreach (var so in entrySockets)
                {
                    if (!so.free || (so.pos + Dir(so.angle) * (Tile / 2f) - q).sqrMagnitude >= 0.01f) continue;
                    int side = SideMath.AngleToSim(so.angle + 180);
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
            TilePlan.PieceSide(Around(piece.pos, game), piece.toSide, out int endSide);
            if (endSide >= 0)
            {
                var turn = new PlaceBelt { kind = piece.kind };
                turn.points.Add(piece.pos + SideVec(endSide) * Tile); turn.points.Add(piece.pos);
                var line = new Pending { line = true, size = Row.size, height = 0.25f };
                line.pts.AddRange(turn.points);
                SendNow(game, turn, piece.pos, line);
                return;
            }
            var shape = new Pending { line = true, size = Row.size, height = 0.25f };
            shape.pts.Add(piece.pos - SideVec(piece.toSide) * (Tile / 2f)); shape.pts.Add(piece.pos + SideVec(piece.toSide) * (Tile / 2f));
            SendNow(game, piece, piece.pos, shape);
        }

        // A junction with a front (belt_overflow, 8 Nov): south at rotation 0, the side a maker gives out of, turned clockwise by R.
        bool HasFront => Row != null && Row.Traits.TurnsWithR;   // the filter and the watcher too (17 Nov)
        public static readonly Color FrontGold = new Color(1f, 0.8f, 0.25f, 0.95f);
        public static readonly Color FlowChevron = new Color(0.62f, 0.44f, 0.28f, 0.55f);   // the belt's wood, a little lighter: the way it runs
        readonly List<BeltFlowPlan.Piece> flowPieces = new List<BeltFlowPlan.Piece>();
        readonly List<UiBelt> flowBelts = new List<UiBelt>();

        // A small thin chevron on the ground at c pointing along dir: the way a belt runs.
        public static void Chevron(Ghost g, Vector2 c, Vector2 dir, Color col)
        {
            var side = new Vector2(-dir.y, dir.x) * 0.32f;
            var back = -dir * 0.32f;
            var tip = c + dir * 0.16f;
            g.Bar(tip, tip + back + side, 0.09f, 0.12f, col);
            g.Bar(tip, tip + back - side, 0.09f, 0.12f, col);
        }

        static readonly Color ChangedGhost = new Color(0.75f, 1f, 0.75f, 0.4f);
        static readonly Color ReplaceGhost = new Color(1f, 0.8f, 0.25f, 0.55f);   // a line tile over a belt already there (13 Nov)

        // The piece as the game will draw it: every tile it adds (green, red when refused) and every
        // old tile whose look changes (pale), each in its final shape, straight, curved or capped.
        void ShowPiece(IUiGame game, PlaceBeltPiece piece)
        {
            var r = Ask(game, piece, out bool known);
            var col = !known ? PlainGhost : r.ok ? YesGhost : RedGhost;
            if (known && r.tiles != null && r.tiles.Count > 0)
                foreach (var tile in r.tiles) DrawTile(ghost, tile, Row.size, 0.25f, tile.isNew ? col : (r.ok ? ChangedGhost : col));
            else
                DrawTile(ghost, new UiTile { pos = piece.pos, fromSide = (piece.toSide + 2) % 4, toSide = piece.toSide, isNew = true }, Row.size, 0.25f, col);
            // The arrow head on the last new tile, the way its items leave it.
            var head = new UiTile { pos = piece.pos, toSide = piece.toSide };
            if (known && r.tiles != null) foreach (var tile in r.tiles) if (tile.isNew) head = tile;
            FlowHead(head.pos + SideVec(head.toSide) * (Tile / 2f), head.pos);
            CursorText = r.ok ? LineCostText(1f, 1f) + BridgeWords(r) : catalog.ReasonText(r.reason);
            CursorColor = r.ok ? UiKit.Text : UiKit.Bad;
            if (r.ok) DrawBridges(r);
            else MarkNoCross(r);
        }

        // The tiles the game will lay as bridges, over the line and the belt they cross.
        void DrawBridges(UiResult r)
        {
            if (r.bridges == null) return;
            foreach (var c in r.bridges) ghost.Over.Box(Ghost.Ground(c, 0.3f), new Vector3(Tile * 0.7f, 0.25f, Tile * 0.7f), 0f, BridgeGhost);
        }

        string BridgeWords(UiResult r)
        {
            string words = catalog.Words.Bridges(r.bridges != null ? r.bridges.Count : 0, r.bridgeCost);
            string lifts = catalog.Words.Elevators(r.elevators, r.elevatorUp, r.elevatorCost);   // FTT-385: the elevators of a line across a cliff
            if (lifts.Length > 0) words = words.Length > 0 ? words + ". " + lifts : lifts;
            return words.Length > 0 ? ". " + words : "";
        }

        // A belt's refusal in words: an elevator's reads its numbers from the row the game sent (FTT-385), the others are the plain table.
        string BeltRefusal(UiResult r)
        {
            string t = catalog.Words.ElevatorRefused(r.reason, r.elevatorLevel, r.elevatorMaxRise);
            return string.IsNullOrEmpty(t) ? ReasonWords.NoReason : t;
        }

        // The tile the game refused to cross, in red over everything.
        void MarkNoCross(UiResult r)
        {
            if (r.reason == "no_cross" && r.crossAt is Vector2 at) MarkTile(at);
            else if (!r.ok && r.refusedAt is Vector2 rt) MarkTile(rt);   // the tree, cliff or building the belt met (sim d264560)
        }

        void MarkTile(Vector2 q) => ghost.Over.Box(Ghost.Ground(q, 0.3f), new Vector3(Tile, 0.25f, Tile), 0f, CrossingGhost);

        // A tile centred on its point: from the middle of the side items come in to the middle of
        // the side they leave by, a quarter circle when those sides are not opposite, a half tile
        // with a small cap at an open end.
        public static void DrawTile(Ghost g, UiTile t, float width, float height, Color col)
        {
            var vin = SideVec(t.fromSide); var vout = SideVec(t.toSide);
            float half = Tile / 2f;
            var inP = t.pos + vin * half; var outP = t.pos + vout * half;
            // An open end is a whole tile with a small cap near its far edge.
            if (t.openEnd) g.Tile(t.pos + vout * (half * 0.8f), 0, new Vector3(width + 0.1f, height * 1.5f, width + 0.1f), height * 0.75f, col);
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
        void WorkCircle(IUiGame game, UiState s, Vector2 p, UiResult check, bool sure)
        {
            float r = Row.workRadius;
            bool trees = Row.Traits.worksTrees;
            // The game's count on every answer, refused or not (sim d264560); no count of our own. Before it
            // answers, the ring is plain and the words say "Checking..." (end of ShowSpot).
            bool aboutReach = check.ok || check.reason == "no_node";
            int n = check.inReach ?? -1;
            // The reach ring says only reach (11 Nov, the valley's "No trees in reach"): green with at
            // least one tree or rock inside, red with none. Each nearby node lights up too, green inside
            // the reach, red just outside it, so the refusal shows before the click.
            Ring(p, r, n < 0 || !sure ? PlainGhost : n > 0 ? GreenGhost : RedGhost);
            // The trees in reach blink in the world now (world's WorkReach, 12 Nov); the red and green rings on
            // them are gone, red read as forbidden.
            game?.HoldWorkReach(p, r, trees);
            string what = trees ? (n == 1 ? "tree" : "trees") : (n == 1 ? "rock" : "rocks");
            // The ore is there but not open yet (11 Nov, sim locked_<level>): say which and when.
            if (check.reason != null && check.reason.StartsWith("locked_"))
            {
                string level = check.reason.Substring("locked_".Length);
                string ore = check.lockedItem != null ? catalog.ItemName(check.lockedItem) : null;   // the sim's own item (d264560)
                CursorText = (ore != null ? char.ToUpper(ore[0]) + ore.Substring(1) : "This ore") + " opens at main base level " + level;
                CursorColor = UiKit.Bad;
                return;
            }
            // Whatever else the game refuses for, its own words: a wrong reason on screen is worse than none.
            if (sure && !check.ok && !aboutReach && !string.IsNullOrEmpty(check.reason) && check.reason != "unchecked") { CursorText = catalog.ReasonText(check.reason); CursorColor = UiKit.Bad; return; }
            if (!sure || n < 0) return;   // no answer yet: "Checking..." at the end of ShowSpot
            if (n == 0 || check.reason == "no_node") { CursorText = "No " + (trees ? "trees" : "rocks") + " in reach: move it closer"; CursorColor = UiKit.Bad; return; }
            // Enough to grow back? (12 Nov, Yassine: build at any group of trees) "Trees in reach 5 / 4 needed",
            // green when enough, amber when not; still allowed either way.
            if (check.inReachNeeded.HasValue && aboutReach && (check.ok || !sure))
            {
                int need = check.inReachNeeded.Value;
                CursorText = (trees ? "Trees" : "Rocks") + " in reach " + n + " / " + need + " needed" + (n >= need ? "" : ": they will run out") + (ConfirmMode ? "" : ". Click to build");
                CursorColor = n >= need ? UiKit.Good : UiKit.Flame;   // amber
                return;
            }
            CursorText = check.ok || !sure ? n + " " + what + " in reach" + (ConfirmMode ? "" : ". Click to build") : catalog.ReasonText(check.reason);
            CursorColor = check.ok || !sure ? UiKit.Text : UiKit.Bad;
        }

        static readonly Color BuildCircleColor = new Color(1f, 1f, 1f, 0.25f);

        // Where things can be built: faint, the hero's first, then each outpost's. None when the circle is off.
        void DrawBuildCircles(UiState s)
        {
            for (int i = 0; i < s.buildCircles.Count; i++)
            {
                var c = s.buildCircles[i];
                if (i == 0) Ring(c.pos, ShownReach > 0f ? ShownReach : c.radius, ReachShowing ? ReachChangeColor : BuildCircleColor);
                else Ring(c.pos, c.radius, BuildCircleColor);
            }
        }

        // The hero's build circle changing size (14 Nov, sim 84e85c0: 40 tiles by day, 9 at night): the ring slides to its new
        // size over a second, drawn brighter for a moment, with one line when it shrinks a lot and one when it grows back.
        public const float ReachSlide = 1f, ReachShowFor = 3f;
        public const string NightReachWords = "At night you can only build near the hero";
        public const string DayReachWords = "Day: you can build far from the hero again";
        // The same when the circle grows back at dusk or at night (16 Nov, abbey: it grew at night 1's dusk and said "Day:").
        public const string FarAgainWords = "You can build far from the hero again";
        // Winter keeps the night size by day too (14 Nov, Yassine): the shrink as winter comes says so, and a winter dawn changes
        // nothing, so it says nothing.
        public const string WinterReachWords = "Winter: you can only build near the hero";
        static readonly Color ReachChangeColor = new Color(1f, 0.75f, 0.35f, 0.7f);
        float reachFrom, reachTo = -1f, reachStart = -10f;
        public float ShownReach { get; private set; }
        public bool ReachShowing => Time.unscaledTime < reachStart + ReachShowFor;
        public string LastReachWords;   // shots

        void WatchReach(UiState s)
        {
            float now = Time.unscaledTime;
            float target = s.buildCircles.Count > 0 ? s.buildCircles[0].radius : 0f;
            if (reachTo < 0f) { reachFrom = reachTo = ShownReach = target; return; }   // the first frame: no slide
            if (Mathf.Abs(target - reachTo) > 0.01f)
            {
                bool big = reachTo > 0f && target > 0f && Mathf.Abs(target - reachTo) / Mathf.Max(target, reachTo) > 0.3f;
                if (big)
                {
                    bool winterDay = s.clock.phase == UiPhase.Day && string.Equals(s.clock.seasonName, "winter", System.StringComparison.OrdinalIgnoreCase);
                    LastReachWords = target < reachTo ? (winterDay ? WinterReachWords : NightReachWords) : s.clock.phase == UiPhase.Day ? DayReachWords : FarAgainWords;
                    OnStampDone?.Invoke(LastReachWords);
                }
                reachFrom = ShownReach; reachTo = target; reachStart = big ? now : now - ReachShowFor;   // a small change slides quietly
            }
            float k = Mathf.Clamp01((now - reachStart) / ReachSlide);
            ShownReach = !ReachShowing ? reachTo : Mathf.Lerp(reachFrom, reachTo, k * k * (3f - 2f * k));
        }

        // A thin ring on the ground.
        // The guided tower step (19 Nov, "coverRoad"): set by the screen while that step is on.
        public bool CoverRoad;
        // Road cells the tower in hand reaches, -1 when not shown (shots).
        public int RoadCovered { get; private set; } = -1;

        // Each road cell near the tower in hand: green inside its reach, faint red outside, and the count in the cursor words.
        void RoadCover(IUiGame game, Vector2 p, float r)
        {
            var cells = game.RoadCells;
            RoadCovered = -1;
            if (cells == null || cells.Count == 0) return;
            int n = 0; float r2 = r * r, near = (r + 8f) * (r + 8f);
            foreach (var c in cells)
            {
                float d = (c - p).sqrMagnitude;
                if (d > near) continue;
                bool inside = d <= r2;
                if (inside) n++;
                ghost.Tile(c, 0, new Vector3(Tile * 0.8f, 0.08f, Tile * 0.8f), 0.04f, inside ? new Color(0.35f, 1f, 0.4f, 0.75f) : new Color(1f, 0.35f, 0.25f, 0.35f));
            }
            RoadCovered = n;
            CursorText += n > 0 ? ". It reaches " + n + " tiles of the monsters' road" : ". It does not reach the monsters' road: move it closer";
        }

        void Ring(Vector2 p, float r, Color col)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(r * 4f), 32, 128);
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                ghost.Bar(p + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, p + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, 0.12f, 0.06f, col);
            }
        }




        readonly List<UiSocket> entrySockets = new List<UiSocket>();
        // ----- the links a fork or merge will make (the game's Check answer) -----
        bool linksKnown;
        public static readonly Color ArrowEdge = new Color(0.05f, 0.05f, 0.08f, 1f);
        // One colour code for every arrow (19 Nov, Yassine: "Red is In, blue is Out and yellow is priority"). A mark that is none of
        // those (where a trap's stakes point, the tile a watcher looks at) is a pale grey, never yellow.
        public static readonly Color NeutralMark = new Color(0.86f, 0.86f, 0.88f, 0.95f);
        // The little key under the cursor words while a ghost shows arrows.
        public static string ArrowKey(string yellow) => "<color=#" + ColorUtility.ToHtmlStringRGB(InColor) + ">→</color> In   <color=#" + ColorUtility.ToHtmlStringRGB(OutColor) + ">→</color> Out   <color=#" + ColorUtility.ToHtmlStringRGB(FrontGold) + ">→</color> " + yellow;
        public bool PlacingFilter => Row != null && Row.Traits.filter;
        public bool ShowsArrows => Active && Row != null && (GhostArrows.HasAxis(Row.inSides, Row.outSides) || Row.mode == PlaceMode.Junction || Row.mode == PlaceMode.Belt);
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
            if (a.color == ArrowColor.Link || Row.mode == PlaceMode.Junction) DrawSocketOn(ghost.Over, p, size, a.angle, a.inward, ArrowEdge, 1f, 0.2f);
            DrawSocketOn(ghost.Over, p, size, a.angle, a.inward, new Color(col.r, col.g, col.b, 1f));
        }

        string LinkName(string kind, int side)
        {
            string where = side == 0 ? " above" : side == 2 ? " below" : side == 1 ? " to the right" : " to the left";
            var row = catalog.Row(kind);
            if (row != null && row.Traits.PlainBelt) return "the belt";
            if (kind == UiPieceLink.Fork || (row != null && row.Traits.FreeJunction)) return "the junction" + where;
            return "the " + (row != null ? row.label.ToLower() : kind.Replace('_', ' '));
        }

        // ----- the belt fork -----
        int forkOn;          // the belt piece the fork sits on this frame, -1 when none
        UiBelt forkBelt;

        // Rotation 0 faces north and turns clockwise: 90 is east.
        static Vector2 Facing2(int rotation) => new Vector2(Mathf.Round(Mathf.Sin(rotation * Mathf.Deg2Rad)), Mathf.Round(Mathf.Cos(rotation * Mathf.Deg2Rad))) * Tile;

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

        static Vector2 Dir(int deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        // The footprint on the ground, one thin tile per cell, so each cell lies on its own ground over a step or a ramp (22 Nov,
        // ghostground: one flat slab at the footprint's highest point hung 3 m over the low half at a cliff's edge).
        void FootprintCells(Vector2 p, float size, Color col)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(size / Tile));
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    ghost.Tile(p + new Vector2((i + 0.5f - n / 2f) * Tile, (j + 0.5f - n / 2f) * Tile), 0f, new Vector3(Tile, 0.1f, Tile), 0.05f, col);
        }

        void DrawPointGhost(Vector2 p, Color col)
        {
            Ghost.Floor = Ghost.FootHeight(p, Row.size / 2f);
            try { DrawPointGhostOnFoot(p, col); } finally { Ghost.Floor = null; }
        }

        void DrawPointGhostOnFoot(Vector2 p, Color col)
        {
            float s = Row.size;
            if (Row.mode == PlaceMode.Gate)
            {
                // The gate's body, so it stands where the built one will, at its foot, like a building's (22 Nov, ghostground: as a
                // bar on the ground its 1.3 m slab tilted over a ramp's side and sank a corner 47 cm into it).
                var d = Dir(GateRot + 90);
                ghost.Box(Ghost.Foot(p, s / 2f, 0.8f), new Vector3(s + 0.6f, 1.6f, 0.6f), -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, col);
                return;
            }
            if (Row.mode == PlaceMode.Junction)
            {
                // The placed junction's own shape, the world's square and low, with a dark outline so it
                // shows on grass. Its arrows stay at the tile's edges, where its arms reach.
                ghost.Tile(p, 0, new Vector3(ForkSize, 0.55f, ForkSize), 0.275f, col);
                ghost.Over.Square(p, ForkSize, ArrowEdge);
                // A junction takes and gives on any side the belts meet. Two junctions touching, or
                // one beside a building, link nothing: only belts link it.
                int beltDown = BeltDown;
                // With no answer, or an empty one, the planner's own knowledge of the spot stands in.
                var forkArrows = GhostArrows.ForFork(linksKnown && planLinks.Count > 0 ? planLinks : null, beltDown);
                // One fork on its own shows the sides it could use; along a row they would pile up.
                foreach (var a in inRow ? forkArrows : GhostArrows.WithFreeSides(forkArrows)) DrawArrow(p, s, a);
                // A gate or filter on a belt (18 Nov): the flow through it, in at the back, out at the front.
                if ((Row.Traits.gate || Row.Traits.filter) && beltDown >= 0)
                {
                    DrawSocketOn(ghost.Over, p, s, (beltDown + 180) % 360, true, InColor, 1.2f);
                    DrawSocketOn(ghost.Over, p, s, beltDown, false, OutColor, 1.2f);
                }
                // The overflow junction's front, where everything goes first: a big gold arrow out.
                if (HasFront)
                {
                    int front = SideMath.SimToAngle((2 + ((Rotation / 90) % 4 + 4) % 4) % 4);   // south (sim side 2) at rotation 0
                    DrawSocketOn(ghost.Over, p, s, front, false, ArrowEdge, 1.4f, 0.2f);
                    DrawSocketOn(ghost.Over, p, s, front, false, FrontGold, 1.4f, 0f);
                }
                return;
            }
            // Unity's positive turn is clockwise from above, the same as the sim's rotation. The building's own model in its own
            // colours when the world has one (20 Nov, his ask), red only on a no; the plain boxes otherwise. One model a frame:
            // a row's spots keep the boxes.
            bool refused = col == RedGhost;
            if (!inRow && WallLooks.Building(Row.kind, Ghost.Ground(p), Rot, refused))
            {
                if (refused) FootprintCells(p, s, col);
            }
            else
            {
                FootprintCells(p, s, col);
                // Towers are drawn at 70 percent in the world, so their ghost body matches.
                float k = Row.isTower ? 0.7f : 1f;
                ghost.Box(Ghost.Ground(p, Row.height * 0.3f * k), new Vector3(s * 0.75f * k, Row.height * 0.6f * k, s * 0.75f * k), Rot, col);
            }
            // A maker shows its axis always, turned with R: red in at its back, blue out at its front,
            // bigger on a 3 by 3 so it reads at normal zoom (8 Nov, Yassine).
            if (GhostArrows.HasAxis(Row.inSides, Row.outSides))
            {
                float big = s >= 3f ? 1.5f : 1f;
                foreach (var a in GhostArrows.ForAxis(Row.inSides, Row.outSides, Rot))
                {
                    var tint = a.inward ? InColor : OutColor;
                    DrawSocketOn(ghost.Over, p, s, a.angle, a.inward, ArrowEdge, big, 0.2f);
                    DrawSocketOn(ghost.Over, p, s, a.angle, a.inward, new Color(tint.r, tint.g, tint.b, 1f), big);
                }
                return;
            }
            // The watcher's eye (18 Nov): a gold arrow toward the tile it watches, turned with R.
            if (Row.Traits.watcher)
            {
                int eye = SideMath.SimToAngle((2 + ((Rot / 90) % 4 + 4) % 4) % 4);   // south at rotation 0, like the overflow's front
                DrawSocketOn(ghost.Over, p, s, eye, false, ArrowEdge, 1.4f, 0.2f);
                DrawSocketOn(ghost.Over, p, s, eye, false, NeutralMark, 1.4f, 0f);   // it looks, it does not serve first: grey
            }
            // The rest: arrows where belts already meet it, the belts decide its sides, so alone it shows none.
            var links = linksKnown ? planLinks : null;
            foreach (var a in GhostArrows.ForLinks(links)) DrawArrow(p, s, a);
        }

        // A red arrow points in on every side that takes, a blue arrow points out on every side that gives.
        public static readonly Color InColor = new Color(0.9f, 0.2f, 0.15f, 0.95f), OutColor = new Color(0.2f, 0.5f, 1f, 0.95f);   // the world's SideIn and SideOut (c09193de)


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
        // end to end (a run stops at a building, a junction or an open end). With a mouse, a click
        // takes the piece and Shift click the run; on touch, Place takes the piece and Whole run the run.
        readonly List<UiBelt> run = new List<UiBelt>();
        bool runRequested;
        public bool TargetIsBelt { get; private set; }
        public int RunCount => run.Count;
        public void ConfirmRun() { runRequested = true; confirmRequested = true; }

    }
}
