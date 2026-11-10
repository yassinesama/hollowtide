using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, "Enemy archers, the shield husk and the small ones, 10 Nov 2026".
    public class EnemySkillTests
    {
        static Hollowtide.Game.Sim Sim(System.Action<ContentSet> change = null)
        {
            var c = G.Content();
            change?.Invoke(c);
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 2);
            return sim;
        }

        static int Enemy(Hollowtide.Game.Sim sim, string kind, Vec2 at) => sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), at, -1);

        static void Still(ContentSet c, string kind) { c.Enemies[kind]["speed"] = 0.01; }

        [Fact]
        public void The_bone_archer_hits_a_building_only_with_its_fire_arrow_every_five_seconds()
        {
            var sim = Sim(c => Still(c, "bone_archer"));
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("bone_archer")];
            Assert.Equal(5f, k.FireArrowEverySeconds, 3);
            Assert.True(k.FireArrowDamage > k.Damage, "the fire arrow is the hard hit");
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(t.Id, out int ts);
            sim.World.Buildings.items[ts].Protected = true;
            Enemy(sim, "bone_archer", new Vec2(10, 9));
            var fired = new List<int>();
            var hits = new List<float>();
            for (int tick = 0; tick < 20 * 12; tick++)
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Type == CoreEvents.FireArrow) { fired.Add(sim.TickCount); Assert.Equal(t.Id, e.Other); }
                    if (e.Type == CoreEvents.Hit && e.Id == t.Id) hits.Add(e.Amount);
                }
            Assert.InRange(fired.Count, 2, 3);
            for (int i = 1; i < fired.Count; i++) Assert.True(fired[i] - fired[i - 1] >= 20 * 5 - 1, "five seconds apart");
            Assert.All(hits, h => Assert.Equal(k.FireArrowDamage * sim.World.SpawnStrength, h, 2));
        }

        [Fact]
        public void Its_arrows_at_units_are_pierce_and_the_knight_takes_little_of_them()
        {
            var sim = Sim(c => Still(c, "bone_archer"));
            var t = sim.Content.Tables;
            var k = t.Enemies[t.FindEnemy("bone_archer")];
            int archer = Enemy(sim, "bone_archer", new Vec2(10, 20));
            sim.Apply(new DebugSpawnUnit("knight", new Vec2(10, 14), 1));
            var hit = G.Run(sim, 20 * 6).First(e => e.Type == CoreEvents.Hit && e.Other == archer);
            Assert.Equal((int)DamageKind.Pierce, hit.Kind);
            float knight = t.Units[t.FindUnit("knight")].DamageMultiplier[(int)DamageKind.Pierce];
            Assert.True(knight < 0.5f, $"the knight's armour takes most of an arrow ({knight})");
            Assert.Equal(k.Damage * knight, hit.Amount, 3);
        }

        [Fact]
        public void Fire_burns_the_shield_husks_shield_away_for_good()
        {
            var sim = Sim(c => { Still(c, "shield_husk"); c.Enemies["shield_husk"]["damage"] = 0; });
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("shield_husk")];
            Assert.True(k.ShieldBurns);
            int husk = Enemy(sim, "shield_husk", new Vec2(10, 10));
            sim.World.Enemies.TryResolve(husk, out int hs);
            Assert.False(sim.World.Enemies.ShieldGone[hs]);
            sim.Apply(new DebugSpawnUnit("pyromancer", new Vec2(10, 7), 1));
            var ev = G.Run(sim, 20 * 4);
            Assert.Single(ev, e => e.Type == CoreEvents.ShieldBurnt && e.Id == husk);
            Assert.True(sim.World.Enemies.ShieldGone[hs]);
        }

        [Fact]
        public void A_melee_blow_lands_only_when_its_windup_ends()
        {
            var sim = Sim(c => Still(c, "runner"));
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("runner")];
            Assert.True(k.WindupSeconds > 0, "content gives the runner a wind-up");
            int runner = Enemy(sim, "runner", new Vec2(10, 10));
            sim.Apply(new DebugSpawnUnit("knight", new Vec2(10.6f, 10), 1));
            int windup = -1, hit = -1;
            for (int tick = 0; tick < 20 * 4 && hit < 0; tick++)
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Type == CoreEvents.AttackWindup && e.Id == runner && windup < 0) windup = sim.TickCount;
                    if (e.Type == CoreEvents.Hit && e.Other == runner && hit < 0) hit = sim.TickCount;
                }
            Assert.True(windup >= 0 && hit > windup, $"wind-up at {windup}, blow at {hit}");
            Assert.True(hit - windup >= (int)(k.WindupSeconds * 20) - 1, "the blow waits for the wind-up");
        }
    
        static Hollowtide.Game.Sim Necro(out int necro, Vec2 at)
        {
            var sim = Sim(c => { Still(c, "necromancer"); c.Enemies["necromancer"]["damage"] = 0; });
            necro = Enemy(sim, "necromancer", at);
            return sim;
        }

        static void KillAt(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            int id = Enemy(sim, kind, at);
            sim.World.Enemies.TryResolve(id, out int s);
            sim.World.Enemies.hp[s] = 0;
        }

        [Fact]
        public void The_necromancer_raises_every_body_in_its_circle_every_fifteen_seconds_and_only_those()
        {
            var at = new Vec2(10, 30);
            var sim = Necro(out int necro, at);
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("necromancer")];
            Assert.Equal(15f, k.RaiseEverySeconds, 3);
            KillAt(sim, "runner", at + new Vec2(2, 0));
            KillAt(sim, "runner", at + new Vec2(0, 3));
            KillAt(sim, "runner", at + new Vec2(k.RaiseRadius + 4, 0));                        // outside the circle
            G.Run(sim, 1);
            Assert.Equal(3, sim.World.Corpses.Count);
            var ev = G.Run(sim, 20 * 16);
            var call = ev.Where(e => e.Type == CoreEvents.BossSpecial && e.Id == necro).ToList();
            Assert.Single(call);
            Assert.Equal(2, call[0].Other);
            var risen = ev.Where(e => e.Type == CoreEvents.EnemySpawned && e.Other == necro).ToList();
            Assert.Equal(2, risen.Count);
            Assert.All(risen, e => Assert.Equal(1f, e.Amount));
            Assert.Single(sim.World.Corpses);                                                    // the far one is still lying there
            var r = risen[0].Id;
            Assert.True(sim.World.Enemies.TryResolve(r, out int rs));
            Assert.Equal(sim.World.Enemies.MaxHp[rs], sim.World.Enemies.Hp[rs]);
        }

        [Fact]
        public void A_raised_body_is_not_raised_twice_and_nothing_rises_once_the_necromancer_is_dead()
        {
            var at = new Vec2(10, 30);
            var sim = Necro(out int necro, at);
            KillAt(sim, "runner", at + new Vec2(2, 0));
            var ev = G.Run(sim, 20 * 16);
            int risen = ev.Single(e => e.Type == CoreEvents.EnemySpawned && e.Other == necro).Id;
            sim.World.Enemies.TryResolve(risen, out int rs);
            sim.World.Enemies.hp[rs] = 0;                                                         // killed again: it leaves no body
            G.Run(sim, 1);
            Assert.DoesNotContain(sim.World.Corpses, c => Vec2.Dist(c.Pos, at) < 4f);
            Assert.DoesNotContain(G.Run(sim, 20 * 16), e => e.Type == CoreEvents.EnemySpawned && e.Other == necro);
            KillAt(sim, "runner", at + new Vec2(1, 1));
            sim.World.Enemies.TryResolve(necro, out int ns);
            sim.World.Enemies.hp[ns] = 0;
            G.Run(sim, 1);
            Assert.Single(sim.World.Corpses, c => Vec2.Dist(c.Pos, at + new Vec2(1, 1)) < 0.5f);                // the night's wave dies elsewhere
            Assert.DoesNotContain(G.Run(sim, 20 * 16), e => e.Type == CoreEvents.BossSpecial || (e.Type == CoreEvents.EnemySpawned && e.Amount == 1f));
            Assert.Single(sim.World.Corpses, c => Vec2.Dist(c.Pos, at + new Vec2(1, 1)) < 0.5f);
        }

        [Fact]
        public void An_empty_tower_with_an_enemy_in_range_says_dry_once_every_three_seconds_and_shows_its_ammo_fraction()
        {
            var sim = Sim(c => Still(c, "runner"));
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(t.Id, out int ts);
            Assert.Equal(0f, sim.State.AmmoFraction(sim.World.Buildings.Items[ts]));
            Assert.DoesNotContain(G.Run(sim, 20 * 2), e => e.Type == CoreEvents.TowerDry);          // empty, nothing in range: quiet
            Enemy(sim, "runner", new Vec2(10, 8));
            var dry = G.Run(sim, 20 * 7).Where(e => e.Type == CoreEvents.TowerDry && e.Id == t.Id).ToList();
            Assert.InRange(dry.Count, 2, 3);
            sim.World.FillTower(t.Id, 1f);
            Assert.Equal(1f, sim.State.AmmoFraction(sim.World.Buildings.Items[ts]), 2);
        }
}
}
