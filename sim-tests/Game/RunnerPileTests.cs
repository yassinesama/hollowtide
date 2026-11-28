using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, rules 51 (Yassine via design, "Spice" 2): runners pile against a wall; once enough press on the same piece (the wall kind's
    /// "pileToClimb"), the next ones climb over and carry on inside. A taller wall needs a bigger pile.
    /// </summary>
    public class RunnerPileTests
    {
        readonly ITestOutputHelper output;
        public RunnerPileTests(ITestOutputHelper o) { output = o; }

        (int climbs, int piles, int inside) Night(int rules, int pileToClimb, int runners = 14)
        {
            var c = G.Content();
            ((JObject)c.Enemies["runner"])["pileClimbs"] = true;
            ((JObject)((JObject)c.Buildings["walls"])["palisade"])["pileToClimb"] = pileToClimb;
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 5000)).Ok);
            var h = sim.World.Grid.CellCentre(sim.World.Grid.CellOf(sim.Map.Hearthfire)) + new Vec2(0.5f, 0.5f);
            float y = h.y + 14;
            var line = sim.Apply(new PlaceWall(new Vec2(h.x - 30, y), new Vec2(h.x + 30, y), "palisade"));   // across their whole way
            Assert.True(line.Ok, line.ToString());
            G.Run(sim, 20 * 30);
            foreach (var wl in Enumerable.Range(0, sim.World.Walls.High).Where(sim.World.Walls.IsAlive)) { sim.World.Walls.items[wl].MaxHp = 1e6f; sim.World.Walls.items[wl].Hp = 1e6f; }   // it never breaks: only climbing gets them in
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int runner = sim.Content.Tables.FindEnemy("runner");
            var mine = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < runners; i++) mine.Add(sim.World.SpawnEnemy(runner, new Vec2(h.x - 3 + (i % 7), y + 8 + i / 7), -1));
            int climbs = 0, piles = 0;
            var wentIn = new System.Collections.Generic.HashSet<int>();
            for (int k = 0; k < 40; k++)
            {
                for (int s = 0; s < sim.World.Enemies.High; s++) if (sim.World.Enemies.IsAlive(s) && mine.Contains(sim.World.Enemies.IdOf(s)) && sim.World.Enemies.y[s] < y - 1) wentIn.Add(sim.World.Enemies.IdOf(s));
                foreach (var ev in G.Run(sim, 20))
                {
                    if (ev.Type == CoreEvents.EnemyLeapt && mine.Contains(ev.Id)) climbs++;
                    if (ev.Type == CoreEvents.PileFormed) piles++;
                }
            }
            int inside = wentIn.Count;
            output.WriteLine($"rules {rules}, pile to climb {pileToClimb}, {runners} runners at an unbreakable palisade: climbs {climbs}, piles formed {piles}, runners that got inside the line {inside}");
            return (climbs, piles, inside);
        }

        [Fact]
        public void Runners_pile_up_and_the_next_ones_climb_over()
        {
            var before = Night(World.RulesPile - 1, 4);
            Assert.Equal(0, before.climbs);
            var now = Night(World.RulesPileRows - 1, 4);   // 19 Nov night: rules 61 replaced this pile with rows (PileRowsTests)
            Assert.True(now.climbs >= 3, $"{now.climbs} climbed");
            Assert.True(now.piles >= 1);
            Assert.True(now.inside >= 3, $"{now.inside} inside");
        }

        [Fact]
        public void A_wall_needing_a_bigger_pile_than_there_are_runners_holds()
        {
            var now = Night(World.RulesPileRows - 1, 20);
            Assert.Equal(0, now.climbs);
        }
    }
}
