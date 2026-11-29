using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    // DESIGN.md, 8 Nov night: "nightlyStrength" (every enemy spawned on night n has hp and damage times it to the power n minus 1, bosses too),
    // four seasons of three nights, and content's prebuilt barracks map.
    public class NightStrengthTests
    {
        static Hollowtide.Game.Sim Hold() =>
            Hollowtide.Game.Sim.Create(MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "mountain-hold.json")), G.Content(), 1,
                TestGame.Options(so => { so.MaxRing = 3; so.FireCannotGoOut = true; }));

        [Fact]
        public void Night_six_on_mountain_hold_spawns_enemies_with_hp_and_hits_times_1_06_to_the_fifth()
        {
            var sim = Hold();
            Assert.Equal(1.06f, sim.Waves.NightlyStrength, 4);
            for (int i = 0; i < 5; i++) { Assert.True(sim.Apply(new DebugSkipNight()).Ok); G.Run(sim, 2); }
            Assert.Equal(6, sim.State.Clock.Day);
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 2);
            float strength = 1f;
            for (int i = 0; i < 5; i++) strength *= 1.06f;
            Assert.Equal(strength, sim.World.SpawnStrength, 5);
            var w = sim.World;
            int runner = sim.Content.Tables.FindEnemy("runner");
            var k = sim.Content.Tables.Enemies[runner];
            int id = w.SpawnEnemy(runner, new Vec2(20, 20), -1);
            Assert.True(w.Enemies.TryResolve(id, out int s));
            Assert.Equal(k.Hp * strength, w.Enemies.MaxHp[s], 3);
            Assert.Equal(k.Hp * strength, w.Enemies.Hp[s], 3);
            // Its bite on an archer standing in reach (27 Nov, FTT-334: the knight resists physical blows now, the archer takes the whole blow): the kind's damage times the night's strength.
            sim.Apply(new DebugSpawnUnit("archer", new Vec2(20.5f, 20), 1));
            var ev = G.Run(sim, 20 * 3);
            var bite = ev.First(e => e.Type == CoreEvents.Hit && e.Other == id);
            Assert.Equal(k.Damage * strength, bite.Amount, 3);
            Assert.Contains("spawning=", sim.HashReport());
        }

        [Fact]
        public void A_night_with_its_own_strength_multiplies_the_nightly_product()
        {
            // 29 Nov (his year 2 hard mode): a night row's "strength" makes that night alone stronger, life and hits, on top of nightlyStrength.
            var sim = Hold();
            var six = sim.Waves.Nights.First(n => n.Night == 6);
            six.Strength = 2f;
            for (int i = 0; i < 5; i++) { Assert.True(sim.Apply(new DebugSkipNight()).Ok); G.Run(sim, 2); }
            sim.Apply(new DebugSetPhase("night"));
            G.Run(sim, 2);
            float strength = 2f;
            for (int i = 0; i < 5; i++) strength *= 1.06f;
            Assert.Equal(strength, sim.World.SpawnStrength, 5);
        }

        [Fact]
        public void Night_one_and_a_map_without_the_key_keep_the_plain_numbers()
        {
            var sim = G.New();
            Assert.Equal(1f, sim.Waves.NightlyStrength);
            G.Run(sim, 2);
            Assert.Equal(1f, sim.World.SpawnStrength);
            var hold = Hold();
            G.Run(hold, 2);
            Assert.Equal(1f, hold.World.SpawnStrength);                                        // night 1: to the power 0
        }

        [Fact]
        public void Four_seasons_twelve_nights_and_the_win_comes_at_dawn_after_the_twelfth()
        {
            var sim = G.New(o: TestGame.Options(so => so.FireCannotGoOut = true));
            Assert.Equal(4, sim.Content.Calendar.Seasons.Count);
            Assert.Equal(12, sim.State.Clock.TotalNights);
            for (int n = 1; n < 12; n++) { Assert.True(sim.Apply(new DebugSkipNight()).Ok); G.Run(sim, 2); Assert.Equal(Outcome.Running, sim.Outcome); }
            Assert.Equal(12, sim.State.Clock.Day);
            Assert.True(sim.Apply(new DebugSkipNight()).Ok);
            G.Run(sim, 2);
            Assert.Equal(Outcome.Won, sim.Outcome);
        }

        [Fact]
        public void A_barracks_with_no_rally_set_sends_its_units_out_of_its_front_not_onto_its_own_centre()
        {
            // His 13:27 game: two pyromancers stood on the barracks' own centre, hidden by its model.
            var map = G.Map();
            map.Nodes.RemoveAll(n => n.Pos.x > -3 || n.Pos.y < 6);
            var sim = G.Rich(5, map: map);
            var placed = sim.Apply(new PlaceBuilding("barracks", G.Foot(6, 2, 3), 180));          // front north at 180
            Assert.True(placed.Ok, placed.ToString());
            var w = sim.World;
            Assert.True(w.Buildings.TryResolve(placed.Id, out int s));
            var b = w.Buildings.Items[s];
            Assert.True(b.Rally.y > b.Pos.y + b.Half, $"the rally {b.Rally} is outside its north edge (centre {b.Pos})");
            Assert.True(System.Math.Abs(b.Rally.x - b.Pos.x) < 0.01f);
        }

    }
}
