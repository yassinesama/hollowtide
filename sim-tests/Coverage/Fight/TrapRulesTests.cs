#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-440 (cover-fight): the stake trap rules a player notices and nothing yet watched: what taking a trap down gives back, what a shield
    /// pushes it into, and which way its stakes face.
    /// </summary>
    public class TrapRulesTests
    {
        static int Planks(Hollowtide.Game.Sim sim) => sim.State.Pile["plank"];

        /// <summary>
        /// The planks that come back when the world dismantles the trap for the player, straight through World.Remove, so the refund rules
        /// (charges left, burning, pushed) are set exactly; the player's own Remove command is the test above.
        /// </summary>
        static int TakeDown(Hollowtide.Game.Sim sim, int id)
        {
            int before = Planks(sim);
            Assert.Null(sim.World.Remove(id, true, new EventBuffer(64)));
            return Planks(sim) - before;
        }

        [Fact]
        public void Taking_down_a_fresh_trap_gives_back_all_it_cost()
        {
            var sim = TrapScene.New();
            int start = Planks(sim);
            var r = TrapScene.Lay(sim, 2);
            Assert.True(r.Ok, r.ToString());
            int paid = start - Planks(sim);
            Assert.True(paid > 0);
            Assert.Equal(paid, TakeDown(sim, r.Id));
            Assert.False(sim.World.Traps.TryResolve(r.Id, out _));
        }

        [Fact]
        public void The_players_remove_command_takes_a_stake_trap_down_and_gives_back_what_it_cost()
        {
            var sim = TrapScene.New();
            int start = Planks(sim);
            var r = TrapScene.Lay(sim, 2);
            Assert.True(r.Ok, r.ToString());
            Assert.True(start > Planks(sim));
            var rm = sim.Apply(new Remove(r.Id));
            Assert.True(rm.Ok, rm.ToString());                                  // FTT-453: it answered no_target
            Assert.Equal(start, Planks(sim));
            Assert.False(sim.World.Traps.TryResolve(r.Id, out _));
            Assert.Equal(Reasons.NoTarget, sim.Apply(new Remove(r.Id)).Reason);   // gone: nothing left to take down
        }

        [Fact]
        public void Taking_down_a_trap_with_half_its_charges_left_gives_back_half_its_cost()
        {
            var sim = TrapScene.New();
            int start = Planks(sim);
            var r = TrapScene.Lay(sim, 2);
            int paid = start - Planks(sim);
            ref var t = ref TrapScene.Of(sim, r.Id);
            t.Charges /= 2;
            Assert.Equal(paid / 2, TakeDown(sim, r.Id));
        }

        [Fact]
        public void A_trap_that_is_burning_gives_nothing_back()
        {
            var sim = TrapScene.New();
            var r = TrapScene.Lay(sim, 2);
            TrapScene.Of(sim, r.Id).BurnLeft = 5f;
            Assert.Equal(0, TakeDown(sim, r.Id));
        }

        [Fact]
        public void A_trap_a_shield_is_pushing_gives_nothing_back()
        {
            var sim = TrapScene.New();
            var r = TrapScene.Lay(sim, 2);
            TrapScene.Of(sim, r.Id).PushedBy = 123456;
            Assert.Equal(0, TakeDown(sim, r.Id));
        }

        [Fact]
        public void A_trap_a_shield_pushes_hurts_one_of_our_units_it_meets_and_is_gone()
        {
            var sim = TrapScene.New();
            var r = TrapScene.Lay(sim, 1);
            Assert.True(r.Ok, r.ToString());
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("shield_husk", TrapScene.Of(sim, r.Id).Mid, 1, 1f)).Ok);
            var first = G.Run(sim, 2);
            Assert.Contains(first, e => e.Type == CoreEvents.TrapPushed && e.Id == r.Id);
            var u = sim.World.Units;
            var known = new HashSet<int>(Enumerable.Range(0, u.High).Where(u.IsAlive).Select(u.IdOf));
            Assert.True(sim.Apply(new DebugSpawnUnit("archer", TrapScene.Of(sim, r.Id).Mid, 1)).Ok);   // the pushed strip is on it
            int unit = Enumerable.Range(0, u.High).Where(u.IsAlive).Select(u.IdOf).First(id => !known.Contains(id));
            var ev = G.Run(sim, 3);
            Assert.Contains(ev, e => e.Type == CoreEvents.TrapHit && e.Id == r.Id && e.Other == unit);
            Assert.Contains(ev, e => e.Type == CoreEvents.TrapGone && e.Id == r.Id && e.Kind == 2);
            Assert.False(sim.World.Traps.TryResolve(r.Id, out _));
        }

        [Fact]
        public void A_chosen_facing_is_kept_and_turns_round_past_west()
        {
            var sim = TrapScene.New();
            var east = TrapScene.Lay(sim, 1, facing: 5);                                            // 5 is east again
            Assert.Equal(1, sim.World.TrapFacing(east.Id));
            var sim2 = TrapScene.New();
            var west = TrapScene.Lay(sim2, 1, facing: -1);                                          // -1 is west
            Assert.Equal(3, sim2.World.TrapFacing(west.Id));
        }

        [Fact]
        public void With_no_facing_chosen_a_row_faces_away_from_the_base_square_to_the_row()
        {
            var o = new Vec2(0, 0);
            Assert.Equal(0, World.TrapFacingAway(new Vec2(0, 0), new Vec2(3, 0), new Vec2(1.5f, -5)));     // a row east to west, the base to its south: north
            Assert.Equal(2, World.TrapFacingAway(new Vec2(0, 0), new Vec2(3, 0), new Vec2(1.5f, 5)));      // the base to its north: south
            Assert.Equal(1, World.TrapFacingAway(new Vec2(0, 0), new Vec2(0, 3), new Vec2(-5, 1.5f)));     // a column, the base to its west: east
            Assert.Equal(3, World.TrapFacingAway(new Vec2(0, 0), new Vec2(0, 3), new Vec2(5, 1.5f)));      // the base to its east: west
            Assert.Equal(1, World.TrapFacingAway(o, o, new Vec2(-5, 1)));                                  // one tile: the longer way to the base decides
            Assert.Equal(0, World.TrapFacingAway(o, o, new Vec2(1, -5)));
        }
    }
}
