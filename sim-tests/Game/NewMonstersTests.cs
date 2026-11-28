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

        /// <summary>
        /// The test content with a "test_rat": the runner's row going for stocks, eating two items a blow, running past towers, over every
        /// wall and up cliffs; and the storehouse as it ships (one kind, its own stock), not the tests' endless sink.
        /// </summary>
        static ContentSet RatContent()
        {
            var c = G.Content();
            var row = (JObject)c.Enemies["runner"]!.DeepClone();
            row["targets"] = "stocks";
            row["eats"] = new JObject { ["itemsPerBlow"] = 2 };
            row["ignoresTowers"] = true;
            row["climbs"] = true;
            row["leapsWallLevel"] = 9;
            row["leapSeconds"] = 1;
            c.Enemies["test_rat"] = row;
            var store = (JObject)c.Buildings["storehouse"]!; store["tiles"] = 2; store["storeMax"] = 60; store["itemsPerSecond"] = 1; store.Remove("tiers");
            return c;
        }

        static Hollowtide.Game.Sim Make(ContentSet c, int rules = World.RulesNow, MapData? map = null)
        {
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = 5; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(map ?? G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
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

        sealed class Raid { public readonly System.Collections.Generic.List<int> headed = new(); public readonly System.Collections.Generic.Dictionary<int, int> eaten = new(); public int store, mill, camp, storeLeft, stoneLost; }

        /// <summary>
        /// A rat let loose at night 30 m north of the fire: a storehouse holding 6 stone inside a stone wall ring, a sawmill holding 4 wood, a
        /// lumber camp by the trees, all too strong to break. Two minutes; where it ran (RaidHeading) and what it ate (StockEaten) where.
        /// </summary>
        Raid RatRaid(int rules = World.RulesNow)
        {
            var sim = Make(RatContent(), rules, G.Map());
            var w = sim.World;
            var h = sim.State.Hearthfire.Pos;
            int stone = sim.State.ItemIndex("stone"), wood = sim.State.ItemIndex("wood");
            var store = sim.Apply(new PlaceBuilding("storehouse", sim.SnapBuilding(h + new Vec2(-14, -6), 2), 0));
            Assert.True(store.Ok, store.ToString());
            var fill = sim.Apply(new DebugFillStore(store.Id, "stone", 6)); Assert.True(fill.Ok, fill.ToString());
            float r = 3.5f; var sp = sim.State.Buildings.Items[Slot(w, store.Id)].Pos;
            var ps = new[] { sp + new Vec2(-r, r), sp + new Vec2(r, r), sp + new Vec2(r, -r), sp + new Vec2(-r, -r), sp + new Vec2(-r, r) };
            for (int i = 0; i + 1 < ps.Length; i++) sim.Apply(new PlaceWall(ps[i], ps[i + 1], "stone"));
            Result mill = default!; foreach (var off in new[] { new Vec2(12, -8), new Vec2(12, 8), new Vec2(-12, 10), new Vec2(8, -14), new Vec2(16, 0), new Vec2(0, -16) }) { mill = sim.Apply(new PlaceBuilding("sawmill", sim.SnapBuilding(h + off, 3), 0)); if (mill.Ok) break; }
            Assert.True(mill.Ok, mill.ToString());
            int camp = 0;
            var trees = sim.Map.Nodes.Where(n => n.Kind == "woods").OrderBy(n => Vec2.Dist(n.Pos, h)).ToList();
            foreach (var t in trees) { foreach (var off in new[] { new Vec2(3, 0), new Vec2(-3, 0), new Vec2(0, 3), new Vec2(0, -3) }) { var c = sim.Apply(new PlaceBuilding("lumber_camp", sim.SnapBuilding(t.Pos + off, 2), 0)); if (c.Ok) { camp = c.Id; break; } } if (camp != 0) break; }
            Assert.True(camp != 0, "a lumber camp stands by the trees");
            G.Run(sim, Ticks * 2);
            for (int b = 0; b < w.Buildings.High; b++) if (w.Buildings.IsAlive(b)) { w.Buildings.items[b].Hp = w.Buildings.items[b].MaxHp = 1e6f; }
            ref Building m = ref w.Buildings.items[Slot(w, mill.Id)];
            System.Array.Clear(m.Stock, 0, m.Stock.Length); System.Array.Clear(m.Out, 0, m.Out.Length); m.OutTotal = 0; m.Stock[wood] = 4; m.StockTotal = 4;
            ref Building cb = ref w.Buildings.items[Slot(w, camp)]; System.Array.Clear(cb.Out, 0, cb.Out.Length); cb.Out[wood] = 3; cb.OutTotal = 3;   // the camp holds a little wood: the last meal
            int stoneBefore = sim.World.PileOf(stone);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int rat = w.SpawnEnemy(sim.Content.Tables.FindEnemy("test_rat"), h + new Vec2(0, 30), -1);
            w.Enemies.TryResolve(rat, out int rs); w.Enemies.hp[rs] = w.Enemies.maxHp[rs] = 1e6f;
            var run = new Raid { store = store.Id, mill = mill.Id, camp = camp };
            for (int tick = 0; tick < Ticks * 120; tick++)
            {
                // the mill makes nothing meanwhile: its wood stays a meal, not a plank
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Id != rat) continue;
                    if (ev.Type == CoreEvents.RaidHeading) run.headed.Add(ev.Other);
                    if (ev.Type == CoreEvents.StockEaten) run.eaten[ev.Other] = (run.eaten.TryGetValue(ev.Other, out int n) ? n : 0) + (int)ev.Amount;
                }
                if (run.headed.Contains(camp)) break;
            }
            run.storeLeft = w.Buildings.items[Slot(w, store.Id)].StockTotal;
            run.stoneLost = stoneBefore - sim.World.PileOf(stone);
            output.WriteLine($"rules {rules}: ran for {string.Join(", ", run.headed.Select(id => id == store.Id ? "store" : id == mill.Id ? "mill" : id == camp ? "camp" : id.ToString()))}; ate {string.Join(", ", run.eaten.Select(kv => (kv.Key == store.Id ? "store" : kv.Key == mill.Id ? "mill" : kv.Key.ToString()) + " " + kv.Value))}; store left {run.storeLeft}, stone lost {run.stoneLost}");
            return run;
        }

        static int Slot(World w, int id) { Assert.True(w.Buildings.TryResolve(id, out int s)); return s; }

        [Fact]
        public void The_rat_climbs_into_the_walled_store_eats_it_then_the_mill_then_goes_for_the_gatherer()
        {
            var run = RatRaid();
            Assert.True(run.headed.Count >= 3, "it ran for three places");
            Assert.Equal(run.store, run.headed[0]);
            Assert.Equal(6, run.eaten.TryGetValue(run.store, out int s) ? s : 0);
            Assert.Equal(0, run.storeLeft);
            Assert.Equal(6, run.stoneLost);   // a storehouse's stock is part of the pile: eaten, it is gone from it
            Assert.Equal(run.mill, run.headed[1]);
            Assert.True(run.eaten.TryGetValue(run.mill, out int m) && m >= 2, "it eats at the mill");
            Assert.Equal(run.camp, run.headed[2]);

            var before = RatRaid(World.RulesNewMonsters - 1);
            Assert.Empty(before.headed);
            Assert.Empty(before.eaten);
        }

        /// <summary>
        /// The test content with a "test_drummer" (the runner's row at 2.5 a second beating a drum 8 tiles round: speed and hits times 1.3,
        /// the shield line 2.5 tiles ahead, a beat a second) and a "test_shield" (the runner's row with a front shield, 2 a second).
        /// </summary>
        static ContentSet DrumContent()
        {
            var c = G.Content();
            var drummer = (JObject)c.Enemies["runner"]!.DeepClone();
            drummer["speed"] = 2.5;
            drummer["drum"] = new JObject { ["radiusTiles"] = 8, ["speedScale"] = 1.3, ["damageScale"] = 1.3, ["beatSeconds"] = 1, ["frontTiles"] = 2.5 };
            c.Enemies["test_drummer"] = drummer;
            var shield = (JObject)c.Enemies["runner"]!.DeepClone();
            shield["speed"] = 2;
            shield["size"] = 1.2;
            shield["shield"] = new JObject { ["arcDegrees"] = 180, ["blocks"] = new JArray("physical", "pierce"), ["frontTakes"] = 0.25, ["backTakes"] = 1 };
            c.Enemies["test_shield"] = shield;
            return c;
        }

        sealed class March { public float[] paces = new float[0]; public float shieldAhead, othersAhead, othersMost, hitScale, wallScale; public int beats; public float runnerPace, shieldPace; }

        /// <summary>
        /// A drummer 90 m north of the fire, three shielders 4 m behind it, five runners 2.5 m in front, close together, all walking south at the fire at night
        /// (nothing built, too strong to die). After 30 s: each one's pace over the last 4 s, how far ahead (towards the fire) the shielders
        /// and the rest stand, a runner's blow beside the drum against one far off, and the beats heard.
        /// </summary>
        March Drum(int rules = World.RulesNow)
        {
            var c = DrumContent();
            var sim = Make(c, rules);
            var w = sim.World; var t = sim.Content.Tables;
            var h = sim.State.Hearthfire.Pos;
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var ids = new System.Collections.Generic.List<int>();
            int drummer = w.SpawnEnemy(t.FindEnemy("test_drummer"), h + new Vec2(0, 90), -1); ids.Add(drummer);
            var shields = new[] { -3f, 0f, 3f }.Select(x => w.SpawnEnemy(t.FindEnemy("test_shield"), h + new Vec2(x, 94), -1)).ToList(); ids.AddRange(shields);
            var runners = new[] { -2f, -1f, 0f, 1f, 2f }.Select(x => w.SpawnEnemy(t.FindEnemy("runner"), h + new Vec2(x, 87.5f), -1)).ToList(); ids.AddRange(runners);
            int lone = w.SpawnEnemy(t.FindEnemy("runner"), h + new Vec2(60, 90), -1);
            foreach (var id in ids.Append(lone)) { w.Enemies.TryResolve(id, out int s); w.Enemies.hp[s] = w.Enemies.maxHp[s] = 1e6f; }
            var run = new March();
            var at16 = new System.Collections.Generic.Dictionary<int, Vec2>();
            for (int tick = 0; tick < Ticks * 30; tick++)
            {
                foreach (var ev in sim.Tick().ToArray()) if (ev.Type == CoreEvents.DrumBeat && ev.Id == drummer) run.beats++;
                if (tick == Ticks * 26 - 1) foreach (var id in ids) { w.Enemies.TryResolve(id, out int s); at16[id] = new Vec2(w.Enemies.x[s], w.Enemies.y[s]); }
            }
            Vec2 Pos(int id) { Assert.True(w.Enemies.TryResolve(id, out int s), "alive"); return new Vec2(w.Enemies.x[s], w.Enemies.y[s]); }
            run.paces = ids.Select(id => Vec2.Dist(Pos(id), at16[id]) / 4f).ToArray();
            float Ahead(int id) => -(Pos(id).y - Pos(drummer).y);   // south, towards the fire
            run.shieldAhead = shields.Average(Ahead);
            run.othersAhead = runners.Average(Ahead); run.othersMost = runners.Max(Ahead);
            w.Enemies.TryResolve(runners[2], out int near); w.Enemies.TryResolve(lone, out int far);
            run.hitScale = w.EnemyDamage(near, 10f) / w.EnemyDamage(far, 10f);
            var runner = t.Enemies[t.FindEnemy("runner")];
            run.wallScale = w.WallHit(near, runner, 0) / w.WallHit(far, runner, 0);   // FTT-237 (Codex): a blow on a wall too
            run.runnerPace = t.Enemies[t.FindEnemy("runner")].Speed; run.shieldPace = t.Enemies[t.FindEnemy("test_shield")].Speed;
            output.WriteLine($"rules {rules}: paces {string.Join(" ", run.paces.Select(p => p.ToString("0.00")))} (drummer, 3 shields, 5 runners); shields ahead {run.shieldAhead:0.0} m, runners {run.othersAhead:0.0} m on average, at most {run.othersMost:0.0} m; hit x{run.hitScale:0.00}, on a wall x{run.wallScale:0.00}; beats {run.beats}");
            return run;
        }

        [Fact]
        public void The_drum_pack_walks_at_the_shield_pace_plus_30_percent_shields_in_front_and_hits_harder()
        {
            var run = Drum();
            float pace = run.shieldPace * 1.3f;
            foreach (var p in run.paces) Assert.InRange(p, pace * 0.9f, pace * 1.1f);
            Assert.True(run.shieldAhead > run.othersAhead + 1f, $"the shields walk in front ({run.shieldAhead:0.0} m ahead of the drummer) of the runners ({run.othersAhead:0.0} m on average)");
            Assert.Equal(1.3f, run.hitScale, 2);
            Assert.Equal(1.3f, run.wallScale, 2);
            Assert.InRange(run.beats, 28, 31);

            var before = Drum(World.RulesNewMonsters - 1);
            Assert.True(before.othersAhead > 10f, "before rules 133 the runners ran off ahead at their own pace");
            Assert.Equal(1f, before.hitScale, 2);
            Assert.Equal(1f, before.wallScale, 2);
            Assert.Equal(0, before.beats);
        }

        /// <summary>
        /// FTT-237 (Codex on build 10): an ox in a drum pack, in front of the shield line, charging a wall piece 10 m ahead of it (all 27 to 44 m north of the fire), runs at the
        /// piece; the pack's formation (which sends anyone in front of the shields back beside the drummer) steers walkers, not a charge.
        /// </summary>
        [Fact]
        public void An_ox_charging_in_front_of_the_drum_shields_runs_at_its_mark_not_back_to_the_drummer()
        {
            var sim = Make(DrumContent());
            var w = sim.World; var t = sim.Content.Tables;
            var h = sim.State.Hearthfire.Pos;
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            var wall = sim.Apply(new PlaceWall(h + new Vec2(-3, 27), h + new Vec2(3, 27), "stone"));
            Assert.True(wall.Ok, wall.ToString());
            w.SpawnEnemy(t.FindEnemy("test_drummer"), h + new Vec2(0, 40), -1);
            foreach (var x in new[] { -3f, 0f, 3f }) w.SpawnEnemy(t.FindEnemy("test_shield"), h + new Vec2(x, 44), -1);
            int ox = w.SpawnEnemy(t.FindEnemy("rift_ox"), h + new Vec2(0, 37), -1);
            int piece = 0;
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s) && System.Math.Abs(w.Walls.items[s].From.y - (h.y + 27)) < 1f) piece = w.Walls.items[s].Id;
            Assert.True(piece != 0, "the wall piece stands");
            Assert.True(w.Enemies.TryResolve(ox, out int os));
            var e = w.Enemies; var k = t.Enemies[e.kind[os]];
            var pos = new Vec2(e.x[os], e.y[os]);
            e.chargeWall[os] = piece; e.leapToX[os] = h.x; e.leapToY[os] = h.y + 27; e.chargeLeft[os] = 5f;
            w.StepCharge(os, k, pos, new EventBuffer(64));
            output.WriteLine($"ox from y {pos.y - h.y:0.00} to {e.y[os] - h.y:0.00} (the mark at 27, the drummer at 40)");
            Assert.True(e.y[os] < pos.y - 0.1f, "the charge runs south at the wall, not back north to the drummer");
        }

        /// <summary>FTT-237 (Codex on build 10): the hero's sword is physical, so it passes through a wraith: no hurt and no stagger either.</summary>
        [Fact]
        public void The_heros_sword_passes_through_a_wraith_and_does_not_stagger_it()
        {
            var sim = Make(WraithContent());
            var w = sim.World;
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new HeroToggleWeapon()).Ok);
            sim.Tick();
            Assert.Equal(Weapon.Sword, sim.State.Hero.Weapon);
            if (w.SwordStaggerSeconds <= 0f) w.SwordStaggerSeconds = 0.5f;
            var stand = sim.State.Hearthfire.Pos + new Vec2(0, 12);
            sim.Apply(new HeroMove(stand));
            for (int i = 0; i < 40; i++) sim.Tick();
            int id = w.SpawnEnemy(sim.Content.Tables.FindEnemy("test_wraith"), sim.State.Hero.Pos + new Vec2(0, 2), -1);
            int passed = 0, staggered = 0;
            for (int i = 0; i < Ticks * 6; i++)
                foreach (var ev in sim.Tick().ToArray())
                {
                    if (ev.Id != id) continue;
                    if (ev.Type == CoreEvents.PassedThrough) passed++;
                    if (ev.Type == CoreEvents.Staggered) staggered++;
                }
            output.WriteLine($"sword swings through it {passed}, staggers {staggered}");
            Assert.True(passed > 0, "the hero swung at it (else the test proves nothing)");
            Assert.Equal(0, staggered);
        }
    }
}
