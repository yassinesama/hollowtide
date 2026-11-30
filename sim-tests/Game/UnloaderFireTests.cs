#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 30 Nov, his game: copper from an unloader into a storehouse that feeds a tesla tower, the storehouse count stuck at 1 while copper kept
    /// coming in. With the fire out of copper the unloader drained the storehouse its own belt fills, so the same copper went round. From
    /// rules 164 (World.RulesUnloaderFire) an unloader takes only what the fire holds.
    /// </summary>
    public class UnloaderFireTests
    {
        readonly ITestOutputHelper output;
        public UnloaderFireTests(ITestOutputHelper o) { output = o; }

        static ContentSet C()
        {
            var c = G.Content();
            var row = (Newtonsoft.Json.Linq.JObject)c.Buildings["storehouse"]!;
            row["storeMax"] = 60; row["itemsPerSecond"] = 1;   // the frozen content predates the storehouse's own stock
            return c;
        }

        /// <summary>A storehouse holding 10 copper, the fire none, an unloader against its east side set to copper (the frozen content's storehouse is 4 by 4); the storehouse's copper after 5 s.</summary>
        int StoreCopperAfter(int rules)
        {
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(C(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            var st = sim.Apply(new PlaceBuilding("storehouse", G.Foot(6, 6, 4), 0));
            Assert.True(st.Ok, st.ToString());
            var un = sim.Apply(new PlaceBuilding("unloader", G.Foot(10, 6, 2), 0));
            Assert.True(un.Ok, un.ToString());
            G.Run(sim, 2);
            int copper = sim.Content.Tables.Items.Find("copper");
            Assert.True(sim.World.Buildings.TryResolve(st.Id, out int s));
            sim.World.AddToPile(copper, -sim.World.FireShare(copper));   // the fire's starting copper gone: all the copper is in the storehouse
            var ev = new EventBuffer(4096);
            for (int i = 0; i < 10; i++) Assert.True(sim.World.Insert(ref sim.World.Buildings.items[s], copper, ev));
            Assert.Equal(0, sim.World.FireShare(copper));
            Assert.True(sim.Apply(new SetUnloaderItem(un.Id, copper)).Ok);
            G.Run(sim, 20 * 5);
            int left = sim.World.Buildings.items[s].Stock[copper];
            output.WriteLine($"rules {rules}: the storehouse holds {left} copper after 5 s");
            return left;
        }

        [Fact]
        public void An_unloader_never_takes_a_storehouses_stock()
        {
            Assert.Equal(10, StoreCopperAfter(World.RulesNow));
            Assert.True(StoreCopperAfter(World.RulesUnloaderFire - 1) < 10, "before rules 164 the unloader drained the storehouse");
        }
    }
}
