#nullable enable
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 28 Nov (the lead, content/words_audit.py): every refusal the rules can give is reached by a test, so the screen's words for it are
    /// never for a code that cannot happen. One small game per reason; each asks the command that refuses and checks the code it gives.
    /// internal_error (a command that threw) and out_of_map (a trap tile off the map: Grid.CellX and CellY clamp a point to the edge tile first)
    /// are listed in words_audit.py UNREACHED instead: no command reaches them.
    /// </summary>
    public class RefusalReasonsTests
    {
        static Hollowtide.Game.Sim Game(System.Action<ContentSet>? edit = null, MapData? map = null)
        {
            var sim = G.Rich(5, map: map ?? G.Treeless(), edit: edit);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "plank", "block", "iron", "stone" }) Assert.True(sim.Apply(new DebugGive(item, 9000)).Ok);
            return sim;
        }

        /// <summary>A palisade line six metres long above the fire, stood up; the id of its middle piece.</summary>
        static int Wall(Hollowtide.Game.Sim sim, string kind = "palisade")
        {
            var h = sim.State.Hearthfire.Pos;
            float y = h.y + 8, x0 = h.x - 3;
            var r = sim.Apply(new PlaceWall(new Vec2(x0, y), new Vec2(x0 + 6, y), kind));
            Assert.True(r.Ok, r.ToString());
            G.Run(sim, 20 * 30);
            var w = sim.World;
            return Enumerable.Range(0, w.Walls.High).Where(q => w.Walls.IsAlive(q)).Select(q => w.Walls.items[q])
                .OrderBy(p => System.Math.Abs((p.From.x + p.To.x) * 0.5f - h.x)).First().Id;
        }

        static void Refused(string code, Result r) { Assert.False(r.Ok, $"expected {code}, it passed"); Assert.Equal(code, r.Reason); }

        [Fact]
        public void A_gate_cannot_be_made_a_gate_again()
        {
            var sim = Game();
            var made = sim.Apply(new MakeGate(Wall(sim)));
            Assert.True(made.Ok, made.ToString());
            Refused("already_a_gate", sim.Check(new MakeGate(made.Id)));
        }

        [Fact]
        public void A_wall_with_no_gate_kind_refuses_a_gate()
        {
            // the palisade has no gate of its own; the plain gate (named by no wall) is retired here, so none is left for it
            var sim = Game(c => c.Buildings["walls"]!["gate"]!["retired"] = true);
            Refused("no_gate_for_this_wall", sim.Check(new MakeGate(Wall(sim))));
        }

        [Fact]
        public void A_gate_with_no_wall_kind_cannot_go_back_to_a_wall()
        {
            // the plain gate lifted to level 2: no wall of level 2 is without a gate of its own, so nothing names it or matches it
            var sim = Game(c => c.Buildings["walls"]!["gate"]!["level"] = 2);
            var made = sim.Apply(new MakeGate(Wall(sim)));
            Assert.True(made.Ok, made.ToString());
            Refused("no_wall_for_this_gate", sim.Check(new GateToWall(made.Id)));
        }

        [Fact]
        public void Setting_the_next_night_needs_a_night_to_come()
        {
            var map = G.Treeless();
            map.Endless = new EndlessWaves();   // an endless map has no numbered night coming
            var sim = Game(map: map);
            Refused("no_night_coming", sim.Check(new DebugSetNextNight("runner", 3)));
        }

        [Fact]
        public void A_night_cannot_be_retried_before_one_was_played()
        {
            Refused("no_night_to_retry", Game().Check(new RetryNight("")));
        }

        [Fact]
        public void Only_a_lever_can_be_pulled_or_linked()
        {
            var sim = Game();
            int fire = sim.State.Hearthfire.Id;
            Refused("not_a_lever", sim.Check(new PullLever(fire)));
            Refused("not_a_lever", sim.Check(new LinkLever(fire, fire)));
        }

        [Fact]
        public void Only_a_switch_can_be_unlinked()
        {
            var sim = Game();
            Refused("not_a_switch", sim.Check(new UnlinkLever(sim.State.Hearthfire.Id)));
        }

        [Fact]
        public void A_shore_building_on_dry_land_is_refused()
        {
            var sim = Game(c => c.Buildings["arrow_tower"]!["placement"] = "shore");   // no shore building in the frozen content: the tower asks for one
            var h = sim.State.Hearthfire.Pos;
            Refused("not_shore", sim.Check(new PlaceBuilding("arrow_tower", h + new Vec2(8, 0), 0)));
        }

        [Fact]
        public void A_garrison_count_above_its_most_is_refused()
        {
            var sim = GarrisonTests.Game(3, GarrisonTests.Content(warriors: 4));
            int barracks = GarrisonTests.Barracks(sim);
            Assert.True(sim.Check(new SetGarrisonWanted(barracks, "warrior", 4)).Ok);
            Refused("outside_garrison", sim.Check(new SetGarrisonWanted(barracks, "warrior", 5)));
            Refused("outside_garrison", sim.Check(new SetGarrisonWanted(barracks, "warrior", -1)));
        }
    }
}
