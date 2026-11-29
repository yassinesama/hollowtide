#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-499, rules 158: a machine that makes things before any belt leaves it used to let their handover wait run out at the machine, so the
    /// belt laid later took them at once at its edge, a pop of the distance from the machine to the belt (the mine's first item, 1.69 m). From 158 a
    /// machine with no way out keeps what it made fresh, and the wait starts when a belt is laid: the drawing slides the thing there.
    /// </summary>
    public class HandoverFirstHoldTests
    {
        const int Second = 20;

        static Hollowtide.Game.Sim New(int rules) =>
            G.Rich(5, map: G.Treeless(), rules: rules, edit: c =>
            {
                var row = (JObject)c.Buildings["sawmill"]!;
                row["tiles"] = 3; row.Remove("depth"); row.Remove("lanes"); row.Remove("laneTwoStep"); row["handoverSeconds"] = 1.0f;
            });

        /// <summary>A mill fed for eight seconds with no belt, then a belt laid; the tick, counted from the belt, of the first thing out, and the share the tick after the belt.</summary>
        static (int firstOut, float shareAfterBelt, bool tile) Play(int rules)
        {
            var sim = New(rules);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(10, 10, 3), 0));
            Assert.True(mill.Ok, mill.ToString());
            var buf = new EventBuffer(64);
            int wood = sim.State.ItemIndex("wood");
            var w = sim.World;
            for (int t = 0; t < 8 * Second; t++)
            {
                w.Buildings.TryResolve(mill.Id, out int s);
                w.Insert(ref w.Buildings.items[s], wood, buf);
                sim.Tick();
            }
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { G.T(11, 9), G.T(11, 4) })).Ok);
            int firstOut = -1; float share = -2f; bool tile = false;
            for (int t = 0; t < 3 * Second && firstOut < 0; t++)
            {
                var events = sim.Tick().ToArray();
                if (t == 0)
                {
                    share = w.HandoverShare(mill.Id);
                    w.Buildings.TryResolve(mill.Id, out int bs);
                    tile = w.HandoverTo(in w.Buildings.items[bs], out _);
                }
                foreach (var e in events) if (e.Type == CoreEvents.ItemOut && e.Id == mill.Id && firstOut < 0) firstOut = t;
            }
            return (firstOut, share, tile);
        }

        [Fact]
        public void A_thing_made_before_the_belt_slides_to_it_for_its_handover_time_after_the_belt_is_laid()
        {
            var (firstOut, share, tile) = Play(World.RulesHandoverWait);
            Assert.True(tile, $"the picture is told the belt tile at once (share {share}, first out {firstOut})");
            Assert.InRange(share, 0f, 0.5f);
            Assert.InRange(firstOut, Second - 3, Second + 2);                          // one second after the belt, not at once
        }

        [Fact]
        public void Before_rules_158_it_goes_onto_the_new_belt_at_once()
        {
            var (firstOut, share, tile) = Play(World.RulesHandoverWait - 1);
            Assert.False(tile);
            Assert.Equal(-1f, share);
            Assert.InRange(firstOut, 0, 2);
        }
    }
}
