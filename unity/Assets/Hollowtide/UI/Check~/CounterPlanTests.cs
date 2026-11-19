using System.Collections.Generic;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class CounterPlanTests
    {
        const string Enemies = "{\"_about\": \"x\", \"runner\": {\"class\": \"swarm\", \"plural\": \"runners\"}, \"bat\": {\"class\": \"flyer\"}, \"husk\": {\"class\": \"armoured\"}, \"rat\": {\"class\": \"swarm\"}}";
        const string Buildings = "{\"arrow_tower\": {\"vs\": {\"swarm\": 1.5, \"flyer\": 2, \"armoured\": 0.25}, \"counter\": \"Fast arrows\"}, \"ballista\": {\"vs\": {\"armoured\": 2, \"swarm\": 0.3}, \"piercesDome\": true}, \"sawmill\": {}}";

        static Dictionary<string, object> O(string s) => MiniJson.Obj(MiniJson.Parse(s));

        [Fact]
        public void Strong_is_one_and_a_half_or_more_the_strongest_first()
        {
            var vs = MiniJson.Obj(O(Buildings), "arrow_tower")["vs"] as Dictionary<string, object>;
            Assert.Equal(new[] { "flyer", "swarm" }, CounterPlan.Strong(vs));
            Assert.Equal(new[] { "armoured" }, CounterPlan.Weak(vs));
        }

        [Fact]
        public void The_monsters_of_a_class_in_content_order_without_notes() =>
            Assert.Equal(new[] { "bat", "runner", "rat" }, CounterPlan.MonstersOf(O(Enemies), new[] { "flyer", "swarm" }));

        [Fact]
        public void Answer_with_is_every_tower_strong_against_the_class() =>
            Assert.Equal(new[] { "ballista" }, CounterPlan.TowersStrongAgainst(O(Buildings), "armoured"));

        [Fact]
        public void A_tower_without_piercesDome_is_weak_under_a_dome()
        {
            Assert.True(CounterPlan.WeakUnderDome(MiniJson.Obj(O(Buildings), "arrow_tower")));
            Assert.False(CounterPlan.WeakUnderDome(MiniJson.Obj(O(Buildings), "ballista")));
            Assert.False(CounterPlan.WeakUnderDome(MiniJson.Obj(O(Buildings), "sawmill")));   // not a fighter
        }

        [Fact]
        public void The_reader_takes_escapes_numbers_and_nulls()
        {
            var o = O("{\"a\": \"x\\\"y\\n\", \"b\": -2.5e1, \"c\": null, \"d\": [true, false]}");
            Assert.Equal("x\"y\n", MiniJson.Str(o, "a"));
            Assert.Equal(-25.0, MiniJson.Num(o, "b"));
            Assert.Null(o["c"]);
            Assert.Equal(2, ((List<object>)o["d"]).Count);
        }

        [Fact]
        public void A_broken_file_gives_null() => Assert.Null(MiniJson.Parse("{\"a\": "));
    }
}
