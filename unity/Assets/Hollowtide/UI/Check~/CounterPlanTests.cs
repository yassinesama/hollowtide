using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class CounterPlanTests
    {
        // The rules' facts as the bridge hands them (21 Nov, check B5c): each monster's class, each tower's multipliers per class
        // (every class listed, 1 where the row writes none, as the rules read it).
        static readonly string[] Monsters = { "runner", "bat", "husk", "rat" };
        static readonly Dictionary<string, string> Class = new Dictionary<string, string> { ["runner"] = "swarm", ["bat"] = "flyer", ["husk"] = "armoured", ["rat"] = "swarm" };
        static readonly Dictionary<string, Dictionary<string, double>> Towers = new Dictionary<string, Dictionary<string, double>>
        {
            ["arrow_tower"] = new Dictionary<string, double> { ["swarm"] = 1.5, ["flyer"] = 2, ["armoured"] = 0.25 },
            ["ballista"] = new Dictionary<string, double> { ["armoured"] = 2, ["swarm"] = 0.3, ["flyer"] = 1 },
        };

        [Fact]
        public void Strong_is_one_and_a_half_or_more_the_strongest_first()
        {
            Assert.Equal(new[] { "flyer", "swarm" }, CounterPlan.Strong(Towers["arrow_tower"]));
            Assert.Equal(new[] { "armoured" }, CounterPlan.Weak(Towers["arrow_tower"]));
            Assert.DoesNotContain("flyer", CounterPlan.Weak(Towers["ballista"]));   // a class at 1 is neither
        }

        [Fact]
        public void The_monsters_of_a_class_in_the_monsters_order() =>
            Assert.Equal(new[] { "bat", "runner", "rat" }, CounterPlan.MonstersOf(Monsters, k => Class.TryGetValue(k, out var c) ? c : null, new[] { "flyer", "swarm" }));

        [Fact]
        public void Answer_with_is_every_tower_strong_against_the_class() =>
            Assert.Equal(new[] { "ballista" }, CounterPlan.TowersStrongAgainst(Towers, "armoured"));

        [Fact]
        public void A_tower_without_piercesDome_is_weak_under_a_dome()
        {
            Assert.True(CounterPlan.WeakUnderDome(true, false));
            Assert.False(CounterPlan.WeakUnderDome(true, true));
            Assert.False(CounterPlan.WeakUnderDome(false, false));   // not a fighter
        }

        [Fact]
        public void The_reader_takes_escapes_numbers_and_nulls()
        {
            var o = MiniJson.Obj(MiniJson.Parse("{\"a\": \"x\\\"y\\n\", \"b\": -2.5e1, \"c\": null, \"d\": [true, false]}"));
            Assert.Equal("x\"y\n", MiniJson.Str(o, "a"));
            Assert.Equal(-25.0, MiniJson.Num(o, "b"));
            Assert.Null(o["c"]);
            Assert.Equal(2, ((List<object>)o["d"]).Count);
        }

        [Fact]
        public void A_broken_file_gives_null() => Assert.Null(MiniJson.Parse("{\"a\": "));
    }
}
