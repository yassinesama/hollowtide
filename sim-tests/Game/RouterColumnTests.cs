using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// World's scene (16 Nov, after rules 18): a belt into the middle of a column of five routers touching each other, arrow towers on both
    /// sides; every tower must get arrows, the south ones included.
    /// </summary>
    public class RouterColumnTests
    {
        readonly ITestOutputHelper output;
        public RouterColumnTests(ITestOutputHelper output) { this.output = output; }

        [Theory]
        [InlineData(World.RulesMoons)]
        [InlineData(World.RulesNow)]
        public void A_column_of_routers_feeds_every_tower_beside_it(int rules)
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true }, map: G.Treeless());
            sim.World.Rules = rules;
            sim.Apply(new DebugGive("wood", 2000));
            var belt = sim.Apply(new PlaceBelt(new System.Collections.Generic.List<Vec2> { G.T(4, 8), G.T(11, 8) }) { PressedOn = 0, ReleasedOn = 0 });
            Assert.True(belt.Ok, belt.ToString());
            foreach (int y in new[] { 8, 9, 7, 10, 6 })
            {
                var r = sim.Apply(new PlaceBuilding("belt_junction", G.T(12, y), 0) { ByPlayer = true });
                Assert.True(r.Ok, $"router at {y}: {r}");
            }
            var towers = new[] { new Vec2(11, 7), new Vec2(11, 10), new Vec2(14, 7), new Vec2(14, 10) }
                .Select(p => { var t = sim.Apply(new PlaceBuilding("arrow_tower", p, 0) { ByPlayer = true }); Assert.True(t.Ok, $"tower at {p}: {t}"); return t.Id; }).ToArray();
            int wood = sim.State.ItemIndex("wood");
            int first = Enumerable.Range(0, sim.World.BeltPieces.High).First(p => sim.World.BeltPieces.IsAlive(p) && sim.World.BeltPieces.Items[p].Cell == sim.World.Grid.CellOf(G.T(4, 8)));
            for (int t = 0; t < 20 * 90; t++)   // 19 Nov night: a wood fills more shots now (content), the first towers hold more before the next is fed
            {
                if (t % 10 == 0) sim.World.AppendItem(first, wood, 0f);
                sim.Tick();
            }
            var got = towers.Select(id => { sim.World.Buildings.TryResolve(id, out int s); var b = sim.World.Buildings.Items[s]; return b.StockTotal + b.Shots.Sum(); }).ToArray();
            output.WriteLine($"rules {rules}: {string.Join(", ", got)}");
            Assert.All(got, n => Assert.True(n > 0, $"rules {rules}: towers {string.Join(", ", got)}"));
        }

        [Theory(Skip = "16 Nov, known: on world's belt lab scene the south towers get nothing in 75 s on every rules level from 9 (a thin stream shared by touching routers); kept to look into")]
        [InlineData(World.RulesRouterFlow)]
        [InlineData(World.RulesNow)]
        public void Worlds_router_column_on_the_belt_lab_feeds_every_tower(int rules)
        {
            var map = MapData.FromFile(System.IO.Path.Combine(Fixtures.ContentDir, "maps", "test-belt-lab.json"));
            var sim = G.New(o: new SimOptions { IgnoreFog = true }, map: map);
            sim.World.Rules = rules;
            sim.Apply(new DebugGive("wood", 5000));
            var un = sim.Apply(new PlaceBuilding("unloader", new Vec2(14, -2), 0) { ByPlayer = true });
            Assert.True(un.Ok, un.ToString());
            int middle = 0;
            foreach (float y in new[] { 8.5f, 9.5f, 7.5f, 10.5f, 6.5f })
            {
                var r = sim.Apply(new PlaceBuilding("belt_junction", new Vec2(22.5f, y), 0) { ByPlayer = true });
                Assert.True(r.Ok, $"router at {y}: {r}");
                if (y == 8.5f) middle = r.Id;
            }
            var towers = new[] { new Vec2(21, 7), new Vec2(21, 9), new Vec2(21, 11), new Vec2(24, 7), new Vec2(24, 10) }
                .Select(p => { var t = sim.Apply(new PlaceBuilding("arrow_tower", p, 0) { ByPlayer = true }); Assert.True(t.Ok, $"tower at {p}: {t}"); return t.Id; }).ToArray();
            G.Run(sim, 20 * 6);
            var route = sim.RouteBelt(un.Id, middle);
            output.WriteLine($"route {string.Join(" ", route.Points)}");
            var laid = sim.Apply(new PlaceBelt(route.Points.ToList()) { PressedOn = un.Id, ReleasedOn = middle });
            Assert.True(laid.Ok, laid.ToString());
            Assert.True(sim.Apply(new SetUnloaderItem(un.Id, sim.State.ItemIndex("wood"))).Ok);
            G.Run(sim, 20 * 75);
            var got = towers.Select(id => { sim.World.Buildings.TryResolve(id, out int s); var b = sim.World.Buildings.Items[s]; return b.StockTotal + b.Shots.Sum(); }).ToArray();
            output.WriteLine($"rules {rules}: {string.Join(", ", got)}");
            for (int s = 0; s < sim.World.Buildings.High; s++)
                if (sim.World.Buildings.IsAlive(s) && sim.State.BuildingKindName(sim.World.Buildings.Items[s].Kind) == "belt_junction")
                    output.WriteLine($"router {sim.World.Buildings.Items[s].Pos}: {string.Join(" ", sim.BuildingLinks(sim.World.Buildings.Items[s].Id).Select(l => $"{(l.Out ? "out" : "in")}{"NESW"[l.Side]}:{l.OtherKind}"))}");
            Assert.All(got, n => Assert.True(n > 0, $"rules {rules}: towers {string.Join(", ", got)}; route {string.Join(" ", route.Points)}"));
        }
    }
}
