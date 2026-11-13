using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, world's list of what it guessed: the hero's node before his first item, where a shot aimed when its target died, a wall's
    // material, and whether a belt tile starts there.
    public class WorldFieldTests
    {
        static Hollowtide.Game.Sim Valley()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugSetCoreLevel(5));
            sim.Apply(new DebugBuildRadius(60));
            foreach (var item in new[] { "wood", "plank", "block" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        [Fact]
        public void The_heros_node_is_known_from_the_order_on()
        {
            var sim = Valley();
            var n = sim.World.Nodes;
            int tree = 0; float bd = float.MaxValue;
            for (int s = 0; s < n.High; s++)
                if (n.IsAlive(s) && sim.State.NodeKindName(n.Items[s].Kind) == "woods" && Vec2.Dist(n.Items[s].Pos, sim.Map.Hearthfire) < bd) { bd = Vec2.Dist(n.Items[s].Pos, sim.Map.Hearthfire); tree = n.Items[s].Id; }
            Assert.True(sim.Apply(new HeroGather(tree)).Ok);
            sim.Tick();
            Assert.Equal(tree, sim.State.Hero.TaskNode);                                        // before any item
            Assert.True(sim.Apply(new HeroMove(sim.Map.Hearthfire)).Ok);
            sim.Tick();
            Assert.Equal(0, sim.State.Hero.TaskNode);
        }

        [Fact]
        public void A_shot_says_where_its_target_stood()
        {
            var sim = Valley();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.Map.Hearthfire + new Vec2(6, 0), 0));
            Assert.True(tower.Ok, tower.Reason);
            for (int t = 0; t < 20 * 8; t++) sim.Tick();
            sim.Apply(new DebugFillHoppers());
            sim.Apply(new DebugSpawnEnemyAt("runner", sim.Map.Hearthfire + new Vec2(12, 0), 3, 1f));
            bool fired = false, aimed = false;
            for (int t = 0; t < 20 * 20 && !aimed; t++)
            {
                foreach (var e in sim.Tick())
                {
                    if (e.Type == CoreEvents.ShotFired) fired = true;
                    if (e.Type == CoreEvents.ShotAimed) { aimed = true; Assert.True(Vec2.Dist(e.Pos, sim.Map.Hearthfire) < 40); }
                }
            }
            Assert.True(fired && aimed);
        }

        [Fact]
        public void A_wall_kind_says_its_material()
        {
            var sim = Valley();
            Assert.Equal("wood", sim.State.WallMaterial("palisade"));
            Assert.Equal("plank", sim.State.WallMaterial("plank"));
            Assert.Equal("stone", sim.State.WallMaterial("stone"));
            Assert.Equal("stone", sim.State.WallMaterial("gate_stone"));
            Assert.Null(sim.State.WallMaterial("no_such_wall"));
        }

        [Fact]
        public void A_belt_says_where_it_starts()
        {
            var sim = Valley();
            var a = sim.Map.Hearthfire + new Vec2(8.5f, 8.5f);
            var r = sim.Apply(new PlaceBelt(new List<Vec2> { a, a + new Vec2(5, 0) }));
            Assert.True(r.Ok, r.Reason);
            sim.Tick();
            Assert.False(sim.World.BeltFedAt(r.Points[0]));                                     // nothing behind its first tile: its cap
            Assert.True(sim.World.BeltFedAt(r.Points[0] + new Vec2(r.Points[1].x > r.Points[0].x ? 1 : -1, 0)));   // the next is fed by it
            Assert.False(sim.World.BeltFedAt(sim.Map.Hearthfire + new Vec2(30.5f, 30.5f)));     // off a belt
        }
    }
}
