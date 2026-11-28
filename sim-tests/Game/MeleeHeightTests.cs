#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 22 Nov (board melee-height, Yassine: "The ox manages to charge turret that are way higher. It shouldn't and that's a general thing for
    /// mele attacking higher points"): a close-combat monster (a blow, a charge, a smash) only strikes what stands on the floor it walks on.
    /// A tower on raised ground with no ramp to it is out of reach from below: it walks on (and the stuck watch, on in every test, finds it
    /// never stood still). A shooter shoots up at it when its arrow's flight clears the cliff (rules 112).
    /// </summary>
    public class MeleeHeightTests
    {
        readonly ITestOutputHelper output;
        public MeleeHeightTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>The ground round the tower.</summary>
        public enum Ground
        {
            /// <summary>A raised strip ending 8 m west of the road (the road bends round its end); the tower on its north edge, right ahead of the monster, above the cliff.</summary>
            Shelf,
            /// <summary>The same strip with a slope up its north face from its west end (rules 92: a tower may stand on a slope's top); the tower on the slope's top tiles at the strip's corner, the road bending round the corner below it.</summary>
            ShelfSlopeTop,
            /// <summary>The strip across the whole road, a slope up its north edge and down its south edge; the tower on its top beside the road.</summary>
            Crossing,
        }

        /// <summary>The monster coming south from 45 m out past a tower on raised ground; the tower's points lost in a minute (it cannot fall).</summary>
        float TowerLoss(string kind, Ground ground, int rules = World.RulesNow)
        {
            if (ground == Ground.ShelfSlopeTop) rules = System.Math.Min(rules, World.RulesNoSlope - 1);   // 26 Nov, rules 127 (FTT-097): no tower stands on a slope any more; the case plays the last level where one could
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var c0 = G.Content();
            ((Newtonsoft.Json.Linq.JObject)c0.Limits)["rampSideStepMetres"] = 1;   // rules 102 as the game plays it: a slope's side open where the step is a metre or less
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c0, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var g = sim.World.Grid;
            float west = ground == Ground.Crossing ? h.x - 40 : h.x - 8f;
            for (float x = west; x <= h.x + 40; x += 0.5f)
                for (float y = h.y + 12; y <= h.y + 32; y += 0.5f)
                {
                    int c = g.CellOf(new Vec2(x, y));
                    if (c >= 0) g.level[c] = 1;
                }
            var strip = new[] { new Vec2(west, h.y + 12), new Vec2(h.x + 40, h.y + 12), new Vec2(h.x + 40, h.y + 32.5f), new Vec2(west, h.y + 32.5f) };
            Vec2 at;
            if (ground == Ground.Crossing)
            {
                float north = g.CellCentre(g.CellOf(new Vec2(h.x, h.y + 32))).y + g.CellSize * 0.5f, south = g.CellCentre(g.CellOf(new Vec2(h.x, h.y + 12))).y - g.CellSize * 0.5f;
                g.MarkRamp(new Vec2(h.x - 5, north), new Vec2(h.x + 3, north), strip, 6f, true);
                g.MarkRamp(new Vec2(h.x - 5, south), new Vec2(h.x + 3, south), strip, 6f, true);
                at = new Vec2(h.x - 1, h.y + 22);
            }
            else if (ground == Ground.ShelfSlopeTop)
            {
                int top = g.CellOf(new Vec2(west, h.y + 32));
                float edge = g.CellCentre(top).y + g.CellSize * 0.5f;   // the strip's north edge on the cell lines
                g.MarkRamp(new Vec2(west, edge), new Vec2(west + 6, edge), strip, 6f, true);
                at = new Vec2(west + 1, edge);
            }
            else at = new Vec2(h.x - 4, h.y + 30.5f);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(at, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            var w = sim.World;
            w.MarkFlowDirty();
            G.Run(sim, Ticks * 10);
            w.Buildings.TryResolve(tower.Id, out int tb);
            w.Buildings.items[tb].Protected = true;
            w.Buildings.items[tb].Hp = w.Buildings.items[tb].MaxHp = 1e6f;
            if (ground != Ground.ShelfSlopeTop) Assert.Equal(1, g.level[g.CellOf(w.Buildings.items[tb].Pos)]);
            else Assert.True(w.FootprintOnRamp(w.Buildings.items[tb].Kind, w.Buildings.items[tb].Pos), "the tower stands on the slope's top");
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), new Vec2(h.x, h.y + 45), -1);
            w.Enemies.TryResolve(id, out int s);
            w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f;
            float closest = float.MaxValue;
            for (int t = 0; t < Ticks * 60; t++)
            {
                sim.Tick();
                if (!w.Enemies.TryResolve(id, out s)) break;
                closest = System.Math.Min(closest, Vec2.Dist(new Vec2(w.Enemies.x[s], w.Enemies.y[s]), w.Buildings.items[tb].Pos));
            }
            float lost = 1e6f - w.Buildings.items[tb].Hp;
            output.WriteLine($"rules {rules}, {kind}, {ground}: came within {closest:0.0} m, tower lost {lost:0}");
            return lost;
        }

        [Theory]
        [InlineData(Ground.Shelf)]
        [InlineData(Ground.ShelfSlopeTop)]
        public void The_ox_below_a_raised_tower_does_not_strike_it(Ground ground)
        {
            float before = TowerLoss("rift_ox", ground, World.RulesMeleeHeight - 1);
            if (ground == Ground.ShelfSlopeTop) Assert.True(before > 0, "before: it struck up the cliff at the tower on the slope's top");
            Assert.Equal(0f, TowerLoss("rift_ox", ground));
        }

        [Fact]
        public void The_ox_that_walks_up_a_ramp_to_the_tower_strikes_it()
        {
            Assert.True(TowerLoss("rift_ox", Ground.Crossing) > 0, "on the tower's floor it charges it");
        }

        /// <summary>23 Nov: rules 111 stopped the arrow at the cliff; rules 112 lets its flight decide (his "a curved shoot can reach"): the tower near
        /// the edge is shot from below, its flight clearing the cliff; the one on a slope's top too.</summary>
        [Theory]
        [InlineData(Ground.Shelf)]
        [InlineData(Ground.ShelfSlopeTop)]
        public void An_archer_below_shoots_the_raised_tower_its_flight_reaches(Ground ground)
        {
            Assert.True(TowerLoss("bone_archer", ground) > 0, "arrows go up");
            if (ground == Ground.Shelf) Assert.Equal(0f, TowerLoss("bone_archer", ground, World.RulesShotNoCliff));
        }
    }
}
