using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // When a node runs dry, the bot does what a player does: it takes the drill down (full refund), puts one on the nearest node of the
    // same kind that still has something in it, and lays a new belt from there to where the old belt started, so the rest of the
    // chain keeps working. The hero walks out first if that node is still in the fog.
    public sealed partial class Bot
    {
        Vec2? revealTarget;

        /// <summary>A node is worth moving to when it holds at least this much.</summary>
        const float WorthMoving = 30f;

        void MoveDryExtractors()
        {
            var st = sim.State;
            foreach (var g in groups)
            {
                if (g.Skipped) continue;
                for (int i = 0; i < g.Steps.Count; i++)
                {
                    var step = g.Steps[i];
                    if (!step.Done || !(step.Command is PlaceBuilding pb) || pb.Kind != "drill") continue;
                    if (!st.Buildings.TryResolve(step.Id, out int bs)) continue;
                    var drill = st.Buildings.Items[bs];
                    if (drill.Wrecked || drill.NodeSlot < 0) continue;
                    var node = st.Nodes.Items[drill.NodeSlot];
                    if (node.Remaining >= 1f) continue;
                    if (TryMove(g, i, drill, node)) return; // one move per second is plenty
                }
            }
        }

        readonly Dictionary<int, int> moveFailedDay = new Dictionary<int, int>();

        bool TryMove(Group g, int stepIndex, Building drill, Node dry)
        {
            var st = sim.State;
            if (moveFailedDay.TryGetValue(drill.Id, out int failedDay) && failedDay == st.Clock.Day) return false;

            // Nodes of the same kind with enough left that nobody sits on, nearest first.
            var candidates = new List<int>();
            for (int s = 0; s < st.Nodes.High; s++)
            {
                if (!st.Nodes.IsAlive(s)) continue;
                var n = st.Nodes.Items[s];
                if (n.Kind == dry.Kind && n.Id != dry.Id && n.Remaining >= WorthMoving && n.OccupiedBy == 0) candidates.Add(s);
            }
            if (candidates.Count == 0) return false;
            candidates.Sort((a, b) => Vec2.DistSq(st.Nodes.Items[a].Pos, drill.Pos).CompareTo(Vec2.DistSq(st.Nodes.Items[b].Pos, drill.Pos)));
            var first = st.Nodes.Items[candidates[0]];
            if (!st.Fog.IsRevealed(first.Pos))
            {
                if (revealTarget == null) Log.Add($"t={st.Clock.Tick / 20,4}s the {st.NodeKindName(dry.Kind)} at {dry.Pos} is dry: the hero goes to look at the one at {first.Pos}");
                revealTarget = first.Pos;
                return false;
            }

            // Where the old drill's belt starts: the new belt joins it there.
            int oldBelt = -1;
            for (int p = 0; p < st.Belts.High; p++)
            {
                if (!st.Belts.IsAlive(p)) continue;
                var from = st.Belts.Items[p].From;
                if (Math.Abs(from.x - drill.Pos.x) <= drill.Half + 0.35f && Math.Abs(from.y - drill.Pos.y) <= drill.Half + 0.35f) { oldBelt = p; break; }
            }
            if (oldBelt < 0) return false;
            var joinAt = st.Belts.Items[oldBelt].From;

            // The palisades the bot put round the dry drill come down with it.
            var palisades = new List<int>();
            for (int w = 0; w < st.Walls.High; w++)
            {
                if (!st.Walls.IsAlive(w)) continue;
                var wall = st.Walls.Items[w];
                var mid = (wall.From + wall.To) * 0.5f;
                if (Math.Abs(mid.x - drill.Pos.x) <= 3.5f && Math.Abs(mid.y - drill.Pos.y) <= 3.5f) palisades.Add(wall.Id);
            }
            var ignore = new HashSet<int>(palisades) { drill.Id };
            bool isWood = st.NodeKindName(dry.Kind) == "woods";

            // Try the revealed candidates, nearest first: join the old belt, or (for wood) go straight into the storehouse.
            List<Vec2> path = null;
            Vec2 spot = default;
            foreach (int c in candidates)
            {
                var n = st.Nodes.Items[c];
                if (!st.Fog.IsRevealed(n.Pos)) continue;
                spot = new Vec2((float)Math.Round(n.Pos.x), (float)Math.Round(n.Pos.y));
                path = RouteBelt(spot, 1f, joinAt, ignore);
                if (path == null && isWood && storehouseId != 0) path = RouteBelt(spot, 1f, Vec2.Zero, ignore, storehouseId);
                if (path != null) break;
            }
            if (path == null)
            {
                moveFailedDay[drill.Id] = st.Clock.Day;
                Log.Add($"t={st.Clock.Tick / 20,4}s no belt route from any {st.NodeKindName(dry.Kind)} in sight, the dry drill at {drill.Pos} stays (trying again tomorrow)");
                return false;
            }
            float length = 0;
            for (int k = 0; k + 1 < path.Count; k++) length += Vec2.Dist(path[k], path[k + 1]);
            int wood = st.ItemIndex("wood");
            // The refund of the old drill pays the new one; the belt costs about a wood a metre.
            if (st.PileByItem[wood] < length + 2) { lacking = "wood"; return false; }

            sim.Apply(new Remove(drill.Id));
            foreach (int wid in palisades) sim.Apply(new Remove(wid));
            var placed = sim.Apply(new PlaceBuilding("drill", spot, 0));
            if (!placed.Ok)
            {
                Log.Add($"t={st.Clock.Tick / 20,4}s could not place the drill at {spot}: {placed.Reason}");
                sim.Apply(g.Steps[stepIndex].Command); // put the old one back so nothing is lost
                moveFailedDay[drill.Id] = st.Clock.Day;
                return false;
            }
            var belt = sim.Apply(new PlaceBelt(path));
            Log.Add($"t={st.Clock.Tick / 20,4}s moved the drill from the dry {st.NodeKindName(dry.Kind)} at {dry.Pos} to {spot}, belt of {length:0} m {(belt.Ok ? "laid" : "refused: " + belt.Reason)}");

            // The plan now knows the new drill and its belt, so they are rebuilt if lost; the old palisades leave the plan.
            g.Steps[stepIndex] = new PlanStep { Command = new PlaceBuilding("drill", spot, 0), Id = placed.Id, Done = true };
            g.Steps.Insert(stepIndex + 1, new PlanStep { Command = new PlaceBelt(path), Id = belt.Id, Done = belt.Ok });
            foreach (var other in groups)
                other.Steps.RemoveAll(x => x.Command is PlaceWall && palisades.Contains(x.Id));
            return true;
        }

        /// <summary>
        /// A belt path on whole metres from the edge of a new building at "from" (half size given, not placed yet) to a goal, going round
        /// buildings, walls, water, fog and other belts, with as few turns as it can. The goal is either one lattice point (toPoint) or any
        /// lattice point on the edge of a building (toBuilding). Null when there is none. Ignored ids count as free ground.
        /// </summary>
        List<Vec2> RouteBelt(Vec2 from, float half, Vec2 toPoint, HashSet<int> ignore, int toBuilding = 0)
        {
            // half 0 means "from" is a point on the lattice (a splitter), not a building's footprint.
            var st = sim.State;
            Building target = default;
            bool toBuild = toBuilding != 0 && st.Buildings.TryResolve(toBuilding, out int tbs);
            if (toBuild) { st.Buildings.TryResolve(toBuilding, out tbs); target = st.Buildings.Items[tbs]; toPoint = target.Pos; ignore = new HashSet<int>(ignore) { toBuilding }; }
            else if (Math.Abs(toPoint.x - Math.Round(toPoint.x)) > 0.01f || Math.Abs(toPoint.y - Math.Round(toPoint.y)) > 0.01f) return null;

            bool IsGoal(int x, int y)
            {
                if (!toBuild) return x == (int)Math.Round(toPoint.x) && y == (int)Math.Round(toPoint.y);
                float ax = Math.Abs(x - target.Pos.x), ay = Math.Abs(y - target.Pos.y);
                if (ax > target.Half + 0.35f || ay > target.Half + 0.35f) return false;
                return !(ax < target.Half - 0.05f && ay < target.Half - 0.05f);
            }
            bool InsideTarget(Vec2 m) => toBuild && Math.Abs(m.x - target.Pos.x) < target.Half - 0.05f && Math.Abs(m.y - target.Pos.y) < target.Half - 0.05f;

            int minX = (int)Math.Floor(Math.Min(from.x, toPoint.x)) - 25, maxX = (int)Math.Ceiling(Math.Max(from.x, toPoint.x)) + 25;
            int minY = (int)Math.Floor(Math.Min(from.y, toPoint.y)) - 25, maxY = (int)Math.Ceiling(Math.Max(from.y, toPoint.y)) + 25;
            int w = maxX - minX + 1, h = maxY - minY + 1;
            int[] dx = { 1, 0, -1, 0 }, dy = { 0, 1, 0, -1 };
            var cost = new int[w * h * 4];
            for (int i = 0; i < cost.Length; i++) cost[i] = int.MaxValue;
            var prev = new int[w * h * 4];
            var open = new SortedSet<(int c, int state)>();
            int fx = (int)Math.Round(from.x), fy = (int)Math.Round(from.y), hh = (int)Math.Round(half);
            for (int ex = fx - hh; ex <= fx + hh; ex++)
                for (int ey = fy - hh; ey <= fy + hh; ey++)
                {
                    if (hh > 0 && Math.Abs(ex - fx) != hh && Math.Abs(ey - fy) != hh) continue; // edge points only
                    for (int d = 0; d < 4; d++)
                    {
                        int state = ((ey - minY) * w + (ex - minX)) * 4 + d;
                        cost[state] = 0; prev[state] = -1;
                        open.Add((0, state));
                    }
                }
            while (open.Count > 0)
            {
                var top = open.Min;
                open.Remove(top);
                int state = top.state, c = top.c;
                if (c != cost[state]) continue;
                int cell = state / 4, dir = state % 4;
                int x = cell % w + minX, y = cell / w + minY;
                int nx = x + dx[dir], ny = y + dy[dir];
                if (nx < minX || ny < minY || nx > maxX || ny > maxY) continue;
                var a = new Vec2(x, y);
                var b = new Vec2(nx, ny);
                var mid = (a + b) * 0.5f;
                // Never through the new building's inside, nor the target's.
                if (half > 0 && Math.Abs(mid.x - from.x) < half - 0.05f && Math.Abs(mid.y - from.y) < half - 0.05f) continue;
                if (InsideTarget(mid)) continue;
                bool goal = IsGoal(nx, ny);
                if (!EdgeFree(a, b, goal, ignore)) continue;
                if (goal)
                {
                    var pts = new List<Vec2> { b };
                    for (int sidx = state; sidx >= 0; sidx = prev[sidx]) { int sc = sidx / 4; pts.Add(new Vec2(sc % w + minX, sc / w + minY)); }
                    pts.Reverse();
                    var clean = new List<Vec2> { pts[0] };
                    for (int k = 1; k + 1 < pts.Count; k++)
                    {
                        var p0 = clean[clean.Count - 1]; var p1 = pts[k]; var p2 = pts[k + 1];
                        bool straight = (Math.Abs(p0.x - p1.x) < 0.01f && Math.Abs(p1.x - p2.x) < 0.01f) || (Math.Abs(p0.y - p1.y) < 0.01f && Math.Abs(p1.y - p2.y) < 0.01f);
                        if (!straight) clean.Add(p1);
                    }
                    clean.Add(pts[pts.Count - 1]);
                    return clean;
                }
                int ncell = (ny - minY) * w + (nx - minX);
                for (int nd = 0; nd < 4; nd++)
                {
                    if (nd == (dir + 2) % 4) continue;
                    int nstate = ncell * 4 + nd;
                    int ncost = c + 1 + (nd == dir ? 0 : 4);
                    if (ncost < cost[nstate]) { cost[nstate] = ncost; prev[nstate] = state; open.Add((ncost, nstate)); }
                }
            }
            return null;
        }

        /// <summary>Can a one metre belt step from a to b be laid (ignoring the things in ignore)? atGoal lets b touch another belt's start.</summary>
        bool EdgeFree(Vec2 a, Vec2 b, bool atGoal, HashSet<int> ignore)
        {
            var st = sim.State;
            var mid = (a + b) * 0.5f;
            if (!st.Grid.InMap(a) || !st.Grid.InMap(b)) return false;
            if (!st.Fog.IsRevealed(mid) || !st.Fog.IsRevealed(b)) return false;
            // Water blocks belts; a frozen lake is ground in winter.
            bool Open(Vec2 q) { byte t = st.Grid.TerrainAt(q); return t == Grid.Ground || (t == Grid.FreezingWater && st.LakesFrozen); }
            if (!Open(mid) || !Open(b)) return false;
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s)) continue;
                var bd = st.Buildings.Items[s];
                if (ignore.Contains(bd.Id)) continue;
                if (Math.Abs(mid.x - bd.Pos.x) < bd.Half + 0.05f && Math.Abs(mid.y - bd.Pos.y) < bd.Half + 0.05f) return false;
                // Every lattice point can become a corner, and a corner within link reach of a building would feed it (or take from it).
                if (Math.Abs(b.x - bd.Pos.x) <= bd.Half + World.LinkTolerance + 0.05f && Math.Abs(b.y - bd.Pos.y) <= bd.Half + World.LinkTolerance + 0.05f) return false;
            }
            for (int s = 0; s < st.Walls.High; s++)
            {
                if (!st.Walls.IsAlive(s)) continue;
                var wl = st.Walls.Items[s];
                if (ignore.Contains(wl.Id)) continue;
                if (World.DistPointSegment(mid, wl.From, wl.To) < 0.6f || World.DistPointSegment(b, wl.From, wl.To) < 0.5f) return false;
            }
            for (int s = 0; s < st.Belts.High; s++)
            {
                if (!st.Belts.IsAlive(s)) continue;
                var bp = st.Belts.Items[s];
                if (World.DistPointSegment(mid, bp.From, bp.To) < 0.3f) return false;
                if (World.DistPointSegment(b, bp.From, bp.To) < 0.3f && !(atGoal && Vec2.DistSq(b, bp.From) < 0.01f)) return false;
            }
            for (int s = 0; s < st.Splitters.High; s++)
                if (st.Splitters.IsAlive(s) && Vec2.Dist(b, st.Splitters.Items[s].Pos) < 0.4f) return false;
            return true;
        }

        // ----- coal by belt to the east flame tower -----

        bool eastCoalTried;

        /// <summary>Once the coal splitter and the east flame tower stand, a belt from the splitter to that tower, found by the router.</summary>
        void BeltCoalToEastFlame()
        {
            var st = sim.State;
            if (eastCoalTried) return;
            var flame = groups.Find(x => x.Name == "flame");
            if (flame == null || flame.Skipped) return;
            int towerId = 0;
            Vec2 splitter = new Vec2(-15, 4);
            bool splitterUp = false;
            foreach (var step in flame.Steps)
            {
                if (!step.Done) return; // the group is not finished yet
                if (step.Command is PlaceBuilding pb && pb.Kind == "flame_tower" && pb.Pos.x > 0) towerId = step.Id;
                if (step.Command is PlaceSplitter) splitterUp = true;
            }
            if (towerId == 0 || !splitterUp) return;
            eastCoalTried = true;
            var path = RouteBelt(splitter, 0f, Vec2.Zero, new HashSet<int>(), towerId);
            if (path == null) { Log.Add($"t={st.Clock.Tick / 20,4}s no belt route for coal to the east flame tower: the hero keeps it fed by hand"); return; }
            var r = sim.Apply(new PlaceBelt(path));
            if (!r.Ok) { eastCoalTried = !r.Reason.StartsWith("not_enough_"); return; }
            float len = 0;
            for (int k = 0; k + 1 < path.Count; k++) len += Vec2.Dist(path[k], path[k + 1]);
            flame.Steps.Add(new PlanStep { Command = new PlaceBelt(path), Id = r.Id, Done = true });
            Log.Add($"t={st.Clock.Tick / 20,4}s coal belt of {len:0} m from the coal splitter to the east flame tower");
        }

        /// <summary>Once, a second belt from a drill on the boss lane tower's ammo straight to that tower. A drill feeds its belts in turn.</summary>
        void BeltToLaneTower()
        {
            var st = sim.State;
            if (laneBeltTried || laneTowerId == 0 || laneAmmo == null || !st.Buildings.TryResolve(laneTowerId, out _)) return;
            int ammo = st.ItemIndex(laneAmmo);
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s)) continue;
                var d = st.Buildings.Items[s];
                if (d.Wrecked || d.NodeSlot < 0 || st.Nodes.Items[d.NodeSlot].Item != ammo) continue;
                laneBeltTried = true;
                var path = RouteBelt(d.Pos, d.Half, Vec2.Zero, new HashSet<int>(), laneTowerId);
                if (path == null) { Log.Add($"t={st.Clock.Tick / 20,4}s no belt route for {laneAmmo} to the boss lane tower: the hero feeds it by hand"); return; }
                var r = sim.Apply(new PlaceBelt(path));
                if (!r.Ok) { laneBeltTried = !r.Reason.StartsWith("not_enough_"); return; }
                float len = 0;
                for (int k = 0; k + 1 < path.Count; k++) len += Vec2.Dist(path[k], path[k + 1]);
                Log.Add($"t={st.Clock.Tick / 20,4}s {laneAmmo} belt of {len:0} m from the drill at {d.Pos} to the boss lane tower");
                return;
            }
        }

        // ----- coal to the fletcher for fire arrows on ghost nights -----

        bool fireArrowBeltTried;

        /// <summary>
        /// The day before (or of) a night with ghosts: a coal belt from the coal splitter into the fletcher, which then makes fire arrows
        /// (wood plus coal) for the arrow towers. Ghosts shrug off arrows and iron arrows but burn.
        /// </summary>
        void CoalToFletcherForGhosts()
        {
            var st = sim.State;
            if (fireArrowBeltTried || st.Clock.Phase != Phase.Day) return;
            if (!GhostsOn(st.Clock.Day) && !GhostsOn(st.Clock.Day + 1)) return;
            var flame = groups.Find(x => x.Name == "flame");
            var arrows = groups.Find(x => x.Name == "arrows");
            if (flame == null || flame.Skipped || arrows == null) return;
            bool splitterUp = false;
            foreach (var step in flame.Steps) if (step.Command is PlaceSplitter && step.Done) splitterUp = true;
            int fletcherId = 0;
            foreach (var step in arrows.Steps) if (step.Done && step.Command is PlaceBuilding pb && pb.Kind == "fletcher") fletcherId = step.Id;
            if (!splitterUp || fletcherId == 0) return;
            fireArrowBeltTried = true;
            var path = RouteBelt(new Vec2(-15, 4), 0f, Vec2.Zero, new HashSet<int>(), fletcherId);
            if (path == null) { Log.Add($"t={st.Clock.Tick / 20,4}s no belt route for coal to the fletcher: no fire arrows tonight"); return; }
            var r = sim.Apply(new PlaceBelt(path));
            if (!r.Ok) { fireArrowBeltTried = !r.Reason.StartsWith("not_enough_"); return; }
            float len = 0;
            for (int k = 0; k + 1 < path.Count; k++) len += Vec2.Dist(path[k], path[k + 1]);
            flame.Steps.Add(new PlanStep { Command = new PlaceBelt(path), Id = r.Id, Done = true });
            Log.Add($"t={st.Clock.Tick / 20,4}s ghosts coming: coal belt of {len:0} m into the fletcher, which now makes fire arrows");
        }

        bool GhostsOn(int night)
        {
            var wave = new List<WaveEntry>();
            sim.WaveFor(night, wave, out _, out _);
            foreach (var w in wave) if (sim.Content.Tables.Enemies[w.Enemy].Ethereal) return true;
            return false;
        }

        // ----- a third lumber camp -----

        bool thirdCampDone;

        /// <summary>Once a third woods node is in the light, put a drill on it and belt its wood to the storehouse.</summary>
        void AddLumberCamp()
        {
            var st = sim.State;
            if (thirdCampDone || storehouseId == 0 || !PlanDone) return;
            int woodsKind = -1;
            for (int i = 0; i < 16; i++) if (st.NodeKindName(i) == "woods") { woodsKind = i; break; }
            if (woodsKind < 0) return;
            int camps = 0;
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s) || st.Buildings.Items[s].NodeSlot < 0) continue;
                if (st.Nodes.Items[st.Buildings.Items[s].NodeSlot].Kind == woodsKind) camps++;
            }
            if (camps >= 3) { thirdCampDone = true; return; }
            int best = -1;
            float bestD = float.MaxValue;
            for (int s = 0; s < st.Nodes.High; s++)
            {
                if (!st.Nodes.IsAlive(s)) continue;
                var n = st.Nodes.Items[s];
                if (n.Kind != woodsKind || n.OccupiedBy != 0 || n.Remaining < WorthMoving || !st.Fog.IsRevealed(n.Pos)) continue;
                float d = Vec2.DistSq(n.Pos, st.Hearthfire.Pos);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best < 0) return;
            var node = st.Nodes.Items[best];
            var spot = new Vec2((float)Math.Round(node.Pos.x), (float)Math.Round(node.Pos.y));
            int wood = st.ItemIndex("wood"), stone = st.ItemIndex("stone");
            if (st.PileByItem[stone] < 5) { lacking = "stone"; return; }
            var check = sim.Check(new PlaceBuilding("drill", spot, 0));
            if (!check.Ok) { if (check.Reason.StartsWith("not_enough_")) lacking = check.Reason.Substring(12); return; }
            var path = RouteBelt(spot, 1f, Vec2.Zero, new HashSet<int>(), storehouseId);
            if (path == null) { thirdCampDone = true; Log.Add($"t={st.Clock.Tick / 20,4}s no belt route from the woods at {spot} to the storehouse, no third camp"); return; }
            float length = 0;
            for (int k = 0; k + 1 < path.Count; k++) length += Vec2.Dist(path[k], path[k + 1]);
            if (st.PileByItem[wood] < 10 + length + 5) { lacking = "wood"; return; }
            var placed = sim.Apply(new PlaceBuilding("drill", spot, 0));
            if (!placed.Ok) return;
            var belt = sim.Apply(new PlaceBelt(path));
            Log.Add($"t={st.Clock.Tick / 20,4}s third lumber camp at {spot}, belt of {length:0} m to the storehouse {(belt.Ok ? "laid" : "refused: " + belt.Reason)}");
            var g = groups.Find(x => x.Name == "wood");
            g.Steps.Add(new PlanStep { Command = new PlaceBuilding("drill", spot, 0), Id = placed.Id, Done = true });
            g.Steps.Add(new PlanStep { Command = new PlaceBelt(path), Id = belt.Id, Done = belt.Ok });
            thirdCampDone = true;
        }
    }
}
