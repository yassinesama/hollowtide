using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class NightResultPlanTests
    {
        [Fact]
        public void Title_attempt_and_clock_in_words()
        {
            Assert.Equal("Night 3 held", NightResultPlan.Title(new UiNightResult { night = 3 }));
            Assert.Equal("Night 3 lost", NightResultPlan.Title(new UiNightResult { night = 3, lost = true }));
            Assert.Equal("", NightResultPlan.Attempt(1));
            Assert.Equal("Try 2", NightResultPlan.Attempt(2));
            Assert.Equal("", NightResultPlan.NightLine(3, 1));
            Assert.Equal("Night 3, try 2", NightResultPlan.NightLine(3, 2));
            Assert.Equal("The first night held", NightResultPlan.Title(new UiNightResult { night = 0 }));
            Assert.Equal("The first night, try 3", NightResultPlan.NightLine(0, 3));
            Assert.Equal("2:35", NightResultPlan.Clock(155f));
            Assert.Equal("0:05", NightResultPlan.Clock(4.6f));
        }

        [Fact]
        public void Time_played_reads_like_a_clock()
        {
            Assert.Equal("0:05", NightResultPlan.PlayTime(5));
            Assert.Equal("23:45", NightResultPlan.PlayTime(23 * 60 + 45));
            Assert.Equal("1:23:45", NightResultPlan.PlayTime(3600 + 23 * 60 + 45));
        }

        [Fact]
        public void The_fire_bar_is_the_share_lost()
        {
            Assert.Equal(0.24f, NightResultPlan.FireShare(new UiNightResult { fireHpLost = 120, fireHpMax = 500 }), 3);
            Assert.Equal(1f, NightResultPlan.FireShare(new UiNightResult { fireHpLost = 900, fireHpMax = 500 }));
            Assert.Equal(0f, NightResultPlan.FireShare(new UiNightResult()));
            Assert.Equal("Hearthfire untouched", NightResultPlan.FireWords(new UiNightResult { fireHpMax = 500 }));
            Assert.Equal("Hearthfire lost 120 of 500", NightResultPlan.FireWords(new UiNightResult { fireHpLost = 120, fireHpMax = 500 }));
        }

        [Fact]
        public void Kills_biggest_first_capped()
        {
            var k = new Dictionary<string, int> { ["hero"] = 12, ["arrow_tower"] = 40, ["catapult"] = 12, ["frost_tower"] = 0, ["archer"] = 3 };
            var top = NightResultPlan.Top(k, 3);
            Assert.Equal(new[] { "arrow_tower", "catapult", "hero" }, top.ConvertAll(x => x.kind).ToArray());
            Assert.Empty(NightResultPlan.Top(null, 3));
        }

        [Fact]
        public void Sim_kill_keys_become_one_picture_each()
        {
            Assert.Equal("arrow_tower", NightResultPlan.Killer("arrow_tower+stone_arrow"));
            Assert.Equal("knight", NightResultPlan.Killer("unit:knight"));
            Assert.Equal("stake_trap", NightResultPlan.Killer("trap:stake_trap"));
            Assert.Equal("hero", NightResultPlan.Killer("hero:sword"));
            Assert.Equal("other", NightResultPlan.Killer("other"));
            var by = NightResultPlan.ByKiller(new Dictionary<string, int> { ["hero:sword"] = 3, ["hero:bow"] = 9, ["arrow_tower+stone_arrow"] = 20, ["arrow_tower+arrow"] = 5 });
            Assert.Equal(12, by["hero"]);
            Assert.Equal(25, by["arrow_tower"]);
        }

        [Fact]
        public void Damage_shares_biggest_first_with_their_percent()
        {
            var r = new UiNightResult
            {
                damageBy = new Dictionary<string, int> { ["arrow_tower+stone_arrow"] = 1000, ["arrow_tower+arrow"] = 240, ["hero:sword"] = 900, ["unit:knight"] = 560 },
                killsBy = new Dictionary<string, int> { ["arrow_tower+arrow"] = 11, ["hero:bow"] = 6 },
                damageTotal = 2700,
            };
            var s = NightResultPlan.Shares(r, 5);
            Assert.Equal(new[] { "arrow_tower", "hero", "knight" }, s.ConvertAll(x => x.kind).ToArray());
            Assert.Equal(1240, s[0].damage);
            Assert.Equal(11, s[0].kills);
            Assert.Equal("1240, 46%", NightResultPlan.ShareWords(s[0], true));
            Assert.Equal("Damage dealt: 2700", NightResultPlan.DealtTitle(r));
            Assert.Equal("Nothing got through", NightResultPlan.NothingThroughWords(r));
            r.damageTakenFire = 500;
            Assert.StartsWith("Hit from range", NightResultPlan.NothingThroughWords(r));
            // A kill with no hit before it ("other": a burn, a fall, a crush) deals no damage: no "?" row at 0.
            r.killsBy["other"] = 1;
            Assert.DoesNotContain(NightResultPlan.Shares(r, 5), x => x.damage <= 0);
            // No damage known: the kills' share, the old words.
            var old = new UiNightResult { killsBy = new Dictionary<string, int> { ["hero:bow"] = 3, ["arrow_tower+arrow"] = 1 } };
            var o = NightResultPlan.Shares(old, 5);
            Assert.Equal("hero", o[0].kind);
            Assert.Equal(0.75f, o[0].share, 3);
            Assert.Equal("Killed by", NightResultPlan.DealtTitle(old));
            Assert.Equal("3 killed", NightResultPlan.ShareWords(o[0], false));
        }

        [Fact]
        public void Losses_leave_out_the_empty_ones()
        {
            Assert.Empty(NightResultPlan.Losses(new UiNightResult()));
            Assert.Equal(new[] { "Hero fell twice", "4 wall pieces lost", "1 building lost" }, NightResultPlan.Losses(new UiNightResult { heroDeaths = 2, wallsLost = 4, buildingsLost = 1 }).ToArray());
            Assert.Equal(new[] { "Hero fell once", "1 wall piece lost" }, NightResultPlan.Losses(new UiNightResult { heroDeaths = 1, wallsLost = 1 }).ToArray());
        }
    }
}
