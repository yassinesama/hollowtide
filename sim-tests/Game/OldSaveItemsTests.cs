#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-352 (found by the bots 27 Nov: a save from before a new item row loaded under the new content, then crashed mid game in
    /// World.RollRates). A building keeps lists sized by the item count; a save whose buildings were sized for another count is refused as an
    /// old save with a plain reason, so the game falls back to its command log instead of crashing later.
    /// </summary>
    public class OldSaveItemsTests
    {
        readonly ITestOutputHelper output;
        public OldSaveItemsTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void A_save_made_before_an_item_row_was_added_is_refused_as_an_old_save_not_crashing_later()
        {
            var o = TestGame.Options(so => so.FireCannotGoOut = true);
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 7, o);
            G.Run(sim, 20);
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(sim.hearthfireId, out int fs));
            w.CountRate(ref w.Buildings.items[fs], 0, 0, 1);   // the fire's card has counted an item: its rate lists exist, sized for today's items
            G.Run(sim, 20);
            var state = sim.SaveState();

            var newer = G.Content();
            newer.Items["pearl"] = JObject.Parse(@"{""color"": ""#ffffff"", ""raw"": true, ""level"": 1, ""ring"": 0, ""icon"": ""Items/pearl"", ""name"": ""pearl"", ""plural"": ""pearls""}");
            var e = Record.Exception(() =>
            {
                var back = Hollowtide.Game.Sim.ResumeState(G.Map(), newer, state, o);
                G.Run(back, 20 * 30);
                Assert.True(back.World.Buildings.TryResolve(back.hearthfireId, out int bs));
                back.World.CountRate(ref back.World.Buildings.items[bs], 0, 0, 1);   // the game counts an item again, 30 s on
            });
            output.WriteLine($"loaded under one more item: {e?.GetType().Name ?? "no refusal"}: {e?.Message}");
            Assert.IsType<SnapshotRefused>(e);
            Assert.StartsWith("old_save:", e!.Message);
            Assert.Contains("item", e.Message);

            var same = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), state, o);   // the same content still loads
            Assert.Equal(sim.Hash(), same.Hash());
        }
    }
}
