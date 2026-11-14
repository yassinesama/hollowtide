using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using TargetRule = Hollowtide.Game.TargetRule;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, "Units you can command, 10 Nov 2026": the hero moves with his units, attack this one, attack-move.
    public class UnitOrderTests
    {
        static Hollowtide.Game.Sim Sim()
        {
            var c = G.Content();
            c.Enemies["test_post"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 400, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true}");
            c.Enemies["test_bird"] = JObject.Parse("{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 400, \"speed\": 1, \"size\": 0.8, \"damage\": 0, \"stationary\": true, \"flies\": true}");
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

        [Fact]
        public void Move_units_takes_the_hero_with_the_group()
        {
            var sim = Sim();
            int hero = sim.heroUnitId;
            var h0 = At(sim, hero);
            int knight = Unit(sim, "knight", h0 + new Vec2(2, 0));
            var to = h0 + new Vec2(10, 6);
            var r = sim.Apply(new MoveUnits(new List<int> { hero, knight }, to));
            Assert.True(r.Ok, r.ToString());
            Assert.All(r.PerUnit, a => Assert.Null(a.Reason));
            G.Run(sim, 20 * 8);
            Assert.True(Vec2.Dist(At(sim, hero), to) < 2f, $"hero at {At(sim, hero)}");
            Assert.True(Vec2.Dist(At(sim, knight), to) < 2f, $"knight at {At(sim, knight)}");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Attack_target_with_the_hero_alone_sends_him_after_it_bow_or_sword_until_it_dies(bool sword)
        {
            // 13 Nov evening: ui sends AttackTarget with the hero's id on a right click on an enemy with nothing selected.
            var sim = Sim();
            int hero = sim.heroUnitId;
            if (sword) Assert.True(sim.Apply(new HeroToggleWeapon()).Ok);
            G.Run(sim, 2);
            var h0 = At(sim, hero);
            int post = Enemy(sim, "test_post", h0 + new Vec2(14, 0));                 // out of bow range: he must walk to it
            Assert.True(sim.Apply(new AttackTarget(new List<int> { hero }, post)).Ok);
            int hits = 0;
            for (int t = 0; t < 20 * 90 && sim.World.Enemies.TryResolve(post, out _); t++)
                foreach (var e in sim.Tick()) if (e.Type == CoreEvents.Hit && e.Id == post) hits++;
            Assert.True(hits > 0, "the hero hit it");
            Assert.False(sim.World.Enemies.TryResolve(post, out _), $"the post should be dead ({(sword ? "sword" : "bow")}); the hero is at {At(sim, hero)}");
        }

        [Fact]
        public void Attack_target_sends_hero_and_knight_at_that_enemy_until_it_dies_then_they_stand()
        {
            var sim = Sim();
            int hero = sim.heroUnitId;
            var h0 = At(sim, hero);
            int knight = Unit(sim, "knight", h0 + new Vec2(2, 0));
            int post = Enemy(sim, "test_post", h0 + new Vec2(12, 0));
            int other = Enemy(sim, "test_post", h0 + new Vec2(-3, 3));            // nearer, not ordered
            var r = sim.Apply(new AttackTarget(new List<int> { hero, knight }, post));
            Assert.True(r.Ok, r.ToString());
            var hits = new List<SimEvent>();
            for (int t = 0; t < 20 * 60 && sim.World.Enemies.TryResolve(post, out _); t++) hits.AddRange(sim.Tick().ToArray().Where(e => e.Type == CoreEvents.Hit && e.Id == post));
            Assert.NotEmpty(hits);
            Assert.False(sim.World.Enemies.TryResolve(post, out _), "the ordered enemy is dead");
            G.Run(sim, 1);
            Assert.True(sim.World.Units.TryResolve(knight, out int ks));
            Assert.Equal(0, sim.World.Units.Focus[ks]);
            var stood = At(sim, knight);
            G.Run(sim, 20 * 3);
            Assert.True(Vec2.Dist(stood, At(sim, knight)) < 0.5f, "after the kill it stands where it was");
            Assert.True(Vec2.Dist(At(sim, knight), h0 + new Vec2(12, 0)) < 3f, "the knight went to it");
            Assert.True(sim.World.Enemies.TryResolve(other, out _));
        }

        [Fact]
        public void A_tower_told_to_attack_shoots_that_enemy_while_in_range_over_its_rule()
        {
            var sim = Sim();
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.FillTower(t.Id, 1f);
            Assert.True(sim.Apply(new SetTargetRule(t.Id, TargetRule.Nearest)).Ok);
            int near = Enemy(sim, "test_post", new Vec2(10, 6));
            int far = Enemy(sim, "test_post", new Vec2(14, 10));
            var r = sim.Apply(new AttackTarget(new List<int> { t.Id }, far));
            Assert.True(r.Ok, r.ToString());
            var shot = G.Run(sim, 20 * 3).First(x => x.Type == CoreEvents.ShotFired && x.Id == t.Id);
            Assert.Equal(far, shot.Other);
            Assert.NotEqual(near, shot.Other);
        }

        [Fact]
        public void A_knight_cannot_be_told_to_attack_a_flyer_and_a_dead_or_missing_enemy_is_no_target()
        {
            var sim = Sim();
            var h0 = At(sim, sim.heroUnitId);
            int knight = Unit(sim, "knight", h0 + new Vec2(2, 0));
            int bird = Enemy(sim, "test_bird", h0 + new Vec2(6, 0));
            var r = sim.Apply(new AttackTarget(new List<int> { knight }, bird));
            Assert.False(r.Ok);
            Assert.Equal(Hollowtide.Game.Sim.CannotHitAir, r.PerUnit[0].Reason);
            Assert.Equal(Reasons.NoTarget, sim.Apply(new AttackTarget(new List<int> { knight }, 12345)).Reason);
        }

        [Fact]
        public void Attack_move_fights_what_it_meets_on_the_way_then_walks_on_to_the_point()
        {
            var sim = Sim();
            var h0 = At(sim, sim.heroUnitId);
            int archer = Unit(sim, "archer", h0 + new Vec2(2, 0));
            var to = h0 + new Vec2(2, 24);
            int post = Enemy(sim, "test_post", h0 + new Vec2(9, 12));                 // 7 m off the line, beyond its 8 m range only near the line's ends
            sim.World.Enemies.TryResolve(post, out int ps);
            sim.World.Enemies.hp[ps] = 40;
            var r = sim.Apply(new AttackMove(new List<int> { archer, sim.heroUnitId }, to));
            Assert.True(r.Ok, r.ToString());
            Assert.All(r.PerUnit, a => Assert.Null(a.Reason));
            bool hit = false;
            for (int t = 0; t < 20 * 40; t++) foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.Hit && e.Id == post) hit = true;
            Assert.True(hit, "it shot the enemy beside its way");
            Assert.False(sim.World.Enemies.TryResolve(post, out _));
            Assert.True(Vec2.Dist(At(sim, archer), to) < 2f, $"and walked on to the point: {At(sim, archer)}");
            Assert.True(sim.World.Units.TryResolve(archer, out int a));
            Assert.False(sim.World.Units.AttackMoving[a]);
        }

        [Fact]
        public void A_plain_move_after_an_attack_order_drops_it()
        {
            var sim = Sim();
            var h0 = At(sim, sim.heroUnitId);
            int knight = Unit(sim, "knight", h0 + new Vec2(2, 0));
            int post = Enemy(sim, "test_post", h0 + new Vec2(12, 0));
            Assert.True(sim.Apply(new AttackTarget(new List<int> { knight, sim.heroUnitId }, post)).Ok);
            G.Run(sim, 20);
            Assert.True(sim.Apply(new MoveUnits(new List<int> { knight }, h0 + new Vec2(0, 6))).Ok);
            Assert.True(sim.Apply(new HeroMove(h0 + new Vec2(-2, 6))).Ok);
            sim.World.Units.TryResolve(knight, out int ks);
            sim.World.Units.TryResolve(sim.heroUnitId, out int hs);
            Assert.Equal(0, sim.World.Units.Focus[ks]);
            Assert.Equal(0, sim.World.Units.Focus[hs]);
        }
    }
}
