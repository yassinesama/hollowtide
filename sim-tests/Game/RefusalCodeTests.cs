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

        [Theory]
        [InlineData("day")]
        [InlineData("night")]
        public void Enemies_that_put_the_fire_out_end_the_run_by_day_or_night_and_a_command_after_says_run_over(string phase)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugSetPhase(phase));
            int fire = First(sim, "hearthfire");
            Assert.True(sim.World.Buildings.TryResolve(fire, out int fs));
            sim.Apply(new DebugHit(fire, sim.World.Buildings.Items[fs].Hp - 5));                 // nearly out: what is left is the enemies' to take
            sim.Apply(new DebugSpawnEnemyAt("runner", sim.Map.Hearthfire + new Vec2(4, 0), 12, 1f));
            int t = 0;
            for (; t < 20 * 60 && sim.Outcome == Outcome.Running; t++) sim.Tick();
            output.WriteLine($"{phase}: {sim.Outcome} after {t / 20f} s, fire hp {sim.World.Buildings.Items[fs].Hp}");
            Assert.Equal(Outcome.Lost, sim.Outcome);
            Assert.Equal(Reasons.RunOver, sim.Check(new HeroMove(sim.Map.Hearthfire + new Vec2(3, 3))).Reason);
        }

        [Fact]
        public void A_debug_kill_of_the_fire_by_day_ends_the_run_too()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(Fixtures.ContentDir), 1, new SimOptions { Profile = "desktop", CrowdSpacingScale = 1f, IgnoreFog = true });
            sim.Apply(new DebugSetPhase("day"));
            sim.Apply(new DebugKill(First(sim, "hearthfire")));
            sim.Tick();
            Assert.Equal(Outcome.Lost, sim.Outcome);
        }

        [Fact]
        public void A_sawmill_dropped_against_the_fire_says_no_room_for_a_belt()
        {
            var sim = Valley();
            var h = sim.Map.Hearthfire;
            var line = sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { h + new Vec2(0.5f, 10.5f), h + new Vec2(0.5f, 1.5f) }));   // wood would come down this into the fire
            Assert.True(line.Ok, line.Reason);
            var mill = sim.Apply(new PlaceBuilding("sawmill", h + new Vec2(0.5f, 3.5f), 0));        // across it, its front row against the fire (seed 7)
            output.WriteLine($"mill: {mill.Ok} {mill.Reason}");
            Assert.True(mill.Ok, mill.Reason);
            for (int t = 0; t < 20 * 6; t++) sim.Tick();
            var again = sim.RouteBelt(mill.Id, First(sim, "hearthfire"));
            output.WriteLine($"route: {again.Ok} {again.Reason} {string.Join(" ", again.Points)}");
            Assert.False(again.Ok);
            Assert.Equal(Reasons.NoRoom, again.Reason);                                         // touching, no belt between: not linked, and no room for one
        }

        [Fact]
        public void A_ground_tower_asked_to_shoot_a_bat_says_cannot_hit_air()
        {
            var sim = Valley();
            var cat = sim.Apply(new PlaceBuilding("catapult", sim.Map.Hearthfire + new Vec2(8, 8), 0));
            Assert.True(cat.Ok, cat.Reason);
            sim.Apply(new DebugSpawnEnemyAt("bat", sim.Map.Hearthfire + new Vec2(14, 14), 1, 1f));
            int bat = 0;
            var e = sim.World.Enemies;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && sim.Content.Tables.Enemies[e.kind[s]].Name == "bat") bat = e.IdOf(s);
            Assert.NotEqual(0, bat);
            var r = sim.Check(new AttackTarget(new System.Collections.Generic.List<int> { cat.Id }, bat));
            Assert.Equal(Hollowtide.Game.Sim.CannotHitAir, r.Reason);
        }

        [Fact]
        public void A_maker_whose_output_already_runs_somewhere_says_no_output_and_where()
        {
            var sim = Valley();
            var h = sim.Map.Hearthfire;
            var mill = sim.Apply(new PlaceBuilding("sawmill", h + new Vec2(8.5f, 8.5f), 0));
            Assert.True(mill.Ok, mill.Reason);
            int belts = 0;
            for (int i = 0; i < 4; i++)                                                         // every front tile it gives on, belted to the fire
            {
                var toFire = sim.RouteBelt(mill.Id, First(sim, "hearthfire"));
                if (!toFire.Ok) break;
                Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2>(toFire.Points))).Ok);
                belts++;
                sim.Tick();
            }
            Assert.True(belts > 0);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", h + new Vec2(16, 2), 0));
            Assert.True(tower.Ok, tower.Reason);
            sim.Tick();
            var r = sim.RouteBelt(mill.Id, tower.Id);
            output.WriteLine($"mill to tower: {r.Ok} {r.Reason} output to {r.OutputTo} at {r.OutputAt}");
            Assert.False(r.Ok);
            Assert.Equal("no_output", r.Reason);
            Assert.NotEqual(0, r.OutputTo);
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
