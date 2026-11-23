#nullable enable
using System;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 22 Nov, card level1-slope (Yassine, on the abbey: "have it so I can go from the slope to in front of the base and go to the wall
    /// instead of having to go around with the hero"; his rule 102: "It can step off a ramp side if close enough so it's not too high").
    /// The hook plateau's ramp rises 3 m over 15 m north of its rim; its low end is a metre or less above the ground west of it, the
    /// inside of the south wall. The hero walks from the plateau's top to the wall's inside, with the side step shut (limits
    /// rampSideStepMetres 0) and as the game plays it (1): the walk must be clearly shorter, and he must arrive both ways.
    /// </summary>
    public class AbbeyWestWayTests
    {
        readonly ITestOutputHelper output;
        public AbbeyWestWayTests(ITestOutputHelper o) { output = o; }

        static readonly Vec2 PlateauTop = new Vec2(11, -25), WallInside = new Vec2(3, -13.5f);

        /// <summary>Seconds the hero takes from the plateau's top to the wall's inside; -1 if he never gets there in two minutes.</summary>
        float Walk(float sideStep, int rules = World.RulesNow)
        {
            var map = MapData.FromFile(Path.Combine(Fixtures.ContentDir, "maps", "abbey.json"));
            var c = G.RealContent();
            ((JObject)c.Limits)["rampSideStepMetres"] = sideStep;
            var sim = Hollowtide.Game.Sim.Create(map, c, 1, new SimOptions { FireCannotGoOut = true, IgnoreFog = true, Rules = rules });
            Assert.True(sim.Apply(new DebugWaveMultiplier(0f)).Ok);
            Assert.True(sim.Apply(new DebugHeroGodMode(true)).Ok);
            Assert.True(GoTo(sim, PlateauTop) >= 0, "the hero reaches the hook plateau's top");
            northmost = float.MinValue;
            return GoTo(sim, WallInside);
        }

        float GoTo(Hollowtide.Game.Sim sim, Vec2 to)
        {
            var r = sim.Apply(new HeroMove(to));
            Assert.True(r.Ok, r.ToString());
            var track = new System.Text.StringBuilder($"to {to} from {sim.State.Hero.Pos}:");
            for (int t = 0; t < 20 * 120; t++)
            {
                sim.Tick();
                northmost = Math.Max(northmost, sim.State.Hero.Pos.y);
                if (t % 5 == 0 && t < 400) track.Append($" {sim.State.Hero.Pos}");
                if (Vec2.Dist(sim.State.Hero.Pos, to) < 1f) { output.WriteLine(track.ToString()); return t / 20f; }
            }
            output.WriteLine(track + " ... never arrived, stands at " + sim.State.Hero.Pos);
            return -1f;
        }

        float northmost;

        [Fact]
        public void The_hero_steps_off_the_ramps_low_side_to_the_inside_of_the_wall()
        {
            // With the sides shut (rules 20) the way round was down to the ramp's foot at y -7 and back south: about 28 m. The run with
            // limits 0 is logged, not asserted: on 22 Nov the hero stuck at the foot's corner (8.1, -7.0) there, told to core.
            float shut = Walk(0f);
            northmost = float.MinValue;
            float open = Walk(1f);
            output.WriteLine($"plateau top {PlateauTop} to the wall's inside {WallInside}: {(shut < 0 ? "never arrived" : shut.ToString("0.0") + " s")} with the ramp's sides shut, {open:0.0} s stepping off its low side");
            Assert.True(open > 0, "he reaches the wall's inside");
            Assert.True(open < 3f, $"{open:0.0} s: the straight way off the side is about 20 m, under 2 s at his speed");
            Assert.True(northmost < -9f, $"he went as far north as y {northmost:0.0}: round by the ramp's foot (-7), not off its side");
        }

        /// <summary>
        /// 22 Nov, rules 104 (core, from this walk with the sides shut): his straight-line check let a diagonal cut past the slope foot's
        /// cliff corner, while his road never does; one spot's line looked open and the next spot's did not, so he bounced between the two
        /// for good. Now the line refuses that diagonal too and he takes the road round.
        /// </summary>
        [Fact]
        public void With_the_sides_shut_he_goes_round_the_slope_foot_instead_of_bouncing_at_its_corner()
        {
            float before = Walk(0f, World.RulesCornerLine - 1), now = Walk(0f);
            output.WriteLine($"sides shut: before rules 104 {(before < 0 ? "never arrived" : before.ToString("0.0") + " s")}, now {now:0.0} s");
            Assert.True(before < 0, "before: stuck at the corner (the test proves nothing otherwise)");
            Assert.True(now > 0, "now he arrives");
        }
    }
}
