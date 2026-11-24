#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 24 Nov (the web replay of Blank none parted from the Mac's at tick 10989, only the belt items differing: the web block of limits.json
    /// held 3000 belt items against 5000, and the browser refused the rest): the store sizes are rules, the same on every platform. A
    /// platform's block of limits.json gives only its drawing pace (ticksPerFrameCap); a store cap written in it changes nothing.
    /// </summary>
    public class StoreCapsTests
    {
        static void SameStores(Limits a, Limits b)
        {
            Assert.Equal(a.MaxEnemies, b.MaxEnemies);
            Assert.Equal(a.MaxProjectiles, b.MaxProjectiles);
            Assert.Equal(a.MaxBeltItems, b.MaxBeltItems);
            Assert.Equal(a.MaxUnits, b.MaxUnits);
        }

        [Fact]
        public void The_web_and_the_desktop_get_the_same_stores()
        {
            SameStores(GameContent.Build(G.Content(), 3, "desktop").Tables.Limits, GameContent.Build(G.Content(), 3, "web").Tables.Limits);
        }

        [Fact]
        public void A_store_cap_in_a_platform_block_changes_nothing_but_its_pace_does()
        {
            var c = G.Content();
            c.Limits = (JObject)c.Limits.DeepClone();
            c.Limits["web"] = new JObject { ["maxEnemies"] = 7, ["maxProjectiles"] = 7, ["maxBeltItems"] = 7, ["maxUnits"] = 7, ["ticksPerFrameCap"] = 1 };
            var desktop = GameContent.Build(c, 3, "desktop");
            var web = GameContent.Build(c, 3, "web");
            SameStores(desktop.Tables.Limits, web.Tables.Limits);
            Assert.Equal(1, web.TicksPerFrameCap);
        }

        [Fact]
        public void The_picture_holds_as_much_as_the_stores_on_the_web_too()
        {
            var text = System.IO.File.ReadAllText(System.IO.Path.Combine(Fixtures.ContentDir, "limits.json"));
            var files = new System.Collections.Generic.Dictionary<string, string> { ["limits"] = text };
            var lim = GameContent.Build(G.Content(), 3, "web").Tables.Limits;
            foreach (bool web in new[] { false, true })
            {
                var caps = Hollowtide.Bridge.Caps.FromLimits(files, web);
                Assert.Equal(lim.MaxEnemies, caps.Enemies); Assert.Equal(lim.MaxUnits, caps.Units);
                Assert.Equal(lim.MaxProjectiles, caps.Projectiles); Assert.Equal(lim.MaxBeltItems, caps.BeltItems);
            }
        }

        [Fact]
        public void Stores_written_at_the_top_level_are_read_there()
        {
            var c = G.Content();
            c.Limits = (JObject)c.Limits.DeepClone();
            c.Limits["maxBeltItems"] = 4321;
            Assert.Equal(4321, GameContent.Build(c, 3, "web").Tables.Limits.MaxBeltItems);
            Assert.Equal(4321, GameContent.Build(c, 3, "desktop").Tables.Limits.MaxBeltItems);
        }
    }
}
