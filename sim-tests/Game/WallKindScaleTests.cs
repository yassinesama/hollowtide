using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 18 Nov, rules 48 (Yassine via design: the ram carrier, the counter to stone walls): an enemy's "wallKindScale" multiplies its blows on the
    /// wall kinds it lists, and on their gates.
    /// </summary>
    public class WallKindScaleTests
    {
        readonly ITestOutputHelper output;
        public WallKindScaleTests(ITestOutputHelper o) { output = o; }

        float Lost(int rules, string wall)
        {
            var c = G.Content();
            ((JObject)c.Enemies["shield_husk"])["wallKindScale"] = new JObject { ["stone"] = 3.0 };
            ((JObject)c.Enemies["shield_husk"]).Remove("vsMaterial");   // this test measures wallKindScale alone (content's vsMaterial came with rules 64)
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron" }) Assert.True(sim.Apply(new DebugGive(item, 5000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            var line = G.WallAcross(sim, h + new Vec2(-30, 14), h + new Vec2(30, 14), wall);   // rules 117: a line with open ends is walked round
            Assert.True(line.Ok, line.ToString());
            G.Run(sim, 20 * 30);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("shield_husk", h + new Vec2(0, 20), 1, 1f)).Ok);
            float lost = 0;
            for (int k = 0; k < 20 * 30; k++)
                foreach (var ev in G.Run(sim, 1))
                    if (ev.Type == CoreEvents.EnemyStruck && sim.World.Walls.TryResolve(ev.Other, out _) && lost == 0) lost = ev.Amount;
            output.WriteLine($"rules {rules}, a husk listed as 3 on stone, its first blow on a {wall} line: {lost:0.0} hit points");
            return lost;
        }

        [Fact]
        public void A_kind_listed_strong_on_stone_hits_stone_harder_and_wood_as_before()
        {
            float before = Lost(World.RulesWallKindScale - 1, "stone"), now = Lost(World.RulesNow, "stone");
            Assert.True(before > 0);
            Assert.Equal(before * 3f, now, 0);
            Assert.Equal(Lost(World.RulesWallKindScale - 1, "palisade"), Lost(World.RulesNow, "palisade"), 0);
        }
    }
}
