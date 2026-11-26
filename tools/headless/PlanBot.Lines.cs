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
        public static float GivesPerMinute(BuildingKind k) => k.Role == BuildingRole.Refiner && k.Recipes.Length > 0 && k.Recipes[0].OutCount.Length > 0 ? 60f * k.Recipes[0].OutCount[0] / Math.Max(0.1f, k.Recipes[0].Seconds)
            : k.Role == BuildingRole.Extractor || k.Role == BuildingRole.Refiner ? 60f / Math.Max(0.1f, k.SecondsPerItem) : 0;

        /// <summary>
        /// A maker whose goods no tower here shoots (a sawmill's planks, a mason's blocks, a mine's stone while no catapult stands): never a tower
        /// line's maker, and no tower goes on the tiles its goods run along. Here: the towers that stand, and the rows open from the first fire level
        /// (his film game: volleys on a plank belt; round 90, day 6: 46 volleys ordered in turn on a mine's belt and taken down again, the stone
        /// being some other row's).
        /// </summary>
        static bool GoodsNoTowerShoots(Sim sim, Building maker, HashSet<int> shot)
        {
            var goods = GoodsOf(sim, maker).ToList();
            return goods.Count > 0 && !goods.Any(shot.Contains);
        }
        /// <summary>
        /// What a refiner gives a minute, held to what its own feeders bring (a combiner with one mine of 10 gives 30, not its row's 90): by the rows, every
        /// input from an extractor whose belts reach it. The wood it takes out of its line is not taken off the line here.
        /// </summary>
        static float RefinerGives(Sim sim, Building b)
        {
            var T = sim.Content.Tables; var w = sim.World; var row = T.Buildings[b.Kind]; float most = 0;
            foreach (var rec in row.Recipes)
            {
                if (rec.Out.Length == 0 || rec.UnitKind >= 0) continue;
                float times = 60f * w.RefinerSpeedScale / Math.Max(0.1f, rec.Seconds);
                for (int i = 0; i < rec.In.Length; i++)
                {
                    float fed = 0; var js = new List<int>(); var cells = new List<int>(); var tiles = new List<int>(); w.TilesOfThing(b.Id, tiles);
                    for (int q = 0; q < w.Buildings.High; q++)
                    {
                        if (!w.Buildings.IsAlive(q) || w.Buildings.items[q].Wrecked || T.Buildings[w.Buildings.items[q].Kind].Role != BuildingRole.Extractor) continue;
                        var m = w.Buildings.items[q]; if (!GoodsOf(sim, m).Contains(rec.In[i])) continue;
                        w.OutputNetwork(m.Id, js, cells);
                        if (!cells.Any(c => w.BeltOn(c) >= 0 && tiles.Contains(w.Neighbour(c, w.BeltPieces.items[w.BeltOn(c)].Out))) && !js.Any(j => w.Buildings.TryResolve(j, out int jx) && Enumerable.Range(0, 4).Any(d => tiles.Contains(w.Neighbour(w.Grid.CellOf(w.Buildings.items[jx].Pos), d))))) continue;
                        fed += m.NodeSlot >= 0 && m.NodeSlot < w.Nodes.High && w.Nodes.IsAlive(m.NodeSlot) && T.Buildings[m.Kind].FewNodes == 0 ? 60f * w.ExtractSpeedScale * w.Nodes.Items[m.NodeSlot].Purity / Math.Max(0.01f, w.Nodes.Items[m.NodeSlot].SecondsPerItem > 0 ? w.Nodes.Items[m.NodeSlot].SecondsPerItem : T.Buildings[m.Kind].SecondsPerItem) : GivesPerMinute(T.Buildings[m.Kind]);
                    }
                    times = Math.Min(times, fed / Math.Max(1, rec.InCount[i]));
                }
                most = Math.Max(most, times * rec.OutCount[0]);
            }
            return most;
        }
        /// <summary>The items a standing tower's row shoots, or one open from the first fire level.</summary>
        static HashSet<int> ItemsShotHere(Sim sim)
        {
            var T = sim.Content.Tables; var w = sim.World; var set = new HashSet<int>(); var rows = new HashSet<int>();
            for (int k = 0; k < T.Buildings.Count; k++) if (T.Buildings[k].Role == BuildingRole.Tower && !T.Buildings[k].Retired && T.Buildings[k].Level <= 1) rows.Add(k);
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked && T.Buildings[w.Buildings.items[s].Kind].Role == BuildingRole.Tower) rows.Add(w.Buildings.items[s].Kind);
            foreach (int k in rows) for (int i = 0; i < T.Items.Count; i++) if (Takes(T.Buildings[k], i)) set.Add(i);
            return set;
        }

        /// <summary>Items a minute a tower row uses while it shoots, on its wood feed (else its first feed).</summary>
        public static float UsesPerMinute(Tables T, BuildingKind k)
        {
            if (k.Role != BuildingRole.Tower || k.FeedByItem == null) return 0;
            int wood = T.Items.Find("wood");
            var f = wood >= 0 && wood < k.FeedByItem.Length && k.FeedByItem[wood] != null ? k.FeedByItem[wood] : k.FeedByItem.FirstOrDefault(x => x != null);
            return f == null ? 0 : 60f * f.ShotsPerSecond / Math.Max(1, f.ShotsPerItem);
        }

        public static List<SupplyLine> LinesOf(Sim sim) => keptFor == sim ? keptLines ??= ReadLines(sim) : ReadLines(sim);
        /// <summary>While the facts are measured the lines are read once for all of them; what a measure itself changes (the sawmill's overflow, its pause) drops them (17 times a measure before).</summary>
        [ThreadStatic] static Sim? keptFor;
        [ThreadStatic] static List<SupplyLine>? keptLines;
        static List<SupplyLine> ReadLines(Sim sim)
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
            var gives = new Dictionary<int, float>();
            var shot = ItemsShotHere(sim);
            var foreignCells = new HashSet<int>(); var foreignJunctions = new HashSet<int>();   // where goods no tower shoots run
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.items[s];
                if (b.Wrecked || GivesPerMinute(T.Buildings[b.Kind]) <= 0) continue;
                w.OutputNetwork(b.Id, js, cells);
                if (cells.Count == 0) continue;
                if (GoodsNoTowerShoots(sim, b, shot)) { foreignCells.UnionWith(cells); foreignJunctions.UnionWith(js); continue; }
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
                float row = T.Buildings[b.Kind].Role == BuildingRole.Refiner ? RefinerGives(sim, b) : GivesPerMinute(T.Buildings[b.Kind]);
                bool dead = counted && b.ShotBuckets != null && made < 0.25f * row && sim.State.Clock.Tick > 60 * SimTime.TicksPerSecond;
                line.Makers.Add(b.Id); line.Given += thin || dead ? 0 : row; gives[b.Id] = thin || dead ? 0 : row;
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
            // a maker whose goods none of the line's towers takes gives that line nothing
            foreach (var line in lines.Where(l => l.Towers.Count > 0))
            {
                var rows = line.Towers.Select(t => w.Buildings.TryResolve(t, out int x) ? T.Buildings[w.Buildings.items[x].Kind] : null).Where(k => k != null).ToList();
                line.Given = line.Makers.Sum(m => w.Buildings.TryResolve(m, out int x) && GoodsOf(sim, w.Buildings.items[x]).ToList() is var g && (g.Count == 0 || g.Any(i => rows.Any(k => Takes(k!, i)))) ? gives[m] : 0);
            }
            // taken out last: a tower already on such a tile still counts in what its line's towers use
            foreach (var line in lines) { line.Cells.RemoveAll(foreignCells.Contains); line.Junctions.RemoveAll(foreignJunctions.Contains); }
            lines.RemoveAll(l => l.Cells.Count == 0);   // all its tiles carry other goods too: no tower goes there (round 90, night 8: the tower spots threw on it)
            return lines;
        }

        /// <summary>
        /// His line:lengthen: a line with flow to spare and no free tile beside it gets a branch: a junction on its tile nearest the
        /// monsters' road and a straight belt from it 8 m toward that road (stopping 5 m short of it), so towers can stand along it.
        /// </summary>
        string lengthenWhy = "no free tile beside it";
        bool Lengthen(string concept, SupplyLine line, List<Vec2> road, Vec2? want = null)
        {
            var w = sim.World; var grid = w.Grid;
            var fire = St.Hearthfire.Pos;
            var fullRoad = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            // toward the road where the monsters still come (12 to 35 m from the fire), not its end at the fire (test need:damage lengthens-a-full-line)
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
                // an end that runs into a building does not go on past it: the belt on the far side is fed by nothing (test need:planks
                // abbey-day-2-gives-planks: a belt laid on through the sawmill blocked its planks; fight session: the same past the start tower)
                if (Enumerable.Range(1, len).Any(i => !w.TileEmpty(grid.CellOf(end + dir * i)))) continue;
                var pts = new List<Vec2> { end + dir, end + dir * len };
                var pc = sim.Check(new PlaceBelt(pts));
                if (!pc.Ok && pc.Reason != Reasons.WalkToBuild) continue;
                if (!LayBelt(pts).Ok) continue;
                Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s lengthens the line: its end at ({end.x:0.#},{end.y:0.#}) goes on {len} m; {lengthenWhy}");
                return true;
            }
            var free = line.Cells.Where(c => JunctionGoes(c) && Vec2.Dist(grid.CellCentre(c), fire) >= 4).Select(c => grid.CellCentre(c)).OrderBy(c => outer.Min(q => Vec2.Dist(q, c))).Take(6).ToList();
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
                    if (Enumerable.Range(1, len).Any(i => !w.TileEmpty(grid.CellOf(at + dir * i)))) continue;   // never on through a building or another belt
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
                    var pb = LayBelt(pts);
                    if (!pb.Ok) { Blocked(concept, $"lengthen: no belt from ({pts[0].x:0.#},{pts[0].y:0.#}) to ({pts[1].x:0.#},{pts[1].y:0.#}): {pb.Reason}"); continue; }   // the junction stays (see BuildOnLine)
                    Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s lengthens the line: a belt from ({at.x:0.#},{at.y:0.#}) {len} m toward the road; {lengthenWhy}");
                    return true;
                }
            }
            return want is Vec2 wp && GrowTo(concept, line, wp, fullRoad);
        }

        /// <summary>For a test: the line with the most flow to spare grows toward this place.</summary>
        public bool GrowLine(Vec2 want) => LinesOf(sim).OrderByDescending(l => l.Spare).FirstOrDefault() is SupplyLine l && Lengthen("belts", l, RoadNear(45), want);
        /// <summary>
        /// The junctions the routed growth laid, with their branch's next point: plain at first (an overflow costs a plank, day 1 has none), an overflow
        /// facing the branch as soon as the pile pays it, so the fire gets what the branch's towers leave (wood probe, round 90: half of 56 wood a
        /// minute went into the fire beside such a junction while its towers stood empty). Not where another way out leads to towers: they would wait.
        /// </summary>
        readonly List<(Vec2 at, Vec2 to)> grown = new List<(Vec2, Vec2)>();
        void GrownFirst()
        {
            var w = sim.World;
            for (int i = grown.Count - 1; i >= 0; i--)
            {
                var (at, to) = grown[i]; int cell = w.Grid.CellOf(at), bo = w.BuildingOn(cell);
                if (bo < 0 || T.Buildings[w.Buildings.items[bo].Kind].Name != CommandLog.Junction || T.FindBuilding("belt_overflow") < 0 || Barred("belt_overflow")) { grown.RemoveAt(i); continue; }
                var d = to - at; int front = Math.Abs(d.x) >= Math.Abs(d.y) ? (d.x > 0 ? 1 : 3) : (d.y > 0 ? 0 : 2); bool others = false;
                for (int side = 0; side < 4; side++)
                {
                    int n = w.Neighbour(cell, side);
                    if (side == front || n < 0) continue;
                    if (w.BuildingOn(n) >= 0) { others |= T.Buildings[w.Buildings.items[w.BuildingOn(n)].Kind].Role == BuildingRole.Tower; continue; }
                    if (w.BeltOn(n) < 0 && w.BridgeOn(n) < 0) continue;
                    int p = w.PieceTouching(n, World.Opposite(side));
                    if (p >= 0 && w.BeltPieces.items[p].Out != World.Opposite(side)) others |= Downstream(n).tower;
                }
                if (others) continue;
                var r = sim.Apply(new PlaceBuilding("belt_overflow", at, front == 1 ? 270 : front == 3 ? 90 : front == 0 ? 180 : 0));
                if (!r.Ok) { if (!(r.Reason ?? "").StartsWith("not_enough") && r.Reason != Reasons.WalkToBuild) { Blocked("belts", "the branch's overflow: " + r.Reason); grown.RemoveAt(i); } continue; }
                Did("overflow", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the junction at ({at.x:0.#},{at.y:0.#}) feeds its branch first");
                grown.RemoveAt(i);
            }
        }
        /// <summary>For a test: the routed growth alone, on the line with the most flow to spare.</summary>
        public bool GrowRouted(Vec2 want) => LinesOf(sim).OrderByDescending(l => l.Spare).FirstOrDefault() is SupplyLine l && GrowTo("belts", l, want, SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live));
        /// <summary>
        /// The fight session's "a line must reach the place the towers are wanted": with no free end and no straight branch, a routed belt from a
        /// junction standing on the line (else a new one on a free tile) to the free ground nearest the wanted place, 5 m or more off the
        /// monsters' road, 6 to 16 m from that place. A belt is laid only when the line then holds its tiles.
        /// </summary>
        bool GrowTo(string concept, SupplyLine line, Vec2 want, List<Vec2> fullRoad)
        {
            var w = sim.World; var grid = w.Grid;
            var near = new List<(Vec2 p, float d)>();
            for (int x = -16; x <= 16; x++)
                for (int y = -16; y <= 16; y++)
                {
                    var p = grid.CellCentre(grid.CellOf(want + new Vec2(x, y))); float d = Vec2.Dist(p, want);
                    if (d < 6 || d > 16 || !w.TileEmpty(grid.CellOf(p)) || !OffRoad(p, fullRoad, 5)) continue;
                    if (line.Cells.Any(c => Vec2.Dist(grid.CellCentre(c), p) < 4)) continue;   // new ground, not beside what it has
                    near.Add((p, d));
                }
            if (near.Count == 0) { Blocked(concept, $"grow: no free ground 6 to 16 m from ({want.x:0},{want.y:0})"); return false; }
            var avoid = new HashSet<int>();
            foreach (var q in fullRoad.Where(q => Vec2.Dist(q, want) <= 40)) for (int x = -4; x <= 4; x++) for (int y = -4; y <= 4; y++) avoid.Add(grid.CellOf(q + new Vec2(x, y)));
            var starts = line.Junctions.Select(j => w.Buildings.TryResolve(j, out int x) ? grid.CellOf(w.Buildings.items[x].Pos) : -1).Where(c => c >= 0).Select(c => (c, stands: true))
                .Concat(line.Cells.Where(c => !w.Pinned(c) && JunctionGoes(c)).Select(c => (c, stands: false)))
                .OrderBy(x => Vec2.Dist(grid.CellCentre(x.c), want)).Take(12).ToList();
            string why = "no way for a belt";
            foreach (var band in new[] { 10f, 16f })
                foreach (var (c0, _) in starts)
                {
                    // asked now, not when the list was made: the first band may have put a junction on this tile (no belt piece there any more)
                    bool stands = w.BuildingOn(c0) >= 0;
                    if (!stands && w.BeltOn(c0) < 0) continue;
                    int sides = stands ? 15 : 15 & ~(1 << w.BeltPieces.items[w.BeltOn(c0)].In) & ~(1 << w.BeltPieces.items[w.BeltOn(c0)].Out);
                    bool bridges = w.RouteWithoutBridges; w.RouteWithoutBridges = true;
                    var pts = w.RouteTiles(new List<int> { c0 }, near.Where(n => n.d <= band).Select(n => grid.CellOf(n.p)).ToList(), sides, avoid);
                    w.RouteWithoutBridges = bridges;
                    if (pts == null || pts.Count < 2) continue;
                    float run = 0; for (int i = 1; i < pts.Count; i++) run += Vec2.Dist(pts[i - 1], pts[i]);
                    if (run > 40) { why = $"the way is {run:0} m"; continue; }
                    int wood = St.PileByItem[St.ItemIndex("wood")], price = (int)Math.Ceiling(run * T.Belt.CostPerTile.Count(St.ItemIndex("wood"))) + (stands ? 0 : 2);
                    if (wood < price) { Blocked(concept, $"grow: not_enough_wood ({wood} of {price})"); return false; }
                    var at = pts[0];
                    if (!stands) { var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, at, 0)); if (!j.Ok) { why = "junction: " + j.Reason; continue; } }
                    var r = LayBelt(pts);
                    if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                    if (!stands) grown.Add((at, pts[1]));
                    Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s lengthens the line: a routed belt of {run:0} m from {(stands ? "its junction" : "a new junction")} at ({at.x:0.#},{at.y:0.#}) to ({pts[^1].x:0.#},{pts[^1].y:0.#}); {lengthenWhy}");
                    return true;
                }
            Blocked(concept, $"grow: no belt to ({want.x:0},{want.y:0}): {why}");
            return false;
        }

        /// <summary>
        /// His "it goes from a tree to the turret but does nothing besides taking space": belt tiles in no maker's network (nothing can ever
        /// feed them), empty for 60 s, are taken back, never the ones the map came with. A tile of a live network stays, carrying or not; so does one a wrecked or rising maker feeds.
        /// </summary>
        readonly Dictionary<int, long> unfedSince = new Dictionary<int, long>();
        HashSet<int>? mapBelts;
        void TakeBackDeadBelts()
        {
            if (mapBelts == null) { mapBelts = new HashSet<int>(); for (int s = 0; s < sim.World.BeltPieces.High; s++) if (sim.World.BeltPieces.IsAlive(s)) mapBelts.Add(sim.World.BeltPieces.items[s].Id); }
            var w = sim.World; var fed = new HashSet<int>(); var js = new List<int>(); var cells = new List<int>();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                // what gives into a belt, by the rules' own answer: a maker, an unloader, a storehouse with its own stock (26 Nov, card bot-storage: the
                // belt out of the arrows' storehouse was taken back 60 s after it was laid); a junction only passes goods on
                int kind = w.Buildings.items[s].Kind;
                if (!w.GivesOutput(kind) || T.Buildings[kind].Role == BuildingRole.Merge) continue;
                w.OutputNetwork(w.Buildings.items[s].Id, js, cells); fed.UnionWith(cells);
            }
            for (int s = 0; s < w.BeltPieces.High; s++)
            {
                if (!w.BeltPieces.IsAlive(s)) continue;
                var b = w.BeltPieces.items[s];
                if (mapBelts.Contains(b.Id) || fed.Contains(b.Cell) || b.ItemCount > 0 || w.Pinned(b.Cell)) { unfedSince.Remove(b.Id); continue; }
                if (!unfedSince.TryGetValue(b.Id, out long since)) { unfedSince[b.Id] = sim.TickCount; continue; }
                if (sim.TickCount - since < 60 * SimTime.TicksPerSecond) continue;
                if (sim.Apply(new RemoveBeltRun(b.Id)).Ok) { Did("belts", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s takes back a belt at ({b.Pos.x:0.#},{b.Pos.y:0.#}) that no maker feeds"); unfedSince.Remove(b.Id); return; }
                unfedSince[b.Id] = sim.TickCount;   // out of the hero's reach: asked again later
            }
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

        /// <summary>
        /// A line tile a new junction can go on: none touching it, and the rules take a junction there now (paying aside). From rules 127 a junction on
        /// a sloped belt tile is refused "slope" like any building; the abbey's start belt runs down its west slope, and every branch was tried from
        /// the 12 sloped tiles nearest the road and none from the flat (26 Nov, FTT-181, test need:damage abbey-towers-on-the-flat: 1 tower by dusk).
        /// Rules 128 took junctions on sloped tiles again, and the branches went back to the slope first (guard 166/214 down to 104/158, FTT-193):
        /// the bot keeps its junctions on the flat whatever the rules allow (test lines no-junction-on-a-slope).
        /// Rules 130 (FTT-207) price a building on a leaning tile in stone again; a belt piece pays nothing, and the bot still keeps junctions
        /// and towers (PlanBot.Spots.cs) off the slopes.
        /// </summary>
        bool JunctionGoes(int cell)
        {
            if (sim.World.Grid.Sloped(cell) || sim.World.TouchesJunction(cell)) return false;
            var r = sim.Check(new PlaceBuilding(CommandLog.Junction, sim.World.Grid.CellCentre(cell), 0));
            return r.Ok || r.Reason == Reasons.WalkToBuild || (r.Reason ?? "").StartsWith("not_enough");
        }

        /// <summary>A maker with nowhere to send its goods joins the nearest junction of another belt network within JoinReach (merged, not a belt of its own).</summary>
        bool JoinNearest(int maker, Vec2 at)
        {
            var w = sim.World;
            // a base camp's wood and a sawmill's planks go to the fire itself: never onto a belt that feeds towers
            bool baseOnly = extras.Any(x => x.key.StartsWith("need:planks") && ids.TryGetValue(x.key, out int xid) && xid == maker);
            if (baseOnly)
            {
                var rb = sim.RouteBelt(maker, St.Hearthfire.Id);
                if (rb.Ok && LayBelt(new List<Vec2>(rb.Points), maker).Ok) { Did("belts", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the maker at ({at.x:0},{at.y:0}) belted to the fire"); return true; }
            }
            foreach (var line in LinesOf(sim).Where(l => !l.Makers.Contains(maker)))
                foreach (int jid in line.Junctions.Where(j => w.Buildings.TryResolve(j, out int x) && (!baseOnly || !Downstream(w.Grid.CellOf(w.Buildings.items[x].Pos)).tower) && !LeadsWrong(maker, w.Grid.CellOf(w.Buildings.items[x].Pos)) && Vec2.Dist(w.Buildings.items[x].Pos, at) <= JoinReach)
                                                  .OrderBy(j => w.Buildings.TryResolve(j, out int x) ? Vec2.Dist(w.Buildings.items[x].Pos, at) : 999))
                {
                    var r = sim.RouteBelt(maker, jid);
                    if (!r.Ok || !LayBelt(new List<Vec2>(r.Points), maker).Ok) continue;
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
                if (!ids.TryGetValue(key, out int camp)) continue;   // the hero still walks to put it up
                // a camp taken down (no belt anywhere, PlanBot.cs) or wrecked leaves the list: it held every later camp for a line back for the
                // rest of the game (26 Nov, FTT-197, test abbey-more-towers-reach-the-stack-point: one camp taken down at 120 s, 3 towers by dusk)
                if (!St.Buildings.TryResolve(camp, out int cs)) { joining.RemoveAt(i); continue; }
                if (St.Buildings.Items[cs].Rising) continue;
                var line = LinesOf(sim).FirstOrDefault(l => l.Makers.Contains(lineMaker));
                if (line == null || line.Makers.Contains(camp)) { joining.RemoveAt(i); continue; }
                var w = sim.World; var grid = w.Grid; var cat = St.Buildings.Items[cs].Pos;
                // a junction the line already has first (the overflow by the fire, a tower's): no new one to place. Within JoinReach, as
                // JoinNearest: joined every round, a camp waiting since an earlier day took a junction 24 m off and its belt brought stone onto a
                // tower branch, seven towers taken down at dusk (26 Nov, FTT-197, seed 108 alone, day 4)
                bool joined = false;
                foreach (int jid in line.Junctions.Where(j => St.Buildings.TryResolve(j, out int x) && Vec2.Dist(St.Buildings.Items[x].Pos, cat) <= JoinReach && !LeadsWrong(camp, grid.CellOf(St.Buildings.Items[x].Pos))).OrderBy(j => St.Buildings.TryResolve(j, out int x) ? Vec2.Dist(St.Buildings.Items[x].Pos, cat) : 999))
                {
                    var r0 = sim.RouteBelt(camp, jid);
                    if (!r0.Ok || !LayBelt(new List<Vec2>(r0.Points), camp).Ok) continue;
                    St.Buildings.TryResolve(jid, out int jx);
                    Did(concept, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the camp at ({cat.x:0},{cat.y:0}) joins the line at its junction ({St.Buildings.Items[jx].Pos.x:0.#},{St.Buildings.Items[jx].Pos.y:0.#}): {r0.Points.Count} belt pieces");
                    joining.RemoveAt(i); joined = true;
                    break;
                }
                if (joined) continue;
                // a new junction on the line only once a camp (each one tried and not taken back adds a junction to the line for good)
                if (!newJunctionFor.Add(key)) { if (sim.TickCount % (60 * SimTime.TicksPerSecond) == 0) Blocked(concept, $"the camp at ({cat.x:0},{cat.y:0}) finds no way onto its line"); continue; }
                var set = new HashSet<int>(line.Cells);
                foreach (int cell in line.Cells.Where(c => Vec2.Dist(grid.CellCentre(c), cat) <= JoinReach && !w.TouchesJunction(c) && Straight(grid, c, set) && !LeadsWrong(camp, c)).OrderBy(c => Vec2.Dist(grid.CellCentre(c), cat)).Take(8))
                {
                    var at = grid.CellCentre(cell);
                    var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, at, 0));
                    if (!j.Ok || j.Id == 0) continue;
                    var r = sim.RouteBelt(camp, j.Id);
                    if (r.Ok && LayBelt(new List<Vec2>(r.Points), camp).Ok)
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
