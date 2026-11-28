using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov evening, his winter game (day 7: 1290 enemies alive by day, 1167 runners on the dead soil round the two rifts; at the 2000 cap the
    // step took 85 to 128 ms in the app, nearly all of it the enemies). The cause, measured on his state: 70 ms a tick in StepRoamer, every roamer
    // scanning every wall, building and belt of the map each tick for something to smash. From rules level 9 a roamer looks only when something
    // of ours stands within its leash and sight of home.
    [Trait("speed", "slow")]
    public class CrowdCostTests
    {
        readonly ITestOutputHelper output;
        public CrowdCostTests(ITestOutputHelper output) { this.output = output; }

        /// <summary>The valley by day, a belt network and walls of his size, and this many runners roaming at the two rifts.</summary>
        static Hollowtide.Game.Sim Valley(int rules, int roamers, out int made)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = TestGame.Options(so => { so.MaxRing = 3; so.FireCannotGoOut = true; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, o);
            sim.World.Rules = rules;
            sim.Apply(new EndlessPile(true));
            sim.Apply(new DebugBuildRadius(0));
            var core = sim.Map.Hearthfire;
            for (int i = 0; i < 12; i++)   // about 400 belt tiles and 60 wall pieces round the core, as his base had
            {
                var a = core + new Vec2(-16f, -10f + 2f * i);
                sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { sim.SnapTile(a), sim.SnapTile(a + new Vec2(32f, 0)) }));
            }
            sim.Apply(new PlaceWall(core + new Vec2(-20, 14), core + new Vec2(20, 14), "plank"));
            sim.Apply(new PlaceWall(core + new Vec2(-20, -14), core + new Vec2(20, -14), "plank"));
            sim.Apply(new DebugSetPhase("day"));
            G.Run(sim, 20);
            made = 0;
            int runner = sim.Content.Tables.FindEnemy("runner");
            for (int i = 0; i < roamers; i++)
            {
                var home = i % 2 == 0 ? new Vec2(-40f, 60f) : new Vec2(40f, 60f);
                float a = i * 0.37f, r = 2f + (i % 13);
                int id = sim.World.SpawnEnemy(runner, home + new Vec2(DetMath.Cos(a), DetMath.Sin(a)) * r);
                if (id == 0) continue;
                sim.World.SetHome(id, home, 15f);
                made++;
            }
            return sim;
        }

        [Theory]
        [InlineData(8, 10f)]
        [InlineData(World.RulesNow, 10f)]
        public void Fifteen_hundred_roamers_at_the_rifts_step_cheaply(int rules, float under)
        {
            var sim = Valley(rules, 1500, out int made);
            Assert.True(made >= 1400, $"{made} roamers");
            G.Run(sim, 20);
            sim.TakeStepParts();
            const int ticks = 100;
            G.Run(sim, ticks);
            var parts = sim.TakeStepParts();
            float enemies = 0;
            foreach (var p in parts) if (p.name == "enemies") enemies = p.sumMs / ticks;
            output.WriteLine($"rules {rules}: {made} roamers, enemies part {enemies:0.00} ms a tick");
            Assert.True(enemies < under, $"{enemies:0.00} ms a tick");   // 20.6 ms with the whole map scanned (14 Nov evening); the same answer at every level now
        }

        [Theory]
        [InlineData(1000, 875, false)] [InlineData(2000, 875, false)] [InlineData(4000, 875, false)]
        [InlineData(1000, 3000, false)] [InlineData(2000, 3000, false)] [InlineData(4000, 3000, false)]
        public void The_enemies_part_by_crowd_size_and_by_what_is_built(int count, int target, bool wallAtRift)
        {
            // The curve Yassine will see: the enemies part at 1000 to 4000 roamers at the rifts; about 900 things built (his size), or about 2800,
            // which reach within the roamers' sight of the rifts, so those roamers do look.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = TestGame.Options(so => { so.MaxRing = 3; so.FireCannotGoOut = true; so.StartLevel = 5; });
            var gc = GameContent.Build(G.RealContent(), o.MaxRing, o.Profile);
            gc.Tables.Limits.MaxEnemies = 4500;                                                  // a stress run's cap, as world's -enemycap
            var sim = Hollowtide.Game.Sim.Create(map, gc, 1, o);
            sim.Apply(new EndlessPile(true));
            sim.Apply(new DebugBuildRadius(0));
            var core = sim.Map.Hearthfire;
            // Belt pieces on free tiles round the core, every other tile, until the target count of things built is reached.
            int placed = 0;
            for (int ring = 4; ring < 90 && placed < target; ring += 2)
                for (int dx = -ring; dx <= ring && placed < target; dx += 1)
                    foreach (int dy in new[] { -ring, ring })
                        if (placed < target && sim.Apply(new PlaceBeltPiece(sim.SnapTile(core + new Vec2(dx, dy)), 1)).Ok) placed++;
            if (wallAtRift)
            {
                // a wall piece within the west rift's reach (its leash 15 m plus sight 8 m): the first spot that takes one
                bool walled = false;
                for (int dy = 16; dy <= 26 && !walled; dy++)
                    for (int dx = -6; dx <= 6 && !walled; dx++)
                    {
                        var at = new Vec2(-40 + dx, 60 - dy);
                        walled = sim.Apply(new PlaceWall(at, at + new Vec2(1, 0), "plank")).Ok;
                    }
                Assert.True(walled, "no wall piece took within the west rift's reach");
            }
            sim.Apply(new DebugSetPhase("day"));
            int built = 0;
            for (int i = 0; i < sim.World.BeltPieces.High; i++) if (sim.World.BeltPieces.IsAlive(i)) built++;
            for (int i = 0; i < sim.World.Walls.High; i++) if (sim.World.Walls.IsAlive(i)) built++;
            for (int i = 0; i < sim.World.Buildings.High; i++) if (sim.World.Buildings.IsAlive(i)) built++;
            int runner = sim.Content.Tables.FindEnemy("runner");
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                var home = i % 2 == 0 ? new Vec2(-40f, 60f) : new Vec2(40f, 60f);
                float ang = i * 0.37f, r = 2f + (i % 13);
                int id = sim.World.SpawnEnemy(runner, home + new Vec2(DetMath.Cos(ang), DetMath.Sin(ang)) * r);
                if (id == 0) continue;
                sim.World.SetHome(id, home, 15f);
                made++;
            }
            G.Run(sim, 20);
            sim.TakeStepParts();
            const int ticks = 60;
            G.Run(sim, ticks);
            float enemies = 0, crowd = 0;
            foreach (var p in sim.TakeStepParts()) { if (p.name == "enemies") enemies = p.sumMs / ticks; if (p.name == "crowd") crowd = p.sumMs / ticks; }
            output.WriteLine($"CURVE {made} roamers, {built} things built, wall at a rift {wallAtRift}: enemies {enemies:0.00} ms a tick, crowd spacing {crowd:0.00}");
            Assert.True(made >= count * 0.95, $"{made} of {count}");
        }

        [Fact]
        public void The_tile_scan_finds_the_same_thing_to_smash_as_the_whole_map_scan()
        {
            // 14 Nov evening: FindSmash asks the tiles within sight instead of every structure; the answer must not change (no rules level).
            var sim = Valley(World.RulesNow, 0, out _);
            var w = sim.World;
            var core = sim.Map.Hearthfire;
            int runner = sim.Content.Tables.FindEnemy("runner");
            var k = sim.Content.Tables.Enemies[runner];
            int checkedSpots = 0, found = 0;
            for (int i = 0; i < 4000; i++)
            {
                float a = i * 0.618f, d = (i % 40) * 0.9f;
                var p = core + new Vec2(DetMath.Cos(a), DetMath.Sin(a)) * d;
                if (!w.Grid.InMap(p)) continue;
                int whole = w.FindSmashEverywhere(p, w.Tables.RoamSight, k), near = w.FindSmashNear(p, w.Tables.RoamSight, k);
                Assert.Equal(whole, near);
                checkedSpots++; if (whole != 0) found++;
            }
            output.WriteLine($"{checkedSpots} spots, {found} with something to smash, all the same");
            Assert.True(found > 500);
        }
    }
}
