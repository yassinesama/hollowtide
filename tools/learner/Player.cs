using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Learner
{
    /// <summary>
    /// Plays one game with a policy, using only a player's commands (build, belt, wall, upgrade, repair, rebuild, grow, the hero's walk,
    /// gather, unload, focus). Nothing is free: every move is paid from the pile, and a move out of the hero's reach is a walk to build.
    /// What it reads is what a player sees: the map's trees and rocks, the roads the monsters walk (drawn on the ground), the pile, the
    /// buildings and their state. Every game second by day it scores each action with the policy and tries the best one above zero.
    /// </summary>
    public sealed class Player
    {
        readonly Sim sim;
        readonly Policy pol;
        readonly Layout L;
        State St => sim.State;
        Tables T => sim.Content.Tables;
        public readonly List<string> Log;
        public readonly Dictionary<string, int> Tried = new Dictionary<string, int>(), Done = new Dictionary<string, int>(), Refused = new Dictionary<string, int>();

        // the map as read once at the start
        bool read;
        Vec2 fire;
        readonly List<Vec2> road = new List<Vec2>();          // a point a metre along every road within 40 m of the fire
        readonly List<float> roadWeight = new List<float>();
        readonly List<List<Vec2>> roads = new List<List<Vec2>>();   // each road from its rift to the fire
        readonly List<Vec2> grid = new List<Vec2>();          // candidate spots
        readonly List<float> gridRoadDist = new List<float>();
        readonly Dictionary<int, List<int>[]> cover = new Dictionary<int, List<int>[]>();   // tower kind: per grid spot, road points in reach
        readonly Dictionary<string, HashSet<(int, int)>> walledBy = new Dictionary<string, HashSet<(int, int)>>();   // per wall or trap kind: (road, distance) done
        HashSet<(int, int)> Walled(string kind) => walledBy.TryGetValue(kind, out var h) ? h : walledBy[kind] = new HashSet<(int, int)>();
        int heroNight = -1;

        public Player(Sim sim, Policy pol, List<string> log = null) { this.sim = sim; this.pol = pol; L = pol.L; Log = log; }

        void Say(string s) => Log?.Add($"day {St.Clock.Day} {St.Clock.Phase} t={St.Clock.Tick / 20}s {s}");

        public readonly System.Diagnostics.Stopwatch Thinking = new System.Diagnostics.Stopwatch();
        public readonly Dictionary<string, double> ThinkMs = new Dictionary<string, double>();

        public void Step()
        {
            if (sim.TickCount % SimTime.TicksPerSecond != 0) return;
            Thinking.Start();
            try { StepInner(); } finally { Thinking.Stop(); }
        }

        void StepInner()
        {
            if (!read) { if (sim.TickCount < 40) return; ReadMap(); }
            var ph = St.Clock.Phase;
            bool fight = ph == Phase.Night || (ph == Phase.Dusk && St.Clock.SecondsLeftInPhase < 12);
            if (fight) { Night(); if (St.BuildQueue.Count < 2) Decide(); return; }   // it may still act at night (repairs, belts), the hero kept at his spot unless a build walks him
            heroNight = -1;
            Hero();
            if (St.BuildQueue.Count >= 2) return;
            Decide();
        }

        // ---------------- reading the map ----------------

        void ReadMap()
        {
            read = true;
            fire = St.Hearthfire.Pos;
            foreach (var r in St.EnemyRoad)
            {
                var pts = new List<Vec2>();
                for (int i = 1; i < r.Points.Count; i++)
                {
                    var a = r.Points[i - 1]; var b = r.Points[i];
                    int n = Math.Max(1, (int)Vec2.Dist(a, b));
                    for (int k = 0; k < n; k++) pts.Add(a + (b - a) * (k / (float)n));
                }
                if (r.Points.Count > 0) pts.Add(r.Points[r.Points.Count - 1]);
                if (pts.Count > 1 && Vec2.DistSq(pts[0], fire) < Vec2.DistSq(pts[pts.Count - 1], fire)) pts.Reverse();   // from the rift toward the fire
                roads.Add(pts);
                foreach (var p in pts)
                {
                    float d = Vec2.Dist(p, fire);
                    if (d > 40) continue;
                    road.Add(p); roadWeight.Add(1f + 2f * (1f - d / 40f));
                }
            }
            for (int x = -36; x <= 36; x += 2)
                for (int y = -36; y <= 36; y += 2)
                {
                    var p = fire + new Vec2(x, y);
                    if (x * x + y * y > 36 * 36) continue;
                    grid.Add(new Vec2((float)Math.Round(p.x), (float)Math.Round(p.y)));
                    gridRoadDist.Add(RoadDist(grid[grid.Count - 1]));
                }
            for (int k = 0; k < T.Buildings.Count; k++)
            {
                if (T.Buildings[k].Role != BuildingRole.Tower) continue;
                float r2 = T.Buildings[k].Range * T.Buildings[k].Range;
                var per = new List<int>[grid.Count];
                for (int g = 0; g < grid.Count; g++)
                {
                    per[g] = new List<int>();
                    for (int i = 0; i < road.Count; i++) if (Vec2.DistSq(grid[g], road[i]) <= r2) per[g].Add(i);
                }
                cover[k] = per;
            }
        }

        float RoadDist(Vec2 p)
        {
            float best = float.MaxValue;
            foreach (var rd in roads) foreach (var q in rd) { float d = Vec2.DistSq(p, q); if (d < best) best = d; }
            return best == float.MaxValue ? 99 : (float)Math.Sqrt(best);
        }

        // ---------------- what it looks at ----------------

        int Pile(string item) => St.Pile.TryGetValue(item, out int v) ? v : 0;

        readonly double[] looks = new double[Layout.Looks.Length];
        int towers, camps, hungry;
        readonly List<int> idleProducers = new List<int>();

        void Look()
        {
            towers = camps = hungry = 0; idleProducers.Clear();
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++)
            {
                if (!bs.IsAlive(s)) continue;
                var b = bs.Items[s];
                if (b.Wrecked) continue;
                var role = T.Buildings[b.Kind].Role;
                if (role == BuildingRole.Tower) { towers++; if (b.InPieceCount == 0 && b.StockTotal < 3) hungry++; }
                if (role == BuildingRole.Extractor) camps++;
                if ((role == BuildingRole.Extractor || role == BuildingRole.Refiner) && b.OutWayCount == 0 && !b.Rising) idleProducers.Add(b.Id);
            }
            looks[0] = 1; looks[1] = St.Clock.Day / 7.0; looks[2] = Pile("wood") / 200.0; looks[3] = Pile("plank") / 50.0; looks[4] = (Pile("stone") + Pile("block")) / 50.0;
            looks[5] = towers / 8.0; looks[6] = camps / 6.0; looks[7] = hungry / 4.0; looks[8] = St.Hearthfire.Level / 3.0;
            looks[9] = St.Clock.Phase == Phase.Day ? St.Clock.SecondsLeftInPhase / 120.0 : 0;
            looks[11] = sim.Embers / 3.0; looks[12] = (Pile("iron") + Pile("copper")) / 20.0;
        }

        static readonly int QualityLook = Array.IndexOf(Layout.Looks, "quality");
        double Score(int action, double quality)
        {
            looks[QualityLook] = quality;
            double s = 0;
            for (int i = 0; i < looks.Length; i++) s += pol.W[L.ActionAt(action, i)] * looks[i];
            return s;
        }

        // ---------------- deciding ----------------

        /// <summary>A way to do an action now: its quality (0 to about 1, how good the best candidate is) and how to try it.</summary>
        struct Option { public int Action; public double Quality; public Func<bool> Try; }

        void Decide()
        {
            Look();
            var opts = new List<(double score, Option o)>();
            for (int a = 0; a < L.Actions.Count; a++)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                var o = OptionFor(a);
                ThinkMs[L.Actions[a]] = ThinkMs.GetValueOrDefault(L.Actions[a]) + (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (o.Try == null) continue;
                double sc = Score(a, o.Quality);
                if (sc > 0) opts.Add((sc, o));
            }
            foreach (var (_, o) in opts.OrderByDescending(x => x.score))
            {
                string name = L.Actions[o.Action];
                Tried[name] = Tried.GetValueOrDefault(name) + 1;
                if (o.Try()) { Done[name] = Done.GetValueOrDefault(name) + 1; return; }
            }
        }

        Option OptionFor(int a)
        {
            string name = L.Actions[a];
            var o = new Option { Action = a };
            if (name.StartsWith("build:"))
            {
                int k = T.FindBuilding(name.Substring(6));
                if (k < 0 || T.Buildings[k].Level > St.Hearthfire.Level) return o;
                var role = T.Buildings[k].Role;
                if (role == BuildingRole.Tower) return TowerOption(o, k);
                if (role == BuildingRole.Extractor) return ExtractorOption(o, k);
                if (role == BuildingRole.Refiner) return RefinerOption(o, k);
                return NearFireOption(o, k);   // 23 Nov: every other kind (store, barracks, merge, unloader, outpost, belt pieces...): a spot near the fire
            }
            if (name.StartsWith("wall:")) return WallOption(o, name.Substring(5));
            if (name.StartsWith("trap:")) return TrapOption(o, name.Substring(5));
            switch (name)
            {
                case "belt_fire": return BeltOption(o, 0);
                case "belt_tower": return BeltOption(o, 1);
                case "belt_maker": return BeltOption(o, 2);
                case "upgrade": return UpgradeOption(o, true);
                case "upgrade_other": return UpgradeOption(o, false);
                case "upgrade_wall": return UpgradeWallOption(o);
                case "research": return ResearchOption(o);
                case "repair": return RepairOption(o);
                case "rebuild": return RebuildOption(o);
                case "grow":
                    o.Quality = 1;
                    o.Try = () => { var r = sim.Apply(new GrowHearthfire()); if (r.Ok) Say($"grows the fire to {St.Hearthfire.Level}"); return r.Ok; };
                    return o;
            }
            return o;
        }

        static Vec2 Snap(Vec2 p, float size) => (int)Math.Round(size) % 2 == 0 ? new Vec2((float)Math.Round(p.x), (float)Math.Round(p.y)) : new Vec2((float)Math.Floor(p.x) + 0.5f, (float)Math.Floor(p.y) + 0.5f);

        /// <summary>Places a building at the first spot of these that the rules take (nearest a free tile around each, as a player shifts it).</summary>
        bool Place(int kind, IEnumerable<Vec2> spots, int tries = 4)
        {
            var k = T.Buildings[kind];
            foreach (var at in spots.Select(sp => Snap(sp, k.Size)).Where(at => !badSpots.Contains((kind, at.x, at.y))).Take(tries))
            {
                var r = sim.Apply(new PlaceBuilding(k.Name, at, 0));
                if (r.Ok) { Say($"builds {k.Name} at ({at.x:0.#},{at.y:0.#}){(r.Reason == Reasons.WalkToBuild ? ", walks there" : "")}"); return true; }
                Refused[r.Reason ?? "?"] = Refused.GetValueOrDefault(r.Reason ?? "?") + 1;
                if (r.Reason != "busy" && r.Reason != null && !r.Reason.StartsWith("too_far")) badSpots.Add((kind, at.x, at.y));   // the rules said no for good: not again
                if (r.Reason != null && r.Reason.StartsWith("not_enough_")) return false;
            }
            return false;
        }

        readonly HashSet<(int, float, float)> badSpots = new HashSet<(int, float, float)>();
        int[] coveredCount;
        void CountCover()
        {
            coveredCount = new int[road.Count];
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++)
            {
                if (!bs.IsAlive(s) || bs.Items[s].Wrecked || !St.IsTower(bs.Items[s])) continue;
                var b = bs.Items[s];
                float r2 = T.Buildings[b.Kind].Range * T.Buildings[b.Kind].Range;
                for (int i = 0; i < road.Count; i++) if (Vec2.DistSq(b.Pos, road[i]) <= r2) coveredCount[i]++;
            }
        }

        Option TowerOption(Option o, int k)
        {
            if (road.Count == 0) return o;
            CountCover();
            var per = cover[k];
            var scored = new List<(double s, int g, double fresh)>();
            for (int g = 0; g < grid.Count; g++)
            {
                if (gridRoadDist[g] < 2.5f || per[g].Count == 0) continue;
                double c = 0, fresh = 0;
                foreach (int i in per[g]) { c += roadWeight[i]; if (coveredCount[i] == 0) fresh += roadWeight[i]; }
                c /= 40; fresh /= 40;
                double nearFire = 1 - Vec2.Dist(grid[g], fire) / 36.0, nearRoad = 1 - Math.Min(gridRoadDist[g], 10) / 10.0;
                double s = pol.W[L.Spot(0)] * c + pol.W[L.Spot(1)] * fresh + pol.W[L.Spot(2)] * nearFire + pol.W[L.Spot(3)] * nearRoad;
                scored.Add((s, g, fresh));
            }
            if (scored.Count == 0) return o;
            scored.Sort((x, y) => y.s.CompareTo(x.s));
            o.Quality = scored[0].fresh;
            o.Try = () => Place(k, scored.Select(x => grid[x.g]));
            return o;
        }

        /// <summary>Nodes this extractor works that no standing extractor of its kind already reaches.</summary>
        Option ExtractorOption(Option o, int k)
        {
            var kind = T.Buildings[k];
            float r = Math.Max(2, kind.WorkRadius), r2 = r * r;
            var mine = new List<Vec2>();
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++) if (bs.IsAlive(s) && bs.Items[s].Kind == k) mine.Add(bs.Items[s].Pos);
            var nodes = new List<Vec2>();
            for (int s = 0; s < St.Nodes.High; s++)
            {
                if (!St.Nodes.IsAlive(s)) continue;
                var n = St.Nodes.Items[s];
                if (n.Kind < 0 || n.Remaining < 1 || !kind.Works(n.Kind) || n.OccupiedBy != 0) continue;
                if (Vec2.DistSq(n.Pos, fire) > 45 * 45) continue;
                if (mine.Any(m => Vec2.DistSq(m, n.Pos) <= r2)) continue;
                nodes.Add(n.Pos);
            }
            if (nodes.Count == 0) return o;
            var scored = new List<(int count, Vec2 at)>();
            foreach (var p in nodes.Where((_, i) => i % Math.Max(1, nodes.Count / 60) == 0))
            {
                int c = nodes.Count(q => Vec2.DistSq(q, p) <= r2 * 0.6f);
                scored.Add((c, p));
            }
            scored.Sort((x, y) => y.count.CompareTo(x.count));
            o.Quality = scored[0].count / 8.0;
            o.Try = () => Place(k, scored.Select(x => x.at), 6);
            return o;
        }

        /// <summary>A maker by the fire, on the side of the producers that have nowhere to send their goods.</summary>
        Option RefinerOption(Option o, int k)
        {
            Look();
            if (idleProducers.Count == 0) return o;
            var at = new List<Vec2>();
            foreach (int id in idleProducers)
            {
                if (!St.Buildings.TryResolve(id, out int s)) continue;
                var p = St.Buildings.Items[s].Pos;
                var dir = p - fire; float d = Vec2.Dist(p, fire);
                if (d < 1) continue;
                for (float f = 6; f <= 12; f += 2) at.Add(fire + dir * (f / d));
            }
            if (at.Count == 0) return o;
            o.Quality = idleProducers.Count / 4.0;
            o.Try = () => Place(k, at.OrderByDescending(RoadDist), 6);
            return o;
        }

        /// <summary>A belt from a camp or maker with nowhere to send its goods to the fire (0), a tower with no belt in (1) or a maker (2), the nearest pair first.</summary>
        Option BeltOption(Option o, int type)
        {
            if (idleProducers.Count == 0) return o;
            var bs = St.Buildings;
            var targets = new List<(int id, int type, Vec2 at)> { (St.Hearthfire.Id, 0, fire) };
            for (int s = 0; s < bs.High; s++)
            {
                if (!bs.IsAlive(s)) continue;
                var b = bs.Items[s];
                if (b.Wrecked || b.InPieceCount > 0) continue;
                var role = T.Buildings[b.Kind].Role;
                if (role == BuildingRole.Tower) targets.Add((b.Id, 1, b.Pos));
                else if (role == BuildingRole.Refiner) targets.Add((b.Id, 2, b.Pos));
            }
            var pairs = new List<(double s, int from, int to)>();
            foreach (int p in idleProducers)
            {
                if (!bs.TryResolve(p, out int ps)) continue;
                var from = bs.Items[ps];
                foreach (var t in targets)
                {
                    if (t.id == p || t.type != type) continue;
                    if (t.type == 2 && T.Buildings[from.Kind].Role != BuildingRole.Extractor) continue;
                    double s = -Vec2.Dist(from.Pos, t.at);
                    pairs.Add((s, p, t.id));
                }
            }
            if (pairs.Count == 0) return o;
            pairs.Sort((x, y) => y.s.CompareTo(x.s));
            o.Quality = type == 1 ? hungry / 4.0 : idleProducers.Count / 4.0;
            o.Try = () =>
            {
                foreach (var (_, a, b) in pairs.Take(4))
                {
                    var r = sim.RouteBelt(a, b);
                    if (!r.Ok && r.Reason == "no_output" && r.FromJunction) r = sim.RouteBelt(r.OutputTo, b);
                    if (!r.Ok) continue;
                    var res = sim.Apply(new PlaceBelt(new List<Vec2>(r.Points)));
                    if (res.Ok) { Say($"belt from {a} to {b}, {r.Points.Count} points"); return true; }
                    if (res.Reason != null && res.Reason.StartsWith("not_enough_")) return false;
                }
                return false;
            };
            return o;
        }

        /// <summary>A wooden wall line square across each road at a distance from the fire, the policy's favourite distances first.</summary>
        Option WallOption(Option o, string kind)
        {
            if (roads.Count == 0) return o;
            int wk = T.Walls.FindIndex(w => w.Name == kind);
            if (wk < 0 || T.Walls[wk].Level > St.Hearthfire.Level) return o;
            var walled = Walled(kind);
            var order = Enumerable.Range(0, Layout.WallAt.Length).OrderByDescending(i => pol.W[L.Wall(i)]).ToList();
            var todo = new List<(int road, int at)>();
            foreach (int i in order) for (int rd = 0; rd < roads.Count; rd++) if (!walled.Contains((rd, i))) todo.Add((rd, i));
            if (todo.Count == 0) return o;
            o.Quality = todo.Count / (double)(roads.Count * Layout.WallAt.Length);
            o.Try = () =>
            {
                foreach (var (rd, i) in todo.Take(3))
                {
                    var pts = roads[rd];
                    int j = pts.FindIndex(p => Vec2.Dist(p, fire) <= Layout.WallAt[i]);
                    if (j < 1) { walled.Add((rd, i)); continue; }
                    var dir = pts[j] - pts[j - 1];
                    bool alongX = Math.Abs(dir.x) > Math.Abs(dir.y);   // the road runs east-west: the wall runs north-south
                    var c = new Vec2((float)Math.Round(pts[j].x), (float)Math.Round(pts[j].y));
                    var a = alongX ? c + new Vec2(0, -4) : c + new Vec2(-4, 0);
                    var b = alongX ? c + new Vec2(0, 4) : c + new Vec2(4, 0);
                    var r = sim.Apply(new PlaceWall(a, b, kind));
                    if (r.Ok) { walled.Add((rd, i)); Say($"{kind} wall across road {rd} at {Layout.WallAt[i]} m"); return true; }
                    Refused[r.Reason ?? "?"] = Refused.GetValueOrDefault(r.Reason ?? "?") + 1;
                    if (r.Reason != null && r.Reason.StartsWith("not_enough_")) return false;
                    walled.Add((rd, i));
                }
                return false;
            };
            return o;
        }

        /// <summary>Towers (or every other building with tiers), nearest the road first.</summary>
        Option UpgradeOption(Option o, bool towersOnly)
        {
            var ids = new List<(float d, int id)>();
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++)
            {
                if (!bs.IsAlive(s) || bs.Items[s].Wrecked || noUpgrade.Contains(bs.Items[s].Id)) continue;
                var kb = T.Buildings[bs.Items[s].Kind];
                if (kb.Tiers == null || kb.Tiers.Length == 0 || St.IsTower(bs.Items[s]) != towersOnly || Layout.Excluded.Contains(kb.Name)) continue;
                ids.Add((RoadDist(bs.Items[s].Pos), bs.Items[s].Id));
            }
            if (ids.Count == 0) return o;
            ids.Sort();
            o.Quality = ids.Count / 8.0;
            o.Try = () =>
            {
                foreach (var (_, id) in ids.Take(3))
                {
                    var r = sim.Apply(new UpgradeBuilding(id));
                    if (r.Ok) { Say($"upgrades {(towersOnly ? "tower" : "building")} {id}"); return true; }
                    Refused[r.Reason ?? "?"] = Refused.GetValueOrDefault(r.Reason ?? "?") + 1;
                    if (ForGood(r.Reason)) noUpgrade.Add(id);   // 23 Nov: only a top tier is for good; "no_stone" or "locked at level 3" used to end a tower's upgrades for the game
                }
                return false;
            };
            return o;
        }
        readonly HashSet<int> noUpgrade = new HashSet<int>();
        static bool ForGood(string why) => why == Reasons.TopTier || why == Reasons.TopLevel || why == "already_stone" || why == Reasons.UnknownKind || why == "no_target";

        /// <summary>A wall line whose kind upgrades (wood to stone), nearest the fire first.</summary>
        Option UpgradeWallOption(Option o)
        {
            var ids = new List<(float d, int id)>();
            var ws = St.Walls;
            for (int s = 0; s < ws.High; s++)
            {
                if (!ws.IsAlive(s) || ws.Items[s].Hp <= 0 || ws.Items[s].Rising || noUpgrade.Contains(ws.Items[s].Id)) continue;
                var k = ws.Items[s].Kind;
                if (k < 0 || k >= T.Walls.Count || T.Walls[k].UpgradeTo < 0) continue;
                ids.Add((Vec2.Dist((ws.Items[s].From + ws.Items[s].To) * 0.5f, fire), ws.Items[s].Id));
            }
            if (ids.Count == 0) return o;
            ids.Sort();
            o.Quality = ids.Count / 16.0;
            o.Try = () =>
            {
                foreach (var (_, id) in ids.Take(4))
                {
                    var r = sim.Apply(new UpgradeBuilding(id));
                    if (r.Ok) { Say($"upgrades wall {id}"); return true; }
                    Refused[r.Reason ?? "?"] = Refused.GetValueOrDefault(r.Reason ?? "?") + 1;
                    if (r.Reason != null && (r.Reason.StartsWith("not_enough_") || r.Reason == "no_stone")) return false;
                    if (ForGood(r.Reason)) noUpgrade.Add(id);
                }
                return false;
            };
            return o;
        }

        /// <summary>An ember on the ember tree: the technologies the rules sell now, the policy's favourite first.</summary>
        Option ResearchOption(Option o)
        {
            if (sim.Embers <= 0) return o;
            var open = new List<int>();
            for (int i = 0; i < L.Techs.Count; i++) if (sim.ResearchWhy(L.Techs[i]) == null) open.Add(i);
            if (open.Count == 0) return o;
            open.Sort((x, y) => pol.W[L.Tech(y)].CompareTo(pol.W[L.Tech(x)]));
            o.Quality = 1;
            o.Try = () =>
            {
                var r = sim.Apply(new Research(L.Techs[open[0]]));
                if (r.Ok) Say($"researches {L.Techs[open[0]]}");
                return r.Ok;
            };
            return o;
        }

        /// <summary>A trap strip across each road, 2 m outside a wall distance (in front of the walls), the policy's favourite distances first.</summary>
        Option TrapOption(Option o, string kind)
        {
            if (roads.Count == 0) return o;
            var tk = T.Traps.FirstOrDefault(x => x.Name == kind);
            if (tk == null || tk.Level > St.Hearthfire.Level) return o;
            int len = tk.MaxTiles <= 0 ? 4 : Math.Min(tk.MaxTiles, 6);
            var done = Walled("trap:" + kind);
            var order = Enumerable.Range(0, Layout.WallAt.Length).OrderByDescending(i => pol.W[L.Wall(i)]).ToList();
            var todo = new List<(int road, int at)>();
            foreach (int i in order) for (int rd = 0; rd < roads.Count; rd++) if (!done.Contains((rd, i))) todo.Add((rd, i));
            if (todo.Count == 0) return o;
            o.Quality = todo.Count / (double)(roads.Count * Layout.WallAt.Length);
            o.Try = () =>
            {
                foreach (var (rd, i) in todo.Take(3))
                {
                    var pts = roads[rd];
                    int j = pts.FindIndex(p => Vec2.Dist(p, fire) <= Layout.WallAt[i] + 2);
                    if (j < 1) { done.Add((rd, i)); continue; }
                    var dir = pts[j] - pts[j - 1];
                    bool alongX = Math.Abs(dir.x) > Math.Abs(dir.y);
                    var c = new Vec2((float)Math.Floor(pts[j].x) + 0.5f, (float)Math.Floor(pts[j].y) + 0.5f);
                    float h = (len - 1) / 2f;
                    var a = alongX ? c + new Vec2(0, -h) : c + new Vec2(-h, 0);
                    var b = alongX ? c + new Vec2(0, len - 1 - h) : c + new Vec2(len - 1 - h, 0);
                    var r = sim.Apply(new PlaceTrap(kind, a, b));
                    if (r.Ok) { done.Add((rd, i)); Say($"{kind} across road {rd} at {Layout.WallAt[i] + 2} m"); return true; }
                    Refused[r.Reason ?? "?"] = Refused.GetValueOrDefault(r.Reason ?? "?") + 1;
                    if (r.Reason != null && (r.Reason.StartsWith("not_enough_") || r.Reason == "busy" || r.Reason.StartsWith("too_far"))) return false;
                    done.Add((rd, i));
                }
                return false;
            };
            return o;
        }

        /// <summary>Any other kind: a spot 5 to 14 m from the fire, away from the roads; quality falls with each one of its kind standing.</summary>
        Option NearFireOption(Option o, int k)
        {
            int have = 0;
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++) if (bs.IsAlive(s) && bs.Items[s].Kind == k) have++;
            if (T.Buildings[k].MaxPerMap > 0 && have >= T.Buildings[k].MaxPerMap) return o;
            var spots = new List<(float d, Vec2 at)>();
            for (int g = 0; g < grid.Count; g++)
            {
                float d = Vec2.Dist(grid[g], fire);
                if (d < 5 || d > 14 || gridRoadDist[g] < 4) continue;
                spots.Add((-gridRoadDist[g] + d * 0.3f, grid[g]));
            }
            if (spots.Count == 0) return o;
            spots.Sort((x, y) => x.d.CompareTo(y.d));
            o.Quality = 1.0 / (1 + have);
            o.Try = () => Place(k, spots.Select(x => x.at), 6);
            return o;
        }

        Option RepairOption(Option o)
        {
            var hurt = new List<(float share, int id, bool wall)>();
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++)
                if (bs.IsAlive(s) && !bs.Items[s].Wrecked && bs.Items[s].MaxHp > 0 && bs.Items[s].Hp < 0.6f * bs.Items[s].MaxHp) hurt.Add((bs.Items[s].Hp / bs.Items[s].MaxHp, bs.Items[s].Id, false));
            var ws = St.Walls;
            for (int s = 0; s < ws.High; s++)
                if (ws.IsAlive(s) && ws.Items[s].MaxHp > 0 && ws.Items[s].Hp > 0 && ws.Items[s].Hp < 0.6f * ws.Items[s].MaxHp) hurt.Add((ws.Items[s].Hp / ws.Items[s].MaxHp, ws.Items[s].Id, true));
            if (hurt.Count == 0) return o;
            hurt.Sort();
            o.Quality = hurt.Count / 4.0;
            o.Try = () =>
            {
                foreach (var (_, id, wall) in hurt.Take(3))
                {
                    var r = wall ? sim.Apply(new RepairWall(id)) : sim.Apply(new RepairBuilding(id));
                    if (r.Ok) { Say($"repairs {(wall ? "wall" : "building")} {id}"); return true; }
                }
                return false;
            };
            return o;
        }

        Option RebuildOption(Option o)
        {
            var wrecks = new List<int>();
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++) if (bs.IsAlive(s) && bs.Items[s].Wrecked) wrecks.Add(bs.Items[s].Id);
            if (wrecks.Count == 0) return o;
            o.Quality = wrecks.Count / 2.0;
            o.Try = () =>
            {
                foreach (int id in wrecks.Take(3))
                {
                    var r = sim.Apply(new Rebuild(id));
                    if (r.Ok) { Say($"rebuilds {id}"); return true; }
                }
                return false;
            };
            return o;
        }

        // ---------------- the hero ----------------

        void Hero()
        {
            var h = St.Hero;
            if (h.Hp <= 0 || St.BuildQueue.Count > 0) return;
            if (h.State == HeroState.Gathering || h.State == HeroState.Unloading || h.State == HeroState.Loading || h.State == HeroState.Walking) return;
            if (h.StackCount > 0 && pol.W[L.HeroFeed] > 0 && HungriestTower() is int t && t != 0 && sim.Apply(new HeroUnload(t)).Ok) return;   // the learned habit: carry wood to a tower low on shots
            if (h.StackCount > 0 && sim.Apply(new HeroUnload(St.Hearthfire.Id)).Ok) return;
            int best = 0; float bd = float.MaxValue;
            for (int s = 0; s < St.Nodes.High; s++)
            {
                if (!St.Nodes.IsAlive(s)) continue;
                var n = St.Nodes.Items[s];
                if (n.Kind < 0 || n.Remaining < 1 || St.NodeKindName(n.Kind) != "woods") continue;
                float d = Vec2.DistSq(n.Pos, h.Pos);
                if (d < bd) { bd = d; best = n.Id; }
            }
            if (best != 0) sim.Apply(new HeroGather(best));
        }

        /// <summary>The standing tower with the fewest shots in store under 20, 0 when none.</summary>
        int HungriestTower()
        {
            int best = 0, low = 20;
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++)
            {
                if (!bs.IsAlive(s) || bs.Items[s].Wrecked || bs.Items[s].Rising || !St.IsTower(bs.Items[s])) continue;
                if (bs.Items[s].StockTotal < low) { low = bs.Items[s].StockTotal; best = bs.Items[s].Id; }
            }
            return best;
        }

        static double Sigmoid(double x) => 1 / (1 + Math.Exp(-x));

        /// <summary>At dusk's end: towers and the hero get the policy's focus, and the hero walks to the policy's spot toward the road.</summary>
        void Night()
        {
            if (heroNight == St.Clock.Day) return;
            heroNight = St.Clock.Day;
            int tf = Enumerable.Range(0, Layout.Focus.Length).OrderByDescending(i => pol.W[L.TowerFocus(i)]).First();
            int hf = Enumerable.Range(0, Layout.Focus.Length).OrderByDescending(i => pol.W[L.HeroFocus(i)]).First();
            var towerIds = new List<int>();
            var bs = St.Buildings;
            for (int s = 0; s < bs.High; s++) if (bs.IsAlive(s) && !bs.Items[s].Wrecked && St.IsTower(bs.Items[s])) towerIds.Add(bs.Items[s].Id);
            if (towerIds.Count > 0 && Layout.Focus[tf] != "") sim.Apply(new SetFocus(towerIds, Layout.Focus[tf]));
            if (Layout.Focus[hf] != "") sim.Apply(new SetFocus(new List<int> { St.Hero.Id }, Layout.Focus[hf]));
            if (St.Hero.Hp <= 0 || roads.Count == 0) return;
            float outM = (float)(20 * Sigmoid(pol.W[L.HeroOut])), side = (float)(10 * Math.Tanh(pol.W[L.HeroSide]));
            var rd = roads.OrderBy(r => r.Count == 0 ? 1e9 : Vec2.DistSq(r[r.Count - 1], fire)).First();
            int j = rd.FindIndex(p => Vec2.Dist(p, fire) <= outM);
            var at = j >= 0 ? rd[j] : fire;
            var dir = j >= 1 ? rd[j] - rd[j - 1] : new Vec2(0, 1);
            float len = Math.Max(0.01f, (float)Math.Sqrt(dir.x * dir.x + dir.y * dir.y));
            var perp = new Vec2(-dir.y / len, dir.x / len);
            var spot = at + perp * side;
            if (!sim.Apply(new HeroMove(spot)).Ok) sim.Apply(new HeroMove(fire + perp * side));
            for (int s = 0; s < bs.High; s++)   // 23 Nov: soldiers from any barracks gather where the hero stands
                if (bs.IsAlive(s) && !bs.Items[s].Wrecked && T.Buildings[bs.Items[s].Kind].Role == BuildingRole.Barracks) sim.Apply(new SetRally(bs.Items[s].Id, spot));
        }
    }
}
