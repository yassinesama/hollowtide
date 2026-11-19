using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov night, rules 61 (Yassine, the pile redesign): runners stopped by a wall spread along it in rows; only where a spot is "climbRows"
    /// deep do those behind climb, through real positions (ClimbStarted, ClimbedOn, ClimbTop, ClimbLanded); a wall that "blocksClimbers"
    /// stops them on top (ClimbBlocked) and none lands beyond.
    /// </summary>
    public class PileRowsTests
    {
        readonly ITestOutputHelper output;
        public PileRowsTests(ITestOutputHelper o) { output = o; }

        sealed class Run
        {
            public int Started, Steps, Tops, Landed, Blocked, Beyond, SpotsInRow0, BadClimbs;
            public float BiggestJump;
        }

        Run Night(int rules, int runners, string wall, bool blocks = false)
        {
            var c = G.Content();
            ((JObject)c.Enemies["runner"])["pileClimbs"] = true;
            ((JObject)c.Enemies["runner"])["climbSeconds"] = 0.6;
            var walls = (JObject)c.Buildings["walls"];
            ((JObject)walls[wall])["climbRows"] = 3;
            if (blocks) ((JObject)walls[wall])["blocksClimbers"] = true;
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, Rules = rules, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 8;
            // A closed square round the fire, 16 tiles a side: they come at its north face and cannot walk round.
            var ps = new[] { new Vec2(h.x - 8, y), new Vec2(h.x + 8, y), new Vec2(h.x + 8, y - 16), new Vec2(h.x - 8, y - 16), new Vec2(h.x - 8, y) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], wall)); Assert.True(lay.Ok, lay.ToString()); }
            G.Run(sim, 20 * 40);
            var w = sim.World;
            foreach (var q in Enumerable.Range(0, w.Walls.High).Where(w.Walls.IsAlive)) { w.Walls.items[q].MaxHp = 1e7f; w.Walls.items[q].Hp = 1e7f; }   // unbreakable: only climbing gets them in
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int runner = sim.Content.Tables.FindEnemy("runner");
            var mine = new HashSet<int>();
            for (int i = 0; i < runners; i++) mine.Add(w.SpawnEnemy(runner, new Vec2(h.x - 2 + (i % 5), y + 6 + i / 5), -1));
            var r = new Run();
            var last = new Dictionary<int, Vec2>();
            var row0 = new HashSet<(int, int)>();
            float step = sim.Content.Tables.Enemies[runner].Speed * SimTime.Dt;
            for (int t = 0; t < 20 * 60; t++)
            {
                var evs = sim.Tick().ToArray();
                foreach (var ev in evs)
                {
                    if (!mine.Contains(ev.Id)) continue;
                    if (ev.Type == CoreEvents.ClimbStarted)
                    {
                        r.Started++;
                        // Only from a spot three rows deep: the three in front of it are held.
                        if (w.Enemies.TryResolve(ev.Id, out int cs) && ev.Amount < 3) r.BadClimbs++;
                    }
                    if (ev.Type == CoreEvents.ClimbedOn) r.Steps++;
                    if (ev.Type == CoreEvents.ClimbTop) r.Tops++;
                    if (ev.Type == CoreEvents.ClimbLanded) r.Landed++;
                    if (ev.Type == CoreEvents.ClimbBlocked) r.Blocked++;
                }
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s) || !mine.Contains(w.Enemies.IdOf(s))) continue;
                    var p = new Vec2(w.Enemies.x[s], w.Enemies.y[s]);
                    if (last.TryGetValue(w.Enemies.IdOf(s), out var q) && w.Climbing(w.Enemies.IdOf(s))) r.BiggestJump = System.Math.Max(r.BiggestJump, Vec2.Dist(p, q));   // while climbing
                    last[w.Enemies.IdOf(s)] = p;
                    if (w.PileRow(w.Enemies.IdOf(s)) == 0) row0.Add(((int)System.Math.Round(p.x * 2), 0));
                }
            }
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s) && mine.Contains(w.Enemies.IdOf(s)) && w.Enemies.y[s] < y - 0.5f) r.Beyond++;
            r.SpotsInRow0 = row0.Count;
            output.WriteLine($"rules {rules}, {runners} runners at a {wall}{(blocks ? " that blocks climbers" : "")}: row 0 spots used {r.SpotsInRow0}, climbs {r.Started} (from too shallow {r.BadClimbs}), steps on heads {r.Steps}, tops {r.Tops}, landed {r.Landed}, blocked {r.Blocked}, beyond the wall now {r.Beyond}, biggest move in a tick while climbing {r.BiggestJump:0.00} m (a walking step {step:0.00})");
            return r;
        }

        [Fact]
        public void Twelve_runners_spread_along_the_wall_and_none_climbs()
        {
            var now = Night(World.RulesNow, 12, "palisade");
            Assert.Equal(0, now.Started);
            Assert.True(now.SpotsInRow0 >= 6, $"{now.SpotsInRow0} spots along the wall");
        }

        [Fact]
        public void Forty_runners_climb_only_where_three_rows_stand_and_never_jump()
        {
            var now = Night(World.RulesNow, 40, "palisade");
            Assert.True(now.Started > 0 && now.Landed > 0, "some climbed over");
            Assert.Equal(0, now.BadClimbs);
            Assert.True(now.Steps >= now.Started, "each climber stepped on heads");
            Assert.True(now.BiggestJump <= 0.25f, $"a move of {now.BiggestJump} m in one tick while climbing");
        }

        [Fact]
        public void An_ironbound_wall_lets_them_climb_the_pile_but_none_over()
        {
            var now = Night(World.RulesNow, 40, "reinforced", blocks: true);
            Assert.True(now.Started > 0 && now.Blocked > 0, "they climbed and bumped");
            Assert.Equal(0, now.Landed);
            Assert.Equal(0, now.Beyond);
            Assert.True(now.BiggestJump <= 0.25f, $"a move of {now.BiggestJump} m in one tick while climbing or sliding back");
        }
    }
}
