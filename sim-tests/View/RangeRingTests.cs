using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Hollowtide.Bridge;
using Hollowtide.View;
using Xunit;

namespace Hollowtide.Sim.Tests.View
{
    /// <summary>17 Nov (Yassine wants the ranges of units and buildings, not only towers): the render state carries the sim's own numbers for the rings.</summary>
    public class RangeRingTests
    {
        [Fact]
        public void The_rings_read_the_sims_own_ranges()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugGive("wood", 500));
            var t = sim.Content.Tables;
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(8, -8), 0));
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", G.OnNode(sim, "lumber_camp", "woods", new Vec2(-7, 9)), 0));
            Assert.True(tower.Ok && camp.Ok, $"{tower} {camp}");
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(4, 4), 1)).Ok);
            int runner = sim.World.SpawnEnemy(t.FindEnemy("runner"), new Vec2(20, 20), -1);
            sim.Tick();
            var snap = new RenderSnapshot(Caps.Default(false));
            var filler = new SnapshotFiller(sim);
            filler.Fill(snap);
            Assert.Equal(sim.State.Hero.Weapon == Weapon.Sword ? sim.Content.Hero.SwordRange : sim.Content.Hero.BowRange, snap.HeroRange);
            Assert.True(sim.Apply(new HeroToggleWeapon()).Ok);
            sim.Tick();
            filler.Fill(snap);
            Assert.Equal(sim.State.Hero.Weapon == Weapon.Sword ? sim.Content.Hero.SwordRange : sim.Content.Hero.BowRange, snap.HeroRange);
            for (int i = 0; i < snap.BuildingCount; i++)
            {
                if (snap.BuildingId[i] == tower.Id) Assert.Equal(t.Buildings[t.FindBuilding("arrow_tower")].Range, snap.BuildingReach[i]);
                if (snap.BuildingId[i] == camp.Id) Assert.Equal(t.Buildings[t.FindBuilding("lumber_camp")].WorkRadius, snap.BuildingReach[i]);
            }
            Assert.True(sim.World.Enemies.TryResolve(runner, out int es));
            var rk = t.Enemies[t.FindEnemy("runner")];
            Assert.Equal(rk.AttackRange + rk.Radius, snap.Enemies.Range[es]);
            bool knight = false;
            for (int i = 0; i < snap.Units.High; i++)
                if (snap.Units.Alive[i] && t.Units[snap.Units.Kind[i]].Name == "knight") { knight = true; Assert.Equal(t.Units[snap.Units.Kind[i]].Range, snap.Units.Range[i]); }
            Assert.True(knight);
        }
    }
}
