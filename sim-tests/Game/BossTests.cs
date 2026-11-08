using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // The four bosses (DESIGN.md, 7 Nov). The rows here are the test's own, with the agreed keys, so a retune in content breaks no rule.
    // Every boss is spawned with tag -1: daylight spares it, so the tests run by day. T(x, y) is the centre of tile (x, y).
    public class BossTests
    {
        static Vec2 T(int x, int y) => G.T(x, y);
        static List<Vec2> L(params Vec2[] p) => new List<Vec2>(p);

        static Hollowtide.Game.Sim Sim()
        {
            var c = G.Content();
            c.Enemies["test_hound"] = JObject.Parse("{\"behaviour\": \"walker\", \"boss\": true, \"hp\": 450, \"speed\": 4, \"size\": 1.0, \"damage\": 20, \"attacksPerSecond\": 1, \"targets\": \"units\", \"leapsWallLevel\": 1, \"leapSeconds\": 1}");
            c.Enemies["test_ox"] = JObject.Parse("{\"behaviour\": \"breaker\", \"boss\": true, \"hp\": 1200, \"speed\": 1, \"size\": 1.2, \"damage\": 10, \"attacksPerSecond\": 1, \"wallDamageScale\": 3, \"onDeath\": {\"enemy\": \"runner\", \"count\": 5}}");
            c.Enemies["test_dragon"] = JObject.Parse("{\"behaviour\": \"walker\", \"boss\": true, \"hp\": 1800, \"speed\": 1, \"size\": 1.5, \"damage\": 0, \"stationary\": true, \"breathFreezesBelts\": true, \"breathEverySeconds\": 12, \"beltFreezeSeconds\": 10}");
            c.Enemies["test_colossus"] = JObject.Parse("{\"behaviour\": \"walker\", \"boss\": true, \"hp\": 3600, \"speed\": 0.6, \"size\": 2.0, \"damage\": 0, \"stationary\": true, \"smashEverySeconds\": 8, \"onlyTowersHurt\": true}");
            foreach (var name in new[] { "test_hound", "test_ox", "test_dragon", "test_colossus" }) c.Enemies[name]["ring"] = 0;
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
            var sim = Hollowtide.Game.Sim.Create(map, GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 900));
            return sim;
        }

        static int Spawn(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            int id = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy(kind), at, -1);
            Assert.NotEqual(0, id);
            return id;
        }

        static int Slot(Hollowtide.Game.Sim sim, int enemy) { Assert.True(sim.World.Enemies.TryResolve(enemy, out int s)); return s; }

        static List<int> Walls(Hollowtide.Game.Sim sim, Vec2 from, Vec2 to, string kind)
        {
            var r = sim.Apply(new PlaceWall(from, to, kind));
            Assert.True(r.Ok, r.ToString());
            var ids = new List<int>();
            for (int s = 0; s < sim.World.Walls.High; s++) if (sim.World.Walls.IsAlive(s) && sim.World.Walls.items[s].Kind == sim.Content.Tables.FindWall(kind)) ids.Add(sim.World.Walls.items[s].Id);
            return ids;
        }

        [Fact]
        public void The_hound_leaps_a_wooden_wall_and_breaks_a_stone_one()
        {
            foreach (string kind in new[] { "palisade", "stone" })
            {
                var sim = Sim();
                var walls = Walls(sim, new Vec2(2, 12), new Vec2(34, 12), kind);
                int hound = Spawn(sim, "test_hound", new Vec2(19, 20));
                var seen = G.Run(sim, 20 * 15);
                bool leapt = seen.Any(e => e.Type == CoreEvents.EnemyLeapt && e.Id == hound);
                bool hurt = walls.Any(id => sim.World.Walls.TryResolve(id, out int ws) ? sim.World.Walls.items[ws].Hp < sim.World.Walls.items[ws].MaxHp : true);
                if (kind == "palisade")
                {
                    Assert.True(leapt, "over the palisade");
                    Assert.False(hurt, "a leap breaks nothing");
                    Assert.True(sim.World.Enemies.Y[Slot(sim, hound)] < 12f, "it landed on the far side");
                }
                else
                {
                    Assert.False(leapt, "a stone wall is too high");
                    Assert.True(hurt, "so it bites through");
                }
            }
        }

        [Fact]
        public void The_ox_hits_walls_three_times_as_hard()
        {
            var sim = Sim();
            var walls = Walls(sim, new Vec2(14, 12), new Vec2(24, 12), "palisade");
            int ox = Spawn(sim, "test_ox", new Vec2(19, 14));
            var hits = G.Run(sim, 20 * 10).Where(e => e.Type == CoreEvents.Hit && walls.Contains(e.Id) && e.Other == ox).ToList();
            Assert.NotEmpty(hits);
            Assert.All(hits, h => Assert.Equal(30f, h.Amount));                              // 10 damage, three times
        }

        [Fact]
        public void The_ox_leaves_five_runners_where_it_falls()
        {
            var sim = Sim();
            int ox = Spawn(sim, "test_ox", new Vec2(19, 20));
            G.Run(sim, 2);
            sim.World.Enemies.hp[Slot(sim, ox)] = 0;
            var born = G.Run(sim, 1).Where(e => e.Type == CoreEvents.EnemySpawned && e.Other == ox).ToList();
            Assert.Equal(5, born.Count);
            Assert.All(born, b => Assert.Equal(sim.Content.Tables.FindEnemy("runner"), b.Kind));
            Assert.All(born, b => Assert.True(Vec2.Dist(b.Pos, new Vec2(19, 20)) < 2f));
        }

        [Fact]
        public void The_dragons_breath_freezes_the_nearest_belt_run_and_what_it_feeds_says_frozen()
        {
            var sim = Sim();
            var belt = sim.Apply(new PlaceBelt(L(T(4, 10), T(10, 10))));
            Assert.True(belt.Ok, belt.ToString());
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(11, 10, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            int dragon = Spawn(sim, "test_dragon", T(7, 16));
            var before = G.Run(sim, 20 * 11);
            Assert.DoesNotContain(before, e => e.Type == CoreEvents.BeltsFrozen);              // the first breath waits its 12 seconds
            var breath = G.Run(sim, 20 * 2).Where(e => e.Type == CoreEvents.BeltsFrozen).ToList();
            Assert.Single(breath);
            Assert.Equal(7, breath[0].Kind);                                                   // the whole run, every tile
            Assert.Equal(dragon, breath[0].Other);
            Assert.True(sim.World.BeltPieces.TryResolve(belt.Id, out int first));
            sim.World.AppendItem(first, sim.State.ItemIndex("wood"), 0f);
            int it = sim.World.BeltPieces.items[first].Head;
            float d0 = sim.World.BeltItems.dist[it];
            G.Run(sim, 20 * 3);
            Assert.Equal(d0, sim.World.BeltItems.dist[it]);                                   // it stands still
            Assert.Equal(BuildingLight.Red, sim.State.LightOfId(tower.Id, out var why));
            Assert.Equal(LightReason.Frozen, why);                                             // the tower ran dry behind the ice
            G.Run(sim, 20 * 9);
            Assert.True(sim.World.BeltItems.dist[it] > d0 || sim.World.BeltPieces.items[first].ItemCount == 0, "thawed, it moves again");
        }

        [Fact]
        public void The_colossus_wrecks_what_it_stands_beside_every_eight_seconds_but_never_the_core()
        {
            var sim = Sim();
            var a = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 4, 2), 0));
            Assert.True(a.Ok, a.ToString());
            int colossus = Spawn(sim, "test_colossus", new Vec2(13, 5));                       // one metre east of the tower's side (x 12)
            var first = G.Run(sim, 2);
            Assert.Contains(first, e => e.Type == CoreEvents.Smashed && e.Id == a.Id && e.Other == colossus);
            Assert.True(sim.World.Buildings.TryResolve(a.Id, out int sa) && sim.World.Buildings.items[sa].Wrecked);
            var b = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(14, 4, 2), 0));         // its other side, at once
            Assert.True(b.Ok, b.ToString());
            Assert.DoesNotContain(G.Run(sim, 20 * 7), e => e.Type == CoreEvents.Smashed);     // the next smash waits
            Assert.Contains(G.Run(sim, 20 * 2), e => e.Type == CoreEvents.Smashed && e.Id == b.Id);

            int core = sim.State.Hearthfire.Id;
            Spawn(sim, "test_colossus", new Vec2(3.5f, 0));
            Assert.DoesNotContain(G.Run(sim, 20 * 10), e => e.Type == CoreEvents.Smashed && e.Id == core);
        }

        [Fact]
        public void A_unit_aims_past_the_colossus_unless_nothing_else_is_in_range()
        {
            var sim = Sim();
            int colossus = Spawn(sim, "test_colossus", T(12, 12));
            G.Run(sim, 1);
            var at = T(12, 9);
            Assert.Equal(Slot(sim, colossus), sim.World.FindTarget(at, 12, 0, false, Hollowtide.Core.TargetRule.ClosestToGoal));   // nothing else: it shoots anyway
            int runner = Spawn(sim, "runner", T(14, 12));
            G.Run(sim, 1);
            Assert.Equal(Slot(sim, runner), sim.World.FindTarget(at, 12, 0, false, Hollowtide.Core.TargetRule.ClosestToGoal));     // the runner first
        }

        [Fact]
        public void Only_towers_hurt_the_colossus()
        {
            var sim = Sim();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(4, 4, 2), 0));
            Assert.True(tower.Ok);
            int colossus = Spawn(sim, "test_colossus", T(12, 12));
            int s = Slot(sim, colossus);
            var shot = new ShotKind { Projectile = -1, Damage = 50 };
            var events = new EventBuffer(64);
            float hp = sim.World.Enemies.hp[s];
            sim.World.Fire(shot, 50, 0, T(12, 10), s, false, 10, events);                       // anything but a tower: a unit, the player's own
            Assert.Equal(hp, sim.World.Enemies.hp[s]);
            sim.World.Fire(shot, 50, tower.Id, T(12, 10), s, false, 10, events);
            Assert.Equal(hp - 50, sim.World.Enemies.hp[s]);
        }
    }
}
