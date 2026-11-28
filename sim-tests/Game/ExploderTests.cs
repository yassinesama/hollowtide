using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, rules 54 (Yassine via design, "Spice" 4: the exploder, on the ground): it runs at a wall or building, lights a fuse there (its
    /// laugh), then blows up and is gone. Killed while the fuse burns it blows up all the same; killed on its way it does nothing.
    /// </summary>
    public class ExploderTests
    {
        readonly ITestOutputHelper output;
        public ExploderTests(ITestOutputHelper o) { output = o; }

        sealed class Run { public int Fuses, Blasts; public float WallLost; public float FuseAt = -1, BlastAt = -1; }

        Run Scene(int rules, string how)
        {
            var c = G.Content();
            c.Enemies["test_exploder"] = JObject.Parse("{\"behaviour\": \"breaker\", \"ring\": 0, \"hp\": 30, \"speed\": 3, \"size\": 0.6, \"range\": 0.25, \"damage\": 5, \"attacksPerSecond\": 1, \"targets\": \"hearthfire\", \"blastRadiusTiles\": 1.5, \"blastDamage\": 100, \"blastWallDamage\": 300, \"fuseSeconds\": 1}");
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 5000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 12;
            Assert.True(G.WallAcross(sim, new Vec2(h.x - 30, y), new Vec2(h.x + 30, y), "palisade").Ok);   // rules 117: a line with open ends is walked round
            G.Run(sim, 20 * 30);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World;
            float WallHp() => Enumerable.Range(0, w.Walls.High).Where(w.Walls.IsAlive).Sum(i => w.Walls.items[i].Hp);
            float before = WallHp();
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy("test_exploder"), new Vec2(h.x, y + 10), -1);
            var r = new Run();
            for (int t = 0; t < 20 * 20; t++)
            {
                if (how == "far" && t == 20 && w.Enemies.TryResolve(id, out int fs)) w.Enemies.hp[fs] = 0;   // shot on its way
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Id != id) continue;
                    if (ev.Type == CoreEvents.FuseLit)
                    {
                        r.Fuses++; r.FuseAt = t / 20f;
                        if (how == "fuse" && w.Enemies.TryResolve(id, out int ks)) w.Enemies.hp[ks] = 0;   // shot while the fuse burns
                    }
                    if (ev.Type == CoreEvents.Exploded) { r.Blasts++; r.BlastAt = t / 20f; }
                }
            }
            r.WallLost = before - WallHp();
            Assert.False(w.Enemies.TryResolve(id, out _) && how != "plain", "gone");
            output.WriteLine($"rules {rules}, {how}: fuses {r.Fuses} at {r.FuseAt:0.00} s, blasts {r.Blasts} at {r.BlastAt:0.00} s, wall hit points lost {r.WallLost:0}");
            return r;
        }

        [Fact]
        public void At_a_wall_it_lights_its_fuse_then_blows_up_once()
        {
            var before = Scene(GameRules.RulesExploder - 1, "plain");
            Assert.Equal(0, before.Blasts);
            var now = Scene(World.RulesNow, "plain");
            Assert.Equal(1, now.Fuses);
            Assert.Equal(1, now.Blasts);
            Assert.InRange(now.BlastAt - now.FuseAt, 0.9f, 1.2f);
            Assert.True(now.WallLost >= 300f, $"{now.WallLost} lost");
        }

        [Fact]
        public void Killed_while_its_fuse_burns_it_still_blows_up()
        {
            var now = Scene(World.RulesNow, "fuse");
            Assert.Equal(1, now.Blasts);
            Assert.True(now.WallLost >= 300f);
        }

        [Fact]
        public void Killed_on_its_way_it_does_nothing()
        {
            var now = Scene(World.RulesNow, "far");
            Assert.Equal(0, now.Fuses);
            Assert.Equal(0, now.Blasts);
            Assert.Equal(0f, now.WallLost, 0);
        }
    
        /// <summary>
        /// 19 Nov (world's scene: content's exploder, "damage": 0, stood 5 m from a palisade under fire, day and night, and never lit): with the
        /// real row, an exploder sent at a wall reaches it, lights and blows within 20 s, by day and by night.
        /// </summary>
        [Theory]
        [InlineData("day")]
        [InlineData("night")]
        public void Contents_exploder_reaches_the_wall_and_blows(string phase)
        {
            // 23 Nov, rules 110: the hero now shoots the one nearest the fire first and killed an exploder on its way; the scene is the exploder's, he stays out of it
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.StartLevel = 5; so.HeroDoesNotAttack = true; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(G.Content(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Content.Tables.FindEnemy("exploder") >= 0, "content's exploder row");
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            Assert.True(sim.Apply(new DebugGive("wood", 5000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            Assert.True(G.WallAcross(sim, new Vec2(h.x - 6, h.y - 8), new Vec2(h.x + 6, h.y - 8), "palisade").Ok);   // world's scene, closed (rules 117: a line with open ends is walked round)
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase(phase)).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("exploder", new Vec2(h.x - 1, h.y - 16), 3, 1f)).Ok);
            int fuses = 0, blasts = 0;
            for (int t = 0; t < 20 * 20; t++)
                foreach (var ev in sim.Tick().ToArray()) { if (ev.Type == CoreEvents.FuseLit) fuses++; if (ev.Type == CoreEvents.Exploded) blasts++; }
            output.WriteLine($"{phase}: content's exploder x3 at a palisade: fuses {fuses}, blasts {blasts}");
            Assert.Equal(3, blasts);
        }
    }
}
