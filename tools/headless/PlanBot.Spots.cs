#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// Where a tower goes on a supply line (feed-the-towers-fight). The lines themselves, and growing one (Lengthen), are in PlanBot.Lines.cs.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>
        /// build:&lt;tower&gt; on a line: the line with the most flow to spare that can take this tower; on a belt tile of it with no junction
        /// near, nearest the open road where the tower sees the road, a junction on the tile and the tower touching it on either side.
        /// No line with room: the reason in Skipped, nothing built.
        /// </summary>
        void BuildOnLine(string concept, int k, List<Vec2> road)
        {
            var w = sim.World; var grid = w.Grid; string kind = T.Buildings[k].Name;
            float use = UsesPerMinute(T, T.Buildings[k]);
            var lines = LinesOf(sim);
            if (lines.Count == 0) { Blocked(concept, "no supply line stands (a maker with a belt)"); return; }
            var room = lines.Where(l => RoomFor(l, k)).OrderByDescending(l => SpareFor(l, T.Buildings[k])).ToList();
            if (room.Count == 0) { Blocked(concept, (lines.Any(l => !Feeds(l)) ? "a tower of the line stands dry, or no flow to spare it can shoot: " : "no line with flow to spare it can shoot: ") + string.Join(", ", lines.Select(l => $"gives {Usable(l, T.Buildings[k]):0} it can shoot, uses {l.Used:0} a minute"))); return; }
            float half = T.Buildings[k].Size / 2;
            string lastRefusal = ""; bool cannotPay = false, roadOnly = false;
            string why = "no free tile beside a line";
            // his "a tower well placed, which is where the monsters actually run ... where they'll stack up on the walls": a spot scores the seconds
            // the monsters spend inside its reach (ShotSeconds, the coverage's own arithmetic: the walk, most where a wall holds them), half again on high ground
            var fireAt = St.Hearthfire.Pos;
            var walkAll = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            bool anyHeld = Ways().Any(x => x.Hold.Count > 0);
            var main = MainWalker();
            (float score, bool held) Covers(Vec2 p)
            {
                if (main == null) return (0, false);
                var probe = new Building { Kind = k, Pos = p };
                var (seconds, held) = ShotSeconds(probe, main, NightFloor);
                float reach = sim.World.TowerReach(probe);
                return (sim.World.HighestReach(probe, reach) > reach ? seconds * 1.5f : seconds, held);
            }
            var all = new List<(SupplyLine line, Vec2 at, Vec2 p, float score, bool held, bool stands)>();
            foreach (var line in room)
            {
                var set = new HashSet<int>(line.Cells);
                // the line's free straight tiles (a new junction there) and its junctions already standing on a straight run (a tower on
                // their free side: his "towers on both sides of a line", test need:damage both-sides-of-a-junction)
                var junctionAt = line.Junctions.Select(j => w.Buildings.TryResolve(j, out int x) ? w.Buildings.items[x] : default).Where(b => b.Id != 0 && T.Buildings[b.Kind].Name == CommandLog.Junction)
                    .Select(b => grid.CellCentre(grid.CellOf(b.Pos))).Where(c => (set.Contains(grid.CellOf(c + new Vec2(1, 0))) && set.Contains(grid.CellOf(c + new Vec2(-1, 0)))) || (set.Contains(grid.CellOf(c + new Vec2(0, 1))) && set.Contains(grid.CellOf(c + new Vec2(0, -1))))).ToList();
                var candidates = line.Cells.Where(c => JunctionGoes(c) && (Straight(grid, c, set) || EndsInTower(c, set))).Select(c => (c, at: grid.CellCentre(c)))
                    .Concat(junctionAt.Select(c => (c: grid.CellOf(c), at: c)))
                    .OrderBy(x => road.Count == 0 ? 0 : road.Min(q => Vec2.Dist(q, x.at))).Take(60);
                                foreach (var (cell, at) in candidates)
                    foreach (var side in new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) })
                        foreach (float along in new[] { 0.5f, -0.5f })
                        {
                            // beside the run only, never on its way on (a tower there blocks the line's lengthening)
                            if (set.Contains(grid.CellOf(at + side)) || set.Contains(grid.CellOf(at - side))) continue;
                            var perp = new Vec2(side.y, side.x);
                            var p = at + side * (half + 0.5f) + perp * along;
                            if (Blind(kind, p)) { lastRefusal = "sees no road"; continue; }
                            if (walkAll.Any(q => Vec2.Dist(q, p) < 3 + half)) { lastRefusal = "beside the road"; continue; }   // never beside the monsters' road (night 2 trail: towers at x 4, the road at x 2)
                            var chk = sim.Check(new PlaceBuilding(kind, p, 0));
                            if (!chk.Ok && chk.Reason != Reasons.WalkToBuild) { lastRefusal = chk.Reason ?? "refused"; if ((chk.Reason ?? "").StartsWith("not_enough"))
                                {
                                    // a spot can ask more than the row (a slope asks stone): that spot alone is passed over, and said
                                    if (T.Buildings[k].Cost.Items.Any(i => chk.Reason == "not_enough_" + T.Items[i] && LacksOf(k, 1, i) > 0)) { why = chk.Reason!; cannotPay = true; }
                                    else lastRefusal = chk.Reason + " for that ground";
                                }
                                continue; }
                            // never on a leaning ramp tile, though rules 130 take one for stone (FTT-207: the guard held 209/219 of 576 with towers
                            // on level ground, 208/219 with them on the ramp; test need:damage towers-off-the-ramps)
                            if (!w.SlopeExtra(k, p).IsFree) { lastRefusal = "on a slope"; continue; }
                            var cov = Covers(p); all.Add((line, at, p, cov.score, cov.held, junctionAt.Any(c => Vec2.Dist(c, at) < 0.1f)));
                        }
                // the pile cannot pay this kind: no lengthening for it (test line-to-the-fire-feeds-towers-first: a volley tower with no planks lengthened the line twice)
                if (cannotPay) { Blocked(concept, why); return; }
            }
            // the best of every line with flow to spare; one that reaches no place where a wall holds the monsters or stands within 10 m of
            // the fire is not taken: a line grows toward the road first (his one straight belt down the road)
            bool Good((SupplyLine line, Vec2 at, Vec2 p, float score, bool held, bool stands) x) => x.score > 0 && (!anyHeld || x.held) && Vec2.Dist(x.p, fireAt) >= 10;
            var good = all.Where(Good).OrderByDescending(x => x.score).ToList();
            if (good.Count == 0)
            {
                // a belt to the place a wall holds them, from the line nearest it; else straight on toward the road
                Vec2? want = Ways().Where(x => x.Hold.Count > 0).Select(x => (Vec2?)x.Hold[x.Hold.Count / 2]).FirstOrDefault();
                if (want is Vec2 wp)
                    foreach (var line in room.OrderBy(l => l.Cells.Min(c => Vec2.Dist(grid.CellCentre(c), wp))))
                        if (GrowTo(concept, line, wp, walkAll)) return;
                foreach (var line in room)
                {
                    var mine = all.Where(x => x.line == line).OrderByDescending(x => x.score).ToList();
                    lengthenWhy = mine.Count == 0 ? $"no tower spot beside it (last refused: {lastRefusal})" : $"its best tower spot ({mine[0].p.x:0},{mine[0].p.y:0}) is by the fire or reaches no place where the monsters are held";
                    if (Lengthen(concept, line, road, want)) return;
                }
                // last, with no way to grow: the best spot by the fire that still reaches where a wall holds them (guard run at stage 2: 303 wood
                // unspent on a night 2 lost with two towers)
                good = all.Where(x => x.score > 0 && (!anyHeld || x.held)).OrderByDescending(x => x.score).ToList();
                // nothing reaches the hold and no line grows there (round 91's seed 4: 1,400 wood, a gap of 80 and an offer of nothing): what shoots the road
                if (good.Count == 0) { good = all.Where(x => x.score > 0 && Vec2.Dist(x.p, fireAt) >= 10).OrderByDescending(x => x.score).ToList(); roadOnly = good.Count > 0; }
                if (good.Count == 0 && all.Count > 0) lineSaidNoPlace = true;
                if (good.Count == 0 && all.Count > 0) { Blocked(concept, "no spot beside a line reaches where the monsters are held, and no line can grow toward it"); return; }
            }
            foreach (var (line, at, p, _, _, stands) in good)
            {
                if (!stands) { var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, at, 0)); if (!j.Ok) { why = "junction: " + j.Reason; continue; } }
                var r = sim.Apply(new PlaceBuilding(kind, p, 0));
                // never taken back: removing a junction takes the belt tile under it too and cuts the line (23 Nov,
                // test starved-line-gets-maker); left on a straight belt it passes the goods on
                if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                string key = concept + "#" + extras.Count;
                extras.Add((key, kind, p));
                if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                builtByConcept++;
                Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Words(kind)} at ({p.x:0.#},{p.y:0.#}) on the line (junction at ({at.x:0.#},{at.y:0.#}); the line gives {line.Given:0}, its towers use {line.Used + use:0} a minute){(roadOnly ? ", shooting the road: nothing reaches the hold and no line can grow there" : "")}");
                return;
            }
            if (why == "no free tile beside a line") lineSaidNoPlace = true;
            if (why == "no free tile beside a line" && lastRefusal != "") why += " (the last spot tried: " + lastRefusal + ")";
            Blocked(concept, why);
        }

        /// <summary>
        /// A line's last tile that runs straight into a tower: a junction there feeds that tower and one beside it (the abbey's start line: the only
        /// place by the wall where a tower can stand beside it, test abbey-first-two-reach-the-stack-point).
        /// </summary>
        bool EndsInTower(int cell, HashSet<int> line)
        {
            var w = sim.World; var c = w.Grid.CellCentre(cell);
            var sides = new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) };
            var back = sides.Where(o => line.Contains(w.Grid.CellOf(c + o))).ToList();
            if (back.Count != 1) return false;
            var ahead = c - back[0];
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                if (b.Wrecked || !St.IsTower(b)) continue;
                float half = T.Buildings[b.Kind].Size / 2;
                if (Math.Abs(b.Pos.x - ahead.x) < half && Math.Abs(b.Pos.y - ahead.y) < half) return true;
            }
            return false;
        }
    }
}
