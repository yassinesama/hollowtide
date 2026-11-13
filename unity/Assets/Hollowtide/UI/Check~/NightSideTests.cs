using System.Collections.Generic;
using Hollowtide.UI;
using Xunit;

namespace Hollowtide.UI.Check
{
    // The glowing side and the unit cap (10 Nov).
    public class NightSideTests
    {
        [Fact]
        public void The_side_is_the_compass_from_the_core()
        {
            Assert.Equal("west", RiftWords.Side(-40, 10));
            Assert.Equal("east", RiftWords.Side(40, -10));
            Assert.Equal("north", RiftWords.Side(5, 30));
            Assert.Equal("south", RiftWords.Side(5, -30));
        }

        [Fact]
        public void One_rift_wakes_or_two_on_a_boss_night()
        {
            Assert.Equal("The west rift wakes", RiftWords.Wakes(new List<string> { "west" }));
            Assert.Equal("The west and east rifts wake", RiftWords.Wakes(new List<string> { "west", "east" }));
            // Two rifts on one side: said once.
            Assert.Equal("The west rift wakes", RiftWords.Wakes(new List<string> { "west", "west" }));
            Assert.Null(RiftWords.Wakes(new List<string>()));
        }

        [Fact]
        public void The_holder_bar_says_why_and_when()
        {
            Assert.Equal("Necromancer: the night will not end while he lives", HolderLine.Title("necromancers"));
            Assert.Equal("Necromancer: the night will not end while he lives", HolderLine.Title(null));
            Assert.Equal("Next boss in 0:42: the rift mother", HolderLine.Next(41.3f, "the rift mother"));
            Assert.Equal("Next boss in 1:05", HolderLine.Next(65f, null));
            Assert.Equal("He calls a boss every minute", HolderLine.Next(0f, null));
            Assert.Equal("He has no boss left to call: kill him to end the night", HolderLine.Next(-1f, null));
            Assert.Equal("Next boss in 0:01: the rift mother", HolderLine.Next(0.4f, "the rift mother"));
        }

        [Fact]
        public void The_barracks_counts_against_the_cap()
        {
            Assert.Equal("5 of 8 units, 3 from here", UnitCap.Line(5, 8, 3));
            Assert.Equal("3 units out", UnitCap.Line(5, 0, 3));
            Assert.Null(UnitCap.Paused(null, 5, 8, 10));
            // Full: it waits, and says the core grows the cap when it can.
            Assert.Equal("Paused at the cap: grow the Hearthfire for 10", UnitCap.Paused(null, 8, 8, 10));
            Assert.Equal("Paused at the cap", UnitCap.Paused(UnitCap.Stall, 8, 8, 8));
        }
    }
}
