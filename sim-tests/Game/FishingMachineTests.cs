#nullable enable
using System;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 27 Nov, FTT-313 (his words: "have the fishing ponds added to the map, just 1 is ok, and have fish added as a material"): the SHIPPED rows
    /// (content/, read live: the frozen copy has no fish) and the SHIPPED abbey. A fishing machine beside the abbey's pond puts 10 fish a
    /// minute on its belt (one every 6 s), and a fifth machine on the same pond is refused as the deposit's four are taken.
    /// </summary>
    public class FishingMachineTests
    {
        readonly ITestOutputHelper output;
        public FishingMachineTests(ITestOutputHelper o) { output = o; }

        static Hollowtide.Game.Sim Make()
        {
            string dir = Fixtures.LiveContentDir;
            var o = TestGame.Options(so => so.StartLevel = 2);
            // 30 Nov: the abbey has no pond any more (his words 29 Nov: "Remove the ponds also"); the test puts the old one back where
            // it was (as the map had it: tiles 10, 13, radius 1.5, 600 fish), so the fishing machine keeps its proof.
            var map = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(dir, "maps", "abbey.json")));
            ((Newtonsoft.Json.Linq.JArray)map["nodes"]!).Add(Newtonsoft.Json.Linq.JObject.Parse(
                "{\"id\": \"pond_north\", \"kind\": \"pond\", \"pos\": [10.0, 13.0], \"radius\": 1.5, \"amount\": 600, \"purity\": 1.0}"));
            var sim = Hollowtide.Game.Sim.Create(MapData.FromJson(map.ToString(), "maps/abbey"), GameContent.Build(ContentSet.FromDirectory(dir), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "plank", "stone", "block" }) sim.Apply(new DebugGive(item, 2000));
            return sim;
        }

        static int PondSlot(Hollowtide.Game.Sim sim)
        {
            var w = sim.World;
            int kind = sim.Content.Tables.NodeKinds.Find("pond");
            Assert.True(kind >= 0, "nodes.json has no pond");
            for (int s = 0; s < w.Nodes.High; s++) if (w.Nodes.IsAlive(s) && w.Nodes.items[s].Kind == kind) return s;
            throw new Exception("the abbey has no pond");
        }

        /// <summary>The spots round the pond where a fishing machine stands, nearest first.</summary>
        static System.Collections.Generic.IEnumerable<Vec2> Spots(Vec2 at)
        {
            for (int r = 3; r <= 7; r++)
                for (int a = 0; a < 16; a++)
                {
                    double ang = a * Math.PI / 8;
                    yield return new Vec2((float)Math.Round(at.x + r * Math.Cos(ang)), (float)Math.Round(at.y + r * Math.Sin(ang)));
                }
        }

        [Fact]
        public void A_fishing_machine_beside_the_abbey_pond_puts_ten_fish_a_minute_on_its_belt()
        {
            var sim = Make();
            var w = sim.World;
            int pond = PondSlot(sim);
            var at = w.Nodes.items[pond].Pos;
            int placed = 0;
            foreach (var p in Spots(at))
            {
                var r = sim.Apply(new PlaceBuilding("fishery", sim.SnapBuilding(p, 2), 0));
                if (r.Ok) { placed = r.Id; break; }
            }
            Assert.True(placed != 0, "no spot for a fishery beside the pond at " + at);
            G.Run(sim, SimTime.TicksPerSecond);
            Assert.True(w.Buildings.TryResolve(placed, out int b));
            Assert.Equal(pond, w.Buildings.items[b].NodeSlot);
            int fish = sim.Content.Tables.Items.Find("fish");
            int dug = 0;
            for (int i = 0; i < 60 * SimTime.TicksPerSecond; i++)
            {
                sim.Tick();
                ref var bb = ref w.Buildings.items[b];
                dug += bb.Out[fish];
                Array.Clear(bb.Out, 0, bb.Out.Length);   // a belt takes every item at once
                bb.OutTotal = 0;
            }
            output.WriteLine($"fishery on the pond at {at}: {dug} fish in 60 s");
            Assert.InRange(dug, 9, 11);   // one fish either way: where the first one falls
        }

        [Fact]
        public void The_pond_takes_four_fishing_machines_and_refuses_a_fifth()
        {
            var sim = Make();
            int pond = PondSlot(sim);
            var at = sim.World.Nodes.items[pond].Pos;
            int placed = 0;
            string? fifth = null;
            foreach (var p in Spots(at))
            {
                var c = sim.Check(new PlaceBuilding("fishery", sim.SnapBuilding(p, 2), 0));
                if (placed == 4) { if (c.Reason != "blocked") { fifth = c.Reason; break; } continue; }
                if (!c.Ok) continue;
                Assert.True(sim.Apply(new PlaceBuilding("fishery", sim.SnapBuilding(p, 2), 0)).Ok);
                placed++;
                G.Run(sim, 1);
            }
            Assert.Equal(4, placed);
            Assert.Equal(Reasons.DepositFull, fifth);
        }
    }
}
