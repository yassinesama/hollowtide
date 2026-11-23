using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// His case 15 (14 Nov, shot 14-04-59): runners went up the left cliff of the right canyon beside his wall. Rule: no enemy changes height off
    /// a ramp. On the cliff and ramp test map (a plateau north of y 0, its ramp from x -3 to 3), crowds of runners are pressed against the cliff,
    /// above it and below it, and every tick each runner's cell is compared with its last: a change of level is allowed only between two ramp cells.
    /// </summary>
    public class RunnerClimbTests
    {
        readonly ITestOutputHelper output;
        public RunnerClimbTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Sim(int rules)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json"));
            // The fire as it was when the corner case was found (4 by 4; content fd9a7de made it 6): the scene is about the cliff, not the fire.
            var c = G.Content();
            c.Buildings["hearthfire"]["tiles"] = 4;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            sim.World.Rules = rules;
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugSetPhase("Night"));
            sim.Apply(new DebugHeroGodMode(true));
            return sim;
        }

        /// <summary>Runs the crowd for the seconds and returns the steps that changed level off a ramp, with where.</summary>
        List<string> Climbs(Hollowtide.Game.Sim sim, List<int> ids, int seconds)
        {
            var g = sim.World.Grid;
            var e = sim.World.Enemies;
            var last = new Dictionary<int, int>();
            var bad = new List<string>();
            foreach (int id in ids) if (e.TryResolve(id, out int s)) last[id] = g.CellOf(new Vec2(e.x[s], e.y[s]));
            for (int t = 0; t < seconds * 20; t++)
            {
                sim.Tick();
                if (sim.State.Clock.Phase != Phase.Night) sim.Apply(new DebugSetPhase("Night"));
                foreach (int id in ids)
                {
                    if (!e.TryResolve(id, out int s) || !last.TryGetValue(id, out int was)) continue;
                    int now = g.CellOf(new Vec2(e.x[s], e.y[s]));
                    if (g.level[now] != g.level[was] && !(g.ramp[now] && g.ramp[was]) && !ThroughARamp(g, was, now))
                        bad.Add($"t={t / 20f:0.0}s runner {id} from {g.CellCentre(was)} (level {g.level[was]}{(g.ramp[was] ? ", ramp" : "")}) to {g.CellCentre(now)} (level {g.level[now]}{(g.ramp[now] ? ", ramp" : "")}) state {e.state[s]} unstick {e.unstickLeft[s]:0.0} at ({e.x[s]:0.00},{e.y[s]:0.00})");
                    last[id] = now;
                }
            }
            return bad;
        }

        /// <summary>A diagonal move within one tick that went by a side cell: allowed when one side cell is a legal step from both ends (same level, or ramp to ramp).</summary>
        static bool ThroughARamp(Grid g, int a, int b)
        {
            int ax = a % g.Width, ay = a / g.Width, bx = b % g.Width, by = b / g.Width;
            if (System.Math.Abs(ax - bx) != 1 || System.Math.Abs(ay - by) != 1) return false;
            foreach (int m in new[] { ay * g.Width + bx, by * g.Width + ax })
                if (Legal(g, a, m) && Legal(g, m, b)) return true;
            return false;
        }

        static bool Legal(Grid g, int a, int b) => g.level[a] == g.level[b] || (g.ramp[a] && g.ramp[b]);

        static List<int> Crowd(Hollowtide.Game.Sim sim, float x0, float x1, float y0, float y1)
        {
            int runner = sim.Content.Tables.FindEnemy("runner");
            var ids = new List<int>();
            for (float y = y0; y <= y1; y += 0.8f)
                for (float x = x0; x <= x1; x += 0.8f)
                {
                    int id = sim.World.SpawnEnemy(runner, new Vec2(x, y), -1);
                    if (id != 0) ids.Add(id);
                }
            return ids;
        }

        [Theory]
        [InlineData(World.RulesOneWood, false)]
        [InlineData(World.RulesNow, true)]
        public void A_crowd_on_the_plateau_going_down_takes_the_ramp_and_never_the_cliff(int rules, bool held)
        {
            var sim = Sim(rules);
            var ids = Crowd(sim, 6f, 20f, 0.6f, 4f);                 // on top, beside the edge, the fire below and the ramp to the west
            var bad = Climbs(sim, ids, 40);
            foreach (var b in bad) output.WriteLine(b);
            if (held) Assert.True(bad.Count == 0, $"{bad.Count} steps changed level off the ramp; first: {(bad.Count > 0 ? bad[0] : "")}");
            else Assert.NotEmpty(bad);                               // level 14: the corner beside the ramp let them off the cliff
        }

        [Theory]
        [InlineData(World.RulesOneWood)]
        [InlineData(World.RulesNow)]
        public void A_crowd_held_by_a_wall_beside_the_cliff_never_climbs_it(int rules)
        {
            var sim = Sim(rules);
            // His canyon: a wall across the low ground just south of the cliff foot, the crowd between it and the cliff.
            sim.Apply(new DebugGive("wood", 3000)); sim.Apply(new DebugGive("plank", 1000)); sim.Apply(new DebugGive("block", 500));   // 18 Nov: content 6453624d prices
            var wall = sim.Apply(new PlaceWall(new Vec2(4, -5), new Vec2(30, -5), "stone"));
            Assert.True(wall.Ok, wall.ToString());
            var ids = Crowd(sim, 8f, 22f, -4.4f, -0.6f);
            var bad = Climbs(sim, ids, 40);
            foreach (var b in bad) output.WriteLine(b);
            Assert.True(bad.Count == 0, $"{bad.Count} steps changed level off the ramp; first: {(bad.Count > 0 ? bad[0] : "")}");
        }

        /// <summary>
        /// 16 Nov, rules 20 (Yassine: "Never in the game can a unit go from floor 0 to floor 1 without the ramp ... it should act like a wall"): the
        /// slope's sides are walls. The hero walks across the slope's foot sideways on 19; on 20 he never steps onto or off it over a side, and a
        /// click on the plateau from the side still gets him up by the ramp.
        /// </summary>
        [Theory]
        [InlineData(World.RulesNightClear, false)]
        [InlineData(World.RulesNow, true)]
        public void The_hero_never_steps_onto_the_slope_over_its_side(int rules, bool walled)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "test-cliff-ramp.json"));
            // the sides shut as rules 20 has them (limits "rampSideStepMetres" 0); rules 102 opens a step of a metre or less (RampSidesTests)
            var sim = G.New(map: map, o: new SimOptions { IgnoreFog = true, FireCannotGoOut = true, Rules = rules }, tweak: c => c.Tables.RampSideStepMetres = 0f);
            sim.Apply(new DebugWaveMultiplier(0));
            sim.Apply(new DebugHeroGodMode(true));
            sim.Apply(new DebugBuildRadius(0));
            var g = sim.World.Grid;
            bool Sideways(int a, int b)
            {
                if (g.level[a] != g.level[b] || g.ramp[a] == g.ramp[b]) return false;
                int r = g.ramp[a] ? a : b, o = g.ramp[a] ? b : a;
                if (g.RampRise[r] >= 1f) return false;
                float dx = o % g.Width - r % g.Width, dy = o / g.Width - r / g.Width;
                return System.Math.Abs(dx * g.RampUpX[r] + dy * g.RampUpY[r]) / (float)System.Math.Sqrt(dx * dx + dy * dy) < 0.7f;
            }
            int Walk(Vec2 to, int seconds)
            {
                Assert.True(sim.Apply(new HeroMove(to)).Ok);
                int bad = 0, last = g.CellOf(sim.State.Hero.Pos);
                for (int t = 0; t < seconds * 20; t++)
                {
                    sim.Tick();
                    int now = g.CellOf(sim.State.Hero.Pos);
                    if (now != last && Sideways(last, now)) bad++;
                    last = now;
                }
                return bad;
            }
            Assert.True(sim.Apply(new HeroMove(G.T(8, -4))).Ok);
            for (int t = 0; t < 20 * 30; t++) sim.Tick();
            int across = Walk(G.T(-8, -4), 30);                                                // along the low ground, across the slope's foot
            if (walled) Assert.Equal(0, across); else Assert.True(across > 0, "19: he walks over the slope's side");
            int up = Walk(G.T(12, 6), 60);                                                     // a click on the plateau, from the side
            Assert.Equal(1, g.level[g.CellOf(sim.State.Hero.Pos)]);
            if (walled) Assert.Equal(0, up);
        }
    }
}
