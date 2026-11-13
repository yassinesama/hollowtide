using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, content's words audit: refusal codes no test reached. Each one here is reached the way a player reaches it.
    public class RefusalCodeTests
    {
        readonly ITestOutputHelper output;
        public RefusalCodeTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Valley()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugSetCoreLevel(5));
            sim.Apply(new DebugBuildRadius(200));
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        static int First(Hollowtide.Game.Sim sim, string kind)
        {
            var b = sim.World.Buildings;
            for (int i = 0; i < b.High; i++) if (b.IsAlive(i) && sim.State.BuildingKindName(b.Items[i].Kind) == kind) return b.Items[i].Id;
            return 0;
        }

        static int NodeNear(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            var n = sim.World.Nodes;
            int best = -1; float bd = float.MaxValue;
            for (int s = 0; s < n.High; s++)
            {
                if (!n.IsAlive(s) || n.Items[s].Kind < 0 || sim.State.NodeKindName(n.Items[s].Kind) != kind) continue;
                float d = Vec2.Dist(n.Items[s].Pos, at);
                if (d < bd) { bd = d; best = n.Items[s].Id; }
            }
            return best;
        }

        [Fact]
        public void The_hero_unloading_nothing_says_stack_empty_and_loading_from_a_tower_says_not_a_storehouse()
        {
            var sim = Valley();
            int fire = First(sim, "hearthfire");
            Assert.Equal(Reasons.StackEmpty, sim.Check(new HeroUnload(fire)).Reason);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(8, 8), 0));
            Assert.True(tower.Ok, tower.Reason);
            Assert.Equal(Reasons.NotAStorehouse, sim.Check(new HeroLoad(tower.Id, "wood")).Reason);   // the fire is a store (the pile), a tower is not
        }

        [Fact]
        public void The_base_cannot_move_and_a_ruin_cannot_move_or_be_reinforced()
        {
            var sim = Valley();
            int fire = First(sim, "hearthfire");
            Assert.Equal("not_movable", sim.Check(new MoveBuilding(fire, sim.Map.Hearthfire + new Vec2(10, 0), 0)).Reason);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(8, 8), 0));
            Assert.True(tower.Ok, tower.Reason);
            for (int t = 0; t < 20 * 10; t++) sim.Tick();                                       // built
            sim.Apply(new DebugHit(tower.Id, 100000));
            sim.Tick();
            Assert.True(sim.World.Buildings.TryResolve(tower.Id, out int ts), "a hit building stays as a ruin");
            Assert.True(sim.World.Buildings.Items[ts].Wrecked);
            Assert.Equal("wrecked", sim.Check(new MoveBuilding(tower.Id, sim.Map.Hearthfire + new Vec2(12, 8), 0)).Reason);
            Assert.Equal("wrecked", sim.Check(new UpgradeBuilding(tower.Id)).Reason);
        }

        [Fact]
        public void A_belt_route_between_ids_that_are_not_buildings_says_not_found()
        {
            var sim = Valley();
            Assert.Null(sim.World.RouteBelt(987654, First(sim, "hearthfire"), out string why));
            Assert.Equal("not_found", why);
        }
    }
}
