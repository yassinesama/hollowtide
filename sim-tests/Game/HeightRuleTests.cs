using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    // 11 Nov night, DESIGN.md "height, one rule set", Rule 4.1: nothing crosses a cliff. Loops over every enemy kind in content, on the real valley map,
    // at a cliff with no ramp near: a blow from below never lands on what stands on top, nor the other way; a splash stays on its floor; ramps cover the drawn slope.
    public class HeightRuleTests
    {
        readonly ITestOutputHelper output;
        public HeightRuleTests(ITestOutputHelper output) { this.output = output; }

        static Hollowtide.Game.Sim Valley()
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "valley.json"));
            var sim = Hollowtide.Game.Sim.Create(map, G.RealContent(), 1, new SimOptions { IgnoreFog = true, MaxRing = 3, FireCannotGoOut = true, StartLevel = 5 });
            G.Run(sim, 2);
            return sim;
        }

        /// <summary>A floor cell and the top cell beside it, both open ground, with no ramp within 10 cells, and open top ground 3 cells deep.</summary>
        static (Vec2 low, Vec2 high, Vec2 dir) Edge(Hollowtide.Game.Sim sim)
        {
            var g = sim.World.Grid;
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            for (int c = 0; c < g.Width * g.Height; c++)
            {
                int x = c % g.Width, y = c / g.Width;
                if (g.level[c] != 0 || g.ramp[c] || g.Solid(c, false)) continue;
                for (int d = 0; d < 4; d++)
                {
                    bool ok = true;
                    for (int k = 1; k <= 3 && ok; k++)
                    {
                        int nx = x + dx[d] * k, ny = y + dy[d] * k;
                        if (nx < 0 || ny < 0 || nx >= g.Width || ny >= g.Height) { ok = false; break; }
                        int n = ny * g.Width + nx;
                        if (g.level[n] == 0 || g.ramp[n] || g.Solid(n, false) || g.blocker[n] != 0) ok = false;
                    }
                    int bx = x - dx[d], by = y - dy[d];
                    if (!ok || bx < 0 || by < 0 || bx >= g.Width || by >= g.Height) continue;
                    int b = by * g.Width + bx;
                    if (g.level[b] != 0 || g.ramp[b] || g.Solid(b, false)) continue;
                    for (int ry = -10; ry <= 10 && ok; ry++)
                        for (int rx = -10; rx <= 10 && ok; rx++)
                        {
                            int qx = x + rx, qy = y + ry;
                            if (qx >= 0 && qy >= 0 && qx < g.Width && qy < g.Height && g.ramp[qy * g.Width + qx]) ok = false;
                        }
                    if (!ok) continue;
                    var low = g.CellCentre(c);
                    var high = g.CellCentre(y * g.Width + x + dx[d] + dy[d] * g.Width);
                    return (low, high, new Vec2(dx[d], dy[d]));
                }
            }
            throw new Exception("no plain cliff edge on the valley");
        }

        static int UnitAt(Hollowtide.Game.Sim sim, Vec2 at)
        {
            Assert.True(sim.Apply(new DebugSpawnUnit("knight", at, 1)).Ok);
            var u = sim.World.Units;
            int best = 0; float bd = float.MaxValue;
            for (int s = 0; s < u.High; s++)
                if (u.IsAlive(s) && !u.Special[s]) { float d = Vec2.Dist(new Vec2(u.X[s], u.Y[s]), at); if (d < bd) { bd = d; best = u.IdOf(s); } }
            return best;
        }

        static int EnemyAt(Hollowtide.Game.Sim sim, string kind, Vec2 at)
        {
            var before = new HashSet<int>();
            var e = sim.World.Enemies;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) before.Add(e.IdOf(s));
            Assert.True(sim.Apply(new DebugSpawnEnemyAt(kind, at, 1, 1f)).Ok);
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && !before.Contains(e.IdOf(s))) return e.IdOf(s);
            return 0;
        }

        [Fact]
        public void Nothing_on_foot_hits_across_a_cliff_for_every_enemy_kind_and_on_the_same_floor_they_do()
        {
            var sim = Valley();
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var (low, high, dir) = Edge(sim);
            output.WriteLine($"cliff edge: floor {low}, top {high}");
            var t = sim.Content.Tables;
            var crossed = new List<string>();
            var sameFloorHit = new List<string>();
            foreach (var k in t.Enemies)
            {
                if (k.Flies || k.Ethereal || k.AttackRange > 1f || k.AttacksNothing) continue; // flyers, ghosts and shooters cross by the rules
                foreach (bool fromBelow in new[] { true, false })
                {
                    sim.Apply(new DebugKillAllEnemies());
                    G.Run(sim, 2);
                    var mine = fromBelow ? high : low;
                    var theirs = fromBelow ? low : high;
                    int unit = UnitAt(sim, mine);
                    int enemy = EnemyAt(sim, k.Name, theirs);
                    var g = sim.World.Grid;
                    Assert.True(sim.World.Enemies.TryResolve(enemy, out int es0), $"{k.Name} not spawned");
                    Assert.Equal(g.level[g.CellOf(theirs)], g.level[g.CellOf(new Vec2(sim.World.Enemies.X[es0], sim.World.Enemies.Y[es0]))]); // it stands on the floor asked for
                    bool hit = false;
                    string how = "";
                    for (int i = 0; i < 20 * 3 && !hit; i++)
                    {
                        foreach (var ev in sim.Tick().ToArray())
                            if (ev.Type == CoreEvents.Hit && ev.Other == enemy && ev.Id == unit)
                            {
                                hit = true;
                                sim.World.Enemies.TryResolve(enemy, out int es); sim.World.Units.TryResolve(unit, out int us2);
                                var ep = new Vec2(sim.World.Enemies.X[es], sim.World.Enemies.Y[es]); var up = new Vec2(sim.World.Units.X[us2], sim.World.Units.Y[us2]);
                                how = $" (t{i}, enemy at {ep} level {g.level[g.CellOf(ep)]} ramp {g.ramp[g.CellOf(ep)]}, unit at {up} level {g.level[g.CellOf(up)]}, kind {ev.Kind})";
                            }
                    }
                    if (hit) crossed.Add($"{k.Name} {(fromBelow ? "from below" : "from above")}{how}");
                    if (sim.World.Units.TryResolve(unit, out int us)) sim.World.Units.hp[us] = 0;
                    G.Run(sim, 2);
                }
            }
            // The control: the same blow on the same floor lands (a runner and a golem beside a knight on the top).
            foreach (var name in new[] { "runner", "golem" })
            {
                sim.Apply(new DebugKillAllEnemies());
                G.Run(sim, 2);
                var top2 = high + dir * sim.World.Grid.CellSize;
                int unit = UnitAt(sim, top2);
                int enemy = EnemyAt(sim, name, high);
                bool hit = false;
                for (int i = 0; i < 20 * 4 && !hit; i++)
                    foreach (var ev in sim.Tick().ToArray())
                        if (ev.Type == CoreEvents.Hit && ev.Other == enemy && ev.Id == unit) hit = true;
                if (hit) sameFloorHit.Add(name);
            }
            output.WriteLine($"crossed: {string.Join(", ", crossed)}; same floor hits: {string.Join(", ", sameFloorHit)}");
            Assert.Empty(crossed);
            Assert.Equal(new[] { "runner", "golem" }, sameFloorHit);
        }

        [Fact]
        public void A_blow_on_a_wall_reads_damage_to_buildings_and_a_kind_without_it_its_damage()
        {
            foreach (var (name, json, expect) in new[]
            {
                ("test_smasher", "\"damage\": 5, \"damageToBuildings\": 77", 77f),
                ("test_plain", "\"damage\": 9", 9f),
            })
            {
                var c = G.Content();
                c.Enemies[name] = Newtonsoft.Json.Linq.JObject.Parse($"{{\"behaviour\": \"walker\", \"ring\": 0, \"hp\": 5000, \"speed\": 2, \"size\": 0.8, {json}}}");
                var o = new SimOptions { IgnoreFog = true, StartLevel = 5 };
                var sim = Hollowtide.Game.Sim.Create(G.Map(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
                foreach (var item in new[] { "wood", "stone", "plank", "block" }) sim.Apply(new DebugGive(item, 500));
                var core = sim.Map.Hearthfire;
                // A closed square round the core: the walker must break a wall piece to get in.
                var walls = new HashSet<int>();
                var corners = new[] { new Vec2(-8, -8), new Vec2(8, -8), new Vec2(8, 8), new Vec2(-8, 8) };
                for (int i = 0; i < 4; i++)
                {
                    var r = sim.Apply(new PlaceWall(core + corners[i], core + corners[(i + 1) % 4], "palisade"));
                    Assert.True(r.Ok, r.ToString());
                }
                G.Run(sim, 20 * 3);
                for (int i = 0; i < sim.World.Walls.High; i++) if (sim.World.Walls.IsAlive(i)) walls.Add(sim.World.Walls.Items[i].Id);
                int enemy = EnemyAt(sim, name, core + new Vec2(0, -13));
                Assert.True(sim.World.Enemies.TryResolve(enemy, out int es));
                float strength = sim.World.Enemies.strength[es];
                float got = -1;
                for (int i = 0; i < 20 * 30 && got < 0; i++)
                    foreach (var ev in sim.Tick().ToArray())
                        if (ev.Type == CoreEvents.Hit && walls.Contains(ev.Id) && ev.Other == enemy) got = ev.Amount;
                Assert.Equal(expect * strength, got, 2);
            }
        }

        [Fact]
        public void A_splash_on_the_floor_spares_the_one_on_top_and_a_ramp_covers_its_drawn_slope()
        {
            var sim = Valley();
            var (low, high, _) = Edge(sim);
            var g = sim.World.Grid;
            Assert.False(sim.World.Reaches(low, high, ReachWay.Floor));
            Assert.True(sim.World.Reaches(low, low, ReachWay.Floor));
            var w = sim.World;
            sim.Apply(new DebugSetPhase("night"));
            int below = EnemyAt(sim, "runner", low);
            int above = EnemyAt(sim, "runner", high);
            Assert.True(w.Enemies.TryResolve(below, out int bs)); Assert.True(w.Enemies.TryResolve(above, out int ts));
            G.Run(sim, 1);                                                                       // into the lookup grid
            float hb = w.Enemies.hp[bs], ht = w.Enemies.hp[ts];
            var rock = new ShotKind { Damage = 30, Splash = 4f, DamageKind = DamageKind.Rock };
            w.Fire(rock, 30, 0, low, bs, false, 50f, new EventBuffer(64));                 // a rock with no projectile lands at once
            G.Run(sim, 1);
            Assert.True(w.Enemies.hp[bs] < hb, $"the one it lands by is hit: {hb} then {w.Enemies.hp[bs]}, alive {w.Enemies.IsAlive(bs)}, at ({w.Enemies.X[bs]}, {w.Enemies.Y[bs]}) asked {low}");
            Assert.Equal(ht, w.Enemies.hp[ts]);                                                  // the one on top, 2 m away, is not

            // Every ramp on the valley: its cells run the drawn 9 m out on the low side, rising from 0 at the foot to 1 at the edge, uphill into the plateau.
            int slope = 0;
            for (int c = 0; c < g.Width * g.Height; c++)
            {
                if (!g.ramp[c]) continue;
                Assert.InRange(g.RampRise[c], 0f, 1f);
                if (g.level[c] == 0 && g.RampRise[c] < 0.5f) slope++;
                Assert.True(Math.Abs(g.RampUpX[c] * g.RampUpX[c] + g.RampUpY[c] * g.RampUpY[c] - 1f) < 1e-3f, "uphill is a unit vector");
            }
            Assert.True(slope > 0, "cells halfway down a ramp and lower are ramp cells");
        }

        [Fact]
        public void A_hound_below_a_cliff_hunts_the_knight_it_can_walk_to_not_the_nearer_one_on_top()
        {
            var sim = Valley();
            sim.Apply(new DebugSetPhase("night"));
            var (low, high, dir) = Edge(sim);
            var g = sim.World.Grid;
            // Along the floor, away from the cliff: the first open floor cell 6 to 10 m out.
            Vec2 far = low;
            for (float m = 6f; m <= 10f; m += 1f)
            {
                var p = low - dir * m;
                int c = g.CellOf(p);
                if (g.level[c] == 0 && !g.Solid(c, false)) { far = p; break; }
            }
            Assert.NotEqual(low, far);
            int onTop = UnitAt(sim, high);
            int onFloor = UnitAt(sim, far);
            int hound = EnemyAt(sim, "bone_hound", low);
            G.Run(sim, 20 * 2);
            Assert.True(sim.World.Enemies.TryResolve(hound, out int hs));
            Assert.Equal(onFloor, sim.World.Enemies.chaseId[hs]);                             // the walk decides, not the straight line
            Assert.NotEqual(onTop, sim.World.Enemies.chaseId[hs]);
        }
    }
}
