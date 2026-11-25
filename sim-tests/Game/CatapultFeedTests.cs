using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov evening, bug from the 17:52 build: "the catapult receives stone but says it has no ammo and does not shoot".
    // The real path with the shipped content: a storehouse, the hero carries stone to the catapult, an enemy walks into reach.
    public class CatapultFeedTests
    {
        static void RockProof(Hollowtide.Game.Sim sim, string enemy) => sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy(enemy)].DamageMultiplier[(int)DamageKind.Rock] = 0f;

        static Hollowtide.Game.Sim Real()
        {
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(G.RealContent(), o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 500));
            return sim;
        }

        [Fact]
        public void A_catapult_the_hero_feeds_stone_holds_it_and_throws_at_an_enemy_in_reach()
        {
            var sim = Real();
            sim.World.Rules = World.RulesLeadAll - 1;   // this scene checks it lands by its target as it stood; from rules 87 it lands ahead (BuildingMatrixTests)
            var cat = sim.Apply(new PlaceBuilding("catapult", sim.SnapBuilding(new Vec2(10, -4), 3), 0));
            Assert.True(cat.Ok, cat.ToString());
            var store = sim.Apply(new PlaceBuilding("storehouse", new Vec2(-5, -5), 0));
            Assert.True(store.Ok, store.ToString());
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(cat.Id, out int cs);
            Assert.False(sim.State.Buildings.Items[cs].Rising);

            Assert.True(sim.Apply(new HeroLoad(store.Id, "stone")).Ok);
            G.Run(sim, 20 * 5);
            Assert.True(sim.State.Hero.StackCount > 0);
            var un = sim.Apply(new HeroUnload(cat.Id));
            Assert.True(un.Ok, un.ToString());
            G.Run(sim, 20 * 8);

            var b = sim.State.Buildings.Items[cs];
            var lines = new List<TowerAmmoLine>();
            sim.State.TowerAmmo(b, lines);
            int stone = sim.State.ItemIndex("stone");
            Assert.Contains(lines, l => l.Item == stone && l.Shots > 0);                       // the card has it
            Assert.True(sim.State.AmmoFraction(b) > 0f);                                      // so the bar and the dry flag see it
            Assert.Equal(StallReason.None, b.Stall);
            Assert.Equal(stone, b.Ammo);

            // An enemy 15 m away: past the 5 m it cannot reach under, inside its 32 m.
            var at = sim.State.Buildings.Items[cs].Pos + new Vec2(15, 0);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", at, 1, 1f)).Ok);
            var ev = G.Run(sim, 20 * 8);
            Assert.Contains(ev, e => e.Type == (int)EventType.ShotFired && e.Id == cat.Id);
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.TowerDry && e.Id == cat.Id);
            // 17 Nov (world's landing circle): each throw says where it lands, how wide and in how long.
            var landing = ev.First(e => e.Type == Hollowtide.Core.CoreEvents.ShotLanding && e.Id == cat.Id);
            Assert.True(landing.Amount > 0 && landing.Other > 0, $"radius {landing.Amount}, flight {landing.Other} ms");
            Assert.True(Vec2.Dist(landing.Pos, at) < 6f, $"lands by its target: {landing.Pos} for {at}");
        }

        static int BuiltCatapult(Hollowtide.Game.Sim sim, out int slot)
        {
            var cat = sim.Apply(new PlaceBuilding("catapult", sim.SnapBuilding(new Vec2(10, -4), 3), 0));
            Assert.True(cat.Ok, cat.ToString());
            G.Run(sim, 20 * 10);
            sim.World.Buildings.TryResolve(cat.Id, out slot);
            Assert.False(sim.State.Buildings.Items[slot].Rising);
            return cat.Id;
        }

        [Fact]
        public void Stone_a_belt_brings_is_held_the_same_and_thrown()
        {
            var sim = Real();
            int cat = BuiltCatapult(sim, out int cs);
            int stone = sim.State.ItemIndex("stone");
            var ev0 = new EventBuffer(64);
            for (int i = 0; i < 2; i++) Assert.True(sim.World.Insert(ref sim.World.Buildings.items[cs], stone, ev0)); // what a belt end and a carrier call
            G.Run(sim, 2);
            var b = sim.State.Buildings.Items[cs];
            Assert.Equal(4, b.Shots[stone]);   // 25 Nov: the catapult's store is 4 shots (20 s of fire), two stones
            Assert.True(sim.State.AmmoFraction(b) > 0f);
            Assert.Equal(StallReason.None, b.Stall);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", b.Pos + new Vec2(15, 0), 1, 1f)).Ok);
            var ev = G.Run(sim, 20 * 8);
            Assert.Contains(ev, e => e.Type == (int)EventType.ShotFired && e.Id == cat);
        }

        [Fact]
        public void With_stone_and_only_a_rock_immune_enemy_or_an_enemy_under_5_m_it_holds_fire_but_never_says_empty()
        {
            var sim = Real();
            sim.World.Rules = World.RulesVsAll - 1;   // 19 Nov: immunity and weakness readings are rules 59 and before; from rules 60 content's class numbers decide (DamageByClassTests)
            int cat = BuiltCatapult(sim, out int cs);
            int stone = sim.State.ItemIndex("stone");
            var ev0 = new EventBuffer(64);
            for (int i = 0; i < 2; i++) sim.World.Insert(ref sim.World.Buildings.items[cs], stone, ev0);
            var pos = sim.State.Buildings.Items[cs].Pos;
            RockProof(sim, "husk");                                                                // 17 Nov: the ghost is gone and the bat flies past a catapult; a husk made rock immune
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("husk", pos + new Vec2(15, 0), 1, 1f)).Ok);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", pos + new Vec2(0, 3), 1, 1f)).Ok);
            var ev = G.Run(sim, 4);                                                                // 0.2 s: the runner is still inside 5 m (it walks out after that and gets a rock)
            var b = sim.State.Buildings.Items[cs];
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.ShotFired && e.Id == cat);   // holds fire, by design
            Assert.DoesNotContain(ev, e => e.Type == (int)EventType.TowerDry && e.Id == cat);    // never "empty"
            Assert.Equal(StallReason.None, b.Stall);
            Assert.True(sim.State.AmmoFraction(b) > 0f);
            var lines = new List<TowerAmmoLine>();
            sim.State.TowerAmmo(b, lines);
            Assert.Contains(lines, l => l.Item == stone && l.Shots == 4);
            Assert.Equal(0, b.TargetId);
            Assert.Equal(HoldFire.TooClose, b.HoldFire);                                       // the runner it could hurt is only too near
        }

        [Fact]
        public void Holding_fire_says_why_only_immune_then_nothing_once_it_shoots()
        {
            var sim = Real();
            sim.World.Rules = World.RulesVsAll - 1;   // 19 Nov: immunity and weakness readings are rules 59 and before; from rules 60 content's class numbers decide (DamageByClassTests)
            int cat = BuiltCatapult(sim, out int cs);
            int stone = sim.State.ItemIndex("stone");
            var ev0 = new EventBuffer(64);
            for (int i = 0; i < 2; i++) sim.World.Insert(ref sim.World.Buildings.items[cs], stone, ev0);
            var pos = sim.State.Buildings.Items[cs].Pos;
            G.Run(sim, 20);
            Assert.Equal(HoldFire.None, sim.State.Buildings.Items[cs].HoldFire);               // no one in range: nothing to explain
            RockProof(sim, "husk");                                                                // 17 Nov: the ghost is gone and the bat flies past a catapult; a husk made rock immune
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("husk", pos + new Vec2(15, 0), 1, 1f)).Ok);
            G.Run(sim, 20);
            Assert.Equal(HoldFire.OnlyImmune, sim.State.Buildings.Items[cs].HoldFire);
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", pos + new Vec2(0, 15), 1, 1f)).Ok);
            var ev = G.Run(sim, 20 * 2);
            Assert.Contains(ev, e => e.Type == (int)EventType.ShotFired && e.Id == cat);
            Assert.Equal(HoldFire.None, sim.State.Buildings.Items[cs].HoldFire);
        }
    }
}
