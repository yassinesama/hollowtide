using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // The Unloader (DESIGN.md, 6 Nov 20:35): one tile touching a store, one picked item from the pile onto its belt.
    public class UnloaderTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);

        /// <summary>The centre of the tile this many tiles east and north of the store's north east tile.</summary>
        static Vec2 Off(Hollowtide.Game.Sim sim, int id, int east, int north)
        {
            var tiles = new List<int>();
            Assert.True(sim.World.TilesOfThing(id, tiles));
            var g = sim.World.Grid;
            int x = tiles.Max(c => c % g.Width), y = tiles.Max(c => c / g.Width);
            return g.CellCentre((y + north) * g.Width + x + east);
        }

        /// <summary>Where a 2 by 2 unloader stands when its top left tile is Off(east, north): its corner, half a tile right and down.</summary>
        static Vec2 Unloader(Hollowtide.Game.Sim sim, int id, int east, int north) => Off(sim, id, east, north) + new Vec2(0.5f, -0.5f);

        static int Store(Hollowtide.Game.Sim sim)
        {
            var r = sim.Apply(new PlaceBuilding("storehouse", G.Foot(8, 8, 4), 0));
            Assert.True(r.Ok, r.ToString());
            return r.Id;
        }

        static Building Row(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.State.Buildings.TryResolve(id, out int s));
            return sim.State.Buildings.Items[s];
        }

        /// <summary>A storehouse, an unloader on its east side giving south, and a belt away from it.</summary>
        static (int unloader, int stone) Line(Hollowtide.Game.Sim sim)
        {
            int store = Store(sim);
            var at = Off(sim, store, 1, 0);
            var u = sim.Apply(new PlaceBuilding("unloader", Unloader(sim, store, 1, 0), 0));
            Assert.True(u.Ok, u.ToString());
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { at + new Vec2(0, -2), at + new Vec2(0, -16) }));         // from just under its 2 by 2
            Assert.True(belt.Ok, belt.ToString());
            return (u.Id, sim.State.ItemIndex("stone"));
        }

        [Fact]
        public void It_goes_only_on_a_tile_with_an_edge_against_a_store()
        {
            var sim = G.Rich(map: G.Treeless());
            int store = Store(sim);
            Assert.Equal(Reasons.NoStore, sim.Check(new PlaceBuilding("unloader", Unloader(sim, store, 3, 0), 0)).Reason);
            Assert.Equal(Reasons.NoStore, sim.Check(new PlaceBuilding("unloader", Unloader(sim, store, 1, 2), 0)).Reason); // a corner is no edge
            var beside = sim.Check(new PlaceBuilding("unloader", Unloader(sim, store, 1, 0), 0));
            Assert.True(beside.Ok, beside.ToString());
            var byFire = sim.Check(new PlaceBuilding("unloader", Unloader(sim, sim.State.Hearthfire.Id, 1, 0), 0));
            Assert.True(byFire.Ok, byFire.ToString());
        }

        [Fact]
        public void A_picked_item_leaves_the_pile_about_one_a_second_onto_its_belt()
        {
            var sim = G.Rich(map: G.Treeless());
            var (u, stone) = Line(sim);
            Assert.True(sim.Apply(new SetUnloaderItem(u, stone)).Ok);
            Assert.Equal(stone, Row(sim, u).UnloaderItem);
            int before = sim.World.PileOf(stone);
            G.Run(sim, 20 * 6);
            Assert.InRange(before - sim.World.PileOf(stone), 5, 6);
            Assert.Equal(StallReason.None, Row(sim, u).Stall);
            Assert.True(sim.World.BeltItems.High > 0, "items rode out");
        }

        [Fact]
        public void Nothing_picked_or_an_empty_pile_stalls_with_its_own_reason_and_nothing_moves()
        {
            var sim = G.Rich(map: G.Treeless());
            var (u, stone) = Line(sim);
            int before = sim.World.PileOf(stone);
            G.Run(sim, 20 * 3);
            Assert.Equal(StallReason.NothingPicked, Row(sim, u).Stall);
            Assert.Equal(before, sim.World.PileOf(stone));
            Assert.True(sim.Apply(new SetUnloaderItem(u, stone)).Ok);
            G.Run(sim, 20 * 3);
            Assert.True(sim.Apply(new SetUnloaderItem(u, -1)).Ok);
            Assert.Equal(-1, Row(sim, u).UnloaderItem);
            int cleared = sim.World.PileOf(stone);
            G.Run(sim, 20 * 3);
            Assert.Equal(cleared, sim.World.PileOf(stone));
            sim.Apply(new DebugGive("stone", -100000));
            Assert.True(sim.Apply(new SetUnloaderItem(u, stone)).Ok);
            G.Run(sim, 20 * 3);
            Assert.Equal(StallReason.PileEmpty, Row(sim, u).Stall);
            Assert.Equal(0, sim.World.PileOf(stone));
        }

        [Fact]
        public void The_command_is_for_an_unloader_and_a_real_item()
        {
            var sim = G.Rich(map: G.Treeless());
            int store = Store(sim);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new SetUnloaderItem(store, 0)).Reason);
            int mine = sim.Apply(new PlaceBuilding("unloader", Unloader(sim, store, 1, 0), 0)).Id;
            Assert.Equal(Reasons.WrongItem, sim.Apply(new SetUnloaderItem(mine, 100000)).Reason);
            Assert.Equal(Reasons.WrongItem, sim.Apply(new SetUnloaderItem(mine, -2)).Reason);
        }

        [Fact]
        public void A_run_with_an_unloader_replays_to_the_same_hash()
        {
            var keep = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), G.Content(), 7, keep);
            foreach (var item in new[] { "wood", "stone", "plank" }) sim.Apply(new DebugGive(item, 500));
            var (u, stone) = Line(sim);
            G.Run(sim, 20 * 2);
            sim.Apply(new SetUnloaderItem(u, stone));
            G.Run(sim, 20 * 5);
            sim.Apply(new SetUnloaderItem(u, -1));
            G.Run(sim, 20 * 2);
            var back = Hollowtide.Game.Sim.Resume(G.Treeless(), G.Content(), sim.SaveText(), keep);
            Assert.False(back.ResumeDiffers);
            Assert.Equal(sim.Hash(), back.Hash());
        }
    }
}
