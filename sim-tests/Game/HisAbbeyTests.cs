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
            void Side() { side = sim.Apply(new PlaceBelt(L(T(1, -7), T(1, -5), T(2, -5), T(2, -3))) { PressedOn = 0, ReleasedOn = 0 });   /* 18 Nov: into the base by its south door at x 2.5 */ Assert.True(side.Ok, side.ToString()); }   // begun east of it, north at once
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

        static ref BeltPiece PieceAt(Hollowtide.Game.Sim sim, Vec2 at)
        {
            int cell = sim.World.Grid.CellOf(at);
            for (int p = 0; p < sim.World.BeltPieces.High; p++)
                if (sim.World.BeltPieces.IsAlive(p) && sim.World.BeltPieces.Items[p].Cell == cell && !sim.World.BeltPieces.Items[p].Bridge) return ref sim.World.BeltPieces.items[p];
            throw new System.Exception("no belt at " + at);
        }

        /// <summary>
        /// Case 30 (16 Nov, run 2026-11-16-213735-abbey, shot 21-41-45): "two unconnected things managed to make it go. The belt going right and then
        /// one turning, it goes from right to the turning one. It shouldn't." His camp's short line turned south at (9.5,8.5); his long line from the
        /// north was dragged down onto that turning tile and fed it. His rule: "Don't join, overwrite the turning one with a straight one ... It's up
        /// to the player to add the junction here." From rules 18 the long line takes the tile over, straight, and the short line ends there, dry.
        /// </summary>
        [Theory]
        [InlineData(World.RulesMoons, false)]
        [InlineData(World.RulesNow, true)]
        public void A_line_dragged_onto_a_turning_tile_takes_it_over_straight_and_the_old_line_no_longer_feeds_it(int rules, bool takesOver)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true }, map: G.Treeless());
            sim.World.Rules = rules;
            sim.Apply(new DebugGive("wood", 500));
            Assert.True(sim.Apply(new PlaceBelt(L(T(12, 8), T(9, 8), T(9, 4))) { PressedOn = 0, ReleasedOn = 0 }).Ok);   // the camp's line: west, then south at (9, 8)
            var turn = PieceAt(sim, T(9, 8));
            Assert.Equal(1, turn.In);                                                               // in from the east
            var r = sim.Apply(new PlaceBelt(L(T(9, 14), T(9, 8))) { PressedOn = 0, ReleasedOn = 0 }); // his long line, dragged down onto the turning tile
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 2);
            turn = PieceAt(sim, T(9, 8));
            var shortEnd = PieceAt(sim, T(10, 8));
            var longEnd = PieceAt(sim, T(9, 9));
            Assert.Equal(BeltNext.Piece, longEnd.NextType);                                         // the long line runs on through it either way
            if (takesOver)
            {
                Assert.Equal(0, turn.In);                                                           // straight now: in from the north
                Assert.Equal(BeltNext.None, shortEnd.NextType);                                     // the short line ends dry: his to join with a junction
            }
            else
            {
                Assert.Equal(1, turn.In);                                                           // 17: the turning tile stays, fed from both
                Assert.Equal(BeltNext.Piece, shortEnd.NextType);
            }
        }
    }
}
