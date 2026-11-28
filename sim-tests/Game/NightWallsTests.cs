#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 24 Nov, rules 116 (his words, on the bot that won by mending its walls while they were hit: "go for 2, walls by day only"): at night no
    /// wall piece is mended and none is put back (restored, its ruin taken away, a piece laid on its edge or over a damaged piece); refused with
    /// night_walls. By day and at dusk all of it is as before; a new wall line may still be laid at night; limits.json "wallsMendAtNight" true
    /// turns it off.
    /// </summary>
    public class NightWallsTests
    {
        readonly ITestOutputHelper output;
        public NightWallsTests(ITestOutputHelper o) { output = o; }

        /// <summary>A stone line 10 m north of the fire: one piece damaged (its id), one broken to a ruin (its id), in the given phase.</summary>
        static (Hollowtide.Game.Sim sim, int damaged, int ruin, Vec2 h) Scene(string phase, int rules = World.RulesNow, bool mendAtNight = false, bool towerMends = false)
        {
            var c = G.Content();
            if (mendAtNight) c.Limits["wallsMendAtNight"] = true;
            if (towerMends) ((Newtonsoft.Json.Linq.JObject)c.Buildings["arrow_tower"])["wallRepairPerSecond"] = 50;
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var w = sim.World;
            Assert.True(sim.Apply(new PlaceWall(h + new Vec2(-4, 10), h + new Vec2(4, 10), "stone")).Ok);
            if (towerMends) Assert.True(sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 6), 2), 0)).Ok);
            G.Run(sim, 20 * 30);   // laid and risen
            var ids = Enumerable.Range(0, w.Walls.High).Where(s => w.Walls.IsAlive(s)).Select(s => w.Walls.items[s].Id).ToArray();
            Assert.True(ids.Length >= 4);
            Assert.True(w.Walls.TryResolve(ids[0], out int a)); w.Walls.items[a].Hp = w.Walls.items[a].MaxHp * 0.5f;
            Assert.True(w.Walls.TryResolve(ids[2], out int b)); w.Walls.items[b].Hp = 0f;
            G.Run(sim, 2);
            if (!towerMends) Assert.NotNull(w.RuinOf(ids[2]));   // (a mending tower may stand the broken piece up again first)
            Assert.True(sim.Apply(new DebugSetPhase(phase)).Ok);
            G.Run(sim, 1);
            return (sim, ids[0], ids[2], h);
        }

        static string? Why(Result r) => r.Ok ? null : r.Reason;

        [Fact]
        public void At_night_no_wall_is_mended_or_put_back()
        {
            var (sim, damaged, ruin, h) = Scene("night");
            var w = sim.World;
            var ruinAt = w.RuinOf(ruin)!;
            var mend = sim.Check(new RepairWall(damaged));
            var restore = sim.Check(new RestoreWall(ruin));
            var clear = sim.Check(new Remove(ruin));
            var lay = sim.Check(new PlaceWall(ruinAt.From, ruinAt.To, "stone"));
            output.WriteLine($"night: mend {Why(mend)}, restore {Why(restore)}, take the ruin away {Why(clear)}, lay on its edge {Why(lay)}");
            Assert.Equal(Reasons.NightWalls, Why(mend));
            Assert.Equal(Reasons.NightWalls, Why(restore));
            Assert.Equal(Reasons.NightWalls, Why(clear));
            Assert.False(lay.Ok);
            Assert.Contains(lay.Plan!, p => p.Reason == Reasons.NightWalls);
            // a new line elsewhere is still laid
            var fresh = sim.Check(new PlaceWall(h + new Vec2(-4, -10), h + new Vec2(4, -10), "stone"));
            Assert.True(fresh.Ok, fresh.ToString());
        }

        [Theory]
        [InlineData("day")]
        [InlineData("dusk")]
        public void By_day_and_at_dusk_walls_are_mended_and_put_back(string phase)
        {
            var (sim, damaged, ruin, _) = Scene(phase);
            Assert.True(sim.Check(new RepairWall(damaged)).Ok);
            Assert.True(sim.Check(new RestoreWall(ruin)).Ok);
            Assert.True(sim.Check(new Remove(ruin)).Ok);
        }

        [Fact]
        public void The_limits_switch_and_older_rules_mend_at_night()
        {
            var (off, d1, r1, _) = Scene("night", mendAtNight: true);
            Assert.True(off.Check(new RepairWall(d1)).Ok);
            Assert.True(off.Check(new RestoreWall(r1)).Ok);
            var (old, d2, r2, _) = Scene("night", rules: GameRules.RulesNightWalls - 1);
            Assert.True(old.Check(new RepairWall(d2)).Ok);
            Assert.True(old.Check(new RestoreWall(r2)).Ok);
        }

        [Fact]
        public void A_tower_that_mends_walls_mends_none_at_night()
        {
            foreach (var phase in new[] { "night", "day" })
            {
                var (sim, damaged, _, _) = Scene(phase, towerMends: true);
                Assert.True(sim.World.Walls.TryResolve(damaged, out int s));
                float start = sim.World.Walls.items[s].Hp;
                var h = sim.State.Hearthfire.Pos;
                int keeper = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), h + new Vec2(80, 80), -1);   // a night with no monster ends at once: one pinned far out keeps it
                for (int t = 0; t < 20 * 5; t++)
                {
                    sim.Tick();
                    if (!sim.World.Enemies.TryResolve(keeper, out int k)) continue;
                    sim.World.Enemies.x[k] = h.x + 80 + (sim.World.Tick / 20 % 2) * 3; sim.World.Enemies.y[k] = h.y + 80; sim.World.Enemies.hp[k] = sim.World.Enemies.maxHp[k];
                }
                Assert.Equal(phase == "night" ? Phase.Night : Phase.Day, sim.State.Clock.Phase);
                Assert.True(sim.World.Walls.TryResolve(damaged, out s));
                float gained = sim.World.Walls.items[s].Hp - start;
                output.WriteLine($"{phase}: the damaged piece gained {gained:0} of {sim.World.Walls.items[s].MaxHp:0} in 5 s beside a mending tower");
                if (phase == "night") Assert.Equal(0f, gained); else Assert.True(gained > 0f);
            }
        }

        [Fact]
        public void A_mend_ordered_by_day_and_refused_once_night_falls()
        {
            var (sim, damaged, _, _) = Scene("day");
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            G.Run(sim, 1);
            Assert.Equal(Reasons.NightWalls, Why(sim.Apply(new RepairWall(damaged))));
            Assert.True(sim.World.Walls.TryResolve(damaged, out int s));
            Assert.True(sim.World.Walls.items[s].Hp < sim.World.Walls.items[s].MaxHp, "still damaged");
        }
    }
}
