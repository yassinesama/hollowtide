using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // The drawn line as the player sees it before letting go: its points, the wall plan, the belt ghost tile by tile, the words beside it, the flow arrow.
    public partial class PlacementTool
    {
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
            var to = GroupPlan.ReinforcedKind(Row.kind);   // the stone wall up this wall's chain (the rules', 21 Nov)
            if (to == null) return "";
            var stone = catalog.Row(to);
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
            CursorText = res.ok ? DrawnCost(game, cut?.points ?? laid) + BridgeWords(plan) + tail : !known ? "Checking the line..." : BeltRefusal(res);   // a red ghost always says why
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
                    else if (t.status == "elevator")   // FTT-384: the tile of an elevator across a cliff, drawn as one (its own colour), never red
                    {
                        var at = Ghost.Ground(t.pos, 0.3f);
                        ghost.Over.Box(at, new Vector3(Tile * 0.9f, 0.3f, Tile * 0.9f), 0f, ElevatorGhost);
                    }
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
    }
}
