using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using Hollowtide.Bridge;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 19 Nov, rules 56 (Yassine via design: enrage is the full moon): a map's full moon nights (its "moons") are told at the dusk before them
    /// (FullMoonRose, for the howl) and on the snapshot (Moon, for the big moon), and that night every monster is in its full moon form
    /// (content's fullMoon speed and damage).
    /// </summary>
    public class FullMoonTests
    {
        readonly ITestOutputHelper output;
        public FullMoonTests(ITestOutputHelper o) { output = o; }

        [Fact]
        public void The_full_moon_rises_at_dusk_and_its_night_is_faster()
        {
            (int rose, byte moonAtDusk, float speed) Run(int rules)
            {
                var map = G.Map();
                map.FullMoons = new[] { 1 };
                var sim = G.New(o: new SimOptions { Rules = rules, IgnoreFog = true, FireCannotGoOut = true }, map: map, tweak: gc => { gc.Tables.FullMoonSpeed = 1.5f; gc.Tables.FullMoonDamage = 2f; });
                int rose = 0; byte moonAtDusk = 0;
                var snap = new RenderSnapshot(Caps.Default(false));
                var fill = new SnapshotFiller(sim);
                for (int t = 0; t < 20 * 1200 && !(sim.State.Clock.Day == 1 && sim.State.Clock.Phase == Phase.Night); t++)
                    foreach (var ev in sim.Tick().ToArray())
                    {
                        if (ev.Type == (int)EventType.FullMoonRose) { rose++; Assert.Equal(Forms.FullMoon, ev.Kind); Assert.Equal(1, ev.Other); }
                        if (ev.Type == (int)EventType.PhaseChanged && ev.Kind == (int)Phase.Dusk && sim.State.Clock.Day == 1) { fill.Fill(snap); moonAtDusk = snap.Moon; }
                    }
                Assert.Equal(Phase.Night, sim.State.Clock.Phase);
                for (int t = 0; t < 20 * 5; t++) sim.Tick();
                var w = sim.World;
                int s = Enumerable.Range(0, w.Enemies.High).First(i => w.Enemies.IsAlive(i));
                float speed = sim.Content.Tables.FormValue(w.FormOf(s), 0);
                output.WriteLine($"rules {rules}: FullMoonRose {rose}, the snapshot's moon at dusk {moonAtDusk}, a monster's speed multiplier tonight {speed}");
                return (rose, moonAtDusk, speed);
            }
            var before = Run(World.RulesMoonRise - 1);
            Assert.Equal(0, before.rose);
            var now = Run(World.RulesNow);
            Assert.Equal(1, now.rose);
            Assert.Equal(Forms.FullMoon, now.moonAtDusk);
            Assert.Equal(1.5f, now.speed, 3);
        }
    }
}
