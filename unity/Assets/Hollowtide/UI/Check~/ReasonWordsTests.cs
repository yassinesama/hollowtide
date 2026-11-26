using Xunit;

namespace Hollowtide.UI.Check
{
    public class ReasonWordsTests
    {
        static readonly ReasonWords W = new ReasonWords(k => k == "iron" ? "iron ore" : k);

        [Fact]
        public void A_thing_coming_down_says_so_and_a_second_click_is_named()
        {
            Assert.Equal("Coming down 40%", ReasonWords.ComingDown(0.4f));
            Assert.Equal("Coming down", ReasonWords.ComingDown(0f));
            Assert.Equal("Already coming down", W.Text("already_coming_down"));
            Assert.Equal("It is not coming down", W.Text("not_coming_down"));
        }

        // 12 Nov newcomer run: every no says what to do.
        [Fact]
        public void The_newcomer_refusals_say_what_to_do()
        {
            var w = new ReasonWords(k => k == "block" ? "blocks" : k);
            Assert.Equal("Crossing a belt needs a bridge (1 block). To join them, put a junction here",
                w.BridgeShort("not_enough_block", 1, new System.Collections.Generic.Dictionary<string, int> { ["block"] = 1 }));
            Assert.Null(w.BridgeShort("not_enough_block", 0, null));
            Assert.Null(w.BridgeShort("not_enough_wood", 1, new System.Collections.Generic.Dictionary<string, int> { ["block"] = 1 }));
            Assert.StartsWith("No way through: draw the belt by hand", W.Text("no_route"));
            Assert.StartsWith("Nothing left to gather here", W.Text("nothing_left"));
            Assert.Equal("Not here: build it on the glowing spot", W.Text("guided_spot"));
        }

        [Theory]
        [InlineData("nothing_left")]
        [InlineData("cannot_reach")]
        [InlineData("stack_full")]
        [InlineData("taken")]
        public void Every_hero_stop_has_words(string reason) => Assert.NotNull(LightWords.HeroIdle(reason));

        [Theory]
        [InlineData(null, "")]
        [InlineData("", "")]
        [InlineData("blocked", "Something is in the way here: pick a free tile")]
        [InlineData("under_attack", "Under attack")]
        [InlineData("needs_gate", "A belt crosses here, build the gate first")]
        [InlineData("cliff", "A cliff edge: build on the flat")]   // 26 Nov: rules 127 refuse a ramp too
        [InlineData("slope", "A slope: build on the flat")]   // 26 Nov, rules 127 (0998282c)
        [InlineData("forest", "Trees in the way here: take them down or go around")]   // "That is a wall of trees" rejected 12 Nov
        [InlineData("too_far_at_night", "Too far from the hero at night: build closer to him")]
        [InlineData("too_far_in_winter", "Too far from the hero in winter: build closer to him")]
        [InlineData("deposit_full", "This deposit already has 4 mines: build on another one")]
        [InlineData("no_store", "It must touch a storehouse")]
        [InlineData("not_enough_item", "Not enough in your pile")]
        [InlineData("locked", "Not unlocked yet")]
        [InlineData("locked_2", "Needs level 2")]
        [InlineData("slope_needs_stone_2", "On a slope it needs stone, unlocked at level 2")]   // rules c67de2c5: the slope extra is paid in stone
        [InlineData("slope_needs_iron_3", "On a slope it needs iron ore, unlocked at level 3")]
        [InlineData("not_enough_iron", "Not enough iron ore")]
        [InlineData("resource_locked_iron", "Iron ore is not open on this map yet")]
        [InlineData("resource_locked_coal", "Coal is not open on this map yet")]
        [InlineData("resource_locked", "This rock is not open on this map yet")]
        [InlineData("max_level", "Already at its top level")]
        [InlineData("no_cross", "Cannot cross here")]
        [InlineData("belt_crossing", "Crosses your belt, use a junction")]
        [InlineData("belt_in_the_way", "A belt is in the way, take it down first")]
        [InlineData("belt_crosses_mason", "A belt crosses here sideways, it cannot feed the mason")]
        [InlineData("belt_item_not_taken_iron", "This belt carries iron ore, the building does not take it")]
        [InlineData("ruin_in_the_way_arrow_tower", "A ruined arrow tower is in the way: rebuild or take it down")]
        [InlineData("ruin_in_the_way", "A ruined building is in the way: rebuild or take it down")]
        public void One_refusal_reads_as_words(string reason, string words) => Assert.Equal(words, W.Text(reason));

        // A no always has words (9 Nov): an empty reason still says something.
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void A_refusal_is_never_silent(string reason) => Assert.Equal(ReasonWords.NoReason, W.Refused(reason));

        [Theory]
        [InlineData(null, "something is already there, like water or another wall")]
        [InlineData("blocked", "something is already there, like water or another wall")]
        [InlineData("not_enough_iron", "not enough iron ore")]
        [InlineData("out_of_fog", "you cannot see that part yet")]
        [InlineData("bad_shape", "walls run straight: north, south, east or west")]
        [InlineData("cliff", "a cliff edge: build on the flat")]
        [InlineData("slope", "a slope: build on the flat")]
        public void A_skipped_wall_reads_inside_a_sentence(string reason, string words) => Assert.Equal(words, W.Wall(reason));

