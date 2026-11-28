using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 72 (Yassine via design: "on a 40 m wall, 80 runners must cover at least 30 m before any spot is 3 rows deep"): pilers
    /// spread along the whole face before the rows deepen.
    /// </summary>
    public class PileSpreadTests
    {
        readonly ITestOutputHelper output;
        public PileSpreadTests(ITestOutputHelper o) { output = o; }

        (float spanAtThird, float spanEnd, int deepest) Night(int rules)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 9000)).Ok);
            foreach (var item in new[] { "plank", "block", "iron", "stone" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 10;
            // A closed box round the fire, its north face 40 m: they cannot walk round.
            var ps = new[] { new Vec2(h.x - 20, y), new Vec2(h.x + 20, y), new Vec2(h.x + 20, y - 20), new Vec2(h.x - 20, y - 20), new Vec2(h.x - 20, y) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone")); Assert.True(lay.Ok, lay.ToString()); }
            G.Run(sim, 20 * 40);
            var w = sim.World;
            foreach (var q in Enumerable.Range(0, w.Walls.High).Where(w.Walls.IsAlive)) { w.Walls.items[q].MaxHp = 1e7f; w.Walls.items[q].Hp = 1e7f; }
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int runner = sim.Content.Tables.FindEnemy("runner");
            var mine = new HashSet<int>();
            for (int i = 0; i < 80; i++) mine.Add(w.SpawnEnemy(runner, new Vec2(h.x - 4 + (i % 8), y + 8 + i / 8), -1));
            float spanAtThird = -1; int deepest = 0;
            float Span()
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s) || !mine.Contains(w.Enemies.IdOf(s)) || w.PileRow(w.Enemies.IdOf(s)) != 0) continue;
                    lo = System.Math.Min(lo, w.Enemies.x[s]); hi = System.Math.Max(hi, w.Enemies.x[s]);
                }
                return hi > lo ? hi - lo : 0f;
            }
            for (int t = 0; t < 20 * 60; t++)
            {
                sim.Tick();
                if (t % 5 != 0) continue;
                for (int s = 0; s < w.Enemies.High; s++)
                    if (w.Enemies.IsAlive(s) && mine.Contains(w.Enemies.IdOf(s))) deepest = System.Math.Max(deepest, w.PileRow(w.Enemies.IdOf(s)) + 1);
                if (spanAtThird < 0 && deepest >= 3) spanAtThird = Span();
            }
            float spanEnd = Span();
            output.WriteLine($"rules {rules}, 80 runners at a 40 m stone face: row 0 spread over {spanAtThird:0.0} m when a spot first got 3 deep (-1: never), {spanEnd:0.0} m at the end, deepest {deepest} rows");
            return (spanAtThird, spanEnd, deepest);
        }

        [Fact]
        public void Eighty_runners_cover_thirty_metres_of_a_forty_metre_wall_before_any_spot_is_three_deep()
        {
            var before = Night(World.RulesPileSpread - 1);
            Assert.True(before.spanAtThird >= 0 && before.spanAtThird < 30f, $"before: {before.spanAtThird:0.0} m");
            var now = Night(World.RulesNow);
            Assert.True(now.spanAtThird < 0 || now.spanAtThird >= 30f, $"now: {now.spanAtThird:0.0} m");
            Assert.True(now.deepest <= 2, $"now {now.deepest} rows deep");
            Assert.True(now.spanEnd >= 25f, $"now at the end: {now.spanEnd:0.0} m");   // 80 fit in one row 27 m long
        }
    }
}
