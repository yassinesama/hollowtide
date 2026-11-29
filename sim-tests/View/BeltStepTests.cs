#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Hollowtide.View;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.View
{
    /// <summary>
    /// FTT-437 (his words 27 Nov: "no teleport, disappearing", checked by the rules in seconds instead of minutes in the beltwatch scene). The
    /// drawing puts each belt item between where the rules' picture says it was one tick ago and where it is now (BeltRenderer), so a belt item
    /// can only jump on screen when the picture itself steps. On the busy abbey base beltwatch builds (a storehouse, a camp, mines, refiners,
    /// a fishery, wood sent into the forge, every belt piece on a belt), built here through the rules' own commands, every tick of a few
    /// thousand: no item moves more than 0.6 m in a tick (beltwatch's RulesJumped); an item's "one tick ago" place is a place an item had one
    /// tick ago, unless it has just appeared; and an item only appears or vanishes beside a building (a belt end at a maker or a store, a belt
    /// piece, a hand-over).
    /// </summary>
    public class BeltStepTests
    {
        readonly ITestOutputHelper output;
        public BeltStepTests(ITestOutputHelper o) { output = o; }

        const float MostStep = 0.6f;     // beltwatch's RulesJumped: more than this in one tick is a jump
        const float Same = 0.001f;       // the picture copies the last place, so a continuing item matches it to the float
        const float BesideBuilding = 1.5f;   // past a building's half width: where its belt ends and hand-overs are

        static Hollowtide.Game.Sim Abbey()
        {
            var map = MapData.FromJson(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json")), "maps/abbey");
            var sim = G.Rich(5, map: map);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone", "copper", "coal" }) sim.Apply(new DebugGive(item, 5000));
            return sim;
        }

        /// <summary>A building at the first accepted spot of a ring round pos (beltwatch's StandNear); its id, or -1.</summary>
        static int StandNear(Hollowtide.Game.Sim sim, string kind, Vec2 pos, out Vec2 at)
        {
            var rings = new[] { (0, 0), (4, 0), (-4, 0), (0, 4), (0, -4), (8, 0), (-8, 0), (0, 8), (0, -8), (8, 8), (-8, -8), (8, -8), (-8, 8) };
            foreach (var (dx, dy) in rings)
            {
                at = new Vec2(MathF.Floor(pos.x + dx) + 0.5f, MathF.Floor(pos.y + dy) + 0.5f);
                var r = sim.Apply(new PlaceBuilding(kind, at, 0));
                if (r.Ok) return r.Id;
            }
            at = pos;
            return -1;
        }

        /// <summary>A belt along the game's own router; its points, or null when there is no route or the rules refused it.</summary>
        static List<Vec2>? Link(Hollowtide.Game.Sim sim, int from, int to, List<string> log, string label)
        {
            if (from < 0 || to < 0) return null;
            var route = sim.RouteBelt(from, to);
            if (!route.Ok) { log.Add($"{label}: no route ({route.Reason})"); return null; }
            var points = route.Points.ToList();
            var r = sim.Apply(new PlaceBelt(points));
            log.Add($"{label}: {points.Count} points, {(r.Ok ? "ok" : r.ToString())}");
            return r.Ok ? points : null;
        }

        /// <summary>Beltwatch's busy base (Parade.BeltWatch.cs BuildBusyBase), through the rules' commands. Returns what stands.</summary>
        static List<string> BuildBusyBase(Hollowtide.Game.Sim sim, List<string> log)
        {
            var built = new List<string>();
            var st = sim.State;
            var hearth = st.Hearthfire.Pos;
            int store = StandNear(sim, "storehouse", hearth + new Vec2(0f, -14f), out var sat);
            Assert.True(store >= 0, "the base has its storehouse");
            built.Add("storehouse");
            var lines = new List<List<Vec2>>();
            var plan = new (string gatherer, Func<string, bool> node, string? refiner)[]
            {
                ("lumber_camp", k => k == "woods", "sawmill"),
                ("mine", k => k != "woods" && k != "pond" && (k.Contains("stone") || k.Contains("rock") || k == "quarry"), "mason"),
                ("mine", k => k.Contains("iron"), "forge"),
                ("fishery", k => k == "pond", null),
            };
            int slot = 0; var ids = new Dictionary<string, int>();
            foreach (var step in plan)
            {
                var spots = new List<Vec2>();
                for (int s = 0; s < st.Nodes.High; s++)
                    if (st.Nodes.IsAlive(s) && st.Nodes.Items[s].Kind >= 0 && step.node(st.NodeKindName(st.Nodes.Items[s].Kind))) spots.Add(st.Nodes.Items[s].Pos);
                int g = -1; Vec2 gat = default;
                foreach (var p in spots.OrderBy(p => Vec2.Dist(p, sat)).Take(12))
                {
                    if (Vec2.Dist(p, hearth) < 7f) continue;
                    if (Hollowtide.Sim.Tests.Game.G.SpotAt(sim, step.gatherer, p) is not Vec2 spot) continue;   // from rules 156 a camp or mine stands beside its node
                    var r = sim.Apply(new PlaceBuilding(step.gatherer, spot, 0));
                    if (r.Ok) { g = r.Id; gat = spot; break; }
                }
                log.Add($"{step.gatherer} on {spots.Count} candidate nodes: id {g}");
                if (g < 0) continue;
                built.Add(step.gatherer); ids[step.gatherer] = g;
                if (step.refiner == null) { var l = Link(sim, g, store, log, step.gatherer + " to storehouse"); if (l != null) lines.Add(l); continue; }
                var between = new Vec2((gat.x + sat.x) / 2f + (slot++ % 2 == 0 ? -6f : 6f), (gat.y + sat.y) / 2f);
                int rf = StandNear(sim, step.refiner, between, out _);
                if (rf < 0) { var l = Link(sim, g, store, log, step.gatherer + " to storehouse"); if (l != null) lines.Add(l); continue; }
                built.Add(step.refiner); ids[step.refiner] = rf;
                var a = Link(sim, g, rf, log, step.gatherer + " to " + step.refiner); if (a != null) lines.Add(a);
                var b = Link(sim, rf, store, log, step.refiner + " to storehouse"); if (b != null) lines.Add(b);
            }
            if (ids.TryGetValue("lumber_camp", out int camp) && ids.TryGetValue("forge", out int forge)) { var l = Link(sim, camp, forge, log, "wood into the forge"); if (l != null) lines.Add(l); }
            lines.RemoveAll(l => l.Count < 3);                                                     // a piece stands on a middle point
            var pieces = new[] { "belt_junction", "belt_merge", "belt_gate", "belt_filter", "belt_overflow", "belt_elevator" };
            for (int i = 0; i < pieces.Length && lines.Count > 0; i++)
            {
                var line = lines[i % lines.Count];
                int at = Math.Clamp(line.Count / 2 + (i / lines.Count) * 2, 1, line.Count - 2);
                var r = sim.Apply(new PlaceBuilding(pieces[i], line[at], 0));
                log.Add($"{pieces[i]} on a belt at {line[at]}: {(r.Ok ? "ok" : r.ToString())}");
                if (r.Ok) built.Add(pieces[i]);
            }
            return built;
        }

        /// <summary>What the watch found over a game: steps, places looked at, and the first few faults in words.</summary>
        sealed class Watch
        {
            public int Looked, Jumps, LostPrev, Appeared, Vanished, MostItems;
            public float Biggest;
            public readonly List<string> Faults = new List<string>();
            public int FaultCount => Jumps + LostPrev + Appeared + Vanished;
            public void Fault(string what) { if (Faults.Count < 12) Faults.Add(what); }
        }

        /// <summary>True when (x, y) is beside a building of the picture: within its half width plus BesideBuilding of its centre on both axes.</summary>
        static bool BesideABuilding(RenderSnapshot s, float x, float y)
        {
            for (int b = 0; b < s.BuildingCount; b++)
            {
                float reach = s.BuildingHalf[b] + BesideBuilding;
                if (MathF.Abs(x - s.BuildingX[b]) <= reach && MathF.Abs(y - s.BuildingY[b]) <= reach) return true;
            }
            return false;
        }

        static bool AnyAt(float[] xs, float[] ys, int count, float x, float y)
        {
            for (int j = 0; j < count; j++) if (MathF.Abs(xs[j] - x) <= Same && MathF.Abs(ys[j] - y) <= Same) return true;
            return false;
        }

        /// <summary>Plays the base this many ticks and watches every belt item of the rules' picture. plant: a tick at which one item is moved this far (the red proof).</summary>
        static Watch Play(Hollowtide.Game.Sim sim, int ticks, int plantTick = -1, float plant = 0f)
        {
            var snap = new RenderSnapshot(Caps.Default(false));
            var filler = new SnapshotFiller(sim);
            int cap = snap.ItemX.Length;
            float[] oldX = new float[cap], oldY = new float[cap];
            int oldCount = -1;
            var w = new Watch();
            for (int t = 0; t < ticks; t++)
            {
                sim.Tick();
                filler.Fill(snap);
                if (t == plantTick && snap.BeltItemCount > 0) snap.ItemX[0] += plant;
                int n = snap.BeltItemCount;
                w.MostItems = Math.Max(w.MostItems, n);
                if (oldCount >= 0)
                {
                    for (int i = 0; i < n; i++)
                    {
                        w.Looked++;
                        float x = snap.ItemX[i], y = snap.ItemY[i], px = snap.ItemPrevX[i], py = snap.ItemPrevY[i];
                        float step = MathF.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                        w.Biggest = Math.Max(w.Biggest, step);
                        if (step > MostStep) { w.Jumps++; w.Fault($"tick {sim.TickCount}: an item stepped {step:0.00} m to ({x:0.0}, {y:0.0})"); }
                        if (AnyAt(oldX, oldY, oldCount, px, py)) continue;
                        // No item stood at its "one tick ago" place: it has just come onto the belts, which only happens at a building.
                        if (BesideABuilding(snap, x, y)) continue;
                        w.Appeared++; w.Fault($"tick {sim.TickCount}: an item appeared at ({x:0.0}, {y:0.0}), away from every building");
                    }
                    for (int j = 0; j < oldCount; j++)
                    {
                        if (AnyAt(snap.ItemPrevX, snap.ItemPrevY, n, oldX[j], oldY[j])) continue;
                        if (BesideABuilding(snap, oldX[j], oldY[j])) continue;
                        w.Vanished++; w.Fault($"tick {sim.TickCount}: an item at ({oldX[j]:0.0}, {oldY[j]:0.0}) vanished, away from every building");
                    }
                }
                Array.Copy(snap.ItemX, oldX, n); Array.Copy(snap.ItemY, oldY, n); oldCount = n;
            }
            return w;
        }

        const int Ticks = 20 * 300;   // five minutes of game

        [Fact]
        public void On_the_busy_abbey_base_no_belt_item_jumps_appears_or_vanishes_away_from_a_building()
        {
            var sim = Abbey();
            var log = new List<string>();
            var built = BuildBusyBase(sim, log);
            foreach (var l in log) output.WriteLine(l);
            Assert.Contains("lumber_camp", built);
            Assert.Contains(built, k => k.StartsWith("belt_"));
            var w = Play(sim, Ticks);
            output.WriteLine($"built {string.Join(", ", built)}; {w.Looked} item looks, up to {w.MostItems} items at once, largest step {w.Biggest:0.00} m");
            foreach (var f in w.Faults) output.WriteLine(f);
            Assert.True(w.MostItems >= 10, $"the belts are busy: up to {w.MostItems} items");
            Assert.True(w.FaultCount == 0, $"{w.Jumps} jumps, {w.Appeared} appeared and {w.Vanished} vanished away from a building: {string.Join("; ", w.Faults)}");
        }

        [Fact]
        public void The_watch_catches_one_item_moved_past_the_step_limit()
        {
            // The planted step beltwatch's RulesJumped test is armed with: one item moved 0.7 m in the picture for one tick is a fault, the rest of the game is not.
            var sim = Abbey();
            BuildBusyBase(sim, new List<string>());
            var w = Play(sim, 20 * 60, plantTick: 20 * 50, plant: 0.7f);
            Assert.True(w.Jumps >= 1, $"the planted 0.7 m step is caught: {w.Jumps} jumps");
        }
    }
}
