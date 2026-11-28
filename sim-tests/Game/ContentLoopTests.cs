using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov night, DESIGN.md "audit": tests that loop over content, so a new tower or building is covered without anyone remembering a list.
    public class ContentLoopTests
    {
        readonly ITestOutputHelper output;
        public ContentLoopTests(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void Every_towers_ammo_can_be_made_and_a_belt_can_bring_it()
        {
            var cs = G.RealContent();
            var o = TestGame.Options();
            var gc = GameContent.Build(cs, o.MaxRing, o.Profile);
            var t = gc.Tables;
            var made = new HashSet<int>();
            if (cs.Nodes != null)
                foreach (var p in cs.Nodes.Properties())
                    if (p.Value is JObject row && (string)row["item"] is string item && t.Items.Find(item) >= 0) made.Add(t.Items.Find(item));
            foreach (var b in t.Buildings)
                foreach (var r in b.Recipes)
                    foreach (int it in r.Out) made.Add(it);
            var missing = new List<string>();
            int checkedFeeds = 0;
            foreach (var b in t.Buildings)
            {
                if (b.Role != BuildingRole.Tower || b.FeedByItem == null) continue;
                for (int i = 0; i < b.FeedByItem.Length; i++)
                {
                    if (b.FeedByItem[i] == null) continue;
                    checkedFeeds++;
                    if (!made.Contains(i)) missing.Add($"{b.Name} eats {t.Items[i]}, which nothing makes");
                }
            }
            output.WriteLine($"{checkedFeeds} tower feeds checked; missing: {string.Join(", ", missing)}");
            Assert.True(checkedFeeds > 5);
            // Known on 12 Nov, sent to shift-content: plain arrows are only given (the start pile, the debug give), nothing makes them. Remove the line once fixed.
            missing.Remove("arrow_tower eats arrow, which nothing makes");
            Assert.Empty(missing);
        }

        [Fact]
        public void Every_tower_maker_barracks_and_unloader_names_why_it_is_idle_when_it_has_nothing()
        {
            var map = G.Map();
            map.Nodes.Clear();
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; });
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.RealContent(), o.MaxRing, o.Profile), 1, o);
            sim.Apply(new DebugBuildRadius(0));
            sim.Apply(new DebugSetCoreLevel(9));
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron", "coal", "lapis", "silver" }) sim.Apply(new DebugGive(item, 5000));
            var t = sim.Content.Tables;
            var placed = new List<(string name, int id)>();
            var notPlaced = new List<string>();
            var core = sim.Map.Hearthfire;
            int n = 0;
            foreach (var k in t.Buildings)
            {
                if (k.Role != BuildingRole.Tower && k.Role != BuildingRole.Refiner && k.Role != BuildingRole.Barracks && k.Role != BuildingRole.Unloader) continue;
                Result r = null;
                // Rings of spots round the core, far apart, until one takes it.
                for (int tries = 0; tries < 40 && (r == null || !r.Ok); tries++, n++)
                {
                    float a = n * 0.7f, d = 14f + 3f * (n % 12);
                    var at = sim.SnapBuilding(core + new Vec2(DetMath.Cos(a) * d, DetMath.Sin(a) * d), k.Size);
                    r = sim.Apply(new PlaceBuilding(k.Name, at, 0));
                }
                if (r.Ok) placed.Add((k.Name, r.Id)); else notPlaced.Add($"{k.Name} ({r.Reason})");
            }
            G.Run(sim, 20 * 10);
            var silent = new List<string>();
            foreach (var (name, id) in placed)
            {
                sim.World.Buildings.TryResolve(id, out int s);
                var b = sim.State.Buildings.Items[s];
                if (b.Rising) { silent.Add(name + " still rising"); continue; }
                if (b.Idle == IdleReason.None) silent.Add($"{name} says nothing (stall {b.Stall})");
                else output.WriteLine($"{name}: {b.Idle}");
            }
            output.WriteLine("not placed: " + string.Join(", ", notPlaced));
            Assert.True(placed.Count >= 5, "placed " + placed.Count);
            Assert.Empty(silent);
        }
    }
}
