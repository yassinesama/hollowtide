using System;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov evening, Yassine on the 17:52 build: "my hero can climb down the canyon". The canyon edge is a wall for the hero like for anything on foot.
    public class CanyonWalkTests
    {
        readonly ITestOutputHelper output;
        public CanyonWalkTests(ITestOutputHelper output) { this.output = output; }

        static float EdgeDistance(Vec2 p, Vec2[] poly)
        {
            float best = float.MaxValue;
            for (int i = 0; i < poly.Length; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Length]; var ab = b - a;
                float t = ab.LengthSq < 1e-6f ? 0 : Math.Max(0, Math.Min(1, ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / ab.LengthSq));
                best = Math.Min(best, Vec2.Dist(p, a + ab * t));
            }
            return best;
        }

        static bool Inside(Vec2 p, Vec2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }

        [OffFact]
        public void Steered_hard_at_every_cliff_of_the_valley_the_hero_never_changes_level_off_a_ramp()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.Content(), 1, TestGame.Options(so => { so.MaxRing = 3; so.FireCannotGoOut = true; }));
            G.Run(sim, 2);
            var grid = sim.World.Grid;
            var u = sim.World.Units;
            var polys = map.Plateaus.Select(p => p.Polygon).ToArray();
            Assert.NotEmpty(polys);
            var home = sim.State.Hero.Pos;
            int crossings = 0;
            float deepest = 0f;
            string where = "";
            for (int dir = 0; dir < 32; dir++)
            {
                float ang = dir * (float)Math.PI * 2f / 32f;
                Assert.True(u.TryResolve(sim.State.Hero.Id, out int hs));
                u.x[hs] = home.x; u.y[hs] = home.y; u.orderX[hs] = home.x; u.orderY[hs] = home.y;
                Assert.True(sim.Apply(new HeroSteer(new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)))).Ok);
                int last = grid.CellOf(home);
                for (int t = 0; t < 20 * 40; t++)
                {
                    sim.Tick();
                    if (!u.TryResolve(sim.State.Hero.Id, out hs)) break;
                    var p = new Vec2(u.x[hs], u.y[hs]);
                    int c = grid.CellOf(p);
                    if (c != last && grid.level[c] != grid.level[last] && !grid.ramp[c] && !grid.ramp[last]) { crossings++; where += $" {p}"; }
                    last = c;
                    // How far onto a plateau's drawn top he stands while the sim has him on the floor (the straight content edge; the drawn rim wanders 1.5 m more).
                    if (grid.level[c] == 0 && !grid.ramp[c])
                        foreach (var poly in polys)
                            if (Inside(p, poly)) deepest = Math.Max(deepest, EdgeDistance(p, poly));
                }
            }
            output.WriteLine($"level changes off a ramp: {crossings}{where}; deepest a floor-level hero stands inside a plateau's content edge: {deepest:0.00} m");
            Assert.Equal(0, crossings);
        }
    }
}
