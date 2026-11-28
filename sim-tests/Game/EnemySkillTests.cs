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
        static Hollowtide.Game.Sim Sim(System.Action<ContentSet> change = null) => Sim(World.RulesNow, change);

        static Hollowtide.Game.Sim Sim(int rules, System.Action<ContentSet> change)
        {
            var c = G.Content();
            change?.Invoke(c);
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = TestGame.Options(so => { so.StartLevel = 5; so.FireCannotGoOut = true; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 2);
            return sim;
        }

        static int Enemy(Hollowtide.Game.Sim sim, string kind, Vec2 at) => sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), at, -1);

        static void Still(ContentSet c, string kind) { c.Enemies[kind]["speed"] = 0.01; }

        /// <summary>The necromancer's clock list as the frozen content writes it (before rules 139 content called by life).</summary>
        static readonly string[] ClockCalls = { "bone_hound", "rift_ox", "rift_mother", "bone_dragon", "skull_colossus" };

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
            var sim = Sim(c => { Still(c, "shield_husk"); c.Enemies["shield_husk"]["damage"] = 0; c.Enemies["shield_husk"]["domeRadiusTiles"] = 0;   /* rules 90: its dome would keep the towers off it; the shield alone here */ });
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

        /// <summary>17 Nov (Yassine: "no enemy is fully immune, only very tanky"): the shield's front lets frontTakes of a blocked hit through.</summary>
        [Theory]
        [InlineData(0.0)]
        [InlineData(0.2)]
        public void The_shield_front_lets_its_share_through(double frontTakes)
        {
            var sim = Sim(c => { Still(c, "shield_husk"); c.Enemies["shield_husk"]["damage"] = 0; c.Enemies["shield_husk"]["domeRadiusTiles"] = 0;   /* rules 90: its dome would keep the towers off it; the shield alone here */ c.Enemies["shield_husk"]["shield"]["frontTakes"] = frontTakes; c.Enemies["shield_husk"]["shield"]["blocks"] = new Newtonsoft.Json.Linq.JArray("physical", "pierce"); c.Enemies["shield_husk"]["immune"] = new Newtonsoft.Json.Linq.JArray(); });
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.Apply(new DebugFillHoppers());
            int husk = Enemy(sim, "shield_husk", new Vec2(10, 12));
            sim.World.Enemies.TryResolve(husk, out int hs);
            float Hit()
            {
                for (int tick = 0; tick < 20 * 10; tick++)
                {
                    sim.World.Enemies.headX[hs] = 0; sim.World.Enemies.headY[hs] = -1;   // it faces the tower
                    foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.Hit && e.Id == husk && e.Other == t.Id) return e.Amount;
                }
                return -1f;
            }
            float front = Hit();
            sim.World.Enemies.shieldGone[hs] = true;
            float bare = Hit();
            Assert.True(bare > 0, $"the bare husk takes the arrow ({bare})");
            Assert.Equal((float)frontTakes * bare, front, 2);
        }

        /// <summary>17 Nov (Yassine): the shield husk's back is a weak spot, backTakes times any hit from behind while the shield stands.</summary>
        [Fact]
        public void The_shield_husks_back_takes_more()
        {
            var sim = Sim(c => { Still(c, "shield_husk"); c.Enemies["shield_husk"]["damage"] = 0; c.Enemies["shield_husk"]["domeRadiusTiles"] = 0;   /* rules 90: its dome would keep the towers off it; the shield alone here */ c.Enemies["shield_husk"]["shield"]["backTakes"] = 1.5; c.Enemies["shield_husk"]["immune"] = new Newtonsoft.Json.Linq.JArray(); });
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 22), 2), 0));
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.Apply(new DebugFillHoppers());
            int husk = Enemy(sim, "shield_husk", new Vec2(10, 12));
            sim.World.Enemies.TryResolve(husk, out int hs);
            float Hit()
            {
                for (int tick = 0; tick < 20 * 10; tick++)
                {
                    sim.World.Enemies.headX[hs] = 0; sim.World.Enemies.headY[hs] = -1;   // it faces south, its back to the tower north of it
                    foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.Hit && e.Id == husk && e.Other == t.Id) return e.Amount;
                }
                return -1f;
            }
            float back = Hit();
            sim.World.Enemies.shieldGone[hs] = true;
            float bare = Hit();
            Assert.True(bare > 0);
            Assert.Equal(1.5f * bare, back, 2);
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
    
        static Hollowtide.Game.Sim Necro(out int necro, Vec2 at, System.Action<ContentSet> more = null, int rules = World.RulesNow)
        {
            var sim = Sim(rules, c => { Still(c, "necromancer"); c.Enemies["necromancer"]["damage"] = 0; G.NoSummons((JObject)c.Enemies["necromancer"]); more?.Invoke(c); });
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
            var call = ev.Where(e => e.Type == (int)EventType.BossSpecial && e.Id == necro).ToList();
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
            Assert.DoesNotContain(G.Run(sim, 20 * 16), e => e.Type == (int)EventType.BossSpecial || (e.Type == CoreEvents.EnemySpawned && e.Amount == 1f));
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

        // DESIGN.md, "The necromancer, bigger", 10 Nov 2026.

        [Fact]
        public void The_necromancers_circle_is_contents_number()
        {
            var sim = Sim();
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("necromancer")];
            Assert.Equal(20f, k.RaiseRadius, 3);
            var other = Sim(c => c.Enemies["necromancer"]["raiseRadius"] = 7);
            Assert.Equal(7f, other.Content.Tables.Enemies[other.Content.Tables.FindEnemy("necromancer")].RaiseRadius, 3);
        }

        [Fact]
        public void The_necromancer_calls_one_boss_each_summonEverySeconds_weakest_first_once_each_then_no_more()
        {
            var at = new Vec2(10, 30);
            var names = ClockCalls;
            // 26 Nov: the test's own list and pace (content's changes, FTT-225; rules 139 content calls by life); plain names, as content may still write them.
            var sim = Necro(out int necro, at, c => G.ClockSummons((JObject)c.Enemies["necromancer"], new JArray(names), 60));
            sim.Apply(new DebugHeroGodMode(true));
            var t = sim.Content.Tables;
            var k = t.Enemies[t.FindEnemy("necromancer")];
            Assert.Equal(60f, k.SummonEverySeconds, 3);
            Assert.Equal(names.Select(t.FindEnemy).Where(i => i >= 0), k.Summons);
            Assert.Equal(5, k.Summons.Length);
            k.SummonEverySeconds = 3f;                                                             // content's 60 s, shortened so the test runs fast
            sim.World.Enemies.TryResolve(necro, out int ns0);
            sim.World.Enemies.summonIn[ns0] = 3f;
            Assert.Equal(k.Summons[0], sim.World.Enemies.NextSummonKind[ns0]);                      // the bar: "next boss in 0:03, the bone hound"
            Assert.Equal(3f, sim.World.Enemies.SummonIn[ns0], 3);
            var called = new List<SimEvent>();
            var spawned = new List<SimEvent>();
            var ticks = new List<int>();
            var gap = new List<float>();
            for (int tick = 0; tick < 20 * (3 * 5 + 9); tick++)
                foreach (var e in sim.Tick().ToArray())
                {
                    if (e.Type == CoreEvents.Summoned && e.Id == necro) { called.Add(e); ticks.Add(sim.TickCount); sim.World.Enemies.TryResolve(necro, out int nw); gap.Add(Vec2.Dist(e.Pos, new Vec2(sim.World.Enemies.X[nw], sim.World.Enemies.Y[nw]))); }
                    if (e.Type == CoreEvents.EnemySpawned && e.Other == necro && t.Enemy(e.Kind).Boss) spawned.Add(e);
                }
            Assert.Equal(k.Summons, called.Select(e => e.Kind));                                   // in order, once each, nothing after the last
            Assert.Equal(new[] { 1f, 2f, 3f, 4f, 5f }, called.Select(e => e.Amount));
            for (int i = 1; i < ticks.Count; i++) Assert.InRange(ticks[i] - ticks[i - 1], 20 * 3 - 1, 20 * 3 + 1);
            Assert.Equal(called.Select(e => e.Other), spawned.Select(e => e.Id));
            Assert.True(sim.World.Enemies.TryResolve(necro, out int nsEnd));
            Assert.Equal(-1, sim.World.Enemies.NextSummonKind[nsEnd]);                              // the bar has nothing more to show
            Assert.Equal(0f, sim.World.Enemies.SummonIn[nsEnd]);
            Assert.All(spawned, e => Assert.Equal(2f, e.Amount));
            Assert.All(gap, d => Assert.InRange(d, 0f, k.Radius + 2.5f));                       // beside him, wherever he stands then
            var first = called[0].Other;
            if (sim.World.Enemies.TryResolve(first, out int fs)) Assert.Equal(sim.World.SpawnStrength, sim.World.Enemies.strength[fs], 3);
        }

        // 26 Nov, rules 132 (his order): a summons takes its numbers from its own row; the necromancer's entry only adds coefficients.

        /// <summary>A necromancer whose only summons is this entry, called after one second; returns the sim, the called one's slot and a wave one of the same kind's slot.</summary>
        static Hollowtide.Game.Sim SummonOne(JToken entry, string kind, out int called, out int wave, int rules = World.RulesNow)
        {
            var sim = Necro(out int necro, new Vec2(10, 30), c => G.ClockSummons((JObject)c.Enemies["necromancer"], new JArray(entry), 1), rules);
            sim.Apply(new DebugHeroGodMode(true));
            int child = 0;
            for (int tick = 0; tick < 20 * 3 && child == 0; tick++)
                foreach (var e in sim.Tick().ToArray()) if (e.Type == CoreEvents.Summoned && e.Id == necro) child = e.Other;
            Assert.True(sim.World.Enemies.TryResolve(child, out called), "the necromancer called it");
            Assert.True(sim.World.Enemies.TryResolve(Enemy(sim, kind, new Vec2(10, 20)), out wave));   // one as a wave puts it out, the same night
            Assert.Equal(sim.Content.Tables.FindEnemy(kind), sim.World.Enemies.kind[called]);
            return sim;
        }

        [Fact]
        public void A_summoned_rift_ox_with_life_half_starts_with_half_the_life_of_a_wave_rift_ox_on_the_same_night()
        {
            var sim = SummonOne(new JObject { ["enemy"] = "rift_ox", ["life"] = 0.5, ["damage"] = 1, ["speed"] = 1 }, "rift_ox", out int ox, out int waveOx);
            var e = sim.World.Enemies;
            Assert.Equal(e.maxHp[waveOx] * 0.5f, e.maxHp[ox], 2);
            Assert.Equal(e.maxHp[ox], e.hp[ox], 2);                                                    // it starts full, of its smaller life
            Assert.Equal(e.strength[waveOx], e.strength[ox], 4);                                       // damage and speed 1: as its row
            Assert.Equal(sim.World.WalkSpeed(waveOx), sim.World.WalkSpeed(ox), 4);
        }

        [Fact]
        public void A_damage_of_two_doubles_the_summoned_ones_hits_and_a_speed_of_two_its_walk()
        {
            var sim = SummonOne(new JObject { ["enemy"] = "bone_hound", ["life"] = 1, ["damage"] = 2, ["speed"] = 2 }, "bone_hound", out int hound, out int waveHound);
            var e = sim.World.Enemies;
            Assert.Equal(sim.World.EnemyDamage(waveHound, 20f) * 2f, sim.World.EnemyDamage(hound, 20f), 3);   // the one function every hit of it goes through
            Assert.Equal(sim.World.WalkSpeed(waveHound) * 2f, sim.World.WalkSpeed(hound), 3);
            Assert.Equal(e.maxHp[waveHound], e.maxHp[hound], 2);                                         // life 1: as its row
            Vec2 from = new Vec2(e.x[hound], e.y[hound]), waveFrom = new Vec2(e.x[waveHound], e.y[waveHound]);
            G.Run(sim, 10);
            float went = Vec2.Dist(from, new Vec2(e.x[hound], e.y[hound])), waveWent = Vec2.Dist(waveFrom, new Vec2(e.x[waveHound], e.y[waveHound]));
            Assert.True(went > waveWent * 1.6f, $"half a second: the fast one walked {went:0.00} m, the wave one {waveWent:0.00} m");
        }

        [Fact]
        public void A_plain_name_in_the_list_comes_out_as_a_wave_one()
        {
            var sim = SummonOne(new JValue("rift_ox"), "rift_ox", out int ox, out int waveOx);
            var e = sim.World.Enemies;
            Assert.Equal(e.maxHp[waveOx], e.maxHp[ox], 2);
            Assert.Equal(e.strength[waveOx], e.strength[ox], 4);
            Assert.Equal(sim.World.WalkSpeed(waveOx), sim.World.WalkSpeed(ox), 4);
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("necromancer")];
            Assert.Equal(1f, EnemyKind.SummonScale(k.SummonLife, 0)); Assert.Equal(1f, EnemyKind.SummonScale(k.SummonDamage, 0)); Assert.Equal(1f, EnemyKind.SummonScale(k.SummonSpeed, 0));
        }

        [Fact]
        public void An_entry_that_leaves_out_a_coefficient_is_refused_at_load_naming_it()
        {
            var c = G.Content();
            G.ClockSummons((JObject)c.Enemies["necromancer"], new JArray(new JObject { ["enemy"] = "rift_ox", ["life"] = 0.5, ["damage"] = 1 }), 60);
            var ex = Assert.Throws<ContentException>(() => GameContent.Build(c, 3, "desktop"));
            Assert.Contains("necromancer summons rift_ox", ex.Message);
            Assert.Contains("\"speed\" is missing", ex.Message);
        }

        [Fact]
        public void Under_rules_131_a_summons_comes_out_as_a_wave_one_whatever_its_coefficients()
        {
            var sim = SummonOne(new JObject { ["enemy"] = "rift_ox", ["life"] = 0.5, ["damage"] = 2, ["speed"] = 2 }, "rift_ox", out int ox, out int waveOx, World.RulesBeltTiers);
            var e = sim.World.Enemies;
            Assert.Equal(e.maxHp[waveOx], e.maxHp[ox], 2);
            Assert.Equal(e.strength[waveOx], e.strength[ox], 4);
            Assert.Equal(sim.World.WalkSpeed(waveOx), sim.World.WalkSpeed(ox), 4);
        }

        [Fact]
        public void A_wave_monster_walks_hits_and_lives_by_its_row_alone()
        {
            var sim = Sim();
            Assert.True(sim.World.Enemies.TryResolve(Enemy(sim, "rift_ox", new Vec2(10, 20)), out int s));
            var e = sim.World.Enemies;
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("rift_ox")];
            Assert.Equal(1f, e.pace[s]);
            Assert.Equal(sim.World.SpawnStrength, e.strength[s], 4);
            Assert.Equal(k.Speed * sim.World.FormMul(s, 0), sim.World.WalkSpeed(s), 4);
        }

        static Hollowtide.Game.Sim ShortNight(float nightSeconds, float summonEvery)
        {
            var sim = Sim(c =>
            {
                Still(c, "necromancer");
                c.Enemies["necromancer"]["damage"] = 0;
                G.ClockSummons((JObject)c.Enemies["necromancer"], new JArray(ClockCalls), summonEvery);
            });
            sim.Content.Calendar.NightSeconds = nightSeconds; sim.Content.NightCapSeconds = nightSeconds;   // rules 19: the cap is the night's length
            sim.Apply(new DebugHeroGodMode(true));
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 1);
            return sim;
        }

        [Fact]
        public void Dawn_waits_while_the_necromancer_lives_and_comes_when_he_dies()
        {
            var sim = ShortNight(5, 0);
            int necro = Enemy(sim, "necromancer", new Vec2(10, 30));
            G.Run(sim, 20 * 4);
            Assert.False(sim.State.Clock.NightHeld, "not held while the night still has time");
            G.Run(sim, 20 * 6);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.True(sim.State.Clock.NightHeld);
            Assert.Equal(0f, sim.State.Clock.SecondsLeftInPhase);
            G.Run(sim, 20 * 30);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            sim.World.Enemies.TryResolve(necro, out int ns);
            sim.World.Enemies.hp[ns] = 0;
            G.Run(sim, 2);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.False(sim.State.Clock.NightHeld);
        }

        [Fact]
        public void A_boss_he_called_stays_after_his_death_until_dawn_burns_it()
        {
            var sim = ShortNight(30, 2);
            sim.World.Rules = World.RulesLineBegins;   // the dawn burn is rules 16 and before
            int necro = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("necromancer"), new Vec2(10, 30), 1); // a rift's own, so daylight burns what he calls
            var ev = G.Run(sim, 20 * 3);
            int boss = ev.First(e => e.Type == CoreEvents.Summoned && e.Id == necro).Other;
            sim.World.Enemies.TryResolve(necro, out int ns);
            sim.World.Enemies.hp[ns] = 0;
            G.Run(sim, 20 * 5);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            Assert.True(sim.World.Enemies.TryResolve(boss, out _), "his boss fights on");
            Assert.False(sim.State.Clock.NightHeld);
            int ticks = 0;
            while (sim.State.Clock.Phase == Phase.Night && ticks++ < 20 * 60) sim.Tick();
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);                                       // the boss does not hold the night
            G.Run(sim, 20 * 6);
            Assert.False(sim.World.Enemies.TryResolve(boss, out _), "dawn burns it as usual");
        }

        /// <summary>
        /// 23 Nov, rules 106: standsBack, he shoots from 14 m and stands still with no road, so his score was the float's top and the 1e30 taken
        /// off for holding the night left it there (the live necromancer, meteor row): the tower shot the crowd. Now the rank comes first.
        /// </summary>
        [Theory]
        [InlineData(true, false, World.RulesNow)]
        [InlineData(false, false, World.RulesNow)]
        [InlineData(true, true, World.RulesNow)]
        [InlineData(true, true, World.RulesTargetRank - 1)]
        public void A_light_tower_shoots_the_necromancer_behind_the_crowd_first(bool holdsNight, bool standsBack, int rules)
        {
            var sim = Sim(rules, c =>
            {
                Still(c, "necromancer"); Still(c, "runner");
                c.Enemies["necromancer"]["damage"] = 0; c.Enemies["runner"]["damage"] = 0;
                G.NoSummons((JObject)c.Enemies["necromancer"]); c.Enemies["necromancer"]["holdsNight"] = holdsNight;
                var n = (Newtonsoft.Json.Linq.JObject)c.Enemies["necromancer"];
                if (standsBack) { n["range"] = 14; n["projectile"] = "skullRock"; n["projectileSpeed"] = 18; }
                else foreach (var key in new[] { "projectile", "siegeWalls", "siegeHoldSeconds", "splashTiles", "splashBurns" }) { n.Remove(key); n["range"] = 0.5; }   // a walker, whatever the live row
                // 17 Nov: no holy tower left; the rule is a tower whose shot hits him doubly. 19 Nov, rules 60: doubly by the class numbers.
                c.Buildings["arrow_tower"]["feeds"]["wood"]["vs"] = new Newtonsoft.Json.Linq.JObject { [(string)c.Enemies["necromancer"]["class"] ?? "giant"] = 2.0, ["swarm"] = 1.0 };
            });
            foreach (var item in new[] { "silver", "iron", "copper" }) sim.Apply(new DebugGive(item, 900));
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(10, 2), 2), 0));   // 17 Nov: the holy tower is gone; any tower's rule
            Assert.True(t.Ok, t.ToString());
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(t.Id, out int ts);
            sim.World.Buildings.items[ts].Protected = true;
            sim.World.FillTower(t.Id, 1f);
            float range = sim.Content.Tables.Buildings[sim.World.Buildings.Items[ts].Kind].Range;
            var at = sim.World.Buildings.Items[ts].Pos;
            for (int i = 0; i < 4; i++) Enemy(sim, "runner", at + new Vec2(-1.5f + i, 3f));      // the crowd in front, nearer the core
            int necro = Enemy(sim, "necromancer", at + new Vec2(0, range - 1f));              // he walks behind it
            var aims = new System.Collections.Generic.List<int>();
            for (int tick = 0; tick < 20 * 4; tick++) { sim.Tick(); if (sim.World.Buildings.Items[ts].TargetId != 0) aims.Add(sim.World.Buildings.Items[ts].TargetId); }
            Assert.NotEmpty(aims);
            if (standsBack && rules < World.RulesTargetRank) { Assert.DoesNotContain(necro, aims); return; }   // before: never aimed at
            if (holdsNight) { int first = aims.IndexOf(necro); Assert.True(first >= 0 && aims.Skip(first).All(a => a == necro), $"necro first aimed at {first}, aims {string.Join(" ", aims.Distinct())}"); } // from its next shot on, him only
            else Assert.NotEqual(necro, aims[0]);                                              // any other enemy: the tower's own rule, the front of the crowd first
        }
    }
}
