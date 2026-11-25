#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 25 Nov (his words, last entry of docs/DESIGN.md; BRIEF-upgrades 5): armour never brings a hit to 0. A physical hit that armour brings
    /// under limits.json "armorLeavesAtLeast" does that much, never more than it did before armour; a hit that is 0 before armour (immune)
    /// stays 0; a big hit loses its armour as before. The test gives the runner armour 3 and the floor 1.
    /// </summary>
    public class ArmorFloorTests
    {
        readonly ITestOutputHelper output;
        public ArmorFloorTests(ITestOutputHelper o) { output = o; }

        float Hit(float damage, float vs = 1f, int rules = World.RulesNow)
        {
            var c = G.Content();
            ((JObject)c.Enemies["runner"]!)["armor"] = 3;
            c.Limits["armorLeavesAtLeast"] = 1;
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c), 1, new SimOptions { StartLevel = 5, Rules = rules });
            var t = sim.Content.Tables;
            int ek = t.FindEnemy("runner");
            var k = t.Enemies[ek];
            var shot = new ShotKind { DamageKind = DamageKind.Physical, Projectile = -1 };
            if (vs != 1f) { shot.Vs = new float[t.EnemyClasses.Count]; for (int i = 0; i < shot.Vs.Length; i++) shot.Vs[i] = 1f; shot.Vs[k.Class] = vs; }
            int id = sim.World.SpawnEnemy(ek, sim.State.Hearthfire.Pos + new Vec2(0, 40), -1);
            Assert.True(sim.World.Enemies.TryResolve(id, out int s));
            sim.World.Enemies.hp[s] = sim.World.Enemies.maxHp[s] = 1e6f;
            float dealt = sim.World.DamageEnemy(s, damage, shot, new EventBuffer(64));
            output.WriteLine($"a hit of {damage} (vs {vs}) on armour 3 does {dealt}");
            return dealt;
        }

        [Fact]
        public void Armour_leaves_a_small_hit_at_one()
        {
            Assert.Equal(1f, Hit(2f), 3);      // 2 - 3 would be 0
            Assert.Equal(1f, Hit(3f), 3);
            Assert.Equal(0f, Hit(2f, rules: World.RulesArmorFloor - 1), 3);   // before rules 120 armour took it to 0
        }

        [Fact]
        public void Never_more_than_before_armour_and_immune_stays_0()
        {
            Assert.Equal(0.5f, Hit(0.5f), 3);
            Assert.Equal(0f, Hit(5f, vs: 0f), 3);
        }

        [Fact]
        public void A_big_hit_loses_its_armour_as_before()
        {
            Assert.Equal(7f, Hit(10f), 3);
        }
    }
}
