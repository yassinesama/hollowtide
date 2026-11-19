using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, rules 53 (Yassine via design, "Spice" 3: bats as saboteurs): a bat with "targets": "least_guarded" goes for the building the
    /// fewest sky shooting towers cover, not the nearest one.
    /// </summary>
    public class SaboteurBatTests
    {
        readonly ITestOutputHelper output;
        public SaboteurBatTests(ITestOutputHelper o) { output = o; }

        (int covered, int bare) Night(int rules)
        {
            var c = G.Content();
            ((JObject)c.Enemies["bat"])["targets"] = "least_guarded";
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 2000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var near = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(h + new Vec2(8, 10), 3), 0));      // near the bat, under a tower
            var far = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(h + new Vec2(-14, -10), 3), 0));    // farther, bare
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(12, 10), 2), 0));
            Assert.True(near.Ok, near.ToString()); Assert.True(far.Ok, far.ToString()); Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int bat = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("bat"), h + new Vec2(10, 24), -1);
            Assert.True(sim.World.Enemies.TryResolve(bat, out int bs));
            sim.World.Enemies.hp[bs] = sim.World.Enemies.maxHp[bs] = 1e6f;   // it lives to choose
            int atNear = 0, atFar = 0;
            for (int k = 0; k < 20 * 30; k++)
                foreach (var ev in G.Run(sim, 1))
                    if (ev.Type == CoreEvents.EnemyStruck && ev.Id == bat) { if (ev.Other == near.Id) atNear++; if (ev.Other == far.Id) atFar++; }
            output.WriteLine($"rules {rules}: blows on the covered sawmill {atNear}, on the bare one {atFar}");
            return (atNear, atFar);
        }

        /// <summary>19 Nov night (ui's bat alert): the snapshot names the building the bat picked from its first tick, before any blow.</summary>
        [Fact]
        public void The_snapshot_names_the_bats_pick_before_it_strikes()
        {
            var c = G.Content();
            ((JObject)c.Enemies["bat"])["targets"] = "least_guarded";
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 2000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var near = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(h + new Vec2(8, 10), 3), 0));
            var far = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(h + new Vec2(-14, -10), 3), 0));
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(12, 10), 2), 0));
            Assert.True(near.Ok && far.Ok && tower.Ok);
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int bat = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("bat"), h + new Vec2(10, 24), -1);
            Assert.True(sim.World.Enemies.TryResolve(bat, out int bs));
            sim.Tick();
            var snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.Default(false));
            new Hollowtide.View.SnapshotFiller(sim).Fill(snap);
            Assert.Equal(far.Id, snap.Enemies.Chase[bs]);
            Assert.Equal(0, snap.Enemies.Target[bs]);   // not striking yet
        }

        [Fact]
        public void A_saboteur_bat_goes_for_the_least_guarded_building()
        {
            var before = Night(World.RulesSaboteur - 1);
            Assert.Equal(0, before.bare);
            var now = Night(World.RulesNow);
            Assert.True(now.bare > 0, "it struck the bare sawmill");
            Assert.Equal(0, now.covered);
        }
    }
}
