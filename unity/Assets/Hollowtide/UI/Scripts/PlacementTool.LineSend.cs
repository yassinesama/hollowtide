using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // A line turned into orders: a tap with the belt, the game's route between two buildings, the price in words, the commands and their sending.
    public partial class PlacementTool
    {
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
    }
}
