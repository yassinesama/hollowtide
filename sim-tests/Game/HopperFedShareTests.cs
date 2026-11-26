#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT hopper-fed-share: a hopper tower's fed share compares shots with shots. Its wood went into the hopper as one item
    /// while the share counted the shots it could fire, so an item worth three shots, arriving just fast enough, read a third fed.
    /// </summary>
    public class HopperFedShareTests
    {
        [Fact]
        public void A_three_shot_item_arriving_at_full_pace_reads_fully_fed()
        {
            var c = G.Content();
            var r = (JObject)c.Buildings["arrow_tower"]!;
            var wood = (JObject)r["feeds"]!["wood"]!;
            wood.Remove("storeMax");   // a hopper feed, not a store
            wood["shotsPerItem"] = 3;
            wood["shotsPerSecond"] = 1.5;   // three shots every two seconds
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank" }) sim.Apply(new DebugGive(item, 2000));
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var p = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 10, 2), 0));
            Assert.True(p.Ok, p.ToString());
            G.Run(sim, 20 * 20);
            int w = sim.State.ItemIndex("wood");
            Assert.True(sim.World.Buildings.TryResolve(p.Id, out int s));
            Assert.Equal(0, sim.World.Tables.Buildings[sim.World.Buildings.items[s].Kind].FeedByItem[w].StoreMax);
            for (int i = 0; i < 6; i++)   // twelve seconds: the share's ten second window holds feeding only
            {
                Assert.True(sim.World.Insert(ref sim.World.Buildings.items[s], w, new EventBuffer(256)));
                G.Run(sim, 2 * SimTime.TicksPerSecond);
            }
            float fed = sim.World.Buildings.items[s].FedPercent;
            Assert.True(fed >= 95f, $"one three shot item every two seconds at three shots per two seconds reads {fed} percent fed");
        }
    }
}
