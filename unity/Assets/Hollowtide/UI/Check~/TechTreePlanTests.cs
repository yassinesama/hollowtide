using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    public class TechTreePlanTests
    {
        static TechRow R(string id, string fork = null, string side = null, int cost = 1, params string[] requires) =>
            new TechRow { id = id, name = id, branch = "hero", cost = cost, fork = fork, side = side, requires = new List<string>(requires) };

        static List<TechRow> Hero() => new List<TechRow>
        {
            R("boots"),
            R("longbow", "weapon", "bow", 1, "boots"), R("twin", "weapon", "bow", 1, "longbow"),
            R("long_axe", "weapon", "axe", 1, "boots"),
            R("finisher", null, null, 2, "twin"),
        };

        [Fact]
        public void Buying_one_side_locks_the_other_and_what_needs_it()
        {
            var all = Hero();
            var bought = new HashSet<string> { "boots", "long_axe" };
            Assert.Equal(TreeLook.LockedByChoice, TechTreePlan.Look(all[1], all, bought, 5));
            Assert.Equal(TreeLook.LockedByChoice, TechTreePlan.Look(all[4], all, bought, 5));
            Assert.Equal("locked by your choice", TechTreePlan.Status(TreeLook.LockedByChoice, 1));
            all[4].effect = "markAndCleave";
            Assert.Equal(TreeLook.ComingSoon, TechTreePlan.Look(all[4], all, new HashSet<string>(), 5, new HashSet<string> { "heroSpeedPct" }));
        }

        [Fact]
        public void A_node_needs_what_it_requires_and_its_embers()
        {
            var all = Hero();
            var bought = new HashSet<string> { "boots" };
            Assert.Equal(TreeLook.Buyable, TechTreePlan.Look(all[1], all, bought, 1));
            Assert.Equal(TreeLook.NeedsFirst, TechTreePlan.Look(all[2], all, bought, 1));
            Assert.Equal(TreeLook.NoEmber, TechTreePlan.Look(all[1], all, bought, 0));
        }

        [Fact]
        public void A_finisher_needs_the_whole_picked_side()
        {
            var all = Hero();
            all.Add(new TechRow { id = "cleave", branch = "hero", cost = 2, requiresSideOf = "weapon" });
            var fin = all[all.Count - 1];
            Assert.Equal(TreeLook.NeedsFirst, TechTreePlan.Look(fin, all, new HashSet<string> { "boots", "longbow" }, 5));
            Assert.Equal(TreeLook.Buyable, TechTreePlan.Look(fin, all, new HashSet<string> { "boots", "long_axe" }, 5));
            var spots = TechTreePlan.Layout(all, "hero");
            Assert.Equal(0f, spots.Find(s => s.row.id == "cleave").x);
            Assert.Equal(3, spots.Find(s => s.row.id == "cleave").depth);
        }

        [Fact]
        public void A_fork_spreads_its_sides_and_the_finisher_sits_at_the_bottom()
        {
            var spots = TechTreePlan.Layout(Hero(), "hero");
            float X(string id) => spots.Find(s => s.row.id == id).x;
            int D(string id) => spots.Find(s => s.row.id == id).depth;
            Assert.Equal(0f, X("boots"));
            Assert.True(X("longbow") < X("long_axe"));
            Assert.Equal(X("longbow"), X("twin"));
            Assert.Equal(3, D("finisher"));
        }
    }
}
