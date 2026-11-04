using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // Answers to the rules review of 3 Nov (docs/REVIEW-2026-11-03.md), one test per point the sim owns.
    public class ReviewTests
    {
        [Fact]
        public void Two_belts_with_two_items_feed_one_fletcher_and_it_makes_iron_arrows()
        {
            var sim = G.New(o: new SimOptions { IgnoreFog = true });
            sim.Apply(new DebugGive("wood", 200));
            sim.Apply(new DebugGive("stone", 200));
            // A wood drill into the fletcher's north socket; an iron ore drill and a forge whose iron goes into its south socket.
            Assert.True(sim.Apply(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);
            var fletcher = sim.Apply(new PlaceBuilding("fletcher", new Vec2(-8, 4), 0));
            Assert.True(fletcher.Ok, fletcher.ToString());
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-8, 10), new Vec2(-8, 5) })).Ok);
            Assert.True(sim.Apply(new PlaceBuilding("mine", new Vec2(-3, -17), 180)).Ok);  // turned round: gives from its north side
            Assert.True(sim.Apply(new PlaceBuilding("forge", new Vec2(-3, -12), 0)).Ok);    // takes at north and south, gives at east and west
            Assert.True(sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-3, -16), new Vec2(-3, -13) })).Ok);
            var ironBelt = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-4, -12), new Vec2(-8, -12), new Vec2(-8, 3) }));
            Assert.True(ironBelt.Ok, ironBelt.ToString());
            // Its arrows go into the fire (the base), or the fletcher fills up with plain arrows before the first iron bar arrives.
            var output = sim.Apply(new PlaceBelt(new List<Vec2> { new Vec2(-7, 4), new Vec2(-5, 4), new Vec2(-5, 0), new Vec2(-1.6f, 0) }));
            Assert.True(output.Ok, output.ToString());
            var ev = G.Run(sim, 20 * 60);
            sim.State.Buildings.TryResolve(fletcher.Id, out int fs);
            int ironArrow = sim.State.ItemIndex("iron_arrow");
            Assert.Contains(ev, e => e.Type == (int)EventType.ItemProduced && e.Id == fletcher.Id && e.Kind == ironArrow);
        }

        [Fact]
        public void Removing_a_belt_or_a_splitter_returns_the_items_on_it_to_the_pile()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 10), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 10), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 10), 0, node);
            int piece = w.AddBelt(new List<Vec2> { new Vec2(11, 10), new Vec2(20, 10) })[0];
            int splitter = w.AddSplitter(new Vec2(20, 10), 0);
            TinyGame.Run(w, 20 * 20); // the belt ends in a splitter with no way out: it stops and fills
            int onBelt = w.BeltItems.Count;
            Assert.True(onBelt > 5);
            Assert.Null(w.Remove(piece, true, new EventBuffer(16)));
            Assert.Equal(onBelt, w.Pile[TinyGame.Ore]);
            w.Splitters.TryResolve(splitter, out int ss);
            bool held = w.Splitters.Items[ss].Held >= 0;
            Assert.Null(w.Remove(splitter, true, new EventBuffer(16)));
            Assert.Equal(onBelt + (held ? 1 : 0), w.Pile[TinyGame.Ore]);
        }

        [Fact]
        public void Effect_numbers_come_from_content()
        {
            var cs = G.Content();
            var frost = (JObject)cs.Buildings["frost_tower"]["feeds"]["lapis"];
            frost["slowFactor"] = 0.3; frost["slowSeconds"] = 4.0;
            var flame = (JObject)cs.Buildings["flame_tower"]["feeds"]["coal"];
            flame["burnDamagePerSecond"] = 7.0; flame["burnSeconds"] = 5.0;
            var t = GameContent.Build(cs).Tables;
            var lapis = t.Buildings[t.FindBuilding("frost_tower")].FeedByItem[t.Items.Find("lapis")];
            Assert.Equal(0.3f, lapis.EffectAmount); Assert.Equal(4f, lapis.EffectSeconds);
            var coal = t.Buildings[t.FindBuilding("flame_tower")].FeedByItem[t.Items.Find("coal")];
            Assert.Equal(7f, coal.EffectAmount); Assert.Equal(5f, coal.EffectSeconds);

            // A 0.3 slow really moves the enemy at 30 percent of its speed.
            var w = TinyGame.MakeWorld();
            int a = w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 20)), b = w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 44));
            w.Enemies.TryResolve(a, out int sa); w.Enemies.TryResolve(b, out int sb);
            w.DamageEnemy(sa, 0, new ShotKind { Effect = OnHit.Slow, EffectSeconds = 5, EffectAmount = 0.3f }, new EventBuffer(16));
            TinyGame.Run(w, 20);
            float slow = Vec2.Dist(new Vec2(4, 20), new Vec2(w.Enemies.X[sa], w.Enemies.Y[sa]));
            float free = Vec2.Dist(new Vec2(4, 44), new Vec2(w.Enemies.X[sb], w.Enemies.Y[sb]));
            Assert.InRange(slow / free, 0.27f, 0.33f);
        }

        [Fact]
        public void An_icy_walker_freezes_a_tower_standing_one_metre_beside_its_road()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].FreezesTowerSeconds = 10;
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            // The road runs along y = 32. The tower's near edge is at y = 33.5: one metre beyond the walker's own edge (radius 0.4).
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(16, 34.9f), 0, -1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
            var ev = new EventBuffer(4096);
            bool frozen = false;
            for (int i = 0; i < 20 * 8 && !frozen; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var e in ev.Span.ToArray()) if (e.Type == CoreEvents.TowerFrozen && e.Id == tower) frozen = true;
            }
            Assert.True(frozen, "the tower one metre off the road should freeze");
            w.Buildings.TryResolve(tower, out int ts);
            Assert.Equal(200f, w.Buildings.Items[ts].Hp); // frozen, not attacked: the walker went on
        }
    
        [Fact]
        public void A_freeze_once_elemental_freezes_a_tower_once_and_a_second_elemental_refreshes_it()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].FreezesTowerSeconds = 5;
            t.Enemies[TinyGame.Walker].FreezeOncePerTower = true;
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            int tower = w.AddBuilding(TinyGame.Tower, new Vec2(16, 34), 0, -1);
            w.Buildings.TryResolve(tower, out int ts);
            var ev = new EventBuffer(4096);
            int freezes = 0;
            float longest = 0;
            void Run(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    ev.Clear(); w.Step(ev);
                    foreach (var e in ev.Span.ToArray()) if (e.Type == CoreEvents.TowerFrozen && e.Id == tower) freezes++;
                    longest = Math.Max(longest, w.Buildings.Items[ts].FrozenLeft);
                }
            }
            // One elemental walks past twice (brought back to the start of the road): it freezes the tower once.
            int a = w.SpawnEnemy(TinyGame.Walker, new Vec2(10, 32));
            w.Enemies.TryResolve(a, out int sa);
            Run(20 * 3);
            w.Enemies.x[sa] = 10; w.Enemies.y[sa] = 32;
            w.Buildings.items[ts].FrozenLeft = 0;
            Run(20 * 3);
            Assert.Equal(1, freezes);
            // A second elemental freezes it again; the timer refreshes to 5 s, it never adds up.
            w.SpawnEnemy(TinyGame.Walker, new Vec2(10, 32));
            Run(20 * 3);
            Assert.Equal(2, freezes);
            Assert.True(longest <= 5.01f, $"frozen for at most 5 s at a time, saw {longest}");
        }
    }
}
