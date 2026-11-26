using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Sim.Tests.Core;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    public class RingPatchTests
    {
        [Fact]
        public void Ring_zero_patches_the_map()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { MaxRing = 0 });
            var rewards = sim.State.Ruins.SelectMany(r => r.Reward.Keys).Distinct().ToList();
            Assert.Contains("wood", rewards);
            Assert.DoesNotContain("silver", rewards);
            var full = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1);
            Assert.Contains("silver", full.State.Ruins.SelectMany(r => r.Reward.Keys));
        }
    }

    public class TargetTests
    {
        static World Make(EnemyTarget target)
        {
            var t = TinyGame.MakeTables();
            t.Enemies[TinyGame.Walker].Targets = target;
            var w = new World(t, new WorldOptions { Width = 64, Height = 64 });
            w.Fog.RevealAll();
            w.SetGoal(w.AddBuilding(TinyGame.Goal, new Vec2(32, 32), 0, -1));
            return w;
        }

        [Fact]
        public void A_unit_hunter_goes_for_the_nearest_unit_not_the_goal()
        {
            var w = Make(EnemyTarget.Units);
            int u = w.SpawnUnit(TinyGame.Guard, new Vec2(8, 56), new Vec2(8, 56));
            w.Units.TryResolve(u, out int us);
            w.Units.shot[us] = w.RegisterShot(new ShotKind { Damage = 0, ShotsPerSecond = 0.01f, Projectile = -1 }); // a guard that does not fight back
            w.SpawnEnemy(TinyGame.Walker, new Vec2(8, 40));
            TinyGame.Run(w, 20 * 15);
            Assert.True(w.Units.Hp[us] < 50 || !w.Units.IsAlive(us));
            Assert.Equal(300f, w.Goal.Hp);
        }

        [Fact]
        public void A_building_hunter_breaks_the_nearest_building()
        {
            var w = Make(EnemyTarget.AnyBuilding);
            int store = w.AddBuilding(TinyGame.Store, new Vec2(8, 56), 0, -1);
            w.SpawnEnemy(TinyGame.Walker, new Vec2(8, 44));
            TinyGame.Run(w, 20 * 30);
            Assert.True(w.Buildings.TryResolve(store, out int ss) && w.Buildings.Items[ss].Wrecked, "the store should be a ruin");
        }

        [Fact]
        public void Every_targets_value_in_content_is_understood()
        {
            var t = GameContent.Build(G.Content()).Tables;
            Assert.Equal(EnemyTarget.LeastGuarded, t.Enemies[t.FindEnemy("bat")].Targets);   // 19 Nov, content dd674423: the saboteur bat (rules 53)
            Assert.Equal(EnemyTarget.Goal, t.Enemies[t.FindEnemy("runner")].Targets);
        }
    }

    // The dawn burn is rules 16 and before (16 Nov: from 17 monsters keep a day form): these play under 16.
    public class SunlightTests
    {
        [Fact]
        public void Every_enemy_left_at_dawn_burns_away_within_five_seconds_but_the_guards_stay()
        {
            var sim = G.New(tweak: c => { c.Calendar.NightSeconds = 3; c.NightCapSeconds = 3; });
            sim.World.Rules = World.RulesLineBegins;
            sim.Apply(new HeroMove(new Vec2(-60, 60)));
            sim.Apply(new DebugSetPhase("Night"));            // a 3 second night, then a normal 2 minute day
            var ev = G.Run(sim, 20 * 3 + 5);                  // into day two, with the runners still walking
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            int walking = Enumerable.Range(0, sim.State.Enemies.High).Count(s => sim.State.Enemies.IsAlive(s) && sim.State.Enemies.Kind[s] != sim.Content.RiftGuardKind);
            Assert.True(walking > 0, "some runners should still be out at dawn");
            ev.AddRange(G.Run(sim, 20 * 5 + 2));
            walking = Enumerable.Range(0, sim.State.Enemies.High).Count(s => sim.State.Enemies.IsAlive(s) && sim.State.Enemies.Kind[s] != sim.Content.RiftGuardKind);
            Assert.Equal(0, walking);
            Assert.Contains(ev, e => e.Type == (int)EventType.SunburnStarted);
            Assert.All(sim.State.Rifts, r => Assert.True(r.Open));
        }

        [Fact]
        public void Even_the_boss_and_fire_proof_enemies_burn()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.WithElementals(G.Content()), 1, new SimOptions { StartLevel = 5 });
            sim.World.Rules = World.RulesLineBegins;
            int boss = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("rift_mother"), new Vec2(-60, 0));
            int fireProof = sim.World.SpawnEnemy(sim.Content.Tables.FindEnemy("fire_elemental"), new Vec2(-60, 10));
            G.Run(sim, 20 * 5 + 2);
            Assert.False(sim.World.Enemies.TryResolve(boss, out _));
            Assert.False(sim.World.Enemies.TryResolve(fireProof, out _));
        }
    }

    public class AdminTests
    {
        [Fact]
        public void Spawn_give_and_fill()
        {
            var sim = G.New();
            Assert.True(sim.Apply(new DebugSpawnEnemy("runner", -1, 3)).Ok);
            Assert.Equal("unknown_kind", sim.Apply(new DebugSpawnEnemy("dragon", -1, 1)).Reason);
            Assert.Equal("no_target", sim.Apply(new DebugSpawnEnemy("runner", 5, 1)).Reason);
            G.Run(sim, 2);
            int runner = sim.Content.Tables.FindEnemy("runner");
            Assert.Equal(6, Enumerable.Range(0, sim.State.Enemies.High).Count(s => sim.State.Enemies.IsAlive(s) && sim.State.Enemies.Kind[s] == runner));
            G.Run(sim, 20 * 7);
            Assert.Equal(6, Enumerable.Range(0, sim.State.Enemies.High).Count(s => sim.State.Enemies.IsAlive(s) && sim.State.Enemies.Kind[s] == runner)); // admin spawns survive daylight

            int ironHad = sim.State.Pile["iron"];   // 19 Nov night: the test map starts with some (content's material ladder)
            Assert.True(sim.Apply(new DebugGive("iron", 25)).Ok);
            Assert.Equal(ironHad + 25, sim.State.Pile["iron"]);
            var tower = sim.Apply(new PlaceBuilding("arrow_tower", new Vec2(6, -6), 0));
            Assert.True(sim.Apply(new DebugFillHoppers()).Ok);
            sim.State.Buildings.TryResolve(tower.Id, out int ts);
            Assert.Equal(sim.State.BuildingKindOf(sim.State.Buildings.Items[ts]).HopperMax, sim.State.Buildings.Items[ts].StockTotal); // full, whatever content sets
            Assert.True(sim.Apply(new DebugSpawnUnit("archer", new Vec2(3, 3), 4)).Ok);
            Assert.Equal(4, Enumerable.Range(0, sim.State.Units.High).Count(s => sim.State.Units.IsAlive(s) && !sim.State.Units.Special[s]));
            Assert.Equal("unknown_kind", sim.Apply(new DebugSpawnUnit("hero", new Vec2(3, 3), 1)).Reason);
        }

        [Fact]
        public void Spawn_at_a_spot_with_a_share_of_health_lands_on_open_ground()
        {
            // 26 Nov, rules 139: the live necromancer at a tenth of its life would call its life steps' bosses at once; this test counts the spawns only.
            var sim = G.New(tweak: gc => { var k = gc.Tables.Enemies[gc.Tables.FindEnemy("necromancer")]; k.Summons = new int[0]; k.SummonAtLife = null; k.IdleSummons = null; k.IdleSummonEverySeconds = 0f; });
            Assert.Equal("unknown_kind", sim.Apply(new DebugSpawnEnemyAt("dragon", new Vec2(10, 10), 1, 1f)).Reason);
            Assert.Equal("bad_shape", sim.Apply(new DebugSpawnEnemyAt("runner", new Vec2(10, 10), 1, 0f)).Reason);
            var hearth = sim.Map.Hearthfire;                                                          // the core's own footprint: not open ground
            var r = sim.Apply(new DebugSpawnEnemyAt("necromancer", hearth, 1, 0.1f));
            Assert.True(r.Ok, r.ToString());
            var e = sim.World.Enemies;
            int s = Enumerable.Range(0, e.High).Single(i => e.IsAlive(i) && e.kind[i] == sim.Content.Tables.FindEnemy("necromancer"));
            Assert.Equal(0.1f * e.MaxHp[s], e.Hp[s], 2);
            int cell = sim.World.Grid.CellOf(new Vec2(e.X[s], e.Y[s]));
            Assert.Equal(0, sim.World.Grid.BlockerAt(cell));
            Assert.False(sim.World.Grid.Solid(cell, sim.World.LakesFrozen));
            Assert.True(Vec2.Dist(new Vec2(e.X[s], e.Y[s]), hearth) < 8f, "next to where it was asked");
            Assert.True(sim.Apply(new DebugSpawnEnemyAt("runner", new Vec2(10, 10), 3, 1f)).Ok);
            G.Run(sim, 1);
            Assert.Equal(4, sim.State.Enemies.Count);
            Assert.True(e.tag[s] < 0, "spared by daylight like any admin spawn");
        }

        [Fact]
        public void Admin_spawns_respect_the_ring()
        {
            var sim = Hollowtide.Game.Sim.Create(G.Map(), G.Content(), 1, new SimOptions { MaxRing = 0 });
            Assert.Equal("unknown_kind", sim.Apply(new DebugSpawnEnemy("husk", -1, 1)).Reason);
            Assert.True(sim.Apply(new DebugSpawnEnemy("runner", 0, 1)).Ok);
        }

        [Fact]
        public void Phase_season_and_skip_night()
        {
            var sim = G.New();
            Assert.True(sim.Apply(new DebugSetPhase("night")).Ok);
            Assert.Equal(Phase.Night, sim.State.Clock.Phase);
            var ev = G.Run(sim, 2);
            Assert.Contains(ev, e => e.Type == (int)EventType.PhaseChanged); // raised by Apply, handed out by the next Tick
            Assert.Contains(ev, e => e.Type == (int)EventType.WaveStarted);
            G.Run(sim, 20 * 10);
            Assert.True(sim.State.Enemies.Count > 2);
            Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            G.Run(sim, 2);
            Assert.Equal(2, sim.State.Clock.Day);
            Assert.Equal(Phase.Day, sim.State.Clock.Phase);
            Assert.Equal(0, sim.State.Enemies.Count); // 10 Nov: no rift guards any more
            Assert.True(sim.Apply(new DebugSetSeason("Winter")).Ok);
            Assert.True(sim.State.LakesFrozen);
            Assert.Equal("unknown_kind", sim.Apply(new DebugSetSeason("monsoon")).Reason);  // autumn is a season since the four seasons (8 Nov night)
        }

        [Fact]
        public void Fire_immortal_and_god_mode()
        {
            var sim = G.New(tweak: c => { c.Calendar.DaySecondsByNight.Clear(); c.Calendar.DaySeconds = 0.5f; c.Calendar.DuskSeconds = 0.5f; });
            sim.Apply(new DebugFireImmortal(true));
            sim.Apply(new DebugHeroGodMode(true));
            sim.Apply(new DebugSpawnEnemy("runner", -1, 30));
            G.Run(sim, 20 * 60);
            Assert.Equal(Outcome.Running, sim.State.Outcome);
            Assert.Equal(0f, sim.State.Hearthfire.Hp);
            Assert.Equal(sim.State.Hero.MaxHp, sim.State.Hero.Hp);
            sim.Apply(new DebugFireImmortal(false));
            G.Run(sim, 2);
            Assert.Equal(Outcome.Lost, sim.State.Outcome);
        }

        [Fact]
        public void Reveal_all_and_back()
        {
            var sim = G.New();
            var spots = new List<Vec2>();
            for (int x = 41; x < 90; x += 2) for (int y = 31; y < 60; y += 2) spots.Add(new Vec2(x, y));
            sim.Apply(new DebugRevealAll(true));
            Assert.True(sim.State.Fog.IsRevealed(new Vec2(80, 60)));
            var spot = spots.First(p => sim.Check(new PlaceBuilding("arrow_tower", p, 0)).Ok);
            sim.Apply(new DebugRevealAll(false));
            Assert.False(sim.State.Fog.IsRevealed(new Vec2(80, 60)));
            Assert.Equal("out_of_fog", sim.Check(new PlaceBuilding("arrow_tower", spot, 0)).Reason);
        }

        [Fact]
        public void Kill_all_kills_every_enemy_and_the_rifts_stay_open()
        {
            var sim = G.New();
            sim.Apply(new DebugSpawnEnemy("runner", -1, 5));
            G.Run(sim, 2);
            sim.Apply(new DebugKillAllEnemies());
            G.Run(sim, 1);
            Assert.Equal(0, sim.State.Enemies.Count);                                // 10 Nov: no rift guards to spare
            Assert.All(sim.State.Rifts, r => Assert.True(r.Open));
        }

        [Fact]
        public void A_run_with_admin_clicks_is_still_deterministic()
        {
            ulong Play()
            {
                var sim = G.New(3);
                sim.Apply(new DebugSetPhase("Night"));
                sim.Apply(new DebugSpawnEnemy("bat", -1, 4));
                G.Run(sim, 20 * 20);
                sim.Apply(new DebugSkipNight());
                G.Run(sim, 20 * 5);
                return sim.Hash();
            }
            Assert.Equal(Play(), Play());
        }
    }
}
