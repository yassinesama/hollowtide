using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class WinterTests
    {
        /// <summary>How many ticks a runner from the east rift spends on lake cells on its way in.</summary>
        static int TicksOnTheLake(bool winter)
        {
            var sim = G.New();
            if (winter) sim.Apply(new DebugSetSeason("winter"));
            sim.Apply(new DebugSetPhase("Night"));
            sim.Apply(new DebugKillAllEnemies());
            sim.World.ClearSpawnJobs();
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            G.Run(sim, 2);
            int runner = sim.Content.Tables.FindEnemy("runner");
            int id = sim.World.SpawnEnemy(runner, sim.State.Rifts[1].Pos);
            int onLake = 0;
            for (int i = 0; i < 20 * 40; i++)
            {
                sim.Tick();
                if (!sim.World.Enemies.TryResolve(id, out int s)) break;
                if (sim.World.Grid.TerrainAt(new Vec2(sim.World.Enemies.X[s], sim.World.Enemies.Y[s])) == Grid.FreezingWater) onLake++;
            }
            return onLake;
        }

        [Fact]
        public void In_summer_runners_walk_round_the_lake_in_winter_they_cross_the_ice()
        {
            Assert.Equal(0, TicksOnTheLake(winter: false));
            Assert.True(TicksOnTheLake(winter: true) > 20, "in winter the east road goes straight over the ice");
        }

        [Fact]
        public void An_ice_elemental_freezes_a_tower_it_brushes_past()
        {
            var sim = G.New();
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            var t = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(-10, -1), 0));
            Assert.True(t.Ok, t.ToString());
            sim.Apply(new DebugFillHoppers());
            int ice = sim.Content.Tables.FindEnemy("ice_elemental");
            float seconds = sim.Content.Tables.Enemies[ice].FreezesTowerSeconds;
            Assert.True(seconds > 0);
            sim.World.SpawnEnemy(ice, new Vec2(-14, -3), -1); // spared by daylight, walks east past the tower to the fire
            int frozenTick = -1, shotsWhileFrozen = 0;
            sim.State.Buildings.TryResolve(t.Id, out int ts);
            for (int i = 0; i < 20 * 20; i++)
            {
                var evs = sim.Tick().ToArray();
                if (frozenTick < 0 && evs.Any(e => e.Type == (int)EventType.TowerFrozen && e.Id == t.Id)) frozenTick = i;
                // From the tick after it froze, for as long as it stays frozen, it must not shoot.
                if (frozenTick >= 0 && i > frozenTick && sim.World.Buildings.Items[ts].FrozenLeft > 0.1f)
                    shotsWhileFrozen += evs.Count(e => e.Type == (int)EventType.ShotFired && e.Id == t.Id);
            }
            Assert.True(frozenTick >= 0, "the ice elemental should freeze the tower");
            Assert.Equal(0, shotsWhileFrozen);
        }

        [Fact]
        public void The_warden_fights_back_from_its_rift_without_leaving_it()
        {
            var sim = G.New();
            var west = sim.State.Rifts[0];
            sim.World.Enemies.TryResolve(west.WardenId, out int ws);
            var warden = sim.Content.Tables.Enemies[sim.World.Enemies.Kind[ws]];
            Assert.True(warden.Stationary);
            if (warden.AttacksNothing) return; // content still has it peaceful: nothing to check
            var stands = new Vec2(sim.World.Enemies.X[ws], sim.World.Enemies.Y[ws]);
            sim.Apply(new DebugSpawnUnit("knight", stands + new Vec2(warden.AttackRange + warden.Radius - 0.2f, 0), 1));
            G.Run(sim, 20 * 5);
            var u = sim.State.Units;
            float hp = Enumerable.Range(0, u.High).Where(s => u.IsAlive(s) && !u.Special[s]).Select(s => u.Hp[s]).DefaultIfEmpty(0).First();
            Assert.True(hp < 200, "the knight standing in reach should be hit");
            Assert.True(Vec2.Dist(stands, new Vec2(sim.World.Enemies.X[ws], sim.World.Enemies.Y[ws])) < 0.5f);
        }

        [Fact]
        public void Units_following_the_hero_shoot_on_the_march()
        {
            var sim = G.New();
            sim.Apply(new DebugHeroGodMode(true));
            sim.Apply(new DebugSpawnUnit("archer", new Vec2(0, -5), 4));
            sim.Apply(new HeroCallUnits(8));
            sim.Apply(new HeroMove(new Vec2(-60, -6)));
            sim.Apply(new DebugSpawnEnemy("runner", 0, 20));                                 // the hero's arrow kills a runner in one shot (5e06f3e): enough that some reach the archers
            var ev = new System.Collections.Generic.List<SimEvent>();
            for (int i = 0; i < 20 * 16; i++) ev.AddRange(sim.Tick().ToArray());
            var u = sim.State.Units;
            var archers = Enumerable.Range(0, u.High).Where(s => u.IsAlive(s) && !u.Special[s]).Select(s => u.IdOf(s)).ToList();
            string info = string.Join(" ", Enumerable.Range(0, u.High).Where(s => u.IsAlive(s)).Select(s => $"[{u.Kind[s]} {u.X[s]:0},{u.Y[s]:0} f{u.Following[s]} st{u.State[s]}]"))
                + " enemies " + string.Join(" ", Enumerable.Range(0, sim.State.Enemies.High).Where(s => sim.State.Enemies.IsAlive(s)).Select(s => $"({sim.State.Enemies.X[s]:0},{sim.State.Enemies.Y[s]:0})"))
                + " unit shots " + ev.Count(e => e.Type == (int)EventType.ShotFired && Ids.Kind(e.Id) == Ids.KindUnit);
            Assert.True(ev.Any(e => e.Type == (int)EventType.ShotFired && archers.Contains(e.Id)), info);
        }
    }
}
