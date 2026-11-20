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
            while (TickToDawn(copy, limit, ref sawNight))
            {
                var cs = copy.State;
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

        /// <summary>Re-link events (Yassine: "adding new stuff next to another might cause previous things to move"), one line each, reported per game.</summary>
        public readonly List<string> Relinks = new List<string>();
        readonly List<int> netJunctions = new List<int>(), netCells = new List<int>();

        /// <summary>Every standing building's belt links (other kind, direction, side), junctions left out (a junction on a belt re-links by design).</summary>
        Dictionary<int, HashSet<(string, bool, byte)>> LinkSnapshot(Sim s)
        {
            var map = new Dictionary<int, HashSet<(string, bool, byte)>>();
            var w = s.World;
            var t = s.Content.Tables;
            for (int i = 0; i < w.Buildings.High; i++)
            {
                if (!w.Buildings.IsAlive(i)) continue;
                var b = w.Buildings.Items[i];
                if (t.Buildings[b.Kind].Name == CommandLog.Junction) continue;
                var set = new HashSet<(string, bool, byte)>();
                foreach (var l in s.BuildingLinks(b.Id)) set.Add((l.OtherKind, l.Out, l.Side));
                // Where its items go: every belt tile its output reaches, followed belt by belt (a belt end taken over shows here).
                netJunctions.Clear(); netCells.Clear();
                w.OutputNetwork(b.Id, netJunctions, netCells);
                foreach (int c in netCells) set.Add(("tile " + c, true, 255));
                map[b.Id] = set;
            }
            return map;
        }

        /// <summary>A building's footprint or a belt's tiles have a belt or a building on a tile next to them (only those can re-link anything).</summary>
        bool TouchesSomething(Command cmd)
        {
            var w = sim.World;
            var grid = w.Grid;
            var cells = new List<int>();
            if (cmd is PlaceBuilding pb)
            {
                int k = sim.Content.Tables.FindBuilding(pb.Kind);
                float h = k >= 0 ? sim.Content.Tables.Buildings[k].Size * 0.5f : 1f;
                for (float y = pb.Pos.y - h + 0.5f; y < pb.Pos.y + h; y += 1f)
                    for (float x = pb.Pos.x - h + 0.5f; x < pb.Pos.x + h; x += 1f) if (grid.InMap(new Vec2(x, y))) cells.Add(grid.CellOf(new Vec2(x, y)));
            }
            else if (cmd is PlaceBelt belt)
            {
                for (int i = 1; i < belt.Points.Count; i++)
                {
                    var a = belt.Points[i - 1]; var b = belt.Points[i];
                    int n = (int)Math.Ceiling(Vec2.Dist(a, b));
                    for (int s = 0; s <= n; s++) { var p = a + (b - a) * (n == 0 ? 0 : s / (float)n); if (grid.InMap(p)) cells.Add(grid.CellOf(p)); }
                }
            }
            else return false;
            foreach (int c in cells)
                for (int side = 0; side < 4; side++)
                {
                    int nb = w.Neighbour(c, side);
                    if (nb >= 0 && !cells.Contains(nb) && (w.BeltOn(nb) >= 0 || !w.TileEmpty(nb))) return true;
                }
            return false;
        }

        /// <summary>
        /// The placement tried on a copy first: null when every building standing before keeps every link it had (new links are fine), else
        /// what changed, as "placed kind beside old kind: its link lost". Null too when the copy cannot be made or refuses the placement.
        /// </summary>
        string RelinkCase(Command cmd)
        {
            if (!TouchesSomething(cmd)) return null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // Two copies played 5 s on (a frame takes 4 s to rise, and its links come with it): one without the placement, one with it.
                Sim copy, twin;
                try { copy = sim.Copy(); twin = sim.Copy(); } catch (SnapshotRefused) { return null; }
                if (!copy.Apply(cmd).Ok) return null;
                for (int i = 0; i < 5 * SimTime.TicksPerSecond; i++) { copy.Tick(); twin.Tick(); }
                var before = LinkSnapshot(twin);
                var after = LinkSnapshot(copy);
                // Ground truth (the belt walk does not follow under a bridge): 15 s more of play, items arriving at each building, with and without.
                var gotTwin = new Dictionary<int, int>(); var gotCopy = new Dictionary<int, int>();
                for (int i = 0; i < 15 * SimTime.TicksPerSecond; i++)
                {
                    foreach (var e in twin.Tick()) if (e.Type == CoreEvents.ItemArrived) gotTwin[e.Id] = gotTwin.TryGetValue(e.Id, out int a) ? a + 1 : 1;
                    foreach (var e in copy.Tick()) if (e.Type == CoreEvents.ItemArrived) gotCopy[e.Id] = gotCopy.TryGetValue(e.Id, out int a) ? a + 1 : 1;
                }
                foreach (var kv in gotTwin)
                {
                    if (kv.Value < 3 || !before.ContainsKey(kv.Key)) continue;
                    int now = gotCopy.TryGetValue(kv.Key, out int n) ? n : 0;
                    if (now * 2 >= kv.Value) continue;
                    copy.World.Buildings.TryResolve(kv.Key, out int ds);
                    string dest = copy.Content.Tables.Buildings[copy.World.Buildings.Items[ds].Kind].Name;
                    string what = cmd is PlaceBuilding p0 ? p0.Kind : cmd is PlaceBelt ? "belt" : "wall";
                    return $"{what} starves the {dest} at {copy.World.Buildings.Items[ds].Pos}: {kv.Value} items in 15 s without it, {now} with it";
                }
                // Links: only a building's own way in or out changing counts; the belt tiles beyond are judged by the deliveries above.
                foreach (var kv in before) kv.Value.RemoveWhere(l => l.Item3 == 255);
                var t = copy.Content.Tables;
                string placed = cmd is PlaceBuilding pb ? pb.Kind : cmd is PlaceBelt ? "belt" : cmd is PlaceWall ? "wall" : cmd.GetType().Name;
                string[] sides = { "north", "east", "south", "west" };
                foreach (var kv in before)
                {
                    if (!after.TryGetValue(kv.Key, out var now)) continue;                          // taken away by the placement: the check refuses that elsewhere
                    foreach (var link in kv.Value)
                        if (!now.Contains(link))
                        {
                            copy.World.Buildings.TryResolve(kv.Key, out int s);
                            string old = t.Buildings[copy.World.Buildings.Items[s].Kind].Name;
                            if (link.Item3 == 255)
                            {
                                int cell = int.Parse(link.Item1.Substring(5));
                                if (copy.World.BeltOn(cell) < 0) continue;                           // the tile itself was replaced (a junction put on it)
                                return $"{placed} near {old}'s belt: its items no longer reach the belt at {copy.World.Grid.CellCentre(cell)}";
                            }
                            return $"{placed} beside {old}: its {(link.Item2 ? "way out" : "way in")} on the {sides[link.Item3]} side ({link.Item1}) changed";
                        }
                }
                return null;
            }
            finally { PlannerMilliseconds += watch.ElapsedMilliseconds; }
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

        /// <summary>
        /// The planner's production blocks (Yassine: whole blocks, never loose buildings): a sawmill's group and step, its camps' steps, and
        /// what the 60 s played proof found (0 not yet proven, 1 delivering, -1 not).
        /// </summary>
        sealed class Block { public string Group; public int Saw; public readonly List<int> Camps = new List<int>(); public int Proven; public float PerMinute; }
        readonly List<Block> blocks = new List<Block>();
        /// <summary>Per game: blocks built, blocks delivering at dusk of day 1, planks a minute measured against the content's forecast.</summary>
        public int BlocksBuilt, BlocksDeliveringDusk1;
        public float PlanksPerMinuteMeasured, PlanksPerMinuteForecast;
        int proveCooldown;
        bool dusk1Counted;

        /// <summary>
        /// A second lumber camp into this sawmill (the content: a camp cuts a log every 2 s, 30 a minute; a sawmill takes 2 logs for a plank every
        /// 2 s, so it needs 60 logs a minute: two camps, or it runs at half its rate). Registers the block for the played proof.
        /// </summary>
        void PlannerSecondCamp(Group g, int saw, Vec2 sawPos)
        {
            var b = new Block { Group = g.Name, Saw = saw };
            b.Camps.Add(saw - 1);
            var wn = NearestNode("woods", sawPos, take: false);
            if (wn != null && Vec2.Dist(wn.Value, sawPos) <= 14f)
            {
                wn = NearestNode("woods", sawPos);
                int camp = Step(g, Drill("woods", wn.Value, sawPos));
                RouteStep(g, camp, saw);
                b.Camps.Add(camp);
            }
            blocks.Add(b);
        }

        /// <summary>
        /// The played proof: once every step of a block stands, a copy plays 60 s and the sawmill's planks out are counted against the content's
        /// rate for its camps. Short of half: the game's idle reasons of the sawmill and its camps go to the log (the repair helper reads the
        /// same reasons and lays what is missing), and the block is looked at again a minute later.
        /// </summary>
        void ProveStep()
        {
            var st = sim.State;
            if (st.Clock.Phase != Phase.Day || --proveCooldown > 0) return;
            proveCooldown = 5;
            foreach (var b in blocks)
            {
                if (b.Proven == 1) continue;
                var g = groups.Find(x => x.Name == b.Group);
                if (g == null) continue;
                bool standing = g.Steps[b.Saw].Done && !g.Steps[b.Saw].Abandoned;
                int camps = 0;
                foreach (int c in b.Camps) if (c < g.Steps.Count && g.Steps[c].Done) camps++;
                if (!standing || camps == 0) continue;
                foreach (var s in g.Steps) if (s.Routed && !s.Done && !s.Abandoned) { standing = false; break; }    // a leg still to lay
                if (!standing) continue;
                int sawId = g.Steps[b.Saw].Id;
                if (!sim.World.Buildings.TryResolve(sawId, out int ss)) continue;
                if (b.Proven == 0) BlocksBuilt++;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Sim copy;
                try { copy = sim.Copy(); } catch (SnapshotRefused) { return; }
                copy.Apply(new DebugFireImmortal(true));
                int made = 0;                                                                   // planks that left the sawmill onto its belt
                for (int i = 0; i < 60 * SimTime.TicksPerSecond; i++)
                    foreach (var e in copy.Tick()) if (e.Type == CoreEvents.ItemOut && e.Id == sawId) made++;
                PlannerCopies++;
                PlannerMilliseconds += watch.ElapsedMilliseconds;
                float forecast = Math.Min(30f, 15f * camps);
                b.PerMinute = made;
                if (made * 2 >= forecast)
                {
                    b.Proven = 1;
                    PlanksPerMinuteMeasured += made; PlanksPerMinuteForecast += forecast;
                    Log.Add($"t={st.Clock.Tick / 20,4}s planner: the {b.Group} block ships {made} planks a minute (forecast {forecast:0} from {camps} camps)");
                }
                else
                {
                    b.Proven = -1;
                    var sb = sim.World.Buildings.Items[ss];
                    Log.Add($"t={st.Clock.Tick / 20,4}s planner: the {b.Group} block ships {made} planks a minute against {forecast:0}: sawmill {sb.Idle}, ways out {sb.OutWayCount}");
                    proveCooldown = 60;
                }
                return;                                                                         // one proof a look
            }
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
            while (TickToDawn(copy, limit, ref sawNight))
            {
                var cs = copy.State;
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
            var ranked = new List<(float score, Vec2 p)>();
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
                        if (score > 0) ranked.Add((score, p));
                    }
            }
            finally { w.Options.PlaceOnlyInRevealed = fog; }
            if (best == null) return null;
            // Step 3 (look ahead, like a chess engine with the game's own rules as the board): after night one, the three best spots at least
            // 4 m apart are each tried on a copy, the tower built and filled, and the night played; the spot whose night kills most wins.
            if (PlannerLookAhead && (sim.State.Clock.Day > 1 || sim.State.Clock.Phase != Phase.Day || plannedTowers.Count >= 3))
            {
                ranked.Sort((x, y) => y.score.CompareTo(x.score));
                var picks = new List<Vec2>();
                foreach (var (_, p) in ranked)
                {
                    bool apart = true;
                    foreach (var q in picks) if (Vec2.Dist(p, q) < 4f) { apart = false; break; }
                    if (apart) picks.Add(p);
                    if (picks.Count == 3) break;
                }
                if (picks.Count > 1 && LookAhead(kind, picks) is Vec2 chosen && Vec2.DistSq(chosen, best.Value) > 0.01f)
                {
                    Log.Add($"planner: look-ahead prefers {chosen} to the map's best {best.Value}");
                    best = chosen;
                }
            }
            reserved.Add((best.Value, size * 0.5f + 1f));
            plannedTowers.Add((best.Value, range));
            Log.Add($"planner: {kind} at {best.Value}, {bestScore:0} enemy-seconds in its range");
            return best;
        }

        /// <summary>Tools: the step 3 look-ahead on tower spots (off: the traffic map's best is taken as it is).</summary>
        public static bool PlannerLookAhead = true;
        /// <summary>Look-aheads made and how often they overruled the traffic map's best (reported per game).</summary>
        public int LookAheads, LookAheadChanges;

        /// <summary>
        /// Each candidate spot on its own copy: the tower built (wood given), its hopper filled, and the game played to the next dawn with the
        /// fire's real hit points. Score: enemies killed, then the fire's lowest hit points. The best spot, or null when no copy plays.
        /// </summary>
        Vec2? LookAhead(string kind, List<Vec2> picks)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Vec2? best = null; int bestKills = -1; float bestFire = -1;
            foreach (var p in picks)
            {
                Sim copy;
                try { copy = sim.Copy(); } catch (SnapshotRefused) { continue; }
                copy.Apply(new DebugGive("wood", 200));
                if (!copy.Apply(new PlaceBuilding(kind, p, 0)).Ok) continue;
                for (int i = 0; i < 5 * SimTime.TicksPerSecond; i++) copy.Tick();             // the frame rises
                copy.Apply(new DebugFillHoppers());
                int kills = 0; float lowest = float.MaxValue;
                bool sawNight = false;
                int limit = copy.TickCount + 2 * 20 * 60 * 20;
                while (copy.TickCount < limit && copy.Outcome == Outcome.Running)
                {
                    foreach (var e in copy.Tick()) if (e.Type == CoreEvents.Died && e.Other == 1) kills++;
                    var cs = copy.State;
                    if (cs.Clock.Phase != Phase.Day) { sawNight = true; lowest = Math.Min(lowest, cs.Hearthfire.Hp); }
                    else if (sawNight) break;
                }
                if (copy.Outcome != Outcome.Running) lowest = 0;
                if (kills > bestKills || (kills == bestKills && lowest > bestFire)) { bestKills = kills; bestFire = lowest; best = p; }
            }
            LookAheads++;
            PlannerCopies += picks.Count;
            PlannerMilliseconds += watch.ElapsedMilliseconds;
            if (best != null && Vec2.DistSq(best.Value, picks[0]) > 0.01f) LookAheadChanges++;
            return best;
        }

        /// <summary>
        /// Yassine: several layers of walls, the next one behind the first, each on the traffic and inside tower reach. The narrowest crossed cut
        /// at least 3 m nearer the fire than the first layer, as a group that waits for 40 wood (day 2 on most seeds). Its walls join the
        /// planned walls, so the towers placed after it are scored with both standing.
        /// </summary>
        void PlanSecondLayers(List<List<Vec2>> roads, List<Vec2> lanes, List<float> firstBeyond)
        {
            if (!EnsureTraffic()) return;
            var grid = sim.World.Grid;
            Group g = null;
            for (int i = 0; i < lanes.Count && i < firstBeyond.Count; i++)
            {
                if (firstBeyond[i] < 0 || roads[i] == null) continue;
                float best = -1, bestLen = float.MaxValue;
                for (float beyond = 1f; beyond <= firstBeyond[i] - 3f; beyond += 1f)
                {
                    if (!(AcrossRoad(roads[i], lanes[i], beyond) is (Vec2 a, Vec2 b))) continue;
                    float len = Vec2.Dist(a, b), crossed = 0;
                    crossed = TrafficAlong(grid, a, b, Math.Max(1, (int)Math.Ceiling(len)));
                    if (crossed > 0 && len >= 1f && len < bestLen - 0.5f) { bestLen = len; best = beyond; }
                }
                if (best < 0 || !(AcrossRoad(roads[i], lanes[i], best) is (Vec2 wa, Vec2 wb))) continue;
                if (g == null) { g = NewGroup("wall layer 2"); g.MinWood = 40; }
                Step(g, new PlaceWall(wa, wb, "palisade"));
                plannedWalls.Add((wa, wb));
                Log.Add($"planner: second wall layer on lane {i + 1}, {best:0} m out, {bestLen:0} m long");
            }
        }

        /// <summary>Planned wall lines with at least one piece standing (the dusk measure of layers).</summary>
        public int WallLayersStanding()
        {
            var w = sim.World;
            int n = 0;
            foreach (var (a, b) in plannedWalls)
            {
                var mid = (a + b) * 0.5f; float half = Vec2.Dist(a, b) * 0.5f + 1f;
                for (int s = 0; s < w.Walls.High; s++)
                    if (w.Walls.IsAlive(s) && Vec2.Dist((w.Walls.Items[s].From + w.Walls.Items[s].To) * 0.5f, mid) <= half) { n++; break; }
            }
            return n;
        }

        /// <summary>Of the buildings standing, the share with enemy time on the walls-in-place night within 4 m (Yassine: outside the walls).</summary>
        public float ShareOutsideWalls()
        {
            if (dwell == null) return 0f;
            var w = sim.World; var grid = w.Grid;
            int all = 0, outside = 0;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s) || w.Buildings.Items[s].Wrecked) continue;
                all++;
                if (DangerAt(w.Buildings.Items[s].Pos, 4f) > 0) outside++;
            }
            return all == 0 ? 0f : outside / (float)all;
        }

        /// <summary>Enemy-seconds within r of p on the night played with the planned walls standing (0 without that map).</summary>
        float DangerAt(Vec2 p, float r)
        {
            if (dwell == null) return 0f;
            var grid = sim.World.Grid;
            float sum = 0;
            for (float dy = -r; dy <= r; dy += 1f)
                for (float dx = -r; dx <= r; dx += 1f)
                {
                    var q = p + new Vec2(dx, dy);
                    if (dx * dx + dy * dy <= r * r && grid.InMap(q)) sum += dwell[grid.CellOf(q)];
                }
            return sum;
        }

        /// <summary>
        /// Yassine: a building site behind the walls. Of the free spots within 4 m of "near", the one with the least enemy time within 6 m on
        /// the walls-in-place night (ties to the nearest); Spot's answer without that map.
        /// </summary>
        Vec2 ProtectedSpot(string kind, Vec2 near)
        {
            if (!EnsureTraffic() || !EnsureDwell()) return Spot(kind, near);
            var t = sim.Content.Tables;
            int k = t.FindBuilding(kind);
            float size = k >= 0 ? t.Buildings[k].Size : 2f;
            var w = sim.World;
            bool fog = w.Options.PlaceOnlyInRevealed;
            w.Options.PlaceOnlyInRevealed = false;
            Vec2? best = null; float bestDanger = float.MaxValue, bestD = float.MaxValue;
            try
            {
                for (float dy = -4f; dy <= 4f; dy += 1f)
                    for (float dx = -4f; dx <= 4f; dx += 1f)
                    {
                        var p = sim.SnapBuilding(near + new Vec2(dx, dy), size);
                        if (Overlaps(p, size * 0.5f + 1f) || (k >= 0 && w.CheckBuilding(k, p, out _) != null)) continue;
                        float danger = DangerAt(p, 6f), d = Vec2.DistSq(p, near);
                        if (danger < bestDanger - 0.5f || (Math.Abs(danger - bestDanger) <= 0.5f && d < bestD)) { bestDanger = danger; bestD = d; best = p; }
                    }
            }
            finally { w.Options.PlaceOnlyInRevealed = fog; }
            if (best == null) return Spot(kind, near);
            reserved.Add((best.Value, size * 0.5f + 1f));
            return best.Value;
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
                float crossed = TrafficAlong(grid, a, b, (int)Math.Ceiling(len));
                if (crossed <= 0) continue;
                if (len < bestLen - 0.5f) { bestLen = len; bestBeyond = beyond; }
            }
            // A wall must sit on the traffic (Yassine: no wall in the middle of nowhere): no crossed cut, no wall.
            if (bestLen == float.MaxValue) { Log.Add("planner: no enemy crosses this lane's road tonight: no wall"); return -1f; }
            Log.Add($"planner: lane wall {bestBeyond:0} m out, {bestLen:0} m long");
            return bestBeyond;
        }

        /// <summary>One tick of a copy watched to the next dawn; false when the watch is over (its tick limit, the run ended, or the day after its night began).</summary>
        static bool TickToDawn(Sim copy, int limit, ref bool sawNight)
        {
            if (!(copy.TickCount < limit && copy.Outcome == Outcome.Running)) return false;
            copy.Tick();
            if (copy.State.Clock.Phase != Phase.Day) sawNight = true;
            else if (sawNight) return false;
            return true;
        }

        /// <summary>The traffic counted on the tiles along a cut from a to b, looked at on steps + 1 points.</summary>
        float TrafficAlong(Grid grid, Vec2 a, Vec2 b, int steps)
        {
            float crossed = 0;
            for (int s = 0; s <= steps; s++)
            {
                var p = a + (b - a) * (s / (float)steps);
                if (grid.InMap(p)) crossed += traffic[grid.CellOf(p)];
            }
            return crossed;
        }
    }
}
