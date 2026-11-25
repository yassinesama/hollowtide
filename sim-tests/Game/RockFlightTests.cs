#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 25 Nov, rules 122, card towers-rock (his words: "Turret can't see through too. But don't re-tune anything. just make the rule"): rock
    /// stands limits.json "rockTopMetres" above its ground for an arrow's flight. On flat ground an arrow tower 12 m from a monster held still;
    /// a ridge of rock 2 m wide runs across the line, close to the monster or in the middle. A flight below the rock's top stops, one above it
    /// goes over.
    /// </summary>
    public class RockFlightTests
    {
        readonly ITestOutputHelper output;
        public RockFlightTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>Hits by the tower on the held monster in 6 s. ridgeAt: metres from the tower to the ridge's middle (0: no ridge).</summary>
        int Shoot(float ridgeAt, float rockTop, int rules = World.RulesNow)
        {
            var c = G.Content();
            var l = (JObject)c.Limits;
            l["shotFlights"] = new JObject { ["arrow"] = new JObject { ["arcPerMetre"] = 0.2083, ["arcMaxMetres"] = 2.5 } };
            l["towerShotFromMetres"] = 4; l["unitShotFromMetres"] = 1.2; l["shotAimMetres"] = 1; l["rockTopMetres"] = rockTop;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 9000));
            var w = sim.World; var g = w.Grid;
            var h = sim.State.Hearthfire.Pos;
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 12), 2), 0));
            Assert.True(t.Ok, t.ToString());
            Assert.True(w.Buildings.TryResolve(t.Id, out int ts));
            var tower = w.Buildings.items[ts].Pos;
            Assert.True(sim.Apply(new HeroMove(h + new Vec2(0, -10))).Ok);
            var at = tower + new Vec2(0, 12);
            if (ridgeAt > 0)
            {
                float y = g.CellCentre(g.CellOf(tower + new Vec2(0, ridgeAt))).y;
                g.MarkMountain(new[] { new Vec2(tower.x - 20, y - 1), new Vec2(tower.x + 20, y - 1), new Vec2(tower.x + 20, y + 1), new Vec2(tower.x - 20, y + 1) });
                w.MarkFlowDirty();
            }
            G.Run(sim, Ticks * 10);
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int e = w.SpawnEnemy(sim.Content.Tables.FindEnemy("husk"), at, -1);
            int hits = 0;
            for (int tick = 0; tick < Ticks * 6; tick++)
            {
                if (w.Enemies.TryResolve(e, out int es)) { w.Enemies.hp[es] = w.Enemies.maxHp[es] = 1e6f; w.Enemies.x[es] = at.x; w.Enemies.y[es] = at.y; }
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.Hit && ev.Id == e && ev.Other == t.Id) hits++;
            }
            output.WriteLine($"rules {rules}, rock top {rockTop} m, ridge {(ridgeAt > 0 ? ridgeAt + " m from the tower" : "none")}: {hits} hits");
            return hits;
        }

        [Fact]
        public void A_ridge_near_the_monster_hides_it_and_no_ridge_does_not()
        {
            var open = Shoot(0, 2.5f);
            Assert.True(open > 0, "nothing in the way: shot");
            var hidden = Shoot(10, 2.5f);
            Assert.Equal(0, hidden);   // its pick and its shot read the same flight (InTowerReach): it holds fire
        }

        [Fact]
        public void The_arc_goes_over_a_low_rock_in_the_middle_of_the_shot()
        {
            Assert.True(Shoot(6, 2.5f) > 0, "the arc is 4.6 m up over the middle, the rock 2.5 m");
            Assert.Equal(0, Shoot(6, 99f));   // rock as tall as anything: every arrow stopped
            Assert.Equal(0, Shoot(10, 99f));
            Assert.Equal(0, Shoot(6, 2.5f, World.RulesRockTop - 1));   // before: rock on flat ground stopped every arrow
        }
    }
}
