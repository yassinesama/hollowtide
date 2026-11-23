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
            var room = lines.Where(l => l.Spare >= use).OrderByDescending(l => l.Spare).ToList();
            if (room.Count == 0) { Blocked(concept, "no line with flow to spare: " + string.Join(", ", lines.Select(l => $"gives {l.Given:0} uses {l.Used:0} a minute"))); return; }
            float half = T.Buildings[k].Size / 2;
            string lastRefusal = ""; bool cannotPay = false;
            string why = "no free tile beside a line";
            // his "preferable on height and cover the most walking distance of monsters": a spot scores the metres of the monsters' road
            // (every live road, walls aside) inside its reach, half again on high ground
            // only the road 10 m or more from the fire counts: a tower that reaches only the road's end shoots once the runners are at the fire
            // (concept learner, fault F: 9 of 12 towers in a ring round the fire)
            var fireAt = St.Hearthfire.Pos;
            var walkAll = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            var walk = walkAll.Where(q => Vec2.Dist(q, fireAt) >= 10).ToList();
            float Covers(Vec2 p)
            {
                var probe = new Building { Kind = k, Pos = p };
                float reach = sim.World.TowerReach(probe);
                // each metre of road in reach counts its distance from the fire: the further out, the longer the runners walk under fire
                float metres = walk.Where(q => Vec2.DistSq(q, p) <= reach * reach).Sum(q => Vec2.Dist(q, fireAt)) / 10f;
                return sim.World.HighestReach(probe, reach) > reach ? metres * 1.5f : metres;
            }
            foreach (var line in room)
            {
                var set = new HashSet<int>(line.Cells);
                // the line's free straight tiles (a new junction there) and its junctions already standing on a straight run (a tower on
                // their free side: his "towers on both sides of a line", test need:damage both-sides-of-a-junction)
                var junctionAt = line.Junctions.Select(j => w.Buildings.TryResolve(j, out int x) ? w.Buildings.items[x] : default).Where(b => b.Id != 0 && T.Buildings[b.Kind].Name == CommandLog.Junction)
                    .Select(b => grid.CellCentre(grid.CellOf(b.Pos))).Where(c => (set.Contains(grid.CellOf(c + new Vec2(1, 0))) && set.Contains(grid.CellOf(c + new Vec2(-1, 0)))) || (set.Contains(grid.CellOf(c + new Vec2(0, 1))) && set.Contains(grid.CellOf(c + new Vec2(0, -1))))).ToList();
                var candidates = line.Cells.Where(c => !w.TouchesJunction(c) && Straight(grid, c, set)).Select(c => (c, at: grid.CellCentre(c)))
                    .Concat(junctionAt.Select(c => (c: grid.CellOf(c), at: c)))
                    .OrderBy(x => road.Count == 0 ? 0 : road.Min(q => Vec2.Dist(q, x.at))).Take(60);
                var spots = new List<(Vec2 at, Vec2 p, float score)>();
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
                            if (!chk.Ok && chk.Reason != Reasons.WalkToBuild) { lastRefusal = chk.Reason ?? "refused"; if ((chk.Reason ?? "").StartsWith("not_enough")) { why = chk.Reason!; cannotPay = true; } continue; }
                            spots.Add((at, p, Covers(p)));
                        }
                // the best spot here reaches under 10 m of that road: lengthen the line toward the road first (his one straight belt down the road)
                // the best spot here stands within 10 m of the fire: lengthen the line toward the road first (his one straight belt down the road)
                var bestAt = spots.OrderByDescending(x => x.score).Select(x => x.p).FirstOrDefault();
                lengthenWhy = spots.Count == 0 ? $"no tower spot beside it (last refused: {lastRefusal})" : $"its best tower spot ({bestAt.x:0},{bestAt.y:0}) is within 10 m of the fire";
                // the pile cannot pay this kind: no lengthening for it (test line-to-the-fire-feeds-towers-first: a volley tower with no planks lengthened the line twice)
                if (cannotPay) { Blocked(concept, why); return; }
                if ((spots.Count == 0 || Vec2.Dist(bestAt, fireAt) < 10) && Lengthen(concept, line, road)) return;
                foreach (var (at, p, score) in spots.OrderByDescending(x => x.score))
                {
                        {
                            bool stands = junctionAt.Any(c => Vec2.Dist(c, at) < 0.1f);
                            if (!stands) { var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, at, 0)); if (!j.Ok) { why = "junction: " + j.Reason; continue; } }
                            var r = sim.Apply(new PlaceBuilding(kind, p, 0));
                            // never taken back: removing a junction takes the belt tile under it too and cuts the line (23 Nov,
                            // test starved-line-gets-maker); left on a straight belt it passes the goods on
                            if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                            string key = concept + "#" + extras.Count;
                            extras.Add((key, kind, p));
                            if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                            builtByConcept++;
                            Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Words(kind)} at ({p.x:0.#},{p.y:0.#}) on the line (junction at ({at.x:0.#},{at.y:0.#}); the line gives {line.Given:0}, its towers use {line.Used + use:0} a minute)");
                            return;
                        }
                }
            }
            // no tile left beside a line with flow to spare: the line is lengthened toward the road (concept learner, fault D)
            if (why == "no free tile beside a line" && Lengthen(concept, room[0], road)) return;
            if (why == "no free tile beside a line" && lastRefusal != "") why += " (the last spot tried: " + lastRefusal + ")";
            Blocked(concept, why);
        }
    }
}
