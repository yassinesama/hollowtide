#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Coverage.Gather
{
    /// <summary>
    /// 28 Nov, FTT-481 (rules 156, his call while playing): a camp or mine stands BESIDE its trees or rocks, never on them, and works every node of its
    /// kind within its workRadius (8 tiles) as the old lumber camp did. The camp row is written here as the live content has it (onNode, a reach, a pull).
    /// </summary>
    public class BesideTests
    {
        readonly ITestOutputHelper output;
        public BesideTests(ITestOutputHelper o) { output = o; }

        static Hollowtide.Game.Sim New(params (float x, float y, float amount)[] trees)
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Kind == "woods");
            int i = 0;
            foreach (var t in trees) map.Nodes.Add(new MapNode { Name = "tree" + i++, Kind = "woods", Pos = new Vec2(t.x, t.y), Amount = t.amount, Radius = 1f });
            var sim = G.Rich(5, map: map, rules: World.RulesNow, edit: c =>
            {
                var row = (JObject)c.Buildings["lumber_camp"]!;
                row["onNode"] = true; row["nodeReachTiles"] = 1; row["pullTiles"] = 8;
            });
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);                                    // a whole day: the night must not end the game
            return sim;
        }

        static string? Why(Hollowtide.Game.Sim sim, float x, float y) => sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(x, y), 0)) is { Ok: false } r ? r.Reason : null;

        [Fact]
        public void A_camp_on_a_tree_is_refused_on_node()
        {
            var sim = New((10.5f, 10.5f, 2000));
            Assert.Equal("on_node", Why(sim, 10f, 10f));
            Assert.Equal("on_node", Why(sim, 11f, 11f));        // a corner of its footprint on the tree's tile is on it too
        }

        [Fact]
        public void A_camp_five_tiles_from_a_tree_is_accepted_and_cuts_it_and_nine_or_more_away_is_refused()
        {
            var sim = New((10.5f, 10.5f, 2000));
            Assert.Equal("not_a_node", Why(sim, 22f, 10f));      // 11.5 tiles from the tree: past the work ring
            var r = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(15f, 10f), 0));
            Assert.True(r.Ok, r.ToString());
            int wood = sim.State.PileByItem[sim.State.ItemIndex("wood")];
            for (int i = 0; i < 60 * 20; i++) sim.Tick();
            var camp = sim.World.Buildings.items.Take(sim.World.Buildings.High).First(b => sim.State.BuildingKindName(b.Kind) == "lumber_camp");
            Assert.True(camp.NodeSlot >= 0 && sim.World.Nodes.IsAlive(camp.NodeSlot), "the camp works no tree");
            Assert.True(sim.World.Nodes.items[camp.NodeSlot].Remaining < 2000f, "the tree was not cut");
        }

        [Fact]
        public void When_its_tree_is_bare_it_goes_on_to_the_next_in_its_ring_and_the_bare_one_stays_to_grow_back()
        {
            var sim = New((10.5f, 10.5f, 3), (10.5f, 14.5f, 2000));
            var camp0 = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(15f, 12f), 0));
            Assert.True(camp0.Ok, camp0.ToString());
            var route = sim.RouteBelt(camp0.Id, sim.State.Hearthfire.Id);                              // its wood must leave, or it stands full
            Assert.True(route.Ok, route.Reason);
            Assert.True(sim.Apply(new PlaceBelt(route.Points.ToList())).Ok);
            int first = -1;
            for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s)) first = sim.World.Buildings.items[s].NodeSlot;
            for (int i = 0; i < 60 * 20; i++) sim.Tick();
            int now = -1;
            for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s) && sim.State.BuildingKindName(sim.World.Buildings.items[s].Kind) == "lumber_camp") now = sim.World.Buildings.items[s].NodeSlot;
            output.WriteLine($"first node {first}, now {now}");
            Assert.NotEqual(first, now);
            Assert.True(sim.World.Nodes.IsAlive(first), "the bare tree was cut down for good: it should stay and grow back");
        }

        [Fact]
        public void A_camp_with_four_trees_in_reach_cuts_without_running_dry_for_a_whole_day()
        {
            // His words: "it was sustained: if a lumberjack has 4 trees around then it works indefinitely". One camp cuts 1 wood a 2 s; a tree grows back
            // 0.25 a second; the camp is never on a tree, so none of them stops growing while it works another.
            var sim = New((10.5f, 10.5f, 40), (10.5f, 14.5f, 40), (19.5f, 10.5f, 40), (19.5f, 14.5f, 40));
            var camp = sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(15f, 12f), 0));
            Assert.True(camp.Ok, camp.ToString());
            var route = sim.RouteBelt(camp.Id, sim.State.Hearthfire.Id);
            Assert.True(route.Ok, route.Reason);
            Assert.True(sim.Apply(new PlaceBelt(route.Points.ToList())).Ok);
            int wood = sim.Content.Tables.Items.Find("wood");
            var made = new List<int>();
            for (int minute = 0; minute < 20; minute++)
            {
                int count = 0;
                for (int i = 0; i < 60 * 20; i++) foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.ItemProduced && e.Id == camp.Id && e.Kind == wood) count++;
                made.Add(count);
                if (minute % 2 == 1) output.WriteLine($"  minute {minute}: events {count}, pile wood {sim.State.PileByItem[sim.State.ItemIndex("wood")]}, trees " + string.Join(" ", Enumerable.Range(0, sim.World.Nodes.High).Where(sim.World.Nodes.IsAlive).Where(n => sim.State.NodeKindName(sim.World.Nodes.items[n].Kind) == "woods").Select(n => sim.World.Nodes.items[n].Remaining.ToString("0.0"))));
            }
            output.WriteLine("wood made per minute: " + string.Join(" ", made));
            for (int s2 = 0; s2 < sim.World.Nodes.High; s2++) if (sim.World.Nodes.IsAlive(s2) && sim.State.NodeKindName(sim.World.Nodes.items[s2].Kind) == "woods") output.WriteLine($"  tree {s2} at {sim.World.Nodes.items[s2].Pos.x},{sim.World.Nodes.items[s2].Pos.y} left {sim.World.Nodes.items[s2].Remaining} occupied {sim.World.Nodes.items[s2].OccupiedBy} regrow {sim.World.Nodes.items[s2].RegrowPerSecond}");
            output.WriteLine($"  multiplier {sim.World.RegrowMultiplier}");
            foreach (var b in sim.World.Buildings.items.Take(sim.World.Buildings.High)) if (sim.State.BuildingKindName(b.Kind) == "lumber_camp") output.WriteLine($"  camp node {b.NodeSlot} stall {b.Stall} outTotal {b.OutTotal} carry {b.ExtractCarry} progress {b.Progress} paused {b.Paused} ways {b.OutWayCount}");
            Assert.True(made[0] >= 20, $"the camp made only {made[0]} wood in its first minute");
            Assert.True(made.Skip(16).All(m => m >= 30), $"the camp ran dry (the old camp cut a wood every 2 s, 30 a minute): {string.Join(" ", made)}");
        }
    }
}
