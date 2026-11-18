using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class BookPlanTests
    {
        [Fact]
        public void A_monster_page_says_its_numbers_power_and_counter()
        {
            var l = BookPlan.EnemyLines(new UiBookEnemy { hp = 60, speed = 2.5f, damage = 8, attacksPerSecond = 1, what = "Sets buildings on fire.", special = "Ignites what it touches", beatenBy = "Frost tower" });
            Assert.Equal("Health 60", l[0]);
            Assert.Equal("Walks 2.5 m a second, hits for 8, 1 times a second", l[1]);
            Assert.Contains("Special: Ignites what it touches", l);
            Assert.Contains("Beaten by: Frost tower", l);
        }

        [Fact]
        public void A_recipe_reads_input_into_output()
        {
            Assert.Equal("2 wood into 1 plank (Sawmill)", BookPlan.RecipeLine("Sawmill", new Dictionary<string, int> { ["wood"] = 2 }, new Dictionary<string, int> { ["plank"] = 1 }, k => k));
        }
    }
}
