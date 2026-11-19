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

    }
}
