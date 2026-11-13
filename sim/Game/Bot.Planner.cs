using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 13 Nov evening: the planner bot (DESIGN.md, "the bot that plays like Yassine must plan"). Step 1, the traffic map: the coming night is
    /// played on a copy of the game, with the fire kept alight and nothing new built, and every second each enemy adds one to the tile it
    /// stands on. Towers go where the most of those enemy-seconds fall inside their range (high ground counted higher, each tile's worth shared
    /// by the towers already covering it); a lane wall goes across the road where the traffic passes through the narrowest gap.
    /// </summary>
    public sealed partial class Bot
    {
        /// <summary>Enemy-seconds per tile for the coming night, or null before it is played; the day it was played for.</summary>
        float[] traffic;
        int trafficDay = -1;
        /// <summary>The tiles with any traffic, for the scoring loops.</summary>
        readonly List<int> trafficCells = new List<int>();
        /// <summary>Towers placed from the traffic map (spot, range), so each new one covers what the others do not.</summary>
        readonly List<(Vec2 at, float range)> plannedTowers = new List<(Vec2, float)>();
        /// <summary>Computer time spent playing copies, in milliseconds (reported per game).</summary>
        public long PlannerMilliseconds;
        /// <summary>Copies played (reported per game).</summary>
        public int PlannerCopies;

        /// <summary>Yassine's order of thought: the walls are chosen first; the towers are scored on a second night played with them in place.</summary>
        readonly List<(Vec2 a, Vec2 b)> plannedWalls = new List<(Vec2, Vec2)>();
        /// <summary>Enemy-seconds per tile (time, the wait at the walls included) on the night played with the planned walls standing.</summary>
        float[] dwell;
        int dwellDay = -1, dwellWalls = -1;
        readonly List<int> dwellCells = new List<int>();

        /// <summary>A copy of the game with the fire kept alight and the hero unhurt, or null.</summary>
        Sim PlayCopy()
        {
            Sim copy;
            try { copy = sim.Copy(); }
            catch (SnapshotRefused e) { Log.Add($"planner: no copy of the game ({e.Message})"); return null; }
            copy.Apply(new DebugFireImmortal(true));
            copy.Apply(new DebugHeroGodMode(true));
            return copy;
        }

        /// <summary>
        /// Plays the coming night on a copy with the planned walls built, counting each enemy's seconds on each tile (2 m from the fire and in
        /// left out: the fire cannot go out in the copy, so the siege there would outweigh everything).
        /// </summary>
        bool EnsureDwell()
        {
            var st = sim.State;
            if (dwell != null && dwellDay == st.Clock.Day && dwellWalls == plannedWalls.Count) return true;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var copy = PlayCopy();
            if (copy == null) return false;
            copy.Apply(new DebugGive("wood", 2000));
            int built = 0;
            foreach (var (a, b) in plannedWalls) if (copy.Apply(new PlaceWall(a, b, "palisade")).Ok) built++;
            var grid = copy.World.Grid;
            var fire = copy.State.Hearthfire.Pos;
            var count = new float[grid.CellCount];
            int limit = copy.TickCount + 2 * 20 * 60 * 20;
            bool sawNight = false;
            while (copy.TickCount < limit && copy.Outcome == Outcome.Running)
            {
                copy.Tick();
                var cs = copy.State;
                if (cs.Clock.Phase != Phase.Day) sawNight = true;
                else if (sawNight) break;
                if (copy.TickCount % SimTime.TicksPerSecond != 0) continue;
                for (int s = 0; s < cs.Enemies.High; s++)
                {
                    if (!cs.Enemies.IsAlive(s)) continue;
                    var p = new Vec2(cs.Enemies.X[s], cs.Enemies.Y[s]);
                    if (Vec2.Dist(p, fire) < 4f) continue;
                    int c = grid.CellOf(p);
                    if (c >= 0) count[c] += 1f;
                }
            }
            dwell = count; dwellDay = st.Clock.Day; dwellWalls = plannedWalls.Count;
            dwellCells.Clear();
            float total = 0;
            for (int c = 0; c < count.Length; c++) if (count[c] > 0) { dwellCells.Add(c); total += count[c]; }
            PlannerCopies++;
            PlannerMilliseconds += watch.ElapsedMilliseconds;
            Log.Add($"planner: night {st.Clock.Day} played with {built} of {plannedWalls.Count} walls in {watch.ElapsedMilliseconds} ms: {total:0} enemy-seconds on {dwellCells.Count} tiles");
            return true;
        }

        /// <summary>The cells under every reserved footprint (its margin left out), for the router to go round while a way round exists.</summary>
        HashSet<int> ReservedCells()
        {
            var grid = sim.World.Grid;
            var cells = new HashSet<int>();
            foreach (var (c, rh) in reserved)
            {
                float h = rh - 1f;
                if (h <= 0f) continue;
                for (float y = (float)Math.Floor(c.y - h) + 0.5f; y < c.y + h; y += 1f)
                    for (float x = (float)Math.Floor(c.x - h) + 0.5f; x < c.x + h; x += 1f)
                        if (Math.Abs(x - c.x) < h && Math.Abs(y - c.y) < h)
                        {
                            int cell = grid.CellOf(new Vec2(x, y));
                            if (cell >= 0) cells.Add(cell);
                        }
            }
            return cells;
        }

        /// <summary>Repairs made from the game's idle reasons (reported per game), and when the helper looks next.</summary>
        public int PlannerRepairs;
        int repairCooldown;
        readonly Dictionary<int, int> idleLooks = new Dictionary<int, int>();

        /// <summary>The plan still has a belt to lay from or to this building.</summary>
        bool PendingRouteEnd(int id)
        {
            foreach (var g in groups)
                foreach (var step in g.Steps)
                    if (step.Routed && !step.Done && !step.Abandoned && (StepId(step.RouteFrom) == id || StepId(step.RouteTo) == id)) return true;
            return false;
        }

        /// <summary>
        /// Yassine: "no idle workers, because it means something is wrong and blocking". Every 5 seconds by day the planner reads the game's own
        /// idle reason on each producer and clears the first one it can: a camp or maker whose output has nowhere to go (OutputFull, no way out)
        /// gets a belt into the fire; a maker with nothing coming in (NoInput) gets a belt from the nearest camp or maker whose output goes
        /// nowhere. One repair a look, routed round the plan's reserved spots.
        /// </summary>
        void RepairStep()
        {
            var st = sim.State;
            if (st.Clock.Phase != Phase.Day || --repairCooldown > 0) return;
            repairCooldown = 5;
            var w = sim.World;
            var t = sim.Content.Tables;
            int core = st.Hearthfire.Id;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.Items[s];
                if (b.Wrecked || w.OnSite(b.Id)) continue;
                var role = t.Buildings[b.Kind].Role;
                if (role != BuildingRole.Extractor && role != BuildingRole.Refiner) continue;
                // Only an alarm that lasts: idle at 6 looks in a row (30 s), and not a building the plan still has a belt to lay for (a new camp
                // waits for its sawmill; belting it into the fire first stole the sawmill's wood: 0 planks on day 1).
                bool broken = (b.Idle == IdleReason.OutputFull && b.OutWayCount == 0) || (b.Idle == IdleReason.NoInput && role == BuildingRole.Refiner);
                if (!broken) { idleLooks.Remove(b.Id); continue; }
                idleLooks[b.Id] = idleLooks.TryGetValue(b.Id, out int looks) ? looks + 1 : 1;
                if (idleLooks[b.Id] < 6 || PendingRouteEnd(b.Id)) continue;
                int from = 0, to = 0;
                if (b.Idle == IdleReason.OutputFull && b.OutWayCount == 0) { from = b.Id; to = core; }
                else if (b.Idle == IdleReason.NoInput && role == BuildingRole.Refiner)
                {
                    float bd = float.MaxValue;
                    for (int s2 = 0; s2 < w.Buildings.High; s2++)
                    {
                        if (s2 == s || !w.Buildings.IsAlive(s2)) continue;
                        var o = w.Buildings.Items[s2];
                        var orole = t.Buildings[o.Kind].Role;
                        if (o.Wrecked || o.OutWayCount > 0 || (orole != BuildingRole.Extractor && orole != BuildingRole.Refiner)) continue;
                        float d = Vec2.DistSq(o.Pos, b.Pos);
                        if (d < bd && d < 30f * 30f) { bd = d; from = o.Id; }
                    }
                    to = b.Id;
                }
                if (from == 0) continue;
                var r = sim.RouteBelt(from, to, ReservedCells());
                if (!r.Ok) continue;
                var laid = sim.Apply(new PlaceBelt(new List<Vec2>(r.Points)));
                if (!laid.Ok) continue;
                PlannerRepairs++;
                Log.Add($"t={st.Clock.Tick / 20,4}s planner: the {t.Buildings[b.Kind].Name} at {b.Pos} was idle ({b.Idle}): belt laid from {from} to {to}");
                return;
            }
        }

        /// <summary>Yassine: at most 8 lumber camps and 4 sawmills, more than enough planks; past that, wood and planks go to defence.</summary>
        bool OverEconomyCap(string kind)
        {
            int cap = kind == "lumber_camp" ? 8 : kind == "sawmill" ? 4 : 0;
            if (cap == 0) return false;
            var w = sim.World;
            int k = sim.Content.Tables.FindBuilding(kind), n = 0;
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && w.Buildings.Items[s].Kind == k) n++;
            return n >= cap;
        }

        /// <summary>A standing extractor (a lumber camp, a mine) works this node: it is within the building's work radius.</summary>
        bool InExtractorReach(Vec2 node)
        {
            var w = sim.World;
            var t = sim.Content.Tables;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                var b = w.Buildings.Items[s];
                float r = t.Buildings[b.Kind].WorkRadius;
                if (r > 0 && Vec2.DistSq(b.Pos, node) <= r * r) return true;
            }
            return false;
        }

        /// <summary>The distance from p to the nearest planned wall, or infinity without one.</summary>
        float WallDistance(Vec2 p)
        {
            float best = float.MaxValue;
            foreach (var (a, b) in plannedWalls)
            {
                var ab = b - a; float len2 = ab.x * ab.x + ab.y * ab.y;
                float u = len2 > 0 ? Math.Max(0f, Math.Min(1f, ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / len2)) : 0f;
                best = Math.Min(best, Vec2.Dist(p, a + ab * u));
            }
            return best;
        }

        /// <summary>Plays the coming night on a copy when today's map is not made yet. False when no copy could be made.</summary>
        bool EnsureTraffic()
        {
            var st = sim.State;
            if (traffic != null && trafficDay == st.Clock.Day) return true;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var copy = PlayCopy();
            if (copy == null) return false;
            var grid = copy.World.Grid;
            var count = new float[grid.CellCount];
            int day = st.Clock.Day;
            // To the next dawn: the rest of today, then the night. A cap of two in-game days, in case the calendar does not turn.
            int limit = copy.TickCount + 2 * 20 * 60 * 20;
            bool sawNight = false;
            // Crossings, not standing time: each enemy adds one to a tile when it steps onto it (an enemy beating on the fire all night
            // would otherwise outweigh the whole road). Looked at every 4 ticks, faster than any enemy crosses a tile.
            var lastCell = new Dictionary<int, int>();
            while (copy.TickCount < limit && copy.Outcome == Outcome.Running)
            {
                copy.Tick();
                var cs = copy.State;
                if (cs.Clock.Phase != Phase.Day) sawNight = true;
                else if (sawNight) break;
                if (copy.TickCount % 4 != 0) continue;
                for (int s = 0; s < cs.Enemies.High; s++)
                {
                    if (!cs.Enemies.IsAlive(s)) continue;
                    int c = grid.CellOf(new Vec2(cs.Enemies.X[s], cs.Enemies.Y[s]));
                    int id = cs.Enemies.IdOf(s);
                    if (c < 0 || (lastCell.TryGetValue(id, out int was) && was == c)) continue;
                    lastCell[id] = c;
                    count[c] += 1f;
                }
            }
            traffic = count;
            trafficDay = day;
            trafficCells.Clear();
            float total = 0;
            for (int c = 0; c < count.Length; c++) if (count[c] > 0) { trafficCells.Add(c); total += count[c]; }
            PlannerCopies++;
            PlannerMilliseconds += watch.ElapsedMilliseconds;
            Log.Add($"planner: night {day} played on a copy in {watch.ElapsedMilliseconds} ms: {total:0} enemy-seconds on {trafficCells.Count} tiles");
            return true;
        }

        /// <summary>
        /// The free spot within 25 m of the fire where this building's range holds the most traffic not yet covered, never on a tile enemies
        /// walk (a tower on the road is a tower the enemies hit). High ground counts half again. Null without a traffic map or a spot.
        /// </summary>
        Vec2? TrafficSpot(string kind)
        {
            if (!EnsureTraffic() || !EnsureDwell() || dwellCells.Count == 0) return null;
            var t = sim.Content.Tables;
            int k = t.FindBuilding(kind);
            if (k < 0) return null;
            float range = t.Buildings[k].Range + sim.World.TowerRangeAdd;
            if (range <= 0) return null;
            float size = t.Buildings[k].Size;
            var w = sim.World;
            var grid = w.Grid;
            var fire = sim.State.Hearthfire.Pos;
            // Each traffic tile's worth, shared by the planned towers already reaching it.
            // Scored on the night played with the walls in place: time inside range, the wait at the wall included (Yassine's order).
            var worth = new float[dwellCells.Count];
            var at = new Vec2[dwellCells.Count];
            for (int i = 0; i < dwellCells.Count; i++)
            {
                int c = dwellCells[i];
                at[i] = grid.CellCentre(c);
                int covered = 0;
                foreach (var (p, r) in plannedTowers) if (Vec2.DistSq(p, at[i]) <= r * r) covered++;
                worth[i] = dwell[c] / (1 + covered);
            }
            bool fog = w.Options.PlaceOnlyInRevealed;
            w.Options.PlaceOnlyInRevealed = false;
            Vec2? best = null; float bestScore = 0;
            try
            {
                const float radius = 25f;
                for (float dy = -radius; dy <= radius; dy += 1f)
                    for (float dx = -radius; dx <= radius; dx += 1f)
                    {
                        if (dx * dx + dy * dy > radius * radius) continue;
                        var p = sim.SnapBuilding(fire + new Vec2(dx, dy), size);
                        if (!grid.InMap(p)) continue;
                        int pc = grid.CellOf(p);
                        if (traffic[pc] > 0) continue;                                            // off the enemies' road
                        if (plannedWalls.Count > 0 && WallDistance(p) > range - 1f) continue;           // it must shoot at the wall, where they wait
                        if (Overlaps(p, size * 0.5f + 1f) || w.CheckBuilding(k, p, out _) != null) continue;
                        float score = 0, levelSum = 0, weight = 0;
                        for (int i = 0; i < at.Length; i++)
                        {
                            if (Vec2.DistSq(p, at[i]) > range * range) continue;
                            score += worth[i];
                            levelSum += grid.level[dwellCells[i]] * worth[i]; weight += worth[i];
                        }
                        if (weight > 0 && grid.level[pc] > levelSum / weight + 0.5f) score *= 2f;        // up on the canyon: melee cannot climb to it
                        if (score > bestScore) { bestScore = score; best = p; }
                    }
            }
            finally { w.Options.PlaceOnlyInRevealed = fog; }
            if (best == null) return null;
            reserved.Add((best.Value, size * 0.5f + 1f));
            plannedTowers.Add((best.Value, range));
            Log.Add($"planner: {kind} at {best.Value}, {bestScore:0} enemy-seconds in its range");
            return best;
        }

        /// <summary>
        /// How far out along the road toward the rift the lane wall goes: of the cuts 2 to 12 m out, the narrowest one that enemies cross on
        /// the traffic map (a wall must sit on the traffic). The given distance without a map.
        /// </summary>
        float TrafficWallBeyond(List<Vec2> road, Vec2 lane, float fallback)
        {
            if (!EnsureTraffic() || road == null) return fallback;
            var grid = sim.World.Grid;
            float bestBeyond = fallback, bestLen = float.MaxValue;
            for (float beyond = 2f; beyond <= 12f; beyond += 1f)
            {
                if (!(AcrossRoad(road, lane, beyond) is (Vec2 a, Vec2 b))) continue;
                float len = Vec2.Dist(a, b);
                if (len < 1f) continue;
                // Enemies crossed this cut: some tile along it has traffic.
                float crossed = 0;
                int steps = (int)Math.Ceiling(len);
                for (int s = 0; s <= steps; s++)
                {
                    var p = a + (b - a) * (s / (float)steps);
                    if (grid.InMap(p)) crossed += traffic[grid.CellOf(p)];
                }
                if (crossed <= 0) continue;
                if (len < bestLen - 0.5f) { bestLen = len; bestBeyond = beyond; }
            }
            // A wall must sit on the traffic (Yassine: no wall in the middle of nowhere): no crossed cut, no wall.
            if (bestLen == float.MaxValue) { Log.Add("planner: no enemy crosses this lane's road tonight: no wall"); return -1f; }
            Log.Add($"planner: lane wall {bestBeyond:0} m out, {bestLen:0} m long");
            return bestBeyond;
        }
    }
}
