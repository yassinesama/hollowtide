#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 26 Nov, rules 133 (FTT-211, his pick on FTT-158): the wraith, the hoard rat and the war drummer. Each test writes its monster's row
    /// on a copy of a live row with only the row words that make it, so the rules are proven on words, not names.
    /// </summary>
    public class NewMonstersTests
    {
        readonly ITestOutputHelper output;
        public NewMonstersTests(ITestOutputHelper o) { output = o; }

        const int Ticks = SimTime.TicksPerSecond;

        /// <summary>The test content with a "test_wraith": the runner's row, walking through walls, hurt only by lightning and fire.</summary>
        static ContentSet WraithContent()
        {
            var c = G.Content();
            var row = (JObject)c.Enemies["runner"]!.DeepClone();
            row["ethereal"] = true;
            row["hurtOnlyBy"] = new JArray("lightning", "fire");
            c.Enemies["test_wraith"] = row;
            return c;
        }

        static Hollowtide.Game.Sim Make(ContentSet c, int rules = World.RulesNow)
        {
            var o = new SimOptions { IgnoreFog = true, FireCannotGoOut = true, StartLevel = 5, Rules = rules };
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron", "copper" }) sim.Apply(new DebugGive(item, 9000));
            return sim;
        }

        static ShotKind FirstFeed(Hollowtide.Game.Sim sim, string tower) => sim.Content.Tables.Buildings[sim.Content.Tables.FindBuilding(tower)].FeedByItem.First(f => f != null);

        /// <summary>One hit of this shot on a fresh wraith: the life it lost and whether the hit passed through.</summary>
        static (float lost, bool passed) Hit(Hollowtide.Game.Sim sim, ShotKind shot)
        {
            var w = sim.World;
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy("test_wraith"), sim.State.Hearthfire.Pos + new Vec2(0, 30), -1);
            w.Enemies.TryResolve(id, out int s);
            float before = w.Enemies.hp[s];
            var ev = new EventBuffer(16);
            w.DamageEnemy(s, 50f, shot, ev);
            bool passed = false;
            for (int i = 0; i < ev.Count; i++) if (ev[i].Type == CoreEvents.PassedThrough && ev[i].Id == id) passed = true;
            return (before - w.Enemies.hp[s], passed);
        }

        [Fact]
        public void Arrows_and_rocks_pass_through_the_wraith_lightning_and_fire_hurt_it()
        {
            var sim = Make(WraithContent());
            var arrow = Hit(sim, FirstFeed(sim, "arrow_tower"));
            var rock = Hit(sim, FirstFeed(sim, "catapult"));
            var bolt = Hit(sim, FirstFeed(sim, "tesla_tower"));
            var fire = Hit(sim, new ShotKind { DamageKind = DamageKind.Fire, Damage = 50 });
            output.WriteLine($"arrow {arrow}, rock {rock}, lightning {bolt}, fire {fire}");
            Assert.Equal(0f, arrow.lost); Assert.True(arrow.passed, "the arrow goes through (PassedThrough)");
            Assert.Equal(0f, rock.lost); Assert.True(rock.passed);
            Assert.True(bolt.lost > 0f && !bolt.passed, "lightning hurts it");
            Assert.True(fire.lost > 0f && !fire.passed, "fire hurts it");

            var before = Make(WraithContent(), World.RulesNewMonsters - 1);
            Assert.True(Hit(before, FirstFeed(before, "arrow_tower")).lost > 0f, "before rules 133 an arrow hurt it (the row word did nothing)");
        }

        [Fact]
        public void An_arrow_tower_does_not_waste_its_ammo_on_a_wraith()
        {
            var sim = Make(WraithContent());
            var h = sim.State.Hearthfire.Pos;
            var t = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(h + new Vec2(0, 10), 2), 0));
            Assert.True(t.Ok, t.ToString());
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            sim.World.Buildings.TryResolve(t.Id, out int ts);
            Assert.False(sim.World.CanHurt(sim.World.Buildings.items[ts], sim.Content.Tables.FindEnemy("test_wraith")));
        }

        [Fact]
        public void The_wraith_walks_through_a_wall_ring_to_the_fire()
        {
            var sim = Make(WraithContent());
            var w = sim.World;
            var h = sim.State.Hearthfire.Pos;
            float r = 12f;
            var ps = new[] { h + new Vec2(-r, r), h + new Vec2(r, r), h + new Vec2(r, -r), h + new Vec2(-r, -r), h + new Vec2(-r, r) };
            for (int i = 0; i + 1 < ps.Length; i++) Assert.True(sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone")).Ok);
            G.Run(sim, Ticks * 2);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy("test_wraith"), h + new Vec2(0, 30), -1);
            float wallHp = 0; for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) wallHp += w.Walls.items[s].Hp;
            bool inside = false;
            for (int tick = 0; tick < Ticks * 30 && !inside; tick++)
            {
                sim.Tick();
                if (!w.Enemies.TryResolve(id, out int es)) break;
                var at = new Vec2(w.Enemies.x[es], w.Enemies.y[es]);
                inside = System.Math.Abs(at.x - h.x) < r - 1f && System.Math.Abs(at.y - h.y) < r - 1f;
            }
            float wallHpAfter = 0; for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) wallHpAfter += w.Walls.items[s].Hp;
            Assert.True(inside, "it came inside the ring");
            Assert.Equal(wallHp, wallHpAfter, 1);   // through, not by breaking a piece
        }
    }
}
