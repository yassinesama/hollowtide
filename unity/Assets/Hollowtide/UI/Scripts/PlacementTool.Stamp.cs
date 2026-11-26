using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // Copy and stamp, and undo. Drag a box over what is built: it becomes a stamp, cropped to what is
    // inside. The stamp hangs on the mouse (on a phone it stays where the finger left it and Place lays
    // it), R turns it, every piece shows green or red on its own, and a click lays the green ones and
    // skips the rest. A piece already standing there counts as placed. Everything goes through the
    // existing commands, so the game still decides.
    public partial class PlacementTool
    {
        static readonly Color SameGhost = new Color(0.6f, 0.75f, 1f, 0.3f);
        static readonly Color LockedGhost = new Color(0.55f, 0.55f, 0.58f, 0.45f);
        static readonly Color BoxGhost = new Color(1f, 1f, 1f, 0.8f);

        public Blueprint Stamp { get; private set; }
        public bool Copying => Row != null && Row.mode == PlaceMode.Stamp && Stamp == null;
        Vector2 boxFrom, boxTo;
        bool boxing;
        readonly HashSet<int> skip = new HashSet<int>();
        readonly List<string> reasons = new List<string>();

        public void Hold(Blueprint stamp) { Stamp = stamp; boxing = false; moveGroup = null; }
        public void TurnStamp() { if (Stamp != null) Stamp = Stamp.Turned(); }

        static int TileIndex(float v) => Mathf.FloorToInt(v / Tile);
        static Vector2 TileCentre(int x, int y) => new Vector2((x + 0.5f) * Tile, (y + 0.5f) * Tile);
        // Where a building n tiles square stands when its lower left tile is (x, y): an even side on a tile corner, an odd one on a centre.
        static Vector2 Foot(int x, int y, int n) => new Vector2((x + n * 0.5f) * Tile, (y + n * 0.5f) * Tile);

        // ----- a box selection copied (Ctrl or Cmd C, the Copy button) or moved (E, the Move button) -----
        // Copy: the group's buildings and walls, with every belt tile inside their box, become the stamp in hand; the stamp
        // tool does the rest. Move: the same ghost, without walls; a click sends one MoveGroup and the sim moves it all or
        // says why not.
        MoveGroup moveGroup;      // set while a group is in hand to be moved: its ids and its box before the move
        public bool MovingGroup => moveGroup != null;

        // Puts the group in hand. Returns how many pieces it holds (0: nothing that can be copied or moved, nothing changes).
        public int HoldGroup(UiState s, IReadOnlyList<GroupMember> members, bool move)
        {
            var buildingIds = new HashSet<int>(); var wallIds = new HashSet<int>();
            foreach (var m in members)
                if (m.thing == GroupThing.Building) buildingIds.Add(m.id);
                else if (m.thing == GroupThing.Wall && !move) wallIds.Add(m.id);
            var found = new List<BpPiece>();
            var mg = move ? new MoveGroup() : null;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            foreach (var b in s.buildings)
            {
                if (!buildingIds.Contains(b.id) || b.wrecked || b.id == s.hearthfire.id) continue;
                int n = catalog.Row(b.kind)?.tiles ?? 1;
                int x = Mathf.RoundToInt(b.pos.x / Tile - n * 0.5f), y = Mathf.RoundToInt(b.pos.y / Tile - n * 0.5f);
                found.Add(new BpPiece { kind = ContentData.Traits(b.kind).FreeJunction ? BpKind.Fork : BpKind.Building, name = b.kind, x = x, y = y, rotation = b.rotation, size = n });
                mg?.buildingIds.Add(b.id);
                x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); x1 = Mathf.Max(x1, x + n - 1); y1 = Mathf.Max(y1, y + n - 1);
            }
            foreach (var w in s.walls)
            {
                if (!wallIds.Contains(w.id)) continue;
                int ax = Mathf.RoundToInt(w.from.x / Tile), ay = Mathf.RoundToInt(w.from.y / Tile), bx = Mathf.RoundToInt(w.to.x / Tile), by = Mathf.RoundToInt(w.to.y / Tile);
                found.Add(new BpPiece { kind = BpKind.Wall, name = w.kind, x = ax, y = ay, x2 = bx, y2 = by });
                x0 = Mathf.Min(x0, Mathf.Min(ax, bx)); y0 = Mathf.Min(y0, Mathf.Min(ay, by)); x1 = Mathf.Max(x1, Mathf.Max(ax, bx) - 1); y1 = Mathf.Max(y1, Mathf.Max(ay, by) - 1);
            }
            if (found.Count == 0) return 0;
            // The belts inside the box go with it: the links between the buildings.
            foreach (var b in s.belts)
            {
                var c = (b.from + b.to) / 2f;
                int x = TileIndex(c.x), y = TileIndex(c.y);
                if (x < x0 || x > x1 || y < y0 || y > y1) continue;
                found.Add(new BpPiece { kind = BpKind.Belt, name = catalog.PlainBelt?.kind, x = x, y = y, outSide = SideOf(BeltRun(b)) });
                mg?.beltIds.Add(b.id);
            }
            if (found.Count > Blueprint.MaxPieces) return 0;
            var stamp = Blueprint.From(null, found);
            var stampRow = catalog.Row("stamp");
            if (stampRow == null) return 0;
            Cancel();
            Row = stampRow;
            Stamp = stamp;
            if (mg != null)
            {
                // Blueprint.From crops to the pieces: its lower left tile is the box's (walls are left out of a move).
                mg.boxX = x0; mg.boxY = y0; mg.boxW = stamp.width; mg.boxH = stamp.height;
                moveGroup = mg;
            }
            return found.Count;
        }

        // The group in hand to be moved: all of it plain (the game checks the whole move at once), a click sends MoveGroup.
        void MoveGroupFrame(UiInput input, Vector2 g, IUiGame game)
        {
            var (ox, oy) = Stamp.Corner(TileIndex(g.x), TileIndex(g.y));
            int turns = ((Stamp.turns % 4) + 4) % 4;
            bool still = ox == moveGroup.boxX && oy == moveGroup.boxY && turns == 0;
            var cmd = new MoveGroup { dx = ox - moveGroup.boxX, dy = oy - moveGroup.boxY, turns = turns, boxX = moveGroup.boxX, boxY = moveGroup.boxY, boxW = moveGroup.boxW, boxH = moveGroup.boxH };
            cmd.buildingIds.AddRange(moveGroup.buildingIds); cmd.beltIds.AddRange(moveGroup.beltIds);
            // The sim checks the whole move (5db6a84): green, or red with its reason; plain while it has not answered.
            bool sure = false;
            var check = still ? default(UiResult) : Ask(game, cmd, out sure);
            bool known = !still && sure;
            bool no = known && !check.ok;
            for (int i = 0; i < Stamp.pieces.Count; i++)
            {
                var p = Stamp.pieces[i];
                var (a, b) = PieceAtMap(p, ox, oy);
                DrawPiece(p, a, b, still ? SameGhost : no ? RedGhost : known ? GreenGhost : PlainGhost);
            }
            int n = moveGroup.buildingIds.Count, belts = moveGroup.beltIds.Count;
            CursorText = no ? "Cannot move here: " + catalog.ReasonText(check.reason).ToLower() + ". R turns it, Escape puts it back"
                : (still ? "Where it stands now. " : "") + "Move " + n + (n == 1 ? " building" : " buildings") + (belts > 0 ? " and " + belts + " belt tiles" : "")
                + (ConfirmMode ? ". Tap Place to drop it" : ". R turns it, click drops it, Escape puts it back");
            CursorColor = no ? UiKit.Bad : UiKit.Text;
            bool lay = ConfirmMode ? confirmRequested : input.leftDown && !input.overUi;
            confirmRequested = false;
            if (!lay || still || no) return;
            Debug.Log("ui: move group, " + n + " buildings and " + belts + " belt tiles by " + cmd.dx + ", " + cmd.dy + " tiles, " + turns + " quarter turns");
            var done = OnStampDone;
            game.Send(cmd, r => { if (!r.ok) done?.Invoke("Not moved: " + catalog.ReasonText(r.reason).ToLower()); });
            Cancel();
        }

        void StampFrame(UiInput input, Vector2 g, IUiGame game)
        {
            if (Stamp == null) { BoxFrame(input, g, game); return; }
            if (moveGroup != null) { MoveGroupFrame(input, g, game); return; }
            var state = game.State;
            var (ox, oy) = Stamp.Corner(TileIndex(g.x), TileIndex(g.y));
            skip.Clear(); reasons.Clear();
            var bill = new StampBill();
            int green = 0, same = 0, locked = 0, red = 0;
            for (int i = 0; i < Stamp.pieces.Count; i++)
            {
                var p = Stamp.pieces[i];
                var (a, b) = PieceAtMap(p, ox, oy);
                if (Stands(p, a, b, state)) { skip.Add(i); same++; DrawPiece(p, a, b, SameGhost); continue; }
                var check = Ask(game, Probe(p, a, b), out bool sure);
                bool yes = !sure || check.ok;
                string why = yes ? null : check.reason;
                if (yes && !bill.Pay(PriceOf(p), k => state.Pile(k), out string missing)) { yes = false; why = "not_enough_" + missing; }
                if (yes) green++;
                else
                {
                    skip.Add(i);
                    if (why != null && why.StartsWith("locked")) locked++; else { red++; if (!reasons.Contains(why)) reasons.Add(why); }
                }
                DrawPiece(p, a, b, yes ? (sure ? GreenGhost : PlainGhost) : why != null && why.StartsWith("locked") ? LockedGhost : RedGhost);
            }
            var words = new System.Text.StringBuilder();
            words.Append(green).Append(green == 1 ? " piece" : " pieces");
            foreach (var kv in bill.Items) words.Append(", ").Append(StampBill.Shown(kv.Value)).Append(' ').Append(catalog.ItemName(kv.Key));
            if (same > 0) words.Append(", ").Append(same).Append(" already there");
            if (locked > 0) words.Append(", ").Append(locked).Append(" locked");
            if (red > 0) words.Append(", ").Append(red).Append(" skipped: ").Append(catalog.ReasonText(reasons[0]).ToLower());
            words.Append(ConfirmMode ? ". Tap Place" : ". R turns it, click lays it");
            CursorText = words.ToString();
            CursorColor = green > 0 ? UiKit.Text : UiKit.Bad;

            bool lay = ConfirmMode ? confirmRequested : input.leftDown && !input.overUi;
            confirmRequested = false;
            if (lay && green > 0) LayStamp(game, ox, oy);
        }

        // Where a piece lands: a tile's centre (a), or a wall's two tile corners (a, b).
        (Vector2, Vector2) PieceAtMap(BpPiece p, int ox, int oy)
        {
            if (p.kind == BpKind.Wall) return (new Vector2((ox + p.x) * Tile, (oy + p.y) * Tile), new Vector2((ox + p.x2) * Tile, (oy + p.y2) * Tile));
            var c = Foot(ox + p.x, oy + p.y, p.Side);
            return (c, c);
        }

        // Is this exact piece already standing there?
        bool Stands(BpPiece p, Vector2 a, Vector2 b, UiState s)
        {
            switch (p.kind)
            {
                case BpKind.Belt:
                    var belt = BeltOnTile(s, a);
                    return belt != null && SideOf(BeltRun(belt)) == p.outSide;
                case BpKind.Wall:
                    var mid = (a + b) / 2f;
                    foreach (var w in s.walls) if (w.kind == p.name && ((w.from + w.to) / 2f - mid).sqrMagnitude < 0.01f) return true;
                    return false;
                default:
                    foreach (var o in s.buildings)
                        if ((o.pos - a).sqrMagnitude < 0.01f && o.kind == p.Kind && !o.wrecked) return p.kind != BpKind.Building || o.rotation == p.rotation;
                    return false;
            }
        }

        // The command that asks the game about one piece on its own.
        UiCommand Probe(BpPiece p, Vector2 a, Vector2 b)
        {
            switch (p.kind)
            {
                case BpKind.Belt: return new PlaceBeltPiece { pos = a, toSide = p.outSide };
                case BpKind.Fork: case BpKind.Merge: return new PlaceBuilding { kind = p.Kind, pos = a, rotation = 0, byPlayer = true };
                case BpKind.Wall: return WallStep(p, a, b);
                default: return new PlaceBuilding { kind = p.name, pos = a, rotation = p.rotation, byPlayer = true };
            }
        }

        static UiCommand WallStep(BpPiece p, Vector2 a, Vector2 b)
        {
            var wall = new PlaceWall { kind = p.name, from = a, to = b };
            wall.points.Add(a); wall.points.Add(b);
            return wall;
        }

        IEnumerable<KeyValuePair<string, float>> PriceOf(BpPiece p)
        {
            var row = catalog.Row(p.Kind);
            if (row == null) yield break;
            foreach (var kv in row.cost) yield return new KeyValuePair<string, float>(kv.Key, row.Rate(kv.Key));
        }

        void DrawPiece(BpPiece p, Vector2 a, Vector2 b, Color col)
        {
            float t = Tile;
            switch (p.kind)
            {
                case BpKind.Wall: ghost.Bar(a, b, 0.5f, 1.2f, col); break;
                case BpKind.Belt: DrawTile(ghost, new UiTile { pos = a, fromSide = (p.outSide + 2) % 4, toSide = p.outSide }, BeltWidth, 0.25f, col); break;
                default:
                    float side = p.Side * t - 0.1f * t;
                    ghost.Box(Ghost.Foot(a, side / 2f, 0.3f), new Vector3(side, p.kind == BpKind.Building ? 0.9f : 0.55f, side), p.rotation, col);
                    break;
            }
        }

        // Lays what is green, buildings first. Anything the game still refuses is told once at the end.
        void LayStamp(IUiGame game, int ox, int oy)
        {
            var entry = new UndoEntry();
            undo.Add(entry);
            Vector2 at = TileCentre(ox + Stamp.width / 2, oy + Stamp.height / 2);
            var steps = Stamp.Steps(skip);
            int waiting = steps.Count, refused = 0; string firstWhy = null;
            foreach (var step in steps)
            {
                var (cmd, shape) = StepCommand(step, ox, oy);
                SendTracked(game, cmd, at, shape, entry, r =>
                {
                    if (!r.ok) { refused++; firstWhy ??= r.reason; }
                    if (--waiting == 0 && refused > 0) OnStampDone?.Invoke(refused + " not laid: " + catalog.ReasonText(firstWhy).ToLower());
                });
            }
        }

        public System.Action<string> OnStampDone;

        (UiCommand, Pending) StepCommand(BpStep step, int ox, int oy)
        {
            var p = step.piece;
            if (step.points != null)
            {
                var belt = new PlaceBelt();
                foreach (var (x, y) in step.points) belt.points.Add(TileCentre(ox + x, oy + y));
                var line = new Pending { line = true, size = Row.size, height = 0.25f };
                line.pts.AddRange(belt.points);
                return (belt, line);
            }
            var (a, b) = PieceAtMap(p, ox, oy);
            var box = new Pending { a = a, size = Tile * 0.9f, height = 0.5f };
            if (p.kind == BpKind.Wall)
            {
                var edge = new Pending { line = true, size = 0.5f, height = 1.2f };
                edge.pts.Add(a); edge.pts.Add(b);
                return (WallStep(p, a, b), edge);
            }
            return (Probe(p, a, b), box);
        }

        // ----- the box -----
        void BoxFrame(UiInput input, Vector2 g, IUiGame game)
        {
            bool second = false;
            if (ConfirmMode && confirmRequested)
            {
                confirmRequested = false;
                if (boxing) second = true; else { boxing = true; boxFrom = g; }
            }
            if (input.leftDown && !input.overUi) { boxing = true; boxFrom = g; }
            Dragging = boxing;
            if (!boxing)
            {
                CursorText = ConfirmMode ? "Tap Place on one corner of what you built, slide the map, tap Place on the other" : "Drag a box over what you built to copy it, or pick a saved stamp";
                CursorColor = UiKit.Text;
                return;
            }
            boxTo = g;
            int x0 = Mathf.Min(TileIndex(boxFrom.x), TileIndex(boxTo.x)), x1 = Mathf.Max(TileIndex(boxFrom.x), TileIndex(boxTo.x));
            int y0 = Mathf.Min(TileIndex(boxFrom.y), TileIndex(boxTo.y)), y1 = Mathf.Max(TileIndex(boxFrom.y), TileIndex(boxTo.y));
            var found = Boxed(game.State, x0, y0, x1, y1);
            DrawBox(x0, y0, x1, y1);
            foreach (var p in found) { var (a, b) = PieceAtMap(p, 0, 0); DrawPiece(p, a, b, GreenGhost); }
            CursorText = found.Count == 0 ? "Nothing built in the box" : found.Count > Blueprint.MaxPieces ? "Too much for one stamp: " + found.Count + " of " + Blueprint.MaxPieces + " pieces" : found.Count + (ConfirmMode ? " pieces. Tap Place to copy" : " pieces. Let go to copy");
            CursorColor = found.Count == 0 || found.Count > Blueprint.MaxPieces ? UiKit.Bad : UiKit.Text;
            if (ConfirmMode ? !second : !input.leftUp && input.leftHeld) return;
            boxing = false; Dragging = false;
            if (found.Count > 0 && found.Count <= Blueprint.MaxPieces) Stamp = Blueprint.From(null, found);
        }

        void DrawBox(int x0, int y0, int x1, int y1)
        {
            Vector2 a = new Vector2(x0, y0) * Tile, b = new Vector2(x1 + 1, y1 + 1) * Tile;
            var c = new Vector2(a.x, b.y); var d = new Vector2(b.x, a.y);
            ghost.Over.Bar(a, c, 0.15f, 0.1f, BoxGhost); ghost.Over.Bar(c, b, 0.15f, 0.1f, BoxGhost);
            ghost.Over.Bar(b, d, 0.15f, 0.1f, BoxGhost); ghost.Over.Bar(d, a, 0.15f, 0.1f, BoxGhost);
        }

        // What stands in the box, in map tiles. The Hearthfire and ruins are not copied.
        List<BpPiece> Boxed(UiState s, int x0, int y0, int x1, int y1)
        {
            var found = new List<BpPiece>();
            bool Inside(int x, int y) => x >= x0 && x <= x1 && y >= y0 && y <= y1;
            foreach (var b in s.buildings)
            {
                int n = catalog.Row(b.kind)?.tiles ?? 1;
                // Its lower left tile; a building counts as in the box when its middle is.
                int x = Mathf.RoundToInt(b.pos.x / Tile - n * 0.5f), y = Mathf.RoundToInt(b.pos.y / Tile - n * 0.5f);
                if (b.wrecked || !Inside(TileIndex(b.pos.x), TileIndex(b.pos.y))) continue;
                var kind = ContentData.Traits(b.kind).FreeJunction ? BpKind.Fork : BpKind.Building;
                found.Add(new BpPiece { kind = kind, name = b.kind, x = x, y = y, rotation = b.rotation, size = n });   // a reinforced building copies as plain
            }
            foreach (var b in s.belts)
            {
                var c = (b.from + b.to) / 2f;
                int x = TileIndex(c.x), y = TileIndex(c.y);
                if (Inside(x, y)) found.Add(new BpPiece { kind = BpKind.Belt, name = catalog.PlainBelt?.kind, x = x, y = y, outSide = SideOf(BeltRun(b)) });
            }
            foreach (var w in s.walls)
            {
                int ax = Mathf.RoundToInt(w.from.x / Tile), ay = Mathf.RoundToInt(w.from.y / Tile), bx = Mathf.RoundToInt(w.to.x / Tile), by = Mathf.RoundToInt(w.to.y / Tile);
                if (Mathf.Min(ax, bx) >= x0 && Mathf.Max(ax, bx) <= x1 + 1 && Mathf.Min(ay, by) >= y0 && Mathf.Max(ay, by) <= y1 + 1)
                    found.Add(new BpPiece { kind = BpKind.Wall, name = w.kind, x = ax, y = ay, x2 = bx, y2 = by });
            }
            return found;
        }

        // ----- undo -----
        // What one placement laid, found again by where it stands when the undo comes: a belt has one
        // id per tile and the game answers only the first.
        class UndoEntry
        {
            public readonly List<Vector2> tiles = new List<Vector2>();
            public readonly List<Vector2> edges = new List<Vector2>();   // wall pieces, by their middles
            public readonly List<int> downs = new List<int>();   // take downs: undo calls them off while they are under way (12 Nov)
            // Things taken down, as they stood (26 Nov, FTT-258): once a take down has finished the thing is gone, and undo puts it back.
            public readonly List<Gone> gone = new List<Gone>();
            // A junction laid over another merge kind swaps it in place (sim b4b62c2): undo lays the old kind back, it does not take it down.
            public readonly List<(int id, string kind, int rotation)> swaps = new List<(int, string, int)>();
            public float at;
            public bool Holds(PlacementTool t, UiState s) => UndoHold.Holds(tiles.Count, edges.Count, swaps.Exists(w => s.buildings.Exists(b => b.id == w.id)), downs.Exists(id => StillComingDown(s, id)), gone.FindAll(g => !t.Stands(s, g)).Count);
        }

        // A thing taken down, as it stood when the take down was accepted: enough to put it back where it was.
        class Gone
        {
            public bool wall, belt;
            public string kind; public Vector2 pos, from, to; public int rotation;
        }

        // The thing as the state shows it, or null for what undo does not bring back (a trap, a ruin).
        static Gone GoneOf(UiState s, int id)
        {
            var b = s.buildings.Find(x => x.id == id);
            if (b != null) return new Gone { kind = b.kind, pos = b.pos, rotation = b.rotation };
            var w = s.walls.Find(x => x.id == id);
            if (w != null) return new Gone { wall = true, kind = w.kind, from = w.from, to = w.to };
            var t = s.belts.Find(x => x.id == id);
            if (t != null) return new Gone { belt = true, from = t.from, to = t.to };
            return null;
        }

        // Is it standing (or still coming down, which the calling off handles) where it stood.
        bool Stands(UiState s, Gone g)
        {
            if (g.belt) return BeltOnTile(s, SnapPoint((g.from + g.to) / 2f)) != null;
            if (g.wall) return s.walls.Exists(w => ((w.from + w.to) / 2f - (g.from + g.to) / 2f).sqrMagnitude < 0.01f);
            return s.buildings.Exists(b => b.kind == g.kind && (b.pos - g.pos).sqrMagnitude < 0.01f);
        }

        static bool StillComingDown(UiState s, int id) =>
            UiCatalog.ComingDown(s, id) || s.buildings.Exists(b => b.id == id && b.takeDownProgress > 0f);

        // A take down the game accepted: one undo calls off every thing taken down within half a second.
        public void NoteTakeDown(int id, UiState s)
        {
            float now = Time.unscaledTime;
            var last = undo.Last;
            if (last == null || (last.downs.Count == 0 && last.gone.Count == 0) || now - last.at > 0.5f) { last = new UndoEntry { at = now }; undo.Add(last); }
            if (!last.downs.Contains(id)) last.downs.Add(id);
            var was = GoneOf(s, id);   // a timed take down still stands in the state when its answer comes
            if (was != null) last.gone.Add(was);
        }

        // A whole run taken down: every tile of it goes into one entry.
        public void NoteTakeDownRun(int id, UiState s)
        {
            var ids = new List<int>();
            RunIds(s, id, ids);
            foreach (int tile in ids) NoteTakeDown(tile, s);
        }

        readonly UndoPlan<UndoEntry> undo = new UndoPlan<UndoEntry>();
        UndoEntry rowEntry;   // while a row is laid: every spot of it lands in one entry
        public bool CanUndo => undo.Count > 0;

        // Sends and notes what landed in the entry, the row's or the stamp's own or a new one.
        void SendTracked(IUiGame game, UiCommand cmd, Vector2 at, Pending shape, UndoEntry entry, System.Action<UiResult> done = null)
        {
            bool places = !(cmd is Remove || cmd is RemoveBeltRun || cmd is MoveBuilding || cmd is RepairWall);
            if (entry == null && places) { entry = new UndoEntry(); undo.Add(entry); }
            var fresh = new List<Vector2>();
            NewTilesOf(cmd, game.State, fresh);
            var was = SwappedOut(cmd, game.State);
            pending.Add(shape);
            var used = cmd is MoveBuilding ? null : Row;   // a move is not a use: only what really went down counts
            game.Send(cmd, r =>
            {
                pending.Remove(shape);
                // The game laid something else than was sent (14 Nov, case 26): said, so a report names who changed it.
                if (cmd is PlaceBelt sentLine && r.ok && r.points != null && r.points.Count >= 2 && !SamePoints(r.points, sentLine.points))
                    Debug.Log("ui: belt laid differs from sent: sent " + PointsWords(sentLine.points) + " | laid " + PointsWords(r.points));
                if (r.ok && used != null) catalog.groupPick[used.group] = used.kind;
                if (r.ok && !(cmd is Remove)) placedSome = true;
                if (r.ok && entry != null && was != null) entry.swaps.Add((was.id, was.kind, was.rotation));
                else if (r.ok && entry != null) Note(cmd, r, entry, fresh, game.State);
                OnApplied?.Invoke(cmd, r, at);
                done?.Invoke(r);
            });
        }

        // The tiles of a belt that hold no belt yet: laying over an end never adds it to the undo.
        void NewTilesOf(UiCommand cmd, UiState s, List<Vector2> into)
        {
            if (cmd is PlaceBeltPiece piece) { if (BeltOnTile(s, piece.pos) == null) into.Add(piece.pos); return; }
            if (cmd is PlaceTrap trap) { foreach (var (x, y) in RowPlan.Spots(trap.from.x, trap.from.y, trap.to.x, trap.to.y, Tile, TrapMaxTiles)) into.Add(new Vector2(x, y)); return; }
            if (!(cmd is PlaceBelt belt)) return;
            for (int i = 1; i < belt.points.Count; i++)
            {
                var a = belt.points[i - 1]; var b = belt.points[i];
                int n = Mathf.RoundToInt((b - a).magnitude / Tile);
                for (int k = i == 1 ? 0 : 1; k <= n; k++)
                {
                    var q = Vector2.Lerp(a, b, n == 0 ? 0f : k / (float)n);
                    if (BeltOnTile(s, q) == null && !Holds(s, q)) into.Add(q);
                }
            }
        }

        // The piece a building command would swap out: one already standing on the same spot with another kind.
        static UiBuilding SwappedOut(UiCommand cmd, UiState s)
        {
            if (!(cmd is PlaceBuilding pb)) return null;
            foreach (var b in s.buildings)
                if ((b.pos - pb.pos).sqrMagnitude < 0.01f && b.kind != pb.kind) return b;
            return null;
        }

        bool Holds(UiState s, Vector2 q)
        {
            var hit = Picked.At(s, q, catalog, false);
            return hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire;
        }

        static void Note(UiCommand cmd, UiResult r, UndoEntry entry, List<Vector2> fresh, UiState s)
        {
            if (cmd is PlaceBuilding b) entry.tiles.Add(SnapBuilding(b.pos, Tile));
            else if (cmd is PlaceWall && r.plan != null)
            {
                foreach (var w in r.plan) if (w.status == "ok") entry.edges.Add((w.from + w.to) / 2f);
            }
            else entry.tiles.AddRange(fresh);
        }

        // Takes the last placement back through the existing Remove, with the game's refund, or calls off the
        // last take down. Returns how many pieces it asked to remove; kept is how many take downs it called off.
        public int Undo(IUiGame game, out int kept)
        {
            kept = 0;
            var s = game.State;
            var entry = undo.Take(e => e.Holds(this, s));
            if (entry == null) return 0;
            foreach (var id in entry.downs)
                if (StillComingDown(s, id)) { game.Send(new CancelTakeDown { id = id }, _ => { }); kept++; }
            // A take down that finished: the thing is put back where it stood, paid as a new one (the take down refunded it).
            foreach (var g in entry.gone)
            {
                if (Stands(s, g)) continue;
                UiCommand back = g.belt ? new PlaceBeltPiece { pos = SnapPoint((g.from + g.to) / 2f), toSide = SideOf(g.to - SnapPoint((g.from + g.to) / 2f)) }
                    : g.wall ? new PlaceWall { kind = g.kind, from = g.from, to = g.to }
                    : (UiCommand)new PlaceBuilding { kind = g.kind, pos = g.pos, rotation = g.rotation, byPlayer = true };
                game.Send(back, _ => { }); kept++;
            }
            int n = 0;
            foreach (var w in entry.swaps)
            {
                var now = s.buildings.Find(b => b.id == w.id);
                if (now == null || now.kind == w.kind) continue;
                game.Send(new PlaceBuilding { kind = w.kind, pos = now.pos, rotation = w.rotation, byPlayer = true }, _ => { }); n++;
            }
            foreach (var mid in entry.edges)
                foreach (var w in s.walls)
                    if (((w.from + w.to) / 2f - mid).sqrMagnitude < 0.01f) { game.Send(new Remove { id = w.id }, _ => { }); n++; break; }
            for (int i = entry.tiles.Count - 1; i >= 0; i--)
            {
                var q = entry.tiles[i];
                var belt = BeltOnTile(s, q);
                if (belt != null) { game.Send(new Remove { id = belt.id }, _ => { }); n++; continue; }
                foreach (var b in s.buildings)
                    if ((b.pos - q).sqrMagnitude < 0.01f) { game.Send(new Remove { id = b.id }, _ => { }); n++; break; }
            }
            return n;
        }
    }
}
