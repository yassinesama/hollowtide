#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov (his "one belt should feed many towers and have multiple lumberjack or combiner at their input. Otherwise it rapidly becomes
    /// madness"): the supply line, a thing the bot knows. A line is one belt network: its makers (camps, combiners, any extractor or
    /// refiner) at its start, the belts and junctions their goods run along, and the towers that take from it (a tower touching one of its
    /// junctions, or touching its belt and fed). Its numbers: what its makers give a minute (60 / the row's secondsPerItem) against what its
    /// towers use a minute while they shoot (shotsPerSecond / shotsPerItem of their wood feed, times 60). A camp gives 60 wood, an arrow
    /// tower uses 30: two arrow towers a camp.
    /// The concepts on it: build:&lt;tower&gt; puts the tower beside a line with flow to spare, a junction on the line's belt at its side (no
    /// private belt, ever); line:maker puts a camp up by a line that gives less than its towers use (or has no room for one more tower)
    /// and joins it to the line's belt by a junction.
    /// </summary>
    public sealed partial class PlanBot
    {
        public sealed class SupplyLine
        {
            public readonly List<int> Makers = new List<int>(), Towers = new List<int>(), Junctions = new List<int>(), Cells = new List<int>();
            public float Given, Used;
            public float Spare => Given - Used;
        }

        /// <summary>The supply lines standing now (read only): each with its towers, what its makers give and its towers use a minute.</summary>
        public static IReadOnlyList<(int towers, float given, float used)> Lines(Sim sim) => LinesOf(sim).Select(l => (l.Towers.Count, l.Given, l.Used)).ToList();

        /// <summary>Items a minute a maker row gives (0 for anything that makes nothing).</summary>
        public static float GivesPerMinute(BuildingKind k) => k.Role == BuildingRole.Extractor || k.Role == BuildingRole.Refiner ? 60f / Math.Max(0.1f, k.SecondsPerItem) : 0;

        /// <summary>Items a minute a tower row uses while it shoots, on its wood feed (else its first feed).</summary>
        public static float UsesPerMinute(Tables T, BuildingKind k)
        {
            if (k.Role != BuildingRole.Tower || k.FeedByItem == null) return 0;
            int wood = T.Items.Find("wood");
            var f = wood >= 0 && wood < k.FeedByItem.Length && k.FeedByItem[wood] != null ? k.FeedByItem[wood] : k.FeedByItem.FirstOrDefault(x => x != null);
            return f == null ? 0 : 60f * f.ShotsPerSecond / Math.Max(1, f.ShotsPerItem);
        }

        public static List<SupplyLine> LinesOf(Sim sim)
        {
            var w = sim.World; var T = sim.Content.Tables; var grid = w.Grid;
            var lines = new List<SupplyLine>();
            var cellLine = new Dictionary<int, SupplyLine>();
            // his "4 trees ... it's the minimum": a lumber camp's wood counts only while it has 4 trees of its own (a thin grove cannot be crowded)
            int campKind = T.FindBuilding("lumber_camp");
            var trees = SenseRules.Trees(sim, true); var camps = SenseRules.Camps(sim);
            float radius = campKind >= 0 ? T.Buildings[campKind].WorkRadius : 0;
            var js = new List<int>(); var cells = new List<int>();
            var rates = new List<ItemRate>();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                if (b.Wrecked || GivesPerMinute(T.Buildings[b.Kind]) <= 0) continue;
                w.OutputNetwork(b.Id, js, cells);
                if (cells.Count == 0) continue;
                // makers whose belts meet are one line
                var meet = cells.Where(cellLine.ContainsKey).Select(c => cellLine[c]).Concat(lines.Where(l => l.Junctions.Intersect(js).Any())).Distinct().ToList();
                var line = meet.Count > 0 ? meet[0] : new SupplyLine();
                if (meet.Count == 0) lines.Add(line);
                foreach (var other in meet.Skip(1))
                {
                    line.Makers.AddRange(other.Makers); line.Given += other.Given;
                    foreach (int c in other.Cells) { line.Cells.Add(c); cellLine[c] = line; }
                    foreach (int j in other.Junctions) if (!line.Junctions.Contains(j)) line.Junctions.Add(j);
                    lines.Remove(other);
                }
                bool thin = b.Kind == campKind && SenseRules.GroveShare(b.Pos, trees, camps.Where(c => Vec2.Dist(c, b.Pos) > 0.5f).ToList(), radius) < SenseRules.TreesPerCamp - 0.01f;
                // a maker the game has counted at under a quarter of its row's rate over the last minute delivers nothing to count on (night 2
                // trail: a line "giving 420" fed 16 towers nothing, its camps on bare groves or blocked; his "we see 0 or less. Something is wrong")
                sim.State.BuildingStats(b, rates);
                float made = rates.Sum(r => r.MadePerMinute);
                bool counted = b.ShotBuckets != null && rates.Any(r => r.MadePerMinute > 0 || r.NeededPerMinute > 0 || r.RatedMadePerMinute > 0);
                float row = GivesPerMinute(T.Buildings[b.Kind]);
                bool dead = counted && b.ShotBuckets != null && made < 0.25f * row && sim.State.Clock.Tick > 60 * SimTime.TicksPerSecond;
                line.Makers.Add(b.Id); line.Given += thin || dead ? 0 : row;
                foreach (int c in cells) if (!cellLine.ContainsKey(c)) { cellLine[c] = line; line.Cells.Add(c); }
                foreach (int j in js) if (!line.Junctions.Contains(j)) line.Junctions.Add(j);
            }
            var tiles = new List<int>();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                if (b.Wrecked || T.Buildings[b.Kind].Role != BuildingRole.Tower) continue;
                w.TilesOfThing(b.Id, tiles);
                w.LightOfId(b.Id, out var why);
                foreach (var line in lines)
                {
                    var jcells = line.Junctions.Select(j => w.Buildings.TryResolve(j, out int x) ? grid.CellOf(w.Buildings.items[x].Pos) : -1);
                    bool byJunction = jcells.Any(c => c >= 0 && tiles.Any(t => Vec2.Dist(grid.CellCentre(t), grid.CellCentre(c)) < 1.05f));
                    bool byBelt = why != LightReason.NoBelt && line.Cells.Any(c => tiles.Any(t => Vec2.Dist(grid.CellCentre(t), grid.CellCentre(c)) < 1.05f));
                    if (!byJunction && !byBelt) continue;
                    line.Towers.Add(b.Id); line.Used += UsesPerMinute(T, T.Buildings[b.Kind]);
                    break;
                }
            }
            return lines;
        }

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
                // their free side: his "towers on both sides of a line", test need:towers both-sides-of-a-junction)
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

        /// <summary>
        /// His line:lengthen: a line with flow to spare and no free tile beside it gets a branch: a junction on its tile nearest the
        /// monsters' road and a straight belt from it 8 m toward that road (stopping 5 m short of it), so towers can stand along it.
        /// </summary>
        string lengthenWhy = "no free tile beside it";
        bool Lengthen(string concept, SupplyLine line, List<Vec2> road)
        {
            var w = sim.World; var grid = w.Grid;
            var fire = St.Hearthfire.Pos;
            var fullRoad = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            // toward the road where the monsters still come (12 to 35 m from the fire), not its end at the fire (test need:towers lengthens-a-full-line)
            var outer = road.Where(q => Vec2.Dist(q, fire) >= 12 && Vec2.Dist(q, fire) <= 35).ToList();
            if (outer.Count == 0) return false;
            // the line's tile furthest out from the fire first, so it grows down the road (his one straight belt down the road)
            // first the line's free end goes on straight (no junction needed), the end nearest the outer road first
            var cellSet = new HashSet<int>(line.Cells);
            foreach (int j in line.Junctions) if (w.Buildings.TryResolve(j, out int jx)) cellSet.Add(grid.CellOf(w.Buildings.items[jx].Pos));   // a junction is part of the run
            var axes4 = new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) };
            // a belt's first tile (beside the maker that feeds it) is no end: going on from it laid a belt that runs away from the line, fed by
            // nothing (night 2 trail: towers on belts from (3.5,8.5), (11.5,9.5), (0.5,19.5) never got wood)
            var makerAt = line.Makers.Select(m => w.Buildings.TryResolve(m, out int x) ? (w.Buildings.items[x].Pos, T.Buildings[w.Buildings.items[x].Kind].Size / 2 + 1.1f) : (new Vec2(-9999, -9999), 0f)).ToList();
            bool BesideMaker(Vec2 c) => makerAt.Any(m => Math.Abs(c.x - m.Item1.x) <= m.Item2 && Math.Abs(c.y - m.Item1.y) <= m.Item2);
            foreach (var end in line.Cells.Select(c => grid.CellCentre(c)).Where(c => axes4.Count(o => cellSet.Contains(grid.CellOf(c + o))) == 1 && Vec2.Dist(c, fire) >= 4 && !BesideMaker(c)).OrderBy(c => outer.Min(q => Vec2.Dist(q, c))))
            {
                var back = axes4.First(o => cellSet.Contains(grid.CellOf(end + o)));
                var dir = new Vec2(-back.x, -back.y);
                if (Vec2.Dist(end + dir * 4, fire) <= Vec2.Dist(end, fire)) continue;   // outward only
                int len = 8;
                while (len > 2 && road.Any(q => Vec2.Dist(q, end + dir * len) < 5)) len--;
                // never within 5 m of the monsters' road, not even its first metres (night 2 trail: a line run along x 5.5, 3.5 m from the road)
                if (Enumerable.Range(1, len).Any(i => fullRoad.Any(q => Vec2.Dist(q, end + dir * i) < 5))) continue;
                var pts = new List<Vec2> { end + dir, end + dir * len };
                var pc = sim.Check(new PlaceBelt(pts));
                if (!pc.Ok && pc.Reason != Reasons.WalkToBuild) continue;
                if (!sim.Apply(new PlaceBelt(pts)).Ok) continue;
                Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s lengthens the line: its end at ({end.x:0.#},{end.y:0.#}) goes on {len} m; {lengthenWhy}");
                return true;
            }
            var free = line.Cells.Where(c => !w.TouchesJunction(c) && Vec2.Dist(grid.CellCentre(c), fire) >= 4).Select(c => grid.CellCentre(c)).OrderBy(c => outer.Min(q => Vec2.Dist(q, c))).Take(6).ToList();
            foreach (var at in free)
            {
                var near = outer.OrderBy(q => Vec2.Dist(q, at)).First();
                var d = near - at;
                // away from the line, never along it: an end goes on straight, a run's tile branches to its side facing the road
                var set = new HashSet<int>(line.Cells);
                bool In(Vec2 o) => set.Contains(grid.CellOf(at + o));
                var axes = new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) };
                // outward from the fire first (along the road, not into it)
                var away = at - fire;
                var dirs = axes.Where(o => !In(o)).OrderByDescending(o => o.x * away.x + o.y * away.y).Take(2).ToArray();
                foreach (var dir in dirs)
                {
                    int len = 8;
                    while (len > 3 && road.Any(q => Vec2.Dist(q, at + dir * len) < 5)) len--;
                    if (Enumerable.Range(1, len).Any(i => fullRoad.Any(q => Vec2.Dist(q, at + dir * i) < 5))) continue;
                    var pts = new List<Vec2> { at + dir, at + dir * len };
                    var pc = sim.Check(new PlaceBelt(pts));
                    if (!pc.Ok && pc.Reason != Reasons.WalkToBuild) { Blocked(concept, $"lengthen: no belt from ({pts[0].x:0.#},{pts[0].y:0.#}) to ({pts[1].x:0.#},{pts[1].y:0.#}): {pc.Reason}"); continue; }   // no junction left behind for a belt that cannot go
                    // the branch takes first: an overflow junction with its front on the branch (his overflow, towers first), so the belt on to the
                    // fire gets only what the branch's towers leave (day 2 test: towers on a branch of a branch, each plain junction halving the
                    // wood toward the fire, stood empty)
                    int rot = dir.x > 0 ? 270 : dir.x < 0 ? 90 : dir.y > 0 ? 180 : 0;
                    string jk = T.FindBuilding("belt_overflow") >= 0 && !Barred("belt_overflow") ? "belt_overflow" : CommandLog.Junction;
                    var j = sim.Apply(new PlaceBuilding(jk, at, jk == CommandLog.Junction ? 0 : rot));
                    if (!j.Ok) { Blocked(concept, $"lengthen: no junction at ({at.x:0.#},{at.y:0.#}): {j.Reason}"); continue; }
                    var pb = sim.Apply(new PlaceBelt(pts));
                    if (!pb.Ok) { Blocked(concept, $"lengthen: no belt from ({pts[0].x:0.#},{pts[0].y:0.#}) to ({pts[1].x:0.#},{pts[1].y:0.#}): {pb.Reason}"); continue; }   // the junction stays (see BuildOnLine)
                    Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s lengthens the line: a belt from ({at.x:0.#},{at.y:0.#}) {len} m toward the road; {lengthenWhy}");
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// A belt tile of a line that runs straight through (its line neighbours on two opposite sides, none on the others): a junction goes
        /// only there. On a corner it cut the line (23 Nov, test starved-line-gets-maker: a junction on the start camp's first corner left
        /// the camp a line of 2 tiles).
        /// </summary>
        static bool Straight(Grid grid, int cell, HashSet<int> line)
        {
            var c = grid.CellCentre(cell);
            bool In(float dx, float dy) => line.Contains(grid.CellOf(c + new Vec2(dx, dy)));
            bool e = In(1, 0), wv = In(-1, 0), n = In(0, 1), so = In(0, -1);
            return (e && wv && !n && !so) || (n && so && !e && !wv);
        }

        /// <summary>A maker with nowhere to send its goods joins the nearest junction of another belt network within JoinReach (merged, not a belt of its own).</summary>
        bool JoinNearest(int maker, Vec2 at)
        {
            var w = sim.World;
            foreach (var line in LinesOf(sim).Where(l => !l.Makers.Contains(maker)))
                foreach (int jid in line.Junctions.Where(j => w.Buildings.TryResolve(j, out int x) && Vec2.Dist(w.Buildings.items[x].Pos, at) <= JoinReach)
                                                  .OrderBy(j => w.Buildings.TryResolve(j, out int x) ? Vec2.Dist(w.Buildings.items[x].Pos, at) : 999))
                {
                    var r = sim.RouteBelt(maker, jid);
                    if (!r.Ok || !sim.Apply(new PlaceBelt(new List<Vec2>(r.Points))).Ok) continue;
                    w.Buildings.TryResolve(jid, out int jx);
                    Did("belts", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the maker at ({at.x:0},{at.y:0}) joins the belt at its junction ({w.Buildings.items[jx].Pos.x:0.#},{w.Buildings.items[jx].Pos.y:0.#}): {r.Points.Count} belt points");
                    return true;
                }
            return false;
        }

        /// <summary>A camp put up for a line, waiting to stand and be joined to it: its key, and the line's first maker (the line's name).</summary>
        readonly List<(string key, int lineMaker)> joining = new List<(string, int)>();
        readonly HashSet<string> newJunctionFor = new HashSet<string>();

        /// <summary>
        /// line:maker: the line that gives the least against what its towers use and has no room for one more arrow tower gets a lumber camp,
        /// on the safe grove spot with the most trees nearest its first maker (within 25 m), joined to its belt by a junction once it stands.
        /// One camp at a time a line.
        /// </summary>
        void LineMaker(string concept)
        {
            JoinMakers(concept);
            if ((!Day && plan.Scorer == null) || joining.Count > 0 || Barred("lumber_camp")) return;
            int arrow = T.FindBuilding("arrow_tower");
            float one = arrow >= 0 ? UsesPerMinute(T, T.Buildings[arrow]) : 30;
            var lines = LinesOf(sim).Where(l => l.Spare < one).OrderBy(l => l.Spare).ToList();
            if (lines.Count == 0) return;
            var line = lines[0];
            if (!St.Buildings.TryResolve(line.Makers[0], out int ms)) return;
            var near = St.Buildings.Items[ms].Pos;
            var road = RoadNear(70); float reach = SenseRules.ArcherReach(sim);
            Vec2? spot = null;
            // his purpose rule: a camp for a line goes on the free spot nearest that line (within JoinReach of its belt), 4 own trees, out of reach
            var mine = IncomeSpots(CampsKnown(), line.Cells.Select(c => sim.World.Grid.CellCentre(c)).ToList());
            if (mine.Count > 0) spot = mine[0].p;
            if (spot is not Vec2 p) { Blocked(concept, $"no safe grove within 25 m of the line's start at ({near.x:0},{near.y:0})"); return; }
            var r = sim.Apply(new PlaceBuilding("lumber_camp", p, 0));
            if (!r.Ok) { Blocked(concept, r.Reason ?? "refused"); return; }
            string key = concept + "#" + extras.Count;
            extras.Add((key, "lumber_camp", p));
            if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
            joining.Add((key, line.Makers[0]));
            Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a camp at ({p.x:0},{p.y:0}) for the line at ({near.x:0},{near.y:0}): it gives {line.Given:0}, its towers use {line.Used:0} a minute");
        }

        /// <summary>A camp put up for a line, once it stands: a junction on the line's belt tile nearest it (upstream of the towers), a belt from the camp into it.</summary>
        void JoinMakers(string concept)
        {
            for (int i = joining.Count - 1; i >= 0; i--)
            {
                var (key, lineMaker) = joining[i];
                if (!ids.TryGetValue(key, out int camp) || !St.Buildings.TryResolve(camp, out int cs)) continue;
                if (St.Buildings.Items[cs].Rising) continue;
                var line = LinesOf(sim).FirstOrDefault(l => l.Makers.Contains(lineMaker));
                if (line == null || line.Makers.Contains(camp)) { joining.RemoveAt(i); continue; }
                var w = sim.World; var grid = w.Grid; var cat = St.Buildings.Items[cs].Pos;
                // a junction the line already has first (the overflow by the fire, a tower's): no new one to place
                bool joined = false;
                foreach (int jid in line.Junctions.Where(j => St.Buildings.TryResolve(j, out _)).OrderBy(j => St.Buildings.TryResolve(j, out int x) ? Vec2.Dist(St.Buildings.Items[x].Pos, cat) : 999))
                {
                    var r0 = sim.RouteBelt(camp, jid);
                    if (!r0.Ok || !sim.Apply(new PlaceBelt(new List<Vec2>(r0.Points))).Ok) continue;
                    St.Buildings.TryResolve(jid, out int jx);
                    Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the camp at ({cat.x:0},{cat.y:0}) joins the line at its junction ({St.Buildings.Items[jx].Pos.x:0.#},{St.Buildings.Items[jx].Pos.y:0.#}): {r0.Points.Count} belt pieces");
                    joining.RemoveAt(i); joined = true;
                    break;
                }
                if (joined) continue;
                // a new junction on the line only once a camp (each one tried and not taken back adds a junction to the line for good)
                if (!newJunctionFor.Add(key)) { if (sim.TickCount % (60 * SimTime.TicksPerSecond) == 0) Blocked(concept, $"the camp at ({cat.x:0},{cat.y:0}) finds no way onto its line"); continue; }
                var set = new HashSet<int>(line.Cells);
                foreach (int cell in line.Cells.Where(c => !w.TouchesJunction(c) && Straight(grid, c, set)).OrderBy(c => Vec2.Dist(grid.CellCentre(c), cat)).Take(8))
                {
                    var at = grid.CellCentre(cell);
                    var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, at, 0));
                    if (!j.Ok || j.Id == 0) continue;
                    var r = sim.RouteBelt(camp, j.Id);
                    if (r.Ok && sim.Apply(new PlaceBelt(new List<Vec2>(r.Points))).Ok)
                    {
                        Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the camp at ({cat.x:0},{cat.y:0}) joins the line at ({at.x:0.#},{at.y:0.#}): {r.Points.Count} belt pieces");
                        joining.RemoveAt(i);
                        break;
                    }
                    break;   // the junction stays (see BuildOnLine); one try a round
                }
            }
        }
    }
}
