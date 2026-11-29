#nullable enable
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;
using Xunit.Abstractions;
using static Hollowtide.Sim.Tests.Game.GarrisonTests;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// FTT-323, slice 2 of the barracks garrison (his words, 26 Nov: "Day: they stay inside. Dusk: they come out and roam close. Night: when a
    /// monster enters a perimeter around the barracks they go out and attack the monster closest to their own barracks; simple AI"). The ring's
    /// numbers are the barracks row's: alertTiles 14, leashTiles 18, strollTiles 4, warriorsPerMonster 3 (GarrisonTests.Content).
    /// </summary>
    public class GarrisonNightTests
    {
        readonly ITestOutputHelper output;
        public GarrisonNightTests(ITestOutputHelper o) { output = o; }

        const float Alert = 14f, Leash = 18f, Stroll = 4f;

        /// <summary>A level 2 game with a barracks 30 m east of the fire holding this many warriors (no archers wanted), made by day; no waves.</summary>
        internal static (Hollowtide.Game.Sim sim, int id) WithWarriors(int warriors, ContentSet? c = null)
        {
            var sim = GarrisonTests.Game(2, c);
            var (x, y) = OpenSpot(sim);
            int id = Barracks(sim, x, y);
            Assert.True(Want(sim, id, "warrior", warriors).Ok);
            Assert.True(Want(sim, id, "archer", 0).Ok);
            for (int t = 0; t < 20 * 11 * warriors + 40; t++) { if (t % 20 == 0) Feed(sim, id, "wood", 20); sim.Tick(); }
            Assert.Equal(warriors, Made(sim, id, "warrior"));
            return (sim, id);
        }

        /// <summary>The first tile, going out from the fire, where a barracks may stand with open map 32 m round it (the ring and the leash fit).</summary>
        internal static (int x, int y) OpenSpot(Hollowtide.Game.Sim sim)
        {
            var h = sim.State.Hearthfire.Pos;
            var g = sim.World.Grid;
            for (int r = 16; r <= 80; r += 4)
                for (int a = 0; a < 16; a++)
                {
                    float ang = a * (float)System.Math.PI / 8f;
                    int x = (int)(h.x + r * System.Math.Cos(ang)), y = (int)(h.y + r * System.Math.Sin(ang));
                    var c = G.Foot(x, y, 3);
                    if (!g.InMap(c + new Vec2(32, 32)) || !g.InMap(c - new Vec2(32, 32))) continue;
                    if (sim.Check(new PlaceBuilding("barracks", c, 0)).Ok) return (x, y);
                }
            throw new Xunit.Sdk.XunitException("no open spot for a barracks");
        }

        static Vec2 Door(Hollowtide.Game.Sim sim, int id)
        {
            Assert.True(sim.World.Buildings.TryResolve(id, out int s));
            return sim.World.Buildings.items[s].Rally;
        }

        static List<int> Out(Hollowtide.Game.Sim sim, int id) => Soldiers(sim, id, "warrior");

        static Vec2 At(Hollowtide.Game.Sim sim, int unitId)
        {
            Assert.True(sim.World.Units.TryResolve(unitId, out int s));
            return new Vec2(sim.World.Units.x[s], sim.World.Units.y[s]);
        }

        static int FocusOf(Hollowtide.Game.Sim sim, int unitId) => sim.World.Units.TryResolve(unitId, out int s) ? sim.World.Units.focus[s] : -1;

        /// <summary>A monster standing still (frozen) with life enough for the whole test; its id.</summary>
        static int Monster(Hollowtide.Game.Sim sim, string kind, Vec2 pos)
        {
            var before = new HashSet<int>();
            var e = sim.World.Enemies;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s)) before.Add(e.IdOf(s));
            Assert.True(sim.Apply(new DebugSpawnEnemyAt(kind, pos, 1, 1f)).Ok);
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && !before.Contains(e.IdOf(s)))
                {
                    e.hp[s] = e.maxHp[s] = 1e7f;
                    e.freezeLeft[s] = 1e6f;
                    return e.IdOf(s);
                }
            throw new Xunit.Sdk.XunitException("no monster came");
        }

        static void MoveMonster(Hollowtide.Game.Sim sim, int id, Vec2 to)
        {
            Assert.True(sim.World.Enemies.TryResolve(id, out int s));
            sim.World.Enemies.x[s] = to.x; sim.World.Enemies.y[s] = to.y;
        }

        [Fact]
        public void By_day_the_soldiers_are_inside_and_come_out_at_full_life()
        {
            var (sim, id) = WithWarriors(2);
            Assert.Empty(Out(sim, id));   // not on the map: nothing can hit them
            var line = Card(sim, id).Garrison[0];
            output.WriteLine($"by day: alive {line.Alive}, inside {line.Inside}, most {line.Most}");
            Assert.Equal((2, 2, 10), (line.Alive, line.Inside, line.Most));

            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            var two = Out(sim, id);
            Assert.Equal(2, two.Count);
            Assert.Equal(0, Card(sim, id).Garrison[0].Inside);
            Assert.True(sim.Apply(new DebugHit(two[0], 50)).Ok);
            G.Run(sim, 2);
            Assert.True(sim.World.Units.TryResolve(two[0], out int hurt) && sim.World.Units.hp[hurt] < sim.World.Units.maxHp[hurt]);

            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            G.Run(sim, 20 * 10);
            Assert.Empty(Out(sim, id));
            Assert.Equal(2, Card(sim, id).Garrison[0].Inside);
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            foreach (int u in Out(sim, id))
            {
                Assert.True(sim.World.Units.TryResolve(u, out int s));
                Assert.Equal(sim.World.Units.maxHp[s], sim.World.Units.hp[s]);
            }
        }

        [Fact]
        public void At_dusk_they_stroll_within_strollTiles_of_the_door_and_at_dawn_they_walk_back_in()
        {
            var (sim, id) = WithWarriors(3);
            var door = Door(sim, id);
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 2);
            var soldiers = Out(sim, id);
            Assert.Equal(3, soldiers.Count);
            var start = soldiers.Select(u => At(sim, u)).ToList();
            float farthest = 0f, walked = 0f;
            for (int t = 0; t < 20 * 20; t++)
            {
                sim.Tick();
                foreach (int u in soldiers) farthest = System.Math.Max(farthest, Vec2.Dist(At(sim, u), door));
            }
            for (int i = 0; i < soldiers.Count; i++) walked = System.Math.Max(walked, Vec2.Dist(At(sim, soldiers[i]), start[i]));
            output.WriteLine($"dusk: farthest from the door {farthest:0.00} m, walked up to {walked:0.00} m");
            Assert.True(farthest <= Stroll + 0.5f);
            Assert.True(walked > 0.5f);   // they stroll, not stand

            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            G.Run(sim, 20 * 6);
            Assert.Empty(Out(sim, id));
            Assert.Equal(3, Card(sim, id).Garrison[0].Inside);
        }

        [Fact]
        public void At_night_a_monster_in_the_ring_sends_them_three_on_each_nearest_first_and_one_outside_is_left_alone()
        {
            var (sim, id) = WithWarriors(6);
            var door = Door(sim, id);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int near = Monster(sim, "runner", door + new Vec2(0, 8)), next = Monster(sim, "runner", door + new Vec2(0, -11)), far = Monster(sim, "runner", door + new Vec2(-Alert - 4, 0));
            G.Run(sim, 4);
            var soldiers = Out(sim, id);
            var on = soldiers.GroupBy(u => FocusOf(sim, u)).ToDictionary(g => g.Key, g => g.Count());
            output.WriteLine("focus: " + string.Join(", ", on.Select(kv => $"{(kv.Key == near ? "near" : kv.Key == next ? "next" : kv.Key == far ? "far" : kv.Key.ToString())} {kv.Value}")));
            Assert.Equal(6, soldiers.Count);
            Assert.Equal(3, on.GetValueOrDefault(near));
            Assert.Equal(3, on.GetValueOrDefault(next));
            Assert.False(on.ContainsKey(far));
            G.Run(sim, 20 * 8);
            Assert.All(Out(sim, id), u => Assert.NotEqual(far, FocusOf(sim, u)));

            // The monster leaves: they chase it, and past 18 m from the door they drop it and walk back.
            MoveMonster(sim, near, door + new Vec2(0, Leash + 12));
            MoveMonster(sim, next, door + new Vec2(0, -(Leash + 12)));
            float farthest = 0f;
            for (int t = 0; t < 20 * 20; t++) { sim.Tick(); foreach (int u in Out(sim, id)) farthest = System.Math.Max(farthest, Vec2.Dist(At(sim, u), door)); }
            output.WriteLine($"leash: farthest {farthest:0.00} m; now within {Out(sim, id).Max(u => Vec2.Dist(At(sim, u), door)):0.00} m, focus {string.Join(",", Out(sim, id).Select(u => FocusOf(sim, u)))}");
            Assert.True(farthest > Alert && farthest <= Leash + 1f);
            Assert.All(Out(sim, id), u => Assert.Equal(0, FocusOf(sim, u)));
            Assert.All(Out(sim, id), u => Assert.True(Vec2.Dist(At(sim, u), door) <= Stroll + 0.5f));
        }

        [Fact]
        public void A_boss_in_the_ring_takes_any_number()
        {
            var (sim, id) = WithWarriors(6);
            var door = Door(sim, id);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int boss = Monster(sim, "bone_hound", door + new Vec2(0, 8));
            G.Run(sim, 4);
            Assert.All(Out(sim, id), u => Assert.Equal(boss, FocusOf(sim, u)));
            Assert.Equal(6, Out(sim, id).Count);
        }

        [Fact]
        public void Soldiers_do_not_count_against_the_unit_cap_do_not_block_the_road_and_take_no_orders()
        {
            var c = Content();
            c.Units["warrior"]!["blocks"] = true;   // even a kind that blocks: a soldier does not
            var (sim, id) = WithWarriors(3, c);
            sim.World.Rules = World.RulesSoldiersBlock - 1;   // FTT-323 as it was: from rules 159 a soldier of a blocking kind blocks again (KnightBlocksTests)
            Assert.True(sim.Apply(new DebugSetPhase("dusk")).Ok);
            G.Run(sim, 20 * 3);
            var soldiers = Out(sim, id);
            Assert.Equal(3, soldiers.Count);
            Assert.Equal(0, sim.World.OrdinaryUnitCount);
            for (int t = 0; t < 20 * 3; t++) sim.Tick();
            output.WriteLine($"blocking units {sim.World.blockingCount}");
            Assert.Equal(0, sim.World.blockingCount);

            var move = sim.Apply(new MoveUnits(new List<int> { soldiers[0] }, Door(sim, id) + new Vec2(10, 0)));
            output.WriteLine("move: " + move);
            Assert.False(move.Ok);
            Assert.Equal(Reasons.Soldier, move.PerUnit![0].Reason);
            Assert.Equal(Reasons.Soldier, sim.Apply(new AttackMove(new List<int> { soldiers[0] }, Door(sim, id) + new Vec2(10, 0))).PerUnit![0].Reason);
            int m = Monster(sim, "runner", Door(sim, id) + new Vec2(Alert + 10, 0));
            Assert.Equal(Reasons.Soldier, sim.Apply(new AttackTarget(new List<int> { soldiers[0] }, m)).PerUnit![0].Reason);

            Assert.True(sim.Apply(new DebugSpawnUnit("warrior", Door(sim, id) + new Vec2(0, 6), 1)).Ok);   // an ordinary one of the same kind still blocks
            G.Run(sim, 20 * 3);
            Assert.Equal(1, sim.World.blockingCount);
        }

        [Fact]
        public void A_barracks_wrecked_at_night_its_soldiers_fight_on_until_dawn_then_are_gone_and_rebuilt_it_starts_empty()
        {
            var (sim, id) = WithWarriors(3);
            var door = Door(sim, id);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            int m = Monster(sim, "runner", door + new Vec2(0, 8));
            G.Run(sim, 4);
            Assert.True(sim.Apply(new DebugHit(id, 1e7f)).Ok);
            G.Run(sim, 4);
            bool ruin = sim.World.Buildings.TryResolve(id, out int bs) && sim.World.Buildings.items[bs].Wrecked;
            output.WriteLine($"barracks hit: {(ruin ? "a ruin" : "gone")}, soldiers out {Out(sim, id).Count}");
            Assert.Equal(3, Out(sim, id).Count);
            G.Run(sim, 20 * 5);
            Assert.Equal(3, Out(sim, id).Count);   // they fight on
            Assert.All(Out(sim, id), u => Assert.Equal(m, FocusOf(sim, u)));

            Assert.True(sim.Apply(new DebugSetPhase("day")).Ok);
            G.Run(sim, 2);
            Assert.Empty(Out(sim, id));   // gone at dawn
            Assert.True(sim.World.soldierOf == null || sim.World.soldierOf.Count == 0);

            int again = ruin ? id : 0;
            if (ruin) Assert.True(sim.Apply(new Rebuild(id)).Ok);
            else { var (x, y) = OpenSpot(sim); again = Barracks(sim, x, y); }
            G.Run(sim, 20 * 10);
            Assert.Equal(0, Made(sim, again, "warrior"));
            Assert.Equal(0, Card(sim, again).Garrison[0].Inside);
        }

        [Fact]
        public void The_nights_figures_count_the_life_taken_off_by_soldiers_towers_and_the_hero_apart()
        {
            var (sim, id) = WithWarriors(3);
            var door = Door(sim, id);
            Result? tower = null;
            foreach (var off in new[] { new Vec2(-6, 0), new Vec2(6, 0), new Vec2(0, 6), new Vec2(0, -6), new Vec2(-6, 6), new Vec2(6, -6), new Vec2(6, 6), new Vec2(-6, -6) })
            {
                var at = sim.SnapBuilding(door + off, 2);
                if (sim.Check(new PlaceBuilding("arrow_tower", at, 0)).Ok) { tower = sim.Apply(new PlaceBuilding("arrow_tower", at, 0)); break; }
            }
            Assert.True(tower != null && tower.Ok, tower?.ToString());
            var tp = sim.World.Buildings.TryResolve(tower!.Id, out int tsl) ? sim.World.Buildings.items[tsl].Pos : door;
            Assert.True(sim.Apply(new DebugKeepHoppers("arrow")).Ok);
            G.Run(sim, 20 * 10);
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.True(sim.Apply(new NightTrials(true)).Ok);   // switched on at night: counted from here
            int m = Monster(sim, "runner", door + (tp - door) * 0.5f + new Vec2(0, 3));
            int hero = sim.heroUnitId;
            Assert.True(sim.World.Units.TryResolve(hero, out int hs));
            int nearHero = Monster(sim, "runner", new Vec2(sim.World.Units.x[hs] + 2, sim.World.Units.y[hs]));
            Assert.True(sim.Apply(new AttackTarget(new List<int> { hero }, nearHero)).Ok);
            G.Run(sim, 20 * 10);
            var r = sim.nightLive!;
            output.WriteLine($"soldiers {r.DamageBySoldiers}, towers {r.DamageByTowers}, hero {r.DamageByHero}, all {r.DamageTotal}; by {string.Join(", ", r.DamageBy.Select(kv => kv.Key + " " + kv.Value))}");
            Assert.True(r.DamageBySoldiers > 0 && r.DamageByTowers > 0 && r.DamageByHero > 0);
            Assert.Equal(r.DamageBy.Where(kv => kv.Key.StartsWith("unit:")).Sum(kv => kv.Value), r.DamageBySoldiers, 1);
            Assert.Equal(r.DamageBy.Where(kv => kv.Key.StartsWith("hero:")).Sum(kv => kv.Value), r.DamageByHero, 1);
            Assert.True(r.DamageBySoldiers + r.DamageByTowers + r.DamageByHero <= r.DamageTotal + 0.01f);
        }
    }
}
