#nullable enable
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Hollowtide.Sim.Tests.Game
{
    /// <summary>
    /// 23 Nov ("the wood lever", his idea: "Maybe the number of lumber jack should be capped based on the level of the main building ?"),
    /// rules 109: a building row's "maxByLevel" caps how many of the kind may stand at each fire level (index 0 is level 1; past its end the
    /// last value; absent: no cap). Frames and ruins count, as for "maxPerMap"; a placement past the cap is refused at_limit. State.BuildCap
    /// gives the count and the cap for the screens. The test caps the storehouse (it needs nothing round it); the game caps the lumber camp.
    /// </summary>
    public class BuildCapTests
    {
        readonly ITestOutputHelper output;
        public BuildCapTests(ITestOutputHelper o) { output = o; }

        static Hollowtide.Game.Sim Make(JArray? caps, int rules = World.RulesNow, int startLevel = 1)
        {
            var c = G.Content();
            var row = (JObject)c.Buildings["storehouse"];
            if (caps != null) row["maxByLevel"] = caps; else row.Remove("maxByLevel");
            row["buildSeconds"] = 4;   // frames count too: the test lays them faster than they rise
            var o = TestGame.Options(so => { so.FireCannotGoOut = true; so.StartLevel = startLevel; so.Rules = rules; });
            var sim = Hollowtide.Game.Sim.Create(G.Treeless(), GameContent.Build(c, o.MaxRing, o.Profile), 1, o);
            Assert.True(sim.Apply(new DebugBuildRadius(0)).Ok);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron" }) sim.Apply(new DebugGive(item, 90000));
            return sim;
        }

        /// <summary>Camps laid one after another round the fire until one is refused (or ten stand); the count laid and the last answer.</summary>
        static (int laid, string? why) LayCamps(Hollowtide.Game.Sim sim, int upTo = 10)
        {
            int laid = 0;
            foreach (var at in Spots(sim, upTo))
            {
                var r = sim.Apply(new PlaceBuilding("storehouse", at, 0) { ByPlayer = true });
                if (!r.Ok) return (laid, r.Reason);
                laid++;
            }
            return (laid, null);
        }

        /// <summary>Where the camps go, round the fire, two rows of five.</summary>
        static System.Collections.Generic.List<Vec2> Spots(Hollowtide.Game.Sim sim, int count = 10)
        {
            var h = sim.State.Hearthfire.Pos;
            var spots = new System.Collections.Generic.List<Vec2>();
            for (int i = 0; i < count; i++) spots.Add(sim.SnapBuilding(h + new Vec2(-20 + (i % 5) * 9, 14 + (i / 5) * 9), 2));
            return spots;
        }

        [Fact]
        public void At_level_1_four_camps_stand_and_the_fifth_is_refused()
        {
            var sim = Make(new JArray(4, 6, 8));
            var (laid, why) = LayCamps(sim);
            output.WriteLine($"level 1: {laid} laid, then {why}; State.BuildCap {sim.State.BuildCap("storehouse")}");
            Assert.Equal(4, laid);
            Assert.Equal(Reasons.AtLimit, why);
            // the four are still frames (scaffolds) when the fifth is refused: buildings under construction count
            int kind = sim.Content.Tables.FindBuilding("storehouse"), rising = 0;
            for (int s = 0; s < sim.World.Buildings.High; s++) if (sim.World.Buildings.IsAlive(s) && sim.World.Buildings.items[s].Kind == kind && sim.World.Buildings.items[s].Rising) rising++;
            Assert.Equal(4, rising);
            Assert.Equal((4, 4, 6), sim.State.BuildCap("storehouse"));
        }

        [Fact]
        public void A_higher_level_raises_the_cap_and_past_the_list_the_last_holds()
        {
            Assert.Equal(6, LayCamps(Make(new JArray(4, 6, 8), startLevel: 2)).laid);
            Assert.Equal(8, LayCamps(Make(new JArray(4, 6, 8), startLevel: 3)).laid);
            Assert.Equal(6, LayCamps(Make(new JArray(4, 6), startLevel: 3)).laid);
            var top = Make(new JArray(4, 6, 8), startLevel: 3);
            Assert.Equal(8, top.State.BuildCap("storehouse").next);   // at the top level the next is the same: no "grow the fire" hint
            var flat = Make(new JArray(4, 6), startLevel: 2);
            Assert.Equal(6, flat.State.BuildCap("storehouse").next);  // past the list growing gives no more
        }

        [Fact]
        public void A_ruined_camp_keeps_its_place_until_cleared_or_rebuilt()
        {
            var sim = Make(new JArray(4, 6, 8));
            CapRuins.RuinKeepsItsPlace(sim, "storehouse", Spots(sim), 4, output);
        }

        [Fact]
        public void No_list_or_before_rules_109_no_cap()
        {
            Assert.Equal(10, LayCamps(Make(null)).laid);
            Assert.Equal((0, -1, -1), Make(null).State.BuildCap("storehouse"));
            Assert.Equal(10, LayCamps(Make(new JArray(4), World.RulesBuildCap - 1)).laid);
        }
    }
}
