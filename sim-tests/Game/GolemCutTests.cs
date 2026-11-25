using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 14 Nov, his night 7 golems ("too tanky": immune to physical and pierce, so his stone and iron arrows did nothing). The option waiting for
    // his call needs no sim change: enemies.json "resist" is a damage cut per type (0.75 takes 75% off), "immune" a full stop that wins over it.
    public class GolemCutTests
    {
        static Tables Golem(System.Action<JObject> edit)
        {
            var c = G.RealContent();
            edit((JObject)c.Enemies["golem"]);
            return GameContent.Build(c).Tables;
        }

        static float M(Tables t, DamageKind k) => t.Enemies[t.FindEnemy("golem")].DamageMultiplier[(int)k];

        [Fact]
        public void The_shipping_golem_takes_just_the_arrow_tower_s_number_for_its_class()
        {
            // 19 Nov, rules 58 to 60 (content's class numbers replace resist and weakTo): the golem is armoured; an arrow did a quarter, a rock more.
            // 23 Nov, his call: "It shouldn't do a quarter, have it full" (the arrow tower's armour number, 1 on the live content), and the golem keeps
            // no penalty of its own: an arrow does to it just what the tower's row says for its class, whatever content is loaded.
            var t = Golem(_ => { });
            var golem = t.Enemies[t.FindEnemy("golem")];
            float V(string tower, string item) { var f = t.Buildings[t.FindBuilding(tower)].FeedByItem[t.Items.Find(item)]; return f.Vs != null && golem.Class >= 0 ? f.Vs[golem.Class] : 1f; }
            var row = (JObject)G.RealContent().Buildings["arrow_tower"];
            var cls = t.EnemyClasses[golem.Class];
            float rowVs = row["vs"]?[cls] != null ? (float)row["vs"][cls] : 1f;
            Assert.Equal(rowVs, V("arrow_tower", "wood"), 3);
            Assert.Equal(1f, golem.DamageMultiplier[(int)DamageKind.Physical], 3);   // no cut of its own on top
            Assert.True(V("catapult", "stone") >= 1.5f);
        }

        [Fact]
        public void A_cut_in_place_of_the_immunity_lets_a_quarter_of_an_arrow_through()
        {
            var t = Golem(g =>
            {
                g["immune"] = new JArray("fire", "frost");   // 19 Nov: its own numbers, content no longer writes resist or weakTo (rules 57 and before read them)
                g["resist"] = new JObject { ["physical"] = 0.75, ["pierce"] = 0.75 };
                g["weakTo"] = new JObject { ["rock"] = 2.0 };
            });
            Assert.Equal(0.25f, M(t, DamageKind.Physical), 3);
            Assert.Equal(0.25f, M(t, DamageKind.Pierce), 3);
            Assert.Equal(0f, M(t, DamageKind.Fire));          // an immunity given here still reads as one
            Assert.Equal(2f, M(t, DamageKind.Rock));
        }

        [Fact]
        public void A_cut_hit_says_so_and_an_immune_one_bounces()
        {
            // 14 Nov: the Hit event is followed by Resisted (Amount the share taken off) when a resistance cut it, by Bounced when it did nothing.
            int golem = -1;
            var sim = G.Rich(tweak: gc => { golem = gc.Tables.FindEnemy("golem"); gc.Tables.Enemies[golem].DamageMultiplier[(int)DamageKind.Physical] = 0.25f; gc.Tables.Enemies[golem].DamageMultiplier[(int)DamageKind.Pierce] = 0f; gc.Tables.Enemies[golem].Armor = 0; });   // 25 Nov: no armour, the test is about the resistance cut alone
            var w = sim.World;
            w.Rules = World.RulesVs - 1;   // 19 Nov: from rules 58 the class multiplier (content "vs") replaces resistances; Resisted and Bounced still follow it
            int id = w.SpawnEnemy(golem, sim.State.Hero.Pos + new Vec2(30, 30));
            Assert.True(w.Enemies.TryResolve(id, out int s));
            var ev = new EventBuffer(64);
            w.DamageEnemy(s, 20f, new ShotKind { DamageKind = DamageKind.Physical, Projectile = -1 }, ev);
            Assert.Contains(ev.Span.ToArray(), e => e.Type == CoreEvents.Resisted && e.Id == id && System.Math.Abs(e.Amount - 0.75f) < 1e-3f && e.Kind == (int)DamageKind.Physical);
            ev.Clear();
            w.DamageEnemy(s, 20f, new ShotKind { DamageKind = DamageKind.Pierce, Projectile = -1 }, ev);    // immune
            Assert.Contains(ev.Span.ToArray(), e => e.Type == CoreEvents.Bounced && e.Id == id);
            Assert.DoesNotContain(ev.Span.ToArray(), e => e.Type == CoreEvents.Resisted);
        }

        [Fact]
        public void The_hero_s_bow_aims_at_what_it_can_hurt_before_an_immune_golem()
        {
            int golemKind = -1;
            var sim = G.Rich(tweak: gc => { golemKind = gc.Tables.FindEnemy("golem"); gc.Tables.Enemies[golemKind].DamageMultiplier[(int)DamageKind.Pierce] = 0f; gc.Tables.Enemies[golemKind].DamageMultiplier[(int)DamageKind.Physical] = 0f; gc.Tables.Enemies[gc.Tables.FindEnemy("runner")].Hp = 5000; });   // immune to bow and blade, as it was; a runner his arrows cannot finish in one tick
            sim.World.Rules = World.RulesVsAll - 1;   // 19 Nov: immunity and weakness readings are rules 59 and before; from rules 60 content's class numbers decide (DamageByClassTests)
            var w = sim.World;
            int hero = -1;
            for (int u = 0; u < w.Units.High; u++) if (w.Units.IsAlive(u) && w.Units.Special[u]) hero = u;
            Assert.True(hero >= 0);
            var at = new Vec2(w.Units.X[hero], w.Units.Y[hero]);
            int golem = w.SpawnEnemy(sim.Content.Tables.FindEnemy("golem"), at + new Vec2(2, 0));     // nearer, immune to the bow (pierce)
            int runner = w.SpawnEnemy(sim.Content.Tables.FindEnemy("runner"), at + new Vec2(5, 0));
            sim.Apply(new DebugSetPhase("night"));                                                       // no sunburn
            sim.Tick();                                                                                   // the bucket grid sees them
            at = new Vec2(w.Units.X[hero], w.Units.Y[hero]);
            int t = w.FindTargetForUnit(hero, at, 9f, Hollowtide.Core.TargetRule.Nearest);
            Assert.True(t >= 0);
            Assert.True(runner == w.Enemies.IdOf(t), $"picked {sim.Content.Tables.Enemies[w.Enemies.Kind[t]].Name}; golem {golem} runner {runner} alive {w.Enemies.TryResolve(runner, out _)}; hero shot kind {w.Shot(w.Units.shot[hero]).DamageKind}");
        }
    }
}
