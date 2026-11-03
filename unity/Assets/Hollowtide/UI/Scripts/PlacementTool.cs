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
        Vector2 dragStart;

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

        public void Cancel() { Row = null; Dragging = false; linePending = false; confirmRequested = false; CursorText = null; ghost.Begin(); DrawPending(); ghost.End(); }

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
            if (input.rotate)
            {
                if (Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall) cornerFlip = !cornerFlip;
                else Rotation = (Rotation + 90) % 360;
            }
            if (ground == null) { ghost.End(); return; }
            var p = SnapPoint(ground.Value);
            var state = game.State;

            if (Row.mode == PlaceMode.Dismantle) { DismantleFrame(input, ground.Value, game); ghost.End(); return; }

            bool isLine = Row.mode == PlaceMode.Belt || Row.mode == PlaceMode.Wall;
            if (isLine)
            {
                if (input.leftDown && !input.overUi) { Dragging = true; dragStart = p; linePending = false; }
                if (!Dragging && linePending)
                {
                    // Touch: the line the finger drew waits for Place, drawn from the kept points.
                    var held = CheckAll(game, out bool sure0);
                    var c0 = !sure0 ? PlainGhost : held.ok ? GreenGhost : RedGhost;
                    float h0 = Row.mode == PlaceMode.Wall ? 1.2f : 0.25f;
                    for (int i = 1; i < pts.Count; i++) ghost.Bar(pts[i - 1], pts[i], Row.size, h0, c0);
                    CursorText = held.ok ? LineCostText(Length(pts)) + ". Tap Place" : catalog.ReasonText(held.reason);
                    CursorColor = held.ok ? UiKit.Text : UiKit.Bad;
                    if (confirmRequested) { confirmRequested = false; linePending = false; ApplyAll(game, pts[pts.Count - 1]); }
                    ghost.End();
                    return;
                }
                if (!Dragging)
                {
                    // Before the drag: a small square shows where the line will start.
                    var row = Row;
                    ghost.Box(Ghost.Ground(p, 0.15f), new Vector3(row.size + 0.2f, 0.3f, row.size + 0.2f), 0, GreenGhost);
                    CursorText = (ConfirmMode ? "Drag a finger to draw a " : "Click and drag to draw a ") + row.label.ToLower();
                    CursorColor = UiKit.Text;
                    ghost.End();
                    return;
                }
                LinePoints(dragStart, p, cornerFlip, pts);
                BuildLineCommands();
                var res = CheckAll(game, out bool known);
                var col = !known ? PlainGhost : res.ok ? GreenGhost : RedGhost;
                float h = Row.mode == PlaceMode.Wall ? 1.2f : 0.25f;
                for (int i = 1; i < pts.Count; i++) ghost.Bar(pts[i - 1], pts[i], Row.size, h, col);
                float len = Length(pts);
                CursorText = res.ok ? LineCostText(len) : catalog.ReasonText(res.reason);
                CursorColor = res.ok ? UiKit.Text : UiKit.Bad;
                if (input.leftUp || !input.leftHeld)
                {
                    Dragging = false;
                    if (len >= Snap) { if (ConfirmMode) linePending = true; else ApplyAll(game, p); }
                }
                ghost.End();
                return;
            }

            if (Row.mode == PlaceMode.Point || Row.mode == PlaceMode.Splitter) p = SnapBuilding(ground.Value, Row.size);
            UiCommand cmd = PointCommand(p);
            var check = Ask(game, cmd, out bool sure);
            DrawPointGhost(p, !sure ? PlainGhost : check.ok ? GreenGhost : RedGhost);
            CursorText = check.ok ? Row.label : catalog.ReasonText(check.reason);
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
                for (int i = 1; i < pts.Count; i++)
                    if ((pts[i] - pts[i - 1]).sqrMagnitude > 0.01f)
                        cmds.Add(new PlaceWall { from = pts[i - 1], to = pts[i], kind = Row.kind });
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
                else if (c is PlaceWall w) { shape.pts.Add(w.from); shape.pts.Add(w.to); }
                SendNow(game, c, at, shape);
            }
        }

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
            ghost.Box(Ghost.Ground(p, 0.05f), new Vector3(s, 0.1f, s), -Rotation, col);
            ghost.Box(Ghost.Ground(p, Row.height * 0.3f), new Vector3(s * 0.75f, Row.height * 0.6f, s * 0.75f), -Rotation, col);
            // An arrow on the ground shows which way it faces.
            var f = Dir(Rotation);
            ghost.Bar(p + f * (s * 0.5f), p + f * (s * 0.5f + 0.8f), 0.25f, 0.12f, new Color(1f, 1f, 1f, 0.8f));
        }

        void DismantleFrame(UiInput input, Vector2 g, IUiGame game)
        {
            var state = game.State;
            var hit = Picked.At(state, g, catalog, false);
            if (hit.kind == Picked.Kind.None || hit.kind == Picked.Kind.Node || hit.kind == Picked.Kind.Hearthfire || hit.kind == Picked.Kind.Gap) { CursorText = "Click a building, a belt or a wall"; CursorColor = UiKit.Text; return; }
            var red = new Color(1f, 0.25f, 0.2f, 0.55f);
            if (hit.kind == Picked.Kind.Building) ghost.Box(Ghost.Ground(hit.pos, 0.6f), new Vector3(hit.size, 1.2f, hit.size), 0, red);
            else ghost.Bar(hit.from, hit.to, 0.8f, 0.6f, red);
            var check = Ask(game, new Remove { id = hit.id }, out _);
            string name = hit.kind == Picked.Kind.Building ? (catalog.Row(hit.building.kind)?.label ?? hit.building.kind) : hit.kind == Picked.Kind.Belt ? "belt" : "wall";
            CursorText = check.ok ? "Take down the " + name.ToLower() : catalog.ReasonText(check.reason);
            CursorColor = check.ok ? UiKit.Text : UiKit.Bad;
            bool take = ConfirmMode ? confirmRequested : input.leftDown && !input.overUi;
            confirmRequested = false;
            if (take) SendNow(game, new Remove { id = hit.id }, hit.pos, new Pending { a = hit.pos, size = 0.5f, height = 0.1f });
        }
    }
}
