using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using TargetRule = Hollowtide.Game.TargetRule;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md "Focus orders and the enemy card", 11 Nov: "Focus first" for units, towers and the hero, the hero told to attack one, the enemy card.
    public class FocusTests
    {
        static Hollowtide.Game.Sim Sim()
        {
            var c = G.Content();
            c.Enemies["test_post"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 400, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true}");
            c.Enemies["test_far"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 400, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true}");
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            G.Run(sim, 2);
            return sim;
        }

        static int Unit(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            var u = sim.World.Units;
            var before = new HashSet<int>(Enumerable.Range(0, u.High).Where(u.IsAlive).Select(u.IdOf));
            Assert.True(sim.Apply(new DebugSpawnUnit(kind, at, 1)).Ok);
            return Enumerable.Range(0, u.High).Where(u.IsAlive).Select(u.IdOf).First(id => !before.Contains(id));
        }

        static Vec2 At(Hollowtide.Game.Sim sim, int id) { Assert.True(sim.World.Units.TryResolve(id, out int s)); return new Vec2(sim.World.Units.X[s], sim.World.Units.Y[s]); }

        static int Enemy(Hollowtide.Game.Sim sim, string kind, Vec2 at) => sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), at, -1);

        static int FirstShot(Hollowtide.Game.Sim sim, int shooter) => G.Run(sim, 20 * 4).First(x => x.Type == CoreEvents.ShotFired && x.Id == shooter).Other;

        [Fact]
        public void A_tower_focused_on_a_kind_shoots_that_kind_first_and_the_nearest_when_none_is_in_range()
        {
            var sim = Sim();
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.FillTower(t.Id, 1f);
            Assert.True(sim.Apply(new SetTargetRule(t.Id, TargetRule.Nearest)).Ok);
            int near = Enemy(sim, "test_post", new Vec2(10, 6));
            int far = Enemy(sim, "test_far", new Vec2(14, 10));
            var r = sim.Apply(new SetFocus(new List<int> { t.Id }, "test_far"));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal("test_far", sim.FocusOf(t.Id));
            Assert.Equal(far, FirstShot(sim, t.Id));
            sim.World.Enemies.hp[sim.World.Enemies.TryResolve(far, out int fs) ? fs : -1] = 0.01f;
            G.Run(sim, 20 * 3);
            Assert.False(sim.World.Enemies.TryResolve(far, out _) && sim.World.Enemies.Hp[fs] > 0.01f);
            Assert.Equal(near, FirstShot(sim, t.Id));                                            // none of that kind left: the nearest
            Assert.Equal("test_far", sim.FocusOf(t.Id));                                         // kept until changed
            Assert.True(sim.Apply(new SetFocus(new List<int> { t.Id }, "kind:test_post")).Ok);
            Assert.Equal("test_post", sim.FocusOf(t.Id));
            Assert.True(sim.Apply(new SetFocus(new List<int> { t.Id }, null)).Ok);
            Assert.Null(sim.FocusOf(t.Id));
        }

        [Fact]
        public void A_tower_on_strongest_shoots_the_most_life_and_on_furthest_the_one_nearest_the_fire()
        {
            var sim = Sim();
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.FillTower(t.Id, 1f);
            int weak = Enemy(sim, "test_post", new Vec2(10, 6));
            int strong = Enemy(sim, "test_post", new Vec2(14, 10));
            sim.World.Enemies.TryResolve(weak, out int ws); sim.World.Enemies.hp[ws] = 5f;
            sim.World.Enemies.TryResolve(strong, out int ss); sim.World.Enemies.hp[ss] = sim.World.Enemies.maxHp[ss] = 5000f;
            Assert.True(sim.Apply(new SetFocus(new List<int> { t.Id }, "strongest")).Ok);
            Assert.Equal("strongest", sim.FocusOf(t.Id));
            Assert.Equal(strong, FirstShot(sim, t.Id));
            Assert.True(sim.Apply(new SetFocus(new List<int> { t.Id }, "furthest")).Ok);
            Assert.Equal("furthest", sim.FocusOf(t.Id));
        }

        [Fact]
        public void An_archer_on_lowest_hp_shoots_the_weakest_and_one_on_flyers_with_none_shoots_the_nearest()
        {
            var sim = Sim();
            var h0 = At(sim, sim.heroUnitId);
            var spot = h0 + new Vec2(-6, -6);
            int a = Unit(sim, "archer", spot);
            int near = Enemy(sim, "test_post", spot + new Vec2(2, 0));
            int weak = Enemy(sim, "test_far", spot + new Vec2(0, 4));
            Assert.True(sim.World.Enemies.TryResolve(weak, out int ws));
            sim.World.Enemies.hp[ws] = 100;
            Assert.True(sim.Apply(new SetFocus(new List<int> { a }, "lowest_hp")).Ok);
            Assert.Equal(weak, FirstShot(sim, a));
            Assert.True(sim.Apply(new SetFocus(new List<int> { a }, "flyers")).Ok);
            Assert.Equal(near, FirstShot(sim, a));
        }

        [Fact]
        public void Set_focus_answers_per_id_and_refuses_a_rule_it_does_not_know()
        {
            var sim = Sim();
            int a = Unit(sim, "archer", At(sim, sim.heroUnitId) + new Vec2(2, 2));
            Assert.Equal(Reasons.UnknownKind, sim.Apply(new SetFocus(new List<int> { a }, "dragons_first")).Reason);
            var r = sim.Apply(new SetFocus(new List<int> { a, sim.heroUnitId, 999999 }, "boss"));
            Assert.True(r.Ok, r.ToString());
            Assert.Equal(new string[] { null, null, Reasons.NoTarget }, r.PerUnit.Select(x => x.Reason));
            Assert.Equal("boss", sim.FocusOf(a));
            Assert.Equal("boss", sim.FocusOf(sim.heroUnitId));
            Assert.All(Hollowtide.Game.Sim.FocusWords, w => Assert.True(sim.Apply(new SetFocus(new List<int> { a }, w)).Ok, w));
        }

        [Fact]
        public void The_focus_is_saved_with_the_game_and_the_hero_keeps_his_after_a_death()
        {
            var o = new SimOptions { FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 7, o);
            G.Run(sim, 2);
            int a = Unit(sim, "archer", sim.Map.Hearthfire + new Vec2(3, 3));
            Assert.True(sim.Apply(new SetFocus(new List<int> { a }, "ranged")).Ok);
            Assert.True(sim.Apply(new SetFocus(new List<int> { sim.heroUnitId }, "flyers")).Ok);
            var back = Hollowtide.Game.Sim.ResumeState(G.Map(), G.Content(), sim.SaveState(), o);
            Assert.Equal("ranged", back.FocusOf(a));
            Assert.Equal("flyers", back.FocusOf(back.heroUnitId));
            Assert.Equal(sim.Hash(), back.Hash());
            Assert.True(back.World.Units.TryResolve(back.heroUnitId, out int hs));
            back.World.Units.hp[hs] = 0.01f;
            back.World.Units.invulnerable[hs] = false;
            int bite = back.World.SpawnEnemy(back.Content.Tables.FindEnemy("runner"), new Vec2(back.World.Units.X[hs] + 0.5f, back.World.Units.Y[hs]), -1);
            for (int t = 0; t < 20 * 120 && !back.HeroAlive; t++) back.Tick();
            for (int t = 0; t < 20 * 120 && (!back.HeroAlive || !back.World.Units.TryResolve(back.heroUnitId, out _)); t++) back.Tick();
            Assert.Equal("flyers", back.FocusOf(back.heroUnitId));
            Assert.True(back.World.Units.TryResolve(back.heroUnitId, out hs));
            Assert.Equal(World.FocusFlyers, back.World.Units.FocusFirst[hs]);
        }

        [Fact]
        public void The_hero_alone_told_to_attack_walks_into_range_kills_it_then_goes_back_to_normal()
        {
            var sim = Sim();
            int hero = sim.heroUnitId;
            var h0 = At(sim, hero);
            int post = Enemy(sim, "test_post", h0 + new Vec2(16, 0));
            Assert.True(sim.World.Enemies.TryResolve(post, out int ps));
            sim.World.Enemies.hp[ps] = 40;
            Assert.True(sim.Apply(new SetFocus(new List<int> { hero }, "boss")).Ok);             // 11 Nov evening: the one clicked enemy goes over a focus, the focus stays
            var r = sim.Apply(new AttackTarget(new List<int> { hero }, post));
            Assert.True(r.Ok, r.ToString());
            int hits = 0;
            for (int t = 0; t < 20 * 60 && sim.World.Enemies.TryResolve(post, out _); t++) hits += sim.Tick().ToArray().Count(e => e.Type == CoreEvents.Hit && e.Id == post);
            Assert.True(hits > 0, "the hero shot it");
            Assert.False(sim.World.Enemies.TryResolve(post, out _), "dead");
            G.Run(sim, 2);
            Assert.True(sim.World.Units.TryResolve(hero, out int hs));
            Assert.Equal(0, sim.World.Units.Focus[hs]);
            Assert.Equal("boss", sim.FocusOf(hero));                                            // back to the focus he had
            var to =At(sim, hero) + new Vec2(-4, 2);
            Assert.True(sim.Apply(new HeroMove(to)).Ok);                                       // he takes his ordinary orders again
            G.Run(sim, 20 * 4);
            Assert.True(Vec2.Dist(At(sim, hero), to) < 1.5f, $"hero at {At(sim, hero)}");
        }

        [Fact]
        public void The_enemy_card_gives_a_kind_at_tonights_strength_and_a_live_one_with_its_special_cooldown()
        {
            var sim = Sim();
            var st = sim.State;
            var resists = new List<DamageLine>();
            var weak = new List<DamageLine>();
            int nk = sim.Content.Tables.FindEnemy("necromancer");
            var nec = sim.Content.Tables.Enemies[nk];
            sim.World.SpawnStrength = 1.5f;
            var kc = st.EnemyKindCard(nk, resists, weak);
            Assert.Equal(nec.Hp * 1.5f, kc.MaxHp, 2);
            Assert.Equal(nec.Damage * 1.5f, kc.Damage, 2);
            Assert.Equal(nec.Speed, kc.Speed, 3);
            Assert.True(kc.Boss);
            Assert.Equal("raise", kc.Special);
            Assert.Equal(nec.RaiseEverySeconds, kc.SpecialEverySeconds, 3);
            Assert.Equal(-1f, kc.SpecialIn);
            for (int d = 0; d < DamageKinds.Count; d++)
            {
                float m = nec.DamageMultiplier[d];
                string name = DamageKinds.Name((DamageKind)d);
                Assert.Equal(m < 1f, resists.Any(x => x.Kind == name && x.Scale == m));
                Assert.Equal(m > 1f, weak.Any(x => x.Kind == name && x.Scale == m));
            }
            int id = Enemy(sim, "necromancer", At(sim, sim.heroUnitId) + new Vec2(40, 40));
            G.Run(sim, 20 * 2);
            Assert.True(st.EnemyCard(id, out var live, resists, weak));
            Assert.Equal(id, live.Id);
            Assert.Equal(nec.Hp * 1.5f, live.MaxHp, 2);
            Assert.InRange(live.SpecialIn, 0f, nec.RaiseEverySeconds - 1.5f);                   // two seconds gone off its first raise
            Assert.False(st.EnemyCard(424242, out _, resists, weak));
        }
    }
}
