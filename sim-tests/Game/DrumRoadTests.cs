#nullable enable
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
    /// 26 Nov, rules 135 (card drummer-front, fight's trace on FTT-252): a war drum pack's front was the drummer's last heading, so when the
    /// night crowd or a cliff turned the drummer, the shields steered to a front behind them and the pack drifted away from the fire with the
    /// runners caught inside. From 135 the front is the drummer's road to the fire, and a member ahead of the shield line is only slowed,
    /// never steered off its own road.
    /// </summary>
    public class DrumRoadTests
    {
        readonly ITestOutputHelper output;
        public DrumRoadTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>The test drummer and shielder of NewMonstersTests: a drum 8 tiles round, 1.3 times faster, the shield line 2.5 tiles ahead.</summary>
        static ContentSet DrumContent()
        {
            var c = G.Content();
            var drummer = (JObject)c.Enemies["runner"]!.DeepClone();
            drummer["speed"] = 2.5;
            drummer["drum"] = new JObject { ["radiusTiles"] = 8, ["speedScale"] = 1.3, ["damageScale"] = 1.3, ["beatSeconds"] = 1, ["frontTiles"] = 2.5 };
            c.Enemies["test_drummer"] = drummer;
            var shield = (JObject)c.Enemies["runner"]!.DeepClone();
            shield["speed"] = 2;
            shield["size"] = 1.2;
            shield["shield"] = new JObject { ["arcDegrees"] = 180, ["blocks"] = new JArray("physical", "pierce"), ["frontTakes"] = 0.25, ["backTakes"] = 1 };
            c.Enemies["test_shield"] = shield;
            return c;
        }

        /// <summary>
        /// A drummer 40 m north of the fire, its four shielders already in line 2.5 m in front of it and six runners behind, walking at the fire at night on an open map; every tick
        /// the drummer is turned to face away from the fire (what the crowd's shove did to it). The pack's mean distance to the fire every 5 s.
        /// </summary>
        (List<float> means, float shieldsNearer) ShovedPack(int rules)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(DrumContent(), o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugFireImmortal(true)).Ok);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var w = sim.World; var t = sim.Content.Tables; var h = sim.State.Hearthfire.Pos;
            int drummer = w.SpawnEnemy(t.FindEnemy("test_drummer"), h + new Vec2(0, 40), -1);
            var ids = new List<int> { drummer };
            foreach (var x in new[] { -3f, -1f, 1f, 3f }) ids.Add(w.SpawnEnemy(t.FindEnemy("test_shield"), h + new Vec2(x, 37.5f), -1));   // the line formed, 2.5 m in front
            foreach (var x in new[] { -2.5f, -1.5f, -0.5f, 0.5f, 1.5f, 2.5f }) ids.Add(w.SpawnEnemy(t.FindEnemy("runner"), h + new Vec2(x, 42), -1));   // behind the drummer
            foreach (var id in ids) { Assert.True(w.Enemies.TryResolve(id, out int s)); w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f; }
            float Mean() => ids.Average(id => w.Enemies.TryResolve(id, out int s) ? Vec2.Dist(new Vec2(w.Enemies.x[s], w.Enemies.y[s]), h) : 0f);
            var means = new List<float> { Mean() };
            // where the shields stand against the drummer, along the way to the fire (above 0: nearer the fire than the drummer, in front)
            float Dist(int id) { Assert.True(w.Enemies.TryResolve(id, out int s)); return Vec2.Dist(new Vec2(w.Enemies.x[s], w.Enemies.y[s]), h); }
            float shieldsNearer = float.NaN;
            for (int tick = 1; tick <= Ticks * 15; tick++)
            {
                Assert.True(w.Enemies.TryResolve(drummer, out int d));
                var away = (new Vec2(w.Enemies.x[d], w.Enemies.y[d]) - h).Normalized;
                w.Enemies.headX[d] = away.x; w.Enemies.headY[d] = away.y;   // the shove: it faces away from the fire
                sim.Tick();
                if (tick % (Ticks * 5) == 0) means.Add(Mean());
                if (tick == Ticks * 10) shieldsNearer = Dist(drummer) - ids.Skip(1).Take(4).Average(Dist);   // still on the road, not yet at the fire
            }
            output.WriteLine($"rules {rules}: the pack's mean distance to the fire every 5 s: {string.Join(", ", means.Select(m => m.ToString("0.0")))}; after 10 s the shields {shieldsNearer:0.0} m nearer the fire than the drummer");
            return (means, shieldsNearer);
        }

        [Fact]
        public void A_turned_drummer_leads_its_pack_to_the_fire_shields_in_front()
        {
            var now = ShovedPack(World.RulesNow);
            for (int i = 1; i < now.means.Count; i++) Assert.True(now.means[i] < now.means[i - 1] - 2f, $"the pack gets nearer the fire every 5 s ({now.means[i - 1]:0.0} then {now.means[i]:0.0})");
            Assert.True(now.shieldsNearer > 1f, $"the shields lead, between the drummer and the fire ({now.shieldsNearer:0.0} m)");
            var before = ShovedPack(World.RulesDrumRoad - 1);
            Assert.True(before.means[^1] > before.means[0] + 10f, $"before rules 135 the turned drummer led its pack away from the fire ({before.means[0]:0.0} m to {before.means[^1]:0.0} m)");
        }
    }
}
