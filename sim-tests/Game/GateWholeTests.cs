using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov, rules 47 (his abbey run 23:06, tick 25088: a gate drawn right to left into his Ironbound line came out as one gate piece and two
    /// iron pieces): each of its three pieces paid the whole gate's price, he had iron for one, and the line laid what it could.
    /// Now each piece pays its share, and a gate is laid whole or refused with a reason, whichever way it is drawn and whatever wall it goes into.
    /// </summary>
    public class GateWholeTests
    {
        readonly ITestOutputHelper output;
        public GateWholeTests(ITestOutputHelper o) { output = o; }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        static string[] Line(Hollowtide.Game.Sim sim, float y, float x0, float x1)
        {
            var w = sim.World; var t = sim.Content.Tables;
            return Enumerable.Range(0, w.Walls.High).Where(q => w.Walls.IsAlive(q) && System.Math.Abs(w.Walls.items[q].From.y - y) < 0.01f && System.Math.Abs(w.Walls.items[q].To.y - y) < 0.01f)
                .Select(q => w.Walls.items[q]).Where(p => System.Math.Min(p.From.x, p.To.x) >= x0 - 0.01f && System.Math.Max(p.From.x, p.To.x) <= x1 + 0.01f)
                .OrderBy(p => System.Math.Min(p.From.x, p.To.x)).Select(p => t.Walls[p.Kind].Name).ToArray();
        }

        string[] HisGate(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-18-230639-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-230639-abbey.23350.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = System.Math.Min(rules, World.RulesNoPlacedGates - 1);   // 19 Nov night: gates are drawn here; from rules 62 MakeGate makes them (MakeGateTests)
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-230639-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            while (sim.TickCount <= 25088 && sim.State.Outcome == Outcome.Running)
            {
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                int was = sim.TickCount;
                sim.Tick();
                if (sim.TickCount == was) break;
            }
            var line = Line(sim, -37, 18, 21);
            output.WriteLine($"rules {rules}, his gate from (21, -37) to (18, -37): {string.Join(", ", line)}");
            return line;
        }

        [Fact]
        public void His_gate_into_his_ironbound_line_comes_out_whole()
        {
            var old = HisGate(World.RulesWholeGate - 1);
            Assert.Equal(1, old.Count(n => n == "gate_reinforced"));
            var now = HisGate(World.RulesNow);
            Assert.Equal(new[] { "gate_reinforced", "gate_reinforced", "gate_reinforced" }, now);
        }

        [Theory]
        [InlineData("palisade", true)]
        [InlineData("palisade", false)]
        [InlineData("plank", true)]
        [InlineData("plank", false)]
        [InlineData("stone", true)]
        [InlineData("stone", false)]
        [InlineData("reinforced", true)]
        [InlineData("reinforced", false)]
        public void A_gate_into_any_wall_either_way_is_whole_or_refused(string wall, bool rightToLeft)
        {
            foreach (bool rich in new[] { true, false })
            {
                var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true };
                var sim = G.New(o: o);   // 19 Nov night, rules 62: gates are made from a wall (MakeGate), no longer drawn
                Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
                foreach (var item in new[] { "wood", "plank", "block", "iron" }) Assert.True(sim.Apply(new DebugGive(item, 5000)).Ok);
                var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(sim.World.Grid.CellSize * 0.5f, sim.World.Grid.CellSize * 0.5f);
                float s = sim.World.Grid.CellSize, y = h.y + 6 * s;
                var put = sim.Apply(new PlaceWall(new Vec2(h.x - 4 * s, y), new Vec2(h.x + 4 * s, y), wall));
                Assert.True(put.Ok, put.ToString());
                G.Run(sim, 20 * 60);
                var before = Line(sim, y, h.x - 4 * s, h.x + 4 * s);
                Assert.All(before, n => Assert.Equal(wall, n));
                if (!rich)
                    for (int i = 0; i < sim.Content.Tables.Items.Count; i++)
                    {
                        int have = sim.World.PileOf(i);
                        if (have > 0) sim.World.AddToPile(i, -have, 0, h);
                    }
                // Picked at the last piece of the line, the gate grows back the other way (right to left); at the first, forward.
                float px = rightToLeft ? h.x + 3.5f * s : h.x - 3.5f * s;
                int picked = 0;
                for (int q = 0; q < sim.World.Walls.High; q++)
                    if (sim.World.Walls.IsAlive(q) && System.Math.Abs((sim.World.Walls.items[q].From.x + sim.World.Walls.items[q].To.x) * 0.5f - px) < 0.01f && System.Math.Abs(sim.World.Walls.items[q].From.y - y) < 0.01f) picked = sim.World.Walls.items[q].Id;
                Assert.True(picked != 0, "the end piece");
                var r = sim.Apply(new MakeGate(picked));
                var gate = Line(sim, y, h.x - 4 * s, h.x + 4 * s);
                output.WriteLine($"{wall}, {(rightToLeft ? "from the east end" : "from the west end")}, {(rich ? "rich" : "poor")}: {r} -> {string.Join(", ", gate)}");
                int gates = gate.Count(n => sim.Content.Tables.Walls[sim.Content.Tables.FindWall(n)].BeltsCross);
                Assert.Equal(8, gate.Length);   // never a hole
                Assert.True(gates == 0 || gates == 3, $"a gate of {gates} pieces");
                bool free = r.Ok && (r.Cost == null || r.Cost.Count == 0);
                Assert.Equal(rich || free, r.Ok);
                Assert.Equal(rich || free ? 3 : 0, gates);
                if (!rich) Assert.False(string.IsNullOrEmpty(r.Reason));
            }
        }
    }
}
