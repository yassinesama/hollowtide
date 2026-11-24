#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The fight part of the needs (feed-the-towers-fight): the towers' kind and its ask, the walls, how many of each can still act.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>
        /// Concept "counter" as the towers' kind (his "the concept of counter should kind of tell what towers should be on that lane"): a
        /// ballista while a tank comes by the next night and fewer than two stand; a volley tower on a night of runners with none standing;
        /// else an arrow tower. Without counter: the arrow tower. An excluded kind falls back to the arrow tower.
        /// </summary>
        string CounterKind()
        {
            int night = Math.Max(1, St.Clock.Day);
            string kind = "arrow_tower";
            if (!off.Contains("counter"))
            {
                if (SenseRules.TankBy(sim, night + 1) && Standing("ballista_mast") < 2) kind = "ballista_mast";
                else if (SenseRules.RunnerNight(sim, night) && Standing("volley_tower") == 0) kind = "volley_tower";
            }
            if (!Barred(kind) && T.FindBuilding(kind) >= 0) return kind;
            // his stage 1 allows the arrow tower only: the first tower kind allowed, the arrow tower first
            if (!Barred("arrow_tower")) return "arrow_tower";
            return Enumerable.Range(0, T.Buildings.Count).Where(k => T.Buildings[k].Role == BuildingRole.Tower && !T.Buildings[k].Retired && !Barred(T.Buildings[k].Name)).Select(k => T.Buildings[k].Name).FirstOrDefault() ?? "";
        }


        void TowersNeed(string need)
        {
            // his coverage: the kind of damage with the largest gap tonight (else tomorrow's), and the towers the stage allows that deal it, the
            // best per wood first; with no gap, counter's kind as before
            var kinds = new List<int>(); string forGap = "covered, the brain asked anyway: counter's pick";
            if (GapToClose() is var (dk, gap, best)) { kinds = best; forGap = $"best for the {dk} gap of {gap:0} damage a second"; }
            if (kinds.Count == 0)
            {
                string pick = CounterKind();
                if (pick == "") { Blocked(need, "no tower kind allowed"); return; }
                kinds.Add(T.FindBuilding(pick));
                if (pick != "arrow_tower" && !Barred("arrow_tower")) kinds.Add(T.FindBuilding("arrow_tower"));
            }
            int acted = Log.Count; refusedForPlace = true;
            // the best cannot go up now (its price, its line): the next best rather than nothing, and it says so (test need:damage fallback-says-what-it-lacks)
            foreach (int k in kinds)
            {
                int before = Log.Count;
                lineSaidNoPlace = false;
                BuildOnLine(need, k, RoadNear(45));
                refusedForPlace &= lineSaidNoPlace;
                if (Log.Skip(before).Any(l => l.StartsWith("[" + need + "]")))
                {
                    if (k != kinds[0]) SayFallback(need, kinds[0], k, forGap);
                    return;
                }
            }
            // no kind found a place beside any line: its spots read 0 until a line, a wall or a tower changes (his "it should say no")
            noPlaceAt = refusedForPlace && Log.Count == acted ? LineShape() : -1;
        }
        bool refusedForPlace, lineSaidNoPlace; long noPlaceAt = -1;
        /// <summary>What a tower's place depends on: the lines' tiles and junctions, the buildings and the wall pieces standing.</summary>
        long LineShape() => LinesOf(sim).Sum(l => 1000L * l.Cells.Count + 17 * l.Junctions.Count) * 100000L + CountBuildings(_ => true) * 1000L + SenseRules.WallsStanding(sim).Count;
        /// <summary>The tower need built (or lengthened a line for) another kind than the gap's best: which, and what the best lacked.</summary>
        void SayFallback(string need, int best, int built, string forGap)
        {
            var missing = TowerPriceItems(T).Select(i => (i, n: LacksOf(best, 1, i))).Where(x => x.n > 0).Select(x => $"{x.n:0} {T.Items[x.i]}").ToList();
            string why = missing.Count > 0 ? "lacks " + string.Join(", ", missing) : "no place or line for it";
            string line = $"{Words(T.Buildings[best].Name)} ({forGap}) not built: {why}; {Words(T.Buildings[built].Name)} instead";
            // not tagged as an act: it would count as one
            Log.Add($"fallback of {need}: day {St.Clock.Day} t={St.Clock.Tick / 20}s {line}");
            Blocked(need, line);
        }

        /// <summary>
        /// need:walls (his "you have to have towers shooting otherwise the wall only slow"): on the open road (up to the first wall), 6 to 40 m
        /// from the fire, the point the most of our towers reach, at least one, not within 6 m of a wall already standing; a wall 8 m across
        /// the road there (square to its way), the material by his rule: reinforced when the pile pays it, else stone from the day before the
        /// first burners, else wood. Its middle piece becomes a gate when planks allow (the hero's way through).
        /// </summary>
        static readonly string[] WallKinds = { "palisade", "stone", "reinforced" };
        void WallNeed(string need)
        {
            var w = sim.World; var fire = St.Hearthfire.Pos;
            if (WallKinds.All(Barred)) { Blocked(need, "this stage allows no wall kind (" + string.Join(", ", WallKinds) + ")"); return; }
            var walls = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            // a wall breaker comes by tomorrow and nothing stands behind the first line: the road behind it first (one break opens a single line)
            var behind = SecondLineRoad(); bool second = behind.Count > 2;
            var road = second ? behind : SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), Live);
            var towers = new List<(Vec2 at, float reach)>();
            for (int s = 0; s < w.Buildings.High; s++)
                if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked && !w.Buildings.items[s].Rising && St.IsTower(w.Buildings.items[s]))
                    towers.Add((w.Buildings.items[s].Pos, w.TowerReach(w.Buildings.items[s])));
            if (towers.Count == 0) { Blocked(need, "no tower stands to shoot at what a wall would hold"); return; }
            // a spot counts the towers that reach the whole wall (both its ends), so what it holds is shot all along it (test need:walls inside-the-towers-reach)
            (Vec2 a, Vec2 b, Vec2 c) Across(int i)
            {
                var dir = road[i + 1] - road[i - 1]; bool alongX = Math.Abs(dir.x) > Math.Abs(dir.y);
                var c = new Vec2((float)Math.Round(road[i].x), (float)Math.Round(road[i].y));
                return alongX ? (c + new Vec2(0, -4), c + new Vec2(0, 4), c) : (c + new Vec2(-4, 0), c + new Vec2(4, 0), c);
            }
            var spots = new List<(int i, int n, float near)>();
            for (int i = 1; i < road.Count - 1; i++)
            {
                var q = road[i]; float d = Vec2.Dist(q, fire);
                if (d < 6 || d > 40 || walls.Any(m => Vec2.Dist(m, q) < 6)) continue;
                var (a, b, _) = Across(i);
                var reaching = towers.Where(t => Vec2.Dist(t.at, a) <= t.reach && Vec2.Dist(t.at, b) <= t.reach).ToList();
                if (reaching.Count > 0) spots.Add((i, reaching.Count, reaching.Min(t => Vec2.Dist(t.at, q))));
            }
            if (second && spots.Count == 0) Blocked(need, "no tower reaches the road behind the first line");
            if (spots.Count == 0) { Blocked(need, "no point of the open road inside a tower's reach"); return; }
            if (burnNight == 0) burnNight = SenseRules.BurnNight(sim);
            foreach (var (i, n, _) in spots.OrderByDescending(x => x.n).ThenByDescending(x => Vec2.Dist(road[x.i], fire)).Take(20))
            {
                var (a, b, c) = Across(i);
                foreach (var kind in new[] { "reinforced", St.Clock.Day >= burnNight - 1 ? "stone" : null, "palisade" })
                {
                    if (kind == null || Barred(kind) || sim.Check(new PlaceWall(a, b, kind)) is var chk && !chk.Ok && chk.Reason != Reasons.WalkToBuild) continue;
                    if (!sim.Apply(new PlaceWall(a, b, kind)).Ok) continue;
                    pendingGates.Add(c);
                    Did(need, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a {kind} wall across the road at ({c.x:0},{c.y:0}){(second ? " behind the first line (a wall breaker comes)" : "")}, {n} towers reach it");
                    return;
                }
            }
            Blocked(need, "no wall fits across the road where the towers reach");
        }
        /// <summary>
        /// The road behind the first wall line of the live rifts' ways, from where they are held to the fire, when a wall breaker comes tonight or
        /// tomorrow (its row: a breaker, a blast on walls, a charge, more damage to walls) and no wall stands on it yet. Empty: nothing to add.
        /// </summary>
        List<Vec2> SecondLineRoad()
        {
            var none = new List<Vec2>(); int day = Math.Max(1, St.Clock.Day);
            bool Breaks(EnemyKind e) => e.Breaker || e.BlastWallDamage > 0 || e.ChargeDamage > 0 || e.WallDamageScale > 1.01f;
            bool comes = false;
            foreach (int n in new[] { day, day + 1 }) { sim.ComingWave(n, out int boss); comes |= boss >= 0 && Breaks(T.Enemies[boss]) || WaveRows(sim, n).Any(r => Breaks(T.Enemies[r.Enemy])); }
            if (!comes) return none;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            foreach (var way in Ways().Where(x => x.Hold.Count > 0))
            {
                var all = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live); var hold = way.Hold[way.Hold.Count - 1];
                int first = all.FindIndex(q => Vec2.DistSq(q, hold) < 2.25f);
                if (first < 0) continue;
                // the innermost wall on the way is the first one: nothing else between it and the fire
                var rest = all.Skip(first + 1).SkipWhile(q => mids.Any(m => Vec2.DistSq(m, q) < 9)).TakeWhile(q => Vec2.Dist(q, St.Hearthfire.Pos) >= 4).ToList();
                if (rest.Count > 2 && !rest.Any(q => mids.Any(m => Vec2.DistSq(m, q) < 2.25f))) return rest;
            }
            return none;
        }

        /// <summary>For a test: a building counted as one the bot ordered.</summary>
        public void OwnForTest(string key, string kind, Vec2 at, int id) { extras.Add((key, kind, at)); ids[key] = id; }
        readonly Dictionary<int, (int night, float dealt)> putBackAt = new Dictionary<int, (int, float)>();
        float DealtTonight(int id) => tonight != null && tonight.Towers.TryGetValue(id, out var t) ? t.Dealt : 0;
        /// <summary>
        /// Design, 24 Nov (a pile of 2,000 wood went in one night into towers put back as they fell): a tower that dealt nothing in its last life, since it
        /// was put back or since nightfall, is not put back again that night. By day as before.
        /// </summary>
        bool PaidItsLife(int id)
        {
            if (St.Clock.Phase != Phase.Night || tonight == null || !St.Buildings.TryResolve(id, out int s) || !St.IsTower(St.Buildings.Items[s])) return true;
            if (!tonight.Towers.Values.Any(t => t.Dealt > 0)) return true;   // nothing dealt by any tower yet
            float start = putBackAt.TryGetValue(id, out var r) && r.night == tonight.Night ? r.dealt : 0;
            return DealtTonight(id) > start;
        }
        void LivesAgain(int id) { if (tonight != null) putBackAt[id] = (tonight.Night, DealtTonight(id)); }

        /// <summary>The wall pieces standing under the share of their life the repair mends.</summary>
        int HurtWalls()
        {
            int n = 0; var w = sim.World;
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s) && w.Walls.items[s].MaxHp > 0 && w.Walls.items[s].Hp < SenseRules.RepairBelow * w.Walls.items[s].MaxHp) n++;
            return n;
        }

        /// <summary>Towers the lines can still take: each line's flow to spare over what one tower of the kind counter gives uses.</summary>
        int TowerRoom()
        {
            if (noPlaceAt >= 0 && noPlaceAt == LineShape()) return 0;   // nothing has changed since every kind was refused for want of a place
            string kind = CounterKind();
            int k = T.FindBuilding(kind == "" ? "arrow_tower" : kind);
            if (k < 0) return 0;
            float use = Math.Max(0.1f, UsesPerMinute(T, T.Buildings[k]));
            int n = LinesOf(sim).Where(l => Feeds(l)).Sum(l => (int)Math.Floor(Math.Max(0, SpareFor(l, T.Buildings[k])) / use));
            // a line full by that count still takes a thrifty kind the pile pays (PlanBot.Flow.cs): the gap's answer, when it is one
            return n > 0 ? n : GapToClose() is var (_, _, best) && best.Any(b => LinesOf(sim).Any(l => Thrifty(l, b) && RoomFor(l, b))) ? 1 : 0;
        }
        /// <summary>Places a wall may still go: open road points inside a tower's reach, one per 6 m of road.</summary>
        int WallRoom()
        {
            if (WallKinds.All(Barred)) return 0;   // the stage allows no wall kind (test need:walls stage-without-walls-says-so)
            var road = SenseRules.OpenRoad(sim, SenseRules.WallsStanding(sim), Live); var fire = St.Hearthfire.Pos;
            var towers = new List<(Vec2 at, float r)>();
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && St.IsTower(St.Buildings.Items[s])) towers.Add((St.Buildings.Items[s].Pos, sim.World.TowerReach(St.Buildings.Items[s])));
            return (SecondLineRoad().Count(q => Vec2.Dist(q, fire) >= 6 && towers.Any(t => Vec2.Dist(t.at, q) <= t.r)) > 0 ? 1 : 0) + road.Count(q => Vec2.Dist(q, fire) >= 6 && Vec2.Dist(q, fire) <= 40 && towers.Any(t => Vec2.Dist(t.at, q) <= t.r)) / 6;
        }

        /// <summary>
        /// The wall ruins that can be put back now, the map's own walls too (the rules keep a ruin for every piece that fell): the pile pays it and
        /// nothing stands on its edge. One he must walk to counts. Gates first, then the ones on the monsters' road, then the nearest to the fire.
        /// </summary>
        List<(WallRuin ruin, bool far)> WallRuinsPayable()
        {
            var list = new List<(WallRuin, bool)>();
            foreach (var r in sim.World.Ruins)
            {
                var chk = sim.Check(new RestoreWall(r.Id));
                if (chk.Ok) list.Add((r, false));
                else if ((chk.Reason ?? "").StartsWith("too_far") && sim.World.MissingReason(sim.World.RuinCost(r.Kind)) == null) list.Add((r, true));
            }
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            Vec2 Mid(WallRuin r) => (r.From + r.To) * 0.5f;
            return list.OrderByDescending(x => T.Walls[x.Item1.Kind].BeltsCross).ThenBy(x => road.Count == 0 ? 0 : road.Min(q => Vec2.Dist(q, Mid(x.Item1)))).ThenBy(x => Vec2.Dist(Mid(x.Item1), fire)).ToList();
        }

        /// <summary>
        /// need:rebuild, the wall part (his "wall pieces lost are never put back", the map's too): by day and dusk every ruin the pile pays goes up
        /// again in that order; for the first one out of the build circle the hero walks over (repairWalk). Says why when the pile lacks.
        /// </summary>
        void RestoreWalls()
        {
            if (!Knows("rebuild") || St.Clock.Phase == Phase.Night) return;
            if (sim.World.Ruins.Count == 0) return;
            var todo = WallRuinsPayable();
            if (todo.Count == 0) { var first = sim.World.Ruins[0]; Blocked("need:rebuild", $"{sim.World.Ruins.Count} wall pieces lost, none can go up: {sim.Check(new RestoreWall(first.Id)).Reason}"); return; }
            foreach (var (ruin, _) in todo)
            {
                var mid = (ruin.From + ruin.To) * 0.5f;
                var r = sim.Apply(new RestoreWall(ruin.Id));
                if (r.Ok) Did("need:rebuild", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s a fallen {Words(T.Walls[ruin.Kind].Name)} put back at ({mid.x:0.#},{mid.y:0.#})");
                else if ((r.Reason ?? "").StartsWith("too_far")) { repairWalk = mid; return; }
                else if ((r.Reason ?? "").StartsWith("not_enough")) return;
            }
        }
    }
}
