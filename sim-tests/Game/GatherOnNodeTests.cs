#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-371, gather on node (his words, 27 Nov: "You can't build a mine anywhere, only on top of the resource. And same for the tree. That's why I
    /// said then it grabs the next closest tree to process."). From rules 146 a gatherer row with "onNode" stands on a node of a kind it works, one
    /// gatherer per node, and works only that node; a lumber camp with "pullTiles" whose tree is empty pulls the closest full free tree in reach onto
    /// its spot (NodePulled). The picture carries each node's amount left as a share, for the drawing's three sizes.
    /// </summary>
    public class GatherOnNodeTests
    {
        readonly ITestOutputHelper output;
        public GatherOnNodeTests(ITestOutputHelper o) { output = o; }

        const int PullTiles = 8;
        static int Ticks(float seconds) => (int)(seconds * SimTime.TicksPerSecond);

        /// <summary>The frozen content with the proposed rows: the camp and the mine stand on their node, the camp pulls trees from 8 tiles.</summary>
        static ContentSet Content()
        {
            var c = G.Content();
            c.Buildings["lumber_camp"]!["onNode"] = true;
            c.Buildings["lumber_camp"]!["pullTiles"] = PullTiles;
            c.Buildings["mine"]!["onNode"] = true;
            return c;
        }

        /// <summary>The first map with its trees, fog off, every building open, build anywhere, plenty to pay with.</summary>
        static Hollowtide.Game.Sim Game(int rules = World.RulesOnNode)
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);   // no waves: nothing wrecks the camp while a tree is cut down
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone", "coal" }) sim.Apply(new DebugGive(item, 5000));
            return sim;
        }

        /// <summary>The live nodes of this kind name with something left: slot, id, position.</summary>
        static List<(int slot, int id, Vec2 pos)> NodesOf(Hollowtide.Game.Sim sim, string kind)
        {
            var st = sim.State; var nodes = st.Nodes; var list = new List<(int, int, Vec2)>();
            for (int s = 0; s < nodes.High; s++)
            {
                if (!nodes.IsAlive(s) || nodes.Items[s].Kind < 0 || nodes.Items[s].Remaining < 1f) continue;
                if (st.NodeKindName(nodes.Items[s].Kind) == kind) list.Add((s, nodes.Items[s].Id, nodes.Items[s].Pos));
            }
            return list;
        }

        /// <summary>The first node of the kind where this building is accepted (checked, not placed), nearest the fire first.</summary>
        static (int slot, int id, Vec2 pos) FreeNode(Hollowtide.Game.Sim sim, string kind, string building)
        {
            var fire = sim.State.Hearthfire.Pos;
            foreach (var n in NodesOf(sim, kind).OrderBy(n => Vec2.Dist(n.pos, fire)))
                if (sim.Check(new PlaceBuilding(building, n.pos, 0)).Ok) return n;
            throw new System.Exception($"no {kind} node takes a {building}");
        }

        /// <summary>
        /// A spot beside a node of the kind (3 to 6 tiles from it, so still in the old work circle of 8) with no node of any kind within 2 tiles,
        /// where the check answers as asked. Found by reading the map, never typed.
        /// </summary>
        static Vec2 OffNode(Hollowtide.Game.Sim sim, string kind, string building, System.Func<Result, bool> answer)
        {
            var st = sim.State; var nodes = st.Nodes;
            var all = new List<Vec2>();
            for (int s = 0; s < nodes.High; s++) if (nodes.IsAlive(s) && nodes.Items[s].Kind >= 0) all.Add(nodes.Items[s].Pos);
            var fire = st.Hearthfire.Pos;
            foreach (var n in NodesOf(sim, kind).OrderBy(n => Vec2.Dist(n.pos, fire)))
                for (int dy = -6; dy <= 6; dy++)
                    for (int dx = -6; dx <= 6; dx++)
                    {
                        var p = n.pos + new Vec2(dx, dy) * GameContent.TileSize;
                        float d = Vec2.Dist(p, n.pos);
                        if (d < 3 * GameContent.TileSize || d > 6 * GameContent.TileSize) continue;
                        if (all.Any(q => Vec2.Dist(q, p) < 2 * GameContent.TileSize)) continue;
                        if (answer(sim.Check(new PlaceBuilding(building, p, 0)))) return p;
                    }
            throw new System.Exception($"no spot beside {kind} for {building}");
        }

        static int NodeSlotOf(Hollowtide.Game.Sim sim, int buildingId)
        {
            Assert.True(sim.World.Buildings.TryResolve(buildingId, out int s));
            return sim.World.Buildings.items[s].NodeSlot;
        }

        /// <summary>Stands in for a belt: what the building made leaves it at once, so it never stalls full. Returns the items made this tick.</summary>
        static int TickDrained(Hollowtide.Game.Sim sim, int buildingId, List<SimEvent> events)
        {
            int made = 0;
            foreach (var e in sim.Tick()) { events.Add(e); if (e.Type == CoreEvents.ItemProduced && e.Id == buildingId) made++; }
            if (sim.World.Buildings.TryResolve(buildingId, out int s))
            {
                ref var b = ref sim.World.Buildings.items[s];
                System.Array.Clear(b.Out, 0, b.Out.Length);
                b.OutTotal = 0;
            }
            return made;
        }

        static int Place(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            var r = sim.Apply(new PlaceBuilding(kind, at, 0));
            Assert.True(r.Ok, $"{kind} at {at}: {r.Reason}");
            G.Run(sim, Ticks(10));   // stands, whatever its build time
            return r.Id;
        }

        [Fact]
        public void A_camp_or_a_mine_off_its_node_is_refused_and_on_it_is_accepted()
        {
            var sim = Game();
            foreach (var (building, kind) in new[] { ("lumber_camp", "woods"), ("mine", "quarry") })
            {
                var off = OffNode(sim, kind, building, r => r.Reason == Reasons.NotANode);
                var offCheck = sim.Check(new PlaceBuilding(building, off, 0));
                var node = FreeNode(sim, kind, building);
                var onCheck = sim.Check(new PlaceBuilding(building, node.pos, 0));
                output.WriteLine($"{building}: off its {kind} at {off} -> {offCheck.Reason ?? "ok"}; on {kind} {node.id} at {node.pos} -> {onCheck.Reason ?? "ok"}");
                Assert.False(offCheck.Ok);
                Assert.Equal(Reasons.NotANode, offCheck.Reason);
                Assert.True(onCheck.Ok, onCheck.Reason);
                Assert.False(sim.Apply(new PlaceBuilding(building, off, 0)).Ok);   // Apply agrees with Check
                int id = Place(sim, building, node.pos);
                Assert.Equal(node.slot, NodeSlotOf(sim, id));
            }
        }

        [Fact]
        public void One_gatherer_per_node_a_second_on_a_held_node_is_refused_blocked()
        {
            var sim = Game();
            foreach (var (building, kind) in new[] { ("lumber_camp", "woods"), ("mine", "quarry") })
            {
                var node = FreeNode(sim, kind, building);
                int first = Place(sim, building, node.pos);
                int heldBy = sim.State.Nodes.Items[node.slot].OccupiedBy;
                var again = sim.Check(new PlaceBuilding(building, node.pos, 0));
                output.WriteLine($"{building} {first} on {kind} {node.id}: held by {heldBy}; a second there -> {again.Reason ?? "ok"}");
                Assert.Equal(first, heldBy);
                Assert.False(again.Ok);
                Assert.Equal("blocked", again.Reason);
            }
        }

        [Fact]
        public void A_camp_whose_tree_is_empty_pulls_the_closest_full_free_tree_onto_its_spot_and_gathers_on()
        {
            var sim = Game();
            sim.World.RegrowMultiplier = 0f;   // nothing grows back: the half tree stays half, the empty one stays empty
            float reach = PullTiles * GameContent.TileSize;
            var trees = NodesOf(sim, "woods");
            // a tree with at least three others in reach: the nearest made half full, the next the one to pull, the rest farther
            var (slot, treeId, spot) = trees.First(t => trees.Count(o => o.id != t.id && Vec2.Dist(o.pos, t.pos) <= reach) >= 3
                                                         && sim.Check(new PlaceBuilding("lumber_camp", t.pos, 0)).Ok);
            var near = trees.Where(o => o.id != treeId && Vec2.Dist(o.pos, spot) <= reach).OrderBy(o => Vec2.Dist(o.pos, spot)).ToList();
            int camp = Place(sim, "lumber_camp", spot);
            var nodes = sim.World.Nodes.items;
            var half = near[0];
            nodes[half.slot].Remaining = nodes[half.slot].MaxAmount * 0.5f;
            // the closest FULL tree; a tie in distance would make the pick ambiguous, so the test needs it strictly nearer than the next
            var expected = near.Skip(1).First();
            var farther = near.Skip(2).ToList();
            Assert.True(Vec2.Dist(expected.pos, spot) < Vec2.Dist(farther[0].pos, spot), "the map gives two full trees at the same distance");
            nodes[slot].Remaining = 1f;
            output.WriteLine($"camp {camp} on tree {treeId} at {spot}; half tree {half.id} at {Vec2.Dist(half.pos, spot):F1} m, full {expected.id} at {Vec2.Dist(expected.pos, spot):F1} m, next full {farther[0].id} at {Vec2.Dist(farther[0].pos, spot):F1} m");

            var events = new List<SimEvent>();
            int madeBefore = 0, madeAfter = 0; bool pulled = false;
            for (int t = 0; t < Ticks(30) && !pulled; t++) { madeBefore += TickDrained(sim, camp, events); pulled = events.Any(e => e.Type == (int)EventType.NodePulled); }
            Assert.True(pulled, "no NodePulled within 30 s of the tree running dry");
            var pull = events.First(e => e.Type == (int)EventType.NodePulled);
            output.WriteLine($"pulled tree {pull.Id} for camp {pull.Other} to {pull.Pos}; items before {madeBefore}");
            Assert.Equal(expected.id, pull.Id);
            Assert.Equal(camp, pull.Other);
            Assert.True(Vec2.Dist(pull.Pos, spot) < 0.01f, $"the pulled tree stands at {pull.Pos}, not the camp's spot {spot}");
            Assert.True(sim.World.Nodes.TryResolve(expected.id, out int pulledSlot));
            Assert.True(Vec2.Dist(nodes[pulledSlot].Pos, spot) < 0.01f);
            Assert.Equal(pulledSlot, NodeSlotOf(sim, camp));
            Assert.False(sim.World.Nodes.TryResolve(treeId, out _), "the empty tree is gone from under the camp");
            // the others did not move
            Assert.True(sim.World.Nodes.TryResolve(half.id, out int hs) && Vec2.Dist(nodes[hs].Pos, half.pos) < 0.01f, "the half tree moved");
            foreach (var f in farther) Assert.True(sim.World.Nodes.TryResolve(f.id, out int fs) && Vec2.Dist(nodes[fs].Pos, f.pos) < 0.01f, $"far tree {f.id} moved");

            float left = nodes[pulledSlot].Remaining;
            for (int t = 0; t < Ticks(10); t++) madeAfter += TickDrained(sim, camp, events);
            output.WriteLine($"items in the 10 s after the pull {madeAfter}; pulled tree {left} -> {nodes[pulledSlot].Remaining}");
            Assert.True(madeAfter > 0, "no wood after the pull");
            Assert.True(nodes[pulledSlot].Remaining < left, "the wood did not come from the pulled tree");
            Assert.Equal(pulledSlot, NodeSlotOf(sim, camp));   // never hops to another node
        }

        /// <summary>
        /// FTT-371, found by the newcomer's guided games: with trees regrowing as in a game, a camp cuts its tree bare and goes on with the next
        /// one pulled onto its spot; the bare tree under it is not taken away first (which left the camp with nothing, for good).
        /// </summary>
        [Fact]
        public void With_trees_regrowing_a_camp_cuts_its_tree_bare_and_goes_on_with_the_next_one_pulled_in()
        {
            var sim = Game();
            var trees = NodesOf(sim, "woods");
            var camps = new List<int>();
            foreach (var t in trees)   // four camps, apart: which comes first in a tick, the pull or the regrow pass, varies with the camp
            {
                if (camps.Count == 4) break;
                if (trees.Count(o => o.id != t.id && Vec2.Dist(o.pos, t.pos) <= PullTiles * GameContent.TileSize) < 3) continue;
                if (camps.Any(c => { sim.World.Buildings.TryResolve(c, out int cs); return Vec2.Dist(sim.World.Buildings.items[cs].Pos, t.pos) < 2 * PullTiles * GameContent.TileSize; })) continue;
                if (!sim.Check(new PlaceBuilding("lumber_camp", t.pos, 0)).Ok) continue;
                camps.Add(Place(sim, "lumber_camp", t.pos));
            }
            Assert.True(camps.Count >= 2, "fewer than two camp spots");
            var events = new List<SimEvent>();
            var made = new Dictionary<int, int>();
            for (int t = 0; t < Ticks(240); t++)   // 240 s: a tree of half purity gives 40 wood in 80 s
            {
                foreach (var e in sim.Tick()) { events.Add(e); if (e.Type == CoreEvents.ItemProduced && camps.Contains(e.Id)) made[e.Id] = made.GetValueOrDefault(e.Id) + 1; }
                foreach (int c in camps) if (sim.World.Buildings.TryResolve(c, out int s)) { ref var b = ref sim.World.Buildings.items[s]; System.Array.Clear(b.Out, 0, b.Out.Length); b.OutTotal = 0; }
            }
            foreach (int camp in camps)
            {
                int pulls = events.Count(e => e.Type == (int)EventType.NodePulled && e.Other == camp);
                output.WriteLine($"camp {camp}: {made.GetValueOrDefault(camp)} wood in 240 s, {pulls} trees pulled in");
                Assert.True(pulls >= 2, $"camp {camp}: only {pulls} trees pulled in 240 s");
                Assert.True(made.GetValueOrDefault(camp) >= 100, $"camp {camp}: only {made.GetValueOrDefault(camp)} wood in 240 s");
                Assert.True(NodeSlotOf(sim, camp) >= 0 && sim.World.Nodes.IsAlive(NodeSlotOf(sim, camp)), $"camp {camp} is left with no tree");
            }
        }

        [Fact]
        public void The_picture_gives_each_nodes_amount_left_as_a_share()
        {
            var sim = Game();
            sim.World.RegrowMultiplier = 0f;
            var tree = FreeNode(sim, "woods", "lumber_camp");
            int camp = Place(sim, "lumber_camp", tree.pos);
            float Share()
            {
                var snap = new RenderSnapshot(Caps.Default(false));
                new SnapshotFiller(sim).Fill(snap);
                int i = Enumerable.Range(0, snap.NodeCount).Single(k => snap.NodeId[k] == tree.id);
                return snap.NodeShare[i];
            }
            var nodes = sim.World.Nodes.items;
            Assert.True(sim.World.Nodes.TryResolve(tree.id, out int s));
            nodes[s].Remaining = nodes[s].MaxAmount;   // full, whatever the camp cut while it stood up
            float start = Share();
            var events = new List<SimEvent>();
            float mid = -1;
            for (int t = 0; t < Ticks(120) && nodes[s].Remaining >= 0.25f * nodes[s].MaxAmount; t++)
            {
                TickDrained(sim, camp, events);
                if (mid < 0 && nodes[s].Remaining < 0.75f * nodes[s].MaxAmount) mid = Share();
            }
            float low = Share();
            output.WriteLine($"tree {tree.id}: share full {start}, past a quarter cut {mid}, under a quarter left {low} ({nodes[s].Remaining}/{nodes[s].MaxAmount})");
            Assert.Equal(1f, start, 3);
            Assert.InRange(mid, 0.25f, 0.75f);
            Assert.InRange(low, 0f, 0.2499f);
        }

        /// <summary>A mine on an ore the fire has not opened yet says the level that opens it, as before rules 146 (the helper's catch).</summary>
        [Fact]
        public void A_mine_on_an_ore_not_open_yet_says_its_level()
        {
            var o = new SimOptions { IgnoreFog = true, StartLevel = 1 };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) sim.Apply(new DebugGive(item, 5000));
            var st = sim.State; var nodes = st.Nodes;
            int mine = sim.Content.Tables.FindBuilding("mine");
            var shut = Enumerable.Range(0, nodes.High).Where(s => nodes.IsAlive(s) && nodes.Items[s].Kind >= 0 && sim.Content.Tables.Buildings[mine].Works(nodes.Items[s].Kind)
                && !sim.World.ItemOpen(nodes.Items[s].Item)).Select(s => nodes.Items[s]).First();
            var r = sim.Check(new PlaceBuilding("mine", shut.Pos, 0));
            output.WriteLine($"a mine on {st.NodeKindName(shut.Kind)} at {shut.Pos}, fire level 1: {r.Reason ?? "ok"}");
            Assert.StartsWith("locked_", r.Reason);
        }

        [Fact]
        public void Under_rules_145_a_camp_off_a_tree_is_still_accepted()
        {
            var sim = Game(World.RulesOnNode - 1);
            var off = OffNode(sim, "woods", "lumber_camp", r => r.Ok);
            var r = sim.Check(new PlaceBuilding("lumber_camp", off, 0));
            output.WriteLine($"rules {World.RulesOnNode - 1}: a camp beside the trees at {off} -> {r.Reason ?? "ok"}");
            Assert.True(r.Ok, r.Reason);
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", off, 0)).Ok);
        }
    }
}
