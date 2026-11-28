#nullable enable
using System;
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
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c), 1, TestGame.Options(so => { so.StartLevel = 5; so.Rules = rules; }));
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

        /// <summary>
        /// FTT-080's gap: a tower end to end. An arrow tower on wood (its vs for the armoured class cuts the arrow to a sliver), a husk with armour 3 (above one arrow)
        /// held in its reach, for 12 s. Returns the tower's hits on it, and how many half second looks found it holding fire because nothing it holds hurts.
        /// </summary>
        (List<float> hits, int heldAsImmune, float oneArrow) TowerOnArmour(int rules)
        {
            var c = G.Content();
            c.Limits["armorLeavesAtLeast"] = 1;
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c), 1, TestGame.Options(so => { so.StartLevel = 5; so.Rules = rules; }));
            var t = sim.Content.Tables;
            Result r = default;
            foreach (var off in new[] { new Vec2(10, 0), new Vec2(-10, 0), new Vec2(0, 10), new Vec2(0, -10), new Vec2(14, 6), new Vec2(-14, -6) })
                if ((r = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(sim.State.Hearthfire.Pos + off, 2), 0))).Ok) break;   // the first free spot beside the fire
            Assert.True(r.Ok, r.ToString());
            var k = t.Buildings[t.FindBuilding("arrow_tower")];
            int wood = t.Items.Find("wood"), husk = t.FindEnemy("husk");
            var shot = k.FeedByItem[wood]!;
            var e = t.Enemies[husk];
            float before = shot.Damage * World.Mult(e, shot, rules);   // the arrow after the tower's vs, before armour
            // 26 Nov (live content: the wood arrow does 4 to an armoured monster, the frozen copy 1.25): the armour is 3, or above one arrow
            // when the content's arrow is stronger, so the scene stays the case the floor is for whatever the arrow's number
            e.Armor = Math.Max(3f, (float)Math.Ceiling(before) + 1f);
            float oneArrow = Math.Max(Math.Max(0f, before - e.Armor), rules >= World.RulesArmorFloor ? Math.Min(before, 1f) : 0f);
            Assert.True(sim.World.Buildings.TryResolve(r.Id, out int bs));
            ref Building b = ref sim.World.Buildings.items[bs];
            b.Stock[wood] = 0; b.StockTotal = 0; b.Shots[wood] = shot.StoreMax > 0 ? shot.StoreMax : k.HopperMax;
            if (shot.StoreMax <= 0) { b.Stock[wood] = k.HopperMax; b.StockTotal = k.HopperMax; b.Shots[wood] = 0; }
            var at = b.Pos + new Vec2(Math.Min(k.Range * 0.6f, k.Range - 1f), 0);
            int id = sim.World.SpawnEnemy(husk, at, 0);
            Assert.True(sim.World.Enemies.TryResolve(id, out int es));
            sim.World.Enemies.hp[es] = sim.World.Enemies.maxHp[es] = 1e6f;
            var hits = new List<float>();
            int heldAsImmune = 0;
            for (int i = 0; i < 20 * 12; i++)
            {
                foreach (var ev in sim.Tick()) if (ev.Type == CoreEvents.Hit && ev.Id == id && ev.Other == r.Id) hits.Add(ev.Amount);
                Assert.True(sim.World.Buildings.TryResolve(r.Id, out bs));
                ref Building keep = ref sim.World.Buildings.items[bs];
                keep.Hp = keep.MaxHp; keep.BurnLeft = 0;   // the husk may hit back: this is about the tower's shots
                if (i % 10 == 0 && keep.HoldFire == HoldFire.OnlyImmune) heldAsImmune++;
                Assert.True(sim.World.Enemies.TryResolve(id, out es));
                sim.World.Enemies.x[es] = at.x; sim.World.Enemies.y[es] = at.y; sim.World.Enemies.freezeLeft[es] = 1f;   // held in its reach
            }
            output.WriteLine($"rules {rules}: one wood arrow is {before} before armour {e.Armor}, {oneArrow} expected; {hits.Count} hits ({string.Join(", ", hits.Distinct())}), held as immune {heldAsImmune} looks");
            return (hits, heldAsImmune, oneArrow);
        }

        [Fact]
        public void A_wood_arrow_tower_shoots_an_armour_3_husk_and_every_arrow_does_at_least_1()
        {
            var (hits, heldAsImmune, oneArrow) = TowerOnArmour(World.RulesNow);
            Assert.Equal(1f, oneArrow, 3);   // the scene is the case the floor is for: the arrow is under the armour
            Assert.True(hits.Count >= 5, $"{hits.Count} hits");
            Assert.All(hits, h => Assert.Equal(oneArrow, h, 3));   // what the tower expected is what it did
            Assert.All(hits, h => Assert.True(h >= 1f));
            Assert.Equal(0, heldAsImmune);
        }

        [Fact]
        public void Before_rules_120_the_same_tower_holds_fire_on_it_as_immune()
        {
            var (hits, heldAsImmune, oneArrow) = TowerOnArmour(World.RulesArmorFloor - 1);
            Assert.Equal(0f, oneArrow, 3);
            Assert.Empty(hits);
            Assert.True(heldAsImmune > 0);
        }
    }
}
