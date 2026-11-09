using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 9 Nov, the belt test bed: a map flag that keeps the day, and an admin switch that keeps the pile full.
    public class TestBedTests
    {
        [Fact]
        public void A_dayOnly_map_stays_in_daylight_and_never_ends()
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "first.json")));
            j["dayOnly"] = true;
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/first"), G.Content(), 1, new SimOptions());
            for (int t = 0; t < 20 * 60 * 20; t++) sim.Tick();                                   // twenty minutes
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(1, sim.State.Clock.Day);
            Assert.Equal(Outcome.Running, sim.Outcome);
        }

        [Fact]
        public void An_endless_swarm_with_fromMinute_holds_off_till_then()
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "equilibrium.json")));
            j["endless"]["fromMinute"] = 3;
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(j.ToString(), "maps/equilibrium"), G.Content(), 1, new SimOptions { FireCannotGoOut = true });
            int Walkers()
            {
                int n = 0;
                for (int s = 0; s < sim.World.Enemies.High; s++) if (sim.World.Enemies.IsAlive(s) && !sim.Content.Tables.Enemies[sim.World.Enemies.Kind[s]].Stationary) n++;
                return n;
            }
            for (int t = 0; t < 20 * 60 * 2; t++) sim.Tick();
            Assert.Equal(0, Walkers());                                                          // two minutes in: nothing yet
            for (int t = 0; t < 20 * 60 * 2; t++) sim.Tick();
            Assert.True(Walkers() > 0, "the swarm came after minute 3");
        }

        [Fact]
        public void EndlessPile_keeps_the_pile_while_on_and_spends_again_when_off()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            int Wood() => sim.State.Pile.TryGetValue("wood", out int n) ? n : 0;
            Assert.True(sim.Apply(new EndlessPile(true)).Ok);
            int before = Wood();
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { G.T(3, 6), G.T(11, 6) })).Ok);
            Assert.Equal(before, Wood());
            Assert.True(sim.Apply(new EndlessPile(false)).Ok);
            Assert.True(sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { G.T(3, 8), G.T(11, 8) })).Ok);
            Assert.True(Wood() < before, "spends again once off");
        }
    }
}

namespace Hollowtide.Sim.Tests.Game
{
    // 9 Nov: a cone shot (flame tower, pyromancer) hits at once, so the world draws the jet from the event: Other the aimed enemy, Amount the aim.
    public class ConeShotEventTests
    {
        [Fact]
        public void A_flame_towers_shot_names_its_target_and_aims_at_it()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            var tower = sim.Apply(new PlaceBuilding("flame_tower", G.Foot(6, 2, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * 30);
            sim.World.FillTower(tower.Id, 1f);
            sim.Apply(new DebugSetPhase("night"));
            var at = G.Foot(6, 2, 2) + new Vec2(3f, 0);                                           // due east
            int enemy = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_post") >= 0 ? sim.Content.Tables.FindEnemy("test_post") : sim.Content.Tables.FindEnemy("runner"), at, -1);
            SimEvent? shot = null;
            for (int t = 0; t < 20 * 5 && shot == null; t++)
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.ShotFired && e.Id == tower.Id) { shot = e; break; }
            Assert.True(shot.HasValue, "the flame tower fired");
            Assert.Equal(enemy, shot.Value.Other);
            Assert.InRange(shot.Value.Amount, -20f, 20f);                                          // aimed east
        }
    }
}
