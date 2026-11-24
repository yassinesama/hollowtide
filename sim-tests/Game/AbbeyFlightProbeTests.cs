#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov (design: night 1 of the abbey from 91 s to 192 s with rules 113 on): the spots round the abbey's own tower (on its plateau, 3 m up,
    /// 2 m from the rim) its arrow's flight is refused for, drawn as a map with the reasons. The crowd held at the gate's wall below must all be
    /// in reach: before the shooter's own floor stopped blocking, the arc grazed the tower's own rim at the cliff foot.
    /// </summary>
    public class AbbeyFlightProbeTests
    {
        readonly ITestOutputHelper output;
        public AbbeyFlightProbeTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void The_abbeys_tower_reaches_every_spot_of_the_crowd_held_at_the_gate_wall()
        {
            string dir = Fixtures.ContentDir;
            var c = ContentSet.FromDirectory(dir);
            var l = (JObject)c.Limits;
            l["shotFlights"] = new JObject { ["arrow"] = new JObject { ["arcPerMetre"] = 0.2083, ["arcMaxMetres"] = 2.5 } };
            l["towerShotFromMetres"] = 1.6; l["unitShotFromMetres"] = 1.6; l["shotAimMetres"] = 1.6;
            var map = MapData.FromFile(Path.Combine(dir, "maps", "abbey.json"));
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c), 1, new SimOptions { IgnoreFog = true });
            var g = sim.World.Grid; var t = sim.Content.Tables;
            var tower = new Vec2(-4, -17);
            int tc = g.CellOf(tower);
            output.WriteLine($"tower cell level {g.level[tc]} ramp {g.ramp[tc]} ground {g.GroundHeight(tc):0.00}; plateau heights {g.LevelHeight[1]} {g.LevelHeight[2]}");
            var why = new Dictionary<string, int>();
            var sb = new StringBuilder();
            for (int y = 3; y >= -37; y--)
            {
                for (int x = -24; x <= 16; x++)
                {
                    var p = new Vec2(x + 0.5f, y + 0.5f);
                    int pc = g.CellOf(p);
                    if (pc < 0) { sb.Append(' '); continue; }
                    if (Vec2.Dist(p, tower) > 20f) { sb.Append(' '); continue; }
                    if (g.terrain[pc] == Grid.Mountain) { sb.Append('#'); continue; }
                    string r = Refused(g, tower, g.GroundHeight(tc) + 1.6f, p, g.GroundHeight(pc) + 1.6f, 0.2083f, 2.5f);
                    if (r == "") { sb.Append(g.level[pc] > 0 ? '^' : g.ramp[pc] ? '/' : '.'); continue; }
                    why[r] = why.TryGetValue(r, out int n) ? n + 1 : 1;
                    sb.Append(r[0] == 'r' ? 'R' : r[0] == 'g' ? 'G' : 'X');
                }
                sb.AppendLine($"  y={y}");
            }
            output.WriteLine("T at (-4,-17); '.' low ground clear, '/' slope clear, '^' plateau clear, '#' rock, R refused by rock, G refused by ground");
            output.WriteLine(sb.ToString());
            foreach (var kv in why) output.WriteLine($"{kv.Key}: {kv.Value}");
            // the held crowd: south of the wall (-2..6, -16), three rows deep
            int refused = 0;
            for (int x = -2; x <= 5; x++)
                for (int y = -19; y <= -17; y++)
                {
                    var p = new Vec2(x + 0.5f, y + 0.5f);
                    int pc = g.CellOf(p);
                    if (g.terrain[pc] != Grid.Mountain && Refused(g, tower, g.GroundHeight(tc) + 1.6f, p, g.GroundHeight(pc) + 1.6f, 0.2083f, 2.5f) != "") refused++;
                }
            Assert.Equal(0, refused);
        }

        /// <summary>World.FlightClear's walk, with its reason ("" clear).</summary>
        static string Refused(Grid g, Vec2 a, float from, Vec2 b, float to, float per, float max)
        {
            int ca = g.CellOf(a), cb = g.CellOf(b);
            float len = Vec2.Dist(a, b);
            int steps = System.Math.Max(1, (int)System.Math.Ceiling(len / (g.CellSize * 0.25f)));
            int prev = ca, last = ca, rockRun = 0; float overRock = float.MaxValue;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps; var p = a + (b - a) * t;
                if (!g.InMap(p)) continue;
                int c = g.CellOf(p);
                float y = World.ShotHeight(from, to, len, per, max, t);
                if (g.terrain[c] == Grid.Mountain) { if (c != last && ++rockRun > 3) return "rock deeper than 3 cells"; last = c; overRock = System.Math.Min(overRock, y); continue; }
                if (rockRun > 0)
                {
                    if (g.level[c] <= g.level[prev]) return "rock leading nowhere higher";
                    if (overRock < g.GroundHeight(c)) return "rock face flown into";
                    rockRun = 0; overRock = float.MaxValue;
                }
                if (c != cb && g.GroundHeight(c) > g.GroundHeight(ca) && y < g.GroundHeight(c)) return $"ground {g.GroundHeight(c):0.0} m over the flight {y:0.0} m (level {g.level[c]}, slope {g.ramp[c]})";
                prev = c; last = c;
            }
            return "";
        }
    }
}
