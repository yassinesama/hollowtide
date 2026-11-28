#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The economy part of the needs (feed-the-towers-bots): camps (need:income), the sawmill (need:planks), the hero's day carrying.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>
        /// The spots need:income may take next, best first (nearest the fire): on the map's safe grid, the ground free, 4 trees of its own
        /// with the camps given (standing and ordered) and leaving each of them 4. Pure: places nothing.
        /// </summary>
        public List<(Vec2 p, float share)> IncomeSpots(List<Vec2> camps, List<Vec2>? deliver = null) => IncomeSpotsLazy(camps, deliver).ToList();
        /// <summary>The same, one at a time: whoever wants only the first, or whether there is one, does not pay the belt check of the rest (7.7 s of a game).</summary>
        IEnumerable<(Vec2 p, float share)> IncomeSpotsLazy(List<Vec2> camps, List<Vec2>? deliver = null)
        {
            int k = T.FindBuilding("lumber_camp");
            if (k < 0 || Barred("lumber_camp")) return Enumerable.Empty<(Vec2, float)>();
            var fire = St.Hearthfire.Pos; float radius = T.Buildings[k].WorkRadius, size = T.Buildings[k].Size;
            var trees = SenseRules.Trees(sim, true);
            deliver ??= BaseBelts();
            // his "never one belt per maker" (concept learner, fault I: 12 camps, two with nowhere to send wood, 322 belt pieces): a camp's
            // spot is within JoinReach of where it delivers (a belt going to its purpose, or the base), the nearest first; the default order
            // (nearest the fire) only breaks ties. Score terms: own trees (a floor), distance to where it delivers, distance to the fire.
            float Connect(Vec2 p) => deliver.Count == 0 ? float.MaxValue : deliver.Min(d => Vec2.Dist(d, p));
            // sorted before the dear checks, and the sort is stable: the same spots in the same order, each checked only when it is asked for
            return TreeCells(trees, radius, k)
                .Where(p => camps.All(c => Vec2.Dist(c, p) >= size + 1))
                .Select(p => (p, way: Connect(p))).Where(x => x.way <= JoinReach)
                .OrderBy(x => Math.Round(x.way)).ThenBy(x => Vec2.Dist(x.p, fire))
                .Select(x => (x.p, share: SenseRules.GroveShare(x.p, trees, camps, radius)))
                .Where(x => x.share >= SenseRules.TreesPerCamp - 0.01f && !Starves(x.p, trees, camps, radius) && sim.World.CheckBuilding(k, x.p, out _) == null)
                // a camp that could not be joined is not built (concept learner: 4 of 13 camps joined to nothing; test abbey-camps-all-joined-at-dusk)
                .Where(x => Joinable(x.p, size, deliver));
        }
        /// <summary>The safe cells with trees enough in a camp's reach, in the grid's order; worked out again only when the trees or the grid change.</summary>
        List<Vec2>? treeCells, treeCellsOf; HashSet<(int, int)>? treeCellsGrid;
        List<Vec2> TreeCells(List<Vec2> trees, float radius, int camp)
        {
            var grid = SafeGrid();
            if (treeCells != null && treeCellsGrid == grid && treeCellsOf!.SequenceEqual(trees)) return treeCells;
            treeCellsOf = trees; treeCellsGrid = grid;
            // FTT-397: from rules 146 a camp stands with a tree under it (any of its spots: on top, or with FTT-408's reach beside it), in the grid's order
            var spots = OnNode(camp) ? new HashSet<(int, int)>(trees.SelectMany(t => OnNodeSpots(camp, t, 0)).Select(p => ((int)Math.Round(p.x), (int)Math.Round(p.y)))) : null;
            return treeCells = grid.Where(c => spots == null || spots.Contains(c)).Select(c => new Vec2(c.Item1, c.Item2)).Where(p => trees.Count(t => Vec2.Dist(t, p) <= radius) >= SenseRules.TreesPerCamp).ToList();
        }
        /// <summary>
        /// A belt could run from a building at p to one of the 3 nearest points it delivers to: an L shaped belt (either corner first) from
        /// its edge to the tile beside that point, as the rules would lay it now. Only a first check; the belts concept lays the real route.
        /// </summary>
        bool Joinable(Vec2 p, float size, List<Vec2> deliver)
        {
            foreach (var d in deliver.OrderBy(d => Vec2.Dist(d, p)).Take(3))
            {
                var to = d - p; float half = size / 2 + 0.5f;
                foreach (bool xFirst in new[] { true, false })
                {
                    var dir = xFirst ? new Vec2(Math.Sign(to.x), 0) : new Vec2(0, Math.Sign(to.y));
                    if (dir.x == 0 && dir.y == 0) continue;
                    // FTT-397: from the tile centres along that side (p + dir * half alone lies on a tile edge across it for an even footprint, and the
                    // check passed on a row beside it: the abbey's supply camps, boxed in by their grove, found no way onto their line)
                    var across = new Vec2(-dir.y, dir.x); float wide = size / 2;
                    for (float o = -wide + 0.5f; o < wide; o++)
                    {
                        var a = p + dir * half + across * o;
                        var corner = xFirst ? new Vec2(d.x, a.y) : new Vec2(a.x, d.y);
                        var end = d - new Vec2(Math.Sign(d.x - corner.x), Math.Sign(d.y - corner.y));
                        var pts = new List<Vec2> { a, corner, end };
                        var c = sim.Check(new PlaceBelt(pts));
                        if (c.Ok || c.Reason == Reasons.WalkToBuild) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Camps the rules still allow at this fire level (core's rules 109, a row's "maxByLevel"; State.BuildCap counts frames and ruins); 99 without a cap.</summary>
        int CampRoom() { var (have, cap, _) = St.BuildCap("lumber_camp"); return cap <= 0 ? 99 : Math.Max(0, cap - have); }

        /// <summary>Seconds to the night: the day's rest plus the dusk (its length from the first dusk seen, 0 before).</summary>
        float SecondsToNight() => St.Clock.Phase == Phase.Night ? 0 : St.Clock.Phase == Phase.Dusk ? St.Clock.SecondsLeftInPhase : St.Clock.SecondsLeftInPhase + duskSeconds;

        /// <summary>The longest belt a new camp may need to reach where it delivers (metres).</summary>
        public const float JoinReach = 20;
        /// <summary>Where a camp for the base delivers: every tile of a belt network standing (they all end at the fire or a tower) and the fire's edge.</summary>
        List<Vec2> BaseBelts()
        {
            var grid = sim.World.Grid;
            var l = LinesOf(sim).SelectMany(x => x.Cells).Select(c => grid.CellCentre(c)).ToList();
            l.Add(St.Hearthfire.Pos);
            return l;
        }
        /// <summary>
        /// need:income is the base's (storage) camp: it asks while the pile holds under StorageFloor wood, or no camp of the bot's own is up or ordered, one camp at a time (a camp counts
        /// from the moment it is ordered: his "it shouldn't have 12 camps to start with"). A line's camps are need:supply's.
        /// </summary>
        public const int StorageFloor = 100;
        bool StorageWants() => (St.PileByItem[St.ItemIndex("wood")] < StorageFloor || !extras.Any(x => x.kind == "lumber_camp") || SeasonShort()) && !extras.Any(x => x.kind == "lumber_camp" && x.key.StartsWith("need:income") && !(ids.TryGetValue(x.key, out int id) && St.Buildings.TryResolve(id, out int s) && !St.Buildings.Items[s].Rising));

        int seasonGoalFor = -1; float seasonGoal;
        /// <summary>
        /// The season that starts within two days brings the camps that stand less wood a minute than they made when it came that near (a tree grows back by the
        /// season's share, seasons.json): more camps while the pile still pays them, until the next season's wood is what it was.
        /// </summary>
        bool SeasonShort()
        {
            var (now, next, starts) = WoodRates();
            if (starts < 0 || starts - St.Clock.Day > 2 || next >= now) return false;
            if (seasonGoalFor != starts) { seasonGoalFor = starts; seasonGoal = now; }
            return next < seasonGoal - 0.5f;
        }
        /// <summary>What the standing camps can make of wood a minute in this season and in the next (their trees' regrowth by the rows, held to the camp's own pace), and the day it starts (-1: none comes).</summary>
        (float now, float next, int starts) WoodRates()
        {
            var cal = sim.Content.Calendar; int per = Math.Max(1, cal.NightsPerSeason), i = St.Clock.SeasonIndex, n = sim.Map.Endless != null ? (i + 1) % Math.Max(1, cal.Seasons.Count) : i + 1;
            float a = sim.World.RegrowMultiplier, b = n < cal.Seasons.Count && cal.Seasons.Count > 1 && cal.Seasons[i].RegrowMultiplier > 0 ? a * cal.Seasons[n].RegrowMultiplier / cal.Seasons[i].RegrowMultiplier : a;
            int starts = n < cal.Seasons.Count && cal.Seasons.Count > 1 ? ((St.Clock.Day - 1) / per + 1) * per + 1 : -1;
            int k = T.FindBuilding("lumber_camp"); if (k < 0) return (0, 0, starts);
            var row = T.Buildings[k]; var camps = new List<Vec2>(); float pace = 60f / Math.Max(0.1f, row.SecondsPerItem);
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == k && !St.Buildings.Items[s].Wrecked && !St.Buildings.Items[s].Paused) camps.Add(St.Buildings.Items[s].Pos);
            var grows = new float[camps.Count];
            for (int q = 0; q < St.Nodes.High && camps.Count > 0; q++)
            {
                if (!St.Nodes.IsAlive(q) || !row.Works(St.Nodes.Items[q].Kind)) continue;
                int at = -1; float best = row.WorkRadius; for (int c = 0; c < camps.Count; c++) { float d = Vec2.Dist(camps[c], St.Nodes.Items[q].Pos); if (d <= best) { best = d; at = c; } }
                if (at >= 0) grows[at] += 60f * St.Nodes.Items[q].RegrowPerSecond;
            }
            return (grows.Sum(g => Math.Min(pace, g * a)), grows.Sum(g => Math.Min(pace, g * b)), starts);
        }

        /// <summary>The camps need:income would still put up, in order, if asked again and again (his "once we reached the max, it should say no"): the next spot taken each time, until none is left.</summary>
        public List<(Vec2 p, float share)> IncomeOrder(int most = 40)
        {
            var camps = CampsKnown(); var order = new List<(Vec2, float)>();
            var deliver = BaseBelts();
            while (order.Count < most)
            {
                var next = IncomeSpotsLazy(camps, deliver).FirstOrDefault();
                if (next.p.x == 0 && next.p.y == 0 && next.share == 0) break;
                order.Add(next); camps.Add(next.p); deliver.Add(next.p);   // its own belt then joins the next camps
            }
            return order;
        }

        /// <summary>A new camp here would leave a camp near it with fewer than 4 trees of its own (test need:income eight-trees-two-camps: the third took the first two's share).</summary>
        static bool Starves(Vec2 p, List<Vec2> trees, List<Vec2> camps, float radius)
        {
            foreach (var c in camps.Where(c => Vec2.Dist(c, p) <= 2 * radius))
            {
                var others = camps.Where(o => Vec2.Dist(o, c) > 0.5f).Append(p).ToList();
                if (SenseRules.GroveShare(c, trees, others, radius) < SenseRules.TreesPerCamp - 0.01f) return true;
            }
            return false;
        }

        /// <summary>The camps standing and the ones ordered that the hero is still walking to (test need:income eight-trees-two-camps: a third went up on a grove of 8 while the second was only ordered).</summary>
        List<Vec2> CampsKnown()
        {
            var camps = SenseRules.Camps(sim);
            foreach (var (key, kind, at) in extras) if (kind == "lumber_camp" && !ids.ContainsKey(key) && !camps.Any(c => Vec2.Dist(c, at) < 0.6f)) camps.Add(at);
            return camps;
        }

        /// <summary>Where the goods on this belt cell still go: a tower takes from it or from a belt or junction after it, the fire does.</summary>
        (bool tower, bool fire) Downstream(int start, HashSet<int>? towers = null, HashSet<int>? others = null)
        {
            var w = sim.World; bool tower = false, fire = false;
            var seen = new HashSet<int>(); var queue = new Queue<int>();
            seen.Add(start); queue.Enqueue(start);
            void Go(int n, int back, bool runsIn)
            {
                if (n < 0) return;
                int bo = w.BuildingOn(n);
                if (bo >= 0)
                {
                    var role = T.Buildings[w.Buildings.items[bo].Kind].Role;
                    if (role == BuildingRole.Tower) { tower = true; towers?.Add(bo); }   // a tower takes from a belt running past its side too (rules 23)
                    else if (runsIn && w.Buildings.items[bo].Id == St.Hearthfire.Id) fire = true;
                    else if (runsIn && role != BuildingRole.Merge) others?.Add(bo);
                    else if (runsIn && role == BuildingRole.Merge && seen.Add(n)) queue.Enqueue(n);
                    return;
                }
                if (!runsIn || w.BeltOn(n) < 0) return;
                int p = w.PieceTouching(n, back);
                if (w.BeltPieces.items[p].Out == back) return;   // it runs into this side
                if (w.BeltPieces.items[p].In != back) return;    // it only passes by
                if (seen.Add(n)) queue.Enqueue(n);
            }
            while (queue.Count > 0 && seen.Count < 4000)
            {
                int c = queue.Dequeue(); bool junction = w.BuildingOn(c) >= 0;
                int o = junction ? -1 : w.BeltPieces.items[w.BeltOn(c)].Out;
                for (int side = 0; side < 4; side++) Go(w.Neighbour(c, side), World.Opposite(side), junction || side == o);
            }
            return (tower, fire);
        }

        /// <summary>
        /// His "if a tower or smtg is red for too long. It should be removed and you should investigate why": every building the bot built,
        /// towers and makers alike, by the game's own light (World.LightOfId). Red for RedSeconds: the cheap cure once (a belt from the nearest
        /// line to a tower, a maker joined to a line or the fire). Red for RedSeconds more: taken down by day, with a line saying the kind, the
        /// place, the seconds and the reason. A paused building is amber, a frame has no light, the map's own buildings and the fire are never in it.
        /// </summary>
        readonly Dictionary<int, (long ticks, long seen, bool cured)> red = new Dictionary<int, (long, long, bool)>();
        int redNow;
        void RedWatch()
        {
            GoodsWatch(); GrownFirst(); StoneOn(); IronWatch(); UnloadWatch(); OutletWatch(); ArrowsWatch();
            redNow = 0;
            foreach (var (key, kind, at) in extras.ToList())
            {
                if (!ids.TryGetValue(key, out int id) || !St.Buildings.TryResolve(id, out int s)) continue;
                var b = St.Buildings.Items[s];
                // its red time is added up: a wreck, a rebuild and the game's grace after it hold the clock, only a tower or maker that is lit starts it
                // over (round 90: front volleys wrecked and put back for days, empty; test red-watch-a-wreck-is-no-fresh-start)
                var light = sim.World.LightOfId(id, out var why);
                if (b.Wrecked || b.Rising || (light == BuildingLight.None && why == LightReason.Grace)) { if (red.TryGetValue(id, out var held)) red[id] = (held.ticks, sim.TickCount, held.cured); continue; }
                if (light != BuildingLight.Red) { red.Remove(id); continue; }
                // the arrow workshop stands still by design: full once its storehouse is, dry while the pile rests its unloader (card bot-storage)
                if (key.StartsWith(ArrowsOwner) && (why == LightReason.OutputFull || why == LightReason.NoInput)) { red.Remove(id); continue; }
                redNow++;
                // a maker with no input waits: by night and at dusk the towers take the wood first, so only its day seconds count (test red-watch-leaves-a-mill-dry-by-night)
                // and while a tower of its line is short of a full store (round 83 centre, day 4: seven of nine filled until 940 s, the sawmill worked from 970)
                bool waits = !St.IsTower(b) && why == LightReason.NoInput;
                if (waits && (St.Clock.Phase != Phase.Day || LinesOf(sim).Any(l => l.Towers.Any(t => !Full(t)) && l.Cells.Any(c => Vec2.Dist(sim.World.Grid.CellCentre(c), b.Pos) <= 9)))) { red.Remove(id); continue; }
                if (!red.TryGetValue(id, out var r)) { red[id] = (0, sim.TickCount, false); continue; }
                r = (r.ticks + sim.TickCount - r.seen, sim.TickCount, r.cured); red[id] = r;
                int sec = (int)(r.ticks / SimTime.TicksPerSecond);
                if (sec < plan.RedSeconds) continue;
                if (!r.cured) { if (waits) Did("red", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Words(T.Buildings[b.Kind].Name)} at ({b.Pos.x:0.#},{b.Pos.y:0.#}) red {plan.RedSeconds} s, no wood reaching it: a belt out is no cure"); else RedCure(id, b); red[id] = (r.ticks, r.seen, true); continue; }
                if (sec < 2 * plan.RedSeconds || St.Clock.Phase != Phase.Day) continue;
                string what = $"red {sec} s: {Words(T.Buildings[b.Kind].Name)} at ({b.Pos.x:0.#},{b.Pos.y:0.#}), {(WrongItemBefore(sim, id) is int wrong && wrong >= 0 ? $"wrong item on its branch ({T.Items[wrong]})" : RedWhy(why))}";
                if (!sim.Apply(new Remove(id)).Ok) continue;
                TakenDown++; red.Remove(id); redNow--; extras.RemoveAll(x => x.key == key); ids.Remove(key);
                Did("red", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s taken down, {what}");
            }
        }
        static string RedWhy(LightReason why) => why switch
        {
            LightReason.NoBelt => "no belt", LightReason.EmptyShots or LightReason.NoInput or LightReason.FeedSlow => "no wood reaching it", LightReason.OutputFull => "output full, no way out",
            LightReason.NoTrees or LightReason.RockEmpty => "no trees left", _ => why.ToString(),
        };
        void RedCure(int id, Building b)
        {
            string did = "no line near to join";
            if (St.IsTower(b))
            {
                foreach (int j in LinesOf(sim).Where(l => l.Given > 0).SelectMany(l => l.Junctions).Where(j => St.Buildings.TryResolve(j, out int x) && Vec2.Dist(St.Buildings.Items[x].Pos, b.Pos) <= JoinReach)
                             .OrderBy(j => St.Buildings.TryResolve(j, out int x) ? Vec2.Dist(St.Buildings.Items[x].Pos, b.Pos) : 99).Take(6))
                {
                    var r = sim.RouteBelt(j, id);
                    if (r.Ok && LayBelt(new List<Vec2>(r.Points)).Ok) { did = "a belt from the nearest junction"; break; }
                }
            }
            else if (JoinNearest(id, b.Pos)) did = "joined to a line";
            Did("red", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s {Words(T.Buildings[b.Kind].Name)} at ({b.Pos.x:0.#},{b.Pos.y:0.#}) red {plan.RedSeconds} s, cure: {did}");
        }

        /// <summary>
        /// His "the sawmill ... on the line of a lumberjack to storage", "not lumberjack that feed towers": the belt tiles whose goods go on to
        /// the fire and pass no tower any more. On a network that also feeds towers that is the stretch after the last one, so a sawmill there
        /// takes only from what the towers left (learner, day 2: every camp had merged with a tower line and no sawmill was ever offered).
        /// </summary>
        List<int> BaseStretch(SupplyLine l) => l.Cells.Where(c => Downstream(c) is var d && d.fire && !d.tower).ToList();
        /// <summary>Each network in a few words, for a test's message: its makers, towers, tiles, and the stretch to the base past its last tower.</summary>
        public string BaseStretchText() => string.Join("; ", LinesOf(sim).Select(l => $"{l.Makers.Count} makers {l.Towers.Count} towers {l.Cells.Count} tiles, base stretch " + string.Join(" ", BaseStretch(l).Select(c => sim.World.Grid.CellCentre(c)).Select(c => $"({c.x:0.#},{c.y:0.#})"))));
        /// <summary>A network carrying wood with no sawmill of its own yet.</summary>
        List<SupplyLine> LinesWithoutMill()
        {
            int camp = T.FindBuilding("lumber_camp");
            return LinesOf(sim).Where(l => l.Makers.Any(m => St.Buildings.TryResolve(m, out int s) && St.Buildings.Items[s].Kind == camp)).ToList();
        }
        bool OwnCampStands() => extras.Any(x => x.kind == "lumber_camp" && ids.TryGetValue(x.key, out int id) && St.Buildings.TryResolve(id, out int s) && !St.Buildings.Items[s].Rising && !St.Buildings.Items[s].Wrecked);
        /// <summary>
        /// Wood is left over on this network now: its delivering camps give 30 a minute (half a sawmill's food) more than its towers that still
        /// take some use, and wood lies on its stretch to the base (on a network without one, on its belts).
        /// </summary>
        bool WoodFlows(SupplyLine l)
        {
            float taking = l.Towers.Where(t => !Full(t) && St.Buildings.TryResolve(t, out _)).Sum(t => { St.Buildings.TryResolve(t, out int s); return UsesPerMinute(T, T.Buildings[St.Buildings.Items[s].Kind]); });
            if (l.Given - taking - (MillThere() ? MillsTake(l) : 0) < 30) return false;
            var w = sim.World; var cells = BaseStretch(l); if (cells.Count == 0) cells = l.Cells;
            return cells.Any(c => w.BeltOn(c) >= 0 && w.BeltPieces.items[w.BeltOn(c)].ItemCount > 0);
        }
        /// <summary>A sawmill stands, rises or is ordered.</summary>
        bool MillThere()
        {
            int k = T.FindBuilding("sawmill");
            return CountBuildings(b => b.Kind == k && !b.Wrecked) > 0 || extras.Any(x => x.kind == "sawmill" && !ids.ContainsKey(x.key));
        }

        /// <summary>
        /// need:grow can act now: the rules allow the next level, and its bill does not take what tonight's towers cost: while tonight's gap is
        /// open and a tower has a place, the pile must pay the bill and that tower too. It says why it waits (test need:grow waits-for-tonights-towers).
        /// </summary>
        int GrowRoom()
        {
            if (!sim.Check(new GrowHearthfire()).Ok) return 0;
            // tonight's gap is not known before the monsters' roads are
            if (!SenseRules.RoadsKnown(sim)) return 0;
            if (SpotsLeft("need:damage") <= 0) return 1;
            var tonight = CoverNight(0);
            if (WidestGap(tonight) is not string dk) return 1;
            var best = ClosersOf(T, tonight, dk, TowerKinds());
            if (best.Count == 0) return 1;
            var bill = sim.Content.HearthfireLevels[Math.Max(1, Math.Min(St.Hearthfire.Level, sim.Content.HearthfireLevels.Count)) - 1].ToNext;
            var cost = T.Buildings[best[0].kind].Cost;
            foreach (int item in cost.Items.Distinct())
            {
                int left = St.PileByItem[item] - bill.Where(x => x.item == item).Sum(x => x.count);
                if (left >= cost.Count(item)) continue;
                Blocked("need:grow", $"waits for tonight's towers: the {dk} gap is {tonight.ByKind[dk].gap:0} damage a second, after the fire's level {left} {T.Items[item]} are left, {Words(T.Buildings[best[0].kind].Name)} costs {cost.Count(item)}");
                return 0;
            }
            return 1;
        }

        /// <summary>
        /// His "we could have a second sawmill to support better the economy": one sawmill stands and gets wood, the fire's next level lacks planks
        /// but no wood, and the pile pays a sawmill above the storage floor. Two at most. Why not, in words (null: yes).
        /// </summary>
        string? NoSecondMill()
        {
            int k = T.FindBuilding("sawmill");
            if (CountBuildings(b => b.Kind == k && !b.Wrecked) != 1 || extras.Any(x => x.kind == "sawmill" && !ids.ContainsKey(x.key))) return "two sawmills at most, one at a time";
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == k && !St.Buildings.Items[s].Wrecked && (St.Buildings.Items[s].Rising || St.Buildings.Items[s].Paused || St.Buildings.Items[s].Stall == StallReason.NoInput || St.Buildings.Items[s].OutWayCount == 0)) return "the first sawmill is not fed and working";
            var grow = sim.Check(new GrowHearthfire());
            if (grow.Missing == null || !grow.Missing.ContainsKey("plank")) return "the fire's next level lacks no planks";
            if (grow.Missing.ContainsKey("wood")) return "the fire's next level lacks wood too";
            // its junction and its longest straight branch (6 tiles, MillSpots), priced by the rows
            int wood = St.ItemIndex("wood"), pile = St.PileByItem[wood], jk = T.FindBuilding(CommandLog.Junction);
            int price = T.Buildings[k].Cost.Count(wood) + (jk >= 0 ? T.Buildings[jk].Cost.Count(wood) : 0) + (int)Math.Ceiling(6f * T.Belt.CostPerTile.Count(wood)) + StorageFloor;
            return pile >= price ? null : $"not_enough_wood for a second sawmill ({pile} of {price})";
        }
        /// <summary>Wood a minute the sawmills standing on this network take from it (their recipe).</summary>
        float MillsTake(SupplyLine l)
        {
            int k = T.FindBuilding("sawmill"), wood = St.ItemIndex("wood"); float take = 0;
            if (k < 0 || T.Buildings[k].Recipes.Length == 0) return 0;
            var r = T.Buildings[k].Recipes[0]; float each = 0;
            for (int i = 0; i < r.In.Length; i++) if (r.In[i] == wood) each += 60f * r.InCount[i] / Math.Max(0.1f, r.Seconds);
            for (int s = 0; s < St.Buildings.High; s++)
                if (St.Buildings.IsAlive(s) && St.Buildings.Items[s].Kind == k && !St.Buildings.Items[s].Wrecked && l.Cells.Any(c => Vec2.Dist(sim.World.Grid.CellCentre(c), St.Buildings.Items[s].Pos) <= 9)) take += each;
            return take;
        }

        /// <summary>
        /// The places a sawmill can take: a junction on a base stretch tile, a straight branch of 1 to 6 tiles out of its free side, the sawmill
        /// at the branch's end, touching no other belt (touching one it drinks all its wood: test sawmill-on-the-storage-belt). Nearest the fire first.
        /// </summary>
        IEnumerable<(Vec2 at, int rot, Vec2 p, List<Vec2> branch)> MillSpots(bool shared = false)
        {
            var w = sim.World; var grid = w.Grid; int k = T.FindBuilding("sawmill");
            if (k < 0) yield break;
            var fire = St.Hearthfire.Pos;
            // turned so its out side faces away from its feed; FTT-389: its footprint and the side it takes on are the rules' (PlanBot.Foot.cs)
            var sides = new[] { (new Vec2(1, 0), 270), (new Vec2(-1, 0), 90), (new Vec2(0, 1), 180), (new Vec2(0, -1), 0) }.Where(x => TakesOnSide(k, x.Item2, x.Item1 * -1f)).ToArray();
            // 26 Nov (FTT-168): a second sawmill never goes where the belt runs on to the first one: its junction feeds it first and the first one
            // stood dry all day 2 on the abbey (test need:planks mill-fed-first-all-day-2)
            bool FeedsAMill(int c) { var hit = new HashSet<int>(); Downstream(c, null, hit); return hit.Any(s => w.Buildings.items[s].Kind == k); }
            foreach (var line in LinesWithoutMill().Where(WoodFlows))
            {
                var set = new HashSet<int>(line.Cells);
                foreach (var at in (shared ? line.Cells : BaseStretch(line)).Where(c => !w.TouchesJunction(c) && !w.Pinned(c) && !FeedsAMill(c)).OrderByDescending(c => Straight(grid, c, set)).ThenBy(c => Vec2.Dist(grid.CellCentre(c), fire)).Select(c => grid.CellCentre(c)))
                    for (int len = 1; len <= 6; len++)
                        foreach (var (side, rot) in sides)
                        {
                            if (Enumerable.Range(1, len).Any(i => !w.TileEmpty(grid.CellOf(at + side * i)))) continue;
                            if (Enumerable.Range(1, len).Any(i => i > 1 && BesideBelt(at + side * i, at))) continue;
                            foreach (var p in AgainstFace(k, rot, at + side * len, side))
                            {
                                if (MillTouches(p, rot, at + side * len)) continue;
                                if (w.CheckBuilding(k, p, out _, rot) != null) continue;
                                yield return (at, rot, p, len == 1 ? new List<Vec2> { at + side } : new List<Vec2> { at + side, at + side * len });
                            }
                        }
            }
            if (shared) yield break;
            // no straight branch fits (the abbey's stretch is 3 tiles by the fire): a routed branch of at most 14 m to a free place 4 to 10 m off
            var towers = new List<int>(); var tiles = new List<int>();
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && St.IsTower(w.Buildings.items[s]) && w.TilesOfThing(w.Buildings.items[s].Id, tiles)) towers.AddRange(tiles);
            foreach (var line in LinesWithoutMill().Where(WoodFlows))
                foreach (int c0 in (shared ? line.Cells : BaseStretch(line)).Where(c => !w.TouchesJunction(c) && !w.Pinned(c) && !FeedsAMill(c)).OrderByDescending(c => Vec2.Dist(grid.CellCentre(c), fire)).Take(3))
                {
                    var at = grid.CellCentre(c0); var piece = w.BeltPieces.items[w.BeltOn(c0)]; int tried = 0;
                    var places = new List<(Vec2 p, Vec2 side, int rot)>();
                    for (int x = -10; x <= 10; x++)
                        for (int y = -10; y <= 10; y++)
                        {
                            var near = at + new Vec2(x, y); float d = Vec2.Dist(near, at);
                            if (d < 4 || d > 10) continue;
                            foreach (var (side, rot) in sides)
                            {
                                var p = sim.SnapBuilding(near, k, rot); if (Vec2.Dist(p, near) > 0.6f) continue;   // each place once: the snap of a tile near it
                                var feed = MillFeed(p, rot, side);
                                if (w.TileEmpty(grid.CellOf(feed)) && !MillTouches(p, rot, feed) && w.CheckBuilding(k, p, out _, rot) == null) places.Add((p, side, rot));
                            }
                        }
                    foreach (var (p, side, rot) in places.OrderBy(q => Vec2.Dist(q.p, at)))
                    {
                        if (++tried > 24) break;
                        var feed = MillFeed(p, rot, side); var before = feed - side; var h = Half(k, rot);
                        if (!w.TileEmpty(grid.CellOf(before))) continue;
                        var avoid = new HashSet<int> { grid.CellOf(feed) };
                        for (float x = -h.x - 0.5f; x <= h.x + 0.6f; x++) for (float y = -h.y - 0.5f; y <= h.y + 0.6f; y++) avoid.Add(grid.CellOf(p + new Vec2(x, y)));
                        foreach (int t in towers) for (int sd = 0; sd < 4; sd++) avoid.Add(w.Neighbour(t, sd));   // a tower drinks from a belt beside it
                        bool bridges = w.RouteWithoutBridges; w.RouteWithoutBridges = true;
                        var pts = w.RouteTiles(new List<int> { c0 }, new List<int> { grid.CellOf(before) }, 15 & ~(1 << piece.In) & ~(1 << piece.Out), avoid);
                        w.RouteWithoutBridges = bridges;
                        if (pts == null || pts.Count < 2) continue;
                        float run = 0; for (int i = 1; i < pts.Count; i++) run += Vec2.Dist(pts[i - 1], pts[i]);
                        if (run > 13) continue;
                        // the junction stands on the first point: the branch starts one tile on
                        var dir = pts[1] - pts[0]; float l = Math.Max(0.1f, (float)Math.Sqrt(dir.x * dir.x + dir.y * dir.y));
                        var branch = new List<Vec2> { pts[0] + dir * (1 / l) }; branch.AddRange(pts.Skip(1).Where(q => Vec2.Dist(q, branch[0]) > 0.1f));
                        branch.Add(feed);
                        // a branch that turns on its first tile takes nothing from the junction: that tile's way in faces along the belt, not back to it
                        // (guard, stage 2: sawmills at (-8.5,2.5) on such a branch stood dry all day)
                        var d0 = pts[1] - pts[0]; var d1 = branch[1] - branch[0];
                        if (d0.x * d1.x + d0.y * d1.y < 0.1f) continue;
                        // its last tile must head into the sawmill: a straight run ends the same point twice over, so a corner in line is left out
                        for (int i = branch.Count - 2; i > 0; i--) { var u = branch[i] - branch[i - 1]; var v = branch[i + 1] - branch[i]; if (Math.Abs(u.x * v.y - u.y * v.x) < 0.01f) branch.RemoveAt(i); }
                        yield return (at, rot, p, branch);
                        if (tried > 12) break;
                    }
                }
        }
        /// <summary>
        /// The stretch after the last tower has no room (learner's abbey, day 2: three tiles by the fire, towers all round): a sawmill on a belt
        /// that also feeds towers, paused by night and while one of that network's towers is short of a full store (MillWatch), so it still
        /// takes only what the towers left.
        /// </summary>
        readonly HashSet<string> sharedMills = new HashSet<string>();
        /// <summary>
        /// A sawmill's junction shares its wood evenly with the fire, so it ran on a trickle (probe, abbey: 3 camps, the sawmill out of wood
        /// 109 s of a day). Once a plank is in the pile the junction becomes an overflow facing the sawmill: it is fed first, the fire gets the rest.
        /// </summary>
        readonly List<(Vec2 at, int rot, string key)> millJunctions = new List<(Vec2, int, string)>();
        void MillFirst()
        {
            for (int i = millJunctions.Count - 1; i >= 0; i--)
            {
                var (at, rot, key) = millJunctions[i];
                if (!ids.TryGetValue(key, out int id) || !St.Buildings.TryResolve(id, out int s) || St.Buildings.Items[s].Rising || T.FindBuilding("belt_overflow") < 0 || Barred("belt_overflow")) continue;
                var r = sim.Apply(new PlaceBuilding("belt_overflow", at, rot)); keptLines = null;   // a measure may reach this: the lines it read are old now
                if (!r.Ok) { if (!(r.Reason ?? "").StartsWith("not_enough")) { Blocked("need:planks", "the sawmill's overflow: " + r.Reason); millJunctions.RemoveAt(i); } continue; }
                Did("overflow", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the junction at ({at.x:0.#},{at.y:0.#}) feeds the sawmill first");
                millJunctions.RemoveAt(i);
            }
        }
        void MillWatch()
        {
            MillFirst();
            foreach (string key in sharedMills)
            {
                if (!ids.TryGetValue(key, out int id) || !St.Buildings.TryResolve(id, out int s) || St.Buildings.Items[s].Rising || St.Buildings.Items[s].Wrecked) continue;
                var b = St.Buildings.Items[s];
                var line = LinesOf(sim).FirstOrDefault(l => l.Towers.Count > 0 && l.Cells.Any(c => Vec2.Dist(sim.World.Grid.CellCentre(c), b.Pos) <= 9));
                bool want = St.Clock.Phase == Phase.Night || (line != null && line.Towers.Any(t => !Full(t)));
                if (b.Paused != want) { sim.Apply(new SetPaused(id, want)); keptLines = null; }
            }
        }
        /// <summary>A belt or junction other than the one at the branch's own start touches this branch tile.</summary>
        bool BesideBelt(Vec2 c, Vec2 own)
        {
            var w = sim.World; int cell = w.Grid.CellOf(c), o = w.Grid.CellOf(own);
            for (int side = 0; side < 4; side++) { int n = w.Neighbour(cell, side); if (n >= 0 && n != o && (w.BeltOn(n) >= 0 || w.BuildingOn(n) >= 0)) return true; }
            return false;
        }
        /// <summary>The tile a sawmill turned so at p is fed from, the side way in: the middle of its back face, or the tile row just beside it on a face of even tiles.</summary>
        Vec2 MillFeed(Vec2 p, int rot, Vec2 side)
        {
            return EntryTile(T.FindBuilding("sawmill"), rot, p, side);   // FTT-397: its entry port (rules 150)
        }
        /// <summary>A belt or junction other than its own feed tile touches a sawmill turned so here.</summary>
        bool MillTouches(Vec2 p, int rot, Vec2 feed)
        {
            var w = sim.World; int f = w.Grid.CellOf(feed); var h = Half(T.FindBuilding("sawmill"), rot); float rx = h.x + 0.5f, ry = h.y + 0.5f;
            for (float x = -rx; x <= rx + 0.01f; x++)
                for (float y = -ry; y <= ry + 0.01f; y++)
                {
                    int c = w.Grid.CellOf(p + new Vec2(x, y));
                    if (c != f && (w.BeltOn(c) >= 0 || w.BuildingOn(c) >= 0)) return true;
                }
            return false;
        }
        /// <summary>A camp for the base may go up: it delivers to the fire itself, so its belt is a base stretch.</summary>
        bool PlanksCampWanted() => !extras.Any(x => x.key.StartsWith("need:planks") && x.kind == "lumber_camp") && CampRoom() > 0 && SecondsToNight() >= 45 && !Barred("lumber_camp");
        List<Vec2> FireOnly() => new List<Vec2> { St.Hearthfire.Pos };

        /// <summary>need:planks can act now: 1 with a sawmill's place or a base camp's place the pile pays, else 0 and why (once a day, in Skipped).</summary>
        int PlanksRoom()
        {
            MillWatch(); MillCheck();
            int k = T.FindBuilding("sawmill");
            if (k < 0 || Barred("sawmill")) return 0;
            bool second = MillThere();
            if (second && NoSecondMill() is string no) { Blocked("need:planks", "no second sawmill: " + no); return 0; }
            // his "need:income comes first": no sawmill from the opening wood while a first camp of its own is still to come (guard, stage 2: a
            // sawmill at second 5 took 60 wood and stood dry, night 2 lost on 4 of 4)
            if (!OwnCampStands() && SpotsLeft("need:income") > 0) { Blocked("need:planks", "no camp of its own stands yet: the wood goes to one first"); return 0; }
            if (!LinesWithoutMill().Any(WoodFlows)) { Blocked("need:planks", "no wood is left over on a belt to the base (the towers before it take what the camps give)"); return 0; }
            int wood = St.ItemIndex("wood"), pile = St.PileByItem[wood];
            if (MillSpots().Any())
            {
                int price = T.Buildings[k].Cost.Count(wood) + 8;   // its junction and branch
                if (pile >= price) return 1;
                Blocked("need:planks", $"not_enough_wood ({pile} of {price})"); return 0;
            }
            bool camp = !second && PlanksCampWanted() && IncomeSpotsLazy(CampsKnown(), FireOnly()).Any();
            if (!camp && MillSpots(true).Any())
            {
                int price = T.Buildings[k].Cost.Count(wood) + 8;
                if (pile >= price) return 1;
                Blocked("need:planks", $"not_enough_wood ({pile} of {price})"); return 0;
            }
            if (second) { Blocked("need:planks", "no second sawmill: no belt has room for it"); return 0; }
            if (!PlanksCampWanted()) { Blocked("need:planks", "no belt has room for a sawmill, and no base camp can go up (" + (CampRoom() <= 0 ? "camp cap" : SecondsToNight() < 45 ? "too late in the day" : "one was ordered") + ")"); return 0; }
            if (!IncomeSpotsLazy(CampsKnown(), FireOnly()).Any()) { Blocked("need:planks", "no belt stretch to the base past the last tower has room for a sawmill, and no spot for a base camp"); return 0; }
            int cp = T.Buildings[T.FindBuilding("lumber_camp")].Cost.Count(wood);
            if (pile >= cp) return 1;
            Blocked("need:planks", $"not_enough_wood for a base camp ({pile} of {cp})"); return 0;
        }

        /// <summary>
        /// need:planks: a sawmill on a base stretch (MillSpots), fed through a junction, turned so its output faces away; the belts then take its
        /// planks to the base. No stretch with room: a camp for the base first, belted to the fire itself.
        /// </summary>
        void PlanksNeed(string need)
        {
            bool second = MillThere();
            if (second && NoSecondMill() != null) return;
            string why = "no free place beside a belt to the base";
            var own = MillSpots().Take(12).ToList();
            if (own.Count == 0 && !second && PlanksCampWanted() && IncomeSpotsLazy(CampsKnown(), FireOnly()).Any()) { IncomeCamp(need, FireOnly()); return; }
            bool shared = own.Count == 0;
            foreach (var (at, rot, p, branch) in shared ? MillSpots(true).Take(12).ToList() : own)
            {
                var chk = sim.Check(new PlaceBuilding("sawmill", p, rot));
                if (!chk.Ok && chk.Reason != Reasons.WalkToBuild) { if ((chk.Reason ?? "").StartsWith("not_enough")) { Blocked(need, chk.Reason!); return; } why = chk.Reason ?? "refused"; continue; }
                var j = sim.Apply(new PlaceBuilding(CommandLog.Junction, at, 0));
                if (!j.Ok) { why = "junction: " + j.Reason; continue; }
                var r = sim.Apply(new PlaceBuilding("sawmill", p, rot));
                if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                var side = branch[0] - at;
                var pb = branch.Count == 1 ? sim.Apply(new PlaceBeltPiece(branch[0], side.y > 0.5f ? 0 : side.x > 0.5f ? 1 : side.y < -0.5f ? 2 : 3)) : sim.Apply(new PlaceBelt(branch));
                if (!pb.Ok) Blocked(need, "the branch to the sawmill: " + pb.Reason);
                string key = need + "#" + extras.Count;
                extras.Add((key, "sawmill", p)); if (shared) sharedMills.Add(key); else { var fs = branch[0] - at; millJunctions.Add((at, fs.x > 0.5f ? 270 : fs.x < -0.5f ? 90 : fs.y > 0.5f ? 180 : 0, key)); }
                if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a sawmill at ({p.x:0.#},{p.y:0.#}) on the belt {(shared ? "that also feeds towers, paused while they need wood" : "to the base")} (junction at ({at.x:0.#},{at.y:0.#}), branch to ({branch[^1].x:0.#},{branch[^1].y:0.#}))");
                return;
            }
            Blocked(need, why);
        }

        /// <summary>His "a sawmill that stands and gets no wood": seconds each sawmill has stood with no wood in it; said once a day from 30 s on.</summary>
        readonly Dictionary<int, long> millDry = new Dictionary<int, long>();
        float MillCheck()
        {
            int k = T.FindBuilding("sawmill"); float worst = 0;
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s) || St.Buildings.Items[s].Kind != k) continue;
                var b = St.Buildings.Items[s];
                if (b.Wrecked || b.Rising || b.Stall != StallReason.NoInput) { millDry.Remove(b.Id); continue; }
                if (!millDry.TryGetValue(b.Id, out long since)) { millDry[b.Id] = since = sim.TickCount; }
                float sec = (sim.TickCount - since) / (float)SimTime.TicksPerSecond; worst = Math.Max(worst, sec);
                if (sec >= 30) Blocked("need:planks", $"the sawmill at ({b.Pos.x:0.#},{b.Pos.y:0.#}) stands and gets no wood");
            }
            return worst;
        }

        /// <summary>
        /// The concept learner, his ask: by day the hero's own work is the brain's choice too: hero:gather (wood by hand into the pile) or
        /// hero:carry (to the emptiest tower: what he holds, or wood loaded from the pile first). Nothing scored: he waits by the fire.
        /// </summary>
        void HeroDay()
        {
            var h = St.Hero;
            var (tower, _, _) = EmptiestTower();
            bool CanGather() => NearestWoods(h.Pos) != 0;
            bool CanCarry() => tower != 0 && (h.StackCount > 0 || St.PileByItem[St.ItemIndex("wood")] > 0);
            var pick = new[] { "hero:gather", "hero:carry", "hero:heal", "hero:fish" }.Where(n => n == "hero:heal" ? CanHeal() : n == "hero:gather" ? CanGather() : n == "hero:fish" ? CanFish() : CanCarry())
                .Select(n => (n, sc: plan.Scorer!(this, n))).Where(x => x.sc > 0).OrderByDescending(x => x.sc).FirstOrDefault();
            if (pick.n == "hero:heal") { HealMove(); return; }
            if (pick.n == "hero:fish") { HeroFish(); return; }
            if (pick.n == "hero:gather")
            {
                if (h.StackCount >= sim.Content.Hero.StackMax) { if (sim.Apply(new HeroUnload(St.Hearthfire.Id)).Ok) Did("hero:gather", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero unloads {h.StackCount} into the pile"); return; }
                int node = NearestWoods(h.Pos);
                if (node != 0 && sim.Apply(new HeroGather(node)).Ok) Did("hero:gather", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero gathers wood");
            }
            else if (pick.n == "hero:carry")
            {
                if (h.StackCount == 0) { if (sim.Apply(new HeroLoad(St.Hearthfire.Id, "wood")).Ok) Did("hero:carry", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero loads wood from the pile"); return; }
                if (sim.Apply(new HeroUnload(tower)).Ok) Did("hero:carry", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero carries {h.StackCount} to the emptiest tower");
            }
            else if (h.StackCount > 0) sim.Apply(new HeroUnload(St.Hearthfire.Id));   // nothing chosen: what he holds goes into the pile
        }
        /// <summary>The tower of ours holding the fewest shots, its shots and the hero's walk to it in seconds (0, 0, 99 without one).</summary>
        (int id, int shots, float walk) EmptiestTower()
        {
            int best = 0, least = int.MaxValue; Vec2 at = default;
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s) || St.Buildings.Items[s].Wrecked || St.Buildings.Items[s].Rising || !St.IsTower(St.Buildings.Items[s])) continue;
                int shots = St.Buildings.Items[s].Shots?.Sum() ?? 0;
                if (shots < least) { least = shots; best = St.Buildings.Items[s].Id; at = St.Buildings.Items[s].Pos; }
            }
            return best == 0 ? (0, 0, 99) : (best, least, Vec2.Dist(St.Hero.Pos, at) / Math.Max(0.1f, sim.Content.Hero.Speed));
        }

        /// <summary>The map's safe cells for a camp, worked out once: within 45 m of the fire and out of the archers' reach of every road the monsters walk (walls aside).</summary>
        HashSet<(int, int)>? safeGrid;
        HashSet<(int, int)> SafeGrid()
        {
            if (safeGrid != null) return safeGrid;
            safeGrid = new HashSet<(int, int)>();
            var fire = St.Hearthfire.Pos; float reach = SenseRules.ArcherReach(sim);
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            // the roads are not worked out in the first moments of a game: no grid until they are (it would call every spot safe)
            if (road.Count == 0) { var none = safeGrid; safeGrid = null; return none; }
            for (int x = -45; x <= 45; x++)
                for (int y = -45; y <= 45; y++)
                {
                    var p = new Vec2((float)Math.Round(fire.x) + x, (float)Math.Round(fire.y) + y);
                    // 3 m to spare: the road bends around what gets built (test need:income camp-on-the-safe-grid)
                    if (Vec2.Dist(p, fire) <= 45 && SenseRules.CampSafe(p, road, reach + 3)) safeGrid.Add(((int)p.x, (int)p.y));
                }
            return safeGrid;
        }

        /// <summary>
        /// need:income: one more lumber camp on a safe cell of the map's grid with trees of its own in reach (his rule of 4 trees a camp:
        /// at least 2 of its own share, the share counted up to 4), most trees first, then nearest the fire. The belts bring its wood.
        /// </summary>
        void IncomeCamp(string need, List<Vec2>? deliver = null)
        {
            int k = T.FindBuilding("lumber_camp");
            if (k < 0 || Barred("lumber_camp")) { Blocked(need, "lumber camps are not allowed"); return; }
            var spots = IncomeSpots(CampsKnown(), deliver).Take(40);
            string why = $"no safe spot with {SenseRules.TreesPerCamp:0} trees of its own (his minimum)";
            foreach (var (p, share) in spots)
            {
                var r = sim.Apply(new PlaceBuilding("lumber_camp", p, 0));
                if (!r.Ok) { why = r.Reason ?? "refused"; continue; }
                string key = need + "#" + extras.Count;
                extras.Add((key, "lumber_camp", p));
                if (r.Reason != Reasons.WalkToBuild && r.Id != 0) ids[key] = r.Id;
                Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a camp at ({p.x:0},{p.y:0}) with {share:0.#} trees of its own, out of the archers' reach");
                return;
            }
            Blocked(need, why);
        }
    }
}
