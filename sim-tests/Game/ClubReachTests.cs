using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 70 (design: the shield husk becomes a bone giant smashing walls with a club; feel: the club head lands about 3.7 m
    /// ahead of the body's middle): "clubReachTiles" lets a fighter on foot strike a wall from that far off, without becoming a shooter.
    /// </summary>
    public class ClubReachTests
    {
        readonly ITestOutputHelper output;
        public ClubReachTests(ITestOutputHelper o) { output = o; }

        (float off, int blows) FirstBlow(int rules)
        {
            var c = G.Content();
            ((JObject)c.Enemies["shield_husk"])["clubReachTiles"] = 3;
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            var line = G.WallAcross(sim, h + new Vec2(-30, 14), h + new Vec2(30, 14), "stone");   // rules 117: a line with open ends is walked round
            Assert.True(line.Ok, line.ToString());
            G.Run(sim, 20 * 30);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World;
            int husk = w.SpawnEnemy(sim.Content.Tables.FindEnemy("shield_husk"), h + new Vec2(0, 24), -1);
            float off = -1; int blows = 0;
            for (int t = 0; t < 20 * 40; t++)
                foreach (var ev in sim.Tick().ToArray())
                    if (ev.Type == CoreEvents.EnemyStruck && ev.Id == husk && w.Walls.TryResolve(ev.Other, out _))
                    {
                        blows++;
                        if (off < 0 && w.Enemies.TryResolve(husk, out int hs)) off = w.Enemies.y[hs] - (h.y + 14);
                    }
            output.WriteLine($"rules {rules}, a husk with a 3 tile club at a stone line: first blow from {off:0.0} m off the line, blows in 40 s {blows}");
            return (off, blows);
        }

        [Fact]
        public void The_club_strikes_the_wall_from_three_metres_off()
        {
            var before = FirstBlow(World.RulesClub - 1);
            var now = FirstBlow(World.RulesNow);
            Assert.True(before.off >= 0 && before.off < 2f, $"before from {before.off:0.0} m");
            Assert.True(now.off > 3f && now.off < 5f, $"now from {now.off:0.0} m");
            Assert.True(now.blows > 0);
        }
    }
}
