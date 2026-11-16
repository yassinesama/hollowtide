using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.UI;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.UI.Check
{
    // His case 21 (14 Nov, valley seed 2, tick 19938) on the real sim, the same BeltGesture his mouse runs: the stair from the
    // unloader along the head of his old line must stop before it and say where. World's smoke checks the same through Unity;
    // this one runs in make ui-check, so a sim or UI change that breaks it shows here first (16 Nov, it went red only in the smoke).
    public class HisCase21Tests
    {
        readonly ITestOutputHelper output;
        public HisCase21Tests(ITestOutputHelper output) { this.output = output; }

        static string Repo
        {
            get
            {
                var d = new DirectoryInfo(System.AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim", "Core"))) d = d.Parent;
                return d.FullName;
            }
        }

        // His logged game rebuilt up to the tick the way sim's HisBuildsTests.Play does (16 Nov, sim): frozen content and map with
        // planks, his own rules level, the fire kept lit, no waves (a replay's fights part from his), rules level `rules` from rulesFrom.
        internal static (Hollowtide.Game.Sim sim, CommandLog.Log log) UpTo(string logName, int beforeTick, int rules, int rulesFrom)
        {
            Refused.Clear();
            string repo = Repo, content = Path.Combine(repo, "sim-tests", "fixtures", "content-planks");
            var log = CommandLog.Read(File.ReadAllLines(Path.Combine(repo, "docs", "playtest", "replays", logName)));
            var map = MapData.FromFile(Path.Combine(content, "maps", Path.GetFileName(log.Map)));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(content), log.Seed, new SimOptions { MaxRing = log.Ring, CrowdSpacingScale = 1f, FireCannotGoOut = true });
            log.RulesOn(sim);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0)).Ok);
            foreach (var (tick, cmd) in log.Commands)
            {
                if (tick >= beforeTick) break;
                if (tick >= rulesFrom) sim.World.Rules = rules;
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running) sim.Tick();
                var applied = sim.Apply(cmd);
                if (!applied.Ok) Refused.Add($"{tick} {cmd.GetType().Name} {applied.Reason}");
            }
            while (sim.TickCount < beforeTick - 1 && sim.Outcome == Outcome.Running) sim.Tick();
            sim.World.Rules = rules;
            return (sim, log);
        }
        internal static readonly List<string> Refused = new List<string>();

        // BeltGesture's questions answered by the sim directly, as the bridge does through RealSim.
        internal sealed class SimAnswers : IBeltAnswers
        {
            readonly Hollowtide.Game.Sim sim;
            public SimAnswers(Hollowtide.Game.Sim sim) { this.sim = sim; }
            static Vec2 V((float x, float y) p) => new Vec2(p.x, p.y);
            public readonly List<string> asked = new List<string>();

            public BeltCheck Check(List<(float x, float y)> points, int pressedOn, int releasedOn)
            {
                var r = sim.Check(new PlaceBelt(points.Select(V).ToList()) { PressedOn = pressedOn, ReleasedOn = releasedOn });
                var c = new BeltCheck { known = true, ok = r.Ok, reason = r.Reason };
                if (r.LineTiles != null) foreach (var t in r.LineTiles) c.tiles.Add(((t.Pos.x, t.Pos.y), t.Status));
                var one = r.RefusedAt ?? r.CrossAt;
                if (one.HasValue) c.at = (one.Value.x, one.Value.y);
                if (r.Points != null) c.laid = r.Points.Select(p => (p.x, p.y)).ToList();
                asked.Add($"{(r.Ok ? "ok" : "no " + r.Reason)}: {string.Join(" ", points.Select(p => $"({p.x},{p.y})"))}");
                return c;
            }
            List<BeltPort> Ports(List<World.BeltPort> ports) => ports.Select(p => new BeltPort { tile = (p.Tile.x, p.Tile.y), side = p.Side, taken = p.Taken }).ToList();
            public List<BeltPort> Inputs(int building) => Ports(sim.Inputs(building));
            public List<BeltPort> Outputs(int building) => Ports(sim.Outputs(building));
            static bool Route(Hollowtide.Game.Sim.BeltRoute r, List<(float x, float y)> into, out string why)
            {
                into.Clear(); why = r.Reason;
                if (r.Points != null) foreach (var p in r.Points) into.Add((p.x, p.y));
                return r.Ok;
            }
            public bool RouteIn((float x, float y) from, int building, int port, List<(float x, float y)> into, out string why) => Route(sim.RouteIn(V(from), building, port), into, out why);
            public bool RouteOut(int building, (float x, float y) to, int port, List<(float x, float y)> into, out string why) => Route(sim.RouteOut(building, V(to), port), into, out why);
            public bool RouteBelt(int a, int b, int o, int i, List<(float x, float y)> into, out string why) => Route(sim.RouteBelt(a, b, o, i), into, out why);
            public bool RoutePoints((float x, float y) a, (float x, float y) b, List<(float x, float y)> into, out string why)
            {
                var r = sim.RouteBeltPoints(V(a), V(b));
                into.Clear(); why = r.Reason;
                if (r.Points != null) foreach (var p in r.Points) into.Add((p.x, p.y));
                return r.Ok;
            }
            public int BuildingAt((float x, float y) at)
            {
                int cell = sim.World.Grid.CellOf(V(at));
                if (cell < 0) return 0;
                int slot = sim.World.BuildingOn(cell);
                return slot >= 0 ? sim.World.Buildings.Items[slot].Id : 0;
            }
            public bool BeltOn((float x, float y) at)
            {
                int cell = sim.World.Grid.CellOf(V(at));
                return cell >= 0 && sim.World.TileOut(cell) >= 0;
            }
            public bool Near((float x, float y) at, float metres)
            {
                for (float dx = -metres; dx <= metres + 0.01f; dx += 1f)
                    for (float dy = -metres; dy <= metres + 0.01f; dy += 1f)
                    {
                        int cell = sim.World.Grid.CellOf(new Vec2(at.x + dx, at.y + dy));
                        if (cell >= 0 && !sim.World.TileEmpty(cell)) return true;
                    }
                return false;
            }
        }

        // The building's centre, as the smoke presses on it.
        static (float x, float y) PosOf(Hollowtide.Game.Sim sim, int id)
        {
            if (!sim.World.Buildings.TryResolve(id, out int slot)) return (float.NaN, float.NaN);
            var b = sim.World.Buildings.Items[slot];
            return (b.Pos.x, b.Pos.y);
        }

        [Fact]
        public void His_case_21_stops_before_his_old_line_and_says_so()
        {
            const int tick = 19938;
            var (sim, log) = UpTo("2026-11-14-mine-corner-valley.jsonl", tick, World.RulesNow, 19000);
            var belt = log.Commands.First(c => c.tick == tick).cmd as PlaceBelt;
            Assert.NotNull(belt);
            // His game must still build his layout, or the drag below means nothing: on the wood only content it did not
            // (16 Nov, every early build refused not_enough_wood and the unloader he pressed on was never there).
            output.WriteLine($"{Refused.Count} refused: {string.Join("; ", Refused.Take(12))}");
            output.WriteLine("unloaders: " + string.Join(",", Enumerable.Range(0, sim.World.Buildings.Items.Length).Where(i => sim.World.Buildings.Items[i].Id != 0 && sim.Content.Tables.Buildings[sim.World.Buildings.Items[i].Kind].Name == "unloader").Select(i => sim.World.Buildings.Items[i].Id + "@" + sim.World.Buildings.Items[i].Pos.x + "," + sim.World.Buildings.Items[i].Pos.y)));
            Assert.True(Refused.Count < 60, $"{Refused.Count} of his commands refused on the way, first: {string.Join("; ", Refused.Take(3))}");
            int oldTiles = sim.State.BeltTiles.Count(t => System.Math.Abs(t.Pos.y - 14.5f) < 0.01f && t.Pos.x <= -3f && t.Pos.x >= -13f && !t.Bridge);
            Assert.True(oldTiles >= 7, $"his old line has {oldTiles} tiles, wanted 7 or more");
            Assert.False(float.IsNaN(PosOf(sim, belt.PressedOn ?? 0).x), $"building {belt.PressedOn} he pressed on is not there");
            var answers = new SimAnswers(sim);
            var g = new BeltGesture(1f, answers);
            var stops = new List<(float x, float y)>();
            int pressed = belt.PressedOn ?? 0;
            if (pressed != 0) stops.Add(PosOf(sim, pressed));
            foreach (var p in belt.Points) stops.Add((p.x, p.y));
            // Pressed on the tile centre under the pointer, as PlacementTool snaps it (SnapPoint).
            (float x, float y) Snap((float x, float y) p) => ((float)System.Math.Floor(p.x) + 0.5f, (float)System.Math.Floor(p.y) + 0.5f);
            g.Press(Snap(stops[0]), pressed);
            for (int i = 1; i < stops.Count; i++)
            {
                var a = stops[i - 1]; var b = stops[i];
                float len = System.Math.Abs(b.x - a.x) + System.Math.Abs(b.y - a.y);
                int n = System.Math.Max(1, (int)System.Math.Ceiling(len * 2f));
                for (int s = 1; s <= n; s++)
                {
                    var q = (a.x + (b.x - a.x) * s / n, a.y + (b.y - a.y) * s / n);
                    g.Move(q, answers.BuildingAt(q));
                }
            }
            var line = g.Line();
            foreach (var x in answers.asked.Skip(System.Math.Max(0, answers.asked.Count - 6))) output.WriteLine(x);
            output.WriteLine($"line: {line?.how} refusal {line?.refusal} points {string.Join(" ", line?.points.Select(p => $"({p.x},{p.y})") ?? new string[0])}; stopped before {g.StoppedBefore}");
            Assert.True(g.StoppedBefore.HasValue, $"no stop: {line?.how}, refusal {line?.refusal}");
        }
    }
}
