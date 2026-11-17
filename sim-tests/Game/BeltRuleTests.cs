using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, Yassine: "it was impossible to have non related belts next to each other if an input was around". His game, replayed from its log
    // (docs/playtest/replays/2026-11-12-belts-beside-a-junction-valley.jsonl): the mine at (7,34) feeds a belt west along y 34.5; he draws a belt
    // north up x 5.5 ending under that belt's first tile, then puts a junction there and redraws the mine's belt beside it.
    // The rule: a belt tile takes only from the side it was drawn from and never turns by itself; a game begun before 12 Nov keeps the old joins.
    [Trait("speed", "slow")]
    public class BeltRuleTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public BeltRuleTests() => Fixtures.UsePlanks();

        const int East = 1, South = 2;

        /// <summary>His game under the old rule (as he built it) up to switchAt, belt rule 2 from there (as when he resumes it), up to upToTick.</summary>
        static Hollowtide.Game.Sim Play(int upToTick, int switchAt)
        {
            var log = CommandLog.Read(File.ReadAllLines(Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", "2026-11-12-belts-beside-a-junction-valley.jsonl")));
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", Path.GetFileName(log.Map)));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), log.Seed, new SimOptions { MaxRing = log.Ring, CrowdSpacingScale = 1f });
            sim.World.LegacyBeltJoins = true;
            log.RulesOn(sim);                                                                     // begun before the 14 Nov rules
            sim.Apply(new DebugWaveMultiplier(0));   // 15 Nov: his layout without the nights (content's runners x3 broke it down before the belts under test)
            bool switched = false;
            foreach (var (tick, cmd) in log.Commands)
            {
                if (tick > upToTick) break;
                while (sim.TickCount < tick && sim.Outcome == Outcome.Running) sim.Tick();
                if (!switched && tick >= switchAt) { Assert.True(sim.Apply(new BeltRuleTwo()).Ok); switched = true; }
                sim.Apply(cmd);
            }
            Assert.Equal(Outcome.Running, sim.Outcome);
            for (int i = 0; i < 10; i++) sim.Tick();
            return sim;
        }

        static int InAt(Hollowtide.Game.Sim sim, Vec2 at)
        {
            var w = sim.World;
            for (int p = 0; p < w.BeltPieces.High; p++)
                if (w.BeltPieces.IsAlive(p) && Vec2.Dist(w.BeltPieces.Items[p].Pos, at) < 0.1f) return w.BeltPieces.Items[p].In;
            return -1;
        }

        [Fact]
        public void A_belt_ending_beside_the_mines_belt_does_not_turn_it_and_the_mine_keeps_feeding()
        {
            var sim = Play(12409, switchAt: 12409);                                               // resumed just before; his north belt now ends under the mine belt's first tile
            Assert.Equal(East, InAt(sim, new Vec2(5.5f, 34.5f)));                                 // it still takes from the mine
            sim.World.Buildings.TryResolve(1310756, out int ms);
            G.Run(sim, 20 * 6);
            Assert.NotEqual(StallReason.OutputFull, sim.World.Buildings.Items[ms].Stall);
        }

        [Fact]
        public void A_belt_drawn_from_the_mine_past_a_junction_takes_from_the_mine_not_the_junction()
        {
            var sim = Play(12596, switchAt: 12409);                                               // the junction at (5.5,33.5), the belt redrawn from (5.5,34.5) west
            Assert.Equal(East, InAt(sim, new Vec2(5.5f, 34.5f)));
        }

        [Fact]
        public void An_old_game_resumed_keeps_its_old_joins_and_belts_laid_after_follow_the_new_rule()
        {
            var lines = File.ReadAllLines(Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays", "2026-11-12-belts-beside-a-junction-valley.jsonl"));
            var log = CommandLog.Read(lines);
            Assert.True(log.LegacyBelts);                                                         // no build stamp: begun before 12 Nov
            // His game as saved just after the north belt (tick 12409), resumed on this build.
            var cut = lines.Where(l => !l.Contains("\"tick\"") || int.Parse(l.Split(':')[1].Split(',')[0]) <= 12409).ToArray();
            cut = cut.Take(1).Concat(new[] { "{\"tick\":0,\"cmd\":\"DebugWaveMultiplier\",\"args\":{\"Multiplier\":0}}" }).Concat(cut.Skip(1)).ToArray();   // 15 Nov: without the nights, as Play
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", Path.GetFileName(log.Map)));
            var sim = Hollowtide.Game.Sim.Resume(map, G.RealContent(), string.Join("\n", cut) + "\n", new SimOptions { CrowdSpacingScale = 1f });
            G.Run(sim, 10);
            Assert.Equal(South, InAt(sim, new Vec2(5.5f, 34.5f)));                                // the join it had under the old rule stays
            Assert.Contains("BeltRuleTwo", sim.SaveText());                                       // belt rule 2 from this tick, in its log
            // What he did next: a junction under it, the mine's belt redrawn west from (5.5,34.5). The new tile takes from the mine.
            Assert.True(sim.Apply(new Remove(sim.World.BeltPieces.Items[Enumerable.Range(0, sim.World.BeltPieces.High).First(p => sim.World.BeltPieces.IsAlive(p) && Vec2.Dist(sim.World.BeltPieces.Items[p].Pos, new Vec2(5.5f, 34.5f)) < 0.1f)].Id)).Ok);
            G.Run(sim, 20 * 3);
            sim.Apply(new DebugGive("wood", 200));                                                // 17 Nov, rules 24: his planks no longer pay for it
            Assert.True(sim.Apply(new PlaceBuilding("belt_junction", new Vec2(5.5f, 33.5f), 0)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { new Vec2(5.5f, 34.5f), new Vec2(4.5f, 34.5f) })).Ok);
            G.Run(sim, 10);
            Assert.Equal(East, InAt(sim, new Vec2(5.5f, 34.5f)));
            // And a later resume of that log does the same: old joins up to the BeltRuleTwo line, the new rule after it.
            var again = Hollowtide.Game.Sim.Resume(map, G.RealContent(), sim.SaveText(), new SimOptions { CrowdSpacingScale = 1f });
            G.Run(again, 10);
            Assert.Equal(East, InAt(again, new Vec2(5.5f, 34.5f)));
            Assert.Equal(1, again.SaveText().Split('\n').Count(l => l.Contains("BeltRuleTwo")));     // written once
        }
    }
}
