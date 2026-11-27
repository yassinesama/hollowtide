using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 20 Nov: the three rules of the barracks that were tested on the retired barracks map (retired/retired-maps/removed-tests/
    /// NightStrengthTests.txt), staged again on a living map: the first map with one barracks standing at the start, filled, with a rally
    /// point, as that map had it ("fill": 1.0, "rally").
    /// </summary>
    public class BarracksRulesTests
    {
        readonly ITestOutputHelper output;
        public BarracksRulesTests(ITestOutputHelper output) { this.output = output; }

        static readonly Vec2 Rally = new Vec2(0.5f, 6.5f) * GameContent.TileSize;

        static ContentSet OldContent() { var c = G.Content(); G.OldBarracks(c); return c; }

        static Hollowtide.Game.Sim Stage(out int slot)
        {
            var map = G.Treeless();
            map.Prebuilt ??= new Prebuilt();
            int index = map.Prebuilt.Buildings.Count;
            map.Prebuilt.Buildings.Add(("barracks", new Vec2(0f, 9f) * GameContent.TileSize, 0));
            map.Prebuilt.Fill[index] = 1f;
            map.Prebuilt.Rally[index] = Rally;
            map.StartLevel = 5;   // a barracks needs the fire's level 3: the stage starts above it
            var sim = Hollowtide.Game.Sim.Create(map, OldContent(), 1, new SimOptions { MaxRing = 3, FireCannotGoOut = true, IgnoreFog = true });
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);   // the rules of the barracks, not a night
            var w = sim.World;
            int barracks = sim.Content.Tables.FindBuilding("barracks");
            slot = -1;
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && w.Buildings.Items[s].Kind == barracks) slot = s;
            Assert.True(slot >= 0, "the barracks stands at the start");
            return sim;
        }

        [Fact]
        public void A_barracks_fed_for_every_unit_takes_turns_least_recent_first()
        {
            // Game design, 9 Nov: of the recipes ready, the barracks starts the one it made least recently; the coal is topped up all along,
            // so strongest first would make only pyromancers.
            var sim = Stage(out int slot);
            var t = sim.Content.Tables;
            var w = sim.World;
            var items = new[] { "wood", "iron", "stone", "coal" }.Select(n => sim.State.ItemIndex(n)).ToArray();
            var made = new System.Collections.Generic.List<string>();
            for (int tick = 0; tick < 20 * 125; tick++)
            {
                ref var b = ref w.Buildings.items[slot];
                foreach (int item in items) while (b.Stock[item] < 15) { b.Stock[item]++; b.StockTotal++; }
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.UnitMade) made.Add(t.Units[e.Kind].Name);
            }
            Assert.True(made.Count >= 5, string.Join(", ", made));
            Assert.Equal(new[] { "pyromancer", "knight", "archer", "pyromancer", "knight" }, made.Take(5));
        }

        [Fact]
        public void A_filled_barracks_starts_stocked_for_each_recipe_makes_from_20_seconds_and_keeps_its_rally_point()
        {
            // Content 0ac991b: a prebuilt barracks with "fill": 1.0 has its hopper stocked with what each recipe needs (9 Nov).
            var sim = Stage(out int slot);
            var t = sim.Content.Tables;
            var w = sim.World;
            Assert.True(Vec2.Dist(w.Buildings.Items[slot].Rally, Rally) < 0.01f, $"rally at {w.Buildings.Items[slot].Rally}");
            var stock = w.Buildings.Items[slot].Stock;
            Assert.Equal((5, 10, 5, 10), (stock[sim.State.ItemIndex("wood")], stock[sim.State.ItemIndex("iron")], stock[sim.State.ItemIndex("stone")], stock[sim.State.ItemIndex("coal")]));
            var made = new System.Collections.Generic.List<(int tick, string kind)>();
            for (int tick = 0; tick < 20 * 70; tick++)
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.UnitMade) made.Add((sim.TickCount, t.Units[e.Kind].Name));
            string said = string.Join(", ", made.Select(m => $"{m.kind} at {m.tick / 20f:0.0} s"));
            output.WriteLine(said);
            Assert.True(made.Count >= 3 && made[0].tick <= 20 * 21, $"made: {said}"); // one every 20 s from the start
            Assert.Equal(new[] { "pyromancer", "knight", "archer" }, made.Take(3).Select(m => m.kind));
        }

        [Fact]
        public void Units_from_one_barracks_stand_apart_at_its_rally_point()
        {
            // World's 70 s picture, 9 Nov: archer, knight and pyromancer stood on one spot and looked like one pyromancer.
            var sim = Stage(out _);
            G.Run(sim, 20 * 90);
            var u = sim.State.Units;
            var spots = Enumerable.Range(0, u.High).Where(s => u.IsAlive(s) && !u.Special[s]).Select(s => new Vec2(u.X[s], u.Y[s])).ToList();
            Assert.True(spots.Count >= 3, $"{spots.Count} units");
            for (int a = 0; a < spots.Count; a++)
                for (int b = a + 1; b < spots.Count; b++)
                    Assert.True(Vec2.Dist(spots[a], spots[b]) > 0.5f, $"units {a} and {b} stand on one spot at {spots[a]}");
        }
    }
}
