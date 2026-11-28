#nullable enable
using System;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 27 Nov, rules 144 (FTT-325, his 26 Nov words on the shield giant: "they must not walk right next to each other but spread to cover the
    /// most ground"): a kind whose row writes "keepApartTiles" keeps that far from the others of its kind on their way in. One behind another
    /// of its kind closer than that waits, so their domes overlap little; it goes again once the one ahead attacks.
    /// </summary>
    public class GiantSpreadTests
    {
        readonly ITestOutputHelper output;
        public GiantSpreadTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;
        const float Apart = 12f;   // the row word below, in tiles of one metre: 1.5 times the 8 tile dome

        /// <summary>Two shield giants come out side by side 70 m north of the fire; nothing is built. Returns their closest distance once they
        /// had first been Apart from each other (while both walk), the distance they first reached, and how far the front one got.</summary>
        (float closestAfter, float most, float walked) Two(int rules)
        {
            var c = G.Content();
            var giant = (JObject)c.Enemies["shield_husk"];
            giant["keepApartTiles"] = Apart;
            giant["hp"] = 100000;
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.CrowdSpacingScale = 1f; so.Rules = rules; so.StartLevel = 5; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            var w = sim.World;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int kind = sim.Content.Tables.FindEnemy("shield_husk");
            var h = sim.State.Hearthfire.Pos;
            int a = w.SpawnEnemy(kind, h + new Vec2(-1.5f, 70f), -1), b = w.SpawnEnemy(kind, h + new Vec2(1.5f, 70f), -1);
            Vec2 Pos(int id) { Assert.True(w.Enemies.TryResolve(id, out int s)); return new Vec2(w.Enemies.x[s], w.Enemies.y[s]); }
            bool Walks(int id) => w.Enemies.TryResolve(id, out int s) && w.Enemies.state[s] != (byte)EnemyState.Attacking;
            float closest = float.MaxValue, most = 0f;
            bool spread = false;
            for (int t = 0; t < 30 * Ticks; t++)
            {
                sim.Tick();
                if (!Walks(a) || !Walks(b)) break;
                float d = Vec2.Dist(Pos(a), Pos(b));
                most = Math.Max(most, d);
                if (d >= Apart * 0.95f) spread = true;
                if (spread) closest = Math.Min(closest, d);
            }
            float walked = 70f - Math.Min(Vec2.Dist(Pos(a), h), Vec2.Dist(Pos(b), h));
            output.WriteLine($"rules {rules}: farthest apart {most:0.0} m, closest after spreading {(spread ? closest.ToString("0.0") : "never spread")} m, the front one walked {walked:0.0} m");
            return (spread ? closest : 0f, most, walked);
        }

        [Fact]
        public void Two_giants_of_one_wave_walk_at_least_their_keep_apart_distance_from_each_other()
        {
            var before = Two(143);
            Assert.True(before.most < Apart * 0.9f, $"before rules 144 they walked side by side (only their bodies shoved them apart): {before.most:0.0} m apart at most");
            var now = Two(World.RulesNow);
            Assert.True(now.most >= Apart * 0.95f, $"they spread: {now.most:0.0} m apart at most");
            Assert.True(now.closestAfter >= Apart * 0.9f, $"and never closed in again: {now.closestAfter:0.0} m");
            Assert.True(now.walked > 20f, "the front one walked on");
        }
    }
}
