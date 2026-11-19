using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov, rules 38 (Yassine, his abbey run 20:21: three oxen came and none charged; "It should be the first thing they do as soon as they
    /// see a wall at range"): an ox never lands a plain blow on a wall while its charge is ready.
    /// </summary>
    public class OxFirstTests
    {
        readonly ITestOutputHelper output;
        public OxFirstTests(ITestOutputHelper o) { output = o; }

        /// <summary>Plain blows an ox lands on a wall piece with its charge ready, and its charges, from these events.</summary>
        static void Count(Hollowtide.Game.Sim sim, IEnumerable<SimEvent> evs, ref int readyBlows, ref int charges)
        {
            var w = sim.World;
            foreach (var ev in evs)
            {
                if (ev.Type == CoreEvents.ChargeStarted) charges++;
                if (ev.Type != CoreEvents.EnemyStruck || !w.Walls.TryResolve(ev.Other, out _)) continue;
                if (!w.Enemies.TryResolve(ev.Id, out int s)) continue;
                var k = sim.Content.Tables.Enemies[w.Enemies.kind[s]];
                if (k.ChargeWithin <= 0 || k.ChargeDamage <= 0) continue;
                if (w.Enemies.abilityIn[s] <= 0 && w.Enemies.chargeLeft[s] <= 0 && w.Enemies.backLeft[s] <= 0) readyBlows++;
            }
        }

        static string Replays => Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");

        (int readyBlows, int charges) His(int rules)
        {
            string content = Path.Combine(Replays, "2026-11-18-202145-abbey-content");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), File.ReadAllBytes(Path.Combine(Replays, "2026-11-18-202145-abbey.8731.state")), new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            sim.World.MarkFlowDirty();
            var cmds = CommandLog.Read(File.ReadAllLines(Path.Combine(Replays, "2026-11-18-202145-abbey.jsonl"))).Commands;
            int next = 0;
            while (next < cmds.Count && cmds[next].tick < sim.TickCount) next++;
            int end = cmds[cmds.Count - 1].tick + 20 * 60;
            int ready = 0, charges = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (sim.TickCount < end && sim.State.Outcome == Outcome.Running)
            {
                Assert.True(clock.Elapsed.TotalSeconds < 240, $"rules {rules}: stuck at tick {sim.TickCount}");
                while (next < cmds.Count && cmds[next].tick <= sim.TickCount) sim.Apply(cmds[next++].cmd);
                int was = sim.TickCount;
                var evs = sim.Tick().ToArray();
                if (sim.TickCount == was) break;   // the game waits for the player: the replay has gone its own way
                Count(sim, evs, ref ready, ref charges);
            }
            output.WriteLine($"his run, rules {rules}: plain blows on walls with the charge ready {ready}, charges {charges}");
            return (ready, charges);
        }

        [Fact]
        public void His_oxen_charge_the_walls_they_meet()
        {
            var old = His(World.RulesOxFirst - 1);
            Assert.True(old.readyBlows >= 10, "before, three oxen stood hitting his palisade with their charge ready");
            var now = His(World.RulesNow);
            Assert.Equal(0, now.readyBlows);
            Assert.True(now.charges > old.charges, $"{now.charges} charges, {old.charges} before");
        }

        (int ready, int charges) ShortPalisade(int rules)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 5000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            var line = sim.Apply(new PlaceWall(h + new Vec2(-6, 14), h + new Vec2(0, 14), "palisade"));   // 6 m, open at its east end (world's oxcharge scene)
            Assert.True(line.Ok, line.ToString());
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("rift_ox", h + new Vec2(-3, 34), 1, 1f)).Ok);
            int ready = 0, charges = 0;
            for (int k = 0; k < 60; k++) Count(sim, G.Run(sim, 20), ref ready, ref charges);
            output.WriteLine($"rules {rules}, a 6 m palisade open at its east end: plain blows with the charge ready {ready}, charges {charges}");
            return (ready, charges);
        }

        [Fact]
        public void An_ox_at_a_short_palisade_never_strikes_it_plain_with_its_charge_ready()
        {
            ShortPalisade(World.RulesNoPlainBlow - 1);
            Assert.Equal(0, ShortPalisade(World.RulesNow).ready);
        }

        [Fact]
        public void An_ox_and_one_palisade_it_charges_and_never_strikes_it_plain_with_its_charge_ready()
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 5000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            var line = sim.Apply(new PlaceWall(h + new Vec2(-24, 14), h + new Vec2(24, 14), "palisade"));   // one line across its way (rules 44: a short stub it walks round is not charged)
            Assert.True(line.Ok, line.ToString());
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("rift_ox", h + new Vec2(0, 34), 1, 1f)).Ok);
            int ready = 0, charges = 0;
            for (int k = 0; k < 60; k++) Count(sim, G.Run(sim, 20), ref ready, ref charges);
            output.WriteLine($"one palisade: plain blows with the charge ready {ready}, charges {charges}");
            Assert.Equal(0, ready);
            Assert.True(charges > 0, "it charges the line in its way");
        }
    }
}
