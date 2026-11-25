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

        static Hollowtide.Game.Sim Sim() => Sim(World.RulesRightOfWay);   // 17 Nov: the charge scenes run at a lone wall piece, which from rules 29 (the ox charges only what its road crosses) it walks round; OxRouteTests holds that

        /// <summary>rules above 0: the game begun under that level (17 Nov: from 27 the hero starts clear of the fire, not stuck inside it).</summary>
        static Hollowtide.Game.Sim Sim(int rules)
        {
            var c = G.Content();
            c.Buildings["arrow_tower"]["tiers"] = JArray.Parse(@"[{""name"": ""Stone"", ""material"": ""stone"", ""price"": {""block"": 4}}]");   // 19 Nov night: content dropped the stone step from the arrow tower; the stone scenes keep it
            c.Enemies["test_hound"] = JObject.Parse("{\"behaviour\": \"walker\", \"boss\": true, \"hp\": 450, \"speed\": 4, \"size\": 1.0, \"damage\": 20, \"attacksPerSecond\": 1, \"targets\": \"units\", \"leapsWallLevel\": 1, \"leapSeconds\": 1}");
            c.Enemies["test_hound"]["ignoresTowers"] = true;
            c.Enemies["test_ox"] = JObject.Parse("{\"behaviour\": \"breaker\", \"boss\": true, \"hp\": 1200, \"speed\": 1, \"size\": 1.2, \"damage\": 10, \"attacksPerSecond\": 1, \"chargeWithinTiles\": 8, \"chargeSpeedScale\": 2, \"chargeDamage\": 960, \"chargeRecoverySeconds\": 3, \"chargeBackOffTiles\": 4, \"onDeath\": {\"enemy\": \"runner\", \"count\": 5}}");
            c.Enemies["test_wide"] = JObject.Parse("{\"behaviour\": \"breaker\", \"boss\": true, \"hp\": 5000, \"speed\": 1, \"size\": 3, \"damage\": 10, \"attacksPerSecond\": 1}");
            c.Enemies["test_dragon"] = JObject.Parse("{\"behaviour\": \"walker\", \"boss\": true, \"hp\": 1800, \"speed\": 1, \"size\": 1.5, \"damage\": 0, \"stationary\": true, \"breathEverySeconds\": 12, \"breathTiles\": 8, \"breathDegrees\": 60, \"breathBurnSeconds\": 6, \"breathBurnPerSecond\": 60, \"breathStoneScale\": 0.1, \"breathUnitBurnSeconds\": 3}");
            c.Enemies["test_colossus"] = JObject.Parse("{\"behaviour\": \"walker\", \"boss\": true, \"hp\": 3600, \"speed\": 0.6, \"size\": 2.0, \"damage\": 0, \"stationary\": true, \"smashEverySeconds\": 8, \"smashTiles\": 3, \"smashDamage\": 600, \"smashKillsUnits\": true, \"onlyTowersHurt\": true}");
            c.Enemies["test_ox_throws"] = (JObject)c.Enemies["test_ox"].DeepClone();
            c.Enemies["test_ox_throws"]["chargeThrowTiles"] = 2;
            c.Enemies["test_dragon_hot"] = (JObject)c.Enemies["test_dragon"].DeepClone();
            c.Enemies["test_dragon_hot"]["breathUnitBurnPerSecond"] = 10;
            c.Enemies["test_dragon_hot"]["breathUnitBurnSeconds"] = 3;
            c.Enemies["test_brute"] = JObject.Parse("{\"behaviour\": \"walker\", \"hp\": 5000, \"speed\": 0.5, \"size\": 0.8, \"damage\": 10, \"attacksPerSecond\": 2}");
            foreach (var name in new[] { "test_hound", "test_ox", "test_wide", "test_dragon", "test_colossus", "test_ox_throws", "test_dragon_hot", "test_brute" }) c.Enemies[name]["ring"] = 0;
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, Rules = rules };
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
                Assert.True(sim.Apply(new HeroMove(new Vec2(19, 0))).Ok);                         // what it hunts, straight behind the wall (rules 27 moved his start)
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
        public void The_ox_charges_a_wall_in_line_bursting_wood_and_leaving_stone_at_a_fifth()
        {
            foreach (string kind in new[] { "palisade", "stone" })
            {
                var sim = Sim();
                var walls = Walls(sim, new Vec2(14, 12), new Vec2(24, 12), kind);
                int ox = Spawn(sim, "test_ox", new Vec2(19, 17));
                sim.World.FaceEnemy(Slot(sim, ox), new Vec2(0, -1));                           // looking south, at the wall 5 m away
                var seen = new List<SimEvent>();
                for (int t = 0; t < 20 * 4 && !seen.Any(e => e.Type == CoreEvents.ChargeHit); t++) seen.AddRange(G.Run(sim, 1)); // up to the hit
                var start = seen.Single(e => e.Type == CoreEvents.ChargeStarted && e.Id == ox);
                Assert.Contains(start.Other, walls);
                var hit = seen.First(e => e.Type == CoreEvents.ChargeHit && e.Id == ox);
                Assert.Equal(start.Other, hit.Other);
                Assert.Equal(960f, hit.Amount);
                if (kind == "palisade") Assert.Equal(1, hit.Kind);                             // burst outright
                else
                {
                    Assert.Equal(0, hit.Kind);
                    Assert.True(sim.World.Walls.TryResolve(hit.Other, out int ws));
                    Assert.Equal(240f, sim.World.Walls.items[ws].Hp, 0);                       // a fifth of 1200 left
                }
                Assert.True(seen.IndexOf(hit) - seen.IndexOf(start) > 0);
            }
        }

        [Fact]
        public void The_ox_backs_off_for_a_run_up_before_it_charges()
        {
            var sim = Sim();
            var walls = Walls(sim, new Vec2(14, 12), new Vec2(24, 12), "stone");
            int ox = Spawn(sim, "test_ox", new Vec2(19, 13.5f));                               // its body all but touching the wall
            sim.World.FaceEnemy(Slot(sim, ox), new Vec2(0, -1));
            var seen = new List<SimEvent>();
            float farthest = 0;
            for (int t = 0; t < 20 * 10 && !seen.Any(e => e.Type == CoreEvents.ChargeStarted); t++)
            {
                seen.AddRange(G.Run(sim, 1));
                farthest = System.Math.Max(farthest, sim.World.Enemies.Y[Slot(sim, ox)]);
            }
            var start = seen.Single(e => e.Type == CoreEvents.ChargeStarted);
            Assert.True(farthest >= 12f + 0.6f + 4f - 0.1f, $"it backed off to a 4 m run first (got to y {farthest})");
            Assert.InRange(start.Amount, 1.9f, 2.1f);                                         // 4 m at 2 m/s
            Assert.Contains(start.Other, walls);
        }

        [Fact]
        public void A_boss_turns_to_the_wall_it_hits()
        {
            var sim = Sim();
            Walls(sim, new Vec2(10, 12), new Vec2(28, 12), "stone");
            int wide = Spawn(sim, "test_wide", new Vec2(19, 13.8f));
            sim.World.FaceEnemy(Slot(sim, wide), new Vec2(1, 0));                              // looking east, along the wall
            G.Run(sim, 20 * 3);
            Assert.InRange(sim.World.Enemies.Facing[Slot(sim, wide)], -91f, -89f);             // now south, at the wall
        }

        [Fact]
        public void The_real_dragon_breathes_every_twelve_seconds_while_it_stands_at_a_stone_wall()
        {
            // The scene as measured: under 27 the hero starts clear of the fire and this dragon, its road open round the wall's west end, walks
            // round to the fire instead of standing at the wall.
            var sim = Sim(World.RulesSwapPieces);
            Walls(sim, new Vec2(4, 12), new Vec2(34, 12), "stone");
            int dragon = Spawn(sim, "bone_dragon", new Vec2(19, 30));
            var breaths = new List<(int tick, byte state, float y)>();
            for (int t = 0; t < 20 * 50; t++)
                foreach (var e in G.Run(sim, 1))
                    if (e.Type == CoreEvents.FireBreath && e.Id == dragon && sim.World.Enemies.TryResolve(dragon, out int ds))
                        breaths.Add((sim.World.Tick, sim.World.Enemies.state[ds], sim.World.Enemies.Y[ds]));
            Assert.True(breaths.Count >= 3, "breaths at " + string.Join(", ", breaths.Select(b => $"{b.tick / 20f:0.0}s state {b.state} y {b.y:0.0}")));
            Assert.All(breaths, b => Assert.NotEqual((byte)EnemyState.Walking, b.state));        // it breathes standing, at what it hits, not mid run
            int every = (int)(20 * sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("bone_dragon")].BreathEverySeconds);   // content's number (12, then 6 on 19 Nov night)
            for (int i = 1; i < breaths.Count; i++) Assert.InRange(breaths[i].tick - breaths[i - 1].tick, every - 2, every + 20);
        }

        [Fact]
        public void The_dragon_breathes_at_a_unit_in_its_cone_without_burning_it()
        {
            var sim = Sim();
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(7, 13), 1)).Ok);
            int dragon = Spawn(sim, "test_dragon", new Vec2(7, 17));
            sim.World.FaceEnemy(Slot(sim, dragon), new Vec2(0, -1));
            var first = G.Run(sim, 2);
            Assert.Single(first, e => e.Type == CoreEvents.FireBreath && e.Id == dragon);
            Assert.DoesNotContain(first, e => e.Type == CoreEvents.CaughtFire);
        }

        /// <summary>
        /// 17 Nov (Yassine: "the ox charging should charge his own ally, not caring about them. Kill and push them away along the way while it
        /// charges to the wall"): from rules 22 the enemies in its run are hurt (a runner dies) and thrown aside, then it hits the wall.
        /// </summary>
        [Theory]
        [InlineData(World.RulesArcherWalls, false)]
        [InlineData(World.RulesRightOfWay, true)]
        public void The_ox_charge_runs_over_its_own_kind_on_the_way_to_the_wall(int rules, bool tramples)
        {
            var sim = Sim();
            sim.World.Rules = rules;
            Walls(sim, new Vec2(14, 12), new Vec2(24, 12), "palisade");
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("test_ox_throws")];
            k.ChargeTrampleDamage = 1000f;                                                     // content's "chargeTrampleDamage"
            int ahead = Spawn(sim, "runner", new Vec2(19, 14.5f));
            int clear = Spawn(sim, "runner", new Vec2(23.5f, 15));
            foreach (int r in new[] { ahead, clear }) sim.World.Enemies.stunLeft[Slot(sim, r)] = 30f;   // they stand where they are put
            int ox = Spawn(sim, "test_ox_throws", new Vec2(19, 17));
            sim.World.FaceEnemy(Slot(sim, ox), new Vec2(0, -1));
            var seen = new List<SimEvent>();
            for (int t = 0; t < 20 * 4 && !seen.Any(e => e.Type == CoreEvents.ChargeHit); t++) seen.AddRange(G.Run(sim, 1).ToArray());
            Assert.Equal(tramples, seen.Any(e => e.Type == CoreEvents.ChargeHit && e.Id == ox));   // 22: it goes on to the wall (21: the runner in its run held it short)
            Assert.Equal(tramples, seen.Any(e => e.Type == CoreEvents.Hit && e.Id == ahead && e.Other == ox));
            Assert.Equal(tramples, !sim.World.Enemies.TryResolve(ahead, out _));                 // the runner in its run dies
            Assert.DoesNotContain(seen, e => e.Type == CoreEvents.Hit && e.Id == clear && e.Other == ox);
        }

        [Fact]
        public void The_ox_charge_throws_every_unit_in_its_line_clear_of_its_body_and_leaves_the_rest()
        {
            var sim = Sim();
            var walls = Walls(sim, new Vec2(14, 12), new Vec2(24, 12), "palisade");
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(19, 14.5f), 1)).Ok);   // dead ahead
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(19.5f, 15.5f), 1)).Ok); // half a metre east of the line
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(23, 15), 1)).Ok);      // well clear
            var u = sim.World.Units;
            var ids = new List<int>();
            for (int i = 0; i < u.High; i++) if (u.IsAlive(i) && !u.Special[i]) ids.Add(u.IdOf(i));
            Assert.Equal(3, ids.Count);
            var hp = ids.Select(id => { u.TryResolve(id, out int us); return u.Hp[us]; }).ToList();
            int ox = Spawn(sim, "test_ox_throws", new Vec2(19, 17));
            sim.World.FaceEnemy(Slot(sim, ox), new Vec2(0, -1));
            var k = sim.Content.Tables.Enemies[sim.Content.Tables.FindEnemy("test_ox_throws")];
            var seen = new List<SimEvent>();
            var oxX = new Dictionary<SimEvent, float>();
            for (int t = 0; t < 20 * 4 && !seen.Any(e => e.Type == CoreEvents.ChargeHit); t++)
                foreach (var e in G.Run(sim, 1)) { seen.Add(e); if (e.Type == CoreEvents.UnitThrown) oxX[e] = sim.World.Enemies.X[Slot(sim, ox)]; }
            Assert.Contains(seen, e => e.Type == CoreEvents.ChargeHit && e.Id == ox);
            var thrown = seen.Where(e => e.Type == CoreEvents.UnitThrown).ToList();
            Assert.Contains(thrown, e => e.Id == ids[0]);                                       // a knight that walks back into the run is thrown again
            Assert.Contains(thrown, e => e.Id == ids[1]);
            Assert.DoesNotContain(thrown, e => e.Id == ids[2]);
            Assert.All(thrown, e => Assert.Equal(ox, e.Other));
            foreach (var e in thrown) Assert.True(System.Math.Abs(e.Pos.x - oxX[e]) >= k.Radius + k.ChargeThrow - 0.2f, $"landed at x {e.Pos.x}, the ox at x {oxX[e]}, clear by {k.Radius + k.ChargeThrow}");
            Assert.True(seen.First(e => e.Type == CoreEvents.UnitThrown && e.Id == ids[1]).Pos.x > 19f, "the one east of the line goes east");
            for (int n = 0; n < 3; n++) { Assert.True(u.TryResolve(ids[n], out int us)); Assert.Equal(hp[n], u.Hp[us]); } // thrown, not hurt
        }

        [Fact]
        public void An_ox_without_a_throw_runs_through_units()
        {
            var sim = Sim();
            Walls(sim, new Vec2(14, 12), new Vec2(24, 12), "palisade");
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(19, 14.5f), 1)).Ok);
            int ox = Spawn(sim, "test_ox", new Vec2(19, 17));
            sim.World.FaceEnemy(Slot(sim, ox), new Vec2(0, -1));
            var seen = new List<SimEvent>();
            for (int t = 0; t < 20 * 4 && !seen.Any(e => e.Type == CoreEvents.ChargeHit); t++) seen.AddRange(G.Run(sim, 1));
            Assert.Contains(seen, e => e.Type == CoreEvents.ChargeHit);
            Assert.DoesNotContain(seen, e => e.Type == CoreEvents.UnitThrown);
        }

        [Fact]
        public void The_dragons_breath_burns_units_in_its_cone_ten_a_second_for_three_seconds()
        {
            var sim = Sim();
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(7, 13), 1)).Ok);       // in the cone
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(17, 17), 1)).Ok);      // beside the dragon, out of it
            var u = sim.World.Units;
            var ids = new List<int>();
            for (int i = 0; i < u.High; i++) if (u.IsAlive(i) && !u.Special[i]) ids.Add(u.IdOf(i));
            Assert.Equal(2, ids.Count);
            u.TryResolve(ids[0], out int a); u.TryResolve(ids[1], out int b);
            float full = u.Hp[a], other = u.Hp[b];
            int dragon = Spawn(sim, "test_dragon_hot", new Vec2(7, 17));
            sim.World.FaceEnemy(Slot(sim, dragon), new Vec2(0, -1));
            var first = G.Run(sim, 2);
            var lit = Assert.Single(first, e => e.Type == CoreEvents.CaughtFire);
            Assert.Equal(ids[0], lit.Id);
            Assert.Equal(3, lit.Kind);
            Assert.Equal(dragon, lit.Other);
            Assert.Contains(sim.State.Burning, x => x.Thing == 3 && x.Id == ids[0]);
            G.Run(sim, 20 * 5);
            Assert.True(u.TryResolve(ids[0], out a));
            Assert.Equal(full - 30f, u.Hp[a], 0);                                              // 10 a second for 3 s, then out
            Assert.Equal(0f, u.BurnLeft[a]);
            Assert.Equal(other, u.Hp[b]);
        }

        [Fact]
        public void A_boss_blow_lands_on_every_wall_piece_under_its_width()
        {
            var sim = Sim();
            var walls = Walls(sim, new Vec2(10, 12), new Vec2(28, 12), "stone");
            int wide = Spawn(sim, "test_wide", new Vec2(19, 13.8f));                           // its 3 m body against the wall
            var hit = G.Run(sim, 20 * 3).First(e => e.Type == CoreEvents.Hit && e.Other == wide && walls.Contains(e.Id));
            int hurt = walls.Count(id => sim.World.Walls.TryResolve(id, out int ws) && sim.World.Walls.items[ws].Hp < sim.World.Walls.items[ws].MaxHp);
            Assert.True(hurt >= 3, $"a 3 m blow should reach three pieces, it hurt {hurt}");
            Assert.True(hurt <= 4, $"and no further than its width ({hurt})");
        }

        [Fact]
        public void The_hound_walks_past_a_tower_to_the_units()
        {
            var sim = Sim();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(18, 14, 2), 0));     // tiles 18..19 by 14..15, straight between them
            Assert.True(tower.Ok, tower.ToString());
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(19, 8), 1)).Ok);
            int hound = Spawn(sim, "test_hound", new Vec2(19, 22));
            G.Run(sim, 20 * 10);
            Assert.True(sim.World.Buildings.TryResolve(tower.Id, out int ts));
            Assert.Equal(sim.World.Buildings.items[ts].MaxHp, sim.World.Buildings.items[ts].Hp);
            Assert.True(!sim.World.Enemies.TryResolve(hound, out int hs) || sim.World.Enemies.Y[hs] < 14f, "it went on past the tower");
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
        public void The_dragons_breath_sets_wood_alight_and_barely_warms_stone()
        {
            var sim = Sim();
            var wood = Walls(sim, new Vec2(5, 12), new Vec2(9, 12), "palisade");               // 4 m ahead of its mouth
            var stone = Walls(sim, new Vec2(6, 10), new Vec2(8, 10), "stone");
            var belt = sim.Apply(new PlaceBelt(L(T(6, 13), T(8, 13))));
            Assert.True(belt.Ok, belt.ToString());
            var behind = Walls(sim, new Vec2(5, 22), new Vec2(9, 22), "palisade").Except(wood).Except(stone).ToList();
            int dragon = Spawn(sim, "test_dragon", new Vec2(7, 17));
            sim.World.FaceEnemy(Slot(sim, dragon), new Vec2(0, -1));                           // looking south
            var first = G.Run(sim, 2);
            var breath = first.Single(e => e.Type == CoreEvents.FireBreath);
            Assert.Equal(dragon, breath.Id);
            Assert.Equal(270, breath.Kind);
            Assert.Equal(30, breath.Other);
            Assert.Equal(8f, breath.Amount);
            var lit = first.Where(e => e.Type == CoreEvents.CaughtFire).ToList();
            Assert.Equal(4, lit.Count(e => e.Kind == 0 && wood.Contains(e.Id)));               // every wooden piece in the cone
            Assert.Equal(3, lit.Count(e => e.Kind == 2));                                      // the three belt tiles
            Assert.DoesNotContain(lit, e => stone.Contains(e.Id) || behind.Contains(e.Id));
            Assert.Equal(7, sim.State.Burning.Count);
            foreach (int id in stone) { Assert.True(sim.World.Walls.TryResolve(id, out int ws)); Assert.Equal(1200f - 36f, sim.World.Walls.items[ws].Hp, 1); }

            var after = G.Run(sim, 20 * 6);
            // One wood (15 Nov): the wooden wall has the plank wall's 600 hit points, so 6 s at 60 a second leaves it standing at 240.
            foreach (int id in wood) { Assert.True(sim.World.Walls.TryResolve(id, out int ws)); Assert.Equal(600f - 360f, sim.World.Walls.items[ws].Hp, 0); }
            Assert.All(behind, id => Assert.True(sim.World.Walls.TryResolve(id, out _)));
            Assert.Empty(sim.State.Burning.Where(b => b.Thing == 0));
        }

        /// <summary>18 Nov, rules 35 (Yassine: a stone wall stops the dragon's fire): the flame ends on the stone and nothing behind it burns.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_stone_wall_stops_the_flame_and_nothing_behind_it_burns(bool now)
        {
            var sim = Sim();
            sim.World.Rules = now ? World.RulesStoneStopsFire : World.RulesStoneStopsFire - 1;
            var stone = Walls(sim, new Vec2(4, 14), new Vec2(10, 14), "stone");                 // across the cone, 2 m off its mouth
            var wood = Walls(sim, new Vec2(5, 11), new Vec2(9, 11), "palisade").Except(stone).ToList();
            var belt = sim.Apply(new PlaceBelt(L(T(6, 12), T(8, 12))));
            Assert.True(belt.Ok, belt.ToString());
            int dragon = Spawn(sim, "test_dragon", new Vec2(7, 17));
            sim.World.FaceEnemy(Slot(sim, dragon), new Vec2(0, -1));
            var first = G.Run(sim, 2);
            var breath = first.Single(e => e.Type == CoreEvents.FireBreath);
            var lit = first.Where(e => e.Type == CoreEvents.CaughtFire).ToList();
            if (!now) { Assert.NotEmpty(lit); return; }                                             // before: the belt and wood behind caught
            Assert.Empty(lit);
            Assert.True(breath.Amount < 3f, $"the flame drawn {breath.Amount} m, ends on the stone");
            Assert.Contains(stone, id => sim.World.Walls.TryResolve(id, out int ws) && sim.World.Walls.items[ws].Hp < sim.World.Walls.items[ws].MaxHp);
        }

        [Fact]
        public void A_stone_building_never_catches_fire_it_takes_only_the_breaths_share_and_a_burning_one_made_stone_goes_out()
        {
            var sim = Sim();
            var wood = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(5.5f, 13), 2), 0));
            var stone = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(new Vec2(8.5f, 13), 2), 0));
            Assert.True(wood.Ok, wood.ToString());
            Assert.True(stone.Ok, stone.ToString());
            G.Run(sim, 20 * 30);                                                                   // both built
            Assert.True(sim.Apply(new UpgradeBuilding(stone.Id)).Ok);
            Assert.True(sim.World.Buildings.TryResolve(wood.Id, out int ws));
            Assert.True(sim.World.Buildings.TryResolve(stone.Id, out int ss));
            float stoneHp = sim.World.Buildings.items[ss].Hp;
            int dragon = Spawn(sim, "test_dragon", new Vec2(7, 17));
            sim.World.FaceEnemy(Slot(sim, dragon), new Vec2(0, -1));
            var first = G.Run(sim, 2);
            Assert.Single(first, e => e.Type == CoreEvents.FireBreath);
            Assert.Contains(first, e => e.Type == CoreEvents.CaughtFire && e.Id == wood.Id);
            Assert.DoesNotContain(first, e => e.Type == CoreEvents.CaughtFire && e.Id == stone.Id);
            Assert.DoesNotContain(sim.State.Burning, x => x.Id == stone.Id);
            Assert.Equal(0f, sim.World.Buildings.items[ss].BurnLeft);
            float share = 6f * 60f * 0.1f;                                                        // the breath's direct hit on stone: a tenth of 6 s at 60
            Assert.Equal(stoneHp - share, sim.World.Buildings.items[ss].Hp, 1);
            G.Run(sim, 20 * 2);
            Assert.Equal(stoneHp - share, sim.World.Buildings.items[ss].Hp, 1);                   // no burning tick after it
            Assert.True(sim.World.Buildings.items[ws].BurnLeft > 0);
            Assert.True(sim.Apply(new UpgradeBuilding(wood.Id)).Ok);                               // the burning wood one made stone
            Assert.Equal(0f, sim.World.Buildings.items[ws].BurnLeft);
            float hp = sim.World.Buildings.items[ws].Hp;
            G.Run(sim, 20 * 2);
            Assert.Equal(hp, sim.World.Buildings.items[ws].Hp, 1);
            Assert.DoesNotContain(sim.State.Burning, x => x.Thing == 1);
        }

        [Fact]
        public void A_colossus_held_still_for_three_seconds_goes_for_the_nearest_building_toward_the_core()
        {
            var sim = Sim();
            var start = new Vec2(19, 20);
            var ahead = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 4, 2), 0));           // on the core's side of it
            var behind = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(18, 24, 2), 0));         // nearer, but behind it
            Assert.True(ahead.Ok, ahead.ToString());
            Assert.True(behind.Ok, behind.ToString());
            int colossus = Spawn(sim, "skull_colossus", start);
            for (int t = 0; t < 20 * 2; t++) { G.Run(sim, 1); int s0 = Slot(sim, colossus); sim.World.Enemies.x[s0] = start.x; sim.World.Enemies.y[s0] = start.y; }
            Assert.Equal(0, sim.World.Enemies.chaseId[Slot(sim, colossus)]);                       // 2 s still: not yet
            for (int t = 0; t < 20 * 2; t++) { G.Run(sim, 1); int s0 = Slot(sim, colossus); sim.World.Enemies.x[s0] = start.x; sim.World.Enemies.y[s0] = start.y; }
            Assert.Equal(ahead.Id, sim.World.Enemies.chaseId[Slot(sim, colossus)]);
        }

        [Fact]
        public void A_colossus_with_nothing_ahead_held_still_goes_straight_for_the_core()
        {
            var sim = Sim();
            var start = new Vec2(19, 20);
            int colossus = Spawn(sim, "skull_colossus", start);
            for (int t = 0; t < 20 * 4; t++) { G.Run(sim, 1); int s0 = Slot(sim, colossus); sim.World.Enemies.x[s0] = start.x; sim.World.Enemies.y[s0] = start.y; }
            Assert.Equal(sim.World.GoalId, sim.World.Enemies.chaseId[Slot(sim, colossus)]);
        }

        [Fact]
        public void A_colossus_walks_into_crush_reach_of_a_building_in_its_road_and_crushes_belts_too()
        {
            var sim = Sim();
            var core = sim.World.GoalPos;
            var start = new Vec2(19, 30);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", sim.SnapBuilding(start + (core - start) * 0.5f, 2), 0)); // half way along its road
            Assert.True(tower.Ok, tower.ToString());
            var mid = start + (core - start) * 0.25f;
            var belt = sim.Apply(new PlaceBelt(L(sim.SnapBuilding(mid + new Vec2(-3, 0), 1), sim.SnapBuilding(mid + new Vec2(3, 0), 1))));
            Assert.True(belt.Ok, belt.ToString());
            int colossus = Spawn(sim, "skull_colossus", start);
            var seen = new List<SimEvent>();
            for (int t = 0; t < 20 * 90 && !seen.Any(e => e.Type == CoreEvents.BuildingDestroyed && e.Id == tower.Id); t++) seen.AddRange(G.Run(sim, 1));
            Assert.Contains(seen, e => e.Type == CoreEvents.GroundCrushed && e.Id == colossus);
            Assert.Contains(seen, e => e.Type == CoreEvents.BeltDestroyed);                          // the belt across its road went under it
            Assert.True(!sim.World.Buildings.TryResolve(tower.Id, out int ts) || sim.World.Buildings.items[ts].Wrecked, "the tower in its road was crushed");
        }

        [Fact]
        public void The_colossus_crush_kills_every_unit_in_reach_and_breaks_wood()
        {
            var sim = Sim();
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", G.Foot(10, 4, 2), 0));
            Assert.True(tower.Ok, tower.ToString());
            var stone = Walls(sim, new Vec2(14, 3), new Vec2(16, 3), "stone");
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(15, 6), 3)).Ok);         // in reach (3 m)
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(15, 12), 1)).Ok);        // out of it
            int units = sim.World.Units.Count;
            int colossus = Spawn(sim, "test_colossus", new Vec2(14, 5));
            var first = G.Run(sim, 2);
            var crush = first.Single(e => e.Type == CoreEvents.GroundCrushed);
            Assert.Equal(colossus, crush.Id);
            Assert.Equal(3, crush.Kind);
            Assert.Equal(3f, crush.Amount);
            Assert.Equal(3, first.Count(e => e.Type == CoreEvents.Died && e.Other == 2));
            Assert.Equal(units - 3, sim.World.Units.Count);
            Assert.True(sim.World.Buildings.TryResolve(tower.Id, out int ts) && sim.World.Buildings.items[ts].Wrecked);   // a wooden tower: gone
            foreach (int id in stone) { Assert.True(sim.World.Walls.TryResolve(id, out int ws)); Assert.Equal(600f, sim.World.Walls.items[ws].Hp, 0); } // stone: half
            Assert.DoesNotContain(G.Run(sim, 20 * 7), e => e.Type == CoreEvents.GroundCrushed);  // the next waits its 8 s
            Assert.Contains(G.Run(sim, 20 * 2), e => e.Type == CoreEvents.GroundCrushed);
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

        [Fact]
        public void A_wall_shields_the_one_behind_it_from_a_plain_blow_but_not_through_a_gap()
        {
            foreach (bool gap in new[] { false, true })
            {
                var sim = Sim();
                var walls = gap ? Walls(sim, new Vec2(14, 12), new Vec2(18, 12), "palisade").Concat(Walls(sim, new Vec2(20, 12), new Vec2(24, 12), "palisade")).ToList()
                                : Walls(sim, new Vec2(14, 12), new Vec2(24, 12), "palisade");
                Assert.True(sim.Apply(new DebugSpawnUnit("knight", new Vec2(19, 11.5f), 1)).Ok);   // just south of the line
                var u = sim.World.Units;
                int knight = 0;
                for (int i = 0; i < u.High; i++) if (u.IsAlive(i) && !u.Special[i]) knight = u.IdOf(i);
                u.TryResolve(knight, out int ks);
                float full = u.Hp[ks];
                int brute = Spawn(sim, "test_brute", new Vec2(19, 12.6f));                         // just north of it
                G.Run(sim, 20 * 4);
                Assert.True(u.TryResolve(knight, out ks), "the knight is alive");
                float wallHp = walls.Sum(id => sim.World.Walls.TryResolve(id, out int ws) ? sim.World.Walls.items[ws].Hp : 0f);
                float wallFull = walls.Sum(id => sim.World.Walls.TryResolve(id, out int ws) ? sim.World.Walls.items[ws].MaxHp : 0f);
                if (!gap)
                {
                    Assert.Equal(full, u.Hp[ks]);                                                    // the wall took it
                    Assert.True(wallHp < wallFull, "the blows landed on the wall");
                }
                else Assert.True(u.Hp[ks] < full, "through the gap the blows land on him");
            }
        }
    }
}
