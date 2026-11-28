using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, rules 55 (Yassine via design, "Spice" 5: the skeleton catapult): slow, it stops at its own range, longer than the arrow tower's,
    /// and lobs rocks (its own projectile, ShotFired and the landing) at towers, and with none in reach at walls, stone too ("siegeWalls").
    /// </summary>
    public class SiegeCatapultTests
    {
        readonly ITestOutputHelper output;
        public SiegeCatapultTests(ITestOutputHelper o) { output = o; }

        const string Row = "{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 300, \"speed\": 1, \"size\": 1.8, \"range\": 22, \"damage\": 40, \"attacksPerSecond\": 0.3, \"windupSeconds\": 0.5, \"targets\": \"tower_or_refiner\", \"projectile\": \"skullRock\", \"projectileSpeed\": 18, \"siegeWalls\": true, \"siegeHoldSeconds\": 999, \"siegeStepTiles\": 6, \"siegeCloseShare\": 0.5}";   // rules 79's roll held off: these are about where it lobs from (SiegePushTests has the roll)

        Hollowtide.Game.Sim New(int rules)
        {
            var c = G.ShortestWalk(G.Content());   // staged walks past placed towers and walls
            c.Enemies["test_catapult"] = JObject.Parse(Row);
            ((JObject)c.Buildings["arrow_tower"])["range"] = 18;   // 19 Nov night: content's arrow tower reaches 24 now; these scenes are a 22 m lob against an 18 m tower
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 5000)).Ok);
            return sim;
        }

        [Fact]
        public void It_shoots_the_arrow_tower_from_beyond_the_towers_reach()
        {
            var sim = New(World.RulesNow);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 8), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(tower.Id, out int tb); sim.World.Buildings.items[tb].Protected = true;
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int cat = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_catapult"), h + new Vec2(0, 45), -1);
            int rocks = 0, hitsOnIt = 0, rock = sim.Content.Tables.Projectiles.Find("skullRock");
            for (int t = 0; t < 20 * 60; t++)
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Type == CoreEvents.ShotFired && ev.Id == cat && ev.Kind == rock && ev.Other == tower.Id) rocks++;
                    if (ev.Type == CoreEvents.Hit && ev.Id == cat && ev.Amount > 0) hitsOnIt++;
                }
            Assert.True(sim.World.Enemies.TryResolve(cat, out int cs), "it is still alive");
            float gap = Vec2.Dist(new Vec2(sim.World.Enemies.x[cs], sim.World.Enemies.y[cs]), sim.World.Buildings.items[tb].Pos);
            output.WriteLine($"rocks at the tower {rocks}, the tower's hits on it {hitsOnIt}, standing {gap:0.0} m from the tower, the tower reaches {sim.World.TowerReach(sim.World.Buildings.items[tb]):0.0} m");
            Assert.True(rocks >= 3, $"{rocks} rocks");
            Assert.Equal(0, hitsOnIt);
        }

        /// <summary>
        /// 19 Nov night, rules 65 (world on the moved abbey map: one walked up a corridor and threw at an arrow tower from 9 m, inside its reach):
        /// a rock ridge between it and the tower no longer brings it in; it lobs over from its own range.
        /// </summary>
        float OverARidge(int rules)
        {
            var sim = New(rules);
            var h = sim.State.Hearthfire.Pos;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 8), 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * 10);
            var g = sim.World.Grid;
            for (float x = h.x - 10; x <= h.x + 10; x += 0.5f)
                for (float y = h.y + 20; y <= h.y + 22; y += 0.5f) { int c = g.CellOf(new Vec2(x, y)); if (c >= 0) g.terrain[c] = Grid.Mountain; }
            sim.World.MarkFlowDirty();
            sim.World.Buildings.TryResolve(tower.Id, out int tb); sim.World.Buildings.items[tb].Protected = true;
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int cat = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("test_catapult"), h + new Vec2(0, 45), -1);
            float firstGap = -1;
            for (int t = 0; t < 20 * 90 && firstGap < 0; t++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == CoreEvents.ShotFired && ev.Id == cat && ev.Other == tower.Id && firstGap < 0 && sim.World.Enemies.TryResolve(cat, out int cs))
                        firstGap = Vec2.Dist(new Vec2(sim.World.Enemies.x[cs], sim.World.Enemies.y[cs]), sim.World.Buildings.items[tb].Pos);
            output.WriteLine($"rules {rules}, a rock ridge between: first rock at the tower thrown from {firstGap:0.0} m (the tower reaches {sim.World.TowerReach(sim.World.Buildings.items[tb]):0.0} m)");
            return firstGap;
        }

        [Fact]
        public void Over_a_rock_ridge_it_still_shoots_from_its_own_range()
        {
            float before = OverARidge(World.RulesLobs - 1), now = OverARidge(World.RulesNow);
            Assert.True(before < 0 || before < 18f, $"before, from {before:0.0} m");
            Assert.True(now > 18f, $"now from {now:0.0} m");
        }

        [Fact]
        public void With_nothing_else_in_reach_it_lobs_at_a_stone_wall_at_full_strength()
        {
            float Lost(int rules)
            {
                var sim = New(rules);
                var h = sim.State.Hearthfire.Pos;
                float y = h.y + 14;
                Assert.True(sim.Apply(new PlaceWall(new Vec2(h.x - 30, y), new Vec2(h.x + 30, y), "stone")).Ok);
                G.Run(sim, 20 * 30);
                Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
                Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
                var w = sim.World;
                float WallHp() => Enumerable.Range(0, w.Walls.High).Where(w.Walls.IsAlive).Sum(i => w.Walls.items[i].Hp);
                float before = WallHp();
                w.SpawnEnemy(sim.Content.Tables.FindEnemy("test_catapult"), new Vec2(h.x, y + 30), -1);
                for (int t = 0; t < 20 * 60; t++) sim.Tick();
                float lost = before - WallHp();
                output.WriteLine($"rules {rules}: stone wall hit points lost in a minute {lost:0}");
                return lost;
            }
            float before = Lost(GameRules.RulesSiege - 1), now = Lost(World.RulesNow);
            Assert.True(now > before * 2f && now > 0, $"{now} now, {before} before");
        }
    }
}
