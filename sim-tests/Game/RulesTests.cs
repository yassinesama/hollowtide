using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class BeltEndRuleTests
    {
        [Fact]
        public void A_belt_may_not_end_in_a_building_without_an_input_nor_start_at_one_without_an_output()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 10), 2f, 50, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 10), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 10), 0, node);          // gives out, takes nothing in
            w.AddBuilding(TinyGame.Store, new Vec2(20, 10), 0, -1);           // takes in, gives nothing out
            Assert.Equal("no_input", w.CheckBelt(new List<Vec2> { new Vec2(5, 10), new Vec2(9, 10) }, out _));     // ends in the mine
            Assert.Null(w.CheckBelt(new List<Vec2> { new Vec2(21, 10), new Vec2(26, 10) }, out _)); // starts at the store: allowed, simply not linked (4 Nov)
            Assert.Null(w.CheckBelt(new List<Vec2> { new Vec2(11, 10), new Vec2(19, 10) }, out _));
            Assert.Null(w.CheckBelt(new List<Vec2> { new Vec2(11, 10.5f), new Vec2(11, 16) }, out _));            // ends in the open
        }

        [Fact]
        public void A_belt_ending_in_the_open_stops_and_fills()
        {
            var w = TinyGame.MakeWorld();
            w.AddNode(0, TinyGame.Ore, new Vec2(10, 10), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(10, 10), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(10, 10), 0, node);
            w.AddBelt(new List<Vec2> { new Vec2(11, 10), new Vec2(15, 10) });
            TinyGame.Run(w, 20 * 30);
            var piece = w.BeltPieces.Items[0];
            Assert.True(piece.Stopped);
            Assert.InRange(piece.ItemCount, 8, 9); // 4 m at 0.5 m spacing
        }
    }

    public class UnitPathTests
    {
        [Fact]
        public void A_unit_walks_round_a_wall_instead_of_through_it()
        {
            var w = TinyGame.MakeWorld();
            w.AddWall(TinyGame.Fence, new Vec2(20, 2), new Vec2(20, 50));
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(10, 20), new Vec2(30, 20));
            w.Units.TryResolve(u, out int us);
            bool crossedWall = false;
            for (int i = 0; i < 20 * 40; i++)
            {
                TinyGame.Run(w, 1);
                int c = w.Grid.CellOf(new Vec2(w.Units.X[us], w.Units.Y[us]));
                if (Ids.Kind(w.Grid.BlockerAt(c)) == Ids.KindWall) crossedWall = true;
            }
            Assert.False(crossedWall, "the unit walked into the wall");
            Assert.True(Vec2.Dist(new Vec2(w.Units.X[us], w.Units.Y[us]), new Vec2(30, 20)) < 0.5f, "the unit should get round the end of the wall");
        }

        [Fact]
        public void A_unit_walks_through_a_gate()
        {
            var t = TinyGame.MakeTables();
            t.Walls.Add(new WallKind { Name = "gate", Hp = 100, BeltsCross = true, FixedLength = 4 });
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(50, 50), 0, -1));
            w.AddWall(TinyGame.Fence, new Vec2(20, 2), new Vec2(20, 18));
            w.AddWall(1, new Vec2(20, 18), new Vec2(20, 22));     // the gate
            w.AddWall(TinyGame.Fence, new Vec2(20, 22), new Vec2(20, 62));
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(10, 20), new Vec2(30, 20));
            TinyGame.Run(w, 20 * 9); // 20 m at 3 m/s
            w.Units.TryResolve(u, out int us);
            Assert.True(Vec2.Dist(new Vec2(w.Units.X[us], w.Units.Y[us]), new Vec2(30, 20)) < 0.5f);
        }
    }

    public class CrowdTests
    {
        [Fact]
        public void A_crowd_spreads_out_instead_of_standing_on_one_spot()
        {
            float Spread(bool spacing)
            {
                var w = TinyGame.MakeWorld();
                w.CrowdSpacing = spacing;
                for (int i = 0; i < 30; i++) w.SpawnEnemy(TinyGame.Walker, new Vec2(4, 32));
                TinyGame.Run(w, 20 * 3);
                var xs = Enumerable.Range(0, w.Enemies.High).Where(w.Enemies.IsAlive).Select(s => new Vec2(w.Enemies.X[s], w.Enemies.Y[s])).ToList();
                var c = new Vec2(xs.Average(p => p.x), xs.Average(p => p.y));
                return xs.Average(p => Vec2.Dist(p, c));
            }
            Assert.True(Spread(false) < 0.05f);
            Assert.True(Spread(true) > 0.5f);
        }
    }

    public class BurningBeltTests
    {
        [Fact]
        public void A_fire_walker_stops_a_belt_for_a_while_and_no_item_is_lost()
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].IgnitesOnTouch = true;
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            // A belt running east across the walker's road north to the goal.
            w.AddNode(0, TinyGame.Ore, new Vec2(14, 16), 2f, 500, 1f);
            w.CheckBuilding(TinyGame.Mine, new Vec2(14, 16), out int node);
            w.AddBuilding(TinyGame.Mine, new Vec2(14, 16), 0, node);
            w.AddBuilding(TinyGame.Store, new Vec2(48, 16), 0, -1);
            w.AddBelt(new List<Vec2> { new Vec2(15, 16), new Vec2(47, 16) });
            TinyGame.Run(w, 20 * 10);
            int before = w.Pile[TinyGame.Ore];
            var ev = new EventBuffer(4096);
            int e = w.SpawnEnemy(TinyGame.Walker, new Vec2(32, 4));
            bool lit = false;
            for (int i = 0; i < 20 * 8 && !lit; i++)
            {
                ev.Clear(); w.Step(ev);
                foreach (var x in ev.Span.ToArray()) if (x.Type == CoreEvents.BeltIgnited) lit = true;
            }
            Assert.True(lit, "the walker crossed the belt and should light it");
            w.Enemies.TryResolve(e, out int es); w.Enemies.hp[es] = 0;
            Assert.True(w.BeltPieces.Items[0].BurnLeft > 0);
            TinyGame.Run(w, 20 * 2);
            int whileBurning = w.Pile[TinyGame.Ore];
            Assert.True(whileBurning - before < 6, "a burning belt delivers almost nothing");
            TinyGame.Run(w, 20 * 10);
            Assert.True(w.Pile[TinyGame.Ore] > whileBurning + 5, "the belt runs again once the fire is out");
        }
    }

    public class WardenTests
    {
        [Fact]
        public void Killing_every_warden_closes_every_rift_and_wins()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1); // content has rift_warden with guardsRift
            Assert.All(sim.State.Rifts, r => Assert.NotEqual(0, r.WardenId));
            var ev = new List<SimEvent>();
            foreach (var r in sim.State.Rifts)
            {
                sim.World.Enemies.TryResolve(r.WardenId, out int s);
                sim.World.Enemies.hp[s] = 0;
                ev.AddRange(sim.Tick().ToArray());
            }
            Assert.Equal(2, ev.Count(e => e.Type == (int)EventType.RiftClosed));
            Assert.All(sim.State.Rifts, r => Assert.False(r.Open));
            Assert.Equal(Outcome.Won, sim.State.Outcome);
        }

        [Fact]
        public void Wardens_stay_on_their_rift_and_do_not_hold_up_the_night()
        {
            var gc = GameContent.Build(G.Content());
            gc.Calendar.DaySeconds = 0.5f; gc.Calendar.DuskSeconds = 0.5f; gc.Calendar.NightSeconds = 2; gc.Waves.Nights.Clear();
            var sim = Hollowtide.Game.Sim.Create(G.Map(), gc, 1);
            var start = sim.State.Rifts[0].Pos;
            G.Run(sim, 20 * 8);
            sim.World.Enemies.TryResolve(sim.State.Rifts[0].WardenId, out int s);
            Assert.True(Vec2.Dist(start, new Vec2(sim.World.Enemies.X[s], sim.World.Enemies.Y[s])) < 0.5f);
            Assert.True(sim.State.Clock.Day >= 3, "empty nights should end even with wardens alive");
        }
    }

    public class RingTests
    {
        /// <summary>The ring 0 slice Yassine wants to play first, marked in memory until shift-content marks the files.</summary>
        public static ContentSet RingZero()
        {
            var cs = G.Content();
            void Zero(JObject table, params string[] names) { foreach (var n in names) if (table[n] is JObject o) o["ring"] = 0; }
            Zero(cs.Items, "wood", "arrow");
            Zero(cs.Buildings, "lumber_camp", "mine", "fletcher", "storehouse", "arrow_tower", "hearthfire");
            Zero((JObject)cs.Buildings["walls"], "palisade");
            ((JObject)cs.Buildings["belt"])["ring"] = 0;
            ((JObject)cs.Buildings["splitter"])["ring"] = 0;
            Zero(cs.Enemies, "runner");
            return cs;
        }

        [Fact]
        public void Ring_zero_loads_only_the_arrow_slice()
        {
            var gc = GameContent.Build(RingZero(), maxRing: 0);
            var t = gc.Tables;
            // Since content 160e236 the fletcher only makes iron and fire arrows, which ring 0 has not got: it does not load.
            Assert.Equal(new[] { "arrow_tower", "belt_merge", "lumber_camp", "mine", "storehouse", "hearthfire" }.OrderBy(x => x), t.Buildings.Select(b => b.Name).OrderBy(x => x)); // the merge is ring 0 (content 8913a9f)
            Assert.Equal(new[] { "runner" }, t.Enemies.Select(e => e.Name));
            Assert.Equal(new[] { "palisade", "gate" }, t.Walls.Select(w => w.Name)); // the gate is ring 0 since content 40d6dd3: a wall across a belt lays one
            var tower = t.Buildings[t.FindBuilding("arrow_tower")];
            Assert.NotNull(tower.FeedByItem[t.Items.Find("wood")]);                  // the arrow tower eats wood at ring 0
            Assert.True(gc.Waves.Nights.All(n => n.PerRift.All(e => t.Enemies[e.Enemy].Name == "runner")));
            Assert.True(gc.Waves.Nights.All(n => n.Boss < 0));
        }

        [Fact]
        public void Ring_zero_takes_its_numbers_from_rings_json()
        {
            var t = GameContent.Build(G.Content(), maxRing: 0).Tables;
            Assert.Equal(-1, t.FindBuilding("fletcher"));            // ring 1 since content 160e236
            Assert.Equal(16f, t.Enemies[t.FindEnemy("runner")].Hp);
            var tower = t.Buildings[t.FindBuilding("arrow_tower")];
            var feed = tower.FeedByItem[t.Items.Find("wood")];
            Assert.Equal(2f, feed.ShotsPerSecond);               // the ring 0 patch
            Assert.Equal(10, feed.ShotsPerItem);                 // a patch on one key keeps the others
            // Ring 3 is untouched by the ring 0 patch.
            var full = GameContent.Build(G.Content(), maxRing: 3).Tables;
            Assert.Equal(30f, full.Enemies[full.FindEnemy("runner")].Hp);
        }

        [Fact]
        public void Ring_zero_refuses_what_is_above_it()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), RingZero(), 1, new SimOptions { MaxRing = 0 });
            Assert.Equal("unknown_kind", sim.Check(new PlaceBuilding("flame_tower", new Vec2(6, -6), 0)).Reason);
            Assert.Equal("unknown_kind", sim.Apply(new PlaceBuilding("forge", new Vec2(6, -6), 0)).Reason);
            Assert.Equal("unknown_kind", sim.Apply(new PlaceWall(new Vec2(5, -8), new Vec2(9, -8), "stone")).Reason);
            Assert.Equal("unknown_kind", sim.Apply(new PlaceBuilding("mine", new Vec2(-3, -17), 0)).Reason); // iron seam: iron ore is above ring 0
            Assert.True(sim.Check(new PlaceBuilding("lumber_camp", new Vec2(-8, 11), 0)).Ok);                     // woods are fine
            Assert.True(sim.Check(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0)).Ok);
        }
    }
}
