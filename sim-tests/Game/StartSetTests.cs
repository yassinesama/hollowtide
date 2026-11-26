using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night (design: "you'll make it the new start, just how I set the buildings"): a game's base written by StartSet.From as the map's
    /// "prebuilt" block lays the same base again in a new game: the same buildings (kind, place, turn, level, focus), the same belt tiles
    /// (each its way in and out), the same walls and gates.
    /// </summary>
    public class StartSetTests
    {
        readonly ITestOutputHelper output;
        public StartSetTests(ITestOutputHelper o) { output = o; }

        static string AbbeyPath => Path.Combine(Fixtures.ContentDir, "maps", "abbey.json");

        static List<string> Shape(Hollowtide.Game.Sim sim)
        {
            var w = sim.World; var t = sim.Content.Tables;
            var r = new List<string>();
            for (int s = 0; s < w.Buildings.High; s++)
                if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked)
                {
                    var b = w.Buildings.items[s];
                    r.Add($"b {t.Buildings[b.Kind].Name} {b.Pos} {b.Rotation} m{b.Material} f{b.FocusFirst} r{b.Rule} filter{w.FilterOf(b.Id)}");
                }
            for (int s = 0; s < w.BeltPieces.High; s++)
                if (w.BeltPieces.IsAlive(s)) { var p = w.BeltPieces.items[s]; r.Add($"belt {p.Pos} {p.In}>{p.Out} {(p.Bridge ? "bridge" : "")}"); }
            for (int s = 0; s < w.Walls.High; s++)
                if (w.Walls.IsAlive(s)) { var x = w.Walls.items[s]; r.Add($"wall {t.Walls[x.Kind].Name} {x.From} {x.To}"); }
            r.Sort();
            return r;
        }

        [Fact]
        public void A_base_written_as_a_start_set_comes_back_the_same()
        {
            var o = new SimOptions { FireCannotGoOut = true, IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(AbbeyPath), G.RealContent(), 1, o);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 3000));
            G.Run(sim, 20);
            var h = sim.State.Hearthfire.Pos;
            // his own touches: a tower turned to strongest and made stone, a junction on a new belt, a palisade
            var tower = sim.Apply(new PlaceBuilding("volley_tower", sim.SnapBuilding(h + new Vec2(6, 6), 2), 0));   // 19 Nov night: the arrow tower has no stone level now; the volley does
            Assert.True(tower.Ok, tower.ToString());
            G.Run(sim, 20 * 30);                                                                // built
            Assert.True(sim.Apply(new SetFocus(new List<int> { tower.Id }, "strongest")).Ok);
            var up = sim.Apply(new UpgradeBuilding(tower.Id));
            Assert.True(up.Ok, "upgrade: " + up);
            var line = sim.Apply(new PlaceBelt(new List<Vec2> { h + new Vec2(2.5f, 6.5f), h + new Vec2(4.5f, 6.5f) }));
            Assert.True(line.Ok, "belt: " + line);
            G.Run(sim, 20 * 3);
            var before = Shape(sim);

            var block = StartSet.From(sim, false);
            var raw = JObject.Parse(File.ReadAllText(AbbeyPath));
            raw["prebuilt"] = block["prebuilt"];
            string path = Path.Combine(Path.GetTempPath(), "startset-abbey-" + System.Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, raw.ToString());
            try
            {
                var map = MapData.FromFile(path);
                map.Key = "abbey.json";
                var again = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, o);
                G.Run(again, 20 * 3);
                var after = Shape(again);
                output.WriteLine($"{before.Count} pieces before, {after.Count} after");
                foreach (var x in before.Except(after)) output.WriteLine("  lost: " + x);
                foreach (var x in after.Except(before)) output.WriteLine("  new:  " + x);
                Assert.Equal(before, after);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Plank_stone_and_iron_towers_saved_as_a_start_set_keep_their_steps()
        {
            // FTT-123: a base saved with towers on each step of their ladder comes back on the same step (plank was lost: it is no material).
            var c = G.Content();
            ((JObject)c.Buildings["arrow_tower"]!)["tiers"] = new JArray(
                new JObject { ["name"] = "Plank", ["price"] = new JObject { ["plank"] = 20 }, ["hpScale"] = 1.25 },
                new JObject { ["name"] = "Stone", ["material"] = "stone", ["price"] = new JObject { ["block"] = 12 }, ["hpScale"] = 1.6 },
                new JObject { ["name"] = "Iron", ["material"] = "iron", ["price"] = new JObject { ["iron"] = 25 }, ["hpScale"] = 2.0 });
            var o = new SimOptions { FireCannotGoOut = true, IgnoreFog = true, StartLevel = 12 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);   // the upgrades take minutes: no night may wreck the first towers
            foreach (var item in new[] { "wood", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 3000));
            var towers = new List<int>();
            for (int steps = 0; steps <= 3; steps++)
            {
                var r = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4 + 4 * steps, 8, 2), 0));
                Assert.True(r.Ok, r.ToString());
                G.Run(sim, 20 * 5);
                for (int i = 0; i < steps; i++) { Assert.True(sim.Apply(new UpgradeBuilding(r.Id)).Ok); G.Run(sim, 20 * 30); }
                Assert.Equal(steps, sim.World.TierCount(r.Id));
                towers.Add(r.Id);
            }
            string Steps(Hollowtide.Game.Sim s)
            {
                var r = new List<string>();
                for (int i = 0; i < s.World.Buildings.High; i++)
                {
                    if (!s.World.Buildings.IsAlive(i)) continue;
                    var b = s.World.Buildings.items[i];
                    if (s.Content.Tables.Buildings[b.Kind].Name == "arrow_tower") r.Add((b.Wrecked ? "RUIN " : "") +$"{b.Pos}: {s.World.TierCount(b.Id)} steps, m{b.Material}, life {b.MaxHp:0}");
                }
                r.Sort();
                return string.Join("\n", r);
            }
            string before = Steps(sim);

            var raw = JObject.Parse(File.ReadAllText(Path.Combine(Fixtures.ContentDir, "maps", "first.json")));
            raw["prebuilt"] = StartSet.From(sim, false)["prebuilt"];
            string path = Path.Combine(Path.GetTempPath(), "startset-steps-" + System.Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, raw.ToString());
            try
            {
                var map = MapData.FromFile(path);
                map.Nodes.RemoveAll(n => n.Kind == "woods");
                var again = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
                G.Run(again, 20);
                output.WriteLine(before);
                Assert.Equal(before, Steps(again));
            }
            finally { File.Delete(path); }
        }
    }
}