        [Fact]
        public void A_slope_price_reads_as_its_own_line()
        {
            // rules c67de2c5: on a ramp the price carries a stone extra; the ghost and the bar show it as its own line, no red.
            var w = new ReasonWords(k => k);
            Assert.Equal("On a slope: +8 stone", w.SlopeLine(new System.Collections.Generic.Dictionary<string, int> { ["stone"] = 8 }));
            Assert.Null(w.SlopeLine(null));
            Assert.Null(w.SlopeLine(new System.Collections.Generic.Dictionary<string, int>()));
        }

        [Fact]
        public void No_road_has_its_own_words()
        {
            Assert.Equal("No way through, even round the obstacles", W.Road("no_route"));
            Assert.Equal("Something is in the way here: pick a free tile", W.Road("blocked"));
        }

        [Fact]
        public void A_price_and_a_shortfall_read_as_words()
        {
            var w = new ReasonWords(k => k == "block" ? "blocks" : k);
            var two = new System.Collections.Generic.Dictionary<string, int> { ["block"] = 3, ["wood"] = 2 };
            Assert.Equal("3 blocks, 2 wood", w.Bill(two));
            Assert.Equal("3 blocks, 2 wood short", w.Short(two));
            Assert.Equal("", w.Bill(null));
        }

        [Theory]
        [InlineData(false, "block", "Bring blocks to mend it")]
        [InlineData(false, "wood", "Bring wood to mend it")]
        [InlineData(true, "block", "Not damaged")]
        public void A_wall_that_cannot_be_mended_says_why(bool whole, string item, string words) =>
            Assert.Equal(words, new ReasonWords(k => k == "block" ? "blocks" : k).NoMend(whole, item));

        [Theory]
        [InlineData("no_input", "No free input on the core")]
        [InlineData("no_output", "The mine's output is taken: put a junction on its belt")]
        [InlineData("no_room", "No room for a belt: they touch")]
        [InlineData("no_branch", "No junction on the mine's belts can reach the core: move one of them")]
        [InlineData("no_route", "No way through from the mine to the core")]
        [InlineData("unchecked", "The game cannot plan a belt here yet. Draw it by hand")]
        [InlineData("not_found", "Start and end the belt on a building or a belt")]
        [InlineData("already_linked", "Already connected here: nothing to lay")]
        [InlineData("blocked", "Something is in the way here: pick a free tile")]
        public void A_planned_belt_names_its_ends(string reason, string words) => Assert.Equal(words, W.Route(reason, "Mine", "Core"));

        [Theory]
        [InlineData(0, 0, "")]
        [InlineData(1, 2, "Bridge 2 wood")]
        [InlineData(3, 6, "3 bridges 6 wood")]
        public void A_bridge_says_its_price_and_the_count_past_one(int count, int wood, string words) =>
            Assert.Equal(words, W.Bridges(count, new System.Collections.Generic.Dictionary<string, int> { ["wood"] = wood }));

        [Fact]
        public void A_standing_junction_is_named() => Assert.Equal("The combiner's output is taken: draw the belt from the junction on its belt", ReasonWords.FromJunction("Combiner"));

        // Words Yassine turned down never come back, under any code (13 Nov, his shot of "That is a wall of trees").
        [Fact]
        public void Rejected_words_are_gone()
        {
            foreach (var kv in ReasonWords.All) Assert.DoesNotContain("wall of trees", kv.Value);
        }

        [Fact]
        public void Too_far_says_what_to_do() => Assert.Equal("Too far: walk closer", W.Text("too_far"));

        [Fact]
        public void Busy_says_which_way_it_is_going()
        {
            Assert.Equal("Still building", W.Text("busy"));
            Assert.Equal("Still building", ReasonWords.Busy(false));
            Assert.Equal("Coming down", ReasonWords.Busy(true));
        }

        // Rules 109: a capped kind shows "have/cap", and at the cap asks for a bigger fire only when one allows more.
        [Fact]
        public void A_capped_kind_counts_and_asks_for_the_fire_only_when_it_helps()
        {
            Assert.Equal("2/4", ReasonWords.CapCount(2, 4));
            Assert.Equal("", ReasonWords.CapCount(3, -1));
            Assert.Equal("4 of 4 built, grow the fire for more", ReasonWords.CapFull(4, 4, 6));
            Assert.Equal("4 of 4 built", ReasonWords.CapFull(4, 4, 4));
            Assert.Equal("Lumber camp 4/4: grow the fire for more", ReasonWords.CapGhost("Lumber camp", 4, 4, 7));
            Assert.Equal("Lumber camp 10/10: no more can be built", ReasonWords.CapGhost("Lumber camp", 10, 10, 10));
        }

        [Theory]
        [InlineData(4f, "Builds in 4 s")]
        [InlineData(3.2f, "Builds in 4 s")]
        [InlineData(0f, "")]
        public void A_build_time_rounds_up_and_nothing_says_nothing(float seconds, string words) => Assert.Equal(words, ReasonWords.BuildTime(seconds));

        [Theory]
        [InlineData(1.5f, 2)]
        [InlineData(2f, 2)]
        [InlineData(2.00001f, 2)]
        [InlineData(0f, 0)]
        public void A_price_rounds_up_in_one_place(float amount, int shown) => Assert.Equal(shown, StampBill.Shown(amount));
    }
}
