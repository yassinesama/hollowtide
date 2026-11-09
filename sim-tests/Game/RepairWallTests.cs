using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // The Repair tool (DESIGN.md, 6 Nov 21:30): a click mends a wall whole at once from the pile.
    public class RepairWallTests
    {
        static (Hollowtide.Game.Sim sim, int id, int slot, int item, float perItem) Hurt(float lost)
        {
            var sim = G.Rich(map: G.Treeless());
            var r = sim.Apply(new PlaceWall(new Vec2(12, 12), new Vec2(14, 12), "palisade"));
            Assert.True(r.Ok, r.ToString());
            Assert.True(sim.World.Walls.TryResolve(r.Id, out int s));
            var kind = sim.Content.Tables.Walls[sim.World.Walls.items[s].Kind];
            sim.World.Walls.items[s].Hp -= lost;
            return (sim, r.Id, s, kind.RepairItem, kind.RepairPerItem);
        }

        [Fact]
        public void A_damaged_wall_is_whole_at_once_for_the_missing_hit_points_rounded_up()
        {
            var (_, _, _, _, perItem) = Hurt(1);
            var (sim, id, s, item, _) = Hurt(perItem * 2.5f);
            int before = sim.World.PileOf(item);
            var look = sim.Check(new RepairWall(id));
            Assert.True(look.Ok, look.ToString());
            Assert.Equal(3, look.Cost[sim.Content.Tables.Items[item]]);
            Assert.Equal(before, sim.World.PileOf(item));                                     // a Check spends nothing
            var done = sim.Apply(new RepairWall(id));
            Assert.True(done.Ok, done.ToString());
            Assert.Equal(before - 3, sim.World.PileOf(item));
            Assert.Equal(sim.World.Walls.items[s].MaxHp, sim.World.Walls.items[s].Hp);
        }

        [Fact]
        public void A_short_pile_refuses_with_what_lacks_and_changes_nothing()
        {
            var (_, _, _, _, perItem) = Hurt(1);
            var (sim, id, s, item, _) = Hurt(perItem * 3);
            string name = sim.Content.Tables.Items[item];
            sim.Apply(new DebugGive(name, 1 - sim.World.PileOf(item)));
            if (name == "wood") sim.Apply(new DebugGive("plank", -sim.State.Pile["plank"]));           // planks would stand in for wood (8 Nov evening)
            float hp = sim.World.Walls.items[s].Hp;
            var r = sim.Apply(new RepairWall(id));
            Assert.Equal("not_enough_" + name, r.Reason);
            Assert.Equal(2, r.Missing[name]);
            Assert.Equal(1, sim.World.PileOf(item));
            Assert.Equal(hp, sim.World.Walls.items[s].Hp);
        }

        [Fact]
        public void A_whole_wall_and_a_wrong_id_are_refused()
        {
            var (sim, id, _, _, _) = Hurt(0);
            Assert.Equal(Reasons.NotDamaged, sim.Apply(new RepairWall(id)).Reason);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new RepairWall(sim.State.Hearthfire.Id)).Reason);
        }
    }
}
