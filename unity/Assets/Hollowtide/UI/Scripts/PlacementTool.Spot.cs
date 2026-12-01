using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // A building placed with one click: where it lands, the game's answer, the ghost, the words and circles beside it, a blocked spot in words.
    public partial class PlacementTool
    {
        // Card rotate-hint: the R keycap and "rotate" over the ghost of a one click building that turning changes (RotateHint), null otherwise.
        public string RotateLine => Row == null ? null : RotateHint.For(Row.mode == PlaceMode.Point || Row.mode == PlaceMode.Junction, HasFront, Row.inSides, Row.outSides);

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
            GhostTop = Ghost.Foot(p, Row.size / 2f, Row.height * (Row.isTower ? 0.7f : 1f) + 0.4f);
            // On a ramp the price carries the game's stone extra (rules c67de2c5): the bill under the ghost shows it.
            if (sure && check.onSlope && check.slopeExtra != null && check.slopeExtra.Count > 0)
            {
                SlopeExtra = check.slopeExtra;
                foreach (var kv in check.slopeExtra) CursorBill[kv.Key] = (CursorBill.TryGetValue(kv.Key, out int had) ? had : 0) + kv.Value;
            }
            SpotWords(p, check, sure, linking, game);
            if (Row.workRadius > 0f) WorkCircle(game, game.State, p, check, sure);   // its circle and the count replace the hint
            MarkWorksNode(p, check, sure);   // FTT-509: the line to the node it will work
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
            CursorText = check.ok ? (MovingId != 0 ? "Move the " + Row.label.ToLower() + " here" : Row.label) + (ConfirmMode ? "" : MovingId != 0 ? (sided ? turns + ". Escape puts it back" : ". Escape puts it back") : sided ? turns : "") : catalog.ReasonText(check.reason, game.State, MovingId, Row.kind);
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
            if (Row.alertRing > 0f) Ring(p, Row.alertRing, new Color(1f, 0.55f, 0.2f, 0.55f));   // FTT-311: the barracks' ring while placing, as a tower's reach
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
                    return hit.node != null && NodePlan.IsTrees(hit.node.kind) ? catalog.ReasonText("forest") : "Rocks are in the way: pick a free tile";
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
    }
}
