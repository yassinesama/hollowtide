using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, rules 58 (his counter matrix, content the one source for every strong and weak line): a hit's damage is the shot's damage times
    /// its "vs" multiplier for the target's "class", from content; resist and weakTo no longer count.
    /// </summary>
    public class DamageByClassTests
    {
        readonly ITestOutputHelper output;
        public DamageByClassTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void Every_hit_reads_its_class_multiplier_from_content()
        {
            var sim = G.New(o: new SimOptions { StartLevel = 5 });
            var t = sim.Content.Tables;
            Assert.NotEmpty(t.EnemyClasses);
            int arrowTower = t.FindBuilding("arrow_tower");
            var shot = t.Buildings[arrowTower].FeedByItem.First(f => f != null && f.Vs != null);
            foreach (var name in new[] { "runner", "husk", "bat", "shield_husk" })
            {
                int ek = t.FindEnemy(name);
                if (ek < 0) continue;
                var k = t.Enemies[ek];
                Assert.True(k.Class >= 0, $"{name} has a class");
                foreach (int rules in new[] { World.RulesVs - 1, World.RulesNow })
                {
                    sim.World.Rules = rules;
                    int id = sim.World.SpawnEnemy(ek, sim.State.Hearthfire.Pos + new Vec2(0, 40), -1);
                    Assert.True(sim.World.Enemies.TryResolve(id, out int s));
                    sim.World.Enemies.hp[s] = sim.World.Enemies.maxHp[s] = 1e6f;
                    float dealt = sim.World.DamageEnemy(s, 100f, shot, new EventBuffer(64));
                    float want = rules >= World.RulesVs ? 100f * shot.Vs[k.Class] : 100f * k.DamageMultiplier[(int)shot.DamageKind];
                    if (shot.DamageKind == DamageKind.Physical && !shot.ArmorPierce) want = System.Math.Max(0f, want - k.Armor);
                    output.WriteLine($"rules {rules}: an arrow tower hit of 100 on a {name} ({t.EnemyClasses[k.Class]}) does {dealt:0.0}");
                    if (k.ShieldArcDegrees <= 0) Assert.Equal(want, dealt, 2);
                    sim.World.Enemies.hp[s] = 0;
                }
            }
            sim.World.Rules = World.RulesNow;
            int runner = t.FindEnemy("runner"), husk = t.FindEnemy("husk");
            Assert.True(shot.Vs[t.Enemies[runner].Class] > shot.Vs[t.Enemies[husk].Class], "content: arrows strong on swarms, weak on armour");
        }
    }
}
