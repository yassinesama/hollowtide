using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// His reports from the abbey (16 Nov on), each from his own game with the result he wanted, run under the rules before the fix (red) and today's.
    /// His game: docs/playtest/replays/2026-11-16-overflow-new-belt-abbey.jsonl, resumed from its tick 5297 save beside it.
    /// </summary>
    public class HisAbbeyTests
    {
        const string Log = "2026-11-16-overflow-new-belt-abbey.jsonl", State = "2026-11-16-overflow-new-belt-abbey.5297.state";

        /// <summary>His game from its 5297 save, his commands to the one at lastTick included, under the rules given from the save on.</summary>
        static Hollowtide.Game.Sim Play(int lastTick, int rules)
        {
            string dir = Path.Combine(Fixtures.RepoRoot, "docs", "playtest", "replays");
            var bytes = File.ReadAllBytes(Path.Combine(dir, State));
            int at = 0;
            for (int i = 0; i + 4 <= bytes.Length && i < 256; i++)
                if (bytes[i] == (byte)'H' && bytes[i + 1] == (byte)'T' && bytes[i + 2] == (byte)'S' && bytes[i + 3] == (byte)'1') { at = i; break; }
            bytes = bytes.Skip(at).ToArray();
            // The content of his game (content just before e312358 made the abbey endless), frozen: a save holds to the content it was made with.
            string content = Path.Combine(Fixtures.RepoRoot, "sim-tests", "fixtures", "content-abbey-1559");
            var map = MapData.FromFile(Path.Combine(content, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.ResumeState(map, ContentSet.FromDirectory(content), bytes, new SimOptions { CrowdSpacingScale = 1f });
            sim.World.Rules = rules;
            var log = CommandLog.Read(File.ReadAllLines(Path.Combine(dir, Log)));
            foreach (var (tick, cmd) in log.Commands)
            {
                if (tick < sim.TickCount) continue;
                if (tick > lastTick) break;
                while (sim.TickCount < tick) sim.Tick();
                sim.Apply(cmd);
            }
            for (int t = 0; t < 20 * 3; t++) sim.Tick();
            return sim;
        }

        /// <summary>
        /// Case 29 (16 Nov, build 15:59): "There is something wrong with the overflow junction I put, it doesn't know about that new belt I created back
        /// to the main base." His overflow at (-13.5,-1.5), turned 90 (its front west, fed from the south), and at tick 6782 a line drawn from the
        /// tile north of it, east at once, then on to the fire; pressed on nothing. Wanted: the overflow spills into that line. Under rules 15 its
        /// first tile, which turns, was fed only when it ran straight away from the overflow, and an overflow dropped on a belt was never marked as
        /// his, so no line drawn beside it was fed at all.
        /// </summary>
        [Theory]
        [InlineData(World.RulesRampOnly, false)]
        [InlineData(World.RulesNow, true)]
        public void An_overflow_spills_into_a_line_that_begins_beside_it_and_turns(int rules, bool linked)
        {
            var sim = Play(6782, rules);
            const int overflow = 1310742;
            var outs = sim.BuildingLinks(overflow).Where(l => l.Out).ToList();
            Assert.Contains(outs, l => l.Side == 3);                                            // its front, west, as before
            Assert.Equal(linked, outs.Any(l => l.Side == 0));                                   // north: his new line
        }

        static Vec2 T(int x, int y) => G.T(x, y);
        static System.Collections.Generic.List<Vec2> L(params Vec2[] p) => new System.Collections.Generic.List<Vec2>(p);

        /// <summary>
        /// Case 29 in both orders, on open ground: a line north, an overflow dropped on it (turned 180, its front north, on with the line), and his
        /// line drawn from the tile east of it running east at once ("Removing and rebuilding the junction fixes it also"). Overflow first then the
        /// line, or the line first then the overflow: the same link. And the reverse: a line that ends on the tile beside it feeds in.
        /// </summary>
        [Theory]
        [InlineData(World.RulesRampOnly, true, false)]
        [InlineData(World.RulesRampOnly, false, false)]
        [InlineData(World.RulesNow, true, true)]
        [InlineData(World.RulesNow, false, true)]
        public void An_overflow_dropped_on_a_line_spills_into_a_line_begun_beside_it_in_either_order(int rules, bool overflowFirst, bool linked)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.World.Rules = rules;
            sim.Apply(new DebugGive("wood", 500));
            Assert.True(sim.Apply(new PlaceBelt(L(T(0, -12), T(0, -3)))).Ok);
            Hollowtide.Game.Result o = null, side = null;
            void Overflow() { o = sim.Apply(new PlaceBuilding("belt_overflow", T(0, -7), 180) { ByPlayer = true }); Assert.True(o.Ok, o.ToString()); }
            void Side() { side = sim.Apply(new PlaceBelt(L(T(1, -7), T(1, -2), T(5, -2))) { PressedOn = 0, ReleasedOn = 0 }); Assert.True(side.Ok, side.ToString()); }   // begun east of it, north at once
            if (overflowFirst) { Overflow(); Side(); } else { Side(); Overflow(); }
            G.Run(sim, 5);
            var links = sim.BuildingLinks(o.Id).ToList();
            Assert.Contains(links, l => l.Out && l.Side == 0);                                  // its front, north, on with the line
            Assert.Equal(linked, links.Any(l => l.Out && l.Side == 1));                        // east: the line begun beside it

            var feed = sim.Apply(new PlaceBelt(L(T(-5, -2), T(-5, -7), T(-1, -7))) { PressedOn = 0, ReleasedOn = o.Id });
            Assert.True(feed.Ok, feed.ToString());
            G.Run(sim, 5);
            Assert.Contains(sim.BuildingLinks(o.Id).ToList(), l => !l.Out && l.Side == 3);      // a line ending beside it on the west feeds in
        }
    }
}
