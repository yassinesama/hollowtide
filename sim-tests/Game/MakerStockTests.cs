using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, "Makers that make sense, 10 Nov 2026": a full output stops the maker, full inputs back the belt up, the out hop only for what leaves.
    public class MakerStockTests
    {
        /// <summary>Written on the sawmill as a maker (two wood in, one plank out): runs on the content from before wood and plank merged (15 Nov).</summary>
        public MakerStockTests() => Fixtures.UsePlanks();

        static Hollowtide.Game.Sim Sim()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, MaxRing = 3 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        /// <summary>Feeds the building item every tick, as a belt that never runs dry; returns every event and how many it took.</summary>
        static List<SimEvent> FeedFor(Hollowtide.Game.Sim sim, int id, int item, int ticks, out int taken)
        {
            var all = new List<SimEvent>();
            var buf = new EventBuffer(64);
            taken = 0;
            for (int t = 0; t < ticks; t++)
            {
                sim.World.Buildings.TryResolve(id, out int s);
                if (sim.World.Insert(ref sim.World.Buildings.items[s], item, buf)) taken++;
                all.AddRange(sim.Tick().ToArray());
            }
            return all;
        }

        [Fact]
        public void A_sawmill_with_no_way_out_fills_its_output_then_stops_and_takes_no_more_wood_than_its_input_cap()
        {
            var sim = Sim();
            var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0));
            Assert.True(mill.Ok, mill.ToString());
            G.Run(sim, 20 * 10);
            int wood = sim.State.ItemIndex("wood"), plank = sim.State.ItemIndex("plank");
            var k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("sawmill")];
            var ev = FeedFor(sim, mill.Id, wood, 20 * 300, out int taken);
            sim.World.Buildings.TryResolve(mill.Id, out int s);
            var b = sim.World.Buildings.Items[s];
            Assert.True(b.OutTotal <= k.OutputCap, $"out {b.OutTotal} over its cap {k.OutputCap}");
            Assert.True(b.Stock[wood] <= k.CapOf(wood), $"wood {b.Stock[wood]} over its cap {k.CapOf(wood)}");
            Assert.Equal(-1, b.Recipe);                                                            // nothing cooking past the cap
            Assert.Equal(StallReason.OutputFull, b.Stall);
            int made = ev.Count(e => e.Type == CoreEvents.ItemProduced && e.Id == mill.Id);
            Assert.Equal(b.OutTotal, made);                                                        // nothing made on top of a full output
            Assert.DoesNotContain(ev, e => e.Type == CoreEvents.ItemOut && e.Id == mill.Id);       // nothing left, so no out hop
            Assert.Equal(b.Stock[wood] + made * k.Recipes[0].InCount[0] / k.Recipes[0].OutCount[0], taken);
        }

        [Fact]
        public void The_out_hop_fires_once_per_item_that_really_leaves_onto_the_belt()
        {
            var sim = Sim();
            var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0));
            Assert.True(mill.Ok, mill.ToString());
            sim.World.Buildings.TryResolve(mill.Id, out int s0);
            G.Run(sim, 20 * 10);
            // An output belt off its front, three tiles.
            var socket = new List<Socket>();
            sim.World.SocketsOf(s0, socket);
            var outSock = socket.First(x => !x.In);
            var dir = (outSock.Pos - sim.World.Buildings.Items[s0].Pos).Normalized;
            var belt = sim.Apply(new PlaceBelt(new List<Vec2> { outSock.Pos + dir * 1f, outSock.Pos + dir * 7f }));
            Assert.True(belt.Ok, belt.ToString());
            G.Run(sim, 20 * 10);
            int wood = sim.State.ItemIndex("wood");
            var ev = FeedFor(sim, mill.Id, wood, 20 * 240, out _);
            int left = ev.Count(e => e.Type == CoreEvents.ItemOut && e.Id == mill.Id);
            int made = ev.Count(e => e.Type == CoreEvents.ItemProduced && e.Id == mill.Id);
            sim.World.Buildings.TryResolve(mill.Id, out int s);
            Assert.True(left > 0, "some planks left");
            Assert.Equal(made - sim.World.Buildings.Items[s].OutTotal, left);                     // every plank made either left (one hop each) or is still inside
            Assert.True(sim.World.Buildings.Items[s].OutTotal <= sim.Content.Tables.Buildings[sim.World.Buildings.Items[s].Kind].OutputCap);
        }

        [Fact]
        public void The_maker_card_lists_each_recipe_and_its_stocks_with_their_caps()
        {
            var sim = Sim();
            var mill = sim.Apply(new PlaceBuilding("sawmill", G.Foot(6, 6, 3), 0));
            Assert.True(mill.Ok, mill.ToString());
            G.Run(sim, 20 * 10);
            int wood = sim.State.ItemIndex("wood"), plank = sim.State.ItemIndex("plank");
            FeedFor(sim, mill.Id, wood, 20, out _);
            var makes = new List<MakeLine>(); var ins = new List<StockLine>(); var outs = new List<StockLine>();
            sim.World.Buildings.TryResolve(mill.Id, out int s);
            sim.State.MakerCard(sim.World.Buildings.Items[s], makes, ins, outs);
            var k = sim.Content.Tables.Buildings[sim.World.Buildings.Items[s].Kind];
            Assert.Equal(k.Recipes.Length, makes.Count);
            Assert.Contains(makes, m => m.Item == plank && m.Running && m.Progress > 0f);
            Assert.Contains(ins, l => l.Item == wood && l.Cap == k.CapOf(wood));
            Assert.Contains(outs, l => l.Item == plank && l.Cap == k.OutputCap);
            Assert.Equal(ins.Count, ins.Select(l => l.Item).Distinct().Count());                    // a shared input once
        }

        [Fact]
        public void A_barracks_at_the_unit_cap_takes_no_more_inputs()
        {
            var sim = Sim();
            var bar = sim.Apply(new PlaceBuilding("barracks", G.Foot(6, 2, 3), 180));
            Assert.True(bar.Ok, bar.ToString());
            G.Run(sim, 20 * 10);
            int wood = sim.State.ItemIndex("wood");
            sim.World.Buildings.TryResolve(bar.Id, out int s);
            Assert.True(sim.World.Accepts(sim.World.Buildings.Items[s], wood));
            int cap = sim.World.UnitCap;
            sim.Apply(new DebugSpawnUnit("knight", sim.Map.Hearthfire + new Vec2(4, 4), cap));
            Assert.True(sim.World.OrdinaryUnitCount >= cap);
            Assert.False(sim.World.Accepts(sim.World.Buildings.Items[s], wood));
        }
    
        [Fact]
        public void A_barracks_stocks_enough_for_five_more_of_each_unit_and_its_card_shows_the_queue()
        {
            var sim = Sim();
            var bar = sim.Apply(new PlaceBuilding("barracks", G.Foot(6, 2, 3), 180));
            Assert.True(bar.Ok, bar.ToString());
            G.Run(sim, 20 * 10);
            var k = sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding("barracks")];
            Assert.Equal(5, k.QueueMax);
            int coal = sim.State.ItemIndex("coal");
            int most = k.Recipes.Where(r => r.Uses(coal)).Max(r => r.InCount[System.Array.IndexOf(r.In, coal)]);
            Assert.Equal(5 * most, k.CapOf(coal));
            sim.World.Buildings.TryResolve(bar.Id, out int s);
            var buf = new EventBuffer(16);
            int took = 0;
            while (sim.World.Insert(ref sim.World.Buildings.items[s], coal, buf)) took++;
            Assert.Equal(5 * most, took);                                                          // then the coal backs up on the belt
            var makes = new List<MakeLine>(); var ins = new List<StockLine>(); var outs = new List<StockLine>();
            foreach (var r in k.Recipes)
                for (int i = 0; i < r.In.Length; i++)
                    while (sim.World.Insert(ref sim.World.Buildings.items[s], r.In[i], buf)) { }
            sim.State.MakerCard(sim.World.Buildings.Items[s], makes, ins, outs);
            Assert.All(makes, m => Assert.Equal(5, m.Queued));
        }
}
}
