using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class LightWordsTests
    {
        // FTT-483 (his orange lumber camps): a stopped or struggling building says why over it, in the world.
        [Theory]
        [InlineData(UiLight.Amber, "FewTrees", "Few trees left")]
        [InlineData(UiLight.Red, "NoTrees", "No trees left")]
        [InlineData(UiLight.Amber, "BackingUp", "Output belt full")]
        public void A_stopped_camp_says_why_over_it(UiLight light, string reason, string words)
        {
            Assert.Equal(words, LightWords.StoppedTag(light, reason, "lumber_camp", isTower: false));
        }

        [Fact]
        public void A_working_building_and_a_tower_get_no_tag()
        {
            Assert.Null(LightWords.StoppedTag(UiLight.Green, "None", "lumber_camp", isTower: false));
            Assert.Null(LightWords.StoppedTag(UiLight.None, null, "lumber_camp", isTower: false));
            Assert.Null(LightWords.StoppedTag(UiLight.Amber, "LowShots", "arrow_tower", isTower: true));
        }

        [Fact]
        public void A_fed_tower_holding_fire_says_why()
        {
            Assert.Equal("Holding fire: targets immune to this ammo", LightWords.HoldFire("OnlyImmune"));
            Assert.Equal("Holding fire: enemy too close", LightWords.HoldFire("TooClose"));
            Assert.Null(LightWords.HoldFire("None"));
            Assert.Null(LightWords.HoldFire(null));
        }

        [Theory]
        [InlineData("NoInput", "No belt brings it anything")]
        [InlineData("BackingUp", "Output belt full")]
        [InlineData("OutputFull", "No way out")]
        [InlineData("Slow", "Working slowly")]
        [InlineData("EmptyShots", "Out of shots")]
        [InlineData("LowShots", "Low on shots")]
        [InlineData("WrongMix", "Wrong mix")]
        [InlineData("NoTrees", "No trees left")]
        [InlineData("FewTrees", "Few trees left")]
        [InlineData("RockEmpty", "Rock empty")]
        [InlineData("NothingPicked", "Nothing picked")]
        [InlineData("PileLow", "Pile low")]
        [InlineData("PileEmpty", "Pile empty")]
        [InlineData("NoBelt", "No belt reaches it")]
        [InlineData("QuietStore", "Nothing arrived for 10 s")]
        [InlineData("GoalLow", "Hearthfire half broken")]
        [InlineData("GoalGoingOut", "Hearthfire almost broken")]
        [InlineData("Frozen", "Frozen")]
        public void Every_reason_has_its_words(string reason, string words)
        {
            Assert.Equal(words, LightWords.Text(UiLight.Red, reason));
            Assert.Equal(words, LightWords.Text(UiLight.Amber, reason));
        }

        [Fact]
        public void No_reason_of_the_sim_goes_without_words()
        {
            foreach (LightReason r in System.Enum.GetValues(typeof(LightReason)))
            {
                if (r == LightReason.None || r == LightReason.NotLit || r == LightReason.Grace) continue;
                Assert.NotNull(LightWords.Text(UiLight.Red, r.ToString()));
            }
        }

        [Fact]
        public void A_stuck_router_names_the_item_where_its_exits_go_and_what_to_do()
        {
            // 14 Nov evening, his iron arrows packed at a router whose every exit led to a flame tower.
            var flame = new List<string> { "fire pots", "coal" };
            var words = LightWords.RouterStuck("iron arrows", new List<(string, IList<string>)> { ("Flame tower", flame), ("Flame tower", flame) });
            Assert.Equal("Stuck: nothing this router leads to takes iron arrows. Its exits go to flame towers (they take fire pots and coal). Lay a belt to a building that takes iron arrows.", words);
            Assert.Contains("a storehouse (it takes", LightWords.RouterStuck("coal", new List<(string, IList<string>)> { ("Storehouse", new List<string> { "wood" }), ("Flame tower", flame) }));
            Assert.Contains("leads nowhere", LightWords.RouterStuck("coal", new List<(string, IList<string>)>()));
        }

        [Fact]
        public void Every_idle_reason_of_the_sim_has_words()
        {
            foreach (IdleReason r in System.Enum.GetValues(typeof(IdleReason)))
            {
                if (r == IdleReason.None) { Assert.Null(LightWords.Idle(r.ToString())); continue; }
                Assert.NotNull(LightWords.Idle(r.ToString()));
            }
            Assert.Equal("Feed too slow", LightWords.Text(UiLight.Amber, "FeedSlow"));
            // The idle code wins over the older hold fire code; with no idle code the hold fire words stay.
            Assert.Equal("Idle: no ammo", LightWords.IdleLine("NoAmmo", "TooClose"));
            Assert.Equal("Holding fire: enemy too close", LightWords.IdleLine("None", "TooClose"));
        }

        [Fact]
        public void Our_colours_stay_in_step_with_the_sim()
        {
            Assert.Equal(new[] { "None", "Green", "Amber", "Red" }, System.Enum.GetNames(typeof(BuildingLight)));
            Assert.Equal(new[] { "None", "Green", "Amber", "Red" }, System.Enum.GetNames(typeof(UiLight)));
        }

        [Fact]
        public void Every_fed_tower_says_shots()
        {
            Assert.Equal("Out of shots", LightWords.Text(UiLight.Red, "EmptyShots", "arrow_tower"));
            Assert.Equal("Low on shots", LightWords.Text(UiLight.Amber, "LowShots", "arrow_tower"));
            Assert.Equal("Out of shots", LightWords.Text(UiLight.Red, "EmptyShots", "flame_tower"));
            Assert.Equal("Low on shots", LightWords.Text(UiLight.Amber, "LowShots", "flame_tower"));
        }

        [Fact]
        public void A_barracks_at_the_cap_says_so_and_no_other_building_does()
        {
            LightWords.IsBarracks = k => k == "barracks";   // content's "kind": "barracks"
            Assert.Equal("Unit cap reached", LightWords.Text(UiLight.Amber, "BackingUp", "barracks"));
            Assert.Equal("Output belt full", LightWords.Text(UiLight.Amber, "BackingUp", "mason"));
        }

        [Fact]
        public void Green_and_no_lantern_add_nothing()
        {
            Assert.Null(LightWords.Text(UiLight.Green, "BackingUp"));
            Assert.Null(LightWords.Text(UiLight.None, "BackingUp"));
            Assert.Null(LightWords.Text(UiLight.Red, null));
        }

        [Fact]
        public void The_badge_goes_round_the_stopped_buildings_in_id_order()
        {
            var reds = new List<int> { 30, 10, 20 };
            Assert.Equal(10, LightWords.NextRed(reds, 0));
            Assert.Equal(20, LightWords.NextRed(reds, 10));
            Assert.Equal(30, LightWords.NextRed(reds, 20));
            Assert.Equal(10, LightWords.NextRed(reds, 30));
        }

        [Fact]
        public void A_building_gone_from_the_list_does_not_break_the_round()
        {
            Assert.Equal(30, LightWords.NextRed(new List<int> { 10, 30 }, 20));
            Assert.Equal(0, LightWords.NextRed(new List<int>(), 20));
        }
    }
}
