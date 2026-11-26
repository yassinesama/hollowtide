#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, FTT-177 (fight's wall facts, FTT-120): World.WallBlow(enemy kind, wall kind) is what one blow or arrow of that enemy takes off
    /// that wall tonight, read from the same code the fight hits with (WallHit), so the bot needs no copy of the formula. Proved on a real
    /// fight: the first wall life lost equals it, for a runner on a palisade and an archer's arrow on a plank wall (the arrow share). An
    /// archer's fire arrow is another attack and not in it (switched off here).
    /// </summary>
    public class WallBlowTests
    {
        readonly ITestOutputHelper output;
        public WallBlowTests(ITestOutputHelper o) { output = o; }

        /// <summary>A ring of this wall 18 m round the fire, the enemy coming from the north at night; (the first wall life it takes, WallBlow).</summary>
        (float lost, float blow) FirstBlow(string enemy, string wall)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, CrowdSpacingScale = 1f, StartLevel = 5 };
            var c = G.Content();
            ((Newtonsoft.Json.Linq.JObject)c.Enemies[enemy]!)["fireArrowEverySeconds"] = 0;   // its fire arrow is another attack (FireArrowDamage), not a blow: off, so the plain arrow is measured
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            var h = sim.State.Hearthfire.Pos;
            var w = sim.World;
            float r = 18f;
            var ps = new[] { h + new Vec2(-r, r), h + new Vec2(r, r), h + new Vec2(r, -r), h + new Vec2(-r, -r), h + new Vec2(-r, r) };
            for (int i = 0; i + 1 < ps.Length; i++) { var lay = sim.Apply(new PlaceWall(ps[i], ps[i + 1], wall)); Assert.True(lay.Ok, lay.ToString()); }
            G.Run(sim, SimTime.TicksPerSecond * 30);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var t = w.Tables;
            int kind = t.FindEnemy(enemy), wallKind = -1;
            for (int i = 0; i < t.Walls.Count; i++) if (t.Walls[i].Name == wall) wallKind = i;
            Assert.True(kind >= 0 && wallKind >= 0);
            int id = w.SpawnEnemy(kind, h + new Vec2(0, 40), -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f;
            float blow = w.WallBlow(t.Enemies[kind], wallKind);
            var before = new float[w.Walls.High];
            for (int i = 0; i < w.Walls.High; i++) before[i] = w.Walls.IsAlive(i) ? w.Walls.items[i].Hp : 0f;
            for (int tick = 0; tick < SimTime.TicksPerSecond * 90; tick++)
            {
                sim.Tick();
                for (int i = 0; i < before.Length; i++)
                {
                    if (!w.Walls.IsAlive(i) || w.Walls.items[i].Hp >= before[i]) continue;
                    float lost = before[i] - w.Walls.items[i].Hp;   // the one piece it hit, measured alone (a sum of every piece's life rounds away the last digits)
                    output.WriteLine($"{enemy} on {wall}: first blow {lost}, WallBlow {blow}");
                    return (lost, blow);
                }
            }
            Assert.Fail($"{enemy} never hit the {wall}");
            return default;
        }

        [Theory]
        [InlineData("runner", "palisade")]
        [InlineData("bone_archer", "plank")]
        public void WallBlow_is_the_life_one_real_blow_takes(string enemy, string wall)
        {
            var (lost, blow) = FirstBlow(enemy, wall);
            Assert.True(blow > 0, $"WallBlow {blow}");
            Assert.Equal(blow, lost, 3);
        }
    }
}
