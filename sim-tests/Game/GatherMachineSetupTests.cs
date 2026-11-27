#nullable enable
using System;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 27 Nov, FTT-339 (the proof scenes lumbermachine and minemachine): the setup of those scenes without Unity. On the SHIPPED abbey a lumber camp
    /// and a mine, placed on the spots round the nearest node that the scene tries, are accepted by the rules and, with every item taken out of
    /// them as it is made (a belt takes each at once), make at least 8 items. Without that, an output cap of 1 stops a machine after one item.
    /// </summary>
    public class GatherMachineSetupTests
    {
        readonly ITestOutputHelper output;
        public GatherMachineSetupTests(ITestOutputHelper o) { output = o; }

        static Hollowtide.Game.Sim Make()
        {
            string dir = Fixtures.LiveContentDir;
            var o = new SimOptions { IgnoreFog = true, StartLevel = 3 };
            var sim = Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(dir, "maps", "abbey.json")), GameContent.Build(ContentSet.FromDirectory(dir), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) sim.Apply(new DebugGive(item, 2000));
            return sim;
        }

        static readonly Vec2[] Offsets = { new(2.5f, 0f), new(-2.5f, 0f), new(0f, 2.5f), new(0f, -2.5f), new(3.5f, 2f), new(-3.5f, -2f), new(2f, -3.5f), new(-2f, 3.5f), new(6f, 0f), new(-6f, 0f), new(0f, 6f), new(0f, -6f) };

        void Run(string building, Func<string, bool> kindOk, int seconds, bool belt = false)
        {
            var sim = Make();
            var w = sim.World;
            int hearth = sim.Content.Tables.Buildings.FindIndex(k => k.Name == "hearthfire");
            Vec2 centre = default; for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && w.Buildings.items[s].Kind == hearth) centre = w.Buildings.items[s].Pos;
            float best = float.MaxValue; Vec2 node = default; bool found = false;
            for (int s = 0; s < w.Nodes.High; s++)
            {
                if (!w.Nodes.IsAlive(s)) continue;
                string name = sim.Content.Tables.NodeKinds.Names[w.Nodes.items[s].Kind];
                if (!kindOk(name)) continue;
                var d = w.Nodes.items[s].Pos - centre; float dd = d.x * d.x + d.y * d.y;
                if (dd < best) { best = dd; node = w.Nodes.items[s].Pos; found = true; }
            }
            Assert.True(found, "the abbey has no node for " + building);
            int placed = 0, placedSize = 0; Vec2 where = default;
            foreach (var off in Offsets)
            {
                foreach (int size in new[] { 1, 2 })
                {
                    var p = sim.SnapBuilding(new Vec2(node.x + off.x, node.y + off.y), size);
                    var r = sim.Apply(new PlaceBuilding(building, p, 0));
                    output.WriteLine($"{building} at {p} (snap {size}): {(r.Ok ? "ok" : r.Reason)}");
                    if (r.Ok) { placed = r.Id; where = p; placedSize = size; break; }
                }
                if (placed != 0) break;
            }
            Assert.True(placed != 0, "no spot accepted for " + building);
            G.Run(sim, SimTime.TicksPerSecond);
            Assert.True(w.Buildings.TryResolve(placed, out int b));
            // which storehouse and belt runs the rules accept at this machine, on each of its four sides (the scene needs one: nothing else takes an item out)
            Vec2? beltStore = null; PlaceBelt? beltRun = null;
            var dirs = new[] { new Vec2(0f, 1f), new Vec2(1f, 0f), new Vec2(0f, -1f), new Vec2(-1f, 0f) };
            for (int side = 0; side < 4; side++)
                foreach (float gap in new[] { 3f, 4f, 5f, 6f, 8f })
                {
                    var store = sim.SnapBuilding(new Vec2(where.x + dirs[side].x * (gap + (placedSize == 1 ? 0.5f : 1f)), where.y + dirs[side].y * (gap + (placedSize == 1 ? 0.5f : 1f))), 2);
                    var c = sim.Check(new PlaceBuilding("storehouse", store, 0));
                    if (!c.Ok) { output.WriteLine($"  side {side} gap {gap}: storehouse at {store}: {c.Reason}"); continue; }
                    var from = new Vec2(where.x + dirs[side].x * (placedSize == 1 ? 1f : 1.5f), where.y + dirs[side].y * (placedSize == 1 ? 1f : 1.5f));
                    var to = new Vec2(store.x - dirs[side].x * 1.5f, store.y - dirs[side].y * 1.5f);
                    var run = new PlaceBelt(new System.Collections.Generic.List<Vec2> { sim.SnapBuilding(from, 1), sim.SnapBuilding(to, 1) });
                    bool beltOk = sim.Check(run).Ok;
                    output.WriteLine($"  side {side} gap {gap}: storehouse at {store} ok; belt {from} to {to}: {(beltOk ? "OK" : sim.Check(run).Reason)}");
                    if (beltOk && beltStore == null) { beltStore = store; beltRun = run; }
                }
            int made = 0;
            if (belt) 
            {
                Assert.True(beltStore != null, "no storehouse and belt run accepted at " + where);
                Assert.True(sim.Apply(new PlaceBuilding("storehouse", beltStore!.Value, 0)).Ok);
                G.Run(sim, SimTime.TicksPerSecond);
                Assert.True(sim.Apply(beltRun!).Ok, "the belt was accepted by Check and refused by Apply");
                for (int i = 0; i < seconds * SimTime.TicksPerSecond; i++) foreach (var e in G.Run(sim, 1)) if (e.Type == (int)EventType.ItemProduced && e.Id == placed) made++;
                output.WriteLine($"{building} at {where} with a belt to a storehouse at {beltStore}: {made} items produced in {seconds} s, nothing taken out by hand");
                Assert.True(made >= 8, $"{building} with a belt made only {made} items in {seconds} s");
                return;
            }
            for (int i = 0; i < seconds * SimTime.TicksPerSecond; i++)
            {
                sim.Tick();
                ref var bb = ref w.Buildings.items[b];
                for (int k = 0; k < bb.Out.Length; k++) made += bb.Out[k];
                Array.Clear(bb.Out, 0, bb.Out.Length);
                bb.OutTotal = 0;
            }
            output.WriteLine($"{building} at {where} by the node at {node}: {made} items in {seconds} s");
            Assert.True(made >= 8, $"{building} made only {made} items in {seconds} s");
        }

        [Fact] public void A_lumber_camp_by_the_nearest_woods_makes_eight_items_when_each_is_taken_out() => Run("lumber_camp", k => k == "woods", 40);
        [Fact] public void A_lumber_camp_with_a_belt_to_a_storehouse_makes_eight_items() => Run("lumber_camp", k => k == "woods", 40, true);
        [Fact] public void A_mine_with_a_belt_to_a_storehouse_makes_eight_items() => Run("mine", k => k != "woods" && k != "pond", 80, true);
        [Fact] public void A_mine_by_the_nearest_ore_makes_eight_items_when_each_is_taken_out() => Run("mine", k => k != "woods" && k != "pond", 80);
    }
}
