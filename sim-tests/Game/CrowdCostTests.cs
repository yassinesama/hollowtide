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
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true, StartLevel = 5 };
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
        [InlineData(8, false)]
        [InlineData(World.RulesNow, true)]
        public void Fifteen_hundred_roamers_at_the_rifts_step_cheaply(int rules, bool cheap)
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
            Assert.Equal(cheap, enemies < 5f);
        }

        [Theory]
        [InlineData(1000, 8)] [InlineData(2000, 8)] [InlineData(3000, 8)] [InlineData(4000, 8)]
        [InlineData(1000, World.RulesNow)] [InlineData(2000, World.RulesNow)] [InlineData(3000, World.RulesNow)] [InlineData(4000, World.RulesNow)]
        public void The_enemies_part_by_crowd_size(int count, int rules)
        {
            // The curve Yassine will see: the enemies part at 1000 to 4000 roamers, today's rules.
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true, StartLevel = 5 };
            var gc = GameContent.Build(G.RealContent(), o.MaxRing, o.Profile);
            gc.Tables.Limits.MaxEnemies = 4500;                                                  // a stress run's cap, as world's -enemycap
            var sim = Hollowtide.Game.Sim.Create(map, gc, 1, o);
            sim.World.Rules = rules;
            sim.Apply(new EndlessPile(true));
            sim.Apply(new DebugBuildRadius(0));
            var core = sim.Map.Hearthfire;
            for (int i = 0; i < 12; i++)   // his base's size: about 400 belt tiles and two plank walls
            {
                var a = core + new Vec2(-16f, -10f + 2f * i);
                sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { sim.SnapTile(a), sim.SnapTile(a + new Vec2(32f, 0)) }));
            }
            sim.Apply(new PlaceWall(core + new Vec2(-20, 14), core + new Vec2(20, 14), "plank"));
            sim.Apply(new PlaceWall(core + new Vec2(-20, -14), core + new Vec2(20, -14), "plank"));
            sim.Apply(new DebugSetPhase("day"));
            int runner = sim.Content.Tables.FindEnemy("runner");
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                var home = i % 2 == 0 ? new Vec2(-40f, 60f) : new Vec2(40f, 60f);
                float a = i * 0.37f, r = 2f + (i % 13);
                int id = sim.World.SpawnEnemy(runner, home + new Vec2(DetMath.Cos(a), DetMath.Sin(a)) * r);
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
            output.WriteLine($"CURVE rules {rules}, {made} roamers: enemies {enemies:0.00} ms a tick, crowd spacing {crowd:0.00} ms a tick");
            Assert.True(made >= count * 0.95, $"{made} of {count}");
        }
    }
}
