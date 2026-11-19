using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 12 Nov, Yassine: "a headless test where a mob should try to go and hit the base while you have only the wall, and if he reaches it after a
    // certain time you've lost; it should avoid walls as first strategy and hit one as second". For every map with walls it starts with: only the
    // walls stand, a walker that cannot die starts at each rift, goes round walls first (World.WeighWallsAlways), and must not reach the Hearthfire
    // without breaking a wall or a gate. A new map is covered by being in content/maps.
    public class WallSiegeTests
    {
        readonly ITestOutputHelper output;
        public WallSiegeTests(ITestOutputHelper output) { this.output = output; }

        public static IEnumerable<object[]> Maps()
        {
            foreach (var f in Directory.GetFiles(Path.Combine(Fixtures.ContentDir, "maps"), "*.json").Where(f => !f.EndsWith("-design.json")).OrderBy(f => f))
            {
                MapData m;
                try { m = MapData.FromFile(f); } catch { continue; }
                if (m.Prebuilt != null && m.Prebuilt.Walls.Count > 0 && m.Rifts.Count > 0 && m.Lanes == null) yield return   /* 19 Nov night: not the Range, whose monsters walk lanes */ new object[] { Path.GetFileName(f) };
            }
        }

        [Theory]
        [MemberData(nameof(Maps))]
        public void Only_the_walls_stand_and_no_walker_reaches_the_hearthfire_without_breaking_one(string mapFile)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", mapFile));
            map.Prebuilt.Buildings.Clear(); map.Prebuilt.Fill.Clear(); map.Prebuilt.Belts.Clear(); map.Prebuilt.Splitters.Clear();   // only the walls
            var c = G.RealContent();
            c.Enemies["test_sieger"] = Newtonsoft.Json.Linq.JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 1000000, \"speed\": 4, \"size\": 0.8, \"damage\": 10, \"attacksPerSecond\": 1}");
            var o = new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, c, 1, o);
            sim.Apply(new DebugHeroGodMode(true));
            sim.World.WeighWallsAlways = true;                                                     // go round first, break second
            var w = sim.World;
            var core = sim.Map.Hearthfire;
            var wallIds = new HashSet<int>();
            for (int i = 0; i < w.Walls.High; i++) if (w.Walls.IsAlive(i)) wallIds.Add(w.Walls.Items[i].Id);
            Assert.NotEmpty(wallIds);
            // The hero keeps out of it: far off in a corner, invulnerable, and the walkers cannot die.
            var walkers = new List<int>();
            foreach (var rift in map.Rifts)
            {
                var before = new HashSet<int>(Enumerable.Range(0, w.Enemies.High).Where(s => w.Enemies.IsAlive(s)).Select(s => w.Enemies.IdOf(s)));
                Assert.True(sim.Apply(new DebugSpawnEnemyAt("test_sieger", rift.Pos, 1, 1f)).Ok, "spawn at " + rift.Name);
                for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s) && !before.Contains(w.Enemies.IdOf(s))) walkers.Add(w.Enemies.IdOf(s));
            }
            var trail = walkers.ToDictionary(id => id, id => new List<Vec2>());
            var broke = new HashSet<int>();
            var reached = new Dictionary<int, int>();
            for (int t = 0; t < 20 * 180 && reached.Count + broke.Count < walkers.Count * 2; t++)
            {
                foreach (var e in sim.Tick().ToArray())
                    if (e.Type == CoreEvents.Hit && wallIds.Contains(e.Id) && walkers.Contains(e.Other)) broke.Add(e.Other);
                foreach (int id in walkers)
                {
                    if (!w.Enemies.TryResolve(id, out int s)) continue;
                    var p = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]);
                    if (t % 20 == 0) trail[id].Add(p);
                    if (!reached.ContainsKey(id) && Vec2.Dist(p, core) < 5f) reached[id] = t;
                }
            }
            var holes = new List<string>();
            foreach (int id in walkers)
            {
                if (!reached.ContainsKey(id) || broke.Contains(id)) continue;
                holes.Add($"walker {id} reached the Hearthfire at {reached[id] / 20} s without breaking a wall; its walk, a point a second: {string.Join(" ", trail[id].Select(p => $"({p.x:0},{p.y:0})"))}");
            }
            output.WriteLine($"{mapFile}: {walkers.Count} walkers, {reached.Count} reached the core, {broke.Count} broke a wall on the way");
            foreach (var h in holes) output.WriteLine(h);
            if (KnownOpen.TryGetValue(mapFile, out var why)) { output.WriteLine($"known open ({why}): not judged"); return; }
            Assert.True(holes.Count == 0, $"{mapFile}: a hole in the walls\n" + string.Join("\n", holes));
        }

        /// <summary>Maps whose walls are known to let a walker through, with why. Remove a line once its map is fixed, so the test judges it again.</summary>
        static readonly Dictionary<string, string> KnownOpen = new Dictionary<string, string>
        {
            ["equilibrium.json"] = "12 Nov: open on purpose, its walls flank the bench lanes (shift-content)",
        };

        static void Unused()
        {
        }
    }
}
