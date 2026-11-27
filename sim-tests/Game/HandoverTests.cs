#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 27 Nov, FTT-391 (his rule: no building hides a belt item; you see it go in, through and out every step): from rules World.RulesHandover
    /// a thing made by a kind whose row says "handoverSeconds" waits that long at the machine's out edge, then goes onto the belt there. The
    /// wait is a delay, not a slower machine. The row is the frozen sawmill with the word written here; no kind is named in the rules.
    /// </summary>
    public class HandoverTests
    {
        readonly ITestOutputHelper output;
        public HandoverTests(ITestOutputHelper o) { output = o; }

        const int Second = 20;

        static Hollowtide.Game.Sim New(float handover, int rules = World.RulesNow) =>
            G.Rich(5, map: G.Treeless(), rules: rules, edit: c =>
            {
                var row = (JObject)c.Buildings["sawmill"]!;
                row["tiles"] = 3; row.Remove("depth"); row.Remove("lanes"); row.Remove("laneTwoStep"); row.Remove("handoverSeconds");   // the shape these tests place, whatever the content says
                if (handover > 0) row["handoverSeconds"] = handover;
            });

        /// <summary>A sawmill on tiles (10..12, 10..12), its out side south, a belt from the tile under its middle 5 tiles south, open at the end.</summary>
        static int Mill(Hollowtide.Game.Sim sim)
        {
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(10, 10, 3), 0));
            Assert.True(mill.Ok, mill.ToString());
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { G.T(11, 9), G.T(11, 4) }));
            Assert.True(belt.Ok, belt.ToString());
            G.Run(sim, 10 * Second);
            return mill.Id;
        }

        /// <summary>Wood into the mill every tick it takes it, for ticks: the tick of each thing it made, and of each that went out and where.</summary>
        static List<int> When(Hollowtide.Game.Sim sim, int id, int ticks, out List<int> outs, out List<Vec2> outAt)
        {
            var made = new List<int>();
            outs = new List<int>(); outAt = new List<Vec2>();
            var buf = new EventBuffer(64);
            int wood = sim.State.ItemIndex("wood");
            for (int t = 0; t < ticks; t++)
            {
                sim.World.Buildings.TryResolve(id, out int s);
                sim.World.Insert(ref sim.World.Buildings.items[s], wood, buf);
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Id != id) continue;
                    if (e.Type == CoreEvents.ItemProduced) for (int n = 0; n < (int)e.Amount; n++) made.Add(t);
                    if (e.Type == CoreEvents.ItemOut) { outs.Add(t); outAt.Add(e.Pos); }
                }
                var w = sim.World;
                int last = w.BeltOn(w.Grid.CellOf(G.T(11, 4)));
                if (w.BeltPieces.items[last].ItemCount > 0 && w.BeltItems.dist[w.BeltPieces.items[last].Head] >= w.BeltPieces.items[last].Length - 1e-3f) w.DropFrontItem(last);   // the end takes what reaches it
            }
            return made;
        }

        [Fact]
        public void A_machine_with_a_one_second_handover_puts_its_thing_on_the_belt_one_second_after_it_is_made_at_its_out_edge()
        {
            var sim = New(1.0f);
            int id = Mill(sim);
            var made = When(sim, id, 30 * Second, out var outs, out var at);
            output.WriteLine($"made at {string.Join(",", made.Take(5))}; out at {string.Join(",", outs.Take(5))}");
            Assert.True(made.Count >= 3 && outs.Count >= 3);
            for (int i = 0; i < 3; i++) Assert.InRange(outs[i] - made[i], Second, Second + 1);           // one second, at the tick it is due
            var edge = sim.World.BeltPieces.items[sim.World.BeltOn(sim.World.Grid.CellOf(G.T(11, 9)))].From;
            Assert.All(at.Take(3), p => Assert.True(Vec2.Dist(p, edge) < 1e-3f, $"out at {p}, the out edge is {edge}"));   // onto the belt at the out edge
        }

        [Fact]
        public void The_wait_is_a_delay_not_a_slower_machine()
        {
            int Out(float handover)
            {
                var sim = New(handover);
                int id = Mill(sim);
                When(sim, id, 300 * Second, out var outs, out _);
                return outs.Count;
            }
            int plain = Out(0f), held = Out(1.0f);
            output.WriteLine($"five minutes: {plain} out at once, {held} out with a one second handover");
            Assert.True(plain > 50);
            Assert.InRange(held, plain - 1, plain);                                                        // at most the one still waiting at the end
        }

        [Fact]
        public void Without_the_word_or_before_the_handover_rules_it_goes_out_as_it_did()
        {
            foreach (var sim in new[] { New(0f), New(1.0f, World.RulesHandover - 1) })
            {
                int id = Mill(sim);
                var made = When(sim, id, 20 * Second, out var outs, out _);
                Assert.True(outs.Count > 0);
                Assert.InRange(outs[0] - made[0], 0, 1);
            }
        }

        [Fact]
        public void The_row_word_is_read_and_the_picture_says_how_far_the_handover_is()
        {
            var sim = New(1.0f);
            var t = sim.Content.Tables;
            Assert.Equal(1.0f, t.Buildings[t.FindBuilding("sawmill")].HandoverSeconds);
            int id = Mill(sim);
            float seen = -1f;
            var buf = new EventBuffer(64);
            for (int i = 0; i < 20 * Second && seen < 0f; i++)
            {
                sim.World.Buildings.TryResolve(id, out int s);
                sim.World.Insert(ref sim.World.Buildings.items[s], sim.State.ItemIndex("wood"), buf);
                sim.Tick();
                seen = sim.World.HandoverShare(id);
            }
            Assert.InRange(seen, 0f, 1f);
        }

        [Fact]
        public void While_a_thing_is_held_the_picture_says_how_far_its_wait_is_and_the_belt_tile_it_goes_onto()
        {
            var sim = New(1.0f);
            int id = Mill(sim);
            var w = sim.World;
            var edge = w.BeltPieces.items[w.BeltOn(w.Grid.CellOf(G.T(11, 9)))].From;
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            var filler = new Hollowtide.View.SnapshotFiller(sim);
            var buf = new EventBuffer(64);
            bool seenHeld = false, seenFree = false;
            for (int t = 0; t < 30 * Second && !(seenHeld && seenFree); t++)
            {
                w.Buildings.TryResolve(id, out int s);
                w.Insert(ref w.Buildings.items[s], sim.State.ItemIndex("wood"), buf);
                sim.Tick();
                filler.Fill(snap);
                int bc = System.Array.IndexOf(snap.BuildingId, id, 0, snap.BuildingCount);
                Assert.True(bc >= 0);
                Assert.Equal(1.0f, snap.BuildingHandoverSeconds[bc]);
                if (snap.BuildingHandoverShare[bc] >= 0f)
                {
                    seenHeld = true;
                    Assert.InRange(snap.BuildingHandoverShare[bc], 0f, 1f);
                    Assert.True(Vec2.Dist(new Vec2(snap.BuildingHandoverTileX[bc], snap.BuildingHandoverTileY[bc]), edge) < 1e-3f, "the held thing's belt tile");
                }
                else if (seenHeld) { seenFree = true; Assert.True(float.IsNaN(snap.BuildingHandoverTileX[bc])); }
            }
            Assert.True(seenHeld, "nothing was ever held back");
            Assert.True(seenFree, "the picture still shows a held thing after its wait");
        }
    }
}
