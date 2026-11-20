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
            ghost.Begin(); WallLooks.Begin();
            DrawPending();
            WatchReach(game.State);
            if (ReachShowing && game.State.buildCircles.Count > 0) Ring(game.State.buildCircles[0].pos, ShownReach, ReachChangeColor);
            ghost.End(); WallLooks.End();
        }

        public void Update(UiInput input, Vector2? ground, IUiGame game)
        {
            lastState = game.State;
            ghost.Begin(); WallLooks.Begin();
            DrawPending();
            CursorText = null;
            CursorBill.Clear();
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
            ghost.End(); WallLooks.End();
        }

        // Where a point tool lands for this spot on the ground (fills forkOn and the other snap facts
        // the ghost draws from). Nothing is pulled anywhere: everything lands on the tile under the cursor. A junction
        // only notes the belt under it, for its arrows until the game answers.
        Vector2 PointSpot(Vector2 ground, IUiGame game)
        {
            forkOn = -1; fitRot = -1;
            if (Row.mode == PlaceMode.Gate) return GateSpot(ground, game.State);
            var q = SnapBuilding(ground, Row.size);
            if (Row.mode == PlaceMode.Point) SpliceFit(q, game.State);
            if (Row.mode != PlaceMode.Junction) return q;
            forkBelt = BeltOnTile(game.State, q);
            if (forkBelt != null) forkOn = forkBelt.id;
            // A filter on a belt (18 Nov): its side arrow never lies along the belt, so it turns itself; R still flips the side.
            if (Row.Traits.filter && BeltDown >= 0 && (((SideMath.SimToAngle((2 + Rotation / 90) % 4) - BeltDown) % 180) + 180) % 180 == 0) Rotation = (Rotation + 90) % 360;   // the side arrow's angle, as drawn
            return q;
        }

        // Over a belt line the ghost turns itself so the belt comes in at an in side and leaves by the
        // out side (9 Nov, after the 11:00 game); R turns it by hand from there until it leaves the belt.
        // No turn fits (a line through a tower): the player's rotation stays and the game's words say why.
        bool spliceByHand, spliceTurned;
        void SpliceFit(Vector2 q, UiState s)
        {
            spliceTurned = false;
            UiBelt under = null;
            if (MovingId == 0 && GhostArrows.HasAxis(Row.inSides, Row.outSides))
                foreach (var bl in s.belts)
                {
                    var m = (bl.from + bl.to) / 2f;
                    if (Mathf.Abs(m.x - q.x) < Row.size / 2f && Mathf.Abs(m.y - q.y) < Row.size / 2f) { under = bl; break; }
                }
            if (under == null) { spliceByHand = false; return; }
            if (spliceByHand) return;
            var run = BeltRun(under);
            int turn = SideMath.SpliceTurn(Row.inSides, Row.outSides, SideOf(-run), SideOf(run), Rotation);
            if (turn >= 0) { fitRot = turn; spliceTurned = turn != Rotation; }
        }

        static int Angle(Vector2 d) => SideMath.AngleOf(d.x, d.y);

        // The way the belt under a junction runs, -1 when it stands on none.
        int BeltDown => forkOn >= 0 && forkBelt != null ? Angle(BeltRun(forkBelt)) : -1;

        // The way a belt tile's items leave it, a corner tile too.
        static Vector2 BeltRun(UiBelt b) => b.to - SnapPoint((b.from + b.to) / 2f);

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
            var c = SnapPoint((b.from + b.to) / 2f);
            g.Bar(b.from, c, width, height, col);
            g.Bar(c, b.to, width, height, col);
        }

        public static UiBelt BeltOnTile(UiState s, Vector2 q)
        {
            foreach (var b in s.belts) if (OnTile(b, q)) return b;
            return null;
        }

        // Asks the game about this spot and fills planLinks with the answer.
        UiResult AskSpot(UiCommand cmd, IUiGame game, out bool sure)
        {
            var check = Ask(game, cmd, out sure);
            linksKnown = sure && check.links != null && (Row.mode == PlaceMode.Junction || Row.mode == PlaceMode.Point);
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
            if (check.rotation is int landed && landed >= 0) fitRot = landed;
            bool linking = Row.mode == PlaceMode.Junction;
            // An answer on its way for this same spot: the last one stays until the new one lands.
            if (linksKnown) { heldAt = p; heldLinks.Clear(); heldLinks.AddRange(planLinks); heldKinds.Clear(); heldKinds.AddRange(planKinds); }
            else if (!sure && heldLinks.Count > 0 && (heldAt - p).sqrMagnitude < 0.01f) { linksKnown = true; planLinks.AddRange(heldLinks); planKinds.AddRange(heldKinds); }
            DrawPointGhost(p, SpotColor(sure, check.ok));
            SpotWords(p, check, sure, linking, game);
            if (Row.workRadius > 0f) WorkCircle(game, game.State, p, check, sure);   // its circle and the count replace the hint
            if (check.ok && sure && MovingId == 0 && Row.Traits.digsDeposits) CursorText += ". " + NodePlan.MinesShare;   // 13 Nov, deposits and mines
            ReachRings(p, game);
            SpliceAndWarningWords(check, sure);
            // No answer yet (the real game answers a frame or two later): never the UI's own guess as a fact
            // (12 Nov sweep: a local tree count showed as "No trees in reach"). The last answer of this
            // placement stays a frame or two, else "Checking...".
            if (sure) { lastSureText = CursorText; lastSureColor = CursorColor; }
            else { CursorText = lastSureText ?? "Checking..."; CursorColor = lastSureText != null ? lastSureColor : UiKit.TextDim; }
        }

        // The words beside the ghost: its name and what R does on a yes, the game's reason on a no, what a junction will link.
        void SpotWords(Vector2 p, UiResult check, bool sure, bool linking, IUiGame game)
        {
            // R turns the model; the belts decide the sides. R does nothing for a junction.
            bool sided = (Row.mode != PlaceMode.Junction || HasFront) && Row.mode != PlaceMode.Gate;   // a gate follows the wall: R does nothing there
            // A maker's axis is fixed: the words say which arrow is which (8 Nov, Yassine).
            // Three ins on the combiner, forge and kiln (8 Nov): the words count them.
            bool manyIns = (Row.inSides & (Row.inSides - 1)) != 0;
            string turns = GhostArrows.HasAxis(Row.inSides, Row.outSides) ? (manyIns ? ". R turns it: belts in at the red arrows, out at the blue" : ". R turns it: belts in at the red arrow, out at the blue") : ". R turns it";
            CursorText = check.ok ? (MovingId != 0 ? "Move the " + Row.label.ToLower() + " here" : Row.label) + (ConfirmMode ? "" : MovingId != 0 ? (sided ? turns + ". Escape puts it back" : ". Escape puts it back") : sided ? turns : "") : catalog.ReasonText(check.reason, game.State, MovingId);
            if (check.ok && MovingId == 0 && Row.buildSeconds > 0f) CursorText += ". " + ReasonWords.BuildTime(Row.buildSeconds);
            CursorColor = check.ok ? UiKit.Text : UiKit.Bad;
            // Refused for the pile (sim d264560): what it lacks, in numbers. Refused at a tile: a red mark there.
            if (sure && !check.ok && check.missing != null && check.missing.Count > 0) CursorText = "Need " + catalog.Words.Short(check.missing);
            if (sure && !check.ok && check.refusedAt is Vector2 refusedTile) MarkTile(refusedTile);
            // "Something is in the way" names the thing and says what to do (13 Nov): what stands on the tile the game named.
            if (sure && !check.ok && check.reason == "blocked") CursorText = InTheWay(game.State, check.refusedAt ?? p);            // A gate's price is the game's own answer: on a wall it knows what that wall gives back.
            if (Row.mode == PlaceMode.Gate && check.ok) CursorText += Priced(sure && check.cost != null ? check.cost : Row.cost);
            // The same circles placing and moving: what it works, how far it shoots, what it shows.
            // A junction says what it will link, in words; once the game answered, "Links nothing yet" too.
            // With no links named yet, the words count the arrows the ghost draws, so they never say
            // "nothing" over an arrow in and an arrow out.
            // Only on a yes: a refusal shows its reason alone (13 Nov, "Something is in the way. Feeds the belt, fed by the building").
            if (linking && sure && check.ok && MovingId == 0)
                CursorText += ". " + (linksKnown && planLinks.Count > 0 ? GhostArrows.Words(planLinks, planKinds, LinkName)
                    : GhostArrows.Counted(GhostArrows.ForFork(null, BeltDown)) ?? GhostArrows.Words(null, planKinds, LinkName));
            if (check.turned) CursorText += ". Turned to follow the belt";
            if (check.ok && check.reason == "walk_to_build") CursorText += ". Out of reach: the hero walks there and builds it";   // sim 338ab6d
        }

        // The ghost's circles: how far it shoots (and its dead zone inside), the road its reach covers on a tutorial step, what it lets you see.
        void ReachRings(Vector2 p, IUiGame game)
        {
            float simRange = Row.range > 0f ? game.GhostRange(Row.kind) : -1f;   // the sim's range with research (d264560)
            float reach = Row.range > 0f ? (simRange >= 0f ? simRange : Row.range + (Row.isTower ? TechPlan.Added(catalog.techs, game.State.researched, "towerRangeAdd") : 0f)) : 0f;
            if (Row.range > 0f) { Ring(p, reach, new Color(1f, 0.55f, 0.2f, 0.55f)); if (Row.minRange > 0f) Ring(p, Row.minRange, new Color(1f, 0.25f, 0.2f, 0.45f)); }
            if (CoverRoad && Row.range > 0f) RoadCover(game, p, reach); else RoadCovered = -1;
            if (Row.sight > 0f) Ring(p, Row.sight, new Color(0.6f, 0.85f, 1f, 0.5f));
        }

        // A building set over a belt line splices in (what its pieces give back), and the game's warning on a yes, in orange.
        void SpliceAndWarningWords(UiResult check, bool sure)
        {
            // Over a belt line (11:00 rule, 9 Nov): a building splices in, belt in at its back and out at
            // its front; the game warns, still allowing it, when the belt carries what it does not take.
            if (check.ok && sure && MovingId == 0 && Row.mode == PlaceMode.Point && (check.spliced || check.replaced > 0))   // the sim says it replaces belt pieces, not the UI's footprint test (12 Nov sweep)
            {
                // The pieces under it go and their price comes back (sim's Replaced and Refund for a splice).
                CursorText = Row.label + (spliceTurned ? ", turned to fit the belt" : "") + ". Splices into the belt" + (check.refund != null && check.refund.Count > 0 ? ", " + check.replaced + (check.replaced == 1 ? " belt piece" : " belt pieces") + " give back " + catalog.Words.Bill(check.refund) : "");
                CursorColor = UiKit.Good;
            }
            if (check.ok && sure && !string.IsNullOrEmpty(check.warning))
            {
                CursorText += ". " + WarningWords(check.warning); CursorColor = UiKit.Flame;
                if (check.refusedAt is Vector2 faces) MarkTile(faces);   // output_blocked: what its output faces (sim)
            }
        }
        string lastSureText; Color lastSureColor;

        // A "blocked" refusal in words that name what is there and what to do (13 Nov, Yassine's junction shot).
        // A drawn belt the game lays only up to a blocking tile (13 Nov evening, sim's LaidUpTo): its answer is a yes with a
        // refused tile in lineTiles. laid: tiles before that tile; all: every tile drawn; points: the part that is laid.
        public struct LineCut
        {
            public List<Vector2> points; public int laid, all; public Vector2 at; public string why;
            public string Words => "Stops here: " + laid + " of " + all + " tiles. " + why;
            public string Done => "Laid " + laid + " of " + all + " tiles: " + why.ToLower();
        }

        LineCut? CutAtBlock(IUiGame game, UiResult r, List<Vector2> sent = null)
        {
            if (!r.ok) return null;
            int k = r.lineTiles == null ? -1 : r.lineTiles.FindIndex(t => t.Blocked);
            if (k < 1) return ShortAnswer(game, r, sent);
            var points = new List<Vector2>();
            if (r.points != null && r.points.Count >= 2) points.AddRange(r.points);
            else for (int i = 0; i < k; i++) points.Add(r.lineTiles[i].pos);
            if (points.Count < 2) points.Add(r.lineTiles[k].pos);
            var at = r.lineTiles[k].pos;
            string why = InTheWay(game.State, at);
            if (why.StartsWith("Something") && r.lineTiles[k].status != "blocked") why = catalog.ReasonText(r.lineTiles[k].status);   // water, cliff...
            int colon = why.IndexOf(':');
            if (colon > 0) why = why.Substring(0, colon);
            return new LineCut { points = points, laid = k, all = r.lineTiles.Count, at = at, why = why };
        }

        // A yes whose laid points stop short of the line sent, with no refused tile named (14 Nov, his line to the combiner:
        // half a belt and a yellow flag, no words). Still a cut: the tile after the laid end says why, else the game's reason.
        LineCut? ShortAnswer(IUiGame game, UiResult r, List<Vector2> sent)
        {
            if (sent == null || sent.Count < 2 || r.points == null || r.points.Count < 2 || r.cutAtCircle) return null;   // the build circle has its own words
            float laidLen = Length(r.points), allLen = Length(sent);
            if (laidLen > allLen - Tile * 0.5f) return null;
            var end = r.points[r.points.Count - 1];
            var dir = (end - r.points[r.points.Count - 2]).normalized;
            var at = end + dir * Tile;
            string why = InTheWay(game.State, at);
            if (why.StartsWith("Something") && !string.IsNullOrEmpty(r.reason)) why = catalog.ReasonText(r.reason);
            int colon = why.IndexOf(':');
            if (colon > 0) why = why.Substring(0, colon);
            int laid = Mathf.RoundToInt(laidLen / Tile) + 1, all = Mathf.RoundToInt(allLen / Tile) + 1;
            return new LineCut { points = new List<Vector2>(r.points), laid = laid, all = all, at = at, why = why };
        }

        static readonly Color NotBuiltGhost =new Color(0.55f, 0.55f, 0.55f, 0.85f);
        // A grey cross on a tile the line will not build.
        void NotBuilt(Vector2 q)
        {
            float s = Tile * 0.3f;
            ghost.Over.Bar(q + new Vector2(-s, -s), q + new Vector2(s, s), 0.12f, 0.32f, NotBuiltGhost);
            ghost.Over.Bar(q + new Vector2(-s, s), q + new Vector2(s, -s), 0.12f, 0.32f, NotBuiltGhost);
        }

        string InTheWay(UiState s, Vector2 at)
        {
            var hit = Picked.At(s, at, catalog, false);
            switch (hit.kind)
            {
                case Picked.Kind.Building:
                    string name = (catalog.Row(hit.building.kind)?.label ?? hit.building.kind).ToLower();
                    return "The " + name + " is in the way: pick a free tile, or take it down first";
                case Picked.Kind.Hearthfire: return "The Hearthfire is in the way: pick a free tile";
                case Picked.Kind.Belt: return "A belt is in the way: pick a free tile, or take that belt down first";
                case Picked.Kind.Wall: return "A wall is in the way: pick a free tile, or take the wall down first";
                case Picked.Kind.Node:
                    return hit.node != null && hit.node.kind == "woods" ? catalog.ReasonText("forest") : "Rocks are in the way: pick a free tile";
                default: return "Something is in the way here: pick a free tile";
            }
        }

        // "This belt carries wood, the mason takes stone": the game's code plus this row's name and inputs.
        string WarningWords(string warning)
        {
            const string NotTaken = "belt_item_not_taken_";
            if (!warning.StartsWith(NotTaken)) return catalog.ReasonText(warning);
            var takes = CardPlan.Eats(Row.eats, Row.recipes.ConvertAll(r => (IDictionary<string, int>)r.input), null);
            string carried = catalog.ItemName(warning.Substring(NotTaken.Length));
            if (takes.Count == 0) return catalog.ReasonText(warning);
            return "This belt carries " + carried + ", the " + Row.label.ToLower() + " takes " + string.Join(" and ", takes.ConvertAll(catalog.ItemName));
        }


        string Priced(Dictionary<string, int> cost)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in cost) if (kv.Value > 0) sb.Append(", ").Append(kv.Value).Append(' ').Append(catalog.ItemName(kv.Key));
            return sb.Length > 0 ? sb.ToString() : ", free";
        }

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
                Ghost.Floor = Ghost.FootHeight(t, Tile * 0.45f);
                ghost.Box(Ghost.Ground(t, 0.08f), new Vector3(Tile * 0.9f, 0.16f, Tile * 0.9f), 0, tc); Stakes(ghost, t, facing, tc);
                Ghost.Floor = null;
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

        void LineFrame(UiInput input, Vector2 groundRaw, Vector2 p, IUiGame game)
        {
            var state = game.State;
            BeltFlowChevrons(state, groundRaw);
            DoorArrows(state, groundRaw);
            if (ConfirmMode && confirmRequested)
            {
                confirmRequested = false;
                if (!Dragging) { Dragging = true; dragFrom = EndAt(groundRaw, p, game); waypoints.Clear(); }
                else
                {
                    Dragging = false;
                    dragTo = EndAt(groundRaw, p, game);
                    if (SameTile) { if (dragFrom.id == 0) SendPiece(game, PieceAt(dragFrom.p, game)); return; }
                    LayDrawnLine(game, p);
                    return;
                }
            }
            if (input.leftDown && !input.overUi) { pressing = true; drawn = false; gesture = null; lastGhost.Clear(); pressScreen = input.mouse; pressGround = p; pressRaw = groundRaw; }
            // The finger or mouse has to move a little before it counts as drawing.
            if (pressing && !drawn && input.leftHeld && (input.mouse - pressScreen).magnitude > 12f)
            {
                drawn = true; Dragging = true; dragFrom = EndAt(pressRaw, pressGround, game); linePending = false; routed = false; routeFrom = 0; routeNote = null; routeMark = null;
                waypoints.Clear();
                crossed.Clear(); crossOrigin = SnapPoint(pressRaw);
                // The drawn belt goes through BeltGesture, the same code sim's HisBuilds suite replays (14 Nov).
                gesture = Row.mode == PlaceMode.Belt && !ConfirmMode ? new BeltGesture(Tile, new GameBeltAnswers(game, catalog, BeltKind, Tile)) : null;
                gesture?.Press((crossOrigin.x, crossOrigin.y), dragFrom.id);
                if (gesture != null) crossed.Add((0, 0));
                restCell = (0, 0); restSince = Time.unscaledTime;
            }
            if (pressing && (input.leftUp || !input.leftHeld))
            {
                pressing = false;
                if (!drawn) Tap(groundRaw, game);
                else
                {
                    Dragging = false;
                    dragTo = EndAt(groundRaw, p, game);
                    if (SameTile) { Tap(groundRaw, game); return; }
                    LayDrawnLine(game, p);
                }
            }

            // Pressed ON a building (13 Nov, Yassine): it lights green as the belt's start while the button is down.
            if (Row.mode == PlaceMode.Belt)
            {
                int startId = Dragging ? dragFrom.id : pressing ? TileEnd(pressRaw, game).id : 0;
                if (startId != 0) LightStart(state, startId);
            }

            if (Dragging) { DragFrame(groundRaw, p, game, state); return; }

            // The building picked first: outlined, its free output sockets glowing.
            if (routeAskTo != 0) { AskRoute(game); if (routeAskTo != 0) return; }
            RouteStartLit(state, groundRaw);

            if (linePending) { PendingLineFrame(input, groundRaw, game, state); return; }

            IdleLineWords(state, groundRaw, p, game);
        }

        // The drawn line's far end is set, off its first tile: laid when it is a tile long or more, else the words for a short line.
        void LayDrawnLine(IUiGame game, Vector2 p)
        {
            FillLine(game);
            if (Length(pts) >= Tile) ApplyAll(game, p);
            else ShortLine(game, p);
        }

        // Which way belts run, while a belt is in hand: thin chevrons on the belt line under the pointer and at the drawn line's end.
        void BeltFlowChevrons(UiState state, Vector2 groundRaw)
        {
            // The belts' way while a belt tool is in hand (18 Nov evening, Yassine: white arrows on every belt were "horrible"): only
            // on the belt line under the pointer, a small thin chevron in the wood's own tone every 4 pieces. The drawn line: one at its end.
            if (Row.mode == PlaceMode.Belt)
            {
                flowPieces.Clear(); flowBelts.Clear();
                foreach (var bl in state.belts)
                    if (!bl.bridge && (bl.to - bl.from).sqrMagnitude > 0.0001f) { flowPieces.Add(new BeltFlowPlan.Piece(bl.from.x, bl.from.y, bl.to.x, bl.to.y)); flowBelts.Add(bl); }
                int under = BeltFlowPlan.Under(flowPieces, groundRaw.x, groundRaw.y, Tile);
                foreach (int i in BeltFlowPlan.Marked(BeltFlowPlan.Line(flowPieces, under), 4))
                {
                    var bl = flowBelts[i];
                    Chevron(ghost.Over, (bl.from + bl.to) / 2f, (bl.to - bl.from).normalized, FlowChevron);
                }
                if ((Dragging || linePending) && pts.Count >= 2 && (pts[pts.Count - 1] - pts[pts.Count - 2]).sqrMagnitude > 0.0001f)
                    Chevron(ghost.Over, pts[pts.Count - 1], (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized, FlowChevron);
            }
        }

        // The base's doors while a belt is in hand: a small gold arrow in at each door on the side the pointer is near.
        void DoorArrows(UiState state, Vector2 groundRaw)
        {
            // The base's doors while laying a belt (18 Nov, sim no_door): a small thin gold arrow in at each door on the side of the base
            // the pointer is near (18 Nov evening, Yassine: they were too big); the door a drag will end on alone when there is one.
            if (Row.mode == PlaceMode.Belt && state.doors != null && state.doors.Count > 0)
            {
                var centre = Vector2.zero;
                foreach (var d in state.doors) centre += d.pos;
                centre /= state.doors.Count;
                int near = SideMath.SideOf(groundRaw.x - centre.x, groundRaw.y - centre.y);
                foreach (var d in state.doors)
                {
                    bool target = snapDoor.HasValue && (snapDoor.Value - d.pos).sqrMagnitude < 0.01f;
                    if (snapDoor.HasValue ? !target : d.side != near) continue;
                    int a = SideMath.SimToAngle(d.side);
                    var dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                    DrawSocketOn(ghost.Over, d.pos - dir * (Tile / 2f), Tile, a, true, InColor, target ? 0.6f : 0.45f, 0f);   // the base takes in: red
                }
            }
        }

        // The button is down and the line is being drawn: the belt follows the pointer, its far end lights, the line and its price show.
        void DragFrame(Vector2 groundRaw, Vector2 p, IUiGame game, UiState state)
        {
            dragTo = EndAt(groundRaw, p, game);
            // The tiles the pointer crosses, for a belt that follows the mouse (13 Nov). Not on touch: there the map slides.
            // Committed corners plus one live leg (13 Nov, "keep the last turn as true"): PathPlan.Sketch.
            if (gesture != null)
            {
                var snapped = SnapPoint(groundRaw); var c = CellOf(snapped);
                // Resting a quarter of a second on a tile makes a 1 tile turn lock there (14 Nov, his canyon zigzag).
                if (c != restCell) { restCell = c; restSince = Time.unscaledTime; }
                bool rested = Time.unscaledTime - restSince >= BeltGesture.RestSeconds;
                gesture.Move((groundRaw.x, groundRaw.y), TileEnd(groundRaw, game).id, rested);   // raw: the 1 tile step needs intent
            }
            // The far end too (13 Nov, Yassine: "true for output"): a building under the pointer lights green, the belt goes into it.
            if (Row.mode == PlaceMode.Belt && dragTo.id != 0 && dragTo.id != dragFrom.id) { EndLit = dragTo.id; LightGreen(state, dragTo.id); }
            if (SameTile)
            {
                // Still on the first tile: what a click there would do.
                if (dragFrom.id == 0) ShowPiece(game, PieceAt(dragFrom.p, game));
                else { CursorText = ConfirmMode ? "Slide the map to the tile it should reach" : "Drag to the tile it should reach"; CursorColor = UiKit.Text; }
                if (ConfirmMode && dragFrom.id == 0 && CursorColor != UiKit.Bad) CursorText = "Slide the map to the end, or tap Place for one piece";
                return;
            }
            FillLine(game);
            foreach (var w in waypoints) ghost.Square(w, 0.7f, new Color(1f, 1f, 1f, 0.7f));
            ShowLine(game, ConfirmMode ? ". Tap Place to lay it" : "");
            RoadWords();
            return;
        }

        // Click then click: the building picked first stays green as the start, the one under the pointer green as where it goes.
        void RouteStartLit(UiState state, Vector2 groundRaw)
        {
            if (routeFrom != 0)
            {
                var from = state.buildings.Find(x => x.id == routeFrom);
                if (from == null) routeFrom = 0;
                else
                {
                    // Click then click (13 Nov, Yassine): the first building green as the start, the same as a press and
                    // drag, and the building under the pointer green as where it goes.
                    LightStart(state, routeFrom);
                    var under = Picked.At(state, groundRaw, catalog, false);
                    bool target = under.kind == Picked.Kind.Building || under.kind == Picked.Kind.Hearthfire;
                    if (target && under.id != routeFrom) { EndLit = under.id; LightGreen(state, under.id); }
                    CursorText = "Now tap where it should go";
                    CursorColor = UiKit.Text;
                }
            }
        }

        // A line waits to be laid (drawn, or the game's route between two clicked buildings): shown, and laid on Enter or a click on it.
        void PendingLineFrame(UiInput input, Vector2 groundRaw, IUiGame game, UiState state)
        {
            // The route proposed between two clicked buildings: both stay green until it is laid or cancelled.
            if (routed && routedFrom != 0) { LightStart(state, routedFrom); if (routedTo != 0) { EndLit = routedTo; LightGreen(state, routedTo); } }
            if (!routed && !usingRoad) FillLine(game);
            ShowLine(game, routed ? ". Click it or press Enter" : "");
            if (!routed) RoadWords();
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            bool clickOnIt = routed && input.leftUp && !drawn && OnLine(groundRaw);
            if (enter || clickOnIt)
            {
                linePending = false; routed = false;
                ApplyAll(game, pts[pts.Count - 1]);
            }
            return;
        }

        // Nothing drawn and nothing proposed yet: the game's refusal of a route, else what a click or a drag here would do.
        void IdleLineWords(UiState state, Vector2 groundRaw, Vector2 p, IUiGame game)
        {
            if (routeNote != null) { CursorText = routeNote; CursorColor = UiKit.Bad; if (routeMark is Vector2 rm) MarkTile(rm); }
            if (routeFrom == 0 && routeNote == null && Row.mode == PlaceMode.Belt)
            {
                // Before anything: the one piece a click would lay here, green or red.
                var over = Picked.At(state, groundRaw, catalog, false);
                if (over.kind == Picked.Kind.Building || over.kind == Picked.Kind.Hearthfire)
                {
                    CursorText = ConfirmMode ? "Tap Place to start a belt from this building, slide the map, tap Place at its end" : "Drag from it to lay its belt, or click it then where it goes";
                    CursorColor = UiKit.Text;
                    return;
                }
                ShowPiece(game, PieceAt(SnapPoint(groundRaw), game));
                if (CursorColor != UiKit.Bad) CursorText = (ConfirmMode ? "Tap Place to start a belt here, slide the map, tap Place at its end" : "Click: one belt piece (R turns it). Drag: draw a run, right click adds a bend point") + ". " + CursorText;
                return;
            }
            if (routeFrom == 0 && routeNote == null)
            {
                // Before anything: a small square where a hand drawn line would start.
                ghost.Box(Ghost.Foot(p, Row.size / 2f + 0.1f, 0.15f), new Vector3(Row.size + 0.2f, 0.3f, Row.size + 0.2f), 0, GreenGhost);
                CursorText = Row.mode == PlaceMode.Belt
                    ? "Click a building with a blue arrow to start, then one with a red arrow. Or drag to draw"
                    : (ConfirmMode ? "Tap Place to start the " + Row.label.ToLower() + ", slide the map, tap Place at its end" : "Click and drag to draw a " + Row.label.ToLower()) + StoneSoon();
                CursorColor = UiKit.Text;
            }
        }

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
            return words.Length > 0 ? ". " + words : "";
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
        public static string ArrowKey => "<color=#" + ColorUtility.ToHtmlStringRGB(InColor) + ">→</color> In   <color=#" + ColorUtility.ToHtmlStringRGB(OutColor) + ">→</color> Out   <color=#" + ColorUtility.ToHtmlStringRGB(FrontGold) + ">→</color> Priority";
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
            if (kind == "fork" || (row != null && row.Traits.FreeJunction)) return "the junction" + where;
            return "the " + (row != null ? row.label.ToLower() : kind.Replace('_', ' '));
        }

        // ----- the belt fork -----
        int forkOn;          // the belt piece the fork sits on this frame, -1 when none
        UiBelt forkBelt;

        // Rotation 0 faces north and turns clockwise: 90 is east.
        static Vector2 Facing2(int rotation) => new Vector2(Mathf.Round(Mathf.Sin(rotation * Mathf.Deg2Rad)), Mathf.Round(Mathf.Cos(rotation * Mathf.Deg2Rad))) * Tile;

        // For the -uishot log: the line's points, which building each end is on, and whether it is the game's road.
        public string LineInfo
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (var q in pts) sb.Append('(').Append(q.x.ToString("0.##")).Append(',').Append(q.y.ToString("0.##")).Append(") ");
                sb.Append("start on ").Append(dragFrom.id).Append(", end on ").Append(dragTo.id);
                sb.Append(waypoints.Count > 0 ? ", " + waypoints.Count + " waypoints" : "");
                sb.Append(usingRoad ? ", the game's road" : ", stand-in L").Append(roadReason != null ? ", no road: " + roadReason : "");
                return sb.ToString();
            }
        }

        // A belt dragged from or to the middle of a big building starts or ends on its edge tile, as
        // the sim lays it (TilePlan.TrimInside): the ghost, the price and the command all follow.
        readonly List<(float x, float y)> trimBuf = new List<(float x, float y)>();
        void TrimInside(UiState s)
        {
            if (Row == null || Row.mode != PlaceMode.Belt || s == null || pts.Count < 2) return;
            trimBuf.Clear();
            foreach (var q in pts) trimBuf.Add((q.x, q.y));
            TilePlan.TrimInside(trimBuf, (x, y) =>
            {
                var hit = Picked.At(s, new Vector2(x, y), catalog, false);
                return hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire ? hit.id : -1;
            }, Tile);
            if (trimBuf.Count < 2) return;
            pts.Clear();
            foreach (var (x, y) in trimBuf) pts.Add(new Vector2(x, y));
        }

        // The hand line from the two ends. When the game refuses it and both ends are on
        // buildings, the game is asked for a road round whatever is in the way, and that road
        // (any number of bends) is drawn instead.
        void FillLine(IUiGame game)
        {
            if (Row.mode == PlaceMode.Belt) { RoadPoints(game, pts); TrimInside(game.State); EndOnDoor(); }
            else LinePoints(dragFrom.p, dragTo.p, cornerFlip, pts);
            BuildLineCommands();
            MarkEnds(cmds.Count > 0 ? cmds[0] as PlaceBelt : null);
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
            CursorText = catalog.Words.Road(roadReason);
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
            bool any = false; int laid = 0, skipped = 0, upgraded = 0, asStrong = 0; string firstReason = null;
            var total = new Dictionary<string, int>();
            foreach (var c in cmds)
            {
                if (!CheckMemo.TryCheck(game, c, out var r) || r.plan == null || r.plan.Count == 0) return false;   // the last plan while the game has none (15 Nov)
                any = true;
                int upgradeEdges = 0;
                foreach (var w in r.plan)
                {
                    if (w.status == "skipped")
                    {
                        // A building's gap, or a wall as strong or stronger already there: dotted grey.
                        if (w.reason == "same_or_better") asStrong += Mathf.Max(1, Mathf.RoundToInt((w.to - w.from).magnitude / Tile));
                        var d = w.to - w.from; float len = d.magnitude; int n = Mathf.Max(1, Mathf.FloorToInt(len / 0.5f));
                        for (int i = 0; i < n; i += 2) ghost.Bar(w.from + d * (i / (float)n), w.from + d * (Mathf.Min(i + 1, n) / (float)n), 0.25f, 0.08f, SkipGhost);
                    }
                    // A weaker wall where it stands turns into this one, in place (8 Nov, Yassine).
                    else if (w.status == "upgrade") { upgradeEdges += Mathf.Max(1, Mathf.RoundToInt((w.to - w.from).magnitude / Tile)); WallPiece(w); }
                    else if (w.status == "blocked") { skipped++; firstReason ??= w.reason; ghost.Bar(w.from, w.to, Row.size, 1.3f, RedGhost); }
                    else { laid++; WallPiece(w); }
                }
                // The game's own count when it gives one, else the edges the plan marks.
                upgraded += r.upgraded > 0 ? r.upgraded : upgradeEdges;
                if (r.ok && r.cost != null) foreach (var kv in r.cost) total[kv.Key] = (total.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value;
                if (!r.ok && firstReason == null) firstReason = r.reason;
            }
            if (!any) return false;
            if (laid == 0 && upgraded == 0)
            {
                CursorText = "Nothing is laid: " + catalog.Words.Wall(firstReason ?? (asStrong > 0 ? "same_or_better" : null));
                CursorColor = UiKit.Bad;
                return true;
            }
            // The game prices a line it fully accepts; for the rest, the laid edges at the row's price.
            if (total.Count == 0) foreach (var kv in Row.cost) total[kv.Key] = Row.LineCost(kv.Key, laid + upgraded);
            // The row rule: what can stand is laid, the red edges are skipped, the price is the laid edges.
            var sb = new System.Text.StringBuilder();
            if (laid > 0) sb.Append(TileWords(laid));
            if (upgraded > 0) sb.Append(laid > 0 ? ", upgrades " : "Upgrades ").Append(upgraded).Append(upgraded == 1 ? " piece" : " pieces");
            if (asStrong > 0) sb.Append(", ").Append(asStrong).Append(" already as strong");
            foreach (var kv in total) sb.Append(", ").Append(kv.Value).Append(' ').Append(catalog.ItemName(kv.Key));
            if (skipped > 0) sb.Append(", ").Append(skipped).Append(" skipped: ").Append(catalog.Words.Wall(firstReason));
            CursorText = sb + StoneSoon() + tail;
            CursorColor = UiKit.Text;
            return true;
        }

        // One piece that will stand (new or upgraded): the world's real pieces for it when the world
        // gives a maker, with the green (blue for a gate) see through tint over them either way.
        void WallPiece(UiWallPiece w)
        {
            WallLooks.Line(w.gate ? WallLooks.GateOf(Row.kind) : Row.kind, w.from, w.to);
            ghost.Bar(w.from, w.to, w.gate ? 0.9f : Row.size, w.gate ? 1.6f : 1.2f, w.gate ? GateGhost : GreenGhost);
        }

        // A level 1 core has no stone wall button at all, so the wooden wall tool says when it comes.
        string StoneSoon()
        {
            if (Row.kind != "palisade") return "";
            var stone = catalog.Row("stone");
            return stone != null && catalog.InRun(stone) && stone.level > catalog.coreLevel ? ". " + stone.label + " opens at main base level " + stone.level : "";
        }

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
            MarkTile(new Vector2(tiles[at].x, tiles[at].y));
        }

        // The part of a line that will not be laid (past the build circle, past a stop tile): dim grey, not red (14 Nov, case 17:
        // "it got red for some reason" on a line the game accepted). Red is kept for a tile the game refuses, with its words.
        static readonly Color CutGhost = new Color(0.55f, 0.55f, 0.55f, 0.35f);

        // The stretch the game would lay when the line runs past the build circle; null when it lays it all.
        List<Vector2> LaidPart(IUiGame game)
        {
            if (Row.mode != PlaceMode.Belt || cmds.Count == 0) return null;
            var r = Ask(game, cmds[0], out bool known);
            return known && r.ok && r.cutAtCircle && r.points != null && r.points.Count >= 2 ? r.points : null;
        }

        // The part of a line after the point where it is cut: that point, then the rest of the line.
        static List<Vector2> Beyond(List<Vector2> line, Vector2 cut)
        {
            int after = 1;
            float best = float.MaxValue;
            for (int i = 1; i < line.Count; i++)
            {
                var a = line[i - 1];
                var along = line[i] - a;
                float t = along.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(cut - a, along) / along.sqrMagnitude) : 0f;
                float off = (a + along * t - cut).sqrMagnitude;
                if (off < best) { best = off; after = i; }
            }
            var rest = new List<Vector2> { cut };
            for (int i = after; i < line.Count; i++) rest.Add(line[i]);
            return rest;
        }

        UiLineTile? redTile;   // the first red tile of the ghost that the cut words do not already explain
        string lastRedLogged;

        // The words for one red tile: what is on it, else the game's status for it in words, else the status itself.
        string RedWhy(IUiGame game, UiLineTile t)
        {
            string why = InTheWay(game.State, t.pos);
            if (why.StartsWith("Something")) why = catalog.ReasonText(t.status);
            if (string.IsNullOrEmpty(why)) why = t.status.Replace('_', ' ');
            string key = t.status + "@" + t.pos;
            if (key != lastRedLogged) { lastRedLogged = key; Debug.Log("ui: red ghost tile " + t.pos + " status " + t.status + ": " + why); }
            return why;
        }

        void ShowLine(IUiGame game, string tail)
        {
            redTile = null;
            if (Row.mode == PlaceMode.Wall && ShowWallPlan(game, tail)) return;
            var res = CheckAll(game, out bool known);
            var col = !known ? PlainGhost : res.ok ? YesGhost : RedGhost;
            float h = Row.mode == PlaceMode.Wall ? 1.2f : 0.25f;
            // Past the build circle only the stretch inside is laid: that is what shows solid, and what is priced.
            var laid = LaidPart(game);
            // The game's answer per tile (13 Nov, Yassine's all red drag): the line green, a red box only on the tiles that
            // block it, a replace box on the tiles over a belt already there. Without it, the whole line by ok as before.
            var perTile = Row.mode == PlaceMode.Belt && known && cmds.Count > 0 ? Ask(game, cmds[0], out _).lineTiles : null;
            // What he sees now, for the release (14 Nov, case 26: "the ghost doesn't match what's built").
            if (Row.mode == PlaceMode.Belt && cmds.Count > 0 && cmds[0] is PlaceBelt shownBelt) { lastGhost.Clear(); lastGhost.AddRange(shownBelt.points); }
            int replacing = 0;
            if (perTile != null && perTile.Count > 0) col = YesGhost;
            // A yes with a blocking tile in it: the game lays the line only up to that tile (13 Nov evening, his row through a mine).
            var cut = Row.mode == PlaceMode.Belt && known && cmds.Count > 0 ? CutAtBlock(game, Ask(game, cmds[0], out _), (cmds[0] as PlaceBelt)?.points) : null;
            if (Row.mode == PlaceMode.Belt)
            {
                BeltLineGhost(cut, laid, perTile, h, col, ref replacing);
            }
            else for (int i = 1; i < pts.Count; i++) ghost.Bar(pts[i - 1], pts[i], Row.size, h, col);
            var plan = Row.mode == PlaceMode.Belt && cmds.Count > 0 ? Ask(game, cmds[0], out _) : default;
            if (res.ok) DrawBridges(plan);
            CursorText = res.ok ? DrawnCost(game, cut?.points ?? laid) + BridgeWords(plan) + tail : !known ? "Checking the line..." : catalog.Words.Refused(res.reason);   // a red ghost always says why
            if (cut != null) CursorText += ". " + cut.Value.Words;
            StoppedBeforeWords(game);
            // Every red tile says why next to the cursor (14 Nov, Yassine: "it got red for some reason").
            if (redTile is UiLineTile red) CursorText += ". Red tile: " + RedWhy(game, red);
            if (res.ok && laid != null) CursorText += ". Stops at your build circle";
            if (replacing > 0) CursorText += ". Replaces " + replacing + (replacing == 1 ? " tile of your belt" : " tiles of your belt") + ": they run this way now";
            CursorColor = res.ok ? UiKit.Text : UiKit.Bad;
            if (!res.ok && res.reason == "belt_crossing") MarkCrossing(game);
            MarkNoCross(res);
            FlowHeadAndWords(game, res);
        }

        // The drawn belt's ghost: solid where it will be laid, dim past a stop, a red mark on each blocking tile, gold on each belt tile it takes over.
        void BeltLineGhost(LineCut? cut, List<Vector2> laid, List<UiLineTile> perTile, float h, Color col, ref int replacing)
        {
            if (cut != null)
            {
                // Green up to the blocking tile, red on it, the rest dim with a cross on each tile that will not be built.
                CurvedPath(ghost, Beyond(pts, cut.Value.points[cut.Value.points.Count - 1]), Row.size, h, CutGhost);
                CurvedPath(ghost, cut.Value.points, Row.size, h, col);
                for (int i = cut.Value.laid + 1; perTile != null && i < perTile.Count; i++) NotBuilt(perTile[i].pos);
            }
            else if (laid != null) { CurvedPath(ghost, Beyond(pts, laid[laid.Count - 1]), Row.size, h, CutGhost); CurvedPath(ghost, laid, Row.size, h, col); }
            else CurvedPath(ghost, pts, Row.size, h, col);
            redTile = null;
            if (perTile != null)
                for (int i = 0; i < perTile.Count; i++)
                {
                    var t = perTile[i];
                    if (cut != null && i > cut.Value.laid) continue;   // past the stop nothing is laid, nothing replaced
                    if (t.Blocked) { MarkTile(t.pos); if (redTile == null && (cut == null || i != cut.Value.laid)) redTile = t; }
                    // 16 Nov, Yassine: a new line takes over every belt tile it is drawn over, in its own direction; lines never
                    // join by themselves. Each tile taken over gets the gold tint and a small dark corner mark before he lets go.
                    else if (t.status == "replace")
                    {
                        replacing++;
                        var at = Ghost.Ground(t.pos, 0.3f);
                        ghost.Over.Box(at, new Vector3(Tile * 0.9f, 0.2f, Tile * 0.9f), 0f, ReplaceGhost);
                        ghost.Over.Box(at + new Vector3(Tile * 0.3f, 0.05f, Tile * 0.3f), new Vector3(Tile * 0.22f, 0.25f, Tile * 0.22f), 45f, ArrowEdge);
                    }
                }
        }

        // The drawn belt stopped before a refused tile on his path: that tile red, and why, in the words.
        void StoppedBeforeWords(IUiGame game)
        {
            // Stopped before a refused tile on his path (14 Nov, case 21): the tile red, and why, never laid over.
            if (gesture != null && gesture.StoppedBefore.HasValue)
            {
                var stopAt = gesture.StoppedBefore.Value;
                var stopTile = new Vector2(stopAt.x, stopAt.y);
                MarkTile(stopTile);
                string why = InTheWay(game.State, stopTile);
                if (why.StartsWith("Something") && roadRefusal != null) why = catalog.ReasonText(roadRefusal);
                CursorText += ". Stops before " + why.ToLower();
            }
        }

        // The way items will flow on the drawn belt: an arrow head on its last tile, and the words when it runs back toward its start.
        void FlowHeadAndWords(IUiGame game, UiResult res)
        {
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
                // A belt ending on another belt's side joins it now (side join, 9 Nov): no merge words.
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
            if (taker.id == s.hearthfire.id) return "Runs toward the Hearthfire";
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
            routeNote = null; routeMark = null;
            if (hit.kind != Picked.Kind.Building && hit.kind != Picked.Kind.Hearthfire)
            {
                bool wasRouting = routeFrom != 0;
                routeFrom = 0; linePending = false; routed = false;
                if (wasRouting) return;
                // One belt piece where the click is, joined to the belt end it touches.
                var piece = PieceAt(SnapPoint(g), game);
                SendPiece(game, piece);
                return;
            }
            string Name(Picked h) => h.kind == Picked.Kind.Hearthfire ? "Hearthfire" : (catalog.Row(h.building.kind)?.label ?? h.building.kind);
            if (routeFrom == 0 || linePending)
            {
                // Refused only on the game's answer: before it comes, the route may start. The game
                // lists no sockets for a junction, yet a route may start from one.
                bool gives = hit.kind == Picked.Kind.Building;
                bool fork = gives && ContentData.Traits(hit.building.kind).FreeJunction;
                if (!fork && game.TrySockets(hit.id, sockets)) { gives = false; foreach (var so in sockets) if (!so.input) gives = true; }
                if (!gives) { routeNote = "The " + Name(hit).ToLower() + " gives nothing out. Tap one that does"; Blocked(game, "PlaceBelt", hit.pos, "gives_nothing", routeNote); return; }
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
                routedFrom = routeFrom; routedTo = routeAskTo;
                routed = true; linePending = true; routeFrom = 0; routeAskTo = 0;
                return;
            }
            if (reason == "unchecked" && Time.unscaledTime - routeAskSince < 2f) { CursorText = "Planning the belt..."; CursorColor = UiKit.Text; return; }
            int routeAskStoredTo = routeAskTo;
            routeAskTo = 0;
            routeNote = catalog.Words.Route(reason, fromName, toName);
            if (reason == "no_output" && game.TryRouteFromJunction(routeFrom, routeAskStoredTo)) routeNote = ReasonWords.FromJunction(fromName);
            routeMark = reason == "no_output" && game.TryRouteOutputAt(routeFrom, routeAskStoredTo, out Vector2 outAt) ? outAt : (Vector2?)null;
            routeFrom = 0;
            // Once per tap: the retries above return before this line while the answer is "unchecked".
            Vector2? askedAt = routeAskStoredTo == s.hearthfire.id ? s.hearthfire.pos : toB != null ? toB.pos : (Vector2?)null;
            Blocked(game, "PlaceBelt", askedAt, reason, routeNote);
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
            var bill = new Dictionary<string, double>();
            foreach (var kv in Row.cost) bill[kv.Key] = Row.LineCost(kv.Key, priced);
            // The price goes under the words as pictures and "have/need" (11 Nov); the words keep the
            // tiles, and say what refined will be spent when it fills in ("4 stone + 3 blocks").
            CursorBill.Clear();
            foreach (var kv in bill) CursorBill[kv.Key] = Mathf.CeilToInt((float)kv.Value - 0.001f);
            foreach (var kv in bill)
                if (WoodPay.FromRefined(bill, PileNow, kv.Key) > 0) { sb.Append(", spends ").Append(WoodPay.Words(bill, PileNow, catalog.ItemName)); break; }
            return sb.ToString();
        }

        // The line drawn now, in words. A belt counts the tiles it will lay, without an end that already
        // holds something; a wall counts its edges, until the game's own plan arrives (ShowWallPlan).
        string DrawnCost(IUiGame game, List<Vector2> line = null)
        {
            line ??= pts;
            float len = Length(line);
            if (Row.mode != PlaceMode.Belt || line.Count < 2) return LineCostText(len / Tile, len / Tile);
            int n = TilePlan.NewTiles(len / Tile, Taken(line[0], game), Taken(line[line.Count - 1], game));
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
                // The overflow junction has a front that R turns; the plain junction has none.
                case PlaceMode.Junction: return new PlaceBuilding { kind = Row.kind, pos = p, rotation = HasFront ? Rotation : 0, byPlayer = true };
                case PlaceMode.Gate:
                    var dir = Dir(GateRot + 90) * (Row.size / 2f);
                    return new PlaceWall { from = p - dir, to = p + dir, kind = Row.kind };
                default: return new PlaceBuilding { kind = Row.kind, pos = p, rotation = Rot, byPlayer = true };
            }
        }

        void BuildLineCommands()
        {
            cmds.Clear();
            if (Row.mode == PlaceMode.Belt)
            {
                var belt = new PlaceBelt { kind = BeltKind };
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
            if (cmds.Count == 0)   // never a silent no (9 Nov)
            {
                bool told = roadReason != null && roadReason != "unchecked";
                string words = "Nothing laid: " + (told ? catalog.Words.Road(roadReason) : ReasonWords.NoReason).ToLower();
                OnStampDone?.Invoke(words);
                Blocked(game, LineTool, at, told ? roadReason : "no_reason", words);
                return;
            }
            float h = Row.mode == PlaceMode.Wall ? 1.2f : 0.25f;
            if (Row.mode == PlaceMode.Belt && cmds.Count > 0 && cmds[0] is PlaceBelt sentBelt)
            {
                // What he saw when he let go is what is sent, tile for tile (14 Nov, case 26): the release frame works the line
                // out again, and a late answer from the game could change it; then the last ghost goes instead.
                bool same = SamePoints(lastGhost, sentBelt.points);
                Debug.Log("ui: belt release, ghost " + PointsWords(lastGhost) + " | worked out " + PointsWords(sentBelt.points) + " | " + (same || lastGhost.Count < 2 ? "same" : "differs, the ghost is sent"));
                if (!same && lastGhost.Count >= 2) { sentBelt.points.Clear(); sentBelt.points.AddRange(lastGhost); }
                Debug.Log("ui: belt sent with " + sentBelt.points.Count + " points, " + (roadWay ?? "?") + ", pressed on " + (sentBelt.pressedOn?.ToString() ?? "-") + ", released on " + (sentBelt.releasedOn?.ToString() ?? "-"));
                // A line laid only up to a blocking tile says so once it is down (13 Nov evening: 2 of 7 tiles, silently).
                var cutAnswer = Ask(game, sentBelt, out bool askedBefore);
                var cutLine = askedBefore ? CutAtBlock(game, cutAnswer, sentBelt.points) : null;
                if (cutLine != null) { OnStampDone?.Invoke(cutLine.Value.Done); lastCutWords = cutLine.Value.Done; }
                // No answer asked yet (14 Nov, his half line to the combiner, no words): the laid answer itself says it.
                else if (!askedBefore)
                {
                    var sentPts = new List<Vector2>(sentBelt.points);
                    var first = sentBelt;
                    var shape0 = new Pending { line = true, size = Row.size, height = h };
                    shape0.pts.AddRange(sentPts);
                    SendTracked(game, first, at, shape0, rowEntry, r =>
                    {
                        var late = CutAtBlock(game, r, sentPts);
                        if (late != null) { OnStampDone?.Invoke(late.Value.Done); lastCutWords = late.Value.Done; }
                    });
                    for (int i = 1; i < cmds.Count; i++) SendOne(game, cmds[i], at, h);
                    return;
                }
            }
            foreach (var c in cmds) SendOne(game, c, at, h);
        }

        readonly List<Vector2> lastGhost = new List<Vector2>();
        public IReadOnlyList<Vector2> LastGhost => lastGhost;   // shots: case 26, the ghost against what is laid
        static bool SamePoints(List<Vector2> a, List<Vector2> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if ((a[i] - b[i]).sqrMagnitude > 0.0001f) return false;
            return true;
        }
        public static string PointsWords(List<Vector2> pts) => pts == null || pts.Count == 0 ? "none" : string.Join(" ", pts.ConvertAll(q => "(" + q.x.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "," + q.y.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + ")"));

        void SendOne(IUiGame game, UiCommand c, Vector2 at, float h)
        {
            var shape = new Pending { line = true, size = Row.size, height = h };
            if (c is PlaceBelt b) shape.pts.AddRange(b.points);
            else if (c is PlaceWall w) { if (w.points.Count >= 2) shape.pts.AddRange(w.points); else { shape.pts.Add(w.from); shape.pts.Add(w.to); } }
            SendNow(game, c, at, shape);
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

        static Vector2 Dir(int deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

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
                var d = Dir(GateRot + 90) * (s / 2f);
                ghost.Bar(p - d, p + d, 0.6f, 1.6f, col);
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
            // Unity's positive turn is clockwise from above, the same as the sim's rotation.
            ghost.Box(Ghost.Ground(p, 0.05f), new Vector3(s, 0.1f, s), Rot, col);
            // Towers are drawn at 70 percent in the world, so their ghost body matches.
            float k = Row.isTower ? 0.7f : 1f;
            ghost.Box(Ghost.Ground(p, Row.height * 0.3f * k), new Vector3(s * 0.75f * k, Row.height * 0.6f * k, s * 0.75f * k), Rot, col);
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
                        if (((b.from - r.to).sqrMagnitude < 0.01f || (b.to - r.from).sqrMagnitude < 0.01f) && !Fork(s, b.from) && !Fork(s, b.to)) { run.Add(b); grew = true; break; }
                }
            }
        }

        // A point where more than two belt ends meet: the run stops there, as the sim's RemoveBeltRun does (14 Nov).
        static bool Fork(UiState s, Vector2 q)
        {
            int ends = 0;
            foreach (var b in s.belts) { if ((b.from - q).sqrMagnitude < 0.01f) ends++; if ((b.to - q).sqrMagnitude < 0.01f) ends++; }
            return ends > 2;
        }

        // Take down: press and stay still on a belt (14 Nov, Yassine) and after HoldForRun the whole joined line goes
        // (RemoveBeltRun), its tiles lighting up while the press builds. A short click takes one tile; moving off sweeps.
        public const float HoldForRun = 0.5f;
        int holdBelt; float holdSince; Vector2 holdScreen, holdAt;
        public float HoldProgress => holdBelt == 0 ? 0f : Mathf.Clamp01((Time.unscaledTime - holdSince) / HoldForRun);   // shots

        // True while a hold on a belt is deciding; it draws and sends what it decides.
        bool BeltHold(UiInput input, IUiGame game)
        {
            if (holdBelt == 0) return false;
            var s = game.State;
            var piece = s.belts.Find(b => b.id == holdBelt);
            if (piece == null) { holdBelt = 0; return false; }
            int id = holdBelt;
            if (!input.leftHeld)
            {
                // A short click: this tile, as before.
                holdBelt = 0;
                SendNow(game, new Remove { id = id }, holdAt, new Pending { a = holdAt, size = 0.5f, height = 0.1f });
                return true;
            }
            if ((input.mouse - holdScreen).magnitude > 12f)
            {
                // He moved: the sweep, starting with the tile he pressed.
                holdBelt = 0;
                SendNow(game, new Remove { id = id }, holdAt, new Pending { a = holdAt, size = 0.5f, height = 0.1f });
                return false;
            }
            FindRun(s, piece);
            float t = HoldProgress;
            var lit = new Color(1f, 0.25f, 0.2f, 0.2f + 0.45f * t);
            foreach (var b in run) BeltBars(ghost, b, 0.8f, 0.4f + 0.3f * t, lit);
            CursorText = run.Count > 1 ? "Keep holding: the whole line (" + run.Count + " tiles)" : "Take down this belt tile"; CursorColor = UiKit.Text;
            if (t < 1f) return true;
            holdBelt = 0;
            var shape = new Pending { line = true, size = 0.8f, height = 0.1f };
            foreach (var b in run) { shape.pts.Add(b.from); shape.pts.Add(b.to); sweepDone.Add(b.id); }
            SendNow(game, new RemoveBeltRun { id = id }, holdAt, shape);
            return true;
        }

        // Take down and Repair act on a press, and while it is held on everything passed over. With a
        // mouse that is the left button; on touch the Place button, the map sliding under the cross.
        readonly HashSet<int> sweepDone = new HashSet<int>();
        readonly HashSet<Vector2> bridgesTaken = new HashSet<Vector2>();
        bool sweeping, heldLast, actedThisHold;
        public bool PlaceHeld { get; set; }

        // True on the frame of the press. sweep says this is a later frame of the same hold.
        bool SweepPress(UiInput input, out bool sweep)
        {
            bool press;
            if (ConfirmMode)
            {
                // The button's click comes on release: a hold has acted by then, so it is ignored.
                press = (PlaceHeld && !heldLast) || runRequested || (confirmRequested && !actedThisHold);
                sweep = PlaceHeld && !press;
                actedThisHold = PlaceHeld;
                heldLast = PlaceHeld;
                confirmRequested = false;
            }
            else
            {
                press = input.leftDown && !input.overUi;
                sweep = !press && sweeping && input.leftHeld;
                sweeping = press || (sweeping && input.leftHeld);
            }
            if (press) { sweepDone.Clear(); bridgesTaken.Clear(); }
            return press;
        }

        void DismantleFrame(UiInput input, Vector2 g, IUiGame game)
        {
            var state = game.State;
            bool take = SweepPress(input, out bool sweep);
            bool wantRun = runRequested;
            runRequested = false;
            if (!ConfirmMode && BeltHold(input, game)) return;
            var hit = Picked.At(state, g, catalog, false);
            TargetIsBelt = false;
            bool tree = hit.kind == Picked.Kind.Node && hit.node.kind == "woods";
            if (hit.kind == Picked.Kind.None || (hit.kind == Picked.Kind.Node && !tree) || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Gap)
            {
                CursorText = ConfirmMode ? "Slide the map to a building, a belt, a wall or a tree" : "Click a building, a belt, a wall or a tree"; CursorColor = UiKit.Text;
                return;
            }
            var red = new Color(1f, 0.25f, 0.2f, 0.55f);
            var pale = new Color(1f, 0.45f, 0.35f, 0.3f);
            bool isBelt = hit.kind == Picked.Kind.Belt, crossed = false;
            var heldTile = SnapPoint(g);
            if (isBelt)
            {
                var piece = state.belts.Find(b => b.id == hit.id);
                crossed = piece != null && piece.bridge && state.belts.Exists(b => b != piece && OnTile(b, heldTile));
                if (piece != null) FindRun(state, piece); else run.Clear();
                TargetIsBelt = run.Count > 1;
                foreach (var b in run) if (b != piece) BeltBars(ghost, b, 0.7f, 0.4f, pale);
            }
            if (hit.kind == Picked.Kind.Building || tree) ghost.Box(Ghost.Ground(hit.pos, 0.6f), new Vector3(hit.size, 1.2f, hit.size), 0, red);
            else if (isBelt) BeltBars(ghost, new UiBelt { from = hit.from, to = hit.to }, 0.8f, 0.6f, red);
            else ghost.Bar(hit.from, hit.to, 0.8f, 0.6f, red);
            var check = Ask(game, new Remove { id = hit.id }, out _);
            string unit = "tile";
            string name = hit.kind == Picked.Kind.Building ? (catalog.Row(hit.building.kind)?.label ?? hit.building.kind) : isBelt ? "belt " + unit : "wall";
            bool comingDown = UiCatalog.ComingDown(state, hit.id);
            if (!check.ok) { CursorText = catalog.ReasonText(check.reason, state, hit.id); CursorColor = UiKit.Bad; }
            // Already on its way out (12 Nov): a second Take down does nothing, so the cursor says so, no toggle.
            else if (comingDown) { CursorText = "Already coming down"; CursorColor = UiKit.TextDim; }
            else if (TargetIsBelt)
            {
                CursorText = ConfirmMode
                    ? "Take down this " + unit + ", or the whole run (" + run.Count + " " + unit + "s)"
                    : "Click: this " + unit + ". Shift click: the whole run (" + run.Count + " " + unit + "s)";
                CursorColor = UiKit.Text;
            }
            else if (tree) { CursorText = "Take down the tree (no wood)"; CursorColor = UiKit.Text; }
            else { CursorText = "Take down the " + name.ToLower(); CursorColor = UiKit.Text; }
            if (crossed && check.ok && !comingDown) CursorText += ". Takes the bridge first";

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool whole = TargetIsBelt && (ConfirmMode ? wantRun : shift);
            // A hold takes each new thing it passes, one piece at a time, and skips what the game refuses
            // and what is already coming down: a second Take down would stop that one. The belt under a
            // bridge the hold just took stays: it needs its own click.
            if (sweep && check.ok && !comingDown && !sweepDone.Contains(hit.id) && !bridgesTaken.Contains(heldTile)) take = true;
            if (!take) return;
            sweepDone.Add(hit.id);
            if (crossed) bridgesTaken.Add(heldTile);
            // A fresh mouse press on a belt, no shift: wait to see if it is a click, a hold or a sweep (BeltHold).
            if (!ConfirmMode && isBelt && !whole && !sweep)
            {
                holdBelt = hit.id; holdSince = Time.unscaledTime; holdScreen = input.mouse; holdAt = hit.pos;
                return;
            }
            if (whole)
            {
                var shape = new Pending { line = true, size = 0.8f, height = 0.1f };
                foreach (var b in run) { shape.pts.Add(b.from); shape.pts.Add(b.to); sweepDone.Add(b.id); }
                SendNow(game, new RemoveBeltRun { id = hit.id }, hit.pos, shape);
            }
            else
                SendNow(game, new Remove { id = hit.id }, hit.pos, new Pending { a = hit.pos, size = 0.5f, height = 0.1f });
        }

        // Repair: a press on a damaged wall mends it whole from the pile, and the game names the price.
        void RepairFrame(UiInput input, Vector2 g, IUiGame game)
        {
            bool mend = SweepPress(input, out bool sweep);
            runRequested = false;
            var hit = Picked.At(game.State, g, catalog, false);
            if (hit.kind != Picked.Kind.Wall)
            {
                CursorText = ConfirmMode ? "Slide the map to a damaged wall" : "Click a damaged wall"; CursorColor = UiKit.Text;
                return;
            }
            var check = Ask(game, new RepairWall { id = hit.id }, out _);
            ghost.Bar(hit.from, hit.to, 0.8f, 0.6f, check.ok ? new Color(0.3f, 1f, 0.45f, 0.55f) : new Color(1f, 0.25f, 0.2f, 0.55f));
            CursorColor = check.ok ? UiKit.Text : UiKit.Bad;
            CursorText = check.ok ? "Mend: " + WoodPay.Words(WoodPay.Of(check.cost), PileNow, catalog.ItemName)
                : check.missing != null && check.missing.Count > 0 ? "Mend: " + catalog.Words.Short(check.missing)
                : catalog.ReasonText(check.reason, game.State, hit.id);
            if (mend || (sweep && check.ok && !sweepDone.Contains(hit.id)))
            {
                sweepDone.Add(hit.id);
                SendNow(game, new RepairWall { id = hit.id }, hit.pos, new Pending { a = hit.pos, size = 0.5f, height = 0.1f });
            }
        }
    }
}
