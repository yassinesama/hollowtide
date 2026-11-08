using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // Box selection (8 Nov evening): CallUnits and MoveUnits on a list of unit ids, one answer per id.
    public class UnitGroupTests
    {
        static (Hollowtide.Game.Sim sim, List<int> ids) Three()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(8, 8), 3)).Ok);
            var u = sim.World.Units;
            var ids = new List<int>();
            for (int s = 0; s < u.High; s++) if (u.IsAlive(s) && !u.Special[s]) ids.Add(u.IdOf(s));
            Assert.Equal(3, ids.Count);
            return (sim, ids);
        }

        [Fact]
        public void Called_units_follow_the_hero_and_a_bad_id_answers_no_target()
        {
            var (sim, ids) = Three();
            var asked = new List<int> { ids[0], ids[2], 12345, sim.State.Hero.Id };
            var check = sim.Check(new CallUnits(asked));
            Assert.True(check.Ok);
            Assert.Equal(new string[] { null, null, Reasons.NoTarget, Reasons.NoTarget }, check.PerUnit.Select(a => a.Reason));
            Assert.Equal(asked, check.PerUnit.Select(a => a.Id));
            var u = sim.World.Units;
            bool F(int id) { u.TryResolve(id, out int s); return u.Following[s]; }
            Assert.False(F(ids[0]) || F(ids[1]) || F(ids[2]));                                     // Check changes nothing
            Assert.True(sim.Apply(new CallUnits(asked)).Ok);
            Assert.True(F(ids[0]) && F(ids[2]));
            Assert.False(F(ids[1]));
        }

        [Fact]
        public void Moved_units_walk_to_the_place_and_stand_a_little_apart()
        {
            var (sim, ids) = Three();
            sim.Apply(new CallUnits(ids));
            var to = new Vec2(-6, -10);
            var r = sim.Apply(new MoveUnits(ids, to));
            Assert.True(r.Ok, r.ToString());
            Assert.All(r.PerUnit, a => Assert.Null(a.Reason));
            G.Run(sim, 20 * 20);
            var u = sim.World.Units;
            var at = ids.Select(id => { u.TryResolve(id, out int s); Assert.False(u.Following[s]); return new Vec2(u.X[s], u.Y[s]); }).ToList();
            Assert.All(at, p => Assert.True(Vec2.Dist(p, to) < 2.5f, $"stood at {p}"));
            for (int i = 0; i < at.Count; i++) for (int j = i + 1; j < at.Count; j++) Assert.True(Vec2.Dist(at[i], at[j]) > 0.4f);
        }

        [Fact]
        public void A_place_off_the_map_is_blocked_for_every_unit_and_an_empty_list_answers_no_target()
        {
            var (sim, ids) = Three();
            var off = sim.Check(new MoveUnits(ids, new Vec2(9999, 9999)));
            Assert.Equal(Reasons.Blocked, off.Reason);
            Assert.All(off.PerUnit, a => Assert.Equal(Reasons.Blocked, a.Reason));
            Assert.Equal(Reasons.NoTarget, sim.Check(new CallUnits(new List<int>())).Reason);
        }
    }
}
