#nullable enable
using System;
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

        /// <summary>
        /// FTT-130 (FTT-080's gap; his word on FTT-058: do not re-tune, just make the rule): with the SHIPPED numbers (content/, its limits.json rocks
        /// and shotFlights, its abbey map; the frozen copy has no shotFlights and its rock floor is 99 m, so it cannot ask this) every arrow tower
        /// spot of his abbey bases (content/his-bases, read only) still reaches each road tile in its reach that its pick reached at rules 121,
        /// before rock had its own height. A tile lost is listed with its reason.
        /// </summary>
        [Fact]
        public void His_abbey_arrow_spots_reach_the_road_they_reached_before_rock_had_heights()
        {
            string dir = Path.Combine(Fixtures.RepoRoot, "content");
            var spots = new SortedSet<(float x, float y)>();
            foreach (var f in Directory.GetFiles(Path.Combine(dir, "his-bases"), "n*.json"))
                foreach (var tw in (JArray)JObject.Parse(File.ReadAllText(f))["towers"]!)
                    if ((string?)tw["kind"] == "arrow_tower" && tw["x"] != null) spots.Add(((float)tw["x"]!, (float)tw["y"]!));   // a "near" tower has no spot of his
            Assert.NotEmpty(spots);
            Hollowtide.Game.Sim Make(int rules) => Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(dir, "maps", "abbey.json")), GameContent.Build(ContentSet.FromDirectory(dir)), 1, new SimOptions { IgnoreFog = true, Rules = rules });
            var then = Make(World.RulesRockTop - 1);
            var now = Make(World.RulesNow);
            var g = now.World.Grid; var t = now.Content.Tables;
            int kind = t.FindBuilding("arrow_tower"), runner = t.FindEnemy("runner");
            int Walker(Hollowtide.Game.Sim sim) { int id = sim.World.SpawnEnemy(runner, sim.State.Hearthfire.Pos, -1); Assert.True(sim.World.Enemies.TryResolve(id, out int s)); return s; }
            int es0 = Walker(then), es1 = Walker(now);
            var lost = new List<string>();
            int blind = 0;
            foreach (var (x, y) in spots)
            {
                var b = new Building { Kind = kind, Pos = new Vec2(x, y) };
                float r0 = then.World.TowerReach(b), r1 = now.World.TowerReach(b);
                int before = 0, after = 0, gone = 0;
                for (int c = 0; c < g.level.Length; c++)
                {
                    if (!g.OnTrack(c) || g.terrain[c] == Grid.Mountain) continue;
                    var p = g.CellCentre(c);
                    if (Vec2.Dist(p, b.Pos) > now.World.HighestReach(b, Math.Max(r0, r1)) + 1f) continue;
                    then.World.Enemies.x[es0] = p.x; then.World.Enemies.y[es0] = p.y;
                    now.World.Enemies.x[es1] = p.x; now.World.Enemies.y[es1] = p.y;
                    bool was = then.World.Reaches(b, es0, r0), isNow = now.World.Reaches(b, es1, r1);
                    if (was) before++;
                    if (isNow) after++;
                    if (!was || isNow) continue;
                    gone++;
                    lost.Add($"spot ({x}, {y}) lost road tile ({p.x:0.0}, {p.y:0.0}): " + Why(now.World, g, b, p, r1));
                }
                if (before > 0 && after == 0) blind++;
                output.WriteLine($"spot ({x}, {y}) on ground {g.GroundHeight(g.CellOf(b.Pos)):0.0} m: road tiles reached at rules 121 {before}, now {after}, lost {gone}");
            }
            foreach (var line in lost) output.WriteLine(line);
            Assert.Equal(0, blind);   // no spot of his went blind on the road
            Assert.Empty(lost);
        }

        /// <summary>Why the tower no longer reaches this road tile: out of its reach now, or its flight stopped, with the rock tiles on the way and their tops.</summary>
        static string Why(World w, Grid g, in Building b, Vec2 p, float reach)
        {
            float d = Vec2.Dist(b.Pos, p), r = w.ReachAt(b, reach, p);
            if (d > r) return $"out of reach ({d:0.0} m, reach {r:0.0} m)";
            var rock = new StringBuilder();
            int last = -1;
            for (int i = 1; i <= 64; i++)
            {
                int c = g.CellOf(b.Pos + (p - b.Pos) * (i / 64f));
                if (c == last || c < 0) continue;
                last = c;
                if (g.terrain[c] == Grid.Mountain) rock.Append($" ({g.CellCentre(c).x:0.0}, {g.CellCentre(c).y:0.0}) top {g.GroundHeight(c) + w.RockTop(c):0.0} m");
            }
            return rock.Length > 0 ? "flight stopped; rock on the way:" + rock : "flight stopped by higher ground";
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
